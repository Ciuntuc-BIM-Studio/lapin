using System.Text.Json.Nodes;
using Lapin.Architecture;
using Lapin.Drafting;
using Lapin.Drafting.Cad;
using Lapin.Drawing.Export;
using Lapin.Drawing.Views;
using Lapin.Model;
using Lapin.Platform;

namespace Lapin.Engine.Tests;

/// <summary>
/// In-app report #257, decision 2180: a drafted shape's solid fill (a polyline, rectangle, circle, a shape made by Add / Subtract /
/// Intersect / Merge) and a drafted hatch's background take an opacity of their own, 0–100 %, as a material's fill does
/// (<c>fillOpacity</c>): its colour kept, the outline as opaque as it was, each shape on its own; the view, the sheet, SVG, PDF
/// and DXF draw it seen through, the later shape over the earlier. None or 100: opaque, as every fill drawn before.
/// </summary>
public sealed class DraftFillOpacityTests
{
    static Fixture F() => new(new ArchitectureModule(), new DraftingModule());
    static JsonArray J(double x, double y) => [x, y];
    static string Plan(Fixture f) => (string)f.Run("view.create", new JsonObject { ["kind"] = "plan", ["storeyId"] = f.Storey })!["id"]!;

    static string Square(Fixture f, string plan, double x0, double y0, double size = 2) =>
        (string)f.Run("drafting.draw", new JsonObject
        {
            ["viewId"] = plan,
            ["shape"] = new JsonObject { ["type"] = "polyline", ["pts"] = new JsonArray(J(x0, y0), J(x0 + size, y0), J(x0 + size, y0 + size), J(x0, y0 + size)), ["closed"] = true },
        })!["ids"]![0]!;

    static void Fill(Fixture f, string id, JsonObject infill) =>
        f.Run("drafting.updateDraft", new JsonObject { ["ids"] = new JsonArray(id), ["infill"] = infill });

    static Views.Rendered Render(Fixture f, string plan) => Views.Render(f.Session.Reader, Views.Find(f.Model, plan)!);

    static List<string> FillsOf(Fixture f, string plan, string id) =>
        [.. Render(f, plan).Marks.Where(m => m.Owner == id).SelectMany(m => m.Fills).Select(x => x.Color)];

    [Fact]
    public void A_solid_fill_takes_an_opacity_of_its_own_and_keeps_its_colour_and_outline()
    {
        var f = F();
        var plan = Plan(f);
        var a = Square(f, plan, 0, 0);
        var b = Square(f, plan, 1, 1);
        Fill(f, a, new JsonObject { ["pattern"] = "SOLID", ["background"] = "#3366cc" });
        Fill(f, b, new JsonObject { ["pattern"] = "SOLID", ["background"] = "#3366cc" });
        // Before: opaque, nothing kept for it (a project saved before reads the same).
        Assert.Equal(["#3366cc"], FillsOf(f, plan, a));
        Assert.Null(((JsonObject)f.Model.Get(a)!.Attrs[Drafts.InfillKey]!)["fillOpacity"]);

        // 50 % on the first only: its colour at alpha 0x80, the second untouched, the outline still opaque.
        Fill(f, a, new JsonObject { ["fillOpacity"] = 50 });
        Assert.Equal(["#3366cc80"], FillsOf(f, plan, a));
        Assert.Equal(["#3366cc"], FillsOf(f, plan, b));
        Assert.Equal("#3366cc", (string?)((JsonObject)f.Model.Get(a)!.Attrs[Drafts.InfillKey]!)["background"]);
        var lines = Render(f, plan).Marks.Where(m => m.Owner == a).SelectMany(m => m.Lines).Where(l => l.Layer != "PICK").ToList();
        Assert.NotEmpty(lines);
        Assert.All(lines, l => Assert.Equal(1, Lapin.Geometry.HexColor.Alpha(l.Color)));

        // The line's colour when the fill has none of its own: that colour at the opacity.
        f.Run("drafting.updateDraft", new JsonObject { ["ids"] = new JsonArray(b), ["color"] = "#ff0000", ["infill"] = new JsonObject { ["background"] = null, ["fillOpacity"] = 25 } });
        Assert.Equal(["#ff000040"], FillsOf(f, plan, b));

        // 100 or null: opaque again, the field not kept; out of 0–100 refused; one undo step back.
        Fill(f, a, new JsonObject { ["fillOpacity"] = 100 });
        Assert.Null(((JsonObject)f.Model.Get(a)!.Attrs[Drafts.InfillKey]!)["fillOpacity"]);
        Assert.Equal(["#3366cc"], FillsOf(f, plan, a));
        Assert.Throws<CommandException>(() => Fill(f, a, new JsonObject { ["fillOpacity"] = 120 }));
        Assert.Throws<CommandException>(() => Fill(f, a, new JsonObject { ["fillOpacity"] = -1 }));
        f.Session.Undo();
        Assert.Equal(["#3366cc80"], FillsOf(f, plan, a));
        Fill(f, a, new JsonObject { ["fillOpacity"] = null });
        Assert.Equal(["#3366cc"], FillsOf(f, plan, a));
        // 0 %: fully see-through, still a fill to click inside.
        Fill(f, a, new JsonObject { ["fillOpacity"] = 0 });
        Assert.Equal(["#3366cc00"], FillsOf(f, plan, a));
    }

    [Fact]
    public void A_hatchs_background_and_a_fill_chosen_before_drawing_take_it_too()
    {
        var f = F();
        var plan = Plan(f);
        var a = Square(f, plan, 0, 0);
        Fill(f, a, new JsonObject { ["pattern"] = "LINES45", ["background"] = "#ffffff", ["fillOpacity"] = 40 });
        Assert.Equal(["#ffffff66"], FillsOf(f, plan, a));
        // The pattern's strokes stay as they were.
        Assert.All(Render(f, plan).Marks.Where(m => m.Owner == a).SelectMany(m => m.Lines), l => Assert.Equal(1, Lapin.Geometry.HexColor.Alpha(l.Color)));
        // drafting.draw's infill (a fill chosen before drawing, decision 1124) carries it as well.
        var drawn = (string)f.Run("drafting.draw", new JsonObject
        {
            ["viewId"] = plan,
            ["infill"] = new JsonObject { ["pattern"] = "SOLID", ["background"] = "#00ff00", ["fillOpacity"] = 50 },
            ["shape"] = new JsonObject { ["type"] = "circle", ["c"] = J(5, 5), ["r"] = 1 },
        })!["ids"]![0]!;
        Assert.Equal(["#00ff0080"], FillsOf(f, plan, drawn));
    }

    [Fact]
    public void A_shape_made_by_merge_keeps_its_fill_opacity()
    {
        var f = F();
        var plan = Plan(f);
        var a = Square(f, plan, 0, 0);
        var b = Square(f, plan, 1, 0);
        Fill(f, a, new JsonObject { ["pattern"] = "SOLID", ["background"] = "#3366cc", ["fillOpacity"] = 50 });
        var made = f.Run("drafting.union", new JsonObject { ["ids"] = new JsonArray(a, b) })!;
        var id = (string)made["ids"]![0]!;
        Assert.Equal(["#3366cc80"], FillsOf(f, plan, id));
    }

    [Fact]
    public void Overlapping_see_through_fills_draw_in_their_order_on_the_sheet_and_in_svg_pdf_and_dxf()
    {
        var f = F();
        var plan = Plan(f);
        var a = Square(f, plan, 0, 0);
        var b = Square(f, plan, 1, 1);
        Fill(f, a, new JsonObject { ["pattern"] = "SOLID", ["background"] = "#3366cc", ["fillOpacity"] = 50 });
        Fill(f, b, new JsonObject { ["pattern"] = "SOLID", ["background"] = "#3366cc", ["fillOpacity"] = 50 });
        // Two of one colour overlapping: each a pen of its own (decision 1162), so the overlap is darker, not cut out.
        var pens = Render(f, plan).Pens.Where(p => p.Fill == "#3366cc80").ToList();
        Assert.Equal(2, pens.Count);

        // The sheet draws them so too, and SVG and PDF see through them.
        var s = (string)f.Run("sheet.create", new JsonObject { ["name"] = "D", ["paper"] = "A3" })!["id"]!;
        f.Run("sheet.addViewport", new JsonObject { ["id"] = s, ["viewId"] = plan });
        var page = Sheets.Compose(f.Session.Reader, f.Model.Get(s)!);
        Assert.Equal(2, page.Pens.Count(p => p.Fill == "#3366cc80"));
        var svg = SvgWriter.Write(page);
        Assert.Contains("fill=\"#3366cc\" fill-opacity=\"0.5", svg);
        var pdf = System.Text.Encoding.Latin1.GetString(Sheets.Pdf(f.Session.Reader, [f.Model.Get(s)!]));
        Assert.Contains("/ca 0.502", pdf);

        // DXF: each fill a solid HATCH with the entity's transparency (group 440, alpha 0x80).
        var dxf = System.Text.Encoding.UTF8.GetString(Views.Dxf(f.Session.Reader, Views.Find(f.Model, plan)!));
        Assert.Equal(2, System.Text.RegularExpressions.Regex.Matches(dxf, @"\n440\r?\n" + (0x02000000 | 0x80) + @"\r?\n").Count);
    }
}
