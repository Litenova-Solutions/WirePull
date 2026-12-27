using WirePull.Bridge.Abstractions.Models;

namespace WirePull.Bridge.Abstractions.Ipc;

/// <summary>
///     Client forwarding CLI or browser commands to an already-running WirePull instance over a Unix domain socket.
/// </summary>
public interface IInstanceBridgeClient
{
    /// <summary>Filesystem path of the target Unix domain socket.</summary>
    string SocketPath { get; }

    /// <summary>Attempts to send <paramref name="request"/> to a running WirePull instance.</summary>
    /// <param name="request">Command envelope to send.</param>
    /// <param name="timeout">Connection and response timeout.</param>
    /// <param name="cancellationToken">Cancellation token.</param>
    /// <returns>The instance's <see cref="BridgeResponse"/>, or <see langword="null"/> if no running instance answered.</returns>
    ValueTask<BridgeResponse?> TrySendAsync(BridgeRequest request, TimeSpan timeout, CancellationToken cancellationToken = default);
}
