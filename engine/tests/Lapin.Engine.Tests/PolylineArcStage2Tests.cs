using System.Text;
using System.Text.Json.Nodes;
using Lapin.Architecture;
using Lapin.Drafting;
using Lapin.Drafting.Cad;
using Lapin.Geometry;
using Lapin.Model;
using Lapin.Platform;

namespace Lapin.Engine.Tests;

/// <summary>
/// Polylines with arc sides, stage 2 (forum topic 344, decision 998): TRIM and EXTEND cut and carry on arc sides as arcs,
/// FILLET and CHAMFER between a polyline's sides (an arc side put in between two straight ones), between arcs and lines, and
/// DXF export writes a drafted polyline as one LWPOLYLINE with its bulges, which comes back as the same polyline.
/// </summary>
public class PolylineArcStage2Tests
{
    static Fixture F() => new(new ArchitectureModule(), new DraftingModule());
    static JsonArray J(double x, double y) => [x, y];
    static JsonObject Line(double x1, double y1, double x2, double y2) => new() { ["type"] = "line", ["a"] = J(x1, y1), ["b"] = J(x2, y2) };
    static JsonObject Pl(bool closed, double[] bulges, params (double X, double Y)[] pts) => new Polyline(pts.Select(p => new Vec2(p.X, p.Y)).ToList(), closed, bulges).ToJson();
    static string Plan(Fixture f) => (string)f.Run("view.create", new JsonObject { ["kind"] = "plan", ["storeyId"] = f.Storey })!["id"]!;
    static List<string> Draw(Fixture f, string view, params JsonObject[] shapes) =>
        f.Run("drafting.draw", new JsonObject { ["viewId"] = view, ["shapes"] = new JsonArray(shapes) })!["ids"]!.AsArray().Select(x => (string)x!).ToList();
    static Shape Of(Fixture f, string id) => Drafts.ShapeOf(f.Model.Get(id)!)!;
    static void Near(Vec2 want, Vec2 got, double tol = 1e-9) => Assert.True((want - got).Length < tol, $"expected {want}, got {got}");

    /// <summary>A straight side (−1, 0) → (0, 0), then a half circle bulging down to (2, 0), centre (1, 0).</summary>
    static JsonObject Hook() => Pl(false, [0, 1], (-1, 0), (0, 0), (2, 0));

    [Fact]
    public void Trim_cuts_an_arc_side_and_keeps_the_rest_of_it_an_arc()
    {
        var f = F();
        var plan = Plan(f);
        var ids = Draw(f, plan, Hook(), Line(1, -2, 1, 2));
        // Picked on the arc's part right of x = 1: the polyline ends at (1, −1), its last side a quarter circle.
        f.Run("drafting.trim", new JsonObject { ["id"] = ids[0], ["at"] = J(1.7, -0.7) });
        var p = Assert.IsType<Polyline>(Of(f, ids[0]));
        Assert.Equal(3, p.Pts.Count);
        Near(new Vec2(1, -1), p.Pts[2]);
        Assert.Equal(Bulge.Of(Math.PI / 2), p.BulgeOf(1), 9);
        Assert.Equal(1 + Math.PI / 2, Geo.Length(p), 9);
        f.Session.Undo();
        // Picked on the left part: what is left is the other quarter circle, from (1, −1) to (2, 0).
        var r = (JsonObject)f.Run("drafting.trim", new JsonObject { ["id"] = ids[0], ["at"] = J(0.3, -0.7) })!;
        Assert.Single(r["ids"]!.AsArray());
        var rest = Assert.IsType<Polyline>(Of(f, ids[0]));
        Near(new Vec2(1, -1), rest.Pts[0]);
        Near(new Vec2(2, 0), rest.Pts[1]);
        Assert.Equal(Bulge.Of(Math.PI / 2), rest.BulgeOf(0), 9);
        // With a second cut at x = 0.5 (on the arc), the piece between the cuts goes and two are left.
        f.Session.Undo();
        Draw(f, plan, Line(0.5, -2, 0.5, 2));
        r = (JsonObject)f.Run("drafting.trim", new JsonObject { ["id"] = ids[0], ["at"] = J(0.75, -0.97) })!;
        Assert.Equal(2, r["ids"]!.AsArray().Count);
        Assert.Equal(1 + Math.PI / 3, Geo.Length(Of(f, ids[0])), 9);
        Assert.Equal(Math.PI / 2, Geo.Length(Of(f, (string)r["ids"]![1]!)), 9);
    }

    [Fact]
    public void Trim_takes_a_piece_out_of_a_closed_polyline_across_its_arc()
    {
        var f = F();
        var plan = Plan(f);
        // A 2 × 2 square whose bottom bulges down by a half circle (to y = −1), cut by y = −0.5 at 1 ± √0.75.
        var ids = Draw(f, plan, Pl(true, [1, 0, 0, 0], (0, 0), (2, 0), (2, 2), (0, 2)), Line(-3, -0.5, 3, -0.5));
        f.Run("drafting.trim", new JsonObject { ["id"] = ids[0], ["at"] = J(1, -1) });
        var p = Assert.IsType<Polyline>(Of(f, ids[0]));
        Assert.False(p.Closed);
        // The square's three straight sides and the two ends of the half circle, a sixth of a turn each.
        Assert.Equal(6 + Math.PI / 3, Geo.Length(p), 9);
        Near(new Vec2(1 + Math.Sqrt(0.75), -0.5), p.Pts[0]);
        Near(new Vec2(1 - Math.Sqrt(0.75), -0.5), p.Pts[^1]);
        Assert.Equal(Bulge.Of(Math.PI / 6), p.BulgeOf(0), 9);
        Assert.Equal(Bulge.Of(Math.PI / 6), p.BulgeOf(p.Pts.Count - 2), 9);
    }

    /// <summary>A straight side (−2, 0) → (0, 0), then a quarter circle about (0, 1) up to (1, 1), anticlockwise.</summary>
    static JsonObject Bend() => Pl(false, [0, Bulge.Of(Math.PI / 2)], (-2, 0), (0, 0), (1, 1));

    [Fact]
    public void Extend_carries_an_arc_side_on_round_its_circle_and_a_straight_end_keeps_the_arcs()
    {
        var f = F();
        var plan = Plan(f);
        var ids = Draw(f, plan, Bend(), Line(-3, 1.5, 3, 1.5), Line(-3, -1, -3, 1));
        // The arc end runs on to y = 1.5: 30° more, to (cos 30°, 1.5).
        f.Run("drafting.extend", new JsonObject { ["id"] = ids[0], ["at"] = J(1, 1) });
        var p = Assert.IsType<Polyline>(Of(f, ids[0]));
        Near(new Vec2(Math.Sqrt(3) / 2, 1.5), p.Pts[2]);
        Assert.Equal(Bulge.Of(2 * Math.PI / 3), p.BulgeOf(1), 9);
        // The straight start runs on to x = −3; the arc side stays as it was.
        f.Run("drafting.extend", new JsonObject { ["id"] = ids[0], ["at"] = J(-2, 0) });
        p = Assert.IsType<Polyline>(Of(f, ids[0]));
        Near(new Vec2(-3, 0), p.Pts[0]);
        Assert.Equal(Bulge.Of(2 * Math.PI / 3), p.BulgeOf(1), 9);
    }

    [Fact]
    public void Trim_or_extend_to_a_boundary_moves_an_arc_end_along_its_circle()
    {
        var f = F();
        var plan = Plan(f);
        var id = Draw(f, plan, Bend())[0];
        f.Run("drafting.trimExtend", new JsonObject { ["id"] = id, ["at"] = J(0.7, 0.3), ["line"] = new JsonArray(J(-3, 1.5), J(3, 1.5)) });
        var p = Assert.IsType<Polyline>(Of(f, id));
        Near(new Vec2(Math.Sqrt(3) / 2, 1.5), p.Pts[2]);
        Assert.Equal(Bulge.Of(2 * Math.PI / 3), p.BulgeOf(1), 9);
        // Back to y = 0.5: the arc shortened to 30°.
        f.Run("drafting.trimExtend", new JsonObject { ["id"] = id, ["at"] = J(0.3, 0.05), ["line"] = new JsonArray(J(-3, 0.5), J(3, 0.5)) });
        p = Assert.IsType<Polyline>(Of(f, id));
        Near(new Vec2(Math.Sqrt(3) / 2, 0.5), p.Pts[2]);
        Assert.Equal(Bulge.Of(Math.PI / 3), p.BulgeOf(1), 9);
    }

    [Fact]
    public void Fillet_of_two_straight_sides_of_one_polyline_puts_an_arc_side_between_them()
    {
        var f = F();
        var plan = Plan(f);
        var id = Draw(f, plan, Pl(false, [0, 0], (0, 0), (2, 0), (2, 2)))[0];
        f.Run("drafting.fillet", new JsonObject { ["a"] = id, ["atA"] = J(1, 0), ["b"] = id, ["atB"] = J(2, 1), ["radius"] = 0.5 });
        var p = Assert.IsType<Polyline>(Of(f, id));
        Assert.Single(Drafts.On(f.Model, plan));
        Assert.Equal(4, p.Pts.Count);
        Near(new Vec2(1.5, 0), p.Pts[1]);
        Near(new Vec2(2, 0.5), p.Pts[2]);
        // A left turn: anticlockwise, a quarter circle.
        Assert.Equal(Bulge.Of(Math.PI / 2), p.BulgeOf(1), 9);
        Assert.Equal(3 + Math.PI / 4, Geo.Length(p), 9);
        f.Session.Undo();
        Assert.Equal(3, Assert.IsType<Polyline>(Of(f, id)).Pts.Count);

        // A closed square, at the corner its last side shares with its first.
        var sq = Draw(f, plan, Pl(true, [0, 0, 0, 0], (0, 0), (2, 0), (2, 2), (0, 2)))[0];
        f.Run("drafting.fillet", new JsonObject { ["a"] = sq, ["atA"] = J(1, 0), ["b"] = sq, ["atB"] = J(0, 1), ["radius"] = 0.5 });
        var s = Assert.IsType<Polyline>(Of(f, sq));
        Assert.True(s.Closed);
        Assert.Equal(5, s.Pts.Count);
        Assert.Equal(4 - 0.25 + Math.PI / 16, Geo.Area(s)!.Value, 9);

        // Chamfer: a straight side between them.
        var c = Draw(f, plan, Pl(false, [0, 0], (0, 0), (2, 0), (2, 2)))[0];
        f.Run("drafting.chamfer", new JsonObject { ["a"] = c, ["atA"] = J(1, 0), ["b"] = c, ["atB"] = J(2, 1), ["d1"] = 0.5, ["d2"] = 0.5 });
        var ch = Assert.IsType<Polyline>(Of(f, c));
        Assert.False(ch.HasArcs);
        Assert.Equal(4, ch.Pts.Count);
        Assert.Equal(3 + Math.Sqrt(0.5), Geo.Length(ch), 9);
    }

    [Fact]
    public void Fillet_between_a_straight_side_and_an_arc_side_of_one_polyline()
    {
        var f = F();
        var plan = Plan(f);
        // From (5, 2) left to (1, 2), then a half circle about (0, 2) over the top to (−1, 2).
        var id = Draw(f, plan, Pl(false, [0, 1], (5, 2), (1, 2), (-1, 2)))[0];
        f.Run("drafting.fillet", new JsonObject { ["a"] = id, ["atA"] = J(3, 2), ["b"] = id, ["atB"] = J(0, 3), ["radius"] = 0.5 });
        var p = Assert.IsType<Polyline>(Of(f, id));
        Assert.Equal(4, p.Pts.Count);
        // The fillet's centre stands 0.5 over the line and 1.5 from the circle's: x = √2.
        var o = new Vec2(Math.Sqrt(2), 2.5);
        Near(new Vec2(Math.Sqrt(2), 2), p.Pts[1]);
        Near(new Vec2(0, 2) + (o - new Vec2(0, 2)) * (1 / 1.5), p.Pts[2]);
        var (c1, r1, _, s1) = Bulge.Arc(p.Pts[1], p.Pts[2], p.BulgeOf(1));
        Near(o, c1, 1e-6);
        Assert.Equal(0.5, r1, 6);
        Assert.True(s1 < 0);
        var (c2, r2, _, s2) = Bulge.Arc(p.Pts[2], p.Pts[3], p.BulgeOf(2));
        Near(new Vec2(0, 2), c2, 1e-6);
        Assert.Equal(1, r2, 6);
        Assert.True(s2 > 0);
    }

    [Fact]
    public void Fillet_between_a_polylines_arc_end_and_a_line_carries_the_arc_on_and_adds_the_fillet()
    {
        var f = F();
        var plan = Plan(f);
        // (−3, 2) → (−1, 2), then over the top of the circle about (0, 2), r 1, clockwise to (1, 2); a line along y = 0.
        var ids = Draw(f, plan, Pl(false, [0, -1], (-3, 2), (-1, 2), (1, 2)), Line(5, 0, 0.5, 0));
        var r = (JsonObject)f.Run("drafting.fillet", new JsonObject { ["a"] = ids[0], ["atA"] = J(0.7, 2.7), ["b"] = ids[1], ["atB"] = J(4, 0), ["radius"] = 1 })!;
        var p = Assert.IsType<Polyline>(Of(f, ids[0]));
        // The arc carried on clockwise to −30°, where the fillet circle about (√3, 1) touches it.
        Near(new Vec2(Math.Sqrt(3) / 2, 1.5), p.Pts[2]);
        Assert.Equal(Bulge.Of(-7 * Math.PI / 6), p.BulgeOf(1), 9);
        var l = Assert.IsType<Line>(Of(f, ids[1]));
        Near(new Vec2(5, 0), l.A);
        Near(new Vec2(Math.Sqrt(3), 0), l.B);
        var arc = Assert.IsType<Arc>(Of(f, (string)r["id"]!));
        Near(new Vec2(Math.Sqrt(3), 1), arc.C);
        Assert.Equal(1, arc.R, 9);
        Assert.Equal(5 * Math.PI / 6, arc.Start, 9);
        Assert.Equal(3 * Math.PI / 2, arc.End, 9);
    }

    [Fact]
    public void Fillet_refuses_sides_of_one_polyline_that_do_not_meet_and_chamfer_too_long_for_an_arc()
    {
        var f = F();
        var plan = Plan(f);
        var id = Draw(f, plan, Pl(false, [0, 0, 0], (0, 0), (2, 0), (2, 2), (0, 2)))[0];
        var e = Assert.Throws<CommandException>(() => f.Run("drafting.fillet", new JsonObject { ["a"] = id, ["atA"] = J(1, 0), ["b"] = id, ["atB"] = J(1, 2), ["radius"] = 0.2 }));
        Assert.Contains("meet", e.Message);
        var bent = Draw(f, plan, Pl(false, [0, 1], (5, 2), (1, 2), (-1, 2)))[0];
        // Stage 3 chamfers along arc sides; past the arc's length it is refused.
        e = Assert.Throws<CommandException>(() => f.Run("drafting.chamfer", new JsonObject { ["a"] = bent, ["atA"] = J(3, 2), ["b"] = bent, ["atB"] = J(0, 3), ["d1"] = 0.2, ["d2"] = 3.5 }));
        Assert.Contains("too short", e.Message);
    }

    [Fact]
    public void Dxf_writes_a_drafted_polyline_as_one_lwpolyline_with_its_bulges_and_reads_it_back()
    {
        var f = F();
        var plan = Plan(f);
        Draw(f, plan, Pl(true, [0, 0, 1, 0], (0, 0), (2, 0), (2, 1), (0, 1)));
        var dxf = Encoding.UTF8.GetString(Views.Dxf(f.Session.Reader, f.Model.Get(plan)!)).Replace("\r", "");
        Assert.Contains("\nLWPOLYLINE\n", dxf);
        Assert.Matches(@"\n\s*42\r?\n", dxf);
        Assert.DoesNotContain("\nARC\n", dxf);
        var other = Plan(f);
        f.Run("drafting.importDxf", new JsonObject { ["viewId"] = other, ["name"] = "arch.dxf", ["data"] = Convert.ToBase64String(Encoding.UTF8.GetBytes(dxf)) });
        var back = Assert.IsType<Polyline>(Assert.Single(Drafts.On(f.Model, other).Select(Drafts.ShapeOf).OfType<Shape>()));
        Assert.True(back.Closed);
        Assert.Equal(2 + Math.PI / 2, Geo.Area(back)!.Value, 6);
        Assert.Equal(1, back.Bulges!.Max(Math.Abs), 9);
        // A straight one is one LWPOLYLINE too, not four lines.
        var third = Plan(f);
        Draw(f, third, Pl(true, [0, 0, 0, 0], (0, 0), (2, 0), (2, 1), (0, 1)));
        var plain = Encoding.UTF8.GetString(Views.Dxf(f.Session.Reader, f.Model.Get(third)!)).Replace("\r", "");
        Assert.Contains("\nLWPOLYLINE\n", plain);
        var entities = plain[plain.IndexOf("ENTITIES")..plain.IndexOf("ENDSEC", plain.IndexOf("ENTITIES"))];
        Assert.DoesNotContain("\nLINE\n", entities);
    }
}
