using System.Runtime.InteropServices;
using System.Text;

namespace WirePull.Linux.Desktop;

/// <summary>
///     Minimal zero-reflection UTF-8 helpers for reading and writing <c>libdbus-1</c> message arguments and variants.
/// </summary>
internal static unsafe class DbusMessageWriter
{
    /// <summary>Appends a UTF-8 string (<c>'s'</c>) or object path (<c>'o'</c>) value to <paramref name="iter"/>.</summary>
    /// <param name="iter">Active D-Bus append iterator.</param>
    /// <param name="value">String value.</param>
    /// <param name="isObjectPath"><see langword="true"/> for object path type <c>'o'</c>; otherwise string type <c>'s'</c>.</param>
    public static void AppendString(LibDbusBindings.DBusMessageIterBuffer* iter, string value, bool isObjectPath = false)
    {
        byte[] utf8 = ToUtf8NullTerminated(value);
        fixed (byte* ptr = utf8)
        {
            byte* p = ptr;
            _ = LibDbusBindings.MessageIterAppendBasic(iter, isObjectPath ? LibDbusBindings.TypeObjectPath : LibDbusBindings.TypeString, &p);
        }
    }

    /// <summary>Appends a signed 32-bit integer (<c>'i'</c>) to <paramref name="iter"/>.</summary>
    /// <param name="iter">Active D-Bus append iterator.</param>
    /// <param name="value">Integer value.</param>
    public static void AppendInt32(LibDbusBindings.DBusMessageIterBuffer* iter, int value)
        => _ = LibDbusBindings.MessageIterAppendBasic(iter, LibDbusBindings.TypeInt32, &value);

    /// <summary>Appends an unsigned 32-bit integer (<c>'u'</c>) to <paramref name="iter"/>.</summary>
    /// <param name="iter">Active D-Bus append iterator.</param>
    /// <param name="value">Unsigned integer value.</param>
    public static void AppendUInt32(LibDbusBindings.DBusMessageIterBuffer* iter, uint value)
        => _ = LibDbusBindings.MessageIterAppendBasic(iter, LibDbusBindings.TypeUInt32, &value);

    /// <summary>Appends a D-Bus boolean (<c>'b'</c>, encoded as 32-bit <c>0</c> or <c>1</c>) to <paramref name="iter"/>.</summary>
    /// <param name="iter">Active D-Bus append iterator.</param>
    /// <param name="value">Boolean value.</param>
    public static void AppendBoolean(LibDbusBindings.DBusMessageIterBuffer* iter, bool value)
    {
        uint v = value ? 1u : 0u;
        _ = LibDbusBindings.MessageIterAppendBasic(iter, LibDbusBindings.TypeBoolean, &v);
    }

    /// <summary>Appends a variant containing a UTF-8 string or object path.</summary>
    /// <param name="iter">Active D-Bus append iterator.</param>
    /// <param name="value">String value.</param>
    /// <param name="isObjectPath"><see langword="true"/> for object path signature <c>"o"</c>; otherwise <c>"s"</c>.</param>
    public static void AppendVariantString(LibDbusBindings.DBusMessageIterBuffer* iter, string value, bool isObjectPath = false)
    {
        byte* sig = stackalloc byte[2];
        sig[0] = (byte)(isObjectPath ? 'o' : 's');
        sig[1] = 0;

        LibDbusBindings.DBusMessageIterBuffer variant = default;
        _ = LibDbusBindings.MessageIterOpenContainer(iter, LibDbusBindings.TypeVariant, sig, &variant);
        AppendString(&variant, value, isObjectPath);
        _ = LibDbusBindings.MessageIterCloseContainer(iter, &variant);
    }

    /// <summary>Appends a variant containing a boolean.</summary>
    /// <param name="iter">Active D-Bus append iterator.</param>
    /// <param name="value">Boolean value.</param>
    public static void AppendVariantBoolean(LibDbusBindings.DBusMessageIterBuffer* iter, bool value)
    {
        byte* sig = stackalloc byte[2];
        sig[0] = (byte)'b';
        sig[1] = 0;

        LibDbusBindings.DBusMessageIterBuffer variant = default;
        _ = LibDbusBindings.MessageIterOpenContainer(iter, LibDbusBindings.TypeVariant, sig, &variant);
        AppendBoolean(&variant, value);
        _ = LibDbusBindings.MessageIterCloseContainer(iter, &variant);
    }

    /// <summary>Appends a variant containing an unsigned 32-bit integer.</summary>
    /// <param name="iter">Active D-Bus append iterator.</param>
    /// <param name="value">Unsigned integer value.</param>
    public static void AppendVariantUInt32(LibDbusBindings.DBusMessageIterBuffer* iter, uint value)
    {
        byte* sig = stackalloc byte[2];
        sig[0] = (byte)'u';
        sig[1] = 0;

        LibDbusBindings.DBusMessageIterBuffer variant = default;
        _ = LibDbusBindings.MessageIterOpenContainer(iter, LibDbusBindings.TypeVariant, sig, &variant);
        AppendUInt32(&variant, value);
        _ = LibDbusBindings.MessageIterCloseContainer(iter, &variant);
    }

    /// <summary>Appends a <c>StatusNotifierItem</c> <c>ToolTip</c> variant of signature <c>(sa(iiay)ss)</c>.</summary>
    /// <param name="iter">Active D-Bus append iterator.</param>
    /// <param name="iconName">Tooltip icon name.</param>
    /// <param name="title">Tooltip heading.</param>
    /// <param name="description">Tooltip body text.</param>
    public static void AppendVariantToolTip(
        LibDbusBindings.DBusMessageIterBuffer* iter,
        string iconName,
        string title,
        string description)
    {
        byte[] sig = ToUtf8NullTerminated("(sa(iiay)ss)");
        byte[] pixmapSig = ToUtf8NullTerminated("(iiay)");

        fixed (byte* sigPtr = sig)
        fixed (byte* pixPtr = pixmapSig)
        {
            LibDbusBindings.DBusMessageIterBuffer variant = default;
            _ = LibDbusBindings.MessageIterOpenContainer(iter, LibDbusBindings.TypeVariant, sigPtr, &variant);

            LibDbusBindings.DBusMessageIterBuffer tuple = default;
            _ = LibDbusBindings.MessageIterOpenContainer(&variant, LibDbusBindings.TypeStruct, null, &tuple);
            AppendString(&tuple, iconName);

            LibDbusBindings.DBusMessageIterBuffer emptyPixmaps = default;
            _ = LibDbusBindings.MessageIterOpenContainer(&tuple, LibDbusBindings.TypeArray, pixPtr, &emptyPixmaps);
            _ = LibDbusBindings.MessageIterCloseContainer(&tuple, &emptyPixmaps);

            AppendString(&tuple, title);
            AppendString(&tuple, description);

            _ = LibDbusBindings.MessageIterCloseContainer(&variant, &tuple);
            _ = LibDbusBindings.MessageIterCloseContainer(iter, &variant);
        }
    }

    /// <summary>Appends a <c>{sv}</c> dict entry whose variant is a string or object path.</summary>
    /// <param name="dictArray">Open array iterator for <c>a{sv}</c>.</param>
    /// <param name="key">Property key.</param>
    /// <param name="value">String value.</param>
    /// <param name="isObjectPath"><see langword="true"/> for object path value.</param>
    public static void AppendDictString(
        LibDbusBindings.DBusMessageIterBuffer* dictArray,
        string key,
        string value,
        bool isObjectPath = false)
    {
        LibDbusBindings.DBusMessageIterBuffer entry = default;
        _ = LibDbusBindings.MessageIterOpenContainer(dictArray, LibDbusBindings.TypeDictEntry, null, &entry);
        AppendString(&entry, key);
        AppendVariantString(&entry, value, isObjectPath);
        _ = LibDbusBindings.MessageIterCloseContainer(dictArray, &entry);
    }

    /// <summary>Appends a <c>{sv}</c> dict entry whose variant is a boolean.</summary>
    /// <param name="dictArray">Open array iterator for <c>a{sv}</c>.</param>
    /// <param name="key">Property key.</param>
    /// <param name="value">Boolean value.</param>
    public static void AppendDictBoolean(LibDbusBindings.DBusMessageIterBuffer* dictArray, string key, bool value)
    {
        LibDbusBindings.DBusMessageIterBuffer entry = default;
        _ = LibDbusBindings.MessageIterOpenContainer(dictArray, LibDbusBindings.TypeDictEntry, null, &entry);
        AppendString(&entry, key);
        AppendVariantBoolean(&entry, value);
        _ = LibDbusBindings.MessageIterCloseContainer(dictArray, &entry);
    }

    /// <summary>Appends a <c>{sv}</c> dict entry whose variant is an unsigned 32-bit integer.</summary>
    /// <param name="dictArray">Open array iterator for <c>a{sv}</c>.</param>
    /// <param name="key">Property key.</param>
    /// <param name="value">Unsigned integer value.</param>
    public static void AppendDictUInt32(LibDbusBindings.DBusMessageIterBuffer* dictArray, string key, uint value)
    {
        LibDbusBindings.DBusMessageIterBuffer entry = default;
        _ = LibDbusBindings.MessageIterOpenContainer(dictArray, LibDbusBindings.TypeDictEntry, null, &entry);
        AppendString(&entry, key);
        AppendVariantUInt32(&entry, value);
        _ = LibDbusBindings.MessageIterCloseContainer(dictArray, &entry);
    }

    /// <summary>Appends a <c>{sv}</c> dict entry whose variant is a <c>StatusNotifierItem</c> <c>ToolTip</c> tuple.</summary>
    /// <param name="dictArray">Open array iterator for <c>a{sv}</c>.</param>
    /// <param name="key">Property key.</param>
    /// <param name="iconName">Tooltip icon name.</param>
    /// <param name="title">Tooltip heading.</param>
    /// <param name="description">Tooltip body text.</param>
    public static void AppendDictToolTip(
        LibDbusBindings.DBusMessageIterBuffer* dictArray,
        string key,
        string iconName,
        string title,
        string description)
    {
        LibDbusBindings.DBusMessageIterBuffer entry = default;
        _ = LibDbusBindings.MessageIterOpenContainer(dictArray, LibDbusBindings.TypeDictEntry, null, &entry);
        AppendString(&entry, key);
        AppendVariantToolTip(&entry, iconName, title, description);
        _ = LibDbusBindings.MessageIterCloseContainer(dictArray, &entry);
    }

    /// <summary>Reads a UTF-8 string argument from <paramref name="iter"/> if present.</summary>
    /// <param name="iter">Active D-Bus read iterator.</param>
    /// <returns>Decoded string, or <see langword="null"/> if the current argument is not a string.</returns>
    public static string? ReadString(LibDbusBindings.DBusMessageIterBuffer* iter)
    {
        int type = LibDbusBindings.MessageIterGetArgType(iter);
        if (type != LibDbusBindings.TypeString && type != LibDbusBindings.TypeObjectPath)
        {
            return null;
        }

        byte* strPtr = null;
        LibDbusBindings.MessageIterGetBasic(iter, &strPtr);
        return PtrToUtf8String(strPtr);
    }

    /// <summary>Reads a 32-bit signed integer from <paramref name="iter"/> if present.</summary>
    /// <param name="iter">Active D-Bus read iterator.</param>
    /// <param name="value">Decoded integer value.</param>
    /// <returns><see langword="true"/> when an <c>int32</c> was read; otherwise <see langword="false"/>.</returns>
    public static bool TryReadInt32(LibDbusBindings.DBusMessageIterBuffer* iter, out int value)
    {
        if (LibDbusBindings.MessageIterGetArgType(iter) == LibDbusBindings.TypeInt32)
        {
            int v = 0;
            LibDbusBindings.MessageIterGetBasic(iter, &v);
            value = v;
            return true;
        }

        value = 0;
        return false;
    }

    /// <summary>Converts a null-terminated UTF-8 native pointer to a managed string.</summary>
    /// <param name="ptr">Null-terminated UTF-8 pointer.</param>
    /// <returns>Decoded managed string, or <see cref="string.Empty"/> when null.</returns>
    public static string PtrToUtf8String(byte* ptr)
        => ptr is null ? string.Empty : (Marshal.PtrToStringUTF8((nint)ptr) ?? string.Empty);

    /// <summary>Encodes <paramref name="text"/> as a null-terminated UTF-8 byte array.</summary>
    /// <param name="text">Input string.</param>
    /// <returns>Null-terminated UTF-8 bytes.</returns>
    public static byte[] ToUtf8NullTerminated(string text)
    {
        int count = Encoding.UTF8.GetByteCount(text);
        byte[] bytes = new byte[count + 1];
        _ = Encoding.UTF8.GetBytes(text, bytes);
        bytes[count] = 0;
        return bytes;
    }
}
