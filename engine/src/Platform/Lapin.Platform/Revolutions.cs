using Lapin.Geometry;

namespace Lapin.Platform;

/// <summary>
/// A solid of revolution as a faceted mesh gives it (an Archicad morph, decisions 987, 990): its axis through <see cref="Origin"/> along
/// <see cref="Axis"/> (upright, or tilted), <see cref="Radial"/> the direction its profile is read in (square to the axis, level when
/// the axis is not upright), its profile (<see cref="Profile"/>: a closed ring of points (radius, distance along the axis from the
/// origin) in the half plane, those on the axis at radius 0), how many facets it was turned in (<see cref="Segments"/>).
/// </summary>
public sealed record Revolution(Vec3 Origin, Vec3 Axis, Vec3 Radial, IReadOnlyList<Vec2> Profile, int Segments)
{
    /// <summary>Whether its axis stands upright.</summary>
    public bool Upright => Axis.Z > 1 - 1e-9;

    /// <summary>Its axis in plan (an upright one's).</summary>
    public Vec2 Centre => Origin.Xy;

    /// <summary>A profile point (radius, along) in the world.</summary>
    public Vec3 World(Vec2 p) => Origin + Radial * p.X + Axis * p.Y;

    /// <summary>The turn that stands its axis upright (about its origin), for measuring it as an upright one; the identity when it is.</summary>
    public Func<Vec3, Vec3> ToUpright()
    {
        if (Upright) return v => v;
        var k = Vec3.Cross(Axis, new Vec3(0, 0, 1)).Normalized();
        var c = Vec3.Dot(Axis, new Vec3(0, 0, 1));
        var sn = Math.Sqrt(Math.Max(0, 1 - c * c));
        var o = Origin;
        return v => { var p = v - o; return o + p * c + Vec3.Cross(k, p) * sn + k * (Vec3.Dot(k, p) * (1 - c)); };
    }
}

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
        // Upright first, then square to each flat face (a cap, a revolution's end, faces its axis).
        var tried = new List<Vec3> { new(0, 0, 1) };
        // Its flat faces' directions, the largest first (a cap, an end), at most 64.
        var areas = new List<(Vec3 N, double Area)>();
        foreach (var (a, b, c) in triangles)
        {
            var n = Vec3.Cross(vertices[b] - vertices[a], vertices[c] - vertices[a]);
            var area = n.Length / 2;
            if (area < 1e-12) continue;
            n = n.Normalized();
            if (n.Z < -1e-9 || Math.Abs(n.Z) <= 1e-9 && (n.Y < -1e-9 || Math.Abs(n.Y) <= 1e-9 && n.X < 0)) n = -n;
            var k = areas.FindIndex(x => (x.N - n).Length < 1e-6);
            if (k < 0) areas.Add((n, area)); else areas[k] = (areas[k].N, areas[k].Area + area);
        }
        foreach (var (n, _) in areas.OrderByDescending(x => x.Area))
        {
            if (!tried.Any(t => (t - n).Length < 1e-6)) tried.Add(n);
            if (tried.Count > 64) break;
        }
        foreach (var axis in tried) if (About(vertices, triangles, axis) is { } r) return r;
        return null;
    }

    /// <summary>The revolution a closed mesh is about an axis along <paramref name="axis"/> (a unit vector), when it is one.</summary>
    public static Revolution? About(IReadOnlyList<Vec3> vertices, IReadOnlyList<(int A, int B, int C)> triangles, Vec3 axis)
    {
        var radial = Math.Abs(axis.Z) > 1 - 1e-9 ? new Vec3(1, 0, 0) : Vec3.Cross(new Vec3(0, 0, 1), axis).Normalized();
        var side = Vec3.Cross(axis, radial);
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
        // The axis: through the middle of the level (along it) with the most points (a ring's equal angles centre on it).
        var levels = pts.GroupBy(p => Math.Round(Vec3.Dot(p, axis), 5)).ToList();
        var widest = levels.MaxBy(g => g.Count())!.ToList();
        var mid = new Vec3(widest.Average(p => p.X), widest.Average(p => p.Y), widest.Average(p => p.Z));
        // The origin: on the axis, level with the world's origin along it (an upright one's at height 0, so its heights are the world's).
        var origin = mid - axis * Vec3.Dot(mid, axis);
        var polar = pts.Select(p =>
        {
            var q = p - origin;
            var along = Vec3.Dot(q, axis);
            var w = q - axis * along;
            return (R: w.Length, A: Math.Atan2(Vec3.Dot(w, side), Vec3.Dot(w, radial)), Z: along);
        }).ToList();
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
        var onAxis2 = Enumerable.Range(0, at.Count).Where(j => at[j].X == 0).OrderBy(j => at[j].Y).ToList();
        for (var k = 0; k + 1 < onAxis2.Count; k++)
            if (Degree(onAxis2[k]) == 1 && Degree(onAxis2[k + 1]) == 1) Link(onAxis2[k], onAxis2[k + 1]);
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
        return new Revolution(origin, axis, radial, ring, n);
    }
}
