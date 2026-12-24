using System.Text.Json.Nodes;
using Lapin.Model;
using Lapin.Platform;

namespace Lapin.Mep;

/// <summary>
/// Ventilation's commands, queries, schedules and IFC (decisions 3410–3414): the project's room table and a room's own values, each air
/// system's duct values; <c>mep.ventilation</c>, <c>mep.airRooms</c>, <c>mep.ventilationOf</c>, <c>mep.ventilationSettings</c>,
/// <c>mep.roomSettings</c>; the schedules <c>mep-ducts</c> and <c>mep-air-rooms</c>; property sets of Lapin's own.
/// </summary>
public static class VentilationModule
{
    static Entity AirSystem(IModelView m, string? id)
    {
        var s = Systems.Require(m, id);
        if (!Services.IsAir(Systems.Service(s))) throw new CommandException($"„{s.Name}” is not a supply or extract air system.");
        return s;
    }

    public static void Register(IModuleRegistry r)
    {
        // {systemId?} → every air system's ducts, terminals and fan.
        // catalogue description: Every air system's ducts, terminals and fan: {systemId?}. Nothing changes.
        r.Query("ventilation", (q, a) =>
        {
            var m = q.Model;
            var systems = (string?)a["systemId"] is { } sid ? [AirSystem(m, sid)] : Systems.All(m).Where(s => Services.IsAir(Systems.Service(s))).ToList();
            return new JsonArray([.. systems.Select(s => (JsonNode)VentilationCalc.Json(VentilationCalc.Of(m, s)))]);
        });
        // {} → every room's air (needed and given) and each department's balance.
        // catalogue description: Every room's air, needed and given, and each department's balance, in one answer. Nothing changes.
        r.Query("airRooms", (q, _) =>
        {
            var (rooms, groups) = VentilationCalc.RoomAir(q);
            return new JsonObject
            {
                ["rooms"] = new JsonArray([.. rooms.Select(x => (JsonNode)VentilationCalc.Json(x))]),
                ["groups"] = new JsonArray([.. groups.Select(x => (JsonNode)VentilationCalc.Json(x))]),
            };
        });
        // {id} → what the calculation says of a duct, a terminal, a fan or a room; null when nothing.
        r.Query("ventilationOf", (q, a) => VentilationCalc.OfElement(q, (string?)a["id"] ?? ""));
        // {systemId} → the duct values its calculation reads, Lapin's beside them, the keys left at Lapin's.
        r.Query("ventilationSettings", (q, a) =>
        {
            var s = AirSystem(q.Model, (string?)a["systemId"]);
            return new JsonObject
            {
                ["service"] = Systems.Service(s), ["values"] = VentilationSettings.Of(s).ToJson(), ["defaults"] = VentilationSettings.Default().ToJson(),
                ["indicative"] = new JsonArray([.. VentilationSettings.Indicative(s).Select(k => (JsonNode)k)]),
            };
        });
        // {systemId, settings: {key: value | null}}: the user's own over Lapin's (null: back to Lapin's), checked; one step.
        r.Command("setVentilationSettings", "Ventilation calculation settings", (ctx, a) =>
        {
            var s = AirSystem(ctx.Model, (string?)a["systemId"]);
            if (a["settings"] is not JsonObject given) throw new CommandException("Which settings? (settings: {key: value})");
            var lapins = VentilationSettings.Default();
            lapins.With(given, strict: true);
            var known = lapins.Keys.ToHashSet();
            var own = (s.Attrs[VentilationSettings.Key] as JsonObject)?.DeepClone() as JsonObject ?? new JsonObject();
            foreach (var (k, v) in given)
            {
                if (!known.Contains(k)) throw new CommandException($"„{k}” is not a setting of this system: {string.Join(", ", known)}.");
                if (v == null) own.Remove(k); else own[k] = v.DeepClone();
            }
            var attrs = s.CloneAttrs();
            if (own.Count == 0) attrs.Remove(VentilationSettings.Key); else attrs[VentilationSettings.Key] = own;
            ctx.Replace(s.With(attrs: attrs));
            return null;
        });
        // {} → the project's room table (uses and numbers), Lapin's beside it, what is left at Lapin's.
        r.Query("roomSettings", (q, _) => new JsonObject
        {
            ["values"] = RoomSettings.Of(q.Model).ToJson(), ["defaults"] = RoomSettings.Default().ToJson(),
            ["indicative"] = new JsonArray([.. RoomSettings.Indicative(q.Model).Select(k => (JsonNode)k)]),
        });
        // {settings: {number: value | null, uses: {use: {field: value | null} | null}}}: the project's own over Lapin's; one step.
        r.Command("setRoomSettings", "Room air and heat settings", (ctx, a) =>
        {
            var project = Spatial.Project(ctx.Model) ?? throw new CommandException("The model has no project.");
            if (a["settings"] is not JsonObject given) throw new CommandException("Which settings? (settings: {key: value, uses: {use: {field: value}}})");
            RoomSettings.Default().With(given, strict: true);
            var known = RoomSettings.Numbers.Select(x => x.Key).ToHashSet();
            var own = (project.Attrs[RoomSettings.Key] as JsonObject)?.DeepClone() as JsonObject ?? new JsonObject();
            foreach (var (k, v) in given)
            {
                if (k == "uses")
                {
                    if (v is not JsonObject uses) throw new CommandException("uses: {use: {field: value}}");
                    var ownUses = own["uses"] as JsonObject ?? new JsonObject();
                    foreach (var (use, fields) in uses)
                    {
                        var key = ownUses.Select(x => x.Key).FirstOrDefault(x => string.Equals(x, use, StringComparison.OrdinalIgnoreCase)) ?? use.Trim();
                        if (fields == null) { ownUses.Remove(key); continue; }
                        var row = ownUses[key] as JsonObject ?? new JsonObject();
                        foreach (var (f, fv) in (JsonObject)fields) { if (fv == null) row.Remove(f); else row[f] = fv.DeepClone(); }
                        // A use of the user's own with nothing in it still names the use (a room may take it): kept empty.
                        ownUses[key] = row;
                        if (row.Count == 0 && RoomSettings.Default().Uses.Any(u => string.Equals(u, key, StringComparison.OrdinalIgnoreCase))) ownUses.Remove(key);
                    }
                    if (ownUses.Count == 0) own.Remove("uses"); else own["uses"] = ownUses;
                    continue;
                }
                if (!known.Contains(k)) throw new CommandException($"„{k}” is not a room setting: {string.Join(", ", known.Append("uses"))}.");
                if (v == null) own.Remove(k); else own[k] = v.DeepClone();
            }
            var attrs = project.CloneAttrs();
            if (own.Count == 0) attrs.Remove(RoomSettings.Key); else attrs[RoomSettings.Key] = own;
            ctx.Replace(project.With(attrs: attrs));
            return null;
        });
        // {id, occupants?, supply?, extract?, temperature?, airChanges?}: a room's own people, the supply and extract it needs (L/s), its design temperature and air changes; null: by its use again.
        r.Command("setRoom", "Room air and heat", (ctx, a) =>
        {
            var room = ctx.Model.Get((string?)a["id"] ?? "") is { Class: Lapin.Architecture.Rooms.Class } x ? x : throw new CommandException("Which room? (id)");
            var own = (room.Attrs["mep"] as JsonObject)?.DeepClone() as JsonObject ?? new JsonObject();
            foreach (var (key, max, what) in RoomKeys)
            {
                if (!a.ContainsKey(key)) continue;
                if (a[key] == null) { own.Remove(key); continue; }
                own[key] = Json.Number(a[key]) is { } d && d >= RoomMin(key) && d <= max ? d : throw new CommandException($"{what} is between {RoomMin(key)} and {max}.");
            }
            var attrs = room.CloneAttrs();
            if (own.Count == 0) attrs.Remove("mep"); else attrs["mep"] = own;
            ctx.Replace(room.With(attrs: attrs));
            return null;
        });
        r.Service<IScheduleSource>(new DuctSchedule());
        r.Service<IScheduleSource>(new AirRoomSchedule());
        r.Service<IIfcElementSets>(new VentilationSets());
    }

    /// <summary>A room's own values: key, largest, what it is.</summary>
    internal static readonly List<(string Key, double Max, string What)> RoomKeys =
    [
        ("occupants", 10000, "The occupants"), ("supply", 100000, "The supply it needs (L/s)"), ("extract", 100000, "The extract it needs (L/s)"),
        ("temperature", 40, "The design temperature (°C)"), ("airChanges", 20, "The air changes (1/h)"),
    ];

    internal static double RoomMin(string key) => key == "temperature" ? -30 : 0;
}

/// <summary>Ventilation's results as property sets of Lapin's own (never Pset_): Lapin_DuctRun, Lapin_AirTerminal, Lapin_Fan, Lapin_SpaceVentilation.</summary>
sealed class VentilationSets : IIfcElementSets
{
    public IEnumerable<IfcStandardSet> Sets(IModelView m, Entity e)
    {
        if (e.Class == Lapin.Architecture.Rooms.Class)
        {
            if (VentilationCalc.RoomAir(new ModelQuery(m)).Rooms.FirstOrDefault(x => x.RoomId == e.Id) is { } room && (room.NeedSupply > 0 || room.NeedExtract > 0 || room.Terminals.Count > 0))
                yield return new IfcStandardSet("Lapin_SpaceVentilation", [new("Use", "IFCLABEL", room.Use), new("Occupants", "IFCREAL", room.People),
                    new("SupplyNeeded", "IFCVOLUMETRICFLOWRATEMEASURE", room.NeedSupply / 1000), new("Supply", "IFCVOLUMETRICFLOWRATEMEASURE", room.Supply / 1000),
                    new("ExtractNeeded", "IFCVOLUMETRICFLOWRATEMEASURE", room.NeedExtract / 1000), new("Extract", "IFCVOLUMETRICFLOWRATEMEASURE", room.Extract / 1000),
                    new("SupplySufficient", "IFCBOOLEAN", room.SupplyOk), new("ExtractSufficient", "IFCBOOLEAN", room.ExtractOk)]);
            yield break;
        }
        if (Runs.IsRun(e))
        {
            if (Runs.SystemOf(m, e) is not { } sys || !Services.IsAir(Systems.Service(sys))) yield break;
            if (VentilationCalc.Of(m, sys).Runs.FirstOrDefault(r => r.RunId == e.Id) is { } d)
                yield return new IfcStandardSet("Lapin_DuctRun", [new("DesignFlow", "IFCVOLUMETRICFLOWRATEMEASURE", d.Flow / 1000), new("Velocity", "IFCLINEARVELOCITYMEASURE", d.Velocity),
                    new("FrictionGradient", "IFCREAL", d.Gradient), new("FrictionLoss", "IFCPRESSUREMEASURE", d.Friction), new("FittingsLoss", "IFCPRESSUREMEASURE", d.Fittings),
                    new("WithinLimits", "IFCBOOLEAN", d.Ok), .. d.Suggested is { } sg ? new IfcStandardProperty[] { new("SuggestedSize", "IFCLENGTHMEASURE", sg) } : []]);
            yield break;
        }
        if (!Nodes.IsNode(e) || m.Get(e.Str("systemId") ?? "") is not { } system || !Services.IsAir(Systems.Service(system))) yield break;
        var air = VentilationCalc.Of(m, system);
        if (air.Fan == e.Id)
            yield return new IfcStandardSet("Lapin_Fan", [new("DesignFlow", "IFCVOLUMETRICFLOWRATEMEASURE", air.Flow / 1000), new("PressureNeeded", "IFCPRESSUREMEASURE", air.Pressure),
                new("FanPressure", "IFCPRESSUREMEASURE", air.FanPressure), new("Power", "IFCPOWERMEASURE", air.Power),
                .. air.FanOk is { } ok ? new IfcStandardProperty[] { new("FlowSufficient", "IFCBOOLEAN", ok) } : []]);
        else if (air.Terminals.FirstOrDefault(t => t.Id == e.Id) is { } t)
            yield return new IfcStandardSet("Lapin_AirTerminal", [new("Flow", "IFCVOLUMETRICFLOWRATEMEASURE", t.Flow / 1000), new("PressureNeededAtFan", "IFCPRESSUREMEASURE", t.Needed),
                new("Critical", "IFCBOOLEAN", air.Critical == e.Id)]);
    }
}

/// <summary>Ducts (<c>mep-ducts</c>, decision 3413): a row per duct under its system, its fan's duty after them.</summary>
public sealed class DuctSchedule : IScheduleSource
{
    public string Kind => "mep-ducts";
    public string Label => "Ducts";

    public static string Check(DuctRun r) => !r.VelocityOk ? "Velocity over" : !r.FrictionOk ? "Friction over" : "OK";

    static string Size(DuctRun r) => r.Height is { } h ? $"{PlumbingModule.Mm(r.Size)}×{PlumbingModule.Mm(h)}" : PlumbingModule.Mm(r.Size);

    public ScheduleGrid Grid(IQueryContext q)
    {
        var m = q.Model;
        var rows = new List<IReadOnlyList<string>>();
        foreach (var a in VentilationCalc.All(m))
        {
            foreach (var r in a.Runs.OrderByDescending(r => r.Flow))
                rows.Add([a.Name, m.Get(r.RunId)?.Name ?? r.RunId, $"{r.Terminals}", PlumbingModule.N(r.Flow, "0.#"), Size(r), PlumbingModule.N(r.Velocity, "0.00"),
                    PlumbingModule.N(r.Gradient, "0.00"), PlumbingModule.N(r.Length, "0.0"), PlumbingModule.N(r.Friction + r.Fittings, "0"), r.Suggested is { } sg ? PlumbingModule.Mm(sg) : "", Check(r)]);
            rows.Add([a.Name, a.Fan is { } f ? m.Get(f)?.Name ?? "Total" : "Total", $"{a.Terminals.Count}", PlumbingModule.N(a.Flow, "0.#"), "", "", "", "",
                PlumbingModule.N(a.FanPressure, "0"), a.Power > 0 ? $"{PlumbingModule.N(a.Power, "0")} W" : "", a.FanOk == false ? "Fan short" : "OK"]);
        }
        return new ScheduleGrid(Label, ["System", "Run", "Terminals", "Flow (L/s)", "Size (mm)", "Velocity (m/s)", "R (Pa/m)", "Length (m)", "Loss (Pa)", "Suggested (mm)", "Check"], rows);
    }
}

/// <summary>Room air flows (<c>mep-air-rooms</c>, decision 3412): a row per room, each department's balance after them.</summary>
public sealed class AirRoomSchedule : IScheduleSource
{
    public string Kind => "mep-air-rooms";
    public string Label => "Room air flows";

    public static string Check(AirRoom r) => r.Ok ? "OK" : !r.SupplyOk && !r.ExtractOk ? "Supply and extract short" : !r.SupplyOk ? "Supply short" : "Extract short";

    public ScheduleGrid Grid(IQueryContext q)
    {
        var (rooms, groups) = VentilationCalc.RoomAir(q);
        var rows = new List<IReadOnlyList<string>>();
        var keys = new List<string?>();
        foreach (var r in rooms)
        {
            if (r.NeedSupply <= 0 && r.NeedExtract <= 0 && r.Terminals.Count == 0) continue;
            rows.Add([r.Number is { } n ? $"{n} {r.Name}" : r.Name, r.Use == RoomSettings.Other ? "" : r.Use, r.Department ?? "", PlumbingModule.N(r.Area, "0.0"), PlumbingModule.N(r.Volume, "0.0"),
                PlumbingModule.N(r.People, "0.#"), PlumbingModule.N(r.NeedSupply, "0.#"), PlumbingModule.N(r.Supply, "0.#"), PlumbingModule.N(r.NeedExtract, "0.#"), PlumbingModule.N(r.Extract, "0.#"),
                PlumbingModule.N(r.Balance, "0.#"), Check(r)]);
            keys.Add(r.RoomId);
        }
        foreach (var g in groups)
        {
            rows.Add([g.Department, "", g.Department, "", "", "", PlumbingModule.N(g.NeedSupply, "0.#"), PlumbingModule.N(g.Supply, "0.#"), PlumbingModule.N(g.NeedExtract, "0.#"),
                PlumbingModule.N(g.Extract, "0.#"), PlumbingModule.N(g.Supply - g.Extract, "0.#"), g.Balanced ? "Balanced" : "Not balanced"]);
            keys.Add(null);
        }
        return new ScheduleGrid(Label, ["Room", "Use", "Department", "Area (m²)", "Volume (m³)", "People", "Supply needed (L/s)", "Supply (L/s)", "Extract needed (L/s)", "Extract (L/s)", "Balance (L/s)", "Check"], rows, keys);
    }
}
