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
/// The Parts editor window's part documents (docs/plan-parts-editor-window.md §2, decisions 5295–5296, stage P1): a second session in
/// the same engine, bound to its window's connection. What is proved: the project and the part document never leak into each other
/// (their undo, their diffs, their ids, their caches), a guest never reaches a part document, Load into project updates the placed parts
/// in place with their GlobalIds kept as one undo step of the project, a changed project copy asks Overwrite / Load as new / Cancel,
/// and a part document left by a stopped engine comes back from its journal.
/// </summary>
public sealed class PartDocumentTests
{
    sealed class Recorder : EngineHub.Client
    {
        public readonly List<string> Got = [];
        public override Task SendBinary(byte[] frame) { lock (Got) Got.Add(BinaryFrame.HeaderText(frame)); return Task.CompletedTask; }
        public override Task SendText(string text) { lock (Got) Got.Add(text); return Task.CompletedTask; }
        protected override void Drop() { }
        public int Diffs() { lock (Got) return Got.Count(g => g.Contains("\"event\":\"diff\"", StringComparison.Ordinal)); }
        public void Clear() { lock (Got) Got.Clear(); }
    }

    static Fixture F() => new(new ArchitectureModule(), new DraftingModule(), new StudioModule());
    static JsonArray J(params JsonNode?[] v) => new(v);
    static JsonObject O(params (string K, JsonNode? V)[] kv) { var o = new JsonObject(); foreach (var (k, v) in kv) o[k] = v; return o; }

    static int _id;
    static string Call(string method, JsonObject? p = null, string? document = null)
    {
        var o = new JsonObject { ["id"] = ++_id, ["method"] = method, ["params"] = p ?? [] };
        if (document != null) o["document"] = document;
        return o.ToJsonString();
    }

    static string X(string command, JsonObject args, string? document = null) => Call("doc.execute", O(("command", command), ("args", args)), document);

    static JsonElement Header(byte[]? frame) => BinaryFrame.Decode(frame!).Header.RootElement;
    static string? Error(byte[]? frame) => Header(frame).TryGetProperty("error", out var e) && e.ValueKind == JsonValueKind.String ? e.GetString() : null;
    static JsonNode Result(byte[]? frame)
    {
        Assert.Null(Error(frame));
        // A command with nothing to answer has no result.
        return Header(frame).TryGetProperty("result", out var r) && r.ValueKind != JsonValueKind.Null ? JsonNode.Parse(r.GetRawText())! : new JsonObject();
    }

    /// <summary>A box W × 0.5 × 0.8, and two placed parts of it, one of its own width.</summary>
    static (string Part, string A, string B) Project(Fixture f)
    {
        var part = (string)f.Run("studio.createPart", O(("name", "Box"), ("def", O(
            ("params", J(O(("key", "W"), ("default", 1)))),
            ("bodies", J(O(("name", "Body"), ("plane", "xy"), ("points", J(J(0, 0), J("W", 0), J("W", 0.5), J(0, 0.5))), ("depth", 0.8))))))))!["id"]!;
        string Place(JsonObject? values, double x) => (string)f.Run("studio.placePart", O(("typeId", part), ("storeyId", f.Storey), ("at", J(x, 0)), ("values", values)))!["id"]!;
        return (part, Place(null, 0), Place(O(("W", 2)), 5));
    }

    static double N(JsonNode? n) => double.Parse(n!.ToJsonString(), System.Globalization.CultureInfo.InvariantCulture);

    static double Volume(Session s, string id) => s.Quantities(id).SelectMany(q => q.Quantities).Single(q => q.Name == "NetVolume").Value;
    static JsonObject Def(IModelView m, string part) => m.Get(part)!.Attrs["def"]!.AsObject();

    static async Task<(EngineHub Hub, Recorder Project, Recorder Part, PartDocument Doc)> Open(Fixture f, string part, string? instance = null, string? userDir = null)
    {
        var hub = new EngineHub(f.Session, PackageFiles.Create(), null, userDir);
        var project = new Recorder { Window = true };
        var window = new Recorder { Window = true };
        hub.Add(project);
        hub.Add(window);
        var opened = Result(await hub.Handle(Call("part.open", O(("typeId", part), ("instanceId", instance))), project));
        var document = (string)opened["document"]!;
        Assert.Equal(document, (string)Result(await hub.Handle(Call("session.bind", O(("document", document))), window))["document"]!);
        await project.Flushed(); await window.Flushed();
        project.Clear();
        window.Clear();
        return (hub, project, window, hub.PartDocs.Get(document)!);
    }

    [Fact]
    public async Task A_part_document_holds_the_part_and_one_placed_part_at_the_origin_and_nothing_of_it_goes_into_the_project()
    {
        var f = F();
        var (part, a, b) = Project(f);
        var entities = f.Model.Entities.Count();
        var (_, _, _, d) = await Open(f, part, b);
        var m = d.Session.Model;
        // Its own part type and one placed part of it, standing at the origin on Ref. Level, with the test values of the part it was opened on.
        Assert.Equal("Box", m.Get(d.TypeId)!.Name);
        Assert.Single(m.OfClass(Parts.InstanceClass), e => Parts.IsInstance(e));
        var placed = m.Get(d.InstanceId)!;
        Assert.Equal(J(0, 0).ToJsonString(), placed.Attrs["at"]!.ToJsonString());
        Assert.Equal(2, N(placed.Attrs["values"]!["W"]));
        Assert.Equal(PartDocuments.RefLevel, Spatial.StoreyOf(m, d.InstanceId)!.Name);
        Assert.Equal(2 * 0.5 * 0.8, Volume(d.Session, d.InstanceId), 6);
        // Nothing of its ids is the project's (GlobalIds never shared), and nothing came into the project.
        Assert.Empty(m.Entities.Select(e => e.Id).Intersect(f.Model.Entities.Select(e => e.Id)));
        Assert.Equal(entities, f.Model.Entities.Count());
        Assert.DoesNotContain(f.Session.Model.Entities, e => e.Bool(PartEditor.Temporary));
        // It opens with nothing to undo: seeding it is not a step.
        Assert.False(d.Session.Snapshot().State.CanUndo);
    }

    [Fact]
    public async Task Edits_undo_and_diffs_stay_in_their_own_document()
    {
        var f = F();
        var (part, a, _) = Project(f);
        var (hub, project, window, d) = await Open(f, part, a);
        var projectDef = Def(f.Model, part).ToJsonString();
        var projectCanUndo = f.Session.Snapshot().State.CanUndo;
        // An edit in the part window (its connection bound, no document named): the part document's only.
        Result(await hub.Handle(X("studio.addPartSize", O(("partId", d.InstanceId), ("name", "Large"), ("values", O(("W", 3))))), window));
        await window.Flushed(); await project.Flushed();
        Assert.Single(Def(d.Session.Model, d.TypeId)["sizes"]!.AsArray());
        Assert.Equal(projectDef, Def(f.Model, part).ToJsonString());
        Assert.Equal(1, window.Diffs());
        Assert.Equal(0, project.Diffs());
        // A program naming the document reaches it too; the project's own calls stay the project's.
        Result(await hub.Handle(X("studio.addPartSize", O(("partId", d.InstanceId), ("name", "Small"), ("values", O(("W", 0.5)))), "part:1"), project));
        Assert.Equal(2, Def(d.Session.Model, d.TypeId)["sizes"]!.AsArray().Count);
        // The project's edit: its diff to the project's window only.
        await window.Flushed(); await project.Flushed();
        project.Clear(); window.Clear();
        Result(await hub.Handle(X("studio.setPartValues", O(("ids", J(a)), ("values", O(("W", 1.5))))), project));
        await window.Flushed(); await project.Flushed();
        Assert.Equal(1, project.Diffs());
        Assert.Equal(0, window.Diffs());
        // Undo in each undoes its own.
        Result(await hub.Handle(Call("doc.undo"), window));
        Assert.Single(Def(d.Session.Model, d.TypeId)["sizes"]!.AsArray());
        Assert.Equal(1.5, N(f.Model.Get(a)!.Attrs["values"]!["W"]));
        Result(await hub.Handle(Call("doc.undo"), project));
        Assert.Null(f.Model.Get(a)!.Attrs["values"]);
        Assert.Single(Def(d.Session.Model, d.TypeId)["sizes"]!.AsArray());
        Assert.Equal(projectCanUndo, f.Session.Snapshot().State.CanUndo);
        // The project's calls a part document does not answer are refused there, not run on the project.
        Assert.Equal(EngineHub.NotInPart, Error(await hub.Handle(Call("project.new"), window)));
        Assert.Equal(EngineHub.NotInPart, Error(await hub.Handle(Call("recovery.list"), window)));
    }

    [Fact]
    public async Task A_guest_never_reaches_a_part_document()
    {
        var f = F();
        var (part, _, _) = Project(f);
        var (hub, _, _, d) = await Open(f, part);
        var guest = new Recorder { Caller = new Caller("guest-1", "owner") };
        hub.Add(guest);
        const string refused = "Only the host can do that.";
        Assert.Equal(refused, Error(await hub.Handle(Call("part.open", O(("typeId", part))), guest)));
        Assert.Equal(refused, Error(await hub.Handle(Call("part.list"), guest)));
        Assert.Equal(refused, Error(await hub.Handle(Call("part.load", O(("document", d.Id))), guest)));
        Assert.Equal(refused, Error(await hub.Handle(Call("session.bind", O(("document", d.Id))), guest)));
        Assert.Equal(refused, Error(await hub.Handle(Call("doc.snapshot", null, d.Id), guest)));
        var inParams = O(("command", "studio.addPartSize"), ("args", O(("partId", d.InstanceId), ("name", "X"))), ("document", d.Id));
        Assert.Equal(refused, Error(await hub.Handle(Call("doc.execute", inParams), guest)));
        Assert.Null(Def(d.Session.Model, d.TypeId)["sizes"]);
        // A guest who is an editor still loads a part made in their own Lapin, as a project command (decision 5301).
        Assert.Null(EngineDispatcher.AllowedRemote("doc.execute", O(("command", "studio.loadPart")), "editor"));
        Assert.NotNull(EngineDispatcher.AllowedRemote("doc.execute", O(("command", "studio.loadPart")), "viewer"));
    }

    [Fact]
    public async Task Load_into_project_updates_the_placed_parts_in_place_as_one_undo_step_with_their_ids_kept()
    {
        var f = F();
        var (part, a, b) = Project(f);
        var (hub, project, window, d) = await Open(f, part, a);
        var ids = f.Model.Entities.Select(e => e.Id).ToHashSet();
        // The depth made 1 m in the part window.
        var def = Def(d.Session.Model, d.TypeId).DeepClone().AsObject();
        def["bodies"]![0]!["depth"] = 1;
        Result(await hub.Handle(X("studio.updatePart", O(("id", d.TypeId), ("def", def), ("name", "Crate"))), window));
        Assert.Equal(0.5 * 0.8, Volume(f.Session, a), 6);
        await project.Flushed();
        project.Clear();
        var loaded = Result(await hub.Handle(Call("part.load"), window));
        Assert.True((bool)loaded["loaded"]!);
        Assert.Equal(part, (string)loaded["id"]!);
        Assert.Equal(2, (int)loaded["updated"]!);
        // In place: the same part, renamed; its placed parts rebuilt with their own values; no id gone, none new.
        Assert.Equal("Crate", f.Model.Get(part)!.Name);
        Assert.Equal(0.5, Volume(f.Session, a), 6);
        Assert.Equal(1.0, Volume(f.Session, b), 6);
        Assert.Equal(ids, f.Model.Entities.Select(e => e.Id).ToHashSet());
        await project.Flushed();
        Assert.True(project.Diffs() >= 1);
        // One undo step of the project brings the part back as it was; the part document is not changed by it.
        Result(await hub.Handle(Call("doc.undo"), project));
        Assert.Equal("Box", f.Model.Get(part)!.Name);
        Assert.Equal(0.5 * 0.8, Volume(f.Session, a), 6);
        Assert.Equal(1, N(Def(d.Session.Model, d.TypeId)["bodies"]![0]!["depth"]!));
        Assert.False(d.Changed);
    }

    [Fact]
    public async Task A_parts_members_come_with_their_types_and_layer_sets_and_go_back_naming_the_projects_own()
    {
        var f = F();
        var part = (string)f.Run("studio.createPart", O(("name", "Bay"), ("def", O(
            ("params", J(O(("key", "W"), ("default", 1)))),
            ("bodies", J(O(("name", "Plinth"), ("plane", "xy"), ("points", J(J(0, -0.5), J(1, -0.5), J(1, -0.2), J(0, -0.2))), ("depth", 0.1))))))))!["id"]!;
        var placed = (string)f.Run("studio.placePart", O(("typeId", part), ("storeyId", f.Storey), ("at", J(0, 0))))!["id"]!;
        var type = f.Type("Brick 300", ("Brick", 0.25, true), ("Plaster", 0.05, false));
        var wall = f.Wall(0, 0, 4, 0, typeId: type, height: 2.5);
        f.Run("studio.addPartMembers", O(("partId", placed), ("ids", J(wall))));
        var want = f.Session.Geometry(wall)!.Parts.Sum(p => Lapin.Geometry.Measure.Volume(p.Solid));
        var (hub, _, window, d) = await Open(f, part, placed);
        var m = d.Session.Model;
        // The member in the part document is a wall of its own type, standing on the same layers, built as in the project.
        var member = m.RelatedOf(d.InstanceId, IfcClass.RelAggregates).Single(e => e.Class == IfcClass.Wall);
        var itsType = m.RelatingOf(member.Id, IfcClass.RelDefinesByType);
        Assert.NotNull(itsType);
        Assert.Equal("Brick 300", itsType!.Name);
        Assert.NotNull(m.RelatingOf(itsType.Id, IfcClass.RelAssociatesMaterial));
        Assert.Contains(m.OfClass(IfcClass.Material), x => x.Name == "Brick");
        Assert.Equal(want, d.Session.Geometry(member.Id)!.Parts.Sum(p => Lapin.Geometry.Measure.Volume(p.Solid)), 6);
        // Under ids of its own: nothing of the project's is shared.
        Assert.Empty(m.Entities.Select(e => e.Id).Intersect(f.Model.Entities.Select(e => e.Id)));
        // Nothing else of the project came along: no storey but Ref. Level, no other wall.
        Assert.Single(Spatial.Storeys(m));
        Assert.Single(m.OfClass(IfcClass.Wall));
        // Loaded back, the definition names the project's own type again, and the placed part's wall keeps it.
        var h = Def(d.Session.Model, d.TypeId).DeepClone().AsObject();
        h["params"]![0]!["default"] = 2;
        Result(await hub.Handle(X("studio.updatePart", O(("id", d.TypeId), ("def", h))), window));
        Assert.True((bool)Result(await hub.Handle(Call("part.load"), window))["loaded"]!);
        Assert.Equal(type, (string)PartMembers.MembersOf(Def(f.Model, part))[0]!["type"]!);
        Assert.Equal(type, f.Model.RelatingOf(wall, IfcClass.RelDefinesByType)!.Id);
        Assert.Equal(want, f.Session.Geometry(wall)!.Parts.Sum(p => Lapin.Geometry.Measure.Volume(p.Solid)), 6);
        // The saved file names the project's ids too, as the project's own export would.
        var saved = (string)Result(await hub.Handle(Call("part.save"), window))["text"]!;
        Assert.Contains(type, saved);
        Assert.DoesNotContain(d.Ids[type], saved);
    }

    [Fact]
    public async Task A_project_copy_changed_meanwhile_asks_overwrite_load_as_new_or_cancel()
    {
        var f = F();
        var (part, a, _) = Project(f);
        var (hub, project, window, d) = await Open(f, part, a);
        var def = Def(d.Session.Model, d.TypeId).DeepClone().AsObject();
        def["bodies"]![0]!["depth"] = 1;
        Result(await hub.Handle(X("studio.updatePart", O(("id", d.TypeId), ("def", def.DeepClone()))), window));
        // Meanwhile, the project's copy edited in place.
        var mine = Def(f.Model, part).DeepClone().AsObject();
        mine["bodies"]![0]!["depth"] = 2;
        f.Run("studio.updatePart", O(("id", part), ("def", mine.DeepClone())));
        var asked = Result(await hub.Handle(Call("part.load"), window));
        Assert.False((bool)asked["loaded"]!);
        Assert.Equal("changed", (string)asked["conflict"]!);
        Assert.Equal(2, N(Def(f.Model, part)["bodies"]![0]!["depth"]!));
        // Cancel: nothing.
        Assert.True((bool)Result(await hub.Handle(Call("part.load", O(("choice", "cancel"))), window))["cancelled"]!);
        Assert.Equal(2, N(Def(f.Model, part)["bodies"]![0]!["depth"]!));
        // Load as a new part: "Box (2)", no placed part changed.
        var asNew = Result(await hub.Handle(Call("part.load", O(("choice", "new"))), window));
        Assert.True((bool)asNew["added"]!);
        Assert.Equal("Box (2)", (string)asNew["name"]!);
        Assert.Equal(2, N(Def(f.Model, part)["bodies"]![0]!["depth"]!));
        Assert.Equal(0, Parts.Uses(f.Model, f.Model.Get((string)asNew["id"]!)!));
        // The document now names the new part: loading again updates that one, no question asked.
        Assert.Equal((string)asNew["id"]!, d.SourceTypeId);
        Assert.True((bool)Result(await hub.Handle(Call("part.load"), window))["loaded"]!);
        // Overwrite on the first: opened again, changed again, overwritten.
        var (hub2, _, window2, d2) = await Open(f, part, a);
        Result(await hub2.Handle(X("studio.updatePart", O(("id", d2.TypeId), ("def", def.DeepClone()))), window2));
        mine["bodies"]![0]!["depth"] = 3;
        f.Run("studio.updatePart", O(("id", part), ("def", mine.DeepClone())));
        Assert.Equal("changed", (string)Result(await hub2.Handle(Call("part.load"), window2))["conflict"]!);
        Assert.True((bool)Result(await hub2.Handle(Call("part.load", O(("choice", "overwrite"))), window2))["loaded"]!);
        Assert.Equal(1, N(Def(f.Model, part)["bodies"]![0]!["depth"]!));
        // The project's part deleted: asked too.
        var (hub3, _, window3, _) = await Open(f, (string)asNew["id"]!);
        f.Run("studio.deletePart", O(("id", (string)asNew["id"]!)));
        Assert.Equal("deleted", (string)Result(await hub3.Handle(Call("part.load"), window3))["conflict"]!);
    }

    [Fact]
    public async Task Opening_a_part_already_open_gives_its_document_and_closing_tells_its_window()
    {
        var f = F();
        var (part, _, _) = Project(f);
        var (hub, project, window, d) = await Open(f, part);
        var again = Result(await hub.Handle(Call("part.open", O(("typeId", part))), project));
        Assert.True((bool)again["existing"]!);
        Assert.Equal(d.Id, (string)again["document"]!);
        Assert.Single(Result(await hub.Handle(Call("part.list"), project))["documents"]!.AsArray());
        Result(await hub.Handle(Call("part.close", O(("document", d.Id))), project));
        await window.Flushed();
        Assert.Contains(window.Got, g => g.Contains("\"part.closed\"", StringComparison.Ordinal));
        // Its window stays bound to it: refused, and never given the project's model.
        Assert.Equal(PartDocuments.Closed, Error(await hub.Handle(Call("doc.snapshot"), window)));
        Assert.Empty(hub.PartDocs.Open);
    }

    [Fact]
    public async Task A_part_document_left_by_a_stopped_engine_comes_back_from_its_own_journal()
    {
        var dir = Directory.CreateTempSubdirectory("lapin-partdoc-").FullName;
        try
        {
            var f = F();
            var (part, a, _) = Project(f);
            var (hub, _, window, d) = await Open(f, part, a, dir);
            Result(await hub.Handle(X("studio.addPartSize", O(("partId", d.InstanceId), ("name", "Large"), ("values", O(("W", 3))))), window));
            // Its journal is in recovery/parts, never among the projects' journals.
            Assert.StartsWith(Path.Combine(dir, "recovery", "parts"), d.Recovery!.CurrentFile);
            // The engine stops with the document open and its edit neither loaded nor saved: the journal stays.
            hub.PartDocs.Shutdown();
            var f2 = F();
            var (part2, _, _) = Project(f2);
            var hub2 = new EngineHub(f2.Session, PackageFiles.Create(), null, dir);
            var local = new Recorder { Window = true };
            hub2.Add(local);
            var list = Result(await hub2.Handle(Call("part.recoverable"), local))["journals"]!.AsArray();
            var one = Assert.Single(list);
            Assert.Equal("Box", (string)one!["name"]!);
            var back = Result(await hub2.Handle(Call("part.open", O(("recover", (string)one["file"]!))), local));
            Assert.True((bool)back["recovered"]!);
            var d2 = hub2.PartDocs.Get((string)back["document"]!)!;
            Assert.Equal("Large", (string)Def(d2.Session.Model, d2.TypeId)["sizes"]![0]!["name"]!);
            Assert.True(d2.Changed);
            // Closed on purpose: the journal goes.
            Result(await hub2.Handle(Call("part.close", O(("document", d2.Id))), local));
            Assert.Empty(Result(await hub2.Handle(Call("part.recoverable"), local))["journals"]!.AsArray());
            _ = part2;
        }
        finally { Directory.Delete(dir, true); }
    }

    [Fact]
    public async Task Save_gives_the_parts_file_text_and_counts_its_changes_as_saved()
    {
        var f = F();
        var (part, _, _) = Project(f);
        var (hub, _, window, d) = await Open(f, part);
        Result(await hub.Handle(X("studio.addPartSize", O(("partId", d.InstanceId), ("name", "Large"))), window));
        Assert.True(d.Changed);
        var saved = Result(await hub.Handle(Call("part.save"), window));
        Assert.Equal("Box.lapinpart", (string)saved["file"]!);
        Assert.Contains("\"Large\"", (string)saved["text"]!);
        Assert.False(d.Changed);
    }
    [Fact]
    public async Task Sizes_go_through_the_window_the_test_size_stays_the_documents_and_placed_parts_keep_theirs()
    {
        var f = F();
        var (part, a, b) = Project(f);
        f.Run("studio.addPartSize", O(("partId", part), ("name", "Large"), ("values", O(("W", 3)))));
        f.Run("studio.setPartSize", O(("ids", J(b)), ("size", "Large")));
        // Opened on b: its size is the document's test size.
        var (hub, _, window, d) = await Open(f, part, b);
        Assert.Equal("Large", d.Session.Model.Get(d.InstanceId)!.Str("size"));
        // Family Types in the window: a size added, one changed, the test size switched and reset (none of it the project's).
        Result(await hub.Handle(X("studio.addPartSize", O(("partId", d.InstanceId), ("name", "Small"), ("values", O(("W", 0.5))))), window));
        Result(await hub.Handle(X("studio.updatePartSize", O(("partId", d.InstanceId), ("name", "Large"), ("values", O(("W", 2.5))))), window));
        Result(await hub.Handle(X("studio.setPartSize", O(("ids", J(d.InstanceId)), ("size", "Small"))), window));
        Assert.Equal(0.5 * 0.5 * 0.8, Volume(d.Session, d.InstanceId), 6);
        var flex = Result(await hub.Handle(Call("doc.query", O(("name", "studio.flexSizes"), ("args", O(("partId", d.InstanceId))))), window));
        Assert.Equal(3, flex["sizes"]!.AsArray().Count);
        Assert.All(flex["sizes"]!.AsArray(), s => Assert.True((bool)s!["ok"]!));
        Result(await hub.Handle(X("studio.resetPartValues", O(("ids", J(d.InstanceId)))), window));
        Assert.Null(d.Session.Model.Get(d.InstanceId)!.Str("size"));
        Assert.Single(Def(f.Model, part)["sizes"]!.AsArray());
        // Save to library keeps the sizes; Load into project carries them.
        var saved = Result(await hub.Handle(Call("part.save"), window));
        Assert.Contains("\"Small\"", (string)saved["text"]!);
        Assert.True((bool)Result(await hub.Handle(Call("part.load"), window))["loaded"]!);
        var sizes = Def(f.Model, part)["sizes"]!.AsArray().Select(z => (string)z!["name"]!).ToList();
        Assert.Equal(["Large", "Small"], sizes);
        // b still names Large, now 2.5 wide; a has no size; the window's reset test values never reached them.
        Assert.Equal("Large", f.Model.Get(b)!.Str("size"));
        Assert.Equal(2.5 * 0.5 * 0.8, Volume(f.Session, b), 6);
        Assert.Null(f.Model.Get(a)!.Str("size"));
        Assert.Equal(1 * 0.5 * 0.8, Volume(f.Session, a), 6);
    }
}
