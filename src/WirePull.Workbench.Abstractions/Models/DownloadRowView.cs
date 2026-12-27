using WirePull.Transfers.Abstractions.Models;
using WirePull.Transfers.Abstractions.Primitives;

namespace WirePull.Workbench.Abstractions.Models;

/// <summary>
///     Pre-formatted, deterministic row projection rendered in the downloads table.
/// </summary>
public sealed class DownloadRowView
{
    /// <summary>Unique transfer identifier.</summary>
    public required DownloadId Id { get; init; }

    /// <summary>Display filename.</summary>
    public required string FileName { get; init; }

    /// <summary>Source host name (for example <c>releases.ubuntu.com</c>).</summary>
    public required string HostLabel { get; init; }

    /// <summary>Current transfer lifecycle status.</summary>
    public required TransferStatus Status { get; init; }

    /// <summary>Short status badge text (<c>Active</c>, <c>Paused</c>, <c>Done</c>, <c>Failed</c>, <c>Queued</c>).</summary>
    public required string StatusLabel { get; init; }

    /// <summary>Formatted size text (<c>1.84 / 4.20 GB</c> or <c>4.20 GB</c>).</summary>
    public required string SizeLabel { get; init; }

    /// <summary>Normalized completion fraction in <c>[0.0, 1.0]</c>.</summary>
    public required double ProgressFraction { get; init; }

    /// <summary>Formatted completion percentage (<c>43.8%</c> or <c>--</c>).</summary>
    public required string ProgressLabel { get; init; }

    /// <summary>Formatted live throughput (<c>142.8 MB/s</c> or <c>--</c>).</summary>
    public required string SpeedLabel { get; init; }

    /// <summary>Formatted estimated remaining time (<c>00:18</c> or <c>--</c>).</summary>
    public required string EtaLabel { get; init; }

    /// <summary>Active/max connections label (<c>8/8</c> or <c>--</c>).</summary>
    public required string ConnectionsLabel { get; init; }

    /// <summary>Whether this row is currently selected.</summary>
    public required bool IsSelected { get; init; }

    /// <summary>Underlying live snapshot for detailed inspector rendering.</summary>
    public required DownloadSnapshot Snapshot { get; init; }
}
