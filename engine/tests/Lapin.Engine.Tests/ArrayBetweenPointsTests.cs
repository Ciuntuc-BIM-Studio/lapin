using System.Text.Json.Nodes;
using Lapin.Architecture;
using Lapin.Drafting;
using Lapin.Geometry;
using Lapin.Model;
using Lapin.Platform;

namespace Lapin.Engine.Tests;

/// <summary>
/// Forum topic 381 (decision 1176): an array between a start and an end point (Revit's "Last"), by a count or a spacing, its
/// end dragged afterwards; a path array's start and end dragged as points onto its path; along a drafted spline. Ids of the
/// items that stay are kept; one undo step each.
/// </summary>
public class ArrayBetweenPointsTests
{
    static JsonArray Ids(params string[] ids) => new(ids.Select(x => (JsonNode)x).ToArray());
    static Vec2 Start(Fixture f, string id) => Args.PointOf(f.Model.Get(id)!.Attrs["start"]);
    static void Near(Vec2 want, Vec2 got, double tol = 1e-6) => Assert.True((want - got).Length < tol, $"want {want}, got {got}");
    static List<string> Items(Fixture f, string arr) => Arrays.Items(f.Model.Get(arr)!).Select(i => i.Ids.Single()).ToList();

    [Fact]
    public void Between_two_points_by_a_count_the_last_copy_stands_on_the_end_and_its_end_drags()
    {
        var f = new Fixture(new ArchitectureModule());
        var wall = f.Wall(0, 0, 0, 1);
        // From (0, 0) to (12, 0), five in all: every 3 m, the last on the end.
        var arr = (string)f.Run("element.array", new JsonObject
        {
            ["ids"] = Ids(wall), ["count"] = 5, ["fit"] = new JsonArray(12, 0, 0), ["base"] = new JsonArray(0, 0),
        })!["array"]!;
        var items = Items(f, arr);
        Assert.Equal(5, items.Count);
        Near(new Vec2(3, 0), Start(f, items[1]));
        Near(new Vec2(12, 0), Start(f, items[4]));

        // The end grip dragged to (8, 4): the five shared out again, the ids kept.
        f.Run("array.update", new JsonObject { ["id"] = arr, ["endAt"] = new JsonArray(8, 4) });
        Assert.Equal(items, Items(f, arr));
        Near(new Vec2(2, 1), Start(f, items[1]));
        Near(new Vec2(8, 4), Start(f, items[4]));
        f.Session.Undo();
        Near(new Vec2(12, 0), Start(f, items[4]));
    }

    [Fact]
    public void Between_two_points_by_a_spacing_as_many_as_fit_and_a_longer_extent_adds_more()
    {
        var f = new Fixture(new ArchitectureModule());
        var wall = f.Wall(0, 0, 0, 1);
        // 10 m at 2.5 m: 0, 2.5, 5, 7.5, 10 → five.
        var arr = (string)f.Run("element.array", new JsonObject
        {
            ["ids"] = Ids(wall), ["spacing"] = 2.5, ["fit"] = new JsonArray(10, 0, 0), ["base"] = new JsonArray(0, 0),
        })!["array"]!;
        var five = Items(f, arr);
        Assert.Equal(5, five.Count);
        Near(new Vec2(10, 0), Start(f, five[4]));
        // 11 m at 3 m: 0, 3, 6, 9 → four, the last short of the end.
        f.Run("array.update", new JsonObject { ["id"] = arr, ["spacing"] = 3, ["fit"] = new JsonArray(11, 0, 0) });
        var four = Items(f, arr);
        Assert.Equal(five.Take(4), four);
        Near(new Vec2(9, 0), Start(f, four[3]));
        // The end dragged out to 15.5 m along y: 0, 3 … 15 → six, the first four keeping their ids.
        f.Run("array.update", new JsonObject { ["id"] = arr, ["endAt"] = new JsonArray(0, 15.5) });
        var six = Items(f, arr);
        Assert.Equal(6, six.Count);
        Assert.Equal(four, six.Take(4));
        Near(new Vec2(0, 15), Start(f, six[5]));
        Assert.Throws<CommandException>(() => f.Run("array.update", new JsonObject { ["id"] = arr, ["spacing"] = 20 }));
    }

    [Fact]
    public void A_row_by_a_typed_step_has_no_end_to_drag()
    {
        var f = new Fixture(new ArchitectureModule());
        var wall = f.Wall(0, 0, 0, 1);
        var arr = (string)f.Run("element.array", new JsonObject { ["ids"] = Ids(wall), ["count"] = 3, ["step"] = new JsonArray(2, 0, 0) })!["array"]!;
        Assert.Throws<CommandException>(() => f.Run("array.update", new JsonObject { ["id"] = arr, ["endAt"] = new JsonArray(9, 0) }));
    }

    [Fact]
    public void A_path_arrays_start_and_end_dragged_onto_the_path()
    {
        var f = new Fixture(new ArchitectureModule());
        var src = f.Wall(0, 0, 0, 1);
        // 20 m of polyline (10 east, then 10 north), five shared out from end to end: every 5 m.
        var arr = (string)f.Run("element.array", new JsonObject
        {
            ["ids"] = Ids(src), ["kind"] = "path", ["points"] = new JsonArray(new JsonArray(0, 0), new JsonArray(10, 0), new JsonArray(10, 10)),
            ["count"] = 5, ["orient"] = "fixed", ["base"] = new JsonArray(0, 0),
        })!["array"]!;
        var items = Items(f, arr);
        Near(new Vec2(5, 0), Start(f, items[1]));
        // The start grip dropped near (2, 0.3) → 2 m in; the end near (10.4, 6) → 4 m held back: 14 m for five, every 3.5 m.
        f.Run("array.update", new JsonObject { ["id"] = arr, ["startAt"] = new JsonArray(2, 0.3), ["endAt"] = new JsonArray(10.4, 6) });
        var a = f.Model.Get(arr)!;
        Assert.Equal(2, a.Num("start"), 6);
        Assert.Equal(4, a.Num("end"), 6);
        Assert.Equal(items, Items(f, arr));
        Near(new Vec2(2, 0), Start(f, items[0]));
        Near(new Vec2(5.5, 0), Start(f, items[1]));
        Near(new Vec2(10, 6), Start(f, items[4]));
        // A start dragged past the end is refused.
        Assert.Throws<CommandException>(() => f.Run("array.update", new JsonObject { ["id"] = arr, ["startAt"] = new JsonArray(10, 9) }));
    }

    [Fact]
    public void Along_a_drafted_spline_the_copies_stand_on_its_curve()
    {
        var f = new Fixture(new ArchitectureModule(), new DraftingModule());
        var plan = (string)f.Run("view.create", new JsonObject { ["kind"] = "plan", ["storeyId"] = f.Storey })!["id"]!;
        var spline = (string)f.Run("drafting.draw", new JsonObject
        {
            ["viewId"] = plan,
            ["shapes"] = new JsonArray(new JsonObject { ["type"] = "spline", ["pts"] = new JsonArray(new JsonArray(0, 0), new JsonArray(5, 3), new JsonArray(10, 0), new JsonArray(15, -3), new JsonArray(20, 0)) }),
        })!["ids"]![0]!;
        var src = f.Wall(0, -0.5, 0, 0.5);
        var arr = (string)f.Run("element.array", new JsonObject { ["ids"] = Ids(src), ["kind"] = "path", ["along"] = spline, ["count"] = 3 })!["array"]!;
        var items = Items(f, arr);
        Assert.Equal(3, items.Count);
        // The middle copy on the spline's middle point (10, 0) by symmetry, the last on its end (20, 0); both are on the curve.
        Vec2 Mid(string id) => (Start(f, id) + Args.PointOf(f.Model.Get(id)!.Attrs["end"])) * 0.5;
        Near(new Vec2(10, 0), Mid(items[1]), 1e-3);
        Near(new Vec2(20, 0), Mid(items[2]), 1e-6);
    }
}
