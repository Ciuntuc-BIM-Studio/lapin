using Lapin.Geometry;

namespace Lapin.Studio;

/// <summary>
/// A panel's body (docs/plan-studio-furniture-panels.md §2.4, decision 3187): a face's outline given a thickness along its normal, between two planes
/// parallel to the face (<c>lo</c> and <c>hi</c>, signed distances from it along its outward normal), each side bounded by a plane of its
/// own: square to the face (no joint), or the plane a joint with the neighbouring panel cuts it on (a butt's, a mitre's). Each corner is
/// where its two sides' planes and the top or bottom plane meet, so a face of any shape, at any angle to its neighbours, comes out exact.
/// </summary>
public static class PanelSlab
{
    /// <summary>A plane through <see cref="P"/> with the normal <see cref="N"/>.</summary>
    public sealed record Plane(Vec3 P, Vec3 N)
    {
        public double D => Vec3.Dot(N, P);
        public double Distance(Vec3 q) => Vec3.Dot(N, q) - D;
    }

    /// <summary>Where three planes meet; null when two of them are parallel.</summary>
    public static Vec3? Meet(Plane a, Plane b, Plane c)
    {
        var bc = Vec3.Cross(b.N, c.N);
        var det = Vec3.Dot(a.N, bc);
        if (Math.Abs(det) < 1e-10) return null;
        return (bc * a.D + Vec3.Cross(c.N, a.N) * b.D + Vec3.Cross(a.N, b.N) * c.D) * (1 / det);
    }

    /// <summary>A loop counter-clockwise seen from where <paramref name="n"/> points (or clockwise, <paramref name="ccw"/> false).</summary>
    public static List<Vec3> Wound(IReadOnlyList<Vec3> loop, Vec3 n, bool ccw = true)
    {
        var l = loop.ToList();
        if (Vec3.Dot(VecMath.NewellNormal(l), n) > 0 != ccw) l.Reverse();
        return l;
    }

    /// <summary>The plane square to the face along its edge a–b.</summary>
    public static Plane Square(Vec3 a, Vec3 b, Vec3 n) => new(a, Vec3.Cross(b - a, n).Normalized());

    /// <summary>
    /// The panel: <paramref name="outer"/> counter-clockwise about <paramref name="n"/> (holes the other way), from <paramref name="lo"/> to
    /// <paramref name="hi"/> along it; <paramref name="sides"/>[i] bounds the edge from corner i to the next (null: square to the face).
    /// Null with why when a side's plane folds an edge back (a joint deeper than the panel is wide) or leaves no area.
    /// </summary>
    public static (Solid? Solid, string? Problem) Build(IReadOnlyList<Vec3> outer, IReadOnlyList<IReadOnlyList<Vec3>> holes, Vec3 n, double lo, double hi, IReadOnlyList<Plane?> sides)
    {
        var (solid, problem, _, _) = Make(outer, holes, n, lo, hi, sides);
        return (solid, problem);
    }

    /// <summary><see cref="Build"/> with its two outlines: at <paramref name="lo"/> and at <paramref name="hi"/>, corner by corner as the outline's.</summary>
    public static (Solid? Solid, string? Problem, List<Vec3> Low, List<Vec3> High) Make(IReadOnlyList<Vec3> outer, IReadOnlyList<IReadOnlyList<Vec3>> holes, Vec3 n, double lo, double hi, IReadOnlyList<Plane?> sides)
    {
        n = n.Normalized();
        var count = outer.Count;
        if (count < 3) return (null, "The face has no area.", [], []);
        if (!(hi - lo > 1e-6)) return (null, "The panel needs a thickness.", [], []);
        var o = outer[0];
        var planes = new Plane[count];
        for (var i = 0; i < count; i++)
        {
            var sq = Square(outer[i], outer[(i + 1) % count], n);
            // Facing out of the panel, as the square plane does.
            planes[i] = sides.Count > i && sides[i] is { } s ? (Vec3.Dot(s.N, sq.N) >= 0 ? s : s with { N = -s.N }) : sq;
        }
        List<Vec3> Ring(double h)
        {
            var level = new Plane(o + n * h, n);
            var ring = new List<Vec3>(count);
            for (var j = 0; j < count; j++)
            {
                var (before, after) = (planes[(j + count - 1) % count], planes[j]);
                if (Meet(before, after, level) is { } at) { ring.Add(at); continue; }
                // Two sides in one plane (a straight run of the outline): the corner raised, then onto the side.
                var q = outer[j] + n * (h - Vec3.Dot(outer[j] - o, n));
                ring.Add(q - after.N * after.Distance(q));
            }
            return ring;
        }
        var (bottom, top) = (Ring(lo), Ring(hi));
        foreach (var ring in new[] { bottom, top })
        {
            if (Vec3.Dot(VecMath.NewellNormal(ring), n) <= 1e-9) return (null, "The joints leave the panel no area.", [], []);
            for (var i = 0; i < count; i++)
                if (Vec3.Dot(ring[(i + 1) % count] - ring[i], outer[(i + 1) % count] - outer[i]) <= 1e-12)
                    return (null, "A joint cuts deeper than the panel is wide.", [], []);
        }
        var verts = new List<Vec3>();
        var faces = new List<FaceInput>();
        int[] Add(IEnumerable<Vec3> pts) { var from = verts.Count; verts.AddRange(pts); return [.. Enumerable.Range(from, verts.Count - from)]; }
        var b = Add(bottom);
        var t = Add(top);
        var hb = new List<int[]>();
        var ht = new List<int[]>();
        void Sides(int[] lower, int[] upper, Func<int, Vec3> outward)
        {
            for (var i = 0; i < lower.Length; i++)
            {
                var k = (i + 1) % lower.Length;
                faces.Add(new FaceInput([lower[i], lower[k], upper[k], upper[i]], null, outward(i)));
            }
        }
        Sides(b, t, i => planes[i].N);
        foreach (var hole in holes)
        {
            var h = Wound(hole, n, ccw: false);
            var shift = (double z) => h.Select(p => p + n * (z - Vec3.Dot(p - o, n))).ToList();
            var (hl, hu) = (Add(shift(lo)), Add(shift(hi)));
            hb.Add(hl);
            ht.Add(hu);
            Sides(hl, hu, i => Vec3.Cross(h[(i + 1) % h.Count] - h[i], n));
        }
        faces.Add(new FaceInput(t, [.. ht], n));
        faces.Add(new FaceInput(b, [.. hb], -n));
        var solid = SolidBuilder.Make(verts, faces, "studio");
        return solid.Faces.Length >= 5 ? (solid, null, bottom, top) : (null, "The panel could not be built.", [], []);
    }
}
