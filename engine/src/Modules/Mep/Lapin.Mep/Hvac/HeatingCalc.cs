using System.Text.Json.Nodes;
using Lapin.Architecture;
using Lapin.Architecture.Energy;
using Lapin.Geometry;
using Lapin.Model;
using Lapin.Platform;

namespace Lapin.Mep;

/// <summary>
/// One part of a room's envelope as the heat loss counts it: what it is (the energy model's surface type, or Window, Door), the element,
/// its area (m²), its U (W/m²K, with the bridges' allowance when it faces outdoors or the ground; null: a layer without λ, not counted),
/// the temperature across it (°C), its factor (the ground's, else 1) and its loss (W).
/// </summary>
public sealed record HeatSurface(string Kind, string? ElementId, double Area, double? U, double Across, double Factor, double Loss);

/// <summary>
/// A room's heat loss (H1): its use, floor and volume, its design temperature (null: not heated, at the outdoor temperature), the
/// transmission and ventilation losses (W) and their sum, the area whose U is not known, the parts of its envelope; the emitters in it
/// and their output at the design temperatures.
/// </summary>
public sealed record RoomHeat(string RoomId, string Name, string? Number, string Use, double Area, double Volume, double? Temperature, double Outdoor,
    double Transmission, double Ventilation, double MissingArea, IReadOnlyList<HeatSurface> Surfaces, IReadOnlyList<string> Emitters, double Output)
{
    public double Load => Transmission + Ventilation;
    public bool Heated => Temperature is { } t && t > Outdoor;
    /// <summary>Whether its emitters give what it loses: null when it is not heated or loses nothing.</summary>
    public bool? Ok => Heated && Load > 0 ? Output >= Load - 1e-6 : null;
}

/// <summary>
/// A heating pipe as worked out (H2): the heat it carries (W) to the emitters beyond its entry, their count, the water's flow (L/s), its
/// size (the bore), velocity, friction gradient of one pipe (Pa/m), its length as built, its friction and fittings losses (kPa, the flow
/// and the return of a paired run both), the smallest size of the list within the velocity and the friction rate.
/// </summary>
public sealed record HeatRun(string RunId, double Heat, int Emitters, double Flow, double Size, double Velocity, double Gradient, double Rate, double Length,
    double Friction, double Fittings, double? Suggested, double Limit)
{
    public bool VelocityOk => Velocity <= Limit + 1e-9;
    public bool FrictionOk => Rate <= 0 || Gradient <= Rate + 1e-9;
    public bool Ok => VelocityOk && FrictionOk;
}

/// <summary>
/// An emitter on a heating system: its room, its rated output (W at the rating temperatures) and its output at the design temperatures
/// in its room, the heat its flow is worked out from (its share of its room's load, else its output), the flow (L/s), the loss along
/// its circuit (kPa), the pressure it needs at the source with its own (kPa), what its valve takes in all at the design flow (its own
/// and what it throttles, kPa) and the valve's Kv for that (m³/h at 1 bar).
/// </summary>
public sealed record HeatEmitter(string Id, string? RoomId, double Rated, double Output, double Heat, double Flow, double Loss, double Needed, double Valve, double Kv);

/// <summary>
/// A heating system as worked out from its source: its pipes and emitters, the heat and flow, the critical emitter and the pump's head
/// (its circuit with the reserve, kPa), the source's duty (W) when it gives one, the runs nothing reaches.
/// </summary>
public sealed record HeatingSystem(string Id, string Name, HeatingSettings Settings, string? Source, IReadOnlyList<HeatRun> Runs, IReadOnlyList<HeatEmitter> Emitters,
    double Heat, double Flow, string? Critical, double PumpHead, double? SourceDuty, IReadOnlyList<string> Unreached)
{
    public bool? SourceOk => SourceDuty is { } d ? d >= Heat - 1e-6 : null;
}

/// <summary>
/// Heating in the open module (docs/plan-mep.md H1, H2, decisions 3415–3419), worked out on every ask, never stored; every value the
/// user's (<see cref="RoomSettings"/> for the rooms, <see cref="HeatingSettings"/> per system), Lapin's indicative.
/// <para>H1, EN 12831 in spirit: a room's transmission loss Σ U A (θi − θ across) over the energy model's boundaries of it (the energy
/// export's: walls by what is across, floors and roofs, windows and doors at their U), each at the temperature across it (outdoors, a
/// neighbour room's, the ground at the ground factor), a loss to a warmer neighbour not counted (a cautious estimate); U + the bridges'
/// allowance where it faces outdoors or the ground. Its ventilation loss 0.34 (n V + 3.6 Vsupply (1 − η)) (θi − θe): the air changes of
/// outdoor air and the mechanical supply its terminals give, less what heat recovery gives back.</para>
/// <para>A roof over a room counts at its sloped area: the plan area the energy model gives × the roof's 1 / cos of its pitch over the room
/// (<see cref="RoofSlope"/>); the energy export itself keeps its flat top.</para>
/// <para>An emitter's output at the design temperatures Φ = Φn (ΔTlm / ΔTlm,n)^n, ΔTlm = (tf − tr) / ln((tf − θi) / (tr − θi)).</para>
/// <para>H2: each emitter's flow from its share of its room's load (else its output) and ΔT, q = Φ / (ρ c ΔT); the flows add along the
/// pipes; R = f ρ v² / 2d (Colebrook–White), twice for a paired run; an emitter needs its circuit's losses and its own; the pump the
/// critical one's with its reserve; each other valve throttles the difference, Kv = Q / √Δp.</para>
/// </summary>
public static class HeatingCalc
{
    /// <summary>The volumetric heat of air (W h / m³ K).</summary>
    public const double AirHeat = 0.34;

    // ─── Emitters ───────────────────────────────────────────────────────────

    /// <summary>The logarithmic mean temperature difference of an emitter (K): (tf − tr) / ln((tf − θ) / (tr − θ)); the arithmetic one when they are near, 0 when the water is not over the room.</summary>
    public static double Lmtd(double flow, double ret, double room)
    {
        var a = flow - room;
        var b = ret - room;
        if (a <= 0 || b <= 0) return 0;
        return Math.Abs(a - b) < 1e-9 ? a : (a - b) / Math.Log(a / b);
    }

    /// <summary>An emitter's output (W) at the design temperatures in a room at θ, from its rated output.</summary>
    public static double Output(double rated, double room, HeatingSettings s)
    {
        var n = Lmtd(s["ratingFlow"], s["ratingReturn"], s["ratingRoom"]);
        var d = Lmtd(s["flowTemperature"], s["returnTemperature"], room);
        return n > 0 && d > 0 ? rated * Math.Pow(d / n, s["exponent"]) : 0;
    }

    /// <summary>The water's flow (L/s) carrying a heat (W) at the system's ΔT.</summary>
    public static double Flow(double watts, HeatingSettings s) => watts / (s["density"] * s["specificHeat"] * 1000 * s.DeltaT) * 1000;

    /// <summary>The friction gradient (Pa/m) of a flow (L/s) in one pipe of a bore (m).</summary>
    public static double Gradient(double litres, double bore, HeatingSettings s)
    {
        var v = PlumbingCalc.Velocity(litres, bore);
        if (v <= 0) return 0;
        var re = v * bore / (s["viscosity"] * 1e-6);
        return PlumbingCalc.Friction(re, s["roughness"] / 1000 / bore) * s["density"] * v * v / (2 * bore);
    }

    static bool IsEmitter(IModelView m, Entity n) =>
        Nodes.RoleOf(n) is { DutyUnit: "W" } role && role.KindIn(Services.Heating) == "endpoint" && Nodes.LocalPorts(m, n).Any(p => p.Service == Services.Heating);

    /// <summary>An emitter's rated output (W): its duty, else its role's.</summary>
    public static double Rated(IModelView m, Entity n) => IsEmitter(m, n) ? n.NumOrNull("duty") is { } d && d > 0 ? d : Nodes.RoleOf(n)!.Duty : 0;

    // ─── A pitched roof's true area ─────────────────────────────────────────

    /// <summary>The area (m²) two plan polygons share.</summary>
    static double SharedArea(IReadOnlyList<Vec2> a, IReadOnlyList<Vec2> b)
    {
        static IReadOnlyList<Vec2> Ccw(IReadOnlyList<Vec2> p) => Polygon2.SignedArea(p) < 0 ? [.. p.Reverse()] : p;
        var segs = new List<RegionBooleans.Seg>();
        foreach (var (loop, operand) in new[] { (Ccw(a), 0), (Ccw(b), 1) })
            for (var i = 0; i < loop.Count; i++) segs.Add(new RegionBooleans.Seg(loop[i], loop[(i + 1) % loop.Count], 0, operand));
        return RegionBooleans.Apply(segs, 2, RegionBooleans.Op.Intersect, 1e-7)
            .Sum(r => Math.Abs(Polygon2.SignedArea(r.Outer.Pts)) - r.Holes.Sum(h => Math.Abs(Polygon2.SignedArea(h.Pts))));
    }

    /// <summary>
    /// How much more a roof's covering is over a room than the room's plan (decision 3431): over the part of the room's plan each of its
    /// upward faces covers (of its covering), that face's true area over its plan area (1 / cos of its pitch), averaged by the plan area; 1 for a slab
    /// (flat), for a roof whose body is not built, or where no face of it is over the room.
    /// </summary>
    public static double RoofSlope(IQueryContext q, string roofId, IReadOnlyList<Vec2> ring)
    {
        if (ring.Count < 3 || q.Model.Get(roofId) is not { Class: IfcClass.Roof } || q.Geometry(roofId) is not { } g) return 1;
        double plan = 0, real = 0;
        // Its covering or its build-up's layers when it says which parts those are (not its gutters, downpipes, snow guards or timbers), else every part.
        var parts = g.Parts.Where(x => x.Key is { } k && (k.StartsWith("covering", StringComparison.Ordinal) || k.StartsWith("layer:", StringComparison.Ordinal))).ToList();
        foreach (var solid in (parts.Count > 0 ? parts : g.Parts).Select(x => x.Solid).OfType<Solid>())
            foreach (var f in solid.Faces)
            {
                var normal = VecMath.NewellNormal(f.Outer.Select(i => solid.Vertices[i]).ToArray());
                if (normal.Length < 1e-12) continue;
                var nz = normal.Z / normal.Length;
                if (nz < 0.05) continue;
                var shared = SharedArea([.. f.Outer.Select(i => solid.Vertices[i].Xy)], ring);
                if (shared <= 1e-9) continue;
                plan += shared;
                real += shared / nz;
            }
        return plan > 1e-9 ? real / plan : 1;
    }

    // ─── H1: the rooms ──────────────────────────────────────────────────────

    /// <summary>A room's design temperature: its own, else its use's; null when neither gives one (unheated, at the outdoor temperature).</summary>
    public static double? TemperatureOf(Entity room, RoomSettings s) => RoomSettings.Own(room, "temperature") ?? s.FieldOrNull(s.UseOf(room), "temperature");

    /// <summary>The storeys of a set of elements and the ones next to them (what the rooms' energy model needs to know about them).</summary>
    static HashSet<string>? StoreysAround(IModelView m, IEnumerable<string> ids)
    {
        var all = Spatial.Storeys(m).ToList();
        var set = new HashSet<string>();
        foreach (var id in ids)
            if (Spatial.StoreyOf(m, id) is { } st && all.FindIndex(x => x.Id == st.Id) is var i and >= 0)
                for (var j = Math.Max(0, i - 1); j <= Math.Min(all.Count - 1, i + 1); j++) set.Add(all[j].Id);
        return set.Count == 0 ? null : set;
    }

    /// <summary>Every room's heat loss (or those of the storeys around the given elements), with the emitters in it and their output.</summary>
    public static List<RoomHeat> Rooms(IQueryContext q, IEnumerable<string>? around = null)
    {
        var m = q.Model;
        var s = RoomSettings.Of(m);
        var outdoor = s["outdoorTemperature"];
        var model = EnergyModel.Build(q, new EnergyModel.Options(around != null ? StoreysAround(m, around) : null));
        var temperature = new Dictionary<string, double?>();
        foreach (var sp in model.Spaces) temperature[sp.Id] = m.Get(sp.RoomId) is { } r ? TemperatureOf(r, s) : null;
        double Across(string space) => temperature.GetValueOrDefault(space) ?? outdoor;
        // What each room's terminals supply (L/s), for its ventilation loss.
        var supply = VentilationCalc.RoomAir(q).Rooms.ToDictionary(r => r.RoomId, r => r.Supply);
        // The emitters in each room and their output at its temperature.
        var rooms = VentilationCalc.RoomsOf(q);
        var emitters = new Dictionary<string, List<(Entity Node, double Output)>>();
        foreach (var system in Systems.All(m).Where(x => Systems.Service(x) == Services.Heating))
        {
            var hs = HeatingSettings.Of(system);
            foreach (var n in Nodes.Of(m, system.Id).Where(n => IsEmitter(m, n)))
                if (VentilationCalc.RoomOf(m, rooms, n) is { } room)
                    (emitters.TryGetValue(room.Id, out var l) ? l : emitters[room.Id] = []).Add((n, Output(Rated(m, n), TemperatureOf(room, s) ?? outdoor, hs)));
        }
        var windows = model.WindowTypes.ToDictionary(w => w.Id);
        var constructions = model.Constructions.ToDictionary(c => c.Id);
        var list = new List<RoomHeat>();
        foreach (var sp in model.Spaces)
        {
            if (m.Get(sp.RoomId) is not { } room) continue;
            var ti = temperature[sp.Id];
            var parts = new List<HeatSurface>();
            double transmission = 0, missing = 0;
            if (ti is { } t && t > outdoor)
                foreach (var surf in model.Surfaces.Where(x => x.Spaces.Contains(sp.Id)))
                {
                    if (surf.ConstructionId == EnergyModel.AirBoundary) continue;
                    var other = surf.Spaces.FirstOrDefault(x => x != sp.Id);
                    var (across, factor) = surf.Boundary switch
                    {
                        "Outdoors" => (outdoor, 1.0),
                        "Ground" => (outdoor, s["groundFactor"]),
                        _ => (other != null ? Across(other) : outdoor, 1.0),
                    };
                    var dt = t - across;
                    if (dt <= 1e-9) continue;
                    var bridge = surf.Boundary is "Outdoors" or "Ground" ? s["bridgeAllowance"] : 0;
                    var openings = 0.0;
                    foreach (var o in surf.Openings)
                    {
                        double u = o.WindowTypeId is { } w && windows.TryGetValue(w, out var wt) ? wt.U
                            : o.ConstructionId is { } c && constructions.TryGetValue(c, out var oc) && oc.U is { } du ? du : EnergyModel.DefaultDoorU;
                        u += bridge;
                        var loss = u * o.Area * dt * factor;
                        parts.Add(new(o.Glazed ? "Window" : "Door", o.ElementId, o.Area, u, across, factor, loss));
                        transmission += loss;
                        openings += o.Area;
                    }
                    var area = Math.Max(0, surf.Area - openings);
                    // A pitched roof loses through its sloped area, not the room's plan (the energy model writes its top flat).
                    if (surf.Type == "Roof" && surf.ElementId is { } roofId) area *= RoofSlope(q, roofId, [.. surf.Points.Select(p => p.Xy)]);
                    if (area <= 1e-9) continue;
                    if (constructions.TryGetValue(surf.ConstructionId, out var con) && con.U is { } cu)
                    {
                        var u = cu + bridge;
                        var loss = u * area * dt * factor;
                        parts.Add(new(surf.Type, surf.ElementId, area, u, across, factor, loss));
                        transmission += loss;
                    }
                    else
                    {
                        parts.Add(new(surf.Type, surf.ElementId, area, null, across, factor, 0));
                        missing += area;
                    }
                }
            var ventilation = 0.0;
            if (ti is { } t2 && t2 > outdoor)
            {
                var n = RoomSettings.Own(room, "airChanges") ?? s["airChanges"];
                var vsu = supply.GetValueOrDefault(room.Id) * 3.6;
                ventilation = AirHeat * (n * sp.Volume + vsu * (1 - s["heatRecovery"])) * (t2 - outdoor);
            }
            var mine = emitters.GetValueOrDefault(room.Id) ?? [];
            list.Add(new RoomHeat(room.Id, room.Name, room.Str("number"), s.UseOf(room), sp.Area, sp.Volume, ti, outdoor, transmission, ventilation, missing, parts,
                [.. mine.Select(x => x.Node.Id)], mine.Sum(x => x.Output)));
        }
        return [.. list.OrderBy(r => r.Number ?? r.Name, StringComparer.Ordinal)];
    }

    // ─── H2: a heating system ───────────────────────────────────────────────

    public static IEnumerable<HeatingSystem> All(IQueryContext q) => Systems.All(q.Model).Where(s => Systems.Service(s) == Services.Heating).Select(s => Of(q, s));

    public static HeatingSystem Of(IQueryContext q, Entity system, IReadOnlyList<RoomHeat>? rooms = null)
    {
        var m = q.Model;
        var s = HeatingSettings.Of(system);
        var nodes = Nodes.Of(m, system.Id).Where(n => IsEmitter(m, n)).ToList();
        rooms ??= nodes.Count > 0 ? Rooms(q, nodes.Select(n => n.Id)) : [];
        var roomOf = rooms.SelectMany(r => r.Emitters.Select(e => (e, r))).ToDictionary(x => x.e, x => x.r);
        var outdoor = RoomSettings.Of(m)["outdoorTemperature"];
        var roomSettings = RoomSettings.Of(m);
        // Each emitter: its output in its room, the heat its flow carries (its share of its room's load, else its output).
        var own = new Dictionary<string, (double Rated, double Output, double Heat, string? Room)>();
        var placed = VentilationCalc.RoomsOf(q);
        foreach (var n in nodes)
        {
            var rated = Rated(m, n);
            var room = roomOf.GetValueOrDefault(n.Id);
            var roomEntity = room != null ? m.Get(room.RoomId) : VentilationCalc.RoomOf(m, placed, n);
            var output = Output(rated, roomEntity != null ? TemperatureOf(roomEntity, roomSettings) ?? outdoor : s["ratingRoom"], s);
            var share = room is { Heated: true, Load: > 0, Output: > 0 } ? room.Load * output / room.Output : output;
            own[n.Id] = (rated, output, share, roomEntity?.Id);
        }
        PlumbingCalc.Own OwnOf(Entity n) => own.TryGetValue(n.Id, out var x) && x.Heat > 0 ? new(x.Heat, x.Heat, 0) : default;
        var root = FlowWalk.Root(m, system, OwnOf, out var tree);
        var runs = new List<HeatRun>();
        var emitters = new List<HeatEmitter>();
        var paths = new Dictionary<string, double>();
        double Pairs(Runs.Setting setting) => setting.Pair ? 2 : 1;
        if (root != null)
            FlowWalk.Walk(m, root, FlowWalk.Sum,
                (run, setting, w) => Gradient(Flow(w, s), setting.Size, s) * Pairs(setting),
                (run, setting, w) => s["density"] * Math.Pow(PlumbingCalc.Velocity(Flow(w, s), setting.Size), 2) / 2 * Pairs(setting),
                s["zetaBend"], s["zetaTee"],
                (w, friction, fittings) =>
                {
                    var lps = Flow(w.Flow, s);
                    var rate = s["frictionRate"];
                    double? suggested = lps > 0
                        ? s.Sizes.Select(d => d / 1000).Where(d => PlumbingCalc.Velocity(lps, d) <= s["maxVelocity"] + 1e-9 && (rate <= 0 || Gradient(lps, d, s) <= rate + 1e-9)).Select(d => (double?)d).FirstOrDefault()
                        : null;
                    runs.Add(new(w.Run.Id, w.Flow, w.Vertex.Count, lps, w.Setting.Size, PlumbingCalc.Velocity(lps, w.Setting.Size), Gradient(lps, w.Setting.Size, s), rate, w.Length,
                        friction / 1000, fittings / 1000, suggested, s["maxVelocity"]));
                },
                (v, loss) => { if (v.Node is { } node && v.Own.Flow > 0 && v != root) paths[node.Id] = loss / 1000; });
        var needed = paths.ToDictionary(x => x.Key, x => x.Value + s["terminalLoss"]);
        var critical = needed.OrderByDescending(x => x.Value).Select(x => x.Key).FirstOrDefault();
        var most = critical != null ? needed[critical] : 0;
        foreach (var n in nodes)
        {
            if (!paths.TryGetValue(n.Id, out var loss)) continue;
            var o = own[n.Id];
            var flow = Flow(o.Heat, s);
            // Its valve takes its own pressure and what the critical circuit leaves over on its shorter one.
            var valve = s["terminalLoss"] + (most - needed[n.Id]);
            var kv = valve > 0 ? flow * 3.6 / Math.Sqrt(valve / 100) : 0;
            emitters.Add(new(n.Id, o.Room, o.Rated, o.Output, o.Heat, flow, loss, needed[n.Id], valve, kv));
        }
        var source = root?.Node;
        double? duty = source != null && Nodes.RoleOf(source) is { DutyUnit: "W" } sr ? source.NumOrNull("duty") ?? sr.Duty : null;
        var heat = root?.Sum ?? 0;
        var unreached = Runs.Of(m, system.Id).Where(r => !tree.Seen.Contains(r.Id)).Select(r => r.Id).ToList();
        return new HeatingSystem(system.Id, system.Name, s, source?.Id, runs, emitters, heat, Flow(heat, s), critical, most * (1 + s["pumpReserve"] / 100),
            duty is > 0 ? duty : null, unreached);
    }

    // ─── JSON ───────────────────────────────────────────────────────────────

    static double R(double v, int digits = 3) => Math.Round(v, digits);

    public static JsonObject Json(HeatSurface x) => new()
    {
        ["kind"] = x.Kind, ["elementId"] = x.ElementId, ["area"] = R(x.Area, 2), ["u"] = x.U is { } u ? R(u) : null, ["across"] = R(x.Across, 1), ["factor"] = x.Factor, ["loss"] = R(x.Loss, 1),
    };

    public static JsonObject Json(RoomHeat r) => new()
    {
        ["id"] = r.RoomId, ["name"] = r.Name, ["number"] = r.Number, ["use"] = r.Use, ["area"] = R(r.Area, 2), ["volume"] = R(r.Volume, 2), ["temperature"] = r.Temperature,
        ["outdoor"] = r.Outdoor, ["heated"] = r.Heated, ["transmission"] = R(r.Transmission, 1), ["ventilation"] = R(r.Ventilation, 1), ["load"] = R(r.Load, 1),
        ["missingArea"] = R(r.MissingArea, 2), ["output"] = R(r.Output, 1), ["ok"] = r.Ok,
        ["emitters"] = new JsonArray([.. r.Emitters.Select(x => (JsonNode)x)]), ["surfaces"] = new JsonArray([.. r.Surfaces.Select(x => (JsonNode)Json(x))]),
    };

    public static JsonObject Json(HeatRun r) => new()
    {
        ["id"] = r.RunId, ["heat"] = R(r.Heat, 1), ["emitters"] = r.Emitters, ["flow"] = R(r.Flow, 4), ["size"] = r.Size, ["velocity"] = R(r.Velocity), ["gradient"] = R(r.Gradient, 1),
        ["rate"] = r.Rate, ["limit"] = r.Limit, ["length"] = R(r.Length, 2), ["friction"] = R(r.Friction), ["fittings"] = R(r.Fittings), ["suggested"] = r.Suggested,
        ["velocityOk"] = r.VelocityOk, ["frictionOk"] = r.FrictionOk, ["ok"] = r.Ok,
    };

    public static JsonObject Json(HeatEmitter e) => new()
    {
        ["id"] = e.Id, ["room"] = e.RoomId, ["rated"] = R(e.Rated, 1), ["output"] = R(e.Output, 1), ["heat"] = R(e.Heat, 1), ["flow"] = R(e.Flow, 4), ["loss"] = R(e.Loss),
        ["needed"] = R(e.Needed, 2), ["valve"] = R(e.Valve, 2), ["kv"] = R(e.Kv),
    };

    public static JsonObject Json(HeatingSystem h) => new()
    {
        ["id"] = h.Id, ["name"] = h.Name, ["source"] = h.Source, ["heat"] = R(h.Heat, 1), ["flow"] = R(h.Flow, 4), ["critical"] = h.Critical, ["pumpHead"] = R(h.PumpHead, 2),
        ["sourceDuty"] = h.SourceDuty, ["sourceOk"] = h.SourceOk,
        ["runs"] = new JsonArray([.. h.Runs.Select(x => (JsonNode)Json(x))]), ["emitters"] = new JsonArray([.. h.Emitters.Select(x => (JsonNode)Json(x))]),
        ["unreached"] = new JsonArray([.. h.Unreached.Select(x => (JsonNode)x)]),
    };

    /// <summary>What the calculation says of one element (Properties): a heating pipe, an emitter, the source, a room. Null when it is in none.</summary>
    public static JsonObject? OfElement(IQueryContext q, string id)
    {
        var m = q.Model;
        var e = m.Get(id);
        if (e == null) return null;
        if (e.Class == Lapin.Architecture.Rooms.Class)
        {
            var room = Rooms(q, [id]).FirstOrDefault(r => r.RoomId == id);
            return room == null ? null : new JsonObject { ["kind"] = "room", ["room"] = Json(room), ["own"] = (e.Attrs["mep"] as JsonObject)?.DeepClone() };
        }
        var system = Runs.IsRun(e) ? Runs.SystemOf(m, e) : Nodes.IsNode(e) ? m.Get(e.Str("systemId") ?? "") : null;
        if (system == null || Systems.Service(system) != Services.Heating) return null;
        var h = Of(q, system);
        if (Runs.IsRun(e)) return new JsonObject { ["kind"] = "pipe", ["run"] = h.Runs.FirstOrDefault(r => r.RunId == id) is { } x ? Json(x) : null };
        if (h.Source == id)
            return new JsonObject
            {
                ["kind"] = "source", ["heat"] = R(h.Heat, 1), ["flow"] = R(h.Flow, 4), ["pumpHead"] = R(h.PumpHead, 2), ["sourceDuty"] = h.SourceDuty, ["sourceOk"] = h.SourceOk,
                ["critical"] = h.Critical is { } c ? m.Get(c)?.Name : null,
            };
        if (h.Emitters.FirstOrDefault(x => x.Id == id) is { } em)
            return new JsonObject { ["kind"] = "emitter", ["emitter"] = Json(em), ["critical"] = h.Critical == id, ["room"] = em.RoomId is { } r ? m.Get(r)?.Name : null };
        return IsEmitter(m, e) ? new JsonObject { ["kind"] = "emitter", ["emitter"] = null } : null;
    }
}
