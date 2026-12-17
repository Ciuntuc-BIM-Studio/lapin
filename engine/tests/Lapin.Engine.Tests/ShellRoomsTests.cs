using System.Text.Json.Nodes;
using Lapin.Architecture;
using Lapin.Drafting;
using Lapin.Model;
using Lapin.Platform;
using Lapin.Studio;
using Xunit;

namespace Lapin.Engine.Tests;

/// <summary>
/// The shell's Rooms step (docs/plan-shell-volume.md §2.4, decision 3671; stage 4): a programme, cells given to its entries
/// (several cells one room, an outdoor cell), unassigned cells said in the checks, the requirements, Adjust toward the targets,
/// the build with doors and windows once rooms are given, and the conflict question when a built element was edited by hand.
/// </summary>
public class ShellRoomsTests
{
    /// <summary>One storey, a 12 × 9 shell, no grid; a knife across x at 6 and one across y at 4.5: four cells.</summary>
    static (Fixture F, string Shell, string Storey) Project()
    {
        var f = new Fixture(new ArchitectureModule(), new DraftingModule(), new StudioModule());
        var first = Spatial.Storeys(f.Model).First();
        f.Run("storey.update", new JsonObject { ["id"] = first.Id, ["name"] = "P", ["elevation"] = 0, ["height"] = 3 });
        foreach (var extra in Spatial.Storeys(f.Model).Skip(1).ToList()) f.Run("element.delete", new JsonObject { ["ids"] = new JsonArray(extra.Id) });
        var id = (string)f.Run("architecture.createShell", new JsonObject { ["name"] = "Body", ["rectangle"] = new JsonArray(0, 0, 12, 9) })!["id"]!;
        Op(f, id, new JsonObject { ["op"] = "knife", ["dir"] = "x", ["at"] = 6, ["every"] = true });
        Op(f, id, new JsonObject { ["op"] = "knife", ["dir"] = "y", ["at"] = 4.5, ["every"] = true });
        return (f, id, first.Id);
    }

    static JsonObject Read(Fixture f, string id) => f.Session.Query("architecture.readShell", new JsonObject { ["id"] = id })!.AsObject();
    static JsonObject Storey(JsonObject read) => read["storeys"]!.AsArray()[0]!.AsObject();
    static JsonObject Op(Fixture f, string id, JsonObject op) => f.Run("architecture.editShell", new JsonObject { ["id"] = id, ["op"] = op })!.AsObject();
    static string[] Cells(JsonObject read) => [.. Storey(read)["cells"]!.AsArray().Select(c => (string)c!["id"]!).Order()];
    static JsonObject Room(string id, string function, double target) => new() { ["op"] = "room", ["id"] = id, ["function"] = function, ["target"] = target };
    static JsonObject Assign(string storey, string space, params string[] cells) => new() { ["op"] = "assign", ["storeyId"] = storey, ["space"] = space, ["cells"] = new JsonArray([.. cells.Select(c => (JsonNode)c)]) };

    [Fact]
    public void Cells_given_to_the_programme_make_its_rooms_an_L_without_a_wall_and_the_rest_is_said()
    {
        var (f, id, st) = Project();
        var cells = Cells(Read(f, id));
        Assert.Equal(4, cells.Length);
        Op(f, id, Room("living", "Living", 40));
        Op(f, id, Room("kitchen", "Kitchen", 25));
        Op(f, id, new JsonObject { ["op"] = "room", ["id"] = "terrace", ["kind"] = "outdoor", ["function"] = "terrace" });
        // The living room takes two cells (the west half), the kitchen one; the last is left.
        var west = Storey(Read(f, id))["cells"]!.AsArray().Where(c => (double)c!["seed"]![0]! < 6).Select(c => (string)c!["id"]!).ToArray();
        var east = Storey(Read(f, id))["cells"]!.AsArray().Where(c => (double)c!["seed"]![0]! > 6).OrderBy(c => (double)c!["seed"]![1]!).Select(c => (string)c!["id"]!).ToArray();
        Op(f, id, Assign(st, "living", west));
        Op(f, id, Assign(st, "kitchen", east[0]));
        var r = Read(f, id);
        Assert.Equal(54, (double)r["programme"]!.AsArray().Single(p => (string?)p!["id"] == "living")!["area"]!, 6);
        // The unassigned cell is said, with its area.
        var unassigned = r["checks"]!.AsArray().Single(c => (string?)c!["kind"] == "assigned")!;
        Assert.False((bool)unassigned["ok"]!);
        Assert.Contains("27.0 m² unassigned on P", (string)unassigned["why"]!);
        // The terrace on the last cell: nothing unassigned.
        Op(f, id, Assign(st, "terrace", east[1]));
        Assert.True((bool)Read(f, id)["checks"]!.AsArray().Single(c => (string?)c!["kind"] == "assigned")!["ok"]!);
        // The text: the living room one leaf across the knife at 4.5 (no wall between its cells).
        var text = (string)f.Session.Query("architecture.shellLayout", new JsonObject { ["id"] = id })!["text"]!;
        Assert.Contains("living = room Living 40", text);
        Assert.Contains("x@6.0 [living, y@4.5 [kitchen, terrace]]", text);
        // Built: two rooms and an outdoor space, the living room's two cells mapped to one room.
        f.Run("architecture.applyShell", new JsonObject { ["id"] = id });
        var built = Storey(Read(f, id))["built"]!;
        Assert.Equal((string)built["cells"]![west[0]]!, (string)built["cells"]![west[1]]!);
        var spaces = f.Model.OfClass(IfcClass.Space).ToList();
        Assert.Equal(3, spaces.Count);
        Assert.Contains(spaces, s => s.Name == "Living");
        // Taken off the programme, the kitchen's cell is free again.
        Op(f, id, new JsonObject { ["op"] = "deleteRoom", ["id"] = "kitchen" });
        Assert.Null((string?)Storey(Read(f, id))["cells"]!.AsArray().Single(c => (string?)c!["id"] == east[0])!["space"]);
        Assert.Throws<CommandException>(() => Op(f, id, Assign(st, "nowhere", east[0])));
    }

    [Fact]
    public void Needs_are_checked_and_Adjust_moves_the_free_knives_toward_the_targets()
    {
        var (f, id, st) = Project();
        var r0 = Storey(Read(f, id))["cells"]!.AsArray();
        string Cell(double x, double y) => (string)r0.Single(c => (double)c!["seed"]![0]! < 6 == x < 6 && (double)c!["seed"]![1]! < 4.5 == y < 4.5)!["id"]!;
        Op(f, id, Room("living", "Living", 34));
        Op(f, id, Room("hall", "Circulation", 20));
        Op(f, id, Room("bed1", "Bedroom", 27));
        Op(f, id, Room("bed2", "Bedroom", 27));
        Op(f, id, Assign(st, "living", Cell(1, 1)));
        Op(f, id, Assign(st, "hall", Cell(1, 8)));
        Op(f, id, Assign(st, "bed1", Cell(8, 1)));
        Op(f, id, Assign(st, "bed2", Cell(8, 8)));
        Op(f, id, new JsonObject { ["op"] = "needs", ["needs"] = new JsonArray("living ~ hall", "need bed1 ~ living") });
        var r = Read(f, id);
        var needs = r["checks"]!.AsArray().Where(c => (string?)c!["level"] == "need").ToList();
        Assert.Equal(2, needs.Count);
        Assert.All(needs, n => Assert.True((bool)n!["ok"]!));
        Assert.Throws<CommandException>(() => Op(f, id, new JsonObject { ["op"] = "needs", ["needs"] = new JsonArray("living ~~ hall") }));
        // Living 34 m² against 27 in its cell: Adjust moves the free knife across y north, never the footprint.
        var a = f.Session.Query("architecture.adjustShell", new JsonObject { ["id"] = id })!;
        Assert.True((bool)a["ok"]!, a.ToJsonString());
        var k2 = a["knives"]!.AsArray().FirstOrDefault(k => (string?)k!["id"] == "k2");
        Assert.NotNull(k2);
        Assert.True((double)k2!["to"]! > 4.5);
        Assert.Equal(108, (double)Storey(a["read"]!.AsObject())["area"]!, 6);
    }

    [Fact]
    public void A_built_element_edited_by_hand_is_asked_about_replaced_or_kept()
    {
        var (f, id, st) = Project();
        f.Run("architecture.applyShell", new JsonObject { ["id"] = id });
        Assert.Empty(f.Session.Query("architecture.shellEdited", new JsonObject { ["id"] = id })!["edited"]!.AsArray());
        // A wall renamed by hand.
        var wall = (string)Storey(Read(f, id))["built"]!["knives"]!["k1"]![0]!;
        ShellLegacy.ByHand(f, "element.rename", new JsonObject { ["id"] = wall, ["name"] = "Mine" });
        var edited = f.Session.Query("architecture.shellEdited", new JsonObject { ["id"] = id })!["edited"]!.AsArray();
        Assert.Equal(wall, (string)edited.Single()!["id"]!);
        // Unchanged, leaving edit mode builds nothing and asks nothing.
        Assert.Null(f.Run("architecture.applyShell", new JsonObject { ["id"] = id, ["conflict"] = "ask" })!["conflict"]);
        // A knife moved: the build would replace it, so it asks first and changes nothing.
        var spec = ShellSpecWithKnife(f, id, 5.0);
        var asked = f.Run("architecture.applyShell", new JsonObject { ["id"] = id, ["spec"] = spec.DeepClone(), ["conflict"] = "ask" })!;
        Assert.Equal(wall, (string)asked["conflict"]![0]!["id"]!);
        Assert.Equal(6.0, (double)f.Session.Query("architecture.readShell", new JsonObject { ["id"] = id })!["spec"]!["knives"]![0]!["at"]!, 6);
        // Keep mine: the wall stays as it is (its name, where it was), the rest is built.
        f.Run("architecture.applyShell", new JsonObject { ["id"] = id, ["spec"] = spec.DeepClone(), ["conflict"] = "keep" });
        Assert.Equal("Mine", f.Model.Get(wall)!.Name);
        Assert.Empty(f.Session.Query("architecture.shellEdited", new JsonObject { ["id"] = id })!["edited"]!.AsArray());
        // Another shell's wall edited and replaced: its id kept, the hand edit gone.
        var (g, id2, _) = Project();
        g.Run("architecture.applyShell", new JsonObject { ["id"] = id2 });
        var w2 = (string)Storey(Read(g, id2))["built"]!["knives"]!["k1"]![0]!;
        ShellLegacy.ByHand(g, "element.rename", new JsonObject { ["id"] = w2, ["name"] = "Mine" });
        g.Run("architecture.applyShell", new JsonObject { ["id"] = id2, ["spec"] = ShellSpecWithKnife(g, id2, 5.0), ["conflict"] = "replace" });
        Assert.NotNull(g.Model.Get(w2));
        Assert.NotEqual("Mine", g.Model.Get(w2)!.Name);
    }

    static JsonObject ShellSpecWithKnife(Fixture f, string id, double at)
    {
        var spec = f.Session.Query("architecture.readShell", new JsonObject { ["id"] = id })!["spec"]!.AsObject().DeepClone().AsObject();
        spec["knives"]![0]!["at"] = at;
        return spec;
    }
}
