using System.Text.Json.Nodes;
using Lapin.Model;
using Lapin.Platform;

namespace Lapin.Architecture;

/// <summary>
/// Wall types: an IfcWallType carrying its IfcMaterialLayerSet (through an
/// IfcRelAssociatesMaterial). The walls of a type each lay its layers with
/// their own IfcMaterialLayerSetUsage, the axis on the core.
/// </summary>
public static class WallTypes
{
    /// <summary>
    /// The type new walls get when none is chosen: render, brick (the core), plaster; the brick goes down into the floor's
    /// layers ranked under it (decision 497's ↓, decision 500), so it stands on the structural slab through its finish and
    /// screed. Made on first use, so the walls and types of a project made before stay as they are.
    /// </summary>
    public static readonly IReadOnlyList<LayerSpec> DefaultLayers =
    [
        new("Render", 0.02),
        new("Brick", 0.25, Core: true, ExtendDown: true),
        new("Plaster", 0.015),
    ];

    public static Entity? LayerSetOf(IModelView m, string typeId) => LayerSets.Of(m, typeId);

    public static IReadOnlyList<MaterialLayer> LayersOf(IModelView m, string typeId) => LayerSets.LayersOf(m, typeId);

    /// <summary>A lintel rule as a command gives it, checked.</summary>
    public static JsonObject ParseLintels(JsonNode node)
    {
        // Lintels switched off however a caller says it (report #384): false, "none", [] or {"enabled": false}, and {"mode": "none"}
        // with no height; true is the default rule, a mode alone ("cast", "precast") that mode with the default's numbers.
        if (Shorthand(node) is { } shorthand) return shorthand.ToJson();
        var rule = LintelRule.From(node) ?? throw new CommandException(
            "The lintel rule is unreadable: give false (none), true (the default), a mode (\"none\", \"cast\" or \"precast\"), or an object {mode, bearing, height, …}.");
        if (rule.Mode == "none" && !(rule.Height > 0)) return NoLintels.ToJson();
        if (Lintels.Problems(rule) is { Count: > 0 } problems) throw new CommandException($"Lintels: {string.Join("; ", problems)}.");
        return rule.ToJson();
    }

    /// <summary>A wall type's rule for no lintels: mode none, the default's numbers kept for when it is switched back on.</summary>
    public static readonly LintelRule NoLintels = LintelRule.Default with { Mode = "none" };

    /// <summary>The rule a short form gives (<see cref="ParseLintels"/>); null for an object of a rule's own numbers.</summary>
    static LintelRule? Shorthand(JsonNode node)
    {
        switch (node)
        {
            case JsonValue v when v.TryGetValue<bool>(out var on): return on ? LintelRule.Default : NoLintels;
            case JsonValue v when v.TryGetValue<string>(out var mode):
                return mode.Trim().ToLowerInvariant() switch
                {
                    "none" or "off" or "" => NoLintels,
                    "precast" => LintelRule.Default,
                    "cast" => LintelRule.Default with { Mode = "cast" },
                    _ => throw new CommandException($"Unknown lintel mode \"{mode}\": none, cast or precast."),
                };
            case JsonArray { Count: 0 }: return NoLintels;
            case JsonObject o when o["enabled"] is JsonValue ev && ev.TryGetValue<bool>(out var enabled):
                if (!enabled) return NoLintels;
                // {"enabled": true, …}: the rest is the rule (the default's when that is all).
                return o.Count == 1 ? LintelRule.Default : null;
            default: return null;
        }
    }

    public static IReadOnlyList<LayerSpec> ParseLayers(JsonNode? node) => LayerSets.Parse(node, "A wall type");

    public static void Validate(IReadOnlyList<LayerSpec> layers) => LayerSets.Validate(layers, "A wall type");

    public static string DefaultName(IReadOnlyList<LayerSpec> layers)
    {
        var core = layers.FirstOrDefault(l => l.Core) ?? layers.MaxBy(l => l.Thickness)!;
        return $"{core.Material} wall {LayerSets.Millimetres(layers.Sum(l => l.Thickness))}";
    }

    public static Entity Create(IEdit edit, string? name, IReadOnlyList<LayerSpec> layers, string? mark = null, JsonNode? zones = null, JsonNode? lintels = null, JsonArray? sweeps = null)
    {
        Validate(layers);
        var typeName = string.IsNullOrWhiteSpace(name) ? DefaultName(layers) : name.Trim();
        var attrs = new JsonObject();
        if (mark != null) attrs["mark"] = mark;
        if (zones is JsonArray { Count: > 0 }) attrs["zones"] = WallZones.Parse(edit, zones);
        if (lintels != null) attrs["lintels"] = ParseLintels(lintels);
        // Its sweeps and reveals (decision 298), as WallSweepTypes.Parse gives them.
        if (sweeps is { Count: > 0 }) attrs[WallSweepTypes.Key] = sweeps;
        var type = new Entity(edit.NewId(), IfcClass.WallType, typeName, attrs, "STANDARD");
        edit.Add(type);
        LayerSets.Attach(edit, type, layers);
        return type;
    }

    /// <summary>The first wall type of the project, or the default one, made on first use.</summary>
    public static Entity EnsureDefault(IEdit edit) =>
        edit.Model.OfClass(IfcClass.WallType).FirstOrDefault() ?? Create(edit, null, DefaultLayers);

    /// <summary>
    /// A changed type: its name, and its layers rewritten in its own layer set.
    /// Every wall of the type keeps its axis on the (new) core, mirrored for a
    /// flipped wall. Its sweeps given (decision 298), its walls' sweeps follow.
    /// </summary>
    public static void Update(IEdit edit, Entity type, string? name, IReadOnlyList<LayerSpec>? layers, JsonNode? zones = null, JsonNode? lintels = null, JsonArray? sweeps = null)
    {
        if (sweeps != null) WallSweepTypes.Set(edit, type, sweeps);
        if (name != null)
        {
            var trimmed = name.Trim();
            if (trimmed.Length == 0) throw new CommandException("A type's name cannot be empty.");
            // The type as it is now: the sweeps just set on it stay (forum topic 268: saved with its name, the type lost them).
            edit.Replace(edit.Model.Get(type.Id)!.With(name: trimmed));
        }
        if (lintels != null)
        {
            var current = edit.Model.Get(type.Id)!;
            var attrs = current.CloneAttrs();
            attrs["lintels"] = ParseLintels(lintels);
            edit.Replace(current.With(attrs: attrs));
        }
        if (zones != null)
        {
            var current = edit.Model.Get(type.Id)!;
            var attrs = current.CloneAttrs();
            var parsed = WallZones.Parse(edit, zones);
            if (parsed.Count == 0) attrs.Remove("zones"); else attrs["zones"] = parsed;
            edit.Replace(current.With(attrs: attrs));
        }
        if (layers == null) return;
        Validate(layers);
        // Where each kept reference line is, read before the shared set changes (GitHub #377: read after, the line moved with the layers).
        var kept = WallReference.BeforeOfType(edit.Model, type.Id);
        LayerSets.Rewrite(edit, edit.Model.Get(type.Id)!, layers);
        foreach (var wall in edit.Model.RelatedOf(type.Id, IfcClass.RelDefinesByType).Where(w => w.Class == IfcClass.Wall).ToList())
            Walls.LayOut(edit, wall, edit.Model.Get(type.Id)!, kept.GetValueOrDefault(wall.Id));
    }
}
