using System.IO.Compression;
using System.Text;
using System.Text.Json.Nodes;
using Lapin.Architecture;
using Lapin.Host;
using Lapin.Mesh;
using Lapin.Platform;
using Lapin.Protocol;

namespace Lapin.Engine.Tests;

/// <summary>
/// The hook by which a module adds a 3D export format (docs/plan-render-bridge.md R4, decision 1009): a format registered from
/// a module's Register is written by project.exportMesh with its own writer, which gets the scene with the lights and cameras
/// it honours; Lapin's own ids and one registered already are refused; an unknown format says to install the extension;
/// mesh.formats lists Lapin's own in order, then the registered. The formats are services of the product's catalog, so each
/// fixture has its own and nothing leaks between tests.
/// </summary>
public sealed class MeshExportHooksTests
{
    /// <summary>A module adding one format, as an extension's would from its Register.</summary>
    sealed class FormatModule(string id, Func<MeshFormat> format) : ILapinModule
    {
        public string Id => id;
        public string Name => id;
        public void Register(IModuleRegistry registry) => MeshExportHooks.Register(registry, format());
    }

    /// <summary>What the fake writer saw, the last time it ran.</summary>
    sealed class Seen { public MeshScene? Scene; public MeshExportOptions? Options; }

    static MeshFormat Fake(Seen seen, MeshOptions honours = MeshOptions.Lights | MeshOptions.Cameras, string id = "fakefbx") =>
        new(id, "Fake FBX (test)", ["fbx"], (scene, o) =>
        {
            seen.Scene = scene;
            seen.Options = o;
            return MeshWriteOutput.Of(Encoding.ASCII.GetBytes($"FAKE {scene.ElementCount}"), "Written by the fake.");
        }, binary: true, honours: honours);

    /// <summary>Two walls, one lit, and a saved 3D view; the product with architecture and the module adding <paramref name="format"/>.</summary>
    static Fixture Make(Func<MeshFormat> format)
    {
        var f = new Fixture(new ArchitectureModule(), new FormatModule("fakefbx-module", format));
        var lit = f.Wall(0, 0, 4, 0);
        f.Wall(0, 4, 4, 4);
        f.Run("light.set", new JsonObject { ["ids"] = new JsonArray(lit), ["kind"] = "point", ["lumens"] = 1000 });
        f.Run("view.create", new JsonObject { ["kind"] = "3d", ["name"] = "Street", ["camera"] = new JsonObject { ["azimuth"] = 0.7, ["pitch"] = -0.4, ["distance"] = 25, ["target"] = new JsonArray(2, 1, 1.5) } });
        return f;
    }

    static JsonObject Reply(EngineDispatcher d, string method, JsonObject p)
    {
        var (reply, _) = d.Handle(new JsonObject { ["id"] = 1, ["method"] = method, ["params"] = p }.ToJsonString());
        return JsonNode.Parse(BinaryFrame.HeaderText(reply))!.AsObject();
    }

    [Fact]
    public void Project_exportMesh_writes_a_registered_format_with_its_writer_bytes_and_notes()
    {
        var seen = new Seen();
        var f = Make(() => Fake(seen));
        var (bytes, result) = MeshExport.Write(f.Session, MeshExportOptions.From(new JsonObject { ["format"] = "fakefbx" }, f.Session.Catalog));
        Assert.Equal("FAKE 2", Encoding.ASCII.GetString(bytes));
        Assert.Equal("fakefbx", result.Format);
        Assert.Equal("fbx", result.Extension);
        Assert.Equal(2, result.Elements);
        Assert.Contains("Written by the fake.", result.Notes);

        // Through the protocol: the file named by the format's extension, the notes in the reply.
        var d = new EngineDispatcher(f.Session, PackageFiles.Create());
        var r = Reply(d, "project.exportMesh", new JsonObject { ["format"] = "fakefbx" });
        Assert.Null((string?)r["error"]);
        Assert.Equal("project.fbx", (string?)r["result"]!["name"]);
        Assert.Contains(r["result"]!["notes"]!.AsArray(), n => (string?)n == "Written by the fake.");
    }

    [Fact]
    public void The_writer_gets_the_lights_and_cameras_it_honours_and_the_options_asked()
    {
        var seen = new Seen();
        var f = Make(() => Fake(seen));
        MeshExport.Write(f.Session, MeshExportOptions.From(new JsonObject { ["format"] = "fakefbx", ["edges"] = true }, f.Session.Catalog));
        Assert.Single(seen.Scene!.Lights);
        Assert.Single(seen.Scene.Cameras);
        Assert.True(seen.Options!.Lights);
        Assert.True(seen.Options.Cameras);
        // Edges it does not honour: off for it, and the user told.
        Assert.False(seen.Options.Edges);
        Assert.True(seen.Options.Registered);

        MeshExport.Write(f.Session, MeshExportOptions.From(new JsonObject { ["format"] = "fakefbx", ["lights"] = false, ["cameras"] = false }, f.Session.Catalog));
        Assert.Empty(seen.Scene.Lights);
        Assert.Empty(seen.Scene.Cameras);

        var none = new Seen();
        var g = Make(() => Fake(none, MeshOptions.None));
        var (_, result) = MeshExport.Write(g.Session, MeshExportOptions.From(new JsonObject { ["format"] = "fakefbx", ["edges"] = true }, g.Session.Catalog));
        Assert.Empty(none.Scene!.Lights);
        Assert.Empty(none.Scene.Cameras);
        Assert.Contains("Fake FBX (test) does not carry edges: left out.", result.Notes);
    }

    [Fact]
    public void A_writer_giving_several_files_is_zipped_when_its_format_is_a_zip()
    {
        var f = Make(() => new MeshFormat("twofiles", "Two files", ["zip"], (_, _) => MeshWriteOutput.Zip([new("a.txt", [1, 2]), new("b/c.bin", [3])])));
        var (bytes, result) = MeshExport.Write(f.Session, MeshExportOptions.From(new JsonObject { ["format"] = "twofiles" }, f.Session.Catalog));
        using var zip = new ZipArchive(new MemoryStream(bytes));
        Assert.Equal(["a.txt", "b/c.bin"], zip.Entries.Select(e => e.FullName).ToArray());
        Assert.Equal("zip", result.Extension);

        var g = Make(() => new MeshFormat("badfiles", "Bad files", ["xyz"], (_, _) => MeshWriteOutput.Zip([new("a.txt", [1])])));
        var e = Assert.Throws<CommandException>(() => MeshExport.Write(g.Session, MeshExportOptions.From(new JsonObject { ["format"] = "badfiles" }, g.Session.Catalog)));
        Assert.Contains("not .zip", e.Message);
    }

    [Fact]
    public void A_built_in_id_or_one_registered_already_is_refused()
    {
        foreach (var id in new[] { "glb", "gltf", "usdz", "usda", "dae", "obj", "frag", "bos", "ifc", "zip" })
        {
            var e = Assert.Throws<ArgumentException>(() => new MeshFormat(id, "Mine", ["x"], (_, _) => MeshWriteOutput.Of([])));
            Assert.Contains("one of Lapin's own formats", e.Message);
        }
        Assert.Throws<ArgumentException>(() => new MeshFormat("Not an id!", "Mine", ["x"], (_, _) => MeshWriteOutput.Of([])));
        Assert.Throws<ArgumentException>(() => new MeshFormat("mine", "Mine", [], (_, _) => MeshWriteOutput.Of([])));

        // As extensions: one claiming glb fails with the reason; a second fbx fails, the first stays; the engine goes on.
        var failed = new Dictionary<string, string>();
        var seen = new Seen();
        var catalog = ModuleCatalog.Create([new ArchitectureModule()],
            [
                new FormatModule("ext-glb", () => new MeshFormat("glb", "My GLB", ["glb"], (_, _) => MeshWriteOutput.Of([]))),
                new FormatModule("ext-a", () => Fake(seen, id: "fbx")),
                new FormatModule("ext-b", () => Fake(seen, id: "fbx")),
            ],
            (m, e) => failed[m.Id] = e.Message);
        Assert.Contains("one of Lapin's own formats", failed["ext-glb"]);
        Assert.Equal("The 3D format „fbx” is registered already, by „ext-a”; „ext-b” cannot register it too.", failed["ext-b"]);
        Assert.False(failed.ContainsKey("ext-a"));
        var registered = catalog.All<MeshFormat>();
        Assert.Single(registered);
        Assert.Equal("ext-a", catalog.ModuleOf(registered[0]));
        Assert.DoesNotContain("ext-b", catalog.ExtensionModules);

        // Two modules of a product: the product does not load, as with a command registered twice.
        Assert.Throws<InvalidOperationException>(() => ModuleCatalog.Create([new FormatModule("a", () => Fake(seen, id: "fbx")), new FormatModule("b", () => Fake(seen, id: "fbx"))]));
    }

    [Fact]
    public void An_unknown_format_says_to_install_the_extension_that_adds_it()
    {
        var f = new Fixture();
        f.Wall(0, 0, 4, 0);
        var e = Assert.Throws<CommandException>(() => MeshExportOptions.From(new JsonObject { ["format"] = "fbx" }, f.Session.Catalog));
        Assert.Equal("„fbx” is not a 3D format here: install the extension that adds it.", e.Message);
        // Without the product's services only Lapin's own are known.
        var seen = new Seen();
        var g = Make(() => Fake(seen));
        Assert.Throws<CommandException>(() => MeshExportOptions.From(new JsonObject { ["format"] = "fakefbx" }));
        // Asked directly of MeshExport, a format this product lacks says the same.
        var x = Assert.Throws<CommandException>(() => MeshExport.Write(f.Session, new MeshExportOptions("fbx")));
        Assert.Equal("„fbx” is not a 3D format here: install the extension that adds it.", x.Message);

        var d = new EngineDispatcher(f.Session, PackageFiles.Create());
        var r = Reply(d, "project.exportMesh", new JsonObject { ["format"] = "fbx" });
        Assert.Equal("„fbx” is not a 3D format here: install the extension that adds it.", (string?)r["error"]);
    }

    [Fact]
    public void Mesh_formats_lists_lapins_own_in_order_then_the_registered_one()
    {
        var seen = new Seen();
        var f = Make(() => Fake(seen));
        var d = new EngineDispatcher(f.Session, PackageFiles.Create());
        var r = Reply(d, "mesh.formats", []);
        Assert.Null(r["error"]);
        var list = r["result"]!.AsArray().Select(x => x!.AsObject()).ToList();
        Assert.Equal(["glb", "gltf", "usdz", "usda", "dae", "obj", "stl", "3mf", "frag", "bos", "fakefbx"], list.Select(x => (string)x["id"]!).ToArray());
        Assert.All(list.Take(10), x => Assert.True((bool)x["builtIn"]!));
        Assert.Equal(["lights", "cameras", "sun", "edges", "textures", "pointClouds"], list[0]["options"]!.AsArray().Select(x => (string)x!).ToArray());
        Assert.Equal(["zip"], list[5]["extensions"]!.AsArray().Select(x => (string)x!).ToArray());
        var fake = list[10];
        Assert.False((bool)fake["builtIn"]!);
        Assert.Equal("Fake FBX (test)", (string?)fake["name"]);
        Assert.Equal("fakefbx-module", (string?)fake["from"]);
        Assert.Equal(["fbx"], fake["extensions"]!.AsArray().Select(x => (string)x!).ToArray());
        Assert.Equal(["lights", "cameras"], fake["options"]!.AsArray().Select(x => (string)x!).ToArray());
        Assert.True((bool)fake["binary"]!);

        // Another product, another catalog: nothing of the first's format.
        var plain = new EngineDispatcher(new Fixture().Session, PackageFiles.Create());
        Assert.Equal(10, Reply(plain, "mesh.formats", [])["result"]!.AsArray().Count);
        // Read-only and nothing of the host's: every guest let in may list them, as session.info.
        foreach (var role in new[] { "viewer", "editor", EngineDispatcher.ReaderRole }) Assert.Null(EngineDispatcher.AllowedRemote("mesh.formats", [], role));
    }
}
