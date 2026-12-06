using System.Text.Json.Nodes;
using Lapin.Architecture;
using Lapin.Drafting;
using Lapin.Drawing.Import;
using Lapin.Geometry;
using Lapin.Platform;

namespace Lapin.Engine.Tests;

/// <summary>
/// A view on a sheet cropped to a polygon of its own (GitHub issue 90, in-app report #160, decision 1311): its box's nodes moved
/// and added on the sheet, the drawing staying where it was on the paper, lines, fills and texts cut to the polygon for the
/// screen, the PDF and the DXF alike; moved with its view, its box again when cropped to a box; one undo step each.
/// </summary>
public class ViewportShapeTests
{
    static Fixture F() => new(new ArchitectureModule(), new DraftingModule());

    static (Fixture F, string Plan, string Sheet, string Vp) House()
    {
        var f = F();
        foreach (var (a, b) in new[] { ((0.0, 0.0), (10.0, 0.0)), ((10.0, 0.0), (10.0, 8.0)), ((10.0, 8.0), (0.0, 8.0)), ((0.0, 8.0), (0.0, 0.0)) })
            f.Run("architecture.addWall", new JsonObject { ["storeyId"] = f.Storey, ["x1"] = a.Item1, ["y1"] = a.Item2, ["x2"] = b.Item1, ["y2"] = b.Item2 });
        var plan = (string)f.Run("view.create", new JsonObject { ["kind"] = "plan", ["storeyId"] = f.Storey, ["scale"] = 100, ["name"] = "Ground floor" })!["id"]!;
        f.Run("drafting.addText", new JsonObject { ["viewId"] = plan, ["at"] = new JsonArray(1, 1), ["text"] = "Lower left" });
        f.Run("drafting.addText", new JsonObject { ["viewId"] = plan, ["at"] = new JsonArray(9, 7), ["text"] = "Upper right" });
        var sheet = (string)f.Run("sheet.create", new JsonObject { ["name"] = "Plans", ["paper"] = "A1" })!["id"]!;
        var vp = (string)f.Run("sheet.addViewport", new JsonObject { ["id"] = sheet, ["viewId"] = plan, ["x"] = 300, ["y"] = 250 })!["viewportId"]!;
        return (f, plan, sheet, vp);
    }

    static JsonObject Drawing(Fixture f, string sheet) => (JsonObject)f.Session.Query("sheet.drawing", new JsonObject { ["id"] = sheet })!;
    static JsonObject Vp(Fixture f, string sheet, string id) => (JsonObject)Drawing(f, sheet)["viewports"]!.AsArray().First(v => (string?)v!["id"] == id)!;
    static double N(JsonNode? n) => (double)n!;
    static JsonArray P(double x, double y) => new(x, y);
    static List<string> Texts(JsonObject d, string vp) => d["pens"]!.AsArray().OfType<JsonObject>().Where(p => (string?)p["viewport"] == vp && p["texts"] != null)
        .SelectMany(p => p["texts"]!.AsArray()).Select(t => (string)t!["text"]!).ToList();
    static List<(Vec2 A, Vec2 B)> Segments(JsonObject d, string vp) => d["pens"]!.AsArray().OfType<JsonObject>().Where(p => (string?)p["viewport"] == vp && p["segments"] is JsonArray)
        .SelectMany(p =>
        {
            var a = p["segments"]!.AsArray().Select(v => (double)v!).ToArray();
            return Enumerable.Range(0, a.Length / 4).Select(i => (new Vec2(a[4 * i], a[4 * i + 1]), new Vec2(a[4 * i + 2], a[4 * i + 3])));
        }).ToList();

    /// <summary>The viewport's box with its upper right corner cut off as an L: (x0, y0)…(x1, y1) less the quarter round (x1, y0).</summary>
    static JsonArray L(JsonObject vp)
    {
        var (x0, y0, x1, y1) = (N(vp["x0"]), N(vp["y0"]), N(vp["x1"]), N(vp["y1"]));
        var (mx, my) = ((x0 + x1) / 2, (y0 + y1) / 2);
        return new JsonArray(P(x0, y0), P(mx, y0), P(mx, my), P(x1, my), P(x1, y1), P(x0, y1));
    }

    [Fact]
    public void A_concave_polygon_is_tiled_by_convex_pieces()
    {
        Vec2[] l = [new(0, 0), new(20, 0), new(20, 10), new(10, 10), new(10, 20), new(0, 20)];
        var pieces = ViewportShapes.ConvexPieces(l);
        Assert.InRange(pieces.Count, 2, 4);
        Assert.Equal(300, pieces.Sum(p => Polygon2.SignedArea(p)), 6);
        foreach (var p in pieces)
            for (var i = 0; i < p.Count; i++)
                Assert.True(Vec2.Cross(p[(i + 1) % p.Count] - p[i], p[(i + 2) % p.Count] - p[(i + 1) % p.Count]) >= -1e-9);
        Assert.Null(ViewportShapes.Problem(l));
        Assert.NotNull(ViewportShapes.Problem([new(0, 0), new(20, 20), new(20, 0), new(0, 20)]));
        Assert.NotNull(ViewportShapes.Problem([new(0, 0), new(20, 0)]));
    }

    [Fact]
    public void A_view_on_a_sheet_is_cropped_to_a_polygon_its_drawing_staying_where_it_was()
    {
        var (f, _, sheet, vp) = House();
        var before = Vp(f, sheet, vp);
        var seg0 = Segments(Drawing(f, sheet), vp);
        Assert.Contains("Upper right", Texts(Drawing(f, sheet), vp));
        var shape = L(before);
        f.Run("sheet.shapeViewport", new JsonObject { ["id"] = sheet, ["viewportId"] = vp, ["pts"] = shape });
        var d = Drawing(f, sheet);
        var after = (JsonObject)d["viewports"]!.AsArray().First(v => (string?)v!["id"] == vp)!;
        // Its box the box round the L, which is the box it had; the shape given back for the screen.
        Assert.Equal(N(before["x0"]), N(after["x0"]), 6);
        Assert.Equal(N(before["y1"]), N(after["y1"]), 6);
        Assert.Equal(6, after["shape"]!.AsArray().Count);
        // The upper right quarter is cut away: the text there gone, no line inside it, the lower left as it was.
        var texts = Texts(d, vp);
        Assert.Contains("Lower left", texts);
        Assert.DoesNotContain("Upper right", texts);
        var (mx, my) = ((N(before["x0"]) + N(before["x1"])) / 2, (N(before["y0"]) + N(before["y1"])) / 2);
        var segs = Segments(d, vp);
        Assert.NotEmpty(segs);
        Assert.DoesNotContain(segs, s => ((s.A + s.B) * 0.5) is var m && m.X > mx + 1e-6 && m.Y < my - 1e-6);
        // What stays is drawn where it was: every segment lies on one the box showed.
        Assert.All(segs, s => Assert.Contains(seg0, o => On(o, s.A) && On(o, s.B)));
        // Its PDF and DXF the same: the text cut away is in neither.
        var dxf = DxfReader.Read(Sheets.Dxf(f.Session.Reader, f.Model.Get(sheet)!));
        Assert.DoesNotContain(dxf.Entities.OfType<DxfText>(), t => t.Value.Contains("Upper right"));
        Assert.Contains(dxf.Entities.OfType<DxfText>(), t => t.Value.Contains("Lower left"));
        // One undo step: its box again.
        f.Session.Undo();
        Assert.Contains("Upper right", Texts(Drawing(f, sheet), vp));
        Assert.Null(Vp(f, sheet, vp)["shape"]);
    }

    static bool On((Vec2 A, Vec2 B) s, Vec2 p)
    {
        var d = s.B - s.A;
        if (d.Length < 1e-9) return (p - s.A).Length < 1e-3;
        return Math.Abs(Vec2.Cross(d, p - s.A)) / d.Length < 1e-3 && Vec2.Dot(p - s.A, d) > -1e-3 && Vec2.Dot(p - s.B, d) < 1e-3;
    }

    [Fact]
    public void Its_shape_moves_with_it_goes_when_cropped_to_a_box_and_a_crossing_one_is_refused()
    {
        var (f, _, sheet, vp) = House();
        var box = Vp(f, sheet, vp);
        f.Run("sheet.shapeViewport", new JsonObject { ["id"] = sheet, ["viewportId"] = vp, ["pts"] = L(box) });
        var shaped = Vp(f, sheet, vp);
        var first = shaped["shape"]!.AsArray()[0]!.AsArray();
        f.Run("sheet.updateViewport", new JsonObject { ["id"] = sheet, ["viewportId"] = vp, ["x"] = N(shaped["x0"]) / 2 + N(shaped["x1"]) / 2 + 20 });
        var moved = Vp(f, sheet, vp)["shape"]!.AsArray()[0]!.AsArray();
        Assert.Equal(N(first[0]) + 20, N(moved[0]), 6);
        Assert.Equal(N(first[1]), N(moved[1]), 6);
        // Crossing sides are refused, and nothing changes.
        var (x0, y0) = (N(box["x0"]), N(box["y0"]));
        Assert.Throws<CommandException>(() => f.Run("sheet.shapeViewport", new JsonObject
        {
            ["id"] = sheet, ["viewportId"] = vp, ["pts"] = new JsonArray(P(x0, y0), P(x0 + 50, y0 + 50), P(x0 + 50, y0), P(x0, y0 + 50)),
        }));
        Assert.NotNull(Vp(f, sheet, vp)["shape"]);
        // Cropped to a box: its shape goes.
        var now = Vp(f, sheet, vp);
        f.Run("sheet.cropViewport", new JsonObject { ["id"] = sheet, ["viewportId"] = vp, ["x0"] = N(now["x0"]), ["y0"] = N(now["y0"]), ["x1"] = N(now["x1"]) - 5, ["y1"] = N(now["y1"]) });
        Assert.Null(Vp(f, sheet, vp)["shape"]);
        // Given a shape and taken off again with pts null: its box round the shape it had.
        f.Run("sheet.shapeViewport", new JsonObject { ["id"] = sheet, ["viewportId"] = vp, ["pts"] = L(Vp(f, sheet, vp)) });
        f.Run("sheet.shapeViewport", new JsonObject { ["id"] = sheet, ["viewportId"] = vp, ["pts"] = null });
        Assert.Null(Vp(f, sheet, vp)["shape"]);
        Assert.Contains("Upper right", Texts(Drawing(f, sheet), vp));
    }

    [Fact]
    public void A_shaped_view_is_still_placed_again_at_another_scale()
    {
        var (f, plan, sheet, vp) = House();
        f.Run("sheet.shapeViewport", new JsonObject { ["id"] = sheet, ["viewportId"] = vp, ["pts"] = L(Vp(f, sheet, vp)) });
        var r = f.Run("sheet.placeAtScale", new JsonObject { ["id"] = sheet, ["viewportId"] = vp, ["scale"] = 50 })!;
        var copy = Vp(f, sheet, (string)r["viewportId"]!);
        Assert.Equal(50, N(copy["scale"]));
        // The copy is a box (the part to show is a rectangle); the original keeps its shape.
        Assert.Null(copy["shape"]);
        Assert.NotNull(Vp(f, sheet, vp)["shape"]);
        Assert.Equal(100, f.Model.Get(plan)!.Num("scale"));
    }
}
