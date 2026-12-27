namespace WirePull.Catalog.Abstractions.Models;

/// <summary>
///     User-configurable WirePull application settings persisted to <c>settings.json</c>.
/// </summary>
public sealed class WirePullSettings
{
    /// <summary>Default folder where new downloads are saved.</summary>
    public required string DefaultDownloadDirectory { get; init; }

    /// <summary>Maximum parallel HTTP byte-range connections per download (1-32).</summary>
    public int DefaultMaxConnections { get; init; } = 8;

    /// <summary>Maximum number of downloads running concurrently.</summary>
    public int MaxConcurrentDownloads { get; init; } = 4;

    /// <summary>When <see langword="false"/>, browser right-click downloads start immediately into <see cref="DefaultDownloadDirectory"/>; when <see langword="true"/>, the Add URLs dialog opens first.</summary>
    public bool PromptOnBrowserCapture { get; init; }

    /// <summary>Active UI color theme (<c>Dark</c> or <c>Light</c>).</summary>
    public string ThemeName { get; init; } = "Dark";

    /// <summary>When <see langword="true"/>, closing the window while downloads are active keeps running until idle; when idle, WirePull exits cleanly.</summary>
    public bool KeepAliveWhileDownloading { get; init; } = true;

    /// <summary>Creates a default settings object using the current user's <c>Downloads</c> directory.</summary>
    /// <returns>Default <see cref="WirePullSettings"/>.</returns>
    public static WirePullSettings CreateDefault()
    {
        string home = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
        string downloads = string.IsNullOrWhiteSpace(home)
            ? Path.Combine(Path.GetTempPath(), "WirePullDownloads")
            : Path.Combine(home, "Downloads");

        return new WirePullSettings
        {
            DefaultDownloadDirectory = downloads,
        };
    }
}
