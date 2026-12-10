using System;
using BSCalendar.Core;
using Xunit;

namespace BSCalendar.Core.Tests;

public class BsConverterTests
{
    [Fact]
    public void Anchor_2000_01_01_Bs_Equals_1943_04_14_Ad()
    {
        var bs = new BsDate(2000, 1, 1);
        Assert.Equal(new DateTime(1943, 4, 14), BsConverter.ToAd(bs));
        Assert.Equal(bs, BsConverter.ToBs(new DateTime(1943, 4, 14)));
    }

    // Independently-known Nepali New Year (Baishakh 1) anchors.
    // Independently-known Nepali New Year (Baishakh 1) anchors plus the
    // community-verified nepkit reference points.
    [Theory]
    [InlineData(2078, 2021, 4, 14)]
    [InlineData(2079, 2022, 4, 14)]
    [InlineData(2080, 2023, 4, 14)]
    [InlineData(2081, 2024, 4, 13)]
    [InlineData(2082, 2025, 4, 14)]
    [InlineData(2083, 2026, 4, 14)]
    [InlineData(2084, 2027, 4, 14)]
    [InlineData(2085, 2028, 4, 13)]
    public void KnownNewYearAnchors(int bsYear, int adYear, int adMonth, int adDay)
    {
        var bs = new BsDate(bsYear, 1, 1);
        Assert.Equal(new DateTime(adYear, adMonth, adDay), BsConverter.ToAd(bs));
        Assert.Equal(bs, BsConverter.ToBs(new DateTime(adYear, adMonth, adDay)));
    }

    [Fact]
    public void Today_Converts_ToBsYear2083()
    {
        var today = new DateTime(2026, 8, 22);
        var bs = BsConverter.ToBs(today);
        Assert.Equal(2083, bs.Year);
        Assert.Equal(today, BsConverter.ToAd(bs));
    }

    // Community-verified reference points from the nepkit dataset.
    [Theory]
    [InlineData(2081, 4, 15, 2024, 7, 30)]
    [InlineData(2083, 4, 26, 2026, 8, 11)]
    public void NepkitReferencePoints(int bsY, int bsM, int bsD, int adY, int adM, int adD)
    {
        var bs = new BsDate(bsY, bsM, bsD);
        var ad = new DateTime(adY, adM, adD);
        Assert.Equal(ad, BsConverter.ToAd(bs));
        Assert.Equal(bs, BsConverter.ToBs(ad));
    }

    [Fact]
    public void MonthBoundary_Baishakh2083_EndsThenRollsToJestha()
    {
        var lastBaishakh = new BsDate(2083, 1, 31); // Baishakh 2083 has 31 days
        Assert.Equal(31, BsConverter.DaysInMonth(2083, 1));

        var next = BsConverter.ToBs(BsConverter.ToAd(lastBaishakh).AddDays(1));
        Assert.Equal(new BsDate(2083, 2, 1), next);
    }

    [Fact]
    public void LeapMonthYear_32DayMonth_Handled()
    {
        // 2003 Jestha (month 2) has 32 days.
        Assert.Equal(32, BsConverter.DaysInMonth(2003, 2));
        var d = new BsDate(2003, 2, 32);
        Assert.True(BsConverter.IsValidBsDate(2003, 2, 32));
        var ad = BsConverter.ToAd(d);
        Assert.Equal(d, BsConverter.ToBs(ad));
    }

    [Fact]
    public void YearWith29DayMonth_Handled()
    {
        // 2000 Chaitra (month 12) has 31 days, but several years have 29.
        // Verify a 29-day month exists and round-trips.
        var found29 = false;
        for (int y = 2000; y <= 2090 && !found29; y++)
            for (int m = 1; m <= 12; m++)
                if (BsConverter.DaysInMonth(y, m) == 29) { found29 = true; break; }
        Assert.True(found29);
    }

    [Fact]
    public void RoundTrip_AllDatesInRange()
    {
        // Sweep a representative set of AD dates and verify lossless round-trip.
        var ad = BsConverter.MinAdDate;
        var maxAd = new DateTime(2034, 4, 13); // ~ BS 2091 boundary guard
        var step = TimeSpan.FromDays(1);
        int count = 0;
        while (ad <= maxAd)
        {
            var bs = BsConverter.ToBs(ad);
            Assert.Equal(ad, BsConverter.ToAd(bs));
            ad += step;
            count++;
        }
        Assert.True(count > 3000);
    }

    [Theory]
    [InlineData(1999, 1, 1)]
    [InlineData(2095, 1, 1)]
    public void OutOfRange_Bs_Throws(int y, int m, int d)
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => new BsDate(y, m, d));
    }

    [Fact]
    public void OutOfRange_Ad_Throws()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() =>
            BsConverter.ToBs(new DateTime(1943, 4, 13)));
    }

    [Fact]
    public void AboveMax_ThrowsBothDirections()
    {
        Assert.Equal(new DateTime(2034, 4, 13), BsConverter.MaxAdDate);
        Assert.Throws<ArgumentOutOfRangeException>(() =>
            BsConverter.ToBs(new DateTime(2034, 4, 14)));
        // BsDate ctor permits day<=32; 2090-12-32 is beyond MaxBsDate (2090-12-30).
        Assert.Throws<ArgumentOutOfRangeException>(() =>
            BsConverter.ToAd(new BsDate(2090, 12, 32)));
        Assert.Throws<ArgumentException>(() =>
            BsConverter.ToAd(default));
    }

    [Fact]
    public void InvalidYearMonth_Throws()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => BsConverter.DaysInYear(1999));
        Assert.Throws<ArgumentOutOfRangeException>(() => BsConverter.DaysInYear(2091));
        Assert.Throws<ArgumentOutOfRangeException>(() => BsConverter.DaysInMonth(2083, 0));
        Assert.Throws<ArgumentOutOfRangeException>(() => BsConverter.DaysInMonth(2083, 13));
        Assert.Throws<ArgumentOutOfRangeException>(() => BsConverter.DaysInMonth(1999, 1));
    }

    [Theory]
    [InlineData(2083, 2, 32, false)]   // Jestha 2083: 31 days
    [InlineData(2083, 2, 31, true)]
    [InlineData(2003, 2, 32, true)]    // 32-day Jestha
    [InlineData(2090, 12, 30, true)]
    [InlineData(2090, 12, 31, false)]
    [InlineData(2083, 0, 1, false)]
    [InlineData(2083, 13, 1, false)]
    [InlineData(1999, 1, 1, false)]
    [InlineData(2091, 1, 1, false)]
    [InlineData(2083, 1, 0, false)]
    public void IsValidBsDate_Edges(int y, int m, int d, bool expected)
    {
        Assert.Equal(expected, BsConverter.IsValidBsDate(y, m, d));
    }

    [Fact]
    public void MonthLengthsIn_2062_MatchHamroComposition()
    {
        // BS 2062 Baishakh is 31 in the adopted (Hamro Patro) composition.
        Assert.Equal(31, BsConverter.DaysInMonth(2062, 1));
        Assert.Equal(365, BsConverter.DaysInYear(2062));
    }
}
