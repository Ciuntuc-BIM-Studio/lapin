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
/// A circuit (a run leaving a board, its home run, and everything reached from it): its data as set (over the system's settings), its
/// connected and demand loads, its current, its voltage drop at the farthest load (V and % of U₀) against its limit; the current its
/// cable carries and the smallest section that carries its current (decision 3270).
/// </summary>
public sealed record CircuitResult(string Id, string BoardId, string Name, string Use, int Phases, double CosPhi, double DemandFactor, double Section, string Conductor,
    double Connected, double Demand, double Current, double Length, double Drop, double DropPercent, double Limit, string? Farthest,
    IReadOnlyList<RunResult> Runs, IReadOnlyList<string> Loads, IReadOnlyDictionary<string, double> Drops, double? Capacity = null, double? Suggested = null,
    Installation? Laid = null, Protection? Device = null, double? SuggestedRating = null)
{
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

public sealed record SystemResult(string Id, string Name, ElectricalSettings Settings, IReadOnlyList<BoardResult> Boards, IReadOnlyList<string> Unreached);

/// <summary>
/// The electrical calculation on the network (docs/plan-mep.md E2, decisions 3258–3260), worked out on every ask, never stored.
/// A board is a node of role <c>panel</c>; its circuits are the runs on its ports (a run on an incoming port that leads to another
/// board is its feeder, not a circuit), each with everything reached from it through runs, tees, boxes and switches up to another
/// board (a sub-board counts as one load, its demand). Current: I = P / (U₀ cos φ) single phase, P / (√3 U cos φ) three phase.
/// Voltage drop (IEC 60364-5-52, Annex G): u = b (ρ₁ L / S cos φ + λ L sin φ) I, b = 2 single phase, 1 three phase; Δu % = 100 u / U₀.
/// Each piece of a run carries the demand current of what lies beyond it.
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
    /// Every run on a board's circuit, by its id, with its circuit (decision 3269): the one entry point for what a module built over
    /// this one reads of a run's demand and current, so there is one electrical calculation. A run no board reaches is not in it.
    /// </summary>
    public static IReadOnlyDictionary<string, (RunResult Run, CircuitResult Circuit)> RunsOf(SystemResult r)
    {
        var o = new Dictionary<string, (RunResult, CircuitResult)>();
        foreach (var c in r.Boards.SelectMany(b => b.Circuits))
            foreach (var x in c.Runs) o.TryAdd(x.RunId, (x, c));
        return o;
    }

    public static IEnumerable<SystemResult> All(IModelView m) =>
        Systems.All(m).Where(s => Systems.Service(s) == Services.Electrical).Select(s => Of(m, s));

    public static SystemResult Of(IModelView m, Entity system)
    {
        var s = ElectricalSettings.Of(system);
        var walk = new Walk(m, s);
        var boards = Nodes.Of(m, system.Id).Where(IsBoard).OrderBy(b => b.Name, StringComparer.Ordinal).Select(walk.Board).ToList();
        var reached = walk.Reached;
        var unreached = Nodes.Of(m, system.Id).Where(n => !IsBoard(n) && !Frames.IsNested(m, n) && Load(m, n) > 0 && !reached.Contains(n.Id)).Select(n => n.Id).ToList();
        return new SystemResult(system.Id, system.Name, s, boards, unreached);
    }

    /// <summary>The network walked from the boards: each board's circuits, sub-boards by their demand (worked out once each).</summary>
    sealed class Walk(IModelView m, ElectricalSettings s)
    {
        readonly Dictionary<string, BoardResult> boards = [];
        readonly HashSet<string> busy = [];
        public readonly HashSet<string> Reached = [];

        public BoardResult Board(Entity board)
        {
            if (boards.TryGetValue(board.Id, out var done)) return done;
            busy.Add(board.Id);
            var circuits = new List<CircuitResult>();
            var ports = Nodes.LocalPorts(m, board).ToDictionary(p => p.Key, p => p);
            foreach (var (run, end, port) in Runs.OnNode(m, board.Id).OrderBy(x => x.Run.Name, StringComparer.Ordinal).ToList())
            {
                if (circuits.Any(c => c.Id == run.Id)) continue;
                var tree = Tree(run, end, board.Id);
                // A run that reaches another board and comes into this one (on an incoming port, or by its end: drawn from the
                // board above) is this board's feeder, the circuit of the board it leaves (forum topic 451: boards joined by one run).
                if (tree.Boards.Count > 0 && (ports.TryGetValue(port, out var p) && p.Flow == Flow.In || end == "end")) continue;
                circuits.Add(Circuit(board, run, end, tree));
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

        sealed record TreeOf(Vertex Root, List<string> Boards, List<Entity> Loads, List<Entity> Runs);

        /// <summary>The tree of what a home run reaches from its board (no vertex twice; a board is a leaf).</summary>
        TreeOf Tree(Entity home, string end, string boardId)
        {
            var seen = new HashSet<string> { boardId };
            var subBoards = new List<string>();
            var loads = new List<Entity>();
            var runs = new List<Entity>();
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
                        case { RunId: { } rid, Station: var st } when !seen.Contains(rid) && m.Get(rid) is { } trunk && Runs.IsRun(trunk): v.Children.Add((RunVertex(trunk, st), at)); break;
                    }
                }
                foreach (var (branch, station) in Runs.BranchesOf(m, run.Id).ToList())
                    if (!seen.Contains(branch.Id))
                    {
                        var onEnd = Runs.EndOf(m, branch, "start")?.RunId == run.Id ? "start" : "end";
                        v.Children.Add((RunVertex(branch, onEnd == "start" ? 0 : PlanLength(branch)), station));
                    }
                return v;
            }
            Vertex NodeVertex(Entity node)
            {
                seen.Add(node.Id);
                Reached.Add(node.Id);
                var v = new Vertex { Id = node.Id };
                if (IsBoard(node))
                {
                    subBoards.Add(node.Id);
                    // A sub-board: one load, its own demand (none while it is being worked out: a loop back to a board above).
                    v.Own = busy.Contains(node.Id) ? 0 : Board(node).Demand;
                    if (v.Own > 0) loads.Add(node);
                    return v;
                }
                v.Own = Load(m, node);
                if (v.Own > 0) loads.Add(node);
                foreach (var d in Frames.IsFrame(node) ? Frames.DevicesIn(m, node) : []) Reached.Add(d.Id);
                foreach (var (run, e, _) in Runs.OnNode(m, node.Id).ToList())
                    if (!seen.Contains(run.Id)) v.Children.Add((RunVertex(run, e == "start" ? 0 : PlanLength(run)), 0));
                return v;
            }
            var root = RunVertex(home, end == "start" ? 0 : PlanLength(home));
            Sum(root);
            return new TreeOf(root, subBoards, loads, runs);
        }

        static double Sum(Vertex v)
        {
            v.Total = v.Own + v.Children.Sum(c => Sum(c.Child));
            v.Count = (v.Own > 0 ? 1 : 0) + v.Children.Sum(c => c.Child.Count);
            return v.Total;
        }

        static double? FaultCurrent(Entity board) => board.NumOrNull("faultCurrent") is { } k && k > 0 ? k : null;

        /// <summary>How a run (or a circuit on its home run) is laid: its own method, grouping and ambient, else those given, else the system's.</summary>
        Installation Laid(Entity e, Installation? over)
        {
            var (name, mf) = s.Method(e.Str("method") is { } own && s.Methods.Any(x => x.Name == own) ? own : over?.Method);
            var grouped = e.NumOrNull("grouped") is { } g && g >= 1 ? (int)g : over?.Grouped ?? 1;
            var ambient = e.NumOrNull("ambient") is { } a ? a : over?.Ambient ?? s.Ambient;
            return new Installation(name, mf, grouped, s.GroupingFor(grouped), ambient, s.AmbientFactor(ambient));
        }

        /// <summary>The current a cable must carry: its own, and with a device of rated current In, In and k In / k₂ (so that I2 ≤ k₂ Iz).</summary>
        static double Needed(double amps, Protection? device) =>
            device?.Rated is { } i ? Math.Max(amps, Math.Max(i, i * device.I2Ratio / device.I2Limit)) : amps;

        /// <summary>The circuit's protective device as set on its home run; null when none is (no kind and no rated current).</summary>
        Protection? DeviceOf(Entity home, Entity board, double ib)
        {
            var kind = home.Str("protection") is { } k && Protection.Kinds.Contains(k) ? k : null;
            var rated = home.NumOrNull("rated") is { } r && r > 0 ? r : (double?)null;
            if (kind == null && rated == null) return null;
            kind ??= Protection.Mcb;
            return new Protection(kind, rated, home.Str("curve") is { } c && Protection.Curves.Contains(c) ? c : null,
                home.NumOrNull("breaking") is { } b && b > 0 ? b : null, home.NumOrNull("residual") is { } rc && rc > 0 ? rc : null,
                ib, null, s.I2Ratio(kind), s.I2Limit, FaultCurrent(board));
        }

        double PlanLength(Entity run)
        {
            var pts = Runs.Points(run);
            double l = 0;
            for (var i = 1; i < pts.Count; i++) l += (pts[i] - pts[i - 1]).Length;
            return l;
        }

        CircuitResult Circuit(Entity board, Entity home, string end, TreeOf tree)
        {
            var loads = tree.Loads;
            var use = home.Str("use") is { } u && Uses.Contains(u) ? u : loads.Count > 0 && loads.All(IsLight) ? Lighting : Power;
            var phases = Phases(home);
            var cos = home.NumOrNull("cosPhi") is { } c && c > 0 && c <= 1 ? c : s.CosPhi;
            var factor = home.NumOrNull("demandFactor") is { } f && f > 0 && f <= 1 ? f : s.Factor(use);
            var section = home.NumOrNull("section") is { } sec && sec > 0 ? sec : s.Section(use);
            var conductor = home.Str("conductor") is { } cd && Conductors.Contains(cd) ? cd : "copper";
            var limit = home.NumOrNull("dropLimit") is { } l && l > 0 ? l : s.Limit(use);
            var laid = Laid(home, null);
            var connected = tree.Root.Total;
            var demand = connected * factor;
            var current = Current(demand, phases, cos, s);
            var device = DeviceOf(home, board, current);
            var runs = new List<RunResult>();
            var drops = new Dictionary<string, double>();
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
                var sec = run.NumOrNull("section") is { } own && own > 0 ? own : section;
                var cond = run.Str("conductor") is { } oc && Conductors.Contains(oc) ? oc : conductor;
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
                var amps = Current(v.Total * factor, phases, cos, s);
                var runLaid = run.Id == home.Id ? laid : Laid(run, laid);
                var table = s.Capacity(cond, sec);
                runs.Add(new RunResult(run.Id, amps, length3d, sec, cond, worst, dropIn + worst, v.Total * factor, v.Count, table * runLaid.Factor,
                    s.Suggested(cond, Needed(amps, device), runLaid.Factor), runLaid));
            }
            Down(tree.Root, 0);
            var farthest = loads.Select(x => (x.Id, Drop: drops.GetValueOrDefault(x.Id))).OrderByDescending(x => x.Drop).FirstOrDefault();
            var dropV = farthest.Id != null ? farthest.Drop : runs.Select(r => r.DropAtEnd).DefaultIfEmpty(0).Max();
            var result = new CircuitResult(home.Id, board.Id, home.Str("circuit") is { Length: > 0 } name ? name : home.Name, use, phases, cos, factor, section, conductor,
                connected, demand, current, runs.Sum(r => r.Length), dropV, 100 * dropV / s.U0, limit, farthest.Id,
                runs, [.. loads.Select(x => x.Id)], drops, s.Capacity(conductor, section) * laid.Factor, s.Suggested(conductor, Needed(current, device), laid.Factor),
                laid, device, s.SuggestedRating(current));
            return device == null ? result : result with { Device = device with { Iz = result.Iz } };
        }
    }

    // ─── JSON ───────────────────────────────────────────────────────────────

    static double R(double v, int digits = 3) => Math.Round(v, digits);

    public static JsonObject Json(SystemResult r) => new()
    {
        ["id"] = r.Id, ["name"] = r.Name, ["settings"] = r.Settings.ToJson(),
        ["boards"] = new JsonArray([.. r.Boards.Select(b => (JsonNode)Json(b))]),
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
        ["id"] = c.Id, ["boardId"] = c.BoardId, ["name"] = c.Name, ["use"] = c.Use, ["phases"] = c.Phases, ["cosPhi"] = c.CosPhi, ["demandFactor"] = c.DemandFactor,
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
    /// What the calculation says of one element (Properties): a board's result; a home run's circuit with its own run; a run's piece of its
    /// circuit; a box's or a device's load, its circuit and the drop where it is. Null when the element is in no electrical result.
    /// </summary>
    public static JsonObject? OfElement(IModelView m, string id)
    {
        var e = m.Get(id);
        if (e == null) return null;
        var systemId = e.Str("systemId");
        if (systemId == null || m.Get(systemId) is not { Class: Systems.Class } system || Systems.Service(system) != Services.Electrical) return null;
        var r = Of(m, system);
        foreach (var b in r.Boards)
        {
            if (b.Id == id) return new JsonObject { ["kind"] = "board", ["board"] = Json(b), ["settings"] = r.Settings.ToJson() };
            foreach (var c in b.Circuits)
            {
                var run = c.Runs.FirstOrDefault(x => x.RunId == id);
                if (run != null) return new JsonObject { ["kind"] = c.Id == id ? "circuit" : "run", ["circuit"] = Summary(c), ["run"] = Json(run), ["board"] = b.Name };
                var at = Frames.FrameOf(m, id)?.Id ?? id;
                if (c.Drops.TryGetValue(at, out var drop))
                {
                    return new JsonObject { ["kind"] = "load", ["load"] = R(Load(m, e), 1), ["circuit"] = Summary(c), ["board"] = b.Name, ["drop"] = R(drop), ["dropPercent"] = R(100 * drop / r.Settings.U0) };
                }
            }
        }
        if (Load(m, e) > 0) return new JsonObject { ["kind"] = "load", ["load"] = R(Load(m, e), 1), ["circuit"] = null };
        return null;
    }

    static JsonObject Summary(CircuitResult c)
    {
        var o = Json(c);
        o.Remove("runs");
        return o;
    }
}
