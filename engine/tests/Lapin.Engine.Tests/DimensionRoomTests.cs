using Lapin.Drafting;
using Lapin.Geometry;

namespace Lapin.Engine.Tests;

/// <summary>
/// Forum topic 434: an imported DXF with many dimensions made every redraw of its view slow, each moved value scored against
/// every box of the view. The overlap test now leaves far boxes at once and a value is scored against the boxes within reach
/// of the places it tries; the scores, and so the places, are the same as before.
/// </summary>
public class DimensionRoomTests
{
    /// <summary>The separating-axes test as it was written before (every axis tried), the reference.</summary>
    static bool Reference(in TextRoom.Box a, in TextRoom.Box o)
    {
        foreach (var ax in new[] { a.R, a.Up, o.R, o.Up })
        {
            var d = Math.Abs(Vec2.Dot(o.C - a.C, ax));
            var ra = a.Hw * Math.Abs(Vec2.Dot(a.R, ax)) + a.Hh * Math.Abs(Vec2.Dot(a.Up, ax));
            var rb = o.Hw * Math.Abs(Vec2.Dot(o.R, ax)) + o.Hh * Math.Abs(Vec2.Dot(o.Up, ax));
            if (d >= ra + rb) return false;
        }
        return true;
    }

    static TextRoom.Box RandomBox(Random r, int i)
    {
        var t = r.NextDouble() * Math.PI;
        var dir = new Vec2(Math.Cos(t), Math.Sin(t));
        var kind = (TextRoom.Kind)(i % 3);
        // Lines and extension lines have no height; values do.
        return new TextRoom.Box($"d{i % 7}", kind, new Vec2(r.NextDouble() * 10, r.NextDouble() * 10), dir, dir.Perp, r.NextDouble() * 1.5, kind == TextRoom.Kind.Text ? r.NextDouble() * 0.4 : 0);
    }

    [Fact]
    public void Overlap_answers_as_every_axis_does()
    {
        var r = new Random(434);
        var boxes = Enumerable.Range(0, 400).Select(i => RandomBox(r, i)).ToList();
        var overlaps = 0;
        foreach (var a in boxes)
            foreach (var b in boxes)
            {
                Assert.Equal(Reference(a, b), a.Overlaps(b));
                if (a.Overlaps(b)) overlaps++;
            }
        // Both answers are asked about: many pairs overlap, most do not.
        Assert.InRange(overlaps, 1000, 400 * 400 / 2);
        // Two values side by side: touching is not overlapping, a hair closer is.
        var x = new TextRoom.Box("a", TextRoom.Kind.Text, new Vec2(0, 0), new Vec2(1, 0), new Vec2(0, 1), 1, 0.2);
        var y = x with { Owner = "b", C = new Vec2(2, 0) };
        Assert.False(x.Overlaps(y));
        Assert.True(x.Overlaps(y with { C = new Vec2(1.999, 0) }));
    }

    [Fact]
    public void A_value_scores_the_same_among_its_neighbours_as_in_the_whole_room()
    {
        var r = new Random(2292);
        var room = new TextRoom();
        room.Boxes.AddRange(Enumerable.Range(0, 600).Select(i => RandomBox(r, i)));
        for (var k = 0; k < 200; k++)
        {
            var at = new Vec2(r.NextDouble() * 10, r.NextDouble() * 10);
            var reach = 0.5 + r.NextDouble() * 2;
            var near = room.Near(at, reach);
            Assert.True(near.Boxes.Count < room.Boxes.Count);
            // Any box or path that stays within reach of the point: a value tried there, the leader's path from it.
            var t = r.NextDouble() * Math.PI;
            var dir = new Vec2(Math.Cos(t), Math.Sin(t));
            var hw = r.NextDouble() * reach * 0.5;
            var hh = r.NextDouble() * (reach * 0.5 - hw);
            var c = at + dir.Perp * ((reach - hw - hh) * r.NextDouble());
            var value = new TextRoom.Box("me", TextRoom.Kind.Text, c, dir, dir.Perp, hw, hh);
            Assert.Equal(room.Score(value), near.Score(value));
            var path = TextRoom.Box.Segment("me", TextRoom.Kind.Text, at, c);
            Assert.Equal(room.Crossings(path), near.Crossings(path));
        }
    }
}
