using System.Text.Json.Nodes;
using Lapin.Model;
using Lapin.Platform;

namespace Lapin.Mep;

/// <summary>
/// The values the heating calculation reads (H1 emitters, H2 pipes; decisions 3415–3416), per heating system, every one the user's own,
/// kept on the system as <c>heating</c>; what Lapin ships is indicative, its own. The design flow and return temperatures; the rating an
/// emitter's output is given at (flow, return, room) and its exponent; the velocity limit and the friction rate (Pa/m, 0: by velocity
/// alone); the water's density, kinematic viscosity and specific heat; the pipes' roughness; the loss factors of a bend and a tee; the
/// pressure an emitter and its valve take at their flow; the pump's reserve over the critical circuit (%); the pipe sizes (mm).
/// </summary>
public sealed class HeatingSettings
{
    public const string Key = "heating";
    public const string SizesKey = "pipeSizes";

    readonly Dictionary<string, double> numbers;
    readonly IReadOnlyList<double> sizes;

    HeatingSettings(Dictionary<string, double> n, IReadOnlyList<double> s)
    {
        numbers = n;
        sizes = s;
    }

    internal static readonly (string Key, double Min, double Max)[] Numbers =
    [
        ("flowTemperature", 20, 110), ("returnTemperature", 15, 105), ("ratingFlow", 20, 110), ("ratingReturn", 15, 105), ("ratingRoom", 0, 40), ("exponent", 1, 2),
        ("maxVelocity", 0.1, 5), ("frictionRate", 0, 2000), ("density", 900, 1100), ("viscosity", 0.1, 5), ("specificHeat", 3, 5), ("roughness", 0, 5),
        ("zetaBend", 0, 20), ("zetaTee", 0, 20), ("terminalLoss", 0, 200), ("pumpReserve", 0, 100),
    ];

    /// <summary>
    /// Lapin's values, indicative (decision 3415): water at 70 °C flow and 55 °C return; emitters rated at 75/65/20 °C with an exponent of
    /// 1.3; 0.7 m/s and 200 Pa/m; water at about 60 °C (983 kg/m³, 0.47 mm²/s, 4.19 kJ/kg K); plastic pipe 0.007 mm; ζ 0.5 a bend, 1.5
    /// a tee; 10 kPa an emitter with its valve; the pump 10 % over the critical circuit; pipes of 12 … 63 mm bore.
    /// </summary>
    public static HeatingSettings Default() => new(
        new()
        {
            ["flowTemperature"] = 70, ["returnTemperature"] = 55, ["ratingFlow"] = 75, ["ratingReturn"] = 65, ["ratingRoom"] = 20, ["exponent"] = 1.3,
            ["maxVelocity"] = 0.7, ["frictionRate"] = 200, ["density"] = 983, ["viscosity"] = 0.47, ["specificHeat"] = 4.19, ["roughness"] = 0.007,
            ["zetaBend"] = 0.5, ["zetaTee"] = 1.5, ["terminalLoss"] = 10, ["pumpReserve"] = 10,
        },
        [12, 16, 20, 25, 32, 40, 50, 63]);

    public double this[string key] => numbers[key];
    public IReadOnlyList<double> Sizes => sizes;
    public IEnumerable<string> Keys => Numbers.Select(x => x.Key).Append(SizesKey);

    /// <summary>The design ΔT of the water (K), at least 0.1.</summary>
    public double DeltaT => Math.Max(0.1, numbers["flowTemperature"] - numbers["returnTemperature"]);

    public JsonObject ToJson()
    {
        var o = new JsonObject();
        foreach (var (k, _, _) in Numbers) o[k] = numbers[k];
        o[SizesKey] = new JsonArray([.. sizes.Select(x => (JsonNode)x)]);
        return o;
    }

    public HeatingSettings With(JsonNode? node, bool strict = false)
    {
        if (node is not JsonObject o) return this;
        var n = new Dictionary<string, double>(numbers);
        foreach (var (k, min, max) in Numbers)
        {
            if (Json.Number(o[k]) is not { } v) continue;
            if (v >= min && v <= max) n[k] = v;
            else if (strict) throw new CommandException($"{k} is between {min} and {max}.");
        }
        if (strict && n["returnTemperature"] >= n["flowTemperature"]) throw new CommandException("The return temperature is under the flow temperature.");
        if (strict && n["ratingReturn"] >= n["ratingFlow"]) throw new CommandException("The rating's return temperature is under its flow temperature.");
        var s = sizes;
        if (o[SizesKey] is JsonArray rows)
        {
            var list = new List<double>();
            foreach (var row in rows)
                if (Json.Number(row) is { } a && a > 0 && a <= 2000) list.Add(a);
                else if (strict) throw new CommandException($"Each of {SizesKey} is a size in millimetres over 0.");
            if (list.Count > 0) s = [.. list.Distinct().Order()];
        }
        return new(n, s);
    }

    public static HeatingSettings Of(Entity system) => Default().With(system.Attrs[Key]);

    public static List<string> Indicative(Entity system)
    {
        var own = system.Attrs[Key] as JsonObject;
        return [.. Default().Keys.Where(k => own?[k] == null)];
    }
}
