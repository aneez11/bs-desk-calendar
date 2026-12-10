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
    public void KnownFullMoon_2024_01_25_IsPurnima_Shukla15()
    {
        // 2024-01-11 new moon; 2024-01-25 is a full moon (Purnima).
        var t = TithiCalculator.GetTithi(new DateTime(2024, 1, 25));
        Assert.Equal(15, t.Index);
        Assert.True(t.IsShukla);
        Assert.Contains("Purnima", t.NameEnglish);
    }

    [Fact]
    public void DayAfterFullMoon_IsKrishnaPaksha()
    {
        var t = TithiCalculator.GetTithi(new DateTime(2024, 1, 26));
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
}
