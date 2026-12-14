using System.Text.Json.Nodes;
using Lapin.Architecture;
using Lapin.Geometry;
using Lapin.Mep.Fans;
using Lapin.Model;
using Lapin.Platform;

namespace Lapin.Mep;

/// <summary>
/// A duct as worked out (V2): the flow of the terminals beyond its entry (L/s), their count, its size (a round duct's diameter, a
/// rectangular one's width) and height (null: round), the velocity at its entry and the limit it is held to (a branch's, or a trunk's
/// when more than one terminal is beyond it), the friction gradient (Pa/m) and the rate it is held to (0: none), its length as built,
/// its friction and fittings losses (Pa), the smallest size of the system's list within both.
/// </summary>
public sealed record DuctRun(string RunId, double Flow, int Terminals, double Size, double? Height, double Velocity, double Limit, double Gradient, double Rate,
    double Length, double Friction, double Fittings, double? Suggested)
{
    public bool VelocityOk => Velocity <= Limit + 1e-9;
    public bool FrictionOk => Rate <= 0 || Gradient <= Rate + 1e-9;
    public bool Ok => VelocityOk && FrictionOk;
}

/// <summary>An air terminal on a system: its flow (L/s), the loss along the ducts to it (Pa), and with its own the pressure it needs at the fan (Pa).</summary>
public sealed record AirTerminal(string Id, double Flow, double Loss, double Needed);

/// <summary>
/// An air system (supply or extract) as worked out from its fan (else the free duct end the most terminals are reached from): its ducts
/// and terminals, the flow, the critical terminal and the pressure it needs, the fan's duty (that flow at that pressure with the reserve)
/// and the power it takes; the fan's own flow when it gives one, and the runs nothing reaches.
/// </summary>
public sealed record AirSystem(string Id, string Name, string Service, VentilationSettings Settings, string? Fan, IReadOnlyList<DuctRun> Runs,
    IReadOnlyList<AirTerminal> Terminals, double Flow, string? Critical, double Pressure, double FanPressure, double Power, double? FanFlow, IReadOnlyList<string> Unreached)
{
    public bool? FanOk => FanFlow is { } f ? f >= Flow - 1e-9 : null;
}

/// <summary>
/// A room's air (V1): its use (the row of the project's table it takes), floor area and volume, the people in it; the supply and
/// extract it needs and what its terminals give (supply diffusers, extract grilles, exhaust fans in it), the terminals by id.
/// </summary>
public sealed record AirRoom(string RoomId, string Name, string? Number, string? Department, string? StoreyId, string Use, double Area, double Volume, double People,
    double NeedSupply, double NeedExtract, double Supply, double Extract, IReadOnlyList<string> Terminals)
{
    public bool SupplyOk => Supply >= NeedSupply - 1e-6;
    public bool ExtractOk => Extract >= NeedExtract - 1e-6;
    public bool Ok => SupplyOk && ExtractOk;
    public double Balance => Supply - Extract;
}

/// <summary>The rooms of one department (an apartment), their supply and extract, needed and given, and whether they balance within the project's tolerance.</summary>
public sealed record AirGroup(string Department, IReadOnlyList<string> Rooms, double NeedSupply, double NeedExtract, double Supply, double Extract, double Tolerance)
{
    public bool Balanced => Math.Abs(Supply - Extract) <= Tolerance / 100 * Math.Max(Supply, Extract) + 1e-6;
}

/// <summary>
/// Ventilation in the open module (docs/plan-mep.md V1, V2, decisions 3410–3414), worked out on every ask, never stored; every value
/// the user's (<see cref="RoomSettings"/> per project, <see cref="VentilationSettings"/> per system), Lapin's indicative.
/// <para>V1: each room needs the largest of its people × the supply per person, its floor × the supply per m², its volume × the air
/// changes (÷ 3.6 for L/s), and as extract the larger of its use's extract and its volume × the extract air changes, its own values over
/// them; its terminals give their flows. A department's rooms balance when supply and extract are within the tolerance of the larger.</para>
/// <para>V2: the flows add along the ducts (no simultaneity); v = Q / A at the entry, the friction gradient R = f ρ v² / 2 Dh (Dh the
/// diameter, 2wh / (w + h) for a rectangular duct; f by Colebrook–White), fittings Σζ ρ v² / 2; a terminal needs the losses to it and
/// its own; the fan the critical terminal's with its reserve, its power Q Δp / η.</para>
/// </summary>
public static class VentilationCalc
{
    // ─── Formulas ───────────────────────────────────────────────────────────

    /// <summary>A duct's section: its area (m²) and hydraulic diameter (m); round when it has no height.</summary>
    public static (double Area, double Dh) Section(double size, double? height) =>
        height is { } h && h > 0 ? (size * h, 2 * size * h / (size + h)) : (Math.PI * size * size / 4, size);

    /// <summary>Mean velocity (m/s) of a flow (L/s) in a duct.</summary>
    public static double Velocity(double litres, double size, double? height)
    {
        var (a, _) = Section(size, height);
        return a > 0 ? litres / 1000 / a : 0;
    }

    /// <summary>The friction gradient (Pa/m) of a flow (L/s) in a duct: f ρ v² / 2 Dh, f by Colebrook–White on the hydraulic diameter.</summary>
    public static double Gradient(double litres, double size, double? height, VentilationSettings s)
    {
        var v = Velocity(litres, size, height);
        var (_, dh) = Section(size, height);
        if (v <= 0 || dh <= 0) return 0;
        var re = v * dh / (s["viscosity"] * 1e-6);
        return PlumbingCalc.Friction(re, s["roughness"] / 1000 / dh) * s["density"] * v * v / (2 * dh);
    }

    /// <summary>The dynamic pressure (Pa) of a flow (L/s) in a duct: ρ v² / 2.</summary>
    public static double Dynamic(double litres, double size, double? height, VentilationSettings s)
    {
        var v = Velocity(litres, size, height);
        return s["density"] * v * v / 2;
    }

    // ─── Terminals ──────────────────────────────────────────────────────────

    static bool TakesService(IModelView m, Entity n, string service) =>
        Nodes.RoleOf(n) is { } role && role.KindIn(service) == "endpoint" && Nodes.LocalPorts(m, n).Any(p => Roles.Takes(p, service) && p.Service != "*");

    /// <summary>A terminal's flow (L/s) in an air system: its duty, else its role's; 0 for what is not an air terminal of the service.</summary>
    public static double TerminalFlow(IModelView m, Entity n, string service)
    {
        if (!TakesService(m, n, service) || Nodes.RoleOf(n) is not { DutyUnit: "L/s" } role) return 0;
        return n.NumOrNull("duty") is { } d && d > 0 ? d : role.Duty;
    }

    static PlumbingCalc.Own OwnOf(IModelView m, Entity n, string service) => TerminalFlow(m, n, service) is var f and > 0 ? new(f, f, 0) : default;

    static double? Height(Entity run) => run.NumOrNull("height") is { } h && h > 0 ? h : null;

    // ─── V2: an air system ──────────────────────────────────────────────────

    public static IEnumerable<AirSystem> All(IModelView m) => Systems.All(m).Where(s => Services.IsAir(Systems.Service(s))).Select(s => Of(m, s));

    public static AirSystem Of(IModelView m, Entity system)
    {
        var service = Systems.Service(system);
        var s = VentilationSettings.Of(system);
        var root = FlowWalk.Root(m, system, n => OwnOf(m, n, service), out var tree);
        var runs = new List<DuctRun>();
        var terminals = new List<AirTerminal>();
        if (root != null)
            FlowWalk.Walk(m, root, FlowWalk.Sum,
                (run, setting, q) => Gradient(q, setting.Size, Height(run), s),
                (run, setting, q) => Dynamic(q, setting.Size, Height(run), s),
                s["zetaBend"], s["zetaTee"],
                (w, friction, fittings) =>
                {
                    var h = Height(w.Run);
                    var limit = w.Vertex.Count > 1 ? s["trunkVelocity"] : s["branchVelocity"];
                    var rate = s["frictionRate"];
                    double? suggested = w.Flow > 0
                        ? s.Sizes.Select(d => d / 1000).Where(d => Velocity(w.Flow, d, h) <= limit + 1e-9 && (rate <= 0 || Gradient(w.Flow, d, h, s) <= rate + 1e-9)).Select(d => (double?)d).FirstOrDefault()
                        : null;
                    runs.Add(new(w.Run.Id, w.Flow, w.Vertex.Count, w.Setting.Size, h, Velocity(w.Flow, w.Setting.Size, h), limit, Gradient(w.Flow, w.Setting.Size, h, s), rate,
                        w.Length, friction, fittings, suggested));
                },
                (v, loss) =>
                {
                    if (v.Node is { } node && v.Own.Flow > 0 && v != root) terminals.Add(new(node.Id, v.Own.Flow, loss, loss + s["terminalLoss"]));
                });
        var critical = terminals.OrderByDescending(t => t.Needed).FirstOrDefault();
        var flow = root?.Sum ?? 0;
        var pressure = critical?.Needed ?? 0;
        var fanPressure = pressure * (1 + s["fanReserve"] / 100);
        var fan = root?.Node;
        double? fanFlow = fan != null && Nodes.RoleOf(fan) is { DutyUnit: "L/s" } fr ? fan.NumOrNull("duty") ?? fr.Duty : null;
        var unreached = Runs.Of(m, system.Id).Where(r => !tree.Seen.Contains(r.Id)).Select(r => r.Id).ToList();
        return new AirSystem(system.Id, system.Name, service, s, fan?.Id, runs, terminals, flow, critical?.Id, pressure, fanPressure,
            flow / 1000 * fanPressure / s["fanEfficiency"], fanFlow is > 0 ? fanFlow : null, unreached);
    }

    // ─── V1: the rooms ──────────────────────────────────────────────────────

    /// <summary>The room a point on a storey is in (rooms with their outlines).</summary>
    internal static Entity? RoomAt(IReadOnlyList<(Entity Room, string? Storey, Rooms.Outline Outline)> rooms, string? storey, Vec2 p) =>
        rooms.FirstOrDefault(r => r.Storey == storey && r.Outline.Holds(p)).Room;

    /// <summary>
    /// The room a node is in: its point, else a point 0.2 m from it each way (a terminal or a radiator against a wall stands on the
    /// room's edge).
    /// </summary>
    internal static Entity? RoomOf(IModelView m, IReadOnlyList<(Entity Room, string? Storey, Rooms.Outline Outline)> rooms, Entity node)
    {
        var storey = Spatial.StoreyOf(m, node.Id)?.Id;
        var p = Nodes.Position(node);
        foreach (var d in new[] { new Vec2(0, 0), new Vec2(0.2, 0), new Vec2(-0.2, 0), new Vec2(0, 0.2), new Vec2(0, -0.2) })
            if (RoomAt(rooms, storey, p + d) is { } r) return r;
        return null;
    }

    /// <summary>The rooms with their outlines (the views' geometry when the context has it, else what they store).</summary>
    internal static List<(Entity Room, string? Storey, Rooms.Outline Outline)> RoomsOf(IQueryContext q) => FanRooms.Of(q);

    public static (List<AirRoom> Rooms, List<AirGroup> Groups) RoomAir(IQueryContext q)
    {
        var m = q.Model;
        var s = RoomSettings.Of(m);
        var rooms = RoomsOf(q);
        var given = new Dictionary<string, (double Supply, double Extract, List<string> Ids)>();
        void Give(Entity? room, string id, double supply, double extract)
        {
            if (room == null) return;
            var g = given.TryGetValue(room.Id, out var x) ? x : (0, 0, new List<string>());
            g.Ids.Add(id);
            given[room.Id] = (g.Supply + supply, g.Extract + extract, g.Ids);
        }
        foreach (var system in Systems.All(m).Where(x => Services.IsAir(Systems.Service(x))))
        {
            var service = Systems.Service(system);
            foreach (var n in Nodes.Of(m, system.Id))
                if (TerminalFlow(m, n, service) is var f and > 0)
                    Give(RoomOf(m, rooms, n), n.Id, service == Services.SupplyAir ? f : 0, service == Services.ExtractAir ? f : 0);
        }
        // An exhaust fan extracts its airflow (m³/h) from the room it faces.
        foreach (var fan in m.OfClass(ExhaustFans.Class))
            if (ExhaustFans.SpecOf(m, fan).Airflow is var a and > 0) Give(FanRooms.RoomOf(m, rooms, fan), fan.Id, 0, a / 3.6);
        var list = new List<AirRoom>();
        foreach (var (room, storey, outline) in rooms)
        {
            var measures = Lapin.Architecture.Rooms.MeasuresOf(room, outline, m);
            var use = s.UseOf(room);
            var area = measures.NetArea;
            var volume = measures.NetVolume;
            var perArea = s.Field(use, "area");
            var people = RoomSettings.Own(room, "occupants") ?? (perArea > 0 ? area / perArea : 0);
            var needSupply = RoomSettings.Own(room, "supply")
                ?? Math.Max(Math.Max(s.Field(use, "perPerson") * people, s.Field(use, "perArea") * area), s.Field(use, "changes") * volume / 3.6);
            var needExtract = RoomSettings.Own(room, "extract") ?? Math.Max(s.Field(use, "extract"), s.Field(use, "extractChanges") * volume / 3.6);
            var g = given.TryGetValue(room.Id, out var x) ? x : (0, 0, []);
            list.Add(new AirRoom(room.Id, room.Name, room.Str("number"), room.Str("department") is { Length: > 0 } d ? d : null, storey, use, area, volume, people,
                needSupply, needExtract, g.Supply, g.Extract, g.Ids));
        }
        list = [.. list.OrderBy(r => r.Number ?? r.Name, StringComparer.Ordinal)];
        var groups = list.Where(r => r.Department != null).GroupBy(r => r.Department!, StringComparer.Ordinal).OrderBy(g => g.Key, StringComparer.Ordinal)
            .Select(g => new AirGroup(g.Key, [.. g.Select(r => r.RoomId)], g.Sum(r => r.NeedSupply), g.Sum(r => r.NeedExtract), g.Sum(r => r.Supply), g.Sum(r => r.Extract), s["balanceTolerance"]))
            .ToList();
        return (list, groups);
    }

    // ─── JSON ───────────────────────────────────────────────────────────────

    static double R(double v, int digits = 3) => Math.Round(v, digits);

    public static JsonObject Json(DuctRun r) => new()
    {
        ["id"] = r.RunId, ["flow"] = R(r.Flow, 2), ["terminals"] = r.Terminals, ["size"] = r.Size, ["height"] = r.Height, ["velocity"] = R(r.Velocity), ["limit"] = r.Limit,
        ["gradient"] = R(r.Gradient), ["rate"] = r.Rate, ["length"] = R(r.Length, 2), ["friction"] = R(r.Friction, 1), ["fittings"] = R(r.Fittings, 1), ["suggested"] = r.Suggested,
        ["velocityOk"] = r.VelocityOk, ["frictionOk"] = r.FrictionOk, ["ok"] = r.Ok,
    };

    public static JsonObject Json(AirTerminal t) => new() { ["id"] = t.Id, ["flow"] = R(t.Flow, 2), ["loss"] = R(t.Loss, 1), ["needed"] = R(t.Needed, 1) };

    public static JsonObject Json(AirSystem a) => new()
    {
        ["id"] = a.Id, ["name"] = a.Name, ["service"] = a.Service, ["fan"] = a.Fan, ["flow"] = R(a.Flow, 2), ["critical"] = a.Critical, ["pressure"] = R(a.Pressure, 1),
        ["fanPressure"] = R(a.FanPressure, 1), ["power"] = R(a.Power, 1), ["fanFlow"] = a.FanFlow, ["fanOk"] = a.FanOk,
        ["runs"] = new JsonArray([.. a.Runs.Select(x => (JsonNode)Json(x))]), ["terminals"] = new JsonArray([.. a.Terminals.Select(x => (JsonNode)Json(x))]),
        ["unreached"] = new JsonArray([.. a.Unreached.Select(x => (JsonNode)x)]),
    };

    public static JsonObject Json(AirRoom r) => new()
    {
        ["id"] = r.RoomId, ["name"] = r.Name, ["number"] = r.Number, ["department"] = r.Department, ["use"] = r.Use, ["area"] = R(r.Area, 2), ["volume"] = R(r.Volume, 2),
        ["people"] = R(r.People, 2), ["needSupply"] = R(r.NeedSupply, 2), ["needExtract"] = R(r.NeedExtract, 2), ["supply"] = R(r.Supply, 2), ["extract"] = R(r.Extract, 2),
        ["balance"] = R(r.Balance, 2), ["supplyOk"] = r.SupplyOk, ["extractOk"] = r.ExtractOk, ["ok"] = r.Ok,
        ["terminals"] = new JsonArray([.. r.Terminals.Select(x => (JsonNode)x)]),
    };

    public static JsonObject Json(AirGroup g) => new()
    {
        ["department"] = g.Department, ["rooms"] = new JsonArray([.. g.Rooms.Select(x => (JsonNode)x)]), ["needSupply"] = R(g.NeedSupply, 2), ["needExtract"] = R(g.NeedExtract, 2),
        ["supply"] = R(g.Supply, 2), ["extract"] = R(g.Extract, 2), ["balanced"] = g.Balanced,
    };

    /// <summary>What the calculation says of one element (Properties): a duct, a terminal, a fan, a room. Null when it is in none.</summary>
    public static JsonObject? OfElement(IQueryContext q, string id)
    {
        var m = q.Model;
        var e = m.Get(id);
        if (e == null) return null;
        if (e.Class == Lapin.Architecture.Rooms.Class)
        {
            var (rooms, groups) = RoomAir(q);
            if (rooms.FirstOrDefault(r => r.RoomId == id) is not { } room) return null;
            var o = new JsonObject { ["kind"] = "room", ["room"] = Json(room), ["own"] = (e.Attrs["mep"] as JsonObject)?.DeepClone() };
            if (groups.FirstOrDefault(g => g.Rooms.Contains(id)) is { } g) o["group"] = Json(g);
            return o;
        }
        if (Runs.IsRun(e))
        {
            if (Runs.SystemOf(m, e) is not { } sys || !Services.IsAir(Systems.Service(sys))) return null;
            var a = Of(m, sys);
            return new JsonObject { ["kind"] = "duct", ["service"] = a.Service, ["run"] = a.Runs.FirstOrDefault(r => r.RunId == id) is { } x ? Json(x) : null };
        }
        if (!Nodes.IsNode(e) || m.Get(e.Str("systemId") ?? "") is not { } system || !Services.IsAir(Systems.Service(system))) return null;
        var air = Of(m, system);
        if (air.Fan == id)
            return new JsonObject
            {
                ["kind"] = "fan", ["service"] = air.Service, ["flow"] = R(air.Flow, 2), ["pressure"] = R(air.Pressure, 1), ["fanPressure"] = R(air.FanPressure, 1),
                ["power"] = R(air.Power, 1), ["fanFlow"] = air.FanFlow, ["fanOk"] = air.FanOk, ["critical"] = air.Critical is { } c ? m.Get(c)?.Name : null,
            };
        if (air.Terminals.FirstOrDefault(t => t.Id == id) is { } t)
        {
            var room = RoomOf(m, RoomsOf(q), e);
            return new JsonObject { ["kind"] = "terminal", ["service"] = air.Service, ["terminal"] = Json(t), ["critical"] = air.Critical == id, ["room"] = room?.Name };
        }
        return TerminalFlow(m, e, air.Service) > 0 ? new JsonObject { ["kind"] = "terminal", ["service"] = air.Service, ["terminal"] = null } : null;
    }
}
