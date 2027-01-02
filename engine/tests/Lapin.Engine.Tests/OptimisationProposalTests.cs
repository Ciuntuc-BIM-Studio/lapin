using System.Text;
using System.Text.Json.Nodes;
using Lapin.Analysis;
using Lapin.Analysis.Solver;
using Lapin.Architecture;
using Lapin.Cost;
using Lapin.Model;
using Lapin.Platform;
using Lapin.Structure;

namespace Lapin.Engine.Tests;

/// <summary>
/// The section optimisation loop, stage O2 (docs/plan-fem-optimization.md §4, §5, §7, §10): for each steel or timber bar out of the
/// economic band, the cheapest section and grade that pass every check inside the band, ordered by an estimate on the run's forces
/// and rechecked on the analysis run again with the change applied (a what-if, the model untouched); a row edited by hand rechecked;
/// Apply as one undo step onto the project's types. The numbers are worked by hand in each test.
/// </summary>
public class OptimisationProposalTests(Xunit.Abstractions.ITestOutputHelper output)
{
    static JsonObject Q(Fixture f, JsonObject? a = null) => f.Session.Query("analysis.optimisation", a ?? new JsonObject { ["proposals"] = true })!.AsObject();
    static JsonObject Row(Fixture f, string id, JsonObject? a = null) => Q(f, a)["members"]!.AsArray().Select(x => x!.AsObject()).Single(x => (string?)x["sourceId"] == id);
    static JsonObject Proposal(JsonObject row) => row["proposal"] as JsonObject ?? throw new Xunit.Sdk.XunitException($"No proposal: {row.ToJsonString()}");
    static string? Change(JsonObject proposal, string parameter) => (string?)proposal["changes"]!.AsArray().FirstOrDefault(c => (string?)c!["parameter"] == parameter)?["to"];
    static void Settings(Fixture f, JsonObject o) => f.Run("analysis.setDesign", new JsonObject { ["optimisation"] = o });
    static JsonArray Items(params (string Id, string Parameter, string To)[] xs) => new(xs.GroupBy(x => x.Id).Select(g => (JsonNode)new JsonObject
    {
        ["id"] = g.Key, ["changes"] = new JsonArray(g.Select(x => (JsonNode)new JsonObject { ["parameter"] = x.Parameter, ["to"] = x.To }).ToArray()),
    }).ToArray());

    static Fixture Plain() => LoadCaseTests.F();
    static Fixture Priced() => new(new ArchitectureModule(), new StructureModule(), new AnalysisModule(), new CostModule());

    /// <summary>A simply supported steel beam over 6 m between two concrete columns, held sideways (LLT 0), under a Q-A line load; more beams of the type at y = 4, 8…</summary>
    static (Fixture F, string[] Beams, string Type) Beams(Fixture f, string section, string grade, params double[] loads)
    {
        var colType = (string)f.Run("structure.createColumnType", new JsonObject
        {
            ["name"] = "C30x30", ["section"] = new JsonObject { ["kind"] = "rectangle", ["width"] = 0.3, ["depth"] = 0.3 }, ["material"] = AnalysisRunTests.Concrete,
        })!["id"]!;
        var beamType = (string)f.Run("structure.createBeamType", new JsonObject { ["name"] = section, ["section"] = section, ["material"] = grade })!["id"]!;
        f.Run("analysis.defaultCases", []);
        var beams = new List<string>();
        for (var i = 0; i < loads.Length; i++)
        {
            var y = 4.0 * i;
            foreach (var x in new[] { 0.0, 6.0 })
            {
                f.Run("structure.addColumn", new JsonObject { ["storeyId"] = f.Storey, ["x"] = x, ["y"] = y, ["typeId"] = colType });
                f.Run("structure.addPadFooting", new JsonObject { ["storeyId"] = f.Storey, ["x"] = x, ["y"] = y });
            }
            var beam = (string)f.Run("structure.addBeam", new JsonObject { ["storeyId"] = f.Storey, ["x1"] = 0, ["y1"] = y, ["x2"] = 6, ["y2"] = y, ["typeId"] = beamType })!["id"]!;
            f.Run("analysis.setReleases", new JsonObject { ["ids"] = new JsonArray(beam), ["i"] = "pinned", ["j"] = "pinned" });
            f.Run("analysis.setDesign", new JsonObject { ["ids"] = new JsonArray(beam), ["llt"] = 0 });
            f.Run("analysis.addLineLoad", new JsonObject
            {
                ["storeyId"] = f.Storey, ["a"] = new JsonArray(0, y), ["b"] = new JsonArray(6, y), ["z"] = 2.75, ["value"] = loads[i], ["caseId"] = LoadCaseTests.IdOf(f, "Q-A"),
            });
            beams.Add(beam);
        }
        return (f, [.. beams], beamType);
    }

    [Fact]
    public void An_oversized_IPE_beam_is_given_the_smallest_IPE_whose_Wpl_fy_over_gamma_M0_carries_MEd_inside_the_band()
    {
        // IPE 300 of S355 over 6 m, q = 9.5 kN/m (Q-A): η 0.299, oversized (O1). 1.35 G + 1.5 Q: MEd = (1.35 g + 14.25) · 6² / 8, g the beam's own weight.
        // With the section alone allowed to change (S355 kept), EN 10365's IPE, γM0 = 1.0, Mpl,Rd = Wpl,y · 355 MPa:
        //   IPE 180: Wpl 166.4 cm³, 18.8 kg/m (g 0.184): MEd = (0.249 + 14.25) · 4.5 = 65.2 kN·m > Mpl,Rd 59.1: fails (1.10);
        //   IPE 200: Wpl 220.6 cm³, 22.4 kg/m (g 0.220): MEd = (0.297 + 14.25) · 4.5 = 65.5 kN·m; Mpl,Rd = 78.3 kN·m: η 0.836, inside 0.60–0.95.
        // So IPE 200, 22.4 kg/m × 6 m = 134 kg in place of IPE 300's 42.2 × 6 = 253 kg. Shear (VEd 43.6 kN against Vpl,Rd ≈ 287 kN) does not govern.
        var (f, beams, _) = Beams(Plain(), "IPE 300", "S355", 9.5);
        Settings(f, new JsonObject { ["parameters"] = new JsonArray("section") });
        var r = Row(f, beams[0]);
        output.WriteLine(r.ToJsonString());
        var p = Proposal(r);
        Assert.Equal("IPE 200", Change(p, "section"));
        Assert.Null(Change(p, "material"));
        Assert.Equal("IPE 300", (string?)p["changes"]![0]!["from"]);
        Assert.Equal(0.836, (double)p["utilisation"]!, 2);
        Assert.True((bool)p["rechecked"]!);
        Assert.Equal("economic", (string?)p["band"]);
        Assert.Equal("lighter", (string?)p["reason"]);
        Assert.Equal(134, (double)p["mass"]!, 0);
        Assert.Equal(253.4, (double)r["current"]!["mass"]!, 0.5); // A 53.81 cm² · 7850 · 6 m
        Assert.Equal("IPE 300", (string?)r["current"]!["section"]);
        // The concrete columns are described, but their proposals are O3's.
        var all = Q(f);
        Assert.All(all["members"]!.AsArray().Where(m => (string?)m!["material"] == "concrete"), m => Assert.Null(m!["proposal"]));
        Assert.True((bool)all["proposals"]!);
        Assert.Contains(all["choices"]!["profiles"]!.AsArray(), x => (string?)x!["name"] == "HEB 300");
        Assert.Equal(253 - 134, (double)all["proposalTotals"]!["before"]!["mass"]! - (double)all["proposalTotals"]!["after"]!["mass"]!, 0);
        // The fast path (no proposals asked) says what the bar is, and proposes nothing.
        var fast = Row(f, beams[0], []);
        Assert.Null(fast["proposal"]);
        Assert.Equal("IPE 300", (string?)fast["current"]!["section"]);
        // The grade allowed too (the default), mass decides: IPE 180 of S460 (Mpl,Rd = 166.4 · 460 = 76.5 kN·m, η = 65.2 / 76.5 = 0.853) weighs 18.8 kg/m,
        // less than IPE 200 of S355 (22.4) or IPE 220 of S275 (26.2; 285.4 · 275 = 78.5 kN·m, η 0.835).
        Settings(f, new JsonObject { ["parameters"] = null });
        var p2 = Proposal(Row(f, beams[0]));
        Assert.Equal("IPE 180", Change(p2, "section"));
        Assert.Equal("S460", Change(p2, "material"));
        Assert.Equal(0.853, (double)p2["utilisation"]!, 2);
        // The model is untouched by the what-ifs.
        Assert.Equal("IPE 300", f.Model.Get(Types.Of(f.Model, beams[0])!.Id)!.Name);
        Assert.Null(f.Model.OfClass(IfcClass.Material).FirstOrDefault(m => m.Name == "S460"));
    }

    /// <summary>A steel column on a pad footing with the point load <paramref name="q"/> (Q-A) on its top, its buckling lengths 4 m both ways.</summary>
    static (Fixture F, string Column) Column(string section, string grade, double q)
    {
        var f = Plain();
        var type = (string)f.Run("structure.createColumnType", new JsonObject { ["section"] = section, ["material"] = grade })!["id"]!;
        var col = (string)f.Run("structure.addColumn", new JsonObject { ["storeyId"] = f.Storey, ["x"] = 0, ["y"] = 0, ["typeId"] = type })!["id"]!;
        f.Run("structure.addPadFooting", new JsonObject { ["storeyId"] = f.Storey, ["x"] = 0, ["y"] = 0 });
        f.Run("analysis.defaultCases", []);
        var frame = Assert.Single(AnalysisRun.Of(f.Session.Reader).Problem.Model.Frames);
        var h = frame.J.At.Z - frame.I.At.Z;
        f.Run("analysis.addPointLoad", new JsonObject { ["storeyId"] = f.Storey, ["at"] = new JsonArray(0, 0), ["z"] = h, ["value"] = q, ["caseId"] = LoadCaseTests.IdOf(f, "Q-A") });
        f.Run("analysis.setDesign", new JsonObject { ["ids"] = new JsonArray(col), ["lcrY"] = 4, ["lcrZ"] = 4 });
        return (f, col);
    }

    [Fact]
    public void A_HEB_column_in_buckling_is_given_the_profile_whose_chi_A_fy_over_gamma_M1_carries_NEd()
    {
        // HEB 200 of S235 under 900 kN of Q-A, Lcr 4 m both ways: NEd = 1.5 · 900 + 1.35 · (its weight, 2.4 kN) = 1352 kN.
        // Nb,Rd (EN 1993-1-1 6.3.1, curve c about z, γM1 = 1.0): HEB 200 1168 kN (DesignCheckTests): η 1.16, undersized.
        // HEB 220 (A 91.0 cm², iz 5.59 cm): λ̄z = 4000 / (55.9 · 93.9) = 0.762; Φ = 0.5 [1 + 0.49 (0.562) + 0.581] = 0.928; χz = 0.686;
        // Nb,Rd = 0.686 · 9104 · 235 = 1467 kN: η = 1353 / 1467 = 0.92, inside the band; the section alone may change.
        var (f, col) = Column("HEB 200", "S235", 900);
        Settings(f, new JsonObject { ["parameters"] = new JsonArray("section") });
        var r = Row(f, col);
        output.WriteLine(r.ToJsonString());
        Assert.Equal("undersized", (string?)r["band"]);
        var p = Proposal(r);
        Assert.Equal("HEB 220", Change(p, "section"));
        Assert.Equal(0.92, (double)p["utilisation"]!, 2);
        Assert.Equal("steel.buckling", (string?)p["governing"]!["key"]);
        Assert.Equal("passes", (string?)p["reason"]);
        Assert.Equal("column", (string?)r["kind"]);
    }

    [Fact]
    public void Nothing_found_says_the_largest_profile_of_the_family_and_its_utilisation()
    {
        // 20 000 kN on a column 4 m long: even HEB 1000 of S460 (A ≈ 400 cm², Npl = 18 400 kN) cannot carry 30 000 kN.
        var (f, col) = Column("HEB 200", "S235", 20000);
        var r = Row(f, col);
        output.WriteLine(r.ToJsonString());
        Assert.Null(r["proposal"]);
        Assert.Equal("nothingPasses", (string?)r["noProposal"]!["reason"]);
        Assert.StartsWith("The largest HEB in the libraries fails: ", (string?)r["noProposal"]!["why"]);
    }

    /// <summary>Prices of steel by volume, the beams of each grade priced by a rule on their material (5 €/kg S235; <paramref name="s355PerKg"/> S355).</summary>
    static void Prices(Fixture f, double s355PerKg)
    {
        var csv = $"Code;Name;Unit;Material\nOT235;Steel S235;mc;{5 * 7850}\nOT355;Steel S355;mc;{s355PerKg * 7850}\n";
        f.Run("cost.importPrices", new JsonObject { ["data"] = Convert.ToBase64String(Encoding.UTF8.GetBytes(csv)), ["name"] = "Steel.csv", ["currency"] = "EUR" });
        string Mat(string n) => f.Model.OfClass(IfcClass.Material).First(m => m.Name == n).Id;
        f.Run("cost.setRule", new JsonObject { ["material"] = Mat("S235"), ["code"] = "OT235", ["basis"] = "volume" });
        f.Run("cost.setRule", new JsonObject { ["material"] = Mat("S355"), ["code"] = "OT355", ["basis"] = "volume" });
        f.Run("cost.createEstimate", new JsonObject { ["currency"] = "EUR" }); // in EUR, as the prices (else RON at the estimate's rate)
    }

    [Theory]
    // IPE 300 of S235 under q = 26 kN/m: MEd = (1.35 · 0.414 + 39) · 4.5 = 178.0 kN·m > Mpl,Rd = 628.4 · 235 = 147.7: η 1.205, undersized.
    // The grades allowed: S235 and S355. In S235 the lightest that passes inside the band is IPE 330 (Wpl 804.3 cm³: 189.0 kN·m, MEd 178.4 with its weight:
    // η 0.944), 49.1 kg/m; in S355 IPE 300 itself (223.1 kN·m: η 0.798), 42.2 kg/m, the grade alone changed (IPE 270 of S355: 171.8 kN·m, fails).
    // By mass S355 wins (42.2 < 49.1). By cost (per m³ of steel): S355 at 5.5 €/kg costs 42.2 · 6 · 5.5 = 1393 € against IPE 330 of S235 at 5 €/kg,
    // 49.1 · 6 · 5 = 1474 €: the grade change; at 6.5 €/kg 1646 € > 1474 €: the larger section of S235.
    [InlineData("mass", 5.5, "IPE 300", "S355")]
    [InlineData("cost", 5.5, "IPE 300", "S355")]
    [InlineData("cost", 6.5, "IPE 330", "S235")]
    [InlineData("mass", 6.5, "IPE 300", "S355")]
    public void A_grade_change_is_chosen_over_a_larger_section_when_it_is_cheaper_by_the_criterion(string criterion, double s355PerKg, string section, string grade)
    {
        var f = Priced();
        // The project's S355 (a type of it, so its material is there for its price).
        f.Run("structure.createBeamType", new JsonObject { ["name"] = "IPE 300 S355", ["section"] = "IPE 300", ["material"] = "S355" });
        var (_, beams, _) = Beams(f, "IPE 300", "S235", 26);
        Prices(f, s355PerKg);
        Settings(f, new JsonObject { ["criterion"] = criterion, ["grades"] = new JsonObject { ["steel"] = new JsonArray("S235", "S355") } });
        var r = Row(f, beams[0]);
        output.WriteLine(r.ToJsonString());
        Assert.Equal(1.205, (double)r["utilisation"]!, 0.005);
        var p = Proposal(r);
        Assert.Equal(section, Change(p, "section") ?? "IPE 300");
        Assert.Equal(grade, Change(p, "material") ?? "S235");
        // The cost is always said where the estimate prices it, the mass beside it.
        var now = (double)r["current"]!["cost"]!;
        Assert.Equal(42.2 * 6 * 5, now, now * 0.06);
        var after = (double)p["cost"]!;
        var kg = section == "IPE 300" ? 42.2 : 49.1;
        Assert.Equal(kg * 6 * (grade == "S355" ? s355PerKg : 5), after, after * 0.06);
        Assert.Equal("EUR", (string?)Q(f)["currency"]);
    }

    [Fact]
    public void An_oversized_glulam_beam_is_given_the_lightest_market_size_that_carries_its_moment()
    {
        // GL24h 200 × 600 over 6 m under q = 5 kN/m (Q-A, medium term), held sideways, the deflection limits L/100 (so bending governs).
        // kmod 0.8, γM 1.25: fm,d = 0.8 · 24 / 1.25 = 15.36 MPa · kh, kh = (600 / h)^0.1. The widths kept at 200, the depths GL's 40 mm lamellae.
        // g = 0.2 h · 420 kg/m³ · g; MEd = (1.35 g + 7.5) · 4.5; σ = MEd / (0.2 h² / 6):
        //   h = 240: g 0.198, MEd 34.95 kN·m, σ 18.20 MPa, kh 1.096, fm,d 16.84: η 1.08, fails;
        //   h = 280: g 0.231, MEd 35.15 kN·m, σ 13.45 MPa, kh 1.079, fm,d 16.58: η 0.81, inside the band.
        // The estimate, on the 600's forces (g 0.494, MEd 36.75), says 0.85; the recheck with the 280's own weight 0.81.
        var f = Plain();
        var colType = (string)f.Run("structure.createColumnType", new JsonObject { ["section"] = new JsonObject { ["kind"] = "rectangle", ["width"] = 0.3, ["depth"] = 0.3 }, ["material"] = AnalysisRunTests.Concrete })!["id"]!;
        var type = (string)f.Run("structure.createBeamType", new JsonObject { ["name"] = "GL 200x600", ["section"] = new JsonObject { ["kind"] = "rectangle", ["width"] = 0.2, ["depth"] = 0.6 }, ["material"] = "Glulam GL24h" })!["id"]!;
        foreach (var x in new[] { 0.0, 6.0 })
        {
            f.Run("structure.addColumn", new JsonObject { ["storeyId"] = f.Storey, ["x"] = x, ["y"] = 0, ["typeId"] = colType });
            f.Run("structure.addPadFooting", new JsonObject { ["storeyId"] = f.Storey, ["x"] = x, ["y"] = 0 });
        }
        var beam = (string)f.Run("structure.addBeam", new JsonObject { ["storeyId"] = f.Storey, ["x1"] = 0, ["y1"] = 0, ["x2"] = 6, ["y2"] = 0, ["typeId"] = type })!["id"]!;
        f.Run("analysis.defaultCases", []);
        f.Run("analysis.setReleases", new JsonObject { ["ids"] = new JsonArray(beam), ["i"] = "pinned", ["j"] = "pinned" });
        f.Run("analysis.setDesign", new JsonObject { ["ids"] = new JsonArray(beam), ["llt"] = 0, ["timberInst"] = 100, ["timberFin"] = 100 });
        f.Run("analysis.addLineLoad", new JsonObject { ["storeyId"] = f.Storey, ["a"] = new JsonArray(0, 0), ["b"] = new JsonArray(6, 0), ["z"] = 2.75, ["value"] = 5, ["caseId"] = LoadCaseTests.IdOf(f, "Q-A") });
        Settings(f, new JsonObject { ["parameters"] = new JsonArray("section"), ["sizes"] = new JsonObject { ["glulam"] = new JsonObject { ["widths"] = new JsonArray(0.2) } } });
        var r = Row(f, beam);
        output.WriteLine(r.ToJsonString());
        Assert.Equal("timber", (string?)r["material"]);
        Assert.Equal("oversized", (string?)r["band"]);
        Assert.Equal("200×600", (string?)r["current"]!["section"]);
        var p = Proposal(r);
        Assert.Equal("200×280", Change(p, "section"));
        Assert.Equal(0.85, (double)p["estimate"]!, 2);
        Assert.Equal(0.81, (double)p["utilisation"]!, 2);
        Assert.Equal("timber.section", (string?)p["governing"]!["key"]);
        // Applied: a new type named after its class and size.
        f.Run("analysis.applyOptimisation", new JsonObject { ["items"] = Items((beam, "section", "200×280")) });
        var t = Types.Of(f.Model, beam)!;
        Assert.Equal("GL24h 200×280", t.Name);
        Assert.Equal(0.28, (double)t.Attrs["section"]!["depth"]!, 9);
        Assert.Equal((double)p["utilisation"]!, (double)Row(f, beam, [])["utilisation"]!, 4);
    }

    [Fact]
    public void In_an_indeterminate_portal_the_recheck_differs_from_the_estimate_and_is_what_Apply_gives()
    {
        // Two HEB 200 columns fixed on their footings, an IPE 450 beam framed rigidly into their heads, 20 kN/m of Q-A on the beam: oversized.
        // A lighter beam is less stiff against the columns, so less of its moment goes to its ends and more to its middle: the estimate
        // (this run's moments, the candidate's resistance) is not the recheck (the analysis run again with the smaller beam), and the
        // recheck is exactly what the checks say once it is applied.
        var (f, left, right, beam, _) = BucklingLengthAnalysisTests.Portal(beamSection: "IPE 450", load: 10);
        f.Run("analysis.setDesign", new JsonObject { ["ids"] = new JsonArray(beam), ["llt"] = 0 });
        f.Run("analysis.addLineLoad", new JsonObject { ["storeyId"] = f.Storey, ["a"] = new JsonArray(0, 0), ["b"] = new JsonArray(6, 0), ["z"] = 4.0, ["value"] = 20, ["caseId"] = LoadCaseTests.IdOf(f, "Q-A") });
        Settings(f, new JsonObject { ["parameters"] = new JsonArray("section") });
        var r = Row(f, beam);
        output.WriteLine(r.ToJsonString());
        Assert.Equal("oversized", (string?)r["band"]);
        var p = Proposal(r);
        var estimate = (double)p["estimate"]!;
        var rechecked = (double)p["utilisation"]!;
        Assert.True(Math.Abs(rechecked - estimate) > 0.005, $"the recheck {rechecked} and the estimate {estimate} differ");
        Assert.StartsWith("IPE ", Change(p, "section"));
        // The proposals are rechecked together (the columns' too, HEB 200s resized as well), as Apply all would make them.
        var items = new JsonArray(Q(f)["members"]!.AsArray().Where(x => x!["proposal"] is JsonObject).Select(x => (JsonNode)new JsonObject
        {
            ["id"] = (string?)x!["sourceId"],
            ["changes"] = new JsonArray(x["proposal"]!["changes"]!.AsArray().Select(c => (JsonNode)new JsonObject { ["parameter"] = (string?)c!["parameter"], ["to"] = (string?)c["to"] }).ToArray()),
        }).ToArray());
        f.Run("analysis.applyOptimisation", new JsonObject { ["items"] = items });
        Assert.Equal(rechecked, (double)Row(f, beam, [])["utilisation"]!, 4);
        Assert.NotNull(left);
        Assert.NotNull(right);
    }

    [Fact]
    public void A_row_edited_by_hand_is_rechecked_with_its_utilisation_mass_and_band()
    {
        // The IPE 300 of S355 of the first test, put by hand on IPE 220 (Wpl 285.4 cm³: Mpl,Rd = 101.3 kN·m; 26.2 kg/m, g 0.257):
        // MEd = (0.347 + 14.25) · 4.5 = 65.7 kN·m: η 0.648, economic; 26.2 · 6 = 157 kg. And on IPE 160 of S235 (Wpl 123.9: 29.1 kN·m): η 2.2, undersized.
        var (f, beams, _) = Beams(Plain(), "IPE 300", "S355", 9.5);
        var c = f.Session.Query("analysis.optimisationCheck", new JsonObject { ["items"] = Items((beams[0], "section", "IPE 220")) })!.AsObject();
        output.WriteLine(c.ToJsonString());
        var item = c["items"]!.AsArray().Single()!;
        Assert.Equal(0.648, (double)item["utilisation"]!, 2);
        Assert.Equal("economic", (string?)item["band"]);
        Assert.Equal(157, (double)item["mass"]!, 0);
        var c2 = f.Session.Query("analysis.optimisationCheck", new JsonObject { ["items"] = Items((beams[0], "section", "IPE 160"), (beams[0], "material", "S235")) })!.AsObject();
        Assert.Equal("undersized", (string?)c2["items"]![0]!["band"]);
        Assert.Equal(65.0 / (123.9e-6 * 235e3), (double)c2["items"]![0]!["utilisation"]!, 1);
        // A name no library has: said, nothing thrown.
        var bad = f.Session.Query("analysis.optimisationCheck", new JsonObject { ["items"] = Items((beams[0], "section", "IPE 999")) })!.AsObject();
        Assert.Contains("IPE 999", (string?)bad["problem"]);
        // The model is untouched.
        Assert.Equal("IPE 300", Types.Of(f.Model, beams[0])!.Name);
    }

    [Fact]
    public void Apply_is_one_undo_step_puts_same_section_elements_on_one_type_reuses_an_existing_one_keeps_ids_and_refuses_a_locked_element()
    {
        var f = Plain();
        var existing = (string)f.Run("structure.createBeamType", new JsonObject { ["name"] = "Joist IPE 240", ["section"] = "IPE 240", ["material"] = "S355" })!["id"]!;
        var (_, beams, type) = Beams(f, "IPE 300", "S355", 9.5, 9.5, 12, 9.5);
        var before = f.Model.OfClass(IfcClass.BeamType).Count();
        var lockedBeam = beams[3];
        f.Run("analysis.setDesign", new JsonObject { ["ids"] = new JsonArray(lockedBeam), ["optimisationLock"] = true });
        // A locked element in the items: refused, nothing changed.
        Assert.Throws<CommandException>(() => f.Run("analysis.applyOptimisation", new JsonObject { ["items"] = Items((beams[0], "section", "IPE 200"), (lockedBeam, "section", "IPE 200")) }));
        Assert.Equal(type, Types.Of(f.Model, beams[0])!.Id);
        // Its row has no proposal; the others have.
        var rows = Q(f)["members"]!.AsArray();
        Assert.Equal("locked", (string?)rows.Single(x => (string?)x!["sourceId"] == lockedBeam)!["noProposal"]!["reason"]);
        // Two beams onto IPE 200, one onto IPE 240 (the project has Joist IPE 240 of S355: reused), in one command.
        f.Run("analysis.applyOptimisation", new JsonObject { ["items"] = Items((beams[0], "section", "IPE 200"), (beams[1], "section", "IPE 200"), (beams[2], "section", "IPE 240")) });
        var t0 = Types.Of(f.Model, beams[0])!;
        Assert.Equal("IPE 200", t0.Name);
        Assert.Equal(t0.Id, Types.Of(f.Model, beams[1])!.Id);
        Assert.Equal(existing, Types.Of(f.Model, beams[2])!.Id);
        Assert.Equal(type, Types.Of(f.Model, lockedBeam)!.Id);
        // The new type keeps the old one's material; the elements keep their GlobalIds; the old type stays.
        Assert.Equal(f.Model.Get(type)!.Str("material"), t0.Str("material"));
        Assert.All(beams, b => Assert.NotNull(f.Model.Get(b)));
        Assert.NotNull(f.Model.Get(type));
        Assert.Equal(before + 1, f.Model.OfClass(IfcClass.BeamType).Count());
        // One undo step takes it all back.
        f.Session.Undo();
        Assert.All(beams, b => Assert.Equal(type, Types.Of(f.Model, b)!.Id));
        Assert.Equal(before, f.Model.OfClass(IfcClass.BeamType).Count());
        // A grade change alone, onto a new type: named after its section and, another type having the name, its grade.
        f.Run("analysis.applyOptimisation", new JsonObject { ["items"] = Items((beams[0], "material", "S235")) });
        var t1 = Types.Of(f.Model, beams[0])!;
        Assert.Equal("IPE 300 S235", t1.Name);
        Assert.Equal("S235", f.Model.Get(t1.Str("material")!)!.Name);
        // Refused: an unknown profile, an unknown parameter, nothing to change.
        Assert.Throws<CommandException>(() => f.Run("analysis.applyOptimisation", new JsonObject { ["items"] = Items((beams[1], "section", "IPE 999")) }));
        Assert.Throws<CommandException>(() => f.Run("analysis.applyOptimisation", new JsonObject { ["items"] = Items((beams[1], "stirrups", "8/150")) }));
        Assert.Throws<CommandException>(() => f.Run("analysis.applyOptimisation", new JsonObject { ["items"] = new JsonArray() }));
    }

    [Fact]
    public void By_type_the_most_loaded_element_governs_and_every_element_of_the_type_gets_the_same_proposal()
    {
        // Two IPE 300 of S355 beams of one type, under 9.5 and 16 kN/m, both oversized (the second: MEd = (1.35 · 0.414 + 24) · 4.5 = 110.5 kN·m
        // against 223.1: η 0.495). By element: IPE 200 for the first (η 0.836, above); the second needs Wpl ≥ 110.5 / (0.95 · 355) = 328 cm³:
        // IPE 220 (285.4 cm³, 101.3 kN·m) fails, IPE 240 (366.6 cm³: 130.1 kN·m; MEd with its 30.7 kg/m (1.35 · 0.301 + 24) · 4.5 = 109.8: η 0.844).
        // By type: the second governs, both IPE 240.
        var (f, beams, _) = Beams(Plain(), "IPE 300", "S355", 9.5, 16);
        Settings(f, new JsonObject { ["parameters"] = new JsonArray("section") });
        Assert.Equal("IPE 200", Change(Proposal(Row(f, beams[0])), "section"));
        Assert.Equal("IPE 240", Change(Proposal(Row(f, beams[1])), "section"));
        var byType = new JsonObject { ["proposals"] = true, ["scope"] = "type" };
        Assert.Equal("IPE 240", Change(Proposal(Row(f, beams[0], byType)), "section"));
        Assert.Equal("IPE 240", Change(Proposal(Row(f, beams[1], byType)), "section"));
        Assert.Equal("type", (string?)Proposal(Row(f, beams[0], byType))["scope"]);
        Settings(f, new JsonObject { ["scope"] = "type" });
        Assert.Equal("type", (string?)Q(f)["scope"]);
    }

    [Fact]
    public void Other_families_are_the_projects_choice_per_kind()
    {
        // The HEB column above, with HEA allowed for columns: HEA 240 (60.3 kg/m) is lighter than HEB 220 (71.5) and carries it
        // (A 76.8 cm², iz 6.00 cm: λ̄z = 4000 / (60.0 · 93.9) = 0.710, χz 0.720, Nb,Rd = 0.720 · 7680 · 235 = 1299 kN: η 1.04 — not inside), so
        // the lightest HEA inside the band is HEA 260 (68.2 kg/m, A 86.8 cm², iz 6.50 cm: λ̄z 0.655, χz 0.754, Nb,Rd 1538 kN: η 0.88), lighter than HEB 220.
        var (f, col) = Column("HEB 200", "S235", 900);
        Settings(f, new JsonObject { ["parameters"] = new JsonArray("section"), ["families"] = new JsonObject { ["column"] = new JsonArray("HEA") } });
        var p = Proposal(Row(f, col));
        output.WriteLine(p.ToJsonString());
        Assert.Equal("HEA 260", Change(p, "section"));
        Assert.Equal("HEA", (string?)p["family"]);
        Assert.Throws<CommandException>(() => Settings(f, new JsonObject { ["families"] = new JsonObject { ["girder"] = new JsonArray("HEA") } }));
        Assert.Throws<CommandException>(() => Settings(f, new JsonObject { ["parameters"] = new JsonArray("colour") }));
        Assert.Throws<CommandException>(() => Settings(f, new JsonObject { ["scope"] = "storey" }));
        Assert.Throws<CommandException>(() => Settings(f, new JsonObject { ["sizes"] = new JsonObject { ["glulam"] = new JsonObject { ["widths"] = new JsonArray(-1) } } }));
    }

    [Fact]
    public void The_guides_house_and_a_steel_floor_are_proposed_for_quickly()
    {
        // The guide's house (DesignRunTests.The_guides_house_is_checked_quickly): its roof's timber framing is the roof's, not a type O2
        // resizes (said as notResizable), its walls and slab O3's; then twelve steel beams of one type, each proposed and rechecked.
        var f = LoadCaseTests.F();
        (double, double)[] o = [(0, 0), (12, 0), (12, 8), (0, 8)];
        var walls = Enumerable.Range(0, 4).Select(i => f.Wall(o[i].Item1, o[i].Item2, o[(i + 1) % 4].Item1, o[(i + 1) % 4].Item2)).ToList();
        walls.Add(f.Wall(7, 0, 7, 8));
        var pts = new JsonArray(o.Select(p => (JsonNode)new JsonArray(p.Item1, p.Item2)).ToArray());
        f.Run("architecture.addSlab", new JsonObject { ["storeyId"] = f.Storey, ["points"] = pts.DeepClone() });
        var roof = (string)f.Run("architecture.addRoof", new JsonObject { ["storeyId"] = f.Storey, ["points"] = pts.DeepClone() })!["id"]!;
        f.Run("architecture.roofStyle", new JsonObject { ["id"] = roof, ["style"] = "ro_saxon" });
        foreach (var w in walls) f.Run("element.setParam", new JsonObject { ["id"] = w, ["pset"] = "Pset_WallCommon", ["name"] = "LoadBearing", ["value"] = true });
        f.Run("analysis.defaultCases", []);
        var fast = Q(f, []);
        var sw = System.Diagnostics.Stopwatch.StartNew();
        var house = Q(f);
        var ms = sw.Elapsed.TotalMilliseconds;
        output.WriteLine($"guide house: {house["members"]!.AsArray().Count} rows, proposals {(double)house["proposalMs"]!:0} ms ({ms:0} ms with the report), {(int)house["whatIfs"]!} what-ifs");
        Assert.Equal(fast["members"]!.AsArray().Count, house["members"]!.AsArray().Count);
        Assert.All(house["members"]!.AsArray(), m => Assert.Null(m!["proposal"]));
        var (g, beams, _) = Beams(Plain(), "IPE 300", "S355", [.. Enumerable.Range(0, 12).Select(i => 6.0 + i)]);
        Q(g, []);
        sw.Restart();
        var floor = Q(g);
        ms = sw.Elapsed.TotalMilliseconds;
        output.WriteLine($"12 steel beams: proposals {(double)floor["proposalMs"]!:0} ms ({ms:0} ms with the report), {(int)floor["whatIfs"]!} what-ifs");
        Assert.All(beams, b => Assert.NotNull(Row(g, b)["proposal"]));
        Assert.True(ms < 20000);
    }
}
