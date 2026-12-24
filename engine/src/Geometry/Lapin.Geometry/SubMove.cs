namespace Lapin.Geometry;

/// <summary>
/// A solid's corners moved, its faces following (docs/plan-studio-move-edges.md S1, decisions 4427–4438): an edge or a vertex picked
/// is moved by one vector; every face using it follows. A face stays one flat face whenever the move keeps it flat; one that would
/// not is folded minimally, never warped: it keeps the part holding none of the moved corners (on its old plane) and the strip
/// between that part and each run of moved corners is folded (the ear at a single corner; a fan from the corner before the run, or
/// with <see cref="Fold.Other"/> after it, for longer runs; a single corner with <see cref="Fold.Other"/> fans the whole face from
/// itself, the quad's other diagonal). A concave face whose ear would lie outside it is fanned from the moved corner. A line across a
/// face is first imprinted (<see cref="Imprint"/>): the face split along it, the neighbours across its ends given the new corner.
/// <para>
/// Nothing is chorded again: the corners move as they are, so a curve's pieces stay the pieces <see cref="Chords"/> made of it. The
/// result is checked, and refused with a reason rather than made, when a face would close up or turn over, a corner would land on
/// another, the solid would cross itself, turn inside out or be left open.
/// </para>
/// </summary>
public static class SubMove
{
    /// <summary>Which way a face that cannot stay flat is folded.</summary>
    public enum Fold { Auto, Other }

    /// <summary>The moved solid, or why the move is refused; <see cref="Folded"/>: how many faces were folded.</summary>
    public sealed record Outcome(Solid? Solid, string? Refused, int Folded = 0);

    /// <summary>How near a picked point must be to a corner (or a line's end to the face's edge) to be taken for it: 0.1 mm.</summary>
    public const double Reach = 1e-4;

    /// <summary>How far from a triangle's plane (m) an edge's end may lie and still be taken as on it.</summary>
    const double Eps = 1e-9;

    sealed class WFace(List<int> outer, List<List<int>> holes, Vec3 normal, string? tag)
    {
        public List<int> Outer = outer;
        public List<List<int>> Holes = holes;
        public Vec3 Normal = normal;
        public readonly string? Tag = tag;
        public IEnumerable<List<int>> Loops => Holes.Prepend(Outer);
    }

    static List<WFace> Work(Solid s) => s.Faces.Select(f => new WFace([.. f.Outer], f.Holes.Select(h => h.ToList()).ToList(), f.Normal, f.Tag)).ToList();

    /// <summary>
    /// The corners nearest <paramref name="picks"/> moved by <paramref name="by"/>; with <paramref name="imprint"/>, those lines
    /// (each a chain of points lying on one face, its ends on the face's edges, or lines meeting one another inside it that make such
    /// paths together) imprinted first, so their points are corners to pick; with <paramref name="loops"/>, each closed loop lying
    /// inside a face raised by the same vector as a plateau standing on it (or sunk as a pocket), its sides one flat face per side of
    /// the loop (S4).
    /// </summary>
    public static Outcome Apply(Solid solid, IReadOnlyList<Vec3> picks, Vec3 by, Fold fold = Fold.Auto,
        IReadOnlyList<IReadOnlyList<Vec3>>? imprint = null, double reach = Reach, IReadOnlyList<IReadOnlyList<Vec3>>? loops = null)
    {
        var s = solid;
        if (imprint is { Count: > 0 })
        {
            var (done, why) = Imprint(solid, imprint, reach);
            if (done == null) return new Outcome(null, why);
            s = done;
        }
        var raise = loops is { Count: > 0 };
        if (picks.Count == 0 && !raise) return new Outcome(null, "nothing is picked to move.");
        var o = picks.Count > 0 ? Move(s, picks, by, fold, reach) : new Outcome(s, null);
        if (o.Solid == null || !raise || by.Length < Tolerance.Distance) return o;
        var r = Raise(o.Solid, loops!, by, reach);
        return r with { Folded = r.Folded + o.Folded };
    }

    static Outcome Move(Solid s, IReadOnlyList<Vec3> picks, Vec3 by, Fold fold, double reach)
    {
        var moved = new HashSet<int>();
        foreach (var p in picks)
        {
            var best = -1;
            var bestD = reach * reach;
            for (var i = 0; i < s.Vertices.Length; i++)
            {
                var d = Vec3.DistanceSquared(s.Vertices[i], p);
                if (d <= bestD) { bestD = d; best = i; }
            }
            if (best < 0) return new Outcome(null, $"the point picked at {p} is not a corner of the solid.");
            moved.Add(best);
        }
        if (by.Length < Tolerance.Distance) return new Outcome(s, null);

        var old = s.Vertices;
        var now = (Vec3[])old.Clone();
        foreach (var i in moved) now[i] = old[i] + by;

        // A corner landing on another (SketchUp would weld them; Lapin refuses, decision 4428's Q3).
        foreach (var i in moved)
            for (var j = 0; j < now.Length; j++)
                if (j != i && Vec3.DistanceSquared(now[i], now[j]) < Tolerance.Distance * Tolerance.Distance)
                    return new Outcome(null, $"the move would bring the corner at {old[i]} onto another corner, at {now[j]}: move it less, or elsewhere.");

        var inputs = new List<FaceInput>();
        var touched = new List<bool>();
        var folded = 0;
        foreach (var f in s.Faces)
        {
            var loops = f.Holes.Prepend(f.Outer).ToList();
            if (!loops.Any(l => l.Any(moved.Contains)))
            {
                inputs.Add(new FaceInput(f.Outer, f.Holes, f.Normal, f.Tag));
                touched.Add(false);
                continue;
            }
            var raw = VecMath.NewellNormal(f.Outer.Select(i => now[i]).ToArray());
            if (raw.Length < 1e-10) return new Outcome(null, "the move would close a face up: move it less.");
            var n = raw.Normalized();
            if (Flat(now, loops, n))
            {
                if (Vec3.Dot(n, f.Normal) <= 0) return new Outcome(null, "the move would turn a face over: move it less.");
                if (loops.Any(l => !Simple(now, l, n))) return new Outcome(null, "the move would make a face cross itself: move it less.");
                inputs.Add(new FaceInput(f.Outer, f.Holes, n, f.Tag));
                touched.Add(true);
                continue;
            }
            if (f.Holes.Length > 0) return new Outcome(null, "a face with a hole in it would have to fold, which is not done yet: move the corners within its plane, or split it with a line first.");
            var pieces = Pieces(f.Outer, moved, old, now, f.Normal, fold);
            if (pieces == null) return new Outcome(null, "a face would fold over itself: move it less, or split it with a line first.");
            foreach (var piece in pieces)
            {
                var pn = VecMath.NewellNormal(piece.Select(i => now[i]).ToArray());
                if (pn.Length < 1e-10) return new Outcome(null, "the move would close a face up: move it less.");
                if (Vec3.Dot(pn, f.Normal) <= 0) return new Outcome(null, "the move would turn a face over: move it less.");
                inputs.Add(new FaceInput([.. piece], null, pn.Normalized(), f.Tag));
                touched.Add(true);
            }
            folded++;
        }

        return Checked(SolidBuilder.Make(now, inputs, s.Tag, weld: false), inputs.Count, touched, folded);
    }

    /// <summary>
    /// A moved solid checked: only the faces the move touched can open the solid, turn it inside out or cross it, so they are checked
    /// there (a big body's other faces are not walked again, docs/plan-studio-move-edges.md §7).
    /// </summary>
    static Outcome Checked(Solid result, int faces, List<bool> touched, int folded)
    {
        if (result.Faces.Length != faces) return new Outcome(null, "the move would close a face up: move it less.");
        if (OpenAround(result, touched)) return new Outcome(null, "the move would leave the solid open.");
        if (!(Volume(result) > 1e-12)) return new Outcome(null, "the move would turn the solid inside out.");
        if (Crosses(result, touched)) return new Outcome(null, "the solid would cross itself: move it less, or the other way.");
        return new Outcome(result, null, folded);
    }

    /// <summary>
    /// Closed loops lying inside faces raised by <paramref name="by"/> (docs/plan-studio-move-edges.md §4.3, S4): the face keeps the
    /// loop as a hole, the loop moved is a face of its own facing the same way, and each side of the loop becomes a flat side between
    /// the two (a parallelogram: nothing folds). Raised off the face it is a plateau standing on it; sunk into it, a pocket.
    /// </summary>
    static Outcome Raise(Solid s, IReadOnlyList<IReadOnlyList<Vec3>> loops, Vec3 by, double reach)
    {
        var verts = s.Vertices.ToList();
        var faces = Work(s);
        var touched = new HashSet<WFace>();
        foreach (var given in loops)
        {
            var loop = given.ToList();
            if (loop.Count > 1 && Vec3.DistanceSquared(loop[0], loop[^1]) <= reach * reach) loop.RemoveAt(loop.Count - 1);
            if (loop.Count < 3) return new Outcome(null, "a loop needs three points.");
            var host = faces.FirstOrDefault(f => Holds(verts, f, loop, reach));
            if (host == null) return new Outcome(null, "the loop does not lie inside a face of the solid: draw it within one, clear of its edges.");
            var n = host.Normal.Normalized();
            if (Math.Abs(Vec3.Dot(by, n)) < 1e-9) return new Outcome(null, "the loop would only slide on its face: move it off the face to raise it.");
            if (Vec3.Dot(VecMath.NewellNormal([.. loop]), n) < 0) loop.Reverse();
            var (u, v) = VecMath.PlaneBasis(n);
            var loop2 = loop.Select(p => VecMath.Project(p, u, v)).ToList();
            if (host.Holes.Any(h => Polygon2.Contains(loop2, VecMath.Project(verts[h[0]], u, v))))
                return new Outcome(null, "the loop holds a hole of the face: draw it clear of the hole.");
            var b = new List<int>();
            var t = new List<int>();
            foreach (var p in loop) { b.Add(verts.Count); verts.Add(p); }
            foreach (var p in loop) { t.Add(verts.Count); verts.Add(p + by); }
            host.Holes.Add(Enumerable.Reverse(b).ToList());
            touched.Add(host);
            var top = new WFace(t, [], n, host.Tag);
            faces.Add(top);
            touched.Add(top);
            for (var k = 0; k < loop.Count; k++)
            {
                var j = (k + 1) % loop.Count;
                List<int> quad = [b[k], b[j], t[j], t[k]];
                var qn = VecMath.NewellNormal([.. quad.Select(i => verts[i])]);
                if (qn.Length < 1e-12) return new Outcome(null, "the move would close a face up: move it less.");
                var side = new WFace(quad, [], qn.Normalized(), host.Tag);
                faces.Add(side);
                touched.Add(side);
            }
        }
        var inputs = faces.Select(f => new FaceInput([.. f.Outer], f.Holes.Select(h => h.ToArray()).ToArray(), f.Normal, f.Tag)).ToList();
        return Checked(SolidBuilder.Make(verts, inputs, s.Tag, weld: false), inputs.Count, [.. faces.Select(touched.Contains)], 0);
    }

    /// <summary>Whether a closed loop lies inside a face: on its plane, every point and side inside it, none on its edges or in its holes.</summary>
    static bool Holds(List<Vec3> verts, WFace f, List<Vec3> loop, double reach)
    {
        var n = f.Normal.Normalized();
        var o = verts[f.Outer[0]];
        if (loop.Any(p => Math.Abs(Vec3.Dot(p - o, n)) > reach)) return false;
        var (u, v) = VecMath.PlaneBasis(n);
        Vec2 L(Vec3 p) => VecMath.Project(p, u, v);
        var outer2 = f.Outer.Select(i => L(verts[i])).ToList();
        var holes2 = f.Holes.Select(h => h.Select(i => L(verts[i])).ToList()).ToList();
        bool In(Vec3 p) => Polygon2.Contains(outer2, L(p)) && !holes2.Any(h => Polygon2.Contains(h, L(p)));
        if (!loop.All(p => In(p) && OnLoop(verts, f.Outer, p, reach) == null && f.Holes.All(h => OnLoop(verts, h, p, reach) == null))
            || !loop.Select((p, k) => (p + loop[(k + 1) % loop.Count]) * 0.5).All(In)) return false;
        // No side of it meets an edge of the face or of its holes anywhere along it, not only at its middle (audit E12).
        var loop2 = loop.Select(L).ToList();
        return !Meets(loop2, true, outer2) && !holes2.Any(h => Meets(loop2, true, h));
    }

    /// <summary>Whether a chain of points (closed: a loop) meets a closed loop's edges anywhere, touching included.</summary>
    static bool Meets(IReadOnlyList<Vec2> chain, bool closed, IReadOnlyList<Vec2> loop)
    {
        var sides = closed ? chain.Count : chain.Count - 1;
        for (var k = 0; k < sides; k++)
            for (var j = 0; j < loop.Count; j++)
                if (SegmentsMeet(chain[k], chain[(k + 1) % chain.Count], loop[j], loop[(j + 1) % loop.Count])) return true;
        return false;
    }

    /// <summary>Whether two segments cross each other at a point inside both (a touch at an end, or along a line, is not a crossing).</summary>
    static bool SegmentsCross(Vec2 a, Vec2 b, Vec2 c, Vec2 d)
    {
        double O(Vec2 p, Vec2 q, Vec2 r) => Vec2.Cross(q - p, r - p);
        double d1 = O(c, d, a), d2 = O(c, d, b), d3 = O(a, b, c), d4 = O(a, b, d);
        const double e = 1e-12;
        return ((d1 > e && d2 < -e) || (d1 < -e && d2 > e)) && ((d3 > e && d4 < -e) || (d3 < -e && d4 > e));
    }

    /// <summary>
    /// Lines imprinted on the faces they lie on: each chain of points (a line, a polyline) lying in one face's plane, its ends on that
    /// face's outer edge and its other points inside the face, splits the face in two along it. An end in the middle of an edge becomes a
    /// corner of both faces that edge lies between, so the solid stays closed. Lines that meet inside a face (a ridge and the hips
    /// running from its ends to the corners, drawn one by one) are imprinted as the paths they make together from edge to edge, each
    /// path's points then edges of the face for the next. Refused, with a reason, for a line that lies on no face, stops short of the
    /// face's edges, runs along an edge or leaves the face.
    /// </summary>
    public static (Solid? Solid, string? Refused) Imprint(Solid solid, IReadOnlyList<IReadOnlyList<Vec3>> chains, double reach = Reach)
    {
        var verts = solid.Vertices.ToList();
        var faces = Work(solid);
        // The lines as one graph: their points (one where they meet) and their sides.
        var nodes = new List<Vec3>();
        int Node(Vec3 p)
        {
            for (var i = 0; i < nodes.Count; i++) if (Vec3.DistanceSquared(nodes[i], p) <= reach * reach) return i;
            nodes.Add(p);
            return nodes.Count - 1;
        }
        var sides = new List<(int A, int B)>();
        foreach (var chain in chains)
        {
            if (chain.Count < 2) return (null, "a line needs two points.");
            for (var k = 0; k + 1 < chain.Count; k++)
            {
                var (a, b) = (Node(chain[k]), Node(chain[k + 1]));
                if (a != b && !sides.Any(x => (x.A == a && x.B == b) || (x.A == b && x.B == a))) sides.Add((a, b));
            }
        }
        // A point on a face's outer edge: a path may end there (the paths imprinted become such edges).
        var edge = nodes.Select(p => faces.Any(f => OnFacePlane(verts, f, p, reach) && OnLoop(verts, f.Outer, p, reach) != null)).ToArray();
        var used = new bool[sides.Count];
        while (used.Any(u => !u))
        {
            List<int>? path = null;
            for (var start = 0; start < nodes.Count && path == null; start++)
                if (edge[start]) path = PathFrom(start, sides, used, edge);
            if (path == null)
            {
                var left = Enumerable.Range(0, sides.Count).Where(i => !used[i]).Select(i => nodes[sides[i].A]).ToList();
                var lies = left.Any(p => faces.Any(f => OnFacePlane(verts, f, p, reach)));
                return (null, lies ? "the line does not reach the face's edges at both ends: draw it from edge to edge." : "the line does not lie on a face of the solid.");
            }
            if (ImprintOne(verts, faces, [.. path.Select(i => nodes[i])], reach) is { } why) return (null, why);
            foreach (var i in path) edge[i] = true;
        }
        var inputs = faces.Select(f => new FaceInput([.. f.Outer], f.Holes.Select(h => h.ToArray()).ToArray(), f.Normal, f.Tag));
        var s = SolidBuilder.Make(verts, inputs, solid.Tag, weld: false);
        return Measure.OpenEdges(s) == 0 ? (s, null) : (null, "the line could not be imprinted without opening the solid.");
    }

    /// <summary>
    /// A path of the lines' sides not yet imprinted from a point on an edge, through points inside the face, to another point on an
    /// edge (the sides taken marked used); null when none leaves <paramref name="start"/>.
    /// </summary>
    static List<int>? PathFrom(int start, List<(int A, int B)> sides, bool[] used, bool[] edge)
    {
        var path = new List<int> { start };
        var taken = new List<int>();
        bool Walk(int at)
        {
            for (var i = 0; i < sides.Count; i++)
            {
                if (used[i] || taken.Contains(i)) continue;
                var next = sides[i].A == at ? sides[i].B : sides[i].B == at ? sides[i].A : -1;
                if (next < 0 || path.Contains(next)) continue;
                path.Add(next);
                taken.Add(i);
                if (edge[next] || Walk(next)) return true;
                path.RemoveAt(path.Count - 1);
                taken.RemoveAt(taken.Count - 1);
            }
            return false;
        }
        if (!Walk(start)) return null;
        foreach (var i in taken) used[i] = true;
        return path;
    }

    static bool OnFacePlane(List<Vec3> verts, WFace f, Vec3 p, double reach) => Math.Abs(Vec3.Dot(p - verts[f.Outer[0]], f.Normal.Normalized())) <= reach;

    static string? ImprintOne(List<Vec3> verts, List<WFace> faces, IReadOnlyList<Vec3> chain, double reach)
    {
        if (chain.Count < 2) return "a line needs two points.";
        var onPlane = false;
        foreach (var f in faces)
        {
            var o = verts[f.Outer[0]];
            if (chain.Any(p => Math.Abs(Vec3.Dot(p - o, f.Normal)) > reach)) continue;
            var (u, v) = VecMath.PlaneBasis(f.Normal);
            Vec2 L(Vec3 p) => VecMath.Project(p, u, v);
            var outer2 = f.Outer.Select(i => L(verts[i])).ToList();
            // Only a face that holds the line: its points inside or on it.
            if (!chain.All(p => Polygon2.Contains(outer2, L(p), reach))) continue;
            onPlane = true;
            var a = OnLoop(verts, f.Outer, chain[0], reach);
            var b = OnLoop(verts, f.Outer, chain[^1], reach);
            if (a == null || b == null) continue;
            for (var k = 1; k + 1 < chain.Count; k++)
            {
                var q = L(chain[k]);
                if (!Polygon2.Contains(outer2, q) || OnLoop(verts, f.Outer, chain[k], reach) != null) return "the line's middle points must lie inside the face.";
                if (f.Holes.Any(h => Polygon2.Contains(h.Select(i => L(verts[i])).ToList(), q))) return "the line crosses a hole of the face.";
            }
            // Its middles inside the face (a straight line across a concave face may leave it), never across its edges.
            var holes2 = f.Holes.Select(h => h.Select(i => L(verts[i])).ToList()).ToList();
            for (var k = 0; k + 1 < chain.Count; k++)
            {
                var m = L((chain[k] + chain[k + 1]) * 0.5);
                if (!Polygon2.Contains(outer2, m) || holes2.Any(h => Polygon2.Contains(h, m)))
                    return "the line leaves the face: draw it within it.";
            }
            // Nor anywhere else along it (audit E12): no side of it meets a hole, or crosses the face's outline (its ends lie on it).
            var chain2 = chain.Select(L).ToList();
            if (holes2.Any(h => Meets(chain2, false, h))) return "the line crosses a hole of the face.";
            for (var k = 0; k + 1 < chain2.Count; k++)
                for (var j = 0; j < outer2.Count; j++)
                    if (SegmentsCross(chain2[k], chain2[k + 1], outer2[j], outer2[(j + 1) % outer2.Count])) return "the line leaves the face: draw it within it.";
            var ia = Corner(verts, faces, f, a.Value, chain[0]);
            // Found again: the first end may have split the edge the second lies on.
            if (OnLoop(verts, f.Outer, chain[^1], reach) is not { } b2) return "the line does not reach the face's edges at both ends: draw it from edge to edge.";
            var ib = Corner(verts, faces, f, b2, chain[^1]);
            if (ia == ib) return "the line starts and ends at one point: it splits nothing.";
            var inner = new List<int>();
            for (var k = 1; k + 1 < chain.Count; k++) { inner.Add(verts.Count); verts.Add(chain[k]); }
            var loop = f.Outer;
            var pa = loop.IndexOf(ia);
            var pb = loop.IndexOf(ib);
            var n = loop.Count;
            if (inner.Count == 0 && ((pa + 1) % n == pb || (pb + 1) % n == pa)) return "the line runs along an edge of the face: it splits nothing.";
            var one = new List<int>();
            for (var k = pa; ; k = (k + 1) % n) { one.Add(loop[k]); if (k == pb) break; }
            for (var k = inner.Count - 1; k >= 0; k--) one.Add(inner[k]);
            var two = new List<int>();
            for (var k = pb; ; k = (k + 1) % n) { two.Add(loop[k]); if (k == pa) break; }
            two.AddRange(inner);
            var one2 = one.Select(i => L(verts[i])).ToList();
            var holesOne = f.Holes.Where(h => Polygon2.Contains(one2, L(verts[h[0]]))).ToList();
            var holesTwo = f.Holes.Where(h => !holesOne.Contains(h)).ToList();
            var at = faces.IndexOf(f);
            faces[at] = new WFace(one, holesOne, f.Normal, f.Tag);
            faces.Insert(at + 1, new WFace(two, holesTwo, f.Normal, f.Tag));
            return null;
        }
        return onPlane ? "the line does not reach the face's edges at both ends: draw it from edge to edge." : "the line does not lie on a face of the solid.";
    }

    /// <summary>Where a point lies on a loop: at a corner (<c>A</c> that corner, <c>B</c> −1) or on an edge (its two corners).</summary>
    static (int A, int B)? OnLoop(List<Vec3> verts, List<int> loop, Vec3 p, double reach)
    {
        foreach (var i in loop) if (Vec3.DistanceSquared(verts[i], p) <= reach * reach) return (i, -1);
        for (var k = 0; k < loop.Count; k++)
        {
            Vec3 a = verts[loop[k]], b = verts[loop[(k + 1) % loop.Count]];
            var d = b - a;
            var t = Vec3.Dot(p - a, d) / Vec3.Dot(d, d);
            if (t <= 0 || t >= 1) continue;
            if ((a + d * t - p).Length <= reach) return (loop[k], loop[(k + 1) % loop.Count]);
        }
        return null;
    }

    /// <summary>The corner a line's end is: the loop's own, or a new one made in the middle of an edge, in every loop using that edge.</summary>
    static int Corner(List<Vec3> verts, List<WFace> faces, WFace face, (int A, int B) at, Vec3 p)
    {
        if (at.B < 0) return at.A;
        // Exactly on the edge, so the faces beside it stay flat.
        Vec3 a = verts[at.A], d = verts[at.B] - a;
        var w = verts.Count;
        verts.Add(a + d * (Vec3.Dot(p - a, d) / Vec3.Dot(d, d)));
        foreach (var f in faces)
            foreach (var l in f.Loops)
                for (var k = 0; k < l.Count; k++)
                {
                    int x = l[k], y = l[(k + 1) % l.Count];
                    if ((x == at.A && y == at.B) || (x == at.B && y == at.A)) { l.Insert(k + 1, w); break; }
                }
        return w;
    }

    static bool Flat(Vec3[] p, IEnumerable<int[]> loops, Vec3 n)
    {
        var all = loops.SelectMany(l => l).ToArray();
        var o = p[all[0]];
        return all.All(i => Math.Abs(Vec3.Dot(p[i] - o, n)) <= Tolerance.Planar);
    }

    static bool Flat(Vec3[] p, IReadOnlyList<int> loop)
    {
        var n = VecMath.NewellNormal(loop.Select(i => p[i]).ToArray());
        if (n.Length < 1e-12) return false;
        return Flat(p, [loop.ToArray()], n.Normalized());
    }

    /// <summary>Whether a loop, seen in its plane, is a simple polygon: no two of its edges that do not follow one another meet.</summary>
    static bool Simple(Vec3[] p, IReadOnlyList<int> loop, Vec3 n)
    {
        var (u, v) = VecMath.PlaneBasis(n);
        var q = loop.Select(i => VecMath.Project(p[i], u, v)).ToArray();
        var c = q.Length;
        for (var i = 0; i < c; i++)
            for (var j = i + 1; j < c; j++)
            {
                if (j == i + 1 || (i == 0 && j == c - 1)) continue;
                if (SegmentsMeet(q[i], q[(i + 1) % c], q[j], q[(j + 1) % c])) return false;
            }
        return true;
    }

    static bool SegmentsMeet(Vec2 a, Vec2 b, Vec2 c, Vec2 d)
    {
        double O(Vec2 p, Vec2 q, Vec2 r) => Vec2.Cross(q - p, r - p);
        double d1 = O(c, d, a), d2 = O(c, d, b), d3 = O(a, b, c), d4 = O(a, b, d);
        const double e = 1e-12;
        if (((d1 > e && d2 < -e) || (d1 < -e && d2 > e)) && ((d3 > e && d4 < -e) || (d3 < -e && d4 > e))) return true;
        bool On(Vec2 p, Vec2 q, Vec2 r) => Math.Min(p.X, q.X) - e <= r.X && r.X <= Math.Max(p.X, q.X) + e && Math.Min(p.Y, q.Y) - e <= r.Y && r.Y <= Math.Max(p.Y, q.Y) + e;
        return (Math.Abs(d1) <= e && On(c, d, a)) || (Math.Abs(d2) <= e && On(c, d, b)) || (Math.Abs(d3) <= e && On(a, b, c)) || (Math.Abs(d4) <= e && On(a, b, d));
    }

    /// <summary>
    /// The flat pieces a face that cannot stay flat is folded into, as loops of its corners, or null when no fold keeps them tiling the
    /// face as it was (each piece facing the face's way, their areas the face's).
    /// </summary>
    static List<List<int>>? Pieces(int[] loop, HashSet<int> moved, Vec3[] old, Vec3[] now, Vec3 normal, Fold fold)
    {
        var n = loop.Length;
        var (u, v) = VecMath.PlaneBasis(normal);
        double Area(IReadOnlyList<int> l) => Polygon2.SignedArea(l.Select(i => VecMath.Project(old[i], u, v)).ToList());
        var whole = Area(loop);

        bool Tiles(List<List<int>> pieces)
        {
            double sum = 0;
            foreach (var p in pieces)
            {
                if (p.Count < 3) return false;
                var a = Area(p);
                if (!(a > 1e-12 * Math.Max(1, whole))) return false;
                sum += a;
                if (!Flat(now, p)) return false;
            }
            return Math.Abs(sum - whole) <= 1e-9 * Math.Max(1, whole);
        }

        // A fan from loop[at] over the whole loop, consecutive triangles that stay in one plane merged.
        List<List<int>> FanAll(int at)
        {
            var rest = new List<int>();
            for (var k = 1; k < n; k++) rest.Add(loop[(at + k) % n]);
            return Fan(loop[at], rest, now);
        }

        // The runs of moved corners, each with the corner before it and the one after it (both unmoved).
        var start = Array.FindIndex(loop, i => !moved.Contains(i));
        var runs = new List<List<int>>();
        var remainder = new List<int>();
        for (var k = 0; k < n; k++)
        {
            var i = loop[(start + k) % n];
            if (!moved.Contains(i)) { remainder.Add(i); continue; }
            if (runs.Count == 0 || !moved.Contains(loop[(start + k - 1 + n) % n])) runs.Add([loop[(start + k - 1 + n) % n]]);
            runs[^1].Add(i);
            if (!moved.Contains(loop[(start + k + 1) % n])) runs[^1].Add(loop[(start + k + 1) % n]);
        }
        // One corner left unmoved: the run goes round the loop from it and back, its strip the whole face.
        foreach (var run in runs) if (run.Count > 2 && run[0] == run[^1]) run.RemoveAt(run.Count - 1);
        var single = runs.Count == 1 && runs[0].Count == 3;
        var mAt = single ? Array.IndexOf(loop, runs[0][1]) : -1;

        if (fold == Fold.Other && single)
        {
            var fan = FanAll(mAt);
            return Tiles(fan) ? fan : null;
        }
        var pieces = new List<List<int>>();
        if (remainder.Count >= 3) pieces.Add(remainder);
        foreach (var run in runs)
        {
            if (Flat(now, run)) { pieces.Add(run); continue; }
            pieces.AddRange(fold == Fold.Auto ? Fan(run[0], run.Skip(1).ToList(), now) : Fan(run[^1], run.Take(run.Count - 1).ToList(), now));
        }
        if (Tiles(pieces) && (remainder.Count < 3 || Simple(old, remainder, normal))) return pieces;
        // A concave face whose ear lies outside it: fanned from the moved corner.
        if (single)
        {
            var fan = FanAll(mAt);
            if (Tiles(fan)) return fan;
        }
        return null;
    }

    /// <summary>Triangles from <paramref name="centre"/> to each side of the chain <paramref name="rest"/>, merged while they stay in one plane.</summary>
    static List<List<int>> Fan(int centre, List<int> rest, Vec3[] now)
    {
        var o = new List<List<int>>();
        var cur = new List<int> { centre, rest[0], rest[1] };
        for (var k = 2; k < rest.Count; k++)
        {
            var next = new List<int>(cur) { rest[k] };
            if (Flat(now, next)) cur = next;
            else { o.Add(cur); cur = [centre, rest[k - 1], rest[k]]; }
        }
        o.Add(cur);
        return o;
    }

    /// <summary>
    /// Whether a face the move touched crosses another face of the solid: each of their triangles against every other face's whose box
    /// it meets, an edge of one through the other (where they share a corner, a meeting there is no crossing).
    /// </summary>
    static bool Crosses(Solid s, List<bool> touched)
    {
        // Each touched face's own box: a face outside all of them cannot meet them, and is not triangulated. Their union would not do:
        // a side that runs the length of a big body (a terrain block's) makes it the whole body, and every face was walked.
        var boxes = new List<(Vec3 Lo, Vec3 Hi)>();
        for (var fi = 0; fi < s.Faces.Length; fi++)
        {
            if (!touched[fi]) continue;
            var (lo, hi) = (new Vec3(double.MaxValue, double.MaxValue, double.MaxValue), new Vec3(double.MinValue, double.MinValue, double.MinValue));
            foreach (var i in s.Faces[fi].Outer) (lo, hi) = (Lo(lo, s.Vertices[i]), Hi(hi, s.Vertices[i]));
            boxes.Add((lo, hi));
        }
        bool Near(Face f)
        {
            var (a, b) = (new Vec3(double.MaxValue, double.MaxValue, double.MaxValue), new Vec3(double.MinValue, double.MinValue, double.MinValue));
            foreach (var i in f.Outer) (a, b) = (Lo(a, s.Vertices[i]), Hi(b, s.Vertices[i]));
            const double g = 1e-9;
            foreach (var (lo, hi) in boxes)
                if (!(b.X < lo.X - g || hi.X < a.X - g || b.Y < lo.Y - g || hi.Y < a.Y - g || b.Z < lo.Z - g || hi.Z < a.Z - g)) return true;
            return false;
        }
        var tris = new List<(int A, int B, int C, int Face, Vec3 Min, Vec3 Max)>();
        for (var fi = 0; fi < s.Faces.Length; fi++)
        {
            var f = s.Faces[fi];
            if (!touched[fi] && !Near(f)) continue;
            foreach (var (a, b, c) in Triangulator.Face(s.Vertices, f.Outer, f.Holes, f.Normal))
            {
                Vec3 p = s.Vertices[a], q = s.Vertices[b], r = s.Vertices[c];
                tris.Add((a, b, c, fi, new Vec3(Math.Min(p.X, Math.Min(q.X, r.X)), Math.Min(p.Y, Math.Min(q.Y, r.Y)), Math.Min(p.Z, Math.Min(q.Z, r.Z))),
                    new Vec3(Math.Max(p.X, Math.Max(q.X, r.X)), Math.Max(p.Y, Math.Max(q.Y, r.Y)), Math.Max(p.Z, Math.Max(q.Z, r.Z)))));
            }
        }
        const double m = 1e-9;
        foreach (var t in tris)
        {
            if (!touched[t.Face]) continue;
            foreach (var w in tris)
            {
                if (w.Face == t.Face || (touched[w.Face] && w.Face < t.Face)) continue;
                if (t.Max.X < w.Min.X - m || w.Max.X < t.Min.X - m || t.Max.Y < w.Min.Y - m || w.Max.Y < t.Min.Y - m || t.Max.Z < w.Min.Z - m || w.Max.Z < t.Min.Z - m) continue;
                int[] tv = [t.A, t.B, t.C], wv = [w.A, w.B, w.C];
                var shared = tv.Where(wv.Contains).Select(i => s.Vertices[i]).ToArray();
                if (EdgesThrough(s.Vertices, tv, wv, shared) || EdgesThrough(s.Vertices, wv, tv, shared)) return true;
            }
        }
        return false;
    }

    /// <summary>
    /// Whether the faces the move touched leave the solid open: an edge of theirs not met exactly once by its reverse, nor used once
    /// itself, among the edges of every face between the corners they use (the faces untouched were closed before and are as they were).
    /// </summary>
    static bool OpenAround(Solid s, List<bool> touched)
    {
        var corners = new HashSet<int>();
        for (var fi = 0; fi < s.Faces.Length; fi++)
            if (touched[fi])
                foreach (var l in s.Faces[fi].Holes.Prepend(s.Faces[fi].Outer)) corners.UnionWith(l);
        var uses = new Dictionary<(int, int), int>();
        foreach (var f in s.Faces)
            foreach (var l in f.Holes.Prepend(f.Outer))
                for (var k = 0; k < l.Length; k++)
                {
                    var (a, b) = (l[k], l[(k + 1) % l.Length]);
                    if (corners.Contains(a) && corners.Contains(b)) uses[(a, b)] = uses.GetValueOrDefault((a, b)) + 1;
                }
        for (var fi = 0; fi < s.Faces.Length; fi++)
        {
            if (!touched[fi]) continue;
            foreach (var l in s.Faces[fi].Holes.Prepend(s.Faces[fi].Outer))
                for (var k = 0; k < l.Length; k++)
                {
                    var (a, b) = (l[k], l[(k + 1) % l.Length]);
                    if (a != b && (uses.GetValueOrDefault((a, b)) != 1 || uses.GetValueOrDefault((b, a)) != 1)) return true;
                }
        }
        return false;
    }

    static Vec3 Lo(Vec3 a, Vec3 b) => new(Math.Min(a.X, b.X), Math.Min(a.Y, b.Y), Math.Min(a.Z, b.Z));
    static Vec3 Hi(Vec3 a, Vec3 b) => new(Math.Max(a.X, b.X), Math.Max(a.Y, b.Y), Math.Max(a.Z, b.Z));

    /// <summary>
    /// A closed solid's signed volume from its flat faces, no triangles made: each face's net area times its plane's distance from a
    /// corner along its outward normal, over three.
    /// </summary>
    static double Volume(Solid s)
    {
        if (s.Vertices.Length == 0) return 0;
        var o = s.Vertices[0];
        double Area(int[] l)
        {
            var pts = new Vec3[l.Length];
            for (var k = 0; k < l.Length; k++) pts[k] = s.Vertices[l[k]];
            return VecMath.NewellNormal(pts).Length;
        }
        double v = 0;
        foreach (var f in s.Faces)
        {
            var n = f.Normal.Normalized();
            var net = Area(f.Outer);
            foreach (var h in f.Holes) net -= Area(h);
            v += Vec3.Dot(s.Vertices[f.Outer[0]] - o, n) * net;
        }
        return v / 3;
    }

    static bool EdgesThrough(Vec3[] p, int[] edges, int[] tri, Vec3[] shared)
    {
        Vec3 a = p[tri[0]], b = p[tri[1]], c = p[tri[2]];
        var n = Vec3.Cross(b - a, c - a);
        var len = n.Length;
        if (len < 1e-15) return false;
        n *= 1 / len;
        for (var k = 0; k < 3; k++)
        {
            Vec3 x = p[edges[k]], y = p[edges[(k + 1) % 3]];
            double dx = Vec3.Dot(x - a, n), dy = Vec3.Dot(y - a, n);
            if ((dx > Eps && dy > Eps) || (dx < -Eps && dy < -Eps)) continue;
            // In the triangle's plane: a fold lying back on its neighbour is not looked for here.
            if (Math.Abs(dx) <= Eps && Math.Abs(dy) <= Eps) continue;
            var hit = x + (y - x) * (dx / (dx - dy));
            if (shared.Any(q => Vec3.DistanceSquared(q, hit) < 1e-12)) continue;
            if (Inside(hit, a, b, c, n)) return true;
        }
        return false;
    }

    static bool Inside(Vec3 q, Vec3 a, Vec3 b, Vec3 c, Vec3 n)
    {
        double e = 1e-9;
        return Vec3.Dot(Vec3.Cross(b - a, q - a), n) > e && Vec3.Dot(Vec3.Cross(c - b, q - b), n) > e && Vec3.Dot(Vec3.Cross(a - c, q - c), n) > e;
    }
}
