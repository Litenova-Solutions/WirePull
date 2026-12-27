using DirectPixels.Abstractions.Pixels;

namespace WirePull.Linux.Rendering;

/// <summary>
///     Clickable rectangular UI region paired with its semantic <see cref="HitRegionKind"/> and optional item index.
/// </summary>
/// <param name="Kind">Control kind.</param>
/// <param name="Bounds">Hit-test bounds in physical framebuffer pixels.</param>
/// <param name="Index">Optional item ordinal (for example filter enum value or table row index).</param>
internal readonly record struct HitRegion(
    HitRegionKind Kind,
    PixelRect Bounds,
    int Index = 0)
{
    /// <summary>Checks whether physical coordinate <c>(x, y)</c> falls inside <see cref="Bounds"/>.</summary>
    /// <param name="x">Horizontal pixel coordinate.</param>
    /// <param name="y">Vertical pixel coordinate.</param>
    /// <returns><see langword="true"/> when inside.</returns>
    public bool Contains(int x, int y)
        => x >= Bounds.X && x < Bounds.Right && y >= Bounds.Y && y < Bounds.Bottom;
}
