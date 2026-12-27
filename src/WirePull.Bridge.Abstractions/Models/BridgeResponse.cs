namespace WirePull.Bridge.Abstractions.Models;

/// <summary>
///     Acknowledgement returned by the running WirePull instance over the local IPC socket or Native Messaging stdout.
/// </summary>
public sealed class BridgeResponse
{
    /// <summary>Whether the command succeeded.</summary>
    public required bool Accepted { get; init; }

    /// <summary>Human-readable status or error message.</summary>
    public required string Message { get; init; }

    /// <summary>Number of URLs accepted into WirePull.</summary>
    public int AddedCount { get; init; }
}
