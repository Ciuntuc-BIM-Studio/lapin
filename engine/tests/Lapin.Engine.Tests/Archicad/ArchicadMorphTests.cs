using System.Text.Json.Nodes;
using Lapin.Archicad;
using Lapin.Architecture;
using Lapin.Furniture;
using Lapin.Model;
using Lapin.Platform;
using Lapin.Structure;
using Lapin.Studio;
using Xunit.Abstractions;

namespace Lapin.Engine.Tests;

/// <summary>
/// Archicad's morphs as Studio solids (docs/plan-bim-bridge.md AC2, decision 985; fixtures/morph, recorded on 02.12.2026 from Archicad 29
/// through Tapir 2.0.1, the model of fixtures/stair with four morphs made by CreateMorphs): MORPH-BOX, a 2 × 1 × 0.5 m box at (16, 0);
/// MORPH-TURNED, a 1.2 × 0.6 × 0.9 m box turned 30° at (20, 0), 0.3 m up; MORPH-L, an L 2 × 2 m, its legs 0.5 m wide, 1 m high,
/// at (16, 4); MORPH-TET, a tetrahedron of 1.5 m at (20, 4); MORPH-RING, a 1.5 m square ring with a 0.5 m square hole, 0.8 m high,
/// at (24, 0).
/// </summary>
public sealed class ArchicadMorphTests(ITestOutputHelper output)
{
    [Fact]
    public void Morphs_come_in_as_Studio_solids_a_plain_box_as_Studios_box()
    {
        var f = new Fixture(new ArchitectureModule(), new StructureModule(), new FurnitureModule(), new Lapin.Drafting.DraftingModule(), new StudioModule(), new ArchicadModule(ArchicadAnswers.Load("morph").Transport()));
        var r = (JsonObject)f.Run("archicad.receive", new JsonObject { ["port"] = ArchicadClient.FirstPort })!;
        var checks = ((JsonArray)r["recognition"]!["fidelity"]!["elements"]!).OfType<JsonObject>().ToList();
        Entity Morph(string name)
        {
            var e = f.Model.Entities.Single(x => x.Name == name);
            var meta = (JsonObject)e.Attrs[ArchicadReceive.Key]!;
            var check = checks.LastOrDefault(c => (string?)c["id"] == e.Id);
            output.WriteLine($"{name}: {e.Class} {e.Str("operation")} {e.Str("shape")} {meta["recognition"]} {meta["why"]} {check?.ToJsonString()}");
            Assert.Equal("native", (string?)meta["recognition"]);
            Assert.True((bool)check!["pass"]!);
            return e;
        }
        var box = Morph("MORPH-BOX");
        Assert.Equal(("primitive", "box"), (box.Str("operation"), box.Str("shape")));
        Assert.Equal((2.0, 1.0, 0.5, 0.0), (box.Num("width"), box.Num("length"), box.Num("height"), box.Num("rotation")));
        var turned = Morph("MORPH-TURNED");
        Assert.Equal("box", turned.Str("shape"));
        Assert.Equal(30, turned.Num("rotation"), 6);
        Assert.Equal((1.2, 0.6, 0.9), (Math.Round(turned.Num("width"), 6), Math.Round(turned.Num("length"), 6), Math.Round(turned.Num("height"), 6)));
        Assert.Equal(0.3, (double)((JsonArray)turned.Attrs["at"]!)[2]!, 6);
        // An upright extrusion (decision 986): Studio's, its outline and holes sketched in a plan view of its own, not on the storey's plan.
        var l = Morph("MORPH-L");
        Assert.Equal("extrude", l.Str("operation"));
        Assert.Equal(1.0, l.Num("depth"), 9);
        var profile = f.Model.Get(l.Str("profile")!)!;
        Assert.Equal("profile", profile.Str("role"));
        var sketches = f.Model.Get(profile.Str("viewId")!)!;
        Assert.Equal(f.Model.Get(Spatial.StoreyOf(f.Model, l.Id)!.Id)!.Id, sketches.Str(ForeignSolids.SketchesKey));
        Assert.Equal(6, ((JsonArray)profile.Attrs["shape"]!["pts"]!).Count);
        var ring = Morph("MORPH-RING");
        Assert.Equal("extrude", ring.Str("operation"));
        Assert.Equal(profile.Str("viewId"), f.Model.Get(ring.Str("profile")!)!.Str("viewId"));
        Assert.Single(f.Model.OfClass(IfcClass.Annotation), a => a.Str("role") == "hole");
        Assert.Equal("body", Morph("MORPH-TET").Str("operation"));
        // Received again unchanged: the same solids and sketches, none drawn twice.
        var drawn = f.Model.OfClass(IfcClass.Annotation).Count(x => x.Str(ForeignMesh.SketchOfKey) != null);
        Assert.Equal(3, drawn);
        f.Run("archicad.receive", new JsonObject { ["port"] = ArchicadClient.FirstPort });
        Assert.Equal(drawn, f.Model.OfClass(IfcClass.Annotation).Count(x => x.Str(ForeignMesh.SketchOfKey) != null));
        Assert.Single(f.Model.OfClass(Views.Class), v => v.Str(ForeignSolids.SketchesKey) != null);
        var s = (JsonObject)f.Session.Query("archicad.survey", new JsonObject { ["port"] = ArchicadClient.FirstPort })!;
        Assert.Equal(5, (int)s["native"]!["morphs"]!);
    }
}
