using System.Text.Json.Nodes;
using Lapin.Architecture;
using Lapin.Drafting;
using Lapin.Model;
using Lapin.Platform;
using Lapin.Studio;
using Xunit;

namespace Lapin.Engine.Tests;

/// <summary>
/// Cut cells and diagonal knives (docs/plan-shell-volume.md §2.7, decision 3674; stage 6): a footprint with a leaning side is
/// cut into polygons by its knives and built (its leaning wall, a room per cell, its floor); a diagonal knife cuts any storey
/// it is on into polygons; a storey of cut cells and one of the grid's built together, again with the same ids.
/// </summary>
public class ShellCutTests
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

    [Fact]
    public void A_leaning_facade_is_cut_into_polygon_cells_and_built()
    {
        var (f, p, _) = Project();
        // 12 m along the south, the east side leaning in to 10 m at the north.
        var id = (string)f.Run("architecture.createShell", new JsonObject { ["footprint"] = new JsonArray(new JsonArray(0, 0), new JsonArray(12, 0), new JsonArray(10, 9), new JsonArray(0, 9)) })!["id"]!;
        Op(f, id, new JsonObject { ["op"] = "knife", ["dir"] = "x", ["at"] = 6, ["every"] = true });
        var s = StoreyOf(Read(f, id), p);
        Assert.False((bool)s["orthogonal"]!);
        var cells = s["cells"]!.AsArray();
        Assert.Equal(2, cells.Count);
        Assert.All(cells, c => Assert.NotNull(c!["rings"]));
        Assert.Equal(54, (double)cells.Single(c => (double)c!["seed"]![0]! < 6)!["area"]!, 6);
        Assert.Equal(45, (double)cells.Single(c => (double)c!["seed"]![0]! > 6)!["area"]!, 6); // the trapezoid 6..12 at the south, 6..10 at the north
        Assert.Empty(s["problems"]!.AsArray());
        // Built: four shell walls (one leaning), the knife's partition, two rooms, the floor.
        var b = f.Run("architecture.applyShell", new JsonObject { ["id"] = id })!;
        Assert.True((bool)b["built"]!, b.ToJsonString());
        var walls = f.Model.OfClass(IfcClass.Wall).Where(w => Spatial.StoreyOf(f.Model, w.Id)?.Id == p).ToList();
        Assert.Contains(walls, w => { var (a, e) = (Walls.Start(w), Walls.End(w)); return Math.Abs(a.X - e.X) > 0.1 && Math.Abs(a.Y - e.Y) > 0.1; });
        Assert.Equal(5, walls.Count);
        Assert.Equal(2, f.Model.OfClass(IfcClass.Space).Count(r => Spatial.StoreyOf(f.Model, r.Id)?.Id == p));
        Assert.NotEmpty(StoreyOf(Read(f, id), p)["built"]!["knives"]!["k1"]!.AsArray());
        // Built again after the knife moved: the same ids.
        var first = Made(f, id);
        Op(f, id, new JsonObject { ["op"] = "moveKnife", ["id"] = "k1", ["to"] = 5 });
        f.Run("architecture.applyShell", new JsonObject { ["id"] = id });
        Assert.Equal(first, Made(f, id));
    }

    [Fact]
    public void A_diagonal_knife_cuts_its_storey_into_polygons_beside_a_storey_of_the_grid()
    {
        var (f, p, e) = Project();
        var id = (string)f.Run("architecture.createShell", new JsonObject { ["rectangle"] = new JsonArray(0, 0, 12, 9) })!["id"]!;
        Op(f, id, new JsonObject { ["op"] = "knife", ["dir"] = "x", ["at"] = 6, ["storeyId"] = p });
        Op(f, id, new JsonObject { ["op"] = "knife", ["dir"] = "d", ["a"] = new JsonArray(0, 0.04), ["b"] = new JsonArray(12, 9), ["storeyId"] = e });
        var r = Read(f, id);
        // The ground floor stays the grid's: rectangles; the upper floor two triangles of 54 m².
        Assert.All(StoreyOf(r, p)["cells"]!.AsArray(), c => Assert.Null(c!["rings"]));
        var tri = StoreyOf(r, e)["cells"]!.AsArray();
        Assert.Equal(2, tri.Count);
        Assert.All(tri, c => Assert.Equal(54, (double)c!["area"]!, 6));
        var k = StoreyOf(r, e)["knives"]!.AsArray().Single(x => (string?)x!["id"] == "k2")!;
        Assert.Equal("d", (string)k["dir"]!);
        // The text holds the ground floor; the upper floor is built beside it.
        var text = (string)f.Session.Query("architecture.shellLayout", new JsonObject { ["id"] = id })!["text"]!;
        Assert.Contains("L1 ", text);
        Assert.DoesNotContain("L2 ", text);
        Op(f, id, new JsonObject { ["op"] = "room", ["id"] = "living", ["function"] = "Living" });
        var west = (string)tri.Single(c => (double)c!["seed"]![0]! < (double)c["seed"]![1]! * 12 / 9)!["id"]!;
        Op(f, id, new JsonObject { ["op"] = "assign", ["storeyId"] = e, ["space"] = "living", ["cells"] = new JsonArray(west) });
        var b = f.Run("architecture.applyShell", new JsonObject { ["id"] = id })!;
        Assert.True((bool)b["built"]!, b.ToJsonString());
        var upper = f.Model.OfClass(IfcClass.Wall).Where(w => Spatial.StoreyOf(f.Model, w.Id)?.Id == e).ToList();
        Assert.Equal(5, upper.Count); // four sides and the diagonal
        Assert.Contains(f.Model.OfClass(IfcClass.Space), x => x.Name == "Living" && Spatial.StoreyOf(f.Model, x.Id)?.Id == e);
        Assert.NotEmpty(StoreyOf(Read(f, id), e)["built"]!["knives"]!["k2"]!.AsArray());
        var first = Made(f, id);
        f.Run("architecture.buildShell", new JsonObject { ["id"] = id });
        Assert.Equal(first, Made(f, id));
    }
}
