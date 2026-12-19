using Lapin.Geometry;
using Lapin.Platform;

namespace Lapin.Architecture.SpaceLayout;

/// <summary>
/// A storey with a polygon block (<see cref="ShapeOp"/>, docs/plan-space-layout.md §1.12) worked out as polygons: its paints in
/// order (the cut tree's parts, the blocks, the polygons, the clearings), each owner's regions with straight and arc sides and
/// exact areas, the boundaries between them with their roles (by the same rules as the grid's: between two rooms a partition,
/// structural on an axis; a room against outside or an outdoor space the shell; the edge statements over them), the runs that
/// become walls and the silhouette.
/// </summary>
public sealed partial class LayoutPlan
{
    /// <summary>A polygon block's ring (m), counter-clockwise; null, with an error, when it is not a simple shape.</summary>
    ShapeRing? ShapeOf(ShapeOp sh, (long X1, long X2, long Y1, long Y2) whole)
    {
        var corners = new List<Vec2>();
        var through = new List<Vec2?>();
        Vec2? leading = null;
        foreach (var p in sh.Points)
        {
            var x = Eval(p.X, 'x', whole.X1, whole.X2, false, sh.Line);
            var y = Eval(p.Y, 'y', whole.Y1, whole.Y2, false, sh.Line);
            if (x == null || y == null) return null;
            var v = new Vec2(Mm.M(x.Value), Mm.M(y.Value));
            // An arc's point bends the side from the corner before it to the next one (written first: the closing side).
            if (p.Arc) { if (corners.Count == 0) leading = v; else through[^1] = v; continue; }
            corners.Add(v);
            through.Add(null);
        }
        if (leading is { } first) through[^1] = first;
        var n = corners.Count;
        for (var i = 0; i < n; i++)
            if ((corners[i] - corners[(i + 1) % n]).Length < 1e-6) { Err(sh.Line, "Two corners of the polygon are at the same place."); return null; }
        var rises = new List<double>(n);
        for (var i = 0; i < n; i++)
        {
            if (through[i] is not { } p) { rises.Add(0); continue; }
            var (a, b) = (corners[i], corners[(i + 1) % n]);
            if (Math.Abs(Vec2.Cross(b - a, p - a)) < 1e-9) { Warn(sh.Line, "An arc's point lies on its chord: the side is straight."); rises.Add(0); continue; }
            if ((p - a).Length < 1e-6 || (p - b).Length < 1e-6) { Err(sh.Line, "An arc passes through a point between its two corners, not on one of them."); return null; }
            rises.Add(Math.Round(PathCurve.RiseThrough(a, b, p), 6));
        }
        if (n < 3 && rises.All(r => r == 0)) { Err(sh.Line, "A polygon has three corners or more."); return null; }
        var ring = new ShapeRing(corners, rises);
        if (!ArcOutline.Simple(ring.Points())) { Err(sh.Line, "The polygon's sides cross each other."); return null; }
        if (ring.Area < 1e-6) { Err(sh.Line, "The polygon has no area."); return null; }
        return ring.Hole ? ring.Reversed() : ring;
    }

    StoreyPlan Shaped(StoreyLayout s, List<(int Owner, ShapeRing Ring)> paints, List<(char Dir, long At, long From, long To, string Role, int Line)> lines)
    {
        var regions = LayoutShapes.Paint(paints);
        if (regions.Count == 0) Warn(s.Line, $"The storey {s.Name} has no spaces.");

        // The spaces present, in the programme's order: their rings, exact areas, a point inside.
        var spaces = new List<SpacePlan>();
        foreach (var (k, rings) in regions.OrderBy(x => x.Key))
        {
            var outers = rings.Where(r => !r.Hole).ToList();
            var area = rings.Sum(r => r.SignedArea);
            // A point well inside its largest part, clear of its walls.
            var big = outers.MaxBy(r => r.Area)!;
            var seed = LayoutShapes.WellInside([big, .. rings.Where(r => r.Hole && Polygon2.Contains(big.Points(), Polygon2.InteriorPoint(r.Points())))]);
            var boxes = outers.Select(r => { var q = r.Points(); return (Mm.Of(q.Min(p => p.X)), Mm.Of(q.Min(p => p.Y)), Mm.Of(q.Max(p => p.X)), Mm.Of(q.Max(p => p.Y))); }).ToList();
            var connected = outers.Count == 1;
            if (!connected) Warn(s.Line, $"„{Layout.Programme[k].Id}” on {s.Name} is in {outers.Count} separate parts.");
            spaces.Add(new SpacePlan(Layout.Programme[k], k, boxes, LayoutShapes.Loops(rings), area, new Pt(Mm.Of(seed.X), Mm.Of(seed.Y)), connected));
        }

        // The boundaries with their roles: the grid's defaults, then the edge statements in order.
        var index = Layout.Programme.Select((p, i) => (p.Id, i)).ToDictionary(x => x.Id, x => x.i);
        var edges = LayoutShapes.Boundaries(regions).Select(b => new ShapeEdge(b.A, b.B, b.Rise, b.Left, b.Right, ShapeRole(b.A, b.B, b.Rise, b.Left, b.Right), false)).ToList();
        foreach (var op in s.Ops)
        {
            var hit = 0;
            if (op is EdgeBetweenOp e)
            {
                var a = e.A == LayoutText.Outside ? -1 : index[e.A];
                var b = e.B == LayoutText.Outside ? -1 : index[e.B];
                for (var k = 0; k < edges.Count; k++)
                    if ((edges[k].Left == a && edges[k].Right == b) || (edges[k].Left == b && edges[k].Right == a)) { edges[k] = edges[k] with { Role = e.Role, Override = true }; hit++; }
                if (hit == 0) Warn(e.Line, $"{e.A} and {e.B} do not touch on {s.Name}: the edge is not used.");
            }
            else if (op is EdgeLineOp)
            {
                var l = lines.FirstOrDefault(x => x.Line == op.Line);
                if (l.Line == 0) continue;
                var (at, from, to) = (Mm.M(l.At), Mm.M(l.From), Mm.M(l.To));
                for (var k = 0; k < edges.Count; k++)
                {
                    var g = edges[k];
                    if (g.Rise != 0) continue;
                    var on = l.Dir == 'x'
                        ? Math.Abs(g.A.X - at) < 1e-6 && Math.Abs(g.B.X - at) < 1e-6 && Math.Min(g.A.Y, g.B.Y) >= from - 1e-6 && Math.Max(g.A.Y, g.B.Y) <= to + 1e-6
                        : Math.Abs(g.A.Y - at) < 1e-6 && Math.Abs(g.B.Y - at) < 1e-6 && Math.Min(g.A.X, g.B.X) >= from - 1e-6 && Math.Max(g.A.X, g.B.X) <= to + 1e-6;
                    if (on) { edges[k] = g with { Role = l.Role, Override = true }; hit++; }
                }
                if (hit == 0) Warn(op.Line, $"No boundary lies on that line on {s.Name}: the edge is not used.");
            }
        }
        var walls = LayoutShapes.Walls(s.Name, edges, IsInside, NameOf);
        var silhouette = LayoutShapes.Union(regions.Where(r => IsInside(r.Key)).Select(r => r.Value));
        var shape = new StoreyShape { Regions = regions, Edges = edges, Walls = walls, Silhouette = silhouette };
        return new StoreyPlan
        {
            Source = s, Xs = [], Ys = [], Owner = new int[0, 0], Spaces = spaces, Pieces = [], Runs = [], Shape = shape,
            Silhouette = new Silhouette(LayoutShapes.Loops(silhouette), silhouette.Sum(r => r.SignedArea), []),
        };
    }

    /// <summary>A boundary's role by default: between two rooms a partition (structural on an axis), a room's outer side the shell.</summary>
    string ShapeRole(Vec2 a, Vec2 b, double rise, int left, int right)
    {
        var (x, y) = (IsInside(left), IsInside(right));
        if (x && y)
        {
            var onAxis = rise == 0 && (
                (Math.Abs(a.X - b.X) < 1e-6 && AxesX.Any(ax => Math.Abs(Mm.M(ax.At) - a.X) < 1e-6)) ||
                (Math.Abs(a.Y - b.Y) < 1e-6 && AxesY.Any(ax => Math.Abs(Mm.M(ax.At) - a.Y) < 1e-6)));
            return onAxis ? SegmentRoles.Structural : SegmentRoles.Partition;
        }
        return x || y ? SegmentRoles.Shell : SegmentRoles.None;
    }

    /// <summary>A storey as rings: a shaped one's silhouette, a grid one's loops (straight).</summary>
    static List<ShapeRing> RingsOf(StoreyPlan s, Func<int, bool> which)
    {
        if (s.Shape is { } sh) return LayoutShapes.Union(sh.Regions.Where(r => which(r.Key)).Select(r => r.Value));
        var o = new List<IReadOnlyList<ShapeRing>>();
        foreach (var sp in s.Spaces.Where(x => which(x.Index)))
            o.Add([.. sp.Rects.Select(r => ShapeRing.Rect(Mm.M(r.X1), Mm.M(r.Y1), Mm.M(r.X2), Mm.M(r.Y2)))]);
        return LayoutShapes.Union(o);
    }

    /// <summary>Two storeys compared when either is shaped: the one below's rooms left uncovered (with the outdoor spaces over them), the one above's beyond.</summary>
    StoreyComparison CompareShaped(StoreyPlan below, StoreyPlan above)
    {
        var (b, a) = (RingsOf(below, IsInside), RingsOf(above, IsInside));
        var terraces = new List<(Loop, IReadOnlyList<string>)>();
        foreach (var t in Outers(LayoutShapes.Subtract(b, a)))
        {
            var outdoor = new SortedSet<string>(StringComparer.Ordinal);
            foreach (var sp in above.Spaces.Where(x => !SpaceKinds.Inside(x.Space.Kind)))
                if (LayoutShapes.Intersect(t, RingsOf(above, k => k == sp.Index)).Sum(r => r.SignedArea) > 1e-4) outdoor.Add(sp.Space.Id);
            terraces.Add((LayoutShapes.Loops(t).First(), [.. outdoor]));
        }
        var cantilevers = Outers(LayoutShapes.Subtract(a, b)).Select(t => LayoutShapes.Loops(t).First()).ToList();
        return new StoreyComparison(below.Name, terraces, cantilevers);
    }

    /// <summary>Each outline with its holes.</summary>
    static IEnumerable<List<ShapeRing>> Outers(List<ShapeRing> rings)
    {
        List<ShapeRing>? cur = null;
        foreach (var r in rings)
        {
            if (!r.Hole) { if (cur != null) yield return cur; cur = [r]; }
            else cur?.Add(r);
        }
        if (cur != null) yield return cur;
    }
}
