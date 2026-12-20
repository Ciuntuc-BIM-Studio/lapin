using Lapin.Analysis.Design;

namespace Lapin.Engine.Tests;

/// <summary>
/// The foundation of column B2 in the JRC's worked example, <i>Eurocode 2: design of concrete buildings</i> (EUR 26566, 2014),
/// chapter 5 "Some geotechnical aspects of building design (EN 1997)" by R. Frank, §5.4 "Column B2 - design of foundation":
/// §5.4.1 the bearing capacity of a 2.00 × 2.00 m pad on undrained clay, cu,k = 300 kPa (printed pages 138-139), and §5.4.2 its
/// sliding (pages 139-140, the numbers on 140), each under the three Design Approaches of EN 1997-1 (pages 136-137: DA1 with its
/// two combinations, DA2, DA3), with the partial factors of Tables 5.3.4 (γM on cu: 1.0 or 1.4), 5.3.5 and 5.3.6 (γR;v: 1.0 or 1.4,
/// γR;h: 1.0 or 1.1). Both checks start from the effective area A' = B' L' = (B − 2 eB)(L − 2 eL), eB = My/N and eL = Mz/N, which
/// the engine has (<see cref="FootingDesign.SoilPressure"/>, EN 1997-1 Annex D), so the first two tests pin it on the book's
/// numbers. The engine has none of what follows: the undrained bearing resistance R = A' (π + 2) cu sc ic (eq. 5.7), the sliding
/// resistance Rd = A' cu / γM / γR;h (eq. 5.9), the partial-factor sets and the Design Approaches that choose among them (the
/// footing run's notes list the soil's bearing capacity, EN 1997, among what is not checked). The three tests that hold those numbers are
/// skipped until it does. Where the page's arithmetic differs from the inputs' own, the test says so: the book prints
/// "Hd = 4,78·10⁻³ MNm" for a force in MN, and eL = 7,8·10⁻⁴ m for 4,49/5,81 = 7,73·10⁻⁴.
/// Spain takes the soil's safety from CTE DB SE-C Cimientos, a document apart from the CTE's DB SE, DB SE-AE and the Código
/// Estructural, none of which holds EN 1997's factors: these numbers are EN 1997-1's recommended ones, not Spain's.
/// </summary>
public class Ec2WorkedExamplesJrcBearingSlidingTests
{
    // Column B2's footing, the 2.00 × 2.00 m of Figure 4.2.1 (page 107) that §5.4 assumes (page 139: "B = 2,0 m"): L is its
    // longitudinal side and B its transversal one.
    const double L = 2.0, B = 2.0;

    // The ground: undrained, "cud = 300 kPa" where γM = 1.0 (page 139), in MN/m² like the book's forces in MN.
    const double Cuk = 0.300;

    // Table 5.3.1's design actions on the base for DA1-1, DA2 and DA3, the combination with the largest Nd (page 138), MN and MNm:
    // Nd = 5.81, Vyd = -4.53·10⁻³, Vzd = -1.54·10⁻³, Myd = -2.36·10⁻³, Mzd = -4.49·10⁻³.
    const double Nd = 5.81, Vyd = 4.53e-3, Vzd = 1.54e-3, Myd = 2.36e-3, Mzd = 4.49e-3;

    // The largest Hd for sliding (page 140): 5.03 kN, with Nd ≈ 5.5 MN, Myd ≈ -2.09·10⁻³ MNm and Mzd ≈ -4.70·10⁻³ MNm.
    const double SlidingHd = 5.03e-3, SlidingNd = 5.5, SlidingMyd = 2.09e-3, SlidingMzd = 4.70e-3;

    /// <summary>The eccentricities of the book's eB = My/N (transversal) and eL = Mz/N (longitudinal), metres.</summary>
    static (double EL, double EB) Eccentricities(double n, double mz, double my) => (mz / n, my / n);

    [Fact]
    public void Section_5_4_1_the_JRC_footing_B2_effective_area_under_the_actions_of_DA1_1_DA2_and_DA3_is_its_base_to_two_millimetres()
    {
        // Page 138 gives the design actions, and page 139 their consequence: "eB = 4,1·10⁻⁴ m (!), eL = 7,8·10⁻⁴ m (!), B' ≈ B and
        // L' ≈ L and sc = 1,2". The inputs give eB = 2.36/5810 = 4.06·10⁻⁴ m and eL = 4.49/5810 = 7.73·10⁻⁴ m: the book's 7.8 is its
        // rounding, 0.07·10⁻⁴ m (0.007 mm) over.
        var (eL, eB) = Eccentricities(Nd, Mzd, Myd);
        Assert.Equal(4.062e-4, eB, 7);
        Assert.Equal(7.728e-4, eL, 7);
        Assert.Equal(4.1e-4, eB, 1e-5);
        Assert.Equal(7.8e-4, eL, 1e-5);

        // B' = B − 2 eB = 1.99919 m and L' = L − 2 eL = 1.99845 m: 0.8 mm and 1.5 mm under the base, the book's "B' ≈ B and L' ≈ L".
        var p = FootingDesign.SoilPressure(Nd, L, B, eL, eB)!.Value;
        Assert.Equal(1.99919, p.BEff, 5);
        Assert.Equal(1.99845, p.LEff, 5);
        Assert.Equal(B, p.BEff, 1e-3);
        Assert.Equal(L, p.LEff, 2e-3);

        // Page 138's A' = B' L' = 3.9953 m²; and sc = 1 + 0.2 B'/L' = 1.20007, the book's "sc = 1,2".
        Assert.Equal(3.9953, p.BEff * p.LEff, 4);
        Assert.Equal(1.2, 1 + 0.2 * p.BEff / p.LEff, 3);

        // The pressure the effective area puts on the ground, which the book does not print: 5.81 / 3.9953 = 1.4542 MN/m².
        Assert.Equal(1.4542, p.Sigma, 4);
    }

    [Fact]
    public void Section_5_4_1_the_JRC_loads_of_DA1_2_divided_alike_leave_the_effective_area_of_footing_B2_as_it_was()
    {
        // Page 139: "For DA1-2, these loads have to be divided by a factor somewhere between 1,11 and 1,35, depending on the ratio of
        // permanent G to variable loads Q", and the book takes 1.11: Nd = 5.81/1.11 = 5.23 MN. The moments are divided with the
        // axial force, so eB and eL are what they were and so is the area A' the resistance reads.
        // The 1.11 gives Nd = 5.234 MN (the book's 5.23) and the pressure 1.3101 MN/m²; the 1.35 gives 4.304 MN and 1.0772 MN/m².
        foreach (var (factor, nd, sigma) in new[] { (1.11, 5.2342, 1.3101), (1.35, 4.3037, 1.0772) })
        {
            var (eL, eB) = Eccentricities(Nd / factor, Mzd / factor, Myd / factor);
            var p = FootingDesign.SoilPressure(Nd / factor, L, B, eL, eB)!.Value;
            Assert.Equal(nd, Nd / factor, 4);
            Assert.Equal(1.99919, p.BEff, 5);
            Assert.Equal(1.99845, p.LEff, 5);
            Assert.Equal(sigma, p.Sigma, 4);
        }
        Assert.Equal(5.23, Nd / 1.11, 2);
    }

    [Fact]
    public void Section_5_4_2_the_effective_area_of_the_JRC_footing_B2_under_the_largest_horizontal_load_is_still_4_m2()
    {
        // Page 140: "The eccentricities eB and eL remain negligible and B' ≈ B and L' ≈ L. Thus A' ≈ BL ≈ 4 m²", for Nd ≈ 5.5 MN,
        // Myd ≈ -2.09·10⁻³ MNm and Mzd ≈ -4.70·10⁻³ MNm: eB = 3.80·10⁻⁴ m, eL = 8.55·10⁻⁴ m, B' = 1.99924 m, L' = 1.99829 m.
        var (eL, eB) = Eccentricities(SlidingNd, SlidingMzd, SlidingMyd);
        Assert.Equal(3.80e-4, eB, 7);
        Assert.Equal(8.545e-4, eL, 7);
        var p = FootingDesign.SoilPressure(SlidingNd, L, B, eL, eB)!.Value;
        Assert.Equal(1.99924, p.BEff, 5);
        Assert.Equal(1.99829, p.LEff, 5);
        Assert.Equal(3.9951, p.BEff * p.LEff, 4);
        Assert.Equal(4.0, p.BEff * p.LEff, 0.01);
    }

    [Fact(Skip = "Gap: the engine has no EN 1997-1 bearing resistance (undrained, A' (π + 2) cu sc ic, Annex D) nor the partial factors of Tables 5.3.4 and 5.3.5 with the Design Approaches; the JRC's numbers wait for it.")]
    public void Section_5_4_1_the_JRC_footing_B2_bearing_resistance_is_verified_under_both_combinations_of_DA1()
    {
        // Page 139, with H = √(Vyd² + Vzd²) = 4.78·10⁻³ MN (the page prints MNm for it) and ic = ½(1 + √(1 − H/(A' cu))) = 0.999.
        var hd = Math.Sqrt(Vyd * Vyd + Vzd * Vzd);
        Assert.Equal(4.78e-3, hd, 5);
        var (eL, eB) = Eccentricities(Nd, Mzd, Myd);

        // DA1-1: γM = 1.0, γR;v = 1.0, cud = 300 kPa, sc ≈ 1.2, ic ≈ 1: "Rd = 4·5,14·1,2·1·300·10⁻³/1,0 = 7,4 MN and Nd ≤ Rd is
        // verified". With the effective area 3.9953 m² and ic = 0.999 the resistance is 7.388 MN.
        var da11 = UndrainedBearingResistance(Nd, hd, L, B, eL, eB, Cuk, gammaM: 1.0, gammaRv: 1.0);
        Assert.Equal(7.4, da11, 0.02);
        Assert.True(Nd <= da11);

        // DA1-2: γM = 1.4, γR;v = 1.0, cud = 300/1.4 = 214 kPa: "Rd = 4·5,14·1,2·1·214·10⁻³/1,0 = 5,28 MN"; against Nd = 5.81/1.11
        // = 5.23 MN "Nd ≤ Rd is verified", by 0.8 %: with the effective area and H divided alike, ic = 0.9987 and the resistance is 5.276 MN.
        var nd2 = Nd / 1.11;
        var da12 = UndrainedBearingResistance(nd2, hd / 1.11, L, B, eL, eB, Cuk, gammaM: 1.4, gammaRv: 1.0);
        Assert.Equal(5.28, da12, 0.02);
        Assert.True(nd2 <= da12);
    }

    [Fact(Skip = "Gap: the engine has no EN 1997-1 bearing resistance (undrained, A' (π + 2) cu sc ic, Annex D) nor the partial factors of Tables 5.3.4 and 5.3.5 with the Design Approaches; the JRC's numbers wait for it.")]
    public void Section_5_4_1_the_JRC_footing_B2_bearing_resistance_is_not_verified_under_DA2_and_DA3_and_wants_about_4_39_m2()
    {
        var hd = Math.Sqrt(Vyd * Vyd + Vzd * Vzd);
        var (eL, eB) = Eccentricities(Nd, Mzd, Myd);

        // Page 139: "Design Approaches 2 and 3 yield the same level of safety, because one of the values for the factors γM and γR;v
        // is equal to 1,4 and the other one is equal to 1,0", both "Rd = 4·5,14·1,2·1·300·10⁻³/1,4 = 5,28 MN. thus Nd ≤ Rd is not
        // verified" against Nd = 5.81 MN. DA2 is γM = 1.0 with γR;v = 1.4 (Table 5.3.5, R2); DA3 is γM = 1.4 (M2) with γR;v = 1.0 (R3).
        var da2 = UndrainedBearingResistance(Nd, hd, L, B, eL, eB, Cuk, gammaM: 1.0, gammaRv: 1.4);
        var da3 = UndrainedBearingResistance(Nd, hd, L, B, eL, eB, Cuk, gammaM: 1.4, gammaRv: 1.0);
        Assert.Equal(5.28, da2, 0.02);
        Assert.Equal(5.28, da3, 0.02);
        Assert.Equal(da2, da3, 0.01);
        Assert.True(Nd > da2);
        Assert.True(Nd > da3);

        // "A' = 1,4 x Nd /(π+2) cu sc ic ≈ 4,39, that is, say: B = L = 2,10 m. The difference with the assumed B = 2,0 m is small":
        // 1.4 · 5.81 / (5.1416 · 0.300 · 1.2 · 1) = 4.394 m², √4.394 = 2.096 m.
        var area = UndrainedBearingArea(Nd, Cuk, gammaM: 1.0, gammaRv: 1.4, sc: 1.2, ic: 1.0);
        Assert.Equal(4.39, area, 0.01);
        Assert.Equal(2.10, Math.Sqrt(area), 0.005);
    }

    [Fact(Skip = "Gap: the engine has no EN 1997-1 sliding resistance (undrained, Rd = A' cu / γM / γR;h, 6.5.3) nor the partial factors of Tables 5.3.4 and 5.3.6 with the Design Approaches; the JRC's numbers wait for it.")]
    public void Section_5_4_2_the_JRC_footing_B2_sliding_resistance_is_far_over_its_5_kN_under_DA1_DA2_and_DA3()
    {
        // Pages 139-140: Hd ≤ Rd + Rp;d (5.8) with the passive force left out, Rd = {A' cu/γM}/γR;h (5.9); the largest Hd of the
        // persistent and transient combinations is 5.03 kN and A' ≈ 4 m². With the effective area itself, 3.9951 m², the
        // resistances are 1.199, 0.856, 1.090 and 0.856 MN, a few thousandths under the book's, which rounds A' to 4 m².
        var (eL, eB) = Eccentricities(SlidingNd, SlidingMzd, SlidingMyd);
        var area = FootingDesign.SoilPressure(SlidingNd, L, B, eL, eB)!.Value;
        var a = area.BEff * area.LEff;

        // DA1-1: γM = 1.0, γR;h = 1.0, cud = 300 kPa, "Rd = 4·0,300/1,0 = 1,2 MN and Hd ≤ Rd is largely verified".
        var da11 = UndrainedSlidingResistance(a, Cuk, gammaM: 1.0, gammaRh: 1.0);
        // DA1-2: γM = 1.4, γR;h = 1.0, cud = 300/1.4 = 214 kPa, "Rd = 4·0,214/1,0 = 0,86 MN".
        var da12 = UndrainedSlidingResistance(a, Cuk, gammaM: 1.4, gammaRh: 1.0);
        // DA2: γM = 1.0, γR;h = 1.1 (R2), "Rd = 4·0,300/1,1 = 1,09 MN".
        var da2 = UndrainedSlidingResistance(a, Cuk, gammaM: 1.0, gammaRh: 1.1);
        // DA3: γM = 1.4 (M2), γR;h = 1.0 (R3), "Rd = 4·0,214/1,0 = 0,86 MN".
        var da3 = UndrainedSlidingResistance(a, Cuk, gammaM: 1.4, gammaRh: 1.0);

        Assert.Equal(1.2, da11, 0.01);
        Assert.Equal(0.86, da12, 0.01);
        Assert.Equal(1.09, da2, 0.01);
        Assert.Equal(0.86, da3, 0.01);
        foreach (var rd in new[] { da11, da12, da2, da3 })
            Assert.True(SlidingHd < 0.01 * rd, "Hd ≤ Rd is \"largely verified\": the load is under a hundredth of the resistance.");
    }

    // What the three skipped tests call once the engine has the clauses, in MN and m: eq. 5.7's R = A' (π + 2) cu sc ic / γR;v
    // with A' = (B − 2 eB)(L − 2 eL), sc = 1 + 0.2 B'/L', ic = ½(1 + √(1 − H/(A' cu))) and cu = cu,k/γM; the area A' that makes
    // R equal to NEd; and eq. 5.9's Rd = {A' cu/γM}/γR;h.
    static double UndrainedBearingResistance(double nd, double h, double l, double b, double eL, double eB, double cuk, double gammaM, double gammaRv) =>
        throw new NotImplementedException("EN 1997-1 Annex D's undrained bearing resistance is not in the engine.");

    static double UndrainedBearingArea(double nd, double cuk, double gammaM, double gammaRv, double sc, double ic) =>
        throw new NotImplementedException("EN 1997-1 Annex D's undrained bearing resistance is not in the engine.");

    static double UndrainedSlidingResistance(double area, double cuk, double gammaM, double gammaRh) =>
        throw new NotImplementedException("EN 1997-1 6.5.3's undrained sliding resistance is not in the engine.");
}
