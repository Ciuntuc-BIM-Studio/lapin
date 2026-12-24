using System.Text.Json.Nodes;
using Lapin.Ifc;
using Lapin.Mep;
using Lapin.Platform;

namespace Lapin.Engine.Tests;

/// <summary>
/// The plumbing calculation in the open module (docs/plan-mep.md P2, P3, decisions 3374–3378), its numbers worked by hand in the
/// comments (Colebrook–White solved apart, to convergence). Water at 10 °C, Lapin's indicative values: ρ 999.7 kg/m³, ν 1.306 mm²/s,
/// ε 0.007 mm; one loading unit 0.1 L/s; drainage K 0.5, n 0.010, half full.
/// </summary>
public sealed class MepPlumbingTests
{
    static JsonObject On(string node) => new() { ["nodeId"] = node };

    static WaterResult Water(MepFixture f, string s) => PlumbingCalc.Water(f.Model, f.Model.Get(s)!);
    static DrainageResult Drain(MepFixture f, string s) => PlumbingCalc.Drainage(f.Model, f.Model.Get(s)!);

    [Fact]
    public void The_friction_gradient_is_darcy_weisbach_with_colebrook_white()
    {
        var s = PlumbingSettings.Default(Services.ColdWater);
        // 0.1 L/s in a 20 mm bore: v = 0.31831 m/s, Re = 4874.6, ε/d = 3.5e-4 → f = 0.038053; R = f ρ v² / 2d = 96.360 Pa/m.
        Assert.Equal(0.318310, PlumbingCalc.Velocity(0.1, 0.02), 6);
        Assert.Equal(96.360, PlumbingCalc.Gradient(0.1, 0.02, s), 2);
        // 0.3 L/s: v = 0.95493 m/s, Re = 14624, f = 0.028629, R = 652.47 Pa/m.
        Assert.Equal(652.47, PlumbingCalc.Gradient(0.3, 0.02, s), 1);
        // Laminar: 64 / Re.
        Assert.Equal(64 / 1000.0, PlumbingCalc.Friction(1000, 0.001), 12);
    }

    [Fact]
    public void The_design_flow_follows_the_users_curve_between_the_largest_fixture_and_the_sum()
    {
        var s = PlumbingSettings.Default(Services.ColdWater);
        // Lapin's curve: 1:0.1, 4:0.4, 10:0.63 … Ten units (two basins, a sink, a shower, a bath, a WC: 1+1+2+2+3+1) of 1.0 L/s summed, 0.3 the largest: 0.63.
        Assert.Equal(0.63, PlumbingCalc.DesignFlow(10, 1.0, 0.3, s), 9);
        // 15 units between the rows of 10 and 20: 0.63 + (0.89 − 0.63) / 2 = 0.76.
        Assert.Equal(0.76, PlumbingCalc.DesignFlow(15, 2, 0.3, s), 9);
        // Never over the sum (3 units of one bath: 0.3), never under the largest.
        Assert.Equal(0.3, PlumbingCalc.DesignFlow(3, 0.3, 0.3, s), 9);
        Assert.Equal(0.5, PlumbingCalc.DesignFlow(1, 0.5, 0.5, s), 9);
        // Over the last row: on the last two rows' slope (500:4.47, 1000:6.32 → 2000: 6.32 + 1.85 × 2 = 10.02).
        Assert.Equal(10.02, PlumbingCalc.DesignFlow(2000, 1000, 1, s), 9);
    }

    /// <summary>A meter at the origin (its way out at x = 0), a basin A 10 m along x, a sink B on a branch from 4 m.</summary>
    static (MepFixture F, string S, string Meter, string Trunk, string Branch, string A, string B) Network()
    {
        var f = new MepFixture();
        var s = f.System(Services.ColdWater);
        var meter = f.Node(s, "waterMeter", -0.1, 0);
        // The basin's cold port stands 0.05 left of it and 0.15 behind: at (10, 0) when the basin is at (10.05, −0.15).
        var a = f.Node(s, "basin", 10.05, -0.15);
        var trunk = f.Draw(s, MepFixture.Pts((0, 0), (10, 0)), On(meter), On(a));
        var b = f.Node(s, "sink", 4.05, 2.8);
        var branch = f.Draw(s, MepFixture.Pts((4, 0), (4, 3)), new JsonObject { ["runId"] = trunk, ["at"] = new JsonArray(4.0, 0.0) }, On(b));
        return (f, s, meter, trunk, branch, a, b);
    }

    [Fact]
    public void Each_piece_of_a_water_run_carries_the_design_flow_of_what_lies_beyond_it_and_the_losses_add_up_to_each_fixture()
    {
        var (f, s, meter, trunk, branch, a, b) = Network();
        var w = Water(f, s);
        Assert.Equal(meter, w.Supply);
        // A basin 1 unit (0.1 L/s), a sink 2 (0.2 L/s): 3 units, on the curve 0.1 + 0.3 × 2/3 = 0.3 L/s, also their sum.
        Assert.Equal(3, w.Units, 9);
        Assert.Equal(0.3, w.Flow, 9);
        // The whole-system answer kept for scripts (the interface asks per element, mep.plumbingOf): the same flow.
        var report = Assert.Single(f.Session.Query("mep.plumbing", new JsonObject { ["systemId"] = s })!.AsArray())!;
        Assert.Equal(0.3, (double)report["flow"]!, 6);
        Assert.Contains(f.Session.Query("mep.plumbing", new JsonObject())!.AsArray(), x => (string?)x!["id"] == s);
        var t = w.Runs.Single(r => r.RunId == trunk);
        Assert.Equal(0.3, t.Flow, 9);
        Assert.Equal(2, t.Fixtures);
        Assert.Equal(0.954930, t.Velocity, 5);
        // One tee on the trunk (the branch at 4 m), ζ 1.5 at its entry velocity: 1.5 × 999.7 × 0.95493² / 2 = 683.71 Pa.
        Assert.Equal(0.683713, t.Fittings, 5);
        // Its first 4 m carry 0.3 L/s (652.47 Pa/m), its last 6 m the basin's 0.1 L/s (96.360 Pa/m), the plan stations scaled to its length as built.
        var k = t.Length / 10;
        var toA = 0.683713 + (652.4658 * 4 + 96.35997 * 6) * k / 1000;
        var fa = w.Fixtures.Single(x => x.Id == a);
        Assert.Equal(toA, fa.Loss, 4);
        // What the basin needs at the supply: the losses, ρ g Δz and its 100 kPa.
        Assert.Equal(fa.Loss + 999.7 * 9.81 * fa.Height / 1000 + 100, fa.Needed, 6);
        var br = w.Runs.Single(r => r.RunId == branch);
        Assert.Equal(0.2, br.Flow, 9);
        var fb = w.Fixtures.Single(x => x.Id == b);
        Assert.Equal(0.683713 + 652.4658 * 4 * k / 1000 + br.Friction + br.Fittings, fb.Loss, 4);
        Assert.Equal(new[] { fa, fb }.MaxBy(x => x.Needed)!.Id, w.Critical);
        // Within 2 m/s: the trunk's 20 mm is fine, and 16 mm is the smallest that is (0.3 L/s: 1.49 m/s; 12 mm: 2.65 m/s).
        Assert.True(t.Ok);
        Assert.Equal(0.016, t.Suggested);
        // No supply pressure given: not checked; the user's 150 kPa is short of what the critical fixture needs.
        Assert.Null(w.PressureOk);
        f.Run("mep.setPlumbingSettings", new JsonObject { ["systemId"] = s, ["settings"] = new JsonObject { ["supplyPressure"] = 150 } });
        w = Water(f, s);
        Assert.Equal(w.Needed <= 150, w.PressureOk);
        f.Run("mep.setPlumbingSettings", new JsonObject { ["systemId"] = s, ["settings"] = new JsonObject { ["supplyPressure"] = 400 } });
        Assert.True(Water(f, s).PressureOk);
        // A fixture's own loading units: the basin given 4 makes 6 units, 0.4 + 0.23 × 2/6 = 0.47667, capped at the sum 0.3.
        f.Run("mep.setFixture", new JsonObject { ["id"] = a, ["loadingUnits"] = 4 });
        Assert.Equal(6, Water(f, s).Units, 9);
        Assert.Equal(0.3, Water(f, s).Flow, 9);
        Assert.Throws<CommandException>(() => f.Run("mep.setFixture", new JsonObject { ["id"] = a, ["loadingUnits"] = -1 }));
        Assert.Throws<CommandException>(() => f.Run("mep.setPlumbingSettings", new JsonObject { ["systemId"] = s, ["settings"] = new JsonObject { ["frequency"] = 0.5 } }));
    }

    [Fact]
    public void A_water_heater_draws_from_the_cold_what_its_hot_fixtures_draw()
    {
        var f = new MepFixture();
        var cold = f.System(Services.ColdWater);
        var hot = f.System(Services.HotWater);
        var meter = f.Node(cold, "waterMeter", -0.1, 0);
        var heater = f.Node(hot, "waterHeater", 3, 0);
        f.Draw(cold, MepFixture.Pts((0, 0), (3, 0)), On(meter), On(heater));
        var shower = f.Node(hot, "shower", 6, 0);
        f.Draw(hot, MepFixture.Pts((3, 0), (6, 0)), On(heater), On(shower));
        var h = Water(f, hot);
        Assert.Equal(heater, h.Supply);
        Assert.Equal(2, h.Units, 9);     // a shower: 0.2 L/s, 2 units
        // Hot water: 1.5 m/s, 983.2 kg/m³ (indicative).
        Assert.Equal(1.5, h.Settings["maxVelocity"]);
        var c = Water(f, cold);
        Assert.Equal(2, c.Units, 9);
        Assert.Equal(0.2, c.Flow, 9);
    }

    /// <summary>A stack, a WC draining into it, a basin on a branch of the WC's drain.</summary>
    static (MepFixture F, string S, string Stack, string Wc, string Basin, string WcRun, string BasinRun) Drains()
    {
        var f = new MepFixture();
        var s = f.System(Services.Drainage);
        var stack = f.Node(s, "stack", 0, 0, new JsonObject { ["elevation"] = -0.6 });
        var wc = f.Node(s, "wc", 3, 0);
        var wcRun = f.Draw(s, MepFixture.Pts((3, 0.1), (0, -0.055)), On(wc), On(stack));
        var basin = f.Node(s, "basin", 1.5, 2);
        var basinRun = f.Draw(s, MepFixture.Pts((1.5, 2), (1.5, 0)), On(basin), new JsonObject { ["runId"] = wcRun, ["at"] = new JsonArray(1.5, 0.0) });
        return (f, s, stack, wc, basin, wcRun, basinRun);
    }

    [Fact]
    public void A_drain_carries_k_root_sum_du_never_under_its_largest_fixture_within_manning_at_half_full()
    {
        var (f, s, stack, _, _, wcRun, basinRun) = Drains();
        var d = Drain(f, s);
        var w = d.Runs.Single(r => r.RunId == wcRun);
        // A WC's waste is 110 mm: 2.5 L/s; a basin's 40 mm: 0.5 L/s (Lapin's discharge units by size, indicative).
        // ΣDU = 3: 0.5 √3 = 0.866 < 2.5, so 2.5 L/s.
        Assert.Equal(3, w.Units, 9);
        Assert.Equal(2.5, w.Flow, 9);
        Assert.Equal(0.11, w.LargestWaste, 9);
        // 110 mm at the system's 2 %, half full, n 0.010: A = π d² / 8 = 4.7517e-3 m², R = d / 4, Q = A / n R^(2/3) √S = 6.1223 L/s.
        Assert.Equal(6.122311, w.Capacity, 5);
        Assert.Equal(0.01, w.MinSlope, 9);
        Assert.True(w.CapacityOk);
        Assert.True(w.SizeOk);
        // The basin's own drain: 0.5 L/s (0.5 √0.5 = 0.354 is under it).
        Assert.Equal(0.5, d.Runs.Single(r => r.RunId == basinRun).Flow, 9);
        // The stack: 3 units, 2.5 L/s, 110 mm carries 3 L/s (Lapin's own table, indicative); its vent 110 mm.
        var st = d.Stacks.Single();
        Assert.Equal(stack, st.Id);
        Assert.Equal(2.5, st.Flow, 9);
        Assert.Equal(3, st.Capacity, 9);
        Assert.True(st.Ok);
        Assert.Equal(0.11, st.Vent, 9);
        // At 0.5 %, under the 1 % a 110 drain needs: Q = 3.0612 L/s still carries 2.5, the slope is flagged.
        f.Run("element.update", new JsonObject { ["id"] = wcRun, ["attrs"] = new JsonObject { ["slope"] = 0.005 } });
        w = Drain(f, s).Runs.Single(r => r.RunId == wcRun);
        Assert.Equal(3.061155, w.Capacity, 5);
        Assert.False(w.SlopeOk);
        Assert.Equal("Slope under", DrainageSchedule.Check(w));
        // A 75 mm drain for the WC: smaller than its waste, and 2.2048 L/s at 2 % does not carry 2.5; 110 is suggested.
        f.Run("element.update", new JsonObject { ["id"] = wcRun, ["attrs"] = new JsonObject { ["slope"] = 0.02, ["size"] = 0.075 } });
        w = Drain(f, s).Runs.Single(r => r.RunId == wcRun);
        Assert.Equal(2.204778, w.Capacity, 5);
        Assert.False(w.SizeOk);
        Assert.False(w.CapacityOk);
        Assert.Equal(0.11, w.Suggested);
        Assert.Equal("Smaller than its waste", DrainageSchedule.Check(w));
    }

    [Fact]
    public void A_stack_over_its_capacity_is_flagged_and_the_users_values_replace_lapins()
    {
        var (f, s, _, wc, _, _, _) = Drains();
        // The WC given 4 L/s: ΣDU 4.5, 0.5 √4.5 = 1.06 < 4, so 4 L/s over the 110 stack's 3; 125 mm (4.5 L/s) is the smallest that carries it.
        f.Run("mep.setFixture", new JsonObject { ["id"] = wc, ["dischargeUnits"] = 4 });
        var st = Drain(f, s).Stacks.Single();
        Assert.Equal(4, st.Flow, 9);
        Assert.False(st.Ok);
        Assert.Equal(0.125, st.Suggested);
        // The user's frequency factor 2 (a congested use): 2 √4.5 = 4.2426 L/s.
        f.Run("mep.setPlumbingSettings", new JsonObject { ["systemId"] = s, ["settings"] = new JsonObject { ["frequency"] = 2 } });
        Assert.Equal(4.242641, Drain(f, s).Stacks.Single().Flow, 5);
        var indicative = PlumbingSettings.Indicative(f.Model.Get(s)!);
        Assert.DoesNotContain("frequency", indicative);
        Assert.Contains("manning", indicative);
        Assert.Throws<CommandException>(() => f.Run("mep.setPlumbingSettings", new JsonObject { ["systemId"] = s, ["settings"] = new JsonObject { ["manning"] = 1 } }));
    }

    [Fact]
    public void Ifc_and_the_schedules_carry_the_plumbing_results_in_lapins_own_sets()
    {
        var (f, s, _, _, _, wcRun, _) = Drains();
        var (wf, ws, _, trunk, _, _, _) = Network();
        var grid = new DrainageSchedule().Grid(f.Session.Reader);
        var row = grid.Rows.First(r => r[1] == f.Model.Get(wcRun)!.Name);
        Assert.Equal(["3", "2", "2.50", "110", "2", "1", "6.12", "110", "OK"], row.Skip(2));
        var water = new WaterSchedule().Grid(wf.Session.Reader);
        var wrow = water.Rows.First(r => r[1] == wf.Model.Get(trunk)!.Name);
        Assert.Equal("0.30", wrow[4]);
        Assert.Equal("16", wrow[10]);
        var ms = new MemoryStream();
        IfcExport.Write(f.Session, ms, "drainage.ifc");
        var sets = StepFile.Read(ms.ToArray()).OfType("IFCPROPERTYSET").Select(p => StepFile.Decode((string)p[2]!)).ToList();
        Assert.Contains("Lapin_DrainageRun", sets);
        Assert.Contains("Lapin_DrainageStack", sets);
        ms = new MemoryStream();
        IfcExport.Write(wf.Session, ms, "water.ifc");
        sets = StepFile.Read(ms.ToArray()).OfType("IFCPROPERTYSET").Select(p => StepFile.Decode((string)p[2]!)).ToList();
        Assert.Contains("Lapin_WaterRun", sets);
        Assert.Contains("Lapin_WaterFixture", sets);
        Assert.DoesNotContain(sets, x => x.StartsWith("Pset_Pipe", StringComparison.Ordinal) && x.Contains("Lapin"));
        _ = ws;
    }
}
