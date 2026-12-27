using System.Text.Json;
using WirePull.Bridge.Abstractions.Browser;
using WirePull.Bridge.Abstractions.Models;
using WirePull.Bridge.Serialization;

namespace WirePull.Bridge.Browser;

/// <summary>
///     Installs user-level Chromium-family Native Messaging host manifests for Chrome, Chromium, Brave, Vivaldi, and Edge.
/// </summary>
internal sealed class ChromiumManifestInstaller : IBrowserManifestInstaller
{
    /// <summary>Registered Native Messaging host identifier shared with the Chromium extension.</summary>
    public const string NativeHostName = "solutions.litenova.wirepull";

    /// <summary>Published Chrome Web Store and Microsoft Edge Add-ons extension origins authorized by default.</summary>
    private static readonly string[] BuiltInOfficialOrigins =
    [
        "chrome-extension://gelojoplgdnholgoehmidliobjbpfakp/",
    ];

    /// <summary>Relative <c>NativeMessagingHosts</c> subdirectories under <c>$XDG_CONFIG_HOME</c> for Chromium-family browsers on Linux.</summary>
    private static readonly string[] BrowserConfigSubdirectories =
    [
        Path.Combine("google-chrome", "NativeMessagingHosts"),
        Path.Combine("chromium", "NativeMessagingHosts"),
        Path.Combine("BraveSoftware", "Brave-Browser", "NativeMessagingHosts"),
        Path.Combine("vivaldi", "NativeMessagingHosts"),
        Path.Combine("microsoft-edge", "NativeMessagingHosts"),
    ];

    /// <inheritdoc />
    public IReadOnlyList<string> OfficialExtensionOrigins => BuiltInOfficialOrigins;

    /// <inheritdoc />
    public BrowserManifestInstallResult InstallChromiumFamily(
        string executablePath,
        IReadOnlyList<string> allowedExtensionOrigins,
        string? configRoot = null)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(executablePath);
        ArgumentNullException.ThrowIfNull(allowedExtensionOrigins);

        string resolvedRoot = configRoot
            ?? Environment.GetEnvironmentVariable("XDG_CONFIG_HOME")
            ?? Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), ".config");

        List<string> origins = [];
        HashSet<string> seen = new(StringComparer.OrdinalIgnoreCase);

        AddNormalizedOrigins(BuiltInOfficialOrigins, origins, seen);
        AddNormalizedOrigins(allowedExtensionOrigins, origins, seen);

        NativeMessagingManifestDto manifest = new()
        {
            Name = NativeHostName,
            Description = "WirePull Native AOT Download Manager Bridge",
            Path = Path.GetFullPath(executablePath),
            Type = "stdio",
            AllowedOrigins = origins,
        };

        byte[] bytes = JsonSerializer.SerializeToUtf8Bytes(manifest, BridgeJsonContext.Default.NativeMessagingManifestDto);
        List<string> installed = new(BrowserConfigSubdirectories.Length);

        for (int i = 0; i < BrowserConfigSubdirectories.Length; i++)
        {
            string dir = Path.Combine(resolvedRoot, BrowserConfigSubdirectories[i]);
            Directory.CreateDirectory(dir);
            string filePath = Path.Combine(dir, NativeHostName + ".json");
            File.WriteAllBytes(filePath, bytes);
            installed.Add(filePath);
        }

        return new BrowserManifestInstallResult
        {
            HostName = NativeHostName,
            InstalledPaths = installed,
        };
    }

    /// <summary>Normalizes raw extension IDs or origins to <c>chrome-extension://&lt;id&gt;/</c> and appends unique entries.</summary>
    /// <param name="inputs">Raw IDs or origin strings.</param>
    /// <param name="target">Destination ordered origin list.</param>
    /// <param name="seen">Case-insensitive deduplication set.</param>
    private static void AddNormalizedOrigins(
        IReadOnlyList<string> inputs,
        List<string> target,
        HashSet<string> seen)
    {
        for (int i = 0; i < inputs.Count; i++)
        {
            string raw = inputs[i].Trim();
            if (string.IsNullOrEmpty(raw))
            {
                continue;
            }

            string normalized = !raw.StartsWith("chrome-extension://", StringComparison.OrdinalIgnoreCase)
                ? $"chrome-extension://{raw.Trim('/')}/"
                : raw.EndsWith('/')
                    ? raw
                    : raw + "/";

            if (seen.Add(normalized))
            {
                target.Add(normalized);
            }
        }
    }
}
