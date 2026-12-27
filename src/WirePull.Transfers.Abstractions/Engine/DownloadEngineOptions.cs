namespace WirePull.Transfers.Abstractions.Engine;

/// <summary>
///     Composition-time tuning options governing concurrency, buffer sizes, work-stealing thresholds, and retries for an <see cref="IDownloadEngine"/>.
/// </summary>
public sealed class DownloadEngineOptions
{
    /// <summary>
    ///     Default maximum simultaneous HTTP connections per download; defaults to <c>8</c>.
    /// </summary>
    public int DefaultMaxConnections { get; init; } = 8;

    /// <summary>
    ///     Maximum number of downloads transferring simultaneously across the engine; defaults to <c>4</c>.
    /// </summary>
    public int MaxConcurrentDownloads { get; init; } = 4;

    /// <summary>
    ///     Size in bytes of each pooled socket read buffer; defaults to <c>131,072</c> (128 KiB).
    /// </summary>
    public int SocketReadBufferBytes { get; init; } = 128 * 1024;

    /// <summary>
    ///     Size in bytes of each pooled disk write coalesce buffer per worker; defaults to <c>524,288</c> (512 KiB).
    /// </summary>
    public int DiskCoalesceBufferBytes { get; init; } = 512 * 1024;

    /// <summary>
    ///     Minimum remaining bytes required in an active segment before an idle worker steals its upper half; defaults to <c>1,048,576</c> (1 MiB).
    /// </summary>
    public long MinSegmentSplitBytes { get; init; } = 1024 * 1024;

    /// <summary>
    ///     Byte boundary alignment for work-stealing range splits; defaults to <c>65,536</c> (64 KiB).
    /// </summary>
    public long SegmentAlignmentBytes { get; init; } = 64 * 1024;

    /// <summary>
    ///     Interval between atomic <c>.wirepull.state</c> sidecar checkpoints while a transfer is active; defaults to 1 second.
    /// </summary>
    public TimeSpan StateCheckpointInterval { get; init; } = TimeSpan.FromSeconds(1);

    /// <summary>
    ///     TCP/TLS connection establishment timeout per segment request; defaults to 20 seconds.
    /// </summary>
    public TimeSpan ConnectTimeout { get; init; } = TimeSpan.FromSeconds(20);

    /// <summary>
    ///     Maximum transient retry attempts per segment before failing the download; defaults to <c>5</c>.
    /// </summary>
    public int MaxRetriesPerSegment { get; init; } = 5;

    /// <summary>
    ///     Default <c>User-Agent</c> sent when <see cref="Models.DownloadRequest.UserAgent"/> is omitted.
    /// </summary>
    public string DefaultUserAgent { get; init; } = "WirePull/0.1";
}
