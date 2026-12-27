namespace WirePull.Transfers.Abstractions.Models;

/// <summary>
///     Lifecycle state of a managed download transfer.
/// </summary>
public enum TransferStatus : byte
{
    /// <summary>
    ///     Waiting for an available concurrent transfer slot.
    /// </summary>
    Queued = 0,

    /// <summary>
    ///     Opening the initial HTTP request to determine file length, filename, and range support.
    /// </summary>
    Probing = 1,

    /// <summary>
    ///     Actively transferring bytes from one or more parallel connections.
    /// </summary>
    Downloading = 2,

    /// <summary>
    ///     Flushing active worker buffers and checkpointing resume state prior to pausing.
    /// </summary>
    Pausing = 3,

    /// <summary>
    ///     Stopped cleanly with resume state checkpointed on disk.
    /// </summary>
    Paused = 4,

    /// <summary>
    ///     All bytes verified and atomically moved to the final destination file.
    /// </summary>
    Completed = 5,

    /// <summary>
    ///     Terminated due to a non-recovered error described by <see cref="DownloadSnapshot.Failure"/>.
    /// </summary>
    Failed = 6,

    /// <summary>
    ///     Explicitly canceled by the caller.
    /// </summary>
    Canceled = 7,
}
