using WirePull.Transfers.Abstractions.Models;

namespace WirePull.Transfers.Segments;

/// <summary>
///     Thread-safe mutable state for one byte-range segment supporting lock-free progress updates and atomic upper-bound shrinking during work stealing.
/// </summary>
internal sealed class SegmentSlot
{
    /// <summary>Zero-based index in the owning <see cref="SegmentPlanner"/>.</summary>
    private readonly int _index;

    /// <summary>Inclusive starting byte offset of this segment.</summary>
    private readonly long _startOffset;

    /// <summary>Highest byte offset flushed and durable on disk.</summary>
    private long _committedOffset;

    /// <summary>Highest byte offset already read into the worker's coalesce buffer (never stolen below this point).</summary>
    private long _streamOffset;

    /// <summary>Exclusive ending byte offset; may be shrunk atomically when an idle worker steals the upper half.</summary>
    private long _endOffset;

    /// <summary>Indicates whether a worker is currently assigned to this slot (<c>1</c> = active, <c>0</c> = idle).</summary>
    private int _activeFlag;

    /// <summary>Initializes a new segment slot covering <c>[startOffset, endOffset)</c> starting at <paramref name="currentOffset"/>.</summary>
    /// <param name="index">Zero-based slot index.</param>
    /// <param name="startOffset">Inclusive start offset.</param>
    /// <param name="currentOffset">Current committed offset.</param>
    /// <param name="endOffset">Exclusive end offset.</param>
    public SegmentSlot(int index, long startOffset, long currentOffset, long endOffset)
    {
        _index = index;
        _startOffset = startOffset;
        _committedOffset = currentOffset;
        _streamOffset = currentOffset;
        _endOffset = endOffset;
    }

    /// <summary>Zero-based segment ordinal.</summary>
    public int Index => _index;

    /// <summary>Inclusive starting byte offset.</summary>
    public long StartOffset => _startOffset;

    /// <summary>Indicates whether a worker currently owns this segment.</summary>
    public bool IsActive => Volatile.Read(ref _activeFlag) != 0;

    /// <summary>Reads the highest offset durably flushed to disk.</summary>
    /// <returns>Committed byte offset.</returns>
    public long ReadCommittedOffset()
        => Volatile.Read(ref _committedOffset);

    /// <summary>Reads the highest offset read from the socket into memory.</summary>
    /// <returns>Streamed byte offset.</returns>
    public long ReadStreamOffset()
        => Volatile.Read(ref _streamOffset);

    /// <summary>Reads the current exclusive upper bound of this segment.</summary>
    /// <returns>Exclusive end byte offset.</returns>
    public long ReadEndOffset()
        => Volatile.Read(ref _endOffset);

    /// <summary>Advances the in-memory stream cursor as socket bytes arrive.</summary>
    /// <param name="nextStreamOffset">New streamed byte offset.</param>
    public void AdvanceStreamOffset(long nextStreamOffset)
        => Volatile.Write(ref _streamOffset, nextStreamOffset);

    /// <summary>Advances the durable committed cursor after <c>RandomAccess.WriteAsync</c> completes.</summary>
    /// <param name="nextCommittedOffset">New committed byte offset.</param>
    public void AdvanceCommittedOffset(long nextCommittedOffset)
    {
        Volatile.Write(ref _committedOffset, nextCommittedOffset);
        if (Volatile.Read(ref _streamOffset) < nextCommittedOffset)
        {
            Volatile.Write(ref _streamOffset, nextCommittedOffset);
        }
    }

    /// <summary>Resets <see cref="_streamOffset"/> back to <see cref="_committedOffset"/> when a worker retries after a transient error.</summary>
    public void ResetStreamToCommitted()
        => Volatile.Write(ref _streamOffset, Volatile.Read(ref _committedOffset));

    /// <summary>Atomically updates the exclusive end offset when work stealing splits this segment.</summary>
    /// <param name="newEndOffset">Smaller aligned exclusive end offset.</param>
    public void ShrinkEndOffset(long newEndOffset)
        => Volatile.Write(ref _endOffset, newEndOffset);

    /// <summary>Attempts to claim ownership of this slot for a worker.</summary>
    /// <returns><see langword="true"/> if ownership was acquired; otherwise <see langword="false"/>.</returns>
    public bool TryClaim()
        => Interlocked.CompareExchange(ref _activeFlag, 1, 0) == 0;

    /// <summary>Releases worker ownership of this slot.</summary>
    public void Release()
        => Volatile.Write(ref _activeFlag, 0);

    /// <summary>Creates an immutable <see cref="SegmentSnapshot"/> for UI inspection.</summary>
    /// <returns>Point-in-time segment snapshot.</returns>
    public SegmentSnapshot ToSnapshot()
        => new()
        {
            Index = _index,
            StartOffset = _startOffset,
            CurrentOffset = ReadCommittedOffset(),
            EndOffset = ReadEndOffset(),
            IsActive = IsActive,
        };
}
