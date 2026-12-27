namespace WirePull.Transfers.Abstractions.Primitives;

/// <summary>
///     Half-open byte interval <c>[Start, End)</c> representing an inclusive start offset and exclusive end offset within a file.
/// </summary>
/// <param name="Start">Inclusive zero-based starting byte offset.</param>
/// <param name="End">Exclusive ending byte offset.</param>
public readonly record struct ByteRange(long Start, long End)
{
    /// <summary>
    ///     Empty zero-length range at offset zero.
    /// </summary>
    public static ByteRange Empty => default;

    /// <summary>
    ///     Number of bytes covered by this range, clamped to zero when <see cref="End"/> is less than or equal to <see cref="Start"/>.
    /// </summary>
    public long Length => End > Start ? End - Start : 0L;

    /// <summary>
    ///     Indicates whether this range contains zero bytes.
    /// </summary>
    public bool IsEmpty => End <= Start;

    /// <summary>
    ///     Inclusive last byte offset used in HTTP <c>Range: bytes=Start-InclusiveEnd</c> headers.
    /// </summary>
    public long InclusiveEnd => End > Start ? End - 1L : Start;

    /// <summary>
    ///     Splits the remaining range <c>[currentOffset, End)</c> roughly in half at an aligned byte boundary.
    /// </summary>
    /// <param name="currentOffset">Current cursor inside this range where active transfer has reached.</param>
    /// <param name="minRemainingBytes">Minimum unconsumed byte count required before splitting.</param>
    /// <param name="alignmentBytes">Power-of-two or positive alignment boundary for the split point.</param>
    /// <param name="newDonorEnd">Updated exclusive end offset for the donor segment.</param>
    /// <param name="stolenRange">Upper half range handed to an idle worker.</param>
    /// <returns><see langword="true"/> if a valid aligned split was produced; otherwise <see langword="false"/>.</returns>
    public bool TrySplitUpperHalf(
        long currentOffset,
        long minRemainingBytes,
        long alignmentBytes,
        out long newDonorEnd,
        out ByteRange stolenRange)
    {
        long remaining = End - currentOffset;
        if (remaining < minRemainingBytes || alignmentBytes <= 0)
        {
            newDonorEnd = End;
            stolenRange = Empty;
            return false;
        }

        long rawMid = currentOffset + (remaining / 2L);
        long alignedMid = ((rawMid + alignmentBytes - 1L) / alignmentBytes) * alignmentBytes;
        if (alignedMid <= currentOffset || alignedMid >= End)
        {
            newDonorEnd = End;
            stolenRange = Empty;
            return false;
        }

        newDonorEnd = alignedMid;
        stolenRange = new ByteRange(alignedMid, End);
        return true;
    }
}
