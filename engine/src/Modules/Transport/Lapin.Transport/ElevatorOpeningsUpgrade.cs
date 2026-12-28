using System.Text.Json.Nodes;
using Lapin.Architecture;
using Lapin.Geometry;
using Lapin.Model;
using Lapin.Platform;

namespace Lapin.Transport;

/// <summary>
/// A project saved before in-app report #389 (decision 4845) or before the shafts were sized after makers' tables (decision
/// 4902): a lift whose shaft has no size of its own now takes the one its car and drive give (for most cars a shallower shaft,
/// 1600 × 1800 for a 630 kg car of 1100 × 1400 where it was 1600 × 2100), so the floors' openings an older build cut for it are
/// made the shaft's again as the project opens (only those that differ by more than 0.1 mm; nothing else changes, and a
/// project whose openings already match comes back as it was). A shaft whose width and depth were typed keeps them, and its
/// openings; walls drawn round a shaft do not follow.
/// </summary>
public sealed class ElevatorOpeningsUpgrade : IProjectUpgrade
{
    public (IReadOnlyList<Entity> Entities, IReadOnlyList<Relation> Relations) Upgrade(IReadOnlyList<Entity> entities, IReadOnlyList<Relation> relations)
    {
        var openings = entities.Where(e => e.Class == IfcClass.OpeningElement && e.Str(TransportModule.OpeningKey) != null).ToList();
        if (openings.Count == 0) return (entities, relations);
        var m = new ModelSnapshot(entities, relations);
        var changed = new Dictionary<string, Entity>();
        foreach (var group in openings.GroupBy(o => o.Str(TransportModule.OpeningKey)!))
        {
            if (m.Get(group.Key) is not { } lift || !TransportModule.IsLift(lift)) continue;
            if (ElevatorLayout.Resolve(m, lift, out _) is not { } l || l.Spec.Vacuum) continue;
            var outer = l.Outer.Select(p => new Vec2(Math.Round(p.X, 5), Math.Round(p.Y, 5))).ToList();
            foreach (var o in group)
            {
                if (Same(o.Attrs["contour"], outer)) continue;
                var attrs = o.CloneAttrs();
                attrs["contour"] = Slabs.ContourJson(outer);
                changed[o.Id] = o.With(attrs: attrs);
            }
        }
        if (changed.Count == 0) return (entities, relations);
        return ([.. entities.Select(e => changed.TryGetValue(e.Id, out var c) ? c : e)], relations);
    }

    /// <summary>Whether a stored contour is the shaft's: as many corners, each within 0.1 mm.</summary>
    static bool Same(JsonNode? contour, IReadOnlyList<Vec2> outer)
    {
        if (contour is not JsonArray pts || pts.Count != outer.Count) return false;
        for (var i = 0; i < pts.Count; i++)
        {
            if (pts[i] is not JsonArray p || p.Count < 2 || Json.Number(p[0]) is not { } x || Json.Number(p[1]) is not { } y) return false;
            if (Math.Abs(x - outer[i].X) > 1e-4 || Math.Abs(y - outer[i].Y) > 1e-4) return false;
        }
        return true;
    }
}
