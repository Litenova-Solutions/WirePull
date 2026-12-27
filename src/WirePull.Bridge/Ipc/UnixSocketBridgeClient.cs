using System.Net.Sockets;
using WirePull.Bridge.Abstractions.Ipc;
using WirePull.Bridge.Abstractions.Models;
using WirePull.Bridge.Serialization;

namespace WirePull.Bridge.Ipc;

/// <summary>
///     Unix domain socket client sending commands to an already-running WirePull instance.
/// </summary>
internal sealed class UnixSocketBridgeClient : IInstanceBridgeClient
{
    /// <summary>Initializes the client targeting <paramref name="socketPath"/>.</summary>
    /// <param name="socketPath">Filesystem path of the running instance's Unix socket.</param>
    public UnixSocketBridgeClient(string socketPath)
    {
        SocketPath = socketPath;
    }

    /// <inheritdoc />
    public string SocketPath { get; }

    /// <inheritdoc />
    public async ValueTask<BridgeResponse?> TrySendAsync(BridgeRequest request, TimeSpan timeout, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);
        if (!File.Exists(SocketPath))
        {
            return null;
        }

        using CancellationTokenSource timeoutCts = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        timeoutCts.CancelAfter(timeout);

        try
        {
            using Socket socket = new(AddressFamily.Unix, SocketType.Stream, ProtocolType.Unspecified);
            await socket.ConnectAsync(new UnixDomainSocketEndPoint(SocketPath), timeoutCts.Token).ConfigureAwait(false);
            using NetworkStream stream = new(socket, ownsSocket: false);
            await BridgeFrameCodec.WriteRequestAsync(stream, request, timeoutCts.Token).ConfigureAwait(false);
            return await BridgeFrameCodec.ReadResponseAsync(stream, timeoutCts.Token).ConfigureAwait(false);
        }
        catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested)
        {
            return null;
        }
        catch (SocketException)
        {
            return null;
        }
        catch (IOException)
        {
            return null;
        }
    }
}
