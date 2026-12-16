using System.Text.Json.Nodes;
using Lapin.Architecture;
using Lapin.Architecture.Stairs;
using Lapin.Geometry;

namespace Lapin.Engine.Tests;

/// <summary>
/// In-app report #323: a spiral stair without a pole, sized by its outer radius and width or by both radii, checked for the least
/// tread on its inner side, and a waist slab smooth underneath.
/// </summary>
public class SpiralStairOptionsTests
{
    static Fixture TwoStoreys()
    {
        var f = new Fixture(new ArchitectureModule());
        f.Run("storey.create", new JsonObject { ["name"] = "Level 1", ["elevation"] = 3.0, ["height"] = 3.0 });
        return f;
    }

    static string Place(Fixture f, StairSpec spec, JsonObject? extra = null)
    {
        var type = (string)f.Run("architecture.createStairType", new JsonObject { ["spec"] = spec.ToJson() })!["id"]!;
        var args = new JsonObject { ["storeyId"] = f.Storey, ["typeId"] = type, ["x"] = 0, ["y"] = 0, ["x2"] = 1, ["y2"] = 0 };
        foreach (var (k, v) in extra ?? []) args[k] = v?.DeepClone();
        return (string)f.Run("architecture.addStair", args)!["id"]!;
    }

    [Fact]
    public void A_spiral_without_a_pole_has_none_in_3D_and_none_in_plan()
    {
        var spec = StairSpec.Library["spiral"]();
        Assert.True(spec.Pole);
        var f = TwoStoreys();
        var with = f.Session.Geometry(Place(f, spec))!;
        var without = f.Session.Geometry(Place(f, spec with { Pole = false }))!;
        Assert.Contains(with.Parts, p => p.Key == "pole");
        Assert.DoesNotContain(without.Parts, p => p.Key == "pole");
        Assert.Contains(without.Parts, p => p.Key == "winders");
        // The plan's pole is one item less.
        Assert.True(without.Plan!.Count < with.Plan!.Count);
        // A spec stored before the option reads back with its pole.
        var old = spec.ToJson();
        old.Remove("pole");
        Assert.True(StairSpec.From(old)!.Pole);
    }

    [Fact]
    public void A_round_stair_is_sized_by_its_inner_radius_its_outer_one_or_both()
    {
        var spiral = StairSpec.Library["spiral"]();
        var inner = StairSolver.Resolve(spiral, 3.0).Arc!;
        Assert.Equal(spiral.InnerRadius, inner.Inner, 9);
        Assert.Equal(spiral.InnerRadius + spiral.Width, inner.Outer, 9);

        // Outer radius and width: the inner radius is what is left, the outer one kept when the instance asks another width.
        var byOuter = spiral with { RadiusBy = "outer", OuterRadius = 1.0, Width = 0.8 };
        var a = StairSolver.Resolve(byOuter, 3.0);
        Assert.Equal(0.2, a.Arc!.Inner, 9);
        Assert.Equal(1.0, a.Arc.Outer, 9);
        var narrower = StairSolver.Resolve(byOuter, 3.0, new StairInputs(Width: 0.7));
        Assert.Equal(0.3, narrower.Arc!.Inner, 9);
        Assert.Equal(1.0, narrower.Arc.Outer, 9);
        Assert.Equal(0.7, narrower.Width, 9);

        // Both radii: the width is between them, whatever width is asked.
        var both = spiral with { RadiusBy = "both", InnerRadius = 0.15, OuterRadius = 1.05 };
        var c = StairSolver.Resolve(both, 3.0, new StairInputs(Width: 0.6));
        Assert.Equal(0.15, c.Arc!.Inner, 9);
        Assert.Equal(1.05, c.Arc.Outer, 9);
        Assert.Equal(0.9, c.Width, 9);
        Assert.Equal(0.6, c.Arc.Walk, 9);

        // Stored and read back as given; an unknown mode falls back to the inner radius.
        var stored = StairSpec.From(both.ToJson())!;
        Assert.Equal(("both", 1.05), (stored.RadiusBy, stored.OuterRadius));
        var bad = both.ToJson();
        bad["radiusBy"] = "middle";
        Assert.Equal("inner", StairSpec.From(bad)!.RadiusBy);

        // The engine takes it through the type: the stair placed is as wide as the radii make it.
        var f = TwoStoreys();
        var d = (JsonObject)f.Session.Query("architecture.stairCheck", new JsonObject { ["id"] = Place(f, both) })!;
        Assert.Equal(0.9, (double)d["width"]!, 6);
    }

    [Fact]
    public void The_least_tread_on_the_inner_side_is_checked_where_the_rules_measure_it()
    {
        var spiral = StairSpec.Library["spiral"]();
        Assert.DoesNotContain(StairSolver.Resolve(spiral, 3.0).Checks, c => c.Key == "innerTread");

        var asked = spiral with { Rules = spiral.Rules with { InnerTreadMin = 0.1 } };
        var r = StairSolver.Resolve(asked, 3.0);
        var check = Assert.Single(r.Checks, c => c.Key == "innerTread");
        // At the inner edge: the angle each step turns times the inner radius.
        Assert.Equal(Math.Abs(r.Arc!.Step) * r.Arc.Inner, check.Value, 9);
        Assert.Equal(0.1, check.Min);
        Assert.False(check.Ok);
        Assert.False(r.Ok);

        // Measured 0.27 m in from the inner edge, as some regulations do, it is wider.
        var inFrom = StairSolver.Resolve(asked with { Rules = asked.Rules with { InnerTreadAt = 0.27 } }, 3.0);
        var at = Assert.Single(inFrom.Checks, c => c.Key == "innerTread");
        Assert.Equal(Math.Abs(inFrom.Arc!.Step) * (inFrom.Arc.Inner + 0.27), at.Value, 9);
        Assert.True(at.Ok);

        // A curved stair with a wide well passes it.
        var curved = StairSpec.Library["curved"]();
        Assert.True(Assert.Single(StairSolver.Resolve(curved with { Rules = curved.Rules with { InnerTreadMin = 0.1 } }, 3.0).Checks, c => c.Key == "innerTread").Ok);

        // The rules keep it stored.
        Assert.Equal(0.1, StairSpec.From(asked.ToJson())!.Rules.InnerTreadMin, 9);
    }

    [Theory]
    [InlineData("spiral")]
    [InlineData("curved")]
    public void A_smooth_soffit_makes_one_helical_waist_slab_under_the_treads(string key)
    {
        var lib = StairSpec.Library[key]();
        var rc = lib with { Construction = new StairConstruction("rc", 0.12, 0.15, "Reinforced concrete") };
        var smooth = rc with { Construction = rc.Construction with { SmoothSoffit = true } };
        var f = TwoStoreys();
        var stepped = f.Session.Geometry(Place(f, rc))!.Parts.Single(p => p.Key == "winders");
        var g = f.Session.Geometry(Place(f, smooth))!;
        Assert.DoesNotContain(g.Diagnostics ?? [], d => d.Contains("could not", StringComparison.Ordinal));
        var helical = g.Parts.Single(p => p.Key == "winders");
        var (vs, vh) = (Measure.Volume(stepped.Solid), Measure.Volume(helical.Solid));
        Assert.True(vh > 0);
        // Smooth, it carries less concrete than treads stepped a riser and a waist deep.
        Assert.True(vh < vs - 1e-3, $"{key}: smooth {vh:0.000} m³, stepped {vs:0.000} m³");

        // Its soffit falls evenly: under the top tread's back riser a waist (square to the walking line's slope) under the tread's top.
        var r = StairSolver.Resolve(smooth, 3.0);
        var (h, b, w) = (r.RiserHeight, r.Tread, 0.12);
        var wv = w * Math.Sqrt(h * h + b * b) / b;
        var top = (r.Risers - 1) * h - smooth.Finish.TreadThickness;
        Assert.Contains(helical.Solid.Vertices, v => Math.Abs(v.Z - (top - wv)) < 1e-6);
        // Never under the stepped first tread's foot.
        Assert.True(helical.Solid.Vertices.Min(v => v.Z) >= -smooth.Finish.TreadThickness - w - 1e-6);
    }
}
