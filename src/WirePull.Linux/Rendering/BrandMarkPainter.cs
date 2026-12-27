using DirectPixels.Abstractions.Pixels;

namespace WirePull.Linux.Rendering;

/// <summary>
///     Renders the canonical WirePull Twin-Wire Conduit Gate + U-Cradle Shelf brand mark onto any <see cref="IPixelCanvas"/> using cached 4x4 supersampled RGBA masks.
/// </summary>
internal sealed class BrandMarkPainter
{
    /// <summary>Supersampling subdivisions per axis (4x4 = 16 samples per pixel).</summary>
    private const int SamplesPerAxis = 4;

    /// <summary>Canonical LiteNova SVG artboard extent.</summary>
    private const float GridSize = 240.0f;

    /// <summary>Cached pre-rendered mark textures keyed by physical size and theme ink/accent colors.</summary>
    private readonly Dictionary<(int Size, uint Ink, uint Accent), PixelImageId> _cache = [];

    /// <summary>Draws the WirePull brand mark inside <paramref name="bounds"/> using the active theme colors.</summary>
    /// <param name="canvas">Target DirectPixels canvas.</param>
    /// <param name="bounds">Square destination bounds in physical pixels.</param>
    /// <param name="ink">Outer frame and catch-tray ink color.</param>
    /// <param name="accent">Twin pull-wire and chevron accent color.</param>
    public void DrawMark(IPixelCanvas canvas, PixelRect bounds, PixelColor ink, PixelColor accent)
    {
        int size = Math.Min(bounds.Width, bounds.Height);
        if (size <= 0)
        {
            return;
        }

        PixelImageId image = GetOrCreateImage(canvas, size, ink, accent);
        PixelRect src = new(0, 0, size, size);
        PixelRect dst = new(bounds.X, bounds.Y, size, size);
        canvas.BlitImage(image, src, dst);
    }

    /// <summary>Retrieves or rasterizes the cached RGBA texture for the given size and colors.</summary>
    /// <param name="canvas">Target canvas owning the image store.</param>
    /// <param name="size">Physical pixel dimension of the square mark.</param>
    /// <param name="ink">Frame and catch-tray ink color.</param>
    /// <param name="accent">Pull-wire and chevron accent color.</param>
    /// <returns>Uploaded <see cref="PixelImageId"/>.</returns>
    private PixelImageId GetOrCreateImage(IPixelCanvas canvas, int size, PixelColor ink, PixelColor accent)
    {
        (int, uint, uint) key = (size, PackColor(ink), PackColor(accent));
        if (_cache.TryGetValue(key, out PixelImageId cached))
        {
            return cached;
        }

        bool smallCut = size <= 48;
        byte[] rgba = new byte[size * size * 4];
        float invTotalSamples = 1.0f / (SamplesPerAxis * SamplesPerAxis);
        float scaleToGrid = GridSize / size;

        for (int py = 0; py < size; py++)
        {
            for (int px = 0; px < size; px++)
            {
                int inkHits = 0;
                int accentHits = 0;

                for (int sy = 0; sy < SamplesPerAxis; sy++)
                {
                    float gy = (py + ((sy + 0.5f) / SamplesPerAxis)) * scaleToGrid;
                    for (int sx = 0; sx < SamplesPerAxis; sx++)
                    {
                        float gx = (px + ((sx + 0.5f) / SamplesPerAxis)) * scaleToGrid;
                        if (HitAccent(gx, gy, smallCut))
                        {
                            accentHits++;
                        }
                        else if (HitInk(gx, gy, smallCut))
                        {
                            inkHits++;
                        }
                    }
                }

                int totalHits = inkHits + accentHits;
                if (totalHits == 0)
                {
                    continue;
                }

                float coverage = totalHits * invTotalSamples;
                float accentWeight = (float)accentHits / totalHits;
                float inkWeight = 1.0f - accentWeight;

                byte r = (byte)MathF.Round((ink.Red * inkWeight) + (accent.Red * accentWeight));
                byte g = (byte)MathF.Round((ink.Green * inkWeight) + (accent.Green * accentWeight));
                byte b = (byte)MathF.Round((ink.Blue * inkWeight) + (accent.Blue * accentWeight));
                byte a = (byte)MathF.Round(coverage * 255.0f);

                int idx = ((py * size) + px) * 4;
                rgba[idx] = r;
                rgba[idx + 1] = g;
                rgba[idx + 2] = b;
                rgba[idx + 3] = a;
            }
        }

        PixelImageId id = canvas.Images.Create(size, size);
        canvas.Images.Update(id, new PixelRect(0, 0, size, size), rgba, size * 4);
        _cache[key] = id;
        return id;
    }

    /// <summary>Evaluates whether grid coordinate <c>(x, y)</c> lies inside the saffron twin wires or downward pull chevron.</summary>
    /// <param name="x">Grid X coordinate in <c>[0, 240]</c>.</param>
    /// <param name="y">Grid Y coordinate in <c>[0, 240]</c>.</param>
    /// <param name="smallCut">Whether to use the 20-stroke optical small cut.</param>
    /// <returns><see langword="true"/> when inside the accent geometry.</returns>
    private static bool HitAccent(float x, float y, bool smallCut)
    {
        float distFromCenter = MathF.Abs(x - 120.0f);
        float diagSum = y + distFromCenter;

        if (smallCut)
        {
            bool inShaft = ((x >= 92.0f && x <= 112.0f) || (x >= 128.0f && x <= 148.0f))
                && y >= 0.0f
                && diagSum <= 142.0f;
            bool inChevron = y >= 98.0f && diagSum >= 142.0f && diagSum <= 170.2843f;
            return inShaft || inChevron;
        }

        bool inRegularShaft = ((x >= 96.0f && x <= 112.0f) || (x >= 128.0f && x <= 144.0f))
            && y >= 0.0f
            && diagSum <= 148.0f;
        bool inRegularChevron = y >= 104.0f && diagSum >= 148.0f && diagSum <= 170.6274f;
        return inRegularShaft || inRegularChevron;
    }

    /// <summary>Evaluates whether grid coordinate <c>(x, y)</c> lies inside the open-top frame or U-cradle catch tray.</summary>
    /// <param name="x">Grid X coordinate in <c>[0, 240]</c>.</param>
    /// <param name="y">Grid Y coordinate in <c>[0, 240]</c>.</param>
    /// <param name="smallCut">Whether to use the 20-stroke optical small cut.</param>
    /// <returns><see langword="true"/> when inside the ink geometry.</returns>
    private static bool HitInk(float x, float y, bool smallCut)
    {
        float stroke = smallCut ? 20.0f : 16.0f;
        float innerRadius = smallCut ? 3.0f : 4.0f;
        float openLeft = smallCut ? 64.0f : 68.0f;
        float openRight = smallCut ? 176.0f : 172.0f;

        bool inOuter = InsideRoundedRect(x, y, 0.0f, 0.0f, GridSize, GridSize, 14.0f);
        bool inInner = InsideRoundedRect(x, y, stroke, stroke, GridSize - (2.0f * stroke), GridSize - (2.0f * stroke), innerRadius);
        bool inTopGate = y < stroke && x > openLeft && x < openRight;
        if (inOuter && !inInner && !inTopGate)
        {
            return true;
        }

        if (smallCut)
        {
            bool inFloor = x >= 44.0f && x <= 196.0f && y >= 184.0f && y <= 204.0f;
            bool inEnds = y >= 166.0f && y <= 204.0f && ((x >= 44.0f && x <= 64.0f) || (x >= 176.0f && x <= 196.0f));
            return inFloor || inEnds;
        }

        bool inRegularFloor = x >= 48.0f && x <= 192.0f && y >= 188.0f && y <= 204.0f;
        bool inRegularEnds = y >= 172.0f && y <= 204.0f && ((x >= 48.0f && x <= 64.0f) || (x >= 176.0f && x <= 192.0f));
        return inRegularFloor || inRegularEnds;
    }

    /// <summary>Tests whether point <c>(x, y)</c> lies inside an axis-aligned rounded rectangle.</summary>
    /// <param name="x">Test X coordinate.</param>
    /// <param name="y">Test Y coordinate.</param>
    /// <param name="rx">Rectangle left X.</param>
    /// <param name="ry">Rectangle top Y.</param>
    /// <param name="rw">Rectangle width.</param>
    /// <param name="rh">Rectangle height.</param>
    /// <param name="radius">Corner radius.</param>
    /// <returns><see langword="true"/> when inside the rounded rectangle.</returns>
    private static bool InsideRoundedRect(float x, float y, float rx, float ry, float rw, float rh, float radius)
    {
        if (x < rx || x > rx + rw || y < ry || y > ry + rh)
        {
            return false;
        }

        float cx = Math.Clamp(x, rx + radius, rx + rw - radius);
        float cy = Math.Clamp(y, ry + radius, ry + rh - radius);
        float dx = x - cx;
        float dy = y - cy;
        return ((dx * dx) + (dy * dy)) <= (radius * radius);
    }

    /// <summary>Packs a <see cref="PixelColor"/> into a 32-bit cache key.</summary>
    /// <param name="color">Color to pack.</param>
    /// <returns>Packed RGBA key.</returns>
    private static uint PackColor(PixelColor color)
        => ((uint)color.Red << 24) | ((uint)color.Green << 16) | ((uint)color.Blue << 8) | color.Alpha;
}
