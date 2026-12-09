namespace Lapin.Scan;

/// <summary>
/// Planes in a zone of a scan (docs/plan-scan-to-bim.md, algorithms §2), after Efficient RANSAC (R. Schnabel, R. Wahl and
/// R. Klein, "Efficient RANSAC for Point-Cloud Shape Detection", Computer Graphics Forum 26(2), 2007), written for Lapin:
/// <list type="bullet">
/// <item>a candidate is a plane through three points drawn near each other (the second and third from the first's cell of a
/// coarse grid, the paper's locality), kept only when the three points' normals agree with it within <see cref="Options.Angle"/>;</item>
/// <item>candidates are scored on a random subset of the points left and the score scaled up (the paper's subset scoring);</item>
/// <item>the best is taken once the chance of having missed a larger one, (1 − n / (3N))^t after t candidates, falls under
/// <see cref="Options.Miss"/>; scored then on every point left, its points (within <see cref="Options.Epsilon"/> and with
/// normals within the angle) reduced to the largest connected part on a bitmap of the plane (cells of
/// <see cref="Options.Cell"/>), as the paper's connectivity;</item>
/// <item>refined by least squares, then by region growing over neighbours (normals within 10°, distance within
/// <see cref="Options.Grow"/>) and least squares again; its points leave the set.</item>
/// </list>
/// Seeded, so the same points give the same planes. Each plane keeps its points, its frame, its extent in that frame and
/// its outline (the boundary of its occupied cells).
/// </summary>
public static class ScanPlanes
{
    public sealed record Options
    {
        /// <summary>Distance of a point to its plane (m).</summary>
        public double Epsilon { get; init; } = 0.015;
        /// <summary>Region growing's distance (m).</summary>
        public double Grow { get; init; } = 0.02;
        /// <summary>Normals' agreement (degrees).</summary>
        public double Angle { get; init; } = 10;
        /// <summary>The bitmap's cell for connectivity and outlines (m).</summary>
        public double Cell { get; init; } = 0.06;
        /// <summary>The fewest points a plane keeps.</summary>
        public int MinPoints { get; init; } = 500;
        /// <summary>The chance of a larger plane missed under which the best candidate is taken.</summary>
        public double Miss { get; init; } = 0.01;
        /// <summary>The most planes found.</summary>
        public int MaxPlanes { get; init; } = 400;
        public int Seed { get; init; } = 1691;
    }

    /// <summary>A plane found: n·p = d, its points, its frame (u, v in the plane), its extent and outline in that frame.</summary>
    public sealed class Plane
    {
        public int Id { get; init; }
        public double Nx { get; set; }
        public double Ny { get; set; }
        public double Nz { get; set; }
        public double D { get; set; }
        public int[] Points { get; set; } = [];
        public double Cx { get; set; }
        public double Cy { get; set; }
        public double Cz { get; set; }
        /// <summary>The frame's first axis: horizontal for a plane not lying flat (along it in plan), else the plane's longer direction.</summary>
        public (double X, double Y, double Z) U { get; set; }
        public (double X, double Y, double Z) V { get; set; }
        public double UMin { get; set; }
        public double UMax { get; set; }
        public double VMin { get; set; }
        public double VMax { get; set; }
        /// <summary>The area its cells cover (m²).</summary>
        public double Area { get; set; }
        /// <summary>The outer boundary of its cells, (u, v) a corner, counter-clockwise.</summary>
        public List<(double U, double V)> Outline { get; set; } = [];
        /// <summary>Its points' distances to it: mean and 95th percentile (m).</summary>
        public double Mean { get; set; }
        public double P95 { get; set; }
        public bool Horizontal => Math.Abs(Nz) >= Math.Cos(5 * Math.PI / 180);
        public bool Vertical => Math.Abs(Nz) <= Math.Sin(5 * Math.PI / 180);
        public double Distance(double x, double y, double z) => Nx * x + Ny * y + Nz * z - D;
        public (double X, double Y, double Z) At(double u, double v) => (Cx + U.X * u + V.X * v, Cy + U.Y * u + V.Y * v, Cz + U.Z * u + V.Z * v);
    }

    public static List<Plane> Detect(ScanPoints s, Options? o = null, CancellationToken cancel = default)
    {
        o ??= new Options();
        var rnd = new Random(o.Seed);
        var cosA = Math.Cos(o.Angle * Math.PI / 180);
        var left = new bool[s.Count];
        var remaining = new List<int>(s.Count);
        // Only points on something flat seed a candidate (a curvature under a few per cent); every point may join one.
        for (var i = 0; i < s.Count; i++) { left[i] = true; remaining.Add(i); }
        var coarse = new CoarseCells(s, 0.5);
        var planes = new List<Plane>();
        var failures = 0;
        while (planes.Count < o.MaxPlanes && remaining.Count >= o.MinPoints && failures < 3)
        {
            cancel.ThrowIfCancellationRequested();
            var subset = Subset(remaining, rnd, 8192);
            var scale = (double)remaining.Count / subset.Length;
            (double Nx, double Ny, double Nz, double D, double Score)? best = null;
            var drawn = 0;
            for (var round = 0; round < 24; round++)
            {
                var cands = new List<(double, double, double, double)>(256);
                for (var c = 0; c < 256; c++)
                {
                    drawn++;
                    if (Draw(s, coarse, remaining, left, rnd, cosA) is { } cand) cands.Add(cand);
                }
                var scores = new double[cands.Count];
                Parallel.For(0, cands.Count, c =>
                {
                    var (nx, ny, nz, d) = cands[c];
                    var n = 0;
                    foreach (var j in subset)
                        if (Fits(s, j, nx, ny, nz, d, o.Epsilon, cosA)) n++;
                    scores[c] = n * scale;
                });
                for (var c = 0; c < cands.Count; c++)
                    if (best == null || scores[c] > best.Value.Score) best = (cands[c].Item1, cands[c].Item2, cands[c].Item3, cands[c].Item4, scores[c]);
                if (best is { } b && b.Score >= o.MinPoints && Math.Pow(1 - Math.Min(1, b.Score / (3.0 * remaining.Count)), drawn) < o.Miss) break;
            }
            if (best is not { } chosen || chosen.Score < o.MinPoints) { failures++; continue; }
            var plane = Extract(s, chosen.Nx, chosen.Ny, chosen.Nz, chosen.D, remaining, left, o, cosA, planes.Count);
            if (plane == null) { failures++; continue; }
            failures = 0;
            planes.Add(plane);
            foreach (var j in plane.Points) left[j] = false;
            remaining.RemoveAll(j => !left[j]);
        }
        return planes;
    }

    static int[] Subset(List<int> remaining, Random rnd, int size)
    {
        if (remaining.Count <= size) return [.. remaining];
        var o = new int[size];
        for (var i = 0; i < size; i++) o[i] = remaining[rnd.Next(remaining.Count)];
        return o;
    }

    static bool Fits(ScanPoints s, int j, double nx, double ny, double nz, double d, double eps, double cosA)
    {
        var dist = nx * s.Xyz[3 * j] + ny * s.Xyz[3 * j + 1] + nz * s.Xyz[3 * j + 2] - d;
        if (Math.Abs(dist) > eps) return false;
        return Math.Abs(nx * s.Normals[3 * j] + ny * s.Normals[3 * j + 1] + nz * s.Normals[3 * j + 2]) >= cosA;
    }

    /// <summary>A candidate from a minimal sample: three points near each other whose normals agree with their plane.</summary>
    static (double, double, double, double)? Draw(ScanPoints s, CoarseCells coarse, List<int> remaining, bool[] left, Random rnd, double cosA)
    {
        var a = remaining[rnd.Next(remaining.Count)];
        if (s.Curvature[a] > 0.05) return null;
        var cell = coarse.CellOf(a);
        if (cell.Length < 3) return null;
        int b = cell[rnd.Next(cell.Length)], c = cell[rnd.Next(cell.Length)];
        if (b == a || c == a || b == c || !left[b] || !left[c]) return null;
        var (ax, ay, az) = s.P(a);
        var (bx, by, bz) = s.P(b);
        var (cx, cy, cz) = s.P(c);
        double ux = bx - ax, uy = by - ay, uz = bz - az, vx = cx - ax, vy = cy - ay, vz = cz - az;
        double nx = uy * vz - uz * vy, ny = uz * vx - ux * vz, nz = ux * vy - uy * vx;
        var len = Math.Sqrt(nx * nx + ny * ny + nz * nz);
        // Three points nearly in a line give no plane.
        if (len < 1e-3 * Math.Sqrt((ux * ux + uy * uy + uz * uz) * (vx * vx + vy * vy + vz * vz)) || len < 1e-9) return null;
        nx /= len; ny /= len; nz /= len;
        foreach (var p in new[] { a, b, c })
            if (Math.Abs(nx * s.Normals[3 * p] + ny * s.Normals[3 * p + 1] + nz * s.Normals[3 * p + 2]) < cosA) return null;
        return (nx, ny, nz, nx * ax + ny * ay + nz * az);
    }

    /// <summary>The candidate's points among those left, its largest connected part, refined and grown; null when too few remain.</summary>
    static Plane? Extract(ScanPoints s, double nx, double ny, double nz, double d, List<int> remaining, bool[] left, Options o, double cosA, int id)
    {
        List<int> pts = Compatible(s, remaining, nx, ny, nz, d, o.Epsilon, cosA);
        pts = Largest(s, pts, nx, ny, nz, o.Cell);
        if (pts.Count < o.MinPoints) return null;
        (nx, ny, nz, d) = Refit(s, pts);
        pts = Compatible(s, remaining, nx, ny, nz, d, o.Epsilon, cosA);
        pts = Largest(s, pts, nx, ny, nz, o.Cell);
        if (pts.Count < o.MinPoints) return null;
        (nx, ny, nz, d) = Refit(s, pts);
        // Region growing over neighbours: normals within the angle, distance within the growing distance.
        var inPlane = new HashSet<int>(pts);
        var queue = new Queue<int>(pts);
        while (queue.Count > 0)
        {
            var i = queue.Dequeue();
            s.Near(i, 1, j =>
            {
                if (!left[j] || inPlane.Contains(j)) return;
                var (x, y, z) = s.P(j);
                if (Math.Abs(nx * x + ny * y + nz * z - d) > o.Grow) return;
                if (Math.Abs(nx * s.Normals[3 * j] + ny * s.Normals[3 * j + 1] + nz * s.Normals[3 * j + 2]) < cosA) return;
                // Only next to the point it grows from: within 1.5 voxels.
                var (px, py, pz) = s.P(i);
                if ((x - px) * (x - px) + (y - py) * (y - py) + (z - pz) * (z - pz) > 2.25 * 4 * s.Density * s.Density) return;
                inPlane.Add(j);
                queue.Enqueue(j);
            });
        }
        var all = inPlane.ToList();
        all.Sort();
        (nx, ny, nz, d) = Refit(s, all);
        return Describe(s, all, nx, ny, nz, d, o.Cell, id);
    }

    static List<int> Compatible(ScanPoints s, List<int> remaining, double nx, double ny, double nz, double d, double eps, double cosA)
    {
        var flags = new bool[remaining.Count];
        Parallel.For(0, (remaining.Count + 16383) / 16384, chunk =>
        {
            var end = Math.Min(remaining.Count, (chunk + 1) * 16384);
            for (var k = chunk * 16384; k < end; k++) flags[k] = Fits(s, remaining[k], nx, ny, nz, d, eps, cosA);
        });
        var o = new List<int>();
        for (var k = 0; k < remaining.Count; k++) if (flags[k]) o.Add(remaining[k]);
        return o;
    }

    static (double, double, double, double) Refit(ScanPoints s, List<int> pts)
    {
        var (cx, cy, cz, nx, ny, nz) = Pca.Fit(s.Xyz, pts);
        // A deterministic sign: up for what lies flat, else the larger horizontal component positive.
        if (Math.Abs(nz) > 0.5 ? nz < 0 : Math.Abs(nx) >= Math.Abs(ny) ? nx < 0 : ny < 0) { nx = -nx; ny = -ny; nz = -nz; }
        return (nx, ny, nz, nx * cx + ny * cy + nz * cz);
    }

    /// <summary>The plane's frame: u horizontal along it (for a plane not lying flat), else x; v completes it.</summary>
    static ((double, double, double) U, (double, double, double) V) Frame(double nx, double ny, double nz)
    {
        double ux, uy, uz;
        if (Math.Abs(nz) < 0.9) { ux = -ny; uy = nx; uz = 0; }
        else { ux = 1 - nx * nx; uy = -nx * ny; uz = -nx * nz; }
        var l = Math.Sqrt(ux * ux + uy * uy + uz * uz);
        ux /= l; uy /= l; uz /= l;
        double vx = ny * uz - nz * uy, vy = nz * ux - nx * uz, vz = nx * uy - ny * ux;
        // v up the plane where it can be.
        if (vz < 0 || (Math.Abs(vz) < 1e-9 && vy < 0)) { vx = -vx; vy = -vy; vz = -vz; ux = -ux; uy = -uy; uz = -uz; }
        return ((ux, uy, uz), (vx, vy, vz));
    }

    /// <summary>The largest 8-connected part of the points on a bitmap of the plane.</summary>
    static List<int> Largest(ScanPoints s, List<int> pts, double nx, double ny, double nz, double cell)
    {
        if (pts.Count == 0) return pts;
        var ((ux, uy, uz), (vx, vy, vz)) = Frame(nx, ny, nz);
        var cells = new Dictionary<(int, int), List<int>>();
        foreach (var j in pts)
        {
            var (x, y, z) = s.P(j);
            var key = ((int)Math.Floor((ux * x + uy * y + uz * z) / cell), (int)Math.Floor((vx * x + vy * y + vz * z) / cell));
            if (!cells.TryGetValue(key, out var l)) cells[key] = l = [];
            l.Add(j);
        }
        var label = new Dictionary<(int, int), int>();
        var sizes = new List<int>();
        // Cells in a fixed order, so the labels (and ties) never depend on the dictionary's.
        foreach (var start in cells.Keys.OrderBy(k => k.Item1).ThenBy(k => k.Item2))
        {
            if (label.ContainsKey(start)) continue;
            var lab = sizes.Count;
            var size = 0;
            var stack = new Stack<(int, int)>();
            stack.Push(start);
            label[start] = lab;
            while (stack.Count > 0)
            {
                var (i, j) = stack.Pop();
                size += cells[(i, j)].Count;
                for (var di = -1; di <= 1; di++)
                    for (var dj = -1; dj <= 1; dj++)
                    {
                        var nb = (i + di, j + dj);
                        if (cells.ContainsKey(nb) && !label.ContainsKey(nb)) { label[nb] = lab; stack.Push(nb); }
                    }
            }
            sizes.Add(size);
        }
        var bestLab = 0;
        for (var k = 1; k < sizes.Count; k++) if (sizes[k] > sizes[bestLab]) bestLab = k;
        var o = new List<int>();
        foreach (var (k, l) in cells) if (label[k] == bestLab) o.AddRange(l);
        o.Sort();
        return o;
    }

    static Plane Describe(ScanPoints s, List<int> pts, double nx, double ny, double nz, double d, double cell, int id)
    {
        var ((ux, uy, uz), (vx, vy, vz)) = Frame(nx, ny, nz);
        double cx = 0, cy = 0, cz = 0;
        foreach (var j in pts) { var (x, y, z) = s.P(j); cx += x; cy += y; cz += z; }
        cx /= pts.Count; cy /= pts.Count; cz /= pts.Count;
        // The centre on the plane.
        var off = nx * cx + ny * cy + nz * cz - d;
        cx -= nx * off; cy -= ny * off; cz -= nz * off;
        double u0 = double.MaxValue, u1 = double.MinValue, v0 = double.MaxValue, v1 = double.MinValue;
        var dist = new float[pts.Count];
        var occupied = new HashSet<(int, int)>();
        for (var k = 0; k < pts.Count; k++)
        {
            var (x, y, z) = s.P(pts[k]);
            double dx = x - cx, dy = y - cy, dz = z - cz;
            double u = ux * dx + uy * dy + uz * dz, v = vx * dx + vy * dy + vz * dz;
            u0 = Math.Min(u0, u); u1 = Math.Max(u1, u); v0 = Math.Min(v0, v); v1 = Math.Max(v1, v);
            dist[k] = (float)Math.Abs(nx * x + ny * y + nz * z - d);
            occupied.Add(((int)Math.Floor(u / cell), (int)Math.Floor(v / cell)));
        }
        Array.Sort(dist);
        return new Plane
        {
            Id = id, Nx = nx, Ny = ny, Nz = nz, D = d, Points = [.. pts], Cx = cx, Cy = cy, Cz = cz,
            U = (ux, uy, uz), V = (vx, vy, vz), UMin = u0, UMax = u1, VMin = v0, VMax = v1,
            Area = occupied.Count * cell * cell,
            Outline = Outlines.Simplify(Outlines.Of(occupied, cell), cell),
            Mean = dist.Length == 0 ? 0 : dist.Average(x => (double)x), P95 = ScanDeviation.Quantile(dist, 0.95),
        };
    }

    /// <summary>The points grouped by a coarse grid's cells, for drawing a candidate's second and third points near its first.</summary>
    sealed class CoarseCells
    {
        readonly Dictionary<long, int[]> _cells;
        readonly long[] _of;

        public CoarseCells(ScanPoints s, double size)
        {
            _of = new long[s.Count];
            var lists = new Dictionary<long, List<int>>();
            for (var i = 0; i < s.Count; i++)
            {
                var (x, y, z) = s.P(i);
                var k = ScanPoints.Key((long)Math.Floor(x / size), (long)Math.Floor(y / size), (long)Math.Floor(z / size));
                _of[i] = k;
                if (!lists.TryGetValue(k, out var l)) lists[k] = l = [];
                l.Add(i);
            }
            _cells = lists.ToDictionary(x => x.Key, x => x.Value.ToArray());
        }

        public int[] CellOf(int i) => _cells[_of[i]];
    }
}

/// <summary>Outlines of sets of grid cells: their outer boundary traced along the cells' edges, then simplified.</summary>
public static class Outlines
{
    /// <summary>The outer boundary (the loop of largest area, counter-clockwise) of the occupied cells, corners in metres.</summary>
    public static List<(double U, double V)> Of(HashSet<(int I, int J)> cells, double cell)
    {
        // Each occupied cell's sides that face an empty one, as edges counter-clockwise round the cell.
        var next = new Dictionary<(int, int), List<(int, int)>>();
        void Edge((int, int) a, (int, int) b) { if (!next.TryGetValue(a, out var l)) next[a] = l = []; l.Add(b); }
        foreach (var (i, j) in cells.OrderBy(c => c.I).ThenBy(c => c.J))
        {
            if (!cells.Contains((i, j - 1))) Edge((i, j), (i + 1, j));
            if (!cells.Contains((i + 1, j))) Edge((i + 1, j), (i + 1, j + 1));
            if (!cells.Contains((i, j + 1))) Edge((i + 1, j + 1), (i, j + 1));
            if (!cells.Contains((i - 1, j))) Edge((i, j + 1), (i, j));
        }
        var best = new List<(int, int)>();
        var bestArea = 0.0;
        foreach (var start in next.Keys.OrderBy(k => k.Item1).ThenBy(k => k.Item2).ToList())
        {
            while (next.TryGetValue(start, out var outs) && outs.Count > 0)
            {
                var loop = new List<(int, int)> { start };
                var at = start;
                var prev = (start.Item1 - 1, start.Item2);
                while (true)
                {
                    var l = next[at];
                    // At a corner two cells share, the sharpest left turn keeps loops apart.
                    var pick = 0;
                    if (l.Count > 1)
                    {
                        var (dx, dy) = (at.Item1 - prev.Item1, at.Item2 - prev.Item2);
                        for (var k = 0; k < l.Count; k++)
                        {
                            var (ex, ey) = (l[k].Item1 - at.Item1, l[k].Item2 - at.Item2);
                            if (dx * ey - dy * ex > 0) { pick = k; break; }
                        }
                    }
                    var to = l[pick];
                    l.RemoveAt(pick);
                    if (to == start) break;
                    loop.Add(to);
                    prev = at;
                    at = to;
                    if (loop.Count > 4 * cells.Count + 8) break;
                }
                var area = 0.0;
                for (var k = 0; k < loop.Count; k++) { var (a, b) = (loop[k], loop[(k + 1) % loop.Count]); area += a.Item1 * b.Item2 - b.Item1 * a.Item2; }
                if (area / 2 > bestArea) { bestArea = area / 2; best = loop; }
            }
        }
        return best.Select(p => (p.Item1 * cell, p.Item2 * cell)).ToList();
    }

    /// <summary>A loop's corners on straight runs dropped, then Douglas–Peucker within <paramref name="tolerance"/>.</summary>
    public static List<(double U, double V)> Simplify(List<(double U, double V)> loop, double tolerance)
    {
        if (loop.Count < 4) return loop;
        // Split at the two corners farthest apart, each half simplified as an open line.
        var a = 0;
        var b = 0;
        var far = -1.0;
        for (var k = 1; k < loop.Count; k++)
        {
            var d = Sq(loop[k].U - loop[0].U) + Sq(loop[k].V - loop[0].V);
            if (d > far) { far = d; b = k; }
        }
        var first = DouglasPeucker(loop.GetRange(a, b - a + 1), tolerance);
        var second = DouglasPeucker([.. loop.GetRange(b, loop.Count - b), loop[0]], tolerance);
        var o = new List<(double, double)>(first);
        o.AddRange(second.Skip(1).Take(second.Count - 2));
        return o.Count >= 3 ? o : loop;
    }

    static double Sq(double x) => x * x;

    static List<(double U, double V)> DouglasPeucker(List<(double U, double V)> pts, double tol)
    {
        if (pts.Count <= 2) return pts;
        var (ax, ay) = pts[0];
        var (bx, by) = pts[^1];
        double dx = bx - ax, dy = by - ay, len = Math.Sqrt(dx * dx + dy * dy);
        var idx = -1;
        var max = 0.0;
        for (var k = 1; k < pts.Count - 1; k++)
        {
            var d = len < 1e-12 ? Math.Sqrt(Sq(pts[k].U - ax) + Sq(pts[k].V - ay)) : Math.Abs(dx * (pts[k].V - ay) - dy * (pts[k].U - ax)) / len;
            if (d > max) { max = d; idx = k; }
        }
        if (max <= tol) return [pts[0], pts[^1]];
        var left = DouglasPeucker(pts.GetRange(0, idx + 1), tol);
        var right = DouglasPeucker(pts.GetRange(idx, pts.Count - idx), tol);
        return [.. left, .. right.Skip(1)];
    }
}
