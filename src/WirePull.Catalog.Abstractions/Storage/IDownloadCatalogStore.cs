using WirePull.Catalog.Abstractions.Models;

namespace WirePull.Catalog.Abstractions.Storage;

/// <summary>
///     Atomic JSON persistence boundary for WirePull's download catalog and user settings.
/// </summary>
public interface IDownloadCatalogStore
{
    /// <summary>Resolved paths managed by this store.</summary>
    CatalogPaths Paths { get; }

    /// <summary>Loads all persisted download entries, returning an empty list when no catalog file exists yet.</summary>
    /// <returns>Ordered list of persisted catalog entries.</returns>
    IReadOnlyList<CatalogEntry> LoadEntries();

    /// <summary>Atomically writes <paramref name="entries"/> to <see cref="CatalogPaths.CatalogFilePath"/>.</summary>
    /// <param name="entries">Full ordered list of download entries to persist.</param>
    void SaveEntries(IReadOnlyList<CatalogEntry> entries);

    /// <summary>Loads persisted application settings, or returns defaults when no settings file exists yet.</summary>
    /// <returns>Loaded or default <see cref="WirePullSettings"/>.</returns>
    WirePullSettings LoadSettings();

    /// <summary>Atomically writes <paramref name="settings"/> to <see cref="CatalogPaths.SettingsFilePath"/>.</summary>
    /// <param name="settings">Settings to persist.</param>
    void SaveSettings(WirePullSettings settings);
}
