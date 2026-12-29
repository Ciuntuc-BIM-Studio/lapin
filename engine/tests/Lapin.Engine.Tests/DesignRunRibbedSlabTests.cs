using System.Text.Json.Nodes;
using Lapin.Analysis;
using Lapin.Analysis.Design;
using Lapin.Analysis.Solver;
using Lapin.Architecture;
using Lapin.Architecture.Roofs;
using Lapin.Model;
using Lapin.Platform;
using Lapin.Platform.Analysis;

namespace Lapin.Engine.Tests;

/// <summary>
/// A slab that states its ribs gets the one-way ribbed floor's checks of issue #120 (EN 1992-1-1 5.3.1(6), 6.1, 6.2.2, 7.4.2(2)) in
/// its Checks, in place of the solid slab's, on the 6 × 4 m floor of the S1 tests: the floor's weight and stiffness are as before
/// (the owner's choice: rib checks only), so the moments the ribs take are the solid slab's moments a metre, times the rib spacing.
/// The numbers the clauses give for a rib are in <see cref="Ec2RibbedSlabTests"/>; these tests are the wiring.
/// </summary>
public class DesignRunRibbedSlabTests
{
    static readonly string[] RibKeys = ["concrete.ribConditions", "concrete.ribBars", "concrete.ribShear", "concrete.ribDeflection"];
    static readonly string[] SolidKeys = ["concrete.shellBars", "concrete.slabShear", "concrete.crack"];

    static JsonObject Q(Fixture f, string q, JsonObject? a = null) => f.Session.Query($"analysis.{q}", a ?? [])!.AsObject();

    static JsonObject Surface(Fixture f, string slab) => Q(f, "check", new JsonObject { ["id"] = slab })["surfaces"]!.AsArray()[0]!.AsObject();

    static IEnumerable<string> Keys(JsonObject surface) => surface["checks"]!.AsArray().Select(c => (string)c!["key"]!);

    static JsonObject Check(JsonObject surface, string key) => surface["checks"]!.AsArray().Select(c => c!.AsObject()).Single(c => (string?)c["key"] == key);

    static double Val(JsonObject check, string name) => (double)check["values"]!.AsArray().Single(v => (string?)v!["name"] == name)!["value"]!;

    static AnalysisRunTests.Frame Loaded()
    {
        var t = AnalysisRunTests.Frame6x4();
        t.F.Run("analysis.addAreaLoad", new JsonObject { ["storeyId"] = t.First, ["points"] = AnalysisRunTests.Rect(0, 0, 6, 4), ["value"] = 5 });
        return t;
    }

    static void Ribs(Fixture f, string slab, double spacing = 0.5, double width = 0.1, double flange = 0.05, double? angle = null) =>
        f.Run("analysis.setDesign", new JsonObject
        {
            ["ids"] = new JsonArray(slab), ["ribSpacing"] = spacing, ["ribWidth"] = width, ["ribFlange"] = flange, ["ribAngle"] = angle,
        });

    [Fact]
    public void A_slab_that_states_its_ribs_gets_the_rib_checks_in_place_of_the_solid_slabs_and_one_that_does_not_keeps_them()
    {
        var t = Loaded();
        var solid = Surface(t.F, t.Slab);
        Assert.Subset(Keys(solid).ToHashSet(), SolidKeys.Take(2).ToHashSet());
        Assert.Empty(Keys(solid).Intersect(RibKeys));

        // 500 mm apart, 100 mm wide ribs under a 50 mm flange, in the 200 mm slab: 150 mm below the flange against 4 × 100 mm.
        Ribs(t.F, t.Slab);
        var ribbed = Surface(t.F, t.Slab);
        Assert.Equal(RibKeys.OrderBy(k => k), Keys(ribbed).Intersect(RibKeys).OrderBy(k => k));
        Assert.Empty(Keys(ribbed).Intersect(SolidKeys.Take(2)));
        Assert.Equal(0.5, Val(Check(ribbed, "concrete.ribBars"), "s"), 9);
        Assert.Equal(0.1, Val(Check(ribbed, "concrete.ribBars"), "bw"), 9);
        Assert.Equal(0.05, Val(Check(ribbed, "concrete.ribBars"), "hf"), 9);

        // A slab that names some of the numbers and not all is checked as a solid slab, and says why.
        Ribs(t.F, t.Slab, flange: 0.05);
        t.F.Run("analysis.setDesign", new JsonObject { ["ids"] = new JsonArray(t.Slab), ["ribFlange"] = null });
        var partial = Surface(t.F, t.Slab);
        Assert.Empty(Keys(partial).Intersect(RibKeys));
        Assert.Contains(partial["checks"]!.AsArray().Select(c => (string?)c!["key"]), k => k == "concrete.shellBars");
        Assert.Contains(partial["notes"]!.AsArray().Select(n => (string)n!), n => n.Contains("ribs") && n.Contains("spacing, width and flange"));

        // Taking the values off puts the slab back as it was.
        t.F.Run("analysis.setDesign", new JsonObject { ["ids"] = new JsonArray(t.Slab), ["ribSpacing"] = null, ["ribWidth"] = null });
        Assert.Equal(Keys(solid), Keys(Surface(t.F, t.Slab)));
    }

    [Fact]
    public void A_ribs_moment_is_the_slabs_moment_a_metre_times_the_rib_spacing()
    {
        // The floor is a solid shell as before (the owner's choice), so its moments a metre are the same whatever the ribs say: the
        // envelope's least mx is the sagging of a rib along x, −least × s, and the largest the hogging. The check rounds to four places.
        var t = Loaded();
        var mx = Q(t.F, "contours", new JsonObject { ["envelope"] = "uls", ["quantity"] = "mx", ["shellId"] = t.Slab });
        var sag = -(double)mx["min"]!;
        var hog = Math.Max(0, (double)mx["max"]!);
        Assert.True(sag > 1, $"sagging {sag}");
        foreach (var s in new[] { 0.5, 0.25 })
        {
            Ribs(t.F, t.Slab, spacing: s, width: 0.1, flange: 0.05, angle: 0);
            var bars = Check(Surface(t.F, t.Slab), "concrete.ribBars");
            Assert.Equal(sag * s, Val(bars, "MEd sag"), 3);
            Assert.Equal(hog * s, Val(bars, "MEd hog"), 3);
        }
    }

    [Fact]
    public void A_rib_takes_the_moment_of_the_way_it_lies_along_x_or_along_y()
    {
        // Ribs along x take the slab's mx, ribs along y its my; the least of each in the envelope is the sagging, whichever way the
        // floor's beams and corners make the two differ. A direction that was ignored would give one of them for both.
        var t = Loaded();
        double Least(string quantity) => -(double)Q(t.F, "contours", new JsonObject { ["envelope"] = "uls", ["quantity"] = quantity, ["shellId"] = t.Slab })["min"]!;
        double Sag(double angle)
        {
            Ribs(t.F, t.Slab, spacing: 1.0, width: 0.2, flange: 0.05, angle: angle);
            return Val(Check(Surface(t.F, t.Slab), "concrete.ribBars"), "MEd sag");
        }
        Assert.Equal(Least("mx"), Sag(0), 3);
        Assert.Equal(Least("my"), Sag(90), 3);
        Assert.NotEqual(Sag(0), Sag(90), 2);
        // 180° is 0°: a rib has a line, not an arrow.
        Assert.Equal(Sag(0), Sag(180), 9);
    }

    [Fact]
    public void A_ribs_bars_are_reported_a_metre_of_slab_in_the_layer_of_the_way_the_ribs_run()
    {
        // The bars a rib needs sit one to a spacing, so the slab's layer a metre is the rib's bars over its spacing: the rib's cm² times
        // 1/s. A layer of the other way carries nothing from the ribs.
        var t = Loaded();
        foreach (var (angle, along, across) in new[] { (0.0, "asxBottom", "asyBottom"), (90.0, "asyBottom", "asxBottom") })
        foreach (var s in new[] { 0.5, 0.25 })
        {
            Ribs(t.F, t.Slab, spacing: s, width: 0.1, flange: 0.05, angle: angle);
            var surface = Surface(t.F, t.Slab);
            var perRib = Val(Check(surface, "concrete.ribBars"), "As bottom");
            var layers = Q(t.F, "reinforcement", new JsonObject { ["id"] = t.Slab })["surfaces"]!.AsArray().Single()!.AsObject();
            Assert.True(perRib > 0.2, $"As bottom {perRib} cm² a rib at {s} m");
            Assert.Equal(perRib / s, (double)layers[along]!, 2);
            Assert.Equal(0, (double)layers[across]!, 9);
        }
    }

    [Fact]
    public void Stating_the_ribs_changes_no_weight_or_stiffness_so_the_beams_carry_what_they_carried()
    {
        var t = Loaded();
        double BeamMoment() => Val(Check(Q(t.F, "check", new JsonObject { ["id"] = t.Beams[0] })["members"]!.AsArray()[0]!.AsObject(), "concrete.bending"), "MEd");
        var before = BeamMoment();
        Ribs(t.F, t.Slab);
        Assert.Equal(before, BeamMoment(), 9);
    }

    [Fact]
    public void The_conditions_row_reads_the_clauses_limits_and_goes_red_past_them_and_grey_where_a_cross_rib_is_not_stated()
    {
        var t = Loaded();
        Ribs(t.F, t.Slab, spacing: 0.5, width: 0.1, flange: 0.05);
        var row = Check(Surface(t.F, t.Slab), "concrete.ribConditions");
        // The cross ribs are not stated, so the fourth condition is not read: the row says so and is not verified (an orientation only).
        Assert.False((bool)row["done"]!);
        Assert.DoesNotContain(row["values"]!.AsArray(), v => ((string)v!["name"]!).StartsWith("cross rib"));
        Assert.Contains("cross ribs", (string)row["note"]!);
        // Stated 3.9 m on, in the 200 mm slab: the limit is 10 × 0.2 = 2 m, so the row fails with 1.95.
        t.F.Run("analysis.setDesign", new JsonObject { ["ids"] = new JsonArray(t.Slab), ["ribTransverse"] = 3.9 });
        var over = Check(Surface(t.F, t.Slab), "concrete.ribConditions");
        Assert.True((bool)over["done"]!);
        Assert.False((bool)over["ok"]!);
        Assert.Equal(1.95, (double)over["utilisation"]!, 4);
        // Ribs 1.6 m apart break the first: 1.6/1.5, the worst of the rows.
        Ribs(t.F, t.Slab, spacing: 1.6, width: 0.1, flange: 0.15);
        t.F.Run("analysis.setDesign", new JsonObject { ["ids"] = new JsonArray(t.Slab), ["ribTransverse"] = 1.5 });
        var wide = Check(Surface(t.F, t.Slab), "concrete.ribConditions");
        Assert.False((bool)wide["ok"]!);
        Assert.Equal(1.6 / 1.5, (double)wide["utilisation"]!, 4);
    }

    [Fact]
    public void A_condition_the_ribs_already_fail_makes_the_conditions_row_a_finding_though_the_cross_ribs_are_not_stated()
    {
        // Ribs 1.6 m apart break 5.3.1(6) whatever the cross ribs are: the row is a known failure (1.6/1.5), so it counts as read, goes red and
        // is not greyed as "not verified". Only a row that passes the conditions it reads is left unverified for the one it cannot.
        var t = Loaded();
        Ribs(t.F, t.Slab, spacing: 1.6, width: 0.1, flange: 0.15);
        var row = Check(Surface(t.F, t.Slab), "concrete.ribConditions");
        Assert.True((bool)row["done"]!);
        Assert.False((bool)row["ok"]!);
        Assert.Equal(1.6 / 1.5, (double)row["utilisation"]!, 4);
        Assert.DoesNotContain(row["values"]!.AsArray(), v => ((string)v!["name"]!).StartsWith("cross rib"));
    }

    [Fact]
    public void A_slab_too_shallow_for_its_bars_is_checked_as_a_solid_slab_and_the_note_says_so()
    {
        // 90 mm cover, a 8 mm stirrup and half a 16 mm bar take 106 mm from a face of the 200 mm slab: d = 94 mm is under d' = 106 mm, so a
        // rib has no lever arm between its bars. The slab keeps its solid rows and says why, and the run does not fail.
        var t = Loaded();
        t.F.Run("analysis.setDesign", new JsonObject { ["cover"] = 0.09 });
        Ribs(t.F, t.Slab);
        var surface = Surface(t.F, t.Slab);
        Assert.Empty(Keys(surface).Intersect(RibKeys));
        Assert.Contains(surface["notes"]!.AsArray().Select(n => (string)n!), n => n.Contains("too shallow") && n.Contains("200 mm") && n.Contains("106 mm"));
    }

    [Theory]
    [InlineData(0.0, true)]
    [InlineData(90.0, true)]
    [InlineData(180.0, true)]
    [InlineData(30.0, false)]
    [InlineData(45.0, false)]
    [InlineData(135.0, false)]
    public void Ribs_are_designed_along_x_or_along_y_and_an_oblique_way_is_checked_as_a_solid_slab_with_a_note(double angle, bool ribbed)
    {
        // A slab reports its bars in its x and y layers, so a rib at 30° would have its bars filed in a layer along neither of them. Until
        // the output carries the ribs' direction, such a floor is checked as a solid slab and the note names the angle.
        var t = Loaded();
        Ribs(t.F, t.Slab, angle: angle);
        var surface = Surface(t.F, t.Slab);
        Assert.Equal(ribbed, Keys(surface).Intersect(RibKeys).Any());
        if (!ribbed)
            Assert.Contains(surface["notes"]!.AsArray().Select(n => (string)n!), n => n.Contains("ribs run at " + angle + "°") && n.Contains("along x or along y"));
    }

    [Fact]
    public void A_floors_shear_is_per_rib_and_its_deflection_is_the_span_the_ribs_lie_along()
    {
        var t = Loaded();
        Ribs(t.F, t.Slab, spacing: 0.5, width: 0.1, flange: 0.05, angle: 0);
        var ribbed = Surface(t.F, t.Slab);
        var shear = Check(ribbed, "concrete.ribShear");
        Assert.Equal((double)shear["utilisation"]!, Val(shear, "VEd") / Val(shear, "VRd,c"), 3);
        // Along x the ribs run the slab's whole 6.3 m (the outline reaches 150 mm past the beams); along y 4.3 m: the length the span is
        // read from unless the owner gives one.
        var l = Val(Check(ribbed, "concrete.ribDeflection"), "L");
        Assert.Equal(6.3, l, 6);
        Ribs(t.F, t.Slab, spacing: 0.5, width: 0.1, flange: 0.05, angle: 90);
        Assert.Equal(4.3, Val(Check(Surface(t.F, t.Slab), "concrete.ribDeflection"), "L"), 6);
        t.F.Run("analysis.setDesign", new JsonObject { ["ids"] = new JsonArray(t.Slab), ["ribSpan"] = 4.0 });
        var given = Check(Surface(t.F, t.Slab), "concrete.ribDeflection");
        Assert.Equal(4.0, Val(given, "L"), 6);
        // b/bw = 5, so the limit carries 7.4.2(2)'s 0.8: the simply supported span's K of 1.0 over its eq. 7.16 bracket.
        Assert.Equal(5.0, Val(given, "b/bw"), 6);
        Assert.Equal((double)given["utilisation"]!, Val(given, "L/d") / Val(given, "limit"), 3);
    }

    [Fact]
    public void A_joist_and_block_floor_gives_its_own_ribs_to_the_check_and_an_owners_value_wins_over_the_floor_types()
    {
        var t = Loaded();
        var spec = BeamBlockSpec.Default;
        var type = t.F.Model.OfClass(IfcClass.SlabType).Single();
        t.F.Run("architecture.updateSlabType", new JsonObject { ["id"] = type.Id, ["beamBlock"] = spec.ToJson() });
        // The analytical shell is still the type's solid core (the owner's choice), and carries the joists' way, the rib every
        // 625 mm, the 160 mm joist foot between the blocks, the 60 mm topping and the blocks that stay in the slab.
        var shell = AnalysisRun.Of(t.F.Session.Reader).Problem.Model.Shells.Single(s => s.Source.SourceId == t.Slab).Source;
        Assert.Equal(spec.Depth, shell.Thickness, 9);
        Assert.NotNull(shell.Ribs);
        Assert.Equal(spec.Spacing, shell.Ribs!.Spacing, 9);
        Assert.Equal(spec.RibWidth, shell.Ribs.Width, 9);
        Assert.Equal(spec.Topping, shell.Ribs.Flange, 9);
        Assert.True(shell.Ribs.PermanentBlocks);
        // The outline is wider along x than along y, so the joists run the short way, along y: 90°.
        Assert.Equal(90, shell.Ribs.Angle, 6);
        var floor = Surface(t.F, t.Slab);
        Assert.Equal(RibKeys.OrderBy(k => k), Keys(floor).Intersect(RibKeys).OrderBy(k => k));
        var bars = Check(floor, "concrete.ribBars");
        Assert.Equal(spec.Spacing, Val(bars, "s"), 9);
        Assert.Equal(spec.RibWidth, Val(bars, "bw"), 9);
        Assert.Equal(spec.Topping, Val(bars, "hf"), 9);
        Assert.Equal(4.3, Val(Check(floor, "concrete.ribDeflection"), "L"), 6);
        // The blocks stay, so the flange's least is a tenth of the clear distance or 40 mm, not 50 (5.3.1(6)).
        var clearTenth = 0.1 * (spec.Spacing - spec.RibWidth);
        Assert.Equal(Math.Max(clearTenth, 0.04), Val(Check(floor, "concrete.ribConditions"), "hf,min"), 4);
        // An owner's number on the slab wins over the type's, one at a time; the others stay the type's.
        t.F.Run("analysis.setDesign", new JsonObject { ["ids"] = new JsonArray(t.Slab), ["ribSpacing"] = 0.5 });
        var own = Check(Surface(t.F, t.Slab), "concrete.ribBars");
        Assert.Equal(0.5, Val(own, "s"), 9);
        Assert.Equal(spec.RibWidth, Val(own, "bw"), 9);
        // The owner can say there are no permanent blocks, whatever the type's: the 50 mm least flange then holds.
        t.F.Run("analysis.setDesign", new JsonObject { ["ids"] = new JsonArray(t.Slab), ["ribBlocks"] = "no" });
        Assert.Equal(Math.Max(0.1 * (0.5 - spec.RibWidth), 0.05), Val(Check(Surface(t.F, t.Slab), "concrete.ribConditions"), "hf,min"), 4);
    }

    [Fact]
    public void A_joist_floors_note_says_its_joists_are_designed_as_plain_reinforced_concrete_ribs_and_a_slab_with_stated_ribs_has_no_such_note()
    {
        // Review of the contribution: the rib checks are a reinforced-concrete rib's (6.1 on the T-section, 6.2.2 without links), which does
        // not suit the prestressed joists of EN 15037 that a beam-and-block floor is often made of. A floor type's ribs say so; a slab whose
        // owner states ribs of its own says nothing of joists.
        var stated = Loaded();
        Ribs(stated.F, stated.Slab);
        Assert.DoesNotContain(Surface(stated.F, stated.Slab)["notes"]!.AsArray().Select(n => (string)n!), n => n.Contains("EN 15037"));

        var joists = Loaded();
        var type = joists.F.Model.OfClass(IfcClass.SlabType).Single();
        joists.F.Run("architecture.updateSlabType", new JsonObject { ["id"] = type.Id, ["beamBlock"] = BeamBlockSpec.Default.ToJson() });
        var notes = Surface(joists.F, joists.Slab)["notes"]!.AsArray().Select(n => (string)n!).ToList();
        Assert.Contains(notes, n => n.Contains("beam-and-block") && n.Contains("plain reinforced-concrete ribs") && n.Contains("prestressed joists (EN 15037)"));
    }

    [Fact]
    public void The_ribs_design_values_are_the_elements_own_within_their_bounds()
    {
        var t = AnalysisRunTests.Frame6x4();
        // A node belongs to one parent, so each call names the slab in an array of its own.
        JsonArray Ids() => new(t.Slab);
        foreach (var (key, bad) in new (string, double)[] { ("ribSpacing", 0.01), ("ribSpacing", 5), ("ribWidth", 0.001), ("ribFlange", 1), ("ribAngle", 181), ("ribSpan", 0.1), ("ribTransverse", 100) })
            Assert.Throws<CommandException>(() => t.F.Run("analysis.setDesign", new JsonObject { ["ids"] = Ids(), [key] = bad }));
        // Not the project's: a slab's ribs are the slab's own.
        Assert.Throws<CommandException>(() => t.F.Run("analysis.setDesign", new JsonObject { ["ribSpacing"] = 0.5 }));
        t.F.Run("analysis.setDesign", new JsonObject { ["ids"] = Ids(), ["ribSpacing"] = 0.5, ["ribBlocks"] = "yes" });
        Assert.Equal(0.5, (double)((JsonObject)t.F.Model.Get(t.Slab)!.Attrs[DesignSettings.Key]!)["ribSpacing"]!, 9);
        Assert.Throws<CommandException>(() => t.F.Run("analysis.setDesign", new JsonObject { ["ids"] = Ids(), ["ribBlocks"] = "maybe" }));
    }

    /// <summary>The 6 × 4 m floor with a 400 × 400 column in its middle on its own footing, no beam on it: a flat slab's interior column, where the solid slab is checked for punching.</summary>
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

    static List<JsonObject> Rows(JsonObject surface, string keyStart) =>
        surface["checks"]!.AsArray().Select(c => c!.AsObject()).Where(c => ((string?)c["key"])!.StartsWith(keyStart)).ToList();

    [Fact]
    public void A_ribbed_slab_on_a_column_keeps_the_columns_punching_row_as_not_verified_instead_of_dropping_it()
    {
        // Review of the contribution: the rib path returned before the punching check (6.4), so a ribbed floor on a column lost its row. The
        // slab does not take punching as a rib (the ribs' bars are not the slab's top mesh at the column), so the row stays, one a column
        // the solid slab would check, not verified. The corner columns of this floor have beams framing in along both ways, where no
        // slab row is made either, so only the middle column has one.
        var t = OnAColumn();
        var solid = Rows(Surface(t.F, t.Slab), "concrete.punching");
        var want = Assert.Single(solid);
        Assert.True((bool)want["done"]!);
        Ribs(t.F, t.Slab);
        var ribbed = Surface(t.F, t.Slab);
        var row = Assert.Single(Rows(ribbed, "concrete.punching"));
        Assert.Equal((string)want["key"]!, (string)row["key"]!);
        Assert.Equal((string)want["name"]!, (string)row["name"]!);
        Assert.EndsWith(" 6.4", (string)row["clause"]!);
        Assert.False((bool)row["done"]!);
        Assert.False((bool)row["ok"]!);
        Assert.Contains("ribbed", (string)row["note"]!);
        Assert.Contains("not verified", (string)row["note"]!);
        // The governing row stays one of the ribs' (an unverified row's utilisation is an orientation only and never the one reported).
        Assert.Contains((string)ribbed["governing"]!["key"]!, RibKeys);
    }

    [Fact]
    public void A_ribbed_slab_without_a_column_on_it_has_no_punching_row()
    {
        var t = Loaded();
        Ribs(t.F, t.Slab);
        Assert.Empty(Rows(Surface(t.F, t.Slab), "concrete.punching"));
    }

    [Fact]
    public void A_ribbed_slabs_crack_width_is_a_not_verified_row_where_the_solid_slab_has_one()
    {
        // Review of the contribution: the rib path left out the crack width (7.3.4) too. The ribs' crack width is not worked out here, so
        // where the solid slab shows its row (the quasi-permanent combinations exist) the ribbed one shows it not verified, naming the ribs.
        var t = Loaded();
        var solid = Rows(Surface(t.F, t.Slab), "concrete.crack");
        Assert.Single(solid);
        Ribs(t.F, t.Slab);
        var ribbed = Surface(t.F, t.Slab);
        var row = Assert.Single(Rows(ribbed, "concrete.crack"));
        Assert.Equal("Crack width", (string)row["name"]!);
        Assert.Contains("7.3.4", (string)row["clause"]!);
        Assert.False((bool)row["done"]!);
        Assert.False((bool)row["ok"]!);
        Assert.Contains("ribs", (string)row["note"]!);
        Assert.Contains("not verified", (string)row["note"]!);
    }

    [Theory]
    [InlineData(0.0)]
    [InlineData(90.0)]
    public void A_sloping_roof_decks_ribs_are_checked_as_a_solid_slab_with_a_note_whichever_way_they_run(double angle)
    {
        // Review of the contribution: a roof's deck is a slab too, but its shell's axes run along its slope (a plane of a hip roof has its own),
        // so the plan's x and y that the ribs' forces, spans and bars are read in are not the shell's, and one span does not hold for the deck's
        // planes. A 10 × 6 m house under a 30° gable roof with no framing, its deck of C25/30, rises tan 30° = 0.57735 a metre of plan: its
        // ribs are not checked as ribs, and its solid rows and the note say so.
        var f = LoadCaseTests.F();
        (double, double)[] o = [(0, 0), (10, 0), (10, 6), (0, 6)];
        var walls = Enumerable.Range(0, 4).Select(i => f.Wall(o[i].Item1, o[i].Item2, o[(i + 1) % 4].Item1, o[(i + 1) % 4].Item2)).ToList();
        foreach (var w in walls) f.Run("element.setParam", new JsonObject { ["id"] = w, ["pset"] = "Pset_WallCommon", ["name"] = "LoadBearing", ["value"] = true });
        var pts = new JsonArray(o.Select(p => (JsonNode)new JsonArray(p.Item1, p.Item2)).ToArray());
        var roof = (string)f.Run("architecture.addRoof", new JsonObject { ["storeyId"] = f.Storey, ["points"] = pts, ["style"] = "ro_saxon" })!["id"]!;
        f.Run("architecture.updateRoof", new JsonObject { ["id"] = roof, ["attrs"] = new JsonObject { ["structure"] = "none", ["pitch"] = 30, [RoofCoverings.DeckKey] = AnalysisRunTests.Concrete } });
        f.Run("analysis.defaultCases", []);
        var deck = AnalysisRun.Of(f.Session.Reader).Problem.Model.Shells.Where(x => x.Source.SourceId == roof).Select(x => x.Source).ToList();
        Assert.All(deck, d => Assert.Equal(Math.Tan(Math.PI / 6), Math.Abs(d.Gradient.Y), 5));
        f.Run("analysis.setDesign", new JsonObject { ["ids"] = new JsonArray(roof), ["ribSpacing"] = 0.5, ["ribWidth"] = 0.1, ["ribFlange"] = 0.05, ["ribAngle"] = angle });
        var surface = Q(f, "check", new JsonObject { ["id"] = roof })["surfaces"]!.AsArray().Single()!.AsObject();
        Assert.Empty(Keys(surface).Intersect(RibKeys));
        Assert.Empty(SolidKeys.Except(Keys(surface)));
        Assert.Contains(surface["notes"]!.AsArray().Select(n => (string)n!), n => n.Contains("The slab slopes") && n.Contains("checked as a solid slab"));
    }
}
