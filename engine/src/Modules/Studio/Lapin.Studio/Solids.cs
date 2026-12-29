using Lapin.Geometry;

namespace Lapin.Studio;

/// <summary>Studio's solids from a profile (its outline and holes, in 3D): an extrusion, a sweep along a path, a revolution about an axis.</summary>
public static class Solids
{
    public static Solid? Extrude(IReadOnlyList<Vec3> outer, IReadOnlyList<IReadOnlyList<Vec3>> holes, Vec3 d) =>
        Prism.Extrude(outer, holes, d, "studio");

    /// <summary>A closed triangle mesh, its triangles turned outward when they came out inside out.</summary>
    sealed class Mesh
    {
        public readonly List<Vec3> V = [];
        public readonly List<(int A, int B, int C)> T = [];
        public int[] Add(IEnumerable<Vec3> pts) { var o = new List<int>(); foreach (var p in pts) { o.Add(V.Count); V.Add(p); } return o.ToArray(); }
        public void Quad(int a, int b, int c, int d) { T.Add((a, b, c)); T.Add((a, c, d)); }

        /// <summary>A quad laid as four triangles round its middle when it is warped (a helicoid's), so its volume is the bilinear face's, whichever way it twists.</summary>
        public void Warped(int a, int b, int c, int d)
        {
            var (pa, pb, pc, pd) = (V[a], V[b], V[c], V[d]);
            var (n1, n2) = (Vec3.Cross(pb - pa, pc - pa), Vec3.Cross(pc - pa, pd - pa));
            if (n1.Length < 1e-12 || n2.Length < 1e-12 || Math.Atan2(Vec3.Cross(n1, n2).Length, Vec3.Dot(n1, n2)) < 1e-3) { Quad(a, b, c, d); return; }
            var m = V.Count;
            V.Add((pa + pb + pc + pd) * 0.25);
            T.Add((a, b, m)); T.Add((b, c, m)); T.Add((c, d, m)); T.Add((d, a, m));
        }

        /// <summary>
        /// A quad of a twisted extrusion or a straight loft: two triangles while its twist (<see cref="Twist"/>, how far the diagonal
        /// split strays from its bilinear face, a quarter of it) stays within <paramref name="tolerance"/>, else four round its middle (a sixteenth).
        /// </summary>
        public void Twisted(int a, int b, int c, int d, double tolerance)
        {
            if (Twist(V[a], V[b], V[c], V[d]) / 4 <= tolerance) Quad(a, b, c, d); else Warped(a, b, c, d);
        }

        public void Cap(int[] outer, int[][] holes, Vec3 normal, bool flip)
        {
            var all = outer.Concat(holes.SelectMany(h => h)).ToList();
            var pts = all.Select(i => V[i]).ToList();
            var local = new Dictionary<int, int>();
            for (var k = 0; k < all.Count; k++) local[k] = all[k];
            var o = Enumerable.Range(0, outer.Length).ToArray();
            var off = outer.Length;
            var hs = holes.Select(h => { var r = Enumerable.Range(off, h.Length).ToArray(); off += h.Length; return r; }).ToArray();
            foreach (var (a, b, c) in Triangulator.Face(pts, o, hs, normal))
                T.Add(flip ? (local[a], local[c], local[b]) : (local[a], local[b], local[c]));
        }

        public Solid? Build()
        {
            double vol = 0;
            foreach (var (a, b, c) in T) vol += Vec3.Dot(V[a], Vec3.Cross(V[b], V[c])) / 6;
            var tris = vol < 0 ? T.Select(t => (t.A, t.C, t.B)).ToList() : T;
            return SolidFromMesh.Build(V, tris, "studio");
        }
    }

    /// <summary>Rings of corresponding points turned all together, so their normals run with <paramref name="dir"/> (the first one decides).</summary>
    static List<List<IReadOnlyList<Vec3>>> OrientAll(List<List<Vec3>> rings, Vec3 dir)
    {
        var flip = Vec3.Dot(VecMath.NewellNormal(rings[0]), dir) < 0;
        return rings.Select(r => new List<IReadOnlyList<Vec3>> { flip ? r.AsEnumerable().Reverse().ToList() : r }).ToList();
    }

    /// <summary>A ring oriented so its normal runs with <paramref name="dir"/> (holes against it).</summary>
    static IReadOnlyList<Vec3> Orient(IReadOnlyList<Vec3> ring, Vec3 dir, bool hole)
    {
        var along = Vec3.Dot(VecMath.NewellNormal(ring), dir) >= 0;
        return along != hole ? ring : ring.Reverse().ToList();
    }

    /// <summary>
    /// Rings of the same profile one after another (a sweep's stations, a
    /// revolution's steps), joined side by side; capped at both ends unless
    /// the last ring closes back on the first.
    /// </summary>
    static Solid? Loft(List<List<IReadOnlyList<Vec3>>> stations, bool closed, Vec3 startDir, Vec3 endDir, bool centred = false, double twisted = 0)
    {
        var mesh = new Mesh();
        var ids = stations.Select(st => st.Select(mesh.Add).ToList()).ToList();
        var last = closed ? ids.Count : ids.Count - 1;
        for (var i = 0; i < last; i++)
        {
            var (a, b) = (ids[i], ids[(i + 1) % ids.Count]);
            for (var r = 0; r < a.Count; r++)
                for (var k = 0; k < a[r].Length; k++)
                {
                    var k2 = (k + 1) % a[r].Length;
                    if (twisted > 0) mesh.Twisted(a[r][k], a[r][k2], b[r][k2], b[r][k], twisted);
                    else if (centred) mesh.Warped(a[r][k], a[r][k2], b[r][k2], b[r][k]);
                    else mesh.Quad(a[r][k], a[r][k2], b[r][k2], b[r][k]);
                }
        }
        if (!closed)
        {
            mesh.Cap(ids[0][0], ids[0].Skip(1).ToArray(), -startDir, false);
            mesh.Cap(ids[^1][0], ids[^1].Skip(1).ToArray(), endDir, false);
        }
        return mesh.Build();
    }

    /// <summary>
    /// A quad's twist: its corners' a − b + c − d across it (along the cross of its diagonals), four times how far its two triangles
    /// stray from the bilinear face through its corners. A flat quad (a trapezoid's) has none, however its sides differ.
    /// </summary>
    static double Twist(Vec3 a, Vec3 b, Vec3 c, Vec3 d)
    {
        var w = a - b + c - d;
        var n = Vec3.Cross(c - a, d - b);
        var len = n.Length;
        return len < 1e-12 ? w.Length : Math.Abs(Vec3.Dot(w, n)) / len;
    }

    /// <summary>The most triangles a straight loft's warped sides take before the chord rule's tolerance is loosened for them.</summary>
    public const int RuledBudget = 200_000;

    /// <summary>
    /// A straight loft as the ruled surface it is (Sagrada finding 6, decision 4351): between two stations each point runs straight to
    /// its own, so a side whose corners do not lie on one plane is a bilinear face (a hypar's). Its quads are laid in pieces across
    /// (<see cref="SidePieces"/>) and along the rulings (stations in between, the same for the whole ring), so the triangles stray no
    /// more than <see cref="Chords.Tolerance"/> from it, as a twisted extrusion's sides do; a flat side stays one quad. A loft that would
    /// pass <see cref="RuledBudget"/> triangles so is laid with the tolerance doubled until it does not. Returns the stations and the
    /// tolerance its quads are laid by (<see cref="Mesh.Twisted"/>).
    /// </summary>
    static (List<List<IReadOnlyList<Vec3>>> Stations, double Tolerance) Ruled(List<List<IReadOnlyList<Vec3>>> st)
    {
        var gaps = st.Count - 1;
        if (gaps < 1) return (st, Chords.Tolerance);
        var twist = new double[gaps][][];
        for (var g = 0; g < gaps; g++)
            twist[g] = [.. st[g].Select((a, r) =>
            {
                var b = st[g + 1][r];
                return Enumerable.Range(0, a.Count).Select(k => Twist(a[k], a[(k + 1) % a.Count], b[(k + 1) % a.Count], b[k])).ToArray();
            })];
        for (var tol = Chords.Tolerance; ; tol *= 2)
        {
            var steps = new int[gaps];
            for (var g = 0; g < gaps; g++)
            {
                var worst = twist[g].SelectMany(x => x).DefaultIfEmpty(0).Max();
                steps[g] = worst / 4 <= tol ? 1 : Math.Clamp((int)Math.Ceiling(Math.Sqrt(worst / (16 * tol)) - 1e-9), 1, 64);
            }
            var pieces = st[0].Select((ring, r) => Enumerable.Range(0, ring.Count)
                .Select(k => Enumerable.Range(0, gaps).Max(g => SidePieces(twist[g][r][k] / steps[g], tol))).ToArray()).ToList();
            if (steps.All(x => x == 1) && pieces.All(p => p.All(x => x == 1))) return (st, tol);
            var tris = 4L * steps.Sum() * pieces.Sum(p => p.Sum());
            if (tris > RuledBudget && tol < 0.5) continue;
            var o = new List<List<IReadOnlyList<Vec3>>>();
            for (var g = 0; g < gaps; g++)
                for (var j = 0; j <= steps[g]; j++)
                {
                    if (j == steps[g] && g < gaps - 1) continue;
                    var t = (double)j / steps[g];
                    o.Add([.. st[g].Select((a, r) => (IReadOnlyList<Vec3>)InPieces([.. a.Select((p, k) => p + (st[g + 1][r][k] - p) * t)], pieces[r]))]);
                }
            return (o, tol);
        }
    }

    /// <summary>In how many steps a section turns: none more than 5°.</summary>
    internal static int TwistSteps(double degrees) => Math.Clamp((int)Math.Ceiling(Math.Abs(degrees) / 5 - 1e-9), 1, 720);

    /// <summary>In how many pieces a turning section's sides are laid, so the warped face between two is smooth: its slope changes by no more than 4° along one.</summary>
    internal static int[] TwistPieces(IReadOnlyList<double> sides, double degrees, double length) =>
        [.. sides.Select(s => Math.Clamp((int)Math.Ceiling(s * Math.Abs(degrees) * Math.PI / 180 / Math.Max(length, 1e-9) / 0.07 - 1e-9), 1, 48))];

    static List<Vec3> InPieces(IReadOnlyList<Vec3> ring, int[] pieces) =>
        [.. ring.SelectMany((p, i) => Enumerable.Range(0, pieces[i]).Select(k => p + (ring[(i + 1) % ring.Count] - p) * ((double)k / pieces[i])))];

    static double[] Sides(IReadOnlyList<Vec3> ring) => [.. ring.Select((p, i) => (ring[(i + 1) % ring.Count] - p).Length)];

    /// <summary>
    /// Follow Me (docs/plan-studio-sketch.md, stage C, decision 376): a face's outline (and holes) in the model swept along a
    /// path where it stands, SketchUp's way: the profile is not moved onto the path; each corner of the path is a mitre
    /// the rings are carried to along the segment before it. A closed path makes a ring (the profile carried to the mitre
    /// at the path's first corner first).
    /// </summary>
    /// <remarks>
    /// <paramref name="shape"/> (a part's sweep, decision 1104): turned about the path and grown by its end, and raised along
    /// <paramref name="up"/>, upright all the way (a circle raised is a helix, round <see cref="SweepShape.Turns"/> times).
    /// </remarks>
    public static SweepResult FollowMe(IReadOnlyList<Vec3> outer, IReadOnlyList<IReadOnlyList<Vec3>> holes, IReadOnlyList<Vec3> path, SweepShape? shape = null, Vec3 up = default)
    {
        shape ??= SweepShape.Plain;
        var rises = Math.Abs(shape.Rise) > 1e-9;
        if (outer.Count < 3) return new(null, "The profile needs three points at least.");
        var pts = new List<Vec3>();
        foreach (var p in path) if (pts.Count == 0 || (p - pts[^1]).Length > 1e-9) pts.Add(p);
        var closed = pts.Count >= 4 && (pts[^1] - pts[0]).Length < 1e-6;
        if (closed) pts.RemoveAt(pts.Count - 1);
        if (pts.Count < 2 || (closed && pts.Count < 3)) return new(null, "The path needs two points at least.");
        if (closed)
        {
            // A ring starts where the profile stands (the corner nearest it), and goes the way that leaves the face most squarely.
            var mid = outer.Aggregate(Vec3.Zero, (acc, q) => acc + q) * (1.0 / outer.Count);
            var fn = VecMath.NewellNormal(outer).Normalized();
            var k0 = Enumerable.Range(0, pts.Count).OrderBy(k => (pts[k] - mid).Length).First();
            pts = [.. pts.Skip(k0), .. pts.Take(k0)];
            var fwd = Math.Abs(Vec3.Dot((pts[1] - pts[0]).Normalized(), fn));
            var back = Math.Abs(Vec3.Dot((pts[^1] - pts[0]).Normalized(), fn));
            // A path that rises leaves the face slanting: its way round stays as drawn.
            if (!rises && back > fwd + 1e-9) pts = [pts[0], .. pts.Skip(1).Reverse()];
            if (rises)
            {
                var once = pts;
                var steps = Math.Max(2, (int)Math.Round(Math.Max(shape.Turns, 0.01) * once.Count));
                pts = [.. Enumerable.Range(0, steps + 1).Select(k => once[k % once.Count])];
                closed = false;
            }
        }
        if (closed && (Math.Abs(shape.Twist % 360) > 1e-9 || Math.Abs(shape.ScaleEnd - 1) > 1e-9))
            return new(null, "A ring meets itself again: its section may twist by whole turns only, and keeps its size.");
        if (!(shape.ScaleEnd > 1e-6)) return new(null, "The section's size at the end is more than 0.");
        if (shape.Twist != 0 || shape.ScaleEnd != 1)
        {
            var want = Math.Max(TwistSteps(shape.Twist), (int)Math.Ceiling(Math.Abs(shape.ScaleEnd - 1) / 0.05));
            var count = closed ? pts.Count : pts.Count - 1;
            var total = Enumerable.Range(0, count).Sum(k => (pts[(k + 1) % pts.Count] - pts[k]).Length);
            if (shape.Twist != 0)
            {
                List<Vec3> Fine(IReadOnlyList<Vec3> r) => InPieces(r, TwistPieces(Sides(r), shape.Twist, total));
                (outer, holes) = (Fine(outer), [.. holes.Select(h => (IReadOnlyList<Vec3>)Fine(h))]);
            }
            var fine = new List<Vec3>();
            for (var i = 0; i < count; i++)
            {
                var (a, b) = (pts[i], pts[(i + 1) % pts.Count]);
                var k = Math.Max(1, (int)Math.Ceiling((b - a).Length * want / total - 1e-9));
                for (var j = 0; j < k; j++) fine.Add(a + (b - a) * ((double)j / k));
            }
            if (!closed) fine.Add(pts[^1]);
            pts = fine;
        }
        var along = new double[pts.Count + 1];
        for (var i = 1; i <= pts.Count; i++) along[i] = along[i - 1] + (i < pts.Count || closed ? (pts[i % pts.Count] - pts[i - 1]).Length : 0);
        if (rises) pts = [.. pts.Select((p, i) => p + up.Normalized() * (shape.Rise * along[i] / along[^1]))];
        var n = pts.Count;
        var segs = closed ? n : n - 1;
        var dirs = Enumerable.Range(0, segs).Select(k => (pts[(k + 1) % n] - pts[k]).Normalized()).ToList();
        Vec3 Mitre(int k) => closed ? (dirs[(k - 1 + segs) % segs] + dirs[k % segs]).Normalized()
            : k == 0 ? dirs[0] : k == n - 1 ? dirs[^1] : (dirs[k - 1] + dirs[k]).Normalized();
        List<Vec3> Carry(IReadOnlyList<Vec3> ring, Vec3 dir, Vec3 at, Vec3 normal)
        {
            var den = Vec3.Dot(dir, normal);
            return ring.Select(q => q + dir * (Vec3.Dot(at - q, normal) / (Math.Abs(den) < 1e-9 ? 1 : den))).ToList();
        }
        // The rings turned with the path's first way (holes against it).
        List<Vec3> Turned(IReadOnlyList<Vec3> r, bool hole) { var along = Vec3.Dot(VecMath.NewellNormal(r), dirs[0]) >= 0; return along != hole ? r.ToList() : r.Reverse().ToList(); }
        var first = new List<List<Vec3>> { Turned(outer, false) };
        first.AddRange(holes.Select(h => Turned(h, true)));
        if (Math.Abs(Vec3.Dot(VecMath.NewellNormal(first[0]).Normalized(), dirs[0])) < 1e-3) return new(null, "The path runs along the face: start it across the face (an edge leaving it).");
        // A path in space (a helix, a 3D spline): the section is carried by the path's frame (decision 4339).
        if (!closed && !Planar(pts)) return FollowCurve(first, pts, dirs, along, shape, rises || shape.Upright, up);
        // A raised path's section stays upright: what carrying it round the bends would roll it by, taken back.
        var roll = new double[segs];
        if (rises || shape.Upright)
        {
            if (up.Length < 1e-9) up = Vec3.UnitZ;
            Vec3 Upright(Vec3 d) => (up - d * Vec3.Dot(up, d)).Normalized();
            // A piece running straight up has no upright: the first one is given a level one, a later one keeps the turn it came with.
            var w = Upright(dirs[0]);
            if (w.Length < 0.5) w = Vec3.Cross(dirs[0], Math.Abs(dirs[0].X) < 0.9 ? new Vec3(1, 0, 0) : new Vec3(0, 1, 0)).Normalized();
            for (var k = 1; k < segs; k++)
            {
                var axis = Vec3.Cross(dirs[k - 1], dirs[k]);
                if (axis.Length > 1e-12) w = Features.Turn(w, Vec3.Zero, axis.Normalized(), Math.Atan2(axis.Length, Vec3.Dot(dirs[k - 1], dirs[k])));
                var to = Upright(dirs[k]);
                if (to.Length < 0.5) { roll[k] = roll[k - 1]; continue; }
                var a = Math.Atan2(Vec3.Dot(Vec3.Cross(w, to), dirs[k]), Vec3.Dot(w, to));
                roll[k] = roll[k - 1] + Math.IEEERemainder(a - roll[k - 1], 2 * Math.PI);
            }
        }
        var stations = new List<List<IReadOnlyList<Vec3>>>();
        var cur = closed ? first.Select(r => Carry(r, dirs[0], pts[0], Mitre(0))).ToList() : first;
        stations.Add(cur.Select(r => (IReadOnlyList<Vec3>)r).ToList());
        for (var k = 1; k < n; k++)
        {
            var f = along[k] / along[^1];
            var (d, at) = (dirs[k - 1], pts[k]);
            var turn = shape.Twist * f * Math.PI / 180 + (roll[k - 1] + roll[Math.Min(k, segs - 1)]) / 2;
            var size = 1 + (shape.ScaleEnd - 1) * f;
            List<Vec3> Changed(List<Vec3> r) => turn == 0 && size == 1 ? r : [.. r.Select(q =>
            {
                var v = q - at;
                var on = d * Vec3.Dot(v, d);
                return Features.Turn(at + on + (v - on) * size, at, d, turn);
            })];
            stations.Add(cur.Select(r => (IReadOnlyList<Vec3>)Carry(Changed(r), d, at, Mitre(k))).ToList());
            cur = cur.Select(r => Carry(r, d, at, Mitre(k))).ToList();
        }
        if (Folds(stations, dirs, pts, closed) is { } fold) return new(null, fold);
        var solid = Loft(stations, closed, dirs[0], dirs[^1]);
        return new(solid, solid == null ? "The solid could not be built along the path." : null);
    }

    /// <summary>
    /// Why a Follow Me's stations fold, or null (the Trei Ierarhi example's finding 5, decision 4215): each side of the path carries
    /// every point of the section forward from the mitre at its start to the mitre at its end. A point on the inside of the bends
    /// at both ends of a side is carried less than the side is long, by its reach into each bend times the tangent of half the
    /// turn; once that is the side's whole length or more it would go backwards, and the body would turn inside out over itself
    /// there. Refused, naming the side and by how much it is short, instead of a folded body.
    /// </summary>
    /// <summary>How a fold's diagnostic starts, so the command that made the solid can tell it from other problems.</summary>
    public const string FoldPrefix = "The section folds on the side of the path";

    static string? Folds(List<List<IReadOnlyList<Vec3>>> stations, List<Vec3> dirs, List<Vec3> pts, bool closed)
    {
        const double Least = 1e-6;
        var sides = closed ? stations.Count : stations.Count - 1;
        for (var i = 0; i < sides; i++)
        {
            var (a, b, d) = (stations[i], stations[(i + 1) % stations.Count], dirs[i]);
            var worst = double.PositiveInfinity;
            for (var r = 0; r < a.Count; r++)
                for (var k = 0; k < a[r].Count; k++)
                    worst = Math.Min(worst, Vec3.Dot(b[r][k] - a[r][k], d));
            if (worst >= Least) continue;
            var (p, q) = (pts[i], pts[(i + 1) % pts.Count]);
            static string P(Vec3 v) => FormattableString.Invariant($"({v.X:0.###}, {v.Y:0.###}, {v.Z:0.###})");
            return FormattableString.Invariant(
                $"{FoldPrefix} from {P(p)} to {P(q)} ({(q - p).Length:0.###} m): it reaches farther into the bends at its ends than the side is long, by {Math.Max(0, -worst):0.###} m. Move the profile out of the bend, make it narrower, or lengthen that side.");
        }
        return null;
    }

    /// <summary>Whether every point of a path lies in one plane (a straight line does).</summary>
    static bool Planar(IReadOnlyList<Vec3> pts)
    {
        var size = Math.Max(1, pts.Max(p => (p - pts[0]).Length));
        for (var k = 2; k < pts.Count; k++)
        {
            var c = Vec3.Cross(pts[1] - pts[0], pts[k] - pts[0]);
            if (c.Length <= 1e-9 * size * size) continue;
            var normal = c.Normalized();
            return pts.All(p => Math.Abs(Vec3.Dot(p - pts[0], normal)) < 1e-6 * size);
        }
        return true;
    }

    /// <summary>A path's bend this gentle or gentler (Chords' largest step, and a little) is a curve's, not a corner.</summary>
    const double Gentle = 15.5 * Math.PI / 180;

    /// <summary>
    /// Follow Me along an open path in space (the Sagrada Família example's finding 2, decision 4339): the section is carried by
    /// the path's frame, rotation-minimising or kept upright, as it stands to the path at its start (square to it or slanting,
    /// as a helicoid's upright section on a climbing helix), and placed so at every point where the path bends gently; a sharp
    /// corner is mitred as on a level path. Carried this way a helix's section goes round its axis as a screw does, its points at
    /// their radius, so a helicoid is true and does not fold; the mitre rule's projection along each chord would shear it, and its
    /// planes, not square to the section, cross it near the start. What folds is measured as it is: a point of the section that
    /// goes backwards through the section's own plane between two stations (it reaches past the centre the path turns about).
    /// </summary>
    static SweepResult FollowCurve(List<List<Vec3>> first, List<Vec3> pts, List<Vec3> dirs, double[] along, SweepShape shape, bool upright, Vec3 up)
    {
        var n = pts.Count;
        var segs = n - 1;
        up = up.Length < 1e-9 ? Vec3.UnitZ : up.Normalized();
        Vec3 Level(Vec3 d) => up - d * Vec3.Dot(up, d);
        Vec3 Square(Vec3 v, Vec3 d) => (v - d * Vec3.Dot(v, d)).Normalized();
        static double Angle(Vec3 a, Vec3 b) => Math.Atan2(Vec3.Cross(a, b).Length, Vec3.Dot(a, b));
        static Vec3 Turned(Vec3 v, Vec3 a, Vec3 b, double share)
        {
            var axis = Vec3.Cross(a, b);
            return axis.Length > 1e-12 ? Features.Turn(v, Vec3.Zero, axis.Normalized(), share * Math.Atan2(axis.Length, Vec3.Dot(a, b))) : v;
        }
        // Kept upright: the frame's second axis is the world's up, square to the path (a piece running straight up keeps the one it came with).
        Vec3 Settled(Vec3 carried, Vec3 d) => upright && Level(d) is { } l && l.Length > 1e-6 ? l.Normalized() : Square(carried, d);
        // Each piece's frame: along it, and its second axis carried round the bends.
        var w = new Vec3[segs];
        w[0] = Settled(Vec3.Cross(dirs[0], Math.Abs(dirs[0].X) < 0.9 ? new Vec3(1, 0, 0) : new Vec3(0, 1, 0)), dirs[0]);
        for (var k = 1; k < segs; k++) w[k] = Settled(Turned(w[k - 1], dirs[k - 1], dirs[k], 1), dirs[k]);
        // The path's frame at its start, and at its end: a curve's tangent there (its first and last pieces turned back by half
        // the bend after or before them), a corner's piece itself.
        (Vec3 T, Vec3 A) End(int piece, int next)
        {
            var (d, x) = (dirs[piece], w[piece]);
            if (segs < 2 || Angle(dirs[piece], dirs[next]) > Gentle) return (d, x);
            var t = Turned(d, dirs[next], d, 0.5);
            return (t, Settled(Turned(x, dirs[next], d, 0.5), t));
        }
        // The section in the frame at the path's start.
        var (t0, a0) = End(0, Math.Min(1, segs - 1));
        var last = End(segs - 1, Math.Max(segs - 2, 0));
        var b0 = Vec3.Cross(t0, a0);
        (double T, double U, double V) Local(Vec3 v) => (Vec3.Dot(v, t0), Vec3.Dot(v, a0), Vec3.Dot(v, b0));
        var local = first.Select(r => r.Select(q => Local(q - pts[0])).ToList()).ToList();
        var normal = VecMath.NewellNormal(first[0]).Normalized();
        var facing = Local(Vec3.Dot(normal, t0) < 0 ? -normal : normal);
        var stations = new List<List<IReadOnlyList<Vec3>>>();
        var planes = new List<Vec3>();
        for (var k = 0; k < n; k++)
        {
            var bend = k > 0 && k < n - 1 ? Angle(dirs[k - 1], dirs[k]) : 0;
            var sharp = bend > Gentle;
            // The frame where the section is placed: a gentle bend's halfway one; at a sharp corner the piece before's, then mitred.
            var (t, a) = (t0, a0);
            if (k == n - 1) (t, a) = last;
            else if (k > 0 && sharp) (t, a) = (dirs[k - 1], w[k - 1]);
            else if (k > 0)
            {
                t = (dirs[k - 1] + dirs[k]).Normalized();
                a = Settled(Turned(w[k - 1], dirs[k - 1], dirs[k], 0.5), t);
            }
            var b = Vec3.Cross(t, a);
            var f = along[k] / along[^1];
            var spin = shape.Twist * f * Math.PI / 180;
            var (c, s) = (Math.Cos(spin), Math.Sin(spin));
            var size = 1 + (shape.ScaleEnd - 1) * f;
            Vec3 Placed((double T, double U, double V) l, double grow) =>
                t * l.T + a * (grow * (l.U * c - l.V * s)) + b * (grow * (l.U * s + l.V * c));
            var mitre = sharp ? (dirs[k - 1] + dirs[k]).Normalized() : Vec3.Zero;
            List<Vec3> Ring(List<(double T, double U, double V)> r)
            {
                var ring = r.Select(l => pts[k] + Placed(l, size)).ToList();
                if (!sharp) return ring;
                var den = Vec3.Dot(t, mitre);
                return [.. ring.Select(q => q + t * (Vec3.Dot(pts[k] - q, mitre) / den))];
            }
            stations.Add([.. local.Select(r => (IReadOnlyList<Vec3>)Ring(r))]);
            planes.Add(sharp ? mitre : Placed(facing, 1).Normalized());
        }
        // A point of the section going backwards through the section's plane between two stations folds the body over itself there.
        const double Least = 1e-6;
        for (var i = 0; i < segs; i++)
        {
            var worst = double.PositiveInfinity;
            for (var r = 0; r < stations[i].Count; r++)
                for (var k = 0; k < stations[i][r].Count; k++)
                {
                    var step = stations[i + 1][r][k] - stations[i][r][k];
                    worst = Math.Min(worst, Math.Min(Vec3.Dot(step, planes[i]), Vec3.Dot(step, planes[i + 1])));
                }
            if (worst >= Least) continue;
            var (p, q) = (pts[i], pts[i + 1]);
            static string P(Vec3 v) => FormattableString.Invariant($"({v.X:0.###}, {v.Y:0.###}, {v.Z:0.###})");
            return new(null, FormattableString.Invariant(
                $"{FoldPrefix} from {P(p)} to {P(q)} ({(q - p).Length:0.###} m): it reaches past the centre the path turns about there, and would go backwards by {Math.Max(0, -worst):0.###} m. Keep the profile on one side of that centre (a helix's axis), or make it narrower."));
        }
        // A side of the section that turns against itself from one station to the next (a helicoid's tread, wide across a climbing
        // path) is laid in pieces, so the warped face between two stations bends by no more than 4° across one.
        var pieces = stations[0].Select((ring, r) => Enumerable.Range(0, ring.Count).Select(k => Warp(stations, r, k)).ToArray()).ToList();
        if (pieces.Any(p => p.Any(x => x > 1)))
            stations = [.. stations.Select(st => st.Select((ring, r) => (IReadOnlyList<Vec3>)InPieces(ring, pieces[r])).ToList())];
        var solid = Loft(stations, false, planes[0], planes[^1], centred: true);
        return new(solid, solid == null ? "The solid could not be built along the path." : null);
    }

    /// <summary>In how many pieces side <paramref name="k"/> of ring <paramref name="r"/> is laid so no face between two stations bends by more than 4°.</summary>
    static int Warp(List<List<IReadOnlyList<Vec3>>> stations, int r, int k)
    {
        var worst = 0.0;
        for (var i = 0; i + 1 < stations.Count; i++)
        {
            var (a, b) = (stations[i][r], stations[i + 1][r]);
            var k2 = (k + 1) % a.Count;
            // The two triangles a quad of the loft is laid as (Loft's Mesh.Quad), and the angle between them.
            var n1 = Vec3.Cross(a[k2] - a[k], b[k2] - a[k]);
            var n2 = Vec3.Cross(b[k2] - a[k], b[k] - a[k]);
            if (n1.Length < 1e-12 || n2.Length < 1e-12) continue;
            worst = Math.Max(worst, Math.Atan2(Vec3.Cross(n1, n2).Length, Vec3.Dot(n1, n2)));
        }
        return Math.Clamp((int)Math.Ceiling(worst / (4 * Math.PI / 180) - 1e-9), 1, 48);
    }

    /// <summary>Where a sweep's profile sits on its path, looking along the path.</summary>
    public static readonly string[] Places = ["centre", "right", "left", "outside", "inside"];

    /// <summary>
    /// How a placed sweep changes along its path: turned by <see cref="Twist"/> degrees by the end, grown to
    /// <see cref="ScaleEnd"/> times, risen by <see cref="Rise"/> metres (a closed path that rises goes round
    /// <see cref="Turns"/> times: a helix); <see cref="Box"/> places the profile by another box than its own (a shell's inset profile, placed as the outline).
    /// </summary>
    public sealed record SweepShape(double Twist = 0, double ScaleEnd = 1, double Rise = 0, double Turns = 1, (double MinX, double MaxX, double MinY)? Box = null)
    {
        /// <summary>
        /// Follow Me's "keep the profile upright" (forum topic 381, decision 1177): the section is turned back about the path at
        /// every bend by what carrying it round would roll it, so its up stays the world's up (a downpipe's or a spiral rail's
        /// section never twists), as a raised path's always does.
        /// </summary>
        public bool Upright { get; init; }

        public static readonly SweepShape Plain = new();
    }

    /// <summary>
    /// How a loft's profiles are lined up (decisions 4352, 4354): <c>auto</c> (the default, none written), corner to corner when every
    /// profile has as many corners drawn the same way round and the loft is not a smooth surface through three or more, else by length;
    /// <c>index</c>, corner to corner as given; <c>length</c>, at the same share of each outline's length (<see cref="Matched"/>).
    /// </summary>
    public static readonly string[] Matches = ["auto", "index", "length"];

    /// <summary>A loft's <c>match</c> as read (decision 4354).</summary>
    public enum LoftMatch { Auto, Index, Length }

    /// <summary>A loft's <c>match</c> read: none, empty or <c>auto</c> is <see cref="LoftMatch.Auto"/>; null for anything not in <see cref="Matches"/>.</summary>
    public static LoftMatch? MatchOf(string? match) => match switch { null or "" or "auto" => LoftMatch.Auto, "index" => LoftMatch.Index, "length" => LoftMatch.Length, _ => null };

    /// <summary>A loft's <c>match</c> as kept on a body or a Studio solid: none for auto, else its word (decision 4354).</summary>
    public static string? MatchWord(LoftMatch match) => match switch { LoftMatch.Index => "index", LoftMatch.Length => "length", _ => null };

    /// <summary>The message for a <c>match</c> not in <see cref="Matches"/>.</summary>
    public const string MatchProblem = "match is \"auto\" (the default: corner to corner when every profile has as many corners), \"index\" (corner to corner, as given) or \"length\" (at the same share of each outline's length).";

    /// <summary>A sweep that could not be built, and why (a side too short for its mitres…).</summary>
    public sealed record SweepResult(Solid? Solid, string? Problem);

    /// <summary>
    /// The profile (2D: its outline and holes) standing on a path in a plane
    /// (normal <paramref name="up"/>): its y along the normal, from the
    /// bottom of its box; its x across the path, placed by <paramref name="place"/>:
    /// <list type="bullet">
    /// <item><c>centre</c>: the middle of its box on the path (shifted right by the offset);</item>
    /// <item><c>right</c> or <c>left</c> of the path: its left edge (smallest x) on the path, the profile on that side, mirrored for the left so its left edge always meets the path;</item>
    /// <item><c>outside</c> or <c>inside</c> a closed path: right or left as the path turns, whichever way it was drawn.</item>
    /// </list>
    /// The offset is the gap between the path and the profile's near edge.
    /// Corners are mitred; a closed path (its last point on its first) gives
    /// one ring, every corner mitred, without end faces.
    /// </summary>
    public static SweepResult SweepPlaced(IReadOnlyList<Vec2> outer, IReadOnlyList<IReadOnlyList<Vec2>> holes, IReadOnlyList<Vec3> path, Vec3 up, string place = "centre", double offset = 0, SweepShape? shape = null)
    {
        if (outer.Count < 3) return new(null, "The profile needs three points at least.");
        shape ??= SweepShape.Plain;
        var pts = new List<Vec3>();
        foreach (var p in path) if (pts.Count == 0 || (p - pts[^1]).Length > 1e-9) pts.Add(p);
        var closed = pts.Count >= 4 && (pts[^1] - pts[0]).Length < 1e-6;
        // A path that rises (a helix from a circle) is open, however it was drawn: round as many times as it turns.
        if (closed && Math.Abs(shape.Rise) > 1e-9)
        {
            var once = pts.Take(pts.Count - 1).ToList();
            var turns = Math.Max(1, shape.Turns);
            var whole = (int)Math.Floor(turns);
            pts = [];
            for (var k = 0; k < whole; k++) pts.AddRange(once);
            var part = (int)Math.Round((turns - whole) * once.Count);
            pts.AddRange(once.Take(part));
            pts.Add(part < once.Count ? once[part % once.Count] : once[0]);
            closed = false;
        }
        if (closed && (Math.Abs(shape.Twist % 360) > 1e-9 || Math.Abs(shape.ScaleEnd - 1) > 1e-9))
            return new(null, "A ring meets itself again: its section may twist by whole turns only, and keeps its size.");
        if (closed) pts.RemoveAt(pts.Count - 1);
        if (pts.Count < 2 || (closed && pts.Count < 3)) return new(null, "The path needs two points at least.");
        // A section that turns or grows takes a station at least every 5° of its turn and every 5 % of its growth, so its sides stay true between them.
        var stepsWanted = (int)Math.Ceiling(Math.Max(Math.Abs(shape.Twist) / 5, Math.Abs(shape.ScaleEnd - 1) / 0.05));
        if (stepsWanted > pts.Count - 1 && !closed)
        {
            var total = 0.0;
            for (var i = 0; i + 1 < pts.Count; i++) total += (pts[i + 1] - pts[i]).Length;
            var piece = total / Math.Min(stepsWanted, 720);
            var fine = new List<Vec3> { pts[0] };
            for (var i = 0; i + 1 < pts.Count; i++)
            {
                var seg = (pts[i + 1] - pts[i]).Length;
                var k = Math.Max(1, (int)Math.Ceiling(seg / piece - 1e-9));
                for (var j = 1; j <= k; j++) fine.Add(pts[i] + (pts[i + 1] - pts[i]) * ((double)j / k));
            }
            pts = fine;
        }
        var n = pts.Count;
        var segs = closed ? n : n - 1;
        var tangents = Enumerable.Range(0, segs).Select(i => (pts[(i + 1) % n] - pts[i]).Normalized()).ToList();
        Vec3 Right(Vec3 t) => Vec3.Cross(t, up).Normalized();

        // Which side: outside and inside follow the way a closed path turns (seen from above its plane).
        var u = up.Normalized();
        var turn = 0.0;
        for (var i = 0; i < n; i++) turn += Vec3.Dot(Vec3.Cross(pts[i], pts[(i + 1) % n]), u);
        var ccw = turn > 0;
        var side = place switch
        {
            "right" => 1, "left" => -1,
            "outside" => ccw || !closed ? 1 : -1,
            "inside" => ccw || !closed ? -1 : 1,
            _ => 0,
        };
        var (minX, maxX, minY) = shape.Box ?? (outer.Min(p => p.X), outer.Max(p => p.X), outer.Min(p => p.Y));
        var cx = (minX + maxX) / 2;
        Vec2 L(Vec2 p) => side == 0
            ? new(p.X - cx + offset, p.Y - minY)
            : new(side * (p.X - minX + offset), p.Y - minY);
        var reach = outer.Concat(holes.SelectMany(h => h)).Max(p => Math.Abs(L(p).X));

        // A corner: its mitre (the two sides' bisector, stretched) and how far along each side it reaches.
        var mitres = new Vec3[n];
        var takes = new double[n];
        for (var i = 0; i < n; i++)
        {
            var hasPrev = closed || i > 0;
            var hasNext = closed || i < n - 1;
            if (!hasPrev) { mitres[i] = Right(tangents[0]); continue; }
            if (!hasNext) { mitres[i] = Right(tangents[^1]); continue; }
            var (s1, s2) = (Right(tangents[(i - 1 + segs) % segs]), Right(tangents[i % segs]));
            var bis = (s1 + s2).Normalized();
            var cos = Vec3.Dot(bis, s1);
            mitres[i] = bis * (1 / Math.Max(cos, 0.2));
            // Half the turn: the section's far edge runs past the corner by reach · tan(half).
            takes[i] = reach * Math.Sqrt(Math.Max(0, 1 / (Math.Max(cos, 0.2) * Math.Max(cos, 0.2)) - 1));
        }
        for (var i = 0; i < segs; i++)
        {
            var len = (pts[(i + 1) % n] - pts[i]).Length;
            if (takes[i] + takes[(i + 1) % n] > len + 1e-9)
                return new(null, $"Side {i + 1} of the path ({len:0.###} m) is too short for its mitred corners: the section would fold. Lengthen it or narrow the profile.");
        }

        var cum = new double[n];
        for (var i = 1; i < n; i++) cum[i] = cum[i - 1] + (pts[i] - pts[i - 1]).Length;
        var stations = new List<List<IReadOnlyList<Vec3>>>();
        for (var i = 0; i < n; i++)
        {
            var at = pts[i];
            var dir = closed ? (tangents[(i - 1 + segs) % segs] + tangents[i % segs]).Normalized() : i < n - 1 ? tangents[i] : tangents[^1];
            if (dir.Length < 1e-9) dir = tangents[i % segs];
            // Along the path: the section turned by its share of the twist, grown to its share of the end's scale, raised by its share of the rise.
            var f = cum[^1] < 1e-12 ? 0 : cum[i] / cum[^1];
            var (scale, spin, lift) = (1 + (shape.ScaleEnd - 1) * f, shape.Twist * f * Math.PI / 180, shape.Rise * f);
            var (tc, ts) = (Math.Cos(spin), Math.Sin(spin));
            // Turned about the middle of the section's box, as it stands on the path.
            var pivot = new Vec2(0, (L(new Vec2(minX, minY)).Y + L(new Vec2(maxX, outer.Max(p => p.Y))).Y) / 2);
            Vec2 S(Vec2 q) { var v = (q - pivot) * scale; return pivot + new Vec2(v.X * tc - v.Y * ts, v.X * ts + v.Y * tc); }
            Vec3 W(Vec2 p) { var q = S(L(p)); return at + mitres[i] * q.X + u * (q.Y + lift); }
            var rings = new List<IReadOnlyList<Vec3>> { Orient(outer.Select(W).ToList(), dir, false) };
            rings.AddRange(holes.Select(h => Orient(h.Select(W).ToList(), dir, true)));
            stations.Add(rings);
        }
        var solid = Loft(stations, closed, tangents[0], tangents[^1]);
        return new(solid, solid == null ? "The swept solid could not be built." : null);
    }

    /// <summary>The profile on the path, its middle on it, mitred at corners (closed paths make a ring).</summary>
    public static Solid? Sweep(IReadOnlyList<Vec2> outer, IReadOnlyList<IReadOnlyList<Vec2>> holes, IReadOnlyList<Vec3> path, Vec3 up) =>
        SweepPlaced(outer, holes, path, up).Solid;

    // ------------------------------------------------------------ profiles that change: morphs, rails, lofts

    /// <summary>
    /// Closed rings as corresponding points: each counter-clockwise, from where
    /// the ray east of its middle meets it, sampled at the same fractions of
    /// its length (every ring's corners, and an even fill), so a square meets a
    /// circle corner to corner without losing its corners.
    /// </summary>
    public static List<List<Vec2>> Matched(IReadOnlyList<IReadOnlyList<Vec2>> rings, int fill = 48)
    {
        var norm = rings.Select(r => Polygon2.SignedArea(r) < 0 ? r.Reverse().ToList() : r.ToList()).ToList();
        var starts = new List<double>();
        var lengths = new List<double[]>();
        var fractions = new SortedSet<double>(Enumerable.Range(0, fill).Select(i => (double)i / fill));
        foreach (var r in norm)
        {
            var cum = new double[r.Count + 1];
            for (var i = 0; i < r.Count; i++) cum[i + 1] = cum[i] + (r[(i + 1) % r.Count] - r[i]).Length;
            var total = cum[^1];
            var mid = new Vec2((r.Min(p => p.X) + r.Max(p => p.X)) / 2, (r.Min(p => p.Y) + r.Max(p => p.Y)) / 2);
            // Where the ray east of the middle crosses the ring (the farthest crossing, for odd shapes).
            var s0 = 0.0; var best = double.NegativeInfinity;
            for (var i = 0; i < r.Count; i++)
            {
                var (a, b) = (r[i], r[(i + 1) % r.Count]);
                if ((a.Y - mid.Y) * (b.Y - mid.Y) > 0 || Math.Abs(b.Y - a.Y) < 1e-12) continue;
                var t = (mid.Y - a.Y) / (b.Y - a.Y);
                var x = a.X + (b.X - a.X) * t;
                if (x > mid.X && x > best) { best = x; s0 = cum[i] + (b - a).Length * t; }
            }
            starts.Add(s0);
            lengths.Add(cum);
            for (var i = 0; i < r.Count; i++) fractions.Add((((cum[i] - s0) % total) + total) % total / total);
        }
        var fs = new List<double>();
        foreach (var f in fractions) if (fs.Count == 0 || f - fs[^1] > 1e-6) fs.Add(f);
        if (fs.Count > 1 && 1 - fs[^1] < 1e-6) fs.RemoveAt(fs.Count - 1);
        var o = new List<List<Vec2>>();
        for (var k = 0; k < norm.Count; k++)
        {
            var (r, cum, s0) = (norm[k], lengths[k], starts[k]);
            var total = cum[^1];
            o.Add(fs.Select(f =>
            {
                var at = (s0 + f * total) % total;
                var i = Array.FindLastIndex(cum, c => c <= at + 1e-12);
                i = Math.Clamp(i, 0, r.Count - 1);
                var seg = cum[i + 1] - cum[i];
                var t = seg < 1e-12 ? 0 : (at - cum[i]) / seg;
                var (a, b) = (r[i], r[(i + 1) % r.Count]);
                return a + (b - a) * t;
            }).ToList());
        }
        return o;
    }

    /// <summary>Points at fractions of a polyline's length (its own vertices and the other's, so both rails keep their corners).</summary>
    static List<double> RailFractions(params IReadOnlyList<Vec3>[] rails)
    {
        var fs = new SortedSet<double> { 0, 1 };
        foreach (var r in rails)
        {
            var total = 0.0; var cum = new List<double> { 0 };
            for (var i = 0; i + 1 < r.Count; i++) { total += (r[i + 1] - r[i]).Length; cum.Add(total); }
            if (total > 0) foreach (var c in cum) fs.Add(c / total);
        }
        var o = new List<double>();
        foreach (var f in fs) if (o.Count == 0 || f - o[^1] > 1e-6) o.Add(f);
        return o;
    }

    static Vec3 At(IReadOnlyList<Vec3> r, double f)
    {
        var total = 0.0;
        for (var i = 0; i + 1 < r.Count; i++) total += (r[i + 1] - r[i]).Length;
        var at = f * total;
        for (var i = 0; i + 1 < r.Count; i++)
        {
            var seg = (r[i + 1] - r[i]).Length;
            if (at <= seg + 1e-12) return r[i] + (r[i + 1] - r[i]) * (seg < 1e-12 ? 0 : Math.Min(1, at / seg));
            at -= seg;
        }
        return r[^1];
    }

    /// <summary>
    /// A sweep whose profile becomes another on the way: the start profile's
    /// box bottom-middle on the path at its start, the end profile's at its
    /// end, the points matched and blended by the distance along the path;
    /// mitred at corners. Holes are not carried (their counts rarely agree).
    /// </summary>
    public static SweepResult SweepMorph(IReadOnlyList<Vec2> start, IReadOnlyList<Vec2> end, IReadOnlyList<Vec3> path, Vec3 up, IReadOnlyList<Vec2>? startRef = null, IReadOnlyList<Vec2>? endRef = null)
    {
        if (start.Count < 3 || end.Count < 3) return new(null, "Both profiles need three points at least.");
        var pts = new List<Vec3>();
        foreach (var p in path) if (pts.Count == 0 || (p - pts[^1]).Length > 1e-9) pts.Add(p);
        if (pts.Count < 2) return new(null, "The path needs two points at least.");
        // Each profile placed by its box's bottom middle (or the box of the outline it was inset from).
        static List<Vec2> Local(IReadOnlyList<Vec2> r, IReadOnlyList<Vec2> by) { var (cx, minY) = ((by.Min(p => p.X) + by.Max(p => p.X)) / 2, by.Min(p => p.Y)); return r.Select(p => new Vec2(p.X - cx, p.Y - minY)).ToList(); }
        var m = Matched([Local(start, startRef ?? start), Local(end, endRef ?? end)]);
        var u = up.Normalized();
        var n = pts.Count;
        var tangents = Enumerable.Range(0, n - 1).Select(i => (pts[i + 1] - pts[i]).Normalized()).ToList();
        Vec3 Right(Vec3 t) => Vec3.Cross(t, up).Normalized();
        var cum = new double[n];
        for (var i = 1; i < n; i++) cum[i] = cum[i - 1] + (pts[i] - pts[i - 1]).Length;
        var stations = new List<List<IReadOnlyList<Vec3>>>();
        for (var i = 0; i < n; i++)
        {
            Vec3 side;
            if (i == 0) side = Right(tangents[0]);
            else if (i == n - 1) side = Right(tangents[^1]);
            else { var (s1, s2) = (Right(tangents[i - 1]), Right(tangents[i])); var bis = (s1 + s2).Normalized(); side = bis * (1 / Math.Max(Vec3.Dot(bis, s1), 0.2)); }
            var t = cum[^1] < 1e-12 ? 0 : cum[i] / cum[^1];
            var dir = i < n - 1 ? tangents[i] : tangents[^1];
            stations.Add([m[0].Zip(m[1], (a, b) => a + (b - a) * t).Select(q => pts[i] + side * q.X + u * q.Y).ToList()]);
        }
        var solid = Loft(OrientAll(stations.Select(st => st[0].ToList()).ToList(), tangents[0]), false, tangents[0], tangents[^1]);
        return new(solid, solid == null ? "The swept solid could not be built." : null);
    }

    /// <summary>
    /// A sweep between two rails: the profile's left edge on the first rail,
    /// its right edge on the second, stretched across to meet both (its height
    /// kept), the rails taken at the same fractions of their lengths.
    /// </summary>
    public static SweepResult SweepRails(IReadOnlyList<Vec2> outer, IReadOnlyList<IReadOnlyList<Vec2>> holes, IReadOnlyList<Vec3> rail1, IReadOnlyList<Vec3> rail2, Vec3 up, (double MinX, double MaxX, double MinY)? box = null)
    {
        if (outer.Count < 3) return new(null, "The profile needs three points at least.");
        if (rail1.Count < 2 || rail2.Count < 2) return new(null, "Each rail needs two points at least.");
        var u = up.Normalized();
        var (minX, maxX, minY) = box ?? (outer.Min(p => p.X), outer.Max(p => p.X), outer.Min(p => p.Y));
        var pw = maxX - minX;
        if (pw < 1e-9) return new(null, "The profile has no width to stretch.");
        var fs = RailFractions(rail1, rail2);
        var stations = new List<List<IReadOnlyList<Vec3>>>();
        Vec3 first = default, last = default;
        for (var k = 0; k < fs.Count; k++)
        {
            var (p, q) = (At(rail1, fs[k]), At(rail2, fs[k]));
            var across = q - p;
            across -= u * Vec3.Dot(across, u);
            var width = across.Length;
            if (width < 1e-6) return new(null, "The rails meet: the profile would have no width there.");
            var ex = across * (1 / width);
            var dir = Vec3.Cross(u, ex).Normalized();
            if (k == 0) first = dir;
            last = dir;
            Vec3 W(Vec2 v) => p + ex * ((v.X - minX) / pw * width) + u * (v.Y - minY);
            var rings = new List<IReadOnlyList<Vec3>> { Orient(outer.Select(W).ToList(), dir, false) };
            rings.AddRange(holes.Select(h => Orient(h.Select(W).ToList(), dir, true)));
            stations.Add(rings);
        }
        var solid = Loft(stations, false, first, last);
        return new(solid, solid == null ? "The solid between the rails could not be built." : null);
    }

    /// <summary>
    /// A loft through profiles in space (each on its own plane), their points matched; capped at both ends.
    /// <paramref name="smooth"/>: through them on a smooth surface rather than straight from one to the next (with three
    /// profiles or more: the B-spline surface skinned through them, <see cref="SmoothLoftSurface"/>, its exact definition
    /// kept for export; with a guide, the older Catmull–Rom stations); <paramref name="rail"/>: bent the way a guide line
    /// bends (how far the line strays from the straight line between its ends, added along the loft), so two profiles can
    /// follow an arch or a swan neck. <paramref name="exact"/>: the profiles as drawn (lines and arcs, the view's
    /// coordinates), for the smooth surface; their polygons when not given. <paramref name="match"/> (Sagrada finding 7,
    /// decisions 4352, 4354): <c>index</c>, the corners as given, corner i of each profile to corner i of the next (a ruled hyperboloid between
    /// two rings, one turned), every profile with as many; <c>length</c>, <see cref="Matched"/> lines them up; <c>auto</c> (the default), by
    /// index when the profiles allow it (<see cref="AutoByIndex"/>), else by length. The straight loft is
    /// laid as its ruled surface (<see cref="Ruled"/>); profiles that cross or fold back over each other are refused (<see cref="Crossing"/>),
    /// and so is a loft that comes out open (decision 4353).
    /// </summary>
    public static SweepResult LoftThrough(IReadOnlyList<IReadOnlyList<Vec2>> profiles2D, IReadOnlyList<Func<Vec2, Vec3>> world, IReadOnlyList<Vec3>? rail = null, bool smooth = false,
        IReadOnlyList<IReadOnlyList<ExactSeg>>? exact = null, LoftMatch match = LoftMatch.Auto)
    {
        if (profiles2D.Count < 2) return new(null, "A loft needs two profiles at least.");
        if (rail is { Count: < 2 }) rail = null;
        var byIndex = match == LoftMatch.Index || match == LoftMatch.Auto && AutoByIndex(profiles2D, world, rail == null && smooth && profiles2D.Count > 2);
        if (byIndex && profiles2D.Select((r, i) => (r.Count, i)).FirstOrDefault(x => x.Count != profiles2D[0].Count) is { i: > 0 } odd)
            return new(null, $"Matched corner to corner, every profile of the loft needs as many corners: the first has {profiles2D[0].Count}, profile {odd.i + 1} has {odd.Count}.");
        List<List<Vec2>> m = byIndex ? [.. profiles2D.Select(r => r.ToList())] : Matched(profiles2D);
        var rings = m.Select((r, i) => r.Select(world[i]).ToList()).ToList();
        Vec3 Mid(List<Vec3> r) => new(r.Average(p => p.X), r.Average(p => p.Y), r.Average(p => p.Z));
        var mids = rings.Select(Mid).ToList();
        for (var i = 0; i + 1 < mids.Count; i++)
            if ((mids[i + 1] - mids[i]).Length < 1e-6) return new(null, "Two profiles of the loft lie in the same place: draw them on different views or levels.");
        if (byIndex)
            for (var i = 0; i + 1 < rings.Count; i++)
                if (Vec3.Dot(VecMath.NewellNormal(rings[i]), VecMath.NewellNormal(rings[i + 1])) < 0)
                    return new(null, $"Profile {i + 2} of the loft runs the other way round from profile {i + 1}: matched corner to corner, draw them the same way round.");
        if (Crossing(rings) is { } crossing) return new(null, crossing);
        if (rail == null && smooth && !byIndex && rings.Count > 2 && SmoothLoftSurface(exact ?? [.. profiles2D.Select(ExactProfiles.FromPolygon)], world) is { } surface)
            return Kept(SkinnedBody(surface));
        if (rail != null || (smooth && rings.Count > 2))
        {
            const int k = 12;
            var n = rings.Count;
            var stations = new List<List<Vec3>>();
            for (var i = 0; i < n - 1; i++)
                for (var j = 0; j <= k; j++)
                {
                    if (j == k && i < n - 2) continue;
                    var t = (double)j / k;
                    var g = i + t;
                    var ring = new List<Vec3>(rings[i].Count);
                    for (var q = 0; q < rings[i].Count; q++)
                    {
                        Vec3 R(int at) => rings[Math.Clamp(at, 0, n - 1)][q];
                        ring.Add(smooth ? CatmullRom(R(i - 1), R(i), R(i + 1), R(i + 2), t) : R(i) + (R(i + 1) - R(i)) * t);
                    }
                    if (rail != null)
                    {
                        var f = g / (n - 1);
                        var delta = At(rail, f) - (rail[0] + (rail[^1] - rail[0]) * f);
                        for (var q = 0; q < ring.Count; q++) ring[q] += delta;
                    }
                    stations.Add(ring);
                }
            var sm = stations.Select(Mid).ToList();
            var (d0, d1) = ((sm[1] - sm[0]).Normalized(), (sm[^1] - sm[^2]).Normalized());
            var (bent, bentTol) = Ruled(OrientAll(stations, d0));
            return Kept(Loft(bent, false, d0, d1, twisted: bentTol));
        }
        var (ruled, tol) = Ruled(OrientAll(rings, (mids[1] - mids[0]).Normalized()));
        return Kept(Loft(ruled, false, (mids[1] - mids[0]).Normalized(), (mids[^1] - mids[^2]).Normalized(), twisted: tol));
    }

    /// <summary>
    /// Whether a loft left to its default matches corner to corner (decision 4354, the user's option B): when every profile has as many
    /// corners, each drawn the same way round as the one before (their planes' normals, as placed, not opposed); otherwise, and for a
    /// smooth surface through three profiles or more (skinned through the profiles as drawn and exported exactly), by length as before.
    /// Two profiles of as many corners drawn opposite ways round are lined up by length rather than refused or turned: which corner of
    /// the reversed one would be the first is a guess, and by length is what such a loft always made.
    /// </summary>
    static bool AutoByIndex(IReadOnlyList<IReadOnlyList<Vec2>> profiles2D, IReadOnlyList<Func<Vec2, Vec3>> world, bool smoothSurface)
    {
        if (smoothSurface || profiles2D.Any(r => r.Count != profiles2D[0].Count)) return false;
        var normals = profiles2D.Select((r, i) => VecMath.NewellNormal([.. r.Select(world[i])])).ToList();
        for (var i = 0; i + 1 < normals.Count; i++)
            if (Vec3.Dot(normals[i], normals[i + 1]) < 0) return false;
        return true;
    }

    /// <summary>A loft as built, or why not: never kept open (decision 4353).</summary>
    static SweepResult Kept(Solid? solid) =>
        solid == null ? new(null, "The loft could not be built.")
        : Measure.OpenEdges(solid) is > 0 and var open ? new(null, $"The loft came out open ({open} edges): its profiles may cross or fold back over each other. Put them one after another along the loft.")
        : new(solid, null);

    /// <summary>
    /// Why a loft's profiles (each a planar ring, its points matched to the next's) cannot be joined, or null (Sagrada finding 8,
    /// decision 4353): the loft folds back at a profile when, for a point of it, the profiles before and after lie on the same side
    /// of its plane (the solids either side of it would overlap); two profiles one after the other cross when each passes through the
    /// other's plane and their cuts by the line the planes meet in overlap.
    /// </summary>
    static string? Crossing(List<List<Vec3>> rings)
    {
        const double eps = 1e-6;
        static string P(Vec3 p) => FormattableString.Invariant($"({p.X:0.###}, {p.Y:0.###}, {p.Z:0.###})");
        var normals = rings.Select(r => VecMath.NewellNormal(r).Normalized()).ToList();
        for (var i = 1; i + 1 < rings.Count; i++)
        {
            var n = normals[i];
            if (n.Length < 0.5) continue;
            for (var q = 0; q < rings[i].Count; q++)
            {
                var (before, after) = (Vec3.Dot(rings[i - 1][q] - rings[i][q], n), Vec3.Dot(rings[i + 1][q] - rings[i][q], n));
                if (before * after > 0 && Math.Abs(before) > eps && Math.Abs(after) > eps)
                    return $"The loft folds back at its profile {i + 1}: the profiles before and after it lie on the same side of it (at {P(rings[i][q])}). " +
                        "Put the profiles one after another along the loft (an inline profile's offset is from the body's own).";
            }
        }
        for (var i = 0; i + 1 < rings.Count; i++)
        {
            var (a, b, na, nb) = (rings[i], rings[i + 1], normals[i], normals[i + 1]);
            var line = Vec3.Cross(na, nb);
            if (na.Length < 0.5 || nb.Length < 0.5 || line.Length < 1e-9) continue;
            (double Lo, double Hi)? Cut(List<Vec3> ring, Vec3 n, Vec3 on)
            {
                var side = ring.Select(p => Vec3.Dot(p - on, n)).ToList();
                if (!(side.Min() < -eps && side.Max() > eps)) return null;
                var (lo, hi) = (double.PositiveInfinity, double.NegativeInfinity);
                for (var k = 0; k < ring.Count; k++)
                {
                    var k2 = (k + 1) % ring.Count;
                    if (side[k] * side[k2] > 0 || Math.Abs(side[k] - side[k2]) < 1e-15) continue;
                    var at = Vec3.Dot(ring[k] + (ring[k2] - ring[k]) * (side[k] / (side[k] - side[k2])), line);
                    (lo, hi) = (Math.Min(lo, at), Math.Max(hi, at));
                }
                return lo <= hi ? (lo, hi) : null;
            }
            if (Cut(a, nb, b[0]) is { } ca && Cut(b, na, a[0]) is { } cb && Math.Min(ca.Hi, cb.Hi) - Math.Max(ca.Lo, cb.Lo) > eps * line.Length)
                return $"Profiles {i + 1} and {i + 2} of the loft cross each other: the solid between them would pass through itself. Move one clear of the other.";
        }
        return null;
    }

    /// <summary>
    /// The smooth loft's surface (docs/plan-studio-freeform.md §9, F2b): each profile anticlockwise from where the ray east of its middle
    /// crosses it (<see cref="ExactProfiles.Normalized"/>, as <see cref="Matched"/> lines them up), made one NURBS curve of its lines and arcs
    /// (each on its share of the length), the curves made compatible and skinned by a cubic across (<see cref="BSplineSurface.Skin"/>): u round
    /// each profile, v from the first to the last. It passes through every profile exactly. Null when the profiles cannot be skinned.
    /// </summary>
    public static BSplineSurface? SmoothLoftSurface(IReadOnlyList<IReadOnlyList<ExactSeg>> profiles, IReadOnlyList<Func<Vec2, Vec3>> world)
    {
        try
        {
            var curves = profiles.Select((p, i) => BSplineCurve.Join([.. ExactProfiles.Placed(ExactProfiles.Normalized(p), world[i]).Select(s => s.Curve())])).ToList();
            return BSplineSurface.Skin(BSplineCurve.Compatible(curves), 3);
        }
        catch (Exception ex) when (ex is ArgumentException or InvalidOperationException) { return null; }
    }

    /// <summary>
    /// A skinned surface as the body the model uses: its grid by the chord rule (<see cref="BSplineSurface.Grid"/>, every profile's corner a
    /// column of it), each row a ring, capped at both ends by the first and last profile.
    /// </summary>
    static Solid? SkinnedBody(BSplineSurface s)
    {
        var (us, vs) = s.Grid();
        var around = us.Take(us.Count - 1).ToList();
        var stations = vs.Select(v => around.Select(u => s.At(u, v)).ToList()).ToList();
        Vec3 Mid(List<Vec3> r) => new(r.Average(p => p.X), r.Average(p => p.Y), r.Average(p => p.Z));
        var sm = stations.Select(Mid).ToList();
        var (d0, d1) = ((sm[1] - sm[0]).Normalized(), (sm[^1] - sm[^2]).Normalized());
        return Loft(OrientAll(stations, d0), false, d0, d1);
    }

    /// <summary>The centripetal-free (uniform) Catmull-Rom point between b and c.</summary>
    static Vec3 CatmullRom(Vec3 a, Vec3 b, Vec3 c, Vec3 d, double t)
    {
        var (t2, t3) = (t * t, t * t * t);
        return (b * 2 + (c - a) * t + (a * 2 - b * 5 + c * 4 - d) * t2 + (b * 3 - a - c * 3 + d) * t3) * 0.5;
    }

    /// <summary>The profile (3D: its outline and holes) turned about an axis by an angle (degrees; 360 closes it).</summary>
    public static Solid? Revolve(IReadOnlyList<Vec3> outer, IReadOnlyList<IReadOnlyList<Vec3>> holes, Vec3 axisAt, Vec3 axisDir, double angleDeg, int steps = 0)
    {
        // A pure function of its numbers: the same profile, axis, angle and steps make the same body (decision 3993).
        var h = new MadeMemo.Hasher(1);
        h.Add(outer);
        h.Add((ulong)holes.Count);
        foreach (var hole in holes) h.Add(hole);
        h.Add(axisAt);
        h.Add(axisDir);
        h.Add(angleDeg);
        h.Add((ulong)(long)steps);
        return Made.Get(h, () => RevolveOnce(outer, holes, axisAt, axisDir, angleDeg, steps));
    }

    /// <summary>The bodies <see cref="Revolve"/> made, by their numbers (64 MB).</summary>
    public static readonly MadeMemo Made = new(64L << 20);

    static Solid? RevolveOnce(IReadOnlyList<Vec3> outer, IReadOnlyList<IReadOnlyList<Vec3>> holes, Vec3 axisAt, Vec3 axisDir, double angleDeg, int steps)
    {
        var d = axisDir.Normalized();
        var full = Math.Abs(Math.Abs(angleDeg) - 360) < 1e-6;
        var angle = Math.Clamp(angleDeg, -360, 360) * Math.PI / 180;
        if (Math.Abs(angle) < 1e-6 || outer.Count < 3) return null;
        // By the chord rule at the point farthest from the axis.
        var far = outer.Max(p => { var v = p - axisAt; return (v - d * Vec3.Dot(d, v)).Length; });
        if (steps < 3) steps = Chords.Count(far, angle, 3);
        Vec3 Rot(Vec3 p, double t)
        {
            var v = p - axisAt;
            var (c, s) = (Math.Cos(t), Math.Sin(t));
            return axisAt + v * c + Vec3.Cross(d, v) * s + d * (Vec3.Dot(d, v) * (1 - c));
        }
        // The way the profile turns at its middle: its rings face that way.
        var mid = new Vec3(outer.Average(p => p.X), outer.Average(p => p.Y), outer.Average(p => p.Z));
        var turn = Vec3.Cross(d, mid - axisAt) * Math.Sign(angle);
        if (turn.Length < 1e-12) return null;
        var o = Orient(outer, turn, false);
        var hs = holes.Select(h => Orient(h, turn, true)).ToList();
        var stations = new List<List<IReadOnlyList<Vec3>>>();
        for (var j = 0; j < (full ? steps : steps + 1); j++)
        {
            var t = angle * j / steps;
            var rings = new List<IReadOnlyList<Vec3>> { o.Select(p => Rot(p, t)).ToList() };
            rings.AddRange(hs.Select(h => (IReadOnlyList<Vec3>)h.Select(p => Rot(p, t)).ToList()));
            stations.Add(rings);
        }
        var endTurn = Vec3.Cross(d, Rot(mid, angle) - axisAt) * Math.Sign(angle);
        return Loft(stations, full, turn.Normalized(), endTurn.Normalized());
    }

    // ------------------------------------------------------------ extrusions that lean or run to a face

    /// <summary>
    /// A ring moved in by <paramref name="by"/> (out when negative), each side parallel to itself and the corners
    /// mitred; null when it would fold over itself (a side turned round, or sides crossing).
    /// </summary>
    public static IReadOnlyList<Vec2>? Inset(IReadOnlyList<Vec2> ring, double by)
    {
        var ccw = Polygon2.EnsureCcw(ring);
        if (Math.Abs(by) < 1e-12) return ccw;
        var o = Polygon2.Offset(ccw, [-by]);
        var n = o.Length;
        for (var i = 0; i < n; i++)
        {
            var (a, b) = (ccw[i], ccw[(i + 1) % n]);
            var (p, q) = (o[i], o[(i + 1) % n]);
            if (Vec2.Dot(b - a, q - p) <= 1e-12) return null;
        }
        if (Polygon2.SignedArea(o) <= 1e-12) return null;
        for (var i = 0; i < n; i++)
            for (var j = i + 2; j < n; j++)
            {
                if (i == 0 && j == n - 1) continue;
                if (Polyline2.Crosses(o[i], o[(i + 1) % n], o[j], o[(j + 1) % n])) return null;
            }
        return o;
    }

    /// <summary>
    /// An extrusion whose sides lean in by <paramref name="taperDeg"/> (out when negative) over its depth: the end
    /// face the outline moved in by depth · tan(angle), the holes out by as much.
    /// </summary>
    public static SweepResult ExtrudeTapered(IReadOnlyList<Vec2> outer, IReadOnlyList<IReadOnlyList<Vec2>> holes, Func<Vec2, Vec3> world, Vec3 d, double taperDeg)
    {
        if (Math.Abs(taperDeg) >= 89) return new(null, "A taper is less than 89°.");
        var by = d.Length * Math.Tan(taperDeg * Math.PI / 180);
        var o0 = Polygon2.EnsureCcw(outer);
        if (Inset(o0, by) is not { } o1) return new(null, "The taper is too steep for this outline over this depth: its end would fold.");
        var h0 = holes.Select(Polygon2.EnsureCcw).ToList();
        var h1 = new List<IReadOnlyList<Vec2>>();
        foreach (var h in h0)
        {
            if (Inset(h, -by) is not { } x) return new(null, "The taper is too steep for a hole over this depth.");
            h1.Add(x);
        }
        var dir = d.Normalized();
        List<IReadOnlyList<Vec3>> Station(IReadOnlyList<Vec2> o, IReadOnlyList<IReadOnlyList<Vec2>> hs, Vec3 shift)
        {
            var rings = new List<IReadOnlyList<Vec3>> { Orient(o.Select(p => world(p) + shift).ToList(), dir, false) };
            rings.AddRange(hs.Select(h => Orient(h.Select(p => world(p) + shift).ToList(), dir, true)));
            return rings;
        }
        var solid = Loft([Station(o0, h0, Vec3.Zero), Station(o1, h1, d)], false, dir, dir);
        return new(solid, solid == null ? "The tapered solid could not be built." : null);
    }

    /// <summary>
    /// How an extrusion's section changes along its depth, a part's body and a Studio solid alike (decisions 1104, 4348): its
    /// sides lean in by <see cref="Taper"/> degrees, it grows to <see cref="ScaleEnd"/> times its size by the far end and turns by
    /// <see cref="Twist"/> degrees, both about <see cref="About"/> (in the sketch's own coordinates; null: the middle of the
    /// outline's box, as before). <see cref="Steps"/> above 0 gives a twist that many stations instead of the chord rule's.
    /// </summary>
    public sealed record ExtrusionChange(double Taper = 0, double Twist = 0, double ScaleEnd = 1, Vec2? About = null, int Steps = 0)
    {
        public bool Changes => Math.Abs(Taper) > 1e-12 || Math.Abs(Twist) > 1e-12 || Math.Abs(ScaleEnd - 1) > 1e-12;

        /// <summary>Why these numbers make no extrusion (null when they do).</summary>
        public string? Problem => Math.Abs(Taper) >= 89 ? "a taper is less than 89°."
            : !(ScaleEnd > 1e-6) ? "the size at the end is more than 0."
            : Steps is < 0 or > MaxTwistStations ? $"the twist's steps are between 1 and {MaxTwistStations} (0: by the chord rule)."
            : null;

        /// <summary>The point the section grows and turns about: <see cref="About"/>, or the middle of <paramref name="outer"/>'s box.</summary>
        public Vec2 Centre(IReadOnlyList<Vec2> outer) => About ?? new Vec2((outer.Min(p => p.X) + outer.Max(p => p.X)) / 2, (outer.Min(p => p.Y) + outer.Max(p => p.Y)) / 2);
    }

    /// <summary>The most stations a twisted extrusion takes.</summary>
    public const int MaxTwistStations = 720;

    /// <summary>
    /// A twisted extrusion's stations by the one rule for curves (<see cref="Chords"/>, decision 4350): each corner of the section
    /// runs on a helix about the twist's centre, whose plan is an arc of its distance from it; the farthest corner's arc decides the
    /// step, so its chords between two stations stray no more than <see cref="Chords.Tolerance"/>. <paramref name="steps"/> above 0
    /// is the user's own count.
    /// </summary>
    public static int TwistStations(double degrees, double radius, int steps = 0)
    {
        if (Math.Abs(degrees) < 1e-12) return 1;
        return Math.Clamp(steps > 0 ? steps : Chords.Count(radius, Math.Abs(degrees) * Math.PI / 180), 1, MaxTwistStations);
    }

    /// <summary>
    /// In how many pieces a side of <paramref name="length"/> is laid between two stations <paramref name="stepDeg"/> apart, so the
    /// faces between them stray no more than <see cref="Chords.Tolerance"/> from the surface the side rules between the stations.
    /// That surface's twist is the side turned by the step (2 sin(Δθ/2) times its length); a piece split in two triangles strays a
    /// quarter of its share, one laid as four round its middle a sixteenth: whichever takes fewer triangles (the four on a tie: fewer corners for the ends; decision 4350).
    /// </summary>
    public static int TwistSidePieces(double length, double stepDeg) => SidePieces(2 * Math.Sin(Math.Abs(stepDeg) * Math.PI / 360) * length);

    /// <summary>
    /// In how many pieces a side whose quad between two stations has <paramref name="twist"/> (<see cref="Twist"/>) is laid, so its
    /// faces stray no more than <paramref name="tolerance"/> from the bilinear face: two triangles a piece (a quarter of its share)
    /// or four round its middle (a sixteenth), whichever takes fewer triangles (the four on a tie).
    /// </summary>
    internal static int SidePieces(double twist, double tolerance = Chords.Tolerance)
    {
        var flat = (int)Math.Ceiling(twist / (4 * tolerance) - 1e-9);
        var warped = (int)Math.Ceiling(twist / (16 * tolerance) - 1e-9);
        return Math.Clamp(2 * flat < 4 * warped && flat <= 64 ? flat : warped, 1, 64);
    }

    /// <summary>
    /// The section of a changing extrusion at the depth <paramref name="s"/> (from <paramref name="start"/>, over <paramref name="depth"/>):
    /// moved in by the taper (a hole out), grown and turned about <paramref name="centre"/> by their shares. Null when the taper
    /// is too steep for the outline there (its sides would meet).
    /// </summary>
    public static IReadOnlyList<Vec2>? ChangedSection(IReadOnlyList<Vec2> ring, bool hole, double s, double start, double depth, ExtrusionChange c, Vec2 centre)
    {
        var f = (s - start) / depth;
        var by = Math.Tan(c.Taper * Math.PI / 180) * Math.Sign(depth) * (s - start) * (hole ? -1 : 1);
        IReadOnlyList<Vec2> r = ring;
        if (Math.Abs(by) > 1e-12)
        {
            if (Inset(ring, by) is not { } inset) return null;
            r = Polygon2.SignedArea(ring) < 0 ? [.. inset.Reverse()] : inset;
        }
        var k = 1 + (c.ScaleEnd - 1) * f;
        var a = c.Twist * Math.PI / 180 * f;
        if (Math.Abs(k - 1) < 1e-15 && a == 0) return r;
        var (cs, sn) = (Math.Cos(a) * k, Math.Sin(a) * k);
        return [.. r.Select(p => new Vec2(centre.X + (p.X - centre.X) * cs - (p.Y - centre.Y) * sn, centre.Y + (p.X - centre.X) * sn + (p.Y - centre.Y) * cs))];
    }

    /// <summary>
    /// An extrusion whose section changes as it goes (<see cref="ExtrusionChange"/>): the outline (and holes) in the sketch's own
    /// coordinates, placed by <paramref name="world"/>, pushed along <paramref name="normal"/> from <paramref name="s0"/> to
    /// <paramref name="s1"/>; the change runs from <paramref name="start"/> over <paramref name="depth"/> (a shell's inner body is
    /// a part of that run). <paramref name="centre"/> is where it turns, the outer outline's when the body is a shell's inside.
    /// One code for a part's body and a Studio solid.
    /// </summary>
    public static SweepResult ExtrudeChanged(IReadOnlyList<Vec2> outer, IReadOnlyList<IReadOnlyList<Vec2>> holes, Func<Vec2, Vec3> world, Vec3 normal,
        double start, double depth, double s0, double s1, ExtrusionChange c, Vec2 centre)
    {
        if (c.Problem is { } why) return new(null, char.ToUpperInvariant(why[0]) + why[1..]);
        var rings = holes.Prepend(outer).ToList();
        IReadOnlyList<Vec2>? Section(int i, double s) => ChangedSection(rings[i], i > 0, s, start, depth, c, centre);
        var ends = new List<(IReadOnlyList<Vec2> A, IReadOnlyList<Vec2> B)>();
        for (var i = 0; i < rings.Count; i++)
        {
            if (Section(i, s0) is not { } a || Section(i, s1) is not { } b) return new(null, "The taper is too steep for its outline over this depth: its sides would meet.");
            ends.Add((a, b));
        }
        var turn = c.Twist * (s1 - s0) / depth;
        var radius = ends.SelectMany(e => e.A.Concat(e.B)).Max(p => (p - centre).Length);
        var steps = TwistStations(turn, radius, c.Steps > 0 ? Math.Max(1, (int)Math.Round(c.Steps * Math.Abs((s1 - s0) / depth))) : 0);
        var stepDeg = turn / steps;
        int[] Pieces(int i) => [.. Enumerable.Range(0, rings[i].Count).Select(k =>
        {
            var (a, b) = ends[i];
            var len = Math.Max((a[(k + 1) % a.Count] - a[k]).Length, (b[(k + 1) % b.Count] - b[k]).Length);
            return steps == 1 && Math.Abs(turn) < 1e-12 ? 1 : TwistSidePieces(len, stepDeg);
        })];
        var pieces = Enumerable.Range(0, rings.Count).Select(Pieces).ToList();
        var dir = normal * Math.Sign(s1 - s0);
        var stations = new List<List<IReadOnlyList<Vec3>>>();
        for (var k = 0; k <= steps; k++)
        {
            var s = s0 + (s1 - s0) * k / steps;
            var st = new List<IReadOnlyList<Vec3>>();
            for (var i = 0; i < rings.Count; i++)
            {
                if (Section(i, s) is not { } sec) return new(null, "The taper is too steep for its outline over this depth: its sides would meet.");
                st.Add(Orient(InPieces([.. sec.Select(p => world(p) + normal * s)], pieces[i]), dir, i > 0));
            }
            stations.Add(st);
        }
        var solid = Loft(stations, false, dir, dir, twisted: Chords.Tolerance);
        return new(solid, solid == null ? "The changing extrusion could not be built." : null);
    }

    /// <summary>
    /// An extrusion along <paramref name="dir"/> from the sketch to a plane (a face of another element): each point
    /// runs until it meets the plane, so the end face lies on it (a column up to a sloping soffit).
    /// </summary>
    public static SweepResult ExtrudeToPlane(IReadOnlyList<Vec3> outer, IReadOnlyList<IReadOnlyList<Vec3>> holes, Vec3 dir, Vec3 at, Vec3 normal)
    {
        var u = dir.Normalized();
        var n = normal.Normalized();
        var den = Vec3.Dot(u, n);
        if (Math.Abs(den) < 1e-6) return new(null, "The face runs along the extrusion: it is never reached.");
        Vec3? To(Vec3 p) { var s = Vec3.Dot(at - p, n) / den; return s > 1e-6 ? p + u * s : null; }
        var top = outer.Select(To).ToList();
        var hs = holes.Select(h => h.Select(To).ToList()).ToList();
        if (top.Any(p => p == null) || hs.Any(h => h.Any(p => p == null))) return new(null, "The face is not ahead of the whole sketch: the extrusion would run back.");
        List<IReadOnlyList<Vec3>> Station(IReadOnlyList<Vec3> o, IEnumerable<IReadOnlyList<Vec3>> hh)
        {
            var rings = new List<IReadOnlyList<Vec3>> { Orient(o, u, false) };
            rings.AddRange(hh.Select(h => Orient(h, u, true)));
            return rings;
        }
        // The rings oriented by the sketch's own (the end ring may lean, its winding follows the start's).
        var start = Station(outer, holes);
        var flipO = !ReferenceEquals(start[0], outer);
        IReadOnlyList<Vec3> Like(IReadOnlyList<Vec3> ring, bool flip) => flip ? ring.Reverse().ToList() : ring;
        var end = new List<IReadOnlyList<Vec3>> { Like(top.Select(p => p!.Value).ToList(), flipO) };
        for (var i = 0; i < hs.Count; i++)
        {
            var flipH = !ReferenceEquals(start[i + 1], holes[i]);
            end.Add(Like(hs[i].Select(p => p!.Value).ToList(), flipH));
        }
        var solid = Loft([start, end], false, u, n * Math.Sign(den));
        return new(solid, solid == null ? "The solid up to the face could not be built." : null);
    }

    // ------------------------------------------------------------ primitives

    /// <summary>The primitives Studio places without a sketch, standing on their point (its base's middle).</summary>
    public static readonly string[] Primitives = ["box", "cylinder", "cone", "sphere", "torus", "wedge", "pyramid"];

    /// <summary>A round primitive's sides by the chord rule: round its upright (at its largest radius) and, for a torus, round its tube.</summary>
    public static (int Sides, int Around) SidesOf(string shape, double radius, double radius2) => shape switch
    {
        "torus" => (Chords.Circle(radius + radius2), Chords.Circle(radius2)),
        "cone" => (Chords.Circle(Math.Max(radius, radius2)), 0),
        _ => (Chords.Circle(radius), 0),
    };

    /// <summary>
    /// A primitive at <paramref name="at"/> (the middle of its base), turned <paramref name="rotDeg"/> about the
    /// upright through it: a box (width along x, length along y, height), a cylinder or a cone (radius, top radius,
    /// height), a sphere (radius), a torus lying flat (radius to the tube's middle, tube radius), a wedge (rising
    /// along y to its height), a pyramid (width, length, height). Null with a reason when its sizes are wrong.
    /// </summary>
    public static SweepResult Primitive(string shape, Vec3 at, double rotDeg, double width, double length, double height, double radius, double radius2, (int Sides, int Around)? sides = null)
    {
        // Round ones by the chord rule at their largest radius unless told (a shell's inside has its outside's sides, so its walls stay even).
        var (n, around) = sides ?? SidesOf(shape, radius, radius2);
        var count = Math.Clamp(n, 3, 720);
        var (rc, rs) = (Math.Cos(rotDeg * Math.PI / 180), Math.Sin(rotDeg * Math.PI / 180));
        Vec3 Pl(double x, double y, double z) => new(at.X + x * rc - y * rs, at.Y + x * rs + y * rc, at.Z + z);
        List<Vec3> Circle(double r, double z) => Enumerable.Range(0, count).Select(i => Pl(r * Math.Cos(2 * Math.PI * i / count), r * Math.Sin(2 * Math.PI * i / count), z)).ToList();
        SweepResult Of(Solid? x, string what) => new(x, x == null ? $"The {what} could not be built." : null);
        switch (shape)
        {
            case "box":
                if (width <= 0 || length <= 0 || height <= 0) return new(null, "A box needs a width, a length and a height.");
                return Of(Prism.Extrude([Pl(-width / 2, -length / 2, 0), Pl(width / 2, -length / 2, 0), Pl(width / 2, length / 2, 0), Pl(-width / 2, length / 2, 0)], null, new Vec3(0, 0, height), "studio"), "box");
            case "cylinder":
                if (radius <= 0 || height <= 0) return new(null, "A cylinder needs a radius and a height.");
                return Of(Prism.Extrude(Circle(radius, 0), null, new Vec3(0, 0, height), "studio"), "cylinder");
            case "cone":
            {
                if (radius <= 0 || height <= 0 || radius2 < 0) return new(null, "A cone needs a radius, a height and a top radius of 0 or more.");
                if (radius2 > 1e-9)
                    return Of(Loft([[Orient(Circle(radius, 0), Vec3.UnitZ, false)], [Orient(Circle(radius2, height), Vec3.UnitZ, false)]], false, Vec3.UnitZ, Vec3.UnitZ), "cone");
                var mesh = new Mesh();
                var ring = mesh.Add(Orient(Circle(radius, 0), Vec3.UnitZ, false));
                var apex = mesh.Add([Pl(0, 0, height)])[0];
                for (var i = 0; i < ring.Length; i++) mesh.T.Add((ring[i], ring[(i + 1) % ring.Length], apex));
                mesh.Cap(ring, [], -Vec3.UnitZ, false);
                return Of(mesh.Build(), "cone");
            }
            case "pyramid":
            {
                if (width <= 0 || length <= 0 || height <= 0) return new(null, "A pyramid needs a width, a length and a height.");
                var mesh = new Mesh();
                var ring = mesh.Add([Pl(-width / 2, -length / 2, 0), Pl(width / 2, -length / 2, 0), Pl(width / 2, length / 2, 0), Pl(-width / 2, length / 2, 0)]);
                var apex = mesh.Add([Pl(0, 0, height)])[0];
                for (var i = 0; i < 4; i++) mesh.T.Add((ring[i], ring[(i + 1) % 4], apex));
                mesh.Cap(ring, [], -Vec3.UnitZ, false);
                return Of(mesh.Build(), "pyramid");
            }
            case "sphere":
            {
                if (radius <= 0) return new(null, "A sphere needs a radius.");
                var mesh = new Mesh();
                var lat = Math.Max(4, count / 2);
                var bottom = mesh.Add([Pl(0, 0, 0)])[0];
                var top = mesh.Add([Pl(0, 0, 2 * radius)])[0];
                var rings = new List<int[]>();
                for (var j = 1; j < lat; j++)
                {
                    var phi = Math.PI * j / lat - Math.PI / 2;
                    rings.Add(mesh.Add(Circle(radius * Math.Cos(phi), radius + radius * Math.Sin(phi))));
                }
                for (var i = 0; i < count; i++)
                {
                    var i2 = (i + 1) % count;
                    mesh.T.Add((bottom, rings[0][i2], rings[0][i]));
                    mesh.T.Add((top, rings[^1][i], rings[^1][i2]));
                    for (var j = 0; j + 1 < rings.Count; j++) mesh.Quad(rings[j][i], rings[j][i2], rings[j + 1][i2], rings[j + 1][i]);
                }
                return Of(mesh.Build(), "sphere");
            }
            case "torus":
            {
                if (radius <= 0 || radius2 <= 0 || radius2 >= radius) return new(null, "A torus needs a radius to its tube's middle and a smaller tube radius.");
                var tube = Enumerable.Range(0, around).Select(i => { var a = 2 * Math.PI * i / around; return Pl(radius + radius2 * Math.Cos(a), 0, radius2 + radius2 * Math.Sin(a)); }).ToList();
                return Of(Revolve(tube, [], at, Vec3.UnitZ, 360, count), "torus");
            }
            case "wedge":
            {
                if (width <= 0 || length <= 0 || height <= 0) return new(null, "A wedge needs a width, a length and a height.");
                var side = new List<Vec3> { Pl(-width / 2, -length / 2, 0), Pl(-width / 2, length / 2, 0), Pl(-width / 2, length / 2, height) };
                return Of(Prism.Extrude(side, null, Pl(width / 2, 0, 0) - Pl(-width / 2, 0, 0), "studio"), "wedge");
            }
        }
        return new(null, $"„{shape}” is not a primitive ({string.Join(", ", Primitives)}).");
    }
}
