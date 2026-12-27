namespace WirePull.Linux.Desktop;

/// <summary>
///     Manages the opt-in XDG autostart entry (<c>~/.config/autostart/solutions.litenova.wirepull.desktop</c>) for users who want WirePull resident at login.
/// </summary>
internal static class AutostartInstaller
{
    /// <summary>Desktop entry filename written under the XDG autostart folder.</summary>
    private const string DesktopFileName = "solutions.litenova.wirepull.desktop";

    /// <summary>Resolves the current user's XDG autostart entry path.</summary>
    /// <returns>Full path to the autostart <c>.desktop</c> file.</returns>
    public static string GetAutostartPath()
    {
        string? configHome = Environment.GetEnvironmentVariable("XDG_CONFIG_HOME");
        if (string.IsNullOrWhiteSpace(configHome))
        {
            string home = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
            configHome = Path.Combine(home, ".config");
        }

        return Path.Combine(configHome, "autostart", DesktopFileName);
    }

    /// <summary>Installs or updates the XDG autostart entry launching <paramref name="executablePath"/> in resident background mode.</summary>
    /// <param name="executablePath">Absolute path to the <c>wirepull</c> executable.</param>
    /// <returns>Path of the written autostart file.</returns>
    public static string Enable(string executablePath)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(executablePath);

        string path = GetAutostartPath();
        string? dir = Path.GetDirectoryName(path);
        if (!string.IsNullOrEmpty(dir))
        {
            Directory.CreateDirectory(dir);
        }

        string contents =
            $"""
            [Desktop Entry]
            Type=Application
            Name=WirePull
            Comment=Native AOT parallel download manager (background host)
            Exec={executablePath} --background --stay-resident
            Icon=solutions.litenova.wirepull
            Terminal=false
            Categories=Network;FileTransfer;
            X-GNOME-Autostart-enabled=true
            """;

        File.WriteAllText(path, contents + Environment.NewLine);
        return path;
    }

    /// <summary>Removes the XDG autostart entry if present.</summary>
    /// <returns><see langword="true"/> if an existing entry was removed; otherwise <see langword="false"/>.</returns>
    public static bool Disable()
    {
        string path = GetAutostartPath();
        if (!File.Exists(path))
        {
            return false;
        }

        File.Delete(path);
        return true;
    }
}
