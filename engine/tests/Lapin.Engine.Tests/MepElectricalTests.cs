using System.Text.Json.Nodes;
using Lapin.Ifc;
using Lapin.Mep;
using Lapin.Platform;

namespace Lapin.Engine.Tests;

/// <summary>
/// The electrical calculation in the open module (docs/plan-mep.md E2, decisions 3258–3260): connected and demand loads, currents and the
/// voltage drop of IEC 60364-5-52 Annex G, u = b (ρ₁ L / S cos φ + λ L sin φ) I, Δu % = 100 u / U₀, checked by hand below. The runs are
/// straight from port to port at one height (the boxes' ports at 1.40 m), so each run's length is its plan length.
/// </summary>
public sealed class MepElectricalTests
{
    static JsonObject On(string node) => new() { ["nodeId"] = node };

    /// <summary>A board at the origin (its outgoing port at 1.40 m) and the system it is in.</summary>
    static (MepFixture F, string System, string Board) Board()
    {
        var f = new MepFixture();
        var s = f.System(Services.Electrical);
        return (f, s, f.Node(s, "panel", 0, 0));
    }

    /// <summary>An outlet whose port stands at 1.40 m (its top: elevation 1.32 + 0.08), drawing <paramref name="watts"/>.</summary>
    static string Outlet(MepFixture f, string s, double x, double watts) => f.Node(s, "outlet", x, 0, new JsonObject { ["elevation"] = 1.32, ["duty"] = watts });

    static string Straight(MepFixture f, string s, double x0, double x1, string from, string to) =>
        f.Draw(s, MepFixture.Pts((x0, 0), (x1, 0)), On(from), On(to), new JsonObject { ["direct"] = true });

    static CircuitResult Circuit(MepFixture f, string s, string home) =>
        ElectricalCalc.Of(f.Model, f.Model.Get(s)!).Boards.SelectMany(b => b.Circuits).Single(c => c.Id == home);

    [Fact]
    public void One_outlet_ten_metres_away_at_cos_phi_one_drops_1_8_volts()
    {
        var (f, s, board) = Board();
        var a = Outlet(f, s, 10, 2300);
        var run = Straight(f, s, 0, 10, board, a);
        f.Run("mep.setCircuit", new JsonObject { ["runId"] = run, ["cosPhi"] = 1, ["demandFactor"] = 1, ["section"] = 2.5 });
        var c = Circuit(f, s, run);
        Assert.Equal(10, c.Length, 6);
        // I = 2300 / 230 = 10 A; u = 2 × 0.0225 × 10 / 2.5 × 10 = 1.8 V; 1.8 / 230 = 0.7826 %.
        Assert.Equal(2300, c.Connected, 6);
        Assert.Equal(10, c.Current, 6);
        Assert.Equal(1.8, c.Drop, 6);
        Assert.Equal(0.782609, c.DropPercent, 5);
        Assert.Equal(a, c.Farthest);
        Assert.Equal(ElectricalCalc.Power, c.Use);
        Assert.True(c.Ok);
    }

    [Fact]
    public void At_cos_phi_0_9_the_current_and_the_reactance_add_to_the_drop()
    {
        var (f, s, board) = Board();
        var run = Straight(f, s, 0, 10, board, Outlet(f, s, 10, 2300));
        f.Run("mep.setCircuit", new JsonObject { ["runId"] = run, ["demandFactor"] = 1 });
        var c = Circuit(f, s, run);
        // The system's cos φ 0.9 (indicative): I = 2300 / (230 × 0.9) = 11.111 A, sin φ = 0.43589;
        // u = 2 (0.0225 × 10 / 2.5 × 0.9 + 0.00008 × 10 × 0.43589) × 11.111 = 1.80775 V → 0.78598 %.
        Assert.Equal(11.111111, c.Current, 5);
        Assert.Equal(1.807749, c.Drop, 5);
        Assert.Equal(0.785978, c.DropPercent, 5);
        // The demand factor for power (0.5, indicative) halves the demand and the current the drop is worked out with.
        f.Run("mep.setCircuit", new JsonObject { ["runId"] = run, ["demandFactor"] = null });
        c = Circuit(f, s, run);
        Assert.Equal(1150, c.Demand, 6);
        Assert.Equal(1.807749 / 2, c.Drop, 5);
    }

    [Fact]
    public void Daisy_chained_outlets_each_piece_carries_what_lies_beyond_it()
    {
        var (f, s, board) = Board();
        var a = Outlet(f, s, 10, 1000);
        var b = Outlet(f, s, 20, 1000);
        var r1 = Straight(f, s, 0, 10, board, a);
        var r2 = Straight(f, s, 10, 20, a, b);
        f.Run("mep.setCircuit", new JsonObject { ["runId"] = r1, ["cosPhi"] = 1, ["demandFactor"] = 1, ["section"] = 2.5 });
        var c = Circuit(f, s, r1);
        // Run 1 carries 2000 W: 8.6957 A, u₁ = 0.18 × 8.6957 = 1.5652 V; run 2 carries 1000 W: 4.3478 A, u₂ = 0.7826 V;
        // at B: 2.3478 V = 1.0208 %.
        Assert.Equal(2000, c.Connected, 6);
        Assert.Equal(20, c.Length, 6);
        var p1 = c.Runs.Single(x => x.RunId == r1);
        var p2 = c.Runs.Single(x => x.RunId == r2);
        Assert.Equal(8.695652, p1.Current, 5);
        Assert.Equal(1.565217, p1.Drop, 5);
        Assert.Equal(4.347826, p2.Current, 5);
        Assert.Equal(2.347826, p2.DropAtEnd, 5);
        Assert.Equal(b, c.Farthest);
        Assert.Equal(1.020794, c.DropPercent, 5);
        Assert.Equal(1.565217, c.Drops[a], 5);
    }

    [Fact]
    public void Each_run_tells_its_demand_and_loads_beyond_it_for_modules_built_over_this_one()
    {
        // Decision 3269: RunsOf is the entry point a module over this one reads a run's demand and current from.
        var (f, s, board) = Board();
        var a = Outlet(f, s, 10, 1000);
        var b = Outlet(f, s, 20, 1000);
        var r1 = Straight(f, s, 0, 10, board, a);
        var r2 = Straight(f, s, 10, 20, a, b);
        var loose = f.Draw(s, MepFixture.Pts((0, 5), (4, 5)));
        f.Run("mep.setCircuit", new JsonObject { ["runId"] = r1, ["cosPhi"] = 1 });
        var runs = ElectricalCalc.RunsOf(ElectricalCalc.Of(f.Model, f.Model.Get(s)!));
        // The power circuit's demand factor 0.5 (indicative): 1000 W and 500 W demanded, at 230 V and cos φ 1.
        Assert.Equal(1000, runs[r1].Run.Demand, 6);
        Assert.Equal(2, runs[r1].Run.Loads);
        Assert.Equal(1000 / 230.0, runs[r1].Run.Current, 6);
        Assert.Equal(500, runs[r2].Run.Demand, 6);
        Assert.Equal(1, runs[r2].Run.Loads);
        Assert.Equal(r1, runs[r2].Circuit.Id);
        Assert.False(runs.ContainsKey(loose));
    }

    [Fact]
    public void A_three_phase_circuit_takes_root_three_and_the_line_voltage()
    {
        var (f, s, board) = Board();
        var run = Straight(f, s, 0, 10, board, Outlet(f, s, 10, 10000));
        f.Run("mep.setCircuit", new JsonObject { ["runId"] = run, ["phases"] = 3, ["cosPhi"] = 1, ["demandFactor"] = 1, ["section"] = 2.5 });
        var c = Circuit(f, s, run);
        // I = 10000 / (√3 × 400) = 14.4338 A; u = 1 × 0.0225 × 10 / 2.5 × 14.4338 = 1.29904 V → 0.5648 % of 230 V.
        Assert.Equal(14.433757, c.Current, 5);
        Assert.Equal(1.299038, c.Drop, 5);
        Assert.Equal(0.564799, c.DropPercent, 5);
    }

    [Fact]
    public void A_long_lighting_circuit_over_its_three_percent_is_flagged_and_the_users_limit_and_section_settle_it()
    {
        var (f, s, board) = Board();
        var light = f.Node(s, "light", 60, 0, new JsonObject { ["elevation"] = 1.3, ["duty"] = 1000 });
        var run = Straight(f, s, 0, 60, board, light);
        var c = Circuit(f, s, run);
        // Every load a light: a lighting circuit, 1.5 mm², factor 1, cos φ 0.9, limit 3 % (all indicative):
        // I = 4.8309 A; u = 2 (0.0225 × 60 / 1.5 × 0.9 + 0.00008 × 60 × 0.43589) × 4.8309 = 7.8463 V = 3.4114 % > 3 %.
        Assert.Equal(ElectricalCalc.Lighting, c.Use);
        Assert.Equal(1.5, c.Section);
        Assert.Equal(3.411436, c.DropPercent, 5);
        Assert.False(c.Ok);
        // The project's own limit, then a larger section for the run.
        f.Run("mep.setElectricalSettings", new JsonObject { ["systemId"] = s, ["settings"] = new JsonObject { ["limitLighting"] = 4 } });
        Assert.True(Circuit(f, s, run).Ok);
        f.Run("mep.setElectricalSettings", new JsonObject { ["systemId"] = s, ["settings"] = new JsonObject { ["limitLighting"] = null } });
        f.Run("mep.setCircuit", new JsonObject { ["runId"] = run, ["section"] = 2.5 });
        Assert.True(Circuit(f, s, run).Ok);
        var settings = (JsonObject)f.Session.Query("mep.electricalSettings", new JsonObject { ["systemId"] = s })!;
        Assert.Contains(settings["indicative"]!.AsArray(), k => (string?)k == "limitLighting");
        Assert.Throws<CommandException>(() => f.Run("mep.setElectricalSettings", new JsonObject { ["systemId"] = s, ["settings"] = new JsonObject { ["cosPhi"] = 2 } }));
    }

    [Fact]
    public void A_board_sums_its_circuits_with_its_diversity_and_a_box_counts_its_devices()
    {
        var (f, s, board) = Board();
        var homes = new List<string>();
        for (var i = 1; i <= 4; i++)
        {
            var o = f.Node(s, "outlet", 3 * i, 0, new JsonObject { ["elevation"] = 1.32, ["duty"] = 1000 });
            var run = f.Draw(s, MepFixture.Pts((0, 0), (3 * i, 0)), On(board), On(o), new JsonObject { ["direct"] = true });
            f.Run("mep.setCircuit", new JsonObject { ["runId"] = run, ["demandFactor"] = 1 });
            homes.Add(run);
        }
        var b = ElectricalCalc.Of(f.Model, f.Model.Get(s)!).Boards.Single();
        // Four circuits of 1000 W: 4000 W connected; four circuits take 0.8 (indicative, IEC 61439): 3200 W; I = 3200 / (230 × 0.9) = 15.459 A.
        Assert.Equal(4, b.Circuits.Count);
        Assert.Equal(4000, b.Connected, 6);
        Assert.Equal(0.8, b.Diversity, 6);
        Assert.Equal(3200, b.Demand, 6);
        Assert.Equal(15.458937, b.Current, 5);
        f.Run("mep.setBoard", new JsonObject { ["id"] = board, ["diversity"] = 1 });
        Assert.Equal(4000, ElectricalCalc.Of(f.Model, f.Model.Get(s)!).Boards.Single().Demand, 6);
        // A mounting box with two sockets of Lapin's (100 W and 200 W, indicative) on a fifth circuit: its load is theirs.
        var box = f.Node(s, Frames.Role, 0, 5, new JsonObject { ["elevation"] = 1.365 });
        f.Run("mep.fitDevice", new JsonObject { ["frameId"] = box, ["kind"] = "socket" });
        f.Run("mep.fitDevice", new JsonObject { ["frameId"] = box, ["kind"] = "doubleSocket" });
        var run5 = f.Draw(s, MepFixture.Pts((0, 0), (0, 5)), On(board), On(box), new JsonObject { ["direct"] = true });
        var c5 = Circuit(f, s, run5);
        Assert.Equal(300, c5.Connected, 6);
        Assert.Equal([box], c5.Loads);
        var of = (JsonObject)f.Session.Query("mep.electricalOf", new JsonObject { ["id"] = Frames.DevicesIn(f.Model, f.Model.Get(box)!)[0].Id })!;
        Assert.Equal("load", (string?)of["kind"]);
        Assert.Equal(c5.Name, (string?)of["circuit"]!["name"]);
        // Nothing on a board: listed as unreached.
        var lone = f.Node(s, "outlet", 30, 30);
        Assert.Contains(lone, ElectricalCalc.Of(f.Model, f.Model.Get(s)!).Unreached);
    }

    [Fact]
    public void A_branch_off_a_runs_span_takes_the_trunks_drop_up_to_its_tee()
    {
        var (f, s, board) = Board();
        var a = Outlet(f, s, 10, 1000);
        var trunk = Straight(f, s, 0, 10, board, a);
        var b = f.Node(s, "outlet", 4, 3, new JsonObject { ["duty"] = 1000 });
        var branch = f.Draw(s, MepFixture.Pts((4, 0), (4, 3)), new JsonObject { ["runId"] = trunk, ["at"] = new JsonArray(4.0, 0.0) }, On(b));
        f.Run("mep.setCircuit", new JsonObject { ["runId"] = trunk, ["cosPhi"] = 1, ["demandFactor"] = 1, ["section"] = 2.5 });
        var c = Circuit(f, s, trunk);
        Assert.Equal(2000, c.Connected, 6);
        // The trunk's first 4 m carry both outlets (8.6957 A), its last 6 m only A (4.3478 A); the branch carries B over its own length.
        double U(double l, double i) => 2 * 0.0225 * l / 2.5 * i;
        var branchLength = MepRunSchedule.Length(f.Model, f.Model.Get(branch)!, Runs.SettingOf(f.Model, f.Model.Get(branch)!));
        var atTee = U(4, 2000 / 230.0);
        Assert.Equal(atTee + U(6, 1000 / 230.0), c.Drops[a], 6);
        Assert.Equal(atTee + U(branchLength, 1000 / 230.0), c.Drops[b], 6);
    }

    [Fact]
    public void A_run_between_two_boards_is_the_circuit_of_the_one_it_leaves_and_feeds_the_other_with_its_demand()
    {
        var (f, s, board) = Board();
        // A sub-board 10 m away (its incoming port on its top, at 1.70 m), one outlet of 2000 W on it 5 m further.
        var sub = f.Node(s, "panel", 10, 0);
        var feeder = f.Draw(s, MepFixture.Pts((0, 0), (10, 0)), On(board), On(sub));
        var o = f.Node(s, "outlet", 15, 0, new JsonObject { ["duty"] = 2000 });
        var leg = f.Draw(s, MepFixture.Pts((10, 0), (15, 0)), On(sub), On(o));
        f.Run("mep.setCircuit", new JsonObject { ["runId"] = leg, ["demandFactor"] = 1 });
        f.Run("mep.setCircuit", new JsonObject { ["runId"] = feeder, ["demandFactor"] = 1 });
        var boards = ElectricalCalc.Of(f.Model, f.Model.Get(s)!).Boards;
        var main = boards.Single(b => b.Id == board);
        var below = boards.Single(b => b.Id == sub);
        // Counted once: the main board's circuit, its load the sub-board's demand (2000 W, one circuit at diversity 1).
        Assert.Equal([feeder], main.Circuits.Select(c => c.Id));
        Assert.Equal([leg], below.Circuits.Select(c => c.Id));
        Assert.Equal(2000, below.Demand, 6);
        Assert.Equal(2000, main.Circuits[0].Connected, 6);
        Assert.Equal([sub], main.Circuits[0].Loads);
    }

    [Fact]
    public void Ifc_writes_the_results_as_lapin_sets_and_each_circuit_as_a_distribution_circuit()
    {
        var (f, s, board) = Board();
        var run = Straight(f, s, 0, 10, board, Outlet(f, s, 10, 2300));
        f.Run("mep.setCircuit", new JsonObject { ["runId"] = run, ["circuit"] = "C1", ["cosPhi"] = 1, ["demandFactor"] = 1, ["section"] = 2.5 });
        var ms = new MemoryStream();
        IfcExport.Write(f.Session, ms, "electrical.ifc");
        var ifc = StepFile.Read(ms.ToArray());
        var sets = ifc.OfType("IFCPROPERTYSET").Select(p => StepFile.Decode((string)p[2]!)).ToList();
        Assert.Contains("Lapin_ElectricalCircuit", sets);
        Assert.Contains("Lapin_ElectricalRun", sets);
        Assert.Contains("Lapin_ElectricalBoard", sets);
        Assert.DoesNotContain(sets, x => x.StartsWith("Pset_Electrical", StringComparison.Ordinal));
        var circuit = Assert.Single(ifc.OfType("IFCDISTRIBUTIONCIRCUIT"));
        Assert.Contains("C1", StepFile.Decode((string)circuit[2]!));
        var drop = ifc.OfType("IFCPROPERTYSINGLEVALUE").First(p => StepFile.Decode((string)p[0]!) == "VoltageDropPercent");
        Assert.NotNull(drop);
        // The schedule's row for the circuit.
        var grid = new CircuitSchedule().Grid(f.Session.Reader);
        var row = grid.Rows.First(r => r[1] == "C1");
        Assert.Equal("10.0", row[8]);
        Assert.Equal("20", row[10]);
        Assert.Equal("1.5", row[11]);
        Assert.Equal("0.78", row[13]);
        Assert.Equal("OK", row[15]);
    }

    [Fact]
    public void A_cable_is_checked_against_the_current_its_section_carries_and_the_smallest_that_carries_it_is_suggested()
    {
        // Decision 3270: the cables' currents are the system's table (Lapin's own indicative ladder: copper 1.5:16, 2.5:20, 4:25, 6:32…).
        var (f, s, board) = Board();
        var a = Outlet(f, s, 10, 2300);
        var run = Straight(f, s, 0, 10, board, a);
        f.Run("mep.setCircuit", new JsonObject { ["runId"] = run, ["cosPhi"] = 1, ["demandFactor"] = 1, ["section"] = 2.5 });
        // 2300 W at 230 V: 10 A; 2.5 mm² copper carries 20 A; the smallest that carries 10 A is 1.5 mm² (16 A).
        var c = Circuit(f, s, run);
        Assert.Equal(20, c.Capacity);
        Assert.Equal(1.5, c.Suggested);
        Assert.True(c.CableOk);
        // 7000 W: 30.4348 A, over 2.5 mm²'s 20 A; 6 mm² (32 A) carries it. The run says the same of its own piece.
        f.Run("element.update", new JsonObject { ["id"] = a, ["attrs"] = new JsonObject { ["duty"] = 7000 } });
        c = Circuit(f, s, run);
        Assert.Equal(30.434783, c.Current, 5);
        Assert.False(c.CableOk);
        Assert.Equal(6, c.Suggested);
        Assert.False(c.Runs.Single().CableOk);
        Assert.Equal("Cable over", CircuitSchedule.Check(c.Ok, c.CableOk));
        // A section between rows takes the row under it (3 mm²: 2.5 mm²'s 20 A); aluminium its own table (16 mm²: 50 A; 30.4 A needs 10 mm², 40 A).
        f.Run("mep.setCircuit", new JsonObject { ["runId"] = run, ["section"] = 3 });
        Assert.Equal(20, Circuit(f, s, run).Capacity);
        f.Run("mep.setCircuit", new JsonObject { ["runId"] = run, ["section"] = 16, ["conductor"] = "aluminium" });
        c = Circuit(f, s, run);
        Assert.Equal(50, c.Capacity);
        Assert.Equal(10, c.Suggested);
        // The user's own table: 2.5 mm² carrying 32 A takes 30.4 A.
        f.Run("mep.setElectricalSettings", new JsonObject { ["systemId"] = s, ["settings"] = new JsonObject { ["capacityCopper"] = new JsonArray(new JsonArray(1.5, 20), new JsonArray(2.5, 32)) } });
        f.Run("mep.setCircuit", new JsonObject { ["runId"] = run, ["section"] = 2.5, ["conductor"] = "copper" });
        c = Circuit(f, s, run);
        Assert.Equal(32, c.Capacity);
        Assert.True(c.CableOk);
        Assert.Contains("capacityAluminium", ElectricalSettings.Indicative(f.Model.Get(s)!));
        Assert.DoesNotContain("capacityCopper", ElectricalSettings.Indicative(f.Model.Get(s)!));
        // Over the table's largest section: no suggestion.
        f.Run("element.update", new JsonObject { ["id"] = a, ["attrs"] = new JsonObject { ["duty"] = 9000 } });
        Assert.Null(Circuit(f, s, run).Suggested);
    }

    [Fact]
    public void A_board_over_its_rated_current_is_overloaded()
    {
        // Decision 3270: 7000 W at cos φ 1, demand factor 1, one circuit: 30.4348 A against a rating of 25 A.
        var (f, s, board) = Board();
        var run = Straight(f, s, 0, 10, board, Outlet(f, s, 10, 7000));
        f.Run("mep.setCircuit", new JsonObject { ["runId"] = run, ["cosPhi"] = 1, ["demandFactor"] = 1 });
        f.Run("mep.setElectricalSettings", new JsonObject { ["systemId"] = s, ["settings"] = new JsonObject { ["cosPhi"] = 1 } });
        var b = ElectricalCalc.Of(f.Model, f.Model.Get(s)!).Boards.Single();
        Assert.Null(b.Rating);
        Assert.False(b.Overloaded);
        f.Run("mep.setBoard", new JsonObject { ["id"] = board, ["rating"] = 25 });
        b = ElectricalCalc.Of(f.Model, f.Model.Get(s)!).Boards.Single();
        Assert.Equal(30.434783, b.Current, 5);
        Assert.True(b.Overloaded);
        f.Run("mep.setBoard", new JsonObject { ["id"] = board, ["rating"] = 32 });
        Assert.False(ElectricalCalc.Of(f.Model, f.Model.Get(s)!).Boards.Single().Overloaded);
        Assert.Throws<CommandException>(() => f.Run("mep.setBoard", new JsonObject { ["id"] = board, ["rating"] = -1 }));
    }
}
