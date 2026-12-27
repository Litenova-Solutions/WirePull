namespace WirePull.Linux.Dialogs;

/// <summary>
///     Identifies interactive hit targets inside the compact focused transfer window.
/// </summary>
internal enum TransferDialogHitRegionKind
{
    /// <summary>Non-interactive background or draggable top bar space.</summary>
    None,

    /// <summary>Window minimize caption button.</summary>
    WindowMinimize,

    /// <summary>Window close caption button.</summary>
    WindowClose,

    /// <summary>Open the full WirePull workbench window focused on this download.</summary>
    OpenManager,

    /// <summary>Primary action: Pause/Resume/Retry while incomplete, or Open File once completed.</summary>
    PrimaryAction,

    /// <summary>Secondary action: Cancel while incomplete, or Show in Folder once completed.</summary>
    SecondaryAction,

    /// <summary>Dismiss/Close button shown in the completed state.</summary>
    DismissAction,
}
