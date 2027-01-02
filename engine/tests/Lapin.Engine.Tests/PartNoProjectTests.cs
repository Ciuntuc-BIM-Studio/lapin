using System.Text.Json;
using System.Text.Json.Nodes;
using Lapin.Architecture;
using Lapin.Drafting;
using Lapin.Host;
using Lapin.Model;
using Lapin.Platform;
using Lapin.Protocol;
using Lapin.Studio;

namespace Lapin.Engine.Tests;

/// <summary>
/// A part with no project (docs/plan-parts-editor-window.md §3, stage P6): a <c>.lapinpart</c> opened in a part document of its own while
/// the engine holds no project (File → Open, the start screen, the system's file association), edited with its own undo, saved to its
/// file and brought back from its journal; Load refused until a project is open, then going into the project opened later by the part's
/// key with the placed parts' GlobalIds kept, one undo step; and <c>library.import</c> bringing a part file's resources (types, layer sets,
/// materials) without duplicates, as Load does.
/// </summary>
public sealed class PartNoProjectTests
{
    sealed class Recorder : EngineHub.Client
    {
        public readonly List<string> Got = [];
        public override Task SendBinary(byte[] frame) { lock (Got) Got.Add(BinaryFrame.HeaderText(frame)); return Task.CompletedTask; }
        public override Task SendText(string text) { lock (Got) Got.Add(text); return Task.CompletedTask; }
        protected override void Drop() { }
        public bool Told(string e) { lock (Got) return Got.Any(g => g.Contains($"\"event\":\"{e}\"", StringComparison.Ordinal)); }
        public void Clear() { lock (Got) Got.Clear(); }
    }

    static Fixture F() => new(new ArchitectureModule(), new DraftingModule(), new StudioModule());
    static JsonArray J(params JsonNode?[] v) => new(v);
    static JsonObject O(params (string K, JsonNode? V)[] kv) { var o = new JsonObject(); foreach (var (k, v) in kv) o[k] = v; return o; }
    static double N(JsonNode? n) => double.Parse(n!.ToJsonString(), System.Globalization.CultureInfo.InvariantCulture);

    static int _id;
    static string Call(string method, JsonObject? p = null) => new JsonObject { ["id"] = ++_id, ["method"] = method, ["params"] = p ?? [] }.ToJsonString();
    static string X(string command, JsonObject args) => Call("doc.execute", O(("command", command), ("args", args)));
    static JsonElement Header(byte[]? frame) => BinaryFrame.Decode(frame!).Header.RootElement;
    static string? Error(byte[]? frame) => Header(frame).TryGetProperty("error", out var e) && e.ValueKind == JsonValueKind.String ? e.GetString() : null;
    static JsonNode Result(byte[]? frame)
    {
        var h = Header(frame);
        Assert.False(h.TryGetProperty("error", out var e) && e.ValueKind == JsonValueKind.String, h.ToString());
        return h.TryGetProperty("result", out var r) && r.ValueKind != JsonValueKind.Null ? JsonNode.Parse(r.GetRawText())! : new JsonObject();
    }

    /// <summary>A project with a box part W × 0.5 × 0.8 placed twice (one of its own width): the file a user keeps, and the project.</summary>
    static (Fixture Project, string Part, string A, string B, string Text) WithPart()
    {
        var g = F();
        var part = (string)g.Run("studio.createPart", O(("name", "Box"), ("def", O(
            ("params", J(O(("key", "W"), ("default", 1)))),
            ("bodies", J(O(("name", "Body"), ("plane", "xy"), ("points", J(J(0, 0), J("W", 0), J("W", 0.5), J(0, 0.5))), ("depth", 0.8))))))))!["id"]!;
        string Place(JsonObject? values, double x) => (string)g.Run("studio.placePart", O(("typeId", part), ("storeyId", g.Storey), ("at", J(x, 0)), ("values", values)))!["id"]!;
        var a = Place(null, 0);
        var b = Place(O(("W", 2)), 5);
        var text = (string)g.Session.Query("studio.exportPart", O(("id", part)))!["text"]!;
        return (g, part, a, b, text);
    }

    /// <summary>An engine as it starts: no project made or opened yet (the start screen), its host and a part window's connection.</summary>
    static (Fixture Engine, EngineHub Hub, Recorder Start, Recorder Window) Engine(string? userDir = null)
    {
        var f = F();
        var hub = new EngineHub(f.Session, PackageFiles.Create(), null, userDir);
        var start = new Recorder { Window = true };
        var window = new Recorder { Window = true };
        hub.Add(start);
        hub.Add(window);
        return (f, hub, start, window);
    }

    static async Task<PartDocument> OpenFile(EngineHub hub, Recorder start, Recorder window, JsonObject how)
    {
        var opened = Result(await hub.Handle(Call("part.open", how), start));
        Assert.False((bool)opened["existing"]!);
        var document = (string)opened["document"]!;
        Result(await hub.Handle(Call("session.bind", O(("document", document))), window));
        return hub.PartDocs.Get(document)!;
    }

    [Fact]
    public async Task A_part_file_opens_with_no_project_is_edited_and_undone_in_its_own_document_and_saved_to_its_file()
    {
        var dir = Directory.CreateTempSubdirectory("lapin-part-np-").FullName;
        try
        {
            var (_, _, _, _, text) = WithPart();
            var path = Path.Combine(dir, "Box.lapinpart");
            File.WriteAllText(path, text);
            var (f, hub, start, window) = Engine();
            var before = f.Model.Entities.Count();
            // The engine's session as it starts is no project: nothing to load into yet.
            Assert.False((bool)Result(await hub.Handle(Call("part.list"), start))["project"]!["open"]!);
            var d = await OpenFile(hub, start, window, O(("path", path)));
            Assert.Equal(path, d.Path);
            Assert.Equal("Box", d.Name);
            Assert.False(d.Changed);
            Assert.Equal(1 * 0.5 * 0.8, d.Session.Quantities(d.InstanceId).SelectMany(q => q.Quantities).Single(q => q.Name == "NetVolume").Value, 6);
            // The same file again: its window focused, no second document.
            var again = Result(await hub.Handle(Call("part.open", O(("path", path))), start));
            Assert.True((bool)again["existing"]!);
            Assert.Single(hub.PartDocs.Open);
            // An edit is the document's undo step; the engine's project is untouched.
            Result(await hub.Handle(X("studio.addPartSize", O(("partId", d.InstanceId), ("name", "Large"), ("values", O(("W", 3))))), window));
            Assert.True(d.Changed);
            Assert.Equal(before, f.Model.Entities.Count());
            Assert.False(f.Session.Snapshot().State.CanUndo);
            Result(await hub.Handle(Call("doc.undo"), window));
            Assert.False(d.Changed);
            Result(await hub.Handle(Call("doc.redo"), window));
            Assert.True(d.Changed);
            // Load has nowhere to go; the window is told why.
            Assert.Equal(PartDocuments.NoProject, Error(await hub.Handle(Call("part.load"), window)));
            Assert.Equal(PartDocuments.NoProject, Error(await hub.Handle(Call("part.loadPreview"), window)));
            // Save writes the file it came from; its changes count as saved.
            var saved = Result(await hub.Handle(Call("part.save", O(("path", path))), window));
            Assert.Equal(path, (string)saved["path"]!);
            Assert.False(d.Changed);
            var written = JsonNode.Parse(File.ReadAllText(path))!;
            Assert.Equal("Large", (string)written["def"]!["sizes"]![0]!["name"]!);
            // Its identity (key) is kept in the file through the edit.
            Assert.Equal((string?)JsonNode.Parse(text)!["key"], (string?)written["key"]);
            // Save as…: another file becomes the document's.
            var other = Path.Combine(dir, "sub", "Box 2.lapinpart");
            Result(await hub.Handle(Call("part.save", O(("path", other))), window));
            Assert.True(File.Exists(other));
            Assert.Equal(other, d.Path);
        }
        finally { Directory.Delete(dir, true); }
    }

    [Fact]
    public async Task A_part_opened_from_its_text_as_the_browser_gives_it_has_no_file_and_its_journal_brings_it_back()
    {
        var dir = Directory.CreateTempSubdirectory("lapin-part-np-").FullName;
        try
        {
            var (_, _, _, _, text) = WithPart();
            var (_, hub, start, window) = Engine(dir);
            var d = await OpenFile(hub, start, window, O(("text", text), ("name", "Box.lapinpart")));
            Assert.Null(d.Path);
            Result(await hub.Handle(X("studio.addPartSize", O(("partId", d.InstanceId), ("name", "Large"))), window));
            hub.PartDocs.Shutdown();
            var (_, hub2, start2, _) = Engine(dir);
            var one = Assert.Single(Result(await hub2.Handle(Call("part.recoverable"), start2))["journals"]!.AsArray());
            var back = Result(await hub2.Handle(Call("part.open", O(("recover", (string)one!["file"]!))), start2));
            var d2 = hub2.PartDocs.Get((string)back["document"]!)!;
            Assert.Equal("Large", (string)d2.Session.Model.Get(d2.TypeId)!.Attrs["def"]!["sizes"]![0]!["name"]!);
            Result(await hub2.Handle(Call("part.close", O(("document", d2.Id))), start2));
        }
        finally { Directory.Delete(dir, true); }
    }

    [Fact]
    public async Task A_recovered_part_keeps_the_file_it_was_saving_to()
    {
        var dir = Directory.CreateTempSubdirectory("lapin-part-np-").FullName;
        try
        {
            var (_, _, _, _, text) = WithPart();
            var path = Path.Combine(dir, "Box.lapinpart");
            File.WriteAllText(path, text);
            var (_, hub, start, window) = Engine(dir);
            var d = await OpenFile(hub, start, window, O(("path", path)));
            Result(await hub.Handle(X("studio.addPartSize", O(("partId", d.InstanceId), ("name", "Large"))), window));
            hub.PartDocs.Shutdown();
            var (_, hub2, start2, _) = Engine(dir);
            var one = Assert.Single(Result(await hub2.Handle(Call("part.recoverable"), start2))["journals"]!.AsArray());
            Assert.Equal(path, (string)one!["path"]!);
            var back = Result(await hub2.Handle(Call("part.open", O(("recover", (string)one["file"]!))), start2));
            Assert.Equal(path, (string)back["path"]!);
            Result(await hub2.Handle(Call("part.close", O(("document", (string)back["document"]!))), start2));
        }
        finally { Directory.Delete(dir, true); }
    }

    [Fact]
    public async Task Load_goes_into_a_project_opened_later_by_the_parts_key_with_its_placed_parts_GlobalIds_kept_in_one_undo_step()
    {
        var (g, part, a, b, text) = WithPart();
        var (f, hub, start, window) = Engine();
        var d = await OpenFile(hub, start, window, O(("text", text)));
        // Renamed and widened in the window: the key, not the name, finds it.
        Result(await hub.Handle(X("element.rename", O(("id", d.TypeId), ("name", "Crate"))), window));
        var def = d.Session.Model.Get(d.TypeId)!.Attrs["def"]!.DeepClone().AsObject();
        def["params"]![0]!["default"] = 1.5;
        Result(await hub.Handle(X("studio.updatePart", O(("id", d.TypeId), ("def", def))), window));
        // The project opened later (File → Open in the main window): the part windows are told there is one to load into.
        window.Clear();
        f.Session.Load(g.Model.Entities.ToList(), g.Model.Relations.ToList(), "/projects/House.lapin");
        await window.Flushed();
        Assert.True(window.Told("part.project"));
        var state = Result(await hub.Handle(Call("part.list"), window))["project"]!;
        Assert.True((bool)state["open"]!);
        Assert.Equal("House", (string)state["name"]!);
        var entities = f.Model.Entities.Select(e => e.Id).ToHashSet();
        var preview = Result(await hub.Handle(Call("part.loadPreview"), window));
        Assert.Equal(part, (string)preview["target"]!["id"]!);
        Assert.Null(preview["conflict"]);
        var r = Result(await hub.Handle(Call("part.load"), window));
        Assert.True((bool)r["loaded"]!);
        Assert.Equal(part, (string)r["id"]!);
        Assert.Equal(2, (int)r["updated"]!);
        // The same part, its placed parts and every id kept; nothing added; the new default reaches the one with no width of its own.
        Assert.Equal(entities, f.Model.Entities.Select(e => e.Id).ToHashSet());
        Assert.Equal("Crate", f.Model.Get(part)!.Name);
        Assert.Equal(part, f.Model.RelatingOf(a, IfcClass.RelDefinesByType)!.Id);
        double Vol(string id) => f.Session.Quantities(id).SelectMany(q => q.Quantities).Single(q => q.Name == "NetVolume").Value;
        Assert.Equal(1.5 * 0.5 * 0.8, Vol(a), 6);
        Assert.Equal(2 * 0.5 * 0.8, Vol(b), 6);
        // One undo step of the project brings it back.
        Result(await hub.Handle(Call("doc.undo"), start));
        Assert.Equal("Box", f.Model.Get(part)!.Name);
        Assert.Equal(1 * 0.5 * 0.8, Vol(a), 6);
    }

    [Fact]
    public async Task A_part_opened_from_one_project_loads_into_the_next_by_its_key_not_the_first_projects_ids()
    {
        var (g, part, a, _, _) = WithPart();
        var hub = new EngineHub(g.Session, PackageFiles.Create(), null, null);
        var start = new Recorder { Window = true };
        var window = new Recorder { Window = true };
        hub.Add(start); hub.Add(window);
        var document = (string)Result(await hub.Handle(Call("part.open", O(("typeId", part), ("instanceId", a))), start))["document"]!;
        Result(await hub.Handle(Call("session.bind", O(("document", document))), window));
        var d = hub.PartDocs.Get(document)!;
        Assert.Equal(part, d.SourceTypeId);
        // Another project opened in the main window, made from the first one's file (its part of the same key, under other ids).
        var copy = F();
        copy.Run("library.import", O(("text", (string)g.Session.Query("studio.exportPart", O(("id", part)))!["text"]!)));
        var theirs = copy.Model.OfClass(Parts.TypeClass).Single();
        g.Session.Load(copy.Model.Entities.ToList(), copy.Model.Relations.ToList(), null);
        Assert.Null(d.SourceTypeId);
        // Its base is the part as it was opened, so the new project's copy (the same definition) loads without asking.
        Assert.Equal(d.Opened, d.Base);
        var r = Result(await hub.Handle(Call("part.load"), window));
        Assert.True((bool)r["loaded"]!);
        Assert.Equal(theirs.Id, (string)r["id"]!);
        Assert.Single(g.Model.OfClass(Parts.TypeClass));
    }

    [Fact]
    public void Library_import_brings_a_part_files_resources_without_duplicates()
    {
        var f = F();
        var part = (string)f.Run("studio.createPart", O(("name", "Bay"), ("def", O(
            ("params", J(O(("key", "W"), ("default", 1)))),
            ("bodies", J(O(("name", "Plinth"), ("plane", "xy"), ("points", J(J(0, -0.5), J(1, -0.5), J(1, -0.2), J(0, -0.2))), ("depth", 0.1))))))))!["id"]!;
        var placed = (string)f.Run("studio.placePart", O(("typeId", part), ("storeyId", f.Storey), ("at", J(0, 0))))!["id"]!;
        var type = f.Type("Brick 300", ("Brick", 0.25, true), ("Plaster", 0.05, false));
        var wall = f.Wall(0, 0, 4, 0, typeId: type, height: 2.5);
        f.Run("studio.addPartMembers", O(("partId", placed), ("ids", J(wall))));
        var text = (string)f.Session.Query("studio.exportPart", O(("id", part)))!["text"]!;
        // Into a project that lacks them: the type, its layer set and materials made there, the member naming the project's type.
        var g = F();
        var r = g.Run("library.import", O(("text", text)))!;
        Assert.Equal(1, (int)r["added"]!);
        var brought = g.Model.OfClass(IfcClass.WallType).Single(e => e.Name == "Brick 300");
        Assert.Contains(r["resources"]!.AsArray(), x => (string)x!["name"]! == "Brick 300");
        var loaded = g.Model.Get((string)r["id"]!)!;
        Assert.Equal(brought.Id, (string)PartMembers.MembersOf(Parts.DefOf(loaded)!)[0]!["type"]!);
        Assert.Single(g.Model.OfClass(IfcClass.Material), m => m.Name == "Brick");
        var counts = g.Model.Entities.GroupBy(e => e.Class).ToDictionary(x => x.Key, x => x.Count());
        // Again, updated in place: nothing made twice.
        g.Run("library.import", O(("text", text), ("all", "update")));
        Assert.Equal(counts, g.Model.Entities.GroupBy(e => e.Class).ToDictionary(x => x.Key, x => x.Count()));
        // A copy kept beside: a second part, the same resources reused.
        g.Run("library.import", O(("text", text), ("all", "both")));
        Assert.Equal(2, g.Model.OfClass(Parts.TypeClass).Count());
        Assert.Single(g.Model.OfClass(IfcClass.WallType), e => e.Name.StartsWith("Brick 300", StringComparison.Ordinal));
        Assert.Single(g.Model.OfClass(IfcClass.Material), m => m.Name == "Brick");
        // Back into the project it came from: its own type, nothing made.
        var before = f.Model.Entities.GroupBy(e => e.Class).ToDictionary(x => x.Key, x => x.Count());
        f.Run("library.import", O(("text", text), ("all", "update")));
        Assert.Equal(before, f.Model.Entities.GroupBy(e => e.Class).ToDictionary(x => x.Key, x => x.Count()));
        Assert.Equal(type, (string)PartMembers.MembersOf(Parts.DefOf(f.Model.Get(part)!)!)[0]!["type"]!);
    }

    [Fact]
    public void Library_import_keeps_a_conflicting_material_as_the_projects_unless_asked_to_bring_it_beside()
    {
        var f = F();
        f.Run("material.create", O(("name", "Oak"), ("color", "#a07040")));
        var part = (string)f.Run("studio.createPart", O(("name", "Shelf"), ("def", O(
            ("params", J(O(("key", "W"), ("default", 1)))),
            ("bodies", J(O(("name", "Board"), ("plane", "xy"), ("points", J(J(0, 0), J("W", 0), J("W", 0.3), J(0, 0.3))), ("depth", 0.02), ("material", "Oak"))))))))!["id"]!;
        var file = JsonNode.Parse((string)f.Session.Query("studio.exportPart", O(("id", part)))!["text"]!)!.AsObject();
        file["resources"]!["resources"]!.AsArray().Single(r => (string)r!["name"]! == "Oak")!["attrs"]!["color"] = "#c0a080";
        f.Run("library.import", O(("text", file.ToJsonString()), ("all", "both")));
        Assert.Single(f.Model.OfClass(IfcClass.Material), m => m.Name.StartsWith("Oak", StringComparison.Ordinal));
        f.Run("library.import", O(("text", file.ToJsonString()), ("all", "both"), ("choices", O(("material:Oak", "rename")))));
        Assert.Contains(f.Model.OfClass(IfcClass.Material), m => m.Name == "Oak (2)");
        var last = f.Model.OfClass(Parts.TypeClass).OrderBy(e => e.Name).Last();
        Assert.Equal("Oak (2)", (string)Parts.DefOf(last)!["bodies"]![0]!["material"]!);
    }
}
