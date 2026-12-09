namespace Lapin.Scan;

/// <summary>
/// Columns, beams, pipes, ducts, stairs and ramps in a zone of a scan (docs/plan-scan-to-bim.md, algorithms §6–7, stage S4):
/// <list type="bullet">
/// <item><b>cylinders</b> by Efficient RANSAC (Schnabel, Wahl and Klein 2007, the cylinder primitive) on the points no plane
/// took: a candidate from two points drawn near each other, its axis the cross product of their normals, its centre where their
/// normals meet in the plane across the axis, its radius their distance to it; scored on a random subset (a point fits within
/// the distance and with its normal across the axis, pointing at it), the best taken once a larger one missed is unlikely; then
/// its points along the axis without a gap, its axis refitted from their normals (the direction they all stand across) and its
/// circle by least squares (Kåsa, then Gauss–Newton). Kept when it covers at least 120° of its circle, its points do not lie on
/// a plane found (a room's edges, where normals turn, are no pipe), and it fits within its distance. A vertical one at least
/// 15 cm across and 1.5 m tall is a round column; any other is a pipe;</item>
/// <item><b>boxes</b> from the planes found: two narrow vertical faces face to face with one or two faces across their ends, empty
/// inside, are a rectangular column; a narrow, long horizontal face (a soffit) with a vertical face rising from its edge is a
/// beam when they reach a ceiling, a rectangular duct when they stop under it with both sides scanned;</item>
/// <item><b>stairs</b>: the points facing up (not on a floor or a ceiling found) grouped into flat patches; a sequence of at least
/// three stepping regularly in height and in plan (rise 10–23 cm, going 18–50 cm, each step within 2.5 cm and 6 cm of the
/// others) is a straight flight: its rise, going, width, risers, foot and top; a <b>ramp</b> is a plane sloping 2° to 1:8, 0.6–5 m
/// wide, leading from a floor found or to one.</item>
/// </list>
/// Seeded and deterministic, managed code, no dependency.
/// </summary>
public static partial class ScanDetect
{
    /// <summary>A column: round (its diameter <see cref="Width"/>) or rectangular (<see cref="Width"/> along <see cref="Rotation"/>, <see cref="Depth"/> across).</summary>
    public sealed record Column
    {
        public double X { get; init; }
        public double Y { get; init; }
        public bool Round { get; init; }
        public double Width { get; init; }
        public double Depth { get; init; }
        /// <summary>The direction of its width in plan (radians); 0 for a round one.</summary>
        public double Rotation { get; init; }
        public double Base { get; init; }
        public double Top { get; init; }
        public double Height => Top - Base;
        /// <summary>The faces scanned: 3 or 4 for a rectangular one; for a round one the share of its circle scanned (degrees).</summary>
        public int Faces { get; init; }
        public double Arc { get; init; }
        public int[] Planes { get; init; } = [];
        public int Points { get; init; }
        public double Mean { get; init; }
        public double P95 { get; init; }
        public double Confidence { get; init; }
        public List<string> Notes { get; init; } = [];
    }

    /// <summary>A horizontal box: a beam under a slab (<see cref="Duct"/> false) or a rectangular duct hanging under it.</summary>
    public sealed record Bar
    {
        public bool Duct { get; init; }
        public (double X, double Y) A { get; init; }
        public (double X, double Y) B { get; init; }
        public double Width { get; init; }
        public double Bottom { get; init; }
        public double Top { get; init; }
        public double Depth => Top - Bottom;
        public int Sides { get; init; }
        public int[] Planes { get; init; } = [];
        public int Points { get; init; }
        public double Mean { get; init; }
        public double P95 { get; init; }
        public double Confidence { get; init; }
        public List<string> Notes { get; init; } = [];
        public double Length => Math.Sqrt((B.X - A.X) * (B.X - A.X) + (B.Y - A.Y) * (B.Y - A.Y));
    }

    /// <summary>A pipe: a cylinder that is no column, its axis from <see cref="P0"/> to <see cref="P1"/> (the lower end first).</summary>
    public sealed record Pipe
    {
        public (double X, double Y, double Z) P0 { get; init; }
        public (double X, double Y, double Z) P1 { get; init; }
        public double Diameter { get; init; }
        public double Arc { get; init; }
        public int Points { get; init; }
        public double Mean { get; init; }
        public double P95 { get; init; }
        public double Confidence { get; init; }
        public List<string> Notes { get; init; } = [];
        public double Length => Math.Sqrt((P1.X - P0.X) * (P1.X - P0.X) + (P1.Y - P0.Y) * (P1.Y - P0.Y) + (P1.Z - P0.Z) * (P1.Z - P0.Z));
        /// <summary>Its run in plan: under 5 cm, a riser.</summary>
        public double PlanLength => Math.Sqrt((P1.X - P0.X) * (P1.X - P0.X) + (P1.Y - P0.Y) * (P1.Y - P0.Y));
        public bool Vertical => PlanLength < 0.05;
    }

    /// <summary>A straight flight of a stair (risers, rise, going), or a ramp (<see cref="Ramp"/>: its slope).</summary>
    public sealed record Stair
    {
        public bool Ramp { get; init; }
        /// <summary>The middle of its first riser (a ramp: of its lower edge).</summary>
        public (double X, double Y) Foot { get; init; }
        /// <summary>The way it climbs in plan, a unit vector.</summary>
        public (double X, double Y) Direction { get; init; }
        public double Width { get; init; }
        public int Risers { get; init; }
        public double RiserHeight { get; init; }
        public double Going { get; init; }
        /// <summary>Its run in plan, from its foot to its last riser (a ramp: its length).</summary>
        public double Run { get; init; }
        public double Slope { get; init; }
        public double Base { get; init; }
        public double Top { get; init; }
        public double Height => Top - Base;
        public bool FloorAtFoot { get; init; }
        public bool FloorAtTop { get; init; }
        public bool LandingAtTop { get; init; }
        public int Points { get; init; }
        public double Mean { get; init; }
        public double P95 { get; init; }
        public double Confidence { get; init; }
        public List<string> Notes { get; init; } = [];
    }

    static (double Mean, double P95) Stats(List<double> residuals)
    {
        if (residuals.Count == 0) return (0, 0);
        var f = residuals.Select(x => (float)Math.Abs(x)).ToArray();
        Array.Sort(f);
        return (f.Average(x => (double)x), ScanDeviation.Quantile(f, 0.95));
    }

    // ---- Cylinders ----

    sealed record Cyl((double X, double Y, double Z) C, (double X, double Y, double Z) Axis, double R, double T0, double T1, int[] Points, double Arc, double Mean, double P95);

    static (double, double, double) Cross((double X, double Y, double Z) a, (double X, double Y, double Z) b) => (a.Y * b.Z - a.Z * b.Y, a.Z * b.X - a.X * b.Z, a.X * b.Y - a.Y * b.X);
    static double Dot((double X, double Y, double Z) a, (double X, double Y, double Z) b) => a.X * b.X + a.Y * b.Y + a.Z * b.Z;
    static (double, double, double) Unit((double X, double Y, double Z) a) { var l = Math.Sqrt(Dot(a, a)); return l < 1e-12 ? (0, 0, 1) : (a.X / l, a.Y / l, a.Z / l); }

    /// <summary>Two unit vectors across an axis.</summary>
    static ((double X, double Y, double Z) E1, (double X, double Y, double Z) E2) Across((double X, double Y, double Z) axis)
    {
        (double, double, double) helper = Math.Abs(axis.Z) < 0.9 ? (0, 0, 1) : (1, 0, 0);
        var e1 = Unit(Cross(axis, helper));
        return (e1, Cross(axis, e1));
    }

    /// <summary>An axis pointing up (a level one: towards +x, else +y), so the same cylinder is always described alike.</summary>
    static (double, double, double) Canonical((double X, double Y, double Z) a) =>
        a.Z < -1e-6 || (Math.Abs(a.Z) <= 1e-6 && (a.X < -1e-9 || (Math.Abs(a.X) <= 1e-9 && a.Y < 0))) ? (-a.X, -a.Y, -a.Z) : a;

    static List<Cyl> FindCylinders(ScanPoints s, List<ScanPlanes.Plane> planes, Options o, CancellationToken cancel)
    {
        var taken = new bool[s.Count];
        foreach (var p in planes) foreach (var j in p.Points) taken[j] = true;
        var remaining = new List<int>();
        for (var i = 0; i < s.Count; i++) if (!taken[i]) remaining.Add(i);
        var eps = Math.Max(0.008, 0.6 * o.Density);
        var rMin = Math.Max(0.03, 1.5 * o.Density);
        const double rMax = 0.6;
        var minPts = Math.Max(60, (int)(0.06 / (o.Density * o.Density)));
        var sinN = Math.Sin(20 * Math.PI / 180);
        var cosR = Math.Cos(25 * Math.PI / 180);
        var rnd = new Random(o.Seed + 4);
        var left = new bool[s.Count];
        foreach (var i in remaining) left[i] = true;
        // The points left by cells of 0.3 m, for drawing a candidate's second point near its first.
        var cells = new Dictionary<long, List<int>>();
        long CellOf(int i) { var (x, y, z) = s.P(i); return ScanPoints.Key((long)Math.Floor(x / 0.3), (long)Math.Floor(y / 0.3), (long)Math.Floor(z / 0.3)); }
        foreach (var i in remaining) { var k = CellOf(i); if (!cells.TryGetValue(k, out var l)) cells[k] = l = []; l.Add(i); }
        var big = planes.Where(p => p.Area >= 0.5).ToList();

        bool Fits(int j, (double X, double Y, double Z) c, (double X, double Y, double Z) ax, double r)
        {
            var (x, y, z) = s.P(j);
            double dx = x - c.X, dy = y - c.Y, dz = z - c.Z;
            var t = dx * ax.X + dy * ax.Y + dz * ax.Z;
            double px = dx - t * ax.X, py = dy - t * ax.Y, pz = dz - t * ax.Z;
            var d = Math.Sqrt(px * px + py * py + pz * pz);
            if (Math.Abs(d - r) > eps || d < 1e-9) return false;
            var (nx, ny, nz) = s.N(j);
            if (Math.Abs(nx * ax.X + ny * ax.Y + nz * ax.Z) > sinN) return false;
            return Math.Abs((nx * px + ny * py + nz * pz) / d) >= cosR;
        }

        var found = new List<Cyl>();
        var failures = 0;
        var iterations = 0;
        while (found.Count < 80 && remaining.Count >= minPts && failures < 3 && iterations++ < 200)
        {
            cancel.ThrowIfCancellationRequested();
            var subset = remaining.Count <= 8192 ? [.. remaining] : Enumerable.Range(0, 8192).Select(_ => remaining[rnd.Next(remaining.Count)]).ToArray();
            var scale = (double)remaining.Count / subset.Length;
            ((double, double, double) C, (double, double, double) Ax, double R, double Score)? best = null;
            var drawn = 0;
            for (var round = 0; round < 24; round++)
            {
                var cands = new List<((double, double, double), (double, double, double), double)>(256);
                for (var k = 0; k < 256; k++)
                {
                    drawn++;
                    var a = remaining[rnd.Next(remaining.Count)];
                    var cell = cells[CellOf(a)];
                    if (cell.Count < 3) continue;
                    var b = cell[rnd.Next(cell.Count)];
                    if (b == a || !left[b]) continue;
                    if (Candidate2(s, a, b, rMin, rMax, eps) is { } cand) cands.Add(cand);
                }
                var scores = new double[cands.Count];
                Parallel.For(0, cands.Count, k =>
                {
                    var (c, ax, r) = cands[k];
                    var n = 0;
                    foreach (var j in subset) if (Fits(j, c, ax, r)) n++;
                    scores[k] = n * scale;
                });
                for (var k = 0; k < cands.Count; k++)
                    if (best == null || scores[k] > best.Value.Score) best = (cands[k].Item1, cands[k].Item2, cands[k].Item3, scores[k]);
                if (best is { } bb && bb.Score >= minPts && Math.Pow(1 - Math.Min(1, bb.Score / (2.0 * remaining.Count)), drawn) < 0.01) break;
            }
            if (best is not { } chosen || chosen.Score < minPts) { failures++; continue; }
            var (cyl, tried) = ExtractCylinder(s, remaining, chosen.C, chosen.Ax, chosen.R, eps, minPts, rMin, rMax, Fits);
            // Whatever the candidate took leaves the set, kept or not, so the next draw looks elsewhere.
            foreach (var j in tried) left[j] = false;
            remaining.RemoveAll(j => !left[j]);
            foreach (var l in cells.Values) l.RemoveAll(j => !left[j]);
            if (cyl == null || OnPlanes(s, cyl.Points, big)) { if (tried.Count < minPts) failures++; continue; }
            failures = 0;
            found.Add(cyl);
        }
        return found;
    }

    /// <summary>A cylinder through two points and their normals: the axis across both normals, the centre where they meet across it.</summary>
    static ((double, double, double), (double, double, double), double)? Candidate2(ScanPoints s, int a, int b, double rMin, double rMax, double eps)
    {
        var na = s.N(a);
        var nb = s.N(b);
        var axis = Cross(na, nb);
        var len = Math.Sqrt(Dot(axis, axis));
        if (len < Math.Sin(8 * Math.PI / 180)) return null;
        axis = (axis.Item1 / len, axis.Item2 / len, axis.Item3 / len);
        var (e1, e2) = Across(axis);
        var pa = s.P(a);
        var pb = s.P(b);
        double ax = Dot(pa, e1), ay = Dot(pa, e2), bx = Dot(pb, e1), by = Dot(pb, e2);
        double dax = Dot(na, e1), day = Dot(na, e2), dbx = Dot(nb, e1), dby = Dot(nb, e2);
        double la = Math.Sqrt(dax * dax + day * day), lb = Math.Sqrt(dbx * dbx + dby * dby);
        if (la < 0.5 || lb < 0.5) return null;
        dax /= la; day /= la; dbx /= lb; dby /= lb;
        // a + t·da = b + u·db
        var den = dax * dby - day * dbx;
        if (Math.Abs(den) < 1e-6) return null;
        var t = ((bx - ax) * dby - (by - ay) * dbx) / den;
        double cx = ax + t * dax, cy = ay + t * day;
        var ra = Math.Sqrt((ax - cx) * (ax - cx) + (ay - cy) * (ay - cy));
        var rb = Math.Sqrt((bx - cx) * (bx - cx) + (by - cy) * (by - cy));
        if (Math.Abs(ra - rb) > 2 * eps) return null;
        var r = (ra + rb) / 2;
        if (r < rMin || r > rMax) return null;
        // The centre on the axis, level with point a along it.
        var ta = Dot(pa, axis);
        return ((e1.X * cx + e2.X * cy + axis.Item1 * ta, e1.Y * cx + e2.Y * cy + axis.Item2 * ta, e1.Z * cx + e2.Z * cy + axis.Item3 * ta), axis, r);
    }

    delegate bool CylFits(int j, (double X, double Y, double Z) c, (double X, double Y, double Z) ax, double r);

    /// <summary>The candidate's points, refitted twice; null when it is no cylinder (too short, too little of its circle, a poor fit). Also what it took.</summary>
    static (Cyl?, List<int>) ExtractCylinder(ScanPoints s, List<int> remaining, (double, double, double) c, (double, double, double) ax, double r, double eps, int minPts, double rMin, double rMax, CylFits fits)
    {
        List<int> pts = [];
        for (var pass = 0; pass < 3; pass++)
        {
            var (cc, aa, rr) = (c, ax, r);
            var all = remaining.Where(j => fits(j, cc, aa, rr)).ToList();
            pts = AlongWithoutGap(s, all, c, ax, Math.Max(0.15, 5 * s.Density));
            if (pts.Count < minPts) return (null, all);
            // The axis: the direction every normal stands across (the least of their spread).
            double xx = 0, xy = 0, xz = 0, yy = 0, yz = 0, zz = 0;
            foreach (var j in pts) { var (nx, ny, nz) = s.N(j); xx += nx * nx; xy += nx * ny; xz += nx * nz; yy += ny * ny; yz += ny * nz; zz += nz * nz; }
            var (ex, ey, ez, _, _) = Pca.Smallest(xx, xy, xz, yy, yz, zz);
            ax = Canonical((ex, ey, ez));
            var (e1, e2) = Across(ax);
            var u = new double[pts.Count];
            var v = new double[pts.Count];
            for (var k = 0; k < pts.Count; k++) { var p = s.P(pts[k]); u[k] = Dot(p, e1); v[k] = Dot(p, e2); }
            if (Circle(u, v) is not { } circle || circle.R < rMin || circle.R > rMax) return (null, all);
            var tMid = pts.Average(j => Dot(s.P(j), ax));
            // The axis straightened by the circles' centres along it (slices of at least 30 cm): the normals alone tilt it when
            // only half of the circle is seen.
            if (SliceTilt(s, pts, ax, e1, e2, circle.R) is { } tilt)
            {
                ax = Canonical(Unit((ax.Item1 + tilt.U * e1.X + tilt.V * e2.X, ax.Item2 + tilt.U * e1.Y + tilt.V * e2.Y, ax.Item3 + tilt.U * e1.Z + tilt.V * e2.Z)));
                (e1, e2) = Across(ax);
                for (var k = 0; k < pts.Count; k++) { var p = s.P(pts[k]); u[k] = Dot(p, e1); v[k] = Dot(p, e2); }
                if (Circle(u, v) is not { } again || again.R < rMin || again.R > rMax) return (null, all);
                circle = again;
                tMid = pts.Average(j => Dot(s.P(j), ax));
            }
            c = (e1.X * circle.X + e2.X * circle.Y + ax.Item1 * tMid, e1.Y * circle.X + e2.Y * circle.Y + ax.Item2 * tMid, e1.Z * circle.X + e2.Z * circle.Y + ax.Item3 * tMid);
            r = circle.R;
        }
        {
            var (cc, aa, rr) = (c, ax, r);
            var all = remaining.Where(j => fits(j, cc, aa, rr)).ToList();
            pts = AlongWithoutGap(s, all, c, ax, Math.Max(0.15, 5 * s.Density));
            if (pts.Count < minPts) return (null, all);
            var (e1, e2) = Across(ax);
            double t0 = double.MaxValue, t1 = double.MinValue;
            var bins = new bool[36];
            // The normals' own directions round the axis (turned outwards): on a cylinder they turn as the points do; on an edge
            // (a tread meeting its riser, a skirting) they point two ways only, however far round the points spread.
            var turns = new bool[36];
            var res = new List<double>(pts.Count);
            foreach (var j in pts)
            {
                var p = s.P(j);
                double dx = p.X - c.Item1, dy = p.Y - c.Item2, dz = p.Z - c.Item3;
                var t = dx * ax.Item1 + dy * ax.Item2 + dz * ax.Item3;
                t0 = Math.Min(t0, t); t1 = Math.Max(t1, t);
                double px = dx - t * ax.Item1, py = dy - t * ax.Item2, pz = dz - t * ax.Item3;
                var ang = Math.Atan2(px * e2.X + py * e2.Y + pz * e2.Z, px * e1.X + py * e1.Y + pz * e1.Z);
                bins[Math.Clamp((int)Math.Floor((ang + Math.PI) / (2 * Math.PI) * 36), 0, 35)] = true;
                var (nx, ny, nz) = s.N(j);
                var outward = nx * px + ny * py + nz * pz >= 0 ? 1 : -1;
                var nang = Math.Atan2(outward * (nx * e2.X + ny * e2.Y + nz * e2.Z), outward * (nx * e1.X + ny * e1.Y + nz * e1.Z));
                turns[Math.Clamp((int)Math.Floor((nang + Math.PI) / (2 * Math.PI) * 36), 0, 35)] = true;
                res.Add(Math.Sqrt(px * px + py * py + pz * pz) - r);
            }
            var arc = bins.Count(b => b) * 10.0;
            var turned = turns.Count(b => b) * 10.0;
            var (mean, p95) = Stats(res);
            var length = t1 - t0;
            if (arc < 120 || turned < Math.Max(100, 0.6 * arc) || length < Math.Max(0.4, 2 * r) || p95 > Math.Max(0.015, s.Density)) return (null, all);
            // Nothing scanned just outside it: an edge (a tread meeting its riser, a skirting) is a circle the two faces run on from,
            // tangent, so points lie a few centimetres off it all along; round a pipe or a column there is air.
            if (Shoulders(s, pts, c, ax, r, eps) > 0.25 * pts.Count) return (null, all);
            return (new Cyl(c, ax, r, t0, t1, [.. pts], arc, mean, p95), all);
        }
    }

    /// <summary>The points (of the whole zone, planes' too) lying just outside a cylinder, from its distance to 3 cm off it, within its length.</summary>
    static int Shoulders(ScanPoints s, List<int> pts, (double X, double Y, double Z) c, (double X, double Y, double Z) ax, double r, double eps)
    {
        var seen = new HashSet<int>();
        var own = new HashSet<int>(pts);
        double t0 = double.MaxValue, t1 = double.MinValue;
        foreach (var j in pts) { var t = Dot(s.P(j), ax) - Dot(c, ax); t0 = Math.Min(t0, t); t1 = Math.Max(t1, t); }
        var n = 0;
        var rings = Math.Max(1, (int)Math.Ceiling(0.03 / (2 * s.Density)));
        foreach (var j in pts)
            s.Near(j, rings, k =>
            {
                if (own.Contains(k) || !seen.Add(k)) return;
                var p = s.P(k);
                double dx = p.X - c.X, dy = p.Y - c.Y, dz = p.Z - c.Z;
                var t = dx * ax.X + dy * ax.Y + dz * ax.Z;
                if (t < t0 + 0.05 || t > t1 - 0.05) return;
                double px = dx - t * ax.X, py = dy - t * ax.Y, pz = dz - t * ax.Z;
                var d = Math.Sqrt(px * px + py * py + pz * pz) - r;
                if (d > eps && d < 0.03) n++;
            });
        return n;
    }

    /// <summary>The points along the axis without a gap longer than <paramref name="gap"/>: the longest such run (by its points).</summary>
    static List<int> AlongWithoutGap(ScanPoints s, List<int> pts, (double X, double Y, double Z) c, (double X, double Y, double Z) ax, double gap)
    {
        if (pts.Count == 0) return pts;
        var t = pts.Select(j => (T: Dot(s.P(j), ax) - Dot(c, ax), J: j)).OrderBy(x => x.T).ThenBy(x => x.J).ToList();
        int bestStart = 0, bestLen = 0, start = 0;
        for (var k = 1; k <= t.Count; k++)
        {
            if (k < t.Count && t[k].T - t[k - 1].T <= gap) continue;
            if (k - start > bestLen) { bestLen = k - start; bestStart = start; }
            start = k;
        }
        var o = t.GetRange(bestStart, bestLen).Select(x => x.J).ToList();
        o.Sort();
        return o;
    }

    /// <summary>
    /// How the circles' centres drift across the axis per metre along it (u along e1, v along e2): circles of the radius found
    /// fitted to slices of the points, their centres regressed on their place along the axis; null under three slices.
    /// </summary>
    static (double U, double V)? SliceTilt(ScanPoints s, List<int> pts, (double X, double Y, double Z) ax, (double X, double Y, double Z) e1, (double X, double Y, double Z) e2, double r)
    {
        var t = pts.Select(j => Dot(s.P(j), ax)).ToArray();
        double lo = t.Min(), hi = t.Max();
        var slices = Math.Min(8, (int)Math.Floor((hi - lo) / 0.3));
        if (slices < 3) return null;
        var rows = new List<(double T, double U, double V)>();
        for (var k = 0; k < slices; k++)
        {
            double a = lo + (hi - lo) * k / slices, b = lo + (hi - lo) * (k + 1) / slices;
            var idx = Enumerable.Range(0, pts.Count).Where(i => t[i] >= a && t[i] <= b).ToList();
            if (idx.Count < 30) continue;
            var u = idx.Select(i => Dot(s.P(pts[i]), e1)).ToArray();
            var v = idx.Select(i => Dot(s.P(pts[i]), e2)).ToArray();
            if (Circle(u, v) is not { } c || Math.Abs(c.R - r) > 0.25 * r) continue;
            rows.Add(((a + b) / 2, c.X, c.Y));
        }
        if (rows.Count < 3) return null;
        var mt = rows.Average(x => x.T);
        var stt = rows.Sum(x => (x.T - mt) * (x.T - mt));
        if (stt < 1e-9) return null;
        double mu = rows.Average(x => x.U), mv = rows.Average(x => x.V);
        return (rows.Sum(x => (x.T - mt) * (x.U - mu)) / stt, rows.Sum(x => (x.T - mt) * (x.V - mv)) / stt);
    }

    /// <summary>The circle of least squares through points (u, v): Kåsa's algebraic fit, then Gauss–Newton on the distances.</summary>
    static (double X, double Y, double R)? Circle(double[] u, double[] v)
    {
        var n = u.Length;
        if (n < 5) return null;
        double mu = u.Average(), mv = v.Average();
        double suu = 0, suv = 0, svv = 0, su = 0, sv = 0, suz = 0, svz = 0, sz = 0;
        for (var k = 0; k < n; k++)
        {
            double x = u[k] - mu, y = v[k] - mv, z = x * x + y * y;
            suu += x * x; suv += x * y; svv += y * y; su += x; sv += y; suz += x * z; svz += y * z; sz += z;
        }
        if (Solve3(suu, suv, su, suv, svv, sv, su, sv, n, -suz, -svz, -sz) is not { } dEF) return null;
        double cx = -dEF.A / 2, cy = -dEF.B / 2;
        var r2 = cx * cx + cy * cy - dEF.C;
        if (r2 <= 0) return null;
        var r = Math.Sqrt(r2);
        for (var it = 0; it < 12; it++)
        {
            double a11 = 0, a12 = 0, a13 = 0, a22 = 0, a23 = 0, a33 = 0, b1 = 0, b2 = 0, b3 = 0;
            for (var k = 0; k < n; k++)
            {
                double dx = u[k] - mu - cx, dy = v[k] - mv - cy, d = Math.Sqrt(dx * dx + dy * dy);
                if (d < 1e-12) continue;
                double jx = -dx / d, jy = -dy / d, jr = -1, res = d - r;
                a11 += jx * jx; a12 += jx * jy; a13 += jx * jr; a22 += jy * jy; a23 += jy * jr; a33 += jr * jr;
                b1 -= jx * res; b2 -= jy * res; b3 -= jr * res;
            }
            if (Solve3(a11, a12, a13, a12, a22, a23, a13, a23, a33, b1, b2, b3) is not { } step) break;
            cx += step.A; cy += step.B; r += step.C;
            if (Math.Abs(step.A) + Math.Abs(step.B) + Math.Abs(step.C) < 1e-7) break;
        }
        return r > 0 && double.IsFinite(r) ? (cx + mu, cy + mv, r) : null;
    }

    static (double A, double B, double C)? Solve3(double a11, double a12, double a13, double a21, double a22, double a23, double a31, double a32, double a33, double b1, double b2, double b3)
    {
        var det = a11 * (a22 * a33 - a23 * a32) - a12 * (a21 * a33 - a23 * a31) + a13 * (a21 * a32 - a22 * a31);
        if (Math.Abs(det) < 1e-18) return null;
        var x = (b1 * (a22 * a33 - a23 * a32) - a12 * (b2 * a33 - a23 * b3) + a13 * (b2 * a32 - a22 * b3)) / det;
        var y = (a11 * (b2 * a33 - a23 * b3) - b1 * (a21 * a33 - a23 * a31) + a13 * (a21 * b3 - b2 * a31)) / det;
        var z = (a11 * (a22 * b3 - b2 * a32) - a12 * (a21 * b3 - b2 * a31) + b1 * (a21 * a32 - a22 * a31)) / det;
        return (x, y, z);
    }

    /// <summary>Whether most of the points lie on a large plane found (within 2 cm of it and within its extent): a room's edge, not a pipe.</summary>
    static bool OnPlanes(ScanPoints s, int[] pts, List<ScanPlanes.Plane> big)
    {
        var on = 0;
        foreach (var j in pts)
        {
            var (x, y, z) = s.P(j);
            foreach (var p in big)
            {
                if (Math.Abs(p.Distance(x, y, z)) > 0.02) continue;
                double dx = x - p.Cx, dy = y - p.Cy, dz = z - p.Cz;
                double u = dx * p.U.X + dy * p.U.Y + dz * p.U.Z, v = dx * p.V.X + dy * p.V.Y + dz * p.V.Z;
                if (u < p.UMin - 0.03 || u > p.UMax + 0.03 || v < p.VMin - 0.03 || v > p.VMax + 0.03) continue;
                on++;
                break;
            }
        }
        return on > 0.5 * pts.Length;
    }

    /// <summary>Round columns (vertical cylinders at least 15 cm across and 1.5 m tall) and pipes (the others).</summary>
    static (List<Column> Columns, List<Pipe> Pipes) Classify(List<Cyl> cyls, List<Level> levels, Options o)
    {
        var columns = new List<Column>();
        var pipes = new List<Pipe>();
        foreach (var c in cyls)
        {
            var (ax, ay, az) = c.Axis;
            (double X, double Y, double Z) P(double t) => (c.C.X + ax * t, c.C.Y + ay * t, c.C.Z + az * t);
            var conf = Math.Round(Math.Clamp(0.55 + 0.35 * Math.Min(1, (c.Arc - 120) / 180) + (c.P95 <= 0.01 ? 0.05 : 0), 0, 0.95), 2);
            var vertical = Math.Abs(az) >= Math.Cos(5 * Math.PI / 180);
            if (vertical && 2 * c.R >= 0.15 && c.T1 - c.T0 >= 1.5 && o.Columns)
            {
                var notes = new List<string>();
                var (lo, hi) = (P(c.T0), P(c.T1));
                var (bas, top) = Heights(levels, lo.Z, hi.Z, lo.Z, hi.Z, notes);
                if (c.Arc < 300) notes.Add($"{c.Arc:0}° of its circle scanned (it stands against something, or was seen from one side).");
                columns.Add(new Column
                {
                    X = c.C.X, Y = c.C.Y, Round = true, Width = 2 * c.R, Depth = 2 * c.R, Base = bas, Top = top, Faces = 1, Arc = c.Arc,
                    Points = c.Points.Length, Mean = c.Mean, P95 = c.P95, Confidence = conf, Notes = notes,
                });
            }
            else if (!(vertical && 2 * c.R >= 0.15 && c.T1 - c.T0 >= 1.5) && o.Pipes)
            {
                var notes = new List<string>();
                if (c.Arc < 360) notes.Add($"{c.Arc:0}° of its circle scanned.");
                var (p0, p1) = (P(c.T0), P(c.T1));
                if (p1.Z < p0.Z) (p0, p1) = (p1, p0);
                var pipe = new Pipe { P0 = p0, P1 = p1, Diameter = 2 * c.R, Arc = c.Arc, Points = c.Points.Length, Mean = c.Mean, P95 = c.P95, Confidence = conf, Notes = notes };
                if (pipe.Vertical) notes.Add("Vertical (a riser): it is not drawn as a run from the scan yet.");
                pipes.Add(pipe);
            }
        }
        return (columns, [.. pipes.OrderByDescending(p => p.Length).ThenBy(p => p.P0.X).ThenBy(p => p.P0.Y)]);
    }

    // ---- Boxes: rectangular columns, beams and ducts ----

    /// <summary>Rectangular columns: two narrow vertical faces face to face, one or two faces across their ends, nothing inside.</summary>
    static List<Column> FindRectColumns(ScanPoints s, PlanGrid grid, List<ScanPlanes.Plane> planes, List<Level> levels)
    {
        var faces = planes.Where(p => p.Vertical).Select(p => FaceOf(s, p)).Where(f => f.Length >= 0.08 && f.Length <= 1.2 && f.Height >= 1.2).ToList();
        var cosP = Math.Cos(2 * Math.PI / 180);
        var sinQ = Math.Sin(3 * Math.PI / 180);
        var found = new List<Column>();
        for (var i = 0; i < faces.Count; i++)
            for (var j = i + 1; j < faces.Count; j++)
            {
                Face a = faces[i], b = faces[j];
                var dot = a.Nx * b.Nx + a.Ny * b.Ny;
                if (Math.Abs(dot) < cosP) continue;
                var bc = Math.Sign(dot) * b.C;
                var gap = Math.Abs(bc - a.C);
                if (gap < 0.08 || gap > 1.2) continue;
                var (b0, b1) = ExtentAlong(b, a);
                var ov = Math.Min(a.S1, b1) - Math.Max(a.S0, b0);
                if (ov < 0.7 * Math.Max(a.Length, b1 - b0)) continue;
                double z0 = Math.Max(a.Z0, b.Z0), z1 = Math.Min(a.Z1, b.Z1);
                if (z1 - z0 < 1.2) continue;
                double s0 = Math.Min(a.S0, b0), s1 = Math.Max(a.S1, b1), d0 = Math.Min(a.C, bc), d1 = Math.Max(a.C, bc);
                // Faces across their ends: perpendicular, on the line s0 or s1, spanning the gap.
                double? lo = null, hi = null;
                var ends = new List<Face>();
                foreach (var f in faces)
                {
                    if (f == a || f == b) continue;
                    var fd = f.Nx * a.Tx + f.Ny * a.Ty;
                    if (Math.Abs(f.Nx * a.Nx + f.Ny * a.Ny) > sinQ) continue;
                    var line = Math.Sign(fd) * f.C;
                    double fx0 = f.Nx * f.C + f.Tx * f.S0, fy0 = f.Ny * f.C + f.Ty * f.S0, fx1 = f.Nx * f.C + f.Tx * f.S1, fy1 = f.Ny * f.C + f.Ty * f.S1;
                    double n0 = Math.Min(a.Nx * fx0 + a.Ny * fy0, a.Nx * fx1 + a.Ny * fy1), n1 = Math.Max(a.Nx * fx0 + a.Ny * fy0, a.Nx * fx1 + a.Ny * fy1);
                    if (Math.Min(n1, d1) - Math.Max(n0, d0) < 0.7 * gap || Math.Min(f.Z1, z1) - Math.Max(f.Z0, z0) < 1.0) continue;
                    if (Math.Abs(line - s0) <= 0.04 && lo == null) { lo = line; ends.Add(f); }
                    else if (Math.Abs(line - s1) <= 0.04 && hi == null) { hi = line; ends.Add(f); }
                }
                if (ends.Count == 0) continue;
                double t0 = lo ?? s0, t1 = hi ?? s1, w = t1 - t0;
                if (w < 0.08 || Math.Max(w, gap) > 1.0 || Math.Max(w, gap) > 3 * Math.Min(w, gap)) continue;
                // Nothing inside: a column is solid, a recess or a cupboard seen from inside is not.
                var inside = grid.Count(a.Nx, a.Ny, t0 + 0.03, t1 - 0.03, d0 + 0.03, d1 - 0.03, z0 + 0.1, z1 - 0.1);
                if (inside > 10) continue;
                double tm = (t0 + t1) / 2, dm = (d0 + d1) / 2;
                var all = new List<Face> { a, b };
                all.AddRange(ends);
                var pts = all.Sum(f => f.Points);
                var notes = new List<string>();
                var zLo = all.Min(f => f.Z0);
                var zHi = all.Max(f => f.Z1);
                var (bas, top) = Heights(levels, zLo, zHi, zLo, zHi, notes);
                if (all.Count == 3) notes.Add("Three of its faces scanned: the fourth is where the other two end.");
                var p95 = all.Max(f => f.P95);
                found.Add(new Column
                {
                    X = a.Nx * dm + a.Tx * tm, Y = a.Ny * dm + a.Ty * tm, Width = w, Depth = gap, Rotation = Math.Atan2(a.Ty, a.Tx),
                    Base = bas, Top = top, Faces = all.Count, Planes = [.. all.Select(f => f.Plane).Order()], Points = pts,
                    Mean = all.Sum(f => f.Mean * f.Points) / pts, P95 = p95,
                    Confidence = Math.Round((all.Count == 4 ? 0.9 : 0.7) * (p95 <= 0.01 ? 1 : p95 <= 0.02 ? 0.9 : 0.75), 2), Notes = notes,
                });
            }
        // The same column found from each of its pairs: kept once, with the most faces.
        var kept = new List<Column>();
        foreach (var c in found.OrderByDescending(c => c.Faces).ThenByDescending(c => c.Points).ThenBy(c => c.X).ThenBy(c => c.Y))
            if (!kept.Any(k => k.Planes.Intersect(c.Planes).Count() >= 2 || Math.Sqrt((k.X - c.X) * (k.X - c.X) + (k.Y - c.Y) * (k.Y - c.Y)) < 0.1)) kept.Add(c);
        return kept;
    }

    /// <summary>A plane's points in plan along its longer direction: their middle, that direction, their extent along it (a) and across (b), their height.</summary>
    static (double Cx, double Cy, double Dx, double Dy, double A0, double A1, double B0, double B1) PlanExtent(ScanPoints s, int[] pts)
    {
        double mx = 0, my = 0;
        foreach (var j in pts) { mx += s.Xyz[3 * j]; my += s.Xyz[3 * j + 1]; }
        mx /= pts.Length; my /= pts.Length;
        double xx = 0, xy = 0, yy = 0;
        foreach (var j in pts) { double dx = s.Xyz[3 * j] - mx, dy = s.Xyz[3 * j + 1] - my; xx += dx * dx; xy += dx * dy; yy += dy * dy; }
        var th = 0.5 * Math.Atan2(2 * xy, xx - yy);
        double ux = Math.Cos(th), uy = Math.Sin(th);
        if (ux < -1e-9 || (Math.Abs(ux) <= 1e-9 && uy < 0)) { ux = -ux; uy = -uy; }
        double a0 = double.MaxValue, a1 = double.MinValue, b0 = double.MaxValue, b1 = double.MinValue;
        foreach (var j in pts)
        {
            double dx = s.Xyz[3 * j] - mx, dy = s.Xyz[3 * j + 1] - my;
            double a = dx * ux + dy * uy, b = -dx * uy + dy * ux;
            a0 = Math.Min(a0, a); a1 = Math.Max(a1, a); b0 = Math.Min(b0, b); b1 = Math.Max(b1, b);
        }
        return (mx, my, ux, uy, a0, a1, b0, b1);
    }

    /// <summary>
    /// Beams and rectangular ducts: a long narrow soffit (a horizontal face no level took) with a vertical face rising from its
    /// edge; a beam when they reach a ceiling found, a duct when both its sides stop under the ceiling.
    /// </summary>
    static List<Bar> FindBars(ScanPoints s, List<ScanPlanes.Plane> planes, List<Level> levels, Options o)
    {
        var inLevel = levels.SelectMany(l => l.Planes).ToHashSet();
        var vertical = planes.Where(p => p.Vertical).Select(p => FaceOf(s, p)).ToList();
        var cosQ = Math.Cos(3 * Math.PI / 180);
        var bars = new List<Bar>();
        foreach (var h in planes.Where(p => p.Horizontal && !inLevel.Contains(p.Id)))
        {
            var e = PlanExtent(s, h.Points);
            double len = e.A1 - e.A0, wid = e.B1 - e.B0;
            if (len < 0.8 || wid < 0.08 || wid > 1.2 || len < 2.5 * wid) continue;
            var zb = h.Cz;
            // Across the soffit, left of its direction.
            double qx = -e.Dy, qy = e.Dx;
            var sides = new List<(Face F, double B)>();
            foreach (var f in vertical)
            {
                var fd = f.Nx * qx + f.Ny * qy;
                if (Math.Abs(fd) < cosQ) continue;
                var b = Math.Sign(fd) * f.C - (e.Cx * qx + e.Cy * qy);
                if (Math.Abs(b - e.B0) > 0.04 && Math.Abs(b - e.B1) > 0.04) continue;
                if (Math.Abs(f.Z0 - zb) > 0.06 || f.Z1 < zb + 0.06) continue;
                double fx0 = f.Nx * f.C + f.Tx * f.S0 - e.Cx, fy0 = f.Ny * f.C + f.Ty * f.S0 - e.Cy, fx1 = f.Nx * f.C + f.Tx * f.S1 - e.Cx, fy1 = f.Ny * f.C + f.Ty * f.S1 - e.Cy;
                double a0 = Math.Min(fx0 * e.Dx + fy0 * e.Dy, fx1 * e.Dx + fy1 * e.Dy), a1 = Math.Max(fx0 * e.Dx + fy0 * e.Dy, fx1 * e.Dx + fy1 * e.Dy);
                if (Math.Min(a1, e.A1) - Math.Max(a0, e.A0) < 0.5 * len) continue;
                if (sides.Any(x => Math.Abs(x.B - b) < 0.04)) continue;
                sides.Add((f, b));
            }
            if (sides.Count == 0) continue;
            var zTop = sides.Max(x => x.F.Z1);
            var ceiling = LevelNear(levels, zTop, "ceiling", 0.06);
            var duct = ceiling == null;
            if (duct && (sides.Count < 2 || !o.Ducts)) continue;
            if (!duct && !o.Beams) continue;
            var top = ceiling ?? zTop;
            var depth = top - zb;
            if (depth < 0.08 || depth > (duct ? 1.0 : 1.5)) continue;
            double bLo, bHi;
            if (sides.Count >= 2) { bLo = sides.Min(x => x.B); bHi = sides.Max(x => x.B); }
            else { bLo = e.B0; bHi = e.B1; }
            var width = bHi - bLo;
            if (width < 0.08) continue;
            var bm = (bLo + bHi) / 2;
            double ox = e.Cx + qx * bm, oy = e.Cy + qy * bm;
            var notes = new List<string>();
            if (sides.Count == 1) notes.Add("One side scanned: its width is its underside's.");
            if (duct) notes.Add($"Its top {(LevelNear(levels, zTop, "ceiling", 1.0) is { } c ? $"{(c - zTop) * 100:0} cm under the ceiling" : "under no ceiling found")}: a duct, not a beam.");
            var planesUsed = new List<int> { h.Id };
            planesUsed.AddRange(sides.Select(x => x.F.Plane));
            var pts = h.Points.Length + sides.Sum(x => x.F.Points);
            var p95 = Math.Max(h.P95, sides.Max(x => x.F.P95));
            bars.Add(new Bar
            {
                Duct = duct, A = (ox + e.Dx * e.A0, oy + e.Dy * e.A0), B = (ox + e.Dx * e.A1, oy + e.Dy * e.A1), Width = width, Bottom = zb, Top = top,
                Sides = sides.Count, Planes = [.. planesUsed.Order()], Points = pts,
                Mean = (h.Mean * h.Points.Length + sides.Sum(x => x.F.Mean * x.F.Points)) / pts, P95 = p95,
                Confidence = Math.Round((sides.Count >= 2 ? 0.85 : 0.65) * (p95 <= 0.01 ? 1 : p95 <= 0.02 ? 0.9 : 0.75), 2), Notes = notes,
            });
        }
        // A soffit broken in two (a light, a gap in the scan): one bar along one axis, one size, merged.
        var merged = true;
        while (merged)
        {
            merged = false;
            for (var i = 0; i < bars.Count && !merged; i++)
                for (var j = i + 1; j < bars.Count && !merged; j++)
                {
                    Bar a = bars[i], b = bars[j];
                    if (a.Duct != b.Duct || Math.Abs(a.Width - b.Width) > 0.02 || Math.Abs(a.Bottom - b.Bottom) > 0.02) continue;
                    double ux = (a.B.X - a.A.X) / a.Length, uy = (a.B.Y - a.A.Y) / a.Length;
                    double vx = (b.B.X - b.A.X) / b.Length, vy = (b.B.Y - b.A.Y) / b.Length;
                    if (Math.Abs(ux * vx + uy * vy) < cosQ) continue;
                    double Off((double X, double Y) p) => -(p.X - a.A.X) * uy + (p.Y - a.A.Y) * ux;
                    if (Math.Abs(Off(b.A)) > 0.02 || Math.Abs(Off(b.B)) > 0.02) continue;
                    double Al((double X, double Y) p) => (p.X - a.A.X) * ux + (p.Y - a.A.Y) * uy;
                    double lo = Math.Min(0, Math.Min(Al(b.A), Al(b.B))), hi = Math.Max(a.Length, Math.Max(Al(b.A), Al(b.B)));
                    if (Math.Min(Al(b.A), Al(b.B)) > a.Length + 0.6 || Math.Max(Al(b.A), Al(b.B)) < -0.6) continue;
                    var pts = a.Points + b.Points;
                    bars[i] = a with
                    {
                        A = (a.A.X + ux * lo, a.A.Y + uy * lo), B = (a.A.X + ux * hi, a.A.Y + uy * hi), Sides = Math.Max(a.Sides, b.Sides),
                        Planes = [.. a.Planes.Union(b.Planes).Order()], Points = pts, Mean = (a.Mean * a.Points + b.Mean * b.Points) / pts, P95 = Math.Max(a.P95, b.P95),
                        Confidence = Math.Max(a.Confidence, b.Confidence),
                    };
                    bars.RemoveAt(j);
                    merged = true;
                }
        }
        return [.. bars.OrderByDescending(b => b.Length).ThenBy(b => b.A.X).ThenBy(b => b.A.Y)];
    }

    // ---- Stairs and ramps ----

    sealed record Patch(int[] Points, double Z, double Cx, double Cy, double Area, double Spread);

    /// <summary>
    /// Straight flights: the points facing up that no floor or ceiling took, grouped into flat patches (5 × 5 × 3 cm cells,
    /// touching), chained lowest first while each steps on as the others do.
    /// </summary>
    static List<Stair> FindStairs(ScanPoints s, List<ScanPlanes.Plane> planes, List<Level> levels)
    {
        var onLevel = new bool[s.Count];
        foreach (var l in levels) foreach (var id in l.Planes) foreach (var j in planes[id].Points) onLevel[j] = true;
        var cosH = Math.Cos(12 * Math.PI / 180);
        var cells = new Dictionary<(int, int, int), List<int>>();
        for (var i = 0; i < s.Count; i++)
        {
            if (onLevel[i] || Math.Abs(s.Normals[3 * i + 2]) < cosH) continue;
            var (x, y, z) = s.P(i);
            var k = ((int)Math.Floor(x / 0.05), (int)Math.Floor(y / 0.05), (int)Math.Floor(z / 0.03));
            if (!cells.TryGetValue(k, out var l)) cells[k] = l = [];
            l.Add(i);
        }
        var label = new Dictionary<(int, int, int), int>();
        var patches = new List<Patch>();
        foreach (var start in cells.Keys.OrderBy(k => k.Item3).ThenBy(k => k.Item1).ThenBy(k => k.Item2))
        {
            if (label.ContainsKey(start)) continue;
            var members = new List<(int, int, int)>();
            var stack = new Stack<(int, int, int)>();
            stack.Push(start);
            label[start] = patches.Count;
            while (stack.Count > 0)
            {
                var c = stack.Pop();
                members.Add(c);
                for (var di = -1; di <= 1; di++)
                    for (var dj = -1; dj <= 1; dj++)
                        for (var dk = -1; dk <= 1; dk++)
                        {
                            var nb = (c.Item1 + di, c.Item2 + dj, c.Item3 + dk);
                            if (cells.ContainsKey(nb) && !label.ContainsKey(nb)) { label[nb] = patches.Count; stack.Push(nb); }
                        }
            }
            var pts = members.SelectMany(m => cells[m]).Order().ToArray();
            var zs = pts.Select(j => (double)s.Xyz[3 * j + 2]).Order().ToArray();
            var plan = members.Select(m => (m.Item1, m.Item2)).Distinct().Count();
            patches.Add(new Patch(pts, zs[zs.Length / 2], pts.Average(j => (double)s.Xyz[3 * j]), pts.Average(j => (double)s.Xyz[3 * j + 1]), plan * 0.0025,
                zs[(int)(0.95 * (zs.Length - 1))] - zs[(int)(0.05 * (zs.Length - 1))]));
        }
        var steps = patches.Where(p => p.Points.Length >= 30 && p.Area >= 0.06 && p.Area <= 6 && p.Spread <= 0.04).OrderBy(p => p.Z).ThenBy(p => p.Cx).ThenBy(p => p.Cy).ToList();
        var used = new HashSet<Patch>();
        var stairs = new List<Stair>();
        foreach (var first in steps)
        {
            if (used.Contains(first)) continue;
            var chain = new List<Patch> { first };
            double rise = 0, gx = 0, gy = 0;
            while (true)
            {
                var cur = chain[^1];
                Patch? best = null;
                var bestScore = double.MaxValue;
                foreach (var q in steps)
                {
                    if (used.Contains(q) || chain.Contains(q)) continue;
                    var dz = q.Z - cur.Z;
                    if (dz < 0.10 || dz > 0.23) continue;
                    double dx = q.Cx - cur.Cx, dy = q.Cy - cur.Cy, d = Math.Sqrt(dx * dx + dy * dy);
                    if (d < 0.18 || d > 0.5) continue;
                    double score;
                    if (chain.Count >= 2)
                    {
                        var off = Math.Sqrt((dx - gx) * (dx - gx) + (dy - gy) * (dy - gy));
                        if (Math.Abs(dz - rise) > 0.025 || off > 0.06) continue;
                        score = Math.Abs(dz - rise) + off;
                    }
                    else score = d;
                    if (score < bestScore) { bestScore = score; best = q; }
                }
                if (best == null) break;
                chain.Add(best);
                var n = chain.Count - 1;
                rise = (chain[^1].Z - chain[0].Z) / n;
                gx = (chain[^1].Cx - chain[0].Cx) / n;
                gy = (chain[^1].Cy - chain[0].Cy) / n;
            }
            if (chain.Count < 3) continue;
            var stair = Flight(s, chain, steps, levels);
            if (stair == null) continue;
            foreach (var p in chain) used.Add(p);
            stairs.Add(stair);
        }
        return stairs;
    }

    /// <summary>A chain of treads as a straight flight: its numbers measured, its regularity checked; null when irregular.</summary>
    static Stair? Flight(ScanPoints s, List<Patch> chain, List<Patch> steps, List<Level> levels)
    {
        var n = chain.Count;
        var dzs = Enumerable.Range(1, n - 1).Select(k => chain[k].Z - chain[k - 1].Z).ToList();
        double gx = (chain[^1].Cx - chain[0].Cx) / (n - 1), gy = (chain[^1].Cy - chain[0].Cy) / (n - 1);
        var going = Math.Sqrt(gx * gx + gy * gy);
        double ux = gx / going, uy = gy / going;
        // Square to the treads' long edges when they are clearly wider than deep: their centres alone tilt it by a degree.
        double sx = 0, sy = 0;
        foreach (var p in chain)
        {
            var e = PlanExtent(s, p.Points);
            if (e.A1 - e.A0 < 1.5 * (e.B1 - e.B0)) { sx = sy = 0; break; }
            // Across the tread, turned the way the flight climbs.
            double cx = -e.Dy, cy = e.Dx;
            if (cx * ux + cy * uy < 0) { cx = -cx; cy = -cy; }
            sx += cx * p.Points.Length; sy += cy * p.Points.Length;
        }
        var sl = Math.Sqrt(sx * sx + sy * sy);
        if (sl > 0 && (sx * ux + sy * uy) / sl > Math.Cos(5 * Math.PI / 180)) { ux = sx / sl; uy = sy / sl; }
        double qx = -uy, qy = ux;
        var gos = Enumerable.Range(1, n - 1).Select(k => (chain[k].Cx - chain[k - 1].Cx) * ux + (chain[k].Cy - chain[k - 1].Cy) * uy).ToList();
        var rise = dzs.Average();
        double Sd(List<double> v) { var m = v.Average(); return Math.Sqrt(v.Sum(x => (x - m) * (x - m)) / v.Count); }
        if (Sd(dzs) > 0.015 || Sd(gos) > 0.03) return null;
        // Each tread's extent along the flight and across it, from a point of the first: its own points' box, then grown by every
        // point of the zone in its height band (within 1.2 cm) up to 3 cm past it: the edges, whose normals turn, and the risers'
        // tops at its nosing, which its patch left out.
        double ox = chain[0].Cx, oy = chain[0].Cy;
        var box = new (double A0, double A1, double B0, double B1)[n];
        var res = new List<double>();
        for (var k = 0; k < n; k++)
        {
            double a0 = double.MaxValue, a1 = double.MinValue, b0 = double.MaxValue, b1 = double.MinValue;
            foreach (var j in chain[k].Points)
            {
                double dx = s.Xyz[3 * j] - ox, dy = s.Xyz[3 * j + 1] - oy;
                double a = dx * ux + dy * uy, b = dx * qx + dy * qy;
                a0 = Math.Min(a0, a); a1 = Math.Max(a1, a); b0 = Math.Min(b0, b); b1 = Math.Max(b1, b);
                res.Add(s.Xyz[3 * j + 2] - chain[k].Z);
            }
            box[k] = (a0, a1, b0, b1);
        }
        var grown = box.ToArray();
        for (var i = 0; i < s.Count; i++)
        {
            var z = s.Xyz[3 * i + 2];
            for (var k = 0; k < n; k++)
            {
                if (Math.Abs(z - chain[k].Z) > 0.012) continue;
                double dx = s.Xyz[3 * i] - ox, dy = s.Xyz[3 * i + 1] - oy;
                double a = dx * ux + dy * uy, b = dx * qx + dy * qy;
                var (a0, a1, b0, b1) = box[k];
                // Along the flight only by points across its own width, across it only by points along its own going (a wall
                // beside the stair grows neither its going nor its foot).
                var g = grown[k];
                if (b >= b0 && b <= b1 && a >= a0 - 0.03 && a <= a1 + 0.03) g = (Math.Min(g.A0, a), Math.Max(g.A1, a), g.B0, g.B1);
                if (a >= a0 && a <= a1 && b >= b0 - 0.03 && b <= b1 + 0.03) g = (g.A0, g.A1, Math.Min(g.B0, b), Math.Max(g.B1, b));
                grown[k] = g;
            }
        }
        var widths = grown.Select(g => g.B1 - g.B0).ToList();
        var mids = grown.Select(g => (g.B0 + g.B1) / 2).ToList();
        var firstStart = grown[0].A0;
        widths.Sort();
        mids.Sort();
        var width = widths[widths.Count / 2];
        if (width < 0.5) return null;
        var mid = mids[mids.Count / 2];
        var (mean, p95) = Stats(res);
        var bas = chain[0].Z - rise;
        var top = chain[^1].Z + rise;
        var notes = new List<string>();
        var floorAtFoot = LevelNear(levels, bas, "floor", 0.04) != null;
        if (!floorAtFoot) notes.Add("No floor found at its foot: its base is one riser under its first tread.");
        // What it arrives at: a floor found, or a flat patch a riser over the last tread, beyond it.
        var last = chain[^1];
        var landing = steps.FirstOrDefault(p => !chain.Contains(p) && Math.Abs(p.Z - top) <= 0.03 && (p.Cx - last.Cx) * ux + (p.Cy - last.Cy) * uy > 0.1);
        var floorAtTop = LevelNear(levels, top, "floor", 0.04) != null;
        if (!floorAtTop && landing == null) notes.Add("Nothing found at its top: it is taken to arrive one riser over its last tread.");
        if (landing != null) notes.Add($"A landing at its top ({landing.Area:0.0} m²).");
        notes.Add("A straight flight; a turn or a landing between flights ends it (each flight a stair of its own).");
        var risers = n + 1;
        var foot = (ox + ux * firstStart + qx * mid, oy + uy * firstStart + qy * mid);
        var conf = Math.Round(Math.Clamp((0.55 + 0.04 * n) * (floorAtFoot ? 1 : 0.9) * (floorAtTop || landing != null ? 1 : 0.9), 0, 0.95), 2);
        return new Stair
        {
            Foot = foot, Direction = (ux, uy), Width = width, Risers = risers, RiserHeight = rise, Going = gos.Average(), Run = gos.Average() * (risers - 1),
            Base = bas, Top = top, FloorAtFoot = floorAtFoot, FloorAtTop = floorAtTop, LandingAtTop = landing != null,
            Points = chain.Sum(p => p.Points.Length), Mean = mean, P95 = p95, Confidence = conf, Notes = notes,
        };
    }

    /// <summary>Whether a plane slopes (2° or more, its outline 10 cm or more from its lowest to its highest): a ramp's, never a level's.</summary>
    static bool Sloped(ScanPlanes.Plane p)
    {
        if (Math.Abs(p.Nz) > Math.Cos(2 * Math.PI / 180) || p.Outline.Count == 0) return false;
        var zs = p.Outline.Select(c => p.At(c.U, c.V).Z).ToList();
        return zs.Max() - zs.Min() >= 0.1;
    }

    /// <summary>Ramps: planes sloping from 2° to 1:8, 0.6–5 m wide and at least 0.6 m² large, with a floor found at one end at least.</summary>
    static List<Stair> FindRamps(ScanPoints s, List<ScanPlanes.Plane> planes, List<Level> levels)
    {
        var ramps = new List<Stair>();
        foreach (var p in planes)
        {
            var tilt = Math.Acos(Math.Min(1, Math.Abs(p.Nz))) * 180 / Math.PI;
            if (tilt < 2 || tilt > 15 || p.Area < 0.6 || !Sloped(p)) continue;
            var nz = p.Nz < 0 ? -p.Nz : p.Nz;
            var sg = p.Nz < 0 ? -1 : 1;
            double gx = -sg * p.Nx / nz, gy = -sg * p.Ny / nz, slope = Math.Sqrt(gx * gx + gy * gy);
            double ux = gx / slope, uy = gy / slope, qx = -uy, qy = ux;
            double a0 = double.MaxValue, a1 = double.MinValue, b0 = double.MaxValue, b1 = double.MinValue;
            foreach (var j in p.Points)
            {
                double x = s.Xyz[3 * j] - p.Cx, y = s.Xyz[3 * j + 1] - p.Cy;
                double a = x * ux + y * uy, b = x * qx + y * qy;
                a0 = Math.Min(a0, a); a1 = Math.Max(a1, a); b0 = Math.Min(b0, b); b1 = Math.Max(b1, b);
            }
            var width = b1 - b0;
            // Walkable: at most 1:8, 0.6–5 m wide (a roof's pitch or a sloping lawn is none).
            if (width < 0.6 || width > 5 || a1 - a0 < 0.6 || slope > 0.125) continue;
            double Z(double a, double b) { double x = p.Cx + ux * a + qx * b, y = p.Cy + uy * a + qy * b; return (p.D - p.Nx * x - p.Ny * y) / p.Nz; }
            var bm = (b0 + b1) / 2;
            double bas = Z(a0, bm), top = Z(a1, bm);
            var notes = new List<string> { $"Slopes {slope * 100:0.0} % ({tilt:0.0}°)." };
            // Its ends carried to the floors it meets: where it runs within a plane's distance of a floor, the floor took its points.
            var footFloor = LevelNear(levels, bas, "floor", 0.05);
            var topFloor = LevelNear(levels, top, "floor", 0.05);
            if (footFloor is { } ff && ff < bas) { a0 -= (bas - ff) / slope; bas = ff; }
            if (topFloor is { } tf && tf > top) { a1 += (tf - top) / slope; top = tf; }
            bool floorAtFoot = footFloor != null, floorAtTop = topFloor != null;
            // It leads from a floor or to one.
            if (!floorAtFoot && !floorAtTop) continue;
            ramps.Add(new Stair
            {
                Ramp = true, Foot = (p.Cx + ux * a0 + qx * bm, p.Cy + uy * a0 + qy * bm), Direction = (ux, uy), Width = width, Run = a1 - a0, Slope = slope,
                Base = bas, Top = top, FloorAtFoot = floorAtFoot, FloorAtTop = floorAtTop, Points = p.Points.Length, Mean = p.Mean, P95 = p.P95,
                Confidence = Math.Round((0.6 + 0.3 * Math.Min(1, p.Area / 4)) * (p.P95 <= 0.01 ? 1 : 0.85), 2), Notes = notes,
            });
        }
        return ramps;
    }
}
