using DirectPixels.Abstractions.Input;
using DirectPixels.Abstractions.Windowing;
using WirePull.Linux.Desktop;
using WirePull.Linux.Rendering;
using WirePull.Linux.Text;
using WirePull.Transfers.Abstractions.Models;
using WirePull.Transfers.Abstractions.Primitives;
using WirePull.Workbench.Abstractions;

namespace WirePull.Linux.Dialogs;

/// <summary>
///     Runs an independent compact focused Wayland window tracking a single <see cref="DownloadId"/> from live progress through in-place completion actions.
/// </summary>
internal sealed class TransferDialogWindow
{
    /// <summary>Shared in-process workbench session.</summary>
    private readonly IWorkbenchSession _session;

    /// <summary>Wayland window factory.</summary>
    private readonly IWindowFactory _windowFactory;

    /// <summary>Download identifier displayed by this focused window.</summary>
    private readonly DownloadId _downloadId;

    /// <summary>Callback invoked when the user clicks Open Manager.</summary>
    private readonly Action<DownloadId> _onOpenManager;

    /// <summary>Callback invoked when this window closes.</summary>
    private readonly Action<DownloadId> _onClosed;

    /// <summary>Initializes a focused transfer dialog window runner.</summary>
    /// <param name="session">Shared workbench session.</param>
    /// <param name="windowFactory">Wayland window factory.</param>
    /// <param name="downloadId">Target download identifier.</param>
    /// <param name="onOpenManager">Callback to open/focus the full Workbench window on this download.</param>
    /// <param name="onClosed">Callback invoked when the dialog exits.</param>
    public TransferDialogWindow(
        IWorkbenchSession session,
        IWindowFactory windowFactory,
        DownloadId downloadId,
        Action<DownloadId> onOpenManager,
        Action<DownloadId> onClosed)
    {
        _session = session;
        _windowFactory = windowFactory;
        _downloadId = downloadId;
        _onOpenManager = onOpenManager;
        _onClosed = onClosed;
    }

    /// <summary>Runs the Wayland event loop for this compact transfer window until dismissed or closed.</summary>
    /// <param name="cancellationToken">Host shutdown token.</param>
    /// <returns>A task completing when the window closes.</returns>
    public async Task RunAsync(CancellationToken cancellationToken)
    {
        try
        {
            DownloadSnapshot? initial = _session.GetDownload(_downloadId);
            if (initial is null)
            {
                return;
            }

            using IWindow window = _windowFactory.CreateWindow(new WindowOptions
            {
                Title = $"WirePull - {initial.FileName}",
                AppId = "solutions.litenova.wirepull",
                LogicalWidth = TransferDialogLayout.DefaultLogicalWidth,
                LogicalHeight = TransferDialogLayout.DefaultLogicalHeight,
                UseNativeFrame = false,
            });

            using GlyphAtlas glyphs = new();
            RoundedRectPainter rounded = new();
            TransferDialogLayout layout = new();
            TransferDialogPainter painter = new(glyphs, rounded);
            window.Chrome.SetHitTestClassifier(new TransferDialogHitTestClassifier(layout, window));

            int dirtyFlag = 1;
            Action onSessionChanged = () =>
            {
                Volatile.Write(ref dirtyFlag, 1);
                window.Events.Wake();
            };

            _session.Changed += onSessionChanged;
            using CancellationTokenRegistration cancelReg = cancellationToken.Register(() => window.Events.Wake());

            try
            {
                bool running = true;
                TransferDialogHitRegion hovered = default;

                while (running && !cancellationToken.IsCancellationRequested)
                {
                    DownloadSnapshot? snapshot = _session.GetDownload(_downloadId);
                    if (snapshot is null)
                    {
                        break;
                    }

                    if (Interlocked.Exchange(ref dirtyFlag, 0) != 0 && !window.IsFramePending)
                    {
                        float scale = window.Metrics.DpiScale;
                        window.PrepareFrame();
                        layout.Compute(window.Canvas.Width, window.Canvas.Height, scale, snapshot.Status);
                        painter.Paint(window.Canvas, layout, snapshot, _session.Theme, scale, hovered);
                        window.Present();
                    }

                    int waitMs = snapshot.Status is TransferStatus.Downloading or TransferStatus.Probing or TransferStatus.Queued ? 100 : 1000;
                    bool hasFirst = window.Events.Wait(waitMs, out WindowEvent? waitedEvent);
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
                                TransferDialogHitRegion nextHover = layout.HitTest(move.X, move.Y);
                                if (nextHover != hovered)
                                {
                                    hovered = nextHover;
                                    window.Chrome.SetCursor(hovered.Kind == TransferDialogHitRegionKind.None ? PointerCursor.Arrow : PointerCursor.Hand);
                                    Volatile.Write(ref dirtyFlag, 1);
                                }

                                break;
                            }

                            case WindowEvent.PointerLeave:
                                if (hovered.Kind != TransferDialogHitRegionKind.None)
                                {
                                    hovered = default;
                                    window.Chrome.SetCursor(PointerCursor.Arrow);
                                    Volatile.Write(ref dirtyFlag, 1);
                                }

                                break;

                            case WindowEvent.PointerButtonDown down when down.Button == PointerButton.Primary:
                            {
                                TransferDialogHitRegion hit = layout.HitTest(down.X, down.Y);
                                bool shouldClose = await HandleActionAsync(hit.Kind, snapshot, window).ConfigureAwait(false);
                                if (shouldClose)
                                {
                                    running = false;
                                }

                                Volatile.Write(ref dirtyFlag, 1);
                                break;
                            }

                            case WindowEvent.KeyDown keyDown:
                            {
                                bool shouldClose = await HandleKeyDownAsync(keyDown, snapshot).ConfigureAwait(false);
                                if (shouldClose)
                                {
                                    running = false;
                                }

                                Volatile.Write(ref dirtyFlag, 1);
                                break;
                            }
                        }
                    }
                }
            }
            finally
            {
                _session.Changed -= onSessionChanged;
            }
        }
        finally
        {
            _onClosed(_downloadId);
        }
    }

    /// <summary>Executes a button action and returns <see langword="true"/> when the compact window should close.</summary>
    /// <param name="kind">Clicked hit target kind.</param>
    /// <param name="snapshot">Current download snapshot.</param>
    /// <param name="window">Owning window.</param>
    /// <returns><see langword="true"/> if this dialog window should close.</returns>
    private async ValueTask<bool> HandleActionAsync(TransferDialogHitRegionKind kind, DownloadSnapshot snapshot, IWindow window)
    {
        switch (kind)
        {
            case TransferDialogHitRegionKind.WindowMinimize:
                window.Chrome.Minimize();
                return false;

            case TransferDialogHitRegionKind.WindowClose:
            case TransferDialogHitRegionKind.DismissAction:
                return true;

            case TransferDialogHitRegionKind.OpenManager:
                _session.FocusDownload(_downloadId);
                _onOpenManager(_downloadId);
                return false;

            case TransferDialogHitRegionKind.PrimaryAction:
                if (snapshot.Status == TransferStatus.Completed)
                {
                    DesktopFileLauncher.OpenFile(snapshot.DestinationPath);
                    return true;
                }

                await _session.TogglePauseResumeAsync(_downloadId).ConfigureAwait(false);
                return false;

            case TransferDialogHitRegionKind.SecondaryAction:
                if (snapshot.Status == TransferStatus.Completed)
                {
                    DesktopFileLauncher.ShowInFolder(snapshot.DestinationPath);
                    return true;
                }

                await _session.CancelDownloadAsync(_downloadId, deletePartialFiles: true).ConfigureAwait(false);
                return true;

            default:
                return false;
        }
    }

    /// <summary>Handles keyboard shortcuts inside the compact focused transfer dialog.</summary>
    /// <param name="keyDown">Key press event.</param>
    /// <param name="snapshot">Current download snapshot.</param>
    /// <returns><see langword="true"/> if this dialog window should close.</returns>
    private async ValueTask<bool> HandleKeyDownAsync(WindowEvent.KeyDown keyDown, DownloadSnapshot snapshot)
    {
        if (keyDown.Key == WindowKey.Escape)
        {
            return true;
        }

        if (keyDown.Key == WindowKey.M)
        {
            _session.FocusDownload(_downloadId);
            _onOpenManager(_downloadId);
            return false;
        }

        if (snapshot.Status == TransferStatus.Completed)
        {
            if (keyDown.Key == WindowKey.Enter)
            {
                DesktopFileLauncher.OpenFile(snapshot.DestinationPath);
                return true;
            }

            if (keyDown.Key == WindowKey.F)
            {
                DesktopFileLauncher.ShowInFolder(snapshot.DestinationPath);
                return true;
            }
        }
        else if (keyDown.Key == WindowKey.Space)
        {
            await _session.TogglePauseResumeAsync(_downloadId).ConfigureAwait(false);
        }

        return false;
    }
}
