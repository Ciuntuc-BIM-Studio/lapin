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

    /// <summary>The part's name as it stands in the document.</summary>
    public string Name => Session.Model.Get(TypeId)?.Name ?? "Part";

    public JsonObject ToJson() => new()
    {
        ["document"] = Id, ["name"] = Name, ["typeId"] = TypeId, ["instanceId"] = InstanceId, ["storeyId"] = StoreyId,
        ["sourceTypeId"] = SourceTypeId, ["changed"] = Changed,
    };
}

/// <summary>
/// The part documents of an engine (docs/plan-parts-editor-window.md §2.1): opened from the project's parts (or a recovery journal),
/// saved as a <c>.lapinpart</c>'s text, loaded into the project and closed. The host calls them one at a time, under its one gate.
/// </summary>
/// <param name="project">The project's session: the catalogue and product each part document is made with, and what Load changes.</param>
/// <param name="files">A fresh <see cref="ProjectFiles"/> for each document's dispatcher: never the project's, whose versions, issued files and base copy are the open project's.</param>
/// <param name="journals">Where the part documents' recovery journals go (the user folder's <c>recovery/parts</c>); null: none (tests, the browser).</param>
public sealed class PartDocuments(Session project, Func<ProjectFiles> files, IJournalStore? journals = null)
{
    readonly Dictionary<string, PartDocument> _open = [];
    int _next;

    /// <summary>The storey a part document's part stands on: Revit's family templates' reference level.</summary>
    public const string RefLevel = "Ref. Level";

    /// <summary>What a call to a closed (or never opened) part document is told.</summary>
    public const string Closed = "That part document is not open: open the part again from the project.";

    public IReadOnlyCollection<PartDocument> Open => _open.Values;

    public PartDocument? Get(string? id) => id != null && _open.TryGetValue(id, out var d) ? d : null;

    /// <summary>The open document of a project's part, if one is (a second Edit part focuses it).</summary>
    public PartDocument? Of(string typeId) => _open.Values.FirstOrDefault(d => d.SourceTypeId == typeId);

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
    /// </summary>
    public JsonObject OpenPart(JsonObject p)
    {
        if ((string?)p["recover"] is { Length: > 0 } journal) return Recover(journal);
        var typeId = (string?)p["typeId"] ?? throw new CommandException("Which part: {typeId}.");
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
            Seed(d, text, MaterialsNamed(file), values, size);
            d.SourceTypeId = typeId;
            d.Base = (string?)state["hash"];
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

    /// <summary>
    /// A new document's model: a new project with one storey, the part brought in from its file text, one placed part of it at the origin,
    /// the materials it names that the new project lacks; then started over from that, so its undo history begins empty.
    /// </summary>
    static void Seed(PartDocument d, string text, IReadOnlyList<Entity> materials, JsonObject? values, string? size)
    {
        var s = d.Session;
        s.New(storeys: [(RefLevel, 0.0, 3.0)]);
        var storey = Spatial.Storeys(s.Model).First();
        s.Execute("library.import", new JsonObject { ["text"] = text, ["ext"] = "lapinpart" }, out var imported);
        var typeId = (string?)imported?["id"] ?? throw new CommandException("The part did not come into its document.");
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
                    list.Add((JsonNode)new JsonObject { ["file"] = w.File, ["name"] = (string?)tag["name"], ["at"] = w.At, ["edits"] = w.Edits, ["lastEdit"] = w.LastEdit, ["sourceTypeId"] = (string?)tag["sourceTypeId"] });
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

    /// <summary><c>part.list</c>: the open part documents.</summary>
    public JsonObject List() => new() { ["documents"] = new JsonArray([.. _open.Values.Select(d => (JsonNode)d.ToJson())]) };

    public PartDocument Require(string? id) => Get(id) ?? throw new CommandException(Closed);

    /// <summary>The part as a <c>.lapinpart</c>'s text, as the project's export writes it: {text, file}.</summary>
    static JsonObject FileOf(PartDocument d)
    {
        var f = Obj(d.Session.Query("studio.exportPart", new JsonObject { ["id"] = d.TypeId }), "The part's export");
        return new JsonObject { ["text"] = (string?)f["text"], ["file"] = (string?)f["file"], ["name"] = d.Name };
    }

    /// <summary><c>part.save {document}</c>: the part's file text (the window keeps it in the library or writes it); its changes count as saved.</summary>
    public JsonObject Save(string? id)
    {
        var d = Require(id);
        var o = FileOf(d);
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
    /// <c>part.load {document, choice?}</c> (docs/plan-parts-editor-window.md §5, decisions 5301–5302): the part put into the project,
    /// one undo step of the project, its placed parts updated in place (ids and GlobalIds kept). When the project's copy changed since
    /// the document was opened or last loaded (its hash is not the document's base), or is gone, nothing is done without a
    /// <paramref name="choice"/>: the answer is <c>{conflict: "changed" | "deleted"}</c>, and the window asks Overwrite, Load as a new
    /// part or Cancel. Returns the answer and the project's diff (null: nothing changed).
    /// </summary>
    public (JsonObject Result, Diff? Diff) Load(string? id, string? choice)
    {
        var d = Require(id);
        if (choice is not (null or "overwrite" or "new" or "cancel")) throw new CommandException($"„{choice}” is not a choice (overwrite, new or cancel).");
        if (choice == "cancel") return (new JsonObject { ["loaded"] = false, ["cancelled"] = true }, null);
        var asNew = choice == "new";
        if (d.SourceTypeId != null && !asNew)
        {
            var now = Obj(project.Query("studio.partState", new JsonObject { ["id"] = d.SourceTypeId }), "The part's state");
            var exists = now["exists"] is JsonValue ev && ev.TryGetValue<bool>(out var x) && x;
            if (!exists) return (new JsonObject { ["loaded"] = false, ["conflict"] = "deleted", ["name"] = d.Name }, null);
            if ((string?)now["hash"] != d.Base && choice != "overwrite")
                return (new JsonObject { ["loaded"] = false, ["conflict"] = "changed", ["name"] = d.Name, ["projectName"] = (string?)now["name"] }, null);
        }
        var text = (string?)FileOf(d)["text"]!;
        var args = new JsonObject { ["text"] = text, ["typeId"] = asNew ? null : d.SourceTypeId, ["asNew"] = asNew || d.SourceTypeId == null };
        var diff = project.Execute("studio.loadPart", args, History.Me, out var result);
        var r = Obj(result, "Load into project");
        d.SourceTypeId = (string?)r["id"];
        d.Base = (string?)r["hash"];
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
