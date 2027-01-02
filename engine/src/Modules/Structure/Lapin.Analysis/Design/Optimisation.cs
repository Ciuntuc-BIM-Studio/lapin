using System.Globalization;
using System.Text.Json.Nodes;
using System.Text.RegularExpressions;
using Lapin.Model;
using Lapin.Platform;

namespace Lapin.Analysis.Design;

/// <summary>
/// The section optimisation loop, stage O1 (docs/plan-fem-optimization.md §3, §7): every checked bar, slab and wall classed in
/// the project's utilisation bands, undersized (η over 1), tight, economic or oversized, with the check that governs and why.
/// Concrete is read by its reinforcement ratio as well: As,min governing or a ratio under the economic band marks it oversized,
/// x/d over the limit (compression steel needed) undersized. Derived from the design run on every ask, never stored;
/// indicative, the resizing is the engineer's.
/// </summary>
public static class Bands
{
    public const string Undersized = "undersized";
    public const string Tight = "tight";
    public const string Economic = "economic";
    public const string Oversized = "oversized";
    /// <summary>Nothing complete to class it by (a column without its axial check, a slab too shallow for its bars).</summary>
    public const string Unverified = "unverified";
    /// <summary>The bands in the order the table lists them: undersized first.</summary>
    public static readonly string[] All = [Undersized, Tight, Economic, Oversized, Unverified];

    /// <summary>How much a band says about an element made of pieces: the piece that asks most decides (a beam one piece of which fails is undersized).</summary>
    public static int Severity(string band) => band switch { Undersized => 5, Unverified => 4, Tight => 3, Economic => 2, Oversized => 1, _ => 0 };
}

/// <summary>A band's utilisation limits: oversized under <see cref="Low"/>, tight over <see cref="High"/> (and undersized over 1).</summary>
public sealed record BandLimits(double Low, double High);

/// <summary>A concrete kind's economic band of the reinforcement ratio, in per cent (beams 0.8–1.5 %, columns 1.0–2.5 %, slabs 0.3–0.6 %).</summary>
public sealed record RatioBand(double Min, double Max);

/// <summary>
/// What a concrete member's or surface's steel says of its section: the ratio ρ (a fraction: a beam's tension face over b·d, a
/// column's bars over Ac, a slab's largest layer over a metre's d), its As,min, whether the minimum governs, and whether the
/// section needs compression steel (K &gt; K′: x/d over its limit). <see cref="RatioKind"/> is the kind whose ratio band it takes.
/// </summary>
public sealed record ConcreteReading(double Ratio, double AsMin, bool MinimumGoverns, bool CompressionSteel, string RatioKind);

/// <summary>An element's band, the reason's code (for the interface's words), the reason in English and the band of ρ it was read against.</summary>
public sealed record Classed(string Band, string Reason, string Why);

/// <summary>
/// The project's bands (<c>analysisDesign.optimisation</c>, set by <c>analysis.setDesign {optimisation: {...}}</c>, one undo step):
/// <c>low</c> and <c>high</c> (0.60 and 0.95 by default), the same for a material, a kind or a material's kind (<c>steel</c>,
/// <c>column</c>, <c>concrete.beam</c>: {low, high}, the most specific winning), the reinforcement bands by kind
/// (<c>reinforcement: {beam: {min, max}}</c>, per cent) and what the proposals will minimise (<c>criterion</c>: cost or mass).
/// A value set to null goes back to the default. Indicative values, the offices' practice.
/// </summary>
public sealed class OptimisationSettings
{
    public const string Key = "optimisation";
    /// <summary>An element's (or a type's) own flag: classed, but never proposed for resizing.</summary>
    public const string LockKey = "optimisationLock";
    public const double DefaultLow = 0.60, DefaultHigh = 0.95;
    public static readonly string[] Kinds = ["beam", "column", "slab", "wall"];
    public static readonly string[] Criteria = ["cost", "mass"];
    public static readonly IReadOnlyDictionary<string, RatioBand> DefaultRatios = new Dictionary<string, RatioBand>
    {
        ["beam"] = new(0.8, 1.5), ["column"] = new(1.0, 2.5), ["slab"] = new(0.3, 0.6),
    };
    static readonly Regex KeyPattern = new("^[a-zA-Z]+(\\.[a-zA-Z]+)?$");

    readonly JsonObject _own;
    OptimisationSettings(JsonObject own) => _own = own;

    public static OptimisationSettings Of(JsonObject? project) => new(project?[Key] as JsonObject ?? new JsonObject());

    static double? Num(JsonNode? o, string key) => o is JsonObject j ? DesignSettings.Num(j, key) : null;

    /// <summary>The limits for a material's kind: each of low and high from the most specific entry that gives it (material.kind, kind, material, the project), else the default.</summary>
    public BandLimits Limits(string material, string kind)
    {
        JsonNode?[] scopes = [_own[$"{material}.{kind}"], _own[kind], _own[material]];
        double Pick(string k, double d) => scopes.Select(s => Num(s, k)).FirstOrDefault(v => v != null) ?? Num(_own, k) ?? d;
        return new BandLimits(Pick("low", DefaultLow), Pick("high", DefaultHigh));
    }

    /// <summary>A kind's band of ρ (per cent): the project's own, else the default (none for walls).</summary>
    public RatioBand? Ratio(string kind)
    {
        var own = (_own["reinforcement"] as JsonObject)?[kind];
        DefaultRatios.TryGetValue(kind, out var d);
        var min = Num(own, "min") ?? d?.Min;
        var max = Num(own, "max") ?? d?.Max;
        return min is { } a && max is { } b ? new RatioBand(a, b) : null;
    }

    public string Criterion => (string?)_own["criterion"] is { } c && Criteria.Contains(c) ? c : Criteria[0];

    // ── What the proposals may change (O2): docs/plan-fem-optimization.md §4, §10 answers 4–7, 9 ──

    /// <summary>The keys that are not a scope's band limits.</summary>
    static readonly string[] NotLimits = ["low", "high", "reinforcement", "criterion", "scope", "parameters", "families", "grades", "sizes"];
    public static readonly string[] Scopes = ["element", "type"];
    /// <summary>The parameters a proposal may change on a steel or timber bar: its section (profile, b × h) and its material's grade.</summary>
    public static readonly string[] BarParameters = ["section", "material"];
    /// <summary>The grade lists: steel (EN 10025), solid timber (EN 338) and glued laminated (EN 14080).</summary>
    public static readonly string[] GradeSets = ["steel", "timber", "glulam"];
    public static readonly IReadOnlyDictionary<string, string[]> DefaultGrades = new Dictionary<string, string[]>
    {
        ["steel"] = ["S235", "S275", "S355", "S460"],
        ["timber"] = ["C16", "C18", "C20", "C22", "C24", "C27", "C30"],
        ["glulam"] = ["GL24h", "GL28h", "GL30h", "GL32h"],
    };
    /// <summary>The market sizes of timber (metres): solid in 20 mm steps, glued laminated in 40 mm lamellae (indicative, the project's list wins).</summary>
    public static readonly string[] SizeSets = ["timber", "glulam"];
    static double[] Steps(double from, double to, double step) => Enumerable.Range(0, (int)Math.Round((to - from) / step) + 1).Select(i => Math.Round(from + i * step, 4)).ToArray();
    public static readonly IReadOnlyDictionary<string, (double[] Widths, double[] Depths)> DefaultSizes = new Dictionary<string, (double[], double[])>
    {
        ["timber"] = (Steps(0.06, 0.24, 0.02), Steps(0.08, 0.32, 0.02)),
        ["glulam"] = (Steps(0.08, 0.24, 0.02), Steps(0.12, 1.2, 0.04)),
    };

    static JsonArray Strings(IEnumerable<string> xs) => new(xs.Select(x => (JsonNode)x).ToArray());
    static JsonArray Nums(IEnumerable<double> xs) => new(xs.Select(x => (JsonNode)x).ToArray());
    static string[]? StringList(JsonNode? n) => n is JsonArray a ? a.Select(x => (string?)x).OfType<string>().Where(x => x.Trim().Length > 0).Select(x => x.Trim()).ToArray() : null;

    /// <summary>Whether a proposal is made per element (the default, answer 5) or per type, its most loaded element governing.</summary>
    public string Scope => (string?)_own["scope"] is { } c && Scopes.Contains(c) ? c : Scopes[0];

    /// <summary>What a proposal may change on a material's bars: the project's list (by material, or for all), else the section and the grade.</summary>
    public string[] Parameters(string material) =>
        StringList(_own["parameters"] is JsonObject o ? o[material] : _own["parameters"]) ?? BarParameters;

    /// <summary>The profile families a kind's bars may take (column: HEA, HEB); null: their own family only (answer 7).</summary>
    public string[]? Families(string kind) => StringList((_own["families"] as JsonObject)?[kind]) is { Length: > 0 } f ? f : null;

    /// <summary>The grades a proposal may choose among, by list (steel, timber, glulam).</summary>
    public string[] Grades(string set) => StringList((_own["grades"] as JsonObject)?[set]) is { Length: > 0 } g ? g : DefaultGrades[set];

    /// <summary>The market sizes of timber, by list (timber: solid, glulam), metres.</summary>
    public (double[] Widths, double[] Depths) Sizes(string set)
    {
        var d = DefaultSizes[set];
        var own = (_own["sizes"] as JsonObject)?[set] as JsonObject;
        double[]? L(string k) => own?[k] is JsonArray a ? a.Select(Json.Number).OfType<double>().Where(v => v > 0).OrderBy(v => v).ToArray() is { Length: > 0 } x ? x : null : null;
        return (L("widths") ?? d.Widths, L("depths") ?? d.Depths);
    }

    /// <summary>The thresholds in use: the project's, each entry it gives, the reinforcement bands and the defaults.</summary>
    public JsonObject ToJson()
    {
        var p = Limits("", "");
        var entries = new JsonObject();
        foreach (var (k, v) in _own)
            if (!NotLimits.Contains(k) && v is JsonObject)
            {
                var parts = k.Split('.');
                var l = parts.Length == 2 ? Limits(parts[0], parts[1]) : Kinds.Contains(k) ? Limits("", k) : Limits(k, "");
                entries[k] = new JsonObject { ["low"] = l.Low, ["high"] = l.High };
            }
        var ratios = new JsonObject();
        foreach (var k in Kinds)
            if (Ratio(k) is { } r) ratios[k] = new JsonObject { ["min"] = r.Min, ["max"] = r.Max };
        return new JsonObject
        {
            ["undersized"] = 1.0, ["low"] = p.Low, ["high"] = p.High, ["limits"] = entries, ["reinforcement"] = ratios, ["criterion"] = Criterion,
            ["scope"] = Scope, ["parameters"] = new JsonObject(new[] { "steel", "timber" }.Select(x => KeyValuePair.Create(x, (JsonNode?)Strings(Parameters(x))))),
            ["families"] = new JsonObject(Kinds.Where(k => Families(k) != null).Select(k => KeyValuePair.Create(k, (JsonNode?)Strings(Families(k)!)))),
            ["grades"] = new JsonObject(GradeSets.Select(g => KeyValuePair.Create(g, (JsonNode?)Strings(Grades(g))))),
            ["sizes"] = new JsonObject(SizeSets.Select(g => KeyValuePair.Create(g, (JsonNode?)new JsonObject { ["widths"] = Nums(Sizes(g).Widths), ["depths"] = Nums(Sizes(g).Depths) }))),
            ["own"] = _own.DeepClone(),
            ["defaults"] = new JsonObject
            {
                ["low"] = DefaultLow, ["high"] = DefaultHigh, ["criterion"] = Criteria[0],
                ["reinforcement"] = new JsonObject(DefaultRatios.Select(x => KeyValuePair.Create(x.Key, (JsonNode?)new JsonObject { ["min"] = x.Value.Min, ["max"] = x.Value.Max }))),
            },
        };
    }

    /// <summary>
    /// The project's own settings with <paramref name="value"/> merged in: an object merges key by key, null removes (the whole
    /// setting, an entry or one value). Refuses values out of range and limits that leave no economic band.
    /// </summary>
    public static JsonObject? Merge(JsonObject? had, JsonNode? value)
    {
        if (value is null) return null;
        if (value is not JsonObject v) throw new CommandException("optimisation is an object: {low, high, criterion, reinforcement: {beam: {min, max}}, steel: {low, high}, …}, or null for the defaults.");
        var own = had?.DeepClone() as JsonObject ?? new JsonObject();
        static double Fraction(JsonNode? n, string what)
        {
            if (Json.Number(n) is not { } x || !double.IsFinite(x) || x <= 0 || x > 1) throw new CommandException($"The {what} is a utilisation over 0 and up to 1.");
            return x;
        }
        static void Limits(JsonObject into, JsonNode? n, string scope)
        {
            foreach (var (k, x) in n as JsonObject ?? throw new CommandException($"„{scope}” takes {{low, high}}, or null."))
            {
                if (k is not ("low" or "high")) throw new CommandException($"„{scope}” takes low and high only, not „{k}”.");
                if (x is null) into.Remove(k); else into[k] = Fraction(x, $"{scope} {k} limit");
            }
        }
        foreach (var (k, x) in v)
        {
            switch (k)
            {
                case "low" or "high":
                    if (x is null) own.Remove(k); else own[k] = Fraction(x, $"{k} limit");
                    break;
                case "criterion":
                    if (x is null) own.Remove(k);
                    else if (x is JsonValue jv && jv.TryGetValue<string>(out var s) && Criteria.Contains(s)) own[k] = s;
                    else throw new CommandException("The criterion is cost or mass.");
                    break;
                case "scope":
                    if (x is null) own.Remove(k);
                    else if (x is JsonValue sv && sv.TryGetValue<string>(out var sc) && Scopes.Contains(sc)) own[k] = sc;
                    else throw new CommandException("The scope is element or type.");
                    break;
                case "parameters":
                {
                    if (x is null) { own.Remove(k); break; }
                    static JsonArray Params(JsonNode? n, string what)
                    {
                        var l = StringList(n) ?? throw new CommandException($"{what} is a list of the parameters a proposal may change: {string.Join(", ", BarParameters)}.");
                        if (l.FirstOrDefault(p => !BarParameters.Contains(p)) is { } bad) throw new CommandException($"„{bad}” is not a parameter a proposal changes on a bar: {string.Join(", ", BarParameters)}.");
                        return Strings(l.Distinct());
                    }
                    if (x is JsonObject po)
                    {
                        var r = own[k] as JsonObject ?? new JsonObject();
                        foreach (var (mat, l) in po)
                        {
                            if (mat is not ("steel" or "timber")) throw new CommandException($"The parameters are set for steel or timber, not „{mat}”.");
                            if (l is null) r.Remove(mat); else r[mat] = Params(l, $"parameters.{mat}");
                        }
                        if (r.Count > 0) own[k] = r; else own.Remove(k);
                    }
                    else own[k] = Params(x, "parameters");
                    break;
                }
                case "families" or "grades":
                {
                    if (x is null) { own.Remove(k); break; }
                    var r = own[k] as JsonObject ?? new JsonObject();
                    var keys = k == "families" ? Kinds : GradeSets;
                    foreach (var (key, l) in x as JsonObject ?? throw new CommandException($"{k} takes {{{string.Join(" | ", keys)}: [names]}}."))
                    {
                        if (!keys.Contains(key)) throw new CommandException($"{k} are given for {string.Join(", ", keys)}, not „{key}”.");
                        if (l is null) { r.Remove(key); continue; }
                        var names = StringList(l) ?? throw new CommandException($"{k}.{key} is a list of names.");
                        if (names.Length == 0) r.Remove(key); else r[key] = Strings(names.Distinct(StringComparer.OrdinalIgnoreCase));
                    }
                    if (r.Count > 0) own[k] = r; else own.Remove(k);
                    break;
                }
                case "sizes":
                {
                    if (x is null) { own.Remove(k); break; }
                    var r = own[k] as JsonObject ?? new JsonObject();
                    foreach (var (set, v2) in x as JsonObject ?? throw new CommandException("sizes takes {timber | glulam: {widths, depths}} in metres."))
                    {
                        if (!SizeSets.Contains(set)) throw new CommandException($"The sizes are timber's or glulam's, not „{set}”.");
                        if (v2 is null) { r.Remove(set); continue; }
                        var b = r[set] as JsonObject ?? new JsonObject();
                        foreach (var (dim, l) in v2 as JsonObject ?? throw new CommandException($"sizes.{set} takes {{widths, depths}} in metres."))
                        {
                            if (dim is not ("widths" or "depths")) throw new CommandException($"sizes.{set} takes widths and depths, not „{dim}”.");
                            if (l is null) { b.Remove(dim); continue; }
                            var vals = (l as JsonArray ?? throw new CommandException($"sizes.{set}.{dim} is a list of sizes in metres.")).Select(Json.Number).ToList();
                            if (vals.Count == 0 || vals.Any(v => v is not (> 0 and < 5))) throw new CommandException($"sizes.{set}.{dim} are sizes in metres, over 0 and under 5.");
                            b[dim] = Nums(vals.Select(v => v!.Value).Distinct().OrderBy(v => v));
                        }
                        if (b.Count > 0) r[set] = b; else r.Remove(set);
                    }
                    if (r.Count > 0) own[k] = r; else own.Remove(k);
                    break;
                }
                case "reinforcement":
                {
                    if (x is null) { own.Remove(k); break; }
                    var r = own[k] as JsonObject ?? new JsonObject();
                    foreach (var (kind, band) in x as JsonObject ?? throw new CommandException("reinforcement takes {beam | column | slab | wall: {min, max}} in per cent."))
                    {
                        if (!Kinds.Contains(kind)) throw new CommandException($"The reinforcement bands are a beam's, a column's, a slab's or a wall's, not „{kind}”.");
                        if (band is null) { r.Remove(kind); continue; }
                        var b = r[kind] as JsonObject ?? new JsonObject();
                        foreach (var (mk, mv) in band as JsonObject ?? throw new CommandException($"reinforcement.{kind} takes {{min, max}} in per cent."))
                        {
                            if (mk is not ("min" or "max")) throw new CommandException($"reinforcement.{kind} takes min and max only, not „{mk}”.");
                            if (mv is null) { b.Remove(mk); continue; }
                            if (Json.Number(mv) is not { } pc || !double.IsFinite(pc) || pc < 0 || pc > 10) throw new CommandException("A reinforcement ratio is a percentage from 0 to 10.");
                            b[mk] = pc;
                        }
                        if (b.Count > 0) r[kind] = b; else r.Remove(kind);
                    }
                    if (r.Count > 0) own[k] = r; else own.Remove(k);
                    break;
                }
                default:
                {
                    if (!KeyPattern.IsMatch(k) || (k.Contains('.') && !Kinds.Contains(k.Split('.')[1])))
                        throw new CommandException($"„{k}” is not an optimisation setting: low, high, criterion, reinforcement, a material (steel), a kind ({string.Join(", ", Kinds)}) or a material's kind (concrete.beam).");
                    if (x is null) { own.Remove(k); break; }
                    var e = own[k] as JsonObject ?? new JsonObject();
                    Limits(e, x, k);
                    if (e.Count > 0) own[k] = e; else own.Remove(k);
                    break;
                }
            }
        }
        // Every scope must leave an economic band: low under high, as each resolves.
        var check = new OptimisationSettings(own);
        foreach (var (k, _) in own)
        {
            if (NotLimits.Contains(k) && k is not ("low" or "high")) continue;
            var parts = k.Split('.');
            var l = k is "low" or "high" ? check.Limits("", "") : parts.Length == 2 ? check.Limits(parts[0], parts[1]) : Kinds.Contains(k) ? check.Limits("", k) : check.Limits(k, "");
            if (l.Low >= l.High) throw new CommandException($"The oversized limit ({l.Low.ToString(CultureInfo.InvariantCulture)}) must be under the tight one ({l.High.ToString(CultureInfo.InvariantCulture)}){(k is "low" or "high" ? "" : $" for „{k}”")}.");
        }
        foreach (var kind in Kinds)
            if (check.Ratio(kind) is { } r && r.Min >= r.Max) throw new CommandException($"A {kind}'s reinforcement band must have its min under its max.");
        return own.Count > 0 ? own : null;
    }
}

/// <summary>The classing itself (pure: the numbers in, the band out) and the engine's report.</summary>
public static class Optimisation
{
    static string F(double v, string fmt = "0.00") => v.ToString(fmt, CultureInfo.InvariantCulture);

    /// <summary>The reinforcement checks: their utilisation is the steel over As,max, not a reserve, so ρ reads the section instead.</summary>
    static readonly string[] SteelRatioChecks = ["concrete.bending", "concrete.column", "concrete.shellBars"];

    /// <summary>
    /// An element's band. <paramref name="u"/> is its governing utilisation, <paramref name="done"/> whether it was verified;
    /// <paramref name="concrete"/> what its steel says and <paramref name="ratio"/> the band of ρ (per cent) for its kind, if any.
    /// In order: not verified; over 1 (undersized); compression steel needed (undersized); over high (tight); for concrete with a
    /// band of ρ, a governing check other than the steel's holding it at or above low (economic), As,min governing or ρ under the
    /// band (oversized), ρ over the band (tight), else economic; for the rest, under low oversized, else economic.
    /// </summary>
    public static Classed Classify(double u, bool done, Check? governing, ConcreteReading? concrete, BandLimits limits, RatioBand? ratio)
    {
        var name = governing?.Name ?? "the checks";
        if (u > 1 + 1e-9) return new(Bands.Undersized, "fails", $"{name} fails: η {F(u)} > 1.00.");
        if (!done) return new(Bands.Unverified, "unverified", $"{name} is not verified, so the section cannot be classed.");
        if (concrete is { CompressionSteel: true })
            return new(Bands.Undersized, "compressionSteel", "x/d over its limit (K > K′): the section needs compression steel; a deeper or wider section does without.");
        if (u > limits.High + 1e-9) return new(Bands.Tight, "tight", $"{name} at η {F(u)}, over {F(limits.High)}: it passes with no reserve.");
        if (concrete is { } c && ratio is { } band)
        {
            var pc = c.Ratio * 100;
            var steelGoverns = governing == null || SteelRatioChecks.Contains(governing.Key);
            if (!steelGoverns && u >= limits.Low - 1e-9)
                return new(Bands.Economic, "governedOther", $"{name} holds the section at η {F(u)} (ρ {F(pc)} %).");
            if (c.MinimumGoverns)
                return new(Bands.Oversized, "minimumSteel", $"As,min governs (ρ {F(pc)} %, band {F(band.Min, "0.0#")}–{F(band.Max, "0.0#")} %): the section is larger than its forces need.");
            if (pc < band.Min - 1e-9)
                return new(Bands.Oversized, "ratioLow", $"ρ {F(pc)} % under the economic band {F(band.Min, "0.0#")}–{F(band.Max, "0.0#")} %: the section is larger than its forces need.");
            if (pc > band.Max + 1e-9)
                return new(Bands.Tight, "ratioHigh", $"ρ {F(pc)} % over the economic band {F(band.Min, "0.0#")}–{F(band.Max, "0.0#")} %: heavily reinforced; a larger section needs less steel.");
            return new(Bands.Economic, "ratioEconomic", $"ρ {F(pc)} % within the economic band {F(band.Min, "0.0#")}–{F(band.Max, "0.0#")} %.");
        }
        if (u < limits.Low - 1e-9) return new(Bands.Oversized, "low", $"{name} at η {F(u)}, under {F(limits.Low)}: a lighter section could carry it.");
        return new(Bands.Economic, "economic", $"{name} at η {F(u)}, within {F(limits.Low)}–{F(limits.High)}.");
    }

    /// <summary>A concrete beam's or column's reading from its checks and the steel it needs; null where the checks give none (not verified).</summary>
    public static ConcreteReading? ReadBar(ConcreteMember m, IReadOnlyList<Check> checks, Required? need)
    {
        if (need == null) return null;
        static double? Val(Check? c, string name) => c?.Values.Where(v => v.Name == name).Select(v => (double?)v.Value).FirstOrDefault();
        if (m.Column)
        {
            var col = checks.FirstOrDefault(c => c.Key == "concrete.column");
            if (col is not { Done: true } || Val(col, "As,min") is not { } asMinCm2) return null;
            var asMin = asMinCm2 * 1e-4;
            return new ConcreteReading(need.Total / m.Ac, asMin, need.Total <= asMin * (1 + 1e-6), false, "column");
        }
        var d = m.H - m.C.Edge;
        if (d <= 1e-6) return null;
        var bending = checks.FirstOrDefault(c => c.Key == "concrete.bending");
        var asMinB = ConcreteDesign.MinAs(m.B, d, m.C);
        var face = Math.Max(need.Bottom, need.Top);
        var k = Val(bending, "K");
        var kp = Val(bending, "K'");
        return new ConcreteReading(face / (m.B * d), asMinB, face <= asMinB * (1 + 1e-6), k is { } a && kp is { } b && a > b + 1e-9, "beam");
    }

    /// <summary>A row of the report: an element (its pieces' worst), its band and what it was classed by.</summary>
    public sealed record Row(string Id, string SourceId, string Name, string? TypeId, string? TypeName, string Material, string? Grade, string Kind, string? StoreyId,
        int Pieces, double Utilisation, Check? Governing, ConcreteReading? Concrete, BandLimits Limits, RatioBand? RatioBand, Classed Classed, bool Locked);

    /// <summary>Whether the element or its type is locked against resizing.</summary>
    public static bool Locked(IModelView m, string sourceId, string? typeId) =>
        IsLocked(DesignSettings.Element(m, sourceId)) || (typeId != null && IsLocked(DesignSettings.Element(m, typeId)));
    static bool IsLocked(JsonObject? own) => own?[OptimisationSettings.LockKey] is JsonValue v && v.TryGetValue<bool>(out var b) && b;

    /// <summary>Every checked element classed, by element (its pieces' most demanding); undersized first, the most loaded first within a band.</summary>
    public static List<Row> Rows(DesignRun run, IModelView m)
    {
        var settings = OptimisationSettings.Of(DesignSettings.Project(m));
        var pieces = new List<(string Id, string SourceId, string Name, string Material, string? Grade, string Kind, string? StoreyId, double U, Check? Gov, bool Done, ConcreteReading? Concrete)>();
        foreach (var x in run.Members)
            pieces.Add((x.Id, x.SourceId, x.Name, x.Material, x.Grade, x.Kind, x.StoreyId, x.Utilisation, x.Governing, x.Governing is { Done: true }, x.Concrete));
        foreach (var x in run.Surfaces)
            pieces.Add((x.Group, x.SourceId, x.Name, x.Material, null, x.Kind, x.StoreyId, double.IsFinite(x.Utilisation) ? x.Utilisation : 999, x.Governing, x.Done, x.Concrete));
        foreach (var x in run.Walls.Where(w => run.WallIsChecked(w.Material)))
            pieces.Add((x.Group, x.SourceId, x.Name, x.Material, null, "wall", x.StoreyId, x.Utilisation, x.Governing, x.Governing is { Done: true }, null));
        var rows = new List<Row>();
        foreach (var g in pieces.GroupBy(p => p.SourceId))
        {
            var classed = g.Select(p =>
            {
                var limits = settings.Limits(p.Material, p.Kind);
                var band = p.Concrete is { } c ? settings.Ratio(c.RatioKind) : null;
                return (P: p, Limits: limits, Band: band, C: Classify(p.U, p.Done, p.Gov, p.Concrete, limits, band));
            }).ToList();
            var w = classed.OrderByDescending(x => Bands.Severity(x.C.Band)).ThenByDescending(x => x.P.U).First();
            var type = Types.Of(m, g.Key);
            rows.Add(new Row(w.P.Id, g.Key, w.P.Name, type?.Id, type?.Name, w.P.Material, w.P.Grade, w.P.Kind, w.P.StoreyId, g.Count(), w.P.U, w.P.Gov, w.P.Concrete,
                w.Limits, w.Band, w.C, Locked(m, g.Key, type?.Id)));
        }
        return rows.OrderBy(r => Array.IndexOf(Bands.All, r.Classed.Band)).ThenByDescending(r => r.Utilisation).ThenBy(r => r.Name, StringComparer.Ordinal).ToList();
    }

    /// <summary>
    /// What a proposal (O2 on) may change to move the element out of its band, as the parameters it will list as {parameter, from,
    /// to} (docs/plan-fem-optimization.md §4): <c>section</c> (dimensions, profile, thickness), <c>material</c> (its class or grade),
    /// <c>reinforcement</c> (the bars: diameter and count), <c>reinforcement.stirrups</c> (diameter and spacing). None for an
    /// element in the economic band or not verified.
    /// </summary>
    public static string[] Drivers(string band, string reason, string material, string? governing)
    {
        if (band is Bands.Economic or Bands.Unverified) return [];
        if (material != "concrete") return ["section", "material"];
        return reason switch
        {
            "minimumSteel" or "ratioLow" or "compressionSteel" => ["section", "material"],
            "ratioHigh" => ["section", "material", "reinforcement"],
            _ => governing switch
            {
                "concrete.shear" or "concrete.torsion" or "concrete.stirrupsProvided" or "concrete.joint" => ["section", "reinforcement.stirrups"],
                "concrete.crack" or "concrete.crackTable" or "concrete.barsProvided" or "concrete.anchorage" or "concrete.lap" => ["reinforcement"],
                "concrete.deflection" or "concrete.deflectionCalc" or "concrete.fire" => ["section", "reinforcement"],
                _ => ["section", "material", "reinforcement"],
            },
        };
    }

    static double R(double v, int digits = 4) => double.IsFinite(v) ? Math.Round(v, digits) : 999;

    /// <summary>
    /// <c>analysis.optimisation {storeyId?, material?}</c>: {bands (the thresholds used), members: [{id, sourceId, name, typeId,
    /// typeName, material, grade, kind, storeyId, pieces, band, utilisation, governing, ratio?: {value, min, max, minimum} (per cent),
    /// limits: {low, high}, reason, why, locked, drivers (what a proposal may change: section, material, reinforcement,
    /// reinforcement.stirrups)}], totals: {count, undersized, tight, economic, oversized, unverified}, notes, indicative}. Each steel or
    /// timber member carries its <c>current</c> {section, material, grade, family, set, mass}; with proposals asked (O2, <see cref="Proposals"/>)
    /// also its <c>proposal</c> {changes: [{parameter, from, to}], …} or <c>noProposal</c>, beside these, without changing them.
    /// </summary>
    public static JsonObject Json(DesignRun run, IModelView m, string? material, string? storeyId) => Json(run, null, m, material, storeyId, false, null);

    /// <summary>
    /// The report with O2's proposals when <paramref name="proposals"/> is asked (and a query context given): each row's <c>current</c>
    /// ({section, material, grade, mass, cost}) always, and for a steel or timber bar out of the economic band its <c>proposal</c>
    /// ({changes: [{parameter, from, to}], utilisation (rechecked), estimate, governing, band, mass, cost, reason, why, scope, section, grade,
    /// family}) or <c>noProposal</c> ({reason, why}); the pickers' <c>choices</c>, the totals before and after, the currency and the time.
    /// Without it the classing alone, as O1 (the fast path: no what-if runs).
    /// </summary>
    public static JsonObject Json(DesignRun run, IQueryContext? q, IModelView m, string? material, string? storeyId, bool proposals, string? scope)
    {
        var settings = OptimisationSettings.Of(DesignSettings.Project(m));
        var rows = run.OptimisationRows(m).Where(r => (material == null || r.Material == material) && (storeyId == null || r.StoreyId == storeyId)).ToList();
        var theScope = scope is { } sc0 && OptimisationSettings.Scopes.Contains(sc0) ? sc0 : settings.Scope;
        var made = proposals && q != null && run.Ok ? run.ProposalsFor(q, theScope) : null;
        var masses = Design.Proposals.Masses(run.Run, m);
        var frames = new Dictionary<string, Lapin.Platform.Analysis.AFrame>();
        foreach (var f in run.Run.Problem.Frames) frames.TryAdd(f.Source.SourceId, f);
        var totals = new JsonObject { ["count"] = rows.Count };
        foreach (var b in Bands.All) totals[b] = rows.Count(r => r.Classed.Band == b);
        var notes = new List<string>
        {
            "The bands are indicative, an office's practice: η over 1 undersized, over the tight limit tight, under the oversized limit oversized. Concrete is read by its reinforcement ratio too (As,min governing or ρ under its band: oversized; x/d over its limit: undersized). The resizing is the engineer's.",
        };
        if (rows.Any(r => r.Locked)) notes.Add("Locked elements are classed but never proposed for resizing.");
        if (run.Footings.Count > 0) notes.Add("Footings are not classed: their base follows the soil, not the checks alone.");
        var o = new JsonObject
        {
            ["indicative"] = true, ["ok"] = run.Ok, ["bands"] = settings.ToJson(),
            ["members"] = new JsonArray(rows.Select(r => (JsonNode)new JsonObject
            {
                ["id"] = r.Id, ["sourceId"] = r.SourceId, ["name"] = r.Name, ["typeId"] = r.TypeId, ["typeName"] = r.TypeName, ["material"] = r.Material, ["grade"] = r.Grade,
                ["kind"] = r.Kind, ["storeyId"] = r.StoreyId, ["pieces"] = r.Pieces, ["band"] = r.Classed.Band, ["utilisation"] = R(r.Utilisation),
                ["governing"] = r.Governing == null ? null : new JsonObject
                {
                    ["key"] = r.Governing.Key, ["name"] = r.Governing.Name, ["clause"] = r.Governing.Clause, ["combination"] = r.Governing.Combination,
                    ["combinationName"] = r.Governing.CombinationName, ["utilisation"] = R(r.Governing.Utilisation),
                },
                ["ratio"] = r.Concrete is { } c ? new JsonObject
                {
                    ["value"] = R(c.Ratio * 100, 3), ["min"] = r.RatioBand?.Min, ["max"] = r.RatioBand?.Max, ["minimum"] = c.MinimumGoverns, ["compressionSteel"] = c.CompressionSteel,
                } : null,
                ["limits"] = new JsonObject { ["low"] = r.Limits.Low, ["high"] = r.Limits.High },
                ["reason"] = r.Classed.Reason, ["why"] = r.Classed.Why, ["locked"] = r.Locked,
                ["drivers"] = new JsonArray(Drivers(r.Classed.Band, r.Classed.Reason, r.Material, r.Governing?.Key).Select(d => (JsonNode)d).ToArray()),
                ["current"] = Design.Proposals.CurrentJson(run.Run, m, r, masses, made?.CurrentCosts.TryGetValue(r.SourceId, out var cc) == true ? cc : null, frames),
            }).ToArray()),
            ["totals"] = totals,
            ["notes"] = new JsonArray(notes.Select(n => (JsonNode)n).ToArray()),
        };
        if (made == null) return o;
        var members = o["members"]!.AsArray();
        double before = 0, after = 0, costBefore = 0, costAfter = 0;
        var priced = true;
        foreach (var row in members.OfType<JsonObject>())
        {
            var id = (string)row["sourceId"]!;
            Design.Proposals.AddJson(row, made, id, theScope);
            if (row["current"] is not JsonObject cur) continue;
            var mass = Lapin.Model.Json.Number(cur["mass"]) ?? 0;
            before += mass;
            after += row["proposal"] is JsonObject p0 ? Lapin.Model.Json.Number(p0["mass"]) ?? mass : mass;
            if (Lapin.Model.Json.Number(cur["cost"]) is { } c0)
            {
                costBefore += c0;
                costAfter += row["proposal"] is JsonObject p1 ? Lapin.Model.Json.Number(p1["cost"]) ?? c0 : c0;
            }
            else if (row["proposal"] != null) priced = false;
        }
        o["proposals"] = true;
        o["scope"] = theScope;
        o["currency"] = made.Currency;
        o["proposalTotals"] = new JsonObject
        {
            ["count"] = members.Count(x => x?["proposal"] != null),
            ["before"] = new JsonObject { ["mass"] = R(before, 1), ["cost"] = made.Currency != null ? R(costBefore, 2) : null },
            ["after"] = new JsonObject { ["mass"] = R(after, 1), ["cost"] = made.Currency != null && priced ? R(costAfter, 2) : null },
        };
        o["choices"] = Design.Proposals.ChoicesJson(m, settings);
        o["proposalMs"] = R(made.Ms, 1);
        o["whatIfs"] = made.WhatIfs;
        var pn = o["notes"]!.AsArray();
        pn.Add((JsonNode)"The proposals are the cheapest section (the libraries' profiles, the family's unless the project allows others; timber's market sizes) and grade that pass every check inside the band, ordered by an estimate on this run's forces and rechecked on the analysis run again with the changes applied (stiffness, self-weight): the utilisation shown is the rechecked one. Cost decides when the project's estimate prices the bar, else mass. Concrete, slabs and walls come in a later stage.");
        foreach (var n in made.Notes) pn.Add((JsonNode)n);
        return o;
    }
}
