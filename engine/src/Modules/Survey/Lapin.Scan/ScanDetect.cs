namespace Lapin.Scan;

/// <summary>
/// Walls, slabs and levels in a zone of a scan (docs/plan-scan-to-bim.md, algorithms §1–4, stage S1), from its points alone:
/// <list type="number">
/// <item>the points thinned on a voxel and given normals (<see cref="ScanPoints"/>), planes found (<see cref="ScanPlanes"/>);</item>
/// <item><b>levels</b>: the horizontal planes grouped by height; each a floor (a slab's top) or a ceiling (a slab's bottom), told
/// by what lies over and under it in plan: a plane with another a slab's thickness (under 0.8 m) under it is a floor on that
/// slab, one with another a slab's thickness over it a ceiling; else the lowest of a stack is a floor and the highest a
/// ceiling, and one between follows the one under it (a floor, then a ceiling);</item>
/// <item><b>walls</b>: vertical planes paired face to face (parallel within 2°, 5–60 cm apart, overlapping in plan, and nothing
/// scanned between them, the floor's strip under them included: air between two faces has a floor, a wall has none), each pair a
/// wall's axis (half way), thickness (their distance) and height (to the levels it stands on and reaches); pairs along one axis
/// with one thickness merged (a long exterior face against the interior faces cross walls part). A single face with nothing
/// beyond it (the scan's edge) is an exterior wall seen from one side: its face is known, its thickness is the user's;</item>
/// <item><b>Manhattan</b> (optional): walls within <see cref="Options.ManhattanDegrees"/> of the building's two main directions
/// (the faces' angles modulo 90°, weighted by area) turned onto them about their middle;</item>
/// <item><b>slabs</b>: each floor with the ceiling under it (top and bottom measured), or alone (its top, the type's thickness),
/// and each ceiling with no floor over it (its bottom).</item>
/// </list>
/// Coordinates are the points' own (relative to the zone's origin). Deterministic.
/// </summary>
public static partial class ScanDetect
{
    public sealed record Options
    {
        public double Density { get; init; } = ScanPoints.DefaultDensity;
        public bool Walls { get; init; } = true;
        public bool Slabs { get; init; } = true;
        /// <summary>Doors, windows and bare openings in the walls found (stage S2): the walls are found for them even when not asked.</summary>
        public bool Openings { get; init; }
        /// <summary>Stage S4: round and rectangular columns, beams, pipes, rectangular ducts, stairs and ramps.</summary>
        public bool Columns { get; init; }
        public bool Beams { get; init; }
        public bool Pipes { get; init; }
        public bool Ducts { get; init; }
        public bool Stairs { get; init; }
        public bool Manhattan { get; init; }
        public double ManhattanDegrees { get; init; } = 5;
        public double MinThickness { get; init; } = 0.05;
        public double MaxThickness { get; init; } = 0.60;
        public double ParallelDegrees { get; init; } = 2;
        /// <summary>A plane's distance and region growing's (m): 1.5 and 2 cm at a 2 cm voxel.</summary>
        public double? Epsilon { get; init; }
        public int Seed { get; init; } = 1691;
    }

    public sealed record Level(double Z, string Kind, double Area, int Points, int[] Planes);

    /// <summary>A plane's line in plan: its unit normal (n), n·p = c, its direction t = (−ny, nx), its extent along t and in height.</summary>
    public sealed record Face(int Plane, double Nx, double Ny, double C, double S0, double S1, double Z0, double Z1, int Points, double Area, double Mean, double P95)
    {
        public double Tx => -Ny;
        public double Ty => Nx;
        public double Length => S1 - S0;
        public double Height => Z1 - Z0;
        public double Angle => Math.Atan2(Ty, Tx);
    }

    public sealed record Wall
    {
        /// <summary>The axis (a single face's: the face's line), from A to B, the exterior on the right.</summary>
        public (double X, double Y) A { get; init; }
        public (double X, double Y) B { get; init; }
        /// <summary>Measured between the faces; null for a face seen alone.</summary>
        public double? Thickness { get; init; }
        public double Base { get; init; }
        public double Top { get; init; }
        public double Height => Top - Base;
        /// <summary>A single face on the scan's edge: A–B is its face (the interior one), the wall lies to its right.</summary>
        public bool Single { get; init; }
        public int[] Planes { get; init; } = [];
        public int Points { get; init; }
        public double Mean { get; init; }
        public double P95 { get; init; }
        public double Confidence { get; init; }
        /// <summary>Degrees the wall was turned onto a main direction (Manhattan), 0 when not.</summary>
        public double Snapped { get; init; }
        public List<string> Notes { get; init; } = [];
        public double Length => Math.Sqrt((B.X - A.X) * (B.X - A.X) + (B.Y - A.Y) * (B.Y - A.Y));
    }

    public sealed record Slab
    {
        public List<(double X, double Y)> Outline { get; init; } = [];
        /// <summary>Its top (a floor seen) and its bottom (a ceiling seen); one of them at least.</summary>
        public double? Top { get; init; }
        public double? Bottom { get; init; }
        public double? Thickness => Top is { } t && Bottom is { } b ? t - b : null;
        public double Area { get; init; }
        public int[] Planes { get; init; } = [];
        public int Points { get; init; }
        public double Mean { get; init; }
        public double P95 { get; init; }
        public double Confidence { get; init; }
        public List<string> Notes { get; init; } = [];
    }

    public sealed record Result(ScanPoints Points, List<ScanPlanes.Plane> Planes, List<Level> Levels, List<Wall> Walls, List<Slab> Slabs, double? MainDirection, double Seconds)
    {
        /// <summary>The openings found in <see cref="Walls"/> (each names its wall by index); empty unless asked.</summary>
        public List<Opening> Openings { get; init; } = [];
        /// <summary>Stage S4, each empty unless asked: columns, beams and ducts (<see cref="Bar.Duct"/>), pipes, stairs and ramps (<see cref="Stair.Ramp"/>).</summary>
        public List<Column> Columns { get; init; } = [];
        public List<Bar> Bars { get; init; } = [];
        public List<Pipe> Pipes { get; init; } = [];
        public List<Stair> Stairs { get; init; } = [];
    }

    public static Result Run(float[] xyz, int count, Options? o = null, CancellationToken cancel = default)
    {
        o ??= new Options();
        var clock = System.Diagnostics.Stopwatch.StartNew();
        var s = ScanPoints.Of(xyz, count, o.Density);
        cancel.ThrowIfCancellationRequested();
        var eps = o.Epsilon ?? Math.Clamp(0.75 * o.Density, 0.008, 0.03);
        var planes = ScanPlanes.Detect(s, new ScanPlanes.Options
        {
            Epsilon = eps, Grow = Math.Max(eps, Math.Min(0.02, o.Density)), Cell = Math.Max(0.05, 3 * o.Density),
            // A quarter of a square metre at the voxel's density, never under 200 points.
            MinPoints = Math.Max(200, (int)(0.25 / (o.Density * o.Density))), Seed = o.Seed,
        }, cancel);
        var grid = new PlanGrid(s, 0.25);
        var levels = Levels(planes, out var kinds);
        var main = MainDirection(planes);
        var walls = o.Walls || o.Openings ? FindWalls(s, grid, planes, levels, o, eps, main) : [];
        // Stage S4: columns, beams, ducts and pipes; the walls their faces made (two faces of a column face to face) left out.
        var columns = new List<Column>();
        var bars = new List<Bar>();
        var pipes = new List<Pipe>();
        if (o.Columns || o.Pipes)
        {
            var (round, piped) = Classify(FindCylinders(s, planes, o with { Density = s.Density }, cancel), levels, o);
            columns.AddRange(round);
            pipes = piped;
        }
        if (o.Columns) columns.AddRange(FindRectColumns(s, grid, planes, levels));
        columns = [.. columns.OrderBy(c => c.Round ? 0 : 1).ThenBy(c => c.X).ThenBy(c => c.Y)];
        if (o.Beams || o.Ducts) bars = FindBars(s, planes, levels, o);
        var memberPlanes = columns.SelectMany(c => c.Planes).Concat(bars.SelectMany(b => b.Planes)).ToHashSet();
        if (memberPlanes.Count > 0) walls = [.. walls.Where(w => !w.Planes.All(memberPlanes.Contains))];
        cancel.ThrowIfCancellationRequested();
        var stairs = o.Stairs ? [.. FindStairs(s, planes, levels), .. FindRamps(s, planes, levels)] : new List<Stair>();
        // The openings are looked for in the walls as measured, before any is turned onto the main directions: each keeps its
        // place along its wall from the wall's start, which turning about the middle keeps.
        var openings = o.Openings ? FindOpenings(s, grid, walls, o, eps) : [];
        if (o.Manhattan && main is { } m) walls = [.. walls.Select(w => Snap(w, m, o.ManhattanDegrees))];
        var order = Enumerable.Range(0, walls.Count).OrderByDescending(i => walls[i].Length).ThenBy(i => walls[i].A.X).ThenBy(i => walls[i].A.Y).ToList();
        var at = new int[walls.Count];
        for (var k = 0; k < order.Count; k++) at[order[k]] = k;
        walls = [.. order.Select(i => walls[i])];
        openings = [.. openings.Select(x => x with { Wall = at[x.Wall] }).OrderBy(x => x.Wall).ThenBy(x => x.Along)];
        var slabs = o.Slabs ? FindSlabs(planes, kinds) : [];
        return new Result(s, planes, levels, walls, slabs, main, clock.Elapsed.TotalSeconds) { Openings = openings, Columns = columns, Bars = bars, Pipes = pipes, Stairs = stairs };
    }

    // ---- Levels ----

    static (double X0, double Y0, double X1, double Y1) PlanBox(ScanPlanes.Plane p)
    {
        double x0 = double.MaxValue, y0 = double.MaxValue, x1 = double.MinValue, y1 = double.MinValue;
        foreach (var (u, v) in p.Outline)
        {
            var (x, y, _) = p.At(u, v);
            x0 = Math.Min(x0, x); y0 = Math.Min(y0, y); x1 = Math.Max(x1, x); y1 = Math.Max(y1, y);
        }
        return (x0, y0, x1, y1);
    }

    /// <summary>The share of the smaller of two boxes the other covers.</summary>
    static double Overlap((double X0, double Y0, double X1, double Y1) a, (double X0, double Y0, double X1, double Y1) b)
    {
        var w = Math.Min(a.X1, b.X1) - Math.Max(a.X0, b.X0);
        var h = Math.Min(a.Y1, b.Y1) - Math.Max(a.Y0, b.Y0);
        if (w <= 0 || h <= 0) return 0;
        var small = Math.Min((a.X1 - a.X0) * (a.Y1 - a.Y0), (b.X1 - b.X0) * (b.Y1 - b.Y0));
        return small <= 0 ? 0 : w * h / small;
    }

    const double MinLevelArea = 0.5, SlabGap = 0.8;

    static List<Level> Levels(List<ScanPlanes.Plane> planes, out Dictionary<int, string> kindsOut)
    {
        var kinds = kindsOut = [];
        // A ramp's plane (sloping, though within 5° of level) is no level (stage S4).
        var flat = planes.Where(p => p.Horizontal && p.Area >= MinLevelArea && !Sloped(p)).OrderBy(p => p.Cz).ThenBy(p => p.Id).ToList();
        var boxes = flat.ToDictionary(p => p.Id, PlanBox);
        // Furniture and sills: a flat plane under a quarter of the largest one over or under it is no level.
        foreach (var p in flat)
            if (p.Area < 0.25 * flat.Where(q => Overlap(boxes[p.Id], boxes[q.Id]) > 0.2).Max(q => q.Area)) kinds[p.Id] = "other";
        var levelled = flat.Where(p => !kinds.ContainsKey(p.Id)).ToList();
        foreach (var p in levelled)
        {
            var under = levelled.Where(q => q.Cz < p.Cz - 0.03 && Overlap(boxes[p.Id], boxes[q.Id]) > 0.2).OrderByDescending(q => q.Cz).FirstOrDefault();
            var over = levelled.Where(q => q.Cz > p.Cz + 0.03 && Overlap(boxes[p.Id], boxes[q.Id]) > 0.2).OrderBy(q => q.Cz).FirstOrDefault();
            double below = under == null ? double.PositiveInfinity : p.Cz - under.Cz, above = over == null ? double.PositiveInfinity : over.Cz - p.Cz;
            kinds[p.Id] = below < SlabGap ? "floor"
                : above < SlabGap ? "ceiling"
                : under == null ? "floor"
                : over == null ? "ceiling"
                : kinds.GetValueOrDefault(under.Id) == "floor" ? "ceiling" : "floor";
        }
        var levels = new List<Level>();
        var group = new List<ScanPlanes.Plane>();
        void Close()
        {
            if (group.Count == 0) return;
            var pts = group.Sum(p => p.Points.Length);
            var z = group.Sum(p => p.Cz * p.Points.Length) / pts;
            var floor = group.Where(p => kinds[p.Id] == "floor").Sum(p => p.Area);
            var ceiling = group.Where(p => kinds[p.Id] == "ceiling").Sum(p => p.Area);
            levels.Add(new Level(z, floor >= ceiling ? "floor" : "ceiling", group.Sum(p => p.Area), pts, [.. group.Select(p => p.Id)]));
            group.Clear();
        }
        foreach (var p in levelled)
        {
            if (group.Count > 0 && p.Cz - group[^1].Cz > 0.03) Close();
            group.Add(p);
        }
        Close();
        return levels;
    }

    // ---- Main direction ----

    /// <summary>The building's main direction (radians, 0–π/2): the faces' angles modulo 90°, weighted by area, at its peak.</summary>
    static double? MainDirection(List<ScanPlanes.Plane> planes)
    {
        var hist = new double[90];
        var any = false;
        foreach (var p in planes.Where(p => p.Vertical))
        {
            var a = Math.Atan2(p.Ny, p.Nx) * 180 / Math.PI;
            var m = ((a % 90) + 90) % 90;
            hist[(int)Math.Floor(m) % 90] += p.Area;
            any = true;
        }
        if (!any) return null;
        var best = 0;
        var bestW = -1.0;
        for (var i = 0; i < 90; i++)
        {
            var w = 0.0;
            for (var k = -2; k <= 2; k++) w += hist[(i + k + 90) % 90];
            if (w > bestW) { bestW = w; best = i; }
        }
        // The weighted mean round the peak (as offsets from it, so the wrap at 90° is no matter).
        double sum = 0, sw = 0;
        foreach (var p in planes.Where(p => p.Vertical))
        {
            var a = Math.Atan2(p.Ny, p.Nx) * 180 / Math.PI;
            var d = ((a - (best + 0.5)) % 90 + 135) % 90 - 45;
            if (Math.Abs(d) <= 1.5) { sum += d * p.Area; sw += p.Area; }
        }
        var main = best + 0.5 + (sw > 0 ? sum / sw : 0);
        main = ((main % 90) + 90) % 90;
        return main * Math.PI / 180;
    }

    // ---- Walls ----

    static Face FaceOf(ScanPoints s, ScanPlanes.Plane p)
    {
        var h = Math.Sqrt(p.Nx * p.Nx + p.Ny * p.Ny);
        double nx = p.Nx / h, ny = p.Ny / h;
        double s0 = double.MaxValue, s1 = double.MinValue, z0 = double.MaxValue, z1 = double.MinValue, c = 0;
        foreach (var j in p.Points)
        {
            var (x, y, z) = s.P(j);
            var t = -ny * x + nx * y;
            s0 = Math.Min(s0, t); s1 = Math.Max(s1, t); z0 = Math.Min(z0, z); z1 = Math.Max(z1, z);
            c += nx * x + ny * y;
        }
        return new Face(p.Id, nx, ny, c / p.Points.Length, s0, s1, z0, z1, p.Points.Length, p.Area, p.Mean, p.P95);
    }

    /// <summary>The level nearest <paramref name="z"/> of a kind, within <paramref name="reach"/>; null when none.</summary>
    static double? LevelNear(List<Level> levels, double z, string kind, double reach) =>
        levels.Where(l => l.Kind == kind && Math.Abs(l.Z - z) <= reach && l.Area >= 1).OrderBy(l => Math.Abs(l.Z - z)).Select(l => (double?)l.Z).FirstOrDefault();

    sealed record Pair(Face A, Face B, double Gap, double S0, double S1);

    static List<Wall> FindWalls(ScanPoints s, PlanGrid grid, List<ScanPlanes.Plane> planes, List<Level> levels, Options o, double eps, double? main)
    {
        var faces = planes.Where(p => p.Vertical && p.UMax - p.UMin >= 0.3 && p.VMax - p.VMin >= 0.5).Select(p => FaceOf(s, p)).ToList();
        var cosP = Math.Cos(o.ParallelDegrees * Math.PI / 180);
        double cx = 0, cy = 0;
        for (var i = 0; i < s.Count; i++) { cx += s.Xyz[3 * i]; cy += s.Xyz[3 * i + 1]; }
        if (s.Count > 0) { cx /= s.Count; cy /= s.Count; }
        var perArea = 1 / (s.Density * s.Density);
        var covers = new Dictionary<int, FaceCover>();
        FaceCover CoverOf(Face f) => covers.TryGetValue(f.Plane, out var c) ? c : covers[f.Plane] = FaceCover.Of(s, grid, f.Nx, f.Ny, f.C, f.S0, f.S1, f.Z0, f.Z1, Math.Max(0.02, 1.5 * eps), Math.Max(0.04, 2 * o.Density));

        // A door's leaf or frame, a window's frame, sash or glass: a face standing in a larger parallel face's hole, within a wall's
        // thickness of it, fills an opening; it is no wall's face (it would pair with the wall's faces as a thin wall).
        faces = [.. faces.Where(f => !FillsAHole(f))];
        bool FillsAHole(Face f)
        {
            var own = planes.First(p => p.Id == f.Plane).Points;
            foreach (var g in faces)
            {
                if (g == f || g.Area < 1.5 * f.Area) continue;
                var dot = f.Nx * g.Nx + f.Ny * g.Ny;
                if (Math.Abs(dot) < cosP || Math.Abs(Math.Sign(dot) * f.C - g.C) > o.MaxThickness) continue;
                var (f0, f1) = ExtentAlong(f, g);
                if (f1 < g.S0 || f0 > g.S1 || f.Z1 < g.Z0 || f.Z0 > g.Z1) continue;
                var cover = CoverOf(g);
                var step = Math.Max(1, own.Length / 2000);
                int n = 0, inHole = 0;
                for (var k = 0; k < own.Length; k += step) { n++; if (cover.InHole(s, own[k])) inHole++; }
                if (inHole >= 0.6 * n) return true;
            }
            return false;
        }

        // Every pair that may be a wall's two faces.
        var pairs = new List<Pair>();
        for (var i = 0; i < faces.Count; i++)
            for (var j = i + 1; j < faces.Count; j++)
            {
                Face a = faces[i], b = faces[j];
                var dot = a.Nx * b.Nx + a.Ny * b.Ny;
                if (Math.Abs(dot) < cosP) continue;
                // b's line in a's terms: its offset along a's normal, its extent along a's direction.
                var sign = Math.Sign(dot);
                var bc = sign * b.C;
                var gap = bc - a.C;
                if (Math.Abs(gap) < o.MinThickness || Math.Abs(gap) > o.MaxThickness) continue;
                var (b0, b1) = ExtentAlong(b, a);
                double s0 = Math.Max(a.S0, b0), s1 = Math.Min(a.S1, b1);
                var shorter = Math.Min(a.Length, b1 - b0);
                if (s1 - s0 < Math.Min(0.3, 0.5 * shorter)) continue;
                double z0 = Math.Max(a.Z0, b.Z0), z1 = Math.Min(a.Z1, b.Z1);
                if (z1 - z0 < 0.5 * Math.Min(a.Height, b.Height)) continue;
                // Nothing between the faces, from under the lower bottom to over the higher top.
                var margin = eps + 0.01;
                double d0 = Math.Min(a.C, bc) + margin, d1 = Math.Max(a.C, bc) - margin;
                if (d1 > d0)
                {
                    // What a door, a window or an opening lets the scanner see between the faces (its reveals, its frame, its
                    // leaf) is no air: the points where either face has a hole are left out of the count.
                    FaceCover ca = CoverOf(a), cb = CoverOf(b);
                    var inside = grid.Count(a.Nx, a.Ny, s0 + 0.05, s1 - 0.05, d0, d1, Math.Min(a.Z0, b.Z0) - 0.3, Math.Max(a.Z1, b.Z1) + 0.3,
                        j => !ca.InHole(s, j) && !cb.InHole(s, j));
                    var expected = (s1 - s0) * (z1 - z0) * perArea;
                    if (inside > 5 + 0.01 * expected) continue;
                }
                pairs.Add(new Pair(a, b, Math.Abs(gap), s0, s1));
            }
        // A pair stays unless one of its faces has a nearer partner on the same side over most of the same stretch.
        bool Dominated(Pair p) => pairs.Any(q => q != p && q.Gap < p.Gap - 1e-6 && SharesFace(p, q, out var side) && side
            && Math.Min(p.S1, q.S1) - Math.Max(p.S0, q.S0) > 0.5 * (p.S1 - p.S0));
        bool SharesFace(Pair p, Pair q, out bool sameSide)
        {
            sameSide = false;
            Face? shared = p.A == q.A || p.A == q.B ? p.A : p.B == q.A || p.B == q.B ? p.B : null;
            if (shared == null) return false;
            var po = p.A == shared ? p.B : p.A;
            var qo = q.A == shared ? q.B : q.A;
            // Both partners on the same side of the shared face.
            var ps = Math.Sign(Math.Sign(po.Nx * shared.Nx + po.Ny * shared.Ny) * po.C - shared.C);
            var qs = Math.Sign(Math.Sign(qo.Nx * shared.Nx + qo.Ny * shared.Ny) * qo.C - shared.C);
            sameSide = ps == qs;
            return true;
        }
        var kept = pairs.Where(p => !Dominated(p)).ToList();

        // Each pair a wall: in a's frame, its axis half way, its thickness the gap; then those along one axis merged.
        var raw = new List<(double Nx, double Ny, double C, double T, double S0, double S1, double Z0, double Z1, double In0, double In1, HashSet<int> Planes, int Points, double Mean, double P95, double Overlap)>();
        foreach (var p in kept)
        {
            Face a = p.A, b = p.B;
            var sign = Math.Sign(a.Nx * b.Nx + a.Ny * b.Ny);
            var (b0, b1) = ExtentAlong(b, a);
            var pts = a.Points + b.Points;
            raw.Add((a.Nx, a.Ny, (a.C + sign * b.C) / 2, p.Gap, Math.Min(a.S0, b0), Math.Max(a.S1, b1), Math.Min(a.Z0, b.Z0), Math.Max(a.Z1, b.Z1),
                Math.Max(a.Z0, b.Z0), Math.Min(a.Z1, b.Z1), [a.Plane, b.Plane], pts, (a.Mean * a.Points + b.Mean * b.Points) / pts, Math.Max(a.P95, b.P95), (p.S1 - p.S0) / (Math.Max(a.S1, b1) - Math.Min(a.S0, b0))));
        }
        var merged = true;
        while (merged)
        {
            merged = false;
            for (var i = 0; i < raw.Count && !merged; i++)
                for (var j = i + 1; j < raw.Count && !merged; j++)
                {
                    var (a, b) = (raw[i], raw[j]);
                    var dot = a.Nx * b.Nx + a.Ny * b.Ny;
                    if (Math.Abs(dot) < cosP) continue;
                    var sg = Math.Sign(dot);
                    if (Math.Abs(sg * b.C - a.C) > 0.015 || Math.Abs(a.T - b.T) > 0.015) continue;
                    // b's extent along a's direction (its own reversed when its normal is).
                    var (b0, b1) = sg > 0 ? (b.S0, b.S1) : (-b.S1, -b.S0);
                    if (b0 > a.S1 + 0.6 || a.S0 > b1 + 0.6) continue;
                    var pts = a.Points + b.Points;
                    var planesU = new HashSet<int>(a.Planes); planesU.UnionWith(b.Planes);
                    raw[i] = (a.Nx, a.Ny, (a.C * a.Points + sg * b.C * b.Points) / pts, (a.T * a.Points + b.T * b.Points) / pts, Math.Min(a.S0, b0), Math.Max(a.S1, b1),
                        Math.Min(a.Z0, b.Z0), Math.Max(a.Z1, b.Z1), Math.Min(a.In0, b.In0), Math.Max(a.In1, b.In1), planesU, pts, (a.Mean * a.Points + b.Mean * b.Points) / pts, Math.Max(a.P95, b.P95), Math.Max(a.Overlap, b.Overlap));
                    raw.RemoveAt(j);
                    merged = true;
                }
        }

        var walls = new List<Wall>();
        var used = new HashSet<int>(raw.SelectMany(r => r.Planes));
        foreach (var r in raw)
        {
            var notes = new List<string>();
            // The levels it stands on and reaches, looked for by the faces' inner bottom and top (an exterior face runs on past the slabs).
            var (bas, top) = Heights(levels, r.In0, r.In1, r.Z0, r.Z1, notes);
            // The exterior: the side away from the zone's middle; the axis drawn with it on the right.
            var mid = ((r.S0 + r.S1) / 2, r.C);
            double mx = r.Nx * r.C + -r.Ny * mid.Item1, my = r.Ny * r.C + r.Nx * mid.Item1;
            var outward = r.Nx * (mx - cx) + r.Ny * (my - cy) >= 0 ? 1 : -1;
            var (a, b) = Ends(r.Nx, r.Ny, r.C, r.S0, r.S1, outward);
            var conf = 0.9 * Math.Min(1, r.Overlap / 0.5 + 0.2) * (top - bas >= 1.8 ? 1 : 0.8) * (r.P95 <= 0.01 ? 1 : r.P95 <= 0.02 ? 0.9 : 0.75);
            walls.Add(new Wall
            {
                A = a, B = b, Thickness = r.T, Base = bas, Top = top, Planes = [.. r.Planes.Order()], Points = r.Points, Mean = r.Mean, P95 = r.P95,
                Confidence = Math.Round(Math.Clamp(conf, 0, 1), 2), Notes = notes,
            });
        }

        // Single faces on the scan's edge: tall enough, nothing scanned beyond them.
        foreach (var f in faces.Where(f => !used.Contains(f.Plane) && f.Length >= 0.5 && f.Height >= 1.2))
        {
            var exp = f.Length * f.Height * perArea;
            // From under its bottom to over its top: a room's floor and ceiling lie on its open side, nothing on the other.
            var plus = grid.Count(f.Nx, f.Ny, f.S0 + 0.05, f.S1 - 0.05, f.C + 0.05, f.C + 1.5, f.Z0 - 0.3, f.Z1 + 0.3);
            var minus = grid.Count(f.Nx, f.Ny, f.S0 + 0.05, f.S1 - 0.05, f.C - 1.5, f.C - 0.05, f.Z0 - 0.3, f.Z1 + 0.3);
            // The open side has points (the room), the other none.
            int open = plus > minus ? 1 : -1;
            var (beyond, inside) = open > 0 ? (minus, plus) : (plus, minus);
            // Beyond it, only what its openings let the scanner see (outdoors through a window or a door): far less than the room.
            if (beyond > 5 + 0.01 * exp && beyond > 0.25 * inside) continue;
            var notes = new List<string> { "Seen from one side only (on the scan's edge): an exterior wall, its thickness to be given." };
            var (bas, top) = Heights(levels, f.Z0, f.Z1, f.Z0, f.Z1, notes);
            // The wall lies on the closed side: drawn with it on the right.
            var (a, b) = Ends(f.Nx, f.Ny, f.C, f.S0, f.S1, -open);
            var conf = 0.6 * (top - bas >= 1.8 ? 1 : 0.8) * (f.P95 <= 0.01 ? 1 : f.P95 <= 0.02 ? 0.9 : 0.75);
            walls.Add(new Wall
            {
                A = a, B = b, Thickness = null, Single = true, Base = bas, Top = top, Planes = [f.Plane], Points = f.Points, Mean = f.Mean, P95 = f.P95,
                Confidence = Math.Round(conf, 2), Notes = notes,
            });
        }
        // Turned onto the main directions and ordered by Run, after the openings are found in them as measured.
        return Shadowed(walls, cosP);
    }

    /// <summary>
    /// A face seen alone that stands within 30 cm of a larger wall's line, parallel to it and along most of its length, is the
    /// same wall again (panelling over it, a recess, a deep reveal): left out, said on the wall kept.
    /// </summary>
    static List<Wall> Shadowed(List<Wall> walls, double cosP)
    {
        var order = walls.OrderByDescending(w => w.Points).ToList();
        var kept = new List<Wall>();
        foreach (var w in order)
        {
            double wx = (w.B.X - w.A.X) / w.Length, wy = (w.B.Y - w.A.Y) / w.Length;
            var host = !w.Single ? -1 : kept.FindIndex(k =>
            {
                double kx = (k.B.X - k.A.X) / k.Length, ky = (k.B.Y - k.A.Y) / k.Length;
                if (Math.Abs(kx * wx + ky * wy) < cosP) return false;
                // w's ends' distance off k's line, and their stretch along it.
                double Off((double X, double Y) p) => Math.Abs(-(p.X - k.A.X) * ky + (p.Y - k.A.Y) * kx);
                if (Off(w.A) > 0.3 || Off(w.B) > 0.3) return false;
                double a = (w.A.X - k.A.X) * kx + (w.A.Y - k.A.Y) * ky, b = (w.B.X - k.A.X) * kx + (w.B.Y - k.A.Y) * ky;
                var overlap = Math.Min(Math.Max(a, b), k.Length) - Math.Max(Math.Min(a, b), 0);
                return overlap >= 0.5 * w.Length;
            });
            if (host < 0) { kept.Add(w); continue; }
            var h = kept[host];
            var notes = new List<string>(h.Notes) { $"A parallel face {Math.Abs(-(w.A.X - h.A.X) * (h.B.Y - h.A.Y) / h.Length + (w.A.Y - h.A.Y) * (h.B.X - h.A.X) / h.Length) * 100:0} cm off it (panelling, a recess) was taken as the same wall." };
            kept[host] = h with { Notes = notes };
        }
        return kept;
    }

    /// <summary>The extent of face <paramref name="b"/> along face <paramref name="a"/>'s direction.</summary>
    static (double, double) ExtentAlong(Face b, Face a)
    {
        // b's ends in plan, projected on a's direction.
        double bx0 = b.Nx * b.C + b.Tx * b.S0, by0 = b.Ny * b.C + b.Ty * b.S0, bx1 = b.Nx * b.C + b.Tx * b.S1, by1 = b.Ny * b.C + b.Ty * b.S1;
        double p0 = a.Tx * bx0 + a.Ty * by0, p1 = a.Tx * bx1 + a.Ty * by1;
        return (Math.Min(p0, p1), Math.Max(p0, p1));
    }

    /// <summary>The line n·p = c from s0 to s1 along t = (−ny, nx), as two ends ordered so the side <paramref name="right"/> (±n) is on the right.</summary>
    static ((double, double), (double, double)) Ends(double nx, double ny, double c, double s0, double s1, int right)
    {
        double tx = -ny, ty = nx;
        (double, double) p0 = (nx * c + tx * s0, ny * c + ty * s0), p1 = (nx * c + tx * s1, ny * c + ty * s1);
        // Going along t, the right is (ty, −tx) = (nx, ny): +n.
        return right > 0 ? (p0, p1) : (p1, p0);
    }

    static (double Base, double Top) Heights(List<Level> levels, double in0, double in1, double z0, double z1, List<string> notes)
    {
        var bas = LevelNear(levels, in0, "floor", 0.2);
        var top = LevelNear(levels, in1, "ceiling", 0.2);
        if (bas == null) notes.Add("No floor found under it: its base is its lowest scanned point.");
        if (top == null) notes.Add("No ceiling found over it: its top is its highest scanned point.");
        return (bas ?? z0, top ?? z1);
    }

    static Wall Snap(Wall w, double main, double degrees)
    {
        var ang = Math.Atan2(w.B.Y - w.A.Y, w.B.X - w.A.X);
        var quarter = Math.PI / 2;
        var d = ang - main;
        var k = Math.Round(d / quarter);
        var off = d - k * quarter;
        if (Math.Abs(off) > degrees * Math.PI / 180 || Math.Abs(off) < 1e-9) return w;
        var target = main + k * quarter;
        double mx = (w.A.X + w.B.X) / 2, my = (w.A.Y + w.B.Y) / 2, h = w.Length / 2;
        double ux = Math.Cos(target), uy = Math.Sin(target);
        var notes = new List<string>(w.Notes) { $"Turned {off * 180 / Math.PI:0.0}° onto the building's main directions." };
        return w with { A = (mx - ux * h, my - uy * h), B = (mx + ux * h, my + uy * h), Snapped = Math.Round(-off * 180 / Math.PI, 2), Notes = notes };
    }

    // ---- Slabs ----

    static List<Slab> FindSlabs(List<ScanPlanes.Plane> planes, Dictionary<int, string> kinds)
    {
        var flat = planes.Where(p => p.Horizontal && kinds.ContainsKey(p.Id) && p.Area >= 1).OrderBy(p => p.Cz).ThenBy(p => p.Id).ToList();
        var boxes = flat.ToDictionary(p => p.Id, PlanBox);
        var usedCeilings = new HashSet<int>();
        var slabs = new List<Slab>();
        List<(double, double)> Outline(ScanPlanes.Plane p) => [.. p.Outline.Select(c => { var (x, y, _) = p.At(c.U, c.V); return (x, y); })];
        foreach (var f in flat.Where(p => kinds[p.Id] == "floor"))
        {
            var under = flat.Where(q => kinds[q.Id] == "ceiling" && q.Cz < f.Cz && f.Cz - q.Cz < SlabGap && Overlap(boxes[f.Id], boxes[q.Id]) > 0.2)
                .OrderByDescending(q => q.Cz).FirstOrDefault();
            var notes = new List<string> { "Its outline as scanned (to the walls' faces)." };
            if (under != null) usedCeilings.Add(under.Id);
            else notes.Add("Only its top was scanned: its thickness is the type's.");
            var pts = f.Points.Length + (under?.Points.Length ?? 0);
            slabs.Add(new Slab
            {
                Outline = Outline(f), Top = f.Cz, Bottom = under?.Cz, Area = f.Area, Planes = under == null ? [f.Id] : [f.Id, under.Id], Points = pts,
                Mean = under == null ? f.Mean : (f.Mean * f.Points.Length + under.Mean * under.Points.Length) / pts, P95 = Math.Max(f.P95, under?.P95 ?? 0),
                Confidence = Math.Round((0.5 + 0.4 * Math.Min(1, f.Area / 10)) * (under != null ? 1 : 0.9) * (f.P95 <= 0.01 ? 1 : 0.85), 2), Notes = notes,
            });
        }
        foreach (var c in flat.Where(p => kinds[p.Id] == "ceiling" && !usedCeilings.Contains(p.Id)))
        {
            slabs.Add(new Slab
            {
                Outline = Outline(c), Bottom = c.Cz, Area = c.Area, Planes = [c.Id], Points = c.Points.Length, Mean = c.Mean, P95 = c.P95,
                Confidence = Math.Round((0.4 + 0.4 * Math.Min(1, c.Area / 10)) * (c.P95 <= 0.01 ? 1 : 0.85), 2),
                Notes = ["Its outline as scanned (to the walls' faces).", "Only its underside (a ceiling) was scanned: its top is the type's thickness over it."],
            });
        }
        return slabs;
    }

    /// <summary>The points filed in plan cells, for counting those in an oriented box.</summary>
    internal sealed class PlanGrid
    {
        readonly ScanPoints _s;
        readonly double _cell;
        readonly Dictionary<(int, int), int[]> _cells;

        public PlanGrid(ScanPoints s, double cell)
        {
            _s = s;
            _cell = cell;
            var lists = new Dictionary<(int, int), List<int>>();
            for (var i = 0; i < s.Count; i++)
            {
                var k = ((int)Math.Floor(s.Xyz[3 * i] / cell), (int)Math.Floor(s.Xyz[3 * i + 1] / cell));
                if (!lists.TryGetValue(k, out var l)) lists[k] = l = [];
                l.Add(i);
            }
            _cells = lists.ToDictionary(x => x.Key, x => x.Value.ToArray());
        }

        /// <summary>The points with s = t·p in [s0, s1], d = n·p in [d0, d1] (t = (−ny, nx)) and z in [z0, z1]; those <paramref name="keep"/> says.</summary>
        public int Count(double nx, double ny, double s0, double s1, double d0, double d1, double z0, double z1, Func<int, bool>? keep = null)
        {
            var n = 0;
            Each(nx, ny, s0, s1, d0, d1, z0, z1, p => { if (keep == null || keep(p)) n++; });
            return n;
        }

        /// <summary>Calls <paramref name="visit"/> with each point of the oriented box, cell by cell in a fixed order.</summary>
        public void Each(double nx, double ny, double s0, double s1, double d0, double d1, double z0, double z1, Action<int> visit)
        {
            if (s1 <= s0 || d1 <= d0 || z1 <= z0) return;
            double tx = -ny, ty = nx;
            double x0 = double.MaxValue, y0 = double.MaxValue, x1 = double.MinValue, y1 = double.MinValue;
            foreach (var sv in new[] { s0, s1 })
                foreach (var dv in new[] { d0, d1 })
                {
                    double x = tx * sv + nx * dv, y = ty * sv + ny * dv;
                    x0 = Math.Min(x0, x); y0 = Math.Min(y0, y); x1 = Math.Max(x1, x); y1 = Math.Max(y1, y);
                }
            for (var i = (int)Math.Floor(x0 / _cell); i <= (int)Math.Floor(x1 / _cell); i++)
                for (var j = (int)Math.Floor(y0 / _cell); j <= (int)Math.Floor(y1 / _cell); j++)
                {
                    if (!_cells.TryGetValue((i, j), out var pts)) continue;
                    foreach (var p in pts)
                    {
                        double x = _s.Xyz[3 * p], y = _s.Xyz[3 * p + 1], z = _s.Xyz[3 * p + 2];
                        if (z < z0 || z > z1) continue;
                        var sv = tx * x + ty * y;
                        if (sv < s0 || sv > s1) continue;
                        var dv = nx * x + ny * y;
                        if (dv >= d0 && dv <= d1) visit(p);
                    }
                }
        }
    }
}
