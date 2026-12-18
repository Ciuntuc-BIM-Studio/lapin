using System.Text.Json.Nodes;
using Lapin.Architecture;
using Lapin.Drafting;
using Lapin.Geometry;
using Lapin.Model;
using Lapin.Platform;
using Lapin.Studio;

namespace Lapin.Engine.Tests;

/// <summary>
/// Sweep along picked edges of another element (docs/plan-unified-modelling.md §4.4, stage U5, decision 3803; forum topic 548,
/// benlungu): a profile swept along a slab's or a wall's edge. Live by default (§10 answer 10): the sweep keeps the edges
/// (<c>pathRef</c>) and follows the element when it is reshaped, moved or raised, in the same undo step; <c>copy</c> sweeps along a
/// 3D path of its own that stays; Let go turns a live one into a copy; a lost edge keeps the last path, said.
/// </summary>
public sealed class SweepPathRefTests
{
    static Fixture F() => new(new ArchitectureModule(), new DraftingModule(), new StudioModule());
    static JsonArray P(double x, double y) => [x, y];
    static JsonArray P3(double x, double y, double z) => [x, y, z];
    static string Id(JsonNode? r) => (string)r!["id"]!;
    static double Vol(Fixture f, string id) => f.Session.Geometry(id)!.Parts.Sum(p => Measure.Volume(p.Solid));

    static string Slab(Fixture f, double x1 = 6, double y1 = 4) => Id(f.Run("architecture.addSlab", new JsonObject
    {
        ["storeyId"] = f.Storey, ["points"] = new JsonArray(P(0, 0), P(x1, 0), P(x1, y1), P(0, y1)),
    }));

    /// <summary>A reference plane square to x through (x, 0, 0) (its own x along the world's y, its y up), as a face's plane is.</summary>
    static string EndPlane(Fixture f, double x = 0) =>
        Id(f.Run("view.create", new JsonObject { ["kind"] = "plane", ["points"] = new JsonArray(P3(x, 0, 0), P3(x, 1, 0), P3(x, 0, 1)) }));

    /// <summary>A w × h rectangle on the end plane, its lower left corner at (y, z) in the world.</summary>
    static string Profile(Fixture f, string plane, double y, double z, double w = 0.2, double h = 0.1) => (string)f.Run("drafting.draw", new JsonObject
    {
        ["viewId"] = plane,
        ["shape"] = new JsonObject { ["type"] = "polyline", ["pts"] = new JsonArray(P(y, z), P(y + w, z), P(y + w, z + h), P(y, z + h)), ["closed"] = true },
    })!["ids"]![0]!;

    /// <summary>The top of an element's body and its south side (y min).</summary>
    static (double Top, double South) TopSouth(Fixture f, string id) { var (lo, hi) = f.Bounds(id); return (hi.Z, lo.Y); }

    /// <summary>A click on the element's top face 1 cm in from its south edge, at x: the edge SWEEP's Edges takes there.</summary>
    static JsonObject TopEdgeClick(Fixture f, string id, double x)
    {
        var (top, south) = TopSouth(f, id);
        return new JsonObject { ["id"] = id, ["point"] = P3(x, south + 0.01, top), ["normal"] = P3(0, 0, 1) };
    }

    [Fact]
    public void A_profile_swept_along_a_slabs_top_edge_follows_the_slab_reshaped_moved_and_raised()
    {
        var f = F();
        var slab = Slab(f);
        var (top, south) = TopSouth(f, slab);
        // A 0.2 × 0.1 nosing standing on the slab's south top edge at its west end, along the 6 m edge: 0.12 m³.
        var plane = EndPlane(f);
        var profile = Profile(f, plane, south, top);
        var r = f.Run("studio.sweep", new JsonObject { ["profileId"] = profile, ["pathRef"] = new JsonArray(TopEdgeClick(f, slab, 3)) })!;
        var sweep = Id(r);
        var e = f.Model.Get(sweep)!;
        Assert.Equal("followMe", e.Str("operation"));
        var refs = e.Attrs[StudioModule.PathRefKey]!.AsArray();
        Assert.Single(refs);
        Assert.Equal(slab, (string)refs[0]!["id"]!);
        Assert.Equal(0.2 * 0.1 * 6, Vol(f, sweep), 6);
        // The query the command line names the edge by.
        var edge = f.Session.Query("studio.edgeAt", TopEdgeClick(f, slab, 3))!;
        Assert.Equal(6, (double)edge["length"]!, 9);

        // The slab made 8 m long: the live sweep runs along the whole edge again, in the same undo step.
        var gid = e.Id;
        f.Run("architecture.updateSlab", new JsonObject { ["id"] = slab, ["points"] = new JsonArray(P(0, 0), P(8, 0), P(8, 4), P(0, 4)) });
        Assert.Equal(0.2 * 0.1 * 8, Vol(f, sweep), 6);
        Assert.Equal(gid, f.Model.Get(sweep)!.Id);
        f.Session.Undo();
        Assert.Equal(0.2 * 0.1 * 6, Vol(f, sweep), 6);
        f.Session.Redo();

        // Moved 3 m along y: the edge goes with it, the solid along it (its x reach the same, 0 → 8).
        var was = f.Bounds(sweep);
        f.Run("element.transform", new JsonObject { ["ids"] = new JsonArray(slab), ["op"] = "move", ["by"] = P(0, 3) });
        Assert.Equal(was.Min.Y + 3, f.Bounds(sweep).Min.Y, 6);
        Assert.Equal(was.Max.X, f.Bounds(sweep).Max.X, 6);
        var refNow = f.Model.Get(sweep)!.Attrs[StudioModule.PathRefKey]![0]!;
        Assert.Equal(south + 3, (double)refNow["a"]![1]!, 6);
        Assert.Equal(0.2 * 0.1 * 8, Vol(f, sweep), 6);
        // Raised 0.5 m: the top edge found again (never the bottom one, the faces on either side say which).
        f.Run("architecture.updateSlab", new JsonObject { ["id"] = slab, ["offset"] = 0.5 });
        var (top2, _) = TopSouth(f, slab);
        Assert.Equal(top + 0.5, top2, 6);
        Assert.Equal(top2, (double)f.Model.Get(sweep)!.Attrs[StudioModule.PathRefKey]![0]!["a"]![2]!, 6);
        Assert.Equal(was.Min.Z + 0.5, f.Bounds(sweep).Min.Z, 6);
        // Turned a quarter about the origin: the nosing turns with the edge, along +y now.
        f.Run("element.transform", new JsonObject { ["ids"] = new JsonArray(slab), ["op"] = "rotate", ["center"] = P(0, 0), ["angle"] = 90 });
        var turned = f.Bounds(sweep);
        Assert.Equal(8, turned.Max.Y - turned.Min.Y, 3);
        Assert.Equal(0.2 * 0.1 * 8, Vol(f, sweep), 6);
        Assert.False(f.Model.Get(sweep)!.Bool(StudioModule.PathLostKey));
    }

    [Fact]
    public void The_slab_and_its_nosing_moved_together_move_once()
    {
        var f = F();
        var slab = Slab(f);
        var (top, south) = TopSouth(f, slab);
        var sweep = Id(f.Run("studio.sweep", new JsonObject { ["profileId"] = Profile(f, EndPlane(f), south, top), ["pathRef"] = new JsonArray(TopEdgeClick(f, slab, 3)) }));
        var was = f.Bounds(sweep);
        f.Run("element.transform", new JsonObject { ["ids"] = new JsonArray(slab, sweep), ["op"] = "move", ["by"] = P(2, 1) });
        var now = f.Bounds(sweep);
        Assert.Equal(was.Min.X + 2, now.Min.X, 6);
        Assert.Equal(was.Min.Y + 1, now.Min.Y, 6);
        Assert.Equal(0.12, Vol(f, sweep), 6);
    }

    [Fact]
    public void A_copied_path_stays_where_it_was_when_the_slab_changes()
    {
        var f = F();
        var slab = Slab(f);
        var (top, south) = TopSouth(f, slab);
        var plane = EndPlane(f);
        var r = f.Run("studio.sweep", new JsonObject { ["profileId"] = Profile(f, plane, south, top), ["pathRef"] = new JsonArray(TopEdgeClick(f, slab, 3)), ["copy"] = true })!;
        var sweep = Id(r);
        var path = (string)r["pathId"]!;
        Assert.Equal(StudioModule.Path3DClass, f.Model.Get(path)!.Class);
        Assert.Null(f.Model.Get(sweep)!.Attrs[StudioModule.PathRefKey]);
        Assert.Equal(0.12, Vol(f, sweep), 6);
        f.Run("architecture.updateSlab", new JsonObject { ["id"] = slab, ["points"] = new JsonArray(P(0, 0), P(8, 0), P(8, 4), P(0, 4)) });
        Assert.Equal(0.12, Vol(f, sweep), 6);
        // Undo once: the copied sweep and its path gone together (one step).
        f.Session.Undo();
        f.Session.Undo();
        Assert.Null(f.Model.Get(sweep));
        Assert.Null(f.Model.Get(path));
    }

    [Fact]
    public void A_profile_swept_along_a_walls_top_edge_follows_the_wall_and_lets_go()
    {
        var f = F();
        var wall = f.Wall(0, 0, 5, 0, height: 3);
        var (top, south) = TopSouth(f, wall);
        // A 0.3 × 0.05 coping strip on the wall's south top edge, from its west end: 0.3 × 0.05 × 5 = 0.075 m³.
        var plane = EndPlane(f);
        var profile = Profile(f, plane, south, top, 0.3, 0.05);
        var sweep = Id(f.Run("studio.sweep", new JsonObject { ["profileId"] = profile, ["pathRef"] = new JsonArray(TopEdgeClick(f, wall, 2.5)) }));
        Assert.Equal(0.075, Vol(f, sweep), 6);
        var (lo0, _) = f.Bounds(sweep);
        // The wall made taller: the strip rises with its top, in one undo step.
        f.Run("architecture.updateWall", new JsonObject { ["id"] = wall, ["height"] = 3.5 });
        Assert.Equal(lo0.Z + 0.5, f.Bounds(sweep).Min.Z, 6);
        Assert.Equal(0.075, Vol(f, sweep), 6);
        f.Session.Undo();
        Assert.Equal(lo0.Z, f.Bounds(sweep).Min.Z, 6);
        f.Session.Redo();

        // Let go: a 3D path of its own where it is now; the wall lowered again leaves it.
        var let = f.Run("studio.dissociate", new JsonObject { ["ids"] = new JsonArray(sweep) })!;
        var path = (string)let["paths"]![0]!;
        Assert.Equal(StudioModule.Path3DClass, f.Model.Get(path)!.Class);
        Assert.Null(f.Model.Get(sweep)!.Attrs[StudioModule.PathRefKey]);
        f.Run("architecture.updateWall", new JsonObject { ["id"] = wall, ["height"] = 3 });
        Assert.Equal(lo0.Z + 0.5, f.Bounds(sweep).Min.Z, 6);
        Assert.Equal(0.075, Vol(f, sweep), 6);
    }

    [Fact]
    public void Edges_round_a_corner_join_into_one_path_and_a_lost_edge_keeps_the_last_path()
    {
        var f = F();
        var slab = Slab(f);
        var (top, south) = TopSouth(f, slab);
        var plane = EndPlane(f);
        // The south top edge (6 m), then the east one (4 m): one path round the corner, mitred; volume ≈ section × centre line.
        var east = new JsonObject { ["id"] = slab, ["point"] = P3(6 - 0.01, 2, top), ["normal"] = P3(0, 0, 1) };
        var sweep = Id(f.Run("studio.sweep", new JsonObject { ["profileId"] = Profile(f, plane, south, top), ["pathRef"] = new JsonArray(TopEdgeClick(f, slab, 3), east) }));
        Assert.Equal(2, f.Model.Get(sweep)!.Attrs[StudioModule.PathRefKey]!.AsArray().Count);
        Assert.True(Vol(f, sweep) > 0.2 * 0.1 * 9.5 && Vol(f, sweep) < 0.2 * 0.1 * 10.5);
        // Edges that do not meet end to end are refused, as a 3D path's are.
        var north = new JsonObject { ["id"] = slab, ["point"] = P3(3, 4 - 0.01, top), ["normal"] = P3(0, 0, 1) };
        Assert.Throws<CommandException>(() => f.Run("studio.sweep", new JsonObject { ["profileId"] = Profile(f, plane, south + 1, top), ["pathRef"] = new JsonArray(TopEdgeClick(f, slab, 3), north) }));
        // The slab deleted: the sweep keeps its last path, with a Problem.
        f.Run("element.delete", new JsonObject { ["ids"] = new JsonArray(slab) });
        var g = f.Session.Geometry(sweep)!;
        Assert.NotEmpty(g.Parts);
        Assert.True(f.Model.Get(sweep)!.Bool(StudioModule.PathLostKey));
        Assert.Contains(g.Diagnostics ?? [], d => d.Contains("last path"));
    }
}
