using System.Text.Json.Nodes;
using Lapin.Model;

namespace Lapin.Platform;

/// <summary>One value a command's last run can take again (<see cref="AdjustLast"/>): an argument's name, its kind, its bounds.</summary>
/// <param name="Kind">length (metres), angle (degrees), count (a whole number), factor (a plain number), vector (lengths, [x, y] or [x, y, z]),
/// choice (one of <paramref name="Options"/>, offered by its index: what several regions become, docs/plan-sketch-regions-parts.md R1).</param>
/// <param name="Carries">For a vector: the arguments holding a point that moves by the same change (a move's drop point, <c>at</c>).</param>
/// <param name="Options">For a choice: the words the argument takes, in the order the panel lists them.</param>
public sealed record AdjustParam(string Name, string Kind, double? Min = null, double? Max = null, string? Carries = null, IReadOnlyList<string>? Options = null)
{
    /// <summary>The value as the command was given it: one number, or a vector's numbers; null when the arguments do not hold one.</summary>
    public IReadOnlyList<double>? ValueIn(JsonObject args)
    {
        var v = args[Name];
        if (Kind == "choice")
        {
            var i = Options is { } os && v is JsonValue sv && sv.TryGetValue<string>(out var w) ? os.ToList().IndexOf(w) : -1;
            return i >= 0 ? [i] : null;
        }
        if (Kind == "vector")
        {
            if (v is not JsonArray { Count: 2 or 3 } a) return null;
            var xs = a.Select(Json.Number).ToList();
            return xs.All(x => x is { } d && double.IsFinite(d)) ? [.. xs.Select(x => x!.Value)] : null;
        }
        return v is JsonValue && Json.Number(v) is { } n && double.IsFinite(n) ? [n] : null;
    }

    /// <summary>A new value checked against the kind and the bounds, as the command's argument; refused with a sentence.</summary>
    public JsonNode Check(JsonNode? value, IReadOnlyList<double> was)
    {
        if (Kind == "choice")
        {
            var os = Options ?? [];
            if (value is JsonValue sv && sv.TryGetValue<string>(out var word) && os.Contains(word)) return JsonValue.Create(word);
            if (Json.Number(value) is { } k && Math.Abs(k - Math.Round(k)) < 1e-9 && k >= 0 && k < os.Count) return JsonValue.Create(os[(int)k]);
            throw new CommandException($"„{Name}” is one of {string.Join(", ", os)}.");
        }
        if (Kind == "vector")
        {
            var xs = value is JsonArray a ? a.Select(Json.Number).ToList() : [];
            if (xs.Count != was.Count || xs.Any(x => x is not { } d || !double.IsFinite(d)))
                throw new CommandException($"„{Name}” is {was.Count} lengths, [{string.Join(", ", Enumerable.Repeat("…", was.Count))}].");
            return new JsonArray([.. xs.Select(x => (JsonNode)JsonValue.Create(x!.Value))]);
        }
        if (Json.Number(value) is not { } n || !double.IsFinite(n)) throw new CommandException($"„{Name}” is a number.");
        if (Kind == "count" && Math.Abs(n - Math.Round(n)) > 1e-9) throw new CommandException($"„{Name}” is a whole number.");
        if (Min is { } min && n < min) throw new CommandException($"„{Name}” is at least {min}.");
        if (Max is { } max && n > max) throw new CommandException($"„{Name}” is at most {max}.");
        return Kind == "count" ? JsonValue.Create((int)Math.Round(n)) : JsonValue.Create(n);
    }
}

/// <summary>
/// The commands Adjust last operation can do again with other values (docs/plan-adjust-last.md, decision 4801; Blender's Adjust
/// Last Operation, seen in Rust3D, the owner's request of 28.12.2026), and which of their arguments: the declarative list, read by
/// the engine (<see cref="Session.AdjustFor"/>) and by scripts/command-catalogue.mjs, which writes each command's <c>adjust</c> in
/// catalogue.json. One line per command, as <c>Adjust("name", Kind("arg", min: …, max: …), …),</c>: the script reads them so.
/// A value is offered only when the command's arguments hold it (a move has <c>by</c>, a rotation <c>angle</c>, an offset through
/// a point no distance).
/// </summary>
public static class AdjustLast
{
    static AdjustParam Length(string name, double? min = null, double? max = null) => new(name, "length", min, max);
    static AdjustParam Angle(string name, double? min = null, double? max = null) => new(name, "angle", min, max);
    static AdjustParam Count(string name, double? min = null, double? max = null) => new(name, "count", min, max);
    static AdjustParam Factor(string name, double? min = null, double? max = null) => new(name, "factor", min, max);
    static AdjustParam Vector(string name, string? carries = null) => new(name, "vector", Carries: carries);
    static AdjustParam Choice(string name, params string[] options) => new(name, "choice", Options: options);
    static KeyValuePair<string, AdjustParam[]> Adjust(string command, params AdjustParam[] ps) => new(command, ps);

    /// <summary>Each adjustable command and the arguments it may take again, in the order the panel shows them.</summary>
    public static readonly IReadOnlyDictionary<string, AdjustParam[]> Commands = new Dictionary<string, AdjustParam[]>(
    [
        Adjust("drafting.offset", Length("distance", min: 0.000001)),
        Adjust("element.offset", Length("distance")),
        Adjust("drafting.transform", Vector("by"), Angle("angle"), Factor("factor")),
        Adjust("element.transform", Vector("by", carries: "at"), Angle("angle")),
        Adjust("element.array", Count("count", min: 2, max: 10000), Vector("step"), Vector("fit"), Angle("angle", min: -360, max: 360), Length("spacing", min: 0.000001), Count("rows", min: 1, max: 1000), Vector("rowStep"), Length("offset")),
        Adjust("drafting.fillet", Length("radius", min: 0)),
        Adjust("drafting.chamfer", Length("distance", min: 0), Length("d1", min: 0), Length("d2", min: 0)),
        Adjust("studio.pushPull", Length("distance")),
        // An edge, a vertex or a line of a solid moved (the gizmo's arrow dragged, Move on a sub-pick): its displacement again.
        Adjust("studio.moveSub", Vector("by")),
        Adjust("studio.extrudeNew", Length("distance")),
        Adjust("studio.extrudeRegions", Length("distance"), Choice("mode", "new", "each", "join", "cut", "intersect", "auto")),
        Adjust("studio.lightString", Count("count", min: 2, max: 10000), Length("spacing", min: 0.000001), Length("sag", min: 0)),
    ], StringComparer.Ordinal);

    /// <summary>The values <paramref name="command"/> run with <paramref name="args"/> offers again (empty when none).</summary>
    public static IReadOnlyList<(AdjustParam Param, IReadOnlyList<double> Value)> Offered(string command, JsonObject args) =>
        Commands.TryGetValue(command, out var ps) ? [.. ps.Select(p => (p, p.ValueIn(args))).Where(x => x.Item2 != null).Select(x => (Param: x.p, Value: x.Item2!))] : [];
}
