using Lapin.Geometry;

namespace Lapin.Civil;

/// <summary>
/// A terrain made simpler (in-app report 388, decision 4790): fewer survey points, so fewer triangles, the ground within a
/// tolerance of the one it had at every point taken away. Greedy insertion (as terrain decimation does it): from the points that
/// must stay (the hull's, those on the boundary or a corner of it, the cage's controls, those outside the ground), each pass
/// adds, in every triangle of the simpler ground, the point in it that is furthest from the ground it had, until none is
/// further than the tolerance. The breaklines are not survey points and are kept as they are, so are the boundary, the parcel,
/// the spot levels, the subregions and the snapshot of the existing ground; the ground is compared as the terrain builds it
/// from its points, breaklines and boundary (the brush strokes and feature lines then work on the simpler one as they did).
/// </summary>
public static class TerrainSimplify
{
    /// <summary>What a simplification keeps: the indices of the points that stay (in their order) and the largest change of height at a point taken away.</summary>
    public sealed record Result(List<int> Kept, double MaxError, int Passes);

    /// <summary>After this many passes the points still too far are all taken at once, so it ends.</summary>
    const int MaxPasses = 60;

    /// <summary>
    /// The points of <paramref name="pts"/> to keep for a ground within <paramref name="tolerance"/> (m) of the one all of them
    /// make with <paramref name="breaklines"/> and <paramref name="boundary"/>; <paramref name="keep"/> stay whatever they give.
    /// <paramref name="footprint"/>: a surface from a file keeps to where its triangles were (the terrain's own rule).
    /// </summary>
    public static Result Run(IReadOnlyList<Vec3> pts, double tolerance, ISet<int> keep, IReadOnlyList<IReadOnlyList<Vec3>> breaklines, IReadOnlyList<Vec2>? boundary, Terrain? footprint = null)
    {
        var n = pts.Count;
        var kept = new bool[n];
        // Points that coincide in plan count once, the first (the triangulation's own rule): the later ones shape nothing.
        var first = new Dictionary<(long, long), int>();
        var shadow = new bool[n];
        for (var i = 0; i < n; i++)
        {
            var p = pts[i];
            if (!(double.IsFinite(p.X) && double.IsFinite(p.Y) && double.IsFinite(p.Z))) { kept[i] = true; continue; }
            if (!first.TryAdd(Key(p.Xy), i)) shadow[i] = true;
        }
        foreach (var i in keep) if (i >= 0 && i < n && !shadow[i]) kept[i] = true;
        foreach (var i in Hull(pts, shadow)) kept[i] = true;
        var clip = boundary is { Count: >= 3 } ? boundary : null;
        if (clip != null)
            for (var i = 0; i < n; i++)
                if (!shadow[i] && !kept[i] && OnOutline(clip, pts[i].Xy)) kept[i] = true;

        var full = Surface(pts, i => !shadow[i], breaklines, clip, footprint);
        var was = new double?[n];
        for (var i = 0; i < n; i++)
        {
            if (kept[i] || shadow[i]) continue;
            was[i] = full.ElevationAt(pts[i].X, pts[i].Y);
            // Off the ground it makes (outside the boundary): it still gives the boundary's corners their heights; it stays.
            if (was[i] == null) kept[i] = true;
        }

        var passes = 0;
        double worst = 0;
        while (true)
        {
            passes++;
            var now = Surface(pts, i => kept[i], breaklines, clip, footprint);
            var far = new Dictionary<int, (int Index, double Error)>();
            var all = passes >= MaxPasses;
            worst = 0;
            for (var i = 0; i < n; i++)
            {
                if (kept[i] || shadow[i] || was[i] is not { } z0) continue;
                var (tri, z) = now.TriangleAt(pts[i].X, pts[i].Y);
                var err = z is { } z1 ? Math.Abs(z1 - z0) : double.PositiveInfinity;
                if (err <= tolerance) { worst = Math.Max(worst, err); continue; }
                if (all || tri < 0) { kept[i] = true; continue; }
                if (!far.TryGetValue(tri, out var f) || err > f.Error) far[tri] = (i, err);
            }
            if (all || far.Count == 0)
            {
                // Taken all at once at the end: the others measured again against the ground they are left with.
                if (all) worst = MeasureAgain(pts, kept, shadow, was, breaklines, clip, footprint);
                break;
            }
            foreach (var (_, f) in far) kept[f.Index] = true;
        }
        var list = new List<int>();
        for (var i = 0; i < n; i++) if (kept[i]) list.Add(i);
        return new Result(list, worst, passes);
    }

    static double MeasureAgain(IReadOnlyList<Vec3> pts, bool[] kept, bool[] shadow, double?[] was, IReadOnlyList<IReadOnlyList<Vec3>> breaklines, IReadOnlyList<Vec2>? clip, Terrain? footprint)
    {
        var now = Surface(pts, i => kept[i], breaklines, clip, footprint);
        double worst = 0;
        for (var i = 0; i < pts.Count; i++)
            if (!kept[i] && !shadow[i] && was[i] is { } z0 && now.ElevationAt(pts[i].X, pts[i].Y) is { } z1) worst = Math.Max(worst, Math.Abs(z1 - z0));
        return worst;
    }

    /// <summary>The ground the points chosen make, as the terrain builds it: the breaklines first, kept as edges, then the points, clipped by the boundary.</summary>
    static Terrain Surface(IReadOnlyList<Vec3> pts, Func<int, bool> take, IReadOnlyList<IReadOnlyList<Vec3>> breaklines, IReadOnlyList<Vec2>? boundary, Terrain? footprint)
    {
        var all = new List<Vec3>();
        var segments = new List<(int, int)>();
        foreach (var line in breaklines)
            for (var i = 0; i < line.Count; i++) { if (i > 0) segments.Add((all.Count - 1, all.Count)); all.Add(line[i]); }
        for (var i = 0; i < pts.Count; i++) if (take(i)) all.Add(pts[i]);
        var tin = Tin.Delaunay(all, segments, boundary);
        if (footprint != null && tin.Triangles.Count > 0)
        {
            var within = tin.Triangles.Where(tr =>
            {
                var (a, b, c) = (tin.Points[tr.A], tin.Points[tr.B], tin.Points[tr.C]);
                return footprint.ElevationAt((a.X + b.X + c.X) / 3, (a.Y + b.Y + c.Y) / 3) != null;
            }).ToList();
            if (within.Count > 0) tin = Tin.Compact(tin.Points, within);
        }
        return new Terrain(tin);
    }

    static (long, long) Key(Vec2 p) => ((long)Math.Round(p.X * 1e6), (long)Math.Round(p.Y * 1e6));

    /// <summary>Whether a point lies on an outline's edges or corners (within 1 mm).</summary>
    static bool OnOutline(IReadOnlyList<Vec2> outline, Vec2 p)
    {
        for (var i = 0; i < outline.Count; i++)
        {
            var (a, b) = (outline[i], outline[(i + 1) % outline.Count]);
            var ab = b - a;
            var len2 = ab.X * ab.X + ab.Y * ab.Y;
            var t = len2 < 1e-18 ? 0 : Math.Clamp(((p.X - a.X) * ab.X + (p.Y - a.Y) * ab.Y) / len2, 0, 1);
            var q = new Vec2(a.X + ab.X * t, a.Y + ab.Y * t);
            if ((p - q).Length <= 1e-3) return true;
        }
        return false;
    }

    /// <summary>The points on the convex hull in plan, those along its edges too (they give its edges their heights).</summary>
    static IEnumerable<int> Hull(IReadOnlyList<Vec3> pts, bool[] shadow)
    {
        var idx = Enumerable.Range(0, pts.Count).Where(i => !shadow[i] && double.IsFinite(pts[i].X) && double.IsFinite(pts[i].Y))
            .OrderBy(i => pts[i].X).ThenBy(i => pts[i].Y).ToList();
        if (idx.Count < 3) return idx;
        double Cross(int o, int a, int b) => (pts[a].X - pts[o].X) * (pts[b].Y - pts[o].Y) - (pts[a].Y - pts[o].Y) * (pts[b].X - pts[o].X);
        var hull = new List<int>();
        // Andrew's monotone chain, keeping the points in a line along an edge (pops only on a right turn).
        for (var pass = 0; pass < 2; pass++)
        {
            var start = hull.Count;
            foreach (var i in pass == 0 ? idx : Enumerable.Reverse(idx))
            {
                while (hull.Count >= start + 2 && Cross(hull[^2], hull[^1], i) < -1e-12) hull.RemoveAt(hull.Count - 1);
                hull.Add(i);
            }
        }
        return hull.Distinct();
    }
}
