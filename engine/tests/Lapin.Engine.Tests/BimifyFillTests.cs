using System.Text.Json.Nodes;
using Lapin.Architecture;
using Lapin.Drafting;
using Lapin.Model;
using Lapin.Platform;
using Lapin.Structure;
using Lapin.Studio;

namespace Lapin.Engine.Tests;

/// <summary>
/// 3D to BIM, stage 4 (docs/plan-bimify.md, decision 1401; in-app idea #232): a thin solid standing in a wall read as a door (its
/// underside on the wall's base) or a window, and, classed so, made a real one: a hole through the native wall it stands in, a door or
/// window of the project's type at its size, its GlobalId kept. A solid in no wall stays a classed solid, saying why.
/// </summary>
public class BimifyFillTests
{
    static Fixture F() => new(new ArchitectureModule(), new StructureModule(), new DraftingModule(), new StudioModule());

    static string Box(Fixture f, double x, double y, double width, double length, double height, double z = 0) =>
        (string)f.Run("studio.primitive", new JsonObject { ["shape"] = "box", ["at"] = new JsonArray(x, y, z), ["width"] = width, ["length"] = length, ["height"] = height })!["id"]!;

    static JsonObject Item(JsonNode survey, string id) => survey["items"]!.AsArray().OfType<JsonObject>().Single(i => (string?)i["id"] == id);

    static JsonObject Bimify(Fixture f, params (string Id, string Class)[] items) =>
        (JsonObject)f.Run("studio.bimify", new JsonObject { ["items"] = new JsonArray([.. items.Select(i => (JsonNode)new JsonObject { ["id"] = i.Id, ["class"] = i.Class })]) })!;

    static Entity? HostOf(Fixture f, string fillId) =>
        f.Model.RelatingOf(fillId, IfcClass.RelFillsElement) is { } opening ? f.Model.RelatingOf(opening.Id, IfcClass.RelVoidsElement) : null;

    [Fact]
    public void Plates_standing_in_a_wall_are_read_as_a_door_on_its_base_and_a_window_above_it()
    {
        var f = F();
        var wall = Box(f, 2.5, 0, 5, 0.3, 3);
        var door = Box(f, 1.5, 0, 0.9, 0.1, 2.1);
        var window = Box(f, 4, 0, 1.0, 0.1, 1.2, 0.9);
        var survey = f.Session.Query("studio.classify", new JsonObject { ["ids"] = new JsonArray(wall, door, window) })!;
        Assert.Equal(IfcClass.Wall, (string?)Item(survey, wall)["class"]);
        Assert.Equal(IfcClass.Door, (string?)Item(survey, door)["class"]);
        Assert.Equal(IfcClass.Window, (string?)Item(survey, window)["class"]);
        Assert.True((double)Item(survey, door)["confidence"]! >= 0.8);
        Assert.Contains(IfcClass.Door, survey["native"]!.AsArray().Select(x => (string?)x));
    }

    [Fact]
    public void Classed_doors_and_windows_become_real_ones_in_the_wall_made_native_with_them_keeping_their_ids()
    {
        var f = F();
        var wall = Box(f, 2.5, 0, 5, 0.3, 3);
        var door = Box(f, 1.5, 0, 0.9, 0.1, 2.1);
        var window = Box(f, 4, 0, 1.0, 0.1, 1.2, 0.9);
        // The door listed before its wall: the walls are made native first.
        var r = Bimify(f, (door, "IfcDoor"), (wall, "IfcWall"), (window, "IfcWindow"));
        Assert.Equal(3, r["converted"]!.AsArray().Count);
        Assert.Empty(r["kept"]!.AsArray());
        Assert.Equal(IfcClass.Wall, f.Model.Get(wall)!.Class);
        var d = f.Model.Get(door)!;
        Assert.Equal(IfcClass.Door, d.Class);
        Assert.Equal(wall, HostOf(f, door)?.Id);
        Assert.Equal(IfcClass.Window, f.Model.Get(window)!.Class);
        Assert.Equal(wall, HostOf(f, window)?.Id);
        // At the solid's place and size: the door 0.9 × 2.1 centred 1.5 m along the wall (it runs from x = 0), the window's sill 0.9.
        var opening = f.Model.RelatingOf(door, IfcClass.RelFillsElement)!;
        Assert.Equal(1.5, opening.Num("along"), 3);
        Assert.Equal(0, opening.Num("sill"), 3);
        var spec = Openings.SpecOf(f.Model, door)!;
        Assert.Equal(0.9, spec.Width, 3);
        Assert.Equal(2.1, spec.Height, 3);
        Assert.Equal(0.9, f.Model.RelatingOf(window, IfcClass.RelFillsElement)!.Num("sill"), 3);
        // The wall has its holes: less volume than the solid box it was.
        var (lo, hi) = f.Bounds(wall);
        Assert.Equal(5, hi.X - lo.X, 3);
        // One undo step brings the three solids back.
        f.Session.Undo();
        Assert.Equal("primitive", f.Model.Get(door)!.Str("operation"));
        Assert.Equal("primitive", f.Model.Get(wall)!.Str("operation"));
    }

    [Fact]
    public void A_door_solid_in_a_native_wall_becomes_its_door_and_one_in_no_wall_stays_classed()
    {
        var f = F();
        var wall = f.Wall(0, 10, 5, 10);
        var door = Box(f, 2, 10, 0.9, 0.08, 2.1);
        var alone = Box(f, 20, 20, 0.9, 0.08, 2.1);
        // Inside the native wall's thickness (the wall cuts it away in the views): read by its own body, a door.
        Assert.Equal(IfcClass.Door, (string?)Item(f.Session.Query("studio.classify", new JsonObject { ["ids"] = new JsonArray(door) })!, door)["class"]);
        var r = Bimify(f, (door, "IfcDoor"), (alone, "IfcDoor"));
        Assert.True(r["converted"]!.AsArray().Count == 1, r.ToJsonString());
        Assert.Equal(door, (string?)Assert.Single(r["converted"]!.AsArray()));
        Assert.Equal(wall, HostOf(f, door)?.Id);
        var kept = Assert.Single(r["kept"]!.AsArray());
        Assert.Equal(alone, (string?)kept!["id"]);
        Assert.Contains("no straight native wall", (string?)kept["why"]);
        Assert.Equal(IfcClass.Door, f.Model.Get(alone)!.Str("exportAs"));
        Assert.NotNull(Spatial.StoreyOf(f.Model, alone));
    }
}
