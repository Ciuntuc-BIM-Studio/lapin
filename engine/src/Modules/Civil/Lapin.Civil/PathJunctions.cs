using System.Runtime.CompilerServices;
using System.Text.Json.Nodes;
using Lapin.Geometry;
using Lapin.Model;
using Lapin.Platform;

namespace Lapin.Civil;

/// <summary>
/// Paths joining where they meet, stage J1 (docs/plan-modelling-workflow-421.md §7b, forum topic 421, decision PLACEHOLDER-JUNCTION):
/// in plan, where two or more paths with <see cref="Key"/> on meet (a cross, a T, an L; on the same storey), their outlines draw as
/// one: each path draws only the part of its outline outside the others, so together they draw the union, and every re-entrant corner
/// where one outline crosses another is filleted with the larger of the two paths' radii (<see cref="RadiusOf"/>; a square corner for
/// <c>junction: "join"</c>). A path's own lines inside another (its carriageway's edges, its joints, its end) stop at the
/// other's edge, so the junction reads as one surface; its axis stops only where the path ends inside the other (a path passing through keeps it whole). Derived on every ask from the paths themselves, never stored.
/// <para>Only the plan: the bodies in 3D still overlap (J2, J3), and kerbs and sidewalks do not follow the fillets yet (J3).</para>
/// <para>
/// Fast on a large site: a path's neighbours are found through <see cref="NearReads"/> (the cells round its outline, so an edit
/// builds again only the paths near it), among the joining paths of the model indexed once per revision in a grid, each one's
/// outline worked out once per version of it (its entity is immutable).
/// </para>
/// </summary>
public static class PathJunctions
{
    /// <summary>The switch: "Join at junctions". Absent (a path saved before it) is off, so an old project draws as it did; a new path is drawn with it on.</summary>
    public const string Key = "autoJoin";
    /// <summary>The corner: <c>fillet</c> (the default) or <c>join</c> (square).</summary>
    public const string ModeKey = "junction";
    /// <summary>The fillet's radius (m); none: <see cref="DefaultRadius"/>.</summary>
    public const string RadiusKey = "junctionRadius";

    /// <summary>How near two outlines count as touching (m): a path ending on another's edge joins it.</summary>
    const double Tol = 1e-4;

    public static bool Joins(Entity e) => e.Class == IfcClass.Pavement && e.Attrs[Key] is JsonValue v && v.TryGetValue<bool>(out var b) && b;

    /// <summary>The default radius: 3 m for a road, 1 m for a path or an alley.</summary>
    public static double DefaultRadius(Entity e) => e.Str("template") == "road" ? 3 : 1;

    /// <summary>The fillet radius the path asks for at its junctions; 0 for square corners.</summary>
    public static double RadiusOf(Entity e) => e.Str(ModeKey) == "join" ? 0 : Math.Max(0, e.Num(RadiusKey, DefaultRadius(e)));

    /// <summary>A path's outline in plan (counter-clockwise, as it draws it heavy) and its box.</summary>
    public sealed record Shape(List<Vec2> Ring, Vec2 Min, Vec2 Max)
    {
        public bool Overlaps(Shape o, double margin) =>
            Min.X <= o.Max.X + margin && o.Min.X <= Max.X + margin && Min.Y <= o.Max.Y + margin && o.Min.Y <= Max.Y + margin;
    }

    static readonly ConditionalWeakTable<Entity, Shape> Shapes = new();

    /// <summary>The outline as <see cref="Paths.Geometry"/> draws it: a pure function of the path's attributes, kept per version.</summary>
    public static Shape ShapeOf(Entity e) => Shapes.GetValue(e, x =>
    {
        var c = Corridors.ChainOf(x);
        var t = Paths.TemplateOf(x);
        var ring = Corridors.Outline(c, t.Left, -t.Right);
        if (ring.Count >= 3 && Polygon2.SignedArea(ring) < 0) ring.Reverse();
        if (ring.Count == 0) return new Shape(ring, new Vec2(0, 0), new Vec2(0, 0));
        return new Shape(ring, new Vec2(ring.Min(p => p.X), ring.Min(p => p.Y)), new Vec2(ring.Max(p => p.X), ring.Max(p => p.Y)));
    });

    /// <summary>The joining paths of a model at one revision, in a grid of cells by their boxes.</summary>
    sealed class Index(long revision)
    {
        public const double Cell = 8;
        public readonly long Revision = revision;
        public readonly Dictionary<(long, long), List<Entity>> Cells = [];

        public static IEnumerable<(long, long)> Of(Vec2 min, Vec2 max)
        {
            long x0 = (long)Math.Floor(min.X / Cell), y0 = (long)Math.Floor(min.Y / Cell), x1 = (long)Math.Floor(max.X / Cell), y1 = (long)Math.Floor(max.Y / Cell);
            // A path over a huge area (not finite, or thousands of cells) goes in one cell every reader looks at.
            if (x1 - x0 > 64 || y1 - y0 > 64 || x1 < x0 || y1 < y0) { yield return (long.MinValue, long.MinValue); yield break; }
            for (var x = x0; x <= x1; x++)
                for (var y = y0; y <= y1; y++)
                    yield return (x, y);
        }
    }

    static readonly ConditionalWeakTable<IModelView, Index> Indexes = new();

    static Index IndexOf(ModelStore store)
    {
        lock (Indexes)
        {
            if (Indexes.TryGetValue(store, out var had) && had.Revision == store.Revision) return had;
            var ix = new Index(store.Revision);
            foreach (var e in store.OfClass(IfcClass.Pavement))
            {
                if (!Joins(e)) continue;
                var s = ShapeOf(e);
                if (s.Ring.Count < 3) continue;
                foreach (var k in Index.Of(s.Min, s.Max)) (ix.Cells.TryGetValue(k, out var l) ? l : ix.Cells[k] = []).Add(e);
            }
            Indexes.AddOrUpdate(store, ix);
            return ix;
        }
    }

    /// <summary>The paths <paramref name="e"/> joins: those switched on as it is, on its storey, whose outlines touch or overlap its own.</summary>
    public static List<(Entity Path, Shape Shape)> Neighbours(IModelView m, Entity e)
    {
        if (!Joins(e)) return [];
        var s = ShapeOf(e);
        if (s.Ring.Count < 3) return [];
        // Noted: the cells round its outline, so a path coming, changing or going near it builds it again.
        var box = (new Vec3(s.Min.X, s.Min.Y, 0), new Vec3(s.Max.X, s.Max.Y, 0));
        var all = NearReads.Candidates(m, IfcClass.Pavement, box);
        IEnumerable<Entity> near = all;
        if (NearReads.Store(m) is { } store)
        {
            var ix = IndexOf(store);
            var seen = new HashSet<Entity>(ReferenceEqualityComparer.Instance);
            near = Index.Of(s.Min, s.Max).Append((long.MinValue, long.MinValue))
                .SelectMany(k => ix.Cells.GetValueOrDefault(k) ?? []).Where(seen.Add).OrderBy(x => store.Order(x.Id));
        }
        string? storey = null;
        var storeyRead = false;
        var o = new List<(Entity, Shape)>();
        foreach (var q in near)
        {
            if (q.Id == e.Id || !Joins(q)) continue;
            var qs = ShapeOf(q);
            if (qs.Ring.Count < 3 || !s.Overlaps(qs, Tol) || !Touch(s.Ring, qs.Ring)) continue;
            // Read through the build's view, so an edit of it builds this one again.
            if (m.Get(q.Id) is not { } got || !Joins(got)) continue;
            if (!storeyRead) { storey = Spatial.StoreyOf(m, e.Id)?.Id; storeyRead = true; }
            if (Spatial.StoreyOf(m, q.Id)?.Id != storey) continue;
            o.Add((got, ShapeOf(got)));
        }
        return o;
    }

    /// <summary>Whether two closed outlines touch or overlap: an edge of one crossing or touching the other's, or one inside the other.</summary>
    static bool Touch(List<Vec2> a, List<Vec2> b)
    {
        for (var i = 0; i < a.Count; i++)
        {
            var (p, q) = (a[i], a[(i + 1) % a.Count]);
            for (var j = 0; j < b.Count; j++)
            {
                var (r, s) = (b[j], b[(j + 1) % b.Count]);
                if (Math.Max(p.X, q.X) < Math.Min(r.X, s.X) - Tol || Math.Max(r.X, s.X) < Math.Min(p.X, q.X) - Tol
                    || Math.Max(p.Y, q.Y) < Math.Min(r.Y, s.Y) - Tol || Math.Max(r.Y, s.Y) < Math.Min(p.Y, q.Y) - Tol) continue;
                if (Crossing(p, q, r, s) != null || Polyline2.SegmentDistance(p, r, s) <= Tol || Polyline2.SegmentDistance(r, p, q) <= Tol) return true;
            }
        }
        return Polygon2.Contains(b, a[0]) || Polygon2.Contains(a, b[0]);
    }

    /// <summary>Where segment a–b crosses segment p–q, as the parameter along a–b; null when parallel or missing.</summary>
    static double? Crossing(Vec2 a, Vec2 b, Vec2 p, Vec2 q)
    {
        var (d, e) = (b - a, q - p);
        var den = Vec2.Cross(d, e);
        if (Math.Abs(den) < 1e-12 * Math.Max(1, d.Length * e.Length)) return null;
        var t = Vec2.Cross(p - a, e) / den;
        var u = Vec2.Cross(p - a, d) / den;
        return t >= -1e-12 && t <= 1 + 1e-12 && u >= -1e-12 && u <= 1 + 1e-12 ? Math.Clamp(t, 0, 1) : null;
    }

    static double Distance(List<Vec2> ring, Vec2 p)
    {
        var best = double.MaxValue;
        for (var i = 0; i < ring.Count; i++) best = Math.Min(best, Polyline2.SegmentDistance(p, ring[i], ring[(i + 1) % ring.Count]));
        return best;
    }

    /// <summary>The parameters along a–b where the rings' edges cross it or end on it, with the ring each comes from.</summary>
    static List<double> Splits(Vec2 a, Vec2 b, IReadOnlyList<List<Vec2>> rings)
    {
        var at = new List<double> { 0, 1 };
        var len = (b - a).Length;
        if (len < 1e-12) return at;
        var dir = (b - a) * (1 / len);
        double x0 = Math.Min(a.X, b.X) - Tol, x1 = Math.Max(a.X, b.X) + Tol, y0 = Math.Min(a.Y, b.Y) - Tol, y1 = Math.Max(a.Y, b.Y) + Tol;
        foreach (var ring in rings)
            for (var j = 0; j < ring.Count; j++)
            {
                var (p, q) = (ring[j], ring[(j + 1) % ring.Count]);
                if (Math.Max(p.X, q.X) < x0 || Math.Min(p.X, q.X) > x1 || Math.Max(p.Y, q.Y) < y0 || Math.Min(p.Y, q.Y) > y1) continue;
                if (Crossing(a, b, p, q) is { } t) at.Add(t);
                foreach (var x in new[] { p, q })
                    if (Polyline2.SegmentDistance(x, a, b) <= Tol) at.Add(Math.Clamp(Vec2.Dot(x - a, dir) / len, 0, 1));
            }
        at.Sort();
        var o = new List<double>();
        foreach (var t in at) if (o.Count == 0 || (t - o[^1]) * len > 1e-9) o.Add(t);
        if (o[^1] < 1) o[^1] = 1;
        return o;
    }

    /// <summary>A kept stretch of a line: its points, and at each end the other path's ring index it was cut by (−1 where it is the line's own end).</summary>
    sealed record Piece(List<Vec2> Points, int CutStart, int CutEnd);

    /// <summary>
    /// A line of the path cut by the others' outlines: what lies inside one, or on its edge, goes. For the outline itself
    /// (<paramref name="outward"/>), a stretch lying along another's edge goes when the other lies beyond it (their two outlines
    /// meet there, back to back), and when both run the same way it is kept by the path whose id sorts first, so it is drawn once.
    /// </summary>
    static List<Piece> Clip(IReadOnlyList<Vec2> line, bool closed, IReadOnlyList<List<Vec2>> rings, IReadOnlyList<string> ids, string self, bool outward)
    {
        var n = line.Count;
        var edges = closed ? n : n - 1;
        // Each stretch: (from, to, dropped by which ring or −1).
        var bits = new List<(Vec2 A, Vec2 B, int By)>();
        for (var i = 0; i < edges; i++)
        {
            var (a, b) = (line[i], line[(i + 1) % n]);
            var ts = Splits(a, b, rings);
            var nrm = (b - a).Normalized();
            // Outward of a counter-clockwise ring: to the right of the way it runs.
            var outN = new Vec2(nrm.Y, -nrm.X);
            for (var k = 0; k + 1 < ts.Count; k++)
            {
                var (p, q) = (a + (b - a) * ts[k], a + (b - a) * ts[k + 1]);
                var mid = (p + q) * 0.5;
                var by = -1;
                for (var r = 0; r < rings.Count && by < 0; r++)
                {
                    var ring = rings[r];
                    if (Distance(ring, mid) <= Tol)
                    {
                        if (!outward) { by = r; continue; }
                        var probe = mid + outN * (10 * Tol);
                        if (Polygon2.Contains(ring, probe) || string.CompareOrdinal(self, ids[r]) > 0) by = r;
                    }
                    else if (Polygon2.Contains(ring, mid)) by = r;
                }
                bits.Add((p, q, by));
            }
        }
        if (bits.All(x => x.By < 0)) return [new Piece([.. line], -1, -1)];
        // Walked from a dropped stretch for a closed line, so a kept run is never split at the ring's start.
        var start = closed ? bits.FindIndex(x => x.By >= 0) : 0;
        var o = new List<Piece>();
        List<Vec2>? cur = null;
        var cutStart = -1;
        var prevBy = -1;
        for (var k = 0; k < bits.Count; k++)
        {
            var (a, b, by) = bits[(start + k) % bits.Count];
            if (by >= 0)
            {
                if (cur != null) { o.Add(new Piece(cur, cutStart, by)); cur = null; }
                prevBy = by;
                continue;
            }
            if (cur == null) { cur = [a]; cutStart = prevBy; }
            if ((cur[^1] - a).Length > 1e-12) cur.Add(a);
            cur.Add(b);
        }
        if (cur != null) o.Add(new Piece(cur, cutStart, closed ? bits[start].By : -1));
        // Points in a straight run where a split fell are dropped.
        return [.. o.Select(p => p with { Points = Straighten(p.Points) }).Where(p => p.Points.Count >= 2 && Length(p.Points) > 1e-6)];
    }

    static List<Vec2> Straighten(List<Vec2> pts)
    {
        var o = new List<Vec2>(pts.Count);
        foreach (var p in pts)
        {
            if (o.Count > 0 && (o[^1] - p).Length < 1e-9) continue;
            if (o.Count >= 2 && Math.Abs(Vec2.Cross((o[^1] - o[^2]).Normalized(), (p - o[^1]).Normalized())) < 1e-9 && Vec2.Dot(o[^1] - o[^2], p - o[^1]) > 0) o[^1] = p;
            else o.Add(p);
        }
        return o;
    }

    static double Length(List<Vec2> pts)
    {
        var l = 0.0;
        for (var i = 1; i < pts.Count; i++) l += (pts[i] - pts[i - 1]).Length;
        return l;
    }

    /// <summary>The line with <paramref name="d"/> taken off its start.</summary>
    static List<Vec2> TrimStart(List<Vec2> pts, double d)
    {
        for (var i = 0; i + 1 < pts.Count; i++)
        {
            var l = (pts[i + 1] - pts[i]).Length;
            if (d < l - 1e-9) return [pts[i] + (pts[i + 1] - pts[i]) * (d / l), .. pts.Skip(i + 1)];
            d -= l;
        }
        return [];
    }

    static List<Vec2> TrimEnd(List<Vec2> pts, double d)
    {
        var r = pts.ToList();
        r.Reverse();
        var t = TrimStart(r, d);
        t.Reverse();
        return t;
    }

    /// <summary>The ring's edge a point lies on: its two ends.</summary>
    static (Vec2 A, Vec2 B) EdgeAt(List<Vec2> ring, Vec2 x)
    {
        var (best, at) = (double.MaxValue, 0);
        for (var i = 0; i < ring.Count; i++)
        {
            var d = Polyline2.SegmentDistance(x, ring[i], ring[(i + 1) % ring.Count]);
            if (d < best) (best, at) = (d, i);
        }
        return (ring[at], ring[(at + 1) % ring.Count]);
    }

    /// <summary>
    /// The fillet at a corner <paramref name="x"/> where this path's kept outline leaves along <paramref name="u"/> and the other's along
    /// the direction of its edge there that runs outside this path: the tangent length along each, and the arc's points (from this path's
    /// side to the other's). Worked out from the two outlines alone, so both paths find the same; null where there is none.
    /// </summary>
    static (double D, List<Vec2> Arc)? Fillet(Vec2 x, List<Vec2> mine, List<Vec2> theirs, IReadOnlyList<List<Vec2>> others, int other, double radius)
    {
        if (radius <= 0) return null;
        var (ma, mb) = EdgeAt(mine, x);
        var (qa, qb) = EdgeAt(theirs, x);
        // Along each edge, the way that runs outside the other outline.
        Vec2? Out(Vec2 a, Vec2 b, List<Vec2> against)
        {
            var d = (b - a).Normalized();
            var step = Math.Min(1e-3, (b - a).Length / 4);
            foreach (var w in new[] { d, d * -1 })
            {
                var probe = x + w * step;
                if (Polygon2.Contains(against, probe) || Distance(against, probe) <= Tol) continue;
                // Not into a third path either: a corner where three meet stays square in J1.
                if (others.Where((_, i) => i != other).Any(r => Polygon2.Contains(r, probe))) return null;
                return w;
            }
            return null;
        }
        if (Out(ma, mb, theirs) is not { } u || Out(qa, qb, mine) is not { } w) return null;
        var phi = Math.Acos(Math.Clamp(Vec2.Dot(u, w), -1, 1));
        if (phi < 1e-3 || phi > Math.PI - 1e-3) return null;
        // As far as each edge runs from the corner.
        double Room(Vec2 a, Vec2 b, Vec2 dir) => Math.Max(Vec2.Dot(a - x, dir), Vec2.Dot(b - x, dir));
        var tan = Math.Tan(phi / 2);
        var d = Math.Min(radius / tan, Math.Min(Room(ma, mb, u), Room(qa, qb, w)));
        if (d < 1e-6) return null;
        var r = d * tan;
        var bis = (u + w).Normalized();
        var c = x + bis * (r / Math.Sin(phi / 2));
        var (tp, tq) = (x + u * d, x + w * d);
        var from = Math.Atan2(tp.Y - c.Y, tp.X - c.X);
        var to = Math.Atan2(tq.Y - c.Y, tq.X - c.X);
        var sweep = to - from;
        while (sweep > Math.PI) sweep -= 2 * Math.PI;
        while (sweep < -Math.PI) sweep += 2 * Math.PI;
        var arc = Chords.Arc(c, r, from, sweep);
        arc[0] = tp; arc[^1] = tq;
        return (d, arc);
    }

    /// <summary>
    /// The path's plan lines at its junctions: <paramref name="plan"/> as <see cref="Paths.Geometry"/> made it (its heavy outline first,
    /// then its symbols), cut by the outlines of the paths it joins, with the fillets. The same list when it joins none. Its centreline
    /// (<paramref name="axis"/>) is cut only by a path it ends in: a path passing through a junction keeps its axis whole (the main
    /// path of a T, both paths of a cross), as road drawings show it.
    /// </summary>
    public static List<PlanItem> Plan(IModelView m, Entity e, List<PlanItem> plan, PlanItem? axis = null)
    {
        var near = Neighbours(m, e);
        if (near.Count == 0) return plan;
        var mine = ShapeOf(e).Ring;
        var rings = near.Select(x => x.Shape.Ring).ToList();
        var ids = near.Select(x => x.Path.Id).ToList();
        var radius = RadiusOf(e);
        var o = new List<PlanItem>();
        foreach (var item in plan)
        {
            var outline = item.Kind == "heavy" && item.Closed;
            // The axis: only the paths one of its ends lies in (on the edge counts) cut it.
            if (ReferenceEquals(item, axis) && item.Points.Count >= 2)
            {
                var ends = new[] { item.Points[0], item.Points[^1] };
                var holding = Enumerable.Range(0, rings.Count).Where(r => ends.Any(x => Polygon2.Contains(rings[r], x) || Distance(rings[r], x) <= Tol)).ToList();
                if (holding.Count == 0) { o.Add(item); continue; }
                foreach (var p in Clip(item.Points, false, [.. holding.Select(r => rings[r])], [.. holding.Select(r => ids[r])], e.Id, false))
                    o.Add(item with { Closed = false, Points = p.Points });
                continue;
            }
            // The outline counter-clockwise, as its outward side is told by.
            var pieces = Clip(outline ? mine : item.Points, item.Closed, rings, ids, e.Id, outline);
            if (pieces.Count == 1 && pieces[0].CutStart < 0 && pieces[0].CutEnd < 0) { o.Add(item); continue; }
            foreach (var p in pieces)
            {
                var pts = p.Points;
                if (outline)
                {
                    // Each end cut by another path's outline is a corner of the junction: filleted, the arc drawn by the path whose id sorts first.
                    foreach (var atStart in new[] { true, false })
                    {
                        var by = atStart ? p.CutStart : p.CutEnd;
                        if (by < 0 || pts.Count < 2) continue;
                        var x = atStart ? pts[0] : pts[^1];
                        if (Fillet(x, mine, rings[by], rings, by, Math.Max(radius, RadiusOf(near[by].Path))) is not var (d, arc)) continue;
                        pts = atStart ? TrimStart(pts, d) : TrimEnd(pts, d);
                        if (string.CompareOrdinal(e.Id, ids[by]) < 0) o.Add(item with { Closed = false, Points = arc });
                    }
                }
                if (pts.Count >= 2) o.Add(item with { Closed = false, Points = pts });
            }
        }
        return o;
    }
}
