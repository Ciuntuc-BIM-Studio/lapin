namespace Lapin.Geometry;

/// <summary>Options for parametric carving / fluting along curves (<see cref="Carve"/>).</summary>
public sealed record CarveOptions(
    string Cutter = "vBit",          // "vBit" | "ballNose" | "flat" | "gouge"
    double ToolDiameter = 0.012,     // metres
    double VAngleDeg = 90.0,         // for vBit (included angle)
    double StartDepth = 0.001,       // metres
    double MidDepth = 0.008,         // metres
    double EndDepth = 0.001,         // metres
    double RampFraction = 0.2,       // 0..0.5 of curve length for smooth ramp-in / ramp-out
    Vec3? SurfaceNormal = null       // outward normal of the carved surface (default +Z)
);

/// <summary>
/// Parametric carving, fluting and V-carve cutter solid generator (docs/plan-parts-sculptural.md S4),
/// plus 2.5D CNC internal corner dogbone / T-bone relief helper.
/// </summary>
public static class Carve
{
    /// <summary>Evaluate smooth variable depth along normalized curve parameter t in [0..1].</summary>
    public static double DepthAt(double t, CarveOptions opts)
    {
        t = Math.Clamp(t, 0, 1);
        var ramp = Math.Clamp(opts.RampFraction, 0.001, 0.5);
        if (t < ramp)
        {
            var u = t / ramp;
            var s = 0.5 - 0.5 * Math.Cos(Math.PI * u); // smooth cosine ramp-in
            return opts.StartDepth + (opts.MidDepth - opts.StartDepth) * s;
        }
        if (t > 1 - ramp)
        {
            var u = (1 - t) / ramp;
            var s = 0.5 - 0.5 * Math.Cos(Math.PI * u); // smooth cosine ramp-out
            return opts.EndDepth + (opts.MidDepth - opts.EndDepth) * s;
        }
        return opts.MidDepth;
    }

    /// <summary>
    /// Build the 2D cutter cross-section in (across, depthAlongNormal) coordinates for a given cut depth <paramref name="depth"/>.
    /// Top of the cutter extends slightly above the surface (+clear) so Manifold boolean Cut is always clean (no coplanar artifacts).
    /// </summary>
    public static List<Vec2> CutterProfile(CarveOptions opts, double depth, double clear = 0.002)
    {
        depth = Math.Max(0.0002, depth);
        var r = Math.Max(0.0005, opts.ToolDiameter * 0.5);
        var kind = opts.Cutter.Trim().ToLowerInvariant();

        if (kind == "vbit")
        {
            var halfAngle = Math.Clamp(opts.VAngleDeg, 10, 170) * 0.5 * Math.PI / 180.0;
            var halfW = Math.Min(r, depth * Math.Tan(halfAngle));
            var topW = Math.Max(halfW, (depth + clear) * Math.Tan(halfAngle));
            return [new(-topW, clear), new(0, -depth), new(topW, clear)];
        }
        if (kind == "flat")
        {
            return [new(-r, clear), new(-r, -depth), new(r, -depth), new(r, clear)];
        }
        // ballNose or gouge: circular arc bottom
        var arcR = kind == "gouge" ? r * 1.5 : r;
        var segs = 10;
        var pts = new List<Vec2>(segs + 3) { new(-r, clear) };
        for (var i = 0; i <= segs; i++)
        {
            var x = -r + 2 * r * i / segs;
            var under = Math.Max(0, arcR * arcR - x * x);
            var sag = arcR - Math.Sqrt(under);
            var y = -depth + Math.Min(depth, sag);
            pts.Add(new Vec2(x, y));
        }
        pts.Add(new Vec2(r, clear));
        return pts;
    }

    /// <summary>
    /// Build a closed watertight cutter <see cref="Solid"/> swept along <paramref name="curve"/> with variable depth.
    /// Subtract this solid from a host body via Manifold to carve a flute/groove, or union it for a raised bead.
    /// </summary>
    public static Solid BuildCutterSolid(IReadOnlyList<Vec3> curve, CarveOptions? options = null, string tag = "carve")
    {
        var opts = options ?? new CarveOptions();
        var nSurf = (opts.SurfaceNormal is { Length: > 1e-9 } sn) ? sn.Normalized() : Vec3.UnitZ;

        var resampled = Braids.Resample(curve, Math.Max(0.002, opts.ToolDiameter * 0.5), closed: false);
        if (resampled.Count < 2)
            throw new InvalidOperationException("Carve path needs at least 2 distinct points.");

        var cum = new double[resampled.Count];
        for (var i = 1; i < resampled.Count; i++) cum[i] = cum[i - 1] + (resampled[i] - resampled[i - 1]).Length;
        var total = Math.Max(1e-9, cum[^1]);

        var sampleProfile = CutterProfile(opts, opts.MidDepth);
        var m = sampleProfile.Count;
        var verts = new List<Vec3>(resampled.Count * m);
        var faces = new List<FaceInput>(resampled.Count * m * 2 + 2);

        for (var i = 0; i < resampled.Count; i++)
        {
            Vec3 tan;
            if (i == 0) tan = (resampled[1] - resampled[0]).Normalized();
            else if (i == resampled.Count - 1) tan = (resampled[i] - resampled[i - 1]).Normalized();
            else
            {
                var d1 = (resampled[i] - resampled[i - 1]).Normalized();
                var d2 = (resampled[i + 1] - resampled[i]).Normalized();
                tan = (d1 + d2).Length > 1e-9 ? (d1 + d2).Normalized() : d1;
            }
            // Across vector lying on the surface plane
            var across = Vec3.Cross(nSurf, tan);
            across = across.Length > 1e-9 ? across.Normalized() : Vec3.Cross(new Vec3(1, 0, 0), tan).Normalized();
            var up = Vec3.Cross(tan, across).Normalized();

            var t = cum[i] / total;
            var prof = CutterProfile(opts, DepthAt(t, opts));
            for (var j = 0; j < m; j++)
                verts.Add(resampled[i] + across * prof[j].X + up * prof[j].Y);
        }

        for (var i = 0; i < resampled.Count - 1; i++)
        {
            var a0 = i * m;
            var b0 = (i + 1) * m;
            for (var j = 0; j < m; j++)
            {
                var jNext = (j + 1) % m;
                faces.Add(new FaceInput([a0 + j, b0 + jNext, b0 + j]));
                faces.Add(new FaceInput([a0 + j, a0 + jNext, b0 + jNext]));
            }
        }

        // End caps
        var startCap = new int[m];
        for (var j = 0; j < m; j++) startCap[j] = m - 1 - j;
        faces.Add(new FaceInput(startCap));

        var endOff = (resampled.Count - 1) * m;
        var endCap = new int[m];
        for (var j = 0; j < m; j++) endCap[j] = endOff + j;
        faces.Add(new FaceInput(endCap));

        return SolidBuilder.Make(verts, faces, tag, tol: 1e-7);
    }

    /// <summary>
    /// Insert CNC 2.5D dogbone or T-bone corner reliefs at concave (reflex) corners of a closed 2D CCW loop
    /// so a round router bit of radius <paramref name="toolRadius"/> can clear square mating parts.
    /// </summary>
    public static List<Vec2> AddDogbones(IReadOnlyList<Vec2> ccwLoop, double toolRadius, string style = "dogbone")
    {
        if (ccwLoop.Count < 3 || toolRadius <= 1e-6) return [.. ccwLoop];
        // Ensure CCW orientation
        var loop = Polygon2.SignedArea(ccwLoop) < 0 ? ccwLoop.Reverse().ToList() : ccwLoop.ToList();
        var n = loop.Count;
        var outPts = new List<Vec2>(n * 4);
        var isTBone = style.Equals("tbone", StringComparison.OrdinalIgnoreCase);

        for (var i = 0; i < n; i++)
        {
            var prev = loop[(i + n - 1) % n];
            var cur = loop[i];
            var next = loop[(i + 1) % n];
            var e1 = cur - prev;
            var e2 = next - cur;
            var l1 = e1.Length;
            var l2 = e2.Length;
            if (l1 < 1e-7 || l2 < 1e-7) { outPts.Add(cur); continue; }

            var d1 = e1 * (1.0 / l1);
            var d2 = e2 * (1.0 / l2);
            // Cross product < 0 on a CCW loop means a concave (internal) corner
            var cross = d1.X * d2.Y - d1.Y * d2.X;
            if (cross >= -1e-4)
            {
                outPts.Add(cur);
                continue;
            }

            // Direction into the material at the concave corner
            Vec2 dir;
            if (isTBone)
            {
                // Extend along the longer edge's direction
                dir = l1 >= l2 ? d1 : -d2;
            }
            else
            {
                // Bisector pointing out of the pocket into the corner
                var bis = (d1 - d2);
                dir = bis.Length > 1e-9 ? bis * (1.0 / bis.Length) : d1;
            }

            var centre = cur + dir * toolRadius;
            var perp = new Vec2(-dir.Y, dir.X);
            // Small semicircular relief arc around centre (radius = toolRadius)
            const int arcSegs = 6;
            for (var s = 0; s <= arcSegs; s++)
            {
                var a = -Math.PI * 0.5 + Math.PI * s / arcSegs;
                var pt = centre + dir * (toolRadius * Math.Cos(a)) + perp * (toolRadius * Math.Sin(a));
                outPts.Add(pt);
            }
        }
        return outPts;
    }
}
