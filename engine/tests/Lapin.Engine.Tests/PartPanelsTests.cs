using System.Text.Json.Nodes;
using Lapin.Architecture;
using Lapin.Drafting;
using Lapin.Geometry;
using Lapin.Model;
using Lapin.Platform;
using Lapin.Studio;

namespace Lapin.Engine.Tests;

/// <summary>
/// Driving bodies and panels from their faces (decisions 3180–3184, docs/plan-studio-furniture-panels.md, forum topics 491 and 493):
/// a carcass 600 × 560 × 720 dressed with 18 mm panels that follow the driving box, butt joints from the panels' limits, shifts,
/// insets, the alignment, the fallback when a face is gone, and the faces picked by a ray in the world.
/// </summary>
public sealed class PartPanelsTests
{
    static Fixture F() => new(new ArchitectureModule(), new DraftingModule(), new StudioModule());
    static JsonArray J(params JsonNode?[] v) => new(v);
    static JsonObject O(params (string K, JsonNode? V)[] kv) { var o = new JsonObject(); foreach (var (k, v) in kv) o[k] = v; return o; }
    const double T = 0.018;

    static double? Volume(Fixture f, string id) => f.Session.Quantities(id).SelectMany(q => q.Quantities).FirstOrDefault(q => q.Name == "NetVolume")?.Value;
    static string Place(Fixture f, string part, double x = 0, double rotation = 0) =>
        (string)f.Run("studio.placePart", O(("typeId", part), ("storeyId", f.Storey), ("at", J(x, 0)), ("rotation", rotation)))!["id"]!;
    static JsonObject Def(Fixture f, string part) => f.Model.Get(part)!.Attrs["def"]!.AsObject();

    /// <summary>The new part's box as a driving body: W × D × H, its front at y = 0.</summary>
    static string Carcass(Fixture f) => (string)f.Run("studio.createPart", O(("name", "Carcass"), ("constrain", true), ("def", O(
        ("params", J(O(("key", "W"), ("default", 0.6)), O(("key", "D"), ("default", 0.56)), O(("key", "H"), ("default", 0.72)))),
        ("bodies", J(O(("name", "Driving body"), ("mode", "driving"), ("plane", "xy"), ("points", J(J(0, 0), J("W", 0), J("W", "D"), J(0, "D"))), ("depth", "H"))))))))!["id"]!;

    static JsonArray Faces(Fixture f, string id) => f.Session.Query("studio.drivingFaces", O(("partId", id)))!["faces"]!.AsArray();
    static string Key(Fixture f, string part, string label) => (string)Faces(f, part).Single(x => (string?)x!["label"] == label)!["key"]!;
    static string Panel(Fixture f, string part, string label, params (string K, JsonNode? V)[] more) =>
        (string)f.Run("studio.addPartPanel", O([("partId", part), ("face", Key(f, part, label)), .. more]))!["name"]!;

    static (Vec3 Min, Vec3 Max) Box(Fixture f, string id, string body)
    {
        var p = f.Session.Geometry(id)!.Parts.Single(x => x.Key == "part:" + body);
        return Measure.Bounds(p.Solid)!.Value is var b ? (b.Min, b.Max) : default;
    }

    [Fact]
    public void A_driving_body_is_a_reference_and_no_body_of_the_part()
    {
        var f = F();
        var part = Carcass(f);
        var id = Place(f, part);
        var g = f.Session.Geometry(id)!;
        // No body: a ghost of its edges with the orientation triangle on its front, nothing counted.
        Assert.Empty(g.Parts);
        Assert.True(g.GhostLines);
        Assert.Equal(PartPanels.Color, g.LineColor);
        // A reference: its ghost keeps its blue when the part is selected or under the cursor.
        Assert.True(g.GhostReference);
        Assert.True(f.Session.Snapshot().Render.Single(r => r.NodeId == id).GhostReference);
        Assert.Contains(g.Lines!, l => l.Count == 4 && l.All(p => Math.Abs(p.Y + 0.001) < 1e-9) && l[0].Z > 0.36);
        Assert.Equal(0, Volume(f, id) ?? 0, 9);
        Assert.Empty(new PartListSchedule().Grid(f.Session.Reader).Rows);
        var preview = f.Session.Query("studio.partPreview", O(("id", part)))!["bodies"]!.AsArray();
        Assert.True((bool)preview.Single()!["driving"]!);
        // Its six faces named by the way they face.
        Assert.Equal(["Back", "Bottom", "Front", "Left", "Right", "Top"], Faces(f, part).Select(x => (string)x!["label"]!).Order().ToArray());
        // A plain body made a driving body and back: the default output as it was.
        f.Run("studio.updatePartBody", O(("partId", part), ("name", "Driving body"), ("mode", "new")));
        Assert.Equal(0.6 * 0.56 * 0.72, Volume(f, id)!.Value, 6);
        f.Session.Undo();
        Assert.Empty(f.Session.Geometry(id)!.Parts);
    }

    [Fact]
    public void Panels_dress_the_driving_body_butt_into_the_panels_before_and_follow_its_size()
    {
        var f = F();
        var part = Carcass(f);
        var id = Place(f, part);
        Assert.Equal("Left panel", Panel(f, part, "Left"));
        Panel(f, part, "Right");
        // Bottom and top butt into the sides made before (they run past); the back sits 10 mm in, 8 mm thick, between all four.
        Panel(f, part, "Bottom");
        Panel(f, part, "Top");
        Assert.Equal(["Left panel", "Right panel"], Def(f, part)["bodies"]!.AsArray().Single(b => (string?)b!["name"] == "Bottom panel")!["limits"]!.AsArray().Select(x => (string)x!).ToArray());
        Panel(f, part, "Back", ("thickness", 0.008), ("shift", 0.01));
        double sides = 2 * 0.56 * 0.72 * T, flats = 2 * (0.6 - 2 * T) * 0.56 * T, back = (0.6 - 2 * T) * (0.72 - 2 * T) * 0.008;
        Assert.Equal(sides + flats + back, Volume(f, id)!.Value, 6);
        var (min, max) = Box(f, id, "Back panel");
        Assert.Equal(0.56 - 0.01 - 0.008, min.Y, 9);
        Assert.Equal(0.56 - 0.01, max.Y, 9);
        // 800 wide: every panel follows.
        f.Run("studio.setPartValues", O(("ids", J(id)), ("values", O(("W", 0.8)))));
        Assert.Equal(2 * 0.56 * 0.72 * T + 2 * (0.8 - 2 * T) * 0.56 * T + (0.8 - 2 * T) * (0.72 - 2 * T) * 0.008, Volume(f, id)!.Value, 6);
        Assert.Equal(0.8, Box(f, id, "Right panel").Max.X, 9);
        // Real boards: on the part list, with their thickness read from the body.
        var rows = new PartListSchedule().Grid(f.Session.Reader).Rows;
        Assert.Contains(rows, r => r[2] == "Bottom panel" && r[7] == "18");
        Assert.Contains(rows, r => r[2] == "Back panel" && r[7] == "8");
        Assert.Equal(5, rows.Count);
        // The joint flipped: the sides stop at the bottom, which runs past.
        f.Run("studio.updatePartBody", O(("partId", part), ("name", "Bottom panel"), ("limits", null)));
        f.Run("studio.updatePartBody", O(("partId", part), ("name", "Left panel"), ("limits", J("Bottom panel"))));
        Assert.Equal(T, Box(f, id, "Left panel").Min.Z, 9);
        Assert.Equal(0, Box(f, id, "Bottom panel").Min.X, 9);
        Assert.Equal(0.8, Box(f, id, "Bottom panel").Max.X, 9);
    }

    [Fact]
    public void A_divider_is_shifted_from_a_face_its_edges_set_in_and_centred_on_its_plane()
    {
        var f = F();
        var part = Carcass(f);
        var id = Place(f, part);
        Panel(f, part, "Bottom");
        Panel(f, part, "Top");
        // A vertical divider 300 from the left face, centred on that plane, 20 back from the front, stopping at bottom and top.
        var name = Panel(f, part, "Left", ("shift", "W/2"), ("align", "centre"), ("insets", O(("front", 0.02))), ("name", "Divider"));
        var (min, max) = Box(f, id, name);
        Assert.Equal(0.3 - T / 2, min.X, 9);
        Assert.Equal(0.3 + T / 2, max.X, 9);
        Assert.Equal(0.02, min.Y, 9);
        Assert.Equal(0.56, max.Y, 9);
        Assert.Equal(T, min.Z, 9);
        Assert.Equal(0.72 - T, max.Z, 9);
        // Outside the face: a panel on the front, 18 in front of it, the door.
        var door = Panel(f, part, "Front", ("align", "outside"), ("limits", J()), ("name", "Door"));
        Assert.Equal(-T, Box(f, id, door).Min.Y, 9);
        Assert.Equal(0, Box(f, id, door).Max.Y, 9);
        // A side never gets a shift past the body.
        Assert.Throws<CommandException>(() => Panel(f, part, "Left", ("shift", 0.7)));
    }

    [Fact]
    public void A_panel_takes_the_part_s_thickness_parameter_and_one_switched_off_stops_nothing()
    {
        var f = F();
        var part = Carcass(f);
        f.Run("studio.addPartParam", O(("partId", part), ("param", O(("key", "T"), ("label", "Thickness"), ("kind", "length"), ("default", 0.025)))));
        var id = Place(f, part);
        Panel(f, part, "Left");
        Assert.Equal("T", (string)Def(f, part)["bodies"]!.AsArray().Single(b => (string?)b!["name"] == "Left panel")!["thickness"]!);
        Panel(f, part, "Bottom");
        Assert.Equal(0.025, Box(f, id, "Bottom panel").Min.X, 9);
        // The side switched off (Active off): gone from the part, and the bottom runs to the face.
        f.Run("studio.updatePartBody", O(("partId", part), ("name", "Left panel"), ("when", 0)));
        Assert.Single(f.Session.Geometry(id)!.Parts);
        Assert.Equal(0, Box(f, id, "Bottom panel").Min.X, 9);
    }

    [Fact]
    public void A_panel_whose_face_is_gone_is_passed_over_and_told()
    {
        var f = F();
        var part = Carcass(f);
        var id = Place(f, part);
        Panel(f, part, "Left");
        Panel(f, part, "Right");
        // The face named no longer there (a driving outline of fewer sides): the rest is built, the panel named under Problems.
        var def = (JsonObject)Def(f, part).DeepClone();
        def["bodies"]![1]!["face"] = "side:9";
        f.Run("studio.updatePart", O(("id", part), ("def", def)));
        var g = f.Session.Geometry(id)!;
        Assert.Single(g.Parts);
        Assert.Contains(g.Diagnostics!, d => d.Contains("Left panel") && d.Contains("is gone"));
        // A driving body with panels made from it stays.
        Assert.Throws<CommandException>(() => f.Run("studio.removePartBody", O(("partId", part), ("name", "Driving body"))));
        // A panel renamed: those stopping at it follow; removed: they let go of it.
        Panel(f, part, "Bottom");
        f.Run("studio.updatePartBody", O(("partId", part), ("name", "Right panel"), ("newName", "Right side")));
        Assert.Contains("Right side", Def(f, part)["bodies"]!.AsArray().Single(b => (string?)b!["name"] == "Bottom panel")!["limits"]!.AsArray().Select(x => (string?)x));
        f.Run("studio.removePartBody", O(("partId", part), ("name", "Right side")));
        Assert.DoesNotContain("Right side", Def(f, part)["bodies"]!.AsArray().Single(b => (string?)b!["name"] == "Bottom panel")!["limits"]?.AsArray().Select(x => (string?)x) ?? Enumerable.Empty<string?>());
    }

    [Fact]
    public void A_sloped_driving_face_takes_a_panel_and_a_ray_finds_the_faces_in_the_world()
    {
        var f = F();
        var part = (string)f.Run("studio.createPart", O(("name", "Corner"), ("def", O(
            ("params", J(O(("key", "S"), ("default", 1)))),
            ("bodies", J(O(("name", "Wedge"), ("mode", "driving"), ("plane", "xy"), ("points", J(J(0, 0), J("S", 0), J(0, "S"))), ("depth", 0.5))))))))!["id"]!;
        var sloped = Faces(f, part).Single(x => ((string)x!["label"]!).StartsWith("Side"));
        f.Run("studio.addPartPanel", O(("partId", part), ("face", (string)sloped!["key"]!), ("name", "Slope")));
        var id = Place(f, part, x: 5, rotation: 90);
        Assert.Equal(Math.Sqrt(2) * 0.5 * T, Volume(f, id)!.Value, 6);
        // Turned 90° at x = 5: the part's front (−Y) looks to +X. A ray from +X finds it; one kept to faces square to z finds the top.
        var hit = f.Session.Query("studio.drivingFaceAt", O(("id", id), ("origin", J(10, 0.1, 0.25)), ("dir", J(-1, 0, 0))))!;
        Assert.Equal("Front", (string)hit["label"]!);
        Assert.Equal(1, (double)hit["normal"]![0]!, 9);
        var top = f.Session.Query("studio.drivingFaceAt", O(("id", id), ("origin", J(4.9, 0.1, 3)), ("dir", J(0, 0, -1)), ("facing", "z")))!;
        Assert.Equal("Top", (string)top["label"]!);
        Assert.Null(f.Session.Query("studio.drivingFaceAt", O(("id", id), ("origin", J(10, 9, 0.25)), ("dir", J(-1, 0, 0)))));
    }
}
