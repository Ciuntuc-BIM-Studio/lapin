using Lapin.Analysis.Design;
using Lapin.Platform.Analysis;

namespace Lapin.Engine.Tests;

/// <summary>
/// EN 1992-1-1 9.8.2 footings against the Spanish "Guía de aplicación del Código Estructural a la edificación: Hormigón Armado"
/// (Ministerio de Vivienda y Agenda Urbana, October 2025), §9.6 "Zapatas" and §9.6.1 "Anclaje de barras", printed pages 148-150:
/// the least bar diameter φ = 12 mm and the least steel of 9.1 on the tension face (page 148), eq. 9.22 (Fs(x) zi = R ze, ze simplified
/// to the centre of the footing and zi = 0.9 d, pages 148-149) and eq. 9.23 (lb,net ≤ B/4, page 149). The guide gives no worked
/// numbers, so each test takes the JRC's footing B-2 of Ec2WorkedExamplesJrcTests (2.00 × 2.00 × 0.80 m, a 500 mm column, C25/30,
/// Ø16, cnom 40 mm) or a smaller one, and works the guide's formula by hand.
/// </summary>
public class Ec2FootingsSpainGuideTests
{
    static readonly ConcreteValues C25 = new(25e6);
    static readonly AnalyticalFooting B2 = new("pad", 2.0, 2.0, 0.8, 0.5, 0.5);
    static readonly FootingLoad Comb10 = new("uls/10", "Combination 10", 5780.18, 0, 0);

    /// <summary>The guide's reading of 9.8.2.1(1): φmin 12 mm, as a national annex profile would hold it.</summary>
    static readonly ConcreteNdp Guide = new("test-guia-ce-9.6", "Test: Guía CE 9.6", FootingBarMin: 12);

    static Check Get(List<Check> cs, string key) => cs.Single(c => c.Key == key);
    static double V(Check c, string name) => c.Values.Single(v => v.Name == name).Value;

    [Fact]
    public void Clause_9_8_2_1_the_least_bar_diameter_is_8_mm_recommended_and_12_mm_in_the_guide()
    {
        // Page 148: "En cimientos, el diámetro mínimo de barra que puede emplearse es φ = 12 mm". EN 1992-1-1 9.8.2.1(1) recommends 8 mm, and the
        // recommended profile keeps it, so a project that names no profile reads what the clause says.
        Assert.Equal(8, ConcreteNdp.RecommendedProfile.FootingBarMin);
        Assert.Equal(12, Guide.FootingBarMin);
        // Ø16 under both: 8/16 and 12/16; Ø10 passes the recommended 8 mm (0.8) and fails the guide's 12 mm (1.2).
        var bars16 = (Ndp: ConcreteNdp.RecommendedProfile, Guide: Guide);
        Assert.Equal(0.5, Get(FootingDesign.Check(B2, [Comb10], C25 with { Ndp = bars16.Ndp }).Checks, "footing.bars").Utilisation, 12);
        Assert.Equal(0.75, Get(FootingDesign.Check(B2, [Comb10], C25 with { Ndp = bars16.Guide }).Checks, "footing.bars").Utilisation, 12);
        var ten = C25 with { Bar = 0.010 };
        Assert.Equal(0.8, Get(FootingDesign.Check(B2, [Comb10], ten).Checks, "footing.bars").Utilisation, 12);
        var failing = Get(FootingDesign.Check(B2, [Comb10], ten with { Ndp = Guide }).Checks, "footing.bars");
        Assert.Equal(1.2, failing.Utilisation, 12);
        Assert.Equal(12, V(failing, "φmin"), 12);
        Assert.Equal(10, V(failing, "φ"), 12);
    }

    [Fact]
    public void Clause_9_6_1_eq_9_22_the_tension_at_x_from_the_edge_with_ze_to_the_centre_of_the_footing()
    {
        // Page 149: Fs(x) zi = R ze, "el brazo externo ze puede medirse de forma simplificada y segura, al centro de la zapata" and zi = 0.9 d.
        // The JRC footing, σ'Ed = 1418 kN/m² over b' = 2.00 m, zi = 0.662 m, the column's load at the centre (a = 0: x = b/2 = 1.00 m).
        // Its load at the centre of the footing is the same as the column of width nought: the critical section is under the middle.
        Assert.Equal(1.0, FootingDesign.CriticalX(2.0, 0), 12);
        // At x = 0.60 m: R = 1418 · 2.00 · 0.60 = 1701.6 kN acting 0.30 m from the edge, ze = 1.00 − 0.30 = 0.70 m, Fs = R ze/zi = 1799.3 kN.
        var fs = FootingDesign.TensionForce(1418, 2.0, 2.0, 1.0, 0.662, 0.6);
        Assert.Equal(1701.6 * 0.70, fs * 0.662, 9);
        Assert.Equal(1799.3, fs, 1);
        // At the centre, x = 1.00 m: R = 2836 kN, ze = 0.50 m, Fs = 1418/0.662 = 2142.0 kN: more than the 1457.9 kN of EN's 9.8.2.2(3) with
        // e = 0.15 a, so the guide's simplification is on the safe side as it says.
        var centre = FootingDesign.TensionForce(1418, 2.0, 2.0, 1.0, 0.662, 1.0);
        Assert.Equal(2836 * 0.5, centre * 0.662, 9);
        Assert.Equal(2142.0, centre, 1);
        Assert.True(centre > FootingDesign.TensionForce(1418, 2.0, 2.0, 0.825, 0.662, 0.825));
        // A footing with nothing known on it (a = 0) takes the guide's version: 1418.045 · 2.00 · 1.00²/(2 · 0.6624) = 2140.77 kN (σ'Ed unrounded).
        var r = FootingDesign.Check(B2 with { ColumnLength = 0, ColumnWidth = 0 }, [Comb10], C25);
        Assert.Equal(2140.77, V(Get(r.Checks, "footing.tension"), "Fs,max"), 2);
        Assert.Contains("the guide's simplified ze", Get(r.Checks, "footing.tension").Note);
    }

    [Fact]
    public void Clause_9_6_1_eq_9_23_bars_kept_to_the_end_are_anchored_when_the_net_length_is_within_a_quarter_of_the_span()
    {
        // Page 149: with the bars sized for the greatest force and kept the whole length, the anchorage holds if lb,net ≤ B/4 (9.23). The JRC
        // footing: lb,rqd = 4 · 434.78/2.693 = 645.8 mm, α2 = 1 − 0.15 · (40 − 16)/16 = 0.775, As,req/As,prov = 3351.2/3418.1, so
        // lb,net = 0.775 · 645.8 · 0.9804 = 490.7 mm against B/4 = 500 mm: 0.981.
        var ok = Get(FootingDesign.Check(B2, [Comb10], C25).Checks, "footing.anchorageFull");
        Assert.Equal(490.67, V(ok, "lb,net"), 2);
        Assert.Equal(500, V(ok, "B/4"), 9);
        Assert.Equal(0.9813, ok.Utilisation, 4);
        // A 1.20 × 1.20 × 0.50 m footing under a 300 mm column, 900 kN: σEd 625, σ'Ed 608.1 kN/m², d 436 mm, x = 0.495 m, Fs,max = 227.8 kN,
        // As = 524 mm² under As,min = 698 mm², 4 Ø16 (804 mm²); lb,net = 0.775 · 645.8 · 698/804 = 434.2 mm against B/4 = 300 mm: 1.447,
        // which asks for hooks (page 150: "Si no se cumple dicha condición, habrá que utilizar patilla").
        var small = new AnalyticalFooting("pad", 1.2, 1.2, 0.5, 0.3, 0.3);
        var r = FootingDesign.Check(small, [new FootingLoad("uls/s", "Small", 900, 0, 0)], C25);
        var full = Get(r.Checks, "footing.anchorageFull");
        Assert.Equal(434.24, V(full, "lb,net"), 2);
        Assert.Equal(300, V(full, "B/4"), 9);
        Assert.Equal(1.4475, full.Utilisation, 4);
        Assert.True(full.Utilisation > 1);
        // The same bars past the first crack of 9.8.2.2(5): lb = 246.2 mm + 40 mm over xmin = 250 mm.
        Assert.Equal(1.1448, Get(r.Checks, "footing.anchorage").Utilisation, 4);
    }

    [Fact]
    public void Clause_9_6_the_least_steel_of_9_1_goes_on_the_tension_face_where_the_pressure_needs_less()
    {
        // Page 148: "En la cara de tracción ha de disponerse la armadura mínima del apartado 9.1". The JRC footing under 200 kN: σEd = 50 kN/m²,
        // σ'Ed = 50 − 27 = 23 kN/m², Fs,max = 23.6 kN and As = 54 mm², under As,min = max(0.26 fctm/fyk, 0.0013) b d = 0.0013343 · 2.00 · 0.736
        // = 1963 mm²: 10 Ø16 = 2011 mm². Bars of As,min reach the end of the footing, so the net anchorage is 488.7 mm against B/4 = 500 mm.
        var r = FootingDesign.Check(B2, [new FootingLoad("uls/l", "Light", 200, 0, 0)], C25);
        var tension = Get(r.Checks, "footing.tension");
        Assert.Equal(0.5435547, V(tension, "As,req"), 6);
        Assert.Equal(19.6333, V(tension, "As,min"), 4);
        Assert.Equal(10, V(tension, "bars"), 12);
        Assert.Equal(20.1062, V(tension, "As,prov"), 4);
        Assert.Equal(1963.33e-6, r.As[0], 8);
        Assert.Equal(488.68, V(Get(r.Checks, "footing.anchorageFull"), "lb,net"), 2);
        // Under the 10 φ = 160 mm floor of 8.4.4(1) the anchorage reads 0.5 of xmin = 400 mm with cnom: (160 + 40)/400.
        Assert.Equal(0.5, Get(r.Checks, "footing.anchorage").Utilisation, 12);
    }

    [Fact]
    public void Clause_9_8_2_2_a_combination_that_lifts_the_footing_gives_no_pressure_and_none_is_verified_when_all_do()
    {
        // The footing presses the soil only in compression: a combination with NEd ≤ 0 is left out, and when every one is, the bottom steel is
        // not verified (and says why), rather than passing with nothing read.
        Assert.Null(FootingDesign.SoilPressure(-10, 2.0, 2.0, 0, 0));
        // A resultant at or past the edge (e ≥ L/2) leaves no effective area.
        Assert.Null(FootingDesign.SoilPressure(100, 2.0, 2.0, 1.0, 0));
        var up = FootingDesign.Check(B2, [new FootingLoad("uls/up", "Uplift", -50, 0, 0)], C25);
        var tension = Get(up.Checks, "footing.tension");
        Assert.False(tension.Done);
        Assert.Contains("No ultimate combination presses the footing on the soil", tension.Note);
        // With one that does, the other is ignored and the pressing one governs.
        var mixed = FootingDesign.Check(B2, [new FootingLoad("uls/up", "Uplift", -50, 0, 0), Comb10], C25);
        Assert.Equal("uls/10", Get(mixed.Checks, "footing.tension").Combination);
        Assert.True(Get(mixed.Checks, "footing.tension").Done);
    }
}
