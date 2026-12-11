using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text.Json;

namespace BSCalendar.Core;

/// <summary>A single holiday/observance on a concrete BS date.</summary>
/// <param name="Date">Concrete BS date of this occurrence.</param>
/// <param name="EnglishName">English display name.</param>
/// <param name="NepaliName">Nepali (Devanagari) display name.</param>
/// <param name="Type">Category: <c>national</c> or <c>observance</c>.</param>
/// <param name="IsAnnual">True when this entry recurs every BS year on the same month/day.</param>
public sealed record Holiday(BsDate Date, string EnglishName, string NepaliName, string Type, bool IsAnnual = false);

/// <summary>
/// Loader and query API for the embedded holiday dataset
/// (<c>HolidayData.json</c>, embedded resource — no network, no files).
///
/// Lunar observances (Dashain, Tihar, Holi, Buddha Jayanti, …) shift every
/// BS year, so they are seeded per year with gazetted dates; fixed-date
/// holidays carry <c>"annual": true</c> and recur on the same BS month/day.
/// Loading validates every entry (parseable, real BS date, no duplicate
/// dates) and fails with a clear <see cref="InvalidDataException"/> instead
/// of silently accepting bad data; a failed load is never cached, so
/// <see cref="Default"/> is not permanently poisoned.
/// </summary>
public sealed class HolidayData
{
    private readonly List<Holiday> _holidays;

    private HolidayData(List<Holiday> holidays) => _holidays = holidays;

    private static readonly object DefaultGate = new();
    private static HolidayData? _default;

    /// <summary>
    /// The embedded dataset. Loads (and validates) on first use. Thread-safe
    /// double-checked load: concurrent first-touch (e.g. Widgets COM
    /// callbacks racing the UI thread) parses exactly once, and a failed
    /// load is not cached (a later call retries instead of rethrowing a
    /// cached poisoning exception).
    /// </summary>
    public static HolidayData Default
    {
        get
        {
            var existing = System.Threading.Volatile.Read(ref _default);
            if (existing is not null) return existing;
            lock (DefaultGate)
            {
                return _default ??= LoadFromEmbeddedResource();
            }
        }
    }

    /// <summary>All seeded entries, in dataset order (annual entries show their seed-year date).</summary>
    public IReadOnlyList<Holiday> All => _holidays;

    /// <summary>
    /// The holiday on <paramref name="bsDate"/>, if any. Annual entries match
    /// on month/day in any year and are materialized onto the queried year.
    /// </summary>
    public Holiday? GetForDate(BsDate bsDate)
    {
        foreach (var h in _holidays)
        {
            if (h.Date == bsDate) return h;
            if (h.IsAnnual && h.Date.Month == bsDate.Month && h.Date.Day == bsDate.Day)
                return h with { Date = bsDate };
        }
        return null;
    }

    /// <summary>
    /// The next holiday on or after <paramref name="from"/>, if any. Annual
    /// entries are considered for the current and the following BS year, so
    /// the result is null only when no seeded or annual holiday remains.
    /// </summary>
    public Holiday? GetUpcoming(BsDate from)
    {
        Holiday? best = null;
        foreach (var h in _holidays)
        {
            foreach (var candidate in OccurrencesOnOrAfter(h, from))
            {
                if (best is null || candidate.Date < best.Date) best = candidate;
                break; // only the first occurrence >= from matters per entry
            }
        }
        return best;
    }

    private static IEnumerable<Holiday> OccurrencesOnOrAfter(Holiday h, BsDate from)
    {
        if (!h.IsAnnual)
        {
            if (h.Date >= from) yield return h;
            yield break;
        }
        for (int year = from.Year; year <= from.Year + 1; year++)
        {
            if (BsConverter.IsValidBsDate(year, h.Date.Month, h.Date.Day))
            {
                var occurrence = h with { Date = new BsDate(year, h.Date.Month, h.Date.Day) };
                if (occurrence.Date >= from) yield return occurrence;
            }
        }
    }

    /// <summary>Load and validate the embedded <c>HolidayData.json</c>.</summary>
    public static HolidayData LoadFromEmbeddedResource()
    {
        var assembly = typeof(HolidayData).Assembly;
        var resourceName = assembly.GetManifestResourceNames()
            .FirstOrDefault(n => n.EndsWith("HolidayData.json", StringComparison.OrdinalIgnoreCase))
            ?? throw new InvalidDataException("Embedded resource 'HolidayData.json' not found in BSCalendar.Core.");
        using var stream = assembly.GetManifestResourceStream(resourceName)
            ?? throw new InvalidDataException($"Embedded resource '{resourceName}' could not be opened.");
        using var reader = new StreamReader(stream);
        return Parse(reader.ReadToEnd());
    }

    /// <summary>
    /// Parse and validate holiday JSON. Throws <see cref="InvalidDataException"/>
    /// with a specific message on missing keys, unparseable/impossible dates,
    /// or duplicate dates.
    /// </summary>
    public static HolidayData Parse(string json)
    {
        ArgumentNullException.ThrowIfNull(json);
        JsonDocument doc;
        try { doc = JsonDocument.Parse(json); }
        catch (JsonException ex) { throw new InvalidDataException($"HolidayData JSON is malformed: {ex.Message}", ex); }

        using (doc)
        {
            if (!doc.RootElement.TryGetProperty("holidays", out var arr) || arr.ValueKind != JsonValueKind.Array)
                throw new InvalidDataException("HolidayData JSON must contain a 'holidays' array.");

            var holidays = new List<Holiday>();
            var seenDates = new HashSet<BsDate>();
            int index = 0;
            foreach (var el in arr.EnumerateArray())
            {
                index++;
                string bsText = GetRequiredString(el, "bs", index);
                string en = GetRequiredString(el, "en", index);
                string ne = GetRequiredString(el, "ne", index);
                string type = el.TryGetProperty("type", out var t) && t.ValueKind == JsonValueKind.String
                    ? t.GetString()! : "national";
                bool annual = el.TryGetProperty("annual", out var a) && a.ValueKind == JsonValueKind.True;

                if (!BsDate.TryParse(bsText, out var date))
                    throw new InvalidDataException(
                        $"HolidayData entry #{index} ('{en}'): '{bsText}' is not a real BS date in 2000-2090.");
                if (!seenDates.Add(date))
                    throw new InvalidDataException(
                        $"HolidayData entry #{index} ('{en}'): duplicate date {date.ToShortString()}.");

                holidays.Add(new Holiday(date, en, ne, type, annual));
            }
            return new HolidayData(holidays);
        }
    }

    private static string GetRequiredString(JsonElement el, string key, int index)
    {
        if (!el.TryGetProperty(key, out var v) || v.ValueKind != JsonValueKind.String || string.IsNullOrWhiteSpace(v.GetString()))
            throw new InvalidDataException($"HolidayData entry #{index}: missing or empty required key '{key}'.");
        return v.GetString()!;
    }
}
