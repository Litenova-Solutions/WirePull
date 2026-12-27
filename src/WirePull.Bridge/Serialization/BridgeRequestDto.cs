namespace WirePull.Bridge.Serialization;

/// <summary>
///     Wire DTO for a bridge command envelope.
/// </summary>
internal sealed class BridgeRequestDto
{
    /// <summary>Command verb (<c>add</c>, <c>focus</c>, or <c>ping</c>).</summary>
    public string Command { get; set; } = "add";

    /// <summary>Optional single URL shorthand sent by lightweight browser extensions.</summary>
    public string? Url { get; set; }

    /// <summary>Optional single filename shorthand.</summary>
    public string? FileName { get; set; }

    /// <summary>Optional single referer shorthand.</summary>
    public string? Referer { get; set; }

    /// <summary>Optional single cookies shorthand.</summary>
    public string? Cookies { get; set; }

    /// <summary>Optional single user-agent shorthand.</summary>
    public string? UserAgent { get; set; }

    /// <summary>Whether to prompt before starting.</summary>
    public bool PromptUser { get; set; }

    /// <summary>Whether to activate the running WirePull window.</summary>
    public bool ActivateWindow { get; set; }

    /// <summary>Batch of URL items.</summary>
    public List<BridgeUrlItemDto>? Items { get; set; }
}
