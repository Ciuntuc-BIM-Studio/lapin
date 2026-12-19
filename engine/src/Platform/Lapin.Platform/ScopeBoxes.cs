using System.Text.Json.Nodes;
using Lapin.Geometry;
using Lapin.Model;

namespace Lapin.Platform;

/// <summary>
/// Scope Boxes (forum topics 421, 362 &amp; 540, docs/plan-modelling-workflow-421.md §5b):
/// named 3D bounding volumes (<c>LapinScopeBox</c>) that drive view crops and grid axis extents consistently across views.
/// </summary>
public static class ScopeBoxes
{
    public const string Class = "LapinScopeBox";

    public static (Vec3 Min, Vec3 Max, double RotationDeg)? BoundsOf(Entity box)
    {
        if (box.Class != Class) return null;
        if (Args.TryPoint3(box.Attrs["min"]) is not { } a || Args.TryPoint3(box.Attrs["max"]) is not { } b) return null;
        var min = new Vec3(Math.Min(a.X, b.X), Math.Min(a.Y, b.Y), Math.Min(a.Z, b.Z));
        var max = new Vec3(Math.Max(a.X, b.X), Math.Max(a.Y, b.Y), Math.Max(a.Z, b.Z));
        return (min, max, box.NumOrNull("rotation") ?? 0);
    }

    /// <summary>Clips a 2D line segment (e.g. a grid axis) to a Scope Box's rotated 2D footprint.</summary>
    public static (Vec2 A, Vec2 B)? ClipLine(IModelView m, string? scopeBoxId, Vec2 a, Vec2 b)
    {
        if (string.IsNullOrWhiteSpace(scopeBoxId)) return (a, b);
        if (m.Get(scopeBoxId) is not { Class: Class } box || BoundsOf(box) is not var (min, max, rotDeg)) return (a, b);

        var cx = 0.5 * (min.X + max.X);
        var cy = 0.5 * (min.Y + max.Y);
        var hx = 0.5 * (max.X - min.X);
        var hy = 0.5 * (max.Y - min.Y);
        var rad = -rotDeg * Math.PI / 180.0;
        var cos = Math.Cos(rad);
        var sin = Math.Sin(rad);

        Vec2 ToLocal(Vec2 p)
        {
            var dx = p.X - cx; var dy = p.Y - cy;
            return new Vec2(dx * cos - dy * sin, dx * sin + dy * cos);
        }
        Vec2 ToWorld(Vec2 p)
        {
            var wx = p.X * cos + p.Y * sin + cx;
            var wy = -p.X * sin + p.Y * cos + cy;
            return new Vec2(wx, wy);
        }

        // Liang-Barsky clip in local [-hx, hx] x [-hy, hy].
        var la = ToLocal(a);
        var lb = ToLocal(b);
        var d = lb - la;
        double t0 = 0, t1 = 1;
        bool Clip(double p, double q)
        {
            if (Math.Abs(p) < 1e-12) return q >= 0;
            var r = q / p;
            if (p < 0) { if (r > t1) return false; if (r > t0) t0 = r; }
            else { if (r < t0) return false; if (r < t1) t1 = r; }
            return true;
        }
        if (!Clip(-d.X, la.X + hx) || !Clip(d.X, hx - la.X) ||
            !Clip(-d.Y, la.Y + hy) || !Clip(d.Y, hy - la.Y))
            return null;

        return (ToWorld(la + d * t0), ToWorld(la + d * t1));
    }

    static JsonArray V3(Vec3 v) => new(Math.Round(v.X, 6), Math.Round(v.Y, 6), Math.Round(v.Z, 6));

    public static void Register(IModuleRegistry r)
    {
        r.Command("scopeBox.add", "Add scope box", (ctx, a) =>
        {
            var p0 = Args.TryPoint3(a["min"]) ?? throw new CommandException("scopeBox.add needs min: [x, y, z].");
            var p1 = Args.TryPoint3(a["max"]) ?? throw new CommandException("scopeBox.add needs max: [x, y, z].");
            var min = new Vec3(Math.Min(p0.X, p1.X), Math.Min(p0.Y, p1.Y), Math.Min(p0.Z, p1.Z));
            var max = new Vec3(Math.Max(p0.X, p1.X), Math.Max(p0.Y, p1.Y), Math.Max(p0.Z, p1.Z));
            if (max.X - min.X < 1e-3 || max.Y - min.Y < 1e-3)
                throw new CommandException("A scope box must have positive width and depth.");
            var rot = Json.Number(a["rotation"]) ?? 0;
            var name = (string?)a["name"] ?? $"Scope Box {ctx.Model.OfClass(Class).Count() + 1}";
            var entity = new Entity(ctx.NewId(), Class, name, new JsonObject
            {
                ["min"] = V3(min),
                ["max"] = V3(max),
                ["rotation"] = Math.Round(rot, 4),
                ["visible"] = true,
            });
            ctx.Add(entity);
            return new JsonObject { ["id"] = entity.Id };
        });

        r.Command("scopeBox.update", "Update scope box", (ctx, a) =>
        {
            var id = (string?)a["id"] ?? throw new CommandException("scopeBox.update needs id.");
            var box = ctx.Model.Get(id) is { Class: Class } b ? b : throw new CommandException("There is no such scope box.");
            var attrs = box.CloneAttrs();
            if (Args.TryPoint3(a["min"]) is { } p0) attrs["min"] = V3(p0);
            if (Args.TryPoint3(a["max"]) is { } p1) attrs["max"] = V3(p1);
            if (Json.Number(a["rotation"]) is { } rot) attrs["rotation"] = Math.Round(rot, 4);
            if (a["visible"] is JsonValue vv && vv.TryGetValue<bool>(out var vis)) attrs["visible"] = vis;
            var name = (string?)a["name"] ?? box.Name;
            ctx.Replace(box.With(name: name, attrs: attrs));
            return new JsonObject { ["id"] = box.Id };
        });

        r.Command("scopeBox.remove", "Remove scope box", (ctx, a) =>
        {
            var id = (string?)a["id"] ?? throw new CommandException("scopeBox.remove needs id.");
            if (ctx.Model.Get(id) is not { Class: Class }) throw new CommandException("There is no such scope box.");
            // Clear references from views and grid axes cleanly.
            foreach (var e in ctx.Model.Entities.Where(x => x.Str("scopeBoxId") == id).ToList())
            {
                var ea = e.CloneAttrs();
                ea.Remove("scopeBoxId");
                ctx.Replace(e.With(attrs: ea));
            }
            ctx.Remove(id);
            return null;
        });

        r.Command("scopeBox.assign", "Assign scope box", (ctx, a) =>
        {
            var targetId = (string?)a["targetId"] ?? throw new CommandException("scopeBox.assign needs targetId.");
            var target = ctx.Model.Get(targetId) ?? throw new CommandException("There is no such target element or view.");
            var boxId = (string?)a["id"];
            if (!string.IsNullOrWhiteSpace(boxId) && ctx.Model.Get(boxId) is not { Class: Class })
                throw new CommandException("There is no such scope box.");
            var attrs = target.CloneAttrs();
            if (string.IsNullOrWhiteSpace(boxId)) attrs.Remove("scopeBoxId");
            else attrs["scopeBoxId"] = boxId;
            ctx.Replace(target.With(attrs: attrs));
            return new JsonObject { ["targetId"] = target.Id, ["scopeBoxId"] = boxId };
        });

        r.Query("scopeBox.list", (q, _) =>
        {
            var arr = new JsonArray();
            foreach (var b in q.Model.OfClass(Class))
            {
                arr.Add((JsonNode)new JsonObject
                {
                    ["id"] = b.Id,
                    ["name"] = b.Name,
                    ["min"] = b.Attrs["min"]?.DeepClone(),
                    ["max"] = b.Attrs["max"]?.DeepClone(),
                    ["rotation"] = b.NumOrNull("rotation") ?? 0,
                    ["visible"] = b.Attrs["visible"] is not JsonValue vv || !vv.TryGetValue<bool>(out var v) || v,
                });
            }
            return new JsonObject { ["scopeBoxes"] = arr };
        });
    }
}
