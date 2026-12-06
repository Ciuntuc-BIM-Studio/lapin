using System.Globalization;
using System.Text.Json.Nodes;
using Lapin.Model;
using Lapin.Platform;

namespace Lapin.Earth;

/// <summary>
/// A k table of the user's (the „table” Φ method): Φ by slenderness hef/t (rows) and eccentricity e/t (columns), interpolated
/// bilinearly, clamped at its edges. Lapin ships none: a code's table is that code's.
/// </summary>
public sealed record KTable(IReadOnlyList<double> Slenderness, IReadOnlyList<double> Eccentricity, IReadOnlyList<IReadOnlyList<double>> K)
{
    public double At(double lambda, double e)
    {
        static (int, double) Find(IReadOnlyList<double> xs, double x)
        {
            if (xs.Count == 1 || x <= xs[0]) return (0, 0);
            for (var i = 1; i < xs.Count; i++) if (x <= xs[i]) return (i - 1, (x - xs[i - 1]) / (xs[i] - xs[i - 1]));
            return (xs.Count - 2, 1);
        }
        var (i, ti) = Find(Slenderness, lambda);
        var (j, tj) = Find(Eccentricity, e);
        double V(int r, int c) => K[Math.Min(r, K.Count - 1)][Math.Min(c, K[0].Count - 1)];
        var (i1, j1) = (Math.Min(i + 1, Slenderness.Count - 1), Math.Min(j + 1, Eccentricity.Count - 1));
        var a = V(i, j) + (V(i, j1) - V(i, j)) * tj;
        var b = V(i1, j) + (V(i1, j1) - V(i1, j)) * tj;
        return a + (b - a) * ti;
    }

    public JsonObject ToJson() => new()
    {
        ["slenderness"] = new JsonArray(Slenderness.Select(x => (JsonNode)x).ToArray()),
        ["eccentricity"] = new JsonArray(Eccentricity.Select(x => (JsonNode)x).ToArray()),
        ["k"] = new JsonArray(K.Select(r => (JsonNode)new JsonArray(r.Select(x => (JsonNode)x).ToArray())).ToArray()),
    };

    public static KTable Parse(JsonNode? n)
    {
        static List<double> Nums(JsonNode? a, string what) => a is JsonArray arr && arr.Count > 0 && arr.All(x => Json.Number(x) is { } v && double.IsFinite(v) && v >= 0)
            ? arr.Select(x => Json.Number(x)!.Value).ToList() : throw new CommandException($"The k table's {what} are a list of numbers, 0 or more.");
        if (n is not JsonObject o) throw new CommandException("A k table is {slenderness: [...], eccentricity: [...], k: [[...], ...]}.");
        var s = Nums(o["slenderness"], "slenderness values");
        var e = Nums(o["eccentricity"], "eccentricities");
        if (s.Count > 30 || e.Count > 30) throw new CommandException("A k table has at most 30 rows and 30 columns.");
        for (var i = 1; i < s.Count; i++) if (s[i] <= s[i - 1]) throw new CommandException("The k table's slenderness values rise.");
        for (var i = 1; i < e.Count; i++) if (e[i] <= e[i - 1]) throw new CommandException("The k table's eccentricities rise.");
        if (o["k"] is not JsonArray rows || rows.Count != s.Count) throw new CommandException("The k table has a row of k for each slenderness.");
        var k = new List<IReadOnlyList<double>>();
        foreach (var r in rows)
        {
            var row = Nums(r, "k values");
            if (row.Count != e.Count || row.Any(x => x > 1)) throw new CommandException("Each k row has a value from 0 to 1 for each eccentricity.");
            k.Add(row);
        }
        return new KTable(s, e, k);
    }
}

/// <summary>
/// The project's earth checks (docs/plan-earth-buildings.md S1), on the IfcProject (<c>earthDesign</c>), set by
/// <c>earth.setProject</c> (one undo step; null back to the default). Experimental and indicative: the safety format, its factors,
/// the Φ method, the material's E when it gives none (K_E · fc), the stress block, the shear cap, a damp-proof course at the
/// walls' foot, whether a flexural tension counts, and the limits of the prescriptive rules. Lapin ships no code's values: the
/// defaults are Lapin's own round, indicative ones (γM 2.0, K_E 150 from public research's E/fc of rammed earth, α 0.85), every
/// limit is empty until the user gives it from the code they design to.
/// </summary>
public sealed record EarthSettings(
    string Format, double GammaM, double? PhiC, double? PhiV, double? PhiF, double? Fs,
    string PhiMethod, double? SimpleA, double? SimpleB, KTable? Table,
    double KE, double Alpha, double? ShearCap, bool DpcAtFoot, bool UseFt, double? Rho, double? Ea, double? BearingLength, double CrossWallMin,
    IReadOnlyDictionary<string, double> Limits, bool BondBeamRequired)
{
    public const string Key = "earthDesign";
    public static readonly string[] Formats = ["partialFactors", "capacityReduction", "allowable"];
    public static readonly string[] PhiMethods = ["annexG", "simplified", "table"];
    public const double DefaultGammaM = 2.0, DefaultKE = 150, DefaultAlpha = 0.85;

    /// <summary>A number the project may set: its key, range and what it is.</summary>
    public sealed record Spec(string Key, double Min, double Max, string What);

    public static readonly Spec[] Numbers =
    [
        new("gammaM", 1, 10, "the partial factor γM on the material's strengths (partial factors format)"),
        new("phiC", 0.1, 1, "the capacity reduction factor φ in compression (capacity reduction format)"),
        new("phiV", 0.1, 1, "the capacity reduction factor φ in shear"),
        new("phiF", 0.1, 1, "the capacity reduction factor φ in flexure"),
        new("fs", 1, 20, "the safety factor FS: allowable stress = strength / FS (allowable format)"),
        new("simpleA", 0, 1.5, "the simplified method's a in Φs = a − b (hef/t)²"),
        new("simpleB", 0, 0.1, "the simplified method's b in Φs = a − b (hef/t)²"),
        new("KE", 20, 2000, "K_E: E = K_E · fc when the material gives no E"),
        new("alpha", 0.5, 1, "the compressed block's stress as a share α of the design strength"),
        new("shearCap", 0.001, 2, "the cap on the shear strength c + μσ (MPa)"),
        new("rho", 0.3, 2, "the effective height factor ρ: hef = ρ h (empty: 0.75 under a slab, else 1)"),
        new("ea", 0, 0.2, "the accidental eccentricity ea (m; empty: t/30)"),
        new("bearingLength", 0.02, 2, "the bearing length of a bar on the wall (m; empty: the wall's thickness)"),
        new("crossWallMin", 0, 20, "the least length of a wall that braces another (m)"),
    ];

    /// <summary>The prescriptive rules' limits, each a minimum or a maximum, empty (no verdict) until the user gives it.</summary>
    public static readonly (string Key, string Label, string Unit, bool Max, double Lo, double Hi)[] Rules =
    [
        ("thickness", "Thickness", "m", false, 0.01, 3),
        ("ht", "Slenderness h/t", "", true, 1, 100),
        ("lt", "Unsupported length L/t", "", true, 1, 200),
        ("storeys", "Storeys", "", true, 1, 20),
        ("height", "Wall height", "m", true, 0.5, 30),
        ("openingWidth", "Widest opening", "m", true, 0.1, 20),
        ("openingRatio", "Openings over wall length", "", true, 0, 1),
        ("cornerDistance", "Opening to corner", "m", false, 0, 10),
        ("pierWidth", "Pier between openings", "m", false, 0, 10),
        ("wallDensity", "Wall density per direction", "%", false, 0, 100),
        ("plinth", "Plinth height", "m", false, 0, 3),
    ];

    public static EarthSettings Of(IModelView m) => Read(Spatial.Project(m)?.Attrs[Key] as JsonObject);

    static double? Num(JsonObject? o, string k) => o?[k] is JsonNode n && Json.Number(n) is { } v && double.IsFinite(v) ? v : null;
    static bool Flag(JsonObject? o, string k) => o?[k] is JsonValue v && v.TryGetValue<bool>(out var b) && b;

    public static EarthSettings Read(JsonObject? o)
    {
        var limits = new Dictionary<string, double>();
        if (o?["limits"] is JsonObject l)
            foreach (var r in Rules) if (Num(l, r.Key) is { } v) limits[r.Key] = v;
        KTable? table = null;
        try { if (o?["kTable"] is JsonObject t) table = KTable.Parse(t); } catch (CommandException) { }
        string Pick(string k, string[] xs) => (string?)o?[k] is { } v && xs.Contains(v) ? v : xs[0];
        return new(Pick("format", Formats), Num(o, "gammaM") ?? DefaultGammaM, Num(o, "phiC"), Num(o, "phiV"), Num(o, "phiF"), Num(o, "fs"),
            Pick("phiMethod", PhiMethods), Num(o, "simpleA"), Num(o, "simpleB"), table,
            Num(o, "KE") ?? DefaultKE, Num(o, "alpha") ?? DefaultAlpha, Num(o, "shearCap"), Flag(o, "dpcAtFoot"), Flag(o, "useFt"), Num(o, "rho"), Num(o, "ea"),
            Num(o, "bearingLength"), Num(o, "crossWallMin") ?? 0, limits, Flag(o, "bondBeam"));
    }

    /// <summary>
    /// The factor a strength is divided by (partial factors: γM; allowable: FS) or multiplied by (capacity reduction: φ of the
    /// action, „c” compression, „v” shear, „f” flexure), as a multiplier on the strength; null when the format's factor is not given.
    /// </summary>
    public double? Factor(char action) => Format switch
    {
        "capacityReduction" => action switch { 'v' => PhiV, 'f' => PhiF, _ => PhiC },
        "allowable" => Fs is { } fs ? 1 / fs : null,
        _ => 1 / GammaM,
    };

    /// <summary>{…}: the keys given replace the project's, null takes one back to its default. One undo step.</summary>
    public static void Write(ICommandContext ctx, JsonObject a)
    {
        var project = Spatial.Project(ctx.Model) ?? throw new CommandException("The model has no project.");
        var keys = a.Select(x => x.Key).ToList();
        if (keys.Count == 0) throw new CommandException("Say a value: format, phiMethod, kTable, dpcAtFoot, useFt, bondBeam, limits, " + string.Join(", ", Numbers.Select(s => s.Key)) + ".");
        var attrs = project.CloneAttrs();
        var own = attrs[Key] is JsonObject had ? (JsonObject)had.DeepClone() : new JsonObject();
        foreach (var k in keys)
        {
            var v = a[k];
            if (v is null) { own.Remove(k); continue; }
            switch (k)
            {
                case "format": own[k] = (string?)v is { } f && Formats.Contains(f) ? f : throw new CommandException($"The format is one of {string.Join(", ", Formats)}."); break;
                case "phiMethod": own[k] = (string?)v is { } p && PhiMethods.Contains(p) ? p : throw new CommandException($"The Φ method is one of {string.Join(", ", PhiMethods)}."); break;
                case "kTable": own[k] = KTable.Parse(v).ToJson(); break;
                case "dpcAtFoot" or "useFt" or "bondBeam":
                    own[k] = v is JsonValue bv && bv.TryGetValue<bool>(out var b) ? b : throw new CommandException($"{k} is true or false."); break;
                case "limits":
                {
                    if (v is not JsonObject lo) throw new CommandException("The limits are {rule: value}.");
                    var lim = own["limits"] is JsonObject hl ? (JsonObject)hl.DeepClone() : new JsonObject();
                    foreach (var (rk, rv) in lo)
                    {
                        var r = Rules.FirstOrDefault(x => x.Key == rk);
                        if (r.Key == null) throw new CommandException($"„{rk}” is not a rule: {string.Join(", ", Rules.Select(x => x.Key))}.");
                        if (rv is null) { lim.Remove(rk); continue; }
                        if (Json.Number(rv) is not { } x || !double.IsFinite(x) || x < r.Lo || x > r.Hi)
                            throw new CommandException($"{r.Label}'s limit is a number from {r.Lo.ToString(CultureInfo.InvariantCulture)} to {r.Hi.ToString(CultureInfo.InvariantCulture)}.");
                        lim[rk] = x;
                    }
                    if (lim.Count > 0) own["limits"] = lim; else own.Remove("limits");
                    break;
                }
                default:
                {
                    var spec = Numbers.FirstOrDefault(s => s.Key == k) ?? throw new CommandException($"„{k}” is not an earth design value.");
                    if (Json.Number(v) is not { } x || !double.IsFinite(x) || x < spec.Min || x > spec.Max)
                        throw new CommandException($"{char.ToUpperInvariant(spec.What[0])}{spec.What[1..]} is a number from {spec.Min.ToString(CultureInfo.InvariantCulture)} to {spec.Max.ToString(CultureInfo.InvariantCulture)}.");
                    own[k] = x;
                    break;
                }
            }
        }
        attrs.Remove(Key);
        if (own.Count > 0) attrs[Key] = own;
        ctx.Replace(project.With(attrs: attrs));
    }

    public static JsonObject ToJson(IModelView m) => new()
    {
        ["project"] = (Spatial.Project(m)?.Attrs[Key] as JsonObject)?.DeepClone(),
        ["experimental"] = true, ["indicative"] = true, ["notice"] = EarthMaterial.Notice,
        ["defaults"] = new JsonObject { ["format"] = Formats[0], ["phiMethod"] = PhiMethods[0], ["gammaM"] = DefaultGammaM, ["KE"] = DefaultKE, ["alpha"] = DefaultAlpha, ["crossWallMin"] = 0 },
        ["formats"] = new JsonArray(Formats.Select(x => (JsonNode)x).ToArray()),
        ["phiMethods"] = new JsonArray(PhiMethods.Select(x => (JsonNode)x).ToArray()),
        ["numbers"] = new JsonArray(Numbers.Select(s => (JsonNode)new JsonObject { ["key"] = s.Key, ["min"] = s.Min, ["max"] = s.Max, ["what"] = s.What }).ToArray()),
        ["rules"] = new JsonArray(Rules.Select(r => (JsonNode)new JsonObject { ["key"] = r.Key, ["label"] = r.Label, ["unit"] = r.Unit, ["max"] = r.Max, ["min"] = r.Lo, ["hi"] = r.Hi }).ToArray()),
        ["techniques"] = EarthMaterial.TechniquesJson(),
    };
}
