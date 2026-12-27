namespace WirePull.Bridge.Abstractions.Models;

/// <summary>
///     Command envelope sent from CLI invocations or the Chromium Native Messaging host to the running WirePull instance.
/// </summary>
public sealed class BridgeRequest
{
    /// <summary>Command verb (<c>add</c>, <c>focus</c>, or <c>ping</c>).</summary>
    public required string Command { get; init; }

    /// <summary>URL items to enqueue when <see cref="Command"/> is <c>add</c>.</summary>
    public IReadOnlyList<BridgeUrlItem> Items { get; init; } = [];

    /// <summary>Whether the running UI window should be raised to the foreground.</summary>
    public bool ActivateWindow { get; init; }
}
