using System.Security.Cryptography;
using System.Text;
using System.Text.Json.Nodes;
using Lapin.Model;

namespace Lapin.Platform.Documents;

/// <summary>
/// A notebook as a calculation note (docs/plan-python-notebook-2.md §2 and stage 6, decision 3513): <c>document.fromNotebook</c>
/// makes a <see cref="Documents"/> document of a project's notebook, so it prints, and goes to PDF and DOCX, through the
/// documents' one export path. Its Markdown cells become the document's headings, paragraphs and lists (<see cref="DocMarkdown"/>),
/// its result cells result blocks (decision 3505, each with its provenance line), its calculation cells a paragraph per line with
/// the values put in (decision 3506, <see cref="CalcLines"/>); code, prompts and references stay in the
/// notebook (a document has no code block). Each block made from a cell carries the cell's id (<c>nb</c>) and a hash of what was
/// made (<c>nbHash</c>).
/// <para>
/// Made again from the same notebook (the document remembers it, <c>notebook</c>), the document keeps its id and what the user
/// did to it: the blocks added by hand stay after the cell they followed (at the end when that cell is gone), and a cell whose
/// blocks were edited by hand keeps the edited blocks rather than its new ones (listed in <c>kept</c>, so the user knows).
/// </para>
/// </summary>
public static class NotebookNote
{
    /// <summary>The attribute of a document made from a notebook: the notebook's key (<c>project:&lt;script&gt;</c>).</summary>
    public const string NotebookKey = "notebook";

    /// <summary>
    /// A cell as the Script panel sends it: its kind (<c>code</c>, <c>markdown</c>, <c>result</c>, <c>refs</c>, <c>prompt</c>,
    /// <c>calc</c>), id and text; a calculation cell also the values it read from Python at its last run (<c>inputs</c>, as
    /// <c>calc.evaluate</c> takes them).
    /// </summary>
    public sealed record Cell(string Kind, string Id, string Source, JsonObject? Inputs = null);

    public const int MaxCells = 2000;

    /// <summary>The cells a command gives, checked: a list of <c>{kind, id, source}</c>, each id a cell's.</summary>
    public static List<Cell> Cells(JsonNode? n)
    {
        if (n is not JsonArray a) throw new CommandException("Which cells? A list of {kind, id, source}.");
        if (a.Count > MaxCells) throw new CommandException($"A notebook has at most {MaxCells} cells.");
        var o = new List<Cell>();
        foreach (var x in a)
        {
            if (x is not JsonObject c) throw new CommandException("A cell is {kind, id, source}.");
            var id = (string?)c["id"];
            if (!NotebookResults.IsId(id)) throw new CommandException("A cell's id is made of letters, digits, _ and -.");
            o.Add(new Cell((string?)c["kind"] ?? "code", id!, (string?)c["source"] ?? "", c["inputs"] is JsonObject inputs ? (JsonObject)inputs.DeepClone() : null));
        }
        return o;
    }

    /// <summary>
    /// The blocks a cell makes in the note: a Markdown cell its text's blocks, a result cell its result block, a calculation cell
    /// a paragraph per line with its values put in (decision 3506; <paramref name="calc"/>: the values of the calculation cells
    /// above, which it reads beside its own inputs, and to which it adds its own); nothing for the others.
    /// </summary>
    public static JsonArray BlocksOf(Cell c, string notebook, Dictionary<string, UnitValue>? calc = null)
    {
        var blocks = c.Kind switch
        {
            "markdown" => DocMarkdown.ToBlocks(c.Source),
            // new JsonArray(…), not a collection expression: that one calls JsonArray.Add<T>, which trimming refuses (the browser's build).
            "result" => new JsonArray(new JsonObject { ["kind"] = "result", ["source"] = DocumentResults.SourceOf(notebook, c.Id) }),
            "calc" => CalcBlocks(c, calc ??= []),
            _ => new JsonArray(),
        };
        foreach (var b in blocks.OfType<JsonObject>())
        {
            b["nb"] = c.Id;
            b["nbHash"] = Hash(b);
        }
        return blocks;
    }

    /// <summary>
    /// A calculation cell as paragraphs: each note line as its text, each formula as it is shown in the notebook
    /// (<c>M = q·L²/8 = 12 kN/m · (6.0 m)² / 8 = 54.0 kNm</c>, its comment after a dash), a line that fails as a note saying why.
    /// </summary>
    static JsonArray CalcBlocks(Cell c, Dictionary<string, UnitValue> calc)
    {
        var inputs = new Dictionary<string, UnitValue>(calc, StringComparer.Ordinal);
        foreach (var (k, v) in CalcLines.Inputs(c.Inputs)) inputs[k] = v;
        var r = CalcLines.Evaluate(c.Source, inputs);
        foreach (var (k, v) in CalcLines.AsInputs(r)) calc[k] = v;
        var o = new JsonArray();
        foreach (var l in r.Lines)
        {
            switch (l.Kind)
            {
                case "blank": break;
                case "text": o.Add((JsonNode)new JsonObject { ["kind"] = "paragraph", ["text"] = DocMarkdown.Inline(l.Text) }); break;
                case "error":
                    o.Add((JsonNode)new JsonObject { ["kind"] = "paragraph", ["style"] = "note", ["text"] = $"{l.Source.Trim()} — {l.Error}" });
                    break;
                default:
                    o.Add((JsonNode)new JsonObject { ["kind"] = "paragraph", ["text"] = l.Text + (l.Comment is { Length: > 0 } note ? " — " + note : "") });
                    break;
            }
        }
        return o;
    }

    /// <summary>A block's content as a short hash, its <c>nb</c> marks left out and its keys in order (the editor may write them in another order).</summary>
    public static string Hash(JsonObject block)
    {
        var b = new StringBuilder();
        void Write(JsonNode? x)
        {
            switch (x)
            {
                case null: b.Append("null"); break;
                case JsonObject o:
                    b.Append('{');
                    foreach (var (k, v) in o.Where(p => p.Key is not ("nb" or "nbHash")).OrderBy(p => p.Key, StringComparer.Ordinal)) { b.Append(JsonValue.Create(k).ToJsonString()).Append(':'); Write(v); b.Append(','); }
                    b.Append('}');
                    break;
                case JsonArray a:
                    b.Append('[');
                    foreach (var v in a) { Write(v); b.Append(','); }
                    b.Append(']');
                    break;
                default: b.Append(x.ToJsonString()); break;
            }
        }
        Write(block);
        return Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(b.ToString())))[..16];
    }

    /// <summary>What a merge did: the blocks, the cells whose hand-edited blocks were kept, how many blocks the user had added.</summary>
    public sealed record Merged(JsonArray Blocks, List<string> Kept, int Added);

    /// <summary>
    /// The note's blocks made again (<paramref name="fresh"/>, per cell in the notebook's order) over the document's
    /// <paramref name="old"/> ones: a cell's new blocks in place of its old ones unless the user edited one of those (then its old
    /// blocks stay), the user's own blocks after the cell they followed (first when they came before any, last when their cell is
    /// gone), and a gone cell's edited blocks kept as the user's.
    /// </summary>
    public static Merged Merge(JsonArray old, IReadOnlyList<(string Cell, JsonArray Blocks)> fresh)
    {
        var oldOf = new Dictionary<string, List<JsonObject>>(StringComparer.Ordinal);
        var edited = new HashSet<string>(StringComparer.Ordinal);
        var after = new Dictionary<string, List<JsonObject>>(StringComparer.Ordinal) { [""] = [] };
        var anchor = "";
        var added = 0;
        foreach (var b in old.OfType<JsonObject>())
        {
            if ((string?)b["nb"] is { Length: > 0 } cell)
            {
                (oldOf.TryGetValue(cell, out var l) ? l : oldOf[cell] = []).Add(b);
                if ((string?)b["nbHash"] != Hash(b)) edited.Add(cell);
                anchor = cell;
                continue;
            }
            (after.TryGetValue(anchor, out var mine) ? mine : after[anchor] = []).Add(b);
            added++;
        }
        var o = new JsonArray();
        var kept = new List<string>();
        void Add(IEnumerable<JsonObject> blocks) { foreach (var b in blocks) o.Add((JsonNode)b.DeepClone()); }
        Add(after[""]);
        var present = fresh.Select(f => f.Cell).ToHashSet(StringComparer.Ordinal);
        foreach (var (cell, blocks) in fresh)
        {
            if (edited.Contains(cell) && oldOf.TryGetValue(cell, out var own)) { Add(own); kept.Add(cell); }
            else Add(blocks.OfType<JsonObject>());
            if (after.TryGetValue(cell, out var mine)) Add(mine);
        }
        foreach (var (cell, mine) in after)
        {
            if (cell.Length == 0 || present.Contains(cell)) continue;
            // A cell no longer in the notebook: what the user edited of it stays theirs, with what they added after it.
            if (edited.Contains(cell) && oldOf.TryGetValue(cell, out var own))
                foreach (var b in own) { var c = (JsonObject)b.DeepClone(); c.Remove("nb"); c.Remove("nbHash"); o.Add((JsonNode)c); }
            Add(mine);
        }
        foreach (var cell in edited.Where(c => !present.Contains(c) && !after.ContainsKey(c)))
            foreach (var b in oldOf[cell]) { var c = (JsonObject)b.DeepClone(); c.Remove("nb"); c.Remove("nbHash"); o.Add((JsonNode)c); }
        return new Merged(o, kept, added);
    }

    /// <summary>The name a note takes from its notebook: the script's name without <c>.py</c>.</summary>
    public static string NameOf(string notebook)
    {
        var name = notebook.StartsWith("project:", StringComparison.Ordinal) ? notebook["project:".Length..] : notebook;
        return name.EndsWith(".py", StringComparison.OrdinalIgnoreCase) ? name[..^3] : name;
    }

    public static void Register(IModuleRegistry r)
    {
        // {source: "project:<script>", cells: [{kind, id, source}], name?, lang?}: the notebook as a document (a calculation note), made
        // or made again: {id, created, kept: [cell ids whose edited blocks were kept], added: blocks the user had added}.
        r.Command("document.fromNotebook", "Calculation note", (ctx, a) =>
        {
            var notebook = ((string?)a["source"])?.Trim() ?? "";
            if (!ScriptOutputs.Persists(notebook))
                throw new CommandException("A notebook saved nowhere keeps its results for this session only: save it in the project first, then make its document.");
            var cells = Cells(a["cells"]);
            // The calculation cells read the values of those above them, in the notebook's order.
            var calc = new Dictionary<string, UnitValue>(StringComparer.Ordinal);
            var fresh = cells.Select(c => (c.Id, BlocksOf(c, notebook, calc))).Where(x => x.Item2.Count > 0).ToList();
            if (Documents.All(ctx.Model).FirstOrDefault(d => d.Str(NotebookKey) == notebook) is { } doc)
            {
                var merged = Merge(doc.Attrs["blocks"] as JsonArray ?? [], fresh);
                DocumentBlocks.Check(merged.Blocks);
                var attrs = doc.CloneAttrs();
                attrs["blocks"] = merged.Blocks;
                ctx.Replace(doc.With(attrs: attrs));
                return new JsonObject
                {
                    ["id"] = doc.Id, ["created"] = false, ["added"] = merged.Added,
                    ["kept"] = new JsonArray([.. merged.Kept.Select(k => (JsonNode)k)]),
                };
            }
            var blocks = new JsonArray([.. fresh.SelectMany(f => f.Item2.Select(b => b!.DeepClone()))]);
            var lang = ((string?)a["lang"])?.Trim() is { Length: > 0 } l ? l : "en";
            var title = lang.StartsWith("ro", StringComparison.OrdinalIgnoreCase) ? "Notă de calcul" : "Calculation note";
            var template = new DocTemplate("notebook", title, "", lang, new JsonObject { ["footer"] = "{{page}} / {{pages}}" }, [], blocks);
            var made = Documents.Create(ctx, template, ((string?)a["name"])?.Trim() is { Length: > 0 } n ? n : NameOf(notebook));
            var own = made.CloneAttrs();
            own[NotebookKey] = notebook;
            own["templateTitle"] = $"{title}: {NameOf(notebook)}";
            ctx.Replace(made.With(attrs: own));
            return new JsonObject { ["id"] = made.Id, ["created"] = true, ["added"] = 0, ["kept"] = new JsonArray() };
        });
    }
}
