using Lapin.Geometry;
using Op = Lapin.Geometry.RegionBooleans.Op;

namespace Lapin.Drafting.Cad;

/// <summary>
/// Add, Subtract, Intersect and Merge for drafted shapes (in-app report #234, decision 1194): closed polylines and rectangles (their
/// arc sides too), circles, whole ellipses and splines, an open one closed by a straight line back to its start as its fill is
/// (decision 1124), whether they have a fill or not. Their outlines go into <see cref="RegionBooleans"/> as chords by the one rule
/// (<see cref="Chords"/>), each chord tagged with the side, arc or curve it lies on; what comes back is rebuilt as drafted shapes:
/// <list type="bullet">
/// <item>the chords of one arc (a polyline's arc side or a circle) become one arc side again, its ends where the true curves meet;</item>
/// <item>the pieces of one straight side one side, and sides in line one;</item>
/// <item>an ellipse's or a spline's piece stays its chords (no arc fits it);</item>
/// <item>an outline that is a shape untouched is that shape (a circle stays a circle);</item>
/// <item>a hole is joined to its outline by a cut whose two sides are hidden (decision 1124), so the result is one polyline that
/// shows the hole and whose fill leaves it out.</item>
/// </list>
/// Merge also takes lines, arcs and open shapes as they are (not closed): the outline round every area they close together.
/// </summary>
public static class DraftBooleans
{
    enum Kind { Straight, Arc, Curve, Cut }

    /// <summary>What a chord lies on: a straight side (its ends), an arc (its centre and radius), a curve, or a hole's cut.</summary>
    sealed record Source(int Operand, Kind Kind, Vec2 A, Vec2 B, Vec2 C, double R);

    /// <summary>A shape made: the shape, the sides it hides (a hole's cut), and which shape it is when it is one of them untouched.</summary>
    public sealed record Piece(Shape Shape, IReadOnlyList<int> Hidden, int? Untouched);

    const double Tol = 1e-7;

    /// <summary>Whether a shape takes part: an outline that closes (or closes by its fill's line); for Merge, lines and arcs too.</summary>
    public static bool Takes(Shape s, Op op) => s switch
    {
        Polyline p => p.Pts.Count >= 3 || p.HasArcs && p.Pts.Count >= 2 || op == Op.Merge && p.Pts.Count >= 2,
        Circle c => c.R > 1e-9,
        Ellipse e => e.Whole || op == Op.Merge,
        Spline sp => sp.Pts.Count >= 3 || op == Op.Merge,
        Line or Arc => op == Op.Merge,
        _ => false,
    };

    public static List<Piece> Apply(IReadOnlyList<Shape> shapes, Op op)
    {
        var sources = new List<Source>();
        var segs = new List<RegionBooleans.Seg>();
        var counts = new int[shapes.Count];
        var merge = op == Op.Merge;
        int Tag(Source s) { sources.Add(s); return sources.Count - 1; }
        void Run(IReadOnlyList<Vec2> pts, int tag, int k)
        {
            for (var i = 0; i + 1 < pts.Count; i++)
                if ((pts[i + 1] - pts[i]).Length > Tol) { segs.Add(new(pts[i], pts[i + 1], tag, k)); counts[k]++; }
        }
        void Straight(Vec2 a, Vec2 b, int k) => Run([a, b], Tag(new(k, Kind.Straight, a, b, default, 0)), k);

        for (var k = 0; k < shapes.Count; k++)
        {
            switch (shapes[k])
            {
                case Line l: Straight(l.A, l.B, k); break;
                case Polyline p:
                    for (var i = 0; i < p.SideCount; i++)
                    {
                        var (a, b) = p.Side(i);
                        var bulge = p.BulgeOf(i);
                        if (Math.Abs(bulge) > Bulge.Straight && (b - a).Length > 1e-12)
                        {
                            var (c, r, _, _) = Bulge.Arc(a, b, bulge);
                            Run(Bulge.Points(a, b, bulge), Tag(new(k, Kind.Arc, a, b, c, r)), k);
                        }
                        else Straight(a, b, k);
                    }
                    // An open one closes as its fill does: straight back to its start.
                    if (!p.Closed && !merge) Straight(p.Pts[^1], p.Pts[0], k);
                    break;
                case Circle c: Run(Geo.Polylines(c)[0], Tag(new(k, Kind.Arc, default, default, c.C, c.R)), k); break;
                case Arc a: Run(Geo.Polylines(a)[0], Tag(new(k, Kind.Arc, default, default, a.C, a.R)), k); break;
                case Ellipse e: Run(e.Points(), Tag(new(k, Kind.Curve, default, default, default, 0)), k); break;
                case Spline sp:
                    var pts = sp.Points();
                    Run(pts, Tag(new(k, Kind.Curve, default, default, default, 0)), k);
                    if (!sp.Closed && !merge) Straight(pts[^1], pts[0], k);
                    break;
            }
        }

        var regions = RegionBooleans.Apply(segs, shapes.Count, op, Tol);
        var o = new List<Piece>();
        foreach (var region in regions)
        {
            // A shape untouched (all its chords, nothing else, no hole) is itself.
            var owner = region.Outer.Tags[0] >= 0 ? sources[region.Outer.Tags[0]].Operand : -1;
            if (owner >= 0 && region.Holes.Count == 0 && region.Outer.Tags.All(t => t >= 0 && sources[t].Operand == owner) && region.Outer.Pts.Count == counts[owner]
                && shapes[owner] is not (Line or Arc) && !(merge && IsOpen(shapes[owner])))
            {
                o.Add(new Piece(shapes[owner], [], owner));
                continue;
            }
            if (Rebuild(region, sources) is { } piece) o.Add(piece);
        }
        return o;
    }

    static bool IsOpen(Shape s) => s is Polyline { Closed: false } or Spline { Closed: false } or Ellipse { Whole: false };

    /// <summary>A region as one polyline: its holes joined to it by hidden cuts, its arcs whole again.</summary>
    static Piece? Rebuild(RegionBooleans.Region region, List<Source> sources)
    {
        var pts = region.Outer.Pts.ToList();
        var tags = region.Outer.Tags.ToList();
        var cut = sources.Count;
        sources.Add(new Source(-1, Kind.Cut, default, default, default, 0));

        // Each hole, rightmost first, joined to the outline by a cut from its rightmost corner straight to the right (as earcut does).
        foreach (var hole in region.Holes.OrderByDescending(h => h.Pts.Max(p => p.X)))
        {
            var vi = Enumerable.Range(0, hole.Pts.Count).MaxBy(i => hole.Pts[i].X);
            var v = hole.Pts[vi];
            var (best, edge) = (double.PositiveInfinity, -1);
            for (var i = 0; i < pts.Count; i++)
            {
                var (a, b) = (pts[i], pts[(i + 1) % pts.Count]);
                if ((a.Y > v.Y) == (b.Y > v.Y)) continue;
                var x = a.X + (v.Y - a.Y) * (b.X - a.X) / (b.Y - a.Y);
                if (x >= v.X - 1e-12 && x < best) (best, edge) = (x, i);
            }
            if (edge < 0) continue;
            var h = new Vec2(best, v.Y);
            int hi;
            var (ea, eb) = (pts[edge], pts[(edge + 1) % pts.Count]);
            if ((h - ea).Length < 1e-9) hi = edge;
            else if ((h - eb).Length < 1e-9) hi = (edge + 1) % pts.Count;
            else { pts.Insert(edge + 1, h); tags.Insert(edge + 1, tags[edge]); hi = edge + 1; }
            h = pts[hi];
            var n = hole.Pts.Count;
            var loopPts = new List<Vec2>();
            var loopTags = new List<int> { cut };
            for (var k = 0; k < n; k++) { loopPts.Add(hole.Pts[(vi + k) % n]); loopTags.Add(hole.Tags[(vi + k) % n]); }
            loopPts.Add(v);
            loopPts.Add(h);
            loopTags.Add(cut);
            // Sides: h→v cut, the hole's n sides, v→h cut; then h's old side on.
            var newPts = pts.Take(hi + 1).Concat(loopPts).Concat(pts.Skip(hi + 1)).ToList();
            var newTags = tags.Take(hi).Concat(loopTags).Concat(tags.Skip(hi)).ToList();
            (pts, tags) = (newPts, newTags);
        }

        var m = pts.Count;
        if (m < 2) return null;
        // One arc all round: the circle itself.
        if (tags.All(t => t == tags[0]) && sources[tags[0]] is { Kind: Kind.Arc } whole)
            return new Piece(new Circle(whole.C, whole.R), [], null);

        // The sides: a run of chords of one arc is one side; any other chord a side of its own. Start where a side starts.
        var start = Enumerable.Range(0, m).FirstOrDefault(i => tags[(i - 1 + m) % m] != tags[i] || sources[tags[i]].Kind != Kind.Arc);
        var sides = new List<(Vec2 From, int Tag, double Sweep)>();
        for (var k = 0; k < m;)
        {
            var i = (start + k) % m;
            var src = sources[tags[i]];
            if (src.Kind != Kind.Arc) { sides.Add((pts[i], tags[i], 0)); k++; continue; }
            // An arc turning more than three quarters of a circle is cut at a chord's corner (a side back to where it started would have no chord).
            var sweep = 0.0;
            var j = k;
            while (j < m && tags[(start + j) % m] == tags[i])
            {
                var (p, q) = (pts[(start + j) % m], pts[(start + j + 1) % m]);
                var step = Math.Atan2(Vec2.Cross(p - src.C, q - src.C), Vec2.Dot(p - src.C, q - src.C));
                if (j > k && Math.Abs(sweep + step) > 1.5 * Math.PI) break;
                sweep += step;
                j++;
            }
            sides.Add((pts[i], tags[i], sweep));
            k = j;
        }

        // Corners where an arc meets something: where the true curves meet, near the chords' corner.
        var n2 = sides.Count;
        var corners = new List<Vec2>(n2);
        for (var k = 0; k < n2; k++) corners.Add(Snap(sides[k].From, sources[sides[(k - 1 + n2) % n2].Tag], sources[sides[k].Tag]));

        // Straight sides in line, of other shapes, are one side.
        var keep = Enumerable.Range(0, n2).Select(k =>
        {
            var (sa, sb) = (sources[sides[(k - 1 + n2) % n2].Tag], sources[sides[k].Tag]);
            if (sa.Kind != Kind.Straight || sb.Kind != Kind.Straight || n2 <= 3) return true;
            var (a, p, b) = (corners[(k - 1 + n2) % n2], corners[k], corners[(k + 1) % n2]);
            var ab = b - a;
            return ab.Length < 1e-12 || Math.Abs(Vec2.Cross(ab, p - a)) / ab.Length > 1e-9 || Vec2.Dot(p - a, ab) <= 0 || Vec2.Dot(b - p, ab) <= 0;
        }).ToList();

        var outPts = new List<Vec2>();
        var bulges = new List<double>();
        var hidden = new List<int>();
        for (var k = 0; k < n2; k++)
        {
            if (!keep[k]) continue;
            var src = sources[sides[k].Tag];
            var next = Enumerable.Range(1, n2).Select(d => (k + d) % n2).First(x => keep[x]);
            var (a, b) = (corners[k], corners[next]);
            var bulge = 0.0;
            if (src.Kind == Kind.Arc)
            {
                // The arc's true angle, the turn nearest what its chords turned.
                var d = Math.Atan2(b.Y - src.C.Y, b.X - src.C.X) - Math.Atan2(a.Y - src.C.Y, a.X - src.C.X);
                d += 2 * Math.PI * Math.Round((sides[k].Sweep - d) / (2 * Math.PI));
                bulge = Bulge.Of(d);
            }
            if (src.Kind == Kind.Cut) hidden.Add(outPts.Count);
            outPts.Add(a);
            bulges.Add(bulge);
        }
        if (outPts.Count < 2 || outPts.Count == 2 && bulges.All(b => Math.Abs(b) <= Bulge.Straight)) return null;
        return new Piece(new Polyline(outPts, true, bulges), hidden, null);
    }

    /// <summary>A corner moved onto the true curves either side of it (an arc and a line, two arcs), or onto the one arc; as it was when none is near.</summary>
    static Vec2 Snap(Vec2 p, Source a, Source b)
    {
        const double near = 0.01;
        static Vec2 Onto(Vec2 p, Source s) => (p - s.C).Length < 1e-12 ? p : s.C + (p - s.C).Normalized() * s.R;
        var (arcA, arcB) = (a.Kind == Kind.Arc, b.Kind == Kind.Arc);
        if (!arcA && !arcB) return p;
        if (arcA && arcB)
        {
            if ((a.C - b.C).Length < 1e-9 && Math.Abs(a.R - b.R) < 1e-9) return Onto(p, a);
            return Nearest(p, CircleCircle(a.C, a.R, b.C, b.R), near) ?? Onto(p, a);
        }
        var (arc, other) = arcA ? (a, b) : (b, a);
        if (other.Kind == Kind.Straight) return Nearest(p, LineCircle(other.A, other.B, arc.C, arc.R), near) ?? Onto(p, arc);
        return Onto(p, arc);
    }

    static Vec2? Nearest(Vec2 p, List<Vec2> cands, double within) =>
        cands.Where(c => (c - p).Length <= within).OrderBy(c => (c - p).Length).Select(c => (Vec2?)c).FirstOrDefault();

    static List<Vec2> CircleCircle(Vec2 c1, double r1, Vec2 c2, double r2)
    {
        var d = (c2 - c1).Length;
        if (d < 1e-12) return [];
        var a = (r1 * r1 - r2 * r2 + d * d) / (2 * d);
        var h2 = r1 * r1 - a * a;
        if (h2 < -1e-6) return [];
        var h = Math.Sqrt(Math.Max(0, h2));
        var u = (c2 - c1) * (1 / d);
        var m = c1 + u * a;
        return [m + u.Perp * h, m - u.Perp * h];
    }

    static List<Vec2> LineCircle(Vec2 a, Vec2 b, Vec2 c, double r)
    {
        var d = b - a;
        var len = d.Length;
        if (len < 1e-12) return [];
        var u = d * (1 / len);
        var t0 = Vec2.Dot(c - a, u);
        var foot = a + u * t0;
        var h2 = r * r - (foot - c).Length * (foot - c).Length;
        if (h2 < -1e-6) return [];
        var h = Math.Sqrt(Math.Max(0, h2));
        return [foot + u * h, foot - u * h];
    }
}
