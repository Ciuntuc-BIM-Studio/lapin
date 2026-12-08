using System.Globalization;
using System.Text.Json.Nodes;
using Lapin.Geometry;
using Lapin.Model;
using Lapin.Platform;

namespace Lapin.Architecture;

/// <summary>
/// Escape routes, stage E1 (docs/plan-escape-routes.md; decisions 1672, 1870–1876; forum topic 410): what the model says of
/// them and what is worked out from it on every ask, never stored.
/// <list type="bullet">
/// <item>On a door, <c>egressExit</c>: <c>storey</c> (a storey exit), <c>final</c> (to the outside), <c>none</c> (not an escape
/// door: a lift's, a cupboard's); no value, an ordinary door on the way.</item>
/// <item>On a stair, <c>egressProtected</c>; on a room, <c>egressOccupants</c> (its own count over its function's density) and
/// <c>egressSafe</c> (a protected lobby, the outside: it counts no one).</item>
/// <item>On the project, <c>egress</c>: its fire class, route category and sprinklers, the classification the pack's travel limits
/// are read by.</item>
/// </list>
/// A room's occupants, a storey's required and available exit width are derived from these and the rule pack's <c>egress</c>
/// section (<see cref="EgressRuleSection"/>). Without the routes (stage E2), whether every room reaches its exits, and whether the
/// exits are independent, is not verified: the widest exit of a storey with two or more is taken as blocked unless the pack says
/// otherwise, and each storey says so.
/// </summary>
public static class Egress
{
    public const string ExitKey = "egressExit";
    public const string ProtectedKey = "egressProtected";
    public const string OccupantsKey = "egressOccupants";
    public const string SafeKey = "egressSafe";
    public const string ClassificationKey = "egress";
    public static readonly string[] ExitKinds = ["storey", "final", "none"];
    public const string Note = "Reachability and exit independence not verified (stage 1).";

    // ─── Classification ──────────────────────────────────────────────────

    public sealed record Class(string? FireClass, string? RouteCategory, bool Sprinklers);

    public static Class Classification(IModelView m)
    {
        var o = Spatial.Project(m)?.Attrs[ClassificationKey] as JsonObject;
        static string? S(JsonNode? n) => n is JsonValue v && v.TryGetValue<string>(out var s) && s.Trim().Length > 0 ? s.Trim() : null;
        return new Class(S(o?["fireClass"]), S(o?["routeCategory"]), o?["sprinklers"] is JsonValue b && b.TryGetValue<bool>(out var sp) && sp);
    }

    /// <summary>The pack's travel limits for the project's classes: the row naming both its fire class and its route category, else its fire class alone, else its category alone; null when none.</summary>
    public static JsonObject? TravelFor(JsonObject rules, Class c)
    {
        if (rules["travel"] is not JsonArray rows) return null;
        bool Eq(JsonNode? n, string? v) => v != null && string.Equals((string?)n, v, StringComparison.OrdinalIgnoreCase);
        var list = rows.OfType<JsonObject>().ToList();
        return list.FirstOrDefault(r => Eq(r["fireClass"], c.FireClass) && Eq(r["routeCategory"], c.RouteCategory))
            ?? list.FirstOrDefault(r => Eq(r["fireClass"], c.FireClass) && r["routeCategory"] is null)
            ?? list.FirstOrDefault(r => r["fireClass"] is null && Eq(r["routeCategory"], c.RouteCategory));
    }

    // ─── Occupants ───────────────────────────────────────────────────────

    public sealed record Load(int? Occupants, string Source, double? Area, double? AreaPerPerson);

    /// <summary>
    /// A room's occupants: none in a safe room; its own count when typed; its function's fixed count, or its floor area to the
    /// finishes over its function's area per person (rounded up: persons are whole); the pack's density for a function it does
    /// not list; else unknown.
    /// </summary>
    public static Load Occupants(IModelView m, Entity room, JsonObject rules, Func<string, ElementGeometry?>? geometry)
    {
        double? area = Rooms.Of(room, m, geometry) is { } o ? Math.Round(Rooms.MeasuresOf(room, o, m).NetArea, 6) : null;
        if (room.Bool(SafeKey)) return new(0, "safe", area, null);
        if (room.NumOrNull(OccupantsKey) is { } typed) return new((int)Math.Round(typed), "typed", area, null);
        var fn = room.Str("function")?.Trim();
        var use = string.IsNullOrEmpty(fn) ? null : (rules["uses"] as JsonArray)?.OfType<JsonObject>().FirstOrDefault(u => string.Equals((string?)u["function"], fn, StringComparison.OrdinalIgnoreCase));
        if (use != null && Json.Number(use["persons"]) is { } fixedCount) return new((int)fixedCount, "fixed", area, null);
        var density = use != null ? Json.Number(use["areaPerPerson"]) : Json.Number(rules["defaultAreaPerPerson"]);
        if (density is not { } d || area is not { } a) return new(null, "unknown", area, null);
        return new((int)Math.Ceiling(a / d - 1e-9), use != null ? "density" : "default", area, d);
    }

    // ─── The report ──────────────────────────────────────────────────────

    public sealed record RoomRow(Entity Room, Entity? Storey, Load Load)
    {
        public int? Occupants => Load.Occupants;
    }

    public sealed record DoorRow(Entity Door, Entity? Storey, string? Kind, double ClearWidth, double ClearHeight, IReadOnlyList<string> Rooms)
    {
        public bool IsExit => Kind is "storey" or "final";
    }

    public sealed record StoreyRow(Entity Storey, int Rooms, int Occupants, int UnknownRooms, IReadOnlyList<DoorRow> Exits, double? Required, double Available, double Discounted, string Status);

    public sealed record Result(IReadOnlyList<RoomRow> Rooms, IReadOnlyList<DoorRow> Doors, IReadOnlyList<StoreyRow> Storeys);

    /// <summary>The exits' width together: with <c>largest</c> and two or more, the widest taken as blocked (its width the second value).</summary>
    public static (double Available, double Discounted) Available(IReadOnlyList<double> widths, string? discount)
    {
        var sum = widths.Sum();
        if (discount == "none" || widths.Count < 2) return (sum, 0);
        var widest = widths.Max();
        return (sum - widest, widest);
    }

    /// <summary>A door's escape kind: storey, final, none, or null for an ordinary door.</summary>
    public static string? KindOf(Entity door) => door.Str(ExitKey) is { } k && ExitKinds.Contains(k) ? k : null;

    public static Result Report(IQueryContext q, JsonObject rules)
    {
        var m = q.Model;
        var rooms = m.OfClass(Rooms.Class).Select(r => new RoomRow(r, Spatial.StoreyOf(m, r.Id), Occupants(m, r, rules, q.Geometry))).ToList();
        var doors = new List<DoorRow>();
        foreach (var d in m.OfClass(IfcClass.Door))
        {
            if (Openings.SpecOf(m, d.Id) is not { } spec) continue;
            var (w, h) = Joinery.ClearOpening(spec, Joinery.ClearHeightLessThreshold(m));
            var near = new[] { "fromRoom", "toRoom" }.Select(s => ParamScopes.Of(m, d, s)?.Id).OfType<string>().Distinct().ToList();
            doors.Add(new DoorRow(d, Spatial.ShownOn(m, d), KindOf(d), Math.Round(w, 6), Math.Round(h, 6), near));
        }
        var storeys = new List<StoreyRow>();
        foreach (var s in Spatial.Storeys(m))
        {
            var mine = rooms.Where(r => r.Storey?.Id == s.Id).ToList();
            var occupants = mine.Sum(r => r.Occupants ?? 0);
            var exits = doors.Where(d => d.IsExit && d.Storey?.Id == s.Id).ToList();
            var required = EgressRuleSection.RequiredWidth(rules, occupants);
            var (available, discounted) = Available(exits.Select(e => e.ClearWidth).ToList(), (string?)rules["discount"]);
            var status = required == null ? "notChecked" : occupants == 0 ? "empty" : exits.Count == 0 ? "noExits" : available < required.Value - 1e-6 ? "short" : "ok";
            storeys.Add(new StoreyRow(s, mine.Count, occupants, mine.Count(r => r.Occupants == null), exits, required, Math.Round(available, 6), Math.Round(discounted, 6), status));
        }
        return new Result(rooms, doors, storeys);
    }

    static JsonNode? Num(double? v) => v is { } x ? Math.Round(x, 6) : null;

    // ─── Commands and queries ────────────────────────────────────────────

    static Entity Require(IModelView m, string id, string cls, string what) =>
        m.Get(id) is { } e ? e.Class == cls ? e : throw new CommandException($"„{e.Name}” is not {what}.") : throw new CommandException("There is no such element.");

    public static void Register(IModuleRegistry r)
    {
        EgressRuleSection.Register(r);
        r.Service<IScheduleSource>(new EscapeCapacitySchedule());
        r.Service<IScheduleSource>(new OccupantLoadSchedule());
        r.Service<IIfcElementSets>(new EgressIfcSets());

        // Doors marked as exits ({id | ids, exit: storey | final | none | null}): a storey exit, a final exit, not an escape door,
        // or an ordinary door again (null). One undo step.
        r.Command("egress.setExit", "Escape exit", (ctx, a) =>
        {
            var ids = Args.Ids(a);
            if (ids.Count == 0) throw new CommandException("Name the door (id or ids).");
            var kind = (string?)a["exit"] is { Length: > 0 } k ? k : null;
            if (kind != null && !ExitKinds.Contains(kind)) throw new CommandException("An exit is storey, final or none (not an escape door).");
            foreach (var id in ids)
            {
                var d = Require(ctx.Model, id, IfcClass.Door, "a door");
                var attrs = d.CloneAttrs();
                if (kind == null) attrs.Remove(ExitKey); else attrs[ExitKey] = kind;
                ctx.Replace(d.With(attrs: attrs));
            }
            return null;
        });

        // Rooms' escape data ({id | ids, occupants?: number | null, safe?: bool}): their own count of persons (null: from their
        // function again), a safe area (counts no one). One undo step.
        r.Command("egress.setRoom", "Room occupants", (ctx, a) =>
        {
            var ids = Args.Ids(a);
            if (ids.Count == 0) throw new CommandException("Name the room (id or ids).");
            double? count = null;
            if (a.ContainsKey("occupants") && a["occupants"] is { } n)
                count = Json.Number(n) is { } c && c >= 0 && c <= 100000 && c == Math.Floor(c) ? c : throw new CommandException("A room's occupants are a whole number from 0 to 100000.");
            bool? safe = a["safe"] is null ? null : a["safe"] is JsonValue sv && sv.TryGetValue<bool>(out var b) ? b : throw new CommandException("A safe area is true or false.");
            foreach (var id in ids)
            {
                var room = Require(ctx.Model, id, Rooms.Class, "a room");
                var attrs = room.CloneAttrs();
                if (a.ContainsKey("occupants")) { if (count is { } c) attrs[OccupantsKey] = (int)c; else attrs.Remove(OccupantsKey); }
                if (safe is { } s) { if (s) attrs[SafeKey] = true; else attrs.Remove(SafeKey); }
                ctx.Replace(room.With(attrs: attrs));
            }
            return null;
        });

        // Stairs marked protected ({id | ids, protected: bool}): reaching one ends a storey's travel. One undo step.
        r.Command("egress.setStair", "Protected stair", (ctx, a) =>
        {
            var ids = Args.Ids(a);
            if (ids.Count == 0) throw new CommandException("Name the stair (id or ids).");
            var on = a["protected"] is JsonValue pv && pv.TryGetValue<bool>(out var p) ? p : throw new CommandException("A stair is protected: true or false.");
            foreach (var id in ids)
            {
                var stair = Require(ctx.Model, id, IfcClass.Stair, "a stair");
                var attrs = stair.CloneAttrs();
                if (on) attrs[ProtectedKey] = true; else attrs.Remove(ProtectedKey);
                ctx.Replace(stair.With(attrs: attrs));
            }
            return null;
        });

        // The project's classification ({fireClass?, routeCategory?, sprinklers?}; an empty text clears it): what the rules'
        // travel limits are read by. Kept as given (a class the pack does not list is said by the check). One undo step.
        r.Command("egress.setClassification", "Fire classification", (ctx, a) =>
        {
            var p = Spatial.Project(ctx.Model) ?? throw new CommandException("The model has no project.");
            var attrs = p.CloneAttrs();
            var o = (attrs[ClassificationKey] as JsonObject)?.DeepClone() as JsonObject ?? new JsonObject();
            foreach (var key in new[] { "fireClass", "routeCategory" })
            {
                if (!a.ContainsKey(key)) continue;
                var t = a[key] is null ? "" : a[key] is JsonValue v && v.TryGetValue<string>(out var s) ? s.Trim() : throw new CommandException($"The {key} is a text.");
                if (t.Length > 40) throw new CommandException($"The {(key == "fireClass" ? "fire class" : "route category")} is at most 40 characters.");
                if (t.Length == 0) o.Remove(key); else o[key] = t;
            }
            if (a.ContainsKey("sprinklers"))
            {
                var on = a["sprinklers"] is JsonValue bv && bv.TryGetValue<bool>(out var b) ? b : throw new CommandException("Sprinklers: true or false.");
                if (on) o["sprinklers"] = true; else o.Remove("sprinklers");
            }
            if (o.Count == 0) attrs.Remove(ClassificationKey); else attrs[ClassificationKey] = o;
            ctx.Replace(p.With(attrs: attrs));
            return null;
        });

        // The escape capacities as the project's rules read them, worked out now: the classification and its travel limits, each
        // storey (its occupants, exits, required and available width, status, the stage's note) and each room (its occupants and where they come from).
        r.Query("egress.capacities", (q, _) =>
        {
            var rules = RulePacks.TrySection(q.Model, q.Services, EgressRuleSection.SectionKey) ?? EgressRuleSection.Instance.Default;
            var c = Classification(q.Model);
            var report = Report(q, rules);
            return new JsonObject
            {
                ["pack"] = string.Join(" + ", RulePacks.Stack(q.Model) is { Count: > 0 } st ? st.Select(id => RulePacks.NameOf(q.Model, id)) : [RulePacks.BuiltinName]),
                ["classification"] = new JsonObject
                {
                    ["fireClass"] = c.FireClass, ["routeCategory"] = c.RouteCategory, ["sprinklers"] = c.Sprinklers,
                    ["travel"] = TravelFor(rules, c)?.DeepClone(),
                    ["fireClasses"] = rules["fireClasses"]?.DeepClone(), ["routeCategories"] = rules["routeCategories"]?.DeepClone(),
                },
                ["distance"] = new JsonObject { ["method"] = rules["distanceMethod"]?.DeepClone(), ["factor"] = rules["distanceFactor"]?.DeepClone(), ["clearance"] = rules["clearance"]?.DeepClone() },
                ["discount"] = rules["discount"]?.DeepClone(),
                ["storeys"] = new JsonArray([.. report.Storeys.Select(s => (JsonNode)new JsonObject
                {
                    ["id"] = s.Storey.Id, ["name"] = s.Storey.Name, ["rooms"] = s.Rooms, ["occupants"] = s.Occupants, ["unknownRooms"] = s.UnknownRooms,
                    ["exits"] = new JsonArray([.. s.Exits.Select(e => (JsonNode)new JsonObject { ["id"] = e.Door.Id, ["name"] = e.Door.Name, ["kind"] = e.Kind, ["clearWidth"] = e.ClearWidth })]),
                    ["required"] = Num(s.Required), ["available"] = s.Available, ["discounted"] = s.Discounted, ["status"] = s.Status,
                    ["note"] = s.Status is "ok" or "short" or "noExits" ? Note : null,
                })]),
                ["rooms"] = new JsonArray([.. report.Rooms.Select(r => (JsonNode)new JsonObject
                {
                    ["id"] = r.Room.Id, ["name"] = r.Room.Name, ["storey"] = r.Storey?.Id, ["function"] = r.Room.Str("function"), ["area"] = Num(r.Load.Area),
                    ["areaPerPerson"] = Num(r.Load.AreaPerPerson), ["occupants"] = r.Occupants, ["source"] = r.Load.Source,
                })]),
            };
        });

        // One element's escape data, for its properties: a door's kind and clear opening; a room's occupants (typed, safe, worked
        // out); a stair's protection and width.
        r.Query("egress.of", (q, a) =>
        {
            var m = q.Model;
            var e = m.Get((string?)a["id"] ?? "") ?? throw new CommandException("There is no such element.");
            var rules = RulePacks.TrySection(m, q.Services, EgressRuleSection.SectionKey) ?? EgressRuleSection.Instance.Default;
            switch (e.Class)
            {
                case IfcClass.Door:
                {
                    var spec = Openings.SpecOf(m, e.Id);
                    var (w, h) = spec != null ? Joinery.ClearOpening(spec, Joinery.ClearHeightLessThreshold(m)) : (0, 0);
                    return new JsonObject { ["kind"] = "door", ["exit"] = KindOf(e), ["clearWidth"] = Math.Round(w, 6), ["clearHeight"] = Math.Round(h, 6), ["least"] = rules["doorClearWidth"]?.DeepClone() };
                }
                case Rooms.Class:
                {
                    var load = Occupants(m, e, rules, q.Geometry);
                    return new JsonObject
                    {
                        ["kind"] = "room", ["occupants"] = load.Occupants, ["source"] = load.Source, ["area"] = Num(load.Area), ["areaPerPerson"] = Num(load.AreaPerPerson),
                        ["typed"] = e.NumOrNull(OccupantsKey) is { } t ? (int)t : null, ["safe"] = e.Bool(SafeKey),
                    };
                }
                case IfcClass.Stair:
                    return new JsonObject
                    {
                        ["kind"] = "stair", ["protected"] = e.Bool(ProtectedKey),
                        ["width"] = Stairs.StairBuilder.Resolve(m, e) is { } st ? Math.Round(st.Resolved.Width, 6) : null, ["least"] = rules["stairClearWidth"]?.DeepClone(),
                    };
                default: return null;
            }
        });
    }
}

/// <summary>The Escape capacities schedule: per storey its rooms, occupants, exits, their clear width, what is needed and what is left with the widest blocked.</summary>
public sealed class EscapeCapacitySchedule : IScheduleSource
{
    public string Kind => "escapeCapacities";
    public string Label => "Escape capacities";

    public ScheduleGrid Grid(IQueryContext q)
    {
        static string N(double v) => v.ToString("0.00", CultureInfo.InvariantCulture);
        var rules = RulePacks.TrySection(q.Model, q.Services, EgressRuleSection.SectionKey) ?? EgressRuleSection.Instance.Default;
        var report = Egress.Report(q, rules);
        var rows = report.Storeys.Select(s => (IReadOnlyList<string>)
        [
            s.Storey.Name, s.Rooms.ToString(CultureInfo.InvariantCulture), s.Occupants.ToString(CultureInfo.InvariantCulture) + (s.UnknownRooms > 0 ? $" (+{s.UnknownRooms} unknown)" : ""),
            s.Exits.Count.ToString(CultureInfo.InvariantCulture), N(s.Exits.Sum(e => e.ClearWidth)),
            s.Required is { } r ? N(r) : "", N(s.Available), Status(s.Status),
        ]).ToList();
        return new ScheduleGrid(Label, ["Storey", "Rooms", "Occupants", "Exits", "Exits' clear width (m)", "Required (m)", "Available (m)", "Status"], rows, [.. report.Storeys.Select(s => (string?)s.Storey.Id)]);
    }

    public static string Status(string s) => s switch
    {
        "ok" => "Enough", "short" => "Too narrow", "noExits" => "No exit", "empty" => "No occupants", _ => "Not checked",
    };
}

/// <summary>The Occupant loads schedule: per room its storey, function, area, the area per person it is read by, its occupants and where they come from.</summary>
public sealed class OccupantLoadSchedule : IScheduleSource
{
    public string Kind => "occupantLoads";
    public string Label => "Occupant loads";

    public ScheduleGrid Grid(IQueryContext q)
    {
        var rules = RulePacks.TrySection(q.Model, q.Services, EgressRuleSection.SectionKey) ?? EgressRuleSection.Instance.Default;
        var report = Egress.Report(q, rules);
        var order = Spatial.Storeys(q.Model).Select((s, i) => (s.Id, i)).ToDictionary(x => x.Id, x => x.i);
        var list = report.Rooms.OrderBy(r => r.Storey != null && order.TryGetValue(r.Storey.Id, out var i) ? i : int.MaxValue).ThenBy(r => r.Room.Str("number") ?? r.Room.Name, NaturalOrder.IgnoreCase).ToList();
        var rows = list.Select(r => (IReadOnlyList<string>)
        [
            r.Storey?.Name ?? "", r.Room.Name, r.Room.Str("function") ?? "",
            r.Load.Area is { } a ? a.ToString("0.00", CultureInfo.InvariantCulture) : "",
            r.Load.AreaPerPerson is { } d ? d.ToString("0.##", CultureInfo.InvariantCulture) : "",
            r.Occupants is { } n ? n.ToString(CultureInfo.InvariantCulture) : "",
            r.Load.Source switch { "typed" => "Typed", "fixed" => "Fixed count", "density" => "Area per person", "default" => "Default area per person", "safe" => "Safe area", _ => "Unknown" },
        ]).ToList();
        return new ScheduleGrid(Label, ["Storey", "Room", "Function", "Area (m²)", "m² per person", "Occupants", "From"], rows, [.. list.Select(r => (string?)r.Room.Id)]);
    }
}

/// <summary>
/// The escape data in IFC (stage E1 of E6): an exit door's Pset_DoorCommon.FireExit and its kind, a protected stair's FireExit,
/// in Lapin_Egress beside; a room's Pset_SpaceOccupancyRequirements.OccupancyNumber (worked out at the export) and whether it is a
/// safe area. Reading them back is stage E6.
/// </summary>
public sealed class EgressIfcSets : IIfcElementSets
{
    public const string SetName = "Lapin_Egress";

    public IEnumerable<IfcStandardSet> Sets(IModelView model, Entity element)
    {
        switch (element.Class)
        {
            case IfcClass.Door when Egress.KindOf(element) is { } kind:
                yield return new IfcStandardSet("Pset_DoorCommon", [new("FireExit", "IFCBOOLEAN", kind != "none")]);
                yield return new IfcStandardSet(SetName, [new("ExitKind", "IFCLABEL", kind)]);
                break;
            case IfcClass.Stair when element.Bool(Egress.ProtectedKey):
                yield return new IfcStandardSet("Pset_StairCommon", [new("FireExit", "IFCBOOLEAN", true)]);
                yield return new IfcStandardSet(SetName, [new("Protected", "IFCBOOLEAN", true)]);
                break;
            case Rooms.Class:
            {
                var rules = EgressRuleSection.Instance.Check(RawSafe(model));
                var load = Egress.Occupants(model, element, rules, null);
                if (load.Occupants is { } n && load.Source != "safe") yield return new IfcStandardSet("Pset_SpaceOccupancyRequirements", [new("OccupancyNumber", "IFCCOUNTMEASURE", n)]);
                if (element.Bool(Egress.SafeKey)) yield return new IfcStandardSet(SetName, [new("SafeArea", "IFCBOOLEAN", true)]);
                break;
            }
        }
    }

    static JsonNode? RawSafe(IModelView m)
    {
        var raw = RulePacks.RawSection(m, EgressRuleSection.SectionKey);
        try { EgressRuleSection.Instance.Check(raw); return raw; } catch (CommandException) { return null; }
    }
}
