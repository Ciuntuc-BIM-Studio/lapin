using System.Buffers.Binary;
using System.Text;
using System.Text.Json;
using Lapin.Geometry;
using Lapin.Platform;

namespace Lapin.Mesh;

/// <summary>
/// A scene as glTF 2.0 (Khronos), written after the specification: one node
/// for the project (its offset to real coordinates), the building, a node per
/// storey, a node per element with its mesh (an assembly a node over its
/// parts' nodes), a primitive per material, and the element's identity in
/// <c>extras</c> (GlobalId, IFC class, type). Y up
/// as glTF asks (the model's Z up turns: x, z, −y), metres; base colours in
/// linear RGB with each material's metallic and roughness, glass through
/// KHR_materials_transmission and KHR_materials_ior, blended where a material is
/// transparent, a material's own image as its base colour texture and its normal map as its normalTexture.
/// Edges, when the scene has them, are a LINES primitive.
/// The elements' lights go as KHR_lights_punctual (a node under the element's, named after its GlobalId), the saved 3D views'
/// cameras as glTF cameras and the sun as a directional light (nodes under the project's, beside the building): glTF's lights
/// and cameras look down their −Z with +Y up (docs/plan-render-bridge.md, R1).
/// GLB is one binary file (JSON chunk, BIN chunk); .gltf keeps the buffer
/// inside as a data URI, so either is one file.
/// </summary>
public static class GltfWriter
{
    const int ArrayBuffer = 34962, ElementArrayBuffer = 34963;
    const int Float = 5126, UnsignedInt = 5125, UnsignedByte = 5121;
    const int Triangles = 4, Lines = 1;

    /// <summary>
    /// The most geometry one file holds: a GLB's offsets and lengths are 32-bit and its chunks live in one array (under
    /// 2 GB); a .gltf's buffer is one base64 string (under a billion characters), three bytes making four.
    /// </summary>
    public const long MaxGlbBytes = 1_500_000_000, MaxGltfBytes = 750_000_000;

    public static byte[] Glb(MeshScene scene) => Write(scene, binary: true, MaxGlbBytes);
    public static byte[] Gltf(MeshScene scene) => Write(scene, binary: false, MaxGltfBytes);

    sealed class Buffers(long limit, bool binary)
    {
        public readonly MemoryStream Bin = new();
        public readonly List<(int Offset, int Length, int Target)> Views = [];
        public readonly List<Action<Utf8JsonWriter>> Accessors = [];

        int View(ReadOnlySpan<byte> bytes, int target)
        {
            // Refused before an offset wraps past 2 GB (which wrote a file no reader opens) or the array cannot grow.
            if (Bin.Length + 3 + bytes.Length > limit)
                throw new CommandException($"The model is too large for one {(binary ? "GLB" : ".gltf")} file (at most {limit / 1_000_000} MB of geometry): export a part of it (a 3D view, some storeys), or as Fragments or USD.");
            while (Bin.Length % 4 != 0) Bin.WriteByte(0);
            var offset = (int)Bin.Length;
            // target 0: not a vertex or index buffer (an image); left out of the view.
            Bin.Write(bytes);
            Views.Add((offset, bytes.Length, target));
            return Views.Count - 1;
        }

        /// <summary>VEC3 floats, turned Y up; with their bounds when <paramref name="bounds"/> (positions must have them).</summary>
        public int Vec3(float[] zUp, bool bounds)
        {
            var n = zUp.Length / 3;
            var yUp = new float[n * 3];
            for (var i = 0; i < n; i++)
            {
                var (x, y, z) = MeshMath.ToYUp(zUp[i * 3], zUp[i * 3 + 1], zUp[i * 3 + 2]);
                yUp[i * 3] = (float)x; yUp[i * 3 + 1] = (float)y; yUp[i * 3 + 2] = (float)z;
            }
            var (min, max) = MeshMath.Bounds(yUp);
            var bytes = new byte[yUp.Length * 4];
            for (var i = 0; i < yUp.Length; i++) BinaryPrimitives.WriteSingleLittleEndian(bytes.AsSpan(i * 4), yUp[i]);
            var view = View(bytes, ArrayBuffer);
            Accessors.Add(w =>
            {
                w.WriteNumber("bufferView", view); w.WriteNumber("componentType", Float); w.WriteNumber("count", n); w.WriteString("type", "VEC3");
                if (bounds)
                {
                    w.WriteStartArray("min"); foreach (var v in min) w.WriteNumberValue(v); w.WriteEndArray();
                    w.WriteStartArray("max"); foreach (var v in max) w.WriteNumberValue(v); w.WriteEndArray();
                }
            });
            return Accessors.Count - 1;
        }

        /// <summary>
        /// Tangents (xyz Z up, w the handedness ±1) as glTF's TANGENT, VEC4 floats turned Y up (a turn keeps the handedness); xyz made
        /// unit, w ±1, as the specification asks.
        /// </summary>
        public int Tangents(float[] zUp)
        {
            var n = zUp.Length / 4;
            var bytes = new byte[n * 16];
            for (var i = 0; i < n; i++)
            {
                var (x, y, z) = MeshMath.ToYUp(zUp[i * 4], zUp[i * 4 + 1], zUp[i * 4 + 2]);
                var l = Math.Sqrt(x * x + y * y + z * z);
                if (!(l > 1e-12) || !double.IsFinite(l)) (x, y, z, l) = (1, 0, 0, 1);
                BinaryPrimitives.WriteSingleLittleEndian(bytes.AsSpan(i * 16), (float)(x / l));
                BinaryPrimitives.WriteSingleLittleEndian(bytes.AsSpan(i * 16 + 4), (float)(y / l));
                BinaryPrimitives.WriteSingleLittleEndian(bytes.AsSpan(i * 16 + 8), (float)(z / l));
                BinaryPrimitives.WriteSingleLittleEndian(bytes.AsSpan(i * 16 + 12), zUp[i * 4 + 3] < 0 ? -1f : 1f);
            }
            var view = View(bytes, ArrayBuffer);
            Accessors.Add(w => { w.WriteNumber("bufferView", view); w.WriteNumber("componentType", Float); w.WriteNumber("count", n); w.WriteString("type", "VEC4"); });
            return Accessors.Count - 1;
        }

        /// <summary>VEC2 floats as they are (texture coordinates; glTF's v runs down, so it is turned).</summary>
        public int Vec2Flip(float[] uv)
        {
            var bytes = new byte[uv.Length * 4];
            for (var i = 0; i < uv.Length; i++) BinaryPrimitives.WriteSingleLittleEndian(bytes.AsSpan(i * 4), i % 2 == 1 ? -uv[i] : uv[i]);
            var view = View(bytes, ArrayBuffer);
            Accessors.Add(w => { w.WriteNumber("bufferView", view); w.WriteNumber("componentType", Float); w.WriteNumber("count", uv.Length / 2); w.WriteString("type", "VEC2"); });
            return Accessors.Count - 1;
        }

        /// <summary>VEC2 floats with v turned as glTF has it (v' = 1 − v: an image's top row is glTF's v = 0, the view's v = 1).</summary>
        public int Vec2Top(float[] uv)
        {
            var bytes = new byte[uv.Length * 4];
            for (var i = 0; i < uv.Length; i++) BinaryPrimitives.WriteSingleLittleEndian(bytes.AsSpan(i * 4), i % 2 == 1 ? 1 - uv[i] : uv[i]);
            var view = View(bytes, ArrayBuffer);
            Accessors.Add(w => { w.WriteNumber("bufferView", view); w.WriteNumber("componentType", Float); w.WriteNumber("count", uv.Length / 2); w.WriteString("type", "VEC2"); });
            return Accessors.Count - 1;
        }

        /// <summary>
        /// Vertex colours (rgb, linear 0–1) times a tint, as COLOR_0: normalized unsigned bytes, four a vertex (alpha 1), so every
        /// vertex starts on four bytes as glTF asks.
        /// </summary>
        public int Color4(float[] rgb, float tr, float tg, float tb)
        {
            var n = rgb.Length / 3;
            var bytes = new byte[n * 4];
            static byte B(float v) => (byte)Math.Clamp((int)MathF.Round(v * 255), 0, 255);
            for (var i = 0; i < n; i++)
            {
                bytes[i * 4] = B(rgb[i * 3] * tr); bytes[i * 4 + 1] = B(rgb[i * 3 + 1] * tg); bytes[i * 4 + 2] = B(rgb[i * 3 + 2] * tb); bytes[i * 4 + 3] = 255;
            }
            var view = View(bytes, ArrayBuffer);
            Accessors.Add(w => { w.WriteNumber("bufferView", view); w.WriteNumber("componentType", UnsignedByte); w.WriteBoolean("normalized", true); w.WriteNumber("count", n); w.WriteString("type", "VEC4"); });
            return Accessors.Count - 1;
        }

        /// <summary>A file's bytes as a view of their own (an image in a GLB): no target.</summary>
        public int Raw(byte[] bytes) => View(bytes, 0);

        public int Indices(int[] indices)
        {
            var bytes = new byte[indices.Length * 4];
            for (var i = 0; i < indices.Length; i++) BinaryPrimitives.WriteUInt32LittleEndian(bytes.AsSpan(i * 4), (uint)indices[i]);
            var view = View(bytes, ElementArrayBuffer);
            Accessors.Add(w => { w.WriteNumber("bufferView", view); w.WriteNumber("componentType", UnsignedInt); w.WriteNumber("count", indices.Length); w.WriteString("type", "SCALAR"); });
            return Accessors.Count - 1;
        }
    }

    /// <summary>sRGB (0–1) to linear, as glTF's base colour factor takes it.</summary>
    public static float Linear(float c) => c <= 0.04045f ? c / 12.92f : MathF.Pow((c + 0.055f) / 1.055f, 2.4f);

    /// <summary>The file, its geometry at most <paramref name="limit"/> bytes (tests take a small one).</summary>
    internal static byte[] Write(MeshScene scene, bool binary, long limit)
    {
        var buffers = new Buffers(limit, binary);
        // Meshes first: their accessors and views fill the buffer.
        // Repeated elements share one prototype mesh and carry a node translation (docs/plan-instancing.md).
        var instanced = MeshInstancing.Analyze(scene);
        var protoMeshIndex = new int[instanced.Prototypes.Count];
        var meshes = new List<(string Name, List<(int Position, int Normal, int Indices, int Material, int? Uv)> Triangles, int? EdgePositions)>();
        var meshOf = new Dictionary<MeshElement, int>();
        var translationOf = new Dictionary<MeshElement, Vec3>(ReferenceEqualityComparer.Instance);
        var edgeMaterial = scene.Materials.Count;
        for (var pi = 0; pi < instanced.Prototypes.Count; pi++)
        {
            var proto = instanced.Prototypes[pi];
            var prims = proto.LocalParts.Select(p => (buffers.Vec3(p.Positions, true), buffers.Vec3(p.Normals, false), buffers.Indices(p.Indices), p.Material, p.Uvs is { } uv ? buffers.Vec2Flip(uv) : (int?)null)).ToList();
            int? edges = proto.LocalEdges.Length >= 6 ? buffers.Vec3(proto.LocalEdges, true) : null;
            meshes.Add(($"Instance_{pi}", prims, edges));
            protoMeshIndex[pi] = meshes.Count - 1;
        }
        foreach (var g in scene.Groups)
            foreach (var e in g.Elements.SelectMany(x => x.Flatten()))
            {
                // An assembly has no mesh of its own: it is a node over its parts' nodes.
                if (e.Parts.Count == 0 && e.Edges.Length < 6) continue;
                if (instanced.Instances.TryGetValue(e, out var inst))
                {
                    meshOf[e] = protoMeshIndex[inst.PrototypeIndex];
                    translationOf[e] = inst.Translation;
                    continue;
                }
                var prims = e.Parts.Select(p => (buffers.Vec3(p.Positions, true), buffers.Vec3(p.Normals, false), buffers.Indices(p.Indices), p.Material, p.Uvs is { } uv ? buffers.Vec2Flip(uv) : (int?)null)).ToList();
                int? edges = e.Edges.Length >= 6 ? buffers.Vec3(e.Edges, true) : null;
                meshes.Add((e.Name, prims, edges));
                meshOf[e] = meshes.Count - 1;
            }
        var anyEdges = meshes.Any(x => x.EdgePositions != null);
        // Point clouds (decision 396): a mesh of points each, with its colours (linear, as glTF's COLOR_0 is).
        var clouds = scene.Clouds.Where(c => c.Positions.Length >= 3).Select(c =>
        {
            var lin = new float[c.Colors.Length];
            for (var i = 0; i < lin.Length; i++) lin[i] = Linear(c.Colors[i] / 255f);
            return (c.Name, Position: buffers.Vec3(c.Positions, true), Color: buffers.Vec3(lin, false));
        }).ToList();
        // The realistic plants (docs/plan-render-bridge.md R5): each prototype's geometry once; a COLOR_0 per prototype and tint (the
        // view's per-plant tint times the prototype's shading), beside the same positions and triangles; a mesh per prototype, tint
        // and materials, which every plant of that kind is a node of (glTF's own instancing: a reader makes one mesh of it).
        var plantMeshes = new List<(string Name, List<(int Position, int Normal, int? Uv, int Color, int Indices, int Material, int? Tangent)> Prims)>();
        var plantMeshOf = new Dictionary<MeshPlant, int>(ReferenceEqualityComparer.Instance);
        {
            var shared = new Dictionary<(int, bool), (int Position, int Normal, int Indices)>();
            var uvs = new Dictionary<(int, bool), int>();
            var tangents = new Dictionary<(int, bool), int>();
            var colours = new Dictionary<(int, bool, string), int>();
            var byKey = new Dictionary<string, int>(StringComparer.Ordinal);
            // The normals made unit as glTF asks (the view's generator leaves some a little long; a light is shaded the same).
            (int, int, int?, int, int?) Shared(int proto, bool wood, MeshPlantMesh m, int material)
            {
                if (!shared.TryGetValue((proto, wood), out var s))
                    shared[(proto, wood)] = s = (buffers.Vec3(m.Positions, true), buffers.Vec3(UnitNormals(m.Normals), false), buffers.Indices(m.Indices));
                // Texture coordinates only for a material with an image (plain leaves, grass, have none).
                int? uv = null;
                if (scene.Materials[material].Mapped)
                    uv = uvs.TryGetValue((proto, wood), out var u) ? u : uvs[(proto, wood)] = buffers.Vec2Top(m.Uvs);
                // A plant provider's tangents where its material has a normal map (docs/plan-plant-providers.md S6), so a reader need not make its own.
                int? tangent = null;
                if (scene.Materials[material].NormalMap != null && m.Tangents is { } tg)
                    tangent = tangents.TryGetValue((proto, wood), out var t) ? t : tangents[(proto, wood)] = buffers.Tangents(tg);
                return (s.Position, s.Normal, uv, s.Indices, tangent);
            }
            foreach (var g in scene.Groups)
                foreach (var e in g.Elements.SelectMany(x => x.Flatten()))
                    foreach (var p in e.Plants ?? [])
                    {
                        var proto = scene.Prototypes[p.Prototype];
                        var tint = string.Join(",", p.Tint.Select(t => t.ToString("0.####", System.Globalization.CultureInfo.InvariantCulture)));
                        var key = $"{p.Prototype}|{tint}|{p.Leaves}|{p.Bark}";
                        if (!byKey.TryGetValue(key, out var mesh))
                        {
                            var prims = new List<(int, int, int?, int, int, int, int?)>();
                            if (proto.Wood is { } wood && p.Bark >= 0)
                            {
                                var (pos, nor, uv, idx, tan) = Shared(p.Prototype, true, wood, p.Bark);
                                // The bark takes the tint's green, as the view's.
                                var ck = (p.Prototype, true, tint);
                                if (!colours.TryGetValue(ck, out var col)) colours[ck] = col = buffers.Color4(wood.Colors, p.Tint[1], p.Tint[1], p.Tint[1]);
                                prims.Add((pos, nor, uv, col, idx, p.Bark, tan));
                            }
                            {
                                var (pos, nor, uv, idx, tan) = Shared(p.Prototype, false, proto.Leaves, p.Leaves);
                                var ck = (p.Prototype, false, tint);
                                if (!colours.TryGetValue(ck, out var col)) colours[ck] = col = buffers.Color4(proto.Leaves.Colors, p.Tint[0], p.Tint[1], p.Tint[2]);
                                prims.Add((pos, nor, uv, col, idx, p.Leaves, tan));
                            }
                            plantMeshes.Add(($"Plant {proto.Key} {tint}", prims));
                            byKey[key] = mesh = plantMeshes.Count - 1;
                        }
                        plantMeshOf[p] = mesh;
                    }
        }
        // The materials' own images: one each, in the buffer (GLB) or as data URIs (.gltf); a texture per image, all on one repeating sampler.
        // Its normal map too (glTF's normalTexture); a bump map has no place in glTF 2.0's core and stays out.
        var textured = new List<MeshTexture>();
        var textureOf = new Dictionary<int, int>();
        var normalOf = new Dictionary<int, int>();
        var imageViews = new List<int>();
        // One image however many materials wear it (the foliage atlas: every species' leaves).
        var imageOf = new Dictionary<MeshTexture, int>(ReferenceEqualityComparer.Instance);
        int Image(MeshTexture t)
        {
            if (imageOf.TryGetValue(t, out var known)) return known;
            imageOf[t] = textured.Count;
            textured.Add(t);
            imageViews.Add(binary ? buffers.Raw(t.Bytes) : -1);
            return textured.Count - 1;
        }
        // Its roughness map as the metallicRoughnessTexture (glTF reads roughness from green, metalness from blue): a grey image has
        // both alike, right for a dielectric, whose metallicFactor of 0 keeps it so; a metal's goes out without it (docs/plan-render.md, S1).
        // Its occlusion map as the occlusionTexture (red), at its strength.
        var roughnessOf = new Dictionary<int, int>();
        var occlusionOf = new Dictionary<int, int>();
        for (var i = 0; i < scene.Materials.Count; i++)
        {
            var mm = scene.Materials[i];
            if (mm.Texture is { } t) textureOf[i] = Image(t);
            if (mm.NormalMap is { } nm) normalOf[i] = Image(nm);
            if (mm.RoughnessMap is { } rm && mm.Pbr.Metalness == 0) roughnessOf[i] = Image(rm);
            if (mm.OcclusionMap is { } om) occlusionOf[i] = Image(om);
        }

        using var json = new MemoryStream();
        using (var w = new Utf8JsonWriter(json))
        {
            w.WriteStartObject();
            w.WriteStartObject("asset"); w.WriteString("version", "2.0"); w.WriteString("generator", "Lapin"); w.WriteEndObject();
            // The material extensions the materials use (glass, an index of refraction, a light's strength): a reader without them still reads the core values.
            var used = Extensions(scene);
            if (scene.Lights.Count > 0) used.Add(LightsExtension);
            if (used.Count > 0) { w.WriteStartArray("extensionsUsed"); foreach (var x in used) w.WriteStringValue(x); w.WriteEndArray(); }
            w.WriteNumber("scene", 0);
            w.WriteStartArray("scenes"); w.WriteStartObject(); w.WriteString("name", scene.Project); w.WriteStartArray("nodes"); w.WriteNumberValue(0); w.WriteEndArray(); w.WriteEndObject(); w.WriteEndArray();

            // The plants' meshes come after the elements' and the clouds'.
            var element0 = meshes.Count + clouds.Count;
            // Nodes: the project (0), the building (1), then each group, its elements, and an assembly's parts under it.
            // Every node takes its index before its children are numbered, then all are written in order.
            var nodes = new List<Action<Utf8JsonWriter>>();
            // The lights by element (the sun has none: it goes under the project), each its index in the extension's list.
            var lightsOf = scene.Lights.Select((l, i) => (l, i)).Where(x => x.l.ElementId.Length > 0).ToLookup(x => x.l.ElementId, x => x.i);
            int LightNode(int i)
            {
                var l = scene.Lights[i];
                nodes.Add(w =>
                {
                    w.WriteStartObject(); w.WriteString("name", l.Name);
                    if (l.Kind == "directional" || l.Kind == "spot") Rotation(w, l.Aim, l.Across);
                    if (l.Kind != "directional") Translation(w, l.Position);
                    w.WriteStartObject("extensions"); w.WriteStartObject(LightsExtension); w.WriteNumber("light", i); w.WriteEndObject(); w.WriteEndObject();
                    w.WriteStartObject("extras"); w.WriteString("kind", "light"); if (l.ElementId.Length > 0) w.WriteString("globalId", l.ElementId); w.WriteString("source", l.Source); w.WriteEndObject();
                    w.WriteEndObject();
                });
                return nodes.Count - 1;
            }
            // A plant: a node of its prototype's mesh, at its foot, turned about the vertical (the model's Z, glTF's Y), scaled whole.
            int PlantNode(MeshPlant p, MeshElement e)
            {
                var mesh = element0 + plantMeshOf[p];
                nodes.Add(w =>
                {
                    w.WriteStartObject(); w.WriteString("name", p.Name); w.WriteNumber("mesh", mesh);
                    Translation(w, new Vec3(p.X, p.Y, p.Z));
                    var (sh, ch) = (Math.Sin(p.Turn / 2), Math.Cos(p.Turn / 2));
                    if (Math.Abs(sh) > 1e-12)
                    {
                        w.WriteStartArray("rotation"); w.WriteNumberValue(0); w.WriteNumberValue(Math.Round(sh, 9)); w.WriteNumberValue(0); w.WriteNumberValue(Math.Round(ch, 9)); w.WriteEndArray();
                    }
                    if (Math.Abs(p.Scale - 1) > 1e-9) { w.WriteStartArray("scale"); for (var k = 0; k < 3; k++) w.WriteNumberValue(Math.Round(p.Scale, 6)); w.WriteEndArray(); }
                    w.WriteStartObject("extras"); w.WriteString("kind", "plant"); w.WriteString("species", p.Species); w.WriteNumber("seed", p.Seed); w.WriteString("planting", e.GlobalId); w.WriteEndObject();
                    w.WriteEndObject();
                });
                return nodes.Count - 1;
            }
            int Node(MeshElement e, MeshGroup g)
            {
                var index = nodes.Count;
                nodes.Add(null!);
                var children = (e.Children ?? []).Select(c => Node(c, g)).ToList();
                foreach (var li in lightsOf[e.GlobalId]) children.Add(LightNode(li));
                foreach (var p in e.Plants ?? []) children.Add(PlantNode(p, e));
                nodes[index] = w =>
                {
                    w.WriteStartObject(); w.WriteString("name", e.Name);
                    if (meshOf.TryGetValue(e, out var mesh)) w.WriteNumber("mesh", mesh);
                    if (translationOf.TryGetValue(e, out var tr) && tr != Vec3.Zero) Translation(w, tr);
                    if (children.Count > 0) { w.WriteStartArray("children"); foreach (var c in children) w.WriteNumberValue(c); w.WriteEndArray(); }
                    w.WriteStartObject("extras"); w.WriteString("globalId", e.GlobalId); w.WriteString("ifcClass", e.IfcClass); if (e.Type != null) w.WriteString("type", e.Type); w.WriteString("storey", g.Name); w.WriteEndObject();
                    w.WriteEndObject();
                };
                return index;
            }
            nodes.Add(null!); nodes.Add(null!);
            var groupNodes = new List<int>();
            foreach (var g in scene.Groups)
            {
                // Flat (a render link's): the elements straight under the building, their storey only in their extras.
                if (scene.Flat) { groupNodes.AddRange(g.Elements.Select(e => Node(e, g))); continue; }
                var index = nodes.Count;
                nodes.Add(null!);
                groupNodes.Add(index);
                var children = g.Elements.Select(e => Node(e, g)).ToList();
                nodes[index] = w =>
                {
                    w.WriteStartObject(); w.WriteString("name", g.Name);
                    w.WriteStartArray("children"); foreach (var c in children) w.WriteNumberValue(c); w.WriteEndArray();
                    w.WriteStartObject("extras"); w.WriteString("globalId", g.GlobalId); w.WriteString("ifcClass", g.IfcClass); w.WriteNumber("elevation", g.Elevation); w.WriteEndObject();
                    w.WriteEndObject();
                };
            }
            var cloudNodes = new List<int>();
            // The cameras and the sun, under the project beside the building (so the root's offset carries them as the geometry).
            var viewNodes = new List<int>();
            for (var ci = 0; ci < scene.Cameras.Count; ci++)
            {
                var (cam, camera) = (scene.Cameras[ci], ci);
                viewNodes.Add(nodes.Count);
                nodes.Add(w =>
                {
                    w.WriteStartObject(); w.WriteString("name", cam.Name); w.WriteNumber("camera", camera);
                    // Up is the model's Z, as the 3D view's camera has it; looking straight down, the way it faced in plan.
                    var look = cam.Target - cam.Eye;
                    Rotation(w, look, Vec3.UnitZ, new Vec3(look.X, look.Y, 0));
                    Translation(w, cam.Eye);
                    w.WriteStartObject("extras"); w.WriteString("kind", "camera"); w.WriteString("viewId", cam.ViewId); w.WriteEndObject();
                    w.WriteEndObject();
                });
            }
            for (var li = 0; li < scene.Lights.Count; li++)
                if (scene.Lights[li].ElementId.Length == 0) viewNodes.Add(LightNode(li));
            nodes[0] = w =>
            {
                w.WriteStartObject();
                w.WriteString("name", scene.Project);
                var (rx, ry, rz) = MeshMath.ToYUp(scene.RootOffset.X, scene.RootOffset.Y, scene.RootOffset.Z);
                if (rx != 0 || ry != 0 || rz != 0) { w.WriteStartArray("translation"); w.WriteNumberValue(rx); w.WriteNumberValue(ry); w.WriteNumberValue(rz); w.WriteEndArray(); }
                w.WriteStartArray("children"); w.WriteNumberValue(1); foreach (var n in cloudNodes) w.WriteNumberValue(n); foreach (var n in viewNodes) w.WriteNumberValue(n); w.WriteEndArray();
                w.WriteEndObject();
            };
            nodes[1] = w =>
            {
                w.WriteStartObject(); w.WriteString("name", scene.Building);
                w.WriteStartArray("children"); foreach (var n in groupNodes) w.WriteNumberValue(n); w.WriteEndArray();
                w.WriteStartObject("extras"); w.WriteString("ifcClass", "IfcBuilding"); w.WriteEndObject();
                w.WriteEndObject();
            };
            // The clouds' nodes, under the project beside the building.
            for (var ci = 0; ci < clouds.Count; ci++)
            {
                var (name, mesh) = (clouds[ci].Name, meshes.Count + ci);
                cloudNodes.Add(nodes.Count);
                nodes.Add(w => { w.WriteStartObject(); w.WriteString("name", name); w.WriteNumber("mesh", mesh); w.WriteStartObject("extras"); w.WriteString("kind", "pointCloud"); w.WriteEndObject(); w.WriteEndObject(); });
            }
            w.WriteStartArray("nodes");
            foreach (var node in nodes) node(w);
            w.WriteEndArray();

            if (scene.Cameras.Count > 0)
            {
                w.WriteStartArray("cameras");
                foreach (var cam in scene.Cameras)
                {
                    w.WriteStartObject(); w.WriteString("name", cam.Name);
                    if (cam.Ortho)
                    {
                        // ymag: half the height the view sees; xmag by its window (the 3D view's 16:9 when the view keeps none).
                        var aspect = cam.Aspect ?? MeshLights.DefaultAspect;
                        w.WriteString("type", "orthographic");
                        w.WriteStartObject("orthographic");
                        w.WriteNumber("xmag", cam.HalfHeight * aspect); w.WriteNumber("ymag", cam.HalfHeight);
                        w.WriteNumber("znear", MeshLights.ZNear); w.WriteNumber("zfar", MeshLights.OrthoZFar);
                        w.WriteEndObject();
                    }
                    else
                    {
                        // No zfar: an infinite projection, as the spec allows.
                        w.WriteString("type", "perspective");
                        w.WriteStartObject("perspective");
                        if (cam.Aspect is { } a) w.WriteNumber("aspectRatio", a);
                        w.WriteNumber("yfov", cam.YFov); w.WriteNumber("znear", MeshLights.ZNear);
                        w.WriteEndObject();
                    }
                    w.WriteEndObject();
                }
                w.WriteEndArray();
            }

            if (scene.Lights.Count > 0)
            {
                w.WriteStartObject("extensions"); w.WriteStartObject(LightsExtension); w.WriteStartArray("lights");
                foreach (var l in scene.Lights)
                {
                    w.WriteStartObject(); w.WriteString("name", l.Name); w.WriteString("type", l.Kind);
                    w.WriteStartArray("color"); w.WriteNumberValue(Math.Round(l.Color.R, 6)); w.WriteNumberValue(Math.Round(l.Color.G, 6)); w.WriteNumberValue(Math.Round(l.Color.B, 6)); w.WriteEndArray();
                    w.WriteNumber("intensity", l.Intensity);
                    if (l.Kind == "spot") { w.WriteStartObject("spot"); w.WriteNumber("innerConeAngle", l.Inner); w.WriteNumber("outerConeAngle", l.Outer); w.WriteEndObject(); }
                    w.WriteEndObject();
                }
                w.WriteEndArray(); w.WriteEndObject(); w.WriteEndObject();
            }

            w.WriteStartArray("meshes");
            foreach (var (name, prims, edges) in meshes)
            {
                w.WriteStartObject(); w.WriteString("name", name);
                w.WriteStartArray("primitives");
                foreach (var (pos, nor, idx, mat, uv) in prims)
                {
                    w.WriteStartObject();
                    w.WriteStartObject("attributes"); w.WriteNumber("POSITION", pos); w.WriteNumber("NORMAL", nor); if (uv is { } u) w.WriteNumber("TEXCOORD_0", u); w.WriteEndObject();
                    w.WriteNumber("indices", idx); w.WriteNumber("material", mat); w.WriteNumber("mode", Triangles);
                    w.WriteEndObject();
                }
                if (edges is { } ep)
                {
                    w.WriteStartObject();
                    w.WriteStartObject("attributes"); w.WriteNumber("POSITION", ep); w.WriteEndObject();
                    w.WriteNumber("material", edgeMaterial); w.WriteNumber("mode", Lines);
                    w.WriteEndObject();
                }
                w.WriteEndArray();
                w.WriteEndObject();
            }
            foreach (var (name, position, color) in clouds)
            {
                w.WriteStartObject(); w.WriteString("name", name);
                w.WriteStartArray("primitives");
                w.WriteStartObject();
                w.WriteStartObject("attributes"); w.WriteNumber("POSITION", position); w.WriteNumber("COLOR_0", color); w.WriteEndObject();
                w.WriteNumber("mode", 0);
                w.WriteEndObject();
                w.WriteEndArray();
                w.WriteEndObject();
            }
            foreach (var (name, prims) in plantMeshes)
            {
                w.WriteStartObject(); w.WriteString("name", name);
                w.WriteStartArray("primitives");
                foreach (var (pos, nor, uv, col, idx, mat, tan) in prims)
                {
                    w.WriteStartObject();
                    w.WriteStartObject("attributes"); w.WriteNumber("POSITION", pos); w.WriteNumber("NORMAL", nor); if (tan is { } tg) w.WriteNumber("TANGENT", tg); if (uv is { } u) w.WriteNumber("TEXCOORD_0", u); w.WriteNumber("COLOR_0", col); w.WriteEndObject();
                    w.WriteNumber("indices", idx); w.WriteNumber("material", mat); w.WriteNumber("mode", Triangles);
                    w.WriteEndObject();
                }
                w.WriteEndArray();
                w.WriteEndObject();
            }
            w.WriteEndArray();

            if (textured.Count > 0)
            {
                w.WriteStartArray("images");
                for (var k = 0; k < textured.Count; k++)
                {
                    var t = textured[k];
                    w.WriteStartObject(); w.WriteString("name", t.Name);
                    if (binary) { w.WriteNumber("bufferView", imageViews[k]); w.WriteString("mimeType", t.Mime); }
                    else w.WriteString("uri", $"data:{t.Mime};base64,{Convert.ToBase64String(t.Bytes)}");
                    w.WriteEndObject();
                }
                w.WriteEndArray();
                w.WriteStartArray("samplers");
                w.WriteStartObject(); w.WriteNumber("magFilter", 9729); w.WriteNumber("minFilter", 9987); w.WriteNumber("wrapS", 10497); w.WriteNumber("wrapT", 10497); w.WriteEndObject();
                w.WriteEndArray();
                w.WriteStartArray("textures");
                for (var k = 0; k < textured.Count; k++) { w.WriteStartObject(); w.WriteNumber("sampler", 0); w.WriteNumber("source", k); w.WriteEndObject(); }
                w.WriteEndArray();
            }

            w.WriteStartArray("materials");
            for (var mi = 0; mi < scene.Materials.Count; mi++)
            {
                var mat = scene.Materials[mi];
                // Textured, the image carries the colour: the factor stays white.
                int? normal = normalOf.TryGetValue(mi, out var nt) ? nt : null;
                int? rough = roughnessOf.TryGetValue(mi, out var rt) ? rt : null;
                int? occlusion = occlusionOf.TryGetValue(mi, out var ot) ? ot : null;
                // A plant's leaves and bark: the colour multiplies the (neutral) image, as the view tints them.
                if (textureOf.TryGetValue(mi, out var tex) && mat.Key?.StartsWith("plant:", StringComparison.Ordinal) != true) Material(w, mat.Name, 1, 1, 1, mat.Alpha, mat.Category, tex, mat.Pbr, normal, rough, occlusion);
                else Material(w, mat.Name, Linear(mat.R), Linear(mat.G), Linear(mat.B), mat.Alpha, mat.Category, textureOf.TryGetValue(mi, out var own) ? own : null, mat.Pbr, normal, rough, occlusion, mat.AlphaCutoff);
            }
            if (anyEdges) Material(w, "Edges", 0, 0, 0, 1, null);
            w.WriteEndArray();

            w.WriteStartArray("accessors");
            foreach (var a in buffers.Accessors) { w.WriteStartObject(); a(w); w.WriteEndObject(); }
            w.WriteEndArray();

            w.WriteStartArray("bufferViews");
            foreach (var (offset, length, target) in buffers.Views)
            {
                w.WriteStartObject(); w.WriteNumber("buffer", 0); w.WriteNumber("byteOffset", offset); w.WriteNumber("byteLength", length); if (target != 0) w.WriteNumber("target", target); w.WriteEndObject();
            }
            w.WriteEndArray();

            while (buffers.Bin.Length % 4 != 0) buffers.Bin.WriteByte(0);
            w.WriteStartArray("buffers");
            w.WriteStartObject();
            w.WriteNumber("byteLength", buffers.Bin.Length);
            if (!binary) w.WriteString("uri", "data:application/octet-stream;base64," + Convert.ToBase64String(buffers.Bin.GetBuffer(), 0, (int)buffers.Bin.Length));
            w.WriteEndObject();
            w.WriteEndArray();
            w.WriteEndObject();
        }
        if (!binary) return json.ToArray();

        // GLB: a 12-byte header, the JSON chunk padded with spaces, the BIN chunk padded with zeros, each to 4 bytes.
        var jsonBytes = json.ToArray();
        var jsonPadded = (jsonBytes.Length + 3) & ~3;
        var bin = buffers.Bin.ToArray();
        var total = 12 + 8 + jsonPadded + (bin.Length > 0 ? 8 + bin.Length : 0);
        var o = new byte[total];
        BinaryPrimitives.WriteUInt32LittleEndian(o, 0x46546C67);
        BinaryPrimitives.WriteUInt32LittleEndian(o.AsSpan(4), 2);
        BinaryPrimitives.WriteUInt32LittleEndian(o.AsSpan(8), (uint)total);
        BinaryPrimitives.WriteUInt32LittleEndian(o.AsSpan(12), (uint)jsonPadded);
        BinaryPrimitives.WriteUInt32LittleEndian(o.AsSpan(16), 0x4E4F534A);
        jsonBytes.CopyTo(o, 20);
        o.AsSpan(20 + jsonBytes.Length, jsonPadded - jsonBytes.Length).Fill((byte)' ');
        if (bin.Length > 0)
        {
            var b = 20 + jsonPadded;
            BinaryPrimitives.WriteUInt32LittleEndian(o.AsSpan(b), (uint)bin.Length);
            BinaryPrimitives.WriteUInt32LittleEndian(o.AsSpan(b + 4), 0x004E4942);
            bin.CopyTo(o, b + 8);
        }
        return o;
    }

    public const string LightsExtension = "KHR_lights_punctual";

    /// <summary>Normals of unit length (Z up, as given); one of no length points up.</summary>
    static float[] UnitNormals(float[] n)
    {
        var o = new float[n.Length];
        for (var i = 0; i + 2 < n.Length; i += 3)
        {
            var l = MathF.Sqrt(n[i] * n[i] + n[i + 1] * n[i + 1] + n[i + 2] * n[i + 2]);
            if (l > 1e-12f && float.IsFinite(l)) { o[i] = n[i] / l; o[i + 1] = n[i + 1] / l; o[i + 2] = n[i + 2] / l; }
            else o[i + 2] = 1;
        }
        return o;
    }

    /// <summary>A node's translation: a point of the model (Z up) turned Y up.</summary>
    static void Translation(Utf8JsonWriter w, Vec3 p)
    {
        var (x, y, z) = MeshMath.ToYUp(p.X, p.Y, p.Z);
        w.WriteStartArray("translation"); w.WriteNumberValue(x); w.WriteNumberValue(y); w.WriteNumberValue(z); w.WriteEndArray();
    }

    /// <summary>A node's rotation (a quaternion x, y, z, w) turning its −Z to <paramref name="forward"/> and its +Y towards <paramref name="up"/> (both Z up, turned Y up).</summary>
    static void Rotation(Utf8JsonWriter w, Vec3 forward, Vec3 up, Vec3 fallbackUp = default)
    {
        var q = LookRotation(forward, up, fallbackUp);
        w.WriteStartArray("rotation"); foreach (var v in q) w.WriteNumberValue(Math.Round(v, 9) == 0 ? 0 : Math.Round(v, 9)); w.WriteEndArray();
    }

    /// <summary>
    /// The quaternion (x, y, z, w) of a glTF node whose local −Z looks along <paramref name="forward"/> and whose +Y leans to
    /// <paramref name="up"/>, both given in the model's frame (Z up) and turned Y up as the file is. When the forward runs along
    /// the up (a light aimed straight down with the Z axis as up), <paramref name="fallbackUp"/> takes its place, else any square to it.
    /// </summary>
    public static double[] LookRotation(Vec3 forward, Vec3 up, Vec3 fallbackUp = default)
    {
        static Vec3 Y(Vec3 v) { var (x, y, z) = MeshMath.ToYUp(v.X, v.Y, v.Z); return new Vec3(x, y, z); }
        var f = Y(forward).Normalized();
        if (f == Vec3.Zero) return [0, 0, 0, 1];
        var zAxis = -f;
        Vec3 Right(Vec3 u) => Vec3.Cross(Y(u), zAxis);
        var x = Right(up);
        if (x.Length < 1e-9) x = Right(fallbackUp);
        if (x.Length < 1e-9) x = Vec3.Cross(Math.Abs(zAxis.X) < 0.9 ? new Vec3(1, 0, 0) : new Vec3(0, 1, 0), zAxis);
        x = x.Normalized();
        var y = Vec3.Cross(zAxis, x);
        // The rotation matrix's columns are x, y, zAxis: to a quaternion (Shepperd's method).
        double m00 = x.X, m01 = y.X, m02 = zAxis.X, m10 = x.Y, m11 = y.Y, m12 = zAxis.Y, m20 = x.Z, m21 = y.Z, m22 = zAxis.Z;
        var trace = m00 + m11 + m22;
        double qx, qy, qz, qw;
        if (trace > 0)
        {
            var s = Math.Sqrt(trace + 1) * 2;
            (qw, qx, qy, qz) = (0.25 * s, (m21 - m12) / s, (m02 - m20) / s, (m10 - m01) / s);
        }
        else if (m00 > m11 && m00 > m22)
        {
            var s = Math.Sqrt(1 + m00 - m11 - m22) * 2;
            (qw, qx, qy, qz) = ((m21 - m12) / s, 0.25 * s, (m01 + m10) / s, (m02 + m20) / s);
        }
        else if (m11 > m22)
        {
            var s = Math.Sqrt(1 + m11 - m00 - m22) * 2;
            (qw, qx, qy, qz) = ((m02 - m20) / s, (m01 + m10) / s, 0.25 * s, (m12 + m21) / s);
        }
        else
        {
            var s = Math.Sqrt(1 + m22 - m00 - m11) * 2;
            (qw, qx, qy, qz) = ((m10 - m01) / s, (m02 + m20) / s, (m12 + m21) / s, 0.25 * s);
        }
        var n = Math.Sqrt(qx * qx + qy * qy + qz * qz + qw * qw);
        return [qx / n, qy / n, qz / n, qw / n];
    }

    /// <summary>The glTF extensions a scene's materials need.</summary>
    static List<string> Extensions(MeshScene scene)
    {
        var o = new List<string>();
        if (scene.Materials.Any(m => m.Pbr.Transmission > 0)) o.Add("KHR_materials_transmission");
        if (scene.Materials.Any(m => Math.Abs(m.Pbr.Ior - 1.5) > 1e-6)) o.Add("KHR_materials_ior");
        if (scene.Materials.Any(m => m.Pbr.Emissive != null && m.Pbr.EmissiveStrength > 1)) o.Add("KHR_materials_emissive_strength");
        return o;
    }

    /// <summary>
    /// A material after glTF's metallic-roughness model: its name exactly as the project has it, the base colour (linear) and
    /// opacity, metallic and roughness from its look; glass with KHR_materials_transmission (and its alpha, for readers without it),
    /// its index of refraction (KHR_materials_ior), a light's emissive colour.
    /// </summary>
    static void Material(Utf8JsonWriter w, string name, float r, float g, float b, float a, string? category, int? texture = null, MaterialLook? look = null, int? normal = null, int? roughness = null, int? occlusion = null, float? cutoff = null)
    {
        var l = look ?? MaterialLook.Plain;
        w.WriteStartObject();
        w.WriteString("name", name);
        w.WriteStartObject("pbrMetallicRoughness");
        w.WriteStartArray("baseColorFactor"); w.WriteNumberValue(r); w.WriteNumberValue(g); w.WriteNumberValue(b); w.WriteNumberValue(a); w.WriteEndArray();
        if (texture is { } t) { w.WriteStartObject("baseColorTexture"); w.WriteNumber("index", t); w.WriteEndObject(); }
        w.WriteNumber("metallicFactor", Math.Round(l.Metalness, 4)); w.WriteNumber("roughnessFactor", Math.Round(l.Roughness, 4));
        if (roughness is { } rt) { w.WriteStartObject("metallicRoughnessTexture"); w.WriteNumber("index", rt); w.WriteEndObject(); }
        w.WriteEndObject();
        // Its normal map, at its strength (the scale glTF multiplies the map's x and y by).
        if (normal is { } n) { w.WriteStartObject("normalTexture"); w.WriteNumber("index", n); w.WriteNumber("scale", Math.Round(l.NormalStrength, 4)); w.WriteEndObject(); }
        if (occlusion is { } oc) { w.WriteStartObject("occlusionTexture"); w.WriteNumber("index", oc); w.WriteNumber("strength", Math.Round(l.AoStrength, 4)); w.WriteEndObject(); }
        if (l.Emissive != null)
        {
            var (er, eg, eb) = MeshScene.Rgb(l.Emissive);
            w.WriteStartArray("emissiveFactor"); w.WriteNumberValue(Linear(er)); w.WriteNumberValue(Linear(eg)); w.WriteNumberValue(Linear(eb)); w.WriteEndArray();
        }
        // Cut out (leaves on cards), else blended where it is see-through.
        if (cutoff is { } cut) { w.WriteString("alphaMode", "MASK"); w.WriteNumber("alphaCutoff", Math.Round(cut, 4)); }
        else if (a < 1) w.WriteString("alphaMode", "BLEND");
        w.WriteBoolean("doubleSided", true);
        var ext = l.Transmission > 0 || Math.Abs(l.Ior - 1.5) > 1e-6 || l.Emissive != null && l.EmissiveStrength > 1;
        if (ext)
        {
            w.WriteStartObject("extensions");
            if (l.Transmission > 0) { w.WriteStartObject("KHR_materials_transmission"); w.WriteNumber("transmissionFactor", Math.Round(l.Transmission, 4)); w.WriteEndObject(); }
            if (Math.Abs(l.Ior - 1.5) > 1e-6) { w.WriteStartObject("KHR_materials_ior"); w.WriteNumber("ior", Math.Round(l.Ior, 4)); w.WriteEndObject(); }
            if (l.Emissive != null && l.EmissiveStrength > 1) { w.WriteStartObject("KHR_materials_emissive_strength"); w.WriteNumber("emissiveStrength", Math.Round(l.EmissiveStrength, 4)); w.WriteEndObject(); }
            w.WriteEndObject();
        }
        if (category != null) { w.WriteStartObject("extras"); w.WriteString("category", category); w.WriteEndObject(); }
        w.WriteEndObject();
    }

    /// <summary>The JSON of a GLB, for tests and tools: checked header and chunks.</summary>
    public static (JsonDocument Json, byte[] Bin) ReadGlb(byte[] glb)
    {
        if (glb.Length < 20 || BinaryPrimitives.ReadUInt32LittleEndian(glb) != 0x46546C67) throw new InvalidDataException("Not a GLB file.");
        if (BinaryPrimitives.ReadUInt32LittleEndian(glb.AsSpan(8)) != glb.Length) throw new InvalidDataException("The GLB's length is wrong.");
        var jsonLength = (int)BinaryPrimitives.ReadUInt32LittleEndian(glb.AsSpan(12));
        if (BinaryPrimitives.ReadUInt32LittleEndian(glb.AsSpan(16)) != 0x4E4F534A || jsonLength % 4 != 0) throw new InvalidDataException("The GLB's JSON chunk is wrong.");
        var doc = JsonDocument.Parse(Encoding.UTF8.GetString(glb, 20, jsonLength));
        var b = 20 + jsonLength;
        if (b >= glb.Length) return (doc, []);
        var binLength = (int)BinaryPrimitives.ReadUInt32LittleEndian(glb.AsSpan(b));
        if (BinaryPrimitives.ReadUInt32LittleEndian(glb.AsSpan(b + 4)) != 0x004E4942 || binLength % 4 != 0) throw new InvalidDataException("The GLB's BIN chunk is wrong.");
        return (doc, glb.AsSpan(b + 8, binLength).ToArray());
    }
}
