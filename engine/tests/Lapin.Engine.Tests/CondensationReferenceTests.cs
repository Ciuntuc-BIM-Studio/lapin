using System.Text.Json.Nodes;
using Lapin.Architecture;
using Lapin.Model;
using Lapin.Platform;

namespace Lapin.Engine.Tests;

/// <summary>
/// Four reference cases for the Glaser check (issue #262), worked out independently of Lapin's code with EN ISO 13788's formulas (p_sat after
/// Annex E, δ0 = 2·10⁻¹⁰ kg/(m·s·Pa), Rsi 0.13 and Rse 0.04 for the interfaces, Rsi 0.25 for f_Rsi) and cross-checked by cutting every layer into
/// 2000 slices. Materials (d m, λ W/mK, μ): plasterboard 0.0125, 0.25, 10; mineral wool 0.08, 0.035, 1; vapour control layer 0.0002, 0.35, 100000;
/// lime plaster 0.015, 0.70, 10; hollow clay brick 0.25, 0.50, 10; EPS 0.10, 0.035, 60; mineral render 0.010, 0.90, 25.
/// A: external insulation, no condensation. B: internal insulation, condensation on the wool's cold face. C: B with a vapour control layer,
/// none. D: B at −5 °C, the plane below 0 °C (the formula over ice).
/// </summary>
public sealed class CondensationReferenceTests
{
    static JsonObject P(string pset, string name, double value) => new() { ["pset"] = pset, ["name"] = name, ["value"] = value };

    static readonly Dictionary<string, (double D, double Lambda, double Mu)> M = new()
    {
        ["Plasterboard"] = (0.0125, 0.25, 10), ["Mineral wool"] = (0.08, 0.035, 1), ["Vapour control layer"] = (0.0002, 0.35, 100000),
        ["Lime plaster"] = (0.015, 0.70, 10), ["Hollow clay brick"] = (0.25, 0.50, 10), ["EPS"] = (0.10, 0.035, 60), ["Mineral render"] = (0.010, 0.90, 25),
    };

    /// <summary>A wall type from its layers listed inside to outside (Lapin lists them outside first), every material with its λ and μ.</summary>
    static (Fixture F, Entity Type) Wall(string name, string core, params string[] insideToOutside)
    {
        var f = new Fixture(new ArchitectureModule());
        var layers = insideToOutside.Reverse().Select(n => (n, M[n].D, n == core)).ToArray();
        var type = f.Type(name, layers);
        foreach (var n in insideToOutside.Distinct())
            f.Run("material.setData", new JsonObject
            {
                ["id"] = Materials.Find(f.Model, n)!.Id,
                ["params"] = new JsonArray(P("Pset_MaterialThermal", "ThermalConductivity", M[n].Lambda), P("Pset_MaterialHygroscopic", "UpperVaporResistanceFactor", M[n].Mu)),
            });
        return (f, f.Model.Get(type)!);
    }

    static CondensationResult Check((Fixture F, Entity Type) w, double thetaE, double rhE) =>
        Condensation.Of(w.F.Model, w.Type, new CondensationConditions(20, 65, thetaE, rhE, 0.25))!;

    static void Profile(CondensationResult c, double[] theta, double[] s, double[] pSat, double[] p)
    {
        Assert.True(c.Complete);
        Assert.Equal(theta.Length, c.Interfaces.Count);
        for (var k = 0; k < theta.Length; k++)
        {
            Assert.Equal(theta[k], c.Interfaces[k].Theta, 2);
            Assert.Equal(s[k], c.Interfaces[k].S, 3);
            Assert.Equal(pSat[k], c.Interfaces[k].PSat, 0);
            Assert.Equal(p[k], c.Interfaces[k].P!.Value, 0);
        }
    }

    [Fact]
    public void A_external_insulation_does_not_condense()
    {
        var c = Check(Wall("A", "Hollow clay brick", "Lime plaster", "Hollow clay brick", "EPS", "Mineral render"), 0, 85);
        Assert.Equal(1519.0, c.PI, 0);
        Assert.Equal(518.9, c.PE, 0);
        Assert.Equal(3.5597, c.RTotal, 4);
        Profile(c, [19.27, 19.15, 16.34, 0.29, 0.22], [0, 0.15, 2.65, 8.65, 8.9],
            [2233.4, 2216.7, 1857.1, 623.4, 620.6], [1519.0, 1502.2, 1221.2, 547.0, 518.9]);
        Assert.False(c.Condenses);
        Assert.Equal(0.9321, c.FRsi!.Value, 4);
        Assert.Equal(0.8344, c.FRsiMin!.Value, 4);
        Assert.False(c.MouldRisk);
    }

    [Fact]
    public void B_internal_insulation_condenses_on_the_cold_face_of_the_wool()
    {
        var c = Check(Wall("B", "Hollow clay brick", "Plasterboard", "Mineral wool", "Lime plaster", "Hollow clay brick", "Mineral render"), 0, 85);
        Assert.Equal(3.0383, c.RTotal, 4);
        Profile(c, [19.14, 18.82, 3.77, 3.63, 0.34, 0.26], [0, 0.125, 0.205, 0.355, 2.855, 3.105],
            [2216.0, 2170.9, 799.7, 791.8, 625.6, 622.3], [1519.0, 1080.4, 799.7, 785.2, 543.1, 518.9]);
        // By hand: (1519.0 − 799.7)/0.205 = 3508.8 Pa/m in, (799.7 − 518.9)/2.9 = 96.8 Pa/m out, g_c = 2·10⁻¹⁰ × 3412.0 = 6.824·10⁻⁷ kg/(m²·s).
        var plane = Assert.Single(c.Interfaces, i => i.Condenses);
        Assert.Equal(2, plane.Position);
        Assert.Equal(6.8239e-7, plane.Rate!.Value, 10);
        Assert.Equal(2.457, c.Rate * 3.6e6, 3);
        Assert.Equal(0.9208, c.FRsi!.Value, 4);
        Assert.False(c.MouldRisk);
    }

    [Fact]
    public void C_a_vapour_control_layer_stops_it()
    {
        var c = Check(Wall("C", "Hollow clay brick", "Plasterboard", "Vapour control layer", "Mineral wool", "Lime plaster", "Hollow clay brick", "Mineral render"), 0, 85);
        Assert.Equal(3.0388, c.RTotal, 4);
        Profile(c, [19.14, 18.82, 18.81, 3.77, 3.63, 0.34, 0.26], [0, 0.125, 20.125, 20.205, 20.355, 22.855, 23.105],
            [2216.0, 2171.0, 2170.5, 799.7, 791.8, 625.6, 622.3], [1519.0, 1513.6, 647.9, 644.5, 638.0, 529.7, 518.9]);
        Assert.False(c.Condenses);
    }

    [Fact]
    public void D_below_freezing_the_plane_takes_the_formula_over_ice()
    {
        var c = Check(Wall("D", "Hollow clay brick", "Plasterboard", "Mineral wool", "Lime plaster", "Hollow clay brick", "Mineral render"), -5, 90);
        Assert.Equal(361.1, c.PE, 0);
        Profile(c, [18.93, 18.52, -0.29, -0.47, -4.58, -4.67], [0, 0.125, 0.205, 0.355, 2.855, 3.105],
            [2186.6, 2131.1, 596.1, 587.5, 415.9, 412.6], [1519.0, 956.3, 596.1, 584.0, 381.3, 361.1]);
        var plane = Assert.Single(c.Interfaces, i => i.Condenses);
        Assert.Equal(2, plane.Position);
        Assert.Equal(8.8417e-7, plane.Rate!.Value, 10);
        Assert.Equal(0.8675, c.FRsiMin!.Value, 4);
    }
}
