using System.Text;
using System.Text.Json.Nodes;
using Lapin.Architecture;
using Lapin.Drafting;
using Lapin.Drafting.Cad;
using Lapin.Geometry;
using Lapin.Model;
using Lapin.Platform;
using Lapin.Studio;

namespace Lapin.Engine.Tests;

/// <summary>
/// Polylines with arc sides, stage 3 (forum topic 344, decision 998): FILLET's and CHAMFER's Polyline option (every corner at
/// once, corners too short skipped and counted), chamfer along arc sides, the DXF summary saying what $INSUNITS says, converters
/// making arcs of arc sides (curved walls, floors, rooms, railings, curtain walls), and sketch constraints on arc sides.
/// </summary>
public class PolylineArcStage3Tests
{
    static Fixture F() => new(new ArchitectureModule(), new DraftingModule(), new StudioModule());
    static JsonArray J(double x, double y) => [x, y];
    static JsonObject Pl(bool closed, double[] bulges, params (double X, double Y)[] pts) => new Polyline(pts.Select(p => new Vec2(p.X, p.Y)).ToList(), closed, bulges).ToJson();
    static string Plan(Fixture f) => (string)f.Run("view.create", new JsonObject { ["kind"] = "plan", ["storeyId"] = f.Storey })!["id"]!;
    static string Draw(Fixture f, string view, JsonObject shape) =>
        (string)f.Run("drafting.draw", new JsonObject { ["viewId"] = view, ["shapes"] = new JsonArray(shape) })!["ids"]![0]!;
    static Shape Of(Fixture f, string id) => Drafts.ShapeOf(f.Model.Get(id)!)!;
    static void Near(Vec2 want, Vec2 got, double tol = 1e-9) => Assert.True((want - got).Length < tol, $"expected {want}, got {got}");
    static JsonObject Convert(string view, string id, string converter, JsonObject? options = null) =>
        new() { ["viewId"] = view, ["ids"] = new JsonArray(id), ["converter"] = converter, ["options"] = options ?? [] };

    static JsonObject Square() => Pl(true, [0, 0, 0, 0], (0, 0), (2, 0), (2, 2), (0, 2));

    [Fact]
    public void Fillet_polyline_rounds_every_corner_at_once_in_one_undo_step()
    {
        var f = F();
        var plan = Plan(f);
        var id = Draw(f, plan, Square());
        var r = (JsonObject)f.Run("drafting.fillet", new JsonObject { ["a"] = id, ["polyline"] = true, ["radius"] = 0.5 })!;
        Assert.Equal(4, (int)r["filleted"]!);
        Assert.Equal(0, (int)r["skipped"]!);
        var p = Assert.IsType<Polyline>(Of(f, id));
        Assert.True(p.Closed);
        Assert.Equal(8, p.Pts.Count);
        // Each corner loses 0.25 − π/16: area 4 − 1 + π/4; length 4 straight sides of 1 and a whole circle of r 0.5.
        Assert.Equal(3 + Math.PI / 4, Geo.Area(p)!.Value, 9);
        Assert.Equal(4 + Math.PI, Geo.Length(p), 9);
        Assert.Equal(4, p.Bulges!.Count(b => Math.Abs(b - Bulge.Of(Math.PI / 2)) < 1e-9));
        // Again: every corner is already round, so nothing is left to fillet.
        var e = Assert.Throws<CommandException>(() => f.Run("drafting.fillet", new JsonObject { ["a"] = id, ["polyline"] = true, ["radius"] = 0.5 }));
        Assert.Contains("no corner", e.Message);
        f.Session.Undo();
        Assert.Equal(4, Assert.IsType<Polyline>(Of(f, id)).Pts.Count);
    }

    [Fact]
    public void Fillet_polyline_skips_corners_too_short_for_the_radius_and_says_how_many()
    {
        var f = F();
        var plan = Plan(f);
        // A step: the middle side 0.8 long; the first corner takes 0.5 of it, the second would need 0.5 more.
        var id = Draw(f, plan, Pl(false, [0, 0, 0], (0, 0), (4, 0), (4, 0.8), (8, 0.8)));
        var r = (JsonObject)f.Run("drafting.fillet", new JsonObject { ["a"] = id, ["polyline"] = true, ["radius"] = 0.5 })!;
        Assert.Equal(1, (int)r["filleted"]!);
        Assert.Equal(1, (int)r["skipped"]!);
        var p = Assert.IsType<Polyline>(Of(f, id));
        Assert.Equal(5, p.Pts.Count);
        Near(new Vec2(3.5, 0), p.Pts[1]);
        Near(new Vec2(4, 0.5), p.Pts[2]);
        Near(new Vec2(4, 0.8), p.Pts[3]);
        // Every corner too short: refused, with how many.
        var tiny = Draw(f, plan, Pl(false, [0, 0, 0], (0, 0), (0.3, 0), (0.3, 0.3), (0.6, 0.3)));
        var e = Assert.Throws<CommandException>(() => f.Run("drafting.fillet", new JsonObject { ["a"] = tiny, ["polyline"] = true, ["radius"] = 1 }));
        Assert.Contains("2 are too short", e.Message);
    }

    [Fact]
    public void Chamfer_polyline_cuts_every_corner_and_keeps_arc_sides_on_their_circles()
    {
        var f = F();
        var plan = Plan(f);
        var id = Draw(f, plan, Square());
        var r = (JsonObject)f.Run("drafting.chamfer", new JsonObject { ["a"] = id, ["polyline"] = true, ["d1"] = 0.5, ["d2"] = 0.5 })!;
        Assert.Equal(4, (int)r["chamfered"]!);
        var p = Assert.IsType<Polyline>(Of(f, id));
        Assert.False(p.HasArcs);
        Assert.Equal(8, p.Pts.Count);
        Assert.Equal(3.5, Geo.Area(p)!.Value, 9);

        // The square with its bottom bent out (bulge 0.5: about (1, 0.75), r 1.25), its corners on the arc cut 0.5 along the arc.
        var bent = Draw(f, plan, Pl(true, [0.5, 0, 0, 0], (0, 0), (2, 0), (2, 2), (0, 2)));
        f.Run("drafting.chamfer", new JsonObject { ["a"] = bent, ["polyline"] = true, ["d1"] = 0.5 });
        var b = Assert.IsType<Polyline>(Of(f, bent));
        Assert.Equal(8, b.Pts.Count);
        var arcIndex = Enumerable.Range(0, b.Pts.Count).Single(i => Math.Abs(b.BulgeOf(i)) > 1e-9);
        var (c, rad, _, _) = Bulge.Arc(b.Pts[arcIndex], b.Pts[(arcIndex + 1) % b.Pts.Count], b.BulgeOf(arcIndex));
        Near(new Vec2(1, 0.75), c, 1e-8);
        Assert.Equal(1.25, rad, 8);
        Assert.Equal(1.25 * 4 * Math.Atan(0.5) - 1, Bulge.Length(b.Pts[arcIndex], b.Pts[(arcIndex + 1) % b.Pts.Count], b.BulgeOf(arcIndex)), 7);
    }

    [Fact]
    public void Chamfer_of_two_sides_of_one_polyline_measures_along_an_arc_side()
    {
        var f = F();
        var plan = Plan(f);
        // From (5, 2) left to (1, 2), then a half circle about (0, 2) over the top to (−1, 2).
        var id = Draw(f, plan, Pl(false, [0, 1], (5, 2), (1, 2), (-1, 2)));
        f.Run("drafting.chamfer", new JsonObject { ["a"] = id, ["atA"] = J(3, 2), ["b"] = id, ["atB"] = J(0, 3), ["d1"] = 0.5, ["d2"] = 0.5 });
        var p = Assert.IsType<Polyline>(Of(f, id));
        Assert.Equal(4, p.Pts.Count);
        Near(new Vec2(1.5, 2), p.Pts[1]);
        // 0.5 along the arc from (1, 2): 0.5 rad round its circle.
        Near(new Vec2(Math.Cos(0.5), 2 + Math.Sin(0.5)), p.Pts[2]);
        Assert.Equal(0, p.BulgeOf(1), 12);
        Assert.Equal(Bulge.Of(Math.PI - 0.5), p.BulgeOf(2), 9);
        // Too long for the arc: refused.
        f.Session.Undo();
        var e = Assert.Throws<CommandException>(() => f.Run("drafting.chamfer", new JsonObject { ["a"] = id, ["atA"] = J(3, 2), ["b"] = id, ["atB"] = J(0, 3), ["d1"] = 0.5, ["d2"] = 4 }));
        Assert.Contains("too short", e.Message);
    }

    [Fact]
    public void The_dxf_summary_says_what_insunits_says_or_that_the_file_is_unitless()
    {
        var f = F();
        var plan = Plan(f);
        static string Dxf(int insunits) => string.Join("\n", "0", "SECTION", "2", "HEADER", "9", "$INSUNITS", "70", insunits.ToString(), "0", "ENDSEC",
            "0", "SECTION", "2", "ENTITIES", "0", "LINE", "8", "0", "10", "0", "20", "0", "11", "5000", "21", "0", "0", "ENDSEC", "0", "EOF");
        JsonObject Units(int code) => (JsonObject)f.Session.Query("drafting.dxfInfo", new JsonObject
        {
            ["viewId"] = plan, ["name"] = "u.dxf", ["data"] = System.Convert.ToBase64String(Encoding.UTF8.GetBytes(Dxf(code))),
        })!["units"]!;
        var mm = Units(4);
        Assert.Equal("mm", (string?)mm["declared"]);
        Assert.Equal(4, (int)mm["insunits"]!);
        Assert.False((bool)mm["guessed"]!);
        var none = Units(0);
        Assert.Null(none["declared"]);
        Assert.Equal(0, (int)none["insunits"]!);
        Assert.True((bool)none["guessed"]!);
        Assert.Equal("mm", (string?)none["name"]);
    }

    [Fact]
    public void Walls_along_a_polyline_with_an_arc_side_are_curved_where_it_bends()
    {
        var f = F();
        var plan = Plan(f);
        // (0, 0) → (4, 0), then a half circle about (4, 2), bulging out to (6, 2), to (4, 4).
        var id = Draw(f, plan, Pl(false, [0, 1, 0], (0, 0), (4, 0), (4, 4)));
        var r = f.Run("drafting.convert", Convert(plan, id, "walls"))!;
        var walls = f.Model.OfClass(IfcClass.Wall).ToList();
        // One straight wall, the half circle in two quarter walls.
        Assert.Equal(3, walls.Count);
        var curved = walls.Where(w => PathCurve.Of(w).IsArc).ToList();
        Assert.Equal(2, curved.Count);
        // About the arc's centre (the wall type's axis a little off the line), bending anticlockwise: each rise to the right of its chord.
        var rc = (Walls.Start(curved[0]) - new Vec2(4, 2)).Length;
        Assert.Equal(2, rc, 1);
        foreach (var w in curved)
        {
            Assert.Equal(rc, (Walls.Start(w) - new Vec2(4, 2)).Length, 6);
            Assert.Equal(rc, (Walls.End(w) - new Vec2(4, 2)).Length, 6);
            Assert.Equal(-rc * (1 - Math.Cos(Math.PI / 4)), Json.Number(w.Attrs[PathCurve.Key])!.Value, 6);
        }
        f.Session.Undo();
        // Laid left of the line: the arc's walls about the same centre, nearer it.
        f.Run("drafting.convert", Convert(plan, id, "walls", new JsonObject { ["justify"] = "left" }));
        var arcs = f.Model.OfClass(IfcClass.Wall).Where(w => PathCurve.Of(w).IsArc).ToList();
        Assert.Equal(2, arcs.Count);
        var radius = (Walls.Start(arcs[0]) - new Vec2(4, 2)).Length;
        Assert.True(radius < rc - 0.01);
        foreach (var w in arcs) Assert.Equal(radius, (Walls.End(w) - new Vec2(4, 2)).Length, 6);
        // The straight wall meets the first arc wall where it starts.
        var straight = f.Model.OfClass(IfcClass.Wall).Single(w => !PathCurve.Of(w).IsArc);
        Assert.Equal(4, Walls.End(straight).X, 6);
    }

    [Fact]
    public void A_floor_a_room_and_a_railing_from_a_polyline_with_an_arc_side_keep_the_arc()
    {
        var f = F();
        var plan = Plan(f);
        // A 2 × 2 square, its bottom bent out by a half circle: area 4 + π/2.
        var shape = Pl(true, [1, 0, 0, 0], (0, 0), (2, 0), (2, 2), (0, 2));
        var floor = Draw(f, plan, (JsonObject)shape.DeepClone());
        f.Run("drafting.convert", Convert(plan, floor, "floor"));
        var slab = f.Model.OfClass(IfcClass.Slab).Single();
        Assert.Equal(4 + Math.PI / 2, Slabs.Area(slab), 6);
        Assert.Equal(-1, Json.Number(slab.Attrs[ArcOutline.Key]![0])!.Value, 9);

        var room = Draw(f, plan, (JsonObject)shape.DeepClone());
        f.Run("drafting.convert", Convert(plan, room, "room"));
        var made = f.Model.OfClass(Rooms.Class).Single();
        Assert.Equal(-1, Json.Number(made.Attrs[ArcOutline.Key]![0])!.Value, 9);

        var rail = Draw(f, plan, Pl(false, [0, 1, 0], (0, 5), (4, 5), (4, 9)));
        var made2 = (JsonObject)f.Run("drafting.convert", Convert(plan, rail, "railing"))!;
        var railing = f.Model.Get((string)made2["ids"]![0]!)!;
        Assert.Contains("\"arcs\"", railing.Attrs.ToJsonString());
    }

    [Fact]
    public void Curtain_walls_along_an_arc_side_past_a_half_turn_split_it_in_two()
    {
        var walls = Lapin.Architecture.LineworkConverters.CurtainPath(new LineworkShape("x", "polyline", [], [new(0, 0), new(2, 0)], false, null)
        {
            ArcCorners = [new(0, 0), new(2, 0)],
            // Three quarters of a circle of radius √2 about (1, 1)... rise to the left: more than half the chord.
            ArcRises = [1 + Math.Sqrt(2), 0],
        });
        Assert.Equal(3, walls.Points.Count);
        Assert.Equal(2, walls.Rises.Count);
        Near(new Vec2(1, 1 + Math.Sqrt(2)), walls.Points[1], 1e-9);
        // Each half on the same circle: its ends √2 from (1, 1).
        Assert.All(walls.Points, q => Assert.Equal(Math.Sqrt(2), (q - new Vec2(1, 1)).Length, 9));
    }

    [Fact]
    public void Sketch_constraints_hold_on_a_polylines_arc_side()
    {
        var f = F();
        var plan = Plan(f);
        // (5, 2) → (1, 2), then a half circle about (0, 2), r 1, to (−1, 2).
        var id = Draw(f, plan, Pl(false, [0, 1], (5, 2), (1, 2), (-1, 2)));
        JsonObject R(string part) => new() { ["shape"] = id, ["part"] = part };
        var radius = new JsonObject { ["kind"] = "radius", ["value"] = 1.5, ["refs"] = new JsonArray(R("edge:1")) };
        f.Run("studio.addConstraint", radius);
        var p = Assert.IsType<Polyline>(Of(f, id));
        var (_, r, _, sweep) = Bulge.Arc(p.Pts[1], p.Pts[2], p.BulgeOf(1));
        Assert.Equal(1.5, r, 6);
        Assert.True(sweep > 0);
        // What it measures: the arc side's radius.
        var listed = f.Session.Query("studio.constraints", new JsonObject { ["viewId"] = plan })!["constraints"]!.AsArray();
        Assert.Equal(1.5, Json.Number(listed[0]!["measured"])!.Value, 6);
        // Tangent to the straight side before it: the arc leaves (1, 2) square to y = 2, its centre on x = vertex 1's.
        f.Run("studio.addConstraint", new JsonObject { ["kind"] = "tangent", ["refs"] = new JsonArray(R("edge:0"), R("edge:1")) });
        p = Assert.IsType<Polyline>(Of(f, id));
        var (c, r2, _, _) = Bulge.Arc(p.Pts[1], p.Pts[2], p.BulgeOf(1));
        Assert.Equal(1.5, r2, 6);
        // The line touches the circle at their shared vertex: the radius there square to the line.
        Assert.Equal(0, Vec2.Dot(c - p.Pts[1], (p.Pts[1] - p.Pts[0]).Normalized()), 4);
        // A radius on a straight side is refused.
        Assert.Throws<CommandException>(() => f.Run("studio.addConstraint", new JsonObject { ["kind"] = "radius", ["value"] = 1, ["refs"] = new JsonArray(R("edge:0")) }));
    }
}
