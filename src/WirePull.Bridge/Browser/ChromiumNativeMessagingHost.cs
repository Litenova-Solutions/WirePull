using WirePull.Bridge.Abstractions.Browser;
using WirePull.Bridge.Abstractions.Models;
using WirePull.Bridge.Serialization;

namespace WirePull.Bridge.Browser;

/// <summary>
///     Chromium Native Messaging stdio host reading 4-byte length-prefixed JSON messages and writing framed acknowledgements.
/// </summary>
internal sealed class ChromiumNativeMessagingHost : INativeMessagingHost
{
    /// <inheritdoc />
    public async ValueTask RunAsync(
        Stream input,
        Stream output,
        Func<BridgeRequest, CancellationToken, ValueTask<BridgeResponse>> handler,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(input);
        ArgumentNullException.ThrowIfNull(output);
        ArgumentNullException.ThrowIfNull(handler);

        while (!cancellationToken.IsCancellationRequested)
        {
            BridgeRequest? request = await BridgeFrameCodec.ReadRequestAsync(input, cancellationToken).ConfigureAwait(false);
            if (request is null)
            {
                break;
            }

            BridgeResponse response = await handler(request, cancellationToken).ConfigureAwait(false);
            await BridgeFrameCodec.WriteResponseAsync(output, response, cancellationToken).ConfigureAwait(false);
        }
    }
}
