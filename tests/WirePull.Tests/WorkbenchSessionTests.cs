using WirePull.Catalog;
using WirePull.Catalog.Abstractions.Models;
using WirePull.Catalog.Abstractions.Storage;
using WirePull.Transfers;
using WirePull.Transfers.Abstractions.Engine;
using WirePull.Transfers.Abstractions.Models;
using WirePull.Workbench;
using WirePull.Workbench.Abstractions;
using WirePull.Workbench.Abstractions.Models;
using Xunit;

namespace WirePull.Tests;

public sealed class WorkbenchSessionTests : IDisposable
{
    private readonly string _tempDir;

    public WorkbenchSessionTests()
    {
        _tempDir = Path.Combine(Path.GetTempPath(), $"wirepull-wb-{Guid.NewGuid():N}");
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
    public async Task WorkbenchSession_BatchAddFilterSearchAndThemePersistenceWorkEndToEnd()
    {
        CatalogPaths paths = new()
        {
            CatalogFilePath = Path.Combine(_tempDir, "catalog.json"),
            SettingsFilePath = Path.Combine(_tempDir, "settings.json"),
        };

        IDownloadCatalogStore store = DownloadCatalogStoreFactory.CreateDefault().Create(paths);
        store.SaveSettings(new WirePullSettings
        {
            DefaultDownloadDirectory = Path.Combine(_tempDir, "downloads"),
            ThemeName = "Dark",
        });

        await using IDownloadEngine engine = DownloadEngineFactory.CreateDefault().Create();
        IWorkbenchSession session = WorkbenchFactory.CreateDefault().Create(engine, store, restorePersistedEntries: true);

        // Open modal, paste multiple links (with duplicate + comment), start paused.
        session.OpenAddUrlsDialog();
        session.AppendAddUrlsText("# comment line\nhttps://example.com/alpha.iso\nhttps://example.com/beta.tar.gz\nhttps://example.com/alpha.iso");
        Assert.Equal(2, session.AddDialog.DetectedUrlCount);

        session.ToggleAddUrlsStartPaused();
        int added = session.SubmitAddUrls();
        Assert.Equal(2, added);
        Assert.Equal(WorkbenchDialogKind.None, session.ActiveDialog);
        Assert.Equal(2, session.Summary.AllCount);
        Assert.Equal(2, session.Summary.PausedCount);

        // Filter and search
        session.SetFilter(DownloadFilter.Paused);
        Assert.Equal(2, session.VisibleRows.Count);
        session.SetFilter(DownloadFilter.Completed);
        Assert.Empty(session.VisibleRows);
        session.SetFilter(DownloadFilter.All);

        session.SetSearchFocused(true);
        foreach (char c in "beta")
        {
            session.AppendSearchChar(c);
        }

        Assert.Single(session.VisibleRows);
        Assert.Equal("beta.tar.gz", session.VisibleRows[0].FileName);
        session.ClearSearch();
        Assert.Equal(2, session.VisibleRows.Count);

        // Toggle theme and verify persistence
        session.ToggleTheme();
        Assert.Equal(UiThemeKind.Light, session.Theme);

        WirePullSettings saved = store.LoadSettings();
        Assert.Equal("Light", saved.ThemeName);

        IReadOnlyList<CatalogEntry> persistedEntries = store.LoadEntries();
        Assert.Equal(2, persistedEntries.Count);
    }

    [Fact]
    public async Task WorkbenchSession_ExternalItemsDownloadFromLocalServerToCompletion()
    {
        byte[] payload = new byte[512 * 1024];
        new Random(42).NextBytes(payload);
        await using LocalRangeHttpServer server = new(payload);

        CatalogPaths paths = new()
        {
            CatalogFilePath = Path.Combine(_tempDir, "catalog.json"),
            SettingsFilePath = Path.Combine(_tempDir, "settings.json"),
        };

        IDownloadCatalogStore store = DownloadCatalogStoreFactory.CreateDefault().Create(paths);
        store.SaveSettings(new WirePullSettings
        {
            DefaultDownloadDirectory = Path.Combine(_tempDir, "dl"),
        });

        await using IDownloadEngine engine = DownloadEngineFactory.CreateDefault().Create();
        IWorkbenchSession session = WorkbenchFactory.CreateDefault().Create(engine, store, restorePersistedEntries: false);

        int started = session.AcceptExternalItems([new IncomingDownloadItem { Url = server.GetFileUri("/package.bin").AbsoluteUri }]);
        Assert.Equal(1, started);

        DateTime deadline = DateTime.UtcNow + TimeSpan.FromSeconds(10);
        while (DateTime.UtcNow < deadline && session.Summary.CompletedCount < 1)
        {
            await Task.Delay(25);
        }

        Assert.Equal(1, session.Summary.CompletedCount);
        Assert.NotNull(session.SelectedDownload);
        Assert.Equal(TransferStatus.Completed, session.SelectedDownload.Status);
        Assert.True(File.Exists(session.SelectedDownload.DestinationPath));
    }

    [Fact]
    public async Task WorkbenchSession_AcceptExternalItemsWithIds_RaisesSingleCompletionAndSupportsFocus()
    {
        byte[] payload = new byte[256 * 1024];
        new Random(7).NextBytes(payload);
        await using LocalRangeHttpServer server = new(payload);

        CatalogPaths paths = new()
        {
            CatalogFilePath = Path.Combine(_tempDir, "catalog.json"),
            SettingsFilePath = Path.Combine(_tempDir, "settings.json"),
        };

        IDownloadCatalogStore store = DownloadCatalogStoreFactory.CreateDefault().Create(paths);
        store.SaveSettings(new WirePullSettings
        {
            DefaultDownloadDirectory = Path.Combine(_tempDir, "dl-focused"),
        });

        await using IDownloadEngine engine = DownloadEngineFactory.CreateDefault().Create();
        IWorkbenchSession session = WorkbenchFactory.CreateDefault().Create(engine, store, restorePersistedEntries: false);

        List<DownloadSnapshot> completedEvents = [];
        session.DownloadCompleted += snap =>
        {
            lock (completedEvents)
            {
                completedEvents.Add(snap);
            }
        };

        // Filter away from All before adding to verify FocusDownload resets filter and selects the ID.
        session.SetFilter(DownloadFilter.Paused);
        session.SetSearchFocused(true);
        session.AppendSearchChar('z');

        var ids = session.AcceptExternalItemsWithIds([new IncomingDownloadItem { Url = server.GetFileUri("/focused.bin").AbsoluteUri }]);
        Assert.Single(ids);

        DateTime deadline = DateTime.UtcNow + TimeSpan.FromSeconds(10);
        while (DateTime.UtcNow < deadline)
        {
            DownloadSnapshot? snap = session.GetDownload(ids[0]);
            if (snap is { Status: TransferStatus.Completed })
            {
                break;
            }

            await Task.Delay(25);
        }

        // Wait briefly to confirm completion fires once even after additional refreshes.
        session.RefreshFromEngine();
        await Task.Delay(50);

        DownloadSnapshot? finalSnap = session.GetDownload(ids[0]);
        Assert.NotNull(finalSnap);
        Assert.Equal(TransferStatus.Completed, finalSnap.Status);
        Assert.Single(completedEvents);
        Assert.Equal(ids[0], completedEvents[0].Id);

        session.FocusDownload(ids[0]);
        Assert.Equal(DownloadFilter.All, session.ActiveFilter);
        Assert.Equal(string.Empty, session.SearchQuery);
        Assert.NotNull(session.SelectedDownload);
        Assert.Equal(ids[0], session.SelectedDownload.Id);
    }

    [Fact]
    public async Task WorkbenchSession_AboutDialogMetadataAndCopyInfoFollowStandardTemplate()
    {
        CatalogPaths paths = new()
        {
            CatalogFilePath = Path.Combine(_tempDir, "catalog.json"),
            SettingsFilePath = Path.Combine(_tempDir, "settings.json"),
        };

        IDownloadCatalogStore store = DownloadCatalogStoreFactory.CreateDefault().Create(paths);
        await using IDownloadEngine engine = DownloadEngineFactory.CreateDefault().Create();
        IWorkbenchSession session = WorkbenchFactory.CreateDefault().Create(engine, store, restorePersistedEntries: false);

        session.OpenAboutDialog();
        Assert.Equal(WorkbenchDialogKind.About, session.ActiveDialog);

        string summary = session.CopyAboutInfo();
        Assert.Contains("WirePull 0.1.0", summary, StringComparison.Ordinal);
        Assert.Contains("Developed by LiteNova Solutions", summary, StringComparison.Ordinal);
        Assert.Contains("Runtime: .NET 11 Native AOT", summary, StringComparison.Ordinal);
        Assert.Contains("License: MIT", summary, StringComparison.Ordinal);

        session.CloseDialog();
        Assert.Equal(WorkbenchDialogKind.None, session.ActiveDialog);
    }
}
