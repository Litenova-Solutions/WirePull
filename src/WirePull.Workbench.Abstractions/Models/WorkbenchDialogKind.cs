namespace WirePull.Workbench.Abstractions.Models;

/// <summary>
///     Modal overlay currently open in the workbench, if any.
/// </summary>
public enum WorkbenchDialogKind : byte
{
    /// <summary>No modal dialog open.</summary>
    None = 0,

    /// <summary>Batch Add URLs modal allowing one or many links to be pasted and queued.</summary>
    AddUrls = 1,
}
