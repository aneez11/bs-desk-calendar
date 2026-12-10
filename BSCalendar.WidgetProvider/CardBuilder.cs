using System;
using System.Text.Json;
using System.Text.Json.Nodes;
using BSCalendar.Core;

namespace BSCalendar.WidgetProvider;

/// <summary>
/// Builds the Widgets-board Adaptive Card JSON from <c>BSCalendar.Core</c>.
/// BS date is rendered large, AD date subtle, followed by tithi and the
/// next upcoming holiday. All values come from Core — no duplicated logic.
/// </summary>
public static class CardBuilder
{
    public static string BuildCardJson(DateTime adDate)
    {
        var bs = BsConverter.ToBs(adDate);
        var tithi = TithiCalculator.GetTithi(adDate);
        var holiday = HolidayData.Default.GetForDate(bs);
        var upcoming = HolidayData.Default.GetUpcoming(bs);

        var body = new JsonArray();

        body.Add(TextBlock(bs.ToLongDevanagari(), "ExtraLarge", "Bolder"));
        body.Add(TextBlock($"{adDate:dddd, MMMM d, yyyy}  ({bs.ToLongEnglish()})", "Small", subtle: true));

        var tithiText = $"तिथि: {tithi.NameNepali}";
        body.Add(TextBlock(tithiText, "Medium"));

        string holidayLine;
        if (holiday is not null)
            holidayLine = $"आज: {holiday.NepaliName}";
        else if (upcoming is not null)
            holidayLine = $"अर्को: {upcoming.NepaliName} ({upcoming.Date.ToLongDevanagari()})";
        else
            holidayLine = string.Empty;

        if (!string.IsNullOrEmpty(holidayLine))
            body.Add(TextBlock(holidayLine, "Medium", "Bolder", color: "Attention"));

        var card = new JsonObject
        {
            ["$schema"] = "http://adaptivecards.io/schemas/adaptive-card.json",
            ["type"] = "AdaptiveCard",
            ["version"] = "1.4",
            ["body"] = body
        };

        return card.ToJsonString(new JsonSerializerOptions { WriteIndented = false });
    }

    private static JsonObject TextBlock(string text, string size, string? weight = null, bool subtle = false, string? color = null)
    {
        var node = new JsonObject
        {
            ["type"] = "TextBlock",
            ["text"] = text,
            ["size"] = size,
            ["wrap"] = true,
            ["isSubtle"] = subtle
        };
        if (weight is not null) node["weight"] = weight;
        if (color is not null) node["color"] = color;
        return node;
    }
}
