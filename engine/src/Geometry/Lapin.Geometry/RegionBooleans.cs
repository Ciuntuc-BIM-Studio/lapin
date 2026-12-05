namespace Lapin.Geometry;

/// <summary>
/// Boolean operations on flat regions (in-app report #234, decision 1194): the outlines of several shapes (their segments, each
/// tagged with where it came from) laid into one planar arrangement, every segment split where another crosses or touches it; each
/// bounded face of the arrangement is kept or not by whether a point just inside it lies inside each shape (even-odd over that
/// shape's own segments), and the faces kept are joined again by dropping the sides two of them share. What is left are rings:
/// counter-clockwise outlines, each with the clockwise holes inside it, every side carrying the tag of the segment it lies on, so a
/// caller can rebuild its arcs and straight sides from the chords (<see cref="Chords"/>: the one rule for curves).
/// <list type="bullet">
/// <item>Union: what is inside any shape.</item>
/// <item>Intersect: what is inside every shape.</item>
/// <item>Subtract: what is inside the first shape and in none of the others.</item>
/// <item>Merge: every area the segments close, whichever shape they come from (lines too): the outline round all of them.</item>
/// </list>
/// A sliver thinner than the tolerance is no face; ends closer than it are one point.
/// </summary>
public static class RegionBooleans
{
    public enum Op { Union, Intersect, Subtract, Merge }

    /// <summary>A segment of an outline: its ends, a tag the caller gives it (kept on the pieces it is split into), and the shape it is of.</summary>
    public readonly record struct Seg(Vec2 A, Vec2 B, int Tag, int Operand);

    /// <summary>A closed ring: its corners, and a tag a side (side i from corner i to the next, the last back to the first).</summary>
    public sealed record Ring(List<Vec2> Pts, List<int> Tags);

    /// <summary>An area: its outline (counter-clockwise) and its holes (clockwise).</summary>
    public sealed record Region(Ring Outer, List<Ring> Holes);

    public static List<Region> Apply(IReadOnlyList<Seg> segs, int operands, Op op, double tol = 1e-7)
    {
        var list = segs.Where(s => (s.B - s.A).Length > tol).ToList();
        if (list.Count == 0) return [];

        // Corners, merged within the tolerance (a grid of cells the tolerance wide, the cells round each checked).
        var verts = new List<Vec2>();
        var cells = new Dictionary<(long, long), List<int>>();
        var cell = tol * 4;
        int V(Vec2 q)
        {
            var (cx, cy) = ((long)Math.Floor(q.X / cell), (long)Math.Floor(q.Y / cell));
            for (var dx = -1L; dx <= 1; dx++)
                for (var dy = -1L; dy <= 1; dy++)
                    if (cells.TryGetValue((cx + dx, cy + dy), out var near))
                        foreach (var k in near) if ((verts[k] - q).Length <= tol) return k;
            verts.Add(q);
            if (!cells.TryGetValue((cx, cy), out var mine)) cells[(cx, cy)] = mine = [];
            mine.Add(verts.Count - 1);
            return verts.Count - 1;
        }

        // Each segment split where any other crosses or touches it; a side two segments share is one edge (the first one's tag).
        var boxes = list.Select(s => (Min: new Vec2(Math.Min(s.A.X, s.B.X) - tol, Math.Min(s.A.Y, s.B.Y) - tol), Max: new Vec2(Math.Max(s.A.X, s.B.X) + tol, Math.Max(s.A.Y, s.B.Y) + tol))).ToList();
        var edges = new Dictionary<(int, int), int>();
        for (var i = 0; i < list.Count; i++)
        {
            var (a, b) = (list[i].A, list[i].B);
            var d = b - a;
            var len2 = Vec2.Dot(d, d);
            var ts = new List<double> { 0, 1 };
            for (var j = 0; j < list.Count; j++)
            {
                if (j == i || boxes[j].Min.X > boxes[i].Max.X || boxes[j].Max.X < boxes[i].Min.X || boxes[j].Min.Y > boxes[i].Max.Y || boxes[j].Max.Y < boxes[i].Min.Y) continue;
                var (c, e) = (list[j].A, list[j].B);
                foreach (var q in new[] { c, e })
                {
                    var t = Vec2.Dot(q - a, d) / len2;
                    if (t > 0 && t < 1 && (a + d * t - q).Length <= tol) ts.Add(t);
                }
                var f = e - c;
                var den = Vec2.Cross(d, f);
                if (Math.Abs(den) < 1e-18) continue;
                var w = c - a;
                var u = Vec2.Cross(w, f) / den;
                var v = Vec2.Cross(w, d) / den;
                if (u > 0 && u < 1 && v >= -1e-12 && v <= 1 + 1e-12) ts.Add(u);
            }
            ts.Sort();
            var idx = ts.Select(t => V(t <= 0 ? a : t >= 1 ? b : a + d * t)).ToList();
            for (var k = 0; k + 1 < idx.Count; k++)
                if (idx[k] != idx[k + 1]) edges.TryAdd(idx[k] < idx[k + 1] ? (idx[k], idx[k + 1]) : (idx[k + 1], idx[k]), list[i].Tag);
        }

        // Dangling ends close nothing: taken away until none is left.
        var adj = Enumerable.Range(0, verts.Count).Select(_ => new HashSet<int>()).ToList();
        foreach (var (u, v) in edges.Keys) { adj[u].Add(v); adj[v].Add(u); }
        var queue = new Queue<int>(Enumerable.Range(0, verts.Count).Where(k => adj[k].Count == 1));
        while (queue.Count > 0)
        {
            var k = queue.Dequeue();
            foreach (var j in adj[k].ToList())
            {
                adj[k].Remove(j); adj[j].Remove(k);
                if (adj[j].Count == 1) queue.Enqueue(j);
            }
        }

        // The faces: from each edge, on by the next edge clockwise from the one come by, which keeps the face on the left.
        var around = adj.Select((n, k) => n.OrderBy(j => Math.Atan2(verts[j].Y - verts[k].Y, verts[j].X - verts[k].X)).ToList()).ToList();
        var used = new HashSet<(int, int)>();
        var faces = new List<List<int>>();
        // The clockwise loops: each the outside of a piece of the arrangement not joined to the rest, an island in a face round it.
        var islands = new List<List<int>>();
        for (var s = 0; s < verts.Count; s++)
            foreach (var t0 in around[s])
            {
                if (used.Contains((s, t0))) continue;
                var loop = new List<int>();
                var (u, v) = (s, t0);
                var guard = 0;
                while (used.Add((u, v)) && guard++ < 1_000_000)
                {
                    loop.Add(u);
                    var nb = around[v];
                    var k = nb.IndexOf(u);
                    (u, v) = (v, nb[(k - 1 + nb.Count) % nb.Count]);
                }
                if (loop.Count < 3) continue;
                var area = Polygon2.SignedArea(loop.Select(x => verts[x]).ToList());
                if (area > tol * tol) faces.Add(loop);
                else if (area < -tol * tol) islands.Add(loop);
            }

        // Which piece of the arrangement each corner is in, and the islands each face holds: an island lies in the smallest face of
        // another piece round it (none: it is outside everything).
        var piece = new int[verts.Count];
        Array.Fill(piece, -1);
        for (int s = 0, id = 0; s < verts.Count; s++)
        {
            if (piece[s] >= 0 || adj[s].Count == 0) continue;
            var stack = new Stack<int>([s]);
            piece[s] = id;
            while (stack.Count > 0)
                foreach (var j in adj[stack.Pop()]) if (piece[j] < 0) { piece[j] = id; stack.Push(j); }
            id++;
        }
        var faceRings = faces.Select(fc => fc.Select(x => verts[x]).ToList()).ToList();
        var faceAreas = faceRings.Select(r => Polygon2.SignedArea(r)).ToList();
        var holesOf = faces.Select(_ => new List<List<int>>()).ToList();
        foreach (var island in islands)
        {
            var at = verts[island[0]];
            var own = piece[island[0]];
            var round = Enumerable.Range(0, faces.Count).Where(k => piece[faces[k][0]] != own && Polygon2.Contains(faceRings[k], at))
                .OrderBy(k => faceAreas[k]).Select(k => (int?)k).FirstOrDefault();
            if (round is { } fk) holesOf[fk].Add(island);
        }

        // Which faces stay: by a point just inside each, against each shape's own outline.
        var byOperand = Enumerable.Range(0, operands).Select(k => list.Where(s => s.Operand == k).ToList()).ToList();
        bool Inside(int k, Vec2 p)
        {
            var inside = false;
            foreach (var s in byOperand[k])
                if ((s.A.Y > p.Y) != (s.B.Y > p.Y) && p.X < (s.B.X - s.A.X) * (p.Y - s.A.Y) / (s.B.Y - s.A.Y) + s.A.X) inside = !inside;
            return inside;
        }
        var kept = new List<List<int>>();
        for (var fi = 0; fi < faces.Count; fi++)
        {
            var face = faces[fi];
            if (op == Op.Merge) { kept.Add(face); kept.AddRange(holesOf[fi]); continue; }
            var pts = faceRings[fi];
            if (Probe(pts, tol) is not { } p) continue;
            var count = 0;
            var first = false;
            for (var k = 0; k < operands; k++) if (Inside(k, p)) { count++; if (k == 0) first = true; }
            var keep = op switch
            {
                Op.Union => count > 0,
                Op.Intersect => count == operands,
                Op.Subtract => first && count == 1,
                _ => true,
            };
            // A face kept keeps its islands' outsides as its holes (they cancel against the islands' own faces when those are kept).
            if (keep) { kept.Add(face); kept.AddRange(holesOf[fi]); }
        }

        // The faces kept joined: the sides two of them share (run both ways) go; the rest are chained into rings.
        var directed = new Dictionary<(int, int), int>();
        foreach (var face in kept)
            for (var k = 0; k < face.Count; k++)
            {
                var e = (face[k], face[(k + 1) % face.Count]);
                directed[e] = directed.GetValueOrDefault(e) + 1;
            }
        foreach (var e in directed.Keys.ToList())
        {
            var back = (e.Item2, e.Item1);
            if (directed.GetValueOrDefault(e) > 0 && directed.GetValueOrDefault(back) > 0)
            {
                var n = Math.Min(directed[e], directed[back]);
                directed[e] -= n; directed[back] -= n;
            }
        }
        var outs = new Dictionary<int, List<int>>();
        foreach (var (e, n) in directed)
            for (var k = 0; k < n; k++) (outs.TryGetValue(e.Item1, out var l) ? l : outs[e.Item1] = []).Add(e.Item2);
        int Tag(int u, int v) => edges.TryGetValue(u < v ? (u, v) : (v, u), out var t) ? t : -1;
        var rings = new List<Ring>();
        while (outs.Count > 0)
        {
            var start = outs.Keys.First();
            var loop = new List<int> { start };
            var (prev, at) = (-1, start);
            var guard = 0;
            while (guard++ < 1_000_000)
            {
                if (!outs.TryGetValue(at, out var o) || o.Count == 0) break;
                // Where rings touch at a corner, the next side is the first clockwise from the one come by: the rings stay apart.
                var pick = 0;
                if (o.Count > 1 && prev >= 0)
                {
                    var back = Math.Atan2(verts[prev].Y - verts[at].Y, verts[prev].X - verts[at].X);
                    double Cw(int w) { var a = back - Math.Atan2(verts[w].Y - verts[at].Y, verts[w].X - verts[at].X); while (a <= 1e-12) a += 2 * Math.PI; return a; }
                    pick = Enumerable.Range(0, o.Count).MinBy(k => Cw(o[k]));
                }
                var next = o[pick];
                o.RemoveAt(pick);
                if (o.Count == 0) outs.Remove(at);
                if (next == start) break;
                loop.Add(next);
                (prev, at) = (at, next);
            }
            if (loop.Count < 3) continue;
            var ring = new Ring([.. loop.Select(x => verts[x])], [.. loop.Select((x, k) => Tag(x, loop[(k + 1) % loop.Count]))]);
            if (Math.Abs(Polygon2.SignedArea(ring.Pts)) > tol * tol) rings.Add(Straighten(ring));
        }

        // Each hole in the smallest outline round it.
        var outers = rings.Where(r => Polygon2.SignedArea(r.Pts) > 0).OrderBy(r => Polygon2.SignedArea(r.Pts)).Select(r => new Region(r, [])).ToList();
        foreach (var hole in rings.Where(r => Polygon2.SignedArea(r.Pts) < 0))
        {
            // A point just outside the hole (on the material's side of its first long side).
            var k = Enumerable.Range(0, hole.Pts.Count).MaxBy(i => (hole.Pts[(i + 1) % hole.Pts.Count] - hole.Pts[i]).Length);
            var (a, b) = (hole.Pts[k], hole.Pts[(k + 1) % hole.Pts.Count]);
            var p = (a + b) * 0.5 + (b - a).Normalized().Perp * (tol * 10);
            outers.FirstOrDefault(o => Polygon2.Contains(o.Outer.Pts, p))?.Holes.Add(hole);
        }
        return outers;
    }

    /// <summary>A point just inside a counter-clockwise ring: off the middle of one of its longer sides, to its left.</summary>
    static Vec2? Probe(List<Vec2> ring, double tol)
    {
        var order = Enumerable.Range(0, ring.Count).OrderByDescending(i => (ring[(i + 1) % ring.Count] - ring[i]).Length).Take(8);
        foreach (var i in order)
        {
            var (a, b) = (ring[i], ring[(i + 1) % ring.Count]);
            var len = (b - a).Length;
            if (len <= tol) break;
            foreach (var step in new[] { 1e-6, 1e-7, 1e-5 })
            {
                var d = Math.Min(step, len / 4);
                var p = (a + b) * 0.5 + (b - a).Normalized().Perp * d;
                if (Polygon2.Contains(ring, p)) return p;
            }
        }
        return null;
    }

    /// <summary>Corners between two sides in line with the same tag dropped (a straight side split where nothing was kept).</summary>
    static Ring Straighten(Ring r)
    {
        var (pts, tags) = (r.Pts, r.Tags);
        var changed = true;
        while (changed && pts.Count > 3)
        {
            changed = false;
            for (var i = 0; i < pts.Count; i++)
            {
                var before = (i - 1 + pts.Count) % pts.Count;
                if (tags[before] != tags[i]) continue;
                var (a, p, b) = (pts[before], pts[i], pts[(i + 1) % pts.Count]);
                var ab = b - a;
                if (ab.Length < 1e-12 || Math.Abs(Vec2.Cross(ab, p - a)) / ab.Length > 1e-9 || Vec2.Dot(p - a, ab) <= 0 || Vec2.Dot(b - p, ab) <= 0) continue;
                pts.RemoveAt(i);
                tags.RemoveAt(i);
                changed = true;
                break;
            }
        }
        return r;
    }
}
