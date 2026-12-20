using System.Text;
using System.Text.Json.Nodes;
using Lapin.Architecture;
using Lapin.Drafting;
using Lapin.Drawing;
using Lapin.Drawing.Views;
using Lapin.Furniture;
using Lapin.Geometry;
using Lapin.Model;
using Lapin.Platform;

namespace Lapin.Engine.Tests;

/// <summary>
/// Plan regions, R3 and R4 (docs/plan-plan-regions.md; decisions 4123–4127). R3: the annotations and the editing read the merged
/// drawing: a dimension placed on a wall cut only in the region holds on it and follows it, a tag of a window seen only there
/// points at it, the region's elements are picked and snapped to (their marks), a spot level and a stair's break line read the
/// region's own cut. The floor hatches, the sun's shadows and the furniture masks come from each side's own range. R4: sheets,
/// PDF and DXF print what the view shows; the outline's print tick is the view style's too (a view template's); a view
/// duplicated with detailing keeps its regions.
/// </summary>
public class PlanRegionOutputTests
{
    static Fixture F() => new(new ArchitectureModule(), new DraftingModule());

    static string Wall(Fixture f, double x1, double y1, double x2, double y2, double height, double baseOffset = 0) =>
        (string)f.Run("architecture.addWall", new JsonObject
        {
            ["storeyId"] = f.Storey, ["x1"] = x1, ["y1"] = y1, ["x2"] = x2, ["y2"] = y2, ["height"] = height, ["baseOffset"] = baseOffset, ["join"] = false,
        })!["id"]!;

    static string Plan(Fixture f) => (string)f.Run("view.create", new JsonObject { ["kind"] = "plan", ["storeyId"] = f.Storey, ["scale"] = 50 })!["id"]!;

    static JsonArray Rect(double x0, double y0, double x1, double y1) =>
        new(new JsonArray(x0, y0), new JsonArray(x1, y0), new JsonArray(x1, y1), new JsonArray(x0, y1));

    static JsonObject Edge(double offset) => new() { ["level"] = "self", ["offset"] = offset };

    static string Region(Fixture f, string plan, JsonArray outline, double cut, JsonObject? more = null)
    {
        var a = new JsonObject { ["viewId"] = plan, ["outline"] = outline, ["cutHeight"] = cut };
        foreach (var (k, v) in more ?? []) a[k] = v?.DeepClone();
        return (string)f.Run("view.addPlanRegion", a)!["id"]!;
    }

    static ViewDrawing Drawing(Fixture f, string plan) => Views.Generate(f.Session.Reader, Views.Find(f.Model, plan)!).Drawing!;
    static Views.Rendered Render(Fixture f, string plan, bool print = false) => Views.Render(f.Session.Reader, Views.Find(f.Model, plan)!, print: print);
    static JsonObject Info(Fixture f, string dim) => (JsonObject)f.Session.Query("drafting.dimension", new JsonObject { ["id"] = dim })!;
    static Vec2 P(JsonNode? n) => Args.PointOf(n);
    static void Near(Vec2 want, Vec2 got, double tol = 1e-6) => Assert.True((want - got).Length < tol, $"want {want}, got {got}");
    static Vec2 Mid((Vec2 A, Vec2 B) s) => (s.A + s.B) * 0.5;

    // ---- R3: annotations and editing on the merged drawing ---------------------------------------------------------------

    [Fact]
    public void A_dimension_on_a_wall_cut_only_in_the_region_holds_on_its_faces_and_follows_it()
    {
        var f = F();
        // The mezzanine's wall, 1.5 to 2.5 m, over the plan's cut (1.2 m); the region cuts it at 2.0 m.
        var mezzanine = Wall(f, 2, 2, 6, 2, height: 1.0, baseOffset: 1.5);
        var plan = Plan(f);
        Region(f, plan, Rect(0, 0, 8, 4), cut: 2.0);
        var cut = Drawing(f, plan).Lines.Where(l => l.Element == mezzanine && l.Role == LineRole.Cut).ToList();
        var (south, north) = (cut.Min(l => Math.Min(l.A.Y, l.B.Y)), cut.Max(l => Math.Max(l.A.Y, l.B.Y)));
        Assert.True(north - south > 0.05);
        // Across its thickness at x = 4: both ends held on its faces.
        var dim = (string)f.Run("drafting.addDimension", new JsonObject
        {
            ["viewId"] = plan, ["pts"] = new JsonArray(new JsonArray(4, south), new JsonArray(4, north)), ["at"] = new JsonArray(3, 3),
        })!["id"]!;
        var holds = Info(f, dim)["holds"]!.AsArray();
        Assert.All(holds, h => Assert.NotNull((string?)h));
        Assert.False((bool)Info(f, dim)["orphan"]!);
        Assert.Equal(north - south, (double)Info(f, dim)["value"]!, 6);
        // The wall moved 0.5 m north, inside the region: the dimension goes with it.
        f.Run("element.transform", new JsonObject { ["ids"] = new JsonArray(mezzanine), ["op"] = "move", ["by"] = new JsonArray(0, 0.5) });
        var pts = Info(f, dim)["points"]!.AsArray();
        Near(new Vec2(4, south + 0.5), P(pts[0]));
        Near(new Vec2(4, north + 0.5), P(pts[1]));
    }

    [Fact]
    public void A_tag_of_a_window_seen_only_in_the_region_points_at_what_the_region_draws_of_it()
    {
        var f = F();
        // A window in a wall of the storey below; the upper plan's range stops at its own level, a region's reaches down to it.
        var lower = f.Storey;
        var wall = f.Wall(0, 2, 8, 2, height: 2.0);
        var window = (string)f.Run("architecture.addWindow", new JsonObject { ["wallId"] = wall, ["along"] = 4, ["width"] = 1.2, ["height"] = 1.0, ["sill"] = 0.3 })!["id"]!;
        var upper = (string)f.Run("storey.create", new JsonObject { ["name"] = "Upper", ["elevation"] = 3.0, ["height"] = 3.0 })!["id"]!;
        var plan = (string)f.Run("view.create", new JsonObject { ["kind"] = "plan", ["storeyId"] = upper, ["scale"] = 50 })!["id"]!;
        Assert.DoesNotContain(Drawing(f, plan).Lines, l => l.Element == window);
        Region(f, plan, Rect(-1, 0, 9, 4), cut: 1.2, new JsonObject
        {
            ["bottom"] = new JsonObject { ["level"] = "below", ["offset"] = 0 }, ["depth"] = new JsonObject { ["level"] = "below", ["offset"] = 0 },
        });
        var drawn = Drawing(f, plan).Lines.Where(l => l.Element == window).SelectMany(l => new[] { l.A, l.B }).ToList();
        Assert.NotEmpty(drawn);
        Assert.NotEqual(lower, upper);
        var anchor = new Vec2((drawn.Min(p => p.X) + drawn.Max(p => p.X)) / 2, (drawn.Min(p => p.Y) + drawn.Max(p => p.Y)) / 2);
        var tag = (string)f.Run("drafting.addTag", new JsonObject { ["viewId"] = plan, ["element"] = window, ["at"] = new JsonArray(4, 3.5) })!["id"]!;
        var mark = Render(f, plan).Marks.Single(m => m.Owner == tag);
        // It is drawn at what the region draws of the window: a line of it runs through the window's middle.
        Assert.Contains(mark.Lines, l => Polyline2.SegmentDistance(anchor, l.A, l.B) < 0.02);
    }

    [Fact]
    public void What_a_region_draws_is_picked_and_snapped_to_and_the_rest_of_the_plan_as_before()
    {
        var f = F();
        var mezzanine = Wall(f, 2, 2, 6, 2, height: 1.0, baseOffset: 1.5);
        var ground = Wall(f, 12, 0, 12, 4, height: 3);
        var plan = Plan(f);
        // Without the region, the plan sees the mezzanine's wall only overhead: no cut a click inside takes, no cut lines to snap to.
        Assert.DoesNotContain(Render(f, plan).Marks, m => m.Owner == mezzanine && m.Data?["loops"] != null);
        Region(f, plan, Rect(0, 0, 8, 4), cut: 2.0);
        var marks = Render(f, plan).Marks;
        var pick = Assert.Single(marks, m => m.Owner == mezzanine && m.Pick);
        Assert.NotNull(pick.Data?["loops"]);
        Assert.All(pick.Lines, l => Assert.True(Math.Max(l.A.X, l.B.X) <= 8 + 1e-6));
        Assert.Contains(marks, m => m.Owner == ground);
        // The drawing the interface reads names it among what the view shows.
        var json = Views.Drawing(f.Session.Reader, Views.Find(f.Model, plan)!);
        Assert.Contains(json["marks"]!.AsArray(), m => (string?)m!["id"] == mezzanine);
    }

    [Fact]
    public void A_spot_level_inside_a_region_reads_what_the_region_sees_at_its_cut()
    {
        var f = F();
        f.Run("architecture.addSlab", new JsonObject { ["storeyId"] = f.Storey, ["points"] = new JsonArray(new JsonArray(-1, -1), new JsonArray(10, -1), new JsonArray(10, 4), new JsonArray(-1, 4)) });
        // A box from 1.5 to 1.8 m: over the plan's cut, under the region's.
        var box = Wall(f, 0, 0, 2, 0, height: 0.3, baseOffset: 1.5);
        var plan = Plan(f);
        string Spot() => (string)f.Run("drafting.addDimension", new JsonObject { ["viewId"] = plan, ["dimKind"] = "level", ["a"] = new JsonArray(1, 0), ["at"] = new JsonArray(2, 0) })!["id"]!;
        var before = Spot();
        Assert.NotEqual(box, f.Model.Get(before)!.Str(DimensionKinds.HostKey));
        Region(f, plan, Rect(-0.5, -0.5, 3, 1), cut: 2.0);
        var inside = Spot();
        Assert.Equal(box, f.Model.Get(inside)!.Str(DimensionKinds.HostKey));
        Assert.Equal(1.8, (double)Info(f, inside)["value"]!, 6);
        // Outside the region, the plan's cut as before: the floor.
        var outside = (string)f.Run("drafting.addDimension", new JsonObject { ["viewId"] = plan, ["dimKind"] = "level", ["a"] = new JsonArray(6, 2), ["at"] = new JsonArray(7, 2) })!["id"]!;
        Assert.Equal(0, (double)Info(f, outside)["value"]!, 6);
    }

    [Fact]
    public void A_stair_inside_a_region_is_broken_at_the_regions_cut_as_a_plan_cut_there_breaks_it()
    {
        var f = F();
        var stair = (string)f.Run("architecture.addStair", new JsonObject { ["storeyId"] = f.Storey, ["x"] = 0, ["y"] = 0, ["x2"] = 1, ["y2"] = 0, ["width"] = 1.2 })!["id"]!;
        string Lines(string view) => string.Join(";", Render(f, view).Marks.Where(m => m.Owner == stair).SelectMany(m => m.Lines)
            .Select(l => $"{l.A.X:F4},{l.A.Y:F4},{l.B.X:F4},{l.B.Y:F4}").Order());
        var plan = Plan(f);
        var low = Lines(plan);
        // A plan of its own cut at 2.2 m.
        var high = Plan(f);
        f.Run("element.update", new JsonObject { ["id"] = high, ["attrs"] = new JsonObject { ["cutHeight"] = 2.2 } });
        Assert.NotEqual(low, Lines(high));
        Region(f, plan, Rect(-1, -2, 8, 2), cut: 2.2);
        Assert.Equal(Lines(high), Lines(plan));
    }

    // ---- Each side's own floor hatches, shadows and masks ----------------------------------------------------------------

    /// <summary>A floor of parquet over concrete, its top layer's surface pattern diagonal lines, on the storey's level.</summary>
    static string Floor(Fixture f, double x0, double y0, double x1, double y1, double offset = 0)
    {
        var type = f.Model.OfClass(IfcClass.SlabType).FirstOrDefault(t => t.Name == "Parquet on concrete")?.Id ?? (string)f.Run("architecture.createSlabType", new JsonObject
        {
            ["name"] = "Parquet on concrete",
            ["layers"] = new JsonArray(
                new JsonObject { ["material"] = "Parquet", ["thickness"] = 0.02, ["core"] = false },
                new JsonObject { ["material"] = "Concrete", ["thickness"] = 0.18, ["core"] = true }),
        })!["id"]!;
        var slab = (string)f.Run("architecture.addSlab", new JsonObject { ["storeyId"] = f.Storey, ["typeId"] = type, ["offset"] = offset, ["points"] = Rect(x0, y0, x1, y1) })!["id"]!;
        foreach (var (name, hatch) in new[] { ("Parquet", (JsonNode?)"LINES45"), ("Concrete", null) })
            f.Run("material.update", new JsonObject { ["id"] = f.Model.OfClass(IfcClass.Material).First(m => m.Name == name).Id, ["elevation"] = new JsonObject { ["hatch"] = hatch?.DeepClone() } });
        return slab;
    }

    static List<(Vec2 A, Vec2 B)> FloorHatch(Views.Rendered r) => [.. r.Pens.Where(p => p.Layer == SurfaceHatches.FloorLayer).SelectMany(p => p.Segments)];

    [Fact]
    public void A_regions_floor_hatches_are_its_own_and_the_plans_are_cut_away_inside_it()
    {
        var f = new Fixture(new ArchitectureModule(), new DraftingModule());
        // A ground floor (0 to 6) and a mezzanine floor at 1.5 m (10 to 14), over the plan's cut.
        Floor(f, 0, 0, 6, 4);
        Floor(f, 10, 0, 14, 4, offset: 1.5);
        var plan = Plan(f);
        var before = FloorHatch(Render(f, plan));
        Assert.Contains(before, s => Mid(s).X < 6);
        Assert.DoesNotContain(before, s => Mid(s).X > 9);
        // A region round the mezzanine, cut at 2.0 m: its floor hatched there, by the region's range.
        Region(f, plan, Rect(9, -1, 15, 5), cut: 2.0);
        var hatch = FloorHatch(Render(f, plan));
        Assert.Contains(hatch, s => Mid(s).X > 10 && Mid(s).X < 14);
        Assert.All(hatch.Where(s => Mid(s).X > 7), s => Assert.True(Mid(s).X >= 9 - 1e-6 && Mid(s).X <= 15 + 1e-6));
        // A region over half the ground floor whose range stops above it (bottom and depth at 0.5 m): no hatch of it there.
        Region(f, plan, Rect(-1, -1, 3, 5), cut: 1.2, new JsonObject { ["bottom"] = Edge(0.5), ["depth"] = Edge(0.5) });
        hatch = FloorHatch(Render(f, plan));
        Assert.DoesNotContain(hatch, s => Mid(s).X < 3 - 1e-6);
        Assert.Contains(hatch, s => Mid(s).X > 3 && Mid(s).X < 6);
    }

    [Fact]
    public void A_regions_shadows_are_cast_by_its_own_range_and_the_plans_are_cut_away_inside_it()
    {
        var f = new Fixture(new ArchitectureModule(), new DraftingModule());
        f.Run("architecture.addSlab", new JsonObject { ["storeyId"] = f.Storey, ["points"] = Rect(0, 0, 10, 10) });
        f.Wall(2, 2, 8, 2);
        f.Wall(2, 8, 8, 8);
        var plan = (string)f.Run("view.setShadows", new JsonObject { ["id"] = "plan:" + f.Storey, ["mode"] = "view" })!["id"]!;
        Pen? Shadow() => Render(f, plan).Pens.FirstOrDefault(p => p.Layer == ViewShadows.Layer);
        // Both walls' shadows, south of each.
        Assert.Contains(Shadow()!.Loops.SelectMany(l => l), p => p.Y > 6);
        // A region over the north half whose range stops above the floor: nothing there to cast on.
        Region(f, plan, Rect(-1, 6, 11, 11), cut: 1.2, new JsonObject { ["bottom"] = Edge(0.5), ["depth"] = Edge(0.5) });
        var cut = Shadow()!.Loops.SelectMany(l => l).ToList();
        Assert.All(cut, p => Assert.True(p.Y <= 6 + 1e-6, $"a shadow at y = {p.Y}"));
        // The north wall's shadow still falls south of the outline, on the plan's side, cut at it.
        Assert.Contains(cut, p => Math.Abs(p.Y - 6) < 1e-6);
        Assert.Contains(cut, p => p.Y > 4 && p.Y < 5);
        // The region's range down to the floor again: its own shadows, inside it.
        f.Run("view.updatePlanRegion", new JsonObject { ["id"] = PlanRegions.Of(f.Model, plan).Single().Id, ["reset"] = true });
        Assert.Contains(Shadow()!.Loops.SelectMany(l => l), p => p.Y > 6 + 0.1);
    }

    [Fact]
    public void Furniture_masks_inside_a_region_are_the_regions_own_and_still_cut_the_finish_hatch()
    {
        var f = new Fixture(new ArchitectureModule(), new FurnitureModule(), new DraftingModule());
        foreach (var ((x1, y1), (x2, y2)) in new[] { ((0.0, 0.0), (5.0, 0.0)), ((5.0, 0.0), (5.0, 4.0)), ((5.0, 4.0), (0.0, 4.0)), ((0.0, 4.0), (0.0, 0.0)) })
            f.Wall(x1, y1, x2, y2);
        var room = (string)f.Run("architecture.addRoom", new JsonObject { ["storeyId"] = f.Storey, ["x"] = 2.5, ["y"] = 2 })!["id"]!;
        var living = (string)f.Run("architecture.roomFinishTypeFromLibrary", new JsonObject { ["name"] = "Living room" })!["id"]!;
        f.Run("architecture.applyRoomFinish", new JsonObject { ["roomId"] = room, ["typeId"] = living });
        var bed = (string)f.Run("furniture.place", new JsonObject { ["storeyId"] = f.Storey, ["kind"] = "bed", ["x"] = 2.5, ["y"] = 2, ["against"] = false })!["id"]!;
        var mask = f.Session.Geometry(bed)!.Plan!.Single(p => p.Kind == PlanMasks.Kind).Points.ToArray();
        var plan = Plan(f);
        // The region's outline across the bed: half of it masked by the plan's range, half by the region's.
        var (min, max) = PlanRegions.Box(mask);
        Region(f, plan, Rect((min.X + max.X) / 2, -1, 6, 5), cut: 1.0);
        var hatch = Render(f, plan).Pens.Where(p => p.Layer == Rooms.FinishLayer).SelectMany(p => p.Segments).ToList();
        Assert.NotEmpty(hatch);
        var into = new List<(double, double)>();
        var under = 0.0;
        foreach (var (a, b) in hatch)
        {
            into.Clear();
            Polygon2.InsideIntervals([mask], a, b, 0, 1, into);
            foreach (var (t0, t1) in into) if ((b - a).Length * (t1 - t0) > 1e-4) under += (b - a).Length * (t1 - t0);
        }
        Assert.Equal(0, under, 6);
        Assert.Contains(hatch, s => Mid(s).X < min.X - 0.1);
        Assert.Contains(hatch, s => Mid(s).X > max.X + 0.1);
    }

    // ---- R4: output, templates, duplicates --------------------------------------------------------------------------------

    [Fact]
    public void Sheets_pdf_and_dxf_print_what_the_region_shows()
    {
        var f = F();
        Wall(f, 2, 2, 6, 2, height: 1.0, baseOffset: 1.5);
        Wall(f, 12, 0, 12, 4, height: 3);
        var plan = Plan(f);
        var sheet = (string)f.Run("sheet.create", new JsonObject { ["name"] = "Plans", ["number"] = "A-101", ["paper"] = "A3" })!["id"]!;
        f.Run("sheet.addViewport", new JsonObject { ["id"] = sheet, ["viewId"] = plan, ["x"] = 150, ["y"] = 120 });
        string Pdf() => Encoding.Latin1.GetString(Sheets.Pdf(f.Session.Reader, [f.Model.Get(sheet)!]));
        string Dxf() => Encoding.UTF8.GetString(Views.Dxf(f.Session.Reader, Views.Find(f.Model, plan)!));
        int Cuts() => Render(f, plan, print: true).Pens.Where(p => p.Layer == PenLayer.Cut).Sum(p => p.Segments.Count);
        var (pdf, dxf, cuts) = (Pdf(), Dxf(), Cuts());
        Region(f, plan, Rect(0, 0, 8, 4), cut: 2.0);
        // The mezzanine's wall cut on paper too: more cut lines, and the sheet and the DXF changed with them.
        Assert.True(Cuts() > cuts);
        Assert.NotEqual(pdf, Pdf());
        Assert.NotEqual(dxf, Dxf());
    }

    [Fact]
    public void The_outlines_print_tick_is_the_view_styles_as_a_template_and_the_plans_own_wins()
    {
        var f = F();
        Wall(f, 0, 0, 4, 0, height: 3);
        var plan = Plan(f);
        Region(f, plan, Rect(-1, -1, 5, 1), cut: 2.0);
        bool Printed() => Render(f, plan, print: true).Pens.Any(p => p.Layer == PlanRegions.Layer);
        Assert.False(Printed());
        // The plan's style (its template) prints them: so does every plan of it.
        var style = ViewStyles.Of(f.Model, Views.Find(f.Model, plan)!).Id;
        f.Run("viewStyle.update", new JsonObject { ["id"] = style, ["printPlanRegions"] = true });
        Assert.True(ViewStyles.Of(f.Model, Views.Find(f.Model, plan)!).PrintPlanRegions);
        Assert.True(Printed());
        // The plan's own setting over its style's, and back to the style's.
        f.Run("view.setStyle", new JsonObject { ["id"] = plan, ["printPlanRegions"] = false });
        Assert.False(Printed());
        f.Run("view.setStyle", new JsonObject { ["id"] = plan, ["printPlanRegions"] = null });
        Assert.True(Printed());
        // An R1 plan's own attribute still read when the view sets nothing in its style overrides.
        f.Run("viewStyle.update", new JsonObject { ["id"] = style, ["printPlanRegions"] = false });
        f.Run("element.update", new JsonObject { ["id"] = plan, ["attrs"] = new JsonObject { [PlanRegions.PrintKey] = true } });
        Assert.True(Printed());
        // The Plan regions category hidden in Visibility / Graphics hides the outline on the screen.
        Assert.Contains(PlanRegions.Category, VisibilityGraphics.AnnotationCategories);
    }

    [Fact]
    public void A_plan_duplicated_with_detailing_keeps_its_regions_and_draws_as_the_original()
    {
        var f = F();
        Wall(f, 2, 2, 6, 2, height: 1.0, baseOffset: 1.5);
        var plan = Plan(f);
        var region = Region(f, plan, Rect(0, 0, 8, 4), cut: 2.0, new JsonObject { ["name"] = "Mezzanine" });
        var copy = (string)f.Run("view.duplicate", new JsonObject { ["id"] = plan, ["withDetailing"] = true })!["id"]!;
        var copied = Assert.Single(PlanRegions.Of(f.Model, copy));
        Assert.NotEqual(region, copied.Id);
        Assert.Equal(("Mezzanine", 2.0), (copied.Name, copied.Num("cutHeight")));
        Assert.Equal(Drawing(f, plan).Lines.Count, Drawing(f, copy).Lines.Count);
        // The copy's region is its own: changed there, the original's stays.
        f.Run("view.updatePlanRegion", new JsonObject { ["id"] = copied.Id, ["cutHeight"] = 1.0 });
        Assert.Equal(2.0, f.Model.Get(region)!.Num("cutHeight"), 9);
        // Without detailing, a plain copy has none: a region is the view's detailing, as its annotations are.
        var plain = (string)f.Run("view.duplicate", new JsonObject { ["id"] = plan })!["id"]!;
        Assert.Empty(PlanRegions.Of(f.Model, plain));
    }
}
