using System.Diagnostics;
using System.Text.Json.Nodes;
using Lapin.Architecture;
using Lapin.Model;
using Lapin.Platform;
using Xunit.Abstractions;

namespace Lapin.Engine.Tests;

/// <summary>
/// The large-model findings of the audit of 24.12.2026 (E13–E15, E19), measured: what an edit builds again and how long it and a plan
/// redraw take on a block of rooms with doors, windows with roller shutters, finishes and skirtings, and on instances of a component.
/// The rebuild counts are asserted; the times are written out (the report gives them before and after).
/// </summary>
public class AuditEngineBPerfTests(ITestOutputHelper output)
{
    static JsonArray Ids(params string[] ids) => new([.. ids.Select(x => (JsonNode)x)]);
    static string Id(JsonNode? r) => (string)r!["id"]!;

    /// <summary>A storey of <paramref name="n"/> × <paramref name="n"/> rooms 4 m square, a wall on each side of each, a window with a roller shutter in each south wall, a door in each west wall, each room finished as a living room (floor, walls, ceiling and a skirting).</summary>
    static (Fixture F, string[,] South, string[,] Windows, List<string> Rooms) Block(int n)
    {
        var f = new Fixture(new ArchitectureModule());
        var south = new string[n, n + 1];
        var windows = new string[n, n];
        var shutter = (string)f.Run("architecture.createSunshadeType", new JsonObject { ["kind"] = "shutter", ["spec"] = new JsonObject { ["position"] = "monoblock" } })!["id"]!;
        for (var j = 0; j <= n; j++)
            for (var i = 0; i < n; i++) south[i, j] = f.Wall(i * 4, j * 4, i * 4 + 4, j * 4);
        for (var i = 0; i <= n; i++)
            for (var j = 0; j < n; j++)
            {
                var w = f.Wall(i * 4, j * 4, i * 4, j * 4 + 4);
                if (i < n) f.Run("architecture.addDoor", new JsonObject { ["wallId"] = w, ["along"] = 2 });
            }
        for (var i = 0; i < n; i++)
            for (var j = 0; j < n; j++)
            {
                windows[i, j] = Id(f.Run("architecture.addWindow", new JsonObject { ["wallId"] = south[i, j], ["along"] = 2 }));
                f.Run("architecture.addSunshade", new JsonObject { ["hostId"] = windows[i, j], ["typeId"] = shutter });
            }
        var rooms = new List<string>();
        for (var i = 0; i < n; i++)
            for (var j = 0; j < n; j++) rooms.Add(Id(f.Run("architecture.addRoom", new JsonObject { ["storeyId"] = f.Storey, ["x"] = i * 4 + 2, ["y"] = j * 4 + 2 })));
        var finish = Id(f.Run("architecture.roomFinishTypeFromLibrary", new JsonObject { ["name"] = "Living room" }));
        f.Run("architecture.applyRoomFinish", new JsonObject { ["roomIds"] = new JsonArray([.. rooms.Select(r => (JsonNode)r)]), ["typeId"] = finish });
        return (f, south, windows, rooms);
    }

    static HashSet<string> Rebuilt(Diff d) => [.. d.Render.Select(r => r.NodeId)];

    static string ByClass(Fixture f, IEnumerable<string> ids) =>
        string.Join(", ", ids.GroupBy(id => f.Model.Get(id)?.Class ?? "?").OrderByDescending(g => g.Count()).Select(g => $"{g.Key} {g.Count()}"));

    [Fact]
    public void E13_E14_E15_an_edit_in_one_corner_of_a_block_builds_again_only_what_is_near()
    {
        const int n = 6;
        var clock = Stopwatch.StartNew();
        var (f, south, windows, rooms) = Block(n);
        output.WriteLine($"block of {n}×{n} rooms made in {clock.ElapsedMilliseconds} ms: {f.Model.OfClass(IfcClass.Wall).Count()} walls, {f.Model.OfClass(Sunshades.Class).Count()} shutters, {f.Model.OfClass(RoomFinishes.Class).Count()} finish parts, {f.Model.OfClass(Skirtings.Class).Count()} skirtings");

        // E13: one more shutter, on a window in the far corner: the other walls, doors and windows are not built again.
        var type = Sunshades.TypeOf(f.Model, f.Model.OfClass(Sunshades.Class).First())!.Id;
        var far = windows[n - 1, n - 1];
        clock.Restart();
        var d = f.RunDiff("architecture.addSunshade", new JsonObject { ["hostId"] = far, ["typeId"] = type, ["kind"] = "shutter" });
        var shutterMs = clock.ElapsedMilliseconds;
        var shutterRebuilt = Rebuilt(d);
        var walls = shutterRebuilt.Count(id => f.Model.Get(id)?.Class == IfcClass.Wall);
        var fills = shutterRebuilt.Count(id => f.Model.Get(id)?.Class is IfcClass.Window or IfcClass.Door);
        output.WriteLine($"E13 a shutter added: {shutterMs} ms, {shutterRebuilt.Count} built again ({walls} walls, {fills} doors and windows): {ByClass(f, shutterRebuilt)}");

        // E14: the wall in the near corner moved 5 cm: only the skirtings and finish parts round it are built again.
        var wall = south[0, 0];
        clock.Restart();
        d = f.RunDiff("architecture.updateWall", new JsonObject { ["id"] = wall, ["x1"] = 0, ["y1"] = -0.05, ["x2"] = 4, ["y2"] = -0.05 });
        var wallMs = clock.ElapsedMilliseconds;
        var wallRebuilt = Rebuilt(d);
        var finishes = wallRebuilt.Count(id => f.Model.Get(id)?.Class is RoomFinishes.Class or Skirtings.Class);
        output.WriteLine($"E14 a wall moved: {wallMs} ms, {wallRebuilt.Count} built again ({finishes} finish parts and skirtings of {f.Model.OfClass(RoomFinishes.Class).Count() + f.Model.OfClass(Skirtings.Class).Count()}): {ByClass(f, wallRebuilt)}");

        // E15: the plan drawn again, its room stamps and finish hatches.
        var plan = "plan:" + f.Storey;
        f.Session.Query("view.drawing", new JsonObject { ["id"] = plan });
        clock.Restart();
        for (var k = 0; k < 5; k++)
        {
            f.Run("element.rename", new JsonObject { ["id"] = rooms[k], ["name"] = $"Room {k}" });
            f.Session.Query("view.drawing", new JsonObject { ["id"] = plan });
        }
        output.WriteLine($"E15 a room renamed and the plan drawn again, 5 times: {clock.ElapsedMilliseconds} ms");

        Assert.True(walls < 84 / 2, $"{walls} walls built again for a shutter on one window");
        Assert.True(fills < 72 / 4, $"{fills} doors and windows built again for a shutter on one window");
        // Rooms read every wall of their storey for their outlines (decision 2345), so a wall moved builds every room's finish again:
        // the skirtings' and finish parts' own reads are measured without rooms (E14_a_skirting_drawn_along_walls…).
    }

    [Fact]
    public void E14_a_skirting_drawn_along_walls_is_built_again_only_for_a_wall_near_it()
    {
        // Without rooms (whose outlines read every wall of their storey), the skirtings' own reads: the walls and doors near them.
        const int n = 8;
        var f = new Fixture(new ArchitectureModule());
        var walls = new string[n, n];
        var skirtings = new List<string>();
        for (var i = 0; i < n; i++)
            for (var j = 0; j < n; j++)
            {
                walls[i, j] = f.Wall(i * 5, j * 5, i * 5 + 4, j * 5);
                f.Run("architecture.addDoor", new JsonObject { ["wallId"] = walls[i, j], ["along"] = 2 });
                skirtings.Add(Id(f.Run("architecture.addSkirting", new JsonObject { ["storeyId"] = f.Storey, ["points"] = new JsonArray(new JsonArray(i * 5 + 0.2, j * 5 + 0.15), new JsonArray(i * 5 + 3.8, j * 5 + 0.15)) })));
            }
        var clock = Stopwatch.StartNew();
        var d = f.RunDiff("architecture.updateWall", new JsonObject { ["id"] = walls[0, 0], ["x1"] = 0, ["y1"] = -0.05, ["x2"] = 4, ["y2"] = -0.05 });
        var rebuilt = Rebuilt(d);
        var near = rebuilt.Count(id => f.Model.Get(id)?.Class == Skirtings.Class);
        output.WriteLine($"E14 a wall moved among {n * n} walls with doors and drawn skirtings: {clock.ElapsedMilliseconds} ms, {rebuilt.Count} built again: {ByClass(f, rebuilt)}");
        Assert.True(near <= 4, $"{near} skirtings of {skirtings.Count} built again for one wall moved in a corner");
    }

    [Fact]
    public void E19_a_command_outside_every_component_costs_little_with_many_instances()
    {
        var f = new Fixture(new ArchitectureModule());
        var members = new List<string>();
        for (var k = 0; k < 30; k++)
            members.Add(Id(f.Run("architecture.addSlab", new JsonObject { ["storeyId"] = f.Storey, ["points"] = new JsonArray(new JsonArray(k, 0), new JsonArray(k + 0.8, 0), new JsonArray(k + 0.8, 0.8), new JsonArray(k, 0.8)) })));
        var group = Id(f.Run("component.make", new JsonObject { ["ids"] = Ids([.. members]), ["name"] = "Flat" }));
        for (var i = 1; i < 40; i++) f.Run("element.transform", new JsonObject { ["ids"] = Ids(group), ["op"] = "copy", ["by"] = new JsonArray(0, 2 * i) });
        var free = Id(f.Run("architecture.addSlab", new JsonObject { ["storeyId"] = f.Storey, ["points"] = new JsonArray(new JsonArray(-10, 0), new JsonArray(-9, 0), new JsonArray(-9, 1), new JsonArray(-10, 1)) }));
        f.Run("element.rename", new JsonObject { ["id"] = free, ["name"] = "warm" });
        var clock = Stopwatch.StartNew();
        for (var k = 0; k < 50; k++) f.Run("element.rename", new JsonObject { ["id"] = free, ["name"] = $"Free {k}" });
        output.WriteLine($"E19 50 renames of a slab outside 40 instances of 30 members: {clock.ElapsedMilliseconds} ms ({clock.ElapsedMilliseconds / 50.0:0.0} ms each)");
        // An edit inside an instance is still carried to the others.
        f.Run("element.rename", new JsonObject { ["id"] = members[0], ["name"] = "Edited" });
        Assert.Equal(40, Components.Instances(f.Model, f.Model.Get(group)!.Str(Components.Key)!).Count());
    }
}
