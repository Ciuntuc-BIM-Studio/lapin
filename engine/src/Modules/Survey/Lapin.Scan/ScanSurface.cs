using Lapin.Geometry;
using Lapin.Platform;

namespace Lapin.Scan;

/// <summary>
/// An element's exact surface for measuring a scan against (docs/plan-scan-to-bim.md, S0): its parts' own triangles (their
/// solids tessellated, or the mesh a part came as: never a coarser copy for the screen, <c>Lapin.Geometry/Chords</c>' rule),
/// relative to <see cref="Origin"/> (the middle of its box) so the arithmetic stays well conditioned far from the project's
/// origin. The faces two of its parts share (a layered wall's layers against each other) are inside the element, never seen
/// by a scanner: they are <see cref="Internal"/> and take no part. The triangles are filed in a uniform grid whose cells
/// list every triangle within the search radius of them, so the nearest face of a point is found among a few.
/// </summary>
public sealed class ScanSurface
{
    /// <summary>The grid holds at most this many cells: a larger element gets coarser cells.</summary>
    const long MaxCells = 2_000_000;
    /// <summary>How close (m) a face lies on another part's surface to be shared with it.</summary>
    const double Shared = 1e-4;

    public Vec3 Origin { get; }
    /// <summary>The element's box, relative to <see cref="Origin"/>.</summary>
    public Vec3 Min { get; }
    public Vec3 Max { get; }
    public Tri[] Tris { get; }
    public bool[] Internal { get; }
    /// <summary>The surface's area (m²), its internal faces left out.</summary>
    public double Area { get; }
    /// <summary>The radius the grid was made for: a point farther from every face than this may not find its nearest.</summary>
    public double Radius { get; }

    readonly Vec3 _lo;
    readonly double _cell;
    readonly int _nx, _ny, _nz;
    readonly int[] _start;
    readonly int[] _items;

    ScanSurface(Vec3 origin, Vec3 min, Vec3 max, Tri[] tris, int[] part, double radius)
    {
        Origin = origin; Min = min; Max = max; Tris = tris; Radius = radius;
        _lo = min - new Vec3(radius, radius, radius);
        var ext = max - min + new Vec3(2 * radius, 2 * radius, 2 * radius);
        var volume = Math.Max(ext.X, 1e-3) * Math.Max(ext.Y, 1e-3) * Math.Max(ext.Z, 1e-3);
        _cell = Math.Max(radius, Math.Cbrt(volume / MaxCells));
        _nx = Math.Max(1, (int)Math.Ceiling(ext.X / _cell) + 1);
        _ny = Math.Max(1, (int)Math.Ceiling(ext.Y / _cell) + 1);
        _nz = Math.Max(1, (int)Math.Ceiling(ext.Z / _cell) + 1);
        // Each triangle in every cell its box grown by the radius touches (two passes: counts, then the lists).
        var counts = new int[_nx * _ny * _nz + 1];
        for (var pass = 0; pass < 2; pass++)
        {
            for (var t = 0; t < tris.Length; t++)
            {
                var (i0, j0, k0) = CellOf(tris[t].Min - new Vec3(radius, radius, radius));
                var (i1, j1, k1) = CellOf(tris[t].Max + new Vec3(radius, radius, radius));
                for (var i = i0; i <= i1; i++)
                    for (var j = j0; j <= j1; j++)
                        for (var k = k0; k <= k1; k++)
                        {
                            var c = (i * _ny + j) * _nz + k;
                            if (pass == 0) counts[c + 1]++;
                            else _items![_start![c] + counts[c]++] = t;
                        }
            }
            if (pass == 0)
            {
                for (var c = 1; c < counts.Length; c++) counts[c] += counts[c - 1];
                _start = counts;
                _items = new int[counts[^1]];
                counts = new int[counts.Length];
            }
        }
        _start ??= [];
        _items ??= [];

        // The faces one part shares with another: their middle and three points towards their corners on the other part's surface.
        Internal = new bool[tris.Length];
        if (part.Distinct().Skip(1).Any())
            for (var t = 0; t < tris.Length; t++)
            {
                var tr = tris[t];
                var g = (tr.A + tr.B + tr.C) * (1.0 / 3);
                Internal[t] = new[] { g, g + (tr.A - g) * 0.8, g + (tr.B - g) * 0.8, g + (tr.C - g) * 0.8 }.All(p => OnOtherPart(p, part, part[t]));
            }
        double area = 0;
        for (var t = 0; t < tris.Length; t++) if (!Internal[t]) area += AreaOf(tris[t]);
        Area = area;
    }

    bool OnOtherPart(Vec3 p, int[] part, int own)
    {
        if (!Cell(p, out var c)) return false;
        for (var n = _start[c]; n < _start[c + 1]; n++)
        {
            var t = _items[n];
            if (part[t] == own) continue;
            if ((Collisions.ClosestOnTriangle(p, Tris[t]) - p).Length <= Shared) return true;
        }
        return false;
    }

    public static double AreaOf(in Tri t) => Vec3.Cross(t.B - t.A, t.C - t.A).Length / 2;

    (int, int, int) CellOf(Vec3 p) => (
        Math.Clamp((int)Math.Floor((p.X - _lo.X) / _cell), 0, _nx - 1),
        Math.Clamp((int)Math.Floor((p.Y - _lo.Y) / _cell), 0, _ny - 1),
        Math.Clamp((int)Math.Floor((p.Z - _lo.Z) / _cell), 0, _nz - 1));

    bool Cell(Vec3 p, out int c)
    {
        c = 0;
        double fx = (p.X - _lo.X) / _cell, fy = (p.Y - _lo.Y) / _cell, fz = (p.Z - _lo.Z) / _cell;
        if (!(fx >= 0 && fy >= 0 && fz >= 0)) return false;
        int i = (int)fx, j = (int)fy, k = (int)fz;
        if (i >= _nx || j >= _ny || k >= _nz) return false;
        c = (i * _ny + j) * _nz + k;
        return true;
    }

    /// <summary>
    /// A point's distance (relative to <see cref="Origin"/>) to the surface, signed by the nearest face's normal (outside +,
    /// inside −); +∞ when no face is within <see cref="Radius"/> of it (it may be nearer than that only to a face filed elsewhere:
    /// never, as every face is filed in every cell within the radius of it).
    /// </summary>
    public double Signed(Vec3 p) => Signed(p, out _);

    /// <summary><see cref="Signed(Vec3)"/>, with the normal of the face that decided it (zero when none is near).</summary>
    public double Signed(Vec3 p, out Vec3 normal)
    {
        normal = new Vec3(0, 0, 0);
        if (!Cell(p, out var c)) return double.PositiveInfinity;
        double best = double.PositiveInfinity, side = 0;
        for (var n = _start[c]; n < _start[c + 1]; n++)
        {
            var t = _items[n];
            if (Internal[t]) continue;
            ref readonly var tr = ref Tris[t];
            // Its box farther than the best found: not nearer.
            var dx = Math.Max(0, Math.Max(tr.Min.X - p.X, p.X - tr.Max.X));
            var dy = Math.Max(0, Math.Max(tr.Min.Y - p.Y, p.Y - tr.Max.Y));
            var dz = Math.Max(0, Math.Max(tr.Min.Z - p.Z, p.Z - tr.Max.Z));
            var box = dx * dx + dy * dy + dz * dz;
            if (box > best * (1 + 1e-9) + 1e-14) continue;
            var d = p - Collisions.ClosestOnTriangle(p, tr);
            var d2 = Vec3.Dot(d, d);
            var along = Vec3.Dot(d, tr.Normal);
            // At an edge or a corner several faces are as near: the one the point stands most squarely off says the side.
            if (d2 < best * (1 - 1e-9) - 1e-14) { best = d2; side = along; normal = tr.Normal; }
            else if (d2 <= best * (1 + 1e-9) + 1e-14 && Math.Abs(along) > Math.Abs(side)) { best = Math.Min(best, d2); side = along; normal = tr.Normal; }
        }
        if (double.IsPositiveInfinity(best)) return best;
        var dist = Math.Sqrt(best);
        return side < 0 ? -dist : dist;
    }

    /// <summary>
    /// Points on the surface about <paramref name="spacing"/> apart (each face's own grid in its plane, the cells' middles that
    /// fall in it; a face too small for one gets its middle), each with the area it stands for and the triangle it lies on,
    /// relative to <see cref="Origin"/>.
    /// </summary>
    public (Vec3[] At, double[] Weight, int[] Tri) Samples(double spacing)
    {
        var at = new List<Vec3>();
        var w = new List<double>();
        var on = new List<int>();
        for (var t = 0; t < Tris.Length; t++)
        {
            if (Internal[t]) continue;
            var tr = Tris[t];
            var area = AreaOf(tr);
            if (!(area > 0)) continue;
            var u = (tr.B - tr.A).Normalized();
            var v = Vec3.Cross(tr.Normal, u);
            Vec2 P(Vec3 q) => new(Vec3.Dot(q - tr.A, u), Vec3.Dot(q - tr.A, v));
            Vec2 a = P(tr.A), b = P(tr.B), c = P(tr.C);
            double x0 = Math.Min(a.X, Math.Min(b.X, c.X)), x1 = Math.Max(a.X, Math.Max(b.X, c.X));
            double y0 = Math.Min(a.Y, Math.Min(b.Y, c.Y)), y1 = Math.Max(a.Y, Math.Max(b.Y, c.Y));
            var den = Vec2.Cross(b - a, c - a);
            var first = at.Count;
            for (var x = x0 + spacing / 2; x < x1; x += spacing)
                for (var y = y0 + spacing / 2; y < y1; y += spacing)
                {
                    var q = new Vec2(x, y);
                    var l1 = Vec2.Cross(q - a, c - a) / den;
                    var l2 = Vec2.Cross(b - a, q - a) / den;
                    if (l1 < 0 || l2 < 0 || l1 + l2 > 1) continue;
                    at.Add(tr.A + u * x + v * y);
                }
            if (at.Count == first) at.Add((tr.A + tr.B + tr.C) * (1.0 / 3));
            var each = area / (at.Count - first);
            for (var i = first; i < at.Count; i++) { w.Add(each); on.Add(t); }
        }
        return ([.. at], [.. w], [.. on]);
    }

    /// <summary>An element's surface from its geometry's parts; null when it has none to measure.</summary>
    public static ScanSurface? Of(ElementGeometry? g, double radius) => g == null ? null : Of(PartsOf(g), radius);

    /// <summary>An element's parts' triangles (world coordinates): each part's mesh, or its solid tessellated.</summary>
    public static List<List<(Vec3 A, Vec3 B, Vec3 C)>> PartsOf(ElementGeometry g)
    {
        var parts = new List<List<(Vec3 A, Vec3 B, Vec3 C)>>();
        foreach (var p in g.Parts)
        {
            var list = new List<(Vec3, Vec3, Vec3)>();
            if (p.Mesh is { } m)
            {
                Vec3 V(int k) => new(m.Xyz[3 * k], m.Xyz[3 * k + 1], m.Xyz[3 * k + 2]);
                for (var i = 0; i + 2 < m.Tris.Length; i += 3) list.Add((V(m.Tris[i]), V(m.Tris[i + 1]), V(m.Tris[i + 2])));
            }
            else if (p.Solid.Faces.Length > 0)
            {
                var t = Tessellator.Tessellate(p.Solid);
                Vec3 P(int k) => new(t.Positions[3 * k], t.Positions[3 * k + 1], t.Positions[3 * k + 2]);
                for (var i = 0; i + 2 < t.Indices.Length; i += 3) list.Add((P(t.Indices[i]), P(t.Indices[i + 1]), P(t.Indices[i + 2])));
            }
            if (list.Count > 0) parts.Add(list);
        }
        return parts;
    }

    /// <summary>A surface from its parts' triangles (world coordinates); null when there are none.</summary>
    public static ScanSurface? Of(IReadOnlyList<IReadOnlyList<(Vec3 A, Vec3 B, Vec3 C)>> parts, double radius)
    {
        Vec3 min = new(double.MaxValue, double.MaxValue, double.MaxValue), max = -min;
        foreach (var part in parts)
            foreach (var (a, b, c) in part) { min = Collisions.Min(min, Collisions.Min(a, Collisions.Min(b, c))); max = Collisions.Max(max, Collisions.Max(a, Collisions.Max(b, c))); }
        if (min.X > max.X) return null;
        var origin = (min + max) * 0.5;
        var tris = new List<Tri>();
        var owner = new List<int>();
        for (var i = 0; i < parts.Count; i++)
            foreach (var (a, b, c) in parts[i])
            {
                var t = Tri.Make(a - origin, b - origin, c - origin);
                if (t.IsDegenerate) continue;
                tris.Add(t);
                owner.Add(i);
            }
        if (tris.Count == 0) return null;
        return new ScanSurface(origin, min - origin, max - origin, [.. tris], [.. owner], radius);
    }
}
