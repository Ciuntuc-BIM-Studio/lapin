using System.Text.Json.Nodes;
using Lapin.Architecture;
using Lapin.Drafting;
using Lapin.Geometry;
using Lapin.Platform;
using Lapin.Studio;
using Xunit;

namespace Lapin.Engine.Tests;

/// <summary>
/// GitHub #34's "cut a wall cleanly using other elements" (decision 1352): a wall cut live by another element (Revit's Cut
/// Geometry) is Studio's Subtract with the wall as its target (studio.boolean, IfcRelInterferesElements). The wall's body, its
/// quantities and its plan's cut follow the cutting element as it moves; Remove operation gives the wall back whole; the
/// cutting element stays drawn and editable.
/// </summary>
public class WallCutByElementTests
{
    static double Vol(Fixture f, string id) => f.Session.Geometry(id)!.Parts.Sum(p => Measure.Volume(p.Solid));
    static double Area(Vec2[] loop) { var a = 0.0; for (var i = 0; i < loop.Length; i++) a += Vec2.Cross(loop[i], loop[(i + 1) % loop.Length]); return Math.Abs(a) / 2; }

    [Fact]
    public void A_wall_cut_by_a_box_loses_its_volume_and_its_plan_cut_there_follows_it_and_is_whole_again()
    {
        var f = new Fixture(new ArchitectureModule(), new DraftingModule(), new StudioModule());
        var wall = f.Wall(0, 0, 6, 0, height: 3);
        var plain = Vol(f, wall);
        var t = f.Bounds(wall).Max.Y - f.Bounds(wall).Min.Y;
        // A 1 m box through the wall, 2 m across it, its whole height.
        var box = (string)f.Run("studio.primitive", new JsonObject { ["shape"] = "box", ["at"] = new JsonArray(2.5, 0, 0), ["width"] = 1.0, ["length"] = 2.0, ["height"] = 3.0 })!["id"]!;
        Assert.Equal(plain, Vol(f, wall), 9);
        // Before the Subtract the cut order cuts the box by the wall (it ranks over a Studio solid).
        Assert.True(Vol(f, box) < 6 - 0.1);
        f.Run("studio.boolean", new JsonObject { ["op"] = "subtract", ["target"] = wall, ["tools"] = new JsonArray(box) });
        // The box stays whole: the wall it cuts does not cut it back by the cut order.
        Assert.Equal(6, Vol(f, box), 6);
        Assert.Equal(plain * 5 / 6, Vol(f, wall), 3);
        // The plan cuts it there too.
        f.EveryLayerInPlans();
        var plan = (string)f.Run("view.create", new JsonObject { ["kind"] = "plan", ["storeyId"] = f.Storey, ["scale"] = 50 })!["id"]!;
        double Cut() => Views.Render(f.Session.Reader, Views.Find(f.Model, plan)!).Generated!.Cuts.Where(c => c.Element == wall).Sum(c => c.Loops.Sum(Area));
        Assert.Equal(5 * t, Cut(), 2);
        // It follows the box: half of it moved off the wall's end.
        f.Run("element.transform", new JsonObject { ["ids"] = new JsonArray(box), ["op"] = "move", ["by"] = new JsonArray(3.5, 0) });
        Assert.Equal(plain * 5.5 / 6, Vol(f, wall), 3);
        // Remove operation: whole again, the box still there.
        f.Run("studio.removeBoolean", new JsonObject { ["ids"] = new JsonArray(wall) });
        Assert.Equal(plain, Vol(f, wall), 6);
        Assert.NotNull(f.Model.Get(box));
    }

    /// <summary>
    /// Archicad's subtraction with upward or downward extrusion (GitHub #130, decision 1371): a small box in the middle of the wall
    /// cuts only itself plain, all the wall over it extruded upward, all under it extruded downward; changed in place on the same
    /// operation, one relation still.
    /// </summary>
    [Theory]
    [InlineData(null, 0.5)]
    [InlineData("up", 2.0)]
    [InlineData("down", 1.5)]
    public void A_subtraction_extruded_upward_or_downward_cuts_all_the_wall_over_or_under_its_tool(string? extrude, double cutHeight)
    {
        var f = new Fixture(new ArchitectureModule(), new DraftingModule(), new StudioModule());
        var wall = f.Wall(0, 0, 6, 0, height: 3);
        var plain = Vol(f, wall);
        // A 1 m box through the wall, 2 m across it, 0.5 m high from 1 m up.
        var box = (string)f.Run("studio.primitive", new JsonObject { ["shape"] = "box", ["at"] = new JsonArray(2.5, 0, 1.0), ["width"] = 1.0, ["length"] = 2.0, ["height"] = 0.5 })!["id"]!;
        var args = new JsonObject { ["op"] = "subtract", ["target"] = wall, ["tools"] = new JsonArray(box) };
        if (extrude != null) args["extrude"] = extrude;
        f.Run("studio.boolean", args);
        Assert.Equal(plain * (1.0 / 6) * (3 - cutHeight) / 3 + plain * 5 / 6, Vol(f, wall), 3);
        // The same tool asked plain again: the one operation changed back, not a second one.
        f.Run("studio.boolean", new JsonObject { ["op"] = "subtract", ["target"] = wall, ["tools"] = new JsonArray(box) });
        Assert.Equal(plain * (1.0 / 6) * 2.5 / 3 + plain * 5 / 6, Vol(f, wall), 3);
        Assert.Single(f.Model.Relations, r => r.Class == Lapin.Model.IfcClass.RelInterferesElements);
    }

    [Fact]
    public void Only_a_subtraction_extrudes_its_tool()
    {
        var f = new Fixture(new ArchitectureModule(), new DraftingModule(), new StudioModule());
        var wall = f.Wall(0, 0, 6, 0, height: 3);
        var box = (string)f.Run("studio.primitive", new JsonObject { ["shape"] = "box", ["at"] = new JsonArray(2.5, 0, 1.0), ["width"] = 1.0, ["length"] = 2.0, ["height"] = 0.5 })!["id"]!;
        Assert.Throws<CommandException>(() => f.Run("studio.boolean", new JsonObject { ["op"] = "union", ["target"] = wall, ["tools"] = new JsonArray(box), ["extrude"] = "up" }));
        Assert.Throws<CommandException>(() => f.Run("studio.boolean", new JsonObject { ["op"] = "subtract", ["target"] = wall, ["tools"] = new JsonArray(box), ["extrude"] = "sideways" }));
    }
}
