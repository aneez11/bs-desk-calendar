using System;
using BSCalendar.Core;
using BSCalendar.DesktopWidget.Interop;
using Microsoft.UI.Dispatching;
using Microsoft.UI.Windowing;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Input;
using Microsoft.UI.Xaml.Media;
using Windows.Foundation;
using Windows.Graphics;

namespace BSCalendar.DesktopWidget;

/// <summary>
/// Frameless, always-on-top floating BS calendar widget. All calendar
/// values come from <c>BSCalendar.Core</c>; this window owns chrome
/// (drag, close affordances, tray), position persistence and refresh.
/// </summary>
public partial class MainWindow : Window
{
    private readonly AppWindow _appWindow;
    private readonly DispatcherQueueTimer _timer;
    private WidgetSettings _settings; // reloaded when Settings page changes preferences
    private readonly TrayIcon _trayIcon;

    private bool _dragging;
    private int _dragOffsetX; // physical px: AppWindow.Position - cursor
    private int _dragOffsetY;
    private DateTime _lastRefreshDate = DateTime.MinValue;
    private bool _positioned;
    private CalendarWindow? _calendarWindow;
    private TaskbarStripWindow? _taskbarStrip;

    public MainWindow()
    {
        InitializeComponent();

        SystemBackdrop = new MicaBackdrop();

        _settings = WidgetSettings.Load();
        _appWindow = AppWindow.GetFromWindowId(Microsoft.UI.Win32Interop.GetWindowIdFromWindow(
            WindowStyleHelper.GetWindowHandle(this)));

        if (_appWindow.Presenter is OverlappedPresenter presenter)
        {
            presenter.IsAlwaysOnTop = true;
            presenter.IsResizable = false;
            presenter.IsMaximizable = false;
            presenter.IsMinimizable = false;
            presenter.SetBorderAndTitleBar(hasBorder: false, hasTitleBar: false);
        }

        _trayIcon = new TrayIcon(
            onRestore: () => RestoreAndActivate(),
            onContextMenu: () => DispatcherQueue.TryEnqueue(() => RootMenu.ShowAt(Root)));

        _timer = DispatcherQueue.CreateTimer();
        _timer.Interval = TimeSpan.FromSeconds(60);
        _timer.Tick += (_, _) => RefreshIfDateChanged();
        _timer.Start();

        Activated += MainWindow_Activated;
        Closed += MainWindow_Closed;
        WidgetSettings.UserSettingsChanged += OnUserSettingsChanged;

        Refresh();
    }

    private void OnUserSettingsChanged(object? sender, EventArgs e)
    {
        _settings = WidgetSettings.Load();
        Refresh();
    }

    private void MainWindow_Activated(object sender, WindowActivatedEventArgs args)
    {
        if (args.WindowActivationState == WindowActivationState.Deactivated) return;

        if (!_positioned)
        {
            _positioned = true;
            PositionAndSizeWindow();
            // Rounded corners only once the HWND is displayed (audit §6).
            WindowStyleHelper.ApplyRoundedCorners(this);
            _trayIcon.Show();
        }
        RefreshIfDateChanged();
    }

    private void PositionAndSizeWindow()
    {
        double scale = Root.XamlRoot?.RasterizationScale ?? 1.0;
        if (scale <= 0) scale = 1.0;

        var size = new SizeInt32(Math.Max(1, (int)(270 * scale)), Math.Max(1, (int)(190 * scale)));
        _appWindow.Resize(size);

        if (_settings.WindowX is int x && _settings.WindowY is int y && IsOnAnyDisplay(x, y))
        {
            _appWindow.Move(new PointInt32(x, y));
            return;
        }

        var area = DisplayArea.Primary.WorkArea;
        int defaultX = area.X + area.Width - size.Width - (int)(16 * scale);
        int defaultY = area.Y + (int)(16 * scale);
        _appWindow.Move(new PointInt32(defaultX, defaultY));
    }

    /// <summary>
    /// True when the saved top-left point lies on a currently connected
    /// display's work area. Guards against restoring the widget off-screen
    /// after a monitor is unplugged (falls back to the default corner).
    /// </summary>
    private static bool IsOnAnyDisplay(int x, int y)
    {
        foreach (var area in DisplayArea.FindAll())
        {
            var wa = area.WorkArea;
            if (x >= wa.X && x < wa.X + wa.Width && y >= wa.Y && y < wa.Y + wa.Height)
                return true;
        }
        return false;
    }

    private void MainWindow_Closed(object sender, WindowEventArgs args)
    {
        WidgetSettings.UserSettingsChanged -= OnUserSettingsChanged;
        _timer.Stop();
        SavePosition();
        _trayIcon.Dispose();
        _taskbarStrip?.Close();
        _calendarWindow?.Close();
    }

    private void SavePosition()
    {
        try
        {
            _settings.WindowX = _appWindow.Position.X;
            _settings.WindowY = _appWindow.Position.Y;
            _settings.Save();
        }
        catch (Exception ex)
        {
            AppLog.Error("Saving widget position failed", ex);
        }
    }

    // --- Dragging (DPI-correct: physical pixels on both sides) -----------

    private void Root_PointerPressed(object sender, PointerRoutedEventArgs e)
    {
        // Buttons/menu own their clicks; drag starts anywhere else.
        if (IsFromButton(e)) return;
        if (!e.GetCurrentPoint(Root).Properties.IsLeftButtonPressed) return;

        var (cursorX, cursorY) = WindowStyleHelper.GetCursorScreenPosition();
        _dragOffsetX = _appWindow.Position.X - cursorX;
        _dragOffsetY = _appWindow.Position.Y - cursorY;
        _dragging = true;
        Root.CapturePointer(e.Pointer);
    }

    private void Root_PointerMoved(object sender, PointerRoutedEventArgs e)
    {
        if (!_dragging) return;

        var (cursorX, cursorY) = WindowStyleHelper.GetCursorScreenPosition();
        _appWindow.Move(new PointInt32(cursorX + _dragOffsetX, cursorY + _dragOffsetY));
    }

    private void Root_PointerReleased(object sender, PointerRoutedEventArgs e)
    {
        if (!_dragging) return;
        _dragging = false;
        Root.ReleasePointerCapture(e.Pointer);
        SavePosition();
    }

    private static bool IsFromButton(PointerRoutedEventArgs e)
    {
        // Walk the visual tree: OriginalSource is typically the FontIcon
        // inside a toolbar Button, at any depth.
        for (DependencyObject? o = e.OriginalSource as DependencyObject; o is not null; o = VisualTreeHelper.GetParent(o))
        {
            if (o is FrameworkElement fe && fe.Name is "CalendarButton" or "SettingsButton" or "CloseButton")
                return true;
        }
        return false;
    }

    // --- Content -----------------------------------------------------------

    private void RefreshIfDateChanged()
    {
        if (DateTime.Today != _lastRefreshDate) Refresh();
    }

    private void Refresh()
    {
        _lastRefreshDate = DateTime.Today;
        try
        {
            var today = DateTime.Today;
            var bs = BsConverter.ToBs(today);
            var tithi = TithiCalculator.GetTithi(today);
            var todayHoliday = HolidayData.Default.GetForDate(bs);
            var upcoming = todayHoliday is null ? HolidayData.Default.GetUpcoming(bs) : null;

            bool devanagari = _settings.DevanagariNumerals;
            string BsLong(BsDate d) => devanagari ? d.ToLongDevanagari() : d.ToLongEnglish();

            ApplyTaskbarStripVisibility();
            BsDateText.Text = BsLong(bs);
            _taskbarStrip?.SetDate(bs, devanagari);
            _taskbarStrip?.Reposition();
            _trayIcon.UpdateTip($"BS Calendar — {BsLong(bs)}");
            AdDateText.Text = devanagari
                ? $"{today:dddd, MMMM d, yyyy}  ({bs.ToLongEnglish()})"
                : $"{today:dddd, MMMM d, yyyy}";
            TithiText.Text = $"तिथि: {tithi.NameNepali}";

            if (todayHoliday is not null)
                HolidayText.Text = $"आज: {todayHoliday.NepaliName}";
            else if (upcoming is not null)
                HolidayText.Text = $"अर्को: {upcoming.NepaliName} ({BsLong(upcoming.Date)})";
            else
                HolidayText.Text = string.Empty;
        }
        catch (Exception ex)
        {
            AppLog.Error("Widget refresh failed", ex);
            HolidayText.Text = "डेटा अप्राप्य"; // data unavailable — logged above, no longer silent
        }
    }

    // --- Actions ------------------------------------------------------------

    /// <summary>Create/dispose the taskbar date strip per the persisted preference.</summary>
    private void ApplyTaskbarStripVisibility()
    {
        if (_settings.ShowTaskbarStrip && _taskbarStrip is null)
        {
            _taskbarStrip = new TaskbarStripWindow(OpenCalendar);
            _taskbarStrip.Activate();
        }
        else if (!_settings.ShowTaskbarStrip && _taskbarStrip is not null)
        {
            _taskbarStrip.Close();
            _taskbarStrip = null;
        }
    }

    private void OpenCalendar()
    {
        _calendarWindow ??= new CalendarWindow();
        _calendarWindow.Activate();
    }

    private void OpenCalendar_Click(object sender, RoutedEventArgs e) => OpenCalendar();

    private void OpenSettings_Click(object sender, RoutedEventArgs e) => SettingsWindow.ShowOrActivate();

    private void Refresh_Click(object sender, RoutedEventArgs e) => Refresh();

    private void Close_Click(object sender, RoutedEventArgs e)
    {
        SavePosition();
        Close();
    }

    private void RestoreAndActivate()
    {
        DispatcherQueue.TryEnqueue(() =>
        {
            try
            {
                AppWindow.Show();
                Activate();
                RefreshIfDateChanged();
            }
            catch (Exception ex)
            {
                AppLog.Error("Tray restore failed", ex);
            }
        });
    }
}
