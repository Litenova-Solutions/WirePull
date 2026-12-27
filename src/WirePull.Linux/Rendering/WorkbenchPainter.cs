using System.Globalization;
using DirectPixels.Abstractions.Pixels;
using DirectPixels.Abstractions.Windowing;
using WirePull.Linux.Text;
using WirePull.Transfers.Abstractions.Models;
using WirePull.Workbench.Abstractions;
using WirePull.Workbench.Abstractions.Models;

namespace WirePull.Linux.Rendering;

/// <summary>
///     Renders the WirePull borderless desktop UI (custom top bar, sidebar, downloads table, inspector, and modals) onto a <see cref="DirectPixels"/> <see cref="IPixelCanvas"/>.
/// </summary>
internal sealed class WorkbenchPainter
{
    /// <summary>FreeType glyph atlas used for all UI and tabular monospace text.</summary>
    private readonly GlyphAtlas _glyphs;

    /// <summary>SDF anti-aliased rounded rectangle painter.</summary>
    private readonly RoundedRectPainter _rounded;

    /// <summary>Supersampled WirePull Twin-Wire Conduit Gate + U-Cradle Shelf brand mark painter.</summary>
    private readonly BrandMarkPainter _brandMark = new();

    /// <summary>Initializes the workbench painter.</summary>
    /// <param name="glyphs">Glyph atlas.</param>
    /// <param name="rounded">Rounded rectangle painter.</param>
    public WorkbenchPainter(GlyphAtlas glyphs, RoundedRectPainter rounded)
    {
        _glyphs = glyphs;
        _rounded = rounded;
    }

    /// <summary>Draws a complete frame representing <paramref name="session"/> at physical DPI <paramref name="scale"/>.</summary>
    /// <param name="canvas">Target DirectPixels canvas.</param>
    /// <param name="layout">Computed layout and hit regions.</param>
    /// <param name="session">Current workbench state.</param>
    /// <param name="scale">Current DPI scale factor.</param>
    /// <param name="hovered">Currently hovered hit region.</param>
    /// <param name="windowState">Current window presentation state (normal or maximized).</param>
    public void Paint(
        IPixelCanvas canvas,
        WorkbenchLayout layout,
        IWorkbenchSession session,
        float scale,
        HitRegion hovered,
        WindowState windowState = WindowState.Normal)
    {
        _glyphs.ConfigureScale(scale);
        ThemeColors colors = ThemeColors.Resolve(session.Theme);

        canvas.Clear(colors.Canvas);

        PaintTopBar(canvas, layout, session, colors, scale, hovered, windowState);
        PaintSidebar(canvas, layout, session, colors, scale, hovered);
        PaintDownloadsTable(canvas, layout, session, colors, scale, hovered);
        PaintInspector(canvas, layout, session, colors, scale);
        PaintStatusBar(canvas, layout, session, colors, scale);

        if (session.ActiveDialog == WorkbenchDialogKind.AddUrls && layout.ModalRect.Width > 0)
        {
            PaintAddUrlsModal(canvas, layout, session, colors, scale, hovered);
        }
        else if (session.ActiveDialog == WorkbenchDialogKind.About && layout.ModalRect.Width > 0)
        {
            PaintAboutModal(canvas, layout, colors, scale, hovered);
        }

        // Crisp 1px outer frame border around the borderless window when not maximized.
        if (windowState == WindowState.Normal)
        {
            canvas.FillRect(0, 0, canvas.Width, 1, colors.WindowFrameBorder);
            canvas.FillRect(0, canvas.Height - 1, canvas.Width, 1, colors.WindowFrameBorder);
            canvas.FillRect(0, 0, 1, canvas.Height, colors.WindowFrameBorder);
            canvas.FillRect(canvas.Width - 1, 0, 1, canvas.Height, colors.WindowFrameBorder);
        }
    }

    /// <summary>Paints the custom integrated top bar (brand mark, actions, search, toggles, and window caption controls).</summary>
    /// <param name="canvas">Target canvas.</param>
    /// <param name="layout">Workbench layout.</param>
    /// <param name="session">Workbench state.</param>
    /// <param name="colors">Active theme palette.</param>
    /// <param name="scale">DPI scale factor.</param>
    /// <param name="hovered">Hovered hit region.</param>
    /// <param name="windowState">Window presentation state.</param>
    private void PaintTopBar(
        IPixelCanvas canvas,
        WorkbenchLayout layout,
        IWorkbenchSession session,
        ThemeColors colors,
        float scale,
        HitRegion hovered,
        WindowState windowState)
    {
        PixelRect bar = layout.TopBarRect;
        canvas.FillRect(bar.X, bar.Y, bar.Width, bar.Height, colors.PanelBackground);
        canvas.FillRect(bar.X, bar.Bottom - 1, bar.Width, 1, colors.Border);

        // Brand mark + two-tone WirePull wordmark (Paper + Saffron on dark; Kohl Navy on light)
        int markSize = WorkbenchLayout.Scale(20, scale);
        int markX = bar.X + WorkbenchLayout.Scale(14, scale);
        int markY = bar.Y + ((bar.Height - markSize) / 2);
        _brandMark.DrawMark(canvas, new PixelRect(markX, markY, markSize, markSize), colors.BrandMarkInk, colors.BrandMarkAccent);

        int titleX = markX + markSize + WorkbenchLayout.Scale(8, scale);
        int wireW = _glyphs.MeasureText(canvas, FontSlot.UiTitle, "Wire");
        _glyphs.DrawTextCenteredY(canvas, FontSlot.UiTitle, "Wire", titleX, bar.Y, bar.Height, colors.TextBright);
        _glyphs.DrawTextCenteredY(canvas, FontSlot.UiTitle, "Pull", titleX + wireW, bar.Y, bar.Height, colors.BrandWordmarkAccent);

        DownloadSnapshot? selected = session.SelectedDownload;
        string toggleLabel = selected is { Status: TransferStatus.Downloading or TransferStatus.Probing or TransferStatus.Queued }
            ? "Pause"
            : "Resume";

        int minimizeX = -1;

        for (int i = 0; i < layout.HitRegions.Count; i++)
        {
            HitRegion region = layout.HitRegions[i];
            bool isHover = hovered.Kind == region.Kind && hovered.Index == region.Index;

            switch (region.Kind)
            {
                case HitRegionKind.ToolbarAddUrls:
                    PaintPrimaryButton(canvas, region.Bounds, "+ Add URLs", layout.ControlRadiusPx, colors, isHover);
                    break;
                case HitRegionKind.ToolbarTogglePause:
                    PaintSecondaryButton(canvas, region.Bounds, toggleLabel, layout.ControlRadiusPx, colors, isHover, enabled: selected is not null && selected.Status != TransferStatus.Completed);
                    break;
                case HitRegionKind.ToolbarPauseAll:
                    PaintSecondaryButton(canvas, region.Bounds, "Pause All", layout.ControlRadiusPx, colors, isHover, enabled: session.Summary.ActiveCount > 0);
                    break;
                case HitRegionKind.ToolbarResumeAll:
                    PaintSecondaryButton(canvas, region.Bounds, "Resume All", layout.ControlRadiusPx, colors, isHover, enabled: session.Summary.PausedCount + session.Summary.FailedCount > 0);
                    break;
                case HitRegionKind.ToolbarRemove:
                    PaintSecondaryButton(canvas, region.Bounds, "Remove", layout.ControlRadiusPx, colors, isHover, enabled: selected is not null);
                    break;
                case HitRegionKind.ToolbarClearCompleted:
                    PaintSecondaryButton(canvas, region.Bounds, "Clear Done", layout.ControlRadiusPx, colors, isHover, enabled: session.Summary.CompletedCount > 0);
                    break;
                case HitRegionKind.ToolbarSearchBox:
                    PixelColor border = session.IsSearchFocused ? colors.SelectedEdge : colors.InputBorder;
                    PixelColor searchFill = session.Theme == UiThemeKind.Light ? colors.PanelBackground : colors.Canvas;
                    _rounded.DrawRoundedRect(canvas, region.Bounds, layout.ControlRadiusPx, searchFill, border);
                    string queryText = session.SearchQuery.Length > 0 ? session.SearchQuery : (session.IsSearchFocused ? "|" : "Filter downloads...");
                    PixelColor queryColor = session.SearchQuery.Length > 0 ? colors.TextBright : colors.TextMuted;
                    _glyphs.DrawTextCenteredY(
                        canvas,
                        FontSlot.UiRegular,
                        queryText,
                        region.Bounds.X + WorkbenchLayout.Scale(8, scale),
                        region.Bounds.Y,
                        region.Bounds.Height,
                        queryColor,
                        region.Bounds.Width - WorkbenchLayout.Scale(16, scale));
                    break;
                case HitRegionKind.ToolbarThemeToggle:
                    string themeText = session.Theme == UiThemeKind.Dark ? "Dark" : "Light";
                    PaintSecondaryButton(canvas, region.Bounds, themeText, layout.ControlRadiusPx, colors, isHover, enabled: true);
                    break;
                case HitRegionKind.ToolbarInspectorToggle:
                    PaintSecondaryButton(canvas, region.Bounds, "Inspector", layout.ControlRadiusPx, colors, isHover || session.IsInspectorVisible, enabled: true);
                    break;
                case HitRegionKind.ToolbarAbout:
                    PaintSecondaryButton(canvas, region.Bounds, "About", layout.ControlRadiusPx, colors, isHover || session.ActiveDialog == WorkbenchDialogKind.About, enabled: true);
                    break;
                case HitRegionKind.WindowMinimize:
                    minimizeX = region.Bounds.X;
                    PaintWindowControlButton(canvas, region.Bounds, HitRegionKind.WindowMinimize, layout.ControlRadiusPx, colors, scale, isHover, windowState);
                    break;
                case HitRegionKind.WindowMaximize:
                    PaintWindowControlButton(canvas, region.Bounds, HitRegionKind.WindowMaximize, layout.ControlRadiusPx, colors, scale, isHover, windowState);
                    break;
                case HitRegionKind.WindowClose:
                    PaintWindowControlButton(canvas, region.Bounds, HitRegionKind.WindowClose, layout.ControlRadiusPx, colors, scale, isHover, windowState);
                    break;
            }
        }

        // Subtle vertical divider separating app toggles from window caption buttons.
        if (minimizeX > 0)
        {
            int sepX = minimizeX - WorkbenchLayout.Scale(8, scale);
            int sepPad = WorkbenchLayout.Scale(11, scale);
            canvas.FillRect(sepX, bar.Y + sepPad, 1, Math.Max(1, bar.Height - (2 * sepPad)), colors.Border);
        }
    }

    /// <summary>Draws a custom borderless window caption button (Minimize, Maximize/Restore, or Close) with pixel-sharp geometry.</summary>
    /// <param name="canvas">Target canvas.</param>
    /// <param name="rect">Button rectangle.</param>
    /// <param name="kind">Window control kind.</param>
    /// <param name="radius">Corner radius.</param>
    /// <param name="colors">Active theme palette.</param>
    /// <param name="scale">DPI scale factor.</param>
    /// <param name="hovered">Whether hovered.</param>
    /// <param name="windowState">Window state for Maximize vs Restore glyph.</param>
    private void PaintWindowControlButton(
        IPixelCanvas canvas,
        PixelRect rect,
        HitRegionKind kind,
        int radius,
        ThemeColors colors,
        float scale,
        bool hovered,
        WindowState windowState)
    {
        bool isClose = kind == HitRegionKind.WindowClose;
        if (hovered)
        {
            PixelColor hoverBg = isClose ? colors.CloseHoverBackground : colors.SurfaceHover;
            _rounded.DrawRoundedRect(canvas, rect, radius, hoverBg);
        }

        PixelColor fg = hovered && isClose ? PixelColor.White : (hovered ? colors.TextBright : colors.TextSecondary);
        int cx = rect.X + (rect.Width / 2);
        int cy = rect.Y + (rect.Height / 2);
        int stroke = Math.Max(1, (int)MathF.Round(1.25f * scale));

        if (kind == HitRegionKind.WindowMinimize)
        {
            int w = WorkbenchLayout.Scale(10, scale);
            canvas.FillRect(cx - (w / 2), cy + WorkbenchLayout.Scale(2, scale), w, stroke, fg);
            return;
        }

        if (kind == HitRegionKind.WindowMaximize)
        {
            int size = WorkbenchLayout.Scale(9, scale);
            int x0 = cx - (size / 2);
            int y0 = cy - (size / 2);

            if (windowState == WindowState.Maximized)
            {
                int offset = WorkbenchLayout.Scale(2, scale);
                int small = Math.Max(5, size - offset);
                DrawRectStroke(canvas, new PixelRect(x0 + offset, y0, small, small), stroke, fg);
                canvas.FillRect(x0, y0 + offset, small, small, hovered ? colors.SurfaceHover : colors.PanelBackground);
                DrawRectStroke(canvas, new PixelRect(x0, y0 + offset, small, small), stroke, fg);
            }
            else
            {
                DrawRectStroke(canvas, new PixelRect(x0, y0, size, size), stroke, fg);
            }

            return;
        }

        // Close "X" drawn with crisp symmetric diagonals
        int half = WorkbenchLayout.Scale(4, scale);
        for (int d = -half; d <= half; d++)
        {
            canvas.FillRect(cx + d - (stroke / 2), cy + d - (stroke / 2), stroke, stroke, fg);
            canvas.FillRect(cx + d - (stroke / 2), cy - d - (stroke / 2), stroke, stroke, fg);
        }
    }

    /// <summary>Draws a sharp rectangle outline of thickness <paramref name="stroke"/>.</summary>
    /// <param name="canvas">Target canvas.</param>
    /// <param name="rect">Target rectangle.</param>
    /// <param name="stroke">Line thickness in physical pixels.</param>
    /// <param name="color">Stroke color.</param>
    private static void DrawRectStroke(IPixelCanvas canvas, PixelRect rect, int stroke, PixelColor color)
    {
        canvas.FillRect(rect.X, rect.Y, rect.Width, stroke, color);
        canvas.FillRect(rect.X, rect.Bottom - stroke, rect.Width, stroke, color);
        canvas.FillRect(rect.X, rect.Y, stroke, rect.Height, color);
        canvas.FillRect(rect.Right - stroke, rect.Y, stroke, rect.Height, color);
    }

    /// <summary>Paints the left Views sidebar panel.</summary>
    /// <param name="canvas">Target canvas.</param>
    /// <param name="layout">Workbench layout.</param>
    /// <param name="session">Workbench state.</param>
    /// <param name="colors">Active palette.</param>
    /// <param name="scale">DPI scale factor.</param>
    /// <param name="hovered">Hovered hit region.</param>
    private void PaintSidebar(
        IPixelCanvas canvas,
        WorkbenchLayout layout,
        IWorkbenchSession session,
        ThemeColors colors,
        float scale,
        HitRegion hovered)
    {
        PixelRect sb = layout.SidebarRect;
        if (sb.Width <= 0)
        {
            return;
        }

        _rounded.DrawRoundedRect(canvas, sb, layout.PanelRadiusPx, colors.SidebarBackground, colors.Border);

        int padX = WorkbenchLayout.Scale(14, scale);
        _glyphs.DrawTextCenteredY(canvas, FontSlot.UiSmall, "VIEWS", sb.X + padX, sb.Y + WorkbenchLayout.Scale(8, scale), WorkbenchLayout.Scale(22, scale), colors.TextMuted);

        FilterCountSummary summary = session.Summary;
        ReadOnlySpan<int> counts = [summary.AllCount, summary.ActiveCount, summary.PausedCount, summary.CompletedCount, summary.FailedCount];
        string[] labels = ["All Downloads", "Active", "Paused", "Completed", "Failed"];
        PixelColor[] dots = [colors.TextSecondary, colors.InfoForeground, colors.CautionForeground, colors.SuccessForeground, colors.DestructiveForeground];

        for (int i = 0; i < layout.HitRegions.Count; i++)
        {
            HitRegion region = layout.HitRegions[i];
            if (region.Kind != HitRegionKind.SidebarFilter)
            {
                continue;
            }

            int idx = region.Index;
            bool selected = (int)session.ActiveFilter == idx;
            bool isHover = hovered.Kind == HitRegionKind.SidebarFilter && hovered.Index == idx;

            if (selected)
            {
                _rounded.DrawRoundedRect(canvas, region.Bounds, layout.ControlRadiusPx, colors.SelectionBackground);
                int edgeW = Math.Max(2, WorkbenchLayout.Scale(3, scale));
                int edgeInset = WorkbenchLayout.Scale(5, scale);
                canvas.FillRect(region.Bounds.X, region.Bounds.Y + edgeInset, edgeW, Math.Max(4, region.Bounds.Height - (2 * edgeInset)), colors.SelectedEdge);
            }
            else if (isHover)
            {
                _rounded.DrawRoundedRect(canvas, region.Bounds, layout.ControlRadiusPx, colors.Surface);
            }

            int dotSize = WorkbenchLayout.Scale(7, scale);
            int dotX = region.Bounds.X + WorkbenchLayout.Scale(10, scale);
            int dotY = region.Bounds.Y + ((region.Bounds.Height - dotSize) / 2);
            _rounded.DrawRoundedRect(canvas, new PixelRect(dotX, dotY, dotSize, dotSize), dotSize / 2, dots[idx]);

            PixelColor fg = selected ? colors.SelectionForeground : colors.TextPrimary;
            _glyphs.DrawTextCenteredY(
                canvas,
                selected ? FontSlot.UiBold : FontSlot.UiRegular,
                labels[idx],
                dotX + dotSize + WorkbenchLayout.Scale(9, scale),
                region.Bounds.Y,
                region.Bounds.Height,
                fg);

            string countText = counts[idx].ToString(CultureInfo.InvariantCulture);
            _glyphs.DrawTextRightAligned(
                canvas,
                FontSlot.MonoRegular,
                countText,
                region.Bounds.Right - WorkbenchLayout.Scale(10, scale),
                region.Bounds.Y,
                region.Bounds.Height,
                selected ? colors.SelectionForeground : colors.TextSecondary);
        }

        // Bottom save folder & shortcuts card
        int footerH = WorkbenchLayout.Scale(78, scale);
        if (sb.Height > WorkbenchLayout.Scale(260, scale))
        {
            PixelRect footer = new(sb.X + WorkbenchLayout.Scale(10, scale), sb.Bottom - footerH - WorkbenchLayout.Scale(10, scale), sb.Width - WorkbenchLayout.Scale(20, scale), footerH);
            _rounded.DrawRoundedRect(canvas, footer, layout.ControlRadiusPx, colors.Surface, colors.Border);

            int textX = footer.X + WorkbenchLayout.Scale(10, scale);
            int maxW = footer.Width - WorkbenchLayout.Scale(20, scale);
            _glyphs.DrawText(canvas, FontSlot.UiSmall, "SAVE FOLDER", textX, footer.Y + WorkbenchLayout.Scale(8, scale), colors.TextMuted, maxW);
            string folderName = Path.GetFileName(session.Settings.DefaultDownloadDirectory.TrimEnd(Path.DirectorySeparatorChar));
            if (string.IsNullOrEmpty(folderName))
            {
                folderName = session.Settings.DefaultDownloadDirectory;
            }

            _glyphs.DrawText(canvas, FontSlot.MonoRegular, folderName, textX, footer.Y + WorkbenchLayout.Scale(24, scale), colors.TextBright, maxW);
            _glyphs.DrawText(canvas, FontSlot.UiSmall, "Ctrl+N Add  |  Space Pause", textX, footer.Y + WorkbenchLayout.Scale(48, scale), colors.TextSecondary, maxW);
        }
    }

    /// <summary>Paints the main downloads table panel with aligned tabular figures and progress bars.</summary>
    /// <param name="canvas">Target canvas.</param>
    /// <param name="layout">Workbench layout.</param>
    /// <param name="session">Workbench state.</param>
    /// <param name="colors">Active palette.</param>
    /// <param name="scale">DPI scale factor.</param>
    /// <param name="hovered">Hovered hit region.</param>
    private void PaintDownloadsTable(
        IPixelCanvas canvas,
        WorkbenchLayout layout,
        IWorkbenchSession session,
        ThemeColors colors,
        float scale,
        HitRegion hovered)
    {
        PixelRect table = layout.TableRect;
        _rounded.DrawRoundedRect(canvas, table, layout.PanelRadiusPx, colors.PanelBackground, colors.Border);

        using PixelClipScope clip = canvas.PushClip(new PixelRect(table.X + 1, table.Y + 1, Math.Max(0, table.Width - 2), Math.Max(0, table.Height - 2)));

        int padX = WorkbenchLayout.Scale(14, scale);
        int statusColW = WorkbenchLayout.Scale(76, scale);
        int connColW = WorkbenchLayout.Scale(52, scale);
        int etaColW = WorkbenchLayout.Scale(68, scale);
        int speedColW = WorkbenchLayout.Scale(96, scale);
        int progColW = WorkbenchLayout.Scale(146, scale);
        int sizeColW = WorkbenchLayout.Scale(136, scale);

        int statusRight = table.Right - padX;
        int connRight = statusRight - statusColW;
        int etaRight = connRight - connColW;
        int speedRight = etaRight - etaColW;
        int progRight = speedRight - speedColW;
        int sizeRight = progRight - progColW;
        int nameX = table.X + padX;
        int nameMaxW = Math.Max(WorkbenchLayout.Scale(120, scale), sizeRight - sizeColW - nameX - WorkbenchLayout.Scale(12, scale));

        // Header bar
        PixelRect headerRect = new(table.X, table.Y, table.Width, layout.TableHeaderHeightPx);
        canvas.FillRect(headerRect.X, headerRect.Y, headerRect.Width, headerRect.Height, colors.Surface);
        canvas.FillRect(headerRect.X, headerRect.Bottom - 1, headerRect.Width, 1, colors.Border);

        _glyphs.DrawTextCenteredY(canvas, FontSlot.UiSmall, "NAME", nameX, headerRect.Y, headerRect.Height, colors.TextSecondary);
        _glyphs.DrawTextRightAligned(canvas, FontSlot.UiSmall, "SIZE", sizeRight, headerRect.Y, headerRect.Height, colors.TextSecondary);
        _glyphs.DrawTextRightAligned(canvas, FontSlot.UiSmall, "PROGRESS", progRight, headerRect.Y, headerRect.Height, colors.TextSecondary);
        _glyphs.DrawTextRightAligned(canvas, FontSlot.UiSmall, "SPEED", speedRight, headerRect.Y, headerRect.Height, colors.TextSecondary);
        _glyphs.DrawTextRightAligned(canvas, FontSlot.UiSmall, "ETA", etaRight, headerRect.Y, headerRect.Height, colors.TextSecondary);
        _glyphs.DrawTextRightAligned(canvas, FontSlot.UiSmall, "CONN", connRight, headerRect.Y, headerRect.Height, colors.TextSecondary);
        _glyphs.DrawTextRightAligned(canvas, FontSlot.UiSmall, "STATUS", statusRight, headerRect.Y, headerRect.Height, colors.TextSecondary);

        IReadOnlyList<DownloadRowView> rows = session.VisibleRows;
        int startY = headerRect.Bottom;

        if (rows.Count == 0)
        {
            int centerY = startY + ((table.Bottom - startY) / 2);
            string emptyTitle = session.Summary.AllCount == 0 ? "No downloads yet" : "No downloads match this view";
            string emptyHint = session.Summary.AllCount == 0
                ? "Click + Add URLs, press Ctrl+N, drop links here, or right-click a link in Chromium."
                : "Switch views on the left or press Escape to clear the filter.";
            int titleW = _glyphs.MeasureText(canvas, FontSlot.UiTitle, emptyTitle);
            int hintW = _glyphs.MeasureText(canvas, FontSlot.UiRegular, emptyHint);
            _glyphs.DrawText(canvas, FontSlot.UiTitle, emptyTitle, table.X + ((table.Width - titleW) / 2), centerY - WorkbenchLayout.Scale(20, scale), colors.TextPrimary);
            _glyphs.DrawText(canvas, FontSlot.UiRegular, emptyHint, table.X + ((table.Width - hintW) / 2), centerY + WorkbenchLayout.Scale(6, scale), colors.TextMuted);
            return;
        }

        int maxRows = Math.Max(0, (table.Bottom - startY) / Math.Max(1, layout.RowHeightPx));
        int drawCount = Math.Min(rows.Count, maxRows);

        for (int i = 0; i < drawCount; i++)
        {
            DownloadRowView row = rows[i];
            int y = startY + (i * layout.RowHeightPx);
            PixelRect rowRect = new(table.X, y, table.Width, layout.RowHeightPx);
            bool isHover = hovered.Kind == HitRegionKind.DownloadRow && hovered.Index == i;

            if (row.IsSelected)
            {
                canvas.FillRect(rowRect.X, rowRect.Y, rowRect.Width, rowRect.Height, colors.SelectionBackground);
                canvas.FillRect(rowRect.X, rowRect.Y, WorkbenchLayout.Scale(3, scale), rowRect.Height, colors.SelectedEdge);
            }
            else if (isHover)
            {
                canvas.FillRect(rowRect.X, rowRect.Y, rowRect.Width, rowRect.Height, colors.Surface);
            }

            canvas.FillRect(rowRect.X, rowRect.Bottom - 1, rowRect.Width, 1, colors.Border);

            PixelColor nameColor = row.IsSelected ? colors.SelectionForeground : colors.TextBright;
            PixelColor subColor = row.IsSelected ? colors.SelectionForeground : colors.TextSecondary;
            (PixelColor statusFg, PixelColor statusBg) = ResolveStatusPair(row.Status, colors);

            _glyphs.DrawText(canvas, FontSlot.UiBold, row.FileName, nameX, y + WorkbenchLayout.Scale(4, scale), nameColor, nameMaxW);
            _glyphs.DrawText(canvas, FontSlot.UiSmall, row.HostLabel, nameX, y + WorkbenchLayout.Scale(21, scale), subColor, nameMaxW);

            _glyphs.DrawTextRightAligned(canvas, FontSlot.MonoRegular, row.SizeLabel, sizeRight, y, layout.RowHeightPx, subColor);

            int barW = WorkbenchLayout.Scale(78, scale);
            int barH = WorkbenchLayout.Scale(6, scale);
            int barX = progRight - WorkbenchLayout.Scale(52, scale) - barW;
            int barY = y + ((layout.RowHeightPx - barH) / 2);
            _rounded.DrawRoundedRect(canvas, new PixelRect(barX, barY, barW, barH), barH / 2, colors.Surface);
            int fillW = (int)Math.Round(barW * Math.Clamp(row.ProgressFraction, 0.0, 1.0));
            if (fillW > 0)
            {
                PixelColor barFill = row.Status is TransferStatus.Downloading or TransferStatus.Probing or TransferStatus.Queued
                    ? colors.BrandMarkAccent
                    : statusFg;
                _rounded.DrawRoundedRect(canvas, new PixelRect(barX, barY, Math.Max(barH, fillW), barH), barH / 2, barFill);
            }

            _glyphs.DrawTextRightAligned(canvas, FontSlot.MonoRegular, row.ProgressLabel, progRight, y, layout.RowHeightPx, nameColor);
            PixelColor speedColor = row.Status == TransferStatus.Downloading
                ? colors.InfoForeground
                : subColor;
            _glyphs.DrawTextRightAligned(canvas, FontSlot.MonoRegular, row.SpeedLabel, speedRight, y, layout.RowHeightPx, speedColor);
            _glyphs.DrawTextRightAligned(canvas, FontSlot.MonoRegular, row.EtaLabel, etaRight, y, layout.RowHeightPx, subColor);
            _glyphs.DrawTextRightAligned(canvas, FontSlot.MonoRegular, row.ConnectionsLabel, connRight, y, layout.RowHeightPx, subColor);

            int badgeW = WorkbenchLayout.Scale(64, scale);
            int badgeH = WorkbenchLayout.Scale(20, scale);
            PixelRect badgeRect = new(statusRight - badgeW, y + ((layout.RowHeightPx - badgeH) / 2), badgeW, badgeH);
            _rounded.DrawRoundedRect(canvas, badgeRect, WorkbenchLayout.Scale(4, scale), statusBg);
            int badgeTextW = _glyphs.MeasureText(canvas, FontSlot.UiSmall, row.StatusLabel);
            _glyphs.DrawTextCenteredY(canvas, FontSlot.UiSmall, row.StatusLabel, badgeRect.X + ((badgeRect.Width - badgeTextW) / 2), badgeRect.Y, badgeRect.Height, statusFg);
        }
    }

    /// <summary>Paints the collapsible bottom Inspector panel showing the live multi-segment range map and 60-second throughput sparkline.</summary>
    /// <param name="canvas">Target canvas.</param>
    /// <param name="layout">Workbench layout.</param>
    /// <param name="session">Workbench state.</param>
    /// <param name="colors">Active palette.</param>
    /// <param name="scale">DPI scale factor.</param>
    private void PaintInspector(
        IPixelCanvas canvas,
        WorkbenchLayout layout,
        IWorkbenchSession session,
        ThemeColors colors,
        float scale)
    {
        PixelRect insp = layout.InspectorRect;
        if (insp.Width <= 0 || insp.Height <= 0)
        {
            return;
        }

        _rounded.DrawRoundedRect(canvas, insp, layout.PanelRadiusPx, colors.PanelBackground, colors.Border);

        int padX = WorkbenchLayout.Scale(14, scale);
        int headerH = WorkbenchLayout.Scale(28, scale);
        canvas.FillRect(insp.X + 1, insp.Y + headerH, Math.Max(0, insp.Width - 2), 1, colors.Border);

        DownloadSnapshot? sel = session.SelectedDownload;
        if (sel is null)
        {
            _glyphs.DrawTextCenteredY(canvas, FontSlot.UiSmall, "INSPECTOR", insp.X + padX, insp.Y, headerH, colors.TextMuted);
            _glyphs.DrawTextCenteredY(canvas, FontSlot.UiRegular, "Select a download to inspect its segment map, throughput graph, and destination path.", insp.X + padX, insp.Y + headerH, insp.Height - headerH, colors.TextMuted);
            return;
        }

        _glyphs.DrawTextCenteredY(canvas, FontSlot.UiBold, sel.FileName, insp.X + padX, insp.Y, headerH, colors.TextBright, insp.Width / 2);
        string metaRight = sel.SupportsResume
            ? string.Create(CultureInfo.InvariantCulture, $"HTTP 206 Resume  |  {sel.Segments.Count} segments  |  {sel.ActiveConnections}/{sel.MaxConnections} conn")
            : "Sequential stream (no range resume)";
        _glyphs.DrawTextRightAligned(canvas, FontSlot.UiSmall, metaRight, insp.Right - padX, insp.Y, headerH, colors.TextSecondary);

        int contentY = insp.Y + headerH + WorkbenchLayout.Scale(10, scale);
        int innerW = insp.Width - (2 * padX);
        int gap = WorkbenchLayout.Scale(16, scale);
        int leftW = (innerW * 58) / 100;
        int rightW = innerW - leftW - gap;

        _glyphs.DrawText(canvas, FontSlot.UiSmall, "SEGMENT RANGE MAP", insp.X + padX, contentY, colors.TextMuted);
        int segBarY = contentY + WorkbenchLayout.Scale(18, scale);
        int segBarH = WorkbenchLayout.Scale(24, scale);
        PixelRect segTrack = new(insp.X + padX, segBarY, leftW, segBarH);
        _rounded.DrawRoundedRect(canvas, segTrack, WorkbenchLayout.Scale(5, scale), colors.Canvas, colors.Border);

        PaintSegmentMap(canvas, segTrack, sel, colors, scale);

        int metaY = segTrack.Bottom + WorkbenchLayout.Scale(10, scale);
        string urlLine = "URL: " + sel.Url.AbsoluteUri;
        _glyphs.DrawText(canvas, FontSlot.MonoRegular, urlLine, insp.X + padX, metaY, colors.TextSecondary, leftW);

        string secondLine = sel.Failure is not null
            ? $"Error ({sel.Failure.Code}): {sel.Failure.Message}"
            : "File: " + sel.DestinationPath;
        PixelColor secondColor = sel.Failure is not null ? colors.DestructiveForeground : colors.TextMuted;
        _glyphs.DrawText(canvas, FontSlot.MonoRegular, secondLine, insp.X + padX, metaY + WorkbenchLayout.Scale(18, scale), secondColor, leftW);

        int rightX = insp.X + padX + leftW + gap;
        _glyphs.DrawText(canvas, FontSlot.UiSmall, "THROUGHPUT HISTORY (60S)", rightX, contentY, colors.TextMuted);
        PixelRect sparkRect = new(rightX, segBarY, rightW, WorkbenchLayout.Scale(56, scale));
        _rounded.DrawRoundedRect(canvas, sparkRect, WorkbenchLayout.Scale(5, scale), colors.Canvas, colors.Border);
        PaintSparkline(canvas, sparkRect, sel.RateHistory, colors, scale);
    }

    /// <summary>Renders proportional segment progress blocks and active worker cursors inside <paramref name="track"/>.</summary>
    /// <param name="canvas">Target canvas.</param>
    /// <param name="track">Segment map track rectangle.</param>
    /// <param name="snapshot">Selected download snapshot.</param>
    /// <param name="colors">Active palette.</param>
    /// <param name="scale">DPI scale factor.</param>
    private static void PaintSegmentMap(
        IPixelCanvas canvas,
        PixelRect track,
        DownloadSnapshot snapshot,
        ThemeColors colors,
        float scale)
    {
        int inset = WorkbenchLayout.Scale(3, scale);
        int innerX = track.X + inset;
        int innerY = track.Y + inset;
        int innerW = Math.Max(1, track.Width - (2 * inset));
        int innerH = Math.Max(1, track.Height - (2 * inset));

        if (snapshot.Status == TransferStatus.Completed)
        {
            canvas.FillRect(innerX, innerY, innerW, innerH, colors.SuccessForeground);
            return;
        }

        long total = snapshot.TotalBytes ?? 0L;
        if (total <= 0 || snapshot.Segments.Count == 0)
        {
            int fallbackW = (int)Math.Round(innerW * (snapshot.ProgressFraction ?? 0.0));
            if (fallbackW > 0)
            {
                (PixelColor statusFg, _) = ResolveStatusPair(snapshot.Status, colors);
                canvas.FillRect(innerX, innerY, fallbackW, innerH, statusFg);
            }

            return;
        }

        for (int i = 0; i < snapshot.Segments.Count; i++)
        {
            SegmentSnapshot seg = snapshot.Segments[i];
            int x0 = innerX + (int)((seg.StartOffset * innerW) / total);
            int x1 = innerX + (int)((seg.EndOffset * innerW) / total);
            int xCur = innerX + (int)((seg.CurrentOffset * innerW) / total);

            if (i > 0 && x0 > innerX)
            {
                canvas.FillRect(x0, innerY, 1, innerH, colors.Border);
            }

            int doneW = Math.Max(0, xCur - x0 - 1);
            if (doneW > 0)
            {
                PixelColor segColor = seg.CurrentOffset >= seg.EndOffset
                    ? colors.SuccessForeground
                    : seg.IsActive
                        ? colors.BrandMarkAccent
                        : colors.CautionForeground;
                canvas.FillRect(x0 + 1, innerY, doneW, innerH, segColor);
            }

            if (seg.IsActive && xCur < x1)
            {
                canvas.FillRect(xCur, innerY, Math.Max(2, WorkbenchLayout.Scale(2, scale)), innerH, colors.InfoForeground);
            }
        }
    }

    /// <summary>Renders a vertical bar sparkline of historical throughput samples inside <paramref name="rect"/>.</summary>
    /// <param name="canvas">Target canvas.</param>
    /// <param name="rect">Sparkline bounding rectangle.</param>
    /// <param name="history">Ordered throughput samples in bytes/sec.</param>
    /// <param name="colors">Active palette.</param>
    /// <param name="scale">DPI scale factor.</param>
    private static void PaintSparkline(
        IPixelCanvas canvas,
        PixelRect rect,
        IReadOnlyList<double> history,
        ThemeColors colors,
        float scale)
    {
        if (history.Count == 0)
        {
            return;
        }

        double peak = 1.0;
        for (int i = 0; i < history.Count; i++)
        {
            if (history[i] > peak)
            {
                peak = history[i];
            }
        }

        int pad = WorkbenchLayout.Scale(4, scale);
        int innerW = Math.Max(1, rect.Width - (2 * pad));
        int innerH = Math.Max(1, rect.Height - (2 * pad));
        int slots = Math.Max(1, history.Count);
        float step = (float)innerW / slots;
        int barW = Math.Max(1, (int)MathF.Floor(step) - 1);

        PixelColor barColor = new(colors.InfoForeground.Red, colors.InfoForeground.Green, colors.InfoForeground.Blue, 220);
        for (int i = 0; i < history.Count; i++)
        {
            double frac = Math.Clamp(history[i] / peak, 0.0, 1.0);
            int h = Math.Max(history[i] > 0 ? 2 : 0, (int)Math.Round(frac * innerH));
            if (h > 0)
            {
                int bx = rect.X + pad + (int)MathF.Floor(i * step);
                int by = rect.Bottom - pad - h;
                canvas.FillRect(bx, by, barW, h, barColor);
            }
        }
    }

    /// <summary>Paints the slim bottom status strip.</summary>
    /// <param name="canvas">Target canvas.</param>
    /// <param name="layout">Workbench layout.</param>
    /// <param name="session">Workbench state.</param>
    /// <param name="colors">Active palette.</param>
    /// <param name="scale">DPI scale factor.</param>
    private void PaintStatusBar(
        IPixelCanvas canvas,
        WorkbenchLayout layout,
        IWorkbenchSession session,
        ThemeColors colors,
        float scale)
    {
        PixelRect bar = layout.StatusBarRect;
        canvas.FillRect(bar.X, bar.Y, bar.Width, bar.Height, colors.PanelBackground);
        canvas.FillRect(bar.X, bar.Y, bar.Width, 1, colors.Border);

        int padX = WorkbenchLayout.Scale(12, scale);
        _glyphs.DrawTextCenteredY(canvas, FontSlot.UiSmall, session.StatusNotice, bar.X + padX, bar.Y, bar.Height, colors.TextSecondary);

        FilterCountSummary summary = session.Summary;
        string speedText = summary.TotalActiveRate.BytesPerSecond > 0.5
            ? string.Create(CultureInfo.InvariantCulture, $"{summary.TotalActiveRate.MegabytesPerSecond:0.0} MB/s")
            : "Idle";
        string themeLabel = session.Theme == UiThemeKind.Dark ? "Dark" : "Light";
        string rightText = string.Create(
            CultureInfo.InvariantCulture,
            $"Total: {speedText}  |  Active: {summary.ActiveCount} ({summary.ActiveConnectionCount} conn)  |  {themeLabel}");

        _glyphs.DrawTextRightAligned(canvas, FontSlot.MonoRegular, rightText, bar.Right - padX, bar.Y, bar.Height, colors.TextSecondary);
    }

    /// <summary>Paints the centered Add URLs batch dialog over a dimmed scrim.</summary>
    /// <param name="canvas">Target canvas.</param>
    /// <param name="layout">Workbench layout.</param>
    /// <param name="session">Workbench state.</param>
    /// <param name="colors">Active palette.</param>
    /// <param name="scale">DPI scale factor.</param>
    /// <param name="hovered">Hovered hit region.</param>
    private void PaintAddUrlsModal(
        IPixelCanvas canvas,
        WorkbenchLayout layout,
        IWorkbenchSession session,
        ThemeColors colors,
        float scale,
        HitRegion hovered)
    {
        canvas.FillRect(0, 0, canvas.Width, canvas.Height, colors.Scrim);

        PixelRect card = layout.ModalRect;
        _rounded.DrawRoundedRect(canvas, card, WorkbenchLayout.Scale(10, scale), colors.PanelBackground, colors.Border);

        int pad = WorkbenchLayout.Scale(18, scale);
        AddUrlsDialogView dlg = session.AddDialog;

        _glyphs.DrawText(canvas, FontSlot.UiTitle, "Add Download URLs", card.X + pad, card.Y + pad, colors.TextBright);
        string detectedBadge = dlg.DetectedUrlCount == 1
            ? "1 URL detected"
            : string.Create(CultureInfo.InvariantCulture, $"{dlg.DetectedUrlCount} URLs detected");
        _glyphs.DrawTextRightAligned(
            canvas,
            FontSlot.MonoRegular,
            detectedBadge,
            card.Right - pad,
            card.Y + pad,
            WorkbenchLayout.Scale(22, scale),
            dlg.DetectedUrlCount > 0 ? colors.SuccessForeground : colors.TextMuted);

        _glyphs.DrawText(
            canvas,
            FontSlot.UiSmall,
            "Enter or paste one or more HTTP/HTTPS links (Ctrl+V to paste, Ctrl+Enter to start).",
            card.X + pad,
            card.Y + pad + WorkbenchLayout.Scale(26, scale),
            colors.TextSecondary);

        int boxY = card.Y + pad + WorkbenchLayout.Scale(48, scale);
        int boxH = card.Height - (2 * pad) - WorkbenchLayout.Scale(118, scale);
        PixelRect inputBox = new(card.X + pad, boxY, card.Width - (2 * pad), Math.Max(WorkbenchLayout.Scale(80, scale), boxH));
        PixelColor inputBg = session.Theme == UiThemeKind.Light ? colors.PanelBackground : colors.Canvas;
        _rounded.DrawRoundedRect(canvas, inputBox, layout.ControlRadiusPx, inputBg, colors.SelectedEdge);

        using (canvas.PushClip(new PixelRect(inputBox.X + 4, inputBox.Y + 4, Math.Max(0, inputBox.Width - 8), Math.Max(0, inputBox.Height - 8))))
        {
            if (string.IsNullOrEmpty(dlg.InputText))
            {
                _glyphs.DrawText(
                    canvas,
                    FontSlot.MonoRegular,
                    "https://releases.ubuntu.com/24.04/ubuntu-24.04-desktop-amd64.iso",
                    inputBox.X + WorkbenchLayout.Scale(10, scale),
                    inputBox.Y + WorkbenchLayout.Scale(10, scale),
                    colors.TextMuted);
            }
            else
            {
                string[] lines = dlg.InputText.Split('\n');
                int lineH = _glyphs.GetLineHeight(FontSlot.MonoRegular) + WorkbenchLayout.Scale(3, scale);
                int y = inputBox.Y + WorkbenchLayout.Scale(8, scale);
                for (int i = 0; i < lines.Length && y < inputBox.Bottom; i++)
                {
                    string display = i == lines.Length - 1 ? lines[i] + "|" : lines[i];
                    _glyphs.DrawText(canvas, FontSlot.MonoRegular, display, inputBox.X + WorkbenchLayout.Scale(10, scale), y, colors.TextBright, inputBox.Width - WorkbenchLayout.Scale(20, scale));
                    y += lineH;
                }
            }
        }

        int infoY = inputBox.Bottom + WorkbenchLayout.Scale(8, scale);
        if (!string.IsNullOrEmpty(dlg.ErrorMessage))
        {
            _glyphs.DrawText(canvas, FontSlot.UiSmall, dlg.ErrorMessage, card.X + pad, infoY, colors.DestructiveForeground, card.Width - (2 * pad));
        }
        else
        {
            _glyphs.DrawText(canvas, FontSlot.UiSmall, "Save to: " + dlg.DestinationDirectory, card.X + pad, infoY, colors.TextSecondary, card.Width - (2 * pad));
        }

        for (int i = 0; i < layout.HitRegions.Count; i++)
        {
            HitRegion region = layout.HitRegions[i];
            bool isHover = hovered.Kind == region.Kind;
            switch (region.Kind)
            {
                case HitRegionKind.ModalPaste:
                    PaintSecondaryButton(canvas, region.Bounds, "Paste URLs", layout.ControlRadiusPx, colors, isHover, enabled: true);
                    break;
                case HitRegionKind.ModalStartPausedToggle:
                    string pauseToggle = dlg.StartPaused ? "[x] Start paused" : "[ ] Start paused";
                    PaintSecondaryButton(canvas, region.Bounds, pauseToggle, layout.ControlRadiusPx, colors, isHover || dlg.StartPaused, enabled: true);
                    break;
                case HitRegionKind.ModalCancel:
                    PaintSecondaryButton(canvas, region.Bounds, "Cancel", layout.ControlRadiusPx, colors, isHover, enabled: true);
                    break;
                case HitRegionKind.ModalSubmit:
                    string submitLabel = dlg.StartPaused ? "Add Paused" : "Download";
                    PaintPrimaryButton(canvas, region.Bounds, submitLabel, layout.ControlRadiusPx, colors, isHover);
                    break;
            }
        }
    }

    /// <summary>Paints the standard About WirePull dialog matching LiteNova's EscMark template.</summary>
    /// <param name="canvas">Target canvas.</param>
    /// <param name="layout">Workbench layout.</param>
    /// <param name="colors">Active theme palette.</param>
    /// <param name="scale">DPI scale factor.</param>
    /// <param name="hovered">Hovered hit region.</param>
    private void PaintAboutModal(
        IPixelCanvas canvas,
        WorkbenchLayout layout,
        ThemeColors colors,
        float scale,
        HitRegion hovered)
    {
        canvas.FillRect(0, 0, canvas.Width, canvas.Height, colors.Scrim);

        PixelRect card = layout.ModalRect;
        _rounded.DrawRoundedRect(canvas, card, WorkbenchLayout.Scale(10, scale), colors.PanelBackground, colors.Border);

        AppMetadata metadata = AppMetadata.Current;
        int pad = WorkbenchLayout.Scale(22, scale);
        int headerH = WorkbenchLayout.Scale(40, scale);

        // Modal title bar matching standard desktop About header.
        canvas.FillRect(card.X + 1, card.Y + headerH, Math.Max(0, card.Width - 2), 1, colors.Border);
        _glyphs.DrawTextCenteredY(canvas, FontSlot.UiBold, $"About {metadata.Name}", card.X + pad, card.Y, headerH, colors.TextBright);

        int y = card.Y + headerH + WorkbenchLayout.Scale(18, scale);
        int markSize = WorkbenchLayout.Scale(24, scale);
        _brandMark.DrawMark(canvas, new PixelRect(card.X + pad, y, markSize, markSize), colors.BrandMarkInk, colors.BrandMarkAccent);

        int titleX = card.X + pad + markSize + WorkbenchLayout.Scale(10, scale);
        int wireW = _glyphs.MeasureText(canvas, FontSlot.UiTitle, "Wire");
        _glyphs.DrawTextCenteredY(canvas, FontSlot.UiTitle, "Wire", titleX, y, markSize, colors.TextBright);
        int pullW = _glyphs.MeasureText(canvas, FontSlot.UiTitle, "Pull");
        _glyphs.DrawTextCenteredY(canvas, FontSlot.UiTitle, "Pull", titleX + wireW, y, markSize, colors.BrandWordmarkAccent);
        _glyphs.DrawTextCenteredY(canvas, FontSlot.MonoRegular, $"  v{metadata.Version}", titleX + wireW + pullW + WorkbenchLayout.Scale(2, scale), y, markSize, colors.TextMuted);

        y += markSize + WorkbenchLayout.Scale(12, scale);
        _glyphs.DrawText(canvas, FontSlot.UiRegular, metadata.Tagline, card.X + pad, y, colors.TextPrimary, card.Width - (2 * pad));

        y += WorkbenchLayout.Scale(22, scale);
        _glyphs.DrawText(canvas, FontSlot.UiBold, metadata.Vendor, card.X + pad, y, colors.InfoForeground, card.Width - (2 * pad));

        y += WorkbenchLayout.Scale(26, scale);
        canvas.FillRect(card.X + pad, y, Math.Max(0, card.Width - (2 * pad)), 1, colors.Border);
        y += WorkbenchLayout.Scale(14, scale);

        int labelColW = WorkbenchLayout.Scale(88, scale);
        int valueX = card.X + pad + labelColW;
        int valueMaxW = Math.Max(WorkbenchLayout.Scale(120, scale), card.Right - pad - valueX);
        int rowStep = WorkbenchLayout.Scale(22, scale);

        ReadOnlySpan<(string Key, string Value)> rows =
        [
            ("Runtime", metadata.Runtime),
            ("Renderer", metadata.Renderer),
            ("Platform", metadata.Platform),
            ("License", metadata.License),
        ];

        for (int i = 0; i < rows.Length; i++)
        {
            (string key, string val) = rows[i];
            _glyphs.DrawText(canvas, FontSlot.UiSmall, key, card.X + pad, y, colors.TextMuted);
            _glyphs.DrawText(canvas, FontSlot.MonoRegular, val, valueX, y, colors.TextSecondary, valueMaxW);
            y += rowStep;
        }

        int footerSepY = card.Bottom - WorkbenchLayout.Scale(64, scale);
        canvas.FillRect(card.X + 1, footerSepY, Math.Max(0, card.Width - 2), 1, colors.Border);

        for (int i = 0; i < layout.HitRegions.Count; i++)
        {
            HitRegion region = layout.HitRegions[i];
            bool isHover = hovered.Kind == region.Kind;
            switch (region.Kind)
            {
                case HitRegionKind.AboutCopyInfo:
                    PaintSecondaryButton(canvas, region.Bounds, "Copy Info", layout.ControlRadiusPx, colors, isHover, enabled: true);
                    break;
                case HitRegionKind.AboutClose:
                    PaintPrimaryButton(canvas, region.Bounds, "Close", layout.ControlRadiusPx, colors, isHover);
                    break;
            }
        }
    }

    /// <summary>Draws a LiteNova milled Saffron primary action button with Kohl Navy text (8.6:1 contrast).</summary>
    /// <param name="canvas">Target canvas.</param>
    /// <param name="rect">Button rectangle.</param>
    /// <param name="label">Button text.</param>
    /// <param name="radius">Corner radius.</param>
    /// <param name="colors">Active palette.</param>
    /// <param name="hovered">Whether hovered.</param>
    private void PaintPrimaryButton(IPixelCanvas canvas, PixelRect rect, string label, int radius, ThemeColors colors, bool hovered)
    {
        if (hovered || rect.Height <= 4)
        {
            _rounded.DrawRoundedRect(canvas, rect, radius, hovered ? colors.PrimaryActionHover : colors.PrimaryActionBottom);
        }
        else
        {
            const int bands = 6;
            for (int i = 0; i < bands; i++)
            {
                int y0 = rect.Y + ((rect.Height * i) / bands);
                int y1 = rect.Y + ((rect.Height * (i + 1)) / bands);
                if (y1 <= y0)
                {
                    continue;
                }

                float t = i / (float)(bands - 1);
                byte r = (byte)MathF.Round(colors.PrimaryActionTop.Red + ((colors.PrimaryActionBottom.Red - colors.PrimaryActionTop.Red) * t));
                byte g = (byte)MathF.Round(colors.PrimaryActionTop.Green + ((colors.PrimaryActionBottom.Green - colors.PrimaryActionTop.Green) * t));
                byte b = (byte)MathF.Round(colors.PrimaryActionTop.Blue + ((colors.PrimaryActionBottom.Blue - colors.PrimaryActionTop.Blue) * t));
                using (canvas.PushClip(new PixelRect(rect.X, y0, rect.Width, y1 - y0)))
                {
                    _rounded.DrawRoundedRect(canvas, rect, radius, new PixelColor(r, g, b));
                }
            }
        }

        if (rect.Width > (2 * radius))
        {
            canvas.FillRect(rect.X + radius, rect.Y, rect.Width - (2 * radius), 1, colors.PrimaryActionHighlight);
        }

        int textW = _glyphs.MeasureText(canvas, FontSlot.UiBold, label);
        _glyphs.DrawTextCenteredY(canvas, FontSlot.UiBold, label, rect.X + ((rect.Width - textW) / 2), rect.Y, rect.Height, colors.PrimaryActionForeground);
    }

    /// <summary>Draws a secondary surface button.</summary>
    /// <param name="canvas">Target canvas.</param>
    /// <param name="rect">Button rectangle.</param>
    /// <param name="label">Button text.</param>
    /// <param name="radius">Corner radius.</param>
    /// <param name="colors">Active palette.</param>
    /// <param name="hovered">Whether hovered or active.</param>
    /// <param name="enabled">Whether enabled.</param>
    private void PaintSecondaryButton(IPixelCanvas canvas, PixelRect rect, string label, int radius, ThemeColors colors, bool hovered, bool enabled)
    {
        PixelColor bg = enabled && hovered ? colors.SurfaceHover : colors.Surface;
        PixelColor fg = enabled ? colors.TextPrimary : colors.TextMuted;
        _rounded.DrawRoundedRect(canvas, rect, radius, bg, colors.Border);
        int textW = _glyphs.MeasureText(canvas, FontSlot.UiRegular, label);
        _glyphs.DrawTextCenteredY(canvas, FontSlot.UiRegular, label, rect.X + ((rect.Width - textW) / 2), rect.Y, rect.Height, fg);
    }

    /// <summary>Maps a <see cref="TransferStatus"/> to its LiteNova borderless soft-wash foreground and background pair.</summary>
    /// <param name="status">Transfer lifecycle status.</param>
    /// <param name="colors">Active palette.</param>
    /// <returns>Accessible foreground and soft-wash background color pair.</returns>
    private static (PixelColor Foreground, PixelColor Background) ResolveStatusPair(TransferStatus status, ThemeColors colors)
        => status switch
        {
            TransferStatus.Downloading or TransferStatus.Probing or TransferStatus.Queued => (colors.InfoForeground, colors.InfoBackground),
            TransferStatus.Paused or TransferStatus.Pausing => (colors.CautionForeground, colors.CautionBackground),
            TransferStatus.Completed => (colors.SuccessForeground, colors.SuccessBackground),
            TransferStatus.Failed or TransferStatus.Canceled => (colors.DestructiveForeground, colors.DestructiveBackground),
            _ => (colors.NeutralForeground, colors.NeutralBackground),
        };
}
