using Lapin.Analysis.Design;
using Lapin.Analysis.Solver;

namespace Lapin.Engine.Tests;

/// <summary>
/// The effective flange width of EN 1992-1-1 5.3.2.1 (eq. 5.7, Figure 5.2) against the JRC's worked example "Eurocode 2:
/// design of concrete buildings", §3.2.1.1-3.2.1.3, printed pages 53-58: the continuous T-beam of axis 2, web 250 mm,
/// h 500 mm, d 372 mm, span 7125 mm, a 5750 mm bay each side (b_1 = b_2 = 2875 mm), C25/30. The b_eff the report derives at
/// mid-span (2611 mm, page 54) and the sagging and hogging reinforcement it gets from it (pages 57-58), and §3.2.1.5's slab
/// strip (page 66), whose arm runs above 0.95 d.
/// </summary>
public class Ec2WorkedExamplesJrcTests
{
    /// <summary>The JRC's C25/30 with its beam's own effective depth: d = 500 − (112 + 8 + 16/2) = 372 mm.</summary>
    static readonly ConcreteValues C25 = new ConcreteValues(25e6) with { Cover = 0.112 };

    /// <summary>A member's sagging (or hogging) moments at 21 stations from a function of x.</summary>
    static ForceSet Set(double l, Func<double, double> mz) =>
        new("uls/test", "test", Enumerable.Range(0, 21).Select(i => l * i / 20).Select(x => new Section(x, 0, 0, 0, 0, 0, mz(x))).ToList(), l);

    static Check Get(List<Check> cs, string key) => cs.Single(c => c.Key == key);
    static double V(Check c, string name) => c.Values.Single(v => v.Name == name).Value;

    // The JRC's beam: b_w = 250 mm, h = 500 mm, l = 7125 mm, b_1 = b_2 = 2875 mm.
    const double L = 7.125, B1 = 2.875, B2 = 2.875, Bw = 0.25;

    static ConcreteMember Beam(double beff = 0) => new(Bw, 0.5, L, false, C25, L, L) { Beff = beff };
    static double MidSpan => ConcreteDesign.EffectiveFlange(B1, B2, Bw, 0.85 * L);

    [Fact]
    public void Clause_5_3_2_1_effective_flange_width_of_the_JRC_T_beam()
    {
        // Mid-span l0 = 0.85 l = 6056 mm (Figure 5.2, a continuous beam's end span): b_eff,i = 0.2·2875 + 0.1·6056 = 1181 mm, under
        // both its limits (≤ b_1 = 2875 mm and ≤ 0.2 l0 = 1211 mm): b_eff = 2·1181 + 250 = 2611 mm (JRC pages 53-54, eq. 3.1-3.2).
        Assert.Equal(2.61125, MidSpan, 6);
        // An L-beam is the same formula with one side at nought: 250 + 1181 = 1431 mm, no separate rule.
        Assert.Equal(1.430625, ConcreteDesign.EffectiveFlange(0, B2, Bw, 0.85 * L), 6);
        // Nothing on either side gives the web back.
        Assert.Equal(Bw, ConcreteDesign.EffectiveFlange(0, 0, Bw, 0.85 * L), 9);
        // The support region, l0 = 0.15(l1 + l2) = 0.30 l = 2137.5 mm: there the 0.2 l0 limit governs (b_eff,i ≤ 427.5 mm), so
        // b_eff = 250 + 2·427.5 = 1105 mm. The JRC prints 1828 mm on page 54, keeping "b_eff,i ≤ b_i" of eq. 3.2 but not its
        // "≤ 0.2 l0"; that width is only there to spread the top bars over the support, and no check here uses it (hogging
        // stays on the web, and 6.2.4, which needs it, is the next clause).
        Assert.Equal(1.105, ConcreteDesign.EffectiveFlange(B1, B2, Bw, 0.30 * L), 6);
    }

    [Fact]
    public void Clause_6_1_sagging_reinforcement_of_the_JRC_T_beam_is_less_with_the_flange_than_on_the_web()
    {
        // Mid-span MEd = 89.3 kN·m on b_eff = 2611.2 mm, d = 372 mm (JRC page 57): K = 89.3/(2.6112·0.372²·25 000) = 0.009885.
        // The block's own arm, with no cap on z: z = 0.372·(0.5 + √(0.25 − 0.009885/(2·1/1.5))) = 0.36922 m, z/d = 0.9925, and
        // As = 89.3/(434 783·0.36922) = 556 mm², the JRC's number on the width the clause gives.
        var q = 8 * 89.3 / (L * L);
        var (checks, need) = ConcreteMembers.Check(Beam(MidSpan), [Set(L, x => q * x * (L - x) / 2)]);
        var bending = Get(checks, "concrete.bending");
        Assert.Equal(2.61125, V(bending, "b_eff"), 6);
        Assert.Equal(0.009885, V(bending, "K"), 6);
        Assert.Equal(0.36922, V(bending, "z"), 5);
        Assert.Equal(5.563, need.Bottom * 1e4, 3);
        // On the web alone, as the beam was designed before the clause: K = 89.3/(0.25·0.372²·25 000) = 0.10325, z = 0.34053 m,
        // As = 603 mm². The flange is what takes that 7.8 % of steel away, and it is what the pin above would fail without.
        var (plainChecks, plain) = ConcreteMembers.Check(Beam(), [Set(L, x => q * x * (L - x) / 2)]);
        Assert.Equal(6.0315, plain.Bottom * 1e4, 4);
        Assert.DoesNotContain(Get(plainChecks, "concrete.bending").Values, v => v.Name == "b_eff");
    }

    [Fact]
    public void Clause_6_1_a_profile_that_keeps_z_at_most_0_95_d_brings_the_JRC_T_beam_back_to_581_mm2()
    {
        // The cap is a profile's choice (ConcreteNdp.LeverArmMax), none by default. The same mid-span section, K = 0.009885,
        // under a profile registered with 0.95: z = min(0.36922, 0.95·0.372 = 0.3534) = 0.3534 m and As = 89.3/(434 783·0.3534)
        // = 581 mm², the number Lapin gave before issue #174; the recommended profile still gives the block's 556 mm².
        Assert.Null(ConcreteNdp.RecommendedProfile.LeverArmMax);
        var capped = ConcreteNdp.Register(new ConcreteNdp("test-z-0.95d", "Test: z ≤ 0.95 d", LeverArmMax: 0.95));
        var q = 8 * 89.3 / (L * L);
        var member = new ConcreteMember(Bw, 0.5, L, false, C25 with { Ndp = capped }, L, L) { Beff = MidSpan };
        var (checks, need) = ConcreteMembers.Check(member, [Set(L, x => q * x * (L - x) / 2)]);
        var bending = Get(checks, "concrete.bending");
        Assert.Equal(0.009885, V(bending, "K"), 6);
        Assert.Equal(0.3534, V(bending, "z"), 6);
        Assert.Equal(5.8118, need.Bottom * 1e4, 3);
        var (_, open) = ConcreteMembers.Check(Beam(MidSpan), [Set(L, x => q * x * (L - x) / 2)]);
        Assert.Equal(5.563, open.Bottom * 1e4, 3);
        // The cap only bites above it: d at K = 0 becomes 0.95 d, and 0.82 d at K' stays the block's.
        var c = C25 with { Ndp = capped };
        Assert.Equal(0.95 * 0.372, c.LeverArm(0, 0.372), 12);
        Assert.Equal(C25.LeverArm(C25.KPrime, 0.372), c.LeverArm(c.KPrime, 0.372), 12);
    }

    [Fact]
    public void Clause_6_1_hogging_at_the_JRC_support_stays_on_the_web_with_the_flange_or_without_it()
    {
        // At the intermediate support MEd = 132.9 kN·m, b = b_w = 250 mm (the slab is in tension there, JRC page 58):
        // K = 132.9/(0.25·0.372²·25 000) = 0.15366 ≤ K' = 0.1968, z = 0.372·(0.5 + √(0.25 − 0.15366/(2·1/1.5))) = 0.32256 m,
        // As = 132.9/(434 783·0.32256) = 947 mm², the JRC's 947 mm².
        var hog = Set(L, _ => -132.9);
        var (withChecks, with) = ConcreteMembers.Check(Beam(MidSpan), [hog]);
        var (withoutChecks, without) = ConcreteMembers.Check(Beam(), [hog]);
        Assert.Equal(9.4764, with.Top * 1e4, 3);
        Assert.Equal(with.Top, without.Top, 12);
        Assert.Equal(with.Bottom, without.Bottom, 12);
        // The same z either way: the flange is in the check's values, not in the moment's width.
        Assert.Equal(V(Get(withChecks, "concrete.bending"), "z"), V(Get(withoutChecks, "concrete.bending"), "z"), 12);
        Assert.Equal(0.322558, V(Get(withChecks, "concrete.bending"), "z"), 6);
    }

    [Fact]
    public void Clause_6_1_slab_strip_of_the_JRC_uses_the_blocks_own_arm_above_0_95_d()
    {
        // JRC §3.2.1.5, page 66: the one-metre slab strip, MEd = 18.32 kN·m per metre, d = 143 mm, C25/30 (the report's
        // z/d = 0.972 and As = 303 mm²). K = 18.32/(1·0.143²·25 000) = 0.035835, so z = 0.143·(0.5 + √(0.25 − 0.035835/1.3333))
        // = 0.13905 m; the arm is 0.972 d, past the 0.95 d a cap would stop it at, and As = 18.32/(434 783·0.13905) = 303 mm².
        var c = new ConcreteValues(25e6);
        var d = 0.143;
        var (area, as2, k, z) = ConcreteDesign.Bending(18.32, 1, d, c.Edge, c);
        Assert.Equal(0.035835, k, 6);
        Assert.Equal(0.9724, z / d, 4);
        Assert.Equal(0.13905, z, 5);
        Assert.Equal(3.030, area * 1e4, 3);
        Assert.Equal(0, as2);
        // The arm is the block's at every K below K', d when nothing is asked of the section: no cap anywhere in between.
        Assert.Equal(d, c.LeverArm(0, d), 12);
        Assert.Equal(d * 0.82, c.LeverArm(c.KPrime, d), 3);
    }


    [Fact]
    public void Clause_7_3_4_crack_width_of_the_JRC_slab_with_embedded_elements_at_the_internal_support_and_midspan()
    {
        // JRC §3.3.2.1, printed pages 98-99 (PDF pages 108-109): a slab with embedded elements, C25/30, fctm 2.6 MPa,
        // fct,eff = fctm, kt 0.4, k1 0.8, k3 3.4, k4 0.425, αe = Es/Ecm ≈ 7 in the book's hand calculation.
        // Internal support: As = 1256 mm² in hc,ef = 50 mm per metre, so ρp,eff = 1256/(1000·50) = 0.02512; φ = 20 mm,
        // c = 19 mm, k2 = 1.0 (concentric tension): sr,max = 3.4·19 + 0.8·1.0·0.425·20/0.02512 = 64.6 + 270.7 = 335.3 mm
        // (the JRC prints 335 mm, page 98). σs = 190.2 MPa, so εsm − εcm = (190.2 − 0.4·2.6/0.02512·(1 + 7·0.02512))/200000
        // = 0.71e-3 (the JRC's number) and wk = 335.3·0.71e-3 = 0.24 mm, under wmax 0.3 mm for XC2/XC3 (Table 7.1N).
        // Lapin's fctm = 0.30·25^(2/3) = 2.565 MPa, Ecm = 22·((25 + 8)/10)^0.3 = 31.48 GPa, αe = 6.354: the same formulas give
        // εsm − εcm = 0.7142e-3 and wk = 0.2395 mm; the rounding of fctm and αe is the only difference from the JRC's page.
        var c = C25;
        var rho = 1256e-6 / 0.05;
        Assert.Equal(0.02512, rho, 8);
        Assert.Equal(0.33530, ConcreteDesign.CrackSpacing(0.019, 0.020, rho, c, k2: 1.0), 5);
        Assert.Equal(0.71419e-3, ConcreteDesign.CrackStrain(190.2e3, rho, c), 7);
        Assert.Equal(0.23947, ConcreteDesign.CrackSpacing(0.019, 0.020, rho, c, k2: 1.0) * ConcreteDesign.CrackStrain(190.2e3, rho, c) * 1000, 4);
        Assert.Equal(0.3, c.Ndp.WmaxOf("XC2"), 12);
        Assert.Equal(0.4, c.Ndp.WmaxOf("XC1"), 12);

        // Mid-span: As = 226 mm² per 120 mm rib, hc,ef = 82.5 mm, so ρp,eff = 226/(120·82.5) = 0.022828; φ = 12 mm, c = 29 mm,
        // k2 = 0.5 (bending): sr,max = 3.4·29 + 0.8·0.5·0.425·12/0.022828 = 98.6 + 89.4 = 188.0 mm (the JRC rounds ρ to 2.28 %
        // and prints 188.1 mm). σs = 270 MPa: εsm − εcm = 1.0927e-3 (the JRC prints 1.09e-3) and wk = 188.0·1.0927e-3 = 0.205 mm
        // (the JRC prints 0.20 mm), under 0.3 mm.
        var rho2 = 226e-6 / (0.12 * 0.0825);
        var sr2 = ConcreteDesign.CrackSpacing(0.029, 0.012, rho2, c);
        Assert.Equal(0.022828, rho2, 6);
        Assert.Equal(0.18796, sr2, 5);
        Assert.Equal(1.09269e-3, ConcreteDesign.CrackStrain(270e3, rho2, c), 7);
        Assert.Equal(0.20538, sr2 * ConcreteDesign.CrackStrain(270e3, rho2, c) * 1000, 4);
        // The limit stays above both: 0.3 mm (Table 7.1N, XC2).
        Assert.True(sr2 * ConcreteDesign.CrackStrain(270e3, rho2, c) < c.Ndp.WmaxOf("XC2") / 1000);
    }
}
