using System.Text.Json;
using System.Text.Json.Nodes;
using Lapin.Ifc;
using Lapin.Model;
using Lapin.Package;
using Lapin.Platform;

namespace Lapin.Protocol;

/// <summary>
/// The recovery journal: every edit of the open project, appended as it
/// happens to <c>&lt;user-dir&gt;/recovery/&lt;session&gt;.jsonl</c>, so a crash
/// loses nothing. The first line says what the project started from:
/// <code>
/// {"op":"start","at":…,"product":…,"path":"/x.lapin","sha256":"…"}            an opened (or saved) file
/// {"op":"start","at":…,"product":…,"path":null,"base":{"entities":[…],"relations":[…]}}   a new project
/// {"op":"tx","label":…,"entities":[{id,before,after,order}],"relations":[…]}
/// {"op":"import","label":…,"source":{"import":"/x.ifc","sha256":…,"mode":…,"seed":…}}   an import from a file, done again on recovery (its every entity, a big model's bodies among them, is not copied)
/// {"op":"undo",…} {"op":"redo",…}   with the transaction undone or done again, as a "tx" line (an older Lapin's journal: {"op":"undo"} alone)
/// </code>
/// Saving starts the journal again (the file now holds everything). A
/// journal with no edit is not worth keeping and is removed. The open journal
/// is held exclusively: another Lapin (or recovery.list) sees it is in use
/// and leaves it alone. Where the journals live is the host's
/// (<see cref="IJournalStore"/>): files on the desktop, the browser's own storage there.
/// </summary>
public sealed class Recovery : IRecoveryJournal, IDisposable
{
    readonly IJournalStore _store;
    readonly Session _session;
    string? _file;
    IJournalWriter? _writer;
    int _edits;

    /// <summary>A journal without edits younger than this may be one a Lapin is just opening: left alone.</summary>
    static readonly TimeSpan Grace = TimeSpan.FromSeconds(10);

    /// <summary>The journals in <c>&lt;userDir&gt;/recovery</c>, as files (the desktop).</summary>
    public Recovery(string userDir, Session session) : this(new FileJournalStore(System.IO.Path.Combine(userDir, "recovery")), session) { }

    public Recovery(IJournalStore store, Session session) : this(store, session, null) { }

    /// <param name="tag">What the journal's start line says the work is beside the model (a part document's <c>part</c>: its name and the project's part it came from, docs/plan-parts-editor-window.md §2.5); read back by <see cref="TagOf"/>.</param>
    public Recovery(IJournalStore store, Session session, JsonObject? tag)
    {
        _store = store;
        _session = session;
        _tag = tag;
        session.HistoryChanged += OnHistory;
        Start();
    }

    readonly JsonObject? _tag;

    /// <summary>
    /// The journal ended on purpose (a part document closed, docs/plan-parts-editor-window.md §2.5): kept when <paramref name="keep"/>,
    /// else removed; no more is written to it.
    /// </summary>
    public void End(bool keep)
    {
        _session.HistoryChanged -= OnHistory;
        Close(delete: !keep);
    }

    /// <summary>The tag a journal's start line carries (<see cref="Recovery(IJournalStore, Session, JsonObject?)"/>); null: none, or no start.</summary>
    public static JsonObject? TagOf(IJournalStore store, string file)
    {
        try
        {
            var first = store.StreamLines(file).FirstOrDefault(l => l.Length > 0);
            return first != null && JsonNode.Parse(first) is JsonObject o && (string?)o["op"] == "start" ? o["part"]?.DeepClone() as JsonObject : null;
        }
        catch (Exception ex) when (ex is JsonException or IOException) { return null; }
    }

    public string? CurrentFile => _file;

    void OnHistory(HistoryEvent e)
    {
        switch (e.Kind)
        {
            case "saved": Start(keep: false); return;        // the file holds everything the journal held
            case "start": Start(keep: _edits > 0); return;   // another project over unsaved edits: their journal is the only trace of them
        }
        // An undo or redo carries its transaction's changes: after a save the history read back from the file cannot undo what it never held.
        var line = e.Kind == "tx" ? (_session.EditSource is { } source ? ImportLine(e.Transaction!, source) : TxLine(e.Transaction!))
            : e.Transaction is { } t ? TxLine(t, e.Kind) : new JsonObject { ["op"] = e.Kind, ["author"] = e.Author };
        Write(line);
        _edits++;
    }

    /// <summary>A new journal for the project as it is now; the previous one goes, unless <paramref name="keep"/> says it holds work saved nowhere else.</summary>
    void Start(bool keep = false)
    {
        Close(delete: !keep);
        (_file, _writer) = _store.Create($"{DateTime.UtcNow:yyyyMMdd-HHmmss}-{Guid.NewGuid().ToString("N")[..8]}.jsonl");
        _edits = 0;
        var path = _session.Path;
        var start = new JsonObject { ["op"] = "start", ["at"] = DateTimeOffset.UtcNow, ["product"] = _session.Product.Id, ["path"] = path };
        if (_tag != null) start["part"] = _tag.DeepClone();
        if (path != null && _store.ProjectHash(path) is { } sha) start["sha256"] = sha;
        else
        {
            start["path"] = null;
            start["base"] = new JsonObject
            {
                ["entities"] = new JsonArray(_session.Model.Entities.Select(e => (JsonNode)EntityJson(e)).ToArray()),
                ["relations"] = JsonSerializer.SerializeToNode(_session.Model.Relations.ToList(), ModelJson.Default.ListRelation),
                ["classes"] = JsonSerializer.SerializeToNode(_session.Model.Entities.Select(e => e.Class).Distinct().ToDictionary(c => c, _session.ModuleOf), ModelJson.Default.DictionaryStringString),
            };
        }
        Write(start);
    }

    void Write(JsonObject line)
    {
        _writer?.WriteLine(line.ToJsonString(Json.Options));
    }

    void Close(bool delete)
    {
        _writer?.Dispose();
        _writer = null;
        if (delete && _file != null) _store.Delete(_file);
        _file = null;
    }

    /// <summary>Ends cleanly: with nothing unsaved, the journal goes; with unsaved edits, it stays for next time.</summary>
    public void Dispose()
    {
        _session.HistoryChanged -= OnHistory;
        Close(delete: _edits == 0 || !_session.History.Dirty);
    }

    // ------------------------------------------------------------ bringing work back

    /// <summary>The journals of earlier sessions with edits in them, newest first. Empty ones are removed; those of running sessions are left alone.</summary>
    public IReadOnlyList<RecoverableWork> List() => ListIn(_store, _file);

    /// <summary>The journals of <paramref name="store"/> with edits in them, newest first, but <paramref name="except"/> (a running session's own); empty ones removed.</summary>
    public static IReadOnlyList<RecoverableWork> ListIn(IJournalStore store, string? except = null)
    {
        var _store = store;
        var o = new List<RecoverableWork>();
        foreach (var file in _store.Journals())
        {
            if (file == except || _store.InUse(file)) continue;
            try
            {
                // Streamed, each line scanned for its "op" and "label" only: a journal can be hundreds of MB (a big
                // model's transactions), and reading it whole into JSON trees just to list it held ~2 GB (memory probe, 19.12.2026).
                bool started = false, isStart = false; string? path = null; DateTimeOffset? at = null; int edits = 0; string? lastTx = null;
                foreach (var line in _store.StreamLines(file))
                {
                    if (line.Length == 0) continue;
                    if (!started) { started = true; isStart = ScanStart(line, out path, out at); continue; }
                    if (!ScanEdit(line, out var op, out var label)) continue;
                    edits++;
                    if (op == "tx") lastTx = label;
                }
                if (!isStart || edits == 0)
                {
                    if (DateTime.UtcNow - _store.LastWrite(file) > Grace) _store.Delete(file);
                    continue;
                }
                o.Add(new RecoverableWork(file, path, at ?? _store.LastWrite(file), edits, lastTx));
            }
            catch (Exception ex) when (ex is JsonException or IOException or FormatException or InvalidOperationException)
            {
                // A journal cut off mid-line by the crash still counts: its complete lines are read on restore.
                o.Add(new RecoverableWork(file, null, _store.LastWrite(file), 0, null));
            }
        }
        return o.OrderByDescending(w => w.At).ToList();
    }

    /// <summary>A journal's first line: whether it is a JSON object, and its "path" and "at" (a new project's "base" skipped, not built).</summary>
    static bool ScanStart(string line, out string? path, out DateTimeOffset? at)
    {
        string? p = null, atText = null; bool atIsString = false;
        var ok = ScanTop(line, (string name, ref Utf8JsonReader r) =>
        {
            if (name == "path") { p = r.TokenType == JsonTokenType.Null ? null : r.GetString(); return true; }
            if (name == "at")
            {
                atIsString = r.TokenType == JsonTokenType.String;
                if (atIsString) atText = r.GetString();
                else if (r.TokenType != JsonTokenType.Null) throw new FormatException("at");
                return true;
            }
            return false;
        });
        path = p;
        at = ok && atIsString ? DateTimeOffset.Parse(atText!, System.Globalization.CultureInfo.InvariantCulture, System.Globalization.DateTimeStyles.RoundtripKind) : null;
        return ok;
    }

    /// <summary>An edit line: whether it is a JSON object, and its "op" and "label".</summary>
    static bool ScanEdit(string line, out string? op, out string? label)
    {
        string? o = null, l = null;
        var ok = ScanTop(line, (string name, ref Utf8JsonReader r) =>
        {
            if (name == "op") { o = r.TokenType == JsonTokenType.Null ? null : r.GetString(); return true; }
            if (name == "label") { l = r.TokenType == JsonTokenType.Null ? null : r.GetString(); return true; }
            return false;
        });
        op = o; label = l;
        return ok;
    }

    delegate bool TopProperty(string name, ref Utf8JsonReader r);

    /// <summary>
    /// Reads one line of JSON with a forward-only reader, handing each top-level property to <paramref name="take"/> and skipping
    /// the rest unbuilt; false when the line is valid JSON but not an object; throws <see cref="JsonException"/> on a line that is
    /// not valid JSON (one cut off by a crash), as parsing it did.
    /// </summary>
    static bool ScanTop(string line, TopProperty take)
    {
        var buffer = System.Buffers.ArrayPool<byte>.Shared.Rent(System.Text.Encoding.UTF8.GetMaxByteCount(line.Length));
        try
        {
            var n = System.Text.Encoding.UTF8.GetBytes(line, buffer);
            var r = new Utf8JsonReader(buffer.AsSpan(0, n), default);
            if (!r.Read()) throw new JsonException("an empty line");
            if (r.TokenType != JsonTokenType.StartObject) { r.Skip(); if (r.Read()) throw new JsonException("more after the value"); return false; }
            while (r.Read() && r.TokenType != JsonTokenType.EndObject)
            {
                var name = r.GetString()!;
                r.Read();
                if (!take(name, ref r)) r.Skip();
                else if (r.TokenType is JsonTokenType.StartObject or JsonTokenType.StartArray) r.Skip();
            }
            if (r.TokenType != JsonTokenType.EndObject) throw new JsonException("cut off");
            if (r.Read()) throw new JsonException("more after the object");
            return true;
        }
        finally { System.Buffers.ArrayPool<byte>.Shared.Return(buffer); }
    }

    /// <summary>Brings the work of <paramref name="file"/> back into the session, which goes on journalling in it.</summary>
    public Diff Restore(string file)
    {
        if (!_store.Holds(file)) throw new CommandException("Not a recovery journal.");
        var lines = _store.ReadLines(file).Where(l => l.Length > 0).ToList();
        var parsed = new List<JsonObject>();
        foreach (var l in lines)
        {
            try { if (JsonNode.Parse(l) is JsonObject o) parsed.Add(o); }
            catch (JsonException) { break; }   // the last line, cut off by the crash
        }
        if (parsed.Count == 0 || (string?)parsed[0]["op"] != "start") throw new InvalidDataException("The journal has no start.");
        var start = parsed[0];
        var path = (string?)start["path"];
        IReadOnlyList<Entity> entities;
        IReadOnlyList<Relation> relations;
        IReadOnlyDictionary<string, string>? classes;
        string? restoredFrom = null;
        if (path != null)
        {
            var started = (string?)start["sha256"];
            var now = _store.ProjectHash(path);
            // The file renamed, moved or deleted since: the copy kept of it while it was open (audit 15.11.2026, G1). The work comes
            // back on its old path, which a save writes anew.
            var copy = now == null && started != null ? _store.Base(started) : null;
            if (now == null && copy == null) throw new CommandException($"The project the work was done on is gone: {path}.");
            if (now != null && started != null && now != started) throw new CommandException($"{System.IO.Path.GetFileName(path)} changed since: the unsaved work no longer fits it.");
            var content = _store.ReadProject(copy ?? path);
            (entities, relations, classes) = (content.Entities, content.Relations, content.Classes);
            restoredFrom = copy;
        }
        else
        {
            var b = start["base"] as JsonObject ?? throw new InvalidDataException("The journal has no starting model.");
            entities = (b["entities"] as JsonArray ?? []).Select(n => ReadEntity(n!.AsObject())).ToList();
            relations = b["relations"].Deserialize(ModelJson.Default.ListRelation) ?? [];
            classes = b["classes"].Deserialize(ModelJson.Default.DictionaryStringString);
        }
        var edits = parsed.Skip(1).Select(ReadEvent).ToList();
        // A recovery that fails partway puts the open project back as it was, journal and all (audit 24.12.2026, E1).
        var diff = _session.Recover(entities, relations, path, classes, edits);
        RestoredFrom = restoredFrom;

        // Go on in that journal: a second crash still has everything. Unsaved work of this session's own stays in its journal.
        Close(delete: _edits == 0);
        _file = file;
        _writer = _store.Append(file);
        _edits = edits.Count;
        return diff;
    }

    /// <summary>The copy of the project's file the last restore read from, the file itself gone; null: the file, or a new project.</summary>
    public string? RestoredFrom { get; private set; }

    public void Discard(string file)
    {
        if (!_store.Holds(file)) throw new CommandException("Not a recovery journal.");
        if (file == _file || _store.InUse(file)) throw new CommandException("That journal is in use.");
        _store.Delete(file);
    }

    // ------------------------------------------------------------ lines

    static JsonObject EntityJson(Entity e) => new()
    {
        ["id"] = e.Id, ["class"] = e.Class, ["name"] = e.Name, ["predefinedType"] = e.PredefinedType, ["attrs"] = e.CloneAttrs(),
    };

    static Entity ReadEntity(JsonObject o) =>
        new((string)o["id"]!, (string)o["class"]!, (string?)o["name"] ?? "", o["attrs"] is JsonObject a ? (JsonObject)a.DeepClone() : [], (string?)o["predefinedType"]);

    static JsonObject TxLine(Transaction t, string op = "tx") => new()
    {
        ["op"] = op,
        ["label"] = t.Label,
        ["at"] = t.At,
        ["seq"] = t.Seq,
        ["author"] = t.Author == History.Me ? null : t.Author,
        ["reverts"] = t.Reverts,
        ["redoes"] = t.Redoes,
        ["entities"] = new JsonArray(t.Entities.Select(c => (JsonNode)new JsonObject
        {
            ["id"] = c.Id, ["order"] = c.Order,
            ["before"] = c.Before == null ? null : EntityJson(c.Before),
            ["after"] = c.After == null ? null : EntityJson(c.After),
        }).ToArray()),
        ["relations"] = new JsonArray(t.Relations.Select(c => (JsonNode)new JsonObject
        {
            ["id"] = c.Id, ["order"] = c.Order,
            ["before"] = c.Before == null ? null : JsonSerializer.SerializeToNode(c.Before, ModelJson.Default.Relation),
            ["after"] = c.After == null ? null : JsonSerializer.SerializeToNode(c.After, ModelJson.Default.Relation),
        }).ToArray()),
    };

    /// <summary>An import recorded by its source: the file and its hash, the mode and the seed of its ids.</summary>
    static JsonObject ImportLine(Transaction t, JsonObject source) => new()
    {
        ["op"] = "import", ["label"] = t.Label, ["at"] = t.At, ["seq"] = t.Seq, ["author"] = t.Author == History.Me ? null : t.Author, ["source"] = source.DeepClone(),
    };

    /// <summary>The import a journal line records, done again: the same file (its hash checked), the same mode, the same ids.</summary>
    static void Reimport(Session s, JsonObject source)
    {
        var path = (string?)source["import"] ?? throw new InvalidDataException("An import without its file.");
        if (!File.Exists(path)) throw new CommandException($"The file that was imported is gone: {path}.");
        var bytes = File.ReadAllBytes(path);
        var hash = Hashes.Sha256Hex(bytes);
        if ((string?)source["sha256"] is { } sha && sha != hash) throw new CommandException($"{System.IO.Path.GetFileName(path)} changed since it was imported: the unsaved work cannot be brought back.");
        var mode = (string?)source["mode"] ?? "auto";
        IReadOnlySet<string>? Chosen(JsonNode? n) => n is JsonArray a ? a.Select(x => (string?)x ?? "").ToHashSet() : null;
        // An import recorded before groups were (no "group") is done again without one.
        var options = EngineDispatcher.Rules(new IfcImportOptions(mode is "link" or "editable" ? "auto" : mode, Chosen(source["kinds"]), Chosen(source["storeys"]),
            (bool?)source["plan2d"] ?? true, (bool?)source["only2d"] ?? true, Group: (bool?)source["group"] ?? false, Editable: mode == "editable"), source["rules"] as JsonObject);
        using (s.SeededIds((long?)source["seed"] ?? 0))
        {
            if (mode == "link") IfcImport.Link(s, bytes, System.IO.Path.GetFileName(path), path, options, out _);
            else IfcImport.Run(s, bytes, System.IO.Path.GetFileName(path), options with { Source = path }, out _);
        }
    }

    static HistoryEvent ReadEvent(JsonObject o)
    {
        var op = (string?)o["op"] ?? "";
        if (op == "import")
        {
            var source = o["source"] as JsonObject ?? throw new InvalidDataException("An import without its source.");
            return new HistoryEvent("replay", null, (string?)o["author"], s => Reimport(s, source));
        }
        if (op != "tx" && o["entities"] == null) return new HistoryEvent(op, null, (string?)o["author"]);
        var entities = (o["entities"] as JsonArray ?? []).Select(n => n!.AsObject()).Select(c => new Change<Entity>(
            (string)c["id"]!, c["before"] is JsonObject b ? ReadEntity(b) : null, c["after"] is JsonObject a ? ReadEntity(a) : null, (int)c["order"]!)).ToList();
        var relations = (o["relations"] as JsonArray ?? []).Select(n => n!.AsObject()).Select(c => new Change<Relation>(
            (string)c["id"]!, c["before"].Deserialize(ModelJson.Default.Relation), c["after"].Deserialize(ModelJson.Default.Relation), (int)c["order"]!)).ToList();
        return new HistoryEvent(op, new Transaction((long?)o["seq"] ?? 0, (string?)o["label"] ?? "", entities, relations, o["at"]?.GetValue<DateTimeOffset>() ?? DateTimeOffset.UtcNow,
            (string?)o["author"] ?? History.Me, (long?)o["reverts"], (long?)o["redoes"]));
    }
}
