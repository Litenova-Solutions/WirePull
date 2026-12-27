using DirectPixels.Abstractions.Pixels;
using WirePull.Workbench.Abstractions;
using WirePull.Workbench.Abstractions.Models;

namespace WirePull.Linux.Rendering;

/// <summary>
///     Computes responsive physical-pixel layout rectangles and interactive hit regions for WirePull's custom borderless desktop UI.
/// </summary>
internal sealed class WorkbenchLayout
{
    /// <summary>Backing list of computed hit targets.</summary>
    private readonly List<HitRegion> _hitRegions = new(64);

    /// <summary>Number of front-most modal hit regions active when a modal dialog is open.</summary>
    private int _modalHitCount;

    /// <summary>Custom integrated window top bar rectangle (titlebar + toolbar + window controls).</summary>
    public PixelRect TopBarRect { get; private set; }

    /// <summary>Left Views sidebar panel rectangle (empty when collapsed).</summary>
    public PixelRect SidebarRect { get; private set; }

    /// <summary>Main downloads table panel rectangle.</summary>
    public PixelRect TableRect { get; private set; }

    /// <summary>Bottom inspector panel rectangle (empty when collapsed).</summary>
    public PixelRect InspectorRect { get; private set; }

    /// <summary>Bottom status strip rectangle.</summary>
    public PixelRect StatusBarRect { get; private set; }

    /// <summary>Centered Add URLs modal card rectangle (empty when closed).</summary>
    public PixelRect ModalRect { get; private set; }

    /// <summary>Height of each table row in physical pixels.</summary>
    public int RowHeightPx { get; private set; }

    /// <summary>Height of the table column header strip in physical pixels.</summary>
    public int TableHeaderHeightPx { get; private set; }

    /// <summary>Outer panel corner radius in physical pixels.</summary>
    public int PanelRadiusPx { get; private set; }

    /// <summary>Control corner radius in physical pixels.</summary>
    public int ControlRadiusPx { get; private set; }

    /// <summary>Computed interactive hit targets ordered from front-most to back-most.</summary>
    public IReadOnlyList<HitRegion> HitRegions => _hitRegions;

    /// <summary>Recomputes all panel bounds and hit regions for the current framebuffer dimensions and workbench state.</summary>
    /// <param name="width">Physical framebuffer width.</param>
    /// <param name="height">Physical framebuffer height.</param>
    /// <param name="scale">DPI scale factor.</param>
    /// <param name="session">Current workbench state.</param>
    public void Compute(int width, int height, float scale, IWorkbenchSession session)
    {
        _hitRegions.Clear();
        int gap = Scale(8, scale);
        int pad = Scale(8, scale);
        PanelRadiusPx = Scale(9, scale);
        ControlRadiusPx = Scale(6, scale);

        int topBarH = Scale(42, scale);
        int statusH = Scale(24, scale);
        int inspectorH = session.IsInspectorVisible ? Scale(144, scale) : 0;
        int sidebarW = session.IsSidebarVisible && width >= Scale(720, scale) ? Scale(202, scale) : 0;

        RowHeightPx = Scale(38, scale);
        TableHeaderHeightPx = Scale(30, scale);

        // Edge-to-edge custom top bar flush with the top of the borderless window.
        TopBarRect = new PixelRect(0, 0, width, topBarH);
        StatusBarRect = new PixelRect(0, Math.Max(0, height - statusH), width, statusH);

        int bodyTop = TopBarRect.Bottom + gap;
        int bodyBottom = StatusBarRect.Y - gap;
        int bodyHeight = Math.Max(0, bodyBottom - bodyTop);

        int tableAreaHeight = inspectorH > 0
            ? Math.Max(Scale(120, scale), bodyHeight - inspectorH - gap)
            : bodyHeight;

        if (sidebarW > 0)
        {
            SidebarRect = new PixelRect(pad, bodyTop, sidebarW, bodyHeight);
            int rightX = SidebarRect.Right + gap;
            int rightW = Math.Max(0, width - pad - rightX);
            TableRect = new PixelRect(rightX, bodyTop, rightW, tableAreaHeight);
            InspectorRect = inspectorH > 0
                ? new PixelRect(rightX, TableRect.Bottom + gap, rightW, Math.Max(0, bodyBottom - (TableRect.Bottom + gap)))
                : default;
        }
        else
        {
            SidebarRect = default;
            int fullW = Math.Max(0, width - (2 * pad));
            TableRect = new PixelRect(pad, bodyTop, fullW, tableAreaHeight);
            InspectorRect = inspectorH > 0
                ? new PixelRect(pad, TableRect.Bottom + gap, fullW, Math.Max(0, bodyBottom - (TableRect.Bottom + gap)))
                : default;
        }

        if (session.ActiveDialog == WorkbenchDialogKind.AddUrls)
        {
            int modalW = Math.Min(width - Scale(40, scale), Scale(620, scale));
            int modalH = Math.Min(height - Scale(40, scale), Scale(324, scale));
            ModalRect = new PixelRect((width - modalW) / 2, (height - modalH) / 2, modalW, modalH);
            AddModalHitRegions(scale);
            _modalHitCount = _hitRegions.Count;
        }
        else if (session.ActiveDialog == WorkbenchDialogKind.About)
        {
            int modalW = Math.Min(width - Scale(40, scale), Scale(476, scale));
            int modalH = Math.Min(height - Scale(40, scale), Scale(312, scale));
            ModalRect = new PixelRect((width - modalW) / 2, (height - modalH) / 2, modalW, modalH);
            AddAboutHitRegions(scale);
            _modalHitCount = _hitRegions.Count;
        }
        else
        {
            ModalRect = default;
            _modalHitCount = 0;
        }

        AddTopBarHitRegions(scale);
        AddSidebarHitRegions(scale);
        AddTableRowHitRegions(session);
    }

    /// <summary>Finds the front-most interactive <see cref="HitRegion"/> containing <c>(x, y)</c>.</summary>
    /// <param name="x">Physical X coordinate.</param>
    /// <param name="y">Physical Y coordinate.</param>
    /// <returns>Matching hit region, or a default <see cref="HitRegionKind.None"/> region.</returns>
    public HitRegion HitTest(int x, int y)
    {
        int limit = _modalHitCount > 0 ? _modalHitCount : _hitRegions.Count;
        for (int i = 0; i < limit; i++)
        {
            if (_hitRegions[i].Contains(x, y))
            {
                return _hitRegions[i];
            }
        }

        return default;
    }

    /// <summary>Checks whether physical point <c>(x, y)</c> lies in empty draggable space inside the custom top bar.</summary>
    /// <param name="x">Physical X coordinate.</param>
    /// <param name="y">Physical Y coordinate.</param>
    /// <returns><see langword="true"/> when inside <see cref="TopBarRect"/> and not over any interactive control.</returns>
    public bool IsDraggableTopBarPoint(int x, int y)
    {
        if (_modalHitCount > 0)
        {
            return false;
        }

        if (x < TopBarRect.X || x >= TopBarRect.Right || y < TopBarRect.Y || y >= TopBarRect.Bottom)
        {
            return false;
        }

        return HitTest(x, y).Kind == HitRegionKind.None;
    }

    /// <summary>Scales a logical DIP measurement by <paramref name="scale"/>.</summary>
    /// <param name="dip">Logical pixels.</param>
    /// <param name="scale">DPI scale factor.</param>
    /// <returns>Rounded physical pixel value.</returns>
    public static int Scale(int dip, float scale)
        => Math.Max(1, (int)MathF.Round(dip * scale));

    /// <summary>Registers top bar action buttons, search input, and window caption controls.</summary>
    /// <param name="scale">DPI scale factor.</param>
    private void AddTopBarHitRegions(float scale)
    {
        int btnH = Scale(26, scale);
        int btnY = TopBarRect.Y + ((TopBarRect.Height - btnH) / 2);
        int gap = Scale(6, scale);
        int x = TopBarRect.X + Scale(120, scale);

        int addW = Scale(94, scale);
        _hitRegions.Add(new HitRegion(HitRegionKind.ToolbarAddUrls, new PixelRect(x, btnY, addW, btnH)));
        x += addW + gap;

        int pauseW = Scale(72, scale);
        _hitRegions.Add(new HitRegion(HitRegionKind.ToolbarTogglePause, new PixelRect(x, btnY, pauseW, btnH)));
        x += pauseW + gap;

        int pauseAllW = Scale(78, scale);
        _hitRegions.Add(new HitRegion(HitRegionKind.ToolbarPauseAll, new PixelRect(x, btnY, pauseAllW, btnH)));
        x += pauseAllW + gap;

        int resumeAllW = Scale(88, scale);
        _hitRegions.Add(new HitRegion(HitRegionKind.ToolbarResumeAll, new PixelRect(x, btnY, resumeAllW, btnH)));
        x += resumeAllW + gap;

        int removeW = Scale(70, scale);
        _hitRegions.Add(new HitRegion(HitRegionKind.ToolbarRemove, new PixelRect(x, btnY, removeW, btnH)));
        x += removeW + gap;

        int clearW = Scale(82, scale);
        _hitRegions.Add(new HitRegion(HitRegionKind.ToolbarClearCompleted, new PixelRect(x, btnY, clearW, btnH)));
        int leftEnd = x + clearW;

        // Right-aligned window controls: Close, Maximize, Minimize
        int winBtnW = Scale(34, scale);
        int winGap = Scale(4, scale);
        int right = TopBarRect.Right - Scale(8, scale);

        right -= winBtnW;
        _hitRegions.Add(new HitRegion(HitRegionKind.WindowClose, new PixelRect(right, btnY, winBtnW, btnH)));
        right -= winGap + winBtnW;
        _hitRegions.Add(new HitRegion(HitRegionKind.WindowMaximize, new PixelRect(right, btnY, winBtnW, btnH)));
        right -= winGap + winBtnW;
        _hitRegions.Add(new HitRegion(HitRegionKind.WindowMinimize, new PixelRect(right, btnY, winBtnW, btnH)));

        // Separator gap before About / Inspector / Theme / Search
        right -= Scale(16, scale);

        int aboutW = Scale(54, scale);
        right -= aboutW;
        _hitRegions.Add(new HitRegion(HitRegionKind.ToolbarAbout, new PixelRect(right, btnY, aboutW, btnH)));
        right -= gap;

        int inspW = Scale(74, scale);
        right -= inspW;
        _hitRegions.Add(new HitRegion(HitRegionKind.ToolbarInspectorToggle, new PixelRect(right, btnY, inspW, btnH)));
        right -= gap;

        int themeW = Scale(58, scale);
        right -= themeW;
        _hitRegions.Add(new HitRegion(HitRegionKind.ToolbarThemeToggle, new PixelRect(right, btnY, themeW, btnH)));
        right -= gap;

        // Leave generous draggable titlebar space between left buttons and right controls.
        int availableForSearch = right - leftEnd - Scale(48, scale);
        if (availableForSearch >= Scale(120, scale))
        {
            int searchW = Math.Clamp(availableForSearch, Scale(120, scale), Scale(210, scale));
            right -= searchW;
            _hitRegions.Add(new HitRegion(HitRegionKind.ToolbarSearchBox, new PixelRect(right, btnY, searchW, btnH)));
        }
    }

    /// <summary>Registers left sidebar filter item hit boxes.</summary>
    /// <param name="scale">DPI scale factor.</param>
    private void AddSidebarHitRegions(float scale)
    {
        if (SidebarRect.Width <= 0)
        {
            return;
        }

        int itemH = Scale(32, scale);
        int itemPad = Scale(8, scale);
        int y = SidebarRect.Y + Scale(36, scale);
        int w = SidebarRect.Width - (2 * itemPad);

        for (int i = 0; i < 5; i++)
        {
            _hitRegions.Add(new HitRegion(HitRegionKind.SidebarFilter, new PixelRect(SidebarRect.X + itemPad, y, w, itemH), i));
            y += itemH + Scale(3, scale);
        }
    }

    /// <summary>Registers visible download table row hit boxes.</summary>
    /// <param name="session">Current workbench state.</param>
    private void AddTableRowHitRegions(IWorkbenchSession session)
    {
        int startY = TableRect.Y + TableHeaderHeightPx;
        int maxRows = Math.Max(0, (TableRect.Bottom - startY) / Math.Max(1, RowHeightPx));
        int count = Math.Min(session.VisibleRows.Count, maxRows);

        for (int i = 0; i < count; i++)
        {
            int y = startY + (i * RowHeightPx);
            _hitRegions.Add(new HitRegion(HitRegionKind.DownloadRow, new PixelRect(TableRect.X, y, TableRect.Width, RowHeightPx), i));
        }
    }

    /// <summary>Registers interactive buttons inside the Add URLs modal dialog.</summary>
    /// <param name="scale">DPI scale factor.</param>
    private void AddModalHitRegions(float scale)
    {
        int pad = Scale(18, scale);
        int btnH = Scale(32, scale);
        int btnY = ModalRect.Bottom - pad - btnH;

        int submitW = Scale(116, scale);
        int cancelW = Scale(82, scale);
        int pasteW = Scale(98, scale);
        int gap = Scale(8, scale);

        PixelRect submitRect = new(ModalRect.Right - pad - submitW, btnY, submitW, btnH);
        PixelRect cancelRect = new(submitRect.X - gap - cancelW, btnY, cancelW, btnH);
        PixelRect pasteRect = new(ModalRect.X + pad, btnY, pasteW, btnH);
        PixelRect pausedRect = new(pasteRect.Right + Scale(12, scale), btnY, Scale(128, scale), btnH);

        _hitRegions.Add(new HitRegion(HitRegionKind.ModalSubmit, submitRect));
        _hitRegions.Add(new HitRegion(HitRegionKind.ModalCancel, cancelRect));
        _hitRegions.Add(new HitRegion(HitRegionKind.ModalPaste, pasteRect));
        _hitRegions.Add(new HitRegion(HitRegionKind.ModalStartPausedToggle, pausedRect));
    }

    /// <summary>Registers interactive buttons inside the About WirePull dialog.</summary>
    /// <param name="scale">DPI scale factor.</param>
    private void AddAboutHitRegions(float scale)
    {
        int pad = Scale(20, scale);
        int btnH = Scale(32, scale);
        int btnY = ModalRect.Bottom - pad - btnH;

        int copyW = Scale(102, scale);
        int closeW = Scale(84, scale);

        PixelRect copyRect = new(ModalRect.X + pad, btnY, copyW, btnH);
        PixelRect closeRect = new(ModalRect.Right - pad - closeW, btnY, closeW, btnH);

        _hitRegions.Add(new HitRegion(HitRegionKind.AboutCopyInfo, copyRect));
        _hitRegions.Add(new HitRegion(HitRegionKind.AboutClose, closeRect));
    }
}
