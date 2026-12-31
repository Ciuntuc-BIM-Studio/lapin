using System.Text.Json.Nodes;
using Lapin.Architecture;
using Lapin.Drafting;
using Lapin.Geometry;
using Lapin.Model;
using Lapin.Platform;
using Lapin.Studio;

namespace Lapin.Engine.Tests;

/// <summary>
/// Several regions picked at once (docs/plan-sketch-regions-parts.md §5, stage R1): a rectangle split by a line, both halves
/// picked, is one body of the whole area, one taken off is half; an island left out is a hole, picked it fills; EACH gives as
/// many solids as separate profiles; Join, Cut and Intersect are live on a solid; one undo step; Adjust last offers the distance.
/// </summary>
public class ExtrudeRegionsTests
{
    static Fixture F() => new(new ArchitectureModule(), new DraftingModule(), new StudioModule());
    static JsonArray J(double x, double y) => [x, y];
    static JsonArray J3(double x, double y, double z) => [x, y, z];
    static string Plan(Fixture f) => (string)f.Run("view.create", new JsonObject { ["kind"] = "plan", ["storeyId"] = f.Storey })!["id"]!;
    static string Draw(Fixture f, string view, JsonObject shape) => (string)f.Run("drafting.draw", new JsonObject { ["viewId"] = view, ["shape"] = shape })!["ids"]![0]!;
    static JsonObject Rect(double x0, double y0, double x1, double y1) =>
        new() { ["type"] = "polyline", ["pts"] = new JsonArray(J(x0, y0), J(x1, y0), J(x1, y1), J(x0, y1)), ["closed"] = true };
    static JsonObject Line(double x1, double y1, double x2, double y2) => new() { ["type"] = "line", ["a"] = J(x1, y1), ["b"] = J(x2, y2) };
    static double Vol(Fixture f, string id) => f.Session.Geometry(id)!.Parts.Sum(p => Measure.Volume(p.Solid));
    static JsonObject At(string view, double x, double y) => new() { ["viewId"] = view, ["point"] = J3(x, y, 0) };
    static JsonObject Regions(double d, string? mode, params JsonObject[] picks)
    {
        var a = new JsonObject { ["picks"] = new JsonArray([.. picks]), ["distance"] = d };
        if (mode != null) a["mode"] = mode;
        return a;
    }
    static List<string> Ids(JsonNode? r) => [.. r!["ids"]!.AsArray().Select(x => (string)x!)];
    static int Prisms(Fixture f) => f.Model.Entities.Count(e => e.Str("operation") == "prism");

    /// <summary>A 4 × 2 rectangle on a plan, split by a line at x = 1.</summary>
    static (Fixture F, string Plan) Split()
    {
        var f = F();
        var plan = Plan(f);
        Draw(f, plan, Rect(0, 0, 4, 2));
        Draw(f, plan, Line(1, -1, 1, 3));
        return (f, plan);
    }

    [Fact]
    public void Both_halves_picked_are_one_body_of_the_whole_area_and_one_taken_off_is_half()
    {
        var (f, plan) = Split();
        var r = f.Run("studio.extrudeRegions", Regions(0.5, null, At(plan, 0.5, 1), At(plan, 3, 1)))!;
        var id = Assert.Single(Ids(r));
        Assert.Equal(1, (int)r["profiles"]!);
        Assert.Equal(8, (double)r["area"]!, 9);
        Assert.Equal(8 * 0.5, Vol(f, id), 6);
        // Its outline is the rectangle's four corners, the split's ends dropped.
        Assert.Equal(4, f.Model.Get(id)!.Attrs["outline"]!.AsArray().Count);
        Assert.Equal(f.Storey, Spatial.StoreyOf(f.Model, id)!.Id);
        // Taken off again (the picks the interface sends after Shift-click on the left half): the right half only.
        var (g, plan2) = Split();
        var half = Assert.Single(Ids(g.Run("studio.extrudeRegions", Regions(0.5, null, At(plan2, 3, 1)))));
        Assert.Equal(6 * 0.5, Vol(g, half), 6);
    }

    [Fact]
    public void An_island_left_out_is_a_hole_and_picked_it_fills()
    {
        var f = F();
        var plan = Plan(f);
        Draw(f, plan, Rect(0, 0, 4, 4));
        Draw(f, plan, Rect(1, 1, 2, 2));
        var holed = Assert.Single(Ids(f.Run("studio.extrudeRegions", Regions(1, null, At(plan, 3, 3)))));
        Assert.Equal(15, Vol(f, holed), 6);
        Assert.Single(f.Model.Get(holed)!.Attrs["holes"]!.AsArray());
        var filled = Assert.Single(Ids(f.Run("studio.extrudeRegions", Regions(1, null, At(plan, 3, 3), At(plan, 1.5, 1.5)))));
        Assert.Equal(16, Vol(f, filled), 6);
        Assert.Empty(f.Model.Get(filled)!.Attrs["holes"]!.AsArray());
    }

    [Fact]
    public void Each_gives_a_solid_for_each_separate_profile_and_new_one_solid_of_them_all()
    {
        var f = F();
        var plan = Plan(f);
        Draw(f, plan, Rect(0, 0, 1, 1));
        Draw(f, plan, Rect(3, 0, 5, 1));
        Draw(f, plan, Line(4, -1, 4, 2));
        // Three regions, two of them neighbours: two profiles.
        var each = Ids(f.Run("studio.extrudeRegions", Regions(1, "each", At(plan, 0.5, 0.5), At(plan, 3.5, 0.5), At(plan, 4.5, 0.5))));
        Assert.Equal(2, each.Count);
        Assert.Equal(3, each.Sum(id => Vol(f, id)), 6);
        Assert.DoesNotContain(f.Model.Relations, x => x.Class == IfcClass.RelInterferesElements);
        // New: one solid, the second profile united into the first (shown as one, its tool drawn inside it).
        var one = Ids(f.Run("studio.extrudeRegions", Regions(1, "new", At(plan, 0.5, 0.5), At(plan, 3.5, 0.5), At(plan, 4.5, 0.5))));
        Assert.Equal(2, one.Count);
        var union = Assert.Single(f.Model.Relations, x => x.Class == IfcClass.RelInterferesElements);
        Assert.Equal(one[0], union.Relating);
        Assert.Equal([one[1]], union.Related);
        Assert.Equal(3, Vol(f, one[0]), 4);
        Assert.Empty(f.Session.Geometry(one[1])!.Parts);
    }

    [Fact]
    public void One_undo_step_takes_them_all_away_and_adjust_last_offers_the_distance()
    {
        var (f, plan) = Split();
        var before = Prisms(f);
        f.Run("studio.extrudeRegions", Regions(0.5, "each", At(plan, 0.5, 1), At(plan, 3, 1)));
        Assert.Equal(before + 1, Prisms(f));
        var adjust = f.Session.AdjustFor(History.Me)!;
        Assert.Contains(adjust.Params, p => p.Name == "distance");
        f.Session.AmendLast(new JsonObject { ["distance"] = 2 }, out var amended);
        Assert.Equal(16, Vol(f, Ids(amended).Single()), 6);
        // The choice too, by its index among the options offered (each, new, join…).
        var mode = Assert.Single(f.Session.AdjustFor(History.Me)!.Params, p => p.Name == "mode");
        Assert.Equal("choice", mode.Kind);
        Assert.Equal(1, mode.Value[0]);
        f.Session.AmendLast(new JsonObject { ["mode"] = mode.Options!.ToList().IndexOf("new") }, out var asNew);
        Assert.Equal("new", (string?)asNew!["how"]);
        Assert.Equal(before + 1, Prisms(f));
        f.Session.Undo();
        Assert.Equal(before, Prisms(f));
    }

    /// <summary>A 1 × 1 × 1 cube from a square on the plan.</summary>
    static (Fixture F, string Plan, string Cube) Cube()
    {
        var f = F();
        var plan = Plan(f);
        var cube = (string)f.Run("studio.extrude", new JsonObject { ["profileId"] = Draw(f, plan, Rect(0, 0, 1, 1)), ["depth"] = 1 })!["id"]!;
        return (f, plan, cube);
    }

    [Fact]
    public void Join_cut_and_intersect_are_live_booleans_on_the_solid()
    {
        foreach (var (mode, volume) in new[] { ("join", 1.5), ("cut", 0.5), ("intersect", 0.5) })
        {
            var (f, plan, cube) = Cube();
            // A region half over the cube, on another plan of the level (the cube's own sketch is not a region of it).
            var other = Plan(f);
            Draw(f, other, Rect(0.5, 0, 1.5, 1));
            var r = f.Run("studio.extrudeRegions", new JsonObject { ["picks"] = new JsonArray(At(other, 1.2, 0.5)), ["distance"] = 1, ["mode"] = mode, ["target"] = cube })!;
            Assert.Equal(cube, (string?)r["target"]);
            Assert.Equal(volume, Vol(f, cube), 4);
        }
        // Join with nothing to join to is refused with a word why.
        var (g, gplan) = Split();
        var e = Assert.Throws<CommandException>(() => g.Run("studio.extrudeRegions", Regions(1, "join", At(gplan, 3, 1))));
        Assert.Contains("Join with what", e.Message);
    }

    [Fact]
    public void Regions_on_a_face_join_the_solid_they_lie_on_and_auto_cuts_when_pushed_in()
    {
        var (f, _, cube) = Cube();
        var top = new JsonObject { ["id"] = cube, ["point"] = J3(0.5, 0.5, 1), ["normal"] = J3(0, 0, 1) };
        f.Run("studio.extrudeRegions", new JsonObject { ["picks"] = new JsonArray(top), ["distance"] = 0.5, ["mode"] = "join" });
        Assert.Equal(1.5, Vol(f, cube), 4);
        var (g, _, cube2) = Cube();
        var top2 = new JsonObject { ["id"] = cube2, ["point"] = J3(0.5, 0.5, 1), ["normal"] = J3(0, 0, 1) };
        Assert.Equal("cut", (string?)g.Run("studio.extrudeRegions", new JsonObject { ["picks"] = new JsonArray(top2), ["distance"] = -0.25, ["mode"] = "auto" })!["how"]);
        Assert.Equal(0.75, Vol(g, cube2), 4);
    }

    [Fact]
    public void A_pick_outside_every_region_and_picks_on_two_planes_are_refused()
    {
        var (f, plan) = Split();
        var gone = Assert.Throws<CommandException>(() => f.Run("studio.extrudeRegions", Regions(1, null, At(plan, 0.5, 1), At(plan, 9, 9))));
        Assert.Contains("Region 2", gone.Message);
        var (g, _, cube) = Cube();
        var side = new JsonObject { ["id"] = cube, ["point"] = J3(1, 0.5, 0.5), ["normal"] = J3(1, 0, 0) };
        var top = new JsonObject { ["id"] = cube, ["point"] = J3(0.5, 0.5, 1), ["normal"] = J3(0, 0, 1) };
        Assert.Throws<CommandException>(() => g.Run("studio.extrudeRegions", new JsonObject { ["picks"] = new JsonArray(side, top), ["distance"] = 1 }));
    }

    [Fact]
    public void The_regions_wholly_inside_a_box_are_found_each_with_a_point_inside_it()
    {
        var (f, plan) = Split();
        // A box from above over the left half and a little round it: only the left half lies wholly inside.
        JsonObject Ray(double x, double y) => new() { ["origin"] = J3(x, y, 10), ["dir"] = J3(0, 0, -1) };
        var inBox = (JsonArray)f.Session.Query("studio.regionsIn", new JsonObject { ["viewId"] = plan, ["corners"] = new JsonArray(Ray(-0.5, -0.5), Ray(1.5, -0.5), Ray(1.5, 2.5), Ray(-0.5, 2.5)) })!;
        var left = Assert.Single(inBox)!.AsObject();
        Assert.Equal(2, (double)left["area"]!, 9);
        // Its point picks it again.
        var p = left["point"]!.AsArray();
        var id = Assert.Single(Ids(f.Run("studio.extrudeRegions", Regions(1, null, At(plan, (double)p[0]!, (double)p[1]!)))));
        Assert.Equal(2, Vol(f, id), 6);
        var all = (JsonArray)f.Session.Query("studio.regionsIn", new JsonObject { ["viewId"] = plan, ["corners"] = new JsonArray(Ray(-1, -1), Ray(5, -1), Ray(5, 3), Ray(-1, 3)) })!;
        Assert.Equal(2, all.Count);
    }
}
