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
    static readonly Regex Scope = new("^[a-zA-Z]+(\\.[a-zA-Z]+)?$");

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

    /// <summary>The thresholds in use: the project's, each entry it gives, the reinforcement bands and the defaults.</summary>
    public JsonObject ToJson()
    {
        var p = Limits("", "");
        var entries = new JsonObject();
        foreach (var (k, v) in _own)
            if (k is not ("low" or "high" or "reinforcement" or "criterion") && v is JsonObject)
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
                    if (!Scope.IsMatch(k) || (k.Contains('.') && !Kinds.Contains(k.Split('.')[1])))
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
            if (k is "reinforcement" or "criterion") continue;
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
    /// reinforcement.stirrups)}], totals: {count, undersized, tight, economic, oversized, unverified}, notes, indicative}. O2 adds
    /// each member's <c>current</c> ({section, material, reinforcement, …}) and <c>proposal</c> ({changes: [{parameter, from, to}],
    /// …}) beside these, without changing them.
    /// </summary>
    public static JsonObject Json(DesignRun run, IModelView m, string? material, string? storeyId)
    {
        var settings = OptimisationSettings.Of(DesignSettings.Project(m));
        var rows = run.OptimisationRows(m).Where(r => (material == null || r.Material == material) && (storeyId == null || r.StoreyId == storeyId)).ToList();
        var totals = new JsonObject { ["count"] = rows.Count };
        foreach (var b in Bands.All) totals[b] = rows.Count(r => r.Classed.Band == b);
        var notes = new List<string>
        {
            "The bands are indicative, an office's practice: η over 1 undersized, over the tight limit tight, under the oversized limit oversized. Concrete is read by its reinforcement ratio too (As,min governing or ρ under its band: oversized; x/d over its limit: undersized). The resizing is the engineer's.",
        };
        if (rows.Any(r => r.Locked)) notes.Add("Locked elements are classed but never proposed for resizing.");
        if (run.Footings.Count > 0) notes.Add("Footings are not classed: their base follows the soil, not the checks alone.");
        return new JsonObject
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
            }).ToArray()),
            ["totals"] = totals,
            ["notes"] = new JsonArray(notes.Select(n => (JsonNode)n).ToArray()),
        };
    }
}
