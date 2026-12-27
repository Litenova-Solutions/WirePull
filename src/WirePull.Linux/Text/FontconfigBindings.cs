using System.Runtime.InteropServices;

namespace WirePull.Linux.Text;

/// <summary>
///     Source-generated P/Invoke bindings to system <c>libfontconfig.so.1</c>.
/// </summary>
internal static partial class FontconfigBindings
{
    /// <summary>Shared library soname.</summary>
    private const string LibraryName = "libfontconfig.so.1";

    /// <summary>Match kind for Fontconfig pattern substitution.</summary>
    public const int MatchPattern = 0;

    /// <summary>Initializes Fontconfig.</summary>
    /// <returns><see langword="true"/> on success.</returns>
    [LibraryImport(LibraryName, EntryPoint = "FcInit")]
    [return: MarshalAs(UnmanagedType.Bool)]
    public static partial bool Init();

    /// <summary>Parses a Fontconfig query string into a native pattern.</summary>
    /// <param name="name">Pattern string.</param>
    /// <returns>Native pattern handle.</returns>
    [LibraryImport(LibraryName, EntryPoint = "FcNameParse", StringMarshalling = StringMarshalling.Utf8)]
    public static partial nint NameParse(string name);

    /// <summary>Applies system substitution rules to <paramref name="pattern"/>.</summary>
    /// <param name="config">Config handle (0 for default).</param>
    /// <param name="pattern">Pattern handle.</param>
    /// <param name="kind">Substitution kind.</param>
    /// <returns><see langword="true"/> on success.</returns>
    [LibraryImport(LibraryName, EntryPoint = "FcConfigSubstitute")]
    [return: MarshalAs(UnmanagedType.Bool)]
    public static partial bool ConfigSubstitute(nint config, nint pattern, int kind);

    /// <summary>Populates default properties on <paramref name="pattern"/>.</summary>
    /// <param name="pattern">Pattern handle.</param>
    [LibraryImport(LibraryName, EntryPoint = "FcDefaultSubstitute")]
    public static partial void DefaultSubstitute(nint pattern);

    /// <summary>Finds the closest matching installed font for <paramref name="pattern"/>.</summary>
    /// <param name="config">Config handle (0 for default).</param>
    /// <param name="pattern">Query pattern.</param>
    /// <param name="result">Result status code.</param>
    /// <returns>Matched pattern handle.</returns>
    [LibraryImport(LibraryName, EntryPoint = "FcFontMatch")]
    public static partial nint FontMatch(nint config, nint pattern, out int result);

    /// <summary>Reads a string attribute from a matched Fontconfig pattern.</summary>
    /// <param name="pattern">Matched pattern handle.</param>
    /// <param name="obj">Attribute name (for example <c>file</c>).</param>
    /// <param name="index">Zero-based value index.</param>
    /// <param name="value">Returned UTF-8 string pointer.</param>
    /// <returns>Zero on success.</returns>
    [LibraryImport(LibraryName, EntryPoint = "FcPatternGetString", StringMarshalling = StringMarshalling.Utf8)]
    public static partial int PatternGetString(nint pattern, string obj, int index, out nint value);

    /// <summary>Destroys a native Fontconfig pattern handle.</summary>
    /// <param name="pattern">Pattern handle.</param>
    [LibraryImport(LibraryName, EntryPoint = "FcPatternDestroy")]
    public static partial void PatternDestroy(nint pattern);
}
