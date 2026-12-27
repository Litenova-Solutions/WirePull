using WirePull.Transfers.Abstractions.Engine;
using WirePull.Transfers.Abstractions.Models;
using WirePull.Transfers.Abstractions.Primitives;
using WirePull.Transfers.Http;

namespace WirePull.Transfers.Execution;

/// <summary>
///     Coordinates queued and active <see cref="DownloadSession"/> instances within configured concurrency bounds.
/// </summary>
internal sealed class DownloadEngine : IDownloadEngine
{
    /// <summary>Engine configuration options.</summary>
    private readonly DownloadEngineOptions _options;

    /// <summary>Clock abstraction.</summary>
    private readonly TimeProvider _timeProvider;

    /// <summary>Shared pooled HTTP client ring.</summary>
    private readonly TransferHttpPool _httpPool;

    /// <summary>Lock guarding session maps, queue order, and active counter.</summary>
    private readonly Lock _sync = new();

    /// <summary>Lookup table mapping typed <see cref="DownloadId"/> to live sessions.</summary>
    private readonly Dictionary<DownloadId, DownloadSession> _sessionsById = [];

    /// <summary>Ordered list of sessions (newest first for UI display).</summary>
    private readonly List<DownloadSession> _orderedSessions = [];

    /// <summary>FIFO queue of sessions awaiting a concurrency slot.</summary>
    private readonly Queue<DownloadSession> _pendingQueue = new();

    /// <summary>Background telemetry ticker sampling active download rates at 4 Hz.</summary>
    private readonly CancellationTokenSource _telemetryCts = new();

    /// <summary>Task executing <see cref="RunTelemetryLoopAsync"/>.</summary>
    private readonly Task _telemetryTask;

    /// <summary>Number of currently running downloads.</summary>
    private int _activeCount;

    /// <summary>Indicates whether the engine has been disposed.</summary>
    private bool _disposed;

    /// <summary>Initializes the download engine with <paramref name="options"/> and <paramref name="timeProvider"/>.</summary>
    /// <param name="options">Concurrency, buffer, and retry configuration.</param>
    /// <param name="timeProvider">Clock abstraction.</param>
    public DownloadEngine(DownloadEngineOptions options, TimeProvider timeProvider)
    {
        _options = options;
        _timeProvider = timeProvider;
        _httpPool = new TransferHttpPool(options);
        _telemetryTask = Task.Run(() => RunTelemetryLoopAsync(_telemetryCts.Token), CancellationToken.None);
    }

    /// <inheritdoc />
    public event Action? StateChanged;

    /// <inheritdoc />
    public DownloadId Enqueue(DownloadRequest request)
    {
        ArgumentNullException.ThrowIfNull(request);
        ObjectDisposedException.ThrowIf(_disposed, this);

        DownloadId id = DownloadId.New();
        DownloadSession session = new(id, request, _options, _httpPool, _timeProvider, RaiseStateChanged);

        lock (_sync)
        {
            _sessionsById[id] = session;
            _orderedSessions.Insert(0, session);
            if (!request.StartPaused)
            {
                _pendingQueue.Enqueue(session);
                PumpQueueLocked();
            }
        }

        RaiseStateChanged();
        return id;
    }

    /// <inheritdoc />
    public DownloadId Restore(DownloadRestoreRequest request)
    {
        ArgumentNullException.ThrowIfNull(request);
        ObjectDisposedException.ThrowIf(_disposed, this);

        DownloadSession session = new(request, _options, _httpPool, _timeProvider, RaiseStateChanged);
        lock (_sync)
        {
            _sessionsById[session.Id] = session;
            _orderedSessions.Add(session);
        }

        RaiseStateChanged();
        return session.Id;
    }

    /// <inheritdoc />
    public async ValueTask PauseAsync(DownloadId id, CancellationToken cancellationToken = default)
    {
        DownloadSession? session = FindSession(id);
        if (session is null)
        {
            return;
        }

        await session.PauseAsync(cancellationToken).ConfigureAwait(false);
    }

    /// <inheritdoc />
    public ValueTask ResumeAsync(DownloadId id, CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        DownloadSession? session = FindSession(id);
        if (session is null)
        {
            return ValueTask.CompletedTask;
        }

        if (session.TryMarkQueued())
        {
            lock (_sync)
            {
                _pendingQueue.Enqueue(session);
                PumpQueueLocked();
            }
        }

        return ValueTask.CompletedTask;
    }

    /// <inheritdoc />
    public async ValueTask CancelAsync(DownloadId id, bool deletePartialFiles = false, CancellationToken cancellationToken = default)
    {
        DownloadSession? session = FindSession(id);
        if (session is null)
        {
            return;
        }

        await session.CancelAsync(deletePartialFiles, cancellationToken).ConfigureAwait(false);
    }

    /// <inheritdoc />
    public async ValueTask RemoveAsync(DownloadId id, bool deleteFile = false, CancellationToken cancellationToken = default)
    {
        DownloadSession? session = FindSession(id);
        if (session is null)
        {
            return;
        }

        await session.CancelAsync(deletePartialFiles: deleteFile, cancellationToken).ConfigureAwait(false);
        if (deleteFile)
        {
            session.DeleteArtifactFiles(includeFinalFile: true);
        }

        lock (_sync)
        {
            _ = _sessionsById.Remove(id);
            _ = _orderedSessions.Remove(session);
        }

        RaiseStateChanged();
    }

    /// <inheritdoc />
    public bool TryGetSnapshot(DownloadId id, out DownloadSnapshot? snapshot)
    {
        DownloadSession? session = FindSession(id);
        if (session is null)
        {
            snapshot = null;
            return false;
        }

        snapshot = session.CreateSnapshot();
        return true;
    }

    /// <inheritdoc />
    public IReadOnlyList<DownloadSnapshot> GetSnapshots()
    {
        List<DownloadSession> copy;
        lock (_sync)
        {
            copy = [.. _orderedSessions];
        }

        List<DownloadSnapshot> snapshots = new(copy.Count);
        for (int i = 0; i < copy.Count; i++)
        {
            snapshots.Add(copy[i].CreateSnapshot());
        }

        return snapshots;
    }

    /// <inheritdoc />
    public async ValueTask DisposeAsync()
    {
        if (_disposed)
        {
            return;
        }

        _disposed = true;
        await _telemetryCts.CancelAsync().ConfigureAwait(false);
        try
        {
            await _telemetryTask.ConfigureAwait(false);
        }
        catch (OperationCanceledException)
        {
        }

        List<DownloadSession> sessions;
        lock (_sync)
        {
            sessions = [.. _orderedSessions];
            _pendingQueue.Clear();
        }

        foreach (DownloadSession session in sessions)
        {
            await session.DisposeAsync().ConfigureAwait(false);
        }

        _telemetryCts.Dispose();
        _httpPool.Dispose();
    }

    /// <summary>Looks up a session by <paramref name="id"/> under lock.</summary>
    /// <param name="id">Download identifier.</param>
    /// <returns>Matching session, or <see langword="null"/>.</returns>
    private DownloadSession? FindSession(DownloadId id)
    {
        lock (_sync)
        {
            return _sessionsById.TryGetValue(id, out DownloadSession? session) ? session : null;
        }
    }

    /// <summary>Starts queued sessions while active count is below <see cref="DownloadEngineOptions.MaxConcurrentDownloads"/>.</summary>
    private void PumpQueueLocked()
    {
        int maxConcurrent = Math.Max(1, _options.MaxConcurrentDownloads);
        while (!_disposed && _activeCount < maxConcurrent && _pendingQueue.Count > 0)
        {
            DownloadSession next = _pendingQueue.Dequeue();
            if (next.Status != TransferStatus.Queued)
            {
                continue;
            }

            _activeCount++;
            next.StartExecution(OnSessionFinished);
        }
    }

    /// <summary>Releases a concurrency slot when a session finishes, pauses, cancels, or fails, and starts the next queued download.</summary>
    /// <param name="session">Session whose run task completed.</param>
    private void OnSessionFinished(DownloadSession session)
    {
        lock (_sync)
        {
            _activeCount = Math.Max(0, _activeCount - 1);
            PumpQueueLocked();
        }

        RaiseStateChanged();
    }

    /// <summary>Samples throughput at 4 Hz while any transfer is actively downloading.</summary>
    /// <param name="cancellationToken">Cancellation token stopped on disposal.</param>
    /// <returns>A task completing when telemetry sampling stops.</returns>
    private async Task RunTelemetryLoopAsync(CancellationToken cancellationToken)
    {
        using PeriodicTimer timer = new(TimeSpan.FromMilliseconds(250));
        while (await timer.WaitForNextTickAsync(cancellationToken).ConfigureAwait(false))
        {
            List<DownloadSession> active;
            lock (_sync)
            {
                if (_activeCount == 0)
                {
                    continue;
                }

                active = [.. _orderedSessions];
            }

            bool anyDownloading = false;
            for (int i = 0; i < active.Count; i++)
            {
                if (active[i].Status == TransferStatus.Downloading)
                {
                    active[i].SampleTelemetry();
                    anyDownloading = true;
                }
            }

            if (anyDownloading)
            {
                RaiseStateChanged();
            }
        }
    }

    /// <summary>Invokes <see cref="StateChanged"/> subscribers.</summary>
    private void RaiseStateChanged()
        => StateChanged?.Invoke();
}
