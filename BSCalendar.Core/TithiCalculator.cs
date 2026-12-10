using System;

namespace BSCalendar.Core;

/// <summary>
/// Computes the lunar day (tithi) for a given Gregorian date.
///
/// This uses a mean-motion approximation: a fixed reference new moon
/// (amavasya) plus the mean synodic month length. It is deterministic and
/// fully offline, making it suitable for unit testing, but it does NOT model
/// the solar/lunar equation of center, so the result can drift by a tithi
/// from the astronomically exact value near month boundaries. For a v1 widget
/// this is an acceptable approximation; swap in a rigorous ephemeris later if
/// higher accuracy is required (see plan Phase 5).
/// </summary>
public static class TithiCalculator
{
    /// <summary>Mean synodic month in days (29.530588853).</summary>
    public const double SynodicMonthDays = 29.530588853;

    /// <summary>
    /// Reference new moon (amavasya) used as the epoch for tithi computation.
    /// 2024-01-11 11:57 UTC was a verifiable new moon.
    /// </summary>
    public static readonly DateTime ReferenceNewMoonUtc =
        new(2024, 1, 11, 11, 57, 0, DateTimeKind.Utc);

    // Shukla (waxing) tithi names, index 1-15.
    private static readonly (string Ne, string En)[] Shukla =
    [
        ("प्रतिपदा", "Pratipada"), ("द्वितीया", "Dwitiya"), ("तृतीया", "Tritiya"),
        ("चतुर्थी", "Chaturthi"), ("पञ्चमी", "Panchami"), ("षष्ठी", "Shashthi"),
        ("सप्तमी", "Saptami"), ("अष्टमी", "Ashtami"), ("नवमी", "Navami"),
        ("दशमी", "Dashami"), ("एकादशी", "Ekadashi"), ("द्वादशी", "Dwadashi"),
        ("त्रयोदशी", "Trayodashi"), ("चतुर्दशी", "Chaturdashi"), ("पूर्णिमा", "Purnima"),
    ];

    // Krishna (waning) tithi names, index 16-30.
    private static readonly (string Ne, string En)[] Krishna =
    [
        ("प्रतिपदा", "Pratipada"), ("द्वितीया", "Dwitiya"), ("तृतीया", "Tritiya"),
        ("चतुर्थी", "Chaturthi"), ("पञ्चमी", "Panchami"), ("षष्ठी", "Shashthi"),
        ("सप्तमी", "Saptami"), ("अष्टमी", "Ashtami"), ("नवमी", "Navami"),
        ("दशमी", "Dashami"), ("एकादशी", "Ekadashi"), ("द्वादशी", "Dwadashi"),
        ("त्रयोदशी", "Trayodashi"), ("चतुर्दशी", "Chaturdashi"), ("अमावस्या", "Amavasya"),
    ];

    /// <summary>
    /// The tithi (1-30) for the given date. 1-15 = Shukla (waxing),
    /// 16-30 = Krishna (waning); 15 = Purnima, 30 = Amavasya.
    /// </summary>
    public static int GetTithiIndex(DateTime adDate)
    {
        // Sample at Nepal local noon (12:00 NPT = 06:15 UTC) so the tithi
        // label matches the Nepali calendar day. Mean-motion approximation:
        // can still differ by one tithi from the exact panchanga near
        // boundaries (see class remarks).
        var moment = new DateTime(adDate.Year, adDate.Month, adDate.Day, 6, 15, 0, DateTimeKind.Utc);
        double elapsed = (moment - ReferenceNewMoonUtc).TotalDays;
        double phase = elapsed % SynodicMonthDays;
        if (phase < 0) phase += SynodicMonthDays;
        int index = (int)(phase / SynodicMonthDays * 30) + 1;
        if (index > 30) index = 30;
        return index;
    }

    /// <summary>
    /// Full tithi information for the given date, with Nepali and English names
    /// and the paksha (fornight) it belongs to.
    /// </summary>
    public static TithiInfo GetTithi(DateTime adDate)
    {
        int index = GetTithiIndex(adDate);
        bool isShukla = index <= 15;
        var (ne, en) = isShukla ? Shukla[index - 1] : Krishna[index - 16];
        string pakshaNe = isShukla ? "शुक्ल" : "कृष्ण";
        string pakshaEn = isShukla ? "Shukla" : "Krishna";
        return new TithiInfo(
            Index: index,
            IsShukla: isShukla,
            PakshaNepali: pakshaNe,
            PakshaEnglish: pakshaEn,
            NameNepali: $"{pakshaNe} {ne}",
            NameEnglish: $"{pakshaEn} {en}");
    }
}

/// <summary>Describes a single lunar tithi.</summary>
public readonly record struct TithiInfo
{
    public int Index { get; }
    public bool IsShukla { get; }
    public string PakshaNepali { get; }
    public string PakshaEnglish { get; }
    public string NameNepali { get; }
    public string NameEnglish { get; }

    public TithiInfo(int Index, bool IsShukla, string PakshaNepali, string PakshaEnglish,
        string NameNepali, string NameEnglish)
    {
        this.Index = Index;
        this.IsShukla = IsShukla;
        this.PakshaNepali = PakshaNepali;
        this.PakshaEnglish = PakshaEnglish;
        this.NameNepali = NameNepali;
        this.NameEnglish = NameEnglish;
    }

    public override string ToString() => NameEnglish;
}
