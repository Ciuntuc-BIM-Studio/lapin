namespace Lapin.Scan;

/// <summary>
/// Doors, windows and bare openings in the walls found (docs/plan-scan-to-bim.md, algorithm 5, stage S2). Each face of a wall is
/// laid on a grid in its own frame (along the wall, up it; cells of 4 cm at a 2 cm voxel) and its cells marked where the scan
/// has points on that face (within a couple of centimetres of it, their normals across the wall); an empty cell with nearly
/// all its neighbours scanned is taken as scanned (a gap in the sampling, not a hole). The holes are the empty cells' connected
/// parts that stay inside the face (not at its ends, not up to its top), at least 25 cm each way and rectangular within
/// tolerance (most of their box empty). Their edges are measured on the points round them (each the third nearest point, so a
/// stray point is not taken), not on the cells:
/// <list type="bullet">
/// <item>a wall seen from both sides: a hole counts when the other face has one over it too (it crosses the wall's whole
/// thickness: a niche or a recess has a hole on one face only); the larger of the two is taken, the structural opening;</item>
/// <item>a wall seen from one side: its hole counts unless something flat closes it within 60 cm behind (a niche's back);</item>
/// <item>a hole whose front is mostly hidden by points before it (furniture, a person) is a shadow, not an opening;</item>
/// <item>the points inside the hole, between the faces, are its frame, leaf, sash or glass: those along its sides and head make
/// the frame, those in its middle a leaf or glass. With neither, it is a bare opening; with them, a door when it reaches the
/// floor, else a window. Glass is seldom scanned (the light goes through it), so a window is known by its frame. The frame's
/// place across the wall is the median of those points; the reveal's depth is the depth the jambs' points span.</item>
/// </list>
/// Each opening keeps how well its edges agree (left and right measured over its lower and upper halves, head and sill over
/// its two halves, and the two faces against each other) as its fit. Deterministic.
/// </summary>
public static partial class ScanDetect
{
    /// <summary>A door, a window or a bare opening found in a wall.</summary>
    public sealed record Opening
    {
        /// <summary>Its wall, by index in <see cref="Result.Walls"/>.</summary>
        public int Wall { get; init; }
        /// <summary>"door", "window" or "opening".</summary>
        public string Kind { get; init; } = "opening";
        /// <summary>Its middle along the wall's axis, from the wall's start (m).</summary>
        public double Along { get; init; }
        public double Width { get; init; }
        public double Height { get; init; }
        /// <summary>Its bottom (z, the zone's frame) and its sill over the wall's base; a door's is the floor.</summary>
        public double Bottom { get; init; }
        public double Sill { get; init; }
        /// <summary>It reaches the floor (no scanned face under it).</summary>
        public bool Floor { get; init; }
        /// <summary>Found on both faces of its wall.</summary>
        public bool BothFaces { get; init; }
        /// <summary>Its frame's (or leaf's) middle across the wall, from the wall's axis (a wall seen alone: its face scanned), positive towards the exterior (the axis' right); null when none was scanned.</summary>
        public double? FrameOffset { get; init; }
        /// <summary>The same from the interior face scanned (m).</summary>
        public double? FrameFromInterior { get; init; }
        /// <summary>The depth the reveals' points span (m); null when too few were scanned.</summary>
        public double? Reveal { get; init; }
        /// <summary>The share of its frame's band and of its middle the points inside it cover.</summary>
        public double FrameCover { get; init; }
        public double LeafCover { get; init; }
        /// <summary>The face points its edges were measured on, and how far its edges' measures disagree: mean and 95th percentile (m).</summary>
        public int Points { get; init; }
        public double Mean { get; init; }
        public double P95 { get; init; }
        public double Confidence { get; init; }
        public List<string> Notes { get; init; } = [];
        public double Head => Bottom + Height;
    }

    /// <summary>The smallest side of a hole taken as an opening (m).</summary>
    const double MinOpening = 0.25;

    /// <summary>A hole in one face: its edges (s along the face's own direction, z), how they agree, the points they were measured on.</summary>
    internal sealed record Hole(double S0, double S1, double Z0, double Z1, bool Floor, double Rectangular, List<double> Disagreement, int Points)
    {
        public double Width => S1 - S0;
        public double Height => Z1 - Z0;
        public double Overlap(Hole o)
        {
            var w = Math.Min(S1, o.S1) - Math.Max(S0, o.S0);
            var h = Math.Min(Z1, o.Z1) - Math.Max(Z0, o.Z0);
            if (w <= 0 || h <= 0) return 0;
            var i = w * h;
            return i / (Width * Height + o.Width * o.Height - i);
        }
    }

    static List<Opening> FindOpenings(ScanPoints s, PlanGrid grid, List<Wall> walls, Options o, double eps)
    {
        var cell = Math.Max(0.04, 2 * o.Density);
        var tol = Math.Max(0.02, 1.5 * eps);
        var found = new List<Opening>();
        for (var wi = 0; wi < walls.Count; wi++)
        {
            var w = walls[wi];
            var len = w.Length;
            if (len < 2 * MinOpening || w.Height < 1) continue;
            double tx = (w.B.X - w.A.X) / len, ty = (w.B.Y - w.A.Y) / len;
            // The right of A→B: the exterior. A face line n·p = c with n = r runs along t = (−ry, rx) = (tx, ty).
            double rx = ty, ry = -tx;
            double sA = tx * w.A.X + ty * w.A.Y, rA = rx * w.A.X + ry * w.A.Y;
            // The interior face first; a wall seen alone has only that one (its line), its body to the right.
            double[] faces = w.Single ? [0] : [-w.Thickness!.Value / 2, w.Thickness!.Value / 2];
            var holes = new List<List<Hole>>();
            foreach (var f in faces)
            {
                var cover = FaceCover.Of(s, grid, rx, ry, rA + f, sA - 0.05, sA + len + 0.05, w.Base, w.Top, tol, cell, trim: true);
                // Before the face: the room on the interior one, the outside on the exterior one.
                var front = f > 0 ? 1 : -1;
                var kept = new List<Hole>();
                foreach (var h in cover.Holes(w.Base))
                {
                    var hidden = CoverIn(s, grid, rx, ry, h, front > 0 ? rA + f + 0.05 : rA + f - 1.5, front > 0 ? rA + f + 1.5 : rA + f - 0.05, cell);
                    if (hidden > 0.5) continue;
                    kept.Add(h);
                }
                holes.Add(kept);
            }

            var pairs = new List<(Hole H, bool Both, List<double> Faces)>();
            if (w.Single)
                foreach (var h in holes[0])
                {
                    // Closed behind within 60 cm (a niche's back), and not down to the floor: no opening.
                    var back = CoverIn(s, grid, rx, ry, h, rA + 0.03, rA + 0.6, cell);
                    if (back > 0.85 && !h.Floor) continue;
                    pairs.Add((h, false, []));
                }
            else
                foreach (var a in holes[0])
                {
                    var b = holes[1].Where(x => x.Overlap(a) >= 0.4).OrderByDescending(x => x.Overlap(a)).FirstOrDefault();
                    if (b == null) continue;
                    // The structural opening: the larger of the two at each edge.
                    var u = new Hole(Math.Min(a.S0, b.S0), Math.Max(a.S1, b.S1), Math.Min(a.Z0, b.Z0), Math.Max(a.Z1, b.Z1), a.Floor || b.Floor,
                        Math.Min(a.Rectangular, b.Rectangular), [.. a.Disagreement, .. b.Disagreement], a.Points + b.Points);
                    List<double> across = [Math.Abs(a.S0 - b.S0), Math.Abs(a.S1 - b.S1), Math.Abs(a.Z1 - b.Z1)];
                    if (!u.Floor) across.Add(Math.Abs(a.Z0 - b.Z0));
                    pairs.Add((u, true, across));
                }

            foreach (var (h, both, across) in pairs)
            {
                if (found.Any(x => x.Wall == wi && Math.Abs(x.Along - ((h.S0 + h.S1) / 2 - sA)) < 0.5 * x.Width && Math.Abs(x.Bottom - h.Z0) < 0.5 * x.Height)) continue;
                found.Add(Describe(s, grid, w, wi, h, both, across, rx, ry, rA, sA, tol, cell));
            }
        }
        return found;
    }

    /// <summary>The share of a hole's cells that points between <paramref name="d0"/> and <paramref name="d1"/> across the face cover, seen along the normal.</summary>
    static double CoverIn(ScanPoints s, PlanGrid grid, double nx, double ny, Hole h, double d0, double d1, double cell)
    {
        int ni = Math.Max(1, (int)Math.Round(h.Width / cell)), nj = Math.Max(1, (int)Math.Round(h.Height / cell));
        var hit = new HashSet<int>();
        grid.Each(nx, ny, h.S0 + 0.01, h.S1 - 0.01, d0, d1, h.Z0 + 0.01, h.Z1 - 0.01, j =>
        {
            double x = s.Xyz[3 * j], y = s.Xyz[3 * j + 1], z = s.Xyz[3 * j + 2];
            var st = -ny * x + nx * y;
            int i = Math.Clamp((int)((st - h.S0) / h.Width * ni), 0, ni - 1), k = Math.Clamp((int)((z - h.Z0) / h.Height * nj), 0, nj - 1);
            hit.Add(i + ni * k);
        });
        return (double)hit.Count / (ni * nj);
    }

    /// <summary>A hole made an opening: what fills it (frame, leaf), the reveals' depth, its kind, its fit and confidence.</summary>
    static Opening Describe(ScanPoints s, PlanGrid grid, Wall w, int wi, Hole h, bool both, List<double> across, double rx, double ry, double rA, double sA, double tol, double cell)
    {
        var notes = new List<string>();
        var bottom = h.Floor ? w.Base : h.Z0;
        var height = h.Z1 - bottom;
        // Between the faces (behind the one face for a wall seen alone), inside the hole clear of its reveals.
        double dIn0 = w.Single ? rA + tol : rA - w.Thickness!.Value / 2 + tol, dIn1 = w.Single ? rA + 0.6 : rA + w.Thickness!.Value / 2 - tol;
        const double clear = 0.025, band = 0.15;
        int ni = Math.Max(1, (int)Math.Round(h.Width / cell)), nj = Math.Max(1, (int)Math.Round(height / cell));
        var filled = new HashSet<int>();
        var depths = new List<double>();
        grid.Each(rx, ry, h.S0 + clear, h.S1 - clear, dIn0, dIn1, bottom + (h.Floor ? 0.03 : clear), h.Z1 - clear, j =>
        {
            double x = s.Xyz[3 * j], y = s.Xyz[3 * j + 1], z = s.Xyz[3 * j + 2];
            var st = -ry * x + rx * y;
            int i = Math.Clamp((int)((st - h.S0) / h.Width * ni), 0, ni - 1), k = Math.Clamp((int)((z - bottom) / height * nj), 0, nj - 1);
            filled.Add(i + ni * k);
            depths.Add(rx * x + ry * y - rA);
        });
        int bandCells = 0, bandHit = 0, midCells = 0, midHit = 0;
        for (var k = 0; k < nj; k++)
            for (var i = 0; i < ni; i++)
            {
                double cs = (i + 0.5) * h.Width / ni, cz = (k + 0.5) * height / nj;
                var inBand = cs < band || h.Width - cs < band || height - cz < band || (!h.Floor && cz < band);
                var hit = filled.Contains(i + ni * k);
                if (inBand) { bandCells++; if (hit) bandHit++; } else { midCells++; if (hit) midHit++; }
            }
        var frameCover = bandCells == 0 ? 0 : (double)bandHit / bandCells;
        var leafCover = midCells == 0 ? 0 : (double)midHit / midCells;
        var filledAny = frameCover >= 0.15 || leafCover >= 0.3;
        var kind = !filledAny ? "opening" : h.Floor ? "door" : "window";

        // The reveals: the points along its sides, from face to face (the faces' own points at the edge included), across the wall.
        var jamb = new List<double>();
        double jd0 = w.Single ? rA - 0.01 : rA - w.Thickness!.Value / 2 - 0.01, jd1 = w.Single ? rA + 0.8 : rA + w.Thickness!.Value / 2 + 0.01;
        var onSides = 0;
        foreach (var (e0, e1) in new[] { (h.S0 - 0.02, h.S0 + 0.02), (h.S1 - 0.02, h.S1 + 0.02) })
            grid.Each(rx, ry, e0, e1, jd0, jd1, bottom + 0.05, h.Z1 - 0.05, j =>
            {
                var d = rx * s.Xyz[3 * j] + ry * s.Xyz[3 * j + 1] - rA;
                jamb.Add(d);
                if (Math.Abs(s.Normals[3 * j] * rx + s.Normals[3 * j + 1] * ry) < 0.5) onSides++;
            });
        double? reveal = null;
        if (onSides >= 20)
        {
            jamb.Sort();
            reveal = jamb[(int)(0.99 * (jamb.Count - 1))] - jamb[(int)(0.01 * (jamb.Count - 1))];
        }

        double? frame = null, fromInterior = null;
        if (filledAny && depths.Count > 0)
        {
            depths.Sort();
            var med = depths[depths.Count / 2];
            fromInterior = w.Single ? med : med + w.Thickness!.Value / 2;
            frame = med;
            notes.Add(kind == "door"
                ? $"Its frame or leaf scanned {fromInterior.Value * 1000:0} mm from the interior face."
                : $"Its frame scanned {fromInterior.Value * 1000:0} mm from the interior face.");
            if (kind == "window" && leafCover < 0.3) notes.Add("Its glass was not scanned (it lets the scanner's light through): it is known by its frame.");
        }
        if (kind == "opening") notes.Add("No frame or leaf scanned in it: a bare opening, or one whose door or window was not scanned.");
        if (w.Single)
            notes.Add(reveal is { } rv && rv >= 0.05
                ? $"Its wall was seen from one side: its reveals are {rv * 1000:0} mm deep, a hint of the wall's thickness."
                : "Its wall was seen from one side: the hole could not be followed through it.");
        if (across.Count > 0 && across.Max() > 0.02) notes.Add($"Its holes in the two faces differ by up to {across.Max() * 1000:0} mm (a rebate, a frame flush with one face): the larger is taken.");

        var fit = new List<double>(h.Disagreement);
        fit.AddRange(across);
        var arr = fit.Select(x => (float)x).ToArray();
        Array.Sort(arr);
        var mean = arr.Length == 0 ? 0 : arr.Average(x => (double)x);
        var p95 = arr.Length == 0 ? 0 : ScanDeviation.Quantile(arr, 0.95);
        var conf = (both ? 0.9 : 0.65) * Math.Min(1, h.Rectangular / 0.95) * (p95 <= 0.02 ? 1 : 0.85) * (reveal != null || both ? 1 : 0.9);
        return new Opening
        {
            Wall = wi, Kind = kind, Along = (h.S0 + h.S1) / 2 - sA, Width = h.Width, Height = height, Bottom = bottom, Sill = bottom - w.Base, Floor = h.Floor,
            BothFaces = both, FrameOffset = frame, FrameFromInterior = fromInterior, Reveal = reveal, FrameCover = Math.Round(frameCover, 3), LeafCover = Math.Round(leafCover, 3),
            Points = h.Points, Mean = mean, P95 = p95, Confidence = Math.Round(Math.Clamp(conf, 0, 1), 2), Notes = notes,
        };
    }

    /// <summary>
    /// One face of a wall on a grid in its own frame: the line n·p = c, along t = (−ny, nx) (s = t·p) and up (z); a cell scanned
    /// where points lie within the tolerance of the line with their normals across it (within 60°: those at the floor's and the
    /// jambs' corners lean). Empty cells with six or more of their eight neighbours scanned are taken as scanned.
    /// </summary>
    internal sealed class FaceCover
    {
        public double Nx { get; private init; }
        public double Ny { get; private init; }
        public double S0 { get; private init; }
        public double Z0 { get; private init; }
        public double Cell { get; private init; }
        public int Ni { get; private init; }
        public int Nj { get; private init; }
        bool[] _empty = [];
        /// <summary>The face's points, (s, z).</summary>
        public List<(double S, double Z)> Points { get; private init; } = [];

        public static FaceCover Of(ScanPoints s, PlanGrid grid, double nx, double ny, double c, double s0, double s1, double z0, double z1, double tol, double cell, bool trim = false)
        {
            var pts = new List<(double S, double Z)>();
            grid.Each(nx, ny, s0, s1, c - tol, c + tol, z0 - 0.01, z1 + 0.01, j =>
            {
                if (Math.Abs(s.Normals[3 * j] * nx + s.Normals[3 * j + 1] * ny) < 0.5) return;
                double x = s.Xyz[3 * j], y = s.Xyz[3 * j + 1];
                pts.Add((-ny * x + nx * y, s.Xyz[3 * j + 2]));
            });
            if (trim && pts.Count > 50)
            {
                // The face's own run along the wall: a wall's axis runs on to its outer corners, its interior face stops short.
                var along = pts.Select(p => p.S).Order().ToList();
                s0 = Math.Max(s0, along[(int)(0.002 * (along.Count - 1))]);
                s1 = Math.Min(s1, along[(int)(0.998 * (along.Count - 1))]);
            }
            int ni = Math.Max(1, (int)Math.Ceiling((s1 - s0) / cell)), nj = Math.Max(1, (int)Math.Ceiling((z1 - z0) / cell));
            var occupied = new bool[ni * nj];
            foreach (var (ps, pz) in pts)
            {
                int i = (int)Math.Floor((ps - s0) / cell), k = (int)Math.Floor((pz - z0) / cell);
                if (i >= 0 && i < ni && k >= 0 && k < nj) occupied[i + ni * k] = true;
            }
            var empty = new bool[ni * nj];
            for (var k = 0; k < nj; k++)
                for (var i = 0; i < ni; i++)
                {
                    if (occupied[i + ni * k]) continue;
                    var n = 0;
                    for (var dk = -1; dk <= 1; dk++)
                        for (var di = -1; di <= 1; di++)
                        {
                            if (di == 0 && dk == 0) continue;
                            int a = i + di, b = k + dk;
                            // Outside the face counts as scanned: a gap at its border is closed like one inside it.
                            if (a < 0 || a >= ni || b < 0 || b >= nj || occupied[a + ni * b]) n++;
                        }
                    empty[i + ni * k] = n < 6;
                }
            return new FaceCover { Nx = nx, Ny = ny, S0 = s0, Z0 = z0, Cell = cell, Ni = ni, Nj = nj, _empty = empty, Points = pts };
        }

        bool Empty(int i, int k) => i >= 0 && i < Ni && k >= 0 && k < Nj && _empty[i + Ni * k];

        /// <summary>Whether point <paramref name="j"/> lies over a hole of the face (or next to one, by a cell): what the scanner saw through it.</summary>
        public bool InHole(ScanPoints s, int j)
        {
            double x = s.Xyz[3 * j], y = s.Xyz[3 * j + 1], z = s.Xyz[3 * j + 2];
            var st = -Ny * x + Nx * y;
            int i = (int)Math.Floor((st - S0) / Cell), k = (int)Math.Floor((z - Z0) / Cell);
            if (i < -1 || i > Ni || k < -1 || k > Nj) return false;
            for (var dk = -1; dk <= 1; dk++)
                for (var di = -1; di <= 1; di++)
                    if (Empty(i + di, k + dk)) return true;
            return false;
        }

        /// <summary>The holes in the face: the empty cells' parts inside it, large and rectangular enough, their edges measured on the points round them.</summary>
        public List<Hole> Holes(double floorZ)
        {
            var label = new int[Ni * Nj];
            var holes = new List<Hole>();
            var next = 0;
            for (var k0 = 0; k0 < Nj; k0++)
                for (var i0 = 0; i0 < Ni; i0++)
                {
                    if (!_empty[i0 + Ni * k0] || label[i0 + Ni * k0] != 0) continue;
                    var lab = ++next;
                    int a0 = i0, a1 = i0, b0 = k0, b1 = k0, count = 0;
                    var stack = new Stack<(int, int)>();
                    stack.Push((i0, k0));
                    label[i0 + Ni * k0] = lab;
                    while (stack.Count > 0)
                    {
                        var (i, k) = stack.Pop();
                        count++;
                        a0 = Math.Min(a0, i); a1 = Math.Max(a1, i); b0 = Math.Min(b0, k); b1 = Math.Max(b1, k);
                        foreach (var (di, dk) in new[] { (1, 0), (-1, 0), (0, 1), (0, -1) })
                        {
                            int a = i + di, b = k + dk;
                            if (a < 0 || a >= Ni || b < 0 || b >= Nj || !_empty[a + Ni * b] || label[a + Ni * b] != 0) continue;
                            label[a + Ni * b] = lab;
                            stack.Push((a, b));
                        }
                    }
                    // At the face's ends or up to its top: the face's edge, not a hole in it.
                    if (a0 == 0 || a1 == Ni - 1 || b1 == Nj - 1) continue;
                    if ((a1 - a0 + 1) * Cell < MinOpening - Cell || (b1 - b0 + 1) * Cell < MinOpening - Cell) continue;
                    if ((double)count / ((a1 - a0 + 1) * (b1 - b0 + 1)) < 0.7) continue;
                    if (Measure(a0, a1, b0, b1, floorZ) is { } h && h.Width >= MinOpening && h.Height >= MinOpening) holes.Add(h);
                }
            return holes;
        }

        /// <summary>The third largest of the values (the largest when fewer): a stray point is not an edge.</summary>
        static double? Third(List<double> v, bool largest)
        {
            if (v.Count == 0) return null;
            v.Sort();
            var k = Math.Min(2, v.Count - 1);
            return largest ? v[v.Count - 1 - k] : v[k];
        }

        Hole? Measure(int a0, int a1, int b0, int b1, double floorZ)
        {
            double cs0 = S0 + a0 * Cell, cs1 = S0 + (a1 + 1) * Cell, cz0 = Z0 + b0 * Cell, cz1 = Z0 + (b1 + 1) * Cell;
            double sMid = (cs0 + cs1) / 2, zMid = (cz0 + cz1) / 2;
            // The bands the edges are measured in stay well inside the hole: a stray empty cell beside it widens its box.
            const double reach = 0.3;
            double cornerS = Math.Max(0.08, 0.15 * (cs1 - cs0)), cornerZ = Math.Max(0.08, 0.15 * (cz1 - cz0));
            var used = 0;
            // An edge from the points beside it, within a band of the other direction.
            double? Edge(bool alongS, bool low, double from, double to)
            {
                var v = new List<double>();
                foreach (var (ps, pz) in Points)
                {
                    var (along, other) = alongS ? (ps, pz) : (pz, ps);
                    if (other < from || other > to) continue;
                    var (lo, hi) = alongS ? (cs0, cs1) : (cz0, cz1);
                    var mid = alongS ? sMid : zMid;
                    if (low ? along < mid && along > lo - reach : along > mid && along < hi + reach) v.Add(along);
                }
                used += v.Count;
                return Third(v, low);
            }
            double zIn0 = cz0 + cornerZ, zIn1 = cz1 - cornerZ, sIn0 = cs0 + cornerS, sIn1 = cs1 - cornerS;
            if (zIn1 <= zIn0) (zIn0, zIn1) = (cz0, cz1);
            if (sIn1 <= sIn0) (sIn0, sIn1) = (cs0, cs1);
            var left = Edge(true, true, zIn0, zIn1) ?? cs0;
            var right = Edge(true, false, zIn0, zIn1) ?? cs1;
            var head = Edge(false, false, sIn0, sIn1) ?? cz1;
            var sill = Edge(false, true, sIn0, sIn1);
            // Nothing scanned under it, or its sill within 5 cm of the floor: it reaches the floor.
            var floor = sill == null || sill.Value <= floorZ + 0.05;
            var bottom = floor ? floorZ : sill!.Value;
            if (right - left < MinOpening || head - bottom < MinOpening) return null;
            // How its edges agree: each side over its lower and upper halves, head and sill over their two halves.
            double zm = (Math.Max(bottom, cz0) + head) / 2, sm = (left + right) / 2;
            var dis = new List<double>();
            void Agree(double? a, double? b) { if (a is { } x && b is { } y) dis.Add(Math.Abs(x - y)); }
            var keep = used;
            Agree(Edge(true, true, zIn0, zm), Edge(true, true, zm, zIn1));
            Agree(Edge(true, false, zIn0, zm), Edge(true, false, zm, zIn1));
            Agree(Edge(false, false, sIn0, sm), Edge(false, false, sm, sIn1));
            if (!floor) Agree(Edge(false, true, sIn0, sm), Edge(false, true, sm, sIn1));
            used = keep;
            // Rectangular: the cells wholly inside its edges, empty.
            int e = 0, n = 0;
            for (var k = (int)Math.Ceiling((bottom - Z0) / Cell) + (floor ? 0 : 1); (k + 1) * Cell + Z0 <= head - Cell; k++)
                for (var i = (int)Math.Ceiling((left - S0) / Cell) + 1; (i + 1) * Cell + S0 <= right - Cell; i++)
                {
                    if (i < 0 || i >= Ni || k < 0 || k >= Nj) continue;
                    n++;
                    if (_empty[i + Ni * k]) e++;
                }
            var rect = n == 0 ? 0 : (double)e / n;
            if (rect < 0.85) return null;
            return new Hole(left, right, bottom, head, floor, rect, dis, used);
        }
    }
}
