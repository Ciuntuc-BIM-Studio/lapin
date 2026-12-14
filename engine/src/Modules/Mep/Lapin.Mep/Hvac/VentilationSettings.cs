using System.Text.Json.Nodes;
using Lapin.Model;
using Lapin.Platform;

namespace Lapin.Mep;

/// <summary>
/// The values the duct calculation reads (V2, decision 3411), per supply or extract air system, every one the user's own, kept on the
/// system as <c>ventilation</c>; what Lapin ships is indicative, its own. The velocity a branch (one terminal beyond it) and a trunk may
/// run at, the friction rate of the equal friction method (Pa/m; 0: by velocity alone), the air's density and kinematic viscosity, the
/// ducts' roughness, the loss factors of a bend and a tee, the pressure a terminal takes at its flow, the fan's reserve on the critical
/// path (%) and its efficiency, the duct sizes (mm) the suggestion chooses from (a round duct's diameter, a rectangular duct's width at
/// its height).
/// </summary>
public sealed class VentilationSettings
{
    public const string Key = "ventilation";

    readonly Dictionary<string, double> numbers;
    readonly IReadOnlyList<double> sizes;

    VentilationSettings(Dictionary<string, double> n, IReadOnlyList<double> s)
    {
        numbers = n;
        sizes = s;
    }

    internal static readonly (string Key, double Min, double Max)[] Numbers =
    [
        ("branchVelocity", 0.5, 20), ("trunkVelocity", 0.5, 30), ("frictionRate", 0, 20), ("density", 0.5, 2), ("viscosity", 5, 50), ("roughness", 0, 10),
        ("zetaBend", 0, 20), ("zetaTee", 0, 20), ("terminalLoss", 0, 2000), ("fanReserve", 0, 100), ("fanEfficiency", 0.05, 1),
    ];

    public const string SizesKey = "ductSizes";

    /// <summary>Whether a service has this calculation: supply and extract air.</summary>
    public static bool Serves(string service) => Services.IsAir(service);

    /// <summary>
    /// Lapin's values, indicative (decision 3411): 3 m/s in a branch and 5 m/s in a trunk (mep-pro's planning velocities), 1 Pa/m;
    /// air at 20 °C (1.2 kg/m³, 15.1 mm²/s), galvanised steel 0.15 mm; ζ 0.3 a bend, 0.7 a tee; 30 Pa a terminal; the fan 10 % over
    /// the critical path at an efficiency of 0.5; ducts of 80 … 1000 mm.
    /// </summary>
    public static VentilationSettings Default() => new(
        new()
        {
            ["branchVelocity"] = 3, ["trunkVelocity"] = 5, ["frictionRate"] = 1, ["density"] = 1.2, ["viscosity"] = 15.1, ["roughness"] = 0.15,
            ["zetaBend"] = 0.3, ["zetaTee"] = 0.7, ["terminalLoss"] = 30, ["fanReserve"] = 10, ["fanEfficiency"] = 0.5,
        },
        [80, 100, 125, 160, 200, 250, 315, 400, 500, 630, 800, 1000]);

    public double this[string key] => numbers[key];
    public IReadOnlyList<double> Sizes => sizes;
    public IEnumerable<string> Keys => Numbers.Select(x => x.Key).Append(SizesKey);

    public JsonObject ToJson()
    {
        var o = new JsonObject();
        foreach (var (k, _, _) in Numbers) o[k] = numbers[k];
        o[SizesKey] = new JsonArray([.. sizes.Select(x => (JsonNode)x)]);
        return o;
    }

    public VentilationSettings With(JsonNode? node, bool strict = false)
    {
        if (node is not JsonObject o) return this;
        var n = new Dictionary<string, double>(numbers);
        foreach (var (k, min, max) in Numbers)
        {
            if (Json.Number(o[k]) is not { } v) continue;
            if (v >= min && v <= max) n[k] = v;
            else if (strict) throw new CommandException($"{k} is between {min} and {max}.");
        }
        var s = sizes;
        if (o[SizesKey] is JsonArray rows)
        {
            var list = new List<double>();
            foreach (var row in rows)
                if (Json.Number(row) is { } a && a > 0 && a <= 5000) list.Add(a);
                else if (strict) throw new CommandException($"Each of {SizesKey} is a size in millimetres over 0.");
            if (list.Count > 0) s = [.. list.Distinct().Order()];
        }
        return new(n, s);
    }

    public static VentilationSettings Of(Entity system) => Default().With(system.Attrs[Key]);

    public static List<string> Indicative(Entity system)
    {
        var own = system.Attrs[Key] as JsonObject;
        return [.. Default().Keys.Where(k => own?[k] == null)];
    }
}
