using Lapin.Drawing.Views;
using Lapin.Geometry;

namespace Lapin.Platform;

/// <summary>
/// The furniture's plan mask (forum topic 294): an element's plan item of kind <c>mask</c> is the closed outline of what it
/// stands on (a piece of furniture's, a sanitary fixture's), and a plan whose style says <c>furnitureMask</c> cuts away inside
/// it the lines drawn under the model: a room's floor finish hatch and pattern, the floors' surface hatch. Only lines are cut;
/// a room's colour fill stays under the piece (a type's own plan fill covers it). The plan, its sheets, the PDF and DXF draw
/// what the engine draws, so they all agree.
/// </summary>
public static class PlanMasks
{
    /// <summary>The kind of plan item a mask is.</summary>
    public const string Kind = "mask";

    /// <summary>A mask's outline in the view's coordinates, with its box.</summary>
    public sealed record Mask(Vec2[] Loop, Vec2 Min, Vec2 Max)
    {
        public static Mask Of(Vec2[] loop) =>
            new(loop, new Vec2(loop.Min(p => p.X), loop.Min(p => p.Y)), new Vec2(loop.Max(p => p.X), loop.Max(p => p.Y)));
    }

    /// <summary>The pen's lines with what lies inside any of the masks cut away (their union: overlapping masks cut once).</summary>
    public static void Clip(Pen pen, IReadOnlyList<Mask> masks)
    {
        if (masks.Count == 0 || pen.Segments.Count == 0) return;
        var kept = new List<(Vec2 A, Vec2 B)>(pen.Segments.Count);
        var changed = false;
        var inside = new List<(double, double)>();
        foreach (var (a, b) in pen.Segments)
        {
            inside.Clear();
            double x0 = Math.Min(a.X, b.X), x1 = Math.Max(a.X, b.X), y0 = Math.Min(a.Y, b.Y), y1 = Math.Max(a.Y, b.Y);
            foreach (var m in masks)
                if (x1 >= m.Min.X && x0 <= m.Max.X && y1 >= m.Min.Y && y0 <= m.Max.Y)
                    Polygon2.InsideIntervals([m.Loop], a, b, 0, 1, inside);
            if (inside.Count == 0) { kept.Add((a, b)); continue; }
            changed = true;
            var d = b - a;
            foreach (var (t0, t1) in Polygon2.Outside([.. inside]))
                if (t1 - t0 > 1e-9) kept.Add((a + d * t0, a + d * t1));
        }
        if (!changed) return;
        pen.Segments.Clear();
        pen.Segments.AddRange(kept);
    }

    /// <summary>
    /// The mask of a piece drawn by these plan items: its outer closed symbol when one holds all its symbol's points (a bed's,
    /// a corner sofa's, a basin's), else the hull of the points (a chair drawn as its seat and back); none when it draws no
    /// symbol of its own at the cut (a wall cabinet drawn overhead only).
    /// </summary>
    public static Vec2[]? Outline(IReadOnlyList<PlanItem> items, string symbolKind = "symbol")
    {
        var symbols = items.Where(i => i.Kind == symbolKind && i.Points.Count >= 2).ToList();
        if (symbols.Count == 0) return null;
        var pts = symbols.SelectMany(i => i.Points).ToList();
        var outer = symbols.Where(i => i.Points.Count >= 3 && (i.Closed || (i.Points[0] - i.Points[^1]).Length < 1e-9))
            .Select(i => i.Points.ToArray()).OrderByDescending(l => Math.Abs(Polygon2.SignedArea(l))).FirstOrDefault();
        if (outer != null && Math.Abs(Polygon2.SignedArea(outer)) > 1e-6 && pts.All(p => Polygon2.Contains(outer, p, 1e-6)))
            return (outer[0] - outer[^1]).Length < 1e-9 ? outer[..^1] : outer;
        var hull = Polygon2.ConvexHull(pts);
        return hull.Length >= 3 && Math.Abs(Polygon2.SignedArea(hull)) > 1e-6 ? hull : null;
    }
}
