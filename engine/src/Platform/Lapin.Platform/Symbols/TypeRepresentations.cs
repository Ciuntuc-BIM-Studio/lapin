using System.Text.Json.Nodes;
using Lapin.Drawing.Views;
using Lapin.Geometry;
using Lapin.Model;

namespace Lapin.Platform;

/// <summary>
/// A type's drawn representations (decision 1022, docs/plan-multiview-symbols.md): the user's symbols a type is drawn by, besides
/// its body. In plan, one symbol for every level (<c>planSymbol</c>, docs/plan-user-extensibility.md §3.5) and one for each level of
/// development (<c>planSymbols</c>: {"100", "200", "300"}); in elevations and sections, one for its front, its side and its back
/// (<c>elevationSymbols</c>). A view at a level draws that level's symbol, else the nearest coarser one set, else the single one,
/// else the body seen from above; a side with no symbol is drawn by the body. Nothing set, the type draws as it always did.
/// </summary>
public static class TypeRepresentations
{
    public const string PlanSymbolKey = "planSymbol";
    public const string PlanSymbolsKey = "planSymbols";
    public const string ElevationSymbolsKey = "elevationSymbols";

    /// <summary>The levels of development a plan symbol is set for: a view at 350 or 400 draws the 300's.</summary>
    public static readonly int[] PlanLevels = [PlanDetail.Lod100, PlanDetail.Lod200, PlanDetail.Lod300];

    /// <summary>The sides an elevation symbol is set for: the front, a side (seen from the right; mirrored from the left), the back.</summary>
    public static readonly string[] Sides = ["front", "side", "back"];

    static string? Id(JsonNode? n) => n is JsonValue v && v.TryGetValue<string>(out var s) && s.Trim() is { Length: > 0 } t ? t : null;

    /// <summary>
    /// The symbol a view at level <paramref name="lod"/> draws the type's plan by: the level's own (the highest of 100, 200, 300 not
    /// above it), else the nearest coarser one set, else the single plan symbol; null, the body seen from above. A symbol that is
    /// gone (<paramref name="exists"/> false) counts as not set.
    /// </summary>
    public static string? PlanSymbolAt(JsonNode? spec, int lod, Func<string, bool>? exists = null)
    {
        bool Ok(string? id) => id != null && (exists == null || exists(id));
        var per = spec?[PlanSymbolsKey] as JsonObject;
        for (var i = PlanLevels.Length - 1; i >= 0; i--)
            if (PlanLevels[i] <= Math.Max(lod, PlanLevels[0]) && Id(per?[PlanLevels[i].ToString(System.Globalization.CultureInfo.InvariantCulture)]) is { } id && Ok(id)) return id;
        return Id(spec?[PlanSymbolKey]) is { } single && Ok(single) ? single : null;
    }

    /// <summary>
    /// The type's plan by level: each run of levels of development (<see cref="PlanDetail.Lods"/>, inclusive) drawing the same
    /// symbol (null: the body), coarsest first. One run, 100 to 400, when every level draws the same.
    /// </summary>
    public static List<(int Min, int Max, string? Symbol)> PlanBands(JsonNode? spec, Func<string, bool>? exists = null)
    {
        var o = new List<(int Min, int Max, string? Symbol)>();
        foreach (var lod in PlanDetail.Lods)
        {
            var id = PlanSymbolAt(spec, lod, exists);
            if (o.Count > 0 && o[^1].Symbol == id) o[^1] = (o[^1].Min, lod, id);
            else o.Add((lod, lod, id));
        }
        return o;
    }

    /// <summary>The symbol the type's <paramref name="side"/> (front, side, back) is drawn by in elevations and sections; null, its body.</summary>
    public static string? SideSymbol(JsonNode? spec, string side, Func<string, bool>? exists = null) =>
        Id((spec?[ElevationSymbolsKey] as JsonObject)?[side]) is { } id && (exists == null || exists(id)) ? id : null;

    /// <summary>Whether the type has any elevation symbol.</summary>
    public static bool HasSides(JsonNode? spec) => spec?[ElevationSymbolsKey] is JsonObject o && o.Any(kv => Id(kv.Value) != null);

    /// <summary>
    /// A slot map given to a type (<c>planSymbols</c> or <c>elevationSymbols</c>) merged into what it had: each slot a symbol's id, or
    /// null or "" to clear it; null as a whole clears them all. Null back when no slot is left (the key is then removed).
    /// </summary>
    public static JsonObject? MergeSlots(JsonNode? had, JsonNode? given, string key)
    {
        if (given is null) return null;
        if (given is not JsonObject g) throw new CommandException($"{key} is a map of slots to symbols.");
        var slots = key == PlanSymbolsKey ? PlanLevels.Select(l => l.ToString(System.Globalization.CultureInfo.InvariantCulture)).ToArray() : Sides;
        var o = had is JsonObject h ? (JsonObject)h.DeepClone() : [];
        foreach (var (slot, v) in g)
        {
            if (!slots.Contains(slot)) throw new CommandException($"„{slot}” is not a slot of {key}: {string.Join(", ", slots)}.");
            if (v is not null && v is not JsonValue) throw new CommandException($"{key}.{slot} is a symbol's id.");
            if (Id(v) is { } id) o[slot] = id; else o.Remove(slot);
        }
        // Kept in the slots' order, whatever order they came in.
        var sorted = new JsonObject();
        foreach (var s in slots) if (o[s] is { } x) sorted[s] = x.DeepClone();
        return sorted.Count > 0 ? sorted : null;
    }

    /// <summary>A symbol's linework in metres about its insertion point (x across, y up): its strokes, and its fills' outlines.</summary>
    public static List<SilhouetteStroke> Strokes(IModelView m, string symbolId)
    {
        if (Symbols.DefOf(m, symbolId) is not { } def) return [];
        var sd = SymbolRender.Render(m, def, Symbols.Resolver(m, def, null, null), 0.001);
        var o = new List<SilhouetteStroke>();
        foreach (var s in sd.Strokes) if (s.Pts.Count >= 2) o.Add(new SilhouetteStroke([.. s.Pts.Select(p => p * 0.001)], s.Closed));
        foreach (var f in sd.Fills) foreach (var loop in f.Loops) if (loop.Count >= 3) o.Add(new SilhouetteStroke([.. loop.Select(p => p * 0.001)], true));
        return o;
    }

    /// <summary>
    /// The drawn sides of an element of a type with elevation symbols, standing at <paramref name="foot"/> with its local axes
    /// <paramref name="x"/> and <paramref name="y"/> in the plan; null when the type has none.
    /// </summary>
    public static ElementElevations? Elevations(IModelView m, JsonNode? spec, Vec3 foot, Vec2 x, Vec2 y)
    {
        if (!HasSides(spec)) return null;
        bool Exists(string id) => Symbols.DefOf(m, id) != null;
        List<SilhouetteStroke>? Of(string side) => SideSymbol(spec, side, Exists) is { } id && Strokes(m, id) is { Count: > 0 } s ? s : null;
        var (front, side, back) = (Of("front"), Of("side"), Of("back"));
        return front == null && side == null && back == null ? null : new ElementElevations(foot, x, y, front, side, back);
    }
}
