using WirePull.Transfers.Abstractions.Primitives;

namespace WirePull.Transfers.Abstractions.Models;

/// <summary>
///     Describes a previously persisted download entry restored into <see cref="Engine.IDownloadEngine"/> across application restarts.
/// </summary>
public sealed class DownloadRestoreRequest
{
    /// <summary>
    ///     Persisted download identifier.
    /// </summary>
    public required DownloadId Id { get; init; }

    /// <summary>
    ///     Original source URL.
    /// </summary>
    public required Uri Url { get; init; }

    /// <summary>
    ///     Resolved destination file path.
    /// </summary>
    public required string DestinationPath { get; init; }

    /// <summary>
    ///     Persisted status prior to shutdown. In-flight statuses are restored as <see cref="TransferStatus.Paused"/> until resumed.
    /// </summary>
    public required TransferStatus Status { get; init; }

    /// <summary>
    ///     Known total file size in bytes, or <see langword="null"/> if unknown.
    /// </summary>
    public long? TotalBytes { get; init; }

    /// <summary>
    ///     Number of verified bytes previously written to disk.
    /// </summary>
    public long DownloadedBytes { get; init; }

    /// <summary>
    ///     Whether the remote server previously confirmed HTTP range resume support.
    /// </summary>
    public bool SupportsResume { get; init; }

    /// <summary>
    ///     Optional <c>Referer</c> header preserved for resuming authenticated links.
    /// </summary>
    public string? Referer { get; init; }

    /// <summary>
    ///     Optional <c>Cookie</c> header preserved for resuming authenticated links.
    /// </summary>
    public string? Cookies { get; init; }

    /// <summary>
    ///     Optional <c>User-Agent</c> header override.
    /// </summary>
    public string? UserAgent { get; init; }

    /// <summary>
    ///     Original creation timestamp in UTC.
    /// </summary>
    public DateTimeOffset CreatedAtUtc { get; init; } = DateTimeOffset.UtcNow;

    /// <summary>
    ///     Completion timestamp in UTC when <see cref="Status"/> is <see cref="TransferStatus.Completed"/>.
    /// </summary>
    public DateTimeOffset? CompletedAtUtc { get; init; }
}
