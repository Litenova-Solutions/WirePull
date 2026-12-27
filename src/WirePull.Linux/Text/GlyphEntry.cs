using DirectPixels.Abstractions.Pixels;

namespace WirePull.Linux.Text;

/// <summary>
///     Cached glyph entry stored inside <see cref="GlyphAtlas"/>.
/// </summary>
/// <param name="AtlasRect">Source sub-rectangle inside the RGBA8888 glyph atlas texture.</param>
/// <param name="BearingX">Horizontal offset from cursor X in physical pixels.</param>
/// <param name="BearingY">Vertical offset upward from baseline in physical pixels.</param>
/// <param name="AdvanceX">Horizontal advance to the next glyph in physical pixels.</param>
internal readonly record struct GlyphEntry(
    PixelRect AtlasRect,
    int BearingX,
    int BearingY,
    int AdvanceX);
