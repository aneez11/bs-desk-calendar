using System;
using System.Diagnostics;
using System.IO;
using System.Reflection;

namespace BSCalendar.DesktopWidget.Interop;

/// <summary>
/// Registers the widget to launch at Windows sign-in. Per the plan (Phase 4),
/// this happens on first run rather than at install time, and is best-effort:
/// any failure is swallowed so the widget still launches.
/// </summary>
internal static class StartupRegistration
{
    private static readonly string FlagFile =
        Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            "BSCalendar", "autostart-enabled.txt");

    public static void RegisterOnFirstRun()
    {
        try
        {
            if (File.Exists(FlagFile)) return;

            var startupDir = Environment.GetFolderPath(Environment.SpecialFolder.Startup);
            if (string.IsNullOrEmpty(startupDir)) return;

            var exePath = Process.GetCurrentProcess().MainModule?.FileName;
            if (string.IsNullOrEmpty(exePath)) return;

            var shortcutPath = Path.Combine(startupDir, "BSCalendar Widget.lnk");

            // Late-bound WScript.Shell COM — no compile-time COM reference required.
            var shell = Activator.CreateInstance(Type.GetTypeFromProgID("WScript.Shell")!)!;
            var shortcut = shell.GetType().InvokeMember(
                "CreateShortcut", System.Reflection.BindingFlags.InvokeMethod, null, shell,
                new object[] { shortcutPath });
            shortcut.GetType().InvokeMember("TargetPath", System.Reflection.BindingFlags.SetProperty,
                null, shortcut, new object[] { exePath });
            shortcut.GetType().InvokeMember("Description", System.Reflection.BindingFlags.SetProperty,
                null, shortcut, new object[] { "BSCalendar Desktop Widget" });
            shortcut.GetType().InvokeMember("Save", System.Reflection.BindingFlags.InvokeMethod,
                null, shortcut, null);

            Directory.CreateDirectory(Path.GetDirectoryName(FlagFile)!);
            File.WriteAllText(FlagFile, DateTime.UtcNow.ToString("O"));
        }
        catch
        {
            // Best-effort: ignore startup registration failures.
        }
    }
}
