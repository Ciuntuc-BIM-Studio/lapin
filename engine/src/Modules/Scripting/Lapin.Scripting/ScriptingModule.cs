using System.Text;
using System.Text.Json.Nodes;
using System.Text.RegularExpressions;
using Lapin.Model;
using Lapin.Platform;

namespace Lapin.Scripting;

/// <summary>
/// A project's Python scripts (docs/plan-python-scripting.md, stage 3; decision 489): each a <see cref="Class"/> entity
/// with its name (a file name ending .py), its code, its language and the SHA-256 of its code (what this computer's trust
/// is kept by). <c>scripting.save</c>, <c>scripting.rename</c> and <c>scripting.delete</c> are one undo step each, so a
/// project's scripts go into undo, versions, shared sessions and the rule of an absent module (decision 484) like any
/// content; a guest never runs them (EngineDispatcher.HostOnlyCommands). Each script is also written as
/// <c>scripts/&lt;name&gt;</c> in the .lapin (<see cref="IPackageTexts"/>), so the zip shows it without Lapin. The module never
/// runs one: running is the host's (Lapin.Host/ScriptHost.cs), asked by the Script panel, never as the project opens.
/// </summary>
public sealed class ScriptingModule : ILapinModule, IPackageTexts, IDrivenElements
{
    public const string ModuleId = "scripting";
    public const string Class = "LapinScript";
    public const string Language = "python";

    /// <summary>The longest script a project keeps (its code, UTF-8).</summary>
    public const int MaxBytes = 1 << 20;

    /// <summary>What a script is run again for (<c>{ids, measures}</c>), set by <c>scripting.watch</c>.</summary>
    public const string WatchKey = "watch";

    /// <summary>A list of names (ids, measures): each once, none empty or longer than 300 characters, at most <paramref name="max"/>.</summary>
    static JsonArray Names(JsonNode? n, int max, string what)
    {
        var list = (n as JsonArray ?? []).Select(x => (string?)x).OfType<string>().Where(x => x.Length is > 0 and <= 300).Distinct().ToList();
        if (list.Count > max) throw new CommandException($"A script watches at most {max} {what}.");
        return new JsonArray([.. list.Select(x => (JsonNode)x)]);
    }

    public string Id => ModuleId;
    public string Name => "Scripting";
    string IPackageTexts.Module => ModuleId;

    /// <summary>A script's name: a file name ending .py, no folder, not hidden (as the user's own scripts are named, ScriptHost.Name).</summary>
    static readonly Regex NamePattern = new(@"^[^/\\:*?""<>|\x00-\x1f.][^/\\:*?""<>|\x00-\x1f]{0,118}\.py$", RegexOptions.CultureInvariant);

    /// <summary>The SHA-256 of a script's code (UTF-8, lowercase hex).</summary>
    public static string HashOf(string code) => Lapin.Model.Hashes.Script(code);

    public void Register(IModuleRegistry r)
    {
        r.Class(new(Class, "Script",
        [
            new("code", "Code", "text", ReadOnly: true),
            new("language", "Language", "text", ReadOnly: true),
            new("description", "Description", "text"),
            new("sha256", "SHA-256", "text", ReadOnly: true),
        ], "#3776ab", Kind: "resource", Template: false));
        // What a notebook cell's last run made (docs/plan-python-notebook-2.md §1.3, decision 3502): written by the session at the
        // end of the cell's step (Lapin.Platform/ScriptOutputs.cs), never by hand; the project's own, not exported to IFC.
        r.Class(new(ScriptOutputs.Class, "Script outputs",
        [
            new("source", "Notebook", "text", ReadOnly: true),
            new("cell", "Cell", "text", ReadOnly: true),
            new("mode", "Mode", "text", ReadOnly: true),
            new("sha256", "SHA-256", "text", ReadOnly: true),
            new("at", "Run at", "text", ReadOnly: true),
        ], "#3776ab", Kind: "resource", Template: false));
        // A notebook's result cell (docs/plan-python-notebook-2.md §1.4, decision 3503): what a cell wrote with lapin.out, with its
        // provenance; written by scripting.writeResults in the run's step (Lapin.Platform/NotebookResults.cs), never by hand.
        r.Class(new(NotebookResults.Class, "Notebook result",
        [
            new("source", "Notebook", "text", ReadOnly: true),
            new("result", "Result", "text", ReadOnly: true),
            new("cell", "Cell", "text", ReadOnly: true),
            new("at", "Run at", "text", ReadOnly: true),
            new("sha256", "SHA-256", "text", ReadOnly: true),
            new("lapin", "Lapin", "text", ReadOnly: true),
        ], "#3776ab", Kind: "resource", Template: false));
        r.Service<IPackageTexts>(this);
        r.Service<IDrivenElements>(this);

        // {id?, name, code, description?}: a script kept in the project, a new one or (by id) one of its own changed; its name may change with it.
        r.Command("save", "Save script", (ctx, a) =>
        {
            var name = NameOf(a);
            var code = (string?)a["code"] ?? throw new CommandException("The script's code is missing.");
            if (Encoding.UTF8.GetByteCount(code) > MaxBytes) throw new CommandException($"A project's script is at most {MaxBytes / 1024 / 1024} MB.");
            var existing = (string?)a["id"] is { Length: > 0 } id ? Script(ctx.Model, id) : null;
            RefuseTaken(ctx.Model, name, existing?.Id);
            var attrs = existing?.CloneAttrs() ?? [];
            attrs["code"] = code;
            attrs["language"] = Language;
            attrs["sha256"] = HashOf(code);
            if (a.ContainsKey("description"))
            {
                if (((string?)a["description"])?.Trim() is { Length: > 0 } d) attrs["description"] = d; else attrs.Remove("description");
            }
            if (existing == null)
            {
                var e = new Entity(ctx.NewId(), Class, name, attrs);
                ctx.Add(e);
                return Json(e, created: true);
            }
            var after = existing.With(name: name, attrs: attrs);
            if (after.Name != existing.Name || attrs.ToJsonString() != existing.Attrs.ToJsonString()) ctx.Replace(after);
            return Json(after, created: false);
        });

        // {id, name}: a script renamed (its file in the package with it).
        r.Command("rename", "Rename script", (ctx, a) =>
        {
            var e = Script(ctx.Model, (string?)a["id"]);
            var name = NameOf(a);
            RefuseTaken(ctx.Model, name, e.Id);
            if (name != e.Name) ctx.Replace(e.With(name: name));
            return Json(e.With(name: name), created: false);
        });

        // {id}: a script taken out of the project (Undo brings it back).
        r.Command("delete", "Delete script", (ctx, a) =>
        {
            var e = Script(ctx.Model, (string?)a["id"]);
            ctx.Remove(e.Id);
            return null;
        });

        // {id | name, ids?, measures?}: what the script is run again for when it changes (docs/plan-external-geometry.md, L3): elements
        // (by GlobalId) and built-in measures (storey.<name>.elevation, element.<id>.bbox, wall.<id>.top); none: it watches nothing.
        // The host re-runs it, trusted only, as its own undo step; the module keeps the list and never runs anything.
        r.Command("watch", "Watch for script", (ctx, a) =>
        {
            var e = (string?)a["id"] is { Length: > 0 } id ? Script(ctx.Model, id)
                : All(ctx.Model).FirstOrDefault(x => string.Equals(x.Name, ((string?)a["name"])?.Trim(), StringComparison.OrdinalIgnoreCase))
                  ?? throw new CommandException($"The project has no script „{(string?)a["name"]}”.");
            var ids = Names(a["ids"], 10_000, "elements");
            foreach (var x in ids) if (ctx.Model.Get((string)x!) == null) throw Refusal.Gone((string?)x, detail: $"There is no {x} to watch.");
            var measures = Names(a["measures"], 100, "measures");
            var attrs = e.CloneAttrs();
            if (ids.Count == 0 && measures.Count == 0) attrs.Remove(WatchKey);
            else attrs[WatchKey] = new JsonObject { ["ids"] = ids, ["measures"] = measures };
            if (attrs.ToJsonString() != e.Attrs.ToJsonString()) ctx.Replace(e.With(attrs: attrs));
            return Json(e.With(attrs: attrs), created: false);
        });

        // {source, cell}: what a notebook cell's last run made, as it is now (Select what this cell made): {ids, gone, edited, changed, sha256, at, mode}.
        r.Query("cellOutputs", (q, a) => ScriptOutputs.Describe(q.Model, Text((string?)a["source"], "notebook", ScriptOutputs.MaxSource), Text((string?)a["cell"], "cell", ScriptOutputs.MaxCell),
            cls => q.Describe(cls)?.Kind is { } kind && kind is not ("type" or "resource"), q.Services));

        // {id}: the notebook and cell whose last run made the element ({source, cell, script}), null when none (its Properties say so).
        r.Query("madeBy", (q, a) => ScriptOutputs.MadeBy(q.Model, (string?)a["id"] ?? "", q.Services));

        // {source, cells: [id]}: what the cells' last runs made that was changed since by another step (the question before a run that replaces it).
        // catalogue description: What a notebook's cells' last runs made that another step changed since (asked before a run that replaces it): {source, cells: [id]}. Nothing changes.
        r.Query("cellConflicts", (q, a) => ScriptOutputs.Edited(q.Model, Text((string?)a["source"], "notebook", ScriptOutputs.MaxSource),
            (a["cells"] as JsonArray ?? []).Select(x => (string?)x).OfType<string>(), q.Services));

        // {source, cell}: Delete what this cell made, one undo step (Undo brings it back); the values it changed on other elements stay, and so
        // do the types and resources it made.
        r.Command("deleteCellOutputs", "Delete what the cell made", (ctx, a) =>
        {
            var source = Text((string?)a["source"], "notebook", ScriptOutputs.MaxSource);
            var cell = Text((string?)a["cell"], "cell", ScriptOutputs.MaxCell);
            if (ScriptOutputs.Find(ctx.Model, source, cell) is not { } record) return new JsonObject { ["deleted"] = 0 };
            var r = ScriptOutputs.Read(record);
            // Its elements, with what hangs on them; the types and materials it made stay (a wall drawn since may use them).
            // What a module owns (a shell's house, recorded before decision 3895) stays: its owner deletes it.
            var ids = r.Created.Where(m => ctx.Model.Get(m.Id) is { } e && !ScriptOutputs.Owned(ctx.Services, ctx.Model, e) && ctx.Describe(m.Class)?.Kind is { } kind && kind is not ("type" or "resource"))
                .Select(m => (JsonNode)m.Id).ToArray();
            if (ids.Length > 0)
            {
                var catalog = ctx.Services as ModuleCatalog ?? throw new CommandException("No commands here.");
                (catalog.Command("element.delete") ?? throw new CommandException("Unknown command „element.delete”.")).Handler(ctx, new JsonObject { ["ids"] = new JsonArray(ids) });
            }
            if (r.Changes.Count == 0) ctx.Remove(record.Id);
            else ctx.Replace(record.With(attrs: ScriptOutputs.Attrs(r with { Created = [] })));
            return new JsonObject { ["deleted"] = ids.Length };
        });

        // {source, cells: [{id, sha256?, results: [{id, items}]}]}: what each cell of a run wrote with lapin.out (decision 3503), in the
        // run's step: each result named is filled again (its provenance: the cell, when, the code's SHA-256, Lapin's version, the model's
        // fingerprint), and the results these cells made before and did not write now go; a view's picture is drawn here.
        r.Command("writeResults", "Notebook results", (ctx, a) =>
        {
            var source = Text((string?)a["source"], "notebook", ScriptOutputs.MaxSource);
            var cells = a["cells"] as JsonArray ?? throw new CommandException("Which cells wrote the results?");
            if (cells.Count > ScriptOutputs.MaxCells) throw new CommandException($"A run has at most {ScriptOutputs.MaxCells} cells.");
            var at = DateTimeOffset.UtcNow.ToString("O");
            var written = new Dictionary<string, NotebookResults.Written>(StringComparer.Ordinal);
            var ran = new HashSet<string>(StringComparer.Ordinal);
            JsonObject Picture(string view, double? scale) => ViewPictures.Svg(ctx.Query, view, scale);
            var model = NotebookResults.Fingerprint(ctx.Model);
            foreach (var n in cells)
            {
                if (n is not JsonObject c || !NotebookResults.IsId((string?)c["id"])) throw new CommandException("Each cell of a run has its id.");
                var cell = (string)c["id"]!;
                ran.Add(cell);
                var sha = (string?)c["sha256"] is { Length: 64 } h ? h.ToLowerInvariant() : null;
                foreach (var rn in c["results"] as JsonArray ?? [])
                {
                    if (rn is not JsonObject res || !NotebookResults.IsId((string?)res["id"])) throw new CommandException("A result's id is made of letters, digits, _ and -.");
                    var id = (string)res["id"]!;
                    // Written by two cells of a run: the last one's.
                    written[id] = new(source, id, cell, sha, at, Session.AppVersion, model, NotebookResults.Clean(res["items"], Picture));
                }
            }
            foreach (var old in NotebookResults.Of(ctx.Model, source).ToList())
                if (old.Str("result") is { } oid && !written.ContainsKey(oid) && ran.Contains(old.Str("cell") ?? "")) ctx.Remove(old.Id);
            foreach (var w in written.Values)
            {
                var attrs = NotebookResults.Attrs(w);
                if (NotebookResults.Find(ctx.Model, source, w.Id) is { } old) ctx.Replace(old.With(attrs: attrs));
                else ctx.Add(new Entity(ctx.NewId(), NotebookResults.Class, NotebookResults.NameOf(source, w.Id), attrs));
            }
            return new JsonObject { ["results"] = new JsonArray([.. written.Keys.Select(k => (JsonNode)k)]) };
        });

        // {source, id}: a result cleared (its cell stays in the notebook, empty), one undo step.
        r.Command("deleteResult", "Clear the result", (ctx, a) =>
        {
            var source = Text((string?)a["source"], "notebook", ScriptOutputs.MaxSource);
            var id = Text((string?)a["id"], "result", NotebookResults.MaxId);
            if (NotebookResults.Find(ctx.Model, source, id) is not { } e) return new JsonObject { ["deleted"] = false };
            ctx.Remove(e.Id);
            return new JsonObject { ["deleted"] = true };
        });

        // {source?, codes?: {cell: code}, items?}: the results of a notebook (of the project without source), each with its provenance and
        // whether it is stale now (its cell's code or the model changed since): {id, source, script, cell, at, sha256, lapin, stale, why, count | items}.
        r.Query("results", (q, a) =>
        {
            var source = ((string?)a["source"])?.Trim() is { Length: > 0 } s ? s : null;
            var items = a["items"] is JsonValue iv && iv.TryGetValue<bool>(out var ib) && ib;
            var fingerprint = NotebookResults.Fingerprint(q.Model);
            var sent = NotebookResults.Codes(a["codes"]);
            var codes = new Dictionary<string, Dictionary<string, string>?>(StringComparer.Ordinal);
            var o = new JsonArray();
            foreach (var e in NotebookResults.Of(q.Model, source).OrderBy(x => x.Str("source"), StringComparer.Ordinal).ThenBy(x => x.Str("result"), StringComparer.Ordinal))
            {
                var src = e.Str("source") ?? "";
                if (!codes.TryGetValue(src, out var c)) codes[src] = c = source != null && sent != null ? sent : NotebookResults.CodeCellsOf(q.Model, src);
                o.Add((JsonNode)NotebookResults.Describe(e, c, fingerprint, items));
            }
            return o;
        });

        // {source, id, codes?}: one result with its items (null when there is none).
        r.Query("result", (q, a) =>
        {
            var source = Text((string?)a["source"], "notebook", ScriptOutputs.MaxSource);
            var id = Text((string?)a["id"], "result", NotebookResults.MaxId);
            return NotebookResults.Find(q.Model, source, id) is { } e
                ? NotebookResults.Describe(e, NotebookResults.Codes(a["codes"]) ?? NotebookResults.CodeCellsOf(q.Model, source), NotebookResults.Fingerprint(q.Model), items: true)
                : null;
        });

        // The project's scripts, by name: their ids, names, descriptions, hashes and sizes (no code).
        r.Query("list", (q, _) => new JsonArray(All(q.Model).Select(e => (JsonNode)Json(e, created: false)).ToArray()));

        // {id} or {name}: one script with its code.
        r.Query("get", (q, a) =>
        {
            var e = (string?)a["id"] is { Length: > 0 } id ? Script(q.Model, id)
                : All(q.Model).FirstOrDefault(x => string.Equals(x.Name, ((string?)a["name"])?.Trim(), StringComparison.OrdinalIgnoreCase))
                  ?? throw new CommandException($"The project has no script „{(string?)a["name"]}”.");
            var o = Json(e, created: false);
            o["code"] = e.Str("code") ?? "";
            return o;
        });
    }

    static string Text(string? value, string what, int max) =>
        value?.Trim() is { Length: > 0 } t && t.Length <= max ? t : throw new CommandException($"Which {what}?");

    static IEnumerable<Entity> All(IModelView m) => m.OfClass(Class).OrderBy(e => e.Name, StringComparer.CurrentCultureIgnoreCase);

    static Entity Script(IModelView m, string? id) =>
        m.Get(id ?? "") is { Class: Class } e ? e : throw new CommandException("The project has no such script.");

    static string NameOf(JsonObject a)
    {
        var name = ((string?)a["name"])?.Trim() ?? throw new CommandException("Give the script a name first.");
        if (!name.EndsWith(".py", StringComparison.OrdinalIgnoreCase)) name += ".py";
        if (!NamePattern.IsMatch(name)) throw new CommandException($"„{name}” is not a script's name: letters, digits and spaces, ending .py.");
        return name;
    }

    /// <summary>Two scripts of a project never share a name, whatever its case: each is one file in the package.</summary>
    static void RefuseTaken(IModelView m, string name, string? self)
    {
        if (m.OfClass(Class).Any(e => e.Id != self && string.Equals(e.Name, name, StringComparison.OrdinalIgnoreCase)))
            throw new CommandException($"The project has a script called „{name}” already.");
    }

    static JsonObject Json(Entity e, bool created)
    {
        var code = e.Str("code") ?? "";
        var o = new JsonObject
        {
            ["id"] = e.Id, ["name"] = e.Name, ["sha256"] = e.Str("sha256") ?? HashOf(code), ["bytes"] = Encoding.UTF8.GetByteCount(code),
            ["lines"] = code.Length == 0 ? 0 : code.Split('\n').Length - (code.EndsWith('\n') ? 1 : 0),
        };
        if (e.Str("description") is { } d) o["description"] = d;
        if (e.Attrs[WatchKey] is JsonObject w) o[WatchKey] = w.DeepClone();
        if (created) o["created"] = true;
        return o;
    }

    // ── the package's copies: scripts/<name> ──

    public IEnumerable<(string Path, string Text)> Texts(IModelView model) =>
        model.OfClass(Class).Where(e => NamePattern.IsMatch(e.Name)).Select(e => ($"scripts/{e.Name}", e.Str("code") ?? ""))
            // A project's notebook results (decision 3503), readable without Lapin: results/<script>#<id>.json.
            .Concat(NotebookResults.Texts(model));

    // ── a script changes through the commands above only ──

    public bool Drives(IModelView m, Entity e) => e.Class is Class or ScriptOutputs.Class or NotebookResults.Class;

    /// <summary>What a guest is told when a generic command reaches a project's script (the host's, as the scripting.* commands are).</summary>
    public const string HostOnly = "Only the host can do that.";

    /// <summary>
    /// The core's edits of an element (rename, attributes, parameters, moves) refused on a script: its code and its hash go
    /// together, through scripting.save. A guest of a shared session is refused every generic command on one, delete,
    /// group, copy and move too, alone or in a batch (stage 4, the user's answer of 12.11.2026): a project's scripts are the
    /// host's, as <c>EngineDispatcher.HostOnlyCommands</c> keeps <c>scripting.*</c>.
    /// </summary>
    public void Before(ICommandContext ctx, DrivenEdit edit, DrivenOutcome outcome)
    {
        if (HostFiles.GuestCall) throw new CommandException(HostOnly);
        if (edit.Command is "element.delete") return;
        throw new CommandException("A project's script is changed in the Script panel (View → Script), not here.");
    }
}
