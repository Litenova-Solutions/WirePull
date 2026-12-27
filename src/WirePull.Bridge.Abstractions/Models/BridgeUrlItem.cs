namespace WirePull.Bridge.Abstractions.Models;

/// <summary>
///     Single URL download submission forwarded over IPC or Chromium Native Messaging.
/// </summary>
public sealed class BridgeUrlItem
{
    /// <summary>Target HTTP or HTTPS URL string.</summary>
    public required string Url { get; init; }

    /// <summary>Optional suggested filename from the browser or user.</summary>
    public string? FileName { get; init; }

    /// <summary>Optional HTTP <c>Referer</c> header from the originating tab.</summary>
    public string? Referer { get; init; }

    /// <summary>Optional HTTP <c>Cookie</c> header for authenticated browser sessions.</summary>
    public string? Cookies { get; init; }

    /// <summary>Optional HTTP <c>User-Agent</c> captured from the browser.</summary>
    public string? UserAgent { get; init; }

    /// <summary>Optional destination folder override.</summary>
    public string? DestinationDirectory { get; init; }

    /// <summary>When <see langword="true"/>, prompts the user in the Add URLs dialog instead of starting immediately.</summary>
    public bool PromptUser { get; init; }
}
