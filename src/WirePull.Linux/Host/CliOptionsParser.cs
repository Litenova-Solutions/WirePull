using System.Globalization;
using WirePull.Workbench.Abstractions.Models;

namespace WirePull.Linux.Host;

/// <summary>
///     Parses <c>wirepull</c> command-line arguments including Chromium Native Messaging auto-detection.
/// </summary>
internal static class CliOptionsParser
{
    /// <summary>Parses <paramref name="args"/> into a <see cref="CliOptions"/> descriptor.</summary>
    /// <param name="args">Process arguments.</param>
    /// <returns>Parsed options.</returns>
    public static CliOptions Parse(string[] args)
    {
        bool nativeMessaging = false;
        bool background = false;
        bool stayResident = false;
        bool enableAutostart = false;
        bool disableAutostart = false;
        bool installHost = false;
        bool demo = false;
        bool modal = false;
        bool about = false;
        bool transferDialog = false;
        bool completedState = false;
        bool showHelp = false;
        string? dumpFrame = null;
        UiThemeKind? theme = null;
        int width = 1220;
        int height = 760;
        float dumpScale = 1.0f;

        List<string> origins = [];
        List<string> urls = [];

        for (int i = 0; i < args.Length; i++)
        {
            string arg = args[i];

            if (arg.StartsWith("chrome-extension://", StringComparison.OrdinalIgnoreCase)
                || string.Equals(arg, "--native-messaging", StringComparison.OrdinalIgnoreCase))
            {
                nativeMessaging = true;
                continue;
            }

            if (string.Equals(arg, "--help", StringComparison.OrdinalIgnoreCase) || string.Equals(arg, "-h", StringComparison.OrdinalIgnoreCase))
            {
                showHelp = true;
                continue;
            }

            if (string.Equals(arg, "--background", StringComparison.OrdinalIgnoreCase))
            {
                background = true;
                continue;
            }

            if (string.Equals(arg, "--stay-resident", StringComparison.OrdinalIgnoreCase))
            {
                stayResident = true;
                continue;
            }

            if (string.Equals(arg, "--enable-autostart", StringComparison.OrdinalIgnoreCase))
            {
                enableAutostart = true;
                continue;
            }

            if (string.Equals(arg, "--disable-autostart", StringComparison.OrdinalIgnoreCase))
            {
                disableAutostart = true;
                continue;
            }

            if (string.Equals(arg, "--install-browser-host", StringComparison.OrdinalIgnoreCase))
            {
                installHost = true;
                while (i + 1 < args.Length && !args[i + 1].StartsWith('-'))
                {
                    origins.Add(args[++i]);
                }

                continue;
            }

            if (string.Equals(arg, "add", StringComparison.OrdinalIgnoreCase))
            {
                while (i + 1 < args.Length && !args[i + 1].StartsWith('-'))
                {
                    urls.Add(args[++i]);
                }

                continue;
            }

            if (string.Equals(arg, "--dump-frame", StringComparison.OrdinalIgnoreCase) && i + 1 < args.Length)
            {
                dumpFrame = args[++i];
                continue;
            }

            if (string.Equals(arg, "--theme", StringComparison.OrdinalIgnoreCase) && i + 1 < args.Length)
            {
                string val = args[++i];
                theme = val.Contains("light", StringComparison.OrdinalIgnoreCase) ? UiThemeKind.Light : UiThemeKind.Dark;
                continue;
            }

            if (string.Equals(arg, "--demo", StringComparison.OrdinalIgnoreCase))
            {
                demo = true;
                continue;
            }

            if (string.Equals(arg, "--modal", StringComparison.OrdinalIgnoreCase))
            {
                modal = true;
                continue;
            }

            if (string.Equals(arg, "--about", StringComparison.OrdinalIgnoreCase))
            {
                about = true;
                continue;
            }

            if (string.Equals(arg, "--transfer-dialog", StringComparison.OrdinalIgnoreCase))
            {
                transferDialog = true;
                continue;
            }

            if (string.Equals(arg, "--completed", StringComparison.OrdinalIgnoreCase))
            {
                completedState = true;
                continue;
            }

            if (string.Equals(arg, "--width", StringComparison.OrdinalIgnoreCase) && i + 1 < args.Length
                && int.TryParse(args[++i], NumberStyles.Integer, CultureInfo.InvariantCulture, out int w) && w >= 480)
            {
                width = w;
                continue;
            }

            if (string.Equals(arg, "--height", StringComparison.OrdinalIgnoreCase) && i + 1 < args.Length
                && int.TryParse(args[++i], NumberStyles.Integer, CultureInfo.InvariantCulture, out int h) && h >= 320)
            {
                height = h;
                continue;
            }

            if (string.Equals(arg, "--scale", StringComparison.OrdinalIgnoreCase) && i + 1 < args.Length
                && float.TryParse(args[++i], NumberStyles.Float, CultureInfo.InvariantCulture, out float s) && s >= 0.75f && s <= 4.0f)
            {
                dumpScale = s;
                continue;
            }

            if (arg.StartsWith("http://", StringComparison.OrdinalIgnoreCase)
                || arg.StartsWith("https://", StringComparison.OrdinalIgnoreCase))
            {
                urls.Add(arg);
            }
        }

        return new CliOptions
        {
            NativeMessagingMode = nativeMessaging,
            BackgroundMode = background,
            StayResident = stayResident,
            EnableAutostart = enableAutostart,
            DisableAutostart = disableAutostart,
            InstallBrowserHost = installHost,
            ExtensionOrigins = origins,
            UrlsToAdd = urls,
            DumpFramePath = dumpFrame,
            ThemeOverride = theme,
            DemoMode = demo,
            ShowAddModal = modal,
            ShowAboutDialog = about,
            DumpTransferDialog = transferDialog,
            DumpCompletedState = completedState,
            Width = width,
            Height = height,
            DumpScale = dumpScale,
            ShowHelp = showHelp,
        };
    }

    /// <summary>Writes concise usage instructions to standard output.</summary>
    public static void PrintUsage()
    {
        Console.WriteLine(
            """
            WirePull - Native AOT Parallel Download Manager for Linux

            Usage:
              wirepull                                       Launch or focus the WirePull desktop window
              wirepull add <url> [url...]                    Send one or more URLs to WirePull
              wirepull --background [--stay-resident]        Start headless IPC host (auto-exits when idle unless --stay-resident)
              wirepull --enable-autostart                    Enable opt-in XDG login autostart (resident background host)
              wirepull --disable-autostart                   Remove XDG login autostart entry
              wirepull --install-browser-host [extension-id] Register Chromium-family Native Messaging manifests
              wirepull --native-messaging                    Run as Chromium Native Messaging stdio host
              wirepull --dump-frame <file.ppm> [options]     Render headless frame (--theme dark|light --demo --modal --transfer-dialog --completed)
            """);
    }
}
