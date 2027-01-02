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
/// Load into project done fully (docs/plan-parts-editor-window.md §5, stage P4): the part found by its key (its identity) when renamed,
/// each placed part's values following the part document's rename log (a parameter renamed carries its value, one removed drops it, a
/// size renamed follows, one removed lets go), the preview telling all of it with the model untouched, the resources the part carries
/// merged without duplicates and a conflicting one kept or brought beside, and the whole Load one undo step with the GlobalIds kept.
/// </summary>
public sealed class PartLoadTests
{
    sealed class Recorder : EngineHub.Client
    {
        public readonly List<string> Got = [];
        public override Task SendBinary(byte[] frame) { lock (Got) Got.Add(BinaryFrame.HeaderText(frame)); return Task.CompletedTask; }
        public override Task SendText(string text) { lock (Got) Got.Add(text); return Task.CompletedTask; }
        protected override void Drop() { }
    }

    static Fixture F() => new(new ArchitectureModule(), new DraftingModule(), new StudioModule());
    static JsonArray J(params JsonNode?[] v) => new(v);
    static JsonObject O(params (string K, JsonNode? V)[] kv) { var o = new JsonObject(); foreach (var (k, v) in kv) o[k] = v; return o; }
    static double N(JsonNode? n) => double.Parse(n!.ToJsonString(), System.Globalization.CultureInfo.InvariantCulture);

    static int _id;
    static string Call(string method, JsonObject? p = null) => new JsonObject { ["id"] = ++_id, ["method"] = method, ["params"] = p ?? [] }.ToJsonString();
    static string X(string command, JsonObject args) => Call("doc.execute", O(("command", command), ("args", args)));
    static JsonElement Header(byte[]? frame) => BinaryFrame.Decode(frame!).Header.RootElement;
    static JsonNode Result(byte[]? frame)
    {
        var h = Header(frame);
        Assert.False(h.TryGetProperty("error", out var e) && e.ValueKind == JsonValueKind.String, h.ToString());
        return h.TryGetProperty("result", out var r) && r.ValueKind != JsonValueKind.Null ? JsonNode.Parse(r.GetRawText())! : new JsonObject();
    }

    /// <summary>A box W × D × 0.8 with a size Large, placed three times: one of its own width and depth, one of size Large, one plain.</summary>
    static (string Part, string A, string B, string C) Project(Fixture f, JsonObject? extra = null)
    {
        var def = O(
            ("params", J(O(("key", "W"), ("default", 1), ("min", 0.2)), O(("key", "D"), ("default", 0.5)), O(("key", "S"), ("default", 0)))),
            ("bodies", J(O(("name", "Body"), ("plane", "xy"), ("points", J(J(0, 0), J("W", 0), J("W", "D"), J(0, "D"))), ("depth", 0.8)))),
            ("sizes", J(O(("name", "Large"), ("values", O(("W", 3)))))));
        foreach (var (k, v) in extra ?? []) def[k] = v?.DeepClone();
        var part = (string)f.Run("studio.createPart", O(("name", "Box"), ("def", def)))!["id"]!;
        string Place(JsonObject? values, string? size, double x) => (string)f.Run("studio.placePart", O(("typeId", part), ("storeyId", f.Storey), ("at", J(x, 0)), ("values", values), ("size", size)))!["id"]!;
        return (part, Place(O(("W", 2), ("D", 0.6), ("S", 1)), null, 0), Place(null, "Large", 5), Place(null, null, 10));
    }

    static async Task<(EngineHub Hub, Recorder Project, Recorder Window, PartDocument Doc)> Open(Fixture f, string part, string? instance = null)
    {
        var hub = new EngineHub(f.Session, PackageFiles.Create(), null, null);
        var project = new Recorder { Window = true };
        var window = new Recorder { Window = true };
        hub.Add(project);
        hub.Add(window);
        var document = (string)Result(await hub.Handle(Call("part.open", O(("typeId", part), ("instanceId", instance))), project))["document"]!;
        Result(await hub.Handle(Call("session.bind", O(("document", document))), window));
        return (hub, project, window, hub.PartDocs.Get(document)!);
    }

    [Fact]
    public async Task A_renamed_parameter_carries_each_placed_parts_value_and_a_removed_one_drops_it_with_the_report_saying_so()
    {
        var f = F();
        var (part, a, b, c) = Project(f);
        var (hub, _, window, d) = await Open(f, part, a);
        var ids = f.Model.Entities.Select(e => e.Id).ToHashSet();
        // In the window: W renamed Width (twice over: W → Wd → Width), S (which nothing reads) removed.
        Result(await hub.Handle(X("studio.updatePartParam", O(("partId", d.InstanceId), ("key", "W"), ("changes", O(("newKey", "Wd"))))), window));
        Result(await hub.Handle(X("studio.updatePartParam", O(("partId", d.InstanceId), ("key", "Wd"), ("changes", O(("newKey", "Width"))))), window));
        Result(await hub.Handle(X("studio.removePartParam", O(("partId", d.InstanceId), ("key", "S"))), window));
        Assert.Equal(3, PartLoad.LogOf(d.Session.Model.Get(d.TypeId)).Count);

        // The preview: what Load would do, the project untouched.
        var before = f.Model.Get(a)!.Attrs.ToJsonString();
        var preview = Result(await hub.Handle(Call("part.loadPreview"), window));
        Assert.Equal(before, f.Model.Get(a)!.Attrs.ToJsonString());
        Assert.Null(preview["conflict"]);
        Assert.Equal(3, (int)preview["placed"]!);
        var carried = Assert.Single(preview["values"]!["carried"]!.AsArray());
        Assert.Equal(("W", "Width", 1), ((string)carried!["from"]!, (string)carried["to"]!, (int)carried["count"]!));
        var dropped = Assert.Single(preview["values"]!["dropped"]!.AsArray());
        Assert.Equal(("S", "removed", 1), ((string)dropped!["key"]!, (string)dropped["why"]!, (int)dropped["count"]!));
        Assert.True((bool)preview["lossy"]!);

        var loaded = Result(await hub.Handle(Call("part.load"), window));
        Assert.True((bool)loaded["loaded"]!);
        Assert.Equal(preview["values"]!.ToJsonString(), loaded["values"]!.ToJsonString());
        // a keeps its own width under the new name and its own depth; its S is gone; b keeps Large (whose W followed to Width in the size too).
        Assert.Equal(2, N(f.Model.Get(a)!.Attrs["values"]!["Width"]));
        Assert.Null(f.Model.Get(a)!.Attrs["values"]!["W"]);
        Assert.Null(f.Model.Get(a)!.Attrs["values"]!["S"]);
        Assert.Equal(0.6, N(f.Model.Get(a)!.Attrs["values"]!["D"]));
        Assert.Equal("Large", f.Model.Get(b)!.Str("size"));
        Assert.Null(f.Model.Get(c)!.Attrs["values"]);
        Assert.Equal(2 * 0.6 * 0.8, f.Session.Quantities(a).SelectMany(q => q.Quantities).Single(q => q.Name == "NetVolume").Value, 6);
        Assert.Equal(3 * 0.5 * 0.8, f.Session.Quantities(b).SelectMany(q => q.Quantities).Single(q => q.Name == "NetVolume").Value, 6);
        // No id gone, none new; one undo step brings everything back.
        Assert.Equal(ids, f.Model.Entities.Select(e => e.Id).ToHashSet());
        f.Session.Undo(f.Session.Author);
        Assert.Equal(before, f.Model.Get(a)!.Attrs.ToJsonString());
        Assert.Equal("W", (string)f.Model.Get(part)!.Attrs["def"]!["params"]![0]!["key"]!);
    }

    [Fact]
    public async Task A_rename_undone_in_the_window_after_a_load_is_taken_back_at_the_next_load()
    {
        var f = F();
        var (part, a, _, _) = Project(f);
        var (hub, _, window, d) = await Open(f, part, a);
        Result(await hub.Handle(X("studio.updatePartParam", O(("partId", d.InstanceId), ("key", "W"), ("changes", O(("newKey", "Width"))))), window));
        Assert.True((bool)Result(await hub.Handle(Call("part.load"), window))["loaded"]!);
        Assert.Equal(2, N(f.Model.Get(a)!.Attrs["values"]!["Width"]));
        // Loading again with nothing new sends nothing again.
        var again = Result(await hub.Handle(Call("part.loadPreview"), window));
        Assert.Empty(again["values"]!["carried"]!.AsArray());
        // Undone in the window: the next load renames the project's values back.
        Result(await hub.Handle(Call("doc.undo"), window));
        var back = Result(await hub.Handle(Call("part.load"), window));
        Assert.True((bool)back["loaded"]!);
        Assert.Equal(("Width", "W"), ((string)back["values"]!["carried"]![0]!["from"]!, (string)back["values"]!["carried"]![0]!["to"]!));
        Assert.Equal(2, N(f.Model.Get(a)!.Attrs["values"]!["W"]));
    }

    [Fact]
    public async Task A_renamed_size_follows_and_a_removed_one_lets_its_placed_parts_go_back_to_the_defaults()
    {
        var f = F();
        var (part, a, b, _) = Project(f);
        var c2 = (string)f.Run("studio.placePart", O(("typeId", part), ("storeyId", f.Storey), ("at", J(15, 0)), ("size", "Large"), ("values", O(("D", 0.7)))))!["id"]!;
        var (hub, _, window, d) = await Open(f, part, a);
        Result(await hub.Handle(X("studio.updatePartSize", O(("partId", d.InstanceId), ("name", "Large"), ("newName", "XL"))), window));
        var renamed = Result(await hub.Handle(Call("part.loadPreview"), window));
        Assert.Equal(2, (int)renamed["sizes"]!["renamed"]![0]!["count"]!);
        Assert.False((bool)renamed["lossy"]!);
        Result(await hub.Handle(X("studio.removePartSize", O(("partId", d.InstanceId), ("name", "XL"))), window));
        var preview = Result(await hub.Handle(Call("part.loadPreview"), window));
        // Renamed then removed: the placed parts that had Large let go of it, counted under its project name.
        var removed = Assert.Single(preview["sizes"]!["removed"]!.AsArray());
        Assert.Equal(("Large", 2), ((string)removed!["name"]!, (int)removed["count"]!));
        Assert.True((bool)preview["lossy"]!);
        Assert.True((bool)Result(await hub.Handle(Call("part.load"), window))["loaded"]!);
        // b back to the defaults (W 1); c2 keeps its own depth, takes the default width.
        Assert.Null(f.Model.Get(b)!.Str("size"));
        Assert.Equal(1 * 0.5 * 0.8, f.Session.Quantities(b).SelectMany(q => q.Quantities).Single(q => q.Name == "NetVolume").Value, 6);
        Assert.Null(f.Model.Get(c2)!.Str("size"));
        Assert.Equal(0.7, N(f.Model.Get(c2)!.Attrs["values"]!["D"]));
    }

    [Fact]
    public void A_placed_part_out_of_a_new_range_or_that_would_not_build_is_listed_and_the_preview_changes_nothing()
    {
        var f = F();
        var (part, a, _, _) = Project(f);
        var text = (string)f.Session.Query("studio.exportPart", O(("id", part)))!["text"]!;
        var file = JsonNode.Parse(text)!.AsObject();
        // W at most 1.5 now: a (W 2) and Large (W 3) out of it.
        file["def"]!["params"]![0]!["max"] = 1.5;
        var args = O(("text", file.ToJsonString()), ("typeId", part));
        var preview = f.Session.Query("studio.loadPartPreview", args.DeepClone().AsObject())!;
        Assert.Single(preview["outOfRange"]!.AsArray());
        Assert.Equal(a, (string)preview["outOfRange"]![0]!["id"]!);
        Assert.Equal(2, preview["notBuilding"]!.AsArray().Count);
        Assert.True((bool)preview["lossy"]!);
        Assert.Null(f.Model.Get(part)!.Attrs["def"]!["params"]![0]!["max"]);
        // Loaded all the same: kept, not clamped.
        f.Run("studio.loadPart", args);
        Assert.Equal(2, N(f.Model.Get(a)!.Attrs["values"]!["W"]));
    }

    [Fact]
    public void A_part_renamed_elsewhere_is_found_by_its_key_and_a_copy_has_a_key_of_its_own()
    {
        var f = F();
        var (part, a, _, _) = Project(f);
        var text = (string)f.Session.Query("studio.exportPart", O(("id", part)))!["text"]!;
        var file = JsonNode.Parse(text)!.AsObject();
        Assert.Equal(part, (string)file["key"]!);
        file["name"] = "Crate";
        file["def"]!["bodies"]![0]!["depth"] = 1;
        // No typeId: found by its key, renamed and updated in place.
        var loaded = f.Run("studio.loadPart", O(("text", file.ToJsonString())))!;
        Assert.False((bool)loaded["added"]!);
        Assert.Equal(part, (string)loaded["id"]!);
        Assert.Equal("Crate", f.Model.Get(part)!.Name);
        // The library's import matches by the key too: the file renamed once more updates the same part by default.
        file["name"] = "Chest";
        f.Run("library.import", O(("text", file.ToJsonString()), ("ext", "lapinpart")));
        Assert.Equal("Chest", f.Model.Get(part)!.Name);
        Assert.Single(f.Model.OfClass(Parts.TypeClass), e => Parts.DefOf(e) != null);
        // A duplicate is another part: its own key.
        var copy = (string)f.Run("studio.duplicatePart", O(("id", part)))!["id"]!;
        Assert.Equal(copy, Parts.KeyOf(f.Model.Get(copy)!));
        // Loaded as a new part: a new identity, no placed part changed.
        var asNew = f.Run("studio.loadPart", O(("text", file.ToJsonString()), ("asNew", true)))!;
        Assert.True((bool)asNew["added"]!);
        Assert.Equal((string)asNew["id"]!, (string)asNew["key"]!);
        Assert.Equal(part, f.Model.RelatingOf(a, IfcClass.RelDefinesByType)!.Id);
    }

    [Fact]
    public async Task The_resources_a_part_carries_come_back_without_duplicates()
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
        var file = JsonNode.Parse(text)!.AsObject();
        Assert.Contains(file["resources"]!["types"]!.AsArray(), t => (string)t!["ref"]! == type);
        Assert.Contains(file["resources"]!["resources"]!.AsArray(), t => (string)t!["name"]! == "Brick");
        var counts = f.Model.Entities.GroupBy(e => e.Class).ToDictionary(g => g.Key, g => g.Count());
        var (hub, _, window, d) = await Open(f, part, placed);
        var h = d.Session.Model.Get(d.TypeId)!.Attrs["def"]!.DeepClone().AsObject();
        h["params"]![0]!["default"] = 2;
        Result(await hub.Handle(X("studio.updatePart", O(("id", d.TypeId), ("def", h))), window));
        var preview = Result(await hub.Handle(Call("part.loadPreview"), window));
        Assert.Empty(preview["resources"]!["conflicts"]!.AsArray());
        Assert.Empty(preview["resources"]!["added"]!.AsArray());
        Assert.True((bool)Result(await hub.Handle(Call("part.load"), window))["loaded"]!);
        Assert.Equal(counts, f.Model.Entities.GroupBy(e => e.Class).ToDictionary(g => g.Key, g => g.Count()));
        Assert.Equal(type, f.Model.RelatingOf(wall, IfcClass.RelDefinesByType)!.Id);
        // Into another project that lacks them: made there, the member naming them.
        var g = F();
        g.Run("studio.loadPart", O(("text", text)));
        var brought = g.Model.OfClass(IfcClass.WallType).Single(e => e.Name == "Brick 300");
        Assert.Contains(g.Model.OfClass(IfcClass.Material), m => m.Name == "Brick");
        var loadedPart = g.Model.OfClass(Parts.TypeClass).Single(e => e.Name == "Bay");
        Assert.Equal(brought.Id, (string)PartMembers.MembersOf(Parts.DefOf(loadedPart)!)[0]!["type"]!);
    }

    [Fact]
    public void A_conflicting_material_is_reported_and_kept_as_the_projects_or_brought_beside_when_chosen()
    {
        var f = F();
        f.Run("material.create", O(("name", "Oak"), ("color", "#a07040")));
        var part = (string)f.Run("studio.createPart", O(("name", "Shelf"), ("def", O(
            ("params", J(O(("key", "W"), ("default", 1)))),
            ("bodies", J(O(("name", "Board"), ("plane", "xy"), ("points", J(J(0, 0), J("W", 0), J("W", 0.3), J(0, 0.3))), ("depth", 0.02), ("material", "Oak"))))))))!["id"]!;
        var text = (string)f.Session.Query("studio.exportPart", O(("id", part)))!["text"]!;
        var file = JsonNode.Parse(text)!.AsObject();
        var oak = file["resources"]!["resources"]!.AsArray().Single(r => (string)r!["name"]! == "Oak")!;
        oak["attrs"]!["color"] = "#c0a080";
        var args = O(("text", file.ToJsonString()), ("typeId", part));
        var preview = f.Session.Query("studio.loadPartPreview", args.DeepClone().AsObject())!;
        var conflict = Assert.Single(preview["resources"]!["conflicts"]!.AsArray());
        Assert.Equal(("material:Oak", "keep"), ((string)conflict!["key"]!, (string)conflict["choice"]!));
        Assert.True((bool)preview["lossy"]!);
        // Kept (the default): the project's Oak, nothing made.
        f.Run("studio.loadPart", args.DeepClone().AsObject());
        Assert.Single(f.Model.OfClass(IfcClass.Material), m => m.Name.StartsWith("Oak", StringComparison.Ordinal));
        // Brought beside: „Oak (2)”, and the board names it.
        var renamed = args.DeepClone().AsObject();
        renamed["resources"] = O(("material:Oak", "rename"));
        f.Run("studio.loadPart", renamed);
        Assert.Contains(f.Model.OfClass(IfcClass.Material), m => m.Name == "Oak (2)");
        Assert.Equal("Oak (2)", (string)Parts.DefOf(f.Model.Get(part))!["bodies"]![0]!["material"]!);
    }

    [Fact]
    public async Task A_conflict_comes_with_the_preview_and_the_report_reaches_the_projects_window()
    {
        var f = F();
        var (part, a, _, _) = Project(f);
        var (hub, project, window, d) = await Open(f, part, a);
        Result(await hub.Handle(X("studio.updatePartParam", O(("partId", d.InstanceId), ("key", "W"), ("changes", O(("newKey", "Width"))))), window));
        var mine = f.Model.Get(part)!.Attrs["def"]!.DeepClone().AsObject();
        mine["bodies"]![0]!["depth"] = 2;
        f.Run("studio.updatePart", O(("id", part), ("def", mine)));
        var asked = Result(await hub.Handle(Call("part.load"), window));
        Assert.Equal("changed", (string)asked["conflict"]!);
        Assert.Equal(1, (int)asked["preview"]!["values"]!["carried"]![0]!["count"]!);
        Assert.Equal("changed", (string)Result(await hub.Handle(Call("part.loadPreview"), window))["conflict"]!);
        Assert.True((bool)Result(await hub.Handle(Call("part.load", O(("choice", "overwrite"))), window))["loaded"]!);
        Assert.Equal(2, N(f.Model.Get(a)!.Attrs["values"]!["Width"]));
        await project.Flushed();
        lock (project.Got) Assert.Contains(project.Got, g => g.Contains("\"part.loaded\"", StringComparison.Ordinal));
    }
}
