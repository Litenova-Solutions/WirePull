namespace WirePull.Catalog.Abstractions.Storage;

/// <summary>
///     Creates <see cref="IDownloadCatalogStore"/> instances backed by atomic AOT-safe JSON storage.
/// </summary>
public interface IDownloadCatalogStoreFactory
{
    /// <summary>Creates a catalog store targeting <paramref name="paths"/> (or default XDG locations when <see langword="null"/>).</summary>
    /// <param name="paths">Optional explicit catalog and settings file paths.</param>
    /// <returns>A ready-to-use <see cref="IDownloadCatalogStore"/>.</returns>
    IDownloadCatalogStore Create(CatalogPaths? paths = null);
}
