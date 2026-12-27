namespace WirePull.Transfers.Abstractions.Primitives;

/// <summary>
///     Opaque typed identifier uniquely referencing a download entry across the transfer engine, catalog, and UI.
/// </summary>
/// <param name="Value">Underlying GUID value; <see cref="Guid.Empty"/> denotes an invalid identifier.</param>
public readonly record struct DownloadId(Guid Value)
{
    /// <summary>
    ///     Invalid empty download identifier.
    /// </summary>
    public static DownloadId Empty => default;

    /// <summary>
    ///     Indicates whether this identifier contains a non-empty value.
    /// </summary>
    public bool IsValid => Value != Guid.Empty;

    /// <summary>
    ///     Allocates a fresh unique <see cref="DownloadId"/>.
    /// </summary>
    /// <returns>A newly generated download identifier.</returns>
    public static DownloadId New()
        => new(Guid.NewGuid());

    /// <summary>
    ///     Parses a GUID string into a non-empty <see cref="DownloadId"/>.
    /// </summary>
    /// <param name="text">Serialized GUID string.</param>
    /// <param name="id">Parsed identifier when valid; otherwise <see cref="Empty"/>.</param>
    /// <returns><see langword="true"/> when <paramref name="text"/> parsed to a non-empty GUID; otherwise <see langword="false"/>.</returns>
    public static bool TryParse(string? text, out DownloadId id)
    {
        if (Guid.TryParse(text, out Guid guid) && guid != Guid.Empty)
        {
            id = new DownloadId(guid);
            return true;
        }

        id = Empty;
        return false;
    }

    /// <summary>
    ///     Returns the lowercase hyphenated GUID string representation.
    /// </summary>
    /// <returns>Canonical string representation of <see cref="Value"/>.</returns>
    public override string ToString()
        => Value.ToString("D");
}
