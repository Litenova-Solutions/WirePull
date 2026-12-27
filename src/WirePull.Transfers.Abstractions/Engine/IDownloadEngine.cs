using WirePull.Transfers.Abstractions.Models;
using WirePull.Transfers.Abstractions.Primitives;

namespace WirePull.Transfers.Abstractions.Engine;

/// <summary>
///     Manages queued, active, paused, completed, and failed segmented HTTP/HTTPS downloads with crash-safe resume.
/// </summary>
public interface IDownloadEngine : IAsyncDisposable
{
    /// <summary>
    ///     Raised on a lightweight cadence when download state, snapshots, or sampled throughput changes so UI hosts can wake and repaint.
    /// </summary>
    event Action? StateChanged;

    /// <summary>
    ///     Enqueues a new download and starts it immediately when a concurrency slot is free unless <see cref="DownloadRequest.StartPaused"/> is set.
    /// </summary>
    /// <param name="request">Source URL, destination directory, and optional capture metadata.</param>
    /// <returns>The assigned typed <see cref="DownloadId"/>.</returns>
    /// <exception cref="ArgumentNullException">Thrown when <paramref name="request"/> is <see langword="null"/>.</exception>
    DownloadId Enqueue(DownloadRequest request);

    /// <summary>
    ///     Registers a previously persisted download entry (for example from catalog history or a crash-recovery sidecar) without starting it immediately.
    /// </summary>
    /// <param name="request">Persisted entry metadata.</param>
    /// <returns>The restored <see cref="DownloadId"/>.</returns>
    /// <exception cref="ArgumentNullException">Thrown when <paramref name="request"/> is <see langword="null"/>.</exception>
    DownloadId Restore(DownloadRestoreRequest request);

    /// <summary>
    ///     Cleanly pauses an active or queued download, flushing dirty worker buffers and checkpointing its <c>.wirepull.state</c> sidecar before returning.
    /// </summary>
    /// <param name="id">Download identifier.</param>
    /// <param name="cancellationToken">Token canceling the pause wait.</param>
    /// <returns>A task that completes once the transfer has paused and checkpointed state.</returns>
    ValueTask PauseAsync(DownloadId id, CancellationToken cancellationToken = default);

    /// <summary>
    ///     Resumes a paused, failed, or canceled download from verified <c>.wirepull.state</c> ranges, or queues it when concurrency slots are full.
    /// </summary>
    /// <param name="id">Download identifier.</param>
    /// <param name="cancellationToken">Token canceling the resume transition.</param>
    /// <returns>A task that completes once the download has transitioned to queued or active.</returns>
    ValueTask ResumeAsync(DownloadId id, CancellationToken cancellationToken = default);

    /// <summary>
    ///     Stops a download and removes it from active scheduling, optionally deleting partial <c>.wirepull.part</c> and <c>.wirepull.state</c> files.
    /// </summary>
    /// <param name="id">Download identifier.</param>
    /// <param name="deletePartialFiles"><see langword="true"/> to remove partial and state files from disk.</param>
    /// <param name="cancellationToken">Token canceling the wait for worker shutdown.</param>
    /// <returns>A task that completes once workers have stopped and cleanup is finished.</returns>
    ValueTask CancelAsync(DownloadId id, bool deletePartialFiles = false, CancellationToken cancellationToken = default);

    /// <summary>
    ///     Removes a non-active entry from the engine's tracked list, optionally deleting its partial or final file.
    /// </summary>
    /// <param name="id">Download identifier.</param>
    /// <param name="deleteFile"><see langword="true"/> to delete the completed or partial file from disk.</param>
    /// <param name="cancellationToken">Token canceling cleanup if the download must stop first.</param>
    /// <returns>A task that completes when the entry has been removed.</returns>
    ValueTask RemoveAsync(DownloadId id, bool deleteFile = false, CancellationToken cancellationToken = default);

    /// <summary>
    ///     Retrieves the current immutable snapshot for <paramref name="id"/> if tracked.
    /// </summary>
    /// <param name="id">Download identifier.</param>
    /// <param name="snapshot">Current snapshot when found; otherwise <see langword="null"/>.</param>
    /// <returns><see langword="true"/> if the download exists; otherwise <see langword="false"/>.</returns>
    bool TryGetSnapshot(DownloadId id, out DownloadSnapshot? snapshot);

    /// <summary>
    ///     Returns immutable snapshots for all tracked downloads in creation order (newest first).
    /// </summary>
    /// <returns>Read-only list of current download snapshots.</returns>
    IReadOnlyList<DownloadSnapshot> GetSnapshots();
}
