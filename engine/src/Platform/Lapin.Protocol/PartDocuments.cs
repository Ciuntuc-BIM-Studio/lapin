using System.Text.Json.Nodes;
using Lapin.Model;
using Lapin.Platform;

namespace Lapin.Protocol;

/// <summary>
/// One part open in the Parts editor window (docs/plan-parts-editor-window.md §2, decisions 5295–5296, stage P1): a model of its own,
/// a second <see cref="Lapin.Platform.Session"/> beside the project's in the same engine, with its own undo history, builds, diffs and
/// recovery journal. It holds a project entity, one storey (Ref. Level at 0), the part type and one placed part of it at the origin,
/// so every Parts editor command runs on it unchanged. The project is touched only when the part is opened from it (its file text
/// copied out) and at Load into project (copied back, one undo step of the project).
/// </summary>
public sealed class PartDocument
{
    internal PartDocument(string id, Session session, EngineDispatcher dispatcher)
    {
        Id = id;
        Session = session;
        Dispatcher = dispatcher;
    }

    /// <summary>Its name in calls: <c>part:1</c>, <c>part:2</c>…</summary>
    public string Id { get; }
    public Session Session { get; }
    public EngineDispatcher Dispatcher { get; }
    public Recovery? Recovery { get; internal set; }

    /// <summary>The project's part it was opened from (null: from a file, or the project's was loaded as a new one since, which it then names).</summary>
    public string? SourceTypeId { get; internal set; }
    /// <summary>The hash of the project's definition when it was opened or last loaded (<c>studio.partState</c>); null: none in the project.</summary>
    public string? Base { get; internal set; }
    /// <summary>The part type in this document.</summary>
    public string TypeId { get; internal set; } = "";
    /// <summary>The placed part the editor edits on, at the origin.</summary>
    public string InstanceId { get; internal set; } = "";
    /// <summary>The storey it stands on (Ref. Level).</summary>
    public string StoreyId { get; internal set; } = "";

    /// <summary>
    /// The <c>.lapinpart</c> on this computer the document is (stage P6: opened from it, or saved to it), which Save writes again; null:
    /// none yet (opened from a project, a new part, or from a file's text as the browser gives it).
    /// </summary>
    public string? Path { get; internal set; }

    /// <summary>
    /// The project's entities the part's members name by id (their types, layer sets, materials…), copied in under new ids: the project's
    /// id → this document's. Load into project and Save write the project's ids back into the definition, so the members name the
    /// project's own types again.
    /// </summary>
    public IReadOnlyDictionary<string, string> Ids { get; internal set; } = new Dictionary<string, string>();

    /// <summary>
    /// The entries of the part's rename log (<c>partLog</c>, Lapin.Studio's <c>PartLoad.Note</c>) the project has had, at the last Load:
    /// the next Load sends only those after them, and undoes those undone since (decision 5338).
    /// </summary>
    public IReadOnlyList<JsonObject> Loaded { get; internal set; } = [];

    /// <summary>The identity the part now has in the project when it differs from the one it came with (it was loaded as a new part): its file's <c>key</c>.</summary>
    public string? Key { get; internal set; }
    /// <summary>The part's hash as the document was opened (from its project or its file): the base again when another project is opened.</summary>
    public string? Opened { get; internal set; }

    /// <summary>The hash of the part's definition when it was opened, loaded or saved (null: never, a recovered document).</summary>
    internal string? Settled { get; set; }

    /// <summary>The part's definition as it stands, hashed as <c>studio.partState</c> hashes the project's.</summary>
    internal string? Hash() => (string?)Session.Query("studio.partState", new JsonObject { ["id"] = TypeId })?["hash"];

    /// <summary>
    /// Whether the part changed since it was opened, loaded or saved: what closing would lose (the journal keeps it). Test values
    /// chosen on the placed part are not the part, and do not count.
    /// </summary>
    public bool Changed => Hash() != Settled;

    internal void Settle() => Settled = Hash();

    /// <summary>The name and changed state the project's windows were last told (the host's).</summary>
    public (string Name, bool Changed)? Told { get; set; }

    /// <summary>The part's name as it stands in the document.</summary>
    public string Name => Session.Model.Get(TypeId)?.Name ?? "Part";

    public JsonObject ToJson() => new()
    {
        ["document"] = Id, ["name"] = Name, ["typeId"] = TypeId, ["instanceId"] = InstanceId, ["storeyId"] = StoreyId,
        ["sourceTypeId"] = SourceTypeId, ["changed"] = Changed, ["path"] = Path,
    };
}

/// <summary>
/// The part documents of an engine (docs/plan-parts-editor-window.md §2.1): opened from the project's parts (or a recovery journal),
/// saved as a <c>.lapinpart</c>'s text, loaded into the project and closed. The host calls them one at a time, under its one gate.
/// </summary>
/// <param name="project">The project's session: the catalogue and product each part document is made with, and what Load changes.</param>
/// <param name="files">A fresh <see cref="ProjectFiles"/> for each document's dispatcher: never the project's, whose versions, issued files and base copy are the open project's.</param>
/// <param name="journals">Where the part documents' recovery journals go (the user folder's <c>recovery/parts</c>); null: none (tests, the browser).</param>
public sealed class PartDocuments
{
    readonly Session project;
    readonly Func<ProjectFiles> files;
    readonly IJournalStore? journals;
    readonly Dictionary<string, PartDocument> _open = [];
    int _next;

    public PartDocuments(Session project, Func<ProjectFiles> files, IJournalStore? journals = null)
    {
        this.project = project;
        this.files = files;
        this.journals = journals;
        // A project made or opened (stage P6): the engine's session as it starts is not one; every one after it is. What a part document
        // knew of the project before (the part it came from, what it had loaded) was another project's: forgotten, its base the part as opened, so Load
        // finds the part in the new project by its key, then its name, as for a part opened from a file (§5.2).
        project.HistoryChanged += e =>
        {
            // Saved: its name may have changed (the part windows name the project they load into).
            if (e.Kind == "saved") { ProjectChanged?.Invoke(); return; }
            if (e.Kind != "start") return;
            _started = true;
            // Another project: nothing of the last one is known in it; the part as it was opened is the base its part of the same key is compared with.
            foreach (var d in _open.Values) { d.SourceTypeId = null; d.Base = d.Opened; d.Loaded = []; }
            ProjectChanged?.Invoke();
        };
    }

    bool _started;

    /// <summary>
    /// Whether a project is open to load into (stage P6): one made or opened since the engine started, one with a file, or one with
    /// anything done in it. The session an engine starts with, before the start screen's choice, is none.
    /// </summary>
    public bool ProjectOpen => _started || project.Path != null || project.History.CanUndo;

    /// <summary>The project Load goes into, as the part windows show it: <c>{open, name}</c> (its file's name; null while it has none).</summary>
    public JsonObject ProjectState() => new()
    {
        ["open"] = ProjectOpen,
        ["name"] = project.Path is { } p ? System.IO.Path.GetFileNameWithoutExtension(p) : null,
    };

    /// <summary>Called when the project was replaced (made or opened): the host tells the part windows.</summary>
    public Action? ProjectChanged { get; set; }

    /// <summary>What a Load with no project open is told.</summary>
    public const string NoProject = "No project is open: open or start one, then load the part into it.";

    /// <summary>The storey a part document's part stands on: Revit's family templates' reference level.</summary>
    public const string RefLevel = "Ref. Level";

    /// <summary>The part document's elevations, as Revit's family templates name them, and where each looks from.</summary>
    public static readonly (string Name, string Direction)[] Elevations = [("Front", "south"), ("Right", "east"), ("Back", "north"), ("Left", "west")];

    /// <summary>What a call to a closed (or never opened) part document is told.</summary>
    public const string Closed = "That part document is not open: open the part again from the project.";

    public IReadOnlyCollection<PartDocument> Open => _open.Values;

    public PartDocument? Get(string? id) => id != null && _open.TryGetValue(id, out var d) ? d : null;

    /// <summary>The open document of a project's part, if one is (a second Edit part focuses it).</summary>
    public PartDocument? Of(string typeId) => _open.Values.FirstOrDefault(d => d.SourceTypeId == typeId);

    /// <summary>The open document of a file, if one is (opening the file again focuses it).</summary>
    public PartDocument? OfFile(string path) => _open.Values.FirstOrDefault(d => d.Path != null && string.Equals(System.IO.Path.GetFullPath(d.Path), System.IO.Path.GetFullPath(path), OperatingSystem.IsLinux() ? StringComparison.Ordinal : StringComparison.OrdinalIgnoreCase));

    /// <summary>
    /// Called when a document is made: the host wires its deliveries. The document's session is made with the project's catalogue
    /// and product, so a part's members build with their own modules.
    /// </summary>
    public Action<PartDocument>? Made { get; set; }

    PartDocument NewDocument()
    {
        var id = $"part:{++_next}";
        var session = new Session(project.Catalog, project.Product);
        var dispatcher = new EngineDispatcher(session, files()) { FollowsOpenProject = false };
        var d = new PartDocument(id, session, dispatcher);
        _open[id] = d;
        Made?.Invoke(d);
        return d;
    }

    static JsonObject Obj(JsonNode? n, string what) => n as JsonObject ?? throw new CommandException($"{what} did not answer.");

    /// <summary>
    /// <c>part.open {typeId, instanceId?}</c>: the project's part copied into a new part document (or the one already open on it, with
    /// <c>existing: true</c>), its placed part taking <c>instanceId</c>'s values and size as its test values.
    /// <c>part.open {recover: file}</c>: a part document's journal left by a crash brought back.
    /// <c>part.open {path}</c> or <c>{text, name?}</c> (stage P6): a <c>.lapinpart</c> (or an older <c>.lapinfamily</c>) opened with no
    /// project behind it: the file on this computer (it stays the document's, Save writes it), or its text as the browser reads it.
    /// </summary>
    public JsonObject OpenPart(JsonObject p)
    {
        if ((string?)p["recover"] is { Length: > 0 } journal) return Recover(journal);
        if (p["new"] is JsonObject fresh) return OpenNew(fresh);
        if ((string?)p["path"] is { Length: > 0 } path) return OpenFile(path, null);
        if ((string?)p["text"] is { Length: > 0 } given) return OpenFile(null, given);
        var typeId = (string?)p["typeId"] ?? throw new CommandException("Which part: {typeId}, {path}, {text} or {new: {name, def}}.");
        if (Of(typeId) is { } already) { var o = already.ToJson(); o["existing"] = true; return o; }
        var file = Obj(project.Query("studio.exportPart", new JsonObject { ["id"] = typeId }), "The part's export");
        var text = (string?)file["text"] ?? throw new CommandException("The part could not be written out.");
        var state = Obj(project.Query("studio.partState", new JsonObject { ["id"] = typeId }), "The part's state");
        // The placed part it was opened on gives the test values (Flex, §4.3): its own values and size.
        JsonObject? values = null; string? size = null;
        if ((string?)p["instanceId"] is { Length: > 0 } iid && project.Model.Get(iid) is { } placed)
        {
            values = placed.Attrs["values"]?.DeepClone() as JsonObject;
            size = placed.Str("size");
        }
        var d = NewDocument();
        try
        {
            var (resources, relations, ids) = Referenced(project.Model, text);
            d.Ids = ids;
            Seed(d, PartIds.Mapped(text, ids), MaterialsNamed(file), values, size, resources, relations);
            d.SourceTypeId = typeId;
            d.Base = d.Opened = (string?)state["hash"];
            d.Settle();
            StartJournal(d);
        }
        catch { _open.Remove(d.Id); throw; }
        var r = d.ToJson();
        r["existing"] = false;
        return r;
    }

    /// <summary>
    /// <c>part.open {new: {name, def}}</c> (stage P5, §3, §4.4: no templates): a part document on a new part, made in the document by
    /// <c>studio.createPart</c> with that definition (New part's box, as the in-place editor makes it), the project untouched: it has the
    /// part only once the window loads it (Load into project adds it as a new part, its key the document's).
    /// </summary>
    JsonObject OpenNew(JsonObject fresh)
    {
        if (fresh["def"] is not JsonObject) throw new CommandException("A new part is {name, def}.");
        var d = NewDocument();
        try
        {
            var create = new JsonObject { ["name"] = ((string?)fresh["name"])?.Trim() is { Length: > 0 } n ? n : "Part", ["def"] = fresh["def"]!.DeepClone(), ["constrain"] = true };
            Seed(d, null, [], null, null, create: create);
            d.Settle();
            StartJournal(d);
        }
        catch { _open.Remove(d.Id); throw; }
        var r = d.ToJson();
        r["existing"] = false;
        return r;
    }

    /// <summary>
    /// A part file opened in a document of its own (stage P6, §3: File → Open, the start screen, a double click in the system): read as
    /// <c>library.import</c> reads it, the resources it carries (types, layer sets, materials) merged into the document, the project left
    /// as it is. Its <c>key</c> stays its identity, so Load into a project opened later finds the project's part by it (then by name).
    /// </summary>
    JsonObject OpenFile(string? path, string? text)
    {
        if (path != null)
        {
            path = HostFiles.Check(path);
            if (OfFile(path) is { } already) { var o = already.ToJson(); o["existing"] = true; return o; }
            if (!File.Exists(path)) throw new CommandException($"There is no file at {path}.");
            text = File.ReadAllText(path);
        }
        var d = NewDocument();
        try
        {
            Seed(d, text, [], null, null);
            d.Path = path;
            // The file as it came is the base: a project's part of its key still that definition loads without asking, one changed since asks.
            d.Base = d.Opened;
            d.Settle();
            StartJournal(d);
        }
        catch { _open.Remove(d.Id); throw; }
        var r = d.ToJson();
        r["existing"] = false;
        return r;
    }

    /// <summary>The project's materials a part's bodies name, copied as new entities (never the project's own objects: audit of 01.01.2027).</summary>
    List<Entity> MaterialsNamed(JsonObject file)
    {
        var names = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        void Walk(JsonNode? n)
        {
            switch (n)
            {
                case JsonObject o:
                    foreach (var (k, v) in o)
                    {
                        if (k == "material" && v is JsonValue mv && mv.TryGetValue<string>(out var m) && m.Length > 0) names.Add(m);
                        else Walk(v);
                    }
                    break;
                case JsonArray a: foreach (var x in a) Walk(x); break;
            }
        }
        try { Walk(JsonNode.Parse((string)file["text"]!)?["def"]); } catch (System.Text.Json.JsonException) { }
        return [.. project.Model.OfClass(IfcClass.Material).Where(m => names.Contains(m.Name))];
    }

    /// <summary>Studio's part type (<c>Parts.TypeClass</c>): a part never brings another part along.</summary>
    const string PartTypeClass = "LapinSolidType";

    /// <summary>What never comes into a part document with a part: the spatial structure, views and annotations.</summary>
    static readonly HashSet<string> NotCarried = [IfcClass.Project, IfcClass.Site, IfcClass.Building, IfcClass.BuildingStorey, IfcClass.Space, IfcClass.Annotation, Views.Class];

    /// <summary>
    /// The project's entities a part file's definition names by id (Part A of the window's P2, decision 5314): its members' types,
    /// materials and the layer sets their usages stand on, their doors' and windows' types, and everything those name in turn (a layer
    /// set's materials, a type's own layer set through IfcRelAssociatesMaterial, a profile copy), each copied under a new id, with the
    /// material associations among them. Never an element placed in the project, the spatial structure or a view.
    /// </summary>
    internal static (List<Entity> Entities, List<Relation> Relations, Dictionary<string, string> Ids) Referenced(IModelView m, string text)
    {
        JsonNode? def;
        try { def = JsonNode.Parse(text)?["def"]; } catch (System.Text.Json.JsonException) { return ([], [], []); }
        var ids = new Dictionary<string, string>();
        var queue = new Queue<Entity>();
        bool Carried(Entity e) => !NotCarried.Contains(e.Class) && e.Class != PartTypeClass
            && m.RelatingOf(e.Id, IfcClass.RelContainedInSpatialStructure) is null && m.RelatingOf(e.Id, IfcClass.RelDefinesByType) is null
            && m.RelatingOf(e.Id, IfcClass.RelAggregates) is null;
        void Need(string id)
        {
            if (ids.ContainsKey(id) || m.Get(id) is not { } e || !Carried(e)) return;
            ids[id] = GlobalId.New();
            queue.Enqueue(e);
        }
        PartIds.Strings(def, Need);
        var relations = new List<Relation>();
        var entities = new List<Entity>();
        while (queue.Count > 0)
        {
            var e = queue.Dequeue();
            PartIds.Strings(e.Attrs, Need);
            // What a type stands on: its layer set or material, given by the association it is a related of.
            foreach (var r in m.RelationsOf(e.Id, IfcClass.RelAssociatesMaterial).Where(r => r.Related.Contains(e.Id))) Need(r.Relating);
            entities.Add(e);
        }
        var copied = entities.Select(e => new Entity(ids[e.Id], e.Class, e.Name, (JsonObject)PartIds.Map(e.CloneAttrs(), ids)!, e.PredefinedType)).ToList();
        var seen = new HashSet<string>();
        foreach (var e in entities)
            foreach (var r in m.RelationsOf(e.Id).Where(r => seen.Add(r.Id)))
            {
                if (!r.Class.StartsWith("IfcRelAssociates", StringComparison.Ordinal) || !ids.TryGetValue(r.Relating, out var relating)) continue;
                var related = r.Related.Where(ids.ContainsKey).Select(x => ids[x]).ToList();
                if (related.Count > 0) relations.Add(new Relation(GlobalId.New(), r.Class, relating, related, r.Attrs?.DeepClone() as JsonObject));
            }
        return (copied, relations, ids);
    }

    /// <summary>
    /// A new document's model: a new project with one storey, the part brought in from its file text, one placed part of it at the origin,
    /// the materials it names that the new project lacks; then started over from that, so its undo history begins empty.
    /// </summary>
    static void Seed(PartDocument d, string? text, IReadOnlyList<Entity> materials, JsonObject? values, string? size,
        IReadOnlyList<Entity>? resources = null, IReadOnlyList<Relation>? relations = null, JsonObject? create = null)
    {
        var s = d.Session;
        s.New(storeys: [(RefLevel, 0.0, 3.0)]);
        // What the members name comes first, so the placed part's members build with their own types and layer sets.
        if (resources is { Count: > 0 })
            s.Load([.. s.Model.Entities, .. resources], [.. s.Model.Relations, .. relations ?? []], null);
        var storey = Spatial.Storeys(s.Model).First();
        // A new part (P5) is made in the document as New part makes one in a project; an existing one comes from its file's text.
        JsonNode? imported;
        if (create != null) s.Execute("studio.createPart", create, out imported);
        else s.Execute("library.import", new JsonObject { ["text"] = text, ["ext"] = "lapinpart" }, out imported);
        var typeId = (string?)imported?["id"] ?? throw new CommandException("The part did not come into its document.");
        // The definition as a project holds it once imported (before the document binds its planes to it): what a project's copy is compared with.
        d.Opened = (string?)s.Query("studio.partState", new JsonObject { ["id"] = typeId })?["hash"];
        var place = new JsonObject { ["typeId"] = typeId, ["storeyId"] = storey.Id, ["at"] = new JsonArray(0, 0) };
        if (values is { Count: > 0 }) place["values"] = values.DeepClone();
        if (size != null) place["size"] = size;
        JsonNode? placed;
        try { s.Execute("studio.placePart", place, out placed); }
        catch (CommandException) when (values != null || size != null)
        {
            // The placed part's values no longer build the part (a size gone): the defaults, then.
            place.Remove("values"); place.Remove("size");
            s.Execute("studio.placePart", place, out placed);
        }
        var instanceId = (string?)placed?["id"] ?? throw new CommandException("The part could not be placed in its document.");
        // The part's views and planes (stage P2, §4.2): its reference planes bound to its definition, and the elevations of Revit's
        // family templates on the part's own origin (Front looks at it from −y, Right from +x…); Ref. Level is the storey's plan, {3D} the 3D view.
        s.Execute("studio.setupPartDocument", new JsonObject { ["typeId"] = typeId, ["instanceId"] = instanceId }, out _);
        foreach (var (name, direction) in Elevations)
            s.Execute("view.create", new JsonObject { ["kind"] = "elevation", ["direction"] = direction, ["name"] = name, ["scale"] = 20 }, out _);
        var have = s.Model.OfClass(IfcClass.Material).Select(m => m.Name).ToHashSet(StringComparer.OrdinalIgnoreCase);
        var entities = s.Model.Entities.ToList();
        foreach (var m in materials.Where(m => have.Add(m.Name)))
            entities.Add(new Entity(GlobalId.New(), m.Class, m.Name, m.CloneAttrs(), m.PredefinedType));
        s.Load(entities, s.Model.Relations.ToList(), null);
        (d.TypeId, d.InstanceId, d.StoreyId) = (typeId, instanceId, storey.Id);
    }

    void StartJournal(PartDocument d)
    {
        if (journals == null) return;
        d.Recovery = new Recovery(journals, d.Session, Tag(d));
    }

    static JsonObject Tag(PartDocument d) => new()
    {
        ["name"] = d.Name, ["typeId"] = d.TypeId, ["instanceId"] = d.InstanceId, ["storeyId"] = d.StoreyId, ["sourceTypeId"] = d.SourceTypeId, ["base"] = d.Base,
        ["ids"] = new JsonObject([.. d.Ids.Select(kv => KeyValuePair.Create(kv.Key, (JsonNode?)kv.Value))]),
        ["loaded"] = new JsonArray([.. d.Loaded.Select(x => (JsonNode)x.DeepClone())]), ["key"] = d.Key, ["path"] = d.Path, ["opened"] = d.Opened,
    };

    JsonObject Recover(string file)
    {
        if (journals == null) throw new CommandException("This engine keeps no journals of part documents.");
        if (!journals.Holds(file)) throw new CommandException("Not a recovery journal.");
        var tag = Recovery.TagOf(journals, file) ?? throw new CommandException("That journal is not a part document's.");
        var d = NewDocument();
        try
        {
            d.Session.New(plain: true);
            d.Recovery = new Recovery(journals, d.Session, tag);
            d.Recovery.Restore(file);
            d.TypeId = (string?)tag["typeId"] ?? "";
            d.InstanceId = (string?)tag["instanceId"] ?? "";
            d.StoreyId = (string?)tag["storeyId"] ?? Spatial.Storeys(d.Session.Model).FirstOrDefault()?.Id ?? "";
            d.SourceTypeId = (string?)tag["sourceTypeId"];
            d.Base = (string?)tag["base"];
            d.Ids = (tag["ids"] as JsonObject ?? []).Where(kv => kv.Value is JsonValue).ToDictionary(kv => kv.Key, kv => (string)kv.Value!);
            d.Loaded = [.. (tag["loaded"] as JsonArray ?? []).OfType<JsonObject>().Select(x => (JsonObject)x.DeepClone())];
            d.Key = (string?)tag["key"];
            d.Path = (string?)tag["path"];
            d.Opened = (string?)tag["opened"];
            if (d.Session.Model.Get(d.TypeId) is null) throw new CommandException("The journal does not hold its part.");
        }
        catch
        {
            d.Recovery?.End(keep: true);
            _open.Remove(d.Id);
            throw;
        }
        // What the journal brought back is in neither the project nor a file: it counts as changed, so closing asks.
        d.Settled = null;
        var r = d.ToJson();
        r["existing"] = false;
        r["recovered"] = true;
        return r;
    }

    /// <summary><c>part.recoverable</c>: the part documents' journals left by a crash, newest first, with the part's name.</summary>
    public JsonObject Recoverable()
    {
        var list = new JsonArray();
        if (journals != null)
        {
            var mine = _open.Values.Select(d => d.Recovery?.CurrentFile).OfType<string>().ToHashSet();
            foreach (var w in Recovery.ListIn(journals).Where(w => !mine.Contains(w.File)))
                if (Recovery.TagOf(journals, w.File) is { } tag)
                    list.Add((JsonNode)new JsonObject { ["file"] = w.File, ["name"] = (string?)tag["name"], ["at"] = w.At, ["edits"] = w.Edits, ["lastEdit"] = w.LastEdit, ["sourceTypeId"] = (string?)tag["sourceTypeId"], ["path"] = (string?)tag["path"] });
        }
        return new JsonObject { ["journals"] = list };
    }

    /// <summary><c>part.discardRecovery {file}</c>: a part document's journal thrown away.</summary>
    public JsonObject DiscardRecovery(string? file)
    {
        if (journals == null || file == null || !journals.Holds(file)) throw new CommandException("Not a recovery journal.");
        if (journals.InUse(file)) throw new CommandException("That journal is in use.");
        journals.Delete(file);
        return new JsonObject { ["discarded"] = true };
    }

    /// <summary><c>part.list</c>: the open part documents, and the project Load would go into (<see cref="ProjectState"/>).</summary>
    public JsonObject List() => new() { ["documents"] = new JsonArray([.. _open.Values.Select(d => (JsonNode)d.ToJson())]), ["project"] = ProjectState() };

    public PartDocument Require(string? id) => Get(id) ?? throw new CommandException(Closed);

    /// <summary>The part as a <c>.lapinpart</c>'s text, as the project's export writes it: {text, file}.</summary>
    static JsonObject FileOf(PartDocument d)
    {
        var f = Obj(d.Session.Query("studio.exportPart", new JsonObject { ["id"] = d.TypeId }), "The part's export");
        // The members name the project's types and layer sets again, as the project's own export of the part would.
        var text = (string?)f["text"];
        if (text != null && d.Ids.Count > 0) text = PartIds.Mapped(text, d.Ids.ToDictionary(kv => kv.Value, kv => kv.Key));
        // Loaded as a new part since: its identity in the project is that part's.
        if (text != null && d.Key != null && JsonNode.Parse(text) is JsonObject root)
        {
            root["key"] = d.Key;
            text = root.ToJsonString(new System.Text.Json.JsonSerializerOptions { WriteIndented = true });
        }
        return new JsonObject { ["text"] = text, ["file"] = (string?)f["file"], ["name"] = d.Name };
    }

    /// <summary>The part's rename log in the document as it stands (Lapin.Studio's <c>PartLoad.LogAttr</c> on its part type).</summary>
    static List<JsonObject> LogOf(PartDocument d) => [.. (d.Session.Model.Get(d.TypeId)?.Attrs["partLog"] as JsonArray ?? []).OfType<JsonObject>()];

    /// <summary>
    /// The renames Load sends (§5.3): those undone since the last Load taken back (newest first: a parameter renamed back to its old key),
    /// then those made since, in order. A removal undone is not sent back: the project's values it dropped are gone with that Load.
    /// </summary>
    static JsonArray Renames(PartDocument d)
    {
        var log = LogOf(d);
        var now = log.Select(x => (string?)x["id"]).ToHashSet();
        var had = d.Loaded.Select(x => (string?)x["id"]).ToHashSet();
        var o = new JsonArray();
        foreach (var x in d.Loaded.Reverse().Where(x => !now.Contains((string?)x["id"]) && (string?)x["to"] != null))
            o.Add((JsonNode)new JsonObject { ["what"] = (string?)x["what"], ["from"] = (string?)x["to"], ["to"] = (string?)x["from"] });
        foreach (var x in log.Where(x => !had.Contains((string?)x["id"])))
            o.Add((JsonNode)new JsonObject { ["what"] = (string?)x["what"], ["from"] = (string?)x["from"], ["to"] = (string?)x["to"] });
        return o;
    }

    /// <summary>What Load sends to the project: the file's text, the part it goes into, the renames and the resources' choices.</summary>
    JsonObject LoadArgs(PartDocument d, bool asNew, JsonObject? resources) => new()
    {
        ["text"] = (string?)FileOf(d)["text"], ["typeId"] = asNew ? null : d.SourceTypeId, ["asNew"] = asNew,
        ["renames"] = asNew ? new JsonArray() : Renames(d), ["resources"] = resources?.DeepClone(),
    };

    /// <summary>The conflict Load asks about (§5.5), from the preview: the project's part gone, or changed since it was opened or last loaded; null: none.</summary>
    static string? ConflictOf(PartDocument d, JsonObject preview)
    {
        if (preview["missing"] is JsonValue mv && mv.TryGetValue<bool>(out var missing) && missing) return "deleted";
        if (preview["target"] is not JsonObject target) return null;
        var hash = (string?)target["hash"];
        if (hash == d.Base) return null;
        // The project's part is this very definition already (another project's copy of it, a file's): nothing to ask.
        return hash == d.Hash() ? null : "changed";
    }

    /// <summary>
    /// <c>part.loadPreview {document, choice?, resources?}</c> (§5.4): what Load would do, the project left as it is, with the conflict
    /// Load would ask about (<c>conflict: changed | deleted</c>, none when there is nothing to ask).
    /// </summary>
    public JsonObject LoadPreview(string? id, string? choice, JsonObject? resources)
    {
        var d = Require(id);
        if (!ProjectOpen) throw new CommandException(NoProject);
        var asNew = choice == "new";
        var preview = Obj(project.Query("studio.loadPartPreview", LoadArgs(d, asNew, resources)), "Load's preview");
        if (!asNew && choice != "overwrite" && ConflictOf(d, preview) is { } conflict) preview["conflict"] = conflict;
        preview["projectName"] = (preview["target"] as JsonObject)?["name"]?.DeepClone();
        return preview;
    }

    /// <summary>
    /// <c>part.save {document, path?}</c>: the part's file text (the window keeps it in the library, or a browser downloads it); its changes
    /// count as saved. With <paramref name="path"/> (stage P6, the desktop's Save and Save as…), the <c>.lapinpart</c> is written there and
    /// becomes the document's file.
    /// </summary>
    public JsonObject Save(string? id, string? path = null)
    {
        var d = Require(id);
        var o = FileOf(d);
        if (path is { Length: > 0 })
        {
            path = HostFiles.Check(path);
            if (OfFile(path) is { } other && other != d) throw new CommandException($"{System.IO.Path.GetFileName(path)} is open in another Parts editor window: save it there, or choose another name.");
            if (System.IO.Path.GetDirectoryName(System.IO.Path.GetFullPath(path)) is { Length: > 0 } dir) Directory.CreateDirectory(dir);
            File.WriteAllText(path, (string?)o["text"] ?? throw new CommandException("The part could not be written out."));
            d.Path = path;
            o["path"] = path;
        }
        d.Settle();
        RestartJournal(d);
        return o;
    }

    /// <summary>The journal started again from the document as it is (saved or loaded: nothing before is lost if the engine stops now).</summary>
    void RestartJournal(PartDocument d)
    {
        if (d.Recovery == null || journals == null) return;
        d.Recovery.End(keep: false);
        // The journal's base is the document as it stands: its history before cannot be replayed on it, so it starts from here.
        d.Recovery = new Recovery(journals, d.Session, Tag(d));
    }

    /// <summary>
    /// <c>part.load {document, choice?, resources?}</c> (docs/plan-parts-editor-window.md §5, decisions 5301–5302, 5337–5343): the part
    /// put into the project, one undo step of the project, its placed parts updated in place (ids and GlobalIds kept), their values
    /// following the part's rename log, the resources it carries merged (<c>resources</c>: the conflicts' choices, rename or keep). When
    /// the project's copy changed since the document was opened or last loaded (its hash is not the document's base), or is gone,
    /// nothing is done without a <paramref name="choice"/>: the answer is <c>{conflict: "changed" | "deleted", preview}</c>, and the
    /// window asks Overwrite, Load as a new part or Cancel. Returns the report and the project's diff (null: nothing changed).
    /// </summary>
    public (JsonObject Result, Diff? Diff) Load(string? id, string? choice, JsonObject? resources = null)
    {
        var d = Require(id);
        if (!ProjectOpen && choice != "cancel") throw new CommandException(NoProject);
        if (choice is not (null or "overwrite" or "new" or "cancel")) throw new CommandException($"„{choice}” is not a choice (overwrite, new or cancel).");
        if (choice == "cancel") return (new JsonObject { ["loaded"] = false, ["cancelled"] = true }, null);
        var asNew = choice == "new";
        var args = LoadArgs(d, asNew, resources);
        if (!asNew && choice != "overwrite")
        {
            var preview = Obj(project.Query("studio.loadPartPreview", args.DeepClone().AsObject()), "Load's preview");
            if (ConflictOf(d, preview) is { } conflict)
                return (new JsonObject { ["loaded"] = false, ["conflict"] = conflict, ["name"] = d.Name, ["projectName"] = (preview["target"] as JsonObject)?["name"]?.DeepClone(), ["preview"] = preview }, null);
        }
        // Overwrite of a part gone: nothing to overwrite, a new part then.
        if (choice == "overwrite" && d.SourceTypeId != null && project.Model.Get(d.SourceTypeId) is null) { args["typeId"] = null; args["asNew"] = true; asNew = true; }
        var diff = project.Execute("studio.loadPart", args, History.Me, out var result);
        var r = Obj(result, "Load into project");
        d.SourceTypeId = (string?)r["id"];
        d.Base = (string?)r["hash"];
        if (asNew) d.Key = (string?)r["key"];
        d.Loaded = [.. LogOf(d).Select(x => (JsonObject)x.DeepClone())];
        d.Settle();
        RestartJournal(d);
        r["loaded"] = true;
        return (r, diff);
    }

    /// <summary>
    /// <c>part.close {document}</c>: the document let go, its journal removed (the window asked Load, Save or Discard first). An engine
    /// that stops with a document open leaves its journal for the next start (<see cref="Recoverable"/>).
    /// </summary>
    public JsonObject Close(string? id)
    {
        var d = Require(id);
        d.Recovery?.End(keep: false);
        d.Recovery = null;
        _open.Remove(d.Id);
        return new JsonObject { ["closed"] = true, ["document"] = d.Id };
    }

    /// <summary>The engine stops: each open document's journal kept when it has changes nobody loaded or saved, removed otherwise.</summary>
    public void Shutdown()
    {
        foreach (var d in _open.Values)
        {
            bool keep;
            try { keep = d.Changed; } catch (Exception ex) when (ex is CommandException or ModelException) { keep = true; }
            d.Recovery?.End(keep: keep);
        }
        _open.Clear();
    }
}

/// <summary>Ids in a part file's definition: every string of a JSON tree, and the tree with some of them replaced.</summary>
internal static class PartIds
{
    public static void Strings(JsonNode? n, Action<string> each, int depth = 0)
    {
        if (depth > 64) return;
        switch (n)
        {
            case JsonObject o: foreach (var (_, v) in o) Strings(v, each, depth + 1); break;
            case JsonArray a: foreach (var v in a) Strings(v, each, depth + 1); break;
            case JsonValue v when v.TryGetValue<string>(out var s) && s.Length > 0: each(s); break;
        }
    }

    /// <summary>The tree with every string that is a key of <paramref name="map"/> replaced by its value (the tree itself, changed).</summary>
    public static JsonNode? Map(JsonNode? n, IReadOnlyDictionary<string, string> map)
    {
        static JsonNode? To(JsonNode? v, IReadOnlyDictionary<string, string> map) =>
            v is JsonValue jv && jv.TryGetValue<string>(out var s) && map.TryGetValue(s, out var to) ? JsonValue.Create(to) : null;
        switch (n)
        {
            case JsonObject o:
                foreach (var k in o.Select(kv => kv.Key).ToList())
                    if (To(o[k], map) is { } r) o[k] = r; else Map(o[k], map);
                return o;
            case JsonArray a:
                for (var i = 0; i < a.Count; i++)
                    if (To(a[i], map) is { } r) a[i] = r; else Map(a[i], map);
                return a;
            default: return To(n, map) ?? n;
        }
    }

    /// <summary>A part file's text with its definition's ids mapped (unchanged when none is named).</summary>
    public static string Mapped(string text, IReadOnlyDictionary<string, string> map)
    {
        if (map.Count == 0) return text;
        JsonNode? root;
        try { root = JsonNode.Parse(text); } catch (System.Text.Json.JsonException) { return text; }
        if (root is not JsonObject o || o["def"] is not JsonObject def) return text;
        var any = false;
        Strings(def, x => any |= map.ContainsKey(x));
        // The resources the part carries (their refs and what they name) are the project's ids too.
        Strings(o["resources"], x => any |= map.ContainsKey(x));
        if (!any) return text;
        o["def"] = Map(def.DeepClone(), map);
        if (o["resources"] is JsonObject res) o["resources"] = Map(res.DeepClone(), map);
        return o.ToJsonString();
    }
}
