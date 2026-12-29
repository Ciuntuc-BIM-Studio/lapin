using System.Text.Json.Nodes;
using Lapin.Model;
using Lapin.Platform;

namespace Lapin.Studio;

/// <summary>
/// A project saved before decision 4354 keeps its lofts' shapes: a loft left to its default now matches its profiles corner to corner
/// when every profile has as many corners (<see cref="Solids.LoftMatch.Auto"/>), where it matched them by length, so every loft of an
/// older project without a <c>match</c> gets <c>match: "length"</c> written, the way it was built: a part's loft bodies and a Studio
/// solid lofted between sketches. It is written on every such loft, not only those whose profiles have as many corners now: a part's
/// corners may come from its parameters, so a count is not known until it is placed, and by length is what all of them made. Ids,
/// names and everything else stay as they were; then the project is marked <see cref="ProjectRevs.LoftMatch"/>.
/// </summary>
public sealed class LoftMatchUpgrade : IProjectUpgrade
{
    public (IReadOnlyList<Entity> Entities, IReadOnlyList<Relation> Relations) Upgrade(IReadOnlyList<Entity> entities, IReadOnlyList<Relation> relations)
    {
        if (entities.FirstOrDefault(e => e.Class == IfcClass.Project) is not { } project) return (entities, relations);
        if ((Json.Number(project.Attrs[ProjectRevs.LoftMatchKey]) ?? 0) >= ProjectRevs.LoftMatch) return (entities, relations);
        var es = new List<Entity>(entities.Count);
        foreach (var e in entities)
        {
            if (e.Id == project.Id)
            {
                var attrs = e.CloneAttrs();
                attrs[ProjectRevs.LoftMatchKey] = ProjectRevs.LoftMatch;
                es.Add(e.With(attrs: attrs));
            }
            else if (IsLoftSolid(e) && e.Attrs["match"] == null)
            {
                var attrs = e.CloneAttrs();
                attrs["match"] = "length";
                es.Add(e.With(attrs: attrs));
            }
            else if (e.Class == Parts.TypeClass && Parts.DefOf(e) is { } def && LoftBodies(def).Any())
            {
                var made = (JsonObject)def.DeepClone();
                foreach (var b in LoftBodies(made).ToList()) b["match"] = "length";
                var attrs = e.CloneAttrs();
                attrs["def"] = made;
                es.Add(e.With(attrs: attrs));
            }
            else es.Add(e);
        }
        return (es, relations);
    }

    /// <summary>A Studio solid lofted between sketches.</summary>
    static bool IsLoftSolid(Entity e) => e.Str("operation") == "loft";

    /// <summary>A part definition's loft bodies with no <c>match</c> of their own.</summary>
    static IEnumerable<JsonObject> LoftBodies(JsonObject def) =>
        (def["bodies"] as JsonArray ?? []).OfType<JsonObject>().Where(b => (string?)b["op"] == "loft" && b["match"] == null);
}
