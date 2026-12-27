using System.Globalization;
using System.Net;
using System.Net.Sockets;
using System.Text;

namespace WirePull.Tests;

/// <summary>
///     Minimal local HTTP/1.1 range server supporting deterministic per-connection throttling, If-Range validation, and non-range fallback testing.
/// </summary>
internal sealed class LocalRangeHttpServer : IAsyncDisposable
{
    private readonly TcpListener _listener;
    private readonly CancellationTokenSource _cts = new();
    private readonly Task _acceptLoop;
    private readonly Lock _rangeLock = new();
    private readonly List<(long Start, long EndInclusive)> _requestedRanges = [];
    private int _requestCount;
    private long _totalBytesSent;

    public LocalRangeHttpServer(byte[] payload)
    {
        Payload = payload;
        _listener = new TcpListener(IPAddress.Loopback, 0);
        _listener.Start();
        Port = ((IPEndPoint)_listener.LocalEndpoint).Port;
        _acceptLoop = Task.Run(() => AcceptLoopAsync(_cts.Token), CancellationToken.None);
    }

    public int Port { get; }

    public byte[] Payload { get; set; }

    public string ETag { get; set; } = "\"v1-etag\"";

    public bool SupportRanges { get; set; } = true;

    public int BytesPerSecondPerConnection { get; set; }

    public string? ContentDispositionFileName { get; set; }

    public int RequestCount => Volatile.Read(ref _requestCount);

    public long TotalBytesSent => Volatile.Read(ref _totalBytesSent);

    public IReadOnlyList<(long Start, long EndInclusive)> GetRequestedRanges()
    {
        lock (_rangeLock)
        {
            return [.. _requestedRanges];
        }
    }

    public void ClearRequestedRanges()
    {
        lock (_rangeLock)
        {
            _requestedRanges.Clear();
        }
    }

    public Uri GetFileUri(string path = "/artifact.bin")
        => new($"http://127.0.0.1:{Port}{path}");

    public async ValueTask DisposeAsync()
    {
        await _cts.CancelAsync();
        _listener.Stop();
        try
        {
            await _acceptLoop;
        }
        catch (OperationCanceledException)
        {
        }
        catch (SocketException)
        {
        }

        _cts.Dispose();
    }

    private async Task AcceptLoopAsync(CancellationToken cancellationToken)
    {
        while (!cancellationToken.IsCancellationRequested)
        {
            TcpClient client;
            try
            {
                client = await _listener.AcceptTcpClientAsync(cancellationToken);
            }
            catch (OperationCanceledException)
            {
                break;
            }
            catch (SocketException)
            {
                break;
            }

            _ = Task.Run(() => HandleClientAsync(client, cancellationToken), CancellationToken.None);
        }
    }

    private async Task HandleClientAsync(TcpClient client, CancellationToken cancellationToken)
    {
        using (client)
        await using (NetworkStream stream = client.GetStream())
        {
            try
            {
                string? requestText = await ReadHeadersAsync(stream, cancellationToken);
                if (string.IsNullOrEmpty(requestText))
                {
                    return;
                }

                Interlocked.Increment(ref _requestCount);
                Dictionary<string, string> headers = ParseHeaders(requestText);
                byte[] payload = Payload;
                string etag = ETag;

                long start = 0L;
                long endInclusive = payload.Length - 1L;
                bool rangeRequested = SupportRanges && headers.TryGetValue("Range", out string? rangeHeader) && TryParseRange(rangeHeader, payload.Length, out start, out endInclusive);
                if (rangeRequested && headers.TryGetValue("If-Range", out string? ifRange) && !string.Equals(ifRange.Trim(), etag, StringComparison.Ordinal))
                {
                    rangeRequested = false;
                }

                if (rangeRequested)
                {
                    lock (_rangeLock)
                    {
                        _requestedRanges.Add((start, endInclusive));
                    }
                }

                long sendStart = rangeRequested ? start : 0L;
                long sendEndInclusive = rangeRequested ? endInclusive : payload.Length - 1L;
                long contentLength = sendEndInclusive >= sendStart ? (sendEndInclusive - sendStart + 1L) : 0L;

                StringBuilder responseHeaders = new();
                responseHeaders.Append(rangeRequested ? "HTTP/1.1 206 Partial Content\r\n" : "HTTP/1.1 200 OK\r\n");
                responseHeaders.Append("Connection: close\r\n");
                responseHeaders.Append("Content-Type: application/octet-stream\r\n");
                responseHeaders.Append(CultureInfo.InvariantCulture, $"Content-Length: {contentLength}\r\n");
                responseHeaders.Append(CultureInfo.InvariantCulture, $"ETag: {etag}\r\n");

                if (SupportRanges)
                {
                    responseHeaders.Append("Accept-Ranges: bytes\r\n");
                }

                if (rangeRequested)
                {
                    responseHeaders.Append(CultureInfo.InvariantCulture, $"Content-Range: bytes {sendStart}-{sendEndInclusive}/{payload.Length}\r\n");
                }

                if (!string.IsNullOrWhiteSpace(ContentDispositionFileName))
                {
                    responseHeaders.Append(CultureInfo.InvariantCulture, $"Content-Disposition: attachment; filename=\"{ContentDispositionFileName}\"\r\n");
                }

                responseHeaders.Append("\r\n");
                byte[] headerBytes = Encoding.ASCII.GetBytes(responseHeaders.ToString());
                await stream.WriteAsync(headerBytes, cancellationToken);

                int chunkSize = BytesPerSecondPerConnection > 0 ? 32 * 1024 : 256 * 1024;
                long sent = 0L;
                long startTimestamp = System.Diagnostics.Stopwatch.GetTimestamp();

                while (sent < contentLength && !cancellationToken.IsCancellationRequested)
                {
                    int toSend = (int)Math.Min(chunkSize, contentLength - sent);
                    await stream.WriteAsync(payload.AsMemory((int)(sendStart + sent), toSend), cancellationToken);
                    sent += toSend;
                    Interlocked.Add(ref _totalBytesSent, toSend);

                    if (BytesPerSecondPerConnection > 0)
                    {
                        double expectedSeconds = (double)sent / BytesPerSecondPerConnection;
                        double elapsedSeconds = System.Diagnostics.Stopwatch.GetElapsedTime(startTimestamp).TotalSeconds;
                        double delaySeconds = expectedSeconds - elapsedSeconds;
                        if (delaySeconds > 0.002)
                        {
                            await Task.Delay(TimeSpan.FromSeconds(delaySeconds), cancellationToken);
                        }
                    }
                }
            }
            catch (OperationCanceledException)
            {
            }
            catch (IOException)
            {
            }
        }
    }

    private static async Task<string?> ReadHeadersAsync(NetworkStream stream, CancellationToken cancellationToken)
    {
        byte[] buffer = new byte[8192];
        int total = 0;
        while (total < buffer.Length)
        {
            int read = await stream.ReadAsync(buffer.AsMemory(total, buffer.Length - total), cancellationToken);
            if (read == 0)
            {
                return null;
            }

            total += read;
            if (total >= 4 && buffer.AsSpan(0, total).IndexOf("\r\n\r\n"u8) >= 0)
            {
                return Encoding.ASCII.GetString(buffer, 0, total);
            }
        }

        return null;
    }

    private static Dictionary<string, string> ParseHeaders(string raw)
    {
        Dictionary<string, string> dict = new(StringComparer.OrdinalIgnoreCase);
        string[] lines = raw.Split("\r\n", StringSplitOptions.RemoveEmptyEntries);
        for (int i = 1; i < lines.Length; i++)
        {
            int colon = lines[i].IndexOf(':');
            if (colon > 0)
            {
                string key = lines[i][..colon].Trim();
                string value = lines[i][(colon + 1)..].Trim();
                dict[key] = value;
            }
        }

        return dict;
    }

    private static bool TryParseRange(string header, int totalLength, out long start, out long endInclusive)
    {
        start = 0;
        endInclusive = totalLength - 1;
        if (!header.StartsWith("bytes=", StringComparison.OrdinalIgnoreCase))
        {
            return false;
        }

        string spec = header["bytes=".Length..].Trim();
        int dash = spec.IndexOf('-');
        if (dash <= 0)
        {
            return false;
        }

        if (!long.TryParse(spec[..dash], NumberStyles.Integer, CultureInfo.InvariantCulture, out start))
        {
            return false;
        }

        string endPart = spec[(dash + 1)..];
        if (string.IsNullOrEmpty(endPart))
        {
            endInclusive = totalLength - 1;
        }
        else if (!long.TryParse(endPart, NumberStyles.Integer, CultureInfo.InvariantCulture, out endInclusive))
        {
            return false;
        }

        endInclusive = Math.Min(endInclusive, totalLength - 1);
        return start >= 0 && start <= endInclusive;
    }
}
