using WirePull.Bridge;
using WirePull.Bridge.Abstractions.Browser;
using WirePull.Bridge.Abstractions.Models;
using WirePull.Linux.Desktop;
using WirePull.Linux.Host;

namespace WirePull.Linux;

/// <summary>
///     Native AOT entry point for the WirePull Linux desktop download manager, CLI client, and Chromium Native Messaging host.
/// </summary>
internal static class Program
{
    /// <summary>Application entry point.</summary>
    /// <param name="args">Command-line arguments.</param>
    /// <returns>Zero on success; non-zero on error.</returns>
    public static async Task<int> Main(string[] args)
    {
        CliOptions options = CliOptionsParser.Parse(args);

        if (options.ShowHelp)
        {
            CliOptionsParser.PrintUsage();
            return 0;
        }

        if (options.EnableAutostart)
        {
            string exePath = Environment.ProcessPath ?? Path.GetFullPath("wirepull");
            string path = AutostartInstaller.Enable(exePath);
            Console.WriteLine($"Enabled WirePull login autostart: {path}");
            return 0;
        }

        if (options.DisableAutostart)
        {
            bool removed = AutostartInstaller.Disable();
            Console.WriteLine(removed
                ? "Removed WirePull login autostart entry."
                : "WirePull login autostart entry was not installed.");
            return 0;
        }

        if (options.InstallBrowserHost)
        {
            string exePath = Environment.ProcessPath ?? Path.GetFullPath("wirepull");
            IBrowserManifestInstaller installer = BridgeFactory.CreateDefault().CreateBrowserManifestInstaller();
            if (options.ExtensionOrigins.Count == 0 && installer.OfficialExtensionOrigins.Count == 0)
            {
                Console.Error.WriteLine("Provide the Chromium extension ID from chrome://extensions (or the WirePull popup).");
                Console.Error.WriteLine("Example: wirepull --install-browser-host abcdefghijklmnopabcdefghijklmnop");
                return 2;
            }

            BrowserManifestInstallResult result = installer.InstallChromiumFamily(exePath, options.ExtensionOrigins);
            Console.WriteLine($"Installed Chromium Native Messaging host '{result.HostName}' pointing to {exePath}:");
            for (int i = 0; i < result.InstalledPaths.Count; i++)
            {
                Console.WriteLine($"  - {result.InstalledPaths[i]}");
            }

            return 0;
        }

        if (options.NativeMessagingMode)
        {
            return await NativeMessagingRunner.RunAsync(CancellationToken.None).ConfigureAwait(false);
        }

        if (!string.IsNullOrWhiteSpace(options.DumpFramePath))
        {
            return await WirePullApplication.RunDumpFrameAsync(options).ConfigureAwait(false);
        }

        return await WirePullApplication.RunInteractiveAsync(options).ConfigureAwait(false);
    }
}
