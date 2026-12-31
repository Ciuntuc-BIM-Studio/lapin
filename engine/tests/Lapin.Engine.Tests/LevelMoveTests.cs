using System.Text.Json.Nodes;
using Lapin.Architecture;
using Lapin.Geometry;
using Lapin.Model;
using Lapin.Platform;
using Lapin.Structure;

namespace Lapin.Engine.Tests;

/// <summary>
/// A level moved (forum topic 404, plan-direct-editing T2, decision 4983): everything that references the level follows it. What
/// stands on it keeps its base offset and goes with it; the storey under it keeps its top on it; walls and columns going up to it
/// stretch or shrink; what stands at a height of its own stays. The others stay where they are, or the levels above shift with it.
/// Refused past a neighbour or when an element would have no height, naming it. One undo step, GlobalIds kept.
/// </summary>
public class LevelMoveTests
{
    /// <summary>L0 at ±0.00, L1 at 3.00 and L2 at 6.00, each 3 m high.</summary>
    static (Fixture F, string L0, string L1, string L2) Levels()
    {
        var f = new Fixture(new ArchitectureModule(), new StructureModule());
        var l0 = f.Storey;
        f.Run("storey.update", new JsonObject { ["id"] = l0, ["elevation"] = 0, ["height"] = 3 });
        var ids = f.Run("storey.createMany", new JsonObject { ["elevation"] = 3, ["heights"] = new JsonArray(3, 3) })!["ids"]!.AsArray();
        return (f, l0, (string)ids[0]!, (string)ids[1]!);
    }

    static string Wall(Fixture f, string storey, JsonObject? extra = null)
    {
        var a = new JsonObject { ["storeyId"] = storey, ["x1"] = 0, ["y1"] = 0, ["x2"] = 5, ["y2"] = 0 };
        foreach (var (k, v) in extra ?? []) a[k] = v?.DeepClone();
        return (string)f.Run("architecture.addWall", a)!["id"]!;
    }

    static string Column(Fixture f, string storey, JsonObject? extra = null)
    {
        var a = new JsonObject { ["storeyId"] = storey, ["x"] = 8, ["y"] = 0 };
        foreach (var (k, v) in extra ?? []) a[k] = v?.DeepClone();
        return (string)f.Run("structure.addColumn", a)!["id"]!;
    }

    static (double Min, double Max) Z(Fixture f, string id) { var b = f.Bounds(id); return (Math.Round(b.Min.Z, 6), Math.Round(b.Max.Z, 6)); }

    static (double Elevation, double Height) Level(Fixture f, string id) { var s = f.Model.Get(id)!; return (Math.Round(s.Num("elevation"), 6), Math.Round(s.Num("height", 3), 6)); }

    static void Move(Fixture f, string id, double elevation, bool shift = false) =>
        f.Run("storey.moveLevel", new JsonObject { ["id"] = id, ["elevation"] = elevation, ["shift"] = shift });

    [Fact]
    public void Moved_with_the_others_kept_what_goes_up_to_it_stretches_and_what_stands_on_it_goes_with_it()
    {
        var (f, l0, l1, l2) = Levels();
        var under = Wall(f, l0);
        var col = Column(f, l0);
        var beam = (string)f.Run("structure.addBeam", new JsonObject { ["storeyId"] = l0, ["x1"] = 0, ["y1"] = 2, ["x2"] = 6, ["y2"] = 2 })!["id"]!;
        var own = Wall(f, l0, new JsonObject { ["height"] = 2.5, ["y1"] = 4, ["y2"] = 4 });
        var on = Wall(f, l1);
        var onCol = Column(f, l1, new JsonObject { ["baseOffset"] = 0.1 });
        Move(f, l1, 3.5);
        Assert.Equal((0, 3.5), Level(f, l0));
        Assert.Equal((3.5, 2.5), Level(f, l1));
        Assert.Equal((6, 3), Level(f, l2));
        // Up to it: the wall and the column stretch, the beam hangs from it.
        Assert.Equal((0, 3.5), Z(f, under));
        Assert.Equal((0, 3.5), Z(f, col));
        Assert.Equal(3.5, Z(f, beam).Max, 6);
        // A height of its own stays.
        Assert.Equal((0, 2.5), Z(f, own));
        // On it: it goes with it, its offsets kept, and up to the level above (which stayed) it shrinks.
        Assert.Equal((3.5, 6), Z(f, on));
        Assert.Equal((3.6, 6), Z(f, onCol));
        Assert.Equal(0.1, f.Model.Get(onCol)!.Num("baseOffset"), 9);
    }

    [Fact]
    public void Moved_with_the_levels_above_they_shift_and_their_heights_stay()
    {
        var (f, l0, l1, l2) = Levels();
        var on = Wall(f, l1);
        var top = Wall(f, l2);
        Move(f, l1, 3.4, shift: true);
        Assert.Equal((0, 3.4), Level(f, l0));
        Assert.Equal((3.4, 3), Level(f, l1));
        Assert.Equal((6.4, 3), Level(f, l2));
        Assert.Equal((3.4, 6.4), Z(f, on));
        Assert.Equal((6.4, 9.4), Z(f, top));
    }

    [Fact]
    public void It_is_one_undo_step_and_the_elements_keep_their_ids()
    {
        var (f, l0, l1, _) = Levels();
        var under = Wall(f, l0);
        var col = Column(f, l0);
        var ids = f.Model.Entities.Select(e => e.Id).ToHashSet();
        Move(f, l1, 3.6);
        Assert.Equal((0, 3.6), Z(f, under));
        Assert.Equal(ids, f.Model.Entities.Select(e => e.Id).ToHashSet());
        f.Session.Undo();
        Assert.Equal((0, 3), Level(f, l0));
        Assert.Equal((3, 3), Level(f, l1));
        Assert.Equal((0, 3), Z(f, under));
        Assert.Equal((0, 3), Z(f, col));
    }

    [Fact]
    public void By_a_distance_it_moves_as_far_and_past_a_neighbour_it_is_refused()
    {
        var (f, l0, l1, l2) = Levels();
        f.Run("storey.moveLevel", new JsonObject { ["id"] = l1, ["by"] = -0.25 });
        Assert.Equal((2.75, 3.25), Level(f, l1));
        Assert.Throws<CommandException>(() => Move(f, l1, -0.5));
        var e = Assert.Throws<CommandException>(() => Move(f, l1, 6.5));
        Assert.Contains("would pass", e.Message);
        // With the levels above, it may go up past where the next one was.
        Move(f, l1, 6.5, shift: true);
        Assert.Equal((6.5, 3.25), Level(f, l1));
        Assert.Equal((9.75, 3), Level(f, l2));
        Assert.Equal((0, 6.5), Level(f, l0));
    }

    [Fact]
    public void A_wall_or_a_column_left_without_a_height_refuses_the_move_and_names_it()
    {
        var (f, l0, l1, _) = Levels();
        var w = Wall(f, l0, new JsonObject { ["top"] = l1, ["topOffset"] = -0.5 });
        var name = f.Model.Get(w)!.Name;
        var e = Assert.Throws<CommandException>(() => Move(f, l1, 0.4));
        Assert.Contains(name, e.Message);
        Assert.Equal((3, 3), Level(f, l1));
        Assert.Equal((0, 2.5), Z(f, w));
        f.Run("element.delete", new JsonObject { ["ids"] = new JsonArray(w) });
        var c = Column(f, l0, new JsonObject { ["top"] = l1, ["topOffset"] = -0.5 });
        var x = Assert.Throws<CommandException>(() => Move(f, l1, 0.4));
        Assert.Contains(f.Model.Get(c)!.Name, x.Message);
        // Typed in Properties, the same refusal.
        Assert.Throws<CommandException>(() => f.Run("storey.update", new JsonObject { ["id"] = l1, ["elevation"] = 0.4 }));
        Assert.Equal((3, 3), Level(f, l1));
    }

    [Fact]
    public void A_level_dragged_in_a_section_keeps_the_storey_under_it_up_to_it()
    {
        var (f, l0, l1, _) = Levels();
        var col = Column(f, l0);
        Wall(f, l0);
        var elevation = (string)f.Run("view.create", new JsonObject { ["kind"] = "elevation", ["direction"] = "south" })!["id"]!;
        var frame = (JsonObject)((JsonObject)f.Session.Query("view.drawing", new JsonObject { ["id"] = elevation })!)["frame"]!.DeepClone();
        f.Run("element.transform", new JsonObject { ["ids"] = new JsonArray(l1), ["op"] = "move", ["by"] = new JsonArray(0, 0.4), ["frame"] = frame });
        Assert.Equal((0, 3.4), Level(f, l0));
        Assert.Equal((0, 3.4), Z(f, col));
    }
}
