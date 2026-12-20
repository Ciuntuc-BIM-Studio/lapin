using System.Text.Json.Nodes;
using Lapin.Geometry;
using Lapin.Model;
using Lapin.Platform;

namespace Lapin.Drafting;

/// <summary>
/// Tag by Category's slopes and levels on a plan (forum topic 367, ravk; decision 1189, stage 1), placed as the spot levels and
/// slope tags a user places by hand (<see cref="DimensionKinds"/>, held on their element), so they move, hide and delete as any:
/// <list type="bullet">
/// <item><c>slopes</c>: a slope tag on each sloping face the plan sees from above of a roof, a floor or a ramp (one per plane,
/// at its middle, large enough on paper for its arrow), a plane with a slope tag in the view already left alone; the roofs'
/// generated pitch arrows (decision 1100) are then turned off in the view (its style's <c>slopeArrows</c>, decision 1188);</item>
/// <item><c>levels</c>: a spot level on each roof's top (the middle of its ridge) and on each floor's top, the elements with a spot
/// level in the view already left alone.</item>
/// </list>
/// </summary>
public sealed class CategoryTags : ICategoryTags
{
    static readonly HashSet<string> Sloping = [IfcClass.Roof, IfcClass.Slab, "IfcRamp", "IfcRampFlight"];

    public IEnumerable<(string Id, string Label)> Categories(IModelView m, Entity view)
    {
        if ((view.Str("kind") ?? "plan") != "plan" || view.Str("storeyId") == null) yield break;
        yield return ("slopes", "Slopes");
        yield return ("levels", "Levels");
    }

    public int Tag(ICommandContext ctx, Entity view, string category) => category switch
    {
        "slopes" => Slopes(ctx, view),
        "levels" => Levels(ctx, view),
        _ => throw new CommandException($"„{category}” is not a category this module tags."),
    };

    /// <summary>Paper millimetres in metres at the view's scale.</summary>
    static double Mm(Entity view) => (view.NumOrNull("scale") ?? 100) / 1000;

    static List<Entity> Existing(IModelView m, Entity view, string kind) =>
        m.OfClass(IfcClass.Annotation).Where(x => x.PredefinedType == "DIMENSION" && x.Str("viewId") == view.Id && x.Str("dimKind") == kind).ToList();

    /// <summary>A face's plane, to the millimetre: its gradient and its height over the origin.</summary>
    static (long, long, long) PlaneKey(BodySampler.Tri t)
    {
        var (u, v) = (t.B - t.A, t.C - t.A);
        var det = u.X * v.Y - u.Y * v.X;
        if (Math.Abs(det) < 1e-12) return (0, 0, 0);
        var gx = (u.Z * v.Y - v.Z * u.Y) / det;
        var gy = (v.Z * u.X - u.Z * v.X) / det;
        var z0 = t.A.Z - gx * t.A.X - gy * t.A.Y;
        return ((long)Math.Round(gx * 1000), (long)Math.Round(gy * 1000), (long)Math.Round(z0 * 1000));
    }

    static double PlanArea(BodySampler.Tri t) => Math.Abs(Vec2.Cross(t.B.Xy - t.A.Xy, t.C.Xy - t.A.Xy)) / 2;
    static Vec2 Centroid(BodySampler.Tri t) => (t.A.Xy + t.B.Xy + t.C.Xy) * (1.0 / 3);

    static Entity Dim(ICommandContext ctx, Entity view, string name, JsonObject attrs)
    {
        attrs["viewId"] = view.Id;
        var made = new Entity(ctx.NewId(), IfcClass.Annotation, name, attrs, "DIMENSION");
        ctx.Add(made);
        return made;
    }

    static JsonArray J(Vec2 p) => new(p.X, p.Y);

    /// <summary>The elements the plan shows of the classes asked, and whether the plan sees each at a point (it is the top there).</summary>
    static bool SeenThere(ICommandContext ctx, Entity view, Entity e, Vec2 p) => DimensionKinds.SurfaceUnder(ctx.Model, ctx.Services, view, p)?.Id == e.Id;

    static int Slopes(ICommandContext ctx, Entity view)
    {
        var m = ctx.Model;
        // Each point read at the cut of the plan there: a plan region's own inside one (decision 4123).
        double CutAt(Vec2 p) => DimensionKinds.CutAt(m, view, p);
        var minArea = Math.Pow(12 * Mm(view), 2);
        var tagged = Existing(m, view, "slope").Where(d => d.Str(DimensionKinds.HostKey) != null).ToList();
        var made = 0;
        var roofSeen = false;
        foreach (var (e, lowest) in DimensionKinds.Shown(m, view).ToList())
        {
            if (!Sloping.Contains(e.Class)) continue;
            var tris = BodySampler.TrianglesOf(e, m, ctx.Services);
            // The faces looking up, grouped by plane, the largest first.
            var planes = tris.Where(t => t.Up).GroupBy(PlaneKey).Select(g => (Key: g.Key, Tris: g.ToList(), Area: g.Sum(PlanArea)))
                .Where(g => g.Area >= minArea && (g.Key.Item1 != 0 || g.Key.Item2 != 0)).OrderByDescending(g => g.Area).ToList();
            // The planes its slope tags in the view stand on already.
            var done = tagged.Where(d => d.Str(DimensionKinds.HostKey) == e.Id)
                .Select(d => DimensionKinds.SeenFace(tris, Args.PointOf(d.Attrs["a"]), CutAt(Args.PointOf(d.Attrs["a"])), false) is { } f ? PlaneKey(f.Face) : default((long, long, long)?)).OfType<(long, long, long)>().ToHashSet();
            foreach (var plane in planes)
            {
                // Its middle, where the plan sees this plane of the element on top; else the middle of its largest face.
                var at = plane.Tris.Aggregate(new Vec2(0, 0), (s, t) => s + Centroid(t) * PlanArea(t)) * (1 / plane.Area);
                bool Here(Vec2 p) => DimensionKinds.SeenFace(tris, p, CutAt(p), false) is { } f && PlaneKey(f.Face) == plane.Key && f.Z > lowest + 1e-6 && SeenThere(ctx, view, e, p);
                if (!Here(at))
                {
                    at = Centroid(plane.Tris.MaxBy(PlanArea)!);
                    if (!Here(at)) continue;
                }
                if (e.Class == IfcClass.Roof) roofSeen = true;
                if (done.Contains(plane.Key)) continue;
                var (_, down) = DimensionKinds.Gradient(plane.Tris[0]);
                Dim(ctx, view, "Slope", new JsonObject
                {
                    ["dimKind"] = "slope", ["a"] = J(at), ["b"] = J(at + down), ["at"] = J(at), ["format"] = "auto", [DimensionKinds.HostKey] = e.Id,
                });
                done.Add(plane.Key);
                made++;
            }
        }
        // The roofs' generated pitch arrows give way to the tags (decision 1188), in this view only.
        if (roofSeen && ViewStyles.Of(m, view).SlopeArrows)
            Views.OwnView(ctx, view, attrs =>
            {
                var own = attrs["styleOverrides"]?.DeepClone() as JsonObject ?? [];
                own["slopeArrows"] = false;
                attrs["styleOverrides"] = own;
            });
        return made;
    }

    static int Levels(ICommandContext ctx, Entity view)
    {
        var m = ctx.Model;
        var cut = Views.Range(m, view).Cut;
        var minArea = Math.Pow(12 * Mm(view), 2);
        var tagged = Existing(m, view, "level").Select(d => d.Str(DimensionKinds.HostKey)).OfType<string>().ToHashSet();
        var made = 0;
        foreach (var (e, lowest) in DimensionKinds.Shown(m, view).ToList())
        {
            if (e.Class is not (IfcClass.Roof or IfcClass.Slab) || tagged.Contains(e.Id)) continue;
            var tris = BodySampler.TrianglesOf(e, m, ctx.Services);
            Vec2? at = null;
            if (e.Class == IfcClass.Roof)
            {
                // Its top: the middle of its ridge (the highest points of its faces looking up, the two farthest apart).
                var ups = tris.Where(t => t.Up).SelectMany(t => new[] { t.A, t.B, t.C }).Where(v => v.Z < cut - 1e-6).ToList();
                if (ups.Count == 0) continue;
                var top = ups.Max(v => v.Z);
                var high = ups.Where(v => v.Z > top - 1e-3).Select(v => v.Xy).ToList();
                var (p, q) = (high[0], high[0]);
                foreach (var x in high) foreach (var y in high) if ((y - x).Length > (q - p).Length) (p, q) = (x, y);
                at = (p + q) * 0.5;
            }
            else
            {
                // A floor: the middle of its largest face looking up, where the plan sees it.
                var face = tris.Where(t => t.Up).GroupBy(PlaneKey).Select(g => (Tris: g.ToList(), Area: g.Sum(PlanArea))).Where(g => g.Area >= minArea).OrderByDescending(g => g.Area).FirstOrDefault();
                if (face.Tris == null) continue;
                var mid = face.Tris.Aggregate(new Vec2(0, 0), (s, t) => s + Centroid(t) * PlanArea(t)) * (1 / face.Area);
                at = SeenThere(ctx, view, e, mid) ? mid : Centroid(face.Tris.MaxBy(PlanArea)!);
            }
            if (at is not { } a || DimensionKinds.SeenFace(tris, a, DimensionKinds.CutAt(m, view, a), false) is not { } seen || seen.Z <= lowest + 1e-6 || !SeenThere(ctx, view, e, a)) continue;
            Dim(ctx, view, "Level", new JsonObject { ["dimKind"] = "level", ["a"] = J(a), ["at"] = J(a), [DimensionKinds.HostKey] = e.Id });
            made++;
        }
        return made;
    }
}
