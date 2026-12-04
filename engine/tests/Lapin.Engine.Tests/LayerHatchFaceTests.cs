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
/// Where a material's cut hatch starts in a layer (in-app reports #225 and #211, decisions 1072–1073).
/// <list type="bullet">
/// <item>#225: an element's own hatch origin moves every cut hatch of it laid from the view's origin. A hatch aligned with its element
/// where the element has no axis in the view (a floor, any element in a section) is laid from the view's origin, and it ignored the
/// origin: a new project's materials (aligned with their elements by default, a user's own pattern among them) stayed put while
/// those of a material fixed to the view moved. A hatch along its layer now starts along the layer from the origin too.</item>
/// <item>#211: a material's <c>hatchFace</c> (exterior or interior) starts a hatch along its layer on that face of the layer,
/// lying from the face into it, so a course as high as the layer is thick fits it exactly.</item>
/// </list>
/// </summary>
public sealed class LayerHatchFaceTests
{
    static ResolvedMaterial Look(string align, string? face = null) =>
        new("M", "LINES45", 1, null, null, false, false, null, "own", 0, align) { HatchFace = face };

    /// <summary>A floor in a section: a screed (layer 0) from 0.2 to 0.25 over blocks (layer 1) from 0 to 0.2, 4 m long.</summary>
    static ViewDrawing Floor() => new(
    [
        new DPolygon([[new(4, 0.25), new(0, 0.25), new(0, 0.2), new(4, 0.2)]], "floor", "IfcSlab", "layer:0", "screed"),
        new DPolygon([[new(0, 0), new(4, 0), new(4, 0.2), new(0, 0.2)]], "floor", "IfcSlab", "layer:1", "blocks"),
    ], []);

    static readonly IReadOnlyList<LayerRef> FloorLayers = [new("screed", "Screed", 0.05), new("blocks", "Blocks", 0.2)];

    static MaterialHatch BlocksHatch(ResolvedMaterial blocks, Vec2? origin = null) =>
        MaterialDrawing.Apply(Floor(), p => p.Material == "blocks" ? blocks : null, _ => FloorLayers, _ => false, elementOrigin: _ => origin).Hatches.Single();

    /// <summary>The pattern's own "up" (the left of its direction) in the drawing.</summary>
    static Vec2 Up(MaterialHatch h) => new(-Math.Sin(h.Angle * Math.PI / 180), Math.Cos(h.Angle * Math.PI / 180));

    [Fact]
    public void A_hatch_aligned_with_an_element_that_has_no_axis_in_the_view_starts_at_the_elements_origin()
    {
        // Before: an element-aligned hatch of a floor (no axis) was laid from the view's 0,0 whatever the origin.
        var h = BlocksHatch(Look(HatchAlign.Element), new Vec2(1.3, 0.07));
        Assert.Equal(new Vec2(1.3, 0.07), h.Origin);
        Assert.Equal(0, h.Angle, 9);
        // A view-fixed one as decision 1053 made it; none given: the view's origin.
        Assert.Equal(new Vec2(1.3, 0.07), BlocksHatch(Look(HatchAlign.View), new Vec2(1.3, 0.07)).Origin);
        Assert.Null(BlocksHatch(Look(HatchAlign.Element)).Origin);
    }

    [Fact]
    public void A_hatch_along_its_layer_starts_along_the_layer_from_the_elements_origin_on_its_own_face()
    {
        var none = BlocksHatch(Look(HatchAlign.Layer));
        Assert.Equal(new Vec2(0, 0), none.Origin);
        var moved = BlocksHatch(Look(HatchAlign.Layer), new Vec2(1.3, 0.07));
        // Along the layer from the origin; across, still on the band's edge.
        Assert.Equal(1.3, moved.Origin!.Value.X, 9);
        Assert.Equal(0, moved.Origin!.Value.Y, 9);
        Assert.Equal(none.Angle, moved.Angle, 9);
    }

    [Fact]
    public void A_layers_hatch_starts_on_its_exterior_or_interior_face_and_lies_into_the_layer()
    {
        // Exterior: the face toward the first layer (a floor's top), the pattern lying down into the blocks.
        var ext = BlocksHatch(Look(HatchAlign.Layer, HatchAlign.Exterior));
        Assert.Equal(0.2, ext.Origin!.Value.Y, 9);
        // Turned half a turn it runs right to left: its first point along the band is the right end.
        Assert.Equal(4, ext.Origin!.Value.X, 9);
        Assert.True(Up(ext).Y < -0.999);
        // Interior: the underside, lying up.
        var inner = BlocksHatch(Look(HatchAlign.Layer, HatchAlign.Interior));
        Assert.Equal(0, inner.Origin!.Value.Y, 9);
        Assert.True(Up(inner).Y > 0.999);
        // The element's origin moves it along the layer; across it stays on the face.
        var moved = BlocksHatch(Look(HatchAlign.Layer, HatchAlign.Exterior), new Vec2(1.3, 0.07));
        Assert.Equal(0.2, moved.Origin!.Value.Y, 9);
        Assert.Equal(1.3, moved.Origin!.Value.X, 9);
        // The first layer itself takes the way from the second: its exterior is its top.
        var screed = MaterialDrawing.Apply(Floor(), p => p.Material == "screed" ? Look(HatchAlign.Layer, HatchAlign.Exterior) : null, _ => FloorLayers, _ => false).Hatches.Single();
        Assert.Equal(0.25, screed.Origin!.Value.Y, 9);
        Assert.True(Up(screed).Y < -0.999);
        // A face is read only along the layer; without one, as before.
        Assert.Null(BlocksHatch(Look(HatchAlign.View, HatchAlign.Exterior)).Origin);
    }

    // ------------------------------------------------------------ through the commands, in a section

    static Fixture F() => new(new ArchitectureModule(), new DraftingModule());

    /// <summary>A wall along x from 0 to 6 of render 50 (first) and blocks 200, cut across by a section at x = 3.</summary>
    static (Fixture F, string Wall, string Section, Entity Blocks) WallInSection()
    {
        var f = F();
        var type = f.Type("Blocks 25", ("Render", 0.05, false), ("Blocks", 0.2, true));
        var wall = f.Wall(0, 0, 6, 0, type);
        var section = (string)f.Run("view.create", new JsonObject { ["kind"] = "section", ["start"] = new JsonArray(3, -1), ["end"] = new JsonArray(3, 1) })!["id"]!;
        var render = f.Model.OfClass(IfcClass.Material).Single(x => x.Name == "Render");
        f.Run("material.update", new JsonObject { ["id"] = render.Id, ["section"] = new JsonObject { ["hatch"] = "" } });
        return (f, wall, section, f.Model.OfClass(IfcClass.Material).Single(x => x.Name == "Blocks"));
    }

    static List<(Vec2 A, Vec2 B)> Strokes(Fixture f, string view) =>
        Views.Render(f.Session.Reader, Views.Find(f.Model, view)!).Pens.Where(p => p.Layer == PenLayer.Hatch).SelectMany(p => p.Segments).Where(s => (s.B - s.A).Length > 1e-4).ToList();

    static double Frac(double v, double period) { var k = v / period; return k - Math.Floor(k); }

    [Fact]
    public void A_users_own_pattern_follows_the_elements_hatch_origin_in_a_section()
    {
        var (f, wall, section, blocks) = WallInSection();
        // A user's own tile: one level line every 100 mm (real size), as a pattern drawn from lines.
        f.Run("hatch.create", new JsonObject
        {
            ["name"] = "UFH", ["units"] = "model",
            ["tile"] = new JsonObject { ["width"] = 100, ["height"] = 100, ["lines"] = new JsonArray(new JsonArray(0, 0, 100, 0)) },
        });
        // Aligned with the element, a new project's default.
        f.Run("material.update", new JsonObject { ["id"] = blocks.Id, ["section"] = new JsonObject { ["hatch"] = "UFH" } });
        Assert.Equal(HatchAlign.Element, MaterialGraphics.Resolve(f.Model.Get(blocks.Id), alignDefault: MaterialHatchUpgrade.AlignDefault(f.Model)).HatchAlign);
        var before = Strokes(f, section);
        Assert.NotEmpty(before);
        var y0 = before[0].A.Y;
        Assert.All(before, s => Assert.True(Math.Min(Frac(s.A.Y - y0, 0.1), 1 - Frac(s.A.Y - y0, 0.1)) < 1e-6));
        // 30 mm up from the wall's base: every level line moves 30 mm up.
        f.Run("element.setHatchOrigin", new JsonObject { ["id"] = wall, ["origin"] = new JsonArray(0, 0.03) });
        var after = Strokes(f, section);
        Assert.NotEmpty(after);
        Assert.All(after, s => Assert.True(Math.Abs(Frac(s.A.Y - y0, 0.1) - 0.3) < 1e-6));
        f.Session.Undo();
        Assert.All(Strokes(f, section), s => Assert.True(Math.Min(Frac(s.A.Y - y0, 0.1), 1 - Frac(s.A.Y - y0, 0.1)) < 1e-6));
    }

    [Fact]
    public void A_material_starts_its_layer_hatch_on_the_layers_face_through_its_graphics()
    {
        var (f, _, section, blocks) = WallInSection();
        // A course line 50 mm in from the face, every 200 mm: one per layer of blocks, 50 mm from the chosen face.
        f.Run("hatch.create", new JsonObject
        {
            ["name"] = "COURSE", ["units"] = "model",
            ["tile"] = new JsonObject { ["width"] = 100, ["height"] = 200, ["lines"] = new JsonArray(new JsonArray(0, 50, 100, 50)) },
        });
        Assert.Throws<CommandException>(() => f.Run("material.update", new JsonObject { ["id"] = blocks.Id, ["section"] = new JsonObject { ["hatchFace"] = "top" } }));
        f.Run("material.update", new JsonObject { ["id"] = blocks.Id, ["section"] = new JsonObject { ["hatch"] = "COURSE", ["hatchAlign"] = "layer", ["hatchFace"] = "exterior" } });
        var listed = f.Session.Query("material.list", new JsonObject())!.AsArray().OfType<JsonObject>().Single(m => (string)m["name"]! == "Blocks");
        Assert.Equal("exterior", (string)listed["section"]!["hatchFace"]!);
        // The section looks along the wall: the render (y from 0 to 0.05 in the model) and the blocks (0.05 to 0.25) side by side.
        var gen = Views.Render(f.Session.Reader, Views.Find(f.Model, section)!).Generated!;
        double Mid(string key) => gen.Cuts.Where(c => c.Key == key).SelectMany(c => c.Loops[0]).Average(p => p.X);
        var bx = gen.Cuts.Where(c => c.Key == "layer:1").SelectMany(c => c.Loops[0]).Select(p => p.X).ToList();
        var renderSide = Mid("layer:0") < Mid("layer:1") ? bx.Min() : bx.Max();
        var otherSide = renderSide == bx.Min() ? bx.Max() : bx.Min();
        var ext = Strokes(f, section);
        Assert.NotEmpty(ext);
        Assert.All(ext, s => Assert.Equal(0.05, Math.Abs(s.A.X - renderSide), 6));
        f.Run("material.update", new JsonObject { ["id"] = blocks.Id, ["section"] = new JsonObject { ["hatchFace"] = "interior" } });
        var inner = Strokes(f, section);
        Assert.NotEmpty(inner);
        Assert.All(inner, s => Assert.Equal(0.05, Math.Abs(s.A.X - otherSide), 6));
    }
}
