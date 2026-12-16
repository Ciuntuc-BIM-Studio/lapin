using System.Text.Json.Nodes;
using Lapin.Model;
using Lapin.Platform;

namespace Lapin.Mep;

/// <summary>
/// A run of a circuit as worked out: the current it carries at its entry, its length as built, the drop along it and at its far end;
/// the demand (W, after the circuit's demand factor) and the number of loads beyond its entry, whose current it is (decision 3269);
/// the current its cable carries and the smallest section of the table that carries its current (decision 3270).
/// </summary>
public sealed record RunResult(string RunId, double Current, double Length, double Section, string Conductor, double Drop, double DropAtEnd,
    double Demand = 0, int Loads = 0, double? Capacity = null, double? Suggested = null, Installation? Laid = null)
{
    /// <summary>Its cable carries its current (or the table says nothing of its section).</summary>
    public bool CableOk => Capacity is not { } c || Current <= c + 1e-9;
}

/// <summary>
/// A circuit: one derived from a board (a run leaving it, its home run, and everything reached from it; decision 3258) or a circuit
/// record (<see cref="Circuits"/>, decision 3679) along the runs that carry it. Its data as set (over the system's settings), its
/// connected and demand loads, its current, its voltage drop at the farthest load (V and % of U₀) against its limit; the current its
/// cable carries and the smallest section that carries its current (decision 3270). <see cref="BoardId"/> is empty for a record that
/// leaves no board.
/// </summary>
public sealed record CircuitResult(string Id, string BoardId, string Name, string Use, int Phases, double CosPhi, double DemandFactor, double Section, string Conductor,
    double Connected, double Demand, double Current, double Length, double Drop, double DropPercent, double Limit, string? Farthest,
    IReadOnlyList<RunResult> Runs, IReadOnlyList<string> Loads, IReadOnlyDictionary<string, double> Drops, double? Capacity = null, double? Suggested = null,
    Installation? Laid = null, Protection? Device = null, double? SuggestedRating = null)
{
    /// <summary>Whether it is a circuit record (its <see cref="Id"/> the record's), rather than derived from a board's run.</summary>
    public bool Record { get; init; }
    /// <summary>A derived circuit's home run (its <see cref="Id"/> too); a record made from one, the run it was (<c>legacyHome</c>); else null.</summary>
    public string? HomeRunId { get; init; }
    /// <summary>The electrical system it belongs to: a record's own, a derived circuit's board's.</summary>
    public string? SystemId { get; init; }
    /// <summary>Its nominal voltage (V): its own, else the system's U₀ single phase, U three phase.</summary>
    public double Voltage { get; init; }
    /// <summary>Its phase voltage U₀ (V), what its drop's percentage is of.</summary>
    public double PhaseVoltage { get; init; }
    /// <summary>The loads assigned to it that its runs do not reach: in its load and current, their drop not known.</summary>
    public IReadOnlyList<string> Unrouted { get; init; } = [];
    /// <summary>The id its protective device is written under in IFC (its GlobalId derived from it).</summary>
    public string DeviceKey => (HomeRunId ?? Id) + "/device";

    /// <summary>Its voltage drop is within its limit.</summary>
    public bool Ok => DropPercent <= Limit + 1e-9;
    /// <summary>Its cable carries its current, and so does every run's of it (or the table says nothing of a section).</summary>
    public bool CableOk => (Capacity is not { } c || Current <= c + 1e-9) && Runs.All(r => r.CableOk);
    /// <summary>Iz: the least current any run of it carries as laid (its weakest cable), null when the table says nothing of any.</summary>
    public double? Iz => Runs.Select(r => r.Capacity).Append(Capacity).Where(x => x != null).Min();
    /// <summary>Its protective device is coordinated with its current and its cables (no device: nothing to check).</summary>
    public bool ProtectionOk => Device is not { } d || d.Ok;
}

/// <summary>
/// How a cable is laid (E3, decision 3370): its installation method and that method's factor over the cable table, the number of circuits
/// laid together and their grouping factor, the ambient and its factor; Iz = the table's current × <see cref="Factor"/>.
/// </summary>
public sealed record Installation(string Method, double MethodFactor, int Grouped, double GroupingFactor, double Ambient, double AmbientFactor)
{
    public double Factor => MethodFactor * GroupingFactor * AmbientFactor;
}

/// <summary>
/// A circuit's protective device (E3, decision 3369), data on its home run: its kind (<c>mcb</c>, <c>rcbo</c>, <c>fuse</c>), rated current In,
/// curve or class, breaking capacity (kA) and residual current (mA, an RCBO's); and its coordination with the circuit (IEC 60364-4-43's
/// conditions): Ib ≤ In ≤ Iz and I2 = k In ≤ k₂ Iz (k the device's I2/In, k₂ the system's limit, 1.45), its breaking capacity at least
/// the board's prospective fault current when both are given. Without In nothing is checked but what is known.
/// </summary>
public sealed record Protection(string Kind, double? Rated, string? Curve, double? Breaking, double? Residual, double Ib, double? Iz, double I2Ratio, double I2Limit, double? FaultCurrent)
{
    public const string Mcb = "mcb", Rcbo = "rcbo", Fuse = "fuse";
    public static readonly string[] Kinds = [Mcb, Rcbo, Fuse];
    public static readonly string[] Curves = ["B", "C", "D", "K", "Z", "gG", "aM"];

    public double? I2 => Rated * I2Ratio;
    public bool IbOk => Rated is not { } i || Ib <= i + 1e-9;
    public bool IzOk => Rated is not { } i || Iz is not { } z || i <= z + 1e-9;
    public bool I2Ok => I2 is not { } i2 || Iz is not { } z || i2 <= I2Limit * z + 1e-9;
    public bool? BreakingOk => Breaking is { } b && FaultCurrent is { } f ? b >= f - 1e-9 : null;
    public bool Ok => IbOk && IzOk && I2Ok && BreakingOk != false;

    /// <summary>The IFC predefined type of IfcProtectiveDevice for its kind.</summary>
    public string IfcType => Kind switch { Fuse => "FUSEDISCONNECTOR", Rcbo => "RESIDUALCURRENTCIRCUITBREAKER", _ => "CIRCUITBREAKER" };
}

/// <summary>
/// A board: its circuits, their connected and demand loads summed, its diversity factor, its demand and current; its rated current
/// when the user gave one, and whether its current is over it (decision 3270).
/// </summary>
public sealed record BoardResult(string Id, string Name, int Phases, double Connected, double Diversity, double Demand, double Current, IReadOnlyList<CircuitResult> Circuits,
    double? Rating = null, double? FaultCurrent = null)
{
    public bool Overloaded => Rating is { } r && Current > r + 1e-9;
}

/// <summary>
/// An electrical system's results: its boards with their circuits, the circuit records of it that leave no board (<see cref="Loose"/>,
/// decision 3679), and its loads no circuit counts.
/// </summary>
public sealed record SystemResult(string Id, string Name, ElectricalSettings Settings, IReadOnlyList<BoardResult> Boards, IReadOnlyList<string> Unreached)
{
    public IReadOnlyList<CircuitResult> Loose { get; init; } = [];
    /// <summary>Every circuit of the result: its boards' (wherever their records belong) and its loose records.</summary>
    public IEnumerable<CircuitResult> AllCircuits => Boards.SelectMany(b => b.Circuits).Concat(Loose);
}

/// <summary>
/// The electrical calculation on the network (docs/plan-mep.md E2, decisions 3258–3260, 3679–3683), worked out on every ask, never stored.
/// A board is a node of role <c>panel</c>. Its circuits are the circuit records whose board it is (<see cref="Circuits"/>: each along the
/// runs that carry it) and, derived as before, the runs on its ports that carry no record (a run on an incoming port that leads to
/// another board is its feeder, not a circuit), each with everything reached from it through runs, tees, boxes and switches up to
/// another board or a run that carries a record (a sub-board counts as one load, its demand). Current: I = P / (U₀ cos φ) single
/// phase, P / (√3 U cos φ) three phase. Voltage drop (IEC 60364-5-52, Annex G): u = b (ρ₁ L / S cos φ + λ L sin φ) I, b = 2 single
/// phase, 1 three phase; Δu % = 100 u / U₀. Each piece of a run carries the demand current of what lies beyond it.
/// </summary>
public static partial class ElectricalCalc
{
    public const string Lighting = "lighting", Power = "power", Other = "other";
    public static readonly string[] Uses = [Lighting, Power, Other];
    public static readonly string[] Conductors = ["copper", "aluminium"];

    /// <summary>
    /// A node's connected load, W: a box's is its devices'; a device's its own duty, else its type's power, else its role's duty
    /// when the role's duty is in watts; 0 for what draws nothing (a switch, a rise).
    /// </summary>
    public static double Load(IModelView m, Entity n)
    {
        if (Frames.IsFrame(n)) return Frames.DevicesIn(m, n).Sum(d => Load(m, d));
        if (Nodes.RoleOf(n) is not { } role || role.IsSource) return 0;
        if (DeviceTypes.Power(m, n) is { } p) return Math.Max(0, p);
        return role.DutyUnit == "W" ? Math.Max(0, role.Duty) : 0;
    }

    public static bool IsBoard(Entity n) => Nodes.IsNode(n) && n.Str("role") == "panel";
    static bool IsLight(Entity n) => Nodes.RoleOf(n)?.IfcClass == "IfcLightFixture";

    /// <summary>The current for a power: single phase I = P / (U₀ cos φ), three phase P / (√3 U cos φ).</summary>
    public static double Current(double watts, int phases, double cosPhi, ElectricalSettings s) =>
        watts <= 0 ? 0 : phases == 3 ? watts / (Math.Sqrt(3) * s.U * cosPhi) : watts / (s.U0 * cosPhi);

    /// <summary>The voltage drop (V) of a length (m) of a conductor carrying a current (Annex G): b (ρ₁ L / S cos φ + λ L sin φ) I.</summary>
    public static double Drop(double length, double amps, double section, double rho, double reactance, double cosPhi, int phases)
    {
        var b = phases == 3 ? 1 : 2;
        var sin = Math.Sqrt(Math.Max(0, 1 - cosPhi * cosPhi));
        return b * (rho * length / section * cosPhi + reactance * length * sin) * amps;
    }

    static int Phases(Entity e) => e.NumOrNull("phases") is 3 ? 3 : 1;

    /// <summary>
    /// Every run on a circuit, by its id, with its circuit (decision 3269): the one entry point for what a module built over this one
    /// reads of a run's demand and current, so there is one electrical calculation. A run no circuit reaches is not in it; a run that
    /// carries several circuits gives its first (<see cref="RunsAll"/> gives each).
    /// </summary>
    public static IReadOnlyDictionary<string, (RunResult Run, CircuitResult Circuit)> RunsOf(SystemResult r)
    {
        var o = new Dictionary<string, (RunResult, CircuitResult)>();
        foreach (var c in r.AllCircuits)
            foreach (var x in c.Runs) o.TryAdd(x.RunId, (x, c));
        return o;
    }

    /// <summary>Every run on a circuit with each circuit it carries (decision 3679): a run of several circuits has one result per circuit.</summary>
    public static IReadOnlyDictionary<string, List<(RunResult Run, CircuitResult Circuit)>> RunsAll(IEnumerable<CircuitResult> circuits)
    {
        var o = new Dictionary<string, List<(RunResult, CircuitResult)>>();
        foreach (var c in circuits)
            foreach (var x in c.Runs)
            {
                if (!o.TryGetValue(x.RunId, out var list)) o[x.RunId] = list = [];
                if (!list.Any(y => y.Item2.Id == c.Id)) list.Add((x, c));
            }
        return o;
    }

    public static IEnumerable<SystemResult> All(IModelView m) => Network(m).Systems;

    public static SystemResult Of(IModelView m, Entity system) =>
        Network(m).Systems.FirstOrDefault(r => r.Id == system.Id) ?? new SystemResult(system.Id, system.Name, ElectricalSettings.Of(system), [], []);

    /// <summary>
    /// The whole electrical network worked out once: every electrical system's result, every circuit by its id, and which circuit
    /// counts each load (a device in a box by its own id and its box's).
    /// </summary>
    public sealed record Net(IReadOnlyList<SystemResult> Systems, IReadOnlyDictionary<string, CircuitResult> Circuits, IReadOnlyDictionary<string, string> CountedBy)
    {
        /// <summary>Every circuit with its board's name (empty for a record that leaves no board).</summary>
        public IEnumerable<(CircuitResult Circuit, BoardResult? Board, SystemResult System)> Each() =>
            Systems.SelectMany(s => s.Boards.SelectMany(b => b.Circuits.Select(c => (c, (BoardResult?)b, s))).Concat(s.Loose.Select(c => (c, (BoardResult?)null, s))));
    }

    static readonly System.Runtime.CompilerServices.ConditionalWeakTable<IModelView, Tuple<long, Net>> Cache = [];

    /// <summary>The network's results, worked out again only when the model changed (the live model's; any other view each time).</summary>
    public static Net Network(IModelView m)
    {
        if (m is ModelStore && Cache.TryGetValue(m, out var hit) && hit.Item1 == m.Revision) return hit.Item2;
        var net = Compute(m);
        if (m is ModelStore) Cache.AddOrUpdate(m, Tuple.Create(m.Revision, net));
        return net;
    }

    static Net Compute(IModelView m)
    {
        var systems = Systems.All(m).Where(s => Systems.Service(s) == Services.Electrical).ToList();
        var walk = new Walk(m, Circuits.Index.Of(m));
        var results = new List<SystemResult>();
        foreach (var system in systems)
        {
            var boards = Nodes.Of(m, system.Id).Where(IsBoard).OrderBy(b => b.Name, StringComparer.Ordinal).Select(walk.Board).ToList();
            results.Add(new SystemResult(system.Id, system.Name, ElectricalSettings.Of(system), boards, []));
        }
        // The records no board feeds, under their own system.
        for (var i = 0; i < results.Count; i++)
        {
            var loose = walk.Ix.Records.Values.Where(c => c.Str("systemId") == results[i].Id && walk.Ix.BoardOf(c) == null)
                .OrderBy(c => c.Name, StringComparer.Ordinal).Select(c => walk.Record(c, null)).ToList();
            results[i] = results[i] with { Loose = loose };
        }
        for (var i = 0; i < results.Count; i++)
        {
            var id = results[i].Id;
            var unreached = Nodes.Of(m, id).Where(n => !IsBoard(n) && !Frames.IsNested(m, n) && Load(m, n) > 0 && !walk.CountedBy.ContainsKey(n.Id)).Select(n => n.Id).ToList();
            results[i] = results[i] with { Unreached = unreached };
        }
        var byId = new Dictionary<string, CircuitResult>();
        foreach (var c in results.SelectMany(r => r.AllCircuits)) byId.TryAdd(c.Id, c);
        return new Net(results, byId, walk.CountedBy);
    }

    /// <summary>The network walked from the boards: each board's circuits, sub-boards by their demand (worked out once each).</summary>
    sealed class Walk(IModelView m, Circuits.Index ix)
    {
        public readonly Circuits.Index Ix = ix;
        readonly Dictionary<string, BoardResult> boards = [];
        readonly Dictionary<string, CircuitResult> records = [];
        readonly HashSet<string> busy = [];
        /// <summary>Which circuit counts each load (a box's counted devices by their own ids, the box by its).</summary>
        public readonly Dictionary<string, string> CountedBy = [];
        readonly Dictionary<string, ElectricalSettings> settings = [];

        /// <summary>The settings of an element's system (a board's, a record's), Lapin's when it has none.</summary>
        ElectricalSettings SettingsOf(string? systemId)
        {
            var key = systemId ?? "";
            if (settings.TryGetValue(key, out var s)) return s;
            return settings[key] = m.Get(key) is { Class: Systems.Class } sys ? ElectricalSettings.Of(sys) : ElectricalSettings.Default;
        }

        public BoardResult Board(Entity board)
        {
            if (boards.TryGetValue(board.Id, out var done)) return done;
            busy.Add(board.Id);
            var s = SettingsOf(board.Str("systemId"));
            var circuits = new List<CircuitResult>();
            // The circuit records it feeds, each along its own runs.
            foreach (var rec in Ix.RecordsOfBoard(board.Id)) circuits.Add(Record(rec, board));
            var ports = Nodes.LocalPorts(m, board).ToDictionary(p => p.Key, p => p);
            foreach (var (run, end, port) in Runs.OnNode(m, board.Id).OrderBy(x => x.Run.Name, StringComparer.Ordinal).ToList())
            {
                if (Ix.Carries(run.Id) || circuits.Any(c => c.Id == run.Id)) continue;
                var tree = Tree(board.Id, [(run, end)], root: run, r => !Ix.Carries(r.Id), DerivedOwn);
                // A run that reaches another board and comes into this one (on an incoming port, or by its end: drawn from the
                // board above) is this board's feeder, the circuit of the board it leaves (forum topic 451: boards joined by one run).
                if (tree.Boards.Count > 0 && (ports.TryGetValue(port, out var p) && p.Flow == Flow.In || end == "end")) continue;
                foreach (var (id, _) in tree.Counted) CountedBy.TryAdd(id, run.Id);
                circuits.Add(Circuit(board, run, run, tree, s, record: false, []));
            }
            var connected = circuits.Sum(c => c.Connected);
            var diversity = board.NumOrNull("diversity") is { } own && own > 0 && own <= 1 ? own : s.DiversityFor(circuits.Count);
            var demand = circuits.Sum(c => c.Demand) * diversity;
            var phases = Phases(board);
            var rating = board.NumOrNull("rating") is { } rated && rated > 0 ? rated : (double?)null;
            var result = new BoardResult(board.Id, board.Name, phases, connected, diversity, demand, Current(demand, phases, s.CosPhi, s), circuits, rating, FaultCurrent(board));
            busy.Remove(board.Id);
            boards[board.Id] = result;
            return result;
        }

        /// <summary>A derived circuit's load at a node: what no record counts (a load assigned to one, or reached by one's runs, is the record's).</summary>
        double DerivedOwn(Entity node, List<(string, double)> counted)
        {
            if (Frames.IsFrame(node))
            {
                if (Ix.Touch(node.Id).Count > 0) return 0;
                double sum = 0;
                foreach (var d in Frames.DevicesIn(m, node))
                    if (Ix.AssignedOf(d) == null && Load(m, d) is var l && l > 0) { sum += l; counted.Add((d.Id, l)); }
                if (sum > 0) counted.Add((node.Id, sum));
                return sum;
            }
            if (Ix.AssignedOf(node) != null || Ix.Touch(node.Id).Count > 0) return 0;
            var own = Load(m, node);
            if (own > 0) counted.Add((node.Id, own));
            return own;
        }

        /// <summary>A record's load at a node: the devices assigned to it, and those assigned to none that only its runs reach.</summary>
        Func<Entity, List<(string, double)>, double> RecordOwn(string circuitId) => (node, counted) =>
        {
            bool Counts(Entity n, Entity holder) => Ix.AssignedOf(n) is { } a ? a == circuitId : Ix.Touch(holder.Id) is { Count: 1 } t && t.Contains(circuitId);
            if (Frames.IsFrame(node))
            {
                double sum = 0;
                foreach (var d in Frames.DevicesIn(m, node))
                    if (Counts(d, node) && Load(m, d) is var l && l > 0) { sum += l; counted.Add((d.Id, l)); }
                if (sum > 0) counted.Add((node.Id, sum));
                return sum;
            }
            if (!Counts(node, node)) return 0;
            var own = Load(m, node);
            if (own > 0) counted.Add((node.Id, own));
            return own;
        };

        /// <summary>A circuit record worked out along its runs from its board (or from its first run when it leaves none).</summary>
        public CircuitResult Record(Entity rec, Entity? board)
        {
            if (records.TryGetValue(rec.Id, out var done)) return done;
            var runs = Ix.RunsOf(rec.Id);
            var allow = (Entity r) => Ix.CarriesCircuit(r.Id, rec.Id);
            var own = RecordOwn(rec.Id);
            TreeOf tree;
            if (board != null)
            {
                var starts = Runs.OnNode(m, board.Id).Where(x => allow(x.Run)).OrderBy(x => x.Run.Name, StringComparer.Ordinal).Select(x => (x.Run, x.End)).ToList();
                tree = Tree(board.Id, starts, root: null, allow, own);
            }
            else if (runs.Count > 0) tree = Tree(null, [(runs[0], "start")], root: runs[0], allow, own);
            else tree = Tree(null, [], root: null, allow, own);
            // The loads assigned to it that its runs do not reach: in its load, their drop not known.
            var reached = tree.Counted.Select(x => x.Id).ToHashSet();
            var unrouted = new List<(Entity Node, double Load)>();
            foreach (var n in Ix.AssignedTo(rec.Id))
                if (!reached.Contains(n.Id) && !IsBoard(n) && !Frames.IsFrame(n) && Load(m, n) is > 0 and var l)
                {
                    unrouted.Add((n, l));
                    tree.Counted.Add((n.Id, l));
                }
            // The runs that carry it the walk did not reach (not joined to the rest): their length still counts.
            var walked = tree.Runs.Select(r => r.Id).ToHashSet();
            var loose = runs.Where(r => !walked.Contains(r.Id)).ToList();
            var s = SettingsOf(rec.Str("systemId"));
            foreach (var (id, _) in tree.Counted) CountedBy.TryAdd(id, rec.Id);
            var result = Circuit(board, rec, runs.Count > 0 ? runs[0] : null, tree, s, record: true, loose, unrouted) with
            {
                Record = true, HomeRunId = rec.Str(Circuits.LegacyHomeKey), Unrouted = [.. unrouted.Select(u => u.Node.Id)],
            };
            records[rec.Id] = result;
            return result;
        }

        /// <summary>A vertex of a circuit's tree: a run (entered at a station of its plan line) or a node; its children with where they hang on it.</summary>
        sealed class Vertex
        {
            public required string Id;
            public Entity? Run;
            public double Entry;
            public double Own;
            public double Total;
            public int Count;
            public readonly List<(Vertex Child, double Station)> Children = [];
        }

        sealed record TreeOf(Vertex Root, List<string> Boards, List<Entity> Loads, List<Entity> Runs, List<(string Id, double Load)> Counted);

        /// <summary>
        /// The tree of what a circuit reaches from its board (no vertex twice; a board is a leaf): from one run (<paramref name="root"/>,
        /// a derived circuit's home run) or from the board itself with each of <paramref name="starts"/> under it; only the runs
        /// <paramref name="allow"/> lets through, each node's load as <paramref name="own"/> counts it.
        /// </summary>
        TreeOf Tree(string? boardId, List<(Entity Run, string End)> starts, Entity? root, Func<Entity, bool> allow, Func<Entity, List<(string, double)>, double> own)
        {
            var seen = new HashSet<string>();
            if (boardId != null) seen.Add(boardId);
            var subBoards = new List<string>();
            var loads = new List<Entity>();
            var runs = new List<Entity>();
            var counted = new List<(string, double)>();
            Vertex RunVertex(Entity run, double entry)
            {
                seen.Add(run.Id);
                runs.Add(run);
                var v = new Vertex { Id = run.Id, Run = run, Entry = entry };
                var length = PlanLength(run);
                foreach (var e in new[] { "start", "end" })
                {
                    var at = e == "start" ? 0 : length;
                    switch (Runs.EndOf(m, run, e))
                    {
                        case { NodeId: { } nid } when !seen.Contains(nid) && m.Get(nid) is { } node: v.Children.Add((NodeVertex(node), at)); break;
                        case { RunId: { } rid, Station: var st } when !seen.Contains(rid) && m.Get(rid) is { } trunk && Runs.IsRun(trunk) && allow(trunk): v.Children.Add((RunVertex(trunk, st), at)); break;
                    }
                }
                foreach (var (branch, station) in Runs.BranchesOf(m, run.Id).ToList())
                    if (!seen.Contains(branch.Id) && allow(branch))
                    {
                        var onEnd = Runs.EndOf(m, branch, "start")?.RunId == run.Id ? "start" : "end";
                        v.Children.Add((RunVertex(branch, onEnd == "start" ? 0 : PlanLength(branch)), station));
                    }
                return v;
            }
            Vertex NodeVertex(Entity node)
            {
                seen.Add(node.Id);
                var v = new Vertex { Id = node.Id };
                if (IsBoard(node))
                {
                    subBoards.Add(node.Id);
                    // A sub-board: one load, its own demand (none while it is being worked out: a loop back to a board above).
                    v.Own = busy.Contains(node.Id) ? 0 : Board(node).Demand;
                    if (v.Own > 0) loads.Add(node);
                    return v;
                }
                v.Own = own(node, counted);
                if (v.Own > 0) loads.Add(node);
                foreach (var (run, e, _) in Runs.OnNode(m, node.Id).ToList())
                    if (!seen.Contains(run.Id) && allow(run)) v.Children.Add((RunVertex(run, e == "start" ? 0 : PlanLength(run)), 0));
                return v;
            }
            Vertex top;
            if (root != null) top = RunVertex(root, starts.FirstOrDefault(x => x.Run.Id == root.Id).End == "end" ? PlanLength(root) : 0);
            else
            {
                top = new Vertex { Id = boardId ?? "" };
                foreach (var (run, end) in starts)
                    if (!seen.Contains(run.Id)) top.Children.Add((RunVertex(run, end == "start" ? 0 : PlanLength(run)), 0));
            }
            Sum(top);
            return new TreeOf(top, subBoards, loads, runs, counted);
        }

        static double Sum(Vertex v)
        {
            v.Total = v.Own + v.Children.Sum(c => Sum(c.Child));
            v.Count = (v.Own > 0 ? 1 : 0) + v.Children.Sum(c => c.Child.Count);
            return v.Total;
        }

        static double? FaultCurrent(Entity? board) => board?.NumOrNull("faultCurrent") is { } k && k > 0 ? k : null;

        /// <summary>
        /// How a run (or a circuit, on its record or its home run) is laid: its own method, grouping and ambient, else those given, else
        /// the system's; a run's grouping, when it has none of its own, at least the number of circuits it carries (decision 3682).
        /// </summary>
        Installation Laid(Entity e, Installation? over, ElectricalSettings s, int carried = 1)
        {
            var (name, mf) = s.Method(e.Str("method") is { } own && s.Methods.Any(x => x.Name == own) ? own : over?.Method);
            var grouped = e.NumOrNull("grouped") is { } g && g >= 1 ? (int)g : Math.Max(over?.Grouped ?? 1, carried);
            var ambient = e.NumOrNull("ambient") is { } a ? a : over?.Ambient ?? s.Ambient;
            return new Installation(name, mf, grouped, s.GroupingFor(grouped), ambient, s.AmbientFactor(ambient));
        }

        /// <summary>The current a cable must carry: its own, and with a device of rated current In, In and k In / k₂ (so that I2 ≤ k₂ Iz).</summary>
        static double Needed(double amps, Protection? device) =>
            device?.Rated is { } i ? Math.Max(amps, Math.Max(i, i * device.I2Ratio / device.I2Limit)) : amps;

        /// <summary>The circuit's protective device as set on its data (its record, or its home run); null when none is (no kind and no rated current).</summary>
        static Protection? DeviceOf(Entity data, Entity? board, double ib, ElectricalSettings s)
        {
            var kind = data.Str("protection") is { } k && Protection.Kinds.Contains(k) ? k : null;
            var rated = data.NumOrNull("rated") is { } r && r > 0 ? r : (double?)null;
            if (kind == null && rated == null) return null;
            kind ??= Protection.Mcb;
            return new Protection(kind, rated, data.Str("curve") is { } c && Protection.Curves.Contains(c) ? c : null,
                data.NumOrNull("breaking") is { } b && b > 0 ? b : null, data.NumOrNull("residual") is { } rc && rc > 0 ? rc : null,
                ib, null, s.I2Ratio(kind), s.I2Limit, FaultCurrent(board));
        }

        static double PlanLength(Entity run)
        {
            var pts = Runs.Points(run);
            double l = 0;
            for (var i = 1; i < pts.Count; i++) l += (pts[i] - pts[i - 1]).Length;
            return l;
        }

        /// <summary>
        /// A circuit from its tree: <paramref name="data"/> holds its data (a record, or a derived circuit's home run), over the system's
        /// settings; its nominal voltage its own, else the system's (decision 3681).
        /// </summary>
        CircuitResult Circuit(Entity? board, Entity data, Entity? home, TreeOf tree, ElectricalSettings sys, bool record, List<Entity> looseRuns, List<(Entity Node, double Load)>? unrouted = null)
        {
            var loads = tree.Loads.Concat((unrouted ?? []).Select(u => u.Node)).ToList();
            var use = data.Str("use") is { } u && Uses.Contains(u) ? u : loads.Count > 0 && loads.All(IsLight) ? Lighting : Power;
            var phases = Phases(data);
            var s = data.NumOrNull("voltage") is { } v && v > 0 ? phases == 3 ? sys with { U = v, U0 = v / Math.Sqrt(3) } : sys with { U0 = v, U = v * Math.Sqrt(3) } : sys;
            var cos = data.NumOrNull("cosPhi") is { } c && c > 0 && c <= 1 ? c : s.CosPhi;
            var factor = data.NumOrNull("demandFactor") is { } f && f > 0 && f <= 1 ? f : s.Factor(use);
            var section = data.NumOrNull("section") is { } sec && sec > 0 ? sec : s.Section(use);
            var conductor = data.Str("conductor") is { } cd && Conductors.Contains(cd) ? cd : "copper";
            var limit = data.NumOrNull("dropLimit") is { } l && l > 0 ? l : s.Limit(use);
            var laid = Laid(data, null, s);
            var connected = tree.Root.Total + (unrouted ?? []).Sum(u => u.Load);
            var demand = connected * factor;
            var current = Current(demand, phases, cos, s);
            var device = DeviceOf(data, board, current, s);
            var runs = new List<RunResult>();
            var drops = new Dictionary<string, double>();
            // A run's own section and conductor are its cable's while it carries one circuit; on a run of several each circuit's is its own.
            bool OwnCable(Entity run) => !record || Ix.CircuitsOn(run.Id).Count <= 1;
            RunResult Piece(Entity run, double amps, double drop, double dropAtEnd, double beyond, int count)
            {
                var length3d = MepRunSchedule.Length(m, run, Runs.SettingOf(m, run));
                var sec = OwnCable(run) && run.NumOrNull("section") is { } own && own > 0 ? own : section;
                var cond = OwnCable(run) && run.Str("conductor") is { } oc && Conductors.Contains(oc) ? oc : conductor;
                var runLaid = !record && run.Id == home?.Id ? laid : Laid(run, laid, s, record ? Ix.CircuitsOn(run.Id).Count : 1);
                var table = s.Capacity(cond, sec);
                return new RunResult(run.Id, amps, length3d, sec, cond, drop, dropAtEnd, beyond * factor, count, table * runLaid.Factor,
                    s.Suggested(cond, Needed(amps, device), runLaid.Factor), runLaid);
            }
            // Each run's pieces from where it is entered: the current of what lies beyond, the drop accumulated piece by piece.
            void Down(Vertex v, double dropIn)
            {
                if (v.Run is not { } run)
                {
                    drops[v.Id] = dropIn;
                    foreach (var (child, _) in v.Children) Down(child, dropIn);
                    return;
                }
                var length3d = MepRunSchedule.Length(m, run, Runs.SettingOf(m, run));
                var plan = PlanLength(run);
                var k = plan > 1e-9 ? length3d / plan : 0;
                var sec = OwnCable(run) && run.NumOrNull("section") is { } own && own > 0 ? own : section;
                var cond = OwnCable(run) && run.Str("conductor") is { } oc && Conductors.Contains(oc) ? oc : conductor;
                var rho = s.Rho(cond);
                double worst = 0;
                foreach (var side in new[] { 1, -1 })
                {
                    var hung = v.Children.Where(x => side > 0 ? x.Station >= v.Entry - 1e-9 : x.Station < v.Entry - 1e-9)
                        .OrderBy(x => Math.Abs(x.Station - v.Entry)).ToList();
                    var beyond = hung.Sum(x => x.Child.Total);
                    double at = v.Entry, drop = 0;
                    foreach (var (child, station) in hung)
                    {
                        var piece = Math.Abs(station - at) * k;
                        drop += Drop(piece, Current(beyond * factor, phases, cos, s), sec, rho, s.Reactance, cos, phases);
                        Down(child, dropIn + drop);
                        beyond -= child.Total;
                        at = station;
                    }
                    worst = Math.Max(worst, drop);
                }
                runs.Add(Piece(run, Current(v.Total * factor, phases, cos, s), worst, dropIn + worst, v.Total, v.Count));
            }
            Down(tree.Root, 0);
            foreach (var run in looseRuns) runs.Add(Piece(run, 0, 0, 0, 0, 0));
            var farthest = tree.Loads.Select(x => (x.Id, Drop: drops.GetValueOrDefault(x.Id))).OrderByDescending(x => x.Drop).FirstOrDefault();
            var dropV = farthest.Id != null ? farthest.Drop : runs.Select(r => r.DropAtEnd).DefaultIfEmpty(0).Max();
            var name = record ? data.Name : data.Str("circuit") is { Length: > 0 } n ? n : data.Name;
            var result = new CircuitResult(data.Id, board?.Id ?? "", name, use, phases, cos, factor, section, conductor,
                connected, demand, current, runs.Sum(r => r.Length), dropV, 100 * dropV / s.U0, limit, farthest.Id,
                runs, [.. loads.Select(x => x.Id)], drops, s.Capacity(conductor, section) * laid.Factor, s.Suggested(conductor, Needed(current, device), laid.Factor),
                laid, device, s.SuggestedRating(current))
            {
                HomeRunId = record ? null : data.Id, SystemId = record ? data.Str("systemId") : board?.Str("systemId"), Voltage = phases == 3 ? s.U : s.U0, PhaseVoltage = s.U0,
            };
            return device == null ? result : result with { Device = device with { Iz = result.Iz } };
        }
    }

    // ─── JSON ───────────────────────────────────────────────────────────────

    static double R(double v, int digits = 3) => Math.Round(v, digits);

    public static JsonObject Json(SystemResult r) => new()
    {
        ["id"] = r.Id, ["name"] = r.Name, ["settings"] = r.Settings.ToJson(),
        ["boards"] = new JsonArray([.. r.Boards.Select(b => (JsonNode)Json(b))]),
        ["loose"] = new JsonArray([.. r.Loose.Select(c => (JsonNode)Json(c))]),
        ["unreached"] = new JsonArray([.. r.Unreached.Select(x => (JsonNode)x)]),
    };

    public static JsonObject Json(BoardResult b) => new()
    {
        ["id"] = b.Id, ["name"] = b.Name, ["phases"] = b.Phases, ["connected"] = R(b.Connected, 1), ["diversity"] = R(b.Diversity), ["demand"] = R(b.Demand, 1),
        ["current"] = R(b.Current, 2), ["rating"] = b.Rating, ["overloaded"] = b.Overloaded, ["faultCurrent"] = b.FaultCurrent,
        ["circuits"] = new JsonArray([.. b.Circuits.Select(c => (JsonNode)Json(c))]),
    };

    public static JsonObject Json(CircuitResult c) => new()
    {
        ["id"] = c.Id, ["boardId"] = c.BoardId.Length > 0 ? c.BoardId : null, ["name"] = c.Name, ["record"] = c.Record, ["homeRunId"] = c.HomeRunId,
        ["systemId"] = c.SystemId, ["voltage"] = R(c.Voltage, 1), ["unrouted"] = new JsonArray([.. c.Unrouted.Select(x => (JsonNode)x)]), ["use"] = c.Use, ["phases"] = c.Phases, ["cosPhi"] = c.CosPhi, ["demandFactor"] = c.DemandFactor,
        ["section"] = c.Section, ["conductor"] = c.Conductor, ["connected"] = R(c.Connected, 1), ["demand"] = R(c.Demand, 1), ["current"] = R(c.Current, 2),
        ["length"] = R(c.Length, 2), ["drop"] = R(c.Drop), ["dropPercent"] = R(c.DropPercent), ["limit"] = c.Limit, ["ok"] = c.Ok, ["farthest"] = c.Farthest,
        ["capacity"] = Rn(c.Capacity), ["suggested"] = c.Suggested, ["cableOk"] = c.CableOk,
        ["laid"] = Json(c.Laid), ["iz"] = Rn(c.Iz), ["device"] = Json(c.Device), ["protectionOk"] = c.ProtectionOk, ["suggestedRating"] = c.SuggestedRating,
        ["runs"] = new JsonArray([.. c.Runs.Select(x => (JsonNode)Json(x))]), ["loads"] = new JsonArray([.. c.Loads.Select(x => (JsonNode)x)]),
    };

    public static JsonObject Json(RunResult x) => new()
    {
        ["id"] = x.RunId, ["current"] = R(x.Current, 2), ["length"] = R(x.Length, 2), ["section"] = x.Section, ["conductor"] = x.Conductor,
        ["drop"] = R(x.Drop), ["dropAtEnd"] = R(x.DropAtEnd), ["demand"] = R(x.Demand, 1), ["loads"] = x.Loads,
        ["capacity"] = Rn(x.Capacity), ["suggested"] = x.Suggested, ["cableOk"] = x.CableOk, ["laid"] = Json(x.Laid),
    };

    static double? Rn(double? v) => v is { } x ? R(x, 2) : null;

    public static JsonObject? Json(Installation? l) => l == null ? null : new()
    {
        ["method"] = l.Method, ["methodFactor"] = l.MethodFactor, ["grouped"] = l.Grouped, ["groupingFactor"] = l.GroupingFactor,
        ["ambient"] = l.Ambient, ["ambientFactor"] = R(l.AmbientFactor, 4), ["factor"] = R(l.Factor, 4),
    };

    public static JsonObject? Json(Protection? d) => d == null ? null : new()
    {
        ["kind"] = d.Kind, ["rated"] = d.Rated, ["curve"] = d.Curve, ["breaking"] = d.Breaking, ["residual"] = d.Residual,
        ["ib"] = R(d.Ib, 2), ["iz"] = Rn(d.Iz), ["i2"] = Rn(d.I2), ["i2Limit"] = d.I2Limit, ["faultCurrent"] = d.FaultCurrent,
        ["ibOk"] = d.IbOk, ["izOk"] = d.IzOk, ["i2Ok"] = d.I2Ok, ["breakingOk"] = d.BreakingOk, ["ok"] = d.Ok,
    };

    /// <summary>
    /// What the calculation says of one element (Properties): a board's result; a circuit record's (<c>record</c>); a run's circuits, each
    /// with its piece of it (<c>circuits</c>; the first also as <c>circuit</c> and <c>run</c>, kind <c>circuit</c> on a derived circuit's
    /// home run); a box's or a device's load, the circuit that counts it, the one assigned and the drop where it is. Null when the element
    /// is in no electrical system.
    /// </summary>
    public static JsonObject? OfElement(IModelView m, string id)
    {
        var e = m.Get(id);
        if (e == null) return null;
        var systemId = e.Str("systemId");
        if (systemId == null || m.Get(systemId) is not { Class: Systems.Class } system || Systems.Service(system) != Services.Electrical) return null;
        var net = Network(m);
        var each = net.Each().ToList();
        if (Circuits.IsCircuit(e))
        {
            var found = each.FirstOrDefault(x => x.Circuit.Id == id);
            return new JsonObject
            {
                ["kind"] = "record", ["circuit"] = found.Circuit is { } c ? Json(c) : null, ["board"] = found.Board?.Name, ["system"] = system.Name,
                ["settings"] = ElectricalSettings.Of(system).ToJson(),
            };
        }
        foreach (var s in net.Systems)
            if (s.Boards.FirstOrDefault(b => b.Id == id) is { } b) return new JsonObject { ["kind"] = "board", ["board"] = Json(b), ["settings"] = s.Settings.ToJson() };
        if (Runs.IsRun(e))
        {
            var on = each.Where(x => x.Circuit.Runs.Any(r => r.RunId == id)).ToList();
            var list = new JsonArray([.. on.Select(x => (JsonNode)new JsonObject
            {
                ["circuit"] = Summary(x.Circuit), ["run"] = Json(x.Circuit.Runs.First(r => r.RunId == id)), ["board"] = x.Board?.Name ?? "",
            })]);
            if (on.Count == 0) return new JsonObject { ["kind"] = "run", ["circuit"] = null, ["run"] = null, ["board"] = null, ["circuits"] = list };
            var first = on[0];
            return new JsonObject
            {
                ["kind"] = !first.Circuit.Record && first.Circuit.Id == id ? "circuit" : "run", ["circuit"] = Summary(first.Circuit),
                ["run"] = Json(first.Circuit.Runs.First(r => r.RunId == id)), ["board"] = first.Board?.Name ?? "", ["circuits"] = list,
            };
        }
        var assigned = Circuits.Index.AssignedId(m, e);
        var load = R(Load(m, e), 1);
        var at = Frames.FrameOf(m, id)?.Id ?? id;
        if (net.CountedBy.TryGetValue(id, out var cid) && each.FirstOrDefault(x => x.Circuit.Id == cid) is { Circuit: { } counted } hit)
        {
            var o = new JsonObject { ["kind"] = "load", ["load"] = load, ["circuit"] = Summary(counted), ["board"] = hit.Board?.Name ?? "", ["assigned"] = assigned };
            if (counted.Drops.TryGetValue(at, out var drop) && !counted.Unrouted.Contains(id)) { o["drop"] = R(drop); o["dropPercent"] = R(100 * drop / counted.PhaseVoltage); }
            return o;
        }
        if (Load(m, e) > 0 || Nodes.IsNode(e) && !IsBoard(e)) return new JsonObject { ["kind"] = "load", ["load"] = load, ["circuit"] = null, ["assigned"] = assigned };
        return null;
    }

    static JsonObject Summary(CircuitResult c)
    {
        var o = Json(c);
        o.Remove("runs");
        return o;
    }
}
