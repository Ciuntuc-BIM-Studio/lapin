using System.Globalization;
using System.Text.Json.Nodes;
using Lapin.Model;
using Lapin.Platform;

namespace Lapin.Mep;

/// <summary>
/// The plumbing calculation's commands, queries, schedules and IFC (decisions 3374–3378): the user's settings per water or drainage
/// system, a fixture's own units and least pressure; <c>mep.plumbing</c>, <c>mep.plumbingOf</c>, <c>mep.plumbingSettings</c>; the
/// schedules <c>mep-water</c> and <c>mep-drainage</c>; property sets of Lapin's own on the runs, fixtures and stacks.
/// </summary>
public static class PlumbingModule
{
    static Entity PlumbingSystem(IModelView m, string? id)
    {
        var s = Systems.Require(m, id);
        if (!PlumbingSettings.Serves(Systems.Service(s))) throw new CommandException($"„{s.Name}” is not a water or drainage system.");
        return s;
    }

    public static void Register(IModuleRegistry r)
    {
        // {systemId?} → every water (cold, hot) and drainage system's result.
        // catalogue description: Every water (cold, hot) and drainage system's result: {systemId?}. Nothing changes.
        r.Query("plumbing", (q, a) =>
        {
            var m = q.Model;
            var systems = (string?)a["systemId"] is { } sid ? [PlumbingSystem(m, sid)] : Systems.All(m).Where(s => PlumbingSettings.Serves(Systems.Service(s))).ToList();
            return new JsonArray([.. systems.Select(s => (JsonNode)(Systems.Service(s) == Services.Drainage ? PlumbingCalc.Json(PlumbingCalc.Drainage(m, s)) : PlumbingCalc.Json(PlumbingCalc.Water(m, s))))]);
        });
        // {id} → what the calculation says of a run, a fixture or a stack; null when nothing.
        r.Query("plumbingOf", (q, a) => PlumbingCalc.OfElement(q.Model, (string?)a["id"] ?? ""));
        // {systemId} → the settings its calculation reads, Lapin's beside them, the keys left at Lapin's (indicative).
        r.Query("plumbingSettings", (q, a) =>
        {
            var s = PlumbingSystem(q.Model, (string?)a["systemId"]);
            return new JsonObject
            {
                ["service"] = Systems.Service(s), ["values"] = PlumbingSettings.Of(s).ToJson(), ["defaults"] = PlumbingSettings.Default(Systems.Service(s)).ToJson(),
                ["indicative"] = new JsonArray([.. PlumbingSettings.Indicative(s).Select(k => (JsonNode)k)]),
            };
        });
        // {systemId, settings: {key: value | null}}: the user's own values over Lapin's (null: back to Lapin's), checked; one step.
        r.Command("setPlumbingSettings", "Plumbing calculation settings", (ctx, a) =>
        {
            var s = PlumbingSystem(ctx.Model, (string?)a["systemId"]);
            if (a["settings"] is not JsonObject given) throw new CommandException("Which settings? (settings: {key: value})");
            var lapins = PlumbingSettings.Default(Systems.Service(s));
            lapins.With(given, strict: true);
            var known = lapins.Keys.ToHashSet();
            var own = (s.Attrs[PlumbingSettings.Key] as JsonObject)?.DeepClone() as JsonObject ?? new JsonObject();
            foreach (var (k, v) in given)
            {
                if (!known.Contains(k)) throw new CommandException($"„{k}” is not a setting of this system: {string.Join(", ", known)}.");
                if (v == null) own.Remove(k); else own[k] = v.DeepClone();
            }
            var attrs = s.CloneAttrs();
            if (own.Count == 0) attrs.Remove(PlumbingSettings.Key); else attrs[PlumbingSettings.Key] = own;
            ctx.Replace(s.With(attrs: attrs));
            return null;
        });
        // {id, loadingUnits?, dischargeUnits?, minPressure?}: a fixture's own loading units (water), discharge units (L/s, drainage), least pressure (kPa); null: Lapin's way again.
        r.Command("setFixture", "Fixture data", (ctx, a) =>
        {
            var n = ctx.Model.Get((string?)a["id"] ?? "") is { } x && Nodes.IsNode(x) ? x : throw new CommandException("Which fixture? (id)");
            var attrs = n.CloneAttrs();
            void Set(string key, double min, double max, string what)
            {
                if (!a.ContainsKey(key)) return;
                if (a[key] == null) { attrs.Remove(key); return; }
                attrs[key] = Json.Number(a[key]) is { } d && d >= min && d <= max ? d : throw new CommandException($"{what} is between {min} and {max}.");
            }
            Set("loadingUnits", 0.01, 1000, "The loading units");
            Set("dischargeUnits", 0.01, 100, "The discharge units (L/s)");
            Set("minPressure", 0, 1000, "The least pressure (kPa)");
            ctx.Replace(n.With(attrs: attrs));
            return null;
        });
        r.Service<IScheduleSource>(new WaterSchedule());
        r.Service<IScheduleSource>(new DrainageSchedule());
        r.Service<IIfcElementSets>(new PlumbingSets());
    }

    internal static string N(double v, string f = "0.##") => v.ToString(f, CultureInfo.InvariantCulture);
    internal static string Mm(double metres) => N(metres * 1000, "0");
}

/// <summary>The plumbing results as property sets of Lapin's own (never Pset_): Lapin_WaterRun, Lapin_DrainageRun, Lapin_WaterFixture, Lapin_DrainageStack.</summary>
sealed class PlumbingSets : IIfcElementSets
{
    public IEnumerable<IfcStandardSet> Sets(IModelView m, Entity e)
    {
        if (Runs.IsRun(e))
        {
            if (Runs.SystemOf(m, e) is not { } sys || !PlumbingSettings.Serves(Systems.Service(sys))) yield break;
            if (Systems.Service(sys) == Services.Drainage)
            {
                if (PlumbingCalc.Drainage(m, sys).Runs.FirstOrDefault(r => r.RunId == e.Id) is { } d)
                    yield return new IfcStandardSet("Lapin_DrainageRun", [new("DischargeUnits", "IFCREAL", d.Units), new("WasteFlow", "IFCVOLUMETRICFLOWRATEMEASURE", d.Flow / 1000),
                        new("Slope", "IFCPOSITIVERATIOMEASURE", Math.Max(d.Slope, 1e-9)), new("MinimumSlope", "IFCPOSITIVERATIOMEASURE", Math.Max(d.MinSlope, 1e-9)),
                        new("Capacity", "IFCVOLUMETRICFLOWRATEMEASURE", d.Capacity / 1000), new("WithinCapacity", "IFCBOOLEAN", d.CapacityOk), new("SlopeSufficient", "IFCBOOLEAN", d.SlopeOk),
                        .. d.Suggested is { } sg ? new IfcStandardProperty[] { new("SuggestedSize", "IFCLENGTHMEASURE", sg) } : []]);
            }
            else if (PlumbingCalc.Water(m, sys).Runs.FirstOrDefault(r => r.RunId == e.Id) is { } w)
                yield return new IfcStandardSet("Lapin_WaterRun", [new("LoadingUnits", "IFCREAL", w.Units), new("DesignFlow", "IFCVOLUMETRICFLOWRATEMEASURE", w.Flow / 1000),
                    new("Velocity", "IFCLINEARVELOCITYMEASURE", w.Velocity), new("FrictionLoss", "IFCPRESSUREMEASURE", w.Friction * 1000), new("FittingsLoss", "IFCPRESSUREMEASURE", w.Fittings * 1000),
                    new("WithinVelocity", "IFCBOOLEAN", w.Ok), .. w.Suggested is { } sg ? new IfcStandardProperty[] { new("SuggestedSize", "IFCLENGTHMEASURE", sg) } : []]);
            yield break;
        }
        if (!Nodes.IsNode(e)) yield break;
        foreach (var w in PlumbingCalc.AllWater(m))
            if (w.Fixtures.FirstOrDefault(f => f.Id == e.Id) is { } f)
            {
                var hot = w.Service == Services.HotWater;
                yield return new IfcStandardSet(hot ? "Lapin_HotWaterFixture" : "Lapin_WaterFixture", [new("LoadingUnits", "IFCREAL", f.Units), new("Flow", "IFCVOLUMETRICFLOWRATEMEASURE", f.Flow / 1000),
                    new("PressureNeededAtSupply", "IFCPRESSUREMEASURE", f.Needed * 1000), new("Critical", "IFCBOOLEAN", w.Critical == e.Id)]);
            }
        foreach (var d in PlumbingCalc.AllDrainage(m))
            if (d.Stacks.FirstOrDefault(x => x.Id == e.Id) is { } st)
                yield return new IfcStandardSet("Lapin_DrainageStack", [new("DischargeUnits", "IFCREAL", st.Units), new("WasteFlow", "IFCVOLUMETRICFLOWRATEMEASURE", st.Flow / 1000),
                    new("Capacity", "IFCVOLUMETRICFLOWRATEMEASURE", st.Capacity / 1000), new("WithinCapacity", "IFCBOOLEAN", st.Ok), new("VentSize", "IFCLENGTHMEASURE", st.Vent)]);
    }
}

/// <summary>Water supply (<c>mep-water</c>, decision 3377): a row per run under its system, its supply's totals and pressure after them.</summary>
public sealed class WaterSchedule : IScheduleSource
{
    public string Kind => "mep-water";
    public string Label => "Water supply";

    public ScheduleGrid Grid(IQueryContext q)
    {
        var m = q.Model;
        var rows = new List<IReadOnlyList<string>>();
        foreach (var w in PlumbingCalc.AllWater(m))
        {
            foreach (var r in w.Runs.OrderByDescending(r => r.Flow))
                rows.Add([w.Name, m.Get(r.RunId)?.Name ?? r.RunId, PlumbingModule.N(r.Units, "0.#"), $"{r.Fixtures}", PlumbingModule.N(r.Flow, "0.00"), PlumbingModule.Mm(r.Size),
                    PlumbingModule.N(r.Velocity, "0.00"), PlumbingModule.N(r.Gradient, "0"), PlumbingModule.N(r.Length, "0.0"), PlumbingModule.N(r.Friction + r.Fittings, "0.0"),
                    r.Suggested is { } sg ? PlumbingModule.Mm(sg) : "", r.Ok ? "OK" : "Velocity over"]);
            rows.Add([w.Name, "Total", PlumbingModule.N(w.Units, "0.#"), $"{w.Fixtures.Count}", PlumbingModule.N(w.Flow, "0.00"), "", "", "", "",
                w.Needed is { } n ? PlumbingModule.N(n, "0") : "", w.Available is { } av ? PlumbingModule.N(av, "0") : "",
                w.PressureOk is null ? "" : w.PressureOk == true ? "OK" : "Pressure short"]);
        }
        return new ScheduleGrid(Label, ["System", "Run", "LU", "Fixtures", "Flow (L/s)", "Size (mm)", "Velocity (m/s)", "R (Pa/m)", "Length (m)", "Loss (kPa)", "Suggested (mm)", "Check"], rows);
    }
}

/// <summary>Drainage (<c>mep-drainage</c>, decision 3377): a row per run and per stack under its system.</summary>
public sealed class DrainageSchedule : IScheduleSource
{
    public string Kind => "mep-drainage";
    public string Label => "Drains and stacks";

    /// <summary>A drain run's check: OK, or what fails first.</summary>
    public static string Check(DrainRun r) => !r.SizeOk ? "Smaller than its waste" : !r.CapacityOk ? "Capacity over" : !r.SlopeOk ? "Slope under" : "OK";

    public ScheduleGrid Grid(IQueryContext q)
    {
        var m = q.Model;
        var rows = new List<IReadOnlyList<string>>();
        foreach (var d in PlumbingCalc.AllDrainage(m))
        {
            foreach (var r in d.Runs)
                rows.Add([d.Name, m.Get(r.RunId)?.Name ?? r.RunId, PlumbingModule.N(r.Units, "0.#"), $"{r.Fixtures}", PlumbingModule.N(r.Flow, "0.00"), PlumbingModule.Mm(r.Size),
                    PlumbingModule.N(r.Slope * 100, "0.##"), PlumbingModule.N(r.MinSlope * 100, "0.##"), PlumbingModule.N(r.Capacity, "0.00"), r.Suggested is { } sg ? PlumbingModule.Mm(sg) : "", Check(r)]);
            foreach (var st in d.Stacks)
                rows.Add([d.Name, $"{m.Get(st.Id)?.Name ?? st.Id} (stack)", PlumbingModule.N(st.Units, "0.#"), "", PlumbingModule.N(st.Flow, "0.00"), PlumbingModule.Mm(st.Size), "", $"vent {PlumbingModule.Mm(st.Vent)}",
                    PlumbingModule.N(st.Capacity, "0.00"), st.Suggested is { } sg ? PlumbingModule.Mm(sg) : "", st.Ok ? "OK" : "Capacity over"]);
        }
        return new ScheduleGrid(Label, ["System", "Run", "DU", "Fixtures", "Flow (L/s)", "Size (mm)", "Slope (%)", "Least slope (%)", "Capacity (L/s)", "Suggested (mm)", "Check"], rows);
    }
}
