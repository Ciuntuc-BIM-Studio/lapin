using System.Text.Json.Nodes;
using Lapin.Model;
using Lapin.Platform;

namespace Lapin.Engine.Tests;

/// <summary>
/// The equilibrium (EQU) combinations (issue #120): made when the project asks for them, their permanent actions split into
/// independent favourable and unfavourable parts (EN 1990 6.4.3.1(4)) and a variable action taken only where it destabilises.
/// Each factor is typed from its table: EN 1990 Table A1.2(A) (1.10, 0.90, 1.50), CR 0-2012 Table 7.3 (ECH: the same), the
/// CTE DB SE's Table 4.1, row "Estabilidad" (self weight and ground 1.10 and 0.90, earth pressure 1.35 and 0.80, water pressure
/// 1.05 and 0.95, variable 1.50 and 0). The reaction test works a beam with an overhang by hand.
/// </summary>
public class EquilibriumCombinationTests
{
    sealed record Combo(string Key, string Kind, Dictionary<string, double> Factors);

    static Fixture Project(string set, bool equilibrium = true)
    {
        var f = LoadCaseTests.F();
        var o = new JsonObject { ["set"] = set };
        if (equilibrium) o["equilibrium"] = true;
        f.Run("analysis.setCombinationOptions", o);
        return f;
    }

    static string Case(Fixture f, string code, string actionType, string? category = null, params string[] zones)
    {
        var a = new JsonObject { ["name"] = code, ["code"] = code, ["actionType"] = actionType };
        if (category != null) a["category"] = category;
        if (zones.Length > 0) a["zoneGroup"] = new JsonArray(zones.Select(z => (JsonNode)z).ToArray());
        return (string)f.Run("analysis.addCase", a)!["id"]!;
    }

    /// <summary>One load on a case (and one of its zones), so the case takes part.</summary>
    static void Load(Fixture f, string caseId, string? zone = null)
    {
        var a = new JsonObject { ["storeyId"] = f.Storey, ["at"] = new JsonArray(0.0, 0.0), ["value"] = 10, ["caseId"] = caseId };
        if (zone != null) a["zone"] = zone;
        f.Run("analysis.addPointLoad", a);
    }

    static JsonObject Query(Fixture f) => f.Session.Query("analysis.combinations", [])!.AsObject();

    static List<Combo> Equ(Fixture f) =>
        Query(f)["combinations"]!.AsArray().Where(c => (string)c!["kind"]! == "equ").Select(c => new Combo(
            (string)c!["key"]!, (string)c["kind"]!,
            c["factors"]!.AsArray().ToDictionary(x => (string)x!["code"]!, x => (double)x!["factor"]!))).ToList();

    static string Notes(Fixture f) => string.Join("\n", Query(f)["notes"]!.AsArray().Select(n => (string)n!));

    static void Has(List<Combo> all, params (string Code, double Factor)[] expected)
    {
        var want = expected.ToDictionary(x => x.Code, x => x.Factor);
        Assert.True(all.Any(c => c.Factors.Count == want.Count && c.Factors.All(x => want.TryGetValue(x.Key, out var v) && Math.Abs(v - x.Value) < 1e-9)),
            $"No EQU combination holds exactly {string.Join(" + ", expected.Select(x => $"{x.Factor} {x.Code}"))}. Lapin makes: "
            + string.Join("; ", all.Select(c => $"{c.Key}: {string.Join(" + ", c.Factors.Select(x => $"{x.Value} {x.Key}"))}")));
    }

    [Fact]
    public void A_project_that_does_not_ask_has_none_and_asking_is_one_undo_step()
    {
        var f = Project("en", equilibrium: false);
        Load(f, Case(f, "G1", "PERMANENT_G"));
        Load(f, Case(f, "Q-B", "VARIABLE_Q", "B"));
        var before = Query(f)["combinations"]!.ToJsonString();
        Assert.Empty(Equ(f));
        Assert.Null(Query(f)["options"]!["equilibrium"]);
        f.Run("analysis.setCombinationOptions", new JsonObject { ["equilibrium"] = true });
        Assert.NotEmpty(Equ(f));
        Assert.True((bool)Query(f)["options"]!["equilibrium"]!);
        f.Session.Undo();
        Assert.Equal(before, Query(f)["combinations"]!.ToJsonString());
        // Off again by false, as by the absence of the option.
        f.Run("analysis.setCombinationOptions", new JsonObject { ["equilibrium"] = true });
        f.Run("analysis.setCombinationOptions", new JsonObject { ["equilibrium"] = false });
        Assert.Equal(before, Query(f)["combinations"]!.ToJsonString());
    }

    [Theory]
    [InlineData("en")]
    [InlineData("cr0")]
    public void A_permanent_case_is_1_10_or_0_90_and_the_leading_variable_1_50(string set)
    {
        var f = Project(set);
        Load(f, Case(f, "G1", "PERMANENT_G"));
        Load(f, Case(f, "Q-B", "VARIABLE_Q", "B"));
        var equ = Equ(f);
        Has(equ, ("G1", 1.10), ("Q-B", 1.5));
        Has(equ, ("G1", 0.90), ("Q-B", 1.5));
        Has(equ, ("G1", 1.10));
        Has(equ, ("G1", 0.90));
        Assert.Equal(4, equ.Count);
    }

    [Fact]
    public void DB_SE_Table_4_1_gives_each_kind_of_action_its_own_stability_factors()
    {
        var f = Project("es");
        Load(f, Case(f, "G1", "PERMANENT_G"));
        Load(f, Case(f, "E", "PERMANENT_G", "earth"));
        Load(f, Case(f, "H", "PERMANENT_G", "water"));
        Load(f, Case(f, "Q-B", "VARIABLE_Q", "B"));
        var equ = Equ(f);
        Has(equ, ("G1", 1.10), ("E", 1.35), ("H", 1.05), ("Q-B", 1.5));
        Has(equ, ("G1", 0.90), ("E", 0.80), ("H", 0.95), ("Q-B", 1.5));
        Has(equ, ("G1", 0.90), ("E", 1.35), ("H", 0.95));
    }

    [Fact]
    public void An_accompanying_variable_action_takes_1_50_psi_0_or_nothing()
    {
        var f = Project("en");
        Load(f, Case(f, "G1", "PERMANENT_G"));
        Load(f, Case(f, "Q-B", "VARIABLE_Q", "B"));
        Load(f, Case(f, "W", "VARIABLE_Q", "wind"));
        var equ = Equ(f);
        // ψ0 of wind 0.6 and of offices 0.7 (EN 1990 Table A1.1).
        Has(equ, ("G1", 0.90), ("Q-B", 1.5), ("W", 0.9));
        Has(equ, ("G1", 0.90), ("Q-B", 1.5));
        Has(equ, ("G1", 0.90), ("W", 1.5), ("Q-B", 1.05));
        Has(equ, ("G1", 0.90), ("W", 1.5));
    }

    [Fact]
    public void The_projects_own_gamma_G_do_not_change_the_equilibrium_factors()
    {
        var f = Project("en");
        f.Run("analysis.setCombinationOptions", new JsonObject { ["gammaGSup"] = 1.5, ["gammaGInf"] = 1.2, ["gammaQ"] = 1.8 });
        Load(f, Case(f, "G1", "PERMANENT_G"));
        Load(f, Case(f, "Q-B", "VARIABLE_Q", "B"));
        var equ = Equ(f);
        Has(equ, ("G1", 1.10), ("Q-B", 1.5));
        Has(equ, ("G1", 0.90), ("Q-B", 1.5));
    }

    [Fact]
    public void ASCE_7_has_none_and_the_notes_say_so()
    {
        var f = Project("asce7");
        Load(f, Case(f, "G1", "PERMANENT_G"));
        Assert.Empty(Equ(f));
        Assert.Contains("no equilibrium (EQU) factors", Notes(f));
    }

    [Fact]
    public void More_parts_than_the_limit_makes_none_and_the_notes_say_so()
    {
        var f = Project("en");
        for (var i = 1; i <= 12; i++) Load(f, Case(f, $"G{i}", "PERMANENT_G"));
        Assert.Empty(Equ(f));
        Assert.Contains("equilibrium (EQU) combinations are not made", Notes(f));
    }

    /// <summary>
    /// A beam on supports at 0 and 6 m with an overhang to 8 m: gk 12 kN/m on the span (case Gs) and on the overhang (Gd), a
    /// wall's 90 kN at the tip (P) and qk 5 kN/m (office) on each as a zone. Moments about the support at 6 m give the reaction
    /// at 0: EQU (0.9·12·6·3 − 1.1·12·2·1 − 1.1·90·2 − 1.5·5·2·1) / 6 = −7.5 kN, an uplift the strength combinations (γG 1.35
    /// on all, + 0.2 kN) do not show.
    /// </summary>
    [Fact]
    public void The_equilibrium_envelope_finds_the_uplift_the_strength_envelope_misses()
    {
        var (f, _, _, _) = NodeSupportTests.SingleBeam(8);
        f.Run("material.setData", new JsonObject
        {
            ["id"] = f.Model.OfClass(IfcClass.Material).First(m => m.Name == AnalysisRunTests.Concrete).Id,
            ["params"] = new JsonArray(new JsonObject { ["pset"] = "Pset_MaterialCommon", ["name"] = "MassDensity", ["value"] = 0 }),
        });
        f.Run("analysis.setCombinationOptions", new JsonObject { ["equilibrium"] = true });
        var z = (double)NodeSupportTests.NodeOf(f, 0, 0)["at"]![2]!;
        foreach (var x in new[] { 0.0, 6.0 })
            f.Run("analysis.placeSupport", new JsonObject { ["at"] = new JsonArray(x, 0, z), ["dofs"] = new JsonArray("held", "held", "held", "held", "free", "free") });
        var gs = Case(f, "Gs", "PERMANENT_G");
        var gd = Case(f, "Gd", "PERMANENT_G");
        var p = Case(f, "P", "PERMANENT_G");
        var q = Case(f, "Q-B", "VARIABLE_Q", "B", "AB", "BC");
        void Line(string caseId, double x1, double x2, double kNm, string? zone = null)
        {
            var a = new JsonObject { ["storeyId"] = f.Storey, ["a"] = new JsonArray(x1, 0), ["b"] = new JsonArray(x2, 0), ["z"] = z, ["value"] = kNm, ["caseId"] = caseId };
            if (zone != null) a["zone"] = zone;
            f.Run("analysis.addLineLoad", a);
        }
        Line(gs, 0, 6, 12);
        Line(gd, 6, 8, 12);
        f.Run("analysis.addPointLoad", new JsonObject { ["storeyId"] = f.Storey, ["at"] = new JsonArray(8.0, 0.0), ["z"] = z, ["value"] = 90, ["caseId"] = p });
        Line(q, 0, 6, 5, "AB");
        Line(q, 6, 8, 5, "BC");
        Assert.True((bool)NodeSupportTests.Run(f)["ok"]!);

        double LeastReaction(string envelope) => NodeSupportTests.Results(f, new JsonObject { ["envelope"] = envelope })["reactions"]!.AsArray()
            .Select(r => r!.AsObject())
            .Single(r => Math.Abs((double)r["at"]![0]!) < 1e-4)["min"]![2]!.GetValue<double>();
        Assert.Equal(-7.5, LeastReaction("equ"), 6);
        Assert.Equal(0.2, LeastReaction("uls"), 6);
    }
}
