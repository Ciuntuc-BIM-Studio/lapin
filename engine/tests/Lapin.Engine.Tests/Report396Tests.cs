using System.Text.Json.Nodes;
using Lapin.Geometry;
using Lapin.Model;
using Lapin.Platform;

namespace Lapin.Engine.Tests;

/// <summary>
/// In-app report #396: an exterior wall coming down to a corner (E, with X going on to the right), and an interior wall drawn from
/// the left into that corner a hair off X's line (0.07°, as a click lands). The three made a node; round it the interior wall's and
/// X's faces, nearly in line but of unequal offsets, met some twenty metres off, and the exterior wall's core, which fills the node,
/// took that point in: a band the interior wall's width running on far outside the building. Faces that leave a node the opposite
/// ways and would meet farther than twice the thickness off now stop square at the node, as faces exactly in line do.
/// </summary>
public sealed class Report396Tests
{
    static (Fixture F, string E, string X, string H) Corner(double hy)
    {
        var f = new Fixture();
        var thin = f.Type("W130", ("Plaster", 0.015, false), ("Brick", 0.1, true), ("Plaster", 0.015, false));
        var thick = f.Type("W300", ("Siding", 0.02, false), ("Insulation", 0.15, true), ("Stud", 0.09, false), ("Gypsum", 0.015, false));
        var e = f.Wall(4.859, -1.7, 4.859, -2.9, thick);
        var x = f.Wall(4.859, -2.9, 12, -2.9, thick);
        // Drawn from the corner to the left: its far end a few millimetres off X's line.
        var h = f.Wall(4.859, -2.9, 0, hy, thin);
        return (f, e, x, h);
    }

    [Theory]
    [InlineData(-2.894252)]
    [InlineData(-2.905748)]
    [InlineData(-2.9)]
    public void A_wall_drawn_into_a_corner_nearly_in_line_with_one_of_its_walls_leaves_no_spike(double hy)
    {
        var (f, e, x, h) = Corner(hy);
        // A node of three at the corner (or, in line, the corner and the in-line join).
        Assert.NotNull(Joins.Between(f.Model, e, h) ?? Joins.Between(f.Model, x, h));
        var eb = f.Bounds(e);
        Assert.InRange(eb.Min.X, 4.76, 4.77);
        Assert.InRange(eb.Max.X, 5.03, 5.04);
        Assert.InRange(eb.Min.Y, -3.0, -2.7);
        var xb = f.Bounds(x);
        Assert.InRange(xb.Min.X, 4.7, 4.87);
        Assert.Equal(12, xb.Max.X, 6);
        var hb = f.Bounds(h);
        Assert.InRange(hb.Max.X, 4.85, 5.1);
        Assert.InRange(hb.Min.X, -0.01, 0.01);
        // The corner closed: nothing left open round the node's point.
        Assert.True(Covered(f, new Vec2(4.859, -2.9), e, x, h));
    }

    [Fact]
    public void The_fan_cut_of_a_body_stops_square_against_a_neighbour_nearly_in_line()
    {
        // E down into the node; X leaves it to the right, H to the left 0.07° off X's line, thinner and set off.
        var e = JoinWall.FromThickness(new Vec2(0, 1.2), new Vec2(0, 0), 0.275);
        var x = JoinWall.FromThickness(new Vec2(0, 0), new Vec2(7, 0), 0.275);
        var h = JoinWall.FromThickness(new Vec2(0, 0), new Vec2(-4.859, 0.006), 0.13, offset: 0.03);
        var (_, cx) = Joins.Fan(x, 0, [(e, 1), (h, 0)]);
        Assert.True(Math.Abs(cx.Left) <= 2 * 0.275 && Math.Abs(cx.Right) <= 2 * 0.275);
        var (_, ch) = Joins.Fan(h, 0, [(e, 1), (x, 0)]);
        Assert.True(Math.Abs(ch.Left) <= 2 * 0.13 && Math.Abs(ch.Right) <= 2 * 0.13);
    }

    /// <summary>Whether the point lies in one of the walls' plan footprints (their bodies' bounds, the walls being axis-aligned here).</summary>
    static bool Covered(Fixture f, Vec2 p, params string[] ids) =>
        ids.Any(id => f.Bounds(id) is var b && p.X >= b.Min.X - 1e-6 && p.X <= b.Max.X + 1e-6 && p.Y >= b.Min.Y - 1e-6 && p.Y <= b.Max.Y + 1e-6);
}
