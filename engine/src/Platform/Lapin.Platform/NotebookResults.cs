using System.Runtime.CompilerServices;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json.Nodes;
using System.Text.RegularExpressions;
using Lapin.Model;

namespace Lapin.Platform;

/// <summary>
/// A notebook's result cells (docs/plan-python-notebook-2.md §1.4, decision 3503): what a code cell wrote with
/// <c>lapin.out</c> (values with units, tables, Markdown, charts, pictures of views drawn by the engine), one
/// <see cref="Class"/> entity per notebook (its key, <c>project:&lt;name&gt;</c>, <c>mine:&lt;name&gt;</c> or <c>new:</c>) and
/// result id, with its provenance: the cell that made it, when, the SHA-256 of the cell's code, Lapin's version and the
/// model's fingerprint at the run (<see cref="Fingerprint"/>).
/// <para>
/// Written by <c>scripting.writeResults</c> inside the run's one undo step, so Undo brings back the result before; saved in
/// the package for a project's scripts (its rows, and a readable copy as <c>results/&lt;script&gt;#&lt;id&gt;.json</c>), for the
/// session only for any other notebook (the user's answer of 15.12.2026: <see cref="ScriptOutputs.SessionOnlyKey"/>). Never
/// in an IFC export. Whether it is stale is worked out when asked (<see cref="Describe"/>), never stored.
/// </para>
/// </summary>
public static class NotebookResults
{
    public const string Class = "LapinNotebookResult";

    public const int MaxId = 100, MaxItems = 200, MaxRows = 5000, MaxColumns = 50, MaxCellText = 500, MaxText = 20_000, MaxPoints = 5000, MaxSeries = 12;
    /// <summary>The most a result keeps, its items written as JSON (characters).</summary>
    public const int MaxBytes = 8 << 20;

    /// <summary>Classes that are not "the model" for a result's stale mark: the results themselves, what cells made, the scripts, and the written documents that show results (decision 3505).</summary>
    static readonly HashSet<string> NotModel = new(StringComparer.Ordinal) { Class, ScriptOutputs.Class, "LapinScript", Documents.Documents.Class };

    static readonly Regex IdPattern = new("^[A-Za-z0-9_-]+$", RegexOptions.CultureInvariant);

    /// <summary>Whether <paramref name="id"/> is a result's (or a cell's) id: <c>[A-Za-z0-9_-]</c>, at most <see cref="MaxId"/>.</summary>
    public static bool IsId(string? id) => id is { Length: > 0 and <= MaxId } && IdPattern.IsMatch(id);

    /// <summary>The results of a notebook, or of the project (every notebook's) when <paramref name="source"/> is null.</summary>
    public static IEnumerable<Entity> Of(IModelView m, string? source = null) =>
        m.OfClass(Class).Where(e => source == null || e.Str("source") == source);

    public static Entity? Find(IModelView m, string source, string id) => Of(m, source).FirstOrDefault(e => e.Str("result") == id);

    /// <summary>A result's name, as the project browser would show it: the notebook and the result.</summary>
    public static string NameOf(string source, string id) => $"{source} · {id}";

    // ------------------------------------------------------------ items

    /// <summary>
    /// What <c>lapin.out</c> wrote, checked and kept: <c>value {name, value, unit, label?}</c>, <c>table {rows, columns?, total?}</c>,
    /// <c>md {text}</c>, <c>chart {x, y, kind, title?, series?}</c> and <c>view {view, scale?}</c>, the last drawn here by
    /// <paramref name="picture"/> (the view by its id or name, the scale) into <c>{view, name, scale, svg, w, h}</c>.
    /// </summary>
    public static JsonArray Clean(JsonNode? items, Func<string, double?, JsonObject>? picture)
    {
        if (items is not JsonArray list) throw new CommandException("A result's items are a list.");
        if (list.Count > MaxItems) throw new CommandException($"A result holds at most {MaxItems} items.");
        var o = new JsonArray();
        foreach (var n in list)
        {
            if (n is not JsonObject it) throw new CommandException("Each item of a result is an object.");
            var kind = (string?)it["kind"];
            o.Add((JsonNode)(kind switch
            {
                "value" => Value(it),
                "table" => Table(it),
                "md" => new JsonObject { ["kind"] = "md", ["text"] = Text(it["text"], MaxText, "A Markdown item") },
                "chart" => Chart(it),
                "view" => View(it, picture),
                _ => throw new CommandException($"A result has no item of kind „{kind}”: value, table, md, chart or view."),
            }));
        }
        if (o.ToJsonString().Length > MaxBytes) throw new CommandException($"A result is at most {MaxBytes >> 20} MB: write fewer rows or smaller pictures.");
        return o;
    }

    static string Text(JsonNode? n, int max, string what)
    {
        var s = n is JsonValue v && v.TryGetValue<string>(out var t) ? t : throw new CommandException($"{what} has its text.");
        return s.Length <= max ? s : throw new CommandException($"{what} is at most {max} characters.");
    }

    static string? Optional(JsonNode? n, int max) => n is JsonValue v && v.TryGetValue<string>(out var t) ? (t.Length <= max ? t : t[..max]) : null;

    static double Number(JsonNode? n, string what) =>
        Json.Number(n) is { } d && double.IsFinite(d) ? d : throw new CommandException($"{what} is a finite number.");

    static JsonObject Value(JsonObject it)
    {
        var name = Text(it["name"], 100, "A value");
        var o = new JsonObject { ["kind"] = "value", ["name"] = name, ["value"] = Number(it["value"], $"The value „{name}”"), ["unit"] = Optional(it["unit"], 30) ?? "" };
        if (Optional(it["label"], 200) is { Length: > 0 } label) o["label"] = label;
        return o;
    }

    /// <summary>A table's cell: a number, a text (at most <see cref="MaxCellText"/>), a yes/no or nothing.</summary>
    static JsonNode? Cell(JsonNode? n)
    {
        if (n is null) return null;
        if (n is JsonValue v)
        {
            if (v.TryGetValue<bool>(out var b)) return b;
            if (v.TryGetValue<string>(out var s)) return s.Length <= MaxCellText ? s : s[..MaxCellText];
            if (Json.Number(v) is { } d) return double.IsFinite(d) ? d : null;
        }
        var text = n.ToJsonString();
        return text.Length <= MaxCellText ? text : text[..MaxCellText];
    }

    static JsonObject Table(JsonObject it)
    {
        if (it["rows"] is not JsonArray rows) throw new CommandException("A table has its rows.");
        if (rows.Count > MaxRows) throw new CommandException($"A table in a result has at most {MaxRows} rows.");
        var o = new JsonObject { ["kind"] = "table" };
        var width = 0;
        if (it["columns"] is JsonArray cols)
        {
            if (cols.Count > MaxColumns) throw new CommandException($"A table in a result has at most {MaxColumns} columns.");
            o["columns"] = new JsonArray([.. cols.Select(c => (JsonNode)(Optional(c, 200) ?? c?.ToJsonString() ?? ""))]);
            width = cols.Count;
        }
        var kept = new JsonArray();
        foreach (var r in rows)
        {
            if (r is not JsonArray row) throw new CommandException("Each row of a table is a list.");
            if (row.Count > MaxColumns) throw new CommandException($"A table in a result has at most {MaxColumns} columns.");
            width = Math.Max(width, row.Count);
            kept.Add((JsonNode)new JsonArray([.. row.Select(Cell)]));
        }
        o["rows"] = kept;
        if (it["total"] is JsonValue tv && tv.TryGetValue<bool>(out var total) && total) o["total"] = true;
        return o;
    }

    static JsonArray Numbers(JsonNode? n, string what)
    {
        if (n is not JsonArray a) throw new CommandException($"{what} is a list of numbers.");
        if (a.Count > MaxPoints) throw new CommandException($"A chart has at most {MaxPoints} points.");
        return new JsonArray([.. a.Select(x => (JsonNode?)(Json.Number(x) is { } d && double.IsFinite(d) ? d : null))]);
    }

    static JsonObject Chart(JsonObject it)
    {
        if (it["x"] is not JsonArray x) throw new CommandException("A chart has its x values.");
        if (x.Count > MaxPoints) throw new CommandException($"A chart has at most {MaxPoints} points.");
        var kind = (string?)it["chartKind"] ?? "line";
        if (kind is not ("line" or "bar")) throw new CommandException("A chart is a line or a bar chart.");
        // y: one series (numbers) or several (a list of lists), each as long as x.
        var series = new JsonArray();
        if (it["y"] is JsonArray y && y.Count > 0 && y.All(s => s is JsonArray))
        {
            if (y.Count > MaxSeries) throw new CommandException($"A chart has at most {MaxSeries} series.");
            foreach (var s in y) series.Add((JsonNode)Numbers(s, "A chart's series"));
        }
        else series.Add((JsonNode)Numbers(it["y"], "A chart's y"));
        foreach (var s in series)
            if (((JsonArray)s!).Count != x.Count) throw new CommandException("A chart's x and y have as many values.");
        var o = new JsonObject
        {
            ["kind"] = "chart", ["chartKind"] = kind,
            ["x"] = new JsonArray([.. x.Select(v => v is JsonValue jv && jv.TryGetValue<string>(out var s) ? (JsonNode)(s.Length <= 100 ? s : s[..100]) : Json.Number(v) is { } d && double.IsFinite(d) ? d : null)]),
            ["y"] = series,
        };
        if (Optional(it["title"], 200) is { Length: > 0 } title) o["title"] = title;
        if (it["series"] is JsonArray names) o["series"] = new JsonArray([.. names.Take(series.Count).Select(nm => (JsonNode)(Optional(nm, 100) ?? ""))]);
        if (Optional(it["xLabel"], 100) is { Length: > 0 } xl) o["xLabel"] = xl;
        if (Optional(it["yLabel"], 100) is { Length: > 0 } yl) o["yLabel"] = yl;
        return o;
    }

    static JsonObject View(JsonObject it, Func<string, double?, JsonObject>? picture)
    {
        var view = Text(it["view"], 300, "A view's picture");
        double? scale = it["scale"] is { } sn ? Number(sn, "A picture's scale") : null;
        if (picture == null) throw new CommandException("Pictures of views are drawn where the project is open.");
        var drawn = picture(view, scale);
        drawn["kind"] = "view";
        return drawn;
    }

    // ------------------------------------------------------------ writing

    /// <summary>One result as <c>scripting.writeResults</c> keeps it.</summary>
    public sealed record Written(string Source, string Id, string Cell, string? Sha256, string At, string Lapin, string Model, JsonArray Items);

    public static JsonObject Attrs(Written w)
    {
        var o = new JsonObject
        {
            ["source"] = w.Source, ["result"] = w.Id, ["cell"] = w.Cell, ["at"] = w.At, ["lapin"] = w.Lapin, ["model"] = w.Model, ["items"] = w.Items,
        };
        if (w.Sha256 != null) o["sha256"] = w.Sha256;
        if (!ScriptOutputs.Persists(w.Source)) o[ScriptOutputs.SessionOnlyKey] = true;
        return o;
    }

    // ------------------------------------------------------------ the model's fingerprint

    sealed class Box(long revision, string value) { public long Revision { get; } = revision; public string Value { get; } = value; }
    static readonly ConditionalWeakTable<IModelView, Box> _fingerprints = [];
    static readonly ConditionalWeakTable<Entity, StrongBox<(ulong, ulong)>> _entityHashes = [];
    static readonly ConditionalWeakTable<Relation, StrongBox<(ulong, ulong)>> _relationHashes = [];

    static (ulong, ulong) HashOf(string text)
    {
        Span<byte> h = stackalloc byte[32];
        SHA256.HashData(Encoding.UTF8.GetBytes(text), h);
        return (BitConverter.ToUInt64(h[..8]), BitConverter.ToUInt64(h[8..16]));
    }

    static (ulong, ulong) Of(Entity e) => _entityHashes.GetValue(e, x => new(HashOf($"{x.Id}\0{x.Class}\0{x.Name}\0{x.PredefinedType}\0{Canonical(x.Attrs)}"))).Value;

    static (ulong, ulong) Of(Relation r) => _relationHashes.GetValue(r, x => new(HashOf($"{x.Id}\0{x.Class}\0{x.Relating}\0{string.Join('\u0001', x.Related)}\0{Canonical(x.Attrs)}"))).Value;

    /// <summary>JSON with each object's keys in order and numbers in one spelling: the same for the same content, whatever order a load gave the keys.</summary>
    static string Canonical(JsonNode? n)
    {
        var b = new StringBuilder();
        void Write(JsonNode? x)
        {
            switch (x)
            {
                case null: b.Append("null"); break;
                case JsonObject o:
                    b.Append('{');
                    foreach (var (k, v) in o.OrderBy(p => p.Key, StringComparer.Ordinal)) { b.Append(JsonValue.Create(k).ToJsonString()).Append(':'); Write(v); b.Append(','); }
                    b.Append('}');
                    break;
                case JsonArray a:
                    b.Append('[');
                    foreach (var v in a) { Write(v); b.Append(','); }
                    b.Append(']');
                    break;
                default:
                    b.Append(Json.Number(x) is { } d && x.GetValueKind() == System.Text.Json.JsonValueKind.Number ? d.ToString("R", System.Globalization.CultureInfo.InvariantCulture) : x.ToJsonString());
                    break;
            }
        }
        Write(n);
        return b.ToString();
    }

    /// <summary>
    /// The model as a short text that changes exactly when its content does (every entity's and relationship's id, class,
    /// name and attributes; not the results, what cells made, the scripts, or what the session keeps for itself): the same
    /// after the project is saved and opened again, and back to what it was when an undo puts the model back. Each part's
    /// SHA-256 is worked out once (entities are immutable) and summed in any order; the whole kept per model revision.
    /// </summary>
    public static string Fingerprint(IModelView m)
    {
        if (_fingerprints.TryGetValue(m, out var box) && box.Revision == m.Revision) return box.Value;
        ulong a = 0, b = 0, n = 0;
        foreach (var e in m.AnyOrder)
        {
            if (NotModel.Contains(e.Class) || e.Bool(ScriptOutputs.SessionOnlyKey)) continue;
            var (x, y) = Of(e);
            a += x; b += y; n++;
        }
        foreach (var r in m.Relations)
        {
            var (x, y) = Of(r);
            a += x; b += y; n++;
        }
        var value = $"{a:x16}{b:x16}{n:x}";
        _fingerprints.AddOrUpdate(m, new Box(m.Revision, value));
        return value;
    }

    // ------------------------------------------------------------ a script's cells

    static readonly Regex Marker = new(@"^#\s*%%(?:\s+\[([A-Za-z]+)\])?(?:\s+(.*))?$", RegexOptions.CultureInvariant | RegexOptions.IgnoreCase);
    static readonly Regex IdMeta = new(@"(?:^|\s)id=""?([A-Za-z0-9_-]+)""?(?=\s|$)", RegexOptions.CultureInvariant);

    /// <summary>
    /// A notebook's code cells by id, as the Script panel reads the <c>.py</c> (ui/src/modules/scripting/notebook.ts): each
    /// <c># %%</c> marker with <c>id="…"</c> (the first of an id counts), its code without the blank lines at its ends. What a
    /// result's code is compared with when the window does not send the cells (a project's script, for a document).
    /// </summary>
    public static Dictionary<string, string> CodeCells(string script)
    {
        var lines = script.Replace("\r\n", "\n").Split('\n');
        var cells = new Dictionary<string, string>(StringComparer.Ordinal);
        var marks = new List<(int Line, string? Kind, string? Id)>();
        for (var i = 0; i < lines.Length; i++)
            if (Marker.Match(lines[i]) is { Success: true } mk)
                marks.Add((i, mk.Groups[1].Success ? mk.Groups[1].Value.ToLowerInvariant() : null, IdMeta.Match(mk.Groups[2].Value) is { Success: true } im ? im.Groups[1].Value : null));
        for (var k = 0; k < marks.Count; k++)
        {
            var (line, kind, id) = marks[k];
            if (id == null || cells.ContainsKey(id) || kind is not (null or "code")) { if (id != null) cells.TryAdd(id, "\0"); continue; }
            var end = k + 1 < marks.Count ? marks[k + 1].Line : lines.Length;
            var body = lines[(line + 1)..end].ToList();
            while (body.Count > 0 && body[0].Trim().Length == 0) body.RemoveAt(0);
            while (body.Count > 0 && body[^1].Trim().Length == 0) body.RemoveAt(body.Count - 1);
            cells[id] = string.Join('\n', body);
        }
        // An id taken by a cell that is not code (a duplicate's place holder) is no code cell.
        foreach (var key in cells.Where(c => c.Value == "\0").Select(c => c.Key).ToList()) cells.Remove(key);
        return cells;
    }

    /// <summary>The code cells of a notebook the engine holds itself: a project's script by its name; null for any other.</summary>
    public static Dictionary<string, string>? CodeCellsOf(IModelView m, string source)
    {
        if (!source.StartsWith("project:", StringComparison.Ordinal)) return null;
        var name = source["project:".Length..];
        return m.OfClass("LapinScript").FirstOrDefault(s => s.Name == name) is { } script ? CodeCells(script.Str("code") ?? "") : null;
    }

    // ------------------------------------------------------------ reading

    /// <summary>
    /// A result as the queries give it: <c>{id, source, script, cell, at, sha256, lapin, model, sessionOnly, stale, why, items?}</c>.
    /// Stale, worked out now: its cell's code is not the code that made it (<c>why: "code"</c>; <c>"cell"</c> when the notebook
    /// has no such code cell any more), or the model changed since the run (<c>"model"</c>). <paramref name="codes"/>: the
    /// notebook's code cells by id as they are now (null: not known, the code is not compared).
    /// </summary>
    public static JsonObject Describe(Entity e, IReadOnlyDictionary<string, string>? codes, string fingerprint, bool items)
    {
        var source = e.Str("source") ?? "";
        var colon = source.IndexOf(':');
        var cell = e.Str("cell") ?? "";
        var sha = e.Str("sha256");
        var why = new JsonArray();
        if (codes != null)
        {
            if (!codes.TryGetValue(cell, out var code)) why.Add((JsonNode)"cell");
            else if (sha != null && Hashes.Script(code) != sha) why.Add((JsonNode)"code");
        }
        if (e.Str("model") != fingerprint) why.Add((JsonNode)"model");
        var o = new JsonObject
        {
            ["id"] = e.Str("result"), ["entity"] = e.Id, ["source"] = source, ["script"] = colon >= 0 ? source[(colon + 1)..] : source, ["cell"] = cell,
            ["at"] = e.Str("at"), ["sha256"] = sha, ["lapin"] = e.Str("lapin"), ["model"] = e.Str("model"),
            ["sessionOnly"] = e.Bool(ScriptOutputs.SessionOnlyKey), ["stale"] = why.Count > 0, ["why"] = why,
        };
        if (items) o["items"] = e.Attrs["items"]?.DeepClone() ?? new JsonArray();
        else o["count"] = (e.Attrs["items"] as JsonArray)?.Count ?? 0;
        return o;
    }

    /// <summary><c>{cellId: code}</c> as the window sends a notebook's code cells; null when it sends none.</summary>
    public static Dictionary<string, string>? Codes(JsonNode? n)
    {
        if (n is not JsonObject o) return null;
        var d = new Dictionary<string, string>(StringComparer.Ordinal);
        foreach (var (k, v) in o) if (v is JsonValue jv && jv.TryGetValue<string>(out var s)) d[k] = s;
        return d;
    }

    /// <summary>The package's readable copies of a project's results: <c>results/&lt;script&gt;#&lt;id&gt;.json</c>, the session's own left out.</summary>
    public static IEnumerable<(string Path, string Text)> Texts(IModelView m)
    {
        foreach (var e in m.OfClass(Class).OrderBy(x => x.Str("source"), StringComparer.Ordinal).ThenBy(x => x.Str("result"), StringComparer.Ordinal))
        {
            if (e.Bool(ScriptOutputs.SessionOnlyKey) || e.Str("source") is not { } source || !ScriptOutputs.Persists(source)) continue;
            var script = source["project:".Length..];
            var id = e.Str("result");
            if (!IsId(id) || script.Length == 0 || script.IndexOfAny(['/', '\\', ':', '\0']) >= 0 || script.StartsWith('.')) continue;
            var copy = e.CloneAttrs();
            copy.Remove(ScriptOutputs.SessionOnlyKey);
            var path = $"results/{script}#{id}.json";
            if (path.Length - "results/".Length > 200) continue;
            yield return (path, copy.ToJsonString(new System.Text.Json.JsonSerializerOptions { WriteIndented = true, Encoder = System.Text.Encodings.Web.JavaScriptEncoder.UnsafeRelaxedJsonEscaping }));
        }
    }
}
