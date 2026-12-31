using System.Buffers.Binary;
using System.Text.Json;
using System.Text.Json.Nodes;
using Lapin.Architecture;
using Lapin.Civil;
using Lapin.Host;
using Lapin.Mesh;
using Lapin.Platform;
using Lapin.Protocol;

namespace Lapin.Engine.Tests;

/// <summary>
/// The realistic version in a render link's file (docs/plan-render-bridge.md R5, decision 1090): the interface gives the engine the
/// plants it grew and the textures it draws (<c>mesh.realistic</c>); the GLB carries each planting's plants as nodes of their
/// prototypes' meshes (glTF's own instancing: one geometry per prototype, a COLOR_0 per tint), their few materials (leaves cut out
/// of the atlas, bark) frozen by name as any material, and the materials' drawn textures; a planting changed since it was grown, or
/// a link asking for simple bodies, goes as its body; the host's only.
/// </summary>
public sealed class RenderRealisticTests
{
    sealed record Project(Fixture F, EngineDispatcher D, string Zone, string Tree, string Dir);

    /// <summary>A zone of the default mix and a single tree, a brick wall; the dispatcher a desktop host has.</summary>
    static Project Make()
    {
        var f = new Fixture([new ArchitectureModule(), new CivilModule()]);
        var zone = (string)f.Run("civil.addPlanting", new JsonObject { ["points"] = new JsonArray(new JsonArray(0, 0), new JsonArray(30, 0), new JsonArray(30, 30), new JsonArray(0, 30)), ["density"] = 4, ["seed"] = 7 })!["id"]!;
        var tree = (string)f.Run("civil.addPlanting", new JsonObject { ["x"] = 40, ["y"] = 5, ["seed"] = 3 })!["id"]!;
        var type = f.Type("Brick 30", ("Brick", 0.3, true));
        f.Wall(-5, -5, 5, -5, type);
        var dir = Directory.CreateTempSubdirectory("lapin-render-realistic").FullName;
        return new(f, new EngineDispatcher(f.Session, PackageFiles.Create()), zone, tree, dir);
    }

    static JsonObject Call(EngineDispatcher d, string method, JsonObject p)
    {
        var (reply, _) = d.Handle(new JsonObject { ["id"] = 1, ["method"] = method, ["params"] = p }.ToJsonString());
        return JsonNode.Parse(BinaryFrame.HeaderText(reply))!.AsObject();
    }

    static JsonNode Exec(EngineDispatcher d, string command, JsonObject args)
    {
        var r = Call(d, "doc.execute", new JsonObject { ["command"] = command, ["args"] = args });
        Assert.Null((string?)r["error"]);
        return r["result"]!;
    }

    static string B64(float[] v) { var b = new byte[v.Length * 4]; for (var i = 0; i < v.Length; i++) BinaryPrimitives.WriteSingleLittleEndian(b.AsSpan(i * 4), v[i]); return Convert.ToBase64String(b); }
    static string B64(int[] v) { var b = new byte[v.Length * 4]; for (var i = 0; i < v.Length; i++) BinaryPrimitives.WriteUInt32LittleEndian(b.AsSpan(i * 4), (uint)v[i]); return Convert.ToBase64String(b); }

    /// <summary>A small mesh, as the interface sends one: a tetrahedron <paramref name="h"/> high, its colours <paramref name="shade"/>.</summary>
    static JsonObject Mesh(float h, float shade) => new()
    {
        ["positions"] = B64([0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, h]),
        // A little long, as the view's generator leaves some: the file's are made unit.
        ["normals"] = B64([0, 0, -1.2f, 0, 0, -1, 0, 0, -1, 0, 0, 1.1f]),
        ["uvs"] = B64([0, 0, 0.25f, 0, 0, 0.25f, 0.25f, 0.25f]),
        ["colors"] = B64([shade, shade, shade, shade, shade, shade, 1, 1, 1, 1, 1, 1]),
        ["indices"] = B64([0, 2, 1, 0, 1, 3, 1, 2, 3, 2, 0, 3]),
    };

    static JsonObject Image(int w, int h, byte r, byte g, byte b, byte a = 255)
    {
        var px = new byte[w * h * 4];
        for (var i = 0; i < w * h; i++) { px[i * 4] = r; px[i * 4 + 1] = g; px[i * 4 + 2] = b; px[i * 4 + 3] = (byte)(i % 2 == 0 ? a : 0); }
        return new JsonObject { ["width"] = w, ["height"] = h, ["rgba"] = Convert.ToBase64String(px) };
    }

    /// <summary>
    /// What the interface sends for the plantings asked: the source's reply as it came, each species a prototype of its own (two
    /// tints, alternating), the images and a brick texture. The plants' numbers: prototype, species, x, y, z, turn, scale, tint, seed.
    /// </summary>
    static JsonObject Payload(Project p, params string[] ids)
    {
        var reply = Call(p.D, "doc.query", new JsonObject { ["name"] = "civil.plantInstances", ["args"] = new JsonObject { ["ids"] = new JsonArray([.. ids.Select(i => (JsonNode)i)]) } })["result"]!;
        var plantings = new JsonArray();
        var prototypes = new JsonArray();
        foreach (var item in reply["items"]!.AsArray().OfType<JsonObject>())
        {
            var species = item["species"]!.AsArray();
            var protos = new JsonArray();
            var spec = new JsonArray();
            for (var s = 0; s < species.Count; s++)
            {
                var key = $"broadleaf|{(double)species[s]!["height"]!:0.00}|{s}";
                protos.Add((JsonNode)key);
                prototypes.Add((JsonNode)new JsonObject { ["key"] = key, ["look"] = "foliage", ["wood"] = Mesh(0.5f, 0.8f), ["leaves"] = Mesh(1.5f, 0.6f) });
                spec.Add((JsonNode)new JsonObject { ["name"] = (string?)species[s]!["name"], ["kind"] = (string?)species[s]!["kind"], ["leaf"] = (string?)species[s]!["color"], ["bark"] = "#7a6e62", ["look"] = "foliage" });
            }
            var flat = item["plants"]!.AsArray().Select(n => (double)n!).ToArray();
            var plants = new JsonArray();
            for (int i = 0, k = 0; i + 6 < flat.Length; i += 7, k++)
                foreach (var v in new[] { flat[i], flat[i], flat[i + 1], flat[i + 2], flat[i + 3], 0.25 * k, 1.1, k % 2 == 0 ? 0.9 : 1.0, 1.0, k % 2 == 0 ? 1.05 : 1.0, flat[i + 6] })
                    plants.Add((JsonNode)v);
            plantings.Add((JsonNode)new JsonObject
            {
                ["id"] = (string?)item["id"], ["source"] = "civil.plantInstances", ["reply"] = item.DeepClone(), ["keep"] = new JsonArray(),
                ["species"] = spec, ["prototypes"] = protos, ["plants"] = plants,
            });
        }
        var brick = Materials.Find(p.F.Model, "Brick")!;
        return new JsonObject
        {
            ["images"] = new JsonObject { ["foliage"] = Image(4, 4, 200, 230, 180, 255), ["bark"] = Image(2, 2, 170, 160, 148) },
            ["prototypes"] = prototypes, ["plantings"] = plantings,
            ["materials"] = new JsonArray(new JsonObject { ["id"] = brick.Id, ["kind"] = "brick", ["color"] = brick.Str("color"), ["size"] = new JsonArray(0.52, 0.52), ["image"] = Image(4, 4, 180, 90, 60) }),
        };
    }

    static JsonObject Realistic(EngineDispatcher d, JsonObject payload)
    {
        var r = Call(d, "mesh.realistic", payload);
        Assert.Null((string?)r["error"]);
        return r["result"]!.AsObject();
    }

    static JsonObject Link(EngineDispatcher d, string path, string? plants = null)
    {
        var args = new JsonObject { ["target"] = "twinmotion", ["path"] = path };
        if (plants != null) args["plants"] = plants;
        return Exec(d, "render.link", args).AsObject();
    }

    static JsonElement Root(string path) => GltfWriter.ReadGlb(File.ReadAllBytes(path)).Json.RootElement;

    static List<JsonElement> Arr(JsonElement root, string name) => root.TryGetProperty(name, out var a) ? [.. a.EnumerateArray()] : [];

    static int Count(JsonElement root, int accessor) => Arr(root, "accessors")[accessor].GetProperty("count").GetInt32();

    /// <summary>The plant nodes under a planting's node (named "… [GlobalId]").</summary>
    static List<JsonElement> PlantsUnder(JsonElement root, string globalId)
    {
        var nodes = Arr(root, "nodes");
        var planting = nodes.Single(n => n.GetProperty("name").GetString()!.EndsWith($"[{globalId}]", StringComparison.Ordinal));
        return planting.TryGetProperty("children", out var c) ? [.. c.EnumerateArray().Select(i => nodes[i.GetInt32()]).Where(n => n.TryGetProperty("extras", out var x) && x.TryGetProperty("kind", out var k) && k.GetString() == "plant")] : [];
    }

    [Fact]
    public void The_file_carries_each_plant_as_a_node_of_its_prototype_with_few_materials_and_the_drawn_textures()
    {
        var p = Make();
        var held = Realistic(p.D, Payload(p, p.Zone, p.Tree));
        Assert.Equal(2, (int)held["plantings"]!);
        var path = Path.Combine(p.Dir, "site.glb");
        var made = Link(p.D, path);
        Assert.Equal("realistic", (string?)made["link"]!["plants"]);
        var root = Root(path);

        // Every plant of the zone a node under the zone's node, named by its species and its number, with its own place and turn.
        var reply = Call(p.D, "doc.query", new JsonObject { ["name"] = "civil.plantInstances", ["args"] = new JsonObject { ["ids"] = new JsonArray(p.Zone) } })["result"]!["items"]![0]!;
        var zonePlants = PlantsUnder(root, p.Zone);
        Assert.Equal(reply["plants"]!.AsArray().Count / 7, zonePlants.Count);
        Assert.All(zonePlants, n => Assert.True(n.TryGetProperty("mesh", out _) && n.TryGetProperty("translation", out _) && n.TryGetProperty("scale", out _)));
        Assert.Matches(@" 1$", zonePlants[0].GetProperty("name").GetString()!);
        Assert.Single(PlantsUnder(root, p.Tree));
        // The planting's own body is not drawn (no part kept): its node holds the plants only.
        var nodes = Arr(root, "nodes");
        Assert.False(nodes.Single(n => n.GetProperty("name").GetString()!.EndsWith($"[{p.Zone}]", StringComparison.Ordinal)).TryGetProperty("mesh", out _));

        // Instancing: the plants of one prototype and tint share one mesh; the meshes of one prototype share its positions and triangles.
        var meshes = Arr(root, "meshes");
        var used = zonePlants.Select(n => n.GetProperty("mesh").GetInt32()).Distinct().ToList();
        Assert.True(used.Count < zonePlants.Count);
        var leaves = used.Select(m => meshes[m].GetProperty("primitives").EnumerateArray().Last()).ToList();
        Assert.Equal(leaves.Count, leaves.Select(x => x.GetProperty("attributes").GetProperty("COLOR_0").GetInt32()).Distinct().Count());
        Assert.True(leaves.Select(x => x.GetProperty("attributes").GetProperty("POSITION").GetInt32()).Distinct().Count() < leaves.Count);
        // Each primitive whole: its attributes as long as its positions, COLOR_0 normalised bytes, four a vertex.
        var accessors = Arr(root, "accessors");
        foreach (var prim in used.SelectMany(m => meshes[m].GetProperty("primitives").EnumerateArray()))
        {
            var a = prim.GetProperty("attributes");
            var n = Count(root, a.GetProperty("POSITION").GetInt32());
            foreach (var k in new[] { "NORMAL", "TEXCOORD_0", "COLOR_0" }) Assert.Equal(n, Count(root, a.GetProperty(k).GetInt32()));
            var colour = accessors[a.GetProperty("COLOR_0").GetInt32()];
            Assert.Equal(5121, colour.GetProperty("componentType").GetInt32());
            Assert.True(colour.GetProperty("normalized").GetBoolean());
            Assert.Equal("VEC4", colour.GetProperty("type").GetString());
        }

        // The normals of unit length, as glTF asks.
        var bin = GltfWriter.ReadGlb(File.ReadAllBytes(path)).Bin;
        var normal = accessors[meshes[used[0]].GetProperty("primitives")[0].GetProperty("attributes").GetProperty("NORMAL").GetInt32()];
        var view = Arr(root, "bufferViews")[normal.GetProperty("bufferView").GetInt32()];
        var at = view.GetProperty("byteOffset").GetInt32();
        for (var i = 0; i < normal.GetProperty("count").GetInt32(); i++)
        {
            var (x, y, z) = (BinaryPrimitives.ReadSingleLittleEndian(bin.AsSpan(at + i * 12)), BinaryPrimitives.ReadSingleLittleEndian(bin.AsSpan(at + i * 12 + 4)), BinaryPrimitives.ReadSingleLittleEndian(bin.AsSpan(at + i * 12 + 8)));
            Assert.Equal(1, Math.Sqrt(x * x + y * y + z * z), 5);
        }

        // The materials: the leaves cut out of the one atlas, the bark, and the brick wearing its drawn texture.
        var materials = Arr(root, "materials");
        var leaf = materials.Where(m => m.GetProperty("name").GetString()!.StartsWith("Leaves (", StringComparison.Ordinal)).ToList();
        Assert.NotEmpty(leaf);
        Assert.All(leaf, m =>
        {
            Assert.Equal("MASK", m.GetProperty("alphaMode").GetString());
            Assert.Equal(0.45, m.GetProperty("alphaCutoff").GetDouble(), 4);
        });
        Assert.Single(leaf.Select(m => m.GetProperty("pbrMetallicRoughness").GetProperty("baseColorTexture").GetProperty("index").GetInt32()).Distinct());
        Assert.Single(materials, m => m.GetProperty("name").GetString() == "Bark (broadleaf)" || m.GetProperty("name").GetString()!.StartsWith("Bark (", StringComparison.Ordinal));
        var brick = materials.Single(m => m.GetProperty("name").GetString() == "Brick");
        Assert.True(brick.GetProperty("pbrMetallicRoughness").TryGetProperty("baseColorTexture", out _));
        // Three images: the atlas, the bark, the brick; each a PNG.
        var images = Arr(root, "images");
        Assert.Equal(3, images.Count);
        Assert.All(images, i => Assert.Equal("image/png", i.GetProperty("mimeType").GetString()));
        // No extension needed for any of it: glTF's core.
        Assert.False(root.TryGetProperty("extensionsRequired", out _));
    }

    [Fact]
    public void Two_writes_keep_the_plants_and_their_materials_named_and_a_simple_link_writes_the_bodies()
    {
        var p = Make();
        Realistic(p.D, Payload(p, p.Zone, p.Tree));
        var path = Path.Combine(p.Dir, "site.glb");
        var id = (string)Link(p.D, path)["link"]!["id"]!;
        var first = Root(path);
        var names = Arr(first, "materials").Select(m => m.GetProperty("name").GetString()).ToList();
        var plantNames = PlantsUnder(first, p.Zone).Select(n => n.GetProperty("name").GetString()).ToList();
        Exec(p.D, "render.write", new JsonObject { ["id"] = id });
        var second = Root(path);
        Assert.Equal(names, Arr(second, "materials").Select(m => m.GetProperty("name").GetString()).ToList());
        Assert.Equal(plantNames, PlantsUnder(second, p.Zone).Select(n => n.GetProperty("name").GetString()).ToList());

        // "Simple bodies": the plantings as their meshes again, no plant node, no leaves material.
        Exec(p.D, "render.update", new JsonObject { ["id"] = id, ["plants"] = "simple" });
        Exec(p.D, "render.write", new JsonObject { ["id"] = id });
        var simple = Root(path);
        Assert.Empty(PlantsUnder(simple, p.Zone));
        Assert.True(Arr(simple, "nodes").Single(n => n.GetProperty("name").GetString()!.EndsWith($"[{p.Zone}]", StringComparison.Ordinal)).TryGetProperty("mesh", out _));
        Assert.DoesNotContain(Arr(simple, "materials"), m => m.GetProperty("name").GetString()!.StartsWith("Leaves (", StringComparison.Ordinal));
        Assert.Equal("simple", (string?)Exec(p.D, "render.update", new JsonObject { ["id"] = id })["plants"]);
        Assert.NotNull(Call(p.D, "doc.execute", new JsonObject { ["command"] = "render.update", ["args"] = new JsonObject { ["id"] = id, ["plants"] = "leafy" } })["error"]);
    }

    /// <summary>
    /// A live viewer's partial export (docs/plan-godot-live.md L5): <c>project.exportMesh</c> with <c>realistic</c> brings the plants the
    /// interface grew, as the link's file has them; without it, or with plants "simple", the planting's body.
    /// </summary>
    [Fact]
    public void A_partial_export_asked_realistic_brings_the_plants_the_interface_grew()
    {
        var p = Make();
        Realistic(p.D, Payload(p, p.Zone, p.Tree));
        JsonElement Export(JsonObject extra)
        {
            var path = Path.Combine(p.Dir, $"part-{Guid.NewGuid():N}.glb");
            var args = new JsonObject { ["format"] = "glb", ["ids"] = new JsonArray(p.Tree), ["path"] = path };
            foreach (var (k, v) in extra) args[k] = v?.DeepClone();
            Assert.Null((string?)Call(p.D, "project.exportMesh", args)["error"]);
            return Root(path);
        }
        // An export's nodes carry their GlobalId in their extras (a link's file names them "… [GlobalId]" as well).
        int Plants(JsonElement root)
        {
            var nodes = Arr(root, "nodes");
            var tree = nodes.Single(n => n.TryGetProperty("extras", out var x) && x.TryGetProperty("globalId", out var g) && g.GetString() == p.Tree);
            return tree.TryGetProperty("children", out var c) ? c.EnumerateArray().Count(i => nodes[i.GetInt32()].TryGetProperty("extras", out var x) && x.TryGetProperty("kind", out var k) && k.GetString() == "plant") : 0;
        }
        Assert.Equal(1, Plants(Export(new JsonObject { ["realistic"] = true })));
        Assert.Equal(0, Plants(Export(new JsonObject())));
        Assert.Equal(0, Plants(Export(new JsonObject { ["realistic"] = true, ["plants"] = "simple" })));
    }

    /// <summary>
    /// USD carries the realistic plants too (for Cycles through Hydra, Lapin Render's final render): the prototypes once (in an over, not drawn),
    /// each plant an Xform referring to its prototype (place, turn, scale), its leaves cut out of the atlas by the
    /// image's alpha and tinted in a picture of their own, packed in the USDZ.
    /// </summary>
    [Fact]
    public void A_usd_export_carries_the_plants_as_instances_of_their_prototypes()
    {
        var p = Make();
        Realistic(p.D, Payload(p, p.Zone, p.Tree));
        var path = Path.Combine(p.Dir, "site.usdz");
        Assert.Null((string?)Call(p.D, "project.exportMesh", new JsonObject { ["format"] = "usdz", ["path"] = path, ["realistic"] = true })["error"]);
        var zip = File.ReadAllBytes(path);
        var text = System.Text.Encoding.UTF8.GetString(zip);
        var reply = Call(p.D, "doc.query", new JsonObject { ["name"] = "civil.plantInstances", ["args"] = new JsonObject { ["ids"] = new JsonArray(p.Zone, p.Tree) } })["result"]!["items"]!.AsArray();
        var plantCount = reply.Sum(item => item!["plants"]!.AsArray().Count / 7);
        Assert.Contains("over \"_PlantPrototypes\"", text);
        // Every plant an instance of its prototype, placed, turned and scaled.
        Assert.Equal(plantCount, System.Text.RegularExpressions.Regex.Matches(text, @"def Xform ""[^""]*"" \(\s*prepend references = </[^>]*/_PlantPrototypes/V_").Count);
        Assert.Contains("float xformOp:rotateZ", text);
        Assert.Contains("float3 xformOp:scale", text);
        // The leaves' tinted pictures packed.
        Assert.Contains("_tint1.png", text);
        // The leaves cut out by the atlas's alpha, in a tinted material of their own.
        Assert.Contains("float inputs:opacityThreshold = 0.45", text);
        Assert.Contains("float inputs:opacity.connect", text);
        // Their bodies are not drawn: the plantings' own meshes are gone (no part kept).
        Assert.DoesNotContain("carries the plantings as their simple bodies", (string?)Call(p.D, "project.exportMesh", new JsonObject { ["format"] = "usda", ["path"] = Path.Combine(p.Dir, "site.usda"), ["realistic"] = true })["result"]?["notes"]?.ToJsonString() ?? "");
    }

    [Fact]
    public void A_planting_changed_since_its_plants_were_grown_goes_as_its_body_and_says_so()
    {
        var p = Make();
        Realistic(p.D, Payload(p, p.Zone, p.Tree));
        // The tree moved after the interface grew it: its plants would stand where it no longer is.
        p.F.Run("civil.updatePlanting", new JsonObject { ["id"] = p.Tree, ["x"] = 45, ["y"] = 5 });
        var path = Path.Combine(p.Dir, "site.glb");
        var made = Link(p.D, path);
        var root = Root(path);
        Assert.Empty(PlantsUnder(root, p.Tree));
        Assert.True(Arr(root, "nodes").Single(n => n.GetProperty("name").GetString()!.EndsWith($"[{p.Tree}]", StringComparison.Ordinal)).TryGetProperty("mesh", out _));
        Assert.NotEmpty(PlantsUnder(root, p.Zone));
        Assert.Contains(made["write"]!["notes"]!.AsArray(), n => ((string?)n)!.StartsWith("1 planting went as its simple body", StringComparison.Ordinal));

        // Grown again for its new place: its plants come back at the next write.
        Realistic(p.D, Payload(p, p.Tree));
        Exec(p.D, "render.write", new JsonObject { ["id"] = (string)made["link"]!["id"]! });
        Assert.Single(PlantsUnder(Root(path), p.Tree));
    }

    [Fact]
    public void A_material_recoloured_since_its_texture_was_drawn_goes_plain_and_another_project_lets_the_look_go()
    {
        var p = Make();
        Realistic(p.D, Payload(p, p.Zone));
        var brick = Materials.Find(p.F.Model, "Brick")!.Id;
        p.F.Run("material.update", new JsonObject { ["id"] = brick, ["color"] = "#336699" });
        var path = Path.Combine(p.Dir, "site.glb");
        Link(p.D, path);
        var material = Arr(Root(path), "materials").Single(m => m.GetProperty("name").GetString() == "Brick");
        Assert.False(material.GetProperty("pbrMetallicRoughness").TryGetProperty("baseColorTexture", out _));

        // Another project opened: the epoch moves on and nothing is held.
        var writer = (RenderLinkWriter)p.D.RenderLinks!;
        var epoch = writer.Look.Epoch;
        writer.Reset();
        Assert.Equal(epoch + 1, writer.Look.Epoch);
        Assert.False(writer.Look.Holds(p.Zone));
        Assert.Equal(0, (int)Realistic(p.D, new JsonObject())["plantings"]!);
    }

    [Fact]
    public void A_guest_cannot_give_the_look_and_a_malformed_one_is_refused()
    {
        Assert.Equal("Only the host can do that.", EngineDispatcher.AllowedRemote("mesh.realistic", [], "editor"));
        var p = Make();
        var bad = Call(p.D, "mesh.realistic", new JsonObject { ["plantings"] = new JsonArray(new JsonObject { ["id"] = p.Zone, ["source"] = "civil.plantInstances", ["plants"] = new JsonArray(1, 2, 3) }) });
        Assert.Contains("11 numbers", (string?)bad["error"]);
        var mesh = Mesh(1, 1);
        mesh["indices"] = B64([0, 1, 9]);
        Assert.Contains("not whole", (string?)Call(p.D, "mesh.realistic", new JsonObject { ["prototypes"] = new JsonArray(new JsonObject { ["key"] = "x", ["leaves"] = mesh }) })["error"]);
    }

    /// <summary>
    /// The tree's prototype as a plant provider's (docs/plan-plant-providers.md S6, decision 3477): its own pictures for its leaves and
    /// its bark (albedo, normal, ORM), its leaves cut at its own value, in its own colours (no tint).
    /// </summary>
    static JsonObject WithOwnTree(Project p, JsonObject payload)
    {
        var tree = payload["plantings"]!.AsArray().OfType<JsonObject>().Single(x => (string?)x["id"] == p.Tree);
        var key = "pp|ro.example.trees|Lime|0|mobile";
        tree["prototypes"] = new JsonArray(key);
        var plants = tree["plants"]!.AsArray();
        // Prototype 0; a tint the own colours must ignore.
        plants[7] = 0.5; plants[8] = 0.7; plants[9] = 0.9;
        payload["prototypes"]!.AsArray().Add((JsonNode)new JsonObject
        {
            ["key"] = key, ["look"] = "own", ["ownColour"] = true, ["wood"] = Tangented(Mesh(0.5f, 0.8f)), ["leaves"] = Tangented(Mesh(1.5f, 0.6f)),
            ["skins"] = new JsonObject
            {
                ["leaves"] = new JsonObject { ["albedo"] = Image(8, 8, 90, 140, 60), ["normal"] = Image(8, 8, 128, 128, 255), ["orm"] = Image(8, 8, 255, 230, 0), ["cutoff"] = 0.43 },
                ["wood"] = new JsonObject { ["albedo"] = Image(4, 4, 120, 100, 80), ["normal"] = Image(4, 4, 128, 128, 255), ["orm"] = Image(4, 4, 255, 240, 0) },
            },
        });
        return payload;
    }

    /// <summary>A mesh with its tangents (along x, a left-handed basis for the last two), as a provider's prototype sends them for its normal map.</summary>
    static JsonObject Tangented(JsonObject mesh) { mesh["tangents"] = B64([1, 0, 0, 1, 1, 0, 0, 1, 2, 0, 0, -1, 1, 0, 0, -0.5f]); return mesh; }

    [Fact]
    public void A_plant_providers_prototype_goes_with_its_own_pictures_as_materials_of_its_own_instanced_by_nodes()
    {
        var p = Make();
        Realistic(p.D, WithOwnTree(p, Payload(p, p.Zone, p.Tree)));
        var path = Path.Combine(p.Dir, "site.glb");
        Link(p.D, path);
        var root = Root(path);
        var tree = Assert.Single(PlantsUnder(root, p.Tree));
        var mesh = Arr(root, "meshes")[tree.GetProperty("mesh").GetInt32()];
        var prims = mesh.GetProperty("primitives").EnumerateArray().ToList();
        Assert.Equal(2, prims.Count);
        var materials = Arr(root, "materials");
        var bark = materials[prims[0].GetProperty("material").GetInt32()];
        var leaves = materials[prims[1].GetProperty("material").GetInt32()];
        // Named by its species and its number among the species' own prototypes, apart from the species' shared ones.
        Assert.Equal("Leaves (Lime (Tilia), 1)", leaves.GetProperty("name").GetString());
        Assert.Equal("Bark (Lime (Tilia), 1)", bark.GetProperty("name").GetString());
        // Its pictures, glTF's own way: the albedo as the base colour (white factor: the picture is the colour), the normal map, the ORM
        // picture as both the metallic-roughness texture (green, blue) and the occlusion texture (red); never metal; cut at its own value.
        foreach (var m in new[] { leaves, bark })
        {
            var pbr = m.GetProperty("pbrMetallicRoughness");
            Assert.Equal([1.0, 1.0, 1.0, 1.0], pbr.GetProperty("baseColorFactor").EnumerateArray().Select(v => v.GetDouble()).ToArray());
            Assert.Equal(0, pbr.GetProperty("metallicFactor").GetDouble());
            Assert.True(m.TryGetProperty("normalTexture", out _));
            Assert.Equal(pbr.GetProperty("metallicRoughnessTexture").GetProperty("index").GetInt32(), m.GetProperty("occlusionTexture").GetProperty("index").GetInt32());
        }
        Assert.Equal("MASK", leaves.GetProperty("alphaMode").GetString());
        Assert.Equal(0.43, leaves.GetProperty("alphaCutoff").GetDouble(), 4);
        Assert.False(bark.TryGetProperty("alphaMode", out _));
        // Six images of its own beside the atlas, the bark and the brick; each a PNG.
        var images = Arr(root, "images");
        Assert.Equal(9, images.Count);
        Assert.All(images, i => Assert.Equal("image/png", i.GetProperty("mimeType").GetString()));
        // Its own colours: the plant's tint is not applied (the leaves' first vertex 0.6 of white, as sent).
        var (_, bin) = GltfWriter.ReadGlb(File.ReadAllBytes(path));
        var colour = Arr(root, "accessors")[prims[1].GetProperty("attributes").GetProperty("COLOR_0").GetInt32()];
        var view = Arr(root, "bufferViews")[colour.GetProperty("bufferView").GetInt32()];
        var at = view.GetProperty("byteOffset").GetInt32();
        Assert.Equal([153, 153, 153, 255], bin[at..(at + 4)].Select(b => (int)b).ToArray());
        // Its tangents for its normal map (a reader need not make its own): unit, the handedness ±1; Lapin's own plants have none.
        var tangent = Arr(root, "accessors")[prims[1].GetProperty("attributes").GetProperty("TANGENT").GetInt32()];
        Assert.Equal("VEC4", tangent.GetProperty("type").GetString());
        Assert.Equal(Count(root, prims[1].GetProperty("attributes").GetProperty("POSITION").GetInt32()), tangent.GetProperty("count").GetInt32());
        var tv = Arr(root, "bufferViews")[tangent.GetProperty("bufferView").GetInt32()].GetProperty("byteOffset").GetInt32();
        var ws = Enumerable.Range(0, 4).Select(i => BinaryPrimitives.ReadSingleLittleEndian(bin.AsSpan(tv + i * 16 + 12))).ToArray();
        Assert.Equal([1f, 1f, -1f, -1f], ws);
        Assert.Equal(1, BinaryPrimitives.ReadSingleLittleEndian(bin.AsSpan(tv + 32)), 5);
        var zoneMesh = Arr(root, "meshes")[PlantsUnder(root, p.Zone)[0].GetProperty("mesh").GetInt32()];
        Assert.All(zoneMesh.GetProperty("primitives").EnumerateArray(), x => Assert.False(x.GetProperty("attributes").TryGetProperty("TANGENT", out _)));
        // glTF's core instancing: the zone's plants still nodes of their meshes, nothing of EXT_mesh_gpu_instancing.
        Assert.False(root.TryGetProperty("extensionsUsed", out var used) && used.EnumerateArray().Any(x => x.GetString() == "EXT_mesh_gpu_instancing"));
        Assert.True(PlantsUnder(root, p.Zone).Count > 1);
    }

    [Fact]
    public void An_own_prototype_without_its_pictures_or_with_wrong_ones_is_refused_or_goes_plain()
    {
        var p = Make();
        var payload = WithOwnTree(p, Payload(p, p.Zone, p.Tree));
        var proto = payload["prototypes"]!.AsArray().OfType<JsonObject>().Single(x => (string?)x["look"] == "own");
        proto["skins"]!["leaves"]!["albedo"] = new JsonObject { ["width"] = 4, ["height"] = 4, ["rgba"] = Convert.ToBase64String(new byte[10]) };
        Assert.Contains("do not match", (string?)Call(p.D, "mesh.realistic", payload)["error"]);
        // No skins at all: its materials are its own still, plain white (a provider whose pictures could not be read).
        var q = Make();
        var bare = WithOwnTree(q, Payload(q, q.Zone, q.Tree));
        bare["prototypes"]!.AsArray().OfType<JsonObject>().Single(x => (string?)x["look"] == "own").Remove("skins");
        Realistic(q.D, bare);
        var path = Path.Combine(q.Dir, "bare.glb");
        Link(q.D, path);
        var root = Root(path);
        var tree = Assert.Single(PlantsUnder(root, q.Tree));
        var leaves = Arr(root, "materials")[Arr(root, "meshes")[tree.GetProperty("mesh").GetInt32()].GetProperty("primitives").EnumerateArray().Last().GetProperty("material").GetInt32()];
        Assert.Equal("Leaves (Lime (Tilia), 1)", leaves.GetProperty("name").GetString());
        Assert.False(leaves.GetProperty("pbrMetallicRoughness").TryGetProperty("baseColorTexture", out _));
    }

    [Fact]
    public void The_png_is_a_valid_rgba_image()
    {
        var png = MeshPng.Rgba(3, 2, [.. Enumerable.Range(0, 24).Select(i => (byte)(i * 10))]);
        Assert.Equal([0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A], png[..8]);
        Assert.Equal("IHDR", System.Text.Encoding.ASCII.GetString(png, 12, 4));
        Assert.Equal(3u, BinaryPrimitives.ReadUInt32BigEndian(png.AsSpan(16)));
        Assert.Equal(2u, BinaryPrimitives.ReadUInt32BigEndian(png.AsSpan(20)));
        Assert.Equal(6, png[25]);
        // The same pixels, the same bytes (a render link compares its file's hash).
        Assert.Equal(png, MeshPng.Rgba(3, 2, [.. Enumerable.Range(0, 24).Select(i => (byte)(i * 10))]));
    }
}
