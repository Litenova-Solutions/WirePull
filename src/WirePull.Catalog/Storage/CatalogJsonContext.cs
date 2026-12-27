using System.Text.Json.Serialization;

namespace WirePull.Catalog.Storage;

/// <summary>
///     Source-generated JSON serializer context for zero-reflection Native AOT catalog persistence.
/// </summary>
[JsonSourceGenerationOptions(WriteIndented = true, PropertyNamingPolicy = JsonKnownNamingPolicy.CamelCase)]
[JsonSerializable(typeof(CatalogDocumentDto))]
[JsonSerializable(typeof(SettingsDocumentDto))]
internal sealed partial class CatalogJsonContext : JsonSerializerContext
{
}
