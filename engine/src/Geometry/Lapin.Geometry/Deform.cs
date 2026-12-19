namespace Lapin.Geometry;

/// <summary>
/// Parametric 3D body deformers (docs/plan-parts-sculptural.md S2): Bend, Twist and Taper.
/// Subdivides long edges compatibly (shared edge midpoints, zero T-junctions) before mapping vertices,
/// so planar faces curve smoothly and the resulting <see cref="Solid"/> stays watertight and manifold.
/// </summary>
public static class Deform
{
    /// <summary>
    /// Subdivide a solid's triangles so no edge exceeds <paramref name="maxEdge"/> (metres),
    /// using shared edge-midpoint splitting (no T-junctions, watertightness preserved).
    /// <paramref name="maxTriangles"/> is a soft budget: it is checked before each pass, and one pass may quadruple the count.
    /// </summary>
    public static Solid Subdivide(Solid solid, double maxEdge, int maxPasses = 5, int maxTriangles = 80_000)
    {
        var verts = new List<Vec3>(solid.Vertices);
        var tris = Measure.Triangles(solid).ToList();
        if (tris.Count == 0 || maxEdge <= 1e-6) return solid;

        var maxEdge2 = maxEdge * maxEdge;
        for (var pass = 0; pass < maxPasses && tris.Count < maxTriangles; pass++)
        {
            var splitMap = new Dictionary<(int, int), int>();
            int Split(int a, int b)
            {
                var key = a < b ? (a, b) : (b, a);
                if (splitMap.TryGetValue(key, out var mid)) return mid;
                mid = verts.Count;
                verts.Add((verts[a] + verts[b]) * 0.5);
                splitMap[key] = mid;
                return mid;
            }

            // First mark all edges longer than maxEdge so neighbour triangles split compatibly.
            var anySplit = false;
            foreach (var (a, b, c) in tris)
            {
                if (Vec3.DistanceSquared(verts[a], verts[b]) > maxEdge2) { Split(a, b); anySplit = true; }
                if (Vec3.DistanceSquared(verts[b], verts[c]) > maxEdge2) { Split(b, c); anySplit = true; }
                if (Vec3.DistanceSquared(verts[c], verts[a]) > maxEdge2) { Split(c, a); anySplit = true; }
            }
            if (!anySplit) break;

            var next = new List<(int, int, int)>(tris.Count * 2);
            foreach (var (a, b, c) in tris)
            {
                var hasAb = splitMap.TryGetValue(a < b ? (a, b) : (b, a), out var mab);
                var hasBc = splitMap.TryGetValue(b < c ? (b, c) : (c, b), out var mbc);
                var hasCa = splitMap.TryGetValue(c < a ? (c, a) : (a, c), out var mca);
                var count = (hasAb ? 1 : 0) + (hasBc ? 1 : 0) + (hasCa ? 1 : 0);

                if (count == 0) next.Add((a, b, c));
                else if (count == 3)
                {
                    next.Add((a, mab, mca));
                    next.Add((mab, b, mbc));
                    next.Add((mca, mbc, c));
                    next.Add((mab, mbc, mca));
                }
                else if (count == 1)
                {
                    if (hasAb) { next.Add((a, mab, c)); next.Add((mab, b, c)); }
                    else if (hasBc) { next.Add((a, b, mbc)); next.Add((a, mbc, c)); }
                    else { next.Add((a, b, mca)); next.Add((mca, b, c)); }
                }
                else // count == 2
                {
                    if (!hasAb) { next.Add((c, mca, mbc)); next.Add((a, b, mbc)); next.Add((a, mbc, mca)); }
                    else if (!hasBc) { next.Add((a, mab, mca)); next.Add((b, c, mca)); next.Add((b, mca, mab)); }
                    else { next.Add((b, mbc, mab)); next.Add((c, a, mab)); next.Add((c, mab, mbc)); }
                }
            }
            tris = next;
        }

        return SolidBuilder.Make(verts, tris.Select(t => new FaceInput([t.Item1, t.Item2, t.Item3])), solid.Tag, tol: 1e-7);
    }

    static (Vec3 U, Vec3 V, Vec3 W) Basis(Vec3 axisDir, Vec3? preferredU = null)
    {
        var w = axisDir.Length > 1e-12 ? axisDir.Normalized() : Vec3.UnitZ;
        Vec3 u;
        if (preferredU is { } pu && (pu - w * Vec3.Dot(pu, w)).Length > 1e-9)
            u = (pu - w * Vec3.Dot(pu, w)).Normalized();
        else
            u = Vec3.Cross(Math.Abs(w.Z) < 0.9 ? Vec3.UnitZ : new Vec3(1, 0, 0), w).Normalized();
        var v = Vec3.Cross(w, u).Normalized();
        return (u, v, w);
    }

    static double MaxEdgeFor(Solid solid, double angleDeg, double? overrideEdge)
    {
        if (overrideEdge is > 1e-5) return overrideEdge.Value;
        var b = Measure.Bounds(solid);
        if (b == null) return 0.05;
        var diag = (b.Value.Max - b.Value.Min).Length;
        var steps = Math.Clamp((int)Math.Ceiling(Math.Abs(angleDeg) / 7.5), 8, 48);
        return Math.Max(Chords.Tolerance * 4, diag / steps);
    }

    static Solid Map(Solid solid, Func<Vec3, Vec3> fn)
    {
        var verts = new Vec3[solid.Vertices.Length];
        for (var i = 0; i < verts.Length; i++) verts[i] = fn(solid.Vertices[i]);
        var tris = Measure.Triangles(solid).ToList();
        return SolidBuilder.Make(verts, tris.Select(t => new FaceInput([t.A, t.B, t.C])), solid.Tag, tol: 1e-7);
    }

    /// <summary>Bend <paramref name="solid"/> along <paramref name="axisDir"/> towards <paramref name="bendDir"/> by <paramref name="angleDeg"/>.</summary>
    public static Solid Bend(Solid solid, Vec3 axisDir, Vec3 bendDir, double angleDeg, Vec3? origin = null, double? maxEdge = null)
    {
        if (Math.Abs(angleDeg) < 1e-4 || solid.Vertices.Length == 0) return solid;
        var sub = Subdivide(solid, MaxEdgeFor(solid, angleDeg, maxEdge));
        var (u, v, w) = Basis(axisDir, bendDir);

        double minW = double.PositiveInfinity, maxW = double.NegativeInfinity;
        double minU = double.PositiveInfinity, maxU = double.NegativeInfinity;
        double minV = double.PositiveInfinity, maxV = double.NegativeInfinity;
        foreach (var p in sub.Vertices)
        {
            var pw = Vec3.Dot(p, w); var pu = Vec3.Dot(p, u); var pv = Vec3.Dot(p, v);
            if (pw < minW) minW = pw; if (pw > maxW) maxW = pw;
            if (pu < minU) minU = pu; if (pu > maxU) maxU = pu;
            if (pv < minV) minV = pv; if (pv > maxV) maxV = pv;
        }
        var length = maxW - minW;
        if (length < 1e-6) return solid;

        var o = origin ?? (u * (0.5 * (minU + maxU)) + v * (0.5 * (minV + maxV)) + w * minW);
        var thetaTotal = angleDeg * Math.PI / 180.0;
        var radius = length / thetaTotal; // signed radius along +u

        return Map(sub, p =>
        {
            var d = p - o;
            var du = Vec3.Dot(d, u);
            var dv = Vec3.Dot(d, v);
            var dw = Vec3.Dot(d, w);
            var a = dw / radius;
            var r = radius - du;
            var nu = radius - r * Math.Cos(a);
            var nw = r * Math.Sin(a);
            return o + u * nu + v * dv + w * nw;
        });
    }

    /// <summary>Twist <paramref name="solid"/> around <paramref name="axisDir"/> by <paramref name="angleDeg"/> from <paramref name="startT"/> to <paramref name="endT"/>.</summary>
    public static Solid Twist(Solid solid, Vec3 axisDir, double angleDeg, Vec3? origin = null, double startT = 0, double endT = 1, double? maxEdge = null)
    {
        if (Math.Abs(angleDeg) < 1e-4 || solid.Vertices.Length == 0) return solid;
        var sub = Subdivide(solid, MaxEdgeFor(solid, angleDeg, maxEdge));
        var (u, v, w) = Basis(axisDir);

        double minW = double.PositiveInfinity, maxW = double.NegativeInfinity;
        double minU = double.PositiveInfinity, maxU = double.NegativeInfinity;
        double minV = double.PositiveInfinity, maxV = double.NegativeInfinity;
        foreach (var p in sub.Vertices)
        {
            var pw = Vec3.Dot(p, w); var pu = Vec3.Dot(p, u); var pv = Vec3.Dot(p, v);
            if (pw < minW) minW = pw; if (pw > maxW) maxW = pw;
            if (pu < minU) minU = pu; if (pu > maxU) maxU = pu;
            if (pv < minV) minV = pv; if (pv > maxV) maxV = pv;
        }
        var length = maxW - minW;
        if (length < 1e-6) return solid;

        var o = origin ?? (u * (0.5 * (minU + maxU)) + v * (0.5 * (minV + maxV)) + w * minW);
        var radTotal = angleDeg * Math.PI / 180.0;
        var span = Math.Max(1e-6, endT - startT);

        return Map(sub, p =>
        {
            var d = p - o;
            var du = Vec3.Dot(d, u);
            var dv = Vec3.Dot(d, v);
            var dw = Vec3.Dot(d, w);
            var t = Math.Clamp((dw / length - startT) / span, 0, 1);
            var a = radTotal * t;
            var c = Math.Cos(a);
            var s = Math.Sin(a);
            return o + u * (du * c - dv * s) + v * (du * s + dv * c) + w * dw;
        });
    }

    /// <summary>Taper <paramref name="solid"/> along <paramref name="axisDir"/> from scale (1,1) at <paramref name="startT"/> to (<paramref name="scaleX"/>, <paramref name="scaleY"/>) at <paramref name="endT"/>.</summary>
    public static Solid Taper(Solid solid, Vec3 axisDir, double scaleX, double scaleY, Vec3? origin = null, double startT = 0, double endT = 1, double? maxEdge = null)
    {
        if ((Math.Abs(scaleX - 1) < 1e-5 && Math.Abs(scaleY - 1) < 1e-5) || solid.Vertices.Length == 0) return solid;
        scaleX = Math.Max(0.01, scaleX);
        scaleY = Math.Max(0.01, scaleY);
        var sub = Subdivide(solid, MaxEdgeFor(solid, 45, maxEdge));
        // Scale X goes along the world X (Y when the axis runs along X), scale Y square to it: the names the controls give.
        var w = axisDir.Normalized();
        var seed = Math.Abs(w.X) < 0.9 ? new Vec3(1, 0, 0) : new Vec3(0, 1, 0);
        var u = (seed - w * Vec3.Dot(seed, w)).Normalized();
        var v = Vec3.Cross(w, u).Normalized();

        double minW = double.PositiveInfinity, maxW = double.NegativeInfinity;
        double minU = double.PositiveInfinity, maxU = double.NegativeInfinity;
        double minV = double.PositiveInfinity, maxV = double.NegativeInfinity;
        foreach (var p in sub.Vertices)
        {
            var pw = Vec3.Dot(p, w); var pu = Vec3.Dot(p, u); var pv = Vec3.Dot(p, v);
            if (pw < minW) minW = pw; if (pw > maxW) maxW = pw;
            if (pu < minU) minU = pu; if (pu > maxU) maxU = pu;
            if (pv < minV) minV = pv; if (pv > maxV) maxV = pv;
        }
        var length = maxW - minW;
        if (length < 1e-6) return solid;

        var o = origin ?? (u * (0.5 * (minU + maxU)) + v * (0.5 * (minV + maxV)) + w * minW);
        var span = Math.Max(1e-6, endT - startT);

        return Map(sub, p =>
        {
            var d = p - o;
            var du = Vec3.Dot(d, u);
            var dv = Vec3.Dot(d, v);
            var dw = Vec3.Dot(d, w);
            var t = Math.Clamp((dw / length - startT) / span, 0, 1);
            var sx = 1.0 + (scaleX - 1.0) * t;
            var sy = 1.0 + (scaleY - 1.0) * t;
            return o + u * (du * sx) + v * (dv * sy) + w * dw;
        });
    }
}
