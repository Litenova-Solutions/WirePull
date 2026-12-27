using System.Runtime.InteropServices;

namespace WirePull.Linux.Desktop;

/// <summary>
///     Dynamically probes <c>libdbus-1.so.3</c> at runtime via <see cref="NativeLibrary.TryLoad(string, out nint)"/> with zero link-time ELF coupling.
/// </summary>
internal static unsafe class LibDbusBindings
{
    /// <summary>D-Bus session bus selector (<c>DBUS_BUS_SESSION</c>).</summary>
    public const int BusSession = 0;

    /// <summary>D-Bus handler result indicating the message was handled (<c>DBUS_HANDLER_RESULT_HANDLED</c>).</summary>
    public const int HandlerResultHandled = 0;

    /// <summary>D-Bus handler result indicating the message was not handled (<c>DBUS_HANDLER_RESULT_NOT_YET_HANDLED</c>).</summary>
    public const int HandlerResultNotYetHandled = 1;

    /// <summary>D-Bus type code for boolean (<c>'b'</c>).</summary>
    public const int TypeBoolean = 'b';

    /// <summary>D-Bus type code for signed 32-bit integer (<c>'i'</c>).</summary>
    public const int TypeInt32 = 'i';

    /// <summary>D-Bus type code for unsigned 32-bit integer (<c>'u'</c>).</summary>
    public const int TypeUInt32 = 'u';

    /// <summary>D-Bus type code for UTF-8 string (<c>'s'</c>).</summary>
    public const int TypeString = 's';

    /// <summary>D-Bus type code for object path (<c>'o'</c>).</summary>
    public const int TypeObjectPath = 'o';

    /// <summary>D-Bus type code for array container (<c>'a'</c>).</summary>
    public const int TypeArray = 'a';

    /// <summary>D-Bus type code for variant container (<c>'v'</c>).</summary>
    public const int TypeVariant = 'v';

    /// <summary>D-Bus type code for struct container (<c>'r'</c>).</summary>
    public const int TypeStruct = 'r';

    /// <summary>D-Bus type code for dict-entry container (<c>'e'</c>).</summary>
    public const int TypeDictEntry = 'e';

    /// <summary>Flag allowing replacement when requesting a well-known bus name (<c>DBUS_NAME_FLAG_DO_NOT_QUEUE</c>).</summary>
    public const uint NameFlagDoNotQueue = 0x4;

    /// <summary>Synchronization guard for one-time library loading.</summary>
    private static readonly Lock InitLock = new();

    /// <summary>Whether library probing has completed.</summary>
    private static bool _initialized;

    /// <summary>Whether all required <c>libdbus-1</c> symbols resolved cleanly.</summary>
    private static bool _available;

    /// <summary>Function pointer for <c>dbus_threads_init_default</c>.</summary>
    public static delegate* unmanaged[Cdecl]<int> ThreadsInitDefault { get; private set; }

    /// <summary>Function pointer for <c>dbus_error_init</c>.</summary>
    public static delegate* unmanaged[Cdecl]<DBusErrorBuffer*, void> ErrorInit { get; private set; }

    /// <summary>Function pointer for <c>dbus_error_free</c>.</summary>
    public static delegate* unmanaged[Cdecl]<DBusErrorBuffer*, void> ErrorFree { get; private set; }

    /// <summary>Function pointer for <c>dbus_bus_get_private</c>.</summary>
    public static delegate* unmanaged[Cdecl]<int, DBusErrorBuffer*, nint> BusGetPrivate { get; private set; }

    /// <summary>Function pointer for <c>dbus_bus_request_name</c>.</summary>
    public static delegate* unmanaged[Cdecl]<nint, byte*, uint, DBusErrorBuffer*, int> BusRequestName { get; private set; }

    /// <summary>Function pointer for <c>dbus_connection_set_exit_on_disconnect</c>.</summary>
    public static delegate* unmanaged[Cdecl]<nint, int, void> ConnectionSetExitOnDisconnect { get; private set; }

    /// <summary>Function pointer for <c>dbus_connection_close</c>.</summary>
    public static delegate* unmanaged[Cdecl]<nint, void> ConnectionClose { get; private set; }

    /// <summary>Function pointer for <c>dbus_connection_unref</c>.</summary>
    public static delegate* unmanaged[Cdecl]<nint, void> ConnectionUnref { get; private set; }

    /// <summary>Function pointer for <c>dbus_connection_flush</c>.</summary>
    public static delegate* unmanaged[Cdecl]<nint, void> ConnectionFlush { get; private set; }

    /// <summary>Function pointer for <c>dbus_connection_read_write_dispatch</c>.</summary>
    public static delegate* unmanaged[Cdecl]<nint, int, int> ConnectionReadWriteDispatch { get; private set; }

    /// <summary>Function pointer for <c>dbus_connection_send</c>.</summary>
    public static delegate* unmanaged[Cdecl]<nint, nint, uint*, int> ConnectionSend { get; private set; }

    /// <summary>Function pointer for <c>dbus_connection_send_with_reply_and_block</c>.</summary>
    public static delegate* unmanaged[Cdecl]<nint, nint, int, DBusErrorBuffer*, nint> ConnectionSendWithReplyAndBlock { get; private set; }

    /// <summary>Function pointer for <c>dbus_connection_register_object_path</c>.</summary>
    public static delegate* unmanaged[Cdecl]<nint, byte*, DBusObjectPathVTable*, nint, int> ConnectionRegisterObjectPath { get; private set; }

    /// <summary>Function pointer for <c>dbus_connection_unregister_object_path</c>.</summary>
    public static delegate* unmanaged[Cdecl]<nint, byte*, int> ConnectionUnregisterObjectPath { get; private set; }

    /// <summary>Function pointer for <c>dbus_message_new_method_call</c>.</summary>
    public static delegate* unmanaged[Cdecl]<byte*, byte*, byte*, byte*, nint> MessageNewMethodCall { get; private set; }

    /// <summary>Function pointer for <c>dbus_message_new_method_return</c>.</summary>
    public static delegate* unmanaged[Cdecl]<nint, nint> MessageNewMethodReturn { get; private set; }

    /// <summary>Function pointer for <c>dbus_message_new_error</c>.</summary>
    public static delegate* unmanaged[Cdecl]<nint, byte*, byte*, nint> MessageNewError { get; private set; }

    /// <summary>Function pointer for <c>dbus_message_new_signal</c>.</summary>
    public static delegate* unmanaged[Cdecl]<byte*, byte*, byte*, nint> MessageNewSignal { get; private set; }

    /// <summary>Function pointer for <c>dbus_message_unref</c>.</summary>
    public static delegate* unmanaged[Cdecl]<nint, void> MessageUnref { get; private set; }

    /// <summary>Function pointer for <c>dbus_message_get_interface</c>.</summary>
    public static delegate* unmanaged[Cdecl]<nint, byte*> MessageGetInterface { get; private set; }

    /// <summary>Function pointer for <c>dbus_message_get_member</c>.</summary>
    public static delegate* unmanaged[Cdecl]<nint, byte*> MessageGetMember { get; private set; }

    /// <summary>Function pointer for <c>dbus_message_iter_init</c>.</summary>
    public static delegate* unmanaged[Cdecl]<nint, DBusMessageIterBuffer*, int> MessageIterInit { get; private set; }

    /// <summary>Function pointer for <c>dbus_message_iter_init_append</c>.</summary>
    public static delegate* unmanaged[Cdecl]<nint, DBusMessageIterBuffer*, void> MessageIterInitAppend { get; private set; }

    /// <summary>Function pointer for <c>dbus_message_iter_get_arg_type</c>.</summary>
    public static delegate* unmanaged[Cdecl]<DBusMessageIterBuffer*, int> MessageIterGetArgType { get; private set; }

    /// <summary>Function pointer for <c>dbus_message_iter_get_basic</c>.</summary>
    public static delegate* unmanaged[Cdecl]<DBusMessageIterBuffer*, void*, void> MessageIterGetBasic { get; private set; }

    /// <summary>Function pointer for <c>dbus_message_iter_next</c>.</summary>
    public static delegate* unmanaged[Cdecl]<DBusMessageIterBuffer*, int> MessageIterNext { get; private set; }

    /// <summary>Function pointer for <c>dbus_message_iter_append_basic</c>.</summary>
    public static delegate* unmanaged[Cdecl]<DBusMessageIterBuffer*, int, void*, int> MessageIterAppendBasic { get; private set; }

    /// <summary>Function pointer for <c>dbus_message_iter_open_container</c>.</summary>
    public static delegate* unmanaged[Cdecl]<DBusMessageIterBuffer*, int, byte*, DBusMessageIterBuffer*, int> MessageIterOpenContainer { get; private set; }

    /// <summary>Function pointer for <c>dbus_message_iter_close_container</c>.</summary>
    public static delegate* unmanaged[Cdecl]<DBusMessageIterBuffer*, DBusMessageIterBuffer*, int> MessageIterCloseContainer { get; private set; }

    /// <summary>Attempts to dynamically load <c>libdbus-1</c> and resolve all required exports.</summary>
    /// <returns><see langword="true"/> if <c>libdbus-1</c> is ready to use; otherwise <see langword="false"/>.</returns>
    public static bool EnsureLoaded()
    {
        if (_initialized)
        {
            return _available;
        }

        lock (InitLock)
        {
            if (_initialized)
            {
                return _available;
            }

            _initialized = true;
            if (!NativeLibrary.TryLoad("libdbus-1.so.3", out nint handle)
                && !NativeLibrary.TryLoad("libdbus-1.so", out handle))
            {
                _available = false;
                return false;
            }

            bool ok = true;
            ThreadsInitDefault = (delegate* unmanaged[Cdecl]<int>)Resolve(handle, "dbus_threads_init_default", ref ok);
            ErrorInit = (delegate* unmanaged[Cdecl]<DBusErrorBuffer*, void>)Resolve(handle, "dbus_error_init", ref ok);
            ErrorFree = (delegate* unmanaged[Cdecl]<DBusErrorBuffer*, void>)Resolve(handle, "dbus_error_free", ref ok);
            BusGetPrivate = (delegate* unmanaged[Cdecl]<int, DBusErrorBuffer*, nint>)Resolve(handle, "dbus_bus_get_private", ref ok);
            BusRequestName = (delegate* unmanaged[Cdecl]<nint, byte*, uint, DBusErrorBuffer*, int>)Resolve(handle, "dbus_bus_request_name", ref ok);
            ConnectionSetExitOnDisconnect = (delegate* unmanaged[Cdecl]<nint, int, void>)Resolve(handle, "dbus_connection_set_exit_on_disconnect", ref ok);
            ConnectionClose = (delegate* unmanaged[Cdecl]<nint, void>)Resolve(handle, "dbus_connection_close", ref ok);
            ConnectionUnref = (delegate* unmanaged[Cdecl]<nint, void>)Resolve(handle, "dbus_connection_unref", ref ok);
            ConnectionFlush = (delegate* unmanaged[Cdecl]<nint, void>)Resolve(handle, "dbus_connection_flush", ref ok);
            ConnectionReadWriteDispatch = (delegate* unmanaged[Cdecl]<nint, int, int>)Resolve(handle, "dbus_connection_read_write_dispatch", ref ok);
            ConnectionSend = (delegate* unmanaged[Cdecl]<nint, nint, uint*, int>)Resolve(handle, "dbus_connection_send", ref ok);
            ConnectionSendWithReplyAndBlock = (delegate* unmanaged[Cdecl]<nint, nint, int, DBusErrorBuffer*, nint>)Resolve(handle, "dbus_connection_send_with_reply_and_block", ref ok);
            ConnectionRegisterObjectPath = (delegate* unmanaged[Cdecl]<nint, byte*, DBusObjectPathVTable*, nint, int>)Resolve(handle, "dbus_connection_register_object_path", ref ok);
            ConnectionUnregisterObjectPath = (delegate* unmanaged[Cdecl]<nint, byte*, int>)Resolve(handle, "dbus_connection_unregister_object_path", ref ok);
            MessageNewMethodCall = (delegate* unmanaged[Cdecl]<byte*, byte*, byte*, byte*, nint>)Resolve(handle, "dbus_message_new_method_call", ref ok);
            MessageNewMethodReturn = (delegate* unmanaged[Cdecl]<nint, nint>)Resolve(handle, "dbus_message_new_method_return", ref ok);
            MessageNewError = (delegate* unmanaged[Cdecl]<nint, byte*, byte*, nint>)Resolve(handle, "dbus_message_new_error", ref ok);
            MessageNewSignal = (delegate* unmanaged[Cdecl]<byte*, byte*, byte*, nint>)Resolve(handle, "dbus_message_new_signal", ref ok);
            MessageUnref = (delegate* unmanaged[Cdecl]<nint, void>)Resolve(handle, "dbus_message_unref", ref ok);
            MessageGetInterface = (delegate* unmanaged[Cdecl]<nint, byte*>)Resolve(handle, "dbus_message_get_interface", ref ok);
            MessageGetMember = (delegate* unmanaged[Cdecl]<nint, byte*>)Resolve(handle, "dbus_message_get_member", ref ok);
            MessageIterInit = (delegate* unmanaged[Cdecl]<nint, DBusMessageIterBuffer*, int>)Resolve(handle, "dbus_message_iter_init", ref ok);
            MessageIterInitAppend = (delegate* unmanaged[Cdecl]<nint, DBusMessageIterBuffer*, void>)Resolve(handle, "dbus_message_iter_init_append", ref ok);
            MessageIterGetArgType = (delegate* unmanaged[Cdecl]<DBusMessageIterBuffer*, int>)Resolve(handle, "dbus_message_iter_get_arg_type", ref ok);
            MessageIterGetBasic = (delegate* unmanaged[Cdecl]<DBusMessageIterBuffer*, void*, void>)Resolve(handle, "dbus_message_iter_get_basic", ref ok);
            MessageIterNext = (delegate* unmanaged[Cdecl]<DBusMessageIterBuffer*, int>)Resolve(handle, "dbus_message_iter_next", ref ok);
            MessageIterAppendBasic = (delegate* unmanaged[Cdecl]<DBusMessageIterBuffer*, int, void*, int>)Resolve(handle, "dbus_message_iter_append_basic", ref ok);
            MessageIterOpenContainer = (delegate* unmanaged[Cdecl]<DBusMessageIterBuffer*, int, byte*, DBusMessageIterBuffer*, int>)Resolve(handle, "dbus_message_iter_open_container", ref ok);
            MessageIterCloseContainer = (delegate* unmanaged[Cdecl]<DBusMessageIterBuffer*, DBusMessageIterBuffer*, int>)Resolve(handle, "dbus_message_iter_close_container", ref ok);

            if (ok)
            {
                _ = ThreadsInitDefault();
            }

            _available = ok;
            return _available;
        }
    }

    /// <summary>Resolves a single exported symbol from <paramref name="handle"/>.</summary>
    /// <param name="handle">Loaded native library handle.</param>
    /// <param name="symbol">Exported C symbol name.</param>
    /// <param name="ok">Updated to <see langword="false"/> if resolution fails.</param>
    /// <returns>Exported function address, or <see cref="nint.Zero"/> when missing.</returns>
    private static nint Resolve(nint handle, string symbol, ref bool ok)
    {
        if (NativeLibrary.TryGetExport(handle, symbol, out nint addr))
        {
            return addr;
        }

        ok = false;
        return 0;
    }

    /// <summary>Opaque stack buffer holding native <c>DBusError</c> (padded generously across 64-bit ABIs).</summary>
    [StructLayout(LayoutKind.Sequential, Size = 64)]
    public struct DBusErrorBuffer
    {
        /// <summary>First pointer slot (<c>const char *name</c>; non-zero when an error is set).</summary>
        public nint Name;

        /// <summary>Second pointer slot (<c>const char *message</c>).</summary>
        public nint Message;
    }

    /// <summary>Opaque stack buffer holding native <c>DBusMessageIter</c> (padded generously across 64-bit ABIs).</summary>
    [StructLayout(LayoutKind.Sequential, Size = 128)]
    public struct DBusMessageIterBuffer
    {
        /// <summary>Leading opaque word to ensure non-empty struct layout.</summary>
        public nint Reserved;
    }

    /// <summary>Native <c>DBusObjectPathVTable</c> callback table for exported object paths.</summary>
    [StructLayout(LayoutKind.Sequential)]
    public struct DBusObjectPathVTable
    {
        /// <summary>Optional unregister callback.</summary>
        public nint UnregisterFunction;

        /// <summary>Message dispatch callback.</summary>
        public nint MessageFunction;

        /// <summary>Reserved internal padding slot 1.</summary>
        public nint Pad1;

        /// <summary>Reserved internal padding slot 2.</summary>
        public nint Pad2;

        /// <summary>Reserved internal padding slot 3.</summary>
        public nint Pad3;

        /// <summary>Reserved internal padding slot 4.</summary>
        public nint Pad4;
    }
}
