using System.Text.Json.Nodes;
using Lapin.Architecture;
using Lapin.Geometry;
using Lapin.Model;
using Lapin.Platform;

namespace Lapin.Engine.Tests;

/// <summary>
/// Forum topic 380 (Leo9idas, ravk), decision 1175, docs/plan-curtain-unlock.md stage 1: "generate, then unlock". A curtain wall's
/// grid is laid by its type's rules; unlocked, a line is moved, added (across the wall or in one cell) or removed and cells are
/// merged; the edits are kept when the wall's length or height changes (anchored to the edge they were nearer) and everything else
/// is laid again; an edit that cannot stand waits and says so. Every piece the rules made keeps its key (its GlobalId).
/// </summary>
public class CurtainGridEditTests
{
    /// <summary>A 6 m curtain wall, 3 m high, of the default type (bays at most 1.5 m): lines along at 1.5, 3, 4.5, a transom at 1.5; 50 mm members.</summary>
    static (Fixture F, string Id) Wall()
    {
        var f = new Fixture();
        var id = (string)f.Run("architecture.addCurtainWall", new JsonObject { ["storeyId"] = f.Storey, ["x1"] = 0, ["y1"] = 0, ["x2"] = 6, ["y2"] = 0, ["height"] = 3 })!["id"]!;
        return (f, id);
    }

    static (Vec3 A, Vec3 B) Part(Fixture f, string id, string key) => Measure.Bounds(f.Session.Geometry(id)!.Parts.Single(p => p.Key == key).Solid)!.Value;
    static HashSet<string> Keys(Fixture f, string id) => f.Session.Geometry(id)!.Parts.Select(p => p.Key!).ToHashSet();
    static JsonArray Arr(params string[] keys) => new(keys.Select(k => (JsonNode)k).ToArray());
    static void Unlock(Fixture f, string id) => f.Run("architecture.setCurtainGridLock", new JsonObject { ["id"] = id });
    static void Move(Fixture f, string id, string dir, string line, double at) => f.Run("architecture.moveCurtainGridLine", new JsonObject { ["id"] = id, ["dir"] = dir, ["line"] = line, ["at"] = at });
    static void Length(Fixture f, string id, double x2) => f.Run("architecture.updateCurtainWall", new JsonObject { ["id"] = id, ["x2"] = x2 });
    static double Mid(Fixture f, string id, string key) { var (a, b) = Part(f, id, key); return (a.X + b.X) / 2; }

    [Fact]
    public void A_locked_grid_refuses_an_edit_and_an_unlocked_one_moves_a_line_with_the_panels_either_side()
    {
        var (f, id) = Wall();
        var before = Keys(f, id);
        Assert.Throws<CommandException>(() => Move(f, id, "u", "1", 1.2));
        Unlock(f, id);
        Move(f, id, "u", "1", 1.2);
        // The mullion centred on 1.2; the panels either side end at its faces, 25 mm off it.
        Assert.Equal(1.2, Mid(f, id, "mullion:1"), 6);
        Assert.Equal(0.05, Part(f, id, "panel:0:0").A.X, 6);
        Assert.Equal(1.175, Part(f, id, "panel:0:0").B.X, 6);
        Assert.Equal(1.225, Part(f, id, "panel:1:1").A.X, 6);
        Assert.Equal(2.975, Part(f, id, "panel:1:1").B.X, 6);
        // Every piece keeps its key, so every part its GlobalId.
        Assert.Equal(before, Keys(f, id));
        // Kept from the start, the edge it was nearer; one undo step takes it back.
        var e = CurtainGridEdits.Of(f.Model.Get(id)!);
        Assert.Equal(new GridLineEdit("move", "start", 1.2, 1), e.U.Single());
        f.Session.Undo();
        Assert.Equal(1.5, Mid(f, id, "mullion:1"), 6);
        // A line within a member's width of another is refused; an edge is not a grid line.
        Assert.Throws<CommandException>(() => Move(f, id, "u", "1", 2.97));
        Assert.Throws<CommandException>(() => Move(f, id, "u", "0", 0.2));
    }

    [Fact]
    public void Moved_lines_are_kept_from_the_edge_they_were_nearer_when_the_wall_grows_and_everything_else_is_laid_again()
    {
        var (f, id) = Wall();
        Unlock(f, id);
        Move(f, id, "u", "1", 1.2);   // from the start: 1.2
        Move(f, id, "u", "3", 5.0);   // from the end: 1.0
        Assert.Equal(new GridLineEdit("move", "end", 1.0, 1), CurtainGridEdits.Of(f.Model.Get(id)!).U[1]);
        // 9 m: the rule lays six bays (lines 1 to 5 at 1.5 … 7.5); line 1 stays 1.2 from the start, the last line (5) goes 1 m from the end.
        Length(f, id, 9);
        Assert.Equal(1.2, Mid(f, id, "mullion:1"), 6);
        Assert.Equal(3.0, Mid(f, id, "mullion:2"), 6);
        Assert.Equal(4.5, Mid(f, id, "mullion:3"), 6);
        Assert.Equal(6.0, Mid(f, id, "mullion:4"), 6);
        Assert.Equal(8.0, Mid(f, id, "mullion:5"), 6);
        Assert.Null(f.Session.Geometry(id)!.Diagnostics);
    }

    [Fact]
    public void An_edit_whose_line_is_gone_waits_says_so_and_stands_again_when_the_line_is_back()
    {
        var (f, id) = Wall();
        Unlock(f, id);
        Move(f, id, "u", "2", 2.0);   // line 2 (3.0) to 2.0, from the start
        Assert.Equal(2.0, Mid(f, id, "mullion:2"), 6);
        // 2.4 m: two bays, one line (1.2); line 2 is not in the grid (2 is the end's now): the edit waits and the wall says so.
        Length(f, id, 2.4);
        Assert.Equal(1.2, Mid(f, id, "mullion:1"), 6);
        Assert.Equal(2.375, Mid(f, id, "mullion:2"), 6);
        Assert.Contains(f.Session.Geometry(id)!.Diagnostics!, d => d.StartsWith("A grid edit waits: u: line 2 from the start", StringComparison.Ordinal));
        var q = (JsonObject)f.Session.Query("architecture.curtainGrid", new JsonObject { ["id"] = id })!;
        Assert.Single((JsonArray)q["waiting"]!);
        // Long again: it stands again where it was.
        Length(f, id, 6);
        Assert.Equal(2.0, Mid(f, id, "mullion:2"), 6);
        Assert.Null(f.Session.Geometry(id)!.Diagnostics);
    }

    [Fact]
    public void A_division_added_in_one_cell_parts_that_cell_only_and_every_piece_before_keeps_its_key()
    {
        var (f, id) = Wall();
        var before = Keys(f, id);
        // Locked: refused; that cell unlocked alone is enough.
        Assert.Throws<CommandException>(() => f.Run("architecture.addCurtainGridLine", new JsonObject { ["id"] = id, ["dir"] = "u", ["at"] = 2.0, ["cell"] = "panel:1:0" }));
        f.Run("architecture.setCurtainGridLock", new JsonObject { ["id"] = id, ["keys"] = Arr("panel:1:0") });
        var line = (string)f.Run("architecture.addCurtainGridLine", new JsonObject { ["id"] = id, ["dir"] = "u", ["at"] = 2.0, ["cell"] = "panel:1:0" })!["line"]!;
        Assert.Equal("a1", line);
        var keys = Keys(f, id);
        Assert.Superset(before, keys);
        // The lower cell parted at 2.0: 1.525–1.975 and 2.025–2.975; the mullion stands in that row only, up to the transom's top.
        Assert.Equal(1.975, Part(f, id, "panel:1:0").B.X, 6);
        Assert.Equal(2.025, Part(f, id, "panel:a1:0").A.X, 6);
        Assert.Equal(2.975, Part(f, id, "panel:a1:0").B.X, 6);
        var (ma, mb) = Part(f, id, "mullion:a1");
        Assert.Equal(0, ma.Z, 6);
        Assert.Equal(1.525, mb.Z, 6);
        // The upper cell whole, as before.
        Assert.Equal(1.525, Part(f, id, "panel:1:1").A.X, 6);
        Assert.Equal(2.975, Part(f, id, "panel:1:1").B.X, 6);
        Assert.DoesNotContain("panel:a1:1", keys);
        // The wall grown to 9 m: the division stays 2 m from the start, in its row.
        Length(f, id, 9);
        Assert.Equal(2.0, Mid(f, id, "mullion:a1"), 6);
        Assert.Equal(1.525, Part(f, id, "mullion:a1").B.Z, 6);
        // A line outside its cell is refused.
        Assert.Throws<CommandException>(() => f.Run("architecture.addCurtainGridLine", new JsonObject { ["id"] = id, ["dir"] = "u", ["at"] = 3.2, ["cell"] = "panel:1:0" }));
    }

    [Fact]
    public void Cells_merge_into_a_rectangle_a_merge_that_would_cut_one_is_refused_and_a_split_gives_the_members_back()
    {
        var (f, id) = Wall();
        Unlock(f, id);
        var merged = (string)f.Run("architecture.mergeCurtainCells", new JsonObject { ["id"] = id, ["keys"] = Arr("panel:1:0", "panel:2:0") })!["key"]!;
        Assert.Equal("panel:1:0", merged);
        var keys = Keys(f, id);
        Assert.DoesNotContain("panel:2:0", keys);
        // One pane from 1.525 to 4.475; mullion 2 starts over the transom (1.475), the lower row's run gone.
        Assert.Equal(1.525, Part(f, id, "panel:1:0").A.X, 6);
        Assert.Equal(4.475, Part(f, id, "panel:1:0").B.X, 6);
        Assert.Equal(1.475, Part(f, id, "mullion:2").A.Z, 6);
        Assert.Equal(3, Part(f, id, "mullion:2").B.Z, 6);
        // The cell given a panel type of its own, by its key, as any cell (report #133).
        var spandrel = (string)f.Run("architecture.createCurtainPanelType", new JsonObject { ["name"] = "Spandrel", ["panel"] = new JsonObject { ["kind"] = "solid", ["thickness"] = 0.04 } })!["id"]!;
        f.Run("architecture.setCurtainPanels", new JsonObject { ["id"] = id, ["keys"] = Arr("panel:1:0"), ["typeId"] = spandrel });
        Assert.Equal("Spandrel", f.Session.Geometry(id)!.Parts.Single(p => p.Key == "panel:1:0").Name);
        // Bays 0–1 and rows 0–1 would take half of the merged cell: refused.
        Assert.Throws<CommandException>(() => f.Run("architecture.mergeCurtainCells", new JsonObject { ["id"] = id, ["keys"] = Arr("panel:0:0", "panel:1:1") }));
        // Up: two rows of one bay; its transom gone, the pane 0.05 to 2.95.
        f.Run("architecture.mergeCurtainCells", new JsonObject { ["id"] = id, ["keys"] = Arr("panel:3:0", "panel:3:1") });
        Assert.DoesNotContain("transom:3:1", Keys(f, id));
        Assert.Equal(0.05, Part(f, id, "panel:3:0").A.Z, 6);
        Assert.Equal(2.95, Part(f, id, "panel:3:0").B.Z, 6);
        // Split again: the cells and the members back as the rule lays them.
        f.Run("architecture.splitCurtainCells", new JsonObject { ["id"] = id, ["keys"] = Arr("panel:1:0", "panel:3:0") });
        Assert.Contains("panel:2:0", Keys(f, id));
        Assert.Contains("transom:3:1", Keys(f, id));
        Assert.Equal(0, Part(f, id, "mullion:2").A.Z, 6);
    }

    [Fact]
    public void Members_left_out_keep_their_cells_apart_each_panel_running_to_the_grid_line()
    {
        // Decision 1227 (Revit's grid segment with no mullion or transom). Locked: refused.
        var (f, id) = Wall();
        var before = Keys(f, id);
        Assert.Throws<CommandException>(() => f.Run("architecture.setCurtainSegments", new JsonObject { ["id"] = id, ["keys"] = Arr("panel:0:0", "panel:0:1") }));
        Unlock(f, id);
        Assert.Equal(1, (int)f.Run("architecture.setCurtainSegments", new JsonObject { ["id"] = id, ["keys"] = Arr("panel:0:0", "panel:0:1") })!["segments"]!);
        var keys = Keys(f, id);
        // The first bay's transom gone, its two panes kept, meeting at the line (1.5 m); the next bay's transom as it was.
        Assert.DoesNotContain("transom:0:1", keys);
        Assert.Contains("transom:1:1", keys);
        Assert.Equal((0.05, 1.5), (Part(f, id, "panel:0:0").A.Z, Math.Round(Part(f, id, "panel:0:0").B.Z, 6)));
        Assert.Equal((1.5, 2.95), (Math.Round(Part(f, id, "panel:0:1").A.Z, 6), Math.Round(Part(f, id, "panel:0:1").B.Z, 6)));
        Assert.Equal(0.05, Part(f, id, "panel:0:0").A.X, 6);
        Assert.Equal(1.475, Part(f, id, "panel:0:0").B.X, 6);
        // Along: mullion 2 left out in the lower row; it starts over the transom (1.475), the panes either side meet at 3 m.
        f.Run("architecture.setCurtainSegments", new JsonObject { ["id"] = id, ["keys"] = Arr("panel:1:0", "panel:2:0") });
        Assert.Equal(1.475, Part(f, id, "mullion:2").A.Z, 6);
        Assert.Equal(1.525, Part(f, id, "panel:1:0").A.X, 6);
        Assert.Equal(3, Part(f, id, "panel:1:0").B.X, 6);
        Assert.Equal(3, Part(f, id, "panel:2:0").A.X, 6);
        Assert.Equal(["transom:0:1", "mullion:2:0"], CurtainGridEdits.Of(f.Model.Get(id)!).Open);
        // One undo step gives that mullion back; open false gives the transom back; every other piece kept its key.
        f.Session.Undo();
        Assert.Equal(0, Part(f, id, "mullion:2").A.Z, 6);
        f.Run("architecture.setCurtainSegments", new JsonObject { ["id"] = id, ["keys"] = Arr("panel:0:0", "panel:0:1"), ["open"] = false });
        Assert.Equal(before, Keys(f, id));
        Assert.Empty(CurtainGridEdits.Of(f.Model.Get(id)!).Open);
        // One cell alone has no member to leave out.
        Assert.Throws<CommandException>(() => f.Run("architecture.setCurtainSegments", new JsonObject { ["id"] = id, ["keys"] = Arr("panel:0:0") }));
    }

    [Fact]
    public void At_a_joined_corner_the_bottom_or_top_member_runs_over_the_end_mullion_to_its_grid_line()
    {
        // Decision 1227 (Revit's corner join): by default every end mullion runs the whole height (0 to 3 m) between the bottom and top members.
        var (f, id) = Wall();
        Assert.Equal((0, 3), (Part(f, id, "mullion:0").A.Z, Part(f, id, "mullion:0").B.Z));
        Assert.Equal(0.05, Part(f, id, "transom:0:0").A.X, 6);
        f.Run("architecture.setCurtainCorners", new JsonObject { ["ids"] = new JsonArray(id), ["corners"] = Arr("endTop", "startBottom") });
        // The end mullion stops under the top member (3 − 0.05); the last bay's top member runs over it to its middle (6 − 0.025).
        Assert.Equal(2.95, Part(f, id, "mullion:4").B.Z, 6);
        Assert.Equal(5.975, Part(f, id, "transom:3:2").B.X, 6);
        Assert.Equal(4.525, Part(f, id, "transom:3:2").A.X, 6);
        // The start mullion stands on the bottom member (0.05); the first bay's bottom member runs under it from its middle (0.025).
        Assert.Equal(0.05, Part(f, id, "mullion:0").A.Z, 6);
        Assert.Equal(0.025, Part(f, id, "transom:0:0").A.X, 6);
        // The other corners as before.
        Assert.Equal(0, Part(f, id, "mullion:4").A.Z, 6);
        Assert.Equal(3, Part(f, id, "mullion:0").B.Z, 6);
        Assert.Equal(["startBottom", "endTop"], CurtainGridEdits.Of(f.Model.Get(id)!).Corners);
        // One undo step; a name that is no corner refused.
        f.Session.Undo();
        Assert.Equal(3, Part(f, id, "mullion:4").B.Z, 6);
        Assert.Throws<CommandException>(() => f.Run("architecture.setCurtainCorners", new JsonObject { ["ids"] = new JsonArray(id), ["corners"] = Arr("middle") }));
    }

    [Fact]
    public void A_door_fills_a_merged_cell()
    {
        var (f, id) = Wall();
        Unlock(f, id);
        f.Run("architecture.mergeCurtainCells", new JsonObject { ["id"] = id, ["keys"] = Arr("panel:1:0", "panel:2:0") });
        var door = (string)f.Run("architecture.addCurtainDoor", new JsonObject { ["id"] = id, ["keys"] = Arr("panel:1:0") })!["ids"]![0]!;
        var (a, b) = f.Bounds(door);
        Assert.Equal(1.525, a.X, 6);
        Assert.Equal(4.475, b.X, 6);
        Assert.Null(f.Session.Geometry(id)!.Diagnostics);
    }

    [Fact]
    public void A_line_removed_joins_its_bays_a_line_up_added_keeps_to_the_top_and_a_reset_gives_the_type_s_grid_back()
    {
        var (f, id) = Wall();
        Unlock(f, id);
        f.Run("architecture.removeCurtainGridLine", new JsonObject { ["id"] = id, ["dir"] = "u", ["line"] = "2" });
        var keys = Keys(f, id);
        Assert.DoesNotContain("mullion:2", keys);
        Assert.DoesNotContain("panel:2:0", keys);
        Assert.Equal(4.475, Part(f, id, "panel:1:0").B.X, 6);
        Assert.Equal(4.5, Mid(f, id, "mullion:3"), 6);
        // A line up at 2.4 of 3 m, nearer the top: kept 0.6 m under it.
        var up = (string)f.Run("architecture.addCurtainGridLine", new JsonObject { ["id"] = id, ["dir"] = "v", ["at"] = 2.4 })!["line"]!;
        var (ta, tb) = Part(f, id, $"transom:0:{up}");
        Assert.Equal(2.4, (ta.Z + tb.Z) / 2, 6);
        Assert.Contains($"panel:0:{up}", Keys(f, id));
        f.Run("architecture.updateCurtainWall", new JsonObject { ["id"] = id, ["height"] = 3.6 });
        (ta, tb) = Part(f, id, $"transom:0:{up}");
        Assert.Equal(3.0, (ta.Z + tb.Z) / 2, 6);
        // The rule's lines at 3.6 m: 1.2 and 2.4.
        (ta, tb) = Part(f, id, "transom:0:2");
        Assert.Equal(2.4, (ta.Z + tb.Z) / 2, 6);
        f.Run("architecture.resetCurtainGrid", new JsonObject { ["ids"] = Arr(id) });
        Assert.Contains("mullion:2", Keys(f, id));
        Assert.DoesNotContain($"transom:0:{up}", Keys(f, id));
        Assert.False(CurtainGridEdits.Of(f.Model.Get(id)!).Edits);
        Assert.True(CurtainGridEdits.Of(f.Model.Get(id)!).Unlocked);
    }

    [Fact]
    public void Under_a_drawn_boundary_lines_up_and_transoms_are_edited_and_lines_along_only_moved()
    {
        var (f, id) = Wall();
        f.Run("architecture.setCurtainWallProfile", new JsonObject { ["ids"] = Arr(id), ["top"] = JsonNode.Parse("[[0,3],[6,4.2]]") });
        Unlock(f, id);
        Move(f, id, "v", "1", 1.0);
        var (ta, tb) = Part(f, id, "transom:0:1");
        Assert.Equal(1.0, (ta.Z + tb.Z) / 2, 6);
        Move(f, id, "u", "1", 1.2);
        Assert.Equal(1.2, Mid(f, id, "mullion:1"), 6);
        Assert.Throws<CommandException>(() => f.Run("architecture.addCurtainGridLine", new JsonObject { ["id"] = id, ["dir"] = "u", ["at"] = 2.0 }));
        Assert.Throws<CommandException>(() => f.Run("architecture.mergeCurtainCells", new JsonObject { ["id"] = id, ["keys"] = Arr("panel:0:0", "panel:1:0") }));
    }

    [Fact]
    public void The_grid_lines_are_told_to_the_interface_with_their_labels_and_kinds()
    {
        var (f, id) = Wall();
        Unlock(f, id);
        Move(f, id, "u", "1", 1.2);
        var props = new JsonObject();
        new CurtainReference.Props().Add(f.Model.Get(id)!, f.Model, props);
        var u = (JsonArray)props["gridLines"]!["u"]!;
        Assert.Equal(5, u.Count);
        Assert.Equal(1.2, (double)u[1]![0]!, 6);
        Assert.Equal("1", (string)u[1]![1]!);
        Assert.Equal("moved", (string)u[1]![2]!);
        Assert.Equal("edge", (string)u[0]![2]!);
    }

    static JsonObject Grid(Fixture f, string id) => (JsonObject)f.Session.Query("architecture.curtainGrid", new JsonObject { ["id"] = id })!;
    static double[] Moved(Fixture f, string id, string dir) => ((JsonArray)Grid(f, id)[dir]!).Where(l => (string)l!["kind"]! == "moved").Select(l => (double)l!["at"]!).ToArray();
    static double Transom(Fixture f, string id, string key) { var (a, b) = Part(f, id, key); return (a.Z + b.Z) / 2; }

    [Fact]
    public void A_line_kept_from_the_middle_stays_centred_when_the_wall_grows_and_a_drag_only_changes_its_offset()
    {
        // Forum topic 401, decision 1252: an anchor for each line, From Start, Middle or End.
        var (f, id) = Wall();
        Unlock(f, id);
        f.Run("architecture.moveCurtainGridLine", new JsonObject { ["id"] = id, ["dir"] = "u", ["line"] = "2", ["at"] = 3.2, ["anchor"] = "middle" });
        var e = CurtainGridEdits.Of(f.Model.Get(id)!).U.Single();
        Assert.Equal("middle", e.Anchor);
        Assert.Equal(0.2, e.At, 6);
        Length(f, id, 8);
        // Still 0.2 past the middle (the line is named from the end it was nearer, as every edit; the place is the middle's).
        Assert.Equal(4.2, Moved(f, id, "u").Single(), 6);
        // Dragged again (no anchor named): it keeps the middle, only its offset changes.
        var label = (string)((JsonArray)Grid(f, id)["u"]!).Single(l => (string)l!["kind"]! == "moved")!["label"]!;
        Move(f, id, "u", label, 4.5);
        e = CurtainGridEdits.Of(f.Model.Get(id)!).U.Single();
        Assert.Equal(("middle", 0.5), (e.Anchor, e.At));
        // The board reads it: from the middle, 0.5, chosen.
        var line = ((JsonArray)Grid(f, id)["u"]!).Single(l => (string)l!["kind"]! == "moved")!;
        Assert.Equal(4.5, (double)line["at"]!, 6);
        Assert.Equal("middle", (string)line["anchor"]!);
        Assert.Equal(0.5, (double)line["offset"]!, 6);
        Assert.True((bool)line["anchored"]!);
        // A line without an anchor is told from the edge it is nearer.
        var first = ((JsonArray)Grid(f, id)["u"]!)[1]!;
        Assert.Equal("start", (string)first["anchor"]!);
        Assert.Null(first["anchored"]);
        // A wrong anchor is refused.
        Assert.Throws<CommandException>(() => f.Run("architecture.moveCurtainGridLine", new JsonObject { ["id"] = id, ["dir"] = "u", ["line"] = "1", ["at"] = 1.2, ["anchor"] = "top" }));
    }

    [Fact]
    public void An_offset_from_the_top_keeps_a_transom_under_the_head_and_an_added_line_keeps_its_distance_from_the_end()
    {
        var (f, id) = Wall();
        Unlock(f, id);
        // The transom 0.5 m under the top, typed as an offset from it.
        f.Run("architecture.moveCurtainGridLine", new JsonObject { ["id"] = id, ["dir"] = "v", ["line"] = "1", ["offset"] = 0.5, ["anchor"] = "top" });
        Assert.Equal(2.5, Transom(f, id, "transom:1:1"), 6);
        f.Run("architecture.updateCurtainWall", new JsonObject { ["id"] = id, ["height"] = 4 });
        Assert.Equal(3.5, Moved(f, id, "v").Single(), 6);
        // A door bay at the end: a line added 1 m from the end stays 1 m from it when the wall grows, though nearer the start.
        var added = (string)f.Run("architecture.addCurtainGridLine", new JsonObject { ["id"] = id, ["dir"] = "u", ["at"] = 5.0, ["anchor"] = "end" })!["line"]!;
        Length(f, id, 7);
        Assert.Equal(6.0, Mid(f, id, $"mullion:{added}"), 6);
    }

    [Fact]
    public void The_board_gets_a_gable_walls_outline_its_top_cells_and_its_bend_lines()
    {
        // Forum topic 401: the Grid dialog drew a gable as a stepped rectangle without its top panels.
        var (f, id) = Wall();
        f.Run("architecture.setCurtainWallProfile", new JsonObject { ["ids"] = new JsonArray(id), ["top"] = new JsonArray(new JsonArray(0, 3), new JsonArray(2.6, 5), new JsonArray(6, 3)) });
        var g = Grid(f, id);
        var outline = (JsonArray)g["outline"]!;
        Assert.Equal(5, outline.Count);
        Assert.Equal(5, (double)outline[3]![1]!, 6);
        var tops = (JsonArray)g["tops"]!;
        Assert.Equal(f.Session.Geometry(id)!.Parts.Count(p => p.Key!.StartsWith("panel:") && p.Key.EndsWith(":top")), tops.Count);
        Assert.All(tops, t => Assert.True(((JsonArray)t!["outline"]!).Count >= 3));
        // The line where it bends is the boundary's: told as a bend, so no grip drags it.
        var u = (JsonArray)g["u"]!;
        Assert.Contains(u, l => (string)l!["kind"]! == "bend" && Math.Abs((double)l["at"]! - 2.6) < 1e-6);
    }
}
