using System.Text.Json.Nodes;
using Lapin.Architecture;
using Lapin.Geometry;
using Lapin.Ifc;
using Lapin.Model;
using Lapin.Platform;

namespace Lapin.Engine.Tests;

/// <summary>
/// The shape of a wall's free ends (forum topic 396, decision 1280): straight (as before), wrapped (decision 862), the layers of a
/// face returned round the end one inside the other, a chamfer, a bullnose, a point, a casing, or a drawn profile; on the wall per
/// end or on its type for both. The engine builds it in the layers, so the body, the plan and the quantities follow it; a joined
/// end is the join's; a shape that does not fit is built straight with a reason; IFC carries the intent.
/// </summary>
public sealed class WallEndShapeTests : IDisposable
{
    readonly string _dir = Directory.CreateTempSubdirectory("lapin-end-shapes").FullName;
    public void Dispose() => Directory.Delete(_dir, true);

    const double Length = 5, Height = 3;
    // ETICS on brick: plaster 10 mm, EPS 100 mm, brick 250 mm (core), plaster 15 mm.
    const double Render = 0.01, Eps = 0.1, Brick = 0.25, Plaster = 0.015, Width = Render + Eps + Brick + Plaster;

    static JsonObject L(string material, double thickness, bool core = false) => new() { ["material"] = material, ["thickness"] = thickness, ["core"] = core };

    static string Etics(Fixture f, JsonObject? endShape = null)
    {
        var a = new JsonObject { ["name"] = "ETICS brick", ["layers"] = new JsonArray(L("Render", Render), L("EPS", Eps), L("Brick", Brick, true), L("Plaster", Plaster)) };
        if (endShape != null) a["endShape"] = endShape;
        return (string)f.Run("architecture.createWallType", a)!["id"]!;
    }

    static string Solid(Fixture f, double thickness = 0.3) =>
        (string)f.Run("architecture.createWallType", new JsonObject { ["name"] = "Concrete", ["layers"] = new JsonArray(L("Concrete", thickness, true)) })!["id"]!;

    static JsonObject Shape(string kind, params (string Key, JsonNode? Value)[] values)
    {
        var o = new JsonObject { ["shape"] = kind };
        foreach (var (k, v) in values) o[k] = v;
        return o;
    }

    static void Set(Fixture f, string wall, string end, JsonObject? shape) =>
        f.Run("architecture.setWallEndShape", new JsonObject { ["ids"] = new JsonArray(wall), ["end"] = end, ["shape"] = shape });

    static List<GeometryPart> Parts(Fixture f, string id, string key) => f.Session.Geometry(id)!.Parts.Where(p => p.Key == key).ToList();
    static double Volume(Fixture f, string id, string key) => Parts(f, id, key).Sum(p => Measure.Volume(p.Solid));
    static double All(Fixture f, string id) => f.Session.Geometry(id)!.Parts.Sum(p => Measure.Volume(p.Solid));
    static List<Vec3> Vertices(Fixture f, string id, string key) => Parts(f, id, key).SelectMany(p => p.Solid.Vertices).ToList();
    static IReadOnlyList<string> Problems(Fixture f, string id) => f.Session.Geometry(id)!.Diagnostics ?? [];
    static double Measured(Fixture f, string id, string key) => f.Session.Quantities(id).Single(q => q.Part == key).Quantities.Single(x => x.Name == "NetVolume").Value;
    static double PlanArea(Fixture f, string id) => f.Session.Geometry(id)!.Plan!.Where(p => p.Kind == "cut").Sum(p => Math.Abs(Polygon2.SignedArea(p.Points)));

    [Fact]
    public void A_straight_end_builds_as_before_and_wrap_ends_still_reads_as_a_wrapped_end()
    {
        var f = new Fixture();
        var plain = f.Wall(0, 0, Length, 0, Etics(f), height: Height);
        var g = new Fixture();
        var straight = g.Wall(0, 0, Length, 0, Etics(g, Shape("straight")), height: Height);
        foreach (var key in new[] { "layer:0", "layer:1", "layer:2", "layer:3" })
            Assert.Equal(Volume(f, plain, key), Volume(g, straight, key), 9);
        Assert.Empty(Problems(g, straight));
        // decision 862's setting is the wrapped end.
        f.Run("architecture.updateWall", new JsonObject { ["id"] = plain, ["wrapEnds"] = "first" });
        Assert.Equal(WallEndShapes.Wrap, WallEndShapes.Of(f.Model, f.Model.Get(plain)!, 0).Kind);
        Assert.Equal(Render, Vertices(f, plain, "layer:1").Min(p => p.X), 6);
        // A shape set on the wall's end wins over it.
        Set(f, plain, "start", Shape("straight"));
        Assert.Equal(0, Vertices(f, plain, "layer:1").Min(p => p.X), 6);
        Assert.Equal(Length - Render, Vertices(f, plain, "layer:1").Max(p => p.X), 6);
    }

    [Fact]
    public void Returned_layers_turn_the_end_one_inside_the_other_and_the_rest_stops_short()
    {
        var f = new Fixture();
        var wall = f.Wall(0, 0, Length, 0, Etics(f, Shape("return", ("face", "first"))), height: Height);
        // The render and the EPS turn; the brick and the plaster stop 110 mm short of each end.
        var turned = Render + Eps;
        foreach (var key in new[] { "layer:2", "layer:3" })
        {
            Assert.Equal(turned, Vertices(f, wall, key).Min(p => p.X), 6);
            Assert.Equal(Length - turned, Vertices(f, wall, key).Max(p => p.X), 6);
        }
        Assert.Equal((Length - 2 * turned) * Height * Brick, Volume(f, wall, "layer:2"), 6);
        // The EPS runs to 10 mm short of the end and turns across the rest of the wall, 100 mm deep; the render over all.
        var eps = Vertices(f, wall, "layer:1");
        Assert.Equal(Render, eps.Min(p => p.X), 6);
        Assert.Equal(Width - Render, eps.Max(p => p.Y) - eps.Min(p => p.Y), 6);
        Assert.Equal((Length - 2 * Render) * Eps * Height + 2 * Eps * (Brick + Plaster) * Height, Volume(f, wall, "layer:1"), 6);
        Assert.Equal(Length * Render * Height + 2 * Render * (Width - Render) * Height, Volume(f, wall, "layer:0"), 6);
        Assert.Equal(Volume(f, wall, "layer:1"), Measured(f, wall, "layer:1"), 6);
        // The wall's outline and volume as before.
        Assert.Equal(Length * Width * Height, All(f, wall), 6);
        Assert.Equal(Length * Width, PlanArea(f, wall), 6);
        // One layer only: the render alone (decision 862's wrap).
        f.Run("architecture.updateWallType", new JsonObject { ["id"] = f.Model.OfClass(IfcClass.WallType).Single().Id, ["endShape"] = Shape("return", ("face", "first"), ("layers", 1)) });
        Assert.Equal(Render, Vertices(f, wall, "layer:1").Min(p => p.X), 6);
        Assert.Equal(Render, Vertices(f, wall, "layer:2").Min(p => p.X), 6);
    }

    [Fact]
    public void The_last_faces_layers_return_from_the_inside()
    {
        var f = new Fixture();
        var wall = f.Wall(0, 0, Length, 0, Etics(f, Shape("return", ("face", "last"))), height: Height);
        // Only the plaster is on the inside before the core.
        Assert.Equal(0, Vertices(f, wall, "layer:3").Min(p => p.X), 6);
        foreach (var key in new[] { "layer:0", "layer:1", "layer:2" }) Assert.Equal(Plaster, Vertices(f, wall, key).Min(p => p.X), 6);
        Assert.Equal(Length * Width * Height, All(f, wall), 6);
    }

    [Fact]
    public void A_chamfer_cuts_every_layer_and_the_plan_and_quantities_follow()
    {
        var f = new Fixture();
        var wall = f.Wall(0, 0, Length, 0, Etics(f), height: Height);
        const double a = 0.05;
        Set(f, wall, "both", Shape("chamfer", ("size", a)));
        Assert.Empty(Problems(f, wall));
        // Four corners of a² / 2 each.
        Assert.Equal((Length * Width - 4 * a * a / 2) * Height, All(f, wall), 6);
        Assert.Equal(Length * Width - 4 * a * a / 2, PlanArea(f, wall), 6);
        // The render (10 mm) and the EPS lose their corners; the brick keeps its own (the chamfer stops 50 mm in, on the render's face).
        Assert.Equal(Length * Render * Height - 2 * (a * a - (a - Render) * (a - Render)) / 2 * Height, Volume(f, wall, "layer:0"), 6);
        Assert.Equal(Volume(f, wall, "layer:1"), Measured(f, wall, "layer:1"), 6);
        // One corner, the last face's, at the end only.
        Set(f, wall, "both", null);
        Set(f, wall, "end", Shape("chamfer", ("size", a), ("corners", "last")));
        Assert.Equal((Length * Width - a * a / 2) * Height, All(f, wall), 6);
        // The plaster (15 mm) is cut by the chamfer's line, 35 mm back on its inner side.
        Assert.Equal(Length - a + Plaster, Vertices(f, wall, "layer:3").Max(p => p.X), 6);
    }

    [Fact]
    public void A_bullnose_rounds_the_end_and_a_point_meets_on_the_middle_line()
    {
        var f = new Fixture();
        const double T = 0.3, r = T / 2;
        var wall = f.Wall(0, 0, Length, 0, Solid(f, T), height: Height);
        Set(f, wall, "start", Shape("bullnose"));
        Assert.Empty(Problems(f, wall));
        // A half round on the start: the rectangle r deep less the half disc, the arc in chords (the chord rule), so a little less.
        var lost = (T * r - Math.PI * r * r / 2) * Height;
        Assert.InRange(Length * T * Height - All(f, wall), lost, lost * 1.05 + 1e-6);
        var v = Vertices(f, wall, "layer:0");
        Assert.Equal(0, v.Min(p => p.X), 6);
        Assert.Contains(v, p => Math.Abs(p.X) < 1e-9 && Math.Abs(p.Y) < 1e-9);
        // A point, 150 mm deep (45°): two triangles of 150 × 150 / 2 each.
        Set(f, wall, "start", Shape("pointed"));
        Assert.Equal((Length * T - r * r) * Height, All(f, wall), 6);
        Set(f, wall, "start", Shape("pointed", ("depth", 0.4)));
        Assert.Equal((Length * T - 0.4 * T / 2) * Height, All(f, wall), 6);
        // A bullnose on one corner of radius the whole thickness.
        Set(f, wall, "start", Shape("bullnose", ("corners", "first")));
        Assert.Empty(Problems(f, wall));
        Assert.InRange(Length * T * Height - All(f, wall), (T * T - Math.PI * T * T / 4) * Height, (T * T - Math.PI * T * T / 4) * Height * 1.05);
    }

    [Fact]
    public void A_cased_end_is_a_part_of_its_own_material_and_the_layers_stop_short()
    {
        var f = new Fixture();
        var wall = f.Wall(0, 0, Length, 0, Etics(f), height: Height);
        const double t = 0.02;
        Set(f, wall, "end", Shape("cased", ("thickness", t), ("material", "Oak")));
        var casing = Parts(f, wall, WallEndShapes.CasingKey(1));
        Assert.Single(casing);
        Assert.Equal("Oak", f.Model.Get(casing[0].Material!)!.Name);
        Assert.Equal(t * Width * Height, Measure.Volume(casing[0].Solid), 6);
        Assert.Equal(t * Width * Height, Measured(f, wall, WallEndShapes.CasingKey(1)), 6);
        foreach (var key in new[] { "layer:0", "layer:2", "layer:3" }) Assert.Equal(Length - t, Vertices(f, wall, key).Max(p => p.X), 6);
        Assert.Equal(0, Vertices(f, wall, "layer:0").Min(p => p.X), 6);
        Assert.Equal(Length * Width * Height, All(f, wall), 6);
        // With legs of 100 mm over both faces, outside them.
        Set(f, wall, "end", Shape("cased", ("thickness", t), ("material", "Oak"), ("legs", 0.1)));
        Assert.Equal((t * (Width + 2 * t) + 2 * (0.1 - t) * t) * Height, Volume(f, wall, WallEndShapes.CasingKey(1)), 6);
        Assert.Equal(Width + 2 * t, Vertices(f, wall, WallEndShapes.CasingKey(1)).Max(p => p.Y) - Vertices(f, wall, WallEndShapes.CasingKey(1)).Min(p => p.Y), 6);
        // In plan too.
        Assert.Contains(f.Session.Geometry(wall)!.Plan!, p => p.Kind == "cut" && Math.Abs(Math.Abs(Polygon2.SignedArea(p.Points)) - (t * (Width + 2 * t) + 2 * (0.1 - t) * t)) < 1e-9);
    }

    [Fact]
    public void A_custom_end_is_a_drawn_profile_and_follows_the_profile_when_it_changes()
    {
        var f = new Fixture();
        const double T = 0.3;
        var wall = f.Wall(0, 0, Length, 0, Solid(f, T), height: Height);
        // A rebate: layer 1's half (u 0…0.15) cut back 50 mm, the other half to the end.
        var rebate = new JsonObject { ["points"] = new JsonArray(new JsonArray(0, -0.1), new JsonArray(T, -0.1), new JsonArray(T, 0), new JsonArray(T / 2, 0), new JsonArray(T / 2, -0.05), new JsonArray(0, -0.05)) };
        var id = (string)f.Run("profile.create", new JsonObject { ["name"] = "Rebate", ["use"] = "wallEnd", ["profile"] = rebate })!["id"]!;
        Set(f, wall, "end", Shape("custom", (Profiles.IdKey, id)));
        Assert.Empty(Problems(f, wall));
        Assert.Equal((Length * T - T / 2 * 0.05) * Height, All(f, wall), 6);
        var v = Vertices(f, wall, "layer:0");
        // Layer 1's face is the R face, right of the way the wall is drawn (y < 0): cut back there.
        Assert.Equal(Length - 0.05, v.Where(p => p.Y < -1e-6 && p.X > Length - 0.2).Max(p => p.X), 6);
        Assert.Equal(Length, v.Max(p => p.X), 6);
        // The profile changed: the wall follows (a round nose sticking 50 mm out of the end, the whole thickness).
        f.Run("profile.update", new JsonObject { ["id"] = id, ["profile"] = new JsonObject { ["points"] = new JsonArray(new JsonArray(0, -0.1), new JsonArray(T, -0.1), new JsonArray(T, 0.05), new JsonArray(0, 0.05)) } });
        Assert.Equal(Length + 0.05, Vertices(f, wall, "layer:0").Max(p => p.X), 6);
        Assert.Equal((Length + 0.05) * T * Height, All(f, wall), 6);
        // A profile that does not go into the wall is refused.
        Assert.Throws<CommandException>(() => Set(f, wall, "end", Shape("custom", ("profile", new JsonObject { ["points"] = new JsonArray(new JsonArray(0, 0), new JsonArray(T, 0), new JsonArray(T, 0.1)) }))));
    }

    [Fact]
    public void A_joined_end_is_the_joins_and_a_shape_that_does_not_fit_is_built_straight_with_a_reason()
    {
        var f = new Fixture();
        var type = Solid(f);
        var a = f.Wall(0, 0, Length, 0, type, height: Height);
        f.Wall(Length, 0, Length, 4, type, height: Height);
        Set(f, a, "both", Shape("pointed"));
        // The start is pointed, the corner is the join's.
        var v = Vertices(f, a, "layer:0");
        Assert.Contains(v, p => Math.Abs(p.X) < 1e-9 && Math.Abs(p.Y) < 1e-9);
        Assert.True(v.Max(p => p.X) > Length + 0.1);
        // A chamfer of more than half the wall's thickness.
        var b = f.Wall(0, 5, Length, 5, type, height: Height);
        Set(f, b, "start", Shape("chamfer", ("size", 0.2)));
        Assert.Contains(Problems(f, b), p => p.Contains("chamfer", StringComparison.Ordinal) && p.Contains("built straight", StringComparison.Ordinal));
        Assert.Equal(Length * 0.3 * Height, All(f, b), 6);
        // A shape not known, or a bad size, is refused.
        Assert.Throws<CommandException>(() => Set(f, b, "start", Shape("wavy")));
        Assert.Throws<CommandException>(() => Set(f, b, "start", Shape("chamfer", ("size", -1))));
        Assert.Throws<CommandException>(() => f.Run("architecture.setWallEndShape", new JsonObject { ["ids"] = new JsonArray(b), ["end"] = "middle", ["shape"] = "pointed" }));
        // A leaning wall does not take one yet.
        Assert.NotNull(WallLean.Refusal(f.Model, f.Model.Get(b)!, f.Session.Catalog));
    }

    [Fact]
    public void Several_walls_in_one_undo_step_reverse_swaps_the_ends_and_a_wall_end_wins_over_its_type()
    {
        var f = new Fixture();
        var type = Etics(f, Shape("chamfer", ("size", 0.05)));
        var a = f.Wall(0, 0, Length, 0, type, height: Height);
        var b = f.Wall(0, 5, Length, 5, type, height: Height);
        var chamfered = All(f, a);
        Assert.Equal((Length * Width - 4 * 0.05 * 0.05 / 2) * Height, chamfered, 6);
        f.Run("architecture.setWallEndShape", new JsonObject { ["ids"] = new JsonArray(a, b), ["end"] = "start", ["shape"] = "straight" });
        Assert.Equal((Length * Width - 2 * 0.05 * 0.05 / 2) * Height, All(f, a), 6);
        Assert.Equal(All(f, a), All(f, b), 9);
        f.Session.Undo();
        Assert.Equal(chamfered, All(f, a), 9);
        Assert.Equal(chamfered, All(f, b), 9);
        // Reverse direction: the start's shape goes with the end it was on.
        Set(f, a, "start", Shape("pointed"));
        Assert.Contains(Vertices(f, a, "layer:2"), p => p.X < 0.06);
        f.Run("architecture.reverseWall", new JsonObject { ["ids"] = new JsonArray(a) });
        Assert.Equal(WallEndShapes.Pointed, WallEndShapes.Of(f.Model, f.Model.Get(a)!, 1).Kind);
        Assert.Equal(WallEndShapes.Chamfer, WallEndShapes.Of(f.Model, f.Model.Get(a)!, 0).Kind);
    }

    [Fact]
    public void IFC_carries_the_end_shapes_and_brings_the_walls_back_alike()
    {
        var g = new Fixture();
        var w = g.Wall(0, 0, Length, 0, Etics(g, Shape("return", ("face", "first"))), height: Height);
        Set(g, w, "end", Shape("bullnose"));
        var ifc = Path.Combine(_dir, "ends.ifc");
        IfcExport.Write(g.Session, ifc, null);
        var text = File.ReadAllText(ifc);
        Assert.Contains("'endShapes'", text);
        Assert.Contains("'endShape'", text);
        var b = new Fixture();
        IfcImport.Run(b.Session, ifc, null, out _);
        var back = b.Model.OfClass(IfcClass.Wall).Single();
        Assert.Equal(All(g, w), b.Session.Geometry(back.Id)!.Parts.Sum(p => Measure.Volume(p.Solid)), 4);
        Assert.Equal(WallEndShapes.Bullnose, WallEndShapes.Of(b.Model, back, 1).Kind);
        Assert.Equal(WallEndShapes.Return, WallEndShapes.Of(b.Model, back, 0).Kind);
    }
}
