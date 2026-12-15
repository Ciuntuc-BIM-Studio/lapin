using System.Globalization;
using System.Text.Json.Nodes;
using Lapin.Drawing.Documents;
using Lapin.Model;

namespace Lapin.Platform.Documents;

/// <summary>
/// A notebook's results in documents (docs/plan-python-notebook-2.md §1.6, decision 3505): the block
/// <c>{"kind": "result", "source": "script:&lt;notebook&gt;#&lt;result id&gt;", "show": ["values", "table", "chart", "view", "md"]?, "provenance": false?}</c>
/// shows a <see cref="NotebookResults"/> entity the project keeps, as it was saved: its values with their units, its tables as
/// the document's tables (with their total row), its Markdown as the document's text (<see cref="DocMarkdown"/>), its charts as
/// pictures laid out as the Script panel lays them (<see cref="ResultCharts"/>), its views' pictures, and a provenance line.
/// <para>
/// A document never runs Python: a result whose cell's code or the model changed since its run is shown as it is and marked
/// stale (its key <c>stale:&lt;source&gt;</c>, listed as to complete, as an empty field is); one the project does not keep (never
/// written, cleared, or a notebook's saved nowhere, whose results are the session's only) is marked <c>result:&lt;source&gt;</c>.
/// The results are read from <see cref="NotebookResults"/> in the platform, so the documents do not depend on the scripting
/// module: without it, a project simply keeps no results.
/// </para>
/// </summary>
public static class DocumentResults
{
    public const string Prefix = "script:";

    /// <summary>What a result block may show, by its items' kinds (<c>values</c> for the value items).</summary>
    public static readonly string[] Shows = ["values", "table", "chart", "view", "md"];

    /// <summary>
    /// The notebook and result a block's source names: <c>script:calc.py#loads</c> is the project's script calc.py
    /// (<c>project:calc.py</c>), result <c>loads</c>; a notebook key written whole (<c>script:mine:x.py#a</c>) is taken as it
    /// is. Null when the source is not one.
    /// </summary>
    public static (string Source, string Id)? Parse(string? source)
    {
        if (source == null || !source.StartsWith(Prefix, StringComparison.Ordinal)) return null;
        var rest = source[Prefix.Length..].Trim();
        var hash = rest.LastIndexOf('#');
        if (hash <= 0 || hash == rest.Length - 1) return null;
        var notebook = rest[..hash].Trim();
        var id = rest[(hash + 1)..].Trim();
        if (notebook.Length == 0 || !NotebookResults.IsId(id)) return null;
        var key = notebook.StartsWith("project:", StringComparison.Ordinal) || notebook.StartsWith("mine:", StringComparison.Ordinal) || notebook.StartsWith("new:", StringComparison.Ordinal)
            ? notebook : "project:" + notebook;
        return (key, id);
    }

    /// <summary>A block's source for a notebook's result: <c>script:&lt;script&gt;#&lt;id&gt;</c> for a project's script, the notebook's key whole otherwise.</summary>
    public static string SourceOf(string notebook, string id) =>
        Prefix + (notebook.StartsWith("project:", StringComparison.Ordinal) ? notebook["project:".Length..] : notebook) + "#" + id;

    /// <summary>The show a block's item kind falls under.</summary>
    public static string ShowOf(string? kind) => kind == "value" ? "values" : kind ?? "";

    /// <summary>The kinds a block shows: those it lists (known ones), else all.</summary>
    public static HashSet<string> Showing(JsonObject block)
    {
        var listed = (block["show"] as JsonArray ?? []).Select(x => (string?)x).OfType<string>().Where(Shows.Contains).ToHashSet(StringComparer.Ordinal);
        return listed.Count > 0 ? listed : [.. Shows];
    }

    /// <summary>The result a source names and what is known of it now (<see cref="NotebookResults.Describe"/>), or why there is none.</summary>
    public static (Entity? Result, JsonObject? State, string? Why) Find(IModelView m, string source)
    {
        if (Parse(source) is not { } p) return (null, null, "not a notebook's result");
        if (!ScriptOutputs.Persists(p.Source)) return (null, null, "a notebook saved nowhere keeps its results for the session only: save it in the project");
        if (NotebookResults.Find(m, p.Source, p.Id) is not { } e || e.Bool(ScriptOutputs.SessionOnlyKey))
            return (null, null, "the project keeps no such result: run its cell in the notebook");
        return (e, NotebookResults.Describe(e, NotebookResults.CodeCellsOf(m, p.Source), NotebookResults.Fingerprint(m), items: false), null);
    }

    static bool Ro(DocFormat f) => f.Lang.StartsWith("ro", StringComparison.OrdinalIgnoreCase);

    /// <summary>Why a result is stale, in the document's language.</summary>
    public static string StaleText(JsonObject state, DocFormat f)
    {
        var why = (state["why"] as JsonArray ?? []).Select(x => (string?)x).ToList();
        var o = why.Select(w => w switch
        {
            "code" => Ro(f) ? "codul celulei s-a schimbat de atunci" : "its cell's code changed since",
            "cell" => Ro(f) ? "celula care l-a scris nu mai e în notebook" : "the cell that wrote it is no longer in the notebook",
            _ => Ro(f) ? "modelul s-a schimbat de atunci" : "the model changed since",
        });
        return (Ro(f) ? "Rezultat învechit: " : "Stale result: ") + string.Join("; ", o);
    }

    /// <summary>A number of a result written in the document's language: at most <paramref name="digits"/> decimals, trailing zeros dropped.</summary>
    public static string Number(double v, DocFormat f, int digits = 3)
    {
        var s = ResultCharts.FormatNumber(v, digits);
        if (s.Contains('e')) return s;
        var dot = s.IndexOf('.');
        return DocNumbers.Number(double.Parse(s, CultureInfo.InvariantCulture), f, dot < 0 ? 0 : s.Length - dot - 1);
    }

    /// <summary>A value item's number and unit: a length (unit "m") as the documents write lengths (<see cref="DocNumbers.Length"/>), anything else as written, with its unit.</summary>
    public static string ValueText(JsonObject item, DocFormat f)
    {
        var v = Json.Number(item["value"]) ?? 0;
        var unit = (string?)item["unit"] ?? "";
        if (unit == "m") return DocNumbers.Length(v, f);
        if (unit == "m²" || unit == "m2") return DocNumbers.Area(v, f);
        var n = Number(v, f);
        return unit.Length > 0 ? $"{n} {unit}" : n;
    }

    /// <summary>The value items one after the other as a key–value table: the label (its symbol after it), the value with its unit.</summary>
    public static DocTable Values(IReadOnlyList<JsonObject> values, DocFormat f)
    {
        var rows = values.Select(v =>
        {
            var name = (string?)v["name"] ?? "";
            var label = (string?)v["label"] is { Length: > 0 } l ? l : null;
            IReadOnlyList<DocRun> head = label != null ? [new DocRun(label + " "), new DocRun($"({name})", Italic: true)] : [new DocRun(name, Italic: true)];
            return (IReadOnlyList<IReadOnlyList<DocRun>>)[head, [new DocRun(ValueText(v, f))]];
        }).ToList();
        return new DocTable([], rows, new HashSet<int>(), Plain: true);
    }

    static string Cell(JsonNode? n, DocFormat f) => n switch
    {
        null => "",
        JsonValue v when v.TryGetValue<bool>(out var b) => DocNumbers.YesNo(b, f),
        JsonValue v when v.TryGetValue<string>(out var s) => s,
        JsonValue v when Json.Number(v) is { } d => Number(d, f),
        _ => n.ToJsonString(),
    };

    static bool IsNumber(JsonNode? n) => n is JsonValue v && v.GetValueKind() == System.Text.Json.JsonValueKind.Number;
    static bool IsEmpty(JsonNode? n) => n is null || (n is JsonValue v && v.TryGetValue<string>(out var s) && s.Length == 0);

    /// <summary>
    /// A table item as the document's table: its columns as the header, its rows, the columns whose every value is a number
    /// right-aligned, and with <c>total</c> a total row (each such column's sum, „Total” in the first when it is not one), as
    /// the panel's (results.ts <c>tableTotals</c>).
    /// </summary>
    public static DocTable Table(JsonObject item, DocFormat f)
    {
        var rows = (item["rows"] as JsonArray ?? []).Select(r => r as JsonArray ?? []).ToList();
        var columns = (item["columns"] as JsonArray ?? []).Select(c => (string?)c ?? "").ToList();
        var width = Math.Max(columns.Count, rows.Count == 0 ? 0 : rows.Max(r => r.Count));
        var numeric = new HashSet<int>();
        for (var c = 0; c < width; c++)
        {
            var cells = rows.Select(r => c < r.Count ? r[c] : null).Where(x => !IsEmpty(x)).ToList();
            if (cells.Count > 0 && cells.All(IsNumber)) numeric.Add(c);
        }
        var cellsOut = rows.Select(r => (IReadOnlyList<IReadOnlyList<DocRun>>)Enumerable.Range(0, width)
            .Select(c => (IReadOnlyList<DocRun>)(Cell(c < r.Count ? r[c] : null, f) is { Length: > 0 } t ? [new DocRun(t)] : [])).ToList()).ToList();
        var total = item["total"] is JsonValue tv && tv.TryGetValue<bool>(out var tb) && tb;
        if (total)
        {
            var sums = Enumerable.Range(0, width).Select(c =>
            {
                double sum = 0;
                var any = false;
                foreach (var r in rows)
                {
                    var v = c < r.Count ? r[c] : null;
                    if (IsEmpty(v)) continue;
                    if (!IsNumber(v)) return (double?)null;
                    sum += Json.Number(v) ?? 0;
                    any = true;
                }
                return any ? sum : null;
            }).ToList();
            cellsOut.Add(sums.Select((s, c) => (IReadOnlyList<DocRun>)(s is { } v ? [new DocRun(Number(v, f))] : c == 0 ? [new DocRun("Total")] : [])).ToList());
        }
        return new DocTable(columns.Count > 0 ? [.. columns, .. Enumerable.Repeat("", width - columns.Count)] : [], cellsOut, numeric, TotalRow: total);
    }

    /// <summary>The provenance line of a result: which notebook and cell wrote it, when, with which Lapin.</summary>
    public static string Provenance(Entity e, DocFormat f)
    {
        var source = e.Str("source") ?? "";
        var script = source.StartsWith("project:", StringComparison.Ordinal) ? source["project:".Length..] : source;
        var at = DateTimeOffset.TryParse(e.Str("at"), CultureInfo.InvariantCulture, DateTimeStyles.RoundtripKind, out var when)
            ? DocNumbers.Date(when.ToLocalTime().DateTime, f) + " " + when.ToLocalTime().ToString("HH:mm", CultureInfo.InvariantCulture) : null;
        var parts = new List<string>
        {
            Ro(f) ? $"Rezultatul „{e.Str("result")}” din {script}, celula {e.Str("cell")}" : $"Result „{e.Str("result")}” of {script}, cell {e.Str("cell")}",
        };
        if (at != null) parts.Add(at);
        if (e.Str("lapin") is { Length: > 0 } v) parts.Add("Lapin " + v);
        return string.Join(", ", parts) + ".";
    }
}
