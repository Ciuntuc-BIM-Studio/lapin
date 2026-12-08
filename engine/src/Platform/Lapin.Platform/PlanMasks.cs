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

    /// <summary>A mask's outline in the view's coordinates, with its box; its holes (a slab's opening, even-odd) when it has any.</summary>
    public sealed record Mask(Vec2[] Loop, Vec2 Min, Vec2 Max)
    {
        public Vec2[][]? Holes { get; init; }
        public Vec2[][] Rings => Holes is { Length: > 0 } h ? [Loop, .. h] : [Loop];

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
                    Polygon2.InsideIntervals(m.Rings, a, b, 0, 1, inside);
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
    /// The model a plan sees standing over a surface drawn under it (forum topic 421, item 8, decision 1771): a hardscape's paving
    /// hatch, a path's, a grading's lie on their top, and what the plan sees above that top within its range (a concrete slab over
    /// the paving, below the cut) hides them, as a face nearer the eye hides the edges behind it in the hidden-line drawing. The
    /// parts are those the plan draws by their bodies (<see cref="Generator.SymbolicInPlan"/> left out, as the drawing does), seen
    /// in its range (under the cut, above its bottom), wholly over the surface's top; each hides by its footprint, the outline of
    /// its faces turned down (a closed body's faces turned down cover what it stands over, its openings left open).
    /// </summary>
    public sealed class Over(IReadOnlyList<DrawPart> parts, ViewSpec spec)
    {
        readonly double _cut = spec.Frame.Origin.Z;
        List<(double Z0, Vec2 Min, Vec2 Max, Solid Solid)>? _seen;
        readonly Dictionary<Solid, List<Mask>> _footprints = new(ReferenceEqualityComparer.Instance);

        List<(double Z0, Vec2 Min, Vec2 Max, Solid Solid)> Seen()
        {
            if (_seen != null) return _seen;
            _seen = [];
            foreach (var p in parts)
            {
                if (!p.CutInPlan && Generator.SymbolicInPlan.Contains(p.Class) || p.Solid.Vertices.Length == 0) continue;
                double z0 = double.PositiveInfinity, z1 = double.NegativeInfinity;
                Vec2 lo = new(double.PositiveInfinity, double.PositiveInfinity), hi = new(double.NegativeInfinity, double.NegativeInfinity);
                foreach (var v in p.Solid.Vertices)
                {
                    z0 = Math.Min(z0, v.Z); z1 = Math.Max(z1, v.Z);
                    var q = spec.Frame.Map(v);
                    lo = new Vec2(Math.Min(lo.X, q.X), Math.Min(lo.Y, q.Y)); hi = new Vec2(Math.Max(hi.X, q.X), Math.Max(hi.Y, q.Y));
                }
                // Seen in the plan's range, as the drawing's own parts (Generator.Draw): under the cut, reaching above its bottom.
                if (z0 < _cut - 1e-9 && z1 > _cut - spec.Below - 1e-9) _seen.Add((z0, lo, hi, p.Solid));
            }
            return _seen;
        }

        List<Mask> Footprint(Solid s)
        {
            if (_footprints.TryGetValue(s, out var f)) return f;
            f = [];
            foreach (var face in s.Faces)
            {
                if (face.Normal.Z > -1e-6 || face.Outer.Length < 3) continue;
                var loop = face.Outer.Select(i => spec.Frame.Map(s.Vertices[i])).ToArray();
                if (Math.Abs(Polygon2.SignedArea(loop)) < 1e-10) continue;
                f.Add(Mask.Of(loop) with { Holes = face.Holes.Length == 0 ? null : [.. face.Holes.Select(h => h.Select(i => spec.Frame.Map(s.Vertices[i])).ToArray())] });
            }
            return _footprints[s] = f;
        }

        /// <summary>The footprints of what the plan sees wholly over <paramref name="top"/> (m) within the box (the view's coordinates).</summary>
        public List<Mask> Above(double top, Vec2 min, Vec2 max)
        {
            var o = new List<Mask>();
            foreach (var (z0, lo, hi, solid) in Seen())
                if (z0 >= top - 1e-3 && hi.X >= min.X && lo.X <= max.X && hi.Y >= min.Y && lo.Y <= max.Y) o.AddRange(Footprint(solid));
            return o;
        }

        /// <summary>
        /// The mark's lines with what the plan sees over its surface (<see cref="ViewMark.Top"/>) cut away; its native hatch
        /// (DXF) dropped when any is, so a DXF writes the lines that are left.
        /// </summary>
        public void Hide(ViewMark mk)
        {
            if (mk.Top is not { } top || mk.Lines.Count == 0) return;
            Vec2 lo = new(double.PositiveInfinity, double.PositiveInfinity), hi = new(double.NegativeInfinity, double.NegativeInfinity);
            foreach (var l in mk.Lines)
            {
                lo = new Vec2(Math.Min(lo.X, Math.Min(l.A.X, l.B.X)), Math.Min(lo.Y, Math.Min(l.A.Y, l.B.Y)));
                hi = new Vec2(Math.Max(hi.X, Math.Max(l.A.X, l.B.X)), Math.Max(hi.Y, Math.Max(l.A.Y, l.B.Y)));
            }
            var masks = Above(top, lo, hi);
            if (masks.Count == 0) return;
            var pen = new Pen("", null, 0, null, null);
            var kept = new List<(Vec2 A, Vec2 B, string Layer, double Width, string Color, double[]? Dash)>(mk.Lines.Count);
            var changed = false;
            foreach (var l in mk.Lines)
            {
                pen.Segments.Clear();
                pen.Segments.Add((l.A, l.B));
                Clip(pen, masks);
                if (pen.Segments.Count != 1 || pen.Segments[0] != (l.A, l.B)) changed = true;
                foreach (var (a, b) in pen.Segments) kept.Add((a, b, l.Layer, l.Width, l.Color, l.Dash));
            }
            if (!changed) return;
            mk.Lines.Clear();
            mk.Lines.AddRange(kept);
            mk.Hatches.Clear();
        }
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
