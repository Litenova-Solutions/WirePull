using WirePull.Transfers.Abstractions.Models;
using WirePull.Transfers.Abstractions.Primitives;

namespace WirePull.Transfers.Segments;

/// <summary>
///     Coordinates segment ownership and dynamic work-stealing range bisection across parallel transfer workers.
/// </summary>
internal sealed class SegmentPlanner
{
    /// <summary>Synchronization lock protecting structural segment list mutations (never held across I/O).</summary>
    private readonly Lock _sync = new();

    /// <summary>All segments created for this download, sorted by creation order.</summary>
    private readonly List<SegmentSlot> _slots = [];

    /// <summary>Minimum unconsumed bytes required in a donor segment before bisecting it.</summary>
    private readonly long _minSplitBytes;

    /// <summary>Byte alignment boundary for range splits.</summary>
    private readonly long _alignmentBytes;

    /// <summary>Safety margin ahead of a worker's stream cursor so a split never overlaps buffered data.</summary>
    private readonly long _safetyMarginBytes;

    /// <summary>Initializes a segment planner with configured split and alignment thresholds.</summary>
    /// <param name="minSplitBytes">Minimum remaining bytes needed to steal a segment's upper half.</param>
    /// <param name="alignmentBytes">Split offset alignment in bytes.</param>
    /// <param name="safetyMarginBytes">Lookahead margin beyond a worker's buffered stream cursor.</param>
    public SegmentPlanner(long minSplitBytes, long alignmentBytes, long safetyMarginBytes)
    {
        _minSplitBytes = Math.Max(65_536L, minSplitBytes);
        _alignmentBytes = Math.Max(4_096L, alignmentBytes);
        _safetyMarginBytes = Math.Max(alignmentBytes, safetyMarginBytes);
    }

    /// <summary>Initializes a single full-file segment <c>[0, totalBytes)</c> and claims it for the initial probe worker.</summary>
    /// <param name="totalBytes">Total known file size in bytes.</param>
    /// <returns>The claimed root segment slot.</returns>
    public SegmentSlot InitializeFullFileAndClaim(long totalBytes)
    {
        lock (_sync)
        {
            _slots.Clear();
            SegmentSlot slot = new(0, 0L, 0L, totalBytes);
            _ = slot.TryClaim();
            _slots.Add(slot);
            return slot;
        }
    }

    /// <summary>Restores persisted segments from a <c>.wirepull.state</c> sidecar.</summary>
    /// <param name="persisted">Persisted <c>(Start, Current, End)</c> triples.</param>
    public void Restore(IReadOnlyList<(long Start, long Current, long End)> persisted)
    {
        lock (_sync)
        {
            _slots.Clear();
            for (int i = 0; i < persisted.Count; i++)
            {
                (long start, long current, long end) = persisted[i];
                _slots.Add(new SegmentSlot(i, start, current, end));
            }
        }
    }

    /// <summary>
    ///     Acquires the next incomplete unassigned segment, or dynamically bisects the largest remaining active segment when no unassigned work remains.
    /// </summary>
    /// <param name="allowWorkStealing"><see langword="true"/> to allow splitting an active segment's upper half.</param>
    /// <returns>A claimed <see cref="SegmentSlot"/> to work on, or <see langword="null"/> when no stealable work remains.</returns>
    public SegmentSlot? TryAcquireWork(bool allowWorkStealing)
    {
        lock (_sync)
        {
            for (int i = 0; i < _slots.Count; i++)
            {
                SegmentSlot candidate = _slots[i];
                if (!candidate.IsActive && candidate.ReadCommittedOffset() < candidate.ReadEndOffset() && candidate.TryClaim())
                {
                    candidate.ResetStreamToCommitted();
                    return candidate;
                }
            }

            if (!allowWorkStealing)
            {
                return null;
            }

            SegmentSlot? donor = null;
            long largestRemaining = 0L;
            long donorSafeCursor = 0L;

            for (int i = 0; i < _slots.Count; i++)
            {
                SegmentSlot slot = _slots[i];
                long end = slot.ReadEndOffset();
                long safeCursor = Math.Max(slot.ReadCommittedOffset(), slot.ReadStreamOffset()) + _safetyMarginBytes;
                long remaining = end - safeCursor;
                if (remaining > largestRemaining)
                {
                    largestRemaining = remaining;
                    donor = slot;
                    donorSafeCursor = safeCursor;
                }
            }

            if (donor is null)
            {
                return null;
            }

            ByteRange donorRange = new(donor.StartOffset, donor.ReadEndOffset());
            if (!donorRange.TrySplitUpperHalf(donorSafeCursor, _minSplitBytes, _alignmentBytes, out long newDonorEnd, out ByteRange stolen))
            {
                return null;
            }

            donor.ShrinkEndOffset(newDonorEnd);
            SegmentSlot stolenSlot = new(_slots.Count, stolen.Start, stolen.Start, stolen.End);
            _ = stolenSlot.TryClaim();
            _slots.Add(stolenSlot);
            return stolenSlot;
        }
    }

    /// <summary>Checks whether every tracked segment has committed all bytes up to its exclusive end.</summary>
    /// <returns><see langword="true"/> if at least one segment exists and all are complete; otherwise <see langword="false"/>.</returns>
    public bool IsAllComplete()
    {
        lock (_sync)
        {
            if (_slots.Count == 0)
            {
                return false;
            }

            for (int i = 0; i < _slots.Count; i++)
            {
                if (_slots[i].ReadCommittedOffset() < _slots[i].ReadEndOffset())
                {
                    return false;
                }
            }

            return true;
        }
    }

    /// <summary>Counts how many segment workers are currently active.</summary>
    /// <returns>Active worker count.</returns>
    public int CountActiveWorkers()
    {
        lock (_sync)
        {
            int active = 0;
            for (int i = 0; i < _slots.Count; i++)
            {
                if (_slots[i].IsActive)
                {
                    active++;
                }
            }

            return active;
        }
    }

    /// <summary>Computes the sum of committed bytes across all segments.</summary>
    /// <returns>Total verified bytes written to disk.</returns>
    public long GetCommittedBytes()
    {
        lock (_sync)
        {
            long sum = 0L;
            for (int i = 0; i < _slots.Count; i++)
            {
                SegmentSlot slot = _slots[i];
                long downloaded = slot.ReadCommittedOffset() - slot.StartOffset;
                if (downloaded > 0)
                {
                    sum += downloaded;
                }
            }

            return sum;
        }
    }

    /// <summary>Exports persisted <c>(Start, Current, End)</c> triples for writing <c>.wirepull.state</c>.</summary>
    /// <returns>Immutable list of segment triples ordered by start offset.</returns>
    public IReadOnlyList<(long Start, long Current, long End)> ExportPersistedSegments()
    {
        lock (_sync)
        {
            List<(long Start, long Current, long End)> list = new(_slots.Count);
            for (int i = 0; i < _slots.Count; i++)
            {
                SegmentSlot slot = _slots[i];
                long current = Math.Min(slot.ReadCommittedOffset(), slot.ReadEndOffset());
                list.Add((slot.StartOffset, current, slot.ReadEndOffset()));
            }

            list.Sort(static (a, b) => a.Start.CompareTo(b.Start));
            return list;
        }
    }

    /// <summary>Builds immutable UI segment snapshots ordered by byte offset.</summary>
    /// <returns>Read-only list of segment snapshots.</returns>
    public IReadOnlyList<SegmentSnapshot> BuildSnapshots()
    {
        lock (_sync)
        {
            if (_slots.Count == 0)
            {
                return [];
            }

            List<SegmentSnapshot> list = new(_slots.Count);
            for (int i = 0; i < _slots.Count; i++)
            {
                list.Add(_slots[i].ToSnapshot());
            }

            list.Sort(static (a, b) => a.StartOffset.CompareTo(b.StartOffset));
            return list;
        }
    }
}
