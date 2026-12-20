namespace Lapin.Geometry;

/// <summary>
/// Where one material's surface goes on from one solid into another — a wall's
/// render over the storey above, the next wall of a straight facade — the edge
/// between them is a seam, not a line: the surface reads as one. The rule the
/// drawings follow (<see cref="HiddenLines"/>, the plan's material drawing),
/// here for the edges of the 3D view. Who joins whom (the same material) is the
/// caller's: it hands over the neighbours' faces that qualify.
/// <para>A surface also goes on where it meets a neighbour's face tangentially (in-app report #212, decision 1071): a
/// curved wall's last chord and the straight wall it runs into, or two curved walls going on from one another. That is
/// a curve's seam across two solids, so it follows the same rule as the seams between a curve's chords
/// (<see cref="HiddenLines.ChordSeams"/>): one of the two faces is a chord of a curve, they turn less than the crease
/// (<see cref="Tessellator.CreaseDeg"/>), and the edge lies on both. A fold someone drew between two flat faces keeps its line.</para>
/// </summary>
public static class Seams
{
    const double CoplanarCos = 0.99999; // ~0.26°
    const double PlaneTol = 1e-5;       // m, as the hidden lines' depth
    const double Beside = 1e-4;         // m: how far across the edge "the other side" is tested
    const double BoxTol = 1e-3;         // m: faces whose boxes miss by more cannot touch
    const double OnPlane = 1e-4;        // m: how far an edge may lie off a tangent neighbour's plane and still be its edge

    /// <summary>The neighbour faces found by a grid of their boxes (the same edges); off only for the tests that compare with the plain loop.</summary>
    public static bool Indexed = !CacheSwitch.Off("seams");

    /// <summary>A planar face ready to be tested against: its plane, a basis in it and its rings in that basis.</summary>
    public sealed class Plane
    {
        public required Vec3 Normal;
        public required double D;
        public required Vec3 U, V;
        public required Vec2[][] Rings;
        public required Vec3 Min, Max;
        /// <summary>A chord of a curve: one of its edges is a seam between a curve's chords (<see cref="HiddenLines.ChordSeams"/>).</summary>
        public bool Curved;

        public Vec2 Map(Vec3 p) => VecMath.Project(p, U, V);

        /// <summary>The same plane, facing the same way: a surface that goes on, not one that meets this one face to face.</summary>
        public bool Coplanar(Plane f) => Vec3.Dot(Normal, f.Normal) > CoplanarCos && Math.Abs(D - f.D) < PlaneTol;

        /// <summary>
        /// A face this one may go on into tangentially (in-app report #212): either is a chord of a curve and they turn less
        /// than <paramref name="cos"/> (the crease). Whether they share the edge is <see cref="Holds"/>'s, per edge.
        /// </summary>
        public bool Smooth(Plane f, double cos) => (Curved || f.Curved) && Vec3.Dot(Normal, f.Normal) > cos;

        /// <summary>Whether the segment a→b lies in this face's plane.</summary>
        public bool Holds(Vec3 a, Vec3 b) => Math.Abs(Vec3.Dot(Normal, a) - D) < OnPlane && Math.Abs(Vec3.Dot(Normal, b) - D) < OnPlane;

        public bool Touches(Plane f) =>
            Min.X <= f.Max.X + BoxTol && f.Min.X <= Max.X + BoxTol && Min.Y <= f.Max.Y + BoxTol && f.Min.Y <= Max.Y + BoxTol && Min.Z <= f.Max.Z + BoxTol && f.Min.Z <= Max.Z + BoxTol;
    }

    /// <summary>Every face of the solid, ready to be tested against.</summary>
    public static List<Plane> Planes(Solid s)
    {
        var o = new List<Plane>(s.Faces.Length);
        var curved = CurvedFaces(s);
        for (var fi = 0; fi < s.Faces.Length; fi++)
        {
            var f = s.Faces[fi];
            if (f.Outer.Length < 3) continue;
            var n = f.Normal;
            var (u, v) = VecMath.PlaneBasis(n);
            var loops = new List<int[]> { f.Outer };
            loops.AddRange(f.Holes);
            var rings = new Vec2[loops.Count][];
            Vec3 min = s.Vertices[f.Outer[0]], max = min;
            for (var li = 0; li < loops.Count; li++)
            {
                var loop = loops[li];
                var ring = new Vec2[loop.Length];
                for (var i = 0; i < loop.Length; i++)
                {
                    var p = s.Vertices[loop[i]];
                    ring[i] = VecMath.Project(p, u, v);
                    min = new Vec3(Math.Min(min.X, p.X), Math.Min(min.Y, p.Y), Math.Min(min.Z, p.Z));
                    max = new Vec3(Math.Max(max.X, p.X), Math.Max(max.Y, p.Y), Math.Max(max.Z, p.Z));
                }
                rings[li] = ring;
            }
            o.Add(new Plane { Normal = n, D = Vec3.Dot(n, s.Vertices[f.Outer[0]]), U = u, V = v, Rings = rings, Min = min, Max = max, Curved = curved.Contains(fi) });
        }
        return o;
    }

    /// <summary>The faces of <paramref name="s"/> that are chords of a curve: those along a seam between a curve's chords.</summary>
    static HashSet<int> CurvedFaces(Solid s)
    {
        if (!MadeMemo.On || s.Faces.Length < 256) return CurvedFacesOnce(s);
        // The chords of a curve a solid has are its content's (decision 3993): the planes of a neighbour are made again for
        // every diff that looks at it (they are let go after each), and finding its chords was the dearer half.
        var key = SolidHash.Of(s);
        lock (CurvedKept)
        {
            if (CurvedKept.TryGetValue(key, out var node)) { CurvedOrder.Remove(node); CurvedOrder.AddFirst(node); return [.. node.Value.Faces]; }
        }
        var faces = CurvedFacesOnce(s);
        lock (CurvedKept)
        {
            if (!CurvedKept.ContainsKey(key))
            {
                CurvedKept[key] = CurvedOrder.AddFirst((key, [.. faces]));
                CurvedInts += faces.Count + 8;
                while (CurvedInts > CurvedMaxInts && CurvedOrder.Last is { } last)
                {
                    CurvedOrder.RemoveLast();
                    CurvedKept.Remove(last.Value.Key);
                    CurvedInts -= last.Value.Faces.Length + 8;
                }
            }
        }
        return faces;
    }

    static readonly Dictionary<(ulong, ulong), LinkedListNode<((ulong, ulong) Key, int[] Faces)>> CurvedKept = [];
    static readonly LinkedList<((ulong, ulong) Key, int[] Faces)> CurvedOrder = new();
    static long CurvedInts;
    /// <summary>The face indices kept, at most (4 bytes each: 16 MB).</summary>
    const long CurvedMaxInts = 4L << 20;

    static HashSet<int> CurvedFacesOnce(Solid s)
    {
        var faces = new HashSet<int>();
        if (s.Faces.Length < 4) return faces;
        var topo = Topology.Build(s);
        foreach (var key in HiddenLines.ChordSeams(s, topo, Math.Cos(Tessellator.CreaseDeg * Math.PI / 180)))
            if (topo.ByEdge.TryGetValue(key, out var uses))
                foreach (var use in uses) faces.Add(topo.HalfEdges[use].Face);
        return faces;
    }

    /// <summary>
    /// The solid's edges to draw — each once, as the tessellator emits them:
    /// an open edge or a fold of more than <paramref name="creaseDeg"/>, so a
    /// curved wall's facets stay one surface (forum topic 292: joined to
    /// another wall, it showed every facet) — less the stretches where a face
    /// of the edge goes on, in its own plane, into one of the
    /// <paramref name="neighbours"/>' faces: the surface continues there, so
    /// the edge is a seam. Where only part of the edge is covered (the wall
    /// above is shorter), the rest stays a line. A neighbour face it meets
    /// tangentially along the edge (<see cref="Plane.Smooth"/>) is one it goes on into too.
    /// </summary>
    public static List<(Vec3 A, Vec3 B)> Edges(Solid s, IReadOnlyList<Plane> neighbours, double creaseDeg = Tessellator.CreaseDeg) =>
        EdgesAndJoints(s, neighbours, null, creaseDeg).Kept;

    /// <summary>
    /// A stretch of edge a neighbour's face takes away (a joint, GitHub #263): <see cref="By"/> the owners (indices the caller gave
    /// its neighbours' planes) whose faces go on across it; the 3D view draws it again when every one of them is hidden.
    /// </summary>
    public readonly record struct Joint(Vec3 A, Vec3 B, int[] By);

    /// <summary>
    /// <see cref="Edges"/>, and the stretches it leaves out with the neighbours that take each away (GitHub #263, decision 3916):
    /// <paramref name="owner"/> gives each of <paramref name="neighbours"/> its owner (its element), null when the joints are not
    /// wanted. A stretch two neighbours cover is split where their cover changes, so each joint names exactly the owners over it.
    /// </summary>
    public static (List<(Vec3 A, Vec3 B)> Kept, List<Joint> Joints) EdgesAndJoints(Solid s, IReadOnlyList<Plane> neighbours, IReadOnlyList<int>? owner, double creaseDeg = Tessellator.CreaseDeg)
    {
        var cos = Math.Cos(creaseDeg * Math.PI / 180);
        var own = new Plane?[s.Faces.Length];
        var planes = Planes(s);
        // Planes() skips degenerate faces: match them back by index.
        for (int fi = 0, pi = 0; fi < s.Faces.Length; fi++)
            if (s.Faces[fi].Outer.Length >= 3) own[fi] = planes[pi++];
        // Per face, the neighbour faces its plane goes on into.
        var onward = new List<int>?[s.Faces.Length];
        // Many neighbour faces (a dome beside a ring of curved parts: tens of thousands each way): only those whose boxes may touch
        // the face are tried, found by a grid of their boxes in ascending order, so the list is the plain loop's exactly.
        var index = Indexed && neighbours.Count > PlaneIndex.From ? new PlaneIndex(neighbours) : null;
        for (var fi = 0; fi < own.Length; fi++)
        {
            if (own[fi] is not { } f) continue;
            List<int>? list = null;
            if (index != null)
            {
                foreach (var k in index.Near(f))
                {
                    var n = neighbours[k];
                    if (n.Touches(f) && (n.Coplanar(f) || n.Smooth(f, cos))) (list ??= []).Add(k);
                }
            }
            else
                for (var k = 0; k < neighbours.Count; k++)
                {
                    var n = neighbours[k];
                    if (n.Touches(f) && (n.Coplanar(f) || n.Smooth(f, cos))) (list ??= []).Add(k);
                }
            onward[fi] = list;
        }

        var topo = Topology.Build(s);
        var o = new List<(Vec3, Vec3)>(topo.ByEdge.Count);
        var joints = new List<Joint>();
        var covered = new List<(double, double)>();
        var by = owner != null ? new List<int>() : null;
        foreach (var uses in topo.ByEdge.Values)
        {
            var h = topo.HalfEdges[uses[0]];
            if (h.From == h.To || !Drawn(s, topo, uses, cos)) continue;
            Vec3 a = s.Vertices[h.From], b = s.Vertices[h.To];
            covered.Clear();
            by?.Clear();
            foreach (var use in uses)
            {
                var fi = topo.HalfEdges[use].Face;
                if (onward[fi] is { } list && own[fi] is { } f) Cover(f, list, neighbours, a, b, covered, by, owner);
            }
            if (covered.Count == 0) { o.Add((a, b)); continue; }
            if (by != null) JointsOf(a, b, covered, by, joints);
            foreach (var (t0, t1) in Polygon2.Outside(covered))
                if (t1 - t0 > 1e-9) o.Add((a + (b - a) * t0, a + (b - a) * t1));
        }
        return (o, joints);
    }

    /// <summary>
    /// The covered stretches of a→b as joints: cut where any owner's cover begins or ends, each piece named by the owners over its
    /// middle, pieces in a row with the same owners one joint.
    /// </summary>
    static void JointsOf(Vec3 a, Vec3 b, List<(double T0, double T1)> covered, List<int> by, List<Joint> into)
    {
        var cuts = new List<double>(covered.Count * 2);
        foreach (var (t0, t1) in covered) { cuts.Add(Math.Clamp(t0, 0, 1)); cuts.Add(Math.Clamp(t1, 0, 1)); }
        cuts.Sort();
        int[]? run = null;
        double runFrom = 0, runTo = 0;
        void Close() { if (run != null && runTo - runFrom > 1e-9) into.Add(new Joint(a + (b - a) * runFrom, a + (b - a) * runTo, run)); run = null; }
        var over = new SortedSet<int>();
        for (var k = 0; k + 1 < cuts.Count; k++)
        {
            double s0 = cuts[k], s1 = cuts[k + 1];
            if (s1 - s0 < 1e-12) continue;
            var mid = (s0 + s1) / 2;
            over.Clear();
            for (var i = 0; i < covered.Count; i++)
                if (covered[i].T0 <= mid && mid <= covered[i].T1) over.Add(by[i]);
            if (over.Count == 0) { Close(); continue; }
            if (run != null && Math.Abs(runTo - s0) < 1e-12 && run.Length == over.Count && run.SequenceEqual(over)) { runTo = s1; continue; }
            Close();
            run = [.. over];
            runFrom = s0;
            runTo = s1;
        }
        Close();
    }

    /// <summary>
    /// The neighbour faces by the cells of a grid their boxes fall in: what may touch a face (within <see cref="BoxTol"/>) is
    /// in one of the cells its box covers, so only those are tried. A face over too many cells is tried by every face.
    /// </summary>
    sealed class PlaneIndex
    {
        /// <summary>Fewer neighbour faces than this are tried one by one, as they always were.</summary>
        public const int From = 64;
        const int MaxCellsEach = 512;
        readonly Dictionary<(long, long, long), List<int>> _cells = [];
        readonly List<int> _large = [];
        readonly double _size;
        readonly int[] _seen;
        int _stamp;
        readonly List<int> _found = [];

        public PlaneIndex(IReadOnlyList<Plane> planes)
        {
            // A cell about twice a typical face (the median of their largest sides), so a face falls in a few cells.
            var sides = new double[planes.Count];
            for (var i = 0; i < planes.Count; i++) { var d = planes[i].Max - planes[i].Min; sides[i] = Math.Max(d.X, Math.Max(d.Y, d.Z)); }
            Array.Sort(sides);
            _size = Math.Max(2 * sides[sides.Length / 2], 0.01);
            _seen = new int[planes.Count];
            for (var i = 0; i < planes.Count; i++)
            {
                var p = planes[i];
                if (Span(p.Min, p.Max) is not var (x0, y0, z0, x1, y1, z1)) { _large.Add(i); continue; }
                for (var x = x0; x <= x1; x++)
                    for (var y = y0; y <= y1; y++)
                        for (var z = z0; z <= z1; z++)
                            (_cells.TryGetValue((x, y, z), out var l) ? l : _cells[(x, y, z)] = []).Add(i);
            }
        }

        (long, long, long, long, long, long)? Span(Vec3 min, Vec3 max)
        {
            double x0 = Math.Floor(min.X / _size), y0 = Math.Floor(min.Y / _size), z0 = Math.Floor(min.Z / _size);
            double x1 = Math.Floor(max.X / _size), y1 = Math.Floor(max.Y / _size), z1 = Math.Floor(max.Z / _size);
            if (!double.IsFinite(x0 + y0 + z0 + x1 + y1 + z1) || (x1 - x0 + 1) * (y1 - y0 + 1) * (z1 - z0 + 1) > MaxCellsEach) return null;
            return ((long)x0, (long)y0, (long)z0, (long)x1, (long)y1, (long)z1);
        }

        /// <summary>The indices of the faces whose boxes may touch <paramref name="f"/>'s, each once, in ascending order (the plain loop's).</summary>
        public List<int> Near(Plane f)
        {
            _found.Clear();
            if (++_stamp == int.MaxValue) { Array.Clear(_seen); _stamp = 1; }
            // Twice the tolerance: the grid only narrows down, Touches decides.
            var t = new Vec3(2 * BoxTol, 2 * BoxTol, 2 * BoxTol);
            if (Span(f.Min - t, f.Max + t) is not var (x0, y0, z0, x1, y1, z1))
            {
                for (var i = 0; i < _seen.Length; i++) _found.Add(i);
                return _found;
            }
            foreach (var i in _large) if (_seen[i] != _stamp) { _seen[i] = _stamp; _found.Add(i); }
            for (var x = x0; x <= x1; x++)
                for (var y = y0; y <= y1; y++)
                    for (var z = z0; z <= z1; z++)
                        if (_cells.TryGetValue((x, y, z), out var l))
                            foreach (var i in l) if (_seen[i] != _stamp) { _seen[i] = _stamp; _found.Add(i); }
            _found.Sort();
            return _found;
        }
    }

    /// <summary>Whether the tessellator draws the edge: one face only (the body is open there), or a face folding from the first by more than the crease.</summary>
    static bool Drawn(Solid s, Topology topo, List<int> uses, double cos)
    {
        if (uses.Count == 1) return true;
        var first = s.Faces[topo.HalfEdges[uses[0]].Face].Normal;
        for (var i = 1; i < uses.Count; i++)
            if (Vec3.Dot(first, s.Faces[topo.HalfEdges[uses[i]].Face].Normal) < cos) return true;
        return false;
    }

    /// <summary>The stretches of edge a→b of face <paramref name="f"/> whose other side (across the edge, in the face's plane) lies inside one of the faces the plane goes on into.</summary>
    static void Cover(Plane f, List<int> onward, IReadOnlyList<Plane> neighbours, Vec3 a, Vec3 b, List<(double, double)> covered, List<int>? by, IReadOnlyList<int>? owner)
    {
        var across = Vec3.Cross(f.Normal, b - a);
        var l = across.Length;
        if (l < 1e-12) return;
        var off = across * (Beside / l);
        var mid = (a + b) * 0.5;
        // Across the edge means away from the face itself.
        if (Polygon2.Inside(f.Rings, f.Map(mid + off))) off = -off;
        // A face met tangentially goes on only where the edge lies on it: a parallel face a little off is another surface.
        foreach (var k in onward)
        {
            var n = neighbours[k];
            if (!n.Coplanar(f) && !n.Holds(a, b)) continue;
            var had = covered.Count;
            Polygon2.InsideIntervals(n.Rings, n.Map(a + off), n.Map(b + off), 0, 1, covered);
            // Each stretch added: whose it is.
            if (by != null) for (var i = had; i < covered.Count; i++) by.Add(owner![k]);
        }
    }

    /// <summary>The edges as the render mesh carries them: six floats a segment.</summary>
    public static float[] Flat(List<(Vec3 A, Vec3 B)> edges)
    {
        var o = new float[edges.Count * 6];
        for (var i = 0; i < edges.Count; i++)
        {
            var (a, b) = edges[i];
            o[i * 6] = (float)a.X; o[i * 6 + 1] = (float)a.Y; o[i * 6 + 2] = (float)a.Z;
            o[i * 6 + 3] = (float)b.X; o[i * 6 + 4] = (float)b.Y; o[i * 6 + 5] = (float)b.Z;
        }
        return o;
    }
}
