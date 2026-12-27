using System.Net;
using WirePull.Transfers.Abstractions.Engine;

namespace WirePull.Transfers.Http;

/// <summary>
///     Maintains a bounded ring of tuned <see cref="HttpClient"/> instances so parallel segment workers use dedicated TCP sockets with TLS session reuse.
/// </summary>
internal sealed class TransferHttpPool : IDisposable
{
    /// <summary>Ring of independent <see cref="HttpClient"/> instances preventing single-socket HTTP/2 head-of-line bottlenecks across workers.</summary>
    private readonly HttpClient[] _clients;

    /// <summary>Indicates whether the pool has been disposed.</summary>
    private bool _disposed;

    /// <summary>Initializes the HTTP client pool sized for <paramref name="options"/>.</summary>
    /// <param name="options">Engine connection and timeout options.</param>
    public TransferHttpPool(DownloadEngineOptions options)
    {
        int laneCount = Math.Clamp(options.DefaultMaxConnections, 1, 32);
        _clients = new HttpClient[laneCount];

        for (int i = 0; i < laneCount; i++)
        {
            SocketsHttpHandler handler = new()
            {
                AllowAutoRedirect = true,
                MaxAutomaticRedirections = 10,
                AutomaticDecompression = DecompressionMethods.None,
                ConnectTimeout = options.ConnectTimeout,
                PooledConnectionLifetime = TimeSpan.FromMinutes(5),
                PooledConnectionIdleTimeout = TimeSpan.FromMinutes(2),
                EnableMultipleHttp2Connections = true,
                MaxConnectionsPerServer = Math.Max(8, options.MaxConcurrentDownloads * 2),
                UseCookies = false,
            };

            HttpClient client = new(handler, disposeHandler: true)
            {
                Timeout = Timeout.InfiniteTimeSpan,
            };
            _clients[i] = client;
        }
    }

    /// <summary>Returns the <see cref="HttpClient"/> assigned to worker lane <paramref name="workerIndex"/>.</summary>
    /// <param name="workerIndex">Zero-based worker lane index.</param>
    /// <returns>Pooled HTTP client instance.</returns>
    public HttpClient GetClientForWorker(int workerIndex)
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
        int index = Math.Abs(workerIndex) % _clients.Length;
        return _clients[index];
    }

    /// <inheritdoc />
    public void Dispose()
    {
        if (_disposed)
        {
            return;
        }

        _disposed = true;
        foreach (HttpClient client in _clients)
        {
            client.Dispose();
        }
    }
}
