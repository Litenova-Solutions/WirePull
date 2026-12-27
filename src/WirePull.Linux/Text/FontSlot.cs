namespace WirePull.Linux.Text;

/// <summary>
///     Logical font role used throughout the WirePull desktop UI.
/// </summary>
internal enum FontSlot : byte
{
    /// <summary>Regular UI proportional sans-serif (13pt logical).</summary>
    UiRegular = 0,

    /// <summary>Semi-bold/bold UI proportional sans-serif (13pt logical).</summary>
    UiBold = 1,

    /// <summary>Small secondary UI label font (11pt logical).</summary>
    UiSmall = 2,

    /// <summary>Tabular monospace font for sizes, speeds, ETAs, percentages, and URLs (12pt logical).</summary>
    MonoRegular = 3,

    /// <summary>Title / dialog heading font (15pt logical).</summary>
    UiTitle = 4,
}
