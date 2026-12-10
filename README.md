# Nepali Calendar System Tray Application

## Project Overview

A Windows system tray application that displays Nepali calendar information, built with C# and WPF.

## Features

- System tray icon with Nepali date tooltip
- Displays Nepali date, week number, weekday, and English date
- Popup calendar window on tray icon click
- Fetches and caches full-year calendar data at startup
- Lightweight and offline after initial data fetch

## Tech Stack

- **Language**: C#
- **Framework**: .NET 6+
- **UI**: WPF
- **Tray**: System.Windows.Forms.NotifyIcon
- **JSON Parsing**: System.Text.Json

## Project Structure

```
TaskbarNepaliCalendar/
├── App.xaml
├── App.xaml.cs
├── Services/
│   └── NepaliCalendarService.cs
├── Models/
│   └── CalendarModels.cs
├── Utils/
│   ├── DateMatcher.cs
│   └── WeekCalculator.cs
├── UI/
│   └── CalendarWindow.xaml
└── Assets/
    └── tray.ico
```

## API Integration

- **Endpoint**: `GET https://www.simplepatro.com/api/dates?start={NEPALI_YEAR}-01-01&end={NEPALI_YEAR}-12-30&type=BS`
- Fetches data once at startup for the current Nepali year (hardcoded to 2082 for 2026)
- Caches data in memory for fast access

## Key Components

- **NepaliCalendarService**: Handles API calls, data caching, and tooltip generation
- **DateMatcher**: Indexes calendar data by English date for quick lookup
- **WeekCalculator**: Calculates Nepali week numbers based on day index
- **CalendarWindow**: WPF popup window for calendar display

## Build and Run

1. Ensure .NET 6+ SDK is installed
2. Convert `Assets/tray.svg` to `Assets/tray.ico` (32x32 pixels) using an online converter or icon editor
3. Build and run the application

## Future Enhancements

- Auto-start with Windows
- Configurable API URL
- Nepali numerals toggle
- Light/Dark mode theme
- Custom calendar grid implementation for Nepali months
