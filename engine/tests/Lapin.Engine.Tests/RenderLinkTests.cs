using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using Lapin.Architecture;
using Lapin.Host;
using Lapin.Ifc;
using Lapin.Mesh;
using Lapin.Platform;
using Lapin.Protocol;

namespace Lapin.Engine.Tests;

/// <summary>
/// Send to renderer (docs/plan-render-bridge.md R2, decision 1009): a render link writes a file Twinmotion or D5 reloads from the
/// same path, at its creation, on request and after each save while live, keeping what makes the renderer keep its own
/// materials (§4): the node names, the material names first written (renamed in the file only on request), the hierarchy
/// (the elements whose parent changed reported, none in flat mode); an unchanged project is not written again; the write is
/// atomic and a failure is the link's state; D5's FBX comes from an extension; the link is one undo step, survives the
/// project's file, and stays out of IFC.
/// </summary>
public sealed class RenderLinkTests
{
    sealed class FormatModule(string id, Func<MeshFormat> format) : ILapinModule
    {
        public string Id => id;
        public string Name => id;
        public void Register(IModuleRegistry registry) => MeshExportHooks.Register(registry, format());
    }

    sealed record Project(Fixture F, EngineDispatcher D, string Ground, string Upper, string Moved, string Kept, string Dir);

    /// <summary>Two brick walls on the ground floor, an empty first floor; the dispatcher a desktop host has.</summary>
    static Project Make(params ILapinModule[] more)
    {
        var f = new Fixture([new ArchitectureModule(), .. more]);
        var ground = f.Storey;
        var upper = (string)f.Run("storey.create", new JsonObject { ["name"] = "First floor" })!["id"]!;
        var type = f.Type("Brick 30", ("Plaster", 0.02, false), ("Brick", 0.28, true));
        var moved = f.Wall(0, 0, 5, 0, type);
        var kept = f.Wall(0, 4, 5, 4, type);
        var dir = Directory.CreateTempSubdirectory("lapin-render-link").FullName;
        return new(f, new EngineDispatcher(f.Session, PackageFiles.Create()), ground, upper, moved, kept, dir);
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

    static string? Error(EngineDispatcher d, string command, JsonObject args) =>
        (string?)Call(d, "doc.execute", new JsonObject { ["command"] = command, ["args"] = args })["error"];

    static JsonObject Link(EngineDispatcher d, string path, string target = "twinmotion", bool flat = false, bool live = true) =>
        Exec(d, "render.link", new JsonObject { ["target"] = target, ["path"] = path, ["flat"] = flat, ["live"] = live }).AsObject();

    static JsonArray Links(EngineDispatcher d) =>
        Call(d, "doc.query", new JsonObject { ["name"] = "render.links", ["args"] = new JsonObject() })["result"]!["links"]!.AsArray();

    /// <summary>The GLB on disk: each node's name with its parent's name (null for the root), and the material names.</summary>
    static (Dictionary<string, string?> Parents, List<string> Materials) Read(string path)
    {
        var (doc, _) = GltfWriter.ReadGlb(File.ReadAllBytes(path));
        var root = doc.RootElement;
        var nodes = root.GetProperty("nodes").EnumerateArray().ToList();
        var parents = new Dictionary<string, string?>();
        for (var i = 0; i < nodes.Count; i++)
        {
            var name = nodes[i].GetProperty("name").GetString()!;
            parents.TryAdd(name, null);
            if (nodes[i].TryGetProperty("children", out var children))
                foreach (var c in children.EnumerateArray()) parents[nodes[c.GetInt32()].GetProperty("name").GetString()!] = name;
        }
        var materials = root.GetProperty("materials").EnumerateArray().Select(m => m.GetProperty("name").GetString()!).ToList();
        return (parents, materials);
    }

    static string NodeOf(Dictionary<string, string?> parents, string globalId) => parents.Keys.Single(n => n.EndsWith($"[{globalId}]", StringComparison.Ordinal));

    [Fact]
    public void Two_writes_keep_the_node_and_material_names_and_name_the_reparented_elements()
    {
        var p = Make();
        var path = Path.Combine(p.Dir, "house.glb");
        var made = Link(p.D, path);
        var id = (string)made["link"]!["id"]!;
        Assert.Equal("written", (string?)made["write"]!["state"]);
        var (first, firstMaterials) = Read(path);
        Assert.Contains("Brick", firstMaterials);
        var movedNode = NodeOf(first, p.Moved);
        var keptNode = NodeOf(first, p.Kept);
        var groundName = first[movedNode];
        Assert.Equal(groundName, first[keptNode]);
        // The hierarchy: the project, the building, a group per storey, the elements.
        var building = first[groundName!];
        var root = first[building!];
        Assert.NotNull(root);
        Assert.Null(first[root!]);

        // Between the writes: a wall moved to the first floor, the brick renamed, a stone wall added.
        p.F.Run("element.moveToStorey", new JsonObject { ["ids"] = new JsonArray(p.Moved), ["storeyId"] = p.Upper, ["keep"] = "world" });
        var brick = Materials.Find(p.F.Model, "Brick")!.Id;
        p.F.Run("material.update", new JsonObject { ["id"] = brick, ["name"] = "Red brick" });
        var stone = p.F.Type("Stone 40", ("Stone", 0.4, true));
        var added = p.F.Wall(0, 8, 5, 8, stone);

        var second = Exec(p.D, "render.write", new JsonObject { ["id"] = id });
        Assert.Equal("written", (string?)second["state"]);
        var (now, nowMaterials) = Read(path);
        // Same names for all that is still there; the renamed material keeps its old name; the new one comes in under its own.
        Assert.Equal(movedNode, NodeOf(now, p.Moved));
        Assert.Equal(keptNode, NodeOf(now, p.Kept));
        Assert.Contains("Brick", nowMaterials);
        Assert.DoesNotContain("Red brick", nowMaterials);
        Assert.Contains("Stone", nowMaterials);
        Assert.Contains("Plaster", nowMaterials);
        Assert.NotNull(NodeOf(now, added));
        // The same hierarchy: the kept wall under the same storey group, the root and building as before; the moved wall elsewhere, and said.
        Assert.Equal(groundName, now[keptNode]);
        Assert.Equal(building, now[groundName!]);
        Assert.Equal(root, now[building!]);
        Assert.NotEqual(groundName, now[movedNode]);
        var reparented = second["reparented"]!.AsArray().Select(x => (string?)x).ToList();
        Assert.Equal([movedNode], reparented);

        // "Rename in renderer too": the warning, then the file takes the Lapin name.
        var renamed = Exec(p.D, "render.renameMaterials", new JsonObject { ["id"] = id });
        Assert.Equal("Red brick", (string?)renamed["renamed"]![0]!["to"]);
        Assert.Equal("Brick", (string?)renamed["renamed"]![0]!["from"]);
        Assert.Contains("new", (string?)renamed["warning"]);
        Exec(p.D, "render.write", new JsonObject { ["id"] = id });
        var (_, renamedMaterials) = Read(path);
        Assert.Contains("Red brick", renamedMaterials);
        Assert.DoesNotContain("Brick", renamedMaterials);
        // Undone: the file's name goes back at the next write.
        Call(p.D, "doc.undo", []);
        Exec(p.D, "render.write", new JsonObject { ["id"] = id });
        Assert.Contains("Brick", Read(path).Materials);
    }

    [Fact]
    public void A_flat_link_writes_the_elements_under_the_building_and_reports_no_storey_move()
    {
        var p = Make();
        var path = Path.Combine(p.Dir, "flat.glb");
        var id = (string)Link(p.D, path, flat: true)["link"]!["id"]!;
        var (first, _) = Read(path);
        var movedNode = NodeOf(first, p.Moved);
        var building = first[movedNode]!;
        Assert.Equal(building, first[NodeOf(first, p.Kept)]);
        Assert.DoesNotContain(first.Keys, n => n == "Ground floor" || n == "First floor");

        p.F.Run("element.moveToStorey", new JsonObject { ["ids"] = new JsonArray(p.Moved), ["storeyId"] = p.Upper, ["keep"] = "world" });
        var second = Exec(p.D, "render.write", new JsonObject { ["id"] = id });
        Assert.Empty(second["reparented"]!.AsArray());
        Assert.Equal(building, Read(path).Parents[movedNode]);
    }

    [Fact]
    public async Task An_unchanged_project_is_not_written_again_and_no_temporary_file_stays()
    {
        var p = Make();
        var path = Path.Combine(p.Dir, "renders", "house.glb");
        var id = (string)Link(p.D, path)["link"]!["id"]!;
        var writer = (RenderLinkWriter)p.D.RenderLinks!;
        var told = new List<JsonObject>();
        writer.Told = o => { lock (told) told.Add(o); };
        Assert.True(File.Exists(path));
        var bytes = File.ReadAllBytes(path);
        var time = File.GetLastWriteTimeUtc(path);

        // Saved with nothing changed since the write: by the model's revision, then by the bytes (a change the file does not carry).
        Call(p.D, "project.save", new JsonObject { ["path"] = Path.Combine(p.Dir, "house.lapin") });
        await writer.Idle();
        p.F.Run("storey.create", new JsonObject { ["name"] = "Roof" });
        Call(p.D, "project.save", new JsonObject());
        await writer.Idle();
        Assert.Equal(bytes, File.ReadAllBytes(path));
        Assert.Equal(time, File.GetLastWriteTimeUtc(path));
        Assert.Equal("unchanged", (string?)Links(p.D).Single()!["state"]!["state"]);
        Assert.Contains(told, o => (string?)o["state"] == "writing" && (string?)o["id"] == id);
        Assert.Equal("unchanged", (string?)told[^1]["state"]);
        // Written whole: nothing but the file in its folder.
        Assert.Equal(["house.glb"], Directory.GetFiles(Path.GetDirectoryName(path)!).Select(Path.GetFileName));

        // "Write now" writes even so.
        Assert.Equal("written", (string?)Exec(p.D, "render.write", new JsonObject { ["id"] = id })["state"]);
    }

    [Fact]
    public async Task A_save_writes_the_live_links_only()
    {
        var p = Make();
        var live = Path.Combine(p.Dir, "live.glb");
        var still = Path.Combine(p.Dir, "still.glb");
        Link(p.D, live);
        Link(p.D, still, target: "other", live: false);
        var (liveBefore, stillBefore) = (File.ReadAllBytes(live), File.ReadAllBytes(still));

        p.F.Run("element.moveToStorey", new JsonObject { ["ids"] = new JsonArray(p.Moved), ["storeyId"] = p.Upper, ["keep"] = "world" });
        Assert.Equal(liveBefore, File.ReadAllBytes(live));
        Call(p.D, "project.save", new JsonObject { ["path"] = Path.Combine(p.Dir, "house.lapin") });
        await ((RenderLinkWriter)p.D.RenderLinks!).Idle();
        Assert.NotEqual(liveBefore, File.ReadAllBytes(live));
        Assert.Equal(stillBefore, File.ReadAllBytes(still));
        var states = Links(p.D).ToDictionary(l => (string)l!["path"]!, l => l!["state"]!);
        Assert.Equal("written", (string?)states[live]["state"]);
        Assert.Single(states[live]["reparented"]!.AsArray());
    }

    [Fact]
    public void D5_needs_the_FBX_extension_and_writes_with_it()
    {
        var p = Make();
        var error = Error(p.D, "render.link", new JsonObject { ["target"] = "d5", ["path"] = Path.Combine(p.Dir, "house.fbx") });
        Assert.Equal(RenderLinkWriter.D5Missing, error);
        Assert.Empty(Links(p.D));

        var q = Make(new FormatModule("fbx-module", () => new MeshFormat("fbx", "FBX (test)", ["fbx"],
            (scene, _) => MeshWriteOutput.Of(Encoding.ASCII.GetBytes("FAKE " + string.Join("|", scene.Materials.Select(m => m.Name)))))));
        var path = Path.Combine(q.Dir, "house");
        var made = Link(q.D, path, target: "d5");
        Assert.Equal("fbx", (string?)made["link"]!["format"]);
        Assert.Equal(path + ".fbx", (string?)made["link"]!["path"]);
        // The registered writer gets the names the link keeps, as GLB does.
        Assert.StartsWith("FAKE ", File.ReadAllText(path + ".fbx"));
        Assert.Contains("Brick", File.ReadAllText(path + ".fbx"));
        Assert.Contains("D5 Render reads FBX", Error(q.D, "render.link", new JsonObject { ["target"] = "d5", ["path"] = Path.Combine(q.Dir, "x.glb"), ["format"] = "glb" }));
    }

    [Fact]
    public void A_failed_write_is_the_links_state_never_the_commands_error()
    {
        var p = Make();
        var blocker = Path.Combine(p.Dir, "not-a-folder");
        File.WriteAllText(blocker, "x");
        var made = Link(p.D, Path.Combine(blocker, "house.glb"));
        Assert.Equal("failed", (string?)made["write"]!["state"]);
        Assert.False(string.IsNullOrEmpty((string?)made["write"]!["message"]));
        Assert.Single(Links(p.D));
    }

    [Fact]
    public void Undo_removes_the_link_and_the_file_stays()
    {
        var p = Make();
        var path = Path.Combine(p.Dir, "house.glb");
        Link(p.D, path);
        Assert.Single(Links(p.D));
        Call(p.D, "doc.undo", []);
        Assert.Empty(Links(p.D));
        Assert.True(File.Exists(path));
        Call(p.D, "doc.redo", []);
        var id = (string)Links(p.D).Single()!["id"]!;
        Exec(p.D, "render.unlink", new JsonObject { ["id"] = id });
        Assert.Empty(Links(p.D));
        Assert.True(File.Exists(path));
    }

    [Fact]
    public void The_link_and_its_names_survive_the_projects_file()
    {
        var p = Make();
        var path = Path.Combine(p.Dir, "house.glb");
        var id = (string)Link(p.D, path, flat: false)["link"]!["id"]!;
        var keptNode = NodeOf(Read(path).Parents, p.Kept);
        var project = Path.Combine(p.Dir, "house.lapin");
        Call(p.D, "project.save", new JsonObject { ["path"] = project });

        // Lapin closed and opened again: a new engine opens the file.
        var g = new Fixture(new ArchitectureModule());
        var e = new EngineDispatcher(g.Session, PackageFiles.Create());
        Assert.Null((string?)Call(e, "project.open", new JsonObject { ["path"] = project })["error"]);
        var link = Links(e).Single()!;
        Assert.Equal(id, (string?)link["id"]);
        Assert.Equal(path, (string?)link["path"]);
        Assert.Equal("written", (string?)link["state"]!["state"]);
        Assert.True((bool)link["state"]!["exists"]!);

        // The names first written still rule: the brick renamed after the reopening keeps its old name in the file, the wall its node.
        g.Run("material.update", new JsonObject { ["id"] = Materials.Find(g.Model, "Brick")!.Id, ["name"] = "Red brick" });
        Exec(e, "render.write", new JsonObject { ["id"] = id });
        var (parents, materials) = Read(path);
        Assert.Contains("Brick", materials);
        Assert.DoesNotContain("Red brick", materials);
        Assert.Equal(keptNode, NodeOf(parents, p.Kept));
    }

    [Fact]
    public void An_IFC_export_carries_no_trace_of_the_link()
    {
        var p = Make();
        var path = Path.Combine(p.Dir, "trace-me.glb");
        Link(p.D, path);
        var (bytes, _) = IfcExport.Bytes(p.F.Session, "house.ifc");
        var text = Encoding.UTF8.GetString(bytes);
        Assert.DoesNotContain("trace-me", text);
        Assert.DoesNotContain(RenderLinks.Class, text);
        Assert.DoesNotContain("twinmotion", text, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public void Guests_and_the_browser_cannot_link()
    {
        // A guest of a shared session: neither the commands nor the query (the paths are the host's disk's).
        Assert.NotNull(EngineDispatcher.AllowedRemote("doc.execute", new JsonObject { ["command"] = "render.write", ["args"] = new JsonObject { ["id"] = "x" } }, "editor"));
        Assert.NotNull(EngineDispatcher.AllowedRemote("doc.query", new JsonObject { ["name"] = "render.links" }, "editor"));
        // A session with no writer (the browser's engine): refused with the reason, the query says it is not available.
        var f = new Fixture();
        var ex = Assert.Throws<CommandException>(() => f.Run("render.link", new JsonObject { ["target"] = "twinmotion", ["path"] = "/tmp/x.glb" }));
        Assert.Equal(RenderLinks.BrowserRefused, ex.Message);
        Assert.False((bool)f.Session.Query("render.links", [])!["available"]!);
    }

    [Fact]
    public void A_link_refuses_a_relative_path_another_extension_and_a_file_another_link_writes()
    {
        var p = Make();
        Assert.Contains("full path", Error(p.D, "render.link", new JsonObject { ["target"] = "twinmotion", ["path"] = "house.glb" }));
        Assert.Contains(".glb, not .ifc", Error(p.D, "render.link", new JsonObject { ["target"] = "twinmotion", ["path"] = Path.Combine(p.Dir, "house.ifc") }));
        var path = Path.Combine(p.Dir, "house.glb");
        Link(p.D, path);
        Assert.Contains("writes this file already", Error(p.D, "render.link", new JsonObject { ["target"] = "other", ["path"] = path }));
        var id = (string)Links(p.D).Single()!["id"]!;
        Assert.Contains("keeps its renderer", Error(p.D, "render.update", new JsonObject { ["id"] = id, ["path"] = Path.Combine(p.Dir, "y.glb") }));
        var updated = Exec(p.D, "render.update", new JsonObject { ["id"] = id, ["live"] = false, ["sun"] = true, ["sunHour"] = 10 });
        Assert.False((bool)updated["live"]!);
        Assert.True((bool)updated["sun"]!);
    }

    [Fact]
    public async Task A_link_to_Godot_writes_Lapins_viewer_beside_the_file_once_and_keeps_it_current()
    {
        var p = Make();
        var path = Path.Combine(p.Dir, "house.render.glb");
        var made = Link(p.D, path, target: "godot");
        var link = made["link"]!;
        Assert.Equal("glb", (string?)link["format"]);
        Assert.StartsWith("Godot · ", (string?)link["name"]);
        var folder = Path.Combine(p.Dir, "house.render-godot");
        Assert.Equal(Path.Combine(folder, "project.godot"), (string?)link["viewer"]);
        foreach (var name in new[] { "project.godot", "main.tscn", "main.gd", "panel.gd", "live.gd", "lapin.cfg" })
            Assert.True(File.Exists(Path.Combine(folder, name)), name);
        // lapin.cfg names the file relative to the viewer, and absolute.
        var cfg = File.ReadAllText(Path.Combine(folder, "lapin.cfg"));
        Assert.Contains("glb=\"../house.render.glb\"", cfg);
        Assert.Contains(path.Replace('\\', '/'), cfg);
        // Said once, when the viewer is made.
        Assert.Contains((made["write"]!["notes"] as JsonArray)!, n => ((string?)n)!.Contains("house.render-godot"));
        Assert.StartsWith("# lapin-viewer ", File.ReadLines(Path.Combine(folder, "main.gd")).First());

        // A script of an older viewer is replaced; one the user rewrote (no lapin-viewer line) and the project file are kept.
        File.WriteAllText(Path.Combine(folder, "main.gd"), "# lapin-viewer 0\nextends Node3D\n");
        File.WriteAllText(Path.Combine(folder, "panel.gd"), "extends PanelContainer # mine\n");
        File.WriteAllText(Path.Combine(folder, "project.godot"), "; changed in Godot\n");
        p.F.Run("element.moveToStorey", new JsonObject { ["ids"] = new JsonArray(p.Moved), ["storeyId"] = p.Upper, ["keep"] = "world" });
        Call(p.D, "project.save", new JsonObject { ["path"] = Path.Combine(p.Dir, "house.lapin") });
        await ((RenderLinkWriter)p.D.RenderLinks!).Idle();
        var state = Links(p.D).Single()!["state"]!;
        Assert.Equal("written", (string?)state["state"]);
        Assert.DoesNotContain((state["notes"] as JsonArray)!, n => ((string?)n)!.Contains("house.render-godot"));
        Assert.Equal($"# lapin-viewer {GodotViewer.Version}", File.ReadLines(Path.Combine(folder, "main.gd")).First());
        Assert.Equal("extends PanelContainer # mine\n", File.ReadAllText(Path.Combine(folder, "panel.gd")));
        // The project file kept, a physics engine added when it names none (Jolt: the walker on floor meshes).
        var project = File.ReadAllText(Path.Combine(folder, "project.godot"));
        Assert.StartsWith("; changed in Godot\n", project);
        Assert.Contains("3d/physics_engine=\"Jolt Physics\"", project);

        // Godot reads glTF; another renderer's link has no viewer.
        Assert.Contains("Godot reads glTF", Error(p.D, "render.link", new JsonObject { ["target"] = "godot", ["path"] = Path.Combine(p.Dir, "x.fbx"), ["format"] = "fbx" }));
        var other = Link(p.D, Path.Combine(p.Dir, "plain.glb"), target: "other");
        Assert.Null(other["link"]!["viewer"]);
        Assert.False(Directory.Exists(Path.Combine(p.Dir, "plain-godot")));
    }
}
