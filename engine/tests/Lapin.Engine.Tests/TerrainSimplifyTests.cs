using System.Text.Json.Nodes;
using Lapin.Civil;
using Lapin.Geometry;
using Lapin.Platform;

namespace Lapin.Engine.Tests;

/// <summary>
/// In-app report 388 (decisions 4790–4791): (a) a terrain made simpler, fewer points within a tolerance of its ground, its
/// breaklines, boundary and hull kept, one undo step; (b) the spot levels (SP) editable: moved in plan, and their elevation typed,
/// which sets the ground there (the spot reads the ground).
/// </summary>
public sealed class TerrainSimplifyTests
{
    static Fixture F() => new(new Lapin.Architecture.ArchitectureModule(), new CivilModule());

    /// <summary>A 40 × 40 m terrain with a point every 1 m (41 × 41), heights z(x, y), datum 0.</summary>
    static string Field(Fixture f, Func<double, double, double> z)
    {
        var pts = new JsonArray();
        for (var i = 0; i <= 40; i++) for (var j = 0; j <= 40; j++) pts.Add(new JsonArray(i * 1.0, j * 1.0, z(i, j)));
        return (string)f.Run("civil.addTerrain", new JsonObject { ["points"] = pts, ["datum"] = 0, ["interval"] = 0.5, ["majorEvery"] = 2, ["depth"] = 1 })!["id"]!;
    }

    static List<Vec3> Pts(Fixture f, string t) => Terrains.Points(f.Model.Get(t)!);
    static Terrain Ground(Fixture f, string t) => Terrains.Of(f.Model.Get(t)!);

    [Fact]
    public void A_plane_keeps_only_its_hull_and_its_ground_is_the_same()
    {
        var f = F();
        var t = Field(f, (x, y) => 0.1 * x + 0.05 * y);
        var r = (JsonObject)f.Run("civil.simplifyTerrain", new JsonObject { ["id"] = t, ["tolerance"] = 0.01 })!;
        Assert.Equal(41 * 41, (int)r["before"]!);
        // A plane needs no point inside: the hull's 160 stay (those along its edges give them their heights).
        Assert.Equal(160, Pts(f, t).Count);
        Assert.Equal(160, (int)r["after"]!);
        Assert.Equal(0.1 * 13.3 + 0.05 * 27.7, Ground(f, t).ElevationAt(13.3, 27.7)!.Value, 9);
    }

    [Fact]
    public void A_hill_is_kept_within_the_tolerance_at_every_point_taken_away_and_an_undo_brings_them_back()
    {
        var f = F();
        double Z(double x, double y) => 3 * Math.Exp(-((x - 20) * (x - 20) + (y - 20) * (y - 20)) / 60);
        var t = Field(f, Z);
        var before = Pts(f, t);
        var preview = (JsonObject)f.Session.Query("civil.simplifyPreview", new JsonObject { ["id"] = t, ["tolerance"] = 0.05 })!;
        Assert.Equal(before.Count, Pts(f, t).Count);
        var r = (JsonObject)f.Run("civil.simplifyTerrain", new JsonObject { ["id"] = t, ["tolerance"] = 0.05 })!;
        Assert.Equal((int)preview["after"]!, (int)r["after"]!);
        var after = Pts(f, t);
        Assert.True(after.Count < before.Count / 3, $"{after.Count} of {before.Count}");
        Assert.True((double)r["maxError"]! <= 0.05);
        var g = Ground(f, t);
        foreach (var p in before) Assert.True(Math.Abs(g.ElevationAt(p.X, p.Y)!.Value - p.Z) <= 0.05 + 1e-9, $"at {p.X}, {p.Y}");
        // The same terrain (its id is its GlobalId), and one undo step.
        Assert.NotNull(f.Model.Get(t));
        f.Session.Undo();
        Assert.Equal(before.Count, Pts(f, t).Count);
    }

    [Fact]
    public void Its_breakline_and_boundary_stay_with_the_boundary_s_points_and_a_control()
    {
        var f = F();
        var t = Field(f, (x, y) => Math.Sin(x / 6) + 0.02 * y);
        f.Run("civil.setBreakline", new JsonObject { ["id"] = t, ["points"] = new JsonArray(new JsonArray(5, 20, 4), new JsonArray(35, 20, 4)) });
        f.Run("civil.setBoundary", new JsonObject { ["terrainId"] = t, ["points"] = new JsonArray(new JsonArray(2, 2), new JsonArray(38, 2), new JsonArray(38, 38), new JsonArray(2, 38)) });
        var centre = 20 * 41 + 30;
        f.Run("civil.setTerrainControls", new JsonObject { ["id"] = t, ["indices"] = new JsonArray(centre) });
        var lines = f.Model.Get(t)!.Attrs["breaklines"]!.ToJsonString();
        var boundary = f.Model.Get(t)!.Attrs["boundary"]!.ToJsonString();
        f.Run("civil.simplifyTerrain", new JsonObject { ["id"] = t, ["tolerance"] = 0.1 });
        var e = f.Model.Get(t)!;
        Assert.Equal(lines, e.Attrs["breaklines"]!.ToJsonString());
        Assert.Equal(boundary, e.Attrs["boundary"]!.ToJsonString());
        var pts = Terrains.Points(e);
        Assert.True(pts.Count < 41 * 41 / 2);
        // The points on the boundary's edges stay, the control too, and the breakline holds its height.
        for (var k = 2; k <= 38; k++) Assert.Contains(pts, p => p.X == k && p.Y == 2);
        Assert.Contains(pts, p => p.X == 20 && p.Y == 30);
        Assert.Single(Cage.Indices(e));
        Assert.Equal(4, Terrains.Of(e).ElevationAt(12.5, 20)!.Value, 6);
    }

    [Fact]
    public void A_tolerance_of_nothing_is_refused()
    {
        var f = F();
        var t = Field(f, (x, _) => x);
        Assert.ThrowsAny<Exception>(() => f.Run("civil.simplifyTerrain", new JsonObject { ["id"] = t, ["tolerance"] = 0 }));
    }

    [Fact]
    public void A_spot_level_reads_the_ground_moves_in_plan_and_its_elevation_typed_sets_the_ground_there()
    {
        var f = F();
        var t = Field(f, (x, y) => 0.1 * x);
        f.Run("civil.addSpot", new JsonObject { ["x"] = 10.5, ["y"] = 10.5, ["terrainId"] = t });
        f.Run("civil.addSpot", new JsonObject { ["x"] = 30, ["y"] = 30, ["terrainId"] = t });
        JsonArray Spots() => (JsonArray)f.Session.Query("civil.spotLevels", new JsonObject { ["id"] = t })!;
        Assert.Equal(1.05, (double)Spots()[0]!["elevation"]!, 6);
        Assert.Equal(3.0, (double)Spots()[1]!["elevation"]!, 6);
        // Moved: it reads the ground where it lands.
        f.Run("civil.moveSpot", new JsonObject { ["id"] = t, ["index"] = 0, ["x"] = 20.5, ["y"] = 10.5 });
        Assert.Equal(2.05, (double)Spots()[0]!["elevation"]!, 6);
        Assert.ThrowsAny<Exception>(() => f.Run("civil.moveSpot", new JsonObject { ["id"] = t, ["index"] = 0, ["x"] = 100, ["y"] = 10 }));
        // Its elevation typed between survey points: a point is added there at it, and the spot says it.
        var n = Pts(f, t).Count;
        var r = (JsonObject)f.Run("civil.setSpotElevation", new JsonObject { ["id"] = t, ["index"] = 0, ["z"] = 2.6 })!;
        Assert.True((bool)r["added"]!);
        Assert.False((bool)r["held"]!);
        Assert.Equal(n + 1, Pts(f, t).Count);
        Assert.Equal(2.6, (double)Spots()[0]!["elevation"]!, 6);
        // On a survey point: that point takes it, none added.
        r = (JsonObject)f.Run("civil.setSpotElevation", new JsonObject { ["id"] = t, ["index"] = 1, ["z"] = 2.25 })!;
        Assert.False((bool)r["added"]!);
        Assert.Equal(n + 1, Pts(f, t).Count);
        Assert.Equal(2.25, (double)Spots()[1]!["elevation"]!, 6);
        // One undo step each.
        f.Session.Undo();
        Assert.Equal(3.0, (double)Spots()[1]!["elevation"]!, 6);
    }

    [Fact]
    public void A_spot_on_a_breakline_says_the_line_holds_its_height()
    {
        var f = F();
        var t = Field(f, (_, _) => 0);
        f.Run("civil.setBreakline", new JsonObject { ["id"] = t, ["points"] = new JsonArray(new JsonArray(5, 20.5, 1), new JsonArray(35, 20.5, 1)) });
        f.Run("civil.addSpot", new JsonObject { ["x"] = 15, ["y"] = 20.5, ["terrainId"] = t });
        var r = (JsonObject)f.Run("civil.setSpotElevation", new JsonObject { ["id"] = t, ["index"] = 0, ["z"] = 3 })!;
        Assert.True((bool)r["held"]!);
        Assert.Equal(1, (double)r["elevation"]!, 6);
    }
}
