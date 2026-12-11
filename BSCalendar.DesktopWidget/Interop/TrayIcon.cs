using System;
using System.IO;
using System.Runtime.InteropServices;

namespace BSCalendar.DesktopWidget.Interop;

/// <summary>
/// System-tray icon via Win32 <c>Shell_NotifyIcon</c> on a message-only
/// hidden window (all P/Invoke confined to Interop/, per AGENTS.md).
/// Double-click restores the widget; right-click raises the context-menu
/// callback. The window handle is passed to Shell_NotifyIcon with a
/// custom callback message; WinUI's message pump dispatches it like any
/// other window message.
/// </summary>
internal sealed class TrayIcon : IDisposable
{
    private const uint NIM_ADD = 0x00000000;
    private const uint NIM_MODIFY = 0x00000001;
    private const uint NIM_DELETE = 0x00000002;
    private const uint NIF_MESSAGE = 0x00000001;
    private const uint NIF_ICON = 0x00000002;
    private const uint NIF_TIP = 0x00000004;
    private const uint WM_TRAYICON = 0x8001; // WM_USER + 1
    private const uint WM_LBUTTONDBLCLK = 0x0203;
    private const uint WM_RBUTTONUP = 0x0205;
    private const uint WM_DESTROY = 0x0002;

    private static readonly IntPtr HWND_MESSAGE = new(-3);

    private readonly Action _onRestore;
    private readonly Action _onContextMenu;
    private readonly WndProcDelegate _wndProc; // rooted: must outlive the window
    private IntPtr _hwnd;
    private IntPtr _icon;      // loaded tray.ico handle (owned; stock icon when zero)
    private string _tipText = "BS Calendar — Bikram Sambat widget";
    private bool _isAdded;
    private bool _disposed;

    private delegate IntPtr WndProcDelegate(IntPtr hwnd, uint msg, IntPtr wParam, IntPtr lParam);

    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    private struct NotifyIconData
    {
        public uint CbSize;
        public IntPtr HWnd;
        public uint UId;
        public uint UFlags;
        public uint UCallbackMessage;
        public IntPtr HIcon;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 128)] public string SzTip;
        public uint DwState;
        public uint DwStateMask;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 256)] public string SzInfo;
        public uint UVersion;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 64)] public string SzInfoTitle;
        public uint DwInfoFlags;
        public Guid GuidItem;
        public IntPtr HBalloonIcon;
    }

    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    private struct WndClassEx
    {
        public uint CbSize;
        public uint Style;
        public IntPtr LpfnWndProc;
        public int CbClsExtra;
        public int CbWndExtra;
        public IntPtr HInstance;
        public IntPtr HIcon;
        public IntPtr HCursor;
        public IntPtr HbrBackground;
        [MarshalAs(UnmanagedType.LPWStr)] public string? LpszMenuName;
        [MarshalAs(UnmanagedType.LPWStr)] public string LpszClassName;
        public IntPtr HIconSm;
    }

    [DllImport("shell32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
    private static extern bool Shell_NotifyIcon(uint dwMessage, ref NotifyIconData pnid);

    [DllImport("user32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
    private static extern ushort RegisterClassEx(ref WndClassEx lpWndClass);

    [DllImport("user32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
    private static extern IntPtr CreateWindowEx(uint dwExStyle, string lpClassName, string lpWindowName,
        uint dwStyle, int x, int y, int nWidth, int nHeight, IntPtr hWndParent, IntPtr hMenu, IntPtr hInstance, IntPtr lpParam);

    [DllImport("user32.dll", SetLastError = true)]
    private static extern bool DestroyWindow(IntPtr hWnd);

    [DllImport("user32.dll", CharSet = CharSet.Unicode)]
    private static extern IntPtr DefWindowProc(IntPtr hWnd, uint msg, IntPtr wParam, IntPtr lParam);

    [DllImport("user32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
    private static extern IntPtr LoadIcon(IntPtr hInstance, string lpIconName);

    private const uint IMAGE_ICON = 1;
    private const uint LR_LOADFROMFILE = 0x00000010;

    [DllImport("user32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
    private static extern IntPtr LoadImage(IntPtr hInst, string lpszName, uint uType,
        int cxDesired, int cyDesired, uint fuLoad);

    [DllImport("user32.dll", SetLastError = true)]
    private static extern bool DestroyIcon(IntPtr hIcon);

    /// <summary>
    /// The app's own Assets\tray.ico (present unpackaged and packaged, same
    /// relative layout), falling back to the stock application icon.
    /// </summary>
    private IntPtr LoadTrayIcon()
    {
        try
        {
            string path = Path.Combine(AppContext.BaseDirectory, "Assets", "tray.ico");
            if (File.Exists(path))
            {
                var h = LoadImage(IntPtr.Zero, path, IMAGE_ICON, 16, 16, LR_LOADFROMFILE);
                if (h != IntPtr.Zero)
                {
                    _icon = h;
                    return h;
                }
                AppLog.Warn($"TrayIcon: LoadImage(tray.ico) failed ({Marshal.GetLastWin32Error()})");
            }
        }
        catch (Exception ex)
        {
            AppLog.Error("TrayIcon.LoadTrayIcon failed", ex);
        }
        return LoadIcon(IntPtr.Zero, "IDI_APPLICATION");
    }

    [DllImport("kernel32.dll", CharSet = CharSet.Unicode)]
    private static extern IntPtr GetModuleHandle(string? lpModuleName);

    public TrayIcon(Action onRestore, Action onContextMenu)
    {
        _onRestore = onRestore;
        _onContextMenu = onContextMenu;
        _wndProc = HandleMessage;
    }

    /// <summary>Create the hidden window and add the tray icon. Best-effort: failures are logged.</summary>
    public void Show()
    {
        try
        {
            var wc = new WndClassEx
            {
                CbSize = (uint)Marshal.SizeOf<WndClassEx>(),
                LpfnWndProc = Marshal.GetFunctionPointerForDelegate(_wndProc),
                HInstance = GetModuleHandle(null),
                LpszClassName = "BSCalendarTrayWindow",
            };
            RegisterClassEx(ref wc);

            _hwnd = CreateWindowEx(0, "BSCalendarTrayWindow", "BSCalendar Tray", 0,
                0, 0, 0, 0, HWND_MESSAGE, IntPtr.Zero, GetModuleHandle(null), IntPtr.Zero);
            if (_hwnd == IntPtr.Zero)
            {
                AppLog.Warn($"TrayIcon: CreateWindowEx failed ({Marshal.GetLastWin32Error()})");
                return;
            }

            var nid = new NotifyIconData
            {
                CbSize = (uint)Marshal.SizeOf<NotifyIconData>(),
                HWnd = _hwnd,
                UId = 1,
                UFlags = NIF_MESSAGE | NIF_ICON | NIF_TIP,
                UCallbackMessage = WM_TRAYICON,
                HIcon = LoadTrayIcon(),
                SzTip = _tipText,
                SzInfo = "",
                SzInfoTitle = "",
            };
            if (!Shell_NotifyIcon(NIM_ADD, ref nid))
                AppLog.Warn($"TrayIcon: Shell_NotifyIcon(NIM_ADD) failed ({Marshal.GetLastWin32Error()})");
            else
                _isAdded = true;
        }
        catch (Exception ex)
        {
            AppLog.Error("TrayIcon.Show failed", ex);
        }
    }

    /// <summary>
    /// Update the taskbar tray tooltip (the sanctioned Windows 11 taskbar
    /// surface for this app). Safe before Show(): the text is used on add.
    /// </summary>
    public void UpdateTip(string tip)
    {
        _tipText = tip;
        if (!_isAdded || _hwnd == IntPtr.Zero || _disposed) return;
        try
        {
            var nid = new NotifyIconData
            {
                CbSize = (uint)Marshal.SizeOf<NotifyIconData>(),
                HWnd = _hwnd,
                UId = 1,
                UFlags = NIF_TIP,
                SzTip = tip,
                SzInfo = "",
                SzInfoTitle = "",
            };
            if (!Shell_NotifyIcon(NIM_MODIFY, ref nid))
                AppLog.Warn($"TrayIcon: Shell_NotifyIcon(NIM_MODIFY) failed ({Marshal.GetLastWin32Error()})");
        }
        catch (Exception ex)
        {
            AppLog.Error("TrayIcon.UpdateTip failed", ex);
        }
    }

    private IntPtr HandleMessage(IntPtr hwnd, uint msg, IntPtr wParam, IntPtr lParam)
    {
        try
        {
            if (msg == WM_TRAYICON)
            {
                long mouseMsg = lParam.ToInt64() & 0xFFFF;
                if (mouseMsg == WM_LBUTTONDBLCLK) _onRestore();
                else if (mouseMsg == WM_RBUTTONUP) _onContextMenu();
                return IntPtr.Zero;
            }
            if (msg == WM_DESTROY) return IntPtr.Zero;
        }
        catch (Exception ex)
        {
            AppLog.Error("TrayIcon message handler failed", ex);
        }
        return DefWindowProc(hwnd, msg, wParam, lParam);
    }

    public void Dispose()
    {
        if (_disposed) return;
        _disposed = true;
        try
        {
            if (_hwnd != IntPtr.Zero)
            {
                var nid = new NotifyIconData
                {
                    CbSize = (uint)Marshal.SizeOf<NotifyIconData>(),
                    HWnd = _hwnd,
                    UId = 1,
                    SzTip = "",
                    SzInfo = "",
                    SzInfoTitle = "",
                };
                Shell_NotifyIcon(NIM_DELETE, ref nid);
                DestroyWindow(_hwnd);
                _hwnd = IntPtr.Zero;
                if (_icon != IntPtr.Zero)
                {
                    DestroyIcon(_icon);
                    _icon = IntPtr.Zero;
                }
            }
        }
        catch (Exception ex)
        {
            AppLog.Error("TrayIcon.Dispose failed", ex);
        }
    }
}
