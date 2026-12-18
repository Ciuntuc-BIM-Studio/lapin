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
    }
}
