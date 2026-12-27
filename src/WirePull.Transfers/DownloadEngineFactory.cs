using WirePull.Transfers.Abstractions.Engine;
using WirePull.Transfers.Execution;

namespace WirePull.Transfers;

/// <summary>
///     Public factory creating high-throughput segmented <see cref="IDownloadEngine"/> instances.
/// </summary>
public sealed class DownloadEngineFactory : IDownloadEngineFactory
{
    /// <summary>
    ///     Initializes a <see cref="DownloadEngineFactory"/> instance.
    /// </summary>
    private DownloadEngineFactory()
    {
    }

    /// <summary>
    ///     Returns a new <see cref="IDownloadEngineFactory"/> instance.
    /// </summary>
    /// <returns>The default download engine factory.</returns>
    public static IDownloadEngineFactory CreateDefault()
        => new DownloadEngineFactory();

    /// <inheritdoc />
    public IDownloadEngine Create(DownloadEngineOptions? options = null, TimeProvider? timeProvider = null)
        => new DownloadEngine(options ?? new DownloadEngineOptions(), timeProvider ?? TimeProvider.System);
}
