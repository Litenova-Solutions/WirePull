using WirePull.Transfers.Abstractions.Primitives;

namespace WirePull.Transfers.Abstractions.Models;

/// <summary>
///     Immutable read-only projection of a download's live or historical state suitable for UI rendering and persistence.
/// </summary>
public sealed class DownloadSnapshot
{
    /// <summary>
    ///     Unique identifier of this download entry.
    /// </summary>
    public required DownloadId Id { get; init; }

    /// <summary>
    ///     Original requested source URL.
    /// </summary>
    public required Uri Url { get; init; }

    /// <summary>
    ///     Final resolved URL after following HTTP redirects, or <see langword="null"/> before probing finishes.
    /// </summary>
    public Uri? EffectiveUrl { get; init; }

    /// <summary>
    ///     Display filename of the destination file.
    /// </summary>
    public required string FileName { get; init; }

    /// <summary>
    ///     Full local destination path where the completed file is saved.
    /// </summary>
    public required string DestinationPath { get; init; }

    /// <summary>
    ///     Current transfer lifecycle status.
    /// </summary>
    public required TransferStatus Status { get; init; }

    /// <summary>
    ///     Total expected byte size reported by the server, or <see langword="null"/> for indeterminate chunked streams.
    /// </summary>
    public long? TotalBytes { get; init; }

    /// <summary>
    ///     Total bytes written to disk so far.
    /// </summary>
    public required long DownloadedBytes { get; init; }

    /// <summary>
    ///     Smoothed instantaneous download throughput.
    /// </summary>
    public required TransferRate Rate { get; init; }

    /// <summary>
    ///     Estimated remaining transfer duration, or <see langword="null"/> when size or speed is unknown.
    /// </summary>
    public TimeSpan? EstimatedRemaining { get; init; }

    /// <summary>
    ///     Indicates whether the server confirmed HTTP byte-range resume support (<c>206 Partial Content</c>).
    /// </summary>
    public required bool SupportsResume { get; init; }

    /// <summary>
    ///     Number of currently active parallel network connections for this transfer.
    /// </summary>
    public required int ActiveConnections { get; init; }

    /// <summary>
    ///     Configured maximum parallel connections for this transfer.
    /// </summary>
    public required int MaxConnections { get; init; }

    /// <summary>
    ///     Per-segment byte progress used for UI segment-map visualization.
    /// </summary>
    public required IReadOnlyList<SegmentSnapshot> Segments { get; init; }

    /// <summary>
    ///     Recent smoothed throughput samples in bytes per second for sparkline rendering.
    /// </summary>
    public required IReadOnlyList<double> RateHistory { get; init; }

    /// <summary>
    ///     UTC timestamp when the download was created.
    /// </summary>
    public required DateTimeOffset CreatedAtUtc { get; init; }

    /// <summary>
    ///     UTC timestamp when the download completed, or <see langword="null"/> if not completed.
    /// </summary>
    public DateTimeOffset? CompletedAtUtc { get; init; }

    /// <summary>
    ///     Structured failure details when <see cref="Status"/> is <see cref="TransferStatus.Failed"/>; otherwise <see langword="null"/>.
    /// </summary>
    public TransferFailure? Failure { get; init; }

    /// <summary>
    ///     Completion fraction in <c>[0.0, 1.0]</c>, or <see langword="null"/> when <see cref="TotalBytes"/> is unknown.
    /// </summary>
    public double? ProgressFraction
        => TotalBytes is > 0 ? Math.Clamp((double)DownloadedBytes / TotalBytes.Value, 0.0, 1.0) : null;
}
