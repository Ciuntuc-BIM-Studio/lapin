using Lapin.Geometry;

namespace Lapin.Architecture.Shell;

/// <summary>
/// One ring of a shell's footprint (docs/plan-shell-volume.md §2.1, decision 3668): its corners in plan (metres), an outline
/// counter-clockwise or a hole (a courtyard) clockwise, the building on the left of every side; collinear corners joined and the
/// ring started at its lowest corner (the lowest y, then the lowest x), so its sides are numbered the same way every time it is
/// read again: side <c>k</c> runs from corner <c>k</c> to the next.
/// </summary>
public sealed record FootRing(IReadOnlyList<Vec2> Points, bool Hole)
{
    public double Area => Math.Abs(Polygon2.SignedArea(Points));
}

/// <summary>
/// The geometry of a shell's footprints, with no model: a body cut at a height, rings made canonical, sides pushed or pulled,
/// footprints compared (terraces and cantilevers, decision 3584) and laid out as rectangles for the space layout's blocks.
/// </summary>
public static class ShellFootprints
{
    /// <summary>Lengths closer than this are one (m).</summary>
    public const double Tol = 1e-6;
    /// <summary>How far off a side may lean and still be read as orthogonal (m over its length).</summary>
    public const double OrthoTol = 1e-4;

    /// <summary>
    /// The footprint the bodies leave at height <paramref name="z"/>, as a plan reads them at its cut: each body's section joined
    /// with the others' (overlapping bodies make one outline), outlines and their holes, made canonical.
    /// </summary>
    public static List<FootRing> Cut(IEnumerable<Solid> bodies, double z)
    {
        var view = new ViewFrame(new Vec3(0, 0, z), new Vec3(1, 0, 0), new Vec3(0, 1, 0), new Vec3(0, 0, -1));
        var segs = new List<RegionBooleans.Seg>();
        var operand = 0;
        foreach (var b in bodies)
        {
            var loops = HiddenLines.Section(b, view);
            if (loops.Count == 0) continue;
            foreach (var l in loops)
                for (var i = 0; i < l.Length; i++) segs.Add(new(l[i], l[(i + 1) % l.Length], 0, operand));
            operand++;
        }
        return operand == 0 ? [] : FromRegions(RegionBooleans.Apply(segs, operand, RegionBooleans.Op.Union, 1e-7));
    }

    /// <summary>Rings as a footprint keeps them: each region's outline then its holes, the regions from the lowest, each canonical.</summary>
    public static List<FootRing> FromRegions(IEnumerable<RegionBooleans.Region> regions)
    {
        var o = new List<FootRing>();
        foreach (var r in regions
            .Select(r => (Outer: Canonical(r.Outer.Pts, hole: false), Holes: r.Holes.Select(h => Canonical(h.Pts, hole: true)).Where(h => h != null).ToList()))
            .Where(r => r.Outer != null)
            .OrderBy(r => r.Outer!.Points[0].Y).ThenBy(r => r.Outer!.Points[0].X))
        {
            o.Add(r.Outer!);
            o.AddRange(r.Holes.OrderBy(h => h!.Points[0].Y).ThenBy(h => h!.Points[0].X)!);
        }
        return o;
    }

    /// <summary>Rings given as corners (a footprint drawn, read back): joined as one region set (even-odd), made canonical.</summary>
    public static List<FootRing> FromLoops(IEnumerable<IReadOnlyList<Vec2>> loops)
    {
        var segs = new List<RegionBooleans.Seg>();
        foreach (var l in loops)
            for (var i = 0; i < l.Count; i++) segs.Add(new(l[i], l[(i + 1) % l.Count], 0, 0));
        return segs.Count == 0 ? [] : FromRegions(RegionBooleans.Apply(segs, 1, RegionBooleans.Op.Union, 1e-7));
    }

    /// <summary>
    /// A ring made canonical: rounded to the micrometre, repeated corners and collinear ones taken out, turned the way its kind
    /// turns (an outline counter-clockwise, a hole clockwise), started at its lowest corner; null when nothing with an area is left.
    /// </summary>
    public static FootRing? Canonical(IReadOnlyList<Vec2> pts, bool hole)
    {
        var p = pts.Select(q => new Vec2(Math.Round(q.X, 6), Math.Round(q.Y, 6))).ToList();
        for (var changed = true; changed && p.Count >= 3;)
        {
            changed = false;
            for (var i = 0; i < p.Count && p.Count >= 3; i++)
            {
                Vec2 a = p[(i - 1 + p.Count) % p.Count], b = p[i], c = p[(i + 1) % p.Count];
                // A repeated corner, or one on the line of its neighbours (straight on, or a spike going back).
                if ((b - a).Length < Tol || Math.Abs(Vec2.Cross(b - a, c - b)) < Tol * Math.Max(1, Math.Max((b - a).Length, (c - b).Length)))
                {
                    p.RemoveAt(i);
                    changed = true;
                    i--;
                }
            }
        }
        if (p.Count < 3 || Math.Abs(Polygon2.SignedArea(p)) < 1e-8) return null;
        if (Polygon2.SignedArea(p) > 0 == hole) p.Reverse();
        var start = 0;
        for (var i = 1; i < p.Count; i++)
            if (p[i].Y < p[start].Y - Tol || Math.Abs(p[i].Y - p[start].Y) <= Tol && p[i].X < p[start].X) start = i;
        return new FootRing([.. p.Skip(start), .. p.Take(start)], hole);
    }

    /// <summary>Whether every side of every ring runs along x or y.</summary>
    public static bool IsOrthogonal(IEnumerable<FootRing> rings) => rings.All(r => FirstLeaning(r) == null);

    /// <summary>The first side of a ring that runs along neither x nor y, with its angle to x in degrees; null when there is none.</summary>
    public static (int Side, double Degrees)? FirstLeaning(FootRing r)
    {
        for (var k = 0; k < r.Points.Count; k++)
        {
            var d = r.Points[(k + 1) % r.Points.Count] - r.Points[k];
            if (Math.Abs(d.X) > OrthoTol && Math.Abs(d.Y) > OrthoTol)
            {
                var deg = Math.Atan2(d.Y, d.X) * 180 / Math.PI;
                deg = ((deg % 180) + 180) % 180;
                return (k, Math.Round(deg, 1));
            }
        }
        return null;
    }

    /// <summary>The side's outward normal (away from the building): the right of its direction, the building being on its left.</summary>
    public static Vec2 Outward(Vec2 a, Vec2 b)
    {
        var d = (b - a).Normalized();
        return new Vec2(d.Y, -d.X);
    }

    /// <summary>The compass word of an outward normal (N, S, E, W; the plan's y is north), or null when it leans.</summary>
    public static string? Facing(Vec2 n) =>
        Math.Abs(n.X) < OrthoTol ? (n.Y > 0 ? "N" : "S") : Math.Abs(n.Y) < OrthoTol ? (n.X > 0 ? "E" : "W") : null;

    /// <summary>
    /// Side <paramref name="side"/> of ring <paramref name="ring"/> moved <paramref name="by"/> metres along its outward normal
    /// (positive pulls it out, negative pushes it in: a setback), its neighbours stretched to follow. Throws when the footprint is
    /// not orthogonal, or when moved that far a ring would cross itself or another, or vanish.
    /// </summary>
    public static List<FootRing> Push(IReadOnlyList<FootRing> rings, int ring, int side, double by)
    {
        if (ring < 0 || ring >= rings.Count || side < 0 || side >= rings[ring].Points.Count) throw new Lapin.Platform.CommandException("There is no such side.");
        if (!IsOrthogonal(rings)) throw new Lapin.Platform.CommandException("Only an orthogonal footprint's sides are pushed or pulled in this stage.");
        var r = rings[ring];
        var p = r.Points.ToList();
        var n = Outward(p[side], p[(side + 1) % p.Count]);
        p[side] += n * by;
        p[(side + 1) % p.Count] += n * by;
        return Moved(rings, ring, p);
    }

    /// <summary>
    /// Part of a side moved (decision 3751): the stretch of side <paramref name="side"/> between <paramref name="from"/> and
    /// <paramref name="to"/> (positions along it: x for a side facing N or S, y for one facing E or W, clipped to the side) moved
    /// <paramref name="by"/> metres along its outward normal, the rest of the side staying: a step in the footprint. The whole side
    /// given, the side moves as <see cref="Push"/> moves it. Throws as Push does.
    /// </summary>
    public static List<FootRing> PushPart(IReadOnlyList<FootRing> rings, int ring, int side, double by, double from, double to)
    {
        if (ring < 0 || ring >= rings.Count || side < 0 || side >= rings[ring].Points.Count) throw new Lapin.Platform.CommandException("There is no such side.");
        if (!IsOrthogonal(rings)) throw new Lapin.Platform.CommandException("Only an orthogonal footprint's sides are pushed or pulled in this stage.");
        var pts = rings[ring].Points;
        var (a, b) = (pts[side], pts[(side + 1) % pts.Count]);
        var alongX = Math.Abs(b.Y - a.Y) < Tol;
        double Coord(Vec2 v) => alongX ? v.X : v.Y;
        var (lo, hi) = (Math.Min(Coord(a), Coord(b)), Math.Max(Coord(a), Coord(b)));
        var (f, t) = (Math.Max(lo, Math.Min(from, to)), Math.Min(hi, Math.Max(from, to)));
        if (t - f < 1e-3) throw new Lapin.Platform.CommandException("The part to move lies off that side.");
        if (f - lo < Tol && hi - t < Tol) return Push(rings, ring, side, by);
        Vec2 At(double c) => alongX ? new Vec2(c, a.Y) : new Vec2(a.X, c);
        // The part's two ends in the side's own order (from a to b).
        var (c0, c1) = Coord(a) < Coord(b) ? (f, t) : (t, f);
        var n = Outward(a, b);
        var p = pts.ToList();
        p.InsertRange(side + 1, [At(c0), At(c0) + n * by, At(c1) + n * by, At(c1)]);
        return Moved(rings, ring, p);
    }

    /// <summary>A ring's corners moved: checked (not turned inside out, not crossing itself or another ring) and read again.</summary>
    static List<FootRing> Moved(IReadOnlyList<FootRing> rings, int ring, List<Vec2> p)
    {
        var r = rings[ring];
        // Pushed past the side across from it, the ring turns inside out (its area changes sign): refused before it is made canonical.
        if (Polygon2.SignedArea(p) > 0 != Polygon2.SignedArea(r.Points) > 0 || Math.Abs(Polygon2.SignedArea(p)) < 1e-8)
            throw new Lapin.Platform.CommandException("Pushed that far, the side would cross the one across from it.");
        var moved = Canonical(p, r.Hole) ?? throw new Lapin.Platform.CommandException("Pushed that far, the side would close the footprint.");
        if (!Simple(moved.Points)) throw new Lapin.Platform.CommandException("Pushed that far, the side would cross another side of the footprint.");
        var o = rings.ToList();
        o[ring] = moved;
        for (var i = 0; i < o.Count; i++)
            if (i != ring && Cross(o[i].Points, moved.Points)) throw new Lapin.Platform.CommandException("Pushed that far, the side would cross another outline or a courtyard.");
        // Read again as regions, so the rings stay in the canonical order a footprint is read in.
        return FromLoops(o.Select(x => x.Points));
    }

    /// <summary>Whether a ring's sides meet only at their shared corners.</summary>
    public static bool Simple(IReadOnlyList<Vec2> p)
    {
        var n = p.Count;
        for (var i = 0; i < n; i++)
            for (var j = i + 1; j < n; j++)
            {
                if (j == i + 1 || i == 0 && j == n - 1) continue;
                if (Polyline2.SegmentsDistance(p[i], p[(i + 1) % n], p[j], p[(j + 1) % n]) < Tol) return false;
            }
        return true;
    }

    static bool Cross(IReadOnlyList<Vec2> a, IReadOnlyList<Vec2> b)
    {
        for (var i = 0; i < a.Count; i++)
            for (var j = 0; j < b.Count; j++)
                if (Polyline2.SegmentsDistance(a[i], a[(i + 1) % a.Count], b[j], b[(j + 1) % b.Count]) < Tol) return true;
        return false;
    }

    /// <summary>The footprint's area: its outlines less its holes.</summary>
    public static double Area(IEnumerable<FootRing> rings) => rings.Sum(r => r.Hole ? -r.Area : r.Area);

    /// <summary>What lies in <paramref name="a"/> and not in <paramref name="b"/> (below less above: a terrace; above less below: a cantilever).</summary>
    public static List<FootRing> Subtract(IReadOnlyList<FootRing> a, IReadOnlyList<FootRing> b)
    {
        if (a.Count == 0) return [];
        var segs = new List<RegionBooleans.Seg>();
        foreach (var r in a) for (var i = 0; i < r.Points.Count; i++) segs.Add(new(r.Points[i], r.Points[(i + 1) % r.Points.Count], 0, 0));
        foreach (var r in b) for (var i = 0; i < r.Points.Count; i++) segs.Add(new(r.Points[i], r.Points[(i + 1) % r.Points.Count], 0, 1));
        return FromRegions(RegionBooleans.Apply(segs, 2, RegionBooleans.Op.Subtract, 1e-7)).Where(r => r.Hole || r.Area > 1e-4).ToList();
    }

    /// <summary>
    /// An orthogonal footprint laid out as rectangles (x1, x2, y1, y2), row by row between its corners' y, each row's cells inside
    /// it joined west to east: what the space layout's blocks give a space.
    /// </summary>
    public static List<(double X1, double X2, double Y1, double Y2)> Rectangles(IReadOnlyList<FootRing> rings)
    {
        var xs = rings.SelectMany(r => r.Points).Select(p => p.X).Distinct().OrderBy(v => v).ToList();
        var ys = rings.SelectMany(r => r.Points).Select(p => p.Y).Distinct().OrderBy(v => v).ToList();
        var loops = rings.Select(r => r.Points.ToArray()).ToList();
        var o = new List<(double, double, double, double)>();
        for (var j = 0; j + 1 < ys.Count; j++)
        {
            double? from = null;
            for (var i = 0; i + 1 < xs.Count; i++)
            {
                var inside = Polygon2.Inside(loops, new Vec2((xs[i] + xs[i + 1]) / 2, (ys[j] + ys[j + 1]) / 2));
                if (inside && from == null) from = xs[i];
                if (!inside && from is { } f) { o.Add((f, xs[i], ys[j], ys[j + 1])); from = null; }
            }
            if (from is { } last) o.Add((last, xs[^1], ys[j], ys[j + 1]));
        }
        return o;
    }
}
