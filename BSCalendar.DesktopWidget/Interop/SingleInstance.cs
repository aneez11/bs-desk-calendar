using System;
using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Threading;

namespace BSCalendar.DesktopWidget.Interop;

/// <summary>
/// Single-instance enforcement for the widget app (packaged AND unpackaged
/// launches share the session-scoped named mutex, so a packaged launch
/// while the unpackaged exe runs — or vice versa — is also a duplicate).
/// The surviving instance roots the mutex for the process lifetime; a
/// duplicate activates the existing instance's window and exits.
/// </summary>
internal static class SingleInstance
{
    private const string MutexName = @"Local\BSCalendar.DesktopWidget.SingleInstance";

    /// <summary>
    /// Try to become the one instance. Returns the rooted mutex when this
    /// process won (keep it referenced until exit), or null when another
    /// instance is already running.
    /// </summary>
    public static Mutex? TryAcquire()
    {
        try
        {
            var mutex = new Mutex(initiallyOwned: false, MutexName, out bool createdNew);
            if (createdNew) return mutex;
            mutex.Dispose();
            return null;
        }
        catch (UnauthorizedAccessException)
        {
            // Mutex exists but was created under a different security
            // context — another instance is running all the same.
            return null;
        }
    }

    /// <summary>Bring the existing instance's main window to the foreground.</summary>
    public static void ActivateExistingInstance()
    {
        try
        {
            int ownId = Environment.ProcessId;
            foreach (var process in Process.GetProcessesByName("BSCalendar.DesktopWidget"))
            {
                if (process.Id == ownId) continue;
                var hwnd = process.MainWindowHandle;
                if (hwnd == IntPtr.Zero) continue;
                if (IsIconic(hwnd)) ShowWindow(hwnd, SW_RESTORE);
                BringWindowToTop(hwnd);
                SetForegroundWindow(hwnd);
                return;
            }
        }
        catch (Exception ex)
        {
            AppLog.Error("SingleInstance.ActivateExistingInstance failed", ex);
        }
    }

    private const int SW_RESTORE = 9;

    [DllImport("user32.dll")]
    private static extern bool SetForegroundWindow(IntPtr hWnd);

    [DllImport("user32.dll")]
    private static extern bool BringWindowToTop(IntPtr hWnd);

    [DllImport("user32.dll")]
    private static extern bool ShowWindow(IntPtr hWnd, int nCmdShow);

    [DllImport("user32.dll")]
    private static extern bool IsIconic(IntPtr hWnd);
}
