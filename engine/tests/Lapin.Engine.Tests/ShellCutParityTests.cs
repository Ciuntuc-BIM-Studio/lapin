using System.Text.Json.Nodes;
using Lapin.Architecture;
using Lapin.Architecture.SpaceLayout;
using Lapin.Architecture.Stairs;
using Lapin.Drafting;
using Lapin.Geometry;
using Lapin.Model;
using Lapin.Platform;
using Lapin.Studio;
using Xunit;

namespace Lapin.Engine.Tests;

/// <summary>
/// Cut storeys on a par with the grid's (docs/plan-shell-volume.md, decision 3754): on a storey with a leaning side or a diagonal
/// knife, Adjust moves the free and offset knives toward the targets and leaves a diagonal knife through its points; the rooms get
/// their doors and windows by function and by the rules; the stair goes through to the storey above with its void; outdoor spaces
/// and the terraces a setback leaves get their floors and edges; the floor runs out to the shell walls' face; a double height opens
/// the floor with a railing round it.
/// </summary>
public class ShellCutParityTests
{
    static (Fixture F, string P, string E) Project()
    {
        var f = new Fixture(new ArchitectureModule(), new DraftingModule(), new StudioModule());
        var first = Spatial.Storeys(f.Model).First();
        f.Run("storey.update", new JsonObject { ["id"] = first.Id, ["name"] = "P", ["elevation"] = 0, ["height"] = 3 });
        foreach (var extra in Spatial.Storeys(f.Model).Skip(1).ToList()) f.Run("element.delete", new JsonObject { ["ids"] = new JsonArray(extra.Id) });
        f.Run("storey.createMany", new JsonObject { ["heights"] = new JsonArray(3.0), ["name"] = "E{n}", ["start"] = 1 });
        var st = Spatial.Storeys(f.Model).ToList();
        return (f, st[0].Id, st[1].Id);
    }

    static JsonObject Read(Fixture f, string id) => f.Session.Query("architecture.readShell", new JsonObject { ["id"] = id })!.AsObject();
    static JsonObject StoreyOf(JsonObject r, string sid) => r["storeys"]!.AsArray().Select(s => s!.AsObject()).Single(s => (string?)s["storeyId"] == sid);
    static JsonObject Op(Fixture f, string id, JsonObject op) => f.Run("architecture.editShell", new JsonObject { ["id"] = id, ["op"] = op })!.AsObject();
    static List<string> Made(Fixture f, string id) => [.. f.Model.Entities.Where(e => e.Attrs["spaceLayout"] is JsonObject o && (string?)o["layout"] == "shell:" + id).Select(e => e.Id).Order()];
    static List<Entity> On(Fixture f, string cls, string storey) => [.. f.Model.OfClass(cls).Where(e => Spatial.StoreyOf(f.Model, e.Id)?.Id == storey)];
    static string CellAt(JsonObject storey, double x, double y) =>
        (string)storey["cells"]!.AsArray().Single(c => Polygon2.Contains(c!["rings"]![0]!.AsArray().Select(Args.PointOf).ToList(), new Vec2(x, y)))!["id"]!;

    /// <summary>12 m along the south, the east side leaning in to 10 m at the north; a knife at x 6 and one at y 4 west of it, on both storeys.</summary>
    static string Leaning(Fixture f)
    {
        var id = (string)f.Run("architecture.createShell", new JsonObject { ["footprint"] = new JsonArray(new JsonArray(0, 0), new JsonArray(12, 0), new JsonArray(10, 9), new JsonArray(0, 9)) })!["id"]!;
        Op(f, id, new JsonObject { ["op"] = "knife", ["id"] = "k1", ["dir"] = "x", ["at"] = 6, ["every"] = true });
        Op(f, id, new JsonObject { ["op"] = "knife", ["id"] = "k2", ["dir"] = "y", ["at"] = 4, ["to"] = "k1", ["every"] = true });
        return id;
    }

    [Fact]
    public void A_cut_storeys_rooms_get_doors_and_windows_the_stair_goes_up_and_the_floor_runs_to_the_walls_face()
    {
        var (f, p, e) = Project();
        var id = Leaning(f);
        var r = Read(f, id);
        var (sp, se) = (StoreyOf(r, p), StoreyOf(r, e));
        Op(f, id, new JsonObject { ["op"] = "room", ["id"] = "st", ["kind"] = "stair" });
        Op(f, id, new JsonObject { ["op"] = "room", ["id"] = "bed", ["function"] = "Bedroom" });
        Op(f, id, new JsonObject { ["op"] = "room", ["id"] = "hall", ["function"] = "Circulation" });
        Op(f, id, new JsonObject { ["op"] = "room", ["id"] = "bed2", ["function"] = "Bedroom" });
        Op(f, id, new JsonObject { ["op"] = "room", ["id"] = "liv", ["function"] = "Living" });
        Op(f, id, new JsonObject { ["op"] = "assign", ["storeyId"] = p, ["space"] = "st", ["cells"] = new JsonArray(CellAt(sp, 3, 2)) });
        Op(f, id, new JsonObject { ["op"] = "assign", ["storeyId"] = p, ["space"] = "bed", ["cells"] = new JsonArray(CellAt(sp, 3, 6)) });
        Op(f, id, new JsonObject { ["op"] = "assign", ["storeyId"] = p, ["space"] = "hall", ["cells"] = new JsonArray(CellAt(sp, 9, 4)) });
        Op(f, id, new JsonObject { ["op"] = "assign", ["storeyId"] = e, ["space"] = "st", ["cells"] = new JsonArray(CellAt(se, 3, 2)) });
        Op(f, id, new JsonObject { ["op"] = "assign", ["storeyId"] = e, ["space"] = "bed2", ["cells"] = new JsonArray(CellAt(se, 3, 6)) });
        Op(f, id, new JsonObject { ["op"] = "assign", ["storeyId"] = e, ["space"] = "liv", ["cells"] = new JsonArray(CellAt(se, 9, 4)) });
        // The living room's windows asked on its east façade: the leaning side faces east.
        Op(f, id, new JsonObject { ["op"] = "rules", ["rules"] = new JsonObject { ["openings"] = new JsonObject { ["liv"] = new JsonArray(
            new JsonObject { ["kind"] = "window", ["facade"] = "E" }, new JsonObject { ["kind"] = "door", ["toward"] = "st" }) } } });
        var b = f.Run("architecture.applyShell", new JsonObject { ["id"] = id })!;
        Assert.True((bool)b["built"]!, b.ToJsonString());

        // The bedroom: a door (toward the hall or another room) and windows on its shell sides; the hall the entrance door.
        Assert.True(On(f, IfcClass.Door, p).Count >= 2, b.ToJsonString());
        Assert.NotEmpty(On(f, IfcClass.Window, p));
        // On the upper floor the living room's window in the leaning wall, and its door toward the stair.
        var leaning = On(f, IfcClass.Wall, e).Single(w => { var (a, z) = (Walls.Start(w), Walls.End(w)); return Math.Abs(a.X - z.X) > 0.1 && Math.Abs(a.Y - z.Y) > 0.1; });
        Assert.Contains(On(f, IfcClass.Window, e), w => Openings.OpeningOf(f.Model, w.Id) is { } o && Openings.WallOf(f.Model, o.Id)?.Id == leaning.Id);
        Assert.NotEmpty(On(f, IfcClass.Door, e));

        // The stair from P to E, and its void in E's floor.
        Assert.Single(On(f, IfcClass.Stair, p));
        var floorE = On(f, IfcClass.Slab, e).Single();
        Assert.NotEmpty(f.Model.RelatedOf(floorE.Id, IfcClass.RelVoidsElement));
        // The floor runs out to the shell walls' core face (0.15 m beyond the footprint's line), leaning side and all.
        var contour = Slabs.Contour(On(f, IfcClass.Slab, p).Single());
        Assert.Equal(-0.15, contour.Min(q => q.X), 3);
        Assert.Equal(-0.15, contour.Min(q => q.Y), 3);
        Assert.True(Math.Abs(Polygon2.SignedArea(contour)) > 99 + 1);

        // Built again: every id kept.
        var first = Made(f, id);
        f.Run("architecture.buildShell", new JsonObject { ["id"] = id });
        Assert.Equal(first, Made(f, id));
    }

    [Fact]
    public void Adjust_moves_a_cut_storeys_free_knife_toward_the_targets_and_leaves_a_diagonal_one()
    {
        var (f, p, _) = Project();
        var id = (string)f.Run("architecture.createShell", new JsonObject { ["footprint"] = new JsonArray(new JsonArray(0, 0), new JsonArray(12, 0), new JsonArray(10, 9), new JsonArray(0, 9)) })!["id"]!;
        Op(f, id, new JsonObject { ["op"] = "knife", ["id"] = "k1", ["dir"] = "x", ["at"] = 6, ["storeyId"] = p });
        Op(f, id, new JsonObject { ["op"] = "knife", ["id"] = "d1", ["dir"] = "d", ["a"] = new JsonArray(6, 6), ["b"] = new JsonArray(10.6, 6.3), ["from"] = "k1", ["storeyId"] = p });
        var s = StoreyOf(Read(f, id), p);
        Op(f, id, new JsonObject { ["op"] = "room", ["id"] = "liv", ["function"] = "Living", ["target"] = 45 });
        Op(f, id, new JsonObject { ["op"] = "assign", ["storeyId"] = p, ["space"] = "liv", ["cells"] = new JsonArray(CellAt(s, 3, 4)) });
        var a = f.Session.Query("architecture.adjustShell", new JsonObject { ["id"] = id })!.AsObject();
        Assert.True((bool)a["ok"]!, a.ToJsonString());
        var k1 = a["knives"]!.AsArray().Single(x => (string?)x!["id"] == "k1")!;
        // 9 m deep: 45 m² is 5 m wide; Adjust moves no further than 1.5 m, so at 5.0 (from 6).
        Assert.Equal(5.0, (double)k1["to"]!, 6);
        var spec = a["spec"]!.AsObject();
        Assert.Equal(5.0, (double)spec["knives"]!.AsArray().Single(x => (string?)x!["id"] == "k1")!["at"]!, 6);
        var d1 = spec["knives"]!.AsArray().Single(x => (string?)x!["id"] == "d1")!;
        Assert.Equal(6.0, (double)d1["a"]![0]!, 6);
        Assert.Equal(10.6, (double)d1["b"]![0]!, 6);
        Assert.DoesNotContain(a["knives"]!.AsArray(), x => (string?)x!["id"] == "d1");
        // An offset knife moves by its offset.
        f.Run("drafting.makeGrid", new JsonObject { ["x"] = new JsonArray(4, 8), ["y"] = new JsonArray(9) });
        Op(f, id, new JsonObject { ["op"] = "axes", ["on"] = false });
        var axis = (string)Read(f, id)["axes"]!["x"]![1]!["name"]!;
        Op(f, id, new JsonObject { ["op"] = "setKnife", ["id"] = "k1", ["axis"] = axis });
        // The west side now lies on an axis, which names the cell: given to the living room again.
        Op(f, id, new JsonObject { ["op"] = "assign", ["storeyId"] = p, ["space"] = "liv", ["cells"] = new JsonArray(CellAt(StoreyOf(Read(f, id), p), 3, 4)) });
        var a2 = f.Session.Query("architecture.adjustShell", new JsonObject { ["id"] = id })!.AsObject();
        var k1b = a2["spec"]!["knives"]!.AsArray().Single(x => (string?)x!["id"] == "k1")!;
        Assert.Equal(axis, (string?)k1b["axis"]);
        Assert.Equal(1.0, (double)k1b["offset"]!, 6);
    }

    [Fact]
    public void A_cut_storeys_outdoor_space_terrace_and_double_height_are_built()
    {
        var (f, p, e) = Project();
        var id = (string)f.Run("architecture.createShell", new JsonObject { ["rectangle"] = new JsonArray(0, 0, 12, 9) })!["id"]!;
        var r = Read(f, id);
        // E set back 3 m from the east: a terrace on P's roof; a diagonal knife makes E a cut storey.
        var east = (string)StoreyOf(r, e)["segments"]!.AsArray().Single(x => (string?)x!["facing"] == "E")!["id"]!;
        Op(f, id, new JsonObject { ["op"] = "push", ["storeyId"] = e, ["segment"] = east, ["by"] = -3 });
        Op(f, id, new JsonObject { ["op"] = "knife", ["id"] = "d1", ["dir"] = "d", ["a"] = new JsonArray(0, 3), ["b"] = new JsonArray(3, 0), ["storeyId"] = e });
        Op(f, id, new JsonObject { ["op"] = "knife", ["id"] = "k1", ["dir"] = "x", ["at"] = 5, ["storeyId"] = e });
        var se = StoreyOf(Read(f, id), e);
        Op(f, id, new JsonObject { ["op"] = "room", ["id"] = "balc", ["kind"] = "outdoor", ["function"] = "balcony" });
        Op(f, id, new JsonObject { ["op"] = "room", ["id"] = "liv", ["function"] = "Living" });
        Op(f, id, new JsonObject { ["op"] = "assign", ["storeyId"] = e, ["space"] = "balc", ["cells"] = new JsonArray(CellAt(se, 0.5, 0.5)) });
        Op(f, id, new JsonObject { ["op"] = "assign", ["storeyId"] = e, ["space"] = "liv", ["cells"] = new JsonArray(CellAt(se, 7, 4)) });
        // The west part above the room below: a double height.
        Op(f, id, new JsonObject { ["op"] = "void", ["storeyId"] = e, ["cells"] = new JsonArray(CellAt(se, 2, 6)), ["on"] = true });
        Op(f, id, new JsonObject { ["op"] = "rules", ["rules"] = new JsonObject { ["terraces"] = "build" } });
        var b = f.Run("architecture.applyShell", new JsonObject { ["id"] = id })!;
        Assert.True((bool)b["built"]!, b.ToJsonString());

        var outdoor = On(f, IfcClass.Space, e).Where(OutdoorSpaces.Is).ToList();
        // The balcony (its triangle) and the terrace on P's roof east of E.
        Assert.Equal(2, outdoor.Count);
        Assert.All(outdoor, o => Assert.Equal("EXTERNAL", o.PredefinedType));
        Assert.Contains(outdoor, o => o.Name == "Terrace");
        // Their parts: floors and edges (a parapet or a railing on their open sides).
        Assert.True(f.Model.Entities.Count(x => x.Str(OutdoorSpaces.OfKey) is { } of && outdoor.Any(o => o.Id == of)) >= 3);
        // No shell wall along the balcony's open sides; the diagonal between it and the double height a shell wall.
        var walls = On(f, IfcClass.Wall, e);
        Assert.DoesNotContain(walls, w => { var (a, z) = (Walls.Start(w), Walls.End(w)); return Math.Abs(a.Y) < 1e-6 && Math.Abs(z.Y) < 1e-6 && Math.Min(a.X, z.X) < 2.9; });
        Assert.Contains(walls, w => { var (a, z) = (Walls.Start(w), Walls.End(w)); return Math.Abs(a.X - z.X) > 0.1 && Math.Abs(a.Y - z.Y) > 0.1; });
        // The double height: a void in E's floor, a railing between it and the living room.
        var floor = On(f, IfcClass.Slab, e).Where(x => x.Str(OutdoorSpaces.OfKey) == null).ToList();
        Assert.Contains(floor, x => f.Model.RelatedOf(x.Id, IfcClass.RelVoidsElement).Any());
        Assert.NotEmpty(On(f, Railings.Class, e));
        var first = Made(f, id);
        f.Run("architecture.buildShell", new JsonObject { ["id"] = id });
        Assert.Equal(first, Made(f, id));
    }
}
