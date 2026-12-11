using System.Text.Json.Nodes;
using Lapin.Architecture;
using Lapin.Geometry;
using Lapin.Model;
using Lapin.Platform;

namespace Lapin.Engine.Tests;

/// <summary>
/// The forum's topic 473: a wall ending on another a few centimetres from a corner that wall already makes (its end joined to a
/// third wall). The axes cross on the wall's run, but its end is within the capture distance of the new wall's body, so the join
/// worked out is a corner at that end. Drawn, the new wall was left free (the corner's end is taken), its finishes running into
/// the other wall; joined with Join walls, the corner's end was moved to the new wall, away from the third wall it is still joined
/// to. Now the new wall stops on the one it reaches (a T), the corner kept as it was. The tester's case 2 is the same at a thick
/// corner: a thin wall in line with the corner's other wall, its axis set off (the faces flush outside), ending in the corner's
/// body, past the crossing wall's axis end: it stops on that wall's face, which its corner takes past the axis end.
/// Walls: plaster 15 + brick 100 + plaster 15 (130 mm) and plaster 15 + brick 200 + plaster 15 (230 mm), as in the sample.
/// </summary>
public sealed class WallJoinNearCornerTests
{
    static Vec2 P(JsonNode? n) => new((double)n![0]!, (double)n[1]!);

    static (Fixture F, string Thin, string Thick) Make()
    {
        var f = new Fixture();
        f.Run("element.setJoinCapture", new JsonObject { ["project"] = 0.02 });
        var thin = f.Type("W130", ("Plaster", 0.015, false), ("Brick", 0.1, true), ("Plaster", 0.015, false));
        var thick = f.Type("W230", ("Plaster", 0.015, false), ("Brick", 0.2, true), ("Plaster", 0.015, false));
        return (f, thin, thick);
    }

    static string? Kind(Fixture f, string a, string b) => (string?)Joins.Between(f.Model, a, b)?.Attrs?["kind"];

    static string Wall(Fixture f, double x1, double y1, double x2, double y2, string type, bool join = true)
    {
        var a = new JsonObject { ["storeyId"] = f.Storey, ["x1"] = x1, ["y1"] = y1, ["x2"] = x2, ["y2"] = y2, ["typeId"] = type };
        if (!join) a["join"] = false;
        return (string)f.Run("architecture.addWall", a)!["id"]!;
    }

    /// <summary>A corner of two thin walls almost in line at (2, 0) (A along y = 0, B turning up by 1.7°), as the sample's top wall.</summary>
    static (string A, string B) Corner(Fixture f, string type)
    {
        var a = Wall(f, 0, 0, 2, 0, type);
        var b = Wall(f, 2, 0, 3, 0.03, type);
        Assert.Equal("L", Kind(f, a, b));
        return (a, b);
    }

    static void CornerKept(Fixture f, string a, string b)
    {
        Assert.Equal("L", Kind(f, a, b));
        Assert.Equal(new Vec2(2, 0), P(f.Model.Get(a)!.Attrs["end"]));
        Assert.Equal(new Vec2(2, 0), P(f.Model.Get(b)!.Attrs["start"]));
    }

    [Fact]
    public void A_wall_drawn_to_a_run_a_few_centimetres_from_its_corner_stops_on_it()
    {
        var (f, thin, _) = Make();
        var (a, b) = Corner(f, thin);
        // Its body 1.85 cm from B's start: within the capture distance, so the axes' crossing reads as B's end.
        var c = Wall(f, 2.0835, 0, 2.0835, -0.5, thin);
        Assert.Equal("T", Kind(f, b, c));
        Assert.Null(Joins.Between(f.Model, a, c));
        CornerKept(f, a, b);
        Assert.Equal(2.0835, P(f.Model.Get(c)!.Attrs["start"]).X, 9);
        // C ends on B: its body stops in B's layers, short of B's far face (y ≈ 0.0675 there).
        var paths = f.Session.Catalog.Get<IPathElements>()!;
        Assert.NotNull(Joins.EndsOf(f.Model, f.Model.Get(c)!, paths, [])[0]);
        Assert.True(f.Bounds(c).Max.Y < 0.0025);
    }

    [Fact]
    public void Join_walls_on_such_a_wall_makes_a_T_and_leaves_the_corner_where_it_is()
    {
        var (f, thin, _) = Make();
        var (a, b) = Corner(f, thin);
        var c = Wall(f, 2.0835, 0, 2.0835, -0.5, thin, join: false);
        var r = f.Run("architecture.joinWalls", new JsonObject { ["a"] = b, ["b"] = c })!;
        Assert.Equal("T", (string?)r["kind"]);
        Assert.Equal("T", Kind(f, b, c));
        CornerKept(f, a, b);
    }

    /// <summary>
    /// Case 2: thick walls D (down from (2, 0)) and E (on along y = 0 to the right) make a corner; thin wall T comes from the left
    /// with its outer face flush with E's (axis 5 cm higher, y = 0.05) and ends 4 cm short of D's axis, inside the corner's body.
    /// </summary>
    [Fact]
    public void A_thin_wall_ending_in_a_thick_corner_stops_on_the_crossing_walls_face()
    {
        var (f, thin, thick) = Make();
        var d = Wall(f, 2, 0, 2, -3, thick);
        var e = Wall(f, 2, 0, 5, 0, thick);
        Assert.Equal("L", Kind(f, d, e));
        var t = Wall(f, -1, 0.05, 1.96, 0.05, thin, join: false);
        var r = f.Run("architecture.joinWalls", new JsonObject { ["a"] = t, ["b"] = d })!;
        Assert.Equal("T", (string?)r["kind"]);
        // D and E keep their corner where it was.
        Assert.Equal("L", Kind(f, d, e));
        Assert.Equal(new Vec2(2, 0), P(f.Model.Get(d)!.Attrs["start"]));
        Assert.Equal(new Vec2(2, 0), P(f.Model.Get(e)!.Attrs["start"]));
        // T stops at D's outer face, x = 2 − 0.115 (its core on into D's plaster, to D's core at 1.9).
        var tb = f.Bounds(t);
        Assert.InRange(tb.Max.X, 1.885 - 1e-6, 1.9 + 1e-6);
        // Drawn so (joined automatically), the same.
        var g = Make();
        var d2 = Wall(g.F, 2, 0, 2, -3, g.Thick);
        Wall(g.F, 2, 0, 5, 0, g.Thick);
        var t2 = Wall(g.F, -1, 0.05, 1.96, 0.05, g.Thin);
        Assert.Equal("T", Kind(g.F, d2, t2));
    }
}
