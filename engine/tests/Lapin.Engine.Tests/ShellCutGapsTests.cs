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
/// Cut storeys, the last differences with the grid's (docs/plan-shell-volume.md): the stair fitted in its cell's own shape, not its
/// bounding box; the roles brush's boundaries and edges (a whole boundary, a piece of a line, a piece of a leaning line) on a cut
/// storey; a grid storey's terraces and stair void against the storey actually below it, a cut one too.
/// </summary>
public class ShellCutGapsTests
{
    static (Fixture F, string[] S) Project(int above)
    {
        var f = new Fixture(new ArchitectureModule(), new DraftingModule(), new StudioModule());
        var first = Spatial.Storeys(f.Model).First();
        f.Run("storey.update", new JsonObject { ["id"] = first.Id, ["name"] = "P", ["elevation"] = 0, ["height"] = 3 });
        foreach (var extra in Spatial.Storeys(f.Model).Skip(1).ToList()) f.Run("element.delete", new JsonObject { ["ids"] = new JsonArray(extra.Id) });
        if (above > 0) f.Run("storey.createMany", new JsonObject { ["heights"] = new JsonArray([.. Enumerable.Range(0, above).Select(_ => (JsonNode)3.0)]), ["name"] = "E{n}", ["start"] = 1 });
        return (f, [.. Spatial.Storeys(f.Model).Select(s => s.Id)]);
    }

    static JsonObject Read(Fixture f, string id) => f.Session.Query("architecture.readShell", new JsonObject { ["id"] = id })!.AsObject();
    static JsonObject StoreyOf(JsonObject r, string sid) => r["storeys"]!.AsArray().Select(s => s!.AsObject()).Single(s => (string?)s["storeyId"] == sid);
    static JsonObject Op(Fixture f, string id, JsonObject op) => f.Run("architecture.editShell", new JsonObject { ["id"] = id, ["op"] = op })!.AsObject();
    static List<string> Made(Fixture f, string id) => [.. f.Model.Entities.Where(e => e.Attrs["spaceLayout"] is JsonObject o && (string?)o["layout"] == "shell:" + id).Select(e => e.Id).Order()];
    static List<Entity> On(Fixture f, string cls, string storey) => [.. f.Model.OfClass(cls).Where(e => Spatial.StoreyOf(f.Model, e.Id)?.Id == storey)];
    // A cut storey's cell by its ring, a grid storey's by its rectangles.
    static string CellAt(JsonObject storey, double x, double y) =>
        (string)storey["cells"]!.AsArray().Single(c => c!["rings"] is JsonArray rs
            ? Polygon2.Contains(rs[0]!.AsArray().Select(Args.PointOf).ToList(), new Vec2(x, y))
            : c["rects"]!.AsArray().Any(r => (double)r![0]! < x && x < (double)r[2]! && (double)r[1]! < y && y < (double)r[3]!))!["id"]!;
    static JsonArray Pt(double x, double y) => new(x, y);

    /// <summary>A stair's plan outline in the model's coordinates (its flights and landings).</summary>
    static List<Vec2> StairOutline(Fixture f, Entity stair)
    {
        var (r, place, _) = StairBuilder.Resolve(f.Model, stair)!.Value;
        var (d, n) = (place.Dir, new Vec2(-place.Dir.Y, place.Dir.X));
        return [.. r.Footprint().SelectMany(x => x).Select(p => place.At + d * p.X + n * p.Y)];
    }

    [Fact]
    public void A_cut_storeys_stair_is_fitted_in_its_cells_own_shape()
    {
        var (f, s) = Project(1);
        var (p, e) = (s[0], s[1]);
        // A rectangle cut by a diagonal from (4.5, 0) to (12, 7.5): the stair's cell a right triangle, its bounding box 7.5 × 7.5.
        var id = (string)f.Run("architecture.createShell", new JsonObject { ["rectangle"] = new JsonArray(0, 0, 12, 9) })!["id"]!;
        Op(f, id, new JsonObject { ["op"] = "knife", ["id"] = "d1", ["dir"] = "d", ["a"] = Pt(4.5, 0), ["b"] = Pt(12, 7.5), ["every"] = true });
        Op(f, id, new JsonObject { ["op"] = "room", ["id"] = "st", ["kind"] = "stair" });
        var r = Read(f, id);
        foreach (var sid in new[] { p, e })
            Op(f, id, new JsonObject { ["op"] = "assign", ["storeyId"] = sid, ["space"] = "st", ["cells"] = new JsonArray(CellAt(StoreyOf(r, sid), 10, 2)) });
        var b = f.Run("architecture.applyShell", new JsonObject { ["id"] = id })!;
        Assert.True((bool)b["built"]!, b.ToJsonString());
        var stair = On(f, IfcClass.Stair, p).Single();
        // Its every corner inside the triangle (inside the walls' faces: 0.1 m of margin is enough to say so), so turned along the diagonal.
        var cell = new List<Vec2> { new(4.5, 0), new(12, 0), new(12, 7.5) };
        Assert.All(StairOutline(f, stair), q => Assert.True(Polygon2.Contains(cell, q), $"{q} is outside the stair's cell"));
        Assert.NotEqual(0.0, stair.Num("rotation") % 90, 3);
        Assert.Contains(b["stairs"]!.AsArray(), x => (bool)x!["fits"]!);
        Assert.DoesNotContain(b["warnings"]!.AsArray(), w => ((string?)w)!.Contains("bounding box"));
        // Built again: the same stair, the same place.
        var (first, at) = (Made(f, id), stair.Attrs["at"]!.ToJsonString());
        f.Run("architecture.buildShell", new JsonObject { ["id"] = id });
        Assert.Equal(first, Made(f, id));
        Assert.Equal(at, f.Model.Get(stair.Id)!.Attrs["at"]!.ToJsonString());

        // A triangle too small for any stair: made as it is, said.
        Op(f, id, new JsonObject { ["op"] = "setKnife", ["id"] = "d1", ["a"] = Pt(10, 0), ["b"] = Pt(12, 2) });
        r = Read(f, id);
        foreach (var sid in new[] { p, e })
            Op(f, id, new JsonObject { ["op"] = "assign", ["storeyId"] = sid, ["space"] = "st", ["cells"] = new JsonArray(CellAt(StoreyOf(r, sid), 11.5, 0.3)) });
        var small = f.Run("architecture.applyShell", new JsonObject { ["id"] = id })!;
        Assert.Contains(small["warnings"]!.AsArray(), w => ((string?)w)!.Contains("does not fit"));
        Assert.Contains(small["stairs"]!.AsArray(), x => !(bool)x!["fits"]!);
    }

    [Fact]
    public void A_cut_storeys_boundaries_take_roles_a_whole_boundary_a_piece_and_a_piece_of_a_leaning_side()
    {
        var (f, s) = Project(0);
        var p = s[0];
        // 12 m along the south, the east side leaning in to 10 m at the north; a knife at x 6, one at y 4 west of it.
        var id = (string)f.Run("architecture.createShell", new JsonObject { ["footprint"] = new JsonArray(Pt(0, 0), Pt(12, 0), Pt(10, 9), Pt(0, 9)) })!["id"]!;
        Op(f, id, new JsonObject { ["op"] = "knife", ["id"] = "k1", ["dir"] = "x", ["at"] = 6, ["storeyId"] = p });
        Op(f, id, new JsonObject { ["op"] = "knife", ["id"] = "k2", ["dir"] = "y", ["at"] = 4, ["to"] = "k1", ["storeyId"] = p });
        var st = StoreyOf(Read(f, id), p);
        Op(f, id, new JsonObject { ["op"] = "room", ["id"] = "liv", ["function"] = "Living" });
        Op(f, id, new JsonObject { ["op"] = "room", ["id"] = "bed", ["function"] = "Bedroom" });
        Op(f, id, new JsonObject { ["op"] = "room", ["id"] = "hall", ["function"] = "Circulation" });
        Op(f, id, new JsonObject { ["op"] = "assign", ["storeyId"] = p, ["space"] = "hall", ["cells"] = new JsonArray(CellAt(st, 3, 2)) });
        Op(f, id, new JsonObject { ["op"] = "assign", ["storeyId"] = p, ["space"] = "bed", ["cells"] = new JsonArray(CellAt(st, 3, 6)) });
        Op(f, id, new JsonObject { ["op"] = "assign", ["storeyId"] = p, ["space"] = "liv", ["cells"] = new JsonArray(CellAt(st, 9, 4)) });

        // The roles read on a cut storey: the leaning side a shell piece ("d"), the knife at x 6 partitions, nothing overridden.
        var roles = StoreyOf(Read(f, id), p)["roles"]!.AsArray().Select(x => x!.AsObject()).ToList();
        var leaning = roles.Single(x => (string?)x["dir"] == "d");
        Assert.Equal("shell", (string?)leaning["role"]);
        Assert.Equal("liv", (string?)leaning["low"]);
        Assert.Equal("outside", (string?)leaning["high"]);
        Assert.Contains(roles, x => (string?)x["dir"] == "x" && (string?)x["role"] == "partition" && (string?)x["low"] is "hall" or "liv");
        Assert.All(roles, x => Assert.False((bool)x["override"]!));

        // A piece of the leaning side glazed (two points on it), the whole hall | living boundary open, a piece of x 6 a railing.
        Op(f, id, new JsonObject { ["op"] = "edge", ["storeyId"] = p, ["p"] = Pt(11.5, 2.25), ["q"] = Pt(10.5, 6.75), ["role"] = "glazed" });
        Op(f, id, new JsonObject { ["op"] = "edge", ["storeyId"] = p, ["a"] = "hall", ["b"] = "liv", ["role"] = "open" });
        Op(f, id, new JsonObject { ["op"] = "edge", ["storeyId"] = p, ["dir"] = "x", ["at"] = 6, ["from"] = 5, ["to"] = 7, ["role"] = "railing" });
        var edges = f.Model.Get(id)!.Attrs["edges"]!.AsArray();
        Assert.Equal(3, edges.Count);
        // The leaning piece kept as two points (rounded to the millimetre, in order); an axis-parallel one given as points reads as a line's piece.
        Assert.Contains(edges, x => x!["p"] is JsonArray && (double)x["p"]![0]! == 10.5);
        roles = StoreyOf(Read(f, id), p)["roles"]!.AsArray().Select(x => x!.AsObject()).ToList();
        Assert.Contains(roles, x => (string?)x["dir"] == "d" && (string?)x["role"] == "glazed" && (bool)x["override"]!);
        Assert.Contains(roles, x => (string?)x["dir"] == "d" && (string?)x["role"] == "shell");
        Assert.Contains(roles, x => (string?)x["role"] == "open" && (bool)x["override"]!);
        Assert.Contains(roles, x => (string?)x["role"] == "railing" && (bool)x["override"]!);

        var b = f.Run("architecture.applyShell", new JsonObject { ["id"] = id })!;
        Assert.True((bool)b["built"]!, b.ToJsonString());
        // The curtain wall on the leaning side between the two points; the rest of that side shell walls.
        var cw = On(f, "IfcCurtainWall", p).Single();
        var (c1, c2) = (Args.PointOf(cw.Attrs["start"]), Args.PointOf(cw.Attrs["end"]));
        Assert.Equal(2.25, Math.Min(c1.Y, c2.Y), 3);
        Assert.Equal(6.75, Math.Max(c1.Y, c2.Y), 3);
        var walls = On(f, IfcClass.Wall, p);
        bool Leaning(Entity w) { var (a, z) = (Walls.Start(w), Walls.End(w)); return Math.Abs(a.X - z.X) > 0.1 && Math.Abs(a.Y - z.Y) > 0.1; }
        Assert.Equal(2, walls.Count(Leaning));
        // No wall between the hall and the living room (open: a room separation line), a railing on x 6 from 5 to 7, walls beside it.
        Assert.DoesNotContain(walls, w => Math.Abs(Walls.Start(w).X - 6) < 1e-6 && Math.Abs(Walls.End(w).X - 6) < 1e-6 && Math.Max(Walls.Start(w).Y, Walls.End(w).Y) <= 4 + 1e-6);
        var rail = On(f, Railings.Class, p).Single();
        Assert.Equal(2, walls.Count(w => Math.Abs(Walls.Start(w).X - 6) < 1e-6 && Math.Abs(Walls.End(w).X - 6) < 1e-6));
        Assert.NotEmpty(On(f, RoomDividers.Class, p));
        _ = rail;
        var first = Made(f, id);
        f.Run("architecture.buildShell", new JsonObject { ["id"] = id });
        Assert.Equal(first, Made(f, id));

        // The same piece given again with no role: taken away (its target matched by its points, in either order).
        Op(f, id, new JsonObject { ["op"] = "edge", ["storeyId"] = p, ["p"] = Pt(10.5, 6.75), ["q"] = Pt(11.5, 2.25) });
        Assert.Equal(2, f.Model.Get(id)!.Attrs["edges"]!.AsArray().Count);
        // A piece of no length refused.
        Assert.ThrowsAny<Exception>(() => Op(f, id, new JsonObject { ["op"] = "edge", ["storeyId"] = p, ["p"] = Pt(11, 4.5), ["q"] = Pt(11, 4.5), ["role"] = "glazed" }));
    }

    [Fact]
    public void A_grid_storeys_terraces_and_stair_void_are_against_the_cut_storey_below_it()
    {
        var (f, s) = Project(2);
        var (p, e1, e2) = (s[0], s[1], s[2]);
        var id = (string)f.Run("architecture.createShell", new JsonObject { ["rectangle"] = new JsonArray(0, 0, 12, 9) })!["id"]!;
        // E1 leans in on the east (a cut storey); E2 is set back to x 8 (a grid storey again).
        Op(f, id, new JsonObject { ["op"] = "outline", ["storeyId"] = e1, ["loops"] = new JsonArray(new JsonArray(Pt(0, 0), Pt(12, 0), Pt(10, 9), Pt(0, 9))) });
        Op(f, id, new JsonObject { ["op"] = "outline", ["storeyId"] = e2, ["loops"] = new JsonArray(new JsonArray(Pt(0, 0), Pt(8, 0), Pt(8, 9), Pt(0, 9))) });
        Op(f, id, new JsonObject { ["op"] = "knife", ["id"] = "k1", ["dir"] = "x", ["at"] = 4, ["every"] = true });
        Op(f, id, new JsonObject { ["op"] = "knife", ["id"] = "k2", ["dir"] = "y", ["at"] = 4, ["to"] = "k1", ["every"] = true });
        Op(f, id, new JsonObject { ["op"] = "room", ["id"] = "st", ["kind"] = "stair" });
        var r = Read(f, id);
        foreach (var sid in s)
            Op(f, id, new JsonObject { ["op"] = "assign", ["storeyId"] = sid, ["space"] = "st", ["cells"] = new JsonArray(CellAt(StoreyOf(r, sid), 2, 2)) });
        Op(f, id, new JsonObject { ["op"] = "rules", ["rules"] = new JsonObject { ["terraces"] = "build" } });
        var b = f.Run("architecture.applyShell", new JsonObject { ["id"] = id })!;
        Assert.True((bool)b["built"]!, b.ToJsonString());

        // E2's terrace is what E1 leaves uncovered: the trapezoid x 8 to the leaning side (27 m²), not P's 4 × 9 m.
        var terrace = b["terraces"]!.AsArray().Single(x => (string?)x!["storey"] == "L3")!;
        Assert.Equal("L2", (string?)terrace["below"]);
        Assert.Equal(27, (double)terrace["area"]!, 3);
        Assert.True((bool)terrace["built"]!);
        var outdoor = On(f, IfcClass.Space, e2).Where(OutdoorSpaces.Is).Single();
        Assert.Equal("Terrace", outdoor.Name);
        // The stair from P through E1 to E2: its void in E1's floor and in E2's.
        Assert.Equal(2, f.Model.OfClass(IfcClass.Stair).Count());
        foreach (var sid in new[] { e1, e2 })
            Assert.Contains(On(f, IfcClass.Slab, sid).Where(x => x.Str(OutdoorSpaces.OfKey) == null), x => f.Model.RelatedOf(x.Id, IfcClass.RelVoidsElement).Any());
        // Built again: every id kept, the outdoor spaces' parts too, and the cut storey's walls whole (the terraces' parapets,
        // made again after them, no longer cut them short).
        List<string> Parts() => [.. f.Model.Entities.Where(x => x.Str(OutdoorSpaces.OfKey) != null).Select(x => x.Id).Order()];
        var (first, parts) = (Made(f, id), Parts());
        f.Run("architecture.buildShell", new JsonObject { ["id"] = id });
        Assert.Equal(first, Made(f, id));
        Assert.Equal(parts, Parts());
        Assert.Contains(On(f, IfcClass.Wall, e1), w => Walls.Start(w).X == 12 && Walls.Start(w).Y == 0 && Walls.End(w).X == 10);
    }
}
