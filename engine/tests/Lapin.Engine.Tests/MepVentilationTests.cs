using System.Text.Json.Nodes;
using Lapin.Mep;
using Lapin.Platform;

namespace Lapin.Engine.Tests;

/// <summary>
/// Ventilation in the open module (docs/plan-mep.md V1, V2, decisions 3410–3414), its numbers worked by hand in the comments
/// (Colebrook–White solved apart, to convergence). Air at 20 °C, Lapin's indicative values: ρ 1.2 kg/m³, ν 15.1 mm²/s, ε 0.15 mm;
/// 3 m/s in a branch, 5 m/s in a trunk, 1 Pa/m; ζ 0.3 a bend, 0.7 a tee; 30 Pa a terminal; the fan 10 % over at η 0.5.
/// </summary>
public sealed class MepVentilationTests
{
    static JsonObject On(string node) => new() { ["nodeId"] = node };

    static AirSystem Air(MepFixture f, string s) => VentilationCalc.Of(f.Model, f.Model.Get(s)!);

    [Fact]
    public void The_friction_gradient_of_a_duct_is_darcy_weisbach_on_its_hydraulic_diameter()
    {
        var s = VentilationSettings.Default();
        // 30 L/s in a 125 mm duct: A = 0.0122718 m², v = 2.44462 m/s, Re = 20237, ε/d = 0.0012 → f = 0.028268; R = f ρ v² / 2d = 0.81089 Pa/m.
        Assert.Equal(2.44462, VentilationCalc.Velocity(30, 0.125, null), 5);
        Assert.Equal(0.810889, VentilationCalc.Gradient(30, 0.125, null, s), 5);
        // 60 L/s: v = 4.88924 m/s, Re = 40474, f = 0.025260, R = 2.89835 Pa/m; ρ v² / 2 = 14.3428 Pa.
        Assert.Equal(2.898351, VentilationCalc.Gradient(60, 0.125, null, s), 5);
        Assert.Equal(14.342800, VentilationCalc.Dynamic(60, 0.125, null, s), 5);
        // A rectangular duct 200 × 100 mm: A = 0.02 m², v = 3 m/s, Dh = 2 × 0.02 / 0.3 = 0.13333 m, Re = 26490, f = 0.026802, R = 1.08548 Pa/m.
        Assert.Equal(3, VentilationCalc.Velocity(60, 0.2, 0.1), 9);
        Assert.Equal(0.133333, VentilationCalc.Section(0.2, 0.1).Dh, 6);
        Assert.Equal(1.085479, VentilationCalc.Gradient(60, 0.2, 0.1, s), 5);
    }

    /// <summary>A supply fan whose way out is at the origin, a diffuser A 10 m along x, a diffuser B on a branch from 4 m; 30 L/s each.</summary>
    static (MepFixture F, string S, string Fan, string Trunk, string Branch, string A, string B) Network()
    {
        var f = new MepFixture();
        var s = f.System(Services.SupplyAir);
        var fan = f.Node(s, "fan", -0.15, 0);
        var a = f.Node(s, "diffuser", 10, 0);
        var trunk = f.Draw(s, MepFixture.Pts((0, 0), (10, 0)), On(fan), On(a));
        var b = f.Node(s, "diffuser", 4, 3);
        var branch = f.Draw(s, MepFixture.Pts((4, 0), (4, 3)), new JsonObject { ["runId"] = trunk, ["at"] = new JsonArray(4.0, 0.0) }, On(b));
        return (f, s, fan, trunk, branch, a, b);
    }

    [Fact]
    public void The_flows_add_along_the_ducts_and_the_fan_takes_the_critical_terminals_pressure_with_its_reserve()
    {
        var (f, s, fan, trunk, branch, a, b) = Network();
        var air = Air(f, s);
        Assert.Equal(fan, air.Fan);
        Assert.Equal(60, air.Flow, 9);
        // The whole-system answer kept for scripts (the interface asks per element, mep.ventilationOf): the same fan and flow.
        var report = Assert.Single(f.Session.Query("mep.ventilation", new JsonObject { ["systemId"] = s })!.AsArray())!;
        Assert.Equal(fan, (string?)report["fan"]);
        Assert.Equal(60, (double)report["flow"]!, 6);
        Assert.Contains(f.Session.Query("mep.ventilation", new JsonObject())!.AsArray(), x => (string?)x!["id"] == s);
        var t = air.Runs.Single(r => r.RunId == trunk);
        Assert.Equal(60, t.Flow, 9);
        Assert.Equal(2, t.Terminals);
        // A trunk (two terminals beyond it) is held to 5 m/s: 4.89 m/s is within; its 2.90 Pa/m is over 1 Pa/m, so 160 mm is suggested
        // (2.98 m/s, 0.855 Pa/m; 125 mm is the one over the rate).
        Assert.Equal(5, t.Limit);
        Assert.True(t.VelocityOk);
        Assert.False(t.FrictionOk);
        Assert.Equal(0.16, t.Suggested);
        // One tee on it (the branch at 4 m): 0.7 × 14.3428 = 10.040 Pa.
        Assert.Equal(10.03996, t.Fittings, 4);
        var br = air.Runs.Single(r => r.RunId == branch);
        // The branch: one terminal, 3 m/s; 2.44 m/s and 0.811 Pa/m are within both, and 100 mm would be over 3 m/s (3.82).
        Assert.Equal(30, br.Flow, 9);
        Assert.Equal(3, br.Limit);
        Assert.True(br.Ok);
        Assert.Equal(0.125, br.Suggested);
        // Terminal A: the tee, the trunk's first 4 m at 60 L/s and its last 6 m at 30 L/s, the plan stations scaled to its length as built.
        var k = t.Length / 10;
        var ta = air.Terminals.Single(x => x.Id == a);
        Assert.Equal(10.03996 + (2.898351 * 4 + 0.810889 * 6) * k, ta.Loss, 3);
        Assert.Equal(ta.Loss + 30, ta.Needed, 9);
        var tb = air.Terminals.Single(x => x.Id == b);
        Assert.Equal(10.03996 + 2.898351 * 4 * k + br.Friction + br.Fittings, tb.Loss, 3);
        var critical = new[] { ta, tb }.MaxBy(x => x.Needed)!;
        Assert.Equal(critical.Id, air.Critical);
        // The fan: the critical terminal's pressure + 10 %, its power Q Δp / η.
        Assert.Equal(critical.Needed * 1.1, air.FanPressure, 9);
        Assert.Equal(0.06 * critical.Needed * 1.1 / 0.5, air.Power, 9);
        // The role's fan moves 120 L/s: enough for 60.
        Assert.Equal(120, air.FanFlow);
        Assert.True(air.FanOk);
        // The user's own values: velocity alone (no friction rate) keeps the trunk's 125 mm.
        f.Run("mep.setVentilationSettings", new JsonObject { ["systemId"] = s, ["settings"] = new JsonObject { ["frictionRate"] = 0 } });
        Assert.True(Air(f, s).Runs.Single(r => r.RunId == trunk).Ok);
        Assert.Equal(0.125, Air(f, s).Runs.Single(r => r.RunId == trunk).Suggested);
        Assert.Throws<CommandException>(() => f.Run("mep.setVentilationSettings", new JsonObject { ["systemId"] = s, ["settings"] = new JsonObject { ["fanEfficiency"] = 2 } }));
    }

    [Fact]
    public void A_fan_moves_the_extract_air_in_an_extract_system()
    {
        var f = new MepFixture();
        var s = f.System(Services.ExtractAir);
        // The fan's way in at the origin, a grille 5 m along x giving its 30 L/s.
        var fan = f.Node(s, "fan", 0.15, 0);
        var g = f.Node(s, "grille", 5, 0);
        var run = f.Draw(s, MepFixture.Pts((5, 0), (0, 0)), On(g), On(fan));
        var air = Air(f, s);
        Assert.Equal(fan, air.Fan);
        Assert.Equal(30, air.Flow, 9);
        Assert.Equal(g, Assert.Single(air.Terminals).Id);
        Assert.Equal(30, Assert.Single(air.Runs).Flow, 9);
        Assert.Empty(air.Unreached);
        // The fan's ports are written in the system's service.
        var ports = new MepNetwork().PortsOf(f.Model, f.Model.Get(fan)!).ToList();
        Assert.All(ports, p => Assert.Equal("EXHAUST", p.SystemType));
        Assert.NotNull(run);
    }

    [Fact]
    public void A_rooms_air_is_the_largest_of_its_people_floor_and_air_changes_and_a_department_balances_supply_and_extract()
    {
        var f = new MepFixture();
        string Room(double x, double w, double d, string function) => (string)f.Run("architecture.addRoom", new JsonObject
        {
            ["storeyId"] = f.Storey, ["x1"] = x, ["y1"] = 0, ["x2"] = x + w, ["y2"] = d, ["name"] = function, ["function"] = function, ["department"] = "Ap 1",
        })!["id"]!;
        var living = Room(0, 5, 4, "Living");
        var bath = Room(6, 2, 2.5, "Bath");
        var supply = f.System(Services.SupplyAir);
        var extract = f.System(Services.ExtractAir);
        f.Node(supply, "diffuser", 2.5, 2);
        f.Node(extract, "grille", 7, 1.25);
        JsonObject Of(string id) => (JsonObject)f.Session.Query("mep.ventilationOf", new JsonObject { ["id"] = id })!;
        var l = (JsonObject)Of(living)["room"]!;
        var volume = (double)l["volume"]!;
        // 20 m² of living at 10 m² a person: 2 people × 7 L/s = 14 L/s, over half an air change of its volume.
        Assert.Equal("Living", (string)l["use"]!);
        Assert.Equal(2, (double)l["people"]!, 6);
        Assert.Equal(Math.Round(Math.Max(14, 0.5 * volume / 3.6), 2), (double)l["needSupply"]!, 6);
        Assert.Equal(30, (double)l["supply"]!, 6);
        Assert.True((bool)l["ok"]!);
        // The bath: the larger of 15 L/s and 8 air changes; its grille's 30 L/s.
        var bt = (JsonObject)Of(bath)["room"]!;
        var need = Math.Max(15, 8 * (double)bt["volume"]! / 3.6);
        Assert.Equal(Math.Round(need, 2), (double)bt["needExtract"]!, 6);
        Assert.Equal(30, (double)bt["extract"]!, 6);
        Assert.Equal(30 >= need - 1e-6, (bool)bt["extractOk"]!);
        // The department: 30 in, 30 out, balanced.
        var g = (JsonObject)Of(living)["group"]!;
        Assert.Equal(30, (double)g["supply"]!, 6);
        Assert.Equal(30, (double)g["extract"]!, 6);
        Assert.True((bool)g["balanced"]!);
        // Every room and department in one answer (kept for scripts): the same numbers.
        var all = (JsonObject)f.Session.Query("mep.airRooms", new JsonObject())!;
        Assert.Equal(30, (double)all["rooms"]!.AsArray().Single(x => (string?)x!["id"] == bath)!["extract"]!, 6);
        Assert.True((bool)Assert.Single(all["groups"]!.AsArray())!["balanced"]!);
        // A room's own people; the project's own rate for its use.
        f.Run("mep.setRoom", new JsonObject { ["id"] = living, ["occupants"] = 4 });
        Assert.Equal(Math.Round(Math.Max(28, 0.5 * volume / 3.6), 2), (double)((JsonObject)Of(living)["room"]!)["needSupply"]!, 6);
        f.Run("mep.setRoomSettings", new JsonObject { ["settings"] = new JsonObject { ["uses"] = new JsonObject { ["Living"] = new JsonObject { ["perPerson"] = 10 } } } });
        Assert.Equal(Math.Round(Math.Max(40, 0.5 * volume / 3.6), 2), (double)((JsonObject)Of(living)["room"]!)["needSupply"]!, 6);
        var settings = (JsonObject)f.Session.Query("mep.roomSettings", [])!;
        Assert.DoesNotContain("Living", ((JsonArray)settings["indicative"]!).Select(x => (string)x!));
        Assert.Contains("Bath", ((JsonArray)settings["indicative"]!).Select(x => (string)x!));
        // A diffuser short of its room: 40 L/s needed, 30 given.
        Assert.False((bool)((JsonObject)Of(living)["room"]!)["supplyOk"]!);
        // The schedule lists both rooms and the department's balance.
        var grid = new AirRoomSchedule().Grid(new ModelQuery(f.Model));
        Assert.Equal(3, grid.Rows.Count);
        Assert.Equal("Balanced", grid.Rows[^1][^1]);
        Assert.Throws<CommandException>(() => f.Run("mep.setRoomSettings", new JsonObject { ["settings"] = new JsonObject { ["uses"] = new JsonObject { ["Living"] = new JsonObject { ["speed"] = 1 } } } }));
    }
}
