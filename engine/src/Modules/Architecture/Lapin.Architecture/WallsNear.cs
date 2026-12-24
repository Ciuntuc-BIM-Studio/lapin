using Lapin.Geometry;
using Lapin.Model;
using Lapin.Platform;

namespace Lapin.Architecture;

/// <summary>
/// The walls near a line in plan, for a build that looks at the walls round it (a skirting's doors, a room finish's openings, a painted
/// zone's corners and the walls meeting its face; audit 24.12.2026, E14): read through the store's place cells round the line
/// (<see cref="PlaceReads"/>) instead of every wall of the model, so the build is made again only when a wall near it comes, changes
/// or goes, not at any wall's edit anywhere. Outside a build, or over an edit, it is every wall, as before.
/// </summary>
public static class WallsNear
{
    /// <summary>
    /// How far from a line a wall's axis may lie and its body still reach the line (m): half of the thickest wall with its offset from
    /// its axis, as <see cref="WallOverlaps"/> looks.
    /// </summary>
    public const double Reach = 1.5;

    /// <summary>
    /// The walls whose axis lies within <paramref name="reach"/> of one of <paramref name="segments"/> (a cell's worth more may come:
    /// the caller keeps those its own test says), read through <paramref name="m"/>, in the document's order.
    /// </summary>
    public static List<Entity> Along(IModelView m, IEnumerable<(Vec2 A, Vec2 B)> segments, double reach = Reach)
    {
        var seen = new HashSet<string>(StringComparer.Ordinal);
        var o = new List<Entity>();
        foreach (var (a, b) in segments)
            foreach (var w in PlaceReads.Candidates(m, IfcClass.Wall, a, b, reach))
                if (seen.Add(w.Id) && m.Get(w.Id) is { } read) o.Add(read);
        o.Sort((x, y) => m.Order(x.Id).CompareTo(m.Order(y.Id)));
        return o;
    }

    /// <summary>The sides of a line of points (closed: back to its first), as segments.</summary>
    public static IEnumerable<(Vec2 A, Vec2 B)> Sides(IReadOnlyList<Vec2> pts, bool closed)
    {
        for (var k = 0; k + 1 < pts.Count; k++) yield return (pts[k], pts[k + 1]);
        if (closed && pts.Count >= 3) yield return (pts[^1], pts[0]);
    }
}
