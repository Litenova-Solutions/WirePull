using WirePull.Workbench.Abstractions.Models;

namespace WirePull.Linux.Host;

/// <summary>
///     Parsed command-line mode and options for the <c>wirepull</c> executable.
/// </summary>
internal sealed class CliOptions
{
    /// <summary>True when invoked as a Chromium Native Messaging stdio host.</summary>
    public bool NativeMessagingMode { get; init; }

    /// <summary>True when starting headlessly without opening the main workbench window immediately.</summary>
    public bool BackgroundMode { get; init; }

    /// <summary>True when the background host should stay resident even while idle with zero windows and zero active transfers.</summary>
    public bool StayResident { get; init; }

    /// <summary>True when installing the opt-in XDG autostart entry.</summary>
    public bool EnableAutostart { get; init; }

    /// <summary>True when removing the opt-in XDG autostart entry.</summary>
    public bool DisableAutostart { get; init; }

    /// <summary>True when installing Chromium-family Native Messaging host manifests.</summary>
    public bool InstallBrowserHost { get; init; }

    /// <summary>Extension IDs or origins passed to <c>--install-browser-host</c>.</summary>
    public IReadOnlyList<string> ExtensionOrigins { get; init; } = [];

    /// <summary>URLs passed via <c>wirepull add &lt;url&gt;...</c> or bare HTTP/HTTPS arguments.</summary>
    public IReadOnlyList<string> UrlsToAdd { get; init; } = [];

    /// <summary>Optional output PPM path for headless frame dump verification (<c>--dump-frame</c>).</summary>
    public string? DumpFramePath { get; init; }

    /// <summary>Optional theme override (<c>--theme dark|light</c>).</summary>
    public UiThemeKind? ThemeOverride { get; init; }

    /// <summary>Populates realistic multi-segment demo downloads when rendering <c>--dump-frame</c>.</summary>
    public bool DemoMode { get; init; }

    /// <summary>Opens the Add URLs modal when rendering <c>--dump-frame</c>.</summary>
    public bool ShowAddModal { get; init; }

    /// <summary>Opens the About WirePull dialog when rendering <c>--dump-frame</c>.</summary>
    public bool ShowAboutDialog { get; init; }

    /// <summary>Renders the compact focused transfer dialog instead of the full workbench when using <c>--dump-frame</c>.</summary>
    public bool DumpTransferDialog { get; init; }

    /// <summary>Selects a completed download when rendering <c>--dump-frame --transfer-dialog</c>.</summary>
    public bool DumpCompletedState { get; init; }

    /// <summary>Logical width for headless dump or initial window.</summary>
    public int Width { get; init; } = 1220;

    /// <summary>Logical height for headless dump or initial window.</summary>
    public int Height { get; init; } = 760;

    /// <summary>DPI scale factor for headless <c>--dump-frame</c>.</summary>
    public float DumpScale { get; init; } = 1.0f;

    /// <summary>True when <c>--help</c> or <c>-h</c> was requested.</summary>
    public bool ShowHelp { get; init; }
}
