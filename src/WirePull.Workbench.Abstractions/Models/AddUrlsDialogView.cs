namespace WirePull.Workbench.Abstractions.Models;

/// <summary>
///     Read-only projection of the Add URLs modal dialog state.
/// </summary>
public sealed class AddUrlsDialogView
{
    /// <summary>Raw multi-line URL text currently entered by the user.</summary>
    public required string InputText { get; init; }

    /// <summary>Target folder where submitted downloads will be saved.</summary>
    public required string DestinationDirectory { get; init; }

    /// <summary>Whether submitted downloads should be added in <c>Paused</c> state.</summary>
    public required bool StartPaused { get; init; }

    /// <summary>Count of valid unique HTTP/HTTPS URLs detected in <see cref="InputText"/>.</summary>
    public required int DetectedUrlCount { get; init; }

    /// <summary>Optional validation message shown when submission cannot proceed.</summary>
    public string? ErrorMessage { get; init; }
}
