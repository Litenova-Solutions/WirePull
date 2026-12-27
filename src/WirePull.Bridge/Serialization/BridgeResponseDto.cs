namespace WirePull.Bridge.Serialization;

/// <summary>
///     Wire DTO for a bridge acknowledgement response.
/// </summary>
internal sealed class BridgeResponseDto
{
    /// <summary>Whether the request was accepted.</summary>
    public bool Accepted { get; set; }

    /// <summary>Human-readable status message.</summary>
    public string Message { get; set; } = string.Empty;

    /// <summary>Count of URLs added.</summary>
    public int AddedCount { get; set; }
}
