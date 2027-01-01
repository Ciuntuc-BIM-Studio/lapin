using System.Text.Json;
using System.Text.Json.Nodes;
using Lapin.Architecture;
using Lapin.Drafting;
using Lapin.Geometry;
using Lapin.Host;
using Lapin.Model;
using Lapin.Platform;
using Lapin.Protocol;
using Lapin.Studio;

namespace Lapin.Engine.Tests;

/// <summary>
/// The Parts editor window's stage P2 (docs/plan-parts-editor-window.md §4.2): a part's own reference planes (<c>def.planes</c>), bodies
/// and sketches standing on them, dimensions between planes labelled with parameters (Revit's family planes), and the part document's
/// views: its planes as reference plane views bound to the definition both ways, and the elevations of Revit's family templates.
/// </summary>
public sealed class PartPlanesTests
{
    static Fixture F() => new(new ArchitectureModule(), new DraftingModule(), new StudioModule());
    static JsonArray J(params JsonNode?[] v) => new(v);
    static JsonObject O(params (string K, JsonNode? V)[] kv) { var o = new JsonObject(); foreach (var (k, v) in kv) o[k] = v; return o; }

    /// <summary>A shelf 0.8 × 0.3 whose board lies on the plane "Top", H over the level, and a side standing on the plane "Right".</summary>
    static string Shelf(Fixture f) => (string)f.Run("studio.createPart", O(("name", "Shelf"), ("def", O(
        ("params", J(O(("key", "H"), ("default", 0.5)))),
        ("planes", J(O(("name", "Top"), ("plane", "xy"), ("offset", "H")), O(("name", "Right"), ("plane", "yz"), ("offset", 0.8)))),
        ("bodies", J(
            O(("name", "Board"), ("plane", "Top"), ("points", J(J(0, 0), J(0.8, 0), J(0.8, 0.3), J(0, 0.3))), ("depth", 0.02)),
            O(("name", "Side"), ("plane", "Right"), ("points", J(J(0, 0), J(0.3, 0), J(0.3, 0.5), J(0, 0.5))), ("depth", -0.02))))))))!["id"]!;

    static JsonObject Def(IModelView m, string part) => Parts.DefOf(m.Get(part))!;
    static (Vec3 Min, Vec3 Max) BoundsOf(JsonObject def, string body, JsonObject? own = null)
    {
        var solid = Parts.Bodies(def, Parts.Values(def, own)).Single(b => b.Name == body).Solid;
        return Measure.Bounds(solid)!.Value;
    }

    [Fact]
    public void A_body_on_a_named_plane_stands_where_the_plane_is_and_moves_with_its_parameter()
    {
        var f = F();
        var part = Shelf(f);
        var (min, max) = BoundsOf(Def(f.Model, part), "Board");
        Assert.Equal(0.5, min.Z, 9);
        Assert.Equal(0.52, max.Z, 9);
        // The side stands on Right (x = 0.8), pushed back towards the origin.
        var side = BoundsOf(Def(f.Model, part), "Side");
        Assert.Equal(0.78, side.Min.X, 9);
        Assert.Equal(0.8, side.Max.X, 9);
        // H changed: the board goes up with its plane; the definition still names the plane.
        f.Run("studio.updatePartParam", O(("partId", part), ("key", "H"), ("changes", O(("default", 0.9)))));
        Assert.Equal(0.9, BoundsOf(Def(f.Model, part), "Board").Min.Z, 9);
        Assert.Equal("Top", (string)Def(f.Model, part)["bodies"]![0]!["plane"]!);
        // A plane nobody has is refused, naming the ones there are.
        var bad = Def(f.Model, part).DeepClone().AsObject();
        bad["bodies"]![0]!["plane"] = "Bottom";
        var e = Assert.Throws<CommandException>(() => f.Run("studio.updatePart", O(("id", part), ("def", bad))));
        Assert.Contains("„Top”", e.Message);
    }

    [Fact]
    public void A_sketch_on_a_named_plane_is_drawn_on_it()
    {
        var f = F();
        var part = Shelf(f);
        var s = (string)f.Run("studio.addPartSketch", O(("partId", part), ("plane", "Top"), ("name", "Shelf top")))!["id"]!;
        var sk = PartSketches.Find(Def(f.Model, part), s)!;
        Assert.Equal("Top", (string)sk["plane"]!);
        Assert.Equal(0.5, PartPlanes.Place(Def(f.Model, part), sk, Parts.Values(Def(f.Model, part), null), "sketch").Off.Z, 9);
        // Moved onto the origin plane, back on the level.
        f.Run("studio.updatePartSketch", O(("partId", part), ("sketchId", s), ("plane", "xy")));
        Assert.Equal(0, PartPlanes.Place(Def(f.Model, part), PartSketches.Find(Def(f.Model, part), s)!, Parts.Values(Def(f.Model, part), null), "sketch").Off.Z, 9);
    }

    [Fact]
    public void A_dimension_between_two_planes_labelled_with_a_parameter_drives_the_plane_and_what_stands_on_it()
    {
        var f = F();
        var part = Shelf(f);
        f.Run("studio.addPartPlane", O(("partId", part), ("name", "Left"), ("plane", "yz"), ("offset", 0.1)));
        // Left → Right labelled W: W made (0.7, the distance now), Right measured from Left by it.
        var r = f.Run("studio.labelPartPlanes", O(("partId", part), ("from", "Left"), ("to", "Right"), ("param", "W"), ("create", true)))!;
        Assert.Equal("W", (string)r["formula"]!);
        var def = Def(f.Model, part);
        Assert.Equal(0.7, def["params"]!.AsArray().OfType<JsonObject>().Single(p => (string?)p["key"] == "W")["default"]!.GetValue<double>(), 9);
        var right = PartPlanes.Find(def, "Right")!;
        Assert.Equal("W", (string)right["offset"]!);
        Assert.Equal("Left", (string)right["from"]!);
        Assert.Equal(0.8, BoundsOf(def, "Side").Max.X, 9);
        // W = 1.2: Right at 1.3, the side with it.
        f.Run("studio.updatePartParam", O(("partId", part), ("key", "W"), ("changes", O(("default", 1.2)))));
        Assert.Equal(1.3, BoundsOf(Def(f.Model, part), "Side").Max.X, 9);
        // Left moved: Right follows it (measured from it).
        f.Run("studio.updatePartPlane", O(("partId", part), ("name", "Left"), ("offset", 0.3)));
        Assert.Equal(1.5, BoundsOf(Def(f.Model, part), "Side").Max.X, 9);
        // A labelled plane is not moved by a number: its parameter moves it.
        var e = Assert.Throws<CommandException>(() => f.Run("studio.updatePartPlane", O(("partId", part), ("name", "Right"), ("offset", 2))));
        Assert.Contains("W", e.Message);
        // Unlabelled, it stays where W had it, a number now.
        f.Run("studio.unlabelPartPlane", O(("partId", part), ("name", "Right")));
        Assert.Equal(1.2, Def(f.Model, part)["planes"]!.AsArray().OfType<JsonObject>().Single(p => (string?)p["name"] == "Right")["offset"]!.GetValue<double>(), 9);
        Assert.Equal(1.5, BoundsOf(Def(f.Model, part), "Side").Max.X, 9);
        // Labelled the other way round: refused, it would be a ring.
        f.Run("studio.labelPartPlanes", O(("partId", part), ("from", "Left"), ("to", "Right"), ("param", "W")));
        Assert.Throws<CommandException>(() => f.Run("studio.labelPartPlanes", O(("partId", part), ("from", "Right"), ("to", "Left"), ("param", "W"))));
        // Not parallel: refused.
        Assert.Throws<CommandException>(() => f.Run("studio.labelPartPlanes", O(("partId", part), ("from", "Top"), ("to", "Right"), ("param", "W"))));
    }

    [Fact]
    public void Planes_are_renamed_locked_and_removed_as_Revit_keeps_them()
    {
        var f = F();
        var part = Shelf(f);
        var id = (string)PartPlanes.Find(Def(f.Model, part), "Top")!["id"]!;
        // Renamed: the board stands on it under its new name, its id kept.
        f.Run("studio.updatePartPlane", O(("partId", part), ("name", "Top"), ("rename", "Shelf level")));
        Assert.Equal("Shelf level", (string)Def(f.Model, part)["bodies"]![0]!["plane"]!);
        Assert.Equal(id, (string)PartPlanes.Find(Def(f.Model, part), "Shelf level")!["id"]!);
        // Locked: not moved, not removed; unlocked, moved.
        f.Run("studio.updatePartPlane", O(("partId", part), ("name", "Right"), ("locked", true)));
        Assert.Contains("locked", Assert.Throws<CommandException>(() => f.Run("studio.updatePartPlane", O(("partId", part), ("name", "Right"), ("offset", 1)))).Message);
        Assert.Contains("locked", Assert.Throws<CommandException>(() => f.Run("studio.removePartPlane", O(("partId", part), ("name", "Right")))).Message);
        f.Run("studio.updatePartPlane", O(("partId", part), ("name", "Right"), ("locked", false)));
        // Still holding the side: not removed, naming it.
        Assert.Contains("Side", Assert.Throws<CommandException>(() => f.Run("studio.removePartPlane", O(("partId", part), ("name", "Right")))).Message);
        var extra = (string)f.Run("studio.addPartPlane", O(("partId", part), ("plane", "xz"), ("offset", 0.3)))!["name"]!;
        Assert.Equal("Plane Y1", extra);
        f.Run("studio.removePartPlane", O(("partId", part), ("name", extra)));
        Assert.Null(PartPlanes.Find(Def(f.Model, part), extra));
        // An origin plane's name is not a plane's.
        Assert.Throws<CommandException>(() => f.Run("studio.addPartPlane", O(("partId", part), ("name", "Ref. Level"), ("plane", "xy"))));
        // A part saved before has no planes, and builds as it did (no upgrade).
        var plain = (string)f.Run("studio.createPart", O(("name", "Box"), ("def", O(("bodies", J(O(("plane", "xy"), ("points", J(J(0, 0), J(1, 0), J(1, 1), J(0, 1))), ("depth", 1))))))))!["id"]!;
        Assert.Null(Def(f.Model, plain)["planes"]);
    }

    // ------------------------------------------------------------ in the part document

    static int _id;
    static string Call(string method, JsonObject? p = null) => new JsonObject { ["id"] = ++_id, ["method"] = method, ["params"] = p ?? [] }.ToJsonString();
    static string X(string command, JsonObject args) => Call("doc.execute", O(("command", command), ("args", args)));
    static JsonElement Header(byte[]? frame) => BinaryFrame.Decode(frame!).Header.RootElement;
    static string? Error(byte[]? frame) => Header(frame).TryGetProperty("error", out var e) && e.ValueKind == JsonValueKind.String ? e.GetString() : null;

    sealed class Quiet : EngineHub.Client
    {
        public override Task SendBinary(byte[] frame) => Task.CompletedTask;
        public override Task SendText(string text) => Task.CompletedTask;
        protected override void Drop() { }
    }

    static async Task<(EngineHub Hub, EngineHub.Client Window, PartDocument Doc)> Open(Fixture f, string part)
    {
        var hub = new EngineHub(f.Session, PackageFiles.Create(), null, null);
        var project = new Quiet { Window = true };
        var window = new Quiet { Window = true };
        hub.Add(project);
        hub.Add(window);
        var opened = JsonNode.Parse(Header(await hub.Handle(Call("part.open", O(("typeId", part))), project)).GetProperty("result").GetRawText())!;
        var document = (string)opened["document"]!;
        Assert.Null(Error(await hub.Handle(Call("session.bind", O(("document", document))), window)));
        return (hub, window, hub.PartDocs.Get(document)!);
    }

    static Entity PlaneView(IModelView m, string name) => m.OfClass(Views.Class).Single(v => v.Str("kind") == RefPlanes.Kind && v.Name == name);

    [Fact]
    public async Task The_part_document_shows_its_planes_as_reference_planes_and_its_template_views()
    {
        var f = F();
        var part = Shelf(f);
        f.Run("studio.addPartPlane", O(("partId", part), ("name", "Left"), ("plane", "yz"), ("offset", 0)));
        f.Run("studio.labelPartPlanes", O(("partId", part), ("from", "Left"), ("to", "Right"), ("param", "W"), ("create", true)));
        var (hub, window, d) = await Open(f, part);
        var m = d.Session.Model;
        // Its views: the elevations of Revit's family templates; Ref. Level is its storey's plan.
        var elevations = m.OfClass(Views.Class).Where(v => v.Str("kind") == "elevation").Select(v => v.Name).ToList();
        Assert.Equal(["Front", "Right", "Back", "Left"], elevations);
        // Its planes: the three origin planes, locked, and the part's, where the definition has them.
        Assert.True(Pins.Is(PlaneView(m, "Ref. Level")));
        Assert.True(Pins.Is(PlaneView(m, "Center (Left/Right)")));
        Assert.Equal(0.5, PlaneView(m, "Top").Num("z"), 9);
        Assert.Equal(0.8, PlaneView(m, "Right").Num("x"), 9);
        // The labelled dimension Left → Right is drawn in the Front elevation, labelled W.
        var front = m.OfClass(Views.Class).Single(v => v.Name == "Front");
        var drawing = d.Session.Query("view.drawing", O(("id", front.Id)))!.ToJsonString();
        Assert.Contains("\"W\"", drawing);
        // Nothing of this reached the project: no plane view, no mark.
        Assert.DoesNotContain(f.Model.OfClass(Views.Class), v => v.Str(PartPlaneViews.PlaneKey) != null);
        Assert.Null(f.Model.OfClass(IfcClass.Project).Single().Attrs[PartPlaneViews.DocKey]);
        // W changed in the document: the Right plane's view moves with it, its id kept.
        var rightId = PlaneView(m, "Right").Id;
        Assert.Null(Error(await hub.Handle(X("studio.updatePartParam", O(("partId", d.TypeId), ("key", "W"), ("changes", O(("default", 1.1))))), window)));
        Assert.Equal(1.1, m.Get(rightId)!.Num("x"), 9);
        // The Top plane's view moved by hand (view.movePlane) moves the plane, the board with it: one undo step for both.
        var top = PlaneView(m, "Top");
        // Top stands at H (a labelled dimension): moved by hand, refused, naming H, and nothing moved.
        Assert.Contains("H", Error(await hub.Handle(X("view.movePlane", O(("id", top.Id), ("along", 0.25))), window)));
        var def = Parts.DefOf(m.Get(d.TypeId))!;
        Assert.Equal("H", (string)PartPlanes.Find(def, "Top")!["offset"]!);
        Assert.Equal(0.5, m.Get(top.Id)!.Num("z"), 9);
        // An unlabelled plane moves: Left by 0.2, Right (measured from it) with it.
        var left = PlaneView(m, "Left");
        Assert.Null(Error(await hub.Handle(X("view.movePlane", O(("id", left.Id), ("along", 0.2))), window)));
        def = Parts.DefOf(m.Get(d.TypeId))!;
        Assert.Equal(0.2, PartPlanes.Find(def, "Left")!["offset"]!.GetValue<double>(), 9);
        Assert.Equal(1.3, m.Get(rightId)!.Num("x"), 9);
        Assert.Null(Error(await hub.Handle(Call("doc.undo"), window)));
        Assert.Equal(0, Parts.DefOf(m.Get(d.TypeId))!["planes"]!.AsArray().OfType<JsonObject>().Single(p => (string?)p["name"] == "Left")["offset"]!.GetValue<double>(), 9);
        Assert.Equal(1.1, m.Get(rightId)!.Num("x"), 9);
        // Renamed and pinned as any element: the plane renamed (the board's plane with it), locked.
        Assert.Null(Error(await hub.Handle(X("element.rename", O(("id", left.Id), ("name", "Side L"))), window)));
        Assert.Equal("Side L", (string)PartPlanes.Find(Parts.DefOf(m.Get(d.TypeId)), "Right")!["from"]!);
        Assert.Null(Error(await hub.Handle(X("element.pin", O(("ids", J(left.Id)))), window)));
        Assert.True(PartPlanes.Find(Parts.DefOf(m.Get(d.TypeId)), "Side L")!["locked"]!.GetValue<bool>());
        Assert.NotNull(Error(await hub.Handle(X("view.movePlane", O(("id", left.Id), ("along", 0.1))), window)));
        // An origin plane stays: not moved, not deleted.
        var level = PlaneView(m, "Ref. Level");
        Assert.NotNull(Error(await hub.Handle(X("view.movePlane", O(("id", level.Id), ("along", 0.1))), window)));
        Assert.NotNull(Error(await hub.Handle(X("element.delete", O(("ids", J(level.Id)))), window)));
        // A plane added by command gets its view; removed, the view goes.
        Assert.Null(Error(await hub.Handle(X("studio.addPartPlane", O(("partId", d.TypeId), ("name", "Back"), ("plane", "xz"), ("offset", 0.3))), window)));
        Assert.Equal(0.3, PlaneView(m, "Back").Num("y"), 9);
        Assert.Null(Error(await hub.Handle(X("studio.removePartPlane", O(("partId", d.TypeId), ("name", "Back"))), window)));
        Assert.DoesNotContain(m.OfClass(Views.Class), v => v.Name == "Back" && v.Str("kind") == RefPlanes.Kind);
        // Loaded into the project, the part's planes go with its definition; the project gets no plane view.
        Assert.Null(Error(await hub.Handle(Call("part.load"), window)));
        Assert.Equal(["Top", "Right", "Side L"], PartPlanes.PlanesOf(Parts.DefOf(f.Model.Get(part))).OfType<JsonObject>().Select(p => (string)p["name"]!));
        Assert.DoesNotContain(f.Model.OfClass(Views.Class), v => v.Str(PartPlaneViews.PlaneKey) != null);
    }
}
