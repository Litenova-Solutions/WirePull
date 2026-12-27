using DirectPixels.Abstractions.Pixels;
using DirectPixels.Abstractions.Windowing;

namespace WirePull.Linux.Dialogs;

/// <summary>
///     Classifies draggable top-bar regions for the compact focused transfer window.
/// </summary>
internal sealed class TransferDialogHitTestClassifier : IWindowHitTestClassifier
{
    /// <summary>Active dialog layout providing top-bar drag bounds.</summary>
    private readonly TransferDialogLayout _layout;

    /// <summary>Owning compact window providing current DPI scale.</summary>
    private readonly IWindow _window;

    /// <summary>Initializes the hit-test classifier.</summary>
    /// <param name="layout">Compact transfer dialog layout.</param>
    /// <param name="window">Owning window.</param>
    public TransferDialogHitTestClassifier(TransferDialogLayout layout, IWindow window)
    {
        _layout = layout;
        _window = window;
    }

    /// <inheritdoc />
    public WindowHitRegion Classify(PixelPoint logicalPoint, PixelSize logicalSize)
    {
        WindowMetrics metrics = _window.Metrics;
        float scale = metrics.DpiScale > 0.1f ? metrics.DpiScale : 1.0f;
        int physX = (int)MathF.Round(logicalPoint.X * scale);
        int physY = (int)MathF.Round(logicalPoint.Y * scale);

        return _layout.IsDraggableTopBarPoint(physX, physY)
            ? WindowHitRegion.Draggable
            : WindowHitRegion.Normal;
    }
}
