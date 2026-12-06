using System.Text.Json.Nodes;
using Lapin.Architecture;
using Lapin.Drafting;
using Lapin.Drafting.Cad;
using Lapin.Geometry;
using Lapin.Model;
using Lapin.Platform;

namespace Lapin.Engine.Tests;

/// <summary>
/// A hatch that follows its outline, a hatch drawn by its points, and an open spline's fill (GitHub issue 91, in-app reports #161
/// and #226, the forum's chat; decisions 1260–1262).
/// <list type="bullet">
/// <item>HATCH by a click inside keeps, loop by loop, the drafted shape each loop came from (<c>hatch.bound</c>): a reshaped outline
/// or island reshapes the hatch, derived on every ask; a cut area of the drawing stays as it was taken.</item>
/// <item>Moved or copied with its outlines, it goes on following them (a copy its copies); carried alone, it lets go and stays put.</item>
/// <item>HATCH by points (<c>pts</c>) makes a closed polyline carrying the hatch as its own fill, its sides hidden unless asked.</item>
/// <item>An open spline of three points or more takes a fill, closed by a straight line from its end back to its start.</item>
/// </list>
/// </summary>
public sealed class AssociativeHatchTests
{
    static Fixture F() => new(new ArchitectureModule(), new DraftingModule());
    static JsonArray J(double x, double y) => [x, y];
    static string Plan(Fixture f) => (string)f.Run("view.create", new JsonObject { ["kind"] = "plan", ["storeyId"] = f.Storey })!["id"]!;

    static JsonObject Poly(params (double X, double Y)[] pts) =>
        new() { ["type"] = "polyline", ["pts"] = new JsonArray([.. pts.Select(p => (JsonNode)J(p.X, p.Y))]), ["closed"] = true };

    static string Draw(Fixture f, string plan, JsonObject shape) =>
        (string)f.Run("drafting.draw", new JsonObject { ["viewId"] = plan, ["shape"] = shape })!["ids"]![0]!;

    static string Square(Fixture f, string plan, double x0, double y0, double size) =>
        Draw(f, plan, Poly((x0, y0), (x0 + size, y0), (x0 + size, y0 + size), (x0, y0 + size)));

    /// <summary>The loops a hatch is drawn in (and clicked by) on the view.</summary>
    static IReadOnlyList<IReadOnlyList<Vec2>> Drawn(Fixture f, string plan, string id) =>
        Views.Render(f.Session.Reader, Views.Find(f.Model, plan)!).Marks.Single(m => m.Owner == id && m.Hit != null).Hit!.Value.Loops;

    static double MaxX(IReadOnlyList<Vec2> loop) => loop.Max(p => p.X);

    [Fact]
    public void A_hatch_follows_its_outline_and_its_islands_when_they_are_reshaped()
    {
        var f = F();
        var plan = Plan(f);
        var outer = Square(f, plan, 0, 0, 4);
        var island = Square(f, plan, 1, 1, 1);
        var hatch = (string)f.Run("drafting.hatch", new JsonObject { ["viewId"] = plan, ["at"] = J(3, 3), ["pattern"] = "LINES45" })!["id"]!;
        var h = (JsonObject)f.Model.Get(hatch)!.Attrs["hatch"]!;
        Assert.Equal([outer, island], Drafts.BoundIds(h));
        Assert.Equal(2, Drawn(f, plan, hatch).Count);

        // The outline's right side dragged out to 6, the island's to 3: the hatch is laid in them as they are now, one undo step each.
        f.Run("drafting.updateDraft", new JsonObject { ["ids"] = new JsonArray(outer), ["shape"] = Poly((0, 0), (6, 0), (6, 4), (0, 4)) });
        f.Run("drafting.updateDraft", new JsonObject { ["ids"] = new JsonArray(island), ["shape"] = Poly((1, 1), (3, 1), (3, 2), (1, 2)) });
        var now = Drawn(f, plan, hatch);
        Assert.Equal(6, MaxX(now[0]), 9);
        Assert.Equal(3, MaxX(now[1]), 9);
        // Undone, it is back in the square again.
        f.Session.Undo();
        f.Session.Undo();
        Assert.Equal(4, MaxX(Drawn(f, plan, hatch)[0]), 9);

        // The outline deleted: the hatch stays where it was taken.
        f.Run("element.delete", new JsonObject { ["ids"] = new JsonArray(outer) });
        Assert.Equal(4, MaxX(Drawn(f, plan, hatch)[0]), 9);
    }

    [Fact]
    public void Moved_or_copied_with_its_outline_a_hatch_goes_on_following_it_and_alone_it_lets_go()
    {
        var f = F();
        var plan = Plan(f);
        var outer = Square(f, plan, 0, 0, 2);
        var hatch = (string)f.Run("drafting.hatch", new JsonObject { ["viewId"] = plan, ["at"] = J(1, 1) })!["id"]!;

        // Both moved: still bound, drawn where the outline went.
        f.Run("drafting.transform", new JsonObject { ["ids"] = new JsonArray(outer, hatch), ["op"] = "move", ["by"] = J(10, 0) });
        Assert.Equal([outer], Drafts.BoundIds((JsonObject)f.Model.Get(hatch)!.Attrs["hatch"]!));
        Assert.Equal(12, MaxX(Drawn(f, plan, hatch)[0]), 9);

        // Both copied: the copy follows the copied outline.
        var made = f.Run("drafting.transform", new JsonObject { ["ids"] = new JsonArray(outer, hatch), ["op"] = "copy", ["by"] = J(0, 5) })!["ids"]!.AsArray().Select(x => (string)x!).ToList();
        var copyHatch = made.Single(id => f.Model.Get(id)!.Attrs["hatch"] != null);
        var copyOuter = made.Single(id => id != copyHatch);
        Assert.Equal([copyOuter], Drafts.BoundIds((JsonObject)f.Model.Get(copyHatch)!.Attrs["hatch"]!));
        f.Run("drafting.updateDraft", new JsonObject { ["ids"] = new JsonArray(copyOuter), ["shape"] = Poly((10, 5), (15, 5), (15, 7), (10, 7)) });
        Assert.Equal(15, MaxX(Drawn(f, plan, copyHatch)[0]), 9);
        Assert.Equal(12, MaxX(Drawn(f, plan, hatch)[0]), 9);

        // The hatch moved alone: it lets go of the outline and stays where it was put.
        f.Run("drafting.transform", new JsonObject { ["ids"] = new JsonArray(hatch), ["op"] = "move", ["by"] = J(0, -5) });
        Assert.Empty(Drafts.BoundIds((JsonObject)f.Model.Get(hatch)!.Attrs["hatch"]!));
        var loop = Drawn(f, plan, hatch)[0];
        Assert.Equal(12, MaxX(loop), 9);
        Assert.Equal(-5, loop.Min(p => p.Y), 9);
    }

    [Fact]
    public void A_hatch_drawn_by_its_points_is_a_closed_polyline_carrying_it_with_its_sides_hidden()
    {
        var f = F();
        var plan = Plan(f);
        var id = (string)f.Run("drafting.hatch", new JsonObject
        {
            ["viewId"] = plan, ["pts"] = new JsonArray(J(0, 0), J(3, 0), J(3, 2)), ["pattern"] = "LINES45", ["scale"] = 2, ["units"] = "model",
        })!["id"]!;
        var e = f.Model.Get(id)!;
        Assert.StartsWith("Hatch LINES45", e.Name);
        var shape = Assert.IsType<Polyline>(Drafts.ShapeOf(e));
        Assert.True(shape.Closed);
        var fill = (JsonObject)e.Attrs[Drafts.InfillKey]!;
        Assert.Equal("LINES45", (string?)fill["pattern"]);
        Assert.Equal(2, (double)fill["scale"]!);
        Assert.Equal("model", (string?)fill["units"]);
        Assert.Equal([0, 1, 2], DraftEdges.Hidden(e, shape));
        Assert.Equal(3, Drafts.FillArea(shape)!.Value, 9);
        // With its outline asked for, its sides show.
        var shown = (string)f.Run("drafting.hatch", new JsonObject { ["viewId"] = plan, ["pts"] = new JsonArray(J(5, 0), J(6, 0), J(6, 1)), ["outline"] = true })!["id"]!;
        Assert.Empty(DraftEdges.Hidden(f.Model.Get(shown)!, Drafts.ShapeOf(f.Model.Get(shown)!)));
        Assert.Throws<CommandException>(() => f.Run("drafting.hatch", new JsonObject { ["viewId"] = plan, ["pts"] = new JsonArray(J(0, 0), J(1, 1)) }));
    }

    [Fact]
    public void An_open_spline_takes_a_fill_closed_back_to_its_start()
    {
        var f = F();
        var plan = Plan(f);
        var spline = new JsonObject { ["type"] = "spline", ["pts"] = new JsonArray(J(0, 0), J(2, 1), J(4, 0)), ["closed"] = false };
        var id = (string)f.Run("drafting.draw", new JsonObject { ["viewId"] = plan, ["shape"] = spline, ["infill"] = new JsonObject { ["pattern"] = "SOLID" } })!["ids"]![0]!;
        var e = f.Model.Get(id)!;
        Assert.NotNull(e.Attrs[Drafts.InfillKey]);
        var sp = Assert.IsType<Spline>(Drafts.ShapeOf(e));
        Assert.False(sp.Closed);
        Assert.True(Drafts.FillArea(sp) > 1);
        Assert.Single(Drawn(f, plan, id));
        // Two points close no area: no fill.
        var two = new JsonObject { ["type"] = "spline", ["pts"] = new JsonArray(J(0, 5), J(2, 6)), ["closed"] = false };
        var id2 = (string)f.Run("drafting.draw", new JsonObject { ["viewId"] = plan, ["shape"] = two, ["infill"] = new JsonObject { ["pattern"] = "SOLID" } })!["ids"]![0]!;
        Assert.Null(f.Model.Get(id2)!.Attrs[Drafts.InfillKey]);
    }
}
