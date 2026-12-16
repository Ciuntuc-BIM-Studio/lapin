using System.Text.Json.Nodes;
using Lapin.Architecture;
using Lapin.Geometry;
using Lapin.Ifc;
using Lapin.Model;
using Lapin.Platform;

namespace Lapin.Engine.Tests;

/// <summary>False ceilings (report #44, decision 192): a grid of tiles hung from the structure, light panels and air diffusers in its cells, exported as IfcCovering.</summary>
public class CeilingTests
{
    static (Fixture F, string Id) Ceiling(double w = 3.6, double l = 4.8, JsonObject? spec = null)
    {
        var f = new Fixture();
        var args = new JsonObject { ["storeyId"] = f.Storey, ["points"] = new JsonArray(new JsonArray(0, 0), new JsonArray(w, 0), new JsonArray(w, l), new JsonArray(0, l)), ["height"] = 2.6 };
        if (spec != null) args["typeId"] = (string)f.Run("architecture.createCeilingType", new JsonObject { ["spec"] = spec })!["id"]!;
        return (f, (string)f.Run("architecture.addCeiling", args)!["id"]!);
    }

    [Fact]
    public void A_grid_ceiling_lays_its_tiles_centred_hangs_on_rods_and_sits_at_its_height()
    {
        var (f, id) = Ceiling();
        var g = f.Session.Geometry(id)!;
        var tiles = g.Parts.Single(p => p.Key == "tiles");
        // 3.6 × 4.8 with the grid centred: 600 mm cells, the edge cells cut to 300 mm, the whole ceiling covered.
        Assert.Equal(3.6 * 4.8 * 0.015, Measure.Volume(tiles.Solid), 4);
        Assert.Equal(2.6 + 0.003, Measure.Bounds(tiles.Solid)!.Value.Min.Z, 6);
        Assert.Contains(g.Parts, p => p.Key == "grid");
        var hangers = Measure.Bounds(g.Parts.Single(p => p.Key == "hangers").Solid)!.Value;
        Assert.Equal(3.0, hangers.Max.Z, 6);
        var grid = Ceilings.GridOf(f.Model, f.Model.Get(id)!);
        // Centred: 3.6 / 0.6 = 6 cells, offset half a cell → 5 whole cells and two halves across.
        Assert.Equal(5 * 7, grid.WholeCells().Count());
    }

    [Fact]
    public void Light_panels_and_diffusers_take_whole_cells_by_a_click_or_laid_out_and_are_counted()
    {
        var (f, id) = Ceiling();
        var r = f.Run("architecture.ceilingFixture", new JsonObject { ["id"] = id, ["kind"] = "light", ["x"] = 1.8, ["y"] = 2.4 })!;
        Assert.Equal(1, (int)r["count"]!);
        Assert.Throws<CommandException>(() => f.Run("architecture.ceilingFixture", new JsonObject { ["id"] = id, ["kind"] = "light", ["x"] = 0.1, ["y"] = 0.1 }));
        f.Run("architecture.ceilingLayout", new JsonObject { ["id"] = id, ["kind"] = "diffuser", ["every"] = 3 });
        var g = f.Session.Geometry(id)!;
        Assert.Contains(g.Parts, p => p.Key == "lights");
        Assert.Contains(g.Parts, p => p.Key == "diffusers");
        var q = f.Session.Quantities(id).Single(s => s.Name == "Lapin_CeilingQuantities").Quantities.ToDictionary(x => x.Name, x => x.Value);
        Assert.True(q["AirDiffusers"] >= 4);
        Assert.Equal(1, q["LightPanels"]);
        // A tile gives way to each fixture.
        Assert.Equal(35 - q["AirDiffusers"] - 1, q["WholeTiles"]);
        // Clicking the cell again with none makes it a tile again.
        f.Run("architecture.ceilingFixture", new JsonObject { ["id"] = id, ["kind"] = "none", ["x"] = 1.8, ["y"] = 2.4 });
        Assert.Equal(0, f.Session.Quantities(id).Single(s => s.Name == "Lapin_CeilingQuantities").Quantities.Single(x => x.Name == "LightPanels").Value);
    }

    [Fact]
    public void A_ceiling_fills_the_room_clicked_and_a_plain_board_is_one_piece()
    {
        var f = new Fixture();
        foreach (var (a, b) in new[] { ((0.0, 0.0), (5.0, 0.0)), ((5.0, 0.0), (5.0, 4.0)), ((5.0, 4.0), (0.0, 4.0)), ((0.0, 4.0), (0.0, 0.0)) })
            f.Wall(a.Item1, a.Item2, b.Item1, b.Item2);
        f.Run("architecture.addRoom", new JsonObject { ["storeyId"] = f.Storey, ["x"] = 2.5, ["y"] = 2 });
        var plain = (string)f.Run("architecture.createCeilingType", new JsonObject { ["spec"] = CeilingSpec.Plain().ToJson() })!["id"]!;
        var id = (string)f.Run("architecture.addCeiling", new JsonObject { ["storeyId"] = f.Storey, ["x"] = 2.5, ["y"] = 2, ["typeId"] = plain })!["id"]!;
        var g = f.Session.Geometry(id)!;
        var board = Assert.Single(g.Parts);
        var box = Measure.Bounds(board.Solid)!.Value;
        // Inside the walls' faces, not over them.
        Assert.True(box.Max.X < 5 && box.Min.X > 0);
        Assert.Throws<CommandException>(() => f.Run("architecture.addCeiling", new JsonObject { ["storeyId"] = f.Storey, ["x"] = 9, ["y"] = 9 }));
    }

    [Fact]
    public void A_ceiling_goes_to_IFC_as_a_covering_of_type_ceiling()
    {
        var (f, _) = Ceiling();
        var path = Path.Combine(Path.GetTempPath(), $"ceiling-{Guid.NewGuid():N}.ifc");
        try
        {
            IfcExport.Write(f.Session, path);
            var covering = Assert.Single(StepFile.Read(path).OfType("IFCCOVERING"));
            Assert.Equal(new StepEnum("CEILING"), covering[8]);
        }
        finally { File.Delete(path); }
    }

    [Fact]
    public void Cells_in_or_touched_by_a_hole_take_no_fixture_and_are_not_counted()
    {
        // Audit 22.11.2026 G11: the ceiling's holes were ignored by the layout and the counts.
        var f = new Fixture();
        static JsonArray Sq(double x0, double y0, double x1, double y1) => new(new JsonArray(x0, y0), new JsonArray(x1, y0), new JsonArray(x1, y1), new JsonArray(x0, y1));
        var id = (string)f.Run("architecture.addCeiling", new JsonObject
        {
            ["storeyId"] = f.Storey, ["points"] = Sq(0, 0, 3.6, 4.8), ["height"] = 2.6,
            // One hole exactly on the cell (0, 0) (its neighbours only share its edges), one inside the corner cell (-2, -3).
            ["holes"] = new JsonArray(Sq(1.5, 2.1, 2.1, 2.7), Sq(0.4, 0.4, 0.8, 0.8)),
        })!["id"]!;
        var grid = Ceilings.GridOf(f.Model, f.Model.Get(id)!);
        Assert.Equal(35 - 2, grid.WholeCells().Count());
        Assert.False(grid.Whole(0, 0));
        Assert.False(grid.Whole(-2, -3));
        Assert.True(grid.Whole(1, 0));
        Assert.Throws<CommandException>(() => f.Run("architecture.ceilingFixture", new JsonObject { ["id"] = id, ["kind"] = "light", ["x"] = 1.8, ["y"] = 2.4 }));
        f.Run("architecture.ceilingLayout", new JsonObject { ["id"] = id, ["kind"] = "light", ["every"] = 1, ["offset"] = 0 });
        var q = f.Session.Quantities(id).Single(s => s.Name == "Lapin_CeilingQuantities").Quantities.ToDictionary(x => x.Name, x => x.Value);
        Assert.Equal(33, q["LightPanels"]);
        Assert.Equal(0, q["WholeTiles"]);
    }
    // In-app report #328: a ceiling type with layers (insulation inside it), and no 100 mm cap on its thickness.
    static JsonArray InsulatedLayers() => new(
        new JsonObject { ["material"] = "Mineral wool", ["thickness"] = 0.5, ["category"] = "insulation" },
        new JsonObject { ["material"] = "Plasterboard", ["thickness"] = 0.0125, ["core"] = true });

    static string LayeredType(Fixture f) =>
        (string)f.Run("architecture.createCeilingType", new JsonObject { ["spec"] = CeilingSpec.Plain("Insulated ceiling").ToJson(), ["layers"] = InsulatedLayers() })!["id"]!;

    static string Box(Fixture f, string? typeId = null)
    {
        var args = new JsonObject { ["storeyId"] = f.Storey, ["points"] = new JsonArray(new JsonArray(0, 0), new JsonArray(4, 0), new JsonArray(4, 5), new JsonArray(0, 5)), ["height"] = 2.6 };
        if (typeId != null) args["typeId"] = typeId;
        return (string)f.Run("architecture.addCeiling", args)!["id"]!;
    }

    [Fact]
    public void A_plain_ceiling_type_holds_layers_built_up_from_its_underside_top_layer_first()
    {
        var f = new Fixture();
        var type = LayeredType(f);
        // The type's thickness is its layers' total; its layers a set of its own, as a floor type's.
        Assert.Equal(0.5125, CeilingSpec.From(f.Model.Get(type)!.Attrs["spec"])!.Thickness, 9);
        Assert.Equal(2, LayerSets.LayersOf(f.Model, type).Count);
        var id = Box(f, type);
        var g = f.Session.Geometry(id)!;
        Assert.DoesNotContain(g.Parts, p => p.Key == "tiles");
        var wool = Measure.Bounds(g.Parts.Single(p => p.Key == "layer:0").Solid)!.Value;
        var board = Measure.Bounds(g.Parts.Single(p => p.Key == "layer:1").Solid)!.Value;
        // Listed top first: the board on the underside at the ceiling's height, the wool over it.
        Assert.Equal(2.6, board.Min.Z, 6);
        Assert.Equal(2.6125, board.Max.Z, 6);
        Assert.Equal(2.6125, wool.Min.Z, 6);
        Assert.Equal(3.1125, wool.Max.Z, 6);
        Assert.Equal(f.Model.OfClass(IfcClass.Material).Single(x => x.Name == "Mineral wool").Id, g.Parts.Single(p => p.Key == "layer:0").Material);
        // Its layers as bands across its thickness, as drawings (sections' hatches, Visibility / Graphics) read them.
        var bands = LayerSets.DrawnBandsOf(f.Model, id)!;
        Assert.Equal(2, bands.Count);
        // The board the ceiling's core (what carries it), the wool insulation by its category.
        Assert.Equal("insulation", LayerSets.SubOf(f.Model, bands[0]));
        Assert.Equal("core", LayerSets.SubOf(f.Model, bands[1]));
        // Quantities: the covering's width is the whole build-up; each layer its area and volume.
        var qs = f.Session.Quantities(id).ToList();
        Assert.Equal(0.5125, qs.Single(s => s.Name == "Qto_CoveringBaseQuantities").Quantities.Single(x => x.Name == "Width").Value, 9);
        var layers = qs.Where(s => s.Name == "Lapin_CeilingLayerQuantities").ToList();
        Assert.Equal(2, layers.Count);
        var woolQ = layers.Single(s => s.Part == "layer:0").Quantities.ToDictionary(x => x.Name, x => x.Value);
        Assert.Equal(20, woolQ["NetArea"], 6);
        Assert.Equal(10, woolQ["NetVolume"], 6);
        Assert.Equal(0.5, woolQ["Width"], 9);
    }

    [Fact]
    public void A_layered_ceiling_goes_to_IFC_with_its_layer_set_usage_and_its_type_with_the_set()
    {
        var f = new Fixture();
        Box(f, LayeredType(f));
        var path = Path.Combine(Path.GetTempPath(), $"ceiling-layers-{Guid.NewGuid():N}.ifc");
        try
        {
            IfcExport.Write(f.Session, path);
            var step = StepFile.Read(path);
            var usage = Assert.Single(step.OfType("IFCMATERIALLAYERSETUSAGE"));
            Assert.Equal(new StepEnum("AXIS3"), usage[1]);
            Assert.Equal(2, step.OfType("IFCMATERIALLAYER").Count());
            Assert.Single(step.OfType("IFCCOVERINGTYPE"));
            Assert.Single(step.OfType("IFCMATERIALLAYERSET"));
        }
        finally { File.Delete(path); }
    }

    [Fact]
    public void A_ceiling_type_is_no_longer_capped_at_100_mm()
    {
        var spec = CeilingSpec.Plain() with { Thickness = 0.5 };
        Assert.Equal(0.5, CeilingSpec.From(spec.ToJson())!.Thickness, 9);
        var f = new Fixture();
        var type = (string)f.Run("architecture.createCeilingType", new JsonObject { ["spec"] = spec.ToJson() })!["id"]!;
        var g = f.Session.Geometry(Box(f, type))!;
        Assert.Equal(4 * 5 * 0.5, Measure.Volume(Assert.Single(g.Parts).Solid), 6);
        // Still bounded: a ceiling is not a floor.
        Assert.Equal(CeilingSpec.MaxThickness, CeilingSpec.From((CeilingSpec.Plain() with { Thickness = 9 }).ToJson())!.Thickness, 9);
    }

    [Fact]
    public void Layers_follow_the_type_when_it_changes_and_a_ceiling_given_a_layered_type_takes_them()
    {
        var f = new Fixture();
        var plain = (string)f.Run("architecture.createCeilingType", new JsonObject { ["spec"] = CeilingSpec.Plain().ToJson() })!["id"]!;
        var id = Box(f, plain);
        Assert.Null(LayerSets.UsageOf(f.Model, id));
        // The type given layers: its ceilings on them, in one step.
        f.Run("architecture.updateCeilingType", new JsonObject { ["id"] = plain, ["spec"] = CeilingSpec.Plain().ToJson(), ["layers"] = InsulatedLayers() });
        Assert.NotNull(LayerSets.UsageOf(f.Model, id));
        Assert.Equal(2, f.Session.Geometry(id)!.Parts.Count(p => p.Key?.StartsWith("layer:") == true));
        f.Session.Undo();
        Assert.Null(LayerSets.UsageOf(f.Model, id));
        Assert.Empty(LayerSets.LayersOf(f.Model, plain));
        f.Session.Redo();
        // Its layers taken away (none given): a single board again, no usage left behind.
        f.Run("architecture.updateCeilingType", new JsonObject { ["id"] = plain, ["spec"] = CeilingSpec.Plain().ToJson(), ["layers"] = new JsonArray() });
        Assert.Null(LayerSets.UsageOf(f.Model, id));
        Assert.Empty(f.Model.OfClass(IfcClass.MaterialLayerSet));
        Assert.Single(f.Session.Geometry(id)!.Parts);
        // A ceiling given a layered type by its own command takes its layers.
        var layered = LayeredType(f);
        f.Run("architecture.updateCeiling", new JsonObject { ["id"] = id, ["typeId"] = layered });
        Assert.Equal(2, LayerSets.BandsOf(f.Model, id)!.Count);
        // A grid ceiling has no layers.
        Assert.Throws<CommandException>(() => f.Run("architecture.createCeilingType", new JsonObject { ["spec"] = CeilingSpec.Default().ToJson(), ["layers"] = InsulatedLayers() }));
    }
}
