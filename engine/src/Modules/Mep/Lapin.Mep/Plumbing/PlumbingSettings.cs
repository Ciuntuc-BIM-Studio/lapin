using System.Text.Json.Nodes;
using Lapin.Model;
using Lapin.Platform;

namespace Lapin.Mep;

/// <summary>
/// The values the plumbing calculation reads (docs/plan-mep.md P2, P3, decisions 3374–3378), per water or drainage system, every one the
/// user's own, kept on the system as <c>plumbing</c>; what Lapin ships is indicative, its own, never a standard's table.
/// Water (cold and hot): the flow of one loading unit, the curve from the loading units to the design flow, the velocity limit, the
/// water's density and kinematic viscosity, the pipes' roughness, the loss factors of a bend and a tee, the pressure a fixture needs,
/// the pressure available at the supply (0: not given), the pipe sizes the suggestion chooses from. Drainage: the frequency factor K,
/// a fixture's discharge units by its waste's size, Manning's n, the fill ratio a branch runs at, the least slope by size, the drain
/// sizes, a stack's capacity by size and the vent's size against its stack's.
/// </summary>
public sealed class PlumbingSettings
{
    public const string Key = "plumbing";

    readonly Dictionary<string, double> numbers;
    readonly Dictionary<string, IReadOnlyList<(double A, double B)>> tables;
    readonly Dictionary<string, IReadOnlyList<double>> lists;
    public bool Drainage { get; }

    PlumbingSettings(bool drainage, Dictionary<string, double> n, Dictionary<string, IReadOnlyList<(double, double)>> t, Dictionary<string, IReadOnlyList<double>> l)
    {
        Drainage = drainage;
        numbers = n;
        tables = t;
        lists = l;
    }

    /// <summary>The numbers each kind of system has, with their ranges.</summary>
    static readonly (string Key, double Min, double Max)[] WaterNumbers =
    [
        ("flowPerUnit", 0.01, 1), ("maxVelocity", 0.1, 10), ("density", 900, 1100), ("viscosity", 0.1, 5), ("roughness", 0, 5),
        ("zetaBend", 0, 20), ("zetaTee", 0, 20), ("minPressure", 0, 1000), ("supplyPressure", 0, 2000),
    ];
    static readonly (string Key, double Min, double Max)[] DrainageNumbers =
    [
        ("frequency", 0.1, 3), ("manning", 0.005, 0.05), ("fill", 0.1, 1), ("ventRatio", 0.3, 1.5),
    ];
    static readonly string[] WaterTables = ["flowCurve"], WaterLists = ["pipeSizes"];
    static readonly string[] DrainageTables = ["dischargeBySize", "minSlope", "stackCapacity"], DrainageLists = ["drainSizes"];

    (string Key, double Min, double Max)[] Numbers => Drainage ? DrainageNumbers : WaterNumbers;
    string[] Tables => Drainage ? DrainageTables : WaterTables;
    string[] Lists => Drainage ? DrainageLists : WaterLists;

    /// <summary>Whether a service has this calculation: cold and hot water, drainage.</summary>
    public static bool Serves(string service) => service is Services.ColdWater or Services.HotWater or Services.Drainage;

    /// <summary>
    /// Lapin's values for a service, indicative (decision 3375). Water: one loading unit is 0.1 L/s (a fixture's units its flow over
    /// it); the curve Lapin's own, the sum of the flows up to 4 units and 0.2 √ΣLU over them (1:0.1, 4:0.4, 10:0.63, 100:2 …);
    /// 2 m/s cold and 1.5 m/s hot; water at 10 °C (999.7 kg/m³, 1.306 mm²/s) and 60 °C (983.2 kg/m³, 0.474 mm²/s); plastic pipe
    /// 0.007 mm; ζ 0.5 a bend, 1.5 a tee; 100 kPa at a fixture; the supply's pressure not given; sizes 12 … 110 mm.
    /// Drainage: K 0.5; discharge units by the waste's size 40:0.5, 50:0.8, 75:1.5, 110:2.5 L/s; n 0.010; half full; least slopes
    /// 75:2 %, 110:1 %, 200:0.5 %; sizes 40 … 200 mm; stacks 75:1.2, 110:3, 125:4.5, 160:7.5, 200:12 L/s; a vent the stack's size.
    /// </summary>
    public static PlumbingSettings Default(string service)
    {
        if (service == Services.Drainage)
            return new(true,
                new() { ["frequency"] = 0.5, ["manning"] = 0.010, ["fill"] = 0.5, ["ventRatio"] = 1 },
                new()
                {
                    ["dischargeBySize"] = [(40, 0.5), (50, 0.8), (75, 1.5), (110, 2.5)],
                    ["minSlope"] = [(75, 2), (110, 1), (200, 0.5)],
                    ["stackCapacity"] = [(75, 1.2), (110, 3), (125, 4.5), (160, 7.5), (200, 12)],
                },
                new() { ["drainSizes"] = [40, 50, 75, 110, 125, 160, 200] });
        var hot = service == Services.HotWater;
        return new(false,
            new()
            {
                ["flowPerUnit"] = 0.1, ["maxVelocity"] = hot ? 1.5 : 2, ["density"] = hot ? 983.2 : 999.7, ["viscosity"] = hot ? 0.474 : 1.306,
                ["roughness"] = 0.007, ["zetaBend"] = 0.5, ["zetaTee"] = 1.5, ["minPressure"] = 100, ["supplyPressure"] = 0,
            },
            new() { ["flowCurve"] = [(1, 0.1), (4, 0.4), (10, 0.63), (20, 0.89), (50, 1.41), (100, 2), (200, 2.83), (500, 4.47), (1000, 6.32)] },
            new() { ["pipeSizes"] = [12, 16, 20, 25, 32, 40, 50, 63, 75, 90, 110] });
    }

    public double this[string key] => numbers[key];
    public IReadOnlyList<(double A, double B)> Table(string key) => tables[key];
    public IReadOnlyList<double> List(string key) => lists[key];

    public JsonObject ToJson()
    {
        var o = new JsonObject();
        foreach (var (k, _, _) in Numbers) o[k] = numbers[k];
        foreach (var k in Tables) o[k] = new JsonArray([.. tables[k].Select(r => (JsonNode)new JsonArray(r.A, r.B))]);
        foreach (var k in Lists) o[k] = new JsonArray([.. lists[k].Select(x => (JsonNode)x)]);
        return o;
    }

    /// <summary>Every key the system's kind has.</summary>
    public IEnumerable<string> Keys => Numbers.Select(x => x.Key).Concat(Tables).Concat(Lists);

    /// <summary>The settings with what a JSON object gives over them; a value out of its range is refused when strict, else kept as Lapin's.</summary>
    public PlumbingSettings With(JsonNode? node, bool strict = false)
    {
        if (node is not JsonObject o) return this;
        var n = new Dictionary<string, double>(numbers);
        foreach (var (k, min, max) in Numbers)
        {
            if (Json.Number(o[k]) is not { } v) continue;
            if (v >= min && v <= max) n[k] = v;
            else if (strict) throw new CommandException($"{k} is between {min} and {max}.");
        }
        var t = new Dictionary<string, IReadOnlyList<(double, double)>>(tables);
        foreach (var k in Tables)
        {
            if (o[k] is not JsonArray rows) continue;
            var list = new List<(double, double)>();
            foreach (var row in rows)
                if (row is JsonArray r && r.Count == 2 && Json.Number(r[0]) is { } a && Json.Number(r[1]) is { } b && a > 0 && b > 0) list.Add((a, b));
                else if (strict) throw new CommandException($"Each row of {k} is two numbers over 0.");
            if (list.Count > 0) t[k] = [.. list.OrderBy(x => x.Item1)];
        }
        var l = new Dictionary<string, IReadOnlyList<double>>(lists);
        foreach (var k in Lists)
        {
            if (o[k] is not JsonArray rows) continue;
            var list = new List<double>();
            foreach (var row in rows)
                if (Json.Number(row) is { } a && a > 0 && a <= 2000) list.Add(a);
                else if (strict) throw new CommandException($"Each of {k} is a size in millimetres over 0.");
            if (list.Count > 0) l[k] = [.. list.Distinct().Order()];
        }
        return new(Drainage, n, t, l);
    }

    /// <summary>A system's settings: Lapin's for its service with the system's own over them.</summary>
    public static PlumbingSettings Of(Entity system) => Default(Systems.Service(system)).With(system.Attrs[Key]);

    /// <summary>The keys a system has left at Lapin's values (shown as indicative).</summary>
    public static List<string> Indicative(Entity system)
    {
        var own = system.Attrs[Key] as JsonObject;
        return [.. Default(Systems.Service(system)).Keys.Where(k => own?[k] == null)];
    }

    // ─── Reading the tables ─────────────────────────────────────────────────

    /// <summary>The value of a table at x, linear between its rows, the first row's slope from 0 under it, the last two's over it.</summary>
    public static double Interpolate(IReadOnlyList<(double X, double Y)> rows, double x)
    {
        if (rows.Count == 0 || x <= 0) return 0;
        if (x <= rows[0].X) return rows[0].Y * x / rows[0].X;
        for (var i = 1; i < rows.Count; i++)
            if (x <= rows[i].X)
            {
                var (x0, y0) = rows[i - 1];
                var (x1, y1) = rows[i];
                return y0 + (y1 - y0) * (x - x0) / (x1 - x0);
            }
        if (rows.Count == 1) return rows[0].Y * x / rows[0].X;
        var (xa, ya) = rows[^2];
        var (xb, yb) = rows[^1];
        return yb + (yb - ya) * (x - xb) / (xb - xa);
    }

    /// <summary>The value of the last row whose key is at or under x (a capacity: a size between rows takes the row under it); 0 under the first.</summary>
    public static double AtOrUnder(IReadOnlyList<(double X, double Y)> rows, double x)
    {
        double y = 0;
        foreach (var r in rows) if (r.X <= x + 1e-9) y = r.Y;
        return y;
    }

    /// <summary>The value of the first row whose key is at or over x (a size takes its row, a size between rows the row over it); the last row's over them all.</summary>
    public static double AtOrOver(IReadOnlyList<(double X, double Y)> rows, double x) =>
        rows.Count == 0 ? 0 : rows.FirstOrDefault(r => r.X >= x - 1e-9, rows[^1]).Y;
}
