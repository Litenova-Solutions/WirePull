using WirePull.Bridge.Abstractions;
using WirePull.Bridge.Abstractions.Browser;
using WirePull.Bridge.Abstractions.Ipc;
using WirePull.Bridge.Browser;
using WirePull.Bridge.Ipc;

namespace WirePull.Bridge;

/// <summary>
///     Entry point creating WirePull's Unix socket IPC server/client, Chromium Native Messaging host, and browser manifest installer.
/// </summary>
public sealed class BridgeFactory : IBridgeFactory
{
    /// <summary>Creates a default factory instance.</summary>
    /// <returns>New <see cref="BridgeFactory"/>.</returns>
    public static BridgeFactory CreateDefault()
        => new();

    /// <inheritdoc />
    public string ResolveDefaultSocketPath()
    {
        string? runtimeDir = Environment.GetEnvironmentVariable("XDG_RUNTIME_DIR");
        if (!string.IsNullOrWhiteSpace(runtimeDir) && Directory.Exists(runtimeDir))
        {
            return Path.Combine(runtimeDir, "wirepull.sock");
        }

        string user = Environment.UserName;
        string safeUser = string.IsNullOrWhiteSpace(user) ? "user" : user;
        return Path.Combine(Path.GetTempPath(), $"wirepull-{safeUser}.sock");
    }

    /// <inheritdoc />
    public IInstanceBridgeServer CreateServer(string? socketPath = null)
        => new UnixSocketBridgeServer(socketPath ?? ResolveDefaultSocketPath());

    /// <inheritdoc />
    public IInstanceBridgeClient CreateClient(string? socketPath = null)
        => new UnixSocketBridgeClient(socketPath ?? ResolveDefaultSocketPath());

    /// <inheritdoc />
    public INativeMessagingHost CreateNativeMessagingHost()
        => new ChromiumNativeMessagingHost();

    /// <inheritdoc />
    public IBrowserManifestInstaller CreateBrowserManifestInstaller()
        => new ChromiumManifestInstaller();
}
