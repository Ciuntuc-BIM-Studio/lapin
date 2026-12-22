using System.Text;
using System.Text.Json.Nodes;
using Lapin.Model;
using Lapin.Platform;

namespace Lapin.Studio;

/// <summary>
/// A project saved before decisions 4334 and 4337 keeps its placed parts cut as it drew them: placed parts are now cut by the elements ranked
/// over them only when asked (their own <c>cutByOthers</c>, their part type's, or the project's <see cref="CutOrder.PartsCutKey"/>),
/// so an older project that has placed parts gets the project's setting on (its cut order made when it has none, its id derived from
/// the project's so opening twice gives the same one); then the project is marked <see cref="ProjectRevs.PartCuts"/>. A project
/// without parts is only marked. The setting is the Cut order dialog's, to turn off.
/// </summary>
public sealed class PartCutsUpgrade : IProjectUpgrade
{
    public (IReadOnlyList<Entity> Entities, IReadOnlyList<Relation> Relations) Upgrade(IReadOnlyList<Entity> entities, IReadOnlyList<Relation> relations)
    {
        if (entities.FirstOrDefault(e => e.Class == IfcClass.Project) is not { } project) return (entities, relations);
        if ((Json.Number(project.Attrs[ProjectRevs.PartCutsKey]) ?? 0) >= ProjectRevs.PartCuts) return (entities, relations);
        var hasParts = entities.Any(e => Parts.IsInstance(e) || e.Class == FamilyPartUpgrade.OldInstanceClass);
        var es = new List<Entity>(entities.Count + 1);
        var order = false;
        foreach (var e in entities)
        {
            if (e.Id == project.Id)
            {
                var attrs = e.CloneAttrs();
                attrs[ProjectRevs.PartCutsKey] = ProjectRevs.PartCuts;
                es.Add(e.With(attrs: attrs));
            }
            else if (hasParts && e.Class == CutOrder.Class && !order)
            {
                order = true;
                var attrs = e.CloneAttrs();
                attrs[CutOrder.PartsCutKey] = true;
                es.Add(e.With(attrs: attrs));
            }
            else es.Add(e);
        }
        if (hasParts && !order)
        {
            var id = GlobalId.FromGuid(new Guid(Md5.HashData(Encoding.UTF8.GetBytes("lapin-part-cuts:" + project.Id))));
            es.Add(new Entity(id, CutOrder.Class, "Cut order", new JsonObject { ["priorities"] = new JsonObject(), [CutOrder.PartsCutKey] = true }));
        }
        return (es, relations);
    }
}
