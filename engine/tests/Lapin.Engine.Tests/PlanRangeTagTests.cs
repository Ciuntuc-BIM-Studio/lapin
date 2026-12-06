using System.Text.Json.Nodes;
using Lapin.Architecture;
using Lapin.Drafting;
using Lapin.Drawing;
using Lapin.Drawing.Views;
using Lapin.Model;
using Lapin.Platform;

namespace Lapin.Engine.Tests;

/// <summary>
/// Forum topics 367 (post 3) and 364 (post 7), ravk (decisions 1186–1189):
/// <list type="bullet">
/// <item>a plan honours its view range as a section does: once its range reaches under its own level (Bottom or Depth on the level
/// below, or unlimited), the other storeys' elements lying in it are drawn, seen from above, whatever storey they stand on (1186);</item>
/// <item>a spot level on a plan reads what the plan shows at its point: an element its cut runs through (a box, a stair's landing)
/// writes its top, a roof seen from another level its height there (1187); a slope tag on a plan reads the slope of the element
/// under it, its arrow downhill, never ∞ (1187);</item>
/// <item>a roof plan's slope arrows are a setting of the view (its style, <c>slopeArrows</c>) (1188);</item>
/// <item>Tag by Category (<c>view.tagByCategory</c>) tags every element of a category the plan shows in one step: slopes (one tag
/// per roof plane, the generated arrows then off), levels (each roof's top, each floor), doors, windows (1189).</item>
/// </list>
/// </summary>
public sealed class PlanRangeTagTests
{
    sealed class Q(Fixture f) : IQueryContext
    {
        public IModelView Model => f.Model;
        public IServices Services => f.Session.Catalog;
        public ElementGeometry? Geometry(string entityId) => f.Session.Geometry(entityId);
    }

    static Fixture F() => new(new ArchitectureModule(), new DraftingModule());
    static JsonArray P(double x, double y) => new(x, y);

    static ViewDrawing Generate(Fixture f, string view)
    {
        var (d, _, problem) = Views.Generate(new Q(f), Views.Find(f.Model, view)!);
        Assert.True(d != null, problem);
        return d!;
    }

    static List<string> Texts(Fixture f, string view) => ((JsonObject)f.Session.Query("view.drawing", new JsonObject { ["id"] = view })!)["pens"]!.AsArray()
        .OfType<JsonObject>().Where(p => p["texts"] != null).SelectMany(p => p["texts"]!.AsArray()).Select(t => (string)t!["text"]!).ToList();

    static string Upper(Fixture f, double elevation) =>
        (string)f.Run("storey.create", new JsonObject { ["name"] = "Upper", ["elevation"] = elevation, ["height"] = 3.0 })!["id"]!;

    static string Plan(Fixture f, string storey, double scale = 100) =>
        (string)f.Run("view.create", new JsonObject { ["kind"] = "plan", ["storeyId"] = storey, ["scale"] = scale })!["id"]!;

    static void Range(Fixture f, string plan, string bottom, string? depth = null) =>
        f.Run("view.setRange", new JsonObject { ["id"] = plan, ["bottom"] = new JsonObject { ["level"] = bottom, ["offset"] = 0 }, ["depth"] = new JsonObject { ["level"] = depth ?? bottom, ["offset"] = 0 } });

    static JsonObject Info(Fixture f, string id) => (JsonObject)f.Session.Query("drafting.dimension", new JsonObject { ["id"] = id })!;

    static string Dim(Fixture f, string view, string kind, Vec a, Vec? b = null)
    {
        var args = new JsonObject { ["viewId"] = view, ["dimKind"] = kind, ["a"] = P(a.X, a.Y), ["at"] = P(a.X + 1, a.Y) };
        if (b is { } bb) args["b"] = P(bb.X, bb.Y);
        return (string)f.Run("drafting.addDimension", args)!["id"]!;
    }

    readonly record struct Vec(double X, double Y);

    // ---- 1186: the view range -------------------------------------------------------------------------------------------

    [Fact]
    public void A_plan_whose_range_reaches_down_draws_the_storey_below_s_elements_as_a_section_would()
    {
        var f = F();
        // A low wall (a parapet, a box) on the ground floor, wholly under the upper level.
        var low = f.Wall(0, 0, 4, 0, height: 1.0);
        var plan = Plan(f, Upper(f, 3.0));
        // Its range down to its own floor (the default): not drawn, as before.
        Assert.DoesNotContain(Generate(f, plan).Lines, l => l.Element == low);
        // Down to the level below: drawn, seen from above (never cut, never overhead).
        Range(f, plan, "below");
        var lines = Generate(f, plan).Lines.Where(l => l.Element == low).ToList();
        Assert.NotEmpty(lines);
        Assert.All(lines, l => Assert.True(l.Role is LineRole.Projection or LineRole.Beyond, l.Role.ToString()));
        // Unlimited: drawn too, in the primary range (seen, not beyond: a Bottom with no limit stopped on its own level before).
        Range(f, plan, "unlimited");
        Assert.Contains(Generate(f, plan).Lines, l => l.Element == low && l.Role == LineRole.Projection);
        Assert.DoesNotContain(Generate(f, plan).Lines, l => l.Element == low && l.Role == LineRole.Beyond);
        Assert.Empty(ViewRanges.Problems(Views.Range(f.Model, Views.Find(f.Model, plan)!)));
    }

    [Fact]
    public void A_plan_with_its_default_range_keeps_the_storey_below_out()
    {
        var f = F();
        // A ground floor wall up to the upper level: touching its floor, never in its range.
        var wall = f.Wall(0, 0, 4, 0, height: 3.0);
        var upper = Upper(f, 3.0);
        Assert.DoesNotContain(Generate(f, "plan:" + upper).Lines, l => l.Element == wall);
        var plan = Plan(f, upper);
        Assert.DoesNotContain(Generate(f, plan).Lines, l => l.Element == wall);
    }

    // ---- 1187: spot levels and slope tags read what the plan shows ------------------------------------------------------

    [Fact]
    public void A_spot_level_on_an_element_the_cut_runs_through_writes_its_top()
    {
        var f = F();
        f.Run("architecture.addSlab", new JsonObject { ["storeyId"] = f.Storey, ["points"] = new JsonArray(P(-1, -1), P(6, -1), P(6, 3), P(-1, 3)) });
        // A box 1.48 m high (ravk's), the plan cut at 1.20 m through it.
        var box = f.Wall(0, 0, 2, 0, height: 1.48);
        var spot = Dim(f, "plan:" + f.Storey, "level", new Vec(1, 0));
        Assert.Equal(box, f.Model.Get(spot)!.Str(DimensionKinds.HostKey));
        Assert.Equal(1.48, (double)Info(f, spot)["value"]!, 6);
        Assert.Contains("+1.48", Texts(f, "plan:" + f.Storey));
        // Beside it, the floor's top as before.
        Assert.Equal(0, (double)Info(f, Dim(f, "plan:" + f.Storey, "level", new Vec(4, 1)))["value"]!, 6);
    }

    [Fact]
    public void A_spot_level_on_a_stair_s_landing_over_the_cut_writes_the_landing()
    {
        var f = F();
        // A straight stair up 3 m: its flight passes the cut, its top over it.
        var stair = (string)f.Run("architecture.addStair", new JsonObject { ["storeyId"] = f.Storey, ["x"] = 0, ["y"] = 0, ["x2"] = 1, ["y2"] = 0, ["width"] = 1.2 })!["id"]!;
        var (lo, hi) = f.Bounds(stair);
        var top = hi.Z;
        // A point near the top of the run, over the cut.
        var at = new Vec(hi.X - 0.3, (lo.Y + hi.Y) / 2);
        var spot = Dim(f, "plan:" + f.Storey, "level", at);
        Assert.Equal(stair, f.Model.Get(spot)!.Str(DimensionKinds.HostKey));
        var v = (double)Info(f, spot)["value"]!;
        Assert.True(v > 1.2 && v <= top + 1e-6, $"{v}");
    }

    static (Fixture F, string Roof, string Plan, double Top) RoofPlan()
    {
        var f = F();
        var roof = (string)f.Run("architecture.addRoof", new JsonObject { ["storeyId"] = f.Storey, ["x1"] = 0, ["y1"] = 0, ["x2"] = 10, ["y2"] = 6 })!["id"]!;
        var top = f.Session.Geometry(roof)!.Parts.Where(p => !PlanRoofs.Framing(p.Key)).SelectMany(p => p.Solid.Vertices).Max(v => v.Z);
        var plan = Plan(f, Upper(f, Math.Round(top + 0.5, 3)));
        Range(f, plan, "below");
        return (f, roof, plan, top);
    }

    static double PitchDeg(Fixture f, string roof) => Lapin.Architecture.Roofs.Roof.Resolve(f.Model.Get(roof)!, f.Model)!.Rules[0].Pitch;

    [Fact]
    public void A_spot_level_on_a_roof_seen_from_a_level_above_writes_the_roof_s_height_there()
    {
        var (f, roof, plan, top) = RoofPlan();
        var spot = Dim(f, plan, "level", new Vec(5, 1));
        Assert.Equal(roof, f.Model.Get(spot)!.Str(DimensionKinds.HostKey));
        var v = (double)Info(f, spot)["value"]!;
        Assert.True(v > 0.5 && v < top, $"{v}");
        // Higher on the ridge than at the eaves.
        var ridge = (double)Info(f, Dim(f, plan, "level", new Vec(5, 3)))["value"]!;
        Assert.True(ridge > v + 0.5, $"{ridge} {v}");
        Assert.Equal(top, ridge, 2);
    }

    [Fact]
    public void A_slope_tag_on_a_plan_reads_the_roof_plane_under_it_and_points_downhill()
    {
        var (f, roof, plan, _) = RoofPlan();
        // Drawn north to south, as ravk's (∞ before: a plan line's own rise over run).
        var slope = Dim(f, plan, "slope", new Vec(5, 1), new Vec(5, 2));
        Assert.Equal(roof, f.Model.Get(slope)!.Str(DimensionKinds.HostKey));
        var v = (double)Info(f, slope)["value"]!;
        Assert.Equal(Math.Tan(PitchDeg(f, roof) * Math.PI / 180), v, 2);
        var texts = Texts(f, plan);
        Assert.DoesNotContain("∞", texts);
        Assert.Contains(DimensionKinds.FormatSlope(v, "auto"), texts);
        // One drawn before slope tags held on anything (no host at all, ravk's file): it reads the element under its point now.
        var old = Dim(f, plan, "slope", new Vec(5, 1.5), new Vec(5, 2.5));
        var attrs = f.Model.Get(old)!.CloneAttrs();
        attrs.Remove(DimensionKinds.HostKey);
        f.Session.Load([.. f.Model.Entities.Select(e => e.Id == old ? e.With(attrs: attrs) : e)], [.. f.Model.Relations], null);
        Assert.Null(f.Model.Get(old)!.Str(DimensionKinds.HostKey));
        Assert.Equal(v, (double)Info(f, old)["value"]!, 2);
        Assert.False((bool)Info(f, old)["orphan"]!);
        // Off every element it measures its own line, as before.
        var off = Dim(f, plan, "slope", new Vec(30, 30), new Vec(32, 31));
        Assert.Null(f.Model.Get(off)!.Str(DimensionKinds.HostKey));
        Assert.Equal(0.5, (double)Info(f, off)["value"]!, 6);
    }

    // ---- 1188: the roof's generated arrows, a setting of the view -------------------------------------------------------

    [Fact]
    public void A_roof_plan_s_slope_arrows_are_turned_off_by_its_view_setting()
    {
        var (f, roof, plan, _) = RoofPlan();
        var pitch = Lapin.Architecture.Roofs.RoofPlanMarks.PitchText(PitchDeg(f, roof));
        Assert.Equal(4, Texts(f, plan).Count(t => t == pitch));
        f.Run("view.setStyle", new JsonObject { ["id"] = plan, ["slopeArrows"] = false });
        Assert.DoesNotContain(pitch, Texts(f, plan));
        f.Run("view.setStyle", new JsonObject { ["id"] = plan, ["slopeArrows"] = null });
        Assert.Equal(4, Texts(f, plan).Count(t => t == pitch));
    }

    // ---- 1189: Tag by Category ------------------------------------------------------------------------------------------

    static List<Entity> Dims(Fixture f, string view, string kind) =>
        f.Model.OfClass(IfcClass.Annotation).Where(x => x.Str("viewId") == view && x.Str("dimKind") == kind).ToList();

    [Fact]
    public void Tag_by_category_puts_a_slope_tag_on_each_roof_plane_in_place_of_the_arrows_in_one_step()
    {
        var (f, roof, plan, _) = RoofPlan();
        var pitch = Lapin.Architecture.Roofs.RoofPlanMarks.PitchText(PitchDeg(f, roof));
        var r = (JsonObject)f.Run("view.tagByCategory", new JsonObject { ["viewId"] = plan, ["categories"] = new JsonArray("slopes") })!;
        Assert.Equal(4, (int)r["tagged"]!);
        var tags = Dims(f, plan, "slope");
        Assert.Equal(4, tags.Count);
        Assert.All(tags, t => Assert.Equal(roof, t.Str(DimensionKinds.HostKey)));
        var texts = Texts(f, plan);
        // The tags write the pitch; the generated arrows are off.
        Assert.DoesNotContain(pitch, texts);
        Assert.Equal(4, texts.Count(t => t == DimensionKinds.FormatSlope(Math.Tan(PitchDeg(f, roof) * Math.PI / 180), "auto")));
        // Again: nothing new.
        Assert.Equal(0, (int)((JsonObject)f.Run("view.tagByCategory", new JsonObject { ["viewId"] = plan, ["categories"] = new JsonArray("slopes") })!)["tagged"]!);
        // A tag moved, or deleted, stays so.
        f.Run("element.delete", new JsonObject { ["ids"] = new JsonArray(tags[0].Id) });
        Assert.Equal(3, Dims(f, plan, "slope").Count);
        Assert.DoesNotContain(pitch, Texts(f, plan));
        // One undo step each: the delete, then the tagging (the arrows back).
        f.Session.Undo();
        f.Session.Undo();
        Assert.Empty(Dims(f, plan, "slope"));
        Assert.Equal(4, Texts(f, plan).Count(t => t == pitch));
    }

    [Fact]
    public void Tag_by_category_puts_a_level_on_each_roof_s_top_and_each_floor()
    {
        var (f, roof, plan, top) = RoofPlan();
        f.Run("view.tagByCategory", new JsonObject { ["viewId"] = plan, ["categories"] = new JsonArray("levels") });
        var levels = Dims(f, plan, "level");
        var onRoof = Assert.Single(levels);
        Assert.Equal(roof, onRoof.Str(DimensionKinds.HostKey));
        Assert.Equal(top, (double)Info(f, onRoof.Id)["value"]!, 2);

        var g = F();
        var floor = (string)g.Run("architecture.addSlab", new JsonObject { ["storeyId"] = g.Storey, ["points"] = new JsonArray(P(0, 0), P(4, 0), P(4, 5), P(0, 5)), ["offset"] = -0.1 })!["id"]!;
        g.Run("view.tagByCategory", new JsonObject { ["viewId"] = "plan:" + g.Storey, ["categories"] = new JsonArray("levels") });
        var spot = Assert.Single(Dims(g, "plan:" + g.Storey, "level"));
        Assert.Equal(floor, spot.Str(DimensionKinds.HostKey));
        Assert.Equal(-0.1, (double)Info(g, spot.Id)["value"]!, 6);
    }

    /// <summary>The guide's roof plan (scene drafting-tag-by-category): slopes and levels ticked together, the range's bottom only given.</summary>
    [Fact]
    public void Tag_by_category_with_slopes_and_levels_together_tags_the_roof_planes_and_the_ridge()
    {
        var f = F();
        Upper(f, 3);
        var outline = new JsonArray(P(0, 0), P(12, 0), P(12, 8), P(0, 8));
        for (var i = 0; i < 4; i++)
        {
            var (a, b) = (outline[i]!.AsArray(), outline[(i + 1) % 4]!.AsArray());
            f.Run("architecture.addWall", new JsonObject { ["storeyId"] = f.Storey, ["x1"] = (double)a[0]!, ["y1"] = (double)a[1]!, ["x2"] = (double)b[0]!, ["y2"] = (double)b[1]! });
        }
        f.Run("architecture.addSlab", new JsonObject { ["storeyId"] = f.Storey, ["points"] = outline.DeepClone() });
        var roof = (string)f.Run("architecture.addRoof", new JsonObject { ["storeyId"] = f.Storey, ["points"] = outline.DeepClone() })!["id"]!;
        f.Run("architecture.roofStyle", new JsonObject { ["id"] = roof, ["style"] = "ro_saxon" });
        var top = f.Session.Geometry(roof)!.Parts.Where(p => !PlanRoofs.Framing(p.Key)).SelectMany(p => p.Solid.Vertices).Max(v => v.Z);
        var plan = Plan(f, Upper(f, 9));
        f.Run("view.setRange", new JsonObject { ["id"] = plan, ["bottom"] = new JsonObject { ["level"] = "below", ["offset"] = 0 } });
        var r = (JsonObject)f.Run("view.tagByCategory", new JsonObject { ["viewId"] = plan, ["categories"] = new JsonArray("slopes", "levels") })!;
        Assert.True((int)r["byCategory"]!["slopes"]! >= 2, r.ToJsonString());
        var onRoof = Assert.Single(Dims(f, plan, "level"));
        Assert.Equal(roof, onRoof.Str(DimensionKinds.HostKey));
        Assert.Equal(top, (double)Info(f, onRoof.Id)["value"]!, 2);
        Assert.Contains(Texts(f, plan), t => t.StartsWith('+'));
    }

    [Fact]
    public void Tag_by_category_tags_doors_and_windows_apart()
    {
        var f = F();
        var wall = f.Wall(0, 0, 8, 0);
        f.Run("architecture.addDoor", new JsonObject { ["wallId"] = wall, ["x"] = 2, ["y"] = 0 });
        f.Run("architecture.addWindow", new JsonObject { ["wallId"] = wall, ["x"] = 5.5, ["y"] = 0 });
        var r = (JsonObject)f.Run("view.tagByCategory", new JsonObject { ["viewId"] = "plan:" + f.Storey, ["categories"] = new JsonArray("doors") })!;
        Assert.Equal(1, (int)r["tagged"]!);
        r = (JsonObject)f.Run("view.tagByCategory", new JsonObject { ["viewId"] = "plan:" + f.Storey, ["categories"] = new JsonArray("doors", "windows") })!;
        Assert.Equal(1, (int)r["tagged"]!);
        // What it can tag in this product, for the dialog.
        var cats = ((JsonArray)f.Session.Query("view.tagCategories", new JsonObject { ["viewId"] = "plan:" + f.Storey })!).Select(c => (string)c!["id"]!).ToList();
        Assert.Contains("slopes", cats);
        Assert.Contains("levels", cats);
        Assert.Contains("doors", cats);
        Assert.Contains("windows", cats);
    }
}
