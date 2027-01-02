using System.Text.Json.Nodes;
using Lapin.Geometry;
using Lapin.Model;
using Lapin.Platform;

namespace Lapin.Civil;

/// <summary>
/// A terrain moved, turned, mirrored or copied (GitHub #208: moved, a terrain of contours stretched a border back to where it
/// was): the platform carries its survey <c>points</c>; everything else a terrain holds in plan goes with them: its breaklines
/// (the contours it was made of), the ground as surveyed before the brush, its boundary and parcel (and their arcs), its brush
/// strokes, spot levels, slope tags, subregions, the cage's controls and an outline's own vertices. Mirrored, its outlines keep
/// their arcs on the same side of the ground and its triangles keep facing up. A copy is not the terrain its contours were
/// converted into: converting them again rebuilds the original, not the copy.
/// </summary>
public sealed class TerrainPlacement : IElementPlacement
{
    public bool Handles(Entity e) => Terrains.IsTerrain(e);

    public void Transform(ICommandContext ctx, Entity e, Placement2D t, IReadOnlySet<string> moving)
    {
        // The platform's move (its pads and paths, what voids it, go with it), then the terrain's own attributes as a whole.
        Placement.Own(ctx, e, t, moving);
        if (ctx.Model.Get(e.Id) is { } now) ctx.Replace(now.With(attrs: Carry(e, t)));
    }

    public string? Copy(ICommandContext ctx, Entity e, Placement2D t)
    {
        var id = Placement.DeepCopy(ctx, e, t);
        if (ctx.Model.Get(id) is not { } copy) return id;
        var attrs = Carry(e, t);
        attrs.Remove(TerrainFromContours.FromKey);
        ctx.Replace(copy.With(attrs: attrs));
        return id;
    }

    public JsonObject? Carried(IModelView m, Entity e, Placement2D t) => Carry(e, t);

    /// <summary>The terrain's attributes carried by <paramref name="t"/>: the platform's, and the terrain's own in plan.</summary>
    public static JsonObject Carry(Entity e, Placement2D t)
    {
        var a = Placement.Carry(e, t);
        JsonArray P(Vec2 p) => new(p.X, p.Y);
        // A point [x, y, …]: its x and y carried, what follows (a height, a datum) kept.
        JsonNode Point(JsonNode? n)
        {
            if (n is not JsonArray { Count: >= 2 } p || Json.Number(p[0]) is not { } x || Json.Number(p[1]) is not { } y) return n!.DeepClone();
            var q = t.Point(new Vec2(x, y));
            var o = new JsonArray(q.X, q.Y);
            for (var i = 2; i < p.Count; i++) o.Add(p[i]?.DeepClone());
            return o;
        }
        JsonArray Points(JsonArray list) => new([.. list.Select(Point)]);
        foreach (var k in new[] { "breaklines" })
            if (a[k] is JsonArray lines) a[k] = new JsonArray([.. lines.Select(l => l is JsonArray pts ? (JsonNode)Points(pts) : l!.DeepClone())]);
        foreach (var k in new[] { "existingPoints", "spots", Cage.Key, TerrainOutlines.OwnKey })
            if (a[k] is JsonArray pts) a[k] = Points(pts);
        // The points it was surveyed by, on and off (SurveyPoints).
        if (a[SurveyPoints.Key] is JsonArray surveyed)
            foreach (var s in surveyed.OfType<JsonObject>()) if (s["at"] is JsonArray) s["at"] = Point(s["at"]);
        // Slope tags: [x, y], or a grade line [x1, y1, x2, y2].
        if (a["slopes"] is JsonArray slopes)
            a["slopes"] = new JsonArray([.. slopes.Select(s =>
            {
                if (s is not JsonArray v || v.Count is not (2 or 4) || v.Any(x => Json.Number(x) == null)) return s!.DeepClone();
                var p1 = t.Point(new Vec2(Json.Number(v[0])!.Value, Json.Number(v[1])!.Value));
                if (v.Count == 2) return (JsonNode)P(p1);
                var p2 = t.Point(new Vec2(Json.Number(v[2])!.Value, Json.Number(v[3])!.Value));
                return new JsonArray(p1.X, p1.Y, p2.X, p2.Y);
            })]);
        // Brush strokes: their centres.
        if (a["sculpts"] is JsonArray sculpts)
            foreach (var s in sculpts.OfType<JsonObject>())
                if (Json.Number(s["x"]) is { } x && Json.Number(s["y"]) is { } y)
                {
                    var q = t.Point(new Vec2(x, y));
                    (s["x"], s["y"]) = (q.X, q.Y);
                }
        // The outlines: their corners, and mirrored, run back with their arcs as a floor's contour is (Placement.Carry).
        Outline(a, Terrains.BoundaryKey, Terrains.BoundaryArcs, t);
        Outline(a, "parcel", Terrains.ParcelArcs, t);
        if (a["subregions"] is JsonArray subregions)
            foreach (var sr in subregions.OfType<JsonObject>()) Outline(sr, "contour", "arcs", t);
        // Mirrored, its triangles run the other way round so they still face up.
        if (t.Mirrored)
            foreach (var k in new[] { "faces", "existingFaces" })
                if (a[k] is JsonArray faces)
                    a[k] = new JsonArray([.. faces.Select(f => f is JsonArray { Count: 3 } v ? new JsonArray(v[0]?.DeepClone(), v[2]?.DeepClone(), v[1]?.DeepClone()) : f!.DeepClone())]);
        return a;
    }

    static void Outline(JsonObject o, string key, string arcsKey, Placement2D t)
    {
        if (o[key] is not JsonArray c) return;
        var pts = c.OfType<JsonArray>().Select(p => t.Point(Args.PointOf(p))).ToList();
        if (t.Mirrored) pts.Reverse();
        o[key] = Terrains.ContourJson(pts);
        if (t.Mirrored && ArcOutline.Rises(o[arcsKey], pts.Count) is { } rises) ArcOutline.Write(o, ArcOutline.Reversed(rises)!.Select(r => -r).ToList(), arcsKey);
    }
}
