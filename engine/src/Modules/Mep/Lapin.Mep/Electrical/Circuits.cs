using System.Numerics;
using System.Text;
using System.Text.Json.Nodes;
using Lapin.Model;
using Lapin.Platform;

namespace Lapin.Mep;

/// <summary>
/// Electrical circuits as records of their own (forum topic 451, post 7; docs/plan-mep-circuits.md, decisions 3696–3700). A circuit is an
/// entity of class IfcDistributionCircuit: its name, the electrical system it belongs to (<c>systemId</c>: a system such as Kitchen holds
/// several), the board it leaves (<c>boardId</c>; none: the board its runs reach) and its own data (use, phases, nominal voltage, cos φ,
/// demand factor, cable, drop limit, installation, protective device). A run carries any number of circuits (<c>circuits</c>, a list
/// of ids on the run); a device or a node is assigned to one (<c>circuitId</c>; a device in a mounting box without its own takes its
/// box's). Everything else is derived on every ask (<see cref="ElectricalCalc"/>): its runs, its length, its loads, its current, its
/// voltage drop along its own runs. Where no record exists a board's outgoing runs still start derived circuits as before.
/// </summary>
public static class Circuits
{
    public const string Class = "IfcDistributionCircuit";
    /// <summary>A run's circuits (a list of record ids).</summary>
    public const string RunKey = "circuits";
    /// <summary>A node's or device's circuit (a record's id).</summary>
    public const string NodeKey = "circuitId";
    /// <summary>The home run a record was made from (an older project's, or <c>mep.createCircuit {fromRunId}</c>): its device's GlobalId is derived from it.</summary>
    public const string LegacyHomeKey = "legacyHome";

    /// <summary>A circuit's own data, each over its system's values.</summary>
    public static readonly string[] DataKeys = ["use", "phases", "voltage", "cosPhi", "demandFactor", "section", "conductor", "dropLimit", "method", "grouped", "ambient", "protection", "rated", "curve", "breaking", "residual"];
    /// <summary>What a derived circuit's home run held of its circuit: its name and its data.</summary>
    public static readonly string[] HomeKeys = ["circuit", "use", "phases", "cosPhi", "demandFactor", "section", "conductor", "dropLimit", "method", "grouped", "ambient", "protection", "rated", "curve", "breaking", "residual"];
    /// <summary>What a run has of its own: its cable while it carries one circuit, how it is laid for every circuit on it.</summary>
    public static readonly string[] RunOwnKeys = ["section", "conductor", "method", "grouped", "ambient"];

    public static bool IsCircuit(Entity e) => e.Class == Class;
    public static IEnumerable<Entity> All(IModelView m) => m.OfClass(Class);

    /// <summary>The ids a run lists, as written (a deleted circuit's left for <see cref="Index"/> to skip).</summary>
    public static List<string> Listed(Entity run) =>
        run.Attrs[RunKey] is JsonArray a ? [.. a.Select(n => n is JsonValue v && v.TryGetValue<string>(out var s) ? s : null).OfType<string>().Distinct()] : [];

    /// <summary>
    /// The circuits as one ask reads them: the live records, each run's circuits and each circuit's runs, the nodes each circuit's runs
    /// end on, the loads assigned to each, and each record's board.
    /// </summary>
    public sealed class Index
    {
        readonly IModelView m;
        public readonly Dictionary<string, Entity> Records = [];
        readonly Dictionary<string, List<string>> runCircuits = [];
        readonly Dictionary<string, List<Entity>> circuitRuns = [];
        readonly Dictionary<string, HashSet<string>> touch = [];
        readonly Dictionary<string, List<Entity>> assigned = [];
        readonly Dictionary<string, Entity?> boards = [];
        static readonly HashSet<string> None = [];

        Index(IModelView m)
        {
            this.m = m;
            foreach (var c in All(m)) Records[c.Id] = c;
            if (Records.Count == 0) return;
            foreach (var run in Runs.All(m).OrderBy(r => m.Order(r.Id)))
            {
                var ids = Listed(run).Where(Records.ContainsKey).ToList();
                if (ids.Count == 0) continue;
                runCircuits[run.Id] = ids;
                foreach (var id in ids)
                {
                    if (!circuitRuns.TryGetValue(id, out var list)) circuitRuns[id] = list = [];
                    list.Add(run);
                }
                foreach (var end in new[] { "start", "end" })
                    if (Runs.EndOf(m, run, end)?.NodeId is { } node)
                    {
                        if (!touch.TryGetValue(node, out var set)) touch[node] = set = [];
                        set.UnionWith(ids);
                    }
            }
            foreach (var n in Nodes.All(m))
                if (AssignedOf(n) is { } c)
                {
                    if (!assigned.TryGetValue(c, out var list)) assigned[c] = list = [];
                    list.Add(n);
                }
        }

        public static Index Of(IModelView m) => new(m);

        /// <summary>A node's circuit: its own (a live record), else its box's when it is in one.</summary>
        public string? AssignedOf(Entity node) => Records.Count == 0 ? null : AssignedId(m, node);

        /// <summary>A node's circuit as <see cref="AssignedOf"/> reads it, without an index.</summary>
        public static string? AssignedId(IModelView m, Entity node)
        {
            if (node.Str(NodeKey) is { } own && m.Get(own) is { Class: Class }) return own;
            return Frames.FrameOf(m, node.Id) is { } frame && frame.Str(NodeKey) is { } boxed && m.Get(boxed) is { Class: Class } ? boxed : null;
        }

        public bool Carries(string runId) => runCircuits.ContainsKey(runId);
        public bool CarriesCircuit(string runId, string circuitId) => runCircuits.TryGetValue(runId, out var ids) && ids.Contains(circuitId);
        public IReadOnlyList<string> CircuitsOn(string runId) => runCircuits.TryGetValue(runId, out var ids) ? ids : [];
        public List<Entity> RunsOf(string circuitId) => circuitRuns.TryGetValue(circuitId, out var runs) ? runs : [];
        /// <summary>The circuits whose runs end on a node.</summary>
        public IReadOnlySet<string> Touch(string nodeId) => touch.TryGetValue(nodeId, out var set) ? set : None;
        public IReadOnlyList<Entity> AssignedTo(string circuitId) => assigned.TryGetValue(circuitId, out var list) ? list : [];

        /// <summary>
        /// The board a record leaves: its own (<c>boardId</c>, a board), else the board one of its runs is drawn from (its start on it),
        /// else one its runs end on; null when its runs reach none.
        /// </summary>
        public Entity? BoardOf(Entity rec)
        {
            if (boards.TryGetValue(rec.Id, out var known)) return known;
            Entity? found = rec.Str("boardId") is { } own && m.Get(own) is { } b && ElectricalCalc.IsBoard(b) ? b : null;
            if (found == null)
            {
                var ends = RunsOf(rec.Id).SelectMany(r => new[] { "start", "end" }.Select(e => (e, Runs.EndOf(m, r, e)?.NodeId))).ToList();
                found = ends.Where(x => x.e == "start").Concat(ends.Where(x => x.e == "end"))
                    .Select(x => x.NodeId is { } id ? m.Get(id) : null).FirstOrDefault(x => x != null && ElectricalCalc.IsBoard(x));
            }
            return boards[rec.Id] = found;
        }

        /// <summary>The records a board feeds, by name.</summary>
        public IEnumerable<Entity> RecordsOfBoard(string boardId) =>
            Records.Values.Where(r => BoardOf(r)?.Id == boardId).OrderBy(r => r.Name, StringComparer.Ordinal).ThenBy(r => r.Id, StringComparer.Ordinal);
    }

    /// <summary>
    /// The GlobalId the IFC export derives for an id and a key (<c>Step.Guid</c>: MD5 of "seed\nkey" in IFC's base 64), here so a
    /// circuit record made from a derived circuit keeps the GlobalId the circuit was exported with (<c>Step.Guid("lapin", "home/circuit")</c>).
    /// </summary>
    public static string LegacyGid(string seed, string key)
    {
        const string chars = "0123456789ABCDEFGHIJKLMNOPQRSTUVWXYZabcdefghijklmnopqrstuvwxyz_$";
        var bytes = System.Security.Cryptography.MD5.HashData(Encoding.UTF8.GetBytes(seed + "\n" + key));
        var n = new BigInteger(bytes, isUnsigned: true, isBigEndian: true);
        var c = new char[22];
        for (var i = 21; i >= 0; i--) { c[i] = chars[(int)(n % 64)]; n /= 64; }
        return new string(c);
    }

    /// <summary>The next free name: C1, C2… (unique among the project's circuits).</summary>
    public static string NextName(IModelView m)
    {
        var taken = All(m).Select(c => c.Name).ToHashSet(StringComparer.OrdinalIgnoreCase);
        for (var i = 1; ; i++) if (!taken.Contains($"C{i}")) return $"C{i}";
    }

    public static Entity Require(IModelView m, string? id) =>
        m.Get(id ?? "") is { Class: Class } c ? c : throw new CommandException("Which circuit? (circuitId; mep.createCircuit makes one.)");

    static Entity ElectricalSystem(IModelView m, string? id)
    {
        var s = Systems.Require(m, id);
        if (Systems.Service(s) != Services.Electrical) throw new CommandException($"„{s.Name}” is not an electrical system: a circuit belongs to an electrical one.");
        return s;
    }

    static Entity Board(IModelView m, string id) =>
        m.Get(id) is { } b && ElectricalCalc.IsBoard(b) ? b : throw new CommandException("A circuit's board is a node of role panel (a consumer unit or distribution board).");

    /// <summary>A circuit record in an electrical system, named (or the next free name), leaving a board when one is given.</summary>
    public static Entity Create(ICommandContext ctx, Entity system, string? name, string? boardId, string? id = null)
    {
        var attrs = new JsonObject { ["systemId"] = system.Id };
        if (boardId != null) attrs["boardId"] = Board(ctx.Model, boardId).Id;
        var rec = new Entity(id ?? ctx.NewId(), Class, name?.Trim() is { Length: > 0 } n ? n : NextName(ctx.Model), attrs);
        ctx.Add(rec);
        return rec;
    }

    /// <summary>Runs carry the circuit (added to their list), nodes and devices take it (a board is refused: it feeds circuits).</summary>
    public static void Assign(ICommandContext ctx, Entity circuit, IEnumerable<string> ids)
    {
        foreach (var id in ids)
        {
            var e = ctx.Model.Get(id) ?? throw Refusal.Gone(id, detail: $"There is no element {id}.");
            if (Runs.IsRun(e))
            {
                if (Runs.SystemOf(ctx.Model, e) is not { } sys || Systems.Service(sys) != Services.Electrical) throw new CommandException($"„{e.Name}” is not an electrical run: only cables carry circuits.");
                var list = Listed(e);
                if (list.Contains(circuit.Id)) continue;
                var attrs = e.CloneAttrs();
                attrs[RunKey] = new JsonArray([.. list.Append(circuit.Id).Select(x => (JsonNode)x)]);
                ctx.Replace(e.With(attrs: attrs));
            }
            else if (Nodes.IsNode(e))
            {
                if (ElectricalCalc.IsBoard(e)) throw new CommandException($"„{e.Name}” is a board: it feeds circuits (mep.setCircuit boardId), it is not a load of one.");
                if (e.Str(NodeKey) == circuit.Id) continue;
                var attrs = e.CloneAttrs();
                attrs[NodeKey] = circuit.Id;
                ctx.Replace(e.With(attrs: attrs));
            }
            else throw new CommandException($"„{e.Name}” is neither a run nor a device: a circuit takes runs, devices and boxes.");
        }
    }

    /// <summary>Runs let go of the circuit (every circuit without one), nodes and devices of theirs.</summary>
    public static void Unassign(ICommandContext ctx, IEnumerable<string> ids, string? circuitId)
    {
        foreach (var id in ids)
        {
            var e = ctx.Model.Get(id) ?? throw Refusal.Gone(id, detail: $"There is no element {id}.");
            if (Runs.IsRun(e))
            {
                var list = Listed(e);
                var rest = circuitId == null ? [] : list.Where(x => x != circuitId).ToList();
                if (rest.Count == list.Count) continue;
                var attrs = e.CloneAttrs();
                if (rest.Count == 0) attrs.Remove(RunKey); else attrs[RunKey] = new JsonArray([.. rest.Select(x => (JsonNode)x)]);
                ctx.Replace(e.With(attrs: attrs));
            }
            else if (e.Str(NodeKey) is { } own && (circuitId == null || own == circuitId))
            {
                var attrs = e.CloneAttrs();
                attrs.Remove(NodeKey);
                ctx.Replace(e.With(attrs: attrs));
            }
        }
    }

    /// <summary>
    /// A derived circuit made a record (decision 3697): the record (its id the GlobalId the circuit was exported with when free, else
    /// <paramref name="id"/>), its name and data moved off its home run, its runs listing it, its loads assigned to it (a box's devices
    /// one by one); and the entities so changed, each read through <paramref name="current"/> (an upgrade's list, a command's model).
    /// </summary>
    public static (Entity Record, List<Entity> Changed) Promoted(IModelView m, CircuitResult c, Func<string, Entity?> current, string id)
    {
        var home = current(c.Id) ?? throw new CommandException("The circuit's home run is gone.");
        var attrs = new JsonObject { ["systemId"] = c.SystemId, [LegacyHomeKey] = home.Id };
        if (c.BoardId.Length > 0) attrs["boardId"] = c.BoardId;
        var homeAttrs = home.CloneAttrs();
        foreach (var k in HomeKeys)
        {
            if (k != "circuit" && homeAttrs[k] is { } v) attrs[k] = v.DeepClone();
            homeAttrs.Remove(k);
        }
        var rec = new Entity(id, Class, c.Name, attrs);
        var changed = new Dictionary<string, Entity> { [home.Id] = home.With(attrs: homeAttrs) };
        Entity Now(string x) => changed.TryGetValue(x, out var e) ? e : current(x)!;
        foreach (var r in c.Runs)
        {
            if (current(r.RunId) is null) continue;
            var run = Now(r.RunId);
            var list = Listed(run);
            if (list.Contains(rec.Id)) continue;
            var a = run.CloneAttrs();
            a[RunKey] = new JsonArray([.. list.Append(rec.Id).Select(x => (JsonNode)x)]);
            changed[run.Id] = run.With(attrs: a);
        }
        void Give(Entity n)
        {
            if (n.Str(NodeKey) is { } own && current(own) is { Class: Class }) return;
            var a = n.CloneAttrs();
            a[NodeKey] = rec.Id;
            changed[n.Id] = n.With(attrs: a);
        }
        foreach (var lid in c.Loads)
        {
            if (current(lid) is not { } load || ElectricalCalc.IsBoard(load)) continue;
            if (Frames.IsFrame(load))
            {
                foreach (var d in Frames.DevicesIn(m, load))
                    if (current(d.Id) is { } dev && ElectricalCalc.Load(m, dev) > 0) Give(Now(dev.Id));
            }
            else Give(Now(load.Id));
        }
        return (rec, [.. changed.Values]);
    }

    /// <summary>The derived circuit whose home run this is (a run leaving a board that carries no record), if any.</summary>
    static CircuitResult? DerivedHome(IModelView m, string runId) =>
        ElectricalCalc.Network(m).Circuits.TryGetValue(runId, out var c) && !c.Record ? c : null;

    /// <summary>A derived circuit made a record in a command: one step with the rest of the command.</summary>
    public static Entity Promote(ICommandContext ctx, CircuitResult c)
    {
        var legacy = LegacyGid("lapin", c.Id + "/circuit");
        var (rec, changed) = Promoted(ctx.Model, c, ctx.Model.Get, ctx.Model.Get(legacy) == null ? legacy : ctx.NewId());
        ctx.Add(rec);
        foreach (var e in changed) ctx.Replace(e);
        return ctx.Model.Get(rec.Id)!;
    }

    /// <summary>The data a command gives (null: the system's again), checked, onto <paramref name="attrs"/>; only <paramref name="keys"/>.</summary>
    static void SetData(JsonObject attrs, JsonObject a, ElectricalSettings settings, IEnumerable<string> keys)
    {
        var only = keys.ToHashSet();
        void Set(string key, Func<JsonNode, JsonNode?> check)
        {
            if (!only.Contains(key) || !a.ContainsKey(key)) return;
            if (a[key] is not { } v) { attrs.Remove(key); return; }
            attrs[key] = check(v);
        }
        JsonNode Num(JsonNode v, double min, double max, string what) => Json.Number(v) is { } d && d >= min && d <= max ? d : throw new CommandException($"{what} is between {min} and {max}.");
        Set("circuit", v => (string?)v is { } t ? t.Trim() : throw new CommandException("A circuit's name is a text."));
        Set("use", v => (string?)v is { } u && ElectricalCalc.Uses.Contains(u) ? u : throw new CommandException("A circuit's use is lighting, power or other."));
        Set("phases", v => Json.Number(v) is 1 or 3 ? Json.Number(v) : throw new CommandException("A circuit is single phase (1) or three phase (3)."));
        Set("voltage", v => Num(v, 1, 100000, "The nominal voltage (V)"));
        Set("cosPhi", v => Num(v, 0.1, 1, "cos φ"));
        Set("demandFactor", v => Num(v, 0.01, 1, "The demand factor"));
        Set("section", v => Num(v, 0.5, 400, "The cross-section (mm²)"));
        Set("conductor", v => (string?)v is { } c && ElectricalCalc.Conductors.Contains(c) ? c : throw new CommandException("A conductor is copper or aluminium."));
        Set("dropLimit", v => Num(v, 0.1, 20, "The voltage drop limit (%)"));
        Set("method", v => (string?)v is { } mt && settings.Methods.Any(x => x.Name == mt) ? mt
            : throw new CommandException($"An installation method of the system: {string.Join(", ", settings.Methods.Select(x => x.Name))}."));
        Set("grouped", v => Json.Number(v) is { } g && g >= 1 && g <= 100 && g == Math.Floor(g) ? g : throw new CommandException("The circuits laid together are a whole number from 1 to 100."));
        Set("ambient", v => Num(v, -40, 90, "The ambient temperature (°C)"));
        Set("protection", v => (string?)v is { } k && Protection.Kinds.Contains(k) ? k : throw new CommandException("A protective device is mcb, rcbo or fuse."));
        Set("rated", v => Num(v, 0.1, 5000, "The rated current In (A)"));
        Set("curve", v => (string?)v is { } c && Protection.Curves.Contains(c) ? c : throw new CommandException($"A curve or class is one of {string.Join(", ", Protection.Curves)}."));
        Set("breaking", v => Num(v, 0.1, 200, "The breaking capacity (kA)"));
        Set("residual", v => Num(v, 1, 3000, "The residual current (mA)"));
    }

    /// <summary>A record's data, name and board set from a command's arguments (each key given; null: the system's again, no board).</summary>
    static void SetRecord(ICommandContext ctx, Entity rec, JsonObject a)
    {
        var system = ctx.Model.Get(rec.Str("systemId") ?? "") is { Class: Systems.Class } s ? s : null;
        var attrs = rec.CloneAttrs();
        SetData(attrs, a, system != null ? ElectricalSettings.Of(system) : ElectricalSettings.Default, DataKeys);
        if (a.ContainsKey("boardId"))
        {
            if ((string?)a["boardId"] is { Length: > 0 } b) attrs["boardId"] = Board(ctx.Model, b).Id;
            else attrs.Remove("boardId");
        }
        var name = (string?)a["name"] ?? (string?)a["circuit"];
        if ((a.ContainsKey("name") || a.ContainsKey("circuit")) && string.IsNullOrWhiteSpace(name)) throw new CommandException("A circuit has a name.");
        ctx.Replace(rec.With(name: name?.Trim(), attrs: attrs));
    }

    static bool AnyOf(JsonObject a, IEnumerable<string> keys) => keys.Any(a.ContainsKey);

    public static void Register(IModuleRegistry r)
    {
        r.Class(new(Class, "Electrical circuit",
        [
            new("systemId", "System", "ref", ReadOnly: true),
            new("boardId", "Board", "ref", ReadOnly: true),
        ], "#ef6c00", Kind: "resource", Template: false));

        // {systemId, name?, boardId?, ids?, fromRunId?, use?, phases?, voltage?, …}: a circuit record in an electrical system, the runs and devices
        // given assigned to it; with fromRunId, the derived circuit whose home run that is becomes the record (its data and GlobalId kept).
        r.Command("createCircuit", "New circuit", (ctx, a) =>
        {
            Entity rec;
            if ((string?)a["fromRunId"] is { } home)
            {
                var c = DerivedHome(ctx.Model, home) ?? throw new CommandException("That run starts no circuit of its own: a run leaving a board that carries no circuit does.");
                rec = Promote(ctx, c);
                if ((string?)a["systemId"] is { } sid && sid != rec.Str("systemId"))
                {
                    var attrs = rec.CloneAttrs();
                    attrs["systemId"] = ElectricalSystem(ctx.Model, sid).Id;
                    ctx.Replace(rec.With(attrs: attrs));
                }
            }
            else rec = Create(ctx, ElectricalSystem(ctx.Model, (string?)a["systemId"]), (string?)a["name"], (string?)a["boardId"]);
            Assign(ctx, ctx.Model.Get(rec.Id)!, Args.Ids(a));
            rec = ctx.Model.Get(rec.Id)!;
            if (AnyOf(a, DataKeys) || a.ContainsKey("name")) SetRecord(ctx, rec, a);
            return new JsonObject { ["id"] = rec.Id };
        });

        // {id}: the circuit gone, its runs and devices let go of it; one step.
        r.Command("deleteCircuit", "Delete circuit", (ctx, a) =>
        {
            var rec = Require(ctx.Model, (string?)a["id"] ?? (string?)a["circuitId"]);
            var holders = Runs.All(ctx.Model).Where(x => Listed(x).Contains(rec.Id)).Select(x => x.Id)
                .Concat(Nodes.All(ctx.Model).Where(n => n.Str(NodeKey) == rec.Id).Select(n => n.Id)).ToList();
            Unassign(ctx, holders, rec.Id);
            ctx.Remove(rec.Id);
            return null;
        });

        // {circuitId, ids}: the runs carry the circuit (with the others they carry), the devices, boxes and nodes take it.
        r.Command("assignCircuit", "Assign to circuit", (ctx, a) =>
        {
            var rec = Require(ctx.Model, (string?)a["circuitId"]);
            var ids = Args.Ids(a);
            if (ids.Count == 0) throw new CommandException("Which runs or devices? (ids)");
            Assign(ctx, rec, ids);
            return null;
        });

        // {ids, circuitId?}: the runs let go of the circuit (without circuitId: of every circuit), the devices and nodes of theirs.
        r.Command("unassignCircuit", "Remove from circuit", (ctx, a) =>
        {
            var ids = Args.Ids(a);
            if (ids.Count == 0) throw new CommandException("Which runs or devices? (ids)");
            Unassign(ctx, ids, (string?)a["circuitId"] is { } c ? Require(ctx.Model, c).Id : null);
            return null;
        });

        // {circuitId, systemId}: the circuit belongs to another electrical system now (its settings the new system's).
        r.Command("moveCircuit", "Move circuit to system", (ctx, a) =>
        {
            var rec = Require(ctx.Model, (string?)a["circuitId"]);
            var system = ElectricalSystem(ctx.Model, (string?)a["systemId"]);
            var attrs = rec.CloneAttrs();
            attrs["systemId"] = system.Id;
            ctx.Replace(rec.With(attrs: attrs));
            return null;
        });

        // {circuitId | runId, name?, boardId?, use?, phases?, voltage?, cosPhi?, demandFactor?, section?, conductor?, dropLimit?, method?, grouped?, ambient?,
        // protection?, rated?, curve?, breaking?, residual?}: a circuit's data (null: the system's again; protection mcb, rcbo or fuse, rated In A, curve
        // B C D K Z gG aM, breaking kA, residual mA). With runId: a derived circuit's home run makes its circuit a record first (as its data were the
        // home run's); any other run takes its own section, conductor, method, grouping and ambient, and the rest goes to the one circuit it carries.
        r.Command("setCircuit", "Circuit data", (ctx, a) =>
        {
            if ((string?)a["circuitId"] is { } cid)
            {
                var rec = Require(ctx.Model, cid);
                SetRecord(ctx, rec, a);
                return new JsonObject { ["id"] = rec.Id };
            }
            var run = ctx.Model.Get((string?)a["runId"] ?? "") is { } x && Runs.IsRun(x) ? x : throw new CommandException("Which circuit or run? (circuitId or runId)");
            if (Runs.SystemOf(ctx.Model, run) is not { } sys || Systems.Service(sys) != Services.Electrical) throw new CommandException("Only an electrical run has circuit data.");
            if (DerivedHome(ctx.Model, run.Id) is { } derived)
            {
                var rec = Promote(ctx, derived);
                SetRecord(ctx, rec, a);
                return new JsonObject { ["id"] = rec.Id };
            }
            // The home run of a circuit made a record from it, carrying it alone: its data are still the circuit's, as they were.
            if (Listed(run).Where(id => ctx.Model.Get(id) is { Class: Class }).ToList() is [var only] && ctx.Model.Get(only)!.Str(LegacyHomeKey) == run.Id)
            {
                SetRecord(ctx, ctx.Model.Get(only)!, a);
                return new JsonObject { ["id"] = only };
            }
            var circuitKeys = DataKeys.Except(RunOwnKeys).Append("circuit").Append("name").Append("boardId").ToList();
            string? target = null;
            if (AnyOf(a, circuitKeys))
            {
                var on = Listed(run).Where(id => ctx.Model.Get(id) is { Class: Class }).ToList();
                if (on.Count != 1) throw new CommandException(on.Count == 0 ? "The run carries no circuit: give it one (mep.assignCircuit) or set the circuit's data (circuitId)." : "The run carries several circuits: say which (circuitId).");
                target = on[0];
                SetRecord(ctx, ctx.Model.Get(target)!, new JsonObject([.. a.Where(kv => circuitKeys.Contains(kv.Key)).Select(kv => KeyValuePair.Create(kv.Key, kv.Value?.DeepClone()))]));
            }
            if (AnyOf(a, RunOwnKeys))
            {
                var attrs = run.CloneAttrs();
                SetData(attrs, a, ElectricalSettings.Of(sys), RunOwnKeys);
                ctx.Replace(ctx.Model.Get(run.Id)!.With(attrs: attrs));
            }
            return target != null ? new JsonObject { ["id"] = target } : null;
        });

        // {systemId?} → the circuit records (of one electrical system, else all): id, name, system, board, runs and devices assigned.
        r.Query("circuits", (q, a) =>
        {
            var m = q.Model;
            var ix = Index.Of(m);
            var sid = (string?)a["systemId"];
            return new JsonArray([.. All(m).Where(c => sid == null || c.Str("systemId") == sid).OrderBy(c => c.Name, StringComparer.Ordinal).Select(c => (JsonNode)new JsonObject
            {
                ["id"] = c.Id, ["name"] = c.Name, ["systemId"] = c.Str("systemId"), ["boardId"] = ix.BoardOf(c)?.Id, ["ownBoard"] = c.Str("boardId"),
                ["runs"] = new JsonArray([.. ix.RunsOf(c.Id).Select(x => (JsonNode)x.Id)]),
                ["devices"] = new JsonArray([.. ix.AssignedTo(c.Id).Select(x => (JsonNode)x.Id)]),
            })]);
        });
        r.Service<IProjectUpgrade>(new CircuitsUpgrade());
    }
}

/// <summary>
/// An older project's circuits made records as it opens (decision 3697): each derived circuit whose home run holds any of its data
/// (<see cref="Circuits.HomeKeys"/>) becomes a record with the GlobalId it was exported with, its name and data moved off the home run,
/// its runs listing it, its loads assigned; its numbers stay the same. A derived circuit with nothing set stays derived (its GlobalIds
/// as before). Nothing to do when no home run holds circuit data, so it runs once in effect.
/// </summary>
public sealed class CircuitsUpgrade : IProjectUpgrade
{
    public (IReadOnlyList<Entity> Entities, IReadOnlyList<Relation> Relations) Upgrade(IReadOnlyList<Entity> entities, IReadOnlyList<Relation> relations)
    {
        if (!entities.Any(e => Runs.IsRun(e) && Circuits.HomeKeys.Any(e.Attrs.ContainsKey))) return (entities, relations);
        var m = new ModelSnapshot(entities, relations);
        var homes = ElectricalCalc.Network(m).Circuits.Values.Where(c => !c.Record && m.Get(c.Id) is { } h && Circuits.HomeKeys.Any(h.Attrs.ContainsKey)).ToList();
        if (homes.Count == 0) return (entities, relations);
        var changed = new Dictionary<string, Entity>();
        var added = new List<Entity>();
        var ids = entities.Select(e => e.Id).ToHashSet();
        Entity? Current(string id) => changed.TryGetValue(id, out var e) ? e : m.Get(id) ?? added.FirstOrDefault(x => x.Id == id);
        foreach (var c in homes)
        {
            var legacy = Circuits.LegacyGid("lapin", c.Id + "/circuit");
            // Taken: one derived from the circuit's own id instead, the same at every load (audit 24.12.2026, E4).
            var id = ids.Add(legacy) ? legacy : GlobalId.Derive(c.Id, "circuit/record");
            var (rec, updates) = Circuits.Promoted(m, c, Current, id);
            added.Add(rec);
            foreach (var u in updates) changed[u.Id] = u;
        }
        return ([.. entities.Select(e => changed.TryGetValue(e.Id, out var c) ? c : e), .. added], relations);
    }
}
