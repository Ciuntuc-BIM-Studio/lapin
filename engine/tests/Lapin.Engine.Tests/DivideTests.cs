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

    // ------------------------------------------------------------ split into segments (forum topic 654)

    static List<Entity> Pieces(Fixture f, JsonNode? r) => r!["pieces"]!.AsArray().Select(x => f.Model.Get((string)x!)!).ToList();
    static JsonObject Split(string id, int count) => new() { ["id"] = id, ["count"] = count, ["split"] = true };

    [Fact]
    public void A_line_split_in_three_becomes_three_lines_end_to_end_the_first_keeping_its_id_and_no_marks()
    {
        var f = F();
        var v = Plan(f);
        var id = Draw(f, v, new JsonObject { ["type"] = "line", ["a"] = J(0, 0), ["b"] = J(9, 3) });
        var before = Drafts.On(f.Model, v).Count();
        var r = f.Run("drafting.divide", Split(id, 3));
        var pieces = Pieces(f, r);
        Assert.Equal(3, pieces.Count);
        Assert.Equal(id, pieces[0].Id);
        Assert.Empty(r!["ids"]!.AsArray());
        Assert.Equal(before + 2, Drafts.On(f.Model, v).Count());
        var lines = pieces.Select(e => Assert.IsType<Line>(Drafts.ShapeOf(e))).ToList();
        Near(new Vec2(0, 0), lines[0].A); Near(new Vec2(3, 1), lines[0].B);
        Near(new Vec2(3, 1), lines[1].A); Near(new Vec2(6, 2), lines[1].B);
        Near(new Vec2(6, 2), lines[2].A); Near(new Vec2(9, 3), lines[2].B);
    }

    [Fact]
    public void An_arc_split_gives_arcs_of_the_same_circle()
    {
        var f = F();
        var v = Plan(f);
        var id = Draw(f, v, new JsonObject { ["type"] = "arc", ["c"] = J(1, 2), ["r"] = 2, ["start"] = 0, ["end"] = Math.PI / 2 });
        var arcs = Pieces(f, f.Run("drafting.divide", Split(id, 3))).Select(e => Assert.IsType<Arc>(Drafts.ShapeOf(e))).ToList();
        Assert.Equal(3, arcs.Count);
        for (var k = 0; k < 3; k++)
        {
            Near(new Vec2(1, 2), arcs[k].C); Assert.Equal(2, arcs[k].R, 9);
            Assert.Equal(k * Math.PI / 6, arcs[k].Start, 9); Assert.Equal((k + 1) * Math.PI / 6, arcs[k].End, 9);
        }
    }

    [Fact]
    public void A_circle_split_in_four_is_four_quarter_arcs_from_its_right_point_anticlockwise()
    {
        var f = F();
        var v = Plan(f);
        var id = Draw(f, v, new JsonObject { ["type"] = "circle", ["c"] = J(0, 0), ["r"] = 3 });
        var arcs = Pieces(f, f.Run("drafting.divide", Split(id, 4))).Select(e => Assert.IsType<Arc>(Drafts.ShapeOf(e))).ToList();
        Assert.Equal(4, arcs.Count);
        Near(new Vec2(3, 0), arcs[0].At(arcs[0].Start));
        Assert.All(arcs, a => Assert.Equal(Math.PI / 2, a.Sweep, 9));
        Assert.Equal(2 * Math.PI, arcs.Sum(a => a.Sweep), 9);
        Near(new Vec2(0, 3), arcs[1].At(arcs[1].Start));
        Near(new Vec2(3, 0), arcs[3].At(arcs[3].End));
    }

    [Fact]
    public void A_polyline_with_an_arc_side_is_cut_along_its_length_the_cut_side_staying_an_arc()
    {
        var f = F();
        var v = Plan(f);
        // A half circle (radius 1, length π) bending clockwise from (0, 0) to (2, 0), then 5 straight down: π + 5 long.
        var id = Draw(f, v, JsonNode.Parse("""{"type":"polyline","pts":[[0,0],[2,0],[2,-5]],"closed":false,"bulges":[-1,0]}""")!.AsObject());
        var total = Math.PI + 5;
        var pieces = Pieces(f, f.Run("drafting.divide", Split(id, 2))).Select(e => Assert.IsType<Polyline>(Drafts.ShapeOf(e))).ToList();
        Assert.Equal(2, pieces.Count);
        // Halfway is on the straight side: the first piece is the whole half circle and part of the straight side.
        Near(new Vec2(2, -(total / 2 - Math.PI)), pieces[0].Pts[^1]);
        Near(pieces[0].Pts[^1], pieces[1].Pts[0]);
        Assert.Equal(-1, pieces[0].BulgeOf(0), 9);
        Assert.Equal(0, pieces[1].BulgeOf(0), 9);
        Near(new Vec2(2, -5), pieces[1].Pts[^1]);
        // In four: the first cut is a quarter of the way, inside the arc side, which is cut into two arcs of the same circle.
        var id2 = Draw(f, v, JsonNode.Parse("""{"type":"polyline","pts":[[0,0],[2,0],[2,-5]],"closed":false,"bulges":[-1,0]}""")!.AsObject());
        var four = Pieces(f, f.Run("drafting.divide", Split(id2, 4))).Select(e => Assert.IsType<Polyline>(Drafts.ShapeOf(e))).ToList();
        Assert.Equal(4, four.Count);
        var cut = total / 4; // inside the arc: π/4 of a turn of π... the arc's angle at that length
        var (c, r, from, sweep) = Bulge.Arc(new Vec2(0, 0), new Vec2(2, 0), -1);
        var at = c + new Vec2(Math.Cos(from - cut / r), Math.Sin(from - cut / r)) * r;
        Near(at, four[0].Pts[^1]);
        Assert.Equal(Bulge.Of(-cut / r), four[0].BulgeOf(0), 9);
        Assert.Equal(total, four.Sum(p => Enumerable.Range(0, p.SideCount).Sum(i => Bulge.Length(p.Side(i).A, p.Side(i).B, p.BulgeOf(i)))), 7); // points stored to 1e-9 m
    }

    [Fact]
    public void A_closed_polyline_is_split_into_open_ones_from_its_first_vertex()
    {
        var f = F();
        var v = Plan(f);
        var id = Draw(f, v, JsonNode.Parse("""{"type":"polyline","pts":[[0,0],[4,0],[4,4],[0,4]],"closed":true}""")!.AsObject());
        var pieces = Pieces(f, f.Run("drafting.divide", Split(id, 2))).Select(e => Assert.IsType<Polyline>(Drafts.ShapeOf(e))).ToList();
        Assert.Equal(2, pieces.Count);
        Assert.All(pieces, p => Assert.False(p.Closed));
        Assert.Equal([new Vec2(0, 0), new Vec2(4, 0), new Vec2(4, 4)], pieces[0].Pts);
        Assert.Equal([new Vec2(4, 4), new Vec2(0, 4), new Vec2(0, 0)], pieces[1].Pts);
    }

    [Fact]
    public void Measure_along_split_gives_pieces_of_the_length_from_the_picked_end_and_the_remainder_last()
    {
        var f = F();
        var v = Plan(f);
        var id = Draw(f, v, new JsonObject { ["type"] = "line", ["a"] = J(0, 0), ["b"] = J(10, 0) });
        var r = f.Run("drafting.divide", new JsonObject { ["id"] = id, ["distance"] = 3, ["from"] = J(9.5, 0.1), ["split"] = true });
        var lines = Pieces(f, r).Select(e => Assert.IsType<Line>(Drafts.ShapeOf(e))).ToList();
        Assert.Equal(4, lines.Count);
        // From the end at 10: 10–7, 7–4, 4–1, and the 1 left over last; each piece runs the way the line did.
        Near(new Vec2(7, 0), lines[0].A); Near(new Vec2(10, 0), lines[0].B);
        Near(new Vec2(4, 0), lines[1].A); Near(new Vec2(7, 0), lines[1].B);
        Near(new Vec2(1, 0), lines[2].A);
        Near(new Vec2(0, 0), lines[3].A); Near(new Vec2(1, 0), lines[3].B);
        Assert.Equal(id, Pieces(f, r)[0].Id);
    }

    [Fact]
    public void Split_with_marks_does_both_in_one_undo_step_and_undo_brings_the_shape_back()
    {
        var f = F();
        var v = Plan(f);
        var id = Draw(f, v, new JsonObject { ["type"] = "line", ["a"] = J(0, 0), ["b"] = J(6, 0) });
        var before = Drafts.On(f.Model, v).Select(e => e.Id).Order().ToList();
        var r = f.Run("drafting.divide", new JsonObject { ["id"] = id, ["count"] = 3, ["split"] = true, ["marks"] = true });
        Assert.Equal(3, r!["pieces"]!.AsArray().Count);
        Assert.Equal(2, r["ids"]!.AsArray().Count);
        Assert.Equal(before.Count + 2 + 2, Drafts.On(f.Model, v).Count());
        f.Session.Undo();
        Assert.Equal(before, Drafts.On(f.Model, v).Select(e => e.Id).Order().ToList());
        Near(new Vec2(6, 0), Assert.IsType<Line>(Drafts.ShapeOf(f.Model.Get(id)!)).B);
    }

    [Fact]
    public void Each_piece_keeps_the_layer_pen_colour_line_type_group_and_view()
    {
        var f = F();
        var v = Plan(f);
        f.Run("drafting.setLayer", new JsonObject { ["name"] = "A-DETAIL" });
        var id = (string)f.Run("drafting.draw", new JsonObject
        {
            ["viewId"] = v, ["layer"] = "A-DETAIL", ["color"] = "#ff0000", ["weight"] = 0.5, ["lineType"] = "dashed",
            ["shape"] = new JsonObject { ["type"] = "line", ["a"] = J(0, 0), ["b"] = J(4, 0) },
        })!["ids"]![0]!;
        var g = (string)f.Run("group.create", new JsonObject { ["ids"] = new JsonArray(id) })!["id"]!;
        var lineType = f.Model.Get(id)!.Str("lineType");
        Assert.NotNull(lineType);
        var pieces = Pieces(f, f.Run("drafting.divide", Split(id, 2)));
        Assert.All(pieces, e =>
        {
            Assert.Equal(v, e.Str("viewId"));
            Assert.Equal("A-DETAIL", e.Str("layer"));
            Assert.Equal("#ff0000", e.Str("color"));
            Assert.Equal(0.5, e.Num("weight"), 9);
            Assert.Equal(lineType, e.Str("lineType"));
            Assert.Equal(g, Groups.Of(f.Model, e.Id)?.Id);
        });
    }

    [Fact]
    public void A_spline_is_not_cut_and_an_ellipse_is_cut_into_elliptical_arcs()
    {
        var f = F();
        var v = Plan(f);
        var sp = Draw(f, v, JsonNode.Parse("""{"type":"spline","pts":[[0,0],[1,1],[2,0],[3,1]]}""")!.AsObject());
        var ex = Assert.Throws<CommandException>(() => f.Run("drafting.divide", Split(sp, 3)));
        Assert.Contains("spline", ex.Message);
        Assert.NotNull(f.Model.Get(sp));
        var el = Draw(f, v, new JsonObject { ["type"] = "ellipse", ["c"] = J(0, 0), ["m"] = J(3, 0), ["ratio"] = 0.5 });
        var arcs = Pieces(f, f.Run("drafting.divide", Split(el, 4))).Select(e => Assert.IsType<Ellipse>(Drafts.ShapeOf(e))).ToList();
        Assert.Equal(4, arcs.Count);
        Assert.All(arcs, a => { Assert.False(a.Whole); Near(new Vec2(0, 0), a.C); Assert.Equal(0.5, a.Ratio, 12); });
        // From its major axis's end, anticlockwise; on a symmetric ellipse the quarters by length are its quarters by parameter.
        Near(new Vec2(3, 0), arcs[0].At(arcs[0].Start), 1e-9);
        Near(new Vec2(0, 1.5), arcs[0].At(arcs[0].End), 1e-3);
        Near(arcs[0].At(arcs[0].End), arcs[1].At(arcs[1].Start), 1e-9);
        Near(new Vec2(3, 0), arcs[3].At(arcs[3].End), 1e-9);
    }

    [Fact]
    public void Split_asks_for_something_to_make()
    {
        var f = F();
        var v = Plan(f);
        var id = Draw(f, v, new JsonObject { ["type"] = "line", ["a"] = J(0, 0), ["b"] = J(2, 0) });
        Assert.Throws<CommandException>(() => f.Run("drafting.divide", new JsonObject { ["id"] = id, ["count"] = 2, ["marks"] = false }));
        Assert.Throws<CommandException>(() => f.Run("drafting.divide", new JsonObject { ["id"] = id, ["distance"] = 5, ["split"] = true }));
    }
}
