using System.Diagnostics;
using System.Globalization;
using System.Net;
using System.Net.Sockets;
using System.Security.Cryptography;
using System.Text;
using WirePull.Transfers;
using WirePull.Transfers.Abstractions.Engine;
using WirePull.Transfers.Abstractions.Models;
using WirePull.Transfers.Abstractions.Primitives;

string tempRoot = Path.Combine(Path.GetTempPath(), $"wirepull-bench-{Guid.NewGuid():N}");
Directory.CreateDirectory(tempRoot);

try
{
    Console.WriteLine("WirePull Reproducible Loopback Engine Benchmarks");
    Console.WriteLine($"Runtime: .NET {Environment.Version} | OS: {Environment.OSVersion} | CPUs: {Environment.ProcessorCount}");
    Console.WriteLine();

    await RunSaturationBenchmarkAsync(tempRoot).ConfigureAwait(false);
    await RunStragglerWorkStealingBenchmarkAsync(tempRoot).ConfigureAwait(false);
    await RunPauseResumeBenchmarkAsync(tempRoot).ConfigureAwait(false);
}
finally
{
    try
    {
        Directory.Delete(tempRoot, recursive: true);
    }
    catch (IOException)
    {
    }
}

static async Task RunSaturationBenchmarkAsync(string tempRoot)
{
    const long sizeBytes = 512L * 1024 * 1024;
    await using BenchmarkRangeServer server = new(sizeBytes, slowFirstConnectionBytesPerSec: null);

    // Warmup with 16 MiB
    await RunSingleDownloadAsync(server.BaseUri, "/warmup.bin", tempRoot, connections: 8, overrideSize: 16L * 1024 * 1024).ConfigureAwait(false);

    List<double> throughputsMb = [];
    List<double> elapsedMsList = [];
    long peakRssBytes = 0;

    for (int run = 0; run < 3; run++)
    {
        (TimeSpan elapsed, long rssBytes, string destPath) = await RunSingleDownloadAsync(
            server.BaseUri,
            $"/sat-{run}.bin",
            tempRoot,
            connections: 8).ConfigureAwait(false);

        double mibPerSec = (sizeBytes / (1024.0 * 1024.0)) / elapsed.TotalSeconds;
        throughputsMb.Add(mibPerSec);
        elapsedMsList.Add(elapsed.TotalMilliseconds);
        peakRssBytes = Math.Max(peakRssBytes, rssBytes);
        File.Delete(destPath);
    }

    throughputsMb.Sort();
    elapsedMsList.Sort();
    Console.WriteLine(string.Create(
        CultureInfo.InvariantCulture,
        $"[1] 512 MiB 8-Lane Loopback Saturation: median {throughputsMb[1]:0.0} MiB/s ({throughputsMb[1] / 1024.0:0.00} GiB/s) in {elapsedMsList[1]:0.0} ms | peak RSS {peakRssBytes / (1024.0 * 1024.0):0.0} MiB"));
}

static async Task RunStragglerWorkStealingBenchmarkAsync(string tempRoot)
{
    const long sizeBytes = 128L * 1024 * 1024;
    const long slowLaneBytesPerSec = 8L * 1024 * 1024; // 8 MiB/s throttled lane 0

    // Baseline: static 8-chunk split where lane 0 owns 16 MiB at 8 MiB/s => guaranteed >= 2,000 ms stall.
    double fixedChunkMinSeconds = (sizeBytes / 8.0) / slowLaneBytesPerSec;

    List<double> wirePullMs = [];
    long serverBytesSent = 0;

    for (int run = 0; run < 3; run++)
    {
        await using BenchmarkRangeServer server = new(sizeBytes, slowFirstConnectionBytesPerSec: slowLaneBytesPerSec);
        (TimeSpan elapsed, _, string destPath) = await RunSingleDownloadAsync(
            server.BaseUri,
            $"/straggler-{run}.bin",
            tempRoot,
            connections: 8).ConfigureAwait(false);

        wirePullMs.Add(elapsed.TotalMilliseconds);
        serverBytesSent = server.TotalPayloadBytesSent;
        File.Delete(destPath);
    }

    wirePullMs.Sort();
    double medianSec = wirePullMs[1] / 1000.0;
    double speedup = fixedChunkMinSeconds / Math.Max(0.001, medianSec);
    Console.WriteLine(string.Create(
        CultureInfo.InvariantCulture,
        $"[2] 128 MiB Slow-Tail Straggler (lane 0 capped at 8 MiB/s): WirePull work-stealing {wirePullMs[1]:0.0} ms vs fixed-split >= {fixedChunkMinSeconds * 1000.0:0.0} ms ({speedup:0.0}x faster, bytes sent {serverBytesSent / (1024.0 * 1024.0):0.0} MiB)"));
}

static async Task RunPauseResumeBenchmarkAsync(string tempRoot)
{
    const long sizeBytes = 64L * 1024 * 1024;
    await using BenchmarkRangeServer server = new(sizeBytes, slowFirstConnectionBytesPerSec: 12L * 1024 * 1024);

    string outDir = Path.Combine(tempRoot, "resume-test");
    Directory.CreateDirectory(outDir);

    await using IDownloadEngine engine = DownloadEngineFactory.CreateDefault().Create(new DownloadEngineOptions
    {
        DefaultMaxConnections = 4,
        MaxConcurrentDownloads = 1,
    });

    DownloadId id = engine.Enqueue(new DownloadRequest
    {
        Url = new Uri(server.BaseUri, "/resume.bin"),
        DestinationDirectory = outDir,
    });

    // Wait until at least 8 MiB committed, then pause cleanly.
    DateTime pauseDeadline = DateTime.UtcNow + TimeSpan.FromSeconds(10);
    while (DateTime.UtcNow < pauseDeadline)
    {
        if (engine.TryGetSnapshot(id, out DownloadSnapshot? snap) && snap is not null && snap.DownloadedBytes >= 8L * 1024 * 1024)
        {
            break;
        }

        await Task.Delay(15).ConfigureAwait(false);
    }

    await engine.PauseAsync(id).ConfigureAwait(false);
    _ = engine.TryGetSnapshot(id, out DownloadSnapshot? pausedSnap);
    long committedBeforeResume = pausedSnap?.DownloadedBytes ?? 0;

    Stopwatch resumeSw = Stopwatch.StartNew();
    await engine.ResumeAsync(id).ConfigureAwait(false);
    DownloadSnapshot completed = await WaitForCompletionAsync(engine, id).ConfigureAwait(false);
    resumeSw.Stop();

    byte[] actualSha = await ComputeFileSha256Async(completed.DestinationPath).ConfigureAwait(false);
    byte[] expectedSha = ComputePatternSha256(sizeBytes);
    bool hashMatch = actualSha.AsSpan().SequenceEqual(expectedSha);

    Console.WriteLine(string.Create(
        CultureInfo.InvariantCulture,
        $"[3] 64 MiB Crash-Safe Pause/Resume: paused at {committedBeforeResume / (1024.0 * 1024.0):0.0} MiB, resumed to completion in {resumeSw.Elapsed.TotalMilliseconds:0.0} ms, SHA-256 verified={hashMatch}"));

    File.Delete(completed.DestinationPath);
}

static async Task<(TimeSpan Elapsed, long RssBytes, string DestinationPath)> RunSingleDownloadAsync(
    Uri baseUri,
    string path,
    string tempRoot,
    int connections,
    long? overrideSize = null)
{
    string outDir = Path.Combine(tempRoot, Guid.NewGuid().ToString("N"));
    Directory.CreateDirectory(outDir);

    await using IDownloadEngine engine = DownloadEngineFactory.CreateDefault().Create(new DownloadEngineOptions
    {
        DefaultMaxConnections = connections,
        MaxConcurrentDownloads = 1,
    });

    string query = overrideSize.HasValue ? $"?size={overrideSize.Value}" : string.Empty;
    Stopwatch sw = Stopwatch.StartNew();
    DownloadId id = engine.Enqueue(new DownloadRequest
    {
        Url = new Uri(baseUri, path + query),
        DestinationDirectory = outDir,
    });

    DownloadSnapshot completed = await WaitForCompletionAsync(engine, id).ConfigureAwait(false);
    sw.Stop();
    long rss = ReadLinuxVmRssBytes();
    return (sw.Elapsed, rss, completed.DestinationPath);
}

static async Task<DownloadSnapshot> WaitForCompletionAsync(IDownloadEngine engine, DownloadId id)
{
    DateTime deadline = DateTime.UtcNow + TimeSpan.FromSeconds(30);
    while (DateTime.UtcNow < deadline)
    {
        if (engine.TryGetSnapshot(id, out DownloadSnapshot? snap) && snap is not null)
        {
            if (snap.Status == TransferStatus.Completed)
            {
                return snap;
            }

            if (snap.Status == TransferStatus.Failed)
            {
                throw new InvalidOperationException($"Benchmark download failed: {snap.Failure?.Message}");
            }
        }

        await Task.Delay(10).ConfigureAwait(false);
    }

    throw new TimeoutException("Timed out waiting for benchmark download.");
}

static long ReadLinuxVmRssBytes()
{
    try
    {
        foreach (string line in File.ReadLines("/proc/self/status"))
        {
            if (line.StartsWith("VmRSS:", StringComparison.Ordinal))
            {
                string[] parts = line.Split(' ', StringSplitOptions.RemoveEmptyEntries);
                if (parts.Length >= 2 && long.TryParse(parts[1], NumberStyles.Integer, CultureInfo.InvariantCulture, out long kb))
                {
                    return kb * 1024L;
                }
            }
        }
    }
    catch (IOException)
    {
    }

    return Environment.WorkingSet;
}

static async Task<byte[]> ComputeFileSha256Async(string path)
{
    await using FileStream fs = File.OpenRead(path);
    return await SHA256.HashDataAsync(fs).ConfigureAwait(false);
}

static byte[] ComputePatternSha256(long totalBytes)
{
    byte[] block = BenchmarkRangeServer.CreatePatternBlock();
    using IncrementalHash hash = IncrementalHash.CreateHash(HashAlgorithmName.SHA256);
    long remaining = totalBytes;
    while (remaining > 0)
    {
        int chunk = (int)Math.Min(block.Length, remaining);
        hash.AppendData(block, 0, chunk);
        remaining -= chunk;
    }

    return hash.GetHashAndReset();
}

/// <summary>Zero-allocation loopback HTTP/1.1 range server supporting deterministic byte patterns and optional single-lane throttling.</summary>
internal sealed class BenchmarkRangeServer : IAsyncDisposable
{
    private const int PatternBlockSize = 256 * 1024;
    private static readonly byte[] PatternBlock = CreatePatternBlock();

    private readonly TcpListener _listener;
    private readonly long _defaultSize;
    private readonly long? _slowFirstConnectionBytesPerSec;
    private readonly CancellationTokenSource _cts = new();
    private readonly Task _acceptLoop;
    private int _connectionCounter;
    private long _totalPayloadBytesSent;

    public BenchmarkRangeServer(long defaultSize, long? slowFirstConnectionBytesPerSec)
    {
        _defaultSize = defaultSize;
        _slowFirstConnectionBytesPerSec = slowFirstConnectionBytesPerSec;
        _listener = new TcpListener(IPAddress.Loopback, 0);
        _listener.Start(backlog: 64);
        int port = ((IPEndPoint)_listener.LocalEndpoint).Port;
        BaseUri = new Uri($"http://127.0.0.1:{port}/");
        _acceptLoop = Task.Run(AcceptLoopAsync);
    }

    public Uri BaseUri { get; }

    public long TotalPayloadBytesSent => Volatile.Read(ref _totalPayloadBytesSent);

    public static byte[] CreatePatternBlock()
    {
        byte[] block = new byte[PatternBlockSize];
        for (int i = 0; i < block.Length; i++)
        {
            block[i] = (byte)((i * 31 + 17) & 0xFF);
        }

        return block;
    }

    public async ValueTask DisposeAsync()
    {
        await _cts.CancelAsync().ConfigureAwait(false);
        _listener.Stop();
        try
        {
            await _acceptLoop.ConfigureAwait(false);
        }
        catch (OperationCanceledException)
        {
        }
        catch (SocketException)
        {
        }

        _cts.Dispose();
    }

    private async Task AcceptLoopAsync()
    {
        while (!_cts.IsCancellationRequested)
        {
            TcpClient client;
            try
            {
                client = await _listener.AcceptTcpClientAsync(_cts.Token).ConfigureAwait(false);
            }
            catch (OperationCanceledException)
            {
                break;
            }
            catch (SocketException)
            {
                break;
            }

            client.NoDelay = true;
            int connIndex = Interlocked.Increment(ref _connectionCounter);
            _ = Task.Run(() => HandleClientAsync(client, connIndex, _cts.Token), CancellationToken.None);
        }
    }

    private async Task HandleClientAsync(TcpClient client, int connIndex, CancellationToken ct)
    {
        using (client)
        await using (NetworkStream stream = client.GetStream())
        {
            try
            {
                byte[] headerBuf = new byte[4096];
                while (!ct.IsCancellationRequested)
                {
                    int headerLen = await ReadHttpHeaderAsync(stream, headerBuf, ct).ConfigureAwait(false);
                    if (headerLen <= 0)
                    {
                        break;
                    }

                    string headerText = Encoding.ASCII.GetString(headerBuf, 0, headerLen);
                    string[] lines = headerText.Split("\r\n", StringSplitOptions.RemoveEmptyEntries);
                    if (lines.Length == 0)
                    {
                        break;
                    }

                    string[] reqParts = lines[0].Split(' ');
                    string target = reqParts.Length >= 2 ? reqParts[1] : "/";
                    long totalSize = ParseSizeOverride(target) ?? _defaultSize;

                    long start = 0;
                    long end = totalSize - 1;
                    bool isPartial = false;

                    for (int i = 1; i < lines.Length; i++)
                    {
                        if (lines[i].StartsWith("Range:", StringComparison.OrdinalIgnoreCase))
                        {
                            string spec = lines[i]["Range:".Length..].Trim();
                            if (spec.StartsWith("bytes=", StringComparison.OrdinalIgnoreCase))
                            {
                                string[] bounds = spec["bytes=".Length..].Split('-');
                                if (bounds.Length == 2 && long.TryParse(bounds[0], NumberStyles.Integer, CultureInfo.InvariantCulture, out long s))
                                {
                                    start = s;
                                    if (!string.IsNullOrEmpty(bounds[1]) && long.TryParse(bounds[1], NumberStyles.Integer, CultureInfo.InvariantCulture, out long e))
                                    {
                                        end = Math.Min(e, totalSize - 1);
                                    }

                                    isPartial = true;
                                }
                            }
                        }
                    }

                    long length = Math.Max(0, end - start + 1);
                    string responseHeaders = isPartial
                        ? $"HTTP/1.1 206 Partial Content\r\nContent-Length: {length}\r\nContent-Range: bytes {start}-{end}/{totalSize}\r\nAccept-Ranges: bytes\r\nETag: \"bench-v1\"\r\nConnection: keep-alive\r\n\r\n"
                        : $"HTTP/1.1 200 OK\r\nContent-Length: {length}\r\nAccept-Ranges: bytes\r\nETag: \"bench-v1\"\r\nConnection: keep-alive\r\n\r\n";

                    byte[] respBytes = Encoding.ASCII.GetBytes(responseHeaders);
                    await stream.WriteAsync(respBytes, ct).ConfigureAwait(false);

                    long? throttleBps = connIndex == 1 ? _slowFirstConnectionBytesPerSec : null;
                    await WritePatternRangeAsync(stream, start, length, throttleBps, ct).ConfigureAwait(false);
                }
            }
            catch (IOException)
            {
            }
            catch (SocketException)
            {
            }
            catch (OperationCanceledException)
            {
            }
        }
    }

    private async Task WritePatternRangeAsync(NetworkStream stream, long startOffset, long length, long? throttleBps, CancellationToken ct)
    {
        long offset = startOffset;
        long remaining = length;
        long sentOnThisRequest = 0;
        Stopwatch? sw = throttleBps.HasValue ? Stopwatch.StartNew() : null;
        int maxChunk = throttleBps.HasValue ? 64 * 1024 : PatternBlockSize;

        while (remaining > 0)
        {
            int blockOffset = (int)(offset % PatternBlockSize);
            int chunk = (int)Math.Min(Math.Min(PatternBlockSize - blockOffset, remaining), maxChunk);
            await stream.WriteAsync(PatternBlock.AsMemory(blockOffset, chunk), ct).ConfigureAwait(false);

            offset += chunk;
            remaining -= chunk;
            sentOnThisRequest += chunk;
            Interlocked.Add(ref _totalPayloadBytesSent, chunk);

            if (throttleBps is { } bps && sw is not null)
            {
                double expectedMs = (sentOnThisRequest * 1000.0) / bps;
                double aheadMs = expectedMs - sw.Elapsed.TotalMilliseconds;
                if (aheadMs >= 2.0)
                {
                    await Task.Delay((int)aheadMs, ct).ConfigureAwait(false);
                }
            }
        }
    }

    private static async Task<int> ReadHttpHeaderAsync(NetworkStream stream, byte[] buffer, CancellationToken ct)
    {
        int total = 0;
        while (total < buffer.Length)
        {
            int read = await stream.ReadAsync(buffer.AsMemory(total, buffer.Length - total), ct).ConfigureAwait(false);
            if (read == 0)
            {
                return 0;
            }

            total += read;
            for (int i = 3; i < total; i++)
            {
                if (buffer[i - 3] == '\r' && buffer[i - 2] == '\n' && buffer[i - 1] == '\r' && buffer[i] == '\n')
                {
                    return i + 1;
                }
            }
        }

        return total;
    }

    private static long? ParseSizeOverride(string target)
    {
        int q = target.IndexOf("?size=", StringComparison.Ordinal);
        if (q < 0)
        {
            return null;
        }

        string val = target[(q + 6)..];
        return long.TryParse(val, NumberStyles.Integer, CultureInfo.InvariantCulture, out long sz) ? sz : null;
    }
}
