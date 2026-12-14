using System.Text.Json.Nodes;
using Lapin.Architecture;
using Lapin.Model;
using Lapin.Platform;

namespace Lapin.Mep;

/// <summary>
/// What the rooms ask of the ventilation (V1, decision 3410), the project's, every value the user's own, kept on the project as
/// <c>mepRooms</c>; what Lapin ships is indicative, its own round values, never a standard's table. A table by the room's use (its
/// function, else its name, else the row <c>*</c>): the floor area per person (m², 0: no one), the supply per person (L/s), per m² of
/// floor (L/s m²) and in air changes (1/h), the extract a room needs (L/s) and in air changes; and how far a group of rooms (an
/// apartment: the rooms of one department) may leave its supply and extract apart (%).
/// </summary>
public sealed class RoomSettings
{
    public const string Key = "mepRooms";
    public const string Other = "*";

    /// <summary>The project's numbers, with their ranges.</summary>
    internal static readonly (string Key, double Min, double Max)[] Numbers =
    [
        ("balanceTolerance", 0, 100),
        // Heating (H1, decision 3415).
        ("outdoorTemperature", -60, 30), ("groundFactor", 0, 1), ("bridgeAllowance", 0, 1), ("airChanges", 0, 20), ("heatRecovery", 0, 0.95),
    ];

    /// <summary>The fields of a use's row, with their ranges.</summary>
    internal static readonly (string Key, double Min, double Max)[] Fields =
    [
        ("area", 0, 1000), ("perPerson", 0, 100), ("perArea", 0, 20), ("changes", 0, 50), ("extract", 0, 1000), ("extractChanges", 0, 50),
        ("temperature", -30, 40),
    ];

    readonly Dictionary<string, double> numbers;
    readonly Dictionary<string, Dictionary<string, double>> uses;

    RoomSettings(Dictionary<string, double> n, Dictionary<string, Dictionary<string, double>> u)
    {
        numbers = n;
        uses = u;
    }

    static Dictionary<string, double> Row(params (string K, double V)[] values) => values.ToDictionary(x => x.K, x => x.V);

    /// <summary>
    /// Lapin's values, indicative (decision 3410): a living room or dining room 7 L/s a person at 10 m² each, a bedroom 7 L/s a person at
    /// 6 m² each, an office 10 L/s a person at 10 m² each, at least half an air change; a kitchen's extract 30 L/s or 6 air changes, a
    /// bath's 15 L/s or 8, a WC's 7 L/s or 6 (the room extract check's own values); circulation, storage, a balcony and a garage nothing;
    /// any other use half an air change. Supply and extract in balance within 10 %.
    /// Heating (H1, decision 3415): rooms at 20 °C, a bath at 24, circulation 18, storage 15, a garage 5, a balcony none (it is at the
    /// outdoor temperature); outdoors −15 °C; the ground's loss at half the outdoor difference; 0.1 W/m²K over the U of what faces
    /// outdoors or the ground for its thermal bridges; half an air change of outdoor air; no heat recovery.
    /// </summary>
    public static RoomSettings Default() => new(
        new() { ["balanceTolerance"] = 10, ["outdoorTemperature"] = -15, ["groundFactor"] = 0.5, ["bridgeAllowance"] = 0.1, ["airChanges"] = 0.5, ["heatRecovery"] = 0 },
        new(StringComparer.OrdinalIgnoreCase)
        {
            ["Living"] = Row(("area", 10), ("perPerson", 7), ("changes", 0.5), ("temperature", 20)),
            ["Dining"] = Row(("area", 10), ("perPerson", 7), ("changes", 0.5), ("temperature", 20)),
            ["Bedroom"] = Row(("area", 6), ("perPerson", 7), ("changes", 0.5), ("temperature", 20)),
            ["Office"] = Row(("area", 10), ("perPerson", 10), ("changes", 0.5), ("temperature", 20)),
            ["Kitchen"] = Row(("extract", 30), ("extractChanges", 6), ("temperature", 20)),
            ["Bath"] = Row(("extract", 15), ("extractChanges", 8), ("temperature", 24)),
            ["WC"] = Row(("extract", 7), ("extractChanges", 6), ("temperature", 20)),
            ["Circulation"] = Row(("temperature", 18)),
            ["Storage"] = Row(("temperature", 15)),
            ["Balcony"] = Row(),
            ["Garage"] = Row(("temperature", 5)),
            [Other] = Row(("changes", 0.5), ("temperature", 20)),
        });

    public double this[string key] => numbers[key];

    /// <summary>The uses the table has, Lapin's first in its order, the user's after them.</summary>
    public IEnumerable<string> Uses => uses.Keys;

    /// <summary>A use's value of a field (0 when the row does not give it).</summary>
    public double Field(string use, string field) => uses.TryGetValue(use, out var row) && row.TryGetValue(field, out var v) ? v : 0;

    /// <summary>A use's value of a field, or null when its row does not give it.</summary>
    public double? FieldOrNull(string use, string field) => uses.TryGetValue(use, out var row) && row.TryGetValue(field, out var v) ? v : null;

    /// <summary>The row a room takes: its function's, else its name's, else <c>*</c>.</summary>
    public string UseOf(Entity room)
    {
        foreach (var x in new[] { room.Str("function"), room.Name })
            if (!string.IsNullOrWhiteSpace(x) && uses.Keys.FirstOrDefault(k => string.Equals(k, x.Trim(), StringComparison.OrdinalIgnoreCase)) is { } k) return k;
        return Other;
    }

    public JsonObject ToJson()
    {
        var o = new JsonObject();
        foreach (var (k, _, _) in Numbers) o[k] = numbers[k];
        var u = new JsonObject();
        foreach (var (use, row) in uses) u[use] = new JsonObject([.. row.Select(x => KeyValuePair.Create(x.Key, (JsonNode?)x.Value))]);
        o["uses"] = u;
        return o;
    }

    /// <summary>The settings with what a JSON object gives over them, field by field; a value out of its range refused when strict, else left as it was.</summary>
    public RoomSettings With(JsonNode? node, bool strict = false)
    {
        if (node is not JsonObject o) return this;
        var n = new Dictionary<string, double>(numbers);
        foreach (var (k, min, max) in Numbers)
        {
            if (Json.Number(o[k]) is not { } v) continue;
            if (v >= min && v <= max) n[k] = v;
            else if (strict) throw new CommandException($"{k} is between {min} and {max}.");
        }
        var u = uses.ToDictionary(x => x.Key, x => new Dictionary<string, double>(x.Value), StringComparer.OrdinalIgnoreCase);
        if (o["uses"] is JsonObject given)
            foreach (var (use, value) in given)
            {
                if (string.IsNullOrWhiteSpace(use) || use.Length > 60) { if (strict) throw new CommandException("A use is a name of up to 60 characters."); continue; }
                if (value is not JsonObject fields) continue;
                var row = u.TryGetValue(use, out var r) ? r : u[use.Trim()] = new Dictionary<string, double>();
                foreach (var (f, fv) in fields)
                {
                    var field = Fields.FirstOrDefault(x => x.Key == f);
                    if (field.Key == null) { if (strict) throw new CommandException($"„{f}” is not a field of a use: {string.Join(", ", Fields.Select(x => x.Key))}."); continue; }
                    if (fv == null) { row.Remove(f); continue; }
                    if (Json.Number(fv) is { } v && v >= field.Min && v <= field.Max) row[f] = v;
                    else if (strict) throw new CommandException($"{f} is between {field.Min} and {field.Max}.");
                }
            }
        return new(n, u);
    }

    /// <summary>The project's settings: Lapin's with the project's own over them.</summary>
    public static RoomSettings Of(IModelView m) => Default().With(Spatial.Project(m)?.Attrs[Key]);

    /// <summary>The project numbers and uses left at Lapin's values (shown as indicative): a number by its key, a use by its name when the project gave none of its row.</summary>
    public static List<string> Indicative(IModelView m)
    {
        var own = Spatial.Project(m)?.Attrs[Key] as JsonObject;
        var ownUses = own?["uses"] as JsonObject;
        return [.. Numbers.Select(x => x.Key).Where(k => own?[k] == null), .. Default().Uses.Where(u => ownUses?.Any(x => string.Equals(x.Key, u, StringComparison.OrdinalIgnoreCase) && x.Value is JsonObject { Count: > 0 }) != true)];
    }

    /// <summary>A room's own values (<c>mep.setRoom</c>), kept on the room as <c>mep</c>: occupants, the supply and extract it needs (L/s), its design temperature (°C) and air changes (1/h).</summary>
    public static double? Own(Entity room, string key) => Json.Number((room.Attrs["mep"] as JsonObject)?[key]) is { } v && (v >= 0 || key == "temperature") ? v : null;
}
