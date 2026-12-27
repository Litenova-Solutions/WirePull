using System.Buffers;
using System.Net;
using System.Runtime.CompilerServices;
using WirePull.Transfers.Abstractions.Engine;
using WirePull.Transfers.Abstractions.Models;
using WirePull.Transfers.Abstractions.Primitives;
using WirePull.Transfers.Http;
using WirePull.Transfers.Storage;
using WirePull.Transfers.Telemetry;

namespace WirePull.Transfers.Segments;

/// <summary>
///     Zero-allocation pooled-buffer worker streaming HTTP byte ranges straight into a <see cref="PreallocatedPartFile"/> via coalesced positional writes.
/// </summary>
internal sealed class SegmentWorker
{
    /// <summary>Engine configuration controlling buffer sizing and retry caps.</summary>
    private readonly DownloadEngineOptions _options;

    /// <summary>Pooled HTTP client assigned to this worker lane.</summary>
    private readonly HttpClient _httpClient;

    /// <summary>Originating download request metadata.</summary>
    private readonly DownloadRequest _request;

    /// <summary>Target preallocated part file accepting lock-free positional writes.</summary>
    private readonly PreallocatedPartFile _partFile;

    /// <summary>Lock-free rate tracker updated after every flushed buffer.</summary>
    private readonly TransferRateTracker _rateTracker;

    /// <summary>Effective URL after redirects.</summary>
    private readonly Uri _effectiveUrl;

    /// <summary>Captured resource validator sent in <c>If-Range</c> headers.</summary>
    private readonly RemoteValidator _validator;

    /// <summary>Initializes a worker bound to one lane of an active download session.</summary>
    /// <param name="options">Engine tuning options.</param>
    /// <param name="httpClient">Pooled HTTP client for this worker lane.</param>
    /// <param name="request">Download request metadata.</param>
    /// <param name="partFile">Target part file.</param>
    /// <param name="rateTracker">Throughput tracker.</param>
    /// <param name="effectiveUrl">Resolved target URL.</param>
    /// <param name="validator">Resource validator for <c>If-Range</c>.</param>
    public SegmentWorker(
        DownloadEngineOptions options,
        HttpClient httpClient,
        DownloadRequest request,
        PreallocatedPartFile partFile,
        TransferRateTracker rateTracker,
        Uri effectiveUrl,
        RemoteValidator validator)
    {
        _options = options;
        _httpClient = httpClient;
        _request = request;
        _partFile = partFile;
        _rateTracker = rateTracker;
        _effectiveUrl = effectiveUrl;
        _validator = validator;
    }

    /// <summary>
    ///     Streams bytes from an already-opened initial HTTP <paramref name="responseStream"/> into <paramref name="slot"/> (bounded) or sequentially when <paramref name="slot"/> is <see langword="null"/>.
    /// </summary>
    /// <param name="responseStream">Already-open HTTP response body stream starting at byte 0.</param>
    /// <param name="slot">Claimed root segment when ranged transfer is active, or <see langword="null"/> for sequential unresumable streaming.</param>
    /// <param name="cancellationToken">Cancellation token.</param>
    /// <returns>A task completing when the stream finishes or reaches <paramref name="slot"/>'s dynamic upper bound.</returns>
    public async Task StreamExistingResponseAsync(Stream responseStream, SegmentSlot? slot, CancellationToken cancellationToken)
    {
        int bufferSize = Math.Max(_options.SocketReadBufferBytes, _options.DiskCoalesceBufferBytes);
        byte[] buffer = ArrayPool<byte>.Shared.Rent(bufferSize);
        try
        {
            long writeOffset = slot?.ReadCommittedOffset() ?? 0L;
            int buffered = 0;

            while (true)
            {
                cancellationToken.ThrowIfCancellationRequested();
                int maxRead = bufferSize - buffered;
                if (slot is not null)
                {
                    long dynamicEnd = slot.ReadEndOffset();
                    long remaining = dynamicEnd - (writeOffset + buffered);
                    if (remaining <= 0)
                    {
                        break;
                    }

                    if (remaining < maxRead)
                    {
                        maxRead = (int)remaining;
                    }
                }

                int read = await responseStream.ReadAsync(buffer.AsMemory(buffered, maxRead), cancellationToken).ConfigureAwait(false);
                if (read == 0)
                {
                    break;
                }

                buffered += read;
                slot?.AdvanceStreamOffset(writeOffset + buffered);

                if (buffered >= _options.DiskCoalesceBufferBytes)
                {
                    await FlushBufferAsync(buffer, buffered, writeOffset, slot, cancellationToken).ConfigureAwait(false);
                    writeOffset += buffered;
                    buffered = 0;
                }
            }

            if (buffered > 0)
            {
                int writeCount = buffered;
                if (slot is not null)
                {
                    long dynamicEnd = slot.ReadEndOffset();
                    long allowed = Math.Max(0L, dynamicEnd - writeOffset);
                    if (writeCount > allowed)
                    {
                        writeCount = (int)allowed;
                    }
                }

                if (writeCount > 0)
                {
                    await FlushBufferAsync(buffer, writeCount, writeOffset, slot, CancellationToken.None).ConfigureAwait(false);
                }
            }
        }
        finally
        {
            ArrayPool<byte>.Shared.Return(buffer);
        }
    }

    /// <summary>
    ///     Downloads all remaining bytes of <paramref name="slot"/> via ranged <c>GET</c> requests with automatic retries and <c>If-Range</c> verification.
    /// </summary>
    /// <param name="slot">Claimed segment slot to download.</param>
    /// <param name="cancellationToken">Cancellation token.</param>
    /// <returns>A task completing once <paramref name="slot"/> reaches its dynamic upper bound.</returns>
    public async Task DownloadSegmentAsync(SegmentSlot slot, CancellationToken cancellationToken)
    {
        int attempt = 0;
        while (true)
        {
            cancellationToken.ThrowIfCancellationRequested();
            long start = slot.ReadCommittedOffset();
            long end = slot.ReadEndOffset();
            if (start >= end)
            {
                return;
            }

            slot.ResetStreamToCommitted();
            ByteRange requestRange = new(start, end);

            try
            {
                using HttpRequestMessage message = HttpRequestBuilder.CreateRangeGet(
                    _effectiveUrl,
                    _request,
                    requestRange,
                    _validator,
                    _options.DefaultUserAgent);

                using HttpResponseMessage response = await _httpClient
                    .SendAsync(message, HttpCompletionOption.ResponseHeadersRead, cancellationToken)
                    .ConfigureAwait(false);

                if (response.StatusCode == HttpStatusCode.OK && (start > 0 || _validator.ToIfRangeHeaderValue() is not null))
                {
                    throw new TransferProtocolException(
                        TransferFailureCode.RemoteFileChanged,
                        "Remote server returned 200 OK instead of 206 Partial Content; the remote file changed or range resume was rejected.",
                        (int)response.StatusCode,
                        isRetryable: false);
                }

                if (response.StatusCode != HttpStatusCode.PartialContent && response.StatusCode != HttpStatusCode.OK)
                {
                    bool retryable = (int)response.StatusCode >= 500 || response.StatusCode == HttpStatusCode.TooManyRequests;
                    throw new TransferProtocolException(
                        TransferFailureCode.HttpError,
                        $"Server returned HTTP {(int)response.StatusCode} ({response.ReasonPhrase}) for range {requestRange.Start}-{requestRange.InclusiveEnd}.",
                        (int)response.StatusCode,
                        isRetryable: retryable);
                }

                Stream body = await response.Content.ReadAsStreamAsync(cancellationToken).ConfigureAwait(false);
                await using ConfiguredAsyncDisposable bodyScope = body.ConfigureAwait(false);
                await StreamExistingResponseAsync(body, slot, cancellationToken).ConfigureAwait(false);

                if (slot.ReadCommittedOffset() >= slot.ReadEndOffset())
                {
                    return;
                }

                throw new IOException($"Connection closed prematurely at offset {slot.ReadCommittedOffset()} before segment end {slot.ReadEndOffset()}.");
            }
            catch (TransferProtocolException ex) when (!ex.IsRetryable)
            {
                throw;
            }
            catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
            {
                throw;
            }
            catch (Exception ex) when (attempt < _options.MaxRetriesPerSegment && (ex is HttpRequestException or IOException or TransferProtocolException))
            {
                attempt++;
                int backoffMs = Math.Min(4000, 150 * (1 << Math.Min(5, attempt - 1)));
                await Task.Delay(backoffMs, cancellationToken).ConfigureAwait(false);
            }
        }
    }

    /// <summary>Writes <paramref name="count"/> coalesced bytes to disk at <paramref name="fileOffset"/> and updates atomic progress counters.</summary>
    /// <param name="buffer">Pooled byte array.</param>
    /// <param name="count">Valid byte length to write.</param>
    /// <param name="fileOffset">Destination offset in the part file.</param>
    /// <param name="slot">Optional active segment slot whose committed offset is updated.</param>
    /// <param name="cancellationToken">Cancellation token.</param>
    /// <returns>A value task completing once the flush and counter update finish.</returns>
    private async ValueTask FlushBufferAsync(
        byte[] buffer,
        int count,
        long fileOffset,
        SegmentSlot? slot,
        CancellationToken cancellationToken)
    {
        await _partFile.WriteAtAsync(buffer.AsMemory(0, count), fileOffset, cancellationToken).ConfigureAwait(false);
        slot?.AdvanceCommittedOffset(fileOffset + count);
        _rateTracker.RecordBytes(count);
    }
}
