namespace WirePull.Transfers.Abstractions.Models;

/// <summary>
///     Input parameters describing a new HTTP or HTTPS download to enqueue in an <see cref="Engine.IDownloadEngine"/>.
/// </summary>
public sealed class DownloadRequest
{
    /// <summary>
    ///     Absolute HTTP or HTTPS source URL to download.
    /// </summary>
    public required Uri Url { get; init; }

    /// <summary>
    ///     Target directory where the finished file (and temporary <c>.wirepull.part</c> / <c>.wirepull.state</c> files) will be stored.
    /// </summary>
    public required string DestinationDirectory { get; init; }

    /// <summary>
    ///     Optional explicit destination filename. When omitted, the engine resolves the name from <c>Content-Disposition</c> or the URL path.
    /// </summary>
    public string? FileName { get; init; }

    /// <summary>
    ///     Optional HTTP <c>Referer</c> header captured from a browser or caller.
    /// </summary>
    public string? Referer { get; init; }

    /// <summary>
    ///     Optional raw HTTP <c>Cookie</c> header value for authenticated browser downloads.
    /// </summary>
    public string? Cookies { get; init; }

    /// <summary>
    ///     Optional HTTP <c>User-Agent</c> header override.
    /// </summary>
    public string? UserAgent { get; init; }

    /// <summary>
    ///     Optional additional HTTP request headers applied to probe and segment requests.
    /// </summary>
    public IReadOnlyDictionary<string, string>? Headers { get; init; }

    /// <summary>
    ///     Optional per-download parallel connection cap overriding <see cref="Engine.DownloadEngineOptions.DefaultMaxConnections"/>.
    /// </summary>
    public int? MaxConnections { get; init; }

    /// <summary>
    ///     When <see langword="true"/>, enqueues the entry in the <see cref="TransferStatus.Paused"/> state without starting network I/O immediately.
    /// </summary>
    public bool StartPaused { get; init; }
}
