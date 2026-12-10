using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using TaskbarNepaliCalendar.Models;

namespace TaskbarNepaliCalendar.Utils
{
    public class WeekCalculator
    {
        private readonly List<NepaliCalendarDay> _data;

        public WeekCalculator(List<NepaliCalendarDay> data)
        {
            _data = data.OrderBy(d => DateTime.Parse($"{d.EnglishDate.Year}-{d.EnglishDate.Month}-{d.EnglishDate.Day}")).ToList();
        }

        public int GetWeekNumber(NepaliCalendarDay day)
        {
            var index = _data.IndexOf(day);
            if (index == -1) return 1;
            return (index / 7) + 1;
        }
    }
}