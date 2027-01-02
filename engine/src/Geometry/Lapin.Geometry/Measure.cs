namespace Lapin.Geometry;

/// <summary>Measurements, all from the face triangulation (m, m², m³).</summary>
public static class Measure
{
    /// <summary>
    /// How thin a cloud of points is, never less than it is: the smallest side of its box along the world's axes or along its own
    /// principal axes (those of its points' spread), whichever is smaller. A thin plate turned out of the axes reads as thin, where
    /// the world's box alone read it as large (audit 02.01.2027, P7). Infinity for no point.
    /// </summary>
    public static double Narrowest(IReadOnlyList<Vec3> points)
    {
        if (points.Count == 0) return double.PositiveInfinity;
        static double Side(IReadOnlyList<Vec3> pts, Vec3 axis)
        {
            double lo = double.MaxValue, hi = double.MinValue;
            foreach (var p in pts) { var d = Vec3.Dot(p, axis); lo = Math.Min(lo, d); hi = Math.Max(hi, d); }
            return hi - lo;
        }
        var best = Math.Min(Side(points, new Vec3(1, 0, 0)), Math.Min(Side(points, new Vec3(0, 1, 0)), Side(points, Vec3.UnitZ)));
        if (points.Count < 4) return best;
        // The spread's matrix about the centre, its axes by Jacobi's rotations (a few sweeps settle a 3 × 3).
        var c = Vec3.Zero;
        foreach (var p in points) c += p;
        c *= 1.0 / points.Count;
        var a = new double[3, 3];
        foreach (var p in points)
        {
            var d = p - c;
            double[] v = [d.X, d.Y, d.Z];
            for (var i = 0; i < 3; i++) for (var j = 0; j < 3; j++) a[i, j] += v[i] * v[j];
        }
        var e = new double[3, 3] { { 1, 0, 0 }, { 0, 1, 0 }, { 0, 0, 1 } };
        for (var sweep = 0; sweep < 32; sweep++)
        {
            var off = Math.Abs(a[0, 1]) + Math.Abs(a[0, 2]) + Math.Abs(a[1, 2]);
            if (off < 1e-15 * (Math.Abs(a[0, 0]) + Math.Abs(a[1, 1]) + Math.Abs(a[2, 2]) + 1e-300)) break;
            foreach (var (p, q) in new[] { (0, 1), (0, 2), (1, 2) })
            {
                if (Math.Abs(a[p, q]) < 1e-300) continue;
                var theta = (a[q, q] - a[p, p]) / (2 * a[p, q]);
                var t = Math.Sign(theta) / (Math.Abs(theta) + Math.Sqrt(theta * theta + 1));
                if (theta == 0) t = 1;
                var cs = 1 / Math.Sqrt(t * t + 1);
                var sn = t * cs;
                for (var k = 0; k < 3; k++)
                {
                    double akp = a[k, p], akq = a[k, q];
                    a[k, p] = cs * akp - sn * akq; a[k, q] = sn * akp + cs * akq;
                }
                for (var k = 0; k < 3; k++)
                {
                    double apk = a[p, k], aqk = a[q, k];
                    a[p, k] = cs * apk - sn * aqk; a[q, k] = sn * apk + cs * aqk;
                }
                for (var k = 0; k < 3; k++)
                {
                    double ekp = e[k, p], ekq = e[k, q];
                    e[k, p] = cs * ekp - sn * ekq; e[k, q] = sn * ekp + cs * ekq;
                }
            }
        }
        for (var k = 0; k < 3; k++)
        {
            var axis = new Vec3(e[0, k], e[1, k], e[2, k]);
            if (axis.Length > 1e-9 && double.IsFinite(axis.Length)) best = Math.Min(best, Side(points, axis.Normalized()));
        }
        return best;
    }

    public static IEnumerable<(int A, int B, int C)> Triangles(Solid s) =>
        s.Faces.SelectMany(f => Triangulator.Face(s.Vertices, f.Outer, f.Holes, f.Normal));

    /// <summary>Area of one face: outer loop minus its holes.</summary>
    public static double FaceArea(Solid s, int faceIndex)
    {
        var f = s.Faces[faceIndex];
        var outer = VecMath.NewellNormal(f.Outer.Select(i => s.Vertices[i]).ToArray()).Length;
        var holes = f.Holes.Sum(h => VecMath.NewellNormal(h.Select(i => s.Vertices[i]).ToArray()).Length);
        return Math.Max(0, outer - holes);
    }

    public static double SurfaceArea(Solid s) => Enumerable.Range(0, s.Faces.Length).Sum(i => FaceArea(s, i));

    /// <summary>Signed volume by the divergence theorem; negative means inward normals.</summary>
    public static double SignedVolume(Solid s)
    {
        if (s.Vertices.Length == 0) return 0;
        // The tetrahedra from the first vertex, not from the origin: at georeferenced coordinates (500 km out) the products
        // about the origin would cancel to the last digits and lose the volume of a small body.
        var o = s.Vertices[0];
        double v = 0;
        foreach (var (ia, ib, ic) in Triangles(s))
            v += Vec3.Dot(s.Vertices[ia] - o, Vec3.Cross(s.Vertices[ib] - o, s.Vertices[ic] - o));
        return v / 6;
    }

    public static double Volume(Solid s) => Math.Abs(SignedVolume(s));

    /// <summary>
    /// The edges of a solid's face loops that do not close it: a directed edge not used exactly once, or not met exactly once by
    /// its reverse (an open seam, or an edge shared by four faces where bodies touch). 0: closed and consistently oriented, a body
    /// a boolean can take.
    /// </summary>
    public static int OpenEdges(Solid s)
    {
        // The mixed hash: a long's own is a ^ b, a handful of values for every edge between nearby vertices, and a long braid's
        // 150,000 points took minutes to check (decision 4295).
        var uses = new Dictionary<long, int>(EdgeKeys.Comparer);
        static long Key(int a, int b) => ((long)a << 32) | (uint)b;
        void Count(int[] loop)
        {
            for (var i = 0; i < loop.Length; i++)
            {
                var k = Key(loop[i], loop[(i + 1) % loop.Length]);
                uses[k] = uses.GetValueOrDefault(k) + 1;
            }
        }
        foreach (var f in s.Faces)
        {
            Count(f.Outer);
            foreach (var h in f.Holes) Count(h);
        }
        var open = 0;
        foreach (var (k, n) in uses)
        {
            var (a, b) = ((int)(k >> 32), (int)k);
            if (a != b && (n != 1 || uses.GetValueOrDefault(Key(b, a)) != 1)) open++;
        }
        return open;
    }

    public static (Vec3 Min, Vec3 Max)? Bounds(Solid s)
    {
        if (s.Vertices.Length == 0) return null;
        var min = new Vec3(s.Vertices.Min(p => p.X), s.Vertices.Min(p => p.Y), s.Vertices.Min(p => p.Z));
        var max = new Vec3(s.Vertices.Max(p => p.X), s.Vertices.Max(p => p.Y), s.Vertices.Max(p => p.Z));
        return (min, max);
    }

    /// <summary>The box round several solids (those without vertices left out); null when none has any.</summary>
    public static (Vec3 Min, Vec3 Max)? Bounds(IEnumerable<Solid> solids)
    {
        (Vec3 Min, Vec3 Max)? o = null;
        foreach (var s in solids)
            if (Bounds(s) is { } b)
                o = o is { } a
                    ? (new Vec3(Math.Min(a.Min.X, b.Min.X), Math.Min(a.Min.Y, b.Min.Y), Math.Min(a.Min.Z, b.Min.Z)), new Vec3(Math.Max(a.Max.X, b.Max.X), Math.Max(a.Max.Y, b.Max.Y), Math.Max(a.Max.Z, b.Max.Z)))
                    : b;
        return o;
    }

    /// <summary>Largest distance from a loop vertex to the face's own plane.</summary>
    public static double FacePlanarity(Solid s, int faceIndex)
    {
        var f = s.Faces[faceIndex];
        var origin = s.Vertices[f.Outer[0]];
        double worst = 0;
        foreach (var loop in new[] { f.Outer }.Concat(f.Holes))
            foreach (var id in loop)
                worst = Math.Max(worst, Math.Abs(Vec3.Dot(s.Vertices[id] - origin, f.Normal)));
        return worst;
    }
}
