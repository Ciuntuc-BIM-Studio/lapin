using System.Text.Json.Nodes;
using Lapin.Architecture;
using Lapin.Geometry;
using Lapin.Model;
using Lapin.Platform;

namespace Lapin.Engine.Tests;

/// <summary>
/// The Wall tool's shapes and picked lines (GitHub #68): architecture.addWalls lays walls along a rectangle, a circle, an
/// ellipse or a spline (or a drafted shape picked), on the line chosen, joined to each other, in one undo step; ellipses and
/// splines in arcs within the one rule's tolerance (Chords).
/// </summary>
public class WallShapesTests
{
    static JsonArray J(double x, double y) => [x, y];
    static Vec2 P(JsonNode? n) => Args.PointOf(n);
    static List<Entity> Walls(Fixture f) => [.. f.Model.OfClass(IfcClass.Wall)];
    static double Rise(Entity w) => Json.Number(w.Attrs[PathCurve.Key]) ?? 0;

    static JsonArray Add(Fixture f, JsonObject shape, JsonObject? more = null)
    {
        var a = new JsonObject { ["storeyId"] = f.Storey, ["shape"] = shape.DeepClone() };
        foreach (var (k, v) in more ?? []) a[k] = v?.DeepClone();
        return (JsonArray)f.Run("architecture.addWalls", a)!["ids"]!;
    }

    /// <summary>A wall's axis as points: its ends and, curved, points along its arc.</summary>
    static IEnumerable<Vec2> Axis(Entity w)
    {
        var (a, b) = (P(w.Attrs["start"]), P(w.Attrs["end"]));
        var rise = Rise(w);
        if (rise == 0) { yield return a; yield return b; yield break; }
        var c = (b - a).Length;
        var s = Math.Abs(rise);
        var r = (c * c / 4 + s * s) / (2 * s);
        var dir = (b - a) * (1 / c);
        var centre = (a + b) * 0.5 + dir.Perp * (Math.Sign(rise) * (s - r));
        var (t0, t1) = (Math.Atan2(a.Y - centre.Y, a.X - centre.X), Math.Atan2(b.Y - centre.Y, b.X - centre.X));
        var sweep = t1 - t0;
        // Rising left of the chord, the arc turns clockwise.
        if (rise > 0) { while (sweep > 0) sweep -= 2 * Math.PI; } else { while (sweep < 0) sweep += 2 * Math.PI; }
        for (var k = 0; k <= 16; k++) { var t = t0 + sweep * k / 16; yield return centre + new Vec2(Math.Cos(t), Math.Sin(t)) * r; }
    }

    [Fact]
    public void A_rectangle_drawn_clockwise_on_its_exterior_face_makes_four_walls_joined_round_it_outside_out_one_undo_step()
    {
        var f = new Fixture(new ArchitectureModule());
        var type = f.Type("Brick 30", ("brick", 0.3, true));
        // Drawn clockwise: the walls still go anticlockwise round it, their exterior (right) outside, the exterior faces on the rectangle.
        var rect = new JsonObject { ["type"] = "polyline", ["pts"] = new JsonArray(J(0, 0), J(0, 4), J(6, 4), J(6, 0)), ["closed"] = true };
        var ids = Add(f, rect, new() { ["typeId"] = type, ["reference"] = "exteriorFace" });
        Assert.Equal(4, ids.Count);
        var walls = Walls(f);
        Assert.Equal(4, walls.Count);
        // Their axes 0.15 inside the rectangle: x in {0.15, 5.85}, y in {0.15, 3.85}.
        foreach (var w in walls)
            foreach (var p in new[] { P(w.Attrs["start"]), P(w.Attrs["end"]) })
            {
                Assert.True(Math.Abs(p.X - 0.15) < 1e-6 || Math.Abs(p.X - 5.85) < 1e-6, $"x {p.X}");
                Assert.True(Math.Abs(p.Y - 0.15) < 1e-6 || Math.Abs(p.Y - 3.85) < 1e-6, $"y {p.Y}");
            }
        // Anticlockwise: each wall's interior (left) toward the middle.
        foreach (var w in walls)
        {
            var (a, b) = (P(w.Attrs["start"]), P(w.Attrs["end"]));
            Assert.True(Vec2.Cross(b - a, new Vec2(3, 2) - a) > 0);
        }
        // Each joined to its two neighbours.
        Assert.All(walls, w => Assert.Equal(2, Joins.Of(f.Model, w.Id).Count()));
        // The outer faces on the rectangle drawn.
        var bounds = walls.Select(w => f.Bounds(w.Id)).ToList();
        Assert.Equal(0, bounds.Min(b => b.Min.X), 4);
        Assert.Equal(6, bounds.Max(b => b.Max.X), 4);
        Assert.Equal(4, bounds.Max(b => b.Max.Y), 4);
        // One undo step takes them all.
        f.Session.Undo();
        Assert.Empty(Walls(f));
    }

    [Fact]
    public void A_circle_makes_four_quarter_walls_concentric_on_the_line_chosen()
    {
        var f = new Fixture(new ArchitectureModule());
        var type = f.Type("Block 20", ("block", 0.2, true));
        Add(f, new JsonObject { ["type"] = "circle", ["c"] = J(5, 5), ["r"] = 3 }, new() { ["typeId"] = type, ["reference"] = "interiorFace", ["rememberReference"] = true });
        var walls = Walls(f);
        Assert.Equal(4, walls.Count);
        // The interior face on the circle: the axis 0.1 outside it.
        foreach (var w in walls)
        {
            Assert.NotEqual(0, Rise(w));
            Assert.All(Axis(w), p => Assert.Equal(3.1, (p - new Vec2(5, 5)).Length, 6));
            Assert.NotNull(WallReference.Stored(w));
            Assert.Equal(2, Joins.Of(f.Model, w.Id).Count());
        }
    }

    [Fact]
    public void An_ellipse_is_walled_in_a_few_arcs_none_straying_from_it_more_than_the_one_rule_allows()
    {
        var f = new Fixture(new ArchitectureModule());
        var (c, m, ratio) = (new Vec2(2, 1), new Vec2(6, 0), 0.5);
        Add(f, new JsonObject { ["type"] = "ellipse", ["c"] = J(c.X, c.Y), ["m"] = J(m.X, m.Y), ["ratio"] = ratio });
        var walls = Walls(f);
        // Curved walls, far fewer than the chords the ellipse is drawn with.
        Assert.InRange(walls.Count, 4, Chords.Ellipse(6, 3, 2 * Math.PI) / 2);
        Assert.Contains(walls, w => Rise(w) != 0);
        // Every point of every wall's axis within the tolerance (and a little for the check's own sampling) of the ellipse.
        var ring = Chords.EllipseArc(c, m, ratio, 0, 2 * Math.PI, 4096);
        static double Near(List<Vec2> ring, Vec2 p) => ring.Zip(ring.Skip(1)).Min(s => Seg(s.First, s.Second, p));
        foreach (var w in walls) Assert.All(Axis(w), p => Assert.True(Near(ring, p) < Chords.Tolerance * 1.5, $"{Near(ring, p)}"));
        // Closed round, each joined to the walls before and after it.
        Assert.All(walls, w => Assert.Equal(2, Joins.Of(f.Model, w.Id).Count()));
    }

    static double Seg(Vec2 a, Vec2 b, Vec2 p)
    {
        var d = b - a;
        var t = Math.Clamp(Vec2.Dot(p - a, d) / Math.Max(Vec2.Dot(d, d), 1e-18), 0, 1);
        return (a + d * t - p).Length;
    }

    [Fact]
    public void An_open_spline_is_walled_end_to_end_on_its_smooth_curve_and_a_face_line_moves_the_axis_off_it()
    {
        var f = new Fixture(new ArchitectureModule());
        var type = f.Type("Block 20", ("block", 0.2, true));
        var pts = new List<Vec2> { new(0, 0), new(4, 2), new(8, 0), new(12, 3) };
        var spline = new JsonObject { ["type"] = "spline", ["pts"] = new JsonArray([.. pts.Select(p => (JsonNode)J(p.X, p.Y))]) };
        Add(f, spline, new() { ["typeId"] = type });
        var walls = Walls(f);
        Assert.True(walls.Count >= 2);
        var curve = new SmoothCurve(pts, false).Points();
        foreach (var w in walls) Assert.All(Axis(w), p => Assert.True(curve.Zip(curve.Skip(1)).Min(s => Seg(s.First, s.Second, p)) < 2 * Chords.Tolerance));
        // Chained: each end the next one's start, joined there.
        var ends = walls.SelectMany(w => new[] { P(w.Attrs["start"]), P(w.Attrs["end"]) }).ToList();
        Assert.Contains(ends, p => (p - pts[0]).Length < 1e-6);
        Assert.Contains(ends, p => (p - pts[^1]).Length < 1e-6);
        Assert.Equal(walls.Count - 1, walls.Sum(w => Joins.Of(f.Model, w.Id).Count()) / 2);
        f.Session.Undo();
        // Drawn on its exterior face (the right as drawn): the axis 0.1 to the left of the curve.
        Add(f, spline, new() { ["typeId"] = type, ["reference"] = "exteriorFace" });
        foreach (var w in Walls(f)) Assert.All(Axis(w), p => Assert.InRange(curve.Zip(curve.Skip(1)).Min(s => Seg(s.First, s.Second, p)), 0.1 - 2 * Chords.Tolerance, 0.1 + 2 * Chords.Tolerance));
    }

    [Fact]
    public void Walls_bent_inward_past_the_curves_tightest_bend_are_refused()
    {
        var f = new Fixture(new ArchitectureModule());
        var type = f.Type("Thick", ("block", 0.8, true));
        // A thin ellipse: its tightest bend is b²/a = 0.04 m, far under the 0.8 m set off inward.
        var ex = Assert.ThrowsAny<Exception>(() => Add(f, new JsonObject { ["type"] = "ellipse", ["c"] = J(0, 0), ["m"] = J(5, 0), ["ratio"] = 0.1 }, new() { ["typeId"] = type, ["reference"] = "exteriorFace" }));
        Assert.Contains("fold", ex.Message);
        Assert.Empty(Walls(f));
    }
}
