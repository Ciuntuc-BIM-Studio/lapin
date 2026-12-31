using System.Text.Json.Nodes;
using Lapin.Geometry;
using Lapin.Model;

namespace Lapin.Platform.Lighting;

/// <summary>
/// A light placed for rendering (forum topic 660, decisions 5063–5066), apart from MEP's light fixtures: a point, a spot or a
/// panel standing on its own at <c>at</c> (plan), <c>z</c> above its storey's level, pointed by <c>rotation</c> (its plan
/// direction, degrees, as any element's: moved, turned and mirrored with it) and <c>tilt</c> (degrees under the horizontal:
/// 90 straight down, 0 level, −90 up); its light in the <see cref="Lights.Key"/> attribute as a fixture's (kind, lumens,
/// kelvin, beam, field, width, length, profile, on), so <see cref="Lights.Sources"/> lists it with the others and the live
/// view, the path tracer and the exports' lights take it from there (one source of truth).
/// <para>
/// No body: in 3D it is drawn as lines (a small star for a point, its cone for a spot, its rectangle for a panel), which the
/// path tracer and the mesh exports never take, and in plans by its symbol whatever its height, in the category
/// <see cref="Category"/> of Visibility / Graphics. Kind annotation: it is no IFC element (an IFC export leaves it out; the
/// .lapin keeps it), as a camera is not (docs/plan-render.md: lights and cameras are the views' objects, not the building's).
/// </para>
/// </summary>
public static class RenderLights
{
    public const string Class = "LapinLight";
    /// <summary>Its Visibility / Graphics category (LineStyles.CategoryOf).</summary>
    public const string Category = "lights";
    public const string Color = "#d19a1a";
    /// <summary>A light placed with no height: a ceiling's, 2.4 m over the storey's level.</summary>
    public const double DefaultHeight = 2.4;
    /// <summary>A panel placed with no size: a ceiling tile's 0.6 × 0.6 m.</summary>
    public const double DefaultPanel = 0.6;

    public static void Register(IModuleRegistry r)
    {
        r.Class(new(Class, "Light",
        [
            new("z", "Height above the storey", "length", Min: -100, Max: 1000),
            new("rotation", "Rotation (°)", "number"),
            new("tilt", "Tilt below the horizontal (°)", "number", Min: -90, Max: 90),
        ], Color, Kind: "annotation") { PlanBySymbol = true });
        r.Geometry(Class, (e, m, _) => Geometry(m, e));

        // A light for rendering at a point of a storey: {storeyId, at: [x, y], z? (above the storey, default 2.4), kind?: point | spot |
        // area, aimAt?: [x, y, z?] (the point it is aimed at, z above the storey, default 0: the floor), rotation?, tilt?, lumens?,
        // kelvin?, beam?, field?, width?, length?, profile?, name?} → {id}. Aimed at a point, its rotation and tilt are worked out
        // from it; else down. One undo step.
        r.Command("light.place", "Place light", (ctx, a) =>
        {
            var storey = Spatial.Require(ctx.Model, (string?)a["storeyId"], IfcClass.BuildingStorey);
            var at = Args.Point(a["at"], "the light");
            var z = Json.Number(a["z"]) ?? DefaultHeight;
            if (!double.IsFinite(z) || Math.Abs(z) > 1000) throw new CommandException("A light's height above its storey is a number of metres.");
            var kind = (string?)a["kind"] ?? "point";
            if (!LightSpec.Kinds.Contains(kind)) throw new CommandException($"A light is one of {string.Join(", ", LightSpec.Kinds)}.");
            double rotation = Json.Number(a["rotation"]) ?? 0, tilt = Json.Number(a["tilt"]) ?? 90;
            if (Args.TryPoint3(a["aimAt"]) is { } aim3) (rotation, tilt) = Aim(new Vec3(at.X, at.Y, z), aim3);
            else if (Args.TryPoint(a["aimAt"]) is { } aim2) (rotation, tilt) = Aim(new Vec3(at.X, at.Y, z), new Vec3(aim2.X, aim2.Y, 0));
            if (!double.IsFinite(rotation) || !double.IsFinite(tilt) || tilt < -90 || tilt > 90) throw new CommandException("A light's tilt is between −90° (up) and 90° (down).");
            var patch = new JsonObject { ["kind"] = kind };
            foreach (var k in new[] { "lumens", "kelvin", "beam", "field", "width", "length", "profile", "on" })
                if (a.ContainsKey(k)) patch[k] = a[k]?.DeepClone();
            if (kind == "area")
            {
                patch["width"] ??= DefaultPanel;
                patch["length"] ??= DefaultPanel;
            }
            var light = Lights.CheckedFields(ctx.Model, patch);
            light["kind"] = kind;
            var name = ((string?)a["name"])?.Trim() is { Length: > 0 } n ? n : kind switch { "spot" => "Spot light", "area" => "Area light", _ => "Point light" };
            var e = new Entity(ctx.NewId(), Class, name, new JsonObject
            {
                ["at"] = new JsonArray(at.X, at.Y), ["z"] = z, ["rotation"] = Math.Round(rotation, 6), ["tilt"] = Math.Round(tilt, 6), [Lights.Key] = light,
            });
            ctx.Add(e);
            Spatial.Contain(ctx, storey.Id, e.Id);
            return new JsonObject { ["id"] = e.Id };
        });

        // A light aimed again at a point: {id, aimAt: [x, y, z?]} (z above its storey, default 0), its rotation and tilt worked out. One undo step.
        r.Command("light.aim", "Aim light", (ctx, a) =>
        {
            var e = ctx.Model.Get((string?)a["id"] ?? "") is { Class: Class } l ? l : throw new CommandException("Which light? (a light placed for rendering)");
            var from = PositionOf(e, 0);
            var to = Args.TryPoint3(a["aimAt"]) ?? (Args.TryPoint(a["aimAt"]) is { } p ? new Vec3(p.X, p.Y, 0) : throw new CommandException("The point it is aimed at? (aimAt)"));
            var (rotation, tilt) = Aim(from, to);
            var attrs = e.CloneAttrs();
            attrs["rotation"] = Math.Round(rotation, 6);
            attrs["tilt"] = Math.Round(tilt, 6);
            ctx.Replace(e.With(attrs: attrs));
            return null;
        });
    }

    /// <summary>The rotation and tilt (degrees) that aim a light at <paramref name="from"/> towards <paramref name="to"/> (heights above the storey); straight down when they are one point.</summary>
    public static (double Rotation, double Tilt) Aim(Vec3 from, Vec3 to)
    {
        var d = to - from;
        var flat = Math.Sqrt(d.X * d.X + d.Y * d.Y);
        if (flat < 1e-9 && Math.Abs(d.Z) < 1e-9) return (0, 90);
        var rotation = flat < 1e-9 ? 0 : Math.Atan2(d.Y, d.X) * 180 / Math.PI;
        return (rotation, Math.Atan2(-d.Z, flat) * 180 / Math.PI);
    }

    /// <summary>Its point in the world: its plan point at its height over its storey's level (<paramref name="level"/>).</summary>
    static Vec3 PositionOf(Entity e, double level)
    {
        var at = Args.TryPoint(e.Attrs["at"]) ?? new Vec2(0, 0);
        return new Vec3(at.X, at.Y, level + (e.NumOrNull("z") ?? DefaultHeight));
    }

    /// <summary>The way it points: its rotation in plan, its tilt under the horizontal.</summary>
    public static Vec3 Direction(Entity e)
    {
        var r = (e.NumOrNull("rotation") ?? 0) * Math.PI / 180;
        var t = Math.Clamp(e.NumOrNull("tilt") ?? 90, -90, 90) * Math.PI / 180;
        return new Vec3(Math.Cos(t) * Math.Cos(r), Math.Cos(t) * Math.Sin(r), -Math.Sin(t));
    }

    /// <summary>Across its aim: its plan direction with the aim taken out (a panel's width, a profile's C 0°); a quarter turn of it when it points level.</summary>
    static Vec3 Across(Entity e, Vec3 aim)
    {
        var r = (e.NumOrNull("rotation") ?? 0) * Math.PI / 180;
        var h = new Vec3(Math.Cos(r), Math.Sin(r), 0);
        var a = h - aim * Vec3.Dot(h, aim);
        if (a.Length < 1e-6) a = new Vec3(-Math.Sin(r), Math.Cos(r), 0);
        return a.Normalized();
    }

    /// <summary>Its light as <see cref="Lights.Sources"/> lists it: at its point, aimed by its rotation and tilt, a panel its own size.</summary>
    public static LightSource? Source(IModelView m, Entity e)
    {
        var spec = Lights.Of(m, e) ?? LightSpec.Default;
        spec = spec with { Emit = "aim" };
        var at = PositionOf(e, Spatial.Elevation(m, e));
        var aim = Direction(e);
        return new LightSource(e.Id, spec, at, aim, Across(e, aim), spec.Width ?? DefaultPanel, spec.Length ?? DefaultPanel, null);
    }

    /// <summary>
    /// What it draws: no body; in 3D lines in <see cref="Color"/> (a point a small star with a ring, a spot its lens and cone out to
    /// half a metre, a panel its rectangle and a stroke along its aim), in plan its symbol (a point a circle with a cross, a spot a
    /// circle with its aim, a panel its outline seen from above).
    /// </summary>
    public static ElementGeometry Geometry(IModelView m, Entity e)
    {
        var src = Source(m, e)!;
        var p = src.Position;
        var d = src.Aim;
        var x = src.Across;
        var y = Vec3.Cross(d, x).Normalized();
        var lines = new List<IReadOnlyList<Vec3>>();
        var plan = new List<PlanItem>();
        Vec2 P2(Vec3 v) => new(v.X, v.Y);
        List<Vec3> Ring(Vec3 c, Vec3 u, Vec3 v, double r, int n = 16) =>
            [.. Enumerable.Range(0, n + 1).Select(i => c + u * (r * Math.Cos(2 * Math.PI * i / n)) + v * (r * Math.Sin(2 * Math.PI * i / n)))];
        var kind = src.Spec.Kind;
        if (kind == "area")
        {
            double hw = src.Width / 2, hl = src.Length / 2;
            var corners = new[] { p + x * hw + y * hl, p - x * hw + y * hl, p - x * hw - y * hl, p + x * hw - y * hl };
            lines.Add([.. corners, corners[0]]);
            lines.Add([p - x * hw, p + x * hw]);
            lines.Add([p - y * hl, p + y * hl]);
            lines.Add([p, p + d * 0.3]);
            plan.Add(new PlanItem("symbol", true, [.. corners.Select(P2)]));
            plan.Add(new PlanItem("symbol", false, [P2(corners[0]), P2(corners[2])]));
            plan.Add(new PlanItem("symbol", false, [P2(corners[1]), P2(corners[3])]));
        }
        else if (kind == "spot")
        {
            var half = Math.Clamp(src.Spec.Field, 2, 170) / 2 * Math.PI / 180;
            const double reach = 0.5;
            var end = p + d * reach;
            var radius = reach * Math.Min(Math.Tan(half), 2);
            lines.Add(Ring(p, x, y, 0.06));
            var rim = Ring(end, x, y, radius);
            lines.Add(rim);
            for (var i = 0; i < 16; i += 4) lines.Add([p, rim[i]]);
            lines.Add([p, p + d * 0.8]);
            plan.Add(new PlanItem("symbol", true, [.. Enumerable.Range(0, 16).Select(i => new Vec2(p.X + 0.12 * Math.Cos(i * Math.PI / 8), p.Y + 0.12 * Math.Sin(i * Math.PI / 8)))]));
            // Its aim in plan when it leans off the plumb: a stroke out of the circle the way it points.
            var flat = new Vec2(d.X, d.Y);
            if (flat.Length > 0.05)
            {
                var u = flat * (1 / flat.Length);
                plan.Add(new PlanItem("symbol", false, [new Vec2(p.X, p.Y) + u * 0.12, new Vec2(p.X, p.Y) + u * 0.45]));
            }
            else plan.Add(new PlanItem("symbol", true, [.. Enumerable.Range(0, 8).Select(i => new Vec2(p.X + 0.05 * Math.Cos(i * Math.PI / 4), p.Y + 0.05 * Math.Sin(i * Math.PI / 4)))]));
        }
        else
        {
            const double s = 0.1;
            lines.Add([p - new Vec3(s, 0, 0), p + new Vec3(s, 0, 0)]);
            lines.Add([p - new Vec3(0, s, 0), p + new Vec3(0, s, 0)]);
            lines.Add([p - new Vec3(0, 0, s), p + new Vec3(0, 0, s)]);
            lines.Add(Ring(p, new Vec3(1, 0, 0), new Vec3(0, 1, 0), 0.07));
            const double r = 0.15, k = 0.106;
            plan.Add(new PlanItem("symbol", true, [.. Enumerable.Range(0, 16).Select(i => new Vec2(p.X + r * Math.Cos(i * Math.PI / 8), p.Y + r * Math.Sin(i * Math.PI / 8)))]));
            plan.Add(new PlanItem("symbol", false, [new Vec2(p.X - k, p.Y - k), new Vec2(p.X + k, p.Y + k)]));
            plan.Add(new PlanItem("symbol", false, [new Vec2(p.X - k, p.Y + k), new Vec2(p.X + k, p.Y - k)]));
        }
        return new ElementGeometry([], plan, [new Vec2(p.X, p.Y)], Lines: lines, LineColor: Color);
    }
}
