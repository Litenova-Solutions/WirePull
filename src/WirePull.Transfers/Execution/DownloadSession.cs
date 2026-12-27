using System.Net;
using System.Runtime.CompilerServices;
using WirePull.Transfers.Abstractions.Engine;
using WirePull.Transfers.Abstractions.Models;
using WirePull.Transfers.Abstractions.Primitives;
using WirePull.Transfers.Http;
using WirePull.Transfers.Segments;
using WirePull.Transfers.Storage;
using WirePull.Transfers.Telemetry;

namespace WirePull.Transfers.Execution;

/// <summary>
///     Aggregate root owning a single download's lifecycle, dynamic segment workers, checkpoint sidecar, and atomic finalization.
/// </summary>
internal sealed class DownloadSession : IAsyncDisposable
{
    /// <summary>Engine configuration options.</summary>
    private readonly DownloadEngineOptions _options;

    /// <summary>Shared pooled HTTP client ring.</summary>
    private readonly TransferHttpPool _httpPool;

    /// <summary>Clock abstraction for timestamps and telemetry.</summary>
    private readonly TimeProvider _timeProvider;

    /// <summary>Callback notifying the engine whenever visible state changes.</summary>
    private readonly Action _notifyStateChanged;

    /// <summary>Lock guarding lifecycle status and metadata fields.</summary>
    private readonly Lock _stateLock = new();

    /// <summary>Lock-free byte counter and EWMA throughput tracker.</summary>
    private readonly TransferRateTracker _rateTracker;

    /// <summary>Dynamic work-stealing segment planner.</summary>
    private readonly SegmentPlanner _planner;

    /// <summary>Originating download request.</summary>
    private readonly DownloadRequest _request;

    /// <summary>Configured maximum parallel connections for this download.</summary>
    private readonly int _maxConnections;

    /// <summary>UTC creation timestamp.</summary>
    private readonly DateTimeOffset _createdAtUtc;

    /// <summary>Resolved effective URL after redirects.</summary>
    private Uri? _effectiveUrl;

    /// <summary>Current destination filename.</summary>
    private string _fileName;

    /// <summary>Full local destination file path.</summary>
    private string _destinationPath;

    /// <summary>Current lifecycle status.</summary>
    private TransferStatus _status;

    /// <summary>Total known byte size, or <see langword="null"/> when indeterminate.</summary>
    private long? _totalBytes;

    /// <summary>Whether the server confirmed HTTP byte-range resume support.</summary>
    private bool _supportsResume;

    /// <summary>Captured HTTP resource validator for <c>If-Range</c>.</summary>
    private RemoteValidator _validator;

    /// <summary>Completion timestamp in UTC when finished.</summary>
    private DateTimeOffset? _completedAtUtc;

    /// <summary>Failure details when <see cref="_status"/> is <see cref="TransferStatus.Failed"/>.</summary>
    private TransferFailure? _failure;

    /// <summary>Cancellation source terminating the currently executing run task on pause or cancel.</summary>
    private CancellationTokenSource? _runCts;

    /// <summary>Active background transfer execution task, or <see langword="null"/> when stopped.</summary>
    private Task? _runTask;

    /// <summary>Target status requested when <see cref="_runCts"/> cancels (<see cref="TransferStatus.Paused"/> or <see cref="TransferStatus.Canceled"/>).</summary>
    private TransferStatus _stopTargetStatus = TransferStatus.Paused;

    /// <summary>Initializes a new download session from a fresh <see cref="DownloadRequest"/>.</summary>
    /// <param name="id">Assigned download identifier.</param>
    /// <param name="request">New download request.</param>
    /// <param name="options">Engine configuration.</param>
    /// <param name="httpPool">Shared HTTP client pool.</param>
    /// <param name="timeProvider">Clock abstraction.</param>
    /// <param name="notifyStateChanged">Callback invoked on status updates.</param>
    public DownloadSession(
        DownloadId id,
        DownloadRequest request,
        DownloadEngineOptions options,
        TransferHttpPool httpPool,
        TimeProvider timeProvider,
        Action notifyStateChanged)
    {
        Id = id;
        _request = request;
        _options = options;
        _httpPool = httpPool;
        _timeProvider = timeProvider;
        _notifyStateChanged = notifyStateChanged;
        _createdAtUtc = timeProvider.GetUtcNow();
        _maxConnections = Math.Clamp(request.MaxConnections ?? options.DefaultMaxConnections, 1, 32);
        _fileName = HttpProbeParser.ResolveInitialFileName(request.FileName, request.Url);
        _destinationPath = HttpProbeParser.ResolveUniquePath(request.DestinationDirectory, _fileName);
        _status = request.StartPaused ? TransferStatus.Paused : TransferStatus.Queued;
        _rateTracker = new TransferRateTracker(timeProvider);
        _planner = new SegmentPlanner(options.MinSegmentSplitBytes, options.SegmentAlignmentBytes, options.DiskCoalesceBufferBytes);
    }

    /// <summary>Initializes a restored download session from persisted catalog metadata.</summary>
    /// <param name="restore">Persisted restore descriptor.</param>
    /// <param name="options">Engine configuration.</param>
    /// <param name="httpPool">Shared HTTP client pool.</param>
    /// <param name="timeProvider">Clock abstraction.</param>
    /// <param name="notifyStateChanged">Callback invoked on status updates.</param>
    public DownloadSession(
        DownloadRestoreRequest restore,
        DownloadEngineOptions options,
        TransferHttpPool httpPool,
        TimeProvider timeProvider,
        Action notifyStateChanged)
    {
        Id = restore.Id;
        string dir = Path.GetDirectoryName(restore.DestinationPath) ?? ".";
        string file = Path.GetFileName(restore.DestinationPath);
        _request = new DownloadRequest
        {
            Url = restore.Url,
            DestinationDirectory = dir,
            FileName = file,
            Referer = restore.Referer,
            Cookies = restore.Cookies,
            UserAgent = restore.UserAgent,
            StartPaused = true,
        };
        _options = options;
        _httpPool = httpPool;
        _timeProvider = timeProvider;
        _notifyStateChanged = notifyStateChanged;
        _createdAtUtc = restore.CreatedAtUtc;
        _completedAtUtc = restore.CompletedAtUtc;
        _maxConnections = Math.Clamp(options.DefaultMaxConnections, 1, 32);
        _fileName = file;
        _destinationPath = restore.DestinationPath;
        _totalBytes = restore.TotalBytes;
        _supportsResume = restore.SupportsResume;
        _status = restore.Status is TransferStatus.Completed or TransferStatus.Failed or TransferStatus.Canceled
            ? restore.Status
            : TransferStatus.Paused;
        _rateTracker = new TransferRateTracker(timeProvider, restore.DownloadedBytes);
        _planner = new SegmentPlanner(options.MinSegmentSplitBytes, options.SegmentAlignmentBytes, options.DiskCoalesceBufferBytes);

        if (_status == TransferStatus.Paused
            && TransferStateSidecar.TryRead(TransferStateSidecar.GetSidecarPath(_destinationPath), out TransferStateSidecar? sidecar, out _)
            && sidecar is not null)
        {
            _effectiveUrl = sidecar.EffectiveUrl;
            _totalBytes = sidecar.TotalBytes;
            _supportsResume = sidecar.SupportsResume;
            _validator = sidecar.Validator;
            _planner.Restore(sidecar.Segments);
            _rateTracker.Reset(_planner.GetCommittedBytes());
        }
    }

    /// <summary>Unique identifier of this download session.</summary>
    public DownloadId Id { get; }

    /// <summary>Current lifecycle status.</summary>
    public TransferStatus Status
    {
        get
        {
            lock (_stateLock)
            {
                return _status;
            }
        }
    }

    /// <summary>Marks a paused, failed, or canceled session as <see cref="TransferStatus.Queued"/> ready for scheduling.</summary>
    /// <returns><see langword="true"/> if queued; <see langword="false"/> if already active or completed.</returns>
    public bool TryMarkQueued()
    {
        lock (_stateLock)
        {
            if (_status is TransferStatus.Completed or TransferStatus.Probing or TransferStatus.Downloading or TransferStatus.Pausing or TransferStatus.Queued)
            {
                return false;
            }

            _failure = null;
            _status = TransferStatus.Queued;
        }

        _notifyStateChanged();
        return true;
    }

    /// <summary>Launches asynchronous transfer execution for a queued session.</summary>
    /// <param name="onFinished">Callback invoked when the transfer finishes, pauses, fails, or cancels so the engine can release a concurrency slot.</param>
    public void StartExecution(Action<DownloadSession> onFinished)
    {
        lock (_stateLock)
        {
            if (_runTask is not null || _status != TransferStatus.Queued)
            {
                return;
            }

            _status = TransferStatus.Probing;
            _failure = null;
            _stopTargetStatus = TransferStatus.Paused;
            _runCts = new CancellationTokenSource();
            CancellationToken token = _runCts.Token;
            _runTask = Task.Run(() => RunTransferCoreAsync(onFinished, token), CancellationToken.None);
        }

        _notifyStateChanged();
    }

    /// <summary>Pauses an active or queued download and awaits clean buffer flush and sidecar checkpointing.</summary>
    /// <param name="cancellationToken">Cancellation token for the pause wait.</param>
    /// <returns>A value task completing once the session is paused.</returns>
    public async ValueTask PauseAsync(CancellationToken cancellationToken)
    {
        Task? activeTask;
        CancellationTokenSource? cts;
        lock (_stateLock)
        {
            if (_status == TransferStatus.Queued)
            {
                _status = TransferStatus.Paused;
                _notifyStateChanged();
                return;
            }

            if (_runTask is null)
            {
                return;
            }

            _stopTargetStatus = TransferStatus.Paused;
            _status = TransferStatus.Pausing;
            activeTask = _runTask;
            cts = _runCts;
        }

        _notifyStateChanged();
        if (cts is not null)
        {
            await cts.CancelAsync().ConfigureAwait(false);
        }

        await activeTask.WaitAsync(cancellationToken).ConfigureAwait(false);
    }

    /// <summary>Cancels the download and optionally deletes partial and state files.</summary>
    /// <param name="deletePartialFiles"><see langword="true"/> to delete <c>.wirepull.part</c> and <c>.wirepull.state</c>.</param>
    /// <param name="cancellationToken">Cancellation token for awaiting worker shutdown.</param>
    /// <returns>A value task completing once workers have stopped.</returns>
    public async ValueTask CancelAsync(bool deletePartialFiles, CancellationToken cancellationToken)
    {
        Task? activeTask;
        CancellationTokenSource? cts;
        lock (_stateLock)
        {
            if (_runTask is null)
            {
                if (_status != TransferStatus.Completed)
                {
                    _status = TransferStatus.Canceled;
                }

                activeTask = null;
                cts = null;
            }
            else
            {
                _stopTargetStatus = TransferStatus.Canceled;
                activeTask = _runTask;
                cts = _runCts;
            }
        }

        if (cts is not null)
        {
            await cts.CancelAsync().ConfigureAwait(false);
        }

        if (activeTask is not null)
        {
            await activeTask.WaitAsync(cancellationToken).ConfigureAwait(false);
        }

        if (deletePartialFiles)
        {
            DeleteArtifactFiles(includeFinalFile: false);
        }

        _notifyStateChanged();
    }

    /// <summary>Deletes local partial, sidecar, and optionally final files associated with this download.</summary>
    /// <param name="includeFinalFile"><see langword="true"/> to also delete the completed destination file.</param>
    public void DeleteArtifactFiles(bool includeFinalFile)
    {
        string dest;
        lock (_stateLock)
        {
            dest = _destinationPath;
        }

        TryDeleteFile(PreallocatedPartFile.GetPartPath(dest));
        TryDeleteFile(TransferStateSidecar.GetSidecarPath(dest));
        TryDeleteFile(TransferStateSidecar.GetSidecarPath(dest) + ".tmp");
        if (includeFinalFile)
        {
            TryDeleteFile(dest);
        }
    }

    /// <summary>Samples throughput telemetry when active so sparklines and ETAs stay fresh.</summary>
    public void SampleTelemetry()
    {
        TransferStatus status = Status;
        _ = _rateTracker.Sample(status == TransferStatus.Downloading);
    }

    /// <summary>Builds an immutable <see cref="DownloadSnapshot"/> for UI rendering or catalog persistence.</summary>
    /// <returns>Current download snapshot.</returns>
    public DownloadSnapshot CreateSnapshot()
    {
        lock (_stateLock)
        {
            bool isActive = _status == TransferStatus.Downloading;
            _rateTracker.ReadMetrics(_totalBytes, isActive, out TransferRate rate, out TimeSpan? eta);
            long downloaded = _status == TransferStatus.Completed && _totalBytes.HasValue
                ? _totalBytes.Value
                : _rateTracker.TotalBytes;

            return new DownloadSnapshot
            {
                Id = Id,
                Url = _request.Url,
                EffectiveUrl = _effectiveUrl,
                FileName = _fileName,
                DestinationPath = _destinationPath,
                Status = _status,
                TotalBytes = _totalBytes,
                DownloadedBytes = downloaded,
                Rate = rate,
                EstimatedRemaining = eta,
                SupportsResume = _supportsResume,
                ActiveConnections = isActive ? _planner.CountActiveWorkers() : 0,
                MaxConnections = _maxConnections,
                Segments = _planner.BuildSnapshots(),
                RateHistory = _rateTracker.GetHistorySnapshot(),
                CreatedAtUtc = _createdAtUtc,
                CompletedAtUtc = _completedAtUtc,
                Failure = _failure,
            };
        }
    }

    /// <inheritdoc />
    public async ValueTask DisposeAsync()
    {
        await PauseAsync(CancellationToken.None).ConfigureAwait(false);
    }

    /// <summary>Executes probing or sidecar resume, parallel dynamic work-stealing workers, periodic checkpointing, and atomic finalization.</summary>
    /// <param name="onFinished">Engine callback releasing the active concurrency slot.</param>
    /// <param name="cancellationToken">Session cancellation token.</param>
    /// <returns>A task completing when the transfer reaches a non-active state.</returns>
    private async Task RunTransferCoreAsync(Action<DownloadSession> onFinished, CancellationToken cancellationToken)
    {
        try
        {
            if (_request.Url.Scheme != Uri.UriSchemeHttp && _request.Url.Scheme != Uri.UriSchemeHttps)
            {
                throw new TransferProtocolException(
                    TransferFailureCode.InvalidUrl,
                    $"Unsupported URL scheme '{_request.Url.Scheme}'. Only HTTP and HTTPS are supported.",
                    null,
                    isRetryable: false);
            }

            string sidecarPath = TransferStateSidecar.GetSidecarPath(_destinationPath);
            string partPath = PreallocatedPartFile.GetPartPath(_destinationPath);
            if (File.Exists(sidecarPath) && File.Exists(partPath))
            {
                if (!TransferStateSidecar.TryRead(sidecarPath, out TransferStateSidecar? sidecar, out bool isCorrupt) || sidecar is null)
                {
                    if (isCorrupt)
                    {
                        throw new TransferProtocolException(
                            TransferFailureCode.CorruptResumeState,
                            "Saved resume state sidecar failed CRC32 validation and cannot be resumed safely.",
                            null,
                            isRetryable: false);
                    }
                }
                else if (sidecar.SupportsResume && sidecar.TotalBytes > 0)
                {
                    await ResumeFromSidecarAsync(sidecar, cancellationToken).ConfigureAwait(false);
                    return;
                }
            }

            await StartFreshProbeAndDownloadAsync(cancellationToken).ConfigureAwait(false);
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            lock (_stateLock)
            {
                _status = _stopTargetStatus;
            }
        }
        catch (TransferProtocolException ex)
        {
            lock (_stateLock)
            {
                _failure = ex.ToFailure();
                _status = TransferStatus.Failed;
            }
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            lock (_stateLock)
            {
                _failure = new TransferFailure
                {
                    Code = TransferFailureCode.FileAccessError,
                    Message = ex.Message,
                    IsRetryable = false,
                };
                _status = TransferStatus.Failed;
            }
        }
        catch (HttpRequestException ex)
        {
            lock (_stateLock)
            {
                _failure = new TransferFailure
                {
                    Code = TransferFailureCode.NetworkError,
                    Message = ex.Message,
                    HttpStatusCode = ex.StatusCode is { } code ? (int)code : null,
                    IsRetryable = true,
                };
                _status = TransferStatus.Failed;
            }
        }
#pragma warning disable CA1031 // Top-level background worker boundary must transition the session to Failed instead of stranding it in Downloading.
        catch (Exception ex)
#pragma warning restore CA1031
        {
            lock (_stateLock)
            {
                _failure = new TransferFailure
                {
                    Code = TransferFailureCode.UnexpectedError,
                    Message = ex.Message,
                    IsRetryable = false,
                };
                _status = TransferStatus.Failed;
            }
        }
        finally
        {
            lock (_stateLock)
            {
                _runCts?.Dispose();
                _runCts = null;
                _runTask = null;
            }

            _ = _rateTracker.Sample(isActive: false);
            _notifyStateChanged();
            onFinished(this);
        }
    }

    /// <summary>Starts a fresh download using a single probe-on-first-GET request and ramps up parallel work-stealing lanes immediately.</summary>
    /// <param name="cancellationToken">Session cancellation token.</param>
    /// <returns>A task completing once transfer finishes or stops.</returns>
    private async Task StartFreshProbeAndDownloadAsync(CancellationToken cancellationToken)
    {
        HttpClient probeClient = _httpPool.GetClientForWorker(0);
        using HttpRequestMessage probeRequest = HttpRequestBuilder.CreateInitialProbeGet(_request.Url, _request, _options.DefaultUserAgent);
        using HttpResponseMessage response = await probeClient
            .SendAsync(probeRequest, HttpCompletionOption.ResponseHeadersRead, cancellationToken)
            .ConfigureAwait(false);

        if (response.StatusCode != HttpStatusCode.OK && response.StatusCode != HttpStatusCode.PartialContent)
        {
            bool retryable = (int)response.StatusCode >= 500 || response.StatusCode == HttpStatusCode.TooManyRequests;
            throw new TransferProtocolException(
                TransferFailureCode.HttpError,
                $"Server returned HTTP {(int)response.StatusCode} ({response.ReasonPhrase}).",
                (int)response.StatusCode,
                retryable);
        }

        HttpProbeParser.ParseInitialResponse(
            response,
            _request.Url,
            _request.FileName,
            out Uri effectiveUrl,
            out long? totalBytes,
            out bool supportsResume,
            out RemoteValidator validator,
            out string resolvedFileName);

        string destinationPath;
        lock (_stateLock)
        {
            _effectiveUrl = effectiveUrl;
            _totalBytes = totalBytes;
            _supportsResume = supportsResume;
            _validator = validator;
            if (!string.Equals(_fileName, resolvedFileName, StringComparison.Ordinal))
            {
                _fileName = resolvedFileName;
                _destinationPath = HttpProbeParser.ResolveUniquePath(_request.DestinationDirectory, resolvedFileName);
            }

            destinationPath = _destinationPath;
            _status = TransferStatus.Downloading;
        }

        _rateTracker.Reset(0L);
        _notifyStateChanged();

        using PreallocatedPartFile partFile = new(destinationPath, totalBytes ?? 0L, truncateExisting: true);
        if (!supportsResume || totalBytes is not > 0)
        {
            SegmentWorker sequentialWorker = new(_options, probeClient, _request, partFile, _rateTracker, effectiveUrl, validator);
            Stream body = await response.Content.ReadAsStreamAsync(cancellationToken).ConfigureAwait(false);
            await using ConfiguredAsyncDisposable bodyScope = body.ConfigureAwait(false);
            await sequentialWorker.StreamExistingResponseAsync(body, slot: null, cancellationToken).ConfigureAwait(false);
            CompleteDownload(partFile, exactLength: null);
            return;
        }

        SegmentSlot rootSlot = _planner.InitializeFullFileAndClaim(totalBytes.Value);
        WriteSidecarCheckpoint(destinationPath, effectiveUrl, totalBytes.Value, supportsResume: true, validator);

        Stream initialStream = await response.Content.ReadAsStreamAsync(cancellationToken).ConfigureAwait(false);
        await using ConfiguredAsyncDisposable initialScope = initialStream.ConfigureAwait(false);
        await RunParallelWorkersAsync(
            partFile,
            destinationPath,
            effectiveUrl,
            totalBytes.Value,
            validator,
            initialStream,
            rootSlot,
            cancellationToken).ConfigureAwait(false);
    }

    /// <summary>Resumes an interrupted transfer directly from its verified <c>.wirepull.state</c> sidecar.</summary>
    /// <param name="sidecar">Validated sidecar state.</param>
    /// <param name="cancellationToken">Session cancellation token.</param>
    /// <returns>A task completing once resumed workers finish or stop.</returns>
    private async Task ResumeFromSidecarAsync(TransferStateSidecar sidecar, CancellationToken cancellationToken)
    {
        string destinationPath;
        lock (_stateLock)
        {
            _effectiveUrl = sidecar.EffectiveUrl;
            _totalBytes = sidecar.TotalBytes;
            _supportsResume = sidecar.SupportsResume;
            _validator = sidecar.Validator;
            destinationPath = _destinationPath;
            _status = TransferStatus.Downloading;
        }

        _planner.Restore(sidecar.Segments);
        _rateTracker.Reset(_planner.GetCommittedBytes());
        _notifyStateChanged();

        using PreallocatedPartFile partFile = new(destinationPath, sidecar.TotalBytes, truncateExisting: false);
        if (_planner.IsAllComplete())
        {
            CompleteDownload(partFile, sidecar.TotalBytes);
            return;
        }

        await RunParallelWorkersAsync(
            partFile,
            destinationPath,
            sidecar.EffectiveUrl,
            sidecar.TotalBytes,
            sidecar.Validator,
            initialStream: null,
            initialSlot: null,
            cancellationToken).ConfigureAwait(false);
    }

    /// <summary>Runs up to <see cref="_maxConnections"/> dynamic work-stealing workers alongside periodic crash-safe sidecar checkpoints.</summary>
    /// <param name="partFile">Open preallocated part file.</param>
    /// <param name="destinationPath">Final destination path.</param>
    /// <param name="effectiveUrl">Resolved source URL.</param>
    /// <param name="totalBytes">Total file length in bytes.</param>
    /// <param name="validator">Captured resource validator.</param>
    /// <param name="initialStream">Optional already-open initial probe stream.</param>
    /// <param name="initialSlot">Optional already-claimed root segment paired with <paramref name="initialStream"/>.</param>
    /// <param name="cancellationToken">Session cancellation token.</param>
    /// <returns>A task completing once all workers have finished and finalization or checkpointing is done.</returns>
    private async Task RunParallelWorkersAsync(
        PreallocatedPartFile partFile,
        string destinationPath,
        Uri effectiveUrl,
        long totalBytes,
        RemoteValidator validator,
        Stream? initialStream,
        SegmentSlot? initialSlot,
        CancellationToken cancellationToken)
    {
        int workerCount = totalBytes >= _options.MinSegmentSplitBytes ? _maxConnections : 1;
        using CancellationTokenSource linkedCts = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        CancellationToken workerToken = linkedCts.Token;

        Task checkpointTask = RunCheckpointLoopAsync(destinationPath, effectiveUrl, totalBytes, validator, workerToken);
        Task[] workerTasks = new Task[workerCount];

        for (int i = 0; i < workerCount; i++)
        {
            int lane = i;
            bool isInitialLane = lane == 0 && initialStream is not null && initialSlot is not null;
            workerTasks[lane] = Task.Run(async () =>
            {
                SegmentWorker worker = new(
                    _options,
                    _httpPool.GetClientForWorker(lane),
                    _request,
                    partFile,
                    _rateTracker,
                    effectiveUrl,
                    validator);

                if (isInitialLane)
                {
                    try
                    {
                        await worker.StreamExistingResponseAsync(initialStream!, initialSlot!, workerToken).ConfigureAwait(false);
                        if (initialSlot!.ReadCommittedOffset() < initialSlot.ReadEndOffset() && !workerToken.IsCancellationRequested)
                        {
                            await worker.DownloadSegmentAsync(initialSlot, workerToken).ConfigureAwait(false);
                        }
                    }
                    finally
                    {
                        initialSlot!.Release();
                    }
                }

                while (!workerToken.IsCancellationRequested)
                {
                    SegmentSlot? nextSlot = _planner.TryAcquireWork(allowWorkStealing: workerCount > 1);
                    if (nextSlot is null)
                    {
                        return;
                    }

                    try
                    {
                        await worker.DownloadSegmentAsync(nextSlot, workerToken).ConfigureAwait(false);
                    }
                    finally
                    {
                        nextSlot.Release();
                    }
                }
            }, CancellationToken.None);
        }

        Exception? firstFailure = null;
        try
        {
            await Task.WhenAll(workerTasks).ConfigureAwait(false);
        }
        catch (Exception ex) when (ex is not OperationCanceledException || !cancellationToken.IsCancellationRequested)
        {
            firstFailure = ex;
            await linkedCts.CancelAsync().ConfigureAwait(false);
            try
            {
                await Task.WhenAll(workerTasks).ConfigureAwait(false);
            }
            catch (Exception drainEx) when (drainEx is OperationCanceledException or IOException or HttpRequestException or TransferProtocolException)
            {
                // First failure is rethrown after draining sibling workers cleanly.
            }
        }
        finally
        {
            await linkedCts.CancelAsync().ConfigureAwait(false);
            try
            {
                await checkpointTask.ConfigureAwait(false);
            }
            catch (OperationCanceledException)
            {
            }

            partFile.FlushToDisk();
            WriteSidecarCheckpoint(destinationPath, effectiveUrl, totalBytes, supportsResume: true, validator);
        }

        if (firstFailure is not null)
        {
            throw firstFailure;
        }

        cancellationToken.ThrowIfCancellationRequested();

        if (!_planner.IsAllComplete())
        {
            throw new IOException("Transfer ended with incomplete byte ranges remaining.");
        }

        CompleteDownload(partFile, totalBytes);
    }

    /// <summary>Periodically checkpoints segment progress to <c>.wirepull.state</c> and samples live throughput.</summary>
    /// <param name="destinationPath">Final destination file path.</param>
    /// <param name="effectiveUrl">Resolved URL.</param>
    /// <param name="totalBytes">Total expected file length.</param>
    /// <param name="validator">Resource validator.</param>
    /// <param name="cancellationToken">Loop cancellation token.</param>
    /// <returns>A task completing when checkpointing is canceled.</returns>
    private async Task RunCheckpointLoopAsync(
        string destinationPath,
        Uri effectiveUrl,
        long totalBytes,
        RemoteValidator validator,
        CancellationToken cancellationToken)
    {
        TimeSpan interval = _options.StateCheckpointInterval > TimeSpan.FromMilliseconds(100)
            ? _options.StateCheckpointInterval
            : TimeSpan.FromMilliseconds(250);
        using PeriodicTimer timer = new(interval);

        while (await timer.WaitForNextTickAsync(cancellationToken).ConfigureAwait(false))
        {
            WriteSidecarCheckpoint(destinationPath, effectiveUrl, totalBytes, supportsResume: true, validator);
            _ = _rateTracker.Sample(isActive: true);
            _notifyStateChanged();
        }
    }

    /// <summary>Writes the current segment progress to <c>.wirepull.state</c> atomically.</summary>
    /// <param name="destinationPath">Destination path.</param>
    /// <param name="effectiveUrl">Resolved URL.</param>
    /// <param name="totalBytes">Total known file size.</param>
    /// <param name="supportsResume">Whether resume is supported.</param>
    /// <param name="validator">Resource validator.</param>
    private void WriteSidecarCheckpoint(
        string destinationPath,
        Uri effectiveUrl,
        long totalBytes,
        bool supportsResume,
        RemoteValidator validator)
    {
        TransferStateSidecar sidecar = new()
        {
            EffectiveUrl = effectiveUrl,
            TotalBytes = totalBytes,
            SupportsResume = supportsResume,
            Validator = validator,
            Segments = _planner.ExportPersistedSegments(),
        };
        sidecar.WriteAtomic(TransferStateSidecar.GetSidecarPath(destinationPath));
    }

    /// <summary>Atomically finalizes <paramref name="partFile"/>, deletes the resume sidecar, and marks the download completed.</summary>
    /// <param name="partFile">Open part file ready to finalize.</param>
    /// <param name="exactLength">Exact verified length when known.</param>
    private void CompleteDownload(PreallocatedPartFile partFile, long? exactLength)
    {
        string sidecarPath;
        lock (_stateLock)
        {
            sidecarPath = TransferStateSidecar.GetSidecarPath(_destinationPath);
        }

        partFile.FinalizeAtomic(exactLength);
        TryDeleteFile(sidecarPath);
        TryDeleteFile(sidecarPath + ".tmp");

        lock (_stateLock)
        {
            if (exactLength.HasValue)
            {
                _totalBytes = exactLength.Value;
                _rateTracker.Reset(exactLength.Value);
            }
            else
            {
                _totalBytes = _rateTracker.TotalBytes;
            }

            _completedAtUtc = _timeProvider.GetUtcNow();
            _failure = null;
            _status = TransferStatus.Completed;
        }
    }

    /// <summary>Best-effort file deletion used during cleanup and cancellation.</summary>
    /// <param name="path">Path to delete if present.</param>
    private static void TryDeleteFile(string path)
    {
        try
        {
            if (File.Exists(path))
            {
                File.Delete(path);
            }
        }
        catch (IOException)
        {
        }
        catch (UnauthorizedAccessException)
        {
        }
    }
}
