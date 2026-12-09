using System.Text;
using System.Text.Json.Nodes;
using Lapin.Architecture;
using Lapin.Drafting;
using Lapin.Drawing;
using Lapin.Drawing.Export;
using Lapin.Drawing.Import;
using Lapin.Platform;

namespace Lapin.Engine.Tests;

/// <summary>
/// A text formatted in parts (forum topic 409, docs/plan-rich-text.md T2–T4): its paragraphs of runs kept as <c>rich</c> beside
/// its plain <c>text</c>; the engine lays the runs out (each piece its own pen text in its weight, height and colour, sub- and
/// superscripts smaller and moved, lines along the words, list markers at the indent, wrapped across runs), so the screen, the
/// sheet and the PDF print the same; DXF writes one MTEXT with its codes and reads them back into the same runs.
/// </summary>
public class RichTextTests
{
    static Fixture F() => new(new ArchitectureModule(), new DraftingModule());
    static JsonArray J(double x, double y) => new(x, y);
    static JsonObject Run(string t, JsonObject? f = null) { var o = new JsonObject { ["t"] = t }; if (f != null) foreach (var (k, v) in f) o[k] = v?.DeepClone(); return o; }
    static JsonObject Para(params JsonObject[] runs) => new() { ["runs"] = new JsonArray([.. runs]) };
    static JsonObject With(JsonObject p, JsonObject more) { foreach (var (k, v) in more) p[k] = v?.DeepClone(); return p; }
    static string Text(Fixture f, string view, JsonArray rich, double x = 0, double y = 0, JsonObject? more = null)
    {
        var a = new JsonObject { ["viewId"] = view, ["at"] = J(x, y), ["rich"] = rich };
        if (more != null) foreach (var (k, v) in more) a[k] = v?.DeepClone();
        return (string)f.Run("drafting.addText", a)!["id"]!;
    }
    static List<JsonObject> Pens(Fixture f, string view) =>
        ((JsonObject)f.Session.Query("view.drawing", new JsonObject { ["id"] = view })!)["pens"]!.AsArray().OfType<JsonObject>().ToList();
    static List<(JsonObject T, string? Color)> Drawn(Fixture f, string view) =>
        Pens(f, view).Where(p => p["texts"] != null).SelectMany(p => p["texts"]!.AsArray().OfType<JsonObject>().Select(t => (t, (string?)p["stroke"]))).ToList();

    [Fact]
    public void Its_formatting_is_kept_beside_its_plain_words()
    {
        var f = F();
        var view = "plan:" + f.Storey;
        var id = Text(f, view, [Para(Run("Wall "), Run("W1", new() { ["b"] = true }), Run(" here")), Para(Run("Second"))]);
        var e = f.Model.Get(id)!;
        Assert.Equal("Wall W1 here\nSecond", e.Str("text"));
        Assert.Equal(3, e.Attrs["rich"]![0]!["runs"]!.AsArray().Count);
        // Words without formatting keep none (a text as before); empty words are refused.
        var plain = Text(f, view, [Para(Run("Just "), Run("words"))]);
        Assert.Null(f.Model.Get(plain)!.Attrs["rich"]);
        Assert.Equal("Just words", f.Model.Get(plain)!.Str("text"));
        Assert.Throws<CommandException>(() => Text(f, view, [Para(Run("  "))]));
        Assert.Throws<CommandException>(() => Text(f, view, [Para(Run("x", new() { ["color"] = "red" }))]));
        Assert.Throws<CommandException>(() => Text(f, view, [With(Para(Run("x")), new() { ["list"] = "stars" })]));
    }

    [Fact]
    public void The_engine_lays_out_its_runs_each_in_its_own_look()
    {
        var f = F();
        var view = "plan:" + f.Storey;
        Text(f, view, [Para(Run("Area 12 m"), Run("2", new() { ["sup"] = true }), Run(" red", new() { ["color"] = "#cc0000", ["b"] = true }), Run(" big", new() { ["height"] = 5.0, ["u"] = true }))]);
        var drawn = Drawn(f, view);
        var area = drawn.Single(d => (string)d.T["text"]! == "Area 12 m").T;
        var sup = drawn.Single(d => (string)d.T["text"]! == "2").T;
        var red = drawn.Single(d => ((string)d.T["text"]!).Trim() == "red");
        var big = drawn.Single(d => ((string)d.T["text"]!).Trim() == "big").T;
        var h = (double)area["height"]!;
        // The superscript: 0.6 of the height, raised a third of it (1:100: a paper mm a tenth of a metre), after the words before it.
        Assert.Equal(h * Texts.ScriptSize, (double)sup["height"]!, 6);
        Assert.Equal((double)area["y"]! + h * Texts.SupRaise / 10, (double)sup["y"]!, 6);
        Assert.True((double)sup["x"]! > (double)area["x"]!);
        Assert.Equal((true, "#cc0000"), ((bool)red.T["bold"]!, red.Color));
        Assert.Equal(5.0, (double)big["height"]!);
        Assert.Equal((false, (string?)"start"), ((bool)area["bold"]!, (string?)area["anchor"]));
        // The big run is underlined by a line of its own.
        Assert.Contains(Pens(f, view), p => (string?)p["layer"] == "TEXT" && p["segments"] is JsonArray s && s.Count >= 4);
    }

    [Fact]
    public void Its_lines_wrap_across_runs_and_lists_hang_their_markers()
    {
        var f = F();
        var view = "plan:" + f.Storey;
        var bullet = new JsonObject { ["list"] = "bullet" };
        var number = new JsonObject { ["list"] = "number" };
        Text(f, view, [
            Para(Run("Notes:")),
            With(Para(Run("first point")), bullet), With(Para(Run("second")), bullet),
            With(Para(Run("one")), number), With(Para(Run("two")), number), With(Para(Run("nested")), new() { ["list"] = "number", ["level"] = 1 }),
            With(Para(Run("centred")), new() { ["align"] = "center" }),
        ], 0, 0, new JsonObject { ["width"] = 4.0 });
        var drawn = Drawn(f, view).Select(d => d.T).ToList();
        string[] markers = ["•", "1.", "2.", "a."];
        foreach (var m in markers) Assert.Contains(drawn, t => (string)t["text"]! == m);
        Assert.Equal(2, drawn.Count(t => (string)t["text"]! == "•"));
        // A marker hangs at its level's indent, its words a step further in (two heights each).
        var step = Texts.IndentStep * (double)drawn.First(t => (string)t["text"]! == "Notes:")["height"]! / 10;
        var dot = drawn.First(t => (string)t["text"]! == "•");
        var first = drawn.First(t => ((string)t["text"]!).StartsWith("first"));
        Assert.Equal((0.0, step), (Math.Round((double)dot["x"]!, 6), Math.Round((double)first["x"]!, 6)));
        Assert.Equal(step, (double)drawn.First(t => (string)t["text"]! == "a.")["x"]!, 6);
        // Each paragraph a line lower; the centred one in the middle of the box.
        Assert.True((double)first["y"]! < (double)drawn.First(t => (string)t["text"]! == "Notes:")["y"]!);
        var centred = drawn.First(t => (string)t["text"]! == "centred");
        Assert.True((double)centred["x"]! > 1);

        // Wrapped at a narrow width across runs: bold and plain words on several lines, none wider than the box.
        var id = Text(f, view, [Para(Run("one two three "), Run("four five six", new() { ["b"] = true }), Run(" seven eight"))], 10, 0, new JsonObject { ["width"] = 1.0 });
        var mine = Drawn(f, view).Select(d => d.T).Where(t => (double)t["x"]! >= 10 - 1e-9 && ((string)t["text"]!).Length > 0).ToList();
        Assert.True(mine.Select(t => Math.Round((double)t["y"]!, 6)).Distinct().Count() >= 3);
        Assert.All(mine, t => Assert.True((double)t["x"]! + TextMeasure.Width((string)t["text"]!, (double)t["height"]! / 10, null, (bool)t["bold"]!) <= 11 + 0.05));
        Assert.Contains(mine, t => (bool)t["bold"]!);
        Assert.NotNull(f.Model.Get(id));
    }

    [Fact]
    public void Edited_in_one_step_its_formatting_goes_when_its_words_change_elsewhere()
    {
        var f = F();
        var view = "plan:" + f.Storey;
        var id = Text(f, view, [Para(Run("Old"))]);
        f.Run("drafting.editText", new JsonObject { ["id"] = id, ["rich"] = new JsonArray(Para(Run("New "), Run("bold", new() { ["b"] = true }))), ["textStyle"] = "Title" });
        var e = f.Model.Get(id)!;
        Assert.Equal(("New bold", "Title"), (e.Str("text"), e.Str("textStyle")));
        Assert.NotNull(e.Attrs["rich"]);
        // The same words typed plainly keep their formatting; other words take it off.
        f.Run("drafting.editText", new JsonObject { ["id"] = id, ["text"] = "New bold" });
        Assert.NotNull(f.Model.Get(id)!.Attrs["rich"]);
        // Changed in the properties: drawn plain (its formatting no longer says its words).
        f.Run("element.update", new JsonObject { ["ids"] = new JsonArray(id), ["attrs"] = new JsonObject { ["text"] = "Other" } });
        Assert.Contains(Drawn(f, view), d => (string)d.T["text"]! == "Other");
        f.Run("drafting.editText", new JsonObject { ["id"] = id, ["text"] = "Plain now" });
        Assert.Null(f.Model.Get(id)!.Attrs["rich"]);
        f.Session.Undo();
        f.Session.Undo();
        f.Session.Undo();
        Assert.Equal("New bold", f.Model.Get(id)!.Str("text"));
    }

    [Fact]
    public void DXF_writes_one_MTEXT_with_its_codes_and_reads_them_back()
    {
        var f = F();
        var view = "plan:" + f.Storey;
        Text(f, view, [
            Para(Run("H"), Run("2", new() { ["sub"] = true }), Run("O and "), Run("bold", new() { ["b"] = true }), Run(" red", new() { ["color"] = "#ff0000" }), Run(" big", new() { ["height"] = 5.0 })),
            With(Para(Run("a point")), new() { ["list"] = "bullet" }),
            With(Para(Run("centred")), new() { ["align"] = "center" }),
        ], 1, 1, new JsonObject { ["width"] = 5.0 });
        var bytes = Views.Dxf(f.Session.Reader, Views.Find(f.Model, view)!);
        var raw = Encoding.Latin1.GetString(bytes);
        Assert.Single(System.Text.RegularExpressions.Regex.Matches(raw, "\nMTEXT\r?\n"));
        Assert.Contains("\\S^2;", raw);
        Assert.Contains("|b1|", raw);
        Assert.Contains("\\c255;", raw); // red, blue-green-red as AutoCAD keeps it
        Assert.Contains("\\H2x;", raw);
        Assert.Contains("\\P", raw);
        Assert.Contains("qc", raw);
        Assert.Contains("^I", raw);
        // No piece of it written again as a TEXT of its own.
        Assert.DoesNotContain("\nTEXT\r\n", raw.Replace("\nTEXT-", "\nX-"));

        var doc = DxfReader.Read(bytes);
        var head = doc.Entities.OfType<DxfText>().Single(t => t.Rich != null);
        var paras = head.Rich!;
        Assert.Equal(3, paras.Count);
        Assert.Contains(paras[0].Runs, r => r.Text == "2" && r.Sub);
        Assert.Contains(paras[0].Runs, r => r.Text == "bold" && r.Bold);
        Assert.Contains(paras[0].Runs, r => r.Text.Trim() == "red" && r.Color == "#ff0000");
        Assert.Contains(paras[0].Runs, r => r.Text.Trim() == "big" && Math.Abs(r.Height - 2) < 1e-6);
        Assert.Equal(("bullet", "a point"), (paras[1].List, string.Concat(paras[1].Runs.Select(r => r.Text))));
        Assert.Equal("center", paras[2].Align);

        // Imported into a drafting view: one text with the same formatting.
        var g = F();
        var into = "plan:" + g.Storey;
        g.Run("drafting.importDxf", new JsonObject { ["viewId"] = into, ["name"] = "rich.dxf", ["data"] = Convert.ToBase64String(bytes) });
        var texts = g.Model.OfClass(Lapin.Model.IfcClass.Annotation).Where(e => e.PredefinedType == "TEXT").ToList();
        var rich = texts.Single(e => e.Attrs["rich"] != null);
        Assert.Equal("H2O and bold red big\na point\ncentred", rich.Str("text"));
        Assert.DoesNotContain(texts, e => e.Str("text") == "a point");
        var back = RichText.Of(rich)!;
        Assert.Contains(back[0].Runs, r => r.T == "2" && r.Sub);
        Assert.Equal(("bullet", "center"), (back[1].List, back[2].Align));
    }

    [Fact]
    public void MTEXT_codes_from_AutoCAD_read_into_runs()
    {
        var paras = MTextRich.Parse("{\\fArial|b1|i0|c0|p34;Bold} plain {\\L under\\l} {\\C1;red} \\H2.5;big\\P\\pxi-2,l2,t2;•^Ilisted\\P{\\c16711680;blue}", 2.5);
        Assert.Equal(3, paras.Count);
        Assert.Contains(paras[0].Runs, r => r.Text == "Bold" && r.Bold);
        Assert.Contains(paras[0].Runs, r => r.Text.Trim() == "under" && r.Under);
        Assert.Contains(paras[0].Runs, r => r.Text == "red" && r.Color == "#ff0000");
        Assert.Contains(paras[0].Runs, r => r.Text == "big" && Math.Abs(r.Height - 1) < 1e-6);
        Assert.Equal(("bullet", 0, "listed"), (paras[1].List, paras[1].Level, string.Concat(paras[1].Runs.Select(r => r.Text))));
        Assert.Equal("#0000ff", paras[2].Runs.Single().Color);
        Assert.False(MTextRich.Formatted(MTextRich.Parse("Just\\Pwords", 2.5)));
    }

    [Fact]
    public void The_editor_s_symbols_print_in_the_PDF()
    {
        // ui/src/viewport/inPlaceText/TextToolbar.tsx SYMBOLS: each one the PDF can write.
        Assert.Equal("", string.Concat("°±Ø²³×÷µ½¼¾€§©®·•–—ΔΩΣαβγλπφ".Where(ch => !PdfWriter.CanEncode(ch))));
    }
}
