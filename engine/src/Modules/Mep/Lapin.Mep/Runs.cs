using System.Text.Json.Nodes;
using Lapin.Architecture;
using Lapin.Geometry;
using Lapin.Model;
using Lapin.Platform;

namespace Lapin.Mep;

/// <summary>What one end of a run is on: a node's port, or a station of another run (a junction), or nothing.</summary>
public sealed record RunEnd(string? NodeId, string? Port, string? RunId, double Station);

/// <summary>
/// A run of a system: a polyline drawn in plan on a storey, at an elevation
/// (its own, or its system's for its plane), of a size (its own, or the
/// system's), single or paired (supply and return, a separation apart). Its
/// ends connect to nodes' ports or to other runs (a junction, with a tee),
/// through <c>IfcRelConnectsPorts</c> relationships: the run relates, the
/// node or the trunk is related, the attributes say which end and which
/// port, or the station. A connected end follows its port: the first (or
/// last) leg is kept axis-aligned to meet it. The body: tubes along the
/// centreline with rounded corners, a tee at each junction, a reducer where
/// the size changes; a drainage run falls at its slope from its upstream end.
/// Its class is the service's (pipe, duct, cable segment).
/// </summary>
public static partial class Runs
{
    public static readonly string[] Classes = ["IfcPipeSegment", "IfcDuctSegment", "IfcCableSegment"];
    public const string Connects = "IfcRelConnectsPorts";

    public static bool IsRun(Entity e) => Classes.Contains(e.Class) && e.Attrs.ContainsKey("points") && e.Attrs.ContainsKey("systemId");
    public static IEnumerable<Entity> Of(IModelView m, string systemId) => Classes.SelectMany(m.OfClass).Where(e => IsRun(e) && e.Str("systemId") == systemId);
    public static IEnumerable<Entity> All(IModelView m) => Classes.SelectMany(m.OfClass).Where(IsRun);

    /// <summary>The run's points as drawn; one whose coordinates are not numbers is left out (as every module reads stored points).</summary>
    public static List<Vec2> Points(Entity e) => Args.StoredPoints(e.Attrs["points"]);

    /// <summary>A run straight from port to port (forum topic 451): its ends on their ports, its height going evenly from one to the other.</summary>
    public static bool IsDirect(Entity run) => run.Attrs["direct"] is JsonValue v && v.TryGetValue<bool>(out var d) && d;
    public static JsonArray J(IEnumerable<Vec2> pts) => new(pts.Select(p => (JsonNode)new JsonArray(p.X, p.Y)).ToArray());

    public static Entity? SystemOf(IModelView m, Entity run) => m.Get(run.Str("systemId") ?? "") is { Class: Systems.Class } s ? s : null;

    /// <summary>
    /// What the run takes from its system, with its own values over it; the material by its id (<see cref="RunMaterials"/>); the
    /// insulation's thickness round each pipe or duct (report #284; a fuel pipe's never: it goes in sleeves; none known without a system).
    /// </summary>
    public sealed record Setting(string Service, double Size, double Elevation, bool Pair, double Separation, double Slope, double BendRadius, string? Material, double Insulation = 0);

    public static Setting SettingOf(IModelView m, Entity run)
    {
        var system = SystemOf(m, run);
        var d = system != null ? Systems.Of(system) : SystemDefaults.For(Services.Heating);
        var service = system != null ? Systems.Service(system) : Services.Heating;
        var material = run.Str("material") ?? d.Material;
        // The bend radius the material takes (when its rules are known), unless the system or the run sets one.
        var bend = run.NumOrNull("bendRadius") ?? (Json.Number((system?.Attrs["defaults"] as JsonObject)?["bendRadius"]) is { } sb ? sb : MepHooks.Laying?.BendRadius(service, material) ?? d.BendRadius);
        return new(service, run.NumOrNull("size") ?? d.Size, run.NumOrNull("elevation") ?? d.ElevationOf(run.Str("plane")),
            run.Attrs["pair"] is JsonValue pv && pv.TryGetValue<bool>(out var pair) ? pair : d.Pair, run.NumOrNull("separation") ?? d.Separation,
            run.NumOrNull("slope") ?? d.Slope, bend, material, Services.IsFuel(service) ? 0 : Math.Max(0, run.NumOrNull("insulation") ?? (system != null ? d.Insulation : 0)));
    }

    // ─── Connections ────────────────────────────────────────────────────────

    /// <summary>The run's connection at an end ("start" or "end"), if any.</summary>
    public static Relation? Connection(IModelView m, string runId, string end) =>
        m.RelationsOf(runId, Connects).FirstOrDefault(r => r.Relating == runId && (string?)r.Attrs?["end"] == end);

    public static RunEnd? EndOf(IModelView m, Entity run, string end)
    {
        if (Connection(m, run.Id, end) is not { } c || c.Related.Count == 0) return null;
        var other = m.Get(c.Related[0]);
        if (other == null) return null;
        return IsRun(other) ? new RunEnd(null, null, other.Id, Json.Number(c.Attrs?["station"]) ?? 0) : new RunEnd(other.Id, (string?)c.Attrs?["port"], null, 0);
    }

    /// <summary>The runs that start or end on this node's port, by port key.</summary>
    public static IEnumerable<(Entity Run, string End, string Port)> OnNode(IModelView m, string nodeId) =>
        m.RelationsOf(nodeId, Connects).Where(r => r.Related.Contains(nodeId)).Select(r => (m.Get(r.Relating), (string?)r.Attrs?["end"] ?? "start", (string?)r.Attrs?["port"] ?? ""))
            .Where(x => x.Item1 != null && IsRun(x.Item1!)).Select(x => (x.Item1!, x.Item2, x.Item3));

    /// <summary>The branches that leave this run, with their stations.</summary>
    public static IEnumerable<(Entity Branch, double Station)> BranchesOf(IModelView m, string runId) =>
        m.RelationsOf(runId, Connects).Where(r => r.Related.Contains(runId) && r.Relating != runId).Select(r => (m.Get(r.Relating), Json.Number(r.Attrs?["station"]) ?? 0))
            .Where(x => x.Item1 != null && IsRun(x.Item1!)).Select(x => (x.Item1!, x.Item2));

    /// <summary>Whether a node's port has a run on it (a paired port counts with its pair).</summary>
    public static bool PortTaken(IModelView m, Entity node, string key) => RunsOnPort(m, node, key).Any();

    /// <summary>The runs on a node's port (a paired port's with its pair's), each with the end that is on it, oldest connection first.</summary>
    public static IEnumerable<(Entity Run, string End)> RunsOnPort(IModelView m, Entity node, string key)
    {
        var pair = Nodes.LocalPorts(m, node).FirstOrDefault(p => p.Key == key)?.Pair;
        return OnNode(m, node.Id).Where(x => x.Port == key || (pair != null && x.Port == pair)).Select(x => (x.Run, x.End));
    }

    /// <summary>
    /// Whether a port can take one more run: it has none, or it takes several (<see cref="RolePort.Many"/>, an electrical box's).
    /// The run's own end (<paramref name="runId"/>, <paramref name="end"/>) does not count: it may be put back where it is.
    /// </summary>
    public static bool PortAvailable(IModelView m, Entity node, RolePort port, string? runId = null, string? end = null) =>
        port.Many || !RunsOnPort(m, node, port.Key).Any(x => x.Run.Id != runId || x.End != end);

    /// <summary>
    /// The port a run's end takes on a node: the one named, else the first available port of the run's service, in this
    /// order: the right way (a run's start leaves a port that gives out; its end arrives at one that takes in), a free one, else one
    /// that takes several runs (an electrical box's: a consumer unit's circuits all leave its "out"); then the other way, the same.
    /// A paired run takes the supply port and its pair.
    /// </summary>
    public static RolePort PickPort(IModelView m, Entity node, string service, string end, string? key, string? runId = null)
    {
        if (!Nodes.IsNode(node)) throw new CommandException("Not a node.");
        var ports = Nodes.LocalPorts(m, node).Where(p => Roles.Takes(p, service)).ToList();
        if (ports.Count == 0) throw new CommandException($"„{node.Name}” has no port for {Services.Label(service).ToLowerInvariant()}.");
        if (key != null) return ports.FirstOrDefault(p => p.Key == key) ?? throw new CommandException($"„{node.Name}” has no port „{key}” for that service.");
        var want = end == "start" ? Flow.Out : Flow.In;
        bool Way(RolePort p) => p.Flow == want || p.Flow == Flow.Both;
        var free = ports.Where(p => !RunsOnPort(m, node, p.Key).Any(x => x.Run.Id != runId || x.End != end)).ToList();
        var many = ports.Where(p => p.Many).ToList();
        return free.FirstOrDefault(Way) ?? many.FirstOrDefault(Way) ?? free.FirstOrDefault() ?? many.FirstOrDefault()
            ?? throw new CommandException($"Every port of „{node.Name}” has a run on it already.");
    }

    /// <summary>
    /// A run's end put on a node's port (the one named, else the first available, <see cref="PickPort"/>); an end already on
    /// something is moved there (a port changed: the same command), in one step.
    /// </summary>
    public static void Connect(ICommandContext ctx, Entity run, string end, Entity node, string? key)
    {
        if (end is not ("start" or "end")) throw new CommandException("A run connects at its start or its end.");
        var setting = SettingOf(ctx.Model, run);
        var port = PickPort(ctx.Model, node, setting.Service, end, key, run.Id);
        if (!PortAvailable(ctx.Model, node, port, run.Id, end)) throw new CommandException($"Port „{port.Key}” of „{node.Name}” has a run on it already.");
        Disconnect(ctx, run, end);
        ctx.AddRelation(new Relation(ctx.NewId(), Connects, run.Id, [node.Id], new JsonObject { ["end"] = end, ["port"] = port.Key }));
    }

    /// <summary>A junction: the run's end on a station of another run of the same system (a tee there).</summary>
    public static void ConnectToRun(ICommandContext ctx, Entity run, string end, Entity trunk, double station)
    {
        if (trunk.Id == run.Id) throw new CommandException("A run cannot branch off itself.");
        if (trunk.Str("systemId") != run.Str("systemId")) throw new CommandException("A branch joins a run of its own system.");
        if (DependsOn(ctx.Model, trunk, run.Id)) throw new CommandException($"„{trunk.Name}” is already joined to „{run.Name}” through its ends: the runs would close a loop.");
        var length = Pipes.Length(Points(trunk));
        Disconnect(ctx, run, end);
        ctx.AddRelation(new Relation(ctx.NewId(), Connects, run.Id, [trunk.Id], new JsonObject { ["end"] = end, ["station"] = Math.Clamp(station, 0, Math.Max(0, length)) }));
    }

    /// <summary>
    /// Whether the run's ends lead, from junction to junction, to the run
    /// <paramref name="targetId"/>: its centreline would then be built from
    /// that run's, so a junction the other way would close a loop.
    /// </summary>
    public static bool DependsOn(IModelView m, Entity run, string targetId)
    {
        var seen = new HashSet<string>();
        var todo = new Stack<Entity>([run]);
        while (todo.TryPop(out var r))
        {
            if (!seen.Add(r.Id)) continue;
            foreach (var end in new[] { "start", "end" })
                if (EndOf(m, r, end) is { RunId: { } next })
                {
                    if (next == targetId) return true;
                    if (m.Get(next) is { } e && IsRun(e)) todo.Push(e);
                }
        }
        return false;
    }

    public static void Disconnect(ICommandContext ctx, Entity run, string end)
    {
        if (Connection(ctx.Model, run.Id, end) is { } c) ctx.RemoveRelation(c.Id);
    }

    // ─── The centreline as built ───────────────────────────────────────────

    /// <summary>
    /// The run's centreline as built. In plan, a connected end moves to its
    /// port (or its junction), and the leg next to it stays axis-aligned by
    /// sliding its other point across. In height: a level run lies at its
    /// elevation and jogs vertically to a port at another height; a sloped run
    /// (drainage) starts at its upstream port and falls — to its downstream
    /// port when it has one, else at its slope.
    /// </summary>
    public static List<Vec3> Centreline(IModelView m, Entity run, Setting s, out double z0) => Centreline(m, run, s, out z0, out _);

    /// <summary>
    /// A point's own elevations above its storey: where the run arrives at it and
    /// where it leaves (null: the run's elevation). They differ where the run
    /// rises or drops at the point, as it does where its plane changes while it
    /// is drawn: a vertical leg there, with a bend at each end, the run one
    /// element still. Stored as a number, or as <c>[in, out]</c> for a rise.
    /// </summary>
    public readonly record struct PointLevel(double? In, double? Out)
    {
        public static PointLevel At(double? level) => new(level, level);
        public bool Rises => In != Out;
        public bool None => In == null && Out == null;
    }

    /// <summary>One point's levels as stored or given: a number, null, or [in, out].</summary>
    public static PointLevel LevelOf(JsonNode? x) => x is JsonArray p && p.Count == 2 ? new(Json.Number(p[0]), Json.Number(p[1])) : PointLevel.At(Json.Number(x));

    static JsonNode? Num(double? v) => v is { } x ? JsonValue.Create(Math.Round(x, 4)) : null;

    /// <summary>Levels as stored: a number where the run passes at one height, [in, out] where it rises; null when none is the run's own.</summary>
    public static JsonArray? LevelsJson(IEnumerable<PointLevel> levels)
    {
        var all = levels.ToList();
        if (all.All(l => l.None)) return null;
        return new JsonArray(all.Select(l => l.Rises ? new JsonArray(Num(l.In), Num(l.Out)) : Num(l.In)).ToArray());
    }

    /// <summary>The run's own levels, point by point (a rise is a point whose two differ), when it has any.</summary>
    public static List<PointLevel>? PointLevelsOf(Entity run)
    {
        if (run.Attrs["levels"] is not JsonArray a || a.Count != Points(run).Count) return null;
        var o = a.Select(LevelOf).ToList();
        return o.Any(l => !l.None) ? o : null;
    }

    /// <summary>A run's own elevations, one per point (above its storey; null: the run's elevation), when it has them; at a rise, the level the run arrives at.</summary>
    public static List<double?>? LevelsOf(Entity run) => PointLevelsOf(run)?.Select(l => l.In).ToList();

    /// <summary>
    /// Levels carried onto new points: a point where an old one was keeps its
    /// levels (a rise its two); with as many points as before, one moved off the
    /// old line keeps the levels of the point it was; a new one takes the level
    /// of the old line where it falls (between two levels, in proportion). Null
    /// when the run had none. <paramref name="byIndex"/>: the same points
    /// moved (a handle dragged, a leg slid), each keeping its own levels
    /// wherever it went, along its leg too.
    /// </summary>
    public static JsonArray? RemapLevels(IReadOnlyList<Vec2> oldPts, IReadOnlyList<PointLevel>? oldLevels, IReadOnlyList<Vec2> newPts, double baseLevel, bool byIndex = false)
    {
        if (oldLevels == null || oldPts.Count != oldLevels.Count || oldPts.Count < 2) return null;
        if (byIndex && newPts.Count == oldPts.Count) return LevelsJson(oldLevels);
        var o = new List<PointLevel>();
        for (var k = 0; k < newPts.Count; k++)
        {
            var p = newPts[k];
            var same = k < oldPts.Count && (oldPts[k] - p).Length < 1e-6 ? k : Enumerable.Range(0, oldPts.Count).FirstOrDefault(i => (oldPts[i] - p).Length < 1e-6, -1);
            if (same >= 0) { o.Add(oldLevels[same]); continue; }
            var (station, off) = Pipes.Nearest(oldPts, p);
            if (newPts.Count == oldPts.Count && off > 1e-6) { o.Add(oldLevels[k]); continue; }
            var (_, leg, _) = Pipes.AtStation(oldPts, station);
            var next = Math.Min(leg + 1, oldPts.Count - 1);
            // Along a leg: from where it leaves its first point to where it arrives at the next.
            double? from = oldLevels[leg].Out, to = oldLevels[next].In;
            double s0 = 0; for (var i = 1; i <= leg; i++) s0 += (oldPts[i] - oldPts[i - 1]).Length;
            var len = (oldPts[next] - oldPts[leg]).Length;
            var t = len > 1e-9 ? Math.Clamp((station - s0) / len, 0, 1) : 0;
            double a0 = from ?? baseLevel, a1 = to ?? baseLevel;
            o.Add(PointLevel.At(from == null && to == null ? null : Math.Round(a0 + (a1 - a0) * t, 4)));
        }
        return LevelsJson(o);
    }

    /// <summary>The same, from levels of one height per point.</summary>
    public static JsonArray? RemapLevels(IReadOnlyList<Vec2> oldPts, IReadOnlyList<double?>? oldLevels, IReadOnlyList<Vec2> newPts, double baseLevel) =>
        RemapLevels(oldPts, oldLevels?.Select(PointLevel.At).ToList(), newPts, baseLevel);

    /// <summary>
    /// The run's route in plan as built, what the plan draws: a connected end
    /// moved onto its port (or its junction), the leg next to it kept in its
    /// direction by sliding its other point along the leg after it; a rigid
    /// material's elbow between two ends that no longer line up.
    /// <c>Source</c>: which of the run's own points each one is. It is what
    /// is written back into the run when what an end is on moves
    /// (<see cref="Refollow"/>), so the run's points are where it is drawn.
    /// </summary>
    static (List<Vec2> Points, List<int?> Source, List<PointLevel>? Levels, Vec3? StartAt, Vec3? EndAt) Follow(IModelView m, Entity run, Setting s, double zRun, HashSet<string>? visiting = null)
    {
        // The runs whose centrelines are being built for this one: a junction back onto one of them (a loop left by an older file) is not followed.
        visiting ??= [];
        visiting.Add(run.Id);
        var pts = Points(run);
        var levels = PointLevelsOf(run);
        var direct = IsDirect(run);
        var src = Enumerable.Range(0, pts.Count).Select(i => (int?)i).ToList();
        Vec3? startAt = null, endAt = null;
        if (pts.Count < 2) return (pts, src, levels, null, null);
        foreach (var end in new[] { "start", "end" })
        {
            var i = end == "start" ? 0 : pts.Count - 1;
            if (EndOf(m, run, end) is not { } e) continue;
            Vec3? at = null;
            if (e.NodeId != null && m.Get(e.NodeId) is { } node && Nodes.Port(m, node, e.Port ?? "") is { } port)
            {
                // A paired run meets the middle of the pair; a single one its port.
                at = port.At;
                var pair = Nodes.LocalPorts(m, node).FirstOrDefault(p => p.Key == port.Port.Pair);
                if (s.Pair && pair != null && Nodes.Port(m, node, pair.Key) is { } other) at = (port.At + other.At) * 0.5;
            }
            else if (e.RunId != null && !visiting.Contains(e.RunId) && m.Get(e.RunId) is { } trunk && IsRun(trunk))
            {
                var line = Centreline(m, trunk, SettingOf(m, trunk), out _, out _, [.. visiting]);
                var (p2, _, _) = Pipes.AtStation(Points(trunk), e.Station);
                at = new Vec3(p2.X, p2.Y, line.Count > 0 ? ZAt(line, p2) : zRun);
            }
            if (at is not { } a) continue;
            // Straight from port to port (forum topic 451): the end goes onto its port as it is, no leg kept square.
            if (direct) { pts[i] = a.Xy; if (i == 0) startAt = a; else endAt = a; continue; }
            var next = i == 0 ? 1 : pts.Count - 2;
            var after = i == 0 ? 2 : pts.Count - 3;
            if (next != i)
            {
                var leg = pts[next] - pts[i];
                // The end leg keeps its direction: its other point slides along the leg after it to stay in line with the moved end.
                var moved = after >= 0 && after < pts.Count && after != i && Pipes.Intersect(a.Xy, leg, pts[after], pts[next] - pts[after]) is { } x ? x
                    : Math.Abs(leg.X) >= Math.Abs(leg.Y) ? new Vec2(pts[next].X, a.Y) : new Vec2(a.X, pts[next].Y);
                pts[next] = moved;
            }
            pts[i] = a.Xy;
            if (i == 0) startAt = a; else endAt = a;
        }
        // A rigid material between two ends that no longer line up on its directions: an elbow between them (the rules come with mep-pro).
        if (!direct && pts.Count == 2 && MepHooks.Laying is { } laying && laying.Breaks(s.Service, s.Material, pts))
        {
            var d = pts[1] - pts[0];
            pts.Insert(1, Math.Abs(d.X) >= Math.Abs(d.Y) ? new Vec2(pts[1].X, pts[0].Y) : new Vec2(pts[0].X, pts[1].Y));
            src.Insert(1, null);
            if (levels != null) levels.Insert(1, PointLevel.At(levels[0].Out is { } l0 && levels[1].In is { } l1 ? (l0 + l1) / 2 : levels[0].Out ?? levels[1].In));
            // A material that turns less than a right angle cuts the elbow into the turns it may make.
            var laid = laying.Lay(s.Service, s.Material, pts);
            if (laid.Count != pts.Count) { pts = laid; src = [.. pts.Select((_, k) => k == 0 ? (int?)0 : k == pts.Count - 1 ? 1 : null)]; levels = null; }
        }
        return (pts, src, levels, startAt, endAt);
    }

    /// <summary>The run's points as it is drawn in plan: its ends on what they are on.</summary>
    public static List<Vec2> Followed(IModelView m, Entity run)
    {
        var s = SettingOf(m, run);
        return Follow(m, run, s, Nodes.StoreyZ(m, run) + s.Elevation).Points;
    }

    /// <summary>
    /// The run's centreline in 3D. <paramref name="vertexOf"/> tells, for each
    /// of its points, which of the run's own points it is (null: a jog to a
    /// port, or an elbow the material asked for).
    /// </summary>
    public static List<Vec3> Centreline(IModelView m, Entity run, Setting s, out double z0, out List<int?> vertexOf) => Centreline(m, run, s, out z0, out vertexOf, null);

    static List<Vec3> Centreline(IModelView m, Entity run, Setting s, out double z0, out List<int?> vertexOf, HashSet<string>? visiting)
    {
        z0 = Nodes.StoreyZ(m, run);
        var zRun = z0 + s.Elevation;
        vertexOf = [];
        if (Points(run).Count < 2) return [];
        var (pts, src, levels, startAt, endAt) = Follow(m, run, s, zRun, visiting);
        var o = new List<Vec3>(pts.Count + 2);
        // Straight from port to port (forum topic 451): from its start's port to its end's in one even line, no drop to its plane.
        if (IsDirect(run) && (startAt != null || endAt != null))
        {
            double zA = startAt?.Z ?? zRun, zB = endAt?.Z ?? zRun, total = Pipes.Length(pts), station = 0;
            for (var i = 0; i < pts.Count; i++)
            {
                if (i > 0) station += (pts[i] - pts[i - 1]).Length;
                o.Add(new Vec3(pts[i].X, pts[i].Y, total > 1e-9 ? zA + (zB - zA) * station / total : zA));
                vertexOf.Add(src[i]);
            }
            return o;
        }
        // The run's own elevations, set in its profile: each point at its own, the ends jogging to their ports.
        if (levels != null)
        {
            if (startAt is { } sl && Math.Abs(sl.Z - (z0 + (levels[0].In ?? s.Elevation))) > 1e-6) { o.Add(sl); vertexOf.Add(null); }
            for (var i = 0; i < pts.Count; i++)
            {
                // A rise at the point (its plane changed there): straight up or down, the point once at each height.
                double zIn = z0 + (levels[i].In ?? s.Elevation), zOut = z0 + (levels[i].Out ?? s.Elevation);
                o.Add(new Vec3(pts[i].X, pts[i].Y, zIn)); vertexOf.Add(src[i]);
                if (Math.Abs(zOut - zIn) > 1e-6) { o.Add(new Vec3(pts[i].X, pts[i].Y, zOut)); vertexOf.Add(src[i]); }
            }
            if (endAt is { } el && Math.Abs(el.Z - (z0 + (levels[^1].Out ?? s.Elevation))) > 1e-6) { o.Add(el); vertexOf.Add(null); }
            return o;
        }
        if (s.Slope > 1e-9)
        {
            var zStart = startAt?.Z ?? zRun;
            var total = Pipes.Length(pts);
            double station = 0;
            for (var i = 0; i < pts.Count; i++)
            {
                if (i > 0) station += (pts[i] - pts[i - 1]).Length;
                var z = endAt is { } eAt && total > 1e-9 ? zStart + (eAt.Z - zStart) * (station / total) : zStart - s.Slope * station;
                o.Add(new Vec3(pts[i].X, pts[i].Y, z));
                vertexOf.Add(src[i]);
            }
            return o;
        }
        if (startAt is { } sa && Math.Abs(sa.Z - zRun) > 1e-6) { o.Add(sa); vertexOf.Add(null); }
        for (var i = 0; i < pts.Count; i++) { o.Add(new Vec3(pts[i].X, pts[i].Y, zRun)); vertexOf.Add(src[i]); }
        if (endAt is { } ea && Math.Abs(ea.Z - zRun) > 1e-6) { o.Add(ea); vertexOf.Add(null); }
        return o;
    }

    /// <summary>The centreline's height where it passes nearest a point in plan.</summary>
    public static double ZAt(List<Vec3> line, Vec2 p)
    {
        var best = double.PositiveInfinity; var z = line[0].Z;
        for (var i = 1; i < line.Count; i++)
        {
            var a = line[i - 1].Xy; var d = line[i].Xy - a; var l2 = Vec2.Dot(d, d);
            var t = l2 < 1e-18 ? 0 : Math.Clamp(Vec2.Dot(p - a, d) / l2, 0, 1);
            var dist = (p - (a + d * t)).Length;
            if (dist < best) { best = dist; z = line[i - 1].Z + (line[i].Z - line[i - 1].Z) * t; }
        }
        return z;
    }

    // ─── Geometry ───────────────────────────────────────────────────────────

    public static ElementGeometry? Geometry(Entity run, IModelView m)
    {
        var s = SettingOf(m, run);
        var line = Centreline(m, run, s, out _);
        if (line.Count < 2) return new ElementGeometry([], Diagnostics: ["A run needs two points."]);
        var parts = new List<GeometryPart>();
        var plan = new List<PlanItem>();
        var radius = s.Size / 2;
        var color = s.Service switch { Services.Heating => "#c0392b", Services.ColdWater => "#2e86de", Services.HotWater => "#e67e22", Services.Drainage => "#7f8c8d", Services.Electrical => "#f1c40f",
            Services.Gas => "#e1b12c", Services.FuelOil => "#8e5b3a", Services.FireAlarm => "#d35400", Services.FireWater => "#c0392b", _ => "#95a5a6" };
        var lines = s.Pair ? new[] { ("supply", Shift(line, s.Separation / 2)), ("return", Shift(line, -s.Separation / 2)) } : [("pipe", line)];
        // On the plan: the system's colour and line type (the return's for a pair's return), dashed where the run lies over the cut.
        var system = SystemOf(m, run);
        var style = system != null ? Systems.StyleOf(system) : SystemStyle.For(s.Service);
        foreach (var (name, pts) in lines)
        {
            var (legs, bends) = Pipes.Fillet(pts, Math.Max(radius * 2 * s.BendRadius, radius * 2));
            var tubes = new List<Solid>();
            for (var i = 0; i < legs.Count; i++)
                if ((Services.IsAir(s.Service) && run.NumOrNull("height") is { } h ? Pipes.Box(legs[i].A, legs[i].B, s.Size, h, "pipe") : Pipes.Tube(legs[i].A, legs[i].B, radius, 0, "pipe")) is { } t) tubes.Add(t);
            if (tubes.Count > 0) parts.Add(new GeometryPart(name == "pipe" ? "Pipe" : name == "supply" ? "Supply" : "Return", name == "return" ? "#2e4a9e" : color, Openings.Combine(tubes, "pipe"), null, name));
            var elbows = new List<Solid>();
            foreach (var bend in bends)
                for (var i = 1; i < bend.Count; i++)
                    if (Pipes.Tube(bend[i - 1], bend[i], radius, 0, "bend") is { } t) elbows.Add(t);
            if (elbows.Count > 0) parts.Add(new GeometryPart("Bends", color, Openings.Combine(elbows, "bend"), null, "bend:" + name));
            if (Insulation(s, run, legs, bends, radius) is { } wrap) parts.Add(wrap with { Key = "insulation:" + name });
            var look = style.Of(name);
            foreach (var (piece, lo, hi) in PlanPieces(pts))
                plan.Add(new PlanItem("symbol", false, piece, Style: look.Spec) { Heights = (lo, hi), AboveStyle = look.AboveSpec });
        }
        // A tee where a branch leaves: a short stub across the trunk at the junction.
        foreach (var (branch, station) in BranchesOf(m, run.Id))
        {
            var (at, _, dir) = Pipes.AtStation(Points(run), station);
            var z = ZAt(line, at);
            var across = new Vec3(-dir.Y, dir.X, 0);
            var centre = new Vec3(at.X, at.Y, z);
            if (Pipes.Tube(centre - across * (radius * 1.6), centre + across * (radius * 1.6), radius * 1.15, 0, "tee") is { } tee) parts.Add(new GeometryPart("Tee", color, tee, null, "tee:" + branch.Id));
            plan.Add(new PlanItem("heavy", true, [at + across.Xy * 0.03, at - across.Xy * 0.03, at - across.Xy * 0.03 + dir * 0.03, at + across.Xy * 0.03 + dir * 0.03], Style: style.Line.Spec with { Pattern = null })
                { Heights = (z, z), AboveStyle = style.Line.AboveSpec, Paper = new PaperAnchor(at, Nodes.SymbolScale) });
        }
        // Gas and fuel oil go through walls in sleeves: a short tube round the pipe across each wall it crosses, two ticks on the plan.
        foreach (var sleeve in Sleeves.Of(m, run, s, line))
        {
            if (Pipes.Tube(sleeve.A, sleeve.B, sleeve.Diameter / 2, 0, "sleeve") is { } tube) parts.Add(new GeometryPart("Sleeve", "#7f8c8d", tube, null, "sleeve:" + sleeve.WallId));
            var d = (sleeve.B.Xy - sleeve.A.Xy).Normalized();
            var n = new Vec2(-d.Y, d.X) * Math.Max(0.04, sleeve.Diameter);
            var tick = style.Line.Spec with { Pattern = null };
            // Each tick on its wall face, its length on paper.
            plan.Add(new PlanItem("symbol", false, [sleeve.A.Xy + n, sleeve.A.Xy - n], Style: tick) { Paper = new PaperAnchor(sleeve.A.Xy, Nodes.SymbolScale) });
            plan.Add(new PlanItem("symbol", false, [sleeve.B.Xy + n, sleeve.B.Xy - n], Style: tick) { Paper = new PaperAnchor(sleeve.B.Xy, Nodes.SymbolScale) });
        }
        // A rise or drop inside the run (its plane changed there): the rise node's sign (RunRises.cs).
        plan.AddRange(RiseMarks(m, line));
        plan.Add(new PlanItem("hit", false, Spots(line)));
        return new ElementGeometry(parts, plan, line.Select(p => p.Xy).ToList());
    }

    /// <summary>
    /// The insulation round one pipe or duct (report #284): hollow round its legs and bends, the duct's box grown by it on every
    /// side; an IfcCovering WRAPPING in IFC. The 3D view, sections and clash detection see the run's outside through it. Null: none.
    /// </summary>
    static GeometryPart? Insulation(Setting s, Entity run, List<(Vec3 A, Vec3 B)> legs, List<List<Vec3>> bends, double radius)
    {
        var t = s.Insulation;
        if (t < 1e-6) return null;
        var wrap = new List<Solid>();
        var box = Services.IsAir(s.Service) ? run.NumOrNull("height") : null;
        foreach (var (a, b) in legs)
            if ((box is { } h ? Pipes.HollowBox(a, b, s.Size, h, t, "insulation") : Pipes.Sleeve(a, b, radius, radius + t, "insulation")) is { } w) wrap.Add(w);
        foreach (var bend in bends)
            for (var i = 1; i < bend.Count; i++)
                if (Pipes.Sleeve(bend[i - 1], bend[i], radius, radius + t, "insulation") is { } w) wrap.Add(w);
        return wrap.Count == 0 ? null : new GeometryPart("Insulation", "#e4ddc8", Openings.Combine(wrap, "insulation"))
            { Ifc = new PartIfcClass("IfcCovering", "WRAPPING", "Insulation") };
    }

    /// <summary>
    /// One pipe of a pair: the centreline shifted sideways in plan. A vertical
    /// jog (two points on one spot in plan, at a port) is shifted as its spot,
    /// so the plan offset never sees a leg of no length.
    /// </summary>
    /// <summary>A 3D line as the plan sees it: a point where it stands, once (a vertical jog is one point).</summary>
    static List<Vec2> Spots(List<Vec3> line)
    {
        var o = new List<Vec2>();
        foreach (var p in line) if (o.Count == 0 || (p.Xy - o[^1]).Length > 1e-9) o.Add(p.Xy);
        return o;
    }

    /// <summary>
    /// A 3D line as the plan draws it by its heights: its legs in plan (a vertical jog draws nothing), those that lie level at
    /// one height joined into one piece, each with the heights it spans (a plan draws it overhead over its cut, beyond under its level).
    /// </summary>
    public static List<(List<Vec2> Points, double Lo, double Hi)> PlanPieces(List<Vec3> line)
    {
        var o = new List<(List<Vec2> Points, double Lo, double Hi)>();
        for (var i = 1; i < line.Count; i++)
        {
            var (a, b) = (line[i - 1], line[i]);
            if ((b.Xy - a.Xy).Length < 1e-9) continue;
            var (lo, hi) = (Math.Min(a.Z, b.Z), Math.Max(a.Z, b.Z));
            if (o.Count > 0 && o[^1] is var last && hi - lo < 1e-6 && last.Hi - last.Lo < 1e-6 && Math.Abs(last.Lo - lo) < 1e-6 && (last.Points[^1] - a.Xy).Length < 1e-9)
                last.Points.Add(b.Xy);
            else o.Add(([a.Xy, b.Xy], lo, hi));
        }
        return o;
    }

    internal static List<Vec3> Shift(List<Vec3> line, double offset)
    {
        var spots = new List<Vec2>();
        var spotOf = new int[line.Count];
        for (var i = 0; i < line.Count; i++)
        {
            if (spots.Count == 0 || (line[i].Xy - spots[^1]).Length > 1e-9) spots.Add(line[i].Xy);
            spotOf[i] = spots.Count - 1;
        }
        if (spots.Count < 2) return line;
        var flat = Pipes.Offset(spots, offset);
        return line.Select((p, i) => new Vec3(flat[spotOf[i]].X, flat[spotOf[i]].Y, p.Z)).ToList();
    }

    public static IEnumerable<QuantitySet> Quantities(Entity run, ElementGeometry? g, IModelView m)
    {
        var s = SettingOf(m, run);
        var line = Centreline(m, run, s, out _);
        double length = 0;
        for (var i = 1; i < line.Count; i++) length += (line[i] - line[i - 1]).Length;
        yield return new QuantitySet("Lapin_Mep", [new("Length", length, "LENGTH"), new("PipeLength", s.Pair ? 2 * length : length, "LENGTH"), new("Size", s.Size, "LENGTH"),
            // Its insulation (report #284): the thickness, and the length of pipe it wraps (both pipes of a pair).
            new("InsulationThickness", s.Insulation, "LENGTH"), new("InsulationLength", s.Insulation > 1e-6 ? (s.Pair ? 2 * length : length) : 0, "LENGTH")]);
    }

    // ─── Commands ───────────────────────────────────────────────────────────

    static List<Vec2> PointsArg(JsonNode? n)
    {
        // A point that is not [x, y] is refused, not drawn at the origin.
        var pts = (n as JsonArray)?.Select((p, i) => Args.Point(p, $"point {i + 1} of the run")).ToList() ?? [];
        if (pts.Count < 2) throw new CommandException("A run needs at least two points [[x, y], …].");
        return pts;
    }

    /// <summary>An end as a command names it: {nodeId, port?} or {runId, station? | at: [x, y]}.</summary>
    static void ConnectEnd(ICommandContext ctx, Entity run, string end, JsonNode? spec)
    {
        if (spec is not JsonObject o) return;
        if ((string?)o["nodeId"] is { } nid)
        {
            var node = ctx.Model.Get(nid) ?? throw new CommandException("There is no such node.");
            if (!Nodes.IsNode(node)) throw new CommandException($"„{node.Name}” is not a node of a system.");
            Connect(ctx, run, end, node, (string?)o["port"]);
        }
        else if ((string?)o["runId"] is { } rid)
        {
            var trunk = ctx.Model.Get(rid) ?? throw new CommandException("There is no such run.");
            if (!IsRun(trunk)) throw new CommandException("Not a run.");
            var station = Json.Number(o["station"]) ?? (Args.TryPoint(o["at"]) is { } at ? Pipes.Nearest(Points(trunk), at).Station : Pipes.Nearest(Points(trunk), Points(run)[end == "start" ? 0 : ^1]).Station);
            ConnectToRun(ctx, run, end, trunk, station);
        }
    }

    /// <summary>The points laid as the material allows (the system's, or the run's own), when its rules are known; else as they are.</summary>
    static List<Vec2> Lay(string service, string? material, IReadOnlyList<Vec2> pts) => MepHooks.Laying?.Lay(service, material, pts) ?? [.. pts];

    public static Entity Draw(ICommandContext ctx, Entity system, string storeyId, JsonObject a)
    {
        var service = Systems.Service(system);
        var given = PointsArg(a["points"]);
        var material = (string?)a["material"] ?? Systems.Of(system).Material;
        var baseLevel = Json.Number(a["elevation"]) ?? Systems.Of(system).ElevationOf((string?)a["plane"]);
        // Its own levels, one per point drawn (a number, null, or [in, out] where its plane changed: a rise there), laid with the points.
        var (laid, levels) = LayWithLevels(service, material, given, a["levels"] is JsonArray lv && lv.Count == given.Count ? [.. lv.Select(LevelOf)] : null, baseLevel);
        var attrs = new JsonObject { ["systemId"] = system.Id, ["points"] = J(laid) };
        foreach (var k in new[] { "elevation", "size", "separation", "slope", "height", "cover", "offset" }) if (Json.Number(a[k]) is { } v) attrs[k] = v;
        if (a["warningTape"] is JsonValue wt && wt.TryGetValue<bool>(out var tape)) attrs["warningTape"] = tape;
        if (a["direct"] is JsonValue dv && dv.TryGetValue<bool>(out var direct) && direct) attrs["direct"] = true;
        if ((string?)a["along"] is { Length: > 0 } along) attrs["along"] = along;
        if (levels != null) attrs["levels"] = levels;
        if ((string?)a["plane"] is "floor" or "ceiling" or "wall") attrs["plane"] = (string)a["plane"]!;
        if (a["pair"] is JsonValue pv && pv.TryGetValue<bool>(out var pair)) attrs["pair"] = pair;
        if ((string?)a["material"] is { Length: > 0 } mat) attrs["material"] = mat;
        var count = Of(ctx.Model, system.Id).Count() + 1;
        var run = new Entity(ctx.NewId(), Services.RunClass(service), (string?)a["name"] is { Length: > 0 } name ? name : $"{Services.Label(service)} run {count}", attrs, "RIGIDSEGMENT");
        ctx.Add(run);
        Spatial.Contain(ctx, storeyId, run.Id);
        ConnectEnd(ctx, run, "start", a["start"]);
        ConnectEnd(ctx, run, "end", a["end"]);
        // Kept as drawn (a short leg the user drew between two corners stays): its points are written where it is drawn once what it is on moves, or its route is edited.
        return ctx.Model.Get(run.Id)!;
    }

    /// <summary>
    /// A fitting dropped on a run: the run is cut at the nearest station into
    /// two, the first ending on the fitting's "in" port, the second starting
    /// on its "out"; what the whole run was connected to stays on the halves.
    /// </summary>
    public static void SplitAt(ICommandContext ctx, Entity run, Entity node)
    {
        var pts = Points(run);
        var (station, dist) = Pipes.Nearest(pts, Nodes.Position(node));
        if (dist > 0.5) throw new CommandException("The fitting must be dropped on the run.");
        var (at, leg, _) = Pipes.AtStation(pts, station);
        var first = pts.Take(leg + 1).Append(at).ToList();
        var second = new List<Vec2> { at }.Concat(pts.Skip(leg + 1)).ToList();
        var endConn = Connection(ctx.Model, run.Id, "end");
        var attrs = run.CloneAttrs();
        attrs["points"] = J(first);
        ctx.Replace(run.With(attrs: attrs));
        var tail = new Entity(ctx.NewId(), run.Class, run.Name + " (after " + node.Name + ")", run.CloneAttrs(), run.PredefinedType);
        tail.Attrs["points"] = J(second);
        ctx.Add(tail);
        if (Spatial.StoreyOf(ctx.Model, run.Id) is { } storey) Spatial.Contain(ctx, storey.Id, tail.Id);
        if (endConn != null)
        {
            ctx.RemoveRelation(endConn.Id);
            ctx.AddRelation(new Relation(ctx.NewId(), Connects, tail.Id, endConn.Related, endConn.Attrs?.DeepClone() as JsonObject));
        }
        // The branches past the cut move to the tail, their stations counted from it.
        foreach (var rel in ctx.Model.RelationsOf(run.Id, Connects).Where(r => r.Related.Contains(run.Id) && r.Relating != run.Id).ToList())
        {
            var st = Json.Number(rel.Attrs?["station"]) ?? 0;
            if (st <= station) continue;
            ctx.RemoveRelation(rel.Id);
            var na = rel.Attrs?.DeepClone() as JsonObject ?? [];
            na["station"] = st - station;
            ctx.AddRelation(new Relation(ctx.NewId(), Connects, rel.Relating, [tail.Id], na));
        }
        var ports = Nodes.LocalPorts(ctx.Model, node);
        var service = SettingOf(ctx.Model, run).Service;
        var inPort = ports.FirstOrDefault(p => Roles.Takes(p, service) && p.Flow == Flow.In) ?? ports[0];
        var outPort = ports.FirstOrDefault(p => Roles.Takes(p, service) && p.Flow == Flow.Out) ?? ports[^1];
        Connect(ctx, ctx.Model.Get(run.Id)!, "end", node, inPort.Key);
        Connect(ctx, ctx.Model.Get(tail.Id)!, "start", node, outPort.Key);
    }

    /// <summary>The fields every run shows.</summary>
    public static readonly FieldDescriptor[] Fields =
    [
        new("size", "Size (diameter)", "length", Min: 0.004), new("height", "Height (rectangular duct)", "length", Min: 0.03),
        new("elevation", "Elevation", "length"), new("plane", "Plane", "choice", Choices: ["floor", "ceiling", "wall"]),
        new("pair", "Pair (supply and return)", "bool"), new("separation", "Separation", "length", Min: 0), new("slope", "Slope", "number", Min: 0, Max: 0.5),
        new("material", "Material", "choice", Choices: [.. RunMaterials.All.Select(x => x.Id)]),
        // Its insulation's thickness over the system's (report #284); 0: none.
        new("insulation", "Insulation", "length", Min: 0),
        new("cover", "Depth (cover)", "length", Min: 0), new("warningTape", "Warning tape", "bool"),
        // Straight from port to port (forum topic 451): no drops to its plane at its ends.
        new("direct", "Straight from port to port", "bool"),
    ];

    public static string Label(string cls) => cls switch { "IfcDuctSegment" => "Duct run", "IfcCableSegment" => "Cable run", _ => "Pipe run" };

    /// <summary>
    /// The storey a run drawn by <c>mep.drawRun</c> goes on: the one it names; with none, the storey of the node or run its start
    /// (else its end) is on, so a run between two boxes on the ground floor is drawn on the ground floor's plan; else the lowest.
    /// </summary>
    public static Entity StoreyFor(IModelView m, JsonObject a)
    {
        if ((string?)a["storeyId"] is { } sid) return Spatial.Require(m, sid, IfcClass.BuildingStorey);
        foreach (var end in new[] { "start", "end" })
            if (a[end] is JsonObject on && ((string?)on["nodeId"] ?? (string?)on["runId"]) is { } id && m.Get(id) is { } at
                && Spatial.StoreyOf(m, at, followHost: true) is { } s && s.Class == IfcClass.BuildingStorey) return s;
        return Spatial.Storeys(m).FirstOrDefault() ?? throw new CommandException("The project has no storey.");
    }

    public static void Register(IModuleRegistry r)
    {
        // A run drawn in plan: points, its own settings (direct: straight from port to port), and what its ends are on ({nodeId, port?} or {runId, station? | at}).
        r.Command("drawRun", "Draw run", (ctx, a) =>
        {
            var system = Systems.Require(ctx.Model, (string?)a["systemId"]);
            var run = Draw(ctx, system, StoreyFor(ctx.Model, a).Id, a);
            return new JsonObject { ["id"] = run.Id };
        });

        r.Command("connect", "Connect run", (ctx, a) =>
        {
            var run = ctx.Model.Get((string?)a["runId"] ?? "") ?? throw new CommandException("Which run?");
            if (!IsRun(run)) throw new CommandException("Not a run.");
            var end = (string?)a["end"] ?? "end";
            ConnectEnd(ctx, run, end, a["to"] ?? a);
            return null;
        });

        r.Command("disconnect", "Disconnect run", (ctx, a) =>
        {
            var run = ctx.Model.Get((string?)a["runId"] ?? "") ?? throw new CommandException("Which run?");
            Disconnect(ctx, run, (string?)a["end"] ?? "end");
            return null;
        });

        // A run's elevations, one per point, above its storey (null: back to the run's elevation); all null: none of its own.
        r.Command("setRunLevels", "Run elevations", (ctx, a) =>
        {
            var run = ctx.Model.Get((string?)a["id"] ?? "") ?? throw new CommandException("Which run?");
            if (!IsRun(run)) throw new CommandException("Not a run.");
            var n = Points(run).Count;
            if (a["levels"] is not JsonArray given || given.Count != n) throw new CommandException($"One elevation per point ({n}), or null.");
            var attrs = run.CloneAttrs();
            // A point's [in, out]: the run rises or drops there.
            if (LevelsJson(given.Select(LevelOf)) is { } levels) attrs["levels"] = levels;
            else attrs.Remove("levels");
            ctx.Replace(run.With(attrs: attrs));
            return null;
        });

        r.Command("setRunPoints", "Move run", (ctx, a) =>
        {
            var run = ctx.Model.Get((string?)a["id"] ?? "") ?? throw new CommandException("Which run?");
            if (!IsRun(run)) throw new CommandException("Not a run.");
            // The elevations follow the points, each its own wherever it is dragged (or come with them); the connected ends stay on what they are on.
            SetRoute(ctx, run, PointsArg(a["points"]), a["levels"] as JsonArray, byIndex: true);
            return null;
        });
        RegisterRouteEdits(r);
        RegisterRises(r);
    }
}
