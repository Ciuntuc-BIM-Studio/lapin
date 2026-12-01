using System.Globalization;
using Lapin.Geometry;
using Lapin.Model;
using Lapin.Platform;

namespace Lapin.Civil;

/// <summary>
/// A surface's triangles offered as a terrain's TIN (a DXF's 3D faces and meshes, decision 960): kept as the terrain's
/// <c>faces</c> when they are a ground's surface, one height over every point in plan: no face standing vertical, no two
/// corners at one place in plan with different heights, no two faces over one another. Otherwise the terrain is triangulated
/// from the corners by its own method (Delaunay, <see cref="Terrains"/>), a place met at several heights taking the highest
/// (a site model's ground is its top), and the reason is said.
/// </summary>
public static class TerrainFaces
{
    /// <summary>What a surface becomes: the points kept, its faces as the TIN (null: triangulated from the points), why not.</summary>
    public sealed record Surface(List<Vec3> Points, List<(int A, int B, int C)>? Faces, string? Why);

    /// <summary>A face whose normal leans less than this from horizontal (its plan area over its area) stands vertical.</summary>
    const double Upright = 1e-6;

    /// <summary>Two faces overlap in plan when one reaches more than this (m) into the other: shared edges and corners never do.</summary>
    const double Reach = 1e-6;

    static string N(double v) => v.ToString("0.###", CultureInfo.InvariantCulture);

    public static Surface Of(IReadOnlyList<Vec3> points, IReadOnlyList<(int A, int B, int C)> faces)
    {
        foreach (var (a, b, c) in faces)
            if (a < 0 || b < 0 || c < 0 || a >= points.Count || b >= points.Count || c >= points.Count)
                throw new CommandException("A terrain's face names a point it does not have.");
        // Faces without area (in space) are no faces; the points none of the others use go with them.
        var kept = new List<(int A, int B, int C)>(faces.Count);
        var vertical = 0;
        foreach (var f in faces)
        {
            var (p, q, r) = (points[f.A], points[f.B], points[f.C]);
            var n = Vec3.Cross(q - p, r - p);
            var area = n.Length;
            if (!(area > 1e-12)) continue;
            if (Math.Abs(n.Z) < Upright * area) { vertical++; continue; }
            // Counter-clockwise seen from above, as a TIN's are.
            kept.Add(n.Z > 0 ? f : (f.A, f.C, f.B));
        }
        string? why = null;
        if (vertical > 0) why = $"it has faces standing vertical ({vertical})";
        var used = Compact(points, kept, out var tris);
        if (why == null && tris.Count == 0) why = "it has no face with an area in plan";
        why ??= TwoHeights(used) ?? Overlap(used, tris);
        if (why == null) return new Surface(used, tris, null);
        // Every corner of the surface, a place met at several heights at its highest.
        var top = new Dictionary<(long, long), int>();
        var o = new List<Vec3>();
        foreach (var p in points)
        {
            if (!(double.IsFinite(p.X) && double.IsFinite(p.Y) && double.IsFinite(p.Z))) continue;
            var key = ((long)Math.Round(p.X * 1e5), (long)Math.Round(p.Y * 1e5));
            if (top.TryGetValue(key, out var i)) { if (p.Z > o[i].Z) o[i] = p; }
            else { top[key] = o.Count; o.Add(p); }
        }
        return new Surface(o, null, why);
    }

    /// <summary>The points the faces use, in the order they come, and the faces renumbered to them.</summary>
    static List<Vec3> Compact(IReadOnlyList<Vec3> points, List<(int A, int B, int C)> faces, out List<(int A, int B, int C)> renumbered)
    {
        var map = new int[points.Count];
        Array.Fill(map, -1);
        var o = new List<Vec3>();
        int M(int i) { if (map[i] < 0) { map[i] = o.Count; o.Add(points[i]); } return map[i]; }
        renumbered = new List<(int, int, int)>(faces.Count);
        foreach (var (a, b, c) in faces) renumbered.Add((M(a), M(b), M(c)));
        return o;
    }

    /// <summary>Two points at one place in plan (0.01 mm) with different heights (more than 1 mm), said with the place; null when none.</summary>
    static string? TwoHeights(List<Vec3> points)
    {
        var seen = new Dictionary<(long, long), double>();
        foreach (var p in points)
        {
            var key = ((long)Math.Round(p.X * 1e5), (long)Math.Round(p.Y * 1e5));
            if (!seen.TryGetValue(key, out var z)) seen[key] = p.Z;
            else if (Math.Abs(z - p.Z) > 1e-3) return $"it has two heights at ({N(p.X)}, {N(p.Y)}): {N(Math.Min(z, p.Z))} and {N(Math.Max(z, p.Z))}";
        }
        return null;
    }

    /// <summary>
    /// Two faces over one another in plan, said with where; null when none. The faces in a grid of cells about a face's size,
    /// each pair tried once (in the cell holding the lower-left corner of where their boxes meet), by the separating axes of
    /// two triangles: an edge of one with the other wholly on its outer side, within <see cref="Reach"/>, parts them.
    /// </summary>
    static string? Overlap(List<Vec3> p, List<(int A, int B, int C)> tris)
    {
        if (tris.Count < 2) return null;
        double x0 = double.MaxValue, y0 = double.MaxValue, x1 = double.MinValue, y1 = double.MinValue;
        foreach (var q in p) { x0 = Math.Min(x0, q.X); y0 = Math.Min(y0, q.Y); x1 = Math.Max(x1, q.X); y1 = Math.Max(y1, q.Y); }
        var cell = Math.Max(Math.Sqrt(Math.Max((x1 - x0) * (y1 - y0), 1e-12) / tris.Count) * 1.5, 1e-6);
        var nx = Math.Clamp((int)Math.Ceiling((x1 - x0) / cell) + 1, 1, 1 << 14);
        var ny = Math.Clamp((int)Math.Ceiling((y1 - y0) / cell) + 1, 1, 1 << 14);
        cell = Math.Max((x1 - x0) / Math.Max(nx - 1, 1), (y1 - y0) / Math.Max(ny - 1, 1));
        if (!(cell > 0)) cell = 1;
        int Cx(double x) => Math.Clamp((int)Math.Floor((x - x0) / cell), 0, nx - 1);
        int Cy(double y) => Math.Clamp((int)Math.Floor((y - y0) / cell), 0, ny - 1);
        var boxes = new (double X0, double Y0, double X1, double Y1)[tris.Count];
        var cells = new Dictionary<long, List<int>>();
        for (var t = 0; t < tris.Count; t++)
        {
            var (a, b, c) = (p[tris[t].A], p[tris[t].B], p[tris[t].C]);
            var box = boxes[t] = (Math.Min(a.X, Math.Min(b.X, c.X)), Math.Min(a.Y, Math.Min(b.Y, c.Y)), Math.Max(a.X, Math.Max(b.X, c.X)), Math.Max(a.Y, Math.Max(b.Y, c.Y)));
            for (var i = Cx(box.X0); i <= Cx(box.X1); i++)
                for (var j = Cy(box.Y0); j <= Cy(box.Y1); j++)
                {
                    var k = (long)j * nx + i;
                    if (!cells.TryGetValue(k, out var l)) cells[k] = l = [];
                    l.Add(t);
                }
        }
        foreach (var (k, list) in cells)
        {
            var (ci, cj) = ((int)(k % nx), (int)(k / nx));
            for (var u = 0; u < list.Count; u++)
                for (var w = u + 1; w < list.Count; w++)
                {
                    var (s, t) = (list[u], list[w]);
                    var (bs, bt) = (boxes[s], boxes[t]);
                    var (mx, my) = (Math.Max(bs.X0, bt.X0), Math.Max(bs.Y0, bt.Y0));
                    if (mx > Math.Min(bs.X1, bt.X1) - Reach || my > Math.Min(bs.Y1, bt.Y1) - Reach) continue;
                    if (Cx(mx) != ci || Cy(my) != cj) continue;
                    if (Apart(p, tris[s], tris[t]) || Apart(p, tris[t], tris[s])) continue;
                    var (a, b, c) = (p[tris[s].A], p[tris[s].B], p[tris[s].C]);
                    return $"two of its faces lie over one another near ({N((a.X + b.X + c.X) / 3)}, {N((a.Y + b.Y + c.Y) / 3)})";
                }
        }
        return null;
    }

    /// <summary>Whether an edge of <paramref name="s"/> (counter-clockwise) has all of <paramref name="t"/> on its outer side, within <see cref="Reach"/>.</summary>
    static bool Apart(List<Vec3> p, (int A, int B, int C) s, (int A, int B, int C) t)
    {
        Span<int> e = [s.A, s.B, s.C];
        Span<int> o = [t.A, t.B, t.C];
        for (var i = 0; i < 3; i++)
        {
            var (a, b) = (p[e[i]], p[e[(i + 1) % 3]]);
            var (dx, dy) = (b.X - a.X, b.Y - a.Y);
            var len = Math.Sqrt(dx * dx + dy * dy);
            if (len < 1e-15) continue;
            var inside = false;
            foreach (var v in o)
            {
                // How far it reaches to the inner (left) side of the edge.
                var d = (dx * (p[v].Y - a.Y) - dy * (p[v].X - a.X)) / len;
                if (d > Reach) { inside = true; break; }
            }
            if (!inside) return true;
        }
        return false;
    }
}
