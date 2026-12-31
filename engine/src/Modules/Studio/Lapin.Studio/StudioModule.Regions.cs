using System.Text.Json.Nodes;
using Lapin.Drafting.Cad;
using Lapin.Geometry;
using Lapin.Model;
using Lapin.Platform;

namespace Lapin.Studio;

/// <summary>
/// Closed regions of 2D outlines (docs/plan-direct-3d-modelling.md, stage 3, decision 3221): what a click inside lines drawn
/// on a plan or a reference plane picks in 3D, for Push/Pull and DME to extrude into a new solid (<c>studio.extrudeNew</c>).
/// </summary>
public sealed partial class StudioModule
{
    /// <summary>
    /// The closed region round a point among the 2D outlines drafted on a view (a plan, a reference plane or an elevation;
    /// decision 3221): <c>{viewId, point: [x, y, z]}</c> or <c>{viewId, ray: {origin, dir}}</c> (where the ray meets the
    /// view's plane). The drafts' lines, arcs and shapes are one planar graph, so a rectangle is a region and a line drawn
    /// through it splits it in two; the closed loops inside the region that touch nothing are its holes. Answers
    /// <c>{outline, holes, normal, viewId, storeyId, area}</c> in the model, or null when no outline closes round the point.
    /// </summary>
    static JsonNode? RegionAt(IModelView m, JsonObject a)
    {
        if (Views.Find(m, (string?)a["viewId"] ?? "") is not { } view || view.Str("kind") is "3d" or "section") return null;
        if (Sketches.PlaneOf(m, view) is not { } plane) return null;
        var normal = plane.Normal.Normalized();
        Vec3 at;
        if (Features.P(a["point"]) is { } p) at = p;
        else if (a["ray"] is JsonObject ray && Features.P(ray["origin"]) is { } o && Features.P(ray["dir"]) is { } dir)
        {
            var den = Vec3.Dot(dir, normal);
            if (Math.Abs(den) < 1e-9) return null;
            var t = Vec3.Dot(plane.Origin - o, normal) / den;
            if (t < 0) return null;
            at = o + dir * t;
        }
        else return null;
        Vec2 L(Vec3 q) => new(Vec3.Dot(q - plane.Origin, plane.Right), Vec3.Dot(q - plane.Origin, plane.Up));
        var pt = L(at);
        // Every drafted line, arc and shape on the view, flat (a DXF's 3D linework, at its heights, bounds nothing here).
        var all = new List<(Vec2 A, Vec2 B)>();
        foreach (var dr in Drafts.On(m, view.Id))
        {
            if (dr.Attrs["heights"] != null || Drafts.ShapeOf(dr) is not { } sh) continue;
            foreach (var run in Drafts.Flatten(sh)) for (var i = 0; i + 1 < run.Count; i++) all.Add((run[i], run[i + 1]));
        }
        if (all.Count == 0) return null;
        var found = RegionIn(all, pt);
        if (found is not var (region, holes)) return null;
        static JsonArray Pts(IEnumerable<Vec3> l) => new(l.Select(q => (JsonNode)new JsonArray(q.X, q.Y, q.Z)).ToArray());
        return new JsonObject
        {
            ["outline"] = Pts(region.Select(plane.World)),
            ["holes"] = new JsonArray(holes.Select(h => (JsonNode)Pts(h.Select(plane.World))).ToArray()),
            ["normal"] = new JsonArray(normal.X, normal.Y, normal.Z),
            ["viewId"] = view.Id, ["storeyId"] = plane.StoreyId,
            ["area"] = Math.Abs(Polygon2.SignedArea(region)) - holes.Sum(h => Math.Abs(Polygon2.SignedArea(h))),
        };
    }

    /// <summary>
    /// The smallest region of the segments' planar graph round a point, with its holes (the outermost closed loops strictly
    /// inside it). A big drawing is not walked whole: the segments meeting a window round the point are tried, the window
    /// growing four times until a region lies wholly inside it (then every segment that could cut it was in the window).
    /// </summary>
    internal static (List<Vec2> Region, List<List<Vec2>> Holes)? RegionIn(IReadOnlyList<(Vec2 A, Vec2 B)> all, Vec2 p)
    {
        var (lo, hi) = (new Vec2(all.Min(s => Math.Min(s.A.X, s.B.X)), all.Min(s => Math.Min(s.A.Y, s.B.Y))), new Vec2(all.Max(s => Math.Max(s.A.X, s.B.X)), all.Max(s => Math.Max(s.A.Y, s.B.Y))));
        if (p.X < lo.X || p.Y < lo.Y || p.X > hi.X || p.Y > hi.Y) return null;
        var span = Math.Max(hi.X - lo.X, hi.Y - lo.Y);
        for (var w = 2.0; ; w *= 4)
        {
            var whole = w >= span;
            var segs = whole ? all : all.Where(s => Math.Max(s.A.X, s.B.X) >= p.X - w && Math.Min(s.A.X, s.B.X) <= p.X + w && Math.Max(s.A.Y, s.B.Y) >= p.Y - w && Math.Min(s.A.Y, s.B.Y) <= p.Y + w).ToList();
            var loops = SketchRegions.Regions(segs);
            var region = loops.Where(r => Polygon2.Contains(r, p)).OrderBy(r => Math.Abs(Polygon2.SignedArea(r))).FirstOrDefault();
            if (region != null && (whole || region.All(q => Math.Abs(q.X - p.X) < w && Math.Abs(q.Y - p.Y) < w)))
            {
                return (region, IslandsOf(loops, region));
            }
            if (whole) return null;
        }
    }

    /// <summary>The holes of a region among the graph's loops: the outermost loops strictly inside it (touching nothing of its outline).</summary>
    internal static List<List<Vec2>> IslandsOf(IReadOnlyList<List<Vec2>> loops, List<Vec2> region)
    {
        bool Within(IReadOnlyList<Vec2> loop) => loop != region && loop.All(q => Polygon2.Contains(region, q) && region.Select((c, i) => Geo.NearestOnSegment(q, c, region[(i + 1) % region.Count]).Dist).Min() > 1e-6);
        var islands = loops.Where(Within).ToList();
        return islands.Where(c => !islands.Any(o => o != c && Math.Abs(Polygon2.SignedArea(o)) > Math.Abs(Polygon2.SignedArea(c)) && c.All(q => Polygon2.Contains(o, q)))).ToList();
    }
}
