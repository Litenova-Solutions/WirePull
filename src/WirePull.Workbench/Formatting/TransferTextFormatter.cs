using System.Globalization;
using WirePull.Transfers.Abstractions.Models;
using WirePull.Transfers.Abstractions.Primitives;

namespace WirePull.Workbench.Formatting;

/// <summary>
///     Formats byte sizes, transfer speeds, ETAs, and status labels using invariant culture for aligned tabular rendering.
/// </summary>
internal static class TransferTextFormatter
{
    /// <summary>Formats a byte count into a compact human-readable unit (<c>B</c>, <c>KB</c>, <c>MB</c>, <c>GB</c>, <c>TB</c>).</summary>
    /// <param name="bytes">Non-negative byte count.</param>
    /// <returns>Formatted size string.</returns>
    public static string FormatBytes(long bytes)
    {
        if (bytes < 0)
        {
            return "--";
        }

        const double kb = 1024.0;
        const double mb = kb * 1024.0;
        const double gb = mb * 1024.0;
        const double tb = gb * 1024.0;

        if (bytes >= tb)
        {
            return string.Create(CultureInfo.InvariantCulture, $"{bytes / tb:0.00} TB");
        }

        if (bytes >= gb)
        {
            return string.Create(CultureInfo.InvariantCulture, $"{bytes / gb:0.00} GB");
        }

        if (bytes >= mb)
        {
            return string.Create(CultureInfo.InvariantCulture, $"{bytes / mb:0.0} MB");
        }

        if (bytes >= kb)
        {
            return string.Create(CultureInfo.InvariantCulture, $"{bytes / kb:0.0} KB");
        }

        return string.Create(CultureInfo.InvariantCulture, $"{bytes} B");
    }

    /// <summary>Formats a <see cref="TransferRate"/> as a compact per-second string, or <c>--</c> when idle.</summary>
    /// <param name="rate">Transfer rate.</param>
    /// <returns>Formatted throughput string.</returns>
    public static string FormatRate(TransferRate rate)
    {
        double bps = rate.BytesPerSecond;
        if (bps <= 0.5)
        {
            return "--";
        }

        const double kb = 1024.0;
        const double mb = kb * 1024.0;
        const double gb = mb * 1024.0;

        if (bps >= gb)
        {
            return string.Create(CultureInfo.InvariantCulture, $"{bps / gb:0.00} GB/s");
        }

        if (bps >= mb)
        {
            return string.Create(CultureInfo.InvariantCulture, $"{bps / mb:0.0} MB/s");
        }

        if (bps >= kb)
        {
            return string.Create(CultureInfo.InvariantCulture, $"{bps / kb:0.0} KB/s");
        }

        return string.Create(CultureInfo.InvariantCulture, $"{bps:0} B/s");
    }

    /// <summary>Formats an estimated remaining duration as <c>mm:ss</c> or <c>hh:mm:ss</c>.</summary>
    /// <param name="eta">Remaining duration, or <see langword="null"/> when unknown.</param>
    /// <returns>Formatted ETA string.</returns>
    public static string FormatEta(TimeSpan? eta)
    {
        if (eta is not { } remaining || remaining < TimeSpan.Zero)
        {
            return "--";
        }

        if (remaining.TotalHours >= 100)
        {
            return ">99h";
        }

        int totalSeconds = (int)Math.Ceiling(remaining.TotalSeconds);
        int hours = totalSeconds / 3600;
        int minutes = (totalSeconds % 3600) / 60;
        int seconds = totalSeconds % 60;

        return hours > 0
            ? string.Create(CultureInfo.InvariantCulture, $"{hours:D2}:{minutes:D2}:{seconds:D2}")
            : string.Create(CultureInfo.InvariantCulture, $"{minutes:D2}:{seconds:D2}");
    }

    /// <summary>Formats a downloaded / total size pair for the Size column.</summary>
    /// <param name="downloaded">Downloaded bytes.</param>
    /// <param name="total">Known total bytes, or <see langword="null"/>.</param>
    /// <param name="status">Current transfer status.</param>
    /// <returns>Formatted size column text.</returns>
    public static string FormatSizeSummary(long downloaded, long? total, TransferStatus status)
    {
        if (status == TransferStatus.Completed)
        {
            return FormatBytes(total ?? downloaded);
        }

        if (total is > 0)
        {
            return $"{FormatBytes(downloaded)} / {FormatBytes(total.Value)}";
        }

        return downloaded > 0 ? FormatBytes(downloaded) : "--";
    }

    /// <summary>Returns a short status badge label for <paramref name="status"/>.</summary>
    /// <param name="status">Transfer lifecycle status.</param>
    /// <returns>Short badge text.</returns>
    public static string FormatStatusLabel(TransferStatus status)
        => status switch
        {
            TransferStatus.Queued => "Queued",
            TransferStatus.Probing => "Probing",
            TransferStatus.Downloading => "Active",
            TransferStatus.Pausing => "Pausing",
            TransferStatus.Paused => "Paused",
            TransferStatus.Completed => "Done",
            TransferStatus.Failed => "Failed",
            TransferStatus.Canceled => "Canceled",
            _ => "Unknown",
        };
}
