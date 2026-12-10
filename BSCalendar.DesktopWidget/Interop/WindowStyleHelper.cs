using System;
using System.Runtime.InteropServices;
using Microsoft.UI.Xaml;
using WinRT.Interop;

namespace BSCalendar.DesktopWidget.Interop;

/// <summary>
/// P/Invoke helpers for window chrome that the WinUI 3 <see cref="AppWindow"/>
/// presenter does not directly expose. All native calls are confined here so UI
/// code-behind never scatters <c>DllImport</c> declarations (plan AGENTS.md rule).
/// </summary>
internal static class WindowStyleHelper
{
    // DWM window attribute for rounded corners.
    private const int DWMWA_WINDOW_CORNER_PREFERENCE = 33;

    // DWM_WINDOW_CORNER_PREFERENCE::DWMWCP_ROUND
    private const int DWMWCP_ROUND = 2;

    [DllImport("dwmapi.dll", SetLastError = true)]
    private static extern int DwmSetWindowAttribute(
        IntPtr hwnd, int dwAttribute, ref int pvAttribute, int cbAttribute);

    [StructLayout(LayoutKind.Sequential)]
    private struct NativePoint { public int X; public int Y; }

    [DllImport("user32.dll", SetLastError = true)]
    private static extern bool GetCursorPos(out NativePoint lpPoint);

    /// <summary>Retrieve the HWND backing a WinUI 3 <see cref="Window"/>.</summary>
    public static IntPtr GetWindowHandle(Window window) => WindowNative.GetWindowHandle(window);

    /// <summary>
    /// Physical-pixel screen coordinates of the cursor. Window drag math
    /// must use these (AppWindow.Position is physical pixels); mixing DIP
    /// pointer positions with physical window positions lags the cursor
    /// by the DPI scale factor on scaled displays (audit §6).
    /// </summary>
    public static (int X, int Y) GetCursorScreenPosition()
    {
        if (GetCursorPos(out var p)) return (p.X, p.Y);
        AppLog.Warn($"GetCursorPos failed ({Marshal.GetLastWin32Error()})");
        return (0, 0);
    }

    /// <summary>
    /// Apply rounded window corners via DWM. Call after the window is
    /// activated (a zero/not-yet-displayed HWND silently no-ops) and check
    /// the HRESULT instead of discarding it.
    /// </summary>
    public static void ApplyRoundedCorners(Window window)
    {
        var hwnd = GetWindowHandle(window);
        if (hwnd == IntPtr.Zero)
        {
            AppLog.Warn("ApplyRoundedCorners: zero HWND, skipping");
            return;
        }
        int preference = DWMWCP_ROUND;
        int hr = DwmSetWindowAttribute(hwnd, DWMWA_WINDOW_CORNER_PREFERENCE, ref preference, sizeof(int));
        if (hr != 0) AppLog.Warn($"ApplyRoundedCorners: DwmSetWindowAttribute HRESULT 0x{hr:X8}");
    }
}
