using System.Text.Json.Nodes;
using Lapin.Architecture;
using Lapin.Drafting;
using Lapin.Drawing;
using Lapin.Platform;

namespace Lapin.Engine.Tests;

/// <summary>
/// A text edited on the drawing itself (forum topic 409, stage T1 of docs/plan-rich-text.md): its mark tells the interface where
/// its lines' box is (to open the editor over it and to drag its sides), a side dragged sets its width with the other side kept,
/// and its words are changed in place, each one undo step; a new text's editor opens at its style's size.
/// </summary>
public class TextInPlaceTests
{
    static Fixture F() => new(new ArchitectureModule(), new DraftingModule());
    static JsonArray J(double x, double y) => new(x, y);
    static string Text(Fixture f, string view, string body, double x, double y, JsonObject? more = null)
    {
        var a = new JsonObject { ["viewId"] = view, ["at"] = J(x, y), ["text"] = body };
        if (more != null) foreach (var (k, v) in more) a[k] = v?.DeepClone();
        return (string)f.Run("drafting.addText", a)!["id"]!;
    }
    static JsonObject Drawing(Fixture f, string view) => (JsonObject)f.Session.Query("view.drawing", new JsonObject { ["id"] = view })!;
    static JsonObject Box(Fixture f, string view, string id) =>
        Drawing(f, view)["marks"]!.AsArray().OfType<JsonObject>().Single(m => (string?)m["id"] == id)["data"]!["textBox"]!.AsObject();
    static List<JsonObject> Lines(Fixture f, string view) =>
        Drawing(f, view)["pens"]!.AsArray().OfType<JsonObject>().Where(p => p["texts"] != null).SelectMany(p => p["texts"]!.AsArray().OfType<JsonObject>()).ToList();

    [Fact]
    public void A_text_s_mark_tells_where_its_lines_box_is()
    {
        var f = F();
        var view = "plan:" + f.Storey;
        var id = Text(f, view, "Hello\nworld", 2, 1);
        var b = Box(f, view, id);
        var line = Lines(f, view).Single(t => (string)t["text"]! == "Hello");
        // 1:100: its height (paper mm) a tenth of a metre a millimetre; the top of its first line a height over its point.
        var h = (double)line["height"]! / 10;
        Assert.Equal((2.0, 1 + h, h), ((double)b["x"]!, Math.Round((double)b["y"]!, 6), Math.Round((double)b["h"]!, 6)));
        Assert.Equal((2, 0.0, "left"), ((int)b["lines"]!, (double)b["angle"]!, (string)b["align"]!));
        Assert.Null(b["width"]);
        Assert.Equal(Math.Round(h * TextMeasure.LinePitch, 6), (double)b["pitch"]!, 6);
        var w = TextMeasure.Widest(["Hello", "world"], h, (string)line["font"]!, (bool)line["bold"]!, false);
        Assert.Equal(w, (double)b["w"]!, 5);
        // Its side grips: the middles of its box's sides.
        Assert.Equal(2.0, (double)b["left"]![0]!, 6);
        Assert.Equal(2 + w, (double)b["right"]![0]!, 5);
    }

    [Fact]
    public void A_side_dragged_sets_its_width_and_the_other_side_stays()
    {
        var f = F();
        var view = "plan:" + f.Storey;
        // Centred on its point without a width: its box runs either side of it.
        var id = Text(f, view, "One two three four", 5, 0, new JsonObject { ["align"] = "center" });
        var before = Box(f, view, id);
        var (x0, w0) = ((double)before["x"]!, (double)before["w"]!);
        // The right side dragged in to half its width: the lines wrap, the left side stays.
        f.Run("drafting.setTextWidth", new JsonObject { ["id"] = id, ["side"] = "right", ["to"] = J(x0 + w0 / 2, 3) });
        var e = f.Model.Get(id)!;
        Assert.Equal(w0 / 2, e.Num("width"), 5);
        var after = Box(f, view, id);
        Assert.Equal(x0, (double)after["x"]!, 5);
        Assert.True((int)after["lines"]! >= 2);
        Assert.Equal("center", e.Str("align"));
        // The left side dragged out by a metre: wider by it, the right side where it was.
        var right = x0 + w0 / 2;
        f.Run("drafting.setTextWidth", new JsonObject { ["id"] = id, ["side"] = "left", ["to"] = J(x0 - 1, 0) });
        var wide = Box(f, view, id);
        Assert.Equal(x0 - 1, (double)wide["x"]!, 5);
        Assert.Equal(right, (double)wide["x"]! + (double)wide["w"]!, 5);
        // Each drag one undo step.
        f.Session.Undo();
        Assert.Equal(w0 / 2, f.Model.Get(id)!.Num("width"), 5);
        f.Session.Undo();
        Assert.Null(f.Model.Get(id)!.NumOrNull("width"));
        Assert.Throws<CommandException>(() => f.Run("drafting.setTextWidth", new JsonObject { ["id"] = id, ["side"] = "top", ["to"] = J(0, 0) }));
    }

    [Fact]
    public void An_anchored_text_keeps_the_side_not_dragged_too()
    {
        var f = F();
        var view = "plan:" + f.Storey;
        var id = Text(f, view, "Anchored on its right", 4, 2, new JsonObject { ["anchor"] = "top-right", ["width"] = 3.0 });
        var b = Box(f, view, id);
        var right = (double)b["x"]! + (double)b["w"]!;
        Assert.Equal(4.0, right, 6);
        f.Run("drafting.setTextWidth", new JsonObject { ["id"] = id, ["side"] = "left", ["to"] = J(2, 2) });
        b = Box(f, view, id);
        Assert.Equal((2.0, 4.0), (Math.Round((double)b["x"]!, 6), Math.Round((double)b["x"]! + (double)b["w"]!, 6)));
        Assert.Equal(2.0, f.Model.Get(id)!.Num("width"), 6);
        // The narrowest it goes: its height.
        f.Run("drafting.setTextWidth", new JsonObject { ["id"] = id, ["side"] = "left", ["to"] = J(9, 2) });
        b = Box(f, view, id);
        Assert.Equal((double)b["h"]!, f.Model.Get(id)!.Num("width"), 6);
        Assert.Equal(4.0, (double)b["x"]! + (double)b["w"]!, 6);
    }

    [Fact]
    public void Its_words_are_edited_in_place_in_one_step()
    {
        var f = F();
        var view = "plan:" + f.Storey;
        var id = Text(f, view, "Old words", 0, 0);
        f.Run("drafting.editText", new JsonObject { ["id"] = id, ["text"] = "  New words, and a box  ", ["side"] = "right", ["to"] = J(1.5, 0) });
        var e = f.Model.Get(id)!;
        Assert.Equal(("New words, and a box", "New words, and a box"), (e.Str("text"), e.Name));
        Assert.Equal(1.5, e.Num("width"), 6);
        f.Session.Undo();
        e = f.Model.Get(id)!;
        Assert.Equal(("Old words", (double?)null), (e.Str("text"), e.NumOrNull("width")));
        Assert.Throws<CommandException>(() => f.Run("drafting.editText", new JsonObject { ["id"] = id, ["text"] = "  " }));
    }

    [Fact]
    public void A_new_text_s_editor_opens_at_its_style_s_size()
    {
        var f = F();
        var view = "plan:" + f.Storey;
        var d = (JsonObject)f.Session.Query("drafting.textDefaults", new JsonObject { ["viewId"] = view })!;
        var id = Text(f, view, "Sized", 0, 0);
        var line = Lines(f, view).Single(t => (string)t["text"]! == "Sized");
        Assert.Equal(((double)line["height"]!, 0.1), ((double)d["height"]!, (double)d["mm"]!));
        var taller = (JsonObject)f.Session.Query("drafting.textDefaults", new JsonObject { ["viewId"] = view, ["textHeight"] = 7 })!;
        Assert.Equal(7.0, (double)taller["height"]!);
        Assert.NotNull(f.Model.Get(id));
    }
}
