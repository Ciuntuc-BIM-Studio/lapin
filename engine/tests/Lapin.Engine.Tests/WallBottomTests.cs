using System.Text.Json.Nodes;
using Lapin.Geometry;
using Lapin.Model;
using Lapin.Platform;
using Xunit;

namespace Lapin.Engine.Tests;

/// <summary>
/// A wall's bottom attached to the bodies under it (GitHub #34, docs/plan-attach-to.md stage A8, decision 1351): it goes down to
/// a floor lower than its base and is cut by one rising into it, follows them when they change, lets a deleted one go, and
/// detaches in one undo step; its base, height and openings stay.
/// </summary>
public class WallBottomTests
{
    static JsonArray P(double x, double y) => new(x, y);
    static double Vol(Fixture f, string id) => f.Session.Geometry(id)!.Parts.Sum(p => Measure.Volume(p.Solid));
    static IReadOnlyList<string> Problems(Fixture f, string id) => f.Session.Geometry(id)!.Diagnostics ?? [];
    static JsonObject Bottom(string id, params string[] targets) =>
        new() { ["ids"] = new JsonArray(id), ["end"] = "bottom", ["targets"] = new JsonArray([.. targets.Select(t => (JsonNode)t)]) };
    static string Slab(Fixture f, double x0, double x1, double offset) => (string)f.Run("architecture.addSlab", new JsonObject
    {
        ["storeyId"] = f.Storey, ["points"] = new JsonArray(P(x0, -1), P(x1, -1), P(x1, 1), P(x0, 1)), ["offset"] = offset,
    })!["id"]!;
    static JsonObject End(Fixture f, string wall) =>
        (JsonObject)((JsonObject)f.Session.Query("element.attachments", new JsonObject { ["id"] = wall })!)["elements"]![0]!["ends"]![1]!;

    [Fact]
    public void A_walls_bottom_goes_down_to_a_lower_floor_is_cut_by_a_higher_one_and_follows_them()
    {
        var f = new Fixture();
        var wall = f.Wall(0, 0, 6, 0, height: 3);
        var plain = Vol(f, wall);
        var low = Slab(f, 0, 3, -0.5);       // its top 0.5 under the wall's base, under its first half
        var high = Slab(f, 4, 6, 0.4);       // its top 0.4 over the base, under its last 2 m
        Assert.Equal(0, f.Bounds(wall).Min.Z, 6);
        f.Run("element.attachTo", Bottom(wall, low, high));
        var (min, max) = f.Bounds(wall);
        Assert.Equal(-0.5, min.Z, 3);
        Assert.Equal(3, max.Z, 6);
        // The base, its height and the storey stay the wall's own: only its body changes.
        Assert.Equal(0, f.Model.Get(wall)!.Num("baseOffset"), 9);
        var end = End(f, wall);
        Assert.True((bool)end["attached"]!);
        Assert.Equal(-0.5, (double)end["result"]!["lowest"]!, 3);
        var profile = ((JsonArray)end["result"]!["profile"]!).Select(p => ((double)p![0]!, (double)p[1]!)).ToList();
        Assert.Equal(-0.5, BodySampler.Eval(profile, 1.5), 3);
        Assert.Equal(0, BodySampler.Eval(profile, 3.5), 3);
        Assert.Equal(0.4, BodySampler.Eval(profile, 5), 3);
        // 3 m × 0.5 more under it, 2 m × 0.4 less over the high floor (of an 18 m² face).
        Assert.Equal(plain * (18 + 1.5 - 0.8) / 18, Vol(f, wall), 2);
        Assert.Empty(Problems(f, wall));

        // It follows a floor that moves.
        f.Run("architecture.updateSlab", new JsonObject { ["id"] = low, ["offset"] = -0.8 });
        Assert.Equal(-0.8, f.Bounds(wall).Min.Z, 3);

        // A floor deleted is let go; the other still holds it.
        f.Run("element.delete", new JsonObject { ["ids"] = new JsonArray(low) });
        Assert.Equal(0, f.Bounds(wall).Min.Z, 3);
        Assert.Equal(high, (string)((JsonArray)f.Model.Get(wall)!.Attrs["baseIds"]!)[0]!);
        Assert.Equal(plain * (18 - 0.8) / 18, Vol(f, wall), 2);
        // The last one deleted: it stands on its base and says why.
        f.Run("element.delete", new JsonObject { ["ids"] = new JsonArray(high) });
        Assert.Null(f.Model.Get(wall)!.Attrs["baseIds"]);
        Assert.Equal(plain, Vol(f, wall), 6);
        Assert.Contains(Problems(f, wall), p => p.Contains("bottom stood on was deleted"));
        f.Session.Undo();
        f.Session.Undo();
        Assert.Equal(-0.8, f.Bounds(wall).Min.Z, 3);
    }

    [Fact]
    public void Detaching_the_bottom_is_one_undo_step_and_what_walls_cannot_keep_is_refused()
    {
        var f = new Fixture();
        var wall = f.Wall(0, 0, 6, 0, height: 3);
        var plain = Vol(f, wall);
        var low = Slab(f, 0, 6, -0.3);
        f.Run("element.attachTo", Bottom(wall, low));
        Assert.Equal(-0.3, f.Bounds(wall).Min.Z, 3);
        f.Run("element.detach", new JsonObject { ["ids"] = new JsonArray(wall), ["end"] = "bottom" });
        Assert.Equal(plain, Vol(f, wall), 6);
        Assert.Null(f.Model.Get(wall)!.Attrs["baseIds"]);
        f.Session.Undo();
        Assert.Equal(-0.3, f.Bounds(wall).Min.Z, 3);

        // Another wall is a body like any other (its top); a level, a gap, a mode, a curved wall are refused.
        var other = f.Wall(0, 3, 6, 3, height: 3);
        f.Run("element.attachTo", Bottom(wall, other));
        Assert.Equal(other, (string)((JsonArray)f.Model.Get(wall)!.Attrs["baseIds"]!)[0]!);
        Assert.Equal(plain, Vol(f, wall), 6);   // nothing of it under the wall: it stands on its base
        Assert.Throws<CommandException>(() => f.Run("element.attachTo", new JsonObject { ["ids"] = new JsonArray(wall), ["end"] = "bottom", ["level"] = new JsonObject { ["storey"] = "below" } }));
        var gap = Bottom(wall, low); gap["offset"] = 0.1;
        Assert.Contains("no gap", Assert.Throws<CommandException>(() => f.Run("element.attachTo", gap)).Message);
        var trim = Bottom(wall, low); trim["mode"] = "trim";
        Assert.Throws<CommandException>(() => f.Run("element.attachTo", trim));
        var curved = (string)f.Run("architecture.addWall", new JsonObject { ["storeyId"] = f.Storey, ["x1"] = 0, ["y1"] = 6, ["x2"] = 6, ["y2"] = 6, ["arc"] = 1.0 })!["id"]!;
        Assert.Contains("curved", Assert.Throws<CommandException>(() => f.Run("element.attachTo", Bottom(curved, low))).Message);
    }
}
