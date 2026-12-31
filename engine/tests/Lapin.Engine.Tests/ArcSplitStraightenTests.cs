using System.Text.Json.Nodes;
using Lapin.Architecture;
using Lapin.Geometry;
using Lapin.Model;
using Lapin.Platform;

namespace Lapin.Engine.Tests;

/// <summary>
/// In-app report #393 (Luivince): a curved wall split in two, one part then made straight. The two parts were joined in line
/// (the arc running on along its tangent), a join with no style of its own, stored as butt; made straight, the part met the arc
/// at a shallow corner still butted, so the arc ran on along its tangent far past the joint (its last stretch drawn as a chord to
/// the corner). Now it meets the arc as a straight wall drawn to it does: a mitred corner, the arc curved up to the joint.
/// </summary>
public sealed class ArcSplitStraightenTests
{
    // A half circle of radius 4 under the chord from (0, 0) to (8, 0), split 30° short of its end.
    static readonly Vec2 At = new(4 + 4 * Math.Sin(Math.PI / 3), -4 * Math.Cos(Math.PI / 3));

    static (Fixture F, string Arc, string Part) Split()
    {
        var f = new Fixture();
        var arc = (string)f.Run("architecture.addWall", new JsonObject { ["storeyId"] = f.Storey, ["x1"] = 0, ["y1"] = 0, ["x2"] = 8, ["y2"] = 0, ["arc"] = -4 })!["id"]!;
        var ids = ((JsonArray)f.Run("element.split", new JsonObject { ["id"] = arc, ["at"] = new JsonArray(At.X, At.Y) })!["ids"]!).Select(n => (string)n!).ToArray();
        Assert.Equal(arc, ids[0]);
        return (f, arc, ids[1]);
    }

    /// <summary>The arc drawn as the first part is, and a straight wall drawn from its end to (8, 0): the join it should be.</summary>
    static (Fixture F, string Arc, string Straight) Fresh(double rise)
    {
        var g = new Fixture();
        var arc = (string)g.Run("architecture.addWall", new JsonObject { ["storeyId"] = g.Storey, ["x1"] = 0, ["y1"] = 0, ["x2"] = At.X, ["y2"] = At.Y, ["arc"] = rise })!["id"]!;
        var straight = g.Wall(At.X, At.Y, 8, 0);
        return (g, arc, straight);
    }

    static string Join(Fixture f) { var r = Assert.Single(f.Model.Relations, r => r.Class == Joins.Class); return $"{r.Attrs?["kind"]} {r.Attrs?["style"]}"; }

    /// <summary>The body's corners in plan near the joint (x past 6.5 m), rounded and sorted.</summary>
    static string[] Near(Fixture f, string id) =>
        [.. f.Session.Geometry(id)!.Parts.SelectMany(p => p.Solid.Vertices).Where(v => v.Z < 1e-6 && v.X > 6.5)
            .Select(v => $"{v.X:F5},{v.Y:F5}").Distinct().Order()];

    static void SameAsFresh(Fixture f, string arc, string part)
    {
        var (g, gArc, gStraight) = Fresh(f.Model.Get(arc)!.Num(PathCurve.Key));
        Assert.Equal("L mitre", Join(g));
        Assert.Equal("L mitre", Join(f));
        Assert.Null(f.Session.Geometry(arc)!.Diagnostics);
        Assert.Null(f.Session.Geometry(part)!.Diagnostics);
        Assert.Equal(Near(g, gArc), Near(f, arc));
        Assert.Equal(Near(g, gStraight), Near(f, part));
        // The arc stays curved up to the joint: nothing of it runs on past the joint along its tangent.
        var tangent = PathCurve.Of(f.Model.Get(arc)!).TangentAt(PathCurve.Of(f.Model.Get(arc)!).Length);
        var past = f.Session.Geometry(arc)!.Parts.SelectMany(p => p.Solid.Vertices).Max(v => Vec2.Dot(new Vec2(v.X, v.Y) - At, tangent));
        Assert.True(past < 0.2, $"the arc runs on {past:F3} m past the joint");
    }

    [Fact]
    public void An_arc_split_in_two_is_joined_in_line_with_a_corners_style()
    {
        var (f, _, _) = Split();
        Assert.Equal("Butt mitre", Join(f));
    }

    [Fact]
    public void A_part_of_a_split_arc_made_straight_by_its_rise_meets_the_other_as_a_straight_wall_drawn_to_it()
    {
        var (f, arc, part) = Split();
        var before = Join(f);
        f.Run("architecture.setWallArcRise", new JsonObject { ["ids"] = new JsonArray(part), ["rise"] = 0 });
        Assert.False(PathCurve.Of(f.Model.Get(part)!).IsArc);
        SameAsFresh(f, arc, part);
        // One undo step: the part curved again, joined in line as it was, keeping its GlobalId.
        f.Session.Undo();
        Assert.True(PathCurve.Of(f.Model.Get(part)!).IsArc);
        Assert.Equal(before, Join(f));
    }

    [Fact]
    public void A_part_of_a_split_arc_made_straight_in_its_fields_meets_the_other_as_a_straight_wall_drawn_to_it()
    {
        var (f, arc, part) = Split();
        f.Run("architecture.updateWall", new JsonObject { ["id"] = part, ["arc"] = 0 });
        SameAsFresh(f, arc, part);
    }
}
