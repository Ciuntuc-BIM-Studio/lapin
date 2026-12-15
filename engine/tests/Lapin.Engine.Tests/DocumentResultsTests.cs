using System.IO.Compression;
using System.Text;
using System.Text.Json.Nodes;
using System.Text.RegularExpressions;
using Lapin.Architecture;
using Lapin.Model;
using Lapin.Platform;
using Lapin.Platform.Documents;
using Lapin.Scripting;

namespace Lapin.Engine.Tests;

/// <summary>
/// A notebook's results in documents (docs/plan-python-notebook-2.md §1.6, decision 3505): the <c>result</c> block checked,
/// filled as the result was saved (values with their units in the document's language, tables with their totals, Markdown as
/// the document's text, charts laid out as the panel lays them, a provenance line), a stale or missing result marked and
/// listed as to complete, and the DOCX and PDF writing it. A document's edits never make a result stale.
/// </summary>
public sealed class DocumentResultsTests
{
    const string CellCode = "lapin.out.value('q', 12, 'kN/m')";
    const string Script = "# %% [markdown] id=\"intro\"\n# Loads\n\n# %% id=\"calc\"\n" + CellCode + "\n\n# %% [result] id=\"loads\"\n";

    static Fixture New()
    {
        var f = new Fixture(new ArchitectureModule(), new ScriptingModule());
        f.Run("storey.create", []);
        f.Run("scripting.save", new JsonObject { ["name"] = "calc.py", ["code"] = Script });
        return f;
    }

    static JsonArray Items() =>
    [
        new JsonObject { ["kind"] = "md", ["text"] = "## Beam check\nAll **12** beams pass {{not.a.field}}." },
        new JsonObject { ["kind"] = "value", ["name"] = "q", ["value"] = 12.5, ["unit"] = "kN/m", ["label"] = "Line load" },
        new JsonObject { ["kind"] = "value", ["name"] = "L", ["value"] = 6, ["unit"] = "m" },
        new JsonObject { ["kind"] = "table", ["columns"] = new JsonArray("Mark", "Length"), ["rows"] = new JsonArray(new JsonArray("B1", 2.5), new JsonArray("B2", 3.25)), ["total"] = true },
        new JsonObject { ["kind"] = "chart", ["chartKind"] = "line", ["x"] = new JsonArray(0, 2, 4), ["y"] = new JsonArray(new JsonArray(0, 10, 5)), ["title"] = "M per span" },
    ];

    static void Write(Fixture f, string source = "project:calc.py", string id = "loads", JsonArray? items = null) =>
        f.Run("scripting.writeResults", new JsonObject
        {
            ["source"] = source,
            ["cells"] = new JsonArray(new JsonObject
            {
                ["id"] = "calc", ["sha256"] = ScriptingModule.HashOf(CellCode),
                ["results"] = new JsonArray(new JsonObject { ["id"] = id, ["items"] = items ?? Items() }),
            }),
        });

    static string Doc(Fixture f, string lang, params JsonObject[] blocks) => (string)f.Run("document.create", new JsonObject
    {
        ["template"] = new JsonObject { ["id"] = "t", ["title"] = "Calculation note", ["lang"] = lang, ["blocks"] = new JsonArray([.. blocks.Select(b => (JsonNode)b)]) },
    })!["id"]!;

    static JsonObject Block(string source = "script:calc.py#loads", params string[] show)
    {
        var b = new JsonObject { ["kind"] = "result", ["source"] = source };
        if (show.Length > 0) b["show"] = new JsonArray([.. show.Select(s => (JsonNode)s)]);
        return b;
    }

    static JsonObject Preview(Fixture f, string id) => (JsonObject)f.Session.Query("document.preview", new JsonObject { ["id"] = id })!;

    static string RunsText(JsonNode? runs) => string.Concat((runs as JsonArray ?? []).Select(r => (bool?)r!["missing"] == true ? $"⟨{(string?)r!["text"]}⟩" : (string?)r!["text"]));

    /// <summary>The preview's blocks as text, one line each: a heading's, a paragraph's, a list's items, a table's cells, an image's key.</summary>
    static List<string> Lines(JsonObject preview) => ((JsonArray)preview["blocks"]!).Select(b => (string?)b!["kind"] switch
    {
        "heading" => $"H{(int)b!["level"]!} " + RunsText(b["runs"]),
        "paragraph" => RunsText(b!["runs"]),
        "list" => string.Join(" | ", ((JsonArray)b!["items"]!).Select(RunsText)),
        "table" => string.Join(" / ", ((JsonArray)b!["rows"]!).Select(r => string.Join(" | ", ((JsonArray)r!).Select(RunsText)))),
        "image" => "image " + (string?)b!["caption"],
        var k => k ?? "",
    }).ToList();

    static List<string> Missing(JsonObject preview) => ((JsonArray)preview["missing"]!).Select(x => (string)x!).ToList();

    [Fact]
    public void A_result_block_is_checked_when_a_document_keeps_it()
    {
        var f = New();
        var id = Doc(f, "en", Block());
        Assert.Throws<CommandException>(() => f.Run("document.update", new JsonObject { ["id"] = id, ["blocks"] = new JsonArray(new JsonObject { ["kind"] = "result" }) }));
        Assert.Throws<CommandException>(() => f.Run("document.update", new JsonObject { ["id"] = id, ["blocks"] = new JsonArray(Block("calc.py#loads")) }));
        Assert.Throws<CommandException>(() => f.Run("document.update", new JsonObject { ["id"] = id, ["blocks"] = new JsonArray(Block("script:calc.py#bad id")) }));
        Assert.Throws<CommandException>(() => f.Run("document.update", new JsonObject { ["id"] = id, ["blocks"] = new JsonArray(Block("script:calc.py#loads", "pictures")) }));
        f.Run("document.update", new JsonObject { ["id"] = id, ["blocks"] = new JsonArray(Block("script:calc.py#loads", "values", "md")) });

        Assert.Equal(("project:calc.py", "loads"), DocumentResults.Parse("script:calc.py#loads"));
        Assert.Equal(("mine:x.py", "a-1"), DocumentResults.Parse("script:mine:x.py#a-1"));
        Assert.Equal(("project:my#notes.py", "r"), DocumentResults.Parse("script:my#notes.py#r"));
        Assert.Null(DocumentResults.Parse("schedule:x"));
        Assert.Equal("script:calc.py#loads", DocumentResults.SourceOf("project:calc.py", "loads"));
    }

    [Fact]
    public void A_result_is_filled_as_it_was_saved_in_the_documents_language()
    {
        var f = New();
        Write(f);
        var ro = Preview(f, Doc(f, "ro", Block()));
        Assert.Empty(Missing(ro));
        var lines = Lines(ro);
        Assert.Equal("H2 Beam check", lines[0]);
        // Markdown is the result's text, never fields of the document's.
        Assert.Equal("All 12 beams pass {{not.a.field}}.", lines[1]);
        Assert.Equal("Line load (q) | 12,5 kN/m / L | 6,00 m", lines[2]);
        Assert.Equal("B1 | 2,5 / B2 | 3,25 / Total | 5,75", lines[3]);
        Assert.Equal("image M per span", lines[4]);
        Assert.StartsWith("Rezultatul „loads” din calc.py, celula calc", lines[5]);
        var blocks = (JsonArray)ro["blocks"]!;
        Assert.True((bool)blocks[3]!["total"]!);
        Assert.Equal(["Mark", "Length"], ((JsonArray)blocks[3]!["header"]!).Select(x => (string)x!));
        Assert.Equal([1], ((JsonArray)blocks[3]!["numeric"]!).Select(x => (int)x!));

        var en = Lines(Preview(f, Doc(f, "en", Block("script:calc.py#loads", "values", "table"))));
        Assert.Equal("Line load (q) | 12.5 kN/m / L | 6.00 m", en[0]);
        Assert.Equal("B1 | 2.5 / B2 | 3.25 / Total | 5.75", en[1]);
        Assert.StartsWith("Result „loads” of calc.py, cell calc", en[2]);
        Assert.Equal(3, en.Count);

        // Without its provenance line, when the block says so.
        var bare = Block("script:calc.py#loads", "values");
        bare["provenance"] = false;
        Assert.Single(Lines(Preview(f, Doc(f, "en", bare))));
    }

    [Fact]
    public void A_stale_result_is_shown_marked_and_listed_and_a_missing_one_is_marked()
    {
        var f = New();
        Write(f);
        var doc = Doc(f, "en", Block(), Block("script:calc.py#gone"));
        var fresh = Preview(f, doc);
        Assert.Equal(["result:script:calc.py#gone"], Missing(fresh));
        Assert.Contains("⟨result:script:calc.py#gone⟩", Lines(fresh));

        // A document's own edits are not the model: its result stays fresh.
        f.Run("document.update", new JsonObject { ["id"] = doc, ["name"] = "Note 2" });
        Assert.Equal(["result:script:calc.py#gone"], Missing(Preview(f, doc)));

        // The model changed since the run: shown as saved, marked stale, listed.
        f.Run("architecture.addWall", new JsonObject { ["storeyId"] = f.Storey, ["x1"] = 0, ["y1"] = 0, ["x2"] = 5, ["y2"] = 0 });
        var stale = Preview(f, doc);
        Assert.Equal(["stale:script:calc.py#loads", "result:script:calc.py#gone"], Missing(stale));
        var mark = ((JsonArray)stale["blocks"]!)[0]!;
        Assert.Equal("⟨stale:script:calc.py#loads⟩", RunsText(mark["runs"]));
        Assert.Contains("the model changed since", (string?)mark["runs"]![0]!["note"]);
        Assert.Contains("Line load (q) | 12.5 kN/m / L | 6.00 m", Lines(stale));
        f.Session.Undo();
        Assert.Equal(["result:script:calc.py#gone"], Missing(Preview(f, doc)));

        // Its cell's code changed in the project's script.
        f.Run("scripting.save", new JsonObject { ["id"] = f.Model.OfClass(ScriptingModule.Class).Single().Id, ["name"] = "calc.py", ["code"] = Script.Replace("12", "14") });
        Assert.Contains("its cell's code changed since", (string?)((JsonArray)Preview(f, doc)["blocks"]!)[0]!["runs"]![0]!["note"]);

        // A notebook saved nowhere keeps its results for the session only: never in a document.
        Write(f, "mine:loose.py", "r");
        var loose = Preview(f, Doc(f, "en", Block("script:mine:loose.py#r")));
        Assert.Equal(["result:script:mine:loose.py#r"], Missing(loose));
        Assert.Contains("session only", (string?)((JsonArray)loose["blocks"]!)[0]!["runs"]![0]!["note"]);
    }

    [Fact]
    public void Docx_and_pdf_write_a_result_and_the_export_lists_a_stale_one()
    {
        var f = New();
        Write(f);
        var doc = Doc(f, "en", Block());
        var docx = (JsonObject)f.Session.Query("document.export", new JsonObject { ["id"] = doc, ["format"] = "docx" })!;
        Assert.Empty((JsonArray)docx["missing"]!);
        using (var zip = new ZipArchive(new MemoryStream(Convert.FromBase64String((string)docx["data"]!))))
        {
            using var reader = new StreamReader(zip.GetEntry("word/document.xml")!.Open());
            var xml = reader.ReadToEnd();
            foreach (var text in new[] { "Beam check", "12.5 kN/m", "6.00 m", "B2", "3.25", "5.75", "Total", "Result „loads” of calc.py" }) Assert.Contains(text, xml);
        }
        var pdf = Convert.FromBase64String((string)((JsonObject)f.Session.Query("document.export", new JsonObject { ["id"] = doc, ["format"] = "pdf" })!)["data"]!);
        var streams = string.Concat(Streams(pdf));
        foreach (var text in new[] { "(Beam check)", "(12.5 kN/m)", "(Total)", "(5.75)" }) Assert.Contains(text, streams);

        f.Run("architecture.addWall", new JsonObject { ["storeyId"] = f.Storey, ["x1"] = 0, ["y1"] = 0, ["x2"] = 5, ["y2"] = 0 });
        var after = (JsonObject)f.Session.Query("document.export", new JsonObject { ["id"] = doc, ["format"] = "pdf" })!;
        Assert.Equal(["stale:script:calc.py#loads"], ((JsonArray)after["missing"]!).Select(x => (string)x!));
        // The chart is a picture: its pens go to the interface for the DOCX's SVG and PNG.
        Assert.Single((JsonArray)f.Session.Query("document.images", new JsonObject { ["id"] = doc })!);
    }

    [Fact]
    public void A_view_in_a_result_is_drawn_again_by_the_engine_at_its_scale()
    {
        var f = New();
        f.Run("architecture.addWall", new JsonObject { ["storeyId"] = f.Storey, ["x1"] = 0, ["y1"] = 0, ["x2"] = 5, ["y2"] = 0 });
        var level = f.Model.Get(f.Storey)!.Name;
        Write(f, items: [new JsonObject { ["kind"] = "view", ["view"] = level, ["scale"] = 50 }]);
        var p = Preview(f, Doc(f, "en", Block()));
        Assert.Empty(Missing(p));
        var image = ((JsonArray)p["blocks"]!).First(b => (string?)b!["kind"] == "image")!;
        Assert.Equal($"{level} · 1:50", (string?)image["caption"]);
        Assert.NotEmpty((JsonArray)image["pens"]!);
    }

    [Fact]
    public void A_charts_layout_is_the_panels_number_for_number()
    {
        // The same cases as ui/src/modules/scripting/results.test.ts (chartDrawing): one layout on both sides.
        var line = ResultCharts.Layout(new JsonObject { ["chartKind"] = "line", ["x"] = new JsonArray(0, 2, 4), ["y"] = new JsonArray(new JsonArray(0, 10, 5)) });
        Assert.Equal((44.0, 10.0, 350.0, 156.0), line.Box);
        Assert.Equal([(44.0, 156.0), (197.0, 10.0), (350.0, 83.0)], line.Lines[0][0]);
        Assert.Equal([156, 126.8, 97.6, 68.4, 39.2, 10], line.YTicks.Select(t => t.Y));
        Assert.Equal(["0", "2", "4"], line.XTicks.Select(t => t.Label));

        var bars = ResultCharts.Layout(new JsonObject { ["chartKind"] = "bar", ["x"] = new JsonArray("a", "b"), ["y"] = new JsonArray(new JsonArray(3, -1)) });
        Assert.Equal([new ResultCharts.Bar(59.3, 10, 121.4, 109.5, 0), new ResultCharts.Bar(212.3, 119.5, 121.4, 36.5, 0)], bars.Bars);
        Assert.Equal([-1, 0, 1, 2, 3], bars.YTicks.Select(t => t.Value));
        Assert.Equal([0, 0.2, 0.4, 0.6, 0.8, 1], ResultCharts.NiceTicks(0, 1));
        Assert.Equal("1.5", ResultCharts.FormatNumber(1.5, 2));
        Assert.Equal("0", ResultCharts.FormatNumber(-0.0001, 2));
    }

    [Fact]
    public void Markdown_maps_onto_a_documents_blocks()
    {
        var blocks = DocMarkdown.ToBlocks("# Title\n\nSome *text* and __bold__ with A_slab\ngoes on.\n\n- one\n- `two`\n\n1. first\n2) second\n\n> a quote\n\n```\ncode * x\n```\n---\n| a | b |\n|---|---|\n| 1 | 2 |\n#### Deep");
        string Of(JsonNode? b) => (string?)b!["kind"] switch
        {
            "heading" => $"H{(int)b!["level"]!}:{b["text"]}",
            "list" => ((bool)b!["ordered"]! ? "OL:" : "UL:") + string.Join("|", ((JsonArray)b["items"]!).Select(x => (string?)x)),
            _ => ((string?)b!["style"] ?? "P") + ":" + (string?)b["text"],
        };
        Assert.Equal(["H1:Title", "P:Some *text* and **bold** with A_slab goes on.", "UL:one|two", "OL:first|second", "note:a quote", "note:code  x", "note:a · b", "note:1 · 2", "H3:Deep"], blocks.Select(Of));
        Assert.Empty(DocMarkdown.ToBlocks("  \n"));
    }

    static List<string> Streams(byte[] pdf)
    {
        var text = Encoding.Latin1.GetString(pdf);
        var list = new List<string>();
        foreach (Match m in Regex.Matches(text, @"/Length (\d+) /Filter /FlateDecode >>\nstream\n"))
        {
            using var z = new ZLibStream(new MemoryStream(pdf, m.Index + m.Length, int.Parse(m.Groups[1].Value)), CompressionMode.Decompress);
            list.Add(new StreamReader(z, Encoding.Latin1).ReadToEnd());
        }
        return list;
    }
}
