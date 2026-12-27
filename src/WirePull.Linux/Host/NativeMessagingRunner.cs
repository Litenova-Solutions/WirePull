using System.Diagnostics;
using WirePull.Bridge;
using WirePull.Bridge.Abstractions.Browser;
using WirePull.Bridge.Abstractions.Ipc;
using WirePull.Bridge.Abstractions.Models;

namespace WirePull.Linux.Host;

/// <summary>
///     Bridges Chromium Native Messaging stdio frames to the running WirePull UI process over the local Unix socket, auto-launching WirePull on demand.
/// </summary>
internal static class NativeMessagingRunner
{
    /// <summary>Runs the Native Messaging stdio loop until the browser closes standard input.</summary>
    /// <param name="cancellationToken">Cancellation token.</param>
    /// <returns>Process exit code.</returns>
    public static async Task<int> RunAsync(CancellationToken cancellationToken)
    {
        BridgeFactory factory = BridgeFactory.CreateDefault();
        INativeMessagingHost host = factory.CreateNativeMessagingHost();
        IInstanceBridgeClient client = factory.CreateClient();

        using Stream stdin = Console.OpenStandardInput();
        using Stream stdout = Console.OpenStandardOutput();

        await host.RunAsync(
            stdin,
            stdout,
            (request, ct) => ForwardWithAutoLaunchAsync(client, request, ct),
            cancellationToken).ConfigureAwait(false);

        return 0;
    }

    /// <summary>Forwards <paramref name="request"/> to an existing WirePull instance, launching WirePull automatically if not running.</summary>
    /// <param name="client">Unix socket bridge client.</param>
    /// <param name="request">Decoded bridge request.</param>
    /// <param name="cancellationToken">Cancellation token.</param>
    /// <returns>Response returned by the running WirePull instance.</returns>
    public static async ValueTask<BridgeResponse> ForwardWithAutoLaunchAsync(
        IInstanceBridgeClient client,
        BridgeRequest request,
        CancellationToken cancellationToken)
    {
        BridgeResponse? immediate = await client.TrySendAsync(request, TimeSpan.FromMilliseconds(500), cancellationToken).ConfigureAwait(false);
        if (immediate is not null)
        {
            return immediate;
        }

        // For ping when WirePull is not yet running, report host-ready without popping up a window.
        if (string.Equals(request.Command, "ping", StringComparison.OrdinalIgnoreCase))
        {
            return new BridgeResponse
            {
                Accepted = true,
                Message = "WirePull native host ready",
                AddedCount = 0,
            };
        }

        TryLaunchBackgroundHost();

        for (int attempt = 0; attempt < 40; attempt++)
        {
            await Task.Delay(75, cancellationToken).ConfigureAwait(false);
            BridgeResponse? response = await client.TrySendAsync(request, TimeSpan.FromMilliseconds(500), cancellationToken).ConfigureAwait(false);
            if (response is not null)
            {
                return response;
            }
        }

        return new BridgeResponse
        {
            Accepted = false,
            Message = "Timed out waiting for WirePull instance to start.",
            AddedCount = 0,
        };
    }

    /// <summary>Spawns the current <c>wirepull</c> executable detached in headless background mode ready to route incoming captures.</summary>
    private static void TryLaunchBackgroundHost()
    {
        string? exePath = Environment.ProcessPath;
        if (string.IsNullOrWhiteSpace(exePath) || !File.Exists(exePath))
        {
            return;
        }

        try
        {
            ProcessStartInfo psi = new(exePath)
            {
                UseShellExecute = false,
                RedirectStandardInput = false,
                RedirectStandardOutput = false,
                RedirectStandardError = false,
                CreateNoWindow = true,
            };
            psi.ArgumentList.Add("--background");
            _ = Process.Start(psi);
        }
        catch (Exception ex) when (ex is IOException or System.ComponentModel.Win32Exception or InvalidOperationException)
        {
        }
    }
}
