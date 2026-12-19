using System.Text.Json.Nodes;
using Lapin.Geometry;
using Lapin.Model;

namespace Lapin.Platform;

/// <summary>
/// Which texture mapping a part takes (GitHub #265, #266, #245; decision 3935), for the 3D view and every mesh export alike
/// (<see cref="TextureProjection"/> works the coordinates out).
/// <list type="bullet">
/// <item>A material's default projection: its attribute <c>textureProjection</c>, <c>flat</c>, <c>cylinder</c> or <c>sphere</c>;
/// nothing stored is the box, as every project had it.</item>
/// <item>An element's own (<c>textureMap</c>): <c>{projection?, origin?: [u, v], rotation?, parts?: {"layer:0": {…}}}</c>, a part's
/// (a wall layer's) fields over the element's, field by field. <c>origin</c> is in the element's own frame as its hatch origin is
/// (<see cref="HatchOrigins"/>): along its axis from its start and up from the part's base; an element without an axis from the
/// lowest left corner of the part's bounds (along +X, up). <c>rotation</c> (degrees) is added to the material's.</item>
/// </list>
/// A part none of this touches has no mapping (null): the interface lays the box as it always did, and the exports lay the same box.
/// </summary>
public static class TextureMaps
{
    /// <summary>The material's attribute holding its default projection.</summary>
    public const string ProjectionKey = "textureProjection";

    /// <summary>The element's attribute holding its own mapping, and its parts'.</summary>
    public const string Key = "textureMap";

    public static readonly string[] Projections = ["box", "flat", "cylinder", "sphere"];

    static UvProjection? Parse(string? s) => s switch
    {
        "box" => UvProjection.Box, "flat" => UvProjection.Flat, "cylinder" => UvProjection.Cylinder, "sphere" => UvProjection.Sphere, _ => null,
    };

    /// <summary>A material's default projection (box when it sets none).</summary>
    public static UvProjection ProjectionOf(Entity? material) => Parse(material?.Str(ProjectionKey)) ?? UvProjection.Box;

    /// <summary>
    /// The mapping of an element's part made of <paramref name="materialId"/>, keyed <paramref name="key"/>, whose mesh is
    /// <paramref name="positions"/>; null when it is today's box (no projection, origin or rotation of its own).
    /// </summary>
    public static UvMapping? For(IModelView m, Entity? element, string? materialId, string? key, float[] positions)
    {
        var material = materialId != null ? m.Get(materialId) : null;
        var own = element?.Attrs[Key] as JsonObject;
        var part = key != null && own?["parts"] is JsonObject parts ? parts[key] as JsonObject : null;
        JsonNode? Field(string name) => part?.ContainsKey(name) == true ? part[name] : own?[name];
        var projection = Parse((string?)(Field("projection") as JsonValue)) ?? ProjectionOf(material);
        var turn = Json.Number(Field("rotation")) is { } t && double.IsFinite(t) ? t : 0;
        var origin = Args.TryPoint(Field("origin"));
        if (projection == UvProjection.Box && origin == null && turn == 0) return null;
        var rotation = MaterialLook.Of(material).TextureRotation + turn;
        var curve = element != null && element.Attrs["start"] is JsonArray && element.Attrs["end"] is JsonArray ? PathCurve.Of(element) : (PathCurve?)null;
        Vec3? along = curve is { Chord: > 1e-9 } c ? new Vec3(c.TangentAt(0).X, c.TangentAt(0).Y, 0) : null;
        Vec3? centre = curve is { IsArc: true } arc ? new Vec3(arc.Centre.X, arc.Centre.Y, 0) : null;
        Vec3? at = origin is { } o ? OriginPoint(curve, o, positions) : null;
        return new UvMapping(projection, rotation, at, along, centre);
    }

    /// <summary>The model point an element's origin [u, v] names: along its axis from its start (else +X from the part's lowest left corner), up from the part's base.</summary>
    public static Vec3 OriginPoint(PathCurve? curve, Vec2 o, float[] positions)
    {
        double lx = double.MaxValue, ly = double.MaxValue, lz = double.MaxValue;
        for (var i = 0; i + 2 < positions.Length; i += 3) { lx = Math.Min(lx, positions[i]); ly = Math.Min(ly, positions[i + 1]); lz = Math.Min(lz, positions[i + 2]); }
        if (lz == double.MaxValue) lx = ly = lz = 0;
        if (curve is { Chord: > 1e-9 } c) { var p = c.PointAt(o.X); return new Vec3(p.X, p.Y, lz + o.Y); }
        return new Vec3(lx + o.X, ly, lz + o.Y);
    }

    /// <summary>Whether a part has a mapping of its own (<see cref="For"/> not null), without its mesh.</summary>
    public static bool Has(IModelView m, Entity? element, string? materialId, string? key)
    {
        if (element?.Attrs[Key] is JsonObject) return For(m, element, materialId, key, []) != null;
        return materialId != null && ProjectionOf(m.Get(materialId)) != UvProjection.Box;
    }

    /// <summary>What a shared body's mapping hangs on: its materials' projections and turns (empty when all are the box).</summary>
    public static string Signature(IModelView m, IEnumerable<string?> materials)
    {
        System.Text.StringBuilder? sb = null;
        foreach (var id in materials.Distinct())
            if (id != null && m.Get(id) is { } mat && ProjectionOf(mat) is var p && p != UvProjection.Box)
                (sb ??= new()).Append(id).Append(':').Append(p).Append(':').Append(MaterialLook.Of(mat).TextureRotation).Append(';');
        return sb?.ToString() ?? "";
    }

    /// <summary>A part's mesh with its coordinates (metres) when it has a mapping of its own; null when it keeps today's box.</summary>
    public static UvMesh? Map(IModelView m, Entity? element, string? materialId, string? key, TriMesh mesh) =>
        For(m, element, materialId, key, mesh.Positions) is { } map ? TextureProjection.Map(mesh.Positions, mesh.Normals, mesh.Indices, map) : null;

    /// <summary>Whether a projection is one this module knows ("box" included), for the commands.</summary>
    public static string CheckProjection(string? s) =>
        s is { } p && Parse(p.Trim().ToLowerInvariant()) != null ? p.Trim().ToLowerInvariant() : throw new CommandException($"A texture projection is {string.Join(", ", Projections)}.");

    public static void Register(IModuleRegistry r)
    {
        // {id | ids, part?: "layer:0", projection?: box|flat|cylinder|sphere|null, origin?: [u, v]|null, rotation?: degrees|null, clear?: true}
        // → null. Sets the elements' own texture mapping, or a part's (a wall layer's); a field given null goes back to the
        // element's (for a part) or the material's; clear takes it all off (the part's, or the element's whole). One undo step.
        r.Command("element.setTextureMap", "Texture mapping", (ctx, a) =>
        {
            var ids = Args.Ids(a);
            if (ids.Count == 0) throw new CommandException("Name the element (id or ids).");
            var partKey = (string?)a["part"];
            var set = new JsonObject();
            if (a.ContainsKey("projection")) set["projection"] = a["projection"] == null ? null : CheckProjection((string?)a["projection"]);
            if (a.ContainsKey("origin"))
                set["origin"] = a["origin"] == null ? null : Args.TryPoint(a["origin"]) is { } o ? new JsonArray(o.X, o.Y) : throw new CommandException("A texture origin is [u, v] in metres, or null.");
            if (a.ContainsKey("rotation"))
                set["rotation"] = a["rotation"] == null ? null
                    : Json.Number(a["rotation"]) is { } t && double.IsFinite(t) && t >= -360 && t <= 360 ? t : throw new CommandException("A texture's rotation is -360 to 360 degrees.");
            var clear = (bool?)a["clear"] == true;
            if (!clear && set.Count == 0) throw new CommandException("Give a projection, an origin or a rotation (or clear).");
            foreach (var id in ids)
            {
                var e = ctx.Model.Get(id) ?? throw new CommandException("The element is not in the project.");
                var attrs = e.CloneAttrs();
                var map = attrs[Key] is JsonObject old ? (JsonObject)old.DeepClone() : new JsonObject();
                JsonObject target = map;
                if (partKey != null)
                {
                    var parts = map["parts"] as JsonObject ?? new JsonObject();
                    target = parts[partKey] as JsonObject ?? new JsonObject();
                    if (clear) target = new JsonObject();
                    parts[partKey] = target;
                    map["parts"] = parts;
                }
                else if (clear) { map.Remove("projection"); map.Remove("origin"); map.Remove("rotation"); if (set.Count == 0) map.Remove("parts"); }
                foreach (var (k, v) in set) { if (v == null) target.Remove(k); else target[k] = v.DeepClone(); }
                // What says nothing is not kept: an empty part, an empty map.
                if (map["parts"] is JsonObject ps)
                {
                    foreach (var k in ps.Where(kv => kv.Value is JsonObject { Count: 0 }).Select(kv => kv.Key).ToList()) ps.Remove(k);
                    if (ps.Count == 0) map.Remove("parts");
                }
                if (map.Count == 0) attrs.Remove(Key); else attrs[Key] = map;
                ctx.Replace(e.With(attrs: attrs));
            }
            return null;
        });
    }
}
