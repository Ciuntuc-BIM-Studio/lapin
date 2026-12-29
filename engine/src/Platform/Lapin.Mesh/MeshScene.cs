using System.Text.Json.Nodes;
using Lapin.Geometry;
using Lapin.Model;
using Lapin.Platform;

namespace Lapin.Mesh;

/// <summary>
/// What a mesh export takes: its format (glb, gltf, usdz, usda, dae, obj, frag), what it shows
/// (a 3D view's visible elements, else the whole model), at the end of which
/// phase, whether the elements' edges go too, and where the origin is: the
/// project's base point (the default), its internal origin, or the survey
/// point's real coordinates (on the root, never in the vertices).
/// "As the view shows it", the interface adds what only it knows of the view in
/// front: <see cref="Hidden"/>, the elements it does not draw (the storeys it does
/// not show, by the rule of ui/src/viewport/storeys3d.ts, and what is hidden or
/// isolated for now), and <see cref="Planes"/>, the planes it cuts the model by
/// (the cut above the storeys shown, a section shown in 3D, the section box),
/// which cut the export too, closed by <see cref="SectionCaps"/> in the parts'
/// materials unless <see cref="Caps"/> is off. <see cref="Layers"/>: which layers of
/// layered elements go (all, noFinishes, core; docs/view-styles.md); without it, a 3D
/// view's export takes the view's own layers mode, and the whole model every layer.
/// <see cref="Ids"/>: only these elements (their GlobalIds, which are Lapin's element ids; an assembly brings the parts it
/// aggregates), on top of everything else that filters; null, the default, is everything, exactly as without the option.
/// <see cref="Lights"/>, <see cref="Cameras"/>, <see cref="Sun"/> (GLB and glTF only, docs/plan-render-bridge.md R1): the lights of the
/// elements carried (KHR_lights_punctual), the saved 3D views' cameras, and the project's sun on <see cref="SunDate"/> at
/// <see cref="SunHour"/> as a directional light. Off here, so a scene built for something else (an HTML page, Speckle) stays as it
/// was; <c>project.exportMesh</c> turns the lights and cameras on unless asked otherwise (<see cref="From"/>).
/// </summary>
public sealed record MeshExportOptions(string Format = "glb", string? ViewId = null, string? Phase = null, bool Edges = false, string Origin = "base",
    IReadOnlySet<string>? Hidden = null, IReadOnlyList<ClipPlane>? Planes = null, bool Caps = true, string? Layers = null, bool Voids = false, bool PointClouds = false,
    IReadOnlyList<string>? Ids = null, bool Lights = false, bool Cameras = false, bool Sun = false, string? SunDate = null, double? SunHour = null)
{
    /// <summary>Whether the format carries lights and cameras: glTF's, and a registered format's (those it honours, <see cref="MeshFormats"/>).</summary>
    public bool CarriesLights => Format is "glb" or "gltf" || Registered;

    /// <summary>A format a module registered (<see cref="MeshExportHooks"/>), its options already narrowed to those it honours.</summary>
    public bool Registered { get; init; }

    /// <summary>
    /// The realistic look the interface gave (a render link's, docs/plan-render-bridge.md R5): the materials' drawn textures in any
    /// format, and, in GLB and glTF when <see cref="RealisticLook.Frame.Plants"/>, the plantings' detailed plants in place of their
    /// bodies (those still the model's). Null, the default, exports as before.
    /// </summary>
    public RealisticLook.Frame? Realistic { get; init; }

    /// <summary>
    /// Whether elements of the same shape share one mesh, each a node moved to its place (glTF, USD, COLLADA; docs/plan-instancing.md,
    /// <see cref="MeshInstancing"/>). Off by default: every element its own mesh, as before.
    /// </summary>
    public bool Instances { get; init; }

    /// <summary>Whether the format carries the realistic plants (instanced: glTF's nodes, USD's PointInstancers).</summary>
    public bool CarriesPlants => Format is "glb" or "gltf" or "usdz" or "usda";

    public static readonly string[] Formats = ["glb", "gltf", "usdz", "usda", "dae", "obj", "stl", "3mf", "frag", "bos"];
    public static readonly string[] Origins = ["base", "internal", "survey"];

    /// <summary>The options a call asks for; <paramref name="services"/>, the product's, to take a format a module registered (<see cref="MeshExportHooks"/>).</summary>
    public static MeshExportOptions From(JsonObject p, IServices? services = null)
    {
        var format = ((string?)p["format"] ?? "glb").ToLowerInvariant();
        if (!Formats.Contains(format) && (services == null || MeshFormats.Registered(services, format) == null)) throw new CommandException(MeshFormats.NotHere(format));
        var origin = (string?)p["origin"] ?? "base";
        if (!Origins.Contains(origin)) throw new CommandException($"„{origin}” is not base, internal or survey.");
        var hidden = (p["hidden"] as JsonArray)?.Select(x => x is JsonValue jv && jv.TryGetValue<string>(out var s) ? s : null).OfType<string>().ToHashSet();
        return new(format, (string?)p["viewId"] is { Length: > 0 } v ? v : null, (string?)p["phase"] is { Length: > 0 } ph ? ph : null,
            p["edges"] is JsonValue ev && ev.TryGetValue<bool>(out var e) && e, origin,
            hidden is { Count: > 0 } ? hidden : null, PlanesOf(p["planes"]) is { Count: > 0 } planes ? planes : null,
            !(p["caps"] is JsonValue cv && cv.TryGetValue<bool>(out var c) && !c),
            p["layers"] is { } l ? ViewStyles.LayersOf(l) : null,
            p["voids"] is JsonValue vv && vv.TryGetValue<bool>(out var voids) && voids,
            p["pointClouds"] is JsonValue pv && pv.TryGetValue<bool>(out var clouds) && clouds,
            // The elements chosen (a client syncing a few, decision 931): an array, even empty, chooses; no array is everything.
            (p["ids"] as JsonArray)?.Select(x => x is JsonValue jv && jv.TryGetValue<string>(out var s) ? s : null).OfType<string>().Distinct().ToList(),
            // The lights and the saved views' cameras go unless asked not to; the sun only when asked (R1).
            Flag(p, "lights", true), Flag(p, "cameras", true), Flag(p, "sun", false),
            (string?)p["sunDate"] is { Length: > 0 } sd ? sd : null, Json.Number(p["sunHour"]) is { } sh && double.IsFinite(sh) ? sh : null)
        {
            // Repeated shapes as one mesh with a node each (glTF, USD, COLLADA): only when asked, the files as before otherwise.
            Instances = Flag(p, "instances", false),
        };
    }

    static bool Flag(JsonObject p, string key, bool fallback) => p[key] is JsonValue v && v.TryGetValue<bool>(out var b) ? b : fallback;

    /// <summary>Clipping planes as the 3D view gives them: [{normal: [x, y, z], constant}] (at most twelve; a malformed one is skipped).</summary>
    public static List<ClipPlane> PlanesOf(JsonNode? n)
    {
        var o = new List<ClipPlane>();
        if (n is not JsonArray list) return o;
        foreach (var item in list)
        {
            if (o.Count == 12) break;
            if (item is not JsonObject p || p["normal"] is not JsonArray { Count: 3 } v || Json.Number(p["constant"]) is not { } k || !double.IsFinite(k)) continue;
            if (Json.Number(v[0]) is not { } x || Json.Number(v[1]) is not { } y || Json.Number(v[2]) is not { } z) continue;
            var normal = new Vec3(x, y, z);
            if (double.IsFinite(normal.Length) && normal.Length > 1e-12) o.Add(new ClipPlane(normal, k));
        }
        return o;
    }

    /// <summary>The file's extension: OBJ goes out as a zip with its MTL and images; a registered format's is its first (<see cref="MeshExport.Write"/> answers it).</summary>
    public string Extension => Format == "obj" ? "zip" : Format;
}

/// <summary>A material's own image: its file as it came (PNG or JPEG), its name, and how large it lies on the model (metres).</summary>
public sealed record MeshTexture(string Name, string Mime, byte[] Bytes, double Width, double Height);

/// <summary>
/// A material as the exports write it: its name (exactly the project's, so a renderer swaps it by name), its colour (0–1) and
/// opacity, the IFC category it has, its own image, and how it renders (<see cref="MaterialLook"/>: roughness, metalness, glass).
/// </summary>
public sealed record MeshMaterial(string Name, float R, float G, float B, float Alpha, string? Category, MeshTexture? Texture = null, MaterialLook? Look = null)
{
    public MaterialLook Pbr => Look ?? MaterialLook.Plain;

    /// <summary>
    /// What it is in the project: the Lapin material's id, or "colour:#rrggbb" for a part without a material; null for one the
    /// export adds (the opening voids'). A render link keeps the name it first wrote under it (docs/plan-render-bridge.md R2).
    /// </summary>
    public string? Key { get; init; }

    /// <summary>Its normal map (tangent space, OpenGL's green up, as glTF takes it), laid on as its texture is; null for none.</summary>
    public MeshTexture? NormalMap { get; init; }

    /// <summary>Its bump map (a height image, white high), laid on as its texture is; null for none.</summary>
    public MeshTexture? BumpMap { get; init; }

    /// <summary>Its roughness map (grey: white rough), which its roughness multiplies, laid on as its texture is; null for none.</summary>
    public MeshTexture? RoughnessMap { get; init; }

    /// <summary>Its ambient occlusion map (grey: white open, black shut in), laid on as its texture is; null for none.</summary>
    public MeshTexture? OcclusionMap { get; init; }

    /// <summary>Cut out where its image's alpha is under this (glTF's alphaMode MASK: leaves on cards); null, opaque or blended by its opacity.</summary>
    public float? AlphaCutoff { get; init; }

    /// <summary>Whether its faces need texture coordinates: an image of any kind.</summary>
    public bool Mapped => Texture != null || NormalMap != null || BumpMap != null || RoughnessMap != null || OcclusionMap != null;

    /// <summary>Its images by what they are for (color, normal, bump, roughness, ao), those it has.</summary>
    public IEnumerable<(string Kind, MeshTexture Texture)> Maps()
    {
        if (Texture != null) yield return ("color", Texture);
        if (NormalMap != null) yield return ("normal", NormalMap);
        if (BumpMap != null) yield return ("bump", BumpMap);
        if (RoughnessMap != null) yield return ("roughness", RoughnessMap);
        if (OcclusionMap != null) yield return ("ao", OcclusionMap);
    }
}

/// <summary>
/// One material's triangles of an element: flat shaded (vertices per face), positions and normals Z up, metres, from the export's origin;
/// texture coordinates (u, v per vertex) when its material has an image.
/// </summary>
/// <summary>A point cloud in an export: its points (x y z each, metres, Z up) and their colours (r g b bytes).</summary>
public sealed record MeshCloud(string Name, float[] Positions, byte[] Colors);

public sealed record MeshPart(int Material, float[] Positions, float[] Normals, int[] Indices, float[]? Uvs = null);

/// <summary>
/// An element: its GlobalId, name, IFC class (the class it is exported as) and type, its parts by material, and its edges as
/// segments (when asked for). An assembly (a Studio box with its bottom and top, docs/plan-studio-thick.md) has no parts of its
/// own: its <see cref="Children"/> are the elements it aggregates, which every format writes as a group node containing them.
/// </summary>
public sealed record MeshElement(string GlobalId, string Name, string IfcClass, string? Type, List<MeshPart> Parts, float[] Edges, List<MeshElement>? Children = null)
{
    public bool IsAssembly => Children is { Count: > 0 };

    /// <summary>A planting's detailed plants (the realistic look, docs/plan-render-bridge.md R5), each a node under the element's; null for none.</summary>
    public List<MeshPlant>? Plants { get; init; }

    /// <summary>The element and, after it, its children, in depth.</summary>
    public IEnumerable<MeshElement> Flatten() => Children == null ? [this] : new[] { this }.Concat(Children.SelectMany(c => c.Flatten()));
}

/// <summary>A storey (or the site, for what stands on none) with its elements.</summary>
public sealed record MeshGroup(string GlobalId, string Name, string IfcClass, double Elevation, List<MeshElement> Elements);

/// <summary>
/// The scene every mesh format writes (docs/plan-mesh-export.md): the
/// project and building, a group per storey (and the site's), an element per
/// visible element with its parts merged by material, the materials, and the
/// root's offset to real coordinates (the survey point's, when asked).
/// Coordinates are metres, Z up, as the model has them; a writer turns them
/// as its format asks (glTF: Y up).
/// </summary>
public sealed record MeshScene(string Project, string Building, List<MeshGroup> Groups, List<MeshMaterial> Materials, (double X, double Y, double Z) RootOffset, List<string> Notes, (double X, double Y, double Z) Origin = default)
{
    /// <summary>The point clouds taken along when the export asks (decision 396): a sample of each, in the export's coordinates.</summary>
    public List<MeshCloud> Clouds { get; init; } = [];

    /// <summary>Whether the writers share one mesh among elements of the same shape (<see cref="MeshExportOptions.Instances"/>).</summary>
    public bool Instanced { get; init; }

    /// <summary>The elements with a body (an assembly counts its parts, not itself).</summary>
    public int ElementCount => Groups.Sum(g => g.Elements.SelectMany(e => e.Flatten()).Count(e => e.Parts.Count > 0 || e.Plants is { Count: > 0 }));
    public int TriangleCount => Groups.Sum(g => g.Elements.SelectMany(e => e.Flatten()).Sum(e => e.Parts.Sum(p => p.Indices.Length / 3)
        + (e.Plants ?? []).Sum(p => (Prototypes[p.Prototype].Leaves.Indices.Length + (Prototypes[p.Prototype].Wood?.Indices.Length ?? 0)) / 3)));

    /// <summary>The plant prototypes the plantings' plants are drawn by (<see cref="MeshElement.Plants"/>): their geometry written once.</summary>
    public List<MeshPlantPrototype> Prototypes { get; init; } = [];

    /// <summary>The lights of the elements carried, and the sun when asked (GLB and glTF, R1): in the export's coordinates.</summary>
    public List<MeshLight> Lights { get; init; } = [];

    /// <summary>The saved 3D views' cameras (GLB and glTF, R1): in the export's coordinates.</summary>
    public List<MeshCamera> Cameras { get; init; } = [];

    /// <summary>
    /// The elements straight under the building, without a node per storey (a render link's "Flat", docs/plan-render-bridge.md R2:
    /// an element moved to another storey keeps its parent, so a renderer keeps what was set on it). GLB and glTF honour it; a
    /// registered format's writer reads it.
    /// </summary>
    public bool Flat { get; init; }

    /// <summary>With <see cref="MeshExportOptions.Ids"/>: the ids asked for that the model does not have; null without them.</summary>
    public IReadOnlyList<string>? UnknownIds { get; init; }

    /// <summary>With <see cref="MeshExportOptions.Ids"/>: the ids the model has that the export does not carry (hidden, out of the phase, no body, not an element).</summary>
    public IReadOnlyList<string>? SkippedIds { get; init; }

    /// <summary>The session's visible elements as a scene.</summary>
    /// <summary>
    /// Where an export's origin is in the model (internal: 0; base: the base point; survey: the survey point) and what its root
    /// adds back to reach real coordinates; a survey asked of a project without its coordinates falls back to the base point.
    /// </summary>
    public static ((double X, double Y, double Z) At, (double X, double Y, double Z) Root, bool NoSurvey) OriginOf(IModelView m, string origin)
    {
        var basePoint = Location.Base(m);
        var at = origin == "internal" ? (0.0, 0.0, 0.0) : (basePoint.At.X, basePoint.At.Y, basePoint.Elevation);
        if (origin != "survey") return (at, (0, 0, 0), false);
        return Location.Survey(m) is { Easting: { } e, Northing: { } n } survey ? ((survey.At.X, survey.At.Y, 0), (e, n, survey.Elevation), false) : (at, (0, 0, 0), true);
    }

    public static MeshScene Build(Session session, MeshExportOptions o) => Build(session.Reader, o);

    /// <summary>
    /// The visible elements as a scene, read through a query's view of the session: what a module asks for (the Speckle
    /// connector sends this same scene, docs/plan-speckle.md), as the exports do through <see cref="Build(Session, MeshExportOptions)"/>.
    /// </summary>
    public static MeshScene Build(IQueryContext q, MeshExportOptions o)
    {
        var m = q.Model;
        var notes = new List<string>();
        var project = Spatial.Project(m);
        var view = o.ViewId == null ? null
            : o.ViewId == GraphicsSets.View3d ? GraphicsSets.As3dView(m)
            : m.Get(o.ViewId) is { Class: Views.Class } v && v.Str("kind") == "3d" ? v : throw new CommandException("A 3D export takes a 3D view, or the whole model.");
        var vg = view == null ? null : VisibilityGraphics.Of(m, view);
        var hidden = (view?.Attrs["hiddenElements"] as JsonArray)?.Select(x => (string?)x).OfType<string>().ToHashSet() ?? [];
        if (o.Hidden != null) hidden.UnionWith(o.Hidden);
        var planes = MeshClip.Unit(o.Planes ?? []);
        var filters = q.Services.All<IViewElementFilter>();
        var options = DesignOptions.Any(m);
        var reader = q;
        IReadOnlyList<IViewPartFilter> partFilters = view == null ? [] : q.Services.All<IViewPartFilter>();
        // The layers a 3D view shows (its style's, or its own), the parts it leaves out left out here too.
        var layers = o.Layers ?? (view != null ? ViewStyles.Of(m, view).Layers : "all");
        var bands = new Dictionary<string, IReadOnlyList<LayerBand>?>();
        // Each id asked for with what it brings: an assembly its parts, a storey, building or site what it contains.
        var reach = o.Ids?.ToDictionary(id => id, id => Reach(m, id));
        var only = reach?.Values.SelectMany(r => r.Ids).ToHashSet();

        // Where the export's origin is in the model, and what the root adds back to reach real coordinates.
        var ((ox, oy, oz), root, noSurvey) = OriginOf(m, o.Origin);
        if (noSurvey) notes.Add("The project has no survey point with its coordinates: the export is from the base point.");

        var materials = new List<MeshMaterial>();
        var materialIndex = new Dictionary<string, int>();
        int MaterialOf(GeometryPart p)
        {
            var mat = p.Material != null ? m.Get(p.Material) : null;
            var key = mat?.Id ?? "colour:" + p.Color;
            if (materialIndex.TryGetValue(key, out var i)) return i;
            var (r, g, b) = Rgb(mat != null ? Lapin.Platform.Materials.ColorOf(mat) : p.Color);
            // A part without a material of its own renders as its colour; one with a material, as the material's look.
            var look = mat != null ? MaterialLook.Of(mat) : MaterialLook.Plain;
            var alpha = 1 - Math.Clamp(look.Transparency, 0, 1);
            // Its own image, its normal map and its bump map, all at the material's size.
            MeshTexture? ImageOf(string key, string what)
            {
                if (mat == null || Images.Of(m, mat, key) is not { } image) return null;
                var size = Images.SizeOf(mat);
                try { return new MeshTexture(image.Name, image.Str("mime") ?? "image/png", Images.Bytes(image), size[0], size[1]); }
                catch (FormatException) { notes.Add($"The {what} of „{mat.Name}” could not be read: the material goes out without it."); return null; }
            }
            // Its own image, else the texture the realistic view draws it with (a render link's, R5).
            var texture = ImageOf("textureImage", "image") ?? (mat != null ? o.Realistic?.Look.TextureOf(mat) : null);
            materials.Add(new MeshMaterial(mat?.Name ?? "Colour " + p.Color.TrimStart('#'), r, g, b, (float)alpha, mat?.Str("category"), texture, look)
            {
                Key = key,
                NormalMap = ImageOf("normalImage", "normal map"), BumpMap = ImageOf("bumpImage", "bump map"),
                RoughnessMap = ImageOf("roughnessImage", "roughness map"), OcclusionMap = ImageOf("aoImage", "occlusion map"),
            });
            return materialIndex[key] = materials.Count - 1;
        }

        var groups = new Dictionary<string, MeshGroup>();
        foreach (var s in Spatial.Storeys(m))
            groups[s.Id] = new MeshGroup(s.Id, s.Name, IfcClass.BuildingStorey, s.Num("elevation"), []);
        var site = m.OfClass(IfcClass.Site).FirstOrDefault();
        var siteGroup = new MeshGroup(site?.Id ?? "site", site?.Name ?? "Site", IfcClass.Site, 0, []);

        var elementOf = new Dictionary<string, (MeshGroup Group, MeshElement Element)>();
        // The realistic plants (R5): in glTF, unless the view draws its plants as a maquette's (decision 818).
        var realistic = o.Realistic is { Plants: true } frame && !(vg?.Maquette ?? false) ? frame : null;
        var plantings = new Plantings(materials, materialIndex, o.Realistic);
        foreach (var e in m.Entities.ToList())
        {
            if (only != null && !only.Contains(e.Id)) continue;
            if (!IsElement(q, e) || !InPhase(project, e, o.Phase) || hidden.Contains(e.Id)) continue;
            if (Links.Of(m, e) is { } link && !Links.Visible(link)) continue;
            // Rooms are volumes of air: a model without a view's graphics leaves them out, as the 3D view does.
            if (view == null && e.Class == IfcClass.Space) continue;
            // The whole model is the design as it stands: of each set of design options, the primary (docs/plan-design-options.md).
            if (view == null && options && !DesignOptions.InPrimary(m, e)) continue;
            if (view != null)
            {
                if (vg!.Hides(e)) continue;
                if (filters.Select(f => f.For(reader, view, e)).FirstOrDefault(x => x != null) is { Hide: true }) continue;
            }
            ElementGeometry? geo;
            // The plants as the view's vegetation style has them (decision 818), as the 3D view shows them.
            try { geo = vg != null ? vg.Shaped(q, e.Id, q.Geometry(e.Id)) : q.Geometry(e.Id); }
            catch (Exception ex) when (ex is ModelException or InvalidOperationException or ArgumentException) { notes.Add($"„{e.Name}” was left out: {ex.Message}"); continue; }
            // A planting the interface grew plants for, still as the model has it: its plants in place of its body, but for the parts it keeps seen.
            var grown = realistic != null && o.CarriesPlants ? realistic.PlantsOf(e.Id) : null;
            if (grown == null && o.Realistic?.Look.Holds(e.Id) == true && o.Realistic.Plants && !(vg?.Maquette ?? false)) plantings.Simple++;
            var parts = geo?.Parts.Where(p => p.Solid.Faces.Length > 0 && ViewStyles.Shows3d(m, layers, e.Id, p, bands) && !partFilters.Any(f => f.Hides(reader, view!, e, p.Key)) && !(vg?.HidesPart(e, p.Key) ?? false)
                && (grown == null || p.Key != null && grown.Keep.Contains(p.Key))).ToList() ?? [];
            if (parts.Count == 0 && grown == null) continue;
            // Cut as the view cuts it: each part's cap (in its material) closes what the planes open.
            var caps = planes.Length > 0 && o.Caps ? SectionCaps.Make(parts.Select(p => p.Solid).ToList(), planes) : null;

            var byMaterial = new Dictionary<int, List<(TriMesh Mesh, float[]? Uv)>>();
            var edges = new List<float>();
            for (var i = 0; i < parts.Count; i++)
            {
                var p = parts[i];
                var mesh = MeshClip.Clip(Tessellator.Tessellate(p.Solid), planes);
                if (caps?[i] is { Indices.Length: > 0 } cap) mesh = TriMesh.Merge([mesh, cap]);
                if (mesh.Indices.Length == 0) continue;
                var k = MaterialOf(p);
                if (o.Edges) edges.AddRange(mesh.Edges);
                // A material's image is laid on in the model's own metres, before the origin moves, by the one function the 3D view's
                // mapped parts come from (TextureProjection, decision 3935): the box, or the material's, element's or layer's own.
                float[]? uv = null;
                if (materials[k].Maps().Any(x => x.Texture != null))
                {
                    if (TextureMaps.Map(m, e, p.Material, p.Key, mesh) is { } mapped) { mesh = mesh with { Positions = mapped.Positions, Normals = mapped.Normals, Indices = mapped.Indices }; uv = mapped.Uv; }
                    else uv = TextureProjection.Box(mesh.Positions, mesh.Normals, materials[k].Pbr.TextureRotation);
                }
                (byMaterial.TryGetValue(k, out var meshes) ? meshes : byMaterial[k] = []).Add((mesh, uv));
            }
            if (byMaterial.Count == 0 && grown == null) continue;
            var meshParts = byMaterial.OrderBy(kv => kv.Key).Select(kv =>
            {
                var merged = TriMesh.Merge(kv.Value.Select(x => x.Mesh));
                var mm = materials[kv.Key];
                var uvs = mm.Maps().Select(x => x.Texture).FirstOrDefault() is { } t ? Scaled(kv.Value.SelectMany(x => x.Uv ?? []).ToArray(), t.Width, t.Height) : null;
                return new MeshPart(kv.Key, Shift(merged.Positions, ox, oy, oz), merged.Normals, merged.Indices, uvs);
            }).ToList();
            var type = m.RelatingOf(e.Id, IfcClass.RelDefinesByType)?.Name;
            var element = new MeshElement(e.Id, e.Name, ExportClass(m, e), type, meshParts, Shift([.. edges], ox, oy, oz)) { Plants = grown != null ? plantings.Of(grown, realistic!, ox, oy, oz) : null };
            var storey = Spatial.StoreyOf(m, e, followHost: true);
            var group = storey != null && groups.TryGetValue(storey.Id, out var gr) ? gr : siteGroup;
            group.Elements.Add(element);
            elementOf[e.Id] = (group, element);
        }
        Assemblies(m, elementOf);

        // The openings as solid voids, for clash tools (decision 289): a group of their own, "Opening voids", each a provision for void.
        var voidGroup = o.Voids ? VoidGroup(q, ox, oy, oz, materials, notes) : null;

        if (plantings.Simple > 0)
            notes.Add(o.CarriesPlants
                ? $"{plantings.Simple} planting{(plantings.Simple == 1 ? "" : "s")} went as {(plantings.Simple == 1 ? "its simple body" : "their simple bodies")}: the realistic plants were grown for an earlier state of {(plantings.Simple == 1 ? "it" : "them")} (Write now, or the next save, takes them)."
                : $"{o.Format.ToUpperInvariant()} carries the plantings as their simple bodies: the realistic plants go out in GLB, glTF and USD.");
        if (layers != "all") notes.Add(layers == "core" ? "The layered elements with their cores only, as the 3D view shows them." : "The layered elements without their finishes, as the 3D view shows them.");
        if (planes.Length > 0) notes.Add($"Cut as the 3D view cuts it ({planes.Length} plane{(planes.Length == 1 ? "" : "s")}){(o.Caps ? ", the cuts closed in their materials" : "")}.");
        var list = groups.Values.Where(g => g.Elements.Count > 0).ToList();
        if (siteGroup.Elements.Count > 0) list.Insert(0, siteGroup);
        if (voidGroup is { Elements.Count: > 0 }) list.Add(voidGroup);
        var carried = list.SelectMany(g => g.Elements).SelectMany(e => e.Flatten()).Select(e => e.GlobalId).ToHashSet();
        // The lights of what goes out (filtered as the geometry is: by the view, the phase, the hidden and the ids), the saved views' cameras, the sun (R1).
        var lights = new List<MeshLight>();
        if (o.CarriesLights && o.Lights) lights.AddRange(MeshLights.Of(q, carried, (ox, oy, oz), notes));
        if (o.CarriesLights && o.Sun && MeshLights.Sun(m, o.SunDate, o.SunHour, notes) is { } sun) lights.Add(sun);
        var cameras = o.CarriesLights && o.Cameras ? MeshLights.Cameras(m, (ox, oy, oz)) : [];
        var scene = new MeshScene(project?.Name ?? "Project", Spatial.Building(m)?.Name ?? "Building", list, materials, root, notes, (ox, oy, oz)) { Lights = lights, Cameras = cameras, Prototypes = plantings.Prototypes };
        if (o.Ids == null) return scene;
        return scene with
        {
            UnknownIds = o.Ids.Where(id => m.Get(id) == null).ToList(),
            // A container is skipped only when nothing it holds goes out (an empty storey); any other id, when it does not go out itself.
            SkippedIds = o.Ids.Where(id => m.Get(id) != null && (reach![id].Container ? !reach[id].Ids.Any(carried.Contains) : !carried.Contains(id))).ToList(),
        };
    }

    /// <summary>The spatial containers an id may name to bring what they hold.</summary>
    static bool IsContainer(Entity e) => e.Class is IfcClass.Site or IfcClass.Building or IfcClass.BuildingStorey;

    /// <summary>
    /// An id asked for with, after it, the parts it aggregates, in depth (an assembly's, a Studio box's; a cycle stops). A storey,
    /// a building or a site (decision 949, after 931) brings what it holds: the storeys and buildings it aggregates, the
    /// elements contained in each (IfcRelContainedInSpatialStructure), and the doors, windows and openings of those elements that
    /// no storey contains themselves (<see cref="Spatial.HostOf"/>, as plans show them). An element's id brings itself and its parts
    /// only, as before. <c>Container</c>: whether the id names a container.
    /// </summary>
    static (HashSet<string> Ids, bool Container) Reach(IModelView m, string id)
    {
        var set = new HashSet<string>();
        var container = m.Get(id) is { } first && IsContainer(first);
        var stack = new Stack<string>([id]);
        void Walk()
        {
            while (stack.Count > 0)
            {
                var x = stack.Pop();
                if (!set.Add(x) || m.Get(x) is not { } e) continue;
                if (IsContainer(e)) foreach (var held in m.RelatedOf(x, IfcClass.RelContainedInSpatialStructure)) stack.Push(held.Id);
                foreach (var part in m.RelatedOf(x, IfcClass.RelAggregates)) stack.Push(part.Id);
            }
        }
        Walk();
        if (!container) return (set, false);
        // What stands in an element it holds without being contained itself: a door in a wall, the wall's opening.
        foreach (var e in m.Entities)
            if (!set.Contains(e.Id) && Spatial.StoreyOf(m, e.Id) == null && Spatial.HostOf(m, e) is { } host && set.Contains(host.Id)) stack.Push(e.Id);
        Walk();
        return (set, true);
    }

    /// <summary>The voids of the project's openings (the kinds and offset its settings say), as elements of a group named "Opening voids", in a translucent violet.</summary>
    static MeshGroup VoidGroup(IQueryContext q, double ox, double oy, double oz, List<MeshMaterial> materials, List<string> notes)
    {
        var voids = Lapin.Platform.Coordination.OpeningVoids.Of(q.Model, q.Services, Lapin.Platform.Coordination.VoidOptions.From(q.Model, null));
        var (r, g, b) = Rgb(Lapin.Platform.Coordination.OpeningVoids.Color);
        materials.Add(new MeshMaterial("Opening void", r, g, b, 0.35f, null, null, MaterialLook.Plain with { Transparency = 0.65 }));
        var k = materials.Count - 1;
        var group = new MeshGroup(Lapin.Platform.Coordination.OpeningVoids.DerivedId("opening-voids", "group"), "Opening voids", "IfcGroup", 0, []);
        foreach (var v in voids)
        {
            var mesh = Tessellator.Tessellate(v.Solid);
            if (mesh.Indices.Length == 0) continue;
            group.Elements.Add(new MeshElement(v.GlobalId, $"Opening void {v.Mark}", IfcClass.BuildingElementProxy, "Opening void", [new MeshPart(k, Shift(mesh.Positions, ox, oy, oz), mesh.Normals, mesh.Indices)], []));
        }
        if (group.Elements.Count > 0) notes.Add($"{group.Elements.Count} opening void{(group.Elements.Count == 1 ? "" : "s")} in the group „Opening voids”.");
        return group;
    }

    /// <summary>
    /// The realistic plants of a scene (R5): the prototypes used, each once, and the plants' materials, few so a renderer swaps them
    /// by name: the leaves by look and colour ("Leaves (Lime)": the foliage atlas cut out at 0.45, both sides; "Grass (…)": their colours
    /// alone), the bark by colour ("Bark (broadleaf)"). Their keys (plant:…) keep their names in a render link as any material's.
    /// A plant provider's prototype (docs/plan-plant-providers.md S6) has materials of its own, its pictures on them, named by its species
    /// and its number among that species' own prototypes ("Leaves (Lime, 2)", "Bark (Lime, 2)"); its plants are not tinted when it
    /// keeps its own colours.
    /// </summary>
    sealed class Plantings(List<MeshMaterial> materials, Dictionary<string, int> materialIndex, RealisticLook.Frame? frame)
    {
        public readonly List<MeshPlantPrototype> Prototypes = [];
        readonly Dictionary<string, int> _prototypeIndex = new(StringComparer.Ordinal);
        /// <summary>The plantings held whose plants no longer match the model (or the format cannot carry them): they go as their bodies.</summary>
        public int Simple;

        int Material(string key, string name, string hex, MeshTexture? texture, float? cutoff, double roughness)
        {
            if (materialIndex.TryGetValue(key, out var i)) return i;
            var (r, g, b) = Rgb(hex);
            materials.Add(new MeshMaterial(name, r, g, b, 1, null, texture, MaterialLook.Plain with { Roughness = roughness, Metalness = 0 }) { Key = key, AlphaCutoff = cutoff });
            return materialIndex[key] = materials.Count - 1;
        }

        /// <summary>The number of each species' own prototypes, as they are met (1, 2…), for their materials' names.</summary>
        readonly Dictionary<(string Species, string Prototype), int> _ownNumber = new();

        /// <summary>A provider's prototype's material for a part: white (its pictures carry the colour), its albedo, normal and ORM maps, never metal.</summary>
        int OwnMaterial(MeshPlantPrototype proto, string species, bool wood)
        {
            var key = $"plant:own:{proto.Key}:{(wood ? "bark" : "leaves")}";
            if (materialIndex.TryGetValue(key, out var i)) return i;
            if (!_ownNumber.TryGetValue((species, proto.Key), out var n)) _ownNumber[(species, proto.Key)] = n = _ownNumber.Keys.Count(k => k.Species == species) + 1;
            var skin = wood ? proto.WoodSkin : proto.LeafSkin;
            materials.Add(new MeshMaterial($"{(wood ? "Bark" : "Leaves")} ({species}, {n})", 1, 1, 1, 1, null, skin?.Albedo, MaterialLook.Plain with { Roughness = 1, Metalness = 0 })
            {
                Key = key, NormalMap = skin?.Normal, RoughnessMap = skin?.Orm, OcclusionMap = skin?.Orm,
                AlphaCutoff = wood ? null : skin?.Albedo != null ? skin.Cutoff ?? 0.5f : null,
            });
            return materialIndex[key] = materials.Count - 1;
        }

        public List<MeshPlant> Of(RealisticLook.Planting p, RealisticLook.Frame f, double ox, double oy, double oz)
        {
            var look = frame!.Look;
            var protos = p.Prototypes.Select(k =>
            {
                if (_prototypeIndex.TryGetValue(k, out var i)) return i;
                Prototypes.Add(f.Prototype(k));
                return _prototypeIndex[k] = Prototypes.Count - 1;
            }).ToList();
            // The leaves' materials only where a species has a plant of Lapin's (a provider's have their own), so none goes out unused.
            var leaves = new int[p.Species.Count];
            int LeavesOf(int sp)
            {
                if (leaves[sp] > 0) return leaves[sp] - 1;
                var s = p.Species[sp];
                var m = s.Look == "plain"
                    ? Material($"plant:plain:{s.Leaf}", $"Grass ({s.Name})", s.Leaf, null, null, 0.85)
                    : Material($"plant:foliage:{s.Leaf}", $"Leaves ({s.Name})", s.Leaf, look.Foliage, 0.45f, 0.92);
                return (leaves[sp] = m + 1) - 1;
            }
            // The bark only where a plant has wood (grass has none), so no material goes out unused.
            var bark = new int[p.Species.Count];
            int BarkOf(int sp) => bark[sp] > 0 ? bark[sp] - 1 : (bark[sp] = Material($"plant:bark:{p.Species[sp].Bark}", $"Bark ({p.Species[sp].Kind})", p.Species[sp].Bark, look.Bark, null, 0.95) + 1) - 1;
            var o = new List<MeshPlant>(p.Plants.Length / RealisticLook.Stride);
            var count = new Dictionary<int, int>();
            for (var i = 0; i + RealisticLook.Stride <= p.Plants.Length; i += RealisticLook.Stride)
            {
                var v = p.Plants.AsSpan(i, RealisticLook.Stride);
                var (proto, sp) = ((int)v[0], (int)v[1]);
                if (proto < 0 || proto >= protos.Count || sp < 0 || sp >= p.Species.Count) continue;
                count[sp] = count.GetValueOrDefault(sp) + 1;
                var species = p.Species[sp];
                var pr = Prototypes[protos[proto]];
                if (pr.Look == "own")
                {
                    // A provider's: its own materials, and no tint when its pictures carry its colours.
                    float[] tint = pr.OwnColour ? [1, 1, 1] : [(float)v[7], (float)v[8], (float)v[9]];
                    o.Add(new MeshPlant($"{species.Name} {count[sp]}", protos[proto], v[2] - ox, v[3] - oy, v[4] - oz, v[5], v[6], tint,
                        OwnMaterial(pr, species.Name, false), pr.Wood != null ? OwnMaterial(pr, species.Name, true) : -1, species.Name, (int)v[10]));
                    continue;
                }
                o.Add(new MeshPlant($"{species.Name} {count[sp]}", protos[proto], v[2] - ox, v[3] - oy, v[4] - oz, v[5], v[6], [(float)v[7], (float)v[8], (float)v[9]],
                    LeavesOf(sp), pr.Wood != null ? BarkOf(sp) : -1, species.Name, (int)v[10]));
            }
            return o;
        }
    }

    /// <summary>
    /// Texture coordinates by box projection, as the 3D view lays a texture: the
    /// face's dominant axis drops out (Z up: on a wall u runs along it and v up),
    /// metres over the image's width and height. v grows upwards (<see cref="TextureProjection.Box"/>).
    /// </summary>
    public static float[] BoxUv(float[] positions, float[] normals, double width, double height, double rotation = 0) =>
        Scaled(TextureProjection.Box(positions, normals, rotation), width, height);

    /// <summary>Coordinates in metres over a texture's width and height.</summary>
    static float[] Scaled(float[] uv, double width, double height)
    {
        var o = new float[uv.Length];
        for (var i = 0; i + 1 < uv.Length; i += 2) { o[i] = (float)(uv[i] / width); o[i + 1] = (float)(uv[i + 1] / height); }
        return o;
    }

    static float[] Shift(float[] xyz, double ox, double oy, double oz)
    {
        if (ox == 0 && oy == 0 && oz == 0) return xyz;
        var o = new float[xyz.Length];
        for (var i = 0; i + 2 < xyz.Length; i += 3)
        {
            o[i] = (float)(xyz[i] - ox);
            o[i + 1] = (float)(xyz[i + 1] - oy);
            o[i + 2] = (float)(xyz[i + 2] - oz);
        }
        return o;
    }

    /// <summary>
    /// The class an element is exported as, as the IFC export writes it (<see cref="IfcReclass.WrittenClass"/>): the class chosen for it
    /// or its type (an MEP box written as an outlet), else a Studio solid's <c>exportAs</c>, else its own.
    /// </summary>
    public static string ExportClass(IModelView m, Entity e) => IfcReclass.WrittenClass(m, e);

    /// <summary>
    /// Assemblies without a body of their own (a Studio box with its bottom and top, an assembly read from IFC): each becomes an
    /// element of the scene whose children are the parts it aggregates, in the group of its first part; the parts leave the group's own list.
    /// Nested assemblies are made innermost first, so an assembly of assemblies holds them whatever order the model lists them in.
    /// </summary>
    static void Assemblies(IModelView m, Dictionary<string, (MeshGroup Group, MeshElement Element)> elementOf)
    {
        var assemblies = m.OfClass("IfcElementAssembly").ToList();
        var ids = assemblies.Select(a => a.Id).ToHashSet();
        // An assembly's depth: 0 when it aggregates no assembly, else one more than its deepest; a cycle (a malformed model) stops counting.
        var depth = new Dictionary<string, int>();
        int Depth(string id, HashSet<string> path)
        {
            if (depth.TryGetValue(id, out var d)) return d;
            if (!path.Add(id)) return 0;
            d = m.RelatedOf(id, IfcClass.RelAggregates).Where(p => ids.Contains(p.Id)).Select(p => Depth(p.Id, path) + 1).DefaultIfEmpty(0).Max();
            path.Remove(id);
            return depth[id] = d;
        }
        foreach (var asm in assemblies.OrderBy(a => Depth(a.Id, [])))
        {
            if (elementOf.ContainsKey(asm.Id)) continue;
            var parts = m.RelatedOf(asm.Id, IfcClass.RelAggregates).Select(p => elementOf.GetValueOrDefault(p.Id)).Where(x => x.Element != null).ToList();
            if (parts.Count == 0) continue;
            var group = parts[0].Group;
            foreach (var (g, el) in parts) g.Elements.Remove(el);
            var node = new MeshElement(asm.Id, asm.Name, "IfcElementAssembly", asm.Str("objectType"), [], [], parts.Select(p => p.Element).ToList());
            group.Elements.Add(node);
            elementOf[asm.Id] = (group, node);
        }
    }

    /// <summary>What the IFC export takes as an element: a body of its own, an element's class (no opening, grid or annotation).</summary>
    static bool IsElement(IQueryContext q, Entity e) =>
        (q.Services.Get<IGeometryProducers>()?.Geometry(e.Class) != null || StoredBodies.Has(e))
        && e.Class is not (IfcClass.OpeningElement or IfcClass.Grid or IfcClass.Annotation)
        && (q.Describe(e.Class)?.Kind ?? "element") == "element";

    /// <summary>Whether the element exists at the end of the phase asked for (as the IFC export and the phases module see it).</summary>
    static bool InPhase(Entity? project, Entity e, string? phase)
    {
        if (phase == null || project == null) return true;
        var phases = ((project.Attrs["phases"] as JsonObject)?["phases"] as JsonArray)?.OfType<JsonObject>().ToList() ?? [];
        int Index(string? id) => id == null ? -1 : phases.FindIndex(p => (string?)p["id"] == id);
        var v = Index(phase);
        if (v < 0) return true;
        var c = Index(e.Str("phaseCreated"));
        if (c < 0) c = Math.Max(0, phases.FindIndex(p => (string?)p["kind"] == "construction"));
        var d = Index(e.Str("phaseDemolished"));
        return c <= v && (d < 0 || d >= v);
    }

    /// <summary>#rrggbb as 0–1 (sRGB, as the formats take a base colour).</summary>
    public static (float R, float G, float B) Rgb(string? hex)
    {
        var (r, g, b) = HexColor.Unit(hex, (0.79, 0.81, 0.84));
        return ((float)r, (float)g, (float)b);
    }
}
