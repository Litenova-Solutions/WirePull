using WirePull.Transfers.Abstractions.Models;
using WirePull.Transfers.Abstractions.Primitives;

namespace WirePull.Catalog.Abstractions.Models;

/// <summary>
///     Persisted metadata record representing one download item in the WirePull history and queue catalog.
/// </summary>
public sealed class CatalogEntry
{
    /// <summary>Unique identifier shared with the live transfer engine.</summary>
    public required DownloadId Id { get; init; }

    /// <summary>Original source URL requested by the user or browser.</summary>
    public required Uri Url { get; init; }

    /// <summary>Effective URL after HTTP redirects, when resolved.</summary>
    public Uri? EffectiveUrl { get; init; }

    /// <summary>Resolved local filename displayed in the UI.</summary>
    public required string FileName { get; init; }

    /// <summary>Full local destination file path.</summary>
    public required string DestinationPath { get; init; }

    /// <summary>Last persisted transfer status.</summary>
    public required TransferStatus Status { get; init; }

    /// <summary>Total known byte size, or <see langword="null"/> when unknown.</summary>
    public long? TotalBytes { get; init; }

    /// <summary>Last committed byte count.</summary>
    public long DownloadedBytes { get; init; }

    /// <summary>Whether the remote server confirmed byte-range resume support.</summary>
    public bool SupportsResume { get; init; }

    /// <summary>UTC timestamp when the download was added.</summary>
    public required DateTimeOffset CreatedAtUtc { get; init; }

    /// <summary>UTC timestamp when the download finished, if completed.</summary>
    public DateTimeOffset? CompletedAtUtc { get; init; }

    /// <summary>Optional HTTP <c>Referer</c> captured from a browser or CLI invocation.</summary>
    public string? Referer { get; init; }

    /// <summary>Optional HTTP <c>User-Agent</c> captured from a browser or CLI invocation.</summary>
    public string? UserAgent { get; init; }

    /// <summary>Last recorded failure classification when <see cref="Status"/> is <see cref="TransferStatus.Failed"/>.</summary>
    public TransferFailureCode FailureCode { get; init; }

    /// <summary>Human-readable failure detail when <see cref="Status"/> is <see cref="TransferStatus.Failed"/>.</summary>
    public string? FailureMessage { get; init; }

    /// <summary>Converts this persisted record into a <see cref="DownloadRestoreRequest"/> for engine startup.</summary>
    /// <returns>Restore descriptor suitable for <c>IDownloadEngine.Restore</c>.</returns>
    public DownloadRestoreRequest ToRestoreRequest()
        => new()
        {
            Id = Id,
            Url = Url,
            DestinationPath = DestinationPath,
            Status = Status,
            TotalBytes = TotalBytes,
            DownloadedBytes = DownloadedBytes,
            SupportsResume = SupportsResume,
            CreatedAtUtc = CreatedAtUtc,
            CompletedAtUtc = CompletedAtUtc,
            Referer = Referer,
            UserAgent = UserAgent,
        };

    /// <summary>Creates a <see cref="CatalogEntry"/> from a live <see cref="DownloadSnapshot"/>.</summary>
    /// <param name="snapshot">Current engine snapshot.</param>
    /// <param name="referer">Optional captured <c>Referer</c> header.</param>
    /// <param name="userAgent">Optional captured <c>User-Agent</c> header.</param>
    /// <returns>Persisted catalog entry.</returns>
    public static CatalogEntry FromSnapshot(DownloadSnapshot snapshot, string? referer = null, string? userAgent = null)
    {
        ArgumentNullException.ThrowIfNull(snapshot);
        return new CatalogEntry
        {
            Id = snapshot.Id,
            Url = snapshot.Url,
            EffectiveUrl = snapshot.EffectiveUrl,
            FileName = snapshot.FileName,
            DestinationPath = snapshot.DestinationPath,
            Status = snapshot.Status is TransferStatus.Downloading or TransferStatus.Probing or TransferStatus.Pausing or TransferStatus.Queued
                ? TransferStatus.Paused
                : snapshot.Status,
            TotalBytes = snapshot.TotalBytes,
            DownloadedBytes = snapshot.DownloadedBytes,
            SupportsResume = snapshot.SupportsResume,
            CreatedAtUtc = snapshot.CreatedAtUtc,
            CompletedAtUtc = snapshot.CompletedAtUtc,
            Referer = referer,
            UserAgent = userAgent,
            FailureCode = snapshot.Failure?.Code ?? TransferFailureCode.None,
            FailureMessage = snapshot.Failure?.Message,
        };
    }
}
