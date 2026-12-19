using System.Text.Json.Nodes;
using Lapin.Architecture;
using Lapin.Model;
using Lapin.Platform;

namespace Lapin.Engine.Tests;

/// <summary>
/// GitHub #256: a door in a wall drawn right to left moved with the wall's start grip and stayed put with its end grip, nothing
/// constraining it. Openings are stored from the wall's start; a wall whose start alone moves now keeps them as far from its end.
/// </summary>
public sealed class WallStartGripOpeningTests
{
    static double DoorX(Fixture f, string wall, string door)
    {
        var w = f.Model.Get(wall)!;
        var along = Openings.OpeningOf(f.Model, door)!.Num("along");
        var a = Walls.Start(w);
        var d = Walls.End(w) - a;
        return (a + d * (along / d.Length)).X;
    }

    [Fact]
    public void A_door_stays_where_it_stands_whichever_end_of_its_wall_is_dragged_out()
    {
        var f = new Fixture(new ArchitectureModule());
        // Drawn right to left: the start on the right (x 6), the end on the left (x 0); the door 2 m from the start, at x 4.
        var wall = f.Wall(6, 0, 0, 0);
        var door = (string)f.Run("architecture.addDoor", new JsonObject { ["wallId"] = wall, ["along"] = 2 })!["id"]!;
        Assert.Equal(4, DoorX(f, wall, door), 9);

        // The end (left) dragged 1 m out: the door stays at x 4, 2 m from the start, as before.
        f.Run("architecture.updateWall", new JsonObject { ["id"] = wall, ["x2"] = -1 });
        Assert.Equal(4, DoorX(f, wall, door), 9);
        Assert.Equal(2, Openings.OpeningOf(f.Model, door)!.Num("along"), 9);

        // The start (right) dragged 1 m out: the door stays at x 4 too, now 3 m from the start (it went to x 5 with the start).
        f.Run("architecture.updateWall", new JsonObject { ["id"] = wall, ["x1"] = 7 });
        Assert.Equal(4, DoorX(f, wall, door), 9);
        Assert.Equal(3, Openings.OpeningOf(f.Model, door)!.Num("along"), 9);

        // Pulled back in 2.5 m by its start: still at x 4, 0.5 m from the start.
        f.Run("architecture.updateWall", new JsonObject { ["id"] = wall, ["x1"] = 4.5 });
        Assert.Equal(4, DoorX(f, wall, door), 9);
        Assert.Equal(0.5, Openings.OpeningOf(f.Model, door)!.Num("along"), 9);

        // Further in, past the door: refused, the wall and the door as they were.
        Assert.Throws<CommandException>(() => f.Run("architecture.updateWall", new JsonObject { ["id"] = wall, ["x1"] = 4.2 }));
        Assert.Equal(4.5, Walls.Start(f.Model.Get(wall)!).X, 9);
        Assert.Equal(0.5, Openings.OpeningOf(f.Model, door)!.Num("along"), 9);

        // One undo step: undone, the door 3 m from the start of the wall from x 7 again.
        f.Session.Undo();
        Assert.Equal(7, Walls.Start(f.Model.Get(wall)!).X, 9);
        Assert.Equal(3, Openings.OpeningOf(f.Model, door)!.Num("along"), 9);

        // The whole wall moved (both ends): the door goes with it.
        f.Run("architecture.updateWall", new JsonObject { ["id"] = wall, ["x1"] = 8, ["x2"] = 0 });
        Assert.Equal(5, DoorX(f, wall, door), 9);
    }

    [Fact]
    public void Two_close_openings_keep_their_places_when_the_start_is_dragged()
    {
        var f = new Fixture(new ArchitectureModule());
        var wall = f.Wall(0, 0, 8, 0);
        var a = (string)f.Run("architecture.addWallOpening", new JsonObject { ["wallId"] = wall, ["along"] = 2, ["width"] = 1, ["height"] = 2 })!["id"]!;
        var b = (string)f.Run("architecture.addWallOpening", new JsonObject { ["wallId"] = wall, ["along"] = 3.1, ["width"] = 1, ["height"] = 2 })!["id"]!;
        // The start dragged 1.2 m back: each 1.2 m further from it, neither taken for running into the other on the way.
        f.Run("architecture.updateWall", new JsonObject { ["id"] = wall, ["x1"] = -1.2 });
        Assert.Equal(3.2, f.Model.Get(a)!.Num("along"), 9);
        Assert.Equal(4.3, f.Model.Get(b)!.Num("along"), 9);
    }

    [Fact]
    public void A_joined_neighbour_dragging_the_start_leaves_the_door_in_place()
    {
        var f = new Fixture(new ArchitectureModule());
        // An L: wall A from (0,0) to (6,0) with a door at x 2; wall B from (0,4) down to (0,0), its end joined to A's start.
        var a = f.Wall(0, 0, 6, 0);
        var b = f.Wall(0, 4, 0, 0);
        Assert.Contains(Joins.Of(f.Model, a), j => Joins.Other(j, a) == b);
        var door = (string)f.Run("architecture.addDoor", new JsonObject { ["wallId"] = a, ["along"] = 2 })!["id"]!;
        // B moved 1 m left: its end takes A's start to x -1, A longer by 1 m; the door stays at x 2.
        f.Run("architecture.updateWall", new JsonObject { ["id"] = b, ["x1"] = -1, ["x2"] = -1 });
        Assert.Equal(-1, Walls.Start(f.Model.Get(a)!).X, 6);
        Assert.Equal(2, DoorX(f, a, door), 6);
    }
}
