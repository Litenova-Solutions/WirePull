using System.Globalization;
using System.Runtime.CompilerServices;
using DirectPixels.Abstractions.Input;
using DirectPixels.Abstractions.Windowing;
using DirectPixels.Raster;
using DirectPixels.Wayland;
using WirePull.Bridge;
using WirePull.Bridge.Abstractions.Ipc;
using WirePull.Bridge.Abstractions.Models;
using WirePull.Catalog;
using WirePull.Catalog.Abstractions.Models;
using WirePull.Catalog.Abstractions.Storage;
using WirePull.Linux.Desktop;
using WirePull.Linux.Dialogs;
using WirePull.Linux.Rendering;
using WirePull.Linux.Text;
using WirePull.Transfers;
using WirePull.Transfers.Abstractions.Engine;
using WirePull.Transfers.Abstractions.Models;
using WirePull.Transfers.Abstractions.Primitives;
using WirePull.Workbench;
using WirePull.Workbench.Abstractions;
using WirePull.Workbench.Abstractions.Models;

namespace WirePull.Linux.Host;

/// <summary>
///     Main Linux desktop application host composing <see cref="DirectPixels"/> Wayland/offscreen windows, compact focused transfer dialogs, the transfer engine, catalog store, desktop notifications, and single-instance IPC bridge.
/// </summary>
internal static class WirePullApplication
{
    /// <summary>Maximum number of concurrent compact focused transfer windows before escalating new captures to the full workbench.</summary>
    private const int MaxCompactTransferWindows = 3;

    /// <summary>Renders a single offscreen frame and writes it to <see cref="CliOptions.DumpFramePath"/>.</summary>
    /// <param name="options">CLI options controlling size, theme, demo mode, modal state, or compact transfer dialog preview.</param>
    /// <returns>Process exit code.</returns>
    public static async Task<int> RunDumpFrameAsync(CliOptions options)
    {
        IDownloadCatalogStore store = DownloadCatalogStoreFactory.CreateDefault().Create();
        IDownloadEngine engine = options.DemoMode
            ? new DemoDownloadEngine()
            : DownloadEngineFactory.CreateDefault().Create();
        await using ConfiguredAsyncDisposable engineScope = engine.ConfigureAwait(false);

        IWorkbenchSession session = WorkbenchFactory.CreateDefault().Create(engine, store, restorePersistedEntries: !options.DemoMode);
        if (options.ThemeOverride is { } theme)
        {
            session.SetTheme(theme, persist: false);
        }

        if (options.DumpTransferDialog)
        {
            return DumpTransferDialogFrame(options, session);
        }

        if (options.ShowAddModal)
        {
            session.OpenAddUrlsDialog("https://releases.ubuntu.com/24.04.2/ubuntu-24.04.2-desktop-amd64.iso\nhttps://cdn.kernel.org/pub/linux/kernel/v6.x/linux-6.13.4.tar.xz");
        }
        else if (options.ShowAboutDialog)
        {
            session.OpenAboutDialog();
        }

        int physW = (int)MathF.Round(options.Width * options.DumpScale);
        int physH = (int)MathF.Round(options.Height * options.DumpScale);

        using IWindow window = OffscreenWindowFactory.CreateSurface(physW, physH, options.DumpScale);
        using GlyphAtlas glyphs = new();
        RoundedRectPainter rounded = new();
        WorkbenchLayout layout = new();
        WorkbenchPainter painter = new(glyphs, rounded);

        window.PrepareFrame();
        layout.Compute(window.Canvas.Width, window.Canvas.Height, options.DumpScale, session);
        painter.Paint(window.Canvas, layout, session, options.DumpScale, hovered: default, WindowState.Normal);
        FrameDumpWriter.WritePpm(window.Canvas, options.DumpFramePath!);
        window.Present();

        return 0;
    }

    /// <summary>Runs the single-instance multi-window Wayland desktop host with zero-idle automatic exit.</summary>
    /// <param name="options">Parsed CLI options.</param>
    /// <returns>Process exit code.</returns>
    public static async Task<int> RunInteractiveAsync(CliOptions options)
    {
        BridgeFactory bridgeFactory = BridgeFactory.CreateDefault();
        IInstanceBridgeClient client = bridgeFactory.CreateClient();

        // Single-instance check: forward URLs or raise the running instance if already active.
        BridgeRequest handoff = options.UrlsToAdd.Count > 0
            ? new BridgeRequest
            {
                Command = "add",
                ActivateWindow = options.UrlsToAdd.Count > 1,
                Items = options.UrlsToAdd.Select(static u => new BridgeUrlItem { Url = u }).ToArray(),
            }
            : options.BackgroundMode
                ? new BridgeRequest
                {
                    Command = "ping",
                    ActivateWindow = false,
                }
                : new BridgeRequest
                {
                    Command = "focus",
                    ActivateWindow = true,
                };

        BridgeResponse? existingResponse = await client.TrySendAsync(handoff, TimeSpan.FromMilliseconds(250)).ConfigureAwait(false);
        if (existingResponse is not null)
        {
            if (options.UrlsToAdd.Count > 0)
            {
                Console.WriteLine($"Forwarded {existingResponse.AddedCount} URL(s) to running WirePull instance.");
            }

            return existingResponse.Accepted ? 0 : 1;
        }

        IWindowFactory waylandFactory = WaylandWindowFactory.CreateDefault();
        if (!waylandFactory.IsAvailable && !options.BackgroundMode)
        {
            Console.Error.WriteLine("Wayland display not available (WAYLAND_DISPLAY is not set). Use --dump-frame for headless rendering.");
            return 1;
        }

        IDownloadCatalogStore catalogStore = DownloadCatalogStoreFactory.CreateDefault().Create();
        WirePullSettings settings = catalogStore.LoadSettings();

        IDownloadEngine engine = DownloadEngineFactory.CreateDefault().Create(new DownloadEngineOptions
        {
            DefaultMaxConnections = settings.DefaultMaxConnections,
            MaxConcurrentDownloads = settings.MaxConcurrentDownloads,
        });
        await using ConfiguredAsyncDisposable engineScope = engine.ConfigureAwait(false);

        IWorkbenchSession session = WorkbenchFactory.CreateDefault().Create(engine, catalogStore, restorePersistedEntries: true);
        if (options.ThemeOverride is { } theme)
        {
            session.SetTheme(theme, persist: false);
        }

        using CancellationTokenSource shutdownCts = new();
        using SemaphoreSlim lifecycleSignal = new(0);
        Lock windowLock = new();
        Task? workbenchTask = null;
        Action? wakeWorkbench = null;
        int workbenchActivateRequested = 0;
        Dictionary<DownloadId, Task> transferDialogs = [];

        void PulseLifecycle()
        {
            try
            {
                if (lifecycleSignal.CurrentCount == 0)
                {
                    _ = lifecycleSignal.Release();
                }
            }
            catch (ObjectDisposedException)
            {
            }
        }

        bool HasOpenTransferDialog(DownloadId id)
        {
            lock (windowLock)
            {
                return transferDialogs.ContainsKey(id);
            }
        }

        void OpenOrFocusWorkbench()
        {
            if (!waylandFactory.IsAvailable)
            {
                return;
            }

            lock (windowLock)
            {
                if (workbenchTask is not null)
                {
                    Volatile.Write(ref workbenchActivateRequested, 1);
                    wakeWorkbench?.Invoke();
                    return;
                }

                workbenchTask = Task.Run(
                    async () =>
                    {
                        try
                        {
                            await RunWorkbenchWindowAsync(
                                waylandFactory,
                                session,
                                options,
                                () => Interlocked.Exchange(ref workbenchActivateRequested, 0) != 0,
                                wake =>
                                {
                                    lock (windowLock)
                                    {
                                        wakeWorkbench = wake;
                                    }
                                },
                                shutdownCts.Token).ConfigureAwait(false);
                        }
                        finally
                        {
                            lock (windowLock)
                            {
                                wakeWorkbench = null;
                                workbenchTask = null;
                            }

                            PulseLifecycle();
                        }
                    },
                    CancellationToken.None);
            }

            PulseLifecycle();
        }

        void OpenFocusedTransferOrEscalate(IReadOnlyList<DownloadId> addedIds, bool forceWorkbench)
        {
            if (addedIds.Count == 0)
            {
                if (forceWorkbench || session.ActiveDialog != WorkbenchDialogKind.None)
                {
                    OpenOrFocusWorkbench();
                }

                return;
            }

            if (forceWorkbench || addedIds.Count > 1 || !waylandFactory.IsAvailable)
            {
                session.FocusDownload(addedIds[0]);
                OpenOrFocusWorkbench();
                return;
            }

            DownloadId singleId = addedIds[0];
            bool openDialog = false;

            lock (windowLock)
            {
                if (!transferDialogs.ContainsKey(singleId) && transferDialogs.Count < MaxCompactTransferWindows)
                {
                    TransferDialogWindow dialog = new(
                        session,
                        waylandFactory,
                        singleId,
                        onOpenManager: id =>
                        {
                            session.FocusDownload(id);
                            OpenOrFocusWorkbench();
                        },
                        onClosed: id =>
                        {
                            lock (windowLock)
                            {
                                _ = transferDialogs.Remove(id);
                            }

                            PulseLifecycle();
                        });

                    transferDialogs[singleId] = Task.Run(() => dialog.RunAsync(shutdownCts.Token), CancellationToken.None);
                    openDialog = true;
                }
            }

            if (!openDialog)
            {
                session.FocusDownload(singleId);
                OpenOrFocusWorkbench();
            }

            PulseLifecycle();
        }

        session.Changed += PulseLifecycle;

        long lastTrayUpdateTicks = 0;
        using StatusNotifierTrayHost trayHost = new(
            onActivate: () =>
            {
                bool workbenchAlreadyOpen;
                lock (windowLock)
                {
                    workbenchAlreadyOpen = workbenchTask is not null;
                }

                if (workbenchAlreadyOpen)
                {
                    OpenOrFocusWorkbench();
                    return;
                }

                IReadOnlyList<DownloadSnapshot> allSnaps = engine.GetSnapshots();
                DownloadId singleActive = DownloadId.Empty;
                int activeCount = 0;
                for (int i = 0; i < allSnaps.Count; i++)
                {
                    if (allSnaps[i].Status is TransferStatus.Downloading or TransferStatus.Probing or TransferStatus.Queued)
                    {
                        singleActive = allSnaps[i].Id;
                        activeCount++;
                    }
                }

                if (activeCount == 1 && !HasOpenTransferDialog(singleActive))
                {
                    OpenFocusedTransferOrEscalate([singleActive], forceWorkbench: false);
                }
                else
                {
                    OpenOrFocusWorkbench();
                }
            },
            onOpenManager: OpenOrFocusWorkbench,
            onPauseAll: () => _ = Task.Run(async () => await session.PauseAllAsync(CancellationToken.None).ConfigureAwait(false)),
            onResumeAll: () => _ = Task.Run(async () => await session.ResumeAllAsync(CancellationToken.None).ConfigureAwait(false)),
            onQuit: () =>
            {
                shutdownCts.Cancel();
                PulseLifecycle();
            });

        void SyncTrayState(bool force)
        {
            long now = Environment.TickCount64;
            if (!force && now - Volatile.Read(ref lastTrayUpdateTicks) < 400)
            {
                return;
            }

            Volatile.Write(ref lastTrayUpdateTicks, now);
            FilterCountSummary summary = session.Summary;
            string body = summary.ActiveCount > 0
                ? string.Create(
                    CultureInfo.InvariantCulture,
                    $"{summary.ActiveCount} active · {FormatTrayRate(summary.TotalActiveRate.BytesPerSecond)}")
                : summary.PausedCount > 0
                    ? string.Create(CultureInfo.InvariantCulture, $"{summary.PausedCount} paused · Click to open")
                    : "Ready · Click to open";

            trayHost.UpdateState("WirePull", body, summary.ActiveCount > 0, summary.PausedCount > 0 || summary.FailedCount > 0);
        }

        SyncTrayState(force: true);
        _ = trayHost.TryStart();

        session.Changed += () => SyncTrayState(force: false);

        session.DownloadCompleted += snapshot =>
        {
            SyncTrayState(force: true);
            if (!HasOpenTransferDialog(snapshot.Id))
            {
                DesktopNotifier.NotifyDownloadCompleted(snapshot);
            }

            PulseLifecycle();
        };

        session.DownloadFailed += snapshot =>
        {
            SyncTrayState(force: true);
            if (!HasOpenTransferDialog(snapshot.Id))
            {
                DesktopNotifier.NotifyDownloadFailed(snapshot);
            }

            PulseLifecycle();
        };

        IInstanceBridgeServer ipcServer = bridgeFactory.CreateServer();
        await using ConfiguredAsyncDisposable ipcScope = ipcServer.ConfigureAwait(false);
        ipcServer.Start((request, _) =>
        {
            if (string.Equals(request.Command, "ping", StringComparison.OrdinalIgnoreCase))
            {
                return ValueTask.FromResult(new BridgeResponse
                {
                    Accepted = true,
                    Message = "WirePull running",
                    AddedCount = 0,
                });
            }

            int added = 0;
            if (string.Equals(request.Command, "add", StringComparison.OrdinalIgnoreCase) && request.Items.Count > 0)
            {
                List<IncomingDownloadItem> items = new(request.Items.Count);
                for (int i = 0; i < request.Items.Count; i++)
                {
                    BridgeUrlItem src = request.Items[i];
                    items.Add(new IncomingDownloadItem
                    {
                        Url = src.Url,
                        FileName = src.FileName,
                        Referer = src.Referer,
                        Cookies = src.Cookies,
                        UserAgent = src.UserAgent,
                        DestinationDirectory = src.DestinationDirectory,
                        PromptUser = src.PromptUser,
                    });
                }

                IReadOnlyList<DownloadId> addedIds = session.AcceptExternalItemsWithIds(items, forcePrompt: false);
                added = addedIds.Count;
                OpenFocusedTransferOrEscalate(addedIds, forceWorkbench: request.ActivateWindow);
            }
            else if (request.ActivateWindow || string.Equals(request.Command, "focus", StringComparison.OrdinalIgnoreCase))
            {
                OpenOrFocusWorkbench();
            }

            return ValueTask.FromResult(new BridgeResponse
            {
                Accepted = true,
                Message = added > 0 ? $"Added {added} download(s)" : "Focused WirePull",
                AddedCount = added,
            });
        });

        // Initial launch action: CLI URLs -> compact dialog (1 URL) or Workbench (2+ URLs); normal launch -> Workbench; --background -> wait for IPC.
        DateTimeOffset backgroundGraceUntil = options.BackgroundMode
            ? DateTimeOffset.UtcNow + TimeSpan.FromSeconds(5)
            : DateTimeOffset.MinValue;

        if (options.UrlsToAdd.Count > 0)
        {
            IncomingDownloadItem[] initial = options.UrlsToAdd.Select(static u => new IncomingDownloadItem { Url = u }).ToArray();
            IReadOnlyList<DownloadId> addedIds = session.AcceptExternalItemsWithIds(initial, forcePrompt: false);
            OpenFocusedTransferOrEscalate(addedIds, forceWorkbench: options.UrlsToAdd.Count > 1);
        }
        else if (!options.BackgroundMode)
        {
            OpenOrFocusWorkbench();
        }

        ConsoleCancelEventHandler cancelHandler = (_, e) =>
        {
            e.Cancel = true;
            shutdownCts.Cancel();
            PulseLifecycle();
        };
        Console.CancelKeyPress += cancelHandler;

        try
        {
            // Stay alive while any window is open, while active downloads run (if KeepAliveWhileDownloading), during --background startup grace, or when --stay-resident.
            while (!shutdownCts.IsCancellationRequested)
            {
                bool anyWindowOpen;
                lock (windowLock)
                {
                    anyWindowOpen = workbenchTask is not null || transferDialogs.Count > 0;
                }

                bool hasActive = session.HasActiveDownloads;
                bool keepAliveForTransfers = hasActive && session.Settings.KeepAliveWhileDownloading;
                bool withinGrace = DateTimeOffset.UtcNow < backgroundGraceUntil;

                if (!anyWindowOpen && !keepAliveForTransfers && !withinGrace && !options.StayResident)
                {
                    break;
                }

                try
                {
                    await lifecycleSignal.WaitAsync(TimeSpan.FromMilliseconds(500), shutdownCts.Token).ConfigureAwait(false);
                }
                catch (OperationCanceledException)
                {
                    break;
                }
            }
        }
        finally
        {
            Console.CancelKeyPress -= cancelHandler;
            await shutdownCts.CancelAsync().ConfigureAwait(false);

            List<Task> pendingWindows = [];
            lock (windowLock)
            {
                if (workbenchTask is not null)
                {
                    pendingWindows.Add(workbenchTask);
                }

                pendingWindows.AddRange(transferDialogs.Values);
            }

            if (pendingWindows.Count > 0)
            {
                try
                {
                    await Task.WhenAll(pendingWindows).WaitAsync(TimeSpan.FromSeconds(3)).ConfigureAwait(false);
                }
                catch (TimeoutException)
                {
                }
            }

            if (session.HasActiveDownloads)
            {
                await session.PauseAllAsync().ConfigureAwait(false);
            }

            session.PersistCatalog();
        }

        return 0;
    }

    /// <summary>Renders one offscreen frame of the compact focused transfer dialog to <see cref="CliOptions.DumpFramePath"/>.</summary>
    /// <param name="options">CLI dump options.</param>
    /// <param name="session">Active workbench session providing demo or live download snapshots.</param>
    /// <returns>Zero on success; non-zero when no download is available to render.</returns>
    private static int DumpTransferDialogFrame(CliOptions options, IWorkbenchSession session)
    {
        DownloadSnapshot? target = null;
        for (int i = 0; i < session.VisibleRows.Count; i++)
        {
            DownloadSnapshot snap = session.VisibleRows[i].Snapshot;
            if (options.DumpCompletedState && snap.Status == TransferStatus.Completed)
            {
                target = snap;
                break;
            }

            if (!options.DumpCompletedState && snap.Status == TransferStatus.Downloading)
            {
                target = snap;
                break;
            }
        }

        target ??= session.SelectedDownload ?? (session.VisibleRows.Count > 0 ? session.VisibleRows[0].Snapshot : null);
        if (target is null)
        {
            Console.Error.WriteLine("No download available to render compact transfer dialog. Pass --demo to populate sample downloads.");
            return 1;
        }

        int logicalW = TransferDialogLayout.DefaultLogicalWidth;
        int logicalH = TransferDialogLayout.DefaultLogicalHeight;
        int physW = (int)MathF.Round(logicalW * options.DumpScale);
        int physH = (int)MathF.Round(logicalH * options.DumpScale);

        using IWindow window = OffscreenWindowFactory.CreateSurface(physW, physH, options.DumpScale);
        using GlyphAtlas glyphs = new();
        RoundedRectPainter rounded = new();
        TransferDialogLayout layout = new();
        TransferDialogPainter painter = new(glyphs, rounded);

        window.PrepareFrame();
        layout.Compute(window.Canvas.Width, window.Canvas.Height, options.DumpScale, target.Status);
        painter.Paint(window.Canvas, layout, target, session.Theme, options.DumpScale, hovered: default);
        FrameDumpWriter.WritePpm(window.Canvas, options.DumpFramePath!);
        window.Present();
        return 0;
    }

    /// <summary>Runs the full WirePull workbench Wayland window loop until closed by the user or host shutdown.</summary>
    /// <param name="waylandFactory">Wayland window factory.</param>
    /// <param name="session">Shared workbench session.</param>
    /// <param name="options">Launch CLI options.</param>
    /// <param name="consumeActivationRequest">Returns <see langword="true"/> when another instance requested window activation.</param>
    /// <param name="registerWake">Registers a callback to wake this window's event loop.</param>
    /// <param name="cancellationToken">Host shutdown token.</param>
    /// <returns>A task completing when the workbench window closes.</returns>
    private static async Task RunWorkbenchWindowAsync(
        IWindowFactory waylandFactory,
        IWorkbenchSession session,
        CliOptions options,
        Func<bool> consumeActivationRequest,
        Action<Action> registerWake,
        CancellationToken cancellationToken)
    {
        using IWindow window = waylandFactory.CreateWindow(new WindowOptions
        {
            Title = "WirePull",
            AppId = "solutions.litenova.wirepull",
            LogicalWidth = options.Width,
            LogicalHeight = options.Height,
            UseNativeFrame = false,
        });

        using GlyphAtlas glyphs = new();
        RoundedRectPainter rounded = new();
        WorkbenchLayout layout = new();
        WorkbenchPainter painter = new(glyphs, rounded);
        window.Chrome.SetHitTestClassifier(new TopBarHitTestClassifier(layout, window));

        int dirtyFlag = 1;
        Action onSessionChanged = () =>
        {
            Volatile.Write(ref dirtyFlag, 1);
            window.Events.Wake();
        };

        registerWake(() =>
        {
            Volatile.Write(ref dirtyFlag, 1);
            window.Events.Wake();
        });

        session.Changed += onSessionChanged;
        using CancellationTokenRegistration cancelReg = cancellationToken.Register(() => window.Events.Wake());

        try
        {
            bool running = true;
            HitRegion hovered = default;

            while (running && !cancellationToken.IsCancellationRequested)
            {
                if (consumeActivationRequest())
                {
                    window.Chrome.RequestActivation();
                }

                if (Interlocked.Exchange(ref dirtyFlag, 0) != 0 && !window.IsFramePending)
                {
                    float scale = window.Metrics.DpiScale;
                    window.PrepareFrame();
                    layout.Compute(window.Canvas.Width, window.Canvas.Height, scale, session);
                    painter.Paint(window.Canvas, layout, session, scale, hovered, window.Metrics.State);
                    window.Present();
                }

                bool hasFirst = window.Events.Wait(session.HasActiveDownloads ? 100 : 1000, out WindowEvent? waitedEvent);
                WindowEvent? ev = hasFirst ? waitedEvent : null;

                while (ev is not null || window.Events.TryPoll(out ev))
                {
                    WindowEvent current = ev!;
                    ev = null;

                    switch (current)
                    {
                        case WindowEvent.CloseRequested:
                            running = false;
                            break;

                        case WindowEvent.Resized or WindowEvent.Exposed or WindowEvent.StateChanged:
                            Volatile.Write(ref dirtyFlag, 1);
                            break;

                        case WindowEvent.PointerMove move:
                        {
                            HitRegion nextHover = layout.HitTest(move.X, move.Y);
                            if (nextHover != hovered)
                            {
                                hovered = nextHover;
                                PointerCursor cursor = hovered.Kind switch
                                {
                                    HitRegionKind.None => PointerCursor.Arrow,
                                    HitRegionKind.ToolbarSearchBox => PointerCursor.IBeam,
                                    _ => PointerCursor.Hand,
                                };
                                window.Chrome.SetCursor(cursor);
                                Volatile.Write(ref dirtyFlag, 1);
                            }

                            break;
                        }

                        case WindowEvent.PointerLeave:
                            if (hovered.Kind != HitRegionKind.None)
                            {
                                hovered = default;
                                window.Chrome.SetCursor(PointerCursor.Arrow);
                                Volatile.Write(ref dirtyFlag, 1);
                            }

                            break;

                        case WindowEvent.PointerButtonDown down when down.Button == PointerButton.Primary:
                        {
                            HitRegion hit = layout.HitTest(down.X, down.Y);
                            if (session.ActiveDialog == WorkbenchDialogKind.About
                                && hit.Kind == HitRegionKind.None
                                && (down.X < layout.ModalRect.X || down.X >= layout.ModalRect.Right || down.Y < layout.ModalRect.Y || down.Y >= layout.ModalRect.Bottom))
                            {
                                session.CloseDialog();
                            }
                            else if (hit.Kind == HitRegionKind.None && down.ClickCount >= 2 && layout.IsDraggableTopBarPoint(down.X, down.Y))
                            {
                                window.Chrome.ToggleMaximize();
                            }
                            else if (hit.Kind == HitRegionKind.WindowClose)
                            {
                                running = false;
                            }
                            else
                            {
                                await HandleClickAsync(hit, down.ClickCount, session, window).ConfigureAwait(false);
                            }

                            Volatile.Write(ref dirtyFlag, 1);
                            break;
                        }

                        case WindowEvent.PointerWheel wheel:
                            if (session.ActiveDialog == WorkbenchDialogKind.None)
                            {
                                session.MoveSelection(wheel.DeltaY > 0 ? -1 : 1);
                                Volatile.Write(ref dirtyFlag, 1);
                            }

                            break;

                        case WindowEvent.DataDropped dropped:
                        {
                            string combined = dropped.Uris.Count > 0
                                ? string.Join('\n', dropped.Uris)
                                : (dropped.Text ?? string.Empty);

                            if (session.ActiveDialog == WorkbenchDialogKind.AddUrls)
                            {
                                session.AppendAddUrlsText(combined);
                            }
                            else
                            {
                                _ = session.AcceptRawTextUrls(combined, startImmediately: false);
                            }

                            Volatile.Write(ref dirtyFlag, 1);
                            break;
                        }

                        case WindowEvent.TextInput textInput:
                            HandleTextInput(textInput.Text, session);
                            Volatile.Write(ref dirtyFlag, 1);
                            break;

                        case WindowEvent.KeyDown keyDown:
                            await HandleKeyDownAsync(keyDown, session, window).ConfigureAwait(false);
                            Volatile.Write(ref dirtyFlag, 1);
                            break;
                    }
                }
            }
        }
        finally
        {
            session.Changed -= onSessionChanged;
        }
    }

    /// <summary>Handles a primary pointer click on <paramref name="hit"/>.</summary>
    /// <param name="hit">Hit region under cursor.</param>
    /// <param name="clickCount">1 for single click, 2 for double click.</param>
    /// <param name="session">Active workbench session.</param>
    /// <param name="window">Host window.</param>
    /// <returns>A value task completing once the command finishes.</returns>
    private static async ValueTask HandleClickAsync(HitRegion hit, int clickCount, IWorkbenchSession session, IWindow window)
    {
        if (hit.Kind != HitRegionKind.ToolbarSearchBox && session.IsSearchFocused)
        {
            session.SetSearchFocused(false);
        }

        switch (hit.Kind)
        {
            case HitRegionKind.ToolbarAddUrls:
                session.OpenAddUrlsDialog();
                break;
            case HitRegionKind.ToolbarTogglePause:
                await session.TogglePauseResumeSelectedAsync().ConfigureAwait(false);
                break;
            case HitRegionKind.ToolbarPauseAll:
                await session.PauseAllAsync().ConfigureAwait(false);
                break;
            case HitRegionKind.ToolbarResumeAll:
                await session.ResumeAllAsync().ConfigureAwait(false);
                break;
            case HitRegionKind.ToolbarRemove:
                await session.RemoveSelectedAsync(deleteFile: false).ConfigureAwait(false);
                break;
            case HitRegionKind.ToolbarClearCompleted:
                await session.ClearCompletedAsync().ConfigureAwait(false);
                break;
            case HitRegionKind.ToolbarSearchBox:
                session.SetSearchFocused(true);
                break;
            case HitRegionKind.ToolbarThemeToggle:
                session.ToggleTheme();
                break;
            case HitRegionKind.ToolbarInspectorToggle:
                session.ToggleInspector();
                break;
            case HitRegionKind.ToolbarAbout:
                session.OpenAboutDialog();
                break;
            case HitRegionKind.AboutCopyInfo:
                window.Clipboard.SetText(session.CopyAboutInfo());
                break;
            case HitRegionKind.AboutClose:
                session.CloseDialog();
                break;
            case HitRegionKind.WindowMinimize:
                window.Chrome.Minimize();
                break;
            case HitRegionKind.WindowMaximize:
                window.Chrome.ToggleMaximize();
                break;
            case HitRegionKind.SidebarFilter:
                session.SetFilter((DownloadFilter)hit.Index);
                break;
            case HitRegionKind.DownloadRow:
                if (hit.Index >= 0 && hit.Index < session.VisibleRows.Count)
                {
                    DownloadRowView row = session.VisibleRows[hit.Index];
                    session.SelectDownload(row.Id);
                    if (clickCount >= 2)
                    {
                        if (row.Status == TransferStatus.Completed)
                        {
                            DesktopFileLauncher.OpenFile(row.Snapshot.DestinationPath);
                        }
                        else
                        {
                            await session.TogglePauseResumeSelectedAsync().ConfigureAwait(false);
                        }
                    }
                }

                break;
            case HitRegionKind.ModalPaste:
                if (window.Clipboard.TryGetText() is { Length: > 0 } clip)
                {
                    session.AppendAddUrlsText(clip);
                }

                break;
            case HitRegionKind.ModalStartPausedToggle:
                session.ToggleAddUrlsStartPaused();
                break;
            case HitRegionKind.ModalCancel:
                session.CloseDialog();
                break;
            case HitRegionKind.ModalSubmit:
                _ = session.SubmitAddUrls();
                break;
        }
    }

    /// <summary>Handles UTF-16 text entry for the Add URLs modal or search box.</summary>
    /// <param name="text">Typed text.</param>
    /// <param name="session">Active workbench session.</param>
    private static void HandleTextInput(string text, IWorkbenchSession session)
    {
        if (string.IsNullOrEmpty(text))
        {
            return;
        }

        if (session.ActiveDialog == WorkbenchDialogKind.AddUrls)
        {
            for (int i = 0; i < text.Length; i++)
            {
                if (!char.IsControl(text[i]))
                {
                    session.InsertAddUrlsChar(text[i]);
                }
            }

            return;
        }

        if (session.IsSearchFocused)
        {
            for (int i = 0; i < text.Length; i++)
            {
                if (!char.IsControl(text[i]))
                {
                    session.AppendSearchChar(text[i]);
                }
            }
        }
    }

    /// <summary>Handles keyboard shortcuts and modal navigation.</summary>
    /// <param name="keyDown">Key press event.</param>
    /// <param name="session">Active workbench session.</param>
    /// <param name="window">Host window.</param>
    /// <returns>A value task completing once handled.</returns>
    private static async ValueTask HandleKeyDownAsync(WindowEvent.KeyDown keyDown, IWorkbenchSession session, IWindow window)
    {
        bool ctrl = (keyDown.Modifiers & WindowKeyModifiers.Control) != 0;
        bool shift = (keyDown.Modifiers & WindowKeyModifiers.Shift) != 0;

        if (session.ActiveDialog == WorkbenchDialogKind.About)
        {
            if (keyDown.Key is WindowKey.Escape or WindowKey.Enter)
            {
                session.CloseDialog();
            }
            else if (keyDown.Key == WindowKey.C)
            {
                window.Clipboard.SetText(session.CopyAboutInfo());
            }

            return;
        }

        if (session.ActiveDialog == WorkbenchDialogKind.AddUrls)
        {
            if (keyDown.Key == WindowKey.Escape)
            {
                session.CloseDialog();
            }
            else if (keyDown.Key == WindowKey.Backspace)
            {
                session.BackspaceAddUrls();
            }
            else if (keyDown.Key == WindowKey.Enter && ctrl)
            {
                _ = session.SubmitAddUrls();
            }
            else if (keyDown.Key == WindowKey.Enter)
            {
                session.InsertAddUrlsChar('\n');
            }
            else if (ctrl && keyDown.Key == WindowKey.V)
            {
                if (window.Clipboard.TryGetText() is { Length: > 0 } clip)
                {
                    session.AppendAddUrlsText(clip);
                }
            }

            return;
        }

        if (session.IsSearchFocused)
        {
            if (keyDown.Key == WindowKey.Escape)
            {
                session.ClearSearch();
            }
            else if (keyDown.Key == WindowKey.Backspace)
            {
                session.BackspaceSearch();
            }
            else if (keyDown.Key == WindowKey.Enter)
            {
                session.SetSearchFocused(false);
            }

            return;
        }

        if (ctrl && keyDown.Key == WindowKey.N)
        {
            session.OpenAddUrlsDialog();
        }
        else if (ctrl && keyDown.Key == WindowKey.V)
        {
            string? clip = window.Clipboard.TryGetText();
            if (!string.IsNullOrWhiteSpace(clip))
            {
                _ = session.AcceptRawTextUrls(clip, startImmediately: false);
            }
        }
        else if (ctrl && keyDown.Key == WindowKey.F)
        {
            session.SetSearchFocused(true);
        }
        else if (ctrl && keyDown.Key == WindowKey.B)
        {
            session.ToggleSidebar();
        }
        else if (ctrl && keyDown.Key == WindowKey.I)
        {
            session.ToggleInspector();
        }
        else if (ctrl && shift && keyDown.Key == WindowKey.T)
        {
            session.ToggleTheme();
        }
        else if (keyDown.Key == WindowKey.Slash)
        {
            session.SetSearchFocused(true);
        }
        else if (keyDown.Key == WindowKey.Up)
        {
            session.MoveSelection(-1);
        }
        else if (keyDown.Key == WindowKey.Down)
        {
            session.MoveSelection(1);
        }
        else if (keyDown.Key == WindowKey.Space)
        {
            await session.TogglePauseResumeSelectedAsync().ConfigureAwait(false);
        }
        else if (keyDown.Key == WindowKey.Delete)
        {
            await session.RemoveSelectedAsync(deleteFile: shift).ConfigureAwait(false);
        }
        else if (keyDown.Key == WindowKey.O)
        {
            if (session.SelectedDownload is { } sel)
            {
                if (sel.Status == TransferStatus.Completed)
                {
                    DesktopFileLauncher.ShowInFolder(sel.DestinationPath);
                }
                else
                {
                    DesktopFileLauncher.OpenFile(Path.GetDirectoryName(sel.DestinationPath) ?? session.Settings.DefaultDownloadDirectory);
                }
            }
        }
        else if (keyDown.Key == WindowKey.Escape && session.SearchQuery.Length > 0)
        {
            session.ClearSearch();
        }
    }

    /// <summary>Formats aggregate throughput for the system tray tooltip.</summary>
    /// <param name="bytesPerSecond">Aggregate throughput in bytes per second.</param>
    /// <returns>Formatted rate string.</returns>
    private static string FormatTrayRate(double bytesPerSecond)
    {
        if (bytesPerSecond < 1024.0)
        {
            return string.Create(CultureInfo.InvariantCulture, $"{bytesPerSecond:0} B/s");
        }

        double kb = bytesPerSecond / 1024.0;
        if (kb < 1024.0)
        {
            return string.Create(CultureInfo.InvariantCulture, $"{kb:0.0} KB/s");
        }

        double mb = kb / 1024.0;
        if (mb < 1024.0)
        {
            return string.Create(CultureInfo.InvariantCulture, $"{mb:0.0} MB/s");
        }

        return string.Create(CultureInfo.InvariantCulture, $"{mb / 1024.0:0.00} GB/s");
    }
}
