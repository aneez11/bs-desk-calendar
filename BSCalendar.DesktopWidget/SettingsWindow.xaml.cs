using System;
using BSCalendar.Core;
using BSCalendar.DesktopWidget.Interop;
using Microsoft.UI.Windowing;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;
using Windows.Graphics;

namespace BSCalendar.DesktopWidget;

/// <summary>
/// Dedicated Settings page (single instance). Owns the user preferences:
/// Devanagari numerals (persisted, applied live to widget + calendar via
/// <see cref="WidgetSettings.UserSettingsChanged"/>) and launch-at-startup
/// registration. Conversion/holiday data still comes only from Core.
/// </summary>
public partial class SettingsWindow : Window
{
    private static SettingsWindow? _instance;

    /// <summary>Open the single Settings window, or activate it if already open.</summary>
    public static void ShowOrActivate()
    {
        _instance ??= new SettingsWindow();
        _instance.Activate();
    }

    private readonly WidgetSettings _settings = WidgetSettings.Load();
    private bool _syncing; // programmatic toggle sets must not re-enter handlers

    public SettingsWindow()
    {
        InitializeComponent();
        SystemBackdrop = new MicaBackdrop();

        AppWindow.Resize(new SizeInt32(540, 620));
        if (AppWindow.Presenter is OverlappedPresenter presenter)
        {
            presenter.PreferredMinimumWidth = 420;
            presenter.PreferredMinimumHeight = 480;
        }

        Closed += (_, _) => _instance = null;

        _syncing = true;
        DevanagariToggle.IsOn = _settings.DevanagariNumerals;
        TaskbarStripToggle.IsOn = _settings.ShowTaskbarStrip;

        bool packaged = StartupRegistration.IsPackagedLocation();
        StartupToggle.IsOn = StartupRegistration.IsEnabled();
        StartupToggle.IsEnabled = !packaged;
        PackagedNote.Visibility = packaged ? Visibility.Visible : Visibility.Collapsed;
        _syncing = false;

        var version = typeof(SettingsWindow).Assembly.GetName().Version;
        VersionText.Text = version is null ? "BSCalendar" : $"BSCalendar {version.Major}.{version.Minor}.{version.Build}";
        RangeText.Text =
            $"Supported dates: BS {BsConverter.MinBsDate.Year}–{BsConverter.MaxBsDate.Year}" +
            $" (AD {BsConverter.MinAdDate:yyyy}–{BsConverter.MaxAdDate:yyyy})";
    }

    private void DevanagariToggle_Toggled(object sender, RoutedEventArgs e)
    {
        if (_syncing) return;
        _settings.DevanagariNumerals = DevanagariToggle.IsOn;
        _settings.SaveUserChange();
    }

    private void TaskbarStripToggle_Toggled(object sender, RoutedEventArgs e)
    {
        if (_syncing) return;
        _settings.ShowTaskbarStrip = TaskbarStripToggle.IsOn;
        _settings.SaveUserChange();
    }

    private void StartupToggle_Toggled(object sender, RoutedEventArgs e)
    {
        if (_syncing) return;
        if (StartupToggle.IsOn)
        {
            if (!StartupRegistration.Enable())
            {
                // Packaged or failed: revert the toggle to the real state.
                _syncing = true;
                StartupToggle.IsOn = StartupRegistration.IsEnabled();
                _syncing = false;
            }
        }
        else
        {
            StartupRegistration.Unregister();
        }
    }
}
