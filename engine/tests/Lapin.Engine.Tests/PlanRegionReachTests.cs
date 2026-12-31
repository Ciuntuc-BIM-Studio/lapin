using System.Text.Json.Nodes;
using Lapin.Architecture;
using Lapin.Drafting;
using Lapin.Drawing.Views;
using Lapin.Platform;

namespace Lapin.Engine.Tests;

/// <summary>
/// Forum topic 635 (Rychlas, decision 4662): a plan region's own range is what shows another floor inside it. A region on the
/// first floor's plan whose cut and range reach down to the ground floor draws the ground floor's walls inside its outline, seen
/// from above; outside it the plan shows its own floor only.
/// </summary>
public sealed class PlanRegionReachTests
{
    [Fact]
    public void A_region_reaching_down_shows_the_floor_below_inside_its_outline()
    {
        var f = new Fixture(new ArchitectureModule(), new DraftingModule());
        var first = (string)f.Run("storey.create", new JsonObject { ["name"] = "First floor", ["elevation"] = 3.0, ["height"] = 3.0 })!["id"]!;
        var below = (string)f.Run("architecture.addWall", new JsonObject { ["storeyId"] = f.Storey, ["x1"] = 2, ["y1"] = 2, ["x2"] = 6, ["y2"] = 2, ["height"] = 2.8, ["join"] = false })!["id"]!;
        var plan = (string)f.Run("view.create", new JsonObject { ["kind"] = "plan", ["storeyId"] = first, ["scale"] = 50 })!["id"]!;
        ViewDrawing Draw() => Views.Generate(f.Session.Reader, Views.Find(f.Model, plan)!).Drawing!;
        Assert.DoesNotContain(Draw().Lines, l => l.Element == below);

        // Cut 1.8 m under the first floor (1.2 m over the ground floor), its bottom and depth on the level below.
        f.Run("view.addPlanRegion", new JsonObject
        {
            ["viewId"] = plan, ["outline"] = new JsonArray(new JsonArray(0, 0), new JsonArray(8, 0), new JsonArray(8, 4), new JsonArray(0, 4)), ["cutHeight"] = -1.8,
            ["top"] = new JsonObject { ["level"] = "self", ["offset"] = 2.3 },
            ["bottom"] = new JsonObject { ["level"] = "below", ["offset"] = 0 }, ["depth"] = new JsonObject { ["level"] = "below", ["offset"] = 0 },
        });
        var d = Draw();
        var lines = d.Lines.Where(l => l.Element == below).ToList();
        Assert.NotEmpty(lines);
        Assert.All(lines, l => Assert.True(l.A.X >= -1e-6 && l.A.X <= 8 + 1e-6 && l.A.Y >= -1e-6 && l.A.Y <= 4 + 1e-6, $"{l.A}"));
    }
}
