namespace WirePull.Transfers.Abstractions.Models;

/// <summary>
///     Immutable point-in-time progress view of a single byte-range segment inside a parallel transfer.
/// </summary>
public sealed class SegmentSnapshot
{
    /// <summary>
    ///     Zero-based segment ordinal in the segment list.
    /// </summary>
    public required int Index { get; init; }

    /// <summary>
    ///     Inclusive starting byte offset of this segment.
    /// </summary>
    public required long StartOffset { get; init; }

    /// <summary>
    ///     Current byte offset written and verified on disk.
    /// </summary>
    public required long CurrentOffset { get; init; }

    /// <summary>
    ///     Exclusive ending byte offset of this segment.
    /// </summary>
    public required long EndOffset { get; init; }

    /// <summary>
    ///     Indicates whether a network worker is currently streaming this segment.
    /// </summary>
    public required bool IsActive { get; init; }

    /// <summary>
    ///     Total byte length assigned to this segment.
    /// </summary>
    public long TotalBytes => EndOffset > StartOffset ? EndOffset - StartOffset : 0L;

    /// <summary>
    ///     Bytes completed within this segment.
    /// </summary>
    public long DownloadedBytes => CurrentOffset > StartOffset ? Math.Min(CurrentOffset - StartOffset, TotalBytes) : 0L;

    /// <summary>
    ///     Indicates whether every byte in this segment has been written.
    /// </summary>
    public bool IsComplete => EndOffset > StartOffset && CurrentOffset >= EndOffset;
}
