using Lapin.Geometry;

namespace Lapin.Drafting.Cad;

/// <summary>The drafting edits (ported from the old Lapin's offset, trim, extend and fillet, same behaviour).</summary>
public static class Ops
{
    // ------------------------------------------------------------ offset

    /// <summary>A shape offset by <paramref name="d"/> toward <paramref name="side"/>; null when it would collapse.</summary>
    public static Shape? Offset(Shape s, double d, Vec2 side)
    {
        switch (s)
        {
            // An ellipse's offset is no ellipse: a polyline within the one rule's tolerance of the true curve at that distance.
            case Ellipse e: return OffsetEllipse(e, d, side);
            case Spline e: return OffsetSpline(e, d, side);
            case Line l:
            {
                var n = Geo.Norm(l.B - l.A).Perp;
                var sign = Vec2.Cross(l.B - l.A, side - l.A) >= 0 ? 1 : -1;
                return new Line(l.A + n * (d * sign), l.B + n * (d * sign));
            }
            case Circle c:
            {
                var r = (side - c.C).Length > c.R ? c.R + d : c.R - d;
                return r > 1e-9 ? new Circle(c.C, r) : null;
            }
            case Arc a:
            {
                var r = (side - a.C).Length > a.R ? a.R + d : a.R - d;
                return r > 1e-9 ? a with { R = r } : null;
            }
            // A polyline with arc sides: each side offset (a line moved square to itself, an arc about its own centre) and the
            // corners met again (forum topic 344, decision 998); the side is found against the true sides, the inside of the curved outline.
            case Polyline { HasArcs: true } bp:
            {
                double sign;
                if (bp.Closed)
                {
                    var ring = bp.Flat().Pts;
                    sign = Polygon2.Contains(ring, side) == Polygon2.SignedArea(ring) > 0 ? 1 : -1;
                }
                else
                {
                    var i = Enumerable.Range(0, bp.SideCount).MinBy(k => Geo.NearestOnPrim(Geo.SidePrim(bp, k), side).Dist);
                    sign = SideOf(bp, i, side);
                }
                return OffsetBent(bp, d * sign);
            }
            case Polyline p:
            {
                var pts = Polyline2.Dedupe(p.Pts, p.Closed, 1e-9);
                if (pts.Count < 2) return null;
                double sign;
                if (p.Closed)
                {
                    var inside = Polygon2.Contains(pts, side);
                    var ccw = Polygon2.SignedArea(pts) > 0;
                    // The interior lies left of a counter-clockwise loop.
                    sign = inside == ccw ? 1 : -1;
                }
                else
                {
                    var segs = Enumerable.Range(0, pts.Count - 1).Select(i => (pts[i], pts[i + 1])).ToList();
                    var (a, b) = segs.MinBy(x => Geo.NearestOnSegment(side, x.Item1, x.Item2).Dist);
                    sign = Vec2.Cross(b - a, side - a) >= 0 ? 1 : -1;
                }
                var off = Polyline2.Offset(pts, d * sign, p.Closed);
                return off.All(q => double.IsFinite(q.X) && double.IsFinite(q.Y)) ? new Polyline(off, p.Closed) : null;
            }
        }
        return null;
    }

    /// <summary>
    /// An ellipse (or an elliptical arc) offset by <paramref name="d"/> toward <paramref name="side"/> (inside or outside it): the curve
    /// at that distance is no ellipse, so it is laid as a polyline whose chords stray no more than <see cref="Chords.Tolerance"/> from
    /// it (each halved until its middle lies that close), closed for a whole ellipse. Null inwards by as much as its tightest
    /// radius of curvature (b²/a) or more: the curve would fold on itself.
    /// </summary>
    public static Polyline? OffsetEllipse(Ellipse e, double d, Vec2 side)
    {
        var (a, b) = (e.A, Math.Abs(e.B));
        if (!(a > 1e-12) || !(b > 1e-12)) return null;
        var (u, v) = Geo.EllipseFrame(e, side);
        var inward = u * u + v * v < 1;
        if (inward && d >= Math.Min(a, b) * Math.Min(a, b) / Math.Max(a, b) - 1e-9) return null;
        var orient = Math.Sign(Vec2.Cross(e.M, e.N));
        var dist = inward ? -d : d;
        Vec2 At(double t)
        {
            var tg = e.M * -Math.Sin(t) + e.N * Math.Cos(t);
            return e.At(t) + Geo.Norm(new Vec2(tg.Y, -tg.X)) * (orient * dist);
        }
        var (t0, sweep) = (e.Whole ? 0 : e.Start, e.Sweep);
        var n = Chords.Ellipse(a + Math.Max(0, dist), b + Math.Max(0, dist), sweep, e.Whole ? 8 : 2);
        var pts = new List<Vec2> { At(t0) };
        void Lay(double ta, double tb, Vec2 pa, Vec2 pb, int depth)
        {
            var tm = (ta + tb) / 2;
            var pm = At(tm);
            if (depth < 20 && Geo.NearestOnSegment(pm, pa, pb).Dist > Chords.Tolerance * 0.9)
            {
                Lay(ta, tm, pa, pm, depth + 1);
                Lay(tm, tb, pm, pb, depth + 1);
                return;
            }
            pts.Add(pb);
        }
        for (var k = 0; k < n; k++)
        {
            var (ta, tb) = (t0 + sweep * k / n, t0 + sweep * (k + 1) / n);
            Lay(ta, tb, pts[^1], At(tb), 0);
        }
        if (e.Whole) pts.RemoveAt(pts.Count - 1);
        return pts.All(q => double.IsFinite(q.X) && double.IsFinite(q.Y)) ? new Polyline(pts, e.Whole) : null;
    }

    /// <summary>+1 when <paramref name="p"/> lies left of side i as it runs (inside its arc when it bends anticlockwise), −1 right.</summary>
    static double SideOf(Polyline pl, int i, Vec2 p)
    {
        var (a, b) = pl.Side(i);
        var bulge = pl.BulgeOf(i);
        if (Math.Abs(bulge) <= Bulge.Straight) return Vec2.Cross(b - a, p - a) >= 0 ? 1 : -1;
        var (c, r, _, sweep) = Bulge.Arc(a, b, bulge);
        var inside = (p - c).Length < r;
        // An anticlockwise arc has its centre on its left.
        return inside == sweep > 0 ? 1 : -1;
    }

    /// <summary>
    /// A polyline with arc sides offset to its left by <paramref name="d"/> (right when negative): a straight side moved square to
    /// itself, a bent one about its centre (its radius less on its inside, more outside; null when an arc would shrink to nothing).
    /// Where two offset sides no longer meet (a corner), they are met again where their lines or circles cross nearest the corner;
    /// where they never cross, a straight piece closes the gap. An open polyline's ends move square to their sides.
    /// </summary>
    public static Polyline? OffsetBent(Polyline p, double d)
    {
        var n = p.Pts.Count;
        var sides = p.SideCount;
        // Each side as offset: its ends, and its circle (null: straight).
        var segs = new List<(Vec2 A, Vec2 B, Vec2? C, double R, double Sweep, Vec2 Corner)>();
        for (var i = 0; i < sides; i++)
        {
            var (a, b) = p.Side(i);
            if ((b - a).Length < 1e-12) continue;
            var bulge = p.BulgeOf(i);
            if (Math.Abs(bulge) <= Bulge.Straight)
            {
                var left = Geo.Norm(b - a).Perp * d;
                segs.Add((a + left, b + left, null, 0, 0, a));
                continue;
            }
            var (c, r, _, sweep) = Bulge.Arc(a, b, bulge);
            var r2 = sweep > 0 ? r - d : r + d;
            if (!(r2 > 1e-9)) return null;
            segs.Add((c + (a - c) * (r2 / r), c + (b - c) * (r2 / r), c, r2, sweep, a));
        }
        if (segs.Count == 0) return null;
        // Where side j's figure (its line or circle) meets side k's, nearest the corner they shared.
        Vec2? Meet(int j, int k, Vec2 corner)
        {
            var (x, y) = (segs[j], segs[k]);
            var hits = new List<Vec2>();
            if (x.C == null && y.C == null)
            {
                if (Polyline2.LineIntersection(x.A, x.B - x.A, y.A, y.B - y.A) is { } q) hits.Add(q);
            }
            else
            {
                var px = x.C is { } xc ? (Prim)new ArcP(xc, x.R, 0, 0, true) : new SegP(x.A - (x.B - x.A) * 1e4, x.B + (x.B - x.A) * 1e4);
                var py = y.C is { } yc ? (Prim)new ArcP(yc, y.R, 0, 0, true) : new SegP(y.A - (y.B - y.A) * 1e4, y.B + (y.B - y.A) * 1e4);
                hits.AddRange(Geo.Intersect(px, py));
            }
            return hits.Count == 0 ? null : hits.MinBy(q => (q - corner).Length);
        }
        var pts = new List<Vec2>();
        var bulges = new List<double>();
        var m = segs.Count;
        // The start of each side and its end, as the corners move them.
        var starts = segs.Select(x => x.A).ToArray();
        var ends = segs.Select(x => x.B).ToArray();
        var bridge = new bool[m]; // a straight piece after side j, to the next
        for (var j = 0; j < m; j++)
        {
            if (!p.Closed && j == m - 1) break;
            var k = (j + 1) % m;
            if ((ends[j] - starts[k]).Length < 1e-9) continue;
            var corner = segs[k].Corner;
            if (Meet(j, k, corner) is { } q && (q - corner).Length <= Math.Max(Math.Abs(d) * 50, 1e-6)) { ends[j] = q; starts[k] = q; }
            else bridge[j] = true;
        }
        for (var j = 0; j < m; j++)
        {
            var x = segs[j];
            pts.Add(starts[j]);
            if (x.C is { } c)
            {
                // The arc kept turning the same way, from its new start to its new end.
                var (a0, a1) = (Math.Atan2(starts[j].Y - c.Y, starts[j].X - c.X), Math.Atan2(ends[j].Y - c.Y, ends[j].X - c.X));
                var sweep = x.Sweep > 0 ? Geo.NormAngle(a1 - a0) : -Geo.NormAngle(a0 - a1);
                if (Math.Abs(sweep) < 1e-12) sweep = x.Sweep;
                bulges.Add(Bulge.Of(sweep));
            }
            else bulges.Add(0);
            if (bridge[j] || (!p.Closed && j == m - 1)) { pts.Add(ends[j]); bulges.Add(0); }
        }
        // Closed: the bridge after the last side is its closing side; the last point added for it is not needed when it is back on the first.
        if (p.Closed && pts.Count > 1 && (pts[^1] - pts[0]).Length < 1e-9) { pts.RemoveAt(pts.Count - 1); bulges.RemoveAt(bulges.Count - 1); }
        if (pts.Any(q => !double.IsFinite(q.X) || !double.IsFinite(q.Y))) return null;
        return new Polyline(pts, p.Closed, bulges);
    }

    /// <summary>
    /// The distance an offset through <paramref name="p"/> takes (OFFSET Through): square to a line (as if it ran on),
    /// across the ring of a circle or an arc, to the nearest segment of a polyline.
    /// </summary>
    public static double ThroughDistance(Shape s, Vec2 p) => s switch
    {
        Line l => Math.Abs(Vec2.Cross(Geo.Norm(l.B - l.A), p - l.A)),
        Circle c => Math.Abs((p - c.C).Length - c.R),
        Arc a => Math.Abs((p - a.C).Length - a.R),
        _ => Geo.Nearest(s, p).Dist,
    };

    /// <summary>A spline beside another: through points at that distance from it, four a span; null where it would fold (the curve bends tighter than the distance).</summary>
    public static Spline? OffsetSpline(Spline e, double d, Vec2 side)
    {
        var walk = e.Curve.Walk();
        var near = Enumerable.Range(0, walk.Count - 1).MinBy(i => Geo.NearestOnSegment(side, walk[i].P, walk[i + 1].P).Dist);
        var sign = Vec2.Cross(walk[near + 1].P - walk[near].P, side - walk[near].P) >= 0 ? 1 : -1;
        var n = e.Curve.Spans * 4;
        var ts = Enumerable.Range(0, e.Closed ? n : n + 1).Select(k => k / 4.0).ToList();
        Vec2 Way(double t) => Geo.Norm(e.Curve.Tangent(e.Closed ? t : Math.Min(t, e.Curve.Spans - 1e-9)));
        Vec2 P(double t) => e.Curve.Point(t) + Way(t).Perp * (d * sign);
        for (var i = 0; i + 1 < walk.Count; i++)
            if (Vec2.Dot(P(walk[i + 1].T) - P(walk[i].T), walk[i + 1].P - walk[i].P) <= 0) return null;
        return new Spline([.. ts.Select(P)], e.Closed);
    }

    /// <summary>Where along a spline a point on it lies.</summary>
    static double SplineParam(Spline e, Vec2 q)
    {
        var walk = e.Curve.Walk();
        var i = Enumerable.Range(0, walk.Count - 1).MinBy(k => Geo.NearestOnSegment(q, walk[k].P, walk[k + 1].P).Dist);
        var t = Math.Clamp(T(walk[i].P, walk[i + 1].P, q), 0, 1);
        return walk[i].T + (walk[i + 1].T - walk[i].T) * t;
    }

    // ------------------------------------------------------------ trim

    /// <summary>
    /// The shape cut where the others cross it, without the piece the pick lies
    /// on: the pieces left (a loop needs two cuts), or null when nothing crosses.
    /// </summary>
    public static List<Shape>? Trim(Shape target, IEnumerable<Shape> cutters, Vec2 pick)
    {
        var others = cutters.Where(c => !ReferenceEquals(c, target) && !c.Equals(target)).ToList();
        switch (target)
        {
            case Line l:
            {
                var ts = Params(others, target, p => T(l.A, l.B, p)).Where(t => t > 1e-9 && t < 1 - 1e-9).ToList();
                if (ts.Count == 0) return null;
                var pieces = Pieces(ts, 0, 1, T(l.A, l.B, Geo.NearestOnSegment(pick, l.A, l.B).Point));
                return pieces.Select(x => (Shape)new Line(l.A + (l.B - l.A) * x.From, l.A + (l.B - l.A) * x.To)).ToList();
            }
            // A polyline's parameter runs over its sides (an arc side by its turn), so a piece of an arc side stays an arc (forum topic 344).
            case Polyline p when !p.Closed:
            {
                var sides = p.SideCount;
                var ts = Params(others, target, q => PathParam(p, q)).Where(t => t > 1e-9 && t < sides - 1e-9).ToList();
                if (ts.Count == 0) return null;
                var pieces = Pieces(ts, 0, sides, PathParam(p, pick));
                return pieces.Select(x => (Shape)SubPath(p, x.From, x.To)).ToList();
            }
            case Polyline p:
            {
                var n = p.Pts.Count;
                var ts = Params(others, target, q => PathParam(p, q)).Select(t => t >= n - 1e-9 ? 0 : t).Distinct(new Near()).OrderBy(t => t).ToList();
                if (ts.Count < 2) return null;
                return CyclicPieces(ts, n, PathParam(p, pick)).Select(x => (Shape)SubPath(p, x.From, x.To)).ToList();
            }
            case Circle c:
            {
                var ts = Params(others, target, q => Geo.NormAngle(Math.Atan2(q.Y - c.C.Y, q.X - c.C.X))).Distinct(new Near()).OrderBy(t => t).ToList();
                if (ts.Count < 2) return null;
                var at = Geo.NormAngle(Math.Atan2(pick.Y - c.C.Y, pick.X - c.C.X));
                return CyclicPieces(ts, 2 * Math.PI, at).Select(x => (Shape)new Arc(c.C, c.R, Geo.NormAngle(x.From), Geo.NormAngle(x.To))).ToList();
            }
            case Arc a:
            {
                double Rel(Vec2 q) => Geo.NormAngle(Math.Atan2(q.Y - a.C.Y, q.X - a.C.X) - a.Start);
                var sweep = a.Sweep;
                var ts = Params(others, target, Rel).Where(t => t > 1e-9 && t < sweep - 1e-9).ToList();
                if (ts.Count == 0) return null;
                var pt = Rel(pick);
                if (pt > sweep) pt = pt - sweep < 2 * Math.PI - pt ? sweep : 0;
                return Pieces(ts, 0, sweep, pt).Select(x => (Shape)new Arc(a.C, a.R, Geo.NormAngle(a.Start + x.From), Geo.NormAngle(a.Start + x.To))).ToList();
            }
            // A spline's pieces are splines through its points and some between, the curve as it was.
            case Spline e:
            {
                var spans = e.Curve.Spans;
                var ts = Params(others, target, q => SplineParam(e, q)).ToList();
                if (!e.Closed)
                {
                    ts = ts.Where(t => t > 1e-6 && t < spans - 1e-6).ToList();
                    if (ts.Count == 0) return null;
                    return Pieces(ts, 0, spans, SplineParam(e, pick)).Select(x => (Shape)new Spline(e.Piece(x.From, x.To), false)).ToList();
                }
                ts = ts.Select(t => t >= spans - 1e-9 ? 0 : t).Distinct(new Near()).OrderBy(t => t).ToList();
                if (ts.Count < 2) return null;
                return CyclicPieces(ts, spans, SplineParam(e, pick)).Select(x => (Shape)new Spline(e.Piece(x.From, x.To), false)).ToList();
            }
            // An ellipse (audit S4), as a circle or an arc is, by its own parameter: the pieces elliptical arcs.
            case Ellipse e:
            {
                var edge = new Lapin.Platform.EllipseEdge(e.C, e.M, e.Ratio, true);
                double Abs(Vec2 q) => Geo.NormAngle(edge.Param(q));
                if (e.Whole)
                {
                    var ts = Params(others, target, Abs).Distinct(new Near()).OrderBy(t => t).ToList();
                    if (ts.Count < 2) return null;
                    return CyclicPieces(ts, 2 * Math.PI, Abs(pick)).Select(x => (Shape)(e with { Start = Geo.NormAngle(x.From), End = Geo.NormAngle(x.To) })).ToList();
                }
                double Rel(Vec2 q) => Geo.NormAngle(edge.Param(q) - e.Start);
                var sweep = e.Sweep;
                var cuts = Params(others, target, Rel).Where(t => t > 1e-9 && t < sweep - 1e-9).ToList();
                if (cuts.Count == 0) return null;
                var pt = Rel(pick);
                if (pt > sweep) pt = pt - sweep < 2 * Math.PI - pt ? sweep : 0;
                return Pieces(cuts, 0, sweep, pt).Select(x => (Shape)(e with { Start = Geo.NormAngle(e.Start + x.From), End = Geo.NormAngle(e.Start + x.To) })).ToList();
            }
        }
        return null;
    }

    sealed class Near : IEqualityComparer<double>
    {
        public bool Equals(double a, double b) => Math.Abs(a - b) < 1e-9;
        public int GetHashCode(double a) => 0;
    }

    static double T(Vec2 a, Vec2 b, Vec2 p) { var d = b - a; return Vec2.Dot(p - a, d) / Math.Max(Vec2.Dot(d, d), 1e-18); }

    static List<double> Params(List<Shape> others, Shape target, Func<Vec2, double> param) =>
        others.SelectMany(o => Geo.Intersect(target, o)).Select(param).Distinct(new Near()).OrderBy(t => t).ToList();

    /// <summary>
    /// Where a point lies along a polyline: the side's index plus how far along it, an arc side by the part of its turn (forum
    /// topic 344, decision 998), so a piece between two parameters is an arc of the same circle.
    /// </summary>
    static double PathParam(Polyline p, Vec2 q)
    {
        var best = (Dist: double.PositiveInfinity, S: 0.0);
        for (var i = 0; i < p.SideCount; i++)
        {
            var (at, dist) = Geo.NearestOnPrim(Geo.SidePrim(p, i), q);
            if (dist < best.Dist - 1e-12) best = (dist, i + SideFraction(p, i, at));
        }
        return best.S;
    }

    /// <summary>How far along side i a point on it lies, 0 to 1 (of its turn when it is an arc).</summary>
    static double SideFraction(Polyline p, int i, Vec2 q)
    {
        var (a, b) = p.Side(i);
        var bulge = p.BulgeOf(i);
        if (Math.Abs(bulge) <= Bulge.Straight || (b - a).Length < 1e-15) return Math.Clamp(T(a, b, q), 0, 1);
        var (c, _, from, sweep) = Bulge.Arc(a, b, bulge);
        var ang = Math.Atan2(q.Y - c.Y, q.X - c.X);
        var rel = sweep > 0 ? Geo.NormAngle(ang - from) : Geo.NormAngle(from - ang);
        var turn = Math.Abs(sweep);
        if (rel > turn) rel = rel - turn < 2 * Math.PI - rel ? turn : 0;
        return rel / turn;
    }

    /// <summary>The point at fraction t of side i (on its arc when it is bent; its ends exactly).</summary>
    static Vec2 SidePoint(Polyline p, int i, double t)
    {
        var (a, b) = p.Side(i);
        if (t <= 0) return a;
        if (t >= 1) return b;
        var bulge = p.BulgeOf(i);
        if (Math.Abs(bulge) <= Bulge.Straight || (b - a).Length < 1e-15) return a + (b - a) * t;
        var (c, r, from, sweep) = Bulge.Arc(a, b, bulge);
        var ang = from + sweep * t;
        return c + new Vec2(Math.Cos(ang), Math.Sin(ang)) * r;
    }

    /// <summary>
    /// The open polyline from parameter <paramref name="from"/> to <paramref name="to"/> (a closed one's may wrap past its count):
    /// its whole sides, and the parts of the sides it starts and ends in, an arc's part bent by its share of the turn.
    /// </summary>
    internal static Polyline SubPath(Polyline p, double from, double to)
    {
        var n = p.SideCount;
        var pts = new List<Vec2>();
        var bulges = new List<double>();
        var s = from;
        var first = true;
        while (s < to - 1e-9)
        {
            var k = (int)Math.Floor(s + 1e-9);
            var next = Math.Min(k + 1.0, to);
            var side = p.Closed ? k % n : Math.Min(k, n - 1);
            var (t0, t1) = (Math.Max(0, s - k), Math.Min(1, next - k));
            if (first) { pts.Add(SidePoint(p, side, t0)); first = false; }
            var bulge = p.BulgeOf(side);
            bulges.Add(Math.Abs(bulge) <= Bulge.Straight ? 0 : Bulge.Of(Bulge.Turn(bulge) * (t1 - t0)));
            pts.Add(SidePoint(p, side, t1));
            s = next;
        }
        if (pts.Count == 0) pts.Add(SidePoint(p, Math.Min((int)from, n - 1) % n, from - Math.Floor(from)));
        bulges.Add(0);
        return new Polyline(pts, false, bulges);
    }

    /// <summary>The intervals between cuts on [lo, hi], without the one holding <paramref name="pick"/>.</summary>
    static List<(double From, double To)> Pieces(List<double> cuts, double lo, double hi, double pick)
    {
        var bounds = new List<double> { lo };
        bounds.AddRange(cuts);
        bounds.Add(hi);
        var o = new List<(double, double)>();
        var removed = false;
        for (var i = 0; i + 1 < bounds.Count; i++)
        {
            var (a, b) = (bounds[i], bounds[i + 1]);
            if (!removed && pick >= a - 1e-12 && pick <= b + 1e-12) { removed = true; continue; }
            o.Add((a, b));
        }
        return o;
    }

    /// <summary>On a loop of length <paramref name="period"/>: the arcs between cuts, without the one holding the pick; each runs from a cut to the next (its end may pass the period).</summary>
    static List<(double From, double To)> CyclicPieces(List<double> cuts, double period, double pick)
    {
        var o = new List<(double, double)>();
        for (var i = 0; i < cuts.Count; i++)
        {
            var a = cuts[i];
            var b = i + 1 < cuts.Count ? cuts[i + 1] : cuts[0] + period;
            var p = pick < a ? pick + period : pick;
            if (p >= a - 1e-12 && p <= b + 1e-12) continue;
            o.Add((a, b));
        }
        // Start with the piece after the removed one, so a loop cut twice reads as one path.
        return o;
    }

    // ------------------------------------------------------------ extend

    /// <summary>The end nearer the pick carried on to the first boundary it meets; null when it meets none.</summary>
    public static Shape? Extend(Shape target, IEnumerable<Shape> boundaries, Vec2 pick)
    {
        var others = boundaries.Where(c => !ReferenceEquals(c, target) && !c.Equals(target)).ToList();
        Vec2? Hit(Vec2 from, Vec2 dir) => others.SelectMany(o => Geo.Ray(from, dir, o)).OrderBy(h => h.T).Select(h => (Vec2?)h.Point).FirstOrDefault();
        switch (target)
        {
            case Line l:
            {
                var atB = (pick - l.B).Length <= (pick - l.A).Length;
                if (atB) return Hit(l.B, l.B - l.A) is { } p ? new Line(l.A, p) : null;
                return Hit(l.A, l.A - l.B) is { } q ? new Line(q, l.B) : null;
            }
            case Polyline p when !p.Closed && p.Pts.Count >= 2:
            {
                var pts = p.Pts.ToList();
                var bulges = Enumerable.Range(0, pts.Count).Select(p.BulgeOf).ToList();
                var atEnd = (pick - pts[^1]).Length <= (pick - pts[0]).Length;
                var side = atEnd ? p.SideCount - 1 : 0;
                // An arc side carried on round its circle (forum topic 344): its free end, the way the side runs there.
                if (Math.Abs(bulges[side]) > Bulge.Straight)
                {
                    var (a, b) = p.Side(side);
                    var (c, r, from, sweep) = Bulge.Arc(a, b, bulges[side]);
                    var circle = new ArcP(c, r, 0, 0, true);
                    var dir = Math.Sign(sweep) * (atEnd ? 1 : -1);
                    var endAngle = atEnd ? from + sweep : from;
                    var room = 2 * Math.PI - Math.Abs(sweep);
                    var deltas = others.SelectMany(o => Geo.Prims(o)).SelectMany(pr => Geo.Intersect(circle, pr))
                        .Select(q => Geo.NormAngle(dir * (Math.Atan2(q.Y - c.Y, q.X - c.X) - endAngle))).Where(x => x > 1e-9 && x < room - 1e-9).ToList();
                    if (deltas.Count == 0) return null;
                    var d = deltas.Min();
                    var to = endAngle + dir * d;
                    var q = c + new Vec2(Math.Cos(to), Math.Sin(to)) * r;
                    if (atEnd) pts[^1] = q; else pts[0] = q;
                    bulges[side] = Bulge.Of(sweep + Math.Sign(sweep) * d);
                    return new Polyline(pts, false, bulges);
                }
                if (atEnd)
                {
                    if (Hit(pts[^1], pts[^1] - pts[^2]) is not { } h) return null;
                    pts[^1] = h;
                }
                else
                {
                    if (Hit(pts[0], pts[0] - pts[1]) is not { } h) return null;
                    pts[0] = h;
                }
                return new Polyline(pts, false, p.Bulges);
            }
            // An elliptical arc carried on round its ellipse, as an arc round its circle.
            case Ellipse e when !e.Whole:
            {
                var full = e with { Start = 0, End = 0 };
                var ts = others.SelectMany(o => Geo.Intersect(full, o)).Select(q => { var (u, v) = Geo.EllipseFrame(full, q); return Math.Atan2(v, u); }).ToList();
                var room = 2 * Math.PI - e.Sweep;
                if ((pick - e.At(e.End)).Length <= (pick - e.At(e.Start)).Length)
                {
                    var deltas = ts.Select(t => Geo.NormAngle(t - e.End)).Where(x => x > 1e-9 && x < room - 1e-9).ToList();
                    return deltas.Count == 0 ? null : e with { End = Geo.NormAngle(e.End + deltas.Min()) };
                }
                var back = ts.Select(t => Geo.NormAngle(e.Start - t)).Where(x => x > 1e-9 && x < room - 1e-9).ToList();
                return back.Count == 0 ? null : e with { Start = Geo.NormAngle(e.Start - back.Min()) };
            }
            case Arc a:
            {
                var circle = new ArcP(a.C, a.R, 0, 0, true);
                var angles = others.SelectMany(o => Geo.Prims(o)).SelectMany(pr => Geo.Intersect(circle, pr)).Select(q => Math.Atan2(q.Y - a.C.Y, q.X - a.C.X)).ToList();
                var room = 2 * Math.PI - a.Sweep;
                if ((pick - a.At(a.End)).Length <= (pick - a.At(a.Start)).Length)
                {
                    var deltas = angles.Select(t => Geo.NormAngle(t - a.End)).Where(x => x > 1e-9 && x < room - 1e-9).ToList();
                    return deltas.Count == 0 ? null : a with { End = Geo.NormAngle(a.End + deltas.Min()) };
                }
                var back = angles.Select(t => Geo.NormAngle(a.Start - t)).Where(x => x > 1e-9 && x < room - 1e-9).ToList();
                return back.Count == 0 ? null : a with { Start = Geo.NormAngle(a.Start - back.Min()) };
            }
        }
        return null;
    }

    // ------------------------------------------------------------ fillet and chamfer

    /// <summary>The corner of two lines: where they meet, and each one's direction from there toward its pick.</summary>
    static (Vec2 X, Vec2 U1, Vec2 U2)? Corner(Line l1, Vec2 p1, Line l2, Vec2 p2)
    {
        var (d1, d2) = (l1.B - l1.A, l2.B - l2.A);
        var den = Vec2.Cross(d1, d2);
        if (Math.Abs(den) < 1e-12 * Math.Max(d1.Length * d2.Length, 1e-18)) return null;
        var x = l1.A + d1 * (Vec2.Cross(l2.A - l1.A, d2) / den);
        var u1 = Geo.Norm(d1) * (Vec2.Dot(p1 - x, d1) >= 0 ? 1 : -1);
        var u2 = Geo.Norm(d2) * (Vec2.Dot(p2 - x, d2) >= 0 ? 1 : -1);
        return (x, u1, u2);
    }

    /// <summary>A line with the end nearer the corner (along <paramref name="u"/>) moved to <paramref name="to"/>.</summary>
    static Line EndAt(Line l, Vec2 x, Vec2 u, Vec2 to) =>
        Vec2.Dot(l.A - x, u) <= Vec2.Dot(l.B - x, u) ? new Line(to, l.B) : new Line(l.A, to);

    static double Reach(Line l, Vec2 x, Vec2 u) => Math.Max(Vec2.Dot(l.A - x, u), Vec2.Dot(l.B - x, u));

    /// <summary>Two lines filleted with radius r (0 makes a sharp corner): the lines trimmed to the arc and the arc; null when parallel or the radius does not fit.</summary>
    public static (Line First, Line Second, Arc? Arc)? Fillet(Line l1, Vec2 p1, Line l2, Vec2 p2, double r)
    {
        if (Corner(l1, p1, l2, p2) is not { } k) return null;
        var (x, u1, u2) = k;
        if (r <= 1e-12) return (EndAt(l1, x, u1, x), EndAt(l2, x, u2, x), null);
        var theta = Math.Acos(Math.Clamp(Vec2.Dot(u1, u2), -1, 1));
        if (theta < 1e-9 || Math.PI - theta < 1e-9) return null;
        var t = r / Math.Tan(theta / 2);
        if (t > Reach(l1, x, u1) + 1e-9 || t > Reach(l2, x, u2) + 1e-9) return null;
        var (t1, t2) = (x + u1 * t, x + u2 * t);
        var c = x + Geo.Norm(u1 + u2) * (r / Math.Sin(theta / 2));
        var (a1, a2) = (Math.Atan2(t1.Y - c.Y, t1.X - c.X), Math.Atan2(t2.Y - c.Y, t2.X - c.X));
        var arc = Geo.NormAngle(a2 - a1) <= Math.PI ? new Arc(c, r, Geo.NormAngle(a1), Geo.NormAngle(a2)) : new Arc(c, r, Geo.NormAngle(a2), Geo.NormAngle(a1));
        return (EndAt(l1, x, u1, t1), EndAt(l2, x, u2, t2), arc);
    }

    /// <summary>
    /// A line and an ellipse filleted with radius <paramref name="r"/>: the circle touching both on the sides the picks keep (the
    /// line's side the ellipse's pick is on; inside the ellipse when the line's pick is, else outside), found on the ellipse's
    /// offset curve at r where it lies r from the line (sampled round the ellipse, then halved down); of several, the one nearest
    /// the picks. The line is cut (or carried on) to its touching point; an elliptical arc to its own, keeping the side picked; a
    /// whole ellipse stays whole. Radius 0: both brought to where they cross. Null when no such circle touches them.
    /// </summary>
    public static (Line Line, Ellipse Ellipse, Arc? Arc)? Fillet(Line l, Vec2 pl, Ellipse e, Vec2 pe, double r)
    {
        var len = (l.B - l.A).Length;
        if (len < 1e-12 || !(e.A > 1e-12) || !(Math.Abs(e.B) > 1e-12)) return null;
        var d = (l.B - l.A) * (1 / len);
        double Along(Vec2 p) => Vec2.Dot(p - l.A, d);
        Line Cut(Vec2 foot) => Along(pl) >= Along(foot) ? new Line(foot, Along(l.B) >= Along(foot) ? l.B : l.A) : new Line(Along(l.A) <= Along(foot) ? l.A : l.B, foot);
        double ParamOf(Vec2 p) { var (u, v) = Geo.EllipseFrame(e, p); return Math.Atan2(v, u); }
        Ellipse Keep(double tf)
        {
            if (e.Whole) return e;
            var tp = ParamOf(Geo.Nearest(e, pe).Point);
            if (!Geo.OnEllipse(e, tf))
                return Geo.NormAngle(tf - e.End) <= Geo.NormAngle(e.Start - tf) ? e with { End = Geo.NormAngle(tf) } : e with { Start = Geo.NormAngle(tf) };
            // The piece from the start to the touching point, or from it to the end: the one the pick is on.
            return Geo.NormAngle(tp - e.Start) <= Geo.NormAngle(tf - e.Start) ? e with { End = Geo.NormAngle(tf) } : e with { Start = Geo.NormAngle(tf) };
        }
        if (r <= 1e-12)
        {
            var hits = Geo.LineEllipse(l.A, l.B, e);
            if (hits.Count == 0) return null;
            var x = hits.MinBy(h => (h.P - pe).Length + (h.P - pl).Length);
            return (Cut(x.P), Keep(x.T), null);
        }
        var sideOfLine = Vec2.Cross(d, pe - l.A) >= 0 ? 1.0 : -1.0;
        var (pu, pv) = Geo.EllipseFrame(e, pl);
        var outward = pu * pu + pv * pv >= 1 ? 1.0 : -1.0;
        var orient = Math.Sign(Vec2.Cross(e.M, e.N));
        Vec2 Centre(double t)
        {
            var tg = e.M * -Math.Sin(t) + e.N * Math.Cos(t);
            return e.At(t) + Geo.Norm(new Vec2(tg.Y, -tg.X)) * (orient * outward * r);
        }
        double F(double t) => Vec2.Cross(d, Centre(t) - l.A) * sideOfLine - r;
        const int steps = 720;
        var found = new List<double>();
        var (tPrev, fPrev) = (0.0, F(0));
        for (var k = 1; k <= steps; k++)
        {
            var t = 2 * Math.PI * k / steps;
            var f = F(t);
            if (fPrev == 0) found.Add(tPrev);
            else if (Math.Sign(f) != Math.Sign(fPrev))
            {
                var (lo, hi, flo) = (tPrev, t, fPrev);
                for (var i = 0; i < 80; i++)
                {
                    var mid = (lo + hi) / 2;
                    var fm = F(mid);
                    if (Math.Sign(fm) == Math.Sign(flo)) (lo, flo) = (mid, fm); else hi = mid;
                }
                found.Add((lo + hi) / 2);
            }
            (tPrev, fPrev) = (t, f);
        }
        var best = found.Select(t => (T: t, C: Centre(t), P: e.At(t)))
            .Select(x => (x.T, x.C, x.P, Foot: l.A + d * Along(x.C)))
            .Where(x => (x.P - x.C).Length > 1e-12 && Math.Abs((x.Foot - x.C).Length - r) < 1e-6 * Math.Max(1, r))
            .OrderBy(x => (x.P - pe).Length + (x.Foot - pl).Length).Cast<(double T, Vec2 C, Vec2 P, Vec2 Foot)?>().FirstOrDefault();
        if (best is not { } b) return null;
        var (a1, a2) = (Math.Atan2(b.Foot.Y - b.C.Y, b.Foot.X - b.C.X), Math.Atan2(b.P.Y - b.C.Y, b.P.X - b.C.X));
        var arc = Geo.NormAngle(a2 - a1) <= Math.PI ? new Arc(b.C, r, Geo.NormAngle(a1), Geo.NormAngle(a2)) : new Arc(b.C, r, Geo.NormAngle(a2), Geo.NormAngle(a1));
        return (Cut(b.Foot), Keep(b.T), arc);
    }

    /// <summary>Two lines chamfered: <paramref name="d1"/> back along the first, <paramref name="d2"/> along the second, joined by a line.</summary>
    public static (Line First, Line Second, Line Line)? Chamfer(Line l1, Vec2 p1, Line l2, Vec2 p2, double d1, double d2)
    {
        if (Corner(l1, p1, l2, p2) is not { } k) return null;
        var (x, u1, u2) = k;
        if (d1 > Reach(l1, x, u1) + 1e-9 || d2 > Reach(l2, x, u2) + 1e-9) return null;
        var (t1, t2) = (x + u1 * d1, x + u2 * d2);
        return (EndAt(l1, x, u1, t1), EndAt(l2, x, u2, t2), new Line(t1, t2));
    }
}
