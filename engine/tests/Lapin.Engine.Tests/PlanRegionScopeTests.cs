using System.Text.Json.Nodes;
using Lapin.Architecture;
using Lapin.Drafting;
using Lapin.Geometry;
using Lapin.Model;
using Lapin.Platform;

namespace Lapin.Engine.Tests;

/// <summary>
/// Forum topic 635 (Rychlas, post 3; decisions 4735, 4780–4784, docs/plan-plan-regions.md §6 E2): Room (by a click and filling the
/// region), Room dimensions, Exterior dimensions and Tag by category kept to a plan region's outline, reading what the region draws
/// (its own cut, or the other storey it shows). The engine bounds them; what they make are the plan's annotations as ever, and
/// each run is one undo step.
/// </summary>
public sealed class PlanRegionScopeTests
{
    /// <summary>Two rooms' walls side by side, 0–5 and 5–10 by 0–4; a plan of the storey with a region round the right one.</summary>
    static (Fixture F, string Plan, string Region) Project(JsonArray? outline = null, JsonObject? more = null)
    {
        var f = new Fixture(new ArchitectureModule(), new DraftingModule());
        foreach (var (x1, y1, x2, y2) in new[] { (0.0, 0.0, 10.0, 0.0), (10, 0, 10, 4), (10, 4, 0, 4), (0, 4, 0, 0), (5, 0, 5, 4) })
            f.Run("architecture.addWall", new JsonObject { ["storeyId"] = f.Storey, ["x1"] = x1, ["y1"] = y1, ["x2"] = x2, ["y2"] = y2 });
        var plan = (string)f.Run("view.create", new JsonObject { ["kind"] = "plan", ["storeyId"] = f.Storey, ["scale"] = 50 })!["id"]!;
        var a = new JsonObject { ["viewId"] = plan, ["outline"] = outline ?? Rect(4.6, -0.5, 10.5, 4.5), ["name"] = "Right" };
        foreach (var (k, v) in more ?? []) a[k] = v?.DeepClone();
        var region = (string)f.Run("view.addPlanRegion", a)!["id"]!;
        return (f, plan, region);
    }

    static JsonArray Rect(double x0, double y0, double x1, double y1) =>
        new(new JsonArray(x0, y0), new JsonArray(x1, y0), new JsonArray(x1, y1), new JsonArray(x0, y1));

    static List<Entity> Rooms(Fixture f) => [.. f.Model.OfClass(IfcClass.Space)];

    static List<Entity> Dims(Fixture f, string plan) => [.. f.Model.OfClass(IfcClass.Annotation).Where(a => a.PredefinedType == "DIMENSION" && a.Str("viewId") == plan)];

    static string Err(Action run) => Assert.ThrowsAny<ModelException>(run).Message;

    [Fact]
    public void A_room_by_a_click_kept_to_a_region_is_placed_only_inside_its_outline()
    {
        var (f, _, region) = Project();
        Assert.Contains("Click inside the plan region „Right”", Err(() => f.Run("architecture.addRoom", new JsonObject { ["region"] = region, ["x"] = 2.5, ["y"] = 2 })));
        Assert.Empty(Rooms(f));
        var id = (string)f.Run("architecture.addRoom", new JsonObject { ["region"] = region, ["x"] = 7.5, ["y"] = 2 })!["id"]!;
        var room = f.Model.Get(id)!;
        Assert.Equal(f.Storey, Spatial.StoreyOf(f.Model, id)?.Id);
        Assert.Null(room.Attrs[Lapin.Architecture.Rooms.BoundsKey]);
        // A region that does not hold the room the click finds refuses it, rather than cutting the room at its edge.
        var (g, _, small) = Project(Rect(6, 0.5, 9, 3.5));
        Assert.Contains("reaches past the plan region", Err(() => g.Run("architecture.addRoom", new JsonObject { ["region"] = small, ["x"] = 7.5, ["y"] = 2 })));
        // Not a region: refused.
        Assert.Contains("not a plan region", Err(() => f.Run("architecture.addRoom", new JsonObject { ["region"] = f.Storey, ["x"] = 7.5, ["y"] = 2 })));
    }

    [Fact]
    public void Filling_a_region_places_a_room_in_each_closed_space_inside_it_once_in_one_step()
    {
        var (f, _, region) = Project();
        var r = f.Run("architecture.addRooms", new JsonObject { ["region"] = region })!;
        Assert.Equal(1, (int)r["count"]!);
        var room = Assert.Single(Rooms(f));
        var o = Lapin.Architecture.Rooms.Live(room, f.Model, f.Session.Catalog)!;
        Assert.All(o.Outer, p => Assert.True(p.X > 4.9, $"{p}"));
        // Again: the space has its room.
        Assert.Equal(0, (int)f.Run("architecture.addRooms", new JsonObject { ["region"] = region })!["count"]!);
        // The storey's: the other space gets one too.
        Assert.Equal(1, (int)f.Run("architecture.addRooms", new JsonObject { ["storeyId"] = f.Storey })!["count"]!);
        Assert.Equal(2, Rooms(f).Count);
        // One undo step each.
        f.Session.Undo();
        Assert.Single(Rooms(f));
        f.Session.Undo();
        Assert.Empty(Rooms(f));
    }

    [Fact]
    public void A_region_cut_at_a_height_of_its_own_finds_the_mezzanine_s_room_at_its_cut()
    {
        // The region cut at 2 m over a mezzanine's walls from 1.5 to 2.5 m: the room is found among the walls the region cuts.
        var (f, _, region) = Project(more: new JsonObject { ["cutHeight"] = 2.0 });
        foreach (var (x1, y1, x2, y2) in new[] { (6.0, 1.0, 9.0, 1.0), (9, 1, 9, 3), (9, 3, 6, 3), (6, 3, 6, 1) })
            f.Run("architecture.addWall", new JsonObject { ["storeyId"] = f.Storey, ["x1"] = x1, ["y1"] = y1, ["x2"] = x2, ["y2"] = y2, ["baseOffset"] = 1.5, ["height"] = 1.0 });
        // The room below, at the usual 1.20 m under the mezzanine's walls, fills the right half.
        var below = (string)f.Run("architecture.addRoom", new JsonObject { ["storeyId"] = f.Storey, ["x"] = 7.5, ["y"] = 2 })!["id"]!;
        Assert.True(Lapin.Architecture.Rooms.Live(f.Model.Get(below)!, f.Model, f.Session.Catalog)!.NetArea > 15);
        var up = (string)f.Run("architecture.addRoom", new JsonObject { ["region"] = region, ["x"] = 7.5, ["y"] = 2 })!["id"]!;
        var room = f.Model.Get(up)!;
        Assert.Equal(2.0, room.Num(Lapin.Architecture.Rooms.BoundsKey), 6);
        var o = Lapin.Architecture.Rooms.Live(room, f.Model, f.Session.Catalog)!;
        Assert.InRange(o.NetArea, 3, 6.1);
        // A second click there: the mezzanine has its room (the one below, in another plane, does not count).
        Assert.Contains("There is a room here already", Err(() => f.Run("architecture.addRoom", new JsonObject { ["region"] = region, ["x"] = 7.5, ["y"] = 2 })));
    }

    [Fact]
    public void A_region_showing_another_storey_places_its_rooms_on_that_storey()
    {
        var (f, _, region) = Project();
        var first = (string)f.Run("storey.create", new JsonObject { ["name"] = "First floor", ["elevation"] = 3.0, ["height"] = 3.0 })!["id"]!;
        foreach (var (x1, y1, x2, y2) in new[] { (5.0, 0.0, 10.0, 0.0), (10, 0, 10, 4), (10, 4, 5, 4), (5, 4, 5, 0), (7.5, 0, 7.5, 4) })
            f.Run("architecture.addWall", new JsonObject { ["storeyId"] = first, ["x1"] = x1, ["y1"] = y1, ["x2"] = x2, ["y2"] = y2 });
        f.Run("view.updatePlanRegion", new JsonObject { ["id"] = region, ["showsStorey"] = first });
        Assert.Equal(2, (int)f.Run("architecture.addRooms", new JsonObject { ["region"] = region })!["count"]!);
        Assert.All(Rooms(f), r => Assert.Equal(first, Spatial.StoreyOf(f.Model, r.Id)?.Id));
    }

    [Fact]
    public void Room_dimensions_kept_to_a_region_dimension_only_its_rooms_and_leave_the_others_strings()
    {
        var (f, plan, region) = Project();
        var left = (string)f.Run("architecture.addRoom", new JsonObject { ["storeyId"] = f.Storey, ["x"] = 2.5, ["y"] = 2 })!["id"]!;
        var right = (string)f.Run("architecture.addRoom", new JsonObject { ["storeyId"] = f.Storey, ["x"] = 7.5, ["y"] = 2 })!["id"]!;
        var r = f.Run("drafting.dimensionRooms", new JsonObject { ["viewId"] = plan, ["region"] = region })!;
        Assert.Equal(1, (int)r["rooms"]!);
        var dims = Dims(f, plan);
        Assert.NotEmpty(dims);
        Assert.All(dims, d => Assert.Equal(right, d.Str(RoomDimensions.RoomKey)));
        // The whole plan's: the left room too; then the region's again replaces only the right room's strings.
        f.Run("drafting.dimensionRooms", new JsonObject { ["viewId"] = plan });
        var leftStrings = Dims(f, plan).Where(d => d.Str(RoomDimensions.RoomKey) == left).Select(d => d.Id).ToHashSet();
        Assert.NotEmpty(leftStrings);
        f.Run("drafting.dimensionRooms", new JsonObject { ["region"] = region });
        Assert.Subset(Dims(f, plan).Select(d => d.Id).ToHashSet(), leftStrings);
        // The region of another plan is refused on this one.
        var other = (string)f.Run("view.create", new JsonObject { ["kind"] = "plan", ["storeyId"] = f.Storey })!["id"]!;
        Assert.Contains("region of another plan", Err(() => f.Run("drafting.dimensionRooms", new JsonObject { ["viewId"] = other, ["region"] = region })));
    }

    [Fact]
    public void Exterior_dimensions_kept_to_a_region_dimension_its_facades_cut_to_its_outline()
    {
        var (f, plan, region) = Project();
        var r = f.Run("drafting.exteriorDimensions", new JsonObject { ["viewId"] = plan, ["region"] = region })!;
        Assert.True((int)r["strings"]! > 0);
        var dims = Dims(f, plan);
        Assert.All(dims, d => Assert.Equal(region, d.Str(PlanRegions.ScopeKey)));
        // Every point of every string within the region: the south and north facades stop at its edge, the west facade is not one.
        Assert.All(dims.SelectMany(d => Dimensions.Stations(d)), s => Assert.True(s.P.X > 4.5 && s.P.X < 10.6, $"{s.P}"));
        Assert.Contains(dims, d => Dimensions.Stations(d).All(s => Math.Abs(s.P.X - Dimensions.Stations(d)[0].P.X) < 1e-6));
        // Again: its own strings replaced, as many as before; the whole plan's run leaves none of them doubled.
        var count = dims.Count;
        f.Run("drafting.exteriorDimensions", new JsonObject { ["region"] = region });
        Assert.Equal(count, Dims(f, plan).Count);
        f.Session.Undo();
        Assert.Equal(count, Dims(f, plan).Count);
        f.Run("drafting.exteriorDimensions", new JsonObject { ["viewId"] = plan });
        Assert.DoesNotContain(Dims(f, plan), d => d.Str(PlanRegions.ScopeKey) != null);
        Assert.Contains(Dims(f, plan), d => Dimensions.Stations(d).Any(s => s.P.X < 1));
    }

    [Fact]
    public void Tag_by_category_kept_to_a_region_tags_what_it_draws_inside_its_outline_only()
    {
        var (f, plan, region) = Project();
        var walls = f.Model.OfClass(IfcClass.Wall).ToList();
        var south = walls.Single(w => Math.Abs(Args.PointOf(w.Attrs["start"]).Y) < 1e-9 && Math.Abs(Args.PointOf(w.Attrs["end"]).Y) < 1e-9);
        f.Run("architecture.addDoor", new JsonObject { ["wallId"] = south.Id, ["along"] = 2 });
        var inside = (string)f.Run("architecture.addDoor", new JsonObject { ["wallId"] = south.Id, ["along"] = 8 })!["id"]!;
        // The first floor's door, over the region, shown there when the region shows that floor.
        var first = (string)f.Run("storey.create", new JsonObject { ["name"] = "First floor", ["elevation"] = 3.0, ["height"] = 3.0 })!["id"]!;
        var upper = (string)f.Run("architecture.addWall", new JsonObject { ["storeyId"] = first, ["x1"] = 5, ["y1"] = 2, ["x2"] = 10, ["y2"] = 2 })!["id"]!;
        var upperDoor = (string)f.Run("architecture.addDoor", new JsonObject { ["wallId"] = upper, ["along"] = 2.5 })!["id"]!;
        static IEnumerable<string?> Tagged(Fixture f, string plan) => f.Model.OfClass(IfcClass.Annotation).Where(a => a.PredefinedType == "TAG" && a.Str("viewId") == plan).Select(a => a.Str("element"));
        var r = f.Run("view.tagByCategory", new JsonObject { ["viewId"] = plan, ["categories"] = new JsonArray("doors"), ["region"] = region })!;
        Assert.Equal(1, (int)r["tagged"]!);
        Assert.Equal([inside], Tagged(f, plan));
        f.Session.Undo();
        Assert.Empty(Tagged(f, plan));
        f.Run("view.updatePlanRegion", new JsonObject { ["id"] = region, ["showsStorey"] = first });
        f.Run("view.tagByCategory", new JsonObject { ["viewId"] = plan, ["categories"] = new JsonArray("doors"), ["region"] = region });
        Assert.Equal([upperDoor], Tagged(f, plan));
        // The plan's own storey is not saved with the region's: the plan still shows the ground floor.
        Assert.Equal(f.Storey, Views.Find(f.Model, plan)!.Str("storeyId"));
    }

    [Fact]
    public void A_region_s_range_edge_takes_any_storey_and_falls_back_when_it_is_deleted()
    {
        // Forum topic 640 (decision 4773), as the plan's View range: an edge on a storey by its id.
        var (f, _, region) = Project();
        var first = (string)f.Run("storey.create", new JsonObject { ["name"] = "First floor", ["elevation"] = 3.0, ["height"] = 3.0 })!["id"]!;
        var roof = (string)f.Run("storey.create", new JsonObject { ["name"] = "Roof", ["elevation"] = 6.0, ["height"] = 3.0 })!["id"]!;
        f.Run("view.updatePlanRegion", new JsonObject { ["id"] = region, ["top"] = new JsonObject { ["level"] = "storey:" + roof, ["offset"] = 0.5 } });
        var info = (JsonObject)f.Session.Query("view.planRegion", new JsonObject { ["id"] = region })!;
        Assert.Equal("storey:" + roof, (string?)info["range"]!["top"]!["level"]);
        Assert.Equal(6.5, (double)info["resolved"]!["top"]!, 6);
        Assert.Contains("is not a storey", Err(() => f.Run("view.updatePlanRegion", new JsonObject { ["id"] = region, ["top"] = new JsonObject { ["level"] = "storey:nope" } })));
        f.Run("element.delete", new JsonObject { ["ids"] = new JsonArray(roof) });
        info = (JsonObject)f.Session.Query("view.planRegion", new JsonObject { ["id"] = region })!;
        Assert.Contains("topStoreyMissing", info["problems"]!.AsArray().Select(x => (string?)x));
        Assert.Equal(3.5, (double)info["resolved"]!["top"]!, 6); // the level above, its offset kept
        _ = first;
    }
}
