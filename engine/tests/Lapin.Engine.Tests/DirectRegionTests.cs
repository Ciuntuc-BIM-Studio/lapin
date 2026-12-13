using System.Text.Json.Nodes;
using Lapin.Architecture;
using Lapin.Drafting;
using Lapin.Geometry;
using Lapin.Model;
using Lapin.Phases;
using Lapin.Platform;
using Lapin.Studio;

namespace Lapin.Engine.Tests;

/// <summary>
/// Closed regions of 2D outlines (docs/plan-direct-3d-modelling.md, stage 3, decision 3221): a rectangle drawn on a plan is
/// a region, a line through it splits it in two, a loop inside is a hole; each extruded into a new solid.
/// </summary>
public class DirectRegionTests
{
    static Fixture F(bool phases = false) => phases
        ? new(new ArchitectureModule(), new DraftingModule(), new StudioModule(), new PhasesModule())
        : new(new ArchitectureModule(), new DraftingModule(), new StudioModule());
    static JsonArray J(double x, double y) => [x, y];
    static JsonArray J3(double x, double y, double z) => [x, y, z];
    static string Plan(Fixture f) => (string)f.Run("view.create", new JsonObject { ["kind"] = "plan", ["storeyId"] = f.Storey })!["id"]!;
    static string Draw(Fixture f, string view, JsonObject shape) => (string)f.Run("drafting.draw", new JsonObject { ["viewId"] = view, ["shape"] = shape })!["ids"]![0]!;
    static JsonObject Rect(double x0, double y0, double x1, double y1) =>
        new() { ["type"] = "polyline", ["pts"] = new JsonArray(J(x0, y0), J(x1, y0), J(x1, y1), J(x0, y1)), ["closed"] = true };
    static JsonObject Line(double x1, double y1, double x2, double y2) => new() { ["type"] = "line", ["a"] = J(x1, y1), ["b"] = J(x2, y2) };
    static double Vol(Fixture f, string id) => f.Session.Geometry(id)!.Parts.Sum(p => Measure.Volume(p.Solid));
    static string Id(JsonNode? r) => (string)r!["id"]!;
    static JsonObject Pick(string id, Vec3 p, Vec3 n, double d) => new() { ["id"] = id, ["point"] = J3(p.X, p.Y, p.Z), ["normal"] = J3(n.X, n.Y, n.Z), ["distance"] = d };

    /// <summary>A 1 × 1 square on the plan extruded 1 m up: a unit cube.</summary>
    static (Fixture F, string Plan, string Cube) Cube(bool phases = false)
    {
        var f = F(phases);
        var plan = Plan(f);
        var cube = Id(f.Run("studio.extrude", new JsonObject { ["profileId"] = Draw(f, plan, Rect(0, 0, 1, 1)), ["depth"] = 1 }));
        return (f, plan, cube);
    }

    // ------------------------------------------------------------ closed regions of 2D outlines

    static JsonObject RegionAt(Fixture f, string view, double x, double y) =>
        (JsonObject)f.Session.Query("studio.regionAt", new JsonObject { ["viewId"] = view, ["point"] = J3(x, y, 0) })!;

    [Fact]
    public void A_rectangle_is_a_region_and_a_line_through_it_splits_it_in_two()
    {
        var f = F();
        var plan = Plan(f);
        Draw(f, plan, Rect(0, 0, 4, 2));
        Assert.Equal(8, (double)RegionAt(f, plan, 1, 1)["area"]!, 9);
        Assert.Null(f.Session.Query("studio.regionAt", new JsonObject { ["viewId"] = plan, ["point"] = J3(5, 1, 0) }));
        // A line drawn through it, past both sides: two regions, each selectable on its own.
        Draw(f, plan, Line(1, -1, 1, 3));
        var left = RegionAt(f, plan, 0.5, 1);
        var right = RegionAt(f, plan, 3, 1);
        Assert.Equal(2, (double)left["area"]!, 9);
        Assert.Equal(6, (double)right["area"]!, 9);
        Assert.Equal(J3(0, 0, 1).ToJsonString(), left["normal"]!.ToJsonString());
        Assert.Equal(f.Storey, (string?)left["storeyId"]);
        // The same asked by a ray from above.
        var byRay = (JsonObject)f.Session.Query("studio.regionAt", new JsonObject { ["viewId"] = plan, ["ray"] = new JsonObject { ["origin"] = J3(3, 1, 10), ["dir"] = J3(0, 0, -1) } })!;
        Assert.Equal(6, (double)byRay["area"]!, 9);
        // A level's own plan (plan:<storey>, where the 3D view's Rectangle on the level draws) is asked the same way.
        var level = "plan:" + f.Storey;
        Draw(f, level, Rect(10, 0, 12, 3));
        Assert.Equal(6, (double)RegionAt(f, level, 11, 1)["area"]!, 9);
        Assert.Null(f.Session.Query("studio.regionAt", new JsonObject { ["viewId"] = level, ["point"] = J3(1, 1, 0) }));
    }

    [Fact]
    public void A_loop_inside_a_region_is_its_hole_and_a_region_of_its_own()
    {
        var f = F();
        var plan = Plan(f);
        Draw(f, plan, Rect(0, 0, 4, 4));
        Draw(f, plan, Rect(1, 1, 2, 2));
        var outer = RegionAt(f, plan, 3, 3);
        Assert.Equal(15, (double)outer["area"]!, 9);
        Assert.Single(outer["holes"]!.AsArray());
        Assert.Equal(1, (double)RegionAt(f, plan, 1.5, 1.5)["area"]!, 9);
    }

    [Fact]
    public void Lines_meeting_end_to_end_close_a_region_and_a_far_drawing_does_not_change_it()
    {
        var f = F();
        var plan = Plan(f);
        // A triangle of three separate lines, a big frame 200 m away, and a 300 m frame round everything.
        Draw(f, plan, Line(0, 0, 3, 0)); Draw(f, plan, Line(3, 0, 0, 3)); Draw(f, plan, Line(0, 3, 0, 0));
        Draw(f, plan, Rect(200, 200, 260, 230));
        Draw(f, plan, Rect(-20, -20, 280, 280));
        Assert.Equal(4.5, (double)RegionAt(f, plan, 0.5, 0.5)["area"]!, 9);
        // Outside the triangle the region is the big frame's, less the triangle's and the far frame's areas (its holes).
        var round = RegionAt(f, plan, 10, 10);
        Assert.Equal(300 * 300 - 4.5 - 60 * 30, (double)round["area"]!, 6);
        Assert.Equal(2, round["holes"]!.AsArray().Count);
    }

    [Fact]
    public void A_region_extruded_as_new_is_a_solid_of_the_region_on_its_storey()
    {
        var f = F();
        var plan = Plan(f);
        Draw(f, plan, Rect(0, 0, 4, 2));
        Draw(f, plan, Line(1, -1, 1, 3));
        var region = RegionAt(f, plan, 3, 1);
        var made = Id(f.Run("studio.extrudeNew", new JsonObject
        {
            ["outline"] = region["outline"]!.DeepClone(), ["holes"] = region["holes"]!.DeepClone(), ["normal"] = region["normal"]!.DeepClone(),
            ["storeyId"] = region["storeyId"]!.DeepClone(), ["distance"] = 0.3, ["class"] = "SLAB",
        }));
        Assert.Equal(6 * 0.3, Vol(f, made), 6);
        Assert.Equal(f.Storey, Spatial.StoreyOf(f.Model, made)!.Id);
        Assert.Equal("IfcSlab", f.Model.Get(made)!.Str("exportAs"));
        // A region off one plane is refused.
        Assert.Throws<CommandException>(() => f.Run("studio.extrudeNew", new JsonObject
        {
            ["outline"] = new JsonArray(J3(0, 0, 0), J3(1, 0, 0), J3(1, 1, 0.5), J3(0, 1, 0)), ["normal"] = J3(0, 0, 1), ["distance"] = 0.3,
        }));
    }
}
