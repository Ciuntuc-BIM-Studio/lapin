using System.Text.Json.Nodes;
using Lapin.Analysis;
using Lapin.Analysis.Solver;

namespace Lapin.Engine.Tests;

/// <summary>
/// The combinations (docs/plan-fem.md §8.5), EN 1990 Annex A1 with its recommended values: with G1, G2, Q-A, S and W each
/// holding a load, the fundamental combination with each variable case leading (1.35 G + 1.5 Q1 + 1.5 ψ0 Qi), the permanent
/// cases alone, the wind with the permanent ones favourable, and the characteristic, frequent and quasi-permanent ones;
/// keys stable, zero factors left out, an empty case left out and said.
/// </summary>
public class CombinationTests
{
    static (Fixture F, Dictionary<string, string> Ids) Loaded(params string[] codes)
    {
        var f = LoadCaseTests.F();
        f.Run("analysis.defaultCases", []);
        var ids = new[] { "G1", "G2", "Q-A", "S", "W" }.ToDictionary(c => c, c => LoadCaseTests.IdOf(f, c));
        foreach (var code in codes)
            f.Run("analysis.addAreaLoad", new JsonObject
            {
                ["storeyId"] = f.Storey, ["points"] = new JsonArray(new JsonArray(0, 0), new JsonArray(1, 0), new JsonArray(1, 1), new JsonArray(0, 1)),
                ["value"] = 1, ["caseId"] = ids[code],
            });
        return (f, ids);
    }

    static (Dictionary<string, JsonObject> ByKey, List<string> Keys, List<string> Notes) Combinations(Fixture f)
    {
        var r = f.Session.Query("analysis.combinations", [])!.AsObject();
        var list = r["combinations"]!.AsArray().Select(c => c!.AsObject()).ToList();
        return (list.ToDictionary(c => (string)c["key"]!), list.Select(c => (string)c["key"]!).ToList(), r["notes"]!.AsArray().Select(n => (string)n!).ToList());
    }

    static Dictionary<string, double> Factors(JsonObject c) => c["factors"]!.AsArray().ToDictionary(x => (string)x!["code"]!, x => (double)x!["factor"]!);

    [Fact]
    public void Five_cases_make_the_EN_1990_combinations_with_their_factors_and_stable_keys()
    {
        var (f, id) = Loaded("G1", "G2", "Q-A", "S", "W");
        var (c, keys, notes) = Combinations(f);
        Assert.Equal(
        [
            $"uls/{id["Q-A"]}", $"uls/{id["S"]}", $"uls/{id["W"]}", "uls/permanent", "uls/wind-uplift",
            $"slsc/{id["Q-A"]}", $"slsc/{id["S"]}", $"slsc/{id["W"]}",
            $"slsf/{id["Q-A"]}", $"slsf/{id["S"]}", $"slsf/{id["W"]}",
            "slsq",
        ], keys);
        Assert.Equal(5, c.Values.Count(x => (string?)x["kind"] == "uls"));
        Assert.Equal(3, c.Values.Count(x => (string?)x["kind"] == "sls-characteristic"));
        Assert.Equal(3, c.Values.Count(x => (string?)x["kind"] == "sls-frequent"));
        Assert.Equal(1, c.Values.Count(x => (string?)x["kind"] == "sls-quasi"));

        // ULS, 6.10: 1.35 G + 1.5 Q1 + 1.5 ψ0 Qi (ψ0: A 0.7, snow 0.5, wind 0.6).
        var qa = c[$"uls/{id["Q-A"]}"];
        Assert.Equal("1.35 G1 + 1.35 G2 + 1.5 Q-A + 0.75 S + 0.9 W", (string?)qa["name"]);
        Assert.Equal(new Dictionary<string, double> { ["G1"] = 1.35, ["G2"] = 1.35, ["Q-A"] = 1.5, ["S"] = 0.75, ["W"] = 0.9 }, Factors(qa));
        Assert.Equal(id["Q-A"], (string?)qa["factors"]![2]!["caseId"]);
        Assert.Equal("1.35 G1 + 1.35 G2 + 1.05 Q-A + 1.5 S + 0.9 W", (string?)c[$"uls/{id["S"]}"]["name"]);
        Assert.Equal("1.35 G1 + 1.35 G2 + 1.05 Q-A + 0.75 S + 1.5 W", (string?)c[$"uls/{id["W"]}"]["name"]);
        Assert.Equal("1.35 G1 + 1.35 G2", (string?)c["uls/permanent"]["name"]);
        Assert.Equal(new Dictionary<string, double> { ["G1"] = 1.0, ["G2"] = 1.0, ["W"] = 1.5 }, Factors(c["uls/wind-uplift"]));
        Assert.Equal("G1 + G2 + 1.5 W", (string?)c["uls/wind-uplift"]["name"]);

        // SLS characteristic: G + Q1 + ψ0 Qi.
        Assert.Equal("G1 + G2 + Q-A + 0.5 S + 0.6 W", (string?)c[$"slsc/{id["Q-A"]}"]["name"]);
        Assert.Equal("G1 + G2 + 0.7 Q-A + S + 0.6 W", (string?)c[$"slsc/{id["S"]}"]["name"]);
        // SLS frequent: G + ψ1 Q1 + ψ2 Qi (ψ2 of snow and wind 0: left out).
        Assert.Equal(new Dictionary<string, double> { ["G1"] = 1, ["G2"] = 1, ["Q-A"] = 0.5 }, Factors(c[$"slsf/{id["Q-A"]}"]));
        Assert.Equal("G1 + G2 + 0.3 Q-A + 0.2 S", (string?)c[$"slsf/{id["S"]}"]["name"]);
        Assert.Equal("G1 + G2 + 0.3 Q-A + 0.2 W", (string?)c[$"slsf/{id["W"]}"]["name"]);
        // SLS quasi-permanent: G + ψ2 Qi.
        Assert.Equal("G1 + G2 + 0.3 Q-A", (string?)c["slsq"]["name"]);
        Assert.Contains(notes, n => n.StartsWith("Indicative"));

        // Asked again, the same keys and names.
        Assert.Equal(keys, Combinations(f).Keys);
    }

    [Fact]
    public void An_empty_case_is_left_out_and_said()
    {
        var (f, id) = Loaded("G1", "Q-A");
        var (c, keys, notes) = Combinations(f);
        Assert.Equal([$"uls/{id["Q-A"]}", "uls/permanent", $"slsc/{id["Q-A"]}", $"slsf/{id["Q-A"]}", "slsq"], keys);
        Assert.Equal("1.35 G1 + 1.5 Q-A", (string?)c[$"uls/{id["Q-A"]}"]["name"]);
        Assert.Equal("G1 + 0.3 Q-A", (string?)c["slsq"]["name"]);
        foreach (var code in new[] { "G2", "S", "W" }) Assert.Contains(notes, n => n.Contains($"„{code}” holds nothing"));
        // A case's own ψ is the one used.
        f.Run("analysis.updateCase", new JsonObject { ["id"] = id["Q-A"], ["psi"] = new JsonObject { ["0"] = 0.7, ["1"] = 0.5, ["2"] = 0.6 } });
        Assert.Equal("G1 + 0.6 Q-A", (string?)Combinations(f).ByKey["slsq"]["name"]);
    }

    [Fact]
    public void A_variable_case_without_a_category_takes_As_factors_and_the_report_says_so()
    {
        var (f, id) = Loaded("G1");
        var q = (string)f.Run("analysis.addCase", new JsonObject { ["name"] = "Equipment", ["code"] = "Q1", ["actionType"] = "VARIABLE_Q", ["actionSource"] = "USERDEFINED" })!["id"]!;
        f.Run("analysis.addPointLoad", new JsonObject { ["storeyId"] = f.Storey, ["at"] = new JsonArray(0.5, 0.5), ["value"] = 3, ["caseId"] = q });
        var (c, _, notes) = Combinations(f);
        Assert.Equal("G1 + 0.5 Q1", (string?)c[$"slsf/{q}"]["name"]);
        Assert.Contains(notes, n => n.Contains("„Q1” has no category"));
    }

    static (Fixture F, string Q) ThreeZones(string? patterns = null)
    {
        var (f, id) = Loaded("G1", "G2");
        var q = id["Q-A"];
        var update = new JsonObject { ["id"] = q, ["zoneGroup"] = new JsonArray("L", "C", "R") };
        if (patterns != null) update["zonePatterns"] = patterns;
        f.Run("analysis.updateCase", update);
        foreach (var (zone, x) in new[] { ("L", 1.0), ("C", 2.0), ("R", 3.0) })
            f.Run("analysis.addPointLoad", new JsonObject { ["storeyId"] = f.Storey, ["at"] = new JsonArray(x, 1), ["value"] = 1, ["caseId"] = q, ["zone"] = zone });
        return (f, q);
    }

    [Fact]
    public void A_zoned_variable_case_leads_in_the_EN_1992_5_1_3_arrangements_by_default()
    {
        var (f, q) = ThreeZones();
        var (c, keys, notes) = Combinations(f);

        // EN 1992-1-1 5.1.3 (simplified): all zones (the case's own key, as before zones), alternate zones (L+R, then C), and any
        // two adjacent zones (L+C, C+R); five ULS arrangements, not 2^3.
        Assert.Equal(
        [
            $"uls/{q}", $"uls/{q}:L+R", $"uls/{q}:C", $"uls/{q}:L+C", $"uls/{q}:C+R",
            "uls/permanent", $"slsc/{q}", $"slsf/{q}", "slsq",
        ], keys);
        Assert.Equal(new Dictionary<string, double> { ["G1"] = 1.35, ["G2"] = 1.35, ["Q-A:L"] = 1.5, ["Q-A:C"] = 1.5, ["Q-A:R"] = 1.5 }, Factors(c[$"uls/{q}"]));
        // An unloaded zone is left out, the permanent cases stay at γG,sup on every span (5.1.3's recommended choice).
        Assert.Equal(new Dictionary<string, double> { ["G1"] = 1.35, ["G2"] = 1.35, ["Q-A:C"] = 1.5 }, Factors(c[$"uls/{q}:C"]));
        Assert.Equal(new Dictionary<string, double> { ["G1"] = 1.35, ["G2"] = 1.35, ["Q-A:L"] = 1.5, ["Q-A:C"] = 1.5 }, Factors(c[$"uls/{q}:L+C"]));

        // The serviceability combinations load every zone; the note says so, and counts the arrangements.
        Assert.Equal(new Dictionary<string, double> { ["G1"] = 1, ["G2"] = 1, ["Q-A:L"] = 0.3, ["Q-A:C"] = 0.3, ["Q-A:R"] = 0.3 }, Factors(c["slsq"]));
        Assert.Equal("G1 + G2 + 0.3 Q-A:L + 0.3 Q-A:C + 0.3 Q-A:R", (string?)c["slsq"]["name"]);
        var note = Assert.Single(notes, n => n.Contains("pattern-loaded"));
        Assert.Contains("EN 1992-1-1 5.1.3", note);
        Assert.Contains(": 5 combinations.", note);
        Assert.Contains("Elsewhere all its zones are loaded", note);
    }

    [Fact]
    public void A_zoned_case_takes_every_arrangement_when_asked()
    {
        var (f, q) = ThreeZones(LoadCases.PatternsAll);
        var (c, keys, notes) = Combinations(f);

        // 2^3 − 1: each non-empty subset of the zones, the full one keeping the case's own key.
        Assert.Equal(
        [
            $"uls/{q}", $"uls/{q}:L", $"uls/{q}:C", $"uls/{q}:L+C", $"uls/{q}:R", $"uls/{q}:L+R", $"uls/{q}:C+R",
            "uls/permanent", $"slsc/{q}", $"slsf/{q}", "slsq",
        ], keys);
        Assert.Equal(new Dictionary<string, double> { ["G1"] = 1.35, ["G2"] = 1.35, ["Q-A:L"] = 1.5 }, Factors(c[$"uls/{q}:L"]));
        Assert.Contains(notes, n => n.Contains("(every arrangement): 7 combinations."));
    }

    [Fact]
    public void The_arrangements_of_five_zones_by_5_1_3()
    {
        var zones = new[] { "A", "B", "C", "D", "E" };
        var made = Lapin.Analysis.Combinations.Arrangements(zones, LoadCases.PatternsAdjacent).Select(a => string.Join("+", a)).ToList();
        Assert.Equal(["A+B+C+D+E", "A+C+E", "B+D", "A+B", "B+C", "C+D", "D+E"], made);
        Assert.Equal(31, Lapin.Analysis.Combinations.Arrangements(zones, LoadCases.PatternsAll).Count);
        // One zone, or two: no arrangement twice.
        Assert.Equal(["A"], Lapin.Analysis.Combinations.Arrangements(["A"], LoadCases.PatternsAdjacent).Select(a => string.Join("+", a)));
        Assert.Equal(["A+B", "A", "B"], Lapin.Analysis.Combinations.Arrangements(["A", "B"], LoadCases.PatternsAdjacent).Select(a => string.Join("+", a)));
    }

    [Fact]
    public void A_case_refuses_an_unknown_zone_pattern()
    {
        var (f, id) = Loaded("G1");
        var ex = Assert.ThrowsAny<Exception>(() => f.Run("analysis.updateCase", new JsonObject { ["id"] = id["Q-A"], ["zoneGroup"] = new JsonArray("L", "R"), ["zonePatterns"] = "some" }));
        Assert.Contains("en1992", ex.Message);
    }

    // A user's combination that names a zoned case: the Combinations tab lists it, and its edit form is filled, with the case and
    // the factor the user entered (the combination's own list); the solver is given the case's zone sub-cases.
    [Fact]
    public void A_user_combination_of_a_zoned_case_reads_as_entered_and_is_solved_by_its_zones()
    {
        var (f, id) = Loaded("G1");
        var q = id["Q-A"];
        f.Run("analysis.updateCase", new JsonObject { ["id"] = q, ["zoneGroup"] = new JsonArray("L", "R") });
        f.Run("analysis.addPointLoad", new JsonObject { ["storeyId"] = f.Storey, ["at"] = new JsonArray(0.5, 0.5), ["value"] = 1, ["caseId"] = q, ["zone"] = "L" });
        f.Run("analysis.addPointLoad", new JsonObject { ["storeyId"] = f.Storey, ["at"] = new JsonArray(1.5, 0.5), ["value"] = 1, ["caseId"] = q, ["zone"] = "R" });
        f.Run("analysis.addCombination", new JsonObject { ["name"] = "Mine", ["kind"] = "uls", ["factors"] = new JsonArray(new JsonObject { ["caseId"] = q, ["factor"] = 3 }) });

        var (c, _, _) = Combinations(f);
        var mine = c.Values.Single(x => (string?)x["source"] == "user");
        Assert.Equal("3 Q-A", (string?)mine["formula"]);
        Assert.Equal(new Dictionary<string, double> { ["Q-A"] = 3 }, Factors(mine));
        Assert.Equal(q, (string?)Assert.Single(mine["factors"]!.AsArray())!["caseId"]);

        // What the solver is given is the case's zones, at the entered factor, and the case's own id is not among them.
        var solved = AnalysisRun.For(f.Session.Reader).Combinations.Single(x => x.User);
        Assert.Equal(new Dictionary<string, double> { [$"{q}:L"] = 3, [$"{q}:R"] = 3 }, solved.Factors.ToDictionary(x => x.Case.Id, x => x.Value));
    }

    [Fact]
    public void A_user_combination_of_a_zoned_case_edits_back_to_the_case_not_its_sub_cases()
    {
        var (f, id) = Loaded("G1");
        var q = id["Q-A"];
        f.Run("analysis.updateCase", new JsonObject { ["id"] = q, ["zoneGroup"] = new JsonArray("L", "R") });
        f.Run("analysis.addPointLoad", new JsonObject { ["storeyId"] = f.Storey, ["at"] = new JsonArray(0.5, 0.5), ["value"] = 1, ["caseId"] = q, ["zone"] = "L" });
        f.Run("analysis.addPointLoad", new JsonObject { ["storeyId"] = f.Storey, ["at"] = new JsonArray(1.5, 0.5), ["value"] = 1, ["caseId"] = q, ["zone"] = "R" });
        var made = f.Run("analysis.addCombination", new JsonObject { ["name"] = "Mine", ["kind"] = "uls", ["factors"] = new JsonArray(new JsonObject { ["caseId"] = q, ["factor"] = 3 }) })!.AsObject();

        // The edit form is filled from the listed factors (the tab's factorTexts) and saved as they are, the factor changed.
        var listed = Combinations(f).ByKey[(string)made["key"]!]["factors"]!.AsArray();
        var edited = new JsonArray(listed.Select(x => (JsonNode)new JsonObject { ["caseId"] = (string?)x!["caseId"], ["factor"] = 2 }).ToArray());
        f.Run("analysis.updateCombination", new JsonObject { ["id"] = made["id"]!.DeepClone(), ["factors"] = edited });

        var (c, _, notes) = Combinations(f);
        var mine = c.Values.Single(x => (string?)x["source"] == "user");
        Assert.Equal(new Dictionary<string, double> { ["Q-A"] = 2 }, Factors(mine));
        Assert.Null(mine["missing"]);
        Assert.DoesNotContain(notes, n => n.Contains("gone"));
        var solved = AnalysisRun.For(f.Session.Reader).Combinations.Single(x => x.User);
        Assert.Equal(new Dictionary<string, double> { [$"{q}:L"] = 2, [$"{q}:R"] = 2 }, solved.Factors.ToDictionary(x => x.Case.Id, x => x.Value));
    }

    [Fact]
    public void A_zoned_wind_case_expands_in_the_uplift_combination()
    {
        var (f, id) = Loaded("G1");
        var w = id["W"];
        f.Run("analysis.updateCase", new JsonObject { ["id"] = w, ["zoneGroup"] = new JsonArray("L", "R") });
        f.Run("analysis.addPointLoad", new JsonObject { ["storeyId"] = f.Storey, ["at"] = new JsonArray(0.5, 0.5), ["value"] = 1, ["caseId"] = w, ["zone"] = "L" });
        f.Run("analysis.addPointLoad", new JsonObject { ["storeyId"] = f.Storey, ["at"] = new JsonArray(1.5, 0.5), ["value"] = 1, ["caseId"] = w, ["zone"] = "R" });

        var (c, keys, _) = Combinations(f);
        Assert.Contains("uls/wind-uplift", keys);
        Assert.Equal(new Dictionary<string, double> { ["G1"] = 1.0, ["W:L"] = 1.5, ["W:R"] = 1.5 }, Factors(c["uls/wind-uplift"]));
    }

    [Fact]
    public void A_zoned_case_expands_in_the_ASCE7_combinations()
    {
        var (f, id) = Loaded("G1");
        f.Run("analysis.setCombinationOptions", new JsonObject { ["set"] = "asce7" });
        var q = id["Q-A"];
        f.Run("analysis.updateCase", new JsonObject { ["id"] = q, ["zoneGroup"] = new JsonArray("L", "R") });
        f.Run("analysis.addPointLoad", new JsonObject { ["storeyId"] = f.Storey, ["at"] = new JsonArray(0.5, 0.5), ["value"] = 1, ["caseId"] = q, ["zone"] = "L" });
        f.Run("analysis.addPointLoad", new JsonObject { ["storeyId"] = f.Storey, ["at"] = new JsonArray(1.5, 0.5), ["value"] = 1, ["caseId"] = q, ["zone"] = "R" });

        var (c, _, _) = Combinations(f);
        Assert.Equal(new Dictionary<string, double> { ["G1"] = 1.2, ["Q-A:L"] = 1.6, ["Q-A:R"] = 1.6 }, Factors(c["uls/asce7/2/none"]));
    }

    [Fact]
    public void The_IFC_structural_view_writes_each_zone_as_a_load_case_of_its_own()
    {
        var (f, id) = Loaded("G1", "G2");
        var q = id["Q-A"];
        f.Run("analysis.updateCase", new JsonObject { ["id"] = q, ["zoneGroup"] = new JsonArray("L", "R") });
        f.Run("analysis.addPointLoad", new JsonObject { ["storeyId"] = f.Storey, ["at"] = new JsonArray(0.5, 0.5), ["value"] = 1, ["caseId"] = q, ["zone"] = "L" });
        f.Run("analysis.addPointLoad", new JsonObject { ["storeyId"] = f.Storey, ["at"] = new JsonArray(1.5, 0.5), ["value"] = 1, ["caseId"] = q, ["zone"] = "R" });

        var data = new Lapin.Analysis.AnalysisModule().For(f.Session.Reader);
        // The case and its two zones' sub-cases, each zone's load in its own sub-case.
        Assert.Contains(data.Cases, c => c.Id == q);
        Assert.Contains(data.Cases, c => c.Id == $"{q}:L" && c.Code == "Q-A:L");
        Assert.Contains(data.Cases, c => c.Id == $"{q}:R" && c.Code == "Q-A:R");
        Assert.Single(data.Actions, a => a.CaseId == $"{q}:L");
        Assert.Single(data.Actions, a => a.CaseId == $"{q}:R");
        Assert.DoesNotContain(data.Actions, a => a.CaseId == q);
        // Each arrangement is written, naming the zones it loads; an unloaded zone is not among its factors.
        var partial = data.Combinations.Single(c => c.Key == $"uls/{q}:L");
        Assert.Equal([("G1", 1.35), ("G2", 1.35), ($"{q}:L", 1.5)], partial.Factors.Select(x => (x.CaseId == id["G1"] ? "G1" : x.CaseId == id["G2"] ? "G2" : x.CaseId, x.Factor)));
        var full = data.Combinations.Single(c => c.Key == $"uls/{q}");
        Assert.Equal(4, full.Factors.Count);
    }
}
