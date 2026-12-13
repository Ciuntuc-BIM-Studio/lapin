using System.Text.Json.Nodes;
using Lapin.Architecture;
using Lapin.Drafting;
using Lapin.Drafting.Cad;
using Lapin.Drawing.Views;
using Lapin.Geometry;
using Lapin.Model;
using Lapin.Platform;

namespace Lapin.Engine.Tests;

/// <summary>
/// SCALE carries texts' sizes (in-app report #305, decisions 3310–3312): a text scaled alone, in a group, or in a group holding
/// a placed symbol (a block) has its height, its box's width, its margin and its rich runs' heights scaled by the factor, as its
/// point is; a negative factor turns it a half turn; mirror and rotate leave its height; one undo step.
/// </summary>
public sealed class ScaleTextTests
{
    static Fixture F() => new(new ArchitectureModule(), new DraftingModule());
    static JsonArray J(double x, double y) => [x, y];
    static string Plan(Fixture f) => (string)f.Run("view.create", new JsonObject { ["kind"] = "plan", ["storeyId"] = f.Storey, ["scale"] = 100 })!["id"]!;
    static string Text(Fixture f, string view, string body, double x, double y, JsonObject? more = null)
    {
        var a = new JsonObject { ["viewId"] = view, ["at"] = J(x, y), ["text"] = body };
        foreach (var (k, v) in more ?? []) a[k] = v?.DeepClone();
        return (string)f.Run("drafting.addText", a)!["id"]!;
    }
    static void Scale(Fixture f, double k, params string[] ids) =>
        f.Run("drafting.transform", new JsonObject { ["ids"] = new JsonArray([.. ids.Select(x => (JsonNode)x)]), ["op"] = "scale", ["center"] = J(0, 0), ["factor"] = k });
    /// <summary>The heights (paper mm) an element's texts are drawn at on its view.</summary>
    static List<double> DrawnHeights(Fixture f, string view, string id) =>
        Views.Render(f.Session.Reader, f.Model.Get(view)!).Marks.Where(m => m.Owner == id).SelectMany(m => m.Texts).Select(t => t.Item1.Height).ToList();
    static Vec2 At(Fixture f, string id) => Args.PointOf(f.Model.Get(id)!.Attrs["at"]);

    [Fact]
    public void A_text_of_200_mm_scaled_by_half_is_100_mm_and_its_point_box_and_margin_follow_in_one_undo_step()
    {
        var f = F();
        var view = Plan(f);
        // 2 mm on paper at 1:100: 200 mm on the view; a box 3 m wide, a 2 mm margin.
        var t = Text(f, view, "TITLE BLOCK", 4, 2, new JsonObject { ["textHeight"] = 2, ["width"] = 3, ["frame"] = true });
        f.Run("element.update", new JsonObject { ["ids"] = new JsonArray(t), ["attrs"] = new JsonObject { ["margin"] = 2 } });
        Assert.Equal(2, DrawnHeights(f, view, t).Single(), 6);

        Scale(f, 0.5, t);
        var e = f.Model.Get(t)!;
        Assert.Equal(1, e.Num("textHeight"), 9);          // 100 mm on the view
        Assert.Equal(1, DrawnHeights(f, view, t).Single(), 6);
        Assert.Equal(1.5, e.Num("width"), 9);
        Assert.Equal(1, e.Num("margin"), 9);
        Assert.Equal((2.0, 1.0), (At(f, t).X, At(f, t).Y));
        Assert.Equal(0, e.Num("angle"), 9);

        // One undo step: all of it back.
        f.Session.Undo();
        e = f.Model.Get(t)!;
        Assert.Equal((2.0, 3.0, 2.0), (e.Num("textHeight"), e.Num("width"), e.Num("margin")));
        Assert.Equal((4.0, 2.0), (At(f, t).X, At(f, t).Y));
    }

    [Fact]
    public void A_text_with_its_style_s_height_takes_the_scaled_height_as_its_own()
    {
        var f = F();
        var view = Plan(f);
        var t = Text(f, view, "Plain", 1, 1);
        Assert.Null(f.Model.Get(t)!.NumOrNull("textHeight"));
        var styleHeight = DrawnHeights(f, view, t).Single();
        Scale(f, 2, t);
        Assert.Equal(styleHeight * 2, f.Model.Get(t)!.Num("textHeight"), 6);
        Assert.Equal(styleHeight * 2, DrawnHeights(f, view, t).Single(), 6);
    }

    [Fact]
    public void A_group_of_lines_and_texts_scales_whole_like_a_title_block()
    {
        var f = F();
        var view = Plan(f);
        var frame = (string)f.Run("drafting.draw", new JsonObject
        {
            ["viewId"] = view, ["shape"] = new JsonObject { ["type"] = "polyline", ["pts"] = new JsonArray(J(0, 0), J(18, 0), J(18, 6), J(0, 6)), ["closed"] = true },
        })!["ids"]![0]!;
        var title = Text(f, view, "PROJECT", 1, 4, new JsonObject { ["textHeight"] = 2 });
        var note = Text(f, view, "Drawn by", 1, 1, new JsonObject { ["textHeight"] = 1.5 });
        var g = (string)f.Run("group.create", new JsonObject { ["ids"] = new JsonArray(frame, title, note), ["name"] = "Title block" })!["id"]!;

        Scale(f, 0.5, g);
        var pts = ((Polyline)Shape.From(f.Model.Get(frame)!.Attrs["shape"])!).Pts;
        Assert.Equal((9.0, 3.0), (pts[2].X, pts[2].Y));
        Assert.Equal(1, f.Model.Get(title)!.Num("textHeight"), 9);
        Assert.Equal(0.75, f.Model.Get(note)!.Num("textHeight"), 9);
        Assert.Equal((0.5, 2.0), (At(f, title).X, At(f, title).Y));
        Assert.Equal((0.5, 0.5), (At(f, note).X, At(f, note).Y));
    }

    [Fact]
    public void A_group_holding_a_block_with_a_text_scales_the_block_s_text_and_its_own()
    {
        // Groups do not nest (docs/groups.md); a block (a placed symbol) inside a group is the nesting there is.
        var f = F();
        var view = Plan(f);
        var def = new JsonObject
        {
            ["scale"] = "annotation", ["category"] = "other",
            ["items"] = new JsonArray(
                new JsonObject { ["type"] = "line", ["a"] = J(0, 0), ["b"] = J(20, 0), ["w"] = 0.25 },
                new JsonObject { ["type"] = "text", ["at"] = J(0, 2), ["text"] = "N", ["h"] = 2.5, ["align"] = "start" }),
        };
        var symbol = (string)f.Run("symbols.create", new JsonObject { ["name"] = "Mark", ["def"] = def })!["id"]!;
        var block = (string)f.Run("drafting.placeSymbol", new JsonObject { ["viewId"] = view, ["symbolId"] = symbol, ["at"] = J(2, 2) })!["id"]!;
        var loose = Text(f, view, "Scale 1:100", 2, 0, new JsonObject { ["textHeight"] = 2 });
        var g = (string)f.Run("group.create", new JsonObject { ["ids"] = new JsonArray(block, loose) })!["id"]!;
        Assert.Equal(2.5, DrawnHeights(f, view, block).Single(), 6);

        Scale(f, 2, g);
        Assert.Equal(2, f.Model.Get(block)!.Num("scale"), 9);
        Assert.Equal(5, DrawnHeights(f, view, block).Single(), 6);
        Assert.Equal(4, f.Model.Get(loose)!.Num("textHeight"), 9);
        Assert.Equal(4, DrawnHeights(f, view, loose).Single(), 6);
        Assert.Equal((4.0, 4.0), (At(f, block).X, At(f, block).Y));
    }

    [Fact]
    public void Rich_runs_scale_a_negative_factor_turns_a_half_turn_and_too_high_is_refused()
    {
        var f = F();
        var view = Plan(f);
        var rich = new JsonArray(new JsonObject { ["runs"] = new JsonArray(new JsonObject { ["t"] = "Big", ["height"] = 4 }, new JsonObject { ["t"] = " small" }) });
        var t = Text(f, view, "", 2, 1, new JsonObject { ["rich"] = rich, ["textHeight"] = 2, ["angle"] = 30 });
        Scale(f, -0.5, t);
        var e = f.Model.Get(t)!;
        Assert.Equal(1, e.Num("textHeight"), 9);
        Assert.Equal(2, (double)e.Attrs["rich"]![0]!["runs"]![0]!["height"]!, 9);
        Assert.Equal(210, e.Num("angle"), 9);
        Assert.Equal((-1.0, -0.5), (At(f, t).X, At(f, t).Y));
        Assert.NotNull(RichText.Of(e));

        // 1 mm × 600 would be 600 mm on paper: refused, nothing changed.
        Assert.Throws<CommandException>(() => Scale(f, 600, t));
        Assert.Equal(1, f.Model.Get(t)!.Num("textHeight"), 9);
    }

    [Fact]
    public void Mirror_and_rotate_leave_a_text_s_height()
    {
        var f = F();
        var view = Plan(f);
        var t = Text(f, view, "Keep", 1, 0, new JsonObject { ["textHeight"] = 2, ["width"] = 3 });
        f.Run("drafting.transform", new JsonObject { ["ids"] = new JsonArray(t), ["op"] = "rotate", ["center"] = J(0, 0), ["angle"] = 90 });
        f.Run("drafting.transform", new JsonObject { ["ids"] = new JsonArray(t), ["op"] = "mirror", ["a"] = J(0, 0), ["b"] = J(1, 0) });
        var e = f.Model.Get(t)!;
        Assert.Equal((2.0, 3.0), (e.Num("textHeight"), e.Num("width")));
    }
}
