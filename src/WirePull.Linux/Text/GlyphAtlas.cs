using DirectPixels.Abstractions.Pixels;

namespace WirePull.Linux.Text;

/// <summary>
///     FreeType-backed RGBA8888 glyph atlas rendering anti-aliased UI and tabular monospace text onto any <see cref="IPixelCanvas"/>.
/// </summary>
internal sealed unsafe class GlyphAtlas : IDisposable
{
    /// <summary>Width and height of the RGBA8888 atlas texture in pixels.</summary>
    private const int AtlasSize = 1024;

    /// <summary>Loaded FreeType faces indexed by <see cref="FontSlot"/>.</summary>
    private readonly nint[] _faces = new nint[5];

    /// <summary>Line heights in physical pixels indexed by <see cref="FontSlot"/>.</summary>
    private readonly int[] _lineHeights = new int[5];

    /// <summary>Ascenders in physical pixels indexed by <see cref="FontSlot"/>.</summary>
    private readonly int[] _ascenders = new int[5];

    /// <summary>Cache mapping <c>(slot, pixelHeight, codepoint)</c> to packed atlas entries.</summary>
    private readonly Dictionary<ulong, GlyphEntry> _cache = new(512);

    /// <summary>Resolved font paths indexed by <see cref="FontSlot"/>.</summary>
    private readonly string[] _fontPaths = new string[5];

    /// <summary>FreeType library handle.</summary>
    private nint _ftLibrary;

    /// <summary>Uploaded atlas texture handle on the current canvas.</summary>
    private PixelImageId _atlasImage;

    /// <summary>Active DPI scale for which pixel sizes are configured.</summary>
    private float _dpiScale = 1.0f;

    /// <summary>Next horizontal shelf packing cursor in pixels.</summary>
    private int _shelfX = 1;

    /// <summary>Current shelf top Y in pixels.</summary>
    private int _shelfY = 1;

    /// <summary>Tallest glyph in the current shelf row.</summary>
    private int _shelfHeight;

    /// <summary>Reusable RGBA upload buffer for single glyph uploads.</summary>
    private byte[] _uploadScratch = new byte[64 * 64 * 4];

    /// <summary>Initializes Fontconfig and FreeType and loads UI + monospace faces.</summary>
    public GlyphAtlas()
    {
        FontconfigResolver.Initialize();

        string regular = FontconfigResolver.ResolveFirst("Manrope:style=Regular", "Inter:style=Regular", "Noto Sans:style=Regular", "DejaVu Sans:style=Book", "sans-serif")
            ?? "/usr/share/fonts/truetype/dejavu/DejaVuSans.ttf";
        string bold = FontconfigResolver.ResolveFirst("Manrope:style=Bold", "Manrope:style=SemiBold", "Inter:style=SemiBold", "Inter:style=Bold", "Noto Sans:style=Bold", "DejaVu Sans:style=Bold", "sans-serif:style=Bold")
            ?? regular;
        string mono = FontconfigResolver.ResolveFirst("JetBrains Mono:style=Regular", "Noto Sans Mono:style=Regular", "DejaVu Sans Mono:style=Book", "Liberation Mono:style=Regular", "monospace")
            ?? regular;

        _fontPaths[(int)FontSlot.UiRegular] = regular;
        _fontPaths[(int)FontSlot.UiBold] = bold;
        _fontPaths[(int)FontSlot.UiSmall] = regular;
        _fontPaths[(int)FontSlot.MonoRegular] = mono;
        _fontPaths[(int)FontSlot.UiTitle] = bold;

        if (FreeTypeBindings.InitFreeType(out _ftLibrary) == 0 && _ftLibrary != 0)
        {
            for (int i = 0; i < _faces.Length; i++)
            {
                _ = FreeTypeBindings.NewFace(_ftLibrary, _fontPaths[i], 0, out _faces[i]);
            }
        }

        ConfigureScale(1.0f);
    }

    /// <summary>Updates physical pixel sizes when the window DPI scale changes.</summary>
    /// <param name="dpiScale">Current logical-to-physical scale factor.</param>
    public void ConfigureScale(float dpiScale)
    {
        float clamped = Math.Clamp(dpiScale, 0.75f, 4.0f);
        if (MathF.Abs(clamped - _dpiScale) < 0.01f && _lineHeights[0] > 0)
        {
            return;
        }

        _dpiScale = clamped;
        _cache.Clear();
        _shelfX = 1;
        _shelfY = 1;
        _shelfHeight = 0;

        SetFaceSize(FontSlot.UiRegular, (uint)Math.Max(10, (int)MathF.Round(13.0f * clamped)));
        SetFaceSize(FontSlot.UiBold, (uint)Math.Max(10, (int)MathF.Round(13.0f * clamped)));
        SetFaceSize(FontSlot.UiSmall, (uint)Math.Max(9, (int)MathF.Round(11.0f * clamped)));
        SetFaceSize(FontSlot.MonoRegular, (uint)Math.Max(10, (int)MathF.Round(12.0f * clamped)));
        SetFaceSize(FontSlot.UiTitle, (uint)Math.Max(12, (int)MathF.Round(15.0f * clamped)));
    }

    /// <summary>Returns the physical line height in pixels for <paramref name="slot"/>.</summary>
    /// <param name="slot">Font role.</param>
    /// <returns>Line height in physical pixels.</returns>
    public int GetLineHeight(FontSlot slot)
        => _lineHeights[(int)slot];

    /// <summary>Measures the horizontal advance width of <paramref name="text"/> in physical pixels.</summary>
    /// <param name="canvas">Active canvas owning the atlas image.</param>
    /// <param name="slot">Font role.</param>
    /// <param name="text">Text to measure.</param>
    /// <returns>Total advance width in physical pixels.</returns>
    public int MeasureText(IPixelCanvas canvas, FontSlot slot, ReadOnlySpan<char> text)
    {
        EnsureAtlas(canvas);
        int width = 0;
        for (int i = 0; i < text.Length; i++)
        {
            GlyphEntry entry = GetOrRasterize(canvas, slot, text[i]);
            width += entry.AdvanceX;
        }

        return width;
    }

    /// <summary>Draws single-line text vertically centered within <paramref name="boxY"/>..<c>boxY + boxHeight</c>, truncating with <c>...</c> if it exceeds <paramref name="maxWidth"/>.</summary>
    /// <param name="canvas">Target pixel canvas.</param>
    /// <param name="slot">Font role.</param>
    /// <param name="text">Text to draw.</param>
    /// <param name="x">Left X coordinate in physical pixels.</param>
    /// <param name="boxY">Bounding box top Y in physical pixels.</param>
    /// <param name="boxHeight">Bounding box height in physical pixels.</param>
    /// <param name="color">Foreground text color.</param>
    /// <param name="maxWidth">Optional maximum width in physical pixels before ellipsis truncation.</param>
    public void DrawTextCenteredY(
        IPixelCanvas canvas,
        FontSlot slot,
        ReadOnlySpan<char> text,
        int x,
        int boxY,
        int boxHeight,
        PixelColor color,
        int maxWidth = int.MaxValue)
    {
        int lineH = _lineHeights[(int)slot];
        int topY = boxY + ((boxHeight - lineH) / 2);
        DrawText(canvas, slot, text, x, topY, color, maxWidth);
    }

    /// <summary>Draws right-aligned single-line text ending at <paramref name="rightX"/>, vertically centered inside <paramref name="boxY"/>..<c>boxY + boxHeight</c>.</summary>
    /// <param name="canvas">Target pixel canvas.</param>
    /// <param name="slot">Font role.</param>
    /// <param name="text">Text to draw.</param>
    /// <param name="rightX">Right edge X coordinate in physical pixels.</param>
    /// <param name="boxY">Bounding box top Y in physical pixels.</param>
    /// <param name="boxHeight">Bounding box height in physical pixels.</param>
    /// <param name="color">Foreground text color.</param>
    public void DrawTextRightAligned(
        IPixelCanvas canvas,
        FontSlot slot,
        ReadOnlySpan<char> text,
        int rightX,
        int boxY,
        int boxHeight,
        PixelColor color)
    {
        int w = MeasureText(canvas, slot, text);
        DrawTextCenteredY(canvas, slot, text, rightX - w, boxY, boxHeight, color);
    }

    /// <summary>Draws single-line text starting at <c>(x, topY)</c>, optionally truncating with <c>...</c> to fit <paramref name="maxWidth"/>.</summary>
    /// <param name="canvas">Target pixel canvas.</param>
    /// <param name="slot">Font role.</param>
    /// <param name="text">Text to draw.</param>
    /// <param name="x">Left X coordinate in physical pixels.</param>
    /// <param name="topY">Line top Y coordinate in physical pixels.</param>
    /// <param name="color">Foreground color.</param>
    /// <param name="maxWidth">Maximum horizontal width in physical pixels.</param>
    public void DrawText(
        IPixelCanvas canvas,
        FontSlot slot,
        ReadOnlySpan<char> text,
        int x,
        int topY,
        PixelColor color,
        int maxWidth = int.MaxValue)
    {
        if (text.IsEmpty || maxWidth <= 0)
        {
            return;
        }

        EnsureAtlas(canvas);
        int baselineY = topY + _ascenders[(int)slot];

        ReadOnlySpan<char> toDraw = text;
        bool appendEllipsis = false;

        if (maxWidth < int.MaxValue)
        {
            int fullWidth = MeasureText(canvas, slot, text);
            if (fullWidth > maxWidth)
            {
                int ellipsisWidth = MeasureText(canvas, slot, "...");
                int limit = Math.Max(0, maxWidth - ellipsisWidth);
                int acc = 0;
                int keep = 0;
                for (int i = 0; i < text.Length; i++)
                {
                    int adv = GetOrRasterize(canvas, slot, text[i]).AdvanceX;
                    if (acc + adv > limit)
                    {
                        break;
                    }

                    acc += adv;
                    keep = i + 1;
                }

                toDraw = text[..keep];
                appendEllipsis = true;
            }
        }

        int penX = x;
        for (int i = 0; i < toDraw.Length; i++)
        {
            GlyphEntry g = GetOrRasterize(canvas, slot, toDraw[i]);
            if (g.AtlasRect.Width > 0 && g.AtlasRect.Height > 0)
            {
                PixelRect dst = new(penX + g.BearingX, baselineY - g.BearingY, g.AtlasRect.Width, g.AtlasRect.Height);
                canvas.BlitTintedMask(_atlasImage, g.AtlasRect, dst, color);
            }

            penX += g.AdvanceX;
        }

        if (appendEllipsis)
        {
            for (int i = 0; i < 3; i++)
            {
                GlyphEntry g = GetOrRasterize(canvas, slot, '.');
                if (g.AtlasRect.Width > 0 && g.AtlasRect.Height > 0)
                {
                    PixelRect dst = new(penX + g.BearingX, baselineY - g.BearingY, g.AtlasRect.Width, g.AtlasRect.Height);
                    canvas.BlitTintedMask(_atlasImage, g.AtlasRect, dst, color);
                }

                penX += g.AdvanceX;
            }
        }
    }

    /// <inheritdoc />
    public void Dispose()
    {
        for (int i = 0; i < _faces.Length; i++)
        {
            if (_faces[i] != 0)
            {
                _ = FreeTypeBindings.DoneFace(_faces[i]);
                _faces[i] = 0;
            }
        }

        if (_ftLibrary != 0)
        {
            _ = FreeTypeBindings.DoneFreeType(_ftLibrary);
            _ftLibrary = 0;
        }
    }

    /// <summary>Allocates the RGBA8888 atlas texture on <paramref name="canvas"/> once.</summary>
    /// <param name="canvas">Active canvas.</param>
    private void EnsureAtlas(IPixelCanvas canvas)
    {
        if (!_atlasImage.IsValid)
        {
            _atlasImage = canvas.Images.Create(AtlasSize, AtlasSize);
        }
    }

    /// <summary>Sets the FreeType pixel size for <paramref name="slot"/> and caches its line metrics.</summary>
    /// <param name="slot">Font role.</param>
    /// <param name="pixelHeight">Physical pixel height.</param>
    private void SetFaceSize(FontSlot slot, uint pixelHeight)
    {
        int idx = (int)slot;
        nint face = _faces[idx];
        if (face == 0)
        {
            _ascenders[idx] = (int)pixelHeight;
            _lineHeights[idx] = (int)(pixelHeight + 4);
            return;
        }

        _ = FreeTypeBindings.SetPixelSizes(face, 0, pixelHeight);
        FreeTypeBindings.ReadSizeMetrics(face, out int asc, out int desc, out int height);
        _ascenders[idx] = Math.Max(1, asc);
        _lineHeights[idx] = Math.Max(asc + desc, height);
    }

    /// <summary>Looks up or rasterizes and uploads <paramref name="ch"/> into the glyph atlas.</summary>
    /// <param name="canvas">Active canvas.</param>
    /// <param name="slot">Font role.</param>
    /// <param name="ch">Character to fetch.</param>
    /// <returns>Cached <see cref="GlyphEntry"/>.</returns>
    private GlyphEntry GetOrRasterize(IPixelCanvas canvas, FontSlot slot, char ch)
    {
        ulong key = ((ulong)slot << 32) | ch;
        if (_cache.TryGetValue(key, out GlyphEntry existing))
        {
            return existing;
        }

        nint face = _faces[(int)slot];
        if (face == 0)
        {
            GlyphEntry fallback = new(default, 0, 0, 8);
            _cache[key] = fallback;
            return fallback;
        }

        if (FreeTypeBindings.LoadChar(face, ch, FreeTypeBindings.LoadRender | FreeTypeBindings.LoadTargetLight) != 0)
        {
            GlyphEntry empty = new(default, 0, 0, 8);
            _cache[key] = empty;
            return empty;
        }

        FreeTypeBindings.ReadGlyphBitmap(face, out FreeTypeBindings.FtBitmap bmp, out int left, out int top, out int advance);
        int w = (int)bmp.Width;
        int h = (int)bmp.Rows;

        if (w <= 0 || h <= 0 || bmp.Buffer == null)
        {
            GlyphEntry space = new(default, left, top, Math.Max(1, advance));
            _cache[key] = space;
            return space;
        }

        if (_shelfX + w + 2 > AtlasSize)
        {
            _shelfX = 1;
            _shelfY += _shelfHeight + 2;
            _shelfHeight = 0;
        }

        if (_shelfY + h + 2 > AtlasSize)
        {
            // Atlas full: reset shelf packing cleanly.
            _cache.Clear();
            _shelfX = 1;
            _shelfY = 1;
            _shelfHeight = 0;
        }

        int neededBytes = w * h * 4;
        if (_uploadScratch.Length < neededBytes)
        {
            _uploadScratch = new byte[neededBytes];
        }

        int pitch = Math.Abs(bmp.Pitch);
        for (int row = 0; row < h; row++)
        {
            byte* srcRow = bmp.Buffer + (row * pitch);
            int dstOffset = row * w * 4;
            for (int col = 0; col < w; col++)
            {
                byte alpha = srcRow[col];
                _uploadScratch[dstOffset] = 255;
                _uploadScratch[dstOffset + 1] = 255;
                _uploadScratch[dstOffset + 2] = 255;
                _uploadScratch[dstOffset + 3] = alpha;
                dstOffset += 4;
            }
        }

        PixelRect atlasRect = new(_shelfX, _shelfY, w, h);
        canvas.Images.Update(_atlasImage, atlasRect, _uploadScratch.AsSpan(0, neededBytes), w * 4);

        _shelfX += w + 2;
        if (h > _shelfHeight)
        {
            _shelfHeight = h;
        }

        GlyphEntry entry = new(atlasRect, left, top, Math.Max(1, advance));
        _cache[key] = entry;
        return entry;
    }
}
