using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace TaskbarNepaliCalendar.Models
{
    public class ApiResponse
    {
        public string Message { get; set; }
        public List<NepaliCalendarDay> Data { get; set; }
    }

    public class NepaliCalendarDay
    {
        public EnglishDate EnglishDate { get; set; }
        public NepaliDate NepaliDate { get; set; }
        public Tithi Tithi { get; set; }
        public Holiday Holiday { get; set; }
        public int Day { get; set; } // 0=Sunday, 6=Saturday
        public Panchagna Panchagna { get; set; }
        public SuvaSahit SuvaSahit { get; set; }
        public Event Event { get; set; }
        public EventDetail EventDetail { get; set; }
    }

    public class EnglishDate
    {
        public string Year { get; set; }
        public string Month { get; set; }
        public string Day { get; set; }
    }

    public class NepaliDate
    {
        public string Year { get; set; }
        public string Month { get; set; }
        public string Day { get; set; }
    }

    public class Tithi
    {
        public string Eng { get; set; }
        public string Nep { get; set; }
    }

    public class Holiday
    {
        public string Eng { get; set; }
        public string Nep { get; set; }
    }

    public class Panchagna
    {
        public string Eng { get; set; }
        public string Nep { get; set; }
    }

    public class SuvaSahit
    {
        public string Eng { get; set; }
        public string Nep { get; set; }
    }

    public class Event
    {
        public string Eng { get; set; }
        public string Nep { get; set; }
    }

    public class EventDetail
    {
        public string Eng { get; set; }
        public string Nep { get; set; }
    }
}