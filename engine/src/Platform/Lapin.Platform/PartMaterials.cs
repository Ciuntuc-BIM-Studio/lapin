using System.Text.Json.Nodes;
using Lapin.Model;

namespace Lapin.Platform;

/// <summary>
/// A material given to one part of an element (forum topic 660, decision 5061): a lamp's bulb in an imported fixture made of a
/// material that lights, a handle of a piece of furniture another colour. Kept on the element as <see cref="Key"/>
/// (<c>{partKey: materialId}</c>) and laid over its built parts by a geometry filter, so the 3D view, plans, sections, exports,
/// quantities and the lights (a glowing material's parts, <see cref="Lighting.Lights.Sources"/>) all read the same parts; the
/// element's body, its file's geometry and its other parts stay as they were. A part is named by its key (<c>part:3</c> of an
/// imported body, <c>layer:0</c> of a wall), as the Part selection level picks it. A key the element no longer has, or a
/// material gone, is passed over.
/// </summary>
public static class PartMaterials
{
    public const string Key = "materialsByPart";

    /// <summary>The element's own materials by part key, those still materials of the project.</summary>
    public static IReadOnlyDictionary<string, string> Of(IModelView m, Entity e)
    {
        if (e.Attrs[Key] is not JsonObject o || o.Count == 0) return new Dictionary<string, string>();
        var d = new Dictionary<string, string>(StringComparer.Ordinal);
        foreach (var (k, v) in o)
            if ((string?)v is { Length: > 0 } id && m.Get(id) is { Class: IfcClass.Material }) d[k] = id;
        return d;
    }

    public static void Register(IModuleRegistry r)
    {
        r.Service<IGeometryFilter>(new Filter());

        // {id, key | keys: [...], material: id | null}: the parts named take the material (null: back to their own). One undo step.
        r.Command("element.setPartMaterial", "Set part material", (ctx, a) =>
        {
            var id = (string?)a["id"] ?? throw new CommandException("Which element? (id)");
            var e = ctx.Model.Get(id) ?? throw Refusal.Gone(id);
            if (e.Class is IfcClass.Material or IfcClass.Project or IfcClass.Site or IfcClass.Building or IfcClass.BuildingStorey || e.Class.EndsWith("Type", StringComparison.Ordinal))
                throw new CommandException("A part's material is set on an element's part.");
            var keys = a["keys"] is JsonArray ks ? ks.Select(k => (string?)k).OfType<string>().Distinct().ToList() : (string?)a["key"] is { Length: > 0 } one ? [one] : [];
            if (keys.Count == 0) throw new CommandException("Which part? (key: a part's key, as the Part selection level shows it)");
            string? material = null;
            if (a["material"] is not null)
            {
                material = (string?)a["material"] is { Length: > 0 } mid ? mid : throw new CommandException("The material's id, or null for the part's own.");
                if (ctx.Model.Get(material) is not { Class: IfcClass.Material }) throw new CommandException("There is no such material.");
            }
            // The parts it has now (before this filter's own: a key it set before is still a part's key).
            var have = (ctx.Query.Geometry(id)?.Parts ?? []).Select(p => p.Key).OfType<string>().ToHashSet(StringComparer.Ordinal);
            foreach (var k in keys)
                if (!have.Contains(k)) throw new CommandException($"„{e.Name}” has no part „{k}”.");
            var attrs = e.CloneAttrs();
            var own = attrs[Key] as JsonObject ?? new JsonObject();
            foreach (var k in keys)
            {
                if (material == null) own.Remove(k);
                else own[k] = material;
            }
            if (own.Count == 0) attrs.Remove(Key);
            else attrs[Key] = own;
            ctx.Replace(e.With(attrs: attrs));
            return null;
        });
    }

    /// <summary>The parts named take their materials; nothing changes for an element with none (null: the geometry as it was).</summary>
    sealed class Filter : IGeometryFilter
    {
        public ElementGeometry? Apply(Entity entity, ElementGeometry geometry, IModelView model, IServices services)
        {
            if (entity.Attrs[Key] is not JsonObject { Count: > 0 } || geometry.Parts.Count == 0) return null;
            var own = Of(model, entity);
            if (own.Count == 0) return null;
            var changed = false;
            var parts = geometry.Parts.Select(p =>
            {
                if (p.Key is not { } k || !own.TryGetValue(k, out var mat) || mat == p.Material) return p;
                changed = true;
                return p with { Material = mat, Color = Materials.ColorOf(model, mat) };
            }).ToList();
            return changed ? geometry with { Parts = parts } : null;
        }
    }
}
