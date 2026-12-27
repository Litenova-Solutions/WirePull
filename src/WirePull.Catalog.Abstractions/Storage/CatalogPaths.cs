namespace WirePull.Catalog.Abstractions.Storage;

/// <summary>
///     Resolved file-system locations for WirePull's catalog and settings files.
/// </summary>
public sealed class CatalogPaths
{
    /// <summary>Absolute path to <c>catalog.json</c> holding download history and queue metadata.</summary>
    public required string CatalogFilePath { get; init; }

    /// <summary>Absolute path to <c>settings.json</c> holding user preferences.</summary>
    public required string SettingsFilePath { get; init; }

    /// <summary>Resolves standard XDG paths on Linux (or AppData paths on other platforms).</summary>
    /// <returns>Default <see cref="CatalogPaths"/> for the current user.</returns>
    public static CatalogPaths ResolveDefault()
    {
        string home = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
        string dataHome = Environment.GetEnvironmentVariable("XDG_DATA_HOME")
            ?? (string.IsNullOrWhiteSpace(home) ? Path.GetTempPath() : Path.Combine(home, ".local", "share"));
        string configHome = Environment.GetEnvironmentVariable("XDG_CONFIG_HOME")
            ?? (string.IsNullOrWhiteSpace(home) ? Path.GetTempPath() : Path.Combine(home, ".config"));

        return new CatalogPaths
        {
            CatalogFilePath = Path.Combine(dataHome, "wirepull", "catalog.json"),
            SettingsFilePath = Path.Combine(configHome, "wirepull", "settings.json"),
        };
    }
}
