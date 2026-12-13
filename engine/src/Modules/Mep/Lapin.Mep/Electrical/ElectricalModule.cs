using System.Globalization;
using System.Text.Json.Nodes;
using Lapin.Model;
using Lapin.Platform;

namespace Lapin.Mep;

/// <summary>
/// The electrical calculation's commands, queries, schedule and IFC (decisions 3258–3260): the user's settings per system, a circuit's
/// data on its home run, a board's own diversity and phases; <c>mep.electrical</c>, <c>mep.electricalOf</c>, <c>mep.electricalSettings</c>;
/// the schedule <c>mep-circuits</c>; property sets of Lapin's own and each circuit as an IfcDistributionCircuit.
/// </summary>
public static class ElectricalModule
{
    static Entity ElectricalSystem(IModelView m, string? id)
    {
        var s = Systems.Require(m, id);
        if (Systems.Service(s) != Services.Electrical) throw new CommandException($"„{s.Name}” is not an electrical system.");
        return s;
    }

    public static void Register(IModuleRegistry r)
    {
        // {systemId?} → every electrical system's boards, circuits, runs and loads, and the loads no board reaches.
        r.Query("electrical", (q, a) =>
        {
            var m = q.Model;
            var systems = (string?)a["systemId"] is { } sid ? [ElectricalSystem(m, sid)] : Systems.All(m).Where(s => Systems.Service(s) == Services.Electrical).ToList();
            return new JsonArray([.. systems.Select(s => (JsonNode)ElectricalCalc.Json(ElectricalCalc.Of(m, s)))]);
        });
        // {id} → what the calculation says of one element (a board, a run, a box, a device), or null.
        r.Query("electricalOf", (q, a) => ElectricalCalc.OfElement(q.Model, (string?)a["id"] ?? ""));
        // {systemId} → the settings the system's calculation reads, Lapin's values beside them and the keys left at Lapin's (indicative).
        r.Query("electricalSettings", (q, a) =>
        {
            var s = ElectricalSystem(q.Model, (string?)a["systemId"]);
            return new JsonObject
            {
                ["values"] = ElectricalSettings.Of(s).ToJson(), ["defaults"] = ElectricalSettings.Default.ToJson(),
                ["indicative"] = new JsonArray([.. ElectricalSettings.Indicative(s).Select(k => (JsonNode)k)]),
            };
        });
        // {systemId, settings: {key: value | null}} : the user's own values over Lapin's (null: back to Lapin's), checked; one step.
        r.Command("setElectricalSettings", "Electrical calculation settings", (ctx, a) =>
        {
            var s = ElectricalSystem(ctx.Model, (string?)a["systemId"]);
            var own = (s.Attrs[ElectricalSettings.Key] as JsonObject)?.DeepClone() as JsonObject ?? new JsonObject();
            if (a["settings"] is not JsonObject given) throw new CommandException("Which settings? (settings: {key: value})");
            ElectricalSettings.Default.With(given, strict: true);
            var known = ElectricalSettings.Default.ToJson();
            foreach (var (k, v) in given)
            {
                if (!known.ContainsKey(k)) throw new CommandException($"„{k}” is not an electrical setting: {string.Join(", ", known.Select(x => x.Key))}.");
                if (v == null) own.Remove(k); else own[k] = v.DeepClone();
            }
            var attrs = s.CloneAttrs();
            if (own.Count == 0) attrs.Remove(ElectricalSettings.Key); else attrs[ElectricalSettings.Key] = own;
            ctx.Replace(s.With(attrs: attrs));
            return null;
        });
        // {runId, circuit?, use?, phases?, cosPhi?, demandFactor?, section?, conductor?, dropLimit?, method?, grouped?, ambient?, protection?, rated?, curve?, breaking?, residual?}:
        // a circuit's data on its home run (null: the system's again; protection: mcb, rcbo or fuse, rated In A, curve B C D K Z gG aM, breaking kA, residual mA);
        // a run's own section, conductor, method, grouping and ambient.
        r.Command("setCircuit", "Circuit data", (ctx, a) =>
        {
            var run = ctx.Model.Get((string?)a["runId"] ?? "") is { } x && Runs.IsRun(x) ? x : throw new CommandException("Which run? (runId)");
            if (Runs.SystemOf(ctx.Model, run) is not { } sys || Systems.Service(sys) != Services.Electrical) throw new CommandException("Only an electrical run has circuit data.");
            var attrs = run.CloneAttrs();
            void Set(string key, Func<JsonNode, JsonNode?> check)
            {
                if (!a.ContainsKey(key)) return;
                if (a[key] is not { } v) { attrs.Remove(key); return; }
                attrs[key] = check(v);
            }
            JsonNode Num(JsonNode v, double min, double max, string what) => Json.Number(v) is { } d && d >= min && d <= max ? d : throw new CommandException($"{what} is between {min} and {max}.");
            Set("circuit", v => (string?)v is { } t ? t.Trim() : throw new CommandException("A circuit's name is a text."));
            Set("use", v => (string?)v is { } u && ElectricalCalc.Uses.Contains(u) ? u : throw new CommandException("A circuit's use is lighting, power or other."));
            Set("phases", v => Json.Number(v) is 1 or 3 ? Json.Number(v) : throw new CommandException("A circuit is single phase (1) or three phase (3)."));
            Set("cosPhi", v => Num(v, 0.1, 1, "cos φ"));
            Set("demandFactor", v => Num(v, 0.01, 1, "The demand factor"));
            Set("section", v => Num(v, 0.5, 400, "The cross-section (mm²)"));
            Set("conductor", v => (string?)v is { } c && ElectricalCalc.Conductors.Contains(c) ? c : throw new CommandException("A conductor is copper or aluminium."));
            Set("dropLimit", v => Num(v, 0.1, 20, "The voltage drop limit (%)"));
            var settings = ElectricalSettings.Of(sys);
            Set("method", v => (string?)v is { } mt && settings.Methods.Any(x => x.Name == mt) ? mt
                : throw new CommandException($"An installation method of the system: {string.Join(", ", settings.Methods.Select(x => x.Name))}."));
            Set("grouped", v => Json.Number(v) is { } g && g >= 1 && g <= 100 && g == Math.Floor(g) ? g : throw new CommandException("The circuits laid together are a whole number from 1 to 100."));
            Set("ambient", v => Num(v, -40, 90, "The ambient temperature (°C)"));
            Set("protection", v => (string?)v is { } k && Protection.Kinds.Contains(k) ? k : throw new CommandException("A protective device is mcb, rcbo or fuse."));
            Set("rated", v => Num(v, 0.1, 5000, "The rated current In (A)"));
            Set("curve", v => (string?)v is { } c && Protection.Curves.Contains(c) ? c : throw new CommandException($"A curve or class is one of {string.Join(", ", Protection.Curves)}."));
            Set("breaking", v => Num(v, 0.1, 200, "The breaking capacity (kA)"));
            Set("residual", v => Num(v, 1, 3000, "The residual current (mA)"));
            ctx.Replace(run.With(attrs: attrs));
            return null;
        });
        // {id, diversity?, phases?, rating?, faultCurrent?}: a board's own diversity factor and phases (null: by its circuits' number, single phase), its rated current
        // (A; null: none, no check), its prospective fault current (kA; null: none, the devices' breaking capacity not checked).
        r.Command("setBoard", "Board data", (ctx, a) =>
        {
            var board = ctx.Model.Get((string?)a["id"] ?? "") is { } x && ElectricalCalc.IsBoard(x) ? x : throw new CommandException("Which board? (id)");
            var attrs = board.CloneAttrs();
            if (a.ContainsKey("diversity"))
            {
                if (a["diversity"] == null) attrs.Remove("diversity");
                else attrs["diversity"] = Json.Number(a["diversity"]) is { } d && d > 0 && d <= 1 ? d : throw new CommandException("A diversity factor is over 0 and at most 1.");
            }
            if (a.ContainsKey("phases"))
            {
                if (a["phases"] == null) attrs.Remove("phases");
                else attrs["phases"] = Json.Number(a["phases"]) is 1 or 3 ? Json.Number(a["phases"]) : throw new CommandException("A board is single phase (1) or three phase (3).");
            }
            if (a.ContainsKey("rating"))
            {
                if (a["rating"] == null) attrs.Remove("rating");
                else attrs["rating"] = Json.Number(a["rating"]) is { } d && d > 0 && d <= 5000 ? d : throw new CommandException("A board's rated current is over 0 and at most 5000 A.");
            }
            if (a.ContainsKey("faultCurrent"))
            {
                if (a["faultCurrent"] == null) attrs.Remove("faultCurrent");
                else attrs["faultCurrent"] = Json.Number(a["faultCurrent"]) is { } d && d > 0 && d <= 200 ? d : throw new CommandException("A board's prospective fault current is over 0 and at most 200 kA.");
            }
            ctx.Replace(board.With(attrs: attrs));
            return null;
        });
        r.Service<IScheduleSource>(new CircuitSchedule());
        r.Service<IIfcElementSets>(new ElectricalSets());
    }

    /// <summary>Each circuit as an IfcDistributionCircuit (ELECTRICAL, or LIGHTING), its runs and loads its members, its GlobalId from its home run.</summary>
    public static IEnumerable<IfcSystemGroup> Circuits(IModelView m) =>
        ElectricalCalc.All(m).SelectMany(s => s.Boards).SelectMany(b => b.Circuits.Select(c => new IfcSystemGroup(c.Id + "/circuit", $"{b.Name} {c.Name}",
            c.Use == ElectricalCalc.Lighting ? "LIGHTING" : "ELECTRICAL", [.. c.Runs.Select(x => x.RunId), .. c.Loads, .. c.Device != null ? [DeviceId(c)] : Array.Empty<string>()], "IFCDISTRIBUTIONCIRCUIT")));

    /// <summary>The id a circuit's protective device is written under in IFC (its GlobalId derived from it, so it stays as the home run stays).</summary>
    public static string DeviceId(CircuitResult c) => c.Id + "/device";

    /// <summary>
    /// Each circuit's protective device as an IfcProtectiveDevice in its board (E3, decision 3372): CIRCUITBREAKER, RESIDUALCURRENTCIRCUITBREAKER
    /// or FUSEDISCONNECTOR, the board aggregating it, with its data and its coordination in Lapin's own set.
    /// </summary>
    public static IEnumerable<IfcNestedElement> Devices(IModelView m) =>
        ElectricalCalc.All(m).SelectMany(s => s.Boards).SelectMany(b => b.Circuits.Where(c => c.Device != null).Select(c => new IfcNestedElement(DeviceId(c), b.Id, "IFCPROTECTIVEDEVICE",
            c.Device!.IfcType, $"{c.Name} {DeviceLabel(c.Device)}".Trim(), [ProtectiveSet(c, c.Device)])));

    /// <summary>A device as the rows name it: "C16", "B10 30 mA", "gG 20 A", "MCB" when no rating is given.</summary>
    public static string DeviceLabel(Protection d)
    {
        var amps = d.Rated is { } r ? r.ToString("0.##", CultureInfo.InvariantCulture) : "";
        var main = d.Kind == Protection.Fuse ? $"{d.Curve ?? "fuse"} {(amps.Length > 0 ? amps + " A" : "")}".Trim()
            : d.Curve is { } c && amps.Length > 0 ? c + amps : amps.Length > 0 ? amps + " A" : d.Kind.ToUpperInvariant();
        return d.Residual is { } mA ? $"{main} {mA.ToString("0.##", CultureInfo.InvariantCulture)} mA" : main;
    }

    static IfcStandardSet ProtectiveSet(CircuitResult c, Protection d) => new("Lapin_ProtectiveDevice",
    [
        new("DeviceKind", "IFCLABEL", d.Kind.ToUpperInvariant()), new("Circuit", "IFCLABEL", c.Name),
        .. d.Rated is { } r ? new IfcStandardProperty[] { new("RatedCurrent", "IFCELECTRICCURRENTMEASURE", r) } : [],
        .. d.Curve is { } cv ? new IfcStandardProperty[] { new("Curve", "IFCLABEL", cv) } : [],
        .. d.Breaking is { } b ? new IfcStandardProperty[] { new("BreakingCapacity", "IFCELECTRICCURRENTMEASURE", b * 1000) } : [],
        .. d.Residual is { } mA ? new IfcStandardProperty[] { new("ResidualCurrent", "IFCELECTRICCURRENTMEASURE", mA / 1000) } : [],
        new("DesignCurrent", "IFCELECTRICCURRENTMEASURE", d.Ib),
        .. d.Iz is { } iz ? new IfcStandardProperty[] { new("CurrentCarryingCapacity", "IFCELECTRICCURRENTMEASURE", iz) } : [],
        new("Coordinated", "IFCBOOLEAN", d.Ok),
    ]);
}

/// <summary>The electrical calculation's results as property sets of Lapin's own on the boards, runs and boxes (never Pset_).</summary>
sealed class ElectricalSets : IIfcElementSets
{
    public IEnumerable<IfcStandardSet> Sets(IModelView m, Entity e)
    {
        if (!Nodes.IsNode(e) && !Runs.IsRun(e)) yield break;
        if (m.Get(e.Str("systemId") ?? "") is not { Class: Systems.Class } system || Systems.Service(system) != Services.Electrical) yield break;
        if (Frames.IsFrame(e))
            yield return new IfcStandardSet("Lapin_ElectricalFrame", [new("Modules", "IFCCOUNTMEASURE", (double)Frames.Modules(m, e)), new("ModulesUsed", "IFCCOUNTMEASURE", (double)Frames.Used(m, e)),
                new("ConnectedLoad", "IFCPOWERMEASURE", ElectricalCalc.Load(m, e))]);
        var r = ElectricalCalc.Of(m, system);
        foreach (var b in r.Boards)
        {
            if (b.Id == e.Id)
                yield return new IfcStandardSet("Lapin_ElectricalBoard", [new("Circuits", "IFCCOUNTMEASURE", (double)b.Circuits.Count), new("ConnectedLoad", "IFCPOWERMEASURE", b.Connected),
                    new("DiversityFactor", "IFCPOSITIVERATIOMEASURE", b.Diversity), new("DemandLoad", "IFCPOWERMEASURE", b.Demand), new("Current", "IFCELECTRICCURRENTMEASURE", b.Current),
                    new("Phases", "IFCCOUNTMEASURE", (double)b.Phases), .. b.Rating is { } rating ? new IfcStandardProperty[] { new("RatedCurrent", "IFCELECTRICCURRENTMEASURE", rating), new("WithinRating", "IFCBOOLEAN", !b.Overloaded) } : [],
                    .. b.FaultCurrent is { } ik ? new IfcStandardProperty[] { new("ProspectiveFaultCurrent", "IFCELECTRICCURRENTMEASURE", ik * 1000) } : []]);
            foreach (var c in b.Circuits)
            {
                if (c.Runs.FirstOrDefault(x => x.RunId == e.Id) is { } run)
                    yield return new IfcStandardSet("Lapin_ElectricalRun", [new("Circuit", "IFCLABEL", c.Name), new("Current", "IFCELECTRICCURRENTMEASURE", run.Current),
                        new("CrossSection", "IFCAREAMEASURE", run.Section / 1e6, "Conductor cross-section"), new("Conductor", "IFCLABEL", run.Conductor),
                        new("Length", "IFCLENGTHMEASURE", run.Length), new("VoltageDrop", "IFCELECTRICVOLTAGEMEASURE", run.Drop), new("VoltageDropAtEnd", "IFCELECTRICVOLTAGEMEASURE", run.DropAtEnd),
                        .. run.Capacity is { } cap ? new IfcStandardProperty[] { new("CurrentCapacity", "IFCELECTRICCURRENTMEASURE", cap), new("WithinCapacity", "IFCBOOLEAN", run.CableOk) } : []]);
                if (c.Id == e.Id)
                    yield return new IfcStandardSet("Lapin_ElectricalCircuit", [new("Name", "IFCLABEL", c.Name), new("Board", "IFCLABEL", b.Name), new("Use", "IFCLABEL", c.Use),
                        new("Phases", "IFCCOUNTMEASURE", (double)c.Phases), new("PowerFactor", "IFCPOSITIVERATIOMEASURE", c.CosPhi), new("DemandFactor", "IFCPOSITIVERATIOMEASURE", c.DemandFactor),
                        new("ConnectedLoad", "IFCPOWERMEASURE", c.Connected), new("DemandLoad", "IFCPOWERMEASURE", c.Demand), new("Current", "IFCELECTRICCURRENTMEASURE", c.Current),
                        new("VoltageDropPercent", "IFCPOSITIVERATIOMEASURE", c.DropPercent), new("VoltageDropLimitPercent", "IFCPOSITIVERATIOMEASURE", c.Limit),
                        new("WithinLimit", "IFCBOOLEAN", c.Ok), new("CableWithinCapacity", "IFCBOOLEAN", c.CableOk),
                        .. c.Laid is { } laid ? new IfcStandardProperty[] { new("InstallationMethod", "IFCLABEL", laid.Method), new("GroupedCircuits", "IFCCOUNTMEASURE", (double)laid.Grouped),
                            new("AmbientTemperatureCelsius", "IFCREAL", laid.Ambient), new("CorrectionFactor", "IFCREAL", laid.Factor) } : [],
                        .. c.Iz is { } iz ? new IfcStandardProperty[] { new("CurrentCarryingCapacity", "IFCELECTRICCURRENTMEASURE", iz) } : [],
                        .. c.Device is { } dev ? new IfcStandardProperty[] { new("ProtectiveDevice", "IFCLABEL", ElectricalModule.DeviceLabel(dev)), new("ProtectionCoordinated", "IFCBOOLEAN", dev.Ok) } : []]);
            }
        }
    }
}

/// <summary>Electrical circuits (<c>mep-circuits</c>, decision 3260): a row per circuit under its board, the board's totals after them.</summary>
public sealed class CircuitSchedule : IScheduleSource
{
    /// <summary>A circuit's check: OK, its drop over its limit, its cable over its current, or both.</summary>
    public static string Check(bool dropOk, bool cableOk) => (dropOk, cableOk) switch { (true, true) => "OK", (false, true) => "ΔU over", (true, false) => "Cable over", _ => "ΔU and cable over" };

    public string Kind => "mep-circuits";
    public string Label => "Electrical circuits";

    public ScheduleGrid Grid(IQueryContext q)
    {
        var m = q.Model;
        string N(double v, string f = "0.##") => v.ToString(f, CultureInfo.InvariantCulture);
        var rows = new List<IReadOnlyList<string>>();
        foreach (var s in ElectricalCalc.All(m))
            foreach (var b in s.Boards)
            {
                foreach (var c in b.Circuits)
                    rows.Add([b.Name, c.Name, c.Use, $"{c.Phases}", $"{c.Loads.Count}", N(c.Connected, "0"), N(c.DemandFactor), N(c.Demand, "0"), N(c.Current, "0.0"),
                        $"{N(c.Section)} {(c.Conductor == "aluminium" ? "Al" : "Cu")}", c.Capacity is { } cap ? N(cap, "0.#") : "", c.Suggested is { } sug ? N(sug) : "",
                        N(c.Length, "0.0"), N(c.DropPercent, "0.00"), N(c.Limit), Check(c.Ok, c.CableOk),
                        c.Laid?.Method ?? "", c.Laid is { } l ? N(l.Factor, "0.###") : "", c.Iz is { } iz ? N(iz, "0.#") : "",
                        c.Device is { } d ? DeviceLabelOf(d) : "", c.SuggestedRating is { } sr ? N(sr) : "", c.Device is { } dv ? ProtectionCheck(dv) : ""]);
                rows.Add([b.Name, "Total", "", $"{b.Phases}", $"{b.Circuits.Count}", N(b.Connected, "0"), N(b.Diversity), N(b.Demand, "0"), N(b.Current, "0.0"), "",
                    b.Rating is { } rating ? N(rating, "0.#") : "", "", "", "", "", b.Rating == null ? "" : b.Overloaded ? "Over rating" : "OK",
                    "", "", "", b.FaultCurrent is { } ik ? $"{N(ik)} kA" : "", "", ""]);
            }
        return new ScheduleGrid(Label, ["Board", "Circuit", "Use", "Phases", "Loads", "Connected (W)", "Demand factor", "Demand (W)", "Current (A)", "Section (mm²)",
            "Capacity (A)", "Suggested (mm²)", "Length (m)", "ΔU (%)", "Limit (%)", "Check", "Method", "Correction", "Iz (A)", "Device", "Suggested In (A)", "Ib ≤ In ≤ Iz"], rows);
    }

    static string DeviceLabelOf(Protection d) => ElectricalModule.DeviceLabel(d);

    /// <summary>A device's coordination as the schedule says it: OK, or the first condition it fails; "No In" without a rated current.</summary>
    public static string ProtectionCheck(Protection d) =>
        d.Rated == null ? "No In" : !d.IbOk ? "Ib over In" : !d.IzOk ? "In over Iz" : !d.I2Ok ? "I2 over limit" : d.BreakingOk == false ? "Breaking capacity low" : "OK";
}
