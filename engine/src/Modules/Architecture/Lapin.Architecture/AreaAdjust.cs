using System.Text.Json.Nodes;
using Lapin.Drawing.Hatch;
using Lapin.Geometry;
using Lapin.Model;
using Lapin.Platform;

namespace Lapin.Architecture;

/// <summary>A region added to an area (a cantilever that counts) or taken out of it (a void, a shaft), drawn over its outline.</summary>
public sealed record AreaAdjustment(string Op, IReadOnlyList<Vec2> Contour);

/// <summary>
/// Area plans, stage 3, R4 (forum topic 385 post 6, Leo9idas): manual adjustments on top of the automatic outline. An area
/// keeps its outline (found from the walls, or drawn) and a list of regions added or subtracted (<c>adjust</c>); its final
/// outline is the automatic one with the added regions and without the subtracted ones, worked out on every ask, so a found
/// area still follows its walls. Reset to automatic drops the regions. The tag, the schedule and the legend say an area is
/// adjusted (its automatic area, the adjustment, the final), and an adjustment that no longer touches the outline (the walls
/// moved under it) flags the area as a lost outline does.
/// </summary>
public static partial class AreaPlans
{
    public const string AdjustKey = "adjust";
    public static readonly string[] AdjustOps = ["add", "subtract"];

    /// <summary>An area as it is measured: its final outline (with its islands), its automatic area, whether it is adjusted, whether an adjustment misses it.</summary>
    public sealed record Shape(Rooms.Outline Final, double Automatic, bool Adjusted, bool Flagged)
    {
        public double Adjustment => Final.NetArea - Automatic;
    }

    public static IReadOnlyList<AreaAdjustment> Adjustments(Entity area) =>
        (area.Attrs[AdjustKey] as JsonArray)?.OfType<JsonObject>()
            .Select(o => (string?)o["op"] is { } op && AdjustOps.Contains(op) && Args.StoredPoints(o["contour"]) is { Count: >= 3 } pts ? new AreaAdjustment(op, pts) : null)
            .OfType<AreaAdjustment>().ToList() ?? [];

    static IReadOnlyList<IReadOnlyList<Vec2>> One(IReadOnlyList<Vec2> loop) => [loop];

    /// <summary>
    /// The outline with the regions added and without those subtracted (a region taken out inside it an island), the largest
    /// piece when a cut splits it; null when nothing is left. Flagged when a region does not touch the outline.
    /// </summary>
    public static (Rooms.Outline? Final, bool Flagged) Apply(IReadOnlyList<Vec2> outer, IReadOnlyList<AreaAdjustment> adjustments)
    {
        var adds = adjustments.Where(a => a.Op == "add").Select(a => a.Contour).ToList();
        var subs = adjustments.Where(a => a.Op == "subtract").Select(a => a.Contour).ToList();
        if (adds.Count == 0 && subs.Count == 0) return (new Rooms.Outline(outer, [], false), false);
        var flagged = false;
        // The union: the outer loops round the outline and the regions added (one loop when every region touches it).
        List<IReadOnlyList<Vec2>> union = [outer];
        if (adds.Count > 0)
        {
            var fs = FreeSpace.Of(adds.Prepend(outer).Select(One));
            union = fs.Loops.Where(l => Polygon2.SignedArea(l) < 0).ToList();
            if (union.Count == 0) return (null, true);
            flagged |= union.Count > 1;
        }
        if (subs.Count == 0)
        {
            var biggest = union.MaxBy(l => Math.Abs(Polygon2.SignedArea(l)))!;
            return (new Rooms.Outline(Polygon2.EnsureCcw(biggest).ToList(), [], false), flagged);
        }
        foreach (var s in subs) flagged |= !union.Any(u => Overlap(u, s));
        // What is left: free space between the material of a box round everything less the union, and the regions taken out.
        var pts = union.SelectMany(l => l).Concat(subs.SelectMany(l => l)).ToList();
        var (x0, y0, x1, y1) = (pts.Min(p => p.X) - 1, pts.Min(p => p.Y) - 1, pts.Max(p => p.X) + 1, pts.Max(p => p.Y) + 1);
        IReadOnlyList<Vec2> box = [new(x0, y0), new(x1, y0), new(x1, y1), new(x0, y1)];
        var areas = new List<IReadOnlyList<IReadOnlyList<Vec2>>> { (IReadOnlyList<IReadOnlyList<Vec2>>)[box, .. union] };
        areas.AddRange(subs.Select(One));
        var left = FreeSpace.Of(areas);
        FreeRegion? best = null;
        foreach (var l in left.Loops.Where(l => Polygon2.SignedArea(l) > 0))
        {
            var (a, b) = (l[0], l[1]);
            var probe = (a + b) * 0.5 + (b - a).Normalized().Perp * 1e-4;
            if (left.Around(probe) is { } r && (best == null || r.Area > best.Area)) best = r;
        }
        if (best == null || best.Area < 1e-6) return (null, true);
        return (new Rooms.Outline(Polygon2.EnsureCcw(best.Outer).ToList(), best.Islands.Select(i => (IReadOnlyList<Vec2>)Polygon2.EnsureCcw(i).ToList()).ToList(), false), flagged);
    }

    /// <summary>Whether two loops share some area: a corner of one inside the other, or two edges crossing.</summary>
    static bool Overlap(IReadOnlyList<Vec2> a, IReadOnlyList<Vec2> b)
    {
        if (a.Any(p => Polygon2.Contains(b, p)) || b.Any(p => Polygon2.Contains(a, p))) return true;
        for (var i = 0; i < a.Count; i++)
            for (var j = 0; j < b.Count; j++)
                if (Cross(a[i], a[(i + 1) % a.Count], b[j], b[(j + 1) % b.Count])) return true;
        return false;
    }

    static bool Cross(Vec2 p, Vec2 p2, Vec2 q, Vec2 q2)
    {
        static double C(Vec2 o, Vec2 a, Vec2 b) => (a.X - o.X) * (b.Y - o.Y) - (a.Y - o.Y) * (b.X - o.X);
        var (d1, d2, d3, d4) = (C(q, q2, p), C(q, q2, p2), C(p, p2, q), C(p, p2, q2));
        return d1 * d2 < 0 && d3 * d4 < 0;
    }

    /// <summary>The area measured: its automatic outline, the regions applied over it.</summary>
    static Shape? Shaped(Rooms.Outline? automatic, Entity area)
    {
        if (automatic == null) return null;
        var adjustments = Adjustments(area);
        if (adjustments.Count == 0) return new Shape(automatic, automatic.NetArea, false, false);
        var (final, flagged) = Apply(automatic.Outer, adjustments);
        return final == null ? new Shape(automatic, automatic.NetArea, true, true) : new Shape(final with { Lost = automatic.Lost }, automatic.NetArea, true, flagged);
    }

    /// <summary>A region added or taken out ({id, op, points}); refused when it misses the area or leaves nothing.</summary>
    static void Adjust(ICommandContext ctx, Entity area, JsonObject a)
    {
        var op = (string?)a["op"] is { } o && AdjustOps.Contains(o) ? o : throw new CommandException("An adjustment adds a region to the area or subtracts one from it (op: add, subtract).");
        var region = CheckOutline(Args.Points(a));
        if (Live(area, ctx.Model, ctx.Services) is not { } now) throw new CommandException("The area has no outline to adjust.");
        if (!Overlap(now.Outer, region) && !Touches(now.Outer, region)) throw new CommandException("The region does not touch the area: draw it over or against its outline.");
        var list = area.Attrs[AdjustKey] is JsonArray arr ? (JsonArray)arr.DeepClone() : [];
        list.Add((JsonNode)new JsonObject { ["op"] = op, ["contour"] = PointsJson(region) });
        var attrs = area.CloneAttrs();
        attrs[AdjustKey] = list;
        var next = area.With(attrs: attrs);
        if (Live(area, ctx.Model, ctx.Services, adjusted: false) is not { } automatic || Apply(automatic.Outer, Adjustments(next)).Final is not { NetArea: > 1e-6 })
            throw new CommandException("That would leave nothing of the area.");
        ctx.Replace(next);
    }

    /// <summary>Whether a region lies against a loop: a corner of it on one of the loop's edges (within a millimetre).</summary>
    static bool Touches(IReadOnlyList<Vec2> loop, IReadOnlyList<Vec2> region) => region.Any(p => DistanceTo(loop, p) < 1e-3);
}
