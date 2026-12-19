using System.Text.Json.Nodes;
using Lapin.Geometry;
using Lapin.Model;

namespace Lapin.Platform;

/// <summary>
/// Unitary Hosting (<c>IHostProvider</c>, forum topic 413, docs/plan-hosting.md) &amp; Align/Distribute EQ (in-app report #321):
/// provides a uniform host/hosted relationship (<c>hostId</c>) across any element class plus equal-spacing distribution.
/// </summary>
public static class Hosts
{
    public const string HostKey = "hostId";

    public static IReadOnlyList<Entity> ChildrenOf(IModelView m, string hostId) =>
        m.Entities.Where(e => e.Str(HostKey) == hostId).ToList();

    public static void Register(IModuleRegistry r)
    {
        r.Command("host.attach", "Attach to host", (ctx, a) =>
        {
            var id = (string?)a["id"] ?? throw new CommandException("host.attach needs id.");
            var hostId = (string?)a["hostId"] ?? throw new CommandException("host.attach needs hostId.");
            if (id == hostId) throw new CommandException("An element cannot host itself.");
            var child = ctx.Model.Get(id) ?? throw new CommandException("Element not found.");
            if (ctx.Model.Get(hostId) == null) throw new CommandException("Host element not found.");

            // Prevent cyclic hosting chains.
            var cursor = hostId;
            var guard = 0;
            while (cursor != null && guard++ < 64)
            {
                if (cursor == id) throw new CommandException("Cyclic host relationship is not allowed.");
                cursor = ctx.Model.Get(cursor)?.Str(HostKey);
            }

            var attrs = child.CloneAttrs();
            attrs[HostKey] = hostId;
            if (a["face"] is JsonValue fv && fv.TryGetValue<string>(out var face)) attrs["hostFace"] = face;
            ctx.Replace(child.With(attrs: attrs));
            return new JsonObject { ["id"] = id, ["hostId"] = hostId };
        });

        r.Command("host.detach", "Detach from host", (ctx, a) =>
        {
            var id = (string?)a["id"] ?? throw new CommandException("host.detach needs id.");
            var child = ctx.Model.Get(id) ?? throw new CommandException("Element not found.");
            var attrs = child.CloneAttrs();
            attrs.Remove(HostKey);
            attrs.Remove("hostFace");
            ctx.Replace(child.With(attrs: attrs));
            return new JsonObject { ["id"] = id };
        });

        r.Query("host.children", (q, a) =>
        {
            var hostId = (string?)a["hostId"] ?? "";
            var arr = new JsonArray();
            foreach (var c in ChildrenOf(q.Model, hostId))
                arr.Add((JsonNode)new JsonObject { ["id"] = c.Id, ["ifcClass"] = c.Class, ["name"] = c.Name });
            return new JsonObject { ["hostId"] = hostId, ["children"] = arr };
        });

        // Align & Distribute EQ (forum topic 413, in-app report #321): distributes 3+ elements evenly along X, Y, or an explicit axis vector.
        r.Command("element.distributeEqual", "Distribute equally (EQ)", (ctx, a) =>
        {
            var ids = Args.Ids(a).Distinct().ToList();
            if (ids.Count < 3) throw new CommandException("Distribute EQ needs at least 3 elements.");
            var axis = ((string?)a["axis"] ?? "x").ToLowerInvariant() switch
            {
                "y" => new Vec2(0, 1),
                _ => new Vec2(1, 0),
            };
            if (Args.TryPoint(a["direction"]) is { } dir && dir.Length > 1e-9) axis = dir.Normalized();

            var items = new List<(string Id, double Coord)>(ids.Count);
            foreach (var id in ids)
            {
                var geo = ctx.Query.Geometry(id) ?? throw new CommandException($"Element {id} has no geometry.");
                var bounds = Measure.Bounds(geo.Parts.Select(p => p.Solid)) ?? throw new CommandException($"Element {id} has no bounds.");
                var mid = new Vec2(0.5 * (bounds.Min.X + bounds.Max.X), 0.5 * (bounds.Min.Y + bounds.Max.Y));
                items.Add((id, Vec2.Dot(mid, axis)));
            }
            items.Sort((u, v) => u.Coord.CompareTo(v.Coord));

            var first = items[0].Coord;
            var last = items[^1].Coord;
            var step = (last - first) / (items.Count - 1);
            var moved = new JsonArray();
            for (var i = 1; i < items.Count - 1; i++)
            {
                var target = first + step * i;
                var delta = target - items[i].Coord;
                if (Math.Abs(delta) < 1e-7) continue;
                var by = axis * delta;
                ElementTransform.Run(ctx, new JsonObject
                {
                    ["ids"] = new JsonArray((JsonNode)items[i].Id),
                    ["op"] = "move",
                    ["by"] = new JsonArray(by.X, by.Y),
                });
                moved.Add((JsonNode)items[i].Id);
            }
            return new JsonObject { ["spacing"] = Math.Round(step, 6), ["moved"] = moved };
        });
    }
}
