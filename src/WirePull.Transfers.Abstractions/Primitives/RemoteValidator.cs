using System.Globalization;

namespace WirePull.Transfers.Abstractions.Primitives;

/// <summary>
///     HTTP resource validators (<c>ETag</c> and <c>Last-Modified</c>) captured during the initial probe and verified via <c>If-Range</c> on resume.
/// </summary>
/// <param name="ETag">Strong or weak entity tag header value, or <see langword="null"/> when omitted by the server.</param>
/// <param name="LastModifiedUtc">UTC last-modified timestamp from the server, or <see langword="null"/> when omitted.</param>
public readonly record struct RemoteValidator(string? ETag, DateTimeOffset? LastModifiedUtc)
{
    /// <summary>
    ///     Empty validator with neither <c>ETag</c> nor <c>Last-Modified</c>.
    /// </summary>
    public static RemoteValidator None => default;

    /// <summary>
    ///     Indicates whether at least one validator value is available for <c>If-Range</c> verification.
    /// </summary>
    public bool HasValidator => !string.IsNullOrWhiteSpace(ETag) || LastModifiedUtc.HasValue;

    /// <summary>
    ///     Indicates whether <see cref="ETag"/> is a strong validator (does not begin with <c>W/</c>).
    /// </summary>
    public bool HasStrongETag => !string.IsNullOrWhiteSpace(ETag) && !ETag.StartsWith("W/", StringComparison.OrdinalIgnoreCase);

    /// <summary>
    ///     Formats the strongest HTTP <c>If-Range</c> header value available (strong <c>ETag</c> preferred, then RFC 1123 <c>Last-Modified</c>).
    /// </summary>
    /// <returns>The <c>If-Range</c> header value, or <see langword="null"/> when no strong validator is present.</returns>
    public string? ToIfRangeHeaderValue()
    {
        if (HasStrongETag)
        {
            return ETag;
        }

        if (LastModifiedUtc is { } lastModified)
        {
            return lastModified.ToUniversalTime().ToString("R", CultureInfo.InvariantCulture);
        }

        return null;
    }
}
