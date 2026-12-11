using System;
using System.Runtime.InteropServices;

namespace BSCalendar.DesktopWidget.Interop;

/// <summary>
/// Locates the primary taskbar (Shell_TrayWnd) so the taskbar date strip can
/// dock next to the shell Widgets button. Windows 11 exposes no API for
/// third-party content inside the Widgets button itself (its weather text
/// is shell-owned), so the strip is a small topmost window placed in the
/// free taskbar space immediately right of that button — the approach used
/// by taskbar-widget apps generally. Queried fresh on every placement, so
/// Explorer restarts and taskbar moves are picked up automatically.
/// </summary>
internal static class TaskbarPosition
{
    /// <summary>
    /// Physical-pixel placement for a strip docked right of the Widgets
    /// button. For a horizontal bar, <paramref name="anchorBottom"/> is the
    /// tray's bottom edge (the caller bottom-anchors using the window's
    /// ACTUAL post-resize height, which the presenter may clamp);
    /// <paramref name="yOrBottom"/> is unused. For a vertical bar it is the
    /// strip's Y. Returns false when no tray window is found.
    /// </summary>
    public static bool TryGetStripPlacement(out int x, out int yOrBottom, out int width, out int height, out bool anchorBottom)
    {
        x = yOrBottom = width = height = 0;
        anchorBottom = false;
        IntPtr tray = FindWindow("Shell_TrayWnd", null);
        if (tray == IntPtr.Zero) return false;
        if (!GetWindowRect(tray, out RECT rect)) return false;

        double scale = GetDpiForWindow(tray) / 96.0;
        if (scale <= 0) scale = 1.0;

        int trayW = rect.Right - rect.Left;
        int trayH = rect.Bottom - rect.Top;
        width = Math.Max(1, (int)(210 * scale));
        height = Math.Max(1, trayH - (int)(8 * scale));

        if (trayW >= trayH)
        {
            // Horizontal bar: widgets button occupies the left edge
            // (~160 DIP incl. weather text); strip sits right after it.
            x = rect.Left + (int)(170 * scale);
            yOrBottom = rect.Bottom;
            anchorBottom = true;
        }
        else
        {
            // Vertical bar (side-docked taskbars): degrade to a strip at
            // the top of the bar spanning its width.
            width = Math.Max(1, trayW - (int)(8 * scale));
            height = Math.Max(1, (int)(28 * scale));
            x = rect.Left + (int)(4 * scale);
            yOrBottom = rect.Top + (int)(40 * scale);
        }
        return true;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct RECT
    {
        public int Left, Top, Right, Bottom;
    }

    [DllImport("user32.dll", CharSet = CharSet.Unicode)]
    private static extern IntPtr FindWindow(string? lpClassName, string? lpWindowName);

    [DllImport("user32.dll")]
    private static extern bool GetWindowRect(IntPtr hWnd, out RECT lpRect);

    [DllImport("user32.dll")]
    private static extern uint GetDpiForWindow(IntPtr hwnd);
}
