using System.Text.Json.Nodes;
using Lapin.Architecture;
using Lapin.Drafting;
using Lapin.Geometry;
using Lapin.Ideation;
using Lapin.Model;
using Lapin.Platform;
using Lapin.Studio;
using Xunit;

namespace Lapin.Engine.Tests;

/// <summary>
/// A room's outline on the ideation board edited as Arcol's and Hypar's sketches are (decisions 4390–4399): rectangles by
/// default, a side pushed, a part of a side pushed into an L or a bump, a side split, a corner moved square, a side made an arc
/// (its area exact, shared arcs touching), a corner removed, a side's length typed; each one undo step, junk corners merged.
/// </summary>
public sealed class IdeationShapesTests
{
    static Fixture Project() => new(new ArchitectureModule(), new DraftingModule(), new StudioModule(), new IdeationModule());

    static string Board(Fixture f) => (string)f.Run("ideation.create", new JsonObject { ["name"] = "Shapes", ["storeyId"] = f.Storey })!["id"]!;

    static string Rect(Fixture f, string board, string name, double x, double y, double w, double d) =>
        (string)f.Run("ideation.addCell", new JsonObject { ["ideationId"] = board, ["name"] = name, ["rect"] = new JsonArray(x, y, w, d) })!["id"]!;

    static CellShapes.Outline Shape(Fixture f, string cell) => Ideations.Shape(f.Model.Get(cell)!);

    static bool Orthogonal(CellShapes.Outline o) =>
        Enumerable.Range(0, o.Count).All(i => { var d = o.B(i) - o.A(i); return Math.Abs(d.X) < 1e-9 || Math.Abs(d.Y) < 1e-9; });

    /// <summary>The side of a rectangle-like outline whose two ends have this y (the top), as an index.</summary>
    static int SideAt(CellShapes.Outline o, Func<Vec2, Vec2, bool> which) => Enumerable.Range(0, o.Count).Single(i => which(o.A(i), o.B(i)));

    [Fact]
    public void A_rectangle_4_by_3_is_12_square_metres_and_its_top_pushed_1_m_is_4_by_4()
    {
        var f = Project();
        var board = Board(f);
        var room = Rect(f, board, "Living", 0, 0, 4, 3);
        var o = Shape(f, room);
        Assert.Equal(4, o.Count);
        Assert.Equal(12.0, o.Area, 9);
        Assert.True(ArcOutline.SignedArea(o.Corners, o.Rises) > 0);

        var top = SideAt(o, (a, b) => Math.Abs(a.Y - 3) < 1e-9 && Math.Abs(b.Y - 3) < 1e-9);
        var r = f.Run("ideation.pushEdge", new JsonObject { ["id"] = room, ["edge"] = top, ["by"] = 1 })!;
        Assert.Equal(16.0, (double)r["area"]!, 9);
        var p = Shape(f, room);
        Assert.Equal(4, p.Count);
        Assert.True(Orthogonal(p));
        Assert.Equal(4.0, p.Corners.Max(c => c.Y), 9);

        // Pulled back in by the same: 12 again, one undo step each.
        f.Run("ideation.pushEdge", new JsonObject { ["id"] = room, ["edge"] = SideAt(p, (a, b) => a.Y > 3.9 && b.Y > 3.9), ["by"] = -2.5 });
        Assert.Equal(6.0, Shape(f, room).Area, 9);
        f.Session.Undo();
        Assert.Equal(16.0, Shape(f, room).Area, 9);
        f.Session.Undo();
        Assert.Equal(12.0, Shape(f, room).Area, 9);
    }

    [Fact]
    public void A_typed_push_of_1250_mm_makes_the_side_exactly_5250()
    {
        var f = Project();
        var board = Board(f);
        var room = Rect(f, board, "Living", 0, 0, 4, 3);
        var o = Shape(f, room);
        var right = SideAt(o, (a, b) => Math.Abs(a.X - 4) < 1e-9 && Math.Abs(b.X - 4) < 1e-9);
        f.Run("ideation.pushEdge", new JsonObject { ["id"] = room, ["edge"] = right, ["by"] = 1.25 });
        var p = Shape(f, room);
        Assert.Equal(5.25, p.Corners.Max(c => c.X) - p.Corners.Min(c => c.X), 12);

        // A temporary dimension typed: the bottom side made 6 m long, its far end moving, the room 6 × 3.
        var bottom = SideAt(p, (a, b) => Math.Abs(a.Y) < 1e-9 && Math.Abs(b.Y) < 1e-9);
        f.Run("ideation.setSideLength", new JsonObject { ["id"] = room, ["edge"] = bottom, ["length"] = 6 });
        var q = Shape(f, room);
        Assert.Equal(18.0, q.Area, 9);
        Assert.True(Orthogonal(q));
        f.Session.Undo();
        Assert.Equal(5.25 * 3, Shape(f, room).Area, 9);
    }

    [Fact]
    public void A_part_of_a_side_pushed_makes_an_L_or_a_bump_orthogonal_and_closed()
    {
        var f = Project();
        var board = Board(f);
        var room = Rect(f, board, "Living", 0, 0, 6, 4);
        var o = Shape(f, room);
        var top = SideAt(o, (a, b) => Math.Abs(a.Y - 4) < 1e-9 && Math.Abs(b.Y - 4) < 1e-9);
        // The top runs from (6, 4) to (0, 4): its middle 2 m (x 4 to 2) pushed 1 m out, a bump: 8 corners, 24 + 2.
        f.Run("ideation.pushEdge", new JsonObject { ["id"] = room, ["edge"] = top, ["by"] = 1, ["from"] = 2, ["to"] = 4 });
        var bump = Shape(f, room);
        Assert.Equal(8, bump.Count);
        Assert.True(Orthogonal(bump));
        Assert.Equal(26.0, bump.Area, 9);
        f.Session.Undo();

        // Its last 2 m (to the corner at x 0) pushed 1 m out: an L of 6 corners, 26 m² again.
        f.Run("ideation.pushEdge", new JsonObject { ["id"] = room, ["edge"] = top, ["by"] = 1, ["from"] = 4, ["to"] = 6 });
        var l = Shape(f, room);
        Assert.Equal(6, l.Count);
        Assert.True(Orthogonal(l));
        Assert.Equal(26.0, l.Area, 9);
        Assert.Contains(l.Corners, c => (c - new Vec2(0, 5)).Length < 1e-9);
        Assert.Contains(l.Corners, c => (c - new Vec2(2, 5)).Length < 1e-9);
        Assert.Contains(l.Corners, c => (c - new Vec2(2, 4)).Length < 1e-9);

        // Pushed in instead: a notch, 24 − 2.
        f.Session.Undo();
        f.Run("ideation.pushEdge", new JsonObject { ["id"] = room, ["edge"] = top, ["by"] = -1, ["from"] = 2, ["to"] = 4 });
        Assert.Equal(22.0, Shape(f, room).Area, 9);
        Assert.Equal(8, Shape(f, room).Count);
    }

    [Fact]
    public void A_split_side_keeps_its_corner_until_a_part_is_dragged_and_collinear_corners_merge_after()
    {
        var f = Project();
        var board = Board(f);
        var room = Rect(f, board, "Living", 0, 0, 6, 4);
        var o = Shape(f, room);
        var top = SideAt(o, (a, b) => Math.Abs(a.Y - 4) < 1e-9 && Math.Abs(b.Y - 4) < 1e-9);
        f.Run("ideation.splitEdge", new JsonObject { ["id"] = room, ["edge"] = top, ["at"] = 4 });
        var s = Shape(f, room);
        Assert.Equal(5, s.Count);
        Assert.Equal(24.0, s.Area, 9);
        // Another side pushed: the split stays.
        var right = SideAt(s, (a, b) => Math.Abs(a.X - 6) < 1e-9 && Math.Abs(b.X - 6) < 1e-9);
        f.Run("ideation.pushEdge", new JsonObject { ["id"] = room, ["edge"] = right, ["by"] = 1 });
        Assert.Equal(5, Shape(f, room).Count);
        // The part from the split to the corner at x 0 pushed: an L.
        var t = Shape(f, room);
        var part = SideAt(t, (a, b) => Math.Abs(a.X - 2) < 1e-9 && Math.Abs(b.X) < 1e-9 && Math.Abs(a.Y - 4) < 1e-9);
        f.Run("ideation.pushEdge", new JsonObject { ["id"] = room, ["edge"] = part, ["by"] = 1 });
        var l = Shape(f, room);
        Assert.Equal(6, l.Count);
        Assert.Equal(28.0 + 2, l.Area, 9);
        // Pushed back: the L's step is on one line again and merged away, a rectangle of 4 corners.
        var up = SideAt(l, (a, b) => Math.Abs(a.Y - 5) < 1e-9 && Math.Abs(b.Y - 5) < 1e-9);
        f.Run("ideation.pushEdge", new JsonObject { ["id"] = room, ["edge"] = up, ["by"] = -1 });
        var back = Shape(f, room);
        Assert.Equal(4, back.Count);
        Assert.Equal(28.0, back.Area, 9);

        // A corner removed: a 4 × 3 rectangle less a corner is a triangle of 6.
        var g = Project();
        var b2 = Board(g);
        var tri = Rect(g, b2, "T", 0, 0, 4, 3);
        g.Run("ideation.removeCorner", new JsonObject { ["id"] = tri, ["corner"] = 2 });
        Assert.Equal(3, Shape(g, tri).Count);
        Assert.Equal(6.0, Shape(g, tri).Area, 9);
        Assert.Throws<CommandException>(() => g.Run("ideation.removeCorner", new JsonObject { ["id"] = tri, ["corner"] = 0 }));
    }

    [Fact]
    public void A_square_corner_dragged_stays_square_and_moves_free_when_asked()
    {
        var f = Project();
        var board = Board(f);
        var room = Rect(f, board, "Living", 0, 0, 4, 3);
        var o = Shape(f, room);
        var k = o.Corners.FindIndex(c => (c - new Vec2(4, 3)).Length < 1e-9);
        f.Run("ideation.moveCorner", new JsonObject { ["id"] = room, ["corner"] = k, ["to"] = new JsonArray(5, 4) });
        var p = Shape(f, room);
        Assert.Equal(4, p.Count);
        Assert.True(Orthogonal(p));
        Assert.Equal(20.0, p.Area, 9);
        f.Session.Undo();
        f.Run("ideation.moveCorner", new JsonObject { ["id"] = room, ["corner"] = k, ["to"] = new JsonArray(5, 4), ["free"] = true });
        var q = Shape(f, room);
        Assert.False(Orthogonal(q));
        Assert.Equal(4, q.Count);
        Assert.Equal(Math.Abs(Polygon2.SignedArea([new(0, 0), new(4, 0), new(5, 4), new(0, 3)])), q.Area, 9);
    }

    [Fact]
    public void An_arc_side_of_sagitta_1_on_a_4_m_side_adds_its_circular_segment_exactly()
    {
        var f = Project();
        var board = Board(f);
        var room = Rect(f, board, "Living", 0, 0, 4, 3);
        var o = Shape(f, room);
        var bottom = SideAt(o, (a, b) => Math.Abs(a.Y) < 1e-9 && Math.Abs(b.Y) < 1e-9);
        f.Run("ideation.setArc", new JsonObject { ["id"] = room, ["edge"] = bottom, ["sagitta"] = 1 });
        // r = (c²/4 + s²) / 2s = 2.5; θ = 2 asin(c / 2r); segment = r²/2 (θ − sin θ).
        var (r, th) = (2.5, 2 * Math.Asin(2 / 2.5));
        var segment = r * r / 2 * (th - Math.Sin(th));
        var a = Shape(f, room);
        Assert.Equal(12 + segment, a.Area, 9);
        Assert.Equal(-1.0, a.Rises[bottom], 9);
        var read = f.Session.Query("ideation.read", new JsonObject { ["id"] = board })!["cells"]![0]!;
        Assert.Equal(Math.Round(12 + segment, 3), (double)read["area"]!, 9);
        // The arc bulges out: its chords go below y 0, to −1 at its middle.
        Assert.InRange(Ideations.Points(a).Min(p => p.Y), -1.0005, -0.998);
        // A half circle at most.
        Assert.Throws<CommandException>(() => f.Run("ideation.setArc", new JsonObject { ["id"] = room, ["edge"] = bottom, ["sagitta"] = 2.5 }));
        // Pushed whole, its sagitta kept; split, refused.
        f.Run("ideation.pushEdge", new JsonObject { ["id"] = room, ["edge"] = bottom, ["by"] = 1 });
        Assert.Equal(16 + segment, Shape(f, room).Area, 9);
        Assert.Throws<CommandException>(() => f.Run("ideation.splitEdge", new JsonObject { ["id"] = room, ["edge"] = bottom, ["at"] = 1 }));
        // Made straight again: no arcs kept.
        f.Run("ideation.setArc", new JsonObject { ["id"] = room, ["edge"] = bottom, ["sagitta"] = 0 });
        Assert.Null(f.Model.Get(room)!.Attrs["arcs"]);
        Assert.Equal(16.0, Shape(f, room).Area, 9);
    }

    [Fact]
    public void Two_rooms_sharing_the_same_arc_touch_along_it_and_do_not_overlap()
    {
        var f = Project();
        var board = Board(f);
        // A: 0..4 × 0..3, its top bulging 1 m up into B; B: 0..4 × 3..6, its bottom the same arc, bulging into it (inwards for B).
        var a = Rect(f, board, "A", 0, 0, 4, 3);
        var b = Rect(f, board, "B", 0, 3, 4, 3);
        var oa = Shape(f, a);
        f.Run("ideation.setArc", new JsonObject { ["id"] = a, ["edge"] = SideAt(oa, (p, q) => p.Y > 2.9 && q.Y > 2.9), ["sagitta"] = 1 });
        var ob = Shape(f, b);
        f.Run("ideation.setArc", new JsonObject { ["id"] = b, ["edge"] = SideAt(ob, (p, q) => p.Y < 3.1 && q.Y < 3.1), ["sagitta"] = -1 });
        var c = f.Session.Query("ideation.analyze", new JsonObject { ["id"] = board })!.AsObject();
        Assert.Empty(c["overlaps"]!.AsArray());
        var adj = Assert.Single(c["adjacencies"]!.AsArray())!;
        // They share the arc, its length r θ to the chords' millimetre.
        var (r, th) = (2.5, 2 * Math.Asin(2 / 2.5));
        Assert.Equal(r * th, (double)adj["sharedLength"]!, 2);
        Assert.All(c["partitions"]!.AsArray(), p => Assert.True((bool)p!["arc"]!));
        Assert.Equal(24.0, (double)c["totalArea"]!, 6);
        // The Shell's lines are straight: Build shell says so.
        var ex = Assert.Throws<CommandException>(() => f.Run("ideation.buildShell", new JsonObject { ["id"] = board }));
        Assert.Contains("arc side", ex.Message);
    }

    [Fact]
    public void Build_shell_takes_a_room_with_an_arc_on_its_outline()
    {
        var f = Project();
        var board = Board(f);
        var living = Rect(f, board, "Living", 0, 0, 6, 4);
        Rect(f, board, "Bedroom", 6, 0, 4, 4);
        var o = Shape(f, living);
        // The living room's west side, x 0, a bay bulging 1 m out.
        f.Run("ideation.setArc", new JsonObject { ["id"] = living, ["edge"] = SideAt(o, (p, q) => Math.Abs(p.X) < 1e-9 && Math.Abs(q.X) < 1e-9), ["sagitta"] = 1 });
        var r = f.Run("ideation.buildShell", new JsonObject { ["id"] = board })!.AsObject();
        Assert.NotNull((string?)r["shellId"]);
        var spaces = f.Model.OfClass(IfcClass.Space).ToList();
        Assert.Equal(new[] { "Bedroom", "Living" }, spaces.Select(s => s.Name).Order().ToArray());
        Assert.True(f.Model.OfClass(IfcClass.Wall).Count() >= 4);
        // The body reaches the arc's middle, a metre west of x 0.
        var shell = f.Model.Get((string)r["shellId"]!)!;
        var pts = shell.Attrs["source"]!["def"]!["bodies"]![0]!["points"]!.AsArray().Select(p => (double)p![0]!).ToList();
        Assert.InRange(pts.Min(), -1.0005, -0.998);
        // The arc in pieces the Shell's walls can take: none shorter than 0.6 m (the one rule's chords were a few centimetres).
        var body = shell.Attrs["source"]!["def"]!["bodies"]![0]!["points"]!.AsArray().Select(p => new Vec2((double)p![0]!, (double)p[1]!)).ToList();
        Assert.All(Enumerable.Range(0, body.Count), i => Assert.True((body[(i + 1) % body.Count] - body[i]).Length >= 0.6 - 1e-9));
        f.Session.Undo();
        Assert.Empty(f.Model.OfClass(IfcClass.Wall));
    }

    [Fact]
    public void A_board_saved_before_with_a_clockwise_polygon_reads_and_edits_unchanged()
    {
        var f = Project();
        var board = Board(f);
        // Clockwise, no arcs: as the board kept cells before.
        var cw = new JsonArray(new JsonArray(0, 0), new JsonArray(0, 3), new JsonArray(4, 3), new JsonArray(4, 0));
        var room = (string)f.Run("ideation.addCell", new JsonObject { ["ideationId"] = board, ["polygon"] = cw })!["id"]!;
        Assert.Null(f.Model.Get(room)!.Attrs["arcs"]);
        var read = f.Session.Query("ideation.read", new JsonObject { ["id"] = board })!["cells"]![0]!;
        Assert.Equal(12.0, (double)read["area"]!, 9);
        var o = Shape(f, room);
        Assert.True(ArcOutline.SignedArea(o.Corners, o.Rises) > 0);
        // Its sides counted anticlockwise from the first corner read: side 0 pushed 1 m adds its length.
        var len0 = (o.B(0) - o.A(0)).Length;
        f.Run("ideation.pushEdge", new JsonObject { ["id"] = room, ["edge"] = 0, ["by"] = 1 });
        Assert.Equal(12.0 + len0, Shape(f, room).Area, 9);
    }
}
