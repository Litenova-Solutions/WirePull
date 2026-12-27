using WirePull.Catalog.Abstractions.Storage;
using WirePull.Catalog.Storage;

namespace WirePull.Catalog;

/// <summary>
///     Entry point for creating AOT-safe JSON catalog and settings stores.
/// </summary>
public sealed class DownloadCatalogStoreFactory : IDownloadCatalogStoreFactory
{
    /// <summary>Creates a default factory instance.</summary>
    /// <returns>New <see cref="DownloadCatalogStoreFactory"/>.</returns>
    public static DownloadCatalogStoreFactory CreateDefault()
        => new();

    /// <inheritdoc />
    public IDownloadCatalogStore Create(CatalogPaths? paths = null)
        => new JsonDownloadCatalogStore(paths ?? CatalogPaths.ResolveDefault());
}
