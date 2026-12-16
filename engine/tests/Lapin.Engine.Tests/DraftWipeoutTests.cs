using System.Text;
using System.Text.Json.Nodes;
using System.Text.RegularExpressions;
using Lapin.Architecture;
using Lapin.Drafting;
using Lapin.Drafting.Cad;
using Lapin.Drawing.Export;
using Lapin.Drawing.Views;
using Lapin.Model;
using Lapin.Platform;

namespace Lapin.Engine.Tests;

/// <summary>
/// In-app report #310: a wipeout, a closed drafted shape whose fill is the paper's colour (<c>infill.wipeout</c>), covering what is
/// drawn under it in the view's draw order (the model's drawing and the drafting before it) and nothing drawn after it. Its frame
/// follows the project's WIPEOUTFRAME (0 off, 1 on, 2 on the screen only, never printed; 1 by default) unless the shape says
/// Always on (<c>infill.frame = "on"</c>). Sheets and the PDF print it as the view shows it, and DXF writes the standard WIPEOUT
/// entity, which DXF import reads back as a wipeout.
/// </summary>
public sealed class DraftWipeoutTests
{
    static Fixture F() => new(new ArchitectureModule(), new DraftingModule());
    static JsonArray J(double x, double y) => [x, y];
    static string Plan(Fixture f) => (string)f.Run("view.create", new JsonObject { ["kind"] = "plan", ["storeyId"] = f.Storey })!["id"]!;

    static string Square(Fixture f, string plan, double x0, double y0, double size = 2, JsonObject? infill = null)
    {
        var a = new JsonObject
        {
            ["viewId"] = plan,
            ["shape"] = new JsonObject { ["type"] = "polyline", ["pts"] = new JsonArray(J(x0, y0), J(x0 + size, y0), J(x0 + size, y0 + size), J(x0, y0 + size)), ["closed"] = true },
        };
        if (infill != null) a["infill"] = infill;
        return (string)f.Run("drafting.draw", a)!["ids"]![0]!;
    }

    static string LineAcross(Fixture f, string plan) =>
        (string)f.Run("drafting.draw", new JsonObject { ["viewId"] = plan, ["shape"] = new JsonObject { ["type"] = "line", ["a"] = J(-1, 1), ["b"] = J(3, 1) } })!["ids"]![0]!;

    static void Infill(Fixture f, string id, JsonObject infill) =>
        f.Run("drafting.updateDraft", new JsonObject { ["ids"] = new JsonArray(id), ["infill"] = infill });

    static Views.Rendered Render(Fixture f, string plan, bool print = false) => Views.Render(f.Session.Reader, Views.Find(f.Model, plan)!, print: print);

    static List<ViewMark> MarksOf(Fixture f, string plan, string id, bool print = false) => [.. Render(f, plan, print).Marks.Where(m => m.Owner == id)];

    static int FrameLines(Fixture f, string plan, string id, bool print = false) =>
        MarksOf(f, plan, id, print).SelectMany(m => m.Lines).Count(l => l.Layer != "PICK");

    static JsonObject InfillOf(Fixture f, string id) => (JsonObject)f.Model.Get(id)!.Attrs[Drafts.InfillKey]!;

    [Fact]
    public void A_wipeout_is_filled_with_the_paper_whatever_its_fill_said_and_is_taken_by_a_click_inside()
    {
        var f = F();
        var plan = Plan(f);
        var a = Square(f, plan, 0, 0, infill: new JsonObject { ["pattern"] = "SOLID", ["background"] = "#3366cc", ["fillOpacity"] = 40 });
        Infill(f, a, new JsonObject { ["wipeout"] = true });
        var mk = Assert.Single(MarksOf(f, plan, a));
        Assert.Equal([Drafts.PaperColour], mk.Fills.Select(x => x.Color));
        Assert.True(mk.Hit is { Solid: true });
        Assert.Contains(mk.Hatches, h => h.Pattern == PenHatch.WipeoutPattern);
        // The fill it had is kept under it: a wipeout turned off is the blue see-through fill again.
        Assert.Equal("#3366cc", (string?)InfillOf(f, a)["background"]);
        Infill(f, a, new JsonObject { ["wipeout"] = false });
        Assert.Null(InfillOf(f, a)["wipeout"]);
        Assert.Equal(["#3366cc66"], MarksOf(f, plan, a).SelectMany(m => m.Fills).Select(x => x.Color));
        // Drawn as one straight away (the WIPEOUT tool), a circle too; a line takes none.
        var b = Square(f, plan, 5, 5, infill: new JsonObject { ["wipeout"] = true });
        Assert.Equal([Drafts.PaperColour], MarksOf(f, plan, b).SelectMany(m => m.Fills).Select(x => x.Color));
        var c = (string)f.Run("drafting.draw", new JsonObject { ["viewId"] = plan, ["infill"] = new JsonObject { ["wipeout"] = true }, ["shape"] = new JsonObject { ["type"] = "circle", ["c"] = J(10, 10), ["r"] = 1 } })!["ids"]![0]!;
        Assert.Equal([Drafts.PaperColour], MarksOf(f, plan, c).SelectMany(m => m.Fills).Select(x => x.Color));
        // A halftone link or view does not tint the paper.
        Assert.True(Drafts.IsWipeout(InfillOf(f, c)));
    }

    [Fact]
    public void It_covers_what_is_drawn_before_it_and_not_what_is_drawn_after()
    {
        var f = F();
        var plan = Plan(f);
        var under = LineAcross(f, plan);
        var w = Square(f, plan, 0, 0, infill: new JsonObject { ["wipeout"] = true });
        var over = (string)f.Run("drafting.draw", new JsonObject { ["viewId"] = plan, ["color"] = "#ff0000", ["shape"] = new JsonObject { ["type"] = "line", ["a"] = J(1, -1), ["b"] = J(1, 3) } })!["ids"]![0]!;
        Assert.NotNull(under);
        Assert.NotNull(over);
        var pens = Render(f, plan).Pens;
        int IndexOf(Func<Pen, bool> p) => pens.FindIndex(x => p(x));
        var fill = IndexOf(p => p.Fill == Drafts.PaperColour);
        // On a layer of its own, which the screen fills with its background.
        Assert.Equal(Drafts.WipeoutLayer, pens[fill].Layer);
        var below = IndexOf(p => p.Stroke != null && p.Segments.Any(s => Math.Abs(s.A.Y - 1) < 1e-9 && Math.Abs(s.B.Y - 1) < 1e-9 && Math.Abs(s.A.X - s.B.X) > 3.9));
        var above = IndexOf(p => p.Stroke == "#ff0000");
        Assert.True(fill >= 0 && below >= 0 && above >= 0);
        Assert.True(below < fill, "the line drawn before lies under the wipeout");
        Assert.True(fill < above, "the line drawn after lies over it");
        // Sent to the back, it covers nothing drafted: the line comes over it again.
        f.Run("drafting.drawOrder", new JsonObject { ["ids"] = new JsonArray(w), ["move"] = "back" });
        pens = Render(f, plan).Pens;
        Assert.True(IndexOf(p => p.Fill == Drafts.PaperColour) < IndexOf(p => p.Stroke != null && p.Segments.Any(s => Math.Abs(s.A.Y - 1) < 1e-9 && Math.Abs(s.A.X - s.B.X) > 3.9)));
    }

    [Fact]
    public void Its_frame_follows_WIPEOUTFRAME_unless_it_is_always_on()
    {
        var f = F();
        var plan = Plan(f);
        var w = Square(f, plan, 0, 0, infill: new JsonObject { ["wipeout"] = true });
        var on = Square(f, plan, 5, 0, infill: new JsonObject { ["wipeout"] = true, ["frame"] = "on" });
        int Frame() => (int)Json.Number(f.Session.Query("drafting.wipeoutFrame", new JsonObject())!["value"])!.Value;

        // 1, the default: shown and printed.
        Assert.Equal(1, Frame());
        Assert.Equal(4, FrameLines(f, plan, w));
        Assert.Equal(4, FrameLines(f, plan, w, print: true));

        // 0: hidden and not printed; still taken by its outline (a selection shows it) and a click inside; Always on stays.
        f.Run("drafting.setWipeoutFrame", new JsonObject { ["value"] = 0 });
        Assert.Equal(0, Frame());
        Assert.Equal(0, FrameLines(f, plan, w));
        Assert.Equal(0, FrameLines(f, plan, w, print: true));
        Assert.Equal(4, Assert.Single(MarksOf(f, plan, w)).Edges.Count);
        Assert.Equal(4, FrameLines(f, plan, on));
        Assert.Equal(4, FrameLines(f, plan, on, print: true));

        // 2: on the screen only.
        f.Run("drafting.setWipeoutFrame", new JsonObject { ["value"] = 2 });
        Assert.Equal(4, FrameLines(f, plan, w));
        Assert.Equal(0, FrameLines(f, plan, w, print: true));
        Assert.Equal(4, FrameLines(f, plan, on, print: true));

        // One undo step each; out of 0–2 refused; Always on off again: by the global setting.
        f.Session.Undo();
        Assert.Equal(0, Frame());
        Assert.Throws<CommandException>(() => f.Run("drafting.setWipeoutFrame", new JsonObject { ["value"] = 3 }));
        Assert.Throws<CommandException>(() => Infill(f, on, new JsonObject { ["frame"] = "sometimes" }));
        Infill(f, on, new JsonObject { ["frame"] = null });
        Assert.Null(InfillOf(f, on)["frame"]);
        Assert.Equal(0, FrameLines(f, plan, on));
    }

    [Fact]
    public void Sheets_and_the_pdf_print_it_as_the_view_shows_it()
    {
        var f = F();
        var plan = Plan(f);
        LineAcross(f, plan);
        Square(f, plan, 0, 0, infill: new JsonObject { ["wipeout"] = true });
        f.Run("drafting.setWipeoutFrame", new JsonObject { ["value"] = 2 });
        var s = (string)f.Run("sheet.create", new JsonObject { ["name"] = "W", ["paper"] = "A3" })!["id"]!;
        f.Run("sheet.addViewport", new JsonObject { ["id"] = s, ["viewId"] = plan });
        var page = Sheets.Compose(f.Session.Reader, f.Model.Get(s)!);
        var fill = page.Pens.ToList().FindIndex(p => p.Fill == Drafts.PaperColour);
        Assert.True(fill >= 0);
        // The line under it before it; no frame printed at WIPEOUTFRAME 2.
        Assert.Contains(page.Pens.Take(fill), p => p.Stroke != null && p.Segments.Count > 0);
        Assert.Contains("fill=\"#ffffff\"", SvgWriter.Write(page));
        var pdf = Sheets.Pdf(f.Session.Reader, [f.Model.Get(s)!]);
        Assert.True(pdf.Length > 0);
    }

    [Fact]
    public void Dxf_writes_the_standard_WIPEOUT_entity_and_reads_it_back_as_a_wipeout()
    {
        var f = F();
        var plan = Plan(f);
        Square(f, plan, 1, 2, size: 2, infill: new JsonObject { ["wipeout"] = true });
        var dxf = Encoding.UTF8.GetString(Views.Dxf(f.Session.Reader, Views.Find(f.Model, plan)!));
        Assert.Matches(new Regex(@"\n\s*0\r?\nWIPEOUT\r?\n"), dxf);
        Assert.Contains("AcDbWipeout", dxf);
        Assert.Contains("ACAD_WIPEOUT_VARS", dxf);
        Assert.Contains("AcDbWipeoutVariables", dxf);
        // Not a solid HATCH as well.
        Assert.DoesNotMatch(new Regex(@"\n\s*2\r?\nSOLID\r?\n"), dxf);
        // Its boundary: a polygon of 5 vertices (closed), in the unit square about the insertion point.
        Assert.Matches(new Regex(@"\n\s*71\r?\n2\r?\n\s*91\r?\n5\r?\n"), dxf);

        // Read back: a closed polygon with the wipeout, its frame by the global setting, where it was (in mm, a plan's DXF).
        var g = F();
        var other = Plan(g);
        g.Run("drafting.importDxf", new JsonObject { ["viewId"] = other, ["name"] = "w.dxf", ["data"] = Convert.ToBase64String(Encoding.UTF8.GetBytes(dxf)) });
        var made = Drafts.On(g.Model, other).Where(e => e.Attrs[Drafts.InfillKey] is JsonObject i && Drafts.IsWipeout(i)).ToList();
        var e = Assert.Single(made);
        Assert.Null(((JsonObject)e.Attrs[Drafts.InfillKey]!)["frame"]);
        var pts = Assert.IsType<Lapin.Drafting.Cad.Polyline>(Drafts.ShapeOf(e)).Pts;
        Assert.Equal(4, pts.Count);
        Assert.InRange(pts.Min(p => p.X), 0.999, 1.001);
        Assert.InRange(pts.Max(p => p.Y), 3.999, 4.001);
    }

    [Fact]
    public void A_wipeout_vertex_list_maps_back_to_the_drawing()
    {
        // The DXF reader's own mapping (a rectangle by two corners, 71 = 1), as AutoCAD writes a wipeout made by WIPEOUT → Frames.
        var text = string.Join("\n", ["0", "SECTION", "2", "ENTITIES", "0", "WIPEOUT", "8", "0", "100", "AcDbEntity", "100", "AcDbWipeout", "90", "0",
            "10", "10", "20", "20", "30", "0", "11", "4", "21", "0", "31", "0", "12", "0", "22", "2", "32", "0", "13", "1", "23", "1",
            "71", "1", "91", "2", "14", "-0.5", "24", "-0.5", "14", "0.5", "24", "0.5", "0", "ENDSEC", "0", "EOF", ""]);
        var doc = Lapin.Drawing.Import.DxfReader.Read(text);
        var w = Assert.IsType<Lapin.Drawing.Import.DxfWipeout>(Assert.Single(doc.Entities));
        Assert.Equal(4, w.Pts.Count);
        Assert.InRange(w.Pts.Min(p => p.X), 9.999, 10.001);
        Assert.InRange(w.Pts.Max(p => p.X), 13.999, 14.001);
        Assert.InRange(w.Pts.Min(p => p.Y), 19.999, 20.001);
        Assert.InRange(w.Pts.Max(p => p.Y), 21.999, 22.001);
    }
}
