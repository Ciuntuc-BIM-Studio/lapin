using Lapin.Analysis.Design;
using Lapin.Analysis.Solver;
using Lapin.Platform.Analysis;

namespace Lapin.Engine.Tests;

/// <summary>
/// The effective flange width of EN 1992-1-1 5.3.2.1 (eq. 5.7, Figure 5.2) against the JRC's worked example "Eurocode 2:
/// design of concrete buildings", §3.2.1.1-3.2.1.3, printed pages 53-58: the continuous T-beam of axis 2, web 250 mm,
/// h 500 mm, d 372 mm, span 7125 mm, a 5750 mm bay each side (b_1 = b_2 = 2875 mm), C25/30. The b_eff the report derives at
/// mid-span (2611 mm, page 54) and the sagging and hogging reinforcement it gets from it (pages 57-58), and §3.2.1.5's slab
/// strip (page 66), whose arm runs above 0.95 d. And §4.2.1.1, pages 107-110, the footing B-2: the soil pressure of EN 1997-1
/// Annex 1, the tension force of EN 1992-1-1 9.8.2.2 and its bars, and Table 4.1.2 (page 104)'s anchorage lengths of footings.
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

    // The JRC's beam: b_w = 250 mm, h = 500 mm, l = 7125 mm, b_1 = b_2 = 2875 mm, the flange 180 mm thick.
    const double L = 7.125, B1 = 2.875, B2 = 2.875, Bw = 0.25, Hf = 0.18;
    const double SlabL = 6.0;

    static ConcreteMember Beam(double beff = 0, double hf = 0) =>
        new(Bw, 0.5, L, false, C25, L, L) { Beff = beff, FlangeH1 = hf, FlangeH2 = hf, Flange1 = hf > 0 ? beff / 2 - Bw / 2 : 0, Flange2 = hf > 0 ? beff / 2 - Bw / 2 : 0 };
    static double MidSpan => ConcreteDesign.EffectiveFlange(B1, B2, Bw, 0.85 * L);

    /// <summary>The JRC's shear at the section just past a support (their VEd,red at distance d) with a sagging moment there.</summary>
    static ForceSet Shear(double v) =>
        new("uls/test", "test", [new Section(0, 0, v, 0, 0, 0, 0), new Section(0.372, 0, v, 0, 0, 0, 43), new Section(L, 0, 0, 0, 0, 0, 89.3)], L);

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
    public void Clause_6_2_4_web_flange_shear_of_the_JRC_T_beam_at_support_A()
    {
        // JRC "Eurocode 2: design of concrete buildings - Worked examples" §3.2.1.4, printed pages 61-63: the T-beam of axis 2 at
        // support A, b_w 250 mm, h 500, d 372, b_eff 2611.2 mm (5.3.2.1, the test above), hf 180 mm, C25/30, VEd,red 115.52 kN.
        // vEd = ½(b_eff − b_w)/b_eff · VEd/(z hf) = (1180.6/2611.2)·115.52/(0.9·0.372·0.180) = 0.45213·1916.94 = 866.7 kN/m² (0.87,
        // page 62). c.Cover 112 mm gives d = 372 and z = 0.9 d = 334.8 mm.
        var (checks, _) = ConcreteMembers.Check(Beam(MidSpan, Hf), [Shear(115.52)]);
        var ws = Get(checks, "concrete.flangeShear");
        Assert.Equal(866.7, V(ws, "vEd"), 0);
        Assert.Equal(1.180625, V(ws, "b_i"), 6);
        Assert.Equal(0.18, V(ws, "h_f"), 9);
        // k fctd (6.2.4(6)): fctd = αct fctk,0.05/γc = 1.0·0.7·2.56496/1.5 = 1.19698 MPa (page 62: 1.8/1.5 = 1.2), k = 0.4: 0.47879 MPa
        // = 478.8 kN/m², under the 866.7: the junction needs transverse reinforcement (the JRC's conclusion at 0.87 > 0.48).
        Assert.Equal(1196.98, V(ws, "fctd"), 1);
        Assert.Equal(478.79, V(ws, "k fctd"), 1);
        // Past k fctd, 6.2.4(4): cot θf = 2.0 (the compression flange's limit, 6.2.4(4)'s recommended value, the strut carrying
        // 0.54·16 666.7·0.4 = 3600 kN/m²) and Asf/sf = vEd hf/(cot θf fywd) = 866.7·0.18/(2.0·434 782.6) = 1.794 cm²/m (0.18 mm²/mm,
        // page 63: ϕ8/250 = 0.20). The strut at cot θf = 1 carries 0.5 ν1 fcd = 4500 kN/m²: utilisation 866.7/4500 = 0.1926.
        Assert.Equal(2.0, V(ws, "cot θf"), 9);
        Assert.Equal(3600, V(ws, "vRd,max"), 0);
        Assert.Equal(1.7941, V(ws, "Asf/sf"), 3);
        Assert.Equal(0.1926, ws.Utilisation, 4);
        Assert.Contains("transverse bars", ws.Note);
        // A shear the strut cannot carry even at cot θf = 1 (over 4500 kN/m², some 600 kN here) fails the check, and no bar is
        // designed: the flange is too thin or the web too narrow (6.2.4(4), eq. 6.22).
        var (over, _) = ConcreteMembers.Check(Beam(MidSpan, Hf), [Shear(640)]);
        var fail = Get(over, "concrete.flangeShear");
        Assert.True(fail.Utilisation > 1);
        Assert.Equal(0, V(fail, "Asf/sf"), 9);
        Assert.Equal(1.0, V(fail, "cot θf"), 9);
        Assert.Contains("strut's capacity", fail.Note);
        // A beam with no slab has no flange, and so no junction to check.
        Assert.DoesNotContain(ConcreteMembers.Check(Beam(MidSpan), [Shear(115.52)]).Checks, c => c.Key == "concrete.flangeShear");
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

    [Fact]
    public void Clause_7_4_3_calculated_deflection_of_the_JRC_slab_on_beams_strip()
    {
        // JRC §3.3.1.1 printed pages 92-95 gives the span/depth method (7.4.2, its eqs. 3.48-3.50) and names the refined
        // calculation of 7.4.3 only as an alternative, with no worked deflection of its own. Its slab-on-beams strip is
        // §3.2.1.5 pp. 64-66 and §3.3.1.3 p. 94: 180 mm thick, d = 143 mm, C25/30, required steel 0.44 % = 629.2 mm²/m,
        // quasi-permanent moment Mqp = 20.5 kN·m/m over 6.0 m. The span/depth ratio at rho 0.44 %, rho0 = 0.005 and K = 1.3
        // (JRC eq. 3.48, p. 92) is 26.427; the stream's l/d 40.1 called for the refined 7.4.3 calculation (p. 95).
        Assert.Equal(26.427, ConcreteDesign.SpanDepth(0.0044, 0, 25, 1.3), 3);

        // EN 1992-1-1 7.4.3 with the guide's terms: φ = 2 (the profile's default), β = 0.5 (sustained loads), Ec,eff =
        // Ecm/(1 + φ) = 10.492 GPa, αe = 19.062; Mcr = 2.565·1.0·0.18²/6 = 13.851 kN·m/m; cracked x = 47.790 mm and
        // If = 1.4511e-4 m⁴/m, ζ = 1 − 0.5(13.851/20.5)² = 0.77175; curvature κ = ζ κII + (1 − ζ) κI = 0.011256 1/m.
        var r = ConcreteDesign.Curvature(1.0, 0.18, 0.143, 0.037, 629.2e-6, 0, 20.5, C25)!;
        Assert.True(r.Cracked);
        Assert.Equal(10491935.4, r.EcEff, 1);
        Assert.Equal(19.06226, 200e6 / r.EcEff, 4);
        Assert.Equal(13.8508, r.Mcr, 4);
        Assert.Equal(47.79007, r.X * 1000, 3);
        Assert.Equal(0.000145107, r.InertiaCracked, 9);
        Assert.Equal(0.771749, r.Zeta, 5);
        Assert.Equal(0.00378639, r.CurvatureUncracked, 7);
        Assert.Equal(0.01346511, r.CurvatureCracked, 7);
        Assert.Equal(0.01125594, r.Curvature, 7);

        // On a simply supported 6 m strip with the JRC peak moment 20.5 kN·m/m (q = 8 M/L² = 4.556 kN/m), the curvature
        // integrated along the span gives 37.621 mm at mid-span, over L/250 = 24 mm: the 40.1 l/d the JRC reports exceeds its
        // 26.4 limit and the refined calculation confirms the strip needs more steel than 0.44 %.
        var q = 8 * 20.5 / (SlabL * SlabL);
        double CurvatureAt(double x)
        {
            var m = q * x * (SlabL - x) / 2;
            return m <= 1e-12 ? 0 : ConcreteDesign.Curvature(1.0, 0.18, 0.143, 0.037, 629.2e-6, 0, m, C25)!.Curvature;
        }
        var (w, at) = ConcreteDesign.DeflectionFromCurvature(CurvatureAt, SlabL);
        Assert.Equal(37.6208, w * 1000, 3);
        Assert.Equal(3.0, at, 2);
        Assert.Equal(1.5675, w / (SlabL / 250), 3);
    }

    [Fact]
    public void Clause_7_4_3_a_JRC_slab_strip_member_check_reports_the_deflection_under_slsq()
    {
        // The same slab-on-beams strip (§3.2.1.5 p. 64-66, §3.3.1.3 p. 94): the ULS end-span moment 36.95 kN·m/m gives the
        // bending steel need (K = 0.072277, z = 0.13478 m, As = 630.57 mm²/m, above As,min = 190.73), and with the top
        // As,min as compression steel the SLS quasi-permanent moment 20.5 kN·m/m over 6 m gives 37.380 mm at mid-span,
        // utilisation 1.5575 against L/250 = 24 mm.
        var slabC = new ConcreteValues(25e6, Cover: 0.030, Bar: 0.014, Stirrup: 0.0);
        var beam = new ConcreteMember(1.0, 0.18, SlabL, false, slabC, SlabL, SlabL, 1.3, "end span of a continuous beam");
        var ulsM = 36.95;
        var slsqM = 20.5;
        var uls = Set(SlabL, x => 4 * ulsM * x * (SlabL - x) / (SlabL * SlabL));
        var slsq = new ForceSet("slsq/test", "SLS quasi-permanent", Enumerable.Range(0, 401).Select(i =>
        {
            var x = SlabL * i / 400;
            return new Section(x, 0, 0, 0, 0, 0, 4 * slsqM * x * (SlabL - x) / (SlabL * SlabL));
        }).ToList(), SlabL);
        var (checks, need) = ConcreteMembers.Check(beam, [uls], [slsq], "XC2");
        Assert.Equal(630.57, need.Bottom * 1e6, 2);
        Assert.Equal(190.73, need.Top * 1e6, 2);
        var defl = Get(checks, "concrete.deflectionCalc");
        Assert.Equal("slsq/test", defl.Combination);
        Assert.Equal(37.3799, V(defl, "w"), 3);
        Assert.Equal(24.0, V(defl, "limit"), 2);
        Assert.Equal(1.5575, defl.Utilisation, 4);
        Assert.Equal(2.0, V(defl, "φ"), 6);
        Assert.Equal(0.5, V(defl, "β"), 6);
        // The span/depth row stays beside it as before (JRC eq. 3.48, p. 92) and the crack row is unchanged.
        Assert.Contains(checks, c => c.Key == "concrete.deflection" && c.Clause.Contains("7.4.2"));
        Assert.Contains(checks, c => c.Key == "concrete.crack");
    }

    /// <summary>The JRC's footing B-2 (Figure 4.2.1, page 107): 2.00 × 2.00 m, 800 mm deep, under a 500 × 500 mm column.</summary>
    static readonly AnalyticalFooting FootingB2 = new("pad", 2.0, 2.0, 0.8, 0.5, 0.5);

    /// <summary>Combination 10 of Table 4.2.1 (page 108), the highest soil pressure: NEd 5780.18 kN, the eccentricities taken as nought.</summary>
    static readonly FootingLoad Comb10 = new("uls/10", "Combination 10", 5780.18, 0, 0);

    [Fact]
    public void Clause_9_8_2_2_footing_B2_soil_pressure_effective_pressure_and_the_tension_force()
    {
        // §4.2.1.1, pages 107-110. Combination 10 (Table 4.2.1) has eL = 0.8 mm and eB = −0.4 mm, which the book takes as nought:
        // σEd = NEd/(B' L') = 5780.18/(2.00 · 2.00) = 1445 kN/m².
        var p = FootingDesign.SoilPressure(5780.18, 2.0, 2.0, 0, 0)!.Value;
        Assert.Equal(1445.0, p.Sigma, 0);
        Assert.Equal(2.0, p.LEff, 12);
        // With the table's own eccentricities L' = 2.00 − 2·0.0008 = 1.9984 m and B' = 2.00 − 2·0.0004 = 1.9992 m: σEd = 1446.8
        // kN/m², 0.1 % over the book's, which is why it may take them as nought.
        var e = FootingDesign.SoilPressure(5780.18, 2.0, 2.0, 0.0008, -0.0004)!.Value;
        Assert.Equal(1.9984, e.LEff, 9);
        Assert.Equal(1.9992, e.BEff, 9);
        Assert.Equal(1446.8, e.Sigma, 1);
        // σ'Ed = σEd − qsw,d = 1445 − 1.35 · 25 · 0.80 = 1418 kN/m² (Figure 4.2.3, page 109).
        Assert.Equal(27.0, FootingDesign.SelfWeight(0.8), 9);
        Assert.Equal(1418.0, 1445.0 - FootingDesign.SelfWeight(0.8), 9);
        // a = 500 mm, e = 0.15 a = 75 mm, d = h − cnom − 1.5 φ = 800 − 40 − 1.5 · 16 = 736 mm, zi = 0.9 d = 662 mm (page 110), and the
        // largest force at x = b/2 − 0.35 a = 1.000 − 0.175 = 0.825 m.
        Assert.Equal(0.736, FootingDesign.EffectiveDepth(0.8, 0.04, 0.016), 12);
        Assert.Equal(0.825, FootingDesign.CriticalX(2.0, 0.5), 12);
        // Fs(x) = Rd(x) ze(x)/zi with Rd = σ'Ed b' x = 2836 x and ze = b/2 − 0.35 a − x/2, which the book writes as
        // Fs(x) = 2836 x (0.825 − 0.5 x)/0.662, at the book's σ'Ed 1418 kN/m² and zi 0.662 m.
        foreach (var x in new[] { 0.1, 0.2, 0.4, 0.6, 0.825 })
            Assert.Equal(2836 * x * (0.825 - 0.5 * x) / 0.662, FootingDesign.TensionForce(1418, 2.0, 2.0, 0.825, 0.662, x), 9);
        // Fs,max = Fs(0.825) = 1457.9 kN, and the first crack at xmin = h/2 = 0.40 m: Fs(0.40) = 1071.0 kN (page 110).
        var fsMax = FootingDesign.TensionForce(1418, 2.0, 2.0, 0.825, 0.662, 0.825);
        Assert.Equal(1457.9, fsMax, 1);
        Assert.Equal(1071.0, FootingDesign.TensionForce(1418, 2.0, 2.0, 0.825, 0.662, 0.4), 1);
        // Past the critical section the force is not larger.
        Assert.Equal(fsMax, FootingDesign.TensionForce(1418, 2.0, 2.0, 0.825, 0.662, 1.0), 9);
        // As = Fs,max/(fyk/γs) = 1457.9/434.78 = 3353 mm², 17 Ø16 (17 · 201.06 = 3418 mm²).
        var c = new ConcreteValues(25e6);
        Assert.Equal(3353, fsMax / c.Fyd * 1e6, 0);
        Assert.Equal(17, (int)Math.Ceiling(fsMax / c.Fyd / (Math.PI * 0.016 * 0.016 / 4)));
    }

    [Fact]
    public void Clause_8_4_table_4_1_2_anchorage_lengths_of_footing_bars()
    {
        // Table 4.1.2 (page 104), footings of C25/30 with cnom = 40 mm: the straight bar's design anchorage lbd in tension, good bond,
        // at fyd, by its diameter: 8 mm 226, 10 mm 283, 12 mm 339, 14 mm 408, 16 mm 500, 20 mm 686, 25 mm 918 (the book rounds to
        // the whole millimetre). lbd = α2 lb,rqd, lb,rqd = (φ/4) fyd/fbd, fbd = 2.25 fctd = 2.693 MPa, α2 = 1 − 0.15 (cnom − φ)/φ ≥ 0.7.
        var c = new ConcreteValues(25e6);
        (double Phi, double Lbd)[] book = [(8, 226), (10, 283), (12, 339), (14, 408), (16, 500), (20, 686), (25, 918)];
        foreach (var (phi, lbd) in book)
            Assert.InRange(FootingDesign.Anchorage(phi / 1000, 0.04, c.Fyd, c).Lbd * 1000, lbd - 1, lbd + 1);
        // Part of the stress only needs part of the length (page 110: lb = lbd Fs(xmin)/(As fyd)), and never under lb,min (8.4.4(1)):
        // 10 φ = 160 mm for a Ø16 at a tenth of fyd, where 0.3 lb,rqd is 19 mm.
        Assert.Equal(0.160, FootingDesign.Anchorage(0.016, 0.04, 0.1 * c.Fyd, c).Lbd, 12);
    }

    [Fact]
    public void Clause_9_8_2_2_footing_B2_checks_end_to_end_with_the_books_marginal_anchorage()
    {
        // The JRC's footing, whole: Ø16 bars (the book's assumption for d), cnom 40 mm, C25/30, B500.
        var c = new ConcreteValues(25e6);
        var r = FootingDesign.Check(FootingB2, [Comb10], c);
        var tension = Get(r.Checks, "footing.tension");
        Assert.Equal("uls/10", tension.Combination);
        Assert.Equal(1445.045, V(tension, "σEd"), 3);
        Assert.Equal(1418.045, V(tension, "σ'Ed"), 3);
        Assert.Equal(0.825, V(tension, "x"), 12);
        // The book's zi = 662 mm is 0.9 · 736 = 662.4 mm rounded, so Fs,max is 1457.06 kN here where the book has 1457.9 kN (0.06 %),
        // and As = 3351 mm² where it has 3353 mm²; either way 17 Ø16, 3418 mm².
        Assert.Equal(0.6624, V(tension, "zi"), 12);
        Assert.Equal(1457.06, V(tension, "Fs,max"), 2);
        Assert.Equal(33.5124, V(tension, "As,req"), 4);
        Assert.Equal(19.6333, V(tension, "As,min"), 4);
        Assert.Equal(17, V(tension, "bars"), 12);
        Assert.Equal(34.1805, V(tension, "As,prov"), 4);
        Assert.Equal(3351.24e-6, r.As[0], 8);
        Assert.Equal([17, 17], r.Bars);
        // Page 110: Fs(xmin) = 1071.0 kN; lb = lbd Fs(xmin)/(As fyd) = 500 · 1071.0/1485.7 = 360 mm and lb + cnom = 400 mm = xmin = 400 mm,
        // a footing at the limit. Unrounded (zi 0.6624 m, lbd 500.45 mm, 17 Ø16 = 3418 mm²) the same bars give Fs(xmin) = 1070.4 kN,
        // lb = 360.5 mm and 400.5 mm against 400 mm: a utilisation of 1.001, the book's rounding of lbd to 500 mm making it exactly 1.
        var anchorage = Get(r.Checks, "footing.anchorage");
        Assert.Equal(1070.38, V(anchorage, "Fs(xmin)"), 2);
        Assert.Equal(360.46, V(anchorage, "lb"), 2);
        Assert.Equal(400, V(anchorage, "xmin"), 9);
        Assert.Equal(1.0011, anchorage.Utilisation, 4);
        // The least bar diameter 8 mm (9.8.2.1(1)) against Ø16: 0.5.
        Assert.Equal(0.5, Get(r.Checks, "footing.bars").Utilisation, 12);
    }

    [Fact]
    public void Clause_9_8_2_2_a_rectangular_pad_with_eccentric_load_takes_the_effective_area_and_its_worse_direction()
    {
        // A 2.50 × 2.00 m pad under a 500 × 400 mm column, the JRC's NEd and depth, with eL = 0.30 m and eB = 0.10 m (EN 1997-1 Annex D):
        // L' = 2.50 − 0.60 = 1.90 m, B' = 2.00 − 0.20 = 1.80 m, σEd = 5780.18/(1.90 · 1.80) = 1690.11 kN/m², σ'Ed = 1663.11 kN/m².
        // Along the length (the span L = 2.50 m, across B' = 1.80 m): x = 1.25 − 0.35 · 0.5 = 1.075 m, Fs,max = σ'Ed B' x²/(2 zi) with zi 0.6624 m
        // = 2611.3 kN, As = 6006 mm², 30 Ø16; across the width (the span B = 2.00 m, across L' = 1.90 m): x = 1.00 − 0.35 · 0.4 = 0.86 m,
        // Fs,max = 1764.1 kN, As = 4057 mm², 21 Ø16 (above its As,min = 2454 mm²).
        var pad = new AnalyticalFooting("pad", 2.5, 2.0, 0.8, 0.5, 0.4);
        var r = FootingDesign.Check(pad, [new FootingLoad("uls/e", "Eccentric", 5780.18, 0.30, 0.10)], new ConcreteValues(25e6));
        var tension = Get(r.Checks, "footing.tension");
        Assert.Equal(1690.11, V(tension, "σEd"), 2);
        Assert.Equal(1663.11, V(tension, "σ'Ed"), 2);
        Assert.Equal(1.075, V(tension, "x"), 12);
        Assert.Equal(2611.32, V(tension, "Fs,max"), 2);
        Assert.Equal(30, V(tension, "bars"), 12);
        Assert.Equal([30, 21], r.Bars);
        Assert.Equal(6006.04e-6, r.As[0], 8);
        Assert.Equal(4057.41e-6, r.As[1], 8);
        Assert.Contains("along the length L", tension.Note);
    }
}
