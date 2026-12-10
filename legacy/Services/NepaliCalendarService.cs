using System;
using System.Collections.Generic;
using System.Linq;
using System.Net.Http;
using System.Text.Json;
using System.Threading.Tasks;
using TaskbarNepaliCalendar.Models;
using TaskbarNepaliCalendar.Utils;

namespace TaskbarNepaliCalendar.Services
{
    public class NepaliCalendarService
    {
        private List<NepaliCalendarDay> _calendarData;
        private DateMatcher _dateMatcher;
        private WeekCalculator _weekCalculator;
        private bool _isLoaded = false;
        private string _apiUrl = "https://www.simplepatro.com/api/dates"; // Updated API URL

        public async void Start()
        {
            await LoadCalendarData();
        }

        private async Task LoadCalendarData()
        {
            try
            {
                var year = DateTime.Now.Year;
                // Assuming Nepali year 2082 corresponds to 2026
                var nepaliYear = "2082";
                var start = $"{nepaliYear}-01-01";
                var end = $"{nepaliYear}-12-30";
                var url = $"{_apiUrl}?start={start}&end={end}&type=BS";
                using var client = new HttpClient();
                var response = await client.GetAsync(url);
                response.EnsureSuccessStatusCode();
                var json = await response.Content.ReadAsStringAsync();
                var apiResponse = JsonSerializer.Deserialize<ApiResponse>(json);
                _calendarData = apiResponse.Data;
                _dateMatcher = new DateMatcher(_calendarData);
                _weekCalculator = new WeekCalculator(_calendarData);
                _isLoaded = true;
            }
            catch
            {
                // Retry after 10 minutes
                await Task.Delay(10 * 60 * 1000);
                await LoadCalendarData();
            }
        }

        public string GetCurrentTooltip()
        {
            if (!_isLoaded)
            {
                return "Calendar data unavailable";
            }

            var today = DateTime.Now;
            var day = _dateMatcher.GetByEnglishDate(today);
            if (day == null)
            {
                return $"{today:dd MMM yyyy}";
            }

            var weekNumber = _weekCalculator.GetWeekNumber(day);
            var weekdayNep = GetNepaliWeekday(day.Day);
            var weekdayEng = GetEnglishWeekday(day.Day);

            return $"{day.NepaliDate.Year} {GetNepaliMonth(day.NepaliDate.Month)} {day.NepaliDate.Day}\nWeek {weekNumber}\n{weekdayNep}\n{today:dd MMM yyyy}";
        }

        private string GetNepaliWeekday(int day)
        {
            return day switch
            {
                0 => "आइतबार",
                1 => "सोमबार",
                2 => "मङ्गलबार",
                3 => "बुधबार",
                4 => "बिहीबार",
                5 => "शुक्रबार",
                6 => "शनिबार",
                _ => ""
            };
        }

        private string GetEnglishWeekday(int day)
        {
            return day switch
            {
                0 => "Sunday",
                1 => "Monday",
                2 => "Tuesday",
                3 => "Wednesday",
                4 => "Thursday",
                5 => "Friday",
                6 => "Saturday",
                _ => ""
            };
        }

        private string GetNepaliMonth(string month)
        {
            var months = new[] { "", "बैशाख", "जेठ", "आषाढ", "श्रावण", "भाद्र", "आश्विन", "कार्तिक", "मङ्सिर", "पौष", "माघ", "फाल्गुन", "चैत्र" };
            if (int.TryParse(month, out var m) && m >= 1 && m <= 12)
            {
                return months[m];
            }
            return month;
        }

        public List<NepaliCalendarDay> GetCalendarData() => _calendarData;
    }
}