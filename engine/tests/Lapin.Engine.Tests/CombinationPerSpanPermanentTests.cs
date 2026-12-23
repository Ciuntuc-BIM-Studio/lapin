using System.Text.Json.Nodes;
using Lapin.Model;
using Lapin.Analysis;

namespace Lapin.Engine.Tests;

/// <summary>
/// Per-span permanent factors (LAPI-106, part 2 of LAPI-104's load arrangements): a permanent case with a zone group takes
/// γG,sup or γG,inf zone by zone in each ultimate combination, the generator composes that with the lead's pattern, and the
/// envelope keeps the worst. The example is LAPI-97's cantilever: a 24 m beam pinned at 6 m and 18 m, G 6 kN/m and q 10 kN/m in
/// the zones L (6 m), C (12 m) and R (6 m), a 15 kN point load moving over tip A, 0.35 m from A, midspan and tip B. Its reference
/// values are LAPI-97's; γG,inf is 1.00 in the en set and 0.80 in the es set.
/// </summary>
public class CombinationPerSpanPermanentTests
{
    static readonly string[] Pin = ["held", "held", "held", "held", "free", "free"];

    /// <summary>The cantilever beam with its loads in zoned cases (G1 permanent, Q-A variable) and the point load P, in the named set.</summary>
    static (Fixture F, string Beam, string G, string Q, string P) Cantilever(string set)
    {
        var (f, _, beam, _) = NodeSupportTests.SingleBeam(24);
        f.Run("material.setData", new JsonObject
        {
            ["id"] = f.Model.OfClass(IfcClass.Material).First(m => m.Name == AnalysisRunTests.Concrete).Id,
            ["params"] = new JsonArray(new JsonObject { ["pset"] = "Pset_MaterialCommon", ["name"] = "MassDensity", ["value"] = 0 }),
        });
        f.Run("analysis.setCombinationOptions", new JsonObject { ["set"] = set });
        var z = (double)NodeSupportTests.NodeOf(f, 0, 0)["at"]![2]!;
        foreach (var x in new[] { 6.0, 18.0 })
            f.Run("analysis.placeSupport", new JsonObject { ["at"] = new JsonArray(x, 0, z), ["dofs"] = new JsonArray(Pin.Select(s => (JsonNode)s).ToArray()) });
        var g = LoadCaseTests.IdOf(f, "G1");
        var q = LoadCaseTests.IdOf(f, "Q-A");
        var p = (string)f.Run("analysis.addCase", new JsonObject { ["name"] = "P", ["code"] = "P", ["actionType"] = "VARIABLE_Q", ["category"] = "A" })!["id"]!;
        f.Run("analysis.updateCase", new JsonObject { ["id"] = g, ["zoneGroup"] = new JsonArray("L", "C", "R") });
        f.Run("analysis.updateCase", new JsonObject { ["id"] = q, ["zoneGroup"] = new JsonArray("L", "C", "R") });
        foreach (var (zone, x1, x2) in new[] { ("L", 0.0, 6.0), ("C", 6.0, 18.0), ("R", 18.0, 24.0) })
        {
            Line(f, g, z, x1, x2, 6, zone);
            Line(f, q, z, x1, x2, 10, zone);
        }
        f.Run("analysis.addPointLoad", new JsonObject
        {
            ["storeyId"] = f.Storey, ["at"] = new JsonArray(0.0, 0.0), ["z"] = z, ["direction"] = "down", ["value"] = 15, ["caseId"] = p,
            ["moving"] = true,
            ["positions"] = new JsonArray(new JsonArray(0.0, 0.0), new JsonArray(6.35, 0.0), new JsonArray(12.0, 0.0), new JsonArray(24.0, 0.0)),
        });
        return (f, beam, g, q, p);
    }

    static void Line(Fixture f, string caseId, double z, double x1, double x2, double kNm, string zone)
    {
        f.Run("analysis.addLineLoad", new JsonObject
        {
            ["storeyId"] = f.Storey, ["a"] = new JsonArray(x1, 0), ["b"] = new JsonArray(x2, 0), ["z"] = z, ["value"] = kNm,
            ["caseId"] = caseId, ["zone"] = zone,
        });
    }

    static Dictionary<string, JsonObject> ByKey(Fixture f) =>
        f.Session.Query("analysis.combinations", [])!["combinations"]!.AsArray().Select(c => c!.AsObject()).ToDictionary(c => (string)c["key"]!);

    static Dictionary<string, double> FactorsOf(JsonObject c) =>
        c["factors"]!.AsArray().ToDictionary(x => (string)x!["code"]!, x => (double)x!["factor"]!);

    static JsonObject Envelope(Fixture f, string envelope) => f.Session.Query("analysis.results", new JsonObject { ["envelope"] = envelope })!.AsObject();

    static double Extreme(JsonObject results, string beam, int piece, string key) =>
        (double)results["frames"]!.AsArray().Select(x => x!.AsObject())
            .Single(x => (string?)x["sourceId"] == beam && (int)x["piece"]! == piece)["extremes"]!["Mz"]![key]!;

    /// <summary>The envelope's [min, max] of a quantity at a station of a piece; stations are uniform along the piece, x local to it.</summary>
    static JsonArray StationAt(JsonObject results, string beam, int piece, double x, string quantity) =>
        results["frames"]!.AsArray().Select(f => f!.AsObject())
            .Single(f => (string?)f["sourceId"] == beam && (int)f["piece"]! == piece)["stations"]!.AsArray()
            .Select(s => s!.AsObject())
            .Single(s => Math.Abs((double)s["x"]! - x) < 1e-6)[quantity]!.AsArray();

    static double FzSum(JsonObject results) =>
        results["reactions"]!.AsArray().Select(x => x!.AsObject()["f"]!.AsArray()[2]!.GetValue<double>()).Sum();

    [Theory]
    [InlineData("en", 355.05)]
    [InlineData("es", 376.65)]
    public void The_midspan_sagging_envelope_takes_gamma_G_inf_on_the_cantilevers(string set, double expected)
    {
        var (f, beam, _, _, _) = Cantilever(set);
        Assert.True((bool)NodeSupportTests.Run(f)["ok"]!);
        Assert.Equal(expected, Extreme(Envelope(f, "uls"), beam, 2, "max"), 2);
    }

    [Theory]
    [InlineData("en", -355.05)]
    [InlineData("es", -376.65)]
    public void The_midspan_hogging_envelope_takes_gamma_G_inf_on_the_span(string set, double expected)
    {
        var (f, beam, _, _, _) = Cantilever(set);
        Assert.True((bool)NodeSupportTests.Run(f)["ok"]!);
        var midspan = StationAt(Envelope(f, "uls"), beam, 2, 6.0, "Mz");
        Assert.Equal(expected, midspan[0]!.GetValue<double>(), 2);
    }

    /// <summary>The key suffix of a span pattern whose zones take γG,inf: the sub-case ids of case <paramref name="g"/>.</summary>
    static string Inf(string g, params string[] zones) => "/inf:" + string.Join("+", zones.Select(z => SubCases.Of(g, z)));

    [Fact]
    public void The_support_hogging_envelope_is_minus_510_3_at_each_support()
    {
        var (f, beam, _, _, _) = Cantilever("en");
        Assert.True((bool)NodeSupportTests.Run(f)["ok"]!);
        var envelope = Envelope(f, "uls");
        Assert.Equal(-510.3, Extreme(envelope, beam, 1, "min"), 2);
        Assert.Equal(-510.3, Extreme(envelope, beam, 3, "min"), 2);
    }

    [Fact]
    public void The_sagging_arrangement_is_one_combination_with_gamma_G_sup_on_the_span_and_inf_on_the_cantilevers()
    {
        var (f, _, g, q, p) = Cantilever("en");
        var key = $"uls/{q}:C+{p}:@3{Inf(g, "L", "R")}";
        var c = ByKey(f)[key];
        Assert.Equal(
            new Dictionary<string, double> { ["G1:L"] = 1.0, ["G1:C"] = 1.35, ["G1:R"] = 1.0, ["Q-A:C"] = 1.5, ["P:@3"] = 1.05 },
            FactorsOf(c));
    }

    [Fact]
    public void The_midspan_hogging_arrangement_takes_gamma_G_inf_on_the_span_and_the_point_load_at_tip_A()
    {
        var (f, _, g, q, p) = Cantilever("en");
        var c = ByKey(f)[$"uls/{q}:L+R+{p}:@1{Inf(g, "C")}"];
        Assert.Equal(
            new Dictionary<string, double> { ["G1:L"] = 1.35, ["G1:C"] = 1.0, ["G1:R"] = 1.35, ["Q-A:L"] = 1.5, ["Q-A:R"] = 1.5, ["P:@1"] = 1.05 },
            FactorsOf(c));
    }

    [Fact]
    public void The_permanent_case_alone_gives_one_combination_per_span_pattern_and_the_reactions_are_the_zone_loads_at_their_factors()
    {
        var (f, _, g, _, _) = Cantilever("en");
        var byKey = ByKey(f);
        // The permanent load is 6 kN/m over 24 m = 144 kN: the zones L and R are 36 kN each and the span C is 72 kN.
        Assert.Equal(1.35 * 144, FzSum(NodeSupportTests.Results(f, new JsonObject { ["combination"] = "uls/permanent" })), 6);
        Assert.Equal(1.0 * 72 + 1.35 * 72, FzSum(NodeSupportTests.Results(f, new JsonObject { ["combination"] = "uls/permanent" + Inf(g, "L", "R") })), 6);
        Assert.Equal(1.0 * 72 + 1.35 * 72, FzSum(NodeSupportTests.Results(f, new JsonObject { ["combination"] = "uls/permanent" + Inf(g, "C") })), 6);
        Assert.Contains("uls/permanent" + Inf(g, "L", "R"), byKey.Keys);
    }

    [Fact]
    public void The_wind_uplift_takes_gamma_G_inf_on_every_zone_as_the_whole_case_did()
    {
        var (f, _, _, _, _) = Cantilever("en");
        f.Run("analysis.addLineLoad", new JsonObject
        {
            ["storeyId"] = f.Storey, ["a"] = new JsonArray(0.0, 0.0), ["b"] = new JsonArray(24.0, 0.0), ["z"] = 2.8, ["value"] = 1,
            ["caseId"] = LoadCaseTests.IdOf(f, "W"),
        });
        var uplift = ByKey(f)["uls/wind-uplift"];
        Assert.Equal(
            new Dictionary<string, double> { ["G1:L"] = 1.0, ["G1:C"] = 1.0, ["G1:R"] = 1.0, ["W"] = 1.5 },
            FactorsOf(uplift));
    }

    [Fact]
    public void Every_serviceability_combination_loads_each_zone_of_the_permanent_case_at_factor_one()
    {
        var (f, _, _, _, _) = Cantilever("en");
        var byKind = ByKey(f).Values.GroupBy(c => (string)c["kind"]!).ToDictionary(g => g.Key, g => g.ToList());
        foreach (var kind in new[] { "sls-characteristic", "sls-frequent", "sls-quasi" })
        {
            Assert.True(byKind.ContainsKey(kind), $"no {kind} combination");
            foreach (var c in byKind[kind])
            {
                var factors = FactorsOf(c);
                foreach (var zone in new[] { "L", "C", "R" })
                    Assert.Equal(1.0, factors["G1:" + zone]);
            }
        }
    }

    [Fact]
    public void The_6_10a_split_takes_gamma_G_inf_span_by_span_too()
    {
        var (f, _, g, _, p) = Cantilever("en");
        f.Run("analysis.setCombinationOptions", new JsonObject { ["expression"] = "6.10ab" });
        var c = ByKey(f)[$"uls/6.10a+{p}:@1{Inf(g, "L", "R")}"];
        var factors = FactorsOf(c);
        Assert.Equal(1.0, factors["G1:L"]);
        Assert.Equal(1.35, factors["G1:C"]);
        Assert.Equal(1.0, factors["G1:R"]);
    }

    [Fact]
    public void Two_zoned_permanent_cases_name_each_of_their_zones_in_one_span_key()
    {
        var (f, _, g1, _, _) = Cantilever("en");
        var g2 = (string)f.Run("analysis.addCase", new JsonObject { ["name"] = "G2", ["actionType"] = "PERMANENT_G" })!["id"]!;
        f.Run("analysis.updateCase", new JsonObject { ["id"] = g2, ["zoneGroup"] = new JsonArray("L", "R") });
        var z = (double)NodeSupportTests.NodeOf(f, 0, 0)["at"]![2]!;
        f.Run("analysis.addLineLoad", new JsonObject { ["storeyId"] = f.Storey, ["a"] = new JsonArray(0.0, 0.0), ["b"] = new JsonArray(6.0, 0.0), ["z"] = z, ["value"] = 2, ["caseId"] = g2, ["zone"] = "L" });
        f.Run("analysis.addLineLoad", new JsonObject { ["storeyId"] = f.Storey, ["a"] = new JsonArray(18.0, 0.0), ["b"] = new JsonArray(24.0, 0.0), ["z"] = z, ["value"] = 2, ["caseId"] = g2, ["zone"] = "R" });
        var keys = ByKey(f).Keys;
        var both = $"/inf:{SubCases.Of(g1, "L")}+{SubCases.Of(g2, "R")}";
        Assert.Contains($"uls/permanent{both}", keys);
    }

    [Fact]
    public void The_IFC_export_writes_each_zone_of_a_permanent_case_as_its_own_load_case()
    {
        var (f, _, g, _, _) = Cantilever("en");
        var data = new Lapin.Analysis.AnalysisModule().For(f.Session.Reader);
        Assert.Contains(data.Cases, c => c.Id == $"{g}:L" && c.Code == "G1:L");
        Assert.Contains(data.Cases, c => c.Id == $"{g}:C" && c.Code == "G1:C");
        Assert.Contains(data.Cases, c => c.Id == $"{g}:R" && c.Code == "G1:R");
        Assert.Single(data.Actions, a => a.CaseId == $"{g}:L");
        Assert.Single(data.Actions, a => a.CaseId == $"{g}:C");
        Assert.Single(data.Actions, a => a.CaseId == $"{g}:R");
    }

    [Fact]
    public void A_project_without_a_zoned_permanent_case_makes_no_per_span_combination()
    {
        var f = LoadCaseTests.F();
        f.Run("analysis.defaultCases", []);
        var q = LoadCaseTests.IdOf(f, "Q-A");
        f.Run("analysis.addLineLoad", new JsonObject
        {
            ["storeyId"] = f.Storey, ["a"] = new JsonArray(0.0, 0.0), ["b"] = new JsonArray(6.0, 0.0), ["z"] = 0, ["value"] = 10, ["caseId"] = q,
        });
        Assert.DoesNotContain(ByKey(f).Keys, k => k.Contains("/inf:"));
    }

    [Fact]
    public void Zoned_permanent_cases_past_the_span_cap_get_no_spans_and_a_note_saying_so()
    {
        var (f, _, _, _, _) = Cantilever("en");
        var z = (double)NodeSupportTests.NodeOf(f, 0, 0)["at"]![2]!;
        foreach (var name in new[] { "G2", "G3", "G4" })
        {
            var gn = (string)f.Run("analysis.addCase", new JsonObject { ["name"] = name, ["actionType"] = "PERMANENT_G" })!["id"]!;
            f.Run("analysis.updateCase", new JsonObject { ["id"] = gn, ["zoneGroup"] = new JsonArray("L", "C", "R") });
            foreach (var (a, b, zone) in new[] { (0.0, 6.0, "L"), (6.0, 18.0, "C"), (18.0, 24.0, "R") })
                f.Run("analysis.addLineLoad", new JsonObject { ["storeyId"] = f.Storey, ["a"] = new JsonArray(a, 0.0), ["b"] = new JsonArray(b, 0.0), ["z"] = z, ["value"] = 2, ["caseId"] = gn, ["zone"] = zone });
        }
        var result = f.Session.Query("analysis.combinations", [])!.AsObject();
        var keys = result["combinations"]!.AsArray().Select(c => (string)c!["key"]!).ToList();
        var notes = result["notes"]!.AsArray().Select(n => (string)n!).ToList();
        Assert.Contains(notes, n => n.Contains($"over the {Combinations.MaxSpanPatterns} allowed"));
        Assert.DoesNotContain(keys, k => k.Contains("/inf:"));
        Assert.Contains("uls/permanent", keys);
        // Each zoned case's own note says it has no patterns, not that it takes γG,inf zone by zone.
        Assert.Contains(notes, n => n.StartsWith("„G1” has zones") && n.Contains("with no span patterns"));
        Assert.DoesNotContain(notes, n => n.Contains("zone by zone"));
    }

    [Fact]
    public void A_zoned_permanent_case_s_note_counts_its_own_patterns_and_names_its_zones_individual_actions()
    {
        var (f, _, _, _, _) = Cantilever("en");
        var notes = f.Session.Query("analysis.combinations", [])!["notes"]!.AsArray().Select(n => (string)n!).ToList();
        // L, C, R by EN 1992-1-1 5.1.3's arrangements: all, alternate (L+R, C), adjacent (L+C, C+R) at γG,sup, and all at γG,inf.
        var note = Assert.Single(notes, n => n.StartsWith("„G1” takes γG,sup or γG,inf zone by zone"));
        Assert.Contains("6.4.3.1(4)", note);
        Assert.Contains("6 patterns of its own, 6 with", note);
    }
}
