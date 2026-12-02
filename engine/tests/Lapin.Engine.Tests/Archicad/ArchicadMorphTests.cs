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
/// at (24, 0); MORPH-VASE, a vase turned in 72 facets (radii 0.3, 0.4, 0.25, 0.3 m at 0, 0.3, 0.7, 1 m) at (28, 0); MORPH-CONE, a cone of
/// 0.5 m radius and 1.2 m high turned in only 12 facets at (28, 4); MORPH-SLOPED, a 0.3 × 0.2 m bar 3 m long rising at 30° at (16, 8);
/// MORPH-PRISM, a triangular prism lying along y at (20, 8); MORPH-TAPER, a 1 × 1 m foot narrowing to 0.6 × 0.6 m at 0.5 m at (24, 8).
/// </summary>
public sealed class ArchicadMorphTests(ITestOutputHelper output)
{
    [Fact]
    public void Morphs_come_in_as_Studio_solids_a_plain_box_as_Studios_box()
    {
        var f = new Fixture(new ArchitectureModule(), new StructureModule(), new FurnitureModule(), new Lapin.Drafting.DraftingModule(), new StudioModule(), new ArchicadModule(ArchicadAnswers.Load("morph").Transport()));
        var r = (JsonObject)f.Run("archicad.receive", new JsonObject { ["port"] = ArchicadClient.FirstPort })!;
        var checks = ((JsonArray)r["recognition"]!["fidelity"]!["elements"]!).OfType<JsonObject>().ToList();
        Entity Morph(string name, bool native = true)
        {
            var e = f.Model.Entities.Single(x => x.Name == name);
            var meta = (JsonObject)e.Attrs[ArchicadReceive.Key]!;
            var check = checks.LastOrDefault(c => (string?)c["id"] == e.Id);
            output.WriteLine($"{name}: {e.Class} {e.Str("operation")} {e.Str("shape")} {meta["recognition"]} {meta["why"]} {check?.ToJsonString()}");
            Assert.Equal(native ? "native" : "reference", (string?)meta["recognition"]);
            if (native) Assert.True((bool)check!["pass"]!);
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
        // An upright extrusion (decisions 986, 992): Studio's, its outline and holes sketched on a level plane of their own, not on the
        // storey's plan, nor in a plan view, which would stand for the storey's floor plan.
        var l = Morph("MORPH-L");
        Assert.Equal("extrude", l.Str("operation"));
        Assert.Equal(1.0, l.Num("depth"), 9);
        var profile = f.Model.Get(l.Str("profile")!)!;
        Assert.Equal("profile", profile.Str("role"));
        var sketches = f.Model.Get(profile.Str("viewId")!)!;
        Assert.Equal(f.Model.Get(Spatial.StoreyOf(f.Model, l.Id)!.Id)!.Id, sketches.Str(ForeignSolids.SketchesKey));
        Assert.Equal(RefPlanes.Kind, sketches.Str("kind"));
        Assert.DoesNotContain(f.Model.OfClass(Views.Class), v => v.Str("kind") == "plan" && v.Str(ForeignSolids.SketchesKey) != null);
        Assert.Equal(6, ((JsonArray)profile.Attrs["shape"]!["pts"]!).Count);
        var ring = Morph("MORPH-RING");
        Assert.Equal("extrude", ring.Str("operation"));
        Assert.Equal(profile.Str("viewId"), f.Model.Get(ring.Str("profile")!)!.Str("viewId"));
        Assert.Single(f.Model.OfClass(IfcClass.Annotation), a => a.Str("role") == "hole");
        Assert.Equal("body", Morph("MORPH-TET").Str("operation"));
        // Turned about an upright axis (decision 987): Studio's revolution, its profile and axis on a plane through the axis; Lapin's
        // chords and the vase's 72 facets two facetings of one turn, measured as a curved wall's.
        var vase = Morph("MORPH-VASE");
        Assert.Equal("revolve", vase.Str("operation"));
        var vp = f.Model.Get(vase.Str("profile")!)!;
        Assert.Equal(RefPlanes.Kind, f.Model.Get(vp.Str("viewId")!)!.Str("kind"));
        Assert.Equal(vp.Str("viewId"), f.Model.Get(vase.Str("guide")!)!.Str("viewId"));
        // A cone of 12 facets is not the cone Lapin turns (4.5 % less): it stays Archicad's body, and its sketch goes with it.
        var cone = Morph("MORPH-CONE", native: false);
        Assert.Contains("volume", (string?)((JsonObject)cone.Attrs[ArchicadReceive.Key]!)["why"]);
        // Extrusions along any direction, straight or tapered (decision 988): Studio's, sketched on a plane square to it.
        foreach (var name in new[] { "MORPH-SLOPED", "MORPH-PRISM" })
        {
            var bar = Morph(name);
            Assert.Equal("extrude", bar.Str("operation"));
            Assert.Equal(RefPlanes.Kind, f.Model.Get(f.Model.Get(bar.Str("profile")!)!.Str("viewId")!)!.Str("kind"));
        }
        Assert.Equal(3.0, Math.Abs(Morph("MORPH-SLOPED").Num("depth")), 6);
        var taper = Morph("MORPH-TAPER");
        Assert.Equal("extrude", taper.Str("operation"));
        Assert.Equal(Math.Atan(0.2 / 0.5) * 180 / Math.PI, taper.Num("taper"), 6);
        Assert.Equal(4, f.Model.OfClass(Views.Class).Count(v => v.Str(ForeignSolids.SketchesKey) != null));
        // Received again unchanged: the same solids and sketches, none drawn twice.
        var drawn = f.Model.OfClass(IfcClass.Annotation).Count(x => x.Str(ForeignMesh.SketchOfKey) != null);
        Assert.Equal(8, drawn);
        f.Run("archicad.receive", new JsonObject { ["port"] = ArchicadClient.FirstPort });
        Assert.Equal(drawn, f.Model.OfClass(IfcClass.Annotation).Count(x => x.Str(ForeignMesh.SketchOfKey) != null));
        Assert.Equal(4, f.Model.OfClass(Views.Class).Count(v => v.Str(ForeignSolids.SketchesKey) != null));
        var s = (JsonObject)f.Session.Query("archicad.survey", new JsonObject { ["port"] = ArchicadClient.FirstPort })!;
        Assert.Equal(10, (int)s["native"]!["morphs"]!);
    }
}
