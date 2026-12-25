using System.Text.Json.Nodes;
using Lapin.Analysis;
using Lapin.Analysis.Design;
using Lapin.Model;
using Lapin.Platform;

namespace Lapin.Engine.Tests;

/// <summary>
/// The cover design of EN 1992-1-1 4.4.1 as Lapin's own settings and NDPs (docs/plan-fem.md §12.3; GitHub #120, the maintainer's
/// stage 3 "the missing clauses, one PR each, tests first"): the recommended profile's values, the pack's, the project's choices,
/// and what a run takes when the project asks for the derived cover. The tables and the worked examples are in
/// Ec2WorkedExamplesJrcCoverTests, Ec2WorkedExamplesCcip* and Ec2SpainGuideExposureCoverTests.
/// </summary>
public class CoverDesignTests
{
    static JsonObject Q(Fixture f, string q, JsonObject? a = null) => f.Session.Query($"analysis.{q}", a ?? [])!.AsObject();

    static double LOverD(Fixture f, string beam) =>
        Q(f, "check", new JsonObject { ["id"] = beam })["members"]!.AsArray()[0]!["checks"]!.AsArray().Select(c => c!.AsObject())
            .Single(c => (string?)c["key"] == "concrete.deflection")["values"]!.AsArray().Single(v => (string?)v!["name"] == "L/d")!["value"]!.GetValue<double>();

    static IEnumerable<string> CoverNotes(Fixture f) => Q(f, "checks")["notes"]!.AsArray().Select(n => (string)n!).Where(n => n.StartsWith("Cover (EN 1992-1-1 4.4.1)"));

    [Fact]
    public void The_recommended_profile_holds_the_values_of_4_4_1()
    {
        // EN 1992-1-1 4.4.1.2(2): the floor of cmin is 10 mm; 4.4.1.3(1)P: Δcdev 10 mm; (3): 10 ≥ Δcdev ≥ 5 mm in situ under a quality
        // system that measures the cover, the least taken; (4): 10 ≥ Δcdev ≥ 0 mm where an accurate device rejects members out of
        // tolerance, the least taken; 4.4.1.2(3): cmin,b + 5 mm over a 32 mm aggregate; Tables 4.3N and 4.4N are the recommended ones.
        var n = ConcreteNdp.RecommendedProfile;
        Assert.Equal(10, n.CoverMin, 12);
        Assert.Equal(10, n.CoverDeviation, 12);
        Assert.Equal(5, n.CoverDeviationInSitu, 12);
        Assert.Equal(0, n.CoverDeviationPrecast, 12);
        Assert.Equal(32, n.CoverAggregateLimit, 12);
        Assert.Equal(5, n.CoverAggregateExtra, 12);
        Assert.Equal(1, n.CoverStructuralClasses, 12);
        Assert.Equal(0.010, CoverDesign.Deviation("normal", n), 12);
        Assert.Equal(0.005, CoverDesign.Deviation("inSitu", n), 12);
        Assert.Equal(0.0, CoverDesign.Deviation("precast", n), 12);
    }

    [Fact]
    public void The_nominal_cover_is_specified_at_the_next_5_mm_up_and_never_under_the_floor_of_10_mm()
    {
        // cnom 42 mm (32 mm bar, 10 mm deviation) is specified as 45 mm and a cnom already on a step stays: 35 mm is 35 mm, with no
        // float noise taking it to 40. A 6 mm bar and 5 mm durability cover under the 10 mm floor: cmin 10, cnom 20 with Δcdev 10.
        var ndp = ConcreteNdp.RecommendedProfile;
        Assert.Equal(0.045, CoverDesign.Nominal(0.032, 0, 0.025, 0.010, 0, ndp).Specified, 12);
        Assert.Equal(0.035, CoverDesign.Nominal(0.020, 0, 0.025, 0.010, 0, ndp).Specified, 12);
        var floor = CoverDesign.Nominal(0.006, 0, 0.005, 0.010, 0, ndp);
        Assert.Equal(0.010, floor.Min, 12);
        Assert.Equal(0.020, floor.Nominal, 12);
        // A profile with its own floor and deviation takes them.
        var own = ndp with { CoverMin = 20, CoverDeviation = 15 };
        var r = CoverDesign.Nominal(0.006, 0, 0.005, CoverDesign.Deviation("normal", own), 0, own);
        Assert.Equal(0.020, r.Min, 12);
        Assert.Equal(0.035, r.Nominal, 12);
    }

    [Fact]
    public void The_stirrups_own_cover_is_its_diameter_where_the_bar_is_less_than_twice_the_stirrup()
    {
        // EN 1992-1-1 4.4.1.2(3): cmin,b is the diameter of the bar, and a stirrup is a bar. The cover to the stirrup carries the main
        // bar by its diameter less the stirrup's and the stirrup by its own: a 16 mm bar over a 12 mm stirrup in X0 (cmin,dur 10 mm,
        // normal control) is cmin 12 mm, cnom 22 mm, 25 mm specified, not 10 mm, 20 mm and 20 mm. A 25 mm bar over an 8 mm stirrup
        // (the bar governs: 17 mm) and the cover to a bar itself (no stirrup) keep their values.
        var ndp = ConcreteNdp.RecommendedProfile;
        var tight = CoverDesign.Nominal(0.016, 0.012, 0.010, 0.010, 0, ndp);
        Assert.Equal(0.012, tight.MinBond, 12);
        Assert.Equal(0.022, tight.Nominal, 12);
        Assert.Equal(0.025, tight.Specified, 12);
        Assert.Equal(0.017, CoverDesign.Bond(0.025, 0.008, 0, ndp), 12);
        Assert.Equal(0.016, CoverDesign.Bond(0.016, 0, 0, ndp), 12);
        // The aggregate's 5 mm comes on whichever governs.
        Assert.Equal(0.017, CoverDesign.Bond(0.016, 0.012, 0.040, ndp), 12);
    }

    [Fact]
    public void A_pack_profile_may_set_the_cover_values_within_their_bounds_and_the_design_reads_them()
    {
        var s = NdpRuleSection.Instance;
        JsonObject One(string key, double v) => new() { ["profiles"] = new JsonArray(new JsonObject { ["name"] = "office", ["values"] = new JsonObject { [key] = v } }) };
        Assert.Contains("between 0 and 30", Assert.Throws<CommandException>(() => s.Check(One("coverDeviation", 31))).Message);
        Assert.Contains("between 0 and 1", Assert.Throws<CommandException>(() => s.Check(One("coverStructuralClasses", 2))).Message);
        Assert.Equal(7, (double)s.Check(One("coverDeviation", 7))["profiles"]![0]!["values"]!["coverDeviation"]!, 9);
        var f = LoadCaseTests.F();
        var pack = (string)f.Run("rules.create", new JsonObject { ["from"] = RulePacks.Builtin, ["name"] = "Mine", ["activate"] = true })!["id"]!;
        f.Run("rules.update", new JsonObject
        {
            ["id"] = pack, ["section"] = "concreteNdps",
            ["values"] = new JsonObject
            {
                ["profiles"] = new JsonArray(
                    new JsonObject { ["name"] = "office", ["values"] = new JsonObject { ["coverDeviation"] = 7, ["coverDeviationInSitu"] = 3, ["coverMin"] = 15, ["coverAggregateLimit"] = 20, ["coverAggregateExtra"] = 8, ["coverStructuralClasses"] = 0 } },
                    new JsonObject { ["name"] = "plain" }),
            },
        });
        var office = ConcreteNdp.Of(f.Session.Reader.Model, "office");
        Assert.Equal(0.007, CoverDesign.Deviation("normal", office), 12);
        Assert.Equal(0.003, CoverDesign.Deviation("inSitu", office), 12);
        Assert.Equal(15, office.CoverMin, 12);
        Assert.Equal(0.028, CoverDesign.Bond(0.020, 0, 0.025, office), 12);
        Assert.Equal(0, office.CoverStructuralClasses, 12);
        // A profile that sets none keeps the recommended ones.
        var plain = ConcreteNdp.Of(f.Session.Reader.Model, "plain");
        Assert.Equal(10, plain.CoverDeviation, 12);
        Assert.Equal(1, plain.CoverStructuralClasses, 12);
    }

    [Fact]
    public void The_project_chooses_where_its_cover_comes_from_and_what_it_takes_and_a_wrong_value_is_refused()
    {
        var f = LoadCaseTests.F();
        var opts = Q(f, "designOptions");
        Assert.Equal("setting", (string?)opts["defaults"]!["coverFrom"]);
        Assert.Equal("normal", (string?)opts["defaults"]!["coverControl"]);
        Assert.Equal(50, (double)opts["defaults"]!["workingLife"]!, 9);
        Assert.Equal(["setting", "design"], opts["coverFrom"]!.AsArray().Select(x => (string?)x));
        Assert.Equal(["normal", "inSitu", "precast"], opts["coverControl"]!.AsArray().Select(x => (string?)x));
        Assert.Equal(["normal", "special"], opts["concreteQuality"]!.AsArray().Select(x => (string?)x));
        f.Run("analysis.setDesign", new JsonObject { ["coverFrom"] = "design", ["coverControl"] = "inSitu", ["concreteQuality"] = "special", ["workingLife"] = 100, ["aggregate"] = 0.04, ["coverDurability"] = 0.02 });
        var own = Q(f, "designOptions")["project"]!;
        Assert.Equal("design", (string?)own["coverFrom"]);
        Assert.Equal("inSitu", (string?)own["coverControl"]);
        Assert.Equal(100, (double)own["workingLife"]!, 9);
        Assert.Throws<CommandException>(() => f.Run("analysis.setDesign", new JsonObject { ["coverFrom"] = "guess" }));
        Assert.Throws<CommandException>(() => f.Run("analysis.setDesign", new JsonObject { ["coverControl"] = "never" }));
        Assert.Throws<CommandException>(() => f.Run("analysis.setDesign", new JsonObject { ["workingLife"] = 5 }));
        Assert.Throws<CommandException>(() => f.Run("analysis.setDesign", new JsonObject { ["aggregate"] = 0.5 }));
        // Review of the contribution: none is asked for with null; 0 is outside the 4 mm to 100 mm range and is refused.
        Assert.Throws<CommandException>(() => f.Run("analysis.setDesign", new JsonObject { ["aggregate"] = 0 }));
        f.Run("analysis.setDesign", new JsonObject { ["coverFrom"] = null, ["coverControl"] = null, ["concreteQuality"] = null, ["workingLife"] = null, ["aggregate"] = null, ["coverDurability"] = null });
        Assert.Null(Q(f, "designOptions")["project"]);
    }

    [Fact]
    public void A_run_takes_the_project_cover_unless_it_asks_for_the_derived_one()
    {
        // The beam of DesignRunTests: 300 × 500 of C25/30 over 6 m, bars of 16 mm and stirrups of 8 mm, so d = 500 − cover − 8 − 8.
        var (f, beam, _) = DesignRunTests.SimplySupportedBeam();
        var plain = LOverD(f, beam);
        Assert.Empty(CoverNotes(f));

        // coverFrom design, XC2 (the project's default class), C25/30 (under C35/45), 50 years, no slab geometry: S4, cmin,dur 25 mm
        // (Table 4.4N), cmin,b 16 − 8 = 8 mm, cmin 25 mm, cnom 25 + 10 = 35 mm to the stirrups: d = 500 − 35 − 8 − 8 = 449 mm. The
        // project's own 30 mm is not used.
        f.Run("analysis.setDesign", new JsonObject { ["coverFrom"] = "design" });
        var designed = LOverD(f, beam);
        Assert.Equal(plain * 0.454 / 0.449, designed, 2);
        var note = Assert.Single(CoverNotes(f));
        Assert.Contains("structural class S4", note);
        Assert.Contains("cmin,dur 25 mm", note);
        Assert.Contains("cnom 35 mm, taken as 35 mm to the stirrups", note);
        // The interface translates this note by its words (ui/src/i18n patterns), so its text is pinned whole.
        Assert.Equal("Cover (EN 1992-1-1 4.4.1): cmin,dur 25 mm (Table 4.4N, XC2, structural class S4 of Table 4.3N: fck 25 MPa, 50 years); " +
            "cmin,b 8 mm (the greater of the 16 mm bar less its 8 mm stirrup and the stirrup's own diameter); cmin 25 mm; Δcdev 10 mm; " +
            "cnom 35 mm, taken as 35 mm to the stirrups (the project's cover setting is not used). Fire resistance is not read.", note);

        // A 100-year life is two classes more, S6: XC2 reads 35 mm, cnom 45 mm, d = 439 mm.
        f.Run("analysis.setDesign", new JsonObject { ["workingLife"] = 100 });
        Assert.Equal(plain * 0.454 / 0.439, LOverD(f, beam), 2);
        // Special quality control of the production is one class less, S5: 30 mm, cnom 40 mm, d = 444 mm.
        f.Run("analysis.setDesign", new JsonObject { ["concreteQuality"] = "special" });
        Assert.Equal(plain * 0.454 / 0.444, LOverD(f, beam), 2);
        // Precast under accurate measurement takes no deviation: S5 30 mm, cnom 30 mm, d = 454 mm, the project's own depth again.
        f.Run("analysis.setDesign", new JsonObject { ["coverControl"] = "precast" });
        Assert.Equal(plain, LOverD(f, beam), 2);
        // The project's own cmin,dur over Table 4.4N: 20 mm, a 20 mm cover with the in-situ 5 mm, 25 mm, d = 459 mm.
        f.Run("analysis.setDesign", new JsonObject { ["workingLife"] = null, ["concreteQuality"] = null, ["coverControl"] = "inSitu", ["coverDurability"] = 0.020 });
        Assert.Equal(plain * 0.454 / 0.459, LOverD(f, beam), 2);
        Assert.Equal("Cover (EN 1992-1-1 4.4.1): cmin,dur 20 mm (the project's); " +
            "cmin,b 8 mm (the greater of the 16 mm bar less its 8 mm stirrup and the stirrup's own diameter); cmin 20 mm; Δcdev 5 mm; " +
            "cnom 25 mm, taken as 25 mm to the stirrups (the project's cover setting is not used). Fire resistance is not read.", Assert.Single(CoverNotes(f)));

        // Back to the setting: the notes are gone and the depth is the project's again.
        f.Run("analysis.setDesign", new JsonObject { ["coverFrom"] = "setting" });
        Assert.Equal(plain, LOverD(f, beam), 2);
        Assert.Empty(CoverNotes(f));
    }

    [Fact]
    public void A_run_keeps_the_project_cover_and_says_why_where_the_annex_has_a_table_of_its_own_or_the_class_has_none()
    {
        var (f, beam, _) = DesignRunTests.SimplySupportedBeam();
        var plain = LOverD(f, beam);
        // The es profile reads cmin,dur from a table of its own (cement type and fck): with none given the project's cover stays.
        f.Run("analysis.setDesign", new JsonObject { ["coverFrom"] = "design", ["concreteNdp"] = "es" });
        Assert.Equal(plain, LOverD(f, beam), 2);
        var note = Assert.Single(CoverNotes(f));
        Assert.Contains("not derived", note);
        Assert.Contains("coverDurability", note);
        Assert.Contains("The project's cover 30 mm is taken", note);
        Assert.Equal("Cover (EN 1992-1-1 4.4.1) not derived: Código Estructural, Anejo 19 (Spain) reads cmin,dur from a table of its own that Lapin does not hold: give cmin,dur (coverDurability). The project's cover 30 mm is taken.", note);
        // Given one (the guide's Table 4.1.3.a, XC2, CEM I, 25 ≤ fck < 40: 15 mm), cnom = 15 + 10 = 25 mm: d = 459 mm.
        f.Run("analysis.setDesign", new JsonObject { ["coverDurability"] = 0.015 });
        Assert.Equal(plain * 0.454 / 0.459, LOverD(f, beam), 2);
        // A chemical-attack class has no column in Table 4.4N: the recommended profile says so, and the cover stays the project's.
        f.Run("analysis.setDesign", new JsonObject { ["concreteNdp"] = null, ["coverDurability"] = null, ["exposureClass"] = "XA1" });
        Assert.Equal(plain, LOverD(f, beam), 2);
        Assert.Equal("Cover (EN 1992-1-1 4.4.1) not derived: Table 4.4N has no column for XA1: give cmin,dur (coverDurability). The project's cover 30 mm is taken.", Assert.Single(CoverNotes(f)));
    }

    [Fact]
    public void A_beam_checked_by_ACI_318_says_nothing_of_4_4_1()
    {
        // ACI 318-25's checks take their clear cover (20.5.1.3) from the project's setting or the rebar layout, so a note on EN 1992-1-1 4.4.1's would not be true of them.
        var (f, beam, _) = DesignRunTests.SimplySupportedBeam();
        f.Run("analysis.setDesign", new JsonObject { ["concreteStandard"] = "ACI318-25", ["coverFrom"] = "design" });
        var checks = Q(f, "check", new JsonObject { ["id"] = beam })["members"]!.AsArray()[0]!["checks"]!.AsArray().Select(c => c!.AsObject()).ToList();
        Assert.Contains(checks, c => ((string?)c["key"])!.StartsWith("aci."));
        Assert.Empty(CoverNotes(f));
    }

    [Fact]
    public void A_slab_no_deeper_than_the_design_cover_and_bar_keeps_the_columns_punching_rows_as_not_verified()
    {
        // Review of the contribution: with the cover from the design, a thin slab's effective depth t − cover − bar can be nil, and the
        // punching check (6.4) dropped its rows without a word. A 60 mm slab in XS3 (C25/30, 16 mm bars): structural class S3 for the
        // slab, cmin,dur 40 mm (Table 4.4N), cnom 50 mm, so cover + bar = 66 mm over the 60 mm. The project's own 30 mm cover leaves 14 mm, where
        // the middle column has its row worked out; the design's leaves none and the row stays, not verified, with its reason.
        var (f, slab, _) = DesignRunTests.FlatSlabWithColumn(slabThickness: 0.06);
        var setting = PunchingRows(f, slab);
        Assert.DoesNotContain("effective depth", (string)setting.Single(r => ((string)r["name"]!).Contains("C40x40"))["note"]!);
        Assert.Equal(0.014, DesignRunTests.Val(DesignRunTests.PunchingOf(f, slab).Check, "d"), 4);

        f.Run("analysis.setDesign", new JsonObject { ["coverFrom"] = "design", ["exposureClass"] = "XS3" });
        var design = PunchingRows(f, slab);
        // Every column that meets the slab and has no beams framing in both ways has its row, as on a ribbed floor: the middle column's
        // and the four on its lines (which the working path leaves out of its rows, naming them in the notes).
        Assert.Equal(5, design.Count);
        Assert.All(design, r => Assert.False((bool)r["done"]!));
        Assert.Contains((string)setting.Single()["key"]!, design.Select(r => (string)r["key"]!));
        var middle = design.Single(r => ((string)r["name"]!).Contains("C40x40"));
        Assert.False((bool)middle["done"]!);
        Assert.False((bool)middle["ok"]!);
        Assert.Equal("SR EN 1992-1-1 6.4", (string)middle["clause"]!);
        Assert.Contains("no effective depth", (string)middle["note"]!);
        Assert.Contains("50 + 16 mm", (string)middle["note"]!);
        Assert.Contains("not verified", (string)middle["note"]!);
    }

    [Fact]
    public void A_slab_with_no_effective_depth_under_the_design_cover_keeps_its_bars_and_shear_as_not_verified()
    {
        // Review of the contribution: a 65 mm slab in XS3 (C25/30, 16 mm bars, 8 mm stirrups) has cnom 50 mm (S3 for the slab, cmin,dur 40 mm,
        // Table 4.4N), so its edge distance is 50 + 8 + 16/2 = 66 mm: dx = 65 − 66 = −1 mm and dy = −1 − 16 = −17 mm. The bars it needs came
        // out as nil and the shear passed on the strength of nothing; both rows stay, not verified, and the columns keep their punching rows.
        var (f, slab, _) = DesignRunTests.FlatSlabWithColumn(slabThickness: 0.065);
        var setting = SurfaceRows(f, slab);
        Assert.True((bool)setting.Single(r => (string)r["key"]! == "concrete.shellBars")["done"]!);
        Assert.Contains(setting, r => (string)r["key"]! == "concrete.slabShear");

        f.Run("analysis.setDesign", new JsonObject { ["coverFrom"] = "design", ["exposureClass"] = "XS3" });
        var design = SurfaceRows(f, slab);
        var bars = design.Single(r => (string)r["key"]! == "concrete.shellBars");
        var shear = design.Single(r => (string)r["key"]! == "concrete.slabShear");
        Assert.All(new[] { bars, shear }, r => Assert.False((bool)r["done"]!));
        Assert.Contains("effective depth is -1 mm along x and -17 mm along y", (string)bars["note"]!);
        Assert.Contains("no depth to design the bars at", (string)bars["note"]!);
        Assert.Contains("no depth to check the shear at", (string)shear["note"]!);
        Assert.Equal(5, design.Count(r => ((string)r["key"]!).StartsWith("concrete.punching")));
    }

    [Fact]
    public void The_punching_depth_of_a_slab_is_settled_from_the_laid_top_bars_before_it_is_called_nil()
    {
        // Review of the contribution: a 60 mm slab under the design's cnom 50 mm and Ø16 has none left at the project's cover and bar (66 mm),
        // but top bars laid at their own 15 mm cover sit 21 mm (T1, Ø12) and 15 + 12 + 6 = 33 mm (T2, Ø12, on T1) below the top face,
        // so d = 60 − (21 + 33)/2 = 33 mm and the check runs; the row was rejected before the bars were read.
        var (f, slab, _) = DesignRunTests.FlatSlabWithColumn(slabThickness: 0.06);
        f.Run("analysis.setDesign", new JsonObject { ["coverFrom"] = "design", ["exposureClass"] = "XS3" });
        f.Run("rebar.addSet", new JsonObject { ["host"] = slab, ["layer"] = "T1", ["angle"] = 0, ["diameter"] = 0.012, ["cover"] = 0.015, ["step"] = 0.15 });
        f.Run("rebar.addSet", new JsonObject { ["host"] = slab, ["layer"] = "T2", ["angle"] = 90, ["diameter"] = 0.012, ["cover"] = 0.015, ["step"] = 0.15 });
        var (check, _) = DesignRunTests.PunchingOf(f, slab);
        Assert.True((bool)check["done"]!);
        Assert.Equal(0.033, DesignRunTests.Val(check, "d"), 4);
        Assert.DoesNotContain("no effective depth", (string)check["note"]!);
    }

    [Fact]
    public void The_bond_cover_of_a_member_takes_the_diameters_of_its_own_bars_and_stirrups_and_the_projects_where_it_has_none()
    {
        // cmin,b read the project's bar and stirrup (16 and 8 mm) for every member, so a beam whose bottom bars are 32 mm had the cover of
        // one with 16 mm bars: 8 mm for the bond, not 24. The depth keeps the project's diameters (its cover
        // setting's), as it does without the derived cover. cmin,dur is given at 10 mm so that the bond is what can raise the cover.
        var (f, beam, _) = DesignRunTests.SimplySupportedBeam(rebar: true);
        f.Run("analysis.setDesign", new JsonObject { ["coverFrom"] = "design", ["coverDurability"] = 0.01 });
        // The project's own: cmin,b 8 mm, under the floor of 10 mm, which governs: cnom 20 mm and d = 500 − 20 − 8 − 8 = 464 mm.
        var own = Assert.Single(CoverNotes(f));
        Assert.Contains("cmin,b 8 mm (the greater of the 16 mm bar less its 8 mm stirrup and the stirrup's own diameter); cmin 10 mm; Δcdev 10 mm; cnom 20 mm, taken as 20 mm to the stirrups", own);
        var plain = LOverD(f, beam);

        // A 32 mm bar modelled along the beam's bottom face: cmin,b 32 − 8 = 24 mm, cnom 34 mm taken as 35 mm, d = 449 mm.
        var top = Lapin.Structure.Beams.Top(f.Model, f.Model.Get(beam)!);
        var along = (string)f.Run("view.create", new JsonObject { ["kind"] = "section", ["start"] = new JsonArray(0, 0), ["end"] = new JsonArray(6, 0), ["scale"] = 50 })!["id"]!;
        var bar = (string)f.Run("rebar.add", new JsonObject { ["viewId"] = along, ["shape"] = "straight", ["at"] = new JsonArray(1, top - 0.45), ["params"] = new JsonObject { ["length"] = 4 }, ["diameter"] = 0.032, ["layer"] = "Bottom" })!["id"]!;
        Assert.Equal(beam, f.Model.Get(bar)!.Str("host"));
        Assert.Contains(CoverNotes(f), n => n.Contains("cmin,b 24 mm (the greater of the 32 mm bar less its 8 mm stirrup and the stirrup's own diameter); cmin 24 mm; Δcdev 10 mm; cnom 34 mm, taken as 35 mm to the stirrups"));
        Assert.Equal(plain * 0.464 / 0.449, LOverD(f, beam), 2);

        // The stirrups of its type, 12 mm: cmin,b 32 − 12 = 20 mm, cnom 30 mm, d = 500 − 30 − 8 − 8 = 454 mm.
        f.Run("rebar.setTypeStirrups", new JsonObject { ["id"] = f.Model.RelatingOf(beam, IfcClass.RelDefinesByType)!.Id, ["enabled"] = true, ["diameter"] = 0.012, ["step"] = 0.15 });
        Assert.Contains(CoverNotes(f), n => n.Contains("cmin,b 20 mm (the greater of the 32 mm bar less its 12 mm stirrup and the stirrup's own diameter); cmin 20 mm; Δcdev 10 mm; cnom 30 mm, taken as 30 mm to the stirrups"));
    }

    [Fact]
    public void The_bond_cover_of_a_column_and_a_slab_takes_the_diameter_of_the_bars_laid_in_them()
    {
        // A column's bars are its type's (the rebar module's column bars), a slab's are the sets laid in it: the largest diameter of either.
        var (f, _, column) = DesignRunTests.SimplySupportedBeam(rebar: true);
        var type = f.Model.RelatingOf(column, IfcClass.RelDefinesByType)!.Id;
        f.Run("rebar.setTypeStirrups", new JsonObject { ["id"] = type, ["enabled"] = true, ["diameter"] = 0.008, ["step"] = 0.2 });
        f.Run("rebar.setColumnBars", new JsonObject { ["id"] = type, ["enabled"] = true, ["perFace"] = 3, ["diameter"] = 0.025 });
        f.Run("analysis.setDesign", new JsonObject { ["coverFrom"] = "design" });
        Assert.Contains(CoverNotes(f), n => n.Contains("cmin,b 17 mm (the greater of the 25 mm bar less its 8 mm stirrup and the stirrup's own diameter)"));

        var (g, slab, _) = DesignRunTests.FlatSlabWithColumn();
        g.Run("analysis.setDesign", new JsonObject { ["coverFrom"] = "design" });
        Assert.Contains(CoverNotes(g), n => n.Contains("cmin,b 8 mm (the greater of the 16 mm bar less its 8 mm stirrup"));
        g.Run("rebar.addSet", new JsonObject { ["host"] = slab, ["layer"] = "T1", ["angle"] = 0, ["diameter"] = 0.025, ["step"] = 0.15 });
        Assert.Contains(CoverNotes(g), n => n.Contains("cmin,b 17 mm (the greater of the 25 mm bar less its 8 mm stirrup and the stirrup's own diameter)"));
    }

    [Fact]
    public void The_run_note_says_what_an_aggregate_over_32_mm_adds_to_cmin_b()
    {
        // With a 40 mm aggregate cmin,b is 5 mm more (4.4.1.2(3)); the note once left it out, so its 8 mm read as the greater of the bar less
        // the stirrup and the stirrup's diameter when the run had taken 13. The interface translates
        // this note by its words (ui/src/i18n patterns), so its text is pinned whole.
        var (f, _, _) = DesignRunTests.SimplySupportedBeam();
        f.Run("analysis.setDesign", new JsonObject { ["coverFrom"] = "design", ["aggregate"] = 0.04 });
        Assert.Equal("Cover (EN 1992-1-1 4.4.1): cmin,dur 25 mm (Table 4.4N, XC2, structural class S4 of Table 4.3N: fck 25 MPa, 50 years); " +
            "cmin,b 13 mm (the greater of the 16 mm bar less its 8 mm stirrup and the stirrup's own diameter, plus 5 mm for an aggregate over 32 mm); cmin 25 mm; Δcdev 10 mm; " +
            "cnom 35 mm, taken as 35 mm to the stirrups (the project's cover setting is not used). Fire resistance is not read.", Assert.Single(CoverNotes(f)));
        // At 32 mm or under there is nothing to add, and the note reads as before.
        f.Run("analysis.setDesign", new JsonObject { ["aggregate"] = 0.032 });
        Assert.DoesNotContain("aggregate", Assert.Single(CoverNotes(f)));
    }

    static List<JsonObject> MemberRows(Fixture f, string source) =>
        Q(f, "check", new JsonObject { ["id"] = source })["members"]!.AsArray()[0]!["checks"]!.AsArray().Select(c => c!.AsObject()).ToList();

    [Fact]
    public void A_beam_with_no_effective_depth_under_the_design_cover_keeps_its_rows_as_not_verified()
    {
        // A 100 mm beam under cmin,dur 100 mm (the project's, the most the setting takes) and Δcdev 10 mm has cnom 110 mm, so its edge
        // distance is 110 + 8 + 16/2 = 126 mm and d = 100 − 126 = −26 mm; the bending, the shear and the span/depth all ran on that and
        // came out complete. The project's own 30 mm leaves 54 mm, where the rows are worked out.
        var (f, beam, _) = DesignRunTests.SimplySupportedBeam(load: 1, beamDepth: 0.1);
        Assert.True((bool)MemberRows(f, beam).Single(r => (string)r["key"]! == "concrete.bending")["done"]!);

        f.Run("analysis.setDesign", new JsonObject { ["coverFrom"] = "design", ["coverDurability"] = 0.1 });
        var rows = MemberRows(f, beam);
        Assert.Equal(["concrete.bending", "concrete.shear", "concrete.deflection"], rows.Select(r => (string)r["key"]!));
        Assert.All(rows, r => Assert.False((bool)r["done"]!));
        Assert.Contains("The section (300 × 100 mm) is too shallow for its cover and bars (cover 110 mm, stirrup 8 mm, bar 16 mm): the effective depth is -26 mm, so there is no depth to design the bars at: the row is not verified.", (string)rows[0]["note"]!);
        Assert.Contains("no depth to check the shear at", (string)rows[1]["note"]!);
        Assert.Contains("no depth to check the span/depth at", (string)rows[2]["note"]!);
        Assert.Equal(-26, DesignRunTests.Val(rows[0], "d"), 6);
        var member = Q(f, "checks")["members"]!.AsArray().Single(m => (string)m!["sourceId"]! == beam)!;
        Assert.False((bool)member["done"]!);
        Assert.DoesNotContain(Q(f, "reinforcement")["members"]!.AsArray(), m => (string)m!["sourceId"]! == beam);
    }

    [Fact]
    public void A_column_no_wider_than_the_design_cover_and_bars_keeps_its_rows_as_not_verified()
    {
        // The same for a column, whose depth is the least of its two sides: 100 × 300 mm under the design cover (cnom 110 mm, edge 126 mm)
        // has none, and the project's own 30 mm leaves 54 mm.
        var (f, _, column) = DesignRunTests.SimplySupportedBeam(load: 1, columnWidth: 0.1);
        Assert.True((bool)MemberRows(f, column).Single(r => (string)r["key"]! == "concrete.column")["done"]!);

        f.Run("analysis.setDesign", new JsonObject { ["coverFrom"] = "design", ["coverDurability"] = 0.1 });
        var rows = MemberRows(f, column);
        Assert.Equal(["concrete.column", "concrete.shear"], rows.Select(r => (string)r["key"]!));
        Assert.All(rows, r => Assert.False((bool)r["done"]!));
        Assert.Contains("The section (100 × 300 mm) is too shallow for its cover and bars (cover 110 mm, stirrup 8 mm, bar 16 mm): the effective depth is -26 mm, so there is no depth to design the bars at: the row is not verified.", (string)rows[0]["note"]!);
        Assert.Contains("no depth to check the shear at", (string)rows[1]["note"]!);
    }

    [Fact]
    public void A_slab_with_no_effective_depth_is_not_verified_in_the_summary_and_asks_no_steel()
    {
        // A 65 mm slab in XS3 has its bars and shear rows not verified (the test above), but its summary once read utilisation 0, ok, with
        // four layers of 0 cm²/m, which the interface shows as a green slab that needs no steel.
        var (f, slab, _) = DesignRunTests.FlatSlabWithColumn(slabThickness: 0.065);
        var setting = Q(f, "checks")["surfaces"]!.AsArray().Single(s => (string)s!["sourceId"]! == slab)!;
        Assert.True((bool)setting["done"]!);
        Assert.NotNull(setting["reinforcement"]);
        Assert.Contains(Q(f, "reinforcement")["surfaces"]!.AsArray(), s => (string)s!["sourceId"]! == slab);

        f.Run("analysis.setDesign", new JsonObject { ["coverFrom"] = "design", ["exposureClass"] = "XS3" });
        var design = Q(f, "checks")["surfaces"]!.AsArray().Single(s => (string)s!["sourceId"]! == slab)!;
        Assert.False((bool)design["done"]!);
        Assert.False((bool)design["ok"]!);
        Assert.Null(design["reinforcement"]);
        var detail = Q(f, "check", new JsonObject { ["id"] = slab })["surfaces"]!.AsArray()[0]!;
        Assert.False((bool)detail["done"]!);
        Assert.DoesNotContain(Q(f, "reinforcement")["surfaces"]!.AsArray(), s => (string)s!["sourceId"]! == slab);
        var row = Lapin.Analysis.Design.DesignSchedule.Rows(f.Session.Reader).Single(r => r.Key == slab);
        Assert.Equal("Not verified", row.Cells[^1]);
        Assert.Equal(-1, row.Utilisation);
    }

    [Fact]
    public void A_slab_with_no_depth_at_the_project_cover_finds_the_laid_bars_when_the_first_strip_misses_them()
    {
        // The punching depth of a slab with none left at the project's cover started from a strip of the slab's thickness (the column
        // plus 3 × 60 mm each side), and a top-up set laid round the column over a smaller region did not hold that strip, so no bars were
        // read and the row was lost. The set's region reaches 120 mm out from the column: it holds a strip of 3d for d up to 40 mm, and the
        // bars (T1 Ø12, T2 Ø12, cover 15 mm: 21 and 33 mm to their axes) set d = 60 − 27 = 33 mm.
        var (f, slab, _) = DesignRunTests.FlatSlabWithColumn(slabThickness: 0.06);
        f.Run("analysis.setDesign", new JsonObject { ["coverFrom"] = "design", ["exposureClass"] = "XS3" });
        var region = AnalysisRunTests.Rect(2.68, 1.68, 3.32, 2.32);
        f.Run("rebar.addSet", new JsonObject { ["host"] = slab, ["layer"] = "T1", ["angle"] = 0, ["diameter"] = 0.012, ["cover"] = 0.015, ["step"] = 0.15, ["region"] = region.DeepClone() });
        f.Run("rebar.addSet", new JsonObject { ["host"] = slab, ["layer"] = "T2", ["angle"] = 90, ["diameter"] = 0.012, ["cover"] = 0.015, ["step"] = 0.15, ["region"] = region.DeepClone() });
        var (check, _) = DesignRunTests.PunchingOf(f, slab);
        Assert.True((bool)check["done"]!);
        Assert.Equal(0.033, DesignRunTests.Val(check, "d"), 4);
    }

    static List<JsonObject> SurfaceRows(Fixture f, string slab) =>
        Q(f, "check", new JsonObject { ["id"] = slab })["surfaces"]!.AsArray()[0]!["checks"]!.AsArray().Select(c => c!.AsObject()).ToList();

    static List<JsonObject> PunchingRows(Fixture f, string slab) =>
        Q(f, "check", new JsonObject { ["id"] = slab })["surfaces"]!.AsArray()[0]!["checks"]!.AsArray().Select(c => c!.AsObject())
            .Where(c => ((string?)c["key"])!.StartsWith("concrete.punching")).ToList();

    [Fact]
    public void A_slab_takes_the_structural_class_one_lower_for_its_geometry()
    {
        // A flat slab of C25/30, 200 mm, bars of 16 mm: with no laid bars the punching check reads d = t − cover − bar (DesignRunTests
        // holds 154 mm with the project's 30 mm). In XC4 the slab's structural class is S3 (S4 less one for the slab geometry): cmin,dur
        // 25 mm, cnom 35 mm, d = 200 − 35 − 16 = 149 mm; a member that is not a slab would read S4, 30 mm, cnom 40 mm, d = 144 mm.
        var (f, slab, _) = DesignRunTests.FlatSlabWithColumn();
        Assert.Equal(0.154, DesignRunTests.Val(DesignRunTests.PunchingOf(f, slab).Check, "d"), 4);
        f.Run("analysis.setDesign", new JsonObject { ["coverFrom"] = "design", ["exposureClass"] = "XC4" });
        Assert.Equal(0.149, DesignRunTests.Val(DesignRunTests.PunchingOf(f, slab).Check, "d"), 4);
        // The fixture's edge beam is not a slab and reads S4 in the same run.
        Assert.Contains(CoverNotes(f), n => n.Contains("structural class S3"));
    }
}
