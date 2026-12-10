using System;
using BSCalendar.Core;
using Xunit;

namespace BSCalendar.Core.Tests;

public class TithiCalculatorTests
{
    [Fact]
    public void ReferenceNewMoon_FallsWithinValidTithiRange()
    {
        var t = TithiCalculator.GetTithi(TithiCalculator.ReferenceNewMoonUtc.Date);
        Assert.InRange(t.Index, 1, 30);
    }

    [Fact]
    public void KnownFullMoon_2024_01_26_IsPurnimaAtNptNoon()
    {
        // Full moon 2024-01-25 ~17:54 UTC = 23:39 NPT, so at NPT noon the
        // Purnima tithi label falls on Jan 26 (sampler: 06:15 UTC). Jan 25
        // at NPT noon is still Shukla Chaturdashi (index 14).
        var t = TithiCalculator.GetTithi(new DateTime(2024, 1, 26));
        Assert.Equal(15, t.Index);
        Assert.True(t.IsShukla);
        Assert.Contains("Purnima", t.NameEnglish);
        Assert.Equal(14, TithiCalculator.GetTithiIndex(new DateTime(2024, 1, 25)));
    }

    [Fact]
    public void DayAfterFullMoon_IsKrishnaPaksha()
    {
        var t = TithiCalculator.GetTithi(new DateTime(2024, 1, 27));
        Assert.False(t.IsShukla);          // waning fortnight
        Assert.True(t.Index >= 16);        // Krishna paksha tithi
    }

    [Fact]
    public void TithiIndex_AlwaysInRange_ForSweptDates()
    {
        var ad = new DateTime(2024, 1, 1);
        for (int i = 0; i < 400; i++)
        {
            int idx = TithiCalculator.GetTithiIndex(ad.AddDays(i));
            Assert.InRange(idx, 1, 30);
        }
    }

    [Fact]
    public void Pre2024Dates_StillInRange()
    {
        var ad = new DateTime(2020, 1, 1);
        for (int i = 0; i < 800; i++)
            Assert.InRange(TithiCalculator.GetTithiIndex(ad.AddDays(i)), 1, 30);
    }

    [Fact]
    public void NepaliNames_ForPurnima()
    {
        var t = TithiCalculator.GetTithi(new DateTime(2024, 1, 26));
        Assert.Equal("शुक्ल पूर्णिमा", t.NameNepali);
        Assert.Equal("शुक्ल", t.PakshaNepali);
        Assert.Equal("Shukla Purnima", t.NameEnglish);
    }

    [Fact]
    public void Amavasya_Names()
    {
        // 2024-02-09 was a new moon -> index 30 (Krishna Amavasya).
        var t = TithiCalculator.GetTithi(new DateTime(2024, 2, 9));
        Assert.Equal(30, t.Index);
        Assert.False(t.IsShukla);
        Assert.Contains("Amavasya", t.NameEnglish);
    }
}
