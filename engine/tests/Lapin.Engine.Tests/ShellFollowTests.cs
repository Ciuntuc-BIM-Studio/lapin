using System.Text.Json.Nodes;
using Lapin.Architecture;
using Lapin.Architecture.Shell;
using Lapin.Drafting;
using Lapin.Model;
using Lapin.Platform;
using Lapin.Studio;
using Xunit;

namespace Lapin.Engine.Tests;

/// <summary>
/// Two-way edits (docs/plan-shell-volume.md §2.6a, decision 3756): a wall the shell built, moved by hand, goes back into the shell
/// on the next apply instead of the conflict question: a free knife's wall moves the knife, an offset knife's wall its offset, a wall
/// on an axis asks whether to move the axis or keep the wall; anything else changed by hand still asks Replace / Keep mine / Stop.
/// </summary>
public class ShellFollowTests
{
    static (Fixture F, string Shell, string P, string[] Ax) Project()
    {
        var f = new Fixture(new ArchitectureModule(), new DraftingModule(), new StudioModule());
        var first = Spatial.Storeys(f.Model).First();
        f.Run("storey.update", new JsonObject { ["id"] = first.Id, ["name"] = "P", ["elevation"] = 0, ["height"] = 3 });
        foreach (var extra in Spatial.Storeys(f.Model).Skip(1).ToList()) f.Run("element.delete", new JsonObject { ["ids"] = new JsonArray(extra.Id) });
        f.Run("drafting.makeGrid", new JsonObject { ["x"] = new JsonArray(6, 6), ["y"] = new JsonArray(9) });
        var id = (string)f.Run("architecture.createShell", new JsonObject { ["rectangle"] = new JsonArray(0, 0, 12, 9) })!["id"]!;
        var ax = Read(f, id)["axes"]!["x"]!.AsArray().Select(a => (string)a!["name"]!).ToArray();
        return (f, id, first.Id, ax);
    }

    static JsonObject Read(Fixture f, string id) => f.Session.Query("architecture.readShell", new JsonObject { ["id"] = id })!.AsObject();
    static JsonObject Op(Fixture f, string id, JsonObject op) => f.Run("architecture.editShell", new JsonObject { ["id"] = id, ["op"] = op })!.AsObject();
    static string KnifeWall(Fixture f, string id, string storey, string knife) =>
        (string)Read(f, id)["storeys"]!.AsArray().Single(s => (string?)s!["storeyId"] == storey)!["built"]!["knives"]![knife]!.AsArray()[0]!;
    static JsonObject Knife(Fixture f, string id, string knife) => f.Model.Get(id)!.Attrs["knives"]!.AsArray().Single(k => (string?)k!["id"] == knife)!.AsObject();

    [Fact]
    public void A_free_knifes_wall_moved_by_hand_moves_the_knife_and_an_offset_knifes_its_offset()
    {
        var (f, id, p, ax) = Project();
        Op(f, id, new JsonObject { ["op"] = "knife", ["id"] = "k1", ["dir"] = "y", ["at"] = 4, ["storeyId"] = p });
        Op(f, id, new JsonObject { ["op"] = "knife", ["id"] = "k2", ["dir"] = "x", ["axis"] = ax[1], ["offset"] = 1.5, ["storeyId"] = p });
        Assert.True((bool)f.Run("architecture.applyShell", new JsonObject { ["id"] = id })!["built"]!);
        var (w1, w2) = (KnifeWall(f, id, p, "k1"), KnifeWall(f, id, p, "k2"));
        var (s1, s2) = (Walls.Start(f.Model.Get(w1)!), Walls.Start(f.Model.Get(w2)!));
        // Moved by hand: k1's wall 0.5 m north, k2's 0.5 m east.
        ShellLegacy.ByHand(f, "architecture.updateWall", new JsonObject { ["id"] = w1, ["y1"] = 4.5, ["y2"] = 4.5 });
        ShellLegacy.ByHand(f, "architecture.updateWall", new JsonObject { ["id"] = w2, ["x1"] = s2.X + 0.5, ["x2"] = s2.X + 0.5 });
        var edited = f.Session.Query("architecture.shellEdited", new JsonObject { ["id"] = id })!;
        Assert.Equal(2, edited["follows"]!.AsArray().Count);
        Assert.Empty(edited["edited"]!.AsArray());
        // Applied with the question on: nothing asked, the knives took the moves, the walls built there with their ids.
        var r = f.Run("architecture.applyShell", new JsonObject { ["id"] = id, ["conflict"] = "ask" })!;
        Assert.Null(r["conflict"]);
        Assert.True((bool)r["built"]!, r.ToJsonString());
        Assert.Equal(4.5, (double)Knife(f, id, "k1")["at"]!, 6);
        Assert.Equal(2.0, (double)Knife(f, id, "k2")["offset"]!, 6);
        Assert.Equal(ax[1], (string?)Knife(f, id, "k2")["axis"]);
        Assert.Equal(4.5, Walls.Start(f.Model.Get(w1)!).Y, 6);
        Assert.Equal(s2.X + 0.5, Walls.Start(f.Model.Get(w2)!).X, 6);
        Assert.Empty(f.Session.Query("architecture.shellEdited", new JsonObject { ["id"] = id })!["follows"]!.AsArray());
        _ = s1;
    }

    [Fact]
    public void A_wall_on_an_axis_moved_by_hand_asks_whether_to_move_the_axis_or_keep_the_wall()
    {
        var (f, id, p, ax) = Project();
        Assert.True((bool)f.Run("architecture.applyShell", new JsonObject { ["id"] = id })!["built"]!);
        var w = KnifeWall(f, id, p, ShellKnives.AxisId(ax[1]));
        ShellLegacy.ByHand(f, "architecture.updateWall", new JsonObject { ["id"] = w, ["x1"] = 6.5, ["x2"] = 6.5 });
        // Asked: the axis, how far; nothing changes.
        var r = f.Run("architecture.applyShell", new JsonObject { ["id"] = id, ["conflict"] = "ask", ["spec"] = ShellModel.SpecOf(f.Model.Get(id)!) })!;
        var q = r["axes"]!.AsArray().Single()!;
        Assert.Equal(ax[1], (string)q["axis"]!);
        Assert.Equal(0.5, (double)q["by"]!, 6);
        Assert.False((bool)r["built"]!);
        Assert.Equal(6.5, Walls.Start(f.Model.Get(w)!).X, 6);
        // Keep the wall: it stays where it was put, kept by every later build.
        var keep = f.Run("architecture.buildShell", new JsonObject { ["id"] = id, ["conflict"] = "ask", ["axes"] = new JsonObject { [ax[1]] = "keep" } })!;
        Assert.True((bool)keep["built"]!, keep.ToJsonString());
        Assert.Equal(6.5, Walls.Start(f.Model.Get(w)!).X, 6);
        Assert.Contains(f.Model.Get(id)!.Attrs["built"]!["kept"]!.AsArray(), x => (string?)x == w);
        Assert.Equal(6, Read(f, id)["axes"]!["x"]![1]!["at"]!.GetValue<double>(), 6);
    }

    [Fact]
    public void Moving_the_axis_takes_the_wall_with_it_and_other_hand_edits_still_ask()
    {
        var (f, id, p, ax) = Project();
        Assert.True((bool)f.Run("architecture.applyShell", new JsonObject { ["id"] = id })!["built"]!);
        var w = KnifeWall(f, id, p, ShellKnives.AxisId(ax[1]));
        ShellLegacy.ByHand(f, "architecture.updateWall", new JsonObject { ["id"] = w, ["x1"] = 6.5, ["x2"] = 6.5 });
        var r = f.Run("architecture.applyShell", new JsonObject { ["id"] = id, ["conflict"] = "ask", ["axes"] = new JsonObject { [ax[1]] = "move" } })!;
        Assert.True((bool)r["built"]!, r.ToJsonString());
        Assert.Equal(6.5, Read(f, id)["axes"]!["x"]![1]!["at"]!.GetValue<double>(), 6);
        Assert.Equal(6.5, Walls.Start(f.Model.Get(w)!).X, 6);
        Assert.Empty(f.Session.Query("architecture.shellEdited", new JsonObject { ["id"] = id })!["edited"]!.AsArray());
        // A wall renamed is no move: the question as before.
        var side = (string)Read(f, id)["storeys"]![0]!["built"]!["walls"]!.AsObject().First().Value![0]!;
        ShellLegacy.ByHand(f, "element.rename", new JsonObject { ["id"] = side, ["name"] = "Mine" });
        Op(f, id, new JsonObject { ["op"] = "knife", ["dir"] = "y", ["at"] = 3, ["storeyId"] = p });
        var c = f.Run("architecture.applyShell", new JsonObject { ["id"] = id, ["conflict"] = "ask" })!;
        Assert.Contains(c["conflict"]!.AsArray(), x => (string?)x!["id"] == side);
    }
}
