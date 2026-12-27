using System.Text.Json.Serialization;

namespace WirePull.Bridge.Serialization;

/// <summary>
///     Source-generated JSON serializer context for zero-reflection IPC and Chromium Native Messaging frames.
/// </summary>
[JsonSourceGenerationOptions(PropertyNamingPolicy = JsonKnownNamingPolicy.CamelCase, PropertyNameCaseInsensitive = true)]
[JsonSerializable(typeof(BridgeRequestDto))]
[JsonSerializable(typeof(BridgeResponseDto))]
[JsonSerializable(typeof(NativeMessagingManifestDto))]
internal sealed partial class BridgeJsonContext : JsonSerializerContext
{
}
