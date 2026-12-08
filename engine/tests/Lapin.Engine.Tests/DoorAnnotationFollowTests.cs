using System.Text.Json.Nodes;
using Lapin.Architecture;
using Lapin.Drafting;
using Lapin.Geometry;
using Lapin.Model;
using Lapin.Platform;

namespace Lapin.Engine.Tests;

/// <summary>
/// In-app report #250: a door's tag and a dimension chain through its jambs stayed where they were when the door was moved
/// along its wall. A dimension's point placed on a door's or window's jamb now holds on its opening, so the chain follows
/// the door slid, the wall moved, and measures again; a tag and a dimension copied with the wall and its door follow the
/// copy's door, not the original's.
/// </summary>
public class DoorAnnotationFollowTests
{
    static Fixture F() => new(new ArchitectureModule(), new DraftingModule());
    static string Plan(Fixture f) => "plan:" + f.Storey;
    static void Near(Vec2 want, Vec2 got, double tol = 1e-6) => Assert.True((want - got).Length < tol, $"want {want}, got {got}");
    static JsonObject Info(Fixture f, string dim) => (JsonObject)f.Session.Query("drafting.dimension", new JsonObject { ["id"] = dim })!;
    static List<Vec2> Points(Fixture f, string dim) => Info(f, dim)["points"]!.AsArray().Select(Args.PointOf).ToList();
    static List<double> Values(Fixture f, string dim) => Info(f, dim)["values"]!.AsArray().Select(v => (double)v!).ToList();
    static List<string?> Holds(Fixture f, string dim) => Info(f, dim)["holds"]!.AsArray().Select(h => (string?)h).ToList();
    static JsonObject TagData(Fixture f, string tag) =>
        (JsonObject)((JsonObject)f.Session.Query("view.drawing", new JsonObject { ["id"] = Plan(f) })!)["marks"]!.AsArray().OfType<JsonObject>().First(m => (string)m["id"]! == tag)["data"]!;

    static (string Wall, string Door, string Opening, double Width) WallWithDoor(Fixture f)
    {
        var wall = f.Wall(0, 0, 8, 0);
        var door = (string)f.Run("architecture.addDoor", new JsonObject { ["wallId"] = wall, ["along"] = 3 })!["id"]!;
        var opening = Openings.OpeningOf(f.Model, door)!;
        return (wall, door, opening.Id, Openings.Place(f.Model, opening).Width);
    }

    /// <summary>A chain on the plan through the door's jambs to the wall's end face, its line 1.5 m off.</summary>
    static string Chain(Fixture f, double width) =>
        (string)f.Run("drafting.addDimension", new JsonObject
        {
            ["viewId"] = Plan(f),
            ["pts"] = new JsonArray(new JsonArray(3 - width / 2, 0), new JsonArray(3 + width / 2, 0), new JsonArray(8, 0)),
            ["at"] = new JsonArray(4, 1.5),
        })!["id"]!;

    [Fact]
    public void A_chain_through_a_door_s_jambs_follows_the_door_slid_along_its_wall_and_measures_again()
    {
        var f = F();
        var (wall, _, opening, w) = WallWithDoor(f);
        var dim = Chain(f, w);
        Assert.Equal("opening", Holds(f, dim)[0]);
        Assert.Equal("opening", Holds(f, dim)[1]);
        Assert.Equal(w, Values(f, dim)[0], 6);
        Assert.Equal(8 - 3 - w / 2, Values(f, dim)[1], 6);

        f.Run("architecture.moveOpening", new JsonObject { ["id"] = opening, ["along"] = 5 });
        var pts = Points(f, dim);
        Near(new Vec2(5 - w / 2, pts[0].Y), pts[0]);
        Near(new Vec2(5 + w / 2, pts[1].Y), pts[1]);
        Assert.Equal(w, Values(f, dim)[0], 6);
        Assert.Equal(8 - 5 - w / 2, Values(f, dim)[1], 6);

        // The wall moved with its door: the chain goes with both.
        f.Run("element.transform", new JsonObject { ["ids"] = new JsonArray(wall), ["op"] = "move", ["by"] = new JsonArray(0, 2) });
        pts = Points(f, dim);
        Assert.Equal(5 - w / 2, pts[0].X, 6);
        Assert.Equal(8 - 5 - w / 2, Values(f, dim)[1], 6);

        // One undo: back where it was slid to.
        f.Session.Undo();
        f.Session.Undo();
        Assert.Equal(3 - w / 2, Points(f, dim)[0].X, 6);
    }

    [Fact]
    public void A_wall_copied_with_its_door_its_tag_and_its_chain_has_them_follow_the_copy_s_door()
    {
        var f = F();
        var (wall, door, _, w) = WallWithDoor(f);
        var tag = (string)f.Run("drafting.addTag", new JsonObject { ["viewId"] = Plan(f), ["element"] = door, ["field"] = "name", ["at"] = new JsonArray(3, 1) })!["id"]!;
        var dim = Chain(f, w);

        // The two walls of the report: the first copied 4 m up with everything on it, as a box selection takes it.
        var made = f.Run("element.transform", new JsonObject { ["ids"] = new JsonArray(wall, door, tag, dim), ["op"] = "copy", ["by"] = new JsonArray(0, 4) })!["ids"]!
            .AsArray().Select(x => (string)x!).ToList();
        var copyWall = made.Single(id => f.Model.Get(id)!.Class == IfcClass.Wall);
        var copyDoor = Openings.Of(f.Model, copyWall).Select(o => Openings.FillOf(f.Model, o.Id)).OfType<Entity>().Single(x => x.Class == IfcClass.Door);
        var copyTag = f.Model.OfClass(IfcClass.Annotation).Single(x => TagHold.IsTag(x) && x.Id != tag);
        var copyDim = f.Model.OfClass(IfcClass.Annotation).Single(x => x.PredefinedType == "DIMENSION" && x.Id != dim);
        Assert.Equal(copyDoor.Id, copyTag.Str("element"));
        Near(new Vec2(3, 5), Args.PointOf(TagData(f, copyTag.Id)["at"]));
        Assert.Equal(3 - w / 2, Points(f, copyDim.Id)[0].X, 6);
        Assert.Equal(4, Points(f, copyDim.Id)[0].Y, 6);
        Assert.Equal(["opening", "opening"], Holds(f, copyDim.Id).Take(2));

        // The copy's door slid: its tag and chain go with it, the first ones stay with the first door.
        f.Run("architecture.moveOpening", new JsonObject { ["id"] = Openings.OpeningOf(f.Model, copyDoor.Id)!.Id, ["along"] = 5.5 });
        Near(new Vec2(5.5, 5), Args.PointOf(TagData(f, copyTag.Id)["at"]));
        Assert.Equal(5.5 - w / 2, Points(f, copyDim.Id)[0].X, 6);
        Assert.Equal(8 - 5.5 - w / 2, Values(f, copyDim.Id)[1], 6);
        Near(new Vec2(3, 1), Args.PointOf(TagData(f, tag)["at"]));
        Assert.Equal(3 - w / 2, Points(f, dim)[0].X, 6);
    }
}
