using System.Text.Json.Nodes;
using Lapin.Archicad;
using Lapin.Architecture;
using Lapin.Architecture.Stairs;
using Lapin.Furniture;
using Lapin.Model;
using Lapin.Platform;
using Lapin.Structure;
using Xunit.Abstractions;

namespace Lapin.Engine.Tests;

/// <summary>
/// Archicad's stairs as Lapin's (docs/plan-bim-bridge.md AC3, decision 981, measured by its parts; fixtures/stair, recorded on 02.12.2026
/// from Archicad 29 through Tapir 2.0.1): a straight stair of 18 risers of 166.7 mm and treads of 280 mm, 1.2 m wide, 3 m high, from
/// (9, 8) along x, Archicad's default finish (25 mm treads on a 10 mm bed with a 15 mm nosing, 10 mm riser boards 10 mm off the concrete,
/// a last tread at the top) on a 150 mm monolithic slab.
/// </summary>
public sealed class ArchicadStairTests(ITestOutputHelper output)
{
    [Fact]
    public void A_straight_stair_comes_in_native_clad_as_Archicads()
    {
        var f = new Fixture(new ArchitectureModule(), new StructureModule(), new FurnitureModule(), new ArchicadModule(ArchicadAnswers.Load("stair").Transport()));
        var r = (JsonObject)f.Run("archicad.receive", new JsonObject { ["port"] = ArchicadClient.FirstPort })!;
        var stair = Assert.Single(f.Model.OfClass(IfcClass.Stair));
        var meta = (JsonObject)stair.Attrs[ArchicadReceive.Key]!;
        output.WriteLine($"{meta["recognition"]} {meta["why"]}");
        var check = ((JsonArray)r["recognition"]!["fidelity"]!["elements"]!).OfType<JsonObject>().LastOrDefault(c => (string?)c["id"] == stair.Id);
        output.WriteLine(check?.ToJsonString() ?? "no check");
        Assert.Equal("native", (string?)meta["recognition"]);
        Assert.True((bool)check!["pass"]!);
        Assert.True((double)check["boxMm"]! <= 1);
        var spec = StairSpec.From(f.Model.RelatingOf(stair.Id, IfcClass.RelDefinesByType)!.Attrs["spec"])!;
        Assert.Equal(new StairCladding(0.01, 0.01, 0.01, 0.015, true, 0.1, 0.005), spec.Finish.Clad! with { Foot = Math.Round(spec.Finish.Clad!.Foot, 4), FirstRiserSetBack = Math.Round(spec.Finish.Clad.FirstRiserSetBack, 4) });
        Assert.Equal(18, (int)stair.Num("risers"));
        Assert.Equal(0.28, stair.Num("tread"), 6);
    }
}
