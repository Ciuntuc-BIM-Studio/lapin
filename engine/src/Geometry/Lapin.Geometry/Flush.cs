namespace Lapin.Geometry;

/// <summary>
/// A boolean's tool whose faces lie on its target's faces, moved a hair so the two never share a plane. A boolean on
/// faces only nearly coplanar (a tool built through a plane's sines and cosines, a box turned 17°) keeps slivers
/// of zero thickness, which come back as pairs of faces back to back (membranes) and loose edges. Only the faces
/// that lie on one of the target's, overlapping it, move; a vertex they share with faces that stay goes where its
/// faces' planes meet again, so the faces that stay keep their planes and the result's volume is exact.
/// </summary>
public static class Flush
{
    /// <summary>How far a face is moved off the target's (0.1 mm).</summary>
    public const double By = 1e-4;

    /// <summary>How near a face's corners must lie to the target's face for the two to count as one plane.</summary>
    public const double On = 1e-6;

    /// <summary>
    /// A cutter (a difference's tool, an intersection's other operand) with each face lying on a face of
    /// <paramref name="host"/> that faces the same way moved out of the host by <paramref name="by"/>.
    /// </summary>
    public static Solid Proud(Solid tool, Solid host, double by = By, double tol = On) => Move(tool, host, same: true, by, tol);

    /// <summary>
    /// A union's tool with each face lying on a face of <paramref name="host"/> that faces the other way (the two touching)
    /// moved into the host by <paramref name="by"/>, when the face lies within the host's, so nothing sticks out.
    /// </summary>
    public static Solid Sunk(Solid tool, Solid host, double by = By, double tol = On) => Move(tool, host, same: false, by, tol);

    /// <summary>The host's faces found by their normals (the same result); off only for the tests that compare with the plain loop.</summary>
    public static bool Indexed = !CacheSwitch.Off("flush");

    /// <summary>
    /// The tools moved before, by the content of the tool and the host and the numbers (decision 3993): a cutter is made
    /// proud of each part it cuts at every build of that part, and the same bodies give the same tool (32 MB).
    /// </summary>
    public static readonly MadeMemo Moved = new(32L << 20);

    static Solid Move(Solid t, Solid host, bool same, double by, double tol)
    {
        if (t.Faces.Length == 0 || host.Faces.Length == 0) return t;
        // Small pairs are quicker done again than looked up.
        if ((long)t.Faces.Length * host.Faces.Length < 4096) return MoveOnce(t, host, same, by, tol);
        var h = new MadeMemo.Hasher(same ? 2 : 3);
        var (ta, tb) = SolidHash.Of(t);
        var (ha, hb) = SolidHash.Of(host);
        h.Add(ta); h.Add(tb); h.Add(ha); h.Add(hb); h.Add(by); h.Add(tol);
        var moved = Moved.Get(h, () => MoveOnce(t, host, same, by, tol))!;
        // Nothing moved: the tool itself, as before (a caller may tell by reference).
        return SolidHash.Of(moved) == (ta, tb) ? t : moved;
    }

    static Solid MoveOnce(Solid t, Solid host, bool same, double by, double tol)
    {
        if (t.Faces.Length == 0 || host.Faces.Length == 0) return t;
        var n = t.Faces.Select(f => f.Normal.Normalized()).ToArray();
        var hn = host.Faces.Select(f => f.Normal.Normalized()).ToArray();
        var hd = host.Faces.Select((f, i) => Vec3.Dot(hn[i], host.Vertices[f.Outer[0]])).ToArray();
        var moved = new bool[t.Faces.Length];
        // Many faces each way (a dome cut by a dome): the host's faces by their normals, so a tool face tries only those turned
        // its way (the others fail the first test); whether a face moves is the same, since any one host face that passes moves it.
        var byNormal = Indexed && (long)t.Faces.Length * host.Faces.Length > 4096 ? new NormalIndex(hn) : null;
        for (var i = 0; i < t.Faces.Length; i++)
        {
            var f = t.Faces[i];
            if (byNormal != null)
            {
                foreach (var j in byNormal.Near(same ? n[i] : -n[i]))
                {
                    if (Try(i, f, j)) { moved[i] = true; break; }
                }
                continue;
            }
            for (var j = 0; j < host.Faces.Length && !moved[i]; j++) moved[i] = Try(i, f, j);
        }
        bool Try(int i, Face f, int j)
        {
            var dot = Vec3.Dot(hn[j], n[i]);
            if (same ? dot < 1 - 1e-9 : dot > -1 + 1e-9) return false;
            if (!Loops(f).SelectMany(l => l).All(v => Math.Abs(Vec3.Dot(hn[j], t.Vertices[v]) - hd[j]) < tol)) return false;
            return same ? Overlap(t, f, host, host.Faces[j], hn[j]) : Within(t, f, host, host.Faces[j], hn[j], tol);
        }
        if (!moved.Any(x => x)) return t;
        var inc = Enumerable.Range(0, t.Vertices.Length).Select(_ => new List<int>()).ToArray();
        for (var i = 0; i < t.Faces.Length; i++)
            foreach (var v in Loops(t.Faces[i]).SelectMany(l => l))
                if (!inc[v].Contains(i)) inc[v].Add(i);
        // A face on one plane with a moved face it shares a corner with (an outline with a point midway along an edge
        // makes two side faces in line) moves with it, so the corner between them has one place to go.
        var plane = t.Faces.Select((f, i) => Vec3.Dot(n[i], t.Vertices[f.Outer[0]])).ToArray();
        bool OnePlane(int i, int j) => Vec3.Dot(n[i], n[j]) > 1 - 1e-9 && Math.Abs(plane[i] - plane[j]) < tol;
        for (var grew = true; grew;)
        {
            grew = false;
            for (var v = 0; v < inc.Length; v++)
                foreach (var i in inc[v])
                    if (!moved[i] && inc[v].Any(j => moved[j] && OnePlane(i, j)))
                    {
                        // A union's tool only sinks a face that lies within the host's: one beside it would stick out.
                        if (!same) return t;
                        moved[i] = grew = true;
                    }
        }
        var verts = t.Vertices.ToArray();
        for (var v = 0; v < verts.Length; v++)
        {
            if (!inc[v].Any(i => moved[i])) continue;
            // The planes meeting at the corner, each once (faces in line are one), and how far each moves.
            var planes = new List<(Vec3 N, double D)>();
            foreach (var i in inc[v])
                if (!planes.Any(p => Vec3.Dot(p.N, n[i]) > 1 - 1e-9)) planes.Add((n[i], moved[i] ? by : 0));
            var d = Corner(planes);
            // Faces meeting at a hairline angle would send the corner far: the tool is left as it was.
            if (d is not { } dv || !double.IsFinite(dv.X + dv.Y + dv.Z) || dv.Length > 20 * Math.Abs(by)) return t;
            verts[v] += dv;
        }
        return new Solid(verts, t.Faces, t.Tag);
    }

    /// <summary>
    /// The least move δ of a corner putting it on each plane moved (n·δ = D): exact for one plane, two (in their span)
    /// or three; more, the least squares. Exact solutions keep corners in line along an edge in line, so a face's
    /// outline with a point midway along an edge stays straight there.
    /// </summary>
    static Vec3? Corner(List<(Vec3 N, double D)> p)
    {
        if (p.Count == 1) return p[0].N * p[0].D;
        if (p.Count == 2)
        {
            var g = Vec3.Dot(p[0].N, p[1].N);
            var det2 = 1 - g * g;
            if (det2 < 1e-12) return null;
            return p[0].N * ((p[0].D - g * p[1].D) / det2) + p[1].N * ((p[1].D - g * p[0].D) / det2);
        }
        foreach (var w in new[] { 0.0, 1e-12 })
        {
            // Σ n nᵀ δ = Σ n D; a whisker of |δ|² only when the normals all lie in one plane (round an axis).
            double a00 = w, a01 = 0, a02 = 0, a11 = w, a12 = 0, a22 = w, b0 = 0, b1 = 0, b2 = 0;
            foreach (var (q, dd) in p)
            {
                a00 += q.X * q.X; a01 += q.X * q.Y; a02 += q.X * q.Z; a11 += q.Y * q.Y; a12 += q.Y * q.Z; a22 += q.Z * q.Z;
                b0 += q.X * dd; b1 += q.Y * dd; b2 += q.Z * dd;
            }
            var det = a00 * (a11 * a22 - a12 * a12) - a01 * (a01 * a22 - a12 * a02) + a02 * (a01 * a12 - a11 * a02);
            if (w == 0 && Math.Abs(det) < 1e-9) continue;
            var dx = b0 * (a11 * a22 - a12 * a12) - a01 * (b1 * a22 - a12 * b2) + a02 * (b1 * a12 - a11 * b2);
            var dy = a00 * (b1 * a22 - b2 * a12) - b0 * (a01 * a22 - a12 * a02) + a02 * (a01 * b2 - b1 * a02);
            var dz = a00 * (a11 * b2 - a12 * b1) - a01 * (a01 * b2 - b1 * a02) + b0 * (a01 * a12 - a11 * a02);
            return new Vec3(dx / det, dy / det, dz / det);
        }
        return null;
    }

    static IEnumerable<int[]> Loops(Face f) => f.Holes.Prepend(f.Outer);

    /// <summary>
    /// Unit normals by cells of 1e-4 on each axis. Two unit normals whose dot is over 1 − 1e-9 differ by under 4.5e-5 on every
    /// axis, so they lie in the same cell or in one next to it: <see cref="Near"/> gives every normal that may pass (and others).
    /// </summary>
    sealed class NormalIndex
    {
        const double Cell = 1e-4;
        readonly Dictionary<(long, long, long), List<int>> _cells = [];
        readonly List<int> _odd = [];
        readonly int _count;

        public NormalIndex(Vec3[] normals)
        {
            _count = normals.Length;
            for (var i = 0; i < normals.Length; i++)
            {
                if (Key(normals[i]) is not { } k) { _odd.Add(i); continue; }
                (_cells.TryGetValue(k, out var l) ? l : _cells[k] = []).Add(i);
            }
        }

        static (long, long, long)? Key(Vec3 v) =>
            double.IsFinite(v.X + v.Y + v.Z) ? ((long)Math.Floor(v.X / Cell), (long)Math.Floor(v.Y / Cell), (long)Math.Floor(v.Z / Cell)) : null;

        public IEnumerable<int> Near(Vec3 n)
        {
            // A normal that is not a number passes the first test against any (NaN compares false): all of them, as the plain loop.
            if (Key(n) is not var (x, y, z)) { for (var i = 0; i < _count; i++) yield return i; yield break; }
            foreach (var i in _odd) yield return i;
            for (var dx = -1; dx <= 1; dx++)
                for (var dy = -1; dy <= 1; dy++)
                    for (var dz = -1; dz <= 1; dz++)
                        if (_cells.TryGetValue((x + dx, y + dy, z + dz), out var l))
                            foreach (var i in l) yield return i;
        }
    }

    /// <summary>How deep two faces on one plane must overlap, across every edge of a pair of their triangles, to share area (1 µm).</summary>
    const double Share = 1e-6;

    /// <summary>
    /// The two faces on one plane share some area: a triangle of one and a triangle of the other overlap by more than
    /// <see cref="Share"/> across each of the six edges (a separating-axis test, exact for triangles), so faces that only
    /// touch along an edge or at a corner do not count, and two crossing faces do, though neither holds a point of the other's middle.
    /// </summary>
    static bool Overlap(Solid a, Face fa, Solid b, Face fb, Vec3 normal)
    {
        var (u, v) = VecMath.PlaneBasis(normal);
        var ta = Tris(a, fa, normal, u, v);
        var tb = Tris(b, fb, normal, u, v);
        if (ta.Count == 0 || tb.Count == 0 || !Boxes(Box(ta), Box(tb))) return false;
        foreach (var x in ta)
        {
            var bx = Box([x]);
            foreach (var y in tb)
                if (Boxes(bx, Box([y])) && Overlap(x, y)) return true;
        }
        return false;
    }

    /// <summary>A face's triangles in the plane's (u, v).</summary>
    static List<Vec2[]> Tris(Solid s, Face f, Vec3 normal, Vec3 u, Vec3 v) =>
        Triangulator.Face(s.Vertices, f.Outer, f.Holes, normal)
            .Select(t => new[] { VecMath.Project(s.Vertices[t.A], u, v), VecMath.Project(s.Vertices[t.B], u, v), VecMath.Project(s.Vertices[t.C], u, v) })
            .Where(t => Math.Abs(Vec2.Cross(t[1] - t[0], t[2] - t[0])) > 1e-18).ToList();

    static (Vec2 Min, Vec2 Max) Box(IEnumerable<Vec2[]> tris)
    {
        double x0 = double.MaxValue, y0 = double.MaxValue, x1 = double.MinValue, y1 = double.MinValue;
        foreach (var t in tris)
            foreach (var p in t) { x0 = Math.Min(x0, p.X); y0 = Math.Min(y0, p.Y); x1 = Math.Max(x1, p.X); y1 = Math.Max(y1, p.Y); }
        return (new Vec2(x0, y0), new Vec2(x1, y1));
    }

    static bool Boxes((Vec2 Min, Vec2 Max) a, (Vec2 Min, Vec2 Max) b) =>
        a.Min.X < b.Max.X - Share && b.Min.X < a.Max.X - Share && a.Min.Y < b.Max.Y - Share && b.Min.Y < a.Max.Y - Share;

    /// <summary>Two triangles overlap by more than <see cref="Share"/> across each of their edges: their insides meet.</summary>
    static bool Overlap(Vec2[] a, Vec2[] b)
    {
        static bool Apart(Vec2[] s, Vec2[] t)
        {
            for (var i = 0; i < 3; i++)
            {
                var e = s[(i + 1) % 3] - s[i];
                var len = e.Length;
                if (len < 1e-15) continue;
                var axis = new Vec2(-e.Y / len, e.X / len);
                double s0 = double.MaxValue, s1 = double.MinValue, t0 = double.MaxValue, t1 = double.MinValue;
                foreach (var p in s) { var d = Vec2.Dot(p, axis); s0 = Math.Min(s0, d); s1 = Math.Max(s1, d); }
                foreach (var p in t) { var d = Vec2.Dot(p, axis); t0 = Math.Min(t0, d); t1 = Math.Max(t1, d); }
                if (Math.Min(s1, t1) - Math.Max(s0, t0) <= Share) return true;
            }
            return false;
        }
        return !Apart(a, b) && !Apart(b, a);
    }

    /// <summary>
    /// The tool's face lies within the host's, holes and notches respected, exactly in the plane: every corner of it in or
    /// on the host's face (within <paramref name="tol"/>), no edge of it crossing an edge of the host's outline or holes,
    /// no corner of the host's (a notch's, a hole's) strictly inside it, and the area it shares with the host's triangles
    /// all of its own but a band <paramref name="tol"/> wide round its outline (which catches a notch or a hole whose edges
    /// lie along its own). An L- or U-shaped host with a tool spanning its notch, or a tool over a hole, is not within.
    /// </summary>
    static bool Within(Solid a, Face fa, Solid b, Face fb, Vec3 normal, double tol)
    {
        var (u, v) = VecMath.PlaneBasis(normal);
        var ta = Tris(a, fa, normal, u, v);
        var tb = Tris(b, fb, normal, u, v);
        if (ta.Count == 0 || tb.Count == 0) return false;
        var (boxA, boxB) = (Box(ta), Box(tb));
        if (boxA.Min.X < boxB.Min.X - tol || boxA.Min.Y < boxB.Min.Y - tol || boxA.Max.X > boxB.Max.X + tol || boxA.Max.Y > boxB.Max.Y + tol) return false;
        List<Vec2> P(Solid s, int[] loop) => loop.Select(i => VecMath.Project(s.Vertices[i], u, v)).ToList();
        var la = Loops(fa).Select(l => P(a, l)).ToList();
        var lb = Loops(fb).Select(l => P(b, l)).ToList();
        bool On(List<List<Vec2>> loops, Vec2 p) => loops.Any(l => Near(l, p, tol));
        bool In(List<List<Vec2>> loops, Vec2 p) => Polygon2.Contains(loops[0], p) && !loops.Skip(1).Any(h => Polygon2.Contains(h, p));
        // The tool's corners in or on the host's face.
        if (!la.SelectMany(l => l).All(p => On(lb, p) || In(lb, p))) return false;
        // No corner of the host's strictly inside the tool's (a notch's corner, a hole under it).
        if (lb.SelectMany(l => l).Any(p => p.X > boxA.Min.X && p.X < boxA.Max.X && p.Y > boxA.Min.Y && p.Y < boxA.Max.Y && In(la, p) && !On(la, p))) return false;
        // No edge of the tool's crossing one of the host's.
        foreach (var x in la)
            for (var i = 0; i < x.Count; i++)
            {
                var (p0, p1) = (x[i], x[(i + 1) % x.Count]);
                foreach (var y in lb)
                    for (var k = 0; k < y.Count; k++)
                        if (Cross(p0, p1, y[k], y[(k + 1) % y.Count], tol)) return false;
            }
        // The area shared: the host's triangles are disjoint, so a tool triangle's clips by them sum to its part within.
        double area = 0, shared = 0, rim = 0;
        foreach (var l in la)
            for (var i = 0; i < l.Count; i++) rim += (l[(i + 1) % l.Count] - l[i]).Length;
        foreach (var x in ta)
        {
            area += Math.Abs(Vec2.Cross(x[1] - x[0], x[2] - x[0])) / 2;
            var bx = Box([x]);
            foreach (var y in tb)
            {
                var by = Box([y]);
                if (bx.Min.X >= by.Max.X || by.Min.X >= bx.Max.X || bx.Min.Y >= by.Max.Y || by.Min.Y >= bx.Max.Y) continue;
                shared += Clip(x, y);
            }
        }
        return area - shared <= tol * rim + 1e-15;
    }

    /// <summary>Two segments cross properly: each one's ends more than <paramref name="tol"/> to either side of the other's line.</summary>
    static bool Cross(Vec2 p0, Vec2 p1, Vec2 q0, Vec2 q1, double tol)
    {
        if (Math.Max(p0.X, p1.X) < Math.Min(q0.X, q1.X) || Math.Max(q0.X, q1.X) < Math.Min(p0.X, p1.X)
            || Math.Max(p0.Y, p1.Y) < Math.Min(q0.Y, q1.Y) || Math.Max(q0.Y, q1.Y) < Math.Min(p0.Y, p1.Y)) return false;
        static bool Sides(Vec2 a, Vec2 b, Vec2 c, Vec2 d, double tol)
        {
            var e = b - a;
            var len = e.Length;
            if (len < 1e-15) return false;
            var dc = Vec2.Cross(e, c - a) / len;
            var dd = Vec2.Cross(e, d - a) / len;
            return (dc > tol && dd < -tol) || (dc < -tol && dd > tol);
        }
        return Sides(p0, p1, q0, q1, tol) && Sides(q0, q1, p0, p1, tol);
    }

    /// <summary>The area two triangles share: one clipped by the other's three edges (Sutherland–Hodgman, both convex).</summary>
    static double Clip(Vec2[] s, Vec2[] t)
    {
        var c = Vec2.Cross(t[1] - t[0], t[2] - t[0]) > 0 ? t : [t[0], t[2], t[1]];
        var poly = new List<Vec2>(s);
        for (var i = 0; i < 3 && poly.Count > 0; i++)
        {
            var (e0, e1) = (c[i], c[(i + 1) % 3]);
            var e = e1 - e0;
            poly = Polygon2.ClipHalf(poly, p => Vec2.Cross(e, p - e0));
        }
        return poly.Count < 3 ? 0 : Math.Abs(Polygon2.SignedArea(poly));
    }

    static bool Near(List<Vec2> ring, Vec2 p, double tol)
    {
        for (var i = 0; i < ring.Count; i++)
            if (Polyline2.SegmentDistance(p, ring[i], ring[(i + 1) % ring.Count]) <= tol) return true;
        return false;
    }
}
