using System.Text;
using System.Text.Json.Nodes;
using Lapin.Architecture;
using Lapin.Drafting;
using Lapin.Drafting.Cad;
using Lapin.Drawing.Export;
using Lapin.Drawing.Import;
using Lapin.Geometry;
using Lapin.Model;
using Lapin.Platform;

namespace Lapin.Engine.Tests;

/// <summary>
/// Polylines with arc sides (forum topic 344, decision 998): a bulge a vertex, as DXF's LWPOLYLINE; JOIN keeps arcs as arcs,
/// EXPLODE gives them back, length, area, offset and hatching read the true sides, DXF brings bulges in and the arcs out.
/// </summary>
public class PolylineArcTests
{
    static Fixture F() => new(new ArchitectureModule(), new DraftingModule());
    static JsonArray J(double x, double y) => [x, y];
    static JsonObject Line(double x1, double y1, double x2, double y2) => new() { ["type"] = "line", ["a"] = J(x1, y1), ["b"] = J(x2, y2) };
    static JsonObject ArcJ(double cx, double cy, double r, double start, double end) => new() { ["type"] = "arc", ["c"] = J(cx, cy), ["r"] = r, ["start"] = start, ["end"] = end };
    static string Plan(Fixture f) => (string)f.Run("view.create", new JsonObject { ["kind"] = "plan", ["storeyId"] = f.Storey })!["id"]!;
    static List<string> Draw(Fixture f, string view, params JsonObject[] shapes) =>
        f.Run("drafting.draw", new JsonObject { ["viewId"] = view, ["shapes"] = new JsonArray(shapes) })!["ids"]!.AsArray().Select(x => (string)x!).ToList();
    static JsonArray Ids(IEnumerable<string> ids) => new(ids.Select(x => (JsonNode)x).ToArray());
    static List<Shape> Shapes(Fixture f, string view) => Drafts.On(f.Model, view).Select(Drafts.ShapeOf).OfType<Shape>().ToList();

    /// <summary>A 2 × 1 box whose top is a half circle over it, centre (1, 1), drawn as three lines and an arc, the arc entered backwards.</summary>
    static JsonObject[] Arch() =>
    [
        Line(0, 0, 0, 1), Line(0, 0, 2, 0), Line(2, 0, 2, 1),
        ArcJ(1, 1, 1, 0, Math.PI),
    ];

    [Fact]
    public void A_polyline_without_bulges_reads_and_writes_as_before_and_one_with_them_keeps_them()
    {
        var plain = Shape.From(JsonNode.Parse("""{"type":"polyline","pts":[[0,0],[1,0],[1,1]],"closed":false}"""));
        var p = Assert.IsType<Polyline>(plain);
        Assert.Null(p.Bulges);
        Assert.False(p.ToJson().ContainsKey("bulges"));
        // All zero is no bulge at all.
        Assert.Null(new Polyline([new(0, 0), new(1, 0)], false, [0, 0]).Bulges);
        var bent = Assert.IsType<Polyline>(Shape.From(JsonNode.Parse("""{"type":"polyline","pts":[[0,0],[2,0],[2,2],[0,2]],"closed":true,"bulges":[1,0,0,0]}""")));
        Assert.Equal([1.0, 0, 0, 0], bent.Bulges!);
        Assert.Equal(bent, Shape.From(bent.ToJson()));
        Assert.NotEqual(bent, bent with { Bulges = null });
    }

    [Fact]
    public void A_bent_side_measures_snaps_and_bounds_as_its_arc()
    {
        // A 2 × 2 square, anticlockwise; its bottom side a half circle bending anticlockwise: out below it, to y = −1.
        var out1 = new Polyline([new(0, 0), new(2, 0), new(2, 2), new(0, 2)], true, [1, 0, 0, 0]);
        Assert.Equal(4 + Math.PI / 2, Geo.Area(out1)!.Value, 9);
        Assert.Equal(6 + Math.PI, Geo.Length(out1), 9);
        var (lo, _) = Geo.Bounds(out1);
        Assert.Equal(-1, lo.Y, 3);
        var keys = Geo.Keys(out1);
        Assert.Contains(keys.Midpoints, m => (m - new Vec2(1, -1)).Length < 1e-9);
        Assert.Contains(keys.Centers, c => (c - new Vec2(1, 0)).Length < 1e-9);
        var arc = Assert.IsType<ArcP>(Geo.Prims(out1)[0]);
        Assert.Equal(1, arc.R, 9);
        Assert.Equal(1, Geo.Nearest(out1, new Vec2(1, -3)).Point.Y + 2, 9);
        // Bending the other way, it cuts into the square.
        var in1 = out1 with { Bulges = [-1, 0, 0, 0] };
        Assert.Equal(4 - Math.PI / 2, Geo.Area(in1)!.Value, 9);
        // Mirrored, the arc bends the other way round and stays outside; turned, it keeps its bulge.
        var mirrored = (Polyline)Geo.Mirror(out1, new Vec2(0, 5), new Vec2(1, 5));
        Assert.Equal(-1, mirrored.Bulges![0]);
        Assert.Equal(4 + Math.PI / 2, Geo.Area(mirrored)!.Value, 9);
        Assert.Equal(1, Geo.Bounds(Geo.Rotate(out1, new Vec2(0, 0), Math.PI / 2)).Max.X, 3);
        // Drawn by the one rule: the arc laid in chords no more than a millimetre off.
        var drawn = Geo.Polylines(out1)[0];
        Assert.True(drawn.Count > 5);
        Assert.All(drawn.Where(q => q.Y < -1e-9), q => Assert.Equal(1, (q - new Vec2(1, 0)).Length, 9));
    }

    [Fact]
    public void Join_keeps_an_arc_as_an_arc_side_even_entered_backwards_and_explode_gives_it_back()
    {
        var f = F();
        var plan = Plan(f);
        var ids = Draw(f, plan, Arch());
        var r = (JsonObject)f.Run("drafting.join", new JsonObject { ["ids"] = Ids(ids) })!;
        Assert.Equal(1, (int)r["joined"]!);
        var poly = Assert.IsType<Polyline>(Assert.Single(Shapes(f, plan)));
        Assert.True(poly.Closed);
        Assert.Equal(4, poly.Pts.Count);
        // One side bent: the half circle over the top, taken from (0, 1) to (2, 1), clockwise.
        var bent = Enumerable.Range(0, 4).Single(i => poly.BulgeOf(i) != 0);
        Assert.Equal(1, Math.Abs(poly.BulgeOf(bent)), 9);
        Assert.Contains(Geo.Keys(poly).Midpoints, m => (m - new Vec2(1, 2)).Length < 1e-9);
        Assert.Equal(2 + Math.PI / 2, Geo.Area(poly)!.Value, 9);
        Assert.Equal(4 + Math.PI, Geo.Length(poly), 9);
        // Explode: three lines and the arc, its centre and radius as drawn; one undo step joins them again.
        var id = Drafts.On(f.Model, plan).Single().Id;
        var x = (JsonObject)f.Run("drafting.explode", new JsonObject { ["ids"] = Ids([id]) })!;
        Assert.Equal(4, (int)x["pieces"]!);
        var pieces = Shapes(f, plan);
        Assert.Equal(3, pieces.Count(s => s is Line));
        var back = Assert.IsType<Arc>(Assert.Single(pieces, s => s is Arc));
        Assert.Equal(1, back.R, 9);
        Assert.True((back.C - new Vec2(1, 1)).Length < 1e-9);
        Assert.Equal(Math.PI, back.Sweep, 9);
        f.Session.Undo();
        Assert.IsType<Polyline>(Assert.Single(Shapes(f, plan)));
    }

    [Fact]
    public void Join_without_a_tolerance_takes_one_small_enough_for_a_tiny_profile()
    {
        Assert.Equal(5e-4, DraftCommands.JoinTolerance([2, 3]), 12);
        Assert.Equal(3e-5, DraftCommands.JoinTolerance([0.003, 1]), 12);
        var f = F();
        var plan = Plan(f);
        // A 0.2 mm square (a profile in mm read as if it were in tenths of a metre too small): half a millimetre would make it one point.
        const double s = 2e-4;
        var ids = Draw(f, plan, Line(0, 0, s, 0), Line(s, 0, s, s), Line(s, s, 0, s), Line(0, s, 0, 0));
        var r = (JsonObject)f.Run("drafting.join", new JsonObject { ["ids"] = Ids(ids) })!;
        Assert.Equal(1, (int)r["joined"]!);
        var poly = Assert.IsType<Polyline>(Assert.Single(Shapes(f, plan)));
        Assert.True(poly.Closed);
        Assert.Equal(4, poly.Pts.Count);
        Assert.Equal(s * s, Geo.Area(poly)!.Value, 15);
    }

    [Fact]
    public void Offset_moves_straight_sides_square_and_arcs_about_their_centres()
    {
        var f = F();
        var plan = Plan(f);
        f.Run("drafting.join", new JsonObject { ["ids"] = Ids(Draw(f, plan, Arch())) });
        var id = Drafts.On(f.Model, plan).Single().Id;
        var outId = (string)f.Run("drafting.offset", new JsonObject { ["id"] = id, ["distance"] = 0.1, ["side"] = J(5, 5) })!["id"]!;
        var outer = Assert.IsType<Polyline>(Drafts.ShapeOf(f.Model.Get(outId)!));
        Assert.True(outer.HasArcs);
        Assert.Equal(2.2 * 1.1 + Math.PI * 1.1 * 1.1 / 2, Geo.Area(outer)!.Value, 6);
        var inId = (string)f.Run("drafting.offset", new JsonObject { ["id"] = id, ["distance"] = 0.1, ["side"] = J(1, 0.5) })!["id"]!;
        var inner = Assert.IsType<Polyline>(Drafts.ShapeOf(f.Model.Get(inId)!));
        Assert.Equal(1.8 * 0.9 + Math.PI * 0.9 * 0.9 / 2, Geo.Area(inner)!.Value, 6);
        // An open one: a line running on into a quarter arc, offset to its outside; its ends move square to their sides.
        var l = new Polyline([new(0, 0), new(2, 0), new(3, 1)], false, [0, Bulge.Of(Math.PI / 2), 0]);
        var o = Ops.OffsetBent(l, -0.1)!;
        Assert.Equal(0, o.Pts[0].X, 9);
        Assert.Equal(-0.1, o.Pts[0].Y, 9);
        Assert.Equal(3.1, o.Pts[^1].X, 9);
        Assert.Equal(1, o.Pts[^1].Y, 9);
        // Inwards by more than an arc's radius: nothing.
        Assert.Throws<CommandException>(() => f.Run("drafting.offset", new JsonObject { ["id"] = id, ["distance"] = 1.5, ["side"] = J(1, 0.5) }));
        // Trim does not cut arc sides yet, and says so.
        var e = Assert.Throws<CommandException>(() => f.Run("drafting.trim", new JsonObject { ["id"] = id, ["at"] = J(1, 0) }));
        Assert.Contains("explode", e.Message);
    }

    [Fact]
    public void A_hatch_fills_the_curved_outline()
    {
        var f = F();
        var plan = Plan(f);
        f.Run("drafting.join", new JsonObject { ["ids"] = Ids(Draw(f, plan, Arch())) });
        // Inside the half circle, above the box's top: only the arc encloses it.
        var hid = (string)f.Run("drafting.hatch", new JsonObject { ["viewId"] = plan, ["at"] = J(1, 1.8), ["pattern"] = "SOLID" })!["id"]!;
        var loop = Assert.Single(Drafts.HatchLoops(f.Model.Get(hid)!));
        Assert.Equal(2 + Math.PI / 2, Math.Abs(Polygon2.SignedArea(loop)), 2);
    }

    [Fact]
    public void A_dxf_bulged_polyline_comes_in_as_one_polyline_and_its_arcs_go_out_as_arcs_that_join_back()
    {
        // An LWPOLYLINE written with a bulge, read back.
        var w = new DxfWriter { Units = 6 };
        w.Polyline([new(0, 0), new(2, 0), new(2, 1), new(0, 1)], w.Layer("0", "#000000", 0.25, null), true, bulges: [0, 0, 1, 0]);
        var doc = DxfReader.Read(Encoding.UTF8.GetString(w.Bytes("test")));
        var dp = Assert.IsType<DxfPolyline>(Assert.Single(doc.Entities));
        Assert.Equal(1, dp.Vertices[2].Bulge, 9);
        var shapes = DxfImport.PolylineShapes(dp);
        var p = Assert.IsType<Polyline>(Assert.Single(shapes));
        Assert.True(p.Closed);
        Assert.Equal(1, p.BulgeOf(2), 9);
        Assert.Equal(2 + Math.PI / 2, Geo.Area(p)!.Value, 9);

        // A view with the arch exported: its arc side written as an ARC; imported and joined, the same outline again.
        var f = F();
        var plan = Plan(f);
        f.Run("drafting.join", new JsonObject { ["ids"] = Ids(Draw(f, plan, Arch())) });
        var dxf = Encoding.UTF8.GetString(Views.Dxf(f.Session.Reader, f.Model.Get(plan)!));
        Assert.Contains("\nARC\n", dxf.Replace("\r", ""));
        var other = Plan(f);
        f.Run("drafting.importDxf", new JsonObject { ["viewId"] = other, ["name"] = "arch.dxf", ["data"] = Convert.ToBase64String(Encoding.UTF8.GetBytes(dxf)) });
        var imported = Drafts.On(f.Model, other).Select(e => e.Id).ToList();
        Assert.Contains(Shapes(f, other), s => s is Arc a && Math.Abs(a.R - 1) < 1e-6);
        f.Run("drafting.join", new JsonObject { ["ids"] = Ids(imported) });
        var again = Assert.IsType<Polyline>(Assert.Single(Shapes(f, other)));
        Assert.True(again.Closed);
        Assert.Equal(2 + Math.PI / 2, Geo.Area(again)!.Value, 6);
        Assert.Equal(1, again.Bulges!.Max(Math.Abs), 6);
    }
}
