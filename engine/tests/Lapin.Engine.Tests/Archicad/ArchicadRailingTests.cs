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
/// Archicad's railings as Lapin's (docs/plan-bim-bridge.md AC3, decision 982, measured by its parts; fixtures/stair, recorded on 02.12.2026
/// from Archicad 29 through Tapir 2.0.1): Archicad's default railing, 4 m from (9, 9) along x, 1.1 m high, 50 mm to the right of its line;
/// a 40 mm top rail, a 40 mm handrail on brackets 60 mm beside it, a 25 mm bottom rail, the rails running 200 mm past both ends, 40 mm
/// posts every metre, 40 mm balusters every 100 mm.
/// </summary>
public sealed class ArchicadRailingTests(ITestOutputHelper output)
{
    [Fact]
    public void A_straight_railing_comes_in_native_of_Archicads_parts()
    {
        var f = new Fixture(new ArchitectureModule(), new StructureModule(), new FurnitureModule(), new ArchicadModule(ArchicadAnswers.Load("stair").Transport()));
        var r = (JsonObject)f.Run("archicad.receive", new JsonObject { ["port"] = ArchicadClient.FirstPort })!;
        var railing = Assert.Single(f.Model.OfClass(Lapin.Architecture.Stairs.Railings.Class));
        var meta = (JsonObject)railing.Attrs[ArchicadReceive.Key]!;
        output.WriteLine($"{meta["recognition"]} {meta["why"]}");
        output.WriteLine(railing.Attrs["parts"]?.ToJsonString() ?? "no parts");
        var check = ((JsonArray)r["recognition"]!["fidelity"]!["elements"]!).OfType<JsonObject>().LastOrDefault(c => (string?)c["id"] == railing.Id);
        output.WriteLine(check?.ToJsonString() ?? "no check");
        Assert.Equal("native", (string?)meta["recognition"]);
        Assert.True((bool)check!["pass"]!);
        Assert.True((double)check["boxMm"]! <= 1);
        var parts = (JsonObject)railing.Attrs["parts"]!;
        Assert.Equal(0.06, (double)parts["hand"]!["offset"]!, 4);
        Assert.Equal(0.2, (double)parts["extension"]!, 4);
        Assert.Equal(1.0, (double)parts["posts"]!["spacing"]!, 4);
        Assert.Equal(0.1, (double)parts["balusters"]!["spacing"]!, 4);
        var s = (JsonObject)f.Session.Query("archicad.survey", new JsonObject { ["port"] = ArchicadClient.FirstPort })!;
        Assert.Equal(1, (int)s["native"]!["railings"]!);
    }
}
