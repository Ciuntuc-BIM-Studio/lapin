using System.Text.Json.Nodes;
using Lapin.Architecture;
using Lapin.Drafting;
using Lapin.Drafting.Cad;
using Lapin.Model;
using Lapin.Platform;

namespace Lapin.Engine.Tests;

/// <summary>
/// What the title block editor keeps (in-app report #358, forum topic 582, GitHub issue #257; decisions 4110–4112): a text's anchor,
/// border, background and margin set in the Properties panel go into the template and come back on reopening, the sheet draws the
/// border and background, and a title block as large as the paper sits on the paper instead of running off it.
/// </summary>
public sealed class TitleBlockEditorKeepsTests
{
    static Fixture F() => new(new ArchitectureModule(), new DraftingModule());
    static JsonArray J(params JsonNode?[] v) => new(v);

    static JsonObject Template() => new()
    {
        ["w"] = 180, ["h"] = 50, ["anchor"] = "bottomRight",
        ["items"] = J(
            new JsonObject { ["type"] = "rect", ["x"] = 0, ["y"] = 0, ["w"] = 180, ["h"] = 50, ["stroke"] = 0.5 },
            new JsonObject { ["type"] = "text", ["at"] = J(10, 10), ["text"] = "{sheet.name}", ["h"] = 4 }),
    };

    static Entity Text(Fixture f, string view) =>
        f.Model.OfClass(IfcClass.Annotation).Single(e => e.Str("viewId") == view && e.PredefinedType == "TEXT");

    static JsonObject Item(Fixture f, string id, int i) => f.Model.Get(id)!.Attrs["template"]!["items"]![i]!.AsObject();

    static string Open(Fixture f, string id) => (string)f.Run("drafting.editTitleBlock", new JsonObject { ["id"] = id })!["viewId"]!;

    [Fact]
    public void A_text_s_anchor_is_kept_and_shown_again_where_it_was()
    {
        var f = F();
        var id = (string)f.Run("titleBlock.create", new JsonObject { ["name"] = "Office", ["template"] = Template() })!["id"]!;
        var view = Open(f, id);
        f.Run("element.update", new JsonObject
        {
            ["ids"] = J(Text(f, view).Id),
            ["attrs"] = new JsonObject { ["width"] = 0.126, ["anchor"] = "middle-center", ["align"] = "center" },
        });
        f.Run("drafting.transform", new JsonObject { ["ids"] = J(Text(f, view).Id), ["op"] = "move", ["by"] = J(0.053, 0.008) });
        var shown = Args.PointOf(Text(f, view).Attrs["at"]);
        f.Run("drafting.finishTitleBlock", new JsonObject { ["viewId"] = view });
        var item = Item(f, id, 1);
        Assert.Equal("middle-center", (string?)item["anchor"]);
        Assert.Equal("middle", (string?)item["align"]);
        var kept = f.Model.Get(id)!.Attrs["template"]!.ToJsonString();

        // Reopened: the anchor the panel set, at the point it stood on, 126 mm wide and centred.
        view = Open(f, id);
        var back = Text(f, view);
        Assert.Equal("middle-center", back.Str("anchor"));
        Assert.Equal("center", back.Str("align"));
        Assert.Equal(0.126, back.NumOrNull("width")!.Value, 9);
        var at = Args.PointOf(back.Attrs["at"]);
        Assert.Equal(shown.X, at.X, 9);
        Assert.Equal(shown.Y, at.Y, 9);
        Assert.Equal(0.063, at.X, 9);
        Assert.Equal(0.018, at.Y, 9);
        // Finished unchanged: what it was, byte for byte.
        f.Run("drafting.finishTitleBlock", new JsonObject { ["viewId"] = view });
        Assert.Equal(kept, f.Model.Get(id)!.Attrs["template"]!.ToJsonString());
    }

    [Fact]
    public void A_left_aligned_text_anchored_at_its_middle_stays_left_aligned()
    {
        var f = F();
        var id = (string)f.Run("titleBlock.create", new JsonObject { ["name"] = "Office", ["template"] = Template() })!["id"]!;
        var view = Open(f, id);
        f.Run("element.update", new JsonObject { ["ids"] = J(Text(f, view).Id), ["attrs"] = new JsonObject { ["anchor"] = "middle-left", ["align"] = "left" } });
        var shown = Args.PointOf(Text(f, view).Attrs["at"]);
        f.Run("drafting.finishTitleBlock", new JsonObject { ["viewId"] = view });
        view = Open(f, id);
        var back = Text(f, view);
        Assert.Equal("middle-left", back.Str("anchor"));
        Assert.Equal("left", back.Str("align"));
        Assert.Equal(shown.X, Args.PointOf(back.Attrs["at"]).X, 9);
        Assert.Equal(shown.Y, Args.PointOf(back.Attrs["at"]).Y, 9);
    }

    [Fact]
    public void A_text_s_border_background_and_margin_are_kept_and_drawn_on_the_sheet()
    {
        var f = F();
        var id = (string)f.Run("titleBlock.create", new JsonObject { ["name"] = "Office", ["template"] = Template() })!["id"]!;
        var view = Open(f, id);
        f.Run("element.update", new JsonObject
        {
            ["ids"] = J(Text(f, view).Id),
            ["attrs"] = new JsonObject { ["frame"] = true, ["frameWeight"] = 0.5, ["frameColor"] = "#ff0000", ["background"] = "#ffff00", ["margin"] = 2 },
        });
        f.Run("drafting.finishTitleBlock", new JsonObject { ["viewId"] = view });
        var item = Item(f, id, 1);
        Assert.True((bool)item["frame"]!);
        Assert.Equal(0.5, (double)item["frameWeight"]!);
        Assert.Equal("#ff0000", (string?)item["frameColor"]);
        Assert.Equal("#ffff00", (string?)item["background"]);
        Assert.Equal(2, (double)item["margin"]!);
        // Its place unchanged: still its point at 10 · 10.
        Assert.Equal("[10,10]", item["at"]!.ToJsonString());

        // Reopened: the panel reads them.
        view = Open(f, id);
        var back = Text(f, view);
        Assert.True(back.Bool("frame"));
        Assert.Equal(0.5, back.NumOrNull("frameWeight"));
        Assert.Equal("#ff0000", back.Str("frameColor"));
        Assert.Equal("#ffff00", back.Str("background"));
        Assert.Equal(2, back.NumOrNull("margin"));
        // Taken off on the board: gone from the template.
        f.Run("element.update", new JsonObject { ["ids"] = J(back.Id), ["attrs"] = new JsonObject { ["frame"] = null, ["background"] = null } });
        f.Run("drafting.finishTitleBlock", new JsonObject { ["viewId"] = view });
        Assert.False(Item(f, id, 1).ContainsKey("frame"));
        Assert.False(Item(f, id, 1).ContainsKey("background"));
    }

    [Fact]
    public void The_sheet_draws_a_text_s_background_under_it_and_its_border_round_it()
    {
        var f = F();
        var template = TitleBlockTemplate.Parse(new JsonObject
        {
            ["w"] = 100, ["h"] = 40, ["anchor"] = "bottomRight",
            ["items"] = J(new JsonObject
            {
                ["type"] = "text", ["at"] = J(50, 20), ["text"] = "Plans", ["h"] = 4, ["align"] = "middle", ["wrap"] = 60,
                ["frame"] = true, ["frameWeight"] = 0.5, ["frameColor"] = "#ff0000", ["background"] = "#ffff00", ["margin"] = 2,
            }),
        });
        var pens = TitleBlocks.Preview(f.Session.Reader, template, null).Pens;
        var fill = pens.Single(p => p.Fill == "#ffff00");
        var frame = pens.Single(p => p.Stroke == "#ff0000" && p.Width == 0.5);
        var text = pens.SelectMany(p => p.Texts).Single(t => t.Text == "Plans");
        // The background before the border, the border before the text.
        Assert.True(pens.IndexOf(fill) < pens.IndexOf(frame));
        Assert.True(pens.IndexOf(frame) < pens.FindIndex(p => p.Texts.Count > 0));
        // The box: the wrap width and the margin across, centred on the text's point; a line and its descent (1.25 h) and the margin up and down.
        var loop = fill.Loops.Single();
        var (x0, x1) = (loop.Min(p => p.X), loop.Max(p => p.X));
        var (y0, y1) = (loop.Min(p => p.Y), loop.Max(p => p.Y));
        Assert.Equal(64, x1 - x0, 6);
        Assert.Equal(text.At.X, (x0 + x1) / 2, 6);
        Assert.Equal(4 * 1.25 + 4, y1 - y0, 6);
        // Paper y down: the top 4 mm (the cap height) and 2 mm over the baseline, the bottom 1 mm (the descent) and 2 mm under it.
        Assert.Equal(text.At.Y - 6, y0, 6);
        Assert.Equal(text.At.Y + 3, y1, 6);
        Assert.Equal(4, frame.Segments.Count);
    }

    [Fact]
    public void A_title_block_as_large_as_the_paper_sits_on_the_paper()
    {
        // Forum topic 582: an A3 title block (420 × 297) on an A3 sheet ran off its top-left by the frame's margins.
        var t = TitleBlockTemplate.Parse(new JsonObject { ["w"] = 420, ["h"] = 297, ["anchor"] = "bottomRight", ["frame"] = new JsonObject { ["left"] = 20, ["top"] = 10, ["right"] = 10, ["bottom"] = 10 }, ["items"] = J() });
        Assert.Equal((0.0, 0.0, 420.0, 297.0), TitleBlocks.Layout((420, 297), t).Block);
        // Wider than the frame but not than the paper: moved in only as far as the paper's edge needs.
        var wide = t with { W = 415, H = 50 };
        Assert.Equal((0.0, 237.0, 415.0, 287.0), TitleBlocks.Layout((420, 297), wide).Block);
        // One that fits in the frame stays in its corner, as before.
        var small = t with { W = 180, H = 50 };
        Assert.Equal((230.0, 237.0, 410.0, 287.0), TitleBlocks.Layout((420, 297), small).Block);
        var topLeft = t with { W = 420, H = 297, Anchor = "topLeft" };
        Assert.Equal((0.0, 0.0, 420.0, 297.0), TitleBlocks.Layout((420, 297), topLeft).Block);
    }

    [Fact]
    public void Views_on_a_sheet_whose_title_block_is_the_whole_paper_are_not_over_the_title_block()
    {
        var f = F();
        f.Wall(0, 0, 8, 0);
        var s = (string)f.Run("sheet.create", new JsonObject { ["name"] = "Plans", ["paper"] = "A3", ["orientation"] = "landscape" })!["id"]!;
        var tb = (string)f.Run("titleBlock.create", new JsonObject
        {
            ["name"] = "Whole sheet",
            ["template"] = new JsonObject { ["w"] = 420, ["h"] = 297, ["anchor"] = "bottomRight", ["items"] = J(new JsonObject { ["type"] = "rect", ["x"] = 5, ["y"] = 5, ["w"] = 410, ["h"] = 287, ["stroke"] = 0.5 }) },
        })!["id"]!;
        f.Run("sheet.setTitleBlock", new JsonObject { ["id"] = s, ["titleBlockId"] = tb });
        f.Run("sheet.addViewport", new JsonObject { ["id"] = s, ["viewId"] = "plan:" + f.Storey, ["x"] = 200, ["y"] = 150 });
        var sheet = f.Model.Get(s)!;
        var placed = Sheets.Place(f.Session.Reader, sheet).Single();
        Assert.DoesNotContain("titleBlock", Sheets.Problems(f.Model, sheet, placed));
        // Its frame drawn on the paper, nothing off it.
        var segments = Sheets.Compose(f.Session.Reader, sheet).Pens.Where(p => p.Block != null).SelectMany(p => p.Segments).ToList();
        Assert.NotEmpty(segments);
        Assert.All(segments, sg => Assert.True(sg.A.X >= 0 && sg.A.Y >= 0 && sg.B.X <= 420 && sg.B.Y <= 297));
    }
    [Fact]
    public void A_text_drawn_new_on_the_board_keeps_its_anchor_width_and_border()
    {
        var f = F();
        var id = (string)f.Run("titleBlock.create", new JsonObject { ["name"] = "Office", ["template"] = Template() })!["id"]!;
        var view = Open(f, id);
        var t = (string)f.Run("drafting.addText", new JsonObject { ["viewId"] = view, ["at"] = J(0.09, 0.025), ["text"] = "{sheet.number}", ["textStyle"] = "standard" })!["id"]!;
        f.Run("element.update", new JsonObject
        {
            ["ids"] = J(t),
            ["attrs"] = new JsonObject { ["textHeight"] = 5, ["width"] = 0.06, ["anchor"] = "middle-center", ["align"] = "center", ["frame"] = true },
        });
        f.Run("drafting.finishTitleBlock", new JsonObject { ["viewId"] = view });
        var item = f.Model.Get(id)!.Attrs["template"]!["items"]!.AsArray().Select(x => x!.AsObject()).Single(x => (string?)x["text"] == "{sheet.number}");
        Assert.Equal("middle", (string?)item["align"]);
        Assert.Equal(60, (double)item["wrap"]!, 6);
        Assert.Equal("middle-center", (string?)item["anchor"]);
        Assert.True((bool)item["frame"]!);
        Assert.Equal(5, (double)item["h"]!);
        // Its point centred on 90 across; reopened, its box's middle where it was drawn.
        Assert.Equal(90, (double)item["at"]![0]!, 4);
        view = Open(f, id);
        var back = Text(f, view, "{sheet.number}");
        Assert.Equal("middle-center", back.Str("anchor"));
        Assert.Equal(0.09, Args.PointOf(back.Attrs["at"]).X, 9);
        Assert.Equal(0.025, Args.PointOf(back.Attrs["at"]).Y, 9);
    }

    static Entity Text(Fixture f, string view, string text) =>
        f.Model.OfClass(IfcClass.Annotation).Single(e => e.Str("viewId") == view && e.PredefinedType == "TEXT" && e.Str("text") == text);
}
