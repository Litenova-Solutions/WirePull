using DirectPixels.Abstractions.Pixels;

namespace WirePull.Linux.Dialogs;

/// <summary>
///     Associates a bounding rectangle in physical pixels with a <see cref="TransferDialogHitRegionKind"/> inside the compact transfer window.
/// </summary>
/// <param name="Kind">Interactive target kind.</param>
/// <param name="Bounds">Bounding rectangle in physical pixels.</param>
internal readonly record struct TransferDialogHitRegion(TransferDialogHitRegionKind Kind, PixelRect Bounds);
