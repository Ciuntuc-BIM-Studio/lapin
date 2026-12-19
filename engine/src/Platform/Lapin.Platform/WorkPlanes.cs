using System.Text.Json.Nodes;
using Lapin.Geometry;
using Lapin.Model;

namespace Lapin.Platform;

/// <summary>
/// The work plane's engine side (docs/plan-unified-modelling.md §4.2, stage U2, decision 3801): which plane a point in 3D would
/// take (<c>view.planeAt</c>, the auto work plane), and the reference planes nothing uses, listed (<c>view.unusedPlanes</c>) and
/// removed on the user's choice (<c>view.purgePlanes</c>, Manage → Purge unused planes). Planes are made by <c>view.create</c>
/// (<c>reuse: true</c> finds an equal one first), so a plane made is a plane listed.
/// </summary>
public static class WorkPlanes
{
    public const string Fill3dClass = "LapinFill3D";
    static Vec3? V(JsonNode? n) => n is JsonArray { Count: >= 3 } v && Json.Number(v[0]) is { } x && Json.Number(v[1]) is { } y && Json.Number(v[2]) is { } z ? new Vec3(x, y, z) : null;

    static JsonObject PlaneJson(JsonObject attrs)
    {
        var o = new JsonObject();
        foreach (var k in RefPlanes.Keys) o[k] = attrs[k]?.DeepClone();
        return o;
    }

    public static void Register(IModuleRegistry r)
    {
        // {point, normal?, elementId?, storeyId?}: the plane a command's first point there would draw on. With a normal (a face
        // picked in 3D): the reference plane already lying there ({id, name, kind: "face", plane}), else the one that would be
        // made ({id: null, name, kind: "face", plane}). Without: the storey's level ({kind: "level", storeyId, name, plane}).
        r.Query("view.planeAt", (q, a) =>
        {
            // catalogue returns: {id, name, kind, plane, storeyId?}
            var at = V(a["point"]) ?? throw new CommandException("Where: a point [x, y, z].");
            if (V(a["normal"]) is { } n0 && n0.Length > 1e-12)
            {
                var elementId = (string?)a["elementId"];
                var (p, n) = Views.OnNamedFace(q.Model, q.Services, elementId, at, n0.Normalized());
                if (RefPlanes.Find(q.Model, p, n, RefPlanes.SameTolerance, elementId) is { } same)
                    return new JsonObject { ["id"] = same.Id, ["name"] = same.Name, ["kind"] = "face", ["plane"] = PlaneJson(same.Attrs) };
                var element = elementId != null ? q.Model.Get(elementId) : null;
                return new JsonObject
                {
                    ["id"] = null, ["name"] = element != null ? $"{element.Name}, {RefPlanes.SideOf(n)}" : RefPlanes.NextName(q.Model),
                    ["kind"] = "face", ["plane"] = PlaneJson(RefPlanes.OnFace(p, n)),
                };
            }
            var storey = (string?)a["storeyId"] is { Length: > 0 } sid ? q.Model.Get(sid)
                : Spatial.Storeys(q.Model).Where(s => s.Num("elevation") <= at.Z + 1e-6).OrderByDescending(s => s.Num("elevation")).FirstOrDefault()
                  ?? Spatial.Storeys(q.Model).OrderBy(s => s.Num("elevation")).FirstOrDefault();
            if (storey == null) return null;
            var z = storey.Num("elevation");
            return new JsonObject
            {
                ["id"] = null, ["name"] = storey.Name, ["kind"] = "level", ["storeyId"] = storey.Id,
                ["plane"] = PlaneJson(RefPlanes.Attrs(new Vec3(0, 0, z), Vec3.UnitZ, new Vec3(1, 0, 0))),
            };
        });

        // The reference planes nothing is drawn on, hosted on or locked to, nor shown on a sheet: [{id, name, onFace?}].
        r.Query("view.unusedPlanes", (q, _) => new JsonArray(RefPlanes.Unused(q.Model).Select(v =>
        {
            // catalogue returns: [{id, name, onFace?}]
            var o = new JsonObject { ["id"] = v.Id, ["name"] = v.Name };
            if (v.Str(RefPlanes.OnFaceKey) is { } face) o["onFace"] = face;
            return (JsonNode)o;
        }).ToArray()));

        // {ids}: the reference planes given removed, those still unused only (one undo step); a plane something uses stays, said.
        r.Command("view.purgePlanes", "Purge unused planes", (ctx, a) =>
        {
            // catalogue returns: {removed: [id], kept: [id]}
            var asked = Args.Ids(a);
            if (asked.Count == 0) throw new CommandException("Tick the planes to remove.");
            var unused = RefPlanes.Unused(ctx.Model).Select(v => v.Id).ToHashSet();
            var removed = asked.Where(unused.Contains).Distinct().ToList();
            var kept = asked.Where(id => !unused.Contains(id)).Distinct().ToList();
            if (removed.Count == 0) throw new CommandException(kept.Count == 1 ? "That plane is in use: something is drawn on it, hosted on it or locked to it." : "Those planes are in use: something is drawn on them, hosted on them or locked to them.");
            var delete = (ctx.Services as ModuleCatalog)?.Command("element.delete") ?? throw new CommandException("Nothing can delete here.");
            delete.Handler(ctx, new JsonObject { ["ids"] = new JsonArray([.. removed.Select(id => (JsonNode)id)]) });
            return new JsonObject
            {
                ["removed"] = new JsonArray([.. removed.Select(id => (JsonNode)id)]),
                ["kept"] = new JsonArray([.. kept.Select(id => (JsonNode)id)]),
            };
        });

        // 2D fills / hatches placed on a 3D plane (docs/plan-direct-3d-modelling.md, Amânate #57).
        r.Command("fill3d.add", "Add 3D fill", (ctx, a) =>
        {
            var origin = V(a["origin"]) ?? Vec3.Zero;
            var normal = (V(a["normal"]) ?? Vec3.UnitZ).Normalized();
            if (a["outline"] is not JsonArray arr || arr.Count < 3)
                throw new CommandException("fill3d.add needs an outline with at least 3 2D points.");
            var attrs = new JsonObject
            {
                ["origin"] = new JsonArray(origin.X, origin.Y, origin.Z),
                ["normal"] = new JsonArray(normal.X, normal.Y, normal.Z),
                ["outline"] = arr.DeepClone(),
                ["pattern"] = (string?)a["pattern"] ?? "solid",
                ["color"] = (string?)a["color"] ?? "#4a90d9",
            };
            if (V(a["uAxis"]) is { } u) attrs["uAxis"] = new JsonArray(u.X, u.Y, u.Z);
            var entity = new Entity(ctx.NewId(), Fill3dClass, (string?)a["name"] ?? "3D Fill", attrs);
            ctx.Add(entity);
            return new JsonObject { ["id"] = entity.Id };
        });

        // 3D Helix array preview (Amânate #56): computes 3D positions & yaw angles along a helix.
        r.Query("array.helixPreview", (_, a) =>
        {
            var center = V(a["center"]) ?? Vec3.Zero;
            var radius = Json.Number(a["radius"]) ?? 1.0;
            var pitch = Json.Number(a["pitch"]) ?? 1.0;
            var turns = Json.Number(a["turns"]) ?? 1.0;
            var count = Math.Clamp((int)(Json.Number(a["count"]) ?? 12), 2, 1000);
            if (!(radius > 0)) throw new CommandException("Helix radius must be positive.");
            var pts = new JsonArray();
            for (var i = 0; i < count; i++)
            {
                var t = (double)i / (count - 1);
                var angle = t * turns * 2.0 * Math.PI;
                var x = center.X + radius * Math.Cos(angle);
                var y = center.Y + radius * Math.Sin(angle);
                var z = center.Z + t * turns * pitch;
                pts.Add((JsonNode)new JsonObject
                {
                    ["point"] = new JsonArray(Math.Round(x, 6), Math.Round(y, 6), Math.Round(z, 6)),
                    ["angleDeg"] = Math.Round(angle * 180.0 / Math.PI, 4),
                });
            }
            return new JsonObject { ["poses"] = pts };
        });
    }
}
