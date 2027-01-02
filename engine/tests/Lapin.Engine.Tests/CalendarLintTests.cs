using System.Runtime.CompilerServices;
using System.Text.RegularExpressions;

namespace Lapin.Engine.Tests;

/// <summary>
/// A lint over the tests' own sources (audit 02.01.2027, P13): a test that gives a date a document or task expires by, still in the
/// future but before 2090, and no <c>today</c> of its own, passes until that day comes and then fails, as the CDE permit valid until
/// 2027-01-01 did on 02.01.2027. Such a test gives its own <c>today</c>, or a date from 2090 on.
/// </summary>
public partial class CalendarLintTests
{
    static string Here([CallerFilePath] string here = "") => Path.GetDirectoryName(here)!;

    [GeneratedRegex(@"(?:\[""|\b)(validUntil|validTo|expires|expiresOn|expiry|deadline|dueDate|until)(?:""\])?\s*[:=]\s*""((?:19|20)\d\d-\d\d-\d\d)""")]
    private static partial Regex Bound();

    [GeneratedRegex(@"^\s*\[(Fact|Theory)\b")]
    private static partial Regex TestStart();

    [GeneratedRegex(@"today", RegexOptions.IgnoreCase)]
    private static partial Regex Today();

    /// <summary>The places a date will turn from the future to the past under a test that does not say what today is.</summary>
    public static List<string> Bombs(string dir, DateOnly today)
    {
        var found = new List<string>();
        foreach (var file in Directory.GetFiles(dir, "*.cs", SearchOption.AllDirectories).Where(f => !f.Contains($"{Path.DirectorySeparatorChar}obj{Path.DirectorySeparatorChar}") && !f.Contains($"{Path.DirectorySeparatorChar}bin{Path.DirectorySeparatorChar}")))
        {
            var lines = File.ReadAllLines(file);
            var starts = Enumerable.Range(0, lines.Length).Where(i => TestStart().IsMatch(lines[i])).ToList();
            for (var i = 0; i < lines.Length; i++)
                foreach (Match m in Bound().Matches(lines[i]))
                {
                    if (!DateOnly.TryParseExact(m.Groups[2].Value, "yyyy-MM-dd", out var d) || d <= today || d.Year >= 2090) continue;
                    var from = starts.LastOrDefault(s => s <= i, 0);
                    var to = starts.FirstOrDefault(s => s > i, lines.Length);
                    if (Enumerable.Range(from, to - from).Any(k => Today().IsMatch(lines[k]))) continue;
                    found.Add($"{Path.GetFileName(file)}:{i + 1}: {m.Groups[1].Value} {m.Groups[2].Value}");
                }
        }
        return found;
    }

    [Fact]
    public void No_test_gives_an_expiry_date_in_the_near_future_without_its_own_today()
    {
        var bombs = Bombs(Here(), DateOnly.FromDateTime(DateTime.Today));
        Assert.True(bombs.Count == 0, "Tests that will fail when the calendar reaches their date (give the test its own today, or a date from 2090 on):\n" + string.Join("\n", bombs));
    }

    [Fact]
    public void The_lint_finds_the_permit_that_expired_on_the_first_of_January()
    {
        var dir = Directory.CreateTempSubdirectory("calendar-lint").FullName;
        try
        {
            File.WriteAllText(Path.Combine(dir, "A.cs"), """
                class A
                {
                    [Fact]
                    public void Bound() => Add(f, new JsonObject { ["type"] = "aviz", ["validUntil"] = "2027-01-01" });

                    [Fact]
                    public void Given() => Add(f, new JsonObject { ["validUntil"] = "2027-01-01", ["today"] = "2026-06-01" });

                    [Fact]
                    public void Far() => Add(f, new JsonObject { ["validUntil"] = "2099-01-01" });
                }
                """);
            Assert.Equal(["A.cs:4: validUntil 2027-01-01"], Bombs(dir, new DateOnly(2026, 12, 31)));
            Assert.Empty(Bombs(dir, new DateOnly(2027, 1, 2)));
        }
        finally { Directory.Delete(dir, true); }
    }
}
