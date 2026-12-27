using WirePull.Catalog.Abstractions.Storage;
using WirePull.Transfers.Abstractions.Engine;
using WirePull.Workbench.Abstractions;
using WirePull.Workbench.State;

namespace WirePull.Workbench;

/// <summary>
///     Entry point for creating OS-agnostic WirePull workbench UI sessions.
/// </summary>
public sealed class WorkbenchFactory : IWorkbenchFactory
{
    /// <summary>Creates a default factory instance.</summary>
    /// <returns>New <see cref="WorkbenchFactory"/>.</returns>
    public static WorkbenchFactory CreateDefault()
        => new();

    /// <inheritdoc />
    public IWorkbenchSession Create(IDownloadEngine engine, IDownloadCatalogStore catalogStore, bool restorePersistedEntries = true)
    {
        ArgumentNullException.ThrowIfNull(engine);
        ArgumentNullException.ThrowIfNull(catalogStore);
        return new WorkbenchSession(engine, catalogStore, restorePersistedEntries);
    }
}
