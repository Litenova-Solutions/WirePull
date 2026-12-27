using System.Runtime.InteropServices;

namespace WirePull.Linux.Text;

/// <summary>
///     Resolves Fontconfig UI sans-serif and monospace font file paths on Linux.
/// </summary>
internal static class FontconfigResolver
{
    /// <summary>Initializes the native Fontconfig database.</summary>
    public static void Initialize()
        => _ = FontconfigBindings.Init();

    /// <summary>Resolves the first matching font file path among <paramref name="candidates"/>.</summary>
    /// <param name="candidates">Ordered Fontconfig pattern specs from most preferred to generic fallback.</param>
    /// <returns>Resolved absolute font file path, or <see langword="null"/> if none matched.</returns>
    public static string? ResolveFirst(params ReadOnlySpan<string> candidates)
    {
        for (int i = 0; i < candidates.Length; i++)
        {
            string? path = ResolveSingle(candidates[i]);
            if (!string.IsNullOrEmpty(path) && File.Exists(path))
            {
                return path;
            }
        }

        return null;
    }

    /// <summary>Resolves a single Fontconfig pattern query to a local font file path.</summary>
    /// <param name="patternSpec">Fontconfig pattern string.</param>
    /// <returns>Font file path, or <see langword="null"/>.</returns>
    private static string? ResolveSingle(string patternSpec)
    {
        nint pattern = FontconfigBindings.NameParse(patternSpec);
        if (pattern == 0)
        {
            return null;
        }

        try
        {
            _ = FontconfigBindings.ConfigSubstitute(0, pattern, FontconfigBindings.MatchPattern);
            FontconfigBindings.DefaultSubstitute(pattern);

            nint matched = FontconfigBindings.FontMatch(0, pattern, out int result);
            if (matched == 0 || result != 0)
            {
                if (matched != 0)
                {
                    FontconfigBindings.PatternDestroy(matched);
                }

                return null;
            }

            try
            {
                if (FontconfigBindings.PatternGetString(matched, "file", 0, out nint ptr) == 0 && ptr != 0)
                {
                    return Marshal.PtrToStringUTF8(ptr);
                }

                return null;
            }
            finally
            {
                FontconfigBindings.PatternDestroy(matched);
            }
        }
        finally
        {
            FontconfigBindings.PatternDestroy(pattern);
        }
    }
}
