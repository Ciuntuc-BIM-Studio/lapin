using System.Text.Json.Nodes;
using Lapin.Geometry;
using Lapin.Model;
using Lapin.Platform;

namespace Lapin.Drafting;

/// <summary>
/// Tag by category's Rooms in a section (forum topic 634, Edem; decision 4664): each room the section's plane cuts gets a tag of the
/// project's room tag type (its name, number and area, as on plans), without a leader, in the middle of its cut: at half its height,
/// in the middle of the longest stretch the plane crosses it there (an L-shaped room's tag stays inside it). A room tagged in the
/// section already is left alone. Each is a tag as the Tag tool places it, so it moves, changes and deletes as any, and reads the
/// room each time the section is drawn.
/// </summary>
public sealed class RoomSectionTags : ICategoryTags
{
    public const string Category = "rooms";

    public IEnumerable<(string Id, string Label)> Categories(IModelView m, Entity view)
    {
        if ((view.Str("kind") ?? "plan") != "section" || !m.OfClass(IfcClass.Space).Any()) yield break;
        yield return (Category, "Rooms");
    }

    public int Tag(ICommandContext ctx, Entity view, string category)
    {
        if (category != Category) throw new CommandException($"„{category}” is not a category this module tags.");
        var drawn = Views.Render(ctx.Query, view);
        if (drawn.Frame is not { } frame) return 0;
        var m = ctx.Model;
        var tagged = m.OfClass(IfcClass.Annotation).Where(x => x.PredefinedType == "TAG" && x.Str("viewId") == view.Id).Select(x => x.Str("element")).OfType<string>().ToHashSet();
        var made = 0;
        foreach (var room in m.OfClass(IfcClass.Space).ToList())
        {
            if (tagged.Contains(room.Id) || At(Triangles(room, m, ctx.Services), frame) is not { } at) continue;
            Tags.Add(ctx, new JsonObject { ["viewId"] = view.Id, ["element"] = room.Id, ["at"] = new JsonArray(at.X, at.Y), ["leader"] = false }, freeze: false);
            made++;
        }
        return made;
    }

    /// <summary>A room's body as triangles, its walls' faces too (<see cref="BodySampler"/> keeps only those that look up or down).</summary>
    static List<(Vec3 A, Vec3 B, Vec3 C)> Triangles(Entity room, IModelView m, IServices services)
    {
        var list = new List<(Vec3, Vec3, Vec3)>();
        foreach (var part in services.Get<IGeometryProducers>()?.Geometry(room.Class)?.Invoke(room, m, services)?.Parts ?? [])
        {
            var v = part.Solid.Vertices;
            foreach (var (a, b, c) in Measure.Triangles(part.Solid)) list.Add((v[a], v[b], v[c]));
        }
        return list;
    }

    /// <summary>
    /// Where a body's tag goes in a section (its frame): the middle of the longest stretch of its cut at half the cut's height; null
    /// when the plane does not cut it.
    /// </summary>
    public static Vec2? At(IReadOnlyList<(Vec3 A, Vec3 B, Vec3 C)> tris, ViewFrame frame)
    {
        var segments = new List<(Vec2 A, Vec2 B)>();
        foreach (var t in tris)
        {
            var pts = new List<Vec2>(2);
            foreach (var (p, q) in new[] { (t.A, t.B), (t.B, t.C), (t.C, t.A) })
            {
                var (dp, dq) = (frame.Depth(p), frame.Depth(q));
                if ((dp < 0) == (dq < 0) || Math.Abs(dp - dq) < 1e-12) continue;
                pts.Add(frame.Map(p + (q - p) * (dp / (dp - dq))));
            }
            if (pts.Count == 2 && (pts[1] - pts[0]).Length > 1e-9) segments.Add((pts[0], pts[1]));
        }
        if (segments.Count == 0) return null;
        var (lo, hi) = (segments.Min(s => Math.Min(s.A.Y, s.B.Y)), segments.Max(s => Math.Max(s.A.Y, s.B.Y)));
        if (hi - lo < 1e-6) return null;
        var mid = (lo + hi) / 2;
        // Where the cut's outline crosses its middle height, left to right: inside between each pair.
        var xs = segments.Where(s => (s.A.Y < mid) != (s.B.Y < mid)).Select(s => s.A.X + (s.B.X - s.A.X) * (mid - s.A.Y) / (s.B.Y - s.A.Y)).Order().ToList();
        var dedup = new List<double>();
        foreach (var x in xs) if (dedup.Count == 0 || x - dedup[^1] > 1e-7) dedup.Add(x);
        if (dedup.Count < 2) return null;
        var (best, length) = (0.0, -1.0);
        for (var i = 0; i + 1 < dedup.Count; i += 2)
            if (dedup[i + 1] - dedup[i] > length) (best, length) = ((dedup[i] + dedup[i + 1]) / 2, dedup[i + 1] - dedup[i]);
        return new Vec2(best, mid);
    }
}
