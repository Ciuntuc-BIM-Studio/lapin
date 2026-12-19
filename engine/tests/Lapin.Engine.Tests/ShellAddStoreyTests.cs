using System.Text.Json.Nodes;
using Lapin.Architecture;
using Lapin.Drafting;
using Lapin.Model;
using Lapin.Platform;
using Lapin.Studio;
using Xunit;

namespace Lapin.Engine.Tests;

/// <summary>
/// *Add storey above* (docs/plan-shell-simple.md §5e, decision 3885): a shell on the ground floor only, a hall across it with
/// rooms on both sides and a stair off it, then a storey made on top in edit mode as a copy of the ground floor's plan: its
/// lines with their references, its rooms as rooms of their own, the stair going on up, the roles of its boundaries. Inside the
/// preview's held step: Cancel takes the storey away, Done keeps it with the build as one undo step.
/// </summary>
public class ShellAddStoreyTests
{
    /// <summary>
    /// The tutorial's house: one storey of 3 m, axes at x = 0, 4, 8, 12 and y = 0, 9, a 12 × 9 shell. A line at y = 3.70 and one
    /// 1.50 north of it (its padlock: it follows the first), on the ground floor: the hall between them, living room and kitchen on
    /// the south, a bedroom, a bath and the stair on the north. The kitchen's boundary with the hall glazed, the stair open to it.
    /// </summary>
    static (Fixture F, string Shell, string Ground) Project()
    {
        var f = new Fixture(new ArchitectureModule(), new DraftingModule(), new StudioModule());
        var first = Spatial.Storeys(f.Model).First();
        f.Run("storey.update", new JsonObject { ["id"] = first.Id, ["name"] = "Ground floor", ["elevation"] = 0, ["height"] = 3 });
        foreach (var extra in Spatial.Storeys(f.Model).Skip(1).ToList()) f.Run("element.delete", new JsonObject { ["ids"] = new JsonArray(extra.Id) });
        f.Run("drafting.makeGrid", new JsonObject { ["x"] = new JsonArray(4, 4, 4), ["y"] = new JsonArray(9) });
        var id = (string)f.Run("architecture.createShell", new JsonObject { ["name"] = "House", ["rectangle"] = new JsonArray(0, 0, 12, 9) })!["id"]!;
        var g = first.Id;
        Op(f, id, new JsonObject { ["op"] = "knife", ["id"] = "k1", ["dir"] = "y", ["at"] = 3.7, ["storeyId"] = g });
        Op(f, id, new JsonObject { ["op"] = "knife", ["id"] = "k2", ["dir"] = "y", ["ref"] = "k1", ["offset"] = 1.5, ["lock"] = true, ["storeyId"] = g });
        Op(f, id, Room("living", "Living", 30));
        Op(f, id, Room("kitchen", "Kitchen", 14));
        Op(f, id, Room("hall", "Circulation", 18));
        Op(f, id, Room("bed1", "Bedroom", 14));
        Op(f, id, Room("bath", "Bathroom", 14));
        Op(f, id, new JsonObject { ["op"] = "room", ["id"] = "stair", ["kind"] = "stair" });
        var r = Read(f, id);
        Op(f, id, Assign(g, "living", CellAt(r, g, 2, 1), CellAt(r, g, 6, 1)));
        Op(f, id, Assign(g, "kitchen", CellAt(r, g, 10, 1)));
        Op(f, id, Assign(g, "hall", CellAt(r, g, 2, 4.5), CellAt(r, g, 6, 4.5), CellAt(r, g, 10, 4.5)));
        Op(f, id, Assign(g, "bed1", CellAt(r, g, 2, 7)));
        Op(f, id, Assign(g, "bath", CellAt(r, g, 6, 7)));
        Op(f, id, Assign(g, "stair", CellAt(r, g, 10, 7)));
        Op(f, id, new JsonObject { ["op"] = "edge", ["storeyId"] = g, ["a"] = "kitchen", ["b"] = "hall", ["role"] = "glazed" });
        // The stair open to the hall (no wall): it is entered from the hall, and arrives on the hall above.
        Op(f, id, new JsonObject { ["op"] = "edge", ["storeyId"] = g, ["a"] = "stair", ["b"] = "hall", ["role"] = "open" });
        return (f, id, g);
    }

    static JsonObject Read(Fixture f, string id) => f.Session.Query("architecture.readShell", new JsonObject { ["id"] = id })!.AsObject();
    static JsonObject StoreyOf(JsonObject read, string storeyId) => read["storeys"]!.AsArray().Select(s => s!.AsObject()).Single(s => (string?)s["storeyId"] == storeyId);
    static JsonObject Op(Fixture f, string id, JsonObject op) => f.Run("architecture.editShell", new JsonObject { ["id"] = id, ["op"] = op })!.AsObject();
    static JsonObject Room(string id, string function, double target) => new() { ["op"] = "room", ["id"] = id, ["function"] = function, ["target"] = target };
    static JsonObject Assign(string storey, string space, params string[] cells) => new() { ["op"] = "assign", ["storeyId"] = storey, ["space"] = space, ["cells"] = new JsonArray([.. cells.Select(c => (JsonNode)c)]) };
    static string CellAt(JsonObject read, string storeyId, double x, double y) =>
        (string)StoreyOf(read, storeyId)["cells"]!.AsArray().Single(c => c!["rects"]!.AsArray().Any(q => (double)q![0]! < x && x < (double)q[2]! && (double)q[1]! < y && y < (double)q[3]!))!["id"]!;
    static string? SpaceAt(JsonObject read, string storeyId, double x, double y) =>
        (string?)StoreyOf(read, storeyId)["cells"]!.AsArray().Single(c => c!["rects"]!.AsArray().Any(q => (double)q![0]! < x && x < (double)q[2]! && (double)q[1]! < y && y < (double)q[3]!))!["space"];
    static List<Entity> On(Fixture f, string cls, string storey) => [.. f.Model.OfClass(cls).Where(e => Spatial.StoreyOf(f.Model, e.Id)?.Id == storey)];
    static List<string> Made(Fixture f, string id) => [.. f.Model.Entities.Where(e => e.Attrs["spaceLayout"] is JsonObject o && (string?)o["layout"] == "shell:" + id).Select(e => e.Id).Order()];

    [Fact]
    public void A_storey_added_above_in_edit_mode_copies_the_plan_and_the_stair_goes_up_to_the_upper_hall()
    {
        var (f, id, g) = Project();
        var built = f.Run("architecture.applyShell", new JsonObject { ["id"] = id })!;
        Assert.True((bool)built["built"]!, built.ToJsonString());
        Assert.Single(Spatial.Storeys(f.Model));
        var ground = On(f, IfcClass.Wall, g).Select(e => e.Id).Order().ToList();
        var groundAll = Made(f, id).Where(x => Spatial.StoreyOf(f.Model, x)?.Id == g || Spatial.StoreyOf(f.Model, f.Model.Get(x)!, followHost: true)?.Id == g).ToList();
        Assert.NotEmpty(ground);

        // Edit mode: the preview's step held open, the storey made inside it from the draft.
        var spec = Read(f, id)["spec"]!.AsObject();
        f.Session.Begin("Apply shell");
        var add = f.Run("architecture.shellAddStorey", new JsonObject { ["id"] = id, ["spec"] = spec.DeepClone() })!.AsObject();
        var up = (string)add["storeyId"]!;
        Assert.True((bool)add["made"]!);
        var storeys = Spatial.Storeys(f.Model).ToList();
        Assert.Equal(2, storeys.Count);
        Assert.Equal(up, storeys[1].Id);
        Assert.Equal(3.0, storeys[1].Num("elevation"), 6);
        Assert.Equal(3.0, storeys[1].Num("height"), 6);
        Assert.Equal("First floor", (string)add["name"]!); // after the storey below's name (StoreyNames)
        Assert.Equal("First floor", storeys[1].Name);
        // The draft, not the shell, has the copy.
        Assert.Null(f.Model.Get(id)!.Attrs["knives"]!.AsArray().FirstOrDefault(k => (string?)k!["id"] == "k3"));
        var next = add["spec"]!.AsObject();
        var read = add["read"]!.AsObject();

        // Its footprint as below; the lines copied with their references, the padlocked one following the copy.
        Assert.False((bool)StoreyOf(read, up)["own"]!);
        var knives = next["knives"]!.AsArray().Select(k => k!.AsObject()).ToList();
        var k3 = knives.Single(k => (string?)k["id"] == "k3");
        var k4 = knives.Single(k => (string?)k["id"] == "k4");
        Assert.Equal(3.7, (double)k3["at"]!, 6);
        Assert.Equal(up, (string)k3["storeys"]![0]!);
        Assert.Equal("k3", (string)k4["ref"]!);
        Assert.Equal(1.5, (double)k4["offset"]!, 6);
        Assert.True((bool)k4["lock"]!);
        Assert.Equal(g, (string)knives.Single(k => (string?)k["id"] == "k2")["storeys"]![0]!);

        // The rooms: each a room of its own on the cells over its own, the stair the same one; the glazed boundary between the copies.
        Assert.Equal("hall_2", SpaceAt(read, up, 2, 4.5));
        Assert.Equal("hall_2", SpaceAt(read, up, 10, 4.5));
        Assert.Equal("living_2", SpaceAt(read, up, 6, 1));
        Assert.Equal("kitchen_2", SpaceAt(read, up, 10, 1));
        Assert.Equal("bed1_2", SpaceAt(read, up, 2, 7));
        Assert.Equal("stair", SpaceAt(read, up, 10, 7));
        var hall2 = next["programme"]!.AsArray().Single(p => (string?)p!["id"] == "hall_2")!;
        Assert.Equal("Circulation", (string)hall2["function"]!);
        Assert.Equal(18, (double)hall2["target"]!, 6);
        Assert.Contains(next["edges"]!.AsArray(), e => (string?)e!["storeyId"] == up && (string?)e["a"] == "kitchen_2" && (string?)e["b"] == "hall_2" && (string?)e["role"] == "glazed");

        // Built from the draft (the preview's build): two storeys of walls, the stair from the ground floor arriving on the upper hall.
        var b = f.Run("architecture.applyShell", new JsonObject { ["id"] = id, ["spec"] = next.DeepClone(), ["conflict"] = "auto" })!;
        Assert.True((bool)b["built"]!, b.ToJsonString());
        Assert.Equal(ground, On(f, IfcClass.Wall, g).Select(e => e.Id).Order().ToList());
        Assert.All(groundAll, x => Assert.NotNull(f.Model.Get(x)));
        Assert.NotEmpty(On(f, IfcClass.Wall, up));
        var stairs = b["stairs"]!.AsArray();
        var stair = Assert.Single(stairs)!;
        Assert.Equal("stair", (string)stair["space"]!);
        Assert.Equal("ahead", (string?)stair["arrival"]);
        Assert.Contains(next["edges"]!.AsArray(), e => (string?)e!["storeyId"] == up && (string?)e["a"] == "stair" && (string?)e["b"] == "hall_2" && (string?)e["role"] == "open");
        Assert.Single(On(f, IfcClass.Stair, g));
        // The same rooms on both storeys, named alike; the upper floor's void over the stair.
        Assert.Equal(On(f, IfcClass.Space, g).Select(s => s.Name).Order(), On(f, IfcClass.Space, up).Select(s => s.Name).Order());
        Assert.Equal(1, (int)b["counts"]!["voids"]!);
        var upperSlab = Assert.Single(On(f, IfcClass.Slab, up));
        Assert.Single(f.Model.RelatedOf(upperSlab.Id, IfcClass.RelVoidsElement));

        // Cancel: the storey and the upper house gone, every element as before edit mode.
        f.Session.Rollback();
        Assert.Single(Spatial.Storeys(f.Model));
        Assert.Equal(ground, On(f, IfcClass.Wall, g).Select(e => e.Id).Order().ToList());
        Assert.Null(f.Model.Get(up));

        // Done: the same again, kept as one undo step.
        f.Session.Begin("Apply shell");
        var again = f.Run("architecture.shellAddStorey", new JsonObject { ["id"] = id, ["spec"] = spec.DeepClone() })!.AsObject();
        f.Run("architecture.applyShell", new JsonObject { ["id"] = id, ["spec"] = again["spec"]!.DeepClone(), ["conflict"] = "auto" });
        f.Session.Commit();
        Assert.Equal(2, Spatial.Storeys(f.Model).Count());
        Assert.Equal(ground, On(f, IfcClass.Wall, g).Select(e => e.Id).Order().ToList());
        f.Session.Undo();
        Assert.Single(Spatial.Storeys(f.Model));
        Assert.Equal(ground, On(f, IfcClass.Wall, g).Select(e => e.Id).Order().ToList());
    }

    [Fact]
    public void A_line_moved_on_the_copy_moves_there_only_and_a_side_pushed_below_with_and_above_goes_up()
    {
        var (f, id, g) = Project();
        var add = f.Run("architecture.shellAddStorey", new JsonObject { ["id"] = id })!.AsObject();
        var up = (string)add["storeyId"]!;
        // Without a draft (a script) the shell itself is written.
        Assert.Contains(f.Model.Get(id)!.Attrs["knives"]!.AsArray(), k => (string?)k!["id"] == "k3");
        Op(f, id, new JsonObject { ["op"] = "moveKnife", ["id"] = "k3", ["to"] = 3.5, ["storeyId"] = up });
        var r = Read(f, id);
        double At(string storey, string knife) => (double)StoreyOf(r, storey)["knives"]!.AsArray().Single(k => (string?)k!["id"] == knife)!["at"]!;
        Assert.Equal(3.7, At(g, "k1"), 6);
        Assert.Equal(3.5, At(up, "k3"), 6);
        Assert.Equal(5.0, At(up, "k4"), 6); // the padlocked line follows the copy it follows
        Assert.Equal(5.2, At(g, "k2"), 6);
        // The footprint is linked: a side pushed on the ground floor with "And above" goes up too.
        var south = StoreyOf(r, g)["segments"]!.AsArray().Single(s => (string?)s!["facing"] == "S")!;
        Op(f, id, new JsonObject { ["op"] = "push", ["storeyId"] = g, ["segment"] = (string)south["id"]!, ["by"] = 1.0, ["above"] = true });
        r = Read(f, id);
        Assert.Equal((double)StoreyOf(r, g)["area"]!, (double)StoreyOf(r, up)["area"]!, 6);
        Assert.Equal(12 * 10, (double)StoreyOf(r, up)["area"]!, 6);
    }

    [Fact]
    public void The_copy_dropped_takes_its_lines_rooms_and_roles_and_carry_false_copies_nothing()
    {
        var (f, id, g) = Project();
        var before = Read(f, id)["spec"]!.AsObject();
        var add = f.Run("architecture.shellAddStorey", new JsonObject { ["id"] = id, ["spec"] = before.DeepClone() })!.AsObject();
        var up = (string)add["storeyId"]!;
        var dropped = f.Session.Query("architecture.shellOp", new JsonObject { ["id"] = id, ["spec"] = add["spec"]!.DeepClone(), ["op"] = new JsonObject { ["op"] = "dropStorey", ["storeyId"] = up } })!["spec"]!;
        Assert.True(JsonNode.DeepEquals(before, dropped), dropped.ToJsonString());
        // carry: false makes the storey and copies nothing: the new storey as below, one cell per axis bay, no rooms.
        var (h, id2, _) = Project();
        var plain = h.Run("architecture.shellAddStorey", new JsonObject { ["id"] = id2, ["carry"] = false })!.AsObject();
        var st = StoreyOf(plain["read"]!.AsObject(), (string)plain["storeyId"]!);
        Assert.Equal(3, st["cells"]!.AsArray().Count);
        Assert.All(st["cells"]!.AsArray(), c => Assert.Null((string?)c!["space"]));
        // A name given (Python's add_storey(name=…)) is the storey's; a storey below named by no convention: storey.create's Level N.
        var named = h.Run("architecture.shellAddStorey", new JsonObject { ["id"] = id2, ["carry"] = false, ["name"] = "Mansardă" })!.AsObject();
        Assert.Equal("Mansardă", (string)named["name"]!);
        var last = h.Run("architecture.shellAddStorey", new JsonObject { ["id"] = id2, ["carry"] = false })!.AsObject();
        Assert.Equal("Level 3", (string)last["name"]!);
        // A body whose height the shell's values set, under a project storey already at its top: that storey taken, the body raised.
        var (k, id3, _) = Project();
        Op(k, id3, new JsonObject { ["op"] = "values", ["values"] = new JsonObject { ["Top"] = 3 } });
        k.Run("storey.create", new JsonObject { ["elevation"] = 3, ["height"] = 2.8 });
        Assert.Single(Read(k, id3)["storeys"]!.AsArray());
        var taken = k.Run("architecture.shellAddStorey", new JsonObject { ["id"] = id3 })!.AsObject();
        Assert.False((bool)taken["made"]!);
        Assert.Equal(2, Spatial.Storeys(k.Model).Count());
        Assert.Equal(5.8, (double)k.Model.Get(id3)!.Attrs["source"]!["values"]!["Top"]!, 6);
        Assert.Equal(2, Read(k, id3)["storeys"]!.AsArray().Count);
    }
}
