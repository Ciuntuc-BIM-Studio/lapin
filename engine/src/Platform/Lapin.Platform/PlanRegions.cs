using System.Text.Json.Nodes;
using Lapin.Drawing.Views;
using Lapin.Geometry;
using Lapin.Model;

namespace Lapin.Platform;

/// <summary>
/// Plan Regions (forum topics 414 &amp; 253, docs/plan-plan-regions.md):
/// a view-owned closed polygon inside a plan view (<c>IfcAnnotation</c>, <c>predefinedType: "PLANREGION"</c>)
/// with its own <c>cutHeight</c> and optional <c>viewRange</c>. Overlapping regions on the same view are refused.
/// </summary>
public static class PlanRegions
{
    public const string Class = "LapinPlanRegion";
    public const string PredefinedType = "PLANREGION";

    public static IReadOnlyList<Entity> Of(IModelView m, string viewId) =>
        m.OfClass(Class)
            .Where(e => e.Str("viewId") == viewId)
            .ToList();

    public static Vec2[] OutlineOf(Entity region)
    {
        if (region.Attrs["outline"] is not JsonArray arr) return [];
        var pts = new List<Vec2>(arr.Count);
        foreach (var n in arr)
            if (Args.TryPoint(n) is { } p) pts.Add(p);
        return pts.ToArray();
    }

    public static ResolvedRange RangeOf(IModelView m, Entity view, Entity region)
    {
        var storey = m.Get(view.Str("storeyId") ?? "");
        var elev = storey?.Num("elevation") ?? 0;
        var cut = region.NumOrNull("cutHeight") ?? view.NumOrNull("cutHeight") ?? Views.DefaultCut;
        var vr = ViewRange.From(region.Attrs["viewRange"]) ?? ViewRange.From(view.Attrs["viewRange"]);
        var levels = Spatial.Storeys(m).Select(s => s.Num("elevation")).ToList();
        return ViewRanges.Resolve(elev, cut, vr, levels);
    }

    public static ViewSpec SpecOf(IModelView m, Entity view, Entity region, bool hidden)
    {
        var r = RangeOf(m, view, region);
        var bands = ViewRanges.Bands(r);
        var up = view.Str("look") == "up";
        if (!up && !ViewStyles.Of(m, view).Overhead) bands = bands with { Above = 0 };
        return ViewSpec.Plan(r.Cut, bands, hidden, up);
    }

    public static bool PointInPolygon(Vec2 p, Vec2[] poly)
    {
        if (poly.Length < 3) return false;
        var inside = false;
        for (int i = 0, j = poly.Length - 1; i < poly.Length; j = i++)
        {
            var a = poly[i];
            var b = poly[j];
            if (((a.Y > p.Y) != (b.Y > p.Y)) &&
                p.X < (b.X - a.X) * (p.Y - a.Y) / (b.Y - a.Y + 1e-18) + a.X)
                inside = !inside;
        }
        return inside;
    }

    static bool SegmentsIntersect(Vec2 a, Vec2 b, Vec2 c, Vec2 d)
    {
        static double Cross(Vec2 u, Vec2 v, Vec2 w) => (v.X - u.X) * (w.Y - u.Y) - (v.Y - u.Y) * (w.X - u.X);
        var d1 = Cross(c, d, a);
        var d2 = Cross(c, d, b);
        var d3 = Cross(a, b, c);
        var d4 = Cross(a, b, d);
        return ((d1 > 1e-9 && d2 < -1e-9) || (d1 < -1e-9 && d2 > 1e-9)) &&
               ((d3 > 1e-9 && d4 < -1e-9) || (d3 < -1e-9 && d4 > 1e-9));
    }

    public static bool PolygonsOverlap(Vec2[] a, Vec2[] b)
    {
        if (a.Length < 3 || b.Length < 3) return false;
        foreach (var p in a) if (PointInPolygon(p, b)) return true;
        foreach (var p in b) if (PointInPolygon(p, a)) return true;
        for (var i = 0; i < a.Length; i++)
        {
            var a0 = a[i]; var a1 = a[(i + 1) % a.Length];
            for (var j = 0; j < b.Length; j++)
            {
                var b0 = b[j]; var b1 = b[(j + 1) % b.Length];
                if (SegmentsIntersect(a0, a1, b0, b1)) return true;
            }
        }
        return false;
    }

    /// <summary>Splits a segment <paramref name="a"/>→<paramref name="b"/> against polygon edges and returns sub-segments either inside or outside the polygon.</summary>
    static IEnumerable<(Vec2 A, Vec2 B)> SplitSegment(Vec2 a, Vec2 b, Vec2[] poly, bool keepInside)
    {
        var ts = new List<double> { 0.0, 1.0 };
        var dx = b.X - a.X;
        var dy = b.Y - a.Y;
        for (var i = 0; i < poly.Length; i++)
        {
            var c = poly[i];
            var d = poly[(i + 1) % poly.Length];
            var ex = d.X - c.X;
            var ey = d.Y - c.Y;
            var denom = dx * ey - dy * ex;
            if (Math.Abs(denom) < 1e-12) continue;
            var t = ((c.X - a.X) * ey - (c.Y - a.Y) * ex) / denom;
            var u = ((c.X - a.X) * dy - (c.Y - a.Y) * dx) / denom;
            if (t > 1e-7 && t < 1 - 1e-7 && u >= -1e-7 && u <= 1 + 1e-7)
                ts.Add(t);
        }
        ts.Sort();
        for (var i = 0; i + 1 < ts.Count; i++)
        {
            var t0 = ts[i]; var t1 = ts[i + 1];
            if (t1 - t0 < 1e-7) continue;
            var mid = new Vec2(a.X + dx * (0.5 * (t0 + t1)), a.Y + dy * (0.5 * (t0 + t1)));
            if (PointInPolygon(mid, poly) == keepInside)
                yield return (new Vec2(a.X + dx * t0, a.Y + dy * t0), new Vec2(a.X + dx * t1, a.Y + dy * t1));
        }
    }

    static Vec2 LoopCentroid(Vec2[] loop)
    {
        if (loop.Length == 0) return new Vec2(0, 0);
        double sx = 0, sy = 0;
        foreach (var p in loop) { sx += p.X; sy += p.Y; }
        return new Vec2(sx / loop.Length, sy / loop.Length);
    }

    /// <summary>Clips a <see cref="ViewDrawing"/> to keep geometry either inside or outside <paramref name="poly"/>.</summary>
    public static ViewDrawing Clip(ViewDrawing drawing, Vec2[] poly, bool keepInside)
    {
        var lines = new List<DLine>(drawing.Lines.Count);
        foreach (var l in drawing.Lines)
            foreach (var (sa, sb) in SplitSegment(l.A, l.B, poly, keepInside))
                lines.Add(l with { A = sa, B = sb });

        var cuts = new List<DPolygon>(drawing.Cuts.Count);
        foreach (var c in drawing.Cuts)
        {
            var kept = c.Loops.Where(lp => lp.Length >= 3 && PointInPolygon(LoopCentroid(lp), poly) == keepInside).ToList();
            if (kept.Count > 0) cuts.Add(c with { Loops = kept });
        }

        List<DLine>? outlines = null;
        if (drawing.Outlines is { Count: > 0 } os)
        {
            outlines = [];
            foreach (var l in os)
                foreach (var (sa, sb) in SplitSegment(l.A, l.B, poly, keepInside))
                    outlines.Add(l with { A = sa, B = sb });
        }

        return drawing with { Cuts = cuts, Lines = lines, Outlines = outlines };
    }

    static JsonArray OutlineToJson(Vec2[] pts)
    {
        var arr = new JsonArray();
        foreach (var p in pts) arr.Add((JsonNode)new JsonArray(Math.Round(p.X, 6), Math.Round(p.Y, 6)));
        return arr;
    }

    static Vec2[] ParseOutline(JsonNode? node)
    {
        if (node is not JsonArray arr || arr.Count < 3)
            throw new CommandException("A plan region needs a closed polygon outline with at least 3 points.");
        var pts = new List<Vec2>(arr.Count);
        foreach (var item in arr)
            pts.Add(Args.TryPoint(item) ?? throw new CommandException("Each outline point must be [x, y]."));
        return pts.ToArray();
    }

    public static void Register(IModuleRegistry r)
    {
        r.Command("view.addPlanRegion", "Add plan region", (ctx, a) =>
        {
            var viewId = (string?)a["viewId"] ?? throw new CommandException("view.addPlanRegion needs viewId.");
            var view = Views.Find(ctx.Model, viewId) ?? throw new CommandException("There is no such view.");
            if ((view.Str("kind") ?? "plan") != "plan") throw new CommandException("Plan regions only apply to plan views.");

            var outline = ParseOutline(a["outline"]);
            foreach (var existing in Of(ctx.Model, view.Id))
                if (PolygonsOverlap(outline, OutlineOf(existing)))
                    throw new CommandException("Plan regions on the same view may not overlap.");

            var attrs = new JsonObject
            {
                ["predefinedType"] = PredefinedType,
                ["viewId"] = view.Id,
                ["outline"] = OutlineToJson(outline),
            };
            if (Json.Number(a["cutHeight"]) is { } cut) attrs["cutHeight"] = cut;
            if (a["viewRange"] is JsonObject vr) attrs["viewRange"] = vr.DeepClone();

            var name = (string?)a["name"] ?? $"Plan Region {Of(ctx.Model, view.Id).Count + 1}";
            var entity = new Entity(ctx.NewId(), Class, name, attrs);
            ctx.Add(entity);
            var problems = ViewRanges.Problems(RangeOf(ctx.Model, view, entity));
            return new JsonObject
            {
                ["id"] = entity.Id,
                ["problems"] = new JsonArray(problems.Select(p => (JsonNode)p).ToArray()),
            };
        });

        r.Command("view.updatePlanRegion", "Update plan region", (ctx, a) =>
        {
            var id = (string?)a["id"] ?? throw new CommandException("view.updatePlanRegion needs id.");
            var existing = ctx.Model.Get(id) is { Class: Class } e
                ? e : throw new CommandException("There is no such plan region.");
            var viewId = existing.Str("viewId") ?? "";
            var view = Views.Find(ctx.Model, viewId) ?? throw new CommandException("The region's view is gone.");

            var attrs = existing.CloneAttrs();
            if (a["outline"] is not null)
            {
                var outline = ParseOutline(a["outline"]);
                foreach (var other in Of(ctx.Model, viewId))
                    if (other.Id != id && PolygonsOverlap(outline, OutlineOf(other)))
                        throw new CommandException("Plan regions on the same view may not overlap.");
                attrs["outline"] = OutlineToJson(outline);
            }
            if (Json.Number(a["cutHeight"]) is { } cut) attrs["cutHeight"] = cut;
            if (a["viewRange"] is JsonObject vr) attrs["viewRange"] = vr.DeepClone();
            var name = (string?)a["name"] ?? existing.Name;
            var next = existing.With(name: name, attrs: attrs);
            ctx.Replace(next);
            var problems = ViewRanges.Problems(RangeOf(ctx.Model, view, next));
            return new JsonObject
            {
                ["id"] = next.Id,
                ["problems"] = new JsonArray(problems.Select(p => (JsonNode)p).ToArray()),
            };
        });

        r.Command("view.removePlanRegion", "Remove plan region", (ctx, a) =>
        {
            var id = (string?)a["id"] ?? throw new CommandException("view.removePlanRegion needs id.");
            if (ctx.Model.Get(id) is not { Class: Class })
                throw new CommandException("There is no such plan region.");
            ctx.Remove(id);
            return null;
        });

        r.Query("view.planRegions", (q, a) =>
        {
            var viewId = (string?)a["viewId"] ?? "";
            var arr = new JsonArray();
            foreach (var rgn in Of(q.Model, viewId))
            {
                var o = new JsonObject
                {
                    ["id"] = rgn.Id,
                    ["name"] = rgn.Name,
                    ["viewId"] = viewId,
                    ["outline"] = rgn.Attrs["outline"]?.DeepClone(),
                };
                if (rgn.NumOrNull("cutHeight") is { } cut) o["cutHeight"] = cut;
                if (rgn.Attrs["viewRange"] is JsonObject vr) o["viewRange"] = vr.DeepClone();
                arr.Add((JsonNode)o);
            }
            return new JsonObject { ["regions"] = arr };
        });
    }
}
