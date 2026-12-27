using System.Text.Json.Serialization;

namespace WirePull.Bridge.Serialization;

/// <summary>
///     Wire DTO matching Chromium's Native Messaging host manifest schema.
/// </summary>
internal sealed class NativeMessagingManifestDto
{
    /// <summary>Reverse-DNS host identifier called by <c>chrome.runtime.sendNativeMessage</c>.</summary>
    [JsonPropertyName("name")]
    public string Name { get; set; } = string.Empty;

    /// <summary>Human-readable description shown by Chromium tooling.</summary>
    [JsonPropertyName("description")]
    public string Description { get; set; } = string.Empty;

    /// <summary>Absolute path to the native host executable.</summary>
    [JsonPropertyName("path")]
    public string Path { get; set; } = string.Empty;

    /// <summary>Transport protocol type (<c>stdio</c>).</summary>
    [JsonPropertyName("type")]
    public string Type { get; set; } = "stdio";

    /// <summary>List of allowed Chromium extension origins (<c>chrome-extension://&lt;id&gt;/</c>).</summary>
    [JsonPropertyName("allowed_origins")]
    public List<string> AllowedOrigins { get; set; } = [];
}
