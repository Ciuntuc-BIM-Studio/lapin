using Lapin.Analysis.Design;
using Lapin.Platform.Analysis;

namespace Lapin.Engine.Tests;

/// <summary>
/// The arrangement of the reinforcement of the JRC's footing B-2, §4.2.1.2 of "Eurocode 2: design of concrete buildings, worked
/// examples" (printed pages 110-113): the least bar diameter of EN 1992-1-1 9.8.2.1(1), the clear distance between bars against the
/// least spacing of Table 4.1.1, and the straight anchorage past the first crack, lb + cnom ≤ xmin with xmin = h/2 (9.8.2.2(5)),
/// first with Ø16 bars (page 110) and then with Ø20 bars, which the book anchors with a bend (page 112, Figures 4.2.7 and 4.2.8).
///
/// The book's Ø16 numbers (17 Ø16, Fs(xmin) 1071.0 kN, lb 360 mm, lb + cnom 400 mm against xmin 400 mm, the least diameter's 0.5) are
/// already owned by <c>Ec2WorkedExamplesJrcTests.Clause_9_8_2_2_footing_B2_checks_end_to_end_with_the_books_marginal_anchorage</c>
/// and its Table 4.1.2 test, so they are not stated again here. The same footing, load and concrete as there: 2.00 × 2.00 × 0.80 m
/// under a 500 mm column, combination 10 of Table 4.2.1 (NEd 5780.18 kN), C25/30, B500, cnom 40 mm, the eccentricities taken as nought.
///
/// Two parts of the block have no check in the engine yet and are left as skipped tests that name the gap: the clear distance
/// between bars, and the bend anchorage. The book's Figures 4.2.6 and 4.2.8 (the force in the bars Fs,Ed against the resistance
/// Fs,Rd along x) are charts with no printed values and are not pinned.
/// </summary>
public class Ec2WorkedExamplesJrcFootingDetailingTests
{
    /// <summary>The JRC's footing B-2 (Figure 4.2.1, page 107): 2.00 × 2.00 m, 800 mm deep, under a 500 × 500 mm column.</summary>
    static readonly AnalyticalFooting FootingB2 = new("pad", 2.0, 2.0, 0.8, 0.5, 0.5);

    /// <summary>Combination 10 of Table 4.2.1 (page 108), the highest soil pressure, its eccentricities (under 1 mm) taken as nought.</summary>
    static readonly FootingLoad Comb10 = new("uls/10", "Combination 10", 5780.18, 0, 0);

    /// <summary>C25/30 with the footing's own Ø20 bars of the second arrangement (page 112); the footing cover is the book's 40 mm.</summary>
    static readonly ConcreteValues C25Bar20 = new ConcreteValues(25e6) with { Bar = 0.020 };

    static Check Get(List<Check> cs, string key) => cs.Single(c => c.Key == key);
    static double V(Check c, string name) => c.Values.Single(v => v.Name == name).Value;

    [Fact]
    public void Clause_9_8_2_2_the_JRC_footing_B2_with_20_mm_bars_takes_d_730_zi_657_and_11_bars()
    {
        // §4.2.1.2, page 112: for Ø20 bars d = h − cnom − 1.5 φ = 800 − 40 − 1.5 · 20 = 730 mm, zi = 0.90 d = 657 mm, Fs,max = Fs(0.825)
        // = 1469.0 kN and As = Fs,max/(fyk/γs) = 33.79 cm², 11 Ø20. The book's σ'Ed is 1418 kN/m² where the engine's is 1445.045 − 27 =
        // 1418.045 kN/m², so its Fs,max is 1469.04 kN and its As 33.788 cm², 0.003 % over the book's.
        var r = FootingDesign.Check(FootingB2, [Comb10], C25Bar20);
        var tension = Get(r.Checks, "footing.tension");
        Assert.Equal(0.657, V(tension, "zi"), 12);
        Assert.Equal(0.825, V(tension, "x"), 12);
        Assert.InRange(V(tension, "Fs,max"), 1469.0 - 0.1, 1469.0 + 0.1);
        Assert.InRange(V(tension, "As,req"), 33.79 - 0.01, 33.79 + 0.01);
        // 33.79 cm² over the 3.14 cm² of an Ø20 is 10.76 bars: 11 Ø20 = 34.56 cm², in both directions of the square pad.
        Assert.Equal(11, V(tension, "bars"), 12);
        Assert.Equal(34.5575, V(tension, "As,prov"), 4);
        Assert.Equal([11, 11], r.Bars);
    }

    [Fact]
    public void Clause_9_8_2_2_5_the_JRC_footing_B2_with_20_mm_bars_cannot_be_anchored_straight_within_the_first_crack()
    {
        // §4.2.1.2, page 112: for Ø20, Fs(xmin) = Fs(0.40) = 1079.1 kN, lbd = 686 mm (Table 4.1.2), As fyd = 1501.7 kN, so
        // lb = 686 · 1079.1/1501.7 = 493 mm and lb + cnom = 533 mm against xmin = h/2 = 400 mm: "a straight anchorage cannot be used".
        // The engine's 11 Ø20 are 3455.75 mm² (the book's As fyd of 1501.7 kN rounds the bar's area to 314 mm²: 3454 mm²), so its lb is
        // 492.80 mm, and its Fs(xmin) is 1079.18 kN against the book's 1079.1 kN.
        var r = FootingDesign.Check(FootingB2, [Comb10], C25Bar20);
        var anchorage = Get(r.Checks, "footing.anchorage");
        Assert.InRange(V(anchorage, "Fs(xmin)"), 1079.1 - 0.2, 1079.1 + 0.2);
        Assert.InRange(V(anchorage, "lb"), 493 - 1, 493 + 1);
        Assert.Equal(40, V(anchorage, "cnom"), 9);
        Assert.Equal(400, V(anchorage, "xmin"), 9);
        Assert.InRange(V(anchorage, "lb") + V(anchorage, "cnom"), 533 - 1, 533 + 1);
        // Utilisation is (lb + cnom)/xmin = 532.80/400: over 1, the check that does not hold, where the Ø16 bars' stand at 1.00.
        Assert.Equal(1.3320, anchorage.Utilisation, 4);
        Assert.True(anchorage.Utilisation > 1);
    }

    [Theory]
    [InlineData(0.020, 0.4)]
    [InlineData(0.008, 1.0)]
    [InlineData(0.006, 1.3333)]
    public void Clause_9_8_2_1_1_the_least_bar_diameter_of_a_footing_is_8_mm_so_the_JRC_bars_of_16_and_20_mm_are_correct(double phi, double utilisation)
    {
        // §4.2.1.2, page 110: "The minimum bar diameter to be used in a footing is 8 mm [9.8.2.1 (1)], so the provided reinforcement is
        // correct." The utilisation is 8 mm over the bars' φ: the Ø20 of the second arrangement (page 112) 0.4 (its Ø16 is 0.5, owned by
        // Ec2WorkedExamplesJrcTests); the least diameter itself 1.0, still correct; and the rule's other side, a Ø6 at 8/6, which is not.
        var bars = Get(FootingDesign.Check(FootingB2, [Comb10], new ConcreteValues(25e6) with { Bar = phi }).Checks, "footing.bars");
        Assert.Equal(utilisation, bars.Utilisation, 4);
        Assert.Equal(phi * 1000, V(bars, "φ"), 9);
        Assert.Equal(8, V(bars, "φmin"), 9);
    }

    [Fact(Skip = "Gap: the engine has no clear-distance check between a footing's bars (EN 1992-1-1 8.2(2), the JRC's Table 4.1.1).")]
    public void Clause_8_2_2_the_clear_distance_between_the_JRC_footing_bars_is_98_mm_for_17_16_and_162_mm_for_11_20_against_smin_25_mm()
    {
        // §4.2.1.2, pages 110 and 112: "The clear distance between bars is 98 mm (Figure 4.2.5) greater than smin = 25 mm (see Table 4.1.1)"
        // for the 17 Ø16 across the 2.00 m side, and 162 mm for the 11 Ø20. Table 4.1.1 (page 103) gives smin = dg + 5 = 25 mm for every
        // diameter from 8 to 25 mm, with a largest aggregate of 20 mm. Both clear distances are (2000 − 2 · 80 − n φ)/(n − 1): the bars
        // lie 80 mm from each edge, the 40 mm cover and as much again, which the book does not print.
        // When the engine reports the clear distance and the least spacing of a footing's bars, assert here: 98 and 162 mm, 25 mm, and
        // utilisations 25/98 and 25/162.
        Assert.Fail("The footing's bar spacing is not checked: remove the Skip when it is.");
    }

    [Fact(Skip = "Gap: the engine's footing anchorage is of straight bars only; it has no bend, hook or loop (EN 1992-1-1 8.4.4(2), lb,eq, the right half of the JRC's Table 4.1.2).")]
    public void Clause_8_4_4_the_JRC_footing_B2_with_20_mm_bars_is_anchored_by_a_bend_with_la_of_195_mm()
    {
        // §4.2.1.2, pages 112-113: the Ø20 bars of footing B-2 cannot be anchored straight (533 mm against xmin 400 mm), "and a bend as in
        // Figure 4.2.7, with la = 195 mm is needed": a bar bent up at R40, its figure dimensioned 40 mm and 360 mm along the footing's bottom
        // (together xmin = 400 mm), whose resistance Fs,Rd2 (Figure 4.2.8) meets the force Fs,Ed from xmin on, where the straight bars' Fs,Rd1 does not.
        // Table 4.1.2 (page 104) gives lb,eq of a standard bend of an Ø20 as 807 mm in tension with good bond.
        // When the engine anchors a footing's bars by a bend and reports the bend's length, assert here: la 195 mm for 11 Ø20.
        Assert.Fail("The footing's anchorage by a bend is not checked: remove the Skip when it is.");
    }
}
