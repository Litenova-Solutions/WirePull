using System.Globalization;
using WirePull.Catalog.Abstractions.Models;
using WirePull.Catalog.Abstractions.Storage;
using WirePull.Transfers.Abstractions.Engine;
using WirePull.Transfers.Abstractions.Models;
using WirePull.Transfers.Abstractions.Primitives;
using WirePull.Workbench.Abstractions;
using WirePull.Workbench.Abstractions.Models;
using WirePull.Workbench.Formatting;
using WirePull.Workbench.Parsing;

namespace WirePull.Workbench.State;

/// <summary>
///     Stateful OS-agnostic UI coordinator bridging <see cref="IDownloadEngine"/> and <see cref="IDownloadCatalogStore"/> into immutable view projections.
/// </summary>
internal sealed class WorkbenchSession : IWorkbenchSession
{
    /// <summary>Live transfer engine.</summary>
    private readonly IDownloadEngine _engine;

    /// <summary>Atomic catalog and settings persistence store.</summary>
    private readonly IDownloadCatalogStore _catalogStore;

    /// <summary>Lock synchronizing UI state mutations against background engine callbacks.</summary>
    private readonly Lock _sync = new();

    /// <summary>Tracked HTTP referer and user-agent headers keyed by download ID for catalog persistence.</summary>
    private readonly Dictionary<DownloadId, (string? Referer, string? UserAgent)> _headerMetadata = [];

    /// <summary>Last observed transfer status per download used to fire one-shot completion/failure transitions.</summary>
    private readonly Dictionary<DownloadId, TransferStatus> _lastKnownStatuses = [];

    /// <summary>Current persisted user settings.</summary>
    private WirePullSettings _settings;

    /// <summary>Current visible filtered rows.</summary>
    private List<DownloadRowView> _visibleRows = [];

    /// <summary>Currently selected download identifier.</summary>
    private DownloadId _selectedId = DownloadId.Empty;

    /// <summary>Current selected download snapshot.</summary>
    private DownloadSnapshot? _selectedDownload;

    /// <summary>Active sidebar filter category.</summary>
    private DownloadFilter _activeFilter = DownloadFilter.All;

    /// <summary>Cached aggregate summary metrics.</summary>
    private FilterCountSummary _summary;

    /// <summary>Current search query string.</summary>
    private string _searchQuery = string.Empty;

    /// <summary>Whether search input is currently focused.</summary>
    private bool _isSearchFocused;

    /// <summary>Whether the left sidebar is visible.</summary>
    private bool _isSidebarVisible = true;

    /// <summary>Whether the bottom inspector panel is visible.</summary>
    private bool _isInspectorVisible = true;

    /// <summary>Active color theme.</summary>
    private UiThemeKind _theme;

    /// <summary>Active modal dialog kind.</summary>
    private WorkbenchDialogKind _activeDialog;

    /// <summary>Current Add URLs input buffer.</summary>
    private string _addUrlsInput = string.Empty;

    /// <summary>Whether newly submitted URLs from the dialog should start paused.</summary>
    private bool _addUrlsStartPaused;

    /// <summary>Optional validation error displayed inside the Add URLs dialog.</summary>
    private string? _addUrlsError;

    /// <summary>Transient status bar notice.</summary>
    private string _statusNotice = "Ready";

    /// <summary>Initializes the workbench session, loads settings, optionally restores persisted entries, and subscribes to engine events.</summary>
    /// <param name="engine">Live transfer engine.</param>
    /// <param name="catalogStore">Catalog and settings store.</param>
    /// <param name="restorePersistedEntries">Whether to restore saved entries into <paramref name="engine"/>.</param>
    public WorkbenchSession(IDownloadEngine engine, IDownloadCatalogStore catalogStore, bool restorePersistedEntries)
    {
        _engine = engine;
        _catalogStore = catalogStore;
        _settings = catalogStore.LoadSettings();
        _theme = _settings.ThemeName.Contains("Light", StringComparison.OrdinalIgnoreCase)
            ? UiThemeKind.Light
            : UiThemeKind.Dark;

        if (restorePersistedEntries)
        {
            IReadOnlyList<CatalogEntry> entries = catalogStore.LoadEntries();
            for (int i = 0; i < entries.Count; i++)
            {
                CatalogEntry entry = entries[i];
                _headerMetadata[entry.Id] = (entry.Referer, entry.UserAgent);
                DownloadId restoredId = _engine.Restore(entry.ToRestoreRequest());
                _lastKnownStatuses[restoredId] = _engine.TryGetSnapshot(restoredId, out DownloadSnapshot? restoredSnap) && restoredSnap is not null
                    ? restoredSnap.Status
                    : entry.Status;
            }
        }

        _engine.StateChanged += RefreshFromEngine;
        _ = RebuildProjectionsLocked();
    }

    /// <inheritdoc />
    public event Action? Changed;

    /// <inheritdoc />
    public event Action<DownloadSnapshot>? DownloadCompleted;

    /// <inheritdoc />
    public event Action<DownloadSnapshot>? DownloadFailed;

    /// <inheritdoc />
    public IReadOnlyList<DownloadRowView> VisibleRows
    {
        get
        {
            lock (_sync)
            {
                return _visibleRows;
            }
        }
    }

    /// <inheritdoc />
    public DownloadSnapshot? SelectedDownload
    {
        get
        {
            lock (_sync)
            {
                return _selectedDownload;
            }
        }
    }

    /// <inheritdoc />
    public DownloadFilter ActiveFilter
    {
        get
        {
            lock (_sync)
            {
                return _activeFilter;
            }
        }
    }

    /// <inheritdoc />
    public FilterCountSummary Summary
    {
        get
        {
            lock (_sync)
            {
                return _summary;
            }
        }
    }

    /// <inheritdoc />
    public string SearchQuery
    {
        get
        {
            lock (_sync)
            {
                return _searchQuery;
            }
        }
    }

    /// <inheritdoc />
    public bool IsSearchFocused
    {
        get
        {
            lock (_sync)
            {
                return _isSearchFocused;
            }
        }
    }

    /// <inheritdoc />
    public bool IsSidebarVisible
    {
        get
        {
            lock (_sync)
            {
                return _isSidebarVisible;
            }
        }
    }

    /// <inheritdoc />
    public bool IsInspectorVisible
    {
        get
        {
            lock (_sync)
            {
                return _isInspectorVisible;
            }
        }
    }

    /// <inheritdoc />
    public UiThemeKind Theme
    {
        get
        {
            lock (_sync)
            {
                return _theme;
            }
        }
    }

    /// <inheritdoc />
    public WorkbenchDialogKind ActiveDialog
    {
        get
        {
            lock (_sync)
            {
                return _activeDialog;
            }
        }
    }

    /// <inheritdoc />
    public AddUrlsDialogView AddDialog
    {
        get
        {
            lock (_sync)
            {
                return new AddUrlsDialogView
                {
                    InputText = _addUrlsInput,
                    DestinationDirectory = _settings.DefaultDownloadDirectory,
                    StartPaused = _addUrlsStartPaused,
                    DetectedUrlCount = UrlListParser.ExtractHttpUrls(_addUrlsInput).Count,
                    ErrorMessage = _addUrlsError,
                };
            }
        }
    }

    /// <inheritdoc />
    public WirePullSettings Settings
    {
        get
        {
            lock (_sync)
            {
                return _settings;
            }
        }
    }

    /// <inheritdoc />
    public string StatusNotice
    {
        get
        {
            lock (_sync)
            {
                return _statusNotice;
            }
        }
    }

    /// <inheritdoc />
    public bool HasActiveDownloads
    {
        get
        {
            lock (_sync)
            {
                return _summary.ActiveCount > 0;
            }
        }
    }

    /// <inheritdoc />
    public void SetFilter(DownloadFilter filter)
    {
        lock (_sync)
        {
            _activeFilter = filter;
            RebuildProjectionsLocked();
        }

        RaiseChanged();
    }

    /// <inheritdoc />
    public void SelectDownload(DownloadId id)
    {
        lock (_sync)
        {
            _selectedId = id;
            _ = RebuildProjectionsLocked();
        }

        RaiseChanged();
    }

    /// <inheritdoc />
    public DownloadSnapshot? GetDownload(DownloadId id)
        => id.IsValid && _engine.TryGetSnapshot(id, out DownloadSnapshot? snapshot) ? snapshot : null;

    /// <inheritdoc />
    public void FocusDownload(DownloadId id)
    {
        if (!id.IsValid)
        {
            return;
        }

        lock (_sync)
        {
            _activeFilter = DownloadFilter.All;
            _searchQuery = string.Empty;
            _isSearchFocused = false;
            _activeDialog = WorkbenchDialogKind.None;
            _selectedId = id;
            _ = RebuildProjectionsLocked();
        }

        RaiseChanged();
    }

    /// <inheritdoc />
    public void MoveSelection(int delta)
    {
        lock (_sync)
        {
            if (_visibleRows.Count == 0)
            {
                return;
            }

            int currentIndex = -1;
            for (int i = 0; i < _visibleRows.Count; i++)
            {
                if (_visibleRows[i].Id == _selectedId)
                {
                    currentIndex = i;
                    break;
                }
            }

            int nextIndex = currentIndex < 0
                ? (delta >= 0 ? 0 : _visibleRows.Count - 1)
                : Math.Clamp(currentIndex + delta, 0, _visibleRows.Count - 1);

            _selectedId = _visibleRows[nextIndex].Id;
            RebuildProjectionsLocked();
        }

        RaiseChanged();
    }

    /// <inheritdoc />
    public async ValueTask TogglePauseResumeSelectedAsync(CancellationToken cancellationToken = default)
    {
        DownloadSnapshot? selected = SelectedDownload;
        if (selected is null)
        {
            return;
        }

        await TogglePauseResumeAsync(selected.Id, cancellationToken).ConfigureAwait(false);
    }

    /// <inheritdoc />
    public async ValueTask TogglePauseResumeAsync(DownloadId id, CancellationToken cancellationToken = default)
    {
        if (!_engine.TryGetSnapshot(id, out DownloadSnapshot? target) || target is null)
        {
            return;
        }

        if (target.Status is TransferStatus.Downloading or TransferStatus.Probing or TransferStatus.Queued)
        {
            await _engine.PauseAsync(target.Id, cancellationToken).ConfigureAwait(false);
            SetNotice($"Paused {target.FileName}");
        }
        else if (target.Status is TransferStatus.Paused or TransferStatus.Failed or TransferStatus.Canceled)
        {
            await _engine.ResumeAsync(target.Id, cancellationToken).ConfigureAwait(false);
            SetNotice($"Resumed {target.FileName}");
        }

        PersistCatalog();
    }

    /// <inheritdoc />
    public async ValueTask CancelDownloadAsync(DownloadId id, bool deletePartialFiles = true, CancellationToken cancellationToken = default)
    {
        if (!_engine.TryGetSnapshot(id, out DownloadSnapshot? target) || target is null)
        {
            return;
        }

        await _engine.CancelAsync(target.Id, deletePartialFiles, cancellationToken).ConfigureAwait(false);
        SetNotice($"Canceled {target.FileName}");
        PersistCatalog();
    }

    /// <inheritdoc />
    public async ValueTask PauseAllAsync(CancellationToken cancellationToken = default)
    {
        IReadOnlyList<DownloadSnapshot> all = _engine.GetSnapshots();
        int count = 0;
        for (int i = 0; i < all.Count; i++)
        {
            if (all[i].Status is TransferStatus.Downloading or TransferStatus.Probing or TransferStatus.Queued)
            {
                await _engine.PauseAsync(all[i].Id, cancellationToken).ConfigureAwait(false);
                count++;
            }
        }

        if (count > 0)
        {
            SetNotice($"Paused {count} transfer(s)");
            PersistCatalog();
        }
    }

    /// <inheritdoc />
    public async ValueTask ResumeAllAsync(CancellationToken cancellationToken = default)
    {
        IReadOnlyList<DownloadSnapshot> all = _engine.GetSnapshots();
        int count = 0;
        for (int i = 0; i < all.Count; i++)
        {
            if (all[i].Status is TransferStatus.Paused or TransferStatus.Failed or TransferStatus.Canceled)
            {
                await _engine.ResumeAsync(all[i].Id, cancellationToken).ConfigureAwait(false);
                count++;
            }
        }

        if (count > 0)
        {
            SetNotice($"Resumed {count} transfer(s)");
            PersistCatalog();
        }
    }

    /// <inheritdoc />
    public async ValueTask RemoveSelectedAsync(bool deleteFile = false, CancellationToken cancellationToken = default)
    {
        DownloadSnapshot? selected = SelectedDownload;
        if (selected is null)
        {
            return;
        }

        await _engine.RemoveAsync(selected.Id, deleteFile, cancellationToken).ConfigureAwait(false);
        lock (_sync)
        {
            _ = _headerMetadata.Remove(selected.Id);
            _statusNotice = deleteFile ? $"Deleted {selected.FileName}" : $"Removed {selected.FileName}";
            RebuildProjectionsLocked();
        }

        PersistCatalog();
        RaiseChanged();
    }

    /// <inheritdoc />
    public async ValueTask ClearCompletedAsync(CancellationToken cancellationToken = default)
    {
        IReadOnlyList<DownloadSnapshot> all = _engine.GetSnapshots();
        int removed = 0;
        for (int i = 0; i < all.Count; i++)
        {
            if (all[i].Status == TransferStatus.Completed)
            {
                await _engine.RemoveAsync(all[i].Id, deleteFile: false, cancellationToken).ConfigureAwait(false);
                lock (_sync)
                {
                    _ = _headerMetadata.Remove(all[i].Id);
                }

                removed++;
            }
        }

        if (removed > 0)
        {
            SetNotice($"Cleared {removed} completed download(s)");
            PersistCatalog();
        }
    }

    /// <inheritdoc />
    public void OpenAddUrlsDialog(string? prefillText = null)
    {
        lock (_sync)
        {
            _activeDialog = WorkbenchDialogKind.AddUrls;
            _isSearchFocused = false;
            _addUrlsInput = prefillText ?? string.Empty;
            _addUrlsError = null;
        }

        RaiseChanged();
    }

    /// <inheritdoc />
    public void OpenAboutDialog()
    {
        lock (_sync)
        {
            _activeDialog = WorkbenchDialogKind.About;
            _isSearchFocused = false;
            _addUrlsError = null;
        }

        RaiseChanged();
    }

    /// <inheritdoc />
    public string CopyAboutInfo()
    {
        string text = AppMetadata.Current.FormatClipboardSummary();
        SetNotice("Copied About info to clipboard");
        return text;
    }

    /// <inheritdoc />
    public void CloseDialog()
    {
        lock (_sync)
        {
            _activeDialog = WorkbenchDialogKind.None;
            _addUrlsError = null;
        }

        RaiseChanged();
    }

    /// <inheritdoc />
    public void AppendAddUrlsText(string text)
    {
        if (string.IsNullOrEmpty(text))
        {
            return;
        }

        lock (_sync)
        {
            if (_addUrlsInput.Length > 0 && !_addUrlsInput.EndsWith('\n') && !text.StartsWith('\n'))
            {
                _addUrlsInput += '\n';
            }

            _addUrlsInput += text.Replace("\r\n", "\n", StringComparison.Ordinal).Replace('\r', '\n');
            _addUrlsError = null;
        }

        RaiseChanged();
    }

    /// <inheritdoc />
    public void InsertAddUrlsChar(char character)
    {
        lock (_sync)
        {
            _addUrlsInput += character;
            _addUrlsError = null;
        }

        RaiseChanged();
    }

    /// <inheritdoc />
    public void BackspaceAddUrls()
    {
        lock (_sync)
        {
            if (_addUrlsInput.Length > 0)
            {
                _addUrlsInput = _addUrlsInput[..^1];
                _addUrlsError = null;
            }
        }

        RaiseChanged();
    }

    /// <inheritdoc />
    public void ToggleAddUrlsStartPaused()
    {
        lock (_sync)
        {
            _addUrlsStartPaused = !_addUrlsStartPaused;
        }

        RaiseChanged();
    }

    /// <inheritdoc />
    public int SubmitAddUrls()
    {
        IReadOnlyList<Uri> urls;
        string destinationDir;
        bool startPaused;

        lock (_sync)
        {
            urls = UrlListParser.ExtractHttpUrls(_addUrlsInput);
            if (urls.Count == 0)
            {
                _addUrlsError = "Enter at least one valid http:// or https:// URL.";
                RaiseChanged();
                return 0;
            }

            destinationDir = _settings.DefaultDownloadDirectory;
            startPaused = _addUrlsStartPaused;
            _activeDialog = WorkbenchDialogKind.None;
            _addUrlsInput = string.Empty;
            _addUrlsError = null;
        }

        DownloadId firstId = DownloadId.Empty;
        for (int i = 0; i < urls.Count; i++)
        {
            DownloadId id = _engine.Enqueue(new DownloadRequest
            {
                Url = urls[i],
                DestinationDirectory = destinationDir,
                StartPaused = startPaused,
            });
            lock (_sync)
            {
                _ = _lastKnownStatuses.TryAdd(id, startPaused ? TransferStatus.Paused : TransferStatus.Queued);
            }

            if (!firstId.IsValid)
            {
                firstId = id;
            }
        }

        lock (_sync)
        {
            if (firstId.IsValid)
            {
                _selectedId = firstId;
            }

            _statusNotice = urls.Count == 1
                ? "Added 1 download"
                : string.Create(CultureInfo.InvariantCulture, $"Added {urls.Count} downloads");
            _ = RebuildProjectionsLocked();
        }

        PersistCatalog();
        RaiseChanged();
        return urls.Count;
    }

    /// <inheritdoc />
    public int AcceptExternalItems(IReadOnlyList<IncomingDownloadItem> items, bool forcePrompt = false)
        => AcceptExternalItemsWithIds(items, forcePrompt).Count;

    /// <inheritdoc />
    public IReadOnlyList<DownloadId> AcceptExternalItemsWithIds(IReadOnlyList<IncomingDownloadItem> items, bool forcePrompt = false)
    {
        ArgumentNullException.ThrowIfNull(items);
        if (items.Count == 0)
        {
            return [];
        }

        bool shouldPrompt;
        string defaultDir;
        lock (_sync)
        {
            shouldPrompt = forcePrompt || _settings.PromptOnBrowserCapture || items.Any(static i => i.PromptUser);
            defaultDir = _settings.DefaultDownloadDirectory;
        }

        if (shouldPrompt)
        {
            string joined = string.Join('\n', items.Select(static i => i.Url));
            OpenAddUrlsDialog(joined);
            return [];
        }

        List<DownloadId> addedIds = new(items.Count);

        for (int i = 0; i < items.Count; i++)
        {
            IncomingDownloadItem item = items[i];
            if (!Uri.TryCreate(item.Url, UriKind.Absolute, out Uri? uri)
                || (uri.Scheme != Uri.UriSchemeHttp && uri.Scheme != Uri.UriSchemeHttps))
            {
                continue;
            }

            DownloadId id = _engine.Enqueue(new DownloadRequest
            {
                Url = uri,
                DestinationDirectory = string.IsNullOrWhiteSpace(item.DestinationDirectory) ? defaultDir : item.DestinationDirectory,
                FileName = item.FileName,
                Referer = item.Referer,
                Cookies = item.Cookies,
                UserAgent = item.UserAgent,
            });

            lock (_sync)
            {
                _headerMetadata[id] = (item.Referer, item.UserAgent);
                _ = _lastKnownStatuses.TryAdd(id, TransferStatus.Queued);
            }

            addedIds.Add(id);
        }

        if (addedIds.Count > 0)
        {
            lock (_sync)
            {
                _selectedId = addedIds[0];
                _statusNotice = addedIds.Count == 1
                    ? "Started 1 download"
                    : string.Create(CultureInfo.InvariantCulture, $"Started {addedIds.Count} downloads");
                _ = RebuildProjectionsLocked();
            }

            PersistCatalog();
            RaiseChanged();
        }

        return addedIds;
    }

    /// <inheritdoc />
    public int AcceptRawTextUrls(string rawText, bool startImmediately)
    {
        IReadOnlyList<Uri> urls = UrlListParser.ExtractHttpUrls(rawText);
        if (urls.Count == 0)
        {
            return 0;
        }

        if (!startImmediately)
        {
            OpenAddUrlsDialog(string.Join('\n', urls.Select(static u => u.AbsoluteUri)));
            return urls.Count;
        }

        List<IncomingDownloadItem> items = new(urls.Count);
        for (int i = 0; i < urls.Count; i++)
        {
            items.Add(new IncomingDownloadItem { Url = urls[i].AbsoluteUri });
        }

        return AcceptExternalItems(items, forcePrompt: false);
    }

    /// <inheritdoc />
    public void SetSearchFocused(bool focused)
    {
        lock (_sync)
        {
            _isSearchFocused = focused;
        }

        RaiseChanged();
    }

    /// <inheritdoc />
    public void AppendSearchChar(char character)
    {
        lock (_sync)
        {
            _searchQuery += character;
            RebuildProjectionsLocked();
        }

        RaiseChanged();
    }

    /// <inheritdoc />
    public void BackspaceSearch()
    {
        lock (_sync)
        {
            if (_searchQuery.Length > 0)
            {
                _searchQuery = _searchQuery[..^1];
                RebuildProjectionsLocked();
            }
        }

        RaiseChanged();
    }

    /// <inheritdoc />
    public void ClearSearch()
    {
        lock (_sync)
        {
            _searchQuery = string.Empty;
            _isSearchFocused = false;
            RebuildProjectionsLocked();
        }

        RaiseChanged();
    }

    /// <inheritdoc />
    public void ToggleSidebar()
    {
        lock (_sync)
        {
            _isSidebarVisible = !_isSidebarVisible;
        }

        RaiseChanged();
    }

    /// <inheritdoc />
    public void ToggleInspector()
    {
        lock (_sync)
        {
            _isInspectorVisible = !_isInspectorVisible;
        }

        RaiseChanged();
    }

    /// <inheritdoc />
    public void ToggleTheme()
    {
        UiThemeKind next = Theme == UiThemeKind.Dark ? UiThemeKind.Light : UiThemeKind.Dark;
        SetTheme(next, persist: true);
    }

    /// <inheritdoc />
    public void SetTheme(UiThemeKind theme, bool persist = true)
    {
        WirePullSettings? updated = null;
        lock (_sync)
        {
            _theme = theme;
            if (persist)
            {
                _statusNotice = theme == UiThemeKind.Dark ? "Theme: Dark" : "Theme: Light";
                _settings = new WirePullSettings
                {
                    DefaultDownloadDirectory = _settings.DefaultDownloadDirectory,
                    DefaultMaxConnections = _settings.DefaultMaxConnections,
                    MaxConcurrentDownloads = _settings.MaxConcurrentDownloads,
                    PromptOnBrowserCapture = _settings.PromptOnBrowserCapture,
                    ThemeName = theme == UiThemeKind.Light ? "Light" : "Dark",
                    KeepAliveWhileDownloading = _settings.KeepAliveWhileDownloading,
                };
                updated = _settings;
            }
        }

        if (updated is not null)
        {
            _catalogStore.SaveSettings(updated);
        }

        RaiseChanged();
    }

    /// <inheritdoc />
    public void RefreshFromEngine()
    {
        (List<DownloadSnapshot>? completed, List<DownloadSnapshot>? failed) transitions;
        lock (_sync)
        {
            transitions = RebuildProjectionsLocked();
        }

        if (transitions.completed is not null || transitions.failed is not null)
        {
            PersistCatalog();
        }

        if (transitions.completed is not null)
        {
            for (int i = 0; i < transitions.completed.Count; i++)
            {
                DownloadCompleted?.Invoke(transitions.completed[i]);
            }
        }

        if (transitions.failed is not null)
        {
            for (int i = 0; i < transitions.failed.Count; i++)
            {
                DownloadFailed?.Invoke(transitions.failed[i]);
            }
        }

        RaiseChanged();
    }

    /// <inheritdoc />
    public void PersistCatalog()
    {
        IReadOnlyList<DownloadSnapshot> snapshots = _engine.GetSnapshots();
        List<CatalogEntry> entries = new(snapshots.Count);
        lock (_sync)
        {
            for (int i = 0; i < snapshots.Count; i++)
            {
                DownloadSnapshot snap = snapshots[i];
                _ = _headerMetadata.TryGetValue(snap.Id, out (string? Referer, string? UserAgent) meta);
                entries.Add(CatalogEntry.FromSnapshot(snap, meta.Referer, meta.UserAgent));
            }
        }

        _catalogStore.SaveEntries(entries);
    }

    /// <summary>Updates the transient status notice and raises <see cref="Changed"/>.</summary>
    /// <param name="message">New status message.</param>
    private void SetNotice(string message)
    {
        lock (_sync)
        {
            _statusNotice = message;
        }

        RaiseChanged();
    }

    /// <summary>Recomputes filter counters, filtered rows, and active selection under <see cref="_sync"/>.</summary>
    /// <returns>Any newly completed or failed download snapshots detected during this refresh.</returns>
    private (List<DownloadSnapshot>? Completed, List<DownloadSnapshot>? Failed) RebuildProjectionsLocked()
    {
        IReadOnlyList<DownloadSnapshot> all = _engine.GetSnapshots();

        int activeCount = 0;
        int pausedCount = 0;
        int completedCount = 0;
        int failedCount = 0;
        double totalBps = 0.0;
        int activeConns = 0;

        List<DownloadSnapshot>? newlyCompleted = null;
        List<DownloadSnapshot>? newlyFailed = null;
        List<DownloadSnapshot> filtered = new(all.Count);
        string query = _searchQuery.Trim();

        for (int i = 0; i < all.Count; i++)
        {
            DownloadSnapshot snap = all[i];
            bool hadPrevious = _lastKnownStatuses.TryGetValue(snap.Id, out TransferStatus previousStatus);
            if ((!hadPrevious || previousStatus != TransferStatus.Completed) && snap.Status == TransferStatus.Completed)
            {
                newlyCompleted ??= [];
                newlyCompleted.Add(snap);
            }
            else if ((!hadPrevious || previousStatus != TransferStatus.Failed) && snap.Status == TransferStatus.Failed)
            {
                newlyFailed ??= [];
                newlyFailed.Add(snap);
            }

            _lastKnownStatuses[snap.Id] = snap.Status;
            switch (snap.Status)
            {
                case TransferStatus.Queued:
                case TransferStatus.Probing:
                case TransferStatus.Downloading:
                case TransferStatus.Pausing:
                    activeCount++;
                    totalBps += snap.Rate.BytesPerSecond;
                    activeConns += snap.ActiveConnections;
                    break;
                case TransferStatus.Paused:
                    pausedCount++;
                    break;
                case TransferStatus.Completed:
                    completedCount++;
                    break;
                case TransferStatus.Failed:
                case TransferStatus.Canceled:
                    failedCount++;
                    break;
            }

            if (!MatchesFilter(snap.Status, _activeFilter))
            {
                continue;
            }

            if (query.Length > 0
                && !snap.FileName.Contains(query, StringComparison.OrdinalIgnoreCase)
                && !snap.Url.AbsoluteUri.Contains(query, StringComparison.OrdinalIgnoreCase))
            {
                continue;
            }

            filtered.Add(snap);
        }

        _summary = new FilterCountSummary(
            all.Count,
            activeCount,
            pausedCount,
            completedCount,
            failedCount,
            new TransferRate(totalBps),
            activeConns);

        DownloadSnapshot? selected = null;
        if (_selectedId.IsValid)
        {
            for (int i = 0; i < filtered.Count; i++)
            {
                if (filtered[i].Id == _selectedId)
                {
                    selected = filtered[i];
                    break;
                }
            }
        }

        if (selected is null && filtered.Count > 0)
        {
            selected = filtered[0];
            _selectedId = selected.Id;
        }
        else if (filtered.Count == 0)
        {
            _selectedId = DownloadId.Empty;
        }

        _selectedDownload = selected;

        List<DownloadRowView> rows = new(filtered.Count);
        for (int i = 0; i < filtered.Count; i++)
        {
            DownloadSnapshot snap = filtered[i];
            double progress = snap.ProgressFraction ?? (snap.Status == TransferStatus.Completed ? 1.0 : 0.0);
            string progressLabel = snap.Status == TransferStatus.Completed
                ? "100%"
                : snap.ProgressFraction.HasValue
                    ? string.Create(CultureInfo.InvariantCulture, $"{progress * 100.0:0.0}%")
                    : "--";

            string connectionsLabel = snap.Status == TransferStatus.Downloading
                ? string.Create(CultureInfo.InvariantCulture, $"{snap.ActiveConnections}/{snap.MaxConnections}")
                : "--";

            rows.Add(new DownloadRowView
            {
                Id = snap.Id,
                FileName = snap.FileName,
                HostLabel = snap.Url.Host,
                Status = snap.Status,
                StatusLabel = TransferTextFormatter.FormatStatusLabel(snap.Status),
                SizeLabel = TransferTextFormatter.FormatSizeSummary(snap.DownloadedBytes, snap.TotalBytes, snap.Status),
                ProgressFraction = progress,
                ProgressLabel = progressLabel,
                SpeedLabel = snap.Status == TransferStatus.Downloading ? TransferTextFormatter.FormatRate(snap.Rate) : "--",
                EtaLabel = snap.Status == TransferStatus.Downloading ? TransferTextFormatter.FormatEta(snap.EstimatedRemaining) : "--",
                ConnectionsLabel = connectionsLabel,
                IsSelected = snap.Id == _selectedId,
                Snapshot = snap,
            });
        }

        _visibleRows = rows;
        return (newlyCompleted, newlyFailed);
    }

    /// <summary>Checks whether <paramref name="status"/> belongs to <paramref name="filter"/>.</summary>
    /// <param name="status">Transfer status.</param>
    /// <param name="filter">Active category filter.</param>
    /// <returns><see langword="true"/> if matching.</returns>
    private static bool MatchesFilter(TransferStatus status, DownloadFilter filter)
        => filter switch
        {
            DownloadFilter.All => true,
            DownloadFilter.Active => status is TransferStatus.Queued or TransferStatus.Probing or TransferStatus.Downloading or TransferStatus.Pausing,
            DownloadFilter.Paused => status == TransferStatus.Paused,
            DownloadFilter.Completed => status == TransferStatus.Completed,
            DownloadFilter.Failed => status is TransferStatus.Failed or TransferStatus.Canceled,
            _ => true,
        };

    /// <summary>Notifies host subscribers of state changes.</summary>
    private void RaiseChanged()
        => Changed?.Invoke();
}
