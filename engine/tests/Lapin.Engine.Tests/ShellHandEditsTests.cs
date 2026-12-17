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
/// More hand edits that go back into the shell (docs/plan-shell-volume.md, the hand edits' status): edit mode's draft taking the
/// moves in once (never twice on Apply), a free knife kept exactly where its wall was put when the user says so, a wall on the
/// footprint's side pushing the side (the whole of it, or the part its walls were), and a notebook's <c>shell:</c> layout taking
/// the moves back as Apply does instead of asking.
/// </summary>
public class ShellHandEditsTests
{
    static (Fixture F, string Shell, string P) Project(bool two = false)
    {
        var f = new Fixture(new ArchitectureModule(), new DraftingModule(), new StudioModule());
        var first = Spatial.Storeys(f.Model).First();
        f.Run("storey.update", new JsonObject { ["id"] = first.Id, ["name"] = "P", ["elevation"] = 0, ["height"] = 3 });
        foreach (var extra in Spatial.Storeys(f.Model).Skip(1).ToList()) f.Run("element.delete", new JsonObject { ["ids"] = new JsonArray(extra.Id) });
        if (two) f.Run("storey.create", new JsonObject { ["name"] = "E", ["elevation"] = 3, ["height"] = 3 });
        var id = (string)f.Run("architecture.createShell", new JsonObject { ["name"] = "Body", ["rectangle"] = new JsonArray(0, 0, 12, 9) })!["id"]!;
        return (f, id, first.Id);
    }

    static JsonObject Read(Fixture f, string id) => f.Session.Query("architecture.readShell", new JsonObject { ["id"] = id })!.AsObject();
    static JsonObject Op(Fixture f, string id, JsonObject op) => f.Run("architecture.editShell", new JsonObject { ["id"] = id, ["op"] = op })!.AsObject();
    static string KnifeWall(Fixture f, string id, string storey, string knife) =>
        (string)Read(f, id)["storeys"]!.AsArray().Single(s => (string?)s!["storeyId"] == storey)!["built"]!["knives"]![knife]!.AsArray()[0]!;
    static JsonObject Knife(Fixture f, string id, string knife) => f.Model.Get(id)!.Attrs["knives"]!.AsArray().Single(k => (string?)k!["id"] == knife)!.AsObject();
    static double Area(Fixture f, string id, string storey) => (double)Read(f, id)["storeys"]!.AsArray().Single(s => (string?)s!["storeyId"] == storey)!["area"]!;

    /// <summary>The walls the last build made on the storey that lie on y = <paramref name="y"/> (within 0.4 m), running along x.</summary>
    static List<Entity> WallsAlongY(Fixture f, string id, string storey, double y) =>
        [.. Shells.BuiltBy(f.Model, id).Where(e => e.Class == IfcClass.Wall && Spatial.StoreyOf(f.Model, e.Id)?.Id == storey)
            .Where(w => Math.Abs(Walls.Start(w).Y - Walls.End(w).Y) < 1e-6 && Math.Abs(Walls.Start(w).Y - y) < 0.4)];

    [Fact]
    public void Edit_modes_draft_takes_the_moves_in_once_and_a_free_knife_may_stay_exact()
    {
        var (f, id, p) = Project();
        Op(f, id, new JsonObject { ["op"] = "knife", ["id"] = "k1", ["dir"] = "y", ["at"] = 4, ["storeyId"] = p });
        Assert.True((bool)f.Run("architecture.applyShell", new JsonObject { ["id"] = id })!["built"]!);
        var w = KnifeWall(f, id, p, "k1");
        ShellLegacy.ByHand(f, "architecture.updateWall", new JsonObject { ["id"] = w, ["y1"] = 4.5, ["y2"] = 4.5 });
        // Edit mode opened: the draft takes the move in; applying that draft moves the knife once, not twice.
        var draft = f.Session.Query("architecture.shellOp", new JsonObject { ["id"] = id, ["op"] = new JsonObject { ["op"] = "follow" } })!["spec"]!.AsObject();
        Assert.Equal(4.5, (double)draft["knives"]!.AsArray().Single()!["at"]!, 6);
        var r = f.Run("architecture.applyShell", new JsonObject { ["id"] = id, ["spec"] = draft.DeepClone(), ["conflict"] = "ask" })!;
        Assert.True((bool)r["built"]!, r.ToJsonString());
        Assert.Equal(4.5, (double)Knife(f, id, "k1")["at"]!, 6);
        Assert.Equal(4.5, Walls.Start(f.Model.Get(w)!).Y, 6);

        // Moved off the module (by 0.237): asked whether to keep it exact; nothing changes until answered.
        ShellLegacy.ByHand(f, "architecture.updateWall", new JsonObject { ["id"] = w, ["y1"] = 4.737, ["y2"] = 4.737 });
        var edited = f.Session.Query("architecture.shellEdited", new JsonObject { ["id"] = id })!;
        Assert.True((bool)edited["offModule"]!);
        var asked = f.Run("architecture.applyShell", new JsonObject { ["id"] = id, ["conflict"] = "ask" })!;
        Assert.True((bool)asked["offModule"]!, asked.ToJsonString());
        Assert.False((bool)asked["built"]!);
        Assert.Equal(4.5, (double)Knife(f, id, "k1")["at"]!, 6);
        // Kept exact: the knife where the wall is, to the millimetre, marked exact; the wall built there with its id.
        var exact = f.Run("architecture.applyShell", new JsonObject { ["id"] = id, ["conflict"] = "ask", ["exact"] = true })!;
        Assert.True((bool)exact["built"]!, exact.ToJsonString());
        Assert.Equal(4.737, (double)Knife(f, id, "k1")["at"]!, 6);
        Assert.True((bool)Knife(f, id, "k1")["exact"]!);
        Assert.Equal(4.737, Walls.Start(f.Model.Get(w)!).Y, 6);
        // An exact knife moved again needs no question; one moved in edit mode stays exact too.
        ShellLegacy.ByHand(f, "architecture.updateWall", new JsonObject { ["id"] = w, ["y1"] = 4.811, ["y2"] = 4.811 });
        Assert.False((bool)f.Session.Query("architecture.shellEdited", new JsonObject { ["id"] = id })!["offModule"]!);
        Assert.True((bool)f.Run("architecture.applyShell", new JsonObject { ["id"] = id, ["conflict"] = "ask" })!["built"]!);
        Assert.Equal(4.811, (double)Knife(f, id, "k1")["at"]!, 6);
        Op(f, id, new JsonObject { ["op"] = "moveKnife", ["id"] = "k1", ["to"] = 5.0123 });
        Assert.Equal(5.012, (double)Knife(f, id, "k1")["at"]!, 6);
        // Rounded instead: back on the module, no longer exact.
        Op(f, id, new JsonObject { ["op"] = "setKnife", ["id"] = "k1", ["exact"] = false });
        Assert.Equal(5.0, (double)Knife(f, id, "k1")["at"]!, 6);
        Assert.Null(Knife(f, id, "k1")["exact"]);
        Assert.True((bool)f.Run("architecture.applyShell", new JsonObject { ["id"] = id })!["built"]!);
        ShellLegacy.ByHand(f, "architecture.updateWall", new JsonObject { ["id"] = w, ["y1"] = 5.333, ["y2"] = 5.333 });
        var round = f.Run("architecture.applyShell", new JsonObject { ["id"] = id, ["conflict"] = "ask", ["exact"] = false })!;
        Assert.True((bool)round["built"]!, round.ToJsonString());
        Assert.Equal(5.3, (double)Knife(f, id, "k1")["at"]!, 6);
    }

    [Fact]
    public void A_footprint_side_moved_by_hand_pushes_the_sides_and_the_storey_above_keeps_its_own()
    {
        var (f, id, p) = Project(two: true);
        Assert.True((bool)f.Run("architecture.applyShell", new JsonObject { ["id"] = id })!["built"]!);
        var e = Spatial.Storeys(f.Model).Single(s => s.Name == "E").Id;
        Assert.Equal(108, Area(f, id, p), 3);
        // The south side's walls on P moved 1 m south.
        var south = WallsAlongY(f, id, p, 0);
        Assert.NotEmpty(south);
        foreach (var w in south)
        {
            var (a, b) = (Walls.Start(w), Walls.End(w));
            ShellLegacy.ByHand(f, "architecture.updateWall", new JsonObject { ["id"] = w.Id, ["y1"] = a.Y - 1, ["y2"] = b.Y - 1 });
        }
        var edited = f.Session.Query("architecture.shellEdited", new JsonObject { ["id"] = id })!;
        Assert.Contains(edited["follows"]!.AsArray(), x => (string?)x!["kind"] == "side" && (string?)x["facing"] == "S" && Math.Abs((double)x["by"]! - 1) < 1e-6);
        Assert.Empty(edited["edited"]!.AsArray());
        var r = f.Run("architecture.applyShell", new JsonObject { ["id"] = id, ["conflict"] = "ask" })!;
        Assert.Null(r["conflict"]);
        Assert.True((bool)r["built"]!, r.ToJsonString());
        Assert.Equal(120, Area(f, id, p), 3);
        Assert.Equal(108, Area(f, id, e), 3);
        foreach (var w in south) Assert.NotNull(f.Model.Get(w.Id));
        Assert.Empty(f.Session.Query("architecture.shellEdited", new JsonObject { ["id"] = id })!["follows"]!.AsArray());

        // Only part of a side: on a cut storey (a diagonal knife on E) the north side glazed from x 0 to 3 is a curtain wall and a
        // wall; the wall moved pushes its part only, a step.
        Op(f, id, new JsonObject { ["op"] = "knife", ["id"] = "d1", ["dir"] = "d", ["a"] = new JsonArray(6, 0), ["b"] = new JsonArray(8, 9), ["storeyId"] = e });
        Op(f, id, new JsonObject { ["op"] = "room", ["id"] = "west", ["function"] = "Living" });
        Op(f, id, new JsonObject { ["op"] = "room", ["id"] = "eastr", ["function"] = "Bedroom" });
        var se = Read(f, id)["storeys"]!.AsArray().Single(s => (string?)s!["storeyId"] == e)!.AsObject();
        string CellAt(double x, double y) => (string)se["cells"]!.AsArray().Single(c => Lapin.Geometry.Polygon2.Contains(c!["rings"]![0]!.AsArray().Select(Args.PointOf).ToList(), new Lapin.Geometry.Vec2(x, y)))!["id"]!;
        Op(f, id, new JsonObject { ["op"] = "assign", ["storeyId"] = e, ["space"] = "west", ["cells"] = new JsonArray(CellAt(2, 4)) });
        Op(f, id, new JsonObject { ["op"] = "assign", ["storeyId"] = e, ["space"] = "eastr", ["cells"] = new JsonArray(CellAt(10, 4)) });
        Op(f, id, new JsonObject { ["op"] = "edge", ["storeyId"] = e, ["p"] = new JsonArray(0, 9), ["q"] = new JsonArray(3, 9), ["role"] = "glazed" });
        Assert.True((bool)f.Run("architecture.applyShell", new JsonObject { ["id"] = id })!["built"]!);
        var north = WallsAlongY(f, id, e, 9);
        Assert.True(north.Count >= 1, string.Join(" | ", north.Select(w => $"{Walls.Start(w)}→{Walls.End(w)}")));
        var east = north.Single(w => Math.Min(Walls.Start(w).X, Walls.End(w).X) > 2.5);
        ShellLegacy.ByHand(f, "architecture.updateWall", new JsonObject { ["id"] = east.Id, ["y1"] = Walls.Start(east).Y + 1, ["y2"] = Walls.End(east).Y + 1 });
        var rp = f.Run("architecture.applyShell", new JsonObject { ["id"] = id, ["conflict"] = "ask" })!;
        Assert.True((bool)rp["built"]!, rp.ToJsonString());
        var push = Read(f, id)["storeys"]!.AsArray().Single(s => (string?)s!["storeyId"] == e)!["edits"]!.AsArray().OfType<JsonObject>().Last(x => (string?)x["kind"] == "push");
        Assert.Equal("N", (string?)push["dir"]);
        Assert.Equal(3, (double)push["from"]!, 3);
        Assert.Equal(12, (double)push["to"]!, 3);
        Assert.Equal(108 + 9, Area(f, id, e), 3);
        Assert.Equal(120, Area(f, id, p), 3);
        Assert.NotNull(f.Model.Get(east.Id));
    }

    [Fact]
    public void A_notebook_shell_layout_takes_the_moves_back_as_apply_does()
    {
        var (f, id, p) = Project();
        Op(f, id, new JsonObject { ["op"] = "knife", ["id"] = "k1", ["dir"] = "y", ["at"] = 4.5, ["every"] = true });
        const string text = "shell: Body\nliving = room Living 50\n";
        var b = f.Run("architecture.buildLayout", new JsonObject { ["text"] = text });
        Assert.True((bool)b!["built"]!, b.ToJsonString());
        var w = KnifeWall(f, id, p, "k1");
        ShellLegacy.ByHand(f, "architecture.updateWall", new JsonObject { ["id"] = w, ["y1"] = 5, ["y2"] = 5 });
        // Run again, asking: nothing asked, the knife moved back into the shell, the wall built there with its id.
        var again = f.Run("architecture.buildLayout", new JsonObject { ["text"] = text, ["conflict"] = "ask" })!;
        Assert.Null(again["conflict"]);
        Assert.True((bool)again["built"]!, again.ToJsonString());
        Assert.Equal(5.0, (double)Knife(f, id, "k1")["at"]!, 6);
        Assert.Equal(5.0, Walls.Start(f.Model.Get(w)!).Y, 6);
        Assert.Single(again["followed"]!.AsArray());
    }
}
