using System.Text.Json.Nodes;
using Lapin.Model;
using Lapin.Platform;

namespace Lapin.Mep;

/// <summary>
/// Heating's commands, queries, schedules and IFC (decisions 3415–3419): each heating system's values; <c>mep.heating</c>,
/// <c>mep.heatLoss</c>, <c>mep.heatingOf</c>, <c>mep.heatingSettings</c>; the schedules <c>mep-heat-loss</c>, <c>mep-heating</c> and
/// <c>mep-emitters</c>; property sets of Lapin's own. The rooms' design temperatures and the project's heat values are the rooms'
/// table's (<c>mep.setRoomSettings</c>, <c>mep.setRoom</c>).
/// </summary>
public static class HeatingModule
{
    static Entity HeatingSystem(IModelView m, string? id)
    {
        var s = Systems.Require(m, id);
        if (Systems.Service(s) != Services.Heating) throw new CommandException($"„{s.Name}” is not a heating system.");
        return s;
    }

    public static void Register(IModuleRegistry r)
    {
        // {systemId?} → every heating system's pipes, emitters, pump and source.
        // catalogue description: Every heating system's pipes, emitters, pump and source: {systemId?}. Nothing changes (the interface asks per element: mep.heatingOf).
        r.Query("heating", (q, a) =>
        {
            var systems = (string?)a["systemId"] is { } sid ? [HeatingSystem(q.Model, sid)] : Systems.All(q.Model).Where(s => Systems.Service(s) == Services.Heating).ToList();
            var rooms = systems.Count > 0 ? HeatingCalc.Rooms(q) : [];
            return new JsonArray([.. systems.Select(s => (JsonNode)HeatingCalc.Json(HeatingCalc.Of(q, s, rooms)))]);
        });
        // {} → every room's heat loss and its emitters' output.
        // catalogue description: Every room's heat loss and its emitters' output, in one answer. Nothing changes.
        r.Query("heatLoss", (q, _) => new JsonArray([.. HeatingCalc.Rooms(q).Select(x => (JsonNode)HeatingCalc.Json(x))]));
        // {id} → what the calculation says of a pipe, an emitter, the source or a room; null when nothing.
        r.Query("heatingOf", (q, a) => HeatingCalc.OfElement(q, (string?)a["id"] ?? ""));
        r.Query("heatingSettings", (q, a) =>
        {
            var s = HeatingSystem(q.Model, (string?)a["systemId"]);
            return new JsonObject
            {
                ["values"] = HeatingSettings.Of(s).ToJson(), ["defaults"] = HeatingSettings.Default().ToJson(),
                ["indicative"] = new JsonArray([.. HeatingSettings.Indicative(s).Select(k => (JsonNode)k)]),
            };
        });
        // {systemId, settings: {key: value | null}}: the user's own over Lapin's (null: back to Lapin's), checked; one step.
        r.Command("setHeatingSettings", "Heating calculation settings", (ctx, a) =>
        {
            var s = HeatingSystem(ctx.Model, (string?)a["systemId"]);
            if (a["settings"] is not JsonObject given) throw new CommandException("Which settings? (settings: {key: value})");
            var known = HeatingSettings.Default().Keys.ToHashSet();
            var own = (s.Attrs[HeatingSettings.Key] as JsonObject)?.DeepClone() as JsonObject ?? new JsonObject();
            foreach (var (k, v) in given)
            {
                if (!known.Contains(k)) throw new CommandException($"„{k}” is not a setting of this system: {string.Join(", ", known)}.");
                if (v == null) own.Remove(k); else own[k] = v.DeepClone();
            }
            HeatingSettings.Default().With(own, strict: true);
            var attrs = s.CloneAttrs();
            if (own.Count == 0) attrs.Remove(HeatingSettings.Key); else attrs[HeatingSettings.Key] = own;
            ctx.Replace(s.With(attrs: attrs));
            return null;
        });
        r.Service<IScheduleSource>(new HeatLossSchedule());
        r.Service<IScheduleSource>(new HeatingSchedule());
        r.Service<IScheduleSource>(new EmitterSchedule());
        r.Service<IIfcElementSets>(new HeatingSets());
    }
}

/// <summary>Heating's results as property sets of Lapin's own (never Pset_): Lapin_SpaceHeatLoss, Lapin_HeatingRun, Lapin_SpaceHeater, Lapin_HeatSource.</summary>
sealed class HeatingSets : IIfcElementSets
{
    // The results of the model being written, worked out once for all its elements (the rooms' energy model is the project's).
    IModelView? model;
    List<RoomHeat> rooms = [];
    readonly Dictionary<string, HeatingSystem> systems = [];

    public IEnumerable<IfcStandardSet> Sets(IModelView m, Entity e)
    {
        var q = new ModelQuery(m);
        if (!Systems.All(m).Any(s => Systems.Service(s) == Services.Heating)) yield break;
        if (!ReferenceEquals(model, m))
        {
            model = m;
            rooms = HeatingCalc.Rooms(q);
            systems.Clear();
        }
        if (e.Class == Lapin.Architecture.Rooms.Class)
        {
            if (rooms.FirstOrDefault(x => x.RoomId == e.Id) is { Heated: true } room)
                yield return new IfcStandardSet("Lapin_SpaceHeatLoss", [new("DesignTemperature", "IFCTHERMODYNAMICTEMPERATUREMEASURE", room.Temperature!.Value + 273.15),
                    new("OutdoorTemperature", "IFCTHERMODYNAMICTEMPERATUREMEASURE", room.Outdoor + 273.15), new("TransmissionLoss", "IFCPOWERMEASURE", room.Transmission),
                    new("VentilationLoss", "IFCPOWERMEASURE", room.Ventilation), new("HeatLoad", "IFCPOWERMEASURE", room.Load), new("EmitterOutput", "IFCPOWERMEASURE", room.Output),
                    .. room.Ok is { } ok ? new IfcStandardProperty[] { new("EmittersSufficient", "IFCBOOLEAN", ok) } : []]);
            yield break;
        }
        var system = Runs.IsRun(e) ? Runs.SystemOf(m, e) : Nodes.IsNode(e) ? m.Get(e.Str("systemId") ?? "") : null;
        if (system == null || Systems.Service(system) != Services.Heating) yield break;
        var h = systems.TryGetValue(system.Id, out var known) ? known : systems[system.Id] = HeatingCalc.Of(q, system, rooms);
        if (Runs.IsRun(e))
        {
            if (h.Runs.FirstOrDefault(r => r.RunId == e.Id) is { } r)
                yield return new IfcStandardSet("Lapin_HeatingRun", [new("Heat", "IFCPOWERMEASURE", r.Heat), new("DesignFlow", "IFCVOLUMETRICFLOWRATEMEASURE", r.Flow / 1000),
                    new("Velocity", "IFCLINEARVELOCITYMEASURE", r.Velocity), new("FrictionLoss", "IFCPRESSUREMEASURE", r.Friction * 1000), new("FittingsLoss", "IFCPRESSUREMEASURE", r.Fittings * 1000),
                    new("WithinLimits", "IFCBOOLEAN", r.Ok), .. r.Suggested is { } sg ? new IfcStandardProperty[] { new("SuggestedSize", "IFCLENGTHMEASURE", sg) } : []]);
            yield break;
        }
        if (h.Source == e.Id)
            yield return new IfcStandardSet("Lapin_HeatSource", [new("Heat", "IFCPOWERMEASURE", h.Heat), new("DesignFlow", "IFCVOLUMETRICFLOWRATEMEASURE", h.Flow / 1000),
                new("PumpHead", "IFCPRESSUREMEASURE", h.PumpHead * 1000), .. h.SourceOk is { } ok ? new IfcStandardProperty[] { new("DutySufficient", "IFCBOOLEAN", ok) } : []]);
        else if (h.Emitters.FirstOrDefault(x => x.Id == e.Id) is { } em)
            yield return new IfcStandardSet("Lapin_SpaceHeater", [new("RatedOutput", "IFCPOWERMEASURE", em.Rated), new("DesignOutput", "IFCPOWERMEASURE", em.Output),
                new("Heat", "IFCPOWERMEASURE", em.Heat), new("DesignFlow", "IFCVOLUMETRICFLOWRATEMEASURE", em.Flow / 1000), new("PressureNeededAtSource", "IFCPRESSUREMEASURE", em.Needed * 1000),
                new("ValvePressureDrop", "IFCPRESSUREMEASURE", em.Valve * 1000), new("ValveKv", "IFCREAL", em.Kv), new("Critical", "IFCBOOLEAN", h.Critical == e.Id)]);
    }
}

/// <summary>Room heat loss (<c>mep-heat-loss</c>, decision 3417): a row per heated room, the total after them.</summary>
public sealed class HeatLossSchedule : IScheduleSource
{
    public string Kind => "mep-heat-loss";
    public string Label => "Room heat loss";

    public static string Check(RoomHeat r) => r.MissingArea > 0 ? "U missing" : r.Ok is null ? "" : r.Emitters.Count == 0 ? "No emitter" : r.Ok == true ? "OK" : "Emitters short";

    public ScheduleGrid Grid(IQueryContext q)
    {
        var rooms = HeatingCalc.Rooms(q).Where(r => r.Heated).ToList();
        var rows = new List<IReadOnlyList<string>>();
        var keys = new List<string?>();
        foreach (var r in rooms)
        {
            rows.Add([r.Number is { } n ? $"{n} {r.Name}" : r.Name, r.Use == RoomSettings.Other ? "" : r.Use, PlumbingModule.N(r.Temperature ?? 0, "0.#"), PlumbingModule.N(r.Area, "0.0"),
                PlumbingModule.N(r.Volume, "0.0"), PlumbingModule.N(r.Transmission, "0"), PlumbingModule.N(r.Ventilation, "0"), PlumbingModule.N(r.Load, "0"), PlumbingModule.N(r.Output, "0"), Check(r)]);
            keys.Add(r.RoomId);
        }
        rows.Add(["Total", "", "", PlumbingModule.N(rooms.Sum(r => r.Area), "0.0"), PlumbingModule.N(rooms.Sum(r => r.Volume), "0.0"), PlumbingModule.N(rooms.Sum(r => r.Transmission), "0"),
            PlumbingModule.N(rooms.Sum(r => r.Ventilation), "0"), PlumbingModule.N(rooms.Sum(r => r.Load), "0"), PlumbingModule.N(rooms.Sum(r => r.Output), "0"), ""]);
        keys.Add(null);
        return new ScheduleGrid(Label, ["Room", "Use", "θi (°C)", "Area (m²)", "Volume (m³)", "Transmission (W)", "Ventilation (W)", "Heat load (W)", "Emitters (W)", "Check"], rows, keys);
    }
}

/// <summary>Heating pipes (<c>mep-heating</c>, decision 3418): a row per pipe under its system, its pump and source after them.</summary>
public sealed class HeatingSchedule : IScheduleSource
{
    public string Kind => "mep-heating";
    public string Label => "Heating pipes";

    public static string Check(HeatRun r) => !r.VelocityOk ? "Velocity over" : !r.FrictionOk ? "Friction over" : "OK";

    public ScheduleGrid Grid(IQueryContext q)
    {
        var m = q.Model;
        var rows = new List<IReadOnlyList<string>>();
        var systems = Systems.All(m).Where(s => Systems.Service(s) == Services.Heating).ToList();
        var rooms = systems.Count > 0 ? HeatingCalc.Rooms(q) : [];
        foreach (var h in systems.Select(s => HeatingCalc.Of(q, s, rooms)))
        {
            foreach (var r in h.Runs.OrderByDescending(r => r.Heat))
                rows.Add([h.Name, m.Get(r.RunId)?.Name ?? r.RunId, $"{r.Emitters}", PlumbingModule.N(r.Heat, "0"), PlumbingModule.N(r.Flow, "0.000"), PlumbingModule.Mm(r.Size),
                    PlumbingModule.N(r.Velocity, "0.00"), PlumbingModule.N(r.Gradient, "0"), PlumbingModule.N(r.Length, "0.0"), PlumbingModule.N(r.Friction + r.Fittings, "0.0"),
                    r.Suggested is { } sg ? PlumbingModule.Mm(sg) : "", Check(r)]);
            rows.Add([h.Name, h.Source is { } src ? m.Get(src)?.Name ?? "Total" : "Total", $"{h.Emitters.Count}", PlumbingModule.N(h.Heat, "0"), PlumbingModule.N(h.Flow, "0.000"), "", "", "", "",
                PlumbingModule.N(h.PumpHead, "0.0"), "", h.SourceOk == false ? "Source short" : "OK"]);
        }
        return new ScheduleGrid(Label, ["System", "Run", "Emitters", "Heat (W)", "Flow (L/s)", "Size (mm)", "Velocity (m/s)", "R (Pa/m)", "Length (m)", "Loss (kPa)", "Suggested (mm)", "Check"], rows);
    }
}

/// <summary>Emitters and valves (<c>mep-emitters</c>, decision 3418): each emitter's room, output, flow, the pressure at the source, its valve's drop and Kv.</summary>
public sealed class EmitterSchedule : IScheduleSource
{
    public string Kind => "mep-emitters";
    public string Label => "Emitters and valves";

    public ScheduleGrid Grid(IQueryContext q)
    {
        var m = q.Model;
        var rows = new List<IReadOnlyList<string>>();
        var keys = new List<string?>();
        var systems = Systems.All(m).Where(s => Systems.Service(s) == Services.Heating).ToList();
        var rooms = systems.Count > 0 ? HeatingCalc.Rooms(q) : [];
        foreach (var h in systems.Select(s => HeatingCalc.Of(q, s, rooms)))
            foreach (var e in h.Emitters.OrderByDescending(e => e.Needed))
            {
                rows.Add([h.Name, m.Get(e.Id)?.Name ?? e.Id, e.RoomId is { } r ? m.Get(r)?.Name ?? "" : "", PlumbingModule.N(e.Rated, "0"), PlumbingModule.N(e.Output, "0"),
                    PlumbingModule.N(e.Heat, "0"), PlumbingModule.N(e.Flow, "0.000"), PlumbingModule.N(e.Needed, "0.0"), PlumbingModule.N(e.Valve, "0.0"), PlumbingModule.N(e.Kv, "0.00"),
                    h.Critical == e.Id ? "Critical" : ""]);
                keys.Add(e.Id);
            }
        return new ScheduleGrid(Label, ["System", "Emitter", "Room", "Rated (W)", "Output (W)", "Heat (W)", "Flow (L/s)", "Pressure at source (kPa)", "Valve Δp (kPa)", "Kv (m³/h)", ""], rows, keys);
    }
}
