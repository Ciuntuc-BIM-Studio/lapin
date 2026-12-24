using System.Security.Cryptography;
using System.Text.Json.Nodes;
using Lapin.Model;
using Lapin.Platform;

namespace Lapin.Mesh;

/// <summary>
/// Writes the render links' files (docs/plan-render-bridge.md R2, decision 1009): the 3D export's scene and writer (GLB, glTF or
/// a format an extension registered, FBX for D5) with what makes a renderer keep its own materials on reload (§4):
/// <list type="bullet">
/// <item>the node names first written, kept: an element's "Name [GlobalId]", a storey's and the root's names (a node renamed in
/// Lapin keeps its name in the file, so its path in the renderer stays the same);</item>
/// <item>the material names first written, kept (material id → name); a new material enters with its name, made unique among
/// the file's; one renamed in the file only on request (the link's <see cref="RenderLink.MaterialNames"/>, render.renameMaterials);</item>
/// <item>the hierarchy: the root, a group per storey, the elements (or flat); the elements whose parent changed since the last
/// write named in the link's state (Twinmotion loses what was set on them);</item>
/// <item>no write when the file's bytes would be the same (their SHA-256) and the file on disk is the one written last; the
/// model's revision tells, within a session, that nothing changed without building the scene;</item>
/// <item>the file written beside itself and moved over (<see cref="AtomicFile"/>), its folder made when missing; a failure
/// (a locked file, no permission) is the link's state, never thrown.</item>
/// </list>
/// What it remembers of each write is this copy's state (<see cref="ICopyState"/>, key <see cref="RenderLinks.CopyKey"/>), held
/// here and put there before each save (<see cref="Flush"/>), so it goes with the project's file and never into undo.
/// After a save (<see cref="Saved"/>), each live link's scene is built between the host's calls and its file written on
/// another thread; a newer write of a link stops an older one still waiting or running.
/// </summary>
public sealed class RenderLinkWriter(Session session) : IRenderLinkWriter
{
    /// <summary>What a link's last write left: the names and parents it wrote, the file's hash, size and time, and its state.</summary>
    sealed class Written
    {
        public Dictionary<string, string> Materials { get; init; } = new(StringComparer.Ordinal);
        /// <summary>Each node written (an element's, a storey's, the root's) by its key: its parent's key and its name.</summary>
        public Dictionary<string, (string Parent, string Name)> Nodes { get; init; } = new(StringComparer.Ordinal);
        public string? Sha256 { get; set; }
        public long Bytes { get; set; }
        public long Ticks { get; set; }
        public string? WrittenAt { get; set; }
        public string State { get; set; } = "none";
        public string? At { get; set; }
        public string? Message { get; set; }
        public List<string> Notes { get; set; } = [];
        public List<string> Reparented { get; set; } = [];
        /// <summary>The model's revision and the link's options when it was last written or found unchanged: this session's only, never kept.</summary>
        public string? Quick { get; set; }

        public Written Copy() => new()
        {
            Materials = new(Materials, StringComparer.Ordinal), Nodes = new(Nodes, StringComparer.Ordinal), Sha256 = Sha256, Bytes = Bytes, Ticks = Ticks,
            WrittenAt = WrittenAt, State = State, At = At, Message = Message, Notes = [.. Notes], Reparented = [.. Reparented], Quick = Quick,
        };

        public JsonObject ToJson() => new()
        {
            ["materials"] = new JsonObject(Materials.OrderBy(x => x.Key, StringComparer.Ordinal).Select(x => KeyValuePair.Create(x.Key, (JsonNode?)x.Value))),
            ["nodes"] = new JsonObject(Nodes.OrderBy(x => x.Key, StringComparer.Ordinal).Select(x => KeyValuePair.Create(x.Key, (JsonNode?)new JsonArray(x.Value.Parent, x.Value.Name)))),
            ["sha256"] = Sha256, ["bytes"] = Bytes, ["ticks"] = Ticks.ToString(System.Globalization.CultureInfo.InvariantCulture), ["writtenAt"] = WrittenAt,
            ["state"] = State, ["at"] = At, ["message"] = Message,
            ["notes"] = new JsonArray([.. Notes.Select(n => (JsonNode)n)]),
            ["reparented"] = new JsonArray([.. Reparented.Select(n => (JsonNode)n)]),
        };

        public static Written From(JsonObject? o)
        {
            var w = new Written();
            if (o == null) return w;
            if (o["materials"] is JsonObject m)
                foreach (var (k, v) in m) if (Text(v) is { } s) w.Materials[k] = s;
            if (o["nodes"] is JsonObject n)
                foreach (var (k, v) in n) if (v is JsonArray { Count: 2 } a && Text(a[0]) is { } parent && Text(a[1]) is { } name) w.Nodes[k] = (parent, name);
            w.Sha256 = Text(o["sha256"]);
            w.Bytes = Json.Number(o["bytes"]) is { } b ? (long)b : 0;
            w.Ticks = long.TryParse(Text(o["ticks"]), System.Globalization.NumberStyles.Integer, System.Globalization.CultureInfo.InvariantCulture, out var t) ? t : 0;
            w.WrittenAt = Text(o["writtenAt"]);
            // A write under way when the project was saved never finished as far as this copy knows.
            w.State = Text(o["state"]) is { } st && st != "writing" ? st : "none";
            w.At = Text(o["at"]);
            w.Message = Text(o["message"]);
            w.Notes = [.. (o["notes"] as JsonArray ?? []).Select(Text).OfType<string>()];
            w.Reparented = [.. (o["reparented"] as JsonArray ?? []).Select(Text).OfType<string>()];
            return w;
        }

        static string? Text(JsonNode? n) => n is JsonValue v && v.TryGetValue<string>(out var s) ? s : null;
    }

    /// <summary>A link's scene built and written to bytes (on the session's thread), waiting to go to its file.</summary>
    sealed record Prepared(RenderLink Link, byte[] Bytes, Written Before, Written Next, IReadOnlyList<string> Notes);

    readonly object _lock = new();
    readonly Dictionary<string, Written> _written = new(StringComparer.Ordinal);
    readonly HashSet<string> _unflushed = new(StringComparer.Ordinal);
    readonly Dictionary<string, CancellationTokenSource> _jobs = new(StringComparer.Ordinal);
    readonly Dictionary<string, SemaphoreSlim> _disk = new(StringComparer.Ordinal);
    readonly List<Task> _running = [];
    /// <summary>Moves on when another project opens: a write started for the one before stops.</summary>
    int _generation;

    /// <summary>The realistic look the interface gave (R5): the plants it grew, the textures it draws; let go when another project opens.</summary>
    public RealisticLook Look { get; } = new();

    public JsonObject Realistic(JsonObject payload) => Look.Apply(payload);

    public Action<Action>? Between { get; set; }
    public Action<JsonObject>? Told { get; set; }

    static string Now() => DateTime.UtcNow.ToString("yyyy-MM-ddTHH:mm:ss.fffZ", System.Globalization.CultureInfo.InvariantCulture);

    // ------------------------------------------------------------ formats

    public const string D5Missing = "D5 Render reads FBX, which Lapin writes through the free FBX extension (lapin-fbx): install it from the store (Extensions → Store), then send to D5 again.";

    public string? FormatProblem(string target, string format)
    {
        if (target == "d5" && format != "fbx") return "D5 Render reads FBX: a link to D5 writes .fbx.";
        if (target == "godot" && format is not ("glb" or "gltf")) return "Godot reads glTF: a link to Godot writes .glb.";
        if (format is "glb" or "gltf") return null;
        var registered = MeshFormats.IsBuiltIn(format) ? null : MeshFormats.Registered(session.Catalog, format);
        if (registered == null)
            return target == "d5" ? D5Missing
                : MeshFormats.IsBuiltIn(format) ? $"Send to renderer writes GLB, glTF or a format an extension adds, not {format.ToUpperInvariant()}."
                : MeshFormats.NotHere(format);
        return null;
    }

    public string ExtensionOf(string format) => format is "glb" or "gltf" ? format : MeshFormats.Registered(session.Catalog, format)?.Extensions[0] ?? format;

    // ------------------------------------------------------------ state

    /// <summary>A link's written state: held here, else as the project's file kept it (read on the session's thread).</summary>
    Written Load(string id)
    {
        lock (_lock) if (_written.TryGetValue(id, out var w)) return w.Copy();
        var kept = Written.From(session.CopyState.Get(RenderLinks.CopyKey(id)));
        lock (_lock)
        {
            if (_written.TryGetValue(id, out var w)) return w.Copy();
            _written[id] = kept;
            return kept.Copy();
        }
    }

    void Keep(string id, Written w, int generation)
    {
        lock (_lock)
        {
            if (generation != _generation) return;
            _written[id] = w;
            _unflushed.Add(id);
        }
    }

    JsonObject StateOf(RenderLink link, Written w) => RenderLinks.StateJson(link.Id, w.State, w.At, w.WrittenAt, w.Message, w.Notes, w.Reparented, link.Path);

    public JsonObject State(RenderLink link) => StateOf(link, Load(link.Id));

    public IReadOnlyDictionary<string, string> WrittenMaterials(string linkId) => Load(linkId).Materials;

    public void Flush()
    {
        List<(string Id, JsonObject Json)> due;
        lock (_lock)
        {
            due = [.. _unflushed.Where(_written.ContainsKey).Select(id => (id, _written[id].ToJson()))];
            _unflushed.Clear();
        }
        foreach (var (id, json) in due) session.CopyState.Set(RenderLinks.CopyKey(id), json);
    }

    public void Reset()
    {
        lock (_lock)
        {
            _generation++;
            Look.Clear();
            foreach (var cts in _jobs.Values) cts.Cancel();
            _jobs.Clear();
            _written.Clear();
            _unflushed.Clear();
        }
    }

    public void Cancel(string linkId)
    {
        lock (_lock)
            if (_jobs.Remove(linkId, out var cts)) cts.Cancel();
    }

    void Tell(RenderLink link, Written w)
    {
        try { Told?.Invoke(StateOf(link, w)); }
        catch (Exception ex) { Console.Error.WriteLine($"[engine] render.linkState: {ex}"); }
    }

    /// <summary>The writes started in the background, done (tests).</summary>
    public Task Idle()
    {
        Task[] running;
        lock (_lock) running = [.. _running];
        return Task.WhenAll(running);
    }

    // ------------------------------------------------------------ writing

    public JsonObject Write(RenderLink link, bool force)
    {
        int generation;
        lock (_lock) generation = _generation;
        var before = Load(link.Id);
        before.State = "writing"; before.At = Now(); before.Message = null;
        Tell(link, before);
        var prepared = Prepare(link, force, generation, out var done);
        if (done != null) return StateOf(link, done);
        return StateOf(link, Commit(prepared!, force, generation, CancellationToken.None));
    }

    public void Saved()
    {
        int generation;
        lock (_lock) generation = _generation;
        foreach (var link in RenderLinks.All(session.Model).Select(RenderLinks.Read).Where(l => l.Live).ToList())
        {
            var cts = new CancellationTokenSource();
            lock (_lock)
            {
                if (_jobs.Remove(link.Id, out var older)) older.Cancel();
                _jobs[link.Id] = cts;
            }
            var waiting = Load(link.Id);
            waiting.State = "writing"; waiting.At = Now(); waiting.Message = null;
            Tell(link, waiting);
            var id = link.Id;
            void Work()
            {
                if (cts.IsCancellationRequested) return;
                // The link as it is now (changed or removed since the save asked for the write).
                if (RenderLinks.Get(session.Model, id) is not { } now) return;
                Prepared? prepared;
                try
                {
                    prepared = Prepare(now, false, generation, out var done);
                    if (done != null) { Finish(id, cts); return; }
                }
                catch (Exception ex) { Console.Error.WriteLine($"[engine] render link {id}: {ex}"); Finish(id, cts); return; }
                var task = Task.Run(() =>
                {
                    try { Commit(prepared!, false, generation, cts.Token); }
                    catch (Exception ex) { Console.Error.WriteLine($"[engine] render link {id}: {ex}"); }
                    finally { Finish(id, cts); }
                });
                lock (_lock) { _running.RemoveAll(t => t.IsCompleted); _running.Add(task); }
            }
            if (Between is { } between) between(Work); else Work();
        }
    }

    void Finish(string id, CancellationTokenSource cts)
    {
        lock (_lock)
            if (_jobs.TryGetValue(id, out var current) && current == cts) _jobs.Remove(id);
    }

    /// <summary>What decides the quick check: the model's revision and every option the link writes with.</summary>
    string QuickKey(RenderLink l) =>
        $"{session.Model.Revision}|{l.Format}|{l.Path}|{l.ViewId}|{l.Phase}|{l.Origin}|{l.Lights}|{l.Cameras}|{l.Sun}|{l.SunDate}|{l.SunHour}|{l.Flat}|{l.Plants}|{Look.Epoch}.{Look.Version}|{string.Join(",", l.MaterialNames.OrderBy(x => x.Key, StringComparer.Ordinal).Select(x => x.Key + "=" + x.Value))}";

    static bool OnDisk(string path, Written w)
    {
        if (w.Sha256 == null) return false;
        try
        {
            var info = new FileInfo(path);
            return info.Exists && info.Length == w.Bytes && info.LastWriteTimeUtc.Ticks == w.Ticks;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or ArgumentException or NotSupportedException) { return false; }
    }

    /// <summary>
    /// The link's scene built and written to bytes, on the session's thread; <paramref name="done"/> set (and nothing to write)
    /// when nothing changed by the quick check, or when the export failed (the state says why).
    /// </summary>
    Prepared? Prepare(RenderLink link, bool force, int generation, out Written? done)
    {
        done = null;
        var before = Load(link.Id);
        var quick = QuickKey(link);
        if (!force && before.Quick == quick && OnDisk(link.Path, before))
        {
            before.State = "unchanged"; before.At = Now(); before.Message = null; before.Reparented = [];
            Keep(link.Id, before, generation);
            Tell(link, before);
            done = before;
            return null;
        }
        var options = new MeshExportOptions(link.Format, link.ViewId, link.Phase, Origin: link.Origin,
            Lights: link.Lights, Cameras: link.Cameras, Sun: link.Sun, SunDate: link.SunDate, SunHour: link.SunHour)
        {
            // The realistic look (R5): the drawn textures always, the plants unless the link asks for the simple bodies.
            Realistic = Look.For(session.Query, link.Plants == "realistic"),
        };
        var next = before.Copy();
        next.Quick = quick;
        try
        {
            // A link admitted before a format id became built in (stl, 3mf) is refused, not written with the new built-in
            // writer in place of the extension's the link was made for.
            if (FormatProblem(link.Target, link.Format) is { } refused) throw new CommandException(refused);
            var (bytes, result) = MeshExport.Write(session, options, scene => Shape(scene, link, before, next));
            return new Prepared(link, bytes, before.Copy(), next, result.Notes);
        }
        catch (Exception ex) when (ex is CommandException or ModelException or InvalidOperationException or ArgumentException or IOException)
        {
            var failed = before.Copy();
            failed.State = "failed"; failed.At = Now(); failed.Message = ex.Message; failed.Reparented = [];
            Keep(link.Id, failed, generation);
            Tell(link, failed);
            done = failed;
            return null;
        }
    }

    /// <summary>The scene with the names the file had (or first names for what is new), flat when asked; the parents and the reparented noted in <paramref name="next"/>.</summary>
    static MeshScene Shape(MeshScene scene, RenderLink link, Written before, Written next)
    {
        // Materials: the name asked for (renamed in the renderer on request), else the one first written, else its own made unique.
        var materials = new List<MeshMaterial>(scene.Materials.Count);
        var used = new HashSet<string>(StringComparer.Ordinal);
        var keys = scene.Materials.Select(m => m.Key ?? "name:" + m.Name).ToList();
        string? Known(string key) => link.MaterialNames.TryGetValue(key, out var asked) ? asked : before.Materials.GetValueOrDefault(key);
        // The names the file already gives the materials present, which a new one may not take.
        var taken = new HashSet<string>(keys.Select(Known).OfType<string>(), StringComparer.Ordinal);
        for (var i = 0; i < scene.Materials.Count; i++)
        {
            var m = scene.Materials[i];
            var key = keys[i];
            var name = Known(key);
            if (name == null || used.Contains(name))
            {
                name = RenderLinks.Unique(m.Name, new HashSet<string>(taken.Concat(used), StringComparer.Ordinal));
                next.Materials[key] = name;
            }
            used.Add(name);
            materials.Add(m with { Name = name });
        }

        // Nodes: the root and the building, each storey, each element (an assembly's parts under it).
        string NodeName(string key, string fresh) => before.Nodes.TryGetValue(key, out var n) ? n.Name : fresh;
        var nodes = new Dictionary<string, (string Parent, string Name)>(StringComparer.Ordinal);
        var project = NodeName("#project", scene.Project);
        var building = NodeName("#building", scene.Building);
        nodes["#project"] = ("", project);
        nodes["#building"] = ("#project", building);
        MeshElement Element(MeshElement e, string parent)
        {
            var name = NodeName(e.GlobalId, $"{e.Name} [{e.GlobalId}]");
            nodes[e.GlobalId] = (parent, name);
            return e with { Name = name, Children = e.Children?.Select(c => Element(c, e.GlobalId)).ToList() };
        }
        var groups = scene.Groups.Select(g =>
        {
            var key = g.GlobalId;
            var name = NodeName(key, g.Name);
            if (!link.Flat) nodes[key] = ("#building", name);
            return g with { Name = name, Elements = g.Elements.Select(e => Element(e, link.Flat ? "#building" : key)).ToList() };
        }).ToList();

        // Twinmotion loses what was set on an object whose parent changed: said by name.
        next.Reparented = [.. nodes.Where(x => before.Nodes.TryGetValue(x.Key, out var was) && was.Parent != x.Value.Parent).Select(x => x.Value.Name).Order(StringComparer.Ordinal)];
        // What the file names now, and what it named before and no longer carries (an element hidden today keeps its name for tomorrow).
        foreach (var (k, v) in nodes) next.Nodes[k] = v;
        return scene with { Project = project, Building = building, Groups = groups, Materials = materials, Flat = link.Flat };
    }

    SemaphoreSlim DiskOf(string id)
    {
        lock (_lock) return _disk.TryGetValue(id, out var s) ? s : _disk[id] = new SemaphoreSlim(1, 1);
    }

    /// <summary>The bytes to the link's file (any thread): skipped when they are those on disk already; written beside it and moved over.</summary>
    Written Commit(Prepared p, bool force, int generation, CancellationToken ct)
    {
        var link = p.Link;
        var next = p.Next;
        var disk = DiskOf(link.Id);
        disk.Wait(CancellationToken.None);
        try
        {
            if (ct.IsCancellationRequested) return next;
            var sha = Convert.ToHexStringLower(SHA256.HashData(p.Bytes));
            next.Notes = [.. p.Notes];
            next.At = Now();
            next.Message = null;
            if (!force && next.Sha256 == sha && OnDisk(link.Path, next))
            {
                next.State = "unchanged";
                next.Reparented = [];
            }
            else
            {
                try
                {
                    if (Path.GetDirectoryName(link.Path) is { Length: > 0 } dir) Directory.CreateDirectory(dir);
                    AtomicFile.Write(link.Path, p.Bytes);
                    var info = new FileInfo(link.Path);
                    next.Sha256 = sha;
                    next.Bytes = info.Length;
                    next.Ticks = info.LastWriteTimeUtc.Ticks;
                    next.WrittenAt = next.At;
                    next.State = "written";
                    // A link to Godot: Lapin's viewer project beside the file, said once, when it is made.
                    if (link.Target == "godot")
                    {
                        try { if (GodotViewer.Ensure(link.Path)) next.Notes = [.. next.Notes, GodotViewer.Note(link.Path)]; }
                        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
                        { next.Notes = [.. next.Notes, $"The file is written, but Lapin's viewer for Godot beside it is not ({ex.Message})."]; }
                    }
                }
                catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or ArgumentException or NotSupportedException)
                {
                    // The file as it was: its names and parents as the last write left them, so the next one compares with what is on disk.
                    var failed = p.Before.Copy();
                    failed.State = "failed";
                    failed.At = next.At;
                    failed.Notes = next.Notes;
                    failed.Reparented = [];
                    failed.Message = ex is UnauthorizedAccessException
                        ? $"Lapin may not write {Path.GetFileName(link.Path)} ({ex.Message}). Choose a folder you can write to."
                        : $"{Path.GetFileName(link.Path)} could not be written ({ex.Message}). If the renderer holds it open, close it there; Lapin writes it again at the next save, or with Write now.";
                    next = failed;
                }
            }
            if (ct.IsCancellationRequested && next.State != "written") return next;
            Keep(link.Id, next, generation);
            Tell(link, next);
            return next;
        }
        finally { disk.Release(); }
    }
}
