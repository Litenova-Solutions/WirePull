using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;

namespace WirePull.Linux.Desktop;

/// <summary>
///     Zero-dependency D-Bus <c>org.kde.StatusNotifierItem</c> and <c>com.canonical.dbusmenu</c> tray host for Linux desktops (KDE Plasma, Hyprland/Waybar, Sway, GNOME AppIndicator).
/// </summary>
internal sealed unsafe class StatusNotifierTrayHost : IDisposable
{
    /// <summary>Exported SNI object path.</summary>
    private const string SniObjectPath = "/StatusNotifierItem";

    /// <summary>Exported DBusMenu object path.</summary>
    private const string MenuObjectPath = "/MenuBar";

    /// <summary>Freedesktop icon name installed into hicolor icon themes.</summary>
    private const string TrayIconName = "solutions.litenova.wirepull";

    /// <summary>SNI D-Bus interface name.</summary>
    private const string SniInterface = "org.kde.StatusNotifierItem";

    /// <summary>DBusMenu interface name.</summary>
    private const string MenuInterface = "com.canonical.dbusmenu";

    /// <summary>D-Bus properties interface name.</summary>
    private const string PropertiesInterface = "org.freedesktop.DBus.Properties";

    /// <summary>D-Bus introspection interface name.</summary>
    private const string IntrospectableInterface = "org.freedesktop.DBus.Introspectable";

    /// <summary>Introspection XML advertised on <c>/StatusNotifierItem</c>.</summary>
    private const string SniIntrospectionXml =
        """
        <!DOCTYPE node PUBLIC "-//freedesktop//DTD D-BUS Object Introspection 1.0//EN" "http://www.freedesktop.org/standards/dbus/1.0/introspect.dtd">
        <node>
          <interface name="org.freedesktop.DBus.Introspectable">
            <method name="Introspect">
              <arg name="xml_data" type="s" direction="out"/>
            </method>
          </interface>
          <interface name="org.freedesktop.DBus.Properties">
            <method name="Get">
              <arg name="interface_name" type="s" direction="in"/>
              <arg name="property_name" type="s" direction="in"/>
              <arg name="value" type="v" direction="out"/>
            </method>
            <method name="GetAll">
              <arg name="interface_name" type="s" direction="in"/>
              <arg name="properties" type="a{sv}" direction="out"/>
            </method>
          </interface>
          <interface name="org.kde.StatusNotifierItem">
            <method name="Activate">
              <arg name="x" type="i" direction="in"/>
              <arg name="y" type="i" direction="in"/>
            </method>
            <method name="SecondaryActivate">
              <arg name="x" type="i" direction="in"/>
              <arg name="y" type="i" direction="in"/>
            </method>
            <method name="Scroll">
              <arg name="delta" type="i" direction="in"/>
              <arg name="orientation" type="s" direction="in"/>
            </method>
            <signal name="NewTitle"/>
            <signal name="NewIcon"/>
            <signal name="NewToolTip"/>
            <signal name="NewStatus">
              <arg name="status" type="s"/>
            </signal>
            <property name="Category" type="s" access="read"/>
            <property name="Id" type="s" access="read"/>
            <property name="Title" type="s" access="read"/>
            <property name="Status" type="s" access="read"/>
            <property name="WindowId" type="u" access="read"/>
            <property name="IconName" type="s" access="read"/>
            <property name="IconThemePath" type="s" access="read"/>
            <property name="AttentionIconName" type="s" access="read"/>
            <property name="OverlayIconName" type="s" access="read"/>
            <property name="ItemIsMenu" type="b" access="read"/>
            <property name="Menu" type="o" access="read"/>
            <property name="ToolTip" type="(sa(iiay)ss)" access="read"/>
          </interface>
        </node>
        """;

    /// <summary>Introspection XML advertised on <c>/MenuBar</c>.</summary>
    private const string MenuIntrospectionXml =
        """
        <!DOCTYPE node PUBLIC "-//freedesktop//DTD D-BUS Object Introspection 1.0//EN" "http://www.freedesktop.org/standards/dbus/1.0/introspect.dtd">
        <node>
          <interface name="org.freedesktop.DBus.Introspectable">
            <method name="Introspect">
              <arg name="xml_data" type="s" direction="out"/>
            </method>
          </interface>
          <interface name="org.freedesktop.DBus.Properties">
            <method name="Get">
              <arg name="interface_name" type="s" direction="in"/>
              <arg name="property_name" type="s" direction="in"/>
              <arg name="value" type="v" direction="out"/>
            </method>
            <method name="GetAll">
              <arg name="interface_name" type="s" direction="in"/>
              <arg name="properties" type="a{sv}" direction="out"/>
            </method>
          </interface>
          <interface name="com.canonical.dbusmenu">
            <method name="GetLayout">
              <arg name="parentId" type="i" direction="in"/>
              <arg name="recursionDepth" type="i" direction="in"/>
              <arg name="propertyNames" type="as" direction="in"/>
              <arg name="revision" type="u" direction="out"/>
              <arg name="layout" type="(ia{sv}av)" direction="out"/>
            </method>
            <method name="GetGroupProperties">
              <arg name="ids" type="ai" direction="in"/>
              <arg name="propertyNames" type="as" direction="in"/>
              <arg name="properties" type="a(ia{sv})" direction="out"/>
            </method>
            <method name="AboutToShow">
              <arg name="id" type="i" direction="in"/>
              <arg name="needUpdate" type="b" direction="out"/>
            </method>
            <method name="Event">
              <arg name="id" type="i" direction="in"/>
              <arg name="eventId" type="s" direction="in"/>
              <arg name="data" type="v" direction="in"/>
              <arg name="timestamp" type="u" direction="in"/>
            </method>
            <signal name="LayoutUpdated">
              <arg name="revision" type="u"/>
              <arg name="parent" type="i"/>
            </signal>
            <property name="Version" type="u" access="read"/>
            <property name="Status" type="s" access="read"/>
            <property name="TextDirection" type="s" access="read"/>
          </interface>
        </node>
        """;

    /// <summary>Synchronization lock protecting mutable tooltip and menu state.</summary>
    private readonly Lock _stateLock = new();

    /// <summary>Callback invoked when the user left-clicks the tray icon.</summary>
    private readonly Action _onActivate;

    /// <summary>Callback invoked when the user chooses Open WirePull from the tray menu.</summary>
    private readonly Action _onOpenManager;

    /// <summary>Callback invoked when the user chooses Pause All from the tray menu.</summary>
    private readonly Action _onPauseAll;

    /// <summary>Callback invoked when the user chooses Resume All from the tray menu.</summary>
    private readonly Action _onResumeAll;

    /// <summary>Callback invoked when the user chooses Quit WirePull from the tray menu.</summary>
    private readonly Action _onQuit;

    /// <summary>Dedicated D-Bus event loop thread.</summary>
    private Thread? _thread;

    /// <summary>GC handle passed through native D-Bus vtable <c>user_data</c>.</summary>
    private GCHandle _selfHandle;

    /// <summary>Volatile flag signaling clean shutdown of the D-Bus thread.</summary>
    private int _stopRequested;

    /// <summary>Volatile flag indicating tooltip text changed and a <c>NewToolTip</c> signal should be emitted.</summary>
    private int _tooltipDirty;

    /// <summary>Volatile flag indicating menu enabled state changed and a <c>LayoutUpdated</c> signal should be emitted.</summary>
    private int _menuDirty;

    /// <summary>Current tooltip title.</summary>
    private string _tooltipTitle = "WirePull";

    /// <summary>Current tooltip subtitle describing live transfer state.</summary>
    private string _tooltipBody = "Ready";

    /// <summary>Whether at least one download is active (controls Pause All menu item).</summary>
    private bool _hasActive;

    /// <summary>Whether at least one download is paused or failed (controls Resume All menu item).</summary>
    private bool _hasPaused;

    /// <summary>Monotonic DBusMenu revision counter.</summary>
    private uint _menuRevision = 1;

    /// <summary>Whether this host has been disposed.</summary>
    private bool _disposed;

    /// <summary>Initializes the tray host callbacks.</summary>
    /// <param name="onActivate">Invoked on primary tray click.</param>
    /// <param name="onOpenManager">Invoked on menu Open WirePull.</param>
    /// <param name="onPauseAll">Invoked on menu Pause All.</param>
    /// <param name="onResumeAll">Invoked on menu Resume All.</param>
    /// <param name="onQuit">Invoked on menu Quit WirePull.</param>
    public StatusNotifierTrayHost(
        Action onActivate,
        Action onOpenManager,
        Action onPauseAll,
        Action onResumeAll,
        Action onQuit)
    {
        _onActivate = onActivate;
        _onOpenManager = onOpenManager;
        _onPauseAll = onPauseAll;
        _onResumeAll = onResumeAll;
        _onQuit = onQuit;
    }

    /// <summary>Starts the background D-Bus tray thread if <c>libdbus-1</c> is available on the host.</summary>
    /// <returns><see langword="true"/> if started; <see langword="false"/> if <c>libdbus-1</c> is unavailable.</returns>
    public bool TryStart()
    {
        if (!LibDbusBindings.EnsureLoaded())
        {
            return false;
        }

        _selfHandle = GCHandle.Alloc(this, GCHandleType.Normal);
        _thread = new Thread(RunLoop)
        {
            IsBackground = true,
            Name = "WirePull-SNI-Tray",
        };
        _thread.Start();
        return true;
    }

    /// <summary>Updates the tray tooltip text and menu item availability.</summary>
    /// <param name="tooltipTitle">Tooltip title line.</param>
    /// <param name="tooltipBody">Tooltip body line (e.g. active transfer count and speed).</param>
    /// <param name="hasActive">Whether Pause All should be enabled.</param>
    /// <param name="hasPaused">Whether Resume All should be enabled.</param>
    public void UpdateState(string tooltipTitle, string tooltipBody, bool hasActive, bool hasPaused)
    {
        lock (_stateLock)
        {
            if (!string.Equals(_tooltipTitle, tooltipTitle, StringComparison.Ordinal)
                || !string.Equals(_tooltipBody, tooltipBody, StringComparison.Ordinal))
            {
                _tooltipTitle = tooltipTitle;
                _tooltipBody = tooltipBody;
                Volatile.Write(ref _tooltipDirty, 1);
            }

            if (_hasActive != hasActive || _hasPaused != hasPaused)
            {
                _hasActive = hasActive;
                _hasPaused = hasPaused;
                _menuRevision++;
                Volatile.Write(ref _menuDirty, 1);
            }
        }
    }

    /// <inheritdoc />
    public void Dispose()
    {
        if (_disposed)
        {
            return;
        }

        _disposed = true;
        Volatile.Write(ref _stopRequested, 1);

        if (_thread is not null && _thread.IsAlive)
        {
            _ = _thread.Join(TimeSpan.FromSeconds(2));
        }

        if (_selfHandle.IsAllocated)
        {
            _selfHandle.Free();
        }
    }

    /// <summary>Native callback routing incoming D-Bus calls on <c>/StatusNotifierItem</c>.</summary>
    /// <param name="connection">Native D-Bus connection.</param>
    /// <param name="message">Incoming D-Bus message.</param>
    /// <param name="userData">Pinned <see cref="GCHandle"/> pointer.</param>
    /// <returns>D-Bus handler result code.</returns>
    [UnmanagedCallersOnly(CallConvs = [typeof(CallConvCdecl)])]
    private static int OnSniMessage(nint connection, nint message, nint userData)
    {
        if (userData == 0)
        {
            return LibDbusBindings.HandlerResultNotYetHandled;
        }

        GCHandle handle = GCHandle.FromIntPtr(userData);
        if (handle.Target is not StatusNotifierTrayHost host)
        {
            return LibDbusBindings.HandlerResultNotYetHandled;
        }

        return host.HandleSniMessage(connection, message);
    }

    /// <summary>Native callback routing incoming D-Bus calls on <c>/MenuBar</c>.</summary>
    /// <param name="connection">Native D-Bus connection.</param>
    /// <param name="message">Incoming D-Bus message.</param>
    /// <param name="userData">Pinned <see cref="GCHandle"/> pointer.</param>
    /// <returns>D-Bus handler result code.</returns>
    [UnmanagedCallersOnly(CallConvs = [typeof(CallConvCdecl)])]
    private static int OnMenuMessage(nint connection, nint message, nint userData)
    {
        if (userData == 0)
        {
            return LibDbusBindings.HandlerResultNotYetHandled;
        }

        GCHandle handle = GCHandle.FromIntPtr(userData);
        if (handle.Target is not StatusNotifierTrayHost host)
        {
            return LibDbusBindings.HandlerResultNotYetHandled;
        }

        return host.HandleMenuMessage(connection, message);
    }

    /// <summary>Dedicated D-Bus event loop managing registration, signals, and clean unregistration.</summary>
    private void RunLoop()
    {
        LibDbusBindings.DBusErrorBuffer error = default;
        LibDbusBindings.ErrorInit(&error);

        nint conn = LibDbusBindings.BusGetPrivate(LibDbusBindings.BusSession, &error);
        if (conn == 0 || error.Name != 0)
        {
            LibDbusBindings.ErrorFree(&error);
            if (conn != 0)
            {
                LibDbusBindings.ConnectionClose(conn);
                LibDbusBindings.ConnectionUnref(conn);
            }

            return;
        }

        LibDbusBindings.ConnectionSetExitOnDisconnect(conn, 0);

        string serviceName = $"org.kde.StatusNotifierItem-{Environment.ProcessId}-1";
        byte[] serviceBytes = DbusMessageWriter.ToUtf8NullTerminated(serviceName);
        byte[] sniPathBytes = DbusMessageWriter.ToUtf8NullTerminated(SniObjectPath);
        byte[] menuPathBytes = DbusMessageWriter.ToUtf8NullTerminated(MenuObjectPath);

        try
        {
            fixed (byte* svcPtr = serviceBytes)
            {
                _ = LibDbusBindings.BusRequestName(conn, svcPtr, LibDbusBindings.NameFlagDoNotQueue, &error);
                if (error.Name != 0)
                {
                    LibDbusBindings.ErrorFree(&error);
                    LibDbusBindings.ErrorInit(&error);
                }
            }

            nint userData = GCHandle.ToIntPtr(_selfHandle);
            LibDbusBindings.DBusObjectPathVTable sniVtable = new()
            {
                MessageFunction = (nint)(delegate* unmanaged[Cdecl]<nint, nint, nint, int>)&OnSniMessage,
            };
            LibDbusBindings.DBusObjectPathVTable menuVtable = new()
            {
                MessageFunction = (nint)(delegate* unmanaged[Cdecl]<nint, nint, nint, int>)&OnMenuMessage,
            };

            fixed (byte* sniPtr = sniPathBytes)
            fixed (byte* menuPtr = menuPathBytes)
            {
                _ = LibDbusBindings.ConnectionRegisterObjectPath(conn, sniPtr, &sniVtable, userData);
                _ = LibDbusBindings.ConnectionRegisterObjectPath(conn, menuPtr, &menuVtable, userData);
            }

            RegisterWithWatcher(conn, serviceName);

            while (Volatile.Read(ref _stopRequested) == 0)
            {
                if (Interlocked.Exchange(ref _tooltipDirty, 0) != 0)
                {
                    EmitSignal(conn, SniObjectPath, SniInterface, "NewToolTip");
                }

                if (Interlocked.Exchange(ref _menuDirty, 0) != 0)
                {
                    uint rev;
                    lock (_stateLock)
                    {
                        rev = _menuRevision;
                    }

                    EmitMenuLayoutUpdated(conn, rev);
                }

                if (LibDbusBindings.ConnectionReadWriteDispatch(conn, 100) == 0)
                {
                    break;
                }
            }
        }
        finally
        {
            fixed (byte* sniPtr = sniPathBytes)
            fixed (byte* menuPtr = menuPathBytes)
            {
                _ = LibDbusBindings.ConnectionUnregisterObjectPath(conn, sniPtr);
                _ = LibDbusBindings.ConnectionUnregisterObjectPath(conn, menuPtr);
            }

            LibDbusBindings.ConnectionFlush(conn);
            LibDbusBindings.ConnectionClose(conn);
            LibDbusBindings.ConnectionUnref(conn);
            LibDbusBindings.ErrorFree(&error);
        }
    }

    /// <summary>Registers <paramref name="serviceName"/> with <c>org.kde.StatusNotifierWatcher</c>.</summary>
    /// <param name="conn">Active private D-Bus connection.</param>
    /// <param name="serviceName">Well-known SNI service name.</param>
    private static void RegisterWithWatcher(nint conn, string serviceName)
    {
        byte[] dest = DbusMessageWriter.ToUtf8NullTerminated("org.kde.StatusNotifierWatcher");
        byte[] path = DbusMessageWriter.ToUtf8NullTerminated("/StatusNotifierWatcher");
        byte[] iface = DbusMessageWriter.ToUtf8NullTerminated("org.kde.StatusNotifierWatcher");
        byte[] member = DbusMessageWriter.ToUtf8NullTerminated("RegisterStatusNotifierItem");

        nint call;
        fixed (byte* d = dest)
        fixed (byte* p = path)
        fixed (byte* i = iface)
        fixed (byte* m = member)
        {
            call = LibDbusBindings.MessageNewMethodCall(d, p, i, m);
        }

        if (call == 0)
        {
            return;
        }

        try
        {
            LibDbusBindings.DBusMessageIterBuffer iter = default;
            LibDbusBindings.MessageIterInitAppend(call, &iter);
            DbusMessageWriter.AppendString(&iter, serviceName);

            LibDbusBindings.DBusErrorBuffer err = default;
            LibDbusBindings.ErrorInit(&err);
            nint reply = LibDbusBindings.ConnectionSendWithReplyAndBlock(conn, call, 2000, &err);
            if (reply != 0)
            {
                LibDbusBindings.MessageUnref(reply);
            }

            LibDbusBindings.ErrorFree(&err);
        }
        finally
        {
            LibDbusBindings.MessageUnref(call);
        }
    }

    /// <summary>Emits a parameterless D-Bus signal.</summary>
    /// <param name="conn">Active D-Bus connection.</param>
    /// <param name="path">Source object path.</param>
    /// <param name="iface">D-Bus interface name.</param>
    /// <param name="member">Signal name.</param>
    private static void EmitSignal(nint conn, string path, string iface, string member)
    {
        byte[] pBytes = DbusMessageWriter.ToUtf8NullTerminated(path);
        byte[] iBytes = DbusMessageWriter.ToUtf8NullTerminated(iface);
        byte[] mBytes = DbusMessageWriter.ToUtf8NullTerminated(member);

        nint signal;
        fixed (byte* p = pBytes)
        fixed (byte* i = iBytes)
        fixed (byte* m = mBytes)
        {
            signal = LibDbusBindings.MessageNewSignal(p, i, m);
        }

        if (signal == 0)
        {
            return;
        }

        try
        {
            uint serial = 0;
            _ = LibDbusBindings.ConnectionSend(conn, signal, &serial);
            LibDbusBindings.ConnectionFlush(conn);
        }
        finally
        {
            LibDbusBindings.MessageUnref(signal);
        }
    }

    /// <summary>Emits <c>com.canonical.dbusmenu.LayoutUpdated(revision, 0)</c>.</summary>
    /// <param name="conn">Active D-Bus connection.</param>
    /// <param name="revision">Current menu revision.</param>
    private static void EmitMenuLayoutUpdated(nint conn, uint revision)
    {
        byte[] pBytes = DbusMessageWriter.ToUtf8NullTerminated(MenuObjectPath);
        byte[] iBytes = DbusMessageWriter.ToUtf8NullTerminated(MenuInterface);
        byte[] mBytes = DbusMessageWriter.ToUtf8NullTerminated("LayoutUpdated");

        nint signal;
        fixed (byte* p = pBytes)
        fixed (byte* i = iBytes)
        fixed (byte* m = mBytes)
        {
            signal = LibDbusBindings.MessageNewSignal(p, i, m);
        }

        if (signal == 0)
        {
            return;
        }

        try
        {
            LibDbusBindings.DBusMessageIterBuffer iter = default;
            LibDbusBindings.MessageIterInitAppend(signal, &iter);
            DbusMessageWriter.AppendUInt32(&iter, revision);
            DbusMessageWriter.AppendInt32(&iter, 0);

            uint serial = 0;
            _ = LibDbusBindings.ConnectionSend(conn, signal, &serial);
            LibDbusBindings.ConnectionFlush(conn);
        }
        finally
        {
            LibDbusBindings.MessageUnref(signal);
        }
    }

    /// <summary>Handles D-Bus calls addressed to <c>/StatusNotifierItem</c>.</summary>
    /// <param name="conn">Active D-Bus connection.</param>
    /// <param name="msg">Incoming method call message.</param>
    /// <returns>D-Bus handler result code.</returns>
    private int HandleSniMessage(nint conn, nint msg)
    {
        string iface = DbusMessageWriter.PtrToUtf8String(LibDbusBindings.MessageGetInterface(msg));
        string member = DbusMessageWriter.PtrToUtf8String(LibDbusBindings.MessageGetMember(msg));

        if (string.Equals(iface, IntrospectableInterface, StringComparison.Ordinal)
            && string.Equals(member, "Introspect", StringComparison.Ordinal))
        {
            SendStringReply(conn, msg, SniIntrospectionXml);
            return LibDbusBindings.HandlerResultHandled;
        }

        if (string.Equals(iface, PropertiesInterface, StringComparison.Ordinal))
        {
            if (string.Equals(member, "Get", StringComparison.Ordinal))
            {
                HandleSniPropertyGet(conn, msg);
                return LibDbusBindings.HandlerResultHandled;
            }

            if (string.Equals(member, "GetAll", StringComparison.Ordinal))
            {
                HandleSniPropertyGetAll(conn, msg);
                return LibDbusBindings.HandlerResultHandled;
            }
        }

        if (string.Equals(iface, SniInterface, StringComparison.Ordinal))
        {
            if (string.Equals(member, "Activate", StringComparison.Ordinal)
                || string.Equals(member, "SecondaryActivate", StringComparison.Ordinal))
            {
                SendEmptyReply(conn, msg);
                _ = Task.Run(_onActivate);
                return LibDbusBindings.HandlerResultHandled;
            }

            if (string.Equals(member, "Scroll", StringComparison.Ordinal))
            {
                SendEmptyReply(conn, msg);
                return LibDbusBindings.HandlerResultHandled;
            }
        }

        return LibDbusBindings.HandlerResultNotYetHandled;
    }

    /// <summary>Replies to <c>org.freedesktop.DBus.Properties.Get</c> for <c>org.kde.StatusNotifierItem</c>.</summary>
    /// <param name="conn">Active D-Bus connection.</param>
    /// <param name="msg">Incoming <c>Get</c> message.</param>
    private void HandleSniPropertyGet(nint conn, nint msg)
    {
        LibDbusBindings.DBusMessageIterBuffer read = default;
        if (LibDbusBindings.MessageIterInit(msg, &read) == 0)
        {
            SendErrorReply(conn, msg, "org.freedesktop.DBus.Error.InvalidArgs", "Missing property arguments.");
            return;
        }

        _ = DbusMessageWriter.ReadString(&read);
        if (LibDbusBindings.MessageIterNext(&read) == 0)
        {
            SendErrorReply(conn, msg, "org.freedesktop.DBus.Error.InvalidArgs", "Missing property name.");
            return;
        }

        string propName = DbusMessageWriter.ReadString(&read) ?? string.Empty;
        string tipTitle;
        string tipBody;
        lock (_stateLock)
        {
            tipTitle = _tooltipTitle;
            tipBody = _tooltipBody;
        }

        nint reply = LibDbusBindings.MessageNewMethodReturn(msg);
        if (reply == 0)
        {
            return;
        }

        try
        {
            LibDbusBindings.DBusMessageIterBuffer iter = default;
            LibDbusBindings.MessageIterInitAppend(reply, &iter);

            switch (propName)
            {
                case "Category":
                    DbusMessageWriter.AppendVariantString(&iter, "ApplicationStatus");
                    break;
                case "Id":
                    DbusMessageWriter.AppendVariantString(&iter, TrayIconName);
                    break;
                case "Title":
                    DbusMessageWriter.AppendVariantString(&iter, "WirePull");
                    break;
                case "Status":
                    DbusMessageWriter.AppendVariantString(&iter, "Active");
                    break;
                case "WindowId":
                    DbusMessageWriter.AppendVariantUInt32(&iter, 0);
                    break;
                case "IconName":
                    DbusMessageWriter.AppendVariantString(&iter, TrayIconName);
                    break;
                case "IconThemePath":
                case "AttentionIconName":
                case "OverlayIconName":
                    DbusMessageWriter.AppendVariantString(&iter, string.Empty);
                    break;
                case "ItemIsMenu":
                    DbusMessageWriter.AppendVariantBoolean(&iter, false);
                    break;
                case "Menu":
                    DbusMessageWriter.AppendVariantString(&iter, MenuObjectPath, isObjectPath: true);
                    break;
                case "ToolTip":
                    DbusMessageWriter.AppendVariantToolTip(&iter, TrayIconName, tipTitle, tipBody);
                    break;
                default:
                    SendErrorReply(conn, msg, "org.freedesktop.DBus.Error.UnknownProperty", $"Unknown property '{propName}'.");
                    return;
            }

            SendAndFlush(conn, reply);
        }
        finally
        {
            LibDbusBindings.MessageUnref(reply);
        }
    }

    /// <summary>Replies to <c>org.freedesktop.DBus.Properties.GetAll</c> for <c>org.kde.StatusNotifierItem</c>.</summary>
    /// <param name="conn">Active D-Bus connection.</param>
    /// <param name="msg">Incoming <c>GetAll</c> message.</param>
    private void HandleSniPropertyGetAll(nint conn, nint msg)
    {
        string tipTitle;
        string tipBody;
        lock (_stateLock)
        {
            tipTitle = _tooltipTitle;
            tipBody = _tooltipBody;
        }

        nint reply = LibDbusBindings.MessageNewMethodReturn(msg);
        if (reply == 0)
        {
            return;
        }

        try
        {
            LibDbusBindings.DBusMessageIterBuffer iter = default;
            LibDbusBindings.MessageIterInitAppend(reply, &iter);

            byte[] dictSig = DbusMessageWriter.ToUtf8NullTerminated("{sv}");
            fixed (byte* sigPtr = dictSig)
            {
                LibDbusBindings.DBusMessageIterBuffer dict = default;
                _ = LibDbusBindings.MessageIterOpenContainer(&iter, LibDbusBindings.TypeArray, sigPtr, &dict);

                DbusMessageWriter.AppendDictString(&dict, "Category", "ApplicationStatus");
                DbusMessageWriter.AppendDictString(&dict, "Id", TrayIconName);
                DbusMessageWriter.AppendDictString(&dict, "Title", "WirePull");
                DbusMessageWriter.AppendDictString(&dict, "Status", "Active");
                DbusMessageWriter.AppendDictUInt32(&dict, "WindowId", 0);
                DbusMessageWriter.AppendDictString(&dict, "IconName", TrayIconName);
                DbusMessageWriter.AppendDictString(&dict, "IconThemePath", string.Empty);
                DbusMessageWriter.AppendDictString(&dict, "AttentionIconName", string.Empty);
                DbusMessageWriter.AppendDictString(&dict, "OverlayIconName", string.Empty);
                DbusMessageWriter.AppendDictBoolean(&dict, "ItemIsMenu", false);
                DbusMessageWriter.AppendDictString(&dict, "Menu", MenuObjectPath, isObjectPath: true);
                DbusMessageWriter.AppendDictToolTip(&dict, "ToolTip", TrayIconName, tipTitle, tipBody);

                _ = LibDbusBindings.MessageIterCloseContainer(&iter, &dict);
            }

            SendAndFlush(conn, reply);
        }
        finally
        {
            LibDbusBindings.MessageUnref(reply);
        }
    }

    /// <summary>Handles D-Bus calls addressed to <c>/MenuBar</c> (<c>com.canonical.dbusmenu</c>).</summary>
    /// <param name="conn">Active D-Bus connection.</param>
    /// <param name="msg">Incoming method call message.</param>
    /// <returns>D-Bus handler result code.</returns>
    private int HandleMenuMessage(nint conn, nint msg)
    {
        string iface = DbusMessageWriter.PtrToUtf8String(LibDbusBindings.MessageGetInterface(msg));
        string member = DbusMessageWriter.PtrToUtf8String(LibDbusBindings.MessageGetMember(msg));

        if (string.Equals(iface, IntrospectableInterface, StringComparison.Ordinal)
            && string.Equals(member, "Introspect", StringComparison.Ordinal))
        {
            SendStringReply(conn, msg, MenuIntrospectionXml);
            return LibDbusBindings.HandlerResultHandled;
        }

        if (string.Equals(iface, PropertiesInterface, StringComparison.Ordinal))
        {
            if (string.Equals(member, "Get", StringComparison.Ordinal))
            {
                HandleMenuPropertyGet(conn, msg);
                return LibDbusBindings.HandlerResultHandled;
            }

            if (string.Equals(member, "GetAll", StringComparison.Ordinal))
            {
                HandleMenuPropertyGetAll(conn, msg);
                return LibDbusBindings.HandlerResultHandled;
            }
        }

        if (string.Equals(iface, MenuInterface, StringComparison.Ordinal))
        {
            if (string.Equals(member, "GetLayout", StringComparison.Ordinal))
            {
                HandleMenuGetLayout(conn, msg);
                return LibDbusBindings.HandlerResultHandled;
            }

            if (string.Equals(member, "GetGroupProperties", StringComparison.Ordinal))
            {
                HandleMenuGetGroupProperties(conn, msg);
                return LibDbusBindings.HandlerResultHandled;
            }

            if (string.Equals(member, "AboutToShow", StringComparison.Ordinal))
            {
                nint reply = LibDbusBindings.MessageNewMethodReturn(msg);
                if (reply != 0)
                {
                    try
                    {
                        LibDbusBindings.DBusMessageIterBuffer iter = default;
                        LibDbusBindings.MessageIterInitAppend(reply, &iter);
                        DbusMessageWriter.AppendBoolean(&iter, false);
                        SendAndFlush(conn, reply);
                    }
                    finally
                    {
                        LibDbusBindings.MessageUnref(reply);
                    }
                }

                return LibDbusBindings.HandlerResultHandled;
            }

            if (string.Equals(member, "Event", StringComparison.Ordinal))
            {
                HandleMenuEvent(conn, msg);
                return LibDbusBindings.HandlerResultHandled;
            }
        }

        return LibDbusBindings.HandlerResultNotYetHandled;
    }

    /// <summary>Replies to <c>Properties.Get</c> for <c>com.canonical.dbusmenu</c>.</summary>
    /// <param name="conn">Active D-Bus connection.</param>
    /// <param name="msg">Incoming <c>Get</c> message.</param>
    private static void HandleMenuPropertyGet(nint conn, nint msg)
    {
        LibDbusBindings.DBusMessageIterBuffer read = default;
        if (LibDbusBindings.MessageIterInit(msg, &read) == 0 || LibDbusBindings.MessageIterNext(&read) == 0)
        {
            SendErrorReply(conn, msg, "org.freedesktop.DBus.Error.InvalidArgs", "Missing menu property name.");
            return;
        }

        string propName = DbusMessageWriter.ReadString(&read) ?? string.Empty;
        nint reply = LibDbusBindings.MessageNewMethodReturn(msg);
        if (reply == 0)
        {
            return;
        }

        try
        {
            LibDbusBindings.DBusMessageIterBuffer iter = default;
            LibDbusBindings.MessageIterInitAppend(reply, &iter);

            switch (propName)
            {
                case "Version":
                    DbusMessageWriter.AppendVariantUInt32(&iter, 3);
                    break;
                case "Status":
                    DbusMessageWriter.AppendVariantString(&iter, "normal");
                    break;
                case "TextDirection":
                    DbusMessageWriter.AppendVariantString(&iter, "ltr");
                    break;
                default:
                    SendErrorReply(conn, msg, "org.freedesktop.DBus.Error.UnknownProperty", $"Unknown menu property '{propName}'.");
                    return;
            }

            SendAndFlush(conn, reply);
        }
        finally
        {
            LibDbusBindings.MessageUnref(reply);
        }
    }

    /// <summary>Replies to <c>Properties.GetAll</c> for <c>com.canonical.dbusmenu</c>.</summary>
    /// <param name="conn">Active D-Bus connection.</param>
    /// <param name="msg">Incoming <c>GetAll</c> message.</param>
    private static void HandleMenuPropertyGetAll(nint conn, nint msg)
    {
        nint reply = LibDbusBindings.MessageNewMethodReturn(msg);
        if (reply == 0)
        {
            return;
        }

        try
        {
            LibDbusBindings.DBusMessageIterBuffer iter = default;
            LibDbusBindings.MessageIterInitAppend(reply, &iter);

            byte[] dictSig = DbusMessageWriter.ToUtf8NullTerminated("{sv}");
            fixed (byte* sigPtr = dictSig)
            {
                LibDbusBindings.DBusMessageIterBuffer dict = default;
                _ = LibDbusBindings.MessageIterOpenContainer(&iter, LibDbusBindings.TypeArray, sigPtr, &dict);
                DbusMessageWriter.AppendDictUInt32(&dict, "Version", 3);
                DbusMessageWriter.AppendDictString(&dict, "Status", "normal");
                DbusMessageWriter.AppendDictString(&dict, "TextDirection", "ltr");
                _ = LibDbusBindings.MessageIterCloseContainer(&iter, &dict);
            }

            SendAndFlush(conn, reply);
        }
        finally
        {
            LibDbusBindings.MessageUnref(reply);
        }
    }

    /// <summary>Replies to <c>com.canonical.dbusmenu.GetLayout</c> with the WirePull context menu tree.</summary>
    /// <param name="conn">Active D-Bus connection.</param>
    /// <param name="msg">Incoming <c>GetLayout</c> call.</param>
    private void HandleMenuGetLayout(nint conn, nint msg)
    {
        uint revision;
        bool hasActive;
        bool hasPaused;
        lock (_stateLock)
        {
            revision = _menuRevision;
            hasActive = _hasActive;
            hasPaused = _hasPaused;
        }

        nint reply = LibDbusBindings.MessageNewMethodReturn(msg);
        if (reply == 0)
        {
            return;
        }

        try
        {
            LibDbusBindings.DBusMessageIterBuffer iter = default;
            LibDbusBindings.MessageIterInitAppend(reply, &iter);
            DbusMessageWriter.AppendUInt32(&iter, revision);

            byte[] dictSig = DbusMessageWriter.ToUtf8NullTerminated("{sv}");
            byte[] varSig = DbusMessageWriter.ToUtf8NullTerminated("v");
            byte[] itemTupleSig = DbusMessageWriter.ToUtf8NullTerminated("(ia{sv}av)");

            fixed (byte* dictPtr = dictSig)
            fixed (byte* varPtr = varSig)
            fixed (byte* itemSigPtr = itemTupleSig)
            {
                LibDbusBindings.DBusMessageIterBuffer root = default;
                _ = LibDbusBindings.MessageIterOpenContainer(&iter, LibDbusBindings.TypeStruct, null, &root);
                DbusMessageWriter.AppendInt32(&root, 0);

                LibDbusBindings.DBusMessageIterBuffer rootProps = default;
                _ = LibDbusBindings.MessageIterOpenContainer(&root, LibDbusBindings.TypeArray, dictPtr, &rootProps);
                DbusMessageWriter.AppendDictString(&rootProps, "children-display", "submenu");
                _ = LibDbusBindings.MessageIterCloseContainer(&root, &rootProps);

                LibDbusBindings.DBusMessageIterBuffer children = default;
                _ = LibDbusBindings.MessageIterOpenContainer(&root, LibDbusBindings.TypeArray, varPtr, &children);

                AppendMenuLeaf(&children, itemSigPtr, dictPtr, varPtr, 1, "Open WirePull", enabled: true, isSeparator: false);
                AppendMenuLeaf(&children, itemSigPtr, dictPtr, varPtr, 2, string.Empty, enabled: true, isSeparator: true);
                AppendMenuLeaf(&children, itemSigPtr, dictPtr, varPtr, 3, "Pause All", enabled: hasActive, isSeparator: false);
                AppendMenuLeaf(&children, itemSigPtr, dictPtr, varPtr, 4, "Resume All", enabled: hasPaused, isSeparator: false);
                AppendMenuLeaf(&children, itemSigPtr, dictPtr, varPtr, 5, string.Empty, enabled: true, isSeparator: true);
                AppendMenuLeaf(&children, itemSigPtr, dictPtr, varPtr, 6, "Quit WirePull", enabled: true, isSeparator: false);

                _ = LibDbusBindings.MessageIterCloseContainer(&root, &children);
                _ = LibDbusBindings.MessageIterCloseContainer(&iter, &root);
            }

            SendAndFlush(conn, reply);
        }
        finally
        {
            LibDbusBindings.MessageUnref(reply);
        }
    }

    /// <summary>Replies to <c>com.canonical.dbusmenu.GetGroupProperties</c> with an empty property list.</summary>
    /// <param name="conn">Active D-Bus connection.</param>
    /// <param name="msg">Incoming call.</param>
    private static void HandleMenuGetGroupProperties(nint conn, nint msg)
    {
        nint reply = LibDbusBindings.MessageNewMethodReturn(msg);
        if (reply == 0)
        {
            return;
        }

        try
        {
            LibDbusBindings.DBusMessageIterBuffer iter = default;
            LibDbusBindings.MessageIterInitAppend(reply, &iter);

            byte[] sig = DbusMessageWriter.ToUtf8NullTerminated("(ia{sv})");
            fixed (byte* sigPtr = sig)
            {
                LibDbusBindings.DBusMessageIterBuffer arr = default;
                _ = LibDbusBindings.MessageIterOpenContainer(&iter, LibDbusBindings.TypeArray, sigPtr, &arr);
                _ = LibDbusBindings.MessageIterCloseContainer(&iter, &arr);
            }

            SendAndFlush(conn, reply);
        }
        finally
        {
            LibDbusBindings.MessageUnref(reply);
        }
    }

    /// <summary>Handles <c>com.canonical.dbusmenu.Event</c> clicks from the Plasma tray menu.</summary>
    /// <param name="conn">Active D-Bus connection.</param>
    /// <param name="msg">Incoming <c>Event</c> call.</param>
    private void HandleMenuEvent(nint conn, nint msg)
    {
        int itemId = 0;
        string eventId = string.Empty;

        LibDbusBindings.DBusMessageIterBuffer read = default;
        if (LibDbusBindings.MessageIterInit(msg, &read) != 0 && DbusMessageWriter.TryReadInt32(&read, out itemId))
        {
            if (LibDbusBindings.MessageIterNext(&read) != 0)
            {
                eventId = DbusMessageWriter.ReadString(&read) ?? string.Empty;
            }
        }

        SendEmptyReply(conn, msg);

        if (!string.Equals(eventId, "clicked", StringComparison.Ordinal))
        {
            return;
        }

        Action? action = itemId switch
        {
            1 => _onOpenManager,
            3 => _onPauseAll,
            4 => _onResumeAll,
            6 => _onQuit,
            _ => null,
        };

        if (action is not null)
        {
            _ = Task.Run(action);
        }
    }

    /// <summary>Appends a single DBusMenu child variant node <c>(ia{sv}av)</c>.</summary>
    /// <param name="childrenArray">Open <c>av</c> iterator on parent node.</param>
    /// <param name="itemSigPtr">Null-terminated <c>"(ia{sv}av)"</c> signature.</param>
    /// <param name="dictPtr">Null-terminated <c>"{sv}"</c> signature.</param>
    /// <param name="varPtr">Null-terminated <c>"v"</c> signature.</param>
    /// <param name="id">Menu item identifier.</param>
    /// <param name="label">Display label.</param>
    /// <param name="enabled">Whether the item is clickable.</param>
    /// <param name="isSeparator"><see langword="true"/> for a separator line.</param>
    private static void AppendMenuLeaf(
        LibDbusBindings.DBusMessageIterBuffer* childrenArray,
        byte* itemSigPtr,
        byte* dictPtr,
        byte* varPtr,
        int id,
        string label,
        bool enabled,
        bool isSeparator)
    {
        LibDbusBindings.DBusMessageIterBuffer wrapper = default;
        _ = LibDbusBindings.MessageIterOpenContainer(childrenArray, LibDbusBindings.TypeVariant, itemSigPtr, &wrapper);

        LibDbusBindings.DBusMessageIterBuffer node = default;
        _ = LibDbusBindings.MessageIterOpenContainer(&wrapper, LibDbusBindings.TypeStruct, null, &node);
        DbusMessageWriter.AppendInt32(&node, id);

        LibDbusBindings.DBusMessageIterBuffer props = default;
        _ = LibDbusBindings.MessageIterOpenContainer(&node, LibDbusBindings.TypeArray, dictPtr, &props);
        if (isSeparator)
        {
            DbusMessageWriter.AppendDictString(&props, "type", "separator");
        }
        else
        {
            DbusMessageWriter.AppendDictString(&props, "label", label);
            DbusMessageWriter.AppendDictBoolean(&props, "enabled", enabled);
            DbusMessageWriter.AppendDictBoolean(&props, "visible", true);
        }

        _ = LibDbusBindings.MessageIterCloseContainer(&node, &props);

        LibDbusBindings.DBusMessageIterBuffer emptyChildren = default;
        _ = LibDbusBindings.MessageIterOpenContainer(&node, LibDbusBindings.TypeArray, varPtr, &emptyChildren);
        _ = LibDbusBindings.MessageIterCloseContainer(&node, &emptyChildren);

        _ = LibDbusBindings.MessageIterCloseContainer(&wrapper, &node);
        _ = LibDbusBindings.MessageIterCloseContainer(childrenArray, &wrapper);
    }

    /// <summary>Sends a reply containing a single UTF-8 string.</summary>
    /// <param name="conn">Active D-Bus connection.</param>
    /// <param name="msg">Request message.</param>
    /// <param name="value">Reply string.</param>
    private static void SendStringReply(nint conn, nint msg, string value)
    {
        nint reply = LibDbusBindings.MessageNewMethodReturn(msg);
        if (reply == 0)
        {
            return;
        }

        try
        {
            LibDbusBindings.DBusMessageIterBuffer iter = default;
            LibDbusBindings.MessageIterInitAppend(reply, &iter);
            DbusMessageWriter.AppendString(&iter, value);
            SendAndFlush(conn, reply);
        }
        finally
        {
            LibDbusBindings.MessageUnref(reply);
        }
    }

    /// <summary>Sends an empty method return reply.</summary>
    /// <param name="conn">Active D-Bus connection.</param>
    /// <param name="msg">Request message.</param>
    private static void SendEmptyReply(nint conn, nint msg)
    {
        nint reply = LibDbusBindings.MessageNewMethodReturn(msg);
        if (reply == 0)
        {
            return;
        }

        try
        {
            SendAndFlush(conn, reply);
        }
        finally
        {
            LibDbusBindings.MessageUnref(reply);
        }
    }

    /// <summary>Sends a D-Bus error reply.</summary>
    /// <param name="conn">Active D-Bus connection.</param>
    /// <param name="msg">Request message.</param>
    /// <param name="errorName">D-Bus error name.</param>
    /// <param name="errorMessage">Human-readable error message.</param>
    private static void SendErrorReply(nint conn, nint msg, string errorName, string errorMessage)
    {
        byte[] nameBytes = DbusMessageWriter.ToUtf8NullTerminated(errorName);
        byte[] msgBytes = DbusMessageWriter.ToUtf8NullTerminated(errorMessage);
        nint reply;
        fixed (byte* n = nameBytes)
        fixed (byte* m = msgBytes)
        {
            reply = LibDbusBindings.MessageNewError(msg, n, m);
        }

        if (reply == 0)
        {
            return;
        }

        try
        {
            SendAndFlush(conn, reply);
        }
        finally
        {
            LibDbusBindings.MessageUnref(reply);
        }
    }

    /// <summary>Sends and flushes a D-Bus reply message.</summary>
    /// <param name="conn">Active D-Bus connection.</param>
    /// <param name="reply">Reply message handle.</param>
    private static void SendAndFlush(nint conn, nint reply)
    {
        uint serial = 0;
        _ = LibDbusBindings.ConnectionSend(conn, reply, &serial);
        LibDbusBindings.ConnectionFlush(conn);
    }
}
