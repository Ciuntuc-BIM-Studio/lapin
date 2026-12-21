using System.Text.Json.Nodes;
using Lapin.Architecture.Roofs;
using Lapin.Geometry;
using Lapin.Model;
using Lapin.Platform;

namespace Lapin.Engine.Tests;

/// <summary>
/// A tester's roofs (in-app reports #366–#370, 0.1.3507): a wing roof joined to a main roof is trimmed to the main roof's top
/// surface and never punches a hole in it, whatever their pitches and wall plates (decision 4230); a wing's ridge carried past
/// the main ridge by its gable overhang goes (decision 4231); a dormer's roof meets the main covering's top (decision 4233);
/// a ridge height sets the pitch (decision 4234).
/// </summary>
public class RoofJoinTests
{
    static JsonArray Corners(params (double X, double Y)[] p) => new(p.Select(q => (JsonNode)new JsonArray(q.X, q.Y)).ToArray());

    static string AddRoof(Fixture f, JsonArray points, JsonObject attrs)
    {
        var id = (string)f.Run("architecture.addRoof", new JsonObject { ["storeyId"] = f.Storey, ["points"] = points, ["style"] = "traditional_campie" })!["id"]!;
        f.Run("architecture.updateRoof", new JsonObject { ["id"] = id, ["attrs"] = attrs });
        return id;
    }

    static JsonObject Gable(double pitch, string ridge) => new()
    {
        ["shape"] = "gable", ["pitch"] = pitch, ["overhang"] = 0.5, ["gableOverhang"] = 0.3, ["ridgeDirection"] = ridge,
        ["snowGuards"] = "False", ["gutterProfile"] = "none", ["downpipes"] = "none",
    };

    static Solid Covering(Fixture f, string roof) => f.Session.Geometry(roof)!.Parts.Single(p => p.Key == "covering").Solid;

    static int Cuts(Fixture f, string id)
    {
        var r = Roof.Resolve(f.Model.Get(id)!, f.Model)!;
        return RoofJunctions.Cuts(r, Roof.Solve(r).Shape, f.Model).Count;
    }

    /// <summary>The heights where a vertical line through <paramref name="p"/> meets the solid's faces (none: it misses it).</summary>
    static List<double> Hits(Solid s, Vec2 p)
    {
        var o = new List<double>();
        foreach (var (a, b, c) in Measure.Triangles(s))
        {
            var (va, vb, vc) = (s.Vertices[a], s.Vertices[b], s.Vertices[c]);
            var (pa, pb, pc) = (va.Xy, vb.Xy, vc.Xy);
            var d = Vec2.Cross(pb - pa, pc - pa);
            if (Math.Abs(d) < 1e-12) continue;
            var u = Vec2.Cross(p - pa, pc - pa) / d;
            var v = Vec2.Cross(pb - pa, p - pa) / d;
            if (u >= 0 && v >= 0 && u + v <= 1) o.Add(va.Z + (vb.Z - va.Z) * u + (vc.Z - va.Z) * v);
        }
        return o;
    }

    /// <summary>A main block 10 × 6 (ridge along x at y = 3, 30°) and a wing 4 wide (x 3–7) running into it from the south to the main ridge's line.</summary>
    static (Fixture F, string Main, string Wing) Wing(double wingPitch, double wingPlate)
    {
        var f = new Fixture();
        var main = AddRoof(f, Corners((0, 0), (10, 0), (10, 6), (0, 6)), Gable(30, "x"));
        var attrs = Gable(wingPitch, "y");
        attrs["eaveOffset"] = wingPlate;
        var wing = AddRoof(f, Corners((3, -5), (7, -5), (7, 3), (3, 3)), attrs);
        return (f, main, wing);
    }

    [Theory]
    [InlineData(30, 0)]
    [InlineData(30, -0.3)]
    [InlineData(30, 0.3)]
    [InlineData(38, -0.3)]
    [InlineData(38, 0)]
    public void A_wing_is_trimmed_to_the_main_roofs_top_and_never_cuts_it(double wingPitch, double wingPlate)
    {
        var (f, main, wing) = Wing(wingPitch, wingPlate);
        // The main roof stays whole: no hole where the wing runs over it (#366).
        Assert.Equal(0, Cuts(f, main));
        Assert.True(Cuts(f, wing) > 0);
        var (mc, wc) = (Covering(f, main), Covering(f, wing));
        // The wing runs on over the main eave along its ridge, so the junction is closed: no eave floats over a gap.
        Assert.NotEmpty(Hits(wc, new Vec2(5, -0.25)));
        Assert.NotEmpty(Hits(wc, new Vec2(5, 1.0)));
        // Wherever the wing is left over the main roof's plan, its covering is on top of the main one's, never inside it or
        // under it: trimmed to the main roof's top surface, its valleys where the two meet.
        for (var x = 2.51; x < 7.5; x += 0.097)
            for (var y = -0.49; y < 3.4; y += 0.089)
            {
                var p = new Vec2(x, y);
                var (w, m) = (Hits(wc, p), Hits(mc, p));
                Assert.NotEmpty(m);
                // Under the main roof's soffit, as a lean-to under a deep eave, it runs on to the wall.
                if (w.Count > 0) Assert.True(w.Max() >= m.Max() - 0.003 || w.Max() <= m.Min() + 0.003, $"the wing at ({x:0.###}, {y:0.###}) is {m.Max() - w.Max():0.###} m under the main roof's top, inside it");
            }
    }

    [Fact]
    public void The_main_roofs_cut_priority_does_not_punch_the_wing_and_the_wings_makes_it_the_main_roof()
    {
        var (f, main, wing) = Wing(30, 0);
        var alone = Measure.Volume(Covering(f, wing));
        // The main roof ranked over the wing: the same join, no other cut (#366: "the same holes whichever has priority").
        f.Run("architecture.updateRoof", new JsonObject { ["id"] = main, ["attrs"] = new JsonObject { ["cutPriority"] = 80 } });
        Assert.Equal(alone, Measure.Volume(Covering(f, wing)), 6);
        Assert.Equal(0, Cuts(f, main));
        // The wing ranked over the main roof: the wing is the main one now, whole, and the other is trimmed to it.
        f.Run("architecture.updateRoof", new JsonObject { ["id"] = main, ["attrs"] = new JsonObject { ["cutPriority"] = null } });
        f.Run("architecture.updateRoof", new JsonObject { ["id"] = wing, ["attrs"] = new JsonObject { ["cutPriority"] = 80 } });
        Assert.Equal(0, Cuts(f, wing));
        Assert.True(Cuts(f, main) > 0);
    }

    [Fact]
    public void Meets_other_roofs_trims_only_the_roof_it_is_ticked_on()
    {
        var (f, main, wing) = Wing(30, 0);
        // Off on the main roof: the wing is still trimmed to it (the main one is never cut anyway).
        f.Run("architecture.updateRoof", new JsonObject { ["id"] = main, ["attrs"] = new JsonObject { [RoofJunctions.MeetsKey] = false } });
        Assert.True(Cuts(f, wing) > 0);
        Assert.Equal(0, Cuts(f, main));
        // Off on the wing: it is kept whole, and the main roof too.
        f.Run("architecture.updateRoof", new JsonObject { ["id"] = main, ["attrs"] = new JsonObject { [RoofJunctions.MeetsKey] = null } });
        f.Run("architecture.updateRoof", new JsonObject { ["id"] = wing, ["attrs"] = new JsonObject { [RoofJunctions.MeetsKey] = false } });
        Assert.Equal(0, Cuts(f, wing));
        Assert.Equal(0, Cuts(f, main));
    }

    [Fact]
    public void A_wing_ridge_carried_past_the_main_ridge_by_its_gable_overhang_does_not_show_through_the_far_slope()
    {
        // #367: main and wing both 6 m deep at 35°, so both ridges as high; the wing drawn to the main ridge's line (y = 3), its
        // 0.3 m gable overhang carrying its ridge 0.3 m past it, over the main roof's far slope.
        var f = new Fixture();
        var main = AddRoof(f, Corners((0, 0), (12, 0), (12, 6), (0, 6)), Gable(35, "x"));
        var wing = AddRoof(f, Corners((3, -6), (9, -6), (9, 3), (3, 3)), Gable(35, "y"));
        var (mc, wc) = (Covering(f, main), Covering(f, wing));
        Assert.Equal(Measure.Bounds(mc)!.Value.Max.Z, Measure.Bounds(wc)!.Value.Max.Z, 2);
        // Nothing of the wing past the main ridge, and the main roof's far slope whole there.
        Assert.True(Measure.Bounds(wc)!.Value.Max.Y < 3.02, $"the wing reaches y = {Measure.Bounds(wc)!.Value.Max.Y:0.###}");
        Assert.NotEmpty(Hits(mc, new Vec2(6, 3.15)));
        Assert.Equal(0, Cuts(f, main));
        // Its ridge line in plan ends there too.
        var ridge = f.Session.Geometry(wing)!.Plan!.Where(p => p.Kind == "ridge").SelectMany(p => p.Points).ToList();
        Assert.True(ridge.Max(p => p.Y) < 3.02);
    }

    [Theory]
    [InlineData("gable")]
    [InlineData("shed")]
    public void A_dormer_roof_meets_the_main_coverings_top(string shape)
    {
        // #370: the back of the dormer roof ended 10.4 cm (gable) / 14.9 cm (shed) under the main roof's surface.
        var f = new Fixture();
        var roof = AddRoof(f, Corners((0, 0), (10, 0), (10, 6), (0, 6)), Gable(40, "x"));
        f.Run("architecture.addRoofOpening", new JsonObject { ["roofId"] = roof, ["x"] = 5, ["y"] = 0.6, ["kind"] = "dormer", ["dormerShape"] = shape, ["width"] = 1.4, ["wallHeight"] = 0.9 });
        var g = f.Session.Geometry(roof)!;
        var dormer = g.Parts.Single(p => p.Key == "dormer-roofs").Solid;
        var r = Roof.Resolve(f.Model.Get(roof)!, f.Model)!;
        var shapeOf = Roof.Solve(r).Shape!;
        double Top(Vec2 p) => shapeOf.HeightAt(p)!.Value + r.Thickness / Math.Cos(40 * Math.PI / 180);
        // Its back: the vertices furthest up the slope; the highest of them on the main covering's top.
        var backY = dormer.Vertices.Max(v => v.Y);
        var back = dormer.Vertices.Where(v => v.Y > backY - 1e-6).ToList();
        var high = back.MaxBy(v => v.Z);
        Assert.True(Math.Abs(Top(high.Xy) - high.Z) < 0.002, $"its back at ({high.X:0.###}, {high.Y:0.###}, {high.Z:0.###}), the covering's top {Top(high.Xy):0.###}; back vertices {string.Join(" ", back.Select(v => $"({v.X:0.###},{v.Y:0.###},{v.Z:0.###})"))}");
        // And the hole in the main covering ends there: the covering is over the point just past it.
        Assert.NotEmpty(Hits(Covering(f, roof), new Vec2(5, high.Y + 0.02)));
        Assert.Empty(Hits(Covering(f, roof), new Vec2(5, high.Y - 0.05)));
    }

    [Fact]
    public void A_ridge_height_sets_the_pitch_and_a_rise_on_a_gable_roof_is_refused()
    {
        // #368: the ridge height could only be set through the pitch, and "rise" was taken and did nothing.
        var f = new Fixture();
        var roof = AddRoof(f, Corners((0, 0), (12, 0), (12, 6), (0, 6)), Gable(35, "x"));
        var was = RoofRidge.Height(f.Model.Get(roof)!, f.Model)!.Value;
        Assert.Equal(was, (double)f.Session.Snapshot().Nodes.Single(n => n.Id == roof).Props["ridgeHeight"]!, 6);
        var pitch = (double)f.Run("architecture.setRoofRidgeHeight", new JsonObject { ["id"] = roof, ["height"] = was + 0.5 })!["pitch"]!;
        Assert.True(pitch > 35);
        Assert.Equal(pitch, f.Model.Get(roof)!.NumOrNull("pitch")!.Value, 6);
        Assert.Equal(was + 0.5, RoofRidge.Height(f.Model.Get(roof)!, f.Model)!.Value, 3);
        // One undo step back to 35°.
        f.Session.Undo();
        Assert.Equal(35, f.Model.Get(roof)!.NumOrNull("pitch")!.Value, 6);
        // Out of reach, or a vault's rise on a gable roof: refused, nothing changed.
        Assert.Throws<CommandException>(() => f.Run("architecture.setRoofRidgeHeight", new JsonObject { ["id"] = roof, ["height"] = 500 }));
        Assert.Throws<CommandException>(() => f.Run("architecture.updateRoof", new JsonObject { ["id"] = roof, ["attrs"] = new JsonObject { ["rise"] = 2 } }));
        Assert.Null(f.Model.Get(roof)!.Attrs["rise"]);
    }
}
