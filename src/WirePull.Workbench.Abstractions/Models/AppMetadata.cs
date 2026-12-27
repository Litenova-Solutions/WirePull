namespace WirePull.Workbench.Abstractions.Models;

/// <summary>
///     Application identity and runtime metadata displayed in the About dialog and copied summaries.
/// </summary>
public sealed class AppMetadata
{
    /// <summary>Product display name.</summary>
    public required string Name { get; init; }

    /// <summary>Semantic application version string.</summary>
    public required string Version { get; init; }

    /// <summary>Short product description.</summary>
    public required string Tagline { get; init; }

    /// <summary>Organization credit line.</summary>
    public required string Vendor { get; init; }

    /// <summary>Target runtime description.</summary>
    public required string Runtime { get; init; }

    /// <summary>Graphics backend description.</summary>
    public required string Renderer { get; init; }

    /// <summary>Active host operating system and windowing platform.</summary>
    public required string Platform { get; init; }

    /// <summary>Software license identifier.</summary>
    public required string License { get; init; }

    /// <summary>Metadata instance for the current WirePull build.</summary>
    public static AppMetadata Current { get; } = new()
    {
        Name = "WirePull",
        Version = GeneratedAppVersion.Value,
        Tagline = "Fast native download manager for Linux",
        Vendor = "Developed by LiteNova Solutions",
        Runtime = ".NET 11 Native AOT",
        Renderer = "DirectPixels.Wayland SIMD + FreeType",
        Platform = OperatingSystem.IsLinux() ? "Linux (Wayland)" : Environment.OSVersion.Platform.ToString(),
        License = "MIT",
    };

    /// <summary>Formats a plain-text multi-line summary suitable for copying to the clipboard.</summary>
    /// <returns>Multi-line metadata summary.</returns>
    public string FormatClipboardSummary()
        => $"{Name} {Version}\n{Vendor}\nRuntime: {Runtime}\nRenderer: {Renderer}\nPlatform: {Platform}\nLicense: {License}";
}
