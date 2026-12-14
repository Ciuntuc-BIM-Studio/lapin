using System.Text.Json.Nodes;
using Lapin.Geometry;
using Lapin.Model;
using Lapin.Platform;

namespace Lapin.Mep;

/// <summary>
/// A water run as worked out (P2): the loading units and fixtures beyond its entry, the design flow (L/s) they ask, its size (m, taken as
/// the bore), the velocity, the friction gradient (Pa/m), its length as built, its friction and fittings losses (kPa), the smallest size
/// of the system's list within the velocity limit, and whether its own velocity is within it.
/// </summary>
public sealed record WaterRun(string RunId, double Units, int Fixtures, double Flow, double Size, double Velocity, double Gradient, double Length,
    double Friction, double Fittings, double? Suggested, bool Ok);

/// <summary>A fixture on a water system: its loading units and flow, its height over the supply (m), the loss to it (kPa), the pressure it needs at the supply (kPa).</summary>
public sealed record WaterFixture(string Id, double Units, double Flow, double Height, double Loss, double MinPressure, double Needed);

/// <summary>
/// A water system (cold or hot) as worked out from its supply: its runs and fixtures, its total units and design flow; the critical
/// fixture (the one needing the most pressure at the supply) and that pressure; the pressure available when the user gave it, and the check.
/// </summary>
public sealed record WaterResult(string Id, string Name, string Service, PlumbingSettings Settings, string? Supply, IReadOnlyList<WaterRun> Runs,
    IReadOnlyList<WaterFixture> Fixtures, double Units, double Flow, string? Critical, double? Needed, double? Available, IReadOnlyList<string> Unreached)
{
    public bool? PressureOk => Available is { } a && Needed is { } n ? a >= n - 1e-9 : null;
}

/// <summary>
/// A drain run as worked out (P3): the discharge units and fixtures upstream of it, the waste flow K √ΣDU (never under the largest
/// fixture's), its size and set slope, the least slope for its size, the fall its ends make (null when it cannot be told), what it carries
/// at the system's fill ratio and slope (Manning), the largest waste it takes, the smallest size that carries the flow and takes that waste.
/// </summary>
public sealed record DrainRun(string RunId, double Units, int Fixtures, double Flow, double Size, double Slope, double MinSlope, double? Fall,
    double Capacity, double LargestWaste, double? Suggested)
{
    public bool SlopeOk => Slope >= MinSlope - 1e-9 && (Fall is not { } f || f >= MinSlope - 1e-6);
    public bool CapacityOk => Flow <= Capacity + 1e-9;
    public bool SizeOk => Size >= LargestWaste - 1e-9;
    public bool Ok => SlopeOk && CapacityOk && SizeOk;
}

/// <summary>A stack: the units and flow it takes, its size (m), what it carries (L/s, the system's table), the smallest size that carries the flow, the vent's size.</summary>
public sealed record DrainStack(string Id, double Units, double Flow, double Size, double Capacity, double? Suggested, double Vent)
{
    public bool Ok => Flow <= Capacity + 1e-9;
}

public sealed record DrainageResult(string Id, string Name, PlumbingSettings Settings, IReadOnlyList<DrainRun> Runs, IReadOnlyList<DrainStack> Stacks,
    IReadOnlyList<string> Unreached);

/// <summary>
/// The plumbing calculation in the open module (docs/plan-mep.md P2, P3, decisions 3374–3378), worked out on every ask from the network,
/// never stored; every value the user's (<see cref="PlumbingSettings"/>), Lapin's indicative.
/// <para>Water: a fixture's loading units are its own, else its flow over the flow of one unit; each run carries the design flow of the
/// fixtures beyond it, read from the user's curve of ΣLU, never over the sum of their flows nor under the largest. Velocity v = Q / (π d² / 4);
/// the friction gradient R = f ρ v² / (2 d), f by Colebrook–White (64 / Re when laminar); a run's fittings Σζ ρ v² / 2 (each corner a bend,
/// each branch on it a tee) at its entry. The pressure a fixture needs at the supply: the losses along its path + ρ g Δz + its own least pressure.</para>
/// <para>Drainage: a fixture's discharge units are its own, else by its waste's size; a run's waste flow Q = K √ΣDU of what drains through it,
/// never under its largest fixture's; capacity by Manning at the fill ratio, Q = A / n R^(2/3) √S; the slope against the least for its size.</para>
/// </summary>
public static class PlumbingCalc
{
    const double G = 9.81;

    // ─── Formulas ───────────────────────────────────────────────────────────

    /// <summary>Mean velocity (m/s) of a flow (L/s) in a bore (m).</summary>
    public static double Velocity(double litres, double bore) => bore > 0 ? litres / 1000 / (Math.PI * bore * bore / 4) : 0;

    /// <summary>The Darcy friction factor: 64 / Re laminar (Re &lt; 2300), else Colebrook–White solved by iteration.</summary>
    public static double Friction(double re, double relativeRoughness)
    {
        if (re <= 0) return 0;
        if (re < 2300) return 64 / re;
        var x = 0.02;
        for (var i = 0; i < 50; i++)
        {
            var next = -2 * Math.Log10(relativeRoughness / 3.7 + 2.51 / (re * Math.Sqrt(x)));
            var f = 1 / (next * next);
            if (Math.Abs(f - x) < 1e-12) return f;
            x = f;
        }
        return x;
    }

    /// <summary>The friction gradient (Pa/m) of a flow (L/s) in a bore (m): f ρ v² / (2 d).</summary>
    public static double Gradient(double litres, double bore, PlumbingSettings s)
    {
        var v = Velocity(litres, bore);
        if (v <= 0) return 0;
        var re = v * bore / (s["viscosity"] * 1e-6);
        return Friction(re, s["roughness"] / 1000 / bore) * s["density"] * v * v / (2 * bore);
    }

    /// <summary>The design flow (L/s) of fixtures of ΣLU units, a sum of flows and a largest flow: the curve's, at most the sum, at least the largest.</summary>
    public static double DesignFlow(double units, double sum, double largest, PlumbingSettings s) =>
        units <= 0 ? 0 : Math.Max(largest, Math.Min(sum, PlumbingSettings.Interpolate(s.Table("flowCurve"), units)));

    /// <summary>The waste flow (L/s) of ΣDU with the largest fixture's DU: K √ΣDU, never under the largest.</summary>
    public static double WasteFlow(double units, double largest, PlumbingSettings s) => units <= 0 ? 0 : Math.Max(largest, s["frequency"] * Math.Sqrt(units));

    /// <summary>What a drain of a bore (m) carries (L/s) at a slope (fraction) and fill ratio h/d, by Manning: A / n R^(2/3) √S.</summary>
    public static double DrainCapacity(double bore, double slope, double fill, double n)
    {
        if (bore <= 0 || slope <= 0 || n <= 0) return 0;
        var theta = 2 * Math.Acos(Math.Clamp(1 - 2 * fill, -1, 1));
        var area = bore * bore / 8 * (theta - Math.Sin(theta));
        var wetted = bore * theta / 2;
        var r = wetted > 0 ? area / wetted : 0;
        return area / n * Math.Pow(r, 2.0 / 3) * Math.Sqrt(slope) * 1000;
    }

    // ─── The network walked from its supply (water) or its outfall (drainage) ─

    /// <summary>What a fixture gives its system: units, a flow (water: L/s; drainage: its DU), its waste's size (m, drainage).</summary>
    public readonly record struct Own(double Units, double Flow, double Waste);

    /// <summary>Whether a node draws water or drains in a service: an endpoint of it (or a node of the user's own of such a role) with a port taking it.</summary>
    static bool TakesService(IModelView m, Entity n, string service) =>
        Nodes.RoleOf(n) is { } role && role.KindIn(service) == "endpoint" && Nodes.LocalPorts(m, n).Any(p => Roles.Takes(p, service) && p.Service != "*");

    /// <summary>A fixture's own loading units and flow in a water system (its flow its duty in L/s, else its role's).</summary>
    public static Own WaterOwn(IModelView m, Entity n, string service, PlumbingSettings s)
    {
        if (!TakesService(m, n, service) || Nodes.RoleOf(n) is not { } role || role.DutyUnit != "L/s") return default;
        var flow = n.NumOrNull("duty") is { } d && d > 0 ? d : role.Duty;
        var units = n.NumOrNull("loadingUnits") is { } lu && lu > 0 ? lu : flow / s["flowPerUnit"];
        return new(units, flow, 0);
    }

    /// <summary>A fixture's own discharge units in a drainage system: its own, else by its waste port's size.</summary>
    public static Own DrainOwn(IModelView m, Entity n, PlumbingSettings s, double systemSize)
    {
        if (!TakesService(m, n, Services.Drainage)) return default;
        var port = Nodes.LocalPorts(m, n).Where(p => p.Service == Services.Drainage).Select(p => p.Size > 0 ? p.Size : systemSize).DefaultIfEmpty(systemSize).Max();
        var du = n.NumOrNull("dischargeUnits") is { } own && own > 0 ? own : PlumbingSettings.AtOrOver(s.Table("dischargeBySize"), port * 1000);
        return new(du, du, port);
    }

    /// <summary>A vertex of the tree: a run entered at a station of its plan line, or a node; its children with where they hang on it, and what is beyond it.</summary>
    internal sealed class Vertex
    {
        public required string Id;
        public Entity? Run;
        public Entity? Node;
        public double Entry;
        public Own Own;
        public double Units, Sum, Largest, Waste;
        public int Count;
        public readonly List<(Vertex Child, double Station)> Children = [];
    }

    internal static double PlanLength(Entity run)
    {
        var pts = Runs.Points(run);
        double l = 0;
        for (var i = 1; i < pts.Count; i++) l += (pts[i] - pts[i - 1]).Length;
        return l;
    }

    /// <summary>The tree of what the system reaches from a node or a run's end, through its own runs (no vertex twice).</summary>
    internal sealed class Tree(IModelView m, Entity system, Func<Entity, Own> own)
    {
        public readonly HashSet<string> Seen = [];

        bool Mine(Entity run) => run.Str("systemId") == system.Id;

        public Vertex FromNode(Entity node)
        {
            Seen.Add(node.Id);
            var v = new Vertex { Id = node.Id, Node = node, Own = own(node) };
            foreach (var (run, e, _) in Runs.OnNode(m, node.Id).Where(x => Mine(x.Run)).ToList())
                if (!Seen.Contains(run.Id)) v.Children.Add((FromRun(run, e == "start" ? 0 : PlanLength(run)), 0));
            return v;
        }

        public Vertex FromRun(Entity run, double entry)
        {
            Seen.Add(run.Id);
            var v = new Vertex { Id = run.Id, Run = run, Entry = entry };
            var length = PlanLength(run);
            foreach (var e in new[] { "start", "end" })
            {
                var at = e == "start" ? 0 : length;
                switch (Runs.EndOf(m, run, e))
                {
                    case { NodeId: { } nid } when !Seen.Contains(nid) && m.Get(nid) is { } node: v.Children.Add((FromNode(node), at)); break;
                    case { RunId: { } rid, Station: var st } when !Seen.Contains(rid) && m.Get(rid) is { } trunk && Runs.IsRun(trunk) && Mine(trunk): v.Children.Add((FromRun(trunk, st), at)); break;
                }
            }
            foreach (var (branch, station) in Runs.BranchesOf(m, run.Id).Where(x => Mine(x.Branch)).ToList())
                if (!Seen.Contains(branch.Id))
                    v.Children.Add((FromRun(branch, Runs.EndOf(m, branch, "start")?.RunId == run.Id ? 0 : PlanLength(branch)), station));
            return v;
        }

        public static void Sum(Vertex v)
        {
            foreach (var (c, _) in v.Children) Sum(c);
            v.Units = v.Own.Units + v.Children.Sum(c => c.Child.Units);
            v.Sum = v.Own.Flow + v.Children.Sum(c => c.Child.Sum);
            v.Largest = v.Children.Select(c => c.Child.Largest).Append(v.Own.Flow).Max();
            v.Waste = v.Children.Select(c => c.Child.Waste).Append(v.Own.Waste).Max();
            v.Count = (v.Own.Units > 0 ? 1 : 0) + v.Children.Sum(c => c.Child.Count);
        }
    }

    /// <summary>The z of a node's port of a service (its first), else the node's own.</summary>
    internal static double PortZ(IModelView m, Entity node, string service, Flow? flow = null)
    {
        var ports = Nodes.Ports(m, node).Where(p => Roles.Takes(p.Port, service) && (flow == null || p.Port.Flow == flow)).ToList();
        return ports.Count > 0 ? ports[0].At.Z : Nodes.Ports(m, node).Select(p => p.At.Z).DefaultIfEmpty(0).First();
    }

    /// <summary>The runs' and fixtures' heights are measured from the supply: a node, or a run's free end.</summary>
    static (Vertex? Root, double Z) WaterRoot(IModelView m, Entity system, Tree tree)
    {
        var service = Systems.Service(system);
        var nodes = Nodes.Of(m, system.Id).ToList();
        var runs = Runs.Of(m, system.Id).ToList();
        // The supply: a source of the service; else a node giving the service out and taking none of it in (a water heater in hot water,
        // wherever it is placed); else an inline fitting whose way in is free (a meter where the main enters); else a run starting on nothing.
        bool Gives(Entity n) => Nodes.LocalPorts(m, n) is var ps && ps.Any(p => p.Service == service && p.Flow == Flow.Out) && !ps.Any(p => p.Service == service && p.Flow == Flow.In);
        var all = Runs.Of(m, system.Id).SelectMany(r => new[] { Runs.EndOf(m, r, "start")?.NodeId, Runs.EndOf(m, r, "end")?.NodeId }).OfType<string>()
            .Distinct().Select(m.Get).OfType<Entity>().Concat(nodes).DistinctBy(n => n.Id).ToList();
        var root = all.FirstOrDefault(n => Nodes.RoleOf(n) is { } r && r.KindIn(service) == "source" && r.Ports.Any(p => Roles.Takes(p, service)))
            ?? all.FirstOrDefault(Gives)
            ?? all.FirstOrDefault(n => Nodes.RoleOf(n) is { IsInline: true } && Nodes.LocalPorts(m, n).Any(p => p.Flow == Flow.In && Roles.Takes(p, service) && !Runs.PortTaken(m, n, p.Key)));
        if (root != null) return (tree.FromNode(root), PortZ(m, root, service, Flow.Out));
        var free = runs.FirstOrDefault(r => Runs.EndOf(m, r, "start") == null);
        if (free == null) return (null, 0);
        var line = Runs.Centreline(m, free, Runs.SettingOf(m, free), out _);
        return (tree.FromRun(free, 0), line.Count > 0 ? line[0].Z : 0);
    }

    // ─── Water ──────────────────────────────────────────────────────────────

    public static IEnumerable<WaterResult> AllWater(IModelView m) =>
        Systems.All(m).Where(s => Systems.Service(s) is Services.ColdWater or Services.HotWater).Select(s => Water(m, s));

    public static WaterResult Water(IModelView m, Entity system)
    {
        var service = Systems.Service(system);
        var s = PlumbingSettings.Of(system);
        // A node supplying a hot water system (a water heater) draws from the cold what its hot fixtures draw.
        var heaters = service == Services.ColdWater
            ? Systems.All(m).Where(x => Systems.Service(x) == Services.HotWater).Select(x => Water(m, x)).Where(h => h.Supply != null)
                .GroupBy(h => h.Supply!).ToDictionary(g => g.Key, g => (Units: g.Sum(h => h.Units), Sum: g.Sum(h => h.Fixtures.Sum(f => f.Flow)), Largest: g.SelectMany(h => h.Fixtures).Select(f => f.Flow).DefaultIfEmpty(0).Max()))
            : [];
        Own OwnOf(Entity n)
        {
            if (heaters.TryGetValue(n.Id, out var h) && h.Units > 0) return new(h.Units, h.Sum, 0);
            return WaterOwn(m, n, service, s);
        }
        var tree = new Tree(m, system, OwnOf);
        var (root, z0) = WaterRoot(m, system, tree);
        var runs = new List<WaterRun>();
        var fixtures = new List<WaterFixture>();
        var largestOf = new Dictionary<string, double>();
        if (root != null)
        {
            Tree.Sum(root);
            void Down(Vertex v, double lossIn)
            {
                if (v.Run is not { } run)
                {
                    if (v.Node is { } node && v.Own.Units > 0 && v != root)
                    {
                        var height = PortZ(m, node, service, Flow.In) - z0;
                        var min = node.NumOrNull("minPressure") is { } mp && mp >= 0 ? mp : s["minPressure"];
                        fixtures.Add(new(node.Id, v.Own.Units, v.Own.Flow, height, lossIn, min, lossIn + s["density"] * G * height / 1000 + min));
                    }
                    foreach (var (child, _) in v.Children) Down(child, lossIn);
                    return;
                }
                var setting = Runs.SettingOf(m, run);
                var bore = setting.Size;
                var length3d = MepRunSchedule.Length(m, run, setting);
                var plan = PlanLength(run);
                var k = plan > 1e-9 ? length3d / plan : 0;
                var flow = DesignFlow(v.Units, v.Sum, v.Largest, s);
                var velocity = Velocity(flow, bore);
                // The run's fittings at its entry: a bend at each corner, a tee at each branch on it.
                var corners = Math.Max(0, Runs.Points(run).Count - 2);
                var tees = v.Children.Count(c => c.Child.Run != null && c.Station > 1e-6 && c.Station < plan - 1e-6);
                var fittings = (corners * s["zetaBend"] + tees * s["zetaTee"]) * s["density"] * velocity * velocity / 2 / 1000;
                double friction = 0;
                foreach (var side in new[] { 1, -1 })
                {
                    var hung = v.Children.Where(x => side > 0 ? x.Station >= v.Entry - 1e-9 : x.Station < v.Entry - 1e-9).OrderBy(x => Math.Abs(x.Station - v.Entry)).ToList();
                    double at = v.Entry, along = 0, units = hung.Sum(x => x.Child.Units), sum = hung.Sum(x => x.Child.Sum);
                    foreach (var (child, station) in hung)
                    {
                        var beyond = hung.SkipWhile(x => x.Child != child).Select(x => x.Child).ToList();
                        var q = DesignFlow(beyond.Sum(x => x.Units), beyond.Sum(x => x.Sum), beyond.Select(x => x.Largest).DefaultIfEmpty(0).Max(), s);
                        along += Gradient(q, bore, s) * Math.Abs(station - at) * k / 1000;
                        Down(child, lossIn + fittings + along);
                        at = station;
                    }
                    friction = Math.Max(friction, along);
                }
                double? suggested = flow > 0 ? s.List("pipeSizes").Select(d => d / 1000).Where(d => Velocity(flow, d) <= s["maxVelocity"] + 1e-9).Select(d => (double?)d).FirstOrDefault() : null;
                runs.Add(new(run.Id, v.Units, v.Count, flow, bore, velocity, Gradient(flow, bore, s), length3d, friction, fittings, suggested, velocity <= s["maxVelocity"] + 1e-9));
            }
            Down(root, 0);
        }
        var critical = fixtures.OrderByDescending(f => f.Needed).FirstOrDefault();
        var total = root?.Units ?? 0;
        var unreached = Runs.Of(m, system.Id).Where(r => !tree.Seen.Contains(r.Id)).Select(r => r.Id).ToList();
        return new WaterResult(system.Id, system.Name, service, s, root?.Node?.Id, runs, fixtures, total, root == null ? 0 : DesignFlow(root.Units, root.Sum, root.Largest, s),
            critical?.Id, critical?.Needed, s["supplyPressure"] > 0 ? s["supplyPressure"] : null, unreached);
    }

    // ─── Drainage ───────────────────────────────────────────────────────────

    public static IEnumerable<DrainageResult> AllDrainage(IModelView m) =>
        Systems.All(m).Where(s => Systems.Service(s) == Services.Drainage).Select(s => Drainage(m, s));

    public static DrainageResult Drainage(IModelView m, Entity system)
    {
        var s = PlumbingSettings.Of(system);
        var size = Systems.Of(system).Size;
        var tree = new Tree(m, system, n => DrainOwn(m, n, s, size));
        var runs = new List<DrainRun>();
        var stacks = new List<DrainStack>();
        var drains = s.List("drainSizes").Select(d => d / 1000).ToList();
        void Down(Vertex v)
        {
            foreach (var (child, _) in v.Children) Down(child);
            if (v.Run is not { } run) return;
            var setting = Runs.SettingOf(m, run);
            var flow = WasteFlow(v.Units, v.Largest, s);
            var plan = PlanLength(run);
            // The fall its ends make, measured from where the water leaves it (its entry, the end nearer the outfall).
            double? fall = null;
            var line = Runs.Centreline(m, run, setting, out _);
            if (line.Count >= 2 && plan > 1e-6)
            {
                var outAtEnd = v.Entry > plan / 2;
                fall = ((outAtEnd ? line[0].Z : line[^1].Z) - (outAtEnd ? line[^1].Z : line[0].Z)) / plan;
            }
            var min = PlumbingSettings.AtOrOver(s.Table("minSlope"), setting.Size * 1000) / 100;
            var capacity = DrainCapacity(setting.Size, setting.Slope, s["fill"], s["manning"]);
            double? suggested = flow > 0 || v.Waste > 0
                ? drains.Where(d => d >= v.Waste - 1e-9 && DrainCapacity(d, Math.Max(setting.Slope, PlumbingSettings.AtOrOver(s.Table("minSlope"), d * 1000) / 100), s["fill"], s["manning"]) >= flow - 1e-9)
                    .Select(d => (double?)d).FirstOrDefault()
                : null;
            runs.Add(new(run.Id, v.Units, v.Count, flow, setting.Size, setting.Slope, min, fall, capacity, v.Waste, suggested));
        }
        // The outfalls: each stack, then each run left with its downstream end on nothing (drawn from the fixture, its end).
        foreach (var stack in Nodes.Of(m, system.Id).Where(n => n.Str("role") == "stack").OrderBy(n => n.Name, StringComparer.Ordinal))
        {
            if (tree.Seen.Contains(stack.Id)) continue;
            var v = tree.FromNode(stack);
            Tree.Sum(v);
            Down(v);
            var role = Nodes.RoleOf(stack)!;
            var bore = stack.NumOrNull("size") is { } own && own > 0 ? own : role.Ports.Select(p => p.Size).DefaultIfEmpty(0).Max() is var ps && ps > 0 ? ps : size;
            var flow = WasteFlow(v.Units, v.Largest, s);
            var table = s.Table("stackCapacity");
            double? suggested = flow > 0 ? table.Where(r => r.B >= flow - 1e-9).Select(r => (double?)(r.A / 1000)).FirstOrDefault() : null;
            var vent = drains.FirstOrDefault(d => d >= bore * s["ventRatio"] - 1e-9, drains.Count > 0 ? drains[^1] : bore);
            stacks.Add(new(stack.Id, v.Units, flow, bore, PlumbingSettings.AtOrUnder(table, bore * 1000), suggested, vent));
        }
        foreach (var run in Runs.Of(m, system.Id).OrderBy(r => r.Name, StringComparer.Ordinal).ToList())
        {
            if (tree.Seen.Contains(run.Id)) continue;
            string? outEnd = Runs.EndOf(m, run, "end") == null ? "end" : Runs.EndOf(m, run, "start") == null ? "start" : null;
            if (outEnd == null) continue;
            var v = tree.FromRun(run, outEnd == "start" ? 0 : PlanLength(run));
            Tree.Sum(v);
            Down(v);
        }
        var unreached = Runs.Of(m, system.Id).Where(r => !tree.Seen.Contains(r.Id)).Select(r => r.Id).ToList();
        return new DrainageResult(system.Id, system.Name, s, runs, stacks, unreached);
    }

    // ─── JSON ───────────────────────────────────────────────────────────────

    static double R(double v, int digits = 3) => Math.Round(v, digits);
    static double? Rn(double? v, int digits = 3) => v is { } x ? Math.Round(x, digits) : null;

    public static JsonObject Json(WaterRun r) => new()
    {
        ["id"] = r.RunId, ["units"] = R(r.Units, 2), ["fixtures"] = r.Fixtures, ["flow"] = R(r.Flow), ["size"] = r.Size, ["velocity"] = R(r.Velocity), ["gradient"] = R(r.Gradient, 1),
        ["length"] = R(r.Length, 2), ["friction"] = R(r.Friction), ["fittings"] = R(r.Fittings), ["suggested"] = r.Suggested, ["ok"] = r.Ok,
    };

    public static JsonObject Json(WaterFixture f) => new()
    {
        ["id"] = f.Id, ["units"] = R(f.Units, 2), ["flow"] = R(f.Flow), ["height"] = R(f.Height), ["loss"] = R(f.Loss), ["minPressure"] = f.MinPressure, ["needed"] = R(f.Needed, 1),
    };

    public static JsonObject Json(WaterResult r) => new()
    {
        ["id"] = r.Id, ["name"] = r.Name, ["service"] = r.Service, ["kind"] = "water", ["supply"] = r.Supply, ["units"] = R(r.Units, 2), ["flow"] = R(r.Flow),
        ["critical"] = r.Critical, ["needed"] = Rn(r.Needed, 1), ["available"] = r.Available, ["pressureOk"] = r.PressureOk,
        ["runs"] = new JsonArray([.. r.Runs.Select(x => (JsonNode)Json(x))]), ["fixtures"] = new JsonArray([.. r.Fixtures.Select(x => (JsonNode)Json(x))]),
        ["unreached"] = new JsonArray([.. r.Unreached.Select(x => (JsonNode)x)]),
    };

    public static JsonObject Json(DrainRun r) => new()
    {
        ["id"] = r.RunId, ["units"] = R(r.Units, 2), ["fixtures"] = r.Fixtures, ["flow"] = R(r.Flow), ["size"] = r.Size, ["slope"] = R(r.Slope, 4), ["minSlope"] = R(r.MinSlope, 4),
        ["fall"] = Rn(r.Fall, 4), ["capacity"] = R(r.Capacity), ["largestWaste"] = r.LargestWaste, ["suggested"] = r.Suggested,
        ["slopeOk"] = r.SlopeOk, ["capacityOk"] = r.CapacityOk, ["sizeOk"] = r.SizeOk, ["ok"] = r.Ok,
    };

    public static JsonObject Json(DrainStack x) => new()
    {
        ["id"] = x.Id, ["units"] = R(x.Units, 2), ["flow"] = R(x.Flow), ["size"] = x.Size, ["capacity"] = x.Capacity, ["suggested"] = x.Suggested, ["vent"] = x.Vent, ["ok"] = x.Ok,
    };

    public static JsonObject Json(DrainageResult r) => new()
    {
        ["id"] = r.Id, ["name"] = r.Name, ["service"] = Services.Drainage, ["kind"] = "drainage",
        ["runs"] = new JsonArray([.. r.Runs.Select(x => (JsonNode)Json(x))]), ["stacks"] = new JsonArray([.. r.Stacks.Select(x => (JsonNode)Json(x))]),
        ["unreached"] = new JsonArray([.. r.Unreached.Select(x => (JsonNode)x)]),
    };

    /// <summary>
    /// What the calculation says of one element (Properties): a water or drain run, a fixture (on each water system that reaches it and
    /// the drainage), a stack. Null when it is in none.
    /// </summary>
    public static JsonObject? OfElement(IModelView m, string id)
    {
        var e = m.Get(id);
        if (e == null) return null;
        var o = new JsonObject();
        var found = false;
        if (Runs.IsRun(e))
        {
            if (Runs.SystemOf(m, e) is not { } sys || !PlumbingSettings.Serves(Systems.Service(sys))) return null;
            if (Systems.Service(sys) == Services.Drainage)
            {
                if (Drainage(m, sys).Runs.FirstOrDefault(r => r.RunId == id) is { } d) return new JsonObject { ["kind"] = "drain", ["run"] = Json(d) };
                return new JsonObject { ["kind"] = "drain", ["run"] = null };
            }
            var w = Water(m, sys);
            return new JsonObject { ["kind"] = "water", ["service"] = w.Service, ["run"] = w.Runs.FirstOrDefault(r => r.RunId == id) is { } x ? Json(x) : null };
        }
        if (!Nodes.IsNode(e)) return null;
        var fixtures = new JsonArray();
        foreach (var w in AllWater(m))
            if (w.Fixtures.FirstOrDefault(f => f.Id == id) is { } f)
            {
                var j = Json(f);
                j["system"] = w.Name;
                j["service"] = w.Service;
                j["critical"] = w.Critical == id;
                fixtures.Add((JsonNode)j);
            }
        if (fixtures.Count > 0) { o["water"] = fixtures; found = true; }
        foreach (var d in AllDrainage(m))
        {
            if (d.Stacks.FirstOrDefault(x => x.Id == id) is { } st) { o["stack"] = Json(st); found = true; }
        }
        if (TakesService(m, e, Services.ColdWater) || TakesService(m, e, Services.HotWater) || TakesService(m, e, Services.Drainage))
        {
            o["fixture"] = true;
            o["loadingUnits"] = e.NumOrNull("loadingUnits");
            o["dischargeUnits"] = e.NumOrNull("dischargeUnits");
            o["minPressure"] = e.NumOrNull("minPressure");
            found = true;
        }
        if (!found) return null;
        o["kind"] = "node";
        return o;
    }
}
