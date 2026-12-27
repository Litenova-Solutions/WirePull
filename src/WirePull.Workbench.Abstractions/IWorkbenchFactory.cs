using WirePull.Catalog.Abstractions.Storage;
using WirePull.Transfers.Abstractions.Engine;

namespace WirePull.Workbench.Abstractions;

/// <summary>
///     Creates <see cref="IWorkbenchSession"/> instances backed by a live <see cref="IDownloadEngine"/> and <see cref="IDownloadCatalogStore"/>.
/// </summary>
public interface IWorkbenchFactory
{
    /// <summary>Creates and initializes a workbench session, restoring persisted catalog entries into <paramref name="engine"/>.</summary>
    /// <param name="engine">Live transfer engine.</param>
    /// <param name="catalogStore">Atomic catalog and settings store.</param>
    /// <param name="restorePersistedEntries"><see langword="true"/> to restore persisted entries on startup; <see langword="false"/> for ephemeral demo/test sessions.</param>
    /// <returns>Initialized <see cref="IWorkbenchSession"/>.</returns>
    IWorkbenchSession Create(IDownloadEngine engine, IDownloadCatalogStore catalogStore, bool restorePersistedEntries = true);
}
