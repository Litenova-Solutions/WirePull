namespace WirePull.Transfers.Abstractions.Models;

/// <summary>
///     Stable machine-readable classification for why a transfer failed.
/// </summary>
public enum TransferFailureCode : byte
{
    /// <summary>
    ///     No failure recorded.
    /// </summary>
    None = 0,

    /// <summary>
    ///     Requested URL is malformed or uses an unsupported scheme (only HTTP and HTTPS are supported).
    /// </summary>
    InvalidUrl = 1,

    /// <summary>
    ///     Transient or persistent socket, DNS, TLS, or timeout error.
    /// </summary>
    NetworkError = 2,

    /// <summary>
    ///     Remote server returned a non-success HTTP status code (for example 403, 404, 429, or 503).
    /// </summary>
    HttpError = 3,

    /// <summary>
    ///     Remote resource validator (<c>ETag</c> / <c>Last-Modified</c>) or length changed before resume; partial file cannot be safely continued.
    /// </summary>
    RemoteFileChanged = 4,

    /// <summary>
    ///     Local file system reported insufficient free space for preallocation or writing.
    /// </summary>
    DiskSpaceInsufficient = 5,

    /// <summary>
    ///     Local destination path could not be created, opened, written, or atomically renamed.
    /// </summary>
    FileAccessError = 6,

    /// <summary>
    ///     Saved <c>.wirepull.state</c> sidecar failed CRC32 validation or was truncated.
    /// </summary>
    CorruptResumeState = 7,

    /// <summary>
    ///     An unexpected runtime error aborted the transfer.
    /// </summary>
    UnexpectedError = 8,
}
