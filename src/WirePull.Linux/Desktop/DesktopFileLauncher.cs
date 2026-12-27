using System.Diagnostics;

namespace WirePull.Linux.Desktop;

/// <summary>
///     Opens downloaded files or reveals them highlighted in the desktop file manager on Linux.
/// </summary>
internal static class DesktopFileLauncher
{
    /// <summary>Opens <paramref name="path"/> using the desktop's default application via <c>xdg-open</c>.</summary>
    /// <param name="path">Target file or folder path.</param>
    public static void OpenFile(string path)
    {
        if (string.IsNullOrWhiteSpace(path))
        {
            return;
        }

        TryStart("xdg-open", [path]);
    }

    /// <summary>
    ///     Reveals <paramref name="filePath"/> selected inside the desktop file manager using D-Bus <c>org.freedesktop.FileManager1.ShowItems</c>, falling back to opening its parent folder.
    /// </summary>
    /// <param name="filePath">Full path to the downloaded file.</param>
    public static void ShowInFolder(string filePath)
    {
        if (string.IsNullOrWhiteSpace(filePath))
        {
            return;
        }

        string fullPath = Path.GetFullPath(filePath);
        string fallbackDir = Directory.Exists(fullPath)
            ? fullPath
            : (Path.GetDirectoryName(fullPath) ?? fullPath);

        if (!File.Exists(fullPath))
        {
            OpenFile(fallbackDir);
            return;
        }

        string fileUri = new Uri(fullPath).AbsoluteUri;
        string escapedUri = fileUri.Replace("'", "\\'", StringComparison.Ordinal);

        _ = Task.Run(async () =>
        {
            try
            {
                ProcessStartInfo psi = new("gdbus")
                {
                    UseShellExecute = false,
                    RedirectStandardOutput = true,
                    RedirectStandardError = true,
                    CreateNoWindow = true,
                };
                psi.ArgumentList.Add("call");
                psi.ArgumentList.Add("--session");
                psi.ArgumentList.Add("--dest");
                psi.ArgumentList.Add("org.freedesktop.FileManager1");
                psi.ArgumentList.Add("--object-path");
                psi.ArgumentList.Add("/org/freedesktop/FileManager1");
                psi.ArgumentList.Add("--method");
                psi.ArgumentList.Add("org.freedesktop.FileManager1.ShowItems");
                psi.ArgumentList.Add($"['{escapedUri}']");
                psi.ArgumentList.Add(string.Empty);

                using Process? process = Process.Start(psi);
                if (process is null)
                {
                    OpenFile(fallbackDir);
                    return;
                }

                using CancellationTokenSource timeout = new(TimeSpan.FromSeconds(3));
                await process.WaitForExitAsync(timeout.Token).ConfigureAwait(false);
                if (process.ExitCode != 0)
                {
                    OpenFile(fallbackDir);
                }
            }
            catch (Exception ex) when (ex is IOException or System.ComponentModel.Win32Exception or InvalidOperationException or OperationCanceledException)
            {
                OpenFile(fallbackDir);
            }
        });
    }

    /// <summary>Starts an external Linux helper process detached without throwing on failure.</summary>
    /// <param name="fileName">Executable name.</param>
    /// <param name="arguments">Argument list.</param>
    private static void TryStart(string fileName, IReadOnlyList<string> arguments)
    {
        try
        {
            ProcessStartInfo psi = new(fileName)
            {
                UseShellExecute = false,
                CreateNoWindow = true,
            };
            for (int i = 0; i < arguments.Count; i++)
            {
                psi.ArgumentList.Add(arguments[i]);
            }

            _ = Process.Start(psi);
        }
        catch (Exception ex) when (ex is IOException or System.ComponentModel.Win32Exception or InvalidOperationException)
        {
        }
    }
}
