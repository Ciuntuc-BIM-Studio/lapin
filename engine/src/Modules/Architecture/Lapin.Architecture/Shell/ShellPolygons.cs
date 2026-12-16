using Lapin.Geometry;

namespace Lapin.Architecture.Shell;

/// <summary>
/// Cut cells (docs/plan-shell-volume.md §2.7, decision 3674; stage 6): a storey whose footprint has a leaning side, or that a
/// diagonal knife crosses, is cut into polygons instead of the grid's rectangles. The footprint is split knife by knife (the
/// grid's axes and the knives that run to the footprint first, then those that stop at another knife): a knife splits a cell
/// when the stretch of its line inside the cell lies within the knife's extent, the cell's two sides found by intersecting it
/// with the half-planes of the line (each side may be several pieces when the cell is not convex). A cell's id names what its
/// lowest corner lies between, as the grid's does (<c>B.1</c>, <c>k3.l0s4</c>).
/// </summary>
public static class ShellPolygons
{
    const double Big = 1e4;

    /// <summary>A knife's line on a storey: a point, a unit direction, and the stretch along it (t from the point) it covers.</summary>
    public readonly record struct Line(Vec2 P, Vec2 D, double T0, double T1, string Id);

    /// <summary>The knives of a storey as lines: across x at x (running north), across y at y (running east), a diagonal from a to b.</summary>
    public static List<Line> Lines(IReadOnlyList<ShellKnife> knives) =>
        [.. knives.Select(k => k.Dir switch
        {
            'x' => new Line(new Vec2(k.At, 0), new Vec2(0, 1), k.From, k.To, k.Id),
            'y' => new Line(new Vec2(0, k.At), new Vec2(1, 0), k.From, k.To, k.Id),
            _ => new Line(k.A, (k.B - k.A).Normalized(), k.From, k.To, k.Id),
        })];

    /// <summary>The cells: the footprint split by the knives, each a region (an outline and its holes) with its area and a point inside it.</summary>
    public static List<ShellCell> Cells(IReadOnlyList<FootRing> rings, IReadOnlyList<ShellKnife> knives, System.Text.Json.Nodes.JsonObject? assign,
        IReadOnlyList<(string Name, double At)> axesX, IReadOnlyList<(string Name, double At)> axesY)
    {
        var regions = Regions(rings);
        var lines = Lines(knives);
        // Knives running to the footprint first, so a T finds the cells of the knife it stops at.
        foreach (var l in lines.OrderBy(l => double.IsInfinity(l.T0) && double.IsInfinity(l.T1) ? 0 : 1))
        {
            var next = new List<RegionBooleans.Region>();
            foreach (var r in regions)
            {
                if (!Crosses(r, l)) { next.Add(r); continue; }
                var a = Clip(r, l, +1);
                var b = Clip(r, l, -1);
                if (a.Count == 0 || b.Count == 0) { next.Add(r); continue; }
                next.AddRange(a);
                next.AddRange(b);
            }
            regions = next;
        }
        var cells = new List<ShellCell>();
        var taken = new HashSet<string>(StringComparer.Ordinal);
        foreach (var r in regions.Where(r => Math.Abs(Polygon2.SignedArea(r.Outer.Pts)) > 1e-6)
            .OrderBy(r => Lowest(r.Outer.Pts).Y).ThenBy(r => Lowest(r.Outer.Pts).X))
        {
            var outer = r.Outer.Pts;
            var k = outer.IndexOf(Lowest(outer));
            var (prev, here, next) = (outer[(k - 1 + outer.Count) % outer.Count], outer[k], outer[(k + 1) % outer.Count]);
            string Name(Vec2 a, Vec2 b)
            {
                var mid = (a + b) * 0.5;
                var d = (b - a).Normalized();
                foreach (var l in lines.OrderBy(l => l.Id.StartsWith("ax.", StringComparison.Ordinal) ? 0 : 1))
                    if (Math.Abs(Vec2.Cross(l.D, d)) < 1e-6 && Math.Abs(Vec2.Cross(l.D, mid - l.P)) < 1e-5) return l.Id.StartsWith("ax.", StringComparison.Ordinal) ? l.Id[3..] : l.Id;
                foreach (var (n, at) in axesX) if (Math.Abs(a.X - at) < 1e-6 && Math.Abs(b.X - at) < 1e-6) return n;
                foreach (var (n, at) in axesY) if (Math.Abs(a.Y - at) < 1e-6 && Math.Abs(b.Y - at) < 1e-6) return n;
                for (var ri = 0; ri < rings.Count; ri++)
                {
                    var p = rings[ri].Points;
                    for (var j = 0; j < p.Count; j++)
                    {
                        var (u, v) = (p[j], p[(j + 1) % p.Count]);
                        if (Polyline2.SegmentDistance(a, u, v) < 1e-5 && Polyline2.SegmentDistance(b, u, v) < 1e-5) return ShellModel.SegmentId(ri, j);
                    }
                }
                return "?";
            }
            var id = Name(prev, here) + "." + Name(here, next);
            var baseId = id;
            for (var n = 2; !taken.Add(id); n++) id = $"{baseId}~{n}";
            var loops = new List<List<Vec2>> { outer.ToList() };
            loops.AddRange(r.Holes.Select(h => h.Pts.ToList()));
            var area = Math.Abs(Polygon2.SignedArea(outer)) - r.Holes.Sum(h => Math.Abs(Polygon2.SignedArea(h.Pts)));
            var space = (string?)assign?[id];
            cells.Add(new ShellCell(id, [], Math.Round(area, 6), Inside(loops), string.IsNullOrEmpty(space) ? null : space) { Rings = loops });
        }
        return cells;
    }

    static Vec2 Lowest(List<Vec2> pts) => pts.OrderBy(p => Math.Round(p.Y, 6)).ThenBy(p => p.X).First();

    static List<RegionBooleans.Region> Regions(IReadOnlyList<FootRing> rings)
    {
        var segs = new List<RegionBooleans.Seg>();
        foreach (var r in rings) for (var i = 0; i < r.Points.Count; i++) segs.Add(new(r.Points[i], r.Points[(i + 1) % r.Points.Count], 0, 0));
        return segs.Count == 0 ? [] : RegionBooleans.Apply(segs, 1, RegionBooleans.Op.Union, 1e-7);
    }

    /// <summary>Whether the line's stretch inside the region lies within the knife's extent (so the knife cuts it through).</summary>
    static bool Crosses(RegionBooleans.Region r, Line l)
    {
        var ts = new List<double>();
        foreach (var ring in new[] { r.Outer }.Concat(r.Holes))
            for (var i = 0; i < ring.Pts.Count; i++)
            {
                var (a, b) = (ring.Pts[i], ring.Pts[(i + 1) % ring.Pts.Count]);
                var e = b - a;
                var den = Vec2.Cross(l.D, e);
                if (Math.Abs(den) < 1e-12) continue;
                var t = Vec2.Cross(a - l.P, e) / den;
                var s = Vec2.Cross(a - l.P, l.D) / den;
                if (s >= -1e-9 && s <= 1 + 1e-9) ts.Add(t);
            }
        if (ts.Count < 2) return false;
        var (lo, hi) = (ts.Min(), ts.Max());
        if (hi - lo < 1e-6) return false;
        return lo >= l.T0 - 1e-6 && hi <= l.T1 + 1e-6;
    }

    /// <summary>The part of a region on one side of a line (side +1: its left), as regions.</summary>
    static List<RegionBooleans.Region> Clip(RegionBooleans.Region r, Line l, int side)
    {
        var n = new Vec2(-l.D.Y, l.D.X) * side;
        var c = l.P;
        var quad = new[] { c - l.D * Big, c + l.D * Big, c + l.D * Big + n * Big, c - l.D * Big + n * Big };
        if (side < 0) Array.Reverse(quad);
        var segs = new List<RegionBooleans.Seg>();
        foreach (var ring in new[] { r.Outer }.Concat(r.Holes))
            for (var i = 0; i < ring.Pts.Count; i++) segs.Add(new(ring.Pts[i], ring.Pts[(i + 1) % ring.Pts.Count], 0, 0));
        for (var i = 0; i < 4; i++) segs.Add(new(quad[i], quad[(i + 1) % 4], 0, 1));
        return [.. RegionBooleans.Apply(segs, 2, RegionBooleans.Op.Intersect, 1e-7).Where(x => Math.Abs(Polygon2.SignedArea(x.Outer.Pts)) > 1e-6)];
    }

    /// <summary>A point inside a region: its outline's centroid when inside, else the middle of the widest horizontal chord through its middle height.</summary>
    public static Vec2 Inside(List<List<Vec2>> loops)
    {
        var outer = loops[0];
        var arr = loops.Select(l => l.ToArray()).ToList();
        var cx = outer.Average(p => p.X);
        var cy = outer.Average(p => p.Y);
        if (Polygon2.Inside(arr, new Vec2(cx, cy))) return new Vec2(cx, cy);
        var (y0, y1) = (outer.Min(p => p.Y), outer.Max(p => p.Y));
        for (var f = 0.5; f > 0.01; f /= 2)
            foreach (var y in new[] { y0 + (y1 - y0) * f, y1 - (y1 - y0) * f })
            {
                var xs = new List<double>();
                foreach (var l in loops)
                    for (var i = 0; i < l.Count; i++)
                    {
                        var (a, b) = (l[i], l[(i + 1) % l.Count]);
                        if ((a.Y <= y) != (b.Y <= y)) xs.Add(a.X + (y - a.Y) / (b.Y - a.Y) * (b.X - a.X));
                    }
                xs.Sort();
                var best = (W: 0.0, X: 0.0);
                for (var i = 0; i + 1 < xs.Count; i += 2) if (xs[i + 1] - xs[i] > best.W) best = (xs[i + 1] - xs[i], (xs[i] + xs[i + 1]) / 2);
                if (best.W > 1e-6) return new Vec2(best.X, y);
            }
        return outer[0];
    }

    /// <summary>
    /// The walls a cut storey's cells make: the footprint's sides (shell), and the stretches two cells of different spaces share
    /// (on a grid axis structural, else a partition). Each with a key that names what it lies between, so it keeps its id.
    /// </summary>
    public static List<(string Key, Vec2 A, Vec2 B, string Role)> Walls(IReadOnlyList<FootRing> rings, IReadOnlyList<ShellCell> cells,
        Func<ShellCell, string> spaceOf, IReadOnlyList<ShellKnife> knives)
    {
        var o = new List<(string, Vec2, Vec2, string)>();
        for (var ri = 0; ri < rings.Count; ri++)
        {
            var p = rings[ri].Points;
            for (var j = 0; j < p.Count; j++) o.Add(($"side|{ShellModel.SegmentId(ri, j)}", p[j], p[(j + 1) % p.Count], "shell"));
        }
        var axes = knives.Where(k => k.Auto).ToList();
        for (var i = 0; i < cells.Count; i++)
            for (var j = i + 1; j < cells.Count; j++)
            {
                var (si, sj) = (spaceOf(cells[i]), spaceOf(cells[j]));
                if (si == sj) continue;
                foreach (var (a, b) in Shared(cells[i].Rings![0], cells[j].Rings![0]))
                {
                    var d = (b - a).Normalized();
                    var onAxis = axes.Any(k => k.Dir == 'x' ? Math.Abs(a.X - k.At) < 1e-6 && Math.Abs(b.X - k.At) < 1e-6 : Math.Abs(a.Y - k.At) < 1e-6 && Math.Abs(b.Y - k.At) < 1e-6);
                    var pair = string.CompareOrdinal(si, sj) < 0 ? $"{si}|{sj}" : $"{sj}|{si}";
                    o.Add(($"{pair}|{cells[i].Id}|{cells[j].Id}", a, b, onAxis ? "structural" : "partition"));
                }
            }
        return o;
    }

    /// <summary>The stretches two outlines share (collinear sides that overlap), each once.</summary>
    static IEnumerable<(Vec2 A, Vec2 B)> Shared(List<Vec2> p, List<Vec2> q)
    {
        for (var i = 0; i < p.Count; i++)
        {
            var (a, b) = (p[i], p[(i + 1) % p.Count]);
            var d = (b - a).Normalized();
            var len = (b - a).Length;
            for (var j = 0; j < q.Count; j++)
            {
                var (c, e) = (q[j], q[(j + 1) % q.Count]);
                if (Math.Abs(Vec2.Cross(d, c - a)) > 1e-5 || Math.Abs(Vec2.Cross(d, e - a)) > 1e-5) continue;
                var (t0, t1) = (Vec2.Dot(c - a, d), Vec2.Dot(e - a, d));
                var (lo, hi) = (Math.Max(0, Math.Min(t0, t1)), Math.Min(len, Math.Max(t0, t1)));
                if (hi - lo > 1e-4) yield return (a + d * lo, a + d * hi);
            }
        }
    }
}
