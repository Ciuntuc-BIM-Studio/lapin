using System.Text.Json.Nodes;
using Lapin.Platform;

namespace Lapin.Archicad.Gsm;

/// <summary>
/// The name map for Archicad's library parts (docs/plan-bim-bridge.md §3 and §8, stage AC4, decision 1061), the twin of the Revit
/// import's: for each Lapin field of a door or window, a column, a beam and an object, the GDL parameter names that mean it, most likely
/// first. A library part is its author's (Graphisoft's <c>gs_frame_thk</c>, a maker's <c>FrameDepth</c>), so the map is a rule pack
/// (<c>lapin-archicad-name-map</c> v1, JSON): Lapin's built-in one (<c>Rules/archicad-name-map.json</c>, embedded) after any the user gives.
/// Names are compared without case. The live receive asks Tapir for the same names (<see cref="ArchicadGdl.Names"/>).
/// </summary>
public sealed class GdlNameMap
{
    public const string Format = "lapin-archicad-name-map";

    readonly List<JsonObject> _packs;

    GdlNameMap(List<JsonObject> packs) => _packs = packs;

    static JsonObject? _builtIn;

    /// <summary>The built-in pack, as embedded.</summary>
    public static JsonObject BuiltIn
    {
        get
        {
            if (_builtIn != null) return _builtIn;
            using var s = typeof(GdlNameMap).Assembly.GetManifestResourceStream("archicad-name-map.json") ?? throw new InvalidOperationException("The built-in Archicad name map is missing.");
            return _builtIn = Parse(new StreamReader(s).ReadToEnd());
        }
    }

    /// <summary>The built-in map after the user's packs (their texts, most important first); a pack of another format or version is refused.</summary>
    public static GdlNameMap Load(IEnumerable<string>? userPacks = null)
    {
        var packs = new List<JsonObject>();
        foreach (var text in userPacks ?? []) packs.Add(Parse(text));
        packs.Add(BuiltIn);
        return new GdlNameMap(packs);
    }

    static JsonObject Parse(string text)
    {
        JsonObject? o;
        try { o = JsonNode.Parse(text) as JsonObject; }
        catch (System.Text.Json.JsonException) { throw new CommandException("The name map is not JSON."); }
        if (o == null || (string?)o["format"] != Format) throw new CommandException($"The name map is not a {Format} file.");
        if (o["version"] is not JsonValue v || !v.TryGetValue<int>(out var n) || n != 1) throw new CommandException("The name map was written for a newer Lapin.");
        return o;
    }

    /// <summary>The names a group's field is read from, every pack's in order (the user's first).</summary>
    public IReadOnlyList<string> Names(string group, string field) =>
        [.. _packs.SelectMany(p => (p[group]?[field] as JsonArray ?? []).Select(x => (string?)x).OfType<string>()).Distinct(StringComparer.OrdinalIgnoreCase)];

    /// <summary>Every name a group gives, whatever the field (the live receive asks Tapir for these).</summary>
    public IReadOnlyList<string> AllNames(string group) =>
        [.. _packs.SelectMany(p => (p[group] as JsonObject)?.SelectMany(kv => (kv.Value as JsonArray ?? []).Select(x => (string?)x).OfType<string>()) ?? []).Distinct(StringComparer.OrdinalIgnoreCase)];

    /// <summary>A field read from a part's parameters: the parameter that holds it; null when none of its names is there with a value.</summary>
    public GdlParameter? Read(GdlPart part, string group, string field)
    {
        foreach (var name in Names(group, field))
            if (part.Parameter(name) is { IsArray: false, Value: not null } p) return p;
        return null;
    }

    /// <summary>A number a field holds; null when not named or not a number.</summary>
    public double? Number(GdlPart part, string group, string field) =>
        Read(part, group, field)?.Value is JsonValue v && v.TryGetValue<double>(out var d) ? d : Read(part, group, field)?.Value is JsonValue w && w.TryGetValue<int>(out var i) ? i : null;

    /// <summary>A text a field holds; null when not named or empty.</summary>
    public string? Text(GdlPart part, string group, string field) =>
        Read(part, group, field)?.Value is JsonValue v && v.TryGetValue<string>(out var s) && s.Trim().Length > 0 ? s.Trim() : null;

    /// <summary>
    /// The user's operation rules (<c>windowOperations</c>, <c>doorOperations</c>: <c>{parameter, equals | contains, operation}</c>, a Lapin
    /// configurator operation such as <c>side-left</c>): the first that holds; null when none does.
    /// </summary>
    public (string Operation, string Parameter)? Operation(GdlPart part, bool door)
    {
        foreach (var rule in _packs.SelectMany(p => (p[door ? "doorOperations" : "windowOperations"] as JsonArray ?? []).OfType<JsonObject>()))
        {
            if ((string?)rule["parameter"] is not { } name || (string?)rule["operation"] is not { Length: > 0 } op) continue;
            if (part.Parameter(name) is not { Value: JsonValue v } p) continue;
            var text = v.TryGetValue<string>(out var s) ? s : v.ToJsonString();
            if (rule["equals"] is JsonValue eq && string.Equals(eq.TryGetValue<string>(out var es) ? es : eq.ToJsonString(), text, StringComparison.OrdinalIgnoreCase)) return (op, p.Name);
            if ((string?)rule["contains"] is { Length: > 0 } c && text.Contains(c, StringComparison.OrdinalIgnoreCase)) return (op, p.Name);
        }
        return null;
    }
}
