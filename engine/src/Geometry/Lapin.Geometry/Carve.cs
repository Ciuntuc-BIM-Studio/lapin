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
            // The V runs at its angle until the bit's radius, then straight up: never wider than the tool. Five points at every
            // depth, so a sweep whose depth varies joins corresponding corners; a shallow cut puts the shoulder above the surface.
            var tan = Math.Tan(Math.Clamp(opts.VAngleDeg, 10, 170) * 0.5 * Math.PI / 180.0);
            var w = Math.Min(r, (depth + 0.5 * clear) * tan);
            var shoulder = -depth + w / tan;
            return [new(-w, clear), new(-w, shoulder), new(0, -depth), new(w, shoulder), new(w, clear)];
        }
        if (kind == "flat")
        {
            return [new(-r, clear), new(-r, -depth), new(r, -depth), new(r, clear)];
        }
        // ballNose or gouge: circular arc bottom, sampled by the one rule for every curve (Chords) over the arc's own angle.
        var arcR = kind == "gouge" ? r * 1.5 : r;
        var half = Math.Asin(Math.Clamp(r / arcR, 0, 1));
        var segs = Chords.Count(arcR, 2 * half, 2);
        var pts = new List<Vec2>(segs + 3) { new(-r, clear) };
        for (var i = 0; i <= segs; i++)
        {
            var phi = -half + 2 * half * i / segs;
            var x = i == 0 ? -r : i == segs ? r : arcR * Math.Sin(phi);
            var sag = arcR * (1 - Math.Cos(phi));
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

        Vec3? prevAcross = null;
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
            if (across.Length > 1e-6) across = across.Normalized();
            else
            {
                // The path runs along the surface normal here: keep the previous station's across (projected), else take
                // the world axis least aligned with the tangent, so the section never collapses.
                var seed = prevAcross is { } pa && (pa - tan * Vec3.Dot(pa, tan)).Length > 1e-6 ? pa : LeastAligned(tan);
                across = (seed - tan * Vec3.Dot(seed, tan)).Normalized();
            }
            prevAcross = across;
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

    static Vec3 LeastAligned(Vec3 t)
    {
        var ax = Math.Abs(t.X); var ay = Math.Abs(t.Y); var az = Math.Abs(t.Z);
        return ax <= ay && ax <= az ? new Vec3(1, 0, 0) : ay <= az ? new Vec3(0, 1, 0) : Vec3.UnitZ;
    }

    /// <summary>
    /// Insert CNC 2.5D dogbone or T-bone corner reliefs at the corners of a closed 2D loop where the material turns away from a
    /// round router bit of radius <paramref name="toolRadius"/>, so square mating parts fit. <paramref name="materialInside"/>:
    /// true for a part's outline (material inside the loop), false for a cutout ring (material outside it). The relief is the
    /// tool's circle through the corner, spliced where it meets the incoming and outgoing edges, so no connector crosses the
    /// outline; a corner whose edges are too short for it stays as it is, and the loop is returned unchanged if the result
    /// would cross itself. The loop keeps its orientation.
    /// </summary>
    public static List<Vec2> AddDogbones(IReadOnlyList<Vec2> loop, double toolRadius, string style = "dogbone", bool materialInside = true)
    {
        if (loop.Count < 3 || toolRadius <= 1e-6) return [.. loop];
        // Walk with the material on the left: an outline counter-clockwise, a cutout clockwise.
        var ccw = Polygon2.SignedArea(loop) > 0;
        var flip = ccw != materialInside;
        var pts = flip ? loop.Reverse().ToList() : loop.ToList();
        var n = pts.Count;
        var isTBone = style.Equals("tbone", StringComparison.OrdinalIgnoreCase);
        var r = toolRadius;
        var outPts = new List<Vec2>(n * 6);

        for (var i = 0; i < n; i++)
        {
            var prev = pts[(i + n - 1) % n];
            var cur = pts[i];
            var next = pts[(i + 1) % n];
            var e1 = cur - prev; var e2 = next - cur;
            var l1 = e1.Length; var l2 = e2.Length;
            if (l1 < 1e-7 || l2 < 1e-7) { outPts.Add(cur); continue; }
            var d1 = e1 * (1.0 / l1); var d2 = e2 * (1.0 / l2);
            // A right turn with the material on the left: the corner the bit cannot reach.
            var cross = d1.X * d2.Y - d1.Y * d2.X;
            if (cross >= -1e-4) { outPts.Add(cur); continue; }

            // The relief circle passes through the corner; its centre sits where the bit is (outside the material).
            Vec2 centre; double tIn, tOut;
            var cosT = Math.Clamp(Vec2.Dot(d1, d2), -1, 1);
            if (isTBone)
            {
                // The bit slides along the longer edge's line until it reaches the corner.
                if (l1 >= l2) { centre = cur - d1 * r; tIn = 2 * r; tOut = Math.Max(0, -2 * r * cosT); }
                else { centre = cur + d2 * r; tOut = 2 * r; tIn = Math.Max(0, -2 * r * cosT); }
            }
            else
            {
                var bis = d1 - d2;
                var dir = bis.Length > 1e-9 ? bis * (1.0 / bis.Length) : new Vec2(-d1.Y, d1.X);
                centre = cur - dir * r;
                tIn = 2 * r * Vec2.Dot(dir, d1);
                tOut = -2 * r * Vec2.Dot(dir, d2);
            }
            // Each edge lends at most half of itself, so neighbouring reliefs never overlap.
            if (tIn > 0.5 * l1 - 1e-7 || tOut > 0.5 * l2 - 1e-7) { outPts.Add(cur); continue; }
            var entry = cur - d1 * tIn;
            var exit = cur + d2 * tOut;
            // Around the centre clockwise from the entry to the exit, through the material (the corner side).
            var aIn = Math.Atan2(entry.Y - centre.Y, entry.X - centre.X);
            var aOut = Math.Atan2(exit.Y - centre.Y, exit.X - centre.X);
            var sweep = aIn - aOut;
            while (sweep <= 1e-9) sweep += 2 * Math.PI;
            while (sweep > 2 * Math.PI) sweep -= 2 * Math.PI;
            var segs = Chords.Count(r, sweep, 2);
            for (var k = 0; k <= segs; k++)
            {
                var a = aIn - sweep * k / segs;
                var pt = k == 0 ? entry : k == segs ? exit : centre + new Vec2(r * Math.Cos(a), r * Math.Sin(a));
                if (outPts.Count == 0 || (pt - outPts[^1]).Length > 1e-9) outPts.Add(pt);
            }
        }
        if (outPts.Count > 1 && (outPts[0] - outPts[^1]).Length <= 1e-9) outPts.RemoveAt(outPts.Count - 1);
        if (!Simple(outPts)) return [.. loop];
        if (flip) outPts.Reverse();
        return outPts;
    }

    /// <summary>Whether a closed ring crosses itself nowhere (edges that are not neighbours do not touch).</summary>
    internal static bool Simple(IReadOnlyList<Vec2> p)
    {
        var n = p.Count;
        if (n < 3) return false;
        static double Orient(Vec2 a, Vec2 b, Vec2 c) => (b.X - a.X) * (c.Y - a.Y) - (b.Y - a.Y) * (c.X - a.X);
        static bool On(Vec2 a, Vec2 b, Vec2 c) =>
            Math.Min(a.X, b.X) - 1e-12 <= c.X && c.X <= Math.Max(a.X, b.X) + 1e-12 && Math.Min(a.Y, b.Y) - 1e-12 <= c.Y && c.Y <= Math.Max(a.Y, b.Y) + 1e-12;
        static bool Touch(Vec2 a, Vec2 b, Vec2 c, Vec2 d)
        {
            double o1 = Orient(a, b, c), o2 = Orient(a, b, d), o3 = Orient(c, d, a), o4 = Orient(c, d, b);
            const double e = 1e-14;
            if (((o1 > e && o2 < -e) || (o1 < -e && o2 > e)) && ((o3 > e && o4 < -e) || (o3 < -e && o4 > e))) return true;
            return (Math.Abs(o1) <= e && On(a, b, c)) || (Math.Abs(o2) <= e && On(a, b, d)) || (Math.Abs(o3) <= e && On(c, d, a)) || (Math.Abs(o4) <= e && On(c, d, b));
        }
        for (var i = 0; i < n; i++)
            for (var j = i + 2; j < n; j++)
                if (!(i == 0 && j == n - 1) && Touch(p[i], p[(i + 1) % n], p[j], p[(j + 1) % n])) return false;
        return true;
    }
}
