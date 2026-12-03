using System.Text.Json.Nodes;
using Lapin.Architecture;
using Lapin.Drafting;
using Lapin.Drafting.Cad;
using Lapin.Drawing;
using Lapin.Drawing.Import;
using Lapin.Drawing.Views;
using Lapin.Geometry;
using Lapin.Model;
using Lapin.Platform;

namespace Lapin.Engine.Tests;

/// <summary>
/// Where a hatch starts, and a closed shape that carries its own (in-app reports #221 and #216, decisions 1053–1054).
/// <list type="bullet">
/// <item>An element's <c>hatchOrigin</c> starts its cut hatch in a plan when the hatch lies from the view's origin (it did only
/// along the axis before): at [0, 0] on a wall from the view's origin the hatch is as without one.</item>
/// <item>A drafted hatch moved, turned or mirrored takes its pattern with it: its origin (the view's 0,0 when it had none) and angle.</item>
/// <item>A closed polyline (arc sides too), rectangle, circle or whole ellipse carries <c>infill</c>, a hatch's fields laid inside
/// it: one object, its outline's edits reshape the fill; exploded, its pieces hold none.</item>
/// <item>DXF writes a drafted hatch, and a filled shape's fill, as one HATCH (its boundary with its bulges, its pattern's lines),
/// the shape itself as an LWPOLYLINE, and no stroke of the pattern as a LINE.</item>
/// </list>
/// </summary>
public sealed class HatchOffsetAndInfillTests
{
    static Fixture F() => new(new ArchitectureModule(), new DraftingModule());
    static JsonArray J(double x, double y) => [x, y];
    static string Plan(Fixture f) => (string)f.Run("view.create", new JsonObject { ["kind"] = "plan", ["storeyId"] = f.Storey })!["id"]!;

    static string Square(Fixture f, string plan, double x0 = 0, double y0 = 0, double size = 2) =>
        (string)f.Run("drafting.draw", new JsonObject
        {
            ["viewId"] = plan,
            ["shape"] = new JsonObject { ["type"] = "polyline", ["pts"] = new JsonArray(J(x0, y0), J(x0 + size, y0), J(x0 + size, y0 + size), J(x0, y0 + size)), ["closed"] = true },
        })!["ids"]![0]!;

    /// <summary>The hatch strokes a view draws (its drafting's thin hatch pen), by the mark of <paramref name="id"/>.</summary>
    static List<(Vec2 A, Vec2 B)> Strokes(Fixture f, string plan, string id) =>
        Views.Render(f.Session.Reader, Views.Find(f.Model, plan)!).Marks.Where(m => m.Owner == id)
            .SelectMany(m => m.Lines).Where(l => Math.Abs(l.Width - Pens.Default.Hatch) < 1e-12).Select(l => (l.A, l.B)).ToList();

    static bool SameSegments(IReadOnlyList<(Vec2 A, Vec2 B)> a, IReadOnlyList<(Vec2 A, Vec2 B)> b, double tol = 1e-6)
    {
        if (a.Count != b.Count) return false;
        bool Match((Vec2 A, Vec2 B) s, (Vec2 A, Vec2 B) t) =>
            (s.A - t.A).Length < tol && (s.B - t.B).Length < tol || (s.A - t.B).Length < tol && (s.B - t.A).Length < tol;
        return a.All(s => b.Any(t => Match(s, t)));
    }

    // ------------------------------------------------------------ #221: an element's origin in a plan

    /// <summary>The 45° lines' offsets (y − x of a point on each) of the cut hatch in a plan.</summary>
    static List<double> Offsets(Fixture f, string plan) =>
        Views.Render(f.Session.Reader, Views.Find(f.Model, plan)!).Pens.Where(p => p.Layer == PenLayer.Hatch).SelectMany(p => p.Segments)
            .Where(s => (s.B - s.A).Length > 1e-4).Select(s => s.A.Y - s.A.X).ToList();

    static bool OnGrid(IEnumerable<double> cs, double from, double period) =>
        cs.All(c => { var k = (c - from) / period; return Math.Abs(k - Math.Round(k)) < 1e-6; });

    [Fact]
    public void A_walls_hatch_origin_starts_its_cut_hatch_in_a_plan_where_the_hatch_lies_from_the_views_origin()
    {
        var f = F();
        var type = f.Type("Brick 25", ("Solid brick", 0.25, true));
        var wall = f.Wall(0, 0, 6, 0, type);
        var brick = f.Model.OfClass(IfcClass.Material).Single(x => x.Name == "Solid brick");
        f.Run("material.update", new JsonObject { ["id"] = brick.Id, ["section"] = new JsonObject { ["hatch"] = "LINES45", ["hatchAlign"] = "view", ["hatchScale"] = 1 } });
        var plan = Plan(f);
        var before = Offsets(f, plan);
        Assert.True(before.Count > 4);
        // 45° lines 3 mm apart on paper at 1:100: 0.3 m across, 0.3·√2 between their offsets.
        var period = 0.3 * Math.Sqrt(2);
        Assert.True(OnGrid(before, 0, period));
        // At the axis's start, which is the view's origin: as without one.
        f.Run("element.setHatchOrigin", new JsonObject { ["id"] = wall, ["origin"] = J(0, 0) });
        Assert.True(OnGrid(Offsets(f, plan), 0, period));
        // 0.1 along the axis and 0.05 across it (to its left): the lines go through (0.1, 0.05).
        f.Run("element.setHatchOrigin", new JsonObject { ["id"] = wall, ["origin"] = J(0.1, 0.05) });
        var moved = Offsets(f, plan);
        Assert.True(OnGrid(moved, 0.05 - 0.1, period));
        Assert.False(OnGrid(moved, 0, period));
        // Cleared: as before.
        f.Run("element.setHatchOrigin", new JsonObject { ["id"] = wall, ["origin"] = null });
        Assert.True(OnGrid(Offsets(f, plan), 0, period));
    }

    // ------------------------------------------------------------ #221: a drafted hatch's origin follows it

    [Fact]
    public void A_drafted_hatch_moved_or_turned_takes_its_pattern_with_it()
    {
        var f = F();
        var plan = Plan(f);
        Square(f, plan, 0.13, 0.07, 2);
        var h = (string)f.Run("drafting.hatch", new JsonObject { ["viewId"] = plan, ["at"] = J(1, 1), ["pattern"] = "LINES45" })!["id"]!;
        var before = Strokes(f, plan, h);
        Assert.NotEmpty(before);
        f.Run("drafting.transform", new JsonObject { ["ids"] = new JsonArray(h), ["op"] = "move", ["by"] = J(0.31, 0.17) });
        var o = Args.TryPoint(f.Model.Get(h)!.Attrs["hatch"]!["origin"])!.Value;
        Assert.Equal(0.31, o.X, 9);
        Assert.Equal(0.17, o.Y, 9);
        // The strokes are the old ones moved: the pattern did not slide inside its outline.
        Assert.True(SameSegments(Strokes(f, plan, h), [.. before.Select(s => (s.A + new Vec2(0.31, 0.17), s.B + new Vec2(0.31, 0.17)))]));
        // Turned 30° about a point: its angle turns too, and the strokes are the moved ones turned.
        var moved = Strokes(f, plan, h);
        var c = new Vec2(1, 0.5);
        f.Run("drafting.transform", new JsonObject { ["ids"] = new JsonArray(h), ["op"] = "rotate", ["center"] = J(c.X, c.Y), ["angle"] = 30 });
        Assert.Equal(30, (double)f.Model.Get(h)!.Attrs["hatch"]!["angle"]!, 9);
        Vec2 Turn(Vec2 p) { var (s, k) = (Math.Sin(Math.PI / 6), Math.Cos(Math.PI / 6)); var d = p - c; return c + new Vec2(d.X * k - d.Y * s, d.X * s + d.Y * k); }
        Assert.True(SameSegments(Strokes(f, plan, h), [.. moved.Select(s => (Turn(s.A), Turn(s.B)))]));
        // Its origin typed: one undo step.
        var turned = Args.TryPoint(f.Model.Get(h)!.Attrs["hatch"]!["origin"])!.Value;
        Assert.Equal(Turn(new Vec2(0.31, 0.17)).X, turned.X, 9);
        f.Run("drafting.updateDraft", new JsonObject { ["ids"] = new JsonArray(h), ["hatch"] = new JsonObject { ["origin"] = J(0.5, 0.5) } });
        Assert.Equal(0.5, (double)f.Model.Get(h)!.Attrs["hatch"]!["origin"]![0]!, 9);
        f.Session.Undo();
        Assert.Equal(turned.X, Args.TryPoint(f.Model.Get(h)!.Attrs["hatch"]!["origin"])!.Value.X, 9);
    }

    // ------------------------------------------------------------ #216: a closed shape's own fill

    [Fact]
    public void A_closed_shape_carries_its_own_fill_which_follows_its_outline_and_explodes_away()
    {
        var f = F();
        var plan = Plan(f);
        var sq = Square(f, plan);
        f.Run("drafting.updateDraft", new JsonObject { ["ids"] = new JsonArray(sq), ["infill"] = new JsonObject { ["pattern"] = "lines45" } });
        var infill = (JsonObject)f.Model.Get(sq)!.Attrs[Drafts.InfillKey]!;
        Assert.Equal("LINES45", (string?)infill["pattern"]);
        var strokes = Strokes(f, plan, sq);
        Assert.NotEmpty(strokes);
        Assert.All(strokes, s => Assert.True(s.A.X >= -1e-9 && s.A.X <= 2 + 1e-9 && s.B.Y <= 2 + 1e-9));
        // A grip moves a corner: the fill fills the new outline, still one object.
        f.Run("drafting.updateDraft", new JsonObject
        {
            ["id"] = sq,
            ["shape"] = new JsonObject { ["type"] = "polyline", ["pts"] = new JsonArray(J(0, 0), J(4, 0), J(4, 2), J(0, 2)), ["closed"] = true },
        });
        var wider = Strokes(f, plan, sq);
        Assert.Contains(wider, s => s.A.X > 2.5 || s.B.X > 2.5);
        Assert.Single(f.Model.OfClass(IfcClass.Annotation), e => e.PredefinedType == Drafts.Predefined);
        // Solid, then off again.
        f.Run("drafting.updateDraft", new JsonObject { ["ids"] = new JsonArray(sq), ["infill"] = new JsonObject { ["pattern"] = "SOLID" } });
        Assert.Empty(Strokes(f, plan, sq));
        Assert.Contains(Views.Render(f.Session.Reader, Views.Find(f.Model, plan)!).Marks, m => m.Owner == sq && m.Fills.Count == 1);
        f.Run("drafting.updateDraft", new JsonObject { ["ids"] = new JsonArray(sq), ["infill"] = null });
        Assert.Null(f.Model.Get(sq)!.Attrs[Drafts.InfillKey]);
        // An open shape takes none.
        var line = (string)f.Run("drafting.draw", new JsonObject { ["viewId"] = plan, ["shape"] = new JsonObject { ["type"] = "line", ["a"] = J(0, 5), ["b"] = J(3, 5) } })!["ids"]![0]!;
        Assert.Throws<CommandException>(() => f.Run("drafting.updateDraft", new JsonObject { ["ids"] = new JsonArray(line), ["infill"] = new JsonObject { ["pattern"] = "SOLID" } }));
        // Exploded, its sides hold no fill.
        f.Run("drafting.updateDraft", new JsonObject { ["ids"] = new JsonArray(sq), ["infill"] = new JsonObject { ["pattern"] = "LINES45" } });
        f.Run("drafting.explode", new JsonObject { ["ids"] = new JsonArray(sq) });
        Assert.All(f.Model.OfClass(IfcClass.Annotation).Where(e => e.PredefinedType == Drafts.Predefined), e => Assert.Null(e.Attrs[Drafts.InfillKey]));
    }

    [Fact]
    public void A_filled_shape_moved_keeps_its_pattern_in_place_inside_it()
    {
        var f = F();
        var plan = Plan(f);
        var sq = Square(f, plan, 0.11, 0.03, 2);
        f.Run("drafting.updateDraft", new JsonObject { ["ids"] = new JsonArray(sq), ["infill"] = new JsonObject { ["pattern"] = "LINES45" } });
        var before = Strokes(f, plan, sq);
        f.Run("drafting.transform", new JsonObject { ["ids"] = new JsonArray(sq), ["op"] = "move", ["by"] = J(0.4, -0.23) });
        Assert.True(SameSegments(Strokes(f, plan, sq), [.. before.Select(s => (s.A + new Vec2(0.4, -0.23), s.B + new Vec2(0.4, -0.23)))]));
    }

    // ------------------------------------------------------------ #216: DXF

    [Fact]
    public void Dxf_writes_a_filled_polyline_as_an_lwpolyline_and_a_hatch_and_no_lines()
    {
        var f = F();
        var plan = Plan(f);
        // A 2 × 2 square whose bottom bends out by bulge 1 (a half circle below).
        var id = (string)f.Run("drafting.draw", new JsonObject
        {
            ["viewId"] = plan,
            ["shape"] = new JsonObject { ["type"] = "polyline", ["pts"] = new JsonArray(J(0, 0), J(2, 0), J(2, 2), J(0, 2)), ["bulges"] = new JsonArray(1, 0, 0, 0), ["closed"] = true },
        })!["ids"]![0]!;
        f.Run("drafting.updateDraft", new JsonObject { ["ids"] = new JsonArray(id), ["infill"] = new JsonObject { ["pattern"] = "LINES45", ["origin"] = J(0.1, 0) } });
        var doc = DxfReader.Read(Views.Dxf(f.Session.Reader, Views.Find(f.Model, plan)!));
        var pl = Assert.Single(doc.Entities.OfType<DxfPolyline>());
        Assert.True(pl.Closed);
        Assert.Contains(pl.Vertices, v => Math.Abs(Math.Abs(v.Bulge) - 1) < 1e-6);
        var hatch = Assert.Single(doc.Entities.OfType<DxfHatch>());
        Assert.False(hatch.Solid);
        Assert.Equal("LINES45", hatch.Pattern);
        Assert.Single(hatch.Loops);
        // Its boundary keeps the arc: the loop reaches down to y = −1 m (−1000 mm).
        Assert.True(hatch.Loops[0].Min(p => p.Y) < -999);
        // The pattern's one family: 45°, through the origin (100, 0) mm, the next line 300 mm across (3 mm at 1:100), continuous.
        var line = Assert.Single(hatch.Definition);
        Assert.Equal(45, line.AngleDeg, 6);
        Assert.Equal(300, line.Offset.Length, 3);
        Assert.Equal(0, Vec2.Dot(line.Offset, new Vec2(Math.Sqrt(0.5), Math.Sqrt(0.5))), 3);
        var k = (line.Base.Y - line.Base.X + 100) / (300 * Math.Sqrt(2));
        Assert.Equal(Math.Round(k), k, 6);
        Assert.Empty(line.Dashes);
        // No stroke of it left as a line, and no fill as triangles.
        Assert.Empty(doc.Entities.OfType<DxfLine>());
        Assert.Empty(doc.Entities.OfType<DxfSolid>());
    }

    [Fact]
    public void Dxf_writes_a_solid_fill_and_a_drafted_hatch_as_hatches_too_and_a_sheet_as_well()
    {
        var f = F();
        var plan = Plan(f);
        var sq = Square(f, plan);
        f.Run("drafting.updateDraft", new JsonObject { ["ids"] = new JsonArray(sq), ["infill"] = new JsonObject { ["pattern"] = "SOLID" } });
        Square(f, plan, 5, 0, 2);
        f.Run("drafting.hatch", new JsonObject { ["viewId"] = plan, ["at"] = J(6, 1), ["pattern"] = "LINES45" });
        var doc = DxfReader.Read(Views.Dxf(f.Session.Reader, Views.Find(f.Model, plan)!));
        var hatches = doc.Entities.OfType<DxfHatch>().ToList();
        Assert.Equal(2, hatches.Count);
        Assert.Single(hatches, h => h.Solid);
        Assert.Single(hatches, h => !h.Solid && h.Pattern == "LINES45");
        Assert.Empty(doc.Entities.OfType<DxfSolid>());
        Assert.Empty(doc.Entities.OfType<DxfLine>());
        Assert.Equal(2, doc.Entities.OfType<DxfPolyline>().Count());
        // On a sheet at 1:100: the same, on the paper (a 2 m square is 20 mm), the lines 3 mm apart.
        var s = (string)f.Run("sheet.create", new JsonObject { ["name"] = "D", ["paper"] = "A1" })!["id"]!;
        f.Run("sheet.addViewport", new JsonObject { ["id"] = s, ["viewId"] = plan });
        var sheet = DxfReader.Read(Sheets.Dxf(f.Session.Reader, f.Model.Get(s)!));
        var onPaper = sheet.Entities.OfType<DxfHatch>().ToList();
        Assert.Equal(2, onPaper.Count);
        var pattern = onPaper.Single(h => !h.Solid);
        Assert.Equal(3, Assert.Single(pattern.Definition).Offset.Length, 3);
        var loop = pattern.Loops[0];
        Assert.Equal(20, loop.Max(p => p.X) - loop.Min(p => p.X), 3);
    }
}
