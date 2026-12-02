using Lapin.Geometry;

namespace Lapin.Platform;

/// <summary>
/// A solid of revolution about an upright axis as a faceted mesh gives it (an Archicad morph, decision 987): its axis in plan
/// (<see cref="Centre"/>), its profile (<see cref="Profile"/>: a closed ring of points (radius, height) in the half plane, those on the
/// axis at radius 0), how many facets it was turned in (<see cref="Segments"/>).
/// </summary>
public sealed record Revolution(Vec2 Centre, IReadOnlyList<Vec2> Profile, int Segments);

public static class Revolutions
{
    const double Tol = 1e-5;

    /// <summary>The fewest facets read as a turn (fewer is a prism of a few sides, made otherwise).</summary>
    public const int MinSegments = 8;

    /// <summary>
    /// The revolution a closed mesh is, when it is one about an upright axis: its points, those off the axis, every one a profile
    /// point turned to one of <c>n</c> equal angles (the same angles for every profile point, each point at every angle), those on
    /// it once; its profile the edges between points on one meridian (and on the axis), a profile end off the axis closed to the
    /// axis at its height (a flat end without a centre point). Null when it is not one.
    /// </summary>
    public static Revolution? Read(IReadOnlyList<Vec3> vertices, IReadOnlyList<(int A, int B, int C)> triangles)
    {
        // Welded by place.
        var key = new Dictionary<(long, long, long), int>();
        var pts = new List<Vec3>();
        var map = new int[vertices.Count];
        for (var i = 0; i < vertices.Count; i++)
        {
            var v = vertices[i];
            var k = ((long)Math.Round(v.X * 1e6), (long)Math.Round(v.Y * 1e6), (long)Math.Round(v.Z * 1e6));
            if (!key.TryGetValue(k, out var j)) { j = pts.Count; pts.Add(v); key[k] = j; }
            map[i] = j;
        }
        if (pts.Count < MinSegments + 2) return null;
        // The axis: through the middle of the level with the most points (a ring's equal angles centre on it).
        var levels = pts.GroupBy(p => Math.Round(p.Z, 5)).ToList();
        var widest = levels.MaxBy(g => g.Count())!.ToList();
        var centre = new Vec2(widest.Average(p => p.X), widest.Average(p => p.Y));
        var polar = pts.Select(p => { var d = p.Xy - centre; return (R: d.Length, A: Math.Atan2(d.Y, d.X), p.Z); }).ToList();
        var off = Enumerable.Range(0, pts.Count).Where(i => polar[i].R > Tol).ToList();
        if (off.Count == 0) return null;
        // The facets: profile points are the distinct (radius, height); each appears at n angles.
        var profile = off.GroupBy(i => (Math.Round(polar[i].R, 5), Math.Round(polar[i].Z, 5))).ToList();
        var n = profile[0].Count();
        if (n < MinSegments || profile.Any(g => g.Count() != n)) return null;
        var step = 2 * Math.PI / n;
        var a0 = polar[profile[0].First()].A;
        int? Index(double a)
        {
            var t = (a - a0) / step;
            var k = (int)Math.Round(t);
            return Math.Abs(t - k) * step * Math.Max(1, polar.Max(p => p.R)) > 1e-4 ? null : ((k % n) + n) % n;
        }
        var angle = new int[pts.Count];
        foreach (var g in profile)
        {
            var seen = new HashSet<int>();
            foreach (var i in g)
            {
                if (Index(polar[i].A) is not { } k || !seen.Add(k)) return null;
                angle[i] = k;
            }
        }
        var onAxis = Enumerable.Range(0, pts.Count).Where(i => polar[i].R <= Tol).ToList();
        if (onAxis.Select(i => Math.Round(polar[i].Z, 5)).Distinct().Count() != onAxis.Count) return null;
        // The meridian at angle 0 and the axis: its points and the mesh's edges between them.
        bool Meridian(int i) => polar[i].R <= Tol || angle[i] == 0;
        Vec2 P(int i) => new(polar[i].R <= Tol ? 0 : Math.Round(polar[i].R, 9), Math.Round(polar[i].Z, 9));
        var edges = new HashSet<(int, int)>();
        foreach (var (a, b, c) in triangles)
            foreach (var (p, q) in new[] { (map[a], map[b]), (map[b], map[c]), (map[c], map[a]) })
                if (p != q && Meridian(p) && Meridian(q)) edges.Add(p < q ? (p, q) : (q, p));
        // As a graph of profile points: ends off the axis closed to the axis at their height.
        var nodes = new Dictionary<(double, double), int>();
        var at = new List<Vec2>();
        int Node(Vec2 v) { var k = (Math.Round(v.X, 6), Math.Round(v.Y, 6)); if (!nodes.TryGetValue(k, out var j)) { j = at.Count; at.Add(v); nodes[k] = j; } return j; }
        var links = new HashSet<(int, int)>();
        void Link(int p, int q) { if (p != q) links.Add(p < q ? (p, q) : (q, p)); }
        foreach (var (p, q) in edges) Link(Node(P(p)), Node(P(q)));
        int Degree(int j) => links.Count(l => l.Item1 == j || l.Item2 == j);
        foreach (var j in Enumerable.Range(0, at.Count).Where(j => at[j].X > 0 && Degree(j) == 1).ToList()) Link(j, Node(new Vec2(0, at[j].Y)));
        // The axis points joined bottom to top where the profile leaves them open.
        var axis = Enumerable.Range(0, at.Count).Where(j => at[j].X == 0).OrderBy(j => at[j].Y).ToList();
        for (var k = 0; k + 1 < axis.Count; k++)
            if (Degree(axis[k]) == 1 && Degree(axis[k + 1]) == 1) Link(axis[k], axis[k + 1]);
        if (at.Count < 3 || Enumerable.Range(0, at.Count).Any(j => Degree(j) != 2)) return null;
        // One ring through every point.
        var ring = new List<Vec2>();
        var (prev, cur) = (-1, 0);
        do
        {
            ring.Add(at[cur]);
            var next = links.Where(l => l.Item1 == cur || l.Item2 == cur).Select(l => l.Item1 == cur ? l.Item2 : l.Item1).First(x => x != prev);
            (prev, cur) = (cur, next);
        } while (cur != 0 && ring.Count <= at.Count);
        if (ring.Count != at.Count || Math.Abs(Polygon2.SignedArea(ring)) < 1e-9) return null;
        return new Revolution(centre, ring, n);
    }
}
