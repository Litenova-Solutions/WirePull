using WirePull.Transfers.Abstractions.Primitives;

namespace WirePull.Transfers.Telemetry;

/// <summary>
///     Lock-free byte counter with exponentially weighted moving average (EWMA) throughput smoothing and a 60-sample sparkline ring.
/// </summary>
internal sealed class TransferRateTracker
{
    /// <summary>Maximum number of historical throughput samples retained for UI sparklines.</summary>
    private const int HistoryCapacity = 60;

    /// <summary>Smoothing weight for new instantaneous samples.</summary>
    private const double EwmaAlpha = 0.35;

    /// <summary>Clock abstraction supplying monotonic ticks.</summary>
    private readonly TimeProvider _timeProvider;

    /// <summary>Synchronization lock guarding periodic sample history updates (never taken on the transfer hot path).</summary>
    private readonly Lock _sampleLock = new();

    /// <summary>Circular ring of recent smoothed throughput samples in bytes per second.</summary>
    private readonly double[] _history = new double[HistoryCapacity];

    /// <summary>Total bytes recorded via lock-free atomic increments.</summary>
    private long _totalBytes;

    /// <summary>Total bytes observed at the previous sample tick.</summary>
    private long _lastSampledBytes;

    /// <summary>Monotonic timestamp of the previous sample tick.</summary>
    private long _lastSampleTimestamp;

    /// <summary>Current smoothed throughput in bytes per second.</summary>
    private double _ewmaBytesPerSecond;

    /// <summary>Write cursor into <see cref="_history"/>.</summary>
    private int _historyHead;

    /// <summary>Number of valid entries currently stored in <see cref="_history"/>.</summary>
    private int _historyCount;

    /// <summary>Initializes a rate tracker starting at <paramref name="initialBytes"/>.</summary>
    /// <param name="timeProvider">Clock used for elapsed time measurements.</param>
    /// <param name="initialBytes">Already-downloaded bytes restored from a previous session.</param>
    public TransferRateTracker(TimeProvider timeProvider, long initialBytes = 0L)
    {
        _timeProvider = timeProvider;
        _totalBytes = initialBytes;
        _lastSampledBytes = initialBytes;
        _lastSampleTimestamp = timeProvider.GetTimestamp();
    }

    /// <summary>Total bytes transferred so far, read atomically.</summary>
    public long TotalBytes => Volatile.Read(ref _totalBytes);

    /// <summary>Resets total bytes to <paramref name="value"/> (used on restore or restart).</summary>
    /// <param name="value">New baseline byte count.</param>
    public void Reset(long value)
    {
        Interlocked.Exchange(ref _totalBytes, value);
        lock (_sampleLock)
        {
            _lastSampledBytes = value;
            _lastSampleTimestamp = _timeProvider.GetTimestamp();
            _ewmaBytesPerSecond = 0.0;
        }
    }

    /// <summary>Records <paramref name="byteCount"/> written bytes using a single lock-free atomic add.</summary>
    /// <param name="byteCount">Number of bytes written to disk.</param>
    public void RecordBytes(long byteCount)
    {
        if (byteCount > 0)
        {
            Interlocked.Add(ref _totalBytes, byteCount);
        }
    }

    /// <summary>Samples recent throughput delta, updates the EWMA rate, and appends to the sparkline ring.</summary>
    /// <param name="isActive"><see langword="true"/> while transfer workers are running; <see langword="false"/> zeros the instantaneous rate.</param>
    /// <returns>Updated smoothed transfer rate.</returns>
    public TransferRate Sample(bool isActive)
    {
        lock (_sampleLock)
        {
            long now = _timeProvider.GetTimestamp();
            long currentBytes = Volatile.Read(ref _totalBytes);
            double elapsedSeconds = _timeProvider.GetElapsedTime(_lastSampleTimestamp, now).TotalSeconds;

            if (!isActive)
            {
                _ewmaBytesPerSecond = 0.0;
                _lastSampledBytes = currentBytes;
                _lastSampleTimestamp = now;
                return TransferRate.Zero;
            }

            if (elapsedSeconds >= 0.1)
            {
                long delta = Math.Max(0L, currentBytes - _lastSampledBytes);
                double instant = delta / elapsedSeconds;
                _ewmaBytesPerSecond = _ewmaBytesPerSecond <= 0.0
                    ? instant
                    : (EwmaAlpha * instant) + ((1.0 - EwmaAlpha) * _ewmaBytesPerSecond);

                _lastSampledBytes = currentBytes;
                _lastSampleTimestamp = now;

                _history[_historyHead] = _ewmaBytesPerSecond;
                _historyHead = (_historyHead + 1) % HistoryCapacity;
                if (_historyCount < HistoryCapacity)
                {
                    _historyCount++;
                }
            }

            return new TransferRate(_ewmaBytesPerSecond);
        }
    }

    /// <summary>Copies the ordered throughput history oldest-to-newest for UI sparkline rendering.</summary>
    /// <returns>Immutable array of recent bytes-per-second samples.</returns>
    public double[] GetHistorySnapshot()
    {
        lock (_sampleLock)
        {
            if (_historyCount == 0)
            {
                return [];
            }

            double[] result = new double[_historyCount];
            int start = (_historyHead - _historyCount + HistoryCapacity) % HistoryCapacity;
            for (int i = 0; i < _historyCount; i++)
            {
                result[i] = _history[(start + i) % HistoryCapacity];
            }

            return result;
        }
    }

    /// <summary>Computes the current smoothed rate and estimated remaining time for <paramref name="totalExpectedBytes"/>.</summary>
    /// <param name="totalExpectedBytes">Total known byte length, or <see langword="null"/> when indeterminate.</param>
    /// <param name="isActive">Whether the transfer is currently active.</param>
    /// <param name="rate">Current smoothed throughput.</param>
    /// <param name="eta">Estimated remaining duration, or <see langword="null"/> when unavailable.</param>
    public void ReadMetrics(long? totalExpectedBytes, bool isActive, out TransferRate rate, out TimeSpan? eta)
    {
        lock (_sampleLock)
        {
            double bps = isActive ? _ewmaBytesPerSecond : 0.0;
            rate = new TransferRate(bps);
            if (!isActive || totalExpectedBytes is not > 0 || bps < 1.0)
            {
                eta = null;
                return;
            }

            long remaining = Math.Max(0L, totalExpectedBytes.Value - Volatile.Read(ref _totalBytes));
            double seconds = remaining / bps;
            eta = seconds > 365 * 86400 ? null : TimeSpan.FromSeconds(seconds);
        }
    }
}
