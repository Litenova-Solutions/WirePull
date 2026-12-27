namespace WirePull.Catalog.Storage;

/// <summary>
///     Root JSON document stored in <c>catalog.json</c>.
/// </summary>
internal sealed class CatalogDocumentDto
{
    /// <summary>Schema version for forward-compatible migrations.</summary>
    public int Version { get; set; } = 1;

    /// <summary>Ordered download entries.</summary>
    public List<CatalogEntryDto> Entries { get; set; } = [];
}
