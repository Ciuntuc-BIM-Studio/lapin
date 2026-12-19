using System.Text.Json.Nodes;
using Lapin.Geometry;
using Lapin.Model;
using Lapin.Platform;

namespace Lapin.Architecture;

/// <summary>
/// A plan region from rooms (docs/plan-plan-regions.md R2, decision 1661, open question 1): the rooms clicked (or named) give
/// the region their outline, pushed out to the outer faces of the walls round them by default, so those walls are drawn at the
/// region's height too; or to the walls' centres; or the rooms' own inside outline. Rooms that touch make one region, rooms
/// apart one each. The outline is taken once: a region drawn so does not follow its rooms afterwards (R5 adds that, off by default).
/// </summary>
public static class PlanRegionRooms
{
    public static readonly string[] Faces = ["outside", "centre", "inside"];

    /// <summary>
    /// The outlines the rooms give along the walls' <paramref name="face"/>: each room's own grown by the part of each wall round it
    /// that lies between the room and that face (the wall's footprint cut to the room set off by the wall's thickness, or by half of
    /// it), then all of them joined; counter-clockwise, without holes.
    /// </summary>
    public static List<List<Vec2>> Outlines(IModelView m, IServices services, IReadOnlyList<Entity> rooms, string face)
    {
        var segs = new List<RegionBooleans.Seg>();
        var operand = 0;
        void Add(IReadOnlyList<Vec2> loop)
        {
            for (var i = 0; i < loop.Count; i++) segs.Add(new(loop[i], loop[(i + 1) % loop.Count], 0, operand));
            operand++;
        }
        var paths = services.Get<IPathElements>();
        foreach (var room in rooms)
        {
            if (Rooms.Live(room, m, services) is not { Outer.Count: >= 3 } o) continue;
            var inner = Polygon2.EnsureCcw(o.Outer).ToList();
            Add(inner);
            if (face == "inside" || Spatial.StoreyOf(m, room.Id) is not { } storey) continue;
            var z = storey.Num("elevation") + RoomBounds.Height;
            var box = PlanRegions.Box(inner);
            foreach (var wall in AreaPlans.Bounding.SelectMany(m.OfClass).Where(w => Spatial.StoreyOf(m, w.Id)?.Id == storey.Id))
            {
                if (AreaPlans.Footprint(wall, m, services, z) is not { Count: >= 3 } print) continue;
                var thickness = paths?.FrameOf(wall, m) is { } f ? f.YMax - f.YMin : 0.5;
                if (!PlanRegions.Overlaps(PlanRegions.Box(print), (box.Min - new Vec2(0.01, 0.01), box.Max + new Vec2(0.01, 0.01)))) continue;
                var reach = face == "centre" ? thickness / 2 : thickness + 0.001;
                if (Grown(inner, reach) is not { } grown) continue;
                // What of the wall lies between the room and its face: its footprint within the room set off by that much.
                var both = new List<RegionBooleans.Seg>();
                foreach (var (loop, op) in new[] { ((IReadOnlyList<Vec2>)print, 0), (grown, 1) })
                    for (var i = 0; i < loop.Count; i++) both.Add(new(loop[i], loop[(i + 1) % loop.Count], 0, op));
                foreach (var piece in RegionBooleans.Apply(both, 2, RegionBooleans.Op.Intersect))
                    if (Math.Abs(Polygon2.SignedArea(piece.Outer.Pts)) > 1e-6) Add(piece.Outer.Pts);
            }
        }
        if (operand == 0) return [];
        return [.. RegionBooleans.Apply(segs, operand, RegionBooleans.Op.Union)
            .Select(r => Polygon2.EnsureCcw(Straight(r.Outer.Pts)).ToList())
            .Where(l => l.Count >= 3 && Math.Abs(Polygon2.SignedArea(l)) > 1e-4)];
    }

    /// <summary>A counter-clockwise outline set off outwards by <paramref name="d"/> (mitred corners).</summary>
    static IReadOnlyList<Vec2>? Grown(List<Vec2> ccw, double d)
    {
        var a = Polyline2.Offset(ccw, d, closed: true);
        var b = Polyline2.Offset(ccw, -d, closed: true);
        var grown = Math.Abs(Polygon2.SignedArea(a)) >= Math.Abs(Polygon2.SignedArea(b)) ? a : b;
        return grown.Count >= 3 ? grown : null;
    }

    /// <summary>The corners where the outline turns (those on a straight run between two others left out).</summary>
    static List<Vec2> Straight(IReadOnlyList<Vec2> pts)
    {
        var o = new List<Vec2>(pts);
        for (var changed = true; changed && o.Count > 3;)
        {
            changed = false;
            for (var i = 0; i < o.Count && o.Count > 3; i++)
            {
                var (p, q, r) = (o[(i + o.Count - 1) % o.Count], o[i], o[(i + 1) % o.Count]);
                if ((q - p).Length < 1e-6 || Math.Abs(Vec2.Cross(q - p, r - q)) <= 1e-9 * Math.Max(1, (r - p).Length)) { o.RemoveAt(i); changed = true; i--; }
            }
        }
        return o;
    }

    public static void Register(IModuleRegistry r)
    {
        // Plan regions from rooms: {viewId, ids?: [room ids] or at?: [[x, y]…] (the rooms under the points, on the plan's storey),
        // face?: outside (default) | centre | inside; cutHeight?, top?, bottom?, depth?, viewRange?, name?}. The ids of the regions made.
        r.Command("planRegionFromRooms", "Plan region", (ctx, a) =>
        {
            var view = Views.Find(ctx.Model, (string?)a["viewId"] ?? "") ?? throw new CommandException("There is no such view.");
            var face = (string?)a["face"] is { } fc ? (fc == "center" ? "centre" : Faces.Contains(fc) ? fc : throw new CommandException("A plan region from rooms follows the walls' outside faces, their centres or the rooms' inside (outside, centre, inside).")) : "outside";
            var rooms = new List<Entity>();
            foreach (var id in Args.Ids(a))
                rooms.Add(ctx.Model.Get(id) is { Class: Rooms.Class } room ? room : throw new CommandException("That is not a room."));
            if (a["at"] is JsonArray points)
            {
                var storeyId = view.Str("storeyId") ?? throw new CommandException("A plan region is drawn on a plan.");
                foreach (var p in Args.StoredPoints(points))
                {
                    var hit = ctx.Model.OfClass(Rooms.Class).Where(x => Spatial.StoreyOf(ctx.Model, x.Id)?.Id == storeyId)
                        .Select(x => (Room: x, Outline: Rooms.Live(x, ctx.Model, ctx.Services)))
                        .Where(x => x.Outline is { Outer.Count: >= 3 } ol && Polygon2.Contains(ol.Outer, p))
                        .OrderBy(x => Math.Abs(Polygon2.SignedArea(x.Outline!.Outer))).FirstOrDefault();
                    if (hit.Room == null) throw new CommandException("There is no room there: click inside a room.");
                    if (rooms.All(x => x.Id != hit.Room.Id)) rooms.Add(hit.Room);
                }
            }
            if (rooms.Count == 0) throw new CommandException("Which rooms? Click inside them.");
            var outlines = Outlines(ctx.Model, ctx.Services, rooms, face);
            if (outlines.Count == 0) throw new CommandException("Those rooms have no outline to take.");
            var made = new JsonArray();
            foreach (var loop in outlines)
            {
                var e = PlanRegions.Add(ctx, view.Id, ArcOutline.Check(loop, null, "A plan region"), a);
                made.Add((JsonNode)e.Id);
            }
            return new JsonObject { ["ids"] = made };
        });
    }
}
