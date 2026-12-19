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
    /// Throws <see cref="InvalidOperationException"/> when the base line has no length, the guide has fewer than two distinct
    /// points, or unstretched copies are longer together than the guide (they would pile up at its end).
    /// </summary>
    public static List<Solid> AlongCurve(Solid source, Vec3 baseStart, Vec3 baseEnd, IReadOnlyList<Vec3> targetCurve, bool stretch = true, int repeat = 1)
    {
        var baseVec = baseEnd - baseStart;
        var baseLen = baseVec.Length;
        if (baseLen < 1e-6) throw new InvalidOperationException("the flow's base line has no length (its start and end are the same point).");

        var w0 = baseVec * (1.0 / baseLen);
        var refUp = Math.Abs(w0.Z) < 0.9 ? Vec3.UnitZ : new Vec3(1, 0, 0);
        var u0 = Vec3.Cross(refUp, w0).Normalized();
        var v0 = Vec3.Cross(w0, u0).Normalized();

        var resampled = Braids.Resample(targetCurve, Math.Max(0.005, baseLen / 24.0), closed: false);
        var frames = Braids.BishopFrames(resampled, closed: false);
        if (frames.Count < 2 || frames[^1].ArcLength < 1e-6) throw new InvalidOperationException("the flow's guide curve needs at least two distinct points.");
        var totalLen = frames[^1].ArcLength;
        var reps0 = Math.Clamp(repeat, 1, 64);
        if (!stretch && reps0 * baseLen > totalLen * (1 + 1e-6) + 1e-6)
            throw new InvalidOperationException($"{reps0} unstretched copies of {baseLen:0.###} m do not fit along the {totalLen:0.###} m guide: fewer copies, or stretch them.");

        var sub = Deform.Subdivide(source, Math.Max(Chords.Tolerance * 4, baseLen / 16.0));
        var tris = Measure.Triangles(sub).ToList();
        var reps = reps0;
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
            // Blended frames can cancel where the guide reverses: fall back to the nearer station's own frame.
            var tan = a.Tangent * (1 - t) + b.Tangent * t;
            var near = t < 0.5 ? a : b;
            tan = tan.Length > 1e-9 ? tan.Normalized() : near.Tangent;
            var n = (a.Normal * (1 - t) + b.Normal * t);
            n -= tan * Vec3.Dot(n, tan);
            if (n.Length < 1e-9) { n = near.Normal - tan * Vec3.Dot(near.Normal, tan); }
            if (n.Length < 1e-9) n = Vec3.Cross(tan, Math.Abs(tan.Z) < 0.9 ? Vec3.UnitZ : new Vec3(1, 0, 0));
            n = n.Normalized();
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
    /// Throws <see cref="InvalidOperationException"/> for a degenerate rectangle or a height scale of nothing (the solid would be flat).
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
        if (lenU < 1e-6 || lenV < 1e-6) throw new InvalidOperationException("the flow's reference rectangle has no area.");
        if (!(Math.Abs(heightScale) > 1e-9) || !double.IsFinite(heightScale))
            throw new InvalidOperationException("a height scale of nothing would flatten the solid: use a number other than 0.");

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
