using System.Text.Json.Nodes;
using Lapin.Architecture;
using Lapin.Civil;
using Lapin.Geometry;
using Lapin.Model;
using Lapin.Platform;

namespace Lapin.Engine.Tests;

/// <summary>
/// A terrain's own outline filleted or chamfered (forum topic 230, decision 1169): the corners of a terrain made on an outline
/// are rounded or cut on that outline itself, not on a parcel the terrain does not have; its outline stays its points (the new
/// corners become points at the ground's height, the corner cut away takes its point with it); one undo step. A terrain with a
/// parcel keeps the parcel's corners for a command that names no outline, as before.
/// </summary>
public sealed class TerrainOutlineCornerTests
{
    static JsonArray P(params double[] v) => new([.. v.Select(x => (JsonNode)x)]);
    static JsonArray Pts(params double[][] pts) => new([.. pts.Select(p => (JsonNode)P(p))]);
    static Fixture F() => new(new ArchitectureModule(), new CivilModule());

    /// <summary>A 10 × 8 terrain on an outline, its corners at 1, 2, 3 and 2 m, with no interior points.</summary>
    static (Fixture F, string Id) Outlined()
    {
        var f = F();
        var id = (string)f.Run("civil.addTerrainOnOutline", new JsonObject
        {
            ["storeyId"] = f.Storey, ["points"] = Pts([0, 0, 1], [10, 0, 2], [10, 8, 3], [0, 8, 2]), ["spacing"] = 0,
        })!["id"]!;
        return (f, id);
    }

    static double? ZAt(Entity t, Vec2 p) => Terrains.Points(t).Where(q => (q.Xy - p).Length < 1e-6).Select(q => (double?)q.Z).FirstOrDefault();

    [Fact]
    public void A_corner_of_a_terrain_made_on_an_outline_is_filleted_on_its_own_outline_without_a_parcel()
    {
        var (f, t) = Outlined();
        f.Run("civil.roundCorner", new JsonObject { ["id"] = t, ["index"] = 0, ["radius"] = 2, ["outline"] = "boundary" });
        var e = f.Model.Get(t)!;
        var corners = ArcOutline.CornersOf(e, Terrains.BoundaryKey);
        Assert.Equal(5, corners.Count);
        Assert.Null(e.Attrs["parcel"]);
        // The arc runs from (2, 0) to (0, 2): its two ends are corners now, the edge between them an arc.
        Assert.Contains(corners, c => (c - new Vec2(2, 0)).Length < 1e-9);
        Assert.Contains(corners, c => (c - new Vec2(0, 2)).Length < 1e-9);
        Assert.Contains(ArcOutline.RisesOf(e, Terrains.BoundaryKey, Terrains.BoundaryArcs)!, r => Math.Abs(r) > 1e-6);
        // Still its points: none at the corner cut away; the new corners at the ground's height there, along the old edges.
        Assert.True(TerrainOutlines.Holds(e));
        Assert.Null(ZAt(e, new Vec2(0, 0)));
        Assert.Equal(1.2, ZAt(e, new Vec2(2, 0))!.Value, 6);
        Assert.Equal(1.25, ZAt(e, new Vec2(0, 2))!.Value, 6);
        // The ground ends on the arc: no point of the terrain outside it.
        Assert.All(Terrains.Points(e), p => Assert.True(Polygon2.Contains(ArcOutline.Points(corners, ArcOutline.RisesOf(e, Terrains.BoundaryKey, Terrains.BoundaryArcs)), p.Xy) || TerrainOutlines.Vertices(corners, ArcOutline.RisesOf(e, Terrains.BoundaryKey, Terrains.BoundaryArcs)).Any(v => (v.P - p.Xy).Length < 1e-6)));
        // One undo step.
        f.Session.Undo();
        Assert.Equal(4, ArcOutline.CornersOf(f.Model.Get(t)!, Terrains.BoundaryKey).Count);
        Assert.Equal(1, ZAt(f.Model.Get(t)!, new Vec2(0, 0))!.Value, 9);
    }

    [Fact]
    public void A_terrain_without_a_parcel_takes_its_own_outline_unnamed_and_a_chamfer_cuts_it()
    {
        var (f, t) = Outlined();
        // Named no outline, and the terrain has no parcel: its own outline, no "the terrain has no parcel".
        f.Run("civil.chamferCorner", new JsonObject { ["id"] = t, ["index"] = 2, ["distance"] = 1 });
        var e = f.Model.Get(t)!;
        var corners = ArcOutline.CornersOf(e, Terrains.BoundaryKey);
        Assert.Equal(5, corners.Count);
        Assert.Contains(corners, c => (c - new Vec2(10, 7)).Length < 1e-9);
        Assert.Contains(corners, c => (c - new Vec2(9, 8)).Length < 1e-9);
        Assert.Null(ZAt(e, new Vec2(10, 8)));
        Assert.Equal(2.875, ZAt(e, new Vec2(10, 7))!.Value, 6);
    }

    [Fact]
    public void A_terrain_with_a_parcel_rounds_the_parcel_unless_its_outline_is_named()
    {
        var (f, t) = Outlined();
        f.Run("civil.setParcel", new JsonObject { ["terrainId"] = t, ["points"] = Pts([1, 1], [9, 1], [9, 7], [1, 7]) });
        f.Run("civil.roundCorner", new JsonObject { ["id"] = t, ["index"] = 0, ["radius"] = 1 });
        var e = f.Model.Get(t)!;
        Assert.Equal(5, ArcOutline.CornersOf(e, "parcel").Count);
        Assert.Equal(4, ArcOutline.CornersOf(e, Terrains.BoundaryKey).Count);
        f.Run("civil.roundCorner", new JsonObject { ["id"] = t, ["index"] = 1, ["radius"] = 1, ["outline"] = "boundary" });
        e = f.Model.Get(t)!;
        Assert.Equal(5, ArcOutline.CornersOf(e, "parcel").Count);
        Assert.Equal(5, ArcOutline.CornersOf(e, Terrains.BoundaryKey).Count);
        // A terrain with no outline of its own (a convex hull) says so when its outline is named.
        var flat = (string)f.Run("civil.addFlatTerrain", new JsonObject { ["x1"] = 20, ["y1"] = 0, ["x2"] = 30, ["y2"] = 10 })!["id"]!;
        var ex = Assert.Throws<CommandException>(() => f.Run("civil.roundCorner", new JsonObject { ["id"] = flat, ["index"] = 0, ["radius"] = 1, ["outline"] = "boundary" }));
        Assert.Contains("boundary", ex.Message);
    }
}
