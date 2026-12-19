using System.Text.Json.Nodes;
using Lapin.Architecture;
using Lapin.Drafting;
using Lapin.Model;
using Lapin.Platform;

namespace Lapin.Engine.Tests;

/// <summary>
/// Forum topic 421 §5a: an axis end dragged with Shift moves the ends of every axis of its family lined up with it, by the
/// same amount along their direction (Revit's aligned ends, without a stored lock), in one undo step
/// (<c>drafting.moveAxisEnds</c>).
/// </summary>
public class GridEndTests
{
    static Fixture F() => new(new ArchitectureModule(), new DraftingModule());
    static void Axis(Fixture f, string tag, double x1, double y1, double x2, double y2) =>
        f.Run("drafting.addAxis", new JsonObject { ["x1"] = x1, ["y1"] = y1, ["x2"] = x2, ["y2"] = y2, ["tag"] = tag });
    static string Grid(Fixture f) => f.Model.OfClass(IfcClass.Grid).Single().Id;
    static Axis Of(Fixture f, string tag) => Grids.Axes(f.Model.Get(Grid(f))!).Single(a => a.Tag == tag);

    [Fact]
    public void Five_parallel_axes_move_their_ends_together_and_one_undo_takes_them_back()
    {
        var f = F();
        // Five axes up the plan, 0 to 10 m, one drawn the other way round; a cross axis.
        for (var i = 1; i <= 4; i++) Axis(f, $"{i}", i * 5, 0, i * 5, 10);
        Axis(f, "5", 25, 10, 25, 0);
        Axis(f, "A", -1, 0, 26, 0);
        var r = f.Run("drafting.moveAxisEnds", new JsonObject { ["gridId"] = Grid(f), ["tag"] = "2", ["end"] = "end", ["by"] = 2.0 })!;
        Assert.Equal(5, ((JsonArray)r["moved"]!).Count);
        for (var i = 1; i <= 4; i++)
        {
            Assert.Equal(12, Of(f, $"{i}").B.Y, 6);
            Assert.Equal(0, Of(f, $"{i}").A.Y, 6);
        }
        // The reversed axis: its start was on the line, so its start moved (its bubble stays where it was).
        Assert.Equal(12, Of(f, "5").A.Y, 6);
        Assert.Equal(0, Of(f, "5").B.Y, 6);
        // The cross axis stays.
        Assert.Equal(-1, Of(f, "A").A.X, 6);
        Assert.Equal(26, Of(f, "A").B.X, 6);
        f.Session.Undo();
        for (var i = 1; i <= 4; i++) Assert.Equal(10, Of(f, $"{i}").B.Y, 6);
        Assert.Equal(10, Of(f, "5").A.Y, 6);
    }

    [Fact]
    public void An_axis_whose_end_was_elsewhere_stays_and_a_point_is_taken_as_its_foot()
    {
        var f = F();
        Axis(f, "1", 0, 0, 0, 10);
        Axis(f, "2", 5, 0, 5, 10);
        Axis(f, "3", 10, 0, 10, 8);
        // Dragged by the start, to a point off the axis: its foot on the axis, 1.5 m further down.
        f.Run("drafting.moveAxisEnds", new JsonObject { ["gridId"] = Grid(f), ["tag"] = "1", ["end"] = "start", ["to"] = new JsonArray(0.7, -1.5) });
        Assert.Equal(-1.5, Of(f, "1").A.Y, 6);
        Assert.Equal(0, Of(f, "1").A.X, 6);
        Assert.Equal(-1.5, Of(f, "2").A.Y, 6);
        Assert.Equal(-1.5, Of(f, "3").A.Y, 6);
        // The end: axis 3 ends at 8 m, not on the line of the others' 10 m, so it stays.
        f.Run("drafting.moveAxisEnds", new JsonObject { ["gridId"] = Grid(f), ["tag"] = "1", ["end"] = "end", ["by"] = -1.0 });
        Assert.Equal(9, Of(f, "1").B.Y, 6);
        Assert.Equal(9, Of(f, "2").B.Y, 6);
        Assert.Equal(8, Of(f, "3").B.Y, 6);
    }

    [Fact]
    public void Only_the_axes_named_move_and_an_end_cannot_pass_its_other_end()
    {
        var f = F();
        Axis(f, "1", 0, 0, 0, 10);
        Axis(f, "2", 5, 0, 5, 10);
        Axis(f, "3", 10, 0, 10, 10);
        f.Run("drafting.moveAxisEnds", new JsonObject { ["gridId"] = Grid(f), ["tag"] = "1", ["end"] = "end", ["by"] = 3.0, ["tags"] = new JsonArray("1", "3") });
        Assert.Equal(13, Of(f, "1").B.Y, 6);
        Assert.Equal(10, Of(f, "2").B.Y, 6);
        Assert.Equal(13, Of(f, "3").B.Y, 6);
        // Axis 2 is shorter now: pulled 11 m down, its end would pass its start: refused, nothing moved.
        Assert.ThrowsAny<Exception>(() => f.Run("drafting.moveAxisEnds", new JsonObject { ["gridId"] = Grid(f), ["tag"] = "2", ["end"] = "end", ["by"] = -10.5 }));
        Assert.Equal(13, Of(f, "1").B.Y, 6);
        Assert.Equal(10, Of(f, "2").B.Y, 6);
    }
}
