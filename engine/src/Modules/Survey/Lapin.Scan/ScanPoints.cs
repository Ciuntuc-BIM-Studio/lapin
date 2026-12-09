namespace Lapin.Scan;

/// <summary>
/// A zone of a scan made ready for detection (docs/plan-scan-to-bim.md, algorithms §1): its points thinned evenly on a voxel
/// grid (default 2 cm: the first point met in each cell kept, so a dense scan and a sparse one weigh alike), filed in a grid of
/// cells for their neighbours, and each given a normal by principal component analysis of its <see cref="K"/> nearest
/// neighbours, with its curvature (the smallest eigenvalue's share, 0 on a plane). Pure and deterministic: the same points in
/// the same order give the same result. Coordinates are relative to an origin near the zone (floats stay precise).
/// </summary>
public sealed class ScanPoints
{
    /// <summary>The neighbours a normal is found from.</summary>
    public const int K = 16;
    /// <summary>The voxel when the call does not say (m), and the range taken.</summary>
    public const double DefaultDensity = 0.02, MinDensity = 0.005, MaxDensity = 0.2;

    public int Count { get; }
    /// <summary>x y z a point.</summary>
    public float[] Xyz { get; }
    /// <summary>nx ny nz a point (unit, sign arbitrary).</summary>
    public float[] Normals { get; }
    /// <summary>λ0 / (λ0 + λ1 + λ2) of each point's neighbourhood: 0 flat, 1/3 scattered.</summary>
    public float[] Curvature { get; }
    /// <summary>The voxel the points were thinned on (m).</summary>
    public double Density { get; }

    readonly Grid _grid;

    /// <summary>The points as they are, not thinned, given their normals; <paramref name="density"/> sizes the neighbours' grid (two of it a cell).</summary>
    public static ScanPoints Unthinned(float[] xyz, double density) => new(xyz, density);

    ScanPoints(float[] xyz, double density)
    {
        Xyz = xyz;
        Count = xyz.Length / 3;
        Density = density;
        _grid = new Grid(xyz, Count, 2 * density);
        Normals = new float[3 * Count];
        Curvature = new float[Count];
        ComputeNormals();
    }

    /// <summary>
    /// The points of <paramref name="xyz"/> (<paramref name="count"/> of them) thinned on a voxel of <paramref name="density"/>
    /// and given their normals.
    /// </summary>
    public static ScanPoints Of(float[] xyz, int count, double density = DefaultDensity) => new(Thin(xyz, count, density), density);

    /// <summary>The first point of each voxel cell, in the order met.</summary>
    public static float[] Thin(float[] xyz, int count, double density)
    {
        if (count == 0) return [];
        var seen = new HashSet<long>(Math.Min(count, 1 << 22));
        var o = new List<float>(Math.Min(count, 1 << 22) * 3);
        var inv = 1 / density;
        for (var i = 0; i < count; i++)
        {
            float x = xyz[3 * i], y = xyz[3 * i + 1], z = xyz[3 * i + 2];
            if (!seen.Add(Key((long)Math.Floor(x * inv), (long)Math.Floor(y * inv), (long)Math.Floor(z * inv)))) continue;
            o.Add(x); o.Add(y); o.Add(z);
        }
        return [.. o];
    }

    /// <summary>Three cell indices (each within ±2^20) packed into one key.</summary>
    public static long Key(long i, long j, long k) => ((i + (1 << 20)) << 42) | ((j + (1 << 20)) << 21) | (k + (1 << 20));

    public (double X, double Y, double Z) P(int i) => (Xyz[3 * i], Xyz[3 * i + 1], Xyz[3 * i + 2]);
    public (double X, double Y, double Z) N(int i) => (Normals[3 * i], Normals[3 * i + 1], Normals[3 * i + 2]);

    /// <summary>Calls <paramref name="visit"/> with every point within <paramref name="rings"/> grid cells (each 2 voxels) of point <paramref name="i"/>.</summary>
    public void Near(int i, int rings, Action<int> visit) => _grid.Near(Xyz[3 * i], Xyz[3 * i + 1], Xyz[3 * i + 2], rings, visit);

    /// <summary>Every point within the grid cells round (x, y, z).</summary>
    public void Near(double x, double y, double z, int rings, Action<int> visit) => _grid.Near(x, y, z, rings, visit);

    void ComputeNormals()
    {
        Parallel.For(0, (Count + 4095) / 4096, () => (new List<(float D, int I)>(256), new int[K]), (chunk, _, state) =>
        {
            var (cand, nn) = state;
            var end = Math.Min(Count, (chunk + 1) * 4096);
            for (var i = chunk * 4096; i < end; i++)
            {
                float x = Xyz[3 * i], y = Xyz[3 * i + 1], z = Xyz[3 * i + 2];
                cand.Clear();
                for (var rings = 1; rings <= 2; rings++)
                {
                    cand.Clear();
                    _grid.Near(x, y, z, rings, j =>
                    {
                        float dx = Xyz[3 * j] - x, dy = Xyz[3 * j + 1] - y, dz = Xyz[3 * j + 2] - z;
                        cand.Add((dx * dx + dy * dy + dz * dz, j));
                    });
                    if (cand.Count > K) break;
                }
                var n = Math.Min(K + 1, cand.Count);
                // The nearest (the point itself among them), ties by index so the result never depends on the order met.
                cand.Sort((a, b) => a.D != b.D ? a.D.CompareTo(b.D) : a.I.CompareTo(b.I));
                if (n < 3) { Normals[3 * i + 2] = 1; Curvature[i] = 1f / 3; continue; }
                double mx = 0, my = 0, mz = 0;
                for (var k = 0; k < n; k++) { var j = cand[k].I; mx += Xyz[3 * j]; my += Xyz[3 * j + 1]; mz += Xyz[3 * j + 2]; }
                mx /= n; my /= n; mz /= n;
                double xx = 0, xy = 0, xz = 0, yy = 0, yz = 0, zz = 0;
                for (var k = 0; k < n; k++)
                {
                    var j = cand[k].I;
                    double dx = Xyz[3 * j] - mx, dy = Xyz[3 * j + 1] - my, dz = Xyz[3 * j + 2] - mz;
                    xx += dx * dx; xy += dx * dy; xz += dx * dz; yy += dy * dy; yz += dy * dz; zz += dz * dz;
                }
                var (nx, ny, nz, l0, sum) = Pca.Smallest(xx, xy, xz, yy, yz, zz);
                Normals[3 * i] = (float)nx; Normals[3 * i + 1] = (float)ny; Normals[3 * i + 2] = (float)nz;
                Curvature[i] = sum > 1e-18 ? (float)(l0 / sum) : 0;
            }
            return state;
        }, _ => { });
    }

    /// <summary>Points filed by the cell of a regular grid they fall in: the cells' keys sorted, each with its run of points.</summary>
    sealed class Grid
    {
        readonly long[] _keys;
        readonly int[] _start;
        readonly int[] _points;
        readonly double _inv;

        public Grid(float[] xyz, int count, double cell)
        {
            _inv = 1 / cell;
            var keys = new long[count];
            _points = new int[count];
            for (var i = 0; i < count; i++)
            {
                keys[i] = Key((long)Math.Floor(xyz[3 * i] * _inv), (long)Math.Floor(xyz[3 * i + 1] * _inv), (long)Math.Floor(xyz[3 * i + 2] * _inv));
                _points[i] = i;
            }
            Array.Sort(keys, _points);
            var uk = new List<long>();
            var st = new List<int>();
            for (var i = 0; i < count; i++)
                if (i == 0 || keys[i] != keys[i - 1]) { uk.Add(keys[i]); st.Add(i); }
            st.Add(count);
            _keys = [.. uk];
            _start = [.. st];
        }

        public void Near(double x, double y, double z, int rings, Action<int> visit)
        {
            long ci = (long)Math.Floor(x * _inv), cj = (long)Math.Floor(y * _inv), ck = (long)Math.Floor(z * _inv);
            for (var di = -rings; di <= rings; di++)
                for (var dj = -rings; dj <= rings; dj++)
                    for (var dk = -rings; dk <= rings; dk++)
                    {
                        var c = Array.BinarySearch(_keys, Key(ci + di, cj + dj, ck + dk));
                        if (c < 0) continue;
                        for (var p = _start[c]; p < _start[c + 1]; p++) visit(_points[p]);
                    }
        }
    }
}

/// <summary>Principal components of 3 × 3 covariances: the direction of least spread (a plane's normal) and the eigenvalues.</summary>
public static class Pca
{
    /// <summary>The unit eigenvector of the smallest eigenvalue of the symmetric matrix, that eigenvalue, and the sum of all three.</summary>
    public static (double X, double Y, double Z, double Smallest, double Sum) Smallest(double xx, double xy, double xz, double yy, double yz, double zz)
    {
        // Eigenvalues of a symmetric 3 × 3 matrix in closed form (the trigonometric solution of its characteristic cubic).
        var p1 = xy * xy + xz * xz + yz * yz;
        var q = (xx + yy + zz) / 3;
        double l0;
        if (p1 < 1e-30)
        {
            l0 = Math.Min(xx, Math.Min(yy, zz));
            return l0 == xx ? (1, 0, 0, l0, xx + yy + zz) : l0 == yy ? (0, 1, 0, l0, xx + yy + zz) : (0, 0, 1, l0, xx + yy + zz);
        }
        var p2 = (xx - q) * (xx - q) + (yy - q) * (yy - q) + (zz - q) * (zz - q) + 2 * p1;
        var p = Math.Sqrt(p2 / 6);
        double bxx = (xx - q) / p, byy = (yy - q) / p, bzz = (zz - q) / p, bxy = xy / p, bxz = xz / p, byz = yz / p;
        var r = (bxx * (byy * bzz - byz * byz) - bxy * (bxy * bzz - byz * bxz) + bxz * (bxy * byz - byy * bxz)) / 2;
        var phi = r <= -1 ? Math.PI / 3 : r >= 1 ? 0 : Math.Acos(r) / 3;
        var e1 = q + 2 * p * Math.Cos(phi);
        var e3 = q + 2 * p * Math.Cos(phi + 2 * Math.PI / 3);
        l0 = e3;
        _ = e1;
        // The eigenvector: the largest cross product of two rows of (A − λ0 I).
        double ax = xx - l0, ay = yy - l0, az = zz - l0;
        (double, double, double) r0 = (ax, xy, xz), r1 = (xy, ay, yz), r2 = (xz, yz, az);
        var c01 = Cross(r0, r1); var c02 = Cross(r0, r2); var c12 = Cross(r1, r2);
        double d01 = Dot(c01, c01), d02 = Dot(c02, c02), d12 = Dot(c12, c12);
        var best = d01 >= d02 && d01 >= d12 ? c01 : d02 >= d12 ? c02 : c12;
        var len = Math.Sqrt(Dot(best, best));
        if (len < 1e-30) return (0, 0, 1, Math.Max(0, l0), xx + yy + zz);
        return (best.Item1 / len, best.Item2 / len, best.Item3 / len, Math.Max(0, l0), xx + yy + zz);
    }

    static (double, double, double) Cross((double X, double Y, double Z) a, (double X, double Y, double Z) b) =>
        (a.Y * b.Z - a.Z * b.Y, a.Z * b.X - a.X * b.Z, a.X * b.Y - a.Y * b.X);

    static double Dot((double X, double Y, double Z) a, (double X, double Y, double Z) b) => a.X * b.X + a.Y * b.Y + a.Z * b.Z;

    /// <summary>The plane of least squares through points (their centroid and normal), from their sums.</summary>
    public static (double Cx, double Cy, double Cz, double Nx, double Ny, double Nz) Fit(float[] xyz, IReadOnlyList<int> idx)
    {
        double mx = 0, my = 0, mz = 0;
        foreach (var j in idx) { mx += xyz[3 * j]; my += xyz[3 * j + 1]; mz += xyz[3 * j + 2]; }
        var n = Math.Max(1, idx.Count);
        mx /= n; my /= n; mz /= n;
        double xx = 0, xy = 0, xz = 0, yy = 0, yz = 0, zz = 0;
        foreach (var j in idx)
        {
            double dx = xyz[3 * j] - mx, dy = xyz[3 * j + 1] - my, dz = xyz[3 * j + 2] - mz;
            xx += dx * dx; xy += dx * dy; xz += dx * dz; yy += dy * dy; yz += dy * dz; zz += dz * dz;
        }
        var (nx, ny, nz, _, _) = Smallest(xx, xy, xz, yy, yz, zz);
        return (mx, my, mz, nx, ny, nz);
    }
}
