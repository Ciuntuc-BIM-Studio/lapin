using System.Collections.Generic;
using System.Linq;

namespace Lapin.Geometry;

/// <summary>
/// One orientation repair for closed meshes from outside (a STEP file, an extension's part), used wherever such a mesh comes in, so
/// a file that is itself inconsistent (a face wound against its neighbours, a shell inside out) still gives its solid's volume.
/// </summary>
public static class MeshOrientation
{
    /// <summary>
    /// A mesh's triangles turned to face out, or why they close no solid: welded at a micrometre, every edge met by exactly two
    /// triangles. Each closed piece is turned the way most of its triangles face, a triangle facing against its neighbours turned
    /// round (a reader that wound one face backwards would add a pocket's volume instead of taking it), and a piece inside no other
    /// one turned outward (its volume positive); a piece that cannot be faced one way (one-sided) closes no solid.
    /// </summary>
    public static (IReadOnlyList<(int, int, int)>? Triangles, string? Why) Outward(IReadOnlyList<Vec3> vertices, IReadOnlyList<(int A, int B, int C)> triangles)
    {
        if (triangles.Count < 4 || vertices.Count < 4) return (null, "it has no triangles of a solid");
        var weld = new Dictionary<(long, long, long), int>();
        var index = new int[vertices.Count];
        for (var i = 0; i < vertices.Count; i++)
        {
            var v = vertices[i];
            if (!double.IsFinite(v.X) || !double.IsFinite(v.Y) || !double.IsFinite(v.Z)) return (null, "a corner of it is not a number");
            var k = ((long)Math.Round(v.X * 1e6), (long)Math.Round(v.Y * 1e6), (long)Math.Round(v.Z * 1e6));
            if (!weld.TryGetValue(k, out var w)) weld[k] = w = weld.Count;
            index[i] = w;
        }
        // The triangles that are not degenerate once welded, and each edge's two triangles with the way each goes along it.
        var tris = new List<(int A, int B, int C, int Source)>();
        for (var t = 0; t < triangles.Count; t++)
        {
            var (a0, b0, c0) = triangles[t];
            if ((uint)a0 >= index.Length || (uint)b0 >= index.Length || (uint)c0 >= index.Length) return (null, "a triangle names a corner it does not have");
            var (a, bb, c) = (index[a0], index[b0], index[c0]);
            if (a == bb || bb == c || c == a) continue;
            tris.Add((a, bb, c, t));
        }
        var edges = new Dictionary<(int, int), List<(int Tri, bool Forward)>>();
        for (var t = 0; t < tris.Count; t++)
        {
            var (a, bb, c, _) = tris[t];
            foreach (var (p, q) in new[] { (a, bb), (bb, c), (c, a) })
            {
                var key = p < q ? (p, q) : (q, p);
                if (!edges.TryGetValue(key, out var list)) edges[key] = list = new(2);
                list.Add((t, p < q));
            }
        }
        var open = edges.Values.Count(l => l.Count != 2);
        if (open > 0) return (null, $"its triangles do not close a solid ({open} edge{(open == 1 ? "" : "s")} not met by exactly two)");
        if (tris.Count < 4) return (null, "it has no triangles of a solid");

        // Each closed piece faced one way: a neighbour going the same way along a shared edge is turned round relative to its own.
        var flip = new bool[tris.Count];
        var piece = Enumerable.Repeat(-1, tris.Count).ToArray();
        var pieces = new List<List<int>>();
        var neighbours = new List<(int Other, bool Same)>[tris.Count];
        for (var t = 0; t < tris.Count; t++) neighbours[t] = new(3);
        foreach (var l in edges.Values)
        {
            var same = l[0].Forward == l[1].Forward;
            neighbours[l[0].Tri].Add((l[1].Tri, same));
            neighbours[l[1].Tri].Add((l[0].Tri, same));
        }
        for (var s0 = 0; s0 < tris.Count; s0++)
        {
            if (piece[s0] >= 0) continue;
            var members = new List<int> { s0 };
            piece[s0] = pieces.Count;
            var stack = new Stack<int>([s0]);
            while (stack.Count > 0)
            {
                var t = stack.Pop();
                foreach (var (o, same) in neighbours[t])
                {
                    var want = flip[t] ^ same;
                    if (piece[o] < 0) { piece[o] = pieces.Count; flip[o] = want; members.Add(o); stack.Push(o); }
                    else if (flip[o] != want) return (null, "its triangles cannot all face one way (it is one-sided)");
                }
            }
            pieces.Add(members);
        }
        var at = vertices;
        var welded = new Vec3[weld.Count];
        for (var i = 0; i < index.Length; i++) welded[index[i]] = at[i];
        var boxes = new List<(Vec3 Min, Vec3 Max)>();
        var volumes = new List<double>();
        foreach (var members in pieces)
        {
            // The way most of its triangles were given, then the volume that way.
            if (members.Count(t => flip[t]) * 2 > members.Count) foreach (var t in members) flip[t] = !flip[t];
            double vol = 0;
            var (min, max) = (new Vec3(double.MaxValue, double.MaxValue, double.MaxValue), new Vec3(double.MinValue, double.MinValue, double.MinValue));
            foreach (var t in members)
            {
                var (a, bb, c, _) = tris[t];
                if (flip[t]) (bb, c) = (c, bb);
                var (pa, pb, pc) = (welded[a], welded[bb], welded[c]);
                vol += Vec3.Dot(pa, Vec3.Cross(pb, pc)) / 6;
                foreach (var p in new[] { pa, pb, pc })
                {
                    min = new Vec3(Math.Min(min.X, p.X), Math.Min(min.Y, p.Y), Math.Min(min.Z, p.Z));
                    max = new Vec3(Math.Max(max.X, p.X), Math.Max(max.Y, p.Y), Math.Max(max.Z, p.Z));
                }
            }
            boxes.Add((min, max));
            volumes.Add(vol);
        }
        // A piece inside no other one is a solid's outside: it faces out. One inside another (a hollow) keeps the way it was given.
        for (var p = 0; p < pieces.Count; p++)
        {
            var (min, max) = boxes[p];
            var inside = Enumerable.Range(0, pieces.Count).Any(q => q != p
                && boxes[q].Min.X <= min.X && boxes[q].Min.Y <= min.Y && boxes[q].Min.Z <= min.Z
                && boxes[q].Max.X >= max.X && boxes[q].Max.Y >= max.Y && boxes[q].Max.Z >= max.Z
                && (boxes[q].Min != min || boxes[q].Max != max));
            if (!inside && volumes[p] < 0) foreach (var t in pieces[p]) flip[t] = !flip[t];
        }
        var outList = new List<(int, int, int)>(tris.Count);
        for (var t = 0; t < tris.Count; t++)
        {
            var (a0, b0, c0) = triangles[tris[t].Source];
            outList.Add(flip[t] ? (a0, c0, b0) : (a0, b0, c0));
        }
        return (outList, null);
    }
}
