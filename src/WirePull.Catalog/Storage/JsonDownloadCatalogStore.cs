using System.Text.Json;
using WirePull.Catalog.Abstractions.Models;
using WirePull.Catalog.Abstractions.Storage;
using WirePull.Transfers.Abstractions.Models;
using WirePull.Transfers.Abstractions.Primitives;

namespace WirePull.Catalog.Storage;

/// <summary>
///     Thread-safe atomic JSON implementation of <see cref="IDownloadCatalogStore"/>.
/// </summary>
internal sealed class JsonDownloadCatalogStore : IDownloadCatalogStore
{
    /// <summary>Lock serializing file reads and atomic writes across threads.</summary>
    private readonly Lock _sync = new();

    /// <summary>Initializes the store with explicit <paramref name="paths"/>.</summary>
    /// <param name="paths">Resolved catalog and settings file paths.</param>
    public JsonDownloadCatalogStore(CatalogPaths paths)
    {
        Paths = paths;
    }

    /// <inheritdoc />
    public CatalogPaths Paths { get; }

    /// <inheritdoc />
    public IReadOnlyList<CatalogEntry> LoadEntries()
    {
        lock (_sync)
        {
            if (!File.Exists(Paths.CatalogFilePath))
            {
                return [];
            }

            try
            {
                byte[] bytes = File.ReadAllBytes(Paths.CatalogFilePath);
                CatalogDocumentDto? doc = JsonSerializer.Deserialize(bytes, CatalogJsonContext.Default.CatalogDocumentDto);
                if (doc?.Entries is null || doc.Entries.Count == 0)
                {
                    return [];
                }

                List<CatalogEntry> entries = new(doc.Entries.Count);
                for (int i = 0; i < doc.Entries.Count; i++)
                {
                    CatalogEntryDto dto = doc.Entries[i];
                    if (!DownloadId.TryParse(dto.Id, out DownloadId id)
                        || !Uri.TryCreate(dto.Url, UriKind.Absolute, out Uri? url))
                    {
                        continue;
                    }

                    Uri? effectiveUrl = !string.IsNullOrWhiteSpace(dto.EffectiveUrl)
                        && Uri.TryCreate(dto.EffectiveUrl, UriKind.Absolute, out Uri? parsedEffective)
                        ? parsedEffective
                        : null;

                    entries.Add(new CatalogEntry
                    {
                        Id = id,
                        Url = url,
                        EffectiveUrl = effectiveUrl,
                        FileName = string.IsNullOrWhiteSpace(dto.FileName) ? "download.bin" : dto.FileName,
                        DestinationPath = dto.DestinationPath,
                        Status = Enum.IsDefined((TransferStatus)dto.Status) ? (TransferStatus)dto.Status : TransferStatus.Paused,
                        TotalBytes = dto.TotalBytes,
                        DownloadedBytes = Math.Max(0L, dto.DownloadedBytes),
                        SupportsResume = dto.SupportsResume,
                        CreatedAtUtc = dto.CreatedAtUtc,
                        CompletedAtUtc = dto.CompletedAtUtc,
                        Referer = dto.Referer,
                        UserAgent = dto.UserAgent,
                        FailureCode = Enum.IsDefined((TransferFailureCode)dto.FailureCode) ? (TransferFailureCode)dto.FailureCode : TransferFailureCode.None,
                        FailureMessage = dto.FailureMessage,
                    });
                }

                return entries;
            }
            catch (Exception ex) when (ex is IOException or JsonException)
            {
                return [];
            }
        }
    }

    /// <inheritdoc />
    public void SaveEntries(IReadOnlyList<CatalogEntry> entries)
    {
        ArgumentNullException.ThrowIfNull(entries);
        CatalogDocumentDto doc = new()
        {
            Version = 1,
            Entries = new List<CatalogEntryDto>(entries.Count),
        };

        for (int i = 0; i < entries.Count; i++)
        {
            CatalogEntry entry = entries[i];
            doc.Entries.Add(new CatalogEntryDto
            {
                Id = entry.Id.ToString(),
                Url = entry.Url.AbsoluteUri,
                EffectiveUrl = entry.EffectiveUrl?.AbsoluteUri,
                FileName = entry.FileName,
                DestinationPath = entry.DestinationPath,
                Status = (int)entry.Status,
                TotalBytes = entry.TotalBytes,
                DownloadedBytes = entry.DownloadedBytes,
                SupportsResume = entry.SupportsResume,
                CreatedAtUtc = entry.CreatedAtUtc,
                CompletedAtUtc = entry.CompletedAtUtc,
                Referer = entry.Referer,
                UserAgent = entry.UserAgent,
                FailureCode = (int)entry.FailureCode,
                FailureMessage = entry.FailureMessage,
            });
        }

        byte[] payload = JsonSerializer.SerializeToUtf8Bytes(doc, CatalogJsonContext.Default.CatalogDocumentDto);
        lock (_sync)
        {
            WriteAtomic(Paths.CatalogFilePath, payload);
        }
    }

    /// <inheritdoc />
    public WirePullSettings LoadSettings()
    {
        lock (_sync)
        {
            WirePullSettings defaults = WirePullSettings.CreateDefault();
            if (!File.Exists(Paths.SettingsFilePath))
            {
                return defaults;
            }

            try
            {
                byte[] bytes = File.ReadAllBytes(Paths.SettingsFilePath);
                SettingsDocumentDto? dto = JsonSerializer.Deserialize(bytes, CatalogJsonContext.Default.SettingsDocumentDto);
                if (dto is null)
                {
                    return defaults;
                }

                return new WirePullSettings
                {
                    DefaultDownloadDirectory = string.IsNullOrWhiteSpace(dto.DefaultDownloadDirectory)
                        ? defaults.DefaultDownloadDirectory
                        : dto.DefaultDownloadDirectory,
                    DefaultMaxConnections = Math.Clamp(dto.DefaultMaxConnections, 1, 32),
                    MaxConcurrentDownloads = Math.Clamp(dto.MaxConcurrentDownloads, 1, 16),
                    PromptOnBrowserCapture = dto.PromptOnBrowserCapture,
                    ThemeName = dto.ThemeName.Contains("Light", StringComparison.OrdinalIgnoreCase)
                        ? "Light"
                        : "Dark",
                    KeepAliveWhileDownloading = dto.KeepAliveWhileDownloading,
                };
            }
            catch (Exception ex) when (ex is IOException or JsonException)
            {
                return defaults;
            }
        }
    }

    /// <inheritdoc />
    public void SaveSettings(WirePullSettings settings)
    {
        ArgumentNullException.ThrowIfNull(settings);
        SettingsDocumentDto dto = new()
        {
            Version = 1,
            DefaultDownloadDirectory = settings.DefaultDownloadDirectory,
            DefaultMaxConnections = Math.Clamp(settings.DefaultMaxConnections, 1, 32),
            MaxConcurrentDownloads = Math.Clamp(settings.MaxConcurrentDownloads, 1, 16),
            PromptOnBrowserCapture = settings.PromptOnBrowserCapture,
            ThemeName = settings.ThemeName.Contains("Light", StringComparison.OrdinalIgnoreCase) ? "Light" : "Dark",
            KeepAliveWhileDownloading = settings.KeepAliveWhileDownloading,
        };

        byte[] payload = JsonSerializer.SerializeToUtf8Bytes(dto, CatalogJsonContext.Default.SettingsDocumentDto);
        lock (_sync)
        {
            WriteAtomic(Paths.SettingsFilePath, payload);
        }
    }

    /// <summary>Writes <paramref name="payload"/> to a temporary file and atomically replaces <paramref name="targetPath"/>.</summary>
    /// <param name="targetPath">Final destination file path.</param>
    /// <param name="payload">Serialized UTF-8 JSON payload.</param>
    private static void WriteAtomic(string targetPath, byte[] payload)
    {
        string? dir = Path.GetDirectoryName(targetPath);
        if (!string.IsNullOrEmpty(dir))
        {
            Directory.CreateDirectory(dir);
        }

        string tempPath = targetPath + ".tmp";
        File.WriteAllBytes(tempPath, payload);
        File.Move(tempPath, targetPath, overwrite: true);
    }
}
