using System.Text.Json.Nodes;
using Lapin.Architecture;
using Lapin.Geometry;
using Lapin.Ifc;
using Lapin.Model;
using Lapin.Platform;

namespace Lapin.Engine.Tests;

/// <summary>
/// Each layer wrapping at a wall's free ends (GitHub #333, decision 4740): a wrap's or a return's face may be both, so each face's
/// layers turn the end nested and meet the other face's, and a render and an insulation on both faces each close round the core in
/// a loop; a wall type's layers marked Wraps are the ones that turn (Revit's per-layer Wraps). The wall's outline, its volume, its
/// plan cut and its quantities follow from the layers; IFC carries the mark.
/// </summary>
public sealed class WallLayerWrapTests : IDisposable
{
    readonly string _dir = Directory.CreateTempSubdirectory("lapin-layer-wraps").FullName;
    public void Dispose() => Directory.Delete(_dir, true);

    const double Length = 5, Height = 3;
    // Render 10 mm, EPS 100 mm, brick 250 mm (core), and on the other face plaster 15 mm (ETICS), or EPS and render again (symmetric).
    const double Render = 0.01, Eps = 0.1, Brick = 0.25, Plaster = 0.015;

    static JsonObject L(string material, double thickness, bool core = false, bool wraps = false)
    {
        var o = new JsonObject { ["material"] = material, ["thickness"] = thickness, ["core"] = core };
        if (wraps) o["wraps"] = true;
        return o;
    }

    static string Type(Fixture f, JsonArray layers, JsonObject? endShape = null)
    {
        var a = new JsonObject { ["name"] = "Wrapped " + layers.Count, ["layers"] = layers };
        if (endShape != null) a["endShape"] = endShape;
        return (string)f.Run("architecture.createWallType", a)!["id"]!;
    }

    static JsonArray Symmetric(bool marks = false) => [L("Render", Render, wraps: marks), L("EPS", Eps, wraps: marks), L("Brick", Brick, true), L("EPS", Eps, wraps: marks), L("Render", Render, wraps: marks)];
    static JsonArray Etics(bool renderMark = false, bool epsMark = false, bool plasterMark = false) =>
        [L("Render", Render, wraps: renderMark), L("EPS", Eps, wraps: epsMark), L("Brick", Brick, true), L("Plaster", Plaster, wraps: plasterMark)];

    static JsonObject Shape(string kind, string face, int? layers = null)
    {
        var o = new JsonObject { ["shape"] = kind, ["face"] = face };
        if (layers is { } n) o["layers"] = n;
        return o;
    }

    static List<GeometryPart> Parts(Fixture f, string id, string key) => f.Session.Geometry(id)!.Parts.Where(p => p.Key == key).ToList();
    static double Volume(Fixture f, string id, string key) => Parts(f, id, key).Sum(p => Measure.Volume(p.Solid));
    static double All(Fixture f, string id) => f.Session.Geometry(id)!.Parts.Sum(p => Measure.Volume(p.Solid));
    static List<Vec3> Vertices(Fixture f, string id, string key) => Parts(f, id, key).SelectMany(p => p.Solid.Vertices).ToList();
    static double Measured(Fixture f, string id, string key) => f.Session.Quantities(id).Single(q => q.Part == key).Quantities.Single(x => x.Name == "NetVolume").Value;
    static double PlanArea(Fixture f, string id) => f.Session.Geometry(id)!.Plan!.Where(p => p.Kind == "cut").Sum(p => Math.Abs(Polygon2.SignedArea(p.Points)));
    static IReadOnlyList<string> Problems(Fixture f, string id) => f.Session.Geometry(id)!.Diagnostics ?? [];

    [Fact]
    public void Both_faces_returned_close_the_render_and_the_insulation_round_the_core_in_loops()
    {
        var f = new Fixture();
        var wall = f.Wall(0, 0, Length, 0, Type(f, Symmetric(), Shape("return", "both")), height: Height);
        const double W = 2 * (Render + Eps) + Brick;
        Assert.Empty(Problems(f, wall));
        // The core stops 110 mm short of each end on both faces.
        var core = Vertices(f, wall, "layer:2");
        Assert.Equal(Render + Eps, core.Min(p => p.X), 6);
        Assert.Equal(Length - Render - Eps, core.Max(p => p.X), 6);
        Assert.Equal((Length - 2 * (Render + Eps)) * Brick * Height, Volume(f, wall, "layer:2"), 6);
        // Each face's render runs to the end and turns across it to the wall's middle, where the other face's render meets it.
        foreach (var key in new[] { "layer:0", "layer:4" })
        {
            Assert.Equal(0, Vertices(f, wall, key).Min(p => p.X), 6);
            Assert.Equal((Length * Render + 2 * Render * (W / 2 - Render)) * Height, Volume(f, wall, key), 6);
        }
        foreach (var key in new[] { "layer:1", "layer:3" })
        {
            Assert.Equal(Render, Vertices(f, wall, key).Min(p => p.X), 6);
            Assert.Equal(((Length - 2 * Render) * Eps + 2 * Eps * (W / 2 - Render - Eps)) * Height, Volume(f, wall, key), 6);
            Assert.Equal(Volume(f, wall, key), Measured(f, wall, key), 6);
        }
        // The two renders meet on the middle line: the first's cap reaches it from the R face, the last's from the L face.
        var y0 = Vertices(f, wall, "layer:0").Select(p => p.Y).ToList();
        var y4 = Vertices(f, wall, "layer:4").Select(p => p.Y).ToList();
        Assert.Equal(y0.Max(), y4.Min(), 6);
        // The wall's outline, volume and plan cut as before.
        Assert.Equal(Length * W * Height, All(f, wall), 6);
        Assert.Equal(Length * W, PlanArea(f, wall), 6);
    }

    [Fact]
    public void Both_faces_of_unequal_build_ups_meet_on_the_middle_and_the_core_steps_between_them()
    {
        var f = new Fixture();
        var wall = f.Wall(0, 0, Length, 0, Type(f, Etics(), Shape("return", "both")), height: Height);
        const double W = Render + Eps + Brick + Plaster;
        // R face: render and EPS turn (110 mm); L face: the plaster (15 mm). They meet on the brick's middle line.
        var core = Vertices(f, wall, "layer:2");
        Assert.Equal(Plaster, core.Min(p => p.X), 6);
        Assert.Equal((Length * Brick - 2 * (Render + Eps + Plaster) * Brick / 2) * Height, Volume(f, wall, "layer:2"), 6);
        Assert.Equal((Length * Plaster + 2 * Plaster * Brick / 2) * Height, Volume(f, wall, "layer:3"), 6);
        Assert.Equal((Length * Render + 2 * Render * (Eps + Brick / 2)) * Height, Volume(f, wall, "layer:0"), 6);
        Assert.Equal(((Length - 2 * Render) * Eps + 2 * Eps * Brick / 2) * Height, Volume(f, wall, "layer:1"), 6);
        Assert.Equal(Volume(f, wall, "layer:2"), Measured(f, wall, "layer:2"), 6);
        Assert.Equal(Length * W * Height, All(f, wall), 6);
        Assert.Equal(Length * W, PlanArea(f, wall), 6);
    }

    [Fact]
    public void Marked_layers_are_the_ones_that_turn_and_a_wrap_turns_every_marked_layer()
    {
        // Only the render marked: a return of every layer turns the render alone, and the EPS stops short as the core does.
        var f = new Fixture();
        var wall = f.Wall(0, 0, Length, 0, Type(f, Etics(renderMark: true), Shape("return", "first")), height: Height);
        Assert.Equal(Render, Vertices(f, wall, "layer:1").Min(p => p.X), 6);
        Assert.Equal(Render, Vertices(f, wall, "layer:2").Min(p => p.X), 6);
        // Render and EPS marked: a wrap (one layer, unmarked) turns both.
        var g = new Fixture();
        var both = g.Wall(0, 0, Length, 0, Type(g, Etics(renderMark: true, epsMark: true), Shape("wrap", "first")), height: Height);
        Assert.Equal(Render, Vertices(g, both, "layer:1").Min(p => p.X), 6);
        Assert.Equal(Render + Eps, Vertices(g, both, "layer:2").Min(p => p.X), 6);
        // A mark further in than an unmarked layer does not turn: the marks run from the face inwards.
        var h = new Fixture();
        var gap = h.Wall(0, 0, Length, 0, Type(h, Etics(epsMark: true), Shape("return", "first")), height: Height);
        Assert.Contains(Problems(h, gap), p => p.Contains("not marked to wrap"));
        Assert.Equal(0, Vertices(h, gap, "layer:2").Min(p => p.X), 6);
        // Both faces, the plaster marked too: each face's marked layers turn and meet.
        var k = new Fixture();
        var loop = k.Wall(0, 0, Length, 0, Type(k, Etics(renderMark: true, plasterMark: true), Shape("wrap", "both")), height: Height);
        Assert.Equal(Render, Vertices(k, loop, "layer:1").Min(p => p.X), 6);
        Assert.Equal(0, Vertices(k, loop, "layer:3").Min(p => p.X), 6);
        Assert.Equal(Length * (Render + Eps + Brick + Plaster) * Height, All(k, loop), 6);
    }

    [Fact]
    public void A_layers_mark_is_one_undo_step_and_travels_through_a_type_file_and_IFC()
    {
        var f = new Fixture();
        var type = Type(f, Etics(), Shape("return", "both"));
        var wall = f.Wall(0, 0, Length, 0, type, height: Height);
        var before = Volume(f, wall, "layer:1");
        f.Run("architecture.updateWallType", new JsonObject { ["id"] = type, ["layers"] = Etics(renderMark: true, plasterMark: true) });
        Assert.True(LayerSets.LayersOf(f.Model, type)[0].Wraps);
        Assert.Null(LayerSets.LayersOf(f.Model, type)[1].Wraps);
        // The EPS no longer turns.
        Assert.Equal(Render, Vertices(f, wall, "layer:1").Min(p => p.X), 6);
        f.Session.Undo();
        Assert.Equal(before, Volume(f, wall, "layer:1"), 9);
        f.Session.Redo();
        var ifc = Path.Combine(_dir, "wraps.ifc");
        IfcExport.Write(f.Session, ifc, null);
        Assert.Contains("'WrapsAtEnds'", File.ReadAllText(ifc));
        var b = new Fixture();
        IfcImport.Run(b.Session, ifc, null, out _);
        var backType = b.Model.OfClass(IfcClass.WallType).Single();
        Assert.Equal([true, null, null, true], LayerSets.LayersOf(b.Model, backType.Id).Select(l => l.Wraps).ToArray());
        var back = b.Model.OfClass(IfcClass.Wall).Single();
        Assert.Equal(All(f, wall), b.Session.Geometry(back.Id)!.Parts.Sum(p => Measure.Volume(p.Solid)), 4);
        Assert.Equal(WallEndShapes.Both, WallEndShapes.Of(b.Model, back, 0).Face);
    }

    /// <summary>
    /// Audit 28.12.2026: a wall's thickness typed on the wall takes the project's type of exactly that build-up. Two build-ups
    /// that differ only in which layers are marked to wrap are two types (as two that differ in a layer's declared R are, PR #247):
    /// the plain wall made 400 mm thick took the type made for the marked one, so its render turned its ends, unasked.
    /// </summary>
    [Fact]
    public void A_thickness_typed_on_a_wall_does_not_take_a_type_that_differs_in_its_layers_marks()
    {
        var f = new Fixture();
        var plain = Type(f, Etics(), Shape("return", "first"));
        var marked = (string)f.Run("architecture.createWallType", new JsonObject { ["name"] = "Marked", ["layers"] = Etics(renderMark: true), ["endShape"] = Shape("return", "first") })!["id"]!;
        var a = f.Wall(0, 0, Length, 0, marked, height: Height);
        var b = f.Wall(0, 5, Length, 5, plain, height: Height);
        f.Run("architecture.setWallThickness", new JsonObject { ["ids"] = new JsonArray(a), ["thickness"] = 0.4 });
        f.Run("architecture.setWallThickness", new JsonObject { ["ids"] = new JsonArray(b), ["thickness"] = 0.4 });
        var (ofA, ofB) = (Walls.TypeOf(f.Model, a)!, Walls.TypeOf(f.Model, b)!);
        Assert.True(LayerSets.LayersOf(f.Model, ofA.Id)[0].Wraps);
        Assert.NotEqual(ofA.Id, ofB.Id);
        Assert.All(LayerSets.LayersOf(f.Model, ofB.Id), l => Assert.Null(l.Wraps));
        // The plain wall's return still turns every layer up to its core: the EPS too.
        Assert.Equal(Render, Vertices(f, b, "layer:1").Min(p => p.X), 6);
        Assert.Equal(Render + Eps, Vertices(f, b, "layer:2").Min(p => p.X), 6);
    }

    /// <summary>The same for a layer that runs down to the floor below (extendDown): the wall whose render stops at its base keeps a type whose render does.</summary>
    [Fact]
    public void A_thickness_typed_on_a_wall_does_not_take_a_type_that_differs_in_a_layer_running_down()
    {
        var f = new Fixture();
        JsonArray Layers(bool down)
        {
            var render = L("Render", Render);
            if (down) render["extendDown"] = true;
            return [render, L("Brick", Brick, true), L("Plaster", Plaster)];
        }
        var runs = (string)f.Run("architecture.createWallType", new JsonObject { ["name"] = "Runs down", ["layers"] = Layers(true) })!["id"]!;
        var stops = (string)f.Run("architecture.createWallType", new JsonObject { ["name"] = "Stops", ["layers"] = Layers(false) })!["id"]!;
        var a = f.Wall(0, 0, Length, 0, runs, height: Height);
        var b = f.Wall(0, 5, Length, 5, stops, height: Height);
        f.Run("architecture.setWallThickness", new JsonObject { ["ids"] = new JsonArray(a), ["thickness"] = 0.4 });
        f.Run("architecture.setWallThickness", new JsonObject { ["ids"] = new JsonArray(b), ["thickness"] = 0.4 });
        Assert.True(LayerSets.LayersOf(f.Model, Walls.TypeOf(f.Model, a)!.Id)[0].ExtendDown);
        Assert.NotEqual(Walls.TypeOf(f.Model, a)!.Id, Walls.TypeOf(f.Model, b)!.Id);
        Assert.All(LayerSets.LayersOf(f.Model, Walls.TypeOf(f.Model, b)!.Id), l => Assert.Null(l.ExtendDown));
    }
}
