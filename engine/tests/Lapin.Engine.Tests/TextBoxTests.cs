using System.Text;
using System.Text.Json.Nodes;
using Lapin.Architecture;
using Lapin.Drafting;
using Lapin.Drawing;
using Lapin.Drawing.Import;
using Lapin.Platform;

namespace Lapin.Engine.Tests;

/// <summary>
/// A drafted text's box (GitHub issue 95, decision 1310): its nine anchors, its own bold, italic, underline, overline and
/// strikethrough, its frame, background mask and margin, each by <c>element.update</c> in one undo step, drawn by the engine
/// (the view's pens, so the sheet, the PDF and the DXF show the same), and its lines written to DXF as one MTEXT.
/// </summary>
public class TextBoxTests
{
    static Fixture F() => new(new ArchitectureModule(), new DraftingModule());
    static JsonArray J(double x, double y) => new(x, y);
    static List<JsonObject> Pens(Fixture f, string view) =>
        ((JsonObject)f.Session.Query("view.drawing", new JsonObject { ["id"] = view })!)["pens"]!.AsArray().OfType<JsonObject>().ToList();
    static List<JsonObject> Drawn(Fixture f, string view, string body) =>
        Pens(f, view).Where(p => p["texts"] != null).SelectMany(p => p["texts"]!.AsArray().OfType<JsonObject>()).Where(t => (string)t["text"]! == body).ToList();
    static string Text(Fixture f, string view, string body, double x, double y, JsonObject? more = null)
    {
        var a = new JsonObject { ["viewId"] = view, ["at"] = J(x, y), ["text"] = body };
        if (more != null) foreach (var (k, v) in more) a[k] = v?.DeepClone();
        return (string)f.Run("drafting.addText", a)!["id"]!;
    }
    static void Update(Fixture f, string id, JsonObject attrs) => f.Run("element.update", new JsonObject { ["ids"] = new JsonArray(id), ["attrs"] = attrs });
    /// <summary>The segments of a layer's pens, in the view's coordinates.</summary>
    static List<(double X0, double Y0, double X1, double Y1)> Segments(Fixture f, string view, string layer) =>
        Pens(f, view).Where(p => (string?)p["layer"] == layer && p["segments"] is JsonArray).SelectMany(p =>
        {
            var a = p["segments"]!.AsArray().Select(v => (double)v!).ToArray();
            return Enumerable.Range(0, a.Length / 4).Select(i => (a[4 * i], a[4 * i + 1], a[4 * i + 2], a[4 * i + 3]));
        }).ToList();

    [Fact]
    public void TEXT_s_align_and_fit_lay_a_text_between_two_points()
    {
        // In-app report #249: Align runs the text from one point to the other, its height worked out; Fit keeps the height given,
        // centred between them, lower when it is longer than they are apart.
        var f = F();
        var view = "plan:" + f.Storey;
        var aligned = Text(f, view, "Wall", 0, 0, new JsonObject { ["to"] = J(3, 3), ["between"] = "align" });
        var e = f.Model.Get(aligned)!;
        Assert.Equal(45, e.Num("angle"), 6);
        var t = Drawn(f, view, "Wall").Single();
        var h = (double)t["height"]!;
        Assert.Equal(e.Num("textHeight"), h, 3);
        // At 1:100 its printed width is the 4.243 m between the points.
        var width = TextMeasure.Width("Wall", h * 0.1, (string?)t["font"] ?? "sans", t["bold"] is JsonValue b && (bool)b, false);
        Assert.Equal(Math.Sqrt(18), width, 2);
        Assert.Equal((0.0, 0.0), ((double)t["x"]!, (double)t["y"]!));

        // Fit at 2 mm between points 10 m apart: 2 mm, centred on the middle; between points 0.2 m apart: lower, to fit.
        var fitted = Text(f, view, "Door", 0, 5, new JsonObject { ["to"] = J(10, 5), ["between"] = "fit", ["textHeight"] = 2 });
        Assert.Equal((2.0, "center", 0.0), (f.Model.Get(fitted)!.Num("textHeight"), f.Model.Get(fitted)!.Str("align"), f.Model.Get(fitted)!.Num("angle")));
        var d = Drawn(f, view, "Door").Single();
        Assert.Equal((5.0, "middle"), (Math.Round((double)d["x"]!, 6), (string)d["anchor"]!));
        var tight = f.Model.Get(Text(f, view, "Window", 0, 8, new JsonObject { ["to"] = J(0.2, 8), ["between"] = "fit", ["textHeight"] = 2 }))!;
        Assert.True(tight.Num("textHeight") < 2);
        Assert.Equal(0.2, TextMeasure.Width("Window", tight.Num("textHeight") * 0.1), 2);
        Assert.Throws<CommandException>(() => Text(f, view, "x", 1, 1, new JsonObject { ["to"] = J(1, 1), ["between"] = "align" }));
    }

    [Fact]
    public void A_text_s_anchor_puts_that_point_of_its_box_on_its_point()
    {
        var f = F();
        var view = "plan:" + f.Storey;
        // 1:100: a 2.5 mm text is 0.25 m high in the plan.
        var id = Text(f, view, "Note", 2, 1);
        var plain = Drawn(f, view, "Note").Single();
        var (h, x0) = ((double)plain["height"]! / 1000 * 100, (double)plain["x"]!);
        Assert.Equal(1, (double)plain["y"]!, 6);
        // Top left: the first line's top on the point, its start on it.
        Update(f, id, new JsonObject { ["anchor"] = "top-left" });
        var t = Drawn(f, view, "Note").Single();
        Assert.Equal(("start", 2.0, 1 - h), ((string)t["anchor"]!, Math.Round((double)t["x"]!, 6), Math.Round((double)t["y"]!, 6)));
        // Bottom right: the box's bottom (the hanging letters under the baseline) on the point, the line ending there.
        Update(f, id, new JsonObject { ["anchor"] = "bottom-right" });
        t = Drawn(f, view, "Note").Single();
        Assert.Equal(("end", 2.0, Math.Round(1 + Texts.Descent * h, 6)), ((string)t["anchor"]!, Math.Round((double)t["x"]!, 6), Math.Round((double)t["y"]!, 6)));
        // Middle centre, the alignment its own (left): the lines start at the box's left side, the box centred on the point.
        Update(f, id, new JsonObject { ["anchor"] = "middle-center", ["align"] = "left" });
        t = Drawn(f, view, "Note").Single();
        Assert.Equal("start", (string)t["anchor"]!);
        Assert.True((double)t["x"]! < 2);
        Assert.Equal(1 - h / 2 + Texts.Descent * h / 2, (double)t["y"]!, 6);
        // Taken off: as it was.
        Update(f, id, new JsonObject { ["anchor"] = null, ["align"] = null });
        Assert.Equal(x0, (double)Drawn(f, view, "Note").Single()["x"]!, 6);
        f.Session.Undo();
        Assert.Equal("middle-center", f.Model.Get(id)!.Str("anchor"));
        Assert.Throws<CommandException>(() => Update(f, id, new JsonObject { ["anchor"] = "somewhere" }));
    }

    [Fact]
    public void A_text_in_a_box_of_its_width_is_anchored_by_the_box()
    {
        var f = F();
        var view = "plan:" + f.Storey;
        var id = Text(f, view, "One two three four five six", 0, 0, new JsonObject { ["width"] = 1.0, ["anchor"] = "top-right" });
        var lines = Pens(f, view).Where(p => p["texts"] != null).SelectMany(p => p["texts"]!.AsArray().OfType<JsonObject>()).ToList();
        Assert.True(lines.Count >= 2);
        // Right-justified as its anchor's column, at the box's right side: the point.
        Assert.All(lines, l => Assert.Equal(("end", 0.0), ((string)l["anchor"]!, Math.Round((double)l["x"]!, 6))));
        Assert.True(lines.All(l => (double)l["y"]! < 0));
        Assert.Equal("top-right", f.Model.Get(id)!.Str("anchor"));
    }

    [Fact]
    public void Its_formatting_bold_italic_and_lines_along_its_words()
    {
        var f = F();
        var view = "plan:" + f.Storey;
        var id = Text(f, view, "Mind the step", 0, 0);
        Assert.False((bool)Drawn(f, view, "Mind the step").Single()["bold"]!);
        Update(f, id, new JsonObject { ["bold"] = true, ["italic"] = true });
        var t = Drawn(f, view, "Mind the step").Single();
        Assert.True((bool)t["bold"]!);
        Assert.True((bool?)t["italic"] == true);
        // Underline, overline, strikethrough: a line each along the words, in the text's pen layer.
        Assert.Empty(Segments(f, view, "TEXT"));
        Update(f, id, new JsonObject { ["underline"] = true });
        var under = Segments(f, view, "TEXT").Single();
        Assert.True(under.Y0 < 0 && Math.Abs(under.Y0 - under.Y1) < 1e-9 && under.X1 - under.X0 > 0.5);
        Update(f, id, new JsonObject { ["overline"] = true, ["strike"] = true });
        Assert.Equal(3, Segments(f, view, "TEXT").Count);
        f.Session.Undo();
        Assert.Single(Segments(f, view, "TEXT"));
        // Its own text height over its style's.
        Update(f, id, new JsonObject { ["textHeight"] = 5 });
        Assert.Equal(5, (double)Drawn(f, view, "Mind the step").Single()["height"]!);
    }

    [Fact]
    public void Its_frame_and_background_mask_go_round_its_lines_and_margin()
    {
        var f = F();
        var view = "plan:" + f.Storey;
        // A line of the plan under the text.
        f.Run("drafting.draw", new JsonObject { ["viewId"] = view, ["shape"] = new JsonObject { ["type"] = "line", ["a"] = J(-1, 0.1), ["b"] = J(4, 0.1) } });
        var id = Text(f, view, "Hidden line", 0, 0);
        Assert.Empty(Segments(f, view, "TEXT-FRAME"));
        Update(f, id, new JsonObject { ["frame"] = true });
        var frame = Segments(f, view, "TEXT-FRAME");
        Assert.Equal(4, frame.Count);
        // A millimetre of margin by default (0.1 m at 1:100): the frame's left side 0.1 left of the point.
        Assert.Equal(-0.1, frame.Min(s => Math.Min(s.X0, s.X1)), 6);
        Update(f, id, new JsonObject { ["margin"] = 2, ["frameWeight"] = 0.5, ["frameColor"] = "#ff0000" });
        var pen = Pens(f, view).Single(p => (string?)p["layer"] == "TEXT-FRAME");
        Assert.Equal((0.5, "#ff0000"), ((double)pen["width"]!, (string)pen["stroke"]!));
        Assert.Equal(-0.2, Segments(f, view, "TEXT-FRAME").Min(s => Math.Min(s.X0, s.X1)), 6);
        // The background: a fill after the drafted line, so it masks it; the text over the fill.
        Update(f, id, new JsonObject { ["background"] = "#ffffff" });
        var pens = Pens(f, view);
        var fill = pens.FindIndex(p => (string?)p["fill"] == "#ffffff");
        var line = pens.FindIndex(p => (string?)p["layer"] != "TEXT-FRAME" && (string?)p["layer"] != "TEXT" && p["segments"] is JsonArray s && s.Count == 4 && p["fill"] == null);
        var text = pens.FindIndex(p => p["texts"] is JsonArray ts && ts.Any(t => (string)t!["text"]! == "Hidden line"));
        Assert.True(fill > line && text > fill, $"line {line}, mask {fill}, text {text}");
        f.Session.Undo();
        Assert.DoesNotContain(Pens(f, view), p => (string?)p["fill"] == "#ffffff");
    }

    [Fact]
    public void Its_lines_go_to_DXF_as_one_MTEXT_and_its_frame_as_lines()
    {
        var f = F();
        var view = "plan:" + f.Storey;
        Text(f, view, "First line\nSecond {line}", 1, 1, new JsonObject { ["anchor"] = "top-center" });
        var id = Text(f, view, "Boxed", 3, 1);
        Update(f, id, new JsonObject { ["frame"] = true, ["bold"] = true });
        var bytes = Views.Dxf(f.Session.Reader, Views.Find(f.Model, view)!);
        var raw = Encoding.Latin1.GetString(bytes);
        Assert.Contains("MTEXT", raw);
        Assert.Contains("First line\\PSecond \\{line\\}", raw);
        Assert.Contains("|b1|", raw);
        var doc = DxfReader.Read(bytes);
        var texts = doc.Entities.OfType<DxfText>().ToList();
        // One MTEXT for the two lines (read back a line each), hung from the first line's top, centred on the point.
        var first = texts.Single(t => t.Value == "First line");
        var second = texts.Single(t => t.Value == "Second {line}");
        Assert.Equal((1, 1, 1000.0), (first.HAlign, second.HAlign, Math.Round(first.At.X, 3)));
        Assert.Equal(1000 - first.Height, first.At.Y, 3);
        Assert.Equal(first.Height * 1.4, first.At.Y - second.At.Y, 3);
        Assert.Contains(texts, t => t.Value == "Boxed");
        Assert.Equal(2, System.Text.RegularExpressions.Regex.Matches(raw, "\nMTEXT\r?\n").Count);
        Assert.Contains("TEXT-FRAME", raw);
    }
}
