using System;
using System.Collections.Generic;

namespace BSCalendar.Core.HamroPatro;

/// <summary>
/// Validates month-length data parsed from Hamro Patro against the Core
/// BS 2000–2090 table (mirrors the npm package's <c>verify-data.ts</c>:
/// structural checks plus a fixture diff). Returns issues; never throws.
/// Known deliberate deviations (e.g. a BS 2087 override, or the BS 2088–2090
/// projection shift described in the remediation plan) are supplied by the
/// caller via the <c>expectedOverrides</c> parameter rather than baked in.
/// </summary>
public static class BsDataValidator
{
    /// <summary>
    /// Check every parsed month-length array against the Core table for
    /// <paramref name="bsYear"/>. When <paramref name="expectedOverrides"/>
    /// contains an entry for the year, that array is the expected truth
    /// instead of the Core table row.
    /// </summary>
    public static IReadOnlyList<string> ValidateMonthLengths(
        int bsYear,
        IReadOnlyList<int[]> parsed,
        IReadOnlyDictionary<int, int[]>? expectedOverrides = null)
    {
        var issues = new List<string>();
        if (parsed is null || parsed.Count == 0)
        {
            issues.Add($"BS {bsYear}: no month-length arrays to validate.");
            return issues;
        }
        if (!BsConverter.IsValidBsDate(bsYear, 1, 1))
        {
            issues.Add($"BS {bsYear}: year outside supported range 2000-2090.");
            return issues;
        }

        int[] expected;
        if (expectedOverrides is not null && expectedOverrides.TryGetValue(bsYear, out var overrideRow))
        {
            if (overrideRow is null || overrideRow.Length != 12)
            {
                issues.Add($"BS {bsYear}: expected-override row is {(overrideRow is null ? "null" : $"length {overrideRow.Length}")}, expected 12 months.");
                return issues;
            }
            expected = overrideRow;
        }
        else
        {
            expected = new int[12];
            for (int m = 1; m <= 12; m++) expected[m - 1] = BsConverter.DaysInMonth(bsYear, m);
        }

        for (int a = 0; a < parsed.Count; a++)
        {
            var actual = parsed[a];
            if (actual is null)
            {
                issues.Add($"BS {bsYear} array #{a + 1}: null month-length array.");
                continue;
            }
            if (actual.Length != 12)
            {
                issues.Add($"BS {bsYear} array #{a + 1}: expected 12 months, got {actual.Length}.");
                continue;
            }
            for (int m = 1; m <= 12; m++)
            {
                if (actual[m - 1] != expected[m - 1])
                    issues.Add($"BS {bsYear} array #{a + 1} month {m}: Hamro={actual[m - 1]} vs expected={expected[m - 1]}.");
            }
        }
        return issues;
    }

    /// <summary>
    /// Diff a parsed year against an independently maintained fixture
    /// (one year → its 12 month lengths). Missing years in the fixture are
    /// reported so coverage gaps cannot pass silently.
    /// </summary>
    public static IReadOnlyList<string> DiffAgainstFixture(
        IReadOnlyDictionary<int, int[]> fixture,
        IReadOnlyDictionary<int, IReadOnlyList<int[]>> parsedByYear)
    {
        var issues = new List<string>();
        if (fixture is null || fixture.Count == 0)
        {
            issues.Add("Fixture is null or empty.");
            return issues;
        }
        if (parsedByYear is null)
        {
            issues.Add("Parsed data is null.");
            return issues;
        }
        foreach (var (year, expectedMonths) in fixture)
        {
            if (!parsedByYear.TryGetValue(year, out var parsed) || parsed.Count == 0)
            {
                issues.Add($"BS {year}: fixture year has no parsed data to diff.");
                continue;
            }
            issues.AddRange(ValidateMonthLengths(year, parsed,
                new Dictionary<int, int[]> { [year] = expectedMonths }));
        }
        return issues;
    }
}
