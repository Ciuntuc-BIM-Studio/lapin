namespace Lapin.Geometry;

/// <summary>
/// Flow Along Curve and Flow Along Surface (docs/plan-parts-sculptural.md S6):
/// wraps any flat/straight sculptural solid (a braid tile, a carved rosette, a bas-relief)
/// onto a 3D guide curve or a B-spline / SubD surface while keeping the mesh watertight.
/// </summary>
public static class GeometryFlow
{
    /// <summary>
    /// Map <paramref name="source"/> from a reference line [<paramref name="baseStart"/>, <paramref name="baseEnd"/>]
    /// onto <paramref name="targetCurve"/> using Bishop frames. When <paramref name="repeat"/> &gt; 1, tiles the solid along the curve.
    /// </summary>
    public static List<Solid> AlongCurve(Solid source, Vec3 baseStart, Vec3 baseEnd, IReadOnlyList<Vec3> targetCurve, bool stretch = true, int repeat = 1)
    {
        var baseVec = baseEnd - baseStart;
        var baseLen = baseVec.Length;
        if (baseLen < 1e-6 || targetCurve.Count < 2) return [source];

        var w0 = baseVec * (1.0 / baseLen);
        var refUp = Math.Abs(w0.Z) < 0.9 ? Vec3.UnitZ : new Vec3(1, 0, 0);
        var u0 = Vec3.Cross(refUp, w0).Normalized();
        var v0 = Vec3.Cross(w0, u0).Normalized();

        var resampled = Braids.Resample(targetCurve, Math.Max(0.005, baseLen / 24.0), closed: false);
        var frames = Braids.BishopFrames(resampled, closed: false);
        if (frames.Count < 2) return [source];
        var totalLen = Math.Max(1e-6, frames[^1].ArcLength);

        var sub = Deform.Subdivide(source, Math.Max(Chords.Tolerance * 4, baseLen / 16.0));
        var tris = Measure.Triangles(sub).ToList();
        var reps = Math.Clamp(repeat, 1, 64);
        var result = new List<Solid>(reps);

        Braids.Frame SampleAt(double s)
        {
            s = Math.Clamp(s, 0, totalLen);
            var lo = 0; var hi = frames.Count - 1;
            while (lo + 1 < hi)
            {
                var mid = (lo + hi) >> 1;
                if (frames[mid].ArcLength <= s) lo = mid; else hi = mid;
            }
            var a = frames[lo]; var b = frames[hi];
            var span = b.ArcLength - a.ArcLength;
            var t = span > 1e-12 ? Math.Clamp((s - a.ArcLength) / span, 0, 1) : 0;
            var pt = a.Point * (1 - t) + b.Point * t;
            var tan = (a.Tangent * (1 - t) + b.Tangent * t).Normalized();
            var n = (a.Normal * (1 - t) + b.Normal * t);
            n = (n - tan * Vec3.Dot(n, tan)).Normalized();
            var bin = Vec3.Cross(tan, n).Normalized();
            return new Braids.Frame(pt, tan, n, bin, s);
        }

        for (var r = 0; r < reps; r++)
        {
            var verts = new Vec3[sub.Vertices.Length];
            for (var i = 0; i < sub.Vertices.Length; i++)
            {
                var d = sub.Vertices[i] - baseStart;
                var du = Vec3.Dot(d, u0);
                var dv = Vec3.Dot(d, v0);
                var dw = Vec3.Dot(d, w0);
                var s = stretch
                    ? ((r + dw / baseLen) / reps) * totalLen
                    : r * baseLen + dw;
                var f = SampleAt(s);
                verts[i] = f.Point + f.Normal * du + f.Binormal * dv;
            }
            result.Add(SolidBuilder.Make(verts, tris.Select(t => new FaceInput([t.A, t.B, t.C])), source.Tag, tol: 1e-7));
        }
        return result;
    }

    /// <summary>
    /// Map <paramref name="source"/> from a planar reference rectangle (<paramref name="rectOrigin"/>, <paramref name="rectU"/>, <paramref name="rectV"/>)
    /// onto a parametric surface evaluator <paramref name="evalSurface"/>(u, v) -> (Point, Normal), for u, v in [0..1].
    /// </summary>
    public static List<Solid> AlongSurface(
        Solid source,
        Vec3 rectOrigin,
        Vec3 rectU,
        Vec3 rectV,
        Func<double, double, (Vec3 Point, Vec3 Normal)> evalSurface,
        int uRepeat = 1,
        int vRepeat = 1,
        double heightScale = 1.0)
    {
        var lenU = rectU.Length;
        var lenV = rectV.Length;
        if (lenU < 1e-6 || lenV < 1e-6) return [source];

        var uDir = rectU * (1.0 / lenU);
        var vDir = rectV * (1.0 / lenV);
        var nDir = Vec3.Cross(uDir, vDir).Normalized();

        var sub = Deform.Subdivide(source, Math.Max(Chords.Tolerance * 4, Math.Min(lenU, lenV) / 12.0));
        var tris = Measure.Triangles(sub).ToList();
        var ru = Math.Clamp(uRepeat, 1, 16);
        var rv = Math.Clamp(vRepeat, 1, 16);
        var result = new List<Solid>(ru * rv);

        for (var iu = 0; iu < ru; iu++)
        for (var iv = 0; iv < rv; iv++)
        {
            var verts = new Vec3[sub.Vertices.Length];
            for (var i = 0; i < sub.Vertices.Length; i++)
            {
                var d = sub.Vertices[i] - rectOrigin;
                var localU = Vec3.Dot(d, uDir) / lenU;
                var localV = Vec3.Dot(d, vDir) / lenV;
                var localH = Vec3.Dot(d, nDir) * heightScale;
                var u = Math.Clamp((iu + localU) / ru, 0, 1);
                var v = Math.Clamp((iv + localV) / rv, 0, 1);
                var (pt, norm) = evalSurface(u, v);
                verts[i] = pt + norm * localH;
            }
            result.Add(SolidBuilder.Make(verts, tris.Select(t => new FaceInput([t.A, t.B, t.C])), source.Tag, tol: 1e-7));
        }
        return result;
    }

    /// <summary>Convenience overload wrapping a <see cref="BSplineSurface"/> directly.</summary>
    public static List<Solid> AlongSurface(
        Solid source,
        Vec3 rectOrigin,
        Vec3 rectU,
        Vec3 rectV,
        BSplineSurface surface,
        int uRepeat = 1,
        int vRepeat = 1,
        double heightScale = 1.0)
    {
        var (u0, u1) = surface.DomainU;
        var (v0, v1) = surface.DomainV;
        return AlongSurface(source, rectOrigin, rectU, rectV, (u, v) =>
        {
            var su = u0 + (u1 - u0) * u;
            var sv = v0 + (v1 - v0) * v;
            var pt = surface.At(su, sv);
            var n = surface.Normal(su, sv);
            return (pt, n.Length > 1e-9 ? n.Normalized() : Vec3.UnitZ);
        }, uRepeat, vRepeat, heightScale);
    }
}
