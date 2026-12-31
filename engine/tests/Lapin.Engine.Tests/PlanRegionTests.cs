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
/// Plan regions (forum topics 414 and 253, decision 1661, docs/plan-plan-regions.md R1): a part of a plan drawn with a range of its
/// own. A split-level model (a mezzanine 1.5 m up, a storey's part sunk into a sloped site): the walls in the region cut at its
/// height, the rest at the plan's; a wall across the outline drawn on each side by that side's range; regions never overlap; a
/// plan with no region draws byte for byte as before.
/// </summary>
public class PlanRegionTests
{
    static Fixture F() => new(new ArchitectureModule(), new DraftingModule());

    /// <summary>A wall on the lowest storey from its base offset, its own height.</summary>
    static string Wall(Fixture f, double x1, double y1, double x2, double y2, double height, double baseOffset = 0) =>
        (string)f.Run("architecture.addWall", new JsonObject
        {
            ["storeyId"] = f.Storey, ["x1"] = x1, ["y1"] = y1, ["x2"] = x2, ["y2"] = y2, ["height"] = height, ["baseOffset"] = baseOffset, ["join"] = false,
        })!["id"]!;

    static string Plan(Fixture f) => (string)f.Run("view.create", new JsonObject { ["kind"] = "plan", ["storeyId"] = f.Storey, ["scale"] = 50 })!["id"]!;

    static JsonArray Rect(double x0, double y0, double x1, double y1) =>
        new(new JsonArray(x0, y0), new JsonArray(x1, y0), new JsonArray(x1, y1), new JsonArray(x0, y1));

    static string Region(Fixture f, string plan, JsonArray outline, double cut, JsonObject? more = null)
    {
        var a = new JsonObject { ["viewId"] = plan, ["outline"] = outline, ["cutHeight"] = cut };
        foreach (var (k, v) in more ?? []) a[k] = v?.DeepClone();
        return (string)f.Run("view.addPlanRegion", a)!["id"]!;
    }

    static ViewDrawing Drawing(Fixture f, string plan) => Views.Generate(f.Session.Reader, Views.Find(f.Model, plan)!).Drawing!;

    static List<DLine> Lines(ViewDrawing d, string element, string role) => [.. d.Lines.Where(l => l.Element == element && l.Role == role)];

    [Fact]
    public void A_script_lists_a_plan_s_regions_with_their_ranges_and_another_plan_has_none()
    {
        // view.planRegions: kept for scripts (decision 1661, R1); each region as view.planRegion describes it.
        var f = F();
        var plan = Plan(f);
        var other = Plan(f);
        var a = Region(f, plan, Rect(0, 0, 8, 4), cut: 2.0);
        var b = Region(f, plan, Rect(10, 0, 14, 4), cut: 0.6);
        var list = f.Session.Query("view.planRegions", new JsonObject { ["viewId"] = plan })!.AsArray();
        Assert.Equal(new[] { a, b }.Order(), list.Select(x => (string)x!["id"]!).Order());
        var ra = list.Single(x => (string?)x!["id"] == a)!;
        Assert.Equal(2.0, (double)ra["cutHeight"]!, 9);
        Assert.Equal(32, (double)ra["area"]!, 6);
        Assert.Equal(plan, (string?)ra["viewId"]);
        Assert.True(JsonNode.DeepEquals(f.Session.Query("view.planRegion", new JsonObject { ["id"] = b }), list.Single(x => (string?)x!["id"] == b)));
        Assert.Empty(f.Session.Query("view.planRegions", new JsonObject { ["viewId"] = other })!.AsArray());
        Assert.Empty(f.Session.Query("view.planRegions", new JsonObject { ["viewId"] = "nowhere" })!.AsArray());
    }

    [Fact]
    public void A_mezzanine_inside_a_region_is_cut_at_the_regions_height_and_the_rest_at_the_plans()
    {
        var f = F();
        // The mezzanine's wall, 1.5 to 2.5 m: over the plan's cut (1.2 m).
        var mezzanine = Wall(f, 2, 2, 6, 2, height: 1.0, baseOffset: 1.5);
        // A wall on the floor, beside the region: cut by the plan.
        var ground = Wall(f, 12, 0, 12, 4, height: 3);
        var plan = Plan(f);
        Assert.Empty(Lines(Drawing(f, plan), mezzanine, LineRole.Cut));
        Assert.NotEmpty(Lines(Drawing(f, plan), ground, LineRole.Cut));

        Region(f, plan, Rect(0, 0, 8, 4), cut: 2.0);
        var d = Drawing(f, plan);
        var cut = Lines(d, mezzanine, LineRole.Cut);
        Assert.NotEmpty(cut);
        Assert.All(cut, l => Assert.True(l.A.X >= -1e-9 && l.A.X <= 8 + 1e-9 && l.B.Y <= 4 + 1e-9));
        Assert.Contains(d.Cuts, c => c.Element == mezzanine);
        // The wall outside the region is still cut at the plan's height.
        Assert.NotEmpty(Lines(d, ground, LineRole.Cut));
    }

    [Fact]
    public void A_wall_across_the_outline_is_drawn_on_each_side_by_that_sides_range()
    {
        var f = F();
        // 1.8 m high, from x = -4 to x = 4: the plan (1.2 m) cuts it, the region (2.0 m, from x = 0) sees it from above.
        var low = Wall(f, -4, 3, 4, 3, height: 1.8);
        var plan = Plan(f);
        Region(f, plan, Rect(0, 0, 8, 4), cut: 2.0);
        var d = Drawing(f, plan);
        var cut = Lines(d, low, LineRole.Cut);
        Assert.NotEmpty(cut);
        Assert.All(cut, l => Assert.True(Math.Max(l.A.X, l.B.X) <= 1e-6, $"a cut line inside the region at x = {Math.Max(l.A.X, l.B.X)}"));
        var seen = Lines(d, low, LineRole.Projection);
        Assert.Contains(seen, l => Math.Max(l.A.X, l.B.X) > 3);
        Assert.All(seen, l => Assert.True(Math.Min(l.A.X, l.B.X) >= -1e-6));
        // Its cut area stops at the outline too; the outline draws no line of its own on the model.
        Assert.All(d.Cuts.Where(c => c.Element == low).SelectMany(c => c.Loops).SelectMany(l => l), p => Assert.True(p.X <= 1e-6));
        var rendered = Views.Render(f.Session.Reader, Views.Find(f.Model, plan)!, print: true);
        Assert.DoesNotContain(rendered.Pens, p => p.Layer == PlanRegions.Layer);
    }

    [Fact]
    public void A_part_of_the_storey_sunk_into_a_sloped_site_is_drawn_by_a_region_reaching_down()
    {
        var f = F();
        // A basement wall from -1.5 to -0.3 m under the storey's level: the plan's range (down to its floor) never sees it.
        var sunk = Wall(f, 1, 1, 5, 1, height: 1.2, baseOffset: -1.5);
        var plan = Plan(f);
        Assert.DoesNotContain(Drawing(f, plan).Lines, l => l.Element == sunk && l.Role == LineRole.Cut);
        var id = Region(f, plan, Rect(0, 0, 6, 3), cut: -0.6, new JsonObject
        {
            ["top"] = new JsonObject { ["level"] = "self", ["offset"] = 0 },
            ["bottom"] = new JsonObject { ["level"] = "self", ["offset"] = -2 },
            ["depth"] = new JsonObject { ["level"] = "self", ["offset"] = -2 },
        });
        Assert.NotEmpty(Lines(Drawing(f, plan), sunk, LineRole.Cut));
        var info = f.Session.Query("view.planRegion", new JsonObject { ["id"] = id })!;
        Assert.Equal(-0.6, (double)info["resolved"]!["cut"]!, 6);
        Assert.Empty(info["problems"]!.AsArray());
    }

    [Fact]
    public void A_regions_range_is_checked_in_revits_order_and_its_problems_reported()
    {
        var f = F();
        Wall(f, 0, 0, 4, 0, height: 3);
        var plan = Plan(f);
        var r = f.Run("view.addPlanRegion", new JsonObject
        {
            ["viewId"] = plan, ["outline"] = Rect(0, -1, 4, 1), ["cutHeight"] = 2.0,
            ["top"] = new JsonObject { ["level"] = "self", ["offset"] = 1.0 },
        })!;
        Assert.Contains(r["problems"]!.AsArray(), p => (string?)p == "topBelowCut");
        var fixedUp = f.Run("view.updatePlanRegion", new JsonObject { ["id"] = (string)r["id"]!, ["top"] = new JsonObject { ["level"] = "above", ["offset"] = 0 } })!;
        Assert.Empty(fixedUp["problems"]!.AsArray());
    }

    [Fact]
    public void Regions_may_not_overlap_but_may_touch()
    {
        var f = F();
        var plan = Plan(f);
        var first = Region(f, plan, Rect(0, 0, 8, 4), cut: 2.0);
        Assert.Throws<CommandException>(() => Region(f, plan, Rect(6, 2, 10, 6), cut: 2.5));
        // Touching along a side is no overlap.
        var beside = Region(f, plan, Rect(8, 0, 12, 4), cut: 2.5);
        // Moved over the first, refused; the region stays where it was.
        Assert.Throws<CommandException>(() => f.Run("view.updatePlanRegion", new JsonObject { ["id"] = beside, ["move"] = new JsonArray(-2, 0) }));
        Assert.Equal(8, ArcOutline.CornersOf(f.Model.Get(beside)!).Min(p => p.X), 6);
        // A circle inside the first, refused too.
        Assert.Throws<CommandException>(() => f.Run("view.addPlanRegion", new JsonObject { ["viewId"] = plan, ["circle"] = new JsonObject { ["centre"] = new JsonArray(4, 2), ["radius"] = 1 } }));
        Assert.Equal(2, PlanRegions.Of(f.Model, plan).Count);
        Assert.NotNull(f.Model.Get(first));
    }

    [Fact]
    public void A_plan_with_no_region_draws_byte_for_byte_as_before()
    {
        var f = F();
        Wall(f, 0, 0, 10, 0, height: 3); Wall(f, 10, 0, 10, 8, height: 3); Wall(f, 2, 2, 6, 2, height: 1.0, baseOffset: 1.5);
        var plan = Plan(f);
        var other = Plan(f);
        string Json() => Views.Drawing(f.Session.Reader, Views.Find(f.Model, plan)!).ToJsonString();
        var before = Json();
        // A region on another plan changes nothing of this one.
        Region(f, other, Rect(0, 0, 8, 4), cut: 2.0);
        Assert.Equal(before, Json());
        // A region drawn on this plan and deleted again: as before.
        var id = Region(f, plan, Rect(0, 0, 8, 4), cut: 2.0);
        Assert.NotEqual(before, Json());
        f.Run("element.delete", new JsonObject { ["ids"] = new JsonArray(id) });
        Assert.Equal(before, Json());
    }

    [Fact]
    public void Adding_a_region_is_one_step_and_its_outline_shows_on_the_screen_only_unless_the_plan_prints_it()
    {
        var f = F();
        Wall(f, 0, 0, 4, 0, height: 3);
        var plan = Plan(f);
        var id = Region(f, plan, Rect(-1, -1, 5, 1), cut: 2.0);
        var region = f.Model.Get(id)!;
        Assert.Equal((IfcClass.Annotation, PlanRegions.Predefined, plan), (region.Class, region.PredefinedType, region.Str("viewId")));
        Views.Rendered Draw(bool print) => Views.Render(f.Session.Reader, Views.Find(f.Model, plan)!, print: print);
        Assert.Contains(Draw(false).Marks, m => m.Owner == id && m.Lines.Count >= 4);
        Assert.Contains(Draw(false).Pens, p => p.Layer == PlanRegions.Layer);
        Assert.DoesNotContain(Draw(true).Pens, p => p.Layer == PlanRegions.Layer);
        f.Run("element.update", new JsonObject { ["id"] = plan, ["attrs"] = new JsonObject { [PlanRegions.PrintKey] = true } });
        Assert.Contains(Draw(true).Pens, p => p.Layer == PlanRegions.Layer);
        // Hidden with its annotation category.
        Assert.Equal(PlanRegions.Category, VisibilityGraphics.AnnotationOf(region));
        f.Session.Undo();
        f.Session.Undo();
        Assert.Null(f.Model.Get(id));
    }

    [Fact]
    public void A_region_is_drawn_on_plans_only()
    {
        var f = F();
        Wall(f, 0, 0, 4, 0, height: 3);
        var section = (string)f.Run("view.create", new JsonObject { ["kind"] = "section", ["start"] = new JsonArray(-1, 1), ["end"] = new JsonArray(5, 1) })!["id"]!;
        Assert.Throws<CommandException>(() => Region(f, section, Rect(0, 0, 2, 2), cut: 2.0));
        // A level's default plan takes one as any plan does.
        Region(f, "plan:" + f.Storey, Rect(0, -1, 2, 1), cut: 2.0);
        Assert.Single(PlanRegions.Of(f.Model, "plan:" + f.Storey));
    }

    // R2: the tools' engine side.

    static string Draw(Fixture f, string view, JsonObject shape) =>
        (string)f.Run("drafting.draw", new JsonObject { ["viewId"] = view, ["shapes"] = new JsonArray(shape) })!["ids"]![0]!;

    [Fact]
    public void A_region_from_a_drafted_shape_takes_its_outline_its_arcs_kept_and_the_shape_stays_or_goes()
    {
        var f = F();
        var plan = Plan(f);
        var rect = Draw(f, plan, new JsonObject { ["type"] = "polyline", ["pts"] = Rect(0, 0, 4, 3), ["closed"] = true });
        var id = (string)f.Run("drafting.planRegionFromShape", new JsonObject { ["viewId"] = plan, ["at"] = new JsonArray(1, 1), ["cutHeight"] = 2.0 })!["id"]!;
        Assert.Equal(12, ArcOutline.AreaOf(f.Model.Get(id)!), 6);
        Assert.Equal(2.0, f.Model.Get(id)!.Num("cutHeight"), 9);
        Assert.NotNull(f.Model.Get(rect));
        // A circle, removed in the same step: its region round, its area the circle's.
        var circle = Draw(f, plan, new JsonObject { ["type"] = "circle", ["c"] = new JsonArray(10, 10), ["r"] = 2 });
        var round = (string)f.Run("drafting.planRegionFromShape", new JsonObject { ["id"] = circle, ["remove"] = true })!["id"]!;
        Assert.Null(f.Model.Get(circle));
        Assert.Equal(Math.PI * 4, ArcOutline.AreaOf(f.Model.Get(round)!), 4);
        f.Session.Undo();
        Assert.NotNull(f.Model.Get(circle));
        Assert.Null(f.Model.Get(round));
        // A polyline with an arc side (a half circle bulging out of the bottom side of a 2 × 2 square).
        var arched = Draw(f, plan, new JsonObject
        {
            ["type"] = "polyline", ["pts"] = Rect(20, 0, 22, 2), ["closed"] = true, ["bulges"] = new JsonArray(1, 0, 0, 0),
        });
        var arc = (string)f.Run("drafting.planRegionFromShape", new JsonObject { ["id"] = arched })!["id"]!;
        Assert.Equal(4 + Math.PI / 2, ArcOutline.AreaOf(f.Model.Get(arc)!), 4);
        // Over another region: refused, the shape left.
        Assert.Throws<CommandException>(() => f.Run("drafting.planRegionFromShape", new JsonObject { ["id"] = rect, ["remove"] = true }));
        Assert.NotNull(f.Model.Get(rect));
    }

    [Fact]
    public void A_region_from_a_room_reaches_the_walls_outer_faces_by_default_or_their_centres_or_the_rooms_inside()
    {
        var f = F();
        // A 4 × 4 m room inside walls on axes at 0 and 4, joined at the corners.
        f.Wall(0, 0, 4, 0); f.Wall(4, 0, 4, 4); f.Wall(4, 4, 0, 4); f.Wall(0, 4, 0, 0);
        var t = f.Bounds(f.Model.OfClass(IfcClass.Wall).First().Id) is var b ? Math.Min(b.Max.X - b.Min.X, b.Max.Y - b.Min.Y) : 0;
        Assert.True(t > 0.05);
        f.Run("architecture.addRoom", new JsonObject { ["storeyId"] = f.Storey, ["x"] = 2, ["y"] = 2 });
        double AreaFor(string face)
        {
            var plan = Plan(f);
            var ids = f.Run("architecture.planRegionFromRooms", new JsonObject { ["viewId"] = plan, ["at"] = new JsonArray(new JsonArray(2, 2)), ["face"] = face, ["cutHeight"] = 2.0 })!["ids"]!.AsArray();
            return ArcOutline.AreaOf(f.Model.Get((string)ids.Single()!)!);
        }
        // The walls' outer faces: the box round all of them; their centres halfway between it and the room's inside.
        var boxes = f.Model.OfClass(IfcClass.Wall).Select(w => f.Bounds(w.Id)).ToList();
        var outer = (boxes.Max(x => x.Max.X) - boxes.Min(x => x.Min.X)) * (boxes.Max(x => x.Max.Y) - boxes.Min(x => x.Min.Y));
        var inside = AreaFor("inside");
        Assert.Equal(outer, AreaFor("outside"), 3);
        Assert.Equal((Math.Sqrt(inside) + Math.Sqrt(outer)) / 2, Math.Sqrt(AreaFor("centre")), 3);
        Assert.True(inside < outer - 4 * t);
        // The walls round it are cut at the region's height: its whole outline covers them.
        var plan2 = Plan(f);
        f.Run("architecture.planRegionFromRooms", new JsonObject { ["viewId"] = plan2, ["at"] = new JsonArray(new JsonArray(2, 2)) });
        var region = PlanRegions.Of(f.Model, plan2).Single();
        Assert.All(f.Model.OfClass(IfcClass.Wall), w => Assert.Contains(Drawing(f, plan2).Cuts, c => c.Element == w.Id));
        Assert.Equal(outer, ArcOutline.AreaOf(region), 3);
        Assert.Throws<CommandException>(() => f.Run("architecture.planRegionFromRooms", new JsonObject { ["viewId"] = plan2, ["at"] = new JsonArray(new JsonArray(20, 20)) }));
    }
}
