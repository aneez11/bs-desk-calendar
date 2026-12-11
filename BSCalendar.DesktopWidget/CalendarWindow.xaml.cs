using System;
using System.Collections.Generic;
using System.Globalization;
using BSCalendar.Core;
using BSCalendar.DesktopWidget.Interop;
using Microsoft.UI.Windowing;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;
using Windows.Graphics;

namespace BSCalendar.DesktopWidget;

/// <summary>
/// Full month calendar (detail surface), Hamro-Patro-style rich cells:
/// holiday/event line, AD day corner, big BS day (red on Saturdays and
/// holidays, green-filled on today), tithi line; other-month days dimmed.
/// Month title with Gregorian range, Today/prev/next navigation, and a
/// selected-day detail card — all data from Core (conversion, gazetted
/// holidays, tithi), nothing formatted in by hand beyond presentation.
/// </summary>
public partial class CalendarWindow : Window
{
    // Presentation brushes (UI concern only; no calendar logic).
    private static readonly Brush RedBrush = new SolidColorBrush(Windows.UI.Color.FromArgb(255, 0xB4, 0x23, 0x18));
    private static readonly Brush TodayFill = new SolidColorBrush(Windows.UI.Color.FromArgb(255, 0x17, 0x72, 0x45));
    private static readonly Brush WhiteBrush = new SolidColorBrush(Windows.UI.Color.FromArgb(255, 0xFF, 0xFF, 0xFF));

    private int _viewYear;
    private int _viewMonth;
    private BsDate _selected;
    private bool _devanagariNumerals = true; // persisted preference, owned by SettingsWindow
    private readonly List<Button> _cellButtons = new();

    public CalendarWindow()
    {
        InitializeComponent();
        SystemBackdrop = new MicaBackdrop();

        AppWindow.Resize(new SizeInt32(800, 780));
        if (AppWindow.Presenter is OverlappedPresenter presenter)
        {
            presenter.PreferredMinimumWidth = 560;
            presenter.PreferredMinimumHeight = 640;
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

        _devanagariNumerals = WidgetSettings.Load().DevanagariNumerals;
        WidgetSettings.UserSettingsChanged += OnUserSettingsChanged;
        Closed += (_, _) => WidgetSettings.UserSettingsChanged -= OnUserSettingsChanged;

        BuildWeekdayHeader();
        RenderMonth();
    }

    private void OnUserSettingsChanged(object? sender, EventArgs e)
    {
        _devanagariNumerals = WidgetSettings.Load().DevanagariNumerals;
        BuildWeekdayHeader();
        RenderMonth();
    }

    private bool UseDevanagari => _devanagariNumerals;

    private string Num(int value) => UseDevanagari ? BsDate.ToDevanagari(value) : value.ToString();

    private static Brush ResourceBrush(string key) =>
        Application.Current.Resources[key] as Brush
        ?? new SolidColorBrush(Windows.UI.Color.FromArgb(255, 0xFF, 0xFF, 0xFF));

    private void BuildWeekdayHeader()
    {
        string[] names = UseDevanagari
            ? new[] { "आइतबार", "सोमबार", "मङ्गलबार", "बुधबार", "बिहिबार", "शुक्रबार", "शनिबार" }
            : new[] { "Sunday", "Monday", "Tuesday", "Wednesday", "Thursday", "Friday", "Saturday" };

        WeekdayHeader.Children.Clear();
        for (int i = 0; i < 7; i++)
        {
            var tb = new TextBlock
            {
                Text = names[i],
                HorizontalAlignment = HorizontalAlignment.Center,
                FontSize = 13,
                FontWeight = Microsoft.UI.Text.FontWeights.SemiBold,
            };
            // Weekend headers read red (Sunday, and Saturday boldest in the
            // reference layout; both red here for consistency).
            if (i == 0 || i == 6) tb.Foreground = RedBrush;
            else tb.Opacity = 0.85;
            Grid.SetColumn(tb, i);
            WeekdayHeader.Children.Add(tb);
        }
    }

    private void RenderMonth()
    {
        try
        {
            var firstBs = BsDate.Create(_viewYear, _viewMonth, 1);
            var firstAd = BsConverter.ToAd(firstBs);
            var lastAd = BsConverter.ToAd(ShiftDays(firstBs, BsConverter.DaysInMonth(_viewYear, _viewMonth) - 1));
            int leading = (int)firstAd.DayOfWeek; // Sunday = 0

            // "मंसिर २०८३" + "Mangsir · Nov – Dec 2026"
            MonthTitle.Text = $"{MonthName(_viewMonth)} {Num(_viewYear)}";
            MonthSubtitle.Text = $"{firstBs.MonthNameEnglish} · {AdRange(firstAd, lastAd)}";

            MonthGrid.Children.Clear();
            MonthGrid.RowDefinitions.Clear();
            MonthGrid.ColumnDefinitions.Clear();
            _cellButtons.Clear();
            for (int c = 0; c < 7; c++)
                MonthGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            for (int r = 0; r < 6; r++)
                MonthGrid.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });

            var holidays = HolidayData.Default;
            for (int cell = 0; cell < 42; cell++)
            {
                var bs = ShiftDays(firstBs, cell - leading);
                var ad = BsConverter.ToAd(bs);
                var holiday = holidays.GetForDate(bs);
                var button = BuildCell(bs, ad, holiday?.NepaliName);

                AutomationProperties.SetName(button, $"{bs.ToLongEnglish()}{(holiday is null ? "" : $", {holiday.EnglishName}")}");
                ToolTipService.SetToolTip(button,
                    $"{bs.ToLongEnglish()} · {ad.ToString("MMM d, yyyy", CultureInfo.InvariantCulture)}" +
                    $"\n{TithiCalculator.GetTithi(ad).NameNepali}" +
                    (holiday is null ? "" : $"\n{holiday.NepaliName} ({holiday.EnglishName})"));
                button.Click += DayButton_Click;

                Grid.SetRow(button, cell / 7);
                Grid.SetColumn(button, cell % 7);
                MonthGrid.Children.Add(button);
                _cellButtons.Add(button);
            }

            ApplySelectionStyles();
            RenderDetail(_selected);
        }
        catch (Exception ex)
        {
            AppLog.Error("CalendarWindow.RenderMonth failed", ex);
        }
    }

    /// <summary>One rich cell: event line + AD corner / big BS day / tithi.</summary>
    private Button BuildCell(BsDate bs, DateTime ad, string? holidayName)
    {
        var tithi = TithiCalculator.GetTithi(ad);

        var dayText = new TextBlock
        {
            Text = Num(bs.Day),
            FontSize = 21,
            FontWeight = Microsoft.UI.Text.FontWeights.SemiBold,
            HorizontalAlignment = HorizontalAlignment.Center,
            VerticalAlignment = VerticalAlignment.Center,
        };
        var eventText = new TextBlock
        {
            Text = holidayName ?? string.Empty,
            FontSize = 10.5,
            FontWeight = Microsoft.UI.Text.FontWeights.SemiBold,
            TextTrimming = TextTrimming.CharacterEllipsis,
            MaxLines = 1,
            VerticalAlignment = VerticalAlignment.Center,
        };
        var adText = new TextBlock
        {
            Text = ad.Day.ToString(CultureInfo.InvariantCulture),
            FontSize = 10,
            Opacity = 0.55,
            HorizontalAlignment = HorizontalAlignment.Right,
            VerticalAlignment = VerticalAlignment.Center,
            Margin = new Thickness(4, 0, 0, 0),
        };
        var tithiText = new TextBlock
        {
            Text = tithi.NameNepali,
            FontSize = 10.5,
            HorizontalAlignment = HorizontalAlignment.Center,
        };

        var top = new Grid();
        top.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        top.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        Grid.SetColumn(eventText, 0);
        Grid.SetColumn(adText, 1);
        top.Children.Add(eventText);
        top.Children.Add(adText);

        var cell = new Grid { Margin = new Thickness(4, 3, 4, 3) };
        cell.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        cell.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });
        cell.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        Grid.SetRow(top, 0);
        Grid.SetRow(dayText, 1);
        Grid.SetRow(tithiText, 2);
        cell.Children.Add(top);
        cell.Children.Add(dayText);
        cell.Children.Add(tithiText);

        // Stash texts so ApplySelectionStyles can recolor without a rebuild.
        var button = new Button
        {
            Content = cell,
            HorizontalAlignment = HorizontalAlignment.Stretch,
            VerticalAlignment = VerticalAlignment.Stretch,
            HorizontalContentAlignment = HorizontalAlignment.Stretch,
            VerticalContentAlignment = VerticalAlignment.Stretch,
            Padding = new Thickness(0),
            Tag = bs,
        };
        button.SetValue(CellTextsProperty, (eventText, dayText, tithiText, holidayName is not null));
        return button;
    }

    private static readonly DependencyProperty CellTextsProperty =
        DependencyProperty.RegisterAttached("CellTexts", typeof(object), typeof(CalendarWindow), new PropertyMetadata(null));

    /// <summary>Today = green fill; selected = accent border; Saturday/holiday = red.</summary>
    private void ApplySelectionStyles()
    {
        var todayBs = BsConverter.ToBs(DateTime.Today);
        var accent = ResourceBrush("AccentFillColorDefaultBrush");
        var divider = ResourceBrush("DividerStrokeColorDefaultBrush");
        var cardBg = ResourceBrush("CardBackgroundFillColorDefaultBrush");

        foreach (var button in _cellButtons)
        {
            var bs = (BsDate)button.Tag;
            bool inMonth = bs.Year == _viewYear && bs.Month == _viewMonth;
            bool isToday = bs == todayBs;
            bool isSelected = bs == _selected;
            bool isHoliday = button.GetValue(CellTextsProperty) is ValueTuple<TextBlock, TextBlock, TextBlock, bool> t && t.Item4;
            bool isSaturday = BsConverter.ToAd(bs).DayOfWeek == DayOfWeek.Saturday;

            button.Opacity = inMonth ? 1.0 : 0.45;
            button.Background = isToday ? TodayFill : cardBg;
            button.BorderBrush = isSelected ? accent : divider;
            button.BorderThickness = new Thickness(isSelected ? 2 : 1);
            button.Foreground = isToday ? WhiteBrush : ResourceBrush("TextFillColorPrimaryBrush");

            if (button.GetValue(CellTextsProperty) is ValueTuple<TextBlock, TextBlock, TextBlock, bool> texts)
            {
                var (eventText, dayText, tithiText, _) = texts;
                var red = isHoliday || isSaturday;
                eventText.Foreground = isToday ? WhiteBrush : (isHoliday ? RedBrush : ResourceBrush("TextFillColorPrimaryBrush"));
                dayText.Foreground = isToday ? WhiteBrush : (red ? RedBrush : ResourceBrush("TextFillColorPrimaryBrush"));
                tithiText.Foreground = isToday ? WhiteBrush : (red ? RedBrush : ResourceBrush("TextFillColorSecondaryBrush"));
            }
        }
    }

    private static string AdRange(DateTime first, DateTime last)
    {
        var en = CultureInfo.InvariantCulture;
        if (first.Year == last.Year && first.Month == last.Month)
            return first.ToString("MMM yyyy", en);
        if (first.Year == last.Year)
            return $"{first.ToString("MMM", en)} – {last.ToString("MMM yyyy", en)}";
        return $"{first.ToString("MMM yyyy", en)} – {last.ToString("MMM yyyy", en)}";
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
                RenderMonth();
            }
            else
            {
                ApplySelectionStyles();
                RenderDetail(_selected);
            }
        }
    }

    private void RenderDetail(BsDate bs)
    {
        var ad = BsConverter.ToAd(bs);
        var tithi = TithiCalculator.GetTithi(ad);
        var holiday = HolidayData.Default.GetForDate(bs);
        var isToday = bs == BsConverter.ToBs(DateTime.Today);

        DetailBs.Text = UseDevanagari ? bs.ToLongDevanagari() : bs.ToLongEnglish();
        TodayBadge.Visibility = isToday ? Visibility.Visible : Visibility.Collapsed;
        if (holiday is null)
        {
            DetailHoliday.Visibility = Visibility.Collapsed;
            DetailHoliday.Text = string.Empty;
        }
        else
        {
            DetailHoliday.Visibility = Visibility.Visible;
            DetailHoliday.Text = $"{holiday.NepaliName} ({holiday.EnglishName})";
        }
        DetailAd.Text = $"{ad:dddd, MMMM d, yyyy}";
        DetailWeekday.Text = UseDevanagari ? WeekdayNepali(ad.DayOfWeek) : ad.DayOfWeek.ToString();
        DetailTithi.Text = $"तिथि: {tithi.NameNepali}  ({tithi.NameEnglish})";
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

    private void Today_Click(object sender, RoutedEventArgs e)
    {
        var todayBs = BsConverter.ToBs(DateTime.Today);
        _selected = todayBs;
        _viewYear = todayBs.Year;
        _viewMonth = todayBs.Month;
        RenderMonth();
    }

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

    private void OpenSettings_Click(object sender, RoutedEventArgs e) => SettingsWindow.ShowOrActivate();
}
