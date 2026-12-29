using System.Globalization;
using System.Text.Json.Nodes;
using Lapin.Geometry;
using Lapin.Model;
using Lapin.Platform;
using Lapin.Platform.Lighting;

namespace Lapin.Mesh;

/// <summary>
/// A light as the exports write it (docs/plan-render-bridge.md, R1): the element it belongs to, a glTF kind (point, spot,
/// directional), its intensity in the units KHR_lights_punctual asks (candela for a point or a spot, lux for the sun), its
/// colour (linear RGB, its largest channel 1), where it is (Z up, metres, from the export's origin), which way it points and
/// its "across" (a spot's or a panel's C 0°), a spot's cone (half angles, radians), and what it was in Lapin (point, spot,
/// area) with its profile, for the notes.
/// </summary>
public sealed record MeshLight(string ElementId, string Kind, double Intensity, (double R, double G, double B) Color, Vec3 Position, Vec3 Aim, Vec3 Across,
    double Inner = 0, double Outer = 0, string Source = "point", string? Profile = null)
{
    /// <summary>The name of its node and light: stable from one export to the next, the element's GlobalId behind it.</summary>
    public string Name => ElementId.Length == 0 ? "Sun" : "Light " + ElementId;
}

/// <summary>
/// A saved 3D view's camera as the exports write it: the view's name and id, where it stands and what it looks at (Z up,
/// metres, from the export's origin), perspective or orthographic, its vertical field of view (radians), the window's
/// width over height when the view knows it, and the half height an orthographic camera sees (metres).
/// </summary>
public sealed record MeshCamera(string Name, string ViewId, Vec3 Eye, Vec3 Target, bool Ortho, double YFov, double? Aspect, double HalfHeight);

/// <summary>
/// The lights and cameras of a mesh export (R1 of docs/plan-render-bridge.md, the file part of S6 in docs/plan-render.md),
/// taken as the 3D view takes them (ui/src/viewport/lights3d.ts and camera.ts), so a renderer opens the file lit and
/// framed as Lapin shows it.
/// </summary>
public static class MeshLights
{
    /// <summary>The sun's illuminance on a surface facing it, lux: daylight's ~100 000 lx, the value the 3D view stands its sun for (LUX_UNIT in lights3d.ts).</summary>
    public const double SunLux = 100_000;

    /// <summary>The camera's near plane (m), as the 3D view's shadow cameras take it.</summary>
    public const double ZNear = 0.05;

    /// <summary>An orthographic camera's far plane (m): glTF asks for one; far past any building.</summary>
    public const double OrthoZFar = 10_000;

    /// <summary>The 3D view's field of view when a saved view keeps none (degrees; camera.ts).</summary>
    public const double DefaultFov = 45;

    /// <summary>The 3D view's window when a saved view keeps no aspect (camera.ts), for an orthographic camera's width.</summary>
    public const double DefaultAspect = 16.0 / 9.0;

    /// <summary>
    /// The lights of the elements the scene carries, those on and giving light, shifted by the export's origin; what glTF
    /// cannot carry said in <paramref name="notes"/> (panels as spots, profiles as cones).
    /// </summary>
    public static List<MeshLight> Of(IQueryContext q, IReadOnlySet<string> carried, (double X, double Y, double Z) origin, List<string> notes)
    {
        var o = new List<MeshLight>();
        if (carried.Count == 0) return o;
        var m = q.Model;
        int areas = 0, profiled = 0;
        foreach (var s in Lights.Sources(q))
        {
            // A light placed for rendering has no body to carry: it goes with what the scene carries.
            if (!s.Spec.On || s.Spec.Lumens <= 0 || !carried.Contains(s.ElementId) && m.Get(s.ElementId)?.Class != RenderLights.Class) continue;
            var profile = s.Spec.Profile is { Length: > 0 } key ? Lights.Profile(m, key) : null;
            var light = Convert(s, profile, origin);
            if (s.Spec.Kind == "area" && profile == null) areas++;
            if (profile != null) profiled++;
            o.Add(light);
        }
        if (areas > 0) notes.Add($"{areas} area light{(areas == 1 ? "" : "s")} written as spot{(areas == 1 ? "" : "s")}: glTF has no panel light (a half sphere's cone, the panel's lumens in it).");
        if (profiled > 0) notes.Add($"{profiled} light{(profiled == 1 ? "" : "s")} with a profile (IES) written as {(profiled == 1 ? "a spot or a point" : "spots or points")} with the profile's cone: glTF carries no distribution.");
        return o;
    }

    /// <summary>
    /// One light in glTF's terms, as the 3D view draws it (LightRig.update in lights3d.ts):
    /// <list type="bullet">
    /// <item>a point: Φ / 4π candela (an even light over the sphere);</item>
    /// <item>a spot: its lumens spread evenly in its field, Φ / (2π (1 − cos(field/2))) candela; the cone's outer half angle
    /// half the field (2°–170°, as the view holds it), its inner half the beam;</item>
    /// <item>a panel (area) without a profile: glTF has no panel, so a spot over the half sphere it lights (outer π/2, inner 0)
    /// with Φ / 2π candela, which is the view's own stand-in for a panel past its budget (a point at twice the even light's);</item>
    /// <item>a profile (IES or built-in): a spot with the profile's field (half of it held to 5°–85°) and its beam's softness,
    /// Φ / 4π times the profile's peak scale; one that reaches behind (a pendant's), a point at Φ / 4π.</item>
    /// </list>
    /// </summary>
    public static MeshLight Convert(LightSource s, LightProfile? profile, (double X, double Y, double Z) origin)
    {
        var spec = s.Spec;
        var (r, g, b) = Kelvin.Rgb(spec.Kelvin);
        var at = new Vec3(s.Position.X - origin.X, s.Position.Y - origin.Y, s.Position.Z - origin.Z);
        MeshLight Make(string kind, double cd, double inner = 0, double outer = 0) =>
            new(s.ElementId, kind, cd, (r, g, b), at, s.Aim, s.Across, inner, outer, spec.Kind, profile?.Key);
        var lm = spec.Lumens;
        // A material shining from its whole surface: its lumens every way from its middle, as a point (glTF has no glowing light).
        if (spec.Surface) return Make("point", PointCandela(lm));
        if (profile != null)
        {
            if (spec.Kind == "spot" || profile.FieldAngle is > 0 and < 180)
            {
                var cone = Math.Clamp(profile.FieldAngle / 2, 5, 85) * Math.PI / 180;
                var penumbra = profile.BeamAngle > 0 ? Math.Clamp(1 - profile.BeamAngle / Math.Max(profile.FieldAngle, 1), 0.05, 1) : 0.6;
                return Make("spot", PointCandela(lm) * profile.Scale, Inner(cone * (1 - penumbra), cone), cone);
            }
            return Make("point", PointCandela(lm));
        }
        if (spec.Kind == "spot")
        {
            var field = Math.Clamp(spec.Field, 2, 170);
            var outer = field * Math.PI / 360;
            return Make("spot", SpotCandela(lm, field), Inner(Math.Min(spec.Beam, field) * Math.PI / 360, outer), outer);
        }
        if (spec.Kind == "area") return Make("spot", SpotCandela(lm, 180), 0, Math.PI / 2);
        return Make("point", PointCandela(lm));
    }

    /// <summary>An even light's intensity: Φ / 4π candela (pointCandela in lights3d.ts).</summary>
    public static double PointCandela(double lumens) => lumens / (4 * Math.PI);

    /// <summary>A spot's, its lumens even in its field (full angle, degrees): Φ / (2π (1 − cos(θ/2))) candela (spotCandela in lights3d.ts).</summary>
    public static double SpotCandela(double lumens, double fieldDeg) => lumens / (2 * Math.PI * (1 - Math.Cos(Math.Clamp(fieldDeg, 1, 180) * Math.PI / 360)));

    /// <summary>The inner half angle kept under the outer, as glTF asks (inner &lt; outer).</summary>
    static double Inner(double inner, double outer) => Math.Max(0, Math.Min(inner, outer * 0.999));

    /// <summary>The saved 3D views' cameras (perspective, or orthographic when the view is), each named as its view, shifted by the export's origin.</summary>
    public static List<MeshCamera> Cameras(IModelView m, (double X, double Y, double Z) origin)
    {
        var o = new List<MeshCamera>();
        foreach (var v in m.OfClass(Views.Class))
        {
            if (v.Str("kind") != "3d" || v.Attrs["camera"] is not JsonObject c) continue;
            if (Json.Number(c["azimuth"]) is not { } az || Json.Number(c["pitch"]) is not { } pitch || c["target"] is not JsonArray { Count: >= 3 } t) continue;
            var distance = Math.Max(0.01, Json.Number(c["distance"]) ?? 30);
            var target = new Vec3((Json.Number(t[0]) ?? 0) - origin.X, (Json.Number(t[1]) ?? 0) - origin.Y, (Json.Number(t[2]) ?? 0) - origin.Z);
            var eye = target - Look(az, pitch) * distance;
            var fov = (Json.Number(c["fov"]) is { } f && f is > 1 and < 179 ? f : DefaultFov) * Math.PI / 180;
            var aspect = Json.Number(c["aspect"]) is { } a && a is > 0.05 and < 20 ? a : (double?)null;
            var ortho = c["ortho"] is JsonValue ov && ov.TryGetValue<bool>(out var x) && x;
            // The orthographic view is 2·distance·tan(fov/2) high (camera.ts, at zoom 1): glTF's ymag is half of it.
            o.Add(new MeshCamera(v.Name, v.Id, eye, target, ortho, fov, aspect, distance * Math.Tan(fov / 2)));
        }
        return o;
    }

    /// <summary>The look of a camera's azimuth and pitch (unit; camera.ts, lookOf): azimuth 0 along +X, π/2 along +Y; pitch below 0 down.</summary>
    public static Vec3 Look(double azimuth, double pitch) => new(Math.Cos(azimuth) * Math.Cos(pitch), Math.Sin(azimuth) * Math.Cos(pitch), Math.Sin(pitch));

    /// <summary>
    /// The project's sun on a day (yyyy-MM-dd; today when none) at a local hour (14:00 when none, the Sun panel's own default,
    /// ui/src/modules/core/sun.ts), as a directional light: SunLux, the 3D view's colour for its height (sunColour in render3d.ts),
    /// pointing from the sun. Null, with a note, when the sun is down then.
    /// </summary>
    public static MeshLight? Sun(IModelView m, string? date, double? hour, List<string> notes)
    {
        var day = DateOnly.TryParseExact(date ?? "", "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var d) ? d : DateOnly.FromDateTime(DateTime.Now);
        var h = hour is { } x && double.IsFinite(x) ? Math.Clamp(x, 0, 24) : 14;
        var (lon, lat, _) = Lapin.Platform.Sun.Place(m);
        var pos = Lapin.Platform.Sun.At(Lapin.Platform.Sun.Utc(day, h, Lapin.Platform.Sun.ZoneOf(lon), Lapin.Platform.Sun.InEurope(lon, lat)), lat, lon);
        var when = $"{day:yyyy-MM-dd} at {(int)h:00}:{(int)Math.Round(h % 1 * 60) % 60:00}";
        if (!pos.Up) { notes.Add($"The sun is down on {when}: the file has no sun."); return null; }
        var toward = Lapin.Platform.Sun.Direction(m, pos);
        // sunColour (render3d.ts): warm low, white high, between 2° and 30°; sRGB there, linear here.
        var t = Math.Clamp((pos.Altitude - 2) / 28, 0, 1);
        t = t * t * (3 - 2 * t);
        var colour = (1.0, (double)GltfWriter.Linear((float)(0.62 + 0.35 * t)), (double)GltfWriter.Linear((float)(0.36 + 0.56 * t)));
        var across = Vec3.Cross(Vec3.UnitZ, toward).Normalized() is { } a && a != Vec3.Zero ? a : new Vec3(1, 0, 0);
        notes.Add($"The sun of {when}: {pos.Altitude:0.0}° high, {pos.Azimuth:0}° from north, {SunLux:N0} lux.");
        return new MeshLight("", "directional", SunLux, colour, Vec3.Zero, -toward, across, Source: "sun");
    }
}
