using System.Diagnostics;
using System.Text.Json.Nodes;
using Lapin.Architecture;
using Lapin.Drafting;
using Lapin.Model;
using Lapin.Platform;
using Lapin.Structure;
using Xunit.Abstractions;

namespace Lapin.Engine.Tests;

/// <summary>
/// A large model's memory and open time (forum topic 391, decisions 2345 and 2346; docs/plan-instancing.md, "Large models"). A
/// 28-storey tower of 1,558 rooms held 3.1 GB of heap after opening a 2.8 MB file: each room kept, among its own reads, the 20,000
/// reads of its storey's free space (every wall of the model, worked out once per storey) and went over every room separation
/// line of the project for its storey's. Now a value many builds read is kept once (<see cref="ReadGroup"/>) and the dividers of
/// a storey are found once per revision, so a room's own reads do not grow with the model; an edit still builds again everything
/// that read what it touched, and an undo still finds the earlier builds.
/// </summary>
public sealed class LargeModelReadsTests(ITestOutputHelper output)
{
    static Fixture F() => new(new ArchitectureModule(), new StructureModule(), new DraftingModule());

    /// <summary>
    /// A tower: on each of <paramref name="storeys"/> storeys a strip of <paramref name="rooms"/> rooms 4 × 4 m between two long
    /// walls and cross walls, each room placed by a click (its outline found from the walls) with a short separation line in it;
    /// the ground floor drawn, the others its copies (element.copyToStoreys). The rooms come bottom up, west to east.
    /// </summary>
    static (Fixture F, List<string> Rooms, List<string> Walls) Tower(int storeys, int rooms)
    {
        var f = F();
        var type = f.Type("Block 200", ("Block", 0.2, true));
        var ground = f.Storey;
        var drawn = new List<string>();
        string Add(string command, JsonObject a) { var id = (string)f.Run(command, a)!["id"]!; drawn.Add(id); return id; }
        string Wall(double x1, double y1, double x2, double y2) =>
            Add("architecture.addWall", new JsonObject { ["storeyId"] = ground, ["x1"] = x1, ["y1"] = y1, ["x2"] = x2, ["y2"] = y2, ["height"] = 2.8, ["typeId"] = type });
        Wall(0, 0, 4 * rooms, 0);
        Wall(0, 4, 4 * rooms, 4);
        for (var i = 0; i <= rooms; i++) Wall(4 * i, 0, 4 * i, 4);
        for (var i = 0; i < rooms; i++)
        {
            Add("architecture.addRoom", new JsonObject { ["storeyId"] = ground, ["x"] = 4 * i + 3, ["y"] = 3 });
            Add("architecture.addRoomDivider", new JsonObject { ["storeyId"] = ground, ["kind"] = "line", ["points"] = new JsonArray(new JsonArray(4 * i + 1, 0.1), new JsonArray(4 * i + 1, 1)) });
        }
        if (storeys > 1)
        {
            var made = f.Run("storey.createMany", new JsonObject { ["heights"] = new JsonArray([.. Enumerable.Range(1, storeys - 1).Select(_ => (JsonNode)3.0)]), ["start"] = 1 })!;
            var above = Spatial.Storeys(f.Model).Where(s => s.Num("elevation") > 0.01 && s.Id != ground).Select(s => (JsonNode)s.Id).ToArray();
            f.Run("element.copyToStoreys", new JsonObject { ["ids"] = new JsonArray([.. drawn.Select(x => (JsonNode)x)]), ["storeyIds"] = new JsonArray(above) });
        }
        double Elevation(Entity e) => Spatial.StoreyOf(f.Model, e.Id)?.Num("elevation") ?? 0;
        var roomIds = f.Model.OfClass(Rooms.Class).OrderBy(Elevation).ThenBy(r => Rooms.Seed(r)?.X ?? 0).Select(r => r.Id).ToList();
        var wallIds = f.Model.OfClass(IfcClass.Wall).OrderBy(Elevation).Select(w => w.Id).ToList();
        Assert.Equal(storeys * rooms, roomIds.Count);
        return (f, roomIds, wallIds);
    }

    static double Area(Fixture f, string room) => Rooms.NetAreaOf(f.Model.Get(room)!, f.Model, f.Session.Geometry);

    static int RoomReads(Fixture f) => f.Session.Memory().ReadsByClass.Single(c => c.Class == Rooms.Class).MaxReads;

    [Fact]
    public void A_rooms_own_reads_do_not_grow_with_the_model_and_its_storeys_free_space_is_kept_once()
    {
        var (small, _, _) = Tower(2, 3);
        var (large, rooms, walls) = Tower(4, 8);
        // The large tower has three times the walls and dividers of each storey of the small one, and twice the storeys: a room's
        // own reads are no more (its storey's free space and dividers are shared, not copied into it; a small group is copied).
        Assert.True(RoomReads(large) <= RoomReads(small), $"a room of the large tower reads {RoomReads(large)} keys of its own, of the small one {RoomReads(small)}");
        Assert.True(RoomReads(large) < 40, $"a room reads {RoomReads(large)} keys of its own");
        var m = large.Session.Memory();
        Assert.True(m.SharedGroups >= 4, $"{m.SharedGroups} shared groups");
        Assert.True(m.SharedReads >= walls.Count, $"{m.SharedReads} shared reads for {walls.Count} walls");
        // Every room was found from its walls: 16 m² less the walls' halves.
        foreach (var r in rooms) Assert.Equal(3.8 * 3.8, Area(large, r), 6);
        output.WriteLine($"a room's own reads: {RoomReads(large)}; shared groups {m.SharedGroups} holding {m.SharedReads} reads; all own reads {m.Reads}");
    }

    [Fact]
    public void A_wall_moved_still_builds_again_the_rooms_that_read_it_through_their_storeys_free_space_and_an_undo_finds_them_again()
    {
        var (f, rooms, walls) = Tower(2, 3);
        // Kept for undo from the first entity (a test-sized model), as a large model keeps them.
        f.Session.Tuning = SessionTuning.Desktop with { MemoFromEntities = 0 };
        f.Session.Load([.. f.Model.Entities], [.. f.Model.Relations], null);
        // The cross wall between the first two rooms of the ground floor.
        var cross = walls.First(w => Walls.Start(f.Model.Get(w)!).X is > 3.9 and < 4.1 && Walls.End(f.Model.Get(w)!).X is > 3.9 and < 4.1);
        Assert.Contains(rooms[0], f.Session.DependentsOf(cross));
        Assert.Contains(rooms[1], f.Session.DependentsOf(cross));
        f.Run("element.transform", new JsonObject { ["ids"] = new JsonArray(cross), ["op"] = "move", ["by"] = new JsonArray(1, 0) });
        Assert.Equal(4.8 * 3.8, Area(f, rooms[0]), 6);
        Assert.Equal(2.8 * 3.8, Area(f, rooms[1]), 6);
        // The storey above is not touched by its rooms' areas.
        Assert.Equal(3.8 * 3.8, Area(f, rooms[3]), 6);
        var made = f.Session.BuildsMade;
        f.Session.Undo();
        Assert.Equal(3.8 * 3.8, Area(f, rooms[0]), 6);
        Assert.Equal(3.8 * 3.8, Area(f, rooms[1]), 6);
        // The rooms' earlier builds are taken back (their stamps, their storey's shared reads included, hold again): nothing of
        // the ground floor's rooms is built anew.
        Assert.True(f.Session.BuildsMade - made < rooms.Count / 2, $"{f.Session.BuildsMade - made} builds made by the undo");
    }

    [Fact]
    public void A_separation_line_moved_builds_again_the_rooms_of_its_storey_only()
    {
        var (f, rooms, _) = Tower(2, 3);
        var divider = f.Model.OfClass(RoomDividers.Class).First(e => Spatial.StoreyOf(f.Model, e.Id)?.Id == Spatial.StoreyOf(f.Model, rooms[0])?.Id);
        // A line across the first room splits it in two.
        f.Run("architecture.updateRoomDivider", new JsonObject { ["id"] = divider.Id, ["kind"] = "line", ["points"] = new JsonArray(new JsonArray(2, 0.1), new JsonArray(2, 3.9)) });
        Assert.Equal(1.9 * 3.8, Area(f, rooms[0]), 6);
        Assert.Equal(3.8 * 3.8, Area(f, rooms[3]), 6);
    }

    /// <summary>
    /// A time budget (decision 2346): a tower of 12 storeys and 240 rooms built again whole (as an open builds it) in a time that
    /// grows with the model, not with its square; the budget is many times what it takes on a laptop, so only a search over every
    /// element per element (what the rooms and the gates did, forum topic 391) trips it. Raise it only with a measure that says why.
    /// </summary>
    [Fact]
    public void A_tower_is_built_again_in_a_time_that_grows_with_it_not_with_its_square()
    {
        double Seconds(int storeys)
        {
            var (f, _, _) = Tower(storeys, 20);
            var (entities, relations) = (f.Model.Entities.ToList(), f.Model.Relations.ToList());
            var clock = Stopwatch.StartNew();
            f.Session.Load(entities, relations, null);
            return clock.Elapsed.TotalSeconds;
        }
        Seconds(1);
        var (three, twelve) = (Seconds(3), Seconds(12));
        output.WriteLine($"3 storeys {three:0.00} s, 12 storeys {twelve:0.00} s");
        Assert.True(twelve < 30, $"12 storeys took {twelve:0.0} s");
        // Four times the model: well under sixteen times the time (some of it is fixed).
        Assert.True(twelve < Math.Max(1, three) * 8, $"3 storeys {three:0.00} s, 12 storeys {twelve:0.00} s");
    }
}
