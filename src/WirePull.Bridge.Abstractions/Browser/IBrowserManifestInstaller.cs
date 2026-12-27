using WirePull.Bridge.Abstractions.Models;

namespace WirePull.Bridge.Abstractions.Browser;

/// <summary>
///     Writes user-level Chromium-family Native Messaging host manifests pointing to the WirePull executable.
/// </summary>
public interface IBrowserManifestInstaller
{
    /// <summary>Built-in published store extension origins (Chrome Web Store and Microsoft Edge Add-ons) authorized by default.</summary>
    IReadOnlyList<string> OfficialExtensionOrigins { get; }

    /// <summary>Installs Native Messaging host manifests for Chrome, Chromium, Brave, Vivaldi, and Edge under <paramref name="configRoot"/>.</summary>
    /// <param name="executablePath">Absolute path to the WirePull executable or wrapper script.</param>
    /// <param name="allowedExtensionOrigins">Additional Chromium extension IDs or origins (<c>chrome-extension://&lt;id&gt;/</c>) authorized alongside <see cref="OfficialExtensionOrigins"/>.</param>
    /// <param name="configRoot">Optional base config directory (defaults to <c>$XDG_CONFIG_HOME</c> or <c>~/.config</c>).</param>
    /// <returns>Summary of written manifest files.</returns>
    BrowserManifestInstallResult InstallChromiumFamily(
        string executablePath,
        IReadOnlyList<string> allowedExtensionOrigins,
        string? configRoot = null);
}
