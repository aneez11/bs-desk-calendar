using System.Collections.Generic;
using BSCalendar.Core.HamroPatro;
using Xunit;

namespace BSCalendar.Core.Tests;

public class HamroPatroTests
{
    // Synthetic RSC-style payload shaped like Hamro Patro's served data:
    // daysInMonth per year, day records with patroEvent + panchanga tithi.
    private const string Payload2083 = """
        {"daysInMonth":[31,31,32,31,31,31,30,29,30,29,30,30],"days":[
          {"date":"2083-01-01","patroEvent":"Nepali New Year","tithi":"Shukla Pratipada","tithiNe":"शुक्ल प्रतिपदा"},
          {"date":"2083-07-22","patroEvent":"Laxmi Puja","eventNe":"लक्ष्मी पूजा","tithi":"Krishna Amavasya","tithiNe":"कृष्ण अमावस्या"},
          {"date":"2083-07-23","tithi":"Shukla Pratipada"}
        ]}
        """;

    [Fact]
    public void Parse_ExtractsMonthLengthsAndDays()
    {
        var result = HamroPatroParser.Parse(Payload2083);
        Assert.Empty(result.Issues);
        Assert.Single(result.MonthLengths);
        Assert.Equal(new[] { 31, 31, 32, 31, 31, 31, 30, 29, 30, 29, 30, 30 }, result.MonthLengths[0]);

        Assert.Equal(3, result.Days.Count);
        Assert.Equal("2083-01-01", result.Days[0].IsoDate);
        Assert.Equal("Nepali New Year", result.Days[0].EventEnglish);
        Assert.Equal("शुक्ल प्रतिपदा", result.Days[0].TithiNepali);
        Assert.Equal("लक्ष्मी पूजा", result.Days[1].EventNepali);
        Assert.Null(result.Days[2].EventEnglish); // ordinary day, no event
    }

    [Fact]
    public void Parse_UnescapesRscPayload()
    {
        const string escaped = "{\\\"daysInMonth\\\":[31,31,32,31,31,31,30,29,30,29,30,30],\\\"days\\\":[{\\\"date\\\":\\\"2083-01-01\\\",\\\"patroEvent\\\":\\\"Nepali New Year\\\"}]}";
        var result = HamroPatroParser.Parse(escaped);
        Assert.Single(result.MonthLengths);
        Assert.Single(result.Days);
        Assert.Equal("Nepali New Year", result.Days[0].EventEnglish);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("total garbage {{{")]
    public void Parse_NeverThrowsOnBadInput(string? payload)
    {
        var result = HamroPatroParser.Parse(payload);
        Assert.NotEmpty(result.Issues);
    }

    [Fact]
    public void Validator_AcceptsMatching2083()
    {
        var result = HamroPatroParser.Parse(Payload2083);
        Assert.Empty(BsDataValidator.ValidateMonthLengths(2083, result.MonthLengths));
    }

    [Fact]
    public void Validator_FlagsMonthMismatch()
    {
        var parsed = new List<int[]> { new[] { 30, 31, 32, 31, 31, 31, 30, 29, 30, 29, 30, 30 } }; // Baishakh 30 != 31
        var issues = BsDataValidator.ValidateMonthLengths(2083, parsed);
        Assert.Contains(issues, i => i.Contains("month 1"));
    }

    [Fact]
    public void Validator_OverrideReplacesCoreRow()
    {
        // BS 2087-style override: caller-supplied expected row wins over Core.
        var overrideRow = new[] { 30, 31, 32, 31, 31, 31, 30, 30, 29, 30, 30, 30 };
        var parsed = new List<int[]> { overrideRow };
        var overrides = new Dictionary<int, int[]> { [2087] = overrideRow };
        Assert.Empty(BsDataValidator.ValidateMonthLengths(2087, parsed, overrides));
        Assert.NotEmpty(BsDataValidator.ValidateMonthLengths(2087, parsed)); // Core row differs
    }

    [Fact]
    public void Validator_BadYearAndEmptyReported()
    {
        Assert.NotEmpty(BsDataValidator.ValidateMonthLengths(1999, new List<int[]> { new int[12] }));
        Assert.NotEmpty(BsDataValidator.ValidateMonthLengths(2083, new List<int[]>()));
    }

    [Fact]
    public void DiffAgainstFixture_MatchingData_HasNoIssues()
    {
        var row2083 = new[] { 31, 31, 32, 31, 31, 31, 30, 29, 30, 29, 30, 30 };
        var fixture = new Dictionary<int, int[]> { [2083] = row2083 };
        var parsed = new Dictionary<int, IReadOnlyList<int[]>> { [2083] = new List<int[]> { row2083 } };
        Assert.Empty(BsDataValidator.DiffAgainstFixture(fixture, parsed));
    }

    [Fact]
    public void Validator_NullAndMalformedInputs_ReportIssuesNeverThrow()
    {
        // "Never throws" contract (BsDataValidator), nulls included.
        Assert.NotEmpty(BsDataValidator.ValidateMonthLengths(2083,
            new List<int[]> { null! }));
        Assert.NotEmpty(BsDataValidator.ValidateMonthLengths(2083,
            new List<int[]> { new int[12] },
            new Dictionary<int, int[]> { [2083] = null! }));
        Assert.NotEmpty(BsDataValidator.ValidateMonthLengths(2083,
            new List<int[]> { new int[12] },
            new Dictionary<int, int[]> { [2083] = new int[11] }));
        Assert.NotEmpty(BsDataValidator.DiffAgainstFixture(null!, new Dictionary<int, IReadOnlyList<int[]>>()));
        Assert.NotEmpty(BsDataValidator.DiffAgainstFixture(
            new Dictionary<int, int[]> { [2083] = new int[12] }, null!));
    }

    [Fact]
    public void DiffAgainstFixture_ReportsMissingYear()
    {
        var fixture = new Dictionary<int, int[]> { [2083] = new[] { 31, 31, 32, 31, 31, 31, 30, 29, 30, 29, 30, 30 } };
        var issues = BsDataValidator.DiffAgainstFixture(fixture, new Dictionary<int, IReadOnlyList<int[]>>());
        Assert.Contains(issues, i => i.Contains("2083"));
    }

    [Fact]
    public void Extractor_ProducesHolidaysForYear()
    {
        var parsed = HamroPatroParser.Parse(Payload2083);
        var extraction = HamroHolidayExtractor.Extract(parsed, 2083);
        Assert.Equal(2, extraction.Holidays.Count);
        Assert.Equal(new BsDate(2083, 7, 22), extraction.Holidays[1].Date);
        Assert.Equal("लक्ष्मी पूजा", extraction.Holidays[1].NepaliName);
    }

    [Fact]
    public void Extractor_SkipsBadAndForeignDates()
    {
        var manual = new HamroParseResult(
            MonthLengths: new List<int[]>(),
            Days: new List<HamroDayRecord>
            {
                new("2083-02-32", "Bogus Day", null, null, null),   // Jestha 2083 has 31 days
                new("2084-01-01", "Next Year Day", null, null, null),
                new("2083-01-01", null, null, null, null),          // no event: silently skipped
            },
            Issues: new List<string>());
        var extraction = HamroHolidayExtractor.Extract(manual, 2083);
        Assert.Empty(extraction.Holidays);
        Assert.Equal(2, extraction.Issues.Count);
    }
}
