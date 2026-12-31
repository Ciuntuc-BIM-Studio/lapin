using System.Text.Json.Nodes;
using Lapin.Mep;
using Lapin.Platform;

namespace Lapin.Engine.Tests;

/// <summary>
/// Heating in the open module (docs/plan-mep.md H1, H2, decisions 3415–3419), its numbers worked by hand in the comments (Colebrook–White
/// solved apart). Lapin's indicative values: water 70/55 °C (ΔT 15 K), emitters rated at 75/65/20 °C with n 1.3; ρ 983 kg/m³,
/// ν 0.47 mm²/s, c 4.19 kJ/kg K, ε 0.007 mm; 10 kPa an emitter with its valve; the pump 10 % over; rooms at 20 °C, −15 °C outdoors.
/// </summary>
public sealed class MepHeatingTests
{
    static JsonObject On(string node) => new() { ["nodeId"] = node };

    [Fact]
    public void An_emitters_output_follows_its_log_mean_temperature_difference_and_the_water_carries_it_at_the_systems_delta_t()
    {
        var s = HeatingSettings.Default();
        // ΔTlm at the rating: 10 / ln(55 / 45) = 49.8329 K; at the design in a room at 20 °C: 15 / ln(50 / 35) = 42.0551 K.
        Assert.Equal(49.83289, HeatingCalc.Lmtd(75, 65, 20), 4);
        Assert.Equal(42.05510, HeatingCalc.Lmtd(70, 55, 20), 4);
        // 1200 W rated × (42.0551 / 49.8329)^1.3 = 962.44 W; in a bath at 24 °C (ΔTlm 37.65 K) 843.82 W.
        Assert.Equal(962.442, HeatingCalc.Output(1200, 20, s), 2);
        Assert.Equal(843.815, HeatingCalc.Output(1200, 24, s), 2);
        // 1000 W at ΔT 15 K: 1000 / (983 × 4190 × 15) m³/s = 0.0161861 L/s.
        Assert.Equal(0.0161861, HeatingCalc.Flow(1000, s), 6);
        // 10 kW in a 20 mm bore: 0.16186 L/s, v = 0.51522 m/s, Re = 21924, f = 0.026097, R = 170.24 Pa/m.
        Assert.Equal(170.239, HeatingCalc.Gradient(HeatingCalc.Flow(10000, s), 0.02, s), 2);
        // Water over the room by nothing: no output.
        Assert.Equal(0, HeatingCalc.Lmtd(70, 55, 60));
    }

    /// <summary>A boiler at the origin, a radiator A 10 m along x, a radiator B on a branch from 4 m; paired runs (flow and return).</summary>
    static (MepFixture F, string S, string Boiler, string Trunk, string Branch, string A, string B) Network()
    {
        var f = new MepFixture();
        var s = f.System(Services.Heating);
        var boiler = f.Node(s, "boiler", 0, 0.2);
        var a = f.Node(s, "radiator", 10, 0);
        var trunk = f.Draw(s, MepFixture.Pts((0, 0), (10, 0)), On(boiler), On(a));
        var b = f.Node(s, "radiator", 4, 3);
        var branch = f.Draw(s, MepFixture.Pts((4, 0), (4, 3)), new JsonObject { ["runId"] = trunk, ["at"] = new JsonArray(4.0, 0.0) }, On(b));
        return (f, s, boiler, trunk, branch, a, b);
    }

    [Fact]
    public void Each_emitters_flow_adds_along_the_pipes_the_pump_takes_the_critical_circuit_and_the_other_valves_throttle_the_rest()
    {
        var (f, s, boiler, trunk, branch, a, b) = Network();
        var h = HeatingCalc.Of(new ModelQuery(f.Model), f.Model.Get(s)!);
        Assert.Equal(boiler, h.Source);
        // No rooms: each radiator carries its own output at the rating room's 20 °C, 962.44 W (0.0155781 L/s).
        var ea = h.Emitters.Single(x => x.Id == a);
        Assert.Equal(962.442, ea.Output, 2);
        Assert.Equal(ea.Output, ea.Heat, 9);
        Assert.Equal(0.0155781, ea.Flow, 6);
        Assert.Equal(2 * 962.442, h.Heat, 2);
        var t = h.Runs.Single(r => r.RunId == trunk);
        Assert.Equal(2, t.Emitters);
        Assert.Equal(h.Heat, t.Heat, 9);
        // The branch: one radiator's 0.0155781 L/s in 20 mm, v = 0.049587 m/s, Re = 2110 (laminar: 64 / Re), R = 1.83277 Pa/m; flow and return both.
        var br = h.Runs.Single(r => r.RunId == branch);
        Assert.Equal(1.83277, br.Gradient, 4);
        Assert.Equal(1.832767 * 2 * br.Length / 1000, br.Friction, 6);
        Assert.True(br.Ok);
        // 20 mm is far over what so little needs: 12 mm is suggested (0.138 m/s).
        Assert.Equal(0.012, br.Suggested);
        // Each emitter needs its circuit's losses and its own 10 kPa; the critical one sets the pump (+ 10 %), the other's valve takes the rest.
        var eb = h.Emitters.Single(x => x.Id == b);
        Assert.Equal(ea.Loss + 10, ea.Needed, 9);
        var (crit, other) = ea.Needed >= eb.Needed ? (ea, eb) : (eb, ea);
        Assert.Equal(crit.Id, h.Critical);
        Assert.Equal(10, crit.Valve, 9);
        Assert.Equal(10 + crit.Needed - other.Needed, other.Valve, 9);
        // Kv = Q (m³/h) / √(Δp in bar).
        Assert.Equal(other.Flow * 3.6 / Math.Sqrt(other.Valve / 100), other.Kv, 9);
        Assert.Equal(crit.Needed * 1.1, h.PumpHead, 9);
        // The boiler's 24 kW is enough.
        Assert.Equal(24000, h.SourceDuty);
        Assert.True(h.SourceOk);
        // The user's own temperatures: 55/45 °C gives less (ΔTlm 29.72 K: 1200 × (29.72 / 49.83)^1.3 = 611.4 W).
        f.Run("mep.setHeatingSettings", new JsonObject { ["systemId"] = s, ["settings"] = new JsonObject { ["flowTemperature"] = 55, ["returnTemperature"] = 45 } });
        var low = HeatingCalc.Of(new ModelQuery(f.Model), f.Model.Get(s)!).Emitters.Single(x => x.Id == a);
        Assert.Equal(1200 * Math.Pow(HeatingCalc.Lmtd(55, 45, 20) / HeatingCalc.Lmtd(75, 65, 20), 1.3), low.Output, 6);
        Assert.Throws<CommandException>(() => f.Run("mep.setHeatingSettings", new JsonObject { ["systemId"] = s, ["settings"] = new JsonObject { ["returnTemperature"] = 60 } }));
    }

    [Fact]
    public void A_rooms_heat_loss_is_its_envelopes_u_a_delta_t_and_its_air_and_its_emitters_carry_their_share_of_it()
    {
        var f = new MepFixture();
        var walls = new List<string>();
        foreach (var (x1, y1, x2, y2) in new[] { (0.0, 0.0, 5.0, 0.0), (5.0, 0.0, 5.0, 4.0), (5.0, 4.0, 0.0, 4.0), (0.0, 4.0, 0.0, 0.0) })
            walls.Add((string)f.Run("architecture.addWall", new JsonObject { ["storeyId"] = f.Storey, ["x1"] = x1, ["y1"] = y1, ["x2"] = x2, ["y2"] = y2 })!["id"]!);
        f.Run("architecture.addWindow", new JsonObject { ["wallId"] = walls[0], ["x"] = 2.5, ["y"] = 0 });
        var room = (string)f.Run("architecture.addRoom", new JsonObject { ["storeyId"] = f.Storey, ["x"] = 2.5, ["y"] = 2, ["function"] = "Living", ["name"] = "Living" })!["id"]!;
        var s = f.System(Services.Heating);
        var rad = f.Node(s, "radiator", 2.5, 0.3);
        var boiler = f.Node(s, "boiler", 1, 2.2);
        f.Draw(s, MepFixture.Pts((1, 2), (2.5, 2), (2.5, 0.3)), On(boiler), On(rad));
        RoomHeat Room() => HeatingCalc.Rooms(new ModelQuery(f.Model)).Single(r => r.RoomId == room);
        var r0 = Room();
        Assert.Equal(20, r0.Temperature);
        Assert.True(r0.Heated);
        // Ventilation: 0.34 × 0.5 /h × V × (20 − (−15)).
        Assert.Equal(0.34 * 0.5 * r0.Volume * 35, r0.Ventilation, 6);
        // Transmission: Σ U A Δθ × factor over its envelope, each part's own; the window among them.
        Assert.True(r0.Transmission > 0);
        Assert.Equal(r0.Surfaces.Sum(x => x.Loss), r0.Transmission, 6);
        Assert.All(r0.Surfaces.Where(x => x.U != null), x => Assert.Equal(x.U!.Value * x.Area * (20 - x.Across) * x.Factor, x.Loss, 6));
        Assert.Contains(r0.Surfaces, x => x.Kind == "Window");
        // Every part faces outdoors or the ground: the loss scales with θi − θe (−20 °C: × 40 / 35).
        f.Run("mep.setRoomSettings", new JsonObject { ["settings"] = new JsonObject { ["outdoorTemperature"] = -20 } });
        var r1 = Room();
        Assert.Equal(r0.Transmission * 40 / 35, r1.Transmission, 6);
        Assert.Equal(r0.Ventilation * 40 / 35, r1.Ventilation, 6);
        // The radiator in it: 962.44 W against the room's load; its flow carries the whole load (the room's one emitter).
        Assert.Equal([rad], r1.Emitters);
        Assert.Equal(962.442, r1.Output, 2);
        Assert.Equal(r1.Output >= r1.Load, r1.Ok);
        var e = HeatingCalc.Of(new ModelQuery(f.Model), f.Model.Get(s)!).Emitters.Single(x => x.Id == rad);
        Assert.Equal(r1.Load, e.Heat, 6);
        Assert.Equal(room, e.RoomId);
        // The room's own temperature: 24 °C.
        f.Run("mep.setRoom", new JsonObject { ["id"] = room, ["temperature"] = 24 });
        Assert.Equal(r1.Ventilation * 44 / 40, Room().Ventilation, 6);
        // The query and the schedule.
        var of = (JsonObject)f.Session.Query("mep.heatingOf", new JsonObject { ["id"] = room })!;
        Assert.Equal("room", (string)of["kind"]!);
        var grid = new HeatLossSchedule().Grid(new ModelQuery(f.Model));
        Assert.Equal(2, grid.Rows.Count);
        Assert.Equal("Total", grid.Rows[^1][0]);
        // The whole-project answers kept for scripts (the interface asks per element): every room's loss, every system's result.
        var loss = f.Session.Query("mep.heatLoss", new JsonObject())!.AsArray();
        var mine = loss.Single(x => (string?)x!["id"] == room)!;
        Assert.Equal(Math.Round(Room().Load, 1), (double)mine["load"]!, 6);
        Assert.Equal(rad, (string?)mine["emitters"]![0]);
        var heating = f.Session.Query("mep.heating", new JsonObject { ["systemId"] = s })!.AsArray();
        Assert.Equal(boiler, (string?)Assert.Single(heating)!["source"]);
        Assert.Single(f.Session.Query("mep.heating", new JsonObject())!.AsArray());
        Assert.Throws<CommandException>(() => f.Session.Query("mep.heating", new JsonObject { ["systemId"] = room }));
    }

    [Fact]
    public void A_pitched_roof_loses_through_its_sloped_area()
    {
        var f = new MepFixture();
        foreach (var (x1, y1, x2, y2) in new[] { (0.0, 0.0, 5.0, 0.0), (5.0, 0.0, 5.0, 4.0), (5.0, 4.0, 0.0, 4.0), (0.0, 4.0, 0.0, 0.0) })
            f.Run("architecture.addWall", new JsonObject { ["storeyId"] = f.Storey, ["x1"] = x1, ["y1"] = y1, ["x2"] = x2, ["y2"] = y2 });
        JsonArray Outline() => new(new JsonArray(0.0, 0.0), new JsonArray(5.0, 0.0), new JsonArray(5.0, 4.0), new JsonArray(0.0, 4.0));
        // A floor and a roof whose every layer has a λ (Lapin's indicative ones by name), so nothing is left without U.
        var floor = (string)f.Run("architecture.createSlabType", new JsonObject
        {
            ["name"] = "Tiled floor", ["layers"] = new JsonArray(new JsonObject { ["material"] = "Ceramic tiles", ["thickness"] = 0.01 }, new JsonObject { ["material"] = "Screed", ["thickness"] = 0.06 },
                new JsonObject { ["material"] = "XPS", ["thickness"] = 0.1 }, new JsonObject { ["material"] = "Reinforced concrete", ["thickness"] = 0.15, ["core"] = true }),
        })!["id"]!;
        f.Run("architecture.addSlab", new JsonObject { ["storeyId"] = f.Storey, ["points"] = Outline(), ["typeId"] = floor });
        var roof = (string)f.Run("architecture.addRoof", new JsonObject { ["storeyId"] = f.Storey, ["points"] = Outline() })!["id"]!;
        f.Run("architecture.updateRoof", new JsonObject
        {
            ["id"] = roof, ["attrs"] = new JsonObject
            {
                ["layers"] = new JsonArray(new JsonObject { ["material"] = "Plasterboard", ["thickness"] = 0.0125 }, new JsonObject { ["material"] = "Mineral wool", ["thickness"] = 0.2 },
                    new JsonObject { ["material"] = "OSB", ["thickness"] = 0.018 }, new JsonObject { ["material"] = "Clay tile", ["thickness"] = 0.02 }),
            },
        });
        var room = (string)f.Run("architecture.addRoom", new JsonObject { ["storeyId"] = f.Storey, ["x"] = 2.5, ["y"] = 2, ["function"] = "Living", ["name"] = "Living" })!["id"]!;
        var q = new ModelQuery(f.Model);
        var live = new SessionQuery(f);
        var r = HeatingCalc.Rooms(live).Single(x => x.RoomId == room);
        var top = r.Surfaces.Single(x => x.Kind == "Roof");
        Assert.Equal(roof, top.ElementId);
        // Every plane of the hip roof at its pitch (its style's 28°): the covering over the room is its plan area / cos 28° = × 1.13257.
        var pitch = (f.Model.Get(roof)!.NumOrNull("pitch") ?? Lapin.Architecture.Roofs.Roof.DefaultPitch) * Math.PI / 180;
        Assert.Equal(1 / Math.Cos(pitch), HeatingCalc.RoofSlope(live, roof, [new(0, 0), new(5, 0), new(5, 4), new(0, 4)]), 3);
        Assert.Equal(top.Area / (1 / Math.Cos(pitch)), r.Area, 1);
        Assert.Equal(top.U!.Value * top.Area * 35, top.Loss, 6);
        // Without the roof's body (a model alone, no geometry), the plan area as before.
        Assert.Equal(1, HeatingCalc.RoofSlope(q, roof, [new(0, 0), new(5, 0), new(5, 4), new(0, 4)]));
        // Nothing of the room's envelope is left without U: walls, the floor slab and the roof all have their layers.
        Assert.Equal(0, r.MissingArea, 6);
    }

    sealed class SessionQuery(MepFixture f) : IQueryContext
    {
        public Lapin.Model.IModelView Model => f.Model;
        public IServices Services => f.Session.Catalog;
        public ElementGeometry? Geometry(string entityId) => f.Session.Geometry(entityId);
    }
}
