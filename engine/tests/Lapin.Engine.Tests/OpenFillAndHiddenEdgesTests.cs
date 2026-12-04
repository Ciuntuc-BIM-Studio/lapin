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
/// Polylines and fills, further (in-app report #226, decision 1124).
/// <list type="bullet">
/// <item>A fill chosen before drawing (<c>drafting.draw</c>'s <c>infill</c>) goes on every shape drawn that takes one, in the same
/// undo step; lines, arcs and shapes drawn for a role take none.</item>
/// <item>An open polyline takes a fill: it fills the outline closed by a straight line from its end to its start, the polyline
/// staying open; DXF writes the polyline open and the HATCH on the closed boundary.</item>
/// <item>A polyline's sides hidden one by one (<c>hiddenEdges</c>): the view and DXF draw the sides left as open runs, the fill
/// whole; a vertex put in or taken out keeps them where they were; exploded, the hidden sides are left out.</item>
/// </list>
/// </summary>
public sealed class OpenFillAndHiddenEdgesTests
{
    static Fixture F() => new(new ArchitectureModule(), new DraftingModule());
    static JsonArray J(double x, double y) => [x, y];
    static string Plan(Fixture f) => (string)f.Run("view.create", new JsonObject { ["kind"] = "plan", ["storeyId"] = f.Storey })!["id"]!;

    static JsonObject Poly(bool closed, params (double X, double Y)[] pts) =>
        new() { ["type"] = "polyline", ["pts"] = new JsonArray([.. pts.Select(p => (JsonNode)J(p.X, p.Y))]), ["closed"] = closed };

    static string Draw(Fixture f, string plan, JsonObject shape) =>
        (string)f.Run("drafting.draw", new JsonObject { ["viewId"] = plan, ["shape"] = shape })!["ids"]![0]!;

    static string Square(Fixture f, string plan) => Draw(f, plan, Poly(true, (0, 0), (2, 0), (2, 2), (0, 2)));

    static ViewMark Mark(Fixture f, string plan, string id) => Views.Render(f.Session.Reader, Views.Find(f.Model, plan)!).Marks.Single(m => m.Owner == id);

    /// <summary>The outline's strokes the view draws (not the hatch pen's).</summary>
    static List<(Vec2 A, Vec2 B)> Outline(Fixture f, string plan, string id) =>
        [.. Mark(f, plan, id).Lines.Where(l => Math.Abs(l.Width - Pens.Default.Hatch) > 1e-12).Select(l => (l.A, l.B))];

    static DxfDocument Dxf(Fixture f, string plan) => DxfReader.Read(Views.Dxf(f.Session.Reader, Views.Find(f.Model, plan)!));

    static double Area(IReadOnlyList<Vec2> loop) => Math.Abs(Enumerable.Range(0, loop.Count).Sum(i => Vec2.Cross(loop[i], loop[(i + 1) % loop.Count]))) / 2;

    // ------------------------------------------------------------ the fill chosen before drawing

    [Fact]
    public void A_fill_chosen_before_drawing_goes_on_every_shape_that_takes_one_in_one_undo_step()
    {
        var f = F();
        var plan = Plan(f);
        var ids = ((JsonArray)f.Run("drafting.draw", new JsonObject
        {
            ["viewId"] = plan,
            ["shapes"] = new JsonArray(
                Poly(true, (0, 0), (2, 0), (2, 2), (0, 2)),
                Poly(false, (5, 0), (7, 0), (7, 2)),
                new JsonObject { ["type"] = "circle", ["c"] = J(10, 1), ["r"] = 1 },
                new JsonObject { ["type"] = "line", ["a"] = J(0, 5), ["b"] = J(3, 5) },
                new JsonObject { ["type"] = "arc", ["c"] = J(0, 8), ["r"] = 1, ["start"] = 0, ["end"] = 1 }),
            ["infill"] = new JsonObject { ["pattern"] = "lines45", ["scale"] = 2, ["background"] = "#ffeecc" },
        })!["ids"]!).Select(x => (string)x!).ToList();
        Assert.Equal(5, ids.Count);
        foreach (var id in ids.Take(3))
        {
            var fill = (JsonObject)f.Model.Get(id)!.Attrs[Drafts.InfillKey]!;
            Assert.Equal("LINES45", (string?)fill["pattern"]);
            Assert.Equal(2, Json.Number(fill["scale"]));
            Assert.Equal("#ffeecc", (string?)fill["background"]);
        }
        Assert.Null(f.Model.Get(ids[3])!.Attrs[Drafts.InfillKey]);
        Assert.Null(f.Model.Get(ids[4])!.Attrs[Drafts.InfillKey]);
        // One undo step takes the shapes and their fills away together.
        f.Session.Undo();
        Assert.DoesNotContain(f.Model.OfClass(IfcClass.Annotation), e => e.PredefinedType == Drafts.Predefined);
        // Drawn for a role (a sketch's profile): no fill.
        var profile = (string)f.Run("drafting.draw", new JsonObject
        {
            ["viewId"] = plan, ["shape"] = Poly(true, (0, 0), (2, 0), (2, 2)), ["role"] = "profile", ["infill"] = new JsonObject { ["pattern"] = "SOLID" },
        })!["ids"]![0]!;
        Assert.Null(f.Model.Get(profile)!.Attrs[Drafts.InfillKey]);
        // A pattern the library has not: refused, nothing drawn.
        Assert.Throws<CommandException>(() => f.Run("drafting.draw", new JsonObject { ["viewId"] = plan, ["shape"] = Poly(true, (0, 0), (1, 0), (1, 1)), ["infill"] = new JsonObject { ["pattern"] = "NO-SUCH" } }));
    }

    // ------------------------------------------------------------ an open polyline's fill

    [Fact]
    public void An_open_polyline_fills_the_outline_closed_by_a_line_from_its_end_to_its_start_and_stays_open()
    {
        var f = F();
        var plan = Plan(f);
        var id = Draw(f, plan, Poly(false, (0, 0), (2, 0), (2, 2)));
        f.Run("drafting.updateDraft", new JsonObject { ["ids"] = new JsonArray(id), ["infill"] = new JsonObject { ["pattern"] = "SOLID" } });
        var e = f.Model.Get(id)!;
        Assert.False(((Polyline)Drafts.ShapeOf(e)!).Closed);
        Assert.Equal(2, Drafts.FillArea(Drafts.ShapeOf(e))!.Value, 9);
        var mk = Mark(f, plan, id);
        var loop = Assert.Single(Assert.Single(mk.Fills).Loops);
        Assert.Equal(3, loop.Count);
        Assert.Equal(2, Area(loop), 9);
        // Its outline is its two sides: nothing drawn along the closing chord from (2, 2) to (0, 0).
        var lines = Outline(f, plan, id);
        Assert.Equal(2, lines.Count);
        Assert.DoesNotContain(lines, l => Math.Abs(l.A.X - l.A.Y) < 1e-9 && Math.Abs(l.B.X - l.B.Y) < 1e-9);
        // A click inside takes it.
        Assert.NotNull(mk.Hit);
        // A solid fill in its own colour (its background), else the line's.
        Assert.NotEqual("#336699", mk.Fills[0].Color);
        f.Run("drafting.updateDraft", new JsonObject { ["ids"] = new JsonArray(id), ["infill"] = new JsonObject { ["background"] = "#336699" } });
        Assert.Equal("#336699", Assert.Single(Mark(f, plan, id).Fills).Color);
        // An arc side: the fill follows it, the closing side straight. Bulge 1 on side 0 bends it into a half circle below.
        var bent = Draw(f, plan, new JsonObject { ["type"] = "polyline", ["pts"] = new JsonArray(J(0, 5), J(2, 5), J(2, 7)), ["bulges"] = new JsonArray(1, 0, 0), ["closed"] = false });
        f.Run("drafting.updateDraft", new JsonObject { ["ids"] = new JsonArray(bent), ["infill"] = new JsonObject { ["pattern"] = "SOLID" } });
        Assert.Equal(2 + Math.PI / 2, Drafts.FillArea(Drafts.ShapeOf(f.Model.Get(bent)!))!.Value, 6);
        // Two points with straight sides close nothing: refused.
        var two = Draw(f, plan, Poly(false, (0, 10), (3, 10)));
        Assert.Throws<CommandException>(() => f.Run("drafting.updateDraft", new JsonObject { ["ids"] = new JsonArray(two), ["infill"] = new JsonObject { ["pattern"] = "SOLID" } }));
    }

    [Fact]
    public void Dxf_writes_an_open_filled_polyline_open_and_its_hatch_on_the_closed_boundary()
    {
        var f = F();
        var plan = Plan(f);
        var id = Draw(f, plan, Poly(false, (0, 0), (2, 0), (2, 2)));
        f.Run("drafting.updateDraft", new JsonObject { ["ids"] = new JsonArray(id), ["infill"] = new JsonObject { ["pattern"] = "LINES45" } });
        var doc = Dxf(f, plan);
        var pl = Assert.Single(doc.Entities.OfType<DxfPolyline>());
        Assert.False(pl.Closed);
        Assert.Equal(3, pl.Vertices.Count);
        var hatch = Assert.Single(doc.Entities.OfType<DxfHatch>());
        Assert.Equal("LINES45", hatch.Pattern);
        // The boundary closes back: 2 m² is 2·10⁶ mm².
        Assert.Equal(2e6, Area(Assert.Single(hatch.Loops)), 0);
        Assert.Empty(doc.Entities.OfType<DxfLine>());
    }

    // ------------------------------------------------------------ hidden sides

    [Fact]
    public void Hidden_sides_are_not_drawn_and_the_fill_stays_whole()
    {
        var f = F();
        var plan = Plan(f);
        var sq = Square(f, plan);
        f.Run("drafting.updateDraft", new JsonObject { ["ids"] = new JsonArray(sq), ["infill"] = new JsonObject { ["pattern"] = "SOLID" }, [DraftEdges.Key] = new JsonArray(1) });
        Assert.Equal(new[] { 1 }, DraftEdges.Hidden(f.Model.Get(sq)!, Drafts.ShapeOf(f.Model.Get(sq)!)));
        var lines = Outline(f, plan, sq);
        Assert.Equal(3, lines.Count);
        // Side 1 runs up x = 2: gone.
        Assert.DoesNotContain(lines, l => Math.Abs(l.A.X - 2) < 1e-9 && Math.Abs(l.B.X - 2) < 1e-9);
        Assert.Equal(4, Assert.Single(Assert.Single(Mark(f, plan, sq).Fills).Loops).Count);
        // All four hidden: the fill alone.
        f.Run("drafting.updateDraft", new JsonObject { ["ids"] = new JsonArray(sq), [DraftEdges.Key] = new JsonArray(0, 1, 2, 3) });
        Assert.Empty(Outline(f, plan, sq));
        Assert.Single(Mark(f, plan, sq).Fills);
        // Shown again: null.
        f.Run("drafting.updateDraft", new JsonObject { ["ids"] = new JsonArray(sq), [DraftEdges.Key] = null });
        Assert.Null(f.Model.Get(sq)!.Attrs[DraftEdges.Key]);
        Assert.Equal(4, Outline(f, plan, sq).Count);
        // Out of range, or on a circle: refused.
        Assert.Throws<CommandException>(() => f.Run("drafting.updateDraft", new JsonObject { ["ids"] = new JsonArray(sq), [DraftEdges.Key] = new JsonArray(4) }));
        var circle = Draw(f, plan, new JsonObject { ["type"] = "circle", ["c"] = J(5, 5), ["r"] = 1 });
        Assert.Throws<CommandException>(() => f.Run("drafting.updateDraft", new JsonObject { ["ids"] = new JsonArray(circle), [DraftEdges.Key] = new JsonArray(0) }));
    }

    [Fact]
    public void Dxf_writes_the_sides_left_as_open_polylines_and_the_hatch_on_the_whole_outline()
    {
        var f = F();
        var plan = Plan(f);
        var sq = Square(f, plan);
        f.Run("drafting.updateDraft", new JsonObject { ["ids"] = new JsonArray(sq), ["infill"] = new JsonObject { ["pattern"] = "SOLID" }, [DraftEdges.Key] = new JsonArray(0) });
        var doc = Dxf(f, plan);
        // One run across the first vertex: (2,0) → (2,2) → (0,2) → (0,0), open.
        var run = Assert.Single(doc.Entities.OfType<DxfPolyline>());
        Assert.False(run.Closed);
        Assert.Equal(4, run.Vertices.Count);
        Assert.Equal(4e6, Area(Assert.Single(Assert.Single(doc.Entities.OfType<DxfHatch>()).Loops)), 0);
        // Two opposite sides hidden: two runs of one side each.
        f.Run("drafting.updateDraft", new JsonObject { ["ids"] = new JsonArray(sq), [DraftEdges.Key] = new JsonArray(0, 2) });
        var runs = Dxf(f, plan).Entities.OfType<DxfPolyline>().ToList();
        Assert.Equal(2, runs.Count);
        Assert.All(runs, r => { Assert.False(r.Closed); Assert.Equal(2, r.Vertices.Count); });
        Assert.Empty(Dxf(f, plan).Entities.OfType<DxfLine>());
    }

    [Fact]
    public void A_vertex_put_in_or_taken_out_keeps_the_hidden_sides_where_they_were()
    {
        var f = F();
        var plan = Plan(f);
        var sq = Square(f, plan);
        f.Run("drafting.updateDraft", new JsonObject { ["ids"] = new JsonArray(sq), [DraftEdges.Key] = new JsonArray(1, 3) });
        SortedSet<int> Hidden() => DraftEdges.Hidden(f.Model.Get(sq)!, Drafts.ShapeOf(f.Model.Get(sq)!));
        // A vertex in side 1, at (2, 1): both halves hidden, side 3 now 4.
        f.Run("drafting.updateDraft", new JsonObject { ["id"] = sq, ["shape"] = Poly(true, (0, 0), (2, 0), (2, 1), (2, 2), (0, 2)) });
        Assert.Equal(new[] { 1, 2, 4 }, Hidden());
        // The vertex taken out again: its two hidden sides one.
        f.Run("drafting.updateDraft", new JsonObject { ["id"] = sq, ["shape"] = Poly(true, (0, 0), (2, 0), (2, 2), (0, 2)) });
        Assert.Equal(new[] { 1, 3 }, Hidden());
        // A corner moved: the same sides.
        f.Run("drafting.updateDraft", new JsonObject { ["id"] = sq, ["shape"] = Poly(true, (0, 0), (3, 0), (2, 2), (0, 2)) });
        Assert.Equal(new[] { 1, 3 }, Hidden());
        // The first vertex taken out: sides 3 (hidden) and 0 (shown) merge into the closing side, shown; side 1 is now 0.
        f.Run("drafting.updateDraft", new JsonObject { ["id"] = sq, ["shape"] = Poly(true, (3, 0), (2, 2), (0, 2)) });
        Assert.Equal(new[] { 0 }, Hidden());
        // Opened: the closing side goes; reshaped beyond telling: let go.
        f.Run("drafting.updateDraft", new JsonObject { ["id"] = sq, ["shape"] = Poly(false, (3, 0), (2, 2), (0, 2)) });
        Assert.Equal(new[] { 0 }, Hidden());
        f.Run("drafting.updateDraft", new JsonObject { ["id"] = sq, ["shape"] = Poly(false, (9, 9), (8, 8), (7, 7), (6, 5), (1, 1)) });
        Assert.Null(f.Model.Get(sq)!.Attrs[DraftEdges.Key]);
    }

    [Fact]
    public void Remap_follows_inserts_and_removals_at_every_place()
    {
        var sq = new Polyline([new(0, 0), new(2, 0), new(2, 2), new(0, 2)], true);
        // Put in before the first vertex: the closing side (3) split into 4 and 0.
        var before = new Polyline([new(-1, -1), new(0, 0), new(2, 0), new(2, 2), new(0, 2)], true);
        Assert.Equal(new[] { 0, 4 }, DraftEdges.Remap(sq, before, new SortedSet<int> { 3 })!);
        // Put in after the last: the closing side split into 3 and 4.
        var after = new Polyline([new(0, 0), new(2, 0), new(2, 2), new(0, 2), new(0, 1)], true);
        Assert.Equal(new[] { 3, 4 }, DraftEdges.Remap(sq, after, new SortedSet<int> { 3 })!);
        // An open one: its end vertex taken out takes its side with it.
        var open = new Polyline([new(0, 0), new(2, 0), new(2, 2), new(0, 2)], false);
        var shorter = new Polyline([new(0, 0), new(2, 0), new(2, 2)], false);
        Assert.Equal(new[] { 0 }, DraftEdges.Remap(open, shorter, new SortedSet<int> { 0, 2 })!);
        // Its first: the others move down one.
        var later = new Polyline([new(2, 0), new(2, 2), new(0, 2)], false);
        Assert.Equal(new[] { 1 }, DraftEdges.Remap(open, later, new SortedSet<int> { 0, 2 })!);
        // The runs drawn of a closed one with side 0 hidden start at vertex 1 and go round.
        var run = Assert.Single(DraftEdges.VisibleRuns(sq, new SortedSet<int> { 0 }));
        Assert.Equal(new Vec2[] { new(2, 0), new(2, 2), new(0, 2), new(0, 0) }, run.Pts);
    }

    [Fact]
    public void Exploded_the_hidden_sides_are_left_out()
    {
        var f = F();
        var plan = Plan(f);
        var sq = Square(f, plan);
        f.Run("drafting.updateDraft", new JsonObject { ["ids"] = new JsonArray(sq), [DraftEdges.Key] = new JsonArray(1) });
        f.Run("drafting.explode", new JsonObject { ["ids"] = new JsonArray(sq) });
        var pieces = f.Model.OfClass(IfcClass.Annotation).Where(e => e.PredefinedType == Drafts.Predefined).ToList();
        Assert.Equal(3, pieces.Count);
        Assert.All(pieces, e => { Assert.IsType<Line>(Drafts.ShapeOf(e)); Assert.Null(e.Attrs[DraftEdges.Key]); });
    }
}
