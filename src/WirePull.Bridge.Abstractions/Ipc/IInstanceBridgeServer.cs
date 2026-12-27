using WirePull.Bridge.Abstractions.Models;

namespace WirePull.Bridge.Abstractions.Ipc;

/// <summary>
///     Single-instance Unix domain socket server accepting commands from CLI invocations and the Chromium Native Messaging bridge.
/// </summary>
public interface IInstanceBridgeServer : IAsyncDisposable
{
    /// <summary>Filesystem path of the bound Unix domain socket.</summary>
    string SocketPath { get; }

    /// <summary>Starts listening for incoming client connections until disposed.</summary>
    /// <param name="handler">Async handler processing each received <see cref="BridgeRequest"/> and returning a <see cref="BridgeResponse"/>.</param>
    void Start(Func<BridgeRequest, CancellationToken, ValueTask<BridgeResponse>> handler);
}
