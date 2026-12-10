using System;
using System.Collections.Generic;

namespace BSCalendar.Core.HamroPatro;

/// <summary>
/// Turns parsed Hamro Patro day records into Core <see cref="Holiday"/>
/// entries for one BS year. Records without an event, with an unparseable
/// or non-existent BS date, or belonging to another year are skipped and
/// reported as issues. Never throws.
/// </summary>
public static class HamroHolidayExtractor
{
    /// <summary>Extract holidays for <paramref name="bsYear"/> from a parse result.</summary>
    public static HamroExtractionResult Extract(HamroParseResult result, int bsYear)
    {
        var holidays = new List<Holiday>();
        var issues = new List<string>();
        if (result is null)
        {
            issues.Add("Null parse result.");
            return new HamroExtractionResult(holidays, issues);
        }

        var seen = new HashSet<string>(StringComparer.Ordinal);
        foreach (var day in result.Days)
        {
            if (string.IsNullOrWhiteSpace(day.EventEnglish)) continue; // ordinary day
            if (!BsDate.TryParse(day.IsoDate, out var date))
            {
                issues.Add($"Skipped '{day.EventEnglish}': '{day.IsoDate}' is not a real BS date.");
                continue;
            }
            if (date.Year != bsYear)
            {
                issues.Add($"Skipped '{day.EventEnglish}': date {day.IsoDate} is BS {date.Year}, not BS {bsYear}.");
                continue;
            }
            string key = $"{date.ToShortString()}|{day.EventEnglish}";
            if (!seen.Add(key))
            {
                issues.Add($"Skipped duplicate holiday '{day.EventEnglish}' on {date.ToShortString()}.");
                continue;
            }
            holidays.Add(new Holiday(
                Date: date,
                EnglishName: day.EventEnglish.Trim(),
                NepaliName: string.IsNullOrWhiteSpace(day.EventNepali) ? day.EventEnglish.Trim() : day.EventNepali!.Trim(),
                Type: "observance",
                IsAnnual: false));
        }
        return new HamroExtractionResult(holidays, issues);
    }
}
