using System.Globalization;
using System.Text.Json.Nodes;
using Lapin.Model;
using Lapin.Platform;

namespace Lapin.Architecture;

/// <summary>
/// Escape routes in a rule pack (docs/plan-escape-routes.md, stage E1; decisions 1672, 1870–1876): the values the user's code
/// gives, every one empty in Lapin's own pack so nothing is checked until a pack says so.
/// <list type="bullet">
/// <item><c>uses</c>: per room function, the floor area a person takes (m², <c>areaPerPerson</c>) or a fixed count (<c>persons</c>);
/// <c>defaultAreaPerPerson</c> for a function not listed (empty: such a room's occupants are unknown).</item>
/// <item>The clear width the occupants of a storey (or of a large room) need: per person (<c>widthPerPerson</c>, m), and in steps
/// (<c>widthBase</c> up to <c>widthBaseUpTo</c> persons, then <c>widthStep</c> more for each <c>widthStepPersons</c> begun); the
/// larger of the two.</item>
/// <item>The least clear width of an escape door (<c>doorClearWidth</c>) and of a protected stair (<c>stairClearWidth</c>); a room of
/// more than <c>roomDoorsFrom</c> persons has its doors' widths together checked too; a door of a room of more than
/// <c>largeRoomPersons</c> persons, its clear height against <c>largeRoomDoorHeight</c>.</item>
/// <item><c>discount</c>: <c>largest</c> (default) takes the widest exit of a storey with two or more as blocked, as the conservative
/// practice does while the routes are not yet traced; <c>none</c> counts them all.</item>
/// <item>How a travel distance will be measured (stage E3): <c>distanceMethod</c> walking (default) or straight × <c>distanceFactor</c>
/// (the straight line is always shown for screening), and the walk line's <c>clearance</c> from the walls.</item>
/// <item>The building's classes the limits scale by (<c>fireClasses</c>, <c>routeCategories</c>), which the project picks
/// (<see cref="Egress.ClassificationKey"/>), and <c>travel</c>: per class (and category) the longest travel with one way out, with
/// more, and the longest dead end, which the project's classification reads.</item>
/// </list>
/// The values are the pack writer's, indicative; no norm's text is shipped.
/// </summary>
public sealed class EgressRuleSection : IRuleSection, IRuleCheck
{
    public const string SectionKey = "egress";
    public string Key => SectionKey;
    public string Label => "Escape routes";

    public static readonly EgressRuleSection Instance = new();

    public static readonly string[] Discounts = ["largest", "none"];
    public static readonly string[] Methods = ["walking", "straight"];

    public JsonObject Default => new()
    {
        ["uses"] = new JsonArray(), ["defaultAreaPerPerson"] = null,
        ["widthPerPerson"] = null, ["widthBase"] = null, ["widthBaseUpTo"] = null, ["widthStep"] = null, ["widthStepPersons"] = null,
        ["doorClearWidth"] = null, ["stairClearWidth"] = null, ["roomDoorsFrom"] = null, ["largeRoomPersons"] = null, ["largeRoomDoorHeight"] = null,
        ["discount"] = "largest",
        ["distanceMethod"] = "walking", ["distanceFactor"] = null, ["clearance"] = 0.3,
        ["fireClasses"] = new JsonArray(), ["routeCategories"] = new JsonArray(), ["travel"] = new JsonArray(),
    };

    static JsonNode? Opt(JsonObject o, string key, double min, double max, string what) =>
        o[key] is null ? null : RulePacks.Num(o, new JsonObject(), key, min, max, what);

    static string Choice(JsonObject o, string key, string[] allowed, string what)
    {
        if (o[key] is null) return allowed[0];
        var t = o[key] is JsonValue v && v.TryGetValue<string>(out var s) ? s.Trim() : null;
        return t != null && allowed.Contains(t) ? t : throw new CommandException($"{what} is one of: {string.Join(", ", allowed)}.");
    }

    static string Text(JsonNode? n, int max, string what)
    {
        var t = n is JsonValue v && v.TryGetValue<string>(out var s) ? s.Trim() : throw new CommandException($"{what} is a text.");
        return t.Length is > 0 && t.Length <= max ? t : throw new CommandException($"{what} is 1 to {max} characters.");
    }

    static JsonArray Names(JsonObject o, string key, string what)
    {
        if (o[key] is null) return [];
        if (o[key] is not JsonArray a || a.Count > 30) throw new CommandException($"{what} are a list of at most 30 names.");
        var list = new List<string>();
        foreach (var x in a)
        {
            var t = Text(x, 40, what);
            if (!list.Contains(t, StringComparer.OrdinalIgnoreCase)) list.Add(t);
        }
        return new JsonArray([.. list.Select(x => (JsonNode)x)]);
    }

    static JsonArray Uses(JsonObject o)
    {
        if (o["uses"] is null) return [];
        if (o["uses"] is not JsonArray a || a.Count > 200) throw new CommandException("The uses are a list of at most 200 room functions, each with its area per person or its persons.");
        var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var list = new JsonArray();
        foreach (var x in a)
        {
            if (x is not JsonObject u) throw new CommandException("A use is {function, areaPerPerson} or {function, persons}.");
            var fn = Text(u["function"], 60, "A use's function");
            if (!seen.Add(fn)) throw new CommandException($"The function „{fn}” is listed twice.");
            var area = Opt(u, "areaPerPerson", 0.1, 1000, $"„{fn}”: its area per person (m²)");
            var persons = u["persons"] is null ? null : Json.Number(u["persons"]) is { } p && p >= 0 && p <= 100000 && p == Math.Floor(p) ? (JsonNode)(int)p
                : throw new CommandException($"„{fn}”: its persons are a whole number from 0 to 100000.");
            if (area == null && persons == null) throw new CommandException($"„{fn}”: give its area per person (m²) or its persons.");
            var row = new JsonObject { ["function"] = fn };
            if (area != null) row["areaPerPerson"] = area;
            if (persons != null) row["persons"] = persons;
            if (u["note"] is { } note) row["note"] = Text(note, 200, $"„{fn}”: its note");
            list.Add((JsonNode)row);
        }
        return list;
    }

    static JsonArray Travel(JsonObject o)
    {
        if (o["travel"] is null) return [];
        if (o["travel"] is not JsonArray a || a.Count > 100) throw new CommandException("The travel limits are a list of at most 100 rows.");
        var list = new JsonArray();
        foreach (var x in a)
        {
            if (x is not JsonObject t) throw new CommandException("A travel limit is {fireClass?, routeCategory?, oneWay?, moreWays?, deadEnd?}.");
            var row = new JsonObject();
            if (t["fireClass"] is { } fc) row["fireClass"] = Text(fc, 40, "A travel limit's fire class");
            if (t["routeCategory"] is { } rc) row["routeCategory"] = Text(rc, 40, "A travel limit's route category");
            var who = row["fireClass"] is { } c ? $"„{c}”" : "A travel limit";
            foreach (var (k, what) in new[] { ("oneWay", "its longest travel with one way out (m)"), ("moreWays", "its longest travel with more ways out (m)"), ("deadEnd", "its longest dead end (m)") })
                if (Opt(t, k, 1, 500, $"{who}: {what}") is { } v) row[k] = v;
            if (row["oneWay"] is null && row["moreWays"] is null && row["deadEnd"] is null) throw new CommandException($"{who}: give at least one limit.");
            if (t["note"] is { } note) row["note"] = Text(note, 200, $"{who}: its note");
            list.Add((JsonNode)row);
        }
        return list;
    }

    public JsonObject Check(JsonNode? section)
    {
        if (section is null) return Default;
        if (section is not JsonObject o) throw new CommandException("Escape routes are an object: {uses, widthPerPerson, widthBase, doorClearWidth, discount, fireClasses, travel…}.");
        return new JsonObject
        {
            ["uses"] = Uses(o),
            ["defaultAreaPerPerson"] = Opt(o, "defaultAreaPerPerson", 0.1, 1000, "The area per person of a function not listed (m²)"),
            ["widthPerPerson"] = Opt(o, "widthPerPerson", 0.0001, 0.1, "The width per person (m)"),
            ["widthBase"] = Opt(o, "widthBase", 0.3, 20, "The least width of the exits together (m)"),
            ["widthBaseUpTo"] = Opt(o, "widthBaseUpTo", 1, 100000, "The persons the least width serves"),
            ["widthStep"] = Opt(o, "widthStep", 0.01, 10, "The width added per step (m)"),
            ["widthStepPersons"] = Opt(o, "widthStepPersons", 1, 100000, "The persons of a step"),
            ["doorClearWidth"] = Opt(o, "doorClearWidth", 0.5, 3, "An escape door's least clear width (m)"),
            ["stairClearWidth"] = Opt(o, "stairClearWidth", 0.5, 5, "A protected stair's least clear width (m)"),
            ["roomDoorsFrom"] = Opt(o, "roomDoorsFrom", 1, 100000, "The persons from which a room's doors are sized"),
            ["largeRoomPersons"] = Opt(o, "largeRoomPersons", 1, 100000, "The persons of a large room"),
            ["largeRoomDoorHeight"] = Opt(o, "largeRoomDoorHeight", 1.5, 4, "A large room's doors' least clear height (m)"),
            ["discount"] = Choice(o, "discount", Discounts, "How the exits are counted"),
            ["distanceMethod"] = Choice(o, "distanceMethod", Methods, "How distances are measured"),
            ["distanceFactor"] = Opt(o, "distanceFactor", 1, 3, "The straight distance's factor"),
            ["clearance"] = o["clearance"] is null ? 0.3 : RulePacks.Num(o, new JsonObject(), "clearance", 0, 1, "The walk line's clearance from the walls (m)"),
            ["fireClasses"] = Names(o, "fireClasses", "The fire classes"),
            ["routeCategories"] = Names(o, "routeCategories", "The route categories"),
            ["travel"] = Travel(o),
        };
    }

    /// <summary>
    /// The clear width <paramref name="persons"/> need (m) by a completed section: the larger of the width per person and the steps
    /// (the base up to its persons, then a step more for each step's persons begun); 0 for no one; null when the pack gives neither.
    /// </summary>
    public static double? RequiredWidth(JsonObject rules, int persons)
    {
        var perPerson = Json.Number(rules["widthPerPerson"]);
        var b = Json.Number(rules["widthBase"]);
        if (perPerson == null && b == null) return null;
        if (persons <= 0) return 0;
        double need = 0;
        if (perPerson is { } pp) need = pp * persons;
        if (b is { } baseWidth)
        {
            var w = baseWidth;
            if (Json.Number(rules["widthBaseUpTo"]) is { } upTo && persons > upTo && Json.Number(rules["widthStep"]) is { } step && Json.Number(rules["widthStepPersons"]) is { } per)
                w += step * Math.Ceiling((persons - upTo) / per - 1e-9);
            need = Math.Max(need, w);
        }
        return Math.Round(need, 6);
    }

    static string Mm(double m) => Math.Round(m * 1000).ToString(CultureInfo.InvariantCulture) + " mm";
    const string Tail = " (escape routes).";

    public IEnumerable<RuleFinding> Check(IQueryContext q)
    {
        if (RulePacks.TrySection(q.Model, q.Services, SectionKey) is not { } rules) yield break;
        var m = q.Model;

        // The project's classes, when the pack lists the ones it knows.
        var cls = Egress.Classification(m);
        if (cls.FireClass is { } fc && rules["fireClasses"] is JsonArray { Count: > 0 } fcs && !fcs.Any(x => string.Equals((string?)x, fc, StringComparison.OrdinalIgnoreCase)))
            yield return new RuleFinding("architecture", null, "warning", $"The project's fire class „{fc}” is not one of the rules' ({string.Join(", ", fcs.Select(x => (string?)x))})" + Tail);
        if (cls.RouteCategory is { } rc && rules["routeCategories"] is JsonArray { Count: > 0 } rcs && !rcs.Any(x => string.Equals((string?)x, rc, StringComparison.OrdinalIgnoreCase)))
            yield return new RuleFinding("architecture", null, "warning", $"The project's route category „{rc}” is not one of the rules' ({string.Join(", ", rcs.Select(x => (string?)x))})" + Tail);

        var report = Egress.Report(q, rules);

        // Each storey: its occupants against its exits.
        foreach (var s in report.Storeys)
        {
            if (s.Status == "noExits")
                yield return new RuleFinding("architecture", s.Storey.Id, "warning", $"„{s.Storey.Name}”: {s.Occupants} persons and no exit marked" + Tail);
            else if (s.Status == "short")
                yield return new RuleFinding("architecture", s.Storey.Id, "warning",
                    $"„{s.Storey.Name}”: its exits give {Mm(s.Available)}{(s.Discounted > 0 ? $" with the widest ({Mm(s.Discounted)}) taken as blocked" : "")}, under the {Mm(s.Required!.Value)} its {s.Occupants} persons need" + Tail);
            if (s.Status is "ok" or "short")
                yield return new RuleFinding("architecture", s.Storey.Id, "info", $"„{s.Storey.Name}”: reachability and exit independence not verified (stage 1)" + Tail);
        }

        // Each escape door against the least clear width.
        if (Json.Number(rules["doorClearWidth"]) is { } least)
            foreach (var d in report.Doors.Where(d => d.Kind != "none" && d.ClearWidth < least - 1e-6))
                yield return new RuleFinding("architecture", d.Door.Id, "warning", $"„{d.Door.Name}”: its clear width {Mm(d.ClearWidth)} is under an escape door's least {Mm(least)}" + Tail);

        // A large room: its doors together, and their clear height.
        var from = Json.Number(rules["roomDoorsFrom"]);
        var large = Json.Number(rules["largeRoomPersons"]);
        var height = Json.Number(rules["largeRoomDoorHeight"]);
        var asked = new HashSet<string>();
        foreach (var r in report.Rooms)
        {
            if (r.Occupants is not { } n) continue;
            var doors = report.Doors.Where(d => d.Kind != "none" && d.Rooms.Contains(r.Room.Id)).ToList();
            if (from is { } f && n > f && RequiredWidth(rules, n) is { } need && need > 0)
            {
                var (available, widest) = Egress.Available(doors.Select(d => d.ClearWidth).ToList(), (string?)rules["discount"]);
                if (available < need - 1e-6)
                    yield return new RuleFinding("architecture", r.Room.Id, "warning",
                        $"„{r.Room.Name}”: its doors give {Mm(available)}{(widest > 0 ? $" with the widest ({Mm(widest)}) taken as blocked" : "")}, under the {Mm(need)} its {n} persons need" + Tail);
            }
            if (large is { } l && n > l && height is { } h)
                foreach (var d in doors.Where(d => d.ClearHeight < h - 1e-6 && asked.Add(d.Door.Id)))
                    yield return new RuleFinding("architecture", d.Door.Id, "warning", $"„{d.Door.Name}”: {Mm(d.ClearHeight)} clear, lower than the {Mm(h)} a room of over {l} persons asks of its doors" + Tail);
        }

        // A protected stair against its least clear width.
        if (Json.Number(rules["stairClearWidth"]) is { } stairLeast)
            foreach (var stair in m.OfClass(IfcClass.Stair).Where(s => s.Bool(Egress.ProtectedKey)))
                if (Stairs.StairBuilder.Resolve(m, stair) is { } st && st.Resolved.Width < stairLeast - 1e-6)
                    yield return new RuleFinding("architecture", stair.Id, "warning", $"„{stair.Name}”: {Mm(st.Resolved.Width)} wide, under a protected stair's least {Mm(stairLeast)}" + Tail);
    }

    public static void Register(IModuleRegistry r)
    {
        r.Service<IRuleSection>(Instance);
        r.Service<IRuleCheck>(Instance);
    }
}
