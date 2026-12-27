namespace WirePull.Catalog.Storage;

/// <summary>
///     Flat JSON serialization record for one persisted download entry.
/// </summary>
internal sealed class CatalogEntryDto
{
    /// <summary>32-character hexadecimal download identifier.</summary>
    public string Id { get; set; } = string.Empty;

    /// <summary>Original download URL string.</summary>
    public string Url { get; set; } = string.Empty;

    /// <summary>Effective URL string after redirects.</summary>
    public string? EffectiveUrl { get; set; }

    /// <summary>Display filename.</summary>
    public string FileName { get; set; } = string.Empty;

    /// <summary>Destination path on disk.</summary>
    public string DestinationPath { get; set; } = string.Empty;

    /// <summary>Numeric <c>TransferStatus</c> value.</summary>
    public int Status { get; set; }

    /// <summary>Total known byte size.</summary>
    public long? TotalBytes { get; set; }

    /// <summary>Last committed byte count.</summary>
    public long DownloadedBytes { get; set; }

    /// <summary>Whether byte-range resume is supported.</summary>
    public bool SupportsResume { get; set; }

    /// <summary>Creation timestamp in UTC.</summary>
    public DateTimeOffset CreatedAtUtc { get; set; }

    /// <summary>Completion timestamp in UTC.</summary>
    public DateTimeOffset? CompletedAtUtc { get; set; }

    /// <summary>Optional HTTP <c>Referer</c>.</summary>
    public string? Referer { get; set; }

    /// <summary>Optional HTTP <c>User-Agent</c>.</summary>
    public string? UserAgent { get; set; }

    /// <summary>Numeric <c>TransferFailureCode</c> value.</summary>
    public int FailureCode { get; set; }

    /// <summary>Human-readable failure detail.</summary>
    public string? FailureMessage { get; set; }
}
