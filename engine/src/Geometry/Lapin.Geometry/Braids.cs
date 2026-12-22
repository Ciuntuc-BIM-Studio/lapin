namespace Lapin.Geometry;

/// <summary>Options for multi-strand braids, ropes and basket weaves (<see cref="Braids"/>).</summary>
public sealed record BraidOptions(
    string Pattern = "rope",           // "rope" | "flatBraid" | "weave"
    int Strands = 3,                   // 2..12
    double Pitch = 0.12,               // metres per full cycle
    double Amplitude = 0.015,          // lateral/radial offset in metres
    string Profile = "circle",         // "circle" | "ellipse" | "rect"
    double ProfileWidth = 0.012,       // metres
    double ProfileHeight = 0.012,      // metres
    string Hand = "Z",                 // "Z" (+1) | "S" (-1)
    IReadOnlyList<Vec2>? CustomProfile = null,
    bool ClosedPath = false,
    int Sides = 0                      // a round tube's sides; 0: the one rule for curves (Chords) decides
);

/// <summary>
/// Parametric multi-strand braids, twisted ropes, and tubular weaves along any 3D guide curve
/// (docs/plan-parts-sculptural.md S3). Uses Bishop (rotation-minimizing) frames so curves never twist/flip,
/// and produces closed watertight <see cref="Solid"/> tubes ready for Manifold booleans and CNC export.
/// </summary>
public static class Braids
{
    public readonly record struct Frame(Vec3 Point, Vec3 Tangent, Vec3 Normal, Vec3 Binormal, double ArcLength);

    /// <summary>Compute rotation-minimizing (Bishop) frames along a 3D polyline.</summary>
    public static List<Frame> BishopFrames(IReadOnlyList<Vec3> path, bool closed = false)
    {
        var pts = new List<Vec3>(path.Count + (closed ? 1 : 0));
        foreach (var p in path)
            if (pts.Count == 0 || (p - pts[^1]).Length > 1e-9) pts.Add(p);
        if (closed && pts.Count > 2 && (pts[0] - pts[^1]).Length > 1e-9)
            pts.Add(pts[0]);

        var frames = new List<Frame>(pts.Count);
        if (pts.Count < 2) return frames;

        var t0 = (pts[1] - pts[0]).Normalized();
        var refAxis = Math.Abs(t0.Z) < 0.9 ? Vec3.UnitZ : new Vec3(1, 0, 0);
        var n0 = Vec3.Cross(refAxis, t0).Normalized();
        var b0 = Vec3.Cross(t0, n0).Normalized();
        frames.Add(new Frame(pts[0], t0, n0, b0, 0));

        double s = 0;
        var prevT = t0;
        var prevN = n0;
        for (var i = 1; i < pts.Count; i++)
        {
            s += (pts[i] - pts[i - 1]).Length;
            Vec3 ti;
            if (i < pts.Count - 1)
            {
                var d1 = (pts[i] - pts[i - 1]).Normalized();
                var d2 = (pts[i + 1] - pts[i]).Normalized();
                var sum = d1 + d2;
                ti = sum.Length > 1e-9 ? sum.Normalized() : d1;
            }
            else
            {
                ti = (pts[i] - pts[i - 1]).Normalized();
            }

            // Double-reflection / parallel transport of prevN from prevT to ti
            var axis = Vec3.Cross(prevT, ti);
            var sinA = axis.Length;
            Vec3 ni;
            if (sinA > 1e-9)
            {
                var k = axis * (1.0 / sinA);
                var cosA = Math.Clamp(Vec3.Dot(prevT, ti), -1, 1);
                // Rodrigues rotation
                ni = prevN * cosA + Vec3.Cross(k, prevN) * sinA + k * (Vec3.Dot(k, prevN) * (1 - cosA));
                ni = (ni - ti * Vec3.Dot(ni, ti)).Normalized();
            }
            else
            {
                ni = (prevN - ti * Vec3.Dot(prevN, ti)).Normalized();
            }
            var bi = Vec3.Cross(ti, ni).Normalized();
            frames.Add(new Frame(pts[i], ti, ni, bi, s));
            prevT = ti;
            prevN = ni;
        }
        return frames;
    }

    /// <summary>Resample a 3D polyline uniformly by arc length so helical/braid waves are smooth: <paramref name="stepLength"/>
    /// apart, in 8 to <paramref name="maxCount"/> steps (a flow's and a carve's keep 2,000; a braid's grows with its path,
    /// <see cref="RingCap"/>).</summary>
    public static List<Vec3> Resample(IReadOnlyList<Vec3> path, double stepLength, bool closed = false, int maxCount = BaseRings)
    {
        var pts = new List<Vec3>(path.Count + (closed ? 1 : 0));
        foreach (var p in path)
            if (pts.Count == 0 || (p - pts[^1]).Length > 1e-9) pts.Add(p);
        if (closed && pts.Count > 2 && (pts[0] - pts[^1]).Length > 1e-9) pts.Add(pts[0]);
        if (pts.Count < 2) return pts;

        var cum = new double[pts.Count];
        for (var i = 1; i < pts.Count; i++) cum[i] = cum[i - 1] + (pts[i] - pts[i - 1]).Length;
        var total = cum[^1];
        if (total < 1e-9) return pts;

        var count = Math.Clamp((int)Math.Ceiling(total / Math.Max(1e-4, stepLength)), 8, Math.Max(8, maxCount));
        var res = new List<Vec3>(count + 1);
        var seg = 0;
        for (var i = 0; i <= count; i++)
        {
            var d = total * i / count;
            while (seg < pts.Count - 2 && cum[seg + 1] < d) seg++;
            var segLen = cum[seg + 1] - cum[seg];
            var t = segLen > 1e-12 ? Math.Clamp((d - cum[seg]) / segLen, 0, 1) : 0;
            res.Add(pts[seg] * (1 - t) + pts[seg + 1] * t);
        }
        return res;
    }

    /// <summary>The most sides a braid's round tube may be given (<see cref="BraidOptions.Sides"/>).</summary>
    public const int MaxSides = 96;

    /// <summary>The rings a braid aims for along each pitch, so its waves are smooth.</summary>
    public const int RingsPerPitch = 16;

    /// <summary>The rings a strand may always have, however many strands and sides: the cap every path had before decision 4297,
    /// so a braid that needed no more builds the same body, vertex for vertex.</summary>
    public const int BaseRings = 2000;

    /// <summary>The most rings one strand may have: 1,250 pitches at 16 a pitch (375 m of the church belt's 0.3 m pitch).</summary>
    public const int MaxRings = 20_000;

    /// <summary>The most ring corners a braid may have, all its strands together (rings × sides × strands): about 1.2 million
    /// triangles before the strands' union, four times the church belt at 2,000 rings and twice it at 16 a pitch. Fewer sides
    /// (<see cref="BraidOptions.Sides"/>) give a longer braid its full rings.</summary>
    public const int MaxCorners = 600_000;

    /// <summary>The most rings a strand of <paramref name="strands"/> tubes of <paramref name="sides"/> sides may have
    /// (decision 4297): the path's 16 a pitch while the corners stay under <see cref="MaxCorners"/>, never fewer than
    /// <see cref="BaseRings"/> nor more than <see cref="MaxRings"/>.</summary>
    public static int RingCap(int strands, int sides) =>
        Math.Clamp(MaxCorners / Math.Max(1, strands * Math.Max(1, sides)), BaseRings, MaxRings);

    /// <summary>A braid's rings along <paramref name="guidePath"/>: those it needs for 16 a pitch, those it gets, and its cap
    /// (<see cref="RingCap"/>); <c>Capped</c> when the path is longer than the cap allows.</summary>
    public static (int Needed, int Used, int Cap, bool Capped) Rings(IReadOnlyList<Vec3> guidePath, BraidOptions? options = null)
    {
        var opts = options ?? new BraidOptions();
        var (n, pitch) = (StrandCount(opts), Math.Max(0.005, opts.Pitch));
        var cap = RingCap(n, ProfileRing(opts).Count);
        var pts = new List<Vec3>(guidePath.Count + 1);
        foreach (var p in guidePath) if (pts.Count == 0 || (p - pts[^1]).Length > 1e-9) pts.Add(p);
        if (opts.ClosedPath && pts.Count > 2 && (pts[0] - pts[^1]).Length > 1e-9) pts.Add(pts[0]);
        double total = 0;
        for (var i = 1; i < pts.Count; i++) total += (pts[i] - pts[i - 1]).Length;
        var needed = Math.Max(8, (int)Math.Ceiling(total / Math.Max(1e-4, pitch / RingsPerPitch)));
        return (needed, Math.Min(needed, cap), cap, needed > cap);
    }

    static int StrandCount(BraidOptions opts)
    {
        var n = Math.Clamp(opts.Strands, 2, 12);
        // A weave pairs S and Z strands, so it needs an even count: an odd one would leave crossings without an over/under.
        if (opts.Pattern.Trim().Equals("weave", StringComparison.OrdinalIgnoreCase) && n % 2 == 1) n++;
        return n;
    }

    /// <summary>Build a 2D section ring for a strand.</summary>
    public static List<Vec2> ProfileRing(BraidOptions opts)
    {
        if (opts.CustomProfile is { Count: >= 3 } custom) return [.. custom];
        var rx = Math.Max(0.0005, opts.ProfileWidth * 0.5);
        var ry = Math.Max(0.0005, opts.ProfileHeight * 0.5);
        if (opts.Profile.Equals("rect", StringComparison.OrdinalIgnoreCase))
        {
            return [new(-rx, -ry), new(rx, -ry), new(rx, ry), new(-rx, ry)];
        }
        // The one rule for every curve (Chords): an ellipse takes the step its major circle would. A count of the braid's own
        // (Sides) is the element's choice, as a pipe's segment count is: a long rope lighter, or a short cord rounder.
        var ellipse = opts.Profile.Equals("ellipse", StringComparison.OrdinalIgnoreCase);
        var sides = opts.Sides >= 3 ? Math.Min(opts.Sides, MaxSides) : ellipse ? Chords.Ellipse(rx, ry, 2 * Math.PI, 3) : Chords.Circle(rx);
        var ring = new List<Vec2>(sides);
        for (var i = 0; i < sides; i++)
        {
            var a = 2 * Math.PI * i / sides;
            ring.Add(new Vec2(rx * Math.Cos(a), (ellipse ? ry : rx) * Math.Sin(a)));
        }
        return ring;
    }

    /// <summary>Build one closed watertight tube along a 3D strand path.</summary>
    public static Solid SweepTube(IReadOnlyList<Vec3> strandPath, IReadOnlyList<Vec2> profile, bool closed = false, string tag = "braid")
    {
        var frames = BishopFrames(strandPath, closed);
        if (frames.Count < 2 || profile.Count < 3)
            throw new InvalidOperationException("Braid strand needs at least 2 path points and 3 profile vertices.");

        var ringCount = closed ? frames.Count - 1 : frames.Count;
        var m = profile.Count;
        var verts = new List<Vec3>(ringCount * m);
        var faces = new List<FaceInput>(ringCount * m * 2 + 2);

        for (var i = 0; i < ringCount; i++)
        {
            var f = frames[i];
            for (var j = 0; j < m; j++)
                verts.Add(f.Point + f.Normal * profile[j].X + f.Binormal * profile[j].Y);
        }

        var segs = closed ? ringCount : ringCount - 1;
        for (var i = 0; i < segs; i++)
        {
            var iNext = (i + 1) % ringCount;
            var a0 = i * m;
            var b0 = iNext * m;
            for (var j = 0; j < m; j++)
            {
                var jNext = (j + 1) % m;
                faces.Add(new FaceInput([a0 + j, b0 + jNext, b0 + j]));
                faces.Add(new FaceInput([a0 + j, a0 + jNext, b0 + jNext]));
            }
        }

        if (!closed)
        {
            // Start cap (pointing -Tangent)
            var startCap = new int[m];
            for (var j = 0; j < m; j++) startCap[j] = m - 1 - j;
            faces.Add(new FaceInput(startCap));
            // End cap (pointing +Tangent)
            var endOff = (ringCount - 1) * m;
            var endCap = new int[m];
            for (var j = 0; j < m; j++) endCap[j] = endOff + j;
            faces.Add(new FaceInput(endCap));
        }

        return SolidBuilder.Make(verts, faces, tag, tol: 1e-7);
    }

    /// <summary>Generate all strand solids for a rope, flat braid, or basket weave along <paramref name="guidePath"/>.</summary>
    public static List<Solid> Build(IReadOnlyList<Vec3> guidePath, BraidOptions? options = null)
    {
        var opts = options ?? new BraidOptions();
        var n = StrandCount(opts);
        var pattern = opts.Pattern.Trim().ToLowerInvariant();
        var pitch = Math.Max(0.005, opts.Pitch);
        var amp = Math.Max(0.001, opts.Amplitude);
        var hand = opts.Hand.Equals("S", StringComparison.OrdinalIgnoreCase) ? -1.0 : 1.0;

        // Sample guide path finely enough for smooth waves (16 rings a pitch), up to a cap that grows with the path while the
        // braid's corners stay bounded (decision 4297).
        var profile = ProfileRing(opts);
        var resampled = Resample(guidePath, pitch / RingsPerPitch, opts.ClosedPath, RingCap(n, profile.Count));
        var frames = BishopFrames(resampled, opts.ClosedPath);
        if (frames.Count < 2) return [];

        var result = new List<Solid>(n);
        // Weave: the S and Z families get opposite radial waves, half a profile apart and more, so at every crossing one
        // strand passes over the other (alternating along each strand) instead of the two tubes running into each other.
        var clearance = 0.55 * Math.Max(Math.Max(0.0005, opts.ProfileWidth), Math.Max(0.0005, opts.ProfileHeight));
        if (opts.CustomProfile is { Count: >= 3 } cp)
            clearance = 0.55 * 2 * cp.Max(q => Math.Max(Math.Abs(q.X), Math.Abs(q.Y)));
        var weaveR = Math.Max(amp, 1.6 * clearance);

        for (var k = 0; k < n; k++)
        {
            var strandPts = new List<Vec3>(frames.Count);
            var phase = 2 * Math.PI * k / n;
            foreach (var f in frames)
            {
                var theta = hand * 2 * Math.PI * f.ArcLength / pitch + phase;
                Vec3 offset;
                if (pattern == "flatbraid")
                {
                    // Classic N-strand flat braid: lateral sine wave + over/under binormal wave at 2x frequency (or harmonic)
                    var u = amp * Math.Sin(theta);
                    var v = (amp * 0.45) * Math.Sin(2 * theta);
                    offset = f.Normal * u + f.Binormal * v;
                }
                else if (pattern == "weave")
                {
                    // Tubular basket weave: alternating S/Z helices with radial over/under modulation
                    var family = (k % 2 == 0) ? 1.0 : -1.0;
                    var t = 2 * Math.PI * f.ArcLength / pitch;
                    var ang = family * hand * t + phase;
                    // Opposite strands cross where t = π·m/n, m odd; sin(n·t/2) is ±1 there, alternating with m.
                    var r = weaveR + family * clearance * Math.Sin(0.5 * n * t);
                    offset = f.Normal * (r * Math.Cos(ang)) + f.Binormal * (r * Math.Sin(ang));
                }
                else
                {
                    // Twisted rope: helical strands around guide curve
                    offset = f.Normal * (amp * Math.Cos(theta)) + f.Binormal * (amp * Math.Sin(theta));
                }
                strandPts.Add(f.Point + offset);
            }
            result.Add(SweepTube(strandPts, profile, opts.ClosedPath, $"braid_{k + 1}"));
        }

        return result;
    }
}
