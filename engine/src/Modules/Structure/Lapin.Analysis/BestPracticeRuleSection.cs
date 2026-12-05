using System.Runtime.CompilerServices;
using System.Text.Json.Nodes;
using Lapin.Model;
using Lapin.Platform;

namespace Lapin.Analysis;

/// <summary>
/// A project's best practices (docs/plan-fem.md §12.12): the checks an office, a client or a national practice asks of a design
/// that the norms do not, kept in the project's rule pack as data — the practice's key, the limit it keeps and who asks for it.
/// They are advisory: the design run reports each one against the design as it stands and nothing reads them back, so the
/// checks, the reinforcement and the governing utilisation stay exactly what the Eurocodes give. Lapin's own pack lists none,
/// so a project that adds none reports none. A practice is the user's to check: every value is the pack writer's, indicative.
/// </summary>
public sealed class BestPracticeRuleSection : IRuleSection
{
    public const string SectionKey = "bestPractices";
    public string Key => SectionKey;
    public string Label => "Best practices";

    public static readonly BestPracticeRuleSection Instance = new();

    const int MaxItems = 20;

    /// <summary>
    /// A measure the checks can report and a best practice can read: its key (a project's pack names it), the name it shows,
    /// its unit (none for a ratio), the bounds a limit may take, what the run measures for it, and the elements it reads and
    /// the ones it does not read yet — the last said on every run, so a Pass is never read as covering them (issue #185).
    /// </summary>
    public sealed record Metric(string Key, string Name, string Unit, double Min, double Max, string Reads, string Measured, string NotMeasured);

    /// <summary>The measures a best practice may read today; a later clause adds one beside them, never in their place.</summary>
    public static readonly Metric[] Metrics =
    [
        new("concrete.leverArm", "Lever arm z/d", "", 0.5, 1.0,
            "the z/d of a concrete bar's bending design at the face and combination that set its bending reinforcement (not measured where As,min governs)",
            "concrete beams in bending", "slabs and columns"),
    ];

    public static Metric? MetricOf(string key) => Metrics.FirstOrDefault(m => m.Key == key);

    /// <summary>What a listed practice reads and what it leaves out: the sentence the run's notes and the interface say.</summary>
    public sealed record Scope(string Key, string Name, string Measured, string NotMeasured)
    {
        public string Sentence => $"{Name} is read on {Measured} only. Not measured yet: {NotMeasured}.";
    }

    /// <summary>Each listed practice's scope, once, in the pack's order.</summary>
    public static List<Scope> ScopeOf(IReadOnlyList<Rule> rules) =>
        rules.Select(r => MetricOf(r.Key)).OfType<Metric>().DistinctBy(m => m.Key)
            .Select(m => new Scope(m.Key, m.Name, m.Measured, m.NotMeasured)).ToList();

    public JsonObject Default => new() { ["items"] = new JsonArray() };

    /// <summary>
    /// A pack's best practices, checked and completed: a list of at most <see cref="MaxItems"/> practices, each a known measure
    /// once, with a limit within the measure's bounds and an optional label (80 characters) and source (120). A wrong one is
    /// refused with why; a section left out lists none.
    /// </summary>
    public JsonObject Check(JsonNode? section)
    {
        if (section is null) return Default;
        if (section is not JsonObject o) throw new CommandException("The best practices are an object: {items}.");
        if (o["items"] is null) return Default;
        if (o["items"] is not JsonArray given) throw new CommandException("The best practices are a list: [{key, limit, label, source}].");
        if (given.Count > MaxItems) throw new CommandException($"A pack lists at most {MaxItems} best practices.");
        var items = new JsonArray();
        var seen = new HashSet<string>(StringComparer.Ordinal);
        foreach (var n in given)
        {
            if (n is not JsonObject r) throw new CommandException("A best practice is {key, limit, label, source}.");
            var key = r["key"] is JsonValue kv && kv.TryGetValue<string>(out var k) && k.Trim() is { Length: > 0 } kt
                ? kt : throw new CommandException("A best practice names its key.");
            var metric = MetricOf(key) ?? throw new CommandException($"Lapin cannot measure „{key}”: {string.Join(", ", Metrics.Select(m => m.Key))}.");
            if (!seen.Add(key)) throw new CommandException($"The best practice „{metric.Name}” is listed twice: give it one limit.");
            if (r["limit"] is null) throw new CommandException($"{metric.Name}: give its limit.");
            var limit = RulePacks.Num(r, new JsonObject(), "limit", metric.Min, metric.Max, $"{metric.Name}'s limit");
            var label = Text(r["label"], 80, $"{metric.Name}'s label") ?? metric.Name;
            var source = Text(r["source"], 120, $"{metric.Name}'s source");
            var item = new JsonObject { ["key"] = key, ["limit"] = limit, ["label"] = label };
            if (source != null) item["source"] = source;
            items.Add((JsonNode)item);
        }
        return new JsonObject { ["items"] = items };
    }

    static string? Text(JsonNode? n, int max, string what)
    {
        if (n is null) return null;
        if (n is not JsonValue v || !v.TryGetValue<string>(out var t)) throw new CommandException($"{what} is a text.");
        return t.Trim() is { Length: > 0 } tt ? tt.Length <= max ? tt : throw new CommandException($"{what} is at most {max} characters.") : null;
    }

    /// <summary>A practice as the project's pack lists it.</summary>
    public sealed record Rule(string Key, double Limit, string Label, string? Source);

    static readonly ConditionalWeakTable<JsonObject, IReadOnlyList<Rule>> Cache = new();

    /// <summary>The practices of the project's pack (none for Lapin's, or for a section that does not read).</summary>
    public static IReadOnlyList<Rule> Rules(IModelView m)
    {
        if (RulePacks.RawSection(m, SectionKey) is not { } raw) return [];
        // A section that does not read is left to throw: the design run notes it, as it notes a bad design value.
        return Cache.GetValue(raw, r => Read(Instance.Check(r)));
    }

    static IReadOnlyList<Rule> Read(JsonObject checkedSection) =>
        checkedSection["items"]!.AsArray().Select(n => new Rule(
            (string)n!["key"]!, (double)n["limit"]!, (string)n["label"]!, (string?)n["source"])).ToList();

    /// <summary>
    /// What a check measured for a best practice to read: the measure's key, the element, the value and its combination. No value
    /// where the element gives none to read (the lever arm where As,min governs), with why in <paramref name="NotMeasured"/>.
    /// </summary>
    public sealed record Measure(string Key, string ElementId, string ElementName, double? Value, string? Combination, string? CombinationName, string? NotMeasured = null);

    /// <summary>
    /// One practice checked against the design: its value, its limit, pass or fail, and where it was read. A row with no value is
    /// neither: <see cref="Ok"/> is null ("not measured", with why), never a Fail.
    /// </summary>
    public sealed record Result(string Key, string Label, double Limit, string? Source, string ElementId, string ElementName, double? Value, string? Combination, string? CombinationName, string? NotMeasured = null)
    {
        public bool? Ok => Value is { } v ? v <= Limit + 1e-9 : null;
    }

    /// <summary>
    /// Each practice against each measure it reads: in the pack's order, then the elements' (the design run's), one result an
    /// element. A practice the model gives no measure for reports nothing, while the run's notes still say what it does not
    /// measure (<see cref="ScopeOf"/>).
    /// </summary>
    public static List<Result> Evaluate(IReadOnlyList<Rule> rules, IEnumerable<Measure> measures)
    {
        var all = measures.ToList();
        var results = new List<Result>();
        foreach (var rule in rules)
            foreach (var measure in all.Where(x => x.Key == rule.Key))
                results.Add(new Result(rule.Key, rule.Label, rule.Limit, rule.Source, measure.ElementId, measure.ElementName, measure.Value, measure.Combination, measure.CombinationName, measure.NotMeasured));
        return results;
    }
}
