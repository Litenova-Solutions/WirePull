using System.Net;
using System.Net.Http.Headers;
using WirePull.Transfers.Abstractions.Models;
using WirePull.Transfers.Abstractions.Primitives;

namespace WirePull.Transfers.Http;

/// <summary>
///     Constructs probe and byte-range HTTP requests carrying optional browser cookies, referer, user-agent, and <c>If-Range</c> headers.
/// </summary>
internal static class HttpRequestBuilder
{
    /// <summary>Creates an initial ranged <c>GET</c> request (<c>Range: bytes=0-</c>) that probes metadata and begins streaming without a separate <c>HEAD</c> round-trip.</summary>
    /// <param name="url">Target HTTP or HTTPS URL.</param>
    /// <param name="request">Originating download request metadata.</param>
    /// <param name="defaultUserAgent">Fallback user-agent string.</param>
    /// <returns>Configured HTTP request message.</returns>
    public static HttpRequestMessage CreateInitialProbeGet(Uri url, DownloadRequest request, string defaultUserAgent)
    {
        HttpRequestMessage message = CreateBaseRequest(url, request, defaultUserAgent);
        message.Headers.Range = new RangeHeaderValue(0L, null);
        return message;
    }

    /// <summary>Creates a bounded byte-range <c>GET</c> request for <paramref name="range"/> with optional <c>If-Range</c> validation.</summary>
    /// <param name="url">Effective target URL.</param>
    /// <param name="request">Originating download request metadata.</param>
    /// <param name="range">Half-open byte range <c>[Start, End)</c> to fetch.</param>
    /// <param name="validator">Captured resource validator sent in <c>If-Range</c> when available.</param>
    /// <param name="defaultUserAgent">Fallback user-agent string.</param>
    /// <returns>Configured HTTP range request message.</returns>
    public static HttpRequestMessage CreateRangeGet(
        Uri url,
        DownloadRequest request,
        ByteRange range,
        RemoteValidator validator,
        string defaultUserAgent)
    {
        HttpRequestMessage message = CreateBaseRequest(url, request, defaultUserAgent);
        message.Headers.Range = new RangeHeaderValue(range.Start, range.InclusiveEnd);

        if (validator.ToIfRangeHeaderValue() is { } ifRange)
        {
            _ = message.Headers.TryAddWithoutValidation("If-Range", ifRange);
        }

        return message;
    }

    /// <summary>Creates a base <c>GET</c> request with common headers and disabled transport compression.</summary>
    /// <param name="url">Target URL.</param>
    /// <param name="request">Download request metadata.</param>
    /// <param name="defaultUserAgent">Fallback user-agent.</param>
    /// <returns>Configured HTTP request message.</returns>
    private static HttpRequestMessage CreateBaseRequest(Uri url, DownloadRequest request, string defaultUserAgent)
    {
        HttpRequestMessage message = new(HttpMethod.Get, url)
        {
            Version = HttpVersion.Version20,
            VersionPolicy = HttpVersionPolicy.RequestVersionOrLower,
        };

        string userAgent = string.IsNullOrWhiteSpace(request.UserAgent) ? defaultUserAgent : request.UserAgent;
        _ = message.Headers.TryAddWithoutValidation("User-Agent", userAgent);
        _ = message.Headers.TryAddWithoutValidation("Accept-Encoding", "identity");

        if (!string.IsNullOrWhiteSpace(request.Referer))
        {
            _ = message.Headers.TryAddWithoutValidation("Referer", request.Referer);
        }

        if (!string.IsNullOrWhiteSpace(request.Cookies))
        {
            _ = message.Headers.TryAddWithoutValidation("Cookie", request.Cookies);
        }

        if (request.Headers is not null)
        {
            foreach (KeyValuePair<string, string> pair in request.Headers)
            {
                if (!string.Equals(pair.Key, "Range", StringComparison.OrdinalIgnoreCase)
                    && !string.Equals(pair.Key, "If-Range", StringComparison.OrdinalIgnoreCase)
                    && !string.Equals(pair.Key, "Accept-Encoding", StringComparison.OrdinalIgnoreCase))
                {
                    _ = message.Headers.TryAddWithoutValidation(pair.Key, pair.Value);
                }
            }
        }

        return message;
    }
}
