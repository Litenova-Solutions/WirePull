using WirePull.Transfers.Abstractions.Primitives;

namespace WirePull.Workbench.Abstractions.Models;

/// <summary>
///     Aggregate counters displayed in the sidebar filters and bottom status bar.
/// </summary>
/// <param name="AllCount">Total number of tracked downloads across all states.</param>
/// <param name="ActiveCount">Number of queued, probing, downloading, or pausing transfers.</param>
/// <param name="PausedCount">Number of paused transfers.</param>
/// <param name="CompletedCount">Number of completed transfers.</param>
/// <param name="FailedCount">Number of failed or canceled transfers.</param>
/// <param name="TotalActiveRate">Aggregate throughput across active transfers.</param>
/// <param name="ActiveConnectionCount">Total active HTTP worker lanes across active transfers.</param>
public readonly record struct FilterCountSummary(
    int AllCount,
    int ActiveCount,
    int PausedCount,
    int CompletedCount,
    int FailedCount,
    TransferRate TotalActiveRate,
    int ActiveConnectionCount);
