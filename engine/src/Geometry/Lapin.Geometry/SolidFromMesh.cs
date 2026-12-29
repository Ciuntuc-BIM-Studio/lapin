namespace Lapin.Geometry;

/// <summary>
/// Booleans between solids, whatever computes them. The kernel builds most
/// elements constructively (exact, no boolean); this is for what cannot be:
/// any solid through any other. A missing implementation is a missing service,
/// not a crash — callers degrade with a diagnostic.
/// </summary>
public interface ISolidBooleans
{
    /// <summary><paramref name="a"/> less every cutter; null when nothing is left.</summary>
    Solid? Difference(Solid a, IReadOnlyList<Solid> cutters, string? tag = null);
    Solid? Union(IReadOnlyList<Solid> solids, string? tag = null);
    Solid? Intersection(Solid a, Solid b, string? tag = null);

    /// <summary>
    /// The union of <paramref name="solids"/> less every cutter, in one go: what a body made of pieces and cut (a wall's part, its
    /// joints and ends) asks, so no result of one boolean goes into the next as its faces (a warped face's merged facets may not).
    /// </summary>
    Solid? UnionLess(IReadOnlyList<Solid> solids, IReadOnlyList<Solid> cutters, string? tag = null)
    {
        var u = Union(solids, tag);
        return u == null || cutters.Count == 0 ? u : Difference(u, cutters, tag);
    }

    /// <summary>
    /// What each of two bodies has that the other has not (the recognition gate's shape check): <paramref name="a"/> less
    /// <paramref name="b"/> and <paramref name="b"/> less <paramref name="a"/>, each body the union of its closed triangle meshes,
    /// the results as triangles (empty when nothing is left). Null when a mesh cannot be made a solid or the booleans fail.
    /// </summary>
    (TriangleMesh AOnly, TriangleMesh BOnly)? Apart(IReadOnlyList<TriangleMesh> a, IReadOnlyList<TriangleMesh> b)
    {
        Solid? Body(IReadOnlyList<TriangleMesh> ms)
        {
            var solids = new List<Solid>();
            foreach (var m in ms)
                if (SolidFromMesh.Build(m.Vertices, m.Triangles) is { } s) solids.Add(s);
                else return null;
            return solids.Count == 0 ? null : solids.Count == 1 ? solids[0] : Union(solids);
        }
        try
        {
            if (Body(a) is not { } sa || Body(b) is not { } sb) return null;
            return (TriangleMesh.Of(Difference(sa, [sb])), TriangleMesh.Of(Difference(sb, [sa])));
        }
        catch (InvalidOperationException) { return null; }
    }
}

/// <summary>A triangle mesh: its vertices and its triangles by vertex index (closed, for a solid).</summary>
public sealed record TriangleMesh(IReadOnlyList<Vec3> Vertices, IReadOnlyList<(int A, int B, int C)> Triangles)
{
    public static readonly TriangleMesh Empty = new(Array.Empty<Vec3>(), Array.Empty<(int, int, int)>());

    /// <summary>A solid's faces triangulated on its own vertices; empty for none.</summary>
    public static TriangleMesh Of(Solid? s)
    {
        if (s == null) return Empty;
        var t = new List<(int A, int B, int C)>();
        foreach (var f in s.Faces) t.AddRange(Triangulator.Face(s.Vertices, f.Outer, f.Holes, f.Normal));
        return new(s.Vertices, t);
    }
}

/// <summary>
/// A closed triangle mesh back into a B-rep with planar faces: triangles that
/// touch and lie in one plane become one face, its boundary loops the outer
/// ring and the holes. Coplanar faces of different inputs that meet become one
/// face too — after a union, one body reads as one body.
/// </summary>
public static class SolidFromMesh
{
    /// <summary>The smallest face a closed mesh read back keeps (m²): far under <see cref="Tolerance.Area"/>, above rounding's zero.</summary>
    const double SpeckArea = 1e-24;

    /// <param name="weld">
    /// False: the vertices kept as indexed, corners at one place not welded into one (a manifold result, closed by its indices,
    /// where bodies touch along an edge: welded, the edge would be shared by four faces).
    /// </param>
    /// <param name="split">
    /// True (the default): where the body read back has an edge shared by more than two faces (shells that only touch along an
    /// edge or at a corner, welded together), it is read again with the shells kept apart there (<see cref="Apart"/>), kept when
    /// that is closed (decision 4294). A body with no such edge is read as before, by the same steps.
    /// </param>
    public static Solid? Build(IReadOnlyList<Vec3> vertices, IReadOnlyList<(int A, int B, int C)> triangles, string? tag = null,
        double angleTol = 1e-6, double distTol = 1e-7, bool weld = true, bool split = true)
    {
        // A boolean may give two corners at one place as two vertices joined by an edge of no length, its two triangles with no
        // area (a long braid's strands crossing, 16 rings a pitch, decision 4297): those triangles join no face, and the edges
        // round them were left open. The edge is collapsed and its two triangles dropped, the surface the same and closed; kept
        // when that reads back closed, welded or else with its corners as indexed (welding may join other corners a boolean keeps
        // apart, as ManifoldBooleans would try next: tried here, the long mesh is read twice, not three times). A mesh with no
        // such edge (the usual case) is read as before, by the same steps.
        if (CollapseZeroEdges(vertices, triangles) is { } collapsed)
        {
            var c = Build(collapsed.V, collapsed.T, tag, angleTol, distTol, weld, split);
            if (c != null && Measure.OpenEdges(c) == 0) return c;
            if (weld && Build(collapsed.V, collapsed.T, tag, angleTol, distTol, weld: false, split) is { } unwelded && Measure.OpenEdges(unwelded) == 0) return unwelded;
        }
        var s = AsIs(vertices, triangles, tag, angleTol, distTol, weld);
        if (!split || s == null || !SharedEdges(s) || Apart(vertices, triangles) is not { } apart) return s;
        return AsIs(apart.V, apart.T, tag, angleTol, distTol, weld: false) is { } kept && Measure.OpenEdges(kept) == 0 ? kept : s;
    }

    static Solid? AsIs(IReadOnlyList<Vec3> vertices, IReadOnlyList<(int A, int B, int C)> triangles, string? tag, double angleTol, double distTol, bool weld)
    {
        // Plain loops and edges packed in a long, not LINQ and tuple keys: the browser's AOT build interprets those.
        if (triangles.Count < 4) return null;
        var tris = SplitNeedles(vertices, triangles, distTol);
        var normals = new Vec3[tris.Length];
        for (int i = 0; i < tris.Length; i++)
        {
            var t = tris[i];
            normals[i] = Vec3.Cross(vertices[t.B] - vertices[t.A], vertices[t.C] - vertices[t.A]);
        }

        // Triangles sharing an edge, by the undirected edge.
        var byEdge = new Dictionary<long, List<int>>(EdgeKeys.Comparer);
        for (int i = 0; i < tris.Length; i++)
            for (int e = 0; e < 3; e++)
            {
                var k = Undirected(Edge(tris[i], e));
                if (!byEdge.TryGetValue(k, out var l)) byEdge[k] = l = [];
                l.Add(i);
            }

        // Faces: flood fill across edges whose two triangles share a plane. A triangle folded back on its neighbour in that plane
        // (the two facing opposite ways across an edge only they use) joins it too, `folded`: a flat side fanned from one corner over
        // an outline that is not star-shaped from it, as an OBJ's concave n-gon fanned by its exporter (forum topic 602) or a mesh
        // whose sides are fans from a bottom corner. Its triangles overlap, some facing in; read by facing alone, the side was many
        // pieces of both ways on one plane lying over one another, and a corner moved on it was refused as crossing itself
        // (docs/plan-studio-move-edges.md S3). Joined, their edges inside cancel and the side is the one flat face its boundary
        // makes, its area the triangles' signed sum, as the surface is (the same closed surface, the same volume). Kept only when
        // that face is a proper one (simple loops holding the signed area); else the group is read by facing, as before.
        var faceOf = new int[tris.Length];
        Array.Fill(faceOf, -1);
        var groups = new List<List<int>>();
        var foldedGroups = new HashSet<int>();
        List<int> Flood(int seed, bool fold, int id, out bool folded)
        {
            folded = false;
            var n = normals[seed].Normalized();
            var d = Vec3.Dot(n, vertices[tris[seed].A]);
            var group = new List<int>();
            var stack = new Stack<int>();
            stack.Push(seed);
            faceOf[seed] = id;
            while (stack.Count > 0)
            {
                var t = stack.Pop();
                group.Add(t);
                for (int e = 0; e < 3; e++)
                {
                    var around = byEdge[Undirected(Edge(tris[t], e))];
                    foreach (var o in around)
                    {
                        if (faceOf[o] >= 0 || normals[o].Length < 1e-20) continue;
                        var on = normals[o].Normalized();
                        var c = Vec3.Dot(on, n);
                        var back = fold && c <= -1 + angleTol && around.Count == 2;
                        if (c < 1 - angleTol && !back) continue;
                        var tri = tris[o];
                        if (Math.Abs(Vec3.Dot(n, vertices[tri.A]) - d) > distTol || Math.Abs(Vec3.Dot(n, vertices[tri.B]) - d) > distTol
                            || Math.Abs(Vec3.Dot(n, vertices[tri.C]) - d) > distTol) continue;
                        folded |= back;
                        faceOf[o] = id;
                        stack.Push(o);
                    }
                }
            }
            return group;
        }
        for (int seed = 0; seed < tris.Length; seed++)
        {
            if (faceOf[seed] >= 0 || normals[seed].Length < 1e-20) continue;
            var group = Flood(seed, true, groups.Count, out var folded);
            if (folded) foldedGroups.Add(groups.Count);
            groups.Add(group);
        }

        var faces = new List<FaceInput>();
        for (int gi = 0; gi < groups.Count; gi++)
        {
            var group = groups[gi];
            var folded = foldedGroups.Contains(gi);
            var sum = Vec3.Zero;
            foreach (var t in group) sum += normals[t];
            // A folded group read as one face only when it makes one (see the flood fill); else by facing, as before.
            if (folded)
            {
                if (sum.Length > 1e-20 && FoldedFace(group, sum.Normalized()) is { } one) { faces.Add(one); continue; }
                foreach (var t in group) faceOf[t] = -1;
                foreach (var t in group)
                    if (faceOf[t] < 0) groups.Add(Flood(t, false, groups.Count, out _));
                continue;
            }
            var n = sum.Normalized();
            // The group's boundary: directed edges whose reverse is not in the group.
            var inGroup = new HashSet<long>(EdgeKeys.Comparer);
            foreach (var t in group) for (int e = 0; e < 3; e++) inGroup.Add(Edge(tris[t], e));
            var boundary = new List<long>();
            foreach (var e in inGroup) if (!inGroup.Contains(Pack(To(e), From(e)))) boundary.Add(e);
            var (u, v) = VecMath.PlaneBasis(n);
            var plane = new Plane(vertices, u, v);
            var loops = Loops(boundary, plane);
            var flat = new List<Vec2[]>(loops.Count);
            foreach (var l in loops) flat.Add(plane.Of(l));
            var outers = new List<int>();
            var holes = new List<int>();
            var area = new double[loops.Count];
            // Each loop's area taken from its own first corner: on the plan's own coordinates (metres from the origin) the sum's
            // rounding was larger than a speck's area, a triangle a hundred nanometres across where two strands of a long braid
            // meet (decision 4297), and the speck, read as a hole of no outer, was dropped with its three edges left open.
            for (int i = 0; i < loops.Count; i++) { area[i] = LocalArea(flat[i]); (area[i] > 0 ? outers : holes).Add(i); }
            // The loops must hold what the triangles cover. Where they do not (coplanar triangles lying over one another, as a
            // modeller's boolean leaves them, so an edge two of them run the same way is read once; a boundary that does not
            // close and was dropped), the face read from them is not the triangles' surface: triangulated again it bridged the
            // openings beside it (forum topic 602, a GLB from Blender). The group's triangles are then faces of their own, drawn
            // as the file has them.
            var covered = 0.0;
            foreach (var t in group) covered += normals[t].Length / 2;
            var loopsArea = 0.0;
            for (int i = 0; i < loops.Count; i++) loopsArea += area[i];
            // A triangle given twice on the same indices, the same way round, is one surface: its edges are read once, so its area is
            // counted once (faces doubled on one pair of indices, decision 4389, are one face as before; a triangle over another on
            // corners of its own, topic 602's, is still counted twice).
            if (Math.Abs(loopsArea - covered) > 1e-12 + 1e-6 * covered) covered = CoveredOnce(group, tris, normals);
            if (Math.Abs(loopsArea - covered) > 1e-12 + 1e-6 * covered)
            {
                foreach (var t in group)
                    if (normals[t].Length > 1e-20) faces.Add(new FaceInput([tris[t].A, tris[t].B, tris[t].C], [], normals[t].Normalized()));
                continue;
            }
            // Each hole belongs to the innermost outer round it: the smallest that holds a point just inside it.
            // Smallest first, each outer's box tried before its polygon: a face of thousands of holes (a grating,
            // a mesh exported whole) was every outer against every hole against every outer again.
            outers.Sort((x, y) => area[x].CompareTo(area[y]));
            var boxes = new (Vec2 Min, Vec2 Max)[loops.Count];
            foreach (var o in outers) boxes[o] = BoxOf(flat[o]);
            var mine = new Dictionary<int, List<int[]>>();
            foreach (var h in holes)
            {
                var inside = Inside(flat[h]);
                foreach (var o in outers)
                {
                    var (lo, hi) = boxes[o];
                    if (inside.X < lo.X || inside.X > hi.X || inside.Y < lo.Y || inside.Y > hi.Y || !Polygon2.Contains(flat[o], inside)) continue;
                    (mine.TryGetValue(o, out var l) ? l : mine[o] = []).Add([.. loops[h]]);
                    break;
                }
            }
            // In the loops' order, as before.
            foreach (var outer in outers.Order())
                faces.Add(new FaceInput([.. loops[outer]], [.. mine.GetValueOrDefault(outer) ?? []], n));
        }
        if (faces.Count < 4) return null;

        // A folded group's face: its boundary (the directed edges whose reverse is not in it) one outer loop, maybe with holes, each
        // simple, their signed area the triangles' signed sum in the group's plane; null when it is not that.
        FaceInput? FoldedFace(List<int> group, Vec3 n)
        {
            var inGroup = new HashSet<long>(EdgeKeys.Comparer);
            foreach (var t in group) for (int e = 0; e < 3; e++) { var k = Edge(tris[t], e); if (!inGroup.Remove(Pack(To(k), From(k)))) inGroup.Add(k); }
            var (u, v) = VecMath.PlaneBasis(n);
            var plane = new Plane(vertices, u, v);
            var loops = Loops([.. inGroup], plane);
            if (loops.Count == 0) return null;
            var signed = 0.0;
            foreach (var t in group) signed += Vec3.Dot(normals[t], n) / 2;
            var outer = -1;
            var total = 0.0;
            var flat = new Vec2[loops.Count][];
            for (int i = 0; i < loops.Count; i++)
            {
                flat[i] = plane.Of(loops[i]);
                if (!Carve.Simple(flat[i])) return null;
                var a = LocalArea(flat[i]);
                total += a;
                if (a > 0) { if (outer >= 0) return null; outer = i; }
            }
            if (outer < 0 || !(signed > 0) || Math.Abs(total - signed) > 1e-12 + 1e-6 * signed) return null;
            var holes = new List<int[]>();
            for (int i = 0; i < loops.Count; i++)
            {
                if (i == outer) continue;
                if (!Polygon2.Contains(flat[outer], Inside(flat[i]))) return null;
                holes.Add([.. loops[i]]);
            }
            return new FaceInput([.. loops[outer]], [.. holes], n);
        }
        // Every face kept, however small: a triangle a few microns across, where three surfaces meet in one point (the strands of
        // a long braid crossing, decision 4295), is under Tolerance.Area, and dropped it left its three edges open. A face with no
        // plane (a needle) is taken out above; what is left has an area, so its plane.
        return SolidBuilder.Make(vertices, faces, tag, 1e-9, weld, minArea: SpeckArea);
    }

    /// <summary>
    /// Whether a solid read back has an edge shared by more than two faces: a directed edge two faces run along the same way, where
    /// bodies only touch along it (or welding made them so).
    /// </summary>
    static bool SharedEdges(Solid s)
    {
        var seen = new HashSet<long>(EdgeKeys.Comparer);
        foreach (var f in s.Faces)
        {
            if (Twice(f.Outer)) return true;
            foreach (var h in f.Holes) if (Twice(h)) return true;
        }
        return false;
        bool Twice(int[] loop)
        {
            for (int i = 0; i < loop.Length; i++)
                if (!seen.Add(Pack(loop[i], loop[(i + 1) % loop.Length]))) return true;
            return false;
        }
    }

    /// <summary>
    /// The mesh welded by position with its shells kept apart where they only touch (decision 4294): around an edge shared by
    /// more than two triangles, each triangle is paired with the one next to it on its inside (sorted by their angle round the
    /// edge), and each corner of a vertex goes with those its paired edges reach, so a vertex where two fans only meet is two.
    /// Null when that cannot be done cleanly (an edge with an odd count or two triangles on one half-plane, faces lying on faces)
    /// or nothing is kept apart.
    /// </summary>
    static (List<Vec3> V, List<(int A, int B, int C)> T)? Apart(IReadOnlyList<Vec3> vertices, IReadOnlyList<(int A, int B, int C)> triangles)
    {
        var (pool, remap) = SolidBuilder.Weld(vertices, 1e-9);
        var tris = new List<(int A, int B, int C)>(triangles.Count);
        foreach (var t in triangles)
        {
            int a = remap[t.A], b = remap[t.B], c = remap[t.C];
            if (a != b && b != c && c != a) tris.Add((a, b, c));
        }
        // Each triangle's edge e (corner e to corner e + 1), as 3 · triangle + e, by the undirected edge.
        var byEdge = new Dictionary<long, List<int>>(tris.Count * 2, EdgeKeys.Comparer);
        for (int i = 0; i < tris.Count; i++)
            for (int e = 0; e < 3; e++)
            {
                var k = Undirected(Edge(tris[i], e));
                if (!byEdge.TryGetValue(k, out var l)) byEdge[k] = l = new List<int>(2);
                l.Add(3 * i + e);
            }
        var root = new int[3 * tris.Count];
        for (int i = 0; i < root.Length; i++) root[i] = i;
        int Find(int x) { while (root[x] != x) x = root[x] = root[root[x]]; return x; }
        void Union(int x, int y) { x = Find(x); y = Find(y); if (x != y) root[x] = y; }
        int Corner(int te, int k) => te - te % 3 + (te % 3 + k) % 3;
        int At(int c) { var t = tris[c / 3]; return (c % 3) switch { 0 => t.A, 1 => t.B, _ => t.C }; }
        // A triangle's edge from lo to hi paired with one from hi to lo: their lo corners go together, and their hi corners.
        void Pair(int fwd, int back) { Union(Corner(fwd, 0), Corner(back, 1)); Union(Corner(fwd, 1), Corner(back, 0)); }
        var round = new List<(double Angle, int Te, bool Fwd)>();
        foreach (var (key, list) in byEdge)
        {
            int lo = From(key), hi = To(key);
            if (list.Count % 2 != 0) return null;
            if (list.Count == 2)
            {
                bool f0 = At(list[0]) == lo, f1 = At(list[1]) == lo;
                if (f0 == f1) return null;
                if (f0) Pair(list[0], list[1]); else Pair(list[1], list[0]);
                continue;
            }
            // Round the edge (lo → hi, u × v along it): a triangle running lo → hi faces toward a greater angle, its inside on the
            // smaller side, so it pairs with the triangle just before it, which must run hi → lo.
            var d = pool[hi] - pool[lo];
            if (d.Length < 1e-12) return null;
            var (u, v) = VecMath.PlaneBasis(d);
            round.Clear();
            foreach (var te in list)
            {
                var w = pool[At(Corner(te, 2))] - pool[lo];
                round.Add((Math.Atan2(Vec3.Dot(w, v), Vec3.Dot(w, u)), te, At(te) == lo));
            }
            round.Sort((x, y) => x.Angle.CompareTo(y.Angle));
            for (int j = 0; j < round.Count; j++)
            {
                var gap = j == 0 ? round[0].Angle + 2 * Math.PI - round[^1].Angle : round[j].Angle - round[j - 1].Angle;
                if (gap < 1e-9) return null;
            }
            for (int j = 0; j < round.Count; j++)
            {
                if (!round[j].Fwd) continue;
                var p = round[j == 0 ? round.Count - 1 : j - 1];
                if (p.Fwd) return null;
                Pair(round[j].Te, p.Te);
            }
        }
        // A vertex for each group of corners: as many as the pool's when nothing was kept apart.
        var id = new Dictionary<int, int>();
        var outV = new List<Vec3>();
        var outT = new List<(int A, int B, int C)>(tris.Count);
        int Of(int c)
        {
            var r = Find(c);
            if (!id.TryGetValue(r, out var n)) { id[r] = n = outV.Count; outV.Add(pool[At(c)]); }
            return n;
        }
        for (int i = 0; i < tris.Count; i++) outT.Add((Of(3 * i), Of(3 * i + 1), Of(3 * i + 2)));
        var used = new HashSet<int>();
        foreach (var t in tris) { used.Add(t.A); used.Add(t.B); used.Add(t.C); }
        return outV.Count > used.Count ? (outV, outT) : null;
    }

    /// <summary>
    /// The mesh with every edge of no length collapsed (its two corners one vertex, the lower index) and the triangles left with
    /// two corners alike dropped; null when there is no such edge. A collapse joins the two corners' neighbours, so a neighbour
    /// the two had in common (besides the two the edge's own triangles name) ends up twice in the new vertex's link and the edge
    /// to it on four triangles (the finer belt's union on x64, whose strands cross at a point); the vertices are then split
    /// (<see cref="SplitSharedEdges"/>) and the mesh returned has more of them, some at one place.
    /// </summary>
    static (IReadOnlyList<Vec3> V, (int A, int B, int C)[] T)? CollapseZeroEdges(IReadOnlyList<Vec3> v, IReadOnlyList<(int A, int B, int C)> triangles)
    {
        int[]? root = null;
        int Find(int i) { while (root![i] != i) i = root[i] = root[root[i]]; return i; }
        void Join(int a, int b)
        {
            if (a == b || v[a] != v[b]) return;
            if (root == null) { root = new int[v.Count]; for (int i = 0; i < root.Length; i++) root[i] = i; }
            var (ra, rb) = (Find(a), Find(b));
            if (ra != rb) { if (ra < rb) root[rb] = ra; else root[ra] = rb; }
        }
        for (int i = 0; i < triangles.Count; i++)
        {
            var t = triangles[i];
            Join(t.A, t.B); Join(t.B, t.C); Join(t.C, t.A);
        }
        if (root == null) return null;
        var o = new List<(int A, int B, int C)>(triangles.Count);
        var source = new List<int>(triangles.Count);
        for (int i = 0; i < triangles.Count; i++)
        {
            var t = triangles[i];
            var (a, b, c) = (Find(t.A), Find(t.B), Find(t.C));
            if (a != b && b != c && c != a) { o.Add((a, b, c)); source.Add(i); }
        }
        var kept = o.ToArray();
        return SplitSharedEdges(v, kept, source, triangles) ?? (v, kept);
    }

    /// <summary>
    /// The collapsed <paramref name="tris"/> with the vertices split where the collapse left an edge on four triangles, two
    /// running each way. Those four are the edge of two umbrellas that were round the collapsed edge's two corners, each umbrella
    /// holding one running each way (<paramref name="raw"/>, <paramref name="source"/> each triangle's, say which); joined across
    /// the edge with a triangle of the other umbrella, the corners round the shared vertex fall in two groups, as they do at
    /// a vertex whose link is a figure of eight, and each group is a vertex. Null when no edge has four, or when some edge has
    /// another count, or four that pair either way (the same two raw vertices) or neither.
    /// </summary>
    static (IReadOnlyList<Vec3> V, (int A, int B, int C)[] T)? SplitSharedEdges(IReadOnlyList<Vec3> v, (int A, int B, int C)[] tris,
        List<int> source, IReadOnlyList<(int A, int B, int C)> raw)
    {
        var byEdge = new Dictionary<long, List<int>>(tris.Length * 2, EdgeKeys.Comparer);
        for (int i = 0; i < tris.Length; i++)
            for (int e = 0; e < 3; e++)
            {
                var k = Undirected(Edge(tris[i], e));
                if (!byEdge.TryGetValue(k, out var l)) byEdge[k] = l = new List<int>(2);
                l.Add(3 * i + e);
            }
        var four = false;
        foreach (var l in byEdge.Values)
        {
            if (l.Count == 4) four = true;
            else if (l.Count != 2) return null;
        }
        if (!four) return null;
        var root = new int[3 * tris.Length];
        for (int i = 0; i < root.Length; i++) root[i] = i;
        int Find(int x) { while (root[x] != x) x = root[x] = root[root[x]]; return x; }
        void Union(int x, int y) { x = Find(x); y = Find(y); if (x != y) root[x] = y; }
        // The corner of a triangle's edge te (3 × triangle + edge): its start (k 0) or its end (k 1).
        int Corner(int te, int k) => te - te % 3 + (te % 3 + k) % 3;
        int At(int c) { var t = tris[c / 3]; return (c % 3) switch { 0 => t.A, 1 => t.B, _ => t.C }; }
        int RawAt(int c) { var t = raw[source[c / 3]]; return (c % 3) switch { 0 => t.A, 1 => t.B, _ => t.C }; }
        // One running lo to hi joined to one running hi to lo: their lo corners are one vertex, and their hi corners.
        void Pair(int fwd, int back) { Union(Corner(fwd, 0), Corner(back, 1)); Union(Corner(fwd, 1), Corner(back, 0)); }
        // Two edges that were one edge of the mesh before the collapse, one each way.
        bool Were(int fwd, int back) => RawAt(fwd) == RawAt(Corner(back, 1)) && RawAt(Corner(fwd, 1)) == RawAt(back);
        foreach (var (key, list) in byEdge)
        {
            int lo = From(key);
            var (fwd, back) = (new List<int>(2), new List<int>(2));
            foreach (var te in list) (At(te) == lo ? fwd : back).Add(te);
            if (fwd.Count != back.Count) return null;
            if (list.Count == 2) { Pair(fwd[0], back[0]); continue; }
            var (straight, crossed) = (Were(fwd[0], back[0]) && Were(fwd[1], back[1]), Were(fwd[0], back[1]) && Were(fwd[1], back[0]));
            // Both hold when the four triangles ran between the same two raw vertices (faces doubled on one pair of indices):
            // nothing says which pairing the boolean meant, so the mesh is read as it was before the split.
            if (straight == crossed) return null;
            // The two that were one edge are of the two bodies (each umbrella ran from one to the other, folding where their layers
            // share the half-plane); each is joined to the other umbrella's instead, of its own body: two shells touching.
            if (straight) { Pair(fwd[0], back[1]); Pair(fwd[1], back[0]); }
            else { Pair(fwd[0], back[0]); Pair(fwd[1], back[1]); }
        }
        var outV = new List<Vec3>(v);
        var vertexOf = new Dictionary<int, int>();
        var kept = new HashSet<int>();
        int Of(int c)
        {
            var r = Find(c);
            if (vertexOf.TryGetValue(r, out var n)) return n;
            var at = At(c);
            if (kept.Add(at)) n = at; else { n = outV.Count; outV.Add(v[at]); }
            return vertexOf[r] = n;
        }
        var outT = new (int A, int B, int C)[tris.Length];
        for (int i = 0; i < tris.Length; i++) outT[i] = (Of(3 * i), Of(3 * i + 1), Of(3 * i + 2));
        return (outV, outT);
    }

    /// <summary>
    /// The mesh with its needles taken out: a triangle whose three corners lie on one line (a boolean leaves one where two
    /// cutters' edges meet on a face, a window's sill and its reveal on a bare wall face) has no plane, so it joined no face
    /// and its three edges were left open. The corner between the other two is put on the long edge's other triangle instead,
    /// split in two there, and the needle dropped: the same surface, closed, every triangle with a plane.
    /// </summary>
    static (int A, int B, int C)[] SplitNeedles(IReadOnlyList<Vec3> v, IReadOnlyList<(int A, int B, int C)> triangles, double tol)
    {
        // A needle is judged at the faces' plane tolerance: a corner closer to its long edge than that gives the triangle no
        // plane of its own to join a face by (a flat braided cord through a boolean, decision 4182).
        var tris = new List<(int A, int B, int C)>(triangles.Count);
        for (int i = 0; i < triangles.Count; i++) tris.Add(triangles[i]);
        // A needle turned to start on its long edge, (a, b, c), with c inside a–b and off it by less than the tolerance.
        bool Needle((int A, int B, int C) t, out (int A, int B, int C) turned)
        {
            turned = t;
            var best = (v[t.B] - v[t.A]).Length;
            var bc = (v[t.C] - v[t.B]).Length;
            var ca = (v[t.A] - v[t.C]).Length;
            if (bc > best) { best = bc; turned = (t.B, t.C, t.A); }
            if (ca > best) { best = ca; turned = (t.C, t.A, t.B); }
            if (best < tol) return false;
            var (pa, pb, pc) = (v[turned.A], v[turned.B], v[turned.C]);
            var ab = pb - pa;
            var s = Vec3.Dot(pc - pa, ab) / best;
            return Vec3.Cross(ab, pc - pa).Length / best < tol && s > tol && best - s > tol;
        }
        var owner = new Dictionary<long, int>(tris.Count * 3, EdgeKeys.Comparer);
        var todo = new Queue<int>();
        for (int i = 0; i < tris.Count; i++)
        {
            for (int e = 0; e < 3; e++) owner[Edge(tris[i], e)] = i;
            if (Needle(tris[i], out _)) todo.Enqueue(i);
        }
        if (todo.Count == 0) return [.. tris];
        var dead = new HashSet<int>();
        // Each split takes one needle away; the guard stops an input that is not a closed mesh from going round.
        for (int guard = 0; todo.Count > 0 && guard < 4 * triangles.Count + 16; guard++)
        {
            var i = todo.Dequeue();
            if (dead.Contains(i) || !Needle(tris[i], out var n)) continue;
            var (a, b, c) = n;
            if (!owner.TryGetValue(Pack(b, a), out var j) || j == i || dead.Contains(j)) continue;
            var other = tris[j];
            var d = other.A != a && other.A != b ? other.A : other.B != a && other.B != b ? other.B : other.C;
            if (d == c || d == a || d == b) continue;
            for (int e = 0; e < 3; e++) { owner.Remove(Edge(tris[i], e)); owner.Remove(Edge(other, e)); }
            dead.Add(i);
            // The other triangle (b, a, d) becomes (b, c, d) and (c, a, d): b→c and c→a take the needle's place beside its neighbours.
            tris[j] = (b, c, d);
            tris.Add((c, a, d));
            var k = tris.Count - 1;
            for (int e = 0; e < 3; e++) { owner[Edge(tris[j], e)] = j; owner[Edge(tris[k], e)] = k; }
            todo.Enqueue(j);
            todo.Enqueue(k);
        }
        var o = new List<(int A, int B, int C)>(tris.Count - dead.Count);
        for (int i = 0; i < tris.Count; i++) if (!dead.Contains(i)) o.Add(tris[i]);
        return [.. o];
    }

    /// <summary>The area a group's triangles cover, a triangle given more than once on the same indices the same way round counted once.</summary>
    static double CoveredOnce(List<int> group, (int A, int B, int C)[] tris, Vec3[] normals)
    {
        // Each triangle by its corners turned so the least index comes first (its way round kept): the first two packed, the third listed.
        var seen = new Dictionary<long, List<int>>(EdgeKeys.Comparer);
        var covered = 0.0;
        foreach (var t in group)
        {
            var (a, b, c) = tris[t];
            if (b < a && b < c) (a, b, c) = (b, c, a);
            else if (c < a && c < b) (a, b, c) = (c, a, b);
            var k = Pack(a, b);
            if (!seen.TryGetValue(k, out var thirds)) seen[k] = thirds = new List<int>(1);
            if (thirds.Contains(c)) continue;
            thirds.Add(c);
            covered += normals[t].Length / 2;
        }
        return covered;
    }

    /// <summary>A directed edge as one number: its start in the high half, its end in the low.</summary>
    static long Pack(int a, int b) => ((long)a << 32) | (uint)b;
    static int From(long e) => (int)(e >> 32);
    static int To(long e) => (int)e;
    static long Edge((int A, int B, int C) t, int i) => i switch { 0 => Pack(t.A, t.B), 1 => Pack(t.B, t.C), _ => Pack(t.C, t.A) };
    static long Undirected(long e) => From(e) < To(e) ? e : Pack(To(e), From(e));

    /// <summary>The mesh's vertices projected on a face's plane.</summary>
    sealed class Plane(IReadOnlyList<Vec3> vertices, Vec3 u, Vec3 v)
    {
        public Vec2 At(int i) => VecMath.Project(vertices[i], u, v);

        public Vec2[] Of(List<int> ids)
        {
            var o = new Vec2[ids.Count];
            for (int i = 0; i < o.Length; i++) o[i] = At(ids[i]);
            return o;
        }
    }

    /// <summary>A loop's signed area, as <see cref="Polygon2.SignedArea(IReadOnlyList{Vec2})"/>'s, each corner taken from the first.</summary>
    static double LocalArea(Vec2[] loop)
    {
        if (loop.Length < 3) return 0;
        var o = loop[0];
        double a = 0;
        for (int i = 1; i < loop.Length - 1; i++)
        {
            var (p, q) = (loop[i] - o, loop[i + 1] - o);
            a += p.X * q.Y - q.X * p.Y;
        }
        return a / 2;
    }

    static (Vec2 Min, Vec2 Max) BoxOf(Vec2[] loop)
    {
        double x0 = double.MaxValue, y0 = double.MaxValue, x1 = double.MinValue, y1 = double.MinValue;
        foreach (var p in loop) { x0 = Math.Min(x0, p.X); y0 = Math.Min(y0, p.Y); x1 = Math.Max(x1, p.X); y1 = Math.Max(y1, p.Y); }
        return (new Vec2(x0, y0), new Vec2(x1, y1));
    }

    /// <summary>A point just inside a loop's first edge, on its left (holes run the other way: inside the hole).</summary>
    static Vec2 Inside(Vec2[] loop)
    {
        var (a, b) = (loop[0], loop[1]);
        var d = (b - a).Normalized();
        return (a + b) * 0.5 - d.Perp * 1e-6;
    }

    /// <summary>
    /// Chain directed boundary edges into closed loops. Where a vertex has more
    /// than one way on (two loops touching at a point), the sharpest left turn is
    /// taken, which keeps every loop simple.
    /// </summary>
    static List<List<int>> Loops(List<long> edges, Plane p)
    {
        var from = new Dictionary<int, List<int>>();
        foreach (var e in edges) { if (!from.TryGetValue(From(e), out var l)) from[From(e)] = l = []; l.Add(To(e)); }
        var used = new HashSet<long>(EdgeKeys.Comparer);
        var loops = new List<List<int>>();
        var options = new List<int>();
        foreach (var start in edges)
        {
            if (used.Contains(start)) continue;
            var loop = new List<int> { From(start) };
            used.Add(start);
            int prev = From(start), cur = To(start);
            for (int guard = 0; cur != From(start) && guard < edges.Count + 1; guard++)
            {
                loop.Add(cur);
                options.Clear();
                // An open mesh (a shell with gaps): a boundary may end where no edge goes on; that loop is left open, and dropped.
                if (!from.TryGetValue(cur, out var outs)) break;
                foreach (var n in outs) if (!used.Contains(Pack(cur, n))) options.Add(n);
                if (options.Count == 0) break;
                var next = options[0];
                if (options.Count > 1)
                {
                    var dIn = (p.At(cur) - p.At(prev)).Normalized();
                    double Turn(int n)
                    {
                        var dOut = (p.At(n) - p.At(cur)).Normalized();
                        return Math.Atan2(Vec2.Cross(dIn, dOut), Vec2.Dot(dIn, dOut));
                    }
                    // The first of the sharpest, as MaxBy.
                    var best = Turn(next);
                    for (int i = 1; i < options.Count; i++)
                    {
                        var turn = Turn(options[i]);
                        if (turn.CompareTo(best) > 0) { best = turn; next = options[i]; }
                    }
                }
                used.Add(Pack(cur, next));
                (prev, cur) = (cur, next);
            }
            if (loop.Count >= 3) loops.Add(loop);
        }
        return loops;
    }
}
