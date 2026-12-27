namespace WirePull.Workbench.Abstractions.Models;

/// <summary>
///     External URL submission entering the workbench from CLI arguments, drag-and-drop, or the Chromium browser bridge.
/// </summary>
public sealed class IncomingDownloadItem
{
    /// <summary>Target HTTP or HTTPS URL string.</summary>
    public required string Url { get; init; }

    /// <summary>Optional filename hint.</summary>
    public string? FileName { get; init; }

    /// <summary>Optional HTTP <c>Referer</c> header.</summary>
    public string? Referer { get; init; }

    /// <summary>Optional HTTP <c>Cookie</c> header.</summary>
    public string? Cookies { get; init; }

    /// <summary>Optional HTTP <c>User-Agent</c> header.</summary>
    public string? UserAgent { get; init; }

    /// <summary>Optional destination folder override.</summary>
    public string? DestinationDirectory { get; init; }

    /// <summary>When <see langword="true"/>, opens the Add URLs dialog prefilled instead of starting immediately.</summary>
    public bool PromptUser { get; init; }
}
