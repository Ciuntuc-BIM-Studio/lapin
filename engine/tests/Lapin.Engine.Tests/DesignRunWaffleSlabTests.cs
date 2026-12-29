using System.Text.Json.Nodes;
using Lapin.Analysis;
using Lapin.Analysis.Design;
using Lapin.Model;
using Lapin.Platform;

namespace Lapin.Engine.Tests;

/// <summary>
/// A slab that says its ribs run both ways (<c>ribWays</c> = two) gets the two-way (waffle) floor's checks of issue #120 in its
/// Checks, in place of the solid slab's, on the 6 × 4 m floor of the S1 tests (200 mm deep, a 5 kN/m² area load). As for the one-way
/// floor, its weight and stiffness are the solid slab's (the owner's choice: rib checks only). The numbers each clause gives for a way
/// are in <see cref="Ec2WaffleSlabTests"/> and <see cref="Ec2RibbedSlabTests"/>; these tests are the wiring.
/// </summary>
public class DesignRunWaffleSlabTests
{
    static readonly string[] OneWayKeys = ["concrete.ribConditions", "concrete.ribBars", "concrete.ribShear", "concrete.ribDeflection"];
    static readonly string[] WaffleKeys = ["concrete.ribConditions", "concrete.ribBars:x", "concrete.ribBars:y", "concrete.ribShear:x", "concrete.ribShear:y", "concrete.ribDeflection"];
    static readonly string[] SolidKeys = ["concrete.shellBars", "concrete.slabShear", "concrete.crack"];

    static JsonObject Q(Fixture f, string q, JsonObject? a = null) => f.Session.Query($"analysis.{q}", a ?? [])!.AsObject();

    static JsonObject Surface(Fixture f, string slab) => Q(f, "check", new JsonObject { ["id"] = slab })["surfaces"]!.AsArray()[0]!.AsObject();

    static IEnumerable<string> Keys(JsonObject surface) => surface["checks"]!.AsArray().Select(c => (string)c!["key"]!);

    static JsonObject Check(JsonObject surface, string key) => surface["checks"]!.AsArray().Select(c => c!.AsObject()).Single(c => (string?)c["key"] == key);

    static double Val(JsonObject check, string name) => (double)check["values"]!.AsArray().Single(v => (string?)v!["name"] == name)!["value"]!;

    static IEnumerable<string> Notes(JsonObject surface) => surface["notes"]!.AsArray().Select(n => (string)n!);

    static AnalysisRunTests.Frame Loaded()
    {
        var t = AnalysisRunTests.Frame6x4();
        t.F.Run("analysis.addAreaLoad", new JsonObject { ["storeyId"] = t.First, ["points"] = AnalysisRunTests.Rect(0, 0, 6, 4), ["value"] = 5 });
        return t;
    }

    static void Design(Fixture f, string slab, JsonObject values)
    {
        values["ids"] = new JsonArray(slab);
        f.Run("analysis.setDesign", values);
    }

    /// <summary>500 mm apart, 100 mm wide ribs under a 50 mm flange in the 200 mm slab, both ways.</summary>
    static void Waffle(Fixture f, string slab, double spacing = 0.5, double width = 0.1, double flange = 0.05, JsonObject? more = null)
    {
        var v = new JsonObject { ["ribWays"] = "two", ["ribSpacing"] = spacing, ["ribWidth"] = width, ["ribFlange"] = flange };
        foreach (var (k, n) in more ?? []) v[k] = n?.DeepClone();
        Design(f, slab, v);
    }

    [Fact]
    public void A_slab_whose_ribs_run_both_ways_gets_the_waffle_rows_and_neither_the_solid_slabs_nor_the_one_way_ones()
    {
        var t = Loaded();
        Waffle(t.F, t.Slab);
        var waffle = Surface(t.F, t.Slab);
        Assert.Equal(WaffleKeys.OrderBy(k => k), Keys(waffle).Where(k => k.StartsWith("concrete.rib")).OrderBy(k => k));
        Assert.Empty(Keys(waffle).Intersect(SolidKeys.Take(2)));
        Assert.Equal(0.5, Val(Check(waffle, "concrete.ribBars:x"), "s"), 9);
        Assert.Equal(0.5, Val(Check(waffle, "concrete.ribBars:y"), "s"), 9);
        Assert.Equal(0.1, Val(Check(waffle, "concrete.ribBars:y"), "bw"), 9);

        // Saying the ribs run one way (or nothing) puts the one-way floor back, and taking the numbers off the solid slab.
        Design(t.F, t.Slab, new JsonObject { ["ribWays"] = "one" });
        Assert.Equal(OneWayKeys.OrderBy(k => k), Keys(Surface(t.F, t.Slab)).Where(k => k.StartsWith("concrete.rib")).OrderBy(k => k));
        Design(t.F, t.Slab, new JsonObject { ["ribWays"] = "two" });
        Design(t.F, t.Slab, new JsonObject { ["ribWays"] = null });
        Assert.Equal(OneWayKeys.OrderBy(k => k), Keys(Surface(t.F, t.Slab)).Where(k => k.StartsWith("concrete.rib")).OrderBy(k => k));
        Design(t.F, t.Slab, new JsonObject { ["ribSpacing"] = null, ["ribWidth"] = null, ["ribFlange"] = null });
        Assert.Empty(Keys(Surface(t.F, t.Slab)).Intersect(WaffleKeys.Concat(OneWayKeys)));
        Assert.Subset(Keys(Surface(t.F, t.Slab)).ToHashSet(), SolidKeys.Take(2).ToHashSet());
    }

    [Fact]
    public void A_waffle_with_only_some_of_its_numbers_is_checked_as_a_solid_slab_and_says_why()
    {
        var t = Loaded();
        Design(t.F, t.Slab, new JsonObject { ["ribWays"] = "two", ["ribSpacing"] = 0.5, ["ribWidth"] = 0.1 });
        var surface = Surface(t.F, t.Slab);
        Assert.DoesNotContain(Keys(surface), k => k.StartsWith("concrete.rib"));
        Assert.Contains(Notes(surface), n => n.Contains("spacing, width and flange"));
    }

    [Fact]
    public void A_second_way_that_is_no_section_sends_the_slab_back_to_the_solid_checks_with_the_ribs_note()
    {
        // The second way's width 0.6 m is over its spacing 0.5 m: it is no rib at all (the first way's 0.1 m is fine).
        var t = Loaded();
        Waffle(t.F, t.Slab, more: new JsonObject { ["ribSpacing2"] = 0.5, ["ribWidth2"] = 0.6 });
        var surface = Surface(t.F, t.Slab);
        Assert.DoesNotContain(Keys(surface), k => k.StartsWith("concrete.rib"));
        Assert.Contains(Notes(surface), n => n.Contains("ribs do not make a section") && n.Contains("600 mm") && n.Contains("500 mm"));
    }

    [Fact]
    public void The_second_way_is_the_first_unless_the_slab_gives_its_own_spacing_width_and_span()
    {
        var t = Loaded();
        Waffle(t.F, t.Slab, spacing: 0.5, width: 0.1);
        var same = Surface(t.F, t.Slab);
        Assert.Equal(0.5, Val(Check(same, "concrete.ribBars:y"), "s"), 9);
        Assert.Equal(0.1, Val(Check(same, "concrete.ribBars:y"), "bw"), 9);

        Design(t.F, t.Slab, new JsonObject { ["ribSpacing2"] = 0.6, ["ribWidth2"] = 0.15 });
        var own = Surface(t.F, t.Slab);
        Assert.Equal(0.5, Val(Check(own, "concrete.ribBars:x"), "s"), 9);
        Assert.Equal(0.1, Val(Check(own, "concrete.ribBars:x"), "bw"), 9);
        Assert.Equal(0.6, Val(Check(own, "concrete.ribBars:y"), "s"), 9);
        Assert.Equal(0.15, Val(Check(own, "concrete.ribBars:y"), "bw"), 9);
        // The conditions row reads both ways: the second way's cross ribs are the first way's, 400 mm clear; the first way's are the
        // second's, 450 mm clear.
        var row = Check(own, "concrete.ribConditions");
        Assert.Equal(0.4, Val(row, "cross rib y"), 9);
        Assert.Equal(0.45, Val(row, "cross rib x"), 9);
        Assert.True((bool)row["done"]!);
    }

    [Fact]
    public void The_ribs_run_the_slabs_whole_extent_each_way_unless_the_owner_gives_a_span_and_a_two_way_floor_is_read_on_the_shorter()
    {
        // Along x the ribs span the slab's 6.3 m (the outline reaches 150 mm past the beams), along y 4.3 m. Not a flat slab: the shorter, y,
        // governs, with its bars a layer up: d = 200 − 46 − 16 = 138 mm, L/d = 4.3/0.138 = 31.16.
        var t = Loaded();
        Waffle(t.F, t.Slab);
        var row = Check(Surface(t.F, t.Slab), "concrete.ribDeflection");
        Assert.Equal(4.3, Val(row, "L"), 6);
        Assert.Equal(4.3 / 0.138, Val(row, "L/d"), 3);
        // The first way's own span 4.0 m is then the shorter; the second's 3.0 m is shorter still.
        Design(t.F, t.Slab, new JsonObject { ["ribSpan"] = 4.0 });
        Assert.Equal(4.0, Val(Check(Surface(t.F, t.Slab), "concrete.ribDeflection"), "L"), 6);
        Assert.Equal(4.0 / 0.154, Val(Check(Surface(t.F, t.Slab), "concrete.ribDeflection"), "L/d"), 3);
        Design(t.F, t.Slab, new JsonObject { ["ribSpan2"] = 3.0 });
        Assert.Equal(3.0, Val(Check(Surface(t.F, t.Slab), "concrete.ribDeflection"), "L"), 6);
        // A flat slab (a waffle on its columns) is read on the longer one, the K of its Table 7.4N row: 1.2.
        Design(t.F, t.Slab, new JsonObject { ["system"] = "flat" });
        var flat = Check(Surface(t.F, t.Slab), "concrete.ribDeflection");
        Assert.Equal(4.0, Val(flat, "L"), 6);
        Assert.Equal(1.2, Val(flat, "K"), 9);
    }

    [Fact]
    public void A_waffles_first_way_runs_along_x_unless_its_angle_says_90_and_the_swap_swaps_the_spacings()
    {
        var t = Loaded();
        Waffle(t.F, t.Slab, spacing: 0.5, width: 0.1, more: new JsonObject { ["ribSpacing2"] = 0.6, ["ribWidth2"] = 0.12 });
        var along = Surface(t.F, t.Slab);
        Assert.Equal(0.5, Val(Check(along, "concrete.ribBars:x"), "s"), 9);
        Assert.Equal(0.6, Val(Check(along, "concrete.ribBars:y"), "s"), 9);
        Design(t.F, t.Slab, new JsonObject { ["ribAngle"] = 90 });
        var swapped = Surface(t.F, t.Slab);
        Assert.Equal(0.6, Val(Check(swapped, "concrete.ribBars:x"), "s"), 9);
        Assert.Equal(0.12, Val(Check(swapped, "concrete.ribBars:x"), "bw"), 9);
        Assert.Equal(0.5, Val(Check(swapped, "concrete.ribBars:y"), "s"), 9);
        Assert.Equal(0.1, Val(Check(swapped, "concrete.ribBars:y"), "bw"), 9);
        // An oblique grid is checked as a solid slab, as the one-way floor's oblique ribs are.
        Design(t.F, t.Slab, new JsonObject { ["ribAngle"] = 45 });
        var oblique = Surface(t.F, t.Slab);
        Assert.DoesNotContain(Keys(oblique), k => k.StartsWith("concrete.rib"));
        Assert.Contains(Notes(oblique), n => n.Contains("ribs run at 45°") && n.Contains("along x or along y"));
    }

    [Fact]
    public void A_ribs_bars_are_reported_a_metre_of_slab_in_the_layer_of_the_way_they_run_over_their_own_spacing()
    {
        var t = Loaded();
        Waffle(t.F, t.Slab, spacing: 0.5, more: new JsonObject { ["ribSpacing2"] = 0.6 });
        var surface = Surface(t.F, t.Slab);
        var layers = Q(t.F, "reinforcement", new JsonObject { ["id"] = t.Slab })["surfaces"]!.AsArray().Single()!.AsObject();
        var x = Val(Check(surface, "concrete.ribBars:x"), "As bottom");
        var y = Val(Check(surface, "concrete.ribBars:y"), "As bottom");
        Assert.True(x > 0.2 && y > 0.2, $"As bottom {x} and {y} cm² a rib");
        Assert.Equal(x / 0.5, (double)layers["asxBottom"]!, 2);
        Assert.Equal(y / 0.6, (double)layers["asyBottom"]!, 2);
    }

    [Fact]
    public void A_ribs_moment_is_never_less_than_the_one_way_ribs_for_the_slabs_twisting_moment_is_added_to_it()
    {
        // Wood–Armer adds |mxy| to the moment a way carries, so a rib along x of the waffle reads at least the one-way rib's moment (the slab's
        // mx times the spacing) at every node; the unit tests hold the twisting alone and the sums.
        var t = Loaded();
        Design(t.F, t.Slab, new JsonObject { ["ribSpacing"] = 0.5, ["ribWidth"] = 0.1, ["ribFlange"] = 0.05, ["ribAngle"] = 0 });
        var oneWay = Val(Check(Surface(t.F, t.Slab), "concrete.ribBars"), "MEd sag");
        Design(t.F, t.Slab, new JsonObject { ["ribWays"] = "two" });
        var waffle = Val(Check(Surface(t.F, t.Slab), "concrete.ribBars:x"), "MEd sag");
        Assert.True(oneWay > 1, $"sagging {oneWay}");
        Assert.True(waffle >= oneWay - 1e-9, $"waffle {waffle} against one-way {oneWay}");
    }

    [Fact]
    public void Stating_ribs_both_ways_changes_no_weight_or_stiffness_so_the_beams_carry_what_they_carried()
    {
        var t = Loaded();
        double BeamMoment() => Val(Check(Q(t.F, "check", new JsonObject { ["id"] = t.Beams[0] })["members"]!.AsArray()[0]!.AsObject(), "concrete.bending"), "MEd");
        var before = BeamMoment();
        Waffle(t.F, t.Slab);
        Assert.Equal(before, BeamMoment(), 9);
    }

    [Fact]
    public void A_waffle_says_in_its_notes_that_it_is_a_solid_shell_with_wood_armer_moments_and_what_it_leaves_out()
    {
        var t = Loaded();
        Waffle(t.F, t.Slab);
        var notes = Notes(Surface(t.F, t.Slab)).ToList();
        Assert.Contains(notes, n => n.StartsWith("A two-way (waffle) ribbed floor") && n.Contains("solid slab") && n.Contains("Wood–Armer") && n.Contains("solid zones") && n.Contains("punching (6.4)"));
        Assert.DoesNotContain(notes, n => n.StartsWith("A one-way ribbed floor"));
    }

    [Fact]
    public void A_slab_whose_second_layer_of_bars_has_no_lever_arm_is_a_one_way_floor_still_but_a_waffle_only_as_a_solid_slab()
    {
        // A 78 mm cover, an 8 mm stirrup and half a 16 mm bar are 94 mm from a face of the 200 mm slab: d = 106 mm is over d' = 94 mm for the
        // first layer, but the second layer's bars, a 16 mm bar higher (110 mm from the face), have d = 90 mm, under d'.
        var t = Loaded();
        t.F.Run("analysis.setDesign", new JsonObject { ["cover"] = 0.078 });
        Design(t.F, t.Slab, new JsonObject { ["ribSpacing"] = 0.5, ["ribWidth"] = 0.1, ["ribFlange"] = 0.05 });
        Assert.NotEmpty(Keys(Surface(t.F, t.Slab)).Intersect(OneWayKeys));
        Design(t.F, t.Slab, new JsonObject { ["ribWays"] = "two" });
        var waffle = Surface(t.F, t.Slab);
        Assert.DoesNotContain(Keys(waffle), k => k.StartsWith("concrete.rib"));
        Assert.Contains(Notes(waffle), n => n.Contains("too shallow") && n.Contains("second layer") && n.Contains("200 mm") && n.Contains("110 mm"));
    }

    /// <summary>The 6 × 4 m floor with a 400 × 400 column in its middle on its own footing, no beam on it: where the solid slab is checked for punching.</summary>
    static AnalysisRunTests.Frame OnAColumn()
    {
        var t = Loaded();
        var type = (string)t.F.Run("structure.createColumnType", new JsonObject
        {
            ["name"] = "C40x40", ["section"] = new JsonObject { ["kind"] = "rectangle", ["width"] = 0.4, ["depth"] = 0.4 }, ["material"] = AnalysisRunTests.Concrete,
        })!["id"]!;
        t.F.Run("structure.addColumn", new JsonObject { ["storeyId"] = t.Ground, ["x"] = 3, ["y"] = 2, ["typeId"] = type });
        t.F.Run("structure.addPadFooting", new JsonObject { ["storeyId"] = t.Ground, ["x"] = 3, ["y"] = 2 });
        return t;
    }

    [Fact]
    public void A_waffle_on_a_column_keeps_the_crack_and_punching_rows_as_not_verified_as_the_one_way_floor_does()
    {
        var t = OnAColumn();
        var solid = Surface(t.F, t.Slab)["checks"]!.AsArray().Select(c => c!.AsObject()).Where(c => ((string)c["key"]!).StartsWith("concrete.punching") || (string)c["key"]! == "concrete.crack").ToList();
        Assert.Equal(2, solid.Count);
        Waffle(t.F, t.Slab);
        var waffle = Surface(t.F, t.Slab)["checks"]!.AsArray().Select(c => c!.AsObject()).Where(c => ((string)c["key"]!).StartsWith("concrete.punching") || (string)c["key"]! == "concrete.crack").ToList();
        Assert.Equal(solid.Select(r => (string)r["key"]!).Order(), waffle.Select(r => (string)r["key"]!).Order());
        Assert.All(waffle, r => { Assert.False((bool)r["done"]!); Assert.Contains("not verified", (string)r["note"]!); });
        Assert.Contains((string)Surface(t.F, t.Slab)["governing"]!["key"]!, WaffleKeys);
    }

    [Fact]
    public void The_waffles_design_values_are_the_elements_own_within_their_bounds_and_the_ways_a_choice()
    {
        var t = AnalysisRunTests.Frame6x4();
        JsonArray Ids() => new(t.Slab);
        foreach (var (key, bad) in new (string, double)[] { ("ribSpacing2", 0.01), ("ribSpacing2", 5), ("ribWidth2", 0.001), ("ribWidth2", 2), ("ribSpan2", 0.1), ("ribSpan2", 51) })
            Assert.Throws<CommandException>(() => t.F.Run("analysis.setDesign", new JsonObject { ["ids"] = Ids(), [key] = bad }));
        Assert.Throws<CommandException>(() => t.F.Run("analysis.setDesign", new JsonObject { ["ids"] = Ids(), ["ribWays"] = "three" }));
        // A slab's own, never the project's.
        Assert.Throws<CommandException>(() => t.F.Run("analysis.setDesign", new JsonObject { ["ribWays"] = "two" }));
        t.F.Run("analysis.setDesign", new JsonObject { ["ids"] = Ids(), ["ribWays"] = "two", ["ribSpacing2"] = 0.6, ["ribWidth2"] = 0.12, ["ribSpan2"] = 3.5 });
        var own = (JsonObject)t.F.Model.Get(t.Slab)!.Attrs[DesignSettings.Key]!;
        Assert.Equal("two", (string)own["ribWays"]!);
        Assert.Equal(0.6, (double)own["ribSpacing2"]!, 9);
        Assert.Equal(0.12, (double)own["ribWidth2"]!, 9);
        Assert.Equal(3.5, (double)own["ribSpan2"]!, 9);
    }
}
