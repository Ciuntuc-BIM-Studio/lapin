namespace Lapin.Engine.Tests;

/// <summary>
/// The settlement of the JRC's footing B-2 under column B2, "Eurocode 2: design of concrete buildings, worked examples" (EUR 26566),
/// §5.5 "Comments on settlements (SLS)", printed pages 140-142 (R. Frank, "Some geotechnical aspects of building design (EN 1997)"):
/// the 2 m square footing carries Q = 4.2 MN, the quasi-permanent reaction of Table 5.3.1, so q = Q/(B·L) = 4.2/(2·2) = 1.05 MPa
/// on a stiff overconsolidated clay of cu = 300 kPa (§5.5.1-5.5.2, pages 140-141).
///
/// Every test here is skipped: Lapin has no settlement check to compare the book with. A support's ground stiffness is the
/// geotechnical engineer's (a Winkler modulus ks or springs on <c>analysisSupport</c>, docs/plan-fem.md §14.2), and neither the
/// Ménard pressuremeter method of EN 1997-2 Annex E.2 nor the pseudo-elastic method of EN 1997-1 is calculated anywhere in the
/// engine. The tests hold the book's inputs and results for the day a check exists; removing a skip without writing the check
/// fails the test rather than passing it.
///
/// Spanish practice gives no other number to hold these to: the Código Estructural's Anejo 19 §2.6(2) asks only that the effect
/// of probable significant differential settlements on the structure be checked, with no limit, and the settlement limits of
/// foundations belong to CTE DB-SE-C, which is not among the documents the tests are written from.
/// </summary>
public class Ec2WorkedExamplesJrcSettlementsTests
{
    const string Gap = "Lapin has no settlement check (EN 1997-2 Annex E.2 Ménard method, EN 1997-1 pseudo-elastic method): ground stiffness is left to the geotechnical engineer, so there is nothing to compare JRC §5.5 with.";

    [Fact(Skip = Gap)]
    public void Section_5_5_2_Menard_settlement_of_the_JRC_footing_B2_under_its_quasi_permanent_load()
    {
        // Eq. (5.10), page 141: s = (q − σv0)·[2·B0/(9·Ed)·(λd·B/B0)^α + α·λc·B/(9·Ec)] with q = 1.05 MPa, σv0 = 0 (the unloading by
        // the excavation is left out "for simplicity"), B = 2 m, B0 = 0.6 m, λd = 1.12 and λc = 1.1 (square footing), α = 1.0
        // (overconsolidated clay), and Ed = Ec = EM = 9·16·cu = 144·0.300 = 43 MPa (the book's rounding of 43.2).
        // The bracket is 2·0.6/(9·43)·(1.12·2/0.6) + 1·1.1·2/(9·43) = 0.0116 + 0.0057 = 0.0173 m/MPa, so s = 1.05·0.0173 = 18.1 mm.
        // The book prints "= 0,017 m = 17 mm", which does not follow from its own line: 0.017 is the bracket without the factor
        // 1.05. A check is to be held to 18 mm, not to the printed 17 mm.
        Assert.Fail(Gap);
    }

    [Fact(Skip = Gap)]
    public void Section_5_5_2_relative_rotation_of_the_JRC_footing_B2_is_under_the_one_in_five_hundred_of_EN_1997_1_Annex_H()
    {
        // Page 141: columns L = 6 m apart, the differential settlement taken as δs = sB2/2 and the relative rotation as
        // β = sB2/(2·L). The book gets 8.5/6000 = 1.4·10⁻³ from its 17 mm; from the 18.1 mm of eq. (5.10) it is 9.06/6000 =
        // 1.5·10⁻³. Either is under the limit the book quotes from EN 1997-1 Annex H (informative), β = 1/500 = 2·10⁻³, which
        // is the SLS verification the settlement is there for: a check reports it passed.
        Assert.Fail(Gap);
    }

    [Fact(Skip = Gap)]
    public void Section_5_5_3_elastic_settlement_of_the_JRC_footing_B2_with_the_undrained_modulus_of_the_clay()
    {
        // Eq. (5.11), pages 141-142: s = q·B·f/Em with q = 1.05 MPa, B = 2.0 m, f = 0.66 (the book gives the coefficient and not
        // where it comes from) and Em = Eu ≈ 500 MPa (ten times the first-loading EM of the Ménard calculation, from Mair 2011).
        // s = 1.05·2.0·0.66/500 = 0.00277 m = 2.8 mm, the book's figure. The book prints "= 0,0023 = 2,8 mm": the 0,0023 is a
        // slip for 0,0028, since 1.05·2.0·0.66/500 is 0.0028, and a check is to be held to 2.8 mm.
        Assert.Fail(Gap);
    }
}
