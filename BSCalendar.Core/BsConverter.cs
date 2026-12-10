using System;

namespace BSCalendar.Core;

/// <summary>
/// Converts between Gregorian (AD) dates and Bikram Sambat (BS) dates.
///
/// Backed by a fixed per-year, per-month day-length table covering BS
/// 2000-2090, anchored at 2000-01-01 BS = 1943-04-14 AD. The table is the
/// community-verified dataset used by the `nepkit` project, which cross-checks
/// two independently maintained sources (different authors, languages and
/// conversion epochs) with no disagreements, over all 91 years.
///
/// Core is UI-framework-agnostic and has no external data dependencies.
/// </summary>
public static class BsConverter
{
    /// <summary>Earliest supported AD date (2000-01-01 BS).</summary>
    public static readonly DateTime MinAdDate = new(1943, 4, 14);

    /// <summary>BS anchor date corresponding to <see cref="MinAdDate"/>.</summary>
    public static readonly BsDate MinBsDate = new(2000, 1, 1);

    /// <summary>Last supported BS date.</summary>
    public static readonly BsDate MaxBsDate = new(2090, 12, 30);

    // Index 0 => year 2000. Each inner array is 12 month lengths for that year.
    // Source: nepkit community-verified dataset (BS 2000-2090), anchored at
    // 2000-01-01 BS = 1943-04-14 AD.
    private static readonly int[][] BsMonthLengths =
    [
        [30, 32, 31, 32, 31, 30, 30, 30, 29, 30, 29, 31], // 2000
        [31, 31, 32, 31, 31, 31, 30, 29, 30, 29, 30, 30], // 2001
        [31, 31, 32, 32, 31, 30, 30, 29, 30, 29, 30, 30], // 2002
        [31, 32, 31, 32, 31, 30, 30, 30, 29, 29, 30, 31], // 2003
        [30, 32, 31, 32, 31, 30, 30, 30, 29, 30, 29, 31], // 2004
        [31, 31, 32, 31, 31, 31, 30, 29, 30, 29, 30, 30], // 2005
        [31, 31, 32, 32, 31, 30, 30, 29, 30, 29, 30, 30], // 2006
        [31, 32, 31, 32, 31, 30, 30, 30, 29, 29, 30, 31], // 2007
        [31, 31, 31, 32, 31, 31, 29, 30, 30, 29, 29, 31], // 2008
        [31, 31, 32, 31, 31, 31, 30, 29, 30, 29, 30, 30], // 2009
        [31, 31, 32, 32, 31, 30, 30, 29, 30, 29, 30, 30], // 2010
        [31, 32, 31, 32, 31, 30, 30, 30, 29, 29, 30, 31], // 2011
        [31, 31, 31, 32, 31, 31, 29, 30, 30, 29, 30, 30], // 2012
        [31, 31, 32, 31, 31, 31, 30, 29, 30, 29, 30, 30], // 2013
        [31, 31, 32, 32, 31, 30, 30, 29, 30, 29, 30, 30], // 2014
        [31, 32, 31, 32, 31, 30, 30, 30, 29, 29, 30, 31], // 2015
        [31, 31, 31, 32, 31, 31, 29, 30, 30, 29, 30, 30], // 2016
        [31, 31, 32, 31, 31, 31, 30, 29, 30, 29, 30, 30], // 2017
        [31, 32, 31, 32, 31, 30, 30, 29, 30, 29, 30, 30], // 2018
        [31, 32, 31, 32, 31, 30, 30, 30, 29, 30, 29, 31], // 2019
        [31, 31, 31, 32, 31, 31, 30, 29, 30, 29, 30, 30], // 2020
        [31, 31, 32, 31, 31, 31, 30, 29, 30, 29, 30, 30], // 2021
        [31, 32, 31, 32, 31, 30, 30, 30, 29, 29, 30, 30], // 2022
        [31, 32, 31, 32, 31, 30, 30, 30, 29, 30, 29, 31], // 2023
        [31, 31, 31, 32, 31, 31, 30, 29, 30, 29, 30, 30], // 2024
        [31, 31, 32, 31, 31, 31, 30, 29, 30, 29, 30, 30], // 2025
        [31, 32, 31, 32, 31, 30, 30, 30, 29, 29, 30, 31], // 2026
        [30, 32, 31, 32, 31, 30, 30, 30, 29, 30, 29, 31], // 2027
        [31, 31, 32, 31, 31, 31, 30, 29, 30, 29, 30, 30], // 2028
        [31, 31, 32, 31, 32, 30, 30, 29, 30, 29, 30, 30], // 2029
        [31, 32, 31, 32, 31, 30, 30, 30, 29, 29, 30, 31], // 2030
        [30, 32, 31, 32, 31, 30, 30, 30, 29, 30, 29, 31], // 2031
        [31, 31, 32, 31, 31, 31, 30, 29, 30, 29, 30, 30], // 2032
        [31, 31, 32, 32, 31, 30, 30, 29, 30, 29, 30, 30], // 2033
        [31, 32, 31, 32, 31, 30, 30, 30, 29, 29, 30, 31], // 2034
        [30, 32, 31, 32, 31, 31, 29, 30, 30, 29, 29, 31], // 2035
        [31, 31, 32, 31, 31, 31, 30, 29, 30, 29, 30, 30], // 2036
        [31, 31, 32, 32, 31, 30, 30, 29, 30, 29, 30, 30], // 2037
        [31, 32, 31, 32, 31, 30, 30, 30, 29, 29, 30, 31], // 2038
        [31, 31, 31, 32, 31, 31, 29, 30, 30, 29, 30, 30], // 2039
        [31, 31, 32, 31, 31, 31, 30, 29, 30, 29, 30, 30], // 2040
        [31, 31, 32, 32, 31, 30, 30, 29, 30, 29, 30, 30], // 2041
        [31, 32, 31, 32, 31, 30, 30, 30, 29, 29, 30, 31], // 2042
        [31, 31, 31, 32, 31, 31, 29, 30, 30, 29, 30, 30], // 2043
        [31, 31, 32, 31, 31, 31, 30, 29, 30, 29, 30, 30], // 2044
        [31, 32, 31, 32, 31, 30, 30, 29, 30, 29, 30, 30], // 2045
        [31, 32, 31, 32, 31, 30, 30, 30, 29, 29, 30, 31], // 2046
        [31, 31, 31, 32, 31, 31, 30, 29, 30, 29, 30, 30], // 2047
        [31, 31, 32, 31, 31, 31, 30, 29, 30, 29, 30, 30], // 2048
        [31, 32, 31, 32, 31, 30, 30, 30, 29, 29, 30, 30], // 2049
        [31, 32, 31, 32, 31, 30, 30, 30, 29, 30, 29, 31], // 2050
        [31, 31, 31, 32, 31, 31, 30, 29, 30, 29, 30, 30], // 2051
        [31, 31, 32, 31, 31, 31, 30, 29, 30, 29, 30, 30], // 2052
        [31, 32, 31, 32, 31, 30, 30, 30, 29, 29, 30, 30], // 2053
        [31, 32, 31, 32, 31, 30, 30, 30, 29, 30, 29, 31], // 2054
        [31, 31, 32, 31, 31, 31, 30, 29, 30, 29, 30, 30], // 2055
        [31, 31, 32, 31, 32, 30, 30, 29, 30, 29, 30, 30], // 2056
        [31, 32, 31, 32, 31, 30, 30, 30, 29, 29, 30, 31], // 2057
        [30, 32, 31, 32, 31, 30, 30, 30, 29, 30, 29, 31], // 2058
        [31, 31, 32, 31, 31, 31, 30, 29, 30, 29, 30, 30], // 2059
        [31, 31, 32, 32, 31, 30, 30, 29, 30, 29, 30, 30], // 2060
        [31, 32, 31, 32, 31, 30, 30, 30, 29, 29, 30, 31], // 2061
        [31, 31, 31, 32, 31, 31, 29, 30, 29, 30, 29, 31], // 2062 (Hamro Patro composition: Baishakh 31)
        [31, 31, 32, 31, 31, 31, 30, 29, 30, 29, 30, 30], // 2063
        [31, 31, 32, 32, 31, 30, 30, 29, 30, 29, 30, 30], // 2064
        [31, 32, 31, 32, 31, 30, 30, 30, 29, 29, 30, 31], // 2065
        [31, 31, 31, 32, 31, 31, 29, 30, 30, 29, 29, 31], // 2066
        [31, 31, 32, 31, 31, 31, 30, 29, 30, 29, 30, 30], // 2067
        [31, 31, 32, 32, 31, 30, 30, 29, 30, 29, 30, 30], // 2068
        [31, 32, 31, 32, 31, 30, 30, 30, 29, 29, 30, 31], // 2069
        [31, 31, 31, 32, 31, 31, 29, 30, 30, 29, 30, 30], // 2070
        [31, 31, 32, 31, 31, 31, 30, 29, 30, 29, 30, 30], // 2071
        [31, 32, 31, 32, 31, 30, 30, 29, 30, 29, 30, 30], // 2072
        [31, 32, 31, 32, 31, 30, 30, 30, 29, 29, 30, 31], // 2073
        [31, 31, 31, 32, 31, 31, 30, 29, 30, 29, 30, 30], // 2074
        [31, 31, 32, 31, 31, 31, 30, 29, 30, 29, 30, 30], // 2075
        [31, 32, 31, 32, 31, 30, 30, 30, 29, 29, 30, 30], // 2076
        [31, 32, 31, 32, 31, 30, 30, 30, 29, 30, 29, 31], // 2077
        [31, 31, 31, 32, 31, 31, 30, 29, 30, 29, 30, 30], // 2078
        [31, 31, 32, 31, 31, 31, 30, 29, 30, 29, 30, 30], // 2079
        [31, 32, 31, 32, 31, 30, 30, 30, 29, 29, 30, 30], // 2080
        [31, 32, 31, 32, 31, 30, 30, 30, 29, 30, 29, 31], // 2081
        [31, 31, 32, 31, 31, 31, 30, 29, 30, 29, 30, 30], // 2082
        [31, 31, 32, 31, 31, 31, 30, 29, 30, 29, 30, 30], // 2083
        [31, 31, 32, 31, 31, 30, 30, 30, 29, 30, 30, 30], // 2084
        [31, 32, 31, 32, 30, 31, 30, 30, 29, 30, 30, 30], // 2085
        [30, 32, 31, 32, 31, 30, 30, 30, 29, 30, 30, 30], // 2086
        [31, 31, 32, 31, 31, 31, 30, 30, 29, 30, 30, 30], // 2087
        [30, 31, 32, 32, 30, 31, 30, 30, 29, 30, 30, 30], // 2088
        [30, 32, 31, 32, 31, 30, 30, 30, 29, 30, 30, 30], // 2089
        [30, 32, 31, 32, 31, 30, 30, 30, 29, 30, 30, 30], // 2090
    ];

    private const int MinYear = 2000;
    private const int MaxYear = 2090;

    // Cached cumulative offsets so conversions are O(1)/O(log n) lookups
    // instead of re-summing the table on every call (mirrors the npm
    // package's generated cumulative-offset design).
    private static readonly int[] YearOffsets = BuildYearOffsets();
    private static readonly int[][] MonthOffsets = BuildMonthOffsets();

    /// <summary>Last supported AD date (BS 2090-12-30).</summary>
    public static readonly DateTime MaxAdDate = new(2034, 4, 13);

    private static int[] BuildYearOffsets()
    {
        var offsets = new int[BsMonthLengths.Length + 1];
        for (int i = 0; i < BsMonthLengths.Length; i++)
        {
            int total = 0;
            foreach (var d in BsMonthLengths[i]) total += d;
            offsets[i + 1] = offsets[i] + total;
        }
        return offsets;
    }

    private static int[][] BuildMonthOffsets()
    {
        var result = new int[BsMonthLengths.Length][];
        for (int i = 0; i < BsMonthLengths.Length; i++)
        {
            var offsets = new int[13];
            for (int m = 0; m < 12; m++)
                offsets[m + 1] = offsets[m] + BsMonthLengths[i][m];
            result[i] = offsets;
        }
        return result;
    }

    private static int YearIndex(int bsYear) => bsYear - MinYear;

    /// <summary>Number of days in the given BS year (sum of its 12 months).</summary>
    public static int DaysInYear(int bsYear)
    {
        ValidateYear(bsYear);
        int i = YearIndex(bsYear);
        return YearOffsets[i + 1] - YearOffsets[i];
    }

    /// <summary>Number of days in the given BS month (1-12).</summary>
    public static int DaysInMonth(int bsYear, int bsMonth)
    {
        ValidateYear(bsYear);
        if (bsMonth < 1 || bsMonth > 12)
            throw new ArgumentOutOfRangeException(nameof(bsMonth), bsMonth, "Month must be 1-12.");
        return BsMonthLengths[YearIndex(bsYear)][bsMonth - 1];
    }

    /// <summary>Whether the supplied BS date actually exists in the table.</summary>
    public static bool IsValidBsDate(int bsYear, int bsMonth, int bsDay)
    {
        if (bsYear < MinYear || bsYear > MaxYear) return false;
        if (bsMonth < 1 || bsMonth > 12) return false;
        return bsDay >= 1 && bsDay <= DaysInMonth(bsYear, bsMonth);
    }

    /// <summary>Convert a Gregorian date to its Bikram Sambat equivalent.</summary>
    public static BsDate ToBs(DateTime adDate)
    {
        var ad = adDate.Date;
        if (ad < MinAdDate)
            throw new ArgumentOutOfRangeException(nameof(adDate),
                $"AD date {ad:yyyy-MM-dd} is before the supported range (>= {MinAdDate:yyyy-MM-dd}).");
        if (ad > MaxAdDate)
            throw new ArgumentOutOfRangeException(nameof(adDate),
                $"AD date {ad:yyyy-MM-dd} is after the supported range (<= {MaxAdDate:yyyy-MM-dd}).");

        int days = (ad - MinAdDate).Days;

        // Binary search: largest year offset <= days.
        int lo = 0, hi = YearOffsets.Length - 1;
        while (lo < hi)
        {
            int mid = (lo + hi + 1) / 2;
            if (YearOffsets[mid] <= days) lo = mid; else hi = mid - 1;
        }
        int yearIndex = lo;
        int dayOfYear = days - YearOffsets[yearIndex];

        var monthOffsets = MonthOffsets[yearIndex];
        int month = 1;
        while (month < 12 && monthOffsets[month] <= dayOfYear) month++;
        int day = dayOfYear - monthOffsets[month - 1] + 1;

        return new BsDate(MinYear + yearIndex, month, day);
    }

    /// <summary>Convert a Bikram Sambat date to its Gregorian equivalent.</summary>
    public static DateTime ToAd(BsDate bsDate)
    {
        if (bsDate.IsDefault)
            throw new ArgumentException("default(BsDate) is not a valid BS date.", nameof(bsDate));
        if (bsDate < MinBsDate)
            throw new ArgumentOutOfRangeException(nameof(bsDate),
                $"BS date {bsDate} is before the supported range (>= {MinBsDate}).");
        if (bsDate > MaxBsDate)
            throw new ArgumentOutOfRangeException(nameof(bsDate),
                $"BS date {bsDate} is after the supported range (<= {MaxBsDate}).");
        if (!IsValidBsDate(bsDate.Year, bsDate.Month, bsDate.Day))
            throw new ArgumentException($"BS date {bsDate} does not exist in the dataset.", nameof(bsDate));

        int days = YearOffsets[YearIndex(bsDate.Year)]
                 + MonthOffsets[YearIndex(bsDate.Year)][bsDate.Month - 1]
                 + bsDate.Day - 1;

        return MinAdDate.AddDays(days);
    }

    private static void ValidateYear(int bsYear)
    {
        if (bsYear < MinYear || bsYear > MaxYear)
            throw new ArgumentOutOfRangeException(nameof(bsYear), bsYear,
                $"Year must be within the supported range {MinYear}-{MaxYear} BS.");
    }
}
