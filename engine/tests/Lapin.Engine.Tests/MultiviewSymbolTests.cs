using System.Text.Json.Nodes;
using Lapin.Architecture;
using Lapin.Drawing.Views;
using Lapin.Furniture;
using Lapin.Geometry;
using Lapin.Model;
using Lapin.Platform;

namespace Lapin.Engine.Tests;

/// <summary>
/// A type drawn by the user's symbols in every kind of view (decision 1022, docs/plan-multiview-symbols.md, stage 1): a furniture
/// type's plan symbol for each level of development (the level's, else the nearest coarser, else the single one, else the body
/// seen from above) and its elevation symbols (front, side, back; a side with none drawn by the body), picked by the view as the
/// engine draws it, so sheets and the PDF print the same. A type with none of them draws as it always did.
/// </summary>
public sealed class MultiviewSymbolTests
{
    static Fixture F() => new(new ArchitectureModule(), new FurnitureModule());

    /// <summary>A rectangle symbol drawn at model scale, w × h mm, from (x, y).</summary>
    static string Rect(Fixture f, string name, double x, double y, double w, double h) => (string)f.Run("symbols.create", new JsonObject
    {
        ["name"] = name, ["def"] = new JsonObject { ["scale"] = "model", ["items"] = new JsonArray(new JsonObject { ["type"] = "rect", ["x"] = x, ["y"] = y, ["w"] = w, ["h"] = h }) },
    })!["id"]!;

    static string Type(Fixture f, JsonObject spec)
    {
        spec["model"] = FurnitureModels.All[0].Id;
        return (string)f.Run("furniture.createType", new JsonObject { ["kind"] = "model", ["spec"] = spec })!["id"]!;
    }

    static string Place(Fixture f, string type, double x = 0, double y = 0) =>
        (string)f.Run("furniture.place", new JsonObject { ["storeyId"] = f.Storey, ["typeId"] = type, ["x"] = x, ["y"] = y, ["against"] = false })!["id"]!;

    static ViewDrawing Drawing(Fixture f, string view)
    {
        var (d, _, problem) = Views.Generate(f.Session.Reader, Views.Find(f.Model, view)!);
        Assert.True(d != null, problem);
        return d!;
    }

    static string Plan(Fixture f, int lod)
    {
        var id = (string)f.Run("view.create", new JsonObject { ["kind"] = "plan", ["storeyId"] = f.Storey, ["scale"] = 50 })!["id"]!;
        f.Run("view.setStyle", new JsonObject { ["id"] = id, ["detail"] = lod });
        return id;
    }

    static (double W, double H) Extent(ViewDrawing d, string element)
    {
        var pts = d.Lines.Where(l => l.Element == element).SelectMany(l => new[] { l.A, l.B }).ToList();
        Assert.NotEmpty(pts);
        return (pts.Max(p => p.X) - pts.Min(p => p.X), pts.Max(p => p.Y) - pts.Min(p => p.Y));
    }

    [Fact]
    public void A_level_draws_its_own_symbol_else_the_nearest_coarser_else_the_single_one_else_the_body()
    {
        var spec = new JsonObject { ["planSymbol"] = "C", ["planSymbols"] = new JsonObject { ["100"] = "A", ["300"] = "B" } };
        Assert.Equal(["A", "A", "B", "B", "B"], PlanDetail.Lods.Select(l => TypeRepresentations.PlanSymbolAt(spec, l)));
        Assert.Equal([(100, 200, "A"), (300, 400, "B")], TypeRepresentations.PlanBands(spec));
        // Nothing coarser set: the single symbol; none either: the body.
        var only300 = new JsonObject { ["planSymbol"] = "C", ["planSymbols"] = new JsonObject { ["300"] = "B" } };
        Assert.Equal(["C", "C", "B", "B", "B"], PlanDetail.Lods.Select(l => TypeRepresentations.PlanSymbolAt(only300, l)));
        Assert.Equal([null, null, "B", "B", "B"], PlanDetail.Lods.Select(l => TypeRepresentations.PlanSymbolAt(new JsonObject { ["planSymbols"] = new JsonObject { ["300"] = "B" } }, l)));
        // A symbol that is gone counts as not set.
        Assert.Equal("A", TypeRepresentations.PlanSymbolAt(spec, 350, id => id != "B"));
        // A type of one symbol, or none, is one band: drawn as it always was.
        Assert.Single(TypeRepresentations.PlanBands(new JsonObject { ["planSymbol"] = "C" }));
        Assert.Equal([(100, 400, (string?)null)], TypeRepresentations.PlanBands(new JsonObject()));
    }

    [Fact]
    public void A_plan_draws_the_symbol_of_its_level_of_development()
    {
        var f = F();
        var (a, b, c) = (Rect(f, "Coarse", -500, -250, 1000, 500), Rect(f, "Fine", -800, -400, 1600, 800), Rect(f, "Single", -600, -300, 1200, 600));
        var type = Type(f, new JsonObject { ["planSymbol"] = c, ["planSymbols"] = new JsonObject { ["100"] = a, ["300"] = b } });
        var piece = Place(f, type);
        Assert.Equal(1.0, Extent(Drawing(f, Plan(f, 100)), piece).W, 4);
        Assert.Equal(1.0, Extent(Drawing(f, Plan(f, 200)), piece).W, 4);
        Assert.Equal(1.6, Extent(Drawing(f, Plan(f, 350)), piece).W, 4);
        // Its plan items say their levels, for the interface's picks and snaps.
        var items = f.Session.Geometry(piece)!.Plan!.Where(p => p.Kind == "symbol").ToList();
        Assert.Contains(items, i => i.Lods == (100, 200));
        Assert.Contains(items, i => i.Lods == (300, 400));
        // Only the fine level set: coarser views draw the body seen from above.
        var fineOnly = Type(f, new JsonObject { ["planSymbols"] = new JsonObject { ["300"] = b } });
        var plain = Type(f, new JsonObject());
        var (p1, p2) = (Place(f, fineOnly, 5), Place(f, plain, 10));
        var coarse = Drawing(f, Plan(f, 100));
        Assert.Equal(Extent(coarse, p2).W, Extent(coarse, p1).W, 4);
        Assert.Equal(1.6, Extent(Drawing(f, Plan(f, 300)), p1).W, 4);
    }

    [Fact]
    public void A_type_with_one_symbol_or_none_is_drawn_as_before()
    {
        var f = F();
        var c = Rect(f, "Single", -600, -300, 1200, 600);
        var single = Place(f, Type(f, new JsonObject { ["planSymbol"] = c }));
        var plain = Place(f, Type(f, new JsonObject()), 5);
        Assert.All(f.Session.Geometry(single)!.Plan!, i => Assert.Null(i.Lods));
        Assert.All(f.Session.Geometry(plain)!.Plan!, i => Assert.Null(i.Lods));
        Assert.Null(f.Session.Geometry(plain)!.Elevations);
        foreach (var lod in new[] { 100, 350 }) Assert.Equal(1.2, Extent(Drawing(f, Plan(f, lod)), single).W, 4);
    }

    [Fact]
    public void An_elevation_draws_the_side_it_sees_by_its_symbol_and_the_body_where_there_is_none()
    {
        var f = F();
        var front = Rect(f, "Front", -500, 0, 1000, 2000);
        var side = Rect(f, "Side", 0, 0, 900, 1500);
        var type = Type(f, new JsonObject { ["elevationSymbols"] = new JsonObject { ["front"] = front, ["side"] = side } });
        var piece = Place(f, type);
        var height = Measure.Bounds(f.Session.Geometry(piece)!.Parts[0].Solid)!.Value;
        string Elevation(string dir) => (string)f.Run("view.create", new JsonObject { ["kind"] = "elevation", ["direction"] = dir })!["id"]!;
        // South looks at its front (its front faces −y), east and west at its sides; the back has none: its body.
        Assert.Equal((1.0, 2.0), Round(Extent(Drawing(f, Elevation("south")), piece)));
        Assert.Equal((0.9, 1.5), Round(Extent(Drawing(f, Elevation("east")), piece)));
        Assert.Equal((0.9, 1.5), Round(Extent(Drawing(f, Elevation("west")), piece)));
        Assert.True(Extent(Drawing(f, Elevation("north")), piece).H < 1.5);
    }

    static (double, double) Round((double W, double H) e) => (Math.Round(e.W, 4), Math.Round(e.H, 4));

    [Fact]
    public void A_section_through_the_piece_cuts_its_body()
    {
        var f = F();
        var front = Rect(f, "Front", -500, 0, 1000, 2000);
        var piece = Place(f, Type(f, new JsonObject { ["elevationSymbols"] = new JsonObject { ["front"] = front, ["back"] = front, ["side"] = front } }));
        var through = (string)f.Run("view.create", new JsonObject { ["kind"] = "section", ["start"] = new JsonArray(-3, 0), ["end"] = new JsonArray(3, 0) })!["id"]!;
        var d = Drawing(f, through);
        Assert.Contains(d.Cuts, c => c.Element == piece);
        Assert.True(Extent(d, piece).H < 1.5);
    }

    [Fact]
    public void Which_side_a_view_sees_and_how_it_lies()
    {
        IReadOnlyList<SilhouetteStroke> S(double x) => [new([new Vec2(0, 0), new Vec2(x, 1)], false)];
        var ev = new ElementElevations(new Vec3(0, 0, 0), new Vec2(1, 0), new Vec2(0, 1), S(0.3), S(0.5), null);
        // Looking north at its front (east to the right): as drawn.
        var front = ev.Seen(new Vec3(0, 1, 0), new Vec3(1, 0, 0))!.Value;
        Assert.Equal("front", front.Side);
        Assert.Equal(0.3, front.Strokes[0].Points[1].X, 9);
        // Looking west at its right side: as drawn; looking east at its left: mirrored.
        Assert.Equal(0.5, ev.Seen(new Vec3(-1, 0, 0), new Vec3(0, 1, 0))!.Value.Strokes[0].Points[1].X, 9);
        Assert.Equal(-0.5, ev.Seen(new Vec3(1, 0, 0), new Vec3(0, -1, 0))!.Value.Strokes[0].Points[1].X, 9);
        // Its back has no symbol: the body; looking down: never.
        Assert.Null(ev.Seen(new Vec3(0, -1, 0), new Vec3(-1, 0, 0)));
        Assert.Null(ev.Seen(new Vec3(0, 0, -1), new Vec3(1, 0, 0)));
        // At 30° off its front: still the front, narrowed by the angle.
        var r = new Vec3(Math.Cos(Math.PI / 6), Math.Sin(Math.PI / 6), 0);
        var oblique = ev.Seen(new Vec3(-Math.Sin(Math.PI / 6), Math.Cos(Math.PI / 6), 0), r)!.Value;
        Assert.Equal("front", oblique.Side);
        Assert.Equal(0.3 * Math.Cos(Math.PI / 6), oblique.Strokes[0].Points[1].X, 9);
    }

    [Fact]
    public void The_slots_merge_clear_and_refuse_what_is_not_one_in_one_undo_step()
    {
        var f = F();
        var (a, b) = (Rect(f, "A", -500, -250, 1000, 500), Rect(f, "B", -500, 0, 1000, 1000));
        var type = Type(f, new JsonObject { ["planSymbols"] = new JsonObject { ["100"] = a } });
        f.Run("furniture.updateType", new JsonObject { ["id"] = type, ["spec"] = new JsonObject { ["planSymbols"] = new JsonObject { ["300"] = a }, ["elevationSymbols"] = new JsonObject { ["front"] = b } } });
        JsonNode Spec() => f.Model.Get(type)!.Attrs["spec"]!;
        Assert.Equal(a, (string?)Spec()["planSymbols"]!["100"]);
        Assert.Equal(a, (string?)Spec()["planSymbols"]!["300"]);
        Assert.Equal(b, (string?)Spec()["elevationSymbols"]!["front"]);
        f.Session.Undo();
        Assert.Null(Spec()["planSymbols"]!["300"]);
        Assert.Null(Spec()["elevationSymbols"]);
        f.Run("furniture.updateType", new JsonObject { ["id"] = type, ["spec"] = new JsonObject { ["planSymbols"] = new JsonObject { ["100"] = null } } });
        Assert.Null(Spec()["planSymbols"]);
        Assert.Throws<CommandException>(() => f.Run("furniture.updateType", new JsonObject { ["id"] = type, ["spec"] = new JsonObject { ["planSymbols"] = new JsonObject { ["250"] = a } } }));
        Assert.Throws<CommandException>(() => f.Run("furniture.updateType", new JsonObject { ["id"] = type, ["spec"] = new JsonObject { ["elevationSymbols"] = new JsonObject { ["top"] = a } } }));
    }
}
