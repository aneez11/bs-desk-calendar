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

    /// <summary>Retrieve the HWND backing a WinUI 3 <see cref="Window"/>.</summary>
    public static IntPtr GetWindowHandle(Window window) => WindowNative.GetWindowHandle(window);

    /// <summary>Apply rounded window corners via DWM.</summary>
    public static void ApplyRoundedCorners(Window window)
    {
        var hwnd = GetWindowHandle(window);
        int preference = DWMWCP_ROUND;
        _ = DwmSetWindowAttribute(hwnd, DWMWA_WINDOW_CORNER_PREFERENCE, ref preference, sizeof(int));
    }
}
