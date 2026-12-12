using System.Text.Json.Nodes;
using Lapin.Architecture;
using Lapin.Drafting;
using Lapin.Drafting.Cad;
using Lapin.Drawing;
using Lapin.Drawing.Import;
using Lapin.Geometry;
using Lapin.Model;
using Lapin.Platform;

namespace Lapin.Engine.Tests;

/// <summary>
/// A drafted polyline's measures written on the drawing (forum topic 490, decisions 3170–3173): its length or perimeter, a
/// closed one's area and each side's length, each switched on in the inspector; off by default (the drawing as before), live
/// (they follow the outline), in the drafting standards' dimension style, on the view, sheets and in DXF alike.
/// </summary>
public sealed class DraftMeasuresTests
{
    static Fixture F() => new(new ArchitectureModule(), new DraftingModule());
    static JsonArray J(double x, double y) => [x, y];
    static string Plan(Fixture f) => (string)f.Run("view.create", new JsonObject { ["kind"] = "plan", ["storeyId"] = f.Storey })!["id"]!;

    static JsonObject Poly(bool closed, params (double X, double Y)[] pts) =>
        new() { ["type"] = "polyline", ["pts"] = new JsonArray([.. pts.Select(p => (JsonNode)J(p.X, p.Y))]), ["closed"] = closed };

    static string Draw(Fixture f, string plan, JsonObject shape) =>
        (string)f.Run("drafting.draw", new JsonObject { ["viewId"] = plan, ["shape"] = shape })!["ids"]![0]!;

    static ViewMark Mark(Fixture f, string plan, string id) => Views.Render(f.Session.Reader, Views.Find(f.Model, plan)!).Marks.Single(m => m.Owner == id);
    static List<string> Words(Fixture f, string plan, string id) => [.. Mark(f, plan, id).Texts.Select(t => t.Text.Text)];

    static void Show(Fixture f, string id, JsonObject measures) => f.Run("drafting.updateDraft", new JsonObject { ["id"] = id, ["measures"] = measures });

    // A 4 × 3 m rectangle: sides 4, 3, 4, 3; perimeter 14; area 12.
    static string Rect(Fixture f, string plan) => Draw(f, plan, Poly(true, (0, 0), (4, 0), (4, 3), (0, 3)));

    static string Len(Fixture f, double m)
    {
        var d = Standards.ResolveDim(DraftingResources.Book(f.Model), new JsonObject());
        return Standards.FormatDimension(m, d.Unit, d.Precision, d.SuppressesZeros);
    }

    [Fact]
    public void Nothing_is_written_until_asked()
    {
        var f = F();
        var plan = Plan(f);
        var id = Rect(f, plan);
        Assert.Empty(Mark(f, plan, id).Texts);
        Assert.Null(f.Model.Get(id)!.Attrs[DraftMeasures.Key]);
    }

    [Fact]
    public void A_closed_polyline_writes_its_area_and_perimeter_inside_and_its_sides_outside()
    {
        var f = F();
        var plan = Plan(f);
        var id = Rect(f, plan);
        Show(f, id, new JsonObject { ["length"] = true, ["area"] = true, ["sides"] = new JsonArray(0, 1) });
        var texts = Mark(f, plan, id).Texts.Select(t => t.Text).ToList();
        Assert.Equal(4, texts.Count);
        Assert.Equal($"{Len(f, 4)}", texts[0].Text);
        Assert.Equal($"{Len(f, 3)}", texts[1].Text);
        Assert.Equal("A = 12.00 m²", texts[2].Text);
        Assert.Equal($"P = {Len(f, 14)}", texts[3].Text);
        // Side 0 (y = 0) along it, under it, out of the outline; side 1 (x = 4) reading up, right of it.
        Assert.True(texts[0].At.Y < 0 && Math.Abs(texts[0].At.X - 2) < 1e-9 && texts[0].Angle == 0);
        Assert.True(texts[1].At.X > 4 && Math.Abs(texts[1].At.Y - 1.5) < 1e-9 && Math.Abs(texts[1].Angle - 90) < 1e-9);
        // Area over perimeter, both at the middle.
        Assert.True(texts[2].At.Y > 1.5 && texts[3].At.Y < 1.5);
        Assert.All(texts.Skip(2), t => Assert.Equal(2, t.At.X, 9));
        // One undo step takes them off.
        f.Session.Undo();
        Assert.Empty(Mark(f, plan, id).Texts);
    }

    [Fact]
    public void They_are_live_and_follow_the_outline()
    {
        var f = F();
        var plan = Plan(f);
        var id = Rect(f, plan);
        Show(f, id, new JsonObject { ["area"] = true, ["sides"] = new JsonArray(2) });
        f.Run("drafting.updateDraft", new JsonObject { ["id"] = id, ["shape"] = Poly(true, (0, 0), (5, 0), (5, 3), (0, 3)) });
        Assert.Equal([Len(f, 5), "A = 15.00 m²"], Words(f, plan, id));
        // A vertex put in before side 2: the side shown stays the same side (now 3).
        f.Run("drafting.updateDraft", new JsonObject { ["id"] = id, ["shape"] = Poly(true, (0, 0), (5, 0), (5, 1.5), (5, 3), (0, 3)) });
        Assert.Equal([3], ((JsonArray)((JsonObject)f.Model.Get(id)!.Attrs[DraftMeasures.Key]!)["sides"]!).Select(x => (int)x!));
        Assert.Equal(Len(f, 5), Words(f, plan, id)[0]);
        // Opened: no area left to write, so nothing is.
        f.Run("drafting.updateDraft", new JsonObject { ["id"] = id, ["shape"] = Poly(false, (0, 0), (5, 0), (5, 1.5), (5, 3), (0, 3)) });
        Assert.Equal([Len(f, 5)], Words(f, plan, id));
    }

    [Fact]
    public void An_open_polyline_writes_its_length_halfway_along_it_away_from_its_sides_values()
    {
        var f = F();
        var plan = Plan(f);
        var id = Draw(f, plan, Poly(false, (0, 0), (6, 0), (6, 2)));
        Show(f, id, new JsonObject { ["length"] = true, ["sides"] = new JsonArray(0) });
        var t = Mark(f, plan, id).Texts.Select(x => x.Text).ToList();
        Assert.Equal(Len(f, 6), t[0].Text);
        Assert.Equal($"L = {Len(f, 8)}", t[1].Text);
        // Halfway (4 m along) is on side 0; its value over the line, the length under it.
        Assert.True(t[0].At.Y > 0);
        Assert.True(t[1].At.Y < 0 && Math.Abs(t[1].At.X - 4) < 1e-9);
        // An open polyline has no area to write.
        Assert.Throws<CommandException>(() => Show(f, id, new JsonObject { ["area"] = true }));
    }

    [Fact]
    public void The_words_and_the_style_are_the_users_and_the_numbers_follow_the_standards()
    {
        var f = F();
        var plan = Plan(f);
        var id = Rect(f, plan);
        f.Run("standards.set", new JsonObject { ["kind"] = "dim", ["entry"] = new JsonObject { ["id"] = "cm", ["name"] = "Centimetres", ["unit"] = "cm", ["precision"] = 1 } });
        Show(f, id, new JsonObject { ["length"] = true, ["area"] = true, ["dimStyle"] = "cm", ["lengthText"] = "Perimetro {value} cm", ["areaText"] = "Area" });
        Assert.Equal(["Area 12.00 m²", "Perimetro 1400.0 cm"], Words(f, plan, id));
        // The project's area step (0.5) rounds the area as a room's.
        f.Run("standards.options", new JsonObject { ["areaRounding"] = 0.5 });
        f.Run("drafting.updateDraft", new JsonObject { ["id"] = id, ["shape"] = Poly(true, (0, 0), (4.1, 0), (4.1, 3), (0, 3)) });
        Assert.Equal("Area 12.5 m²", Words(f, plan, id)[0]);
        // Words cleared: the standard's again; all off: the key goes.
        Show(f, id, new JsonObject { ["lengthText"] = null, ["areaText"] = "" });
        Assert.StartsWith("A = ", Words(f, plan, id)[0]);
        Show(f, id, new JsonObject { ["length"] = false, ["area"] = false });
        Assert.Null(f.Model.Get(id)!.Attrs[DraftMeasures.Key]);
    }

    [Fact]
    public void Arc_sides_are_measured_along_the_arc_and_an_L_shape_writes_inside_itself()
    {
        var f = F();
        var plan = Plan(f);
        // A half circle of radius 1 bulging down from (2,0) to (0,0): side 0 straight (2), side 1 an arc (π).
        var arc = new JsonObject { ["type"] = "polyline", ["pts"] = new JsonArray(J(0, 0), J(2, 0)), ["closed"] = true, ["bulges"] = new JsonArray(0, 1) };
        var id = Draw(f, plan, arc);
        Show(f, id, new JsonObject { ["sides"] = new JsonArray(1) });
        Assert.Equal(Len(f, Math.PI), Words(f, plan, id)[0]);
        Assert.True(Mark(f, plan, id).Texts[0].Text.At.Y > 1, "the arc's value stands over its top, outside it");
        // An L whose centre falls outside it: the values go inside.
        var l = Draw(f, plan, Poly(true, (0, 0), (10, 0), (10, 1), (1, 1), (1, 10), (0, 10)));
        Show(f, l, new JsonObject { ["area"] = true });
        var at = Mark(f, plan, l).Texts.Single().Text.At;
        Assert.True(Polygon2.Inside([new Vec2[] { new(0, 0), new(10, 0), new(10, 1), new(1, 1), new(1, 10), new(0, 10) }], at));
    }

    [Fact]
    public void Dxf_writes_them_as_texts_on_the_polylines_layer()
    {
        var f = F();
        var plan = Plan(f);
        var id = Rect(f, plan);
        Show(f, id, new JsonObject { ["area"] = true });
        var doc = DxfReader.Read(Views.Dxf(f.Session.Reader, Views.Find(f.Model, plan)!));
        var text = doc.Entities.OfType<DxfText>().Single(t => t.Value.Contains("12.00"));
        Assert.Equal("0", text.Layer);
    }

    [Fact]
    public void Bad_measures_are_refused()
    {
        var f = F();
        var plan = Plan(f);
        var id = Rect(f, plan);
        Assert.Throws<CommandException>(() => Show(f, id, new JsonObject { ["sides"] = new JsonArray(4) }));
        Assert.Throws<CommandException>(() => Show(f, id, new JsonObject { ["length"] = "yes" }));
        var line = Draw(f, plan, new JsonObject { ["type"] = "line", ["a"] = J(0, 5), ["b"] = J(3, 5) });
        Assert.Throws<CommandException>(() => Show(f, line, new JsonObject { ["length"] = true }));
    }
}
