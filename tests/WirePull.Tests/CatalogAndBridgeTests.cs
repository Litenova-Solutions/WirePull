using System.Buffers.Binary;
using System.Text;
using System.Text.Json;
using WirePull.Bridge;
using WirePull.Bridge.Abstractions.Browser;
using WirePull.Bridge.Abstractions.Ipc;
using WirePull.Bridge.Abstractions.Models;
using WirePull.Catalog;
using WirePull.Catalog.Abstractions.Models;
using WirePull.Catalog.Abstractions.Storage;
using WirePull.Transfers.Abstractions.Models;
using WirePull.Transfers.Abstractions.Primitives;
using Xunit;

namespace WirePull.Tests;

public sealed class CatalogAndBridgeTests : IDisposable
{
    private readonly string _tempDir;

    public CatalogAndBridgeTests()
    {
        _tempDir = Path.Combine(Path.GetTempPath(), $"wirepull-cat-bridge-{Guid.NewGuid():N}");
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
    public void CatalogStore_RoundTripsEntriesAndSettingsAtomically()
    {
        CatalogPaths paths = new()
        {
            CatalogFilePath = Path.Combine(_tempDir, "data", "catalog.json"),
            SettingsFilePath = Path.Combine(_tempDir, "config", "settings.json"),
        };

        IDownloadCatalogStore store = DownloadCatalogStoreFactory.CreateDefault().Create(paths);
        Assert.Empty(store.LoadEntries());

        DownloadId id = DownloadId.New();
        DateTimeOffset created = new(2026, 12, 27, 10, 0, 0, TimeSpan.Zero);
        CatalogEntry entry = new()
        {
            Id = id,
            Url = new Uri("https://example.com/archive.tar.zst"),
            EffectiveUrl = new Uri("https://cdn.example.com/archive.tar.zst"),
            FileName = "archive.tar.zst",
            DestinationPath = Path.Combine(_tempDir, "archive.tar.zst"),
            Status = TransferStatus.Paused,
            TotalBytes = 10_485_760,
            DownloadedBytes = 2_097_152,
            SupportsResume = true,
            CreatedAtUtc = created,
            Referer = "https://example.com/downloads",
            UserAgent = "WirePullTest/1.0",
        };

        store.SaveEntries([entry]);
        IReadOnlyList<CatalogEntry> loaded = store.LoadEntries();
        Assert.Single(loaded);
        Assert.Equal(id, loaded[0].Id);
        Assert.Equal("archive.tar.zst", loaded[0].FileName);
        Assert.Equal(2_097_152, loaded[0].DownloadedBytes);
        Assert.Equal("https://example.com/downloads", loaded[0].Referer);

        WirePullSettings settings = new()
        {
            DefaultDownloadDirectory = Path.Combine(_tempDir, "dl"),
            DefaultMaxConnections = 12,
            MaxConcurrentDownloads = 6,
            PromptOnBrowserCapture = true,
            ThemeName = "Light",
            KeepAliveWhileDownloading = false,
        };

        store.SaveSettings(settings);
        WirePullSettings loadedSettings = store.LoadSettings();
        Assert.Equal(settings.DefaultDownloadDirectory, loadedSettings.DefaultDownloadDirectory);
        Assert.Equal(12, loadedSettings.DefaultMaxConnections);
        Assert.Equal(6, loadedSettings.MaxConcurrentDownloads);
        Assert.True(loadedSettings.PromptOnBrowserCapture);
        Assert.Equal("Light", loadedSettings.ThemeName);
        Assert.False(loadedSettings.KeepAliveWhileDownloading);
    }

    [Fact]
    public async Task UnixSocketBridge_ForwardsBatchUrlsAndReturnsAck()
    {
        string socketPath = Path.Combine(_tempDir, "wirepull.sock");
        BridgeFactory factory = BridgeFactory.CreateDefault();

        List<BridgeRequest> received = [];
        await using IInstanceBridgeServer server = factory.CreateServer(socketPath);
        server.Start((req, _) =>
        {
            received.Add(req);
            return ValueTask.FromResult(new BridgeResponse
            {
                Accepted = true,
                Message = "Queued",
                AddedCount = req.Items.Count,
            });
        });

        IInstanceBridgeClient client = factory.CreateClient(socketPath);
        BridgeResponse? response = await client.TrySendAsync(
            new BridgeRequest
            {
                Command = "add",
                ActivateWindow = true,
                Items =
                [
                    new BridgeUrlItem { Url = "https://example.com/a.iso", Referer = "https://example.com/" },
                    new BridgeUrlItem { Url = "https://example.com/b.iso", Cookies = "sid=abc" },
                ],
            },
            TimeSpan.FromSeconds(5));

        Assert.NotNull(response);
        Assert.True(response.Accepted);
        Assert.Equal(2, response.AddedCount);
        Assert.Single(received);
        Assert.Equal(2, received[0].Items.Count);
        Assert.Equal("sid=abc", received[0].Items[1].Cookies);
    }

    [Fact]
    public async Task NativeMessagingHost_Decodes4ByteLengthPrefixedFrameAndWritesResponse()
    {
        INativeMessagingHost host = BridgeFactory.CreateDefault().CreateNativeMessagingHost();

        string json = """{"command":"add","url":"https://example.com/video.mp4","referer":"https://example.com/watch","cookies":"auth=1"}""";
        byte[] payload = Encoding.UTF8.GetBytes(json);
        byte[] frame = new byte[4 + payload.Length];
        BinaryPrimitives.WriteUInt32LittleEndian(frame, (uint)payload.Length);
        payload.CopyTo(frame.AsSpan(4));

        using MemoryStream input = new(frame);
        using MemoryStream output = new();

        BridgeRequest? captured = null;
        await host.RunAsync(input, output, (req, _) =>
        {
            captured = req;
            return ValueTask.FromResult(new BridgeResponse
            {
                Accepted = true,
                Message = "Started",
                AddedCount = req.Items.Count,
            });
        });

        Assert.NotNull(captured);
        Assert.Single(captured.Items);
        Assert.Equal("https://example.com/video.mp4", captured.Items[0].Url);
        Assert.Equal("auth=1", captured.Items[0].Cookies);

        byte[] outBytes = output.ToArray();
        Assert.True(outBytes.Length > 4);
        uint outLen = BinaryPrimitives.ReadUInt32LittleEndian(outBytes);
        Assert.Equal((uint)(outBytes.Length - 4), outLen);
        using JsonDocument doc = JsonDocument.Parse(outBytes.AsMemory(4));
        Assert.True(doc.RootElement.GetProperty("accepted").GetBoolean());
        Assert.Equal(1, doc.RootElement.GetProperty("addedCount").GetInt32());
    }

    [Fact]
    public void BrowserManifestInstaller_WritesAllChromiumFamilyManifests()
    {
        IBrowserManifestInstaller installer = BridgeFactory.CreateDefault().CreateBrowserManifestInstaller();
        string fakeExe = Path.Combine(_tempDir, "wirepull");
        BrowserManifestInstallResult result = installer.InstallChromiumFamily(
            fakeExe,
            ["abcdefghijklmnopabcdefghijklmnop"],
            _tempDir);

        Assert.Equal("solutions.litenova.wirepull", result.HostName);
        Assert.Equal(5, result.InstalledPaths.Count);

        foreach (string path in result.InstalledPaths)
        {
            Assert.True(File.Exists(path), $"Expected manifest at {path}");
            using JsonDocument doc = JsonDocument.Parse(File.ReadAllText(path));
            Assert.Equal("solutions.litenova.wirepull", doc.RootElement.GetProperty("name").GetString());
            Assert.Equal(Path.GetFullPath(fakeExe), doc.RootElement.GetProperty("path").GetString());
            Assert.Equal("stdio", doc.RootElement.GetProperty("type").GetString());
            string[] allowed = doc.RootElement.GetProperty("allowed_origins")
                .EnumerateArray()
                .Select(static e => e.GetString() ?? string.Empty)
                .ToArray();
            Assert.Contains("chrome-extension://gelojoplgdnholgoehmidliobjbpfakp/", allowed);
            Assert.Contains("chrome-extension://abcdefghijklmnopabcdefghijklmnop/", allowed);
        }
    }

    [Fact]
    public void BrowserManifestInstaller_InstallsOfficialChromeWebStoreOriginByDefault()
    {
        IBrowserManifestInstaller installer = BridgeFactory.CreateDefault().CreateBrowserManifestInstaller();
        string fakeExe = Path.Combine(_tempDir, "wirepull");
        BrowserManifestInstallResult result = installer.InstallChromiumFamily(fakeExe, [], _tempDir);

        Assert.Contains("chrome-extension://gelojoplgdnholgoehmidliobjbpfakp/", installer.OfficialExtensionOrigins);
        Assert.Equal(5, result.InstalledPaths.Count);

        using JsonDocument doc = JsonDocument.Parse(File.ReadAllText(result.InstalledPaths[0]));
        JsonElement origins = doc.RootElement.GetProperty("allowed_origins");
        Assert.Single(origins.EnumerateArray());
        Assert.Equal("chrome-extension://gelojoplgdnholgoehmidliobjbpfakp/", origins[0].GetString());
    }

    [Fact]
    public void BrowserManifestInstaller_DeduplicatesAndNormalizesMultipleOrigins()
    {
        IBrowserManifestInstaller installer = BridgeFactory.CreateDefault().CreateBrowserManifestInstaller();
        string fakeExe = Path.Combine(_tempDir, "wirepull");
        BrowserManifestInstallResult result = installer.InstallChromiumFamily(
            fakeExe,
            [
                "abcdefghijklmnopabcdefghijklmnop",
                "chrome-extension://abcdefghijklmnopabcdefghijklmnop",
                "chrome-extension://zzzzzzzzzzzzzzzzzzzzzzzzzzzzzzzz/",
            ],
            _tempDir);

        using JsonDocument doc = JsonDocument.Parse(File.ReadAllText(result.InstalledPaths[0]));
        JsonElement origins = doc.RootElement.GetProperty("allowed_origins");
        Assert.Equal(2 + installer.OfficialExtensionOrigins.Count, origins.GetArrayLength());
    }
}
