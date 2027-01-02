using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using Lapin.Architecture;
using Lapin.Drafting;
using Lapin.Host;
using Lapin.Ifc;
using Lapin.Model;
using Lapin.Platform;
using Lapin.Protocol;
using Lapin.Studio;

namespace Lapin.Engine.Tests;

/// <summary>
/// One editor, no templates (docs/plan-parts-editor-window.md §4.4, stage P5): a part's IFC class and predefined type chosen in the editor
/// (<c>studio.setPartClass</c>, one undo step), its category following the class (<c>studio.partClass</c>), the predefined type written
/// on every placed part's export, a class chosen in the window reaching the project's placed parts on Load with their GlobalIds kept,
/// and New part opening a part document on a new part with the project untouched until Load.
/// </summary>
public sealed class PartClassTests
{
    sealed class Recorder : EngineHub.Client
    {
        public override Task SendBinary(byte[] frame) => Task.CompletedTask;
        public override Task SendText(string text) => Task.CompletedTask;
        protected override void Drop() { }
    }

    static Fixture F() => new(new ArchitectureModule(), new DraftingModule(), new StudioModule());
    static JsonArray J(params JsonNode?[] v) => new(v);
    static JsonObject O(params (string K, JsonNode? V)[] kv) { var o = new JsonObject(); foreach (var (k, v) in kv) o[k] = v; return o; }

    static int _id;
    static string Call(string method, JsonObject? p = null) => new JsonObject { ["id"] = ++_id, ["method"] = method, ["params"] = p ?? [] }.ToJsonString();
    static string X(string command, JsonObject args) => Call("doc.execute", O(("command", command), ("args", args)));
    static JsonNode Result(byte[]? frame)
    {
        var h = BinaryFrame.Decode(frame!).Header.RootElement;
        Assert.False(h.TryGetProperty("error", out var e) && e.ValueKind == JsonValueKind.String, h.ToString());
        return h.TryGetProperty("result", out var r) && r.ValueKind != JsonValueKind.Null ? JsonNode.Parse(r.GetRawText())! : new JsonObject();
    }
    static string? Error(byte[]? frame) => BinaryFrame.Decode(frame!).Header.RootElement.TryGetProperty("error", out var e) && e.ValueKind == JsonValueKind.String ? e.GetString() : null;

    /// <summary>New part's box, as the interface's blankFamily gives it.</summary>
    static JsonObject Blank() => O(
        ("ifcClass", "IfcBuildingElementProxy"),
        ("params", J(O(("key", "W"), ("default", 1)), O(("key", "D"), ("default", 0.5)), O(("key", "H"), ("default", 0.8)))),
        ("bodies", J(O(("name", "Body"), ("plane", "xy"), ("points", J(J(0, 0), J("W", 0), J("W", "D"), J(0, "D"))), ("depth", "H")))));

    static (string Part, string A, string B) Project(Fixture f)
    {
        var part = (string)f.Run("studio.createPart", O(("name", "Post"), ("def", Blank())))!["id"]!;
        string Place(double x) => (string)f.Run("studio.placePart", O(("typeId", part), ("storeyId", f.Storey), ("at", J(x, 0))))!["id"]!;
        return (part, Place(0), Place(3));
    }

    static string Ifc(Fixture f)
    {
        using var ms = new MemoryStream();
        IfcExport.Write(f.Session, ms, "parts.ifc", new IfcExportOptions());
        return Encoding.UTF8.GetString(ms.ToArray());
    }

    static JsonObject Def(Fixture f, string part) => (JsonObject)f.Model.Get(part)!.Attrs["def"]!;

    [Fact]
    public void The_class_and_predefined_type_are_chosen_one_step_each_and_every_placed_part_is_written_so()
    {
        var f = F();
        var (part, a, b) = Project(f);
        var info = f.Session.Query("studio.partClass", O(("id", a)))!;
        Assert.Equal("IfcBuildingElementProxy", (string?)info["ifcClass"]);
        Assert.Equal("other", (string?)info["category"]);
        Assert.Contains("ELEMENT", ((JsonArray)info["predefinedTypes"]!).Select(x => (string?)x));

        f.Run("studio.setPartClass", O(("id", part), ("ifcClass", "IfcColumn")));
        f.Run("studio.setPartClass", O(("id", a), ("predefinedType", "pilaster")));
        Assert.Equal("IfcColumn", (string?)Def(f, part)["ifcClass"]);
        Assert.Equal("PILASTER", (string?)Def(f, part)["predefinedType"]);
        info = f.Session.Query("studio.partClass", O(("id", part)))!;
        Assert.Equal("columns", (string?)info["category"]);
        Assert.Equal(["COLUMN", "PIERSTEM", "PIERSTEM_SEGMENT", "PILASTER", "STANDCOLUMN", "USERDEFINED", "NOTDEFINED"],
            ((JsonArray)info["predefinedTypes"]!).Select(x => (string)x!).Where(x => x is "COLUMN" or "PIERSTEM" or "PIERSTEM_SEGMENT" or "PILASTER" or "STANDCOLUMN" or "USERDEFINED" or "NOTDEFINED").ToArray());
        foreach (var id in new[] { a, b }) Assert.Equal("IfcColumn", f.Model.Get(id)!.Str("exportAs"));
        var text = Ifc(f);
        Assert.Equal(2, text.Split('\n').Count(l => l.Contains("=IFCCOLUMN(") && l.Contains(".PILASTER.")));
        Assert.Contains(text.Split('\n'), l => l.Contains("=IFCCOLUMNTYPE(") && l.Contains(".PILASTER."));

        // A predefined type the class does not have is refused, naming those it has.
        var ex = Assert.Throws<CommandException>(() => f.Run("studio.setPartClass", O(("id", part), ("predefinedType", "GATE"))));
        Assert.Contains("PILASTER", ex.Message);
        // Each change one undo step: undone, the predefined type goes, then the class.
        f.Session.Undo(f.Session.Author);
        Assert.Null(Def(f, part)["predefinedType"]);
        Assert.Equal("IfcColumn", (string?)Def(f, part)["ifcClass"]);
        f.Session.Undo(f.Session.Author);
        Assert.Equal("IfcBuildingElementProxy", (string?)Def(f, part)["ifcClass"]);
        Assert.Null(f.Model.Get(a)!.Str("exportAs"));
    }

    [Fact]
    public void A_class_whose_predefined_types_do_not_hold_the_parts_drops_it_and_a_null_takes_it_away()
    {
        var f = F();
        var (part, _, _) = Project(f);
        f.Run("studio.setPartClass", O(("id", part), ("ifcClass", "IfcDoor"), ("predefinedType", "GATE")));
        Assert.Equal("doors", (string?)f.Session.Query("studio.partClass", O(("id", part)))!["category"]);
        var r = f.Run("studio.setPartClass", O(("id", part), ("ifcClass", "IfcFurnishingElement")))!;
        Assert.Equal("GATE", (string?)r["dropped"]);
        Assert.Null(Def(f, part)["predefinedType"]);
        Assert.Equal("furniture", (string?)f.Session.Query("studio.partClass", O(("id", part)))!["category"]);
        // Furniture has no PredefinedType in IFC4: none offered.
        Assert.Empty((JsonArray)f.Session.Query("studio.partClass", O(("id", part)))!["predefinedTypes"]!);
        f.Run("studio.setPartClass", O(("id", part), ("ifcClass", "IfcBuildingElementProxy"), ("predefinedType", "ELEMENT")));
        f.Run("studio.setPartClass", O(("id", part), ("predefinedType", null)));
        Assert.Null(Def(f, part)["predefinedType"]);
        // The .lapinpart carries it, and a part file brought in keeps it.
        f.Run("studio.setPartClass", O(("id", part), ("predefinedType", "PROVISIONFORVOID")));
        var file = (string)f.Session.Query("studio.exportPart", O(("id", part)))!["text"]!;
        var g = F();
        var id = (string)g.Run("library.import", O(("text", file), ("ext", "lapinpart")))!["id"]!;
        Assert.Equal("PROVISIONFORVOID", (string?)Def(g, id)["predefinedType"]);
    }

    [Fact]
    public async Task A_class_changed_in_the_window_reaches_the_placed_parts_on_Load_with_their_GlobalIds_kept()
    {
        var f = F();
        var (part, a, b) = Project(f);
        var hub = new EngineHub(f.Session, PackageFiles.Create(), null, null);
        var project = new Recorder { Window = true };
        var window = new Recorder { Window = true };
        hub.Add(project);
        hub.Add(window);
        var document = (string)Result(await hub.Handle(Call("part.open", O(("typeId", part), ("instanceId", a))), project))["document"]!;
        Result(await hub.Handle(Call("session.bind", O(("document", document))), window));
        var d = hub.PartDocs.Get(document)!;
        var ids = f.Model.Entities.Select(e => e.Id).ToHashSet();

        Result(await hub.Handle(X("studio.setPartClass", O(("id", d.InstanceId), ("ifcClass", "IfcColumn"), ("predefinedType", "COLUMN"))), window));
        // The project does not see it before Load.
        Assert.Equal("IfcBuildingElementProxy", (string?)Def(f, part)["ifcClass"]);
        Assert.Null(f.Model.Get(a)!.Str("exportAs"));
        Assert.True(d.Changed);

        var loaded = Result(await hub.Handle(Call("part.load"), window));
        Assert.True((bool)loaded["loaded"]!);
        Assert.Equal(part, (string?)loaded["id"]);
        Assert.Equal("IfcColumn", (string?)Def(f, part)["ifcClass"]);
        Assert.Equal("COLUMN", (string?)Def(f, part)["predefinedType"]);
        foreach (var id in new[] { a, b }) Assert.Equal("IfcColumn", f.Model.Get(id)!.Str("exportAs"));
        // The same elements (GlobalIds kept), none added or gone.
        Assert.Equal(ids, f.Model.Entities.Select(e => e.Id).ToHashSet());
        Assert.Equal(2, Ifc(f).Split('\n').Count(l => l.Contains("=IFCCOLUMN(") && l.Contains(".COLUMN.")));
        // One undo step of the project takes it all back.
        Result(await hub.Handle(Call("doc.undo"), project));
        Assert.Equal("IfcBuildingElementProxy", (string?)Def(f, part)["ifcClass"]);
        Assert.Null(f.Model.Get(a)!.Str("exportAs"));
    }

    [Fact]
    public async Task New_part_opens_a_part_document_on_a_new_part_and_the_project_has_it_only_once_loaded()
    {
        var f = F();
        var hub = new EngineHub(f.Session, PackageFiles.Create(), null, null);
        var project = new Recorder { Window = true };
        var window = new Recorder { Window = true };
        hub.Add(project);
        hub.Add(window);
        // A project started in the main window (Load waits for one: stage P6).
        f.Session.New(plain: true);
        var before = f.Model.Entities.Select(e => e.Id).ToHashSet();
        var canUndo = f.Session.Snapshot().State.CanUndo;

        var opened = Result(await hub.Handle(Call("part.open", O(("new", O(("name", "Lamp"), ("def", Blank()))))), project));
        var document = (string)opened["document"]!;
        Assert.Equal("Lamp", (string?)opened["name"]);
        Assert.Null((string?)opened["sourceTypeId"]);
        // The project untouched: no part, no undo step.
        Assert.Equal(before, f.Model.Entities.Select(e => e.Id).ToHashSet());
        Assert.Equal(canUndo, f.Session.Snapshot().State.CanUndo);

        Result(await hub.Handle(Call("session.bind", O(("document", document))), window));
        var d = hub.PartDocs.Get(document)!;
        // The document holds the part, placed once, its box built; its undo history empty.
        Assert.Equal("Lamp", d.Session.Model.Get(d.TypeId)!.Name);
        Assert.False(d.Session.Snapshot().State.CanUndo);
        Assert.False(d.Changed);
        Result(await hub.Handle(X("studio.setPartClass", O(("id", d.TypeId), ("ifcClass", "IfcLightFixture"))), window));

        var loaded = Result(await hub.Handle(Call("part.load"), window));
        Assert.True((bool)loaded["added"]!);
        var id = (string)loaded["id"]!;
        Assert.Equal("Lamp", f.Model.Get(id)!.Name);
        Assert.Equal("IfcLightFixture", (string?)Def(f, id)["ifcClass"]);
        Assert.Equal(id, d.SourceTypeId);
        // Loaded again after another change: the same part updated, not a second one.
        Result(await hub.Handle(X("studio.setPartClass", O(("id", d.TypeId), ("ifcClass", "IfcFurnishingElement"))), window));
        var again = Result(await hub.Handle(Call("part.load"), window));
        Assert.False((bool)again["added"]!);
        Assert.Equal(id, (string?)again["id"]);
        Assert.Single(f.Model.OfClass(Parts.TypeClass), e => e.Name == "Lamp");
        Assert.Equal("IfcFurnishingElement", (string?)Def(f, id)["ifcClass"]);
        // A new part that is not a {name, def} is refused.
        Assert.NotNull(Error(await hub.Handle(Call("part.open", O(("new", O(("name", "X"))))), project)));
    }
}
