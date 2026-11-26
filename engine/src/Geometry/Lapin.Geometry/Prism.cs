namespace Lapin.Geometry;

/// <summary>
/// Sweeps of planar profiles: nearly everything a building model authors
/// (walls, slabs, beams, columns) is one of these.
/// </summary>
public static class Prism
{
    /// <summary>
    /// A profile swept along <paramref name="d"/>, its volume positive whichever way the ring runs: swept again from the
    /// ring reversed when the first comes out inside out (the caller's ring is left as it was).
    /// </summary>
    public static Solid? ExtrudeOriented(IReadOnlyList<Vec3> profile, Vec3 d, string? tag = null)
    {
        var s = Extrude(profile, null, d, tag);
        if (s == null || Measure.SignedVolume(s) >= 0) return s;
        return Extrude([.. profile.Reverse()], null, d, tag);
    }

    /// <summary>
    /// Sweep a planar polygon (optionally with holes) along <paramref name="d"/>.
    /// Caps are tagged "start" / "end", the outer sides "side", the hole sides
    /// "reveal". Null for a degenerate profile or a sweep inside its own plane.
    /// </summary>
    public static Solid? Extrude(IReadOnlyList<Vec3> profile, IReadOnlyList<IReadOnlyList<Vec3>>? holes, Vec3 d, string? tag = null)
    {
        if (profile.Count < 3) return null;
        var raw = VecMath.NewellNormal(profile);
        var area = raw.Length;
        if (area < Tolerance.Area) return null;
        var n = raw * (1 / area);
        var along = Vec3.Dot(n, d);
        if (Math.Abs(along) < 1e-12) return null;

        // Orient the outer ring so its normal runs with the sweep; holes the other way.
        var outer = along < 0 ? profile.Reverse().ToList() : profile.ToList();
        if (along < 0) n = -n;
        var rings = new List<List<Vec3>> { outer };
        foreach (var h in holes ?? [])
        {
            if (h.Count < 3) continue;
            var hn = VecMath.NewellNormal(h);
            rings.Add(Vec3.Dot(hn, n) > 0 ? h.Reverse().ToList() : h.ToList());
        }

        var verts = new List<Vec3>();
        var lo = new List<int[]>();
        var hi = new List<int[]>();
        foreach (var r in rings)
        {
            lo.Add(r.Select(p => { verts.Add(p); return verts.Count - 1; }).ToArray());
            hi.Add(r.Select(p => { verts.Add(p + d); return verts.Count - 1; }).ToArray());
        }

        var faces = new List<FaceInput>
        {
            new(lo[0].Reverse().ToArray(), lo.Skip(1).Select(l => l.Reverse().ToArray()).ToArray(), -n, "start"),
            new(hi[0], hi.Skip(1).ToArray(), n, "end"),
        };
        for (int r = 0; r < rings.Count; r++)
        {
            var ring = rings[r];
            for (int i = 0; i < ring.Count; i++)
            {
                int j = (i + 1) % ring.Count;
                // (edge) × (sweep) points away from the material for the outer ring
                // and, with the hole wound the other way, into the hole for a hole.
                var outward = Vec3.Cross(ring[j] - ring[i], d);
                faces.Add(new FaceInput([lo[r][i], lo[r][j], hi[r][j], hi[r][i]], null, outward, r == 0 ? "side" : "reveal"));
            }
        }
        return SolidBuilder.Make(verts, faces, tag);
    }

    /// <summary>
    /// A profile without holes swept along <paramref name="d"/> (as <see cref="ExtrudeOriented"/>), then cut by planes: of each
    /// <c>(Point, Normal)</c> only what lies on the side its normal points to is kept, and the cut is closed by a face of its own
    /// tagged <paramref name="capTag"/>. A roof's square eave (decision 882, A4): a plumb band cut by the plane through its top
    /// eave edge square to its slope. Faces are clipped Sutherland–Hodgman (exact for convex faces, which a prism's sides are).
    /// Null when nothing is left; the plain prism when no plane cuts it.
    /// </summary>
    public static Solid? ExtrudeClipped(IReadOnlyList<Vec3> profile, Vec3 d, IReadOnlyList<(Vec3 Point, Vec3 Normal)> keep, string? tag = null, string capTag = "cut")
    {
        var solid = ExtrudeOriented(profile, d, tag);
        if (solid == null || keep.Count == 0) return solid;
        var faces = new List<(List<Vec3> Loop, Vec3 Normal, string? Tag)>();
        foreach (var f in solid.Faces)
        {
            if (f.Holes is { Length: > 0 }) return solid;
            faces.Add(([.. f.Outer.Select(i => solid.Vertices[i])], f.Normal, f.Tag));
        }
        const double Eps = 1e-9, On = 1e-7;
        foreach (var (point, raw) in keep)
        {
            if (raw.Length < 1e-12) continue;
            var nrm = raw * (1 / raw.Length);
            double F(Vec3 p) => Vec3.Dot(p - point, nrm);
            if (faces.All(f => f.Loop.All(p => F(p) >= -On))) continue;
            var next = new List<(List<Vec3> Loop, Vec3 Normal, string? Tag)>();
            var cuts = new List<(Vec3 A, Vec3 B)>();
            foreach (var (loop, n, t) in faces)
            {
                var clipped = Polygon2.ClipHalf(loop, F, Eps);
                if (clipped.Count < 3 || VecMath.NewellNormal(clipped).Length < 1e-12) continue;
                next.Add((clipped, n, t));
                for (var i = 0; i < clipped.Count; i++)
                {
                    var (a, b) = (clipped[i], clipped[(i + 1) % clipped.Count]);
                    // An edge along the cut: the cap runs it the other way round.
                    if (Math.Abs(F(a)) <= On && Math.Abs(F(b)) <= On && (b - a).Length > 1e-9) cuts.Add((b, a));
                }
            }
            if (next.Count == 0) return null;
            // The cap: the cut edges chained into loops.
            var left = cuts.ToList();
            while (left.Count > 0)
            {
                var loop = new List<Vec3> { left[0].A, left[0].B };
                left.RemoveAt(0);
                for (var guard = 0; guard < 10000 && left.Count > 0 && (loop[^1] - loop[0]).Length > On; guard++)
                {
                    var k = left.FindIndex(s => (s.A - loop[^1]).Length <= On);
                    if (k < 0) break;
                    loop.Add(left[k].B);
                    left.RemoveAt(k);
                }
                if ((loop[^1] - loop[0]).Length <= On) loop.RemoveAt(loop.Count - 1);
                if (loop.Count < 3) continue;
                if (Vec3.Dot(VecMath.NewellNormal(loop), nrm) > 0) loop.Reverse();
                next.Add((loop, -nrm, capTag));
            }
            faces = next;
        }
        // The loops welded into one vertex list.
        var verts = new List<Vec3>();
        var index = new Dictionary<(long, long, long), int>();
        int Id(Vec3 p)
        {
            var k = ((long)Math.Round(p.X * 1e7), (long)Math.Round(p.Y * 1e7), (long)Math.Round(p.Z * 1e7));
            if (!index.TryGetValue(k, out var i)) { i = verts.Count; verts.Add(p); index[k] = i; }
            return i;
        }
        var inputs = new List<FaceInput>();
        foreach (var (loop, n, t) in faces)
        {
            var ids = new List<int>();
            foreach (var p in loop) { var i = Id(p); if (ids.Count == 0 || ids[^1] != i) ids.Add(i); }
            if (ids.Count > 1 && ids[0] == ids[^1]) ids.RemoveAt(ids.Count - 1);
            if (ids.Count >= 3) inputs.Add(new FaceInput([.. ids], null, n, t));
        }
        return inputs.Count >= 4 ? SolidBuilder.Make(verts, inputs, tag) : null;
    }

    /// <summary>Extrude a plan footprint up from <paramref name="baseZ"/>; caps tagged "bottom" / "top".</summary>
    public static Solid? ExtrudeFootprint(IReadOnlyList<Vec2> footprint, double baseZ, double height, string? tag = null)
    {
        if (footprint.Count < 3 || !(height > 0)) return null;
        var s = Extrude(footprint.Select(p => p.At(baseZ)).ToArray(), null, new Vec3(0, 0, height), tag);
        return s == null ? null : s with
        {
            Faces = s.Faces.Select(f => f.Tag switch { "start" => f with { Tag = "bottom" }, "end" => f with { Tag = "top" }, _ => f }).ToArray(),
        };
    }

    /// <summary>
    /// Extrude a plan footprint with holes (islands cut out of it) up from <paramref name="baseZ"/>; caps tagged "bottom" / "top",
    /// the holes' sides "reveal". With no hole, the same as <see cref="ExtrudeFootprint(IReadOnlyList{Vec2}, double, double, string?)"/>.
    /// </summary>
    public static Solid? ExtrudeFootprint(IReadOnlyList<Vec2> footprint, IReadOnlyList<IReadOnlyList<Vec2>>? holes, double baseZ, double height, string? tag = null)
    {
        if (holes is not { Count: > 0 }) return ExtrudeFootprint(footprint, baseZ, height, tag);
        if (footprint.Count < 3 || !(height > 0)) return null;
        var s = Extrude(footprint.Select(p => p.At(baseZ)).ToArray(), holes.Select(h => (IReadOnlyList<Vec3>)h.Select(p => p.At(baseZ)).ToArray()).ToList(), new Vec3(0, 0, height), tag);
        return s == null ? null : s with
        {
            Faces = s.Faces.Select(f => f.Tag switch { "start" => f with { Tag = "bottom" }, "end" => f with { Tag = "top" }, _ => f }).ToArray(),
        };
    }

    public static Solid? Box(Vec3 center, double sx, double sy, double sz, string? tag = null)
    {
        if (!(sx > 0) || !(sy > 0) || !(sz > 0)) return null;
        double hx = sx / 2, hy = sy / 2;
        Vec2[] fp = [new(center.X - hx, center.Y - hy), new(center.X + hx, center.Y - hy), new(center.X + hx, center.Y + hy), new(center.X - hx, center.Y + hy)];
        return ExtrudeFootprint(fp, center.Z - sz / 2, sz, tag);
    }

    /// <summary>Rectangular member from a to b (beams, rafters): width across, height up-ish.</summary>
    public static Solid? SweepBox(Vec3 a, Vec3 b, double width, double height, string? tag = null)
    {
        var axis = b - a;
        var l = axis.Length;
        if (l < 1e-12 || !(width > 0) || !(height > 0)) return null;
        var dir = axis * (1 / l);
        var worldUp = Math.Abs(dir.Z) > 0.99 ? new Vec3(1, 0, 0) : Vec3.UnitZ;
        var side = Vec3.Cross(dir, worldUp).Normalized();
        var up = Vec3.Cross(side, dir);
        double hw = width / 2, hh = height / 2;
        Vec3 C(double sw, double sh) => a + side * (sw * hw) + up * (sh * hh);
        return Extrude([C(-1, -1), C(1, -1), C(1, 1), C(-1, 1)], null, axis, tag);
    }

    /// <summary>Regular n-gon prism, the stand-in for round columns (by the chord rule when <paramref name="sides"/> is 0).</summary>
    public static Solid? Cylinder(Vec2 center, double baseZ, double radius, double height, int sides = 0, string? tag = null)
    {
        if (sides == 0) sides = Chords.Circle(radius);
        if (!(radius > 0) || !(height > 0) || sides < 3) return null;
        var fp = Enumerable.Range(0, sides).Select(i =>
        {
            var a = 2 * Math.PI * i / sides;
            return new Vec2(center.X + radius * Math.Cos(a), center.Y + radius * Math.Sin(a));
        }).ToArray();
        return ExtrudeFootprint(fp, baseZ, height, tag);
    }
}
