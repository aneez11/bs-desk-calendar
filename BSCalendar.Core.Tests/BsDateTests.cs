using BSCalendar.Core;
using Xunit;

namespace BSCalendar.Core.Tests;

public class BsDateTests
{
    [Fact]
    public void ToDevanagari_RendersDigits()
    {
        Assert.Equal("२०८३", BsDate.ToDevanagari(2083));
        Assert.Equal("६", BsDate.ToDevanagari(6));
        Assert.Equal("०", BsDate.ToDevanagari(0));
    }

    [Fact]
    public void MonthNames_AreCorrect()
    {
        var bs = new BsDate(2083, 1, 1);
        Assert.Equal("Baishakh", bs.MonthNameEnglish);
        Assert.Equal("बैशाख", bs.MonthNameNepali);
        Assert.Equal("2083 Baishakh 1", bs.ToLongEnglish());
    }

    [Fact]
    public void ToLongDevanagari_UsesDevanagariNumerals()
    {
        var bs = new BsDate(2083, 5, 6);
        Assert.Equal("२०८३ भाद्र ६", bs.ToLongDevanagari());
    }

    [Fact]
    public void Parse_RoundTrips()
    {
        var bs = BsDate.Parse("2083-05-06");
        Assert.Equal(new BsDate(2083, 5, 6), bs);
        Assert.Equal("2083-05-06", bs.ToShortString());
    }

    [Fact]
    public void Equality_And_Comparison()
    {
        Assert.Equal(new BsDate(2083, 5, 6), new BsDate(2083, 5, 6));
        Assert.True(new BsDate(2083, 5, 6) < new BsDate(2083, 5, 7));
        Assert.True(new BsDate(2082, 12, 30) < new BsDate(2083, 1, 1));
    }

    [Fact]
    public void Create_EnforcesActualMonthLength()
    {
        Assert.Equal(new BsDate(2083, 2, 31), BsDate.Create(2083, 2, 31)); // Jestha 2083 has 31
        Assert.Throws<ArgumentException>(() => BsDate.Create(2083, 2, 32));
        Assert.Throws<ArgumentException>(() => BsDate.Create(2083, 13, 1));
        Assert.Throws<ArgumentException>(() => BsDate.Create(2095, 1, 1));
    }

    [Fact]
    public void Default_GuardsMonthNames()
    {
        var d = default(BsDate);
        Assert.True(d.IsDefault);
        Assert.Throws<InvalidOperationException>(() => _ = d.MonthNameNepali);
        Assert.Throws<InvalidOperationException>(() => _ = d.MonthNameEnglish);
        Assert.False(new BsDate(2083, 1, 1).IsDefault);
    }

    [Fact]
    public void TryParse_RejectsBadInput_ParseThrows()
    {
        Assert.False(BsDate.TryParse(null, out _));
        Assert.False(BsDate.TryParse("", out _));
        Assert.False(BsDate.TryParse("not-a-date", out _));
        Assert.False(BsDate.TryParse("2083-13-01", out _));
        Assert.False(BsDate.TryParse("2083-02-32", out _)); // Jestha 2083 has 31 days
        Assert.False(BsDate.TryParse("9999999999-01-01", out _)); // overflow-safe
        Assert.True(BsDate.TryParse("2083/05/06", out var slash));
        Assert.Equal(new BsDate(2083, 5, 6), slash);

        Assert.Throws<ArgumentNullException>(() => BsDate.Parse(null!));
        Assert.Throws<FormatException>(() => BsDate.Parse("2083-02-32"));
        Assert.Throws<FormatException>(() => BsDate.Parse("garbage"));
    }

    [Fact]
    public void ToDevanagari_NegativeAndMinValue()
    {
        Assert.Equal("-१२", BsDate.ToDevanagari(-12));
        Assert.Equal("-२१४७४८३६४८", BsDate.ToDevanagari(int.MinValue));
    }

    [Fact]
    public void ToDevanagari_StringOverload_ConvertsDigitsOnly()
    {
        Assert.Equal("२०८३-०५-०६", BsDate.ToDevanagari("2083-05-06"));
        Assert.Equal("no digits!", BsDate.ToDevanagari("no digits!"));
        Assert.Equal("", BsDate.ToDevanagari(""));
        Assert.Null(BsDate.ToDevanagari(null!));
    }
}

public class HolidayDataTests
{
    [Fact]
    public void Load_Default_HasHolidays()
    {
        var data = HolidayData.Default;
        Assert.NotEmpty(data.All);
    }

    [Fact]
    public void GetForDate_FindsNewYear()
    {
        var h = HolidayData.Default.GetForDate(new BsDate(2083, 1, 1));
        Assert.NotNull(h);
        Assert.Equal("Nepali New Year", h!.EnglishName);
    }

    [Fact]
    public void GetUpcoming_ReturnsNextHoliday()
    {
        var upcoming = HolidayData.Default.GetUpcoming(new BsDate(2083, 1, 2));
        Assert.NotNull(upcoming);
        Assert.True(upcoming!.Date >= new BsDate(2083, 1, 2));
    }

    // Phase 3: BS 2083 gazetted dates must map to the actual 2026 AD dates
    // (audit §3 — the placeholders were off by up to ~3 months).
    [Theory]
    [InlineData(2083, 1, 1, 2026, 4, 14, "Nepali New Year")]
    [InlineData(2083, 2, 15, 2026, 5, 29, "Republic Day")]
    [InlineData(2083, 1, 18, 2026, 5, 1, "Buddha Jayanti")]
    [InlineData(2083, 5, 13, 2026, 8, 29, "Gai Jatra")]
    [InlineData(2083, 6, 25, 2026, 10, 11, "Ghatasthapana (Dashain begins)")]
    [InlineData(2083, 7, 4, 2026, 10, 21, "Vijaya Dashami")]
    [InlineData(2083, 7, 22, 2026, 11, 8, "Laxmi Puja (Tihar)")]
    [InlineData(2083, 7, 25, 2026, 11, 11, "Bhai Tika")]
    [InlineData(2083, 10, 1, 2027, 1, 15, "Maghe Sankranti")]
    public void Holiday2083_MapsToGazettedAdDate(int y, int m, int d, int ay, int am, int ad, string name)
    {
        var bs = new BsDate(y, m, d);
        Assert.Equal(new DateTime(ay, am, ad), BsConverter.ToAd(bs));
        var h = HolidayData.Default.GetForDate(bs);
        Assert.NotNull(h);
        Assert.Equal(name, h!.EnglishName);
    }

    [Fact]
    public void AnnualHolidays_RecurInLaterYears()
    {
        var maghe2085 = HolidayData.Default.GetForDate(new BsDate(2085, 10, 1));
        Assert.NotNull(maghe2085);
        Assert.Equal(new BsDate(2085, 10, 1), maghe2085!.Date);
        Assert.Equal("Maghe Sankranti", maghe2085.EnglishName);

        var newYear2084 = HolidayData.Default.GetUpcoming(new BsDate(2083, 12, 30));
        Assert.NotNull(newYear2084);
        Assert.Equal(new BsDate(2084, 1, 1), newYear2084!.Date);
        Assert.Equal("Nepali New Year", newYear2084.EnglishName);
    }

    [Fact]
    public void GetUpcoming_AfterLastRecurrence_ReturnsNull()
    {
        Assert.Null(HolidayData.Default.GetUpcoming(new BsDate(2090, 12, 30)));
    }

    [Fact]
    public void Parse_ValidatesAndRejectsBadData()
    {
        const string dup = """{"holidays":[{"bs":"2083-01-01","en":"A","ne":"क"},{"bs":"2083-01-01","en":"B","ne":"ख"}]}""";
        Assert.Throws<System.IO.InvalidDataException>(() => HolidayData.Parse(dup));

        const string badDate = """{"holidays":[{"bs":"2083-02-32","en":"A","ne":"क"}]}""";
        Assert.Throws<System.IO.InvalidDataException>(() => HolidayData.Parse(badDate));

        const string missing = """{"holidays":[{"bs":"2083-01-01","ne":"क"}]}""";
        Assert.Throws<System.IO.InvalidDataException>(() => HolidayData.Parse(missing));

        Assert.Throws<System.IO.InvalidDataException>(() => HolidayData.Parse("not json"));
        Assert.Throws<System.IO.InvalidDataException>(() => HolidayData.Parse("""{"x":[]}"""));
    }
}
