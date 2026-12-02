using System.Text.Json.Nodes;
using Lapin.Archicad;

namespace Lapin.Engine.Tests;

/// <summary>
/// What Tapir sends that the connector read wrongly, measured on Archicad 25 build 5010 with Tapir 2.0.2 (Windows, a real project
/// of 760 elements, 02.12.2026): a member with no value, the floor plan polygons beside the details, composites with several cores.
/// </summary>
public sealed class ArchicadTapirAnswersTests
{
    [Fact]
    public void A_member_Tapir_leaves_without_a_value_reads_as_null_and_the_rest_of_the_answer_is_kept()
    {
        // As GetDetailsOfElements wrote it for complex-profile beams: "width":,"height":, (a number it cannot write).
        const string text = """{"succeeded":true,"result":{"holes":[],"width":,"height":,"name":"a: ,b","nested":{"w": },"list":[1,2]}}""";
        var o = JsonNode.Parse(HttpTransport.FillEmptyValues(text))!.AsObject();
        var result = o["result"]!.AsObject();
        Assert.True(result.ContainsKey("width"));
        Assert.Null(result["width"]);
        Assert.Null(result["height"]);
        Assert.Equal("a: ,b", (string?)result["name"]);
        Assert.Null(result["nested"]!["w"]);
        Assert.Equal(2, result["list"]!.AsArray().Count);

        const string fine = """{"a":1,"b":"x:,","c":[{"d":"\":,"}]}""";
        Assert.Same(fine, HttpTransport.FillEmptyValues(fine));
    }

    [Fact]
    public void A_composite_with_several_core_skins_keeps_one_core_the_thickest()
    {
        // A floor whose screed and slab are both core skins in Archicad: a Lapin type has one core.
        var skins = new List<ArchicadSkin> { new(0.05, "Screed", true), new(0.2, "Concrete", true), new(0.02, "Finish", false) };
        var one = ArchicadForeign.OneCore(skins);
        Assert.Equal([false, true, false], one.Select(s => s.Core));
        Assert.Equal(skins.Select(s => (s.Material, s.Thickness)), one.Select(s => (s.Material, s.Thickness)));

        var single = new List<ArchicadSkin> { new(0.1, "Brick", true), new(0.02, "Plaster", false) };
        Assert.Same(single, ArchicadForeign.OneCore(single));
    }

    [Fact]
    public void The_floor_plan_polygons_Tapir_writes_beside_the_details_reach_the_wall()
    {
        // fixtures/gdl-joinery, recorded from Tapir: "floorPlanPolygons" is on the element, beside "details", not in them.
        var a = ArchicadAnswers.Load("gdl-joinery");
        var model = ArchicadRead.Read(new ArchicadClient(a.Transport(), ArchicadClient.FirstPort));
        var walls = model.Elements.Where(e => e.Type == "Wall").ToList();
        Assert.NotEmpty(walls);
        Assert.Contains(walls, w => w.Details["floorPlanPolygons"] is JsonArray { Count: > 0 });
    }
}
