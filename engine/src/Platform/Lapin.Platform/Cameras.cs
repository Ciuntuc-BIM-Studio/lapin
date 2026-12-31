using System.Text.Json.Nodes;
using Lapin.Drawing;
using Lapin.Drawing.Views;
using Lapin.Geometry;
using Lapin.Model;

namespace Lapin.Platform;

/// <summary>
/// Cameras (forum topic 660, docs/plan-render.md S8, decision 5040): a camera is a saved 3D view put on a level, as Revit's. The
/// view keeps its <c>camera</c> as it always did ({azimuth, pitch, distance, target, fov?, ortho?, twoPoint?, aspect?}); the eye
/// is derived from it (the target less the look times the distance), never kept, so the plan's symbol, its grips, the
/// Properties panel and the 3D view read and write one camera. <see cref="StoreyKey"/> names the level whose plans draw it,
/// on the screen only (a view, never printed), hidden by the Cameras annotation category. A camera is not a building element:
/// it is not written to IFC (decision 5041), as saved 3D views never were; the mesh exports carry the views' cameras (R1).
/// </summary>
public static class Cameras
{
    /// <summary>The level a 3D view is put on as a camera; absent: a saved 3D view drawn in no plan.</summary>
    public const string StoreyKey = "cameraStorey";

    /// <summary>The annotation category a camera's symbol is hidden with (Visibility/Graphics).</summary>
    public const string Category = "cameras";

    /// <summary>The eye's height above its level when a camera is put without one (walk.ts's eye).</summary>
    public const double DefaultEyeHeight = 1.6;

    /// <summary>The vertical field of view (degrees) and width over height a camera without them is taken to have (the 3D view's).</summary>
    public const double DefaultFov = 45, DefaultAspect = 1.5;

    /// <summary>The way a pose looks (unit): azimuth 0 along +X, π/2 along +Y; pitch below 0 down (viewport/camera.ts's lookOf).</summary>
    public static Vec3 Look(double azimuth, double pitch) => new(Math.Cos(azimuth) * Math.Cos(pitch), Math.Sin(azimuth) * Math.Cos(pitch), Math.Sin(pitch));

    public static Vec3 Target(JsonObject camera) =>
        camera["target"] is JsonArray { Count: >= 3 } t ? new(Json.Number(t[0]) ?? 0, Json.Number(t[1]) ?? 0, Json.Number(t[2]) ?? 0) : default;

    /// <summary>Whether a camera has a whole pose (the project's {3D} keeps its lens alone).</summary>
    public static bool HasPose(JsonObject? camera) =>
        camera != null && camera["target"] is JsonArray { Count: >= 3 } && Json.Number(camera["azimuth"]) != null && Json.Number(camera["pitch"]) != null && Json.Number(camera["distance"]) != null;

    /// <summary>Where a camera stands: derived from its pose.</summary>
    public static Vec3 Eye(JsonObject camera)
    {
        var look = Look(Json.Number(camera["azimuth"]) ?? 0, Json.Number(camera["pitch"]) ?? 0);
        var d = Json.Number(camera["distance"]) ?? 0;
        var t = Target(camera);
        return new(t.X - look.X * d, t.Y - look.Y * d, t.Z - look.Z * d);
    }

    /// <summary>The pose that looks from <paramref name="eye"/> at <paramref name="target"/> (the camera's other keys left to the caller).</summary>
    public static JsonObject FromLook(Vec3 eye, Vec3 target)
    {
        var (dx, dy, dz) = (target.X - eye.X, target.Y - eye.Y, target.Z - eye.Z);
        var flat = Math.Sqrt(dx * dx + dy * dy);
        var distance = Math.Sqrt(flat * flat + dz * dz);
        if (distance < 0.01) throw new CommandException("A camera's eye and its target must stand apart.");
        return new JsonObject
        {
            ["azimuth"] = flat < 1e-9 ? 0 : Math.Atan2(dy, dx), ["pitch"] = Math.Atan2(dz, flat), ["distance"] = distance,
            ["target"] = new JsonArray(target.X, target.Y, target.Z),
        };
    }

    static Vec3? Point3(JsonNode? n, Vec3 fallback) => n is JsonArray { Count: >= 2 } a && Json.Number(a[0]) is { } x && Json.Number(a[1]) is { } y
        ? new Vec3(x, y, a.Count >= 3 && Json.Number(a[2]) is { } z ? z : fallback.Z) : null;

    static readonly string[] PoseKeys = ["azimuth", "pitch", "distance"];
    static readonly string[] LensKeys = ["fov", "ortho", "twoPoint", "aspect"];

    /// <summary>
    /// Part of a camera set (view.setCamera with less than a whole pose): <c>eye</c> and <c>target</c> ([x, y, z]; a moved eye keeps
    /// the target, a target moved alone keeps the eye), or any of azimuth, pitch and distance (about the target, as an orbit), and
    /// the lens (fov, ortho, twoPoint, aspect); what is not given is kept. A camera kept without a pose starts from the 3D view's own.
    /// </summary>
    public static JsonObject Merge(JsonObject? old, JsonObject patch)
    {
        var basis = HasPose(old) ? (JsonObject)old!.DeepClone()
            : new JsonObject { ["azimuth"] = Math.PI / 4, ["pitch"] = -0.5, ["distance"] = 30, ["target"] = new JsonArray(0, 0, 0) };
        if (old != null) foreach (var k in LensKeys) if (old[k] != null && basis[k] == null) basis[k] = old[k]!.DeepClone();
        var eye0 = Eye(basis);
        var target0 = Target(basis);
        var orbit = PoseKeys.Any(k => patch[k] != null);
        if (orbit)
        {
            foreach (var k in PoseKeys) if (patch[k] != null) basis[k] = Json.Number(patch[k]) ?? throw new CommandException($"A camera's {k} is a number.");
            if (Point3(patch["target"], target0) is { } t) basis["target"] = new JsonArray(t.X, t.Y, t.Z);
        }
        else if (patch["eye"] != null || patch["target"] != null)
        {
            var eye = patch["eye"] != null ? Point3(patch["eye"], eye0) ?? throw new CommandException("A camera's eye is [x, y, z].") : eye0;
            var target = patch["target"] != null ? Point3(patch["target"], target0) ?? throw new CommandException("A camera's target is [x, y, z].") : target0;
            foreach (var (k, v) in FromLook(eye, target)) basis[k] = v!.DeepClone();
        }
        foreach (var k in LensKeys)
            if (patch.ContainsKey(k)) { if (patch[k] == null) basis.Remove(k); else basis[k] = patch[k]!.DeepClone(); }
        return Views.Camera(basis);
    }

    /// <summary>{3D}'s lens (it keeps no pose: the session's is its): fov, ortho, twoPoint, each kept as given, the rest dropped.</summary>
    public static JsonObject? Lens(JsonObject? old, JsonObject patch)
    {
        var lens = new JsonObject();
        foreach (var k in new[] { "fov", "ortho", "twoPoint" })
        {
            var v = patch.ContainsKey(k) ? patch[k] : old?[k];
            switch (k)
            {
                case "fov" when Json.Number(v) is { } fov:
                    if (fov is not (> 1 and < 179)) throw new CommandException("A field of view is between 1° and 179°.");
                    lens[k] = fov;
                    break;
                case "ortho" when v is JsonValue ov && ov.TryGetValue<bool>(out var ortho) && ortho:
                case "twoPoint" when v is JsonValue tv && tv.TryGetValue<bool>(out var two) && two:
                    lens[k] = true;
                    break;
            }
        }
        return lens.Count == 0 ? null : lens;
    }

    /// <summary>The placed cameras whose level is <paramref name="storeyId"/>.</summary>
    public static IEnumerable<Entity> On(IModelView m, string? storeyId) => storeyId == null ? []
        : m.OfClass(Views.Class).Where(v => v.Str("kind") == "3d" && v.Str(StoreyKey) == storeyId && v.Attrs["camera"] is JsonObject c && HasPose(c));

    /// <summary>
    /// The cameras on a plan's level, on the screen only: the body at the eye (a box behind it, the lens before it, its paper size
    /// fixed), the view cone at the camera's horizontal field of view as far as the target (parallel sides for an orthographic one),
    /// a small circle at the target. Its data tells the grips the eye, the target and their heights above the level.
    /// </summary>
    public static IEnumerable<ViewMark> Marks(ViewContext c)
    {
        if (c.Kind != "plan" || c.Print) yield break;
        var storeyId = c.View.Str("storeyId");
        var level = storeyId != null && c.Model.Get(storeyId) is { } st ? st.Num("elevation") : 0;
        const string layer = "CAMERA";
        foreach (var v in On(c.Model, storeyId))
        {
            var cam = (JsonObject)v.Attrs["camera"]!;
            var (eye3, target3) = (Eye(cam), Target(cam));
            var eye = new Vec2(eye3.X, eye3.Y);
            var target = new Vec2(target3.X, target3.Y);
            var az = Json.Number(cam["azimuth"]) ?? 0;
            var d = new Vec2(Math.Cos(az), Math.Sin(az));
            var side = d.Perp;
            var u = c.Mm;
            var mk = new ViewMark(v.Id);
            // The body: 6 × 4 mm behind the eye, the lens 2 mm before it, widening.
            var back = eye - d * (6 * u);
            Vec2[] body = [eye + side * (2 * u), back + side * (2 * u), back - side * (2 * u), eye - side * (2 * u)];
            Vec2[] lens = [eye + side * (0.8 * u), eye + d * (2 * u) + side * (1.6 * u), eye + d * (2 * u) - side * (1.6 * u), eye - side * (0.8 * u)];
            mk.Fills.Add(([body], "#5b6b80"));
            mk.Polyline(body, true, layer, Pens.Default.Seen);
            mk.Polyline(lens, true, layer, Pens.Default.Seen);
            // The cone, as far as the target seen in plan (at least 10 mm on paper).
            var reach = Math.Max(Vec2.Dot(target - eye, d), 10 * u);
            var fov = (Json.Number(cam["fov"]) ?? DefaultFov) * Math.PI / 180;
            var aspect = Json.Number(cam["aspect"]) ?? DefaultAspect;
            var dash = LineStyles.DashOf("dashed");
            if (cam["ortho"] is JsonValue ov && ov.TryGetValue<bool>(out var ortho) && ortho)
            {
                var half = (Json.Number(cam["distance"]) ?? 10) * Math.Tan(fov / 2) * aspect;
                foreach (var s in new[] { 1.0, -1.0 })
                    mk.Line(eye + side * (s * half), eye + side * (s * half) + d * reach, layer, Pens.Default.Hatch, dash: dash);
                mk.Line(eye + side * half + d * reach, eye - side * half + d * reach, layer, Pens.Default.Hatch, dash: dash);
            }
            else
            {
                var halfH = Math.Atan(Math.Tan(fov / 2) * aspect);
                var spread = Math.Tan(halfH) * reach;
                var (l, r) = (eye + d * reach + side * spread, eye + d * reach - side * spread);
                mk.Line(eye, l, layer, Pens.Default.Hatch, dash: dash).Line(eye, r, layer, Pens.Default.Hatch, dash: dash).Line(l, r, layer, Pens.Default.Hatch, dash: dash);
            }
            mk.Line(eye, target, layer, Pens.Default.Hatch, dash: LineStyles.DashOf("center"));
            mk.Polyline(ViewMark.Circle(target, 1.2 * u, 16), true, layer, Pens.Default.Seen);
            mk.Snaps.AddRange([eye, target]);
            mk.Data = new JsonObject
            {
                ["camera"] = true,
                ["eye"] = new JsonArray(Math.Round(eye.X, 6), Math.Round(eye.Y, 6)),
                ["target"] = new JsonArray(Math.Round(target.X, 6), Math.Round(target.Y, 6)),
                ["eyeHeight"] = Math.Round(eye3.Z - level, 6), ["targetHeight"] = Math.Round(target3.Z - level, 6),
                ["level"] = Math.Round(level, 6),
            };
            yield return mk;
        }
    }

    static string NextName(IModelView m)
    {
        var names = m.OfClass(Views.Class).Select(v => v.Name).ToHashSet();
        var n = m.OfClass(Views.Class).Count(v => v.Str(StoreyKey) != null) + 1;
        while (names.Contains($"Camera {n}")) n++;
        return $"Camera {n}";
    }

    public static void Register(IModuleRegistry r)
    {
        // A camera put in plan (decision 5040): {eye: [x, y, z?], target: [x, y, z?], storeyId, eyeHeight? (1.60 m above the
        // level), targetHeight? (the eye's), fov?, name?}: a saved 3D view looking from the eye at the target, drawn in the level's
        // plans. With {id, storeyId}: a saved 3D view put on a level (storeyId null: taken out of the plans). One undo step.
        r.Command("view.placeCamera", "Place camera", (ctx, a) =>
        {
            if ((string?)a["id"] is { Length: > 0 } vid)
            {
                var v = ctx.Model.Get(vid) is { Class: Views.Class } x && x.Str("kind") == "3d" ? x : throw new CommandException("Only a saved 3D view is put in plan as a camera.");
                var attrs = v.CloneAttrs();
                if ((string?)a["storeyId"] is { Length: > 0 } sid)
                {
                    attrs[StoreyKey] = Spatial.Require(ctx.Model, sid, IfcClass.BuildingStorey).Id;
                    if (!HasPose(attrs["camera"] as JsonObject)) throw new CommandException("The view keeps no camera yet: keep its camera first.");
                }
                else attrs.Remove(StoreyKey);
                ctx.Replace(v.With(attrs: attrs));
                return null;
            }
            var storey = (string?)a["storeyId"] is { Length: > 0 } s ? Spatial.Require(ctx.Model, s, IfcClass.BuildingStorey)
                : Spatial.Storeys(ctx.Model).FirstOrDefault() ?? throw new CommandException("The project has no level to put a camera on.");
            var level = storey.Num("elevation");
            double Height(string key, double fallback) => a[key] == null ? fallback
                : Json.Number(a[key]) is { } h && h is > -100 and < 1000 ? h : throw new CommandException("A camera's height is in metres above its level.");
            var eyeH = Height("eyeHeight", DefaultEyeHeight);
            var targetH = Height("targetHeight", eyeH);
            var eye = Point3(a["eye"], new Vec3(0, 0, level + eyeH)) ?? throw new CommandException("Where does the camera stand? eye: [x, y].");
            var target = Point3(a["target"], new Vec3(0, 0, level + targetH)) ?? throw new CommandException("Where does the camera look? target: [x, y].");
            var camera = FromLook(eye, target);
            camera["fov"] = Json.Number(a["fov"]) is { } fov ? fov : DefaultFov;
            camera["aspect"] = DefaultAspect;
            var made = new Entity(ctx.NewId(), Views.Class, (string?)a["name"] is { Length: > 0 } name ? name : NextName(ctx.Model),
                new JsonObject { ["kind"] = "3d", ["camera"] = Views.Camera(camera), [StoreyKey] = storey.Id });
            ctx.Add(made);
            return new JsonObject { ["id"] = made.Id };
        });
    }
}

/// <summary>A placed camera carried by Move, Rotate, Mirror and Copy in plan: its eye and its target together, their heights kept.</summary>
public sealed class CameraPlacement : IElementPlacement
{
    public bool Handles(Entity e) => e.Class == Views.Class && e.Str("kind") == "3d" && e.Str(Cameras.StoreyKey) != null && Cameras.HasPose(e.Attrs["camera"] as JsonObject);

    static Entity Carried(Entity e, Placement2D t)
    {
        var cam = (JsonObject)e.Attrs["camera"]!;
        var (eye, target) = (Cameras.Eye(cam), Cameras.Target(cam));
        var (e2, t2) = (t.Point(new Vec2(eye.X, eye.Y)), t.Point(new Vec2(target.X, target.Y)));
        var next = (JsonObject)cam.DeepClone();
        foreach (var (k, v) in Cameras.FromLook(new Vec3(e2.X, e2.Y, eye.Z), new Vec3(t2.X, t2.Y, target.Z))) next[k] = v!.DeepClone();
        // Straight down, the azimuth is the picture's turn: it turns with the camera.
        if (Math.Abs(Math.Abs(Json.Number(cam["pitch"]) ?? 0) - Math.PI / 2) < 1e-6)
        {
            var d = t.Dir(new Vec2(Math.Cos(Json.Number(cam["azimuth"]) ?? 0), Math.Sin(Json.Number(cam["azimuth"]) ?? 0)));
            next["azimuth"] = Math.Atan2(d.Y, d.X);
        }
        var attrs = e.CloneAttrs();
        attrs["camera"] = Views.Camera(next);
        return e.With(attrs: attrs);
    }

    public void Transform(ICommandContext ctx, Entity e, Placement2D t, IReadOnlySet<string> moving) => ctx.Replace(Carried(e, t));

    public string? Copy(ICommandContext ctx, Entity e, Placement2D t)
    {
        var moved = Carried(e, t);
        var copy = new Entity(ctx.NewId(), e.Class, Views.CopyName(ctx.Model, e.Name, e.Class), moved.CloneAttrs(), e.PredefinedType);
        ctx.Add(copy);
        return copy.Id;
    }
}
