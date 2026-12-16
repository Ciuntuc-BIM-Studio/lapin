using System.Text.Json.Nodes;
using Lapin.Geometry;
using Lapin.Mep;

namespace Lapin.Engine.Tests;

/// <summary>
/// A run's insulation (in-app report #284): the system's thickness, or the run's own over it, wrapped round each pipe or duct
/// as a part of its own (an IfcCovering WRAPPING), hollow round the pipe, so the 3D view, sections and clash detection see the
/// run's real outside; its thickness and length in the run's quantities.
/// </summary>
public class MepInsulationTests
{
    [Fact]
    public void A_run_is_wrapped_in_its_systems_insulation()
    {
        var f = new MepFixture();
        var s = f.System(Services.ColdWater, new JsonObject { ["size"] = 0.02, ["insulation"] = 0.013 });
        var run = f.Draw(s, MepFixture.Pts((0, 0), (0, 4)));
        var g = f.Session.Geometry(run)!;
        var wrap = Assert.Single(g.Parts, p => p.Key == "insulation:pipe");
        Assert.Equal("IfcCovering", wrap.Ifc!.Class);
        Assert.Equal("WRAPPING", wrap.Ifc.Predefined);
        // Across the run: the pipe's 20 mm and 13 mm each side.
        var b = f.Bounds(run, "insulation:pipe");
        Assert.Equal(0.046, b.Max.X - b.Min.X, 3);
        // Hollow round the pipe: a ring's volume along the 4 m, not a full cylinder's.
        var ring = Math.PI * (0.023 * 0.023 - 0.01 * 0.01) * 4;
        Assert.Equal(ring, Measure.Volume(wrap.Solid), 2 * ring / 100);
    }

    [Fact]
    public void The_runs_own_insulation_overrides_the_systems_and_none_leaves_no_wrap()
    {
        var f = new MepFixture();
        var s = f.System(Services.Heating, new JsonObject { ["size"] = 0.02, ["insulation"] = 0.01, ["pair"] = false });
        var run = f.Draw(s, MepFixture.Pts((0, 0), (0, 4)));
        f.Run("element.update", new JsonObject { ["id"] = run, ["attrs"] = new JsonObject { ["insulation"] = 0.03 } });
        Assert.Equal(0.03, Runs.SettingOf(f.Model, f.Model.Get(run)!).Insulation, 9);
        var b = f.Bounds(run, "insulation:pipe");
        Assert.Equal(0.08, b.Max.X - b.Min.X, 3);
        f.Run("element.update", new JsonObject { ["id"] = run, ["attrs"] = new JsonObject { ["insulation"] = 0 } });
        Assert.DoesNotContain(f.Session.Geometry(run)!.Parts, p => p.Key?.StartsWith("insulation") == true);
    }

    [Fact]
    public void Each_pipe_of_a_pair_is_wrapped_and_a_rectangular_duct_in_a_box()
    {
        var f = new MepFixture();
        var heating = f.System(Services.Heating, new JsonObject { ["insulation"] = 0.02, ["pair"] = true });
        var pair = f.Draw(heating, MepFixture.Pts((0, 0), (4, 0)));
        var keys = f.Session.Geometry(pair)!.Parts.Select(p => p.Key).ToList();
        Assert.Contains("insulation:supply", keys);
        Assert.Contains("insulation:return", keys);

        var air = f.System(Services.SupplyAir, new JsonObject { ["insulation"] = 0.025 });
        var duct = f.Draw(air, MepFixture.Pts((0, 2), (4, 2)), more: new JsonObject { ["size"] = 0.4, ["height"] = 0.2 });
        var b = f.Bounds(duct, "insulation:pipe");
        Assert.Equal(0.45, b.Max.Y - b.Min.Y, 3);
        Assert.Equal(0.25, b.Max.Z - b.Min.Z, 3);
    }

    [Fact]
    public void Quantities_give_the_insulations_thickness_and_length()
    {
        var f = new MepFixture();
        var s = f.System(Services.HotWater, new JsonObject { ["insulation"] = 0.02 });
        var run = f.Draw(s, MepFixture.Pts((0, 0), (3, 0)), more: new JsonObject { ["elevation"] = 1 });
        var e = f.Model.Get(run)!;
        var q = Runs.Quantities(e, null, f.Model).Single(x => x.Name == "Lapin_Mep").Quantities.ToDictionary(x => x.Name, x => x.Value);
        Assert.Equal(0.02, q["InsulationThickness"], 9);
        Assert.Equal(q["PipeLength"], q["InsulationLength"], 9);
    }
}
