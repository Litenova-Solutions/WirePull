using System.Diagnostics;
using System.Globalization;
using WirePull.Transfers.Abstractions.Models;

namespace WirePull.Linux.Desktop;

/// <summary>
///     Sends Freedesktop desktop notifications via <c>notify-send</c> with clickable Open File and Show in Folder actions when transfers finish in the background.
/// </summary>
internal static class DesktopNotifier
{
    /// <summary>Sends a completion notification with clickable <c>Open File</c> and <c>Show in Folder</c> actions.</summary>
    /// <param name="snapshot">Completed download snapshot.</param>
    public static void NotifyDownloadCompleted(DownloadSnapshot snapshot)
    {
        ArgumentNullException.ThrowIfNull(snapshot);

        string sizeText = FormatBytes(snapshot.TotalBytes ?? snapshot.DownloadedBytes);
        string body = string.IsNullOrWhiteSpace(sizeText)
            ? snapshot.FileName
            : $"{snapshot.FileName}\n{sizeText}";

        string destinationPath = snapshot.DestinationPath;

        _ = Task.Run(async () =>
        {
            try
            {
                ProcessStartInfo psi = new("notify-send")
                {
                    UseShellExecute = false,
                    RedirectStandardOutput = true,
                    RedirectStandardError = true,
                    CreateNoWindow = true,
                };
                psi.ArgumentList.Add("--app-name=WirePull");
                psi.ArgumentList.Add("--icon=solutions.litenova.wirepull");
                psi.ArgumentList.Add("--action=open=Open File");
                psi.ArgumentList.Add("--action=folder=Show in Folder");
                psi.ArgumentList.Add("Download complete");
                psi.ArgumentList.Add(body);

                using Process? process = Process.Start(psi);
                if (process is null)
                {
                    return;
                }

                string action = (await process.StandardOutput.ReadToEndAsync().ConfigureAwait(false)).Trim();
                await process.WaitForExitAsync().ConfigureAwait(false);

                if (string.Equals(action, "open", StringComparison.Ordinal))
                {
                    DesktopFileLauncher.OpenFile(destinationPath);
                }
                else if (string.Equals(action, "folder", StringComparison.Ordinal))
                {
                    DesktopFileLauncher.ShowInFolder(destinationPath);
                }
            }
            catch (Exception ex) when (ex is IOException or System.ComponentModel.Win32Exception or InvalidOperationException)
            {
            }
        });
    }

    /// <summary>Sends a failure notification when a background download fails.</summary>
    /// <param name="snapshot">Failed download snapshot.</param>
    public static void NotifyDownloadFailed(DownloadSnapshot snapshot)
    {
        ArgumentNullException.ThrowIfNull(snapshot);

        string reason = snapshot.Failure?.Message ?? "Transfer failed";
        string body = $"{snapshot.FileName}\n{reason}";

        _ = Task.Run(() =>
        {
            try
            {
                ProcessStartInfo psi = new("notify-send")
                {
                    UseShellExecute = false,
                    CreateNoWindow = true,
                };
                psi.ArgumentList.Add("--app-name=WirePull");
                psi.ArgumentList.Add("--icon=solutions.litenova.wirepull");
                psi.ArgumentList.Add("--urgency=normal");
                psi.ArgumentList.Add("Download failed");
                psi.ArgumentList.Add(body);

                _ = Process.Start(psi);
            }
            catch (Exception ex) when (ex is IOException or System.ComponentModel.Win32Exception or InvalidOperationException)
            {
            }
        });
    }

    /// <summary>Formats a byte count into a concise human-readable unit string.</summary>
    /// <param name="bytes">Byte count.</param>
    /// <returns>Formatted size string.</returns>
    private static string FormatBytes(long bytes)
    {
        if (bytes < 1024)
        {
            return string.Create(CultureInfo.InvariantCulture, $"{bytes} B");
        }

        double kb = bytes / 1024.0;
        if (kb < 1024.0)
        {
            return string.Create(CultureInfo.InvariantCulture, $"{kb:0.0} KB");
        }

        double mb = kb / 1024.0;
        if (mb < 1024.0)
        {
            return string.Create(CultureInfo.InvariantCulture, $"{mb:0.0} MB");
        }

        return string.Create(CultureInfo.InvariantCulture, $"{mb / 1024.0:0.00} GB");
    }
}
