using System.Text.Json.Nodes;
using Lapin.Architecture;
using Lapin.Drafting;
using Lapin.Drawing.Views;
using Lapin.Geometry;
using Lapin.Model;
using Lapin.Platform;

namespace Lapin.Engine.Tests;

/// <summary>
/// Forum topic 404, post 11 (aestepa): in the plan of the storey a stair climbs to, a dimension snapped to the stair's corner
/// held on nothing (a free point), while in the stair's own storey's plan it held on the stair's edge. The upper plan draws the
/// stair by its marks alone, so its drawing had none of the stair's lines to hold on; they are there now, less what the floor
/// above hides. A point snapped to a mark's vertex, sent to the interface to five decimals, is taken at the vertex itself.
/// His synthetic case: storeys at 0 and +2.95 m, a left-turn stair, the same wall on each storey, both plans turned 48.6°.
/// </summary>
public class StairHoldUpperPlanTests
{
    static readonly Vec2 Corner = new(0.437292929, 0.242435340), Face = new(1.399337374, 0.775793086), At = new(0.646878503, 1.101838555);

    static (Fixture F, string Lower, string Upper, string Stair) Project(bool floorAbove = false)
    {
        var f = new Fixture(new ArchitectureModule(), new DraftingModule());
        var lower = f.Storey;
        var upper = (string)f.Run("storey.create", new JsonObject { ["name"] = "Upper", ["elevation"] = 2.95, ["height"] = 2.95 })!["id"]!;
        if (floorAbove)
            f.Run("architecture.addSlab", new JsonObject { ["storeyId"] = upper, ["points"] = new JsonArray(new JsonArray(-6, -6), new JsonArray(6, -6), new JsonArray(6, 6), new JsonArray(-6, 6)) });
        var stair = (string)f.Run("architecture.addStair", new JsonObject { ["storeyId"] = lower, ["x"] = 0, ["y"] = 0, ["x2"] = 0.484870679, ["y2"] = -0.874585859, ["turn"] = "left" })!["id"]!;
        foreach (var s in new[] { lower, upper })
            f.Run("architecture.addWall", new JsonObject { ["storeyId"] = s, ["x1"] = 1.023789928, ["y1"] = 1.710987780, ["x2"] = 4.902755360, ["y2"] = -5.285699091, ["height"] = 2.95 });
        foreach (var s in new[] { lower, upper })
            f.Run("view.setOrientation", new JsonObject { ["id"] = "plan:" + s, ["angle"] = 48.6 });
        return (f, lower, upper, stair);
    }

    static Entity PlanOf(Fixture f, string storey) => f.Model.OfClass(Views.Class).First(v => v.Str("kind") == "plan" && v.Str("storeyId") == storey);

    [Theory]
    [InlineData(false, false, false)]
    [InlineData(false, true, false)]
    [InlineData(true, false, false)]
    [InlineData(true, true, false)]
    [InlineData(false, false, true)]
    [InlineData(true, false, true)]
    public void A_dimension_to_the_stair_s_corner_holds_on_the_stair_in_both_plans(bool upperPlan, bool underlay, bool rounded)
    {
        var (f, lower, upper, stair) = Project();
        var storey = upperPlan ? upper : lower;
        var view = PlanOf(f, storey);
        Assert.Equal(48.6, view.Num("orientation"), 9);
        if (underlay) f.Run("view.setUnderlay", new JsonObject { ["id"] = view.Id, ["storeyId"] = upperPlan ? lower : upper });
        // The corner as the interface sends it after snapping to the upper plan's marks (five decimals), or as typed.
        var corner = rounded ? new Vec2(Math.Round(Corner.X, 5), Math.Round(Corner.Y, 5)) : Corner;
        var dim = (string)f.Run("drafting.addDimension", new JsonObject { ["viewId"] = view.Id, ["pts"] = new JsonArray(new JsonArray(corner.X, corner.Y), new JsonArray(Face.X, Face.Y)), ["at"] = new JsonArray(At.X, At.Y) })!["id"]!;
        var info = (JsonObject)f.Session.Query("drafting.dimension", new JsonObject { ["id"] = dim })!;
        Assert.Equal("edge", (string?)info["holds"]![0]);
        Assert.Equal(stair, (string?)info["ends"]![0]![0]);
        Assert.Equal("edge", (string?)info["holds"]![1]);
        Assert.Equal(1.1, info["value"]!.GetValue<double>(), 6);
        var p = Args.PointOf(info["points"]![0]);
        Assert.True((p - Corner).Length < 1e-6, $"the corner itself: {p}");

        // It follows the stair moved, in the upper plan as in the lower.
        f.Run("element.transform", new JsonObject { ["ids"] = new JsonArray(stair), ["op"] = "move", ["by"] = new JsonArray(0.2, 0.1) });
        var moved = Args.PointOf(((JsonObject)f.Session.Query("drafting.dimension", new JsonObject { ["id"] = dim })!)["points"]![0]);
        Assert.True((moved - (Corner + new Vec2(0.2, 0.1))).Length < 1e-6, $"moved with the stair: {moved}");
    }

    [Fact]
    public void The_upper_plan_holds_only_on_what_the_floor_above_leaves_seen()
    {
        var (f, lower, upper, stair) = Project(floorAbove: true);
        var low = Views.Generate(f.Session.Reader, PlanOf(f, lower)).Drawing!.Outlines!.Where(l => l.Element == stair).ToList();
        var up = Views.Generate(f.Session.Reader, PlanOf(f, upper)).Drawing!.Outlines?.Where(l => l.Element == stair).ToList() ?? [];
        Assert.NotEmpty(up);
        // The floor above hides the foot of the stair: the upper plan's lines are fewer or shorter than the lower's.
        Assert.True(up.Sum(l => (l.B - l.A).Length) < low.Sum(l => (l.B - l.A).Length) - 0.1, $"up {up.Sum(l => (l.B - l.A).Length)}, low {low.Sum(l => (l.B - l.A).Length)}");
        // A plan of a storey the stair does not reach draws none of it.
        var top = (string)f.Run("storey.create", new JsonObject { ["name"] = "Top", ["elevation"] = 5.9, ["height"] = 2.95 })!["id"]!;
        Assert.DoesNotContain(Views.Generate(f.Session.Reader, Views.Find(f.Model, "plan:" + top)!).Drawing!.Outlines ?? [], l => l.Element == stair);
    }
}
