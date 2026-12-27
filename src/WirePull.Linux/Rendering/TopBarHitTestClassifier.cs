using DirectPixels.Abstractions.Pixels;
using DirectPixels.Abstractions.Windowing;

namespace WirePull.Linux.Rendering;

/// <summary>
///     Classifies borderless window resize grips and custom draggable top-bar space for native Wayland move and resize operations.
/// </summary>
internal sealed class TopBarHitTestClassifier : IWindowHitTestClassifier
{
    /// <summary>Border resize grip thickness in logical compositor points.</summary>
    private const int ResizeGripLogicalPx = 6;

    /// <summary>Live workbench layout providing control hit bounds.</summary>
    private readonly WorkbenchLayout _layout;

    /// <summary>Owning window providing current DPI scale and window state.</summary>
    private readonly IWindow _window;

    /// <summary>Initializes the borderless hit-test classifier.</summary>
    /// <param name="layout">Active workbench layout.</param>
    /// <param name="window">Owning window.</param>
    public TopBarHitTestClassifier(WorkbenchLayout layout, IWindow window)
    {
        _layout = layout;
        _window = window;
    }

    /// <inheritdoc />
    public WindowHitRegion Classify(PixelPoint logicalPoint, PixelSize logicalSize)
    {
        WindowMetrics metrics = _window.Metrics;
        bool canResize = metrics.State == WindowState.Normal;

        if (canResize)
        {
            bool left = logicalPoint.X < ResizeGripLogicalPx;
            bool right = logicalPoint.X >= logicalSize.Width - ResizeGripLogicalPx;
            bool top = logicalPoint.Y < ResizeGripLogicalPx;
            bool bottom = logicalPoint.Y >= logicalSize.Height - ResizeGripLogicalPx;

            if (top && left)
            {
                return WindowHitRegion.ResizeTopLeft;
            }

            if (top && right)
            {
                return WindowHitRegion.ResizeTopRight;
            }

            if (bottom && left)
            {
                return WindowHitRegion.ResizeBottomLeft;
            }

            if (bottom && right)
            {
                return WindowHitRegion.ResizeBottomRight;
            }

            if (top)
            {
                return WindowHitRegion.ResizeTop;
            }

            if (bottom)
            {
                return WindowHitRegion.ResizeBottom;
            }

            if (left)
            {
                return WindowHitRegion.ResizeLeft;
            }

            if (right)
            {
                return WindowHitRegion.ResizeRight;
            }
        }

        float scale = metrics.DpiScale > 0.1f ? metrics.DpiScale : 1.0f;
        int physX = (int)MathF.Round(logicalPoint.X * scale);
        int physY = (int)MathF.Round(logicalPoint.Y * scale);

        return _layout.IsDraggableTopBarPoint(physX, physY)
            ? WindowHitRegion.Draggable
            : WindowHitRegion.Normal;
    }
}
