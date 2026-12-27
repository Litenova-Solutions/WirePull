using System.Net;
using System.Net.Http.Headers;
using WirePull.Transfers.Abstractions.Primitives;

namespace WirePull.Transfers.Http;

/// <summary>
///     Extracts total length, range capability, resource validators, and safe local filenames from HTTP probe responses.
/// </summary>
internal static class HttpProbeParser
{
    /// <summary>Parses metadata from the initial probe <see cref="HttpResponseMessage"/>.</summary>
    /// <param name="response">Completed response headers from the initial GET request.</param>
    /// <param name="fallbackUrl">Original request URL when <see cref="HttpResponseMessage.RequestMessage"/> has no redirect URI.</param>
    /// <param name="explicitFileName">Optional caller-specified filename override.</param>
    /// <param name="effectiveUrl">Resolved URL after redirects.</param>
    /// <param name="totalBytes">Total byte length when known; otherwise <see langword="null"/>.</param>
    /// <param name="supportsResume">Whether the server confirmed <c>206 Partial Content</c> byte-range support.</param>
    /// <param name="validator">Extracted <c>ETag</c> and <c>Last-Modified</c> validators.</param>
    /// <param name="fileName">Resolved sanitized filename.</param>
    public static void ParseInitialResponse(
        HttpResponseMessage response,
        Uri fallbackUrl,
        string? explicitFileName,
        out Uri effectiveUrl,
        out long? totalBytes,
        out bool supportsResume,
        out RemoteValidator validator,
        out string fileName)
    {
        effectiveUrl = response.RequestMessage?.RequestUri ?? fallbackUrl;
        ContentRangeHeaderValue? contentRange = response.Content.Headers.ContentRange;
        if (response.StatusCode == HttpStatusCode.PartialContent && contentRange is { HasLength: true, Length: > 0 })
        {
            totalBytes = contentRange.Length.Value;
            supportsResume = true;
        }
        else
        {
            long? contentLength = response.Content.Headers.ContentLength;
            totalBytes = contentLength is > 0 ? contentLength.Value : null;
            supportsResume = response.StatusCode == HttpStatusCode.PartialContent
                || (totalBytes.HasValue && AcceptsByteRanges(response));
        }

        string? etag = response.Headers.ETag?.ToString();
        DateTimeOffset? lastModified = response.Content.Headers.LastModified;
        validator = new RemoteValidator(etag, lastModified);

        fileName = ResolveFileName(explicitFileName, response.Content.Headers.ContentDisposition, effectiveUrl);
    }

    /// <summary>Derives a safe initial filename from caller override or URL path before probing completes.</summary>
    /// <param name="explicitFileName">Optional explicit filename.</param>
    /// <param name="url">Source URL.</param>
    /// <returns>Sanitized non-empty filename.</returns>
    public static string ResolveInitialFileName(string? explicitFileName, Uri url)
        => ResolveFileName(explicitFileName, contentDisposition: null, url);

    /// <summary>Returns a unique destination file path inside <paramref name="directory"/> without overwriting unrelated existing files.</summary>
    /// <param name="directory">Target directory path.</param>
    /// <param name="fileName">Preferred sanitized filename.</param>
    /// <returns>Non-colliding absolute destination path.</returns>
    public static string ResolveUniquePath(string directory, string fileName)
    {
        string sanitized = SanitizeFileName(fileName);
        string candidate = Path.Combine(directory, sanitized);
        if (!File.Exists(candidate) && !File.Exists(candidate + ".wirepull.part"))
        {
            return candidate;
        }

        string stem = Path.GetFileNameWithoutExtension(sanitized);
        string ext = Path.GetExtension(sanitized);
        for (int suffix = 1; suffix < 10_000; suffix++)
        {
            string numbered = Path.Combine(directory, $"{stem} ({suffix}){ext}");
            if (!File.Exists(numbered) && !File.Exists(numbered + ".wirepull.part"))
            {
                return numbered;
            }
        }

        return Path.Combine(directory, $"{stem}-{Guid.NewGuid():N}{ext}");
    }

    /// <summary>Checks whether the response advertises <c>Accept-Ranges: bytes</c>.</summary>
    /// <param name="response">HTTP response headers.</param>
    /// <returns><see langword="true"/> when byte ranges are advertised.</returns>
    private static bool AcceptsByteRanges(HttpResponseMessage response)
    {
        foreach (string unit in response.Headers.AcceptRanges)
        {
            if (string.Equals(unit, "bytes", StringComparison.OrdinalIgnoreCase))
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>Resolves a filename using explicit override, <c>Content-Disposition</c>, URL path segment, or fallback.</summary>
    /// <param name="explicitFileName">Caller-supplied override.</param>
    /// <param name="contentDisposition">Optional HTTP <c>Content-Disposition</c> header.</param>
    /// <param name="url">Resolved URL.</param>
    /// <returns>Sanitized filename.</returns>
    private static string ResolveFileName(string? explicitFileName, ContentDispositionHeaderValue? contentDisposition, Uri url)
    {
        if (!string.IsNullOrWhiteSpace(explicitFileName))
        {
            return SanitizeFileName(explicitFileName);
        }

        string? headerName = contentDisposition?.FileNameStar ?? contentDisposition?.FileName;
        if (!string.IsNullOrWhiteSpace(headerName))
        {
            return SanitizeFileName(headerName.Trim('"'));
        }

        string urlSegment = Uri.UnescapeDataString(Path.GetFileName(url.AbsolutePath));
        if (!string.IsNullOrWhiteSpace(urlSegment) && urlSegment != "/")
        {
            return SanitizeFileName(urlSegment);
        }

        return "download.bin";
    }

    /// <summary>Strips directory traversal separators and invalid filename characters.</summary>
    /// <param name="rawName">Raw candidate filename.</param>
    /// <returns>Safe single-segment filename.</returns>
    private static string SanitizeFileName(string rawName)
    {
        string baseName = Path.GetFileName(rawName.Replace('\\', '/')).Trim();
        if (string.IsNullOrWhiteSpace(baseName) || baseName == "." || baseName == "..")
        {
            return "download.bin";
        }

        char[] invalid = Path.GetInvalidFileNameChars();
        char[] chars = baseName.ToCharArray();
        for (int i = 0; i < chars.Length; i++)
        {
            if (Array.IndexOf(invalid, chars[i]) >= 0 || chars[i] == '/' || chars[i] == '\\')
            {
                chars[i] = '_';
            }
        }

        string cleaned = new string(chars).Trim();
        return string.IsNullOrWhiteSpace(cleaned) ? "download.bin" : cleaned;
    }
}
