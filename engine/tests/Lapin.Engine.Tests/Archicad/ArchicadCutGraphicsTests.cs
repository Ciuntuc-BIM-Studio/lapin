using System.Text.Json.Nodes;
using Lapin.Archicad;
using Lapin.Architecture;
using Lapin.Drafting;
using Lapin.Drawing;
using Lapin.Model;
using Lapin.Platform;
using Lapin.Structure;

namespace Lapin.Engine.Tests;

/// <summary>
/// Archicad's cut drawing carried into Lapin (in-app report #385, decisions 4720–4722): the building materials' cut fills and pens
/// become their materials' cut graphics, the composites' contour and separator lines their types' layer lines, and what the user
/// restyled in Lapin is kept on the next receive or Get latest. The demo fixtures (Archicad 29, Tapir 2.0.1) with Tapir's answers for
/// the fills, the pen sets and the line types in its schemas (GetAttributesByType, GetFills, GetPenTables).
/// </summary>
public sealed class ArchicadCutGraphicsTests
{
    const string Structural = "922C639B-9875-48DF-A3FC-E0A8AC5F2839", Cladding = "A24B0919-6AB3-4FCE-9E5E-AE20A8177F5E", Internal = "8CC72FC5-1C3D-4D5A-A61A-230C7A05C58A";
    const string WallComposite = "29EE690D-089C-4573-94C8-DEC75CFA0950", Wall1 = "0lUYYA0Qg_Jv6L5E_XGz4q";
    const string Solid = "28A7C677-9234-418F-9E4D-D10C22581DF6", Dashed = "6A1D2E3F-0000-4000-8000-00000000DA5D";
    const string ModelSet = "7E57AB1E-0000-4000-8000-000000000002";

    static JsonObject Ok(JsonObject r) => new() { ["succeeded"] = true, ["result"] = new JsonObject { ["addOnCommandResponse"] = r } };

    static JsonObject Id(string guid) => new() { ["guid"] = guid };

    static JsonObject Pen(int index, double r, double g, double b, double width) =>
        new() { ["index"] = index, ["color"] = new JsonObject { ["red"] = r, ["green"] = g, ["blue"] = b }, ["width"] = width, ["description"] = "" };

    static JsonObject Fill(string guid, int index, string name, string kind) => new() { ["attributeId"] = Id(guid), ["index"] = index, ["name"] = name, ["subType"] = kind };

    /// <summary>The demo with Tapir's answers for its fills (23 Brick, 24 Plaster, 25 a solid fill, 6 an empty one), two pen sets (the second active for model views) and the line types.</summary>
    static ArchicadAnswers Answers()
    {
        var a = ArchicadAnswers.Demo();
        var fills = new[] { Fill("F1110000-0000-4000-8000-000000000023", 23, "Brick", "Vector"), Fill("F1110000-0000-4000-8000-000000000024", 24, "Plaster", "Vector"),
            Fill("F1110000-0000-4000-8000-000000000025", 25, "Solid Fill", "Solid"), Fill("F1110000-0000-4000-8000-000000000006", 6, "Empty Fill", "Empty") };
        a.Answers["GetAttributesByType.Fill"] = [Ok(new JsonObject { ["attributes"] = new JsonArray([.. fills.Select(f => (JsonNode)new JsonObject { ["attributeId"] = f["attributeId"]!.DeepClone(), ["index"] = f["index"]!.DeepClone(), ["name"] = f["name"]!.DeepClone() })]) })];
        a.Answers["GetFills"] = [Ok(new JsonObject { ["fills"] = new JsonArray([.. fills.Select(f => (JsonNode)f)]) })];
        a.Answers["GetAttributesByType.PenTable"] = [Ok(new JsonObject { ["attributes"] = new JsonArray(
            new JsonObject { ["attributeId"] = Id("7E57AB1E-0000-4000-8000-000000000001"), ["index"] = 1, ["name"] = "01 Color Conceptual" },
            new JsonObject { ["attributeId"] = Id(ModelSet), ["index"] = 2, ["name"] = "Vistas 1:50 - Executivo" }) })];
        var green = new JsonArray([.. new[] { 5, 141, 160, 161, 180 }.Select(i => (JsonNode)Pen(i, 0, 1, 0, 2))]);
        a.Answers["GetPenTables"] = [Ok(new JsonObject { ["penTables"] = new JsonArray(
            new JsonObject { ["attributeId"] = Id("7E57AB1E-0000-4000-8000-000000000001"), ["index"] = 1, ["name"] = "01 Color Conceptual", ["isActiveForModel"] = false,
                ["pens"] = green },
            new JsonObject { ["attributeId"] = Id(ModelSet), ["index"] = 2, ["name"] = "Vistas 1:50 - Executivo", ["isActiveForModel"] = true,
                ["pens"] = new JsonArray(Pen(5, 1, 1, 0.8, 0.1), Pen(141, 0, 0, 0, 0.35), Pen(160, 1, 0, 0, 0.13), Pen(161, 0.5, 0.5, 0.5, 0.18), Pen(180, 0, 0, 1, 0.1)) }) })];
        a.Answers["GetAttributesByType.Line"] = [Ok(new JsonObject { ["attributes"] = new JsonArray(
            new JsonObject { ["attributeId"] = Id(Solid), ["index"] = 1, ["name"] = "Solid Line" },
            new JsonObject { ["attributeId"] = Id(Dashed), ["index"] = 4, ["name"] = "Dashed Line" }) })];
        // The wall's separator between its skins dashed; the cladding with a background pen; the slab's finish a solid fill.
        Composite(a, WallComposite)["separators"]![1]!["lineTypeId"]!["attributeId"]!["guid"] = Dashed;
        Material(a, Cladding)["cutFillBackgroundPen"] = 5;
        Material(a, Internal)["cutFillIndex"] = 25;
        return a;
    }

    static JsonObject Composite(ArchicadAnswers a, string guid) =>
        (JsonObject)a.List("GetComposites", "composites").First(c => (string?)c!["attributeId"]!["guid"] == guid)!;

    static JsonObject Material(ArchicadAnswers a, string guid) =>
        (JsonObject)a.List("GetBuildingMaterials", "buildingMaterials").First(c => (string?)c!["attributeId"]!["guid"] == guid)!;

    static JsonObject ModelPen(ArchicadAnswers a, int index) =>
        (JsonObject)a.List("GetPenTables", "penTables").OfType<JsonObject>().First(t => (string?)t["attributeId"]!["guid"] == ModelSet)["pens"]!.AsArray().First(p => (int)p!["index"]! == index)!;

    static (Fixture F, FakeArchicad A) Project(ArchicadAnswers answers, Action<Fixture>? before = null)
    {
        var fake = new FakeArchicad(answers);
        var f = new Fixture(new ArchitectureModule(), new StructureModule(), new DraftingModule(), new ArchicadModule(fake));
        before?.Invoke(f);
        return (f, fake);
    }

    static JsonObject Run(Fixture f, string command)
    {
        var a = new JsonObject { ["port"] = ArchicadClient.FirstPort };
        return (JsonObject)f.Run(command, a)!;
    }

    static Entity MaterialOf(Fixture f, string guid) => f.Model.OfClass(IfcClass.Material).Single(x => (string?)(x.Attrs[ArchicadTypes.TagKey] as JsonObject)?["guid"] == guid);

    static JsonObject? Section(Fixture f, string guid) => MaterialOf(f, guid).Attrs["section"] as JsonObject;

    static JsonObject J(string json) => (JsonObject)JsonNode.Parse(json)!;

    [Fact]
    public void A_building_materials_cut_fill_and_pens_become_its_materials_cut_graphics()
    {
        var (f, _) = Project(Answers());
        var r = Run(f, "archicad.receive");
        // Brick: the project's brick pattern, the foreground pen of the model pen set (pen 160: red, 0.13 mm), from the project's origin.
        Assert.True(JsonNode.DeepEquals(J("""{"hatch":"BRICK","hatchAlign":"view","hatchColor":"#ff0000","hatchWeight":0.13}"""), Section(f, Structural)), Section(f, Structural)?.ToJsonString());
        // Plaster: the gypsum pattern its word names, pen 180, its background pen's colour under it.
        Assert.True(JsonNode.DeepEquals(J("""{"hatch":"GYPSUM","hatchAlign":"view","hatchColor":"#0000ff","hatchWeight":0.1,"fill":"#ffffcc"}"""), Section(f, Cladding)), Section(f, Cladding)?.ToJsonString());
        // A solid fill: solid in its foreground pen's colour.
        Assert.True(JsonNode.DeepEquals(J("""{"hatch":"SOLID","hatchColor":"#0000ff"}"""), Section(f, Internal)), Section(f, Internal)?.ToJsonString());
        var look = r["types"]!["look"]!;
        // The roof's two building materials too.
        Assert.Equal(5, (int)look["materials"]!["styled"]!);
        Assert.Equal("Vistas 1:50 - Executivo", (string?)look["penSet"]);
        // The drawing resolves them: the wall's core drawn with the brick pattern in red.
        var core = MaterialGraphics.Resolve(MaterialOf(f, Structural), "section");
        Assert.Equal("BRICK", core.Hatch);
        Assert.Equal("#ff0000", core.HatchColor);
    }

    [Fact]
    public void A_composites_contour_and_separator_lines_become_its_types_layer_lines()
    {
        var (f, _) = Project(Answers());
        var r = Run(f, "archicad.receive");
        var type = f.Model.RelatingOf(Wall1, IfcClass.RelDefinesByType)!;
        var layers = LayerSets.LayersOf(f.Model, type.Id);
        Assert.Equal(2, layers.Count);
        // The finish: the outside contour (pen 161, solid) its cut line, the dashed separator (pen 141) against the core.
        Assert.True(JsonNode.DeepEquals(J("""{"cutLine":{"color":"#808080","weight":0.18,"lineType":"continuous"},"separatorLine":{"color":"#000000","weight":0.35,"lineType":"dashed"}}"""), layers[0].Graphics), layers[0].Graphics?.ToJsonString());
        // The core: the inside contour (pen 141, solid), the same separator.
        Assert.True(JsonNode.DeepEquals(J("""{"cutLine":{"color":"#000000","weight":0.35,"lineType":"continuous"},"separatorLine":{"color":"#000000","weight":0.35,"lineType":"dashed"}}"""), layers[1].Graphics), layers[1].Graphics?.ToJsonString());
        Assert.True((int)r["types"]!["look"]!["types"]!["styled"]! >= 2);  // the wall type and the slab's
        Assert.NotNull((string?)type.Attrs[ArchicadTypes.TagKey]![ArchicadGraphics.LinesKey]);
    }

    [Fact]
    public void Without_Archicads_fills_and_pens_nothing_is_written_as_before()
    {
        var (f, _) = Project(ArchicadAnswers.Demo());
        var r = Run(f, "archicad.receive");
        Assert.Null(Section(f, Structural));
        var type = f.Model.RelatingOf(Wall1, IfcClass.RelDefinesByType)!;
        Assert.All(LayerSets.LayersOf(f.Model, type.Id), l => Assert.Null(l.Graphics));
        Assert.Equal(0, (int)r["types"]!["look"]!["materials"]!["styled"]!);
    }

    [Fact]
    public void Fills_read_as_Archicad_names_them_an_empty_one_its_background_an_unknown_name_the_materials_own_hatch()
    {
        var look = new ArchicadCutLook(new Dictionary<string, JsonObject>(), new Dictionary<int, (string, string?)> { [6] = ("Empty Fill", "Empty"), [7] = ("Zebra 17", "Vector") },
            new Dictionary<int, (string, double)> { [1] = ("#112233", 0.25), [2] = ("#eeeeee", 0.1) }, "Set", new Dictionary<string, string>());
        string? None(string _) => null;
        var empty = ArchicadGraphics.Section(look, J("""{"cutFillIndex":6,"cutFillPen":1,"cutFillBackgroundPen":2}"""), None)!;
        Assert.True(empty.ContainsKey("hatch"));
        Assert.Null(empty["hatch"]);
        Assert.Equal("#eeeeee", (string?)empty["fill"]);
        // A fill whose name names no pattern: the hatch left to the material's name, the pens still Archicad's.
        var unknown = ArchicadGraphics.Section(look, J("""{"cutFillIndex":7,"cutFillPen":1,"cutFillBackgroundPen":-1,"cutFillOrientation":"FitToSkin"}"""), None)!;
        Assert.False(unknown.ContainsKey("hatch"));
        Assert.Equal("#112233", (string?)unknown["hatchColor"]);
        Assert.False(unknown.ContainsKey("fill"));
        // Fit to skin lays the pattern along the layer.
        var fit = ArchicadGraphics.Section(look, J("""{"cutFillIndex":7,"cutFillPen":1,"cutFillOrientation":"FitToSkin"}"""), _ => "BRICK")!;
        Assert.Equal("layer", (string?)fit["hatchAlign"]);
        // Nothing Archicad gave: nothing.
        Assert.Null(ArchicadGraphics.Section(ArchicadCutLook.None, J("""{"cutFillIndex":7,"cutFillPen":1}"""), None));
    }

    [Fact]
    public void A_material_restyled_in_Lapin_keeps_its_graphics_on_the_next_receive_an_untouched_one_follows_Archicad()
    {
        var answers = Answers();
        var (f, fake) = Project(answers);
        Run(f, "archicad.receive");
        // The user restyles the structural material.
        f.Run("material.update", new JsonObject { ["id"] = MaterialOf(f, Structural).Id, ["section"] = new JsonObject { ["hatch"] = "STEEL" } });
        // In Archicad: pens 160 and 180 change colour.
        ModelPen(fake.Answers, 160)["color"] = new JsonObject { ["red"] = 0.0, ["green"] = 1.0, ["blue"] = 0.0 };
        ModelPen(fake.Answers, 180)["color"] = new JsonObject { ["red"] = 1.0, ["green"] = 0.0, ["blue"] = 1.0 };
        var r = Run(f, "archicad.receive");
        Assert.Equal("STEEL", (string?)Section(f, Structural)!["hatch"]);
        // The user's change, not Archicad's new pen colour (green).
        Assert.Equal("#ff0000", (string?)Section(f, Structural)!["hatchColor"]);
        Assert.Equal("#ff00ff", (string?)Section(f, Cladding)!["hatchColor"]);
        Assert.Equal(1, (int)r["types"]!["look"]!["materials"]!["kept"]!);
        // Reset in Lapin: the next receive styles it from Archicad again.
        f.Run("material.reset", new JsonObject { ["id"] = MaterialOf(f, Structural).Id });
        Run(f, "archicad.receive");
        Assert.Equal("#00ff00", (string?)Section(f, Structural)!["hatchColor"]);
    }

    [Fact]
    public void Get_latest_restyles_a_material_whose_fill_changed_in_Archicad_with_no_element_changed()
    {
        var (f, fake) = Project(Answers());
        Run(f, "archicad.receive");
        Material(fake.Answers, Cladding)["cutFillIndex"] = 23;
        var r = Run(f, "archicad.update");
        Assert.Equal("BRICK", (string?)Section(f, Cladding)!["hatch"]);
        Assert.Equal(1, (int)r["types"]!["look"]!["materials"]!["styled"]!);
    }

    [Fact]
    public void A_material_the_project_had_styled_before_the_first_receive_is_left_as_it_is()
    {
        var (f, _) = Project(Answers(), f =>
            f.Run("material.create", new JsonObject { ["name"] = "GENERIC - STRUCTURAL", ["section"] = new JsonObject { ["hatch"] = "CONCRETE" } }));
        var r = Run(f, "archicad.receive");
        Assert.True(JsonNode.DeepEquals(J("""{"hatch":"CONCRETE"}"""), Section(f, Structural)), Section(f, Structural)?.ToJsonString());
        Assert.Equal(1, (int)r["types"]!["look"]!["materials"]!["kept"]!);
    }

    [Fact]
    public void A_types_layer_lines_restyled_in_Lapin_stay_when_its_composite_changes_in_Archicad()
    {
        var (f, fake) = Project(Answers());
        Run(f, "archicad.receive");
        var type = f.Model.RelatingOf(Wall1, IfcClass.RelDefinesByType)!;
        var layers = LayerSets.LayersOf(f.Model, type.Id);
        f.Run("architecture.updateWallType", new JsonObject
        {
            ["id"] = type.Id,
            ["layers"] = new JsonArray(
                new JsonObject { ["material"] = f.Model.Get(layers[0].Material)!.Name, ["thickness"] = 0.05, ["graphics"] = new JsonObject { ["cutLine"] = new JsonObject { ["weight"] = 0.7 } } },
                new JsonObject { ["material"] = f.Model.Get(layers[1].Material)!.Name, ["thickness"] = 0.25, ["core"] = true }),
        });
        // In Archicad: the composite's inside contour drawn with pen 160.
        Composite(fake.Answers, WallComposite)["separators"]![2]!["linePen"] = 160;
        Run(f, "archicad.update");
        var now = LayerSets.LayersOf(f.Model, type.Id);
        Assert.Equal(0.7, (double)now[0].Graphics!["cutLine"]!["weight"]!);
        Assert.Null(now[1].Graphics);

        // An untouched type follows Archicad: a fresh project takes pen 160 for the inside contour.
        var (g, _) = Project(fake.Answers);
        Run(g, "archicad.receive");
        var other = LayerSets.LayersOf(g.Model, g.Model.RelatingOf(Wall1, IfcClass.RelDefinesByType)!.Id);
        Assert.Equal("#ff0000", (string?)other[1].Graphics!["cutLine"]!["color"]);
    }

    [Fact]
    public void A_changed_composite_untouched_in_Lapin_takes_its_new_lines()
    {
        var (f, fake) = Project(Answers());
        Run(f, "archicad.receive");
        var type = f.Model.RelatingOf(Wall1, IfcClass.RelDefinesByType)!;
        Composite(fake.Answers, WallComposite)["separators"]![2]!["linePen"] = 160;
        Run(f, "archicad.update");
        var now = LayerSets.LayersOf(f.Model, type.Id);
        Assert.Equal("#ff0000", (string?)now[1].Graphics!["cutLine"]!["color"]);
        Assert.Equal(0.13, (double)now[1].Graphics!["cutLine"]!["weight"]!);
    }
}
