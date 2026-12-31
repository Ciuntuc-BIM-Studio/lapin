using System.Text;
using System.Text.Json.Nodes;
using Lapin.Drawing;
using Lapin.Geometry;
using Lapin.Model;
using Lapin.Platform;

namespace Lapin.Architecture;

/// <summary>The site a scheme's targets are worked out from: a parcel's area (<see cref="Parcel"/>, a terrain's id or <c>auto</c>, the first parcel) or an area typed.</summary>
public sealed record AreaSite(double? Area, string? Parcel);

/// <summary>A coefficient of the user's (max FAR, the exempt cap, max coverage): a name formulas read, the label shown, its value.</summary>
public sealed record AreaCoefficient(string Name, string Label, double Value);

/// <summary>A cap on one status (<see cref="Category"/>): its pool, a formula; what goes over it is the <c>overflow</c>.</summary>
public sealed record AreaCap(string Category, string Formula);

/// <summary>A total of the scheme's own (the FAR area: <c>counted + overflow</c>): a name formulas read, its label, its formula.</summary>
public sealed record AreaTotal(string Name, string Label, string Formula);

/// <summary>A target: what is allowed and what is used, both formulas; met while the used is not over the allowed.</summary>
public sealed record AreaTarget(string Name, string Label, string Allowed, string Used);

/// <summary>
/// Area plans, stage 2 (docs/plan-area-plans.md, forum topic 385 post 4, decision 1205): nothing hard-coded, the scheme's
/// formulas decide. A scheme may hold a site (typed or a parcel's), coefficients of the user's, a cap on one status (the
/// pool, and the overflow over it), totals of its own and targets (allowed and used, so remaining and met or not), all read
/// on every ask from the areas, the parcel and the walls, never stored; checks read them all. Formulas are <see cref="Expr"/>'s
/// (a <c>{= …}</c> round one is taken as it), and their names:
/// <list type="bullet">
/// <item><c>counted</c>, <c>exempt</c>, <c>excluded</c> (<c>void</c>), <c>total</c>, <c>areas</c> (how many): the scheme's
/// totals per status, each area to the project's step;</item>
/// <item><c>type.Name</c>: one type's total, its name's letters and digits with an underscore for the rest
/// (<c>type.Exempt_stair</c>);</item>
/// <item><c>site</c>: the site's area; <c>footprint</c>: the areas of the types marked footprint (any scheme), else the outline
/// of the walls on the ground storey;</item>
/// <item>each coefficient, each total and each target (its allowed; <c>name.used</c>, <c>name.remaining</c>) by its name;</item>
/// <item><c>building.key</c>: a figure of the building summary (<see cref="BuildingSummary.Figures"/>: <c>building.coverage</c>, <c>building.height</c>);</item>
/// <item>with a cap: <c>pool</c>, <c>overflow</c> (what the capped status has over the pool) and <c>within</c> (the rest).</item>
/// </list>
/// </summary>
public static partial class AreaPlans
{
    /// <summary>The names formulas know of themselves: a coefficient, a total or a target cannot take one.</summary>
    public static readonly IReadOnlySet<string> Reserved = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
    {
        "counted", "exempt", "excluded", "void", "total", "areas", "site", "footprint", "pool", "overflow", "within", "type", "pi", "and", "or", "not",
        "min", "max", "abs", "round", "floor", "ceil", "sqrt", "sin", "cos", "tan", "atan2", "if", "clamp", "sum", "average", "count",
    };

    /// <summary>
    /// Ready-made schemes, each indicative (the norms are the user's own): <c>far-pool</c>, the rule ferduman gave for Turkey
    /// (forum topic 385): exempt areas (balconies, shafts, gallery voids) up to a pool of 0.30 × the permitted FAR area, what
    /// goes over it counted towards FAR, some basement uses in neither; the permitted FAR area, the pool and the footprint as
    /// targets from the site and the coefficients (emsal, the cap, TAKS).
    /// </summary>
    public static readonly IReadOnlyList<AreaScheme> Presets =
    [
        new("far-pool", "FAR with an exempt pool (Turkey, indicative)", false,
        [
            new("Counted", "counted", "#f4c7a1"),
            new("Exempt: balcony", "exempt", "#a7c7e7"), new("Exempt: shaft", "exempt", "#9fd8df"), new("Exempt: gallery void", "exempt", "#d4b8e0"),
            new("Exempt: stair", "exempt", "#c7ceea"),
            new("Excluded: basement use", "excluded", "#d9d9d9"),
        ], DefaultTag, [],
        new AreaSite(0, null),
        [new("maxFar", "Max FAR (emsal)", 1.5), new("exemptCap", "Exempt cap", 0.3), new("maxCoverage", "Max site coverage (TAKS)", 0.4)],
        new AreaCap("exempt", "exemptCap * farArea"),
        [new("far", "FAR area (counted + overflow)", "counted + overflow")],
        [
            new("farArea", "Max FAR area", "maxFar * site", "far"),
            new("exemptPool", "Exempt pool", "pool", "within"),
            new("footprintArea", "Max footprint", "maxCoverage * site", "footprint"),
        ]),
    ];

    static string Formula(string f)
    {
        var t = f.Trim();
        return t.StartsWith("{=", StringComparison.Ordinal) && t.EndsWith('}') ? t[2..^1].Trim() : t;
    }

    /// <summary>A type's name as a formula reads it: its letters and digits, an underscore for each run of anything else.</summary>
    public static string TypeKey(string name)
    {
        var sb = new StringBuilder();
        foreach (var ch in name.Trim())
            if (char.IsLetterOrDigit(ch)) sb.Append(ch);
            else if (sb.Length > 0 && sb[^1] != '_') sb.Append('_');
        return sb.ToString().TrimEnd('_');
    }

    static bool IsName(string n) => n.Length > 0 && (char.IsLetter(n[0]) || n[0] == '_') && n.All(ch => char.IsLetterOrDigit(ch) || ch == '_');

    // ─── Reading and writing ─────────────────────────────────────────────

    static string? Label(JsonObject o, string name) => ((string?)o["label"])?.Trim() is { Length: > 0 } l ? l : name;

    static AreaScheme ReadTargets(JsonObject o, AreaScheme s)
    {
        AreaSite? site = o["site"] is JsonObject so ? new AreaSite(Json.Number(so["area"]), ((string?)so["parcel"])?.Trim() is { Length: > 0 } p ? p : null) : null;
        var coefficients = (o["coefficients"] as JsonArray)?.OfType<JsonObject>()
            .Select(c => ((string?)c["name"])?.Trim() is { Length: > 0 } n && Json.Number(c["value"]) is { } v ? new AreaCoefficient(n, Label(c, n)!, v) : null).OfType<AreaCoefficient>().ToList();
        var cap = o["cap"] is JsonObject co && ((string?)co["formula"])?.Trim() is { Length: > 0 } cf ? new AreaCap((string?)co["category"] is { } cc && Categories.Contains(cc) ? cc : "exempt", cf) : null;
        var totals = (o["totals"] as JsonArray)?.OfType<JsonObject>()
            .Select(t => ((string?)t["name"])?.Trim() is { Length: > 0 } n && ((string?)t["formula"])?.Trim() is { Length: > 0 } f ? new AreaTotal(n, Label(t, n)!, f) : null).OfType<AreaTotal>().ToList();
        var targets = (o["targets"] as JsonArray)?.OfType<JsonObject>()
            .Select(t => ((string?)t["name"])?.Trim() is { Length: > 0 } n && ((string?)t["allowed"])?.Trim() is { Length: > 0 } al && ((string?)t["used"])?.Trim() is { Length: > 0 } us ? new AreaTarget(n, Label(t, n)!, al, us) : null)
            .OfType<AreaTarget>().ToList();
        return s with { Site = site, Coefficients = coefficients is { Count: > 0 } ? coefficients : null, Cap = cap, Totals = totals is { Count: > 0 } ? totals : null, Targets = targets is { Count: > 0 } ? targets : null };
    }

    static JsonObject WriteTargets(AreaScheme s, JsonObject o)
    {
        if (s.Site is { } site)
        {
            var so = new JsonObject();
            if (site.Area is { } a) so["area"] = a;
            if (site.Parcel != null) so["parcel"] = site.Parcel;
            o["site"] = so;
        }
        if (s.CoefficientList.Count > 0) o["coefficients"] = new JsonArray(s.CoefficientList.Select(c => (JsonNode)new JsonObject { ["name"] = c.Name, ["label"] = c.Label, ["value"] = c.Value }).ToArray());
        if (s.Cap is { } cap) o["cap"] = new JsonObject { ["category"] = cap.Category, ["formula"] = cap.Formula };
        if (s.TotalList.Count > 0) o["totals"] = new JsonArray(s.TotalList.Select(t => (JsonNode)new JsonObject { ["name"] = t.Name, ["label"] = t.Label, ["formula"] = t.Formula }).ToArray());
        if (s.TargetList.Count > 0) o["targets"] = new JsonArray(s.TargetList.Select(t => (JsonNode)new JsonObject { ["name"] = t.Name, ["label"] = t.Label, ["allowed"] = t.Allowed, ["used"] = t.Used }).ToArray());
        return o;
    }

    static string NameOf(JsonObject o, string what)
    {
        var n = ((string?)o["name"])?.Trim() ?? "";
        if (!IsName(n)) throw new CommandException($"A {what}'s name is a word formulas can read: letters, digits and underscores, not starting with a digit („{n}”).");
        if (Reserved.Contains(n)) throw new CommandException($"„{n}” is a name formulas know already: give the {what} another.");
        return n;
    }

    static string FormulaOf(JsonObject o, string key, string what) =>
        ((string?)o[key])?.Trim() is { Length: > 0 } f ? f : throw new CommandException($"A {what} needs a formula ({key}).");

    /// <summary>The stage-2 parts of an <c>updateAreaScheme</c>: site, coefficients, cap, totals, targets (each null clears it).</summary>
    static AreaScheme ParseTargets(IModelView m, AreaScheme s, JsonObject a)
    {
        if (a.ContainsKey("site"))
        {
            if (a["site"] is not JsonObject so) s = s with { Site = null };
            else
            {
                var area = Json.Number(so["area"]);
                if (area is { } v && (!double.IsFinite(v) || v < 0)) throw new CommandException("A site's area is a number of square metres, 0 or more.");
                var parcel = ((string?)so["parcel"])?.Trim() is { Length: > 0 } p ? p : null;
                if (parcel != null && parcel != "auto" && Parcels(m).All(x => x.Terrain.Id != parcel)) throw new CommandException("There is no such parcel: draw the parcel on a terrain first (Site → Parcel).");
                s = s with { Site = new AreaSite(area, parcel) };
            }
        }
        if (a.ContainsKey("coefficients"))
            s = s with
            {
                Coefficients = (a["coefficients"] as JsonArray ?? []).OfType<JsonObject>().Select(c =>
                {
                    var n = NameOf(c, "coefficient");
                    var v = Json.Number(c["value"]) is { } x && double.IsFinite(x) ? x : throw new CommandException($"The coefficient „{n}” needs a value.");
                    return new AreaCoefficient(n, Label(c, n)!, v);
                }).ToList(),
            };
        if (a.ContainsKey("cap"))
            s = s with
            {
                Cap = a["cap"] is JsonObject co
                    ? new AreaCap((string?)co["category"] is { } c ? Categories.Contains(c) ? c : throw new CommandException("A cap is on one status: counted, exempt or excluded.") : "exempt", FormulaOf(co, "formula", "cap"))
                    : null,
            };
        if (a.ContainsKey("totals"))
            s = s with { Totals = (a["totals"] as JsonArray ?? []).OfType<JsonObject>().Select(t => { var n = NameOf(t, "total"); return new AreaTotal(n, Label(t, n)!, FormulaOf(t, "formula", "total")); }).ToList() };
        if (a.ContainsKey("targets"))
            s = s with
            {
                Targets = (a["targets"] as JsonArray ?? []).OfType<JsonObject>()
                    .Select(t => { var n = NameOf(t, "target"); return new AreaTarget(n, Label(t, n)!, FormulaOf(t, "allowed", "target"), FormulaOf(t, "used", "target")); }).ToList(),
            };
        var names = s.CoefficientList.Select(c => c.Name).Concat(s.TotalList.Select(t => t.Name)).Concat(s.TargetList.Select(t => t.Name)).ToList();
        if (names.GroupBy(n => n, StringComparer.OrdinalIgnoreCase).FirstOrDefault(g => g.Count() > 1) is { } twice)
            throw new CommandException($"Two of the scheme's coefficients, totals or targets are named „{twice.Key}”: each needs a name of its own.");
        return s;
    }

    /// <summary>The groups a formula may name when the scheme is checked: those it names and those typed on its areas, each reading 1.</summary>
    static Dictionary<string, GroupResult> KnownGroups(IModelView m, AreaScheme s)
    {
        var names = s.GroupList.Select(g => g.Name).Concat(m.OfClass(Class).Where(a => SchemeIdOf(a) == s.Id).Select(OwnGroup).OfType<string>());
        var o = new Dictionary<string, GroupResult>(StringComparer.OrdinalIgnoreCase);
        foreach (var n in names)
            o.TryAdd(TypeKey(n), new GroupResult(n, TypeKey(n), 1, 1, 1, 1, 1, s.Types.ToDictionary(t => TypeKey(t.Name), _ => 1.0, StringComparer.OrdinalIgnoreCase)));
        return o;
    }

    /// <summary>Every formula of the scheme reads, names only what it knows and does not go round in a circle; else refused, saying which.</summary>
    static void Validate(IModelView m, AreaScheme s)
    {
        // Every measured name 1 (none divides by zero), every type known.
        var r = new Resolver(s, new Dictionary<string, double>(StringComparer.OrdinalIgnoreCase)
        {
            ["counted"] = 1, ["exempt"] = 1, ["excluded"] = 1, ["void"] = 1, ["total"] = 3, ["areas"] = 1, ["site"] = 1, ["footprint"] = 1,
        }, s.Types.ToDictionary(t => TypeKey(t.Name), _ => 1.0, StringComparer.OrdinalIgnoreCase), 1, KnownGroups(m, s),
            key => BuildingSummary.Figures.Any(f => string.Equals(f.Key, key, StringComparison.OrdinalIgnoreCase)) ? 1 : null);
        void Check(string key, string formula, string what)
        {
            if (r.Of(key, formula) is { Error: { } err }) throw new CommandException($"The {what} „{formula}” does not read: {err}");
        }
        if (s.Cap is { } cap) Check("pool", cap.Formula, "cap");
        foreach (var t in s.TotalList) Check(t.Name, t.Formula, "total");
        foreach (var t in s.TargetList) { Check(t.Name, t.Allowed, "target"); Check(t.Name + ".used", t.Used, "target"); }
        for (var i = 0; i < s.Checks.Count; i++) Check("check:" + i, s.Checks[i].Formula, "check");
    }

    // ─── Working them out ────────────────────────────────────────────────

    /// <summary>The names of a scheme's formulas, each formula worked out once, its value or why it does not read kept.</summary>
    sealed class Resolver(AreaScheme s, Dictionary<string, double> bases, Dictionary<string, double> types, double capped, IReadOnlyDictionary<string, GroupResult>? groups = null,
        Func<string, double?>? building = null)
    {
        readonly Dictionary<string, (double? Value, string? Error)> _memo = new(StringComparer.OrdinalIgnoreCase);
        readonly HashSet<string> _busy = new(StringComparer.OrdinalIgnoreCase);

        public (double? Value, string? Error) Of(string key, string formula)
        {
            if (_memo.TryGetValue(key, out var hit)) return hit;
            if (!_busy.Add(key)) return (null, $"„{key}” refers to itself.");
            (double?, string?) result;
            try
            {
                var v = Expr.Eval(Formula(formula), Name);
                result = double.IsFinite(v) ? (v, null) : (null, $"„{key}” divides by zero.");
            }
            catch (ExprException e) { result = (null, e.Message); }
            finally { _busy.Remove(key); }
            return _memo[key] = result;
        }

        double Need(string key, string formula) => Of(key, formula) is { Value: { } v } ? v : throw new ExprException(Of(key, formula).Error ?? $"„{key}” has no value.");

        public double? Name(string n)
        {
            if (bases.TryGetValue(n, out var b)) return b;
            if (n.StartsWith("type.", StringComparison.OrdinalIgnoreCase)) return types.TryGetValue(n[5..], out var t) ? t : null;
            if (s.CoefficientList.FirstOrDefault(c => c.Name.Equals(n, StringComparison.OrdinalIgnoreCase)) is { } co) return co.Value;
            if (s.Cap is { } cap)
            {
                if (n.Equals("pool", StringComparison.OrdinalIgnoreCase)) return Need("pool", cap.Formula);
                if (n.Equals("overflow", StringComparison.OrdinalIgnoreCase)) return Math.Max(0, capped - Need("pool", cap.Formula));
                if (n.Equals("within", StringComparison.OrdinalIgnoreCase)) return Math.Min(capped, Math.Max(0, Need("pool", cap.Formula)));
            }
            if (s.TotalList.FirstOrDefault(t => t.Name.Equals(n, StringComparison.OrdinalIgnoreCase)) is { } total) return Need(total.Name, total.Formula);
            // A group's totals (stage 3): Building_1.counted, Garage.footprint, Building_2.type.Counted.
            if (GroupName(n, groups) is { } gv) return gv;
            // The building summary's figures (decision 5011): building.coverage, building.height, worked out only when a formula names one.
            if (building != null && n.StartsWith("building.", StringComparison.OrdinalIgnoreCase)) return building(n[9..]);
            var dot = n.IndexOf('.');
            var head = dot < 0 ? n : n[..dot];
            if (s.TargetList.FirstOrDefault(t => t.Name.Equals(head, StringComparison.OrdinalIgnoreCase)) is { } target)
                return (dot < 0 ? "" : n[(dot + 1)..].ToLowerInvariant()) switch
                {
                    "" or "allowed" => Need(target.Name, target.Allowed),
                    "used" => Need(target.Name + ".used", target.Used),
                    "remaining" => Need(target.Name, target.Allowed) - Need(target.Name + ".used", target.Used),
                    _ => null,
                };
            return null;
        }
    }

    public sealed record TotalResult(AreaTotal Total, double? Value, string? Error);

    public sealed record TargetResult(AreaTarget Target, double? Allowed, double? Used, string? Error)
    {
        public double? Remaining => Allowed - Used;
        /// <summary>Met while the used is not over the allowed (null: it does not read).</summary>
        public bool? Holds => Allowed is { } a && Used is { } u ? u <= a + 1e-9 : null;
    }

    /// <summary>A scheme worked out: its totals per status, its site and footprint, the pool and overflow, its totals, targets and checks.</summary>
    public sealed record Evaluation(double Counted, double Exempt, double Excluded, double Site, string SiteSource, string? SiteName, double Footprint, string FootprintSource,
        double? Pool, double? Overflow, List<TotalResult> Totals, List<TargetResult> Targets, List<CheckResult> Checks, List<GroupResult>? Groups = null)
    {
        public List<GroupResult> GroupList => Groups ?? [];
    }

    /// <summary>The parcels the project holds: each terrain's with its area (its arcs taken).</summary>
    public static List<(Entity Terrain, double Area)> Parcels(IModelView m) =>
        m.OfClass(IfcClass.GeographicElement).Where(e => e.PredefinedType == "TERRAIN" && ArcOutline.CornersOf(e, "parcel").Count >= 3)
            .Select(e => (e, ArcOutline.AreaOf(e, "parcel", "parcelArcs"))).ToList();

    /// <summary>The site's area as the scheme takes it: its parcel's (it follows the parcel), else the area typed, else none.</summary>
    public static (double Area, string Source, string? Name) SiteOf(IModelView m, AreaScheme s)
    {
        if (s.Site is not { } site) return (0, "none", null);
        if (site.Parcel != null && Parcels(m).FirstOrDefault(p => site.Parcel == "auto" || p.Terrain.Id == site.Parcel) is { Terrain: not null } parcel)
            return (parcel.Area, "parcel", parcel.Terrain.Name);
        return site.Area is { } a ? (a, "typed", null) : (0, "none", null);
    }

    /// <summary>The storey the footprint is taken on: the lowest at or above ±0.00, else the highest.</summary>
    static Entity? Ground(IModelView m)
    {
        var storeys = Spatial.Storeys(m).OrderBy(s => s.Num("elevation")).ToList();
        return storeys.FirstOrDefault(s => s.Num("elevation") >= -0.01) ?? storeys.LastOrDefault();
    }

    /// <summary>
    /// The building's footprint: the areas of the types marked footprint, in any scheme; none, the outline round the walls'
    /// (and columns') material on the ground storey, each outer loop once (the rooms and courtyards inside it in it).
    /// </summary>
    public static (double Area, string Source) FootprintOf(IModelView m, IServices? services, double? step, string unit)
    {
        var flagged = Of(m).SelectMany(s => s.Types.Where(t => t.Footprint).Select(t => (s.Id, t.Name))).ToList();
        if (flagged.Count > 0)
        {
            var areas = m.OfClass(Class).Where(a => flagged.Any(f => f.Id == SchemeIdOf(a) && string.Equals(f.Name, TypeOf(a), StringComparison.OrdinalIgnoreCase)))
                .Select(a => Live(a, m, services)?.NetArea ?? 0).ToList();
            if (areas.Count > 0) return (AreaRounding.Sum(areas, step, unit), "areas");
        }
        var top = GroundLoops(m, services);
        return top.Count == 0 ? (0, "none") : (AreaRounding.Sum(top.Select(l => Math.Abs(Polygon2.SignedArea(l))), step, unit), "walls");
    }

    /// <summary>The scheme worked out over its areas (every storey's when <paramref name="measured"/> is not given).</summary>
    /// <param name="geometry">The elements' bodies as the views have them, for the building summary's figures a formula names (<c>building.height</c>); none: those read without bodies.</param>
    public static Evaluation Evaluate(IModelView m, IServices? services, AreaScheme scheme, IReadOnlyList<Measured>? measured = null, Func<string, ElementGeometry?>? geometry = null)
    {
        measured ??= Measure(m, services, scheme);
        var book = DraftingResources.Book(m);
        var unit = ProjectQuantities.AreaUnit(book);
        var (counted, exempt, excluded) = Sum(measured, book.AreaRounding, unit);
        var (site, siteSource, siteName) = SiteOf(m, scheme);
        var (footprint, footprintSource) = FootprintOf(m, services, book.AreaRounding, unit);
        var bases = new Dictionary<string, double>(StringComparer.OrdinalIgnoreCase)
        {
            ["counted"] = counted, ["exempt"] = exempt, ["excluded"] = excluded, ["void"] = excluded, ["total"] = counted + exempt + excluded,
            ["areas"] = measured.Count, ["site"] = site, ["footprint"] = footprint,
        };
        var types = scheme.Types.ToDictionary(t => TypeKey(t.Name), _ => 0.0, StringComparer.OrdinalIgnoreCase);
        foreach (var g in measured.GroupBy(x => TypeKey(x.Type), StringComparer.OrdinalIgnoreCase))
            types[g.Key] = AreaRounding.Sum(g.Select(x => x.Area2), book.AreaRounding, unit);
        var capped = scheme.Cap?.Category switch { "counted" => counted, "excluded" => excluded, _ => exempt };
        var groups = Groups(m, services, scheme, measured, book.AreaRounding, unit);
        var summary = new Lazy<BuildingSummary.Summary?>(() => services == null ? null : BuildingSummary.Evaluate(m, services, geometry ?? (_ => null)));
        double? Building(string key) => summary.Value?.Figures.FirstOrDefault(f => string.Equals(f.Key, key, StringComparison.OrdinalIgnoreCase))?.Value;
        var r = new Resolver(scheme, bases, types, capped, groups.GroupBy(g => g.Key, StringComparer.OrdinalIgnoreCase).ToDictionary(g => g.Key, g => g.First(), StringComparer.OrdinalIgnoreCase), Building);
        double? pool = null, overflow = null;
        if (scheme.Cap is { } cap && r.Of("pool", cap.Formula).Value is { } p) { pool = p; overflow = Math.Max(0, capped - p); }
        var totals = scheme.TotalList.Select(t => r.Of(t.Name, t.Formula) is var (v, e) ? new TotalResult(t, v, e) : null!).ToList();
        var targets = scheme.TargetList.Select(t =>
        {
            var (allowed, e1) = r.Of(t.Name, t.Allowed);
            var (used, e2) = r.Of(t.Name + ".used", t.Used);
            return new TargetResult(t, allowed, used, e1 ?? e2);
        }).ToList();
        var checks = scheme.Checks.Select((c, i) => r.Of("check:" + i, c.Formula) is var (v, e) && v is { } x ? new CheckResult(c, x != 0, null) : new CheckResult(c, null, e ?? "no value")).ToList();
        return new Evaluation(counted, exempt, excluded, site, siteSource, siteName, footprint, footprintSource, pool, overflow, totals, targets, checks, groups);
    }

    /// <summary>The legend's lines of stage 2: the site, the pool and its overflow, the scheme's totals, each target met or not with what is left.</summary>
    static IEnumerable<string> TargetLines(AreaScheme s, Evaluation ev, Func<double, string> a)
    {
        if (s.Site != null || s.TargetList.Count > 0) yield return $"Site area: {a(ev.Site)}";
        if (ev.Pool is { } pool) yield return $"Pool: {a(pool)}, overflow {a(ev.Overflow ?? 0)}";
        foreach (var t in ev.Totals) yield return $"{t.Total.Label}: {(t.Value is { } v ? a(v) : "?")}";
        foreach (var t in ev.Targets)
            yield return t.Holds is null ? $"? {t.Target.Label}: {t.Error}"
                : $"{(t.Holds == true ? "✓" : "✗")} {t.Target.Label}: {a(t.Used!.Value)} of {a(t.Allowed!.Value)} ({(t.Remaining >= 0 ? $"{a(t.Remaining!.Value)} left" : $"{a(-t.Remaining!.Value)} over")})";
    }

    /// <summary>The worked-out values as the area schemes dialog reads them.</summary>
    static JsonObject ValuesJson(Evaluation ev) => new()
    {
        ["site"] = Math.Round(ev.Site, 4), ["siteSource"] = ev.SiteSource, ["siteName"] = ev.SiteName,
        ["footprint"] = Math.Round(ev.Footprint, 4), ["footprintSource"] = ev.FootprintSource,
        ["pool"] = ev.Pool is { } p ? Math.Round(p, 4) : null, ["overflow"] = ev.Overflow is { } o ? Math.Round(o, 4) : null,
        ["totals"] = new JsonArray(ev.Totals.Select(t => (JsonNode)new JsonObject { ["name"] = t.Total.Name, ["value"] = t.Value is { } v ? Math.Round(v, 4) : null, ["error"] = t.Error }).ToArray()),
        ["targets"] = new JsonArray(ev.Targets.Select(t => (JsonNode)new JsonObject
        {
            ["name"] = t.Target.Name, ["allowed"] = t.Allowed is { } a ? Math.Round(a, 4) : null, ["used"] = t.Used is { } u ? Math.Round(u, 4) : null,
            ["remaining"] = t.Remaining is { } r ? Math.Round(r, 4) : null, ["holds"] = t.Holds, ["error"] = t.Error,
        }).ToArray()),
        ["groups"] = new JsonArray(ev.GroupList.Select(g => (JsonNode)new JsonObject
        {
            ["name"] = g.Name, ["key"] = g.Key, ["counted"] = Math.Round(g.Counted, 4), ["exempt"] = Math.Round(g.Exempt, 4), ["excluded"] = Math.Round(g.Excluded, 4),
            ["footprint"] = Math.Round(g.Footprint, 4), ["areas"] = g.Areas,
        }).ToArray()),
    };

    /// <summary>The scheme's values as IFC writes them on its zone (Lapin_AreaScheme): the site, footprint, coefficients, pool, totals, targets and checks.</summary>
    public static List<IfcZoneValue> ZoneValues(AreaScheme s, Evaluation ev)
    {
        var o = new List<IfcZoneValue> { new("SiteArea", ev.Site, null, "IFCAREAMEASURE"), new("Footprint", ev.Footprint, null, "IFCAREAMEASURE") };
        foreach (var c in s.CoefficientList) o.Add(new(c.Name, c.Value, null, "IFCREAL"));
        if (ev.Pool is { } pool) { o.Add(new("Pool", pool, null, "IFCAREAMEASURE")); o.Add(new("Overflow", ev.Overflow ?? 0, null, "IFCAREAMEASURE")); }
        foreach (var t in ev.Totals) if (t.Value is { } v) o.Add(new(t.Total.Name, v, null, "IFCREAL"));
        foreach (var t in ev.Targets)
        {
            if (t.Allowed is { } a) o.Add(new(t.Target.Name + ".Allowed", a, null, "IFCREAL"));
            if (t.Used is { } u) o.Add(new(t.Target.Name + ".Used", u, null, "IFCREAL"));
            if (t.Remaining is { } r) o.Add(new(t.Target.Name + ".Remaining", r, null, "IFCREAL"));
            o.Add(new(t.Target.Name + ".Status", null, t.Holds switch { true => "OK", false => "NOT MET", _ => "?" }, "IFCLABEL"));
        }
        foreach (var c in ev.Checks) o.Add(new("Check: " + c.Check.Name, null, c.Holds switch { true => "OK", false => "NOT MET", _ => "?" }, "IFCLABEL"));
        // Each group's totals (stage 3), when there are two or more or the scheme names its groups.
        if (ev.GroupList.Count >= 2 || s.GroupList.Count > 0)
            foreach (var g in ev.GroupList)
            {
                o.Add(new(g.Key + ".Counted", g.Counted, null, "IFCAREAMEASURE"));
                o.Add(new(g.Key + ".Exempt", g.Exempt, null, "IFCAREAMEASURE"));
                o.Add(new(g.Key + ".Excluded", g.Excluded, null, "IFCAREAMEASURE"));
                o.Add(new(g.Key + ".Footprint", g.Footprint, null, "IFCAREAMEASURE"));
            }
        return o;
    }
}
