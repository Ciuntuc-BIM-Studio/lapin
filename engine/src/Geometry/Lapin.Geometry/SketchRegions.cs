namespace Lapin.Geometry;

/// <summary>
/// A face split by the lines sketched on it (docs/plan-studio-sketch.md, stage B, decision 375): the face's outline and
/// the sketch's lines, arcs and shapes (flattened) make a planar graph; the region round a point is the smallest of its
/// faces holding it. Segments are split where they cross or touch, ends within the tolerance are one vertex, and lines
/// that stop short (a dangling end) bound nothing. Islands (a loop not touching the rest) are regions of their own; the
/// region round them does not leave them out. Shared by Studio's faces and the finish painter's (docs/plan-finish-painter.md).
/// </summary>
public static class SketchRegions
{
    /// <summary>The smallest region the segments bound round <paramref name="p"/> (counter-clockwise), or null when none holds it.</summary>
    public static List<Vec2>? RegionAt(IReadOnlyList<(Vec2 A, Vec2 B)> segments, Vec2 p, double tol = 1e-6) =>
        Regions(segments, tol).Where(r => Polygon2.Contains(r, p)).OrderBy(r => Math.Abs(Polygon2.SignedArea(r))).FirstOrDefault();

    /// <summary>Every bounded region (counter-clockwise loops) of the planar graph the segments make.</summary>
    public static List<List<Vec2>> Regions(IReadOnlyList<(Vec2 A, Vec2 B)> segments, double tol = 1e-6)
    {
        // Vertices, merged within the tolerance.
        var verts = new List<Vec2>();
        int V(Vec2 q)
        {
            for (var i = 0; i < verts.Count; i++) if ((verts[i] - q).Length <= tol) return i;
            verts.Add(q);
            return verts.Count - 1;
        }
        var segs = segments.Where(s => (s.B - s.A).Length > tol).ToList();
        // Each segment split where any other crosses or touches it.
        var edges = new HashSet<(int, int)>();
        for (var i = 0; i < segs.Count; i++)
        {
            var (a, b) = segs[i];
            var d = b - a;
            var len2 = d.X * d.X + d.Y * d.Y;
            var ts = new List<double> { 0, 1 };
            for (var j = 0; j < segs.Count; j++)
            {
                if (j == i) continue;
                var (c, e) = segs[j];
                foreach (var q in new[] { c, e })
                {
                    var t = ((q.X - a.X) * d.X + (q.Y - a.Y) * d.Y) / len2;
                    if (t > 0 && t < 1 && (a + d * t - q).Length <= tol) ts.Add(t);
                }
                var f = e - c;
                var den = d.X * f.Y - d.Y * f.X;
                if (Math.Abs(den) < 1e-15) continue;
                var w = c - a;
                var u = (w.X * f.Y - w.Y * f.X) / den;
                var v = (w.X * d.Y - w.Y * d.X) / den;
                if (u > 0 && u < 1 && v >= -1e-9 && v <= 1 + 1e-9) ts.Add(u);
            }
            ts.Sort();
            var idx = ts.Select(t => V(a + d * t)).ToList();
            for (var k = 0; k + 1 < idx.Count; k++)
                if (idx[k] != idx[k + 1]) edges.Add(idx[k] < idx[k + 1] ? (idx[k], idx[k + 1]) : (idx[k + 1], idx[k]));
        }
        // Dangling ends bound nothing: taken away until none is left.
        var adj = Enumerable.Range(0, verts.Count).Select(_ => new HashSet<int>()).ToList();
        foreach (var (u, v) in edges) { adj[u].Add(v); adj[v].Add(u); }
        var queue = new Queue<int>(Enumerable.Range(0, verts.Count).Where(i => adj[i].Count == 1));
        while (queue.Count > 0)
        {
            var i = queue.Dequeue();
            foreach (var j in adj[i].ToList())
            {
                adj[i].Remove(j); adj[j].Remove(i);
                if (adj[j].Count == 1) queue.Enqueue(j);
            }
        }
        // Around each vertex, its neighbours by angle; a face goes on by the next edge clockwise from the one it came by.
        var around = adj.Select((n, i) => n.OrderBy(j => Math.Atan2(verts[j].Y - verts[i].Y, verts[j].X - verts[i].X)).ToList()).ToList();
        var used = new HashSet<(int, int)>();
        var o = new List<List<Vec2>>();
        for (var s = 0; s < verts.Count; s++)
            foreach (var t0 in around[s])
            {
                if (used.Contains((s, t0))) continue;
                var loop = new List<int>();
                var (u, v) = (s, t0);
                var guard = 0;
                while (used.Add((u, v)) && guard++ < 100000)
                {
                    loop.Add(u);
                    var list = around[v];
                    var k = list.IndexOf(u);
                    // The neighbour before u in counter-clockwise order: the sharpest left turn keeps the face on the left.
                    var w = list[(k - 1 + list.Count) % list.Count];
                    (u, v) = (v, w);
                }
                if (loop.Count < 3) continue;
                var pts = loop.Select(i => verts[i]).ToList();
                if (Polygon2.SignedArea(pts) > 1e-12) o.Add(pts);
            }
        return o;
    }
    /// <summary>A region picked (docs/plan-sketch-regions-parts.md §1): its outline (counter-clockwise) and its holes (the islands in it).</summary>
    public sealed record Picked(IReadOnlyList<Vec2> Outer, IReadOnlyList<IReadOnlyList<Vec2>> Holes);

    /// <summary>A profile several picked regions make: an outline counter-clockwise, its holes counter-clockwise too (as regions give them).</summary>
    public sealed record Profile(List<Vec2> Outer, List<List<Vec2>> Holes);

    /// <summary>
    /// Regions of one sketch picked together, as the profiles they make (docs/plan-sketch-regions-parts.md §1, stage R1):
    /// neighbours are merged (the edges they share dropped), regions apart stay separate profiles, and an island inside a
    /// picked region stays its hole unless the island is picked too, then it fills. Each region's edges are taken the way
    /// its outline runs and its holes' the other way; an edge met both ways is inside what is picked and goes; what is left
    /// closes into loops (at a corner where two loops touch, the sharpest left turn keeps them apart): counter-clockwise
    /// loops are outlines, clockwise ones holes, each in the smallest outline holding it. Corners in a straight line (where a
    /// shared edge ended) are dropped. The same region picked twice counts once.
    /// </summary>
    public static List<Profile> Merge(IReadOnlyList<Picked> regions, double tol = 1e-6)
    {
        var verts = new List<Vec2>();
        var grid = new Dictionary<(long, long), List<int>>();
        var cell = Math.Max(tol * 4, 1e-9);
        int V(Vec2 q)
        {
            var (cx, cy) = ((long)Math.Floor(q.X / cell), (long)Math.Floor(q.Y / cell));
            for (var dx = -1; dx <= 1; dx++)
                for (var dy = -1; dy <= 1; dy++)
                    if (grid.TryGetValue((cx + dx, cy + dy), out var near))
                        foreach (var i in near) if ((verts[i] - q).Length <= tol) return i;
            verts.Add(q);
            if (!grid.TryGetValue((cx, cy), out var list)) grid[(cx, cy)] = list = [];
            list.Add(verts.Count - 1);
            return verts.Count - 1;
        }
        // Each region once (by its corners), its edges counted the way they run.
        var seen = new HashSet<string>();
        var count = new Dictionary<(int, int), int>();
        void Edge(int u, int v)
        {
            if (u == v) return;
            if (count.TryGetValue((v, u), out var back) && back > 0) { if (back == 1) count.Remove((v, u)); else count[(v, u)] = back - 1; return; }
            count[(u, v)] = count.GetValueOrDefault((u, v)) + 1;
        }
        void Loop(IReadOnlyList<Vec2> loop, bool ccw)
        {
            var idx = loop.Select(V).ToList();
            // Each loop taken the way it is asked for, whatever way it was given.
            if ((Polygon2.SignedArea(loop) > 0) != ccw) idx.Reverse();
            for (var k = 0; k < idx.Count; k++) Edge(idx[k], idx[(k + 1) % idx.Count]);
        }
        foreach (var r in regions)
        {
            if (r.Outer.Count < 3) continue;
            var key = string.Join(";", r.Outer.Select(V).OrderBy(i => i));
            if (!seen.Add(key)) continue;
            Loop(r.Outer, true);
            foreach (var h in r.Holes) if (h.Count >= 3) Loop(h, false);
        }
        // What is left, closed into loops.
        var outs = new Dictionary<int, List<int>>();
        foreach (var ((u, v), n) in count) for (var k = 0; k < n; k++) { if (!outs.TryGetValue(u, out var l)) outs[u] = l = []; l.Add(v); }
        var loops = new List<List<Vec2>>();
        foreach (var start in outs.Keys.OrderBy(i => i).ToList())
            while (outs.TryGetValue(start, out var first) && first.Count > 0)
            {
                var ring = new List<int> { start };
                var (u, v) = (start, first[0]);
                first.RemoveAt(0);
                var guard = 0;
                while (v != start && guard++ < 1_000_000)
                {
                    ring.Add(v);
                    if (!outs.TryGetValue(v, out var next) || next.Count == 0) break;
                    var din = verts[v] - verts[u];
                    var best = 0;
                    var bestTurn = double.NegativeInfinity;
                    for (var k = 0; k < next.Count; k++)
                    {
                        var dout = verts[next[k]] - verts[v];
                        var turn = Math.Atan2(din.X * dout.Y - din.Y * dout.X, din.X * dout.X + din.Y * dout.Y);
                        if (turn > bestTurn) { bestTurn = turn; best = k; }
                    }
                    (u, v) = (v, next[best]);
                    next.RemoveAt(best);
                }
                if (v != start) continue;
                var pts = Straight(ring.Select(i => verts[i]).ToList(), tol);
                if (pts.Count >= 3 && Math.Abs(Polygon2.SignedArea(pts)) > tol * tol) loops.Add(pts);
            }
        var outers = loops.Where(l => Polygon2.SignedArea(l) > 0).OrderBy(l => Polygon2.SignedArea(l)).Select(l => new Profile(l, [])).ToList();
        foreach (var hole in loops.Where(l => Polygon2.SignedArea(l) < 0))
        {
            var inside = Polygon2.InteriorPoint(hole);
            if (outers.FirstOrDefault(o => Polygon2.Contains(o.Outer, inside)) is not { } owner) continue;
            var h = hole.ToList();
            h.Reverse();
            owner.Holes.Add(h);
        }
        return outers.OrderBy(o => o.Outer.Min(q => q.X)).ThenBy(o => o.Outer.Min(q => q.Y)).ToList();
    }

    /// <summary>A loop without its corners that lie on the line through their neighbours.</summary>
    static List<Vec2> Straight(List<Vec2> pts, double tol)
    {
        var changed = true;
        while (changed && pts.Count > 3)
        {
            changed = false;
            for (var i = 0; i < pts.Count && pts.Count > 3; i++)
            {
                Vec2 a = pts[(i - 1 + pts.Count) % pts.Count], b = pts[i], c = pts[(i + 1) % pts.Count];
                var (ab, bc) = (b - a, c - b);
                var len = (c - a).Length;
                if (len < 1e-15) continue;
                var off = Math.Abs(ab.X * bc.Y - ab.Y * bc.X) / len;
                if (off <= tol && ab.X * bc.X + ab.Y * bc.Y > 0) { pts.RemoveAt(i); changed = true; i--; }
            }
        }
        return pts;
    }
}
