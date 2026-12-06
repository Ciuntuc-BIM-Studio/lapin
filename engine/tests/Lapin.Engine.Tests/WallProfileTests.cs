using System.Text.Json.Nodes;
using Lapin.Geometry;
using Lapin.Platform;

namespace Lapin.Engine.Tests;

/// <summary>A wall by its profile (a tester's wish, #100, decision 372): a gable, steps, a slope; still a wall, its openings cut; flat again.</summary>
public class WallProfileTests
{
    static double Volume(Fixture f, string id) => f.Session.Geometry(id)!.Parts.Sum(p => Measure.Volume(p.Solid));
    static JsonArray P(params double[] uv) => new([.. Enumerable.Range(0, uv.Length / 2).Select(i => (JsonNode)new JsonArray(uv[2 * i], uv[2 * i + 1]))]);

    [Fact]
    public void A_wall_takes_a_gable_or_steps_keeps_its_window_and_goes_flat_again()
    {
        var f = new Fixture();
        var wall = f.Wall(0, 0, 6, 0);
        var flat = Volume(f, wall);
        var height = f.Bounds(wall).Max.Z;
        // A gable: 5 m at the middle.
        f.Run("architecture.setWallProfile", new JsonObject { ["id"] = wall, ["top"] = P(0, height, 3, 5, 6, height) });
        Assert.Equal(5, f.Bounds(wall).Max.Z, 3);
        Assert.True(Volume(f, wall) > flat * 1.2);
        // A window in it still cuts the wall.
        var gable = Volume(f, wall);
        f.Run("architecture.addWindow", new JsonObject { ["wallId"] = wall, ["along"] = 3.0 });
        Assert.True(Volume(f, wall) < gable - 0.05);
        // Steps: 3 m for the first 2 m, then 1.5 m.
        f.Run("architecture.setWallProfile", new JsonObject { ["id"] = wall, ["top"] = P(0, 3, 2, 3, 2, 1.5, 6, 1.5) });
        Assert.Equal(3, f.Bounds(wall).Max.Z, 3);
        // Flat again.
        f.Run("architecture.setWallProfile", new JsonObject { ["id"] = wall, ["top"] = null });
        Assert.Equal(height, f.Bounds(wall).Max.Z, 3);
        // Points out of order are refused.
        Assert.ThrowsAny<Exception>(() => f.Run("architecture.setWallProfile", new JsonObject { ["id"] = wall, ["top"] = P(0, 3, 4, 3, 2, 3) }));
    }

    /// <summary>Forum topic 392 (decision 1219): the in-place grips' live preview is the wall as the top would make it, the model untouched.</summary>
    [Fact]
    public void A_profile_previewed_builds_the_wall_as_it_would_be_without_changing_it()
    {
        var f = new Fixture();
        var wall = f.Wall(0, 0, 6, 0);
        f.Run("architecture.addWindow", new JsonObject { ["wallId"] = wall, ["along"] = 3.0 });
        var height = f.Bounds(wall).Max.Z;
        var revision = f.Session.Model.Revision;
        var r = (JsonObject)f.Session.Query("architecture.previewWallProfile", new JsonObject { ["id"] = wall, ["top"] = P(0, height, 3, 5, 6, height) })!;
        var parts = (JsonArray)r["parts"]!;
        Assert.NotEmpty(parts);
        var zs = parts.SelectMany(p => ((JsonArray)p!["positions"]!).Select((x, i) => (x, i)).Where(t => t.i % 3 == 2).Select(t => (double)t.x!)).ToList();
        // The gable's peak, as setWallProfile builds it; the wall itself still flat, the model unchanged.
        Assert.Equal(5, zs.Max(), 3);
        Assert.Equal(revision, f.Session.Model.Revision);
        Assert.Equal(height, f.Bounds(wall).Max.Z, 3);
        f.Run("architecture.setWallProfile", new JsonObject { ["id"] = wall, ["top"] = P(0, height, 3, 5, 6, height) });
        Assert.Equal(zs.Max(), f.Bounds(wall).Max.Z, 3);
        // Flat again in the preview: no top; and a top out of order refused as the command refuses it.
        var flat = (JsonArray)((JsonObject)f.Session.Query("architecture.previewWallProfile", new JsonObject { ["id"] = wall, ["top"] = null })!)["parts"]!;
        Assert.Equal(height, flat.SelectMany(p => ((JsonArray)p!["positions"]!).Select((x, i) => (x, i)).Where(t => t.i % 3 == 2).Select(t => (double)t.x!)).Max(), 3);
        Assert.ThrowsAny<Exception>(() => f.Session.Query("architecture.previewWallProfile", new JsonObject { ["id"] = wall, ["top"] = P(0, 3, 4, 3, 2, 3) }));
    }
}
