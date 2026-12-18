using System.Text.Json.Nodes;
using Lapin.Drawing;
using Lapin.Drawing.Views;
using Lapin.Geometry;
using Lapin.Model;
using Lapin.Platform;

namespace Lapin.Architecture.Roofs;

/// <summary>
/// A roof plan's slope arrows (forum topic 367, decision 1100; docs/plan-roof-drawings.md, stage 1): in a plan that looks down on
/// a roof (its body drawn seen from above, <see cref="PlanRoofs"/>), an arrow down each roof plane with its pitch in degrees, and
/// along each gutter that falls an arrow towards its downpipe with its fall; on a flat roof with falls, an arrow down each of their planes with the grade (decision 1153). Drawn as the floors' fall arrows are
/// (<see cref="FloorSlopes.SlopeArrow"/>), at 1:<see cref="Scale"/> and larger; picked with the roof. A view turns them off (its
/// style's <c>slopeArrows</c>, decision 1188) for slope tags that move, hide and delete as any annotation (forum topic 367, post 3).
/// </summary>
public static class RoofPlanMarks
{
    /// <summary>The smallest scale (its denominator) a roof plan's slope arrows are drawn at: 1:200, a roof plan's usual scale and larger.</summary>
    public const double Scale = 200;

    public static IEnumerable<ViewMark> Marks(ViewContext c)
    {
        if (c.Kind != "plan" || c.Scale > Scale + 1e-9) yield break;
        // The planes' arrows turned off in the view (its style's slopeArrows, decision 1188): its slope tags are the user's, placed by
        // hand or by Tag by Category; the gutters' falls stay.
        var pitches = ViewStyles.Of(c.Model, c.View).SlopeArrows;
        // The roofs the drawing sees from above: those it drew, wholly under its cut and reaching into its range (PlanRoofs).
        if (PlanRoofs.LookingDown(c.Model, c.View) is not { } down || c.Geometry == null) yield break;
        var drawn = c.Drawing.Lines.Select(l => l.Element).ToHashSet();
        var text = Standards.ResolveText(c.Book, new JsonObject());
        foreach (var roof in c.Model.OfClass(IfcClass.Roof))
        {
            if (!drawn.Contains(roof.Id) || StoredBodies.Has(roof) || c.Geometry(roof.Id) is not { } g || !PlanRoofs.SeenFromAbove(g, down.Cut, down.Bottom)) continue;
            if (Roof.Resolve(roof, c.Model) is not { } r) continue;
            if (r.Flat)
            {
                // A flat roof's falls (decision 1153): an arrow down each of their planes with the grade.
                if (!pitches || RoofFalls.Solve(r) is not { } falls) continue;
                var fm = new ViewMark(roof.Id);
                FallsArrows(fm, falls, c, text);
                if (fm.Lines.Count > 0) yield return fm;
                continue;
            }
            RoofShape? shape;
            try { shape = Roof.Solve(r).Shape; } catch (Exception) { continue; }
            if (shape == null) continue;
            var mk = new ViewMark(roof.Id);
            if (!r.Barrel && pitches) PitchArrows(mk, shape, c, text);
            GutterArrows(mk, c.Model, r, shape, c, text);
            if (mk.Lines.Count > 0) yield return mk;
        }
    }

    /// <summary>A pitch as a roof plan writes it by default: 30°, 27.5°.</summary>
    public static string PitchText(double degrees) => SlopeNotation.Text(degrees, (string?)null);

    /// <summary>A pitch in the project's notation (decision PLACEHOLDER-ROOFNOT): 30°, 57.7 %, 1:1.73, 6.9:12, 30° (57.7 %).</summary>
    public static string PitchText(double degrees, StyleBook? book) => SlopeNotation.Text(degrees, book);

    /// <summary>An arrow down each plane, at its middle, its pitch beside it; planes too small on paper for one go without.</summary>
    static void PitchArrows(ViewMark mk, RoofShape shape, ViewContext c, TextStyle text)
    {
        var mm = c.Mm;
        var len = 7.0 * mm;
        foreach (var plane in shape.Planes)
        {
            var pts = plane.Points;
            if (pts.Count < 3) continue;
            var plan = pts.Select(q => q.Xy).ToList();
            var area = Math.Abs(Polygon2.SignedArea(plan));
            if (area < (12 * mm) * (12 * mm)) continue;
            if (Gradient(pts) is not var (gx, gy) || Math.Sqrt(gx * gx + gy * gy) is var grade && grade < 1e-4) continue;
            var down = new Vec2(-gx, -gy) * (1 / grade);
            var mid = Polygon2.Centroid(plan);
            var deg = Math.Atan(grade) * 180 / Math.PI;
            var (a, b) = (c.Map(mid - down * (len * 0.5)), c.Map(mid + down * (len * 0.5)));
            FloorSlopes.SlopeArrow(mk, a, b, mm, PitchText(deg, c.Book), text.Height, text.Font);
        }
    }

    /// <summary>An arrow down each plane of a flat roof's falls, at its middle, the grade beside it (2 %); planes too small on paper go without.</summary>
    static void FallsArrows(ViewMark mk, RoofFalls.Surface falls, ViewContext c, TextStyle text)
    {
        var mm = c.Mm;
        var len = 7.0 * mm;
        var label = RoofFalls.GradeText(falls.Spec.Grade);
        foreach (var plane in falls.Planes)
        {
            var plan = plane.Points.Select(q => q.Xy).ToList();
            if (plan.Count < 3 || Math.Abs(Polygon2.SignedArea(plan)) < (12 * mm) * (12 * mm)) continue;
            if (Gradient(plane.Points) is not var (gx, gy) || Math.Sqrt(gx * gx + gy * gy) is var g && g < 1e-6) continue;
            var down = new Vec2(-gx, -gy) * (1 / g);
            var mid = Polygon2.Centroid(plan);
            FloorSlopes.SlopeArrow(mk, c.Map(mid - down * (len * 0.5)), c.Map(mid + down * (len * 0.5)), mm, label, text.Height, text.Font);
        }
    }

    /// <summary>The plane's gradient (dz/dx, dz/dy) from its three points farthest apart; null when they lie in a line.</summary>
    static (double Gx, double Gy)? Gradient(IReadOnlyList<Vec3> pts)
    {
        var p0 = pts[0];
        var p1 = pts.MaxBy(q => (q - p0).Length)!;
        var p2 = pts.MaxBy(q => Math.Abs(Vec2.Cross(p1.Xy - p0.Xy, q.Xy - p0.Xy)))!;
        var det = Vec2.Cross(p1.Xy - p0.Xy, p2.Xy - p0.Xy);
        if (Math.Abs(det) < 1e-9) return null;
        var (u, v) = (p1 - p0, p2 - p0);
        var gx = (u.Z * v.Y - v.Z * u.Y) / det;
        var gy = (v.Z * u.X - u.Z * v.X) / det;
        return (gx, gy);
    }

    /// <summary>
    /// Along each gutter that falls (the roof's <c>gutterFall</c>), an arrow from each high point towards the downpipe it drains
    /// to, beside the gutter on its outer side, with the fall written as a grade.
    /// </summary>
    static void GutterArrows(ViewMark mk, IModelView m, Roof.Resolved r, RoofShape shape, ViewContext c, TextStyle text)
    {
        var spec = Drainage.Spec.Of(r.Roof);
        if (spec.Fall <= 0) return;
        var gutters = RoofParts.Gutters(r, shape);
        if (gutters.Count == 0) return;
        var outlets = Drainage.Outlets(m, r, gutters);
        if (outlets.Count == 0) return;
        var places = Drainage.RunPlaces(gutters, r, outlets.Select(x => (x.Gutter, x.Station)));
        var mm = c.Mm;
        var len = 7.0 * mm;
        var label = FloorSlopes.GradeText(spec.Fall);
        foreach (var run in Drainage.Runs(gutters, r))
        {
            var place = places[run[0]];
            var os = place.Outlets.OrderBy(x => x).ToList();
            if (os.Count == 0) continue;
            // A station along the run: the point on its gutter, and that gutter's way along and out.
            (Vec2 At, Vec2 Along, Vec2 Out) On(double s)
            {
                foreach (var gi in run)
                {
                    var g = gutters[gi];
                    var start = places[gi].Start;
                    if (s <= start + g.Length + 1e-9 || gi == run[^1])
                    {
                        var along = (g.B - g.A).Xy.Normalized();
                        return (g.A.Xy + along * Math.Clamp(s - start, 0, g.Length), along, g.Out);
                    }
                }
                return (gutters[run[0]].A.Xy, (gutters[run[0]].B - gutters[run[0]].A).Xy.Normalized(), gutters[run[0]].Out);
            }
            void Arrow(double from, double to)
            {
                // Only a stretch long enough on paper for its arrow and its words.
                if (Math.Abs(to - from) < 2 * len) return;
                var (at, along, outward) = On((from + to) / 2);
                var dir = to > from ? along : -along;
                var mid = at + outward * (spec.R + 3 * mm);
                FloorSlopes.SlopeArrow(mk, c.Map(mid - dir * (len * 0.5)), c.Map(mid + dir * (len * 0.5)), mm, label, text.Height, text.Font);
            }
            for (var i = 0; i < os.Count; i++)
            {
                var before = i == 0 ? 0 : (os[i - 1] + os[i]) / 2;
                var after = i == os.Count - 1 ? place.Length : (os[i] + os[i + 1]) / 2;
                Arrow(before, os[i]);
                Arrow(after, os[i]);
            }
        }
    }
}
