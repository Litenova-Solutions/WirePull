using WirePull.Transfers.Abstractions.Engine;
using WirePull.Transfers.Abstractions.Models;
using WirePull.Transfers.Abstractions.Primitives;

namespace WirePull.Linux.Host;

/// <summary>
///     Deterministic in-memory <see cref="IDownloadEngine"/> supplying rich multi-segment snapshots exclusively for headless <c>--dump-frame --demo</c> visual inspection.
/// </summary>
internal sealed class DemoDownloadEngine : IDownloadEngine
{
    /// <summary>Static demo snapshots covering Active, Paused, Completed, and Failed states.</summary>
    private readonly List<DownloadSnapshot> _snapshots;

    /// <summary>Initializes realistic multi-segment demo snapshots.</summary>
    public DemoDownloadEngine()
    {
        DateTimeOffset now = DateTimeOffset.UtcNow;
        double[] activeSpark =
        [
            48e6, 62e6, 84e6, 98e6, 112e6, 124e6, 130e6, 138e6, 141e6, 136e6,
            144e6, 149e6, 152e6, 147e6, 154e6, 158e6, 151e6, 146e6, 153e6, 160e6,
            162e6, 159e6, 155e6, 161e6, 164e6, 158e6, 162e6, 165e6, 160e6, 163e6,
        ];

        long isoTotal = 4_509_715_660L;
        long segSize = isoTotal / 8;
        List<SegmentSnapshot> activeSegments =
        [
            new() { Index = 0, StartOffset = 0, CurrentOffset = segSize, EndOffset = segSize, IsActive = false },
            new() { Index = 1, StartOffset = segSize, CurrentOffset = segSize + (long)(segSize * 0.86), EndOffset = segSize * 2, IsActive = true },
            new() { Index = 2, StartOffset = segSize * 2, CurrentOffset = (segSize * 2) + (long)(segSize * 0.72), EndOffset = segSize * 3, IsActive = true },
            new() { Index = 3, StartOffset = segSize * 3, CurrentOffset = (segSize * 3) + (long)(segSize * 0.64), EndOffset = segSize * 4, IsActive = true },
            new() { Index = 4, StartOffset = segSize * 4, CurrentOffset = (segSize * 4) + (long)(segSize * 0.58), EndOffset = segSize * 5, IsActive = true },
            new() { Index = 5, StartOffset = segSize * 5, CurrentOffset = (segSize * 5) + (long)(segSize * 0.45), EndOffset = segSize * 6, IsActive = true },
            new() { Index = 6, StartOffset = segSize * 6, CurrentOffset = (segSize * 6) + (long)(segSize * 0.31), EndOffset = segSize * 7, IsActive = true },
            new() { Index = 7, StartOffset = segSize * 7, CurrentOffset = (segSize * 7) + (long)(segSize * 0.19), EndOffset = isoTotal, IsActive = true },
        ];
        long isoDownloaded = activeSegments.Sum(static s => s.CurrentOffset - s.StartOffset);

        _snapshots =
        [
            new DownloadSnapshot
            {
                Id = DownloadId.New(),
                Url = new Uri("https://releases.ubuntu.com/24.04.2/ubuntu-24.04.2-desktop-amd64.iso"),
                FileName = "ubuntu-24.04.2-desktop-amd64.iso",
                DestinationPath = "/home/user/Downloads/ubuntu-24.04.2-desktop-amd64.iso",
                Status = TransferStatus.Downloading,
                TotalBytes = isoTotal,
                DownloadedBytes = isoDownloaded,
                Rate = new TransferRate(163_400_000.0),
                EstimatedRemaining = TimeSpan.FromSeconds(12),
                SupportsResume = true,
                ActiveConnections = 7,
                MaxConnections = 8,
                Segments = activeSegments,
                RateHistory = activeSpark,
                CreatedAtUtc = now.AddMinutes(-2),
            },
            new DownloadSnapshot
            {
                Id = DownloadId.New(),
                Url = new Uri("https://cdn.kernel.org/pub/linux/kernel/v6.x/linux-6.13.4.tar.xz"),
                FileName = "linux-6.13.4.tar.xz",
                DestinationPath = "/home/user/Downloads/linux-6.13.4.tar.xz",
                Status = TransferStatus.Downloading,
                TotalBytes = 152_400_000L,
                DownloadedBytes = 118_900_000L,
                Rate = new TransferRate(42_800_000.0),
                EstimatedRemaining = TimeSpan.FromSeconds(1),
                SupportsResume = true,
                ActiveConnections = 4,
                MaxConnections = 8,
                Segments =
                [
                    new() { Index = 0, StartOffset = 0, CurrentOffset = 38_100_000, EndOffset = 38_100_000, IsActive = false },
                    new() { Index = 1, StartOffset = 38_100_000, CurrentOffset = 72_000_000, EndOffset = 76_200_000, IsActive = true },
                    new() { Index = 2, StartOffset = 76_200_000, CurrentOffset = 104_000_000, EndOffset = 114_300_000, IsActive = true },
                    new() { Index = 3, StartOffset = 114_300_000, CurrentOffset = 135_000_000, EndOffset = 152_400_000, IsActive = true },
                ],
                RateHistory = activeSpark,
                CreatedAtUtc = now.AddMinutes(-1),
            },
            new DownloadSnapshot
            {
                Id = DownloadId.New(),
                Url = new Uri("https://huggingface.co/models/qwen2.5-coder-32b-q4_k_m.gguf"),
                FileName = "qwen2.5-coder-32b-q4_k_m.gguf",
                DestinationPath = "/home/user/Downloads/qwen2.5-coder-32b-q4_k_m.gguf",
                Status = TransferStatus.Paused,
                TotalBytes = 19_850_000_000L,
                DownloadedBytes = 7_420_000_000L,
                Rate = TransferRate.Zero,
                EstimatedRemaining = null,
                SupportsResume = true,
                ActiveConnections = 0,
                MaxConnections = 8,
                Segments =
                [
                    new() { Index = 0, StartOffset = 0, CurrentOffset = 4_962_500_000L, EndOffset = 4_962_500_000L, IsActive = false },
                    new() { Index = 1, StartOffset = 4_962_500_000L, CurrentOffset = 7_420_000_000L, EndOffset = 19_850_000_000L, IsActive = false },
                ],
                RateHistory = [],
                CreatedAtUtc = now.AddHours(-1),
            },
            new DownloadSnapshot
            {
                Id = DownloadId.New(),
                Url = new Uri("https://download.blender.org/release/Blender4.3/blender-4.3.2-linux-x64.tar.xz"),
                FileName = "blender-4.3.2-linux-x64.tar.xz",
                DestinationPath = "/home/user/Downloads/blender-4.3.2-linux-x64.tar.xz",
                Status = TransferStatus.Completed,
                TotalBytes = 1_480_000_000L,
                DownloadedBytes = 1_480_000_000L,
                Rate = TransferRate.Zero,
                EstimatedRemaining = null,
                SupportsResume = true,
                ActiveConnections = 0,
                MaxConnections = 8,
                Segments = [],
                RateHistory = [],
                CreatedAtUtc = now.AddHours(-3),
                CompletedAtUtc = now.AddHours(-3).AddSeconds(14),
            },
            new DownloadSnapshot
            {
                Id = DownloadId.New(),
                Url = new Uri("https://builds.dotnet.microsoft.com/dotnet/Sdk/11.0.101/dotnet-sdk-11.0.101-linux-x64.tar.gz"),
                FileName = "dotnet-sdk-11.0.101-linux-x64.tar.gz",
                DestinationPath = "/home/user/Downloads/dotnet-sdk-11.0.101-linux-x64.tar.gz",
                Status = TransferStatus.Completed,
                TotalBytes = 231_800_000L,
                DownloadedBytes = 231_800_000L,
                Rate = TransferRate.Zero,
                EstimatedRemaining = null,
                SupportsResume = true,
                ActiveConnections = 0,
                MaxConnections = 8,
                Segments = [],
                RateHistory = [],
                CreatedAtUtc = now.AddHours(-5),
                CompletedAtUtc = now.AddHours(-5).AddSeconds(3),
            },
            new DownloadSnapshot
            {
                Id = DownloadId.New(),
                Url = new Uri("https://mirror.example.org/releases/expired-token-archive.zip"),
                FileName = "expired-token-archive.zip",
                DestinationPath = "/home/user/Downloads/expired-token-archive.zip",
                Status = TransferStatus.Failed,
                TotalBytes = 640_000_000L,
                DownloadedBytes = 128_000_000L,
                Rate = TransferRate.Zero,
                EstimatedRemaining = null,
                SupportsResume = true,
                ActiveConnections = 0,
                MaxConnections = 8,
                Segments = [],
                RateHistory = [],
                CreatedAtUtc = now.AddHours(-6),
                Failure = new TransferFailure
                {
                    Code = TransferFailureCode.HttpError,
                    Message = "Server returned HTTP 403 (Forbidden).",
                    HttpStatusCode = 403,
                    IsRetryable = false,
                },
            },
        ];
    }

    /// <inheritdoc />
    public event Action? StateChanged
    {
        add { }
        remove { }
    }

    /// <inheritdoc />
    public DownloadId Enqueue(DownloadRequest request)
        => DownloadId.New();

    /// <inheritdoc />
    public DownloadId Restore(DownloadRestoreRequest request)
        => request.Id;

    /// <inheritdoc />
    public ValueTask PauseAsync(DownloadId id, CancellationToken cancellationToken = default)
        => ValueTask.CompletedTask;

    /// <inheritdoc />
    public ValueTask ResumeAsync(DownloadId id, CancellationToken cancellationToken = default)
        => ValueTask.CompletedTask;

    /// <inheritdoc />
    public ValueTask CancelAsync(DownloadId id, bool deletePartialFiles = false, CancellationToken cancellationToken = default)
        => ValueTask.CompletedTask;

    /// <inheritdoc />
    public ValueTask RemoveAsync(DownloadId id, bool deleteFile = false, CancellationToken cancellationToken = default)
        => ValueTask.CompletedTask;

    /// <inheritdoc />
    public bool TryGetSnapshot(DownloadId id, out DownloadSnapshot? snapshot)
    {
        for (int i = 0; i < _snapshots.Count; i++)
        {
            if (_snapshots[i].Id == id)
            {
                snapshot = _snapshots[i];
                return true;
            }
        }

        snapshot = null;
        return false;
    }

    /// <inheritdoc />
    public IReadOnlyList<DownloadSnapshot> GetSnapshots()
        => _snapshots;

    /// <inheritdoc />
    public ValueTask DisposeAsync()
        => ValueTask.CompletedTask;
}
