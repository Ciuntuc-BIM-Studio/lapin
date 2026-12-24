using System.Buffers.Binary;
using System.Text;
using static Lapin.Mesh.MeshMath;

namespace Lapin.Mesh;

/// <summary>
/// A scene as OpenUSD, after the AOUSD Core Specification 1.0: the text
/// format (USDA) and its package (USDZ). Z up and metres, as the stage's
/// metadata say, so nothing turns. The project is the default prim with the
/// offset to real coordinates; under it the materials (UsdPreviewSurface,
/// linear colours) and the building, an Xform per storey, an Xform per
/// element carrying its identity (lapin:globalId, lapin:ifcClass,
/// lapin:type), an assembly's parts Xforms under its own, and a Mesh per
/// material bound to each. Edges, when the scene
/// has them, are linear BasisCurves. Prim names are made valid identifiers
/// and unique among their siblings; the element's own name is its displayName.
/// </summary>
public static class UsdWriter
{
    public const string LayerName = "model.usda";

    public static byte[] Usda(MeshScene scene) => Encoding.UTF8.GetBytes(Text(scene, []));

    /// <summary>A USDZ package: an uncompressed zip whose files' data each start on a 64-byte boundary, the root layer first.</summary>
    public static byte[] Usdz(MeshScene scene)
    {
        // The plants' leaves tinted in pictures of their own (Cycles' Hydra reader takes no texture scale), packed beside the rest.
        var extra = new List<(string Name, byte[] Data)>();
        var text = Encoding.UTF8.GetBytes(Text(scene, extra));
        return Package([(LayerName, text), .. MapFiles(scene).Where(t => t.Kind != "bump").Select(t => (t.Path, t.Texture.Bytes)), .. extra]);
    }

    /// <summary>The materials' own images as the layer refers to them (textures/…), packed beside it in a USDZ.</summary>
    public static List<(int Material, string Path, MeshTexture Texture)> TextureFiles(MeshScene scene) =>
        [.. MapFiles(scene).Where(x => x.Kind == "color").Select(x => (x.Material, x.Path, x.Texture))];

    /// <summary>
    /// Every image of the materials (their own, their normal and bump maps) as the files refer to them: textures/name_index.png,
    /// a normal map's with _normal and a bump map's with _bump before its extension.
    /// </summary>
    public static List<(int Material, string Kind, string Path, MeshTexture Texture)> MapFiles(MeshScene scene) =>
        [.. scene.Materials.SelectMany((m, i) => m.Maps().Select(x => (i, x.Kind,
            $"textures/{Identifier(m.Name)}_{i}{(x.Kind == "color" ? "" : "_" + x.Kind)}.{(x.Texture.Mime == "image/jpeg" ? "jpg" : "png")}", x.Texture)))];

    static string Quote(string s) => "\"" + s.Replace("\\", "\\\\").Replace("\"", "\\\"").Replace("\n", "\\n").Replace("\r", "") + "\"";

    /// <summary>A valid prim name: letters, digits and underscores, not starting with a digit.</summary>
    public static string Identifier(string name)
    {
        var sb = new StringBuilder();
        // Letters with diacritics as their base letter (the engine runs without ICU: no Unicode normalisation to lean on).
        foreach (var ch in name)
        {
            var c = Fold.TryGetValue(ch, out var b) ? b : ch;
            sb.Append(c < 128 && (char.IsLetterOrDigit(c) || c == '_') ? c : '_');
        }
        var id = System.Text.RegularExpressions.Regex.Replace(sb.ToString(), "_+", "_").Trim('_');
        if (id.Length == 0) id = "Prim";
        return char.IsDigit(id[0]) ? "_" + id : id;
    }

    static readonly Dictionary<char, char> Fold = BuildFold();

    static Dictionary<char, char> BuildFold()
    {
        var map = new Dictionary<char, char>();
        void Add(string from, char to) { foreach (var c in from) map[c] = to; }
        Add("ăâàáäãåā", 'a'); Add("ĂÂÀÁÄÃÅĀ", 'A'); Add("îìíïī", 'i'); Add("ÎÌÍÏĪ", 'I');
        Add("șşśš", 's'); Add("ȘŞŚŠ", 'S'); Add("țţť", 't'); Add("ȚŢŤ", 'T');
        Add("èéêëēę", 'e'); Add("ÈÉÊËĒĘ", 'E'); Add("òóôöõøō", 'o'); Add("ÒÓÔÖÕØŌ", 'O');
        Add("ùúûüū", 'u'); Add("ÙÚÛÜŪ", 'U'); Add("çćč", 'c'); Add("ÇĆČ", 'C'); Add("ñń", 'n'); Add("ÑŃ", 'N');
        Add("žźż", 'z'); Add("ŽŹŻ", 'Z'); Add("ýÿ", 'y'); Add("Ý", 'Y'); Add("ďđ", 'd'); Add("ĎĐ", 'D'); Add("łľ", 'l'); Add("ŁĽ", 'L'); Add("řŕ", 'r'); Add("ŘŔ", 'R'); Add("ğ", 'g'); Add("Ğ", 'G');
        return map;
    }

    sealed class Names
    {
        readonly HashSet<string> _taken = [];
        public string Of(string name)
        {
            var id = Identifier(name);
            var unique = id;
            for (var k = 2; !_taken.Add(unique); k++) unique = $"{id}_{k}";
            return unique;
        }
    }

    static string Text(MeshScene scene, List<(string Name, byte[] Data)> extra)
    {
        var o = new StringBuilder();
        var root = Identifier(scene.Project);
        o.Append("#usda 1.0\n(\n");
        o.Append($"    defaultPrim = {Quote(root)}\n");
        o.Append("    doc = \"Lapin\"\n");
        o.Append("    metersPerUnit = 1\n");
        o.Append("    upAxis = \"Z\"\n");
        o.Append(")\n\n");
        o.Append($"def Xform {Quote(root)} (\n    kind = \"assembly\"\n)\n{{\n");
        var (rx, ry, rz) = scene.RootOffset;
        if (rx != 0 || ry != 0 || rz != 0)
        {
            o.Append($"    double3 xformOp:translate = ({F(rx)}, {F(ry)}, {F(rz)})\n");
            o.Append("    uniform token[] xformOpOrder = [\"xformOp:translate\"]\n");
        }

        // The materials: one UsdPreviewSurface each.
        var materialNames = new Names();
        var materialPaths = new List<string>();
        o.Append("\n    def Scope \"Materials\"\n    {\n");
        var files = TextureFiles(scene).ToDictionary(t => t.Material, t => t.Path);
        var mapFiles = MapFiles(scene);
        var normals = mapFiles.Where(t => t.Kind == "normal").ToDictionary(t => t.Material, t => t.Path);
        for (var mi = 0; mi < scene.Materials.Count; mi++)
        {
            var m = scene.Materials[mi];
            var name = materialNames.Of(m.Name);
            var path = $"/{root}/Materials/{name}";
            materialPaths.Add(path);
            o.Append($"        def Material {Quote(name)} (\n            displayName = {Quote(m.Name)}\n        )\n        {{\n");
            o.Append($"            token outputs:surface.connect = <{path}/Surface.outputs:surface>\n");
            if (m.Category != null) o.Append($"            custom string lapin:category = {Quote(m.Category)}\n");
            o.Append("\n            def Shader \"Surface\"\n            {\n");
            o.Append("                uniform token info:id = \"UsdPreviewSurface\"\n");
            // Its own image: the colour comes from it, read at the mesh's st.
            if (files.TryGetValue(mi, out var file)) o.Append($"                color3f inputs:diffuseColor.connect = <{path}/Image.outputs:rgb>\n");
            else o.Append($"                color3f inputs:diffuseColor = ({F(GltfWriter.Linear(m.R))}, {F(GltfWriter.Linear(m.G))}, {F(GltfWriter.Linear(m.B))})\n");
            // How it renders: metallic and roughness, glass's opacity and index of refraction, a light's emissive colour.
            var look = m.Pbr;
            if (look.Emissive != null)
            {
                var (er, eg, eb) = MeshScene.Rgb(look.Emissive);
                var k = (float)Math.Max(1, look.EmissiveStrength);
                o.Append($"                color3f inputs:emissiveColor = ({F(GltfWriter.Linear(er) * k)}, {F(GltfWriter.Linear(eg) * k)}, {F(GltfWriter.Linear(eb) * k)})\n");
            }
            if (Math.Abs(look.Ior - 1.5) > 1e-6) o.Append($"                float inputs:ior = {F((float)look.Ior)}\n");
            o.Append($"                float inputs:metallic = {F((float)look.Metalness)}\n");
            if (m.AlphaCutoff is { } cut && files.ContainsKey(mi))
            {
                // Cut out where its image's alpha is under the cut (leaves on cards, glTF's alphaMode MASK).
                o.Append($"                float inputs:opacity.connect = <{path}/Image.outputs:a>\n");
                o.Append($"                float inputs:opacityThreshold = {F(cut)}\n");
            }
            else if (m.Alpha < 1) o.Append($"                float inputs:opacity = {F(m.Alpha)}\n");
            // Its roughness map (raw, scaled by its roughness) and its occlusion map (docs/plan-render.md, S1).
            string? roughFile = mapFiles.Where(t => t.Material == mi && t.Kind == "roughness").Select(t => t.Path).FirstOrDefault();
            string? aoFile = mapFiles.Where(t => t.Material == mi && t.Kind == "ao").Select(t => t.Path).FirstOrDefault();
            if (roughFile != null) o.Append($"                float inputs:roughness.connect = <{path}/Roughness.outputs:r>\n");
            else o.Append($"                float inputs:roughness = {F((float)look.Roughness)}\n");
            if (aoFile != null) o.Append($"                float inputs:occlusion.connect = <{path}/Occlusion.outputs:r>\n");
            // Its normal map: read raw, from 0–1 to −1–1, its x and y by its strength (UsdPreviewSurface's normal input, tangent space).
            if (normals.ContainsKey(mi)) o.Append($"                normal3f inputs:normal.connect = <{path}/Normal.outputs:rgb>\n");
            o.Append("                token outputs:surface\n");
            o.Append("            }\n");
            foreach (var (shader, mapFile, scale) in new[] { ("Roughness", roughFile, (float)look.Roughness), ("Occlusion", aoFile, 1f) })
            {
                if (mapFile == null) continue;
                var bias = shader == "Occlusion" ? 1 - (float)look.AoStrength : 0f;
                var k = shader == "Occlusion" ? (float)look.AoStrength : scale;
                o.Append($"\n            def Shader \"{shader}\"\n            {{\n");
                o.Append("                uniform token info:id = \"UsdUVTexture\"\n");
                o.Append($"                asset inputs:file = @{mapFile}@\n");
                o.Append("                token inputs:sourceColorSpace = \"raw\"\n");
                o.Append($"                float4 inputs:scale = ({F(k)}, {F(k)}, {F(k)}, 1)\n");
                if (bias != 0) o.Append($"                float4 inputs:bias = ({F(bias)}, {F(bias)}, {F(bias)}, 0)\n");
                o.Append($"                float2 inputs:st.connect = <{path}/St.outputs:result>\n");
                o.Append("                token inputs:wrapS = \"repeat\"\n                token inputs:wrapT = \"repeat\"\n");
                o.Append("                float outputs:r\n");
                o.Append("            }\n");
            }
            // The coordinates' reader, when only these maps need it (an image or a normal map writes its own).
            if ((roughFile != null || aoFile != null) && !files.ContainsKey(mi) && !normals.ContainsKey(mi))
            {
                o.Append("\n            def Shader \"St\"\n            {\n");
                o.Append("                uniform token info:id = \"UsdPrimvarReader_float2\"\n");
                o.Append("                string inputs:varname = \"st\"\n");
                o.Append("                float2 outputs:result\n");
                o.Append("            }\n");
            }
            if (normals.TryGetValue(mi, out var normalFile))
            {
                var k = (float)look.NormalStrength;
                o.Append("\n            def Shader \"Normal\"\n            {\n");
                o.Append("                uniform token info:id = \"UsdUVTexture\"\n");
                o.Append($"                asset inputs:file = @{normalFile}@\n");
                o.Append("                token inputs:sourceColorSpace = \"raw\"\n");
                o.Append($"                float4 inputs:scale = ({F(2 * k)}, {F(2 * k)}, 2, 1)\n");
                o.Append($"                float4 inputs:bias = ({F(-k)}, {F(-k)}, -1, 0)\n");
                o.Append($"                float2 inputs:st.connect = <{path}/St.outputs:result>\n");
                o.Append("                token inputs:wrapS = \"repeat\"\n                token inputs:wrapT = \"repeat\"\n");
                o.Append("                float3 outputs:rgb\n");
                o.Append("            }\n");
                if (!files.ContainsKey(mi))
                {
                    o.Append("\n            def Shader \"St\"\n            {\n");
                    o.Append("                uniform token info:id = \"UsdPrimvarReader_float2\"\n");
                    o.Append("                string inputs:varname = \"st\"\n");
                    o.Append("                float2 outputs:result\n");
                    o.Append("            }\n");
                }
            }
            if (files.TryGetValue(mi, out var image))
            {
                o.Append("\n            def Shader \"Image\"\n            {\n");
                o.Append("                uniform token info:id = \"UsdUVTexture\"\n");
                o.Append($"                asset inputs:file = @{image}@\n");
                o.Append($"                float2 inputs:st.connect = <{path}/St.outputs:result>\n");
                o.Append("                token inputs:wrapS = \"repeat\"\n                token inputs:wrapT = \"repeat\"\n");
                o.Append("                float3 outputs:rgb\n");
                if (m.AlphaCutoff != null) o.Append("                float outputs:a\n");
                o.Append("            }\n");
                o.Append("\n            def Shader \"St\"\n            {\n");
                o.Append("                uniform token info:id = \"UsdPrimvarReader_float2\"\n");
                o.Append("                string inputs:varname = \"st\"\n");
                o.Append("                float2 outputs:result\n");
                o.Append("            }\n");
            }
            o.Append("        }\n");
        }
        var edgePath = $"/{root}/Materials/{materialNames.Of("Edges")}";
        if (scene.Groups.Any(g => g.Elements.Any(e => e.Edges.Length >= 6)))
        {
            o.Append($"        def Material {Quote(edgePath[(edgePath.LastIndexOf('/') + 1)..])}\n        {{\n");
            o.Append($"            token outputs:surface.connect = <{edgePath}/Surface.outputs:surface>\n");
            o.Append("\n            def Shader \"Surface\"\n            {\n                uniform token info:id = \"UsdPreviewSurface\"\n                color3f inputs:diffuseColor = (0, 0, 0)\n                token outputs:surface\n            }\n        }\n");
        }
        var plants = PlantMaterials(scene, root, materialNames, materialPaths, files, o, extra);
        o.Append("    }\n");

        // The plantings' plant prototypes (the realistic look, docs/plan-render-bridge.md R5), written once in an over (defined
        // nowhere, so not drawn: a class's prims are drawn at the origin by readers that take every prim, Cycles' Hydra reader
        // among them); each plant refers to one, placed, turned and scaled.
        if (plants.Count > 0)
        {
            o.Append("\n    over \"_PlantPrototypes\"\n    {\n");
            for (var pi = 0; pi < scene.Prototypes.Count; pi++)
            {
                var proto = scene.Prototypes[pi];
                o.Append($"        def Xform \"P_{pi}\"\n        {{\n");
                Mesh(o, "Leaves", PlantPart(proto.Leaves), null, "            ");
                if (proto.Wood is { Indices.Length: > 0 } wood) Mesh(o, "Wood", PlantPart(wood), null, "            ");
                o.Append("        }\n");
            }
            // A prototype per prototype, leaves' material and bark: the geometry referred to, its materials bound (opinions an
            // instanceable plant could not hold on what it refers to).
            foreach (var ((proto, leaves, bark), vi) in PlantVariants(scene, plants).Select((v, i) => (v, i)))
            {
                o.Append($"        def Xform \"V_{vi}\" (\n            prepend references = </{root}/_PlantPrototypes/P_{proto}>\n        )\n        {{\n");
                o.Append($"            over \"Leaves\"\n            {{\n                rel material:binding = <{leaves}>\n            }}\n");
                if (scene.Prototypes[proto].Wood is { Indices.Length: > 0 } && bark >= 0)
                    o.Append($"            over \"Wood\"\n            {{\n                rel material:binding = <{materialPaths[bark]}>\n            }}\n");
                o.Append("        }\n");
            }
            o.Append("    }\n");
        }

        // Shared prototypes for repeated elements (USD native instancing, Amânate #42).
        var instancing = MeshInstancing.Analyze(scene);
        if (instancing.Prototypes.Count > 0)
        {
            o.Append("\n    over \"_Prototypes\"\n    {\n");
            foreach (var proto in instancing.Prototypes)
            {
                o.Append($"        def Xform \"Proto_{proto.Index}\"\n        {{\n");
                var pParts = new Names();
                foreach (var p in proto.LocalParts) Mesh(o, pParts.Of(scene.Materials[p.Material].Name), p, materialPaths[p.Material], "            ");
                if (proto.LocalEdges.Length >= 6) Curves(o, pParts.Of("Edges"), proto.LocalEdges, edgePath, "            ");
                o.Append("        }\n");
            }
            o.Append("    }\n");
        }

        // The building, its storeys, their elements.
        var top = new Names();
        top.Of("Materials");
        top.Of("_Prototypes");
        top.Of("_PlantPrototypes");
        o.Append($"\n    def Xform {Quote(top.Of(scene.Building))} (\n        displayName = {Quote(scene.Building)}\n    )\n    {{\n");
        var groups = new Names();
        foreach (var g in scene.Groups)
        {
            o.Append($"        def Xform {Quote(groups.Of(g.Name))} (\n            displayName = {Quote(g.Name)}\n        )\n        {{\n");
            o.Append($"            custom string lapin:globalId = {Quote(g.GlobalId)}\n");
            o.Append($"            custom string lapin:ifcClass = {Quote(g.IfcClass)}\n");
            o.Append($"            custom double lapin:elevation = {F(g.Elevation)}\n");
            var elements = new Names();
            foreach (var e in g.Elements) Element(o, scene, root, instancing, e, elements, materialPaths, edgePath, "            ", plants);
            o.Append("        }\n");
        }
        o.Append("    }\n}\n");
        return o.ToString();
    }

    /// <summary>An element as an Xform with its identity and a Mesh per material; repeated elements reference a shared prototype with instanceable = true.</summary>
    static void Element(StringBuilder o, MeshScene scene, string root, InstancedScene instancing, MeshElement e, Names siblings, List<string> materialPaths, string edgePath, string indent, Dictionary<(int Leaves, int Prototype, string Tint), string> plants)
    {
        if (instancing.Instances.TryGetValue(e, out var inst))
        {
            o.Append($"\n{indent}def Xform {Quote(siblings.Of(e.Name))} (\n{indent}    displayName = {Quote(e.Name)}\n{indent}    instanceable = true\n{indent}    prepend references = </{root}/_Prototypes/Proto_{inst.PrototypeIndex}>\n{indent})\n{indent}{{\n");
            if (inst.Translation.X != 0 || inst.Translation.Y != 0 || inst.Translation.Z != 0)
            {
                o.Append($"{indent}    double3 xformOp:translate = ({F(inst.Translation.X)}, {F(inst.Translation.Y)}, {F(inst.Translation.Z)})\n");
                o.Append($"{indent}    uniform token[] xformOpOrder = [\"xformOp:translate\"]\n");
            }
            o.Append($"{indent}    custom string lapin:globalId = {Quote(e.GlobalId)}\n");
            o.Append($"{indent}    custom string lapin:ifcClass = {Quote(e.IfcClass)}\n");
            if (e.Type != null) o.Append($"{indent}    custom string lapin:type = {Quote(e.Type)}\n");
            o.Append($"{indent}}}\n");
            return;
        }
        o.Append($"\n{indent}def Xform {Quote(siblings.Of(e.Name))} (\n{indent}    displayName = {Quote(e.Name)}\n{indent})\n{indent}{{\n");
        o.Append($"{indent}    custom string lapin:globalId = {Quote(e.GlobalId)}\n");
        o.Append($"{indent}    custom string lapin:ifcClass = {Quote(e.IfcClass)}\n");
        if (e.Type != null) o.Append($"{indent}    custom string lapin:type = {Quote(e.Type)}\n");
        var parts = new Names();
        foreach (var p in e.Parts) Mesh(o, parts.Of(scene.Materials[p.Material].Name), p, materialPaths[p.Material], indent + "    ");
        if (e.Edges.Length >= 6) Curves(o, parts.Of("Edges"), e.Edges, edgePath, indent + "    ");
        foreach (var c in e.Children ?? []) Element(o, scene, root, instancing, c, parts, materialPaths, edgePath, indent + "    ", plants);
        if (e.Plants is { Count: > 0 } grown) PlantInstancer(o, scene, root, grown, materialPaths, plants, parts.Of("Plants"), indent + "    ");
        o.Append($"{indent}}}\n");
    }

    /// <summary>A plant's tint in steps of 5 % (the plants of a tint share one material and one picture).</summary>
    static string TintKey(float[] t) => string.Join(",", t.Take(3).Select(v => (Math.Round(v * 20) / 20).ToString(System.Globalization.CultureInfo.InvariantCulture)));

    /// <summary>A plant prototype's part as a mesh part (its own frame, Z up as the scene's; its texture coordinates as three gave them).</summary>
    static MeshPart PlantPart(MeshPlantMesh m) => new(-1, m.Positions, UnitNormals(m.Normals), m.Indices, m.Uvs.Length > 0 ? m.Uvs : null);

    static float[] UnitNormals(float[] n)
    {
        var o = new float[n.Length];
        for (var i = 0; i + 2 < n.Length; i += 3)
        {
            var l = MathF.Sqrt(n[i] * n[i] + n[i + 1] * n[i + 1] + n[i + 2] * n[i + 2]);
            if (l < 1e-12f) { o[i + 2] = 1; continue; }
            o[i] = n[i] / l; o[i + 1] = n[i + 1] / l; o[i + 2] = n[i + 2] / l;
        }
        return o;
    }

    /// <summary>
    /// A material per leaves' material, prototype and tint the plants use: UsdPreviewSurface has no vertex colours, so a plant's tint
    /// times its prototype's mean shade (glTF's COLOR_0) goes into its image's scale (or its colour, plain leaves), cut out as its
    /// base. Answers each key's material path.
    /// </summary>
    static Dictionary<(int Leaves, int Prototype, string Tint), string> PlantMaterials(MeshScene scene, string root, Names names, List<string> materialPaths, Dictionary<int, string> files, StringBuilder o, List<(string Name, byte[] Data)> extra)
    {
        var made = new Dictionary<(int, int, string), string>();
        // A tinted picture per leaves' picture and tint (the tints in steps of 5 %, so a zone of hundreds of plants makes a few).
        var tintedFiles = new Dictionary<(int, string), string>();
        var shade = new Dictionary<int, (float R, float G, float B)>();
        (float R, float G, float B) Shade(int pi)
        {
            if (shade.TryGetValue(pi, out var s)) return s;
            var leaves = scene.Prototypes[pi].Leaves;
            var n = leaves.Positions.Length / 3;
            var stride = n > 0 ? leaves.Colors.Length / n : 0;
            if (stride < 3 || scene.Prototypes[pi].OwnColour) return shade[pi] = (1, 1, 1);
            double r = 0, g = 0, b = 0;
            for (var i = 0; i < n; i++) { r += leaves.Colors[i * stride]; g += leaves.Colors[i * stride + 1]; b += leaves.Colors[i * stride + 2]; }
            return shade[pi] = ((float)(r / n), (float)(g / n), (float)(b / n));
        }
        foreach (var p in scene.Groups.SelectMany(g => g.Elements).SelectMany(e => e.Flatten()).SelectMany(e => e.Plants ?? []))
        {
            var key = (p.Leaves, p.Prototype, TintKey(p.Tint));
            if (made.ContainsKey(key)) continue;
            var m = scene.Materials[p.Leaves];
            var (sr, sg, sb) = Shade(p.Prototype);
            var own = scene.Prototypes[p.Prototype].OwnColour;
            var k = own ? (1f, 1f, 1f) : (p.Tint[0] * sr, p.Tint[1] * sg, p.Tint[2] * sb);
            // The picture's own colour factor too (glTF's baseColorFactor: the species' leaf colour), in linear light.
            var kPicture = own ? k : (k.Item1 * GltfWriter.Linear(m.R), k.Item2 * GltfWriter.Linear(m.G), k.Item3 * GltfWriter.Linear(m.B));
            var name = names.Of($"{m.Name} {made.Count + 1}");
            var path = $"/{root}/Materials/{name}";
            made[key] = path;
            o.Append($"        def Material {Quote(name)} (\n            displayName = {Quote(m.Name)}\n        )\n        {{\n");
            o.Append($"            token outputs:surface.connect = <{path}/Surface.outputs:surface>\n");
            o.Append("\n            def Shader \"Surface\"\n            {\n                uniform token info:id = \"UsdPreviewSurface\"\n");
            var mapped = files.TryGetValue(p.Leaves, out var file);
            if (mapped) o.Append($"                color3f inputs:diffuseColor.connect = <{path}/Image.outputs:rgb>\n");
            else o.Append($"                color3f inputs:diffuseColor = ({F(GltfWriter.Linear(m.R) * k.Item1)}, {F(GltfWriter.Linear(m.G) * k.Item2)}, {F(GltfWriter.Linear(m.B) * k.Item3)})\n");
            if (mapped && m.AlphaCutoff is { } cut)
            {
                o.Append($"                float inputs:opacity.connect = <{path}/Image.outputs:a>\n");
                o.Append($"                float inputs:opacityThreshold = {F(cut)}\n");
            }
            o.Append("                float inputs:metallic = 0\n");
            o.Append($"                float inputs:roughness = {F((float)m.Pbr.Roughness)}\n");
            o.Append("                token outputs:surface\n            }\n");
            if (mapped)
            {
                // Its own tinted picture where the image can be read (Cycles' Hydra reader ignores the scale below), else the scale.
                var tk = $"{kPicture.Item1:0.000},{kPicture.Item2:0.000},{kPicture.Item3:0.000}";
                if (!own && !tintedFiles.TryGetValue((p.Leaves, tk), out var tinted) && m.Texture is { } tex && MeshPng.Tinted(tex.Bytes, kPicture.Item1, kPicture.Item2, kPicture.Item3) is { } bytes)
                {
                    tinted = $"textures/{Identifier(m.Name)}_tint{tintedFiles.Count + 1}.png";
                    tintedFiles[(p.Leaves, tk)] = tinted;
                    extra.Add((tinted, bytes));
                }
                string? tf = null;
                var useTinted = !own && tintedFiles.TryGetValue((p.Leaves, tk), out tf);
                o.Append("\n            def Shader \"Image\"\n            {\n                uniform token info:id = \"UsdUVTexture\"\n");
                o.Append($"                asset inputs:file = @{(useTinted ? tf : file)}@\n");
                if (!useTinted) o.Append($"                float4 inputs:scale = ({F(kPicture.Item1)}, {F(kPicture.Item2)}, {F(kPicture.Item3)}, 1)\n");
                o.Append($"                float2 inputs:st.connect = <{path}/St.outputs:result>\n");
                o.Append("                token inputs:wrapS = \"repeat\"\n                token inputs:wrapT = \"repeat\"\n");
                o.Append("                float3 outputs:rgb\n                float outputs:a\n            }\n");
                o.Append("\n            def Shader \"St\"\n            {\n                uniform token info:id = \"UsdPrimvarReader_float2\"\n                string inputs:varname = \"st\"\n                float2 outputs:result\n            }\n");
            }
            o.Append("        }\n");
        }
        return made;
    }

    /// <summary>The prototype variants the plants use (prototype, leaves' material path, bark), in the order they are met.</summary>
    static List<(int Prototype, string Leaves, int Bark)> PlantVariants(MeshScene scene, Dictionary<(int Leaves, int Prototype, string Tint), string> plants)
    {
        var list = new List<(int, string, int)>();
        foreach (var p in scene.Groups.SelectMany(g => g.Elements).SelectMany(e => e.Flatten()).SelectMany(e => e.Plants ?? []))
        {
            var k = (p.Prototype, plants[(p.Leaves, p.Prototype, TintKey(p.Tint))], p.Bark);
            if (!list.Contains(k)) list.Add(k);
        }
        return list;
    }

    /// <summary>
    /// A planting's plants: each an Xform referring to its prototype variant, at its place, turned about the vertical and scaled.
    /// The file holds the geometry once; not instanceable, nor a PointInstancer: Cycles' Hydra reader (Lapin Render's final render)
    /// resolves neither (it drew every plant at the prototype's place, or none).
    /// </summary>
    static void PlantInstancer(StringBuilder o, MeshScene scene, string root, List<MeshPlant> grown, List<string> materialPaths, Dictionary<(int Leaves, int Prototype, string Tint), string> plants, string name, string indent)
    {
        var variants = PlantVariants(scene, plants);
        var a = indent + "    ";
        o.Append($"\n{indent}def Xform {Quote(name)}\n{indent}{{\n");
        var names = new Names();
        foreach (var p in grown)
        {
            var vi = variants.IndexOf((p.Prototype, plants[(p.Leaves, p.Prototype, TintKey(p.Tint))], p.Bark));
            o.Append($"{a}def Xform {Quote(names.Of(p.Name))} (\n{a}    prepend references = </{root}/_PlantPrototypes/V_{vi}>\n{a})\n{a}{{\n");
            o.Append($"{a}    double3 xformOp:translate = ({F(p.X)}, {F(p.Y)}, {F(p.Z)})\n");
            o.Append($"{a}    float xformOp:rotateZ = {F((float)(p.Turn * 180 / Math.PI))}\n");
            o.Append($"{a}    float3 xformOp:scale = ({F((float)p.Scale)}, {F((float)p.Scale)}, {F((float)p.Scale)})\n");
            o.Append($"{a}    uniform token[] xformOpOrder = [\"xformOp:translate\", \"xformOp:rotateZ\", \"xformOp:scale\"]\n");
            o.Append($"{a}    custom string lapin:species = {Quote(p.Species)}\n");
            o.Append($"{a}}}\n");
        }
        o.Append($"{indent}}}\n");
    }

    static void Points(StringBuilder o, string type, string name, float[] xyz, string indent, string? meta = null)
    {
        o.Append($"{indent}{type} {name} = [");
        for (var i = 0; i + 2 < xyz.Length; i += 3)
        {
            if (i > 0) o.Append(", ");
            o.Append('(').Append(F(xyz[i])).Append(", ").Append(F(xyz[i + 1])).Append(", ").Append(F(xyz[i + 2])).Append(')');
        }
        o.Append(']');
        if (meta != null) o.Append(" (\n").Append(indent).Append("    ").Append(meta).Append('\n').Append(indent).Append(')');
        o.Append('\n');
    }

    static void Extent(StringBuilder o, float[] xyz, string indent)
    {
        var (min, max) = Bounds(xyz);
        o.Append($"{indent}float3[] extent = [({F(min[0])}, {F(min[1])}, {F(min[2])}), ({F(max[0])}, {F(max[1])}, {F(max[2])})]\n");
    }

    /// <summary>A part as a Mesh under its element's Xform, which stands at <paramref name="indent"/>.</summary>
    static void Mesh(StringBuilder o, string name, MeshPart p, string? material, string indent)
    {
        var a = indent + "    ";
        o.Append($"\n{indent}def Mesh {Quote(name)} (\n{a}prepend apiSchemas = [\"MaterialBindingAPI\"]\n{indent})\n{indent}{{\n");
        Extent(o, p.Positions, a);
        o.Append($"{a}int[] faceVertexCounts = [");
        for (var i = 0; i < p.Indices.Length / 3; i++) o.Append(i > 0 ? ", 3" : "3");
        o.Append("]\n");
        o.Append($"{a}int[] faceVertexIndices = [");
        for (var i = 0; i < p.Indices.Length; i++) { if (i > 0) o.Append(", "); o.Append(p.Indices[i]); }
        o.Append("]\n");
        if (material != null) o.Append($"{a}rel material:binding = <{material}>\n");
        // Flat shaded: every vertex belongs to one face, so its normal is per vertex.
        Points(o, "normal3f[]", "normals", p.Normals, a, "interpolation = \"vertex\"");
        o.Append($"{a}uniform token orientation = \"rightHanded\"\n");
        Points(o, "point3f[]", "points", p.Positions, a);
        if (p.Uvs is { } uv)
        {
            o.Append($"{a}texCoord2f[] primvars:st = [");
            for (var i = 0; i + 1 < uv.Length; i += 2) { if (i > 0) o.Append(", "); o.Append($"({F(uv[i])}, {F(uv[i + 1])})"); }
            o.Append($"] (\n{a}    interpolation = \"vertex\"\n{a})\n");
        }
        o.Append($"{a}uniform token subdivisionScheme = \"none\"\n");
        o.Append($"{indent}}}\n");
    }

    static void Curves(StringBuilder o, string name, float[] segments, string material, string indent)
    {
        var a = indent + "    ";
        o.Append($"\n{indent}def BasisCurves {Quote(name)} (\n{a}prepend apiSchemas = [\"MaterialBindingAPI\"]\n{indent})\n{indent}{{\n");
        o.Append($"{a}uniform token type = \"linear\"\n");
        o.Append($"{a}int[] curveVertexCounts = [");
        for (var i = 0; i < segments.Length / 6; i++) o.Append(i > 0 ? ", 2" : "2");
        o.Append("]\n");
        Extent(o, segments, a);
        if (material != null) o.Append($"{a}rel material:binding = <{material}>\n");
        Points(o, "point3f[]", "points", segments, a);
        o.Append($"{a}float[] widths = [0.005] (\n{a}    interpolation = \"constant\"\n{a})\n");
        o.Append($"{indent}}}\n");
    }

    // ─── USDZ: an uncompressed zip, each file's data aligned to 64 bytes ────

    static readonly uint[] Crc = Enumerable.Range(0, 256).Select(n =>
    {
        var c = (uint)n;
        for (var k = 0; k < 8; k++) c = (c & 1) != 0 ? 0xEDB88320 ^ (c >> 1) : c >> 1;
        return c;
    }).ToArray();

    static uint Crc32(ReadOnlySpan<byte> data)
    {
        var c = 0xFFFFFFFFu;
        foreach (var b in data) c = Crc[(c ^ b) & 0xFF] ^ (c >> 8);
        return c ^ 0xFFFFFFFFu;
    }

    public static byte[] Package(IReadOnlyList<(string Name, byte[] Data)> files)
    {
        using var o = new MemoryStream();
        var central = new List<(string Name, uint Crc, int Size, int Offset, int Extra)>();
        // DOS time and date of 1.1.1980: a package says nothing of when it was made.
        const ushort Time = 0, Date = 0x21;
        foreach (var (name, data) in files)
        {
            var nameBytes = Encoding.UTF8.GetBytes(name);
            var offset = (int)o.Length;
            // The data starts after the 30-byte header, the name and an extra field padded so it lands on 64 bytes (an extra field is 4 bytes at least).
            var start = offset + 30 + nameBytes.Length;
            var extra = (64 - (start + 4) % 64) % 64 + 4;
            var crc = Crc32(data);
            var h = new byte[30].AsSpan();
            BinaryPrimitives.WriteUInt32LittleEndian(h, 0x04034B50);
            BinaryPrimitives.WriteUInt16LittleEndian(h[4..], 20);   // version needed
            BinaryPrimitives.WriteUInt16LittleEndian(h[6..], 0x0800); // UTF-8 names
            BinaryPrimitives.WriteUInt16LittleEndian(h[8..], 0);     // stored
            BinaryPrimitives.WriteUInt16LittleEndian(h[10..], Time);
            BinaryPrimitives.WriteUInt16LittleEndian(h[12..], Date);
            BinaryPrimitives.WriteUInt32LittleEndian(h[14..], crc);
            BinaryPrimitives.WriteUInt32LittleEndian(h[18..], (uint)data.Length);
            BinaryPrimitives.WriteUInt32LittleEndian(h[22..], (uint)data.Length);
            BinaryPrimitives.WriteUInt16LittleEndian(h[26..], (ushort)nameBytes.Length);
            BinaryPrimitives.WriteUInt16LittleEndian(h[28..], (ushort)extra);
            o.Write(h);
            o.Write(nameBytes);
            var pad = new byte[extra];
            BinaryPrimitives.WriteUInt16LittleEndian(pad, 0x1986);   // an unregistered id, as the USD tools pad with
            BinaryPrimitives.WriteUInt16LittleEndian(pad.AsSpan(2), (ushort)(extra - 4));
            o.Write(pad);
            o.Write(data);
            central.Add((name, crc, data.Length, offset, extra));
        }
        var cdStart = (int)o.Length;
        foreach (var (name, crc, size, offset, _) in central)
        {
            var nameBytes = Encoding.UTF8.GetBytes(name);
            var c = new byte[46].AsSpan();
            BinaryPrimitives.WriteUInt32LittleEndian(c, 0x02014B50);
            BinaryPrimitives.WriteUInt16LittleEndian(c[4..], 20);
            BinaryPrimitives.WriteUInt16LittleEndian(c[6..], 20);
            BinaryPrimitives.WriteUInt16LittleEndian(c[8..], 0x0800);
            BinaryPrimitives.WriteUInt16LittleEndian(c[10..], 0);
            BinaryPrimitives.WriteUInt16LittleEndian(c[12..], Time);
            BinaryPrimitives.WriteUInt16LittleEndian(c[14..], Date);
            BinaryPrimitives.WriteUInt32LittleEndian(c[16..], crc);
            BinaryPrimitives.WriteUInt32LittleEndian(c[20..], (uint)size);
            BinaryPrimitives.WriteUInt32LittleEndian(c[24..], (uint)size);
            BinaryPrimitives.WriteUInt16LittleEndian(c[28..], (ushort)nameBytes.Length);
            BinaryPrimitives.WriteUInt32LittleEndian(c[42..], (uint)offset);
            o.Write(c);
            o.Write(nameBytes);
        }
        var cdSize = (int)o.Length - cdStart;
        Span<byte> end = stackalloc byte[22];
        BinaryPrimitives.WriteUInt32LittleEndian(end, 0x06054B50);
        BinaryPrimitives.WriteUInt16LittleEndian(end[8..], (ushort)central.Count);
        BinaryPrimitives.WriteUInt16LittleEndian(end[10..], (ushort)central.Count);
        BinaryPrimitives.WriteUInt32LittleEndian(end[12..], (uint)cdSize);
        BinaryPrimitives.WriteUInt32LittleEndian(end[16..], (uint)cdStart);
        o.Write(end);
        return o.ToArray();
    }
}
