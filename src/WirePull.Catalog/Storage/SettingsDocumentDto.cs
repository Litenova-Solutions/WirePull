namespace WirePull.Catalog.Storage;

/// <summary>
///     Root JSON document stored in <c>settings.json</c>.
/// </summary>
internal sealed class SettingsDocumentDto
{
    /// <summary>Schema version.</summary>
    public int Version { get; set; } = 1;

    /// <summary>Default download folder.</summary>
    public string DefaultDownloadDirectory { get; set; } = string.Empty;

    /// <summary>Maximum parallel connections per download.</summary>
    public int DefaultMaxConnections { get; set; } = 8;

    /// <summary>Maximum concurrent downloads.</summary>
    public int MaxConcurrentDownloads { get; set; } = 4;

    /// <summary>Whether browser right-click captures prompt before starting.</summary>
    public bool PromptOnBrowserCapture { get; set; }

    /// <summary>Active theme name.</summary>
    public string ThemeName { get; set; } = "Dark";

    /// <summary>Whether to remain alive while transfers are active.</summary>
    public bool KeepAliveWhileDownloading { get; set; } = true;
}
