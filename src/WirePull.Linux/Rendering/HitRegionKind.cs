namespace WirePull.Linux.Rendering;

/// <summary>
///     Identifies interactive UI controls for pointer hit-testing and hover feedback.
/// </summary>
internal enum HitRegionKind : byte
{
    /// <summary>No interactive control.</summary>
    None = 0,

    /// <summary>Top bar button opening the Add URLs modal.</summary>
    ToolbarAddUrls = 1,

    /// <summary>Top bar button toggling pause/resume for the selected download.</summary>
    ToolbarTogglePause = 2,

    /// <summary>Top bar button pausing all active downloads.</summary>
    ToolbarPauseAll = 3,

    /// <summary>Top bar button resuming all paused downloads.</summary>
    ToolbarResumeAll = 4,

    /// <summary>Top bar button removing the selected download.</summary>
    ToolbarRemove = 5,

    /// <summary>Top bar button clearing completed history items.</summary>
    ToolbarClearCompleted = 6,

    /// <summary>Top bar inline search input box.</summary>
    ToolbarSearchBox = 7,

    /// <summary>Top bar button toggling Dark / Light theme.</summary>
    ToolbarThemeToggle = 8,

    /// <summary>Top bar button toggling the bottom Inspector panel.</summary>
    ToolbarInspectorToggle = 9,

    /// <summary>Custom top bar minimize window button.</summary>
    WindowMinimize = 10,

    /// <summary>Custom top bar maximize / restore window button.</summary>
    WindowMaximize = 11,

    /// <summary>Custom top bar close window button.</summary>
    WindowClose = 12,

    /// <summary>Sidebar filter row (index maps to <c>DownloadFilter</c>).</summary>
    SidebarFilter = 13,

    /// <summary>Download table row (index maps to <c>VisibleRows</c>).</summary>
    DownloadRow = 14,

    /// <summary>Add URLs modal Start Paused toggle checkbox.</summary>
    ModalStartPausedToggle = 15,

    /// <summary>Add URLs modal Cancel button.</summary>
    ModalCancel = 16,

    /// <summary>Add URLs modal Submit/Download button.</summary>
    ModalSubmit = 17,

    /// <summary>Add URLs modal Paste from clipboard button.</summary>
    ModalPaste = 18,

    /// <summary>Top bar button opening the About WirePull dialog.</summary>
    ToolbarAbout = 19,

    /// <summary>About dialog Copy Info button.</summary>
    AboutCopyInfo = 20,

    /// <summary>About dialog Close button.</summary>
    AboutClose = 21,
}
