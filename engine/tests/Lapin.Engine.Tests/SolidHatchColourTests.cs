using System.Text.Json.Nodes;
using Lapin.Drawing;
using Lapin.Drawing.Views;
using Lapin.Geometry;
using Lapin.Model;
using Lapin.Platform;

namespace Lapin.Engine.Tests;

/// <summary>
/// Forum topic 88: a layer whose material is hatched Solid with a fill colour (insulation in solid yellow) draws in that
/// colour, in plans, sections, sheets and the 3D's caps drawn as a sheet, for walls and floors alike, and a surface's
/// solid hatch in an elevation the same; a solid hatch without a fill stays ink, and the other patterns are unchanged.
/// </summary>
public class SolidHatchColourTests
{
    const string Yellow = "#ffff00";

    static string Material(Fixture f, string name) => f.Model.OfClass(IfcClass.Material).First(m => m.Name == name).Id;

    static void Graphics(Fixture f, string material, string kind, JsonObject g) => f.Run("material.update", new JsonObject { ["id"] = material, [kind] = g });

    static Views.Rendered Render(Fixture f, string view) => Views.Render(f.Session.Reader, Views.Find(f.Model, view)!);

    /// <summary>The colours the cut's solid hatches are drawn in (the hatch layer's filled pens).</summary>
    static List<string> Solids(IEnumerable<Pen> pens, string layer = PenLayer.Hatch) =>
        pens.Where(p => p.Layer == layer && p.Fill != null && p.Loops.Count > 0).Select(p => p.Fill!).ToList();

    /// <summary>A concrete core with a mineral wool layer, the wool hatched Solid and filled yellow.</summary>
    static (Fixture F, string Wall) InsulatedWall()
    {
        var f = new Fixture();
        f.EveryLayerInPlans();
        var type = f.Type("Insulated", ("Mineral wool", 0.1, false), ("Concrete", 0.2, true));
        var wall = f.Wall(0, 0, 5, 0, type);
        Graphics(f, Material(f, "Mineral wool"), "section", new JsonObject { ["hatch"] = "SOLID", ["fill"] = Yellow });
        return (f, wall);
    }

    [Fact]
    public void A_wall_layer_hatched_solid_is_drawn_in_its_fill_colour_in_a_plan()
    {
        var (f, _) = InsulatedWall();
        var plan = (string)f.Run("view.create", new JsonObject { ["kind"] = "plan", ["storeyId"] = f.Storey })!["id"]!;
        var pens = Render(f, plan).Pens;
        // Before the fix the solid lay over the fill in black: the plan showed a dark band, not the yellow.
        Assert.Equal([Yellow], Solids(pens));
        // The concrete core keeps its line hatch, in ink.
        Assert.Contains(pens, p => p.Layer == PenLayer.Hatch && p.Stroke == "#000000" && p.Segments.Count > 0);
    }

    [Fact]
    public void A_wall_layer_hatched_solid_is_drawn_in_its_fill_colour_in_a_section_and_on_a_sheet()
    {
        var (f, wall) = InsulatedWall();
        var section = (string)f.Run("view.create", new JsonObject { ["kind"] = "section", ["across"] = wall, ["station"] = 2.5 })!["id"]!;
        Assert.Equal([Yellow], Solids(Render(f, section).Pens));
        var sheet = (string)f.Run("sheet.create", new JsonObject { ["name"] = "Plans" })!["id"]!;
        f.Run("sheet.addViewport", new JsonObject { ["id"] = sheet, ["viewId"] = section, ["x"] = 200, ["y"] = 150 });
        var page = Sheets.Compose(f.Session.Reader, f.Model.Get(sheet)!);
        Assert.Contains(page.Pens, p => p.Fill == Yellow && p.Loops.Count > 0);
        Assert.DoesNotContain(page.Pens, p => p.Layer == PenLayer.Hatch && p.Fill == "#000000");
        Assert.NotEmpty(Sheets.Pdf(f.Session.Reader, [f.Model.Get(sheet)!]));
    }

    [Fact]
    public void A_cap_drawn_as_a_sheet_fills_a_solid_layer_in_its_fill_colour()
    {
        var (f, wall) = InsulatedWall();
        var item = f.Session.Caps([ClipPlane.Through(new Vec3(2.5, 0, 0), new Vec3(-1, 0, 0))], drawing: true).Single(c => c.NodeId == wall);
        var wool = item.Parts.Single(p => p.Material == Material(f, "Mineral wool"));
        Assert.Equal(Yellow, wool.Fill);
        Assert.Empty(wool.Hatch!);
    }

    [Fact]
    public void A_floor_layer_hatched_solid_is_drawn_in_its_fill_colour_in_a_section()
    {
        var f = new Fixture();
        var type = (string)f.Run("architecture.createSlabType", new JsonObject
        {
            ["name"] = "Floor",
            ["layers"] = new JsonArray(
                new JsonObject { ["material"] = "Screed", ["thickness"] = 0.05 },
                new JsonObject { ["material"] = "XPS insulation", ["thickness"] = 0.1 },
                new JsonObject { ["material"] = "Concrete", ["thickness"] = 0.15, ["core"] = true }),
        })!["id"]!;
        f.Run("architecture.addSlab", new JsonObject
        {
            ["storeyId"] = f.Storey, ["points"] = new JsonArray(new JsonArray(0, 0), new JsonArray(6, 0), new JsonArray(6, 5), new JsonArray(0, 5)), ["typeId"] = type,
        });
        Graphics(f, Material(f, "XPS insulation"), "section", new JsonObject { ["hatch"] = "SOLID", ["fill"] = Yellow });
        var section = (string)f.Run("view.create", new JsonObject { ["kind"] = "section", ["start"] = new JsonArray(3, -2), ["end"] = new JsonArray(3, 7) })!["id"]!;
        Assert.Equal([Yellow], Solids(Render(f, section).Pens));
    }

    [Fact]
    public void A_surface_hatched_solid_is_drawn_in_its_fill_colour_in_an_elevation()
    {
        var f = new Fixture();
        var type = f.Type("Rendered", ("Render", 0.02, false), ("Concrete", 0.2, true), ("Render", 0.02, false));
        f.Wall(0, 0, 5, 0, type);
        Graphics(f, Material(f, "Render"), "elevation", new JsonObject { ["hatch"] = "SOLID", ["fill"] = Yellow });
        var view = (string)f.Run("view.create", new JsonObject { ["kind"] = "elevation", ["direction"] = "south" })!["id"]!;
        Assert.Equal([Yellow], Solids(Render(f, view).Pens, SurfaceHatches.Layer));
    }

    [Fact]
    public void A_solid_hatch_without_a_fill_stays_ink_and_a_line_hatch_keeps_its_fill_under_it()
    {
        var f = new Fixture();
        f.EveryLayerInPlans();
        var type = f.Type("Insulated", ("Mineral wool", 0.1, false), ("Concrete", 0.2, true));
        f.Wall(0, 0, 5, 0, type);
        var wool = Material(f, "Mineral wool");
        Graphics(f, wool, "section", new JsonObject { ["hatch"] = "SOLID" });
        var plan = (string)f.Run("view.create", new JsonObject { ["kind"] = "plan", ["storeyId"] = f.Storey })!["id"]!;
        Assert.Equal(["#000000"], Solids(Render(f, plan).Pens));
        // A line pattern over a yellow fill: the fill under it, the lines in ink, no solid.
        Graphics(f, wool, "section", new JsonObject { ["hatch"] = "LINES45", ["fill"] = Yellow });
        var pens = Render(f, plan).Pens;
        Assert.Empty(Solids(pens));
        Assert.Contains(pens, p => p.Layer == PenLayer.Fill && p.Fill == Yellow);
        Assert.Contains(pens, p => p.Layer == PenLayer.Hatch && p.Stroke == "#000000" && p.Segments.Count > 0);
    }

    [Fact]
    public void A_solid_hatch_takes_the_material_s_hatch_colour_over_its_fill_and_its_opacity()
    {
        // Decision 678: the hatch's own colour wins over the fill a solid is otherwise drawn in, at the hatch's opacity.
        var (f, _) = InsulatedWall();
        Graphics(f, Material(f, "Mineral wool"), "section", new JsonObject { ["hatchColor"] = "#ff8800", ["hatchOpacity"] = 50 });
        var plan = (string)f.Run("view.create", new JsonObject { ["kind"] = "plan", ["storeyId"] = f.Storey })!["id"]!;
        Assert.Equal(["#ff880080"], Solids(Render(f, plan).Pens));
        // Halftone alone on a solid with a fill: the fill washed halfway to white.
        Graphics(f, Material(f, "Mineral wool"), "section", new JsonObject { ["hatchColor"] = null, ["hatchOpacity"] = null, ["halftone"] = true });
        Assert.Equal([HexColor.Mix(Yellow, 0.5)], Solids(Render(f, plan).Pens));
    }

    // Forum topic 581 (decision 4304): a fill the view gives wins over the material's hatch colour on a solid pattern.

    static void Category(Fixture f, string view, JsonObject value) => f.Run("view.graphics", new JsonObject { ["id"] = view, ["category"] = "walls", ["value"] = value });

    static string Filter(Fixture f, string wall)
    {
        f.Run("element.setParam", new JsonObject { ["id"] = wall, ["pset"] = "Pset_WallCommon", ["name"] = "LoadBearing", ["value"] = true });
        return (string)f.Run("viewFilter.create", new JsonObject
        {
            ["name"] = "Load-bearing",
            ["rules"] = new JsonArray(new JsonObject { ["field"] = "param", ["name"] = "LoadBearing", ["op"] = "equals", ["value"] = "yes" }),
        })!["id"]!;
    }

    static void Rows(Fixture f, string view, params JsonObject[] rows) =>
        f.Run("view.graphics", new JsonObject { ["id"] = view, ["filters"] = new JsonArray(rows.Select(r => (JsonNode)r).ToArray()) });

    [Fact]
    public void The_category_s_fill_wins_over_the_material_s_hatch_colour_on_a_solid_cut_hatch()
    {
        var (f, _) = InsulatedWall();
        Graphics(f, Material(f, "Mineral wool"), "section", new JsonObject { ["hatchColor"] = "#ff8800" });
        var plan = (string)f.Run("view.create", new JsonObject { ["kind"] = "plan", ["storeyId"] = f.Storey })!["id"]!;
        Category(f, plan, new JsonObject { ["fillColor"] = "#ff0000", ["cutHatch"] = "SOLID" });
        // Before the fix the wool stayed in its hatch colour over the category's red.
        Assert.Equal(["#ff0000"], Solids(Render(f, plan).Pens).Distinct());
        // With halftone on the material, the category's red washed as its own colour was.
        Graphics(f, Material(f, "Mineral wool"), "section", new JsonObject { ["halftone"] = true });
        Assert.Contains(HexColor.Mix("#ff0000", 0.5), Solids(Render(f, plan).Pens));
    }

    [Fact]
    public void Without_a_fill_from_the_view_the_material_s_hatch_colour_still_wins()
    {
        var (f, _) = InsulatedWall();
        Graphics(f, Material(f, "Mineral wool"), "section", new JsonObject { ["hatchColor"] = "#ff8800" });
        var plan = (string)f.Run("view.create", new JsonObject { ["kind"] = "plan", ["storeyId"] = f.Storey })!["id"]!;
        Assert.Equal(["#ff8800"], Solids(Render(f, plan).Pens));
        Category(f, plan, new JsonObject { ["cutHatch"] = "SOLID" });
        Assert.Contains("#ff8800", Solids(Render(f, plan).Pens));
    }

    [Fact]
    public void A_filter_s_fill_wins_over_the_material_s_hatch_colour_and_a_filter_s_hatch_colour_over_the_category_s_fill()
    {
        var (f, wall) = InsulatedWall();
        Graphics(f, Material(f, "Mineral wool"), "section", new JsonObject { ["hatchColor"] = "#ff8800" });
        var plan = (string)f.Run("view.create", new JsonObject { ["kind"] = "plan", ["storeyId"] = f.Storey })!["id"]!;
        var lb = Filter(f, wall);
        Rows(f, plan, new JsonObject { ["id"] = lb, ["cutHatch"] = "SOLID", ["cutFill"] = "#0000ff" });
        Assert.Equal(["#0000ff"], Solids(Render(f, plan).Pens).Distinct());
        // A filter's own hatch colour stays over the category's fill and its own.
        Category(f, plan, new JsonObject { ["fillColor"] = "#ff0000", ["cutHatch"] = "SOLID" });
        Rows(f, plan, new JsonObject { ["id"] = lb, ["hatchColor"] = "#00ff00" });
        Assert.Equal(["#00ff00"], Solids(Render(f, plan).Pens).Distinct());
        Rows(f, plan, new JsonObject { ["id"] = lb, ["cutFill"] = "#0000ff", ["hatchColor"] = "#00ff00" });
        Assert.Equal(["#00ff00"], Solids(Render(f, plan).Pens).Distinct());
    }

    [Fact]
    public void A_subcategory_s_own_fill_wins_over_the_material_s_hatch_colour_and_over_the_category_s()
    {
        var (f, _) = InsulatedWall();
        var wool = Material(f, "Mineral wool");
        f.Run("material.update", new JsonObject { ["id"] = wool, ["category"] = "Insulation" });
        Graphics(f, wool, "section", new JsonObject { ["hatchColor"] = "#ff8800" });
        var plan = (string)f.Run("view.create", new JsonObject { ["kind"] = "plan", ["storeyId"] = f.Storey })!["id"]!;
        Category(f, plan, new JsonObject { ["fillColor"] = "#ff0000", ["cutHatch"] = "SOLID" });
        f.Run("view.graphics", new JsonObject { ["id"] = plan, ["category"] = "walls", ["sub"] = "insulation", ["value"] = new JsonObject { ["fillColor"] = "#00ff00" } });
        var solids = Solids(Render(f, plan).Pens);
        Assert.Contains("#00ff00", solids);
        Assert.Contains("#ff0000", solids);
        Assert.DoesNotContain("#ff8800", solids);
    }

    [Fact]
    public void An_elevation_s_solid_surface_takes_a_filter_s_fill_over_the_material_s_hatch_colour()
    {
        var f = new Fixture();
        var type = f.Type("Rendered", ("Render", 0.02, false), ("Concrete", 0.2, true), ("Render", 0.02, false));
        var wall = f.Wall(0, 0, 5, 0, type);
        Graphics(f, Material(f, "Render"), "elevation", new JsonObject { ["hatch"] = "SOLID", ["fill"] = Yellow, ["hatchColor"] = "#ff8800" });
        var view = (string)f.Run("view.create", new JsonObject { ["kind"] = "elevation", ["direction"] = "south" })!["id"]!;
        Assert.Equal(["#ff8800"], Solids(Render(f, view).Pens, SurfaceHatches.Layer));
        var lb = Filter(f, wall);
        Rows(f, view, new JsonObject { ["id"] = lb, ["surfaceFill"] = "#0000ff" });
        Assert.Equal(["#0000ff"], Solids(Render(f, view).Pens, SurfaceHatches.Layer));
    }

    [Fact]
    public void The_one_solid_rule_puts_the_view_s_fill_over_the_material_s_hatch_colour_and_not_over_the_view_s()
    {
        var coloured = new ResolvedMaterial("Steel", "SOLID", 1, "#aabbcc", null, false, false, null, "own") { HatchColor = "#ff8800" };
        Assert.Equal("#ff8800", SolidFill.Of(coloured, coloured.Fill));
        Assert.Equal("#ff0000", SolidFill.Of(coloured, coloured.Fill, viewFill: "#ff0000"));
        Assert.Equal("#ff8800", SolidFill.Of(coloured with { ViewHatchColor = true }, coloured.Fill, viewFill: "#ff0000"));
        Assert.Equal(HexColor.Mix("#ff0000", 0.5), SolidFill.Of(coloured with { Halftone = true }, coloured.Fill, viewFill: "#ff0000"));
        Assert.Equal("#ff000080", SolidFill.Of(coloured with { HatchOpacity = 50 }, coloured.Fill, viewFill: "#ff0000"));
        // A background hatch's colour gives way the same.
        var bg = coloured with { HatchColor = null, Background = new BackgroundHatch("SOLID", HatchColor: "#112233") };
        Assert.Equal("#112233", SolidFill.Of(bg, bg.Fill, background: true));
        Assert.Equal("#ff0000", SolidFill.Of(bg, bg.Fill, background: true, viewFill: "#ff0000"));
        // No look at all: the view's fill, else the fill, else ink.
        Assert.Equal("#ff0000", ResolvedMaterial.SolidInk(null, "#ff0000", "#aabbcc", SolidFill.Ink));
        Assert.Equal("#aabbcc", ResolvedMaterial.SolidInk(null, null, "#aabbcc", SolidFill.Ink));
    }
}
