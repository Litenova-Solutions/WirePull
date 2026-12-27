namespace WirePull.Bridge.Abstractions.Models;

/// <summary>
///     Result of installing Chromium-family Native Messaging host manifests for the current user.
/// </summary>
public sealed class BrowserManifestInstallResult
{
    /// <summary>Registered Native Messaging host identifier.</summary>
    public required string HostName { get; init; }

    /// <summary>Absolute paths of every manifest file written.</summary>
    public required IReadOnlyList<string> InstalledPaths { get; init; }
}
