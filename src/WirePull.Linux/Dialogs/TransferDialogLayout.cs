using DirectPixels.Abstractions.Pixels;
using WirePull.Transfers.Abstractions.Models;

namespace WirePull.Linux.Dialogs;

/// <summary>
///     Computes DPI-scaled physical pixel geometry and hit-test targets for the compact focused transfer window.
/// </summary>
internal sealed class TransferDialogLayout
{
    /// <summary>Default logical width of the compact focused transfer window.</summary>
    public const int DefaultLogicalWidth = 540;

    /// <summary>Default logical height of the compact focused transfer window.</summary>
    public const int DefaultLogicalHeight = 268;

    /// <summary>Interactive hit regions registered during the last <see cref="Compute"/> pass.</summary>
    private readonly List<TransferDialogHitRegion> _hitRegions = new(8);

    /// <summary>Total physical window bounds.</summary>
    public PixelRect WindowBounds { get; private set; }

    /// <summary>Custom borderless top bar bounds.</summary>
    public PixelRect TopBarBounds { get; private set; }

    /// <summary>Brand mark square bounds in the top bar.</summary>
    public PixelRect BrandMarkBounds { get; private set; }

    /// <summary>Window minimize button bounds.</summary>
    public PixelRect MinimizeButtonBounds { get; private set; }

    /// <summary>Window close button bounds.</summary>
    public PixelRect CloseButtonBounds { get; private set; }

    /// <summary>Content body rectangle between top bar and footer.</summary>
    public PixelRect BodyBounds { get; private set; }

    /// <summary>Main rounded progress bar track bounds (active/paused/failed states).</summary>
    public PixelRect ProgressTrackBounds { get; private set; }

    /// <summary>Segmented work-stealing lane strip bounds (active/paused states).</summary>
    public PixelRect SegmentTrackBounds { get; private set; }

    /// <summary>Completion summary card bounds (completed state).</summary>
    public PixelRect CompletionCardBounds { get; private set; }

    /// <summary>Bottom footer action bar bounds.</summary>
    public PixelRect FooterBounds { get; private set; }

    /// <summary>Open Manager button bounds in the footer.</summary>
    public PixelRect OpenManagerButtonBounds { get; private set; }

    /// <summary>Primary action button bounds (Pause/Resume/Retry or Open File).</summary>
    public PixelRect PrimaryButtonBounds { get; private set; }

    /// <summary>Secondary action button bounds (Cancel or Show in Folder).</summary>
    public PixelRect SecondaryButtonBounds { get; private set; }

    /// <summary>Dismiss/Close button bounds (completed state only).</summary>
    public PixelRect DismissButtonBounds { get; private set; }

    /// <summary>Computes all layout regions for the given window dimensions, DPI scale, and download state.</summary>
    /// <param name="width">Physical canvas width in pixels.</param>
    /// <param name="height">Physical canvas height in pixels.</param>
    /// <param name="scale">Active DPI scale factor.</param>
    /// <param name="status">Current download transfer status.</param>
    public void Compute(int width, int height, float scale, TransferStatus status)
    {
        _hitRegions.Clear();
        float s = Math.Clamp(scale, 0.75f, 4.0f);
        int S(float logical) => Math.Max(1, (int)MathF.Round(logical * s));

        WindowBounds = new PixelRect(0, 0, width, height);

        int topBarH = S(42);
        int footerH = S(56);
        int padX = S(20);
        int padY = S(16);

        TopBarBounds = new PixelRect(0, 0, width, topBarH);
        int markSize = S(20);
        BrandMarkBounds = new PixelRect(padX, (topBarH - markSize) / 2, markSize, markSize);

        int captionW = S(36);
        int captionH = topBarH;
        CloseButtonBounds = new PixelRect(width - captionW, 0, captionW, captionH);
        MinimizeButtonBounds = new PixelRect(CloseButtonBounds.X - captionW, 0, captionW, captionH);
        _hitRegions.Add(new TransferDialogHitRegion(TransferDialogHitRegionKind.WindowClose, CloseButtonBounds));
        _hitRegions.Add(new TransferDialogHitRegion(TransferDialogHitRegionKind.WindowMinimize, MinimizeButtonBounds));

        BodyBounds = new PixelRect(padX, topBarH + padY, Math.Max(1, width - (2 * padX)), Math.Max(1, height - topBarH - footerH - (2 * padY)));
        FooterBounds = new PixelRect(0, height - footerH, width, footerH);

        int progressY = BodyBounds.Y + S(64);
        ProgressTrackBounds = new PixelRect(BodyBounds.X, progressY, BodyBounds.Width, S(10));
        SegmentTrackBounds = new PixelRect(BodyBounds.X, ProgressTrackBounds.Bottom + S(6), BodyBounds.Width, S(5));
        CompletionCardBounds = new PixelRect(BodyBounds.X, BodyBounds.Y + S(58), BodyBounds.Width, S(64));

        int btnH = S(32);
        int btnY = FooterBounds.Y + ((FooterBounds.Height - btnH) / 2);
        int gap = S(8);

        int managerW = S(116);
        OpenManagerButtonBounds = new PixelRect(padX, btnY, managerW, btnH);
        _hitRegions.Add(new TransferDialogHitRegion(TransferDialogHitRegionKind.OpenManager, OpenManagerButtonBounds));

        if (status == TransferStatus.Completed)
        {
            int primaryW = S(104);
            int secondaryW = S(124);
            int dismissW = S(72);

            PrimaryButtonBounds = new PixelRect(width - padX - primaryW, btnY, primaryW, btnH);
            SecondaryButtonBounds = new PixelRect(PrimaryButtonBounds.X - gap - secondaryW, btnY, secondaryW, btnH);
            DismissButtonBounds = new PixelRect(SecondaryButtonBounds.X - gap - dismissW, btnY, dismissW, btnH);

            _hitRegions.Add(new TransferDialogHitRegion(TransferDialogHitRegionKind.PrimaryAction, PrimaryButtonBounds));
            _hitRegions.Add(new TransferDialogHitRegion(TransferDialogHitRegionKind.SecondaryAction, SecondaryButtonBounds));
            _hitRegions.Add(new TransferDialogHitRegion(TransferDialogHitRegionKind.DismissAction, DismissButtonBounds));
        }
        else
        {
            int primaryW = S(102);
            int secondaryW = S(84);

            PrimaryButtonBounds = new PixelRect(width - padX - primaryW, btnY, primaryW, btnH);
            SecondaryButtonBounds = new PixelRect(PrimaryButtonBounds.X - gap - secondaryW, btnY, secondaryW, btnH);
            DismissButtonBounds = default;

            _hitRegions.Add(new TransferDialogHitRegion(TransferDialogHitRegionKind.PrimaryAction, PrimaryButtonBounds));
            _hitRegions.Add(new TransferDialogHitRegion(TransferDialogHitRegionKind.SecondaryAction, SecondaryButtonBounds));
        }
    }

    /// <summary>Hit-tests physical point <c>(x, y)</c> against interactive dialog controls.</summary>
    /// <param name="x">Physical X coordinate.</param>
    /// <param name="y">Physical Y coordinate.</param>
    /// <returns>Matching hit region, or <see langword="default"/> when outside interactive controls.</returns>
    public TransferDialogHitRegion HitTest(int x, int y)
    {
        for (int i = _hitRegions.Count - 1; i >= 0; i--)
        {
            if (ContainsPoint(_hitRegions[i].Bounds, x, y))
            {
                return _hitRegions[i];
            }
        }

        return default;
    }

    /// <summary>Checks whether <c>(x, y)</c> lies in empty draggable space on the custom top bar.</summary>
    /// <param name="x">Physical X coordinate.</param>
    /// <param name="y">Physical Y coordinate.</param>
    /// <returns><see langword="true"/> when Wayland interactive move may begin here.</returns>
    public bool IsDraggableTopBarPoint(int x, int y)
        => ContainsPoint(TopBarBounds, x, y) && HitTest(x, y).Kind == TransferDialogHitRegionKind.None;

    /// <summary>Checks whether physical coordinates <c>(x, y)</c> fall inside <paramref name="rect"/>.</summary>
    /// <param name="rect">Target rectangle.</param>
    /// <param name="x">Physical X coordinate.</param>
    /// <param name="y">Physical Y coordinate.</param>
    /// <returns><see langword="true"/> when inside; otherwise <see langword="false"/>.</returns>
    private static bool ContainsPoint(PixelRect rect, int x, int y)
        => x >= rect.X && x < rect.Right && y >= rect.Y && y < rect.Bottom;
}
