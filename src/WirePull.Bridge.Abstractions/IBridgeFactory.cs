using WirePull.Bridge.Abstractions.Browser;
using WirePull.Bridge.Abstractions.Ipc;

namespace WirePull.Bridge.Abstractions;

/// <summary>
///     Factory creating WirePull's Unix socket IPC server/client, Chromium Native Messaging host, and manifest installer.
/// </summary>
public interface IBridgeFactory
{
    /// <summary>Resolves the default per-user Unix domain socket path (<c>$XDG_RUNTIME_DIR/wirepull.sock</c>).</summary>
    /// <returns>Absolute Unix socket path.</returns>
    string ResolveDefaultSocketPath();

    /// <summary>Creates an <see cref="IInstanceBridgeServer"/> bound to <paramref name="socketPath"/>.</summary>
    /// <param name="socketPath">Optional explicit socket path; defaults to <see cref="ResolveDefaultSocketPath"/>.</param>
    /// <returns>New IPC server instance.</returns>
    IInstanceBridgeServer CreateServer(string? socketPath = null);

    /// <summary>Creates an <see cref="IInstanceBridgeClient"/> targeting <paramref name="socketPath"/>.</summary>
    /// <param name="socketPath">Optional explicit socket path; defaults to <see cref="ResolveDefaultSocketPath"/>.</param>
    /// <returns>New IPC client instance.</returns>
    IInstanceBridgeClient CreateClient(string? socketPath = null);

    /// <summary>Creates a Chromium Native Messaging stdio host.</summary>
    /// <returns>New <see cref="INativeMessagingHost"/>.</returns>
    INativeMessagingHost CreateNativeMessagingHost();

    /// <summary>Creates a Chromium-family Native Messaging manifest installer.</summary>
    /// <returns>New <see cref="IBrowserManifestInstaller"/>.</returns>
    IBrowserManifestInstaller CreateBrowserManifestInstaller();
}
