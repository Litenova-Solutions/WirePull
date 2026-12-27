namespace WirePull.Transfers.Abstractions.Primitives;

/// <summary>
///     Immutable throughput measurement expressed in bytes per second.
/// </summary>
/// <param name="BytesPerSecond">Instantaneous or smoothed transfer rate in bytes per second.</param>
public readonly record struct TransferRate(double BytesPerSecond)
{
    /// <summary>
    ///     Zero throughput value.
    /// </summary>
    public static TransferRate Zero => default;

    /// <summary>
    ///     Transfer rate expressed in mebibytes per second (MiB/s).
    /// </summary>
    public double MebibytesPerSecond => BytesPerSecond / (1024.0 * 1024.0);

    /// <summary>
    ///     Transfer rate expressed in decimal megabytes per second (MB/s).
    /// </summary>
    public double MegabytesPerSecond => BytesPerSecond / 1_000_000.0;
}
