using DirectPixels.Abstractions.Pixels;

namespace WirePull.Linux.Rendering;

/// <summary>
///     Draws anti-aliased rounded rectangles and crisp 1px rounded borders onto any <see cref="IPixelCanvas"/> using cached SDF quarter-circle masks.
/// </summary>
internal sealed class RoundedRectPainter
{
    /// <summary>Cached top-left quarter-circle mask entries keyed by radius in pixels.</summary>
    private readonly Dictionary<int, (PixelImageId FillMask, PixelImageId BorderMask)> _cornerCache = [];

    /// <summary>Fills a rounded rectangle and optionally draws a 1px anti-aliased border around its perimeter.</summary>
    /// <param name="canvas">Target pixel canvas.</param>
    /// <param name="rect">Bounding rectangle in physical pixels.</param>
    /// <param name="radius">Corner radius in physical pixels (<c>0</c> draws a sharp rectangle).</param>
    /// <param name="fill">Interior fill color.</param>
    /// <param name="border">Optional 1px perimeter border color.</param>
    public void DrawRoundedRect(
        IPixelCanvas canvas,
        PixelRect rect,
        int radius,
        PixelColor fill,
        PixelColor? border = null)
    {
        if (rect.Width <= 0 || rect.Height <= 0)
        {
            return;
        }

        int r = Math.Clamp(radius, 0, Math.Min(rect.Width, rect.Height) / 2);
        if (r <= 1)
        {
            canvas.FillRect(rect.X, rect.Y, rect.Width, rect.Height, fill);
            if (border is { } sharpBorder)
            {
                DrawSharpOutline(canvas, rect, sharpBorder);
            }

            return;
        }

        (PixelImageId fillMask, PixelImageId borderMask) = GetOrCreateCornerMasks(canvas, r);
        PixelRect src = new(0, 0, r, r);

        // Interior center + top/bottom/left/right strips
        canvas.FillRect(rect.X + r, rect.Y, rect.Width - (2 * r), rect.Height, fill);
        canvas.FillRect(rect.X, rect.Y + r, r, rect.Height - (2 * r), fill);
        canvas.FillRect(rect.Right - r, rect.Y + r, r, rect.Height - (2 * r), fill);

        // Four anti-aliased fill corners via mirrored blits
        canvas.BlitTintedMask(fillMask, src, new PixelRect(rect.X, rect.Y, r, r), fill, flipX: false, flipY: false);
        canvas.BlitTintedMask(fillMask, src, new PixelRect(rect.Right - r, rect.Y, r, r), fill, flipX: true, flipY: false);
        canvas.BlitTintedMask(fillMask, src, new PixelRect(rect.X, rect.Bottom - r, r, r), fill, flipX: false, flipY: true);
        canvas.BlitTintedMask(fillMask, src, new PixelRect(rect.Right - r, rect.Bottom - r, r, r), fill, flipX: true, flipY: true);

        if (border is { } stroke)
        {
            canvas.FillRect(rect.X + r, rect.Y, rect.Width - (2 * r), 1, stroke);
            canvas.FillRect(rect.X + r, rect.Bottom - 1, rect.Width - (2 * r), 1, stroke);
            canvas.FillRect(rect.X, rect.Y + r, 1, rect.Height - (2 * r), stroke);
            canvas.FillRect(rect.Right - 1, rect.Y + r, 1, rect.Height - (2 * r), stroke);

            canvas.BlitTintedMask(borderMask, src, new PixelRect(rect.X, rect.Y, r, r), stroke, flipX: false, flipY: false);
            canvas.BlitTintedMask(borderMask, src, new PixelRect(rect.Right - r, rect.Y, r, r), stroke, flipX: true, flipY: false);
            canvas.BlitTintedMask(borderMask, src, new PixelRect(rect.X, rect.Bottom - r, r, r), stroke, flipX: false, flipY: true);
            canvas.BlitTintedMask(borderMask, src, new PixelRect(rect.Right - r, rect.Bottom - r, r, r), stroke, flipX: true, flipY: true);
        }
    }

    /// <summary>Draws a sharp 1px rectangle outline.</summary>
    /// <param name="canvas">Target canvas.</param>
    /// <param name="rect">Target rectangle.</param>
    /// <param name="color">Outline color.</param>
    private static void DrawSharpOutline(IPixelCanvas canvas, PixelRect rect, PixelColor color)
    {
        canvas.FillRect(rect.X, rect.Y, rect.Width, 1, color);
        canvas.FillRect(rect.X, rect.Bottom - 1, rect.Width, 1, color);
        canvas.FillRect(rect.X, rect.Y, 1, rect.Height, color);
        canvas.FillRect(rect.Right - 1, rect.Y, 1, rect.Height, color);
    }

    /// <summary>Retrieves or generates anti-aliased top-left corner fill and border masks for <paramref name="radius"/>.</summary>
    /// <param name="canvas">Target canvas owning the image store.</param>
    /// <param name="radius">Corner radius in pixels.</param>
    /// <returns>Uploaded fill and border mask image handles.</returns>
    private (PixelImageId FillMask, PixelImageId BorderMask) GetOrCreateCornerMasks(IPixelCanvas canvas, int radius)
    {
        if (_cornerCache.TryGetValue(radius, out (PixelImageId, PixelImageId) cached))
        {
            return cached;
        }

        byte[] fillRgba = new byte[radius * radius * 4];
        byte[] borderRgba = new byte[radius * radius * 4];
        float r = radius;

        for (int y = 0; y < radius; y++)
        {
            float dy = r - (y + 0.5f);
            for (int x = 0; x < radius; x++)
            {
                float dx = r - (x + 0.5f);
                float dist = MathF.Sqrt((dx * dx) + (dy * dy));
                float fillCov = Math.Clamp(r - dist + 0.5f, 0.0f, 1.0f);
                float innerCov = Math.Clamp((r - 1.0f) - dist + 0.5f, 0.0f, 1.0f);
                float borderCov = Math.Clamp(fillCov - innerCov, 0.0f, 1.0f);

                int idx = ((y * radius) + x) * 4;
                fillRgba[idx] = 255;
                fillRgba[idx + 1] = 255;
                fillRgba[idx + 2] = 255;
                fillRgba[idx + 3] = (byte)MathF.Round(fillCov * 255.0f);

                borderRgba[idx] = 255;
                borderRgba[idx + 1] = 255;
                borderRgba[idx + 2] = 255;
                borderRgba[idx + 3] = (byte)MathF.Round(borderCov * 255.0f);
            }
        }

        PixelRect full = new(0, 0, radius, radius);
        PixelImageId fillId = canvas.Images.Create(radius, radius);
        canvas.Images.Update(fillId, full, fillRgba, radius * 4);

        PixelImageId borderId = canvas.Images.Create(radius, radius);
        canvas.Images.Update(borderId, full, borderRgba, radius * 4);

        (PixelImageId, PixelImageId) entry = (fillId, borderId);
        _cornerCache[radius] = entry;
        return entry;
    }
}
