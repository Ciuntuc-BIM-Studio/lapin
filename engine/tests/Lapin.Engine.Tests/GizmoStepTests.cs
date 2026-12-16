using System.Text.Json.Nodes;
using Lapin.Geometry;
using Lapin.Architecture;
using Lapin.Drafting;
using Lapin.Model;
using Lapin.Platform;
using Lapin.Studio;

namespace Lapin.Engine.Tests;

/// <summary>
/// The steps the 3D view's gizmo gives a Studio solid (in-app idea #322, forum topic 541): a scale about a point, every way or
/// along one axis, and a turn or a scale given in the model on a solid drawn on a section and placed in plan since.
/// </summary>
public class GizmoStepTests
{
    static Fixture F() => new(new ArchitectureModule(), new DraftingModule(), new StudioModule());
    static JsonArray J(double x, double y) => [x, y];
    static JsonArray J3(double x, double y, double z) => [x, y, z];
    static string Id(JsonNode? r) => (string)r!["id"]!;
    static double Vol(Fixture f, string id) => f.Session.Geometry(id)!.Parts.Sum(p => Measure.Volume(p.Solid));
    static JsonObject Rect(double x0, double y0, double x1, double y1) =>
        new() { ["type"] = "polyline", ["pts"] = new JsonArray(J(x0, y0), J(x1, y0), J(x1, y1), J(x0, y1)), ["closed"] = true };

    static (Fixture F, string Cube) Cube()
    {
        var f = F();
        var plan = (string)f.Run("view.create", new JsonObject { ["kind"] = "plan", ["storeyId"] = f.Storey })!["id"]!;
        var profile = (string)f.Run("drafting.draw", new JsonObject { ["viewId"] = plan, ["shape"] = Rect(0, 0, 1, 1) })!["ids"]![0]!;
        return (f, Id(f.Run("studio.extrude", new JsonObject { ["profileId"] = profile, ["depth"] = 1 })));
    }

    static void Step(Fixture f, string id, JsonObject feature) => f.Run("studio.addFeature", new JsonObject { ["ids"] = new JsonArray(id), ["feature"] = feature });

    [Fact]
    public void A_scale_every_way_and_one_along_an_axis()
    {
        var (f, cube) = Cube();
        Step(f, cube, new JsonObject { ["op"] = "scale", ["centre"] = J3(0, 0, 0), ["factor"] = 2 });
        Assert.Equal(8, Vol(f, cube), 6);
        var b = f.Bounds(cube);
        Assert.Equal(0, b.Min.X, 6); Assert.Equal(2, b.Max.X, 6); Assert.Equal(2, b.Max.Z, 6);
        // Then three times as tall, about its middle height: the base goes down by 2 m, the top up by 2 m.
        Step(f, cube, new JsonObject { ["op"] = "scale", ["centre"] = J3(1, 1, 1), ["axis"] = J3(0, 0, 1), ["factor"] = 3 });
        b = f.Bounds(cube);
        Assert.Equal(-2, b.Min.Z, 6); Assert.Equal(4, b.Max.Z, 6);
        Assert.Equal(2, b.Max.X - b.Min.X, 6);
        Assert.Equal(24, Vol(f, cube), 6);
    }

    [Fact]
    public void A_scale_goes_with_the_solid_moved_in_plan_and_a_factor_of_nothing_is_refused()
    {
        var (f, cube) = Cube();
        Step(f, cube, new JsonObject { ["op"] = "scale", ["centre"] = J3(0, 0, 0), ["axis"] = J3(1, 0, 0), ["factor"] = 2 });
        f.Run("element.transform", new JsonObject { ["ids"] = new JsonArray(cube), ["op"] = "move", ["by"] = J(5, 0) });
        var b = f.Bounds(cube);
        Assert.Equal(5, b.Min.X, 6); Assert.Equal(7, b.Max.X, 6);
        // Turned a quarter in plan about the origin: the stretch turns with it (now along y).
        f.Run("element.transform", new JsonObject { ["ids"] = new JsonArray(cube), ["op"] = "rotate", ["center"] = J(0, 0), ["angle"] = 90 });
        b = f.Bounds(cube);
        Assert.Equal(1, b.Max.X - b.Min.X, 6); Assert.Equal(2, b.Max.Y - b.Min.Y, 6);
        Assert.Throws<CommandException>(() => f.Run("studio.addFeature", new JsonObject { ["id"] = cube, ["feature"] = new JsonObject { ["op"] = "scale", ["centre"] = J3(0, 0, 0), ["factor"] = 0 } }));
    }

    [Fact]
    public void A_turn_and_a_scale_given_in_the_model_on_a_solid_placed_off_its_sketch()
    {
        var f = F();
        var section = Id(f.Run("view.create", new JsonObject { ["kind"] = "section", ["start"] = J(0, 10), ["end"] = J(10, 10) }));
        var profile = (string)f.Run("drafting.draw", new JsonObject { ["viewId"] = section, ["shape"] = Rect(1, 0, 2, 1) })!["ids"]![0]!;
        var s = Id(f.Run("studio.extrude", new JsonObject { ["profileId"] = profile, ["depth"] = 0.5 }));
        // Placed: moved 3 m east and turned a quarter in plan, so its steps are done in other coordinates than the model's.
        f.Run("element.transform", new JsonObject { ["ids"] = new JsonArray(s), ["op"] = "move", ["by"] = J(3, 0) });
        f.Run("element.transform", new JsonObject { ["ids"] = new JsonArray(s), ["op"] = "rotate", ["center"] = J(0, 0), ["angle"] = 90 });
        var b0 = f.Bounds(s);
        var v0 = Vol(f, s);
        // Twice its size about its lowest corner, given in the model: that corner stays where it is.
        Step(f, s, new JsonObject { ["op"] = "scale", ["centre"] = J3(b0.Min.X, b0.Min.Y, b0.Min.Z), ["factor"] = 2, ["world"] = true });
        var b1 = f.Bounds(s);
        Assert.Equal(b0.Min.X, b1.Min.X, 6); Assert.Equal(b0.Min.Y, b1.Min.Y, 6); Assert.Equal(b0.Min.Z, b1.Min.Z, 6);
        Assert.Equal(2 * (b0.Max.X - b0.Min.X), b1.Max.X - b1.Min.X, 6);
        Assert.Equal(8 * v0, Vol(f, s), 6);
        // A half turn about the upright line through that corner, given in the model: it lies on the corner's other side.
        Step(f, s, new JsonObject { ["op"] = "rotate", ["centre"] = J3(b1.Min.X, b1.Min.Y, 0), ["axis"] = J3(0, 0, 1), ["angle"] = 180, ["world"] = true });
        var b2 = f.Bounds(s);
        Assert.Equal(b1.Min.X, b2.Max.X, 6); Assert.Equal(b1.Min.Y, b2.Max.Y, 6);
        Assert.Equal(b1.Min.Z, b2.Min.Z, 6);
        // The flag is not kept on the step.
        var node = f.Session.Snapshot().Nodes.Single(n => n.Id == s);
        Assert.DoesNotContain("world", ((JsonArray)node.Props["features"]!).OfType<JsonObject>().SelectMany(x => x.Select(kv => kv.Key)));
    }
}
