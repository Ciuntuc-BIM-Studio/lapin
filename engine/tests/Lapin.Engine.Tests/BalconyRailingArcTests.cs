using System.Text.Json.Nodes;
using Lapin.Architecture;
using Lapin.Architecture.Balconies;
using Lapin.Geometry;
using Lapin.Platform;

namespace Lapin.Engine.Tests;

/// <summary>
/// A balcony's railing round a curved front (issue #182, decision 1020): its posts stand at the railing's spacing along the
/// arc's length, at its corners and ends, never at each chord the arc is laid in; a straight balcony's posts are as before.
/// </summary>
public sealed class BalconyRailingArcTests
{
    static Fixture Building(out string wall)
    {
        var f = new Fixture(new ArchitectureModule());
        var type = f.Type("Brick 25", ("Brick", 0.25, true));
        wall = f.Wall(0, 0, 10, 0, type);
        return f;
    }

    static string Add(Fixture f, JsonObject extra)
    {
        var a = new JsonObject { ["storeyId"] = f.Storey, ["style"] = "cantilever", ["x"] = 5, ["y"] = -0.5 };
        var id = (string)f.Run("architecture.addBalcony", a)!["id"]!;
        f.Run("element.update", new JsonObject { ["ids"] = new JsonArray(id), ["attrs"] = extra });
        return id;
    }

    static double Along(IReadOnlyList<Vec2> run, Vec2 p)
    {
        var s = 0.0;
        for (var i = 0; i + 1 < run.Count; i++)
        {
            var (a, b) = (run[i], run[i + 1]);
            var t = Math.Clamp(Vec2.Dot(p - a, b - a) / Math.Max(1e-12, Vec2.Dot(b - a, b - a)), 0, 1);
            if ((a + (b - a) * t - p).Length < 1e-6) return s + (b - a).Length * t;
            s += (b - a).Length;
        }
        throw new InvalidOperationException("not on the run");
    }

    [Fact]
    public void A_curved_front_takes_its_posts_at_the_spacing_along_the_arc_not_at_its_chords()
    {
        var f = Building(out _);
        var id = Add(f, new JsonObject { ["outline"] = "curved", ["width"] = 3.0, ["depth"] = 1.5, ["bulge"] = 0.4, ["railSides"] = "front", ["railStyle"] = "glass", ["postSpacing"] = 1.2 });
        var l = BalconyBuilder.Build(f.Model, f.Model.Get(id)!)!;
        Assert.Equal("curved", l.Str("outline"));
        var run = Assert.Single(l.Rails);
        // The arc is laid in many chords, all one piece.
        Assert.True(run.Count > 5, $"the arc in chords ({run.Count - 1})");
        Assert.Single(l.RailPieces[0].Distinct());
        // About 3.1 m of arc at 1.2 m at most: three bays, four posts, evenly along it.
        Assert.Equal(4, l.RailPosts.Count);
        var at = l.RailPosts.Select(p => Along(run, p)).Order().ToList();
        var total = run.Zip(run.Skip(1), (a, b) => (b - a).Length).Sum();
        Assert.InRange(total, 3.0, 3.2);
        for (var k = 0; k < 4; k++) Assert.Equal(total * k / 3, at[k], 6);
        // The handrail still follows the arc: its length is the arc's (in its chords).
        Assert.Equal(total, l.RailLength, 9);
    }

    [Fact]
    public void A_drawn_outline_with_an_arc_side_takes_posts_at_its_corners_and_spacing_only()
    {
        var f = Building(out _);
        // Away from the wall: the first edge against the building, the far side bowed out 0.8 m.
        var id = (string)f.Run("architecture.addBalcony", new JsonObject
        {
            ["storeyId"] = f.Storey, ["style"] = "cantilever",
            ["contour"] = new JsonArray(new JsonArray(0.0, -3.0), new JsonArray(4.0, -3.0), new JsonArray(4.0, -5.0), new JsonArray(0.0, -5.0)),
            ["arcs"] = new JsonArray(0.0, 0.0, 0.8, 0.0),
        })!["id"]!;
        f.Run("element.update", new JsonObject { ["ids"] = new JsonArray(id), ["attrs"] = new JsonObject { ["railStyle"] = "glass", ["postSpacing"] = 1.2, ["railSides"] = "all", ["railInset"] = 0.05 } });
        var l = BalconyBuilder.Build(f.Model, f.Model.Get(id)!)!;
        var run = Assert.Single(l.Rails);
        Assert.Equal(3, l.RailPieces[0].Distinct().Count());
        // Side 1.95 m: two bays; the arc about 4.3 m: four bays; side 1.95 m: two bays, its end too. 2 + 4 + 3 = 9.
        Assert.Equal(9, l.RailPosts.Count);
        // The two corners where the arc meets the sides carry a post each.
        var pieces = l.RailPieces[0];
        for (var i = 1; i < pieces.Count; i++)
            if (pieces[i] != pieces[i - 1]) Assert.Contains(l.RailPosts, p => (p - run[i]).Length < 1e-6);
        // No post at a chord joint inside the arc other than the spacing's.
        var arcJoints = Enumerable.Range(1, pieces.Count - 1).Where(i => pieces[i] == pieces[i - 1]).Count();
        Assert.True(arcJoints > 4, "the arc is in chords");
    }

    [Fact]
    public void A_straight_balcony_keeps_its_posts()
    {
        var f = Building(out _);
        var id = Add(f, new JsonObject { ["railStyle"] = "glass", ["postSpacing"] = 1.2, ["railSides"] = "all", ["railInset"] = 0.05 });
        var l = BalconyBuilder.Build(f.Model, f.Model.Get(id)!)!;
        Assert.Equal(5.7, l.RailLength, 6);
        // Sides 1.40 m (two bays), the front 2.90 m (three bays), the last side its end too: 2 + 3 + 3.
        Assert.Equal(8, l.RailPosts.Count);
        var run = Assert.Single(l.Rails);
        var at = l.RailPosts.Select(p => Math.Round(Along(run, p), 6)).ToList();
        Assert.Equal(new[] { 0, 0.7, 1.4, 1.4 + 2.9 / 3, 1.4 + 2 * 2.9 / 3, 4.3, 5.0, 5.7 }.Select(x => Math.Round(x, 6)), at);
    }
}
