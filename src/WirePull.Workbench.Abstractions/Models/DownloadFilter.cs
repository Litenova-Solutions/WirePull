namespace WirePull.Workbench.Abstractions.Models;

/// <summary>
///     Sidebar category filter applied to the downloads table.
/// </summary>
public enum DownloadFilter : byte
{
    /// <summary>Shows every download regardless of state.</summary>
    All = 0,

    /// <summary>Shows currently queued, probing, downloading, or pausing transfers.</summary>
    Active = 1,

    /// <summary>Shows paused transfers waiting to be resumed.</summary>
    Paused = 2,

    /// <summary>Shows successfully completed transfers.</summary>
    Completed = 3,

    /// <summary>Shows failed or canceled transfers.</summary>
    Failed = 4,
}
