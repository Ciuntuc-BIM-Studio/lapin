using System.Text.Json.Nodes;
using Lapin.Analysis;
using Lapin.Analysis.Design;
using Lapin.Analysis.Solver;
using Lapin.Platform;
using Lapin.Platform.Analysis;

namespace Lapin.Engine.Tests;

/// <summary>
/// The steel and timber member checks' NDP profiles, the project's own timber classes and the utilisation schedule (GitHub
/// issue #26, decisions 1410–1412; docs/plan-fem.md §12.13–12.14). Each number is worked out by hand in its comment from the
/// formulas of SR EN 1993-1-1 and SR EN 1995-1-1; the class values are EN 338:2016's public class values, indicative.
/// </summary>
public class MemberNdpTests
{
    // IPE 300 (ArcelorMittal's tables): Iz 603.8 cm⁴, Wpl,y 628.4 cm³, It 20.12 cm⁴, Iw 125.9·10³ cm⁶, Avz 25.68 cm².
    static readonly SectionShape Ipe300 = new("I", 0.150, 0.300, 0.0071, 0.0107, Designation: "IPE 300") { Root = 0.015 };
    static readonly SectionProps Ipe300P = new(53.81e-4, 603.8e-8, 8356e-8, 80.5e-6, 557.1e-6, 125.2e-6, 628.4e-6, 20.12e-8, default, "table", "EN 10365", "IPE", 0.015)
    { Iw = 125.9e-9, Av2 = 25.68e-4, Av3 = 2 * 0.150 * 0.0107 };

    static ForceSet Set(double l, Func<double, double> n, Func<double, double> mz, Func<double, double> vy) =>
        new("uls/test", "test", Enumerable.Range(0, 21).Select(i => l * i / 20).Select(x => new Section(x, n(x), vy(x), 0, 0, 0, mz(x))).ToList(), l);

    static Check Get(List<Check> cs, string key) => cs.Single(c => c.Key == key);
    static double V(Check c, string name) => c.Values.Single(v => v.Name == name).Value;
    static JsonObject Q(Fixture f, string q, JsonObject? a = null) => f.Session.Query($"analysis.{q}", a ?? [])!.AsObject();
    static JsonObject List(string key, params JsonObject[] items) => new() { [key] = new JsonArray(items.Select(p => (JsonNode)p).ToArray()) };

    [Fact]
    public void Clause_6_3_2_3_takes_the_profiles_lambda_LT0_and_beta_and_leaves_out_f_when_it_says_so()
    {
        // The IPE 300 in S275 of DesignCheckTests, simply supported over 6 m, unrestrained, M = 80 kN·m at mid-span: C1 = 1.127,
        // Mcr = 101.860 kN·m, λ̄LT = √(628.4·275/101 860) = 1.30251, curve b (α = 0.34).
        // A profile with λ̄LT,0 = 0.2, β = 1.0 and no f: Φ = 0.5[1 + 0.34(1.30251 − 0.2) + 1.30251²] = 1.53569,
        // χLT = 1/(Φ + √(Φ² − λ̄²)) = 0.42567 (≤ 1/λ̄² = 0.58944); Mb,Rd = 0.42567·628.4·275 = 73.561 kN·m: 80/73.561 = 1.08754.
        var q = 8 * 80 / 36.0;
        var set = Set(6, _ => 0, x => q * x * (6 - x) / 2, x => q * (3 - x));
        var m = new SteelMember(Ipe300, Ipe300P, 275e6, 210e9, 6, 6, 6, 6) { LambdaLt0 = 0.2, BetaLt = 1.0, LtbModification = false };
        var ltb = Get(SteelDesign.Check(m, [set]), "steel.ltb");
        Assert.Equal(0.42567, V(ltb, "χLT (curve b)"), 4);
        Assert.Equal(1, V(ltb, "f"), 9);
        Assert.Equal(73.561, V(ltb, "Mb,Rd"), 2);
        Assert.Equal(1.08754, ltb.Utilisation, 4);
        Assert.Equal(0.2, V(ltb, "λ̄LT,0"), 9);
        Assert.Contains("not modified by f", ltb.Note);
        // The recommended λ̄LT,0 = 0.4 and β = 0.75, still without f: Φ = 0.5[1 + 0.34·0.90251 + 0.75·1.69653] = 1.28963,
        // χLT = 0.52227, Mb,Rd = 90.254 kN·m: 0.88639 (with f, 0.87323: DesignCheckTests).
        var rec = Get(SteelDesign.Check(m with { LambdaLt0 = 0.4, BetaLt = 0.75 }, [set]), "steel.ltb");
        Assert.Equal(90.254, V(rec, "Mb,Rd"), 2);
        Assert.DoesNotContain(rec.Values, v => v.Name == "β");
    }

    [Fact]
    public void Clauses_6_1_7_and_6_2_4_take_the_profiles_gamma_M_and_kcr()
    {
        // C24, 100 × 200, 4 m, medium term (kmod 0.80), M = 5 kN·m, V = 5 kN, N = −20 kN (σm = 7.5 MPa, σc = 1.0 MPa).
        // An office's γM 1.25 for solid timber: fm,d = 0.8·24/1.25 = 15.36 MPa, fc,0,d = 0.8·21/1.25 = 13.44 MPa:
        // 6.2.4 = (1/13.44)² + 7.5/15.36 = 0.0055360 + 0.48828 = 0.49382.
        // kcr 1.0: τ = 1.5·5/(1.0·0.1·0.2) = 0.375 MPa, fv,d = 0.8·4/1.25 = 2.56 MPa: 0.14648.
        var t = TimberDesign.Find("C24")!;
        var q = 8 * 5 / 16.0;
        var set = Set(4, _ => -20, x => q * x * (4 - x) / 2, x => q * (2 - x)) with { Duration = "medium" };
        var cs = TimberDesign.Check(new TimberMember(0.1, 0.2, 4, t, 1, 4, 4) { GammaM = 1.25, Kcr = 1.0 }, [set]);
        Assert.Equal(Math.Pow(1 / 13.44, 2) + 7.5 / 15.36, Get(cs, "timber.section").Utilisation, 6);
        Assert.Equal(0.375 / 2.56, Get(cs, "timber.shear").Utilisation, 6);
        Assert.Equal(1.0, V(Get(cs, "timber.shear"), "kcr"), 9);
        // The profile's γM per kind: glulam's for a GL class, solid timber's for a C class.
        var office = new TimberNdp("office", "Office", GammaMSolid: 1.25, GammaMGlulam: 1.2);
        Assert.Equal(1.25, office.GammaM(t), 9);
        Assert.Equal(1.2, office.GammaM(TimberDesign.Find("GL24h")!), 9);
    }

    [Fact]
    public void Lapin_checks_every_EN_338_class_its_materials_read_and_a_projects_own_classes_win()
    {
        // The classes StructuralMaterials reads from a name (C14–C30, GL24h, GL28h, GL30c) all have their checks' values now.
        var f0 = LoadCaseTests.F();
        foreach (var name in new[] { "C14", "C16", "C18", "C20", "C22", "C24", "C27", "C30", "GL24h", "GL28h", "GL30c" })
        {
            var mat = StructuralMaterials.Of(f0.Session.Reader.Model, new Lapin.Model.Entity("m", Lapin.Model.IfcClass.Material, $"Timber {name}", []));
            Assert.Equal("timber", mat.Kind);
            Assert.NotNull(TimberDesign.Find(mat.Grade));
        }
        // C18 (EN 338:2016): fm,k 18, ft,0,k 10, fc,0,k 18, fv,k 3.4, E0,mean 9000, E0,05 6000 MPa, ρk 320 kg/m³.
        var c18 = TimberDesign.Find("C18")!;
        Assert.Equal((18.0, 10.0, 18.0, 3.4, 9000.0, 6000.0, 320.0), (c18.Fmk, c18.Ft0k, c18.Fc0k, c18.Fvk, c18.E0mean, c18.E005, c18.Rhok));

        var f = LoadCaseTests.F();
        var pack = (string)f.Run("rules.create", new JsonObject { ["from"] = RulePacks.Builtin, ["name"] = "Office", ["activate"] = true })!["id"]!;
        f.Run("rules.update", new JsonObject
        {
            ["id"] = pack, ["section"] = TimberClassRuleSection.SectionKey,
            ["values"] = List("classes",
                // A supplier's class Lapin does not ship: every value given.
                new JsonObject { ["name"] = "GL32h", ["label"] = "Supplier's declaration", ["values"] = new JsonObject { ["fmk"] = 32, ["ft0k"] = 25.6, ["fc0k"] = 32, ["fvk"] = 3.5, ["e0mean"] = 14200, ["e005"] = 11800, ["rhok"] = 440, ["glulam"] = true } },
                // A built-in class with one value changed: the rest stay EN 338's.
                new JsonObject { ["name"] = "C24", ["values"] = new JsonObject { ["fmk"] = 22 } }),
        });
        var m = f.Session.Reader.Model;
        var gl32 = TimberDesign.Find(m, null, "Glulam GL32h (supplier)")!;
        Assert.Equal(32, gl32.Fmk);
        Assert.True(gl32.Glulam);
        Assert.Equal("Supplier's declaration", gl32.Source);
        var c24 = TimberDesign.Find(m, "C24", "Timber C24")!;
        Assert.Equal(22, c24.Fmk);
        Assert.Equal(21, c24.Fc0k);
        // A name that only holds the class inside a word is not that class; a material of no class reads none.
        Assert.Null(TimberDesign.Find(m, null, "GL32hx"));
        Assert.Same(TimberDesign.Find("C30"), TimberDesign.Find(m, "C30", "Timber C30"));

        // Refused with why: a new class missing a value, a value out of bounds, a name twice.
        var s = TimberClassRuleSection.Instance;
        Assert.Contains("missing", Assert.Throws<CommandException>(() => s.Check(List("classes", new JsonObject { ["name"] = "X1", ["values"] = new JsonObject { ["fmk"] = 30 } }))).Message);
        Assert.Throws<CommandException>(() => s.Check(List("classes", new JsonObject { ["name"] = "C24", ["values"] = new JsonObject { ["fmk"] = 500 } })));
        Assert.Throws<CommandException>(() => s.Check(List("classes", new JsonObject { ["name"] = "C24" }, new JsonObject { ["name"] = "c24" })));
    }

    [Fact]
    public void The_steel_and_timber_NDP_sections_refuse_what_they_cannot_read_and_keep_what_they_can()
    {
        foreach (var (s, reserved) in new (IRuleSection, string)[] { (SteelNdpRuleSection.Instance, SteelNdp.RecommendedName), (TimberNdpRuleSection.Instance, TimberNdp.RecommendedName) })
        {
            Assert.True(JsonNode.DeepEquals(s.Default, s.Check(null)));
            Assert.Contains("stays as it is", Assert.Throws<CommandException>(() => s.Check(List("profiles", new JsonObject { ["name"] = reserved }))).Message);
            Assert.Throws<CommandException>(() => s.Check(List("profiles", new JsonObject { ["name"] = "office", ["values"] = new JsonObject { ["span"] = 1 } })));
        }
        var steel = SteelNdpRuleSection.Instance;
        Assert.Throws<CommandException>(() => steel.Check(List("profiles", new JsonObject { ["name"] = "o", ["values"] = new JsonObject { ["lambdaLt0"] = 0.5 } })));
        Assert.Throws<CommandException>(() => steel.Check(List("profiles", new JsonObject { ["name"] = "o", ["values"] = new JsonObject { ["betaLt"] = 0.5 } })));
        Assert.Throws<CommandException>(() => steel.Check(List("profiles", new JsonObject { ["name"] = "o", ["values"] = new JsonObject { ["interaction"] = "C" } })));
        Assert.Throws<CommandException>(() => steel.Check(List("profiles", new JsonObject { ["name"] = "o", ["values"] = new JsonObject { ["ltbModification"] = "yes" } })));
        var one = steel.Check(List("profiles", new JsonObject { ["name"] = " o ", ["values"] = new JsonObject { ["gammaM1"] = 1.1, ["ltbModification"] = 0, ["interaction"] = "B" } }));
        Assert.True(JsonNode.DeepEquals(one, steel.Check(one)));
        Assert.False((bool)one["profiles"]![0]!["values"]!["ltbModification"]!);
        var timber = TimberNdpRuleSection.Instance;
        Assert.Throws<CommandException>(() => timber.Check(List("profiles", new JsonObject { ["name"] = "o", ["values"] = new JsonObject { ["kcr"] = 0.1 } })));
        Assert.Throws<CommandException>(() => timber.Check(List("profiles", new JsonObject { ["name"] = "o", ["values"] = new JsonObject { ["snowDuration"] = "long" } })));
    }

    [Fact]
    public void A_steel_profile_of_the_projects_rules_supplies_gamma_M1_and_the_interaction_method_and_the_projects_own_values_win()
    {
        var f = LoadCaseTests.F();
        var type = (string)f.Run("structure.createColumnType", new JsonObject { ["section"] = "IPE 300", ["material"] = "S355" })!["id"]!;
        var col = (string)f.Run("structure.addColumn", new JsonObject { ["storeyId"] = f.Storey, ["x"] = 0, ["y"] = 0, ["typeId"] = type })!["id"]!;
        f.Run("structure.addPadFooting", new JsonObject { ["storeyId"] = f.Storey, ["x"] = 0, ["y"] = 0 });
        f.Run("analysis.defaultCases", []);
        var h = Assert.Single(AnalysisRun.Of(f.Session.Reader).Problem.Model.Frames) is var fr ? fr.J.At.Z - fr.I.At.Z : 0;
        f.Run("analysis.addPointLoad", new JsonObject { ["storeyId"] = f.Storey, ["at"] = new JsonArray(0, 0), ["z"] = h, ["value"] = 50, ["caseId"] = LoadCaseTests.IdOf(f, "Q-A") });
        f.Run("analysis.addPointLoad", new JsonObject { ["storeyId"] = f.Storey, ["at"] = new JsonArray(0, 0), ["z"] = h, ["value"] = 5, ["direction"] = "+x", ["caseId"] = LoadCaseTests.IdOf(f, "W") });
        JsonObject Ch(string key) => Q(f, "check", new JsonObject { ["id"] = col })["members"]!.AsArray()[0]!["checks"]!.AsArray().Select(c => c!.AsObject()).Single(c => (string?)c["key"] == key);
        var u = (double)Ch("steel.buckling")["utilisation"]!;

        var pack = (string)f.Run("rules.create", new JsonObject { ["from"] = RulePacks.Builtin, ["name"] = "Office", ["activate"] = true })!["id"]!;
        // Not listed yet: refused.
        Assert.Throws<CommandException>(() => f.Run("analysis.setDesign", new JsonObject { [SteelNdp.Key] = "office" }));
        f.Run("rules.update", new JsonObject
        {
            ["id"] = pack, ["section"] = SteelNdpRuleSection.SectionKey,
            ["values"] = List("profiles", new JsonObject { ["name"] = "office", ["label"] = "Office steel", ["values"] = new JsonObject { ["gammaM1"] = 1.1, ["interaction"] = "B" } }),
        });
        Assert.Contains("office", Q(f, "designOptions")[SteelNdp.Key]!.AsArray().Select(n => (string)n!));
        f.Run("analysis.setDesign", new JsonObject { [SteelNdp.Key] = "office" });
        // Nb,Rd = χ A fy/γM1: γM1 1.1 takes the buckling's utilisation × 1.1; Annex B, the profile's method; the notes name it.
        Assert.Equal(u * 1.1, (double)Ch("steel.buckling")["utilisation"]!, 3);
        Assert.Contains("Annex B", (string?)Ch("steel.interaction")["clause"]);
        Assert.Contains(Q(f, "checks")["notes"]!.AsArray(), n => ((string)n!).Contains("„Office steel” NDP profile"));
        Assert.Equal(1.1, (double)Q(f, "designOptions")["defaults"]!["gammaM1"]!, 9);
        // The project's own γM1 and method win over the profile's.
        f.Run("analysis.setDesign", new JsonObject { ["gammaM1"] = 1.0, ["steelInteraction"] = "A" });
        Assert.Equal(u, (double)Ch("steel.buckling")["utilisation"]!, 3);
        Assert.Contains("Annex A", (string?)Ch("steel.interaction")["clause"]);
        // One undo step: the profile's values again; back to none, the recommended profile.
        f.Session.Undo();
        Assert.Equal("office", (string?)Q(f, "designOptions")["project"]![SteelNdp.Key]);
        Assert.Equal(u * 1.1, (double)Ch("steel.buckling")["utilisation"]!, 3);
        f.Run("analysis.setDesign", new JsonObject { [SteelNdp.Key] = null });
        Assert.Equal(u, (double)Ch("steel.buckling")["utilisation"]!, 3);
    }

    [Fact]
    public void A_timber_profile_supplies_the_deflection_limits_and_snow_and_the_schedule_lists_each_member_worst_first()
    {
        // C18 beams: a class Lapin's materials always read, which the checks now cover too.
        var t = AnalysisRunTests.Frame6x4(beamMaterial: "Timber C18");
        var f = t.F;
        f.Run("analysis.addAreaLoad", new JsonObject { ["storeyId"] = t.First, ["points"] = AnalysisRunTests.Rect(0, 0, 6, 4), ["value"] = 2 });
        JsonObject Ch(string key) => Q(f, "check", new JsonObject { ["id"] = t.Beams[0] })["members"]!.AsArray()[0]!["checks"]!.AsArray().Select(c => c!.AsObject()).Single(c => (string?)c["key"] == key);
        double Val(JsonObject c, string n) => (double)c["values"]!.AsArray().Single(v => (string?)v!["name"] == n)!["value"]!;
        var fin = Val(Ch("timber.deflection"), "limit fin");
        var sec = Ch("timber.section");
        Assert.Equal(1.3, Val(sec, "γM"), 9);

        var pack = (string)f.Run("rules.create", new JsonObject { ["from"] = RulePacks.Builtin, ["name"] = "Office", ["activate"] = true })!["id"]!;
        f.Run("rules.update", new JsonObject
        {
            ["id"] = pack, ["section"] = TimberNdpRuleSection.SectionKey,
            ["values"] = List("profiles", new JsonObject { ["name"] = "office", ["values"] = new JsonObject { ["gammaMSolid"] = 1.25, ["finLimit"] = 500, ["snowDuration"] = "medium" } }),
        });
        f.Run("analysis.setDesign", new JsonObject { [TimberNdp.Key] = "office" });
        // L/500 halves the final limit; γM 1.25 for solid timber; snow medium-term.
        Assert.Equal(fin / 2, Val(Ch("timber.deflection"), "limit fin"), 6);
        Assert.Equal(1.25, Val(Ch("timber.section"), "γM"), 9);
        Assert.Equal("medium", DesignRun.Of(f.Session.Reader).Run.SnowDuration);
        // The project's own limit wins over the profile's.
        f.Run("analysis.setDesign", new JsonObject { ["timberFin"] = 250 });
        Assert.Equal(fin, Val(Ch("timber.deflection"), "limit fin"), 6);

        // The schedule: a row per checked element, the worst first, its governing check, clause, combination and result.
        var source = Assert.Single(f.Session.Reader.Services.All<IScheduleSource>(), s => s.Kind == DesignSchedule.KindKey);
        var grid = source.Grid(f.Session.Reader);
        Assert.Equal(DesignSchedule.Columns, grid.Columns);
        var run = DesignRun.Of(f.Session.Reader);
        var rows = DesignSchedule.Rows(f.Session.Reader);
        Assert.Equal(grid.Rows.Count, rows.Count);
        foreach (var b in t.Beams)
        {
            var row = Assert.Single(rows, r => r.Key == b);
            var worst = run.Members.Where(x => x.SourceId == b).MaxBy(x => x.Utilisation)!;
            Assert.Equal(worst.Governing!.Clause, row.Cells[5]);
            Assert.Equal(worst.Utilisation.ToString("0.00", System.Globalization.CultureInfo.InvariantCulture), row.Cells[7]);
            Assert.Equal(worst.Utilisation <= 1 ? "OK" : "Fails", row.Cells[8]);
            Assert.Equal("timber C18", row.Cells[3]);
        }
        Assert.True(rows.Zip(rows.Skip(1)).All(p => p.First.Utilisation >= p.Second.Utilisation));
    }
}
