using System.Globalization;
using System.Text.Json.Nodes;
using Lapin.Architecture;
using Lapin.Drawing.Views;
using Lapin.Furniture;
using Lapin.Geometry;
using Lapin.Model;
using Lapin.Platform;

namespace Lapin.Engine.Tests;

/// <summary>
/// The furniture's plan mask (forum topic 294): a piece's outline cuts away the room's floor finish hatch and the floors'
/// surface hatch under it in plan, with its type's plan fill; on in every style of a new project, off in a project saved before
/// (its plans draw as they did), off by the style, the view or the type.
/// </summary>
public sealed class FurnitureMaskTests
{
    /// <summary>A 5 × 4 room of walls with the library's living room finish (boards), a chair at (2, 2) and a bed at (3.6, 2).</summary>
    static (Fixture F, string Chair, string Bed) Room()
    {
        var f = new Fixture(new ArchitectureModule(), new FurnitureModule());
        foreach (var ((x1, y1), (x2, y2)) in new[] { ((0.0, 0.0), (5.0, 0.0)), ((5.0, 0.0), (5.0, 4.0)), ((5.0, 4.0), (0.0, 4.0)), ((0.0, 4.0), (0.0, 0.0)) })
            f.Wall(x1, y1, x2, y2);
        var room = (string)f.Run("architecture.addRoom", new JsonObject { ["storeyId"] = f.Storey, ["x"] = 2.5, ["y"] = 2 })!["id"]!;
        var living = (string)f.Run("architecture.roomFinishTypeFromLibrary", new JsonObject { ["name"] = "Living room" })!["id"]!;
        f.Run("architecture.applyRoomFinish", new JsonObject { ["roomId"] = room, ["typeId"] = living });
        var chair = Place(f, "chair", 2, 2);
        var bed = Place(f, "bed", 3.6, 2);
        return (f, chair, bed);
    }

    static string Place(Fixture f, string kind, double x, double y) =>
        (string)f.Run("furniture.place", new JsonObject { ["storeyId"] = f.Storey, ["kind"] = kind, ["x"] = x, ["y"] = y, ["against"] = false })!["id"]!;

    static string Plan(Fixture f) => (string)f.Run("view.create", new JsonObject { ["kind"] = "plan", ["storeyId"] = f.Storey, ["scale"] = 50 })!["id"]!;

    static Views.Rendered Render(Fixture f, string plan) => Views.Render(f.Session.Reader, Views.Find(f.Model, plan)!);

    static List<(Vec2 A, Vec2 B)> Hatch(Views.Rendered r) => r.Pens.Where(p => p.Layer == Rooms.FinishLayer).SelectMany(p => p.Segments).ToList();

    static Vec2[] MaskOf(Fixture f, string id) => [.. f.Session.Geometry(id)!.Plan!.Single(p => p.Kind == PlanMasks.Kind).Points];

    /// <summary>Hatch length inside a mask (pieces under 0.1 mm, a cut line's end on the outline, not counted).</summary>
    static double Inside(List<(Vec2 A, Vec2 B)> hatch, Vec2[] mask)
    {
        var total = 0.0;
        var into = new List<(double, double)>();
        foreach (var (a, b) in hatch)
        {
            into.Clear();
            Polygon2.InsideIntervals([mask], a, b, 0, 1, into);
            foreach (var (t0, t1) in into)
                if ((b - a).Length * (t1 - t0) > 1e-4) total += (b - a).Length * (t1 - t0);
        }
        return total;
    }

    static double Length(List<(Vec2 A, Vec2 B)> s) => s.Sum(x => (x.B - x.A).Length);

    static string R(double v) => v.ToString("0.###", CultureInfo.InvariantCulture);

    [Fact]
    public void A_new_projects_plan_masks_the_floor_finish_hatch_under_a_chair_and_a_bed_and_the_style_turns_it_off()
    {
        var (f, chair, bed) = Room();
        Assert.All(ViewStyles.All(f.Model), s => Assert.True(s.FurnitureMask));
        var plan = Plan(f);
        var (chairMask, bedMask) = (MaskOf(f, chair), MaskOf(f, bed));
        var masked = Hatch(Render(f, plan));
        Assert.NotEmpty(masked);
        Assert.Equal(0, Inside(masked, chairMask), 6);
        Assert.Equal(0, Inside(masked, bedMask), 6);
        // The hatch goes on outside them.
        Assert.Contains(masked, s => (s.A + s.B).X / 2 < 1);

        f.Run("viewStyle.update", new JsonObject { ["id"] = "architectural", ["furnitureMask"] = false });
        var bare = Hatch(Render(f, plan));
        Assert.True(Inside(bare, chairMask) > 0.1);
        Assert.True(Inside(bare, bedMask) > 1);
        Assert.True(Length(bare) > Length(masked));

        // A golden of the plan with and without the mask: the hatch's lines, their length, what lies inside each piece.
        JsonObject Of(List<(Vec2 A, Vec2 B)> h) => new()
        {
            ["segments"] = h.Count, ["length"] = R(Length(h)), ["insideChair"] = R(Inside(h, chairMask)), ["insideBed"] = R(Inside(h, bedMask)),
        };
        GoldenFile.Check("furniture-mask-plan", new JsonObject
        {
            ["chairMask"] = new JsonArray([.. chairMask.Select(p => (JsonNode)$"{R(p.X)} {R(p.Y)}")]),
            ["bedMask"] = new JsonArray([.. bedMask.Select(p => (JsonNode)$"{R(p.X)} {R(p.Y)}")]),
            ["withMask"] = Of(masked), ["withoutMask"] = Of(bare),
        });

        // The view's own choice over its style's.
        f.Run("view.setStyle", new JsonObject { ["id"] = plan, ["furnitureMask"] = true });
        Assert.Equal(0, Inside(Hatch(Render(f, plan)), bedMask), 6);
    }

    [Fact]
    public void A_type_says_not_or_fills_its_mask_in_its_own_colour_under_its_lines()
    {
        var (f, chair, bed) = Room();
        var plan = Plan(f);
        var bedType = FurnitureModule.TypeOf(f.Model, f.Model.Get(bed)!)!.Id;
        var bedMask = MaskOf(f, bed);

        f.Run("furniture.updateType", new JsonObject { ["id"] = bedType, ["spec"] = new JsonObject { ["planFill"] = "#E8E0D0" } });
        var r = Render(f, plan);
        var fill = r.Pens.Where(p => p.Fill == "#e8e0d0").ToList();
        Assert.Single(fill);
        Assert.Single(fill[0].Loops);
        Assert.Equal(bedMask.Length, fill[0].Loops[0].Count);
        // Over the hatch, under the cut walls.
        Assert.True(r.Pens.IndexOf(fill[0]) > r.Pens.FindIndex(p => p.Layer == Rooms.FinishLayer));
        Assert.Throws<CommandException>(() => f.Run("furniture.updateType", new JsonObject { ["id"] = bedType, ["spec"] = new JsonObject { ["planFill"] = "red" } }));

        // The bed's type masks nothing: its hatch comes back, the chair's stays masked; no mask item, no fill.
        f.Run("furniture.updateType", new JsonObject { ["id"] = bedType, ["spec"] = new JsonObject { ["planMask"] = false } });
        Assert.DoesNotContain(f.Session.Geometry(bed)!.Plan!, p => p.Kind == PlanMasks.Kind);
        r = Render(f, plan);
        Assert.True(Inside(Hatch(r), bedMask) > 1);
        Assert.Equal(0, Inside(Hatch(r), MaskOf(f, chair)), 6);
        Assert.DoesNotContain(r.Pens, p => p.Fill == "#e8e0d0");
        f.Run("furniture.updateType", new JsonObject { ["id"] = bedType, ["spec"] = new JsonObject { ["planMask"] = null, ["planFill"] = "none" } });
        Assert.Equal(0, Inside(Hatch(Render(f, plan)), MaskOf(f, bed)), 6);
        Assert.Null(f.Model.Get(bedType)!.Attrs["spec"]!["planFill"]);
    }

    [Fact]
    public void A_mask_is_no_line_of_the_interfaces_and_draws_nothing_by_itself()
    {
        var (f, _, bed) = Room();
        var plan = Plan(f);
        var r = Render(f, plan);
        // Nothing of the bed's drawn along its mask that it would not draw without it: the bed's own lines, the same with the mask off.
        f.Run("viewStyle.update", new JsonObject { ["id"] = "architectural", ["furnitureMask"] = false });
        var off = Render(f, plan);
        string Lines(Views.Rendered x) => string.Join(";", x.Pens.Where(p => p.Layer != Rooms.FinishLayer && p.Fill == null).Select(p => p.Layer + p.Segments.Count));
        Assert.Equal(Lines(off), Lines(r));
    }

    [Fact]
    public void A_project_saved_before_keeps_its_plans_unmasked()
    {
        var (f, _, bed) = Room();
        var plan = Plan(f);
        var bedMask = MaskOf(f, bed);
        f.Run("viewStyle.update", new JsonObject { ["id"] = "architectural", ["furnitureMask"] = false });
        var before = Hatch(Render(f, plan));
        f.Run("viewStyle.update", new JsonObject { ["id"] = "architectural", ["furnitureMask"] = true });

        // As a build before saved it: no mark, no styles of its own.
        var saved = f.Model.Entities.Select(e =>
        {
            if (e.Class != IfcClass.Project) return e;
            var a = e.CloneAttrs();
            a.Remove(ViewStyles.FurnitureMaskRevKey);
            a.Remove(ViewStyles.Key);
            return e.With(attrs: a);
        }).ToList();
        f.Session.Load(saved, f.Model.Relations.ToList(), null);
        var project = Spatial.Project(f.Model)!;
        Assert.Equal(ViewStyles.FurnitureMaskRev, (int)project.Attrs[ViewStyles.FurnitureMaskRevKey]!);
        Assert.All(ViewStyles.All(f.Model), s => Assert.False(s.FurnitureMask));
        // Drawn as it was, line for line.
        Assert.Equal(before, Hatch(Render(f, plan)));

        // One with styles of its own, saved without the field: each says off.
        var own = f.Model.Entities.Select(e =>
        {
            if (e.Class != IfcClass.Project) return e;
            var a = e.CloneAttrs();
            a.Remove(ViewStyles.FurnitureMaskRevKey);
            foreach (var s in a[ViewStyles.Key]!.AsArray().OfType<JsonObject>()) s.Remove("furnitureMask");
            return e.With(attrs: a);
        }).ToList();
        f.Session.Load(own, f.Model.Relations.ToList(), null);
        Assert.All(Spatial.Project(f.Model)!.Attrs[ViewStyles.Key]!.AsArray(), s => Assert.False((bool)s!["furnitureMask"]!));
        Assert.True(Inside(Hatch(Render(f, plan)), bedMask) > 1);

        // Turned on by the user, it masks.
        f.Run("viewStyle.update", new JsonObject { ["id"] = "architectural", ["furnitureMask"] = true });
        Assert.Equal(0, Inside(Hatch(Render(f, plan)), bedMask), 6);
    }

    [Fact]
    public void The_floors_surface_hatch_is_masked_under_a_bed_too()
    {
        var f = new Fixture(new ArchitectureModule(), new FurnitureModule());
        var type = (string)f.Run("architecture.createSlabType", new JsonObject
        {
            ["name"] = "Parquet on concrete",
            ["layers"] = new JsonArray(
                new JsonObject { ["material"] = "Parquet", ["thickness"] = 0.02, ["core"] = false },
                new JsonObject { ["material"] = "Concrete", ["thickness"] = 0.18, ["core"] = true }),
        })!["id"]!;
        f.Run("architecture.addSlab", new JsonObject
        {
            ["storeyId"] = f.Storey, ["typeId"] = type,
            ["points"] = new JsonArray(new JsonArray(0, 0), new JsonArray(6, 0), new JsonArray(6, 4), new JsonArray(0, 4)),
        });
        f.Run("material.update", new JsonObject { ["id"] = f.Model.OfClass(IfcClass.Material).First(m => m.Name == "Parquet").Id, ["elevation"] = new JsonObject { ["hatch"] = "LINES45" } });
        var bed = Place(f, "bed", 3, 2);
        var plan = Plan(f);
        List<(Vec2 A, Vec2 B)> Floor() => Render(f, plan).Pens.Where(p => p.Layer == SurfaceHatches.FloorLayer).SelectMany(p => p.Segments).ToList();
        var masked = Floor();
        Assert.NotEmpty(masked);
        Assert.Equal(0, Inside(masked, MaskOf(f, bed)), 6);
        f.Run("viewStyle.update", new JsonObject { ["id"] = "architectural", ["furnitureMask"] = false });
        Assert.True(Inside(Floor(), MaskOf(f, bed)) > 1);
    }

    [Fact]
    public void A_mask_is_the_outer_outline_or_the_hull_none_for_a_piece_drawn_overhead_and_overlapping_masks_cut_once()
    {
        Assert.Null(PlanMasks.Outline([new PlanItem("overhead", true, [new Vec2(0, 0), new Vec2(1, 0), new Vec2(1, 1)])]));
        // A chair drawn as its seat and its back: the hull of both.
        var hull = PlanMasks.Outline([
            new PlanItem("symbol", true, [new Vec2(0, 0), new Vec2(1, 0), new Vec2(1, 1), new Vec2(0, 1)]),
            new PlanItem("symbol", true, [new Vec2(0, 1), new Vec2(1, 1), new Vec2(1, 1.2), new Vec2(0, 1.2)]),
        ])!;
        Assert.Equal(1.2, Math.Abs(Polygon2.SignedArea(hull)), 9);
        // A bed's outline holding its pillows: the outline.
        var bedOutline = PlanMasks.Outline([
            new PlanItem("symbol", true, [new Vec2(0, 0), new Vec2(2, 0), new Vec2(2, 2), new Vec2(0, 2)]),
            new PlanItem("symbol", true, [new Vec2(0.2, 1.6), new Vec2(0.8, 1.6), new Vec2(0.8, 1.9), new Vec2(0.2, 1.9)]),
        ])!;
        Assert.Equal(4, bedOutline.Length);
        Assert.Equal(4, Math.Abs(Polygon2.SignedArea(bedOutline)), 9);

        // Lines cut by the union of overlapping masks.
        var pen = new Pen("X", "#000000", 0.1, null, null);
        pen.Segments.Add((new Vec2(-1, 0.5), new Vec2(4, 0.5)));
        PlanMasks.Clip(pen, [PlanMasks.Mask.Of([new(0, 0), new(2, 0), new(2, 1), new(0, 1)]), PlanMasks.Mask.Of([new(1, 0), new(3, 0), new(3, 1), new(1, 1)])]);
        Assert.Equal(2, pen.Segments.Count);
        Assert.Equal(2, pen.Segments.Sum(s => (s.B - s.A).Length), 9);
    }
}
