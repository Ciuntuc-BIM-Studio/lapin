using System.Text.Json.Nodes;
using Lapin.Architecture;
using Lapin.Drafting;
using Lapin.Drawing;
using Lapin.Drawing.Views;
using Lapin.Geometry;
using Lapin.Model;
using Lapin.Platform;

namespace Lapin.Engine.Tests;

/// <summary>
/// Forum topic 635 (Rychlas; decision 4731, the user's answer of 27.12.2026, docs/plan-plan-regions.md §5): a plan region shows
/// another storey inside its outline, below or above, cut at that storey's own plan cut; halftone by default, or in the other
/// storey's own plan graphics, or in a view style of its own. Drawn by the engine's plan pass, so sheets and the PDF print it.
/// </summary>
public sealed class PlanRegionStoreyTests
{
    static readonly JsonArray Outline = new(new JsonArray(0, 0), new JsonArray(8, 0), new JsonArray(8, 4), new JsonArray(0, 4));

    /// <summary>A ground floor with a wall inside the region's outline and one outside, a first floor with a wall inside it, and a plan of the ground floor.</summary>
    static (Fixture F, string First, string GroundIn, string GroundOut, string FirstIn, string Plan) Project()
    {
        var f = new Fixture(new ArchitectureModule(), new DraftingModule());
        var first = (string)f.Run("storey.create", new JsonObject { ["name"] = "First floor", ["elevation"] = 3.0, ["height"] = 3.0 })!["id"]!;
        var groundIn = (string)f.Run("architecture.addWall", new JsonObject { ["storeyId"] = f.Storey, ["x1"] = 1, ["y1"] = 1, ["x2"] = 7, ["y2"] = 1, ["join"] = false })!["id"]!;
        var groundOut = (string)f.Run("architecture.addWall", new JsonObject { ["storeyId"] = f.Storey, ["x1"] = 1, ["y1"] = 8, ["x2"] = 7, ["y2"] = 8, ["join"] = false })!["id"]!;
        var firstIn = (string)f.Run("architecture.addWall", new JsonObject { ["storeyId"] = first, ["x1"] = 1, ["y1"] = 3, ["x2"] = 7, ["y2"] = 3, ["join"] = false })!["id"]!;
        var plan = (string)f.Run("view.create", new JsonObject { ["kind"] = "plan", ["storeyId"] = f.Storey, ["scale"] = 50 })!["id"]!;
        return (f, first, groundIn, groundOut, firstIn, plan);
    }

    static ViewDrawing Draw(Fixture f, string plan) => Views.Generate(f.Session.Reader, Views.Find(f.Model, plan)!).Drawing!;

    static HashSet<string> CutIds(ViewDrawing d) => d.Cuts.Select(c => c.Element).ToHashSet();

    [Fact]
    public void A_region_shows_the_storey_above_inside_its_outline_cut_at_its_own_plans_cut()
    {
        var (f, first, groundIn, groundOut, firstIn, plan) = Project();
        Assert.DoesNotContain(firstIn, CutIds(Draw(f, plan)));
        var region = (string)f.Run("view.addPlanRegion", new JsonObject { ["viewId"] = plan, ["outline"] = Outline.DeepClone(), ["showsStorey"] = first })!["id"]!;
        var d = Draw(f, plan);
        var cut = CutIds(d);
        // Inside: the first floor's wall cut (at +4.20), the ground floor's own wall gone; outside, the ground floor as before.
        Assert.Contains(firstIn, cut);
        Assert.DoesNotContain(groundIn, cut);
        Assert.Contains(groundOut, cut);
        Assert.All(d.Cuts.Where(c => c.Element == firstIn).SelectMany(c => c.Loops).SelectMany(l => l), p => Assert.True(p.Y > -1e-6 && p.Y < 4 + 1e-6, $"{p}"));
        // Its cut is the first floor's own plan's, derived on every ask: the first floor's plan cut at 0.5 m misses a wall from +3.60 up.
        var info = (JsonObject)f.Session.Query("view.planRegion", new JsonObject { ["id"] = region })!;
        Assert.Equal(first, (string?)info["showsStorey"]);
        Assert.Equal("halftone", (string?)info["showsGraphics"]);
        Assert.Equal(4.2, (double)info["resolved"]!["cut"]!, 6);
        var high = (string)f.Run("architecture.addWall", new JsonObject { ["storeyId"] = first, ["x1"] = 1, ["y1"] = 2, ["x2"] = 7, ["y2"] = 2, ["baseOffset"] = 0.6, ["height"] = 2.0, ["join"] = false })!["id"]!;
        var firstPlan = (string)f.Run("view.create", new JsonObject { ["kind"] = "plan", ["storeyId"] = first })!["id"]!;
        Assert.Contains(high, CutIds(Draw(f, plan)));
        f.Run("view.setRange", new JsonObject { ["id"] = firstPlan, ["cutHeight"] = 0.5 });
        Assert.DoesNotContain(high, CutIds(Draw(f, plan)));
        Assert.Contains(firstIn, CutIds(Draw(f, plan)));
        // Back to its plan's own storey: the region draws the ground floor by its own range again; undo shows the first floor again.
        f.Run("view.updatePlanRegion", new JsonObject { ["id"] = region, ["showsStorey"] = null });
        Assert.Contains(groundIn, CutIds(Draw(f, plan)));
        Assert.DoesNotContain(firstIn, CutIds(Draw(f, plan)));
        f.Session.Undo();
        Assert.Contains(firstIn, CutIds(Draw(f, plan)));
    }

    [Fact]
    public void A_region_shows_the_storey_below_too()
    {
        var f = new Fixture(new ArchitectureModule(), new DraftingModule());
        var first = (string)f.Run("storey.create", new JsonObject { ["name"] = "First floor", ["elevation"] = 3.0, ["height"] = 3.0 })!["id"]!;
        var below = (string)f.Run("architecture.addWall", new JsonObject { ["storeyId"] = f.Storey, ["x1"] = 1, ["y1"] = 1, ["x2"] = 7, ["y2"] = 1, ["join"] = false })!["id"]!;
        var plan = (string)f.Run("view.create", new JsonObject { ["kind"] = "plan", ["storeyId"] = first })!["id"]!;
        Assert.DoesNotContain(below, CutIds(Draw(f, plan)));
        f.Run("view.addPlanRegion", new JsonObject { ["viewId"] = plan, ["outline"] = Outline.DeepClone(), ["showsStorey"] = f.Storey });
        Assert.Contains(below, CutIds(Draw(f, plan)));
    }

    [Fact]
    public void The_other_storey_prints_halftone_by_default_or_in_its_own_graphics()
    {
        var (f, first, _, _, firstIn, plan) = Project();
        var region = (string)f.Run("view.addPlanRegion", new JsonObject { ["viewId"] = plan, ["outline"] = Outline.DeepClone(), ["showsStorey"] = first })!["id"]!;
        List<(Vec2 A, Vec2 B)> Segments(bool grey) => [.. Views.Render(f.Session.Reader, Views.Find(f.Model, plan)!, print: true).Pens
            .Where(p => p.Layer is PenLayer.Cut && (p.Stroke == Links.Halftone) == grey).SelectMany(p => p.Segments)];
        // The first floor's wall (y = 3) in grey on paper, the ground floor's outside in its own pens.
        Assert.Contains(Segments(true), s => s.A.Y > 2.5 && s.A.Y < 3.5 && s.B.Y > 2.5 && s.B.Y < 3.5);
        Assert.Contains(Segments(false), s => s.A.Y > 7.5 && s.B.Y > 7.5);
        Assert.DoesNotContain(Segments(false), s => s.A.Y > 2.5 && s.A.Y < 3.5 && s.B.Y > 2.5 && s.B.Y < 3.5);
        // Its own plan graphics: not greyed.
        f.Run("view.updatePlanRegion", new JsonObject { ["id"] = region, ["showsGraphics"] = "own" });
        Assert.Contains(Segments(false), s => s.A.Y > 2.5 && s.A.Y < 3.5 && s.B.Y > 2.5 && s.B.Y < 3.5);
        Assert.DoesNotContain(Segments(true), s => s.A.Y > 2.5 && s.A.Y < 3.5 && s.B.Y > 2.5 && s.B.Y < 3.5);
        // The other storey's plan hides its walls: its own graphics hide them in the region too; halftone keeps the host plan's.
        var firstPlan = (string)f.Run("view.create", new JsonObject { ["kind"] = "plan", ["storeyId"] = first })!["id"]!;
        f.Run("view.hideElements", new JsonObject { ["viewId"] = firstPlan, ["ids"] = new JsonArray(firstIn) });
        Assert.DoesNotContain(firstIn, CutIds(Draw(f, plan)));
        f.Run("view.updatePlanRegion", new JsonObject { ["id"] = region, ["showsGraphics"] = "halftone" });
        Assert.Contains(firstIn, CutIds(Draw(f, plan)));
        Assert.Null(f.Model.Get(region)!.Attrs[PlanRegions.GraphicsKey]);
    }

    [Fact]
    public void A_region_takes_a_view_style_of_its_own_and_refuses_what_is_not_a_storey_or_a_style()
    {
        var (f, first, _, _, _, plan) = Project();
        var region = (string)f.Run("view.addPlanRegion", new JsonObject { ["viewId"] = plan, ["outline"] = Outline.DeepClone(), ["showsStorey"] = first })!["id"]!;
        var style = ViewStyles.All(f.Model).First(s => s.Id != ViewStyles.Of(f.Model, Views.Find(f.Model, plan)!).Id).Id;
        f.Run("view.updatePlanRegion", new JsonObject { ["id"] = region, ["showsStyle"] = style });
        var seen = PlanRegions.AsView(f.Model, Views.Find(f.Model, plan)!, f.Model.Get(region)!);
        Assert.Equal(style, ViewStyles.Of(f.Model, seen).Id);
        Assert.Equal(first, seen.Str("storeyId"));
        Assert.Equal(plan, seen.Id);
        Assert.Throws<CommandException>(() => f.Run("view.updatePlanRegion", new JsonObject { ["id"] = region, ["showsStorey"] = plan }));
        Assert.Throws<CommandException>(() => f.Run("view.updatePlanRegion", new JsonObject { ["id"] = region, ["showsStyle"] = "no such style" }));
        Assert.Throws<CommandException>(() => f.Run("view.updatePlanRegion", new JsonObject { ["id"] = region, ["showsGraphics"] = "pink" }));
        // Its plan's own storey is no other storey: the setting goes.
        f.Run("view.updatePlanRegion", new JsonObject { ["id"] = region, ["showsStorey"] = f.Storey });
        Assert.Null(f.Model.Get(region)!.Attrs[PlanRegions.StoreyKey]);
    }

    [Fact]
    public void A_plan_with_a_region_of_its_own_storey_draws_as_before()
    {
        var (f, _, groundIn, groundOut, _, plan) = Project();
        f.Run("view.addPlanRegion", new JsonObject { ["viewId"] = plan, ["outline"] = Outline.DeepClone() });
        var cut = CutIds(Draw(f, plan));
        Assert.Contains(groundIn, cut);
        Assert.Contains(groundOut, cut);
        Assert.DoesNotContain(Views.Render(f.Session.Reader, Views.Find(f.Model, plan)!, print: true).Pens, p => p.Layer is PenLayer.Cut && p.Stroke == Links.Halftone);
    }

    [Fact]
    public void A_regions_own_range_cuts_a_high_window_at_its_height()
    {
        // Forum topic 635, Victor1's post 2: the main use, as Revit's, is a region on the same level with its own cut, for a window
        // set higher than the plan's cut. The plan cuts at 1.20 m: the wall is solid where a window sits from 1.60 m; a region
        // cut at 2.00 m round it cuts the wall's opening there, where the window is drawn.
        var f = new Fixture(new ArchitectureModule(), new DraftingModule());
        var wall = (string)f.Run("architecture.addWall", new JsonObject { ["storeyId"] = f.Storey, ["x1"] = 0, ["y1"] = 0, ["x2"] = 10, ["y2"] = 0, ["height"] = 3.5 })!["id"]!;
        var window = (string)f.Run("architecture.addWindow", new JsonObject { ["wallId"] = wall, ["along"] = 7, ["sill"] = 1.6 })!["id"]!;
        var plan = (string)f.Run("view.create", new JsonObject { ["kind"] = "plan", ["storeyId"] = f.Storey })!["id"]!;
        bool Solid(ViewDrawing d, double x) => d.Cuts.Where(c => c.Element == wall).Any(c => Polygon2.Inside(c.Loops, new Vec2(x, 0)));
        var before = Draw(f, plan);
        Assert.True(Solid(before, 7));
        f.Run("view.addPlanRegion", new JsonObject { ["viewId"] = plan, ["outline"] = new JsonArray(new JsonArray(5, -1), new JsonArray(9, -1), new JsonArray(9, 1), new JsonArray(5, 1)), ["cutHeight"] = 2.0 });
        var d = Draw(f, plan);
        Assert.False(Solid(d, 7));
        Assert.True(Solid(d, 2));
        Assert.Contains(d.Lines, l => l.Element == window && l.A.X > 5 && l.A.X < 9);
    }
}
