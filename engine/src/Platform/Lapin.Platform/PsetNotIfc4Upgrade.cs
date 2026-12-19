using System.Text.Json.Nodes;
using Lapin.Model;

namespace Lapin.Platform;

/// <summary>
/// A project saved while Lapin's standard sets held properties IFC 4 ADD2 TC1 does not define (the user's decision of 18.12.2026):
/// Pset_RoofCommon's ProjectedArea and TotalArea (IFC 2x3's) and Pset_ChimneyCommon's AcousticRating. A value the user gave one of
/// them, on an element or a type, moves to the user's own set (Lapin_Parameters) under the same name, kept as it was (its kind, value,
/// formula, instance default), so nothing typed is lost and no Pset_ set is written with a property IFC 4 does not have. When
/// Lapin_Parameters already has that name, the moved one is named „ProjectedArea (Pset_RoofCommon)”. Nothing to move, nothing changes,
/// so it needs no mark of its own: it runs on every open and finds nothing the second time.
/// </summary>
public sealed class PsetNotIfc4Upgrade : IProjectUpgrade
{
    /// <summary>The (set, property) pairs no longer among the standard sets.</summary>
    public static readonly (string Set, string Property)[] Removed =
        [("Pset_RoofCommon", "ProjectedArea"), ("Pset_RoofCommon", "TotalArea"), ("Pset_ChimneyCommon", "AcousticRating")];

    static bool IsRemoved(JsonObject p) =>
        Params.SetOf(p) is { } set && (string?)p["name"] is { } name
        && Removed.Any(r => string.Equals(r.Set, set, StringComparison.OrdinalIgnoreCase) && string.Equals(r.Property, name, StringComparison.OrdinalIgnoreCase));

    public (IReadOnlyList<Entity> Entities, IReadOnlyList<Relation> Relations) Upgrade(IReadOnlyList<Entity> entities, IReadOnlyList<Relation> relations)
    {
        List<Entity>? changed = null;
        for (var i = 0; i < entities.Count; i++)
        {
            var e = entities[i];
            if (e.Attrs["params"] is not JsonArray list || !list.OfType<JsonObject>().Any(IsRemoved)) continue;
            var moved = (JsonArray)list.DeepClone();
            foreach (var p in moved.OfType<JsonObject>().Where(IsRemoved).ToList())
            {
                var set = Params.SetOf(p)!;
                var name = (string)p["name"]!;
                p.Remove("pset");
                if (moved.OfType<JsonObject>().Any(o => o != p && Params.Same(o, null, name))) p["name"] = $"{name} ({set})";
            }
            var attrs = e.CloneAttrs();
            attrs["params"] = moved;
            (changed ??= [.. entities])[i] = e.With(attrs: attrs);
        }
        return (changed ?? entities, relations);
    }
}
