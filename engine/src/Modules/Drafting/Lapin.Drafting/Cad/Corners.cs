using System.Text.Json.Nodes;
using Lapin.Geometry;
using Lapin.Model;
using Lapin.Platform;
using Curve = Lapin.Platform.PathEdits.Curve;

namespace Lapin.Drafting.Cad;

/// <summary>
/// FILLET and CHAMFER beyond two lines (forum topic 344, decision 998, its second stage): between a polyline's two sides that
/// meet (an arc side, or a straight one for a chamfer, put in between them, one undo step), and between lines, arcs and an
/// open polyline's end sides, straight or bent. Each piece is taken by its line or circle (its support); the fillet's circle
/// touches both on the sides the picks keep; each piece is cut or carried on to where it touches, an arc side keeping its
/// circle (its bulge recomputed). Two lines alone keep the older code (<see cref="Ops.Fillet(Line, Vec2, Line, Vec2, double)"/>).
/// </summary>
public static class Corners
{
    const double Tiny = 1e-9;

    /// <summary>
    /// One end of a piece a corner moves: the piece's support, the end that stays (<c>Fixed</c>), the end that moves (<c>Moving</c>),
    /// and on a circle the way the piece runs from the one to the other (+1 anticlockwise, −1 clockwise; 0 straight).
    /// </summary>
    readonly record struct End(Curve Support, Vec2 Fixed, Vec2 Moving, int Sense)
    {
        public bool Round => Support.IsCircle;

        /// <summary>The signed turn of the piece from its fixed end to <paramref name="t"/>, the way it runs (an arc's).</summary>
        public double SweepTo(Vec2 t)
        {
            var c = Support.P;
            var (af, at) = (Math.Atan2(Fixed.Y - c.Y, Fixed.X - c.X), Math.Atan2(t.Y - c.Y, t.X - c.X));
            return Sense > 0 ? Geo.NormAngle(at - af) : -Geo.NormAngle(af - at);
        }

        /// <summary>The way the piece runs as it reaches <paramref name="t"/> (from its fixed end).</summary>
        public Vec2 Heading(Vec2 t)
        {
            if (!Round) return Geo.Norm(t - Fixed);
            var r = Geo.Norm(t - Support.P);
            return new Vec2(-r.Y, r.X) * Sense;
        }
    }

    /// <summary>A side of a polyline, an arc, or a line, as its support.</summary>
    static Curve SupportOf(Vec2 a, Vec2 b, double bulge)
    {
        if (Math.Abs(bulge) <= Bulge.Straight || (b - a).Length < 1e-15) return Curve.Line(a, b);
        var (c, r, _, _) = Bulge.Arc(a, b, bulge);
        return Curve.Round(c, r);
    }

    /// <summary>Which side of a support a point is on: left of a line as it runs, or outside a circle (+1); else −1.</summary>
    static int SideOf(Curve s, Vec2 p) => s.IsCircle ? ((p - s.P).Length >= s.R ? 1 : -1) : (Vec2.Cross(s.Dir, p - s.P) >= 0 ? 1 : -1);

    /// <summary>The supports a circle of radius r touching <paramref name="s"/> has its centre on.</summary>
    static IEnumerable<Curve> Offsets(Curve s, double r)
    {
        if (!s.IsCircle)
        {
            yield return s with { P = s.P + s.Dir.Perp * r };
            yield return s with { P = s.P - s.Dir.Perp * r };
            yield break;
        }
        yield return Curve.Round(s.P, s.R + r);
        if (s.R - r > Tiny) yield return Curve.Round(s.P, s.R - r);
        if (r - s.R > Tiny) yield return Curve.Round(s.P, r - s.R);
    }

    /// <summary>Where a circle about <paramref name="o"/> of radius r touches a support.</summary>
    static Vec2 Foot(Curve s, Vec2 o, double r)
    {
        if (!s.IsCircle) return s.P + s.Dir * Vec2.Dot(o - s.P, s.Dir);
        var d = o - s.P;
        var len = d.Length;
        var u = len > 1e-15 ? d * (1 / len) : new Vec2(1, 0);
        // The fillet's circle holding the piece's: it touches on the far side.
        return Math.Abs(len - (r - s.R)) < 1e-9 * Math.Max(1, r) && r > s.R ? s.P - u * s.R : s.P + u * s.R;
    }

    /// <summary>
    /// The fillet of two supports with radius r: its centre and where it touches each. The centre lies on the side of each
    /// support the other's pick is on (as two lines' corner opens toward the picks); of those, the one touching nearest the
    /// picks. Radius 0: where the supports cross, nearest the picks. Null when none.
    /// </summary>
    static (Vec2 T1, Vec2 T2, Vec2 O)? Touch(Curve s1, Vec2 p1, Curve s2, Vec2 p2, double r)
    {
        if (r <= 1e-12)
        {
            var xs = PathEdits.Cross(s1, s2);
            if (xs.Count == 0) return null;
            var x = xs.MinBy(q => (q - p1).Length + (q - p2).Length);
            return (x, x, x);
        }
        (Vec2 T1, Vec2 T2, Vec2 O)? best = null;
        var score = double.PositiveInfinity;
        foreach (var o1 in Offsets(s1, r))
            foreach (var o2 in Offsets(s2, r))
                foreach (var o in PathEdits.Cross(o1, o2))
                {
                    if (SideOf(s1, o) != SideOf(s1, p2) || SideOf(s2, o) != SideOf(s2, p1)) continue;
                    var (t1, t2) = (Foot(s1, o, r), Foot(s2, o, r));
                    var sc = (t1 - p1).Length + (t2 - p2).Length;
                    if (sc < score) { score = sc; best = (t1, t2, o); }
                }
        return best;
    }

    /// <summary>The signed turn of the fillet arc from t1 to t2 about o, leaving t1 the way the first piece ran into it.</summary>
    static double FilletSweep(Vec2 t1, Vec2 t2, Vec2 o, Vec2 heading)
    {
        var (a1, a2) = (Math.Atan2(t1.Y - o.Y, t1.X - o.X), Math.Atan2(t2.Y - o.Y, t2.X - o.X));
        return Vec2.Cross(t1 - o, heading) >= 0 ? Geo.NormAngle(a2 - a1) : -Geo.NormAngle(a1 - a2);
    }

    /// <summary>Whether t lies ahead of a straight end's fixed point, toward the end that moves (else the piece would turn back on itself).</summary>
    static bool Ahead(End e, Vec2 t) => e.Round || Vec2.Dot(t - e.Fixed, e.Moving - e.Fixed) > Tiny && (t - e.Fixed).Length > Tiny;

    /// <summary>
    /// The fillet (or chamfer) of two drafted shapes, or of two sides of one polyline: what drafting.fillet and drafting.chamfer
    /// do beyond two lines and a line with an ellipse. One undo step; returns the new arc's or line's id, if one is drawn apart.
    /// </summary>
    public static JsonObject? Run(ICommandContext ctx, Entity ea, Shape sa, Vec2 pa, Entity eb, Shape sb, Vec2 pb, bool chamfer, double r, double d1, double d2)
    {
        if (ea.Id == eb.Id)
        {
            if (sa is not Polyline poly) throw new CommandException("Pick two different shapes, or two sides of one polyline.");
            return OnePolyline(ctx, ea, poly, pa, pb, chamfer, r, d1, d2);
        }
        var (s1, fix1) = Piece(sa, pa);
        var (s2, fix2) = Piece(sb, pb);
        Vec2 t1, t2;
        Vec2? o = null;
        var crossing = PathEdits.Cross(s1, s2).OrderBy(x => (x - pa).Length + (x - pb).Length).Cast<Vec2?>().FirstOrDefault();
        Moved? e1 = null, e2 = null;
        if (chamfer && (s1.IsCircle || s2.IsCircle))
        {
            // An arc chamfered (decision 998, stage 3): each distance measured along the piece from where the two meet, round its circle.
            var x = crossing ?? throw new CommandException("The two do not meet: there is no corner to chamfer.");
            e1 = fix1(x, x) ?? throw new CommandException("The first shape is too short for that corner.");
            e2 = fix2(x, x) ?? throw new CommandException("The second shape is too short for that corner.");
            t1 = Back(e1.End, x, d1) ?? throw new CommandException("Too short for that chamfer.");
            t2 = Back(e2.End, x, d2) ?? throw new CommandException("Too short for that chamfer.");
        }
        else if (chamfer)
            (t1, t2) = ChamferPoints(s1, pa, s2, pb, d1, d2) ?? throw new CommandException("The lines are parallel, or too short for that chamfer.");
        else
        {
            var k = Touch(s1, pa, s2, pb, r) ?? throw new CommandException("No circle of that radius touches both on the sides picked.");
            (t1, t2, o) = (k.T1, k.T2, k.O);
        }
        e1 ??= fix1(t1, crossing) ?? throw new CommandException("The first shape is too short for that corner.");
        e2 ??= fix2(t2, crossing) ?? throw new CommandException("The second shape is too short for that corner.");
        if (!Ahead(e1.End, t1) || !Ahead(e2.End, t2)) throw new CommandException(chamfer ? "Too short for that chamfer." : "Too short for that radius.");
        Drafts.Set(ctx, ea, e1.Make(t1));
        Drafts.Set(ctx, eb, e2.Make(t2));
        if ((t2 - t1).Length <= Tiny) return null;
        Shape between = chamfer || o is not { } c ? new Line(t1, t2) : Bulge.ArcShape(t1, t2, Bulge.Of(FilletSweep(t1, t2, c, e1.End.Heading(t1))));
        return new JsonObject { ["id"] = Drafts.Add(ctx, ea.Str("viewId")!, ea.Str("layer"), between).Id };
    }

    /// <summary>A piece's end, and the shape it becomes when that end is brought to a point.</summary>
    sealed record Moved(End End, Func<Vec2, Shape> Make);

    /// <summary>
    /// A drafted shape as a corner's piece: its support near the pick, and, once the touching point is known (and where the two
    /// supports cross, if they do), which end moves and what the shape becomes. A line moves the end nearer the corner (the
    /// pick's side of it kept); an arc keeps the part the pick is on (or runs on from its nearer end); an open polyline moves
    /// the free end of its end side picked (a one-sided one, the end nearer the corner).
    /// </summary>
    static (Curve Support, Func<Vec2, Vec2?, Moved?> Fix) Piece(Shape s, Vec2 pick)
    {
        switch (s)
        {
            case Line l:
            {
                if ((l.B - l.A).Length < Tiny) throw new CommandException("The line has no length.");
                var support = Curve.Line(l.A, l.B);
                return (support, (t, x) =>
                {
                    // From the corner toward the pick, the far end stays; with no corner, the end nearer the touching point moves.
                    bool movesB;
                    if (x is { } cx)
                    {
                        var u = support.Dir * (Vec2.Dot(pick - cx, support.Dir) >= 0 ? 1 : -1);
                        movesB = Vec2.Dot(l.B - cx, u) <= Vec2.Dot(l.A - cx, u);
                    }
                    else movesB = (l.B - t).Length <= (l.A - t).Length;
                    return movesB
                        ? new Moved(new End(support, l.A, l.B, 0), q => new Line(l.A, q))
                        : new Moved(new End(support, l.B, l.A, 0), q => new Line(q, l.B));
                });
            }
            case Arc a:
            {
                var support = Curve.Round(a.C, a.R);
                return (support, (t, _) =>
                {
                    var phi = Math.Atan2(t.Y - a.C.Y, t.X - a.C.X);
                    var pickAngle = Math.Atan2(pick.Y - a.C.Y, pick.X - a.C.X);
                    bool keepStart;
                    if (Geo.AngleInArc(phi, a.Start, a.End)) keepStart = Geo.NormAngle(pickAngle - a.Start) <= Geo.NormAngle(phi - a.Start);
                    else keepStart = Geo.NormAngle(phi - a.End) <= Geo.NormAngle(a.Start - phi);
                    return keepStart
                        ? new Moved(new End(support, a.At(a.Start), a.At(a.End), 1), q => a with { End = Geo.NormAngle(Math.Atan2(q.Y - a.C.Y, q.X - a.C.X)) })
                        : new Moved(new End(support, a.At(a.End), a.At(a.Start), -1), q => a with { Start = Geo.NormAngle(Math.Atan2(q.Y - a.C.Y, q.X - a.C.X)) });
                });
            }
            case Polyline { Closed: false } p when p.SideCount >= 1:
            {
                var side = NearestSide(p, pick);
                var last = p.SideCount - 1;
                if (side != 0 && side != last) throw new CommandException("Pick an end side of the polyline, or two of its sides that meet.");
                var (a, b) = p.Side(side);
                var bulge = p.BulgeOf(side);
                var support = SupportOf(a, b, bulge);
                var sense = Math.Abs(bulge) <= Bulge.Straight ? 0 : Math.Sign(Bulge.Turn(bulge));
                return (support, (t, _) =>
                {
                    // Its last side moves its end; its first, its start; a polyline of one side, the end nearer the corner.
                    var atEnd = side == last && (side != 0 || (b - t).Length <= (a - t).Length);
                    var end = atEnd ? new End(support, a, b, sense) : new End(support, b, a, -sense);
                    return new Moved(end, q =>
                    {
                        var pts = p.Pts.ToList();
                        var bulges = Enumerable.Range(0, pts.Count).Select(p.BulgeOf).ToList();
                        if (atEnd) pts[^1] = q; else pts[0] = q;
                        if (sense != 0) bulges[side] = Bulge.Of(atEnd ? end.SweepTo(q) : -end.SweepTo(q));
                        return new Polyline(pts, false, bulges);
                    });
                });
            }
            case Polyline: throw new CommandException("A closed polyline is filleted at its own corners: pick two of its sides that meet.");
            default: throw new CommandException("Fillet and chamfer take lines, arcs and polylines.");
        }
    }

    static int NearestSide(Polyline p, Vec2 at) => Enumerable.Range(0, p.SideCount).MinBy(i => Geo.NearestOnPrim(Geo.SidePrim(p, i), at).Dist);

    /// <summary>Two straight supports chamfered: <paramref name="d1"/> back from their crossing along the first toward its pick, <paramref name="d2"/> along the second.</summary>
    static (Vec2, Vec2)? ChamferPoints(Curve s1, Vec2 p1, Curve s2, Vec2 p2, double d1, double d2)
    {
        var xs = PathEdits.Cross(s1, s2);
        if (xs.Count == 0) return null;
        var x = xs[0];
        var u1 = s1.Dir * (Vec2.Dot(p1 - x, s1.Dir) >= 0 ? 1 : -1);
        var u2 = s2.Dir * (Vec2.Dot(p2 - x, s2.Dir) >= 0 ? 1 : -1);
        return (x + u1 * d1, x + u2 * d2);
    }

    /// <summary>
    /// Two sides of one polyline that meet at a vertex filleted (an arc side put in between, bent by its bulge) or chamfered (a
    /// straight side); either may be an arc side, kept on its circle. Radius 0 brings them to where they cross.
    /// </summary>
    static JsonObject? OnePolyline(ICommandContext ctx, Entity e, Polyline p, Vec2 pa, Vec2 pb, bool chamfer, double r, double d1, double d2)
    {
        var (sa, sb) = (NearestSide(p, pa), NearestSide(p, pb));
        var n = p.Pts.Count;
        var sides = p.SideCount;
        // The two sides in their order along the polyline: i, then j = i + 1, meeting at vertex v.
        int i, j;
        Vec2 pi, pj;
        double di, dj;
        if (sb == (sa + 1) % n && (p.Closed || sb > sa)) (i, j, pi, pj, di, dj) = (sa, sb, pa, pb, d1, d2);
        else if (sa == (sb + 1) % n && (p.Closed || sa > sb)) (i, j, pi, pj, di, dj) = (sb, sa, pb, pa, d2, d1);
        else throw new CommandException("Pick two sides of the polyline that meet at a corner.");
        if (i >= sides || j >= sides) throw new CommandException("Pick two sides of the polyline that meet at a corner.");
        var v = (i + 1) % n;
        var (ai, _) = p.Side(i);
        var (_, bj) = p.Side(j);
        var (bi, bjBulge) = (p.BulgeOf(i), p.BulgeOf(j));
        var s1 = SupportOf(ai, p.Pts[v], bi);
        var s2 = SupportOf(p.Pts[v], bj, bjBulge);
        var e1 = new End(s1, ai, p.Pts[v], Math.Abs(bi) <= Bulge.Straight ? 0 : Math.Sign(Bulge.Turn(bi)));
        var e2 = new End(s2, bj, p.Pts[v], Math.Abs(bjBulge) <= Bulge.Straight ? 0 : -Math.Sign(Bulge.Turn(bjBulge)));
        Vec2 t1, t2;
        double between = 0;
        if (chamfer)
        {
            // Each distance back along its side from the corner: round an arc side's circle (decision 998, stage 3).
            var x = p.Pts[v];
            t1 = Back(e1, x, di) ?? throw new CommandException("The sides are too short for that chamfer.");
            t2 = Back(e2, x, dj) ?? throw new CommandException("The sides are too short for that chamfer.");
        }
        else
        {
            var k = Touch(s1, pi, s2, pj, r) ?? throw new CommandException("No circle of that radius touches both sides.");
            (t1, t2) = (k.T1, k.T2);
            if ((t2 - t1).Length > Tiny) between = Bulge.Of(FilletSweep(t1, t2, k.O, e1.Heading(t1)));
        }
        if (!Ahead(e1, t1) || !Ahead(e2, t2)) throw new CommandException(chamfer ? "The sides are too short for that chamfer." : "The sides are too short for that radius.");
        var nb1 = e1.Round ? Bulge.Of(e1.SweepTo(t1)) : 0;
        var nb2 = e2.Round ? Bulge.Of(-e2.SweepTo(t2)) : 0;
        var bulges = Enumerable.Range(0, n).Select(p.BulgeOf).ToList();
        var pts = p.Pts.ToList();
        var one = (t2 - t1).Length <= Tiny;
        if (v == 0)
        {
            // The corner a closed polyline closes at: the polyline starts at the second point, the first ends it.
            var np = new List<Vec2> { t2 };
            var nbs = new List<double> { nb2 };
            for (var k = 1; k < n; k++) { np.Add(pts[k]); nbs.Add(k == n - 1 ? nb1 : bulges[k]); }
            if (!one) { np.Add(t1); nbs.Add(between); }
            Drafts.Set(ctx, e, new Polyline(np, true, nbs));
            return null;
        }
        var outPts = new List<Vec2>();
        var outB = new List<double>();
        for (var k = 0; k < n; k++)
        {
            if (k == v)
            {
                outPts.Add(t1); outB.Add(one ? nb2 : between);
                if (!one) { outPts.Add(t2); outB.Add(nb2); }
                continue;
            }
            outPts.Add(pts[k]);
            outB.Add(k == i ? nb1 : bulges[k]);
        }
        Drafts.Set(ctx, e, new Polyline(outPts, p.Closed, outB));
        return null;
    }

    /// <summary>
    /// The point <paramref name="d"/> back from the corner <paramref name="x"/> along a piece, toward its end that stays: along a
    /// straight one's line, round an arc's circle (its length, not its chord); null when the piece is shorter than that.
    /// </summary>
    static Vec2? Back(End e, Vec2 x, double d)
    {
        if (!e.Round) return x + Geo.Norm(e.Fixed - x) * d;
        var (c, r) = (e.Support.P, e.Support.R);
        if (d > Math.Abs(e.SweepTo(x)) * r + 1e-12) return null;
        var a = Math.Atan2(x.Y - c.Y, x.X - c.X) - e.Sense * d / r;
        return c + new Vec2(Math.Cos(a), Math.Sin(a)) * r;
    }

    /// <summary>Whether t lies on a piece between its end that stays and the corner x (not at the end that stays), so a cut there leaves some of it.</summary>
    static bool Within(End e, Vec2 x, Vec2 t)
    {
        if (!e.Round)
        {
            var (along, full) = (Vec2.Dot(t - e.Fixed, x - e.Fixed), Vec2.Dot(x - e.Fixed, x - e.Fixed));
            return along > Tiny && along <= full + 1e-12;
        }
        var (st, sx) = (Math.Abs(e.SweepTo(t)), Math.Abs(e.SweepTo(x)));
        return st > Tiny && st <= sx + 1e-9;
    }

    /// <summary>The bulge of the part of a side's circle (its centre <paramref name="c"/>, turning <paramref name="sense"/>) from a to b; 0 for a straight side.</summary>
    static double BulgeOn(Vec2 c, int sense, Vec2 a, Vec2 b)
    {
        if (sense == 0) return 0;
        var (aa, ab) = (Math.Atan2(a.Y - c.Y, a.X - c.X), Math.Atan2(b.Y - c.Y, b.X - c.X));
        return Bulge.Of(sense > 0 ? Geo.NormAngle(ab - aa) : -Geo.NormAngle(aa - ab));
    }

    /// <summary>
    /// FILLET's (and CHAMFER's) Polyline option, as CAD's FILLET P (decision 998, stage 3): every corner of a polyline at once, an
    /// arc side (or a straight one) put in at each, arc sides kept on their circles. Corners are taken in order on the polyline as
    /// it is; one whose cut would reach past what a corner before it left of a side (too short for the radius or the distances)
    /// is skipped and counted; corners where the sides already run on tangent are no corners. One undo step.
    /// </summary>
    public static JsonObject AllCorners(ICommandContext ctx, Entity e, Polyline p, bool chamfer, double r, double d1, double d2)
    {
        if (!chamfer && !(r > 1e-12)) throw new CommandException("Give a radius above nothing to fillet every corner of a polyline.");
        if (chamfer && (!(d1 > 1e-12) || !(d2 > 1e-12))) throw new CommandException("Give distances above nothing to chamfer every corner of a polyline.");
        var n = p.Pts.Count;
        var sides = p.SideCount;
        if (sides < 2) throw new CommandException("The polyline has no corner.");
        var bulges = Enumerable.Range(0, n).Select(p.BulgeOf).ToList();
        int Sense(int k) => Math.Abs(bulges[k]) <= Bulge.Straight ? 0 : Math.Sign(Bulge.Turn(bulges[k]));
        var supports = Enumerable.Range(0, sides).Select(k => { var (a, b) = p.Side(k); return SupportOf(a, b, bulges[k]); }).ToList();
        // Each side's ends once the corners are cut (null: as it was), and the side put in at each vertex (its bulge).
        var from = new Vec2?[sides];
        var to = new Vec2?[sides];
        var put = new double?[n];
        var (made, skipped) = (0, 0);
        for (var v = p.Closed ? 0 : 1; v < (p.Closed ? n : n - 1); v++)
        {
            var (i, j) = ((v - 1 + n) % n, v);
            var x = p.Pts[v];
            var (ai, bj) = (p.Pts[i], p.Pts[(j + 1) % n]);
            if ((x - ai).Length < Tiny || (bj - x).Length < Tiny) continue;
            var e1 = new End(supports[i], from[i] ?? ai, x, Sense(i));
            var e2 = new End(supports[j], to[j] ?? bj, x, -Sense(j));
            // Sides running on tangent (a fillet already there) make no corner.
            var (h1, h2) = (e1.Heading(x), -e2.Heading(x));
            if (Math.Abs(Vec2.Cross(h1, h2)) < 1e-9 && Vec2.Dot(h1, h2) > 0) continue;
            Vec2 t1, t2;
            var between = 0.0;
            if (chamfer)
            {
                if (Back(e1, x, d1) is not { } c1 || Back(e2, x, d2) is not { } c2) { skipped++; continue; }
                (t1, t2) = (c1, c2);
            }
            else
            {
                var (pi, pj) = (Bulge.Middle(ai, x, bulges[i]), Bulge.Middle(x, bj, bulges[j]));
                if (Touch(supports[i], pi, supports[j], pj, r) is not { } k) { skipped++; continue; }
                (t1, t2) = (k.T1, k.T2);
                if ((t2 - t1).Length > Tiny) between = Bulge.Of(FilletSweep(t1, t2, k.O, e1.Heading(t1)));
            }
            if (!Within(e1, x, t1) || !Within(e2, x, t2)) { skipped++; continue; }
            (to[i], from[j], put[v]) = (t1, t2, between);
            made++;
        }
        if (made == 0)
            throw new CommandException(skipped == 0 ? "The polyline has no corner to round or cut."
                : $"No corner was {(chamfer ? "chamfered" : "filleted")}: {skipped} {(skipped == 1 ? "is" : "are")} too short for {(chamfer ? "those distances" : "that radius")}.");
        double SideBulge(int k)
        {
            var (a, b) = p.Side(k);
            return Sense(k) == 0 ? 0 : BulgeOn(supports[k].P, Sense(k), from[k] ?? a, to[k] ?? b);
        }
        var pts = new List<Vec2>();
        var nbs = new List<double>();
        for (var v = 0; v < n; v++)
        {
            var side = v < sides ? SideBulge(v) : 0;
            if (put[v] is { } bv)
            {
                var i = (v - 1 + n) % n;
                pts.Add(to[i]!.Value); nbs.Add(bv);
                if ((from[v]!.Value - to[i]!.Value).Length > Tiny) { pts.Add(from[v]!.Value); nbs.Add(side); }
                else nbs[^1] = side;
                continue;
            }
            pts.Add(p.Pts[v]); nbs.Add(side);
        }
        Drafts.Set(ctx, e, new Polyline(pts, p.Closed, nbs));
        return new JsonObject { ["id"] = e.Id, [chamfer ? "chamfered" : "filleted"] = made, ["skipped"] = skipped };
    }
}
