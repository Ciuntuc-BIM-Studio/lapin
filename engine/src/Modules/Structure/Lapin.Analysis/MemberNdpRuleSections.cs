using System.Runtime.CompilerServices;
using System.Text.Json.Nodes;
using Lapin.Analysis.Design;
using Lapin.Model;
using Lapin.Platform;

namespace Lapin.Analysis;

/// <summary>A value a rule pack's list item may set: a number within its bounds, a yes/no, or one of a few choices.</summary>
public sealed record PackValue(string Key, double Min, double Max, string What, string[]? Choices = null, bool Flag = false);

/// <summary>
/// A rule-pack section that is a list of named items with their values (docs/plan-fem.md §12.13, decision 1410): the steel and
/// timber NDP profiles and the project's timber strength classes, read the way the concrete NDP profiles are
/// (<see cref="NdpRuleSection"/>): `{"&lt;list&gt;": [{"name", "label", "values": {…}}]}`, at most <see cref="MaxItems"/>, each name once,
/// a reserved name (Lapin's own profile) refused, every value within its bounds. A section a project file carries that does not
/// read is read as none, because a wrong row must not fail the checks. Every value is the pack writer's, indicative.
/// </summary>
public abstract class PackListSection<T> : IRuleSection where T : class
{
    public abstract string Key { get; }
    public abstract string Label { get; }
    /// <summary>The list's key in the section: "profiles", "classes".</summary>
    protected virtual string ListKey => "profiles";
    /// <summary>What one item is, in messages: "steel NDP profile".</summary>
    protected abstract string Item { get; }
    /// <summary>A name the pack may not take (Lapin's own profile), or null.</summary>
    protected virtual string? Reserved => null;
    protected abstract PackValue[] Values { get; }
    protected virtual int MaxItems => 20;
    const int MaxName = 40;
    const int MaxLabel = 80;

    /// <summary>The item a checked row stands for.</summary>
    protected abstract T Build(string name, string? label, JsonObject values);
    protected abstract string NameOf(T item);
    /// <summary>A further check of one item's values as a whole (a class of a new name gives all of them); throws with why.</summary>
    protected virtual void Whole(string name, JsonObject values) { }

    public JsonObject Default => new() { [ListKey] = new JsonArray() };

    public JsonObject Check(JsonNode? section)
    {
        if (section is null) return Default;
        if (section is not JsonObject o) throw new CommandException($"The {Label} are an object: {{{ListKey}}}.");
        if (o[ListKey] is null) return Default;
        if (o[ListKey] is not JsonArray given) throw new CommandException($"The {Label} are a list: [{{name, label, values}}].");
        if (given.Count > MaxItems) throw new CommandException($"A pack lists at most {MaxItems} of the {Label}.");
        var items = new JsonArray();
        var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var n in given)
        {
            if (n is not JsonObject r) throw new CommandException($"A {Item} is {{name, label, values}}.");
            var name = r["name"] is JsonValue nv && nv.TryGetValue<string>(out var nm) && nm.Trim() is { Length: > 0 and <= MaxName } nt
                ? nt : throw new CommandException($"A {Item}'s name is 1 to {MaxName} characters.");
            if (Reserved is { } reserved && string.Equals(name, reserved, StringComparison.OrdinalIgnoreCase))
                throw new CommandException($"„{reserved}” is Lapin's own profile and stays as it is: give the profile another name.");
            if (!seen.Add(name)) throw new CommandException($"The {Item} „{name}” is listed twice.");
            string? label = null;
            if (r["label"] is { } ln)
            {
                if (ln is not JsonValue lv || !lv.TryGetValue<string>(out var lt)) throw new CommandException($"{name}'s label is a text.");
                label = lt.Trim() is { Length: > 0 } ltt ? ltt.Length <= MaxLabel ? ltt : throw new CommandException($"{name}'s label is at most {MaxLabel} characters.") : null;
            }
            var values = new JsonObject();
            if (r["values"] is not null)
            {
                if (r["values"] is not JsonObject v) throw new CommandException($"{name}: its values are an object.");
                foreach (var (key, node) in v)
                {
                    var spec = Array.Find(Values, s => s.Key == key)
                        ?? throw new CommandException($"{name}: Lapin has no value „{key}” here: {string.Join(", ", Values.Select(s => s.Key))}.");
                    if (node is null) continue;
                    if (spec.Choices is { } choices)
                        values[key] = node is JsonValue cv && cv.TryGetValue<string>(out var c) && choices.Contains(c) ? c
                            : throw new CommandException($"{name}: {spec.What} is one of {string.Join(", ", choices)}.");
                    else if (spec.Flag)
                        values[key] = node is JsonValue bv && bv.TryGetValue<bool>(out var b) ? b
                            : Json.Number(node) is { } d && (d == 0 || d == 1) ? d == 1
                            : throw new CommandException($"{name}: {spec.What} is true or false.");
                    else values[key] = RulePacks.Num(v, new JsonObject(), key, spec.Min, spec.Max, $"{name}: {spec.What}");
                }
            }
            Whole(name, values);
            var item = new JsonObject { ["name"] = name, ["values"] = values };
            if (label != null) item["label"] = label;
            items.Add((JsonNode)item);
        }
        return new JsonObject { [ListKey] = items };
    }

    readonly ConditionalWeakTable<JsonObject, IReadOnlyList<T>> _cache = new();

    /// <summary>The items of the project's pack (none for Lapin's, or for a section that does not read).</summary>
    public IReadOnlyList<T> Read(IModelView m)
    {
        if (RulePacks.RawSection(m, Key) is not { } raw) return [];
        return _cache.GetValue(raw, r =>
        {
            try
            {
                return Check(r)[ListKey]!.AsArray().Select(n => Build((string)n!["name"]!, (string?)n["label"], (JsonObject)n["values"]!)).ToList();
            }
            catch (CommandException) { return []; }
        });
    }

    /// <summary>The item of that name as the pack lists it (null: none of its own).</summary>
    public T? Named(IModelView m, string? name) =>
        name is { Length: > 0 } n ? Read(m).FirstOrDefault(p => string.Equals(NameOf(p), n.Trim(), StringComparison.OrdinalIgnoreCase)) : null;

    protected static double? D(JsonObject v, string key) => Json.Number(v[key]);
    protected static bool? B(JsonObject v, string key) => v[key] is JsonValue x && x.TryGetValue<bool>(out var b) ? b : null;
    protected static string? S(JsonObject v, string key) => v[key] is JsonValue x && x.TryGetValue<string>(out var s) ? s : null;
}

/// <summary>A project's own EN 1993-1-1 NDP profiles (<c>steelNdps</c>, decision 1410): a value left out is the recommended one.</summary>
public sealed class SteelNdpRuleSection : PackListSection<SteelNdp>
{
    public const string SectionKey = "steelNdps";
    public static readonly SteelNdpRuleSection Instance = new();
    public override string Key => SectionKey;
    public override string Label => "Steel NDPs";
    protected override string Item => "steel NDP profile";
    protected override string? Reserved => SteelNdp.RecommendedName;

    public static readonly PackValue[] Specs =
    [
        new("gammaM0", 1, 1.5, "γM0"),
        new("gammaM1", 1, 1.5, "γM1"),
        new("gammaM2", 1, 1.5, "γM2"),
        new("lambdaLt0", 0.2, 0.4, "λ̄LT,0 (6.3.2.3)"),
        new("betaLt", 0.75, 1, "β (6.3.2.3)"),
        new("ltbModification", 0, 1, "the f modification of χLT (6.3.2.3(2))", Flag: true),
        new("interaction", 0, 0, "the interaction method (6.3.3)", DesignSettings.SteelMethods),
    ];
    protected override PackValue[] Values => Specs;

    protected override SteelNdp Build(string name, string? label, JsonObject v)
    {
        var p = new SteelNdp(name, label ?? name);
        if (D(v, "gammaM0") is { } g0) p = p with { GammaM0 = g0 };
        if (D(v, "gammaM1") is { } g1) p = p with { GammaM1 = g1 };
        if (D(v, "gammaM2") is { } g2) p = p with { GammaM2 = g2 };
        if (D(v, "lambdaLt0") is { } l0) p = p with { LambdaLt0 = l0 };
        if (D(v, "betaLt") is { } beta) p = p with { BetaLt = beta };
        if (B(v, "ltbModification") is { } f) p = p with { LtbModification = f };
        if (S(v, "interaction") is { } i) p = p with { Interaction = i };
        return p;
    }
    protected override string NameOf(SteelNdp item) => item.Name;

    public static IReadOnlyList<SteelNdp> Profiles(IModelView m) => Instance.Read(m);
    public static SteelNdp? Find(IModelView m, string? name) => Instance.Named(m, name);
}

/// <summary>A project's own EN 1995-1-1 NDP profiles (<c>timberNdps</c>, decision 1410): a value left out is the recommended one.</summary>
public sealed class TimberNdpRuleSection : PackListSection<TimberNdp>
{
    public const string SectionKey = "timberNdps";
    public static readonly TimberNdpRuleSection Instance = new();
    public override string Key => SectionKey;
    public override string Label => "Timber NDPs";
    protected override string Item => "timber NDP profile";
    protected override string? Reserved => TimberNdp.RecommendedName;

    public static readonly PackValue[] Specs =
    [
        new("gammaMSolid", 1, 2, "γM of solid timber"),
        new("gammaMGlulam", 1, 2, "γM of glulam"),
        new("kcr", 0.3, 1, "kcr (6.1.7)"),
        new("instLimit", 100, 1000, "the instantaneous deflection limit (the span over it)"),
        new("finLimit", 100, 1000, "the final deflection limit (the span over it)"),
        new("snowDuration", 0, 0, "snow's load duration", DesignSettings.SnowDurations),
    ];
    protected override PackValue[] Values => Specs;

    protected override TimberNdp Build(string name, string? label, JsonObject v)
    {
        var p = new TimberNdp(name, label ?? name);
        if (D(v, "gammaMSolid") is { } gs) p = p with { GammaMSolid = gs };
        if (D(v, "gammaMGlulam") is { } gg) p = p with { GammaMGlulam = gg };
        if (D(v, "kcr") is { } kcr) p = p with { Kcr = kcr };
        if (D(v, "instLimit") is { } li) p = p with { InstLimit = li };
        if (D(v, "finLimit") is { } lf) p = p with { FinLimit = lf };
        if (S(v, "snowDuration") is { } sd) p = p with { SnowDuration = sd };
        return p;
    }
    protected override string NameOf(TimberNdp item) => item.Name;

    public static IReadOnlyList<TimberNdp> Profiles(IModelView m) => Instance.Read(m);
    public static TimberNdp? Find(IModelView m, string? name) => Instance.Named(m, name);
}

/// <summary>
/// A project's own timber strength classes (<c>timberClasses</c>, decision 1411): the characteristic values of a class Lapin
/// ships (EN 338's C classes, EN 14080's GL), changed, or of one it does not (a supplier's, LVL as a rectangle). A class of a
/// built-in name takes the built-in's values it leaves out; a class of a new name gives them all. Indicative: the values are
/// the pack writer's, from the standard or the supplier's declaration of performance.
/// </summary>
public sealed class TimberClassRuleSection : PackListSection<TimberClass>
{
    public const string SectionKey = "timberClasses";
    public static readonly TimberClassRuleSection Instance = new();
    public override string Key => SectionKey;
    public override string Label => "Timber classes";
    protected override string ListKey => "classes";
    protected override string Item => "timber class";
    protected override int MaxItems => 40;

    public static readonly PackValue[] Specs =
    [
        new("fmk", 5, 80, "fm,k (MPa)"),
        new("ft0k", 2, 60, "ft,0,k (MPa)"),
        new("fc0k", 5, 60, "fc,0,k (MPa)"),
        new("fvk", 0.5, 10, "fv,k (MPa)"),
        new("e0mean", 3000, 25000, "E0,mean (MPa)"),
        new("e005", 2000, 22000, "E0,05 (MPa)"),
        new("rhok", 200, 900, "ρk (kg/m³)"),
        new("glulam", 0, 1, "glued laminated", Flag: true),
    ];
    protected override PackValue[] Values => Specs;

    protected override void Whole(string name, JsonObject values)
    {
        if (TimberDesign.Builtin(name) != null) return;
        var missing = Specs.Where(s => !s.Flag && values[s.Key] is null).Select(s => s.Key).ToList();
        if (missing.Count > 0) throw new CommandException($"{name}: a class Lapin does not ship gives all its values ({string.Join(", ", missing)} missing).");
    }

    protected override TimberClass Build(string name, string? label, JsonObject v)
    {
        var b = TimberDesign.Builtin(name);
        double Get(string key, double? had) => D(v, key) ?? had ?? 0;
        return new TimberClass(b?.Name ?? name, Get("fmk", b?.Fmk), Get("ft0k", b?.Ft0k), Get("fc0k", b?.Fc0k), Get("fvk", b?.Fvk),
            Get("e0mean", b?.E0mean), Get("e005", b?.E005), Get("rhok", b?.Rhok), B(v, "glulam") ?? b?.Glulam ?? false,
            label ?? "the project's rules (Timber classes)");
    }
    protected override string NameOf(TimberClass item) => item.Name;

    public static IReadOnlyList<TimberClass> Classes(IModelView m) => Instance.Read(m);
}
