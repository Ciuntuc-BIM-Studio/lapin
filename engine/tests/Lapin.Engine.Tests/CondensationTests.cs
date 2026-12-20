using System.Text.Json.Nodes;
using Lapin.Architecture;
using Lapin.Model;
using Lapin.Platform;

namespace Lapin.Engine.Tests;

/// <summary>
/// Interstitial condensation by the Glaser method (EN ISO 13788 § 6, issue #262 stage 1), against numbers worked out by hand:
/// p_sat after Annex E, θ by the share of R passed, p the tightest line from p_i to p_e under every interface's p_sat over s′ = Σ μ·d,
/// g_c = δ0 (slope out − slope in) at a bend, δ0 = 2·10⁻¹⁰ kg/(m·s·Pa); the inner surface's f_Rsi with Rsi 0.25 against mould's f_Rsi,min.
/// </summary>
public sealed class CondensationTests
{
    static Fixture F() => new(new ArchitectureModule());

    static JsonObject P(string pset, string name, double value) => new() { ["pset"] = pset, ["name"] = name, ["value"] = value };

    static void Data(Fixture f, string material, double lambda, double? mu)
    {
        var ps = new JsonArray(P("Pset_MaterialThermal", "ThermalConductivity", lambda));
        if (mu is { } m) ps.Add(P("Pset_MaterialHygroscopic", "UpperVaporResistanceFactor", m));
        f.Run("material.setData", new JsonObject { ["id"] = Materials.Find(f.Model, material)!.Id, ["params"] = ps });
    }

    /// <summary>
    /// A brick wall insulated on the inside, no vapour control, from outside to inside: Render 20 (λ 0.87, μ 15), Brick 240 (core, λ 0.80, μ 10),
    /// Mineral wool 80 (λ 0.04, μ 1), Gypsum board 12.5 (λ 0.25, μ 10).
    /// </summary>
    static (Fixture F, string Type) Inside()
    {
        var f = F();
        var type = f.Type("Brick, insulated inside", ("Render", 0.02, false), ("Brick", 0.24, true), ("Mineral wool", 0.08, false), ("Gypsum board", 0.0125, false));
        Data(f, "Render", 0.87, 15);
        Data(f, "Brick", 0.80, 10);
        Data(f, "Mineral wool", 0.04, 1);
        Data(f, "Gypsum board", 0.25, 10);
        return (f, type);
    }

    [Fact]
    public void Saturation_pressure_follows_annex_e_over_water_and_ice()
    {
        Assert.Equal(2336.95, Condensation.SaturationPressure(20), 2);   // 610.5·exp(17.269·20/257.3)
        Assert.Equal(610.5, Condensation.SaturationPressure(0), 9);
        Assert.Equal(259.33, Condensation.SaturationPressure(-10), 2);   // 610.5·exp(21.875·(−10)/255.5)
        Assert.Equal(12.6246, Condensation.DewPoint(1168.4756 / 0.8), 3);
        Assert.Equal(-10, Condensation.DewPoint(Condensation.SaturationPressure(-10)), 9);
    }

    [Fact]
    public void A_wall_insulated_inside_condenses_on_the_cold_face_of_the_wool_at_the_hand_computed_rate()
    {
        var (f, type) = Inside();
        var c = Condensation.Of(f.Model, f.Model.Get(type)!)!;
        Assert.True(c.Complete);
        // Lapin's design condition: 20 °C 50 %, −10 °C 80 %, indicative.
        Assert.Equal(new CondensationConditions(20, 50, -10, 80, 0.25), c.Conditions);
        Assert.Equal("lapin", c.ConditionsFrom);
        Assert.True(c.Indicative);
        // p_i = 0.5 × 2336.95 = 1168.48 Pa, p_e = 0.8 × 259.33 = 207.47 Pa.
        Assert.Equal(1168.476, c.PI, 2);
        Assert.Equal(207.467, c.PE, 2);
        // From inside: gypsum, wool, brick, render. R total = 0.13 + 0.05 + 2.0 + 0.3 + 0.022989 + 0.04 = 2.542989.
        Assert.Equal(["Gypsum board", "Mineral wool", "Brick", "Render"], c.Layers.Select(l => l.Name));
        Assert.Equal(2.542989, c.RTotal, 5);
        // s′: 0, 0.125, 0.205, 2.605, 2.905 m; θ: 18.4664, 17.8765, −5.7178, −9.2569, −9.5281 °C.
        Assert.Equal([0, 0.125, 0.205, 2.605, 2.905], c.Interfaces.Select(i => Math.Round(i.S, 6)));
        Assert.Equal([18.4664, 17.8765, -5.7178, -9.2569, -9.5281], c.Interfaces.Select(i => Math.Round(i.Theta, 4)));
        Assert.Equal(377.21, c.Interfaces[2].PSat, 1);
        // One plane, the wool against the brick: p there is p_sat; in 7.71963e-7, out 1.25739e-8, g_c = 7.59389e-7 kg/(m²·s) = 2.7338 g/(m²·h).
        var plane = Assert.Single(c.Interfaces, i => i.Condenses);
        Assert.Equal(2, plane.Position);
        Assert.Equal(c.Layers[1].Index, plane.Inside);
        Assert.Equal(c.Layers[2].Index, plane.Outside);
        Assert.Equal(plane.PSat, plane.P!.Value, 6);
        Assert.Equal(7.59389e-7, plane.Rate!.Value, 11);
        Assert.Equal(2.7338, c.Rate * 3.6e6, 3);
        // p is under p_sat everywhere, and on the straight line from the plane to p_e at the brick/render interface: 377.21 − 169.75 × 2.4/2.7.
        Assert.All(c.Interfaces, i => Assert.True(i.P <= i.PSat + 1e-6));
        Assert.Equal(377.2139 - (377.2139 - 207.4666) * 2.4 / 2.7, c.Interfaces[3].P!.Value, 3);
        // The inner surface: f_Rsi = (2.662989 − 0.25)/2.662989 = 0.90612; f_Rsi,min = (12.6246 + 10)/30 = 0.75415: no mould risk.
        Assert.Equal(0.90612, c.FRsi!.Value, 5);
        Assert.Equal(0.75415, c.FRsiMin!.Value, 5);
        Assert.False(c.MouldRisk);
        Assert.False(c.SurfaceCondensation);
        // The query gives the same.
        var q = (JsonObject)f.Session.Query("thermal.condensation", new JsonObject { ["id"] = type })!;
        Assert.True((bool)q["condenses"]!);
        Assert.Equal(2.734, (double)q["perHour"]!, 3);
        Assert.Equal(5, ((JsonArray)q["interfaces"]!).Count);
    }

    [Fact]
    public void Insulation_outside_does_not_condense_and_a_vapour_barrier_stops_the_inside_case()
    {
        var f = F();
        var etics = f.Type("ETICS", ("Render", 0.01, false), ("EPS", 0.10, false), ("Brick", 0.25, true), ("Plaster", 0.015, false));
        Data(f, "Render", 0.87, 15);
        Data(f, "EPS", 0.04, 60);
        Data(f, "Brick", 0.80, 10);
        Data(f, "Plaster", 0.87, 10);
        var c = Condensation.Of(f.Model, f.Model.Get(etics)!)!;
        Assert.False(c.Condenses);
        Assert.Equal(0, c.Rate);
        // p is the straight line from p_i to p_e over s′ = 8.8 m: at the EPS/render interface (8.65) 1168.48 − 961.01 × 8.65/8.8 = 223.85 Pa < 271.42.
        Assert.Equal(1168.4756 - (1168.4756 - 207.4666) * 8.65 / 8.8, c.Interfaces[3].P!.Value, 3);
        Assert.Equal(271.42, c.Interfaces[3].PSat, 1);

        // A PE foil (0.2 mm, μ 100 000: sd 20 m) behind the gypsum board: the line runs straight, nothing condenses.
        var (g, type) = Inside();
        var withFoil = g.Type("Brick, inside with foil", ("Render", 0.02, false), ("Brick", 0.24, true), ("Mineral wool", 0.08, false), ("PE foil", 0.0002, false), ("Gypsum board", 0.0125, false));
        Data(g, "PE foil", 0.33, 100000);
        var foil = Condensation.Of(g.Model, g.Model.Get(withFoil)!)!;
        Assert.Equal(22.905, foil.Interfaces[^1].S, 6);
        Assert.False(foil.Condenses);
        Assert.True(Condensation.Of(g.Model, g.Model.Get(type)!)!.Condenses);
    }

    [Fact]
    public void A_layer_without_mu_takes_lapins_indicative_one_by_name_or_is_named_missing()
    {
        var f = F();
        var type = f.Type("Plain", ("Render", 0.02, false), ("Mystery board", 0.05, false), ("Brick", 0.24, true));
        Data(f, "Render", 0.87, null);
        Data(f, "Mystery board", 0.10, null);
        Data(f, "Brick", 0.80, 10);
        var c = Condensation.Of(f.Model, f.Model.Get(type)!)!;
        var render = c.Layers.Single(l => l.Name == "Render");
        Assert.Equal(("indicative", 10.0, "lime-cement plaster"), (render.MuSource, render.Mu!.Value, render.MuAs!));
        Assert.Equal("material", c.Layers.Single(l => l.Name == "Brick").MuSource);
        Assert.Equal(["Mystery board (μ)"], c.Missing);
        Assert.All(c.Interfaces, i => Assert.Null(i.P));
        // The thermal section's μ stays the material's own, never indicative (PR #247).
        Assert.Empty(Thermal.Of(f.Model, f.Model.Get(type)!)!.Layers[0].Mu!);
        // Without Lapin's indicative values, the render is missing too.
        f.Run("thermal.setSettings", new JsonObject { ["indicative"] = false });
        Assert.Equal(["Render (μ)", "Mystery board (μ)"], Condensation.Of(f.Model, f.Model.Get(type)!)!.Missing.OrderBy(x => x.StartsWith("Mystery")));
        Assert.Equal(1.0, Condensation.IndicativeMu("Vată minerală")!.Value.Mu);
        Assert.Equal(60.0, Condensation.IndicativeMu("Polistiren expandat EPS")!.Value.Mu);
        Assert.Null(Condensation.IndicativeMu("Material"));
    }

    [Fact]
    public void The_design_condition_is_the_projects_over_lapins_and_a_types_over_the_projects()
    {
        var (f, type) = Inside();
        f.Run("thermal.setSettings", new JsonObject { ["condensation"] = new JsonObject { ["thetaE"] = -15, ["rhI"] = 60 } });
        var s = (JsonObject)f.Session.Query("thermal.settings", new JsonObject())!;
        Assert.Equal(-15, (double)s["condensation"]!["conditions"]!["thetaE"]!);
        Assert.Equal(20, (double)s["condensation"]!["conditions"]!["thetaI"]!);
        Assert.True((bool)s["condensation"]!["own"]!);
        var c = Condensation.Of(f.Model, f.Model.Get(type)!)!;
        Assert.Equal(new CondensationConditions(20, 60, -15, 80, 0.25), c.Conditions);
        Assert.Equal("project", c.ConditionsFrom);
        // p_i = 0.6 × 2336.95 = 1402.17 Pa; p_e = 0.8 × p_sat(−15) = 0.8 × 165.31.
        Assert.Equal(0.6 * Condensation.SaturationPressure(20), c.PI, 9);
        Assert.Equal(0.8 * Condensation.SaturationPressure(-15), c.PE, 9);
        // The type's own, and the wall reads it through its type.
        f.Run("thermal.setCondensation", new JsonObject { ["ids"] = new JsonArray(type), ["conditions"] = new JsonObject { ["thetaI"] = 22 } });
        var wall = f.Wall(0, 0, 5, 0, type);
        var w = Condensation.Of(f.Model, f.Model.Get(wall)!)!;
        Assert.Equal(new CondensationConditions(22, 60, -15, 80, 0.25), w.Conditions);
        Assert.Equal("type", w.ConditionsFrom);
        // Back to the project's, then to Lapin's.
        f.Run("thermal.setCondensation", new JsonObject { ["ids"] = new JsonArray(type), ["conditions"] = null });
        Assert.Equal("project", Condensation.Of(f.Model, f.Model.Get(wall)!)!.ConditionsFrom);
        f.Run("thermal.setSettings", new JsonObject { ["condensation"] = null });
        Assert.Equal(Condensation.Default, Condensation.Of(f.Model, f.Model.Get(wall)!)!.Conditions);
        // Wrong values are refused.
        Assert.ThrowsAny<Exception>(() => f.Run("thermal.setSettings", new JsonObject { ["condensation"] = new JsonObject { ["rhI"] = 120 } }));
        Assert.ThrowsAny<Exception>(() => f.Run("thermal.setCondensation", new JsonObject { ["ids"] = new JsonArray(type), ["conditions"] = new JsonObject { ["thetaX"] = 1 } }));
    }

    // ─── the monthly method (stage 2)

    static JsonArray Year(Func<int, (double ThetaE, double RhE)> month) =>
        new([.. Enumerable.Range(0, 12).Select(i => (JsonNode)new JsonObject { ["thetaE"] = month(i).ThetaE, ["rhE"] = month(i).RhE })]);

    /// <summary>
    /// The wall insulated inside, cold only in November and December (−10 °C 80 %, the stage-1 rate g_c = 7.59389·10⁻⁷ kg/(m²·s)), the other months
    /// at 20 °C 70 % outside (θ 20 °C throughout, p_sat 2336.95 Pa, p_i 1168.48, p_e 1635.87). The cycle starts in November: 30 d → 1968.34 g/m²,
    /// December 31 d → 4002.28 g/m². In January the wet wool/brick interface (s′ 0.205 of 2.905 m) is held at p_sat: g = δ0 ((1635.87 − 2336.95)/2.7
    /// − (2336.95 − 1168.48)/0.205) = −1.19191·10⁻⁶ kg/(m²·s), 31 d → −3192.41 g/m², 809.88 left; February dries it (28 d could take 2883.5).
    /// </summary>
    [Fact]
    public void The_monthly_method_accumulates_in_winter_and_dries_out_at_the_hand_computed_rates()
    {
        var (f, type) = Inside();
        var months = Year(i => i >= 10 ? (-10, 80) : (20, 70));
        var r = (JsonObject)f.Session.Query("thermal.condensationMonthly", new JsonObject { ["id"] = type, ["months"] = months })!;
        Assert.True(r["condenses"]!.GetValue<bool>());
        Assert.Equal(11, r["startMonth"]!.GetValue<int>());
        var m = r["months"]!.AsArray();
        Assert.Equal(12, m.Count);
        Assert.Equal(1968.34, m[10]!["amount"]!.GetValue<double>(), 1);
        Assert.Equal(4002.28, m[11]!["amount"]!.GetValue<double>(), 1);
        Assert.Equal(-1.19191e-6, m[0]!["rate"]!.GetValue<double>(), 10);
        Assert.Equal(-3192.41, m[0]!["change"]!.GetValue<double>(), 1);
        Assert.Equal(809.88, m[0]!["amount"]!.GetValue<double>(), 1);
        Assert.Equal(0, m[1]!["amount"]!.GetValue<double>());
        Assert.Equal(-809.88, m[1]!["change"]!.GetValue<double>(), 1);
        // The condensate lies at the wool/brick interface only (position 2).
        Assert.Equal(809.88, m[0]!["perInterface"]![2]!.GetValue<double>(), 1);
        Assert.Equal(4002.28, r["maxAmount"]!.GetValue<double>(), 1);
        Assert.Equal(12, r["maxMonth"]!.GetValue<int>());
        Assert.True(r["driesOut"]!.GetValue<bool>());
        // The inside of every month is the element's design condition's (20 °C 50 %), the outside the month's.
        Assert.Equal(50, m[3]!["conditions"]!["rhI"]!.GetValue<double>());
        Assert.Equal(70, m[3]!["conditions"]!["rhE"]!.GetValue<double>());
    }

    /// <summary>
    /// A winter over the new year (cold in November, December and January, the rest at 20 °C 70 %): the cycle starts in November, the first
    /// month that condenses after one that does not, never in January with the element taken dry. November 1968.34, December 4002.28, January
    /// + 31 d × 86400 s × 7.59389·10⁻⁷ = 2033.94 → 6036.22 g/m² (the most); February dries 28 d × 86400 × 1.19191·10⁻⁶ = 2883.47 → 3152.75;
    /// March (31 d could take 3192.41) dries it out.
    /// </summary>
    [Fact]
    public void The_monthly_method_starts_a_winter_over_the_new_year_in_its_autumn()
    {
        var (f, type) = Inside();
        var r = (JsonObject)f.Session.Query("thermal.condensationMonthly", new JsonObject { ["id"] = type, ["months"] = Year(i => i >= 10 || i == 0 ? (-10, 80) : (20, 70)) })!;
        Assert.Equal(11, r["startMonth"]!.GetValue<int>());
        var m = r["months"]!.AsArray();
        Assert.Equal(1968.34, m[10]!["amount"]!.GetValue<double>(), 1);
        Assert.Equal(4002.28, m[11]!["amount"]!.GetValue<double>(), 1);
        Assert.Equal(6036.22, m[0]!["amount"]!.GetValue<double>(), 1);
        Assert.Equal(3152.75, m[1]!["amount"]!.GetValue<double>(), 1);
        Assert.Equal(0, m[2]!["amount"]!.GetValue<double>());
        Assert.Equal(6036.22, r["maxAmount"]!.GetValue<double>(), 1);
        Assert.Equal(1, r["maxMonth"]!.GetValue<int>());
        Assert.True(r["driesOut"]!.GetValue<bool>());
    }

    [Fact]
    public void The_monthly_method_says_when_a_year_never_condenses_or_never_dries()
    {
        var (f, type) = Inside();
        var e = f.Model.Get(type)!;
        var dry = Condensation.Monthly(f.Model, e, Condensation.MonthsOf(f.Model, e, Year(_ => (20, 70))))!;
        Assert.False(dry.Condenses);
        Assert.Null(dry.StartMonth);
        Assert.Equal(0, dry.MaxAmount);
        Assert.True(dry.DriesOut);
        // Cold all year: twelve months at g_c, 365 d × 86400 s × 7.59389·10⁻⁷ = 23.9481 kg/m², never dry.
        var wet = Condensation.Monthly(f.Model, e, Condensation.MonthsOf(f.Model, e, Year(_ => (-10, 80))))!;
        Assert.Equal(1, wet.StartMonth);
        Assert.Equal(23.9481, wet.MaxAmount, 3);
        Assert.False(wet.DriesOut);
        // Twelve months, each with its outside.
        Assert.ThrowsAny<Exception>(() => f.Session.Query("thermal.condensationMonthly", new JsonObject { ["id"] = type, ["months"] = new JsonArray(new JsonObject { ["thetaE"] = 0, ["rhE"] = 80 }) }));
        Assert.ThrowsAny<Exception>(() => f.Session.Query("thermal.condensationMonthly", new JsonObject { ["id"] = type, ["months"] = Year(_ => (0, 120)) }));
    }

    /// <summary>
    /// The project's monthly climate (Thermal settings, decision PLACEHOLDER-UIB): kept on the project in one undo step, read back by
    /// thermal.settings, and taken by thermal.condensationMonthly when no months are given, with the same hand-computed numbers as above
    /// (November 1968.34 g/m², December 4002.28, January 809.88, dry in February).
    /// </summary>
    [Fact]
    public void The_projects_monthly_climate_is_kept_read_back_and_used_by_the_monthly_method()
    {
        var (f, type) = Inside();
        // None by default: Lapin ships no climate; the monthly method then asks for one.
        Assert.Null(((JsonObject)f.Session.Query("thermal.settings", new JsonObject())!)["climate"]);
        var none = Assert.ThrowsAny<Exception>(() => f.Session.Query("thermal.condensationMonthly", new JsonObject { ["id"] = type }));
        Assert.Contains("monthly climate", none.Message);

        var months = Year(i => i >= 10 ? (-10, 80) : (20, 70));
        ((JsonObject)months[3]!)["days"] = 30;
        ((JsonObject)months[5]!)["rhI"] = 55;
        f.Run("thermal.setSettings", new JsonObject { ["climate"] = new JsonObject { ["name"] = "Test station", ["months"] = months } });
        var climate = ((JsonObject)f.Session.Query("thermal.settings", new JsonObject())!)["climate"]!;
        Assert.Equal("Test station", (string?)climate["name"]);
        Assert.Equal(12, climate["months"]!.AsArray().Count);
        Assert.Equal(-10, climate["months"]![11]!["thetaE"]!.GetValue<double>());
        Assert.Equal(30, climate["months"]![3]!["days"]!.GetValue<double>());
        Assert.Equal(55, climate["months"]![5]!["rhI"]!.GetValue<double>());
        Assert.Null(climate["months"]![0]!["days"]);

        var r = (JsonObject)f.Session.Query("thermal.condensationMonthly", new JsonObject { ["id"] = type })!;
        Assert.Equal("project", (string?)r["climate"]);
        Assert.Equal("Test station", (string?)r["climateName"]);
        Assert.Equal(11, r["startMonth"]!.GetValue<int>());
        var m = r["months"]!.AsArray();
        Assert.Equal(1968.34, m[10]!["amount"]!.GetValue<double>(), 1);
        Assert.Equal(4002.28, m[11]!["amount"]!.GetValue<double>(), 1);
        Assert.Equal(809.88, m[0]!["amount"]!.GetValue<double>(), 1);
        Assert.Equal(0, m[1]!["amount"]!.GetValue<double>());
        Assert.True(r["driesOut"]!.GetValue<bool>());
        Assert.Equal(55, m[5]!["conditions"]!["rhI"]!.GetValue<double>());
        Assert.Equal(50, m[4]!["conditions"]!["rhI"]!.GetValue<double>());
        // Months given still win over the project's.
        var given = (JsonObject)f.Session.Query("thermal.condensationMonthly", new JsonObject { ["id"] = type, ["months"] = Year(_ => (20, 70)) })!;
        Assert.Equal("given", (string?)given["climate"]);
        Assert.False(given["condenses"]!.GetValue<bool>());

        // A new name alone keeps the months; a wrong month is refused, naming it, and changes nothing.
        f.Run("thermal.setSettings", new JsonObject { ["climate"] = new JsonObject { ["name"] = "Renamed" } });
        climate = ((JsonObject)f.Session.Query("thermal.settings", new JsonObject())!)["climate"]!;
        Assert.Equal("Renamed", (string?)climate["name"]);
        Assert.Equal(12, climate["months"]!.AsArray().Count);
        var bad = Year(_ => (0, 80));
        ((JsonObject)bad[6]!)["rhE"] = 140;
        var refused = Assert.ThrowsAny<Exception>(() => f.Run("thermal.setSettings", new JsonObject { ["climate"] = new JsonObject { ["months"] = bad } }));
        Assert.Contains("Month 7", refused.Message);
        Assert.ThrowsAny<Exception>(() => f.Run("thermal.setSettings", new JsonObject { ["climate"] = new JsonObject { ["months"] = new JsonArray(new JsonObject { ["thetaE"] = 0, ["rhE"] = 80 }) } }));
        Assert.Equal(-10, ((JsonObject)f.Session.Query("thermal.settings", new JsonObject())!)["climate"]!["months"]![11]!["thetaE"]!.GetValue<double>());

        // Each a step: undone, the old name; undone again, no climate; removed with null.
        f.Session.Undo();
        Assert.Equal("Test station", (string?)((JsonObject)f.Session.Query("thermal.settings", new JsonObject())!)["climate"]!["name"]);
        f.Session.Undo();
        Assert.Null(((JsonObject)f.Session.Query("thermal.settings", new JsonObject())!)["climate"]);
        f.Session.Redo();
        f.Run("thermal.setSettings", new JsonObject { ["climate"] = null });
        Assert.Null(((JsonObject)f.Session.Query("thermal.settings", new JsonObject())!)["climate"]);
    }
}
