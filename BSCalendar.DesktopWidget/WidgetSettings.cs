using System;
using System.IO;
using System.Text.Json;
using BSCalendar.DesktopWidget.Interop;

namespace BSCalendar.DesktopWidget;

/// <summary>
/// Persisted widget settings (%LOCALAPPDATA%\BSCalendar\settings.json):
/// window position so the frameless widget reappears where it was left.
/// Best-effort: any load/save failure falls back to defaults and logs.
/// </summary>
internal sealed class WidgetSettings
{
    public int? WindowX { get; set; }
    public int? WindowY { get; set; }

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
