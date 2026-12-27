namespace WirePull.Transfers.Abstractions.Engine;

/// <summary>
///     Factory entry point for creating configured <see cref="IDownloadEngine"/> instances.
/// </summary>
public interface IDownloadEngineFactory
{
    /// <summary>
    ///     Creates a new <see cref="IDownloadEngine"/> configured with <paramref name="options"/> and an optional <paramref name="timeProvider"/>.
    /// </summary>
    /// <param name="options">Engine concurrency, buffer, and retry tuning options.</param>
    /// <param name="timeProvider">Optional clock abstraction for deterministic telemetry and retry tests; defaults to <see cref="TimeProvider.System"/>.</param>
    /// <returns>A ready-to-use download engine owned by the caller.</returns>
    IDownloadEngine Create(DownloadEngineOptions? options = null, TimeProvider? timeProvider = null);
}
