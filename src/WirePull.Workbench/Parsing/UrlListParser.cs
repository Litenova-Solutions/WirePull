namespace WirePull.Workbench.Parsing;

/// <summary>
///     Extracts deduplicated valid <c>http://</c> and <c>https://</c> URLs from pasted text, multi-line lists, or <c>text/uri-list</c> drops.
/// </summary>
internal static class UrlListParser
{
    /// <summary>Extracts every unique absolute HTTP or HTTPS <see cref="Uri"/> found in <paramref name="rawText"/>.</summary>
    /// <param name="rawText">Arbitrary multi-line or whitespace-separated text.</param>
    /// <returns>Deduplicated ordered list of valid HTTP/HTTPS URIs.</returns>
    public static IReadOnlyList<Uri> ExtractHttpUrls(string? rawText)
    {
        if (string.IsNullOrWhiteSpace(rawText))
        {
            return [];
        }

        List<Uri> results = [];
        HashSet<string> seen = new(StringComparer.OrdinalIgnoreCase);

        string[] lines = rawText.Split(['\r', '\n'], StringSplitOptions.RemoveEmptyEntries);
        for (int i = 0; i < lines.Length; i++)
        {
            string line = lines[i].Trim();
            if (line.Length == 0 || line.StartsWith('#'))
            {
                continue;
            }

            string[] tokens = line.Split([' ', '\t', '"', '\'', '<', '>'], StringSplitOptions.RemoveEmptyEntries);
            for (int j = 0; j < tokens.Length; j++)
            {
                string candidate = tokens[j].TrimEnd('.', ',', ';', ')', ']', '!');
                if (!candidate.StartsWith("http://", StringComparison.OrdinalIgnoreCase)
                    && !candidate.StartsWith("https://", StringComparison.OrdinalIgnoreCase))
                {
                    continue;
                }

                if (Uri.TryCreate(candidate, UriKind.Absolute, out Uri? uri)
                    && (uri.Scheme == Uri.UriSchemeHttp || uri.Scheme == Uri.UriSchemeHttps)
                    && seen.Add(uri.AbsoluteUri))
                {
                    results.Add(uri);
                }
            }
        }

        return results;
    }
}
