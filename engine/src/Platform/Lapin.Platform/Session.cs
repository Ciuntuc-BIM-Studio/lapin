using System.Text.Json.Nodes;
using Lapin.Geometry;
using Lapin.Drawing;
using Lapin.Drawing.Views;
using Lapin.Model;

namespace Lapin.Platform;

/// <summary>
/// One open project in the engine: the model, its history, and the geometry
/// derived from it. Every change comes in as a command and goes out as a
/// <see cref="Diff"/>: the entities and relationships it changed and the
/// elements whose geometry it rebuilt. Single-threaded by design.
/// </summary>
public sealed partial class Session
{
    readonly ModuleCatalog _catalog;
    readonly ProductManifest _product;
    readonly ModelStore _store = new();
    readonly History _history;
    readonly Dictionary<string, Built> _built = [];
    /// <summary>What each read id is read by: the elements to rebuild when it changes.</summary>
    readonly Dictionary<string, HashSet<string>> _readers = [];
    /// <summary>The builds that took each shared set of reads whole (decision 2345), and the sets each key is in.</summary>
    readonly Dictionary<ReadGroup, HashSet<string>> _groupMembers = new(ReferenceEqualityComparer.Instance);
    // Sets, not lists (decision 4495): a class's cutters read whole make a group per revision, and the parts placed one by one each
    // keep the one of their build, so a key was in hundreds of them and letting one go searched the list for each of its keys.
    readonly Dictionary<string, HashSet<ReadGroup>> _groupsOf = [];

    /// <summary>The elements whose builds read <paramref name="key"/>: by their own reads, or by a shared set they took.</summary>
    IEnumerable<string> ReadersOf(string key)
    {
        if (_readers.TryGetValue(key, out var r)) foreach (var id in r) yield return id;
        if (_groupsOf.TryGetValue(key, out var gs)) foreach (var g in gs) foreach (var id in _groupMembers[g]) yield return id;
    }

    /// <summary>Whether a build reads <paramref name="key"/>.</summary>
    bool HasReaders(string key) => _readers.ContainsKey(key) || _groupsOf.ContainsKey(key);
    readonly Dictionary<string, string> _foreignClasses = [];
    /// <summary>The extension modules the file opened was written with (by module id): those this edition lacks are reported and written back.</summary>
    readonly Dictionary<string, FileExtension> _fileExtensions = new(StringComparer.Ordinal);
    long _version;

    /// <summary>An element as built: its geometry, what it read, its render item as the tessellator made it (its edges before the seams go), and its box.</summary>
    sealed record Built(ElementGeometry? Geometry, HashSet<string> Reads, RenderItem? Item, (Vec3 Min, Vec3 Max)? Bounds)
    {
        /// <summary>The shared sets of reads it took whole (<see cref="ReadGroup"/>, decision 2345): read as <see cref="Reads"/> are.</summary>
        public ReadGroup[] Groups { get; init; } = [];
        /// <summary>Everything it read: its own reads and its groups'.</summary>
        public IEnumerable<string> AllReads => Groups.Length == 0 ? Reads : Reads.Concat(Groups.SelectMany(g => g.Keys));
        /// <summary>What a build says of itself, kept when its geometry and render arrays are let go (<see cref="Session.MaintainMemory"/>).</summary>
        public bool HasGeometry { get; init; }
        public bool HadItem { get; init; }
        public bool Fine { get; init; }
        /// <summary>It has a maquette body (<see cref="ElementGeometry.VegetationShape"/>), kept as <see cref="Fine"/> is.</summary>
        public bool Maquette { get; init; }
        public string? Storey { get; init; }
        public bool Released { get; init; }
        /// <summary>An instance of a shared body: its mesh is the session's, made and sent by the render, so it is never kept or let go.</summary>
        public bool Pinned { get; init; }
        public long EntityVersion { get; init; }
        /// <summary>Of everything it read when it was built; null when that cannot be told.</summary>
        public (ulong A, ulong B)? Stamp { get; init; }
        public long Bytes { get; init; }
    }

    /// <summary>Each solid's faces ready for the seams, once per solid (solids are immutable; an element rebuilt brings new ones).</summary>
    readonly System.Collections.Concurrent.ConcurrentDictionary<Solid, List<Seams.Plane>> _planes = new(ReferenceEqualityComparer.Instance);
    /// <summary>The solids whose faces the items being made looked at (<see cref="TrimSeamPlanes"/>).</summary>
    readonly System.Collections.Concurrent.ConcurrentDictionary<Solid, byte> _planesUsed = new(ReferenceEqualityComparer.Instance);

    /// <summary>The shared bodies' meshes (docs/plan-instancing.md), each with the body it was tessellated from; and those the interface has.</summary>
    readonly System.Collections.Concurrent.ConcurrentDictionary<string, (object Body, string Maps, SharedMesh Mesh)> _meshes = new();
    readonly HashSet<string> _meshesSent = [];
    /// <summary>
    /// One lock per shared body (docs/plan-performance.md, S1.3): the elements built on every core tessellate different bodies
    /// at once, and the instances of one body wait for its mesh, made once. One lock for all of them made every body wait for the others'.
    /// </summary>
    readonly System.Collections.Concurrent.ConcurrentDictionary<string, object> _meshLocks = new();

    /// <summary>
    /// Everything that changes the project's history, as it happens: what the
    /// recovery journal writes. "start": a new or opened project (what came
    /// before is gone from the session); "saved": the project written to its
    /// file (what came before is safe); "tx", "undo", "redo": an edit.
    /// </summary>
    public event Action<HistoryEvent>? HistoryChanged;
    bool _quiet;

    void Emit(string kind, Transaction? t = null, string? author = null)
    {
        if (_quiet || HistoryChanged is not { } handlers) return;
        var e = new HistoryEvent(kind, t, author == History.Me ? null : author);
        foreach (var h in handlers.GetInvocationList().Cast<Action<HistoryEvent>>())
        {
            // A listener that fails (the recovery journal on a full disk) never undoes what was done: the edit stands, its diff goes
            // out, and the user is told (audit 15.11.2026, P10).
            try { h(e); }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or ObjectDisposedException or InvalidOperationException or NotSupportedException)
            {
                Console.Error.WriteLine($"[engine] the recovery journal: {ex}");
                lock (_warnings) _warnings.Add($"The recovery journal could not be written ({ex.Message}): what is done since is not kept if Lapin stops unexpectedly. Save the project.");
            }
        }
    }

    readonly List<string> _warnings = [];

    /// <summary>
    /// A batt hatch's band thinner than this on paper (mm) gets no heads and strokes: the one figure the 3D caps, the drawings'
    /// bands (Lapin.Drawing's Pens) and the drafted hatches (Drafts) share, written there as 1.2 still.
    /// </summary>
    public const double MinBattBandMm = 1.2;

    /// <summary>Notes what went wrong beside a call that still goes through, for the reply to tell (<see cref="TakeWarnings"/>).</summary>
    public void Warn(string message)
    {
        lock (_warnings) _warnings.Add(message);
    }

    /// <summary>What went wrong beside a call that still went through (the recovery journal not written), for the reply to tell; emptied when taken.</summary>
    public IReadOnlyList<string> TakeWarnings()
    {
        lock (_warnings)
        {
            if (_warnings.Count == 0) return [];
            var o = _warnings.Distinct().ToList();
            _warnings.Clear();
            return o;
        }
    }

    public Session(ModuleCatalog catalog, ProductManifest product)
    {
        _catalog = catalog;
        _product = product;
        _history = new History(_store);
        StartEmpty();
    }

    public IModelView Model => _store;
    public ModuleCatalog Catalog => _catalog;
    public ProductManifest Product => _product;
    public History History => _history;
    public string? Path { get; private set; }

    /// <summary>The app's version: the build's (0.1.&lt;commit count&gt;, given as InformationalVersion when the desktop app is built), without the commit hash.</summary>
    public static string AppVersion { get; } = (typeof(Session).Assembly.GetCustomAttributes(typeof(System.Reflection.AssemblyInformationalVersionAttribute), false).FirstOrDefault() as System.Reflection.AssemblyInformationalVersionAttribute)?.InformationalVersion.Split('+')[0] ?? "0";

    public SessionInfo Info() => new(
        _product,
        _catalog.Modules.Select(m => new ModuleInfo(m.Id, m.Name, m.SchemaVersion)).ToList(),
        [],
        _catalog.Classes.Select(c => new NodeTypeInfo(c.Descriptor.Class, c.Descriptor.Label, c.Module, c.Descriptor.Color, c.Descriptor.Color, c.Descriptor.Kind, "", c.Descriptor.Kind == "element", c.Descriptor.Fields, [], false)).ToList(),
        [],
        _catalog.Commands.Select(c => new CommandInfo(c.Name, c.Label)).ToList(),
        "m",
        AppVersion,
        _catalog.Catalogs,
        _catalog.Overrides.Count > 0 ? _catalog.Overrides : null);

    // ------------------------------------------------------------ project

    /// <summary>
    /// The storeys a new project starts with (name, base level, height): the
    /// foundations below ±0.00, the ground floor and the first floor.
    /// </summary>
    public static readonly IReadOnlyList<(string Name, double Elevation, double Height)> NewProjectStoreys =
    [
        ("Foundations", -1.5, 1.5),
        ("Ground floor", 0.0, 3.0),
        ("First floor", 3.0, 3.0),
    ];

    /// <summary>
    /// A new project: the project, site and building, and its storeys
    /// (<see cref="NewProjectStoreys"/>); <paramref name="plain"/>: one ground
    /// floor only, for a project another file fills (an old project, an IFC
    /// opened as a project). <paramref name="storeys"/>: a start screen
    /// template's own levels (decision 261), bottom up. Nothing to undo,
    /// nothing to save.
    /// </summary>
    /// <param name="profileStandards">The profile standards its pickers offer (decision 457; none: all), from the user's choice for new projects.</param>
    public Diff New(bool plain = false, IReadOnlyList<(string Name, double Elevation, double Height)>? storeys = null, IReadOnlyList<string>? profileStandards = null)
    {
        _newProfileStandards = plain ? null : profileStandards;
        if (plain) StartEmpty();
        else if (storeys is { Count: > 0 }) StartEmpty(storeys, fresh: true);
        else StartEmpty(_product.Storeys is { Length: > 0 } own ? [.. own.Select(x => (x.Name, x.Elevation, x.Height))] : NewProjectStoreys, fresh: true);
        _newProfileStandards = null;
        Path = null;
        Emit("start");
        return Snapshot();
    }

    /// <summary>
    /// A new project made from an IFC file (an IFC opened as a project, docs/spec-ifc.md, Structura spațială): the
    /// project, site, building and storeys under the file's GlobalIds and names from the start, so nothing that refers
    /// to them (a storey's plan, a site plan, an element's storey) ever needs another id; the template's storeys the
    /// file has not are not made. A file with no storey gets the session's ground floor. Nothing to undo, nothing to save.
    /// </summary>
    public Diff New(SpatialSeed seed)
    {
        var first = Spatial.DefaultStorey(_product);
        IReadOnlyList<SpatialSeed.Level> storeys = seed.Storeys.Count > 0 ? seed.Storeys
            : [new SpatialSeed.Level(null, first.Name, first.Elevation, first.Height)];
        StartEmpty([.. storeys.Select(x => (x.Name, x.Elevation, x.Height))], fresh: true, seed with { Storeys = storeys });
        Path = null;
        Emit("start");
        return Snapshot();
    }

    /// <summary>
    /// A new project made from a template (decision 470): any project's content, its model left out
    /// (<see cref="ProjectTemplates.Strip"/>, so a whole project serves as well as a template saved as one), under new
    /// GlobalIds (<see cref="ProjectTemplates.Renew"/>), brought up to date as an opened file is. No file yet; nothing to
    /// undo, nothing to save.
    /// </summary>
    public Diff NewFromTemplate(IEnumerable<Entity> entities, IEnumerable<Relation> relations, IReadOnlyDictionary<string, string>? classModules = null)
    {
        var store = new ModelStore();
        new History(store).Load(entities, relations);
        var (es, rs) = ProjectTemplates.Strip(store, _catalog);
        if (!es.Any(e => e.Class == IfcClass.BuildingStorey)) throw new CommandException("The template has no storey: it is not a Lapin project.");
        var (fresh, freshRelations) = ProjectTemplates.Renew(es, rs);
        return Load(fresh, freshRelations, null, classModules);
    }

    /// <summary>The open project as a template keeps it (<see cref="ProjectTemplates.Strip"/>): its set-up, no model.</summary>
    public (List<Entity> Entities, List<Relation> Relations) TemplateContent() => ProjectTemplates.Strip(_store, _catalog);

    IReadOnlyList<string>? _newProfileStandards;

    /// <summary>The session as it starts, before a project is made or opened: one ground floor.</summary>
    void StartEmpty() => StartEmpty([Spatial.DefaultStorey(_product)]);

    /// <param name="fresh">A new project the user starts (not one another file fills): it takes what new projects start with
    /// where an older project keeps what it had (an opening's height under a dimension, decision 338).</param>
    /// <param name="seed">The spatial structure of an IFC file the project is made from: its GlobalIds and names (the storeys as <paramref name="storeys"/>, in the same order).</param>
    void StartEmpty(IReadOnlyList<(string Name, double Elevation, double Height)> storeys, bool fresh = false, SpatialSeed? seed = null)
    {
        RefuseDuringStep(ownerToo: true);
        _foreignClasses.Clear();
        _fileExtensions.Clear();
        ForgetMeshes();
        _history.Load([], []);
        _history.Execute("New project", edit =>
        {
            var building = Spatial.EnsureBuilding(edit, seed);
            // A new project's dimensions write an opening's height under the line (report #92, decision 338); an older one's
            // styles say nothing of it, and stay off.
            if (fresh && Spatial.Project(edit.Model) is { } project)
            {
                var attrs = project.CloneAttrs();
                attrs["drafting"] = new JsonObject { ["dimStyles"] = new JsonArray(new JsonObject { ["id"] = Standards.Standard, ["name"] = "Standard", ["openingHeight"] = Standards.NewProjectOpeningHeight }) };
                // The profile standards its pickers offer: names only, no profile is copied until a type uses it.
                if (_newProfileStandards != null) ProfileLibraries.ProfileStandards.Write(attrs, _newProfileStandards);
                foreach (var start in _catalog.All<INewProject>()) start.Start(attrs);
                edit.Replace(project.With(attrs: attrs));
            }
            for (var i = 0; i < storeys.Count; i++)
            {
                var (name, elevation, height) = storeys[i];
                var level = seed != null && i < seed.Storeys.Count ? seed.Storeys[i] : null;
                Spatial.AddStorey(edit, building, level?.Id, name, elevation, height, level?.Aggregation);
            }
            // A new project's MEP runs cut provision openings in the walls and floors they cross (decision 293), load-bearing ones
            // reported instead; a project opened from a file keeps what it has (none: off).
            if (storeys.Count > 1 && _catalog.CutDefaults.ContainsKey("IfcPipeSegment"))
                edit.Add(new Entity(edit.NewId(), CutOrder.Class, "Cut order", new JsonObject { ["priorities"] = new JsonObject(), ["mep"] = CutOrder.MepCut.NewProject.ToJson() }));
            // A new project's Site: its site plan and its location plan, on the ground floor.
            if (storeys.Count > 1 && SitePlans.Host(edit.Model) is { } host)
                foreach (var purpose in SitePlans.Purposes)
                {
                    var (attrs, name) = SitePlans.New(purpose, host.Id, null, null);
                    var siteView = new Entity(edit.NewId(), Views.Class, name, attrs);
                    edit.Add(siteView);
                    if (_catalog.OwnerOf(IfcClass.Annotation) != null) foreach (var key in DrawingKeys.SiteKeys(edit.NewId, siteView.Id)) edit.Add(key);
                }
        });
        _history.Reset();
        ForgetAll();
        StartOver();
    }

    /// <summary>
    /// The module that wrote a class: its owner in this product, else the
    /// module the file says wrote it (a module this product does not have:
    /// its entities are kept and written back as they came).
    /// </summary>
    public string ModuleOf(string ifcClass) => _catalog.OwnerOf(ifcClass) ?? _foreignClasses.GetValueOrDefault(ifcClass, "unknown");

    /// <summary>
    /// The modules this edition lacks whose content the project holds (classes the file says they wrote, entities they own:
    /// <see cref="ModuleOwned"/>), by id; kept as they are and written back as they came.
    /// </summary>
    public IReadOnlyList<string> AbsentModules()
    {
        var loaded = _catalog.Modules.Select(m => m.Id).ToHashSet();
        var o = new SortedSet<string>(StringComparer.Ordinal);
        foreach (var (cls, module) in _foreignClasses)
            if (!loaded.Contains(module) && module != "unknown" && Model.OfClass(cls).Any()) o.Add(module);
        foreach (var e in Model.Entities)
            if (ModuleOwned.Of(e) is { } m && !loaded.Contains(m)) o.Add(m);
        return [.. o];
    }

    /// <summary>
    /// The extension modules the project was written with that this edition has not loaded (an extension not installed, or
    /// disabled), in module order: the interface offers to install them; their content is kept as for any absent module,
    /// and the next save records them again (docs/plan-extension-modules.md §4.4).
    /// </summary>
    public IReadOnlyList<FileExtension> AbsentExtensions()
    {
        var loaded = _catalog.Modules.Select(m => m.Id).ToHashSet();
        return [.. _fileExtensions.Values.Where(x => !loaded.Contains(x.Module)).OrderBy(x => x.Module, StringComparer.Ordinal)];
    }

    /// <summary>Classes a file's content brought in through an edit (a version restored): which module wrote each, for the next save.</summary>
    public void AdoptClasses(IReadOnlyDictionary<string, string> classModules)
    {
        foreach (var (cls, module) in classModules)
            if (_catalog.OwnerOf(cls) == null) _foreignClasses[cls] = module;
    }

    /// <summary>Replaces the model with one read from a file (no undo step). <paramref name="classModules"/>: which module wrote each class.</summary>
    /// <param name="extensions">The extension modules the file was written with (<see cref="FileExtension"/>), by module id.</param>
    public Diff Load(IEnumerable<Entity> entities, IEnumerable<Relation> relations, string? path, IReadOnlyDictionary<string, string>? classModules = null,
        IReadOnlyDictionary<string, FileExtension>? extensions = null)
    {
        RefuseDuringStep(ownerToo: true);
        _foreignClasses.Clear();
        _fileExtensions.Clear();
        foreach (var (module, x) in extensions ?? new Dictionary<string, FileExtension>()) _fileExtensions[module] = x;
        foreach (var (cls, module) in classModules ?? new Dictionary<string, string>())
            if (_catalog.OwnerOf(cls) == null) _foreignClasses[cls] = module;
        var (es, rs) = Upgraded(entities, relations);
        _history.Load(es, rs);
        StartOver();
        ForgetAll();
        ForgetMeshes();
        Path = path;
        Emit("start");
        return Snapshot();
    }

    /// <summary>What an older Lapin wrote, as this one keeps it: each module's <see cref="IProjectUpgrade"/> in turn.</summary>
    public (IReadOnlyList<Entity> Entities, IReadOnlyList<Relation> Relations) Upgraded(IEnumerable<Entity> entities, IEnumerable<Relation> relations)
    {
        IReadOnlyList<Entity> es = entities as IReadOnlyList<Entity> ?? entities.ToList();
        IReadOnlyList<Relation> rs = relations as IReadOnlyList<Relation> ?? relations.ToList();
        foreach (var upgrade in _catalog.All<IProjectUpgrade>()) (es, rs) = upgrade.Upgrade(es, rs);
        return (es, rs);
    }

    /// <summary>
    /// Unsaved work brought back: the project as it started (a file's content,
    /// or a new project's first state), then the recorded edits, undos and
    /// redos done again. The undo history comes back with them; the project
    /// is unsaved.
    /// </summary>
    /// <remarks>
    /// An edit that cannot be done again (an imported file changed since) refuses the whole recovery: the project open before
    /// it comes back as it was, its model, undo steps, unsaved state and file, and its journal goes on (audit 24.12.2026, E1).
    /// </remarks>
    public Diff Recover(IEnumerable<Entity> entities, IEnumerable<Relation> relations, string? path, IReadOnlyDictionary<string, string>? classModules, IEnumerable<HistoryEvent> edits)
    {
        RefuseDuringStep(ownerToo: true);
        var kept = _history.Keep();
        var (keptPath, keptClasses, keptExtensions) = (Path, _foreignClasses.ToList(), _fileExtensions.ToList());
        _quiet = true;
        try
        {
            Load(entities, relations, path, classModules);
            foreach (var e in edits)
                switch (e.Kind)
                {
                    case "tx": _history.Replay(e.Transaction ?? throw new InvalidDataException("A journal edit without its changes.")); break;
                    case "replay": (e.Replay ?? throw new InvalidDataException("A journal edit without a way to do it again."))(this); break;
                    // An undo or redo with its changes: right even when what it undid was saved before the journal began.
                    case "undo" when e.Transaction is { } u: _history.ReplayUndo(u, undo: true, e.Author ?? History.Me); break;
                    case "redo" when e.Transaction is { } d: _history.ReplayUndo(d, undo: false, e.Author ?? History.Me); break;
                    case "undo": _history.Undo(e.Author ?? History.Me); break;
                    case "redo": _history.Redo(e.Author ?? History.Me); break;
                }
        }
        catch
        {
            _history.PutBack(kept);
            _foreignClasses.Clear();
            foreach (var (k, v) in keptClasses) _foreignClasses[k] = v;
            _fileExtensions.Clear();
            foreach (var (k, v) in keptExtensions) _fileExtensions[k] = v;
            Path = keptPath;
            StartOver();
            ForgetAll();
            ForgetMeshes();
            throw;
        }
        finally { _quiet = false; }
        _history.EndReplay();
        ForgetAll();
        return Snapshot();
    }

    /// <summary>
    /// What the edit in progress can be done again from (an import: its file, hash, mode and seed), for the recovery
    /// journal to record instead of the edit's every change; null for an ordinary edit. Set by the host round the edit.
    /// </summary>
    public JsonObject? EditSource { get; set; }

    /// <summary>Told how a long edit goes (an import: its stage, how much of it is done): the host shows it. May be called from any thread.</summary>
    public Action<string, int, int>? Progress { get; set; }

    /// <summary>Set when the user stops the long call running (the host's <c>cancel.long</c>): a command that looks at it (<see cref="IQueryContext.Cancellation"/>) stops, its edit undone.</summary>
    public CancellationToken Cancellation { get; set; }

    /// <summary>
    /// New ids from <paramref name="seed"/> until disposed, one after the other, so an edit done again from its source
    /// (a recovered import) makes the same ids as the first time, and the journal's later edits find them.
    /// </summary>
    public IDisposable SeededIds(long seed)
    {
        var was = _history.NewId;
        var n = 0L;
        _history.NewId = () =>
        {
            Span<byte> input = stackalloc byte[16];
            BitConverter.TryWriteBytes(input, seed);
            BitConverter.TryWriteBytes(input[8..], n++);
            Span<byte> hash = stackalloc byte[32];
            System.Security.Cryptography.SHA256.HashData(input, hash);
            return GlobalId.FromGuid(new Guid(hash[..16]));
        };
        return new Restore(() => _history.NewId = was);
    }

    sealed class Restore(Action back) : IDisposable { public void Dispose() => back(); }

    /// <summary>The project was written to <paramref name="path"/>: nothing left to save.</summary>
    public Diff Saved(string path)
    {
        Path = path;
        _history.MarkSaved();
        Emit("saved");
        return Empty();
    }

    // ------------------------------------------------------------ edits

    /// <summary>The model and its geometry as queries see them.</summary>
    public IQueryContext Reader => new QueryContext(this);

    public Diff Execute(string command, JsonObject args, out JsonNode? result) => Execute(command, args, Author, out result);

    /// <summary>Who the edits being made now are by: the computer's own user, or the shared session's guest whose call this is (the host sets it per call).</summary>
    public string Author { get; set; } = History.Me;

    /// <summary>
    /// Where the reference documents' bytes are kept (docs/plan-cde-references.md §3.5): in memory for a session on its own, the
    /// project's file's store when a host's dispatcher holds the session (it sets this).
    /// </summary>
    public Cde.References.IReferenceFiles ReferenceFiles { get; set; } = new Cde.References.MemoryReferenceFiles();

    /// <summary>What this copy keeps apart from the model and its commits (<see cref="ICopyState"/>): in memory on its own, with the project's history when a host's dispatcher holds the session (it sets this).</summary>
    public ICopyState CopyState { get; set; } = new MemoryCopyState();

    /// <summary>What writes the render links' files (docs/plan-render-bridge.md R2): the desktop dispatcher's (it sets this); null in the browser.</summary>
    public IRenderLinkWriter? RenderLinks { get; set; }

    /// <summary>A command made by <paramref name="author"/> (a guest of a shared session: their participant id).</summary>
    public Diff Execute(string command, JsonObject args, string author, out JsonNode? result)
    {
        var entry = _catalog.Command(command) ?? throw new CommandException($"Unknown command „{command}”.");
        JsonNode? r = null;
        // What a link brought in is read-only, except to the link commands and to the imports that make links.
        var allowLinked = command.StartsWith("link.", StringComparison.Ordinal) || command.EndsWith(".importDxf", StringComparison.Ordinal);
        var run = _cellRun;
        // A kept material a cell makes again is taken by the call, but the model's rollback of a failed edit does not give it back.
        var reuse = run?.SaveReuse();
        Transaction? t;
        try
        {
            t = Commit(LabelOf(entry, args), CommandBody(entry, command, args, author, allowLinked, run, x => r = x), author);
        }
        catch
        {
            run?.RestoreReuse(reuse);
            throw;
        }
        // A notebook cell run again (docs/plan-python-notebook-2.md §1.3): the ids its new elements took are the ones the script reads back.
        result = t != null && t.Seq == 0 ? AfterReuse(r, t) : r;
        // A step of its own that Adjust last operation can do again with other values (Session.AdjustLast.cs).
        if (t is { Seq: not 0 }) NoteAdjustable(t, command, args, author);
        if (t == null) return Empty();
        // In an open step the journal gets the step once, when it is committed (Session.Step.cs).
        if (t.Seq != 0) Emit("tx", t);
        return DiffAfter(t);
    }

    /// <summary>
    /// What running a command does inside its transaction: its handler, then what follows from any command (the elements a module
    /// drives, the modules' follow-ups, type defaults, components), its result handed to <paramref name="answer"/>. Shared by
    /// <see cref="Execute(string, JsonObject, string, out JsonNode?)"/> and <see cref="AmendLast"/>.
    /// </summary>
    Action<IEdit> CommandBody(CommandEntry entry, string command, JsonObject args, string author, bool allowLinked, CellRun? run, Action<JsonNode?> answer) => edit =>
    {
        var ctx = new CommandContext(edit, _catalog, new QueryContext(this), allowLinked, author);
        if (run != null) ctx.AnsweredByRun = (name, a) => name == "material.create" ? TakeKeptMaterial(ctx, run, a) : null;
        var r = ctx.AnsweredByRun?.Invoke(command, args) ?? entry.Handler(ctx, args);
        // What the command changed of elements a module drives, written back in the module's terms (docs/overrides.md, Driven elements).
        Driven.After(ctx, edit, command);
        // What follows from any command in a module's own terms (a sketch's constraints carried onto the shapes that replaced
        // theirs), added to the command's result.
        foreach (var f in ctx.Services.All<ICommandFollowUp>()) r = f.After(ctx, edit, command, args, r);
        // An element that took a type in the command: the type's instance defaults it lacks (TypeDefaults).
        TypeDefaults.Settle(edit);
        // An instance of a component changed: the others follow, in the same undo step (docs/components.md).
        Components.Settle(ctx, edit);
        answer(r);
    };

    /// <summary>The longest name a batch may give its undo step.</summary>
    public const int MaxBatchLabel = 120;

    /// <summary>
    /// The undo step's name: the command's label, or a batch's own (<c>edit.batch {steps, label}</c>, a script's
    /// <c>with lapin.batch("Facades")</c>, docs/python.md), trimmed and cut to <see cref="MaxBatchLabel"/> characters.
    /// </summary>
    static string LabelOf(CommandEntry entry, JsonObject args) =>
        entry.Name == "edit.batch" && args["label"] is JsonValue v && v.TryGetValue<string>(out var label) && label.Trim() is { Length: > 0 } named
            ? named.Length > MaxBatchLabel ? named[..MaxBatchLabel] : named
            : entry.Label;

    /// <summary>One edit made outside a module's commands (an IFC import): one undo step, journalled and diffed like a command.</summary>
    public Diff Edit(string label, Action<IEdit> edit)
    {
        var t = Commit(label, edit, Author);
        if (t == null) return Empty();
        if (t.Seq == 0) AfterReuse(null, t);
        if (t.Seq != 0) Emit("tx", t);
        // Being recovered (an import done again): the snapshot at the end draws everything once.
        return _quiet ? Empty() : DiffAfter(t);
    }

    /// <summary>
    /// One transaction, counted for the deliveries when it changed something: a stamp taken inside it stands after it
    /// (<see cref="IDeliveries.Stamp"/>), so the count moves on then even when it changed nothing.
    /// </summary>
    Transaction? Commit(string label, Action<IEdit> edit, string author)
    {
        // A script's step open: only its own connection edits (Session.Step.cs).
        RefuseDuringStep();
        Transaction? t = null;
        _inEdit = true;
        try { t = _history.Execute(label, edit, author); }
        finally
        {
            if (t != null || _stampedInEdit) Interlocked.Increment(ref _changes);
            _inEdit = _stampedInEdit = false;
        }
        if (t != null) Changed(t);
        return t;
    }

    // ------------------------------------------------------------ deliveries

    /// <summary>How many edits the session has made (a counter, never stored); the change count at which each id last changed; the last project started.</summary>
    long _changes, _startedAt;
    readonly Dictionary<string, long> _changedAt = [];
    bool _inEdit, _stampedInEdit;
    readonly System.Collections.Concurrent.ConcurrentQueue<(string Label, DeliveryStamp Since, Action<ICommandContext> Apply, IReadOnlyCollection<string>? Reads)> _deliveries = new();
    DeliveriesOf? _deliveriesOf;

    /// <summary>Where a module's background results go (<see cref="IDeliveries"/>), also through its commands' and queries' contexts.</summary>
    public IDeliveries Deliveries => _deliveriesOf ??= new DeliveriesOf(this);

    /// <summary>A delivery was queued (raised on the thread that delivered it): the host calls <see cref="TakeDeliveries"/> on the session's thread.</summary>
    public event Action? DeliveryWaiting;

    /// <summary>Whether deliveries wait to be applied.</summary>
    public bool DeliveriesWaiting => !_deliveries.IsEmpty;

    void Changed(Transaction t)
    {
        foreach (var id in t.TouchedIds()) _changedAt[id] = _changes;
    }

    /// <summary>A project opened or made: what was being worked out for the one before is stale.</summary>
    void StartOver()
    {
        _startedAt = Interlocked.Increment(ref _changes);
        _changedAt.Clear();
    }

    bool Stale(DeliveryStamp since, IReadOnlyCollection<string>? reads)
    {
        if (since.Value < _startedAt) return true;
        if (reads == null) return _changes > since.Value;
        foreach (var id in reads) if (_changedAt.TryGetValue(id, out var at) && at > since.Value) return true;
        return false;
    }

    /// <summary>
    /// The deliveries waiting, applied in the order they came, on the session's thread (between calls): each an undo step of
    /// its own, journalled; a stale one dropped, a failing one rolled back. What each became, with its diff to send.
    /// </summary>
    public IReadOnlyList<DeliveryOutcome> TakeDeliveries()
    {
        var o = new List<DeliveryOutcome>();
        // A script's step open: they wait for it to end, never joining it.
        if (StepOpen) return o;
        while (_deliveries.TryDequeue(out var d))
        {
            if (Stale(d.Since, d.Reads)) { o.Add(new(d.Label, "stale", d.Since.Author)); continue; }
            Transaction? t;
            try { t = Commit(d.Label, edit => d.Apply(new CommandContext(edit, _catalog, new QueryContext(this), author: d.Since.Author)), d.Since.Author); }
            catch (Exception ex)
            {
                // A background result must not take the session down: the model is as it was, the host says why.
                o.Add(new(d.Label, "failed", d.Since.Author, Error: ex.Message));
                continue;
            }
            if (t == null) { o.Add(new(d.Label, "empty", d.Since.Author)); continue; }
            Emit("tx", t);
            o.Add(new(d.Label, "applied", d.Since.Author, DiffAfter(t)));
        }
        return o;
    }

    sealed class DeliveriesOf(Session s) : IDeliveries
    {
        public DeliveryStamp Stamp()
        {
            if (s._inEdit) s._stampedInEdit = true;
            return new(Interlocked.Read(ref s._changes) + (s._inEdit ? 1 : 0), s.Author);
        }

        public void Deliver(string label, DeliveryStamp since, Action<ICommandContext> apply, IReadOnlyCollection<string>? reads = null)
        {
            ArgumentNullException.ThrowIfNull(apply);
            s._deliveries.Enqueue((label, since, apply, reads is null ? null : [.. reads]));
            s.DeliveryWaiting?.Invoke();
        }
    }

    /// <summary>
    /// <paramref name="author"/>'s last edit undone (docs/plan-multiplayer.md:
    /// in a shared history only their own, as a new transaction, which the
    /// journal keeps as one).
    /// </summary>
    public Diff Undo(string? author = null)
    {
        author ??= Author;
        // Adjust last operation ends with an undo or a redo (docs/plan-adjust-last.md).
        _adjustable = null;
        RefuseDuringStep(ownerToo: true);
        if (_history.Undo(author) is not { } t) return Empty();
        Interlocked.Increment(ref _changes);
        Changed(t);
        if (t.Reverts != null) Emit("tx", t); else Emit("undo", t, author);
        return DiffAfterUndoing(t);
    }

    public Diff Redo(string? author = null)
    {
        author ??= Author;
        // Adjust last operation ends with an undo or a redo (docs/plan-adjust-last.md).
        _adjustable = null;
        RefuseDuringStep(ownerToo: true);
        if (_history.Redo(author) is not { } t) return Empty();
        Interlocked.Increment(ref _changes);
        Changed(t);
        if (t.Redoes != null) Emit("tx", t); else Emit("redo", t, author);
        return DiffAfterUndoing(t);
    }

    /// <summary>
    /// <paramref name="count"/> of <paramref name="author"/>'s steps undone in one go (the Undo list, forum topic 555, decision
    /// 3872), stopping where the history ends: each one as <see cref="Undo(string?)"/> does it, journalled one by
    /// one, with one diff for them all. In a shared history a step refused (someone changed it since) ends the run there: what was
    /// undone before it stays undone, and the refusal is said as a warning (thrown when it is the first).
    /// </summary>
    public Diff Undo(string? author, int count) => count <= 1 ? Undo(author) : Steps(author ?? Author, count, undo: true);

    /// <summary><paramref name="count"/> of <paramref name="author"/>'s undone steps done again in one go, as <see cref="Undo(string?, int)"/>.</summary>
    public Diff Redo(string? author, int count) => count <= 1 ? Redo(author) : Steps(author ?? Author, count, undo: false);

    Diff Steps(string author, int count, bool undo)
    {
        // Adjust last operation ends with an undo or a redo (docs/plan-adjust-last.md).
        _adjustable = null;
        RefuseDuringStep(ownerToo: true);
        var done = new List<Transaction>();
        try
        {
            for (var i = 0; i < count; i++)
            {
                if ((undo ? _history.Undo(author) : _history.Redo(author)) is not { } t) break;
                Interlocked.Increment(ref _changes);
                Changed(t);
                if (undo) { if (t.Reverts != null) Emit("tx", t); else Emit("undo", t, author); }
                else if (t.Redoes != null) Emit("tx", t); else Emit("redo", t, author);
                // Alone, an undo hands back the transaction it took off, whose changes ran the other way.
                done.Add(undo && t.Reverts == null ? History.Backwards(t) : t);
            }
        }
        catch (ModelException ex) when (done.Count > 0)
        {
            lock (_warnings) _warnings.Add(ex.Message);
        }
        if (done.Count == 0) return Empty();
        return DiffAfterUndoing(History.Fold(done.Count == 1 ? done[0].Label : $"{(undo ? "Undo" : "Redo")} {done.Count} steps", done));
    }

    /// <summary>The document's state as <paramref name="author"/> sees it: their own undo and redo.</summary>
    public DocState StateFor(string author) => State() with
    {
        CanUndo = _history.CanUndoOf(author), CanRedo = _history.CanRedoOf(author),
        UndoLabel = _history.UndoLabelOf(author), RedoLabel = _history.RedoLabelOf(author), Adjust = AdjustFor(author),
    };

    public JsonNode? Query(string name, JsonObject args)
    {
        var q = _catalog.Query(name) ?? throw new CommandException($"Unknown query „{name}”.");
        return q(new QueryContext(this), args);
    }

    /// <summary>
    /// The elements built from what <paramref name="id"/> is: those whose geometry read the entity or its
    /// relationships, so an edit of it builds them again (what <see cref="DiffOf"/> rebuilds for that id).
    /// Reads of a whole class (every wall, for the joins' search) are left out: they say nothing about this one.
    /// </summary>
    public IReadOnlyList<string> DependentsOf(string id)
    {
        EnsureBuilt();
        var found = new HashSet<string>();
        foreach (var key in new[] { id, TrackingView.RelationsKey(id) })
            found.UnionWith(ReadersOf(key));
        found.Remove(id);
        // What builds nothing of itself (an opening a door fills: the door is what is drawn) is no dependent.
        return [.. found.Where(x => _store.Get(x) != null && !(_built.TryGetValue(x, out var b) && !b.HasGeometry)).Order(StringComparer.Ordinal)];
    }

    /// <summary>The entities the element <paramref name="id"/> was built from (its type, its storey, its host, the walls it joins), itself left out.</summary>
    public IReadOnlyList<string> DependenciesOf(string id)
    {
        EnsureBuilt();
        return _built.TryGetValue(id, out var b)
            ? [.. b.AllReads.Distinct().Where(r => r != id && _store.Get(r) != null).Order(StringComparer.Ordinal)]
            : [];
    }

    /// <summary>
    /// Every element built, so what read what is known for all of them. The interface's snapshot builds them
    /// and each edit builds what it adds, so only a session that has built nothing yet looks (a million
    /// references are not walked for every selection).
    /// </summary>
    void EnsureBuilt()
    {
        if (_built.Count > 0) return;
        var missing = _store.Entities.Where(e => ProducerOf(e) != null).ToList();
        if (missing.Count > 0) BuildMany(missing);
    }

    /// <summary>What its render says went wrong building an element (<see cref="IQueryContext.BuildProblems"/>), built first when it is not yet.</summary>
    public IReadOnlyList<string> BuildProblems(string id)
    {
        Geometry(id);
        return _built.TryGetValue(id, out var b) && b.Item?.Diagnostics is { Count: > 0 } d ? d : [];
    }

    /// <summary>An element's geometry as it is now (built when first asked for).</summary>
    public ElementGeometry? Geometry(string id)
    {
        if (_built.TryGetValue(id, out var b))
        {
            if (b.Released) { Rehydrate([id]); _built.TryGetValue(id, out b); }
            Touch(b?.Storey);
            return b?.Geometry;
        }
        return _store.Get(id) is { } e ? Build(e)?.Geometry : null;
    }

    /// <summary>An element's geometry built afresh with <paramref name="options"/>, outside the cache the views use (an export).</summary>
    public ElementGeometry? Geometry(string id, GeometryOptions options)
    {
        if (_store.Get(id) is not { } e || ProducerOf(e) is not { } producer) return null;
        var services = new ServicesWith(_catalog, options);
        var g = producer(e, _store, services);
        if (g != null) foreach (var f in _catalog.All<IGeometryFilter>()) g = f.Apply(e, g, _store, services) ?? g;
        return g;
    }

    /// <summary>What LOD 400 draws finer than <see cref="Geometry(string)"/>, kept as long as that geometry stands: it changes when the element does.</summary>
    readonly System.Runtime.CompilerServices.ConditionalWeakTable<ElementGeometry, ElementGeometry> _fine = new();

    /// <summary>The element as a view at LOD 400 draws it (<see cref="ElementGeometry.FineShape"/>); its own geometry when it has no finer shape.</summary>
    public ElementGeometry? FineGeometry(string id)
    {
        if (Geometry(id) is not { FineShape: true } g) return Geometry(id);
        return _fine.GetValue(g, _ => Geometry(id, new GeometryOptions(Fine: true)) ?? g);
    }

    /// <summary>What the vegetation's maquette style draws in place of <see cref="Geometry(string)"/> (decision 818), kept as long as that geometry stands.</summary>
    readonly System.Runtime.CompilerServices.ConditionalWeakTable<ElementGeometry, ElementGeometry> _maquette = new();

    /// <summary>The element as a view in the maquette style draws it (<see cref="ElementGeometry.VegetationShape"/>); its own geometry when it has no such body.</summary>
    public ElementGeometry? MaquetteGeometry(string id)
    {
        if (Geometry(id) is not { VegetationShape: true } g) return Geometry(id);
        return _maquette.GetValue(g, _ => Geometry(id, new GeometryOptions(Maquette: true)) ?? g);
    }

    /// <summary>
    /// What a 3D view draws otherwise than the render has it: finer from LOD 400 (decision 415), and in the vegetation's maquette
    /// style the plants' maquette bodies (decision 818). Under LOD 400 and coloured nothing, so no one else's mesh grows; else the
    /// bodies of <paramref name="ids"/> (null: of every element that has one).
    /// </summary>
    public FineBodies FineBodies(string? viewId, IReadOnlyList<string>? ids)
    {
        var view = viewId == null || viewId == GraphicsSets.View3d ? GraphicsSets.As3dView(_store) : _store.Get(viewId) is { Class: Views.Class } v && v.Str("kind") == "3d" ? v : throw new CommandException("Not a 3D view.");
        var vg = VisibilityGraphics.Of(_store, view);
        var lod = ViewDetail.Of(_store, view, vg);
        var fine = lod >= PlanDetail.Lod400;
        if (!fine && !vg.Maquette) return new FineBodies(lod, []);
        EnsureBuilt();
        var items = new List<FineBody>();
        var bands = new Dictionary<string, IReadOnlyList<LayerBand>?>();
        var q = new QueryContext(this);
        foreach (var id in ids ?? _built.Where(kv => fine && kv.Value.Fine || vg.Maquette && kv.Value.Maquette).Select(kv => kv.Key).ToList())
        {
            if (_store.Get(id) is not { } e || Geometry(id) is not { } g) continue;
            ElementGeometry? other = fine && g.FineShape ? FineGeometry(id) : vg.Maquette && g.VegetationShape ? vg.Shaped(q, id, g) : null;
            if (other == null) continue;
            items.Add(new FineBody(id, other.Parts.Select(p =>
            {
                var m = p.Tessellate();
                return new RenderPart(p.Name, p.Color, m.Positions, m.Normals, m.Indices, m.Edges, p.Material, ViewStyles.HiddenBy(_store, e.Id, p, bands), null, p.Key, RenderPart.GrainOf(p), SoftOf(p, e.Class));
            }).ToList()));
        }
        return new FineBodies(lod, items) { Vegetation = vg.Vegetation };
    }

    /// <summary>What an entity measures: its quantity sets and its parts' (none when its class has no measures).</summary>
    public IReadOnlyList<QuantitySet> Quantities(string id) => QuantitiesIn(_store, id, Geometry);

    /// <summary>What an entity of <paramref name="store"/> measures, its geometry (and its members') from <paramref name="geometry"/>: the session's model, or a what-if's copy.</summary>
    IReadOnlyList<QuantitySet> QuantitiesIn(IModelView store, string id, Func<string, ElementGeometry?> geometry)
    {
        if (store.Get(id) is not { } e) return [];
        // A group given a class (decision 1203): measured as one piece, its members its body.
        if (e.Class == Groups.Class) return ClassedGroups.Quantities(store, e, geometry);
        // Solids kept hidden behind the layered wall made of them (forum topic 101): the wall measures them, once.
        if (!Superseded.Counts(store, e)) return [];
        // A body an external program made measures as a body, whatever class it was given (docs/plan-external-geometry.md).
        if (ExternalBodies.IsOwned(e)) return ExternalBodies.Quantities(e, geometry(id), store);
        // A reference (its body from a file) measures by its file's quantities and its body, not by its class's native rules (ReferenceQuantities).
        if (ReferenceQuantities.Applies(e)) return ReferenceQuantities.Quantities(e, geometry(id), store);
        if (_catalog.QuantitiesOf(e.Class) is not { } producer) return [];
        var g = geometry(id);
        var sets = producer(e, g, store).ToList();
        // Cuts it should have had were not made (an opening left uncut, forum topic 612): no net values, rather than its gross ones as net.
        if (g is { CutsMissing: true }) sets = QuantitySets.WithoutNet(sets);
        // What other modules measure on it (a roof's panels and their accessories, IQuantityFilter).
        foreach (var f in _catalog.All<IQuantityFilter>()) sets.AddRange(f.Add(e, store));
        return sets;
    }

    /// <summary>How level a cap's face is to be drawn as a plan's cut: its normal's vertical share (as the caps' hatch lays it).</summary>
    const double LevelCap = 0.9;

    /// <summary>
    /// The caps a section seen in 3D closes the cut elements with
    /// (<see cref="SectionCaps"/>): for every built part the planes cut, the
    /// faces on the planes inside what they all keep, in the part's material,
    /// their outlines less the seams where one material goes on from one
    /// element into another (the 2D sections' rule). <paramref name="lift"/>
    /// moves them into the kept side, so the renderer's own clipping keeps them.
    /// <paramref name="drawing"/>: as a sheet draws the cut, each cap with its material's fill and hatch (a
    /// level cap its Cut (plan) graphics, an upright one its Cut (section)), the hatch at 1:<paramref name="scale"/>.
    /// </summary>
    /// <param name="fine">The bodies as a 3D view at LOD 400 draws them (decision 415), so the caps close them.</param>
    /// <param name="maquette">The plants as a 3D view in the vegetation's maquette style draws them (decision 818).</param>
    public List<CapItem> Caps(IReadOnlyList<ClipPlane> planes, double lift = 0.0005, bool drawing = false, double scale = 50, string layers = "all", bool fine = false, bool maquette = false)
    {
        var result = new List<CapItem>();
        if (planes.Count == 0) return result;
        var solids = new List<Solid>();
        var owners = new List<(string Id, int Part, GeometryPart Geometry)>();
        var seamKeys = new List<string?>();
        var keys = new Dictionary<string, string?>();
        var bands = new Dictionary<string, IReadOnlyList<LayerBand>?>();
        foreach (var (id, b0) in _built.ToArray())
        {
            if (b0.Bounds is not { } box || !b0.HadItem || !b0.HasGeometry) continue;
            var b = b0;
            // Only what a plane crosses and none cuts wholly away.
            var crossed = false;
            var gone = false;
            foreach (var p in planes)
            {
                double lo = double.MaxValue, hi = double.MinValue;
                for (var c = 0; c < 8; c++)
                {
                    var d = p.Distance(new Vec3((c & 1) == 0 ? box.Min.X : box.Max.X, (c & 2) == 0 ? box.Min.Y : box.Max.Y, (c & 4) == 0 ? box.Min.Z : box.Max.Z));
                    lo = Math.Min(lo, d); hi = Math.Max(hi, d);
                }
                if (hi < 0) { gone = true; break; }
                if (lo < 0) crossed = true;
            }
            if (gone || !crossed) continue;
            // What a plane crosses is built again if it was let go.
            if (b.Released) { Rehydrate([id]); if (!_built.TryGetValue(id, out b!)) continue; }
            if (b.Geometry is not { } g0 || b.Item == null) continue;
            var g = fine && g0.FineShape ? FineGeometry(id) ?? g0 : maquette && g0.VegetationShape ? MaquetteGeometry(id) ?? g0 : g0;
            var cls = _store.Get(id)?.Class ?? b.Item.Type;
            for (var i = 0; i < g.Parts.Count; i++)
            {
                // The layers the 3D view leaves out (its layers mode) have no caps: what is kept closes alone.
                if (!ViewStyles.Shows3d(_store, layers, id, g.Parts[i], bands)) continue;
                solids.Add(g.Parts[i].Solid);
                owners.Add((id, i, g.Parts[i]));
                seamKeys.Add(Views.SeamKeyOf(_store, g.Parts[i].Material, cls, keys));
            }
        }
        var byNode = new Dictionary<string, List<CapPart>>();
        List<CapPart> PartsOf(string id)
        {
            if (!byNode.TryGetValue(id, out var list)) { byNode[id] = list = []; result.Add(new CapItem(id, list)); }
            return list;
        }
        if (!drawing)
        {
            var caps = SectionCaps.Make(solids, planes, seamKeys, lift);
            for (var k = 0; k < caps.Length; k++)
            {
                var m = caps[k];
                if (m.Indices.Length == 0) continue;
                var (id, part, gp) = owners[k];
                PartsOf(id).Add(new CapPart(part, gp.Color, gp.Material, m.Positions, m.Normals, m.Indices, m.Edges));
            }
            return result;
        }
        // Drawn as a sheet draws the cut: a level cap as a plan's (its material's Cut (plan) graphics), an upright one as a
        // section's (GitHub issue #244: the box's level face took the section's hatch); a part cut by both, each face its own.
        var grouped = SectionCaps.MakeGrouped(solids, planes, n => Math.Abs(n.Z) >= LevelCap ? 1 : 0, seamKeys, lift);
        var cuts = new List<(int Owner, int Group, TriMesh Mesh, List<CapFace> Faces)>();
        for (var k = 0; k < grouped.Length; k++)
            foreach (var (g, mesh, fs) in grouped[k])
                if (mesh.Indices.Length > 0) cuts.Add((k, g, mesh, fs));
        var patterns = DraftingResources.Patterns(_store);
        var standard = MaterialStandards.Of(_store);
        // The types' layers' own graphics (decision 758), when any gives them: each element's layers read once.
        var layerLooks = LayerGraphics.Any(_store) ? new Dictionary<string, IReadOnlyList<LayerBand>?>() : null;
        var looks = new ResolvedMaterial?[cuts.Count];
        for (var c = 0; c < cuts.Count; c++)
        {
            var (id, _, gp) = owners[cuts[c].Owner];
            var kind = cuts[c].Group == 1 ? "plan" : "section";
            // At the drawing's scale, its step by scale (decision 680).
            var cutMaterial = gp.Material == null ? null : _store.Get(gp.Material);
            var look = MaterialGraphics.Resolve(cutMaterial, kind, gp.Material != null && cutMaterial == null && !GlobalId.IsValid(gp.Material) ? gp.Material : null, scale: scale, standard: standard,
                textureColour: Materials.FillTextureColour(_store, cutMaterial));
            if (layerLooks != null && gp.Material != null)
            {
                if (!layerLooks.TryGetValue(id, out var own)) layerLooks[id] = own = LayerSets.DrawnBandsOf(_store, id);
                look = LayerGraphics.Over(look, LayerGraphics.Of(own, gp.Key, gp.Material), scale)!;
            }
            looks[c] = look;
        }
        // The batts of caps on one plane laid together, so one material's batt turns the corners its caps share (as the drawings').
        var batts = CapBatts([.. cuts.Select(c => c.Faces)], looks, [.. cuts.Select(c => owners[c.Owner].Id)], [.. cuts.Select(c => seamKeys[c.Owner])], patterns, scale);
        for (var c = 0; c < cuts.Count; c++)
        {
            var (id, part, gp) = owners[cuts[c].Owner];
            var m = cuts[c].Mesh;
            var (fill, hatch) = CapHatch(cuts[c].Faces, looks[c]!, patterns, scale, batts, c);
            PartsOf(id).Add(new CapPart(part, gp.Color, gp.Material, m.Positions, m.Normals, m.Indices, m.Edges, fill, hatch));
        }
        return result;
    }

    /// <summary>
    /// A cap drawn as a sheet draws the cut: its fill (white without one; a solid pattern fills it) and its
    /// hatch's segments on its faces, lifted a little off them towards the viewer. The hatch lies in axes of the
    /// face's plane through the world's origin, so neighbouring caps on one plane hatch as one; on an upright
    /// plane its X runs level, its Y up, as the section's drawing has them.
    /// </summary>
    static (string Fill, float[] Hatch) CapHatch(List<CapFace> faces, Lapin.Drawing.ResolvedMaterial look, IReadOnlyList<Lapin.Drawing.Hatch.HatchPattern> patterns, double scale,
        Dictionary<(int Cap, int Face), List<Lapin.Drawing.Hatch.HatchSegment>> batts, int cap)
    {
        var fill = look.Fill ?? "#ffffff";
        var pattern = look.Hatch is { } h ? Lapin.Drawing.Hatch.HatchLibrary.Find(h, patterns) : null;
        var hatch = new List<float>();
        if (pattern == null) return (fill, []);
        // A solid pattern fills the cap as the drawings fill the cut (forum topic 88): its fill colour, else ink (SolidFill).
        if (pattern.Solid) return (SolidFill.Of(look, look.Fill), []);
        for (var fi = 0; fi < faces.Count; fi++)
        {
            var f = faces[fi];
            var n = f.Normal;
            var u = Math.Abs(n.Z) < 0.9 ? Vec3.Cross(n, Vec3.UnitZ).Normalized() : new Vec3(1, 0, 0);
            var v = Math.Abs(n.Z) < 0.9 ? Vec3.Cross(u, n).Normalized() : Vec3.Cross(n, u).Normalized();
            var d = Vec3.Dot(f.Origin, n) + 0.0002;
            var loops = f.Loops.Select(l => (IReadOnlyList<Vec2>)l.Select(p => { var w = f.At(p); return new Vec2(Vec3.Dot(w, u), Vec3.Dot(w, v)); }).ToList()).ToList();
            // Along the layer on a level cut (a wall's courses follow the wall, however it is turned), and wherever the
            // material asks for it; else level, as the section's drawing has it.
            var (angle, origin) = Math.Abs(n.Z) >= 0.9 || look.HatchAlign == Lapin.Drawing.HatchAlign.Layer ? AlongLayer(loops) : (0.0, (Vec2?)null);
            var segs = Lapin.Drawing.Hatch.BattHatch.Is(pattern)
                ? batts.GetValueOrDefault((cap, fi)) ?? []
                // Paper or real size (decision 679); a real-size pattern too dense at this scale is not drawn.
                : Lapin.Drawing.Hatch.HatchScale.Lay(pattern, scale, look.HatchScale, angle + look.HatchAngle, origin, 20_000, look.HatchUnits) is { } laid
                    ? Lapin.Drawing.Hatch.HatchFill.Segments(loops, pattern, laid).Segments : [];
            foreach (var s in segs)
                foreach (var p in new[] { s.A, s.B })
                {
                    var w = u * p.X + v * p.Y + n * d;
                    hatch.Add((float)w.X); hatch.Add((float)w.Y); hatch.Add((float)w.Z);
                }
        }
        return (fill, [.. hatch]);
    }

    /// <summary>
    /// The batts of the caps' faces that take one, by cap and face, in the face's plane axes (as <see cref="CapHatch"/> lays
    /// them): the faces on one plane of one material laid together, two caps of two elements going on into one another, so
    /// the chain turns the corners they share (<see cref="Lapin.Drawing.Hatch.BattHatch"/>), as the drawings do.
    /// </summary>
    static Dictionary<(int Cap, int Face), List<Lapin.Drawing.Hatch.HatchSegment>> CapBatts(List<CapFace>[] faces, ResolvedMaterial?[] looks, List<string> owners,
        List<string?> keys, IReadOnlyList<Lapin.Drawing.Hatch.HatchPattern> patterns, double scale)
    {
        var o = new Dictionary<(int, int), List<Lapin.Drawing.Hatch.HatchSegment>>();
        var items = new List<(int Cap, int Face, object Group, List<IReadOnlyList<Vec2>> Loops, double Scale, bool Flip)>();
        for (var k = 0; k < looks.Length; k++)
        {
            if (looks[k] is not { Hatch: { } h } look || !Lapin.Drawing.Hatch.BattHatch.Is(Lapin.Drawing.Hatch.HatchLibrary.Find(h, patterns))) continue;
            var flip = Lapin.Drawing.Hatch.BattHatch.FlipsAt(look.HatchAngle);
            for (var fi = 0; fi < faces[k].Count; fi++)
            {
                var f = faces[k][fi];
                var n = f.Normal;
                var u = Math.Abs(n.Z) < 0.9 ? Vec3.Cross(n, Vec3.UnitZ).Normalized() : new Vec3(1, 0, 0);
                var v = Math.Abs(n.Z) < 0.9 ? Vec3.Cross(u, n).Normalized() : Vec3.Cross(n, u).Normalized();
                var loops = f.Loops.Select(l => (IReadOnlyList<Vec2>)l.Select(p => { var w = f.At(p); return new Vec2(Vec3.Dot(w, u), Vec3.Dot(w, v)); }).ToList()).ToList();
                // One plane (its normal and offset, to a tenth of a millimetre), one material, one hatch scale and flip.
                var group = (Math.Round(n.X, 4), Math.Round(n.Y, 4), Math.Round(n.Z, 4), Math.Round(Vec3.Dot(f.Origin, n), 4), keys[k] ?? "\u0000" + k, look.HatchScale, flip);
                items.Add((k, fi, group, loops, look.HatchScale, flip));
            }
        }
        foreach (var g in items.GroupBy(x => x.Group))
        {
            var list = g.ToList();
            var laid = Lapin.Drawing.Hatch.BattHatch.Segments(list.Select(x => new Lapin.Drawing.Hatch.BattHatch.BattBand(x.Loops, null, x.Scale, x.Flip)).ToList(), MinBattBandMm * scale / 1000, 20_000,
                (a, b) => owners[list[a].Cap] != owners[list[b].Cap]);
            for (var i = 0; i < list.Count; i++) o[(list[i].Cap, list[i].Face)] = laid[i];
        }
        return o;
    }

    /// <summary>
    /// A cap's layer direction, as the 2D drawings' "layer" alignment reads a band (<c>MaterialHatch.Aligned</c>):
    /// the longest edge of its largest loop, by direction not sense (degrees), the hatch starting at that edge's start.
    /// </summary>
    static (double Angle, Vec2? Origin) AlongLayer(List<IReadOnlyList<Vec2>> loops)
    {
        IReadOnlyList<Vec2>? outer = null;
        var area = -1.0;
        foreach (var l in loops) { var a = Math.Abs(Polygon2.SignedArea(l)); if (a > area) { area = a; outer = l; } }
        if (outer is not { Count: >= 2 }) return (0, null);
        var best = 0; var bestLen = -1.0;
        for (var i = 0; i < outer.Count; i++)
        {
            var len = (outer[(i + 1) % outer.Count] - outer[i]).Length;
            if (len > bestLen) { bestLen = len; best = i; }
        }
        var d = outer[(best + 1) % outer.Count] - outer[best];
        var along = Math.Atan2(d.Y, d.X) * 180 / Math.PI;
        if (along > 90 + 1e-9 || along <= -90 + 1e-9) along += along > 0 ? -180 : 180;
        return (along, outer[best]);
    }

    // ------------------------------------------------------------ diffs

    public Diff Snapshot()
    {
        ForgetAll();
        // The fonts the project keeps (decision 1860), before anything measures a text.
        ProjectFonts.Sync(_store);
        var todo = _store.Entities.Where(e => ProducerOf(e) != null).ToList();
        var built = BuildMany(todo);
        var ids = new List<string>();
        for (var i = 0; i < todo.Count; i++) if (built[i] is { Item: not null }) ids.Add(todo[i].Id);
        // Every element built first: each one's edges are trimmed against its neighbours.
        var grid = new BoxGrid(_built);
        var render = EmitMany(ids, grid, whole: true);
        _meshesSent.Clear();
        MaintainMemory();
        var meshes = MeshesFor(render);
        PartMeshesGone(render, [], reset: true);
        return new Diff(++_version, true,
            _store.Entities.Select(Dto).ToList(), [], [], [],
            render, [], State(),
            _store.Relations.Select(Dto).ToList(), [], meshes, []);
    }

    /// <summary>
    /// The model's entities and relationships as a snapshot gives them, without building anything (<c>doc.nodes</c>): what a script
    /// reads the model by (lapinbim's <c>lapin.model</c>), which before asked for a whole snapshot, every element built again and
    /// its render made, each time the model had changed (docs/plan-boolean-cache.md).
    /// </summary>
    public Diff Nodes() =>
        new(_version, true, _store.Entities.Select(Dto).ToList(), [], [], [], [], [], State(), _store.Relations.Select(Dto).ToList(), [], [], []);

    /// <summary>A diff in parts of at most <paramref name="max"/> nodes, render items and relationships each and <see cref="PartBytes"/> of meshes and render.</summary>
    public IReadOnlyList<Diff> Parts(Diff d, int max) => Parts(d, max, PartBytes);

    /// <summary>
    /// The most bytes of meshes and render one part of a diff carries (decision 3472): a frame's offsets are 32-bit and the window
    /// takes each frame whole, so a bridge's 14,000 bars (3 GB of render while every copy was sent whole) failed as one frame.
    /// </summary>
    public const long PartBytes = 64L << 20;

    /// <summary>
    /// A diff in parts of at most <paramref name="max"/> nodes, render items and relationships each (a million references imported
    /// at once) and about <paramref name="bytes"/> bytes of meshes and render (<see cref="WireBytes(RenderItem)"/>), so no frame
    /// outgrows what one message carries. The first part keeps the reset and the removals; the meshes go first, before any render
    /// item (one may use any of them); each part after the first has a version of its own, in order, so the interface applies them
    /// one after the other as ordinary diffs. An item or a mesh larger than <paramref name="bytes"/> goes in a part alone.
    /// </summary>
    public IReadOnlyList<Diff> Parts(Diff d, int max, long bytes)
    {
        if (max <= 0) max = int.MaxValue;
        if (bytes <= 0) bytes = long.MaxValue;
        var meshes = d.Meshes ?? [];
        var n = Math.Max(d.Nodes.Count, Math.Max(d.Render.Count, d.Relations.Count));
        if (n <= max && meshes.Sum(WireBytes) + d.Render.Sum(WireBytes) <= bytes) return [d];
        var o = new List<Diff>();
        int ni = 0, ri = 0, li = 0, mi = 0;
        while (o.Count == 0 || ni < d.Nodes.Count || ri < d.Render.Count || li < d.Relations.Count || mi < meshes.Count)
        {
            var first = o.Count == 0;
            long used = 0;
            var ms = new List<SharedMesh>();
            while (mi < meshes.Count && (ms.Count == 0 || used + WireBytes(meshes[mi]) <= bytes)) { used += WireBytes(meshes[mi]); ms.Add(meshes[mi++]); }
            var nodes = d.Nodes.Skip(ni).Take(max).ToList();
            ni += nodes.Count;
            // The render once every mesh is out, in the room the meshes left (the first item of a part without meshes whatever its size).
            var render = new List<RenderItem>();
            if (mi == meshes.Count)
                while (ri < d.Render.Count && render.Count < max && ((ms.Count == 0 && render.Count == 0) || used + WireBytes(d.Render[ri]) <= bytes)) { used += WireBytes(d.Render[ri]); render.Add(d.Render[ri++]); }
            var relations = d.Relations.Skip(li).Take(max).ToList();
            li += relations.Count;
            o.Add(new Diff(first ? d.Version : ++_version, first && d.Reset, nodes, first ? d.RemovedNodes : [], first ? d.Edges : [], first ? d.RemovedEdges : [],
                render, first ? d.RenderRemoved : [], d.State, relations, first ? d.RemovedRelations : [], ms, first ? d.MeshesRemoved : []));
        }
        return o;
    }

    /// <summary>About how many bytes a render item takes in a frame: its arrays as they are, its plan points and snaps as JSON numbers.</summary>
    public static long WireBytes(RenderItem r)
    {
        long b = 256 + (r.Positions.Length + r.Normals.Length + r.Indices.Length + r.Edges.Length + (r.Lines?.Length ?? 0)) * 4L + r.Snaps.Length * 24L;
        foreach (var i in r.Plan) b += 96 + i.Points.Length * 24L + (i.Text?.Length ?? 0) * 2L;
        foreach (var x in r.Diagnostics) b += 16 + x.Length * 2L;
        if (r.Instance is { } inst) { b += 128; foreach (var e in inst.Edges ?? []) b += (e?.Length ?? 0) * 4L; }
        foreach (var p in r.Parts ?? []) b += WireBytes(p);
        return b;
    }

    /// <summary>About how many bytes a mesh takes in a frame.</summary>
    public static long WireBytes(SharedMesh m) => 128 + m.Parts.Sum(WireBytes);

    static long WireBytes(RenderPart p)
    {
        long b = 256 + (p.Positions.Length + p.Normals.Length + p.Indices.Length + p.Edges.Length + (p.Soft?.Length ?? 0)) * 4L;
        foreach (var l in p.Lods ?? []) b += 64 + (l.Positions.Length + l.Normals.Length + l.Indices.Length + l.Edges.Length) * 4L;
        return b;
    }

    Diff Empty() => new(++_version, false, [], [], [], [], [], [], State(), [], []);

    /// <summary>
    /// The diff of an edit that is in the history and the journal already. Should
    /// it fail (an engine bug past what <see cref="Build"/> contains), the whole
    /// project goes instead: the interface is never left behind the model.
    /// </summary>
    Diff DiffAfter(Transaction t)
    {
        try { return DiffOf(t); }
        catch (Exception ex)
        {
            Console.Error.WriteLine($"[engine] The diff of „{t.Label}” failed; the whole project is sent instead: {ex}");
            return Snapshot();
        }
    }

    /// <summary>
    /// What an edit's changes touched, as the builds' reads name it (an entity's attributes, its relationships, its class, where it
    /// was and is along an axis, its host, its cut priority, its layers' reach): the elements that read any of it are built again
    /// (<see cref="ReadersOf"/>). A command previewed for its impact asks the same (<see cref="PreviewImpact"/>).
    /// </summary>
    static HashSet<string> TouchedKeys(IEnumerable<Change<Entity>> entities, IEnumerable<Change<Relation>> relations)
    {
        // An entity's attributes, its relationships (whom a relationship change concerns), its class.
        var touched = entities.Select(c => c.Id)
            .Concat(relations.Select(c => c.Id))
            .Concat(relations.SelectMany(Transaction.Concerned).Select(TrackingView.RelationsKey))
            .ToHashSet();
        foreach (var c in entities)
        {
            if (c.Before != null) touched.Add(TrackingView.ClassKey(c.Before.Class));
            if (c.After != null) touched.Add(TrackingView.ClassKey(c.After.Class));
            // Where an element along an axis was and is, when it moved (PlaceCells: not for a name changed): what reads round it is built again.
            if (PlaceCells.Moved(c.Before, c.After))
            {
                if (c.Before != null) touched.UnionWith(PlaceCells.Of(c.Before));
                if (c.After != null) touched.UnionWith(PlaceCells.Of(c.After));
            }
            // Whom it was and is hosted on (a device's wall): that host's build reads its hosted elements (ModelStore.HostedKey).
            if (c.Before?.Str(ModelStore.HostAttr) is { } wasOn) touched.Add(ModelStore.HostedKey(wasOn));
            if (c.After?.Str(ModelStore.HostAttr) is { } isOn) touched.Add(ModelStore.HostedKey(isOn));
            // An element's own cut priority: what lower classes it may now cut (or no longer cuts).
            var (was, now) = (c.Before?.NumOrNull("cutPriority"), c.After?.NumOrNull("cutPriority"));
            if (was != now || c.Before?.Str("exportAs") != c.After?.Str("exportAs"))
            {
                if (c.Before != null) touched.Add(TrackingView.CutKey(c.Before.Class));
                if (c.After != null) touched.Add(TrackingView.CutKey(c.After.Class));
            }
            // An element's layers reaching past its edges (forum topic 89): what they may now cut, or no longer cut.
            if (LayerExtentReads.Changed(c.Before, c.After))
            {
                // A type's are its elements' defaults (stage 4).
                foreach (var cls in new[] { c.Before?.Class, c.After?.Class }.OfType<string>().Distinct())
                    touched.Add(LayerExtentReads.ReadKey(LayerExtentReads.ElementClassOf(cls) ?? cls));
            }
        }
        return touched;
    }

    Diff DiffOf(Transaction t)
    {
        if (t.Entities.Any(c => (c.Before ?? c.After)?.Class == ProjectFonts.Class)) ProjectFonts.Sync(_store);
        var touched = TouchedKeys(t.Entities, t.Relations);
        touched.Add("class:*");

        // An entity's node changes with it, and with the relationships that place it (its parent, its storey).
        var nodeIds = t.Entities.Select(c => c.Id)
            .Concat(t.Relations.SelectMany(Transaction.Concerned).Where(id => _store.GetRelation(id) == null))
            .Concat(PropsConcerning(t))
            .Distinct().ToList();
        var nodes = nodeIds.Select(_store.Get).OfType<Entity>().Select(Dto).ToList();
        var removedNodes = t.Entities.Where(c => _store.Get(c.Id) == null).Select(c => c.Id).ToList();
        var relations = t.Relations.Select(c => _store.GetRelation(c.Id)).OfType<Relation>().Select(Dto).ToList();
        var removedRelations = t.Relations.Where(c => _store.GetRelation(c.Id) == null).Select(c => c.Id).ToList();

        // Rebuild what read anything the edit touched, and the elements the edit left in the model (new ones; an undone deletion brings one back).
        // An adjustment's diff: what it forgot the builds of as well (they read the step it did again, and are no longer its readers).
        var rebuild = touched.SelectMany(ReadersOf)
            .Concat(t.Entities.Where(c => _store.Get(c.Id) is { } now && ProducerOf(now) != null).Select(c => c.Id))
            .Concat(_forgotten?.Keys ?? Enumerable.Empty<string>())
            .Distinct().ToList();
        var renderRemoved = new List<string>();
        var emit = new List<string>();
        // Where the rebuilt elements were and are: the neighbours there get their seams again, or lose them.
        var boxes = new List<(Vec3 Min, Vec3 Max)>();
        // What cuts provision openings (MEP runs, decision 296): the cells of where it was and is, whose hosts are built again after it.
        var cells = new HashSet<string>();
        // The level bands of the same elements (NearReads.Levels): read by what looks at a class across a height (a storey's free space).
        var levels = new HashSet<string>();
        var runBoxes = new List<(Vec3 Min, Vec3 Max)>();
        // A class's members read whole (an element's cutters, decision 4495): their keys, and the boxes where those built again were and are.
        var memberKeys = new HashSet<string>();
        var memberBoxes = new List<(Vec3 Min, Vec3 Max)>();
        var anyCell = false;
        Dictionary<string, string>? goneClass = null;
        HashSet<string>? raisedInEdit = null;
        string? ClassOf(string id) => _store.Get(id)?.Class
            ?? (goneClass ??= t.Entities.Where(c => c.Before != null).GroupBy(c => c.Id).ToDictionary(g => g.Key, g => g.First().Before!.Class)).GetValueOrDefault(id);
        void Rebuild(IReadOnlyList<string> ids)
        {
            var hadItems = new HashSet<string>();
            var was = new Dictionary<string, (Vec3 Min, Vec3 Max)?>();
            foreach (var id in ids)
            {
                if (!_built.TryGetValue(id, out var old)) _forgotten?.TryGetValue(id, out old);
                if (old is { HadItem: true }) hadItems.Add(id);
                if (old?.Bounds is { } box) boxes.Add(box);
                was[id] = old?.Bounds;
                // Kept a while: an undo puts back what it read, and the element is as it was.
                if (old != null) KeepBuild(id, old);
                Forget(id);
            }
            // Built on every core, then taken in the order they came.
            var live = ids.Select(_store.Get).OfType<Entity>().ToList();
            var made = BuildMany(live);
            var byId = new Dictionary<string, Built?>();
            for (var i = 0; i < live.Count; i++) byId[live[i].Id] = made[i];
            foreach (var id in ids)
            {
                var built = byId.GetValueOrDefault(id);
                Touch(built?.Storey);
                if (built is { Item: not null })
                {
                    emit.Add(id);
                    if (built.Bounds is { } now) boxes.Add(now);
                }
                else if (hadItems.Contains(id)) renderRemoved.Add(id);
                var cls = ClassOf(id);
                if (cls == null) continue;
                // What reads this class only near it (NearReads, the same second round as a run's hosts), or its members whole (an element's
                // cutters, decision 4495): those its boxes reach, the same round.
                var members = HasReaders(NearReads.Members(cls));
                // The readers of only those ranked by their own priority or class: one of those, before or after.
                var raised = HasReaders(NearReads.RaisedMembers(cls)) && (RaisedEntity(_store.Get(id)) || (raisedInEdit ??= [.. t.Entities.Where(c => RaisedEntity(c.Before) || RaisedEntity(c.After)).Select(c => c.Id)]).Contains(id));
                var near = HasReaders(NearReads.Any(cls));
                // What reads this class across a height (a storey's free space, NearReads.AtLevel): its level bands, the same round.
                var level = HasReaders(NearReads.AnyLevel(cls));
                var cuts = _catalog.CutsByProvisions(cls);
                if (!near && !members && !raised && !level && !cuts) continue;
                var (before, after) = (was.GetValueOrDefault(id), built?.Bounds);
                if (before == null && after == null)
                {
                    if (cuts) cells.Add(Coordination.ProvisionCells.Any);
                    if (near) cells.Add(NearReads.Any(cls));
                    if (members) memberKeys.Add(NearReads.Members(cls));
                    if (raised) memberKeys.Add(NearReads.RaisedMembers(cls));
                    if (level) levels.Add(NearReads.AnyLevel(cls));
                    anyCell = true;
                }
                foreach (var b in new[] { before, after }.OfType<(Vec3 Min, Vec3 Max)>())
                {
                    if (cuts) cells.UnionWith(Coordination.ProvisionCells.Of(b));
                    if (near) cells.UnionWith(NearReads.Cells(cls, b));
                    if (members) memberKeys.Add(NearReads.Members(cls));
                    if (raised) memberKeys.Add(NearReads.RaisedMembers(cls));
                    if (members || raised) memberBoxes.Add(b);
                    // An element's level bands only when its box moved: one built again as it stood (a wall beside one moved, on
                    // every storey above it) crosses the same levels, and a reader that took it read it, and what made it, itself.
                    if (level && before != after) levels.UnionWith(NearReads.Levels(cls, b));
                    if (cuts || near) runBoxes.Add(b);
                }
            }
        }
        Rebuild(rebuild);
        // The hosts round the runs rebuilt (where they were and are), built again with their provision openings; only those.
        if (cells.Count > 0 || levels.Count > 0 || memberKeys.Count > 0)
        {
            var done = rebuild.ToHashSet();
            // The cells find them; their boxes say which the run reaches (a host beside it in the same cell is left alone).
            const double reach = Coordination.ProvisionCells.Margin;
            bool Reached(string id) => anyCell || !_built.TryGetValue(id, out var b) || b.Bounds is not { } hb
                || runBoxes.Any(rb => Overlaps(hb, (rb.Min - new Vec3(reach, reach, reach), rb.Max + new Vec3(reach, reach, reach))));
            // A class's members read whole: the readers whose boxes they meet (a cutter cuts only what it overlaps; one that did cut a
            // reader is among its reads by id, so it was built again with the first round).
            bool Met(string id) => anyCell || !_built.TryGetValue(id, out var b) || b.Bounds is not { } hb || memberBoxes.Any(mb => Overlaps(hb, mb));
            var hosts = cells.SelectMany(ReadersOf).Where(id => !done.Contains(id)).Distinct().Where(Reached)
                .Concat(memberKeys.SelectMany(ReadersOf).Where(id => !done.Contains(id)).Distinct().Where(Met))
                // A level's readers whatever their boxes: a wall that comes to close round a room's point may lie away from the room's last outline.
                .Concat(levels.SelectMany(ReadersOf).Where(id => !done.Contains(id))).Distinct().ToList();
            if (hosts.Count > 0) { Rebuild(hosts); rebuild = [.. rebuild, .. hosts]; }
        }
        var grid = new BoxGrid(_built);
        emit.AddRange(Neighbours(grid, boxes, rebuild.ToHashSet()).Where(id => Seamed(_store.Get(id))));
        var render = EmitMany(emit, grid);
        MaintainMemory();
        // A shared body gone: its mesh too (its instances went with it, or were rebuilt without it).
        var meshesRemoved = new List<string>();
        foreach (var c in t.Entities)
            // (Before, or After for an undone add: undoing an import diffs the import, whose bodies were added.)
            if ((c.Before ?? c.After)?.Class == StoredBodies.SharedClass && _store.Get(c.Id) == null && _meshes.TryRemove(c.Id, out _)) { _meshesSent.Remove(c.Id); _meshLocks.TryRemove(c.Id, out _); meshesRemoved.Add(c.Id); }
        var meshes = MeshesFor(render);
        // The parts' meshes no element draws any more (decision 3472), out of the interface too.
        meshesRemoved.AddRange(PartMeshesGone(render, renderRemoved));
        return new Diff(++_version, false, nodes, removedNodes, [], [], render, renderRemoved, State(), relations, removedRelations, meshes, meshesRemoved);
    }

    /// <summary>An element ranked by its own priority or the class it is written as (what a reader of a class ranked under it looks at).</summary>
    static bool RaisedEntity(Entity? e) => e != null && (e.Attrs.ContainsKey("cutPriority") || e.Attrs.ContainsKey("exportAs"));

    DocState State() => new(_history.CanUndo, _history.CanRedo, _history.UndoLabel, _history.RedoLabel, _history.Dirty, Path, _store.EntityCount, _store.RelationCount, AdjustFor(History.Me));

    NodeDto Dto(Entity e)
    {
        var props = e.CloneAttrs();
        // A stored body's triangles travel as its render; as props they were the biggest part of an imported model's diff.
        props.Remove(StoredBodies.Key);
        props.Remove(StoredBodies.SolidBodyKey);
        // A reference's uncut body and its file's openings, kept for the IFC export alone.
        foreach (var k in StoredBodies.ExportOnly) props.Remove(k);
        // An instance's mesh and placement travel as its render's (RenderItem.Instance).
        props.Remove(StoredBodies.BodyOf);
        props.Remove(StoredBodies.XfKey);
        // What the file said of a foreign element, kept for the export only.
        props.Remove(IfcSource.Key);
        // A font file the project keeps (decision 1860): asked for by the interface when it draws texts in it (fonts.data).
        if (e.Class == ProjectFonts.Class) props.Remove("data");
        // A remark's snapshots (a PNG each) are asked for when shown.
        Cde.Remarks.Remarks.Strip(e, props);
        if (e.PredefinedType != null) props["predefinedType"] = e.PredefinedType;
        // A body an external program made (docs/plan-external-geometry.md): the window says so in Properties.
        if (ExternalBodies.IsOwned(e))
        {
            props["scriptOwned"] = true;
            // Its parts' own materials (element.createBody's parts[].material), which Properties lists beside its element's.
            if (ExternalBodies.PartMaterials(_store, e) is { Count: > 0 } pm) props["partMaterials"] = new JsonArray([.. pm.Select(x => (JsonNode)x)]);
        }
        foreach (var extra in _catalog.All<INodeProps>())
            try { extra.Add(e, _store, props); } catch (Exception) { /* derived only: the node goes without it */ }
        var owner = _catalog.OwnerOf(e.Class);
        var storey = e.Class == IfcClass.BuildingStorey ? null : Spatial.ShownOn(_store, e)?.Id;
        return new NodeDto(e.Id, e.Class, e.Name, Spatial.ParentOf(_store, e.Id)?.Id, 0, 0, props, owner != null || StoredBodies.Has(e), owner, storey);
    }

    static RelationDto Dto(Relation r) => new(r.Id, r.Class, r.Relating, r.Related);

    /// <summary>The entities whose derived props read one the edit changed (<see cref="INodeProps.Concerning"/>): their nodes go again too.</summary>
    IEnumerable<string> PropsConcerning(Transaction t)
    {
        var props = _catalog.All<INodeProps>().ToList();
        foreach (var c in t.Entities)
            foreach (var e in new[] { c.Before, c.After }.OfType<Entity>())
                foreach (var p in props)
                {
                    IEnumerable<string> ids;
                    try { ids = p.Concerning(e).ToList(); } catch (Exception) { continue; }
                    foreach (var id in ids) yield return id;
                }
    }

    // ------------------------------------------------------------ geometry

    /// <summary>What builds an entity's geometry: a body that came with it (a reference from IFC), else its class's producer.</summary>
    GeometryProducer? ProducerOf(Entity e) => StoredBodies.Has(e) ? StoredBodies.ViewGeometry : _catalog.Geometry(e.Class);

    Built? Build(Entity e) => Compute(e) is { } b ? Register(e, b) : null;

    /// <summary>Below this many, elements are built one after the other: a thread's start costs more than a small edit's builds.</summary>
    const int ParallelFrom = 16;

    /// <summary>Every element built on one core (for tests, and to rule the cores out when something looks wrong).</summary>
    public bool OneCore { get; set; }

    /// <summary>
    /// Elements built on every core (<see cref="Compute"/>: each reads the model through a view of its own,
    /// and nothing edits it meanwhile), then registered in their order. Null where an element has no producer.
    /// </summary>
    Built?[] BuildMany(IReadOnlyList<Entity> es)
    {
        var o = new Built?[es.Count];
        var done = 0;
        var step = Math.Max(1, es.Count / 100);
        void Did() { var n = Interlocked.Increment(ref done); if (Progress != null && es.Count >= ParallelFrom && (n == es.Count || n % step == 0)) Progress("Building the model", n, es.Count); }
        if (OneCore || es.Count < ParallelFrom) for (var i = 0; i < es.Count; i++) { o[i] = Compute(es[i]); Did(); }
        else Parallel.For(0, es.Count, i => { o[i] = Compute(es[i]); Did(); });
        _catalog.ForgetCutters();
        for (var i = 0; i < es.Count; i++) if (o[i] is { } b) o[i] = Register(es[i], b);
        return o;
    }

    /// <summary>The render items of <paramref name="ids"/> with their seams, on every core (each element's against its neighbours, read only), in order.</summary>
    List<RenderItem> EmitMany(IReadOnlyList<string> ids, BoxGrid grid, bool whole = false)
    {
        // The seams look at the neighbours' geometry: any that was let go is built again first (on this thread, before the cores share the rest).
        RehydrateAround(ids, grid);
        var o = new RenderItem?[ids.Count];
        if (OneCore || ids.Count < ParallelFrom) { var keys = new Dictionary<string, string?>(); for (var i = 0; i < ids.Count; i++) o[i] = Emitted(ids[i], keys, grid); }
        else Parallel.For(0, ids.Count, () => new Dictionary<string, string?>(), (i, _, keys) => { o[i] = Emitted(ids[i], keys, grid); return keys; }, _ => { });
        TrimSeamPlanes(whole);
        return [.. o.OfType<RenderItem>()];
    }

    /// <summary>The session's caches take a built element: what it read, so an edit there builds it again.</summary>
    Built Register(Entity e, Built built)
    {
        Forget(e.Id);
        TookBuild(e.Id, built);
        _built[e.Id] = built;
        _liveBytes += built.Bytes;
        foreach (var id in built.Reads) (_readers.TryGetValue(id, out var set) ? set : _readers[id] = []).Add(e.Id);
        foreach (var g in built.Groups)
        {
            if (!_groupMembers.TryGetValue(g, out var members))
            {
                _groupMembers[g] = members = [];
                foreach (var key in g.Keys) (_groupsOf.TryGetValue(key, out var gs) ? gs : _groupsOf[key] = new(ReferenceEqualityComparer.Instance)).Add(g);
            }
            members.Add(e.Id);
        }
        return built;
    }

    /// <summary>An element's geometry, filters and render, without touching the session's caches (the shared meshes' aside, under their lock): safe on any thread while nothing edits the model.</summary>
    Built? Compute(Entity e)
    {
        var producer = ProducerOf(e);
        if (producer == null) return null;
        // Built before, and everything it read is as it was (an undo, a redo): the same build.
        if (_undoing && _earlierOf.Count > 0 && Remembered(e) is { } again) return again;
        Interlocked.Increment(ref _buildsMade);
        var view = new TrackingView(_store);
        view.Read.Add(e.Id);
        ElementGeometry? g;
        RenderItem? item = null;
        List<string> problems = [];
        try
        {
            g = producer(e, view, _catalog);
            var made = g?.Parts;
            if (g != null) foreach (var f in _catalog.All<IGeometryFilter>()) g = f.Apply(e, g, view, _catalog) ?? g;
            // A filter that changed the parts (a boolean, a sweep added) leaves them no longer the shared body's.
            if (g?.Instance != null && !ReferenceEquals(g.Parts, made)) g = g with { Instance = null };
            if (g != null) item = Render(e, g, problems, view);
        }
        catch (Exception ex)
        {
            // A refusal the module meant, or a bug in it (or a solid the tessellator cannot
            // read): the element is shown with its problem, and never takes the diff down with it.
            g = null;
            problems.Add(ex is ModelException or InvalidOperationException or ArgumentException ? ex.Message : $"{ex.GetType().Name}: {ex.Message}");
            item = Render(e, null, problems, view);
        }
        // A shared body's instance is never kept or let go (its mesh is the session's); a copy drawn as an element (decision 2406)
        // is: its parts are its own, and its mesh is made again from the same body when it is built again.
        var pinned = g?.Instance is { Element: false };
        ReadGroup[] groups = view.Groups is { Count: > 0 } vg ? [.. vg] : [];
        return new Built(g, view.Read, item, BoundsOf(g))
        {
            Groups = groups,
            HasGeometry = g != null, HadItem = item != null, Fine = g?.FineShape ?? false, Maquette = g?.VegetationShape ?? false, Storey = item?.StoreyId, Pinned = pinned, EntityVersion = e.Version,
            Bytes = Estimate(g, item, view.Read),
            Stamp = KeepsEarlier && !pinned ? StampOf(view.Read, groups) : null,
        };
    }

    static (Vec3 Min, Vec3 Max)? BoundsOf(ElementGeometry? g)
    {
        (Vec3 Min, Vec3 Max)? box = null;
        foreach (var p in g?.Parts ?? [])
        {
            if (p.Bounds() is not { } b) continue;
            box = box is { } o
                ? (new Vec3(Math.Min(o.Min.X, b.Min.X), Math.Min(o.Min.Y, b.Min.Y), Math.Min(o.Min.Z, b.Min.Z)), new Vec3(Math.Max(o.Max.X, b.Max.X), Math.Max(o.Max.Y, b.Max.Y), Math.Max(o.Max.Z, b.Max.Z)))
                : b;
        }
        return box;
    }

    static bool Overlaps((Vec3 Min, Vec3 Max) a, (Vec3 Min, Vec3 Max) b, double tol = 1e-3) =>
        a.Min.X <= b.Max.X + tol && b.Min.X <= a.Max.X + tol && a.Min.Y <= b.Max.Y + tol && b.Min.Y <= a.Max.Y + tol && a.Min.Z <= b.Max.Z + tol && b.Min.Z <= a.Max.Z + tol;

    /// <summary>The built elements whose box touches one of <paramref name="boxes"/>, other than <paramref name="except"/>.</summary>
    static IEnumerable<string> Neighbours(BoxGrid grid, IReadOnlyList<(Vec3 Min, Vec3 Max)> boxes, ICollection<string> except) =>
        grid.Near(boxes).Where(n => n.Built.HadItem && !except.Contains(n.Id)).Select(n => n.Id);

    /// <summary>
    /// The built elements' boxes on a grid in plan, so the elements near a box are found
    /// without going through every element (each one against all was quadratic: a hundred
    /// thousand references imported at once took minutes). What it finds comes in the
    /// order of <see cref="_built"/>, as the plain search gave it.
    /// </summary>
    sealed class BoxGrid
    {
        const int MaxCells = 256;   // a box over more cells (a terrain, a site) is kept apart and always tried
        readonly List<(string Id, Built Built, (Vec3 Min, Vec3 Max) Box)> _items = [];
        readonly Dictionary<(int X, int Y), List<int>> _cells = [];
        readonly List<int> _large = [];
        readonly double _cell;

        public BoxGrid(IEnumerable<KeyValuePair<string, Built>> built)
        {
            foreach (var (id, b) in built) if (b.Bounds is { } box) _items.Add((id, b, box));
            // Twice the median element's larger side in plan: most fall in one to four cells.
            var sides = _items.Select(i => Math.Max(i.Box.Max.X - i.Box.Min.X, i.Box.Max.Y - i.Box.Min.Y)).Where(double.IsFinite).Order().ToList();
            _cell = sides.Count == 0 ? 1 : Math.Max(2 * sides[sides.Count / 2], 0.05);
            for (var k = 0; k < _items.Count; k++)
            {
                if (Range(_items[k].Box) is not { } r) { _large.Add(k); continue; }
                var (x0, y0, x1, y1) = r;
                for (var x = x0; x <= x1; x++)
                    for (var y = y0; y <= y1; y++)
                        (_cells.TryGetValue((x, y), out var l) ? l : _cells[(x, y)] = []).Add(k);
            }
        }

        /// <summary>The cells a box (with the overlap's tolerance) falls in; null when too many, or not finite.</summary>
        (int, int, int, int)? Range((Vec3 Min, Vec3 Max) b)
        {
            const double tol = 1e-3;
            double x0 = Math.Floor((b.Min.X - tol) / _cell), y0 = Math.Floor((b.Min.Y - tol) / _cell);
            double x1 = Math.Floor((b.Max.X + tol) / _cell), y1 = Math.Floor((b.Max.Y + tol) / _cell);
            if (!double.IsFinite(x0 + y0 + x1 + y1) || Math.Abs(x0) > 1e9 || Math.Abs(y0) > 1e9 || Math.Abs(x1) > 1e9 || Math.Abs(y1) > 1e9) return null;
            if ((x1 - x0 + 1) * (y1 - y0 + 1) > MaxCells) return null;
            return ((int)x0, (int)y0, (int)x1, (int)y1);
        }

        /// <summary>The elements whose box touches one of <paramref name="boxes"/>.</summary>
        public IEnumerable<(string Id, Built Built)> Near(IReadOnlyList<(Vec3 Min, Vec3 Max)> boxes)
        {
            if (boxes.Count == 0) return [];
            var found = new HashSet<int>();
            void Try(int k, (Vec3 Min, Vec3 Max) box) { if (!found.Contains(k) && Overlaps(box, _items[k].Box)) found.Add(k); }
            foreach (var box in boxes)
            {
                // A box over many cells is rare: tried against everything, as before.
                if (Range(box) is not { } r) { for (var k = 0; k < _items.Count; k++) Try(k, box); continue; }
                var (x0, y0, x1, y1) = r;
                foreach (var k in _large) Try(k, box);
                for (var x = x0; x <= x1; x++)
                    for (var y = y0; y <= y1; y++)
                        if (_cells.TryGetValue((x, y), out var l))
                            foreach (var k in l) Try(k, box);
            }
            return found.Order().Select(k => (_items[k].Id, _items[k].Built));
        }
    }

    /// <summary>
    /// An element's render item as the interface gets it: its parts' edges less
    /// the seams, where a surface goes on, in its own plane, into a neighbour's
    /// part of the same material (a wall's render over the storey above; see
    /// <see cref="Seams"/>). The same rule as the elevations' and the plan's:
    /// the elements stay apart, the material reads as one.
    /// </summary>
    /// <summary>
    /// The seams join Lapin's own elements (a render going on from one storey's wall into the next):
    /// not a reference's body, read from a file as triangles (a Revit body of millions tried every
    /// neighbour's edges against its planes: minutes), nor a part of more faces than this.
    /// </summary>
    const int SeamedUpTo = 20_000;

    /// <summary>
    /// A part's soft edges for the 3D view's silhouettes (decision 1773): none for a body read as triangles (an IFC reference's)
    /// nor for a site's long bodies and the terrain, whose soft edges would draw contour-like lines everywhere (plan §6.5).
    /// </summary>
    static float[]? SoftOf(GeometryPart p, string cls) => p.Mesh != null || Unseamed.Contains(cls) ? null : Silhouettes.Soft(p.Solid);

    static bool Seamed(Entity? e) => e != null && !StoredBodies.Has(e) && !Unseamed.Contains(e.Class) && !Unjoined.Contains(e.Class);

    /// <summary>
    /// Elements that never run on into one another, so no neighbour's faces take their edges away: bars (decision 3404). A curved
    /// deck's bars turned along their path have boxes that overlap their neighbours' far and wide, and each bar's edges were tried
    /// against every neighbour's faces (seconds per set); two bars touching are two bars. Their soft edges stay (<see cref="Unseamed"/>'s do not).
    /// </summary>
    static readonly HashSet<string> Unjoined = ["IfcReinforcingBar", "IfcTendon"];

    /// <summary>
    /// A site's long bodies: no facade to carry on across, and every element placed on them lies within their box, so each
    /// edit near one would work out a whole path's or the whole ground's seams again (over 20 s on two 1.4 km roads).
    /// </summary>
    static readonly HashSet<string> Unseamed = [IfcClass.Pavement, IfcClass.GeographicElement, IfcClass.EarthworksCut];

    RenderItem? Emitted(string id, Dictionary<string, string?> keys, BoxGrid grid)
    {
        if (!_built.TryGetValue(id, out var b) || b.Item is not { } item) return null;
        // A copy drawn as an element (decision 2406) whose edges a neighbour's faces would trim is sent with parts of its own.
        if (item.Instance is { Element: true }) return b.Geometry is { } eg && b.Bounds is { } ebox && Seamed(_store.Get(id)) ? SeamedCopy(id, item, eg, ebox, keys, grid) : item;
        return Trimmed(id, item, b, keys, grid);
    }

    /// <summary>An element's item with its edges trimmed where a neighbour of the same seam key carries its faces on (the seams).</summary>
    RenderItem Trimmed(string id, RenderItem item, Built b, Dictionary<string, string?> keys, BoxGrid grid)
    {
        if (b.Geometry is not { } g || b.Bounds is not { } box || item.Parts is not { Count: > 0 } parts || parts.Count != g.Parts.Count) return item;
        if (!Seamed(_store.Get(id))) return item;
        var cls = _store.Get(id)?.Class ?? item.Type;
        var near = SeamNeighbours(id, box, grid);
        if (near.Count == 0) return item;
        List<RenderPart>? trimmed = null;
        List<RenderJoint>? joints = null;
        for (var i = 0; i < parts.Count; i++)
        {
            if (PartSeams(g.Parts[i], cls, near, keys) is not { } seams) continue;
            var (kept, js) = seams;
            trimmed ??= [.. parts];
            trimmed[i] = parts[i] with { Edges = Seams.Flat(kept) };
            AddJoints(i, js, near, ref joints);
        }
        return trimmed == null ? item : item with { Parts = trimmed, Joints = joints };
    }

    /// <summary>The neighbours whose faces may take an element's edges away: those of the box grid near its box, built, seamed.</summary>
    List<(string Id, Built Built, string Class)> SeamNeighbours(string id, (Vec3 Min, Vec3 Max) box, BoxGrid grid)
    {
        var near = new List<(string, Built, string)>();
        foreach (var (nid, _) in grid.Near([box]))
            if (nid != id && _built.TryGetValue(nid, out var nb) && nb.Geometry != null && Seamed(_store.Get(nid))) near.Add((nid, nb, _store.Get(nid)?.Class ?? nb.Item?.Type ?? ""));
        return near;
    }

    /// <summary>
    /// A part's edges as the seams leave them and the joints they take away, each joint's owners indices into <paramref name="near"/>;
    /// null when no neighbour's part of its seam key touches it.
    /// </summary>
    (List<(Vec3 A, Vec3 B)> Kept, List<Seams.Joint> Joints)? PartSeams(GeometryPart part, string cls, List<(string Id, Built Built, string Class)> near, Dictionary<string, string?> keys)
    {
        if (part.Mesh != null || part.FaceCount > SeamedUpTo) return null;
        var key = Views.SeamKeyOf(_store, part.Material, cls, keys);
        if (key == null || part.Bounds() is not { } pbox) return null;
        // The neighbours' solids it may go on into, in order, each with its owner (its index in near).
        var solids = new List<(Solid Solid, int Owner)>();
        for (var k = 0; k < near.Count; k++)
        {
            var (_, nb, ncls) = near[k];
            foreach (var q in nb.Geometry!.Parts)
                if (q.Mesh == null && q.FaceCount <= SeamedUpTo && Views.SeamKeyOf(_store, q.Material, ncls, keys) == key && q.Bounds() is { } qbox && Overlaps(pbox, qbox))
                    solids.Add((q.Solid, k));
        }
        if (solids.Count == 0) return null;
        // Kept with the part's solid (docs/plan-boolean-cache.md) under the numbers of those solids and their owners: the same solids
        // beside it, owned alike, give the same edges and joints, as EdgesAndJoints reads nothing else. Small parts among few faces
        // (a tower's thousands of walls) are worked out each time: keeping them costs more than that.
        long faces = 0;
        foreach (var (q, _) in solids) faces += q.Faces.Length;
        long[]? ids = null;
        if (SeamMemoOn && faces * part.Solid.Faces.Length >= SeamMemoFrom)
        {
            ids = new long[solids.Count * 2];
            for (var i = 0; i < solids.Count; i++) { ids[2 * i] = SolidIds.Of(solids[i].Solid); ids[2 * i + 1] = solids[i].Owner; }
            if (_seamMemo.TryGetValue(part.Solid, out var memo) && memo.Onward.AsSpan().SequenceEqual(ids)) { Interlocked.Increment(ref _seamHits); return memo.Seams; }
        }
        var onward = new List<Seams.Plane>();
        var owner = new List<int>();
        foreach (var (q, k) in solids)
        {
            var planes = SeamPlanes(q);
            onward.AddRange(planes);
            for (var j = 0; j < planes.Count; j++) owner.Add(k);
        }
        (List<(Vec3 A, Vec3 B)> Kept, List<Seams.Joint> Joints)? made = onward.Count == 0 ? null : Seams.EdgesAndJoints(part.Solid, onward, owner);
        if (ids != null) _seamMemo.AddOrUpdate(part.Solid, new SeamMemo(ids, made));
        return made;
    }

    /// <summary>A part's joints as they travel: one <see cref="RenderJoint"/> per set of owners, its segments together.</summary>
    static void AddJoints(int part, List<Seams.Joint> js, List<(string Id, Built Built, string Class)> near, ref List<RenderJoint>? into)
    {
        if (js.Count == 0) return;
        var bySet = new Dictionary<string, (string[] By, List<(Vec3, Vec3)> Edges)>();
        foreach (var j in js)
        {
            var setKey = string.Join(',', j.By);
            if (!bySet.TryGetValue(setKey, out var e)) bySet[setKey] = e = (j.By.Select(k => near[k].Id).ToArray(), []);
            e.Edges.Add((j.A, j.B));
        }
        into ??= [];
        foreach (var (by, edges) in bySet.Values) into.Add(new RenderJoint(part, by, Seams.Flat(edges)));
    }

    /// <summary>The seams kept with the parts' solids; off for a run with <c>LAPIN_NOCACHE=seams</c>, or by a test.</summary>
    public static bool SeamMemoOn = !CacheSwitch.Off("seams");

    /// <summary>The part's faces times its neighbours' from which its seams are kept (below: worked out again, in microseconds).</summary>
    const long SeamMemoFrom = 50_000;

    sealed record SeamMemo(long[] Onward, (List<(Vec3 A, Vec3 B)> Kept, List<Seams.Joint> Joints)? Seams);
    readonly System.Runtime.CompilerServices.ConditionalWeakTable<Solid, SeamMemo> _seamMemo = new();
    long _seamHits;

    /// <summary>How many parts' seams were taken from what was worked out before (a test counts them).</summary>
    public long SeamHits => Interlocked.Read(ref _seamHits);

    /// <summary>A solid's faces ready for the seams, kept (or marked used, for the planes let go when the tuning says so).</summary>
    List<Seams.Plane> SeamPlanes(Solid s) { if (!_tuning.KeepSeamPlanes) _planesUsed[s] = 0; return _planes.GetOrAdd(s, Seams.Planes); }

    /// <summary>
    /// A copy of a shared body drawn as an element (decision 2406), as its seams leave it: the copy itself while no neighbour's face
    /// takes one of its edges away (the edges with the neighbours' planes are the edges without them), else the copy with the edges of
    /// the parts a neighbour trims (<see cref="RenderInstance.Edges"/>, in its own frame), trimmed as any element's are
    /// (<see cref="Trimmed"/>), so a run of pieces or windows of one material, or a reveal going on into its wall's render, shows no
    /// joint where none showed (decision 2431: its faces stay the shared mesh's; before, such a copy was sent with parts of its own).
    /// The joints taken away travel with the item, in world coordinates (<see cref="RenderItem.Joints"/>, GitHub #263).
    /// </summary>
    RenderItem SeamedCopy(string id, RenderItem item, ElementGeometry g, (Vec3 Min, Vec3 Max) box, Dictionary<string, string?> keys, BoxGrid grid)
    {
        var cls = _store.Get(id)?.Class ?? item.Type;
        var near = SeamNeighbours(id, box, grid);
        if (near.Count == 0) return item;
        if (item.Instance is not { } inst || !_meshes.TryGetValue(inst.Mesh, out var shared) || shared.Mesh.Parts.Count != g.Parts.Count) return item;
        float[]?[]? edges = null;
        List<RenderJoint>? joints = null;
        for (var i = 0; i < g.Parts.Count; i++)
        {
            if (PartSeams(g.Parts[i], cls, near, keys) is not { } seams || seams.Joints.Count == 0) continue;
            var (kept, js) = seams;
            // Its edges as the seams leave them, in the copy's own frame: the placement's inverse (a turn and a move) applied to each point.
            (edges ??= new float[]?[g.Parts.Count])[i] = Unplaced(Seams.Flat(kept), inst.Matrix);
            AddJoints(i, js, near, ref joints);
        }
        return edges == null ? item : item with { Instance = inst with { Edges = edges }, Joints = joints };
    }

    /// <summary>World points (x y z …) taken into a copy's own frame: <paramref name="m"/> a turn and a move (12 numbers, decision 2406), so its inverse is its transpose.</summary>
    static float[] Unplaced(float[] world, float[] m)
    {
        var o = new float[world.Length];
        for (var i = 0; i + 2 < world.Length; i += 3)
        {
            double x = world[i] - (double)m[9], y = world[i + 1] - (double)m[10], z = world[i + 2] - (double)m[11];
            o[i] = (float)(m[0] * x + m[1] * y + m[2] * z);
            o[i + 1] = (float)(m[3] * x + m[4] * y + m[5] * z);
            o[i + 2] = (float)(m[6] * x + m[7] * y + m[8] * z);
        }
        return o;
    }

    void Forget(string id)
    {
        if (!_built.Remove(id, out var old)) return;
        _liveBytes -= old.Bytes;
        if (old.Released) _releasedCount--;
        // Only a solid that is there can have seam planes: asking a mesh part for its solid here made it (millions of faces) to forget nothing.
        foreach (var p in old.Geometry?.Parts ?? []) if (p.HasSolid) _planes.TryRemove(p.Solid, out _);
        foreach (var r in old.Reads)
            if (_readers.TryGetValue(r, out var set)) { set.Remove(id); if (set.Count == 0) _readers.Remove(r); }
        foreach (var g in old.Groups)
        {
            if (!_groupMembers.TryGetValue(g, out var members) || !members.Remove(id) || members.Count > 0) continue;
            // Its last reader gone: the group leaves the index.
            _groupMembers.Remove(g);
            foreach (var key in g.Keys)
                if (_groupsOf.TryGetValue(key, out var gs)) { gs.Remove(g); if (gs.Count == 0) _groupsOf.Remove(key); }
        }
    }

    /// <summary>A shared body's mesh: tessellated once for as long as the body is the same (an entity's body, or the parts an instance brings: <see cref="SharedInstance.Local"/>).</summary>
    SharedMesh? MeshOf(SharedInstance inst, Entity e, IModelView read, Dictionary<string, IReadOnlyList<LayerBand>?> bands)
    {
        if (inst.Local is { } local) return MeshOf(inst.Body, local, local, e, read, bands);
        if (read.Get(inst.Body) is not { Class: StoredBodies.SharedClass } shared || shared.Attrs[StoredBodies.Key] is not JsonObject body) return null;
        return MeshOf(inst.Body, body, StoredBodies.SharedParts(shared), e, read, bands);
    }

    SharedMesh MeshOf(string bodyId, object body, IReadOnlyList<GeometryPart> shared, Entity e, IModelView read, Dictionary<string, IReadOnlyList<LayerBand>?> bands)
    {
        // Its materials' projections (decision 3935) are part of what it is: one changed makes it again.
        var maps = TextureMaps.Signature(read, shared.Select(p => p.Material));
        if (_meshes.TryGetValue(bodyId, out var known) && ReferenceEquals(known.Body, body) && known.Maps == maps) return known.Mesh;
        lock (_meshLocks.GetOrAdd(bodyId, _ => new object())) return MeshOfLocked(bodyId, body, maps, shared, e, read, bands);
    }

    SharedMesh MeshOfLocked(string bodyId, object body, string maps, IReadOnlyList<GeometryPart> shared, Entity e, IModelView read, Dictionary<string, IReadOnlyList<LayerBand>?> bands)
    {
        if (_meshes.TryGetValue(bodyId, out var known) && ReferenceEquals(known.Body, body) && known.Maps == maps) return known.Mesh;
        var parts = new List<RenderPart>();
        (Vec3 Min, Vec3 Max)? box = null;
        foreach (var p in shared)
        {
            var m = p.Tessellate();
            // Its soft edges too: an element drawn as a copy of it draws its silhouettes as one built in place does (decision 2406).
            // Its materials' own projections (decision 3935), in the body's frame: every copy shares them.
            var rp = new RenderPart(p.Name, p.Color, m.Positions, m.Normals, m.Indices, m.Edges, p.Material, ViewStyles.HiddenBy(read, e.Id, p, bands), RenderLod.Of(m, RenderLod.KeepsEdges(p)), p.Key, RenderPart.GrainOf(p), SoftOf(p, e.Class));
            parts.Add(TextureMaps.Has(read, null, p.Material, p.Key) ? rp.Mapped(read, null, m) : rp);
            if (p.Bounds() is { } b) box = box is { } o ? (new Vec3(Math.Min(o.Min.X, b.Min.X), Math.Min(o.Min.Y, b.Min.Y), Math.Min(o.Min.Z, b.Min.Z)), new Vec3(Math.Max(o.Max.X, b.Max.X), Math.Max(o.Max.Y, b.Max.Y), Math.Max(o.Max.Z, b.Max.Z))) : b;
        }
        var (lo, hi) = box ?? (Vec3.Zero, Vec3.Zero);
        var mesh = new SharedMesh(bodyId, parts, [(float)lo.X, (float)lo.Y, (float)lo.Z, (float)hi.X, (float)hi.Y, (float)hi.Z]);
        _meshes[bodyId] = (body, maps, mesh);
        lock (_meshesSent) _meshesSent.Remove(bodyId);
        return mesh;
    }

    /// <summary>The meshes <paramref name="render"/>'s instances and parts sent as references use that the interface does not have yet; marked as sent.</summary>
    List<SharedMesh> MeshesFor(IEnumerable<RenderItem> render)
    {
        var o = new List<SharedMesh>();
        foreach (var r in render)
        {
            if (r.Instance is { } i && !_meshesSent.Contains(i.Mesh) && _meshes.TryGetValue(i.Mesh, out var m)) { o.Add(m.Mesh); _meshesSent.Add(i.Mesh); }
            foreach (var p in r.Parts ?? [])
                if (p.Of is { Source: { } source } && _meshesSent.Add(source.Id)) o.Add(source);
        }
        return o;
    }

    /// <summary>Each element's render's parts sent as references (decision 3472): the meshes they use, and how many elements use each.</summary>
    readonly Dictionary<string, string[]> _partMeshesOf = [];
    readonly Dictionary<string, int> _partMeshUsers = [];

    /// <summary>
    /// The parts' meshes counted again after <paramref name="render"/> went out and <paramref name="removed"/> was taken away (every
    /// count anew on a <paramref name="reset"/>): those no element's render uses any more, which the interface had, to be taken out of
    /// it (<see cref="Diff.MeshesRemoved"/>). A mesh taken out and used again later is sent again.
    /// </summary>
    List<string> PartMeshesGone(IEnumerable<RenderItem> render, IEnumerable<string> removed, bool reset = false)
    {
        if (reset) { _partMeshesOf.Clear(); _partMeshUsers.Clear(); }
        var touched = new HashSet<string>();
        void Drop(string node)
        {
            if (!_partMeshesOf.Remove(node, out var was)) return;
            foreach (var m in was) { _partMeshUsers[m] = _partMeshUsers.GetValueOrDefault(m) - 1; touched.Add(m); }
        }
        foreach (var id in removed) Drop(id);
        foreach (var r in render)
        {
            Drop(r.NodeId);
            HashSet<string>? uses = null;
            foreach (var p in r.Parts ?? []) if (p.Of is { } of) (uses ??= []).Add(of.Mesh);
            if (uses == null) continue;
            _partMeshesOf[r.NodeId] = [.. uses];
            foreach (var m in uses) _partMeshUsers[m] = _partMeshUsers.GetValueOrDefault(m) + 1;
        }
        var gone = new List<string>();
        foreach (var m in touched)
        {
            if (_partMeshUsers.GetValueOrDefault(m) > 0) continue;
            _partMeshUsers.Remove(m);
            if (_meshesSent.Remove(m)) gone.Add(m);
        }
        return gone;
    }

    /// <summary>Another project: the shared bodies' meshes of the last one go (the interface is sent a whole snapshot).</summary>
    void ForgetMeshes()
    {
        _meshes.Clear();
        _meshLocks.Clear();
        lock (_meshesSent) _meshesSent.Clear();
    }

    void ForgetAll()
    {
        _built.Clear();
        _readers.Clear();
        _groupMembers.Clear();
        _groupsOf.Clear();
        _planes.Clear();
        ForgetEarlier();
        _liveBytes = 0;
        _releasedCount = 0;
        _storeyUse.Clear();
    }

    /// <summary>
    /// An element's render item: each part tessellated, with the layers modes a 3D view
    /// leaves it out by (<see cref="ViewStyles.HiddenBy"/>), read through the build's
    /// view so a material's category changed builds the element again.
    /// </summary>
    RenderItem Render(Entity e, ElementGeometry? g, List<string> problems, IModelView read)
    {
        var parts = new List<RenderPart>();
        var bands = new Dictionary<string, IReadOnlyList<LayerBand>?>();
        // A copy drawn as an element of its own (decision 2406): the shared mesh and its placement, with its plan, snaps and lines.
        var element = g?.Instance is { Element: true } ei && MeshOf(ei, e, read, bands) is { } em ? (Instance: ei, Mesh: em) : default;
        if (element.Mesh == null && g?.Instance is { Element: false } inst && MeshOf(inst, e, read, bands) is { } mesh)
        {
            var plan2d = (g.Plan ?? []).Where(i => i.In(ViewStyles.EntourageModes[0]) && i.Kind != PlanMasks.Kind).Select(i => new PlanItemDto(i.Kind, i.Closed, i.Points.SelectMany(v => new[] { v.X, v.Y }).ToArray())).ToList();
            return new RenderItem(e.Id, e.Class, Spatial.ShownOn(_store, e)?.Id, (_catalog.OwnerOf(e.Class) != null || StoredBodies.Has(e)),
                mesh.Parts.FirstOrDefault()?.Color ?? "#c9ced6", [], [], [], [], plan2d, [],
                [.. problems, .. g.Diagnostics ?? []], [], new RenderInstance(inst.Body, [.. inst.Xf.Select(v => (float)v)]));
        }
        // A part that is another one moved (SolidBuilder.Translate keeps its faces: a free bar set's copies, decision 2786; and bars of
        // the same shape in other sets, which share one body, decision 3402) is drawn from the first's render moved, not tessellated,
        // simplified and outlined again. An element no neighbour's faces trim (bars, decision 3404) sends such a part as a reference to
        // that render and a placement (decision 3472): the render travels once, and the window draws every copy from one geometry.
        var asRefs = !Seamed(e);
        foreach (var p in element.Mesh != null ? [] : g?.Parts ?? [])
        {
            var unseamed = Unseamed.Contains(e.Class);
            // A part with a texture mapping of its own (decision 3935) is drawn from its own mesh, its coordinates worked out on it.
            var mapped = TextureMaps.Has(read, e, p.Material, p.Key);
            if (!mapped && p.Mesh == null && p.HasSolid && MovedRenders.TryGetValue(p.Solid.Faces, out var src) && src.Unseamed == unseamed && src.Of.LodKeepsEdges == p.LodKeepsEdges && Moved(src.Of.Solid, p.Solid) is { } by)
            {
                // (The same body where it was drawn, an element built again, keeps arrays of its own: only a copy elsewhere is a reference.)
                parts.Add(asRefs && by.Length > 1e-9
                    ? RefPart(src, [1, 0, 0, 0, 1, 0, 0, 0, 1, (float)by.X, (float)by.Y, (float)by.Z], p, ViewStyles.HiddenBy(read, e.Id, p, bands))
                    : MovedPart(src.Part, by) with { Name = p.Name, Color = p.Color, Material = p.Material, HiddenBy = ViewStyles.HiddenBy(read, e.Id, p, bands), Key = p.Key, Grain = RenderPart.GrainOf(p) });
                continue;
            }
            // A part that is another one turned (SolidBuilder.Turned: a free bar set's copies turned along its path, decision 3404):
            // the render of the body it was turned from, turned the same way.
            if (!mapped && p.Mesh == null && p.HasSolid && TurnedFromSource(p, unseamed) is var (tsrc, tx, ty, tz, tt))
            {
                parts.Add(asRefs
                    ? RefPart(tsrc, [(float)tx.X, (float)tx.Y, (float)tx.Z, (float)ty.X, (float)ty.Y, (float)ty.Z, (float)tz.X, (float)tz.Y, (float)tz.Z, (float)tt.X, (float)tt.Y, (float)tt.Z], p, ViewStyles.HiddenBy(read, e.Id, p, bands))
                    : TurnedPart(tsrc.Part, tx, ty, tz, tt) with { Name = p.Name, Color = p.Color, Material = p.Material, HiddenBy = ViewStyles.HiddenBy(read, e.Id, p, bands), Key = p.Key, Grain = RenderPart.GrainOf(p) });
                continue;
            }
            var m = p.Tessellate();
            if (mapped)
            {
                parts.Add(new RenderPart(p.Name, p.Color, m.Positions, m.Normals, m.Indices, m.Edges, p.Material, ViewStyles.HiddenBy(read, e.Id, p, bands), null, p.Key, RenderPart.GrainOf(p), SoftOf(p, e.Class)).Mapped(read, e, m));
                continue;
            }
            var part = new RenderPart(p.Name, p.Color, m.Positions, m.Normals, m.Indices, m.Edges, p.Material, ViewStyles.HiddenBy(read, e.Id, p, bands), RenderLod.Of(m, RenderLod.KeepsEdges(p)), p.Key, RenderPart.GrainOf(p), SoftOf(p, e.Class));
            parts.Add(part);
            if (p.Mesh == null && p.HasSolid) MovedRenders.AddOrUpdate(p.Solid.Faces, new MovedSource(p, part, unseamed));
        }
        // The interface's plan lines (picking, snapping, the selection): an entourage's outline symbols, whatever a view draws; a
        // piece's mask (forum topic 294) is no line of its own: the engine's drawings use it.
        var plan = (g?.Plan ?? []).Where(i => i.In(ViewStyles.EntourageModes[0]) && i.Kind != PlanMasks.Kind).Select(i => new PlanItemDto(i.Kind, i.Closed, i.Points.SelectMany(v => new[] { v.X, v.Y }).ToArray(), null,
            i.MinDetail == PlanDetail.Coarse ? null : i.MinDetail, i.MaxDetail == PlanDetail.Fine ? null : i.MaxDetail, i.Style?.Pattern, i.Sub,
            i.Paper is { } pa ? [pa.At.X, pa.At.Y, pa.Scale] : null, i.Lods is { } lr ? [lr.Min, lr.Max] : null)).ToList();
        var snaps = (g?.Snaps ?? []).SelectMany(v => new[] { v.X, v.Y }).ToArray();
        // Lines in space (CAD linework with heights): each polyline as segments.
        float[]? lines = null;
        if (g?.Lines is { Count: > 0 } polylines)
        {
            var seg = new List<float>();
            foreach (var pl in polylines)
                for (var i = 0; i + 1 < pl.Count; i++) seg.AddRange([(float)pl[i].X, (float)pl[i].Y, (float)pl[i].Z, (float)pl[i + 1].X, (float)pl[i + 1].Y, (float)pl[i + 1].Z]);
            if (seg.Count > 0) lines = [.. seg];
        }
        return new RenderItem(e.Id, e.Class, Spatial.ShownOn(_store, e)?.Id, (_catalog.OwnerOf(e.Class) != null || StoredBodies.Has(e)),
            g?.LineColor ?? element.Mesh?.Parts.FirstOrDefault()?.Color ?? parts.FirstOrDefault()?.Color ?? "#c9ced6", [], [], [], [], plan, snaps,
            [.. problems, .. g?.Diagnostics ?? []], parts,
            element.Mesh != null ? new RenderInstance(element.Instance!.Body, [.. element.Instance.Xf.Select(v => (float)v)], true, Uvs: WorldUvs(g!, element.Mesh, element.Instance.Xf, read)) : null,
            lines, lines != null && g?.GhostLines == true ? true : null, lines != null && g?.GhostLines == true && g.GhostReference ? true : null);
    }

    /// <summary>
    /// A copy's own texture coordinates (GitHub #340, decision 4743): for each part of its mesh whose texture lies in the world
    /// (<see cref="GeometryPart.WorldTexture"/>), the box laid on the part placed by <paramref name="xf"/> and turned by its material,
    /// as an element built in place has it; null when it has none.
    /// </summary>
    static float[]?[]? WorldUvs(ElementGeometry g, SharedMesh mesh, double[] xf, IModelView read)
    {
        if (g.Parts.Count != mesh.Parts.Count || xf.Length < 12) return null;
        float[]?[]? o = null;
        for (var i = 0; i < g.Parts.Count; i++)
        {
            if (!g.Parts[i].WorldTexture || mesh.Parts[i] is not { Uv: null, Positions.Length: > 0 } mp) continue;
            var (pos, nrm) = (new float[mp.Positions.Length], new float[mp.Normals.Length]);
            for (var k = 0; k + 2 < mp.Positions.Length; k += 3)
            {
                double x = mp.Positions[k], y = mp.Positions[k + 1], z = mp.Positions[k + 2];
                pos[k] = (float)(xf[0] * x + xf[3] * y + xf[6] * z + xf[9]);
                pos[k + 1] = (float)(xf[1] * x + xf[4] * y + xf[7] * z + xf[10]);
                pos[k + 2] = (float)(xf[2] * x + xf[5] * y + xf[8] * z + xf[11]);
            }
            for (var k = 0; k + 2 < mp.Normals.Length; k += 3)
            {
                double x = mp.Normals[k], y = mp.Normals[k + 1], z = mp.Normals[k + 2];
                nrm[k] = (float)(xf[0] * x + xf[3] * y + xf[6] * z);
                nrm[k + 1] = (float)(xf[1] * x + xf[4] * y + xf[7] * z);
                nrm[k + 2] = (float)(xf[2] * x + xf[5] * y + xf[8] * z);
            }
            var rotation = MaterialLook.Of(g.Parts[i].Material is { } mid ? read.Get(mid) : null).TextureRotation;
            (o ??= new float[]?[g.Parts.Count])[i] = TextureProjection.Box(pos, nrm, rotation);
        }
        return o;
    }

    /// <summary>
    /// A body's render as first drawn, for the parts that are it moved (<see cref="MovedPart"/>), and that render as a mesh of one part
    /// (<see cref="Mesh"/>, made at the first part sent as a reference to it: <see cref="RefPart"/>).
    /// </summary>
    sealed class MovedSource(GeometryPart of, RenderPart part, bool unseamed)
    {
        public GeometryPart Of { get; } = of;
        public RenderPart Part { get; } = part;
        public bool Unseamed { get; } = unseamed;
        SharedMesh? _mesh;

        /// <summary>The render as a shared mesh, its id unique in this process (the table of sources is the process's: <see cref="MovedRenders"/>).</summary>
        public SharedMesh Mesh
        {
            get
            {
                if (Volatile.Read(ref _mesh) is { } known) return known;
                var made = new SharedMesh($"part:{Interlocked.Increment(ref _nextPartMesh)}", [Part with { HiddenBy = null }], BoxOf(Part.Positions));
                return Interlocked.CompareExchange(ref _mesh, made, null) ?? made;
            }
        }

        static float[] BoxOf(float[] xyz)
        {
            if (xyz.Length < 3) return [0, 0, 0, 0, 0, 0];
            float[] o = [xyz[0], xyz[1], xyz[2], xyz[0], xyz[1], xyz[2]];
            for (var i = 3; i + 2 < xyz.Length; i += 3)
                for (var k = 0; k < 3; k++) { o[k] = Math.Min(o[k], xyz[i + k]); o[3 + k] = Math.Max(o[3 + k], xyz[i + k]); }
            return o;
        }
    }

    static long _nextPartMesh;

    /// <summary>
    /// A part sent as <paramref name="src"/>'s render placed by <paramref name="matrix"/> (decision 3472): no arrays of its own, its name,
    /// colour, material, layers modes, key and grain its own. The diff that first carries one sends the mesh (<see cref="MeshesFor"/>).
    /// </summary>
    static RenderPart RefPart(MovedSource src, float[] matrix, GeometryPart p, string[]? hiddenBy)
    {
        var mesh = src.Mesh;
        return new RenderPart(p.Name, p.Color, [], [], [], [], p.Material, hiddenBy, null, p.Key, RenderPart.GrainOf(p), null, new PartRef(mesh.Id, 0, matrix) { Source = mesh });
    }

    /// <summary>
    /// The renders of bodies others are moved copies of, by their faces (shared by <see cref="SolidBuilder.Translate"/>): across
    /// elements (decision 3402), held for as long as the faces are, so for as long as a body built of them is.
    /// </summary>
    static readonly System.Runtime.CompilerServices.ConditionalWeakTable<Face[], MovedSource> MovedRenders = new();

    /// <summary>How far <paramref name="b"/> stands from <paramref name="a"/> when it is <paramref name="a"/> moved (every vertex by the same step, within 1e-9 m); null otherwise.</summary>
    public static Vec3? Moved(Solid a, Solid b)
    {
        if (a.Vertices.Length != b.Vertices.Length || a.Vertices.Length == 0) return null;
        var d = b.Vertices[0] - a.Vertices[0];
        for (var i = 1; i < a.Vertices.Length; i++)
        {
            var r = b.Vertices[i] - a.Vertices[i] - d;
            if (Math.Abs(r.X) > 1e-9 || Math.Abs(r.Y) > 1e-9 || Math.Abs(r.Z) > 1e-9) return null;
        }
        return d;
    }

    /// <summary>
    /// The render of a part turned from a body already drawn (<see cref="SolidBuilder.TurnedFrom"/>): that body's render (its own,
    /// or one of its moved copies') turned and moved onto it, when every vertex lands within 1e-9 m; null otherwise.
    /// </summary>
    static (MovedSource Source, Vec3 X, Vec3 Y, Vec3 Z, Vec3 T)? TurnedFromSource(GeometryPart p, bool unseamed)
    {
        if (SolidBuilder.TurnedFrom(p.Solid) is not var (of, xf) || !MovedRenders.TryGetValue(of.Faces, out var src) || src.Unseamed != unseamed || src.Of.LodKeepsEdges != p.LodKeepsEdges) return null;
        if (Moved(of, src.Of.Solid) is not { } d) return null;
        Vec3 x = new(xf[0], xf[1], xf[2]), y = new(xf[3], xf[4], xf[5]), z = new(xf[6], xf[7], xf[8]);
        // From the drawn body (of moved by d) onto the part: p = t + R (q − d) = R q + (t − R d).
        var t = new Vec3(xf[9], xf[10], xf[11]) - (x * d.X + y * d.Y + z * d.Z);
        var a = src.Of.Solid.Vertices;
        var b = p.Solid.Vertices;
        if (a.Length != b.Length) return null;
        for (var i = 0; i < a.Length; i++)
        {
            var q = t + x * a[i].X + y * a[i].Y + z * a[i].Z - b[i];
            if (Math.Abs(q.X) > 1e-9 || Math.Abs(q.Y) > 1e-9 || Math.Abs(q.Z) > 1e-9) return null;
        }
        return (src, x, y, z, t);
    }

    /// <summary>A render part turned (x, y, z: the images of the axes) and moved by <paramref name="t"/>: its points, normals, edges, coarser copies and soft edges; its triangles shared.</summary>
    public static RenderPart TurnedPart(RenderPart p, Vec3 x, Vec3 y, Vec3 z, Vec3 t)
    {
        static float[] Map(float[] xyz, Vec3 x, Vec3 y, Vec3 z, Vec3 t, int stride = 3, int points = 3, int dirs = 0)
        {
            var o = new float[xyz.Length];
            for (var i = 0; i + stride <= o.Length; i += stride)
                for (var j = 0; j < points + dirs; j += 3)
                {
                    double px = xyz[i + j], py = xyz[i + j + 1], pz = xyz[i + j + 2];
                    var by = j < points ? t : Vec3.Zero;
                    o[i + j] = (float)(by.X + x.X * px + y.X * py + z.X * pz);
                    o[i + j + 1] = (float)(by.Y + x.Y * px + y.Y * py + z.Y * pz);
                    o[i + j + 2] = (float)(by.Z + x.Z * px + y.Z * py + z.Z * pz);
                }
            return o;
        }
        return p with
        {
            Positions = Map(p.Positions, x, y, z, t),
            Normals = Map(p.Normals, x, y, z, t, points: 0, dirs: 3),
            Edges = Map(p.Edges, x, y, z, t),
            Lods = p.Lods?.Select(l => l with { Positions = Map(l.Positions, x, y, z, t), Normals = Map(l.Normals, x, y, z, t, points: 0, dirs: 3), Edges = Map(l.Edges, x, y, z, t) }).ToList(),
            // A soft edge is 12 floats: its two ends, then both faces' normals.
            Soft = p.Soft is { } s ? Map(s, x, y, z, t, 12, 6, 6) : null,
        };
    }

    /// <summary>A render part moved by <paramref name="d"/>: its positions, edges, coarser copies and soft edges' ends; its normals and triangles shared.</summary>
    public static RenderPart MovedPart(RenderPart p, Vec3 d)
    {
        static float[] Points(float[] xyz, Vec3 d, int stride = 3, int count = 3)
        {
            var o = (float[])xyz.Clone();
            for (var i = 0; i + stride <= o.Length; i += stride)
                for (var j = 0; j < count; j += 3)
                {
                    o[i + j] = (float)(o[i + j] + d.X); o[i + j + 1] = (float)(o[i + j + 1] + d.Y); o[i + j + 2] = (float)(o[i + j + 2] + d.Z);
                }
            return o;
        }
        return p with
        {
            Positions = Points(p.Positions, d),
            Edges = Points(p.Edges, d),
            Lods = p.Lods?.Select(l => l with { Positions = Points(l.Positions, d), Edges = Points(l.Edges, d) }).ToList(),
            // A soft edge is 12 floats: its two ends, then both faces' normals (which a move leaves as they are).
            Soft = p.Soft is { } s ? Points(s, d, 12, 6) : null,
        };
    }

    /// <summary>The catalog's services and one more, for a single build.</summary>
    sealed class ServicesWith(IServices inner, object extra) : IServices
    {
        public T? Get<T>() where T : class => extra as T ?? inner.Get<T>();
        public IReadOnlyList<T> All<T>() where T : class => extra is T x ? [x, .. inner.All<T>()] : inner.All<T>();
    }

    sealed class QueryContext(Session s) : IQueryContext
    {
        public IModelView Model => s._store;
        public IServices Services => s._catalog;
        public ElementGeometry? Geometry(string entityId) => s.Geometry(entityId);
        public ElementGeometry? FineGeometry(string entityId) => s.FineGeometry(entityId);
        public ElementGeometry? MaquetteGeometry(string entityId) => s.MaquetteGeometry(entityId);
        public IReadOnlyList<string> BuildProblems(string entityId) => s.BuildProblems(entityId);
        public string? Title => s.Path is { Length: > 0 } p ? System.IO.Path.GetFileNameWithoutExtension(p.Replace('\\', '/').Split('/')[^1]) : null;
        public string? ProjectPath => s.Path;
        public IReadOnlyList<string> DependentsOf(string id) => s.DependentsOf(id);
        public IReadOnlyList<string> DependenciesOf(string id) => s.DependenciesOf(id);
        public IReadOnlyList<QuantitySet> Quantities(string id) => s.Quantities(id);
        public ClassDescriptor? Describe(string ifcClass) => s._catalog.Class(ifcClass);
        public IDeliveries Deliveries => s.Deliveries;
        public Cde.References.IReferenceFiles ReferenceFiles => s.ReferenceFiles;
        public ICopyState CopyState => s.CopyState;
        public IRenderLinkWriter? RenderLinks => s.RenderLinks;
        public Action<string, int, int>? Progress => s.Progress;
        public CancellationToken Cancellation => s.Cancellation;
        public void Warn(string message) => s.Warn(message);
        public T? WhatIf<T>(string command, JsonObject args, Func<IQueryContext, T> read) where T : class => s.WhatIf(command, args, read);
    }
}

/// <summary>A change of the project's history (<see cref="Session.HistoryChanged"/>).</summary>
/// <summary>
/// A change of the project's history. <see cref="Replay"/>: an edit the journal recorded by its source rather than its changes (an
/// import from a file), done again from it on recovery.
/// </summary>
public sealed record HistoryEvent(string Kind, Transaction? Transaction = null, string? Author = null, Action<Session>? Replay = null);

/// <summary>A command's view of the edit: the model, the services, and a refusal for what this product cannot change.</summary>
sealed class CommandContext(IEdit edit, ModuleCatalog catalog, IQueryContext query, bool allowLinked = false, string author = History.Me) : ICommandContext
{
    public string Author => author;
    public IQueryContext Query => query;
    public IModelView Model => edit.Model;
    public IServices Services => catalog;
    public string NewId() => edit.NewId();
    public ClassDescriptor? Describe(string ifcClass) => catalog.Class(ifcClass);
    public IDeliveries? Deliveries => query.Deliveries;
    public Cde.References.IReferenceFiles? ReferenceFiles => query.ReferenceFiles;
    public IReadOnlyList<Change<Entity>> CommandChanges => edit.EntityChanges;

    /// <summary>
    /// Set while a notebook cell's run is open: a command the run answers itself from what it kept (a result), or null for the
    /// command's own handler. Asked for each command, and for each step of an <c>edit.batch</c>, which runs its steps' handlers directly.
    /// </summary>
    public Func<string, JsonObject, JsonNode?>? AnsweredByRun { get; set; }

    void EnsureEditable(Entity e)
    {
        // A reference is drawn from its body by the platform, whatever its class (decision 448): no module needs to own it to move or delete it.
        if (catalog.OwnerOf(e.Class) == null && !StoredBodies.Has(e))
            throw new CommandException($"„{e.Name}” ({e.Class}) belongs to a module this product does not have: here it can only be seen.");
        if (!allowLinked && e.Str(Links.Key) is { } linkId)
        {
            var link = edit.Model.Get(linkId);
            throw new CommandException($"„{e.Name}” belongs to the link „{link?.Name ?? "?"}”: it can be seen, not edited. Manage → Links: unlink it, convert it to native, or open it on its own.");
        }
    }

    public void Add(Entity entity) { EnsureEditable(entity); edit.Add(entity); }

    public void Replace(Entity entity)
    {
        if (edit.Model.Get(entity.Id) is { } old) EnsureEditable(old);
        edit.Replace(entity);
    }

    public void Remove(string id)
    {
        if (edit.Model.Get(id) is { } old) EnsureEditable(old);
        edit.Remove(id);
    }

    public Relation Relate(string relationClass, string relating, string related) => edit.Relate(relationClass, relating, related);
    public void Unrelate(string relationClass, string related) => edit.Unrelate(relationClass, related);
    public void AddRelation(Relation relation) => edit.AddRelation(relation);
    public void ReplaceRelation(Relation relation) => edit.ReplaceRelation(relation);
    public void RemoveRelation(string id) => edit.RemoveRelation(id);
}
