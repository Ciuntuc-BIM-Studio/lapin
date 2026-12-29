using System.Text.Json.Nodes;
using Lapin.Architecture;
using Lapin.Drafting;
using Lapin.Geometry;
using Lapin.Model;
using Lapin.Platform;

namespace Lapin.Engine.Tests;

/// <summary>
/// Forum topic 404, post 8 (decision 4947): a permanent dimension's value typed with an element selected moves that element when
/// exactly one end of the segment holds on it, the other end staying where it is; with nothing selected (no <c>move</c>) the
/// dimension drives as before (its second end, and what follows in a string). A door or window slides along its wall, the wall
/// staying. Refused, with a reason, and nothing changed: the selected element at neither end or at both, pinned, in a group, a
/// segment that would cross its neighbour, an opening that would leave its wall. One undo step. The query names what moves.
/// </summary>
public class DimensionMoverTests
{
    static Fixture F() => new(new ArchitectureModule(), new DraftingModule());
    static string Plan(Fixture f) => "plan:" + f.Storey;
    static double X(Fixture f, string wall) => Math.Round(f.Model.Get(wall)!.Attrs["start"]![0]!.GetValue<double>(), 6);
    static List<double> Values(Fixture f, string id) =>
        f.Session.Query("drafting.dimension", new JsonObject { ["id"] = id })!["values"]!.AsArray().Select(x => Math.Round((double)x!, 6)).ToList();
    static JsonArray Pts(params (double X, double Y)[] p) => new(p.Select(q => (JsonNode)new JsonArray(q.X, q.Y)).ToArray());
    static string Dim(Fixture f, JsonArray pts, (double X, double Y) at) =>
        (string)f.Run("drafting.addDimension", new JsonObject { ["viewId"] = Plan(f), ["pts"] = pts, ["at"] = new JsonArray(at.X, at.Y) })!["id"]!;
    static void Drive(Fixture f, string id, double value, string? move = null, int segment = 0)
    {
        var a = new JsonObject { ["id"] = id, ["value"] = value, ["segment"] = segment };
        if (move != null) a["move"] = move;
        f.Run("drafting.setDimensionValue", a);
    }
    static JsonObject Info(Fixture f, string id, string? move = null, int segment = 0)
    {
        var a = new JsonObject { ["id"] = id, ["segment"] = segment };
        if (move != null) a["move"] = move;
        return (JsonObject)f.Session.Query("drafting.dimension", a)!;
    }
    static string Refused(Fixture f, string id, double value, string move, int segment = 0)
    {
        var before = f.Model.Entities.Select(e => e.Attrs.ToJsonString()).ToList();
        var ex = Assert.Throws<CommandException>(() => Drive(f, id, value, move, segment));
        Assert.Equal(before, f.Model.Entities.Select(e => e.Attrs.ToJsonString()).ToList());
        return ex.Message;
    }

    [Fact]
    public void With_nothing_selected_the_second_end_moves_as_before()
    {
        var f = F();
        var (a, b) = (f.Wall(0, 0, 0, 4), f.Wall(3, 0, 3, 4));
        var id = Dim(f, Pts((0, 2), (3, 2)), (0, 6));
        Drive(f, id, 4);
        Assert.Equal((0.0, 4.0), (X(f, a), X(f, b)));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void The_selected_wall_moves_whichever_end_it_is_and_the_other_stays(bool reversed)
    {
        var f = F();
        var (a, b) = (f.Wall(0, 0, 0, 4), f.Wall(3, 0, 3, 4));
        var id = Dim(f, reversed ? Pts((3, 2), (0, 2)) : Pts((0, 2), (3, 2)), (0, 6));
        // The first wall (x = 0) selected: it moves away from the other, which stays at 3.
        Drive(f, id, 4, move: a);
        Assert.Equal((-1.0, 3.0), (X(f, a), X(f, b)));
        Assert.Equal([4.0], Values(f, id));
        // One undo step puts it back.
        f.Session.Undo();
        Assert.Equal((0.0, 3.0), (X(f, a), X(f, b)));
        // The second selected: it moves, the first stays.
        Drive(f, id, 2.5, move: b);
        Assert.Equal((0.0, 2.5), (X(f, a), X(f, b)));
    }

    [Fact]
    public void In_a_string_only_the_selected_element_moves_and_a_segment_that_would_cross_its_neighbour_is_refused()
    {
        var f = F();
        var walls = new[] { 0.0, 3, 7, 10 }.Select(x => f.Wall(x, 0, x, 4)).ToList();
        var id = Dim(f, Pts((0, 2), (3, 2), (7, 2), (10, 2)), (0, 6));
        // Nothing selected: what follows is pushed along (as before).
        Drive(f, id, 5, segment: 1);
        Assert.Equal([0.0, 3, 8, 11], walls.Select(w => X(f, w)));
        f.Session.Undo();
        // The wall at 7 selected: it alone moves, the one at 10 stays (its segment shortens).
        Drive(f, id, 5, move: walls[2], segment: 1);
        Assert.Equal([0.0, 3, 8, 10], walls.Select(w => X(f, w)));
        Assert.Equal([3.0, 5, 2], Values(f, id));
        // 7.5 would take it to 10.5, past the wall at 10: refused, nothing moved.
        Assert.Contains("cross", Refused(f, id, 7.5, walls[2], segment: 1));
        // The wall at 3 selected for the same segment: it moves the other way, the one at 7 stays.
        Drive(f, id, 6, move: walls[1], segment: 1);
        Assert.Equal([0.0, 2, 8, 10], walls.Select(w => X(f, w)));
    }

    [Fact]
    public void An_element_at_neither_end_pinned_or_grouped_is_refused_with_a_reason()
    {
        var f = F();
        var (a, b, c) = (f.Wall(0, 0, 0, 4), f.Wall(3, 0, 3, 4), f.Wall(6, 0, 6, 4));
        var id = Dim(f, Pts((0, 2), (3, 2)), (0, 6));
        Assert.Contains("neither end", Refused(f, id, 4, c));
        f.Run("element.pin", new JsonObject { ["ids"] = new JsonArray(b) });
        Assert.Contains("pinned", Refused(f, id, 4, b));
        f.Run("group.create", new JsonObject { ["ids"] = new JsonArray(a) });
        Assert.Contains("group", Refused(f, id, 4, a));
    }

    [Fact]
    public void Both_ends_on_the_selected_element_is_refused()
    {
        var f = F();
        var (a, _) = (f.Wall(0, 0, 0, 4), f.Wall(3, 0, 3, 4));
        // Along the wall's axis, from one point of it to another.
        var id = Dim(f, Pts((0, 1), (0, 3)), (-2, 2));
        Assert.Contains("Both ends", Refused(f, id, 3, a));
    }

    /// <summary>A wall along x from 0 to 8 with a door at 3, and a free-standing wall across at x = 10; a dimension from the door's right jamb to it.</summary>
    static (string Wall, string Door, string Far, string Dim, double W) DoorToWall(Fixture f)
    {
        var wall = f.Wall(0, 0, 8, 0);
        var far = f.Wall(10, -2, 10, 2);
        var door = (string)f.Run("architecture.addDoor", new JsonObject { ["wallId"] = wall, ["along"] = 3 })!["id"]!;
        var w = Openings.Place(f.Model, Openings.OpeningOf(f.Model, door)!).Width;
        var id = Dim(f, Pts((3 + w / 2, 0), (10, 0)), (5, 2));
        Assert.Equal(["opening", "axis"], Info(f, id)["holds"]!.AsArray().Select(h => (string?)h));
        return (wall, door, far, id, w);
    }

    static double Along(Fixture f, string door) => Math.Round(Openings.Place(f.Model, Openings.OpeningOf(f.Model, door)!).Along, 6);

    [Fact]
    public void A_selected_door_slides_along_its_wall_and_the_walls_stay()
    {
        var f = F();
        var (wall, door, far, id, w) = DoorToWall(f);
        var value = 10 - (3 + w / 2);
        Drive(f, id, value - 1, move: door);
        Assert.Equal(4, Along(f, door));
        Assert.Equal((0.0, 10.0), (X(f, wall), X(f, far)));
        Assert.Equal(8, Math.Round(f.Model.Get(wall)!.Attrs["end"]![0]!.GetValue<double>(), 6));
        // Nothing selected: the far wall moves (the second end), the door stays.
        f.Session.Undo();
        Drive(f, id, value - 1);
        Assert.Equal(3, Along(f, door));
        Assert.Equal(9, X(f, far));
    }

    [Fact]
    public void A_door_that_would_leave_its_wall_is_refused()
    {
        var f = F();
        var (_, door, _, id, w) = DoorToWall(f);
        // 1.5 m from the far wall: the door's centre at 8.5 - w/2, its right jamb at 8.5, past the wall's end at 8.
        Assert.Contains("leave its wall", Refused(f, id, 1.5, door));
    }

    [Fact]
    public void The_query_names_what_moves_and_what_stays()
    {
        var f = F();
        var (_, door, far, id, _) = DoorToWall(f);
        var chosen = Info(f, id, move: door);
        Assert.Equal(door, (string)chosen["moves"]![0]!["id"]!);
        Assert.Equal(f.Model.Get(door)!.Name, (string)chosen["moves"]![0]!["name"]!);
        Assert.Equal(far, (string)chosen["stays"]![0]!["id"]!);
        Assert.Null(chosen["refused"]);
        // Nothing selected: the far wall moves, the door stays.
        var plain = Info(f, id);
        Assert.Equal(far, (string)plain["moves"]![0]!["id"]!);
        // Each end's elements (the ids a selection holds: a door for its opening).
        Assert.Contains(door, plain["ends"]![0]!.AsArray().Select(x => (string)x!));
        // Selected at neither end: the reason, before anything is typed.
        Assert.Contains("neither end", (string)Info(f, id, move: "nope")["refused"]!);
    }
}
