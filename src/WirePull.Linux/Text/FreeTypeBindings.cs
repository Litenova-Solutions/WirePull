using System.Runtime.InteropServices;

namespace WirePull.Linux.Text;

/// <summary>
///     Source-generated P/Invoke bindings to system <c>libfreetype.so.6</c> using LP64 x86_64 FreeType 2 struct offsets.
/// </summary>
internal static unsafe partial class FreeTypeBindings
{
    /// <summary>Shared library soname.</summary>
    private const string LibraryName = "libfreetype.so.6";

    /// <summary>Flag instructing FreeType to immediately rasterize the loaded glyph into a bitmap.</summary>
    public const int LoadRender = 1 << 2;

    /// <summary>Light hinting flag producing crisp stem alignment on modern LCD displays.</summary>
    public const int LoadTargetLight = (1 & 15) << 16;

    /// <summary>Byte offset of <c>glyph</c> inside <c>FT_FaceRec</c> on LP64 x86_64.</summary>
    private const int FaceGlyphSlotOffset = 152;

    /// <summary>Byte offset of <c>size</c> inside <c>FT_FaceRec</c> on LP64 x86_64.</summary>
    private const int FaceSizeOffset = 160;

    /// <summary>Byte offset of <c>ascender</c> inside <c>FT_SizeRec</c>.</summary>
    private const int SizeMetricsAscenderOffset = 48;

    /// <summary>Byte offset of <c>descender</c> inside <c>FT_SizeRec</c>.</summary>
    private const int SizeMetricsDescenderOffset = 56;

    /// <summary>Byte offset of <c>height</c> inside <c>FT_SizeRec</c>.</summary>
    private const int SizeMetricsHeightOffset = 64;

    /// <summary>Byte offset of <c>advance.x</c> inside <c>FT_GlyphSlotRec</c>.</summary>
    private const int SlotAdvanceXOffset = 128;

    /// <summary>Byte offset of <c>bitmap</c> inside <c>FT_GlyphSlotRec</c>.</summary>
    private const int SlotBitmapOffset = 152;

    /// <summary>Byte offset of <c>bitmap_left</c> inside <c>FT_GlyphSlotRec</c>.</summary>
    private const int SlotBitmapLeftOffset = 192;

    /// <summary>Byte offset of <c>bitmap_top</c> inside <c>FT_GlyphSlotRec</c>.</summary>
    private const int SlotBitmapTopOffset = 196;

    /// <summary>Initializes a FreeType library handle.</summary>
    /// <param name="library">Returned native library handle.</param>
    /// <returns>Zero on success.</returns>
    [LibraryImport(LibraryName, EntryPoint = "FT_Init_FreeType")]
    public static partial int InitFreeType(out nint library);

    /// <summary>Releases a FreeType library handle.</summary>
    /// <param name="library">Native library handle.</param>
    /// <returns>Zero on success.</returns>
    [LibraryImport(LibraryName, EntryPoint = "FT_Done_FreeType")]
    public static partial int DoneFreeType(nint library);

    /// <summary>Loads a font face from <paramref name="filePath"/>.</summary>
    /// <param name="library">FreeType library handle.</param>
    /// <param name="filePath">Local font file path.</param>
    /// <param name="faceIndex">Face index inside font collections.</param>
    /// <param name="face">Returned native face handle.</param>
    /// <returns>Zero on success.</returns>
    [LibraryImport(LibraryName, EntryPoint = "FT_New_Face", StringMarshalling = StringMarshalling.Utf8)]
    public static partial int NewFace(nint library, string filePath, nint faceIndex, out nint face);

    /// <summary>Releases a loaded font face handle.</summary>
    /// <param name="face">Native face handle.</param>
    /// <returns>Zero on success.</returns>
    [LibraryImport(LibraryName, EntryPoint = "FT_Done_Face")]
    public static partial int DoneFace(nint face);

    /// <summary>Sets the active pixel size of <paramref name="face"/>.</summary>
    /// <param name="face">Native face handle.</param>
    /// <param name="pixelWidth">Pixel width (0 to match height).</param>
    /// <param name="pixelHeight">Pixel height.</param>
    /// <returns>Zero on success.</returns>
    [LibraryImport(LibraryName, EntryPoint = "FT_Set_Pixel_Sizes")]
    [SuppressGCTransition]
    public static partial int SetPixelSizes(nint face, uint pixelWidth, uint pixelHeight);

    /// <summary>Loads and rasterizes the glyph for <paramref name="charCode"/>.</summary>
    /// <param name="face">Native face handle.</param>
    /// <param name="charCode">Unicode code point.</param>
    /// <param name="loadFlags">FreeType load flags.</param>
    /// <returns>Zero on success.</returns>
    [LibraryImport(LibraryName, EntryPoint = "FT_Load_Char")]
    public static partial int LoadChar(nint face, nuint charCode, int loadFlags);

    /// <summary>Reads scaled line metrics from <paramref name="face"/>.</summary>
    /// <param name="face">Native face handle.</param>
    /// <param name="ascenderPx">Ascender in pixels.</param>
    /// <param name="descenderPx">Positive descender depth in pixels.</param>
    /// <param name="heightPx">Recommended line height in pixels.</param>
    public static void ReadSizeMetrics(nint face, out int ascenderPx, out int descenderPx, out int heightPx)
    {
        byte* sizePtr = *(byte**)((byte*)face + FaceSizeOffset);
        long asc = *(long*)(sizePtr + SizeMetricsAscenderOffset);
        long desc = *(long*)(sizePtr + SizeMetricsDescenderOffset);
        long height = *(long*)(sizePtr + SizeMetricsHeightOffset);

        ascenderPx = (int)((asc + 32) >> 6);
        descenderPx = (int)((-desc + 32) >> 6);
        heightPx = (int)((height + 32) >> 6);
    }

    /// <summary>Reads the currently loaded glyph bitmap and metrics from <paramref name="face"/>.</summary>
    /// <param name="face">Native face handle.</param>
    /// <param name="bitmap">Native bitmap descriptor.</param>
    /// <param name="bitmapLeft">Horizontal bearing in pixels.</param>
    /// <param name="bitmapTop">Vertical bearing from baseline in pixels.</param>
    /// <param name="advancePx">Horizontal advance in pixels.</param>
    public static void ReadGlyphBitmap(
        nint face,
        out FtBitmap bitmap,
        out int bitmapLeft,
        out int bitmapTop,
        out int advancePx)
    {
        byte* slotPtr = *(byte**)((byte*)face + FaceGlyphSlotOffset);
        bitmap = *(FtBitmap*)(slotPtr + SlotBitmapOffset);
        bitmapLeft = *(int*)(slotPtr + SlotBitmapLeftOffset);
        bitmapTop = *(int*)(slotPtr + SlotBitmapTopOffset);
        long advX = *(long*)(slotPtr + SlotAdvanceXOffset);
        advancePx = (int)((advX + 32) >> 6);
    }

    /// <summary>Native FreeType <c>FT_Bitmap</c> layout.</summary>
    [StructLayout(LayoutKind.Sequential)]
    public struct FtBitmap
    {
        /// <summary>Number of bitmap rows.</summary>
        public uint Rows;

        /// <summary>Width in pixels.</summary>
        public uint Width;

        /// <summary>Signed byte stride per row.</summary>
        public int Pitch;

        /// <summary>Pointer to 8-bit grayscale coverage buffer.</summary>
        public byte* Buffer;

        /// <summary>Number of gray levels (typically 256).</summary>
        public ushort NumGrays;

        /// <summary>FreeType pixel mode.</summary>
        public byte PixelMode;

        /// <summary>Palette mode.</summary>
        public byte PaletteMode;

        /// <summary>Unused palette pointer.</summary>
        public nint Palette;
    }
}
