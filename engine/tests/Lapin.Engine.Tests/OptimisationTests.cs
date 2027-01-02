using System.Text.Json.Nodes;
using Lapin.Analysis.Design;
using Lapin.Platform;

namespace Lapin.Engine.Tests;

/// <summary>
/// The section optimisation loop, stage O1 (docs/plan-fem-optimization.md §3, §7, §8): every checked element classed in the
/// project's utilisation bands (undersized over 1, tight over 0.95, economic from 0.60, oversized under it), concrete by its
/// reinforcement ratio too, with the governing check and why; the bands as project settings per material and kind, and the lock.
/// </summary>
public class OptimisationTests(Xunit.Abstractions.ITestOutputHelper output)
{
    static JsonObject Q(Fixture f, JsonObject? a = null) => f.Session.Query("analysis.optimisation", a ?? [])!.AsObject();
    static JsonObject Row(Fixture f, string id) => Q(f)["members"]!.AsArray().Select(x => x!.AsObject()).Single(x => (string?)x["sourceId"] == id);

    static readonly BandLimits Default = new(0.60, 0.95);
    static Check Gov(string key, double u) => new(key, key, "", u, []);

    // ── The classing alone: the numbers in, the band out ──

    [Theory]
    // η over 1 fails (undersized); 0.95 < η ≤ 1 tight; 0.60 ≤ η ≤ 0.95 economic (both ends inside); under 0.60 oversized.
    [InlineData(1.12, "undersized", "fails")]
    [InlineData(1.00, "tight", "tight")]
    [InlineData(0.97, "tight", "tight")]
    [InlineData(0.95, "economic", "economic")]
    [InlineData(0.80, "economic", "economic")]
    [InlineData(0.60, "economic", "economic")]
    [InlineData(0.59, "oversized", "low")]
    [InlineData(0.18, "oversized", "low")]
    public void A_steel_member_is_classed_by_its_utilisation_alone(double u, string band, string reason)
    {
        var c = Optimisation.Classify(u, true, Gov("steel.section", u), null, Default, null);
        Assert.Equal(band, c.Band);
        Assert.Equal(reason, c.Reason);
    }

    [Fact]
    public void Concrete_is_read_by_its_reinforcement_ratio_where_the_steel_checks_govern()
    {
        var beam = new RatioBand(0.8, 1.5);
        // A beam whose bending check (the bars over As,max = 4 %) is η 0.30: ρ 1.2 % lies in the band, so it is economic, not oversized.
        Assert.Equal(("economic", "ratioEconomic"), Of(Optimisation.Classify(0.30, true, Gov("concrete.bending", 0.30), new ConcreteReading(0.012, 0, false, false, "beam"), Default, beam)));
        // ρ 0.5 %, under 0.8 %: oversized; As,min governing says it first.
        Assert.Equal(("oversized", "ratioLow"), Of(Optimisation.Classify(0.125, true, Gov("concrete.bending", 0.125), new ConcreteReading(0.005, 0.0002, false, false, "beam"), Default, beam)));
        Assert.Equal(("oversized", "minimumSteel"), Of(Optimisation.Classify(0.07, true, Gov("concrete.bending", 0.07), new ConcreteReading(0.0013, 0.0002, true, false, "beam"), Default, beam)));
        // ρ 2.0 % over 1.5 %: heavily reinforced, tight (η 0.5 would have read oversized without ρ).
        Assert.Equal(("tight", "ratioHigh"), Of(Optimisation.Classify(0.50, true, Gov("concrete.bending", 0.50), new ConcreteReading(0.020, 0, false, false, "beam"), Default, beam)));
        // K > K′ (x/d over its limit): undersized though every check passes.
        Assert.Equal(("undersized", "compressionSteel"), Of(Optimisation.Classify(0.70, true, Gov("concrete.deflection", 0.70), new ConcreteReading(0.016, 0, false, true, "beam"), Default, beam)));
        // The span/depth check holds the section at 0.85 while As,min governs the bars: the depth is the deflection's, economic.
        Assert.Equal(("economic", "governedOther"), Of(Optimisation.Classify(0.85, true, Gov("concrete.deflection", 0.85), new ConcreteReading(0.0013, 0.0002, true, false, "beam"), Default, beam)));
        // VEd over VRd,max (η 1.2): undersized before anything the steel says.
        Assert.Equal(("undersized", "fails"), Of(Optimisation.Classify(1.2, true, Gov("concrete.shear", 1.2), new ConcreteReading(0.0013, 0.0002, true, false, "beam"), Default, beam)));
        // A column with no axial check cannot be classed.
        Assert.Equal(("unverified", "unverified"), Of(Optimisation.Classify(0, false, Gov("concrete.column", 0), null, Default, new RatioBand(1.0, 2.5))));
        static (string, string) Of(Classed c) => (c.Band, c.Reason);
    }

    // ── On a model ──

    /// <summary>A simply supported IPE 300 of S355, 6 m between two concrete columns, held sideways (LLT 0), under a Q-A line load.</summary>
    static (Fixture F, string Beam, string Type) IpeBeam(double q)
    {
        var f = LoadCaseTests.F();
        var colType = (string)f.Run("structure.createColumnType", new JsonObject
        {
            ["name"] = "C30x30", ["section"] = new JsonObject { ["kind"] = "rectangle", ["width"] = 0.3, ["depth"] = 0.3 }, ["material"] = AnalysisRunTests.Concrete,
        })!["id"]!;
        var beamType = (string)f.Run("structure.createBeamType", new JsonObject { ["name"] = "IPE 300", ["section"] = "IPE 300", ["material"] = "S355" })!["id"]!;
        foreach (var x in new[] { 0.0, 6.0 })
        {
            f.Run("structure.addColumn", new JsonObject { ["storeyId"] = f.Storey, ["x"] = x, ["y"] = 0, ["typeId"] = colType });
            f.Run("structure.addPadFooting", new JsonObject { ["storeyId"] = f.Storey, ["x"] = x, ["y"] = 0 });
        }
        var beam = (string)f.Run("structure.addBeam", new JsonObject { ["storeyId"] = f.Storey, ["x1"] = 0, ["y1"] = 0, ["x2"] = 6, ["y2"] = 0, ["typeId"] = beamType })!["id"]!;
        f.Run("analysis.defaultCases", []);
        f.Run("analysis.setReleases", new JsonObject { ["ids"] = new JsonArray(beam), ["i"] = "pinned", ["j"] = "pinned" });
        f.Run("analysis.setDesign", new JsonObject { ["ids"] = new JsonArray(beam), ["llt"] = 0 });
        f.Run("analysis.addLineLoad", new JsonObject
        {
            ["storeyId"] = f.Storey, ["a"] = new JsonArray(0, 0), ["b"] = new JsonArray(6, 0), ["z"] = 2.75, ["value"] = q, ["caseId"] = LoadCaseTests.IdOf(f, "Q-A"),
        });
        return (f, beam, beamType);
    }

    [Theory]
    // IPE 300 (EN 10365): Wpl,y = 628.4 cm³, 42.2 kg/m, so g = 0.414 kN/m. S355, γM0 = 1.0: Mpl,Rd = 628.4e-6 · 355e3 = 223.1 kN·m.
    // 1.35 G + 1.5 Q over 6 m: MEd = (1.35 · 0.414 + 1.5 q) · 6² / 8 = (0.559 + 1.5 q) · 4.5, and η = MEd / Mpl,Rd:
    //   q =  9.5: (0.559 + 14.25) · 4.5 =  66.6 kN·m, η 0.299, oversized (under 0.60);
    //   q = 26.0: (0.559 + 39.00) · 4.5 = 178.0 kN·m, η 0.798, economic;
    //   q = 31.8: (0.559 + 47.70) · 4.5 = 217.2 kN·m, η 0.973, tight (0.95 to 1);
    //   q = 39.3: (0.559 + 58.95) · 4.5 = 267.8 kN·m, η 1.200, undersized.
    [InlineData(9.5, 0.299, "oversized")]
    [InlineData(26.0, 0.798, "economic")]
    [InlineData(31.8, 0.973, "tight")]
    [InlineData(39.3, 1.200, "undersized")]
    public void A_simply_supported_IPE_beam_lands_in_the_band_its_moment_over_Mpl_Rd_gives(double q, double eta, string band)
    {
        var (f, beam, type) = IpeBeam(q);
        var r = Row(f, beam);
        output.WriteLine(r.ToJsonString());
        Assert.Equal(eta, (double)r["utilisation"]!, 2);
        Assert.Equal(band, (string?)r["band"]);
        Assert.Equal("steel", (string?)r["material"]);
        Assert.Equal("beam", (string?)r["kind"]);
        Assert.Equal(type, (string?)r["typeId"]);
        Assert.False((bool)r["locked"]!);
        Assert.Null(r["ratio"]);
        Assert.Equal(band == "economic" ? [] : new[] { "section", "material" }, r["drivers"]!.AsArray().Select(x => (string)x!).ToArray());
        // The governing check is said, and the why names it with its η.
        Assert.False(string.IsNullOrEmpty((string?)r["governing"]!["name"]));
        Assert.Contains(((double)r["utilisation"]!).ToString("0.00", System.Globalization.CultureInfo.InvariantCulture), (string?)r["why"]);
        var all = Q(f);
        Assert.True((bool)all["indicative"]!);
        // The totals count each band's elements (the two columns are classed too).
        Assert.Equal(all["members"]!.AsArray().Count(m => (string?)m!["band"] == band), (int)all["totals"]![band]!);
        Assert.Equal(all["members"]!.AsArray().Count, (int)all["totals"]!["count"]!);
        Assert.Equal(0.60, (double)all["bands"]!["low"]!, 9);
        Assert.Equal(0.95, (double)all["bands"]!["high"]!, 9);
        // The filter by material keeps the beam alone.
        var steel = Q(f, new JsonObject { ["material"] = "steel" });
        Assert.Single(steel["members"]!.AsArray());
        Assert.Equal(1, (int)steel["totals"]!["count"]!);
    }

    [Fact]
    public void A_deep_concrete_beam_whose_bars_are_As_min_is_oversized()
    {
        // 30 × 70 of C25/30 over 6 m under 1 kN/m of Q-A. d = 0.70 − (0.030 cover + 0.008 stirrup + 0.008 half a Ø16) = 0.654 m.
        // g = 0.3 · 0.7 · 25 = 5.25 kN/m; MEd = (1.35 · 5.25 + 1.5 · 1) · 36 / 8 = 38.6 kN·m; As ≈ MEd / (fyd · 0.95 d) = 38.6e-3 / (435 · 0.621) = 1.43 cm².
        // fctm = 0.30 · 25^(2/3) = 2.565 MPa; As,min = max(0.26 · 2.565 / 500, 0.0013) · b · d = 0.001334 · 0.3 · 0.654 = 2.62 cm² > 1.43 cm²: As,min governs,
        // ρ = 0.1334 %, far under the beams' 0.8–1.5 %: oversized, by the minimum steel.
        var (f, beam, _) = DesignRunTests.SimplySupportedBeam(load: 1, beamDepth: 0.7);
        var r = Row(f, beam);
        output.WriteLine(r.ToJsonString());
        Assert.Equal("oversized", (string?)r["band"]);
        Assert.Equal("minimumSteel", (string?)r["reason"]);
        Assert.True((bool)r["ratio"]!["minimum"]!);
        Assert.Equal(0.1334, (double)r["ratio"]!["value"]!, 3);
        Assert.Equal(0.8, (double)r["ratio"]!["min"]!, 9);
        Assert.Equal(1.5, (double)r["ratio"]!["max"]!, 9);
        Assert.Contains("As,min", (string?)r["why"]);
        // A proposal (O2) may change the section or the concrete's class: what drives the band, as the parameters it will list.
        Assert.Equal(["section", "material"], r["drivers"]!.AsArray().Select(x => (string)x!).ToArray());
    }

    [Fact]
    public void A_shallow_concrete_beam_that_needs_compression_steel_is_undersized()
    {
        // 30 × 30 of C25/30 over 3 m under 60 kN/m of Q-A: d = 0.254 m, g = 2.25 kN/m, MEd = (1.35 · 2.25 + 1.5 · 60) · 9 / 8 = 104.7 kN·m.
        // K = MEd / (b d² fck) = 0.1047 / (0.3 · 0.0645 · 25) = 0.216 > K′ = 0.167 (xu/d ≤ 0.45): x/d over its limit, compression steel
        // needed, the bars 4 % of Ac at most still holding it (so the bending passes): undersized all the same.
        var (f, beam, _) = DesignRunTests.SimplySupportedBeam(load: 60, beamDepth: 0.3, span: 3);
        var r = Row(f, beam);
        output.WriteLine(r.ToJsonString());
        Assert.Equal("undersized", (string?)r["band"]);
        Assert.True((bool)r["ratio"]!["compressionSteel"]!);
    }

    [Fact]
    public void A_locked_element_or_type_is_classed_and_said_locked_in_one_undo_step()
    {
        var (f, beam, type) = IpeBeam(9.5);
        f.Run("analysis.setDesign", new JsonObject { ["ids"] = new JsonArray(beam), ["optimisationLock"] = true });
        var r = Row(f, beam);
        Assert.True((bool)r["locked"]!);
        Assert.Equal("oversized", (string?)r["band"]);
        Assert.Contains(Q(f)["notes"]!.AsArray(), n => ((string)n!).StartsWith("Locked elements"));
        f.Session.Undo();
        Assert.False((bool)Row(f, beam)["locked"]!);
        // A type's lock holds for its elements; false takes it off.
        f.Run("analysis.setDesign", new JsonObject { ["ids"] = new JsonArray(type), ["optimisationLock"] = true });
        Assert.True((bool)Row(f, beam)["locked"]!);
        f.Run("analysis.setDesign", new JsonObject { ["ids"] = new JsonArray(type), ["optimisationLock"] = false });
        Assert.False((bool)Row(f, beam)["locked"]!);
        Assert.Throws<CommandException>(() => f.Run("analysis.setDesign", new JsonObject { ["optimisationLock"] = true }));
        Assert.Throws<CommandException>(() => f.Run("analysis.setDesign", new JsonObject { ["ids"] = new JsonArray(beam), ["optimisationLock"] = "yes" }));
    }

    [Fact]
    public void The_bands_are_the_projects_per_material_and_kind_the_most_specific_winning()
    {
        // The IPE 300 at η 0.80 (the theory above): economic by default.
        var (f, beam, _) = IpeBeam(26.0);
        Assert.Equal("economic", (string?)Row(f, beam)["band"]);
        // Steel's oversized limit raised to 0.85: the beam at 0.80 is now oversized; the concrete columns keep 0.60.
        f.Run("analysis.setDesign", new JsonObject { ["optimisation"] = new JsonObject { ["steel"] = new JsonObject { ["low"] = 0.85 } } });
        var r = Row(f, beam);
        Assert.Equal("oversized", (string?)r["band"]);
        Assert.Equal(0.85, (double)r["limits"]!["low"]!, 9);
        Assert.Equal(0.95, (double)r["limits"]!["high"]!, 9);
        var bands = Q(f)["bands"]!;
        Assert.Equal(0.85, (double)bands["limits"]!["steel"]!["low"]!, 9);
        Assert.All(Q(f, new JsonObject { ["material"] = "concrete" })["members"]!.AsArray(), m => Assert.Equal(0.60, (double)m!["limits"]!["low"]!, 9));
        // A steel beam's own limit is more specific than steel's.
        f.Run("analysis.setDesign", new JsonObject { ["optimisation"] = new JsonObject { ["steel.beam"] = new JsonObject { ["low"] = 0.70 } } });
        Assert.Equal("economic", (string?)Row(f, beam)["band"]);
        // The steel beams' tight limit under 0.80: tight. (The project's at 0.78 is refused: steel's 0.85 would leave no economic band.)
        Assert.Throws<CommandException>(() => f.Run("analysis.setDesign", new JsonObject { ["optimisation"] = new JsonObject { ["high"] = 0.78 } }));
        f.Run("analysis.setDesign", new JsonObject { ["optimisation"] = new JsonObject { ["steel.beam"] = new JsonObject { ["high"] = 0.78 } } });
        Assert.Equal("tight", (string?)Row(f, beam)["band"]);
        // One undo step each.
        f.Session.Undo();
        Assert.Equal("economic", (string?)Row(f, beam)["band"]);
        // Null takes a value back to its default; optimisation null, all of them.
        f.Run("analysis.setDesign", new JsonObject { ["optimisation"] = new JsonObject { ["steel.beam"] = null } });
        Assert.Equal("oversized", (string?)Row(f, beam)["band"]);
        f.Run("analysis.setDesign", new JsonObject { ["optimisation"] = null });
        Assert.Equal("economic", (string?)Row(f, beam)["band"]);
        Assert.Null((DesignSettings.Project(f.Model))?[OptimisationSettings.Key]);
        // Refused: a low limit at or over the high one, a value out of range, an unknown kind, an element's bands.
        Assert.Throws<CommandException>(() => f.Run("analysis.setDesign", new JsonObject { ["optimisation"] = new JsonObject { ["low"] = 0.96 } }));
        Assert.Throws<CommandException>(() => f.Run("analysis.setDesign", new JsonObject { ["optimisation"] = new JsonObject { ["high"] = 1.4 } }));
        Assert.Throws<CommandException>(() => f.Run("analysis.setDesign", new JsonObject { ["optimisation"] = new JsonObject { ["steel.girder"] = new JsonObject { ["low"] = 0.5 } } }));
        Assert.Throws<CommandException>(() => f.Run("analysis.setDesign", new JsonObject { ["optimisation"] = new JsonObject { ["criterion"] = "speed" } }));
        Assert.Throws<CommandException>(() => f.Run("analysis.setDesign", new JsonObject { ["ids"] = new JsonArray(beam), ["optimisation"] = new JsonObject { ["low"] = 0.5 } }));
        // The criterion and the reinforcement bands are kept for the proposals (O2).
        f.Run("analysis.setDesign", new JsonObject { ["optimisation"] = new JsonObject { ["criterion"] = "mass", ["reinforcement"] = new JsonObject { ["beam"] = new JsonObject { ["min"] = 0.6 } } } });
        var b2 = Q(f)["bands"]!;
        Assert.Equal("mass", (string?)b2["criterion"]);
        Assert.Equal(0.6, (double)b2["reinforcement"]!["beam"]!["min"]!, 9);
        Assert.Equal(1.5, (double)b2["reinforcement"]!["beam"]!["max"]!, 9);
    }

    [Fact]
    public void The_concrete_reinforcement_band_is_the_projects()
    {
        // The deep beam above at ρ 0.133 %: with the beams' band lowered to 0.1–1.5 % and As,min still governing, it stays oversized by the
        // minimum; the ratio said against the band the project gives.
        var (f, beam, _) = DesignRunTests.SimplySupportedBeam(load: 1, beamDepth: 0.7);
        f.Run("analysis.setDesign", new JsonObject { ["optimisation"] = new JsonObject { ["reinforcement"] = new JsonObject { ["beam"] = new JsonObject { ["min"] = 0.1 } } } });
        var r = Row(f, beam);
        Assert.Equal(0.1, (double)r["ratio"]!["min"]!, 9);
        Assert.Equal("oversized", (string?)r["band"]);
        Assert.Throws<CommandException>(() => f.Run("analysis.setDesign", new JsonObject { ["optimisation"] = new JsonObject { ["reinforcement"] = new JsonObject { ["beam"] = new JsonObject { ["min"] = 2.0 } } } }));
    }
}
