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
        // catalogue description: Every electrical system's boards, circuits, runs and loads, and the loads no board reaches: {systemId?}. Nothing changes (the interface asks per element: mep.electricalOf).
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
        // Circuit records: create, delete, assign, data (decisions 3696–3700).
        Lapin.Mep.Circuits.Register(r);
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

    /// <summary>
    /// Each circuit as an IfcDistributionCircuit (ELECTRICAL, or LIGHTING), its runs and loads its members, its system aggregating it
    /// (decision 3700): a record under its own id (its GlobalId) with <c>Lapin_ElectricalCircuit</c> on it, a derived circuit with its
    /// GlobalId from its home run (its set on the home run, as before).
    /// </summary>
    public static IEnumerable<IfcSystemGroup> Circuits(IModelView m) =>
        ElectricalCalc.Network(m).Each().Select(x => new IfcSystemGroup(x.Circuit.Record ? x.Circuit.Id : x.Circuit.Id + "/circuit",
            x.Board is { } b ? $"{b.Name} {x.Circuit.Name}" : x.Circuit.Name, x.Circuit.Use == ElectricalCalc.Lighting ? "LIGHTING" : "ELECTRICAL",
            [.. x.Circuit.Runs.Select(r => r.RunId), .. x.Circuit.Loads, .. x.Circuit.Device != null && x.Board != null ? [DeviceId(x.Circuit)] : Array.Empty<string>()], "IFCDISTRIBUTIONCIRCUIT")
        {
            Parent = x.Circuit.SystemId,
            Sets = x.Circuit.Record ? [ElectricalSets.CircuitSet(x.Circuit, x.Board?.Name ?? "")] : [],
        });

    /// <summary>The id a circuit's protective device is written under in IFC (its GlobalId derived from it, so it stays as the circuit stays).</summary>
    public static string DeviceId(CircuitResult c) => c.DeviceKey;

    /// <summary>
    /// Each circuit's protective device as an IfcProtectiveDevice in its board (E3, decision 3372): CIRCUITBREAKER, RESIDUALCURRENTCIRCUITBREAKER
    /// or FUSEDISCONNECTOR, the board aggregating it, with its data and its coordination in Lapin's own set.
    /// </summary>
    public static IEnumerable<IfcNestedElement> Devices(IModelView m) =>
        ElectricalCalc.Network(m).Each().Where(x => x.Circuit.Device != null && x.Board != null).Select(x => new IfcNestedElement(DeviceId(x.Circuit), x.Board!.Id, "IFCPROTECTIVEDEVICE",
            x.Circuit.Device!.IfcType, $"{x.Circuit.Name} {DeviceLabel(x.Circuit.Device)}".Trim(), [ProtectiveSet(x.Circuit, x.Circuit.Device)]));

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
    /// <summary>A circuit's results and data (on a derived circuit's home run, on a record's IfcDistributionCircuit).</summary>
    public static IfcStandardSet CircuitSet(CircuitResult c, string board) => new("Lapin_ElectricalCircuit", [new("Name", "IFCLABEL", c.Name), new("Board", "IFCLABEL", board), new("Use", "IFCLABEL", c.Use),
        new("Phases", "IFCCOUNTMEASURE", (double)c.Phases), new("NominalVoltage", "IFCELECTRICVOLTAGEMEASURE", c.Voltage), new("PowerFactor", "IFCPOSITIVERATIOMEASURE", c.CosPhi), new("DemandFactor", "IFCPOSITIVERATIOMEASURE", c.DemandFactor),
        new("ConnectedLoad", "IFCPOWERMEASURE", c.Connected), new("DemandLoad", "IFCPOWERMEASURE", c.Demand), new("Current", "IFCELECTRICCURRENTMEASURE", c.Current),
        new("CableLength", "IFCLENGTHMEASURE", c.Length), new("CrossSection", "IFCAREAMEASURE", c.Section / 1e6, "Conductor cross-section"), new("Conductor", "IFCLABEL", c.Conductor),
        new("VoltageDropPercent", "IFCPOSITIVERATIOMEASURE", c.DropPercent), new("VoltageDropLimitPercent", "IFCPOSITIVERATIOMEASURE", c.Limit),
        new("WithinLimit", "IFCBOOLEAN", c.Ok), new("CableWithinCapacity", "IFCBOOLEAN", c.CableOk),
        .. c.Laid is { } laid ? new IfcStandardProperty[] { new("InstallationMethod", "IFCLABEL", laid.Method), new("GroupedCircuits", "IFCCOUNTMEASURE", (double)laid.Grouped),
            new("AmbientTemperatureCelsius", "IFCREAL", laid.Ambient), new("CorrectionFactor", "IFCREAL", laid.Factor) } : [],
        .. c.Iz is { } iz ? new IfcStandardProperty[] { new("CurrentCarryingCapacity", "IFCELECTRICCURRENTMEASURE", iz) } : [],
        .. c.Device is { } dev ? new IfcStandardProperty[] { new("ProtectiveDevice", "IFCLABEL", ElectricalModule.DeviceLabel(dev)), new("ProtectionCoordinated", "IFCBOOLEAN", dev.Ok) } : []]);

    public IEnumerable<IfcStandardSet> Sets(IModelView m, Entity e)
    {
        if (!Nodes.IsNode(e) && !Runs.IsRun(e)) yield break;
        if (m.Get(e.Str("systemId") ?? "") is not { Class: Systems.Class } system || Systems.Service(system) != Services.Electrical) yield break;
        if (Frames.IsFrame(e))
            yield return new IfcStandardSet("Lapin_ElectricalFrame", [new("Modules", "IFCCOUNTMEASURE", (double)Frames.Modules(m, e)), new("ModulesUsed", "IFCCOUNTMEASURE", (double)Frames.Used(m, e)),
                new("ConnectedLoad", "IFCPOWERMEASURE", ElectricalCalc.Load(m, e))]);
        var each = ElectricalCalc.Network(m).Each().ToList();
        foreach (var (s, b) in ElectricalCalc.Network(m).Systems.SelectMany(s => s.Boards.Select(b => (s, b))))
            if (b.Id == e.Id)
                yield return new IfcStandardSet("Lapin_ElectricalBoard", [new("Circuits", "IFCCOUNTMEASURE", (double)b.Circuits.Count), new("ConnectedLoad", "IFCPOWERMEASURE", b.Connected),
                    new("DiversityFactor", "IFCPOSITIVERATIOMEASURE", b.Diversity), new("DemandLoad", "IFCPOWERMEASURE", b.Demand), new("Current", "IFCELECTRICCURRENTMEASURE", b.Current),
                    new("Phases", "IFCCOUNTMEASURE", (double)b.Phases), .. b.Rating is { } rating ? new IfcStandardProperty[] { new("RatedCurrent", "IFCELECTRICCURRENTMEASURE", rating), new("WithinRating", "IFCBOOLEAN", !b.Overloaded) } : [],
                    .. b.FaultCurrent is { } ik ? new IfcStandardProperty[] { new("ProspectiveFaultCurrent", "IFCELECTRICCURRENTMEASURE", ik * 1000) } : []]);
        var on = each.Where(x => x.Circuit.Runs.Any(r => r.RunId == e.Id)).ToList();
        if (on.Count == 1 && on[0].Circuit.Runs.First(x => x.RunId == e.Id) is var run)
            yield return new IfcStandardSet("Lapin_ElectricalRun", [new("Circuit", "IFCLABEL", on[0].Circuit.Name), new("Current", "IFCELECTRICCURRENTMEASURE", run.Current),
                new("CrossSection", "IFCAREAMEASURE", run.Section / 1e6, "Conductor cross-section"), new("Conductor", "IFCLABEL", run.Conductor),
                new("Length", "IFCLENGTHMEASURE", run.Length), new("VoltageDrop", "IFCELECTRICVOLTAGEMEASURE", run.Drop), new("VoltageDropAtEnd", "IFCELECTRICVOLTAGEMEASURE", run.DropAtEnd),
                .. run.Capacity is { } cap ? new IfcStandardProperty[] { new("CurrentCapacity", "IFCELECTRICCURRENTMEASURE", cap), new("WithinCapacity", "IFCBOOLEAN", run.CableOk) } : []]);
        // A run of several circuits (decision 3700): their names and number, its length; each circuit's own values on its IfcDistributionCircuit.
        else if (on.Count > 1)
            yield return new IfcStandardSet("Lapin_ElectricalRun", [new("Circuit", "IFCLABEL", string.Join(", ", on.Select(x => x.Circuit.Name))),
                new("CircuitCount", "IFCCOUNTMEASURE", (double)on.Count), new("Length", "IFCLENGTHMEASURE", on[0].Circuit.Runs.First(x => x.RunId == e.Id).Length)]);
        if (on.FirstOrDefault(x => !x.Circuit.Record && x.Circuit.Id == e.Id) is { Circuit: { } home } h)
            yield return CircuitSet(home, h.Board?.Name ?? "");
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
        string SystemName(string? id) => id != null && m.Get(id) is { } sys ? sys.Name : "";
        var rows = new List<IReadOnlyList<string>>();
        List<string> Row(string board, CircuitResult c) =>
        [
            board, c.Name, c.Use, $"{c.Phases}", $"{c.Loads.Count}", N(c.Connected, "0"), N(c.DemandFactor), N(c.Demand, "0"), N(c.Current, "0.0"),
            $"{N(c.Section)} {(c.Conductor == "aluminium" ? "Al" : "Cu")}", c.Capacity is { } cap ? N(cap, "0.#") : "", c.Suggested is { } sug ? N(sug) : "",
            N(c.Length, "0.0"), N(c.DropPercent, "0.00"), N(c.Limit), Check(c.Ok, c.CableOk),
            c.Laid?.Method ?? "", c.Laid is { } l ? N(l.Factor, "0.###") : "", c.Iz is { } iz ? N(iz, "0.#") : "",
            c.Device is { } d ? DeviceLabelOf(d) : "", c.SuggestedRating is { } sr ? N(sr) : "", c.Device is { } dv ? ProtectionCheck(dv) : "",
            SystemName(c.SystemId), $"{c.Runs.Count}", N(c.Voltage, "0"),
        ];
        foreach (var s in ElectricalCalc.All(m))
        {
            foreach (var b in s.Boards)
            {
                foreach (var c in b.Circuits) rows.Add(Row(b.Name, c));
                rows.Add([b.Name, "Total", "", $"{b.Phases}", $"{b.Circuits.Count}", N(b.Connected, "0"), N(b.Diversity), N(b.Demand, "0"), N(b.Current, "0.0"), "",
                    b.Rating is { } rating ? N(rating, "0.#") : "", "", "", "", "", b.Rating == null ? "" : b.Overloaded ? "Over rating" : "OK",
                    "", "", "", b.FaultCurrent is { } ik ? $"{N(ik)} kA" : "", "", "", s.Name, "", ""]);
            }
            // A system's circuits that leave no board (decision 3696): their own rows, no board.
            foreach (var c in s.Loose) rows.Add(Row("", c));
        }
        return new ScheduleGrid(Label, ["Board", "Circuit", "Use", "Phases", "Loads", "Connected (W)", "Demand factor", "Demand (W)", "Current (A)", "Section (mm²)",
            "Capacity (A)", "Suggested (mm²)", "Length (m)", "ΔU (%)", "Limit (%)", "Check", "Method", "Correction", "Iz (A)", "Device", "Suggested In (A)", "Ib ≤ In ≤ Iz",
            "System", "Runs", "Voltage (V)"], rows);
    }

    static string DeviceLabelOf(Protection d) => ElectricalModule.DeviceLabel(d);

    /// <summary>A device's coordination as the schedule says it: OK, or the first condition it fails; "No In" without a rated current.</summary>
    public static string ProtectionCheck(Protection d) =>
        d.Rated == null ? "No In" : !d.IbOk ? "Ib over In" : !d.IzOk ? "In over Iz" : !d.I2Ok ? "I2 over limit" : d.BreakingOk == false ? "Breaking capacity low" : "OK";
}
