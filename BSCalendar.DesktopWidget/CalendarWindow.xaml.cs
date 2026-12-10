using System;
using BSCalendar.Core;
using BSCalendar.DesktopWidget.Interop;
using Microsoft.UI.Windowing;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;

namespace BSCalendar.DesktopWidget;

/// <summary>
/// Full month calendar (detail surface): 42-cell Sunday-first grid with
/// other-month days dimmed and today accented, month/year navigation,
/// selected-day detail from Core, Devanagari numeral toggle, and
/// system light/dark via ThemeResources.
/// </summary>
public partial class CalendarWindow : Window
{
    private int _viewYear;
    private int _viewMonth;
    private BsDate _selected;
    private bool _initialized; // guards XAML-fired events during InitializeComponent

    public CalendarWindow()
    {
        InitializeComponent();
        SystemBackdrop = new MicaBackdrop();

        if (AppWindow.Presenter is OverlappedPresenter presenter)
        {
            presenter.PreferredMinimumWidth = 340;
            presenter.PreferredMinimumHeight = 480;
        }

        try
        {
            var todayBs = BsConverter.ToBs(DateTime.Today);
            _viewYear = todayBs.Year;
            _viewMonth = todayBs.Month;
            _selected = todayBs;
        }
        catch (Exception ex)
        {
            AppLog.Error("CalendarWindow init failed (today out of BS range?)", ex);
            _viewYear = 2083; _viewMonth = 1; _selected = new BsDate(2083, 1, 1);
        }

        BuildWeekdayHeader();
        RenderMonth();
        _initialized = true;
    }

    private bool UseDevanagari => DevanagariToggle.IsChecked == true;

    private string Num(int value) => UseDevanagari ? BsDate.ToDevanagari(value) : value.ToString();

    private void BuildWeekdayHeader()
    {
        string[] names = UseDevanagari
            ? new[] { "आइत", "सोम", "मङ्गल", "बुध", "बिहि", "शुक्र", "शनि" }
            : new[] { "Sun", "Mon", "Tue", "Wed", "Thu", "Fri", "Sat" };

        WeekdayHeader.Children.Clear();
        for (int i = 0; i < 7; i++)
        {
            var tb = new TextBlock
            {
                Text = names[i],
                HorizontalAlignment = HorizontalAlignment.Center,
                FontSize = 12,
                Opacity = 0.7,
            };
            Grid.SetColumn(tb, i);
            WeekdayHeader.Children.Add(tb);
        }
    }

    private void RenderMonth()
    {
        try
        {
            MonthTitle.Text = $"{Num(_viewYear)} {MonthName(_viewMonth)}";
            MonthGrid.Children.Clear();
            MonthGrid.RowDefinitions.Clear();
            MonthGrid.ColumnDefinitions.Clear();
            for (int c = 0; c < 7; c++)
                MonthGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            for (int r = 0; r < 6; r++)
                MonthGrid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });

            var firstBs = BsDate.Create(_viewYear, _viewMonth, 1);
            var firstAd = BsConverter.ToAd(firstBs);
            int leading = (int)firstAd.DayOfWeek; // Sunday = 0
            var todayBs = BsConverter.ToBs(DateTime.Today);

            for (int cell = 0; cell < 42; cell++)
            {
                var bs = ShiftDays(firstBs, cell - leading);
                var button = new Button
                {
                    Content = Num(bs.Day) + (HolidayData.Default.GetForDate(bs) is null ? "" : " •"),
                    HorizontalAlignment = HorizontalAlignment.Stretch,
                    HorizontalContentAlignment = HorizontalAlignment.Center,
                    Padding = new Thickness(4, 6, 4, 6),
                    Tag = bs,
                };
                bool inMonth = bs.Year == _viewYear && bs.Month == _viewMonth;
                if (!inMonth) button.Opacity = 0.45;
                if (bs == todayBs) button.FontWeight = Microsoft.UI.Text.FontWeights.Bold;
                if (bs == _selected)
                    button.Background = Application.Current.Resources["AccentFillColorDefaultBrush"] as Brush;
                AutomationProperties.SetName(button, $"{bs.ToLongEnglish()}");
                button.Click += DayButton_Click;

                Grid.SetRow(button, cell / 7);
                Grid.SetColumn(button, cell % 7);
                MonthGrid.Children.Add(button);
            }

            RenderDetail(_selected);
        }
        catch (Exception ex)
        {
            AppLog.Error("CalendarWindow.RenderMonth failed", ex);
        }
    }

    /// <summary>Shift a BS date by whole days via AD (Core owns conversion).</summary>
    private static BsDate ShiftDays(BsDate bs, int days)
    {
        var ad = BsConverter.ToAd(bs).AddDays(days);
        if (ad < BsConverter.MinAdDate) ad = BsConverter.MinAdDate;
        if (ad > BsConverter.MaxAdDate) ad = BsConverter.MaxAdDate;
        return BsConverter.ToBs(ad);
    }

    private string MonthName(int month1Based)
    {
        var sample = new BsDate(2083, month1Based, 1);
        return UseDevanagari ? sample.MonthNameNepali : sample.MonthNameEnglish;
    }

    private void DayButton_Click(object sender, RoutedEventArgs e)
    {
        if (sender is Button { Tag: BsDate bs })
        {
            _selected = bs;
            if (bs.Year != _viewYear || bs.Month != _viewMonth)
            {
                _viewYear = bs.Year;
                _viewMonth = bs.Month;
            }
            RenderMonth();
        }
    }

    private void RenderDetail(BsDate bs)
    {
        var ad = BsConverter.ToAd(bs);
        var tithi = TithiCalculator.GetTithi(ad);
        var holiday = HolidayData.Default.GetForDate(bs);

        DetailBs.Text = UseDevanagari ? bs.ToLongDevanagari() : bs.ToLongEnglish();
        DetailAd.Text = $"{ad:dddd, MMMM d, yyyy}";
        DetailWeekday.Text = UseDevanagari ? WeekdayNepali(ad.DayOfWeek) : ad.DayOfWeek.ToString();
        DetailTithi.Text = $"तिथि: {tithi.NameNepali}  ({tithi.NameEnglish})";
        DetailHoliday.Text = holiday is null ? string.Empty : $"आज: {holiday.NepaliName} ({holiday.EnglishName})";
    }

    private static string WeekdayNepali(DayOfWeek day) => day switch
    {
        DayOfWeek.Sunday => "आइतबार",
        DayOfWeek.Monday => "सोमबार",
        DayOfWeek.Tuesday => "मङ्गलबार",
        DayOfWeek.Wednesday => "बुधबार",
        DayOfWeek.Thursday => "बिहिबार",
        DayOfWeek.Friday => "शुक्रबार",
        _ => "शनिबार",
    };

    private void Prev_Click(object sender, RoutedEventArgs e)
    {
        if (_viewMonth == 1 && _viewYear > 2000) { _viewYear--; _viewMonth = 12; }
        else if (_viewMonth > 1) _viewMonth--;
        RenderMonth();
    }

    private void Next_Click(object sender, RoutedEventArgs e)
    {
        if (_viewMonth == 12 && _viewYear < 2090) { _viewYear++; _viewMonth = 1; }
        else if (_viewMonth < 12) _viewMonth++;
        RenderMonth();
    }

    private void DevanagariToggle_Changed(object sender, RoutedEventArgs e)
    {
        if (!_initialized) return;
        BuildWeekdayHeader();
        RenderMonth();
    }
}
