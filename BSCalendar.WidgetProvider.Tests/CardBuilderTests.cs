using System;
using BSCalendar.WidgetProvider;
using Xunit;

namespace BSCalendar.WidgetProvider.Tests;

public class CardBuilderTests
{
    // Default JsonSerializer escapes non-ASCII as \uXXXX; assert on decoded text.
    private static string AllText(string json)
    {
        using var doc = System.Text.Json.JsonDocument.Parse(json);
        var parts = new System.Collections.Generic.List<string>();
        foreach (var el in doc.RootElement.GetProperty("body").EnumerateArray())
            if (el.TryGetProperty("text", out var t)) parts.Add(t.GetString() ?? "");
        return string.Join("\n", parts);
    }

    [Fact]
    public void BuildCardJson_LaxmiPujaDay_ShowsTodayHoliday()
    {
        // 2026-11-08 = BS 2083-07-22 (Laxmi Puja, gazetted).
        string json = CardBuilder.BuildCardJson(new DateTime(2026, 11, 8));
        string text = AllText(json);
        Assert.Contains("AdaptiveCard", json);
        Assert.Contains("लक्ष्मी पूजा", text);
        Assert.Contains("आज:", text); // today-holiday line
    }

    [Fact]
    public void BuildCardJson_OrdinaryDay_ShowsNextHoliday()
    {
        // 2026-04-15 = BS 2083-01-02; next holiday is Buddha Jayanti (01-18).
        string text = AllText(CardBuilder.BuildCardJson(new DateTime(2026, 4, 15)));
        Assert.Contains("अर्को:", text);
        Assert.Contains("बुद्ध जयन्ती", text);
    }

    [Fact]
    public void BuildCardJson_IsValidJsonWithBody()
    {
        string json = CardBuilder.BuildCardJson(new DateTime(2026, 4, 14));
        using var doc = System.Text.Json.JsonDocument.Parse(json);
        Assert.Equal("AdaptiveCard", doc.RootElement.GetProperty("type").GetString());
        Assert.True(doc.RootElement.GetProperty("body").GetArrayLength() >= 2);
    }
}
