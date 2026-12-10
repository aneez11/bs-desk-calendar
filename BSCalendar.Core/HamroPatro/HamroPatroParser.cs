using System;
using System.Collections.Generic;
using System.Text.RegularExpressions;

namespace BSCalendar.Core.HamroPatro;

/// <summary>One day record extracted from a Hamro Patro payload.</summary>
/// <param name="IsoDate">Raw <c>YYYY-MM-DD</c> date string as served (BS).</param>
/// <param name="EventEnglish">English event name (<c>patroEvent</c>/<c>event</c>), or null.</param>
/// <param name="EventNepali">Nepali event name (<c>eventNe</c>/<c>patroEventNe</c>), or null.</param>
/// <param name="TithiEnglish">English tithi name, or null.</param>
/// <param name="TithiNepali">Nepali tithi name, or null.</param>
public sealed record HamroDayRecord(
    string IsoDate,
    string? EventEnglish,
    string? EventNepali,
    string? TithiEnglish,
    string? TithiNepali);

/// <summary>Result of parsing a Hamro Patro RSC payload. Never throws.</summary>
/// <param name="MonthLengths">Every <c>daysInMonth</c> array found (usually one per year).</param>
/// <param name="Days">Day records found, in payload order.</param>
/// <param name="Issues">Non-fatal problems encountered (empty/missing/garbled input).</param>
public sealed record HamroParseResult(
    IReadOnlyList<int[]> MonthLengths,
    IReadOnlyList<HamroDayRecord> Days,
    IReadOnlyList<string> Issues);

/// <summary>Result of extracting holidays from a parsed Hamro payload.</summary>
/// <param name="Holidays">Extracted holidays (annual=false; per-year seeding).</param>
/// <param name="Issues">Skipped records and why.</param>
public sealed record HamroExtractionResult(
    IReadOnlyList<Holiday> Holidays,
    IReadOnlyList<string> Issues);

/// <summary>
/// Pure, offline parser for Hamro Patro RSC (React Server Components)
/// payloads, ported from the <c>nepali-bs-calendar</c> npm package:
/// month <c>daysInMonth</c> arrays, per-day records, <c>patroEvent</c>
/// names and panchanga tithi strings. Fetching stays outside Core; this
/// parser is string-in/data-out only and <b>never throws</b> on bad input —
/// problems are reported in <see cref="HamroParseResult.Issues"/>.
/// </summary>
public static partial class HamroPatroParser
{
    [GeneratedRegex("\"daysInMonth\"\\s*:\\s*\\[([0-9,\\s]+)\\]")]
    private static partial Regex DaysInMonthRegex();

    [GeneratedRegex("\"monthLengths\"\\s*:\\s*\\[([0-9,\\s]+)\\]")]
    private static partial Regex MonthLengthsRegex();

    [GeneratedRegex("\"date\"\\s*:\\s*\"(\\d{4}-\\d{2}-\\d{2})\"")]
    private static partial Regex DateRegex();

    [GeneratedRegex("\"(?:patroEvent|event)\"\\s*:\\s*\"([^\"]+)\"")]
    private static partial Regex EventRegex();

    [GeneratedRegex("\"(?:patroEventNe|eventNe)\"\\s*:\\s*\"([^\"]+)\"")]
    private static partial Regex EventNeRegex();

    [GeneratedRegex("\"tithi\"\\s*:\\s*\"([^\"]+)\"")]
    private static partial Regex TithiRegex();

    [GeneratedRegex("\"tithiNe\"\\s*:\\s*\"([^\"]+)\"")]
    private static partial Regex TithiNeRegex();

    [GeneratedRegex("\\\\u([0-9a-fA-F]{4})")]
    private static partial Regex UnicodeEscapeRegex();

    /// <summary>Parse an RSC payload (raw or escaped). Never throws.</summary>
    public static HamroParseResult Parse(string? payload)
    {
        var monthLengths = new List<int[]>();
        var days = new List<HamroDayRecord>();
        var issues = new List<string>();
        try
        {
            if (string.IsNullOrWhiteSpace(payload))
            {
                issues.Add("Empty Hamro Patro payload.");
                return new HamroParseResult(monthLengths, days, issues);
            }

            string text = Unescape(payload);

            foreach (var rx in new[] { DaysInMonthRegex(), MonthLengthsRegex() })
            {
                foreach (Match m in rx.Matches(text))
                {
                    var parts = m.Groups[1].Value.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
                    var months = new int[parts.Length];
                    bool ok = true;
                    for (int i = 0; i < parts.Length; i++)
                    {
                        if (!int.TryParse(parts[i], out months[i])) { ok = false; break; }
                    }
                    if (ok && months.Length > 0) monthLengths.Add(months);
                    else issues.Add("Ignored a daysInMonth array with unparseable entries.");
                }
            }

            var dateMatches = DateRegex().Matches(text);
            var seen = new HashSet<string>(StringComparer.Ordinal);
            for (int i = 0; i < dateMatches.Count; i++)
            {
                var iso = dateMatches[i].Groups[1].Value;
                if (!seen.Add(iso)) continue;
                // Search the window up to the next day record (or 600 chars)
                // so event/tithi strings are attributed to the right day.
                int start = dateMatches[i].Index;
                int end = i + 1 < dateMatches.Count ? dateMatches[i + 1].Index : Math.Min(text.Length, start + 600);
                end = Math.Min(end, start + 600);
                string window = text[start..end];
                days.Add(new HamroDayRecord(
                    IsoDate: iso,
                    EventEnglish: First(EventRegex(), window),
                    EventNepali: First(EventNeRegex(), window),
                    TithiEnglish: First(TithiRegex(), window),
                    TithiNepali: First(TithiNeRegex(), window)));
            }

            if (monthLengths.Count == 0 && days.Count == 0)
                issues.Add("No daysInMonth arrays or day records found in payload.");
        }
        catch (Exception ex)
        {
            issues.Add($"Hamro Patro parse failed internally: {ex.Message}");
        }
        return new HamroParseResult(monthLengths, days, issues);
    }

    private static string? First(Regex rx, string text)
    {
        var m = rx.Match(text);
        return m.Success ? m.Groups[1].Value.Trim() : null;
    }

    /// <summary>Undo RSC escaping: <c>\"</c> quotes and <c>\\uXXXX</c> sequences.</summary>
    private static string Unescape(string payload)
    {
        string unescapedQuotes = payload.Replace("\\\"", "\"", StringComparison.Ordinal);
        return UnicodeEscapeRegex().Replace(unescapedQuotes, m =>
            ((char)Convert.ToInt32(m.Groups[1].Value, 16)).ToString());
    }
}
