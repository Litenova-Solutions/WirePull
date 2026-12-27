using WirePull.Bridge.Abstractions.Models;

namespace WirePull.Bridge.Abstractions.Browser;

/// <summary>
///     Runs the Chromium Native Messaging stdio protocol (4-byte little-endian length prefix + UTF-8 JSON).
/// </summary>
public interface INativeMessagingHost
{
    /// <summary>Processes Native Messaging requests from <paramref name="input"/> and writes framed JSON acknowledgements to <paramref name="output"/>.</summary>
    /// <param name="input">Binary input stream (typically <c>Console.OpenStandardInput()</c>).</param>
    /// <param name="output">Binary output stream (typically <c>Console.OpenStandardOutput()</c>).</param>
    /// <param name="handler">Callback forwarding each decoded <see cref="BridgeRequest"/> to WirePull.</param>
    /// <param name="cancellationToken">Cancellation token.</param>
    /// <returns>A value task completing once the browser closes the native messaging pipe.</returns>
    ValueTask RunAsync(
        Stream input,
        Stream output,
        Func<BridgeRequest, CancellationToken, ValueTask<BridgeResponse>> handler,
        CancellationToken cancellationToken = default);
}
