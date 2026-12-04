using System.IO.Compression;
using System.Text;
using System.Text.Json.Nodes;
using Lapin.Drawing.Documents;
using Lapin.Model;
using Lapin.Platform;
using Lapin.Platform.Documents;

namespace Lapin.Engine.Tests;

/// <summary>
/// Formulas in written documents (decision 1064): <c>{= …}</c> worked out by Lapin's one formula language from the document's
/// fields, an item's inside a repeat and a collection's items among a function's values; a format after the bar written in the
/// document's language; one that does not read missing (listed, marked, never crashing the fill) and none written in DOCX, ODT
/// or PDF; a document without formulas filled as it always was.
/// </summary>
public sealed class DocumentFormulaTests
{
    static readonly DocFormat Ro = new("ro", "metric"), En = new("en", "metric");

    static string Create(Fixture f, JsonArray blocks, string lang = "ro") =>
        (string)f.Run("document.create", new JsonObject
        {
            ["template"] = new JsonObject { ["id"] = "formulas", ["title"] = "Formulas", ["lang"] = lang, ["blocks"] = blocks },
        })!["id"]!;

    static JsonObject P(string text) => new() { ["kind"] = "paragraph", ["text"] = text };

    static (FilledDocument Doc, IReadOnlyList<string> Missing) Fill(Fixture f, string id) => DocumentFill.Fill(f.Session.Reader, f.Model.Get(id)!);

    static List<string> Paragraphs(FilledDocument d) => d.Blocks.OfType<DocParagraph>().Select(p => DocumentJson.Text(p.Runs)).ToList();

    /// <summary>A field's value now, read as the document writes it.</summary>
    static string FieldValue(Fixture f, string key, DocFormat fmt) => DocumentFill.AllFields(f.Session.Reader, fmt).First(x => x.Key == key).Value!;

    static double Num(string text, DocFormat fmt) => DocNumbers.ReadValue(text, fmt).Number!.Value;

    // ------------------------------------------------------------ the shared evaluator

    [Fact]
    public void A_name_that_stands_for_many_values_is_read_among_a_functions_values_only()
    {
        IReadOnlyList<XValue>? List(string n) => n switch
        {
            "rooms" => [XValue.Of(1), XValue.Of(1), XValue.Of(1)],
            "rooms.area" => [XValue.Of(10), XValue.Of(20), XValue.Read("30 m²")],
            _ => null,
        };
        XValue? Name(string n) => n == "areas.built" ? XValue.Of(80) : null;
        Assert.Equal(60, Expr.EvalValue("sum(rooms.area)", Name, null, List).Number);
        Assert.Equal(3, Expr.EvalValue("count(rooms)", Name, null, List).Number);
        Assert.Equal(20, Expr.EvalValue("average(rooms.area)", Name, null, List).Number);
        Assert.Equal(30, Expr.EvalValue("max(rooms.area; 5)", Name, null, List).Number);
        Assert.Equal(0.75, Expr.EvalValue("sum(rooms.area) / areas.built", Name, null, List).Number);
        // A list stands only among a function's values: alone it is an unknown name, and a value after it in a function is a formula.
        Assert.Throws<ExprException>(() => Expr.EvalValue("rooms.area", Name, null, List));
        Assert.Equal(61, Expr.EvalValue("sum(rooms.area; 1)", Name, null, List).Number);
        // Without a list reader nothing changes: the name is read as one value.
        Assert.Equal(80, Expr.EvalValue("max(areas.built)", Name, null).Number);
        // min and max take more than 64 values now (a collection's many items).
        var many = Enumerable.Range(1, 200).Select(i => XValue.Of(i)).ToList();
        Assert.Equal(200, Expr.EvalValue("max(rooms.area)", Name, null, n => n == "rooms.area" ? many : null).Number);
    }

    [Fact]
    public void A_number_is_formatted_with_the_marks_asked_for()
    {
        var ro = DocNumbers.FormatOf(Ro);
        Assert.Equal("0,85", Expr.Format(0.8512, "0.00", ro));
        Assert.Equal("1.234,57", Expr.Format(1234.567, "#,##0.00", ro));
        Assert.Equal("1,234.57", Expr.Format(1234.567, "#,##0.00", DocNumbers.FormatOf(En)));
        Assert.Equal("0,851", Expr.Format(0.8512, null, ro));
        // The invariant one is as it was.
        Assert.Equal("0.85", Expr.Format(0.8512, "0.00"));
    }

    [Fact]
    public void A_fields_value_reads_as_a_number_in_the_documents_language()
    {
        Assert.Equal(1234.5, Num("1.234,50 m²", Ro));
        Assert.Equal(1234, Num("1.234 m²", Ro));
        Assert.Equal(12.5, Num("12,50 m²", Ro));
        Assert.Equal(-1.5, Num("−1,50", Ro));
        Assert.Equal(1234.5, Num("1,234.50 m²", En));
        Assert.Equal(1234, Num("1,234 ft²", En));
        // A room's number is no thousands group: it reads as any live text reads it.
        Assert.Equal(1.01, Num("1.01", Ro));
        Assert.Equal("1.01", DocNumbers.ReadValue("1.01", Ro).Text);
        Assert.Null(DocNumbers.ReadValue("Parter", Ro).Number);
    }

    // ------------------------------------------------------------ filled from the model

    [Fact]
    public void Formulas_compute_from_the_documents_fields_in_its_language()
    {
        var (f, _) = DocumentTests.House();
        f.Run("project.setInfo", new JsonObject { ["client"] = "Ionescu Maria" });
        var id = Create(f, [
            P("Raport: {= areas.usable / areas.built | 0.00}"),
            P("Procent: {= areas.usable / areas.gross * 100 | 0.0} %"),
            P("Încăperi: {= count(rooms)}, suma ariilor {= sum(rooms.area) | #,##0.00} m²"),
            P("**{= upper(project.client)}**, {= project.client}"),
            P("Aria utilă: {= areas.usable}"),
            P("Fără formulă: {{areas.usable}}"),
        ]);
        var (d, missing) = Fill(f, id);
        Assert.Empty(missing);
        var p = Paragraphs(d);
        double usable = Num(FieldValue(f, "areas.usable", Ro), Ro), built = Num(FieldValue(f, "areas.built", Ro), Ro), gross = Num(FieldValue(f, "areas.gross", Ro), Ro);
        Assert.True(usable > 0 && built > 0 && gross > built);
        Assert.Equal("Raport: " + Expr.Format(usable / built, "0.00", DocNumbers.FormatOf(Ro)), p[0]);
        Assert.Contains(',', p[0]);
        Assert.Equal("Procent: " + Expr.Format(usable / gross * 100, "0.0", DocNumbers.FormatOf(Ro)) + " %", p[1]);
        var rooms = DocumentFill.Items(f.Session.Reader, "rooms", Ro);
        Assert.Equal(3, rooms.Count);
        var sum = rooms.Sum(r => Num(r["area"], Ro));
        Assert.Equal($"Încăperi: 3, suma ariilor {Expr.Format(sum, "#,##0.00", DocNumbers.FormatOf(Ro))} m²", p[2]);
        // A text keeps its markup; a field's value given whole is written as the document writes it.
        var bold = d.Blocks.OfType<DocParagraph>().ElementAt(3).Runs;
        Assert.Equal("IONESCU MARIA", bold[0].Text);
        Assert.True(bold[0].Bold);
        Assert.Equal("IONESCU MARIA, Ionescu Maria", p[3]);
        Assert.Equal("Aria utilă: " + FieldValue(f, "areas.usable", Ro), p[4]);
        Assert.Equal("Fără formulă: " + FieldValue(f, "areas.usable", Ro), p[5]);
    }

    [Fact]
    public void Inside_a_repeat_a_formula_reads_the_item_and_the_collection_around_it()
    {
        var (f, _) = DocumentTests.House();
        var id = Create(f, [new JsonObject
        {
            ["kind"] = "repeat", ["over"] = "storeys", ["blocks"] = new JsonArray(new JsonObject
            {
                ["kind"] = "repeat", ["over"] = "rooms", ["where"] = new JsonObject { ["storeyId"] = "{{storey.id}}" },
                ["blocks"] = new JsonArray(P("{{room.name}}: {= room.area * 100 / sum(rooms.area) | 0.0} % ({= storey.rooms} pe {{storey.name}}, {= room.index} din {= count(rooms)})")),
            }),
        }], lang: "en");
        var (d, missing) = Fill(f, id);
        Assert.Empty(missing);
        var p = Paragraphs(d);
        var rooms = DocumentFill.Items(f.Session.Reader, "rooms", En);
        var total = rooms.Sum(r => Num(r["area"], En));
        Assert.Equal(3, p.Count);
        for (var i = 0; i < 3; i++)
        {
            var share = Expr.Format(Num(rooms[i]["area"], En) * 100 / total, "0.0", DocNumbers.FormatOf(En));
            Assert.StartsWith($"{rooms[i]["name"]}: {share} % (", p[i]);
        }
        Assert.Contains("Living: ", p[0]);
        Assert.EndsWith("(2 pe Parter, 1 din 3)", p[0]);
        Assert.EndsWith("(2 pe Parter, 2 din 3)", p[1]);
        Assert.EndsWith("(1 pe Etaj 1, 1 din 3)", p[2]);
        // The shares of all the rooms add up to a hundred.
        Assert.Equal(100, rooms.Sum(r => Num(r["area"], En) * 100 / total), 6);
    }

    [Fact]
    public void A_formula_that_does_not_read_is_missing_with_why_and_never_stops_the_fill()
    {
        var (f, _) = DocumentTests.House();
        var id = Create(f, [
            P("Zero: {= areas.usable / 0}"),
            P("Necunoscut: {= nosuch.field * 2 | 0.00}"),
            P("Gol: {= project.client}"),
            P("Greșit: {= 1 + }"),
            P("Neînchis: {= 1 + 2"),
            P("Bun: {= 1 + 2}"),
            new JsonObject { ["kind"] = "fields", ["skipEmpty"] = true, ["rows"] = new JsonArray(new JsonArray("Raport", "{= nosuch / 2}"), new JsonArray("Doi", "{= 2}")) },
        ]);
        var (d, missing) = Fill(f, id);
        Assert.Equal(["= areas.usable / 0", "= nosuch.field * 2", "= project.client", "= 1 +"], missing);
        var paragraphs = d.Blocks.OfType<DocParagraph>().ToList();
        var zero = paragraphs[0].Runs.Single(r => r.Missing);
        Assert.Equal("= areas.usable / 0", zero.Text);
        Assert.Contains("divides by zero", zero.Note);
        Assert.Contains("has no value", paragraphs[1].Runs.Single(r => r.Missing).Note);
        Assert.Contains("has no value", paragraphs[2].Runs.Single(r => r.Missing).Note);
        // An unclosed formula is text, as live text keeps it.
        Assert.Equal("Neînchis: {= 1 + 2", DocumentJson.Text(paragraphs[4].Runs));
        Assert.Equal("Bun: 3", DocumentJson.Text(paragraphs[5].Runs));
        // A key–value row that skips empty values skips a formula that does not read, and does not list it.
        var table = d.Blocks.OfType<DocTable>().Single();
        Assert.Equal(["2"], table.Rows.Select(r => DocumentJson.Text(r[1])));
        // The preview marks it with why.
        var json = DocumentJson.Run(zero);
        Assert.True((bool)json["missing"]!);
        Assert.Contains("divides by zero", (string)json["note"]!);
    }

    [Fact]
    public void A_document_writes_its_formulas_values_in_docx_odt_and_pdf()
    {
        var (f, _) = DocumentTests.House();
        var id = Create(f, [P("Raport {= count(rooms) * 1.5 | 0.00} gata"), P("Eroare {= 1 / 0} aici")]);
        var (d, _) = Fill(f, id);
        static string Part(byte[] zip, string name)
        {
            using var z = new ZipArchive(new MemoryStream(zip), ZipArchiveMode.Read);
            using var r = new StreamReader(z.GetEntry(name)!.Open(), Encoding.UTF8);
            return r.ReadToEnd();
        }
        var docx = Part(DocumentExport.Write(d, "docx", null), "word/document.xml");
        Assert.Contains("4,50", docx);
        Assert.DoesNotContain("{=", docx);
        Assert.DoesNotContain("1 / 0", docx);
        var odt = Part(DocumentExport.Write(d, "odt", null), "content.xml");
        Assert.Contains("4,50", odt);
        Assert.DoesNotContain("{=", odt);
        Assert.DoesNotContain("1 / 0", odt);
        var texts = DocumentPdf.Pages(d).SelectMany(p => p.Pens).SelectMany(p => p.Texts).Select(t => t.Text).ToList();
        Assert.Contains(texts, t => t.Contains("Raport 4,50 gata"));
        Assert.DoesNotContain(texts, t => t.Contains("1 / 0") || t.Contains("{="));
    }

    [Fact]
    public void A_document_without_formulas_and_the_built_in_templates_are_filled_as_before()
    {
        var (f, _) = DocumentTests.House();
        // Braces that are no formula stay text.
        var id = Create(f, [P("{ a } {=} {{project.name}} {x=1}")]);
        var (d, _) = Fill(f, id);
        Assert.StartsWith("{ a } ", Paragraphs(d)[0]);
        // No built-in template writes a formula, so none leaves one missing.
        foreach (var t in DocumentTemplates.BuiltIn)
        {
            var doc = (string)f.Run("document.create", new JsonObject { ["template"] = t.Id })!["id"]!;
            Assert.DoesNotContain(Fill(f, doc).Missing, k => k.StartsWith("= ", StringComparison.Ordinal));
        }
    }

    [Fact]
    public void The_editor_is_given_the_functions_a_formula_may_call()
    {
        var (f, _) = DocumentTests.House();
        var id = Create(f, [P("x")]);
        var r = (JsonObject)f.Session.Query("document.fields", new JsonObject { ["id"] = id })!;
        var functions = (JsonArray)r["functions"]!;
        Assert.Contains(functions, x => (string?)x!["name"] == "sum" && ((string?)x["signature"])!.StartsWith("sum(", StringComparison.Ordinal));
        Assert.Equal(Expr.FunctionNames.Count, functions.Count);
    }
}
