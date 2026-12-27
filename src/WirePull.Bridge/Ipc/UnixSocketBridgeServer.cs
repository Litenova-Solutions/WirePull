using System.Net.Sockets;
using WirePull.Bridge.Abstractions.Ipc;
using WirePull.Bridge.Abstractions.Models;
using WirePull.Bridge.Serialization;

namespace WirePull.Bridge.Ipc;

/// <summary>
///     Unix domain socket listener accepting single-instance commands from CLI invocations and the Chromium Native Messaging bridge.
/// </summary>
internal sealed class UnixSocketBridgeServer : IInstanceBridgeServer
{
    /// <summary>Cancellation source stopping the accept loop on disposal.</summary>
    private readonly CancellationTokenSource _cts = new();

    /// <summary>Bound Unix domain listening socket.</summary>
    private Socket? _listener;

    /// <summary>Background accept loop task.</summary>
    private Task? _acceptTask;

    /// <summary>Indicates whether this server has been disposed.</summary>
    private bool _disposed;

    /// <summary>Initializes the server targeting <paramref name="socketPath"/>.</summary>
    /// <param name="socketPath">Filesystem path for the Unix domain socket.</param>
    public UnixSocketBridgeServer(string socketPath)
    {
        SocketPath = socketPath;
    }

    /// <inheritdoc />
    public string SocketPath { get; }

    /// <inheritdoc />
    public void Start(Func<BridgeRequest, CancellationToken, ValueTask<BridgeResponse>> handler)
    {
        ArgumentNullException.ThrowIfNull(handler);
        ObjectDisposedException.ThrowIf(_disposed, this);

        if (_listener is not null)
        {
            return;
        }

        string? directory = Path.GetDirectoryName(SocketPath);
        if (!string.IsNullOrEmpty(directory))
        {
            Directory.CreateDirectory(directory);
        }

        if (File.Exists(SocketPath))
        {
            File.Delete(SocketPath);
        }

        Socket listener = new(AddressFamily.Unix, SocketType.Stream, ProtocolType.Unspecified);
        listener.Bind(new UnixDomainSocketEndPoint(SocketPath));
        listener.Listen(16);

        if (OperatingSystem.IsLinux() || OperatingSystem.IsMacOS())
        {
            try
            {
                File.SetUnixFileMode(SocketPath, UnixFileMode.UserRead | UnixFileMode.UserWrite);
            }
            catch (IOException)
            {
            }
        }

        _listener = listener;
        _acceptTask = Task.Run(() => AcceptLoopAsync(listener, handler, _cts.Token), CancellationToken.None);
    }

    /// <inheritdoc />
    public async ValueTask DisposeAsync()
    {
        if (_disposed)
        {
            return;
        }

        _disposed = true;
        await _cts.CancelAsync().ConfigureAwait(false);
        _listener?.Dispose();
        _listener = null;

        if (_acceptTask is not null)
        {
            try
            {
                await _acceptTask.ConfigureAwait(false);
            }
            catch (OperationCanceledException)
            {
            }
            catch (SocketException)
            {
            }
        }

        _cts.Dispose();
        try
        {
            if (File.Exists(SocketPath))
            {
                File.Delete(SocketPath);
            }
        }
        catch (IOException)
        {
        }
    }

    /// <summary>Accepts incoming local client connections until canceled.</summary>
    /// <param name="listener">Listening socket.</param>
    /// <param name="handler">Command handler callback.</param>
    /// <param name="cancellationToken">Loop cancellation token.</param>
    /// <returns>A task completing when the loop exits.</returns>
    private static async Task AcceptLoopAsync(
        Socket listener,
        Func<BridgeRequest, CancellationToken, ValueTask<BridgeResponse>> handler,
        CancellationToken cancellationToken)
    {
        while (!cancellationToken.IsCancellationRequested)
        {
            Socket client;
            try
            {
                client = await listener.AcceptAsync(cancellationToken).ConfigureAwait(false);
            }
            catch (OperationCanceledException)
            {
                break;
            }
            catch (SocketException)
            {
                break;
            }
            catch (ObjectDisposedException)
            {
                break;
            }

            _ = Task.Run(() => HandleClientAsync(client, handler, cancellationToken), CancellationToken.None);
        }
    }

    /// <summary>Processes a single framed request/response exchange on an accepted client socket.</summary>
    /// <param name="client">Accepted client socket.</param>
    /// <param name="handler">Command handler callback.</param>
    /// <param name="cancellationToken">Server cancellation token.</param>
    /// <returns>A task completing once the client connection closes.</returns>
    private static async Task HandleClientAsync(
        Socket client,
        Func<BridgeRequest, CancellationToken, ValueTask<BridgeResponse>> handler,
        CancellationToken cancellationToken)
    {
        using (client)
        using (NetworkStream stream = new(client, ownsSocket: false))
        {
            try
            {
                BridgeRequest? request = await BridgeFrameCodec.ReadRequestAsync(stream, cancellationToken).ConfigureAwait(false);
                if (request is null)
                {
                    return;
                }

                BridgeResponse response = await handler(request, cancellationToken).ConfigureAwait(false);
                await BridgeFrameCodec.WriteResponseAsync(stream, response, cancellationToken).ConfigureAwait(false);
            }
            catch (OperationCanceledException)
            {
            }
            catch (IOException)
            {
            }
            catch (SocketException)
            {
            }
        }
    }
}
