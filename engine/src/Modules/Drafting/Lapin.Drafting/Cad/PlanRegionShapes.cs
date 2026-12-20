using System.Text.Json.Nodes;
using Lapin.Geometry;
using Lapin.Model;
using Lapin.Platform;

namespace Lapin.Drafting.Cad;

/// <summary>
/// A plan region from a drafted shape (docs/plan-plan-regions.md R2, decision 1661): a closed polyline (its arcs kept as arcs),
/// a rectangle, a circle, a whole ellipse or a closed spline on the plan gives the region its outline; the shape stays, or is
/// removed in the same step (the bar's tick).
/// </summary>
public static class PlanRegionShapes
{
    /// <summary>A closed shape's outline as a region keeps it: its corners and its edges' rises (a polyline's bulges, a circle's quarters); a curve with no arcs of its own in chords by the one rule. Null for an open shape.</summary>
    public static (List<Vec2> Corners, double[]? Rises)? OutlineOf(Shape? s)
    {
        switch (s)
        {
            case Polyline { Closed: true } p when p.Pts.Count >= 3 || p.HasArcs:
            {
                // A bulge is tan(¼ of the arc's turn), positive anticlockwise: the arc to the right of the side; a rise is its
                // height off the chord, positive to the left.
                double[]? rises = p.HasArcs ? [.. Enumerable.Range(0, p.Pts.Count).Select(i => -p.BulgeOf(i) * (p.Pts[(i + 1) % p.Pts.Count] - p.Pts[i]).Length / 2)] : null;
                return ([.. p.Pts], rises);
            }
            case Circle c:
            {
                var (pts, rises) = ArcOutline.Circle(c.C, c.R);
                return (pts, rises);
            }
        }
        return Drafts.LoopOf(s) is { Count: >= 3 } loop ? ([.. loop], null) : null;
    }

    public static void Register(IModuleRegistry r)
    {
        // A plan region from a drafted closed shape: {id} or {viewId, at: [x, y]} (the smallest closed shape round the point), remove?:
        // the shape deleted in the same step; cutHeight?, top?, bottom?, depth?, viewRange?, name? as view.addPlanRegion.
        r.Command("planRegionFromShape", "Plan region", (ctx, a) =>
        {
            Entity shape;
            if ((string?)a["id"] is { } id)
                shape = ctx.Model.Get(id) is { Class: IfcClass.Annotation } e && e.PredefinedType == Drafts.Predefined ? e : throw new CommandException("Not a drafted shape: pick a closed polyline, a rectangle or a circle.");
            else
            {
                var viewId = (string?)a["viewId"] ?? throw new CommandException("Which view?");
                var at = Args.Point(a["at"], "point inside the shape");
                shape = Drafts.On(ctx.Model, viewId).Select(e => (Shape: e, Loop: Drafts.LoopOf(Drafts.ShapeOf(e))))
                    .Where(x => x.Loop is { Count: >= 3 } l && Polygon2.Contains(l, at))
                    .OrderBy(x => Math.Abs(Polygon2.SignedArea(x.Loop!))).FirstOrDefault().Shape ?? throw new CommandException("There is no closed shape round that point: click inside a closed polyline, a rectangle or a circle.");
            }
            var outline = OutlineOf(Drafts.ShapeOf(shape)) ?? throw new CommandException("Not a closed shape: draw the region's outline as a closed polyline, a rectangle or a circle.");
            var region = PlanRegions.Add(ctx, shape.Str("viewId") ?? "", ArcOutline.Check(outline.Corners, outline.Rises, "A plan region"), a);
            if (a["remove"] is JsonValue rv && rv.TryGetValue<bool>(out var remove) && remove) ctx.Remove(shape.Id);
            return new JsonObject { ["id"] = region.Id, ["name"] = region.Name };
        });
    }
}
