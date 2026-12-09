using Lapin.Geometry;

namespace Lapin.Scan;

/// <summary>
/// How far a scan stands from an element (docs/plan-scan-to-bim.md, S0): each point's distance to the element's exact surface
/// (<see cref="ScanSurface"/>), the points within the search radius kept; their mean, median, 95th percentile and largest
/// distance, the share within the tolerance; and the <b>coverage</b>, the share of the surface's area the scan supports: the
/// surface sampled on a grid of <see cref="Spacing"/>, a sample supported when a point lies within the tolerance of it (the
/// points near the surface filed in a grid of cells as large as the tolerance, so each sample looks at 27 cells). Only what a
/// scanner can reach counts (decision 1695): the samples another element hides (<see cref="ScanFaces.Hidden"/>: a wall's end
/// against another wall, its bottom on a floor) are left out, and the coverage is given for each main face too
/// (<see cref="ScanFaces"/>). Pure, no model: the module gathers the points and the elements round.
/// </summary>
public static class ScanDeviation
{
    /// <summary>The coverage's sampling of the surface (m).</summary>
    public const double Spacing = 0.05;
    /// <summary>The most samples a surface gets: a larger one is sampled more coarsely.</summary>
    public const int MaxSamples = 2_000_000;

    /// <summary>
    /// What the points say: <see cref="Coverage"/> over the faces a scan can reach (<see cref="ScannableArea"/>), the element's
    /// whole surface <see cref="Area"/>, and each main face's (<see cref="Faces"/>).
    /// </summary>
    public sealed record Stats(int Points, double Mean, double Median, double P95, double Max, double Within, double Coverage, double Area, double Spacing,
        double ScannableArea, IReadOnlyList<ScanFaces.Face> Faces);

    /// <summary>
    /// The signed distance (m, outside +) of every point of <paramref name="xyz"/> (x y z a point, relative to the surface's
    /// origin) within <paramref name="radius"/> of the surface, and which point each is.
    /// </summary>
    public static (float[] Signed, int[] Index) Distances(ScanSurface s, float[] xyz, int count, double radius)
    {
        var d = new float[count];
        var r = (float)radius;
        Parallel.For(0, (count + 8191) / 8192, chunk =>
        {
            var end = Math.Min(count, (chunk + 1) * 8192);
            for (var i = chunk * 8192; i < end; i++)
            {
                var v = s.Signed(new Vec3(xyz[3 * i], xyz[3 * i + 1], xyz[3 * i + 2]));
                d[i] = Math.Abs(v) <= r ? (float)v : float.NaN;
            }
        });
        var kept = 0;
        for (var i = 0; i < count; i++) if (!float.IsNaN(d[i])) kept++;
        var signed = new float[kept];
        var index = new int[kept];
        for (int i = 0, k = 0; i < count; i++)
            if (!float.IsNaN(d[i])) { signed[k] = d[i]; index[k++] = i; }
        return (signed, index);
    }

    /// <summary>The angle (degrees) past which a point on something flat lies on another surface than the face nearest it.</summary>
    public const double OtherSurfaceAngle = 45;

    /// <summary>
    /// The points that lie on another surface than the element's (S1, decision 2351): a floor's strip along a wall's foot, a
    /// crossing wall's face at its end, a ceiling over it. Each point's own normal (principal components of its neighbours among
    /// the points found, as <see cref="ScanPoints"/>) is set against the normal of the face nearest it: a point on something
    /// flat (curvature under 0.1) whose normal is more than <see cref="OtherSurfaceAngle"/>° off that face's is left out, since
    /// it measures that other surface, not how far the element stands from its own. Clutter (high curvature) is kept.
    /// </summary>
    public static (float[] Signed, int[] Index, int Dropped) OwnSurfaces(ScanSurface s, float[] xyz, float[] signed, int[] index)
    {
        var n = signed.Length;
        if (n < 32) return (signed, index, 0);
        var near = new float[3 * n];
        for (var k = 0; k < n; k++) { var i = index[k]; near[3 * k] = xyz[3 * i]; near[3 * k + 1] = xyz[3 * i + 1]; near[3 * k + 2] = xyz[3 * i + 2]; }
        var pts = ScanPoints.Unthinned(near, 0.01);
        var cos = Math.Cos(OtherSurfaceAngle * Math.PI / 180);
        var keep = new bool[n];
        Parallel.For(0, (n + 8191) / 8192, chunk =>
        {
            var end = Math.Min(n, (chunk + 1) * 8192);
            for (var k = chunk * 8192; k < end; k++)
            {
                s.Signed(new Vec3(near[3 * k], near[3 * k + 1], near[3 * k + 2]), out var fn);
                var (nx, ny, nz) = pts.N(k);
                keep[k] = pts.Curvature[k] >= 0.1 || fn.Length < 1e-9 || Math.Abs(nx * fn.X + ny * fn.Y + nz * fn.Z) / fn.Length >= cos;
            }
        });
        var kept = keep.Count(x => x);
        if (kept == n) return (signed, index, 0);
        var ss = new float[kept];
        var ii = new int[kept];
        for (int k = 0, j = 0; k < n; k++) if (keep[k]) { ss[j] = signed[k]; ii[j++] = index[k]; }
        return (ss, ii, n - kept);
    }

    /// <summary>The statistics of the distances found, and the surface's coverage by the points within <paramref name="tolerance"/> of it.</summary>
    /// <remarks><paramref name="faces"/>: the surface's faces and what hides them; none, its faces by the model's axes, nothing hidden.</remarks>
    public static Stats Measure(ScanSurface s, float[] xyz, float[] signed, int[] index, double tolerance, ScanFaces? faces = null)
    {
        var n = signed.Length;
        var spacing = Math.Max(Spacing, Math.Sqrt(s.Area / MaxSamples));
        faces ??= ScanFaces.ByAxes(s);
        var (coverage, scannable, perFace) = Coverage(s, xyz, signed, index, tolerance, spacing, faces);
        if (n == 0) return new Stats(0, 0, 0, 0, 0, 0, 0, s.Area, spacing, scannable, perFace);
        var abs = new float[n];
        double sum = 0;
        var within = 0;
        for (var i = 0; i < n; i++)
        {
            abs[i] = Math.Abs(signed[i]);
            sum += abs[i];
            if (abs[i] <= tolerance) within++;
        }
        Array.Sort(abs);
        return new Stats(n, sum / n, Quantile(abs, 0.5), Quantile(abs, 0.95), abs[^1], (double)within / n, coverage, s.Area, spacing, scannable, perFace);
    }

    /// <summary>The value at <paramref name="q"/> (0–1) of sorted values, between the two nearest.</summary>
    public static double Quantile(float[] sorted, double q)
    {
        if (sorted.Length == 0) return 0;
        var at = q * (sorted.Length - 1);
        var i = (int)Math.Floor(at);
        if (i >= sorted.Length - 1) return sorted[^1];
        return sorted[i] + (sorted[i + 1] - sorted[i]) * (at - i);
    }

    /// <summary>
    /// The share of the surface's area a scan can reach (none of <paramref name="faces"/>' hidden points) within
    /// <paramref name="tolerance"/> of a point that is itself within it of the surface; that area; and each face's.
    /// </summary>
    public static (double Coverage, double Scannable, IReadOnlyList<ScanFaces.Face> Faces) Coverage(ScanSurface s, float[] xyz, float[] signed, int[] index, double tolerance, double spacing, ScanFaces faces)
    {
        var (samples, weights, on) = s.Samples(spacing);
        var hidden = new bool[samples.Length];
        Parallel.For(0, (samples.Length + 4095) / 4096, chunk =>
        {
            var end = Math.Min(samples.Length, (chunk + 1) * 4096);
            for (var q = chunk * 4096; q < end; q++) hidden[q] = faces.Hidden(samples[q], s.Tris[on[q]].Normal);
        });
        var supported = Supported(s, xyz, signed, index, tolerance, samples);
        var g = faces.Names.Count;
        double[] area = new double[g], hid = new double[g], yes = new double[g];
        for (var q = 0; q < samples.Length; q++)
        {
            var f = faces.Of[on[q]];
            area[f] += weights[q];
            if (hidden[q]) hid[f] += weights[q];
            else if (supported[q]) yes[f] += weights[q];
        }
        var list = new List<ScanFaces.Face>();
        for (var f = 0; f < g; f++)
            if (area[f] > 1e-9)
            {
                var open = area[f] - hid[f];
                list.Add(new ScanFaces.Face(faces.Names[f], area[f], hid[f], open > 1e-9 ? yes[f] / open : 0, hid[f] >= ScanFaces.HiddenShare * area[f]));
            }
        double total = area.Sum() - hid.Sum(), covered = yes.Sum();
        return (total > 1e-9 ? covered / total : 0, Math.Max(0, total), list);
    }

    /// <summary>Which samples lie within <paramref name="tolerance"/> of a point that is itself within it of the surface.</summary>
    static bool[] Supported(ScanSurface s, float[] xyz, float[] signed, int[] index, double tolerance, Vec3[] samples)
    {
        var supported = new bool[samples.Length];
        // The points near enough to support a sample (one farther than the tolerance from the surface is farther from every sample on it).
        var near = new List<int>();
        for (var i = 0; i < signed.Length; i++) if (Math.Abs(signed[i]) <= tolerance) near.Add(index[i]);
        if (near.Count == 0 || samples.Length == 0) return supported;
        // Filed by cell, the cells as large as the tolerance: a key per point, sorted, each cell's run found by its key.
        var cell = Math.Max(tolerance, 1e-3);
        var lo = s.Min - new Vec3(2 * cell, 2 * cell, 2 * cell);
        var ext = s.Max - s.Min + new Vec3(4 * cell, 4 * cell, 4 * cell);
        long ny = (long)Math.Ceiling(ext.Y / cell) + 1, nz = (long)Math.Ceiling(ext.Z / cell) + 1;
        long Key(long i, long j, long k) => (i * ny + j) * nz + k;
        (long, long, long) Of(double x, double y, double z) => ((long)Math.Floor((x - lo.X) / cell), (long)Math.Floor((y - lo.Y) / cell), (long)Math.Floor((z - lo.Z) / cell));
        var keys = new long[near.Count];
        var pts = new int[near.Count];
        for (var n = 0; n < near.Count; n++)
        {
            var p = near[n];
            var (i, j, k) = Of(xyz[3 * p], xyz[3 * p + 1], xyz[3 * p + 2]);
            keys[n] = Key(i, j, k);
            pts[n] = p;
        }
        Array.Sort(keys, pts);
        var runs = new Dictionary<long, (int Start, int End)>();
        for (var a = 0; a < keys.Length;)
        {
            var b = a + 1;
            while (b < keys.Length && keys[b] == keys[a]) b++;
            runs[keys[a]] = (a, b);
            a = b;
        }
        var tol2 = tolerance * tolerance;
        Parallel.For(0, (samples.Length + 4095) / 4096, chunk =>
        {
            var end = Math.Min(samples.Length, (chunk + 1) * 4096);
            for (var q = chunk * 4096; q < end; q++)
            {
                var at = samples[q];
                var (i, j, k) = Of(at.X, at.Y, at.Z);
                for (var di = -1; di <= 1 && !supported[q]; di++)
                    for (var dj = -1; dj <= 1 && !supported[q]; dj++)
                        for (var dk = -1; dk <= 1 && !supported[q]; dk++)
                        {
                            if (!runs.TryGetValue(Key(i + di, j + dj, k + dk), out var run)) continue;
                            for (var m = run.Start; m < run.End; m++)
                            {
                                var p = pts[m];
                                double dx = xyz[3 * p] - at.X, dy = xyz[3 * p + 1] - at.Y, dz = xyz[3 * p + 2] - at.Z;
                                if (dx * dx + dy * dy + dz * dz <= tol2) { supported[q] = true; break; }
                            }
                        }
            }
        });
        return supported;
    }
}
