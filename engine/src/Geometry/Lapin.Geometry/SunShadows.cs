namespace Lapin.Geometry;

/// <summary>
/// Vector sun shadows in a drawing (docs/plan-visualisation.md, vector shadows; as Archicad draws them in elevations and
/// sections): the sun's rays are parallel, so the shadow a face casts on another's plane is its projection along them.
/// For each face the drawing sees and the sun lights, the lit faces between it and the sun are projected onto its plane;
/// what of that lies on the face, is not hidden in the view by a nearer face, is shadow. A face the sun does not reach
/// (turned away from it) is in shade whole. The result is filled areas in the view's coordinates, each owned by the
/// element whose face it lies on.
/// <para>
/// No 2D boolean library: what the drawing sees and what hides it is <see cref="ViewFaces"/>' (the surface hatches use the
/// same): the face, the shadows and the faces in front are cut into trapezoids by a sweep, and each trapezoid is tested at
/// its middle: inside the face (even-odd), inside any shadow, behind no nearer face.
/// </para>
/// </summary>
public static class SunShadows
{
    /// <summary>A shadow area in the view: its outline (view metres) and the element it lies on.</summary>
    public sealed record Area(Vec2[] Outline, int Owner);

    /// <summary>What casts in a view that cuts.</summary>
    public enum Casters
    {
        /// <summary>Only what lies beyond the cut, within the view's depth, closed by the cut areas (a section: what the cut took away casts nothing).</summary>
        Cut,
        /// <summary>Every face whole, the cut or not (a view that does not cut).</summary>
        All,
        /// <summary>
        /// The whole bodies of what the view cuts or sees beyond its cut, what lies before the cut too (a storey plan: a wall
        /// casts from its top, not from the cut plane); a body wholly before the cut (a slab overhead) casts nothing.
        /// </summary>
        Whole,
    }

    /// <summary>
    /// What to cast and receive: the solids with their owners; the view; the direction towards the sun (unit, world); whether
    /// the view cuts (only what lies beyond its plane receives and hides, within <paramref name="depth"/>); whether the casters
    /// are cut too (a section: what the cut took away casts nothing). Stops at <paramref name="maxAreas"/>.
    /// </summary>
    public static List<Area> Draw(IReadOnlyList<(Solid Solid, int Owner)> solids, ViewFrame view, Vec3 sun, bool cut = false, double depth = double.PositiveInfinity, bool cutCasters = true, int maxAreas = 200_000) =>
        Draw(new ViewFaces(solids, view, cut, depth), sun, cutCasters ? Casters.Cut : Casters.All, maxAreas);

    /// <summary>As the other, with what casts said (<see cref="Casters"/>).</summary>
    public static List<Area> Draw(IReadOnlyList<(Solid Solid, int Owner)> solids, ViewFrame view, Vec3 sun, bool cut, double depth, Casters casters, int maxAreas = 200_000) =>
        Draw(new ViewFaces(solids, view, cut, depth), sun, casters, maxAreas);

    /// <summary>
    /// As the other, on the faces a drawing sees as already worked out (<see cref="ViewFaces"/>: a section's caps among
    /// what hides), so the surface hatches and the shadows of one drawing share them.
    /// </summary>
    public static List<Area> Draw(ViewFaces scene, Vec3 sun, bool cutCasters = true, int maxAreas = 200_000) =>
        Draw(scene, sun, cutCasters ? Casters.Cut : Casters.All, maxAreas);

    /// <summary>As the other, with what casts said (<see cref="Casters"/>).</summary>
    public static List<Area> Draw(ViewFaces scene, Vec3 sun, Casters what, int maxAreas = 200_000)
    {
        sun = sun.Normalized();
        var view = scene.Frame;
        var cutCasters = what == Casters.Cut;
        // A storey plan's casters: the owners whose bodies reach past the cut plane, each whole.
        HashSet<int>? reaching = null;
        if (what == Casters.Whole && scene.Cut)
        {
            reaching = [];
            foreach (var f in scene.Faces)
                if (!reaching.Contains(f.Owner) && f.Loops.Any(l => l.Any(p => view.Depth(p) > 1e-6))) reaching.Add(f.Owner);
        }
        var casters = new List<(ViewFaces.Face Face, List<Vec3[]> Loops, Vec3 Min, Vec3 Max)>();
        foreach (var f in scene.Faces)
        {
            // A face nearly along the rays casts a sliver its neighbours' shadows cover anyway.
            if (Vec3.Dot(f.Normal, sun) <= 0.02) continue;
            if (reaching != null && !reaching.Contains(f.Owner)) continue;
            var loops = cutCasters ? f.Loops.Select(scene.Beyond).Where(l => l.Length >= 3).ToList() : f.Loops;
            if (loops.Count == 0) continue;
            var all = loops.SelectMany(l => l).ToList();
            casters.Add((f, loops, new Vec3(all.Min(p => p.X), all.Min(p => p.Y), all.Min(p => p.Z)), new Vec3(all.Max(p => p.X), all.Max(p => p.Y), all.Max(p => p.Z))));
        }
        if (cutCasters)
        {
            // Cut solids are open at the cut plane after Beyond clips away their original top/front face; include their
            // cut caps as casters so walls and columns in floor plans and sections cast watertight shadows.
            foreach (var s in scene.SeenFaces)
            {
                if (s.Face.Owner >= 0 || Vec3.Dot(s.Face.Normal, sun) <= 0.02) continue;
                var loops = s.Face.Loops;
                if (loops.Count == 0) continue;
                var all = loops.SelectMany(l => l).ToList();
                casters.Add((s.Face, loops, new Vec3(all.Min(p => p.X), all.Min(p => p.Y), all.Min(p => p.Z)), new Vec3(all.Max(p => p.X), all.Max(p => p.Y), all.Max(p => p.Z))));
            }
        }
        // Each face seen is worked out on its own, in parallel; the areas kept in the faces' order (a section's caps receive nothing).
        var seen = scene.SeenFaces.Where(s => s.Face.Owner >= 0).ToList();
        var results = new List<Vec2[]>[seen.Count];
        Parallel.For(0, seen.Count, k => results[k] = Receive(seen[k]));
        var o = new List<Area>();
        for (var k = 0; k < seen.Count && o.Count < maxAreas; k++)
            foreach (var t in results[k]) { o.Add(new Area(t, seen[k].Face.Owner)); if (o.Count >= maxAreas) break; }
        return o;

        List<Vec2[]> Receive(ViewFaces.Seen rs)
        {
            var r = rs.Face;
            var p0 = rs.P0;
            var n = r.Normal;
            var rBox = rs.Box;
            List<List<Vec2[]>> shadows = [];
            var shade = Vec3.Dot(n, sun) <= 1e-6;
            if (!shade)
            {
                var dn = Vec3.Dot(sun, n);
                foreach (var (c, cLoops, cMin, cMax) in casters)
                {
                    if (ReferenceEquals(c, r)) continue;
                    // Only what stands in front of the face's plane, on the sun's side, casts on it.
                    if (MaxSigned(cMin, cMax, p0, n) <= 1e-6) continue;
                    // Its box's corners carried onto the plane first: far from the face, nothing more to do.
                    if (!Near(cMin, cMax, p0, n, dn, rBox)) continue;
                    var projected = new List<Vec2[]>();
                    foreach (var loop in cLoops)
                    {
                        var front = ViewFaces.ClipPlane(loop, p0, n);
                        if (front.Length < 3) continue;
                        projected.Add(front.Select(v => view.Map(v - sun * (Vec3.Dot(v - p0, n) / dn))).ToArray());
                    }
                    if (projected.Count == 0) continue;
                    var b = ViewFaces.Box2(projected.SelectMany(l => l));
                    if (b.Max.X <= rBox.Min.X || b.Min.X >= rBox.Max.X || b.Max.Y <= rBox.Min.Y || b.Min.Y >= rBox.Max.Y) continue;
                    if (Math.Abs(Polygon2.SignedArea(projected[0])) < 1e-10) continue;
                    shadows.Add(projected);
                }
                if (shadows.Count == 0) return [];
            }
            // The nearer faces over this one in the view, where it may be in shadow.
            var zone = rBox;
            if (!shade)
            {
                var sb = ViewFaces.Box2(shadows.SelectMany(x => x).SelectMany(l => l));
                zone = (new Vec2(Math.Max(rBox.Min.X, sb.Min.X), Math.Max(rBox.Min.Y, sb.Min.Y)), new Vec2(Math.Min(rBox.Max.X, sb.Max.X), Math.Min(rBox.Max.Y, sb.Max.Y)));
                if (zone.Min.X >= zone.Max.X || zone.Min.Y >= zone.Max.Y) return [];
            }
            // Each place once: two flush faces that overlap (two walls, a wall and a slab's edge) would give the same shadow twice,
            // and the drawing fills its shadows even-odd, so the overlap would cancel out. The faces that face the same way are put
            // in one strict order, the nearer first (depths in steps of 1e-7, past rounding), then the drawing's order: each is
            // hidden by the ones before it, so every overlap keeps exactly one owner, the face the view sees. (A rule that hid by
            // order between near neighbours and by depth between far ones is not an order: three faces 0.09 mm apart each lost
            // the overlap to another.) The surface hatches, which share ViewFaces, are left as they were.
            var flush = new List<(ViewFaces.Seen Face, int Order)>();
            var mine = -1;
            for (var i = 0; i < scene.SeenFaces.Count; i++)
            {
                var h = scene.SeenFaces[i];
                if (ReferenceEquals(h, rs)) mine = i;
                else if (h.Face.Owner >= 0 && Vec3.Dot(h.Face.Normal, n) > 1 - 1e-9
                    && !(h.Box.Max.X <= zone.Min.X || h.Box.Min.X >= zone.Max.X || h.Box.Max.Y <= zone.Min.Y || h.Box.Min.Y >= zone.Max.Y)) flush.Add((h, i));
            }
            if (flush.Count == 0) return scene.Visible(rs, shade ? null : shadows, zone);
            var over = scene.Over(rs, zone).Where(h => !flush.Any(f => ReferenceEquals(f.Face, h))).ToList();
            var others = over.Count;
            over.AddRange(flush.Select(f => f.Face));
            return ViewFaces.Cells(rs.View, shade ? null : shadows, over.Select(h => h.View).ToList(), (k, at) =>
            {
                var dh = scene.DepthOn(over[k].Face.Normal, over[k].P0, at);
                var dr = scene.DepthOn(n, p0, at);
                if (k < others) return dh < dr - 1e-4;
                if (double.IsInfinity(dh) || double.IsInfinity(dr)) return false;
                var bh = Math.Floor(dh / 1e-7);
                var br = Math.Floor(dr / 1e-7);
                return bh < br || bh == br && flush[k - others].Order < mine;
            }, zone).ToList();
        }

        // Whether a caster's box, carried along the rays onto a plane, may reach a face's box in the view.
        bool Near(Vec3 min, Vec3 max, Vec3 p0, Vec3 n, double dn, (Vec2 Min, Vec2 Max) box)
        {
            double x0 = double.MaxValue, y0 = double.MaxValue, x1 = double.MinValue, y1 = double.MinValue;
            for (var i = 0; i < 8; i++)
            {
                var c = new Vec3((i & 1) == 0 ? min.X : max.X, (i & 2) == 0 ? min.Y : max.Y, (i & 4) == 0 ? min.Z : max.Z);
                var d = Vec3.Dot(c - p0, n);
                // A corner behind the plane stands where it is (its part is clipped away); one in front, carried onto it.
                var q = view.Map(d > 0 ? c - sun * (d / dn) : c);
                x0 = Math.Min(x0, q.X); y0 = Math.Min(y0, q.Y); x1 = Math.Max(x1, q.X); y1 = Math.Max(y1, q.Y);
            }
            return !(x1 <= box.Min.X || x0 >= box.Max.X || y1 <= box.Min.Y || y0 >= box.Max.Y);
        }
    }

    /// <summary>
    /// One drawing's shadows kept between its redraws (issue #14: an elevation of Bloc-P-4 took 2.4–2.9 s): the same areas
    /// again while the drawing looks the same way from the same place (its frame, cut and depth), the sun stands where it did,
    /// what casts is the same, and the drawing is made of the same solids (a model keeps an unchanged element's, so any
    /// change of geometry gives new ones) seeing the same faces (a piece's ends, a section's cut areas). The solids are held
    /// weakly, so a cache does not keep a model's old geometry alive.
    /// </summary>
    public sealed class Cache
    {
        (ViewFrame Frame, bool Cut, double Depth, Vec3 Sun, Casters What, int Max)? _key;
        WeakReference<Solid>?[] _solids = [];
        int[] _owners = [];
        long[] _seen = [];
        List<Area>? _areas;

        /// <summary>How many times the areas were worked out (for tests: a hit leaves it as it was).</summary>
        public int Computed { get; private set; }

        /// <summary>The scene's shadows (<see cref="SunShadows.Draw(ViewFaces, Vec3, Casters, int)"/>), from the cache when nothing they depend on changed.</summary>
        public List<Area> Draw(ViewFaces scene, Vec3 sun, Casters what, int maxAreas = 200_000)
        {
            sun = sun.Normalized();
            var key = (scene.Frame, scene.Cut, scene.Depth, sun, what, maxAreas);
            // The solids in the order their faces come, with their owners (a run of one solid's faces once). Faces of no solid
            // cannot be told apart from others: worked out every time.
            var solids = new List<Solid?>();
            var owners = new List<int>();
            var slot = new Dictionary<Solid, int>(ReferenceEqualityComparer.Instance);
            foreach (var f in scene.Faces)
            {
                if (f.Solid is not { } so) return SunShadows.Draw(scene, sun, what, maxAreas);
                if (solids.Count > 0 && ReferenceEquals(solids[^1], so) && owners[^1] == f.Owner) continue;
                slot.TryAdd(so, solids.Count);
                solids.Add(so); owners.Add(f.Owner);
            }
            // The faces seen: by their solid's place and index, a section's cut areas by what they hold.
            var seen = new long[scene.SeenFaces.Count];
            for (var i = 0; i < seen.Length; i++)
            {
                var face = scene.SeenFaces[i].Face;
                seen[i] = face.Solid is { } fs && slot.TryGetValue(fs, out var k) ? (long)k << 32 | (uint)face.Index : -1L << 32 | (uint)face.Index;
            }
            lock (this)
            {
                if (_areas != null && _key == key && Same(solids, owners, seen)) return _areas;
            }
            var areas = SunShadows.Draw(scene, sun, what, maxAreas);
            lock (this)
            {
                _key = key;
                _solids = solids.Select(x => (WeakReference<Solid>?)new WeakReference<Solid>(x!)).ToArray();
                _owners = [.. owners];
                _seen = seen;
                _areas = areas;
                Computed++;
            }
            return areas;
        }

        bool Same(List<Solid?> solids, List<int> owners, long[] seen)
        {
            if (solids.Count != _solids.Length || seen.Length != _seen.Length) return false;
            for (var i = 0; i < solids.Count; i++)
            {
                if (owners[i] != _owners[i]) return false;
                var was = _solids[i];
                if (was is null || !was.TryGetTarget(out var w) || !ReferenceEquals(w, solids[i])) return false;
            }
            return seen.AsSpan().SequenceEqual(_seen);
        }

        /// <summary>Forgets what it kept.</summary>
        public void Clear() { lock (this) { _key = null; _areas = null; _solids = []; _owners = []; _seen = []; } }
    }

    static double MaxSigned(Vec3 min, Vec3 max, Vec3 p0, Vec3 n)
    {
        var best = double.NegativeInfinity;
        for (var i = 0; i < 8; i++)
        {
            var c = new Vec3((i & 1) == 0 ? min.X : max.X, (i & 2) == 0 ? min.Y : max.Y, (i & 4) == 0 ? min.Z : max.Z);
            best = Math.Max(best, Vec3.Dot(c - p0, n));
        }
        return best;
    }

    /// <summary>A loop kept where it lies on the positive side of a plane (Sutherland–Hodgman).</summary>
    public static Vec3[] ClipPlane(Vec3[] loop, Vec3 p0, Vec3 n) => ViewFaces.ClipPlane(loop, p0, n);
}
