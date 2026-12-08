using System.Text.Json.Nodes;
using Lapin.Architecture;
using Lapin.Drafting;
using Lapin.Geometry;
using Lapin.Model;
using Lapin.Platform;
using Lapin.Steel;
using Lapin.Structure;
using Lapin.Studio;

namespace Lapin.Engine.Tests;

/// <summary>
/// A shop drawing's views turned on the paper (in-app report 244, decision 1630) and its sections marked only in the drawing's
/// own views (decision 1631).
/// </summary>
public sealed class ShopDrawingTurnTests
{
    static Fixture F() => new(new ArchitectureModule(), new StructureModule(), new SteelModule(), new DraftingModule(), new StudioModule());

    static string Box(Fixture f, double length, double width, double height) =>
        (string)f.Run("studio.primitive", new JsonObject { ["shape"] = "box", ["at"] = new JsonArray(0, 0), ["width"] = width, ["length"] = length, ["height"] = height })!["id"]!;

    static (double W, double H) WindowOf(Fixture f, string view)
    {
        var w = Views.Render(f.Session.Reader, f.Model.Get(view)!).Window!.Value;
        return (w.Max.X - w.Min.X, w.Max.Y - w.Min.Y);
    }

    static SheetViewport Viewport(Fixture f, string sheet, string view) => Sheets.Viewports(f.Model.Get(sheet)!).Single(v => v.ViewId == view);

    [Fact]
    public void A_view_of_a_shop_drawing_turns_on_its_sheet_in_one_step_and_keeps_its_turn_when_made_again()
    {
        var f = F();
        var box = Box(f, 0.6, 0.4, 0.3);
        var made = (JsonObject)f.Run("drawing.create", new JsonObject { ["element"] = box })!;
        var (drawing, sheet) = ((string)made["id"]!, (string)made["sheet"]!);
        var front = (string)made["views"]!["front"]!;
        var (w0, h0) = WindowOf(f, front);
        var vp0 = Viewport(f, sheet, front);
        Assert.True(w0 > h0);
        // A quarter turn anticlockwise: the drawing's window stands up, the part's length up the paper, the viewport laid out again.
        var r = (JsonObject)f.Run("elementView.turn", new JsonObject { ["viewId"] = front, ["by"] = 90 })!;
        Assert.Equal(90.0, (double)r["turn"]!, 9);
        var (w1, h1) = WindowOf(f, front);
        Assert.Equal(h0, w1, 6);
        Assert.Equal(w0, h1, 6);
        var frame = ElementFrames.Of(f.Session.Reader, f.Model.Get(box)!)!;
        var view = ElementViews.Plane(frame, "front", (JsonObject)f.Model.Get(front)!.Attrs[ElementViews.Key]!).Frame;
        Assert.True(Vec3.Dot(view.Up, frame.X) > 1 - 1e-9);
        Assert.True(Vec3.Dot(view.Right, frame.Z) < -1 + 1e-9);
        var vp1 = Viewport(f, sheet, front);
        Assert.True(vp1.Height > vp0.Height + 1);
        Assert.Equal(vp0.Id, vp1.Id);
        // Nothing past the frame or over the title block; the sheet prints.
        var placed = Sheets.Place(f.Session.Reader, f.Model.Get(sheet)!);
        Assert.All(placed, p => Assert.Empty(Sheets.Problems(f.Model, f.Model.Get(sheet)!, p)));
        Assert.NotEmpty(Sheets.Pdf(f.Session.Reader, [f.Model.Get(sheet)!]));
        // Made again with other choices, the view keeps its turn.
        f.Run("drawing.update", new JsonObject { ["id"] = drawing, ["dims"] = "none" });
        Assert.Equal(90.0, ElementViews.TurnOf(f.Model.Get(front)!), 9);
        // Two more quarter turns and one back: −90°; an angle of 0 takes the turn off; undo puts it back, one step each.
        f.Run("elementView.turn", new JsonObject { ["viewId"] = front, ["by"] = 180 });
        Assert.Equal(-90.0, ElementViews.TurnOf(f.Model.Get(front)!), 9);
        f.Run("elementView.turn", new JsonObject { ["viewId"] = front, ["angle"] = 0 });
        Assert.Null(f.Model.Get(front)!.Attrs[ElementViews.Key]![ElementViews.TurnKey]);
        Assert.Equal(w0, WindowOf(f, front).W, 6);
        f.Session.Undo();
        Assert.Equal(-90.0, ElementViews.TurnOf(f.Model.Get(front)!), 9);
        // The iso is not turned, nor a view of no element.
        Assert.Throws<CommandException>(() => f.Run("elementView.turn", new JsonObject { ["viewId"] = (string)made["views"]!["iso"]!, ["by"] = 90 }));
        Assert.Throws<CommandException>(() => f.Run("elementView.turn", new JsonObject { ["viewId"] = "plan:" + f.Storey, ["by"] = 90 }));
    }

    [Fact]
    public void A_views_title_on_a_shop_drawings_sheet_moves_turns_and_hides_and_stays_when_the_sheet_is_laid_out_again()
    {
        var f = F();
        var box = Box(f, 0.6, 0.4, 0.3);
        var made = (JsonObject)f.Run("drawing.create", new JsonObject { ["element"] = box })!;
        var (drawing, sheet) = ((string)made["id"]!, (string)made["sheet"]!);
        var (front, top) = ((string)made["views"]!["front"]!, (string)made["views"]!["top"]!);
        f.Run("sheet.viewportTitle", new JsonObject { ["id"] = sheet, ["viewportId"] = Viewport(f, sheet, front).Id, ["offset"] = new JsonArray(5, -3), ["angle"] = 90 });
        f.Run("sheet.viewportTitle", new JsonObject { ["id"] = sheet, ["viewportId"] = Viewport(f, sheet, top).Id, ["shown"] = false });
        Assert.Equal(new ViewportTitle(true, 5, -3, 90), Viewport(f, sheet, front).Title);
        // The drawing made again, and a view turned: the sheet is laid out again, the titles stay as the user left them.
        f.Run("drawing.update", new JsonObject { ["id"] = drawing, ["dims"] = "none" });
        f.Run("elementView.turn", new JsonObject { ["viewId"] = top, ["by"] = 90 });
        Assert.Equal(new ViewportTitle(true, 5, -3, 90), Viewport(f, sheet, front).Title);
        Assert.False(Viewport(f, sheet, top).Title.Shown);
        Assert.NotEmpty(Sheets.Pdf(f.Session.Reader, [f.Model.Get(sheet)!]));
    }

    [Fact]
    public void A_shop_drawings_sections_mark_only_its_own_views_and_the_user_can_say_otherwise()
    {
        var f = F();
        var box = Box(f, 0.6, 0.4, 0.3);
        var made = (JsonObject)f.Run("drawing.create", new JsonObject { ["element"] = box, ["sections"] = new JsonArray(new JsonObject { ["role"] = "section:x" }) })!;
        var views = ((JsonObject)made["views"]!).ToDictionary(kv => kv.Key, kv => f.Model.Get((string)kv.Value!)!);
        var section = views["section:x#0"];
        var plan = f.Model.Get((string)f.Run("view.create", new JsonObject { ["kind"] = "plan", ["storeyId"] = f.Storey })!["id"]!)!;
        var other = (string)f.Run("view.create", new JsonObject { ["kind"] = "section", ["name"] = "A-A", ["start"] = new JsonArray(0.3, -2), ["end"] = new JsonArray(0.3, 2) })!["id"]!;
        // Every section-kind view the drawing makes says "views"; the iso (a 3D view) has no marker.
        foreach (var (key, v) in views)
            Assert.Equal(key == ElementViews.Iso ? null : "views", v.Str(SectionMarkers.ShownInKey));
        var m = f.Model;
        Assert.True(SectionMarkers.OwnSettingShows(m, views["front"], section));
        Assert.False(SectionMarkers.OwnSettingShows(m, plan, section));
        Assert.False(SectionMarkers.OwnSettingShows(m, m.Get(other)!, section));
        // A project's section is untouched: it shows everywhere, as before.
        Assert.True(SectionMarkers.OwnSettingShows(m, plan, m.Get(other)!));
        // Back in every view, as the user chooses; made again, the drawing keeps the user's choice.
        f.Run("view.sectionMarkShownIn", new JsonObject { ["sectionId"] = section.Id, ["shownIn"] = "all" });
        Assert.True(SectionMarkers.OwnSettingShows(f.Model, plan, f.Model.Get(section.Id)!));
        f.Run("drawing.update", new JsonObject { ["id"] = (string)made["id"]! });
        Assert.True(SectionMarkers.OwnSettingShows(f.Model, plan, f.Model.Get(section.Id)!));
    }
}
