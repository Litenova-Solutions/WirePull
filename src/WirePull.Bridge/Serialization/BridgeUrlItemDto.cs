namespace WirePull.Bridge.Serialization;

/// <summary>
///     Wire DTO for one submitted URL item.
/// </summary>
internal sealed class BridgeUrlItemDto
{
    /// <summary>Target URL string.</summary>
    public string Url { get; set; } = string.Empty;

    /// <summary>Optional suggested filename.</summary>
    public string? FileName { get; set; }

    /// <summary>Optional HTTP <c>Referer</c>.</summary>
    public string? Referer { get; set; }

    /// <summary>Optional HTTP <c>Cookie</c> header.</summary>
    public string? Cookies { get; set; }

    /// <summary>Optional HTTP <c>User-Agent</c>.</summary>
    public string? UserAgent { get; set; }

    /// <summary>Optional destination directory override.</summary>
    public string? DestinationDirectory { get; set; }

    /// <summary>Whether to prompt in the UI before starting.</summary>
    public bool PromptUser { get; set; }
}
