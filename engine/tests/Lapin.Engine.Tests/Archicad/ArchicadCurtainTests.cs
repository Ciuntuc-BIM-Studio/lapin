using System.Text.Json.Nodes;
using Lapin.Archicad;
using Lapin.Architecture;
using Lapin.Furniture;
using Lapin.Model;
using Lapin.Platform;
using Lapin.Structure;
using Xunit.Abstractions;

namespace Lapin.Engine.Tests;

/// <summary>
/// Archicad's curtain walls as Lapin's (docs/plan-bim-bridge.md AC3, decision 979; fixtures/curtain, recorded on 02.12.2026 from Archicad 29
/// through Tapir 2.0.1): a curtain wall 6 m long and 3 m high from (0, 8) to (6, 8), columns of 1.5 m, rows of 1 m and 2 m, Archicad's
/// default frames (boundary 100 × 300 mm, mullions 80 × 250, transoms 60 × 100 standing 10 mm off the panels) and 20 mm panels; with a stair (native, decision 981) and a railing, which stays a
/// reference, and the models of fixtures/objects.
/// </summary>
public sealed class ArchicadCurtainTests(ITestOutputHelper output)
{
    [Fact]
    public void A_curtain_wall_comes_in_native_with_its_grid_frames_and_panels()
    {
        var f = new Fixture(new ArchitectureModule(), new StructureModule(), new FurnitureModule(), new ArchicadModule(ArchicadAnswers.Load("curtain").Transport()));
        var r = (JsonObject)f.Run("archicad.receive", new JsonObject { ["port"] = ArchicadClient.FirstPort })!;
        var cw = Assert.Single(f.Model.OfClass(CurtainWalls.Class));
        Assert.Equal("native", (string?)((JsonObject)cw.Attrs[ArchicadReceive.Key]!)["recognition"]);
        var check = ((JsonArray)r["recognition"]!["fidelity"]!["elements"]!).OfType<JsonObject>().Last(c => (string?)c["id"] == cw.Id);
        output.WriteLine(check.ToJsonString());
        Assert.True((bool)check["pass"]!);
        Assert.True((double)check["boxMm"]! <= 1);
        Assert.Contains("measured by its parts", (string)check["reason"]!);
        // Its axis in the panels' plane (y 7.75), half a boundary frame past Archicad's ends; its base and top likewise.
        Assert.Equal("[-0.05,7.75]", cw.Attrs["start"]!.ToJsonString());
        Assert.Equal("[6.05,7.75]", cw.Attrs["end"]!.ToJsonString());
        Assert.Equal(3.1, cw.Num("height"), 6);
        Assert.Equal(-0.05, cw.Num("baseOffset"), 6);
        var spec = CurtainWalls.SpecOf(f.Model, cw);
        Assert.Equal([1.55, 3.05, 4.55], spec.U.Offsets!);
        Assert.Equal([1.05], spec.V.Offsets!);
        Assert.Equal((0.1, 0.3, 0.03), (spec.Boundary!.Value.Width, spec.Boundary.Value.Depth, spec.Boundary.Value.Engage));
        Assert.Equal((0.08, 0.25, 0.03), (spec.Mullion.Width, spec.Mullion.Depth, spec.Mullion.Engage));
        Assert.Equal((0.06, 0.1, 0.025), (spec.Transom.Width, spec.Transom.Depth, spec.Transom.Engage));
        // The frames stand into the building from the panels' plane as Archicad's: a boundary from 7.70 to 8.00, its centre 0.1 in.
        Assert.Equal(-0.1, spec.Boundary.Value.Offset, 6);
        Assert.Equal(0.02, spec.PanelThickness, 6);
        // The straight stair native too (decision 981, ArchicadStairTests); the railing stays Archicad's body.
        Assert.Equal("native", (string?)((JsonObject)f.Model.OfClass(IfcClass.Stair).Single().Attrs[ArchicadReceive.Key]!)["recognition"]);
    }
}
