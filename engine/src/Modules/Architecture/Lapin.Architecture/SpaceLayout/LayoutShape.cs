using Lapin.Geometry;
using Lapin.Platform;

namespace Lapin.Architecture.SpaceLayout;

/// <summary>
/// A closed ring of a shaped storey (docs/plan-space-layout.md §1.12), in metres in the layout's grid: its corners and each side's
/// rise (<see cref="PathCurve"/>'s: 0 straight, else an arc rising that far off its chord at its middle, to the left of the way it
/// runs when positive), its region on its left: counter-clockwise round the outside, clockwise round a hole. Its area is exact
/// (<see cref="ArcOutline.SignedArea"/>); its points for a drawing are laid by the one chord rule.
/// </summary>
public sealed record ShapeRing(IReadOnlyList<Vec2> Corners, IReadOnlyList<double> Rises)
{
    public double SignedArea => ArcOutline.SignedArea(Corners, Rises);
    public double Area => Math.Abs(SignedArea);
    public bool Hole => SignedArea < 0;
    public bool HasArcs => Rises.Any(r => r != 0);
    public PathCurve Side(int i) => ArcOutline.Edge(Corners, Rises, i);
    /// <summary>Its points, each arc in chords by the one rule (<see cref="Chords"/>).</summary>
    public List<Vec2> Points() => ArcOutline.Points(Corners, Rises);

    /// <summary>The same ring run the other way (its region on the other side).</summary>
    public ShapeRing Reversed() => new([.. Corners.Reverse()], ArcOutline.Reversed(Rises)!);

    /// <summary>A rectangle, counter-clockwise.</summary>
    public static ShapeRing Rect(double x1, double y1, double x2, double y2) =>
        new([new(x1, y1), new(x2, y1), new(x2, y2), new(x1, y2)], [0, 0, 0, 0]);
}

/// <summary>
/// A stretch of boundary on a shaped storey between two owners (programme indices, -1 outside): from <see cref="A"/> to
/// <see cref="B"/>, straight or an arc (<see cref="Rise"/>), <see cref="Left"/> the owner on its left, with its role.
/// </summary>
public sealed record ShapeEdge(Vec2 A, Vec2 B, double Rise, int Left, int Right, string Role, bool Override)
{
    public PathCurve Curve => new(A, B, Rise);
    public double Length => Curve.Length;
    public ShapeEdge Flipped() => this with { A = B, B = A, Rise = -Rise, Left = Right, Right = Left };
}

/// <summary>
/// A run of edges with one role along one line or one circle, end to end: what becomes a wall (straight, or an arc of at most a
/// half turn), a curtain wall, a railing or a separation line; a shell run with the building on its left. <see cref="Key"/> names
/// it by the spaces it lies between, so a rebuild finds it again.
/// </summary>
public sealed record ShapeWall(Vec2 A, Vec2 B, double Rise, string Role, string Key, IReadOnlyList<ShapeEdge> Edges)
{
    public PathCurve Curve => new(A, B, Rise);
    public double Length => Curve.Length;
}

/// <summary>
/// A storey worked out as polygons (docs/plan-space-layout.md §1.12): it has a polygon block (<see cref="ShapeOp"/>), so its
/// spaces are the regions its statements paint in order (a later one takes what it covers), with straight and arc sides, their
/// areas exact; the boundaries between them with their roles; the runs that become walls; the silhouette (the rooms' union).
/// </summary>
public sealed class StoreyShape
{
    /// <summary>Each owner's regions (programme index → rings: outlines counter-clockwise, holes clockwise).</summary>
    public required IReadOnlyDictionary<int, IReadOnlyList<ShapeRing>> Regions { get; init; }
    public required IReadOnlyList<ShapeEdge> Edges { get; init; }
    public required IReadOnlyList<ShapeWall> Walls { get; init; }
    /// <summary>The union of the rooms (outdoor spaces left out).</summary>
    public required IReadOnlyList<ShapeRing> Silhouette { get; init; }

    readonly Dictionary<int, List<Vec2[]>> _pts = [];

    /// <summary>The owner of the region holding a point (m, the layout's grid), -1 none.</summary>
    public int OwnerAt(Vec2 p)
    {
        foreach (var (k, rings) in Regions)
        {
            if (!_pts.TryGetValue(k, out var pts)) _pts[k] = pts = [.. rings.Select(r => r.Points().ToArray())];
            if (Polygon2.Inside(pts, p)) return k;
        }
        return -1;
    }
}

/// <summary>
/// The geometry of shaped storeys: regions painted in order with booleans (<see cref="RegionBooleans"/>), each side tagged with
/// the line or circle it lies on so the result is rebuilt exactly (corners where those carriers meet, arcs whole again), and the
/// boundaries found between the regions. Pure.
/// </summary>
public static class LayoutShapes
{
    /// <summary>Lengths closer than this are one (m).</summary>
    public const double Tol = 1e-6;

    static double R6(double v) => Math.Round(v, 6) + 0.0;
    static Vec2 Snap(Vec2 p) => new(R6(p.X), R6(p.Y));

    // ─── Carriers: the lines and circles sides lie on ────────────────────

    sealed class Carriers
    {
        public readonly List<(bool Arc, Vec2 P, Vec2 D, double R)> List = [];

        public int Line(Vec2 a, Vec2 b)
        {
            var d = (b - a).Normalized();
            if (d.X < -1e-12 || (Math.Abs(d.X) <= 1e-12 && d.Y < 0)) d = -d;
            for (var i = 0; i < List.Count; i++)
            {
                var c = List[i];
                if (!c.Arc && Math.Abs(Vec2.Cross(c.D, d)) < 1e-9 && Math.Abs(Vec2.Cross(c.D, a - c.P)) < 1e-7) return i;
            }
            List.Add((false, a, d, 0));
            return List.Count - 1;
        }

        public int Circle(Vec2 centre, double r)
        {
            for (var i = 0; i < List.Count; i++)
            {
                var c = List[i];
                if (c.Arc && (c.P - centre).Length < 1e-7 && Math.Abs(c.R - r) < 1e-7) return i;
            }
            List.Add((true, centre, default, r));
            return List.Count - 1;
        }

        /// <summary>Where two carriers meet nearest <paramref name="hint"/>; null when they do not (side by side).</summary>
        public Vec2? Meet(int i, int j, Vec2 hint)
        {
            var (a, b) = (List[i], List[j]);
            if (!a.Arc && !b.Arc)
            {
                var den = Vec2.Cross(a.D, b.D);
                if (Math.Abs(den) < 1e-12) return null;
                return a.P + a.D * (Vec2.Cross(b.P - a.P, b.D) / den);
            }
            if (a.Arc && b.Arc) return Nearest(CircleCircle(a.P, a.R, b.P, b.R), hint);
            var (line, circle) = a.Arc ? (b, a) : (a, b);
            return Nearest(LineCircle(line.P, line.D, circle.P, circle.R), hint);
        }

        static Vec2? Nearest(List<Vec2> pts, Vec2 hint) => pts.Count == 0 ? null : pts.MinBy(p => (p - hint).Length);

        static List<Vec2> LineCircle(Vec2 p, Vec2 d, Vec2 c, double r)
        {
            var f = p - c;
            var b = Vec2.Dot(f, d);
            var disc = b * b - (Vec2.Dot(f, f) - r * r);
            if (disc < -1e-9) return [];
            var s = Math.Sqrt(Math.Max(0, disc));
            return [p + d * (-b - s), p + d * (-b + s)];
        }

        static List<Vec2> CircleCircle(Vec2 c0, double r0, Vec2 c1, double r1)
        {
            var d = (c1 - c0).Length;
            if (d < 1e-12 || d > r0 + r1 + 1e-9 || d < Math.Abs(r0 - r1) - 1e-9) return [];
            var a = (r0 * r0 - r1 * r1 + d * d) / (2 * d);
            var h = Math.Sqrt(Math.Max(0, r0 * r0 - a * a));
            var u = (c1 - c0) * (1 / d);
            var m = c0 + u * a;
            return [m + u.Perp * h, m - u.Perp * h];
        }
    }

    /// <summary>
    /// A ring's segments for the booleans, each tagged with its carrier: straight sides whole, arcs at the circle's own stations
    /// (multiples of the one rule's step round its centre), so two arcs on one circle share their chords and leave no sliver.
    /// </summary>
    static void Segments(ShapeRing ring, int operand, Carriers cs, List<RegionBooleans.Seg> into)
    {
        for (var i = 0; i < ring.Corners.Count; i++)
        {
            var c = ring.Side(i);
            var (a, b) = (c.Start, c.End);
            if (!c.IsArc) { into.Add(new(a, b, cs.Line(a, b), operand)); continue; }
            var (centre, r) = (c.Centre, c.Radius);
            var tag = cs.Circle(centre, r);
            var sense = c.Rise > 0 ? -1 : 1;
            var start = Math.Atan2(a.Y - centre.Y, a.X - centre.X);
            var sweep = c.Sweep;
            var n = Chords.Circle(r);
            var step = 2 * Math.PI / n;
            var ts = new List<double>();
            for (var k = 0; k < n; k++)
            {
                var t = sense * (k * step - start);
                t -= 2 * Math.PI * Math.Floor(t / (2 * Math.PI));
                if (t > 1e-9 && t < sweep - 1e-9) ts.Add(t);
            }
            ts.Sort();
            var prev = a;
            foreach (var t in ts)
            {
                var q = centre + new Vec2(Math.Cos(start + sense * t), Math.Sin(start + sense * t)) * r;
                into.Add(new(prev, q, tag, operand));
                prev = q;
            }
            into.Add(new(prev, b, tag, operand));
        }
    }

    /// <summary>The booleans on rings (each operand: an outline and its holes), the result rebuilt exactly.</summary>
    static List<ShapeRing> Apply(IReadOnlyList<IReadOnlyList<ShapeRing>> operands, RegionBooleans.Op op, Carriers cs)
    {
        var segs = new List<RegionBooleans.Seg>();
        for (var o = 0; o < operands.Count; o++) foreach (var r in operands[o]) Segments(r, o, cs, segs);
        if (segs.Count == 0) return [];
        var regions = RegionBooleans.Apply(segs, operands.Count, op, 1e-7);
        var o2 = new List<ShapeRing>();
        foreach (var reg in regions)
        {
            if (Rebuild(reg.Outer, cs) is { } outer && outer.Area > 1e-8) o2.Add(outer);
            foreach (var h in reg.Holes) if (Rebuild(h, cs) is { } hole && hole.Area > 1e-8) o2.Add(hole);
        }
        return o2;
    }

    /// <summary>
    /// A ring the booleans give (chords, each tagged with its carrier) made exact again: one side per run of chords on one carrier,
    /// its corners where the carriers meet (nearest the chords' corner), an arc's rise through a point of it on its circle.
    /// </summary>
    static ShapeRing? Rebuild(RegionBooleans.Ring ring, Carriers cs)
    {
        var (pts, tags) = (ring.Pts, ring.Tags);
        var n = pts.Count;
        if (n < 2) return null;
        // A whole circle: two half-turns.
        if (tags.All(t => t == tags[0]) && cs.List[tags[0]].Arc)
        {
            var c = cs.List[tags[0]];
            var ccw = Polygon2.SignedArea(pts) > 0;
            var (p0, p1) = (Snap(c.P + new Vec2(c.R, 0)), Snap(c.P - new Vec2(c.R, 0)));
            // Counter-clockwise round the centre each half bulges to the right of its chord: a negative rise.
            var rise = ccw ? -c.R : c.R;
            return new ShapeRing([p0, p1], [rise, rise]);
        }
        var start = Enumerable.Range(0, n).First(i => tags[i] != tags[(i + n - 1) % n]);
        var runs = new List<(int From, int Count, int Tag)>();
        for (var k = 0; k < n; k++)
        {
            var i = (start + k) % n;
            if (runs.Count > 0 && runs[^1].Tag == tags[i]) runs[^1] = (runs[^1].From, runs[^1].Count + 1, runs[^1].Tag);
            else runs.Add((i, 1, tags[i]));
        }
        var m = runs.Count;
        var corners = new List<Vec2>(m);
        for (var r = 0; r < m; r++)
        {
            var prev = runs[(r + m - 1) % m];
            var hint = pts[runs[r].From];
            corners.Add(Snap(cs.Meet(prev.Tag, runs[r].Tag, hint) is { } x && (x - hint).Length < 0.01 ? x : hint));
        }
        var rises = new List<double>(m);
        for (var r = 0; r < m; r++)
        {
            var c = cs.List[runs[r].Tag];
            if (!c.Arc) { rises.Add(0); continue; }
            var (a, b) = (corners[r], corners[(r + 1) % m]);
            // A point of the run on its circle: a station inside it, else its one chord's middle.
            var inner = runs[r].Count >= 2 ? pts[(runs[r].From + runs[r].Count / 2) % n] : (pts[runs[r].From] + pts[(runs[r].From + 1) % n]) * 0.5;
            var on = c.P + (inner - c.P).Normalized() * c.R;
            rises.Add(R6(PathCurve.RiseThrough(a, b, on)));
        }
        // Corners that came together (a sliver's) dropped.
        for (var r = corners.Count - 1; r >= 0 && corners.Count > 2; r--)
            if ((corners[r] - corners[(r + 1) % corners.Count]).Length < Tol) { corners.RemoveAt(r); rises.RemoveAt(r); }
        return corners.Count < 2 || (corners.Count == 2 && rises.All(x => x == 0)) ? null : new ShapeRing(corners, rises);
    }

    // ─── Painting ────────────────────────────────────────────────────────

    /// <summary>
    /// The regions the paints leave, in order (a later one takes what it covers; owner -1 clears): each owner's rings. Each paint's
    /// part is what no later paint covers; an owner's region is the union of its parts.
    /// </summary>
    public static Dictionary<int, IReadOnlyList<ShapeRing>> Paint(IReadOnlyList<(int Owner, ShapeRing Ring)> paints)
    {
        var cs = new Carriers();
        var parts = new Dictionary<int, List<IReadOnlyList<ShapeRing>>>();
        var boxes = paints.Select(p => Box(p.Ring)).ToList();
        for (var i = 0; i < paints.Count; i++)
        {
            if (paints[i].Owner < 0) continue;
            var ops = new List<IReadOnlyList<ShapeRing>> { new[] { paints[i].Ring } };
            for (var j = i + 1; j < paints.Count; j++) if (Overlap(boxes[i], boxes[j])) ops.Add(new[] { paints[j].Ring });
            List<ShapeRing> left = ops.Count == 1 ? [paints[i].Ring] : Apply(ops, RegionBooleans.Op.Subtract, cs);
            if (left.Count == 0) continue;
            (parts.TryGetValue(paints[i].Owner, out var l) ? l : parts[paints[i].Owner] = []).Add(left);
        }
        var o = new Dictionary<int, IReadOnlyList<ShapeRing>>();
        foreach (var (k, ps) in parts.OrderBy(x => x.Key))
        {
            var rings = ps.Count == 1 ? [.. ps[0]] : Apply(ps, RegionBooleans.Op.Union, cs);
            if (rings.Count > 0) o[k] = Order(rings);
        }
        return o;
    }

    /// <summary>The union of several owners' regions (the silhouette).</summary>
    public static List<ShapeRing> Union(IEnumerable<IReadOnlyList<ShapeRing>> regions)
    {
        var ops = regions.Where(r => r.Count > 0).ToList();
        if (ops.Count == 0) return [];
        return Order(Apply(ops, RegionBooleans.Op.Union, new Carriers()));
    }

    /// <summary>What lies in <paramref name="a"/> and not in <paramref name="b"/>.</summary>
    public static List<ShapeRing> Subtract(IReadOnlyList<ShapeRing> a, IReadOnlyList<ShapeRing> b)
    {
        if (a.Count == 0) return [];
        if (b.Count == 0) return [.. a];
        return Order(Apply([a, b], RegionBooleans.Op.Subtract, new Carriers()));
    }

    /// <summary>What lies in both.</summary>
    public static List<ShapeRing> Intersect(IReadOnlyList<ShapeRing> a, IReadOnlyList<ShapeRing> b) =>
        a.Count == 0 || b.Count == 0 ? [] : Order(Apply([a, b], RegionBooleans.Op.Intersect, new Carriers()));

    /// <summary>Rings in a steady order: outlines by their lowest corner, each followed by its holes.</summary>
    static List<ShapeRing> Order(List<ShapeRing> rings)
    {
        var outers = rings.Where(r => !r.Hole).Select(Canonical).OrderBy(r => r.Corners[0].Y).ThenBy(r => r.Corners[0].X).ToList();
        var holes = rings.Where(r => r.Hole).Select(Canonical).ToList();
        var o = new List<ShapeRing>();
        foreach (var outer in outers)
        {
            o.Add(outer);
            var pts = outer.Points();
            o.AddRange(holes.Where(h => Polygon2.Contains(pts, Polygon2.InteriorPoint(h.Points()))).OrderBy(h => h.Corners[0].Y).ThenBy(h => h.Corners[0].X));
        }
        o.AddRange(holes.Where(h => !o.Contains(h)));
        return o;
    }

    /// <summary>A ring started at its lowest corner (lowest y, then x), so it reads the same every time.</summary>
    static ShapeRing Canonical(ShapeRing r)
    {
        var n = r.Corners.Count;
        var s = Enumerable.Range(0, n).OrderBy(i => r.Corners[i].Y).ThenBy(i => r.Corners[i].X).First();
        return new ShapeRing([.. Enumerable.Range(0, n).Select(i => r.Corners[(s + i) % n])], [.. Enumerable.Range(0, n).Select(i => r.Rises[(s + i) % n])]);
    }

    static (double X0, double Y0, double X1, double Y1) Box(ShapeRing r)
    {
        var p = r.Points();
        return (p.Min(q => q.X), p.Min(q => q.Y), p.Max(q => q.X), p.Max(q => q.Y));
    }

    static bool Overlap((double X0, double Y0, double X1, double Y1) a, (double X0, double Y0, double X1, double Y1) b) =>
        a.X0 < b.X1 - Tol && b.X0 < a.X1 - Tol && a.Y0 < b.Y1 - Tol && b.Y0 < a.Y1 - Tol;

    // ─── Boundaries ──────────────────────────────────────────────────────

    /// <summary>
    /// The boundaries between the owners' regions: every side split where another ring's corner lies on it, each stretch with
    /// the owner on its left and the one whose side runs back along it on its right (-1: none, outside), once each.
    /// </summary>
    public static List<(Vec2 A, Vec2 B, double Rise, int Left, int Right)> Boundaries(IReadOnlyDictionary<int, IReadOnlyList<ShapeRing>> regions)
    {
        var corners = regions.Values.SelectMany(rs => rs.SelectMany(r => r.Corners)).Distinct().ToList();
        var units = new List<(Vec2 A, Vec2 B, double Rise, int Owner)>();
        foreach (var (k, rings) in regions)
            foreach (var ring in rings)
                for (var i = 0; i < ring.Corners.Count; i++)
                    foreach (var (a, b, rise) in Split(ring.Side(i), corners)) units.Add((a, b, rise, k));
        var byEnds = units.Select((u, i) => (u, i)).GroupBy(x => (x.u.A, x.u.B)).ToDictionary(g => g.Key, g => g.Select(x => x.i).ToList());
        var done = new bool[units.Count];
        var o = new List<(Vec2, Vec2, double, int, int)>();
        for (var i = 0; i < units.Count; i++)
        {
            if (done[i]) continue;
            done[i] = true;
            var u = units[i];
            var right = -1;
            if (byEnds.TryGetValue((u.B, u.A), out var back))
                foreach (var j in back)
                    if (!done[j] && units[j].Owner != u.Owner && Math.Abs(units[j].Rise + u.Rise) < 1e-5) { done[j] = true; right = units[j].Owner; break; }
            o.Add((u.A, u.B, u.Rise, u.Owner, right));
        }
        return o;
    }

    /// <summary>A side cut where the corners given lie on it (inside it): its pieces in order, each with its own rise.</summary>
    static IEnumerable<(Vec2 A, Vec2 B, double Rise)> Split(PathCurve c, IReadOnlyList<Vec2> corners)
    {
        var len = c.Length;
        var ss = new List<double>();
        foreach (var p in corners)
        {
            if ((p - c.Start).Length < Tol || (p - c.End).Length < Tol) continue;
            var s = c.Project(p);
            if (s > Tol && s < len - Tol && (c.PointAt(s) - p).Length < 1e-5) ss.Add(s);
        }
        ss.Sort();
        var at = new List<(double S, Vec2 P)> { (0, c.Start) };
        foreach (var s in ss) if (s - at[^1].S > Tol) at.Add((s, Snap(c.PointAt(s))));
        if (len - at[^1].S <= Tol) at.RemoveAt(at.Count - 1);
        at.Add((len, c.End));
        for (var k = 0; k + 1 < at.Count; k++)
        {
            var (a, b) = (at[k].P, at[k + 1].P);
            var rise = c.IsArc ? (at.Count == 2 ? c.Rise : R6(PathCurve.RiseThrough(a, b, c.PointAt((at[k].S + at[k + 1].S) / 2)))) : 0;
            yield return (a, b, rise);
        }
    }

    /// <summary>
    /// Edges joined into runs (what becomes a wall): by role, along one line or one circle, end to end; a shell run with the
    /// building on its left (<paramref name="inside"/>), the others the way their line runs (east or north; an arc anticlockwise);
    /// an arc run no more than a half turn. Keyed by the storey, the role and the spaces it lies between.
    /// </summary>
    public static List<ShapeWall> Walls(string storey, IReadOnlyList<ShapeEdge> edges, Func<int, bool> inside, Func<int, string> name)
    {
        var oriented = new List<ShapeEdge>();
        foreach (var e in edges.Where(e => e.Role != SegmentRoles.None))
        {
            ShapeEdge x;
            if (e.Role == SegmentRoles.Shell) x = inside(e.Left) ? e : e.Flipped();
            else if (e.Rise != 0) x = e.Rise < 0 ? e : e.Flipped();
            else
            {
                var d = e.B - e.A;
                x = d.X > 1e-9 || (Math.Abs(d.X) <= 1e-9 && d.Y > 0) ? e : e.Flipped();
            }
            oriented.Add(x);
        }
        // Grouped by role, carrier and (a shell's) the side the building is on.
        string Carrier(ShapeEdge e)
        {
            if (e.Rise != 0) { var c = e.Curve; return $"c|{R6(c.Centre.X)}|{R6(c.Centre.Y)}|{R6(c.Radius)}|{Math.Sign(e.Rise)}"; }
            var d = (e.B - e.A).Normalized();
            var off = Vec2.Cross(d, e.A);
            return $"l|{Math.Round(d.X, 6)}|{Math.Round(d.Y, 6)}|{R6(off)}";
        }
        var o = new List<(ShapeEdge First, List<ShapeEdge> All, Vec2 A, Vec2 B, double Rise)>();
        foreach (var g in oriented.GroupBy(e => (e.Role, Carrier(e))))
        {
            var list = g.ToList();
            var used = new bool[list.Count];
            // Chains from each piece no other piece ends at.
            var order = Enumerable.Range(0, list.Count).OrderBy(i => list.Any(x => (x.B - list[i].A).Length < Tol) ? 1 : 0).ThenBy(i => list[i].A.X).ThenBy(i => list[i].A.Y).ToList();
            foreach (var i0 in order)
            {
                if (used[i0]) continue;
                used[i0] = true;
                var chain = new List<ShapeEdge> { list[i0] };
                while (true)
                {
                    var next = Enumerable.Range(0, list.Count).FirstOrDefault(j => !used[j] && (list[j].A - chain[^1].B).Length < Tol, -1);
                    if (next < 0) break;
                    // An arc run stops before it turns more than a half turn.
                    if (chain[0].Rise != 0 && SweepOf(chain) + list[next].Curve.Sweep > Math.PI + 1e-9) break;
                    used[next] = true;
                    chain.Add(list[next]);
                }
                var (a, b) = (chain[0].A, chain[^1].B);
                var rise = chain.Count == 1 ? chain[0].Rise : chain[0].Rise == 0 ? 0 : R6(PathCurve.RiseThrough(a, b, chain[0].B));
                o.Add((chain[0], chain, a, b, rise));
            }
        }
        var walls = new List<ShapeWall>();
        var keys = new Dictionary<string, int>();
        foreach (var x in o.OrderBy(r => LayoutPlan.RoleOrder(r.First.Role)).ThenBy(r => r.A.X).ThenBy(r => r.A.Y).ThenBy(r => r.B.X).ThenBy(r => r.B.Y))
        {
            var pairs = x.All.Select(e => string.Join("/", new[] { name(e.Left), name(e.Right) }.OrderBy(s => s, StringComparer.Ordinal))).Distinct().OrderBy(s => s, StringComparer.Ordinal);
            var key = $"{storey}|{x.First.Role}|{string.Join("+", pairs)}";
            keys[key] = keys.GetValueOrDefault(key) + 1;
            if (keys[key] > 1) key += $"#{keys[key]}";
            walls.Add(new ShapeWall(x.A, x.B, x.Rise, x.First.Role, key, x.All));
        }
        return walls;
    }

    static double SweepOf(List<ShapeEdge> chain) => chain.Sum(e => e.Curve.Sweep);

    /// <summary>
    /// A point well inside a region (rings: outlines and holes): the one farthest from its sides on a grid over it, the grid then
    /// made finer round the best twice; what a room is found in its walls from, clear of the walls' thickness.
    /// </summary>
    /// <summary>How far a point is from the nearest side of a region (m), its arcs by their chords.</summary>
    public static double Clearance(IReadOnlyList<ShapeRing> rings, Vec2 q)
    {
        var d = double.MaxValue;
        foreach (var ring in rings.Select(r => r.Points().ToArray()))
            for (var i = 0; i < ring.Length; i++)
            {
                var (a, b) = (ring[i], ring[(i + 1) % ring.Length]);
                var ab = b - a;
                var t = Math.Clamp(Vec2.Dot(q - a, ab) / Math.Max(1e-18, Vec2.Dot(ab, ab)), 0, 1);
                d = Math.Min(d, (a + ab * t - q).Length);
            }
        return d;
    }

    public static Vec2 WellInside(IReadOnlyList<ShapeRing> rings)
    {
        var pts = rings.Select(r => r.Points().ToArray()).ToList();
        var all = pts.SelectMany(p => p).ToList();
        var (x0, y0, x1, y1) = (all.Min(p => p.X), all.Min(p => p.Y), all.Max(p => p.X), all.Max(p => p.Y));
        double Clear(Vec2 q)
        {
            var d = double.MaxValue;
            foreach (var ring in pts)
                for (var i = 0; i < ring.Length; i++)
                {
                    var (a, b) = (ring[i], ring[(i + 1) % ring.Length]);
                    var ab = b - a;
                    var t = Math.Clamp(Vec2.Dot(q - a, ab) / Math.Max(1e-18, Vec2.Dot(ab, ab)), 0, 1);
                    d = Math.Min(d, (a + ab * t - q).Length);
                }
            return d;
        }
        var best = Polygon2.InteriorPoint(pts.First(r => Polygon2.SignedArea(r) > 0));
        var bestD = Polygon2.Inside(pts, best) ? Clear(best) : -1;
        var (cx, cy, w, h) = ((x0 + x1) / 2, (y0 + y1) / 2, x1 - x0, y1 - y0);
        const int n = 24;
        for (var round = 0; round < 3; round++)
        {
            for (var i = 0; i <= n; i++)
                for (var j = 0; j <= n; j++)
                {
                    var q = new Vec2(cx - w / 2 + w * i / n, cy - h / 2 + h * j / n);
                    if (!Polygon2.Inside(pts, q)) continue;
                    var d = Clear(q);
                    if (d > bestD + 1e-12) (best, bestD) = (q, d);
                }
            (cx, cy, w, h) = (best.X, best.Y, w / 6, h / 6);
        }
        return Snap(best);
    }

    /// <summary>A shaped storey's spaces' rings as layout loops (mm, chords by the one rule), each ring's region on its left.</summary>
    public static List<Loop> Loops(IEnumerable<ShapeRing> rings) =>
        [.. rings.Select(r => new Loop([.. Dedupe(r.Points().Select(p => new Pt(Mm.Of(p.X), Mm.Of(p.Y))))]))];

    static IEnumerable<Pt> Dedupe(IEnumerable<Pt> pts)
    {
        Pt? prev = null;
        Pt? first = null;
        foreach (var p in pts)
        {
            if (prev == p) continue;
            first ??= p;
            prev = p;
            yield return p;
        }
    }
}
