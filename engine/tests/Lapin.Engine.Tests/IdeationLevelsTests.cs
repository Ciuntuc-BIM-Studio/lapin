using System.Text.Json.Nodes;
using Lapin.Architecture;
using Lapin.Architecture.Shell;
using Lapin.Drafting;
using Lapin.Geometry;
using Lapin.Ideation;
using Lapin.Model;
using Lapin.Platform;
using Lapin.Studio;
using Xunit;

namespace Lapin.Engine.Tests;

/// <summary>
/// An ideation board's levels (decisions 4410–4419): one board sketching several storeys, a level the same as another (a typical
/// floor) following its edits until made independent, a level duplicated, areas per level, Build shell building each level into
/// its storey in one undo step; an old board one level as before.
/// </summary>
public sealed class IdeationLevelsTests
{
    static Fixture Project() => new(new ArchitectureModule(), new DraftingModule(), new StudioModule(), new IdeationModule());

    static string Board(Fixture f) => (string)f.Run("ideation.create", new JsonObject { ["name"] = "House", ["storeyId"] = f.Storey })!["id"]!;

    static string Rect(Fixture f, string board, string name, double x, double y, double w, double d, string? storeyId = null)
    {
        var a = new JsonObject { ["ideationId"] = board, ["name"] = name, ["rect"] = new JsonArray(x, y, w, d) };
        if (storeyId != null) a["storeyId"] = storeyId;
        return (string)f.Run("ideation.addCell", a)!["id"]!;
    }

    static JsonObject Read(Fixture f, string board) => f.Session.Query("ideation.read", new JsonObject { ["id"] = board })!.AsObject();
    static JsonObject LevelOf(JsonObject read, string storeyId) => read["levels"]!.AsArray().Single(l => (string?)l!["storeyId"] == storeyId)!.AsObject();

    [Fact]
    public void A_board_of_two_levels_ground_10_by_8_and_first_10_by_6_reads_its_areas_by_level()
    {
        var f = Project();
        var board = Board(f);
        // An old board: one level, its storey.
        Assert.Single(Read(f, board)["levels"]!.AsArray());
        Rect(f, board, "Living", 0, 0, 6, 8);
        Rect(f, board, "Kitchen", 6, 0, 4, 8);
        var first = (string)f.Run("ideation.addLevel", new JsonObject { ["id"] = board, ["name"] = "First floor", ["height"] = 2.8 })!["storeyId"]!;
        var st = f.Model.Get(first)!;
        Assert.Equal(3.0, st.Num("elevation"), 9);
        Assert.Equal(2.8, st.Num("height"), 9);
        Rect(f, board, "Bedroom", 0, 0, 6, 6, first);
        Rect(f, board, "Bath", 6, 0, 4, 6, first);

        var r = Read(f, board);
        Assert.Equal(2, r["levels"]!.AsArray().Count);
        Assert.Equal(80.0, (double)LevelOf(r, f.Storey)["area"]!, 9);
        Assert.Equal(60.0, (double)LevelOf(r, first)["area"]!, 9);
        Assert.Equal(140.0, (double)r["complex"]!["totalArea"]!, 9);
        // Each level read alone: no overlap between the floors, one partition on each.
        Assert.Empty(r["complex"]!["overlaps"]!.AsArray());
        Assert.Equal(2, r["complex"]!["partitions"]!.AsArray().Count);
        Assert.Equal(2, r["cells"]!.AsArray().Count(c => (string?)c!["storeyId"] == first));

        // One undo step a gesture: the level added, then gone with its storey.
        f.Session.Undo(); f.Session.Undo(); f.Session.Undo();
        Assert.Single(Read(f, board)["levels"]!.AsArray());
        Assert.Null(f.Model.Get(first));
    }

    [Fact]
    public void A_level_the_same_as_another_follows_its_edits_until_it_is_made_independent()
    {
        var f = Project();
        var board = Board(f);
        var living = Rect(f, board, "Living", 0, 0, 10, 8);
        var typical = (string)f.Run("ideation.addLevel", new JsonObject { ["id"] = board, ["name"] = "First floor", ["sameAs"] = f.Storey })!["storeyId"]!;
        Assert.Equal(80.0, (double)LevelOf(Read(f, board), typical)["area"]!, 9);
        Assert.Equal(f.Storey, (string?)LevelOf(Read(f, board), typical)["sameAs"]);

        // The ground floor's room pushed 1 m: the typical floor follows.
        var o = Ideations.Shape(f.Model.Get(living)!);
        var east = Enumerable.Range(0, o.Count).Single(i => Math.Abs(o.A(i).X - 10) < 1e-9 && Math.Abs(o.B(i).X - 10) < 1e-9);
        f.Run("ideation.pushEdge", new JsonObject { ["id"] = living, ["edge"] = east, ["by"] = 1 });
        Assert.Equal(88.0, (double)LevelOf(Read(f, board), typical)["area"]!, 9);
        // A room drawn on the typical floor goes to the layout it shares.
        Rect(f, board, "Porch", 11, 0, 2, 8, typical);
        Assert.Equal(104.0, (double)LevelOf(Read(f, board), f.Storey)["area"]!, 9);
        Assert.Equal(208.0, (double)Read(f, board)["complex"]!["totalArea"]!, 9);
        // Linking a level with rooms of its own is refused.
        Assert.Throws<CommandException>(() => f.Run("ideation.setLevel", new JsonObject { ["id"] = board, ["storeyId"] = f.Storey, ["sameAs"] = typical }));

        // Made independent: its own copies, which no longer follow.
        f.Run("ideation.setLevel", new JsonObject { ["id"] = board, ["storeyId"] = typical, ["sameAs"] = null });
        var r = Read(f, board);
        Assert.Null((string?)LevelOf(r, typical)["sameAs"]);
        Assert.Equal(2, r["cells"]!.AsArray().Count(c => (string?)c!["storeyId"] == typical));
        f.Run("ideation.pushEdge", new JsonObject { ["id"] = living, ["edge"] = east, ["by"] = -1 });
        r = Read(f, board);
        Assert.Equal(96.0, (double)LevelOf(r, f.Storey)["area"]!, 9);
        Assert.Equal(104.0, (double)LevelOf(r, typical)["area"]!, 9);
        // Undo: linked again, following.
        f.Session.Undo(); f.Session.Undo();
        Assert.Equal(f.Storey, (string?)LevelOf(Read(f, board), typical)["sameAs"]);
    }

    [Fact]
    public void A_level_duplicated_is_its_own_copy_and_a_level_is_removed_with_its_rooms()
    {
        var f = Project();
        var board = Board(f);
        var a = Rect(f, board, "A", 0, 0, 5, 4);
        var b = Rect(f, board, "B", 5, 0, 5, 4);
        f.Run("ideation.connect", new JsonObject { ["fromId"] = a, ["toId"] = b, ["kind"] = "flow" });
        var copy = f.Run("ideation.addLevel", new JsonObject { ["id"] = board, ["name"] = "First floor", ["copyFrom"] = f.Storey })!;
        var up = (string)copy["storeyId"]!;
        Assert.Equal(2, (int)copy["copied"]!);
        var r = Read(f, board);
        Assert.Null((string?)LevelOf(r, up)["sameAs"]);
        Assert.Equal(40.0, (double)LevelOf(r, up)["area"]!, 9);
        Assert.Equal(2, r["links"]!.AsArray().Count);
        // Its rooms have keys of their own.
        Assert.Equal(4, r["cells"]!.AsArray().Select(c => (string?)c!["key"]).Distinct().Count());

        f.Run("ideation.removeLevel", new JsonObject { ["id"] = board, ["storeyId"] = up });
        r = Read(f, board);
        Assert.Single(r["levels"]!.AsArray());
        Assert.Equal(2, r["cells"]!.AsArray().Count);
        Assert.Single(r["links"]!.AsArray());
        Assert.NotNull(f.Model.Get(up));
        Assert.Throws<CommandException>(() => f.Run("ideation.removeLevel", new JsonObject { ["id"] = board, ["storeyId"] = f.Storey }));
    }

    [Fact]
    public void Build_shell_builds_each_level_into_its_storey_in_one_undo_step()
    {
        var f = Project();
        var board = Board(f);
        Rect(f, board, "Living", 0, 0, 6, 8);
        Rect(f, board, "Kitchen", 6, 0, 4, 8);
        var first = (string)f.Run("ideation.addLevel", new JsonObject { ["id"] = board, ["name"] = "First floor", ["height"] = 3 })!["storeyId"]!;
        Rect(f, board, "Bedroom", 0, 0, 6, 6, first);
        Rect(f, board, "Bath", 6, 0, 4, 6, first);

        var r = f.Run("ideation.buildShell", new JsonObject { ["id"] = board })!.AsObject();
        Assert.Equal(2, (int)r["levels"]!);
        var shell = f.Model.Get((string)r["shellId"]!)!;
        var read = ShellModel.Read(f.Model, f.Session.Catalog, shell, null);
        var ground = read.Storeys.Single(s => s.Storey.Id == f.Storey);
        var upper = read.Storeys.Single(s => s.Storey.Id == first);
        Assert.Equal(80.0, ground.Rings.Where(x => !x.Hole).Sum(x => Math.Abs(Polygon2.SignedArea(x.Points))), 6);
        Assert.Equal(60.0, upper.Rings.Where(x => !x.Hole).Sum(x => Math.Abs(Polygon2.SignedArea(x.Points))), 6);
        // Each storey's rooms, on it.
        var spaces = f.Model.OfClass(IfcClass.Space).ToList();
        string? StoreyOf(Entity e) => (f.Model.RelatingOf(e.Id, IfcClass.RelContainedInSpatialStructure) ?? f.Model.RelatingOf(e.Id, IfcClass.RelAggregates))?.Id;
        Assert.Equal(new[] { "Kitchen", "Living" }, spaces.Where(s => StoreyOf(s) == f.Storey).Select(s => s.Name).Order().ToArray());
        Assert.Equal(new[] { "Bath", "Bedroom" }, spaces.Where(s => StoreyOf(s) == first).Select(s => s.Name).Order().ToArray());

        // Built again: the same rooms, their ids kept.
        var ids = spaces.Select(s => s.Id).Order().ToArray();
        f.Run("ideation.buildShell", new JsonObject { ["id"] = board });
        Assert.Equal(ids, f.Model.OfClass(IfcClass.Space).Select(s => s.Id).Order().ToArray());

        // One undo step takes the whole build away.
        f.Session.Undo();
        f.Session.Undo();
        Assert.Empty(f.Model.OfClass(IfcClass.Space));
        Assert.Empty(f.Model.OfClass(IfcClass.Wall));
    }

    [Fact]
    public void A_typical_floor_builds_the_same_rooms_on_both_storeys()
    {
        var f = Project();
        var board = Board(f);
        Rect(f, board, "Flat A", 0, 0, 6, 8);
        Rect(f, board, "Flat B", 6, 0, 6, 8);
        var typical = (string)f.Run("ideation.addLevel", new JsonObject { ["id"] = board, ["name"] = "First floor", ["sameAs"] = f.Storey })!["storeyId"]!;
        f.Run("ideation.buildShell", new JsonObject { ["id"] = board });
        var spaces = f.Model.OfClass(IfcClass.Space).ToList();
        Assert.Equal(4, spaces.Count);
        Assert.Equal(2, spaces.Count(s => s.Name == "Flat A"));
        Assert.True(f.Model.OfClass(IfcClass.Wall).Count() >= 8);
        Assert.NotNull(f.Model.Get(typical));
    }
}
