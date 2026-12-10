using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using TaskbarNepaliCalendar.Models;

namespace TaskbarNepaliCalendar.Utils
{
    public class DateMatcher
    {
        private readonly Dictionary<string, NepaliCalendarDay> _dateIndex;

        public DateMatcher(List<NepaliCalendarDay> data)
        {
            _dateIndex = data.ToDictionary(d => $"{d.EnglishDate.Year}-{d.EnglishDate.Month.PadLeft(2, '0')}-{d.EnglishDate.Day.PadLeft(2, '0')}");
        }

        public NepaliCalendarDay? GetByEnglishDate(DateTime date)
        {
            var key = $"{date.Year}-{date.Month:D2}-{date.Day:D2}";
            return _dateIndex.TryGetValue(key, out var day) ? day : null;
        }
    }
}