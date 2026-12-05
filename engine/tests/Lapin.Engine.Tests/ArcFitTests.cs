using System.Text.Json.Nodes;
using Lapin.Architecture;
using Lapin.Geometry;
using Lapin.Model;
using Lapin.Platform;

namespace Lapin.Engine.Tests;

/// <summary>
/// True arcs in outlines taken from the walls (GitHub issue #189, decision 1134): a floor made inside the walls, the outline
/// tools' "Inside walls" and a ceiling made in a room keep a curved wall's face as one arc edge, not its chords.
/// </summary>
public sealed class ArcFitTests
{
    /// <summary>Concrete 200: the faces 100 mm off the line drawn.</summary>
    static string Concrete(Fixture f) => f.Type("Concrete 200", ("Concrete", 0.20, true));

    /// <summary>
    /// A room 10 × 6 on the walls' lines, its top wall bulging 2 m out (to +y): the axis' circle R 7.25 round (5, 0.75), the inner
    /// face's R 7.15, meeting the side walls' inner faces (x 0.1 and 9.9) at y = 0.75 + √(7.15² − 4.9²).
    /// </summary>
    static void Room(Fixture f, string type)
    {
        f.Wall(0, 0, 10, 0, type);
        f.Wall(10, 0, 10, 6, type);
        f.Run("architecture.addWall", new JsonObject { ["storeyId"] = f.Storey, ["x1"] = 10, ["y1"] = 6, ["x2"] = 0, ["y2"] = 6, ["arc"] = -2, ["typeId"] = type });
        f.Wall(0, 6, 0, 0, type);
    }

    static readonly double Yi = 0.75 + Math.Sqrt(7.15 * 7.15 - 4.9 * 4.9);
    /// <summary>The arc from (9.9, yi) to (0.1, yi): its top at 0.75 + 7.15 = 7.9, off its chord to the right of its way (negative).</summary>
    static readonly double Rise = -(7.9 - Yi);
    /// <summary>The room's area: the rectangle 9.8 × (yi − 0.1) and the circle's segment over the chord.</summary>
    static readonly double Area = 9.8 * (Yi - 0.1) + (7.15 * 7.15 * (2 * Math.Asin(4.9 / 7.15)) - 9.8 * (Yi - 0.75)) / 2;

    static void OneArc(List<Vec2> corners, double[]? rises)
    {
        Assert.NotNull(rises);
        Assert.Equal(4, corners.Count);
        Assert.Single(rises!, r => Math.Abs(r) > 1e-6);
        // Within the chord rule's tolerance (a join cuts the face's last chord; the corners between are on the circle).
        Assert.Equal(Rise, rises!.Single(r => Math.Abs(r) > 1e-6), 2);
        foreach (var (x, y) in new[] { (0.1, 0.1), (9.9, 0.1), (9.9, Yi), (0.1, Yi) })
            Assert.Contains(corners, p => Math.Abs(p.X - x) < Chords.Tolerance && Math.Abs(p.Y - y) < Chords.Tolerance);
    }

    [Fact]
    public void The_numbers()
    {
        Assert.Equal(5.956966, Yi, 6);
        Assert.Equal(-1.943034, Rise, 6);
        Assert.Equal(70.483450, Area, 6);
    }

    [Fact]
    public void A_floor_made_inside_the_walls_keeps_the_curved_walls_face_as_one_arc()
    {
        var f = new Fixture();
        Room(f, Concrete(f));
        var id = (string)f.Run("architecture.addSlab", new JsonObject { ["storeyId"] = f.Storey, ["x"] = 5, ["y"] = 3 })!["id"]!;
        var slab = f.Model.Get(id)!;
        OneArc(ArcOutline.CornersOf(slab), ArcOutline.RisesOf(slab));
        // Its area the exact one (the chords left out up to a few cm² of the segment).
        Assert.Equal(Area, ArcOutline.AreaOf(slab), 2);
        // One undo step.
        f.Session.Undo();
        Assert.Null(f.Model.Get(id));
    }

    [Fact]
    public void Inside_walls_answers_the_arc_beside_the_corners()
    {
        var f = new Fixture();
        Room(f, Concrete(f));
        var o = f.Session.Query("architecture.outlineInside", new JsonObject { ["storeyId"] = f.Storey, ["x"] = 5, ["y"] = 3 })!;
        var corners = o["points"]!.AsArray().Select(p => new Vec2((double)p![0]!, (double)p[1]!)).ToList();
        OneArc(corners, o["arcs"]!.AsArray().Select(x => (double)x!).ToArray());
    }

    [Fact]
    public void Straight_walls_give_the_corners_alone()
    {
        var f = new Fixture();
        var t = Concrete(f);
        f.Wall(0, 0, 10, 0, t); f.Wall(10, 0, 10, 6, t); f.Wall(10, 6, 0, 6, t); f.Wall(0, 6, 0, 0, t);
        var o = f.Session.Query("architecture.outlineInside", new JsonObject { ["storeyId"] = f.Storey, ["x"] = 5, ["y"] = 3 })!;
        Assert.Null(o["arcs"]);
        Assert.Equal(4, o["points"]!.AsArray().Count);
    }

    [Fact]
    public void A_ceiling_made_in_a_room_keeps_the_arc()
    {
        var f = new Fixture();
        Room(f, Concrete(f));
        f.Run("architecture.addRoom", new JsonObject { ["storeyId"] = f.Storey, ["x"] = 5, ["y"] = 3 });
        var id = (string)f.Run("architecture.addCeiling", new JsonObject { ["storeyId"] = f.Storey, ["x"] = 5, ["y"] = 3 })!["id"]!;
        var ceiling = f.Model.Get(id)!;
        OneArc(ArcOutline.CornersOf(ceiling), ArcOutline.RisesOf(ceiling));
    }

    [Fact]
    public void A_run_of_chords_on_a_circle_becomes_one_arc_and_a_straight_edge_across_it_stays()
    {
        // A half disc of radius 5 round the origin: its arc in the rule's chords, then the diameter back; the curve a wall's axis
        // bulging up (to the right of its way from +x to −x) at R 5.1, its face at R 5.
        var r = 5.0;
        var n = Chords.Count(r, Math.PI);
        var loop = Enumerable.Range(0, n + 1).Select(k => new Vec2(r * Math.Cos(Math.PI * k / n), r * Math.Sin(Math.PI * k / n))).ToList();
        var curve = ArcFit.Curve.Of(new PathCurve(new Vec2(5.1, 0), new Vec2(-5.1, 0), -5.1))!.Value;
        var (corners, rises) = ArcFit.Fit(loop, [curve]);
        // A half circle (79 chords of the rule at R 5) is cut into two arcs of 39 and 40 chords, then the diameter straight; each
        // arc bulges out, to the right of its way (negative), by R (1 − cos(θ/2)).
        Assert.Equal(79, n);
        Assert.Equal(3, corners.Count);
        Assert.NotNull(rises);
        double Sag(int chords) => -r * (1 - Math.Cos(Math.PI * chords / n / 2));
        Assert.Equal(Sag(39), rises![0], 9);
        Assert.Equal(Sag(40), rises[1], 9);
        Assert.Equal(0, rises[2]);
        Assert.Equal(Math.PI * r * r / 2, ArcOutline.SignedArea(corners, rises), 9);
        // No curve given: unchanged.
        Assert.Null(ArcFit.Fit(loop, []).Rises);
    }
}
