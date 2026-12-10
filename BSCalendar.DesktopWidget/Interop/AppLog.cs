using System;
using System.Diagnostics;
using System.IO;

namespace BSCalendar.DesktopWidget.Interop;

/// <summary>
/// Minimal best-effort file logging for the desktop widget
/// (%LOCALAPPDATA%\BSCalendar\log.txt). Replaces the old bare-catch
/// silent failures (audit §6). Never throws.
/// </summary>
internal static class AppLog
{
    private static readonly object Gate = new();

    public static void Info(string message) => Write("INFO", message);
    public static void Warn(string message) => Write("WARN", message);
    public static void Error(string message, Exception? ex = null) =>
        Write("ERROR", ex is null ? message : $"{message}: {ex.GetType().Name}: {ex.Message}");

    private static void Write(string level, string message)
    {
        string line = $"{DateTime.Now:O} [{level}] {message}";
        Debug.WriteLine(line);
        try
        {
            lock (Gate)
            {
                string dir = Path.Combine(
                    Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "BSCalendar");
                Directory.CreateDirectory(dir);
                File.AppendAllText(Path.Combine(dir, "log.txt"), line + Environment.NewLine);
            }
        }
        catch
        {
            // Logging must never crash the widget.
        }
    }
}
