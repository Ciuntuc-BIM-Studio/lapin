using System.Text.Json.Nodes;
using Lapin.Archicad;
using Lapin.Architecture;
using Lapin.Furniture;
using Lapin.Geometry;
using Lapin.Model;
using Lapin.Platform;
using Lapin.Structure;
using Xunit.Abstractions;

namespace Lapin.Engine.Tests;

/// <summary>
/// Archicad's objects as Lapin's own furniture (docs/plan-bim-bridge.md AC2, decision 975; fixtures/objects, recorded on 02.12.2026 from
/// Archicad 29 through Tapir 2.0.1): two Armchair 01 turned 30°, two Dining Table 01 (one turned 90°), a third 1.6 m long, a Wardrobe 01
/// turned 180°, a Bed 01 turned 90°, a Bathtub Free-standing; with the walls, doors and windows of fixtures/gdl-joinery.
/// </summary>
public sealed class ArchicadObjectTests(ITestOutputHelper output)
{
    static (Fixture F, JsonObject R) Receive()
    {
        var f = new Fixture(new ArchitectureModule(), new StructureModule(), new FurnitureModule(), new ArchicadModule(ArchicadAnswers.Load("objects").Transport()));
        return (f, (JsonObject)f.Run("archicad.receive", new JsonObject { ["port"] = ArchicadClient.FirstPort })!);
    }

    [Fact]
    public void Objects_come_in_as_furniture_of_their_own_models_shared_by_shape()
    {
        var (f, r) = Receive();
        var pieces = f.Model.OfClass(FurnitureModule.Class).ToList();
        Assert.Equal(8, pieces.Count);
        var checks = ((JsonArray)r["recognition"]!["fidelity"]!["elements"]!).OfType<JsonObject>().GroupBy(c => (string)c["id"]!).ToDictionary(g => g.Key, g => g.Last());
        foreach (var p in pieces)
        {
            var c = checks[p.Id];
            output.WriteLine($"{p.Name} {f.Model.RelatingOf(p.Id, IfcClass.RelDefinesByType)!.Name} at {p.Attrs["at"]!.ToJsonString()} {p.Num("rotation")}°: {c.ToJsonString()}");
            Assert.Equal("native", (string?)((JsonObject)p.Attrs[ArchicadReceive.Key]!)["recognition"]);
            // Archicad's body exactly: its place, turn and height, its volume.
            Assert.True((bool)c["pass"]!, c.ToJsonString());
            // Archicad's furniture bodies are open meshes, so the gate says no percentage (an open mesh's volume is no measure of it):
            // its box, outline and place decide; the volumes as summed stay within 1 % (a bathtub's 0.85 %, its tiny triangles).
            Assert.InRange((double)c["nativeM3"]! / (double)c["fileM3"]!, 0.99, 1.01);
            Assert.True((double)c["boxMm"]! <= 0.01, c.ToJsonString());
            Assert.Equal("IfcFurnishingElement", p.Str("exportAs"));
        }
        // One model and one type per shape: the two armchairs one, the two equal tables one (one of them turned), the long table its own.
        Assert.Equal(6, f.Model.OfClass(UserModels.Class).Count());
        Assert.Equal(6, f.Model.OfClass(FurnitureModule.TypeClass).Count());
        var tables = pieces.Where(p => f.Model.RelatingOf(p.Id, IfcClass.RelDefinesByType)!.Name.StartsWith("Dining Table 01")).ToList();
        Assert.Equal(3, tables.Count);
        Assert.Equal(2, tables.Select(t => f.Model.RelatingOf(t.Id, IfcClass.RelDefinesByType)!.Id).Distinct().Count());
        // GlobalIds kept: the piece is the element Archicad's IFC export names so.
        Assert.All(pieces, p => Assert.Equal(22, p.Id.Length));
    }

    [Fact]
    public void Without_a_furniture_module_objects_stay_references()
    {
        var f = new Fixture(new ArchitectureModule(), new StructureModule(), new ArchicadModule(ArchicadAnswers.Load("objects").Transport()));
        f.Run("archicad.receive", new JsonObject { ["port"] = ArchicadClient.FirstPort });
        Assert.Empty(f.Model.OfClass(FurnitureModule.Class));
        Assert.Equal(8, f.Model.Entities.Count(e => e.Attrs[ArchicadReceive.Key] is JsonObject m && (string?)m["type"] == "Object" && (string?)m["recognition"] == "reference"));
    }

    /// <summary>
    /// A lamp is a library part as an object is (AC6, Hillside House's 44 lamps): Lapin's furniture of a model of its body, exported as
    /// IFC4's IfcLightFixture where Archicad gives IFC2x3's IfcFlowTerminal of an IfcLightFixtureType. Made here of the fixture's bed.
    /// </summary>
    [Fact]
    public void A_lamp_comes_in_as_furniture_exported_as_a_light_fixture()
    {
        var answers = ArchicadAnswers.Load("objects");
        var bed = answers.Details.OfType<JsonObject>().First(d => (string?)d["details"]?["libPart"]?["name"] is { } n && n.StartsWith("Bed", StringComparison.Ordinal));
        bed["type"] = "Lamp";
        var guid = (string)answers.All[answers.Details.IndexOf(bed)]!["elementId"]!["guid"]!;
        var ifcType = (JsonObject)answers.List("GetIFCTypeOfElements", "elementIFCTypes")[answers.KeepIndex(guid)]!;
        ifcType["ifcType"] = "IfcFlowTerminal";
        ifcType["typeObjectIFCType"] = "IfcLightFixtureType";
        var f = new Fixture(new ArchitectureModule(), new StructureModule(), new FurnitureModule(), new ArchicadModule(answers.Transport()));
        f.Run("archicad.receive", new JsonObject { ["port"] = ArchicadClient.FirstPort });
        var lamp = f.Model.Entities.Single(e => e.Attrs[ArchicadReceive.Key] is JsonObject m && (string?)m["guid"] == guid);
        Assert.Equal(FurnitureModule.Class, lamp.Class);
        Assert.Equal("native", (string?)((JsonObject)lamp.Attrs[ArchicadReceive.Key]!)["recognition"]);
        Assert.Equal("IfcLightFixture", lamp.Str("exportAs"));
        Assert.Equal(8, f.Model.OfClass(FurnitureModule.Class).Count());
    }
}
