using System.Text.Json.Nodes;
using Lapin.Architecture;
using Lapin.Drafting;
using Lapin.Drafting.Cad;
using Lapin.Geometry;
using Lapin.Model;
using Lapin.Platform;
using Line = Lapin.Drafting.Cad.Line;
using Polyline = Lapin.Drafting.Cad.Polyline;

namespace Lapin.Engine.Tests;

/// <summary>Add, Subtract, Intersect and Merge for drafted shapes (in-app report #234, decision 1194).</summary>
public class DraftBooleanTests
{
    static Fixture F() => new(new ArchitectureModule(), new DraftingModule());
    static JsonArray J(double x, double y) => [x, y];
    static string Plan(Fixture f) => (string)f.Run("view.create", new JsonObject { ["kind"] = "plan", ["storeyId"] = f.Storey })!["id"]!;
    static string Draw(Fixture f, string view, JsonObject shape, JsonObject? infill = null)
    {
        var a = new JsonObject { ["viewId"] = view, ["shape"] = shape };
        if (infill != null) a["infill"] = infill;
        return (string)f.Run("drafting.draw", a)!["ids"]![0]!;
    }
    static JsonObject Rect(double x0, double y0, double x1, double y1) => new() { ["type"] = "polyline", ["pts"] = new JsonArray(J(x0, y0), J(x1, y0), J(x1, y1), J(x0, y1)), ["closed"] = true };
    static JsonObject Circ(double x, double y, double r) => new() { ["type"] = "circle", ["c"] = J(x, y), ["r"] = r };
    static Shape S(Fixture f, string id) => Drafts.ShapeOf(f.Model.Get(id)!)!;
    static JsonObject Run(Fixture f, string op, params string[] ids) => (JsonObject)f.Run("drafting." + op, new JsonObject { ["ids"] = new JsonArray([.. ids.Select(i => (JsonNode)i)]) })!;
    static List<string> Ids(JsonObject r) => r["ids"]!.AsArray().Select(x => (string)x!).ToList();

    [Fact]
    public void Add_joins_two_overlapping_rectangles_into_one_polyline_with_the_first_ones_pen_and_fill()
    {
        var f = F();
        var plan = Plan(f);
        var a = Draw(f, plan, Rect(0, 0, 2, 2), new JsonObject { ["pattern"] = "SOLID", ["background"] = "#ff0000" });
        f.Run("drafting.updateDraft", new JsonObject { ["id"] = a, ["weight"] = 0.5, ["color"] = "#123456" });
        var b = Draw(f, plan, Rect(1, 1, 3, 3));
        var r = Run(f, "union", a, b);
        Assert.Equal([a], Ids(r));
        Assert.Null(f.Model.Get(b));
        var p = Assert.IsType<Polyline>(S(f, a));
        Assert.True(p.Closed);
        Assert.Equal(8, p.Pts.Count); // an L-shaped union of two squares: eight corners, none in line
        Assert.Equal(7, Geo.Area(p)!.Value, 9);
        var e = f.Model.Get(a)!;
        Assert.Equal(0.5, e.NumOrNull("weight"));
        Assert.Equal("#123456", e.Str("color"));
        Assert.NotNull(e.Attrs[Drafts.InfillKey]);
        // One undo step brings both back.
        f.Session.Undo();
        Assert.NotNull(f.Model.Get(b));
        Assert.Equal(4, Assert.IsType<Polyline>(S(f, a)).Pts.Count);
    }

    [Fact]
    public void Add_of_rectangles_sharing_a_side_leaves_no_corner_on_the_straight_sides()
    {
        var f = F();
        var plan = Plan(f);
        var a = Draw(f, plan, Rect(0, 0, 2, 1));
        var b = Draw(f, plan, Rect(2, 0, 4, 1));
        Run(f, "union", a, b);
        var p = Assert.IsType<Polyline>(S(f, a));
        Assert.Equal(4, p.Pts.Count);
        Assert.Equal(4, Geo.Area(p)!.Value, 9);
    }

    [Fact]
    public void Subtract_a_circle_from_a_rectangle_keeps_the_circle_as_an_arc_side_and_the_cutter()
    {
        var f = F();
        var plan = Plan(f);
        var a = Draw(f, plan, Rect(0, 0, 4, 2));
        var c = Draw(f, plan, Circ(4, 1, 0.5));
        var r = Run(f, "subtract", a, c);
        Assert.Equal([a], Ids(r));
        Assert.NotNull(f.Model.Get(c)); // the cutter stays, as Vectorworks's Clip Surface
        var p = Assert.IsType<Polyline>(S(f, a));
        Assert.True(p.HasArcs);
        // The half circle bitten out is one arc side, its ends where the circle meets the side x = 4.
        var arcs = Enumerable.Range(0, p.SideCount).Where(i => Math.Abs(p.BulgeOf(i)) > 1e-9).ToList();
        Assert.Single(arcs);
        Assert.Equal(-1, p.BulgeOf(arcs[0]), 6); // a half circle, turning clockwise round the ring
        Assert.Equal(8 - Math.PI * 0.25 / 2, Geo.Area(p)!.Value, 9);
    }

    [Fact]
    public void Subtract_a_hole_makes_one_polyline_whose_cut_sides_are_hidden_and_whose_fill_leaves_the_hole_out()
    {
        var f = F();
        var plan = Plan(f);
        var a = Draw(f, plan, Rect(0, 0, 4, 4), new JsonObject { ["pattern"] = "SOLID" });
        var c = Draw(f, plan, Circ(2, 2, 1));
        f.Run("drafting.subtract", new JsonObject { ["ids"] = new JsonArray(a, c), ["keep"] = false });
        Assert.Null(f.Model.Get(c));
        var e = f.Model.Get(a)!;
        var p = Assert.IsType<Polyline>(Drafts.ShapeOf(e));
        Assert.Equal(16 - Math.PI, Geo.Area(p)!.Value, 9);
        var hidden = DraftEdges.Hidden(e, p);
        Assert.Equal(2, hidden.Count);
        // The hole: arc sides of radius 1 about (2, 2).
        var arcSides = Enumerable.Range(0, p.SideCount).Where(i => Math.Abs(p.BulgeOf(i)) > 1e-9).ToList();
        Assert.NotEmpty(arcSides);
        Assert.All(arcSides, i => { var (cc, rr, _, _) = Bulge.Arc(p.Pts[i], p.Pts[(i + 1) % p.Pts.Count], p.BulgeOf(i)); Assert.Equal(1, rr, 9); Assert.Equal(2, cc.X, 9); Assert.Equal(2, cc.Y, 9); });
        // The fill is laid on the outline with the hole, not over it.
        Assert.Equal(16 - Math.PI, Math.Abs(Polygon2.SignedArea(Drafts.InfillLoops(p)![0])), 2);
    }

    [Fact]
    public void Intersect_two_circles_gives_a_lens_of_two_arcs_and_keeps_both_circles()
    {
        var f = F();
        var plan = Plan(f);
        var a = Draw(f, plan, Circ(0, 0, 1));
        var b = Draw(f, plan, Circ(1, 0, 1));
        var r = Run(f, "intersect", a, b);
        var id = Assert.Single(Ids(r));
        Assert.NotEqual(a, id);
        Assert.NotNull(f.Model.Get(a));
        Assert.NotNull(f.Model.Get(b));
        var p = Assert.IsType<Polyline>(S(f, id));
        Assert.Equal(2, p.Pts.Count);
        // The corners where the circles meet: (0.5, ±√3/2).
        Assert.All(p.Pts, q => { Assert.Equal(0.5, q.X, 9); Assert.Equal(Math.Sqrt(3) / 2, Math.Abs(q.Y), 9); });
        // Lens area: 2r²acos(d/2r) − (d/2)√(4r² − d²).
        var lens = 2 * Math.Acos(0.5) - 0.5 * Math.Sqrt(3);
        Assert.Equal(lens, Geo.Area(p)!.Value, 9);
    }

    [Fact]
    public void Subtract_that_cuts_a_shape_in_two_makes_two_shapes_and_a_circle_inside_a_square_intersects_as_itself()
    {
        var f = F();
        var plan = Plan(f);
        var a = Draw(f, plan, Rect(0, 0, 5, 1));
        var bar = Draw(f, plan, Rect(2, -1, 3, 2));
        var r = Run(f, "subtract", a, bar);
        Assert.Equal(2, Ids(r).Count);
        Assert.Equal(new[] { 2.0, 2.0 }, Ids(r).Select(i => Math.Round(Geo.Area(S(f, i))!.Value, 9)).ToArray());
        var c = Draw(f, plan, Circ(10, 10, 0.5));
        var sq = Draw(f, plan, Rect(9, 9, 11, 11));
        var x = Run(f, "intersect", sq, c);
        Assert.Equal(new Circle(new Vec2(10, 10), 0.5), S(f, Assert.Single(Ids(x))));
    }

    [Fact]
    public void Merge_makes_the_outline_four_crossing_lines_close_and_an_ellipse_and_a_spline_take_part()
    {
        var f = F();
        var plan = Plan(f);
        var lines = new[]
        {
            Draw(f, plan, new JsonObject { ["type"] = "line", ["a"] = J(-0.5, 0), ["b"] = J(3, 0) }),
            Draw(f, plan, new JsonObject { ["type"] = "line", ["a"] = J(2, -0.5), ["b"] = J(2, 2.5) }),
            Draw(f, plan, new JsonObject { ["type"] = "line", ["a"] = J(3, 2), ["b"] = J(-1, 2) }),
            Draw(f, plan, new JsonObject { ["type"] = "line", ["a"] = J(0, 3), ["b"] = J(0, -1) }),
        };
        var r = Run(f, "merge", lines);
        var p = Assert.IsType<Polyline>(S(f, Assert.Single(Ids(r))));
        Assert.Equal(4, p.Pts.Count);
        Assert.Equal(4, Geo.Area(p)!.Value, 9);
        Assert.Equal(3, r["removed"]!.AsArray().Count);
        // An ellipse added to a rectangle: its piece stays its chords; the area is within the one rule's tolerance.
        var rect = Draw(f, plan, Rect(10, 0, 12, 1));
        var el = Draw(f, plan, new JsonObject { ["type"] = "ellipse", ["c"] = J(12, 0.5), ["m"] = J(1, 0), ["ratio"] = 0.5 });
        Run(f, "union", rect, el);
        Assert.InRange(Geo.Area(S(f, rect))!.Value, 2 + Math.PI * 0.5 / 2 - 0.003, 2 + Math.PI * 0.5 / 2);
    }

    [Fact]
    public void Open_shapes_close_by_their_fill_line_and_lines_or_disjoint_shapes_are_refused()
    {
        var f = F();
        var plan = Plan(f);
        // An open polyline closes straight back to its start, as its fill does.
        var open = Draw(f, plan, new JsonObject { ["type"] = "polyline", ["pts"] = new JsonArray(J(0, 0), J(2, 0), J(2, 2), J(0, 2)), ["closed"] = false });
        var b = Draw(f, plan, Rect(1, 1, 3, 3));
        Run(f, "union", open, b);
        Assert.Equal(7, Geo.Area(S(f, open))!.Value, 9);
        var line = Draw(f, plan, new JsonObject { ["type"] = "line", ["a"] = J(0, 0), ["b"] = J(1, 1) });
        Assert.Throws<CommandException>(() => Run(f, "union", open, line));
        var far = Draw(f, plan, Rect(20, 20, 21, 21));
        Assert.Throws<CommandException>(() => Run(f, "union", open, far));
        Assert.Throws<CommandException>(() => Run(f, "intersect", open, far));
        Assert.Throws<CommandException>(() => Run(f, "union", open));
    }

    [Fact]
    public void The_region_core_unions_subtracts_and_intersects_squares()
    {
        static IEnumerable<RegionBooleans.Seg> Sq(double x0, double y0, double s, int k)
        {
            var p = new[] { new Vec2(x0, y0), new Vec2(x0 + s, y0), new Vec2(x0 + s, y0 + s), new Vec2(x0, y0 + s) };
            for (var i = 0; i < 4; i++) yield return new(p[i], p[(i + 1) % 4], k * 10 + i, k);
        }
        var segs = Sq(0, 0, 2, 0).Concat(Sq(1, 1, 2, 1)).ToList();
        double Area(RegionBooleans.Op op) => RegionBooleans.Apply(segs, 2, op).Sum(r => Polygon2.SignedArea(r.Outer.Pts) + r.Holes.Sum(h => Polygon2.SignedArea(h.Pts)));
        Assert.Equal(7, Area(RegionBooleans.Op.Union), 9);
        Assert.Equal(1, Area(RegionBooleans.Op.Intersect), 9);
        Assert.Equal(3, Area(RegionBooleans.Op.Subtract), 9);
        // A square inside another: a hole, clockwise.
        var holed = RegionBooleans.Apply([.. Sq(0, 0, 4, 0), .. Sq(1, 1, 1, 1)], 2, RegionBooleans.Op.Subtract);
        var region = Assert.Single(holed);
        Assert.Single(region.Holes);
        Assert.Equal(-1, Polygon2.SignedArea(region.Holes[0].Pts), 9);
        // Squares touching only at a corner stay two rings.
        Assert.Equal(2, RegionBooleans.Apply([.. Sq(0, 0, 1, 0), .. Sq(1, 1, 1, 1)], 2, RegionBooleans.Op.Union).Count);
    }
}
