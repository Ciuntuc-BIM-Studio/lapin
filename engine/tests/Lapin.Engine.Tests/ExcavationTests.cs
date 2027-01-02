using System.Text;
using System.Text.Json.Nodes;
using Lapin.Architecture;
using Lapin.Civil;
using Lapin.Geometry;
using Lapin.Ifc;
using Lapin.Model;
using Lapin.Phases;
using Lapin.Platform;
using Lapin.SiteWorks;
using Lapin.Structure;

namespace Lapin.Engine.Tests;

/// <summary>
/// Foundations under the ground floor's walls and the excavations dug for them (decision 5253). The numbers are worked out by
/// hand in each test: the standard strip foundation is a 0,60 × 0,40 m footing under a 1,40 m stem 0,425 m thick, its bottom
/// 1,80 m under its storey's level.
/// </summary>
public class ExcavationTests
{
    static Fixture Site()
    {
        var f = new Fixture(new ArchitectureModule(), new StructureModule(), new PhasesModule(), new CivilModule(), new SiteWorksModule());
        f.Run("storey.update", new JsonObject { ["id"] = f.Storey, ["name"] = "Ground floor", ["elevation"] = 0, ["height"] = 3 });
        return f;
    }

    static IReadOnlyDictionary<string, double> Q(Fixture f, string id) =>
        f.Session.Quantities(id).SelectMany(s => s.Quantities).GroupBy(q => q.Name).ToDictionary(g => g.Key, g => g.First().Value);

    static string[] Ids(JsonNode? r, string key = "ids") => ((JsonArray)r![key]!).Select(x => (string)x!).ToArray();

    /// <summary>A wall 0,40 m thick: 0,10 m of insulation outside (on its left), a 0,25 m brick core, 0,05 m of plaster: its core's centre 0,025 m left of its axis.</summary>
    static string AsymmetricWall(Fixture f) => (string)f.Run("architecture.createWallType", new JsonObject
    {
        ["name"] = "Brick 250 + EPS 100",
        ["layers"] = new JsonArray(
            new JsonObject { ["material"] = "EPS", ["thickness"] = 0.10 },
            new JsonObject { ["material"] = "Brick", ["thickness"] = 0.25, ["core"] = true },
            new JsonObject { ["material"] = "Plaster", ["thickness"] = 0.05 }),
    })!["id"]!;

    static string Strip(Fixture f, double x1, double y1, double x2, double y2) =>
        (string)f.Run("structure.addStripFooting", new JsonObject { ["storeyId"] = f.Storey, ["x1"] = x1, ["y1"] = y1, ["x2"] = x2, ["y2"] = y2 })!["id"]!;

    /// <summary>How far a point is from the line through a and b.</summary>
    static double Off(Vec2 p, Vec2 a, Vec2 b) => Math.Abs(Vec2.Cross((b - a).Normalized(), p - a));

    static (Vec3 Min, Vec3 Max) Bounds(Fixture f, string id) => Measure.Bounds(f.Session.Geometry(id)!.Parts.Select(p => p.Solid))!.Value;

    [Fact]
    public void Foundations_go_under_the_walls_cores_meet_at_the_corners_and_stand_up_to_the_walls_base()
    {
        var f = Site();
        var type = AsymmetricWall(f);
        // A 10 × 8 m house drawn anticlockwise, and an inner wall across it at x = 4 (a T at each end).
        var walls = new[] { f.Wall(0, 0, 10, 0, type), f.Wall(10, 0, 10, 8, type), f.Wall(10, 8, 0, 8, type), f.Wall(0, 8, 0, 0, type), f.Wall(4, 0, 4, 8, type) };
        var r = f.Run("structure.footingsUnderWalls", new JsonObject());
        var ids = Ids(r);
        Assert.Equal(5, ids.Length);
        var m = f.Model;
        for (var i = 0; i < walls.Length; i++)
        {
            var w = m.Get(walls[i])!;
            var fo = m.OfClass(IfcClass.Footing).Single(x => x.Str(FootingsUnderWalls.Key) == walls[i]);
            // The wall's core centre line: its axis moved across to the middle of its core band.
            var bands = LayerSets.BandsOf(m, w.Id)!;
            var core = bands.First(b => b.Core);
            var y = (core.From + core.To) / 2;
            var (ws, we) = (Joins.Start(w), Joins.End(w));
            var left = (we - ws).Normalized().Perp;
            var (cs, ce) = (ws + left * y, we + left * y);
            var (fs, fe) = (Joins.Start(fo), Joins.End(fo));
            // On the core's centre line, within a millimetre (well within: to the float).
            Assert.True(Off(fs, cs, ce) < 1e-6 && Off(fe, cs, ce) < 1e-6, $"footing {i} off the core's centre: {Off(fs, cs, ce)}, {Off(fe, cs, ce)}");
            // The stem's core band centred on the footing's axis, so under the wall's core.
            var stemCore = LayerSets.BandsOf(m, fo.Id)!.First(b => b.Core);
            Assert.Equal(0, (stemCore.From + stemCore.To) / 2, 6);
            // The top at the wall's base (±0,00), the bottom 1,80 m under it.
            var (min, max) = Bounds(f, fo.Id);
            Assert.Equal(0, max.Z, 3);
            Assert.Equal(-1.8, min.Z, 3);
        }
        // The corners: two foundations' axes end where the walls' core centre lines cross (each 0,025 m left of its wall's axis).
        Entity Under(int k) => m.OfClass(IfcClass.Footing).Single(x => x.Str(FootingsUnderWalls.Key) == walls[k]);
        Assert.True((Joins.End(Under(0)) - Joins.Start(Under(1))).Length < 1e-6);
        Assert.True((Joins.End(Under(3)) - Joins.Start(Under(0))).Length < 1e-6);
        // The inner wall's foundation ends on the outer ones' core lines (a T), not short of them.
        var inner = Under(4);
        var bottomCore = Joins.Start(Under(0)).Y;
        Assert.Equal(bottomCore, Joins.Start(inner).Y, 6);
        // They are joined, as walls are: four corners and two T's.
        Assert.True(Joins.Of(m, inner.Id).Count() >= 2);
        Assert.True(Joins.Of(m, Under(0).Id).Count() >= 2);
    }

    [Fact]
    public void A_foundation_on_the_storey_below_takes_its_own_offset_so_its_top_stays_at_the_walls_base_and_a_rerun_keeps_its_id()
    {
        var f = Site();
        var wall = f.Wall(0, 0, 6, 0);
        f.Run("storey.create", new JsonObject { ["name"] = "Foundations", ["elevation"] = -1.0, ["height"] = 1 });
        var id = Ids(f.Run("structure.footingsUnderWalls", new JsonObject { ["wallIds"] = new JsonArray(wall) }))[0];
        var fo = f.Model.Get(id)!;
        Assert.Equal("Foundations", Spatial.StoreyOf(f.Model, id)!.Name);
        // −1,00 + (−1,80) + 1,80 = −1,00: one metre up to the wall's base.
        Assert.Equal(1.0, fo.Num("offset"), 9);
        Assert.Equal(0, Bounds(f, id).Max.Z, 3);
        // The wall moved 2 m up: run again, the same foundation follows it.
        f.Run("element.transform", new JsonObject { ["ids"] = new JsonArray(wall), ["op"] = "move", ["by"] = new JsonArray(0, 2) });
        var again = Ids(f.Run("structure.footingsUnderWalls", new JsonObject { ["wallIds"] = new JsonArray(wall) }))[0];
        Assert.Equal(id, again);
        Assert.Equal(2, Joins.Start(f.Model.Get(id)!).Y, 6);
        Assert.Single(f.Model.OfClass(IfcClass.Footing));
    }

    [Fact]
    public void A_single_strip_is_dug_its_working_space_round_it_vertical_when_shored_and_its_volumes_add_up()
    {
        var f = Site();
        var strip = Strip(f, 0, 0, 6, 0);
        var r = f.Run("sitework.excavationFromFoundations", new JsonObject { ["footingIds"] = new JsonArray(strip), ["shoring"] = true });
        var id = Ids(r)[0];
        var e = f.Model.Get(id)!;
        Assert.Equal(Excavations.Class, e.Class);
        Assert.Equal("TRENCH", e.PredefinedType);
        Assert.Equal("IfcEarthworksCut", e.Str("exportAs"));
        Assert.NotNull(e.Str("phaseCreated"));
        Assert.Equal(e.Str("phaseCreated"), e.Str("phaseDemolished"));
        var q = Q(f, id);
        // (6 + 2 × 0,30) × (0,60 + 2 × 0,30) × 1,80 = 6,60 × 1,20 × 1,80.
        Assert.Equal(6.6 * 1.2 * 1.8, q["CutVolume"], 6);
        Assert.Equal(6.6 * 1.2 * 1.8 * 1.25, q["LooseVolume"], 6);
        // The footing 6 × 0,60 × 0,40 and its stem 6 × 0,425 × 1,40, all under the top.
        var occupied = 6 * 0.6 * 0.4 + 6 * 0.425 * 1.4;
        Assert.Equal(occupied, q["OccupiedVolume"], 6);
        Assert.Equal(6.6 * 1.2 * 1.8 - occupied, q["BackfillVolume"], 6);
        Assert.Equal(occupied * 1.25, q["SpoilLooseVolume"], 6);
        Assert.Equal(1.8, q["Depth"], 6);
        Assert.Equal(2 * (6.6 + 1.2) * 1.8, q["ShoringArea"], 6);
        // Battered 0,5: a prismatoid from 6,60 × 1,20 up to 8,40 × 3,00, h/6 (bottom + 4 middle + top).
        f.Run("sitework.updateExcavation", new JsonObject { ["id"] = id, ["shoring"] = false, ["slope"] = 0.5 });
        Assert.Equal(1.8 / 6 * (6.6 * 1.2 + 4 * 7.5 * 2.1 + 8.4 * 3.0), Q(f, id)["CutVolume"], 6);
        // A slope given as an angle: 45° is a batter of 1.
        f.Run("sitework.updateExcavation", new JsonObject { ["id"] = id, ["slopeAngle"] = 45 });
        Assert.Equal(1.0, f.Model.Get(id)!.Num("batter"), 6);
    }

    [Fact]
    public void A_house_is_dug_as_one_ring_of_trenches_square_at_its_corners_and_followed_when_a_footing_moves()
    {
        var f = Site();
        var strips = new[] { Strip(f, 0, 0, 10, 0), Strip(f, 10, 0, 10, 8), Strip(f, 10, 8, 0, 8), Strip(f, 0, 8, 0, 0) };
        var r = f.Run("sitework.excavationFromFoundations", new JsonObject { ["shoring"] = true });
        var ids = Ids(r);
        var id = Assert.Single(ids);
        Assert.Equal("TRENCH", f.Model.Get(id)!.PredefinedType);
        // The ring between 11,20 × 9,20 outside and 8,80 × 6,80 inside, 1,80 m deep.
        var ring = 11.2 * 9.2 - 8.8 * 6.8;
        Assert.Equal(ring * 1.8, Q(f, id)["CutVolume"], 4);
        Assert.Equal(ring, Q(f, id)["TopArea"], 4);
        // The house moved 5 m east: its trench follows it, live, the same volume.
        var x0 = Bounds(f, id).Min.X;
        f.Run("element.transform", new JsonObject { ["ids"] = new JsonArray(strips.Select(x => (JsonNode)x).ToArray()), ["op"] = "move", ["by"] = new JsonArray(5, 0) });
        Assert.Equal(x0 + 5, Bounds(f, id).Min.X, 6);
        Assert.Equal(ring * 1.8, Q(f, id)["CutVolume"], 4);
        // Laid out again, the same excavation.
        Assert.Equal(id, Assert.Single(Ids(f.Run("sitework.excavationFromFoundations", new JsonObject { ["shoring"] = true }))));
        Assert.Single(f.Model.OfClass(Excavations.Class));
    }

    [Fact]
    public void Trenches_that_would_leave_too_little_ground_between_them_are_dug_as_one_pit()
    {
        var f = Site();
        // Two parallel strips 1,50 m apart: their trenches 1,20 m wide leave 0,30 m at the bottom, and at 0,5 their tops overlap.
        var a = Strip(f, 0, 0, 6, 0);
        var b = Strip(f, 0, 1.5, 6, 1.5);
        var id = Ids(f.Run("sitework.excavationFromFoundations", new JsonObject { ["footingIds"] = new JsonArray(a, b), ["slope"] = 0.5 }))[0];
        Assert.Equal("EXCAVATION", f.Model.Get(id)!.PredefinedType);
        Assert.StartsWith("Foundation pit", f.Model.Get(id)!.Name);
        // The pit: the hull of the two bottoms, 6,60 × 2,70, battered 0,9 out each side up to the top.
        Assert.Equal(1.8 / 6 * (6.6 * 2.7 + 4 * 7.5 * 3.6 + 8.4 * 4.5), Q(f, id)["CutVolume"], 4);
        // Shored, the sides vertical: 0,30 m of ground left, more than none but under the 0,60 m berm: still one pit.
        f.Run("sitework.updateExcavation", new JsonObject { ["id"] = id, ["shoring"] = true });
        Assert.Equal(6.6 * 2.7 * 1.8, Q(f, id)["CutVolume"], 4);
        // Asked for trenches: two, apart.
        f.Run("sitework.updateExcavation", new JsonObject { ["id"] = id, ["kind"] = "trench" });
        Assert.Equal(2 * 6.6 * 1.2 * 1.8, Q(f, id)["CutVolume"], 4);
    }

    [Fact]
    public void Two_houses_far_apart_get_one_excavation_each_and_a_topsoil_strip_over_each()
    {
        var f = Site();
        Strip(f, 0, 0, 6, 0);
        Strip(f, 30, 0, 36, 0);
        var r = f.Run("sitework.excavationFromFoundations", new JsonObject { ["shoring"] = true, ["topsoil"] = 0.2, ["margin"] = 1.0 });
        Assert.Equal(2, Ids(r).Length);
        var soil = Ids(r, "topsoilIds");
        Assert.Equal(2, soil.Length);
        Assert.Equal("TOPSOILREMOVAL", f.Model.Get(soil[0])!.PredefinedType);
        // The trench dug from under the topsoil: 1,60 m deep.
        Assert.Equal(6.6 * 1.2 * 1.6, Q(f, Ids(r)[0])["CutVolume"], 6);
        // The strip: the sole's 6 × 0,60 widened by 1 m all round, 0,20 m deep, all of it spoil.
        var topsoil = Q(f, soil[0]);
        Assert.Equal(8 * 2.6 * 0.2, topsoil["CutVolume"], 6);
        Assert.Equal(0, topsoil["BackfillVolume"], 9);
        Assert.Equal(8 * 2.6 * 0.2 * 1.25, topsoil["SpoilLooseVolume"], 6);
    }

    [Fact]
    public void A_dig_starts_from_the_terrain_and_a_pad_is_dug_round_its_lowest_step()
    {
        var f = Site();
        f.Run("civil.addFlatTerrain", new JsonObject { ["storeyId"] = f.Storey, ["x1"] = -30, ["y1"] = -30, ["x2"] = 30, ["y2"] = 30, ["elevation"] = -0.5 });
        var pad = (string)f.Run("structure.addPadFooting", new JsonObject { ["storeyId"] = f.Storey, ["x"] = 0, ["y"] = 0 })!["id"]!;
        var id = Ids(f.Run("sitework.excavationFromFoundations", new JsonObject { ["footingIds"] = new JsonArray(pad), ["shoring"] = true }))[0];
        // The standard pad's bottom step 1,80 × 1,80 at −1,80, widened by 0,30: 2,40 × 2,40, from −0,50 down: 1,30 m.
        var q = Q(f, id);
        Assert.Equal(2.4 * 2.4 * 1.3, q["CutVolume"], 4);
        Assert.Equal(1.3, q["Depth"], 6);
    }

    [Fact]
    public void Excavations_have_a_category_a_schedule_and_go_to_IFC_as_earthworks_cuts_with_their_volumes()
    {
        var f = Site();
        Strip(f, 0, 0, 6, 0);
        var id = Ids(f.Run("sitework.excavationFromFoundations", new JsonObject { ["shoring"] = true }))[0];
        Assert.Equal("excavations", Lapin.Drawing.LineStyles.CategoryOf(Excavations.Class));
        var grid = new ExcavationSchedule().Grid(f.Session.Reader);
        Assert.Equal(2, grid.Rows.Count);
        Assert.Equal("trench", grid.Rows[0][1]);
        Assert.Equal(Excavations.N(6.6 * 1.2 * 1.8), grid.Rows[0][5]);
        // Its plan: the top's outline, dashed.
        Assert.Contains(f.Session.Geometry(id)!.Plan!, p => p.Kind == "dashed" && p.Closed);

        using var ms = new MemoryStream();
        IfcExport.Write(f.Session, ms, "x.ifc", new IfcExportOptions { Schema = "IFC4X3_ADD2" });
        var text = Encoding.UTF8.GetString(ms.ToArray());
        Assert.Contains("IFCEARTHWORKSCUT(", text);
        Assert.Contains(".TRENCH.", text);
        Assert.Contains("'Lapin_EarthworkQuantities'", text);
        Assert.Contains("'CutVolume'", text);
        // The ids stay: laid out again, the same GlobalId.
        var before = f.Model.Get(id)!;
        f.Run("sitework.excavationFromFoundations", new JsonObject { ["shoring"] = true });
        Assert.Same(f.Model.Get(id)!.Id, before.Id);
    }

    [Fact]
    public void A_footing_deleted_leaves_its_excavations_list_and_the_excavation_goes_with_its_last_footing()
    {
        // Audit 02.01.2027: a footing deleted stayed named in its excavation's and topsoil strip's footings; once the last went,
        // the excavation stayed in the model digging nothing.
        var f = Site();
        var a = Strip(f, 0, 0, 6, 0);
        var b = Strip(f, 6, 0, 6, 4);
        var r = f.Run("sitework.excavationFromFoundations", new JsonObject { ["footingIds"] = new JsonArray(a, b), ["topsoil"] = 0.2 });
        var (dig, strip) = (Ids(r)[0], Ids(r, "topsoilIds")[0]);
        string[] FootingsOf(string id) => ((JsonArray)f.Model.Get(id)!.Attrs["footings"]!).Select(x => (string)x!).ToArray();
        Assert.Equal([a, b], FootingsOf(dig));
        f.Run("element.delete", new JsonObject { ["ids"] = new JsonArray(b) });
        Assert.Equal([a], FootingsOf(dig));
        Assert.Equal([a], FootingsOf(strip));
        Assert.True(Q(f, dig)["CutVolume"] > 0);
        // The last one: the excavation and the strip go with it, in the same step.
        f.Run("element.delete", new JsonObject { ["ids"] = new JsonArray(a) });
        Assert.Null(f.Model.Get(dig));
        Assert.Null(f.Model.Get(strip));
        f.Session.Undo();
        Assert.Equal([a], FootingsOf(dig));
        Assert.NotNull(f.Model.Get(strip));
        f.Session.Undo();
        Assert.Equal([a, b], FootingsOf(dig));
    }

    [Fact]
    public void A_kind_changed_on_an_excavation_renames_it_and_sets_its_ifc_type()
    {
        // Audit 02.01.2027: Change excavation's kind left the name and the predefined type the first dig gave it: a trench set to
        // a pit stayed "Foundation trench 1", TRENCH, beside a schedule saying pit.
        var f = Site();
        var strip = Strip(f, 0, 0, 6, 0);
        var id = Ids(f.Run("sitework.excavationFromFoundations", new JsonObject { ["footingIds"] = new JsonArray(strip) }))[0];
        Assert.Equal(("Foundation trench 1", "TRENCH"), (f.Model.Get(id)!.Name, f.Model.Get(id)!.PredefinedType));
        f.Run("sitework.updateExcavation", new JsonObject { ["id"] = id, ["kind"] = "pit" });
        Assert.Equal(("Foundation pit 1", "EXCAVATION"), (f.Model.Get(id)!.Name, f.Model.Get(id)!.PredefinedType));
        Assert.Equal("pit", Excavations.DigOf(f.Session.Geometry(id))!.Kind);
        // A name of the user's own stays.
        f.Run("element.rename", new JsonObject { ["id"] = id, ["name"] = "Dig A" });
        f.Run("sitework.updateExcavation", new JsonObject { ["id"] = id, ["kind"] = "trench" });
        Assert.Equal(("Dig A", "TRENCH"), (f.Model.Get(id)!.Name, f.Model.Get(id)!.PredefinedType));
    }

    [Fact]
    public void A_dig_laid_out_again_on_some_of_its_footings_keeps_the_others_and_takes_the_new_ones()
    {
        // Decision 5359 (2), audit P2: run on some of a dig's footings, the dig's list was rewritten to them, so the others lost
        // their dig without a word. Now they stay, the new footings join it, and the houses are grouped by the dig's own settings.
        var f = Site();
        var a = Strip(f, 0, 0, 6, 0);
        var b = Strip(f, 6, 0, 6, 4);
        var dig = Ids(f.Run("sitework.excavationFromFoundations", new JsonObject { ["footingIds"] = new JsonArray(a, b), ["workingSpace"] = 0.5 }))[0];
        string[] FootingsOf(string id) => ((JsonArray)f.Model.Get(id)!.Attrs["footings"]!).Select(x => (string)x!).ToArray();
        var c = Strip(f, 6, 4, 0, 4);
        var r = f.Run("sitework.excavationFromFoundations", new JsonObject { ["footingIds"] = new JsonArray(c) });
        Assert.Equal(dig, Assert.Single(Ids(r)));
        Assert.Equal([a, b, c], FootingsOf(dig));
        Assert.Equal(0.5, f.Model.Get(dig)!.Num("workingSpace"), 9);
        Assert.Single(f.Model.OfClass(Excavations.Class));
        // Run on one footing it already digs for: nothing lost.
        f.Run("sitework.excavationFromFoundations", new JsonObject { ["footingIds"] = new JsonArray(b) });
        Assert.Equal([a, b, c], FootingsOf(dig));
    }

    [Fact]
    public void A_footing_taken_into_another_dig_leaves_its_old_one_which_goes_when_left_with_none()
    {
        var f = Site();
        var a = Strip(f, 0, 0, 6, 0);
        var b = Strip(f, 30, 0, 30, 4);
        var first = Ids(f.Run("sitework.excavationFromFoundations", new JsonObject { ["footingIds"] = new JsonArray(a) }))[0];
        var second = Ids(f.Run("sitework.excavationFromFoundations", new JsonObject { ["footingIds"] = new JsonArray(b) }))[0];
        Assert.NotEqual(first, second);
        // b moved beside a, then both at once: one house, one dig; b is dug once.
        f.Run("element.transform", new JsonObject { ["ids"] = new JsonArray(b), ["op"] = "move", ["by"] = new JsonArray(-24, 0) });
        var both = Assert.Single(Ids(f.Run("sitework.excavationFromFoundations", new JsonObject { ["footingIds"] = new JsonArray(a, b) })));
        Assert.Equal(first, both);
        Assert.Null(f.Model.Get(second));
        Assert.Single(f.Model.OfClass(Excavations.Class));
    }

    [Fact]
    public void An_excavation_deleted_does_not_give_its_name_to_the_next()
    {
        // Audit P5: a new dig was numbered by how many there were, so after a deletion two had the same name.
        var f = Site();
        var a = Strip(f, 0, 0, 6, 0);
        var b = Strip(f, 30, 0, 36, 0);
        var c = Strip(f, 60, 0, 66, 0);
        var one = Ids(f.Run("sitework.excavationFromFoundations", new JsonObject { ["footingIds"] = new JsonArray(a) }))[0];
        Ids(f.Run("sitework.excavationFromFoundations", new JsonObject { ["footingIds"] = new JsonArray(b) }));
        f.Run("element.delete", new JsonObject { ["ids"] = new JsonArray(one) });
        Ids(f.Run("sitework.excavationFromFoundations", new JsonObject { ["footingIds"] = new JsonArray(c) }));
        var names = f.Model.OfClass(Excavations.Class).Select(x => x.Name).ToList();
        Assert.Equal(names.Count, names.Distinct().Count());
    }

    [Fact]
    public void An_excavations_swell_and_topsoil_depth_are_held_to_their_bounds()
    {
        // Audit P4: updateExcavation took a swell over 3 and a depth of 0, beyond what the class allows.
        var f = Site();
        var a = Strip(f, 0, 0, 6, 0);
        var r = f.Run("sitework.excavationFromFoundations", new JsonObject { ["footingIds"] = new JsonArray(a), ["topsoil"] = 0.2 });
        var (dig, strip) = (Ids(r)[0], Ids(r, "topsoilIds")[0]);
        Assert.Contains("at most 3", Assert.Throws<CommandException>(() => f.Run("sitework.updateExcavation", new JsonObject { ["id"] = dig, ["swell"] = 4 })).Message);
        Assert.Contains("0.01", Assert.Throws<CommandException>(() => f.Run("sitework.updateExcavation", new JsonObject { ["id"] = strip, ["depth"] = 0 })).Message);
        Assert.Throws<CommandException>(() => f.Run("sitework.excavationFromFoundations", new JsonObject { ["footingIds"] = new JsonArray(a), ["swell"] = 3.5 }));
        f.Run("sitework.updateExcavation", new JsonObject { ["id"] = dig, ["swell"] = 3 });
        Assert.Equal(3, f.Model.Get(dig)!.Num("swell"), 9);
    }

    [Fact]
    public void The_volume_below_a_level_is_exact_for_a_box()
    {
        var box = Prism.ExtrudeFootprint([new(0, 0), new(2, 0), new(2, 3), new(0, 3)], -1, 4)!;
        Assert.Equal(2 * 3 * 2.5, Excavations.VolumeBelow(box, 1.5), 9);
        Assert.Equal(2 * 3 * 4, Excavations.VolumeBelow(box, 10), 9);
        Assert.Equal(0, Excavations.VolumeBelow(box, -2), 9);
    }
}
