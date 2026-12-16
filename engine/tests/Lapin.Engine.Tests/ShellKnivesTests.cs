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
/// The shell's knives (docs/plan-shell-volume.md §2.3, decision 3670; stage 3): lines with references (an axis, an axis and an
/// offset, a notebook's value, free on the module), on the current storey or every storey, the grid's axes through every storey,
/// T-extents; the cells they cut, with ids that stay; the bridge to the space layout's text (a cut tree per storey whose
/// positions are the references); Adjust moving only free knives and offsets; built with walls on the knives.
/// </summary>
public class ShellKnivesTests
{
    /// <summary>Two storeys of 3 m and a grid of axes at x = 0, 6, 12 and y = 0, 9; a 12 × 9 shell over it.</summary>
    static (Fixture F, string Shell, string[] Storeys, string[] Ax, string[] Ay) Project(bool grid = true)
    {
        var f = new Fixture(new ArchitectureModule(), new DraftingModule(), new StudioModule());
        var first = Spatial.Storeys(f.Model).First();
        f.Run("storey.update", new JsonObject { ["id"] = first.Id, ["name"] = "P", ["elevation"] = 0, ["height"] = 3 });
        foreach (var extra in Spatial.Storeys(f.Model).Skip(1).ToList()) f.Run("element.delete", new JsonObject { ["ids"] = new JsonArray(extra.Id) });
        f.Run("storey.createMany", new JsonObject { ["heights"] = new JsonArray(3.0), ["name"] = "E{n}", ["start"] = 1 });
        if (grid) f.Run("drafting.makeGrid", new JsonObject { ["x"] = new JsonArray(6, 6), ["y"] = new JsonArray(9) });
        var id = (string)f.Run("architecture.createShell", new JsonObject { ["name"] = "Body", ["rectangle"] = new JsonArray(0, 0, 12, 9) })!["id"]!;
        var axes = Read(f, id)["axes"]!;
        return (f, id, [.. Spatial.Storeys(f.Model).Select(s => s.Id)],
            [.. axes["x"]!.AsArray().Select(a => (string)a!["name"]!)], [.. axes["y"]!.AsArray().Select(a => (string)a!["name"]!)]);
    }

    static JsonObject Read(Fixture f, string id) => f.Session.Query("architecture.readShell", new JsonObject { ["id"] = id })!.AsObject();
    static JsonObject StoreyOf(JsonObject read, string storeyId) => read["storeys"]!.AsArray().Select(s => s!.AsObject()).Single(s => (string?)s["storeyId"] == storeyId);
    static string[] Cells(JsonObject read, string storeyId) => [.. StoreyOf(read, storeyId)["cells"]!.AsArray().Select(c => (string)c!["id"]!).Order()];
    static double CellArea(JsonObject read, string storeyId, string cell) => (double)StoreyOf(read, storeyId)["cells"]!.AsArray().Single(c => (string?)c!["id"] == cell)!["area"]!;
    static JsonObject Knife(JsonObject read, string storeyId, string id) => StoreyOf(read, storeyId)["knives"]!.AsArray().Single(k => (string?)k!["id"] == id)!.AsObject();
    static JsonObject Op(Fixture f, string id, JsonObject op) => f.Run("architecture.editShell", new JsonObject { ["id"] = id, ["op"] = op })!.AsObject();

    [Fact]
    public void The_grid_axes_cut_every_storey_and_a_new_knife_cuts_the_current_storey_unless_asked_for_every_one()
    {
        var (f, id, st, ax, ay) = Project();
        var r = Read(f, id);
        // The middle axis (x = 6) crosses the body; the axes on its sides cut nothing more. Two cells on each storey, named by what
        // bounds their south-west corner: the axis on the west and the axis along the south side.
        Assert.Equal([$"{ax[0]}.{ay[0]}", $"{ax[1]}.{ay[0]}"], Cells(r, st[0]));
        Assert.Equal(Cells(r, st[0]), Cells(r, st[1]));
        var k = Knife(r, st[0], ShellKnives.AxisId(ax[1]));
        Assert.True((bool)k["auto"]!);
        Assert.Equal(6, (double)k["at"]!, 6);
        // A knife drawn on the upper storey: across y at 4.20, the current storey only.
        Op(f, id, new JsonObject { ["op"] = "knife", ["dir"] = "y", ["at"] = 4.23, ["storeyId"] = st[1] });
        r = Read(f, id);
        Assert.Equal(2, Cells(r, st[0]).Length);
        Assert.Equal(4, Cells(r, st[1]).Length);
        Assert.Equal(4.2, (double)Knife(r, st[1], "k1")["at"]!, 6); // free knives sit on the 10 cm module
        Assert.Equal("free", (string)Knife(r, st[1], "k1")["kind"]!);
        Assert.Equal(6 * 4.2, CellArea(r, st[1], $"{ax[0]}.{ay[0]}"), 6);
        Assert.Equal(6 * 4.8, CellArea(r, st[1], $"{ax[0]}.k1"), 6);
        // Asked for every storey: the ground floor is cut too.
        Op(f, id, new JsonObject { ["op"] = "setKnife", ["id"] = "k1", ["every"] = true });
        Assert.Equal(4, Cells(Read(f, id), st[0]).Length);
        // A T: a knife across x from the south side as far as k1, so only the south-east cell is cut in two.
        Op(f, id, new JsonObject { ["op"] = "knife", ["dir"] = "x", ["at"] = 9, ["to"] = "k1", ["every"] = true });
        r = Read(f, id);
        Assert.Equal(5, Cells(r, st[0]).Length);
        var t = Knife(r, st[0], "k2");
        Assert.Equal(0, (double)t["from"]!, 6);
        Assert.Equal(4.2, (double)t["to"]!, 6);
        Assert.Equal("k1", (string?)t["toKnife"]);
        Assert.Equal(3 * 4.2, CellArea(r, st[0], $"k2.{ay[0]}"), 6);
        Assert.Equal(6 * 4.8, CellArea(r, st[0], $"{ax[1]}.k1"), 6);
        // k1 moved north: the cells keep their ids (no knife crossed another), the T follows it.
        Op(f, id, new JsonObject { ["op"] = "moveKnife", ["id"] = "k1", ["to"] = 5.0 });
        r = Read(f, id);
        Assert.Equal(5, Cells(r, st[0]).Length);
        Assert.Equal(3 * 5, CellArea(r, st[0], $"k2.{ay[0]}"), 6);
        Assert.Equal(5, (double)Knife(r, st[0], "k2")["to"]!, 6);
        // Deleting k1 frees the T: it runs to the footprint.
        Op(f, id, new JsonObject { ["op"] = "deleteKnife", ["id"] = "k1" });
        r = Read(f, id);
        Assert.Equal(3, Cells(r, st[0]).Length);
        Assert.Equal(9, (double)Knife(r, st[0], "k2")["to"]!, 6);
        // The axes switched off: only the knife cuts.
        Op(f, id, new JsonObject { ["op"] = "axes", ["on"] = false });
        Assert.Equal(2, Cells(Read(f, id), st[0]).Length);
        Assert.Throws<CommandException>(() => Op(f, id, new JsonObject { ["op"] = "deleteKnife", ["id"] = ShellKnives.AxisId(ax[1]) }));
    }

    [Fact]
    public void A_knife_keeps_its_reference_an_axis_an_offset_or_a_notebook_value()
    {
        var (f, id, st, ax, _) = Project();
        Op(f, id, new JsonObject { ["op"] = "knife", ["dir"] = "x", ["axis"] = ax[1], ["offset"] = 1.2, ["every"] = true });
        Op(f, id, new JsonObject { ["op"] = "knife", ["dir"] = "x", ["axis"] = ax[0], ["value"] = "hall_w", ["every"] = true });
        var r = Read(f, id);
        var k1 = Knife(r, st[0], "k1");
        Assert.Equal("offset", (string)k1["kind"]!);
        Assert.Equal(7.2, (double)k1["at"]!, 6);
        Assert.Equal($"{ax[1]} + 1.20", (string)k1["label"]!);
        Assert.Equal($"{ax[1]}+1.2", (string)k1["ref"]!);
        // The notebook has not given hall_w yet: said, and the knife left out.
        Assert.DoesNotContain(StoreyOf(r, st[0])["knives"]!.AsArray(), k => (string?)k!["id"] == "k2");
        Assert.Contains(StoreyOf(r, st[0])["problems"]!.AsArray(), p => ((string)p!).Contains("hall_w"));
        Op(f, id, new JsonObject { ["op"] = "inputs", ["inputs"] = new JsonObject { ["hall_w"] = 1.5 } });
        Assert.Equal(1.5, (double)Knife(Read(f, id), st[0], "k2")["at"]!, 6);
        // Dragged: the offset knife changes its offset (still on its axis); the value knife will not move unless detached.
        Op(f, id, new JsonObject { ["op"] = "moveKnife", ["id"] = "k1", ["to"] = 8.0 });
        Assert.Equal(2.0, (double)Knife(Read(f, id), st[0], "k1")["offset"]!, 6);
        Assert.Throws<CommandException>(() => Op(f, id, new JsonObject { ["op"] = "moveKnife", ["id"] = "k2", ["to"] = 2.0 }));
        Op(f, id, new JsonObject { ["op"] = "moveKnife", ["id"] = "k2", ["to"] = 2.04, ["detach"] = true });
        Assert.Equal("free", (string)Knife(Read(f, id), st[0], "k2")["kind"]!);
        Assert.Equal(2.0, (double)Knife(Read(f, id), st[0], "k2")["at"]!, 6);
        // Given an axis in the panel: it stays where it is, its offset from that axis.
        Op(f, id, new JsonObject { ["op"] = "setKnife", ["id"] = "k2", ["axis"] = ax[1], ["at"] = null });
        Assert.Equal(-4.0, (double)Knife(Read(f, id), st[0], "k2")["offset"]!, 6);
        Assert.Equal(2.0, (double)Knife(Read(f, id), st[0], "k2")["at"]!, 6);
        // Dropped on an axis: bound to it.
        Op(f, id, new JsonObject { ["op"] = "moveKnife", ["id"] = "k2", ["bind"] = ax[0] });
        Assert.Equal("axis", (string)Knife(Read(f, id), st[0], "k2")["kind"]!);
        // The grid's axis moved: the knife bound by an offset follows it and keeps its distance.
        var grid = f.Model.OfClass(IfcClass.Grid).Single();
        f.Run("drafting.updateAxis", new JsonObject { ["gridId"] = grid.Id, ["tag"] = ax[1], ["x1"] = 5.0, ["x2"] = 5.0 });
        r = Read(f, id);
        Assert.Equal(5.0, (double)Knife(r, st[0], ShellKnives.AxisId(ax[1]))["at"]!, 6);
        Assert.Equal(7.0, (double)Knife(r, st[0], "k1")["at"]!, 6);
    }

    [Fact]
    public void The_shell_writes_the_space_layouts_text_a_cut_tree_per_storey_on_the_knives_references()
    {
        var (f, id, st, ax, ay) = Project();
        Op(f, id, new JsonObject { ["op"] = "knife", ["dir"] = "x", ["axis"] = ax[1], ["offset"] = 1.2, ["every"] = true });
        Op(f, id, new JsonObject { ["op"] = "knife", ["dir"] = "y", ["at"] = 4.2, ["storeyId"] = st[1] });
        var t = f.Session.Query("architecture.shellLayout", new JsonObject { ["id"] = id })!;
        Assert.True((bool)t["ok"]!);
        var text = (string)t["text"]!;
        Assert.Contains($"x: {ax[0]}=0.0, {ax[1]}=6.0, {ax[2]}=12.0", text);
        // The ground floor: three parts west to east, cut at the axis and at the axis + 1.20.
        Assert.Contains($"L1 ({ax[0]}..{ax[2]}, {ay[0]}..{ay[1]}): x@{ax[1]},{ax[1]}+1.2 [", text);
        // The upper storey: its free knife cuts each part at 4.2.
        Assert.Contains("y@4.2 [", text);
        Assert.Equal(st[0], (string)t["storeys"]!["L1"]!);
        // The text reads without an error, and the space layout finds the same cells.
        var layout = f.Session.Query("architecture.readLayout", new JsonObject { ["text"] = text })!;
        Assert.True((bool)layout["ok"]!, layout.ToJsonString());
        Assert.Equal(3, layout["storeys"]!.AsArray()[0]!["spaces"]!.AsArray().Count);
        Assert.Equal(6, layout["storeys"]!.AsArray()[1]!["spaces"]!.AsArray().Count);
    }

    [Fact]
    public void Adjust_moves_free_knives_and_offsets_only_and_keeps_the_axes_and_the_footprint()
    {
        var (f, id, st, ax, _) = Project();
        // A free knife 0.4 m off a well-proportioned place, and an offset knife: Adjust may move both, never the axis.
        Op(f, id, new JsonObject { ["op"] = "knife", ["dir"] = "y", ["at"] = 1.0, ["every"] = true });
        Op(f, id, new JsonObject { ["op"] = "knife", ["dir"] = "x", ["axis"] = ax[1], ["offset"] = 0.5, ["every"] = true });
        var shell = f.Model.Get(id)!;
        var r = f.Session.Query("architecture.adjustShell", new JsonObject { ["id"] = id })!;
        Assert.True((bool)r["ok"]!, r.ToJsonString());
        var spec = r["spec"]!.AsObject();
        // Nothing applied: a proposal.
        Assert.True(JsonNode.DeepEquals(ShellModel.SpecOf(f.Model.Get(id)!), ShellModel.SpecOf(shell)));
        var moved = r["knives"]!.AsArray().Select(x => (string)x!["id"]!).ToList();
        Assert.Contains("k1", moved); // a room 1 m deep is under every width: k1 moves
        var k1 = spec["knives"]!.AsArray().Single(k => (string?)k!["id"] == "k1")!;
        Assert.True((double)k1["at"]! > 1.0);
        var k2 = spec["knives"]!.AsArray().Single(k => (string?)k!["id"] == "k2")!;
        Assert.Equal(ax[1], (string?)k2["axis"]); // an offset knife keeps its axis, whatever its offset becomes
        // The axis knife and the footprint did not move.
        var after = r["read"]!.AsObject();
        Assert.Equal(6.0, (double)Knife(after, st[0], ShellKnives.AxisId(ax[1]))["at"]!, 6);
        Assert.Equal(108, (double)StoreyOf(after, st[0])["area"]!, 6);
    }

    [Fact]
    public void Built_the_cells_are_rooms_and_the_knives_walls_mapped_both_ways_and_kept_when_built_again()
    {
        var (f, id, st, ax, ay) = Project();
        Op(f, id, new JsonObject { ["op"] = "knife", ["dir"] = "y", ["at"] = 4.2, ["every"] = true });
        var b = f.Run("architecture.applyShell", new JsonObject { ["id"] = id })!;
        Assert.True((bool)b["built"]!);
        var r = Read(f, id);
        var built = StoreyOf(r, st[0])["built"]!;
        // Four cells, four rooms; the axis and the knife each built as walls.
        Assert.Equal(4, built["cells"]!.AsObject().Count);
        Assert.Equal(4, built["rooms"]!.AsArray().Count);
        var knifeWalls = built["knives"]!["k1"]!.AsArray().Select(x => (string)x!).ToList();
        Assert.NotEmpty(knifeWalls);
        Assert.NotEmpty(built["knives"]![ShellKnives.AxisId(ax[1])]!.AsArray());
        // The other way: a wall says which knife it was built for, a room which cell.
        var back = f.Session.Query("architecture.shellElement", new JsonObject { ["id"] = knifeWalls[0] })!;
        Assert.Equal(id, (string)back["shell"]!);
        Assert.Equal("k1", (string?)back["knife"]);
        var room = (string)built["cells"]![$"{ax[0]}.{ay[0]}"]!;
        Assert.Equal($"{ax[0]}.{ay[0]}", (string?)f.Session.Query("architecture.shellElement", new JsonObject { ["id"] = room })!["cell"]);
        // The knife moved and built again: every element keeps its GlobalId.
        var before = f.Model.Entities.Where(e => e.Attrs["spaceLayout"] is JsonObject o && (string?)o["layout"] == "shell:" + id).Select(e => e.Id).Order().ToList();
        Op(f, id, new JsonObject { ["op"] = "moveKnife", ["id"] = "k1", ["to"] = 4.8 });
        f.Run("architecture.applyShell", new JsonObject { ["id"] = id });
        var after = f.Model.Entities.Where(e => e.Attrs["spaceLayout"] is JsonObject o && (string?)o["layout"] == "shell:" + id).Select(e => e.Id).Order().ToList();
        Assert.Equal(before, after);
        Assert.Equal(6 * 4.8, CellArea(Read(f, id), st[0], $"{ax[0]}.{ay[0]}"), 6);
    }
}
