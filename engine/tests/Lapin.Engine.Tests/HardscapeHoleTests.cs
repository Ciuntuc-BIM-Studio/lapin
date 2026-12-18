using System.Text.Json.Nodes;
using Lapin.Architecture;
using Lapin.Civil;
using Lapin.Geometry;
using Lapin.Model;
using Lapin.Platform;
using Lapin.Studio;

namespace Lapin.Engine.Tests;

/// <summary>
/// Holes in a hardscape's outline (forum topic 421, item 6, docs/plan-modelling-workflow-421.md H1): a hardscape keeps holes as a
/// floor does (a tree pit, a planting bed): its layers built round them, its quantities net of them, its plan hatch and outline
/// round them, written from a loop inside the outline in Edit sketch; a hole crossing the outline is refused.
/// </summary>
public sealed class HardscapeHoleTests
{
    static Fixture F() => new(new ArchitectureModule(), new CivilModule(), new Lapin.Drafting.DraftingModule(), new StudioModule());
    static JsonArray Pts(params (double X, double Y)[] p) => new([.. p.Select(q => (JsonNode)new JsonArray(q.X, q.Y))]);
    static Quantity Q(Fixture f, string id, string set, string name, string? part = null) =>
        f.Session.Quantities(id).First(s => s.Name == set && s.Part == part).Quantities.First(q => q.Name == name);

    static string Plaza(Fixture f, JsonArray? holes = null)
    {
        var a = new JsonObject { ["points"] = Pts((0, 0), (10, 0), (10, 10), (0, 10)), ["type"] = "pavers", ["elevation"] = 0.5, ["storeyId"] = f.Storey, ["standalone"] = true };
        if (holes != null) a[OutlineHoles.Key] = holes;
        return (string)f.Run("civil.addHardscape", a)!["id"]!;
    }

    [Fact]
    public void A_plaza_with_a_tree_pit_is_built_round_it_and_measured_without_it()
    {
        var f = F();
        var id = Plaza(f, new JsonArray(Pts((4, 4), (6, 4), (6, 6), (4, 6))));
        Assert.Single(OutlineHoles.Of(f.Model.Get(id)!));
        Assert.Equal(96, Q(f, id, "Lapin_HardscapeQuantities", "Area").Value, 9);
        Assert.Equal(96, Q(f, id, "Lapin_HardscapeQuantities", "SurfaceArea").Value, 6);
        Assert.Equal(96 * 0.30, Q(f, id, "Lapin_HardscapeQuantities", "Volume").Value, 9);
        Assert.Equal(96 * 0.20, Q(f, id, "Lapin_HardscapeLayerQuantities", "Volume", "layer:2").Value, 9);
        Assert.Equal(96, Q(f, id, "Lapin_HardscapeLayerQuantities", "Area", "layer:0").Value, 9);
        // The perimeter counts the hole's edges too: what a kerb or an edging along them runs.
        Assert.Equal(40 + 8, Q(f, id, "Lapin_HardscapeQuantities", "Perimeter").Value, 9);
        // Each layer's body has the hole through it.
        var g = f.Session.Geometry(id)!;
        Assert.Equal(96 * 0.06, Measure.Volume(g.Parts.Single(p => p.Key == "layer:0").Solid), 6);
        Assert.Equal(96 * 0.30, g.Parts.Sum(p => Measure.Volume(p.Solid)), 6);
        // In plan, the hole is drawn as a loop of its own.
        Assert.Equal(2, g.Plan!.Count(p => p.Closed));
    }

    [Fact]
    public void Holes_are_changed_or_taken_away_and_one_crossing_the_outline_is_refused()
    {
        var f = F();
        var id = Plaza(f);
        f.Run("civil.updateHardscape", new JsonObject { ["id"] = id, [OutlineHoles.Key] = new JsonArray(Pts((1, 1), (2, 1), (2, 2), (1, 2)), Pts((5, 5), (7, 5), (7, 7), (5, 7))) });
        Assert.Equal(100 - 1 - 4, Q(f, id, "Lapin_HardscapeQuantities", "Area").Value, 9);
        Assert.Throws<CommandException>(() => f.Run("civil.updateHardscape", new JsonObject { ["id"] = id, [OutlineHoles.Key] = new JsonArray(Pts((8, 8), (12, 8), (12, 12), (8, 12))) }));
        Assert.Equal(2, OutlineHoles.Of(f.Model.Get(id)!).Count);
        // The outline made smaller round a hole: refused, the hole would stick out.
        Assert.Throws<CommandException>(() => f.Run("civil.updateHardscape", new JsonObject { ["id"] = id, ["points"] = Pts((0, 0), (6, 0), (6, 6), (0, 6)) }));
        // An empty list takes them away.
        f.Run("civil.updateHardscape", new JsonObject { ["id"] = id, [OutlineHoles.Key] = new JsonArray() });
        Assert.Empty(OutlineHoles.Of(f.Model.Get(id)!));
        Assert.Equal(100, Q(f, id, "Lapin_HardscapeQuantities", "Area").Value, 9);
        // One undo step brings them back.
        f.Session.Undo();
        Assert.Equal(2, OutlineHoles.Of(f.Model.Get(id)!).Count);
    }

    [Fact]
    public void Edit_sketch_with_a_loop_inside_writes_a_hole()
    {
        var f = F();
        var id = Plaza(f);
        var r = (JsonObject)f.Run("studio.editOutline", new JsonObject { ["id"] = id })!;
        var view = (string)r["viewId"]!;
        f.Run("drafting.draw", new JsonObject { ["viewId"] = view, ["shape"] = new JsonObject { ["type"] = "circle", ["c"] = new JsonArray(5, 5), ["r"] = 1 } });
        f.Run("studio.finishOutline", new JsonObject { ["viewId"] = view });
        var e = f.Model.Get(id)!;
        Assert.Equal(4, ArcOutline.CornersOf(e).Count);
        Assert.Single(OutlineHoles.Of(e));
        Assert.Equal(100 - Math.PI, Q(f, id, "Lapin_HardscapeQuantities", "Area").Value, 9);
    }

    [Fact]
    public void Its_plan_hatch_leaves_the_hole_empty()
    {
        var f = F();
        Plaza(f, new JsonArray(Pts((3, 3), (7, 3), (7, 7), (3, 7))));
        var view = (string)f.Run("view.create", new JsonObject { ["kind"] = "plan", ["storeyId"] = f.Storey })!["id"]!;
        var segs = ((JsonObject)f.Session.Query("view.drawing", new JsonObject { ["id"] = view })!)["pens"]!.AsArray().OfType<JsonObject>()
            .Where(p => (string?)p["layer"] == CivilModule.HardscapeLayer && p["segments"] is JsonArray)
            .SelectMany(p => p["segments"]!.AsArray().Select(x => (double)x!).Chunk(4)).ToList();
        Assert.NotEmpty(segs);
        // Some stroke runs beside the hole, none through it.
        bool Through(double x0, double y0, double x1, double y1) => segs.Any(s => Enumerable.Range(1, 19).Select(k => k / 20.0).Any(t =>
        {
            double x = s[0] + (s[2] - s[0]) * t, y = s[1] + (s[3] - s[1]) * t;
            return x > x0 && x < x1 && y > y0 && y < y1;
        }));
        Assert.True(Through(0.05, 0.05, 2.95, 9.95));
        Assert.False(Through(3.05, 3.05, 6.95, 6.95));
    }
}
