using System.Text.Json.Nodes;
using Lapin.Architecture;
using Lapin.Drafting;
using Lapin.Drafting.Cad;
using Lapin.Geometry;
using Lapin.Model;
using Lapin.Platform;

namespace Lapin.Engine.Tests;

/// <summary>
/// DIVIDE and MEASURE along drafted shapes (in-app report #258, decisions 2200–2202): marks at equal parts or at a fixed distance
/// along lines, polylines (arc sides as arcs), arcs, circles, ellipses and splines; small circles or a symbol; one undo step.
/// </summary>
public class DivideTests
{
    static Fixture F() => new(new ArchitectureModule(), new DraftingModule());
    static JsonArray J(double x, double y) => [x, y];
    static string Plan(Fixture f) => (string)f.Run("view.create", new JsonObject { ["kind"] = "plan", ["storeyId"] = f.Storey })!["id"]!;
    static string Draw(Fixture f, string view, JsonObject shape) =>
        (string)f.Run("drafting.draw", new JsonObject { ["viewId"] = view, ["shape"] = shape })!["ids"]![0]!;
    static List<Vec2> Points(JsonNode? r) => r!["points"]!.AsArray().Select(p => new Vec2((double)p![0]!, (double)p[1]!)).ToList();
    static void Near(Vec2 want, Vec2 got, double tol = 1e-9) => Assert.True((want - got).Length < tol, $"{want} != {got}");

    [Fact]
    public void A_line_divided_into_four_gets_three_circles_between_its_ends()
    {
        var f = F();
        var v = Plan(f);
        var id = Draw(f, v, new JsonObject { ["type"] = "line", ["a"] = J(0, 0), ["b"] = J(10, 0) });
        var r = f.Run("drafting.divide", new JsonObject { ["id"] = id, ["count"] = 4 });
        var pts = Points(r);
        Assert.Equal(3, pts.Count);
        Near(new Vec2(2.5, 0), pts[0]); Near(new Vec2(5, 0), pts[1]); Near(new Vec2(7.5, 0), pts[2]);
        // Each mark a small circle on the view, 1 mm on paper at the view's scale, its centre on the point.
        var scale = (Views.Find(f.Model, v)!.NumOrNull("scale") ?? 100) / 1000;
        var marks = r!["ids"]!.AsArray().Select(x => f.Model.Get((string)x!)!).ToList();
        Assert.All(marks, e => Assert.Equal(v, e.Str("viewId")));
        var circles = marks.Select(e => Assert.IsType<Circle>(Drafts.ShapeOf(e))).ToList();
        Assert.All(circles, c => Assert.Equal(1 * scale, c.R, 9));
        Near(new Vec2(5, 0), circles[1].C);
        Assert.Equal(10, (double)r["length"]!, 9);
    }

    [Fact]
    public void Measure_starts_at_the_end_nearest_the_pick_and_leaves_the_rest_at_the_other()
    {
        var f = F();
        var v = Plan(f);
        var id = Draw(f, v, new JsonObject { ["type"] = "line", ["a"] = J(0, 0), ["b"] = J(10, 0) });
        var fromB = Points(f.Run("drafting.divide", new JsonObject { ["id"] = id, ["distance"] = 3, ["from"] = J(9, 0.2) }));
        Assert.Equal(3, fromB.Count);
        Near(new Vec2(7, 0), fromB[0]); Near(new Vec2(4, 0), fromB[1]); Near(new Vec2(1, 0), fromB[2]);
        var fromA = Points(f.Run("drafting.divide", new JsonObject { ["id"] = id, ["distance"] = 2.5, ["from"] = J(1, 0) }));
        // 2.5, 5 and 7.5: none on the far end, though it falls on it.
        Assert.Equal(3, fromA.Count);
        Near(new Vec2(7.5, 0), fromA[2]);
    }

    [Fact]
    public void A_circle_is_divided_from_its_right_quadrant_anticlockwise_with_a_mark_at_its_start()
    {
        var f = F();
        var v = Plan(f);
        var id = Draw(f, v, new JsonObject { ["type"] = "circle", ["c"] = J(1, 1), ["r"] = 2 });
        var pts = Points(f.Run("drafting.divide", new JsonObject { ["id"] = id, ["count"] = 4 }));
        Assert.Equal(4, pts.Count);
        Near(new Vec2(3, 1), pts[0]); Near(new Vec2(1, 3), pts[1]); Near(new Vec2(-1, 1), pts[2]); Near(new Vec2(1, -1), pts[3]);
    }

    [Fact]
    public void An_arc_and_a_polylines_arc_side_are_walked_along_their_curves()
    {
        var f = F();
        var v = Plan(f);
        var arc = Draw(f, v, new JsonObject { ["type"] = "arc", ["c"] = J(0, 0), ["r"] = 2, ["start"] = 0, ["end"] = Math.PI / 2 });
        var mid = Points(f.Run("drafting.divide", new JsonObject { ["id"] = arc, ["count"] = 2 }));
        Near(new Vec2(Math.Sqrt(2), Math.Sqrt(2)), Assert.Single(mid));
        // A side bending clockwise from (0, 0) to (2, 0): half a circle on the chord, a quarter of the way its middle.
        var bent = Draw(f, v, JsonNode.Parse("""{"type":"polyline","pts":[[0,0],[2,0],[2,-5]],"closed":false,"bulges":[-1,0]}""")!.AsObject());
        var pts = Points(f.Run("drafting.divide", new JsonObject { ["id"] = bent, ["count"] = 2 }));
        var half = (Math.PI + 5) / 2;
        // Halfway along π + 5 is on the straight side, below its corner.
        Near(new Vec2(2, -(half - Math.PI)), Assert.Single(pts));
        var quarter = Points(f.Run("drafting.divide", new JsonObject { ["id"] = bent, ["distance"] = Math.PI / 2 }));
        Near(Bulge.Middle(new Vec2(0, 0), new Vec2(2, 0), -1), quarter[0]);
    }

    [Fact]
    public void A_polyline_measured_turns_its_corners()
    {
        var f = F();
        var v = Plan(f);
        var id = Draw(f, v, JsonNode.Parse("""{"type":"polyline","pts":[[0,0],[4,0],[4,3]],"closed":false}""")!.AsObject());
        var pts = Points(f.Run("drafting.divide", new JsonObject { ["id"] = id, ["distance"] = 2 }));
        Assert.Equal(3, pts.Count);
        Near(new Vec2(2, 0), pts[0]); Near(new Vec2(4, 0), pts[1]); Near(new Vec2(4, 2), pts[2]);
    }

    [Fact]
    public void A_whole_ellipse_in_four_has_its_marks_on_its_axes_and_a_spline_is_divided_too()
    {
        var f = F();
        var v = Plan(f);
        var id = Draw(f, v, new JsonObject { ["type"] = "ellipse", ["c"] = J(0, 0), ["m"] = J(3, 0), ["ratio"] = 0.5 });
        var pts = Points(f.Run("drafting.divide", new JsonObject { ["id"] = id, ["count"] = 4 }));
        Assert.Equal(4, pts.Count);
        // Along its chords, by the one rule: within a millimetre.
        Near(new Vec2(3, 0), pts[0], 1e-3); Near(new Vec2(0, 1.5), pts[1], 1e-3); Near(new Vec2(-3, 0), pts[2], 1e-3); Near(new Vec2(0, -1.5), pts[3], 1e-3);
        var sp = Draw(f, v, JsonNode.Parse("""{"type":"spline","pts":[[0,0],[1,1],[2,0],[3,1]]}""")!.AsObject());
        var on = Points(f.Run("drafting.divide", new JsonObject { ["id"] = sp, ["count"] = 5 }));
        Assert.Equal(4, on.Count);
        var spline = Assert.IsType<Spline>(Drafts.ShapeOf(f.Model.Get(sp)!));
        Assert.All(on, p => Assert.True(Geo.Nearest(spline, p).Dist < 1e-3));
    }

    [Fact]
    public void The_marks_are_one_undo_step()
    {
        var f = F();
        var v = Plan(f);
        var id = Draw(f, v, new JsonObject { ["type"] = "line", ["a"] = J(0, 0), ["b"] = J(6, 0) });
        var before = Drafts.On(f.Model, v).Count();
        f.Run("drafting.divide", new JsonObject { ["id"] = id, ["count"] = 6 });
        Assert.Equal(before + 5, Drafts.On(f.Model, v).Count());
        f.Session.Undo();
        Assert.Equal(before, Drafts.On(f.Model, v).Count());
    }

    [Fact]
    public void A_symbol_is_placed_at_each_mark_turned_along_the_shape_when_aligned()
    {
        var f = F();
        var v = Plan(f);
        var id = Draw(f, v, new JsonObject { ["type"] = "line", ["a"] = J(0, 0), ["b"] = J(0, 4) });
        var arrow = BuiltinSymbols.Prefix + "north-arrow";
        var name = Symbols.NameOf(f.Model, arrow)!;
        var r = f.Run("drafting.divide", new JsonObject { ["id"] = id, ["count"] = 2, ["symbol"] = name.ToUpperInvariant(), ["align"] = true });
        var placed = f.Model.Get((string)r!["ids"]![0]!)!;
        Assert.Equal(Symbols.Predefined, placed.PredefinedType);
        Assert.Equal(arrow, placed.Str("symbolId"));
        Assert.Equal(90, placed.Num("angle"), 6);
        Assert.Equal(2, (double)placed.Attrs["at"]![1]!, 9);
        Assert.Throws<CommandException>(() => f.Run("drafting.divide", new JsonObject { ["id"] = id, ["count"] = 2, ["symbol"] = "No such thing" }));
    }

    [Fact]
    public void What_cannot_be_divided_is_refused()
    {
        var f = F();
        var v = Plan(f);
        var id = Draw(f, v, new JsonObject { ["type"] = "line", ["a"] = J(0, 0), ["b"] = J(2, 0) });
        Assert.Throws<CommandException>(() => f.Run("drafting.divide", new JsonObject { ["id"] = id, ["count"] = 1 }));
        Assert.Throws<CommandException>(() => f.Run("drafting.divide", new JsonObject { ["id"] = id, ["count"] = 2.5 }));
        Assert.Throws<CommandException>(() => f.Run("drafting.divide", new JsonObject { ["id"] = id, ["distance"] = 2 }));
        Assert.Throws<CommandException>(() => f.Run("drafting.divide", new JsonObject { ["id"] = id, ["distance"] = -1 }));
        Assert.Throws<CommandException>(() => f.Run("drafting.divide", new JsonObject { ["id"] = id }));
        Assert.Throws<CommandException>(() => f.Run("drafting.divide", new JsonObject { ["id"] = id, ["count"] = 3, ["size"] = 100 }));
        Assert.Throws<CommandException>(() => f.Run("drafting.divide", new JsonObject { ["id"] = "nothing", ["count"] = 3 }));
    }
}
