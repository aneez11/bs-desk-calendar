using System;
using System.IO;
using System.Text.Json;
using BSCalendar.DesktopWidget.Interop;

namespace BSCalendar.DesktopWidget;

/// <summary>
/// Persisted settings (%LOCALAPPDATA%\BSCalendar\settings.json): window
/// position (widget reappears where it was left) and user preferences
/// edited on the Settings page. Best-effort: any load/save failure falls
/// back to defaults and logs.
/// </summary>
internal sealed class WidgetSettings
{
    public int? WindowX { get; set; }
    public int? WindowY { get; set; }

    /// <summary>Show BS dates with Devanagari digits (२०८३) vs Latin (2083).</summary>
    public bool DevanagariNumerals { get; set; } = true;

    /// <summary>Show the compact BS-date strip docked on the taskbar.</summary>
    public bool ShowTaskbarStrip { get; set; } = true;

    /// <summary>
    /// Raised after a user-facing preference changes (Settings page only;
    /// silent position saves do not raise it). All windows live on the one
    /// WinUI UI thread, so handlers run inline and may touch UI directly.
    /// </summary>
    public static event EventHandler? UserSettingsChanged;

    private static string SettingsPath => Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
        "BSCalendar", "settings.json");

    public static WidgetSettings Load()
    {
        try
        {
            if (!File.Exists(SettingsPath)) return new WidgetSettings();
            return JsonSerializer.Deserialize<WidgetSettings>(File.ReadAllText(SettingsPath))
                   ?? new WidgetSettings();
        }
        catch (Exception ex)
        {
            AppLog.Error("WidgetSettings.Load failed, using defaults", ex);
            return new WidgetSettings();
        }
    }

    /// <summary>Save a user preference change and notify open windows.</summary>
    public void SaveUserChange()
    {
        Save();
        UserSettingsChanged?.Invoke(this, EventArgs.Empty);
    }

    public void Save()
    {
        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(SettingsPath)!);
            File.WriteAllText(SettingsPath, JsonSerializer.Serialize(this));
        }
        catch (Exception ex)
        {
            AppLog.Error("WidgetSettings.Save failed", ex);
        }
    }
}
