namespace BSCalendar.Core;

/// <summary>
/// Immutable Bikram Sambat (BS) date value type: year / month / day.
/// Month is 1-based (1 = Baishakh ... 12 = Chaitra).
/// </summary>
public readonly struct BsDate : IEquatable<BsDate>, IComparable<BsDate>
{
    public int Year { get; }
    public int Month { get; }
    public int Day { get; }

    public BsDate(int year, int month, int day)
    {
        if (year < 2000 || year > 2090)
            throw new ArgumentOutOfRangeException(nameof(year), year, "Year must be within 2000-2090 BS.");
        if (month < 1 || month > 12)
            throw new ArgumentOutOfRangeException(nameof(month), month, "Month must be 1-12.");
        if (day < 1 || day > 32)
            throw new ArgumentOutOfRangeException(nameof(day), day, "Day must be 1-32.");

        Year = year;
        Month = month;
        Day = day;
    }

    /// <summary>True for <c>default(BsDate)</c> (Year/Month/Day all zero).</summary>
    public bool IsDefault => Year == 0 && Month == 0 && Day == 0;

    /// <summary>
    /// Create a BS date that is guaranteed to exist in the BS 2000-2090 table.
    /// Unlike the constructor (which only bounds day to 1-32), this enforces
    /// the actual month length for the given year/month.
    /// </summary>
    public static BsDate Create(int year, int month, int day)
    {
        if (!BsConverter.IsValidBsDate(year, month, day))
            throw new ArgumentException(
                $"BS date {year:D4}-{month:D2}-{day:D2} does not exist in the supported range (BS 2000-2090).",
                nameof(day));
        return new BsDate(year, month, day);
    }

    /// <summary>Nepali (Devanagari) month names indexed by month number (1-12).</summary>
    private static readonly string[] NepaliMonths =
    [
        "बैशाख", "जेठ", "असार", "श्रावण", "भाद्र", "आश्विन",
        "कार्तिक", "मंसिर", "पौष", "माघ", "फाल्गुन", "चैत्र"
    ];

    /// <summary>English month names indexed by month number (1-12).</summary>
    private static readonly string[] EnglishMonths =
    [
        "Baishakh", "Jestha", "Ashadh", "Shrawan", "Bhadra", "Ashwin",
        "Kartik", "Mangsir", "Poush", "Magh", "Falgun", "Chaitra"
    ];

    private static readonly char[] DevanagariDigits = ['०', '१', '२', '३', '४', '५', '६', '७', '८', '९'];

    /// <summary>Devanagari numeral rendering of an integer (e.g. 2083 -> २०८३).</summary>
    public static string ToDevanagari(int value)
    {
        if (value == 0) return DevanagariDigits[0].ToString();
        bool negative = value < 0;
        long v = negative ? -(long)value : value;
        var chars = new char[19];
        int i = chars.Length;
        while (v > 0)
        {
            chars[--i] = DevanagariDigits[(int)(v % 10)];
            v /= 10;
        }
        var result = new string(chars, i, chars.Length - i);
        return negative ? "-" + result : result;
    }

    /// <summary>Convert an Arabic-numeral string into Devanagari digits.</summary>
    public static string ToDevanagari(string value)
    {
        if (string.IsNullOrEmpty(value)) return value;
        var sb = new System.Text.StringBuilder(value.Length);
        foreach (var c in value)
        {
            if (c >= '0' && c <= '9') sb.Append(DevanagariDigits[c - '0']);
            else sb.Append(c);
        }
        return sb.ToString();
    }

    public string MonthNameNepali =>
        IsDefault ? throw new InvalidOperationException("default(BsDate) has no month.")
                  : NepaliMonths[Month - 1];

    public string MonthNameEnglish =>
        IsDefault ? throw new InvalidOperationException("default(BsDate) has no month.")
                  : EnglishMonths[Month - 1];

    /// <summary>"२०८३ बैशाख ६" style output with Devanagari numerals.</summary>
    public string ToLongDevanagari() =>
        $"{ToDevanagari(Year)} {MonthNameNepali} {ToDevanagari(Day)}";

    /// <summary>"2083 Baishakh 6" style output with Arabic numerals.</summary>
    public string ToLongEnglish() =>
        $"{Year} {MonthNameEnglish} {Day}";

    /// <summary>ISO-like compact form "2083-05-06".</summary>
    public string ToShortString() => $"{Year:D4}-{Month:D2}-{Day:D2}";

    public override string ToString() => ToLongEnglish();

    public static BsDate Parse(string s)
    {
        ArgumentNullException.ThrowIfNull(s);
        if (!TryParse(s, out var result))
            throw new FormatException($"Cannot parse BS date '{s}'. Expected YYYY-MM-DD with a real calendar date.");
        return result;
    }

    /// <summary>
    /// Parse "YYYY-MM-DD" (or "YYYY/MM/DD"). Returns false for malformed input
    /// and for dates that do not exist in the BS 2000-2090 table.
    /// </summary>
    public static bool TryParse(string? s, out BsDate result)
    {
        result = default;
        if (string.IsNullOrWhiteSpace(s)) return false;
        var parts = s.Trim().Split('-', '/');
        if (parts.Length != 3) return false;
        if (!int.TryParse(parts[0], out int y) ||
            !int.TryParse(parts[1], out int m) ||
            !int.TryParse(parts[2], out int d))
            return false;
        if (!BsConverter.IsValidBsDate(y, m, d)) return false;
        result = new BsDate(y, m, d);
        return true;
    }

    public bool Equals(BsDate other) =>
        Year == other.Year && Month == other.Month && Day == other.Day;

    public override bool Equals(object? obj) => obj is BsDate other && Equals(other);

    public override int GetHashCode() => HashCode.Combine(Year, Month, Day);

    public int CompareTo(BsDate other)
    {
        var c = Year.CompareTo(other.Year);
        if (c != 0) return c;
        c = Month.CompareTo(other.Month);
        if (c != 0) return c;
        return Day.CompareTo(other.Day);
    }

    public static bool operator <(BsDate a, BsDate b) => a.CompareTo(b) < 0;
    public static bool operator >(BsDate a, BsDate b) => a.CompareTo(b) > 0;
    public static bool operator <=(BsDate a, BsDate b) => a.CompareTo(b) <= 0;
    public static bool operator >=(BsDate a, BsDate b) => a.CompareTo(b) >= 0;
    public static bool operator ==(BsDate a, BsDate b) => a.Equals(b);
    public static bool operator !=(BsDate a, BsDate b) => !a.Equals(b);
}
