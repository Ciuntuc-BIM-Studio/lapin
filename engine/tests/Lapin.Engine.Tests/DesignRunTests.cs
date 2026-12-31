using System.Text.Json.Nodes;
using Lapin.Analysis;
using Lapin.Analysis.Design;
using Lapin.Analysis.Solver;
using Lapin.Geometry;
using Lapin.Model;
using Lapin.Platform;
using Lapin.Platform.Analysis;

namespace Lapin.Engine.Tests;

/// <summary>
/// S4 on models (docs/plan-fem.md §12): analysis.checks, analysis.check, analysis.walls, analysis.reinforcement, the
/// reinforcement's contours and analysis.setDesign on the concrete frame of the S1 tests, an IPE 300 cantilever, a timber
/// beam, and brick walls, whose forces at the foot come from the elements' nodal forces in exact balance.
/// </summary>
public class DesignRunTests(Xunit.Abstractions.ITestOutputHelper output)
{
    static JsonObject Q(Fixture f, string q, JsonObject? a = null) => f.Session.Query($"analysis.{q}", a ?? [])!.AsObject();

    // A simply supported concrete beam (two pinned ends on columns, a uniform Q-A line load) with strong-axis bending only,
    // so the bending-only SLS checks complete rather than reporting the slab-coupled floor's weak-axis moment and tension.
    internal static (Fixture F, string Beam, string Column) SimplySupportedBeam(double load = 30, double beamDepth = 0.5, double columnWidth = 0.3, bool rebar = false, double span = 6)
    {
        var f = LoadCaseTests.F(rebar);
        var colType = (string)f.Run("structure.createColumnType", new JsonObject
        {
            ["name"] = "C30x30", ["section"] = new JsonObject { ["kind"] = "rectangle", ["width"] = columnWidth, ["depth"] = 0.3 }, ["material"] = AnalysisRunTests.Concrete,
        })!["id"]!;
        var beamType = (string)f.Run("structure.createBeamType", new JsonObject
        {
            ["name"] = "B30x50", ["section"] = new JsonObject { ["kind"] = "rectangle", ["width"] = 0.3, ["depth"] = beamDepth }, ["material"] = AnalysisRunTests.Concrete,
        })!["id"]!;
        var col = "";
        foreach (var x in new[] { 0.0, span })
        {
            col = (string)f.Run("structure.addColumn", new JsonObject { ["storeyId"] = f.Storey, ["x"] = x, ["y"] = 0, ["typeId"] = colType })!["id"]!;
            f.Run("structure.addPadFooting", new JsonObject { ["storeyId"] = f.Storey, ["x"] = x, ["y"] = 0 });
        }
        var beam = (string)f.Run("structure.addBeam", new JsonObject { ["storeyId"] = f.Storey, ["x1"] = 0, ["y1"] = 0, ["x2"] = span, ["y2"] = 0, ["typeId"] = beamType })!["id"]!;
        f.Run("analysis.defaultCases", []);
        f.Run("analysis.setReleases", new JsonObject { ["ids"] = new JsonArray(beam), ["i"] = "pinned", ["j"] = "pinned" });
        f.Run("analysis.addLineLoad", new JsonObject
        {
            ["storeyId"] = f.Storey, ["a"] = new JsonArray(0, 0), ["b"] = new JsonArray(span, 0), ["z"] = 2.75, ["value"] = load, ["caseId"] = LoadCaseTests.IdOf(f, "Q-A"),
        });
        return (f, beam, col);
    }

    [Fact]
    public void The_span_depth_row_reads_the_partitions_a_beam_carries_and_the_bars_the_model_lays_in_it()
    {
        // Issue #120, EN 1992-1-1 7.4.2(2): a 9 m simply supported beam (L/d over 7 m's F2 only where it carries partitions) whose
        // row shows F1, F2, F3 and σs. F2 follows the element's own choice, partitions yes or no (no by default). F3 = 310/σs, with
        // σs = fyd Mqp/MEd As,req/As,prov, so the bars the rebar module lays on the bottom face (4 Ø20 here, 1256.6 mm²) divide σs by
        // As,req/As,prov, and F3 moves by As,prov/As,req where it had read the steel the bending needs (As,prov = As,req).
        var (f, beam, _) = SimplySupportedBeam(load: 30, span: 9, rebar: true);
        JsonObject Row() => Q(f, "check", new JsonObject { ["id"] = beam })["members"]!.AsArray()[0]!["checks"]!.AsArray()
            .Single(c => (string?)c!["key"] == "concrete.deflection")!.AsObject();
        double Num(JsonObject c, string name) => (double)c["values"]!.AsArray().Single(v => (string?)v!["name"] == name)!["value"]!;
        double Need() => Num(Q(f, "check", new JsonObject { ["id"] = beam })["members"]!.AsArray()[0]!["checks"]!.AsArray()
            .Single(c => (string?)c!["key"] == "concrete.bending")!.AsObject(), "As bottom") * 1e-4;

        var plain = Row();
        Assert.Equal(1.0, Num(plain, "F2"), 9);
        Assert.Equal(1.0, Num(plain, "F1"), 9);
        Assert.Equal(310 / Num(plain, "σs"), Num(plain, "F3"), 3);

        f.Run("analysis.setDesign", new JsonObject { ["ids"] = new JsonArray(beam), ["partitions"] = "yes" });
        var partitions = Row();
        Assert.Equal(7.0 / 9.0, Num(partitions, "F2"), 4);
        Assert.Equal(Num(plain, "limit") * 7.0 / 9.0, Num(partitions, "limit"), 2);
        Assert.Throws<CommandException>(() => f.Run("analysis.setDesign", new JsonObject { ["ids"] = new JsonArray(beam), ["partitions"] = "maybe" }));
        f.Run("analysis.setDesign", new JsonObject { ["ids"] = new JsonArray(beam), ["partitions"] = null });
        Assert.Equal(1.0, Num(Row(), "F2"), 9);

        LayFourBottomBars(f, beam, 9);
        var withBars = Row();
        var provided = 4 * Math.PI * 0.020 * 0.020 / 4;
        Assert.Equal(provided / Need(), Num(withBars, "F3") / Num(plain, "F3"), 2);
    }

    /// <summary>4 bars of 7 m (Ø20 unless a diameter is given) on a beam's bottom face, drawn in a section through its axis; returns the bar's id.</summary>
    static string LayFourBottomBars(Fixture f, string beam, double span, double diameter = 0.020)
    {
        var top = Lapin.Structure.Beams.Top(f.Model, f.Model.Get(beam)!);
        var view = (string)f.Run("view.create", new JsonObject { ["kind"] = "section", ["start"] = new JsonArray(0, 0.03), ["end"] = new JsonArray(span, 0.03), ["scale"] = 50 })!["id"]!;
        return (string)f.Run("rebar.add", new JsonObject
        {
            ["viewId"] = view, ["shape"] = "straight", ["at"] = new JsonArray(1, top - 0.45), ["params"] = new JsonObject { ["length"] = 7 },
            ["diameter"] = diameter, ["layer"] = "Bottom", ["across"] = new JsonObject { ["count"] = 4, ["mode"] = "cover" },
        })!["id"]!;
    }

    [Fact]
    public void The_span_depth_row_counts_a_bar_split_in_two_once_so_a_split_does_not_change_the_steel_it_reads()
    {
        // EN 1992-1-1 7.4.2(2), eq. 7.17: As,prov is the steel across the section the moment governs. rebar.split cuts a bar into a first piece and
        // a second one that carries the same host, layer, diameter and copies across, laid end to end along the lap: 4 bars split in two are still
        // 4 bars at any section, never 8. Splitting changes nothing about the steel, so the row reads the same as before it: a Ø20 face's F3 above
        // the no-bars row's, and a Ø8 face, which has less steel than the bending asks for, below it (a split must not make a short face look as
        // if it had what it needs).
        foreach (var (diameter, credited) in new[] { (0.020, true), (0.008, false) })
        {
            var (f, beam, _) = SimplySupportedBeam(load: 12, span: 9, rebar: true);
            JsonObject Row() => Q(f, "check", new JsonObject { ["id"] = beam })["members"]!.AsArray()[0]!["checks"]!.AsArray()
                .Single(c => (string?)c!["key"] == "concrete.deflection")!.AsObject();
            double Num(JsonObject c, string name) => (double)c["values"]!.AsArray().Single(v => (string?)v!["name"] == name)!["value"]!;
            var plain = Row();
            var bar = LayFourBottomBars(f, beam, 9, diameter);
            var whole = Row();
            Assert.Equal(credited, Num(whole, "F3") > Num(plain, "F3"));
            f.Run("rebar.split", new JsonObject { ["id"] = bar, ["station"] = 3.5, ["lap"] = 0.8 });
            var split = Row();
            Assert.Equal(Num(whole, "F3"), Num(split, "F3"), 9);
            Assert.Equal(Num(whole, "σs"), Num(split, "σs"), 9);
            Assert.DoesNotContain("spliced", (string?)split["note"]);
        }
    }

    [Fact]
    public void The_span_depth_row_counts_a_bar_once_where_a_copy_of_it_is_drawn_in_another_view()
    {
        // EN 1992-1-1 7.4.2(2), eq. 7.17: As,prov is the steel the beam has. rebar.duplicateAs puts a bar in another view to show it there; the copy keeps the
        // original's host, layer, diameter and copies across but stands for the bar already in place, so 4 Ø20 and a copy of them are still 4 Ø20, never 8.
        var (f, beam, _) = SimplySupportedBeam(load: 12, span: 9, rebar: true);
        JsonObject Row() => Q(f, "check", new JsonObject { ["id"] = beam })["members"]!.AsArray()[0]!["checks"]!.AsArray()
            .Single(c => (string?)c!["key"] == "concrete.deflection")!.AsObject();
        double Num(JsonObject c, string name) => (double)c["values"]!.AsArray().Single(v => (string?)v!["name"] == name)!["value"]!;
        var bar = LayFourBottomBars(f, beam, 9);
        var once = Row();
        f.Run("rebar.duplicateAs", new JsonObject { ["id"] = bar, ["view"] = "front", ["at"] = new JsonArray(1, 0.5) });
        var withCopy = Row();
        Assert.Equal(Num(once, "σs"), Num(withCopy, "σs"), 9);
        Assert.Equal(Num(once, "F3"), Num(withCopy, "F3"), 9);
    }

    [Fact]
    public void The_span_depth_row_reads_the_span_a_support_that_holds_nothing_across_it_leaves_whole()
    {
        // EN 1992-1-1 7.4.2(1) and (2): L is the effective span. A support placed at midspan of a 9 m beam that holds x and y only holds nothing
        // vertically, so the two 4.5 m pieces the analysis cuts are one span of 9 m: L/d = 9/d and F2 = 7/9 (the beam carries partitions), not
        // the piece's 4.5/d and F2 = 1 that every piece read before.
        var (f, beam, _) = SimplySupportedBeam(load: 30, span: 9);
        var z = (double)NodeSupportTests.NodeOf(f, 0, 0, 2.75)["at"]![2]!;
        f.Run("analysis.placeSupport", new JsonObject { ["at"] = new JsonArray(4.5, 0, z), ["dofs"] = new JsonArray("held", "held", "free", "free", "free", "free") });
        f.Run("analysis.setDesign", new JsonObject { ["ids"] = new JsonArray(beam), ["partitions"] = "yes" });
        var members = Q(f, "check", new JsonObject { ["id"] = beam })["members"]!.AsArray().Select(x => x!.AsObject()).ToList();
        Assert.Equal(2, members.Count);
        foreach (var member in members)
        {
            var row = member["checks"]!.AsArray().Single(c => (string?)c!["key"] == "concrete.deflection")!.AsObject();
            double Num(string name) => (double)row["values"]!.AsArray().Single(v => (string?)v!["name"] == name)!["value"]!;
            Assert.Equal(7.0 / 9.0, Num("F2"), 4);
            Assert.Equal(9.0 / 0.454, Num("L/d"), 2);
        }
    }

    static double FootingValue(JsonObject check, string name) => (double)check["values"]!.AsArray().Single(v => (string?)v!["name"] == name)!["value"]!;
    static JsonObject FootingCheck(JsonObject footing, string key) => footing["checks"]!.AsArray().Select(c => c!.AsObject()).Single(c => (string?)c["key"] == key);

    /// <summary>The reactions of a combination (analysis.results) at the nodes on a line at the foot, by the point along x, as [Fx, Fy, Fz, Mx, My, Mz].</summary>
    static List<(double X, double[] R)> FootReactions(Fixture f, string combination, double y) =>
        f.Session.Query("analysis.results", new JsonObject { ["combination"] = combination })!["reactions"]!.AsArray().Select(r => r!.AsObject())
            .Where(r => Math.Abs((double)r["at"]![1]! - y) < 1e-6).Select(r => ((double)r["at"]![0]!, r["f"]!.AsArray().Select(v => (double)v!).ToArray()))
            .OrderBy(r => r.Item1).ToList();

    [Fact]
    public void Pad_footings_under_a_concrete_frame_are_checked_to_9_8_2_from_the_reactions_of_the_column_feet()
    {
        // Issue 120's footing stage: a 2.00 × 2.00 × 0.80 m pad under each corner column (300 × 300) of the frame, of C25/30. Its soil
        // pressure is the ULS reaction of the column foot plus the footing's own weight, over the effective area of the moment about the
        // base (EN 1997-1 Annex D, the JRC's §4.2.1.1); the critical section is x = b/2 − 0.35 a from the edge with a the column's 0.30 m.
        var t = AnalysisRunTests.Frame6x4(footings: false);
        var f = t.F;
        var type = (string)f.Run("structure.createPadType", new JsonObject
        {
            ["steps"] = new JsonArray(new JsonObject { ["length"] = 2.0, ["width"] = 2.0, ["height"] = 0.8 }), ["material"] = AnalysisRunTests.Concrete,
        })!["id"]!;
        (double X, double Y)[] corners = [(0, 0), (6, 0), (6, 4), (0, 4)];
        var pads = corners.Select(c => (string)f.Run("structure.addPadFooting", new JsonObject { ["storeyId"] = t.Ground, ["x"] = c.X, ["y"] = c.Y, ["typeId"] = type })!["id"]!).ToArray();
        f.Run("analysis.addAreaLoad", new JsonObject { ["storeyId"] = t.First, ["points"] = AnalysisRunTests.Rect(0, 0, 6, 4), ["value"] = 100 });
        var checks = Q(f, "checks");
        var listed = checks["footings"]!.AsArray().Select(x => x!.AsObject()).ToList();
        Assert.Equal(pads.Order(), listed.Select(x => (string)x["sourceId"]!).Order());
        Assert.All(listed, x => { Assert.Equal("pad", (string?)x["kind"]); Assert.True((bool)x["done"]!); Assert.Equal("concrete", (string?)x["material"]); });
        Assert.Contains(checks["notes"]!.AsArray(), n => ((string)n!).StartsWith("Footings: the bottom steel and its anchorage by EN 1992-1-1 9.8.2"));

        var one = Q(f, "check", new JsonObject { ["id"] = pads[0] })["footings"]!.AsArray().Single()!.AsObject();
        Assert.Equal([2.0, 2.0, 0.8], [(double)one["length"]!, (double)one["width"]!, (double)one["height"]!]);
        Assert.Equal(["footing.bars", "footing.tension", "footing.anchorage", "footing.anchorageFull"], one["checks"]!.AsArray().Select(c => (string)c!["key"]!));
        var tension = FootingCheck(one, "footing.tension");
        Assert.Equal(0.895, FootingValue(tension, "x"), 9);     // 1.00 − 0.35 · 0.30: the column's own size reached the check

        // The corner column's foot at (0, 0): its reaction in the combination the check names, and what the pad adds. The moment about
        // the base is the foot's own plus the horizontal forces' arm, the pad's 0.80 m (the foot sits on its top); the load acts at
        // eL = My/N along x and eB = Mx/N across, each taking 2e off the 2.00 m.
        var r = FootReactions(f, (string)tension["combination"]!, 0).Single(x => Math.Abs(x.X) < 1e-6).R;
        var n = r[2] + 1.35 * 25 * 2.0 * 2.0 * 0.8;
        var eL = Math.Abs(r[4] + 0.8 * r[0]) / n;
        var eB = Math.Abs(r[3] - 0.8 * r[1]) / n;
        var sigma = n / ((2 - 2 * eL) * (2 - 2 * eB));
        Assert.True(eL > 0.05 && eB > 0.02, $"eL {eL}, eB {eB}: the frame's base moments are part of the load");
        Assert.Equal(n, FootingValue(tension, "NEd"), 3);
        Assert.Equal(sigma, FootingValue(tension, "σEd"), 3);
        Assert.Equal(sigma - 1.35 * 25 * 0.8, FootingValue(tension, "σ'Ed"), 3);
        // The mirror footing under (6, 0) takes the mirror moments: the same pressure.
        Assert.Equal((double)listed.Single(x => (string)x["sourceId"]! == pads[0])["utilisation"]!, (double)listed.Single(x => (string)x["sourceId"]! == pads[1])["utilisation"]!, 6);
    }

    [Fact]
    public void A_footing_of_a_material_without_a_strength_or_on_springs_is_left_out_with_a_note_saying_why()
    {
        // The frame's own footings are of the project's default "Reinforced concrete", which has no class: nothing to check them with.
        var t = AnalysisRunTests.Frame6x4();
        var f = t.F;
        f.Run("analysis.addAreaLoad", new JsonObject { ["storeyId"] = t.First, ["points"] = AnalysisRunTests.Rect(0, 0, 6, 4), ["value"] = 5 });
        var plain = Q(f, "checks");
        Assert.Empty(plain["footings"]!.AsArray());
        Assert.Contains(plain["notes"]!.AsArray(), n => ((string)n!).StartsWith("Footings not checked: ") && ((string)n!).Contains("(no fck: Reinforced concrete)"));
        Assert.DoesNotContain(plain["notes"]!.AsArray(), n => ((string)n!).StartsWith("Footings: the bottom steel"));

        // Pads of C25/30 on springs (the geotechnical engineer's: the soil's pressure is theirs): left out too.
        var t2 = AnalysisRunTests.Frame6x4(footings: false);
        var f2 = t2.F;
        var type = (string)f2.Run("structure.createPadType", new JsonObject
        {
            ["steps"] = new JsonArray(new JsonObject { ["length"] = 2.0, ["width"] = 2.0, ["height"] = 0.8 }), ["material"] = AnalysisRunTests.Concrete,
        })!["id"]!;
        var pads = new[] { (0, 0), (6, 0), (6, 4), (0, 4) }.Select(c => (string)f2.Run("structure.addPadFooting", new JsonObject { ["storeyId"] = t2.Ground, ["x"] = c.Item1, ["y"] = c.Item2, ["typeId"] = type })!["id"]!).ToArray();
        f2.Run("analysis.addAreaLoad", new JsonObject { ["storeyId"] = t2.First, ["points"] = AnalysisRunTests.Rect(0, 0, 6, 4), ["value"] = 100 });
        Assert.Equal(4, Q(f2, "checks")["footings"]!.AsArray().Count);
        f2.Run("analysis.setSupport", new JsonObject { ["ids"] = new JsonArray(pads.Select(x => (JsonNode)x).ToArray()), ["springs"] = new JsonArray(null, null, 50000, null, null, null) });
        var onSprings = Q(f2, "checks");
        Assert.Empty(onSprings["footings"]!.AsArray());
        Assert.Contains(onSprings["notes"]!.AsArray(), n => ((string)n!).Contains("(on springs)"));
        // And under ACI 318-25 the chapter 13 footings are not in this stage: said once, no footing listed.
        f2.Run("analysis.setSupport", new JsonObject { ["ids"] = new JsonArray(pads.Select(x => (JsonNode)x).ToArray()), ["springs"] = null });
        f2.Run("analysis.setDesign", new JsonObject { ["concreteStandard"] = "ACI318-25" });
        var aci = Q(f2, "checks");
        Assert.Empty(aci["footings"]!.AsArray());
        Assert.Contains(aci["notes"]!.AsArray(), n => ((string)n!).StartsWith("Footings: ACI 318-25's"));
    }

    /// <summary>A concrete wall 6 m long, 3 m high and 200 mm thick (density 2500 kg/m³) on a strip footing of C25/30 1.00 m wide and 0.40 m deep with a 1.40 m stem; the strip's id.</summary>
    static (Fixture F, string Strip) WallOnAStrip(double rise = 0)
    {
        var f = LoadCaseTests.F();
        var wt = (string)f.Run("architecture.createWallType", new JsonObject
        {
            ["name"] = "C25 200", ["layers"] = new JsonArray(new JsonObject { ["material"] = AnalysisRunTests.Concrete, ["thickness"] = 0.2, ["core"] = true }),
        })!["id"]!;
        var st = (string)f.Run("structure.createStripType", new JsonObject
        {
            ["name"] = "Strip 1000", ["layers"] = new JsonArray(new JsonObject { ["material"] = AnalysisRunTests.Concrete, ["thickness"] = 0.2, ["core"] = true }),
            ["footingWidth"] = 1.0, ["footingHeight"] = 0.4, ["stemHeight"] = 1.4, ["material"] = AnalysisRunTests.Concrete,
        })!["id"]!;
        f.Run("material.setData", new JsonObject
        {
            ["id"] = f.Model.OfClass(IfcClass.Material).First(m => m.Name == AnalysisRunTests.Concrete).Id,
            ["params"] = new JsonArray(new JsonObject { ["pset"] = "Pset_MaterialCommon", ["name"] = "MassDensity", ["value"] = 2500 }),
        });
        f.Wall(0, 0, 6, 0, wt, height: 3);
        var at = new JsonObject { ["storeyId"] = f.Storey, ["x1"] = 0, ["y1"] = 0, ["x2"] = 6, ["y2"] = 0, ["typeId"] = st };
        if (rise != 0) at["arc"] = rise;
        var strip = (string)f.Run("structure.addStripFooting", at)!["id"]!;
        return (f, strip);
    }

    [Fact]
    public void A_strip_footing_under_a_concrete_wall_is_checked_across_its_width_at_its_most_loaded_station()
    {
        // A concrete wall 6 m long, 3 m high, 200 mm (density 2500 kg/m³), on a strip footing of C25/30 1.00 m wide and 0.40 m deep with
        // a 1.40 m stem. The wall's own weight is the only load, so the footing sits under N per metre and no moment across. The wall's
        // mesh gives the foot a reaction at every 0.5 m; each takes the strip's length half way to its neighbours (the ends' 0.25 m),
        // and the check reads the station that presses the soil hardest, plus the footing's and its stem's weight.
        var (f, strip) = WallOnAStrip();
        f.Run("analysis.defaultCases", []);
        var checks = Q(f, "checks");
        var listed = Assert.Single(checks["footings"]!.AsArray())!.AsObject();
        Assert.Equal("strip", (string?)listed["kind"]);
        var one = Q(f, "check", new JsonObject { ["id"] = strip })["footings"]!.AsArray().Single()!.AsObject();
        Assert.Equal([1.0, 1.0, 0.4], [(double)one["length"]!, (double)one["width"]!, (double)one["height"]!]);
        Assert.Equal(["footing.bars", "footing.tension", "footing.anchorage", "footing.anchorageFull"], one["checks"]!.AsArray().Select(c => (string)c!["key"]!));
        var tension = FootingCheck(one, "footing.tension");
        Assert.Contains("Across the strip.", (string?)tension["note"]);
        Assert.Equal(0.43, FootingValue(tension, "x"), 9);       // b/2 − 0.35 a = 0.50 − 0.35 · 0.20 (the stem's core)

        var feet = FootReactions(f, (string)tension["combination"]!, 0);
        Assert.Equal(13, feet.Count);
        double Share(int i) => i == 0 || i == feet.Count - 1 ? (feet[1].X - feet[0].X) / 2 : (feet[i + 1].X - feet[i - 1].X) / 2;
        // The weight on the soil adds the footing (1.00 × 0.40) and the stem (0.20 × 1.40), 0.68 m² of concrete per metre, at 1.35 · 25.
        var onSoil = Enumerable.Range(0, feet.Count).Max(i => feet[i].R[2] / Share(i)) + 1.35 * 25 * (1.0 * 0.4 + 0.2 * 1.4);
        Assert.Equal(onSoil, FootingValue(tension, "NEd"), 3);
        // Nothing but the wall's weight acts, so the foot has no moment across to speak of: the pressure is N over the full 1.00 m.
        Assert.Equal(onSoil, FootingValue(tension, "σEd"), 1);
        Assert.Equal(onSoil - 1.35 * 25 * 0.4, FootingValue(tension, "σ'Ed"), 1);
    }

    [Fact]
    public void Under_spains_es_profile_the_run_names_the_codigo_estructural_and_says_its_values_are_indicative()
    {
        // PR #232's follow-up: under the es profile the general note and the standards line name the Código Estructural, not the
        // Eurocodes' recommended values or SR EN 1992-1-1, with an indicative note of its own that marks XA3's 0.1 mm as Lapin's.
        var (f, strip) = WallOnAStrip();
        f.Run("analysis.defaultCases", []);
        var plain = Q(f, "checks");
        Assert.Contains(plain["notes"]!.AsArray(), n => ((string)n!).StartsWith("Indicative checks (docs/plan-fem.md §12): the Eurocodes' recommended values"));
        Assert.Equal("SR EN 1992-1-1", (string?)plain["standards"]!["concrete"]!["label"]);
        f.Run("analysis.setDesign", new JsonObject { ["concreteNdp"] = "es" });
        var es = Q(f, "checks");
        var notes = es["notes"]!.AsArray().Select(n => (string)n!).ToList();
        Assert.Contains("Indicative checks (docs/plan-fem.md §12): the concrete by the Código Estructural, Anejo 19 (Spain), the rest by the Eurocodes' recommended values and CR 6-2013; the signed design remains the engineer's.", notes);
        Assert.DoesNotContain(notes, n => n.Contains("kept by the Romanian annexes"));
        Assert.Contains(notes, n => n.StartsWith("Indicative: Código Estructural, Anejo 19 (Spain)") && n.Contains("XA3's wmax 0.1 mm Lapin's own") && n.EndsWith("yours to check against the edition in force."));
        Assert.Equal("Código Estructural, Anejo 19", (string?)es["standards"]!["concrete"]!["label"]);
        Assert.Equal(DesignStandards.Ec2, (string?)es["standards"]!["concrete"]!["key"]);
        Assert.Contains("Real Decreto 470/2021", (string?)es["standards"]!["concrete"]!["edition"]);
        Assert.Equal("SR EN 1993-1-1", (string?)es["standards"]!["steel"]!["label"]);
        var one = Q(f, "check", new JsonObject { ["id"] = strip })["footings"]!.AsArray().Single()!.AsObject();
        Assert.StartsWith("CodE A19 ", (string?)FootingCheck(one, "footing.bars")["clause"]);
    }

    [Fact]
    public void A_strip_under_a_wall_left_out_of_the_shells_is_not_verified_because_the_walls_weight_is_not_in_its_reactions()
    {
        // With the walls not analysed as shells (S1) the wall is a line support and its own weight, 6 m · 3 m · 0.2 m · 25 kN/m³ =
        // 90 kN, goes straight to what holds it, outside the solver's loads (plan-fem §10.10): the strip's reactions leave it out, and
        // the pressure on the soil would read a wall that weighs nothing. The footing stays in the table, not verified, with the reason.
        var (f, strip) = WallOnAStrip();
        AnalysisRunTests.NoShells(f);
        f.Run("analysis.defaultCases", []);
        var listed = Assert.Single(Q(f, "checks")["footings"]!.AsArray())!.AsObject();
        Assert.False((bool)listed["done"]!);
        Assert.False((bool)listed["ok"]!);
        var one = Q(f, "check", new JsonObject { ["id"] = strip })["footings"]!.AsArray().Single()!.AsObject();
        var wall = FootingCheck(one, "footing.wall");
        Assert.False((bool)wall["done"]!);
        Assert.Contains("wall's own weight", (string?)wall["note"]);
        Assert.Equal("SR EN 1992-1-1 9.8.2", (string?)wall["clause"]);
        // A profile that names its own norm is cited there too (third review of the footing pull request).
        // The profile is the project's own, in its rule pack: the static registry is shared by tests that run in parallel.
        var pack = (string)f.Run("rules.create", new JsonObject { ["from"] = RulePacks.Builtin, ["name"] = "Office", ["activate"] = true })!["id"]!;
        f.Run("rules.update", new JsonObject
        {
            ["id"] = pack, ["section"] = "concreteNdps",
            ["values"] = new JsonObject { ["profiles"] = new JsonArray(new JsonObject { ["name"] = "office", ["norm"] = "UNE EN 1992-1-1:2013" }) },
        });
        f.Run("analysis.setDesign", new JsonObject { ["concreteNdp"] = "office" });
        var named = FootingCheck(Q(f, "check", new JsonObject { ["id"] = strip })["footings"]!.AsArray().Single()!.AsObject(), "footing.wall");
        Assert.Equal("UNE EN 1992-1-1:2013 9.8.2", (string?)named["clause"]);
    }

    [Fact]
    public void A_short_strip_under_the_middle_of_a_wall_left_out_of_the_shells_is_not_verified_as_the_whole_strip_is()
    {
        // A 1.5 m brick wall is a line support (not a shell), and the mesh nodes of the
        // floor on it, along its top edge, are restrained like its corners. A strip 2 m long under the middle of the wall holds only
        // those nodes, none of the wall's own, and the wall's weight is outside what they give it all the same.
        var f = LoadCaseTests.F();
        var floor = (string)f.Run("storey.create", new JsonObject { ["name"] = "Mezzanine", ["elevation"] = 1.5, ["height"] = 3.0 })!["id"]!;
        var wt = (string)f.Run("architecture.createWallType", new JsonObject
        {
            ["name"] = "Brick 250", ["layers"] = new JsonArray(new JsonObject { ["material"] = "Brick", ["thickness"] = 0.25, ["core"] = true }),
        })!["id"]!;
        var slabType = (string)f.Run("architecture.createSlabType", new JsonObject
        {
            ["name"] = "Floor 200", ["layers"] = new JsonArray(new JsonObject { ["material"] = AnalysisRunTests.Concrete, ["thickness"] = 0.2, ["core"] = true }),
        })!["id"]!;
        (double, double)[] o = [(0, 0), (6, 0), (6, 4), (0, 4)];
        for (var i = 0; i < 4; i++)
        {
            var w = f.Wall(o[i].Item1, o[i].Item2, o[(i + 1) % 4].Item1, o[(i + 1) % 4].Item2, wt, height: 1.5);
            f.Run("element.setParam", new JsonObject { ["id"] = w, ["pset"] = "Pset_WallCommon", ["name"] = "LoadBearing", ["value"] = true });
        }
        f.Run("architecture.addSlab", new JsonObject { ["storeyId"] = floor, ["points"] = AnalysisRunTests.Rect(0, 0, 6, 4), ["typeId"] = slabType });
        f.Run("analysis.defaultCases", []);
        f.Run("analysis.addAreaLoad", new JsonObject { ["storeyId"] = floor, ["points"] = AnalysisRunTests.Rect(0, 0, 6, 4), ["value"] = 2 });
        f.Run("analysis.setOptions", new JsonObject { ["shells"] = "slabs", ["meshSize"] = 0.5 });
        var st = (string)f.Run("structure.createStripType", new JsonObject
        {
            ["name"] = "Strip 1000", ["layers"] = new JsonArray(new JsonObject { ["material"] = AnalysisRunTests.Concrete, ["thickness"] = 0.2, ["core"] = true }),
            ["footingWidth"] = 1.0, ["footingHeight"] = 0.4, ["stemHeight"] = 1.4, ["material"] = AnalysisRunTests.Concrete,
        })!["id"]!;
        var strip = (string)f.Run("structure.addStripFooting", new JsonObject { ["storeyId"] = f.Storey, ["x1"] = 2, ["y1"] = 0, ["x2"] = 4, ["y2"] = 0, ["typeId"] = st })!["id"]!;
        var one = Q(f, "check", new JsonObject { ["id"] = strip })["footings"]!.AsArray().Single()!.AsObject();
        Assert.False((bool)one["done"]!);
        Assert.Contains("wall's own weight", (string?)FootingCheck(one, "footing.wall")["note"]);
    }

    [Fact]
    public void A_curved_strip_is_left_out_as_its_loads_are_taken_along_the_chord_not_the_arc()
    {
        // Third review of the footing pull request: a strip rising 1 m off its 6 m chord is 6.435 m along its arc, and its loads per
        // metre and the moment across it follow the arc; the support keeps the chord, so the footing is named, not checked on it.
        var (f, _) = WallOnAStrip(rise: 1.0);
        f.Run("analysis.defaultCases", []);
        var checks = Q(f, "checks");
        Assert.Empty(checks["footings"]!.AsArray());
        Assert.Contains(checks["notes"]!.AsArray(), n => ((string)n!).StartsWith("Footings not checked: ") && ((string)n!).Contains("(a curved strip footing)"));
    }

    [Fact]
    public void A_pad_that_stands_away_from_every_column_is_named_in_the_footings_not_checked()
    {
        // Third review of the footing pull request: no foot is over a pad 20 m from the frame, so no node holds it and the checks
        // that read their footings off the nodes never met it. It is named with the reason, and out of the table.
        var t = AnalysisRunTests.Frame6x4(footings: false);
        PadsUnderTheCorners(t);
        var lonely = (string)t.F.Run("structure.addPadFooting", new JsonObject { ["storeyId"] = t.Ground, ["x"] = 20, ["y"] = 20, ["typeId"] = PadType(t.F) })!["id"]!;
        var checks = Q(t.F, "checks");
        Assert.Equal(4, checks["footings"]!.AsArray().Count);
        Assert.DoesNotContain(checks["footings"]!.AsArray(), x => (string?)x!["sourceId"] == lonely);
        var name = t.F.Model.Get(lonely)!.Name;
        Assert.Contains(checks["notes"]!.AsArray(), n => ((string)n!).StartsWith("Footings not checked: ") && ((string)n!).Contains($"{name} (holds none of the model)"));
    }

    [Fact]
    public void A_pad_under_a_steel_column_base_is_checked_with_the_reaction_of_the_base()
    {
        // Third review of the footing pull request: a steel column's base is a support of its own (pinned or fixed) that replaces the
        // pad's on the foot's node, so no node named the pad and it was neither checked nor named. The base's restraint stays, and
        // the pad still carries the column's reaction. The steel hall's default bases stand on two pads 2.00 × 2.00 × 0.80 m of C25/30.
        var f = AnalysisRunTests.Hall();
        var model = AnalysisRun.Of(f.Session.Reader).Problem.Model;
        var feet = model.Nodes.Where(n => n.Support is { ForFrame: not null }).OrderBy(n => n.At.X).ThenBy(n => n.At.Y).ToList();
        Assert.NotEmpty(feet);
        var (first, last) = (feet[0], feet[^1]);
        var type = PadType(f);
        var pads = new[] { first, last }.Select(n => (string)f.Run("structure.addPadFooting", new JsonObject { ["storeyId"] = f.Storey, ["x"] = n.At.X, ["y"] = n.At.Y, ["typeId"] = type })!["id"]!).ToArray();
        var listed = Q(f, "checks")["footings"]!.AsArray().Select(x => x!.AsObject()).ToList();
        Assert.Equal(pads.OrderBy(x => x), listed.Select(x => (string)x["sourceId"]!).OrderBy(x => x));
        foreach (var pad in pads)
        {
            var one = Q(f, "check", new JsonObject { ["id"] = pad })["footings"]!.AsArray().Single()!.AsObject();
            // The soil carries the column's reaction and the pad's own 1.35 · 25 · 3.2 = 108 kN.
            Assert.True(FootingValue(FootingCheck(one, "footing.tension"), "NEd") > 108 + 1, pad);
        }
        // The base is still pinned or fixed as the hall's connection says: the pad's association did not replace its restraint.
        var after = AnalysisRun.Of(f.Session.Reader).Problem.Model;
        Assert.All(after.Nodes.Where(n => n.Support is { ForFrame: not null }), n => Assert.NotNull(n.Restraints));
    }

    [Fact]
    public void A_strip_under_a_wall_between_two_steel_column_bases_holds_every_foot_of_the_wall_not_only_its_two_ends()
    {
        // Fourth review of the footing pull request: the bases of two steel columns replace the strip as the support of the wall's two
        // end nodes, and the wall's intermediate foot nodes (restrained like its ends) were looked up among the supports the nodes carry,
        // which no longer held the strip: the strip was checked with the two end reactions alone and none of the wall's own.
        // The steel hall's first two columns on one line stand 6 m apart; a concrete wall and a strip run between their feet.
        var f = new Fixture(new Lapin.Architecture.ArchitectureModule(), new Lapin.Structure.StructureModule(), new Lapin.Steel.SteelModule(), new Lapin.Drafting.DraftingModule(), new Lapin.Studio.StudioModule(), new AnalysisModule());
        f.Run("steel.addHall", new JsonObject { ["storeyId"] = f.Storey, ["attrs"] = new JsonObject() });
        f.Run("analysis.defaultCases", []);
        var wt = (string)f.Run("architecture.createWallType", new JsonObject
        {
            ["name"] = "C25 200", ["layers"] = new JsonArray(new JsonObject { ["material"] = AnalysisRunTests.Concrete, ["thickness"] = 0.2, ["core"] = true }),
        })!["id"]!;
        var st = (string)f.Run("structure.createStripType", new JsonObject
        {
            ["name"] = "Strip 1000", ["layers"] = new JsonArray(new JsonObject { ["material"] = AnalysisRunTests.Concrete, ["thickness"] = 0.2, ["core"] = true }),
            ["footingWidth"] = 1.0, ["footingHeight"] = 0.4, ["stemHeight"] = 1.4, ["material"] = AnalysisRunTests.Concrete,
        })!["id"]!;
        f.Wall(0, 0, 0, 6, wt, height: 3);
        var strip = (string)f.Run("structure.addStripFooting", new JsonObject { ["storeyId"] = f.Storey, ["x1"] = 0, ["y1"] = 0, ["x2"] = 0, ["y2"] = 6, ["typeId"] = st })!["id"]!;
        var structural = AnalysisRun.Of(f.Session.Reader).Problem;
        var raw = structural.Problem;
        var support = structural.Model.GroundSupports.Single(s => s.Footing?.Kind == "strip");
        var held = structural.NodesHeldBy(support);
        // Every restrained node at the wall's foot, ends and mesh nodes between them, is the strip's.
        var onTheWall = Enumerable.Range(0, raw.Nodes.Count)
            .Where(n => raw.Held[n] != null && Math.Abs(raw.Nodes[n].X) < 0.01 && raw.Nodes[n].Y > -0.01 && raw.Nodes[n].Y < 6.01 && Math.Abs(raw.Nodes[n].Z) < 0.01).ToList();
        Assert.True(onTheWall.Count > 2, $"the wall's foot has {onTheWall.Count} restrained nodes");
        Assert.Equal(onTheWall.OrderBy(n => n), held.OrderBy(n => n));
    }

    /// <summary>A pad type of 2.00 × 2.00 m, <paramref name="height"/> deep, of C25/30.</summary>
    static string PadType(Fixture f, double height = 0.8) => (string)f.Run("structure.createPadType", new JsonObject
    {
        ["steps"] = new JsonArray(new JsonObject { ["length"] = 2.0, ["width"] = 2.0, ["height"] = height }), ["material"] = AnalysisRunTests.Concrete,
    })!["id"]!;

    static string[] PadsUnderTheCorners(AnalysisRunTests.Frame t, double height = 0.8)
    {
        var type = PadType(t.F, height);
        return new[] { (0, 0), (6, 0), (6, 4), (0, 4) }.Select(c => (string)t.F.Run("structure.addPadFooting", new JsonObject { ["storeyId"] = t.Ground, ["x"] = c.Item1, ["y"] = c.Item2, ["typeId"] = type })!["id"]!).ToArray();
    }

    [Fact]
    public void A_footing_with_a_check_left_undone_is_not_done_and_not_ok_whatever_else_passed()
    {
        // A pad 50 mm deep is no deeper than the 40 mm cover and the bars' 1.5 φ: its bottom steel cannot be worked out, while its
        // bar diameter still passes (Ø16 against 8 mm). One check finished must not make the footing finished.
        var t = AnalysisRunTests.Frame6x4(footings: false);
        var f = t.F;
        var pads = PadsUnderTheCorners(t, height: 0.05);
        f.Run("analysis.addAreaLoad", new JsonObject { ["storeyId"] = t.First, ["points"] = AnalysisRunTests.Rect(0, 0, 6, 4), ["value"] = 100 });
        var listed = Q(f, "checks")["footings"]!.AsArray().Select(x => x!.AsObject()).ToList();
        Assert.Equal(pads.Order(), listed.Select(x => (string)x["sourceId"]!).Order());
        Assert.All(listed, x => { Assert.False((bool)x["done"]!); Assert.False((bool)x["ok"]!); });
        var one = Q(f, "check", new JsonObject { ["id"] = pads[0] })["footings"]!.AsArray().Single()!.AsObject();
        Assert.False((bool)one["done"]!);
        Assert.False((bool)one["ok"]!);
        Assert.True((bool)FootingCheck(one, "footing.bars")["done"]!);
        Assert.False((bool)FootingCheck(one, "footing.tension")["done"]!);
    }

    [Fact]
    public void A_slab_on_Winklers_bed_over_a_pad_does_not_load_the_pad_with_its_own_springs()
    {
        // The ground slab holds its nodes' ux and uy and rests on springs there; a node of it over the pad, within the 2 m the
        // analytical model reaches above a footing's top, is the slab's, not the pad's. The pad holds the one node its column's foot is.
        var t = AnalysisRunTests.Frame6x4(footings: false);
        var f = t.F;
        var pads = PadsUnderTheCorners(t);
        var slabType = (string)f.Run("architecture.createSlabType", new JsonObject
        {
            ["name"] = "Ground 20", ["layers"] = new JsonArray(new JsonObject { ["material"] = AnalysisRunTests.Concrete, ["thickness"] = 0.2, ["core"] = true }),
        })!["id"]!;
        var slab = (string)f.Run("architecture.addSlab", new JsonObject { ["storeyId"] = t.Ground, ["points"] = AnalysisRunTests.Rect(-1, -1, 7, 5), ["typeId"] = slabType })!["id"]!;
        f.Run("analysis.setSupport", new JsonObject { ["ids"] = new JsonArray(slab), ["winkler"] = 20000 });
        f.Run("analysis.addAreaLoad", new JsonObject { ["storeyId"] = t.First, ["points"] = AnalysisRunTests.Rect(0, 0, 6, 4), ["value"] = 100 });
        var run = Q(f, "run");
        Assert.True((bool)run["ok"]!, run.ToJsonString());
        Assert.Equal(1, (int)run["supports"]!["slabs"]!);
        var a = AnalysisRun.For(f.Session.Reader);
        var supports = a.Problem.Model.Nodes.Select(n => n.Support).OfType<AnalyticalSupport>().Distinct().ToList();
        foreach (var (pad, corner) in pads.Zip(new[] { (0.0, 0.0), (6.0, 0.0), (6.0, 4.0), (0.0, 4.0) }))
        {
            var held = a.Problem.NodesHeldBy(supports.Single(x => x.SourceId == pad));
            var foot = Assert.Single(held);
            Assert.Equal(corner.Item1, a.Problem.Problem.Nodes[foot].X, 6);
            Assert.Equal(corner.Item2, a.Problem.Problem.Nodes[foot].Y, 6);
        }
    }

    [Fact]
    public void A_pads_seismic_load_takes_the_feet_combined_reaction_in_the_vertical_and_checks_complete()
    {
        // One foot per pad: the footing's vertical force under a seismic bound is that foot's own, gravity ± AEd of its reaction (the
        // run's own combination of the modes), whichever way its modes are summed first, and the pad's weight goes on it at 1.0, as the seismic
        // combination takes the permanent load (G + ψ2 Q + AEd): 25 · 3.2 = 80 kN.
        var t = AnalysisRunTests.Frame6x4(footings: false);
        var f = t.F;
        var pads = PadsUnderTheCorners(t);
        f.Run("analysis.addAreaLoad", new JsonObject { ["storeyId"] = t.First, ["points"] = AnalysisRunTests.Rect(0, 0, 6, 4), ["value"] = 100 });
        SeismicOfTheFlatSlab(f);
        var a = AnalysisRun.For(f.Session.Reader);
        var support = a.Problem.Model.Nodes.Select(n => n.Support).OfType<AnalyticalSupport>().Distinct().Single(x => x.SourceId == pads[0]);
        var foot = Assert.Single(a.Problem.NodesHeldBy(support));
        var run = a.UlsTerms().Run;
        Assert.NotNull(run);
        var aed = run!.ReactionAt(foot)[2];
        Assert.True(aed > 1, "the earthquake changes the foot's vertical reaction");
        var reactions = a.UlsReactions(support);
        var loads = FootingDesign.Loads(support, reactions);
        Assert.Equal(reactions.Count, loads.Count);
        var seismic = reactions.Select((r, i) => (r, load: loads[i])).Where(x => x.r.Seismic).ToList();
        Assert.Equal(["seismic/+", "seismic/-"], seismic.Select(x => x.r.Key).Order());
        foreach (var (r, load) in seismic)
            Assert.Equal(r.Nodes.Single().R[2] + r.Sign * aed + 80, load.N, 6);
        // An earthquake of 0.30 g with no behaviour factor tips the frame over a 2.00 m pad: the resultant of a bound falls past the base,
        // where the soil's pressure is not worked out, and the footing says so instead of passing on the other combinations alone.
        var one = Q(f, "check", new JsonObject { ["id"] = pads[0] })["footings"]!.AsArray().Single()!.AsObject();
        var outside = FootingCheck(one, "footing.outside");
        Assert.StartsWith("seismic/", (string?)outside["combination"]);
        Assert.False((bool)outside["done"]!);
        Assert.False((bool)one["done"]!);
    }

    [Fact]
    public void A_pads_weight_takes_the_factor_each_combination_gives_the_permanent_load()
    {
        // The footing's weight is a permanent action. With 6.10a and 6.10b (ξ = 0.85), a wind case and
        // an earthquake the combinations give the permanent load 1.35 (6.10a), 0.85 · 1.35 = 1.1475 (6.10b), 1.0 (wind uplift, γG,inf)
        // and 1.0 (the seismic bounds' G + ψ2 Q); the pad of 2.00 × 2.00 × 0.80 m weighs 25 · 3.2 = 80 kN, on its foot's own reaction.
        var t = AnalysisRunTests.Frame6x4(footings: false);
        var f = t.F;
        var pads = PadsUnderTheCorners(t);
        f.Run("analysis.addAreaLoad", new JsonObject { ["storeyId"] = t.First, ["points"] = AnalysisRunTests.Rect(0, 0, 6, 4), ["value"] = 5 });
        f.Run("analysis.addAreaLoad", new JsonObject { ["storeyId"] = t.First, ["points"] = AnalysisRunTests.Rect(0, 0, 6, 4), ["value"] = 3, ["caseId"] = LoadCaseTests.IdOf(f, "Q-A") });
        f.Run("analysis.addAreaLoad", new JsonObject { ["storeyId"] = t.First, ["points"] = AnalysisRunTests.Rect(0, 0, 6, 4), ["value"] = 1, ["caseId"] = LoadCaseTests.IdOf(f, "W") });
        f.Run("analysis.setCombinationOptions", new JsonObject { ["expression"] = "6.10ab" });
        SeismicOfTheFlatSlab(f);
        var a = AnalysisRun.For(f.Session.Reader);
        var support = a.Problem.Model.Nodes.Select(n => n.Support).OfType<AnalyticalSupport>().Distinct().Single(x => x.SourceId == pads[0]);
        var reactions = a.UlsReactions(support);
        var factors = reactions.ToDictionary(r => r.Key, r => r.PermanentFactor);
        Assert.Equal(1.35, factors["uls/6.10a"]!.Value, 12);
        Assert.Equal(1.1475, factors[$"uls/{LoadCaseTests.IdOf(f, "Q-A")}"]!.Value, 12);
        Assert.Equal(1.0, factors["uls/wind-uplift"]!.Value, 12);
        Assert.Equal(1.0, factors["seismic/+"]!.Value, 12);
        var loads = FootingDesign.Loads(support, reactions);
        for (var i = 0; i < reactions.Count; i++)
        {
            var factor = reactions[i].PermanentFactor ?? FootingDesign.GammaG;
            Assert.Equal(factor, loads[i].WeightFactor, 12);
            if (!reactions[i].Seismic) Assert.Equal(reactions[i].Nodes.Single().R[2] + 80 * factor, loads[i].N, 6);
        }
    }

    [Fact]
    public void A_pad_cap_on_piles_without_a_stiffness_is_left_out_as_on_piles_not_checked_as_ground()
    {
        // A pile whose material gives no E has no axial spring and is left out of the analysis; the cap it stands under is on piles
        // all the same, and the soil's pressure under it is not the ground's to check.
        var t = AnalysisRunTests.Frame6x4(footings: false);
        var f = t.F;
        var pads = PadsUnderTheCorners(t);
        var type = (string)f.Run("structure.createPileType", new JsonObject
        {
            ["section"] = new JsonObject { ["kind"] = "circle", ["width"] = 0.4, ["depth"] = 0.4 }, ["length"] = 10, ["material"] = "Gravel",
        })!["id"]!;
        f.Run("structure.pilesUnderFootings", new JsonObject { ["ids"] = new JsonArray(pads.Select(x => (JsonNode)x).ToArray()), ["typeId"] = type, ["columns"] = 2, ["rows"] = 2, ["edge"] = 0.35 });
        f.Run("analysis.addAreaLoad", new JsonObject { ["storeyId"] = t.First, ["points"] = AnalysisRunTests.Rect(0, 0, 6, 4), ["value"] = 100 });
        Assert.True(Lapin.Structure.StructureAnalytical.PileSpringOf(f.Model, f.Model.OfClass(IfcClass.Pile).First()) == null, "the fixture's piles have no stiffness");
        var checks = Q(f, "checks");
        Assert.Empty(checks["footings"]!.AsArray());
        Assert.Contains(checks["notes"]!.AsArray(), n => ((string)n!).StartsWith("Footings not checked: ") && ((string)n!).Contains("(on piles) ×4"));
    }

    [Fact]
    public void A_strip_footing_of_a_profile_is_named_in_the_footings_not_checked_with_its_reason()
    {
        // A profile footing's base is no rectangle, so the checks have no width and depth to read; it must not vanish from the run.
        var f = LoadCaseTests.F();
        var wt = (string)f.Run("architecture.createWallType", new JsonObject
        {
            ["name"] = "C25 200", ["layers"] = new JsonArray(new JsonObject { ["material"] = AnalysisRunTests.Concrete, ["thickness"] = 0.2, ["core"] = true }),
        })!["id"]!;
        var st = (string)f.Run("structure.createStripType", new JsonObject { ["catalog"] = "stepped2", ["params"] = new JsonObject(), ["bottom"] = -1.0 })!["id"]!;
        f.Run("material.setData", new JsonObject
        {
            ["id"] = f.Model.OfClass(IfcClass.Material).First(m => m.Name == AnalysisRunTests.Concrete).Id,
            ["params"] = new JsonArray(new JsonObject { ["pset"] = "Pset_MaterialCommon", ["name"] = "MassDensity", ["value"] = 2500 }),
        });
        f.Wall(0, 0, 6, 0, wt, height: 3);
        f.Run("structure.addStripFooting", new JsonObject { ["storeyId"] = f.Storey, ["x1"] = 0, ["y1"] = 0, ["x2"] = 6, ["y2"] = 0, ["typeId"] = st });
        f.Run("analysis.defaultCases", []);
        var checks = Q(f, "checks");
        Assert.Empty(checks["footings"]!.AsArray());
        Assert.Contains(checks["notes"]!.AsArray(), n => ((string)n!).StartsWith("Footings not checked: ") && ((string)n!).Contains("(a profile footing: its base is not a rectangle)"));
    }

    [Fact]
    public void A_beams_slab_gives_its_web_flange_shear_check_with_the_slabs_own_thickness()
    {
        // The frame's beams carry the first floor's 200 mm slab as their compression flange; 6.2.4 then checks the junction of web
        // and flange with hf the slab's own thickness, one overhang at a time, and a column (no flange above it) gets none.
        var t = AnalysisRunTests.Frame6x4();
        var f = t.F;
        f.Run("analysis.addAreaLoad", new JsonObject { ["storeyId"] = t.First, ["points"] = AnalysisRunTests.Rect(0, 0, 6, 4), ["value"] = 5 });
        JsonObject Member(string id) => Q(f, "check", new JsonObject { ["id"] = id })["members"]!.AsArray()[0]!.AsObject();
        JsonObject? Flange(string id) => Member(id)["checks"]!.AsArray().Select(c => c!.AsObject()).SingleOrDefault(c => (string?)c["key"] == "concrete.flangeShear");
        var join = Flange(t.Beams[0])!;
        Assert.NotNull(join);
        double V(string name) => (double)join["values"]!.AsArray().Single(v => (string?)v!["name"] == name)!["value"]!;
        Assert.Equal(0.2, V("h_f"), 9);
        Assert.Equal(1.19698 * 1000, V("fctd"), 1);
        Assert.Equal(0.4 * 1.19698 * 1000, V("k fctd"), 1);
        Assert.Equal(2.0, V("cot θf"), 9);
        Assert.InRange(V("vEd"), 1, 4500);
        Assert.InRange((double)join["utilisation"]!, 0.001, 1.0);
        // Past k fctd the check works out the transverse bars; under it none are needed. Either way it reads a stress off the slab.
        Assert.Equal(V("vEd") > V("k fctd"), V("Asf/sf") > 0);
        // The slab reaches only 150 mm past the beam's axis on its outer side, so the flange's sides are 1.0 m and 0.15 m: b_eff
        // 0.3 + 1.0 + 0.15 = 1.45 m, and the larger overhang (1.0 m) is the one the junction is checked against.
        Assert.Equal(1.0, V("b_i"), 6);
        Assert.Null(Flange(t.Columns[0]));
    }

    [Fact]
    public void A_beam_given_a_joint_surface_gets_the_6_2_5_check_and_loses_it_when_cleared()
    {
        // GitHub #120, shear at joints (EN 1992-1-1 6.2.5): the joint between concretes cast at different times is the beam's own
        // design value, its width the web's unless given.
        var (f, beam, col) = SimplySupportedBeam();
        JsonObject Member() => Q(f, "check", new JsonObject { ["id"] = beam })["members"]!.AsArray()[0]!.AsObject();
        JsonObject? Joint() => Member()["checks"]!.AsArray().Select(c => c!.AsObject()).SingleOrDefault(c => (string?)c["key"] == "concrete.joint");
        double Stirrups() => (double)Member()["reinforcement"]!["stirrups"]!;
        void Set(string key, JsonNode? value) => f.Run("analysis.setDesign", new JsonObject { ["ids"] = new JsonArray(beam), [key] = value });

        Assert.Null(Joint());
        var shearOnly = Stirrups();

        Set("jointSurface", "rough");
        var rough = Joint()!;
        Assert.Equal(0.3, Val(rough, "b_i"), 9);
        Assert.Equal(0.4, Val(rough, "c"), 9);
        Assert.Equal(0.7, Val(rough, "μ"), 9);
        Assert.True(Val(rough, "Asw/s") > shearOnly, rough.ToJsonString());
        Assert.Equal(Val(rough, "Asw/s"), Stirrups(), 3);
        // vEdi = VEd/(z b_i) with z = 0.9 d, d = 500 − (30 + 8 + 8) = 454 mm, and the VEd the shear check reads.
        var shear = Member()["checks"]!.AsArray().Select(c => c!.AsObject()).Single(c => (string?)c["key"] == "concrete.shear");
        Assert.Equal(Val(shear, "VEd") / (0.9 * 0.454 * 0.3), Val(rough, "vEdi"), 0);

        Set("jointWidth", 0.15);
        Assert.Equal(0.15, Val(Joint()!, "b_i"), 9);
        Assert.Equal(2 * Val(rough, "vEdi"), Val(Joint()!, "vEdi"), 0);

        // Only a surface of the clause, on an element, is a joint.
        Assert.Throws<CommandException>(() => f.Run("analysis.setDesign", new JsonObject { ["ids"] = new JsonArray(beam), ["jointSurface"] = "polished" }));
        Assert.Throws<CommandException>(() => f.Run("analysis.setDesign", new JsonObject { ["jointSurface"] = "rough" }));

        // A column is not checked for it, and says so.
        f.Run("analysis.setDesign", new JsonObject { ["ids"] = new JsonArray(col), ["jointSurface"] = "rough" });
        var column = Q(f, "check", new JsonObject { ["id"] = col })["members"]!.AsArray()[0]!.AsObject();
        Assert.Contains(column["notes"]!.AsArray(), n => ((string)n!).Contains("on beams only"));

        Set("jointSurface", null);
        Assert.Null(Joint());
        Assert.Equal(shearOnly, Stirrups(), 6);

        // The clause is EN 1992-1-1's: under ACI 318-25 the joint is listed as not verified.
        Set("jointSurface", "rough");
        f.Run("analysis.setDesign", new JsonObject { ["concreteStandard"] = "ACI318-25" });
        var aci = Joint()!;
        Assert.False((bool)aci["done"]!);
    }

    [Fact]
    public void A_joint_under_a_weaker_slab_takes_the_slabs_concrete()
    {
        // 6.2.5(1)'s fctd and ν fcd are the weaker concrete's: a C40/50 beam under the frame's C25/30 slab takes fctd =
        // 0.7 × 0.30 × 25^(2/3) / 1.5 = 1.197 N/mm²; a C25/30 beam's own is the same, a C16/20 beam's lower one stays.
        foreach (var (grade, fctd) in new[] { ("Concrete C40/50", 1197.0), ("Concrete C16/20", 889.0) })
        {
            var t = AnalysisRunTests.Frame6x4(beamMaterial: grade);
            var f = t.F;
            f.Run("analysis.addAreaLoad", new JsonObject { ["storeyId"] = t.First, ["points"] = AnalysisRunTests.Rect(0, 0, 6, 4), ["value"] = 5 });
            f.Run("analysis.setDesign", new JsonObject { ["ids"] = new JsonArray(t.Beams[0]), ["jointSurface"] = "smooth" });
            var joint = Q(f, "check", new JsonObject { ["id"] = t.Beams[0] })["members"]!.AsArray()[0]!["checks"]!.AsArray()
                .Select(c => c!.AsObject()).Single(c => (string?)c["key"] == "concrete.joint");
            Assert.Equal(fctd, Val(joint, "fctd"), 0);
        }
    }

    [Fact]
    public void The_concrete_frame_is_checked_bar_by_bar_and_its_slab_gets_its_reinforcement()
    {
        var t = AnalysisRunTests.Frame6x4();
        var f = t.F;
        f.Run("analysis.addAreaLoad", new JsonObject { ["storeyId"] = t.First, ["points"] = AnalysisRunTests.Rect(0, 0, 6, 4), ["value"] = 5 });
        var checks = Q(f, "checks");
        Assert.True((bool)checks["ok"]!, checks.ToJsonString());
        Assert.True((bool)checks["indicative"]!);
        var members = checks["members"]!.AsArray().Select(x => x!.AsObject()).ToList();
        Assert.Equal(8, members.Count);
        Assert.All(members, x => Assert.Equal("concrete", (string?)x["material"]));
        Assert.All(members, x => Assert.True((double)x["utilisation"]! is > 0 and < 1, x.ToJsonString()));
        Assert.All(members, x => Assert.NotNull((string?)x["governing"]!["key"]));
        // A beam: bending, weak axis, shear and deflection; its reinforcement asked by its element.
        var beam = Q(f, "check", new JsonObject { ["id"] = t.Beams[0] });
        var bm = beam["members"]!.AsArray()[0]!.AsObject();
        var keys = bm["checks"]!.AsArray().Select(c => (string?)c!["key"]).ToList();
        Assert.Contains("concrete.bending", keys);
        Assert.Contains("concrete.shear", keys);
        Assert.Contains("concrete.deflection", keys);
        Assert.True((double)bm["reinforcement"]!["bottom"]! > 0);
        // A column: N with biaxial bending (5.8.8), l0 from what restrains its ends (5.8.3.2, GitHub #273): fixed on its footing
        // (the floor of 0.1) and framed by one beam each way at its head, in a frame with no wall, so eq. 5.16.
        var col = Q(f, "check", new JsonObject { ["id"] = t.Columns[0] })["members"]!.AsArray()[0]!.AsObject();
        var cc = col["checks"]!.AsArray().Select(c => c!.AsObject()).Single(c => (string?)c["key"] == "concrete.column");
        Assert.Contains("unbraced, EN 1992-1-1 5.8.3.2(3) eq. 5.16: k1 = 0.10, k2 = 0.15", (string?)cc["note"]);
        // The slab (a shell): Wood–Armer's bars at every node, the bottom's in the field.
        var slab = checks["surfaces"]!.AsArray().Select(x => x!.AsObject()).Single(x => (string?)x["sourceId"] == t.Slab);
        Assert.True((double)slab["reinforcement"]!["asxBottom"]! > 0);
        // Its shear off the beams: 1.35·(5 kN/m² of slab + ...) + 1.5·5 on a 4 m span gives some 30 kN/m against VRd,c ≈ vmin·d = 0.495 MPa·154 mm = 76 kN/m.
        var sd = Q(f, "check", new JsonObject { ["id"] = t.Slab })["surfaces"]!.AsArray()[0]!["checks"]!.AsArray().Single(c => (string?)c!["key"] == "concrete.slabShear")!;
        output.WriteLine($"slab shear utilisation {(double)sd["utilisation"]!:0.###}");
        Assert.InRange((double)sd["utilisation"]!, 0.1, 1.0);
        var rein = Q(f, "reinforcement", new JsonObject { ["id"] = t.Slab });
        Assert.NotEmpty(rein["surfaces"]!.AsArray()[0]!["nodes"]!.AsArray());
        var contours = Q(f, "contours", new JsonObject { ["envelope"] = "uls", ["quantity"] = "asxBottom" });
        Assert.Equal("cm²/m", (string?)contours["unit"]);
        // The surface's own figure is printed to 3 decimals and the contour's max is the node's value itself, so the two can differ by
        // half a unit in the last place; this value sits on that half-way point, hence the explicit tolerance rather than 3 places.
        Assert.True(Math.Abs((double)slab["reinforcement"]!["asxBottom"]! - (double)contours["max"]!) <= 0.001,
            $"asxBottom {(double)slab["reinforcement"]!["asxBottom"]!} against the contour's max {(double)contours["max"]!}");
        // Kept for the model's revision.
        var run = DesignRun.Of(f.Session.Reader);
        Assert.Same(run, DesignRun.Of(f.Session.Reader));

        // The project's αcc (1.0 by default) reaches the bending: at 0.85 K' = 0.5667·0.8·0.45·0.82 = 0.16728 (1.0: 0.1968).
        JsonObject Bending() => Q(f, "check", new JsonObject { ["id"] = t.Beams[0] })["members"]!.AsArray()[0]!["checks"]!.AsArray().Select(c => c!.AsObject()).Single(c => (string?)c["key"] == "concrete.bending");
        double Kp() => (double)Bending()["values"]!.AsArray().Single(v => (string?)v!["name"] == "K'")!["value"]!;
        Assert.Equal(0.1968, Kp(), 4);
        f.Run("analysis.setDesign", new JsonObject { ["alphaCc"] = 0.85 });
        Assert.Equal(0.1673, Kp(), 4);
        // γc 1.5 → 1.0 takes the block to 0.85 fck: K' = 0.85·0.8·0.45·0.82 = 0.25092.
        f.Run("analysis.setDesign", new JsonObject { ["gammaC"] = 1.0 });
        Assert.Equal(0.2509, Kp(), 4);
    }

    [Fact]
    public void Crack_width_is_checked_for_the_frames_beams_and_slab_under_the_quasi_permanent_combination()
    {
        // EN 1992-1-1 7.3.4 (docs/plan-fem.md §12.3): each concrete beam and slab gets a concrete.crack check under the
        // quasi-permanent SLS combination (slsq), against Table 7.1N's wmax of the project's exposure class (XC2, 0.3 mm,
        // by default). Columns do not (their N-M crack width is not in this stage).
        var t = AnalysisRunTests.Frame6x4();
        var f = t.F;
        // 50 kN/m² is heavy enough that the quasi-permanent moments crack the slab, so the exposure class's wmax changes
        // the utilisation (wk stays the same). The frame's edge beams carry weak-axis bending from the slab and report a
        // not-verified row; the bending-only crack width completes on a strong-axis simply supported beam.
        f.Run("analysis.addAreaLoad", new JsonObject { ["storeyId"] = t.First, ["points"] = AnalysisRunTests.Rect(0, 0, 6, 4), ["value"] = 50 });
        JsonObject Member(string id) => Q(f, "check", new JsonObject { ["id"] = id })["members"]!.AsArray()[0]!.AsObject();
        JsonObject Surface(string id) => Q(f, "check", new JsonObject { ["id"] = id })["surfaces"]!.AsArray()[0]!.AsObject();
        JsonObject CrackOf(JsonObject el) => el["checks"]!.AsArray().Select(c => c!.AsObject()).Single(c => (string?)c["key"] == "concrete.crack");
        double Num(JsonObject c, string name) => (double)c["values"]!.AsArray().Single(v => (string?)v!["name"] == name)!["value"]!;
        var b = SimplySupportedBeam();
        var bf = b.F;
        JsonObject BeamCrack() => CrackOf(Q(bf, "check", new JsonObject { ["id"] = b.Beam })["members"]!.AsArray()[0]!.AsObject());
        var beam = BeamCrack();
        Assert.Equal("slsq", (string?)beam["combination"]);
        Assert.Equal(0.3, Num(beam, "wmax"), 12);
        Assert.True(Num(beam, "Mqp") > 0);
        Assert.True(Num(beam, "wk") > 0);
        Assert.Contains("exposure class XC2", (string?)beam["note"]);
        Assert.True((double)beam["utilisation"]! >= 0);
        var frameBeam = CrackOf(Member(t.Beams[0]));
        Assert.False((bool)frameBeam["done"]!);
        Assert.Contains("Weak-axis bending", (string?)frameBeam["note"]);
        var slab = CrackOf(Surface(t.Slab));
        Assert.Equal("slsq", (string?)slab["combination"]);
        Assert.Equal(0.3, Num(slab, "wmax"), 12);
        Assert.True(Num(slab, "Mqp") > 0);
        Assert.True(Num(slab, "wk") > 0);
        Assert.Contains("exposure class XC2", (string?)slab["note"]);
        Assert.DoesNotContain(Member(t.Columns[0])["checks"]!.AsArray(), c => (string?)c!["key"] == "concrete.crack");

        // The setting is the project's exposure class: XC1 reads 0.4 mm (Table 7.1N), XC3 0.3 mm, XS2 0.3 mm in the
        // recommended profile; the utilisation scales with wk/wmax and the bending and shear checks do not move.
        var options = Q(f, "designOptions");
        Assert.Equal("XC2", (string?)options["defaults"]!["exposureClass"]);
        Assert.Contains("XD3", options["exposureClass"]!.AsArray().Select(v => (string)v!));
        var bendBefore = (double)Member(t.Beams[0])["checks"]!.AsArray().Select(c => c!.AsObject()).Single(c => (string?)c["key"] == "concrete.bending")["utilisation"]!;
        var wkBeam = Num(beam, "wk");
        var wkSlab = Num(slab, "wk");
        f.Run("analysis.setDesign", new JsonObject { ["exposureClass"] = "XC1" });
        bf.Run("analysis.setDesign", new JsonObject { ["exposureClass"] = "XC1" });
        var xc1Beam = BeamCrack();
        var xc1Slab = CrackOf(Surface(t.Slab));
        Assert.Equal(0.4, Num(xc1Beam, "wmax"), 12);
        Assert.Equal(0.4, Num(xc1Slab, "wmax"), 12);
        Assert.Equal(wkBeam, Num(xc1Beam, "wk"), 4);
        Assert.Equal(wkSlab, Num(xc1Slab, "wk"), 4);
        // The check JSON rounds its values and utilisation to four decimals; wk/wmax goes from /0.3 to /0.4, so the
        // utilisation scales by 0.75 within that rounding.
        Assert.InRange((double)xc1Beam["utilisation"]!, (double)beam["utilisation"]! * 0.75 - 0.001, (double)beam["utilisation"]! * 0.75 + 0.001);
        Assert.InRange((double)xc1Slab["utilisation"]!, (double)slab["utilisation"]! * 0.75 - 0.001, (double)slab["utilisation"]! * 0.75 + 0.001);
        Assert.True((double)xc1Beam["utilisation"]! < (double)beam["utilisation"]!);
        Assert.True((double)xc1Slab["utilisation"]! < (double)slab["utilisation"]!);
        Assert.Equal(bendBefore, (double)Member(t.Beams[0])["checks"]!.AsArray().Select(c => c!.AsObject()).Single(c => (string?)c["key"] == "concrete.bending")["utilisation"]!, 12);
        Assert.Contains("exposure class XC1", (string?)xc1Beam["note"]);
        Assert.Equal("XC1", (string?)Q(f, "designOptions")["project"]!["exposureClass"]);
        // An unknown class is refused as any other bad design value.
        Assert.Throws<CommandException>(() => f.Run("analysis.setDesign", new JsonObject { ["exposureClass"] = "ZZ9" }));
        // Back to the default: the old projects' 0.3 mm.
        f.Run("analysis.setDesign", new JsonObject { ["exposureClass"] = null });
        bf.Run("analysis.setDesign", new JsonObject { ["exposureClass"] = null });
        Assert.Equal(0.3, Num(BeamCrack(), "wmax"), 12);
    }

    [Fact]
    public void The_es_profile_is_listed_chosen_by_name_and_read_by_the_shear_and_crack_checks()
    {
        // Spain's national parameters (GitHub issue 120), taken by name as any profile: the Guía de aplicación del Código Estructural
        // limits cot θ to 2 (6.2.2, page 71) where EN 1992-1-1 recommends 2.5, and Table 7.1.1.a (page 104) gives XS1 a crack width
        // of 0.2 mm where the recommended profile has 0.3 mm. The same simply supported beam is read under both.
        var b = SimplySupportedBeam();
        var f = b.F;
        JsonObject Check(string key) => Q(f, "check", new JsonObject { ["id"] = b.Beam })["members"]!.AsArray()[0]!["checks"]!.AsArray()
            .Select(c => c!.AsObject()).Single(c => (string?)c["key"] == key);
        double Num(JsonObject c, string name) => (double)c["values"]!.AsArray().Single(v => (string?)v!["name"] == name)!["value"]!;
        f.Run("analysis.setDesign", new JsonObject { ["exposureClass"] = "XS1" });
        var options = Q(f, "designOptions");
        Assert.Contains("es", options["concreteNdp"]!.AsArray().Select(x => (string?)x));
        Assert.Equal("recommended", (string?)options["concreteNdp"]!.AsArray()[0]);
        var recommendedLinks = Num(Check("concrete.shear"), "Asw/s");
        Assert.Equal(2.5, Num(Check("concrete.shear"), "cot θ"), 9);
        Assert.Equal(0.3, Num(Check("concrete.crack"), "wmax"), 12);
        Assert.StartsWith("SR EN 1992-1-1 6.2.2", (string?)Check("concrete.shear")["clause"]);

        f.Run("analysis.setDesign", new JsonObject { ["concreteNdp"] = "es" });
        Assert.Equal("es", (string?)Q(f, "designOptions")["project"]!["concreteNdp"]);
        Assert.Equal(2.0, Num(Check("concrete.shear"), "cot θ"), 9);
        Assert.Equal(0.2, Num(Check("concrete.crack"), "wmax"), 12);
        // A steeper strut asks more links: Asw/s = VEd/(0.9 d fywd cot θ) at cot θ 2 is 2.5/2 = 1.25 times the one at 2.5.
        Assert.Equal(1.25, Num(Check("concrete.shear"), "Asw/s") / recommendedLinks, 2);
        Assert.StartsWith("CodE A19 6.2.2", (string?)Check("concrete.shear")["clause"]);
        Assert.Contains(Q(f, "checks")["notes"]!.AsArray(), n => ((string)n!).Contains("„Código Estructural, Anejo 19 (Spain)” NDP profile"));
        // The profile's own γc, γs and αcc are the defaults the settings show: 1.5, 1.15 and 1.0 (Guía pages 14 and 29).
        var defaults = Q(f, "designOptions")["defaults"]!;
        Assert.Equal("es", (string?)defaults["concreteNdp"]);
        Assert.Equal(1.5, (double)defaults["gammaC"]!, 12);
        Assert.Equal(1.15, (double)defaults["gammaS"]!, 12);
        Assert.Equal(1.0, (double)defaults["alphaCc"]!, 12);
        // Removing the name takes the recommended values back.
        f.Run("analysis.setDesign", new JsonObject { ["concreteNdp"] = null });
        Assert.Equal(2.5, Num(Check("concrete.shear"), "cot θ"), 9);
        Assert.Equal(0.3, Num(Check("concrete.crack"), "wmax"), 12);
    }

    [Fact]
    public void A_slab_with_a_negative_effective_depth_is_not_verified_when_any_direction_is_demanded()
    {
        // A 55 mm floor has dx = 55 − (30 + 8 + 8) = 9 mm and dy = 55 − (30 + 8 + 16) = −7 mm; with moments in both
        // directions an accepted x direction must not produce a passing row while the demanded y direction is rejected.
        var t = AnalysisRunTests.Frame6x4();
        var f = t.F;
        var type = f.Model.OfClass(IfcClass.SlabType).Single();
        f.Run("architecture.updateSlabType", new JsonObject
        {
            ["id"] = type.Id,
            ["layers"] = new JsonArray(new JsonObject { ["material"] = AnalysisRunTests.Concrete, ["thickness"] = 0.055, ["core"] = true }),
        });
        f.Run("analysis.addAreaLoad", new JsonObject { ["storeyId"] = t.First, ["points"] = AnalysisRunTests.Rect(0, 0, 6, 4), ["value"] = 50 });
        var slab = Q(f, "check", new JsonObject { ["id"] = t.Slab })["surfaces"]!.AsArray()[0]!.AsObject();
        var crack = slab["checks"]!.AsArray().Select(c => c!.AsObject()).Single(c => (string?)c["key"] == "concrete.crack");
        Assert.False((bool)crack["done"]!);
        Assert.False((bool)crack["ok"]!);
        Assert.Contains("Effective depth is not positive", (string?)crack["note"]);
        Assert.Equal(-7, (double)crack["values"]!.AsArray().Single(v => (string?)v!["name"] == "dy")!["value"]!, 1);
    }

    [Fact]
    public void A_slab_with_a_negative_effective_depth_is_not_verified_when_no_quasi_permanent_moment_is_read()
    {
        // The live load is in ULS only (ψ2 = 0) and self-weight is off; a G1 point load directly on a fixed support keeps G1
        // non-empty so slsq exists while the slab's quasi-permanent forces are zero. A 55 mm floor still has dy = −7 mm, so
        // its crack check must not return a completed zero row.
        var t = AnalysisRunTests.Frame6x4();
        var f = t.F;
        var material = f.Model.OfClass(IfcClass.Material).First(m => m.Name == AnalysisRunTests.Concrete);
        f.Run("material.setData", new JsonObject
        {
            ["id"] = material.Id,
            ["params"] = new JsonArray(new JsonObject { ["pset"] = "Pset_MaterialCommon", ["name"] = "MassDensity", ["value"] = 0 }),
        });
        f.Run("analysis.updateCase", new JsonObject
        {
            ["id"] = LoadCaseTests.IdOf(f, "Q-A"),
            ["psi"] = new JsonObject { ["0"] = 0.7, ["1"] = 0.5, ["2"] = 0 },
        });
        var type = f.Model.OfClass(IfcClass.SlabType).Single();
        f.Run("architecture.updateSlabType", new JsonObject
        {
            ["id"] = type.Id,
            ["layers"] = new JsonArray(new JsonObject { ["material"] = AnalysisRunTests.Concrete, ["thickness"] = 0.055, ["core"] = true }),
        });
        f.Run("analysis.addAreaLoad", new JsonObject { ["storeyId"] = t.First, ["points"] = AnalysisRunTests.Rect(0, 0, 6, 4), ["value"] = 50 });
        f.Run("analysis.addPointLoad", new JsonObject
        {
            ["storeyId"] = t.Ground, ["at"] = new JsonArray(0, 0), ["z"] = 0, ["value"] = 10, ["caseId"] = LoadCaseTests.IdOf(f, "G1"),
        });
        var slab = Q(f, "check", new JsonObject { ["id"] = t.Slab })["surfaces"]!.AsArray()[0]!.AsObject();
        var crack = slab["checks"]!.AsArray().Select(c => c!.AsObject()).Single(c => (string?)c["key"] == "concrete.crack");
        Assert.False((bool)crack["done"]!);
        Assert.False((bool)crack["ok"]!);
        Assert.Contains("Effective depth is not positive", (string?)crack["note"]);
        Assert.Equal(-7, (double)crack["values"]!.AsArray().Single(v => (string?)v!["name"] == "dy")!["value"]!, 1);
    }

    [Fact]
    public void Calculated_deflection_is_checked_for_the_frames_beams_under_the_quasi_permanent_combination()
    {
        // EN 1992-1-1 7.4.3 (docs/plan-fem.md §12.3): each concrete beam gets a concrete.deflectionCalc row beside the span/depth
        // check (7.4.2) under the quasi-permanent SLS combination (slsq), with the default profile's L/250 and φ = 2.0.
        // Columns and slabs do not yet.
        var t = AnalysisRunTests.Frame6x4();
        var f = t.F;
        JsonObject Member(string id) => Q(f, "check", new JsonObject { ["id"] = id })["members"]!.AsArray()[0]!.AsObject();
        JsonObject Calc(JsonObject el) => el["checks"]!.AsArray().Select(c => c!.AsObject()).SingleOrDefault(c => (string?)c["key"] == "concrete.deflectionCalc")!;
        JsonObject CalcOf(string id) => Calc(Member(id));
        double Num(JsonObject c, string name) => (c["values"]!.AsArray().SingleOrDefault(v => (string?)v!["name"] == name) ?? throw new Exception(c.ToJsonString()))!["value"]!.GetValue<double>();
        f.Run("analysis.addAreaLoad", new JsonObject { ["storeyId"] = t.First, ["points"] = AnalysisRunTests.Rect(0, 0, 6, 4), ["value"] = 50 });
        var beam = CalcOf(t.Beams[0]);
        // The floor's edge beams carry axial tension and weak-axis bending from the slab; the bending-only check reports the
        // row with the quasi-permanent limit and no utilisation rather than a false pass.
        Assert.Equal("slsq", (string?)beam["combination"]);
        Assert.Equal(24.0, Num(beam, "limit"), 3);
        Assert.False((bool)beam["done"]!);
        Assert.Contains("7.4.3", (string?)beam["clause"]);
        Assert.Contains("Weak-axis bending", (string?)beam["note"]);
        Assert.True(Num(beam, "N tension") > 0);
        // Every beam of the frame carries it; the columns and the slab surface do not.
        Assert.All(t.Beams, id => Assert.Equal("slsq", (string?)CalcOf(id)["combination"]));
        Assert.All(t.Columns, id => Assert.Null(Calc(Member(id))));
        var surface = Q(f, "check", new JsonObject { ["id"] = t.Slab })["surfaces"]!.AsArray()[0]!.AsObject();
        Assert.DoesNotContain(surface["checks"]!.AsArray(), c => (string?)c!["key"] == "concrete.deflectionCalc");
        // The span/depth row of 7.4.2 remains beside it.
        Assert.Contains(Member(t.Beams[0])["checks"]!.AsArray(), c => (string?)c!["key"] == "concrete.deflection" && ((string?)c!["clause"])!.Contains("7.4.2"));
    }

    [Fact]
    public void A_cantilever_whose_root_is_joined_to_a_column_is_not_verified()
    {
        // A beam on a column head with its other end free is a cantilever, but its root is joined and rotates: the
        // zero-slope integration would understate deflection, so the calculated row must not complete.
        var f = LoadCaseTests.F();
        var colType = (string)f.Run("structure.createColumnType", new JsonObject
        {
            ["name"] = "C30x30", ["section"] = new JsonObject { ["kind"] = "rectangle", ["width"] = 0.3, ["depth"] = 0.3 }, ["material"] = AnalysisRunTests.Concrete,
        })!["id"]!;
        var beamType = (string)f.Run("structure.createBeamType", new JsonObject
        {
            ["name"] = "B30x50", ["section"] = new JsonObject { ["kind"] = "rectangle", ["width"] = 0.3, ["depth"] = 0.5 }, ["material"] = AnalysisRunTests.Concrete,
        })!["id"]!;
        f.Run("structure.addColumn", new JsonObject { ["storeyId"] = f.Storey, ["x"] = 0, ["y"] = 0, ["typeId"] = colType });
        f.Run("structure.addPadFooting", new JsonObject { ["storeyId"] = f.Storey, ["x"] = 0, ["y"] = 0 });
        var beam = (string)f.Run("structure.addBeam", new JsonObject { ["storeyId"] = f.Storey, ["x1"] = 0, ["y1"] = 0, ["x2"] = 3, ["y2"] = 0, ["typeId"] = beamType })!["id"]!;
        f.Run("analysis.defaultCases", []);
        f.Run("analysis.addLineLoad", new JsonObject
        {
            ["storeyId"] = f.Storey, ["a"] = new JsonArray(0, 0), ["b"] = new JsonArray(3, 0), ["z"] = 2.75, ["value"] = 30, ["caseId"] = LoadCaseTests.IdOf(f, "Q-A"),
        });
        var checks = Q(f, "check", new JsonObject { ["id"] = beam })["members"]!.AsArray()[0]!["checks"]!.AsArray().Select(c => c!.AsObject()).ToList();
        var calc = checks.SingleOrDefault(c => (string?)c["key"] == "concrete.deflectionCalc") ?? throw new Exception(string.Join(",", checks.Select(c => c["key"])));
        Assert.False((bool)calc["done"]!);
        Assert.False((bool)calc["ok"]!);
        Assert.Contains("restrained end is not identified", (string?)calc["note"]);
    }

    [Fact]
    public void A_simply_supported_concrete_beam_reports_a_completed_calculated_deflection()
    {
        // A single simply supported beam with strong-axis bending only (pinned ends on two columns, a uniform line load in
        // Q-A): the 7.4.3 row completes and reports w, limit, φ, β, Ec,eff and L under slsq.
        var (f, beam, col) = SimplySupportedBeam();
        JsonObject Member(string id) => Q(f, "check", new JsonObject { ["id"] = id })["members"]!.AsArray()[0]!.AsObject();
        var checks = Member(beam)["checks"]!.AsArray().Select(c => c!.AsObject()).ToList();
        var calc = checks.SingleOrDefault(c => (string?)c["key"] == "concrete.deflectionCalc") ?? throw new Exception(Member(beam).ToJsonString());
        double Num(string name) => calc["values"]!.AsArray().Single(v => (string?)v!["name"] == name)!["value"]!.GetValue<double>();
        Assert.True((bool)calc["done"]!, calc.ToJsonString());
        Assert.Equal("slsq", (string?)calc["combination"]);
        Assert.Equal(24.0, Num("limit"), 3);
        Assert.True(Num("w") > 0);
        Assert.Equal(2.0, Num("φ"), 6);
        Assert.Equal(0.5, Num("β"), 6);
        Assert.True(Num("Ec,eff") > 0);
        Assert.Equal(6.0, Num("L"), 3);
        Assert.Contains("7.4.3", (string?)calc["note"]);
        Assert.Contains("shrinkage curvature (7.4.3(6)) not included", (string?)calc["note"]);
        Assert.True((double)calc["utilisation"]! > 0);
        Assert.Contains(checks, c => (string?)c["key"] == "concrete.deflection" && ((string?)c["clause"])!.Contains("7.4.2"));
        Assert.DoesNotContain(Member(col)["checks"]!.AsArray(), c => (string?)c!["key"] == "concrete.deflectionCalc");
    }

    [Fact]
    public void A_slender_concrete_column_takes_its_creep_from_the_models_quasi_permanent_combination()
    {
        // GitHub #272: a column's nominal curvature takes Kφ = 1 + β φef (5.8.8.3), φef = φ(∞,t0) M0Eqp/M0Ed from the model's slsq
        // combination. The beam's variable load of 400 kN/m (category A) takes each 300 mm column to NEd = 1.5 × 400 × 6/2 = 1800 kN
        // with no permanent load in the model, so every first-order moment (the imperfection's) is in the ratio of the axial forces:
        // the quasi-permanent combination has ψ2 = 0.3 of it, M0Eqp/M0Ed = 0.3/1.5 = 0.2, and φef = 2.0 × 0.2 = 0.4 (the profile's
        // φ(∞,t0)). The column of C25/30, l0 = 0.85 × 2.75 m = 2.3375 m, has λ = 2.3375/(0.3/√12) = 26.99 over λlim = 9.84, and
        // β = 0.35 + 25/200 − 26.99/150 = 0.2951, so Kφ = 1 + 0.2951 × 0.4 = 1.1180 about each axis. The buckling factor 0.85 is
        // given, so the lengths the end restraints would give (5.8.3.2, GitHub #273) do not move λ.
        var (f, _, col) = SimplySupportedBeam(load: 400);
        f.Run("analysis.setDesign", new JsonObject { ["ids"] = new JsonArray(col), ["ky"] = 0.85, ["kz"] = 0.85 });
        var member = Q(f, "check", new JsonObject { ["id"] = col })["members"]!.AsArray()[0]!.AsObject();
        var check = member["checks"]!.AsArray().Select(c => c!.AsObject()).Single(c => (string?)c["key"] == "concrete.column");
        Assert.Equal(1800, FootingValue(check, "NEd"), 6);
        Assert.Equal(26.99, FootingValue(check, "λ (strong)"), 2);
        Assert.Equal(1.1180, FootingValue(check, "Kφ (strong)"), 4);
        Assert.Equal(1.1180, FootingValue(check, "Kφ (weak)"), 4);
        Assert.Contains("φef = φ(∞,t0) M0Eqp/M0Ed = 2 × 0.2 = 0.4", (string?)check["note"]);
    }

    [Fact]
    public void A_flat_slabs_interior_column_gets_a_punching_check()
    {
        var t = AnalysisRunTests.Frame6x4();
        var f = t.F;
        // A 400 × 400 column on its own footing in the middle of the floor: an interior column of the slab, with nothing above it, so
        // the slab hands it the load of its own part of the floor (6.4).
        var type = (string)f.Run("structure.createColumnType", new JsonObject
        {
            ["name"] = "C40x40", ["section"] = new JsonObject { ["kind"] = "rectangle", ["width"] = 0.4, ["depth"] = 0.4 }, ["material"] = AnalysisRunTests.Concrete,
        })!["id"]!;
        f.Run("structure.addColumn", new JsonObject { ["storeyId"] = t.Ground, ["x"] = 3, ["y"] = 2, ["typeId"] = type });
        f.Run("structure.addPadFooting", new JsonObject { ["storeyId"] = t.Ground, ["x"] = 3, ["y"] = 2 });
        f.Run("analysis.addAreaLoad", new JsonObject { ["storeyId"] = t.First, ["points"] = AnalysisRunTests.Rect(0, 0, 6, 4), ["value"] = 5 });
        var slab = Q(f, "check", new JsonObject { ["id"] = t.Slab })["surfaces"]!.AsArray()[0]!.AsObject();
        var lines = slab["checks"]!.AsArray().Select(c => c!.AsObject()).ToList();
        JsonObject punching = lines.Single(c => ((string?)c["name"])?.Contains("C40x40") == true)!;
        Assert.True((bool)punching["done"]!);
        // One column is named after the column's own name, no node id needed to tell it apart.
        Assert.Equal("Punching shear (column C40x40)", (string?)punching["name"]);
        double Val(string name) => punching["values"]!.AsArray().First(v => (string?)v!["name"] == name)!["value"]!.GetValue<double>();
        // The slab's mean effective depth t − cover − bar = 200 − 30 − 16 mm (not the flexural c.Edge, which takes the stirrups out),
        // so its u1 = 2(0.4 + 0.4) + 2π·2·0.154 = 3.535 m; ρl the top bars the design needs at the node (over As,min's 2.054,
        // x's flexure governing). The model has no wall and no bracing, so the lateral stability rests on the slab-and-column
        // frames: 6.4.3's simplified 1.15 may not be used, and with the column's unbalanced moment nought under the symmetric
        // load the general expression gives β = 1.00.
        Assert.Equal(0.154, Val("d"), 4);
        Assert.Equal(3.535, Val("u1"), 3);
        Assert.Equal(1.0, Val("β"), 2);
        Assert.True(Val("MEd") < 1, $"MEd {Val("MEd")} kN·m");
        Assert.InRange(Val("ρl"), 0.12, 2);
        Assert.InRange(Val("VEd"), 20, 400);
        Assert.Contains("by 6.4.3's general expression", (string?)punching["note"]);
        Assert.Contains("no wall or bracing along x or y", (string?)punching["note"]);
        // The slab's mean in-plane stress at the column (6.4.4(1)) is reported, compression positive: a flat slab on its columns
        // develops a small membrane compression there, read from the shells' recovered membrane forces.
        Assert.InRange(Val("σcp"), 0.05, 0.3);
        Assert.Contains("σcp = ", (string?)punching["note"]);
        Assert.Contains("Not checked: column capitals and drop panels, the links as laid", (string?)punching["note"]);
        // The four corner columns of the slab are not checked: the frame's beams run into each of them both ways, so the slab there is
        // a beam-and-slab floor, and the surface's note names them.
        Assert.Contains(slab["notes"]!.AsArray(), n => ((string?)n)!.StartsWith("Punching (6.4) is not checked at 4 columns ("));
        // The one-way shear's note no longer says that punching is not done.
        var shear = lines.Single(c => (string?)c["key"] == "concrete.slabShear");
        Assert.Contains("punching", (string?)shear["note"]);
        Assert.DoesNotContain("not checked", (string?)shear["note"]);
    }

    [Fact]
    public void A_round_column_gets_its_punching_check_with_its_own_loaded_perimeter()
    {
        // 6.4.2(1): a round column's loaded area is its circle, so u0 = πD = π·0.4 = 1.257 m and the control perimeter 2d out is
        // u0 + 4πd = 1.257 + 4π·0.154 = 3.192 m (offsetting a convex loaded area by 2d with rounded corners adds 4πd to its length).
        var (f, slab, _) = FlatSlabWithColumn(0.4, 0.4, 0, "circle");
        var (check, _) = PunchingOf(f, slab);
        Assert.Equal(1.2566, Val(check, "u0"), 3);
        Assert.Equal(3.1918, Val(check, "u1"), 3);
        Assert.Contains("The loaded area is the column's circle of Ø0.4 m: u0 = πD, u1 = u0 + 4πd.", (string?)check["note"]);
        Assert.InRange(Val(check, "VEd"), 20, 400);
        output.WriteLine(check.ToJsonString());
    }

    [Fact]
    public void A_column_of_another_section_is_named_in_the_slabs_notes_not_passed_over()
    {
        // A steel HEA 200 column carrying the floor: an I is neither a rectangle nor a circle, so the check cannot measure its loaded
        // area and leaves it out, naming the column and its section in the slab's notes rather than passing over it in silence.
        var (f, slab, _) = FlatSlabWithColumn();
        var steel = (string)f.Run("structure.createColumnType", new JsonObject { ["name"] = "HEA 200", ["section"] = "HEA 200", ["material"] = "Steel" })!["id"]!;
        f.Run("structure.addColumn", new JsonObject { ["storeyId"] = f.Storey, ["x"] = 1.5, ["y"] = 2, ["typeId"] = steel });
        f.Run("structure.addPadFooting", new JsonObject { ["storeyId"] = f.Storey, ["x"] = 1.5, ["y"] = 2 });
        var s = Q(f, "check", new JsonObject { ["id"] = slab })["surfaces"]!.AsArray()[0]!.AsObject();
        output.WriteLine(s["notes"]!.ToJsonString());
        Assert.Contains(s["notes"]!.AsArray(), n => (string?)n == "Punching (6.4) is not checked at 1 column whose section is neither a rectangle nor a circle (HEA 200 (I)): the loaded area's perimeter u0 and the control perimeter u1 at 2d (6.4.2(1)) are worked out for those two sections only.");
        // The concrete interior column keeps its own check: the note names only the column it passes over.
        var check = s["checks"]!.AsArray().Select(c => c!.AsObject()).Single(c => ((string?)c["name"])?.Contains("C40x40") == true);
        Assert.Equal("Punching shear (column C40x40)", (string?)check["name"]);
    }

    [Fact]
    public void A_column_of_another_section_above_the_slab_adds_its_load_but_not_its_perimeter()
    {
        // Two pieces at one node: a round column below carries the slab and a steel I column above stands on it. The loaded area is
        // the supporting column's (the circle), while both pieces' forces make the difference the slab hands down, so the column
        // above leaves less shear. Neither its section nor its force is passed over.
        JsonObject Model(bool above)
        {
            var t = AnalysisRunTests.Frame6x4(rebar: true);
            var f = t.F;
            var below = (string)f.Run("structure.createColumnType", new JsonObject
            {
                ["name"] = "C40x40", ["section"] = new JsonObject { ["kind"] = "circle", ["width"] = 0.4 }, ["material"] = AnalysisRunTests.Concrete,
            })!["id"]!;
            f.Run("structure.addColumn", new JsonObject { ["storeyId"] = t.Ground, ["x"] = 3, ["y"] = 2, ["typeId"] = below });
            f.Run("structure.addPadFooting", new JsonObject { ["storeyId"] = t.Ground, ["x"] = 3, ["y"] = 2 });
            if (above)
            {
                var up = (string)f.Run("structure.createColumnType", new JsonObject { ["name"] = "HEA 200", ["section"] = "HEA 200", ["material"] = "Steel" })!["id"]!;
                f.Run("structure.addColumn", new JsonObject { ["storeyId"] = t.First, ["x"] = 3, ["y"] = 2, ["typeId"] = up });
            }
            f.Run("analysis.addAreaLoad", new JsonObject { ["storeyId"] = t.First, ["points"] = AnalysisRunTests.Rect(0, 0, 6, 4), ["value"] = 5 });
            return Q(f, "check", new JsonObject { ["id"] = t.Slab })["surfaces"]!.AsArray()[0]!.AsObject();
        }
        JsonObject Only(JsonObject surface) =>
            surface["checks"]!.AsArray().Select(c => c!.AsObject()).Single(c => ((string?)c["name"])?.Contains("C40x40") == true);
        var alone = Only(Model(false));
        var stacked = Only(Model(true));
        output.WriteLine(stacked.ToJsonString());
        // The column above brings its own load to the node, so the slab hands the node less: VEd falls while the perimeter stays the
        // supporting round column's, πD + 4πd and not the two sections' mixed box.
        Assert.True(Val(stacked, "VEd") < Val(alone, "VEd"), $"stacked {Val(stacked, "VEd")} against {Val(alone, "VEd")}");
        Assert.Equal(1.2566, Val(stacked, "u0"), 3);
        Assert.Equal(3.1918, Val(stacked, "u1"), 3);
        Assert.DoesNotContain(Model(true)["notes"]!.AsArray(), n => ((string?)n)!.Contains("neither a rectangle nor a circle"));
    }

    [Fact]
    public void An_edge_column_gets_its_punching_check_on_its_edge_control_perimeter()
    {
        var (f, slab, _) = FlatSlabWithColumn();
        // A 300 × 300 column on the slab's edge a quarter along it: its basic control perimeter at 2d leaves the slab across that
        // one side, so 6.4.2(4) (Figure 6.15) cuts it to the part inside — three faces and two quarter arcs, u1 = c2 + 2c1 + 2πd —
        // and its β is 1.4, Figure 6.21N's simplified value for an edge column (6.4.3(3)). The fixture's four columns at the middle
        // of each edge are edge columns too; the four at the corners have the frame's beams running into them both ways.
        var type = (string)f.Run("structure.createColumnType", new JsonObject
        {
            ["name"] = "CE30x30", ["section"] = new JsonObject { ["kind"] = "rectangle", ["width"] = 0.3, ["depth"] = 0.3 }, ["material"] = AnalysisRunTests.Concrete,
        })!["id"]!;
        // The column's face stands flush with the slab's edge, which the fixture draws half a side outside the column's line, so
        // the whole loaded area is in the slab; a column whose centre stands on the edge is the "across the edge" case below.
        f.Run("structure.addColumn", new JsonObject { ["storeyId"] = f.Storey, ["x"] = 1.5, ["y"] = 0, ["typeId"] = type });
        f.Run("structure.addPadFooting", new JsonObject { ["storeyId"] = f.Storey, ["x"] = 1.5, ["y"] = 0 });
        var (check, s) = PunchingOf(f, slab, "CE30x30");
        output.WriteLine(check.ToJsonString());
        // d = the slab's 200 mm less the project's 30 mm cover and 16 mm bar where no top set reaches this column: 0.154 m.
        Assert.Equal(0.154, Val(check, "d"), 3);
        var d = Val(check, "d");
        // u0 = min(c2 + 2c1, c2 + 3d) = min(0.9, 0.762) m (6.4.5(3)) and u1 = c2 + 2c1 + 2πd = 0.9 + 2π·0.154 = 1.868 m
        // (6.4.2(4), Figure 6.15); an interior column's u1 = 2(c1 + c2) + 4πd = 3.135 m is shown beside it.
        Assert.Equal(0.762, Val(check, "u0"), 3);
        Assert.Equal(0.9 + 2 * Math.PI * d, Val(check, "u1"), 3);
        Assert.Equal(1.2 + 4 * Math.PI * d, Val(check, "u1 (interior)"), 3);
        Assert.Equal(1.4, Val(check, "β"), 3);
        Assert.True(Val(check, "u1") < Val(check, "u1 (interior)"));
        Assert.True(Val(check, "vEd,u0") < Val(check, "vRd,max"));
        Assert.Contains("Figure 6.21N's simplified value for an edge column", (string?)check["note"]);
        Assert.Contains("basic control perimeter u1 = c2 + 2c1 + 2πd", (string?)check["note"]);
        Assert.Contains("6.4.2(4), Figure 6.15", (string?)check["note"]);
        // The fixture's own columns at the middle of each edge have their centres on the edge, so half of each stands outside the
        // slab: they are named with that reason rather than checked on a loaded area the slab does not hold.
        var across = (string)s["notes"]!.AsArray().Single(n => ((string?)n)!.StartsWith("Punching (6.4) is not checked at 4 columns the edge or corner control perimeter"))!;
        Assert.Contains("stands across the slab's edge, so its loaded area is not wholly in the slab", across);
        Assert.DoesNotContain("CE30x30", across);
    }

    [Fact]
    public void A_region_that_omits_a_band_of_the_strips_slab_held_part_is_named()
    {
        // 6.4.4(1)'s strip at an edge column runs past the slab's edge; only the part the slab holds is asked of the set's region.
        // A region whose edge leaves a band of that held part with no bars is named, as one missing a corner is, and a region over
        // the whole slab counts.
        (Fixture F, string Slab, JsonObject Check, JsonObject Surface) Run(JsonArray? region)
        {
            var (f, slab, _) = FlatSlabWithColumn();
            var type = (string)f.Run("structure.createColumnType", new JsonObject
            {
                ["name"] = "CE30x30", ["section"] = new JsonObject { ["kind"] = "rectangle", ["width"] = 0.3, ["depth"] = 0.3 }, ["material"] = AnalysisRunTests.Concrete,
            })!["id"]!;
            f.Run("structure.addColumn", new JsonObject { ["storeyId"] = f.Storey, ["x"] = 1.5, ["y"] = 0, ["typeId"] = type });
            f.Run("structure.addPadFooting", new JsonObject { ["storeyId"] = f.Storey, ["x"] = 1.5, ["y"] = 0 });
            var a = new JsonObject { ["host"] = slab, ["layer"] = "T1", ["angle"] = 0, ["diameter"] = 0.016, ["step"] = 0.15 };
            if (region != null) a["region"] = region;
            f.Run("rebar.addSet", a);
            var (check, surface) = PunchingOf(f, slab, "CE30x30");
            return (f, slab, check, surface);
        }
        var (_, _, plain, _) = Run(null);
        // The strip reaches 3d = 0.462 m past the 0.3 m column: y from -0.612 m to 0.612 m, of which the slab holds -0.15 m up.
        // The region's bottom at -0.05 m leaves the band between -0.15 m and -0.05 m empty, though it holds every corner the
        // strip has inside the slab.
        var (_, _, band, surfaceBand) = Run(AnalysisRunTests.Rect(0.5, -0.05, 2.5, 1.0));
        Assert.Contains(surfaceBand["notes"]!.AsArray(), n => ((string?)n)!.Contains("does not cover the column's strip") && ((string?)n)!.Contains("CE30x30"));
        Assert.Equal(Val(band, "ρl (required steel)"), Val(band, "ρl"), 4);
        Assert.True(Val(plain, "ρl") > Val(band, "ρl"));
        Assert.Contains("no rebar set reaches the column", (string?)band["note"]);
        // A region over the whole slab holds all the strip the slab holds and is counted, as a set with no region is.
        var (_, _, whole, surfaceWhole) = Run(AnalysisRunTests.Rect(-0.15, -0.15, 6.15, 4.15));
        Assert.DoesNotContain(surfaceWhole["notes"]!.AsArray(), n => ((string?)n)!.Contains("does not cover the column's strip") && ((string?)n)!.Contains("CE30x30"));
        Assert.Equal(Val(plain, "ρl"), Val(whole, "ρl"), 4);
    }

    [Fact]
    public void An_edge_columns_link_layout_is_checked_against_the_sides_it_does_not_open_onto()
    {
        // The outermost ring stands its Last beyond the column's face and must fit in the slab — but the free edge the column
        // opens onto is where the layout is drawn to stop, so a flush edge column whose links fit inward is verified, not warned of.
        var t = AnalysisRunTests.Frame6x4(rebar: true);
        var f = t.F;
        var type = (string)f.Run("structure.createColumnType", new JsonObject
        {
            ["name"] = "CE30x30", ["section"] = new JsonObject { ["kind"] = "rectangle", ["width"] = 0.3, ["depth"] = 0.3 }, ["material"] = AnalysisRunTests.Concrete,
        })!["id"]!;
        f.Run("structure.addColumn", new JsonObject { ["storeyId"] = t.Ground, ["x"] = 1.5, ["y"] = 0, ["typeId"] = type });
        f.Run("structure.addPadFooting", new JsonObject { ["storeyId"] = t.Ground, ["x"] = 1.5, ["y"] = 0 });
        f.Run("analysis.addAreaLoad", new JsonObject { ["storeyId"] = t.First, ["points"] = AnalysisRunTests.Rect(0, 0, 6, 4), ["value"] = 15 });
        var (check, _) = PunchingOf(f, t.Slab, "CE30x30");
        var note = (string?)check["note"];
        Assert.Contains("Punching shear reinforcement is required", note);
        Assert.True(Val(check, "outermost") > 0, $"outermost {Val(check, "outermost")} m");
        // The ring stands past the free edge it opens onto and no warning says it does not fit: the sides asked are the ones it
        // does not open onto. The check is not verified because 6.4.3(3)'s conditions for the simplified β fail here (the spans
        // either side differ), and 6.4.3(4)-(5)'s general expressions for an edge column are not worked out.
        Assert.DoesNotContain("does not fit", note);
        Assert.Contains("so the check is not verified here", note);
        Assert.False((bool)check["done"]!);
    }

    [Fact]
    public void A_column_whose_control_perimeter_is_cut_at_a_reentrant_corner_is_named()
    {
        // 6.4.2(4) Figure 6.15 gives the control perimeter of a column at a slab's own corner, where the perimeter at 2d
        // is cut by two sides meeting there. A notch in the slab's outline cuts it at a re-entrant corner instead, where the slab
        // wraps round the column on three sides: the corner formula's single quarter arc does not describe that cut, so the column
        // is named in the slab's notes rather than read on the full interior perimeter as if nothing cut it.
        var t = AnalysisRunTests.Frame6x4(rebar: false);
        var f = t.F;
        f.Run("element.delete", new JsonObject { ["ids"] = new JsonArray(t.Slab) });
        var slabType = (string)f.Run("architecture.createSlabType", new JsonObject
        {
            ["name"] = "Floor 20 notch", ["layers"] = new JsonArray(new JsonObject { ["material"] = AnalysisRunTests.Concrete, ["thickness"] = 0.2, ["core"] = true }),
        })!["id"]!;
        // A rectangular notch 1.20 m wide, 2.15 m deep, cut into the top edge between the corner columns.
        var pts = new JsonArray(
            new JsonArray(-0.15, -0.15), new JsonArray(6.15, -0.15), new JsonArray(6.15, 4.15), new JsonArray(3.6, 4.15),
            new JsonArray(3.6, 2.0), new JsonArray(2.4, 2.0), new JsonArray(2.4, 4.15), new JsonArray(-0.15, 4.15));
        var slab = (string)f.Run("architecture.addSlab", new JsonObject { ["storeyId"] = t.First, ["points"] = pts, ["typeId"] = slabType })!["id"]!;
        var type = (string)f.Run("structure.createColumnType", new JsonObject
        {
            ["name"] = "CC100x100", ["section"] = new JsonObject { ["kind"] = "rectangle", ["width"] = 1.0, ["depth"] = 1.0 }, ["material"] = AnalysisRunTests.Concrete,
        })!["id"]!;
        // A 1 m square column 0.60 m in from each side of the notch, 0.10 m short of its re-entrant corner at (2.40, 2.00): the
        // distance to the vertex is 0.141 m, inside the 2d = 0.308 m rounded offset, while its whole footprint is in the slab.
        f.Run("structure.addColumn", new JsonObject { ["storeyId"] = t.Ground, ["x"] = 1.8, ["y"] = 1.4, ["typeId"] = type });
        f.Run("structure.addPadFooting", new JsonObject { ["storeyId"] = t.Ground, ["x"] = 1.8, ["y"] = 1.4 });
        var surface = Q(f, "check", new JsonObject { ["id"] = slab })["surfaces"]!.AsArray()[0]!.AsObject();
        var notes = surface["notes"]!.AsArray().Select(n => (string)n!).ToList();
        Assert.Contains(notes, n => n.Contains("CC100x100") && n.Contains("the control perimeter is cut at a re-entrant corner of the slab, which Figure 6.15 does not cover"));
        Assert.DoesNotContain(surface["checks"]!.AsArray(), c => ((string?)c!["key"])?.StartsWith("concrete.punching") == true);
    }

    [Fact]
    public void A_chamfered_slabs_side_is_asked_against_the_rounded_ring_the_links_make()
    {
        // The outermost link ring is the column's rounded offset by Last, so toward a side at 45° it reaches the column's half
        // extent there plus Last, not a square offset's corner (√2 Last). A 0.3 m square column flush with the bottom edge of a
        // slab chamfered at 45° near its corner stands 1.011 m from the chamfer: a ring of Last between 0.57 m and 0.80 m clears
        // it, and the check reports no layout that does not fit.
        var t = AnalysisRunTests.Frame6x4(rebar: true);
        var f = t.F;
        f.Run("element.delete", new JsonObject { ["ids"] = new JsonArray(t.Slab) });
        var slabType = (string)f.Run("architecture.createSlabType", new JsonObject
        {
            ["name"] = "Floor 20 chamfer", ["layers"] = new JsonArray(new JsonObject { ["material"] = AnalysisRunTests.Concrete, ["thickness"] = 0.2, ["core"] = true }),
        })!["id"]!;
        var pts = new JsonArray(
            new JsonArray(-0.15, 0), new JsonArray(5, 0), new JsonArray(6, 1), new JsonArray(6, 4.15), new JsonArray(-0.15, 4.15));
        var slab = (string)f.Run("architecture.addSlab", new JsonObject { ["storeyId"] = t.First, ["points"] = pts, ["typeId"] = slabType })!["id"]!;
        var type = (string)f.Run("structure.createColumnType", new JsonObject
        {
            ["name"] = "CE30x30", ["section"] = new JsonObject { ["kind"] = "rectangle", ["width"] = 0.3, ["depth"] = 0.3 }, ["material"] = AnalysisRunTests.Concrete,
        })!["id"]!;
        f.Run("structure.addColumn", new JsonObject { ["storeyId"] = t.Ground, ["x"] = 4, ["y"] = 0.15, ["typeId"] = type });
        f.Run("structure.addPadFooting", new JsonObject { ["storeyId"] = t.Ground, ["x"] = 4, ["y"] = 0.15 });
        f.Run("analysis.addAreaLoad", new JsonObject { ["storeyId"] = t.First, ["points"] = AnalysisRunTests.Rect(0, 0, 6, 4), ["value"] = 8.2 });
        var (check, _) = PunchingOf(f, slab, "CE30x30");
        output.WriteLine(check.ToJsonString());
        var note = (string?)check["note"];
        Assert.Contains("Punching shear reinforcement is required", note);
        // Between (1.011 - 0.212)/√2 = 0.565 m and 1.011 - 0.212 = 0.799 m: the square offset's corner reaches past the
        // chamfer while the rounded ring stops short of it.
        Assert.InRange(Val(check, "outermost"), 0.565, 0.799);
        Assert.DoesNotContain("does not fit", note);
    }

    [Fact]
    public void A_corner_column_gets_its_punching_check_on_the_quarter_perimeter()
    {
        var t = AnalysisRunTests.Frame6x4(rebar: true);
        var f = t.F;
        // The frame's beams are taken away, so the slab bears on its four columns alone: each stands at a corner of the slab with
        // its two faces on the slab's edges, and 6.4.2(4) (Figure 6.15) cuts the control perimeter to two faces and one quarter arc.
        f.Run("element.delete", new JsonObject { ["ids"] = new JsonArray(t.Beams.Select(b => (JsonNode)b!).ToArray()) });
        f.Run("analysis.addAreaLoad", new JsonObject { ["storeyId"] = t.First, ["points"] = AnalysisRunTests.Rect(0, 0, 6, 4), ["value"] = 5 });
        var s = Q(f, "check", new JsonObject { ["id"] = t.Slab })["surfaces"]!.AsArray()[0]!.AsObject();
        var punches = s["checks"]!.AsArray().Select(c => c!.AsObject())
            .Where(c => ((string?)c["name"])?.Contains("C30x30") == true).ToList();
        Assert.Equal(4, punches.Count);
        var check = punches[0];
        var d = Val(check, "d");
        // u0 = min(c1 + c2, 3d) = min(0.6, 0.462) m (6.4.5(3)) and u1 = c1 + c2 + πd = 0.6 + π·0.154 = 1.084 m
        // (6.4.2(4), Figure 6.15).
        Assert.Equal(0.462, Val(check, "u0"), 3);
        Assert.Equal(0.6 + Math.PI * d, Val(check, "u1"), 3);
        Assert.Equal(1.5, Val(check, "β"), 3);
        Assert.Contains("Figure 6.21N's simplified value for a corner column", (string?)check["note"]);
        Assert.Contains("basic control perimeter u1 = c1 + c2 + πd", (string?)check["note"]);
        Assert.DoesNotContain(s["notes"]!.AsArray(), n => ((string?)n)!.Contains("edge or corner control perimeter of 6.4.2(4)"));
    }

    [Fact]
    public void A_column_whose_faces_do_not_run_along_the_slabs_edge_is_named_not_guessed()
    {
        var (f, slab, _) = FlatSlabWithColumn();
        // The same column turned 45° on the slab's edge: the faces of Figure 6.15 are no longer the ones the edge cuts, and u0's
        // face lengths of 6.4.5(3) have nothing to be measured along, so the column is named in the surface's notes instead.
        var type = (string)f.Run("structure.createColumnType", new JsonObject
        {
            ["name"] = "CS30x30", ["section"] = new JsonObject { ["kind"] = "rectangle", ["width"] = 0.3, ["depth"] = 0.3 }, ["material"] = AnalysisRunTests.Concrete,
        })!["id"]!;
        f.Run("structure.addColumn", new JsonObject { ["storeyId"] = f.Storey, ["x"] = 1.5, ["y"] = 0, ["typeId"] = type, ["rotation"] = 45 });
        f.Run("structure.addPadFooting", new JsonObject { ["storeyId"] = f.Storey, ["x"] = 1.5, ["y"] = 0 });
        var s = Q(f, "check", new JsonObject { ["id"] = slab })["surfaces"]!.AsArray()[0]!.AsObject();
        output.WriteLine(s["notes"]!.ToJsonString());
        var note = (string)s["notes"]!.AsArray().Single(n => ((string?)n)!.Contains("does not reach"))!;
        Assert.Contains("CS30x30 (its sides do not run along the slab's edge, so the face perimeters of 6.4.2(4) (Figure 6.15) are not worked out)", note);
    }

    [Fact]
    public void A_column_whose_control_perimeter_an_opening_shortens_is_named_in_the_slabs_notes()
    {
        var (f, slab, _) = FlatSlabWithColumn();
        // A 600 × 400 floor opening 0.3 m from the column's axis: its edge comes inside the control perimeter at 2d (Figure 6.19),
        // which this check does not work out, so the column is named instead of checked against a perimeter the opening cuts.
        f.Run("architecture.addSlabOpening", new JsonObject { ["slabId"] = slab, ["points"] = AnalysisRunTests.Rect(3.3, 1.8, 3.9, 2.2) });
        var s = Q(f, "check", new JsonObject { ["id"] = slab })["surfaces"]!.AsArray()[0]!.AsObject();
        output.WriteLine(s["notes"]!.ToJsonString());
        Assert.DoesNotContain(s["checks"]!.AsArray(), c => ((string?)c!["name"])?.Contains("C40x40") == true);
        Assert.Contains(s["notes"]!.AsArray(), n => (string?)n == "Punching (6.4) is not checked at 1 column (C40x40): an opening in the slab comes within 2d of it, so its control perimeter is shortened (6.4.2(1), Figure 6.19), which this check does not work out.");
    }

    [Fact]
    public void A_loaded_interior_column_gets_its_punching_links_and_the_slabs_ties()
    {
        // The same flat slab, loaded until vEd at u1 passes vRd,c: 6.4.5 then designs the links and 9.4.3 places them, which the
        // check gives as values (uout, fywd,ef, sr, Asw, Asw,min, the perimeters and where the outermost one stands) and as a note.
        var t = AnalysisRunTests.Frame6x4(rebar: true);
        var f = t.F;
        var type = (string)f.Run("structure.createColumnType", new JsonObject
        {
            ["name"] = "C40x40", ["section"] = new JsonObject { ["kind"] = "rectangle", ["width"] = 0.4, ["depth"] = 0.4 }, ["material"] = AnalysisRunTests.Concrete,
        })!["id"]!;
        f.Run("structure.addColumn", new JsonObject { ["storeyId"] = t.Ground, ["x"] = 3, ["y"] = 2, ["typeId"] = type });
        f.Run("structure.addPadFooting", new JsonObject { ["storeyId"] = t.Ground, ["x"] = 3, ["y"] = 2 });
        f.Run("analysis.addAreaLoad", new JsonObject { ["storeyId"] = t.First, ["points"] = AnalysisRunTests.Rect(0, 0, 6, 4), ["value"] = 15 });
        var (check, surface) = PunchingOf(f, t.Slab);
        var note = (string?)check["note"];
        Assert.Contains("Punching shear reinforcement is required", note);
        Assert.Contains("perimeters of vertical links", note);
        Assert.Contains("kd inside uout", note);
        Assert.True((bool)check["done"]!);
        Assert.True((bool)check["ok"]!);
        // The column is 400 × 400 and the slab 200 mm thick with the project's 30 mm cover and Ø16: d = 0.154 m, u0 = 1.6 m and
        // u1 = 1.6 + 4π·0.154 = 3.535 m, whatever the load.
        Assert.Equal(0.154, Val(check, "d"), 4);
        Assert.Equal(1.6, Val(check, "u0"), 6);
        Assert.Equal(3.535, Val(check, "u1"), 3);
        // vEd at u1 is over vRd,c, and the design's own resistance comes back as that stress (6.52); the links carry what the
        // concrete does not, so the utilisation is the concrete's own, vEd at u0 over vRd,max.
        Assert.True(Val(check, "vEd,u1") > Val(check, "vRd,c"));
        Assert.Equal(1, Val(check, "vRd,cs") / Val(check, "vEd,u1"), 6);
        Assert.Equal(Val(check, "vEd,u0") / Val(check, "vRd,max"), (double)check["utilisation"]!, 4);
        Assert.True((double)check["utilisation"]! < 1);
        // uout = β VEd/(vRd,c d) (6.4.5(4)); the outermost perimeter stands kd = 1.5 d inside it, the first d/2 from the face, and
        // the radial spacing is the even one that gets there in whole steps, never over 0.75 d = 0.1155 m (9.4.3(1)).
        Assert.Equal(Val(check, "β") * Val(check, "VEd") / (Val(check, "vRd,c") * Val(check, "d")), Val(check, "uout"), 2);
        Assert.Equal((Val(check, "uout") - Val(check, "u0")) / (2 * Math.PI) - 1.5 * Val(check, "d"), Val(check, "outermost"), 2);
        Assert.InRange(Val(check, "sr"), 1e-6, 0.75 * 0.154);
        Assert.True(Val(check, "perimeters") >= 2);
        // The perimeters are spread evenly from d/2 to the outermost one: its spacing times the steps between them is that distance,
        // and the first stands at d/2 from the column's face (9.4.3(4)).
        Assert.InRange((Val(check, "perimeters") - 1) * Val(check, "sr") / (Val(check, "outermost") - 0.5 * Val(check, "d")), 0.99, 1.01);
        // fywd,ef = 250 + 0.25·154 = 288.5 MPa, under fyd = 434.8, and one leg's least area is 9.4.3(2)'s
        // 0.08 √25/500 · sr · 1.5 d / 1.5 (eq. 9.11 for vertical legs) at the spacing the check gives, in cm² as the check shows it.
        Assert.Equal(288.5, Val(check, "fywd,ef"), 6);
        Assert.InRange(Val(check, "Asw,min") / (1e4 * 0.0008 * Val(check, "sr") * 1.5 * 0.154 / 1.5), 0.999, 1.001);
        Assert.Contains("no bottom rebar set reaches the column", note);
        // The internal tie of 9.10.2.3: 20 kN/m in each direction at each floor, in the bottom steel the design needs here, at its
        // characteristic strength (9.10.1(4)).
        var ties = surface["checks"]!.AsArray().Select(c => c!.AsObject()).Single(c => (string?)c["key"] == "concrete.ties");
        Assert.True((bool)ties["ok"]!);
        Assert.Equal(20, Val(ties, "Ftie,int"), 6);
        Assert.Equal(500, Val(ties, "fyk"), 6);
        Assert.Equal(20 / (Math.Min(Val(ties, "asx bottom"), Val(ties, "asy bottom")) * 1e-4 * 500e3), (double)ties["utilisation"]!, 4);
        Assert.Contains("9.10.2.3", (string?)ties["note"]);
    }

    [Fact]
    public void The_simplified_beta_is_kept_where_six_four_three_conditions_hold()
    {
        // 6.4.3 keeps the simplified moment-transfer factor of Figure 6.21N only where the lateral stability does not depend on
        // frame action between the slabs and the columns, and the adjacent spans do not differ by more than 25%. Here a wall works
        // along x and another along y (clear of the slab, each on its strip footing), and the middle column stands half way between
        // the slab's corner columns (3.00 m and 3.00 m one way, 2.00 m and 2.00 m the other).
        var (f, slab, _) = FlatSlabWithColumn();
        var wt = (string)f.Run("architecture.createWallType", new JsonObject
        {
            ["name"] = "C25 200", ["layers"] = new JsonArray(new JsonObject { ["material"] = AnalysisRunTests.Concrete, ["thickness"] = 0.2, ["core"] = true }),
        })!["id"]!;
        f.Wall(10, 0, 12, 0, wt, height: 3);
        f.Wall(10, 0, 10, 2, wt, height: 3);
        f.Run("structure.addStripFooting", new JsonObject { ["storeyId"] = f.Storey, ["x1"] = 10, ["y1"] = 0, ["x2"] = 12, ["y2"] = 0 });
        f.Run("structure.addStripFooting", new JsonObject { ["storeyId"] = f.Storey, ["x1"] = 10, ["y1"] = 0, ["x2"] = 10, ["y2"] = 2 });
        var (check, _) = PunchingOf(f, slab);
        Assert.Equal(1.15, Val(check, "β"), 6);
        Assert.Contains("β = 1.15, the simplified interior column (Figure 6.21N), its 6.4.3 conditions met", (string?)check["note"]);
        Assert.Contains("the adjacent spans are within 25% either way and a wall or bracing works along both plan directions", (string?)check["note"]);
        // The moment is not read with the simplified value, so the check does not show one.
        Assert.DoesNotContain(check["values"]!.AsArray(), v => (string?)v!["name"] == "MEd");

        // The same braced model with the column nearer one side of its slab: the spans along x differ by 100%, so the simplified
        // value may not be used and the check says which condition failed and by how much.
        var (f2, slab2, _) = FlatSlabWithColumn(x: 2);
        var walls = (string)f2.Run("architecture.createWallType", new JsonObject
        {
            ["name"] = "C25 200", ["layers"] = new JsonArray(new JsonObject { ["material"] = AnalysisRunTests.Concrete, ["thickness"] = 0.2, ["core"] = true }),
        })!["id"]!;
        f2.Wall(10, 0, 12, 0, walls, height: 3);
        f2.Wall(10, 0, 10, 2, walls, height: 3);
        f2.Run("structure.addStripFooting", new JsonObject { ["storeyId"] = f2.Storey, ["x1"] = 10, ["y1"] = 0, ["x2"] = 12, ["y2"] = 0 });
        f2.Run("structure.addStripFooting", new JsonObject { ["storeyId"] = f2.Storey, ["x1"] = 10, ["y1"] = 0, ["x2"] = 10, ["y2"] = 2 });
        var (off, _) = PunchingOf(f2, slab2);
        Assert.Contains("the adjacent spans differ by more than 25% along x (2.00 m and 4.00 m)", (string?)off["note"]);
        Assert.DoesNotContain("along y", (string?)off["note"]);
        // The general expression takes a small unbalanced moment to a β just over 1, below the simplified 1.15: what the moment gives.
        Assert.NotEqual(1.15, Val(off, "β"), 6);
        Assert.Contains("by 6.4.3's general expression", (string?)off["note"]);
        Assert.Contains(off["values"]!.AsArray(), v => (string?)v!["name"] == "MEd");

        // A column standing 0.10 m to the side of the middle column, but 1.80 m off its line, is another line's column: the spans
        // on the middle column's own line stay 3.00 m and 3.00 m, so the simplified value still holds (6.4.3 counts the adjacent
        // spans of the column, and a column across the slab's width is not one of them).
        var (f3, slab3, _) = FlatSlabWithColumn(offLine: 0.1);
        var wt3 = (string)f3.Run("architecture.createWallType", new JsonObject
        {
            ["name"] = "C25 200", ["layers"] = new JsonArray(new JsonObject { ["material"] = AnalysisRunTests.Concrete, ["thickness"] = 0.2, ["core"] = true }),
        })!["id"]!;
        f3.Wall(10, 0, 12, 0, wt3, height: 3);
        f3.Wall(10, 0, 10, 2, wt3, height: 3);
        f3.Run("structure.addStripFooting", new JsonObject { ["storeyId"] = f3.Storey, ["x1"] = 10, ["y1"] = 0, ["x2"] = 12, ["y2"] = 0 });
        f3.Run("structure.addStripFooting", new JsonObject { ["storeyId"] = f3.Storey, ["x1"] = 10, ["y1"] = 0, ["x2"] = 10, ["y2"] = 2 });
        var (lined, _) = PunchingOf(f3, slab3);
        Assert.Equal(1.15, Val(lined, "β"), 6);
        Assert.Contains("the adjacent spans are within 25% either way", (string?)lined["note"]);
    }

    [Fact]
    public void The_general_beta_comes_from_the_columns_unbalanced_moment()
    {
        // 6.4.3's general expression, β = 1 + k (MEd/VEd)(u1/W1): with the column off the middle of its slab the spans differ, so
        // the moment is read. k = 0.60 for a square column (c1/c2 = 1, Table 6.1) and W1 = c1²/2 + c1c2 + 4c2d + 16d² + 2πdc1
        // for 0.4 m and d 0.154 m: 0.08 + 0.16 + 0.2464 + 0.379456 + 0.387044 = 1.252900 m², u1 = 3.535221 m.
        var (f, slab, _) = FlatSlabWithColumn(x: 2);
        var (check, _) = PunchingOf(f, slab);
        var (med, ved, beta, u1) = (Val(check, "MEd"), Val(check, "VEd"), Val(check, "β"), Val(check, "u1"));
        output.WriteLine((string?)check["note"]);
        Assert.Equal(3.5352, u1, 4);
        Assert.True(med > 1, $"MEd {med} kN·m");
        Assert.Equal(0.6, ConcreteDesign.MomentK(0.4, 0.4), 6);
        Assert.Equal(1 + 0.6 * med / ved * u1 / 1.252900, beta, 2);
        // The check shows the moment that set β, and names it in the note beside the reaction.
        Assert.Contains($"(MEd {med:0.#} kN·m, VEd {ved:0.#} kN)", (string?)check["note"]);
    }

    /// <summary>
    /// The two column pieces that meet at the plan point (x, y) of <see cref="FlatSlabWithColumn"/> with a column above, as the joint's
    /// ends in the sign the slab's reaction takes: the piece below hands the slab its compression (at its far end, −1), the one above
    /// takes it up (at its start, +1).
    /// </summary>
    static (int Below, AnalysisRun.JointEnd[] Ends) ColumnJoint(AnalysisRun a, double x, double y)
    {
        var sp = a.Problem;
        var pieces = Enumerable.Range(0, Math.Min(sp.Frames.Count, sp.Members.Count))
            .Where(k => sp.Frames[k].Source.Kind == "column" && Math.Abs(sp.Frames[k].I.At.X - x) < 1e-6 && Math.Abs(sp.Frames[k].I.At.Y - y) < 1e-6)
            .OrderBy(k => sp.Frames[k].I.At.Z).ToList();
        Assert.Equal(2, pieces.Count);
        return (pieces[0], [new AnalysisRun.JointEnd(pieces[0], 1, -1), new AnalysisRun.JointEnd(pieces[1], 0, 1)]);
    }

    static void SeismicOfTheFlatSlab(Fixture f) => f.Run("analysis.setSeismic", new JsonObject { ["ag"] = 0.30, ["tc"] = 0.7, ["q"] = 1 });

    [Theory]
    [InlineData(0)]
    [InlineData(45)]
    public void A_seismic_bounds_joint_action_is_summed_mode_by_mode_before_the_modes_are_combined(double rotation)
    {
        // A section's AEd is a magnitude with no sign, so the column pieces' AEd summed at a joint cancelled what
        // the modes add, and a transfer carried by the earthquake alone read as nought. The bar's own two ends are the case statics
        // solves in closed form: with no load between them each mode's end moments differ by the shear times the length
        // (M(L) − M(0) = V L), so the combined difference is L times the combined shear, whatever the modes' signs. A column turned
        // 45° has its axes 2 and 3 between the plan axes, where a moment combined on the plan axes first, its sign gone, would be
        // projected back wrong.
        var (f, _, _) = FlatSlabWithColumn(x: 2, rotation: rotation, above: true);
        SeismicOfTheFlatSlab(f);
        var a = AnalysisRun.For(f.Session.Reader);
        var (below, _) = ColumnJoint(a, 2, 2);
        var bar = a.Problem.Members[below];
        // A vertical column's axes 2 and 3 lie in plan, turned by the column's rotation (at 0° axis 2 along y, axis 3 along −x): its
        // My is the moment about axis 2 and its Mz the one about axis 3.
        var turn = rotation * Math.PI / 180;
        Assert.Equal(Math.Cos(turn), bar.Ey.Y, 9);
        Assert.Equal(-Math.Cos(turn), bar.Ez.X, 9);
        var joint = a.JointActions([new AnalysisRun.JointEnd(below, 0, 1), new AnalysisRun.JointEnd(below, 1, -1)], below);
        var forces = a.MemberForces(below);
        Assert.Equal(forces.Count, joint.Count);
        var (up, down) = (forces.FindIndex(x => x.Key == "seismic/+"), forces.FindIndex(x => x.Key == "seismic/-"));
        Assert.InRange(up, 0, forces.Count);
        Assert.InRange(down, 0, forces.Count);
        // A bound is the gravity part plus or minus AEd, so half the two bounds' difference is AEd.
        double Aed(Func<AnalysisRun.JointAction, double> q) => (q(joint[up]) - q(joint[down])) / 2;
        double Shear(Func<Section, double> q) => (q(forces[up].Sections[0]) - q(forces[down].Sections[0])) / 2;
        Assert.True(Shear(s => s.Vy) > 1 && Shear(s => s.Vz) > 1, "the column takes the earthquake's shear both ways");
        Assert.Equal(bar.L * Shear(s => s.Vz), Aed(j => j.M2), 6);
        Assert.Equal(bar.L * Shear(s => s.Vy), Aed(j => j.M3), 6);
        // The gravity part is the plain sum of the ends' section forces on the bar's own axes: a combination without the earthquake
        // reads exactly that, and the two bounds' mean does.
        for (var i = 0; i < forces.Count; i++)
        {
            var (s0, s1) = (forces[i].Sections[0], forces[i].Sections[^1]);
            if (forces[i].Seismic) continue;
            Assert.Equal(s0.N - s1.N, joint[i].N, 6);
            Assert.Equal(s0.My - s1.My, joint[i].M2, 6);
            Assert.Equal(s0.Mz - s1.Mz, joint[i].M3, 6);
        }
        var (plus0, plus1, minus0, minus1) = (forces[up].Sections[0], forces[up].Sections[^1], forces[down].Sections[0], forces[down].Sections[^1]);
        Assert.Equal(((plus0.N - plus1.N) + (minus0.N - minus1.N)) / 2, (joint[up].N + joint[down].N) / 2, 6);
        Assert.Equal(((plus0.My - plus1.My) + (minus0.My - minus1.My)) / 2, (joint[up].M2 + joint[down].M2) / 2, 6);
        Assert.Equal(((plus0.Mz - plus1.Mz) + (minus0.Mz - minus1.Mz)) / 2, (joint[up].M3 + joint[down].M3) / 2, 6);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(45)]
    public void The_punching_check_reads_the_transfer_a_seismic_bound_hands_the_column(double rotation)
    {
        // With a column above and a column below the slab, the earthquake's moment at the joint is read whole.
        // The slab's gravity moment at the off-centre column is small (7 kN·m), so β is the earthquake's.
        var (f, slab, _) = FlatSlabWithColumn(x: 2, rotation: rotation, above: true);
        SeismicOfTheFlatSlab(f);
        var (check, _) = PunchingOf(f, slab);
        var combination = (string)check["combination"]!;
        Assert.StartsWith("seismic/", combination);
        var a = AnalysisRun.For(f.Session.Reader);
        var (below, ends) = ColumnJoint(a, 2, 2);
        var joint = a.JointActions(ends, below)[a.MemberForces(below).FindIndex(x => x.Key == combination)];
        // 6.4.3 takes the larger β of the two axes; the column is square, so the larger moment sets it.
        Assert.Equal(joint.N, Val(check, "VEd"), 3);
        Assert.Equal(Math.Max(Math.Abs(joint.M2), Math.Abs(joint.M3)), Val(check, "MEd"), 3);
        Assert.Equal(1 + 0.6 * Val(check, "MEd") / Val(check, "VEd") * Val(check, "u1") / 1.252900, Val(check, "β"), 2);
        Assert.Contains($"(MEd {Val(check, "MEd"):0.#} kN·m, VEd {Val(check, "VEd"):0.#} kN)", (string?)check["note"]);
    }

    [Fact]
    public void A_columns_capital_and_drop_panel_are_left_out_of_its_punching_check()
    {
        // The check reads the column's shaft section and the slab's thickness only (6.4.2(8)-(10) for heads and drops is a separate
        // matter), so a column whose type carries a capital and a drop panel still gets the shaft's u1 and d, and its note says so.
        var t = AnalysisRunTests.Frame6x4();
        var f = t.F;
        var type = (string)f.Run("structure.createColumnType", new JsonObject
        {
            ["name"] = "C40x40", ["section"] = new JsonObject { ["kind"] = "rectangle", ["width"] = 0.4, ["depth"] = 0.4 }, ["material"] = AnalysisRunTests.Concrete,
            ["capital"] = new JsonObject { ["shape"] = "stepped", ["length"] = 0.8, ["width"] = 0.8, ["height"] = 0.2 },
            ["dropPanel"] = new JsonObject { ["length"] = 1.0, ["width"] = 1.0, ["thickness"] = 0.1 },
        })!["id"]!;
        f.Run("structure.addColumn", new JsonObject { ["storeyId"] = t.Ground, ["x"] = 3, ["y"] = 2, ["typeId"] = type });
        f.Run("structure.addPadFooting", new JsonObject { ["storeyId"] = t.Ground, ["x"] = 3, ["y"] = 2 });
        f.Run("analysis.addAreaLoad", new JsonObject { ["storeyId"] = t.First, ["points"] = AnalysisRunTests.Rect(0, 0, 6, 4), ["value"] = 5 });
        var (check, _) = PunchingOf(f, t.Slab);
        // u1 = 2(0.4 + 0.4) + 2π·2·0.154 = 3.535 m and d = 200 − 30 − 16 mm: the shaft's, not the capital's top or the drop's depth.
        Assert.Equal(0.154, Val(check, "d"), 4);
        Assert.Equal(3.535, Val(check, "u1"), 3);
        Assert.Contains("column capitals and drop panels", (string?)check["note"]);
    }

    [Fact]
    public void A_slab_whose_punching_resistance_floors_at_zero_serialises_its_checks_finite()
    {
        // A slab in net tension can floor its punching resistance at zero (6.4.4(1)), so its utilisation reads infinite (VEd/0).
        // The checks JSON writes the surface's utilisation and its governing check through the 999 sentinel (as Check.ToJson
        // does), never ∞, because the JSON encoder refuses non-finite numbers.
        var run = new DesignRun { Run = null! };
        run.Surfaces.Add(new SurfaceDesign("slab", "slab", "Slab", "slab", "concrete", null, [], [[], [], [], []], [
            new Check("concrete.punching:1", "Punching shear (column C40x40)", "EN 1992-1-1 6.4", double.PositiveInfinity, [new("VEd", 100, "kN")]),
        ], []));
        var surface = run.ChecksJson(null, null)["surfaces"]!.AsArray()[0]!.AsObject();
        Assert.Equal(999, (double)surface["utilisation"]!);
        Assert.Equal(999, (double)surface["governing"]!["utilisation"]!);
        Assert.False((bool)surface["ok"]!);
        var detail = run.CheckJson("slab")["surfaces"]!.AsArray()[0]!.AsObject();
        Assert.Equal(999, (double)detail["utilisation"]!);
        Assert.Equal(999, (double)detail["governing"]!["utilisation"]!);
    }

    /// <summary>
    /// The 6 × 4 m floor with a 400 × 400 column in its middle on its own footing (a flat slab's interior column, 6.4), with the
    /// rebar module beside the analysis so a test can lay sets on the slab. Four more columns stand at the slab's edges, the pair
    /// on the middle column's own lines each way (6.4.3's adjacent spans are the spans on the column's line); being at the edge they
    /// are left out of the punching check, so the slab still answers with the one interior column's.
    /// </summary>
    internal static (Fixture F, string Slab, string Beam) FlatSlabWithColumn(double width = 0.4, double depth = 0.4, double rotation = 0, string kind = "rectangle", double x = 3, double? offLine = null, bool above = false, double slabThickness = 0.2)
    {
        var t = AnalysisRunTests.Frame6x4(rebar: true, slabThickness: slabThickness);
        var f = t.F;
        var type = (string)f.Run("structure.createColumnType", new JsonObject
        {
            ["name"] = "C40x40", ["section"] = new JsonObject { ["kind"] = kind, ["width"] = width, ["depth"] = depth }, ["material"] = AnalysisRunTests.Concrete,
        })!["id"]!;
        f.Run("structure.addColumn", new JsonObject { ["storeyId"] = t.Ground, ["x"] = x, ["y"] = 2, ["typeId"] = type, ["rotation"] = rotation });
        f.Run("structure.addPadFooting", new JsonObject { ["storeyId"] = t.Ground, ["x"] = x, ["y"] = 2 });
        // The edge columns on the middle column's lines are a type of their own name, so the checked column's name stays its own
        // (columns sharing a name are told apart by their node in the check's name and the notes).
        var lineType = (string)f.Run("structure.createColumnType", new JsonObject
        {
            ["name"] = "CL40x40", ["section"] = new JsonObject { ["kind"] = kind, ["width"] = width, ["depth"] = depth }, ["material"] = AnalysisRunTests.Concrete,
        })!["id"]!;
        foreach (var (cx, cy) in new[] { (x, 0.0), (x, 4.0), (0.0, 2.0), (6.0, 2.0) })
        {
            f.Run("structure.addColumn", new JsonObject { ["storeyId"] = t.Ground, ["x"] = cx, ["y"] = cy, ["typeId"] = lineType });
            f.Run("structure.addPadFooting", new JsonObject { ["storeyId"] = t.Ground, ["x"] = cx, ["y"] = cy });
        }
        // A column that stands nearer the checked one than its neighbours on the line, but off that line: it must not stand in
        // for a span that is not there.
        if (offLine is { } off)
        {
            f.Run("structure.addColumn", new JsonObject { ["storeyId"] = t.Ground, ["x"] = x + off, ["y"] = 0.2, ["typeId"] = type });
            f.Run("structure.addPadFooting", new JsonObject { ["storeyId"] = t.Ground, ["x"] = x + off, ["y"] = 0.2 });
        }
        // The same columns carried up a storey, so the slab's joints have a piece above as well as one below.
        if (above)
            foreach (var (cx, cy, ty) in new[] { (x, 2.0, type), (x, 0.0, lineType), (x, 4.0, lineType), (0.0, 2.0, lineType), (6.0, 2.0, lineType) })
                f.Run("structure.addColumn", new JsonObject { ["storeyId"] = t.First, ["x"] = cx, ["y"] = cy, ["typeId"] = ty, ["rotation"] = ty == type ? rotation : 0 });
        f.Run("analysis.addAreaLoad", new JsonObject { ["storeyId"] = t.First, ["points"] = AnalysisRunTests.Rect(0, 0, 6, 4), ["value"] = 5 });
        return (f, t.Slab, t.Beams[0]);
    }

    /// <summary>
    /// The slab's surface and its one punching check at an interior column (the perimeter shown is "u1"; an edge or a corner
    /// column also shows an interior column's "u1 (interior)"), as analysis.check answers them, or the one whose name holds
    /// <paramref name="column"/>.
    /// </summary>
    internal static (JsonObject Check, JsonObject Surface) PunchingOf(Fixture f, string slab, string? column = null)
    {
        var s = Q(f, "check", new JsonObject { ["id"] = slab })["surfaces"]!.AsArray()[0]!.AsObject();
        var all = s["checks"]!.AsArray().Select(c => c!.AsObject()).Where(c => ((string?)c["key"])?.StartsWith("concrete.punching") == true).ToList();
        return (column == null
            ? all.Single(c => c["values"]!.AsArray().Any(v => (string?)v!["name"] == "u1")
                && !c["values"]!.AsArray().Any(v => (string?)v!["name"] == "u1 (interior)"))
            : all.Single(c => ((string?)c["name"])!.Contains(column)), s);
    }

    internal static double Val(JsonObject check, string name) => check["values"]!.AsArray().First(v => (string?)v!["name"] == name)!["value"]!.GetValue<double>();

    [Fact]
    public void The_punching_check_takes_rho_l_from_the_slabs_top_rebar_sets()
    {
        // GitHub #176: ρl is the top steel the rebar module lays on the slab (T1 at 0° and T2 at 90°), the bars a detailer
        // places, not the top bars the flexural design needs there.
        var (f, slab, _) = FlatSlabWithColumn();
        var (plain, _) = PunchingOf(f, slab);
        f.Run("rebar.addSet", new JsonObject { ["host"] = slab, ["layer"] = "T1", ["angle"] = 0, ["diameter"] = 0.016, ["step"] = 0.15 });
        f.Run("rebar.addSet", new JsonObject { ["host"] = slab, ["layer"] = "T2", ["angle"] = 90, ["diameter"] = 0.016, ["step"] = 0.15 });
        var (check, _) = PunchingOf(f, slab);
        // π·0.016²/4 = 2.0106·10⁻⁴ m² a bar, over 150 mm: 1.34041·10⁻³ m²/m each way. The two layers sit at the rebar settings'
        // 25 mm cover: x 25 + 8 = 33 mm below the top face, y on T1's bars 25 + 16 + 8 = 49 mm, so d = 200 − 41 = 159 mm and
        // ρl = 1.34041·10⁻³/0.159 = 0.8430 %; k = 2 (1 + √(200/159) = 2.12, over the limit) and vRd,c =
        // 0.12·2·(100·0.008430·25)^(1/3) = 0.663 MPa = 663 kN/m², over vmin 495, plus k1 σcp = 0.1 σcp of the slab's membrane
        // compression at the column (6.4.4(1)).
        Assert.Equal(0.159, Val(check, "d"), 4);
        Assert.Equal(0.8430, Val(check, "ρl"), 4);
        Assert.True(Val(check, "σcp") > 0, $"σcp {Val(check, "σcp")} MPa");
        Assert.Equal(663 + 100 * Val(check, "σcp"), Val(check, "vRd,c"), 0);
        Assert.Contains("the top bars laid on the slab here", (string?)check["note"]);
        // The design's own ratio stays beside it, at this d. With the fixture's edge columns on the middle column's lines the
        // hogging there is small and both directions need As,min's 2.054 cm²/m: 2.054·10⁻⁴/0.159 = 0.1292 %.
        Assert.Equal(0.1292, Val(check, "ρl (required steel)"), 4);
        Assert.True(Val(check, "ρl") > Val(check, "ρl (required steel)"));

        // A set whose region does not hold the column's strip (the column plus 3d each side) is not counted there, and the surface says so.
        var (f2, slab2, _) = FlatSlabWithColumn();
        var (before, _) = PunchingOf(f2, slab2);
        f2.Run("rebar.addSet", new JsonObject
        {
            ["host"] = slab2, ["layer"] = "T1", ["angle"] = 0, ["diameter"] = 0.016, ["step"] = 0.15, ["region"] = AnalysisRunTests.Rect(0.2, 0.2, 1.2, 1.2),
        });
        var (away, surface) = PunchingOf(f2, slab2);
        Assert.Equal(Val(before, "ρl"), Val(away, "ρl"), 4);
        Assert.Contains(surface["notes"]!.AsArray(), n => ((string?)n)!.Contains("does not cover the column's strip") && ((string?)n)!.Contains("at column C40x40"));

        // A set at an angle other than 0° or 90° is not read, and the surface's notes name it.
        var (f3, slab3, _) = FlatSlabWithColumn();
        f3.Run("rebar.addSet", new JsonObject { ["host"] = slab3, ["layer"] = "T1", ["angle"] = 30, ["diameter"] = 0.016, ["step"] = 0.15 });
        var (skew, surface3) = PunchingOf(f3, slab3);
        Assert.Equal(Val(before, "ρl"), Val(skew, "ρl"), 4);
        Assert.Contains(surface3["notes"]!.AsArray(), n => ((string?)n)!.Contains("30°") && ((string?)n)!.Contains("not read"));
        // And it says the ratio is the design's own, since no set reaches the column.
        Assert.Contains("no rebar set reaches the column", (string?)skew["note"]);

        // A detail sparser than the design needs is warned of: Ø8/300 is π·0.008²/4/0.3 = 1.676·10⁻⁴ m²/m, under the top bars the design needs.
        var (f4, slab4, _) = FlatSlabWithColumn();
        f4.Run("rebar.addSet", new JsonObject { ["host"] = slab4, ["layer"] = "T1", ["angle"] = 0, ["diameter"] = 0.008, ["step"] = 0.3 });
        var (sparse, _) = PunchingOf(f4, slab4);
        // The warning names x and the bars laid; the area it is compared with is the design's own at that node.
        Assert.Contains("below the design's need in x (1.68 against ", (string?)sparse["note"]);
        Assert.True(Val(sparse, "ρl") < Val(sparse, "ρl (required steel)"));

        // The other half of the region rule: a region that holds the column's strip is counted, the sets reach the column and
        // nothing is said against them.
        var (f5, slab5, _) = FlatSlabWithColumn();
        foreach (var (layer, angle) in new[] { ("T1", 0.0), ("T2", 90.0) })
            f5.Run("rebar.addSet", new JsonObject
            {
                ["host"] = slab5, ["layer"] = layer, ["angle"] = angle, ["diameter"] = 0.016, ["step"] = 0.15, ["region"] = AnalysisRunTests.Rect(2, 1, 4, 3),
            });
        var (held, surface5) = PunchingOf(f5, slab5);
        Assert.Equal(0.8430, Val(held, "ρl"), 4);
        Assert.DoesNotContain(surface5["notes"]!.AsArray(), n => ((string?)n)!.Contains("does not cover the column's strip") && ((string?)n)!.Contains("at column C40x40:"));

        // The strip follows the column's own place in plan: the section's width lies along the frame's local 3 and its depth along
        // local 2, and the frame turns with the element, so a 400 wide x 800 deep column is 400 on x as drawn and 800 on x turned
        // 90 degrees. A region that holds the first is too narrow for the second.
        (JsonObject Check, JsonObject Surface) Held(double rotation)
        {
            var (fi, slabi, _) = FlatSlabWithColumn(0.4, 0.8, rotation);
            fi.Run("rebar.addSet", new JsonObject
            {
                ["host"] = slabi, ["layer"] = "T1", ["angle"] = 0, ["diameter"] = 0.016, ["step"] = 0.15, ["region"] = AnalysisRunTests.Rect(2.3, 1.1, 3.7, 2.9),
            });
            var (c, surf) = PunchingOf(fi, slabi);
            return (c, surf);
        }
        var (upright, surfaceUp) = Held(0);
        Assert.True(Val(upright, "ρl") > Val(upright, "ρl (required steel)"));
        Assert.DoesNotContain(surfaceUp["notes"]!.AsArray(), n => ((string?)n)!.Contains("does not cover the column's strip") && ((string?)n)!.Contains("at column C40x40:"));
        var (turned, surfaceTurned) = Held(90);
        Assert.Equal(Val(turned, "ρl"), Val(turned, "ρl (required steel)"), 4);
        Assert.Contains(surfaceTurned["notes"]!.AsArray(), n => ((string?)n)!.Contains("does not cover the column's strip") && ((string?)n)!.Contains("at column C40x40"));
    }

    [Fact]
    public void A_slab_with_a_top_set_one_way_takes_that_direction_from_the_bars_and_the_other_from_the_design()
    {
        // GitHub #176: a set that reaches the column supplies its own direction only; the other direction keeps the design's need.
        var (f, slab, _) = FlatSlabWithColumn();
        f.Run("rebar.addSet", new JsonObject { ["host"] = slab, ["layer"] = "T1", ["angle"] = 0, ["diameter"] = 0.016, ["step"] = 0.15 });
        var (check, _) = PunchingOf(f, slab);
        Assert.Contains("in x (a rebar set)", (string?)check["note"]);
        Assert.Contains("no set reaches the column in y", (string?)check["note"]);
        // x is the bars laid, 1.34041·10⁻³ m²/m, and y the design’s own at this column under the fixture’s load, As,min's
        // 2.054 cm²/m (the fixture's edge columns on the middle column's lines keep the hogging there small).
        // d is the mean of the two: the laid x bars sit 33 mm below the top face (the rebar settings' 25 mm cover, Ø16), y has no
        // set and keeps the design's cover and bar, 46 mm, so d = 200 − 39.5 = 160.5 mm. ρl = √(0.8352 · 0.1280) = 0.3269 %, and
        // the design’s own pair, 2.054 cm²/m both ways, would have given 0.1280 %.
        Assert.Equal(0.1605, Val(check, "d"), 4);
        Assert.Equal(0.3269, Val(check, "ρl"), 4);
        Assert.Equal(0.1280, Val(check, "ρl (required steel)"), 4);
        Assert.Contains("the top bars laid in x, and the project's cover and bar in y", (string?)check["note"]);
    }

    [Fact]
    public void The_punching_check_takes_d_from_the_top_bars_layers_and_its_constants_from_the_NDP_profile()
    {
        // d is 6.4.4(1)'s mean effective depth of the top bars the slab lays, at their own cover, bar and layer; CRd,c, vmin and
        // 6.4.5(3)'s ν fcd coefficient are the NDP profile's; and the clauses are cited against the profile's own norm, not the
        // recommended edition's.
        var (f, slab, beam) = FlatSlabWithColumn();
        var (plain, _) = PunchingOf(f, slab);
        // No set reaches the column: the project's 30 mm cover and Ø16, 200 − 46 = 154 mm as before.
        Assert.Equal(0.154, Val(plain, "d"), 4);
        Assert.Contains("d = 0.154 m from the project's cover and bar (no top set reaches the column)", (string?)plain["note"]);
        Assert.Equal("SR EN 1992-1-1 6.4", (string?)plain["clause"]);

        // T1 at its own 40 mm cover with Ø20, T2 on T1's bars at its own 30 mm cover with Ø12: the axes sit 40 + 10 = 50 mm and
        // 30 + 20 + 6 = 56 mm below the top face, so d = 200 − (50 + 56)/2 = 147 mm and u1 = 2(0.4 + 0.4) + 4π·0.147 = 3.447 m.
        f.Run("rebar.addSet", new JsonObject { ["host"] = slab, ["layer"] = "T1", ["angle"] = 0, ["diameter"] = 0.020, ["cover"] = 0.040, ["step"] = 0.15 });
        f.Run("rebar.addSet", new JsonObject { ["host"] = slab, ["layer"] = "T2", ["angle"] = 90, ["diameter"] = 0.012, ["cover"] = 0.030, ["step"] = 0.15 });
        var (laid, _) = PunchingOf(f, slab);
        Assert.Equal(0.147, Val(laid, "d"), 4);
        Assert.Equal(3.447, Val(laid, "u1"), 3);
        Assert.Contains("d = 0.147 m from the top bars laid on the slab in both directions", (string?)laid["note"]);

        // A profile a project's rule pack gives reaches the check: 6.4.5(3)'s coefficient 0.5 (the pack's own choice; the
        // recommended one and the es profile's is 0.4) gives vRd,max = 0.5·0.54·16 667 = 4500 kN/m² against the recommended 3600,
        // and every concrete clause takes the norm it names instead of the recommended profile's.
        var pack = (string)f.Run("rules.create", new JsonObject { ["from"] = RulePacks.Builtin, ["name"] = "Spain", ["activate"] = true })!["id"]!;
        f.Run("rules.update", new JsonObject
        {
            ["id"] = pack, ["section"] = NdpRuleSection.SectionKey,
            ["values"] = new JsonObject
            {
                ["profiles"] = new JsonArray(new JsonObject
                {
                    ["name"] = "spain", ["label"] = "España", ["norm"] = "UNE EN 1992-1-1",
                    ["values"] = new JsonObject { ["punchingVRdMax"] = 0.5 },
                }),
            },
        });
        f.Run("analysis.setDesign", new JsonObject { ["concreteNdp"] = "spain" });
        var (annex, surface) = PunchingOf(f, slab);
        Assert.Equal(4500, Val(annex, "vRd,max"), 0);
        Assert.Equal("UNE EN 1992-1-1 6.4", (string?)annex["clause"]);
        var shearClause = (string?)surface["checks"]!.AsArray().Select(c => c!.AsObject()).Single(c => (string?)c["key"] == "concrete.slabShear")["clause"];
        Assert.Equal("UNE EN 1992-1-1 6.2.2", shearClause);
        var beamClause = (string?)Q(f, "check", new JsonObject { ["id"] = beam })["members"]!.AsArray()[0]!["checks"]!.AsArray()
            .Select(c => c!.AsObject()).Single(c => (string?)c["key"] == "concrete.bending")["clause"];
        Assert.Equal("UNE EN 1992-1-1 6.1, 9.2.1.1", beamClause);
    }

    [Fact]
    public void The_punching_depth_stops_on_the_shallowest_of_a_cycle_where_a_sets_region_edge_meets_the_strip()
    {
        // 6.4.4(1)'s d and the strip ρl is counted over are found by turns, and a set whose region edge lands on the strip's edge
        // makes them trade places: at d = 0.154 m (the project's 30 mm cover and Ø16) the strip's half-width is 0.2 + 3·0.154 = 0.662 m
        // and the set counts, its bars 30 + 8 = 38 mm down, which settles at d = 0.162 m; there the half-width is 0.686 m, past the
        // region's 0.668 m, so the set drops out and the depth falls back to 0.154 m. The check takes the shallower of the two, which
        // raises vEd more than vRd,c, and says it did.
        var (f, slab, _) = FlatSlabWithColumn();
        f.Run("rebar.addSet", new JsonObject
        {
            ["host"] = slab, ["layer"] = "T1", ["angle"] = 0, ["diameter"] = 0.016, ["cover"] = 0.030, ["step"] = 0.15,
            ["region"] = AnalysisRunTests.Rect(3 - 0.668, 2 - 0.668, 3 + 0.668, 2 + 0.668),
        });
        var (check, _) = PunchingOf(f, slab);
        Assert.Equal(0.154, Val(check, "d"), 4);
        Assert.Contains("The depth and the strip its bars are counted in alternate", (string?)check["note"]);
        // The strip that holds at 0.154 m is the one the set counts in, so its bars are the x steel; y keeps the design's need.
        Assert.Contains("the top bars laid on the slab here in x (a rebar set) and the top bars the design needs in y", (string?)check["note"]);
    }

    [Fact]
    public void The_rebar_set_reader_measures_a_spacing_per_metre_and_a_count_over_the_covered_extent()
    {
        // GitHub #176: the reader's own numbers on a 6 x 4 m slab with cover 25 mm, typed from the sets it is given.
        Vec2[] outline = [new(0, 0), new(6, 0), new(6, 4), new(0, 4)];
        var column = new Vec2(3, 2);
        Entity Set(string layer, double angle, string mode, double? step, int count, JsonArray? region = null)
        {
            var a = new JsonObject { ["host"] = "slab", ["layer"] = layer, ["angle"] = angle, ["diameter"] = 0.016, ["mode"] = mode };
            if (step is { } st) a["step"] = st;
            if (mode == "count") a["count"] = count;
            if (region != null) a["region"] = region;
            return new Entity("set", ProvidedSlabSteel.Class, "Rebar set", a);
        }
        // One bar π·0.016²/4 = 2.01062·10⁻⁴ m², over 150 mm: 1.34041·10⁻³ m²/m in x from the 0° set, the same in y from the 90° one.
        var laid = ProvidedSlabSteel.TopAt([Set("T1", 0, "spacing", 0.15, 0), Set("T2", 90, "spacing", 0.15, 0)], outline, column, 0.4, 0.4, 0.154, 0.025);
        Assert.Equal(1.340413e-3, laid.X!.Value, 9);
        Assert.Equal(1.340413e-3, laid.Y!.Value, 9);
        Assert.Empty(laid.Skew);
        Assert.Empty(laid.Missed);
        // A count of 20 bars across 4 m less the cover and half a bar at each edge (3.934 m), the first and last on its ends: 19 spaces
        // of 207.05 mm, so 2.01062·10⁻⁴/0.20705 = 19·2.01062·10⁻⁴/3.934 = 9.71067·10⁻⁴ m²/m.
        var counted = ProvidedSlabSteel.TopAt([Set("T1", 0, "count", null, 20)], outline, column, 0.4, 0.4, 0.154, 0.025);
        Assert.Equal(9.71067e-4, counted.X!.Value, 9);
        Assert.Null(counted.Y);
        // A 90° count across x, in a region from 1 m to 5 m that holds the column's strip: the count is spread over the region's
        // 4 m, 19·2.01062·10⁻⁴/4 = 9.55044·10⁻⁴ m²/m, and nothing is said against the region.
        var inRegion = ProvidedSlabSteel.TopAt([Set("T2", 90, "count", null, 20, AnalysisRunTests.Rect(1, 0.5, 5, 3.5))], outline, column, 0.4, 0.4, 0.154, 0.025);
        Assert.Null(inRegion.X);
        Assert.Equal(9.55044e-4, inRegion.Y!.Value, 9);
        Assert.Empty(inRegion.Missed);
        // A set's own cover narrows what its count is spread over, as the rebar module lays it: 40 mm a side gives 3.904 m here,
        // 19·2.01062·10⁻⁴/3.904 = 9.78529·10⁻⁴ m²/m.
        var ownCover = new JsonObject { ["host"] = "slab", ["layer"] = "T1", ["angle"] = 0, ["diameter"] = 0.016, ["mode"] = "count", ["count"] = 20, ["cover"] = 0.04 };
        var covered = ProvidedSlabSteel.TopAt([new Entity("own", ProvidedSlabSteel.Class, "Rebar set", ownCover)], outline, column, 0.4, 0.4, 0.154, 0.025);
        Assert.Equal(9.78529e-4, covered.X!.Value, 9);
        // Only a top layer counts, and a set whose region misses the column's strip is left out and named.
        Assert.Null(ProvidedSlabSteel.TopAt([Set("B1", 0, "spacing", 0.15, 0)], outline, column, 0.4, 0.4, 0.154, 0.025).X);
        var off = ProvidedSlabSteel.TopAt([Set("T1", 0, "spacing", 0.15, 0, AnalysisRunTests.Rect(0.2, 0.2, 1.2, 1.2))], outline, column, 0.4, 0.4, 0.154, 0.025);
        Assert.Null(off.X);
        Assert.Single(off.Missed);
        Assert.Empty(off.Skew);
        // A set at another angle is named apart from the regions, since its angle holds at every column.
        var skew = ProvidedSlabSteel.TopAt([Set("T1", 30, "spacing", 0.15, 0)], outline, column, 0.4, 0.4, 0.154, 0.025);
        Assert.Single(skew.Skew);
        Assert.Empty(skew.Missed);
        // Top-up sets in one direction add up.
        var topped = ProvidedSlabSteel.TopAt([Set("T1", 0, "spacing", 0.15, 0), Set("T1", 0, "spacing", 0.15, 0)], outline, column, 0.4, 0.4, 0.154, 0.025);
        Assert.Equal(2 * 1.340413e-3, topped.X!.Value, 9);
    }

    [Fact]
    public void Each_interior_column_of_a_flat_slab_gets_its_own_punching_check()
    {
        var t = AnalysisRunTests.Frame6x4();
        var f = t.F;
        var type = (string)f.Run("structure.createColumnType", new JsonObject
        {
            ["name"] = "C40x40", ["section"] = new JsonObject { ["kind"] = "rectangle", ["width"] = 0.4, ["depth"] = 0.4 }, ["material"] = AnalysisRunTests.Concrete,
        })!["id"]!;
        // Two interior columns, each on its own footing: every one gets its own punching check.
        foreach (var (x, y) in new[] { (2.0, 2.0), (4.0, 2.0) })
        {
            f.Run("structure.addColumn", new JsonObject { ["storeyId"] = t.Ground, ["x"] = x, ["y"] = y, ["typeId"] = type });
            f.Run("structure.addPadFooting", new JsonObject { ["storeyId"] = t.Ground, ["x"] = x, ["y"] = y });
        }
        f.Run("analysis.addAreaLoad", new JsonObject { ["storeyId"] = t.First, ["points"] = AnalysisRunTests.Rect(0, 0, 6, 4), ["value"] = 5 });
        var slab = Q(f, "check", new JsonObject { ["id"] = t.Slab })["surfaces"]!.AsArray()[0]!.AsObject();
        var punching = slab["checks"]!.AsArray().Select(c => c!.AsObject())
            .Where(c => ((string?)c["name"])?.Contains("C40x40") == true).ToList();
        Assert.Equal(2, punching.Count);
        Assert.All(punching, c => Assert.True((bool)c["done"]!));
        // Each column of one type keeps its own check, keyed by its support node and told apart even when they share a name.
        Assert.Equal(2, punching.Select(c => (string?)c["key"]).Distinct().Count());
        Assert.Equal(2, punching.Select(c => (string?)c["name"]).Distinct().Count());
        Assert.All(punching, c => Assert.Contains("node N", (string?)c["name"]));
        // The four corner columns stay out, the frame's beams carrying the slab there both ways, and the surface's note says why.
        Assert.Contains(slab["notes"]!.AsArray(), n => ((string?)n)!.StartsWith("Punching (6.4) is not checked at 4 columns ("));

    }

    [Fact]
    public void A_column_that_beams_frame_into_both_ways_gets_no_punching_check()
    {
        var t = AnalysisRunTests.Frame6x4();
        var f = t.F;
        var type = (string)f.Run("structure.createColumnType", new JsonObject
        {
            ["name"] = "C40x40", ["section"] = new JsonObject { ["kind"] = "rectangle", ["width"] = 0.4, ["depth"] = 0.4 }, ["material"] = AnalysisRunTests.Concrete,
        })!["id"]!;
        f.Run("structure.addColumn", new JsonObject { ["storeyId"] = t.Ground, ["x"] = 3, ["y"] = 2, ["typeId"] = type });
        f.Run("structure.addPadFooting", new JsonObject { ["storeyId"] = t.Ground, ["x"] = 3, ["y"] = 2 });
        f.Run("analysis.addAreaLoad", new JsonObject { ["storeyId"] = t.First, ["points"] = AnalysisRunTests.Rect(0, 0, 6, 4), ["value"] = 5 });
        JsonObject Slab() => Q(f, "check", new JsonObject { ["id"] = t.Slab })["surfaces"]!.AsArray()[0]!.AsObject();
        static List<JsonObject> Punching(JsonObject slab) =>
            slab["checks"]!.AsArray().Select(c => c!.AsObject()).Where(c => ((string?)c["key"])?.StartsWith("concrete.punching") == true).ToList();

        // A beam through the column along y only: the slab still bears on the column across it, so the check stays, on the safe side
        // with the column's whole reaction, and its note says so.
        f.Run("structure.addBeam", new JsonObject { ["storeyId"] = t.Ground, ["x1"] = 3, ["y1"] = 0, ["x2"] = 3, ["y2"] = 4, ["typeId"] = t.BeamType });
        var one = Slab();
        var check = Assert.Single(Punching(one));
        Assert.Contains("Beams frame into the column along one direction only", (string?)check["note"]);
        Assert.DoesNotContain(one["notes"]!.AsArray(), n => ((string?)n)!.Contains("C40x40"));

        // A second beam along x: a beam-and-slab floor at that column, not a flat slab; 6.4 is left out and the surface's note says why.
        f.Run("structure.addBeam", new JsonObject { ["storeyId"] = t.Ground, ["x1"] = 0, ["y1"] = 2, ["x2"] = 6, ["y2"] = 2, ["typeId"] = t.BeamType });
        var both = Slab();
        Assert.Empty(Punching(both));
        // The column the two beams cross joins the frame's four corner columns, which the beams already hold both ways: the note
        // names all five.
        var beams = (string)both["notes"]!.AsArray().Single(n => ((string?)n)!.StartsWith("Punching (6.4) is not checked at 5 columns ("))!;
        Assert.Contains("C40x40", beams);
        Assert.EndsWith(": beams frame into the column, so the slab is not a flat slab there (EN 1992-1-1 6.4 is for slabs on columns); the beams carry its load to the column and are checked for it.", beams);
    }

    [Fact]
    public void The_slab_a_concrete_frame_beam_carries_counts_as_its_compression_flange()
    {
        var t = AnalysisRunTests.Frame6x4();
        var f = t.F;
        f.Run("analysis.addAreaLoad", new JsonObject { ["storeyId"] = t.First, ["points"] = AnalysisRunTests.Rect(0, 0, 6, 4), ["value"] = 5 });
        // The 0.30 × 0.50 beam on the edge of the 6 × 4 m floor, the slab at its top (the analysis lays it in the slab's plane):
        // towards the floor, half the 4 m to the parallel beam on the other edge (b_i = 2.0 m); outwards, the 0.15 m the slab runs
        // past its axis (its outline at −0.15). No parallel beam continues it, so it is simply supported, l0 = l = 6 m, and
        // b_eff = 0.30 + (0.2·2.0 + 0.1·6 = 1.0) + 0.15 = 1.45 m (EN 1992-1-1 5.3.2.1, Figure 5.2).
        var bending = Q(f, "check", new JsonObject { ["id"] = t.Beams[0] })["members"]!.AsArray()[0]!["checks"]!.AsArray().Select(c => c!.AsObject()).Single(c => (string?)c["key"] == "concrete.bending");
        Assert.Equal(1.45, (double)bending["values"]!.AsArray().Single(v => (string?)v!["name"] == "b_eff")!["value"]!, 6);
        // Hogging, shear, VRd,c, As,min and the depth ratio keep the web: one bending width, and the column beside it has none.
        Assert.DoesNotContain(Q(f, "check", new JsonObject { ["id"] = t.Columns[0] })["members"]!.AsArray()[0]!["checks"]!.AsArray(),
            c => c!["values"]!.AsArray().Any(v => (string?)v!["name"] == "b_eff"));
    }

    [Fact]
    public void A_slab_running_past_the_reach_on_an_open_side_counts_as_the_0_2_l0_cap()
    {
        var t = AnalysisRunTests.Frame6x4();
        var f = t.F;
        f.Run("element.delete", new JsonObject { ["id"] = t.Beams[2] });
        f.Run("analysis.addAreaLoad", new JsonObject { ["storeyId"] = t.First, ["points"] = AnalysisRunTests.Rect(0, 0, 6, 4), ["value"] = 5 });
        // Outwards the slab overhangs 0.15 m past the axis; inwards, with the opposite beam gone, it runs 4.15 m to its outline,
        // past the 0.5 l0 = 3 m search, so the 0.2 l0 = 1.2 m cap governs that side: b_eff = 0.30 + 1.2 + 0.15 = 1.65 m.
        var bending = Q(f, "check", new JsonObject { ["id"] = t.Beams[0] })["members"]!.AsArray()[0]!["checks"]!.AsArray().Select(c => c!.AsObject()).Single(c => (string?)c["key"] == "concrete.bending");
        Assert.Equal(1.65, (double)bending["values"]!.AsArray().Single(v => (string?)v!["name"] == "b_eff")!["value"]!, 6);
    }

    [Fact]
    public void A_short_span_with_a_slab_edge_inside_the_reach_takes_the_edge_not_the_neighbour()
    {
        // A beam whose span is under 2 m searches only 0.5 l0 < 1 m of slab (Figure 5.2). The metre/parameter mix once passed
        // hi = reach into InsideIntervals, which treats it as a parameter in [0, 1], so a slab edge whose parameter lies in
        // [reach, 1) (distance in [0.25 l0, 0.5 l0)) was dropped and read as "slab continues", and the side took the parallel
        // neighbour's half-distance instead of the closer edge. Here the edge beam spans 1 m (reach = 0.5 m, l0 = 1 m) and the
        // slab ends 0.3 m inwards (parameter 0.6, inside the reach): b_eff = 0.30 + min(0.3, 0.2·0.3 + 0.1·1.0) + min(0.15,
        // 0.2·0.15 + 0.1·1.0) = 0.59 m. The parallel neighbour at 2 m (half 1 m) is farther out than the edge; a dropped edge
        // would have taken the side as 0.2 l0 = 0.2 m and given 0.63 m.
        var f = LoadCaseTests.F();
        var ground = f.Storey;
        var first = (string)f.Run("storey.create", new JsonObject { ["name"] = "First", ["elevation"] = 3.0, ["height"] = 3.0 })!["id"]!;
        var colType = (string)f.Run("structure.createColumnType", new JsonObject { ["name"] = "C30x30", ["section"] = new JsonObject { ["kind"] = "rectangle", ["width"] = 0.3, ["depth"] = 0.3 }, ["material"] = AnalysisRunTests.Concrete })!["id"]!;
        var beamType = (string)f.Run("structure.createBeamType", new JsonObject { ["name"] = "B30x50", ["section"] = new JsonObject { ["kind"] = "rectangle", ["width"] = 0.3, ["depth"] = 0.5 }, ["material"] = AnalysisRunTests.Concrete })!["id"]!;
        var slabType = (string)f.Run("architecture.createSlabType", new JsonObject { ["name"] = "Floor 20", ["layers"] = new JsonArray(new JsonObject { ["material"] = AnalysisRunTests.Concrete, ["thickness"] = 0.2, ["core"] = true }) })!["id"]!;
        (double X, double Y)[] corners = [(0, 0), (1.0, 0), (1.0, 2.0), (0, 2.0)];
        foreach (var c in corners) f.Run("structure.addColumn", new JsonObject { ["storeyId"] = ground, ["x"] = c.X, ["y"] = c.Y, ["typeId"] = colType });
        var beams = Enumerable.Range(0, 4).Select(i => (string)f.Run("structure.addBeam", new JsonObject
        {
            ["storeyId"] = ground, ["x1"] = corners[i].X, ["y1"] = corners[i].Y, ["x2"] = corners[(i + 1) % 4].X, ["y2"] = corners[(i + 1) % 4].Y, ["typeId"] = beamType,
        })!["id"]!).ToArray();
        // The slab overhangs 0.15 m outwards and ends 0.3 m inwards from the 1 m edge beam's axis.
        f.Run("architecture.addSlab", new JsonObject
        {
            ["storeyId"] = first, ["points"] = new JsonArray(new JsonArray(-0.15, -0.15), new JsonArray(1.15, -0.15), new JsonArray(1.15, 0.3), new JsonArray(-0.15, 0.3)), ["typeId"] = slabType,
        });
        foreach (var (x, y) in corners) f.Run("structure.addPadFooting", new JsonObject { ["storeyId"] = ground, ["x"] = x, ["y"] = y });
        f.Run("analysis.defaultCases", []);
        f.Run("analysis.addAreaLoad", new JsonObject { ["storeyId"] = first, ["points"] = AnalysisRunTests.Rect(0, 0, 1.0, 0.3), ["value"] = 5 });
        var bending = Q(f, "check", new JsonObject { ["id"] = beams[0] })["members"]!.AsArray()[0]!["checks"]!.AsArray().Select(c => c!.AsObject()).Single(c => (string?)c["key"] == "concrete.bending");
        output.WriteLine(bending.ToJsonString());
        Assert.Equal(0.59, (double)bending["values"]!.AsArray().Single(v => (string?)v!["name"] == "b_eff")!["value"]!, 6);
    }

    [Fact]
    public void An_IPE_300_cantilever_column_is_checked_with_twice_its_length_and_setDesign_changes_it_in_one_step()
    {
        var f = LoadCaseTests.F();
        var type = (string)f.Run("structure.createColumnType", new JsonObject { ["section"] = "IPE 300", ["material"] = "S355" })!["id"]!;
        var col = (string)f.Run("structure.addColumn", new JsonObject { ["storeyId"] = f.Storey, ["x"] = 0, ["y"] = 0, ["typeId"] = type })!["id"]!;
        f.Run("structure.addPadFooting", new JsonObject { ["storeyId"] = f.Storey, ["x"] = 0, ["y"] = 0 });
        f.Run("analysis.defaultCases", []);
        var a = AnalysisRun.Of(f.Session.Reader);
        var frame = Assert.Single(a.Problem.Model.Frames);
        var h = frame.J.At.Z - frame.I.At.Z;
        f.Run("analysis.addPointLoad", new JsonObject { ["storeyId"] = f.Storey, ["at"] = new JsonArray(0, 0), ["z"] = h, ["value"] = 50, ["caseId"] = LoadCaseTests.IdOf(f, "Q-A") });
        f.Run("analysis.addPointLoad", new JsonObject { ["storeyId"] = f.Storey, ["at"] = new JsonArray(0, 0), ["z"] = h, ["value"] = 5, ["direction"] = "+x", ["caseId"] = LoadCaseTests.IdOf(f, "W") });
        var d = Q(f, "check", new JsonObject { ["id"] = col })["members"]!.AsArray()[0]!.AsObject();
        Assert.Equal("steel", (string?)d["material"]);
        var cs = d["checks"]!.AsArray().Select(c => c!.AsObject()).ToList();
        var b = cs.Single(c => (string?)c["key"] == "steel.buckling");
        double Val(JsonObject c, string n) => (double)c["values"]!.AsArray().Single(v => (string?)v!["name"] == n)!["value"]!;
        // A cantilever (fixed foot, free head): Lcr = 2 h about both axes.
        Assert.Equal(2 * h, Val(b, "Lcr,y"), 3);
        Assert.Equal(2 * h, Val(b, "Lcr,z"), 3);
        // The section's class, shear, resistance, buckling, lateral torsional buckling (the column's own length) and the interaction.
        Assert.Contains(cs, c => (string?)c["key"] == "steel.section");
        Assert.Contains(cs, c => (string?)c["key"] == "steel.interaction");
        // 1.35 G1 + 1.5 Q-A: N = 1.35·weight + 75 kN; the buckling utilisation that over Nb,Rd.
        var props = SectionProperties.Of(frame.Source.Section.Shape)!;
        Assert.True(Val(b, "NEd") > 75);
        // The user's buckling length factor about the weak axis: one undo step.
        f.Run("analysis.setDesign", new JsonObject { ["ids"] = new JsonArray(col), ["kz"] = 0.7 });
        var b2 = Q(f, "check", new JsonObject { ["id"] = col })["members"]!.AsArray()[0]!["checks"]!.AsArray().Select(c => c!.AsObject()).Single(c => (string?)c["key"] == "steel.buckling");
        Assert.Equal(0.7 * h, Val(b2, "Lcr,z"), 3);
        f.Session.Undo();
        Assert.Null(f.Model.Get(col)!.Attrs[DesignSettings.Key]);
        f.Session.Redo();
        Assert.Throws<CommandException>(() => f.Run("analysis.setDesign", new JsonObject { ["ids"] = new JsonArray(col), ["kz"] = 50 }));
        Assert.Throws<CommandException>(() => f.Run("analysis.setDesign", new JsonObject { ["ids"] = new JsonArray(col), ["cover"] = 0.03 }));
        Assert.Throws<CommandException>(() => f.Run("analysis.setDesign", new JsonObject { ["serviceClass"] = 1.5 }));
        // Annex A by default (the Romanian annex's), Annex B the project's choice; the column looks unbraced (no wall, no bracing).
        Assert.Contains("Annex A", (string?)cs.Single(c => (string?)c["key"] == "steel.interaction")["clause"]);
        Assert.Contains(Q(f, "checks")["notes"]!.AsArray(), n => ((string)n!).StartsWith("No wall or bracing along X and Y"));
        f.Run("analysis.setDesign", new JsonObject { ["steelInteraction"] = "B" });
        var ib = Q(f, "check", new JsonObject { ["id"] = col })["members"]!.AsArray()[0]!["checks"]!.AsArray().Select(c => c!.AsObject()).Single(c => (string?)c["key"] == "steel.interaction");
        Assert.Contains("Annex B", (string?)ib["clause"]);
        Assert.Throws<CommandException>(() => f.Run("analysis.setDesign", new JsonObject { ["steelInteraction"] = "C" }));
        f.Run("analysis.setDesign", new JsonObject { ["serviceClass"] = 2 });
        Assert.Equal(2, (double)Q(f, "designOptions")["project"]!["serviceClass"]!);
        f.Run("analysis.setDesign", new JsonObject { ["ids"] = new JsonArray(col), ["kz"] = null });
        var b3 = Q(f, "check", new JsonObject { ["id"] = col })["members"]!.AsArray()[0]!["checks"]!.AsArray().Select(c => c!.AsObject()).Single(c => (string?)c["key"] == "steel.buckling");
        Assert.Equal(2 * h, Val(b3, "Lcr,z"), 3);
        _ = props;
        // The project's γM1 (EN 1993-1-1 6.1(1), 1.0 by default): Nb,Rd = χ A fy/γM1, so 1.1 takes the buckling's utilisation × 1.1.
        var u1 = (double)b3["utilisation"]!;
        f.Run("analysis.setDesign", new JsonObject { ["gammaM1"] = 1.1 });
        var b4 = Q(f, "check", new JsonObject { ["id"] = col })["members"]!.AsArray()[0]!["checks"]!.AsArray().Select(c => c!.AsObject()).Single(c => (string?)c["key"] == "steel.buckling");
        Assert.Equal(u1 * 1.1, (double)b4["utilisation"]!, 3);
        var opts = Q(f, "designOptions");
        Assert.True((bool)opts["indicative"]!);
        Assert.Equal(1.25, (double)opts["defaults"]!["gammaM2"]!, 9);
        Assert.Throws<CommandException>(() => f.Run("analysis.setDesign", new JsonObject { ["gammaM0"] = 2 }));
    }

    [Fact]
    public void Timber_beams_take_kmod_from_their_combinations_and_have_a_final_deflection()
    {
        var t = AnalysisRunTests.Frame6x4(beamMaterial: "Timber C24");
        var f = t.F;
        f.Run("analysis.addAreaLoad", new JsonObject { ["storeyId"] = t.First, ["points"] = AnalysisRunTests.Rect(0, 0, 6, 4), ["value"] = 2 });
        var checks = Q(f, "checks", new JsonObject { ["material"] = "timber" });
        var beams = checks["members"]!.AsArray().Select(x => x!.AsObject()).ToList();
        Assert.Equal(4, beams.Count);
        var d = Q(f, "check", new JsonObject { ["id"] = t.Beams[0] })["members"]!.AsArray()[0]!.AsObject();
        var cs = d["checks"]!.AsArray().Select(c => c!.AsObject()).ToList();
        var sec = cs.Single(c => (string?)c["key"] == "timber.section");
        // kmod is the governing combination's shortest action's: Q-A (medium, 0.80) or G alone (permanent, 0.60).
        var kmod = (double)sec["values"]!.AsArray().Single(v => (string?)v!["name"] == "kmod")!["value"]!;
        Assert.Contains(kmod, new[] { 0.6, 0.8 });
        var defl = cs.Single(c => (string?)c["key"] == "timber.deflection");
        Assert.True((bool)defl["done"]!);
        Assert.StartsWith("slsc/", (string?)defl["combination"]);
        // Snow is a short-term action by default, medium-term as the project says (EN 1995-1-1 Table 2.2).
        var snowCase = new LoadCase("s", "S", "Snow", LoadCases.Variable, "SNOW_S", false, [LoadCases.Snow], Categories.Snow, null);
        Assert.Equal("short", AnalysisRun.DurationOf(snowCase));
        Assert.Equal("medium", AnalysisRun.DurationOf(snowCase, "medium"));
        f.Run("analysis.setDesign", new JsonObject { ["snowDuration"] = "medium" });
        Assert.Equal("medium", DesignRun.Of(f.Session.Reader).Run.SnowDuration);
        Assert.Contains("medium-term", (string?)Q(f, "check", new JsonObject { ["id"] = t.Beams[0] })["members"]!.AsArray()[0]!["checks"]!.AsArray().Single(c => (string?)c!["key"] == "timber.section")!["note"]);
        // The slab on the beams holds them sideways: no lateral torsional buckling.
        Assert.DoesNotContain(cs, c => (string?)c["key"] == "timber.ltb");

        // The deflection limits: L/300 and L/250 by default; the project's L/500 final halves the final limit, an element's own over it.
        double Lim(JsonObject c, string n) => (double)c["values"]!.AsArray().Single(v => (string?)v!["name"] == n)!["value"]!;
        JsonObject Defl() => Q(f, "check", new JsonObject { ["id"] = t.Beams[0] })["members"]!.AsArray()[0]!["checks"]!.AsArray().Select(c => c!.AsObject()).Single(c => (string?)c["key"] == "timber.deflection");
        var fin = Lim(Defl(), "limit fin");
        f.Run("analysis.setDesign", new JsonObject { ["timberFin"] = 500 });
        Assert.Equal(fin / 2, Lim(Defl(), "limit fin"), 6);
        f.Run("analysis.setDesign", new JsonObject { ["ids"] = new JsonArray(t.Beams[0]), ["timberFin"] = 125 });
        Assert.Equal(fin * 2, Lim(Defl(), "limit fin"), 6);
        Assert.Contains("L/125", (string?)Defl()["note"]);
    }

    [Fact]
    public void A_brick_walls_forces_at_its_foot_balance_what_is_on_it_exactly()
    {
        // A brick wall 3 m long, 6 m high, 25 cm, on a strip footing; its own weight (G1) and a force P along its head (W):
        // at the foot N = ρ g t L H, V = P, M = P H; at the head nothing; at mid-height the weight of what is above.
        var f = LoadCaseTests.F();
        var wt = (string)f.Run("architecture.createWallType", new JsonObject
        {
            ["name"] = "Brick 25", ["layers"] = new JsonArray(new JsonObject { ["material"] = "Brick", ["thickness"] = 0.25, ["core"] = true }),
        })!["id"]!;
        var w = f.Wall(0, 0, 3, 0, wt, height: 6);
        f.Run("element.setParam", new JsonObject { ["id"] = w, ["pset"] = "Pset_WallCommon", ["name"] = "LoadBearing", ["value"] = true });
        f.Run("structure.addStripFooting", new JsonObject { ["storeyId"] = f.Storey, ["x1"] = 0, ["y1"] = 0, ["x2"] = 3, ["y2"] = 0 });
        f.Run("analysis.defaultCases", []);
        f.Run("analysis.setOptions", new JsonObject { ["meshSize"] = 0.5 });
        var a = AnalysisRun.Of(f.Session.Reader);
        Assert.True(a.Ok, string.Join("\n", a.Notes));
        var p = a.Problem.Problem;
        var shells = Enumerable.Range(0, p.Shells.Count).ToList();
        var top = shells.SelectMany(s => p.Shells[s].Nodes).Max(n => p.Nodes[n].Z);
        var bottom = shells.SelectMany(s => p.Shells[s].Nodes).Min(n => p.Nodes[n].Z);
        var height = top - bottom;
        // The self weight first (the problem's cases are replaced below).
        var cuts = WallForces.Cuts(p, shells, p.Shells[0].Ex);
        Assert.Equal(["foot", "middle", "head"], cuts.Select(c => c.Where));
        Assert.Equal(3, cuts[0].Length, 6);
        WallSection At(string code, WallCut cut)
        {
            var ci = a.Solution!.Cases.FindIndex(c => c.Id == LoadCaseTests.IdOf(f, code));
            var loads = p.Cases[ci].Surface.GroupBy(x => x.Shell).ToDictionary(x => x.Key, x => x.Aggregate(Vec3.Zero, (s, y) => s + y.Q));
            return WallForces.Of(p, cut, a.Solution.Cases[ci].U, s => loads.TryGetValue(s, out var q) ? q : default, s => p.Shells[s].GlobalStiffness());
        }
        // The self weight: 1800 kg/m³ (the brick's indicative density) · g · 0.25 · 3 · H at the foot, nothing at the head.
        var weight = 1800 * 9.80665 * 0.25 * 3 * height / 1000;
        Assert.Equal(weight, At("G1", cuts[0]).N, 4);
        Assert.Equal(0, At("G1", cuts[2]).N, 6);
        Assert.Equal(weight * (top - cuts[1].Z) / height, At("G1", cuts[1]).N, 4);
        Assert.Equal(0, At("G1", cuts[0]).M, 5);
        // A force P along the head (consistent shares on its nodes): V = P, M = P·H at the foot, no axial force.
        const double P = 10;
        var head = shells.SelectMany(s => p.Shells[s].Nodes).Distinct().Where(n => p.Nodes[n].Z > top - 0.01).OrderBy(n => p.Nodes[n].X).ToList();
        var push = new CaseLoads("push");
        for (var i = 0; i < head.Count; i++) push.AddNodal(head[i], new Vec3(P / (head.Count - 1) * (i == 0 || i == head.Count - 1 ? 0.5 : 1), 0, 0));
        var walls = Q(f, "walls");
        p.Cases.Clear();
        p.Cases.Add(push);
        var sol = FrameSolver.Solve(p);
        Assert.True(sol.Ok);
        var wf = WallForces.Of(p, cuts[0], sol.Cases[0].U, null, s => p.Shells[s].GlobalStiffness());
        Assert.Equal(P, Math.Abs(wf.V), 6);
        Assert.Equal(P * height, Math.Abs(wf.M), 5);
        Assert.Equal(0, wf.N, 6);
        // The table: one storey, one wall along X, with its resistances.
        var row = walls["storeys"]!.AsArray()[0]!["walls"]!.AsArray()[0]!.AsObject();
        Assert.Equal("X", (string?)row["direction"]);
        Assert.Equal(3, (double)row["length"]!, 6);
        Assert.True((double)row["NRd"]! > 0);
        Assert.True((double)row["VRd"]! > 0);
        Assert.Contains("masonry.shear", row["utilisations"]!.AsObject().Select(x => x.Key));
        Assert.Equal(1, (int)walls["storeys"]!.AsArray()[0]!["sums"]!["X"]!["walls"]!);
    }

    [Fact]
    public void Masonry_walls_under_a_floor_are_tabled_storey_by_storey()
    {
        var (f, _) = ShellAnalysisTests.FloorOnWalls(shells: "both");
        var walls = Q(f, "walls");
        Assert.True((bool)walls["ok"]!, walls.ToJsonString());
        var rows = walls["storeys"]!.AsArray().SelectMany(s => s!["walls"]!.AsArray()).Select(x => x!.AsObject()).ToList();
        Assert.Equal(4, rows.Count);
        Assert.Equal(2, rows.Count(r => (string?)r["direction"] == "X"));
        Assert.All(rows, r => Assert.True((double)r["N"]!["value"]! > 0, r.ToJsonString()));
        var checks = Q(f, "checks", new JsonObject { ["material"] = "masonry" });
        Assert.Equal(4, checks["walls"]!.AsArray().Count);
        Assert.All(checks["walls"]!.AsArray(), w => Assert.True((double)w!["utilisation"]! is > 0 and < 1, w.ToJsonString()));
    }

    [Fact]
    public void The_guides_house_is_checked_quickly()
    {
        // As AnalysisRunTests builds it (the guide's house: 12 × 8 m, an inner wall, openings, a floor, a gable roof, its walls load-bearing).
        var f = LoadCaseTests.F();
        var s = f.Storey;
        (double, double)[] o = [(0, 0), (12, 0), (12, 8), (0, 8)];
        var walls = Enumerable.Range(0, 4).Select(i => f.Wall(o[i].Item1, o[i].Item2, o[(i + 1) % 4].Item1, o[(i + 1) % 4].Item2)).ToList();
        walls.Add(f.Wall(7, 0, 7, 8));
        f.Run("architecture.addDoor", new JsonObject { ["wallId"] = walls[0], ["x"] = 3, ["y"] = 0 });
        f.Run("architecture.addWindow", new JsonObject { ["wallId"] = walls[0], ["x"] = 9.5, ["y"] = 0 });
        var pts = new JsonArray(o.Select(p => (JsonNode)new JsonArray(p.Item1, p.Item2)).ToArray());
        f.Run("architecture.addSlab", new JsonObject { ["storeyId"] = s, ["points"] = pts.DeepClone() });
        var roof = (string)f.Run("architecture.addRoof", new JsonObject { ["storeyId"] = s, ["points"] = pts.DeepClone() })!["id"]!;
        f.Run("architecture.roofStyle", new JsonObject { ["id"] = roof, ["style"] = "ro_saxon" });
        foreach (var w in walls) f.Run("element.setParam", new JsonObject { ["id"] = w, ["pset"] = "Pset_WallCommon", ["name"] = "LoadBearing", ["value"] = true });
        f.Run("analysis.defaultCases", []);
        var sw = System.Diagnostics.Stopwatch.StartNew();
        var a = AnalysisRun.Of(f.Session.Reader);
        var analysis = sw.Elapsed.TotalMilliseconds;
        Assert.True(a.Ok, string.Join("\n", a.Notes));
        var checks = Q(f, "checks");
        var walls2 = Q(f, "walls");
        var total = sw.Elapsed.TotalMilliseconds;
        output.WriteLine($"guide house: analysis {analysis:0} ms, checks {(double)checks["ms"]!:0} ms, total {total:0} ms; {checks["members"]!.AsArray().Count} bars, {checks["surfaces"]!.AsArray().Count} surfaces, {walls2["storeys"]!.AsArray().Sum(x => x!["walls"]!.AsArray().Count)} walls");
        Assert.True((bool)checks["ok"]!, checks.ToJsonString());
        Assert.True((double)checks["ms"]! < 20000);
    }
}
