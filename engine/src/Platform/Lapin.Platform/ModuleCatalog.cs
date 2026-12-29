using Lapin.Geometry;
using System.Text.Json.Nodes;
using Lapin.Model;

namespace Lapin.Platform;

/// <summary>A command as the catalog keeps it: who brought it, and its handler.</summary>
public sealed record CommandEntry(string Name, string Label, string Module, CommandHandler Handler);

/// <summary>
/// Everything the product's modules registered: their classes, commands,
/// queries, geometry, catalogues and services. Built once, at start. The
/// platform's own module, <see cref="CoreModule"/>, is always first.
/// </summary>
public sealed class ModuleCatalog : IServices, ICutters, IPathElements, IGeometryProducers
{
    readonly Dictionary<string, PathFrame> _paths = [];
    readonly Dictionary<string, (int Priority, EnvelopeProducer? Envelope)> _cutters = [];
    readonly Dictionary<string, (ClassDescriptor Descriptor, string Module)> _classes = [];
    readonly Dictionary<string, CommandEntry> _commands = [];
    readonly Dictionary<string, QueryHandler> _queries = [];
    readonly Dictionary<string, GeometryProducer> _geometry = [];
    readonly Dictionary<string, QuantityProducer> _quantities = [];
    readonly Dictionary<string, JsonNode> _catalogs = [];
    readonly List<(Type Contract, object Implementation, string? Module)> _services = [];
    readonly List<ILapinModule> _modules = [];
    readonly List<(OverrideInfo Info, Delegate Handler)> _pending = [];
    readonly List<OverrideInfo> _overrides = [];
    readonly Dictionary<string, (string Id, string Version)> _extensions = new(StringComparer.Ordinal);
    readonly HashSet<string> _extensionModules = new(StringComparer.Ordinal);
    readonly Dictionary<string, string> _hostOnly = new(StringComparer.Ordinal);
    readonly Dictionary<string, string> _aliases = new(StringComparer.Ordinal);

    public IReadOnlyList<ILapinModule> Modules => _modules;
    readonly Dictionary<string, double> _registerMs = new(StringComparer.Ordinal);
    /// <summary>How long each of the product's modules took to register, in milliseconds (the host says the slowest when it starts, in-app report #239).</summary>
    public IReadOnlyDictionary<string, double> RegisterMs => _registerMs;
    /// <summary>What the modules override of each other's (<see cref="IModuleRegistry.Override"/>), in load order: none in the editions of this repository.</summary>
    public IReadOnlyList<OverrideInfo> Overrides => _overrides;
    public IEnumerable<(ClassDescriptor Descriptor, string Module)> Classes => _classes.Values;
    public IEnumerable<CommandEntry> Commands => _commands.Values;
    /// <summary>Every query's full name ("schedule.csv").</summary>
    public IEnumerable<string> QueryNames => _queries.Keys;
    public IReadOnlyDictionary<string, JsonNode> Catalogs => _catalogs;

    /// <summary>
    /// The old names kept for one release (<see cref="IModuleRegistry.Alias"/>): each with the command or query it forwards to.
    /// They run as the target does; the catalogue lists them as deprecated and the graphs' node list leaves them out.
    /// </summary>
    public IReadOnlyDictionary<string, string> Aliases => _aliases;

    /// <summary>What a deprecated name forwards to; null for every other name.</summary>
    public string? AliasOf(string? name) => name != null && _aliases.TryGetValue(name, out var t) ? t : null;

    /// <summary>The names and namespaces (ending in ".") of queries and commands the modules keep to the host (<see cref="IModuleRegistry.HostOnly"/>), with the module that said so.</summary>
    public IReadOnlyDictionary<string, string> HostOnlyNames => _hostOnly;

    /// <summary>Whether a module keeps the query or command <paramref name="name"/> to the host: named, or in a namespace it named.</summary>
    public bool IsHostOnly(string? name) =>
        name != null && _hostOnly.Keys.Any(x => x.EndsWith('.') ? name.StartsWith(x, StringComparison.Ordinal) : name == x);

    /// <summary>The modules loaded from extensions (docs/plan-extension-modules.md §2.1), by module id: the extension's id and version, recorded in the projects they save.</summary>
    public IReadOnlyDictionary<string, (string Id, string Version)> Extensions => _extensions;

    /// <summary>What a guest of a shared session is told when a call reaches an extension's command.</summary>
    public const string GuestRefused = "Only the host can do that: it is an extension's command.";

    /// <summary>The modules registered as extensions (<see cref="Create(IEnumerable{ILapinModule}, IEnumerable{ILapinModule}, Action{ILapinModule, Exception})"/>'s second list) whose <c>Register</c> held.</summary>
    public IReadOnlySet<string> ExtensionModules => _extensionModules;

    /// <summary>
    /// Whether <paramref name="name"/> is a command an extension module registered: no guest of a shared session runs one
    /// (docs/plan-extension-modules.md §2.1, decision 1005), whatever their role; the host and this computer's own interface do.
    /// </summary>
    public bool IsExtensionCommand(string? name) => name != null && _commands.TryGetValue(name, out var e) && _extensionModules.Contains(e.Module);

    /// <summary>A loaded module marked as the one an extension brought (the extension loader calls it once the module registered).</summary>
    public void MarkExtension(string moduleId, string extensionId, string version)
    {
        if (!_modules.Any(m => m.Id == moduleId)) throw new InvalidOperationException($"Module „{moduleId}” is not loaded.");
        if (string.IsNullOrWhiteSpace(extensionId) || string.IsNullOrWhiteSpace(version)) throw new ArgumentException("An extension has an id and a version.");
        _extensions[moduleId] = (extensionId, version);
    }

    public static ModuleCatalog Create(IEnumerable<ILapinModule> modules) => Create(modules, [], (_, _) => { });

    /// <summary>
    /// The product's modules, then extension modules (docs/plan-extension-modules.md §2.1, step 5). An extension's <c>Register</c>
    /// runs against a recording registry, and what it recorded is committed only when it returned: one that throws (a
    /// <see cref="TypeLoadException"/> or <see cref="MissingMethodException"/> from an extension built against an API that has
    /// changed), or whose additions clash with what is there, leaves nothing in the catalog and is reported to
    /// <paramref name="failed"/>; the others and the engine go on. An extension names everything under its own id and overrides
    /// nothing of other modules (stage 2).
    /// </summary>
    public static ModuleCatalog Create(IEnumerable<ILapinModule> modules, IEnumerable<ILapinModule> extensions, Action<ILapinModule, Exception> failed)
    {
        var c = new ModuleCatalog();
        foreach (var m in modules.Prepend(new CoreModule()))
        {
            if (c._modules.Any(x => x.Id == m.Id)) throw new InvalidOperationException($"Module „{m.Id}” is loaded twice.");
            c._modules.Add(m);
            var t = System.Diagnostics.Stopwatch.GetTimestamp();
            m.Register(new Registry(c, m.Id));
            c._registerMs[m.Id] = System.Diagnostics.Stopwatch.GetElapsedTime(t).TotalMilliseconds;
        }
        foreach (var x in extensions)
        {
            if (c._modules.Any(y => y.Id == x.Id)) { failed(x, new InvalidOperationException($"Module „{x.Id}” is loaded already.")); continue; }
            var recorded = new RecordingRegistry();
            try { x.Register(recorded); }
            catch (Exception e) { failed(x, e is System.Reflection.TargetInvocationException { InnerException: { } inner } ? inner : e); continue; }
            var undo = new List<Action>();
            try
            {
                var r = new Registry(c, x.Id, undo);
                foreach (var call in recorded.Calls) call(r);
                c._modules.Add(x);
                c._extensionModules.Add(x.Id);
            }
            catch (Exception e)
            {
                for (var i = undo.Count - 1; i >= 0; i--) undo[i]();
                failed(x, e);
            }
        }
        // Overrides wrap what every module registered, whichever loaded first: each one round the one before it.
        foreach (var (info, handler) in c._pending) c.Wrap(info, handler);
        c._pending.Clear();
        // What modules this edition lacks own in a project is kept as it is (ModuleOwned), asked after every module.
        var absent = new AbsentModules(c._modules.Select(x => x.Id).ToHashSet());
        c._services.Add((typeof(IDrivenElements), absent, null));
        c._services.Add((typeof(IIfcExportFilter), absent, null));
        return c;
    }

    void Wrap(OverrideInfo o, Delegate handler)
    {
        if (o.Kind == "command")
        {
            if (!_commands.TryGetValue(o.Name, out var entry))
                throw new InvalidOperationException($"„{o.Module}” overrides the command {o.Name}, which no module of this product registers.");
            var inner = entry.Handler;
            var wrap = (CommandOverride)handler;
            _commands[o.Name] = entry with { Handler = (ctx, args) => wrap(ctx, args, a => inner(ctx, a)) };
        }
        else
        {
            if (!_queries.TryGetValue(o.Name, out var inner))
                throw new InvalidOperationException($"„{o.Module}” overrides the query {o.Name}, which no module of this product registers.");
            var wrap = (QueryOverride)handler;
            _queries[o.Name] = (ctx, args) => wrap(ctx, args, a => inner(ctx, a));
        }
        _overrides.Add(o);
    }

    /// <summary>The module that authors <paramref name="ifcClass"/>, or null: a class no module of this product knows (kept, shown, never edited).</summary>
    public string? OwnerOf(string ifcClass) =>
        _classes.TryGetValue(ifcClass, out var c) ? c.Module : CoreModule.Owns(ifcClass) ? CoreModule.ModuleId : null;

    public ClassDescriptor? Class(string ifcClass) => _classes.TryGetValue(ifcClass, out var c) ? c.Descriptor : null;
    public CommandEntry? Command(string name) => _commands.GetValueOrDefault(name);
    public QueryHandler? Query(string name) => _queries.GetValueOrDefault(name);
    public GeometryProducer? Geometry(string ifcClass) => _geometry.GetValueOrDefault(ifcClass);
    public QuantityProducer? QuantitiesOf(string ifcClass) => _quantities.GetValueOrDefault(ifcClass);

    /// <summary>
    /// The catalogue as a host whose native boolean library would not load has it (no <see cref="Lapin.Geometry.ISolidBooleans"/>):
    /// what checks of how the engine degrades there run against (forum topic 612). Before any session uses it.
    /// </summary>
    public ModuleCatalog WithoutBooleans()
    {
        _services.RemoveAll(s => s.Contract == typeof(Lapin.Geometry.ISolidBooleans));
        return this;
    }

    public T? Get<T>() where T : class =>
        typeof(T) == typeof(ICutters) || typeof(T) == typeof(IPathElements) || typeof(T) == typeof(IGeometryProducers) ? (T)(object)this : _services.Where(s => s.Contract == typeof(T)).Select(s => (T)s.Implementation).FirstOrDefault();

    public bool IsPath(string ifcClass) => _paths.ContainsKey(ifcClass);
    public JoinWall? FrameOf(Entity entity, IModelView model) => _paths.TryGetValue(entity.Class, out var f) ? f(entity, model) : null;

    /// <summary>The classes that take part in cutting, with the priority each module gives them.</summary>
    public IReadOnlyDictionary<string, int> CutDefaults => _cutters.ToDictionary(x => x.Key, x => x.Value.Priority);

    /// <summary>A class's cut priority in this project: the project's cut order (<see cref="CutOrder"/>), else its module's; null when it takes no part.</summary>
    public int? ClassPriority(string ifcClass, IModelView model)
    {
        if (!_cutters.TryGetValue(ifcClass, out var c)) return null;
        return CutOrder.Of(model) is { } table && Json.Number(table[ifcClass]) is { } own ? (int)own : c.Priority;
    }

    /// <summary>
    /// An entity's cut priority: its own <c>cutPriority</c>, else the class it
    /// is written as (a Studio solid exported as a slab ranks as slabs do), else
    /// its class's, in this project; null when its class takes no part.
    /// </summary>
    public int? PriorityOf(Entity e, IModelView model)
    {
        if (e.Bool(CutOrder.Out) || ClassPriority(e.Class, model) is not { } own) return null;
        var asClass = e.Str("exportAs") is { } x ? ClassPriority(x, model) : null;
        return (int)(e.NumOrNull("cutPriority") ?? CutOrder.ByMaterial(e, model) ?? asClass ?? own);
    }

    /// <summary>An element ranked over a priority by its own priority, its material or the class it is written as.</summary>
    bool Raised(Entity e, IModelView model, int mine) =>
        e.NumOrNull("cutPriority") > mine || (e.Str("exportAs") is { } x && ClassPriority(x, model) > mine) || CutOrder.ByMaterial(e, model) > mine;

    public IReadOnlyList<Solid> For(Entity target, IModelView model, (Vec3 Min, Vec3 Max) bounds) => [.. ForEach(target, model, bounds).Select(x => x.Solid)];

    /// <summary>The elements a live Subtract takes <paramref name="tool"/> out of (it is their tool, IfcRelInterferesElements): they never cut it by the cut order.</summary>
    static IEnumerable<string> SubtractedFrom(Entity tool, IModelView model) =>
        model.RelationsOf(tool.Id, IfcClass.RelInterferesElements)
            .Where(r => r.Relating != tool.Id && r.Related.Contains(tool.Id) && ((string?)r.Attrs?["interferenceType"] ?? "Subtract") == "Subtract")
            .Select(r => r.Relating);

    public IReadOnlyList<(Entity? By, Solid Solid)> ForEach(Entity target, IModelView model, (Vec3 Min, Vec3 Max) bounds)
    {
        // An element of a material that stays out of joins (forum topic 59) is cut by nothing, and cuts nothing (below).
        if (PriorityOf(target, model) is not { } mine || !Materials.Joins(model, target)) return [];
        var o = new List<(Entity? By, Solid Solid)>();
        // A design option's element cuts only its own option's (docs/plan-design-options.md): an option wall leaves the main model's
        // floor whole, since in the other options it is not there; the main model's elements cut every option's.
        var options = DesignOptions.Any(model);
        var targetOption = options ? DesignOptions.OptionOf(model, target) : null;
        bool OptionCuts(Entity by) => !options || DesignOptions.OptionOf(model, model.Get(by.Id) ?? by) is not { } theirs || theirs == targetOption;
        // References whose bodies cut as they stand (decision 1008), whatever their rank: what the source took off the element. The
        // cut order says whether there are any (read as the priorities are, so marking it rebuilds what takes part in cutting).
        if (!StoredBodies.Has(target) && CutOrder.BodiesCut(model))
            foreach (var (e, solid, b) in BodyCutters(model))
            {
                const double eps = 1e-6;
                if (e.Id == target.Id || !OptionCuts(e) || b.Min.X >= bounds.Max.X - eps || b.Max.X <= bounds.Min.X + eps || b.Min.Y >= bounds.Max.Y - eps || b.Max.Y <= bounds.Min.Y + eps || b.Min.Z >= bounds.Max.Z - eps || b.Max.Z <= bounds.Min.Z + eps) continue;
                model.Get(e.Id);
                o.Add((e, solid));
            }
        // Elements joined to the target (two walls at a corner, a T or a crossing) settle their meeting layer by layer
        // in their join (testers' report #81): the higher one's envelope, square at its axis' end, would cut into the other's core.
        // What the target cuts by a live Subtract (a wall cut by a box, GitHub #34, decision 1352) does not cut it back: it is the tool.
        var joined = IsPath(target.Class) ? Joins.Of(model, target.Id).Select(r => Joins.Other(r, target.Id)).ToHashSet() : [];
        joined.UnionWith(SubtractedFrom(target, model));
        foreach (var (cls, (_, envelope)) in _cutters)
        {
            // A class that ranks without an envelope (MEP runs) cuts by its own means: not read here.
            if (envelope == null || ClassPriority(cls, model) is not { } classPriority) continue;
            // Who may cut is worked out once for all the walls built at one revision (see CandidatesOf), not once for each of them.
            if (CacheCutters && model is TrackingView { Inner: ModelStore store } view)
            {
                var whole = classPriority > mine || CutOrder.MaterialsOf(model) != null;
                var list = CandidatesOf(store, cls, envelope, whole);
                // What the search reads, as the plain loop below notes it: the class's listing, and what working out its cutters read.
                // Past NearReads.WholeUpTo of them, only the cutters round the target (report #148: every beam read every column, a
                // frame of thousands built in a time growing with its square); one elsewhere that comes near, or leaves, is built
                // again where it was and is, which touches the cells read here.
                // One of the class added, removed, moved or ranked anew is found where it was and is (decision 4495): it is built again,
                // which touches the cells round its boxes (read near) or its class's members (read whole), and only the readers its
                // boxes reach are built again. Not by the class's listing, nor its priorities' key: every element ranked under the class
                // was built again whenever one of it was placed (each bulb of a Christmas string placed rebuilt every bulb before it, a
                // part being written as a class of its own; a time per placement growing with the model).
                var near = list.Count > NearReads.WholeUpTo;
                if (near)
                {
                    view.Read.Add(NearReads.Any(cls));
                    foreach (var k in NearReads.Cells(cls, bounds)) view.Read.Add(k);
                }
                else
                {
                    view.Read.Add(whole ? NearReads.Members(cls) : NearReads.RaisedMembers(cls));
                    view.Use(list.Reads);
                }
                foreach (var c in near ? list.Near(bounds) : list.All)
                {
                    const double tolerance = 1e-6;
                    if (c.Bounds is not { } cb || cb.Min.X >= bounds.Max.X - tolerance || cb.Max.X <= bounds.Min.X + tolerance || cb.Min.Y >= bounds.Max.Y - tolerance || cb.Max.Y <= bounds.Min.Y + tolerance || cb.Min.Z >= bounds.Max.Z - tolerance || cb.Max.Z <= bounds.Min.Z + tolerance) continue;
                    // Read whole, the ones its box meets by their ids (decision 4495): one that cut it and moves away builds it again
                    // however small its cut left it.
                    if (near) view.Read.UnionWith(c.Reads);
                    else view.Read.Add(c.Entity.Id);
                    if (c.Entity.Id == target.Id || joined.Contains(c.Entity.Id) || c.Priority is not { } theirs || theirs <= mine || !c.Joins || !OptionCuts(c.Entity)) continue;
                    if (!whole && !Raised(c.Entity, model, mine)) continue;
                    if (c.Solid is null) continue;
                    o.Add((c.Entity, c.Solid));
                }
                continue;
            }
            // A class ranked under the target's: only its elements raised over the target by their own priority
            // (read under a narrow key, so a wall does not rebuild on every edit of every other wall).
            // Priorities by material: any element may rank over its class, read whole.
            IEnumerable<Entity> candidates = classPriority > mine || CutOrder.MaterialsOf(model) != null ? model.OfClass(cls)
                : model is TrackingView tv ? tv.OfClassUnder(cls, TrackingView.CutKey(cls)).Where(e => Raised(e, model, mine)).Select(e => model.Get(e.Id)!)
                : model.OfClass(cls).Where(e => Raised(e, model, mine));
            foreach (var e in candidates)
            {
                if (StoredBodies.Has(e)) continue;
                if (e.Id == target.Id || joined.Contains(e.Id) || PriorityOf(e, model) is not { } theirs || theirs <= mine || !Materials.Joins(model, e) || !OptionCuts(e)) continue;
                if (envelope(e, model) is not { } solid || Measure.Bounds(solid) is not { } b) continue;
                const double eps = 1e-6;
                if (b.Min.X >= bounds.Max.X - eps || b.Max.X <= bounds.Min.X + eps || b.Min.Y >= bounds.Max.Y - eps || b.Max.Y <= bounds.Min.Y + eps || b.Min.Z >= bounds.Max.Z - eps || b.Max.Z <= bounds.Min.Z + eps) continue;
                o.Add((e, solid));
            }
        }
        return o;
    }
    /// <summary>
    /// Whether the cutters of a class are worked out once per model revision (decision 423). Off only to build as it was, for the
    /// tests that compare the two (<c>SessionTuning.Reference</c>).
    /// </summary>
    public bool CacheCutters { get; set; } = true;

    sealed record Candidate(Entity Entity, int? Priority, Solid? Solid, (Vec3 Min, Vec3 Max)? Bounds, HashSet<string> Reads, bool Joins = true)
    {
        /// <summary>Its reads with each one's hash, worked out once: stamped at every revision it is looked at again (decision 4495).</summary>
        public readonly (string Key, ulong Hash)[] Hashed = [.. Reads.Select(k => (k, KeyHash(k)))];
    }

    static ulong KeyHash(string key)
    {
        var h = 14695981039346656037UL;
        foreach (var ch in key) h = (h ^ ch) * 1099511628211UL;
        return h;
    }

    /// <summary><see cref="StampOf(ModelStore, HashSet{string})"/> of a candidate's reads, by their hashes worked out once.</summary>
    static (ulong, ulong)? StampOf(ModelStore store, Candidate c)
    {
        ulong a = (ulong)c.Hashed.Length, b = 0;
        foreach (var (key, h) in c.Hashed)
        {
            if (store.ReadStamp(key) is not { } v) return null;
            a += ModelStore.Mix(v.A * 0x9E3779B97F4A7C15UL ^ h);
            b += ModelStore.Mix2(v.B + h * 0xC2B2AE3D27D4EB4FUL);
        }
        return (a, b);
    }

    /// <summary>A class's possible cutters at a revision, found by the cells in plan their boxes fall in (<see cref="NearReads.Size"/>).</summary>
    sealed class Candidates
    {
        readonly Dictionary<(long X, long Y), List<Candidate>> _cells;
        readonly List<Candidate> _wide;

        public Candidates(List<Candidate> all, string cls, ReadGroup? before, List<Candidate> made)
        {
            All = all;
            _cells = Index(all, out _wide);
            // Only added to since the revision before (decision 4495): its group again when it holds what the new ones read.
            if (before != null && all.Count <= NearReads.WholeUpTo && before.Contains(NearReads.RelMembers(cls)) && made.All(c => c.Reads.All(k => Own(c, k) || before.Contains(k))))
            {
                Reads = before;
                return;
            }
            // A few: every reader notes what all of them read (NearReads.WholeUpTo), as one group shared by the readers (decision 2345).
            // Each one's own entity and relationships are not in it (decision 4495): one of them changed is built again, which builds
            // the readers it reaches again (NearReads.Members), and the group stands for them all by the class's stamp and its members'
            // relationships' (NearReads.RelMembers). So a part placed leaves the group as it was, and the one of the revision before is
            // taken again: the parts placed one by one no longer each keep a group of their own, every key in hundreds of them.
            var reads = new HashSet<string>();
            if (all.Count <= NearReads.WholeUpTo)
            {
                foreach (var c in all)
                    foreach (var k in c.Reads)
                        if (!Own(c, k)) reads.Add(k);
                if (all.Count > 0) reads.Add(NearReads.RelMembers(cls));
            }
            Reads = before != null && before.Count == reads.Count && reads.SetEquals(before.Keys) ? before : new ReadGroup(reads);
        }

        /// <summary>A candidate's own entity or relationships: stood for by its class's stamp and <see cref="NearReads.RelMembers"/>.</summary>
        static bool Own(Candidate c, string k) =>
            k == c.Entity.Id || (k.Length == c.Entity.Id.Length + 4 && k.StartsWith("rel:", StringComparison.Ordinal) && k.EndsWith(c.Entity.Id, StringComparison.Ordinal));

        public List<Candidate> All { get; }
        public int Count => All.Count;
        /// <summary>What working them all out read, for a few of them; empty past <see cref="NearReads.WholeUpTo"/>.</summary>
        public ReadGroup Reads { get; }

        static (long, long, long, long)? Span((Vec3 Min, Vec3 Max) b)
        {
            double x0 = Math.Floor(b.Min.X / NearReads.Size), y0 = Math.Floor(b.Min.Y / NearReads.Size), x1 = Math.Floor(b.Max.X / NearReads.Size), y1 = Math.Floor(b.Max.Y / NearReads.Size);
            if (!double.IsFinite(x0 + y0 + x1 + y1) || (x1 - x0 + 1) * (y1 - y0 + 1) > 4096) return null;
            return ((long)x0, (long)y0, (long)x1, (long)y1);
        }

        static Dictionary<(long, long), List<Candidate>> Index(List<Candidate> all, out List<Candidate> wide)
        {
            var o = new Dictionary<(long, long), List<Candidate>>();
            wide = [];
            foreach (var c in all)
            {
                if (c.Bounds is not { } b) continue;
                if (Span(b) is not var (x0, y0, x1, y1)) { wide.Add(c); continue; }
                for (var x = x0; x <= x1; x++)
                    for (var y = y0; y <= y1; y++)
                        (o.TryGetValue((x, y), out var l) ? l : o[(x, y)] = []).Add(c);
            }
            return o;
        }

        /// <summary>The cutters whose boxes may meet <paramref name="b"/>, each once; those with no box are none of them.</summary>
        public IEnumerable<Candidate> Near((Vec3 Min, Vec3 Max) b)
        {
            if (Span(b) is not var (x0, y0, x1, y1)) { foreach (var c in _cells.Values.SelectMany(l => l).Concat(_wide).Distinct()) yield return c; yield break; }
            var seen = new HashSet<Candidate>(ReferenceEqualityComparer.Instance);
            for (var x = x0; x <= x1; x++)
                for (var y = y0; y <= y1; y++)
                    if (_cells.TryGetValue((x, y), out var l))
                        foreach (var c in l) if (seen.Add(c)) yield return c;
            foreach (var c in _wide) if (seen.Add(c)) yield return c;
        }
    }
    sealed class CandidateCache(ModelStore store, long revision)
    {
        public readonly ModelStore Store = store;
        public readonly long Revision = revision;
        public readonly System.Collections.Concurrent.ConcurrentDictionary<(string, bool), Lazy<Candidates>> Lists = new();
    }
    CandidateCache? _candidates;

    /// <summary>
    /// A class's possible cutters at this revision, each with its priority, envelope and box, and what working them out read: all
    /// of the class, or (not <paramref name="whole"/>) only those with a priority or a class of their own, which are the only ones
    /// <see cref="Raised"/> can pass when the project ranks no material. Every wall built at the revision shares one list; without it each
    /// wall sorted the slabs again and rebuilt every envelope (28% of a type change on 4,440 walls, with 3,240 following).
    /// </summary>
    Candidates CandidatesOf(ModelStore store, string cls, EnvelopeProducer envelope, bool whole)
    {
        var cache = Volatile.Read(ref _candidates);
        if (cache == null || !ReferenceEquals(cache.Store, store) || cache.Revision != store.Revision)
        {
            cache = new CandidateCache(store, store.Revision);
            Volatile.Write(ref _candidates, cache);
        }
        return cache.Lists.GetOrAdd((cls, whole), _ => new Lazy<Candidates>(() =>
        {
            // The list of the revision before (docs/plan-boolean-cache.md): a candidate whose entity is the same object and whose
            // reads are all as they were is the same candidate, its envelope (a Studio solid's whole build) not made again.
            var before = !Lapin.Geometry.CacheSwitch.Off("cand") && CacheCutters && _lastCandidates.TryGetValue((cls, whole), out var last) && ReferenceEquals(last.Store, store) ? last.ById : null;
            var all = new List<Candidate>(before?.Count ?? 0);
            var byId = new Dictionary<string, (Candidate C, (ulong, ulong) Stamp)>(before?.Count ?? 0);
            // The ones made again (new or changed), for the group of the revision before to be taken again when it holds their reads.
            var made = new List<Candidate>();
            foreach (var e in store.OfClass(cls))
            {
                if (!whole && !e.Attrs.ContainsKey("cutPriority") && !e.Attrs.ContainsKey("exportAs")) continue;
                // A reference (a stored body: an imported or received column) has none of the attributes its class's envelope is
                // built from: read as its class, it would cut as a default one standing at the origin of its storey.
                if (StoredBodies.Has(e)) continue;
                if (before != null && before.TryGetValue(e.Id, out var was) && ReferenceEquals(was.C.Entity, e) && StampOf(store, was.C) == was.Stamp)
                {
                    Interlocked.Increment(ref _candidatesKept);
                    all.Add(was.C);
                    byId[e.Id] = was;
                    continue;
                }
                // What each one read, for the targets it may cut to note (only those it is near).
                var rec = new TrackingView(store);
                rec.Get(e.Id);
                var priority = PriorityOf(e, rec);
                var joins = priority == null || Materials.Joins(rec, e);
                var solid = priority != null && joins ? envelope(e, rec) : null;
                var c = new Candidate(e, priority, solid, solid != null ? Measure.Bounds(solid) : null, rec.Read, joins);
                all.Add(c);
                made.Add(c);
                if (StampOf(store, c) is { } stamp) byId[e.Id] = (c, stamp);
            }
            // The group of the revision before is still theirs when none of its candidates went (or was made again) and the new ones read
            // nothing it lacks: a part placed beside others of its kind.
            var kept = all.Count - made.Count;
            var group = before != null && kept == before.Count && _lastCandidates.TryGetValue((cls, whole), out var previous) && ReferenceEquals(previous.Store, store) ? previous.Group : null;
            var list = new Candidates(all, cls, group, made);
            _lastCandidates[(cls, whole)] = new LastCandidates(store, byId, list.Reads);
            return list;
        })).Value;
    }

    sealed record LastCandidates(ModelStore Store, Dictionary<string, (Candidate C, (ulong, ulong) Stamp)> ById, ReadGroup? Group = null);
    readonly System.Collections.Concurrent.ConcurrentDictionary<(string, bool), LastCandidates> _lastCandidates = new();
    long _candidatesKept;

    /// <summary>How many cutters' envelopes were taken from the revision before rather than made again (a test counts them).</summary>
    public long CandidatesKept => Interlocked.Read(ref _candidatesKept);

    /// <summary>A number that is the same exactly when every key of <paramref name="reads"/> stands as it did (null: one cannot be told).</summary>
    static (ulong, ulong)? StampOf(ModelStore store, HashSet<string> reads)
    {
        ulong a = (ulong)reads.Count, b = 0;
        foreach (var key in reads)
        {
            if (store.ReadStamp(key) is not { } v) return null;
            var h = KeyHash(key);
            a += ModelStore.Mix(v.A * 0x9E3779B97F4A7C15UL ^ h);
            b += ModelStore.Mix2(v.B + h * 0xC2B2AE3D27D4EB4FUL);
        }
        return (a, b);
    }

    /// <summary>The cutters' list is let go once the builds that used it are done: it holds a solid for each possible cutter.</summary>
    public void ForgetCutters() { Volatile.Write(ref _candidates, null); Volatile.Write(ref _bodyCutters, null); Volatile.Write(ref _layerCutters, null); }

    /// <summary>
    /// The cut order "by layers" (decision 1036): every element of a class that cuts, laid layer by layer (its module's
    /// <see cref="ILayeredEnvelopes"/>, else its whole envelope), each layer with its material's priority (else its element's), that
    /// reach into <paramref name="bounds"/>; the target's own, those joined to it and those of a material out of joins left out; the
    /// references cutting as their bodies stand over everything.
    /// </summary>
    public IReadOnlyList<(Solid Solid, double Priority)> ForLayers(Entity target, IModelView model, (Vec3 Min, Vec3 Max) bounds) =>
        [.. ForLayersEach(target, model, bounds).Select(x => (x.Solid, x.Priority))];

    public IReadOnlyList<(Entity? By, Solid Solid, double Priority)> ForLayersEach(Entity target, IModelView model, (Vec3 Min, Vec3 Max) bounds)
    {
        if (!CutOrder.ByLayers(model)) return [.. ForEach(target, model, bounds).Select(x => (x.By, x.Solid, double.MaxValue))];
        if (PriorityOf(target, model) is null || !Materials.Joins(model, target)) return [];
        const double eps = 1e-6;
        static bool Meets((Vec3 Min, Vec3 Max) b, (Vec3 Min, Vec3 Max) a) =>
            b.Min.X < a.Max.X - eps && b.Max.X > a.Min.X + eps && b.Min.Y < a.Max.Y - eps && b.Max.Y > a.Min.Y + eps && b.Min.Z < a.Max.Z - eps && b.Max.Z > a.Min.Z + eps;
        var o = new List<(Entity? By, Solid Solid, double Priority)>();
        // A design option's element cuts only its own option's, as in ForEach.
        var options = DesignOptions.Any(model);
        var targetOption = options ? DesignOptions.OptionOf(model, target) : null;
        bool OptionCuts(Entity by) => !options || DesignOptions.OptionOf(model, model.Get(by.Id) ?? by) is not { } theirs || theirs == targetOption;
        if (!StoredBodies.Has(target) && CutOrder.BodiesCut(model))
            foreach (var (e, solid, b) in BodyCutters(model))
                if (e.Id != target.Id && Meets(b, bounds) && OptionCuts(e)) { model.Get(e.Id); o.Add((e, solid, double.MaxValue)); }
        var joined = IsPath(target.Class) ? Joins.Of(model, target.Id).Select(r => Joins.Other(r, target.Id)).ToHashSet() : [];
        joined.UnionWith(SubtractedFrom(target, model));
        // What the list reads, for the targets it may cut to note: the classes' listings (one added or removed), and each one used.
        if (model is TrackingView tv) foreach (var cls in _cutters.Keys) tv.Read.Add(TrackingView.ClassKey(cls));
        foreach (var c in LayerCutters(model))
        {
            if (c.E.Id == target.Id || joined.Contains(c.E.Id) || !Meets(c.Bounds, bounds) || !OptionCuts(c.E)) continue;
            model.Get(c.E.Id);
            foreach (var (solid, priority, b) in c.Layers) if (Meets(b, bounds)) o.Add((c.E, solid, priority));
        }
        return o;
    }

    sealed record LayerCutter(Entity E, (Vec3 Min, Vec3 Max) Bounds, List<(Solid Solid, double Priority, (Vec3 Min, Vec3 Max) Bounds)> Layers);
    sealed record LayerCutterList(object Model, long Revision, List<LayerCutter> All);
    LayerCutterList? _layerCutters;

    /// <summary>Every element of a class that cuts, laid layer by layer with its layers' priorities: found once per revision of the model read.</summary>
    List<LayerCutter> LayerCutters(IModelView model)
    {
        IModelView plain = model is TrackingView { Inner: ModelStore s } ? s : model;
        if (Volatile.Read(ref _layerCutters) is { } c && ReferenceEquals(c.Model, plain) && c.Revision == plain.Revision) return c.All;
        var table = CutOrder.MaterialsOf(plain);
        var layered = All<ILayeredEnvelopes>();
        var all = new List<LayerCutter>();
        foreach (var (cls, (_, envelope)) in _cutters)
        {
            if (envelope == null) continue;
            foreach (var e in plain.OfClass(cls))
            {
                if (StoredBodies.Has(e) || PriorityOf(e, plain) is not { } own || !Materials.Joins(plain, e)) continue;
                IReadOnlyList<(Solid Solid, string? Material)>? layers = null;
                foreach (var l in layered) if ((layers = l.Layers(e, plain)) != null) break;
                if (layers == null) layers = envelope(e, plain) is { } whole ? [(whole, null)] : [];
                var list = new List<(Solid, double, (Vec3, Vec3))>();
                // Two materials ranked alike: the element's class decides (a floor's concrete over a wall's brick of the same rank, as
                // Archicad cuts them), a thousandth so it never outweighs a step of the materials' own.
                var tie = (ClassPriority(e.Class, plain) ?? 0) / 1000.0;
                foreach (var (solid, material) in layers)
                    if (Measure.Bounds(solid) is { } b)
                        list.Add((solid, (material != null && Json.Number(table?[material]) is { } p ? p : own) + tie, b));
                if (list.Count == 0) continue;
                var box = (new Vec3(list.Min(x => x.Item3.Item1.X), list.Min(x => x.Item3.Item1.Y), list.Min(x => x.Item3.Item1.Z)),
                    new Vec3(list.Max(x => x.Item3.Item2.X), list.Max(x => x.Item3.Item2.Y), list.Max(x => x.Item3.Item2.Z)));
                all.Add(new LayerCutter(e, box, list));
            }
        }
        Volatile.Write(ref _layerCutters, new LayerCutterList(plain, plain.Revision, all));
        return all;
    }

    sealed record BodyCutterList(object Model, long Revision, List<(Entity E, Solid Solid, (Vec3 Min, Vec3 Max) Bounds)> All);
    BodyCutterList? _bodyCutters;
    /// <summary>One solid of a body's parts, their faces together, their corners welded where they stand (to a micrometre).</summary>
    static Solid? Whole(IReadOnlyList<Solid> parts)
    {
        var vs = new List<Vec3>();
        var at = new Dictionary<(long, long, long), int>();
        int I(Vec3 v)
        {
            var k = ((long)Math.Round(v.X * 1e6), (long)Math.Round(v.Y * 1e6), (long)Math.Round(v.Z * 1e6));
            if (!at.TryGetValue(k, out var i)) { at[k] = i = vs.Count; vs.Add(v); }
            return i;
        }
        var fs = new List<Face>();
        foreach (var p in parts)
        {
            var map = p.Vertices.Select(I).ToArray();
            int[] Ring(int[] r) => [.. r.Select(i => map[i])];
            fs.AddRange(p.Faces.Select(f => f with { Outer = Ring(f.Outer), Holes = [.. f.Holes.Select(Ring)] }));
        }
        return fs.Count > 0 ? new Solid([.. vs], [.. fs], StoredBodies.CutterTag) : null;
    }

    /// <summary>A stored body's whole solid, once for as long as its first part is the same solid.</summary>
    static readonly System.Runtime.CompilerServices.ConditionalWeakTable<Solid, System.Runtime.CompilerServices.StrongBox<Solid?>> _bodyWhole = [];

    static bool Closed(Solid s) => StoredBodies.Watertight(s.Faces.SelectMany(f => f.Holes.Prepend(f.Outer)).Select(r => r.Select(i => s.Vertices[i]).ToArray()));

    /// <summary>A stored body's part's box, once for as long as it is the same solid (the edit's views find them again for each element).</summary>
    static readonly System.Runtime.CompilerServices.ConditionalWeakTable<Solid, System.Runtime.CompilerServices.StrongBox<(Vec3 Min, Vec3 Max)?>> _bodyBounds = [];

    /// <summary>
    /// The references cutting as their bodies stand (<see cref="StoredBodies.CutsKey"/>, decision 1008), each its body as one solid with
    /// its box: found once per revision of the model read (every element built at it shares the list), none at all unless the cut order
    /// says the project has some (<see cref="CutOrder.BodiesCut"/>: a source's translator marks it; a project without them never looks).
    /// </summary>
    IReadOnlyList<(Entity E, Solid Solid, (Vec3 Min, Vec3 Max) Bounds)> BodyCutters(IModelView model)
    {
        IModelView plain = model is TrackingView { Inner: ModelStore s } ? s : model;
        if (Volatile.Read(ref _bodyCutters) is { } c && ReferenceEquals(c.Model, plain) && c.Revision == plain.Revision) return c.All;
        var all = new List<(Entity, Solid, (Vec3, Vec3))>();
        foreach (var e in CutOrder.BodiesCut(plain) ? plain.AnyOrder : [])
        {
            if (!StoredBodies.Cuts(e) || StoredBodies.Geometry(e, plain, this) is not { Parts.Count: > 0 } g) continue;
            // Its parts are its faces by surface (a stored body keeps a part per material): together they are its solid. Only a
            // closed one cuts: one open shell makes the boolean refuse the whole cut.
            var whole = _bodyWhole.GetValue(g.Parts[0].Solid, _ => new(Whole(g.Parts.Select(p => p.Solid).ToList()))).Value;
            if (whole != null && _bodyBounds.GetValue(whole, x => new(Closed(x) ? Measure.Bounds(x) : null)).Value is { } b) all.Add((e, whole, b));
        }
        Volatile.Write(ref _bodyCutters, new BodyCutterList(plain, plain.Revision, all));
        return all;
    }

    /// <summary>Whether a class ranks in the cut order but cuts by provision openings (MEP runs, decision 293): its edits build again the hosts near it (decision 296).</summary>
    public bool CutsByProvisions(string ifcClass) => _cutters.TryGetValue(ifcClass, out var c) && c.Envelope == null;
    public Solid? EnvelopeOf(Entity element, IModelView model) => _cutters.TryGetValue(element.Class, out var c) ? c.Envelope?.Invoke(element, model) : null;

    public IReadOnlyList<T> All<T>() where T : class => _services.Where(s => s.Contract == typeof(T)).Select(s => (T)s.Implementation).ToList();

    /// <summary>The module that registered <paramref name="implementation"/> as a service; null for one the platform added itself.</summary>
    public string? ModuleOf(object implementation) => _services.FirstOrDefault(s => ReferenceEquals(s.Implementation, implementation)).Module;

    /// <summary>What an extension's <c>Register</c> asks for, kept until it returns (docs/plan-extension-modules.md §2.1, step 5).</summary>
    sealed class RecordingRegistry : IModuleRegistry
    {
        public readonly List<Action<IModuleRegistry>> Calls = [];
        public void Class(ClassDescriptor descriptor) => Calls.Add(r => r.Class(descriptor));
        public void Command(string name, string label, CommandHandler handler) => Calls.Add(r => r.Command(name, label, handler));
        public void Query(string name, QueryHandler handler) => Calls.Add(r => r.Query(name, handler));
        public void Geometry(string ifcClass, GeometryProducer producer) => Calls.Add(r => r.Geometry(ifcClass, producer));
        public void Quantities(string ifcClass, QuantityProducer producer) => Calls.Add(r => r.Quantities(ifcClass, producer));
        public void Cutter(string ifcClass, int priority, EnvelopeProducer? envelope) => Calls.Add(r => r.Cutter(ifcClass, priority, envelope));
        public void PathElement(string ifcClass, PathFrame frame) => Calls.Add(r => r.PathElement(ifcClass, frame));
        public void Catalog(string name, JsonNode data) => Calls.Add(r => r.Catalog(name, data));
        public void Service<T>(T implementation) where T : class => Calls.Add(r => r.Service(implementation));
        public void Override(string command, CommandOverride handler) => Calls.Add(r => r.Override(command, handler));
        public void OverrideQuery(string query, QueryOverride handler) => Calls.Add(r => r.OverrideQuery(query, handler));
        public void HostOnly(string name) => Calls.Add(r => r.HostOnly(name));
        public void Alias(string name, string target, Func<JsonObject, JsonObject>? map = null) => Calls.Add(r => r.Alias(name, target, map));
    }

    /// <summary>
    /// Registers a module's additions. With <paramref name="undo"/> it registers an extension's: each addition leaves how to take it
    /// back, names must be under the extension's own id, and overrides are refused.
    /// </summary>
    sealed class Registry(ModuleCatalog c, string module, List<Action>? undo = null) : IModuleRegistry
    {
        bool Extension => undo != null;

        string Qualified(string name)
        {
            var q = name.Contains('.') ? name : $"{module}.{name}";
            if (Extension && !q.StartsWith(module + ".", StringComparison.Ordinal)) throw new InvalidOperationException($"The extension „{module}” names „{name}” outside its own id.");
            return q;
        }

        void Set<TKey, TValue>(Dictionary<TKey, TValue> d, TKey key, TValue value) where TKey : notnull
        {
            if (undo != null)
            {
                if (d.TryGetValue(key, out var old)) undo.Add(() => d[key] = old);
                else undo.Add(() => d.Remove(key));
            }
            d[key] = value;
        }

        public void Class(ClassDescriptor d)
        {
            if (c._classes.TryGetValue(d.Class, out var owner)) throw new InvalidOperationException($"{d.Class} is owned by „{owner.Module}”; „{module}” cannot own it too.");
            if (module != CoreModule.ModuleId && CoreModule.Owns(d.Class)) throw new InvalidOperationException($"{d.Class} belongs to the platform.");
            Set(c._classes, d.Class, (d, module));
            // Drawn in plan by its symbols whatever its height, on site plans as the site (contract 1.3): taken out again when the
            // module's registration fails, as everything else it registered.
            if (d.PlanBySymbol)
            {
                if (Lapin.Drawing.Views.Generator.SymbolicInPlan.Add(d.Class)) undo?.Add(() => Lapin.Drawing.Views.Generator.SymbolicInPlan.Remove(d.Class));
                if (SitePlans.SiteClasses.Add(d.Class)) undo?.Add(() => SitePlans.SiteClasses.Remove(d.Class));
            }
        }

        public void Command(string name, string label, CommandHandler handler)
        {
            var q = Qualified(name);
            if (c._commands.ContainsKey(q)) throw new InvalidOperationException($"Command {q} is registered twice.");
            // An extension's command refuses a guest's call however it is reached (a batch's step, a table import's row, another
            // command's), behind the dispatcher's own refusal (EngineDispatcher.ExtensionCommand, decision 1005).
            if (Extension)
            {
                var inner = handler;
                handler = (ctx, a) => HostFiles.GuestCall ? throw new CommandException(GuestRefused) : inner(ctx, a);
            }
            Set(c._commands, q, new CommandEntry(q, label, module, handler));
        }

        public void Query(string name, QueryHandler handler)
        {
            var q = Qualified(name);
            if (c._queries.ContainsKey(q)) throw new InvalidOperationException($"Query {q} is registered twice.");
            Set(c._queries, q, handler);
        }

        public void Geometry(string ifcClass, GeometryProducer producer)
        {
            if (c.OwnerOf(ifcClass) != module) throw new InvalidOperationException($"„{module}” builds the geometry of {ifcClass}, which it does not own.");
            Set(c._geometry, ifcClass, producer);
        }

        public void Quantities(string ifcClass, QuantityProducer producer)
        {
            if (c.OwnerOf(ifcClass) != module) throw new InvalidOperationException($"„{module}” measures {ifcClass}, which it does not own.");
            Set(c._quantities, ifcClass, producer);
        }

        public void Cutter(string ifcClass, int priority, EnvelopeProducer? envelope)
        {
            if (c.OwnerOf(ifcClass) != module) throw new InvalidOperationException($"„{module}” gives cut priorities to {ifcClass}, which it does not own.");
            Set(c._cutters, ifcClass, (priority, envelope));
        }

        public void PathElement(string ifcClass, PathFrame frame)
        {
            if (c.OwnerOf(ifcClass) != module) throw new InvalidOperationException($"„{module}” makes {ifcClass} a path element, which it does not own.");
            Set(c._paths, ifcClass, frame);
        }

        public void Catalog(string name, JsonNode data) => Set(c._catalogs, Qualified(name), data);

        public void Service<T>(T implementation) where T : class
        {
            // A keyed service (a 3D format, contract 1.2) is one per key: a second, from this module or another, is refused.
            if (implementation is IKeyedService keyed
                && c._services.FirstOrDefault(s => s.Contract == typeof(T) && s.Implementation is IKeyedService k && k.Key == keyed.Key) is { Implementation: not null } clash)
                throw new InvalidOperationException($"The {keyed.What} „{keyed.Key}” is registered already, by „{clash.Module ?? CoreModule.ModuleId}”; „{module}” cannot register it too.");
            // Undone last-first, so the index still holds this one.
            var at = c._services.Count;
            c._services.Add((typeof(T), implementation, module));
            undo?.Add(() => c._services.RemoveAt(at));
        }

        public void Override(string command, CommandOverride handler) => (Extension ? throw NoOverride(command) : c._pending).Add((new OverrideInfo("command", Full(command, "command"), module), handler));

        public void OverrideQuery(string query, QueryOverride handler) => (Extension ? throw NoOverride(query) : c._pending).Add((new OverrideInfo("query", Full(query, "query"), module), handler));

        public void HostOnly(string name)
        {
            if (string.IsNullOrWhiteSpace(name) || name == ".") throw new InvalidOperationException($"„{module}” keeps to the host a query or command with no name.");
            // A namespace ("convergeifc.") is qualified as a name is: an extension's under its own id.
            var q = Qualified(name);
            Set(c._hostOnly, q, module);
        }

        public void Alias(string name, string target, Func<JsonObject, JsonObject>? map = null)
        {
            var q = Qualified(name);
            if (c._commands.ContainsKey(q) || c._queries.ContainsKey(q)) throw new InvalidOperationException($"„{q}” is registered already: it cannot also be an alias.");
            // The target looked up when the alias runs, so an override of it applies to the old name too.
            JsonObject Args(JsonObject a) => map?.Invoke(a) ?? a;
            if (c._commands.TryGetValue(target, out var t))
                Set(c._commands, q, new CommandEntry(q, t.Label, module, (ctx, a) => c._commands[target].Handler(ctx, Args(a))));
            else if (c._queries.ContainsKey(target))
                Set(c._queries, q, (ctx, a) => c._queries[target](ctx, Args(a)));
            else throw new InvalidOperationException($"„{module}” makes „{q}” an alias of „{target}”, which is not registered (yet): register the alias after it.");
            Set(c._aliases, q, target);
        }

        InvalidOperationException NoOverride(string name) => new($"The extension „{module}” overrides „{name}”: extensions override nothing of other modules yet.");

        string Full(string name, string kind) => name.Contains('.') ? name
            : throw new InvalidOperationException($"„{module}” overrides the {kind} „{name}”: name it in full, with its module („architecture.addWall”).");
    }
}
