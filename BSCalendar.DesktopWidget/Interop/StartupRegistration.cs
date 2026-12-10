using System;
using System.Diagnostics;
using System.IO;
using System.Threading.Tasks;

namespace BSCalendar.DesktopWidget.Interop;

/// <summary>
/// Registers the widget to launch at Windows sign-in. Per the plan (Phase 4),
/// this happens on first run rather than at install time. Registration is
/// best-effort and runs off the UI thread (late-bound WScript.Shell COM +
/// file I/O): failures are logged via <see cref="AppLog"/> instead of being
/// swallowed. Under MSIX packaging the exe lives under WindowsApps and a
/// Startup-folder shortcut cannot target it reliably, so registration is
/// skipped there (the package's own startup mechanism should be used).
/// </summary>
internal static class StartupRegistration
{
    private static readonly string FlagFile =
        Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            "BSCalendar", "autostart-enabled.txt");

    private static string ShortcutPath =>
        Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Startup), "BSCalendar Widget.lnk");

    /// <summary>Register on first run. Call from a background task, never the UI thread.</summary>
    public static Task RegisterOnFirstRunAsync() => Task.Run(RegisterOnFirstRun);

    public static void RegisterOnFirstRun()
    {
        try
        {
            if (File.Exists(FlagFile)) return;

            var exePath = Process.GetCurrentProcess().MainModule?.FileName;
            if (string.IsNullOrEmpty(exePath)) return;

            if (exePath.Contains("WindowsApps", StringComparison.OrdinalIgnoreCase))
            {
                AppLog.Info("StartupRegistration skipped: running from a packaged (WindowsApps) location.");
                return;
            }

            var startupDir = Environment.GetFolderPath(Environment.SpecialFolder.Startup);
            if (string.IsNullOrEmpty(startupDir)) { AppLog.Warn("StartupRegistration: no Startup folder."); return; }

            // Late-bound WScript.Shell COM — no compile-time COM reference required.
            var shell = Activator.CreateInstance(Type.GetTypeFromProgID("WScript.Shell")!)!;
            var shortcut = shell.GetType().InvokeMember(
                "CreateShortcut", System.Reflection.BindingFlags.InvokeMethod, null, shell,
                new object[] { ShortcutPath });
            shortcut!.GetType().InvokeMember("TargetPath", System.Reflection.BindingFlags.SetProperty,
                null, shortcut, new object[] { exePath });
            shortcut.GetType().InvokeMember("Description", System.Reflection.BindingFlags.SetProperty,
                null, shortcut, new object[] { "BSCalendar Desktop Widget" });
            shortcut.GetType().InvokeMember("Save", System.Reflection.BindingFlags.InvokeMethod,
                null, shortcut, null);

            Directory.CreateDirectory(Path.GetDirectoryName(FlagFile)!);
            File.WriteAllText(FlagFile, DateTime.UtcNow.ToString("O"));
            AppLog.Info($"Startup shortcut registered: {ShortcutPath}");
        }
        catch (Exception ex)
        {
            AppLog.Error("StartupRegistration.RegisterOnFirstRun failed", ex);
        }
    }

    /// <summary>Remove the Startup-folder shortcut and the first-run flag.</summary>
    public static void Unregister()
    {
        try
        {
            if (File.Exists(ShortcutPath)) File.Delete(ShortcutPath);
            if (File.Exists(FlagFile)) File.Delete(FlagFile);
            AppLog.Info("StartupRegistration unregistered.");
        }
        catch (Exception ex)
        {
            AppLog.Error("StartupRegistration.Unregister failed", ex);
        }
    }
}
