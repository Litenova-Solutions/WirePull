using DirectPixels.Abstractions.Pixels;
using WirePull.Workbench.Abstractions.Models;

namespace WirePull.Linux.Rendering;

/// <summary>
///     WirePull's LiteNova Solutions Dark (Kohl Night) and Light (Paper + Kohl Navy + Saffron) color palettes.
/// </summary>
internal sealed class ThemeColors
{
    /// <summary>Outer window canvas behind panels.</summary>
    public required PixelColor Canvas { get; init; }

    /// <summary>Left navigation sidebar surface.</summary>
    public required PixelColor SidebarBackground { get; init; }

    /// <summary>Primary panel and card background.</summary>
    public required PixelColor PanelBackground { get; init; }

    /// <summary>Elevated or recessed surface for headers, secondary buttons, progress tracks, and inputs.</summary>
    public required PixelColor Surface { get; init; }

    /// <summary>Hover surface highlight for secondary controls.</summary>
    public required PixelColor SurfaceHover { get; init; }

    /// <summary>1px hairline panel and separator border.</summary>
    public required PixelColor Border { get; init; }

    /// <summary>Resting input border meeting 3.0:1 non-text contrast.</summary>
    public required PixelColor InputBorder { get; init; }

    /// <summary>1px outer frame border around the borderless window.</summary>
    public required PixelColor WindowFrameBorder { get; init; }

    /// <summary>Primary readable text.</summary>
    public required PixelColor TextPrimary { get; init; }

    /// <summary>Bright emphasized text (headings, active filenames, figures).</summary>
    public required PixelColor TextBright { get; init; }

    /// <summary>Secondary metadata text (hosts, paths, column headers).</summary>
    public required PixelColor TextSecondary { get; init; }

    /// <summary>Muted hint text.</summary>
    public required PixelColor TextMuted { get; init; }

    /// <summary>Selected row and sidebar item wash background.</summary>
    public required PixelColor SelectionBackground { get; init; }

    /// <summary>Selected row and sidebar item foreground text.</summary>
    public required PixelColor SelectionForeground { get; init; }

    /// <summary>Inlaid selected edge indicator (Saffron in dark mode, accessible amber #B45309 in light mode).</summary>
    public required PixelColor SelectedEdge { get; init; }

    /// <summary>Top stop of the milled Saffron primary action gradient.</summary>
    public required PixelColor PrimaryActionTop { get; init; }

    /// <summary>Bottom stop of the milled Saffron primary action gradient.</summary>
    public required PixelColor PrimaryActionBottom { get; init; }

    /// <summary>Hover fill for the primary Saffron action button.</summary>
    public required PixelColor PrimaryActionHover { get; init; }

    /// <summary>1px top inset highlight line inside the milled Saffron primary button.</summary>
    public required PixelColor PrimaryActionHighlight { get; init; }

    /// <summary>Kohl navy foreground text on primary Saffron action buttons (8.6:1 contrast).</summary>
    public required PixelColor PrimaryActionForeground { get; init; }

    /// <summary>Brand mark frame and catch-tray ink color.</summary>
    public required PixelColor BrandMarkInk { get; init; }

    /// <summary>Brand mark twin pull-wire and chevron Saffron accent.</summary>
    public required PixelColor BrandMarkAccent { get; init; }

    /// <summary>Second half ("Pull") wordmark color in the top bar (Saffron on dark, Kohl Navy on light).</summary>
    public required PixelColor BrandWordmarkAccent { get; init; }

    /// <summary>Active transfer / Firoozeh info accent foreground.</summary>
    public required PixelColor InfoForeground { get; init; }

    /// <summary>Active transfer / Firoozeh soft-wash pill background.</summary>
    public required PixelColor InfoBackground { get; init; }

    /// <summary>Completed status / Zomorrod success foreground.</summary>
    public required PixelColor SuccessForeground { get; init; }

    /// <summary>Completed status / Zomorrod soft-wash pill background.</summary>
    public required PixelColor SuccessBackground { get; init; }

    /// <summary>Paused status / Burnt Akhra caution foreground.</summary>
    public required PixelColor CautionForeground { get; init; }

    /// <summary>Paused status / Burnt Akhra soft-wash pill background.</summary>
    public required PixelColor CautionBackground { get; init; }

    /// <summary>Failed status / Anar destructive foreground and close hover fill.</summary>
    public required PixelColor DestructiveForeground { get; init; }

    /// <summary>Failed status / Anar soft-wash pill background.</summary>
    public required PixelColor DestructiveBackground { get; init; }

    /// <summary>Close caption hover fill.</summary>
    public required PixelColor CloseHoverBackground { get; init; }

    /// <summary>Neutral status pill foreground.</summary>
    public required PixelColor NeutralForeground { get; init; }

    /// <summary>Neutral status pill background.</summary>
    public required PixelColor NeutralBackground { get; init; }

    /// <summary>Semi-transparent modal backdrop scrim.</summary>
    public required PixelColor Scrim { get; init; }

    /// <summary>Kohl Night dark palette aligned with LiteNova Solutions software tokens.</summary>
    public static ThemeColors Dark { get; } = new()
    {
        Canvas = new PixelColor(8, 17, 33),
        SidebarBackground = new PixelColor(6, 13, 26),
        PanelBackground = new PixelColor(13, 24, 44),
        Surface = new PixelColor(19, 34, 61),
        SurfaceHover = new PixelColor(23, 41, 74),
        Border = new PixelColor(30, 50, 86),
        InputBorder = new PixelColor(85, 106, 141),
        WindowFrameBorder = new PixelColor(42, 66, 108),
        TextPrimary = new PixelColor(226, 232, 240),
        TextBright = new PixelColor(255, 255, 255),
        TextSecondary = new PixelColor(203, 213, 225),
        TextMuted = new PixelColor(126, 146, 176),
        SelectionBackground = new PixelColor(19, 34, 61),
        SelectionForeground = new PixelColor(255, 255, 255),
        SelectedEdge = new PixelColor(239, 167, 58),
        PrimaryActionTop = new PixelColor(243, 177, 73),
        PrimaryActionBottom = new PixelColor(239, 167, 58),
        PrimaryActionHover = new PixelColor(243, 185, 92),
        PrimaryActionHighlight = new PixelColor(255, 232, 192, 110),
        PrimaryActionForeground = new PixelColor(15, 27, 51),
        BrandMarkInk = new PixelColor(246, 247, 250),
        BrandMarkAccent = new PixelColor(239, 167, 58),
        BrandWordmarkAccent = new PixelColor(239, 167, 58),
        InfoForeground = new PixelColor(83, 206, 224),
        InfoBackground = new PixelColor(10, 36, 49),
        SuccessForeground = new PixelColor(82, 214, 168),
        SuccessBackground = new PixelColor(12, 41, 34),
        CautionForeground = new PixelColor(243, 169, 89),
        CautionBackground = new PixelColor(46, 27, 14),
        DestructiveForeground = new PixelColor(245, 125, 145),
        DestructiveBackground = new PixelColor(46, 16, 25),
        CloseHoverBackground = new PixelColor(190, 40, 66),
        NeutralForeground = new PixelColor(197, 210, 230),
        NeutralBackground = new PixelColor(22, 36, 62),
        Scrim = new PixelColor(4, 9, 18, 175),
    };

    /// <summary>Paper and Kohl Navy light palette aligned with LiteNova Solutions software tokens.</summary>
    public static ThemeColors Light { get; } = new()
    {
        Canvas = new PixelColor(246, 247, 250),
        SidebarBackground = new PixelColor(255, 255, 255),
        PanelBackground = new PixelColor(255, 255, 255),
        Surface = new PixelColor(238, 242, 247),
        SurfaceHover = new PixelColor(226, 232, 242),
        Border = new PixelColor(221, 225, 236),
        InputBorder = new PixelColor(139, 149, 165),
        WindowFrameBorder = new PixelColor(196, 204, 219),
        TextPrimary = new PixelColor(21, 27, 43),
        TextBright = new PixelColor(15, 27, 51),
        TextSecondary = new PixelColor(84, 90, 104),
        TextMuted = new PixelColor(107, 116, 134),
        SelectionBackground = new PixelColor(253, 243, 224),
        SelectionForeground = new PixelColor(15, 27, 51),
        SelectedEdge = new PixelColor(180, 83, 9),
        PrimaryActionTop = new PixelColor(243, 177, 73),
        PrimaryActionBottom = new PixelColor(239, 167, 58),
        PrimaryActionHover = new PixelColor(243, 185, 92),
        PrimaryActionHighlight = new PixelColor(255, 240, 212, 130),
        PrimaryActionForeground = new PixelColor(15, 27, 51),
        BrandMarkInk = new PixelColor(15, 27, 51),
        BrandMarkAccent = new PixelColor(239, 167, 58),
        BrandWordmarkAccent = new PixelColor(15, 27, 51),
        InfoForeground = new PixelColor(11, 98, 120),
        InfoBackground = new PixelColor(235, 246, 250),
        SuccessForeground = new PixelColor(12, 105, 80),
        SuccessBackground = new PixelColor(235, 248, 243),
        CautionForeground = new PixelColor(150, 62, 14),
        CautionBackground = new PixelColor(253, 240, 228),
        DestructiveForeground = new PixelColor(168, 27, 56),
        DestructiveBackground = new PixelColor(253, 239, 242),
        CloseHoverBackground = new PixelColor(196, 40, 64),
        NeutralForeground = new PixelColor(70, 81, 102),
        NeutralBackground = new PixelColor(237, 241, 247),
        Scrim = new PixelColor(15, 27, 51, 120),
    };

    /// <summary>Resolves the palette for <paramref name="theme"/>.</summary>
    /// <param name="theme">Active theme polarity.</param>
    /// <returns>Matching <see cref="ThemeColors"/>.</returns>
    public static ThemeColors Resolve(UiThemeKind theme)
        => theme == UiThemeKind.Light ? Light : Dark;
}
