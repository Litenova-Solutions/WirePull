using System.Security.Cryptography;
using WirePull.Transfers;
using WirePull.Transfers.Abstractions.Engine;
using WirePull.Transfers.Abstractions.Models;
using WirePull.Transfers.Abstractions.Primitives;
using Xunit;

namespace WirePull.Tests;

public sealed class TransferEngineTests : IDisposable
{
    private readonly string _tempDir;

    public TransferEngineTests()
    {
        _tempDir = Path.Combine(Path.GetTempPath(), $"wirepull-tests-{Guid.NewGuid():N}");
        Directory.CreateDirectory(_tempDir);
    }

    public void Dispose()
    {
        try
        {
            if (Directory.Exists(_tempDir))
            {
                Directory.Delete(_tempDir, recursive: true);
            }
        }
        catch (IOException)
        {
        }
    }

    [Fact]
    public async Task ParallelWorkStealing_CompletesThrottledTransferWithExactHashAndMultipleSegments()
    {
        byte[] payload = CreateDeterministicPayload(4 * 1024 * 1024);
        byte[] expectedHash = SHA256.HashData(payload);

        await using LocalRangeHttpServer server = new(payload)
        {
            BytesPerSecondPerConnection = 1024 * 1024,
            ContentDispositionFileName = "ubuntu-sample.iso",
        };

        await using IDownloadEngine engine = DownloadEngineFactory.CreateDefault().Create(new DownloadEngineOptions
        {
            DefaultMaxConnections = 6,
            MinSegmentSplitBytes = 256 * 1024,
            DiskCoalesceBufferBytes = 128 * 1024,
            StateCheckpointInterval = TimeSpan.FromMilliseconds(200),
        });

        DownloadId id = engine.Enqueue(new DownloadRequest
        {
            Url = server.GetFileUri("/download"),
            DestinationDirectory = _tempDir,
        });

        DownloadSnapshot finished = await WaitForTerminalAsync(engine, id, TimeSpan.FromSeconds(15));
        Assert.Equal(TransferStatus.Completed, finished.Status);
        Assert.Equal("ubuntu-sample.iso", finished.FileName);
        Assert.True(finished.SupportsResume);
        Assert.True(finished.Segments.Count > 1, $"Expected work stealing to split into multiple segments, got {finished.Segments.Count}.");
        Assert.Equal(payload.Length, finished.DownloadedBytes);
        Assert.True(File.Exists(finished.DestinationPath));
        Assert.False(File.Exists(finished.DestinationPath + ".wirepull.part"));
        Assert.False(File.Exists(finished.DestinationPath + ".wirepull.state"));

        byte[] actualHash = SHA256.HashData(await File.ReadAllBytesAsync(finished.DestinationPath));
        Assert.Equal(expectedHash, actualHash);
    }

    [Fact]
    public async Task PauseAndRestoreAcrossFreshEngine_ResumesWithoutRedownloadingAndMatchesSha256()
    {
        byte[] payload = CreateDeterministicPayload(3 * 1024 * 1024);
        byte[] expectedHash = SHA256.HashData(payload);

        await using LocalRangeHttpServer server = new(payload)
        {
            BytesPerSecondPerConnection = 768 * 1024,
        };

        DownloadEngineOptions options = new()
        {
            DefaultMaxConnections = 4,
            MinSegmentSplitBytes = 256 * 1024,
            DiskCoalesceBufferBytes = 64 * 1024,
            StateCheckpointInterval = TimeSpan.FromMilliseconds(150),
        };

        DownloadSnapshot pausedSnapshot;
        await using (IDownloadEngine firstEngine = DownloadEngineFactory.CreateDefault().Create(options))
        {
            DownloadId id = firstEngine.Enqueue(new DownloadRequest
            {
                Url = server.GetFileUri("/weights.bin"),
                DestinationDirectory = _tempDir,
            });

            await WaitUntilAsync(() =>
                firstEngine.TryGetSnapshot(id, out DownloadSnapshot? snap)
                && snap is not null
                && snap.DownloadedBytes >= 512 * 1024, TimeSpan.FromSeconds(10));

            await firstEngine.PauseAsync(id);
            Assert.True(firstEngine.TryGetSnapshot(id, out DownloadSnapshot? afterPause));
            pausedSnapshot = afterPause!;
            Assert.Equal(TransferStatus.Paused, pausedSnapshot.Status);
            Assert.True(pausedSnapshot.DownloadedBytes >= 512 * 1024);
            Assert.True(File.Exists(pausedSnapshot.DestinationPath + ".wirepull.part"));
            Assert.True(File.Exists(pausedSnapshot.DestinationPath + ".wirepull.state"));
        }

        // Simulate full process restart: open a brand new engine, restore, and resume.
        server.ClearRequestedRanges();
        server.BytesPerSecondPerConnection = 0;
        await using IDownloadEngine secondEngine = DownloadEngineFactory.CreateDefault().Create(options);
        DownloadId restoredId = secondEngine.Restore(new DownloadRestoreRequest
        {
            Id = pausedSnapshot.Id,
            Url = pausedSnapshot.Url,
            DestinationPath = pausedSnapshot.DestinationPath,
            Status = TransferStatus.Paused,
            TotalBytes = pausedSnapshot.TotalBytes,
            DownloadedBytes = pausedSnapshot.DownloadedBytes,
            SupportsResume = pausedSnapshot.SupportsResume,
        });

        Assert.True(secondEngine.TryGetSnapshot(restoredId, out DownloadSnapshot? restoredBeforeResume));
        Assert.True(restoredBeforeResume!.DownloadedBytes >= 512 * 1024);

        await secondEngine.ResumeAsync(restoredId);
        DownloadSnapshot completed = await WaitForTerminalAsync(secondEngine, restoredId, TimeSpan.FromSeconds(10));

        Assert.Equal(TransferStatus.Completed, completed.Status);
        IReadOnlyList<(long Start, long EndInclusive)> resumeRanges = server.GetRequestedRanges();
        Assert.NotEmpty(resumeRanges);
        Assert.All(resumeRanges, range => Assert.True(range.Start > 0, $"Resume must never re-request from byte 0 (saw {range.Start}-{range.EndInclusive})."));
        byte[] actualHash = SHA256.HashData(await File.ReadAllBytesAsync(completed.DestinationPath));
        Assert.Equal(expectedHash, actualHash);
    }

    [Fact]
    public async Task ResumeWhenRemoteETagChanged_FailsExplicitlyWithRemoteFileChanged()
    {
        byte[] payload = CreateDeterministicPayload(2 * 1024 * 1024);
        await using LocalRangeHttpServer server = new(payload)
        {
            BytesPerSecondPerConnection = 512 * 1024,
            ETag = "\"etag-v1\"",
        };

        await using IDownloadEngine engine = DownloadEngineFactory.CreateDefault().Create(new DownloadEngineOptions
        {
            DefaultMaxConnections = 2,
            MinSegmentSplitBytes = 512 * 1024,
            DiskCoalesceBufferBytes = 64 * 1024,
        });

        DownloadId id = engine.Enqueue(new DownloadRequest
        {
            Url = server.GetFileUri("/changing.bin"),
            DestinationDirectory = _tempDir,
        });

        await WaitUntilAsync(() =>
            engine.TryGetSnapshot(id, out DownloadSnapshot? snap)
            && snap is not null
            && snap.DownloadedBytes >= 256 * 1024, TimeSpan.FromSeconds(10));

        await engine.PauseAsync(id);

        // Mutate ETag on the remote server so If-Range rejects 206 and returns 200 OK.
        server.ETag = "\"etag-v2\"";
        server.BytesPerSecondPerConnection = 0;
        await engine.ResumeAsync(id);

        DownloadSnapshot failed = await WaitForTerminalAsync(engine, id, TimeSpan.FromSeconds(10));
        Assert.Equal(TransferStatus.Failed, failed.Status);
        Assert.NotNull(failed.Failure);
        Assert.Equal(TransferFailureCode.RemoteFileChanged, failed.Failure.Code);
    }

    [Fact]
    public async Task ServerWithoutRangeSupport_StreamsSequentiallyAndMatchesSha256()
    {
        byte[] payload = CreateDeterministicPayload(1024 * 1024);
        byte[] expectedHash = SHA256.HashData(payload);

        await using LocalRangeHttpServer server = new(payload)
        {
            SupportRanges = false,
        };

        await using IDownloadEngine engine = DownloadEngineFactory.CreateDefault().Create();
        DownloadId id = engine.Enqueue(new DownloadRequest
        {
            Url = server.GetFileUri("/no-range.bin"),
            DestinationDirectory = _tempDir,
        });

        DownloadSnapshot completed = await WaitForTerminalAsync(engine, id, TimeSpan.FromSeconds(10));
        Assert.Equal(TransferStatus.Completed, completed.Status);
        Assert.False(completed.SupportsResume);
        Assert.Equal(1, server.RequestCount);

        byte[] actualHash = SHA256.HashData(await File.ReadAllBytesAsync(completed.DestinationPath));
        Assert.Equal(expectedHash, actualHash);
    }

    [Fact]
    public async Task CorruptSidecarCrc_FailsExplicitlyWithCorruptResumeState()
    {
        byte[] payload = CreateDeterministicPayload(2 * 1024 * 1024);
        await using LocalRangeHttpServer server = new(payload)
        {
            BytesPerSecondPerConnection = 512 * 1024,
        };

        await using IDownloadEngine engine = DownloadEngineFactory.CreateDefault().Create(new DownloadEngineOptions
        {
            DefaultMaxConnections = 2,
            DiskCoalesceBufferBytes = 64 * 1024,
        });

        DownloadId id = engine.Enqueue(new DownloadRequest
        {
            Url = server.GetFileUri("/corrupt.bin"),
            DestinationDirectory = _tempDir,
        });

        await WaitUntilAsync(() =>
            engine.TryGetSnapshot(id, out DownloadSnapshot? snap)
            && snap is not null
            && snap.DownloadedBytes >= 256 * 1024, TimeSpan.FromSeconds(10));

        await engine.PauseAsync(id);
        Assert.True(engine.TryGetSnapshot(id, out DownloadSnapshot? paused));
        string sidecarPath = paused!.DestinationPath + ".wirepull.state";
        byte[] sidecarBytes = await File.ReadAllBytesAsync(sidecarPath);
        sidecarBytes[10] ^= 0xFF;
        await File.WriteAllBytesAsync(sidecarPath, sidecarBytes);

        await engine.ResumeAsync(id);
        DownloadSnapshot failed = await WaitForTerminalAsync(engine, id, TimeSpan.FromSeconds(10));
        Assert.Equal(TransferStatus.Failed, failed.Status);
        Assert.NotNull(failed.Failure);
        Assert.Equal(TransferFailureCode.CorruptResumeState, failed.Failure.Code);
    }

    [Fact]
    public async Task UnthrottledLoopback64MiB_CompletesCleanlyAtHighSpeed()
    {
        byte[] payload = CreateDeterministicPayload(64 * 1024 * 1024);
        byte[] expectedHash = SHA256.HashData(payload);

        await using LocalRangeHttpServer server = new(payload);
        await using IDownloadEngine engine = DownloadEngineFactory.CreateDefault().Create(new DownloadEngineOptions
        {
            DefaultMaxConnections = 8,
            DiskCoalesceBufferBytes = 512 * 1024,
            MinSegmentSplitBytes = 1024 * 1024,
        });

        DownloadId id = engine.Enqueue(new DownloadRequest
        {
            Url = server.GetFileUri("/fast-64m.bin"),
            DestinationDirectory = _tempDir,
        });

        DownloadSnapshot completed = await WaitForTerminalAsync(engine, id, TimeSpan.FromSeconds(15));
        Assert.Equal(TransferStatus.Completed, completed.Status);
        Assert.Equal(payload.Length, completed.DownloadedBytes);

        byte[] actualHash = SHA256.HashData(await File.ReadAllBytesAsync(completed.DestinationPath));
        Assert.Equal(expectedHash, actualHash);
    }

    private static byte[] CreateDeterministicPayload(int length)
    {
        byte[] data = new byte[length];
        for (int i = 0; i < length; i++)
        {
            data[i] = (byte)((i * 31 + (i >> 8) * 17) & 0xFF);
        }

        return data;
    }

    private static async Task<DownloadSnapshot> WaitForTerminalAsync(IDownloadEngine engine, DownloadId id, TimeSpan timeout)
    {
        DateTime deadline = DateTime.UtcNow + timeout;
        while (DateTime.UtcNow < deadline)
        {
            if (engine.TryGetSnapshot(id, out DownloadSnapshot? snap)
                && snap is not null
                && snap.Status is TransferStatus.Completed or TransferStatus.Failed or TransferStatus.Canceled)
            {
                return snap;
            }

            await Task.Delay(25);
        }

        _ = engine.TryGetSnapshot(id, out DownloadSnapshot? last);
        throw new TimeoutException($"Download {id} did not reach a terminal state within {timeout}. Last status: {last?.Status}, downloaded: {last?.DownloadedBytes}/{last?.TotalBytes}.");
    }

    private static async Task WaitUntilAsync(Func<bool> predicate, TimeSpan timeout)
    {
        DateTime deadline = DateTime.UtcNow + timeout;
        while (DateTime.UtcNow < deadline)
        {
            if (predicate())
            {
                return;
            }

            await Task.Delay(20);
        }

        throw new TimeoutException($"Condition was not met within {timeout}.");
    }
}
