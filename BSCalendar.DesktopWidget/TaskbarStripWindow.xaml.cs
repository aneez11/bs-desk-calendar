using System;
using BSCalendar.Core;
using BSCalendar.DesktopWidget.Interop;
using Microsoft.UI.Windowing;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Windows.Graphics;

namespace BSCalendar.DesktopWidget;

/// <summary>
/// Compact BS-date strip docked on the taskbar (right of the shell Widgets
/// button, whose weather text is shell-owned — no third-party API exists
/// for it). Always-on-top, click opens the detail calendar. Text comes
/// from Core via the main widget; placement re-queries the tray window
/// every refresh so Explorer restarts / taskbar moves are handled.
/// </summary>
public partial class TaskbarStripWindow : Window
{
    private readonly AppWindow _appWindow;
    private readonly Action _onOpenCalendar;

    public TaskbarStripWindow(Action onOpenCalendar)
    {
        InitializeComponent();
        _onOpenCalendar = onOpenCalendar;
        _appWindow = AppWindow.GetFromWindowId(Microsoft.UI.Win32Interop.GetWindowIdFromWindow(
            WindowStyleHelper.GetWindowHandle(this)));

        if (_appWindow.Presenter is OverlappedPresenter presenter)
        {
            presenter.IsAlwaysOnTop = true;
            presenter.IsResizable = false;
            presenter.IsMaximizable = false;
            presenter.IsMinimizable = false;
            presenter.SetBorderAndTitleBar(hasBorder: false, hasTitleBar: false);
            // The strip is shorter than the default window minimum size;
            // without this the resize clamps and the pill overflows the bar.
            presenter.PreferredMinimumWidth = 10;
            presenter.PreferredMinimumHeight = 10;
        }
    }

    public void SetDate(BsDate bs, bool devanagari)
    {
        StripText.Text = devanagari
            ? $"{BsDate.ToDevanagari(bs.Day)} {bs.MonthNameNepali} {BsDate.ToDevanagari(bs.Year)}"
            : $"{bs.Day} {bs.MonthNameEnglish} {bs.Year}";
        AutomationProperties.SetName(StripButton, $"Nepali date {StripText.Text}. Activate to open calendar.");
    }

    /// <summary>(Re)place next to the Widgets button; safe to call repeatedly.</summary>
    public void Reposition()
    {
        try
        {
            if (TaskbarPosition.TryGetStripPlacement(out int x, out int yOrBottom, out int w, out int h, out bool anchorBottom))
            {
                _appWindow.Resize(new SizeInt32(Math.Max(1, w), Math.Max(1, h)));
                // Bottom-anchor with the ACTUAL (possibly presenter-clamped)
                // height so the pill never overflows the bar's bottom edge.
                int y = anchorBottom ? yOrBottom - _appWindow.Size.Height - 4 : yOrBottom;
                _appWindow.Move(new PointInt32(x, y));
            }
        }
        catch (Exception ex)
        {
            AppLog.Error("TaskbarStripWindow.Reposition failed", ex);
        }
    }

    private void Strip_Click(object sender, RoutedEventArgs e) => _onOpenCalendar();
}
