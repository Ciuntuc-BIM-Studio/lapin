using System.Text;
using System.Text.Json.Nodes;
using Lapin.Architecture;
using Lapin.Drafting;
using Lapin.Mesh;
using Lapin.Model;
using Lapin.Platform;

namespace Lapin.Engine.Tests;

/// <summary>
/// Elements pinned where they are (decision 449): not moved, turned, mirrored, raised, sent to another storey nor deleted
/// until unpinned; their parameters still change; copies are not pinned; a joined neighbour that moves leaves their ends.
/// </summary>
public class PinTests
{
    static JsonArray Ids(params string[] ids) => new([.. ids.Select(x => (JsonNode)x)]);
    static Fixture F() => new(new ArchitectureModule(), new DraftingModule());

    static void Pin(Fixture f, bool pinned, params string[] ids) => f.Run("element.pin", new JsonObject { ["ids"] = Ids(ids), ["pinned"] = pinned });

    [Fact]
    public void A_pinned_wall_is_not_moved_turned_mirrored_raised_deleted_nor_sent_up_until_unpinned()
    {
        var f = F();
        var wall = f.Wall(0, 0, 4, 0);
        Pin(f, true, wall);
        Assert.True(Pins.Is(f.Model.Get(wall)));
        foreach (var args in new[]
        {
            new JsonObject { ["op"] = "move", ["by"] = new JsonArray(1, 0) },
            new JsonObject { ["op"] = "rotate", ["center"] = new JsonArray(0, 0), ["angle"] = 90 },
            new JsonObject { ["op"] = "mirror", ["a"] = new JsonArray(0, 0), ["b"] = new JsonArray(0, 1) },
            new JsonObject { ["op"] = "move", ["by"] = new JsonArray(0, 0), ["up"] = 1 },
        })
        {
            args["ids"] = Ids(wall);
            var ex = Assert.Throws<CommandException>(() => f.Run("element.transform", args));
            Assert.Contains("pinned", ex.Message);
        }
        Assert.Throws<CommandException>(() => f.Run("element.delete", new JsonObject { ["ids"] = Ids(wall) }));
        Assert.Throws<CommandException>(() => f.Run("element.update", new JsonObject { ["id"] = wall, ["attrs"] = new JsonObject { ["end"] = new JsonArray(6, 0) } }));
        var upper = Spatial.Storeys(f.Model).Last().Id;
        Assert.Throws<CommandException>(() => f.Run("element.moveToStorey", new JsonObject { ["ids"] = Ids(wall), ["storeyId"] = upper }));
        Assert.Equal(4, Args.PointOf(f.Model.Get(wall)!.Attrs["end"]).X, 9);

        Pin(f, false, wall);
        f.Run("element.transform", new JsonObject { ["ids"] = Ids(wall), ["op"] = "move", ["by"] = new JsonArray(1, 0) });
        Assert.Equal(5, Args.PointOf(f.Model.Get(wall)!.Attrs["end"]).X, 9);
    }

    [Fact]
    public void A_pinned_element_is_copied_its_copies_unpinned_and_its_parameters_still_change()
    {
        var f = F();
        var wall = f.Wall(0, 0, 4, 0);
        Pin(f, true, wall);
        var copy = (string)f.Run("element.transform", new JsonObject { ["ids"] = Ids(wall), ["op"] = "copy", ["by"] = new JsonArray(0, 3) })!["ids"]![0]!;
        Assert.False(Pins.Is(f.Model.Get(copy)));
        var arrayed = f.Run("element.array", new JsonObject { ["ids"] = Ids(wall), ["count"] = 3, ["step"] = new JsonArray(0, 6, 0) })!["ids"]!.AsArray();
        Assert.All(arrayed, id => Assert.False(Pins.Is(f.Model.Get((string)id!))));
        // A field that does not place it: changed.
        var height = f.Model.Get(wall)!.Attrs["height"] != null ? "height" : null;
        if (height != null)
        {
            f.Run("element.update", new JsonObject { ["id"] = wall, ["attrs"] = new JsonObject { [height] = 2.5 } });
            Assert.Equal(2.5, Json.Number(f.Model.Get(wall)!.Attrs[height]));
        }
    }

    [Fact]
    public void A_wall_moved_leaves_a_pinned_neighbour_its_ends()
    {
        var f = F();
        var a = f.Wall(0, 0, 4, 0);
        var b = f.Wall(4, 0, 4, 3);
        Assert.NotEmpty(f.Model.RelationsOf(a, IfcClass.RelConnectsPathElements));
        Pin(f, true, b);
        f.Run("element.transform", new JsonObject { ["ids"] = Ids(a), ["op"] = "move", ["by"] = new JsonArray(0, -1) });
        Assert.Equal(0, Args.PointOf(f.Model.Get(b)!.Attrs["start"]).Y, 9);
    }

    [Fact]
    public void A_group_with_a_pinned_member_stays_and_a_group_pins_its_members()
    {
        var f = F();
        var obj = "o one\nv 0 0 0\nv 1 0 0\nv 0 1 0\nf 1 2 3\no two\nv 5 0 0\nv 6 0 0\nv 5 1 0\nf 4 5 6\n";
        MeshImport.Run(f.Session, Encoding.UTF8.GetBytes(obj), "pieces.obj", new JsonObject { ["up"] = "z" }, null, out _);
        var group = Assert.Single(Groups.All(f.Model)).Id;
        var members = Groups.MembersOf(f.Model, group).ToArray();
        Pin(f, true, group);
        Assert.All(members, id => Assert.True(Pins.Is(f.Model.Get(id))));
        Assert.Throws<CommandException>(() => f.Run("element.transform", new JsonObject { ["ids"] = Ids(group), ["op"] = "move", ["by"] = new JsonArray(1, 0) }));
        Pin(f, false, members[1]);
        Assert.Throws<CommandException>(() => f.Run("element.transform", new JsonObject { ["ids"] = Ids(group), ["op"] = "move", ["by"] = new JsonArray(1, 0) }));
        f.Run("element.transform", new JsonObject { ["ids"] = Ids(members[1]), ["op"] = "move", ["by"] = new JsonArray(1, 0) });
        // Undone in one step, as any command.
        f.Session.Undo();
        f.Session.Undo();
        Assert.True(Pins.Is(f.Model.Get(members[1])));
    }

    [Fact]
    public void A_pinned_drafted_line_stays_on_its_view_and_its_copy_is_free()
    {
        var f = F();
        var plan = (string)f.Run("view.create", new JsonObject { ["kind"] = "plan", ["storeyId"] = f.Storey })!["id"]!;
        var line = (string)f.Run("drafting.draw", new JsonObject { ["viewId"] = plan, ["shape"] = new JsonObject { ["type"] = "line", ["a"] = new JsonArray(0, 0), ["b"] = new JsonArray(5, 0) } })!["ids"]![0]!;
        Pin(f, true, line);
        Assert.Throws<CommandException>(() => f.Run("drafting.transform", new JsonObject { ["ids"] = Ids(line), ["op"] = "move", ["by"] = new JsonArray(1, 0) }));
        var copy = (string)f.Run("drafting.transform", new JsonObject { ["ids"] = Ids(line), ["op"] = "copy", ["by"] = new JsonArray(0, 1) })!["ids"]![0]!;
        Assert.False(Pins.Is(f.Model.Get(copy)));
    }

    [Fact]
    public void A_locked_element_follows_its_linked_grid_axis_or_reference_plane()
    {
        var f = F();
        var gridId = (string)f.Run("drafting.addAxis", new JsonObject { ["tag"] = "A", ["x1"] = 0, ["y1"] = 0, ["x2"] = 0, ["y2"] = 10 })!["gridId"]!;
        var w1 = f.Wall(0, 0, 0, 5);
        f.Run("element.lockTo", new JsonObject { ["ids"] = Ids(w1), ["target"] = new JsonObject { ["kind"] = "axis", ["gridId"] = gridId, ["tag"] = "A" } });
        Assert.True(Pins.Is(f.Model.Get(w1)));
        // Moving the grid axis moves the locked wall with it.
        f.Run("drafting.updateAxis", new JsonObject { ["gridId"] = gridId, ["tag"] = "A", ["x1"] = 2, ["y1"] = 0, ["x2"] = 2, ["y2"] = 10 });
        Assert.Equal(2.0, Args.PointOf(f.Model.Get(w1)!.Attrs["start"]).X, 9);
        Assert.Equal(2.0, Args.PointOf(f.Model.Get(w1)!.Attrs["end"]).X, 9);

        // Reference plane link + transform.
        var plane = (string)f.Run("view.create", new JsonObject { ["kind"] = "plane", ["name"] = "RP1", ["point"] = new JsonArray(0, 3, 0), ["normal"] = new JsonArray(0, 1, 0) })!["id"]!;
        var w2 = f.Wall(1, 3, 5, 3);
        f.Run("element.lockTo", new JsonObject { ["ids"] = Ids(w2), ["target"] = new JsonObject { ["kind"] = "plane", ["id"] = plane } });
        f.Run("element.transform", new JsonObject { ["ids"] = Ids(plane), ["op"] = "move", ["by"] = new JsonArray(0, 1.5) });
        Assert.Equal(4.5, Args.PointOf(f.Model.Get(w2)!.Attrs["start"]).Y, 9);
        Assert.Equal(4.5, Args.PointOf(f.Model.Get(w2)!.Attrs["end"]).Y, 9);

        // Unpinning clears lockedTo.
        Pin(f, false, w2);
        Assert.Null(f.Model.Get(w2)!.Attrs[Pins.LockedToKey]);
    }

    [Fact]
    public void A_grid_pinned_by_its_axes_as_a_plan_selects_them_is_pinned_whole_and_its_axes_stay()
    {
        // A plan selects a grid's axes (grid#tag), so Modify → Pin sends those: they pin the grid (a film's find, 01.01.2027).
        var f = F();
        f.Run("drafting.makeGrid", new JsonObject { ["x"] = new JsonArray(6, 6), ["y"] = new JsonArray(5) });
        var g = f.Model.OfClass(IfcClass.Grid).Single().Id;
        var axes = Grids.Axes(f.Model.Get(g)!).Select(a => Grids.AxisId(g, a.Tag)).ToArray();
        Assert.True(axes.Length >= 3);
        Assert.Equal(1, (int)f.Run("element.pin", new JsonObject { ["ids"] = Ids(axes), ["pinned"] = true })!["changed"]!);
        Assert.True(Pins.Is(f.Model.Get(g)));

        // Its axes are then not moved nor deleted on their own, as the grid is not.
        var ex = Assert.Throws<CommandException>(() => f.Run("element.transform", new JsonObject { ["ids"] = Ids(axes[0]), ["op"] = "move", ["by"] = new JsonArray(1, 0) }));
        Assert.Contains("pinned", ex.Message);
        Assert.Throws<CommandException>(() => f.Run("element.delete", new JsonObject { ["ids"] = Ids(axes[0]) }));
        Assert.Equal(axes.Length, Grids.Axes(f.Model.Get(g)!).Count);
        // A copy of a pinned grid's axis is still made, as a pinned element's copies are.
        f.Run("element.transform", new JsonObject { ["ids"] = Ids(axes[0]), ["op"] = "copy", ["by"] = new JsonArray(1, 0) });
        Assert.Equal(axes.Length + 1, Grids.Axes(f.Model.Get(g)!).Count);

        // Unpinned by one axis, the grid is free again.
        Assert.Equal(1, (int)f.Run("element.pin", new JsonObject { ["ids"] = Ids(axes[1]), ["pinned"] = false })!["changed"]!);
        Assert.False(Pins.Is(f.Model.Get(g)));
        f.Run("element.transform", new JsonObject { ["ids"] = Ids(axes[0]), ["op"] = "move", ["by"] = new JsonArray(1, 0) });
    }
    [Fact]
    public void A_pinned_grids_axes_are_not_moved_lined_up_nor_removed_by_the_axis_commands_but_are_renamed()
    {
        // The grips and the Properties fields of an axis send drafting.updateAxis, Shift on an end moveAxisEnds: a pinned grid refuses
        // them as element.transform and element.delete do on its axes (decisions 449, 5288), while its labels, a parameter, still change.
        var f = F();
        f.Run("drafting.makeGrid", new JsonObject { ["x"] = new JsonArray(6, 6), ["y"] = new JsonArray(5) });
        var g = f.Model.OfClass(IfcClass.Grid).Single().Id;
        Pin(f, true, g);
        var before = f.Model.Get(g)!.Attrs["axes"]!.ToJsonString();
        foreach (var (cmd, args) in new (string, JsonObject)[]
        {
            ("drafting.updateAxis", new JsonObject { ["gridId"] = g, ["tag"] = "1", ["x1"] = 0.5, ["y1"] = -1.5, ["x2"] = 0.5, ["y2"] = 6.5 }),
            ("drafting.moveAxisEnds", new JsonObject { ["gridId"] = g, ["tag"] = "1", ["end"] = "end", ["by"] = 1 }),
            ("drafting.alignAxes", new JsonObject { ["gridId"] = g, ["to"] = "1" }),
            ("drafting.removeAxis", new JsonObject { ["gridId"] = g, ["tag"] = "2" }),
            ("drafting.makeGrid", new JsonObject { ["x"] = new JsonArray(3), ["replace"] = true }),
        })
        {
            var ex = Assert.Throws<CommandException>(() => f.Run(cmd, args));
            Assert.Contains("pinned", ex.Message);
        }
        Assert.Equal(before, f.Model.Get(g)!.Attrs["axes"]!.ToJsonString());
        // A label and the ends shown are parameters: they still change on a pinned grid.
        f.Run("drafting.updateAxis", new JsonObject { ["gridId"] = g, ["tag"] = "1", ["newTag"] = "1a", ["ends"] = "start" });
        Assert.Contains(Grids.Axes(f.Model.Get(g)!), x => x.Tag == "1a");
        // Unpinned, they move again.
        Pin(f, false, g);
        f.Run("drafting.removeAxis", new JsonObject { ["gridId"] = g, ["tag"] = "2" });
    }
    [Fact]
    public void An_element_linked_to_an_axis_follows_it_after_the_axis_is_renamed_or_renumbered()
    {
        // The link names the axis by its tag ({kind: axis, gridId, tag}): a rename or a renumbering takes the link along, as it takes
        // a dimension's end, so the wall still follows the axis it was linked to.
        var f = F();
        var gridId = (string)f.Run("drafting.addAxis", new JsonObject { ["tag"] = "A", ["x1"] = 0, ["y1"] = 0, ["x2"] = 0, ["y2"] = 10 })!["gridId"]!;
        var w1 = f.Wall(0, 0, 0, 5);
        f.Run("element.lockTo", new JsonObject { ["ids"] = Ids(w1), ["target"] = new JsonObject { ["kind"] = "axis", ["gridId"] = gridId, ["tag"] = "A" } });
        f.Run("drafting.updateAxis", new JsonObject { ["gridId"] = gridId, ["tag"] = "A", ["newTag"] = "B" });
        Assert.Equal("B", (string)f.Model.Get(w1)!.Attrs[Pins.LockedToKey]!["tag"]!);
        f.Run("drafting.updateAxis", new JsonObject { ["gridId"] = gridId, ["tag"] = "B", ["x1"] = 2, ["y1"] = 0, ["x2"] = 2, ["y2"] = 10 });
        Assert.Equal(2.0, Args.PointOf(f.Model.Get(w1)!.Attrs["start"]).X, 9);

        f.Run("drafting.renumberAxes", new JsonObject { ["gridId"] = gridId, ["tags"] = new JsonArray("B"), ["scheme"] = "letters", ["start"] = "C" });
        Assert.Equal("C", (string)f.Model.Get(w1)!.Attrs[Pins.LockedToKey]!["tag"]!);
    }

    [Fact]
    public void An_element_linked_to_an_axis_turns_with_it_when_the_axis_turns()
    {
        // Audit P11: FollowAxis moved the linked elements by the axis' middle alone, so an axis turned took them only sideways.
        var f = F();
        var gridId = (string)f.Run("drafting.addAxis", new JsonObject { ["tag"] = "A", ["x1"] = 0, ["y1"] = 0, ["x2"] = 0, ["y2"] = 10 })!["gridId"]!;
        var w1 = f.Wall(0, 2, 0, 6);
        f.Run("element.lockTo", new JsonObject { ["ids"] = Ids(w1), ["target"] = new JsonObject { ["kind"] = "axis", ["gridId"] = gridId, ["tag"] = "A" } });
        // The axis turned a quarter round its middle (0, 5) and moved 1 m east: the wall on it lies along it still, its middle 1 m from the
        // axis middle as before, turned with it.
        f.Run("drafting.updateAxis", new JsonObject { ["gridId"] = gridId, ["tag"] = "A", ["x1"] = 6, ["y1"] = 5, ["x2"] = -4, ["y2"] = 5 });
        var (a, b) = (Args.PointOf(f.Model.Get(w1)!.Attrs["start"]), Args.PointOf(f.Model.Get(w1)!.Attrs["end"]));
        Assert.Equal(5.0, a.Y, 9);
        Assert.Equal(5.0, b.Y, 9);
        Assert.Equal(4.0, Math.Abs(a.X - b.X), 9);
        Assert.Equal(2.0, (a.X + b.X) / 2, 9);
        // Its ends swapped alone are the same line: nothing turns.
        f.Run("drafting.updateAxis", new JsonObject { ["gridId"] = gridId, ["tag"] = "A", ["x1"] = -4, ["y1"] = 5, ["x2"] = 6, ["y2"] = 5 });
        Assert.Equal(a, Args.PointOf(f.Model.Get(w1)!.Attrs["start"]));
    }

    [Fact]
    public void A_lock_to_an_axis_or_plane_that_goes_is_dropped_the_element_staying_pinned()
    {
        // Audit P11: an element locked to an axis removed kept a lockedTo naming nothing.
        var f = F();
        var gridId = (string)f.Run("drafting.addAxis", new JsonObject { ["tag"] = "A", ["x1"] = 0, ["y1"] = 0, ["x2"] = 0, ["y2"] = 10 })!["gridId"]!;
        f.Run("drafting.addAxis", new JsonObject { ["tag"] = "B", ["x1"] = 5, ["y1"] = 0, ["x2"] = 5, ["y2"] = 10 });
        var (w1, w2) = (f.Wall(0, 0, 0, 5), f.Wall(5, 0, 5, 5));
        f.Run("element.lockTo", new JsonObject { ["ids"] = Ids(w1), ["target"] = new JsonObject { ["kind"] = "axis", ["gridId"] = gridId, ["tag"] = "A" } });
        f.Run("element.lockTo", new JsonObject { ["ids"] = Ids(w2), ["target"] = new JsonObject { ["kind"] = "axis", ["gridId"] = gridId, ["tag"] = "B" } });
        f.Run("drafting.removeAxis", new JsonObject { ["gridId"] = gridId, ["tag"] = "A" });
        Assert.Null(f.Model.Get(w1)!.Attrs[Pins.LockedToKey]);
        Assert.True(Pins.Is(f.Model.Get(w1)));
        Assert.NotNull(f.Model.Get(w2)!.Attrs[Pins.LockedToKey]);
        f.Session.Undo();
        Assert.NotNull(f.Model.Get(w1)!.Attrs[Pins.LockedToKey]);
        // The grid deleted, and a plane deleted: their locks go in the same step.
        f.Run("element.delete", new JsonObject { ["ids"] = Ids(gridId) });
        Assert.Null(f.Model.Get(w2)!.Attrs[Pins.LockedToKey]);
        var plane = (string)f.Run("view.create", new JsonObject { ["kind"] = "plane", ["name"] = "RP1", ["point"] = new JsonArray(0, 3, 0), ["normal"] = new JsonArray(0, 1, 0) })!["id"]!;
        var w3 = f.Wall(1, 3, 5, 3);
        f.Run("element.lockTo", new JsonObject { ["ids"] = Ids(w3), ["target"] = new JsonObject { ["kind"] = "plane", ["id"] = plane } });
        f.Run("element.delete", new JsonObject { ["ids"] = Ids(plane) });
        Assert.Null(f.Model.Get(w3)!.Attrs[Pins.LockedToKey]);
        Assert.True(Pins.Is(f.Model.Get(w3)));
    }
}
