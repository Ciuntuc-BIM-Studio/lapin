using Lapin.Geometry;
using Lapin.Platform;

namespace Lapin.Scan;

/// <summary>
/// An element's surface told into its main faces, and which of it a scanner can reach (docs/plan-scan-to-bim.md, S0; the
/// user's correction of 08.12.2026, decision 1695). A wall's faces are its <c>exterior</c> and <c>interior</c> (the exterior
/// the side its first layer lies on, the right of its axis unless it is flipped), its <c>top</c>, <c>bottom</c> and
/// <c>ends</c> (and the reveals of its openings, which face along it); any other element's are its <c>top</c>, <c>bottom</c>
/// and its sides by the model's axes (<c>+x</c>, <c>-x</c>, <c>+y</c>, <c>-y</c>). A triangle goes to the face its normal
/// points to most (up or down past 60° from level: top or bottom).
/// <para>
/// A point of the surface is <b>hidden</b> when another element touches it there: a face of that element within
/// <see cref="Contact"/> of it facing back at it (a wall's end against the wall it butts, its bottom on a floor, a top under a
/// slab), or the point <see cref="Contact"/> out from the face inside that element's body (a wall drawn into another). No
/// scanner sees a hidden point: the coverage counts only the rest. The distances are measured as before, every point near
/// the surface taken.
/// </para>
/// </summary>
public sealed class ScanFaces
{
    /// <summary>How near (m) another element's face, or how deep its body, makes a point of the surface hidden.</summary>
    public const double Contact = 0.005;
    /// <summary>The share of a face hidden for the face to be called hidden as a whole.</summary>
    public const double HiddenShare = 0.9;

    public static readonly string[] WallFaces = ["exterior", "interior", "top", "bottom", "ends"];
    public static readonly string[] AxisFaces = ["top", "bottom", "+x", "-x", "+y", "-y"];

    /// <summary>A face's area (m²), the part of it hidden, the share of the rest the scan supports, and whether it is hidden as a whole.</summary>
    public sealed record Face(string Name, double Area, double HiddenArea, double Coverage, bool Hidden);

    public IReadOnlyList<string> Names { get; }
    /// <summary>The face each triangle of the surface belongs to (an index into <see cref="Names"/>).</summary>
    public int[] Of { get; }
    readonly IReadOnlyList<Body> _others;

    ScanFaces(IReadOnlyList<string> names, int[] of, IReadOnlyList<Body>? others)
    {
        Names = names; Of = of; _others = others ?? [];
    }

    static int Vertical(Vec3 n) => n.Z > 0.5 ? 0 : n.Z < -0.5 ? 1 : -1;

    /// <summary>Faces by the model's axes: top, bottom, and the side each triangle faces most.</summary>
    public static ScanFaces ByAxes(ScanSurface s, IReadOnlyList<Body>? others = null)
    {
        var of = new int[s.Tris.Length];
        for (var t = 0; t < of.Length; t++)
        {
            var n = s.Tris[t].Normal;
            var v = Vertical(n);
            of[t] = v >= 0 ? v : Math.Abs(n.X) >= Math.Abs(n.Y) ? (n.X >= 0 ? 2 : 3) : (n.Y >= 0 ? 4 : 5);
        }
        return new(AxisFaces, of, others);
    }

    /// <summary>A wall's faces, across its axis (straight or an arc) at each triangle: exterior, interior, top, bottom, ends.</summary>
    public static ScanFaces ForWall(ScanSurface s, PathCurve axis, bool exteriorRight, IReadOnlyList<Body>? others = null)
    {
        var of = new int[s.Tris.Length];
        for (var t = 0; t < of.Length; t++)
        {
            var tr = s.Tris[t];
            var n = tr.Normal;
            var v = Vertical(n);
            if (v >= 0) { of[t] = v + 2; continue; }
            var g = (tr.A + tr.B + tr.C) * (1.0 / 3) + s.Origin;
            var along = axis.TangentAt(axis.Project(new Vec2(g.X, g.Y)));
            var h = new Vec2(n.X, n.Y);
            if (Math.Abs(Vec2.Dot(h, along)) > Math.Abs(Vec2.Dot(h, along.Perp))) { of[t] = 4; continue; }
            var left = Vec2.Dot(h, along.Perp) > 0;
            of[t] = left == exteriorRight ? 1 : 0;
        }
        return new(WallFaces, of, others);
    }

    /// <summary>Whether the point <paramref name="p"/> of the surface (relative to its origin), on a face of normal <paramref name="n"/>, is hidden by another element.</summary>
    public bool Hidden(Vec3 p, Vec3 n)
    {
        foreach (var b in _others) if (b.Covers(p, n)) return true;
        return false;
    }

    /// <summary>
    /// Another element's body near the one measured, relative to the measured surface's origin: its triangles filed in columns
    /// (a grid in plan), each listing every triangle whose plan box, grown by <see cref="Contact"/>, reaches it.
    /// </summary>
    public sealed class Body
    {
        const int MaxSide = 256;
        readonly Tri[] _tris;
        readonly int[] _part;
        readonly int _parts;
        readonly Vec3 _min, _max;
        readonly double _cell;
        readonly int _nx, _ny;
        readonly int[] _start, _items;

        Body(Tri[] tris, int[] part, int parts, Vec3 min, Vec3 max)
        {
            _tris = tris; _part = part; _parts = parts; _min = min; _max = max;
            var ext = max - min;
            _cell = Math.Max(0.05, Math.Max(ext.X, ext.Y) / MaxSide);
            _nx = Math.Max(1, (int)Math.Ceiling(ext.X / _cell) + 1);
            _ny = Math.Max(1, (int)Math.Ceiling(ext.Y / _cell) + 1);
            var counts = new int[_nx * _ny + 1];
            int[]? start = null, items = null;
            for (var pass = 0; pass < 2; pass++)
            {
                for (var t = 0; t < tris.Length; t++)
                {
                    var (i0, j0) = CellOf(tris[t].Min.X - Contact, tris[t].Min.Y - Contact);
                    var (i1, j1) = CellOf(tris[t].Max.X + Contact, tris[t].Max.Y + Contact);
                    for (var i = i0; i <= i1; i++)
                        for (var j = j0; j <= j1; j++)
                        {
                            var c = i * _ny + j;
                            if (pass == 0) counts[c + 1]++;
                            else items![start![c] + counts[c]++] = t;
                        }
                }
                if (pass == 0)
                {
                    for (var c = 1; c < counts.Length; c++) counts[c] += counts[c - 1];
                    start = counts;
                    items = new int[counts[^1]];
                    counts = new int[counts.Length];
                }
            }
            _start = start!;
            _items = items!;
        }

        /// <summary>A body from an element's parts' triangles (world coordinates), set relative to <paramref name="origin"/>; null when it has none.</summary>
        public static Body? Of(IReadOnlyList<IReadOnlyList<(Vec3 A, Vec3 B, Vec3 C)>> parts, Vec3 origin)
        {
            var tris = new List<Tri>();
            var part = new List<int>();
            for (var i = 0; i < parts.Count; i++)
                foreach (var (a, b, c) in parts[i])
                {
                    var t = Tri.Make(a - origin, b - origin, c - origin);
                    if (t.IsDegenerate) continue;
                    tris.Add(t);
                    part.Add(i);
                }
            if (tris.Count == 0) return null;
            Vec3 min = tris[0].Min, max = tris[0].Max;
            foreach (var t in tris) { min = Collisions.Min(min, t.Min); max = Collisions.Max(max, t.Max); }
            return new Body([.. tris], [.. part], parts.Count, min, max);
        }

        public Vec3 Min => _min;
        public Vec3 Max => _max;

        (int, int) CellOf(double x, double y) => (
            Math.Clamp((int)Math.Floor((x - _min.X) / _cell), 0, _nx - 1),
            Math.Clamp((int)Math.Floor((y - _min.Y) / _cell), 0, _ny - 1));

        /// <summary>
        /// Whether it hides the point <paramref name="p"/> of a face of normal <paramref name="n"/>: a face of it within
        /// <see cref="Contact"/> of the point facing back at it, or the point <see cref="Contact"/> out from the face inside one of its parts.
        /// </summary>
        public bool Covers(Vec3 p, Vec3 n)
        {
            const double g = 2 * Contact;
            if (p.X < _min.X - g || p.Y < _min.Y - g || p.Z < _min.Z - g || p.X > _max.X + g || p.Y > _max.Y + g || p.Z > _max.Z + g) return false;
            var (ci, cj) = CellOf(p.X, p.Y);
            var c = ci * _ny + cj;
            var q = p + n * Contact;
            // The ray from q straight up, set off a hair so it never runs along a shared edge: its crossings with each part.
            var o = new Vec3(q.X + 1.37e-7, q.Y + 0.71e-7, q.Z);
            Span<int> crossings = _parts <= 64 ? stackalloc int[_parts] : new int[_parts];
            for (var k = _start[c]; k < _start[c + 1]; k++)
            {
                ref readonly var t = ref _tris[_items[k]];
                if (Vec3.Dot(t.Normal, n) < -0.9
                    && p.X >= t.Min.X - Contact && p.X <= t.Max.X + Contact && p.Y >= t.Min.Y - Contact && p.Y <= t.Max.Y + Contact && p.Z >= t.Min.Z - Contact && p.Z <= t.Max.Z + Contact
                    && (Collisions.ClosestOnTriangle(p, t) - p).Length <= Contact) return true;
                if (t.Max.Z >= o.Z && UpCrosses(o, t)) crossings[_part[_items[k]]]++;
            }
            foreach (var x in crossings) if ((x & 1) == 1) return true;
            return false;
        }

        /// <summary>Whether the ray from <paramref name="o"/> straight up crosses the triangle (its plan containing the point, the crossing above it).</summary>
        static bool UpCrosses(Vec3 o, in Tri t)
        {
            if (Math.Abs(t.Normal.Z) < 1e-12) return false;
            if (o.X < t.Min.X || o.X > t.Max.X || o.Y < t.Min.Y || o.Y > t.Max.Y) return false;
            double Side(Vec3 a, Vec3 b) => (b.X - a.X) * (o.Y - a.Y) - (b.Y - a.Y) * (o.X - a.X);
            double s0 = Side(t.A, t.B), s1 = Side(t.B, t.C), s2 = Side(t.C, t.A);
            var inside = (s0 >= 0 && s1 >= 0 && s2 >= 0) || (s0 <= 0 && s1 <= 0 && s2 <= 0);
            if (!inside) return false;
            // The plane's height over the point.
            var z = t.A.Z - (t.Normal.X * (o.X - t.A.X) + t.Normal.Y * (o.Y - t.A.Y)) / t.Normal.Z;
            return z > o.Z;
        }
    }
}
