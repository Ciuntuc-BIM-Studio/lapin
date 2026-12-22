using Lapin.Analysis.Design;

namespace Lapin.Engine.Tests;

/// <summary>
/// Shear at the contact between concretes of different ages, §6.2.8 of Spain's <i>Guía de aplicación del Código Estructural a la
/// edificación — Hormigón Armado</i> (Arroyo Portero and Calle García, Ministerio de Vivienda y Agenda Urbana, March 2025, revised
/// October 2025), printed pages 78-81: the shear along the joint VEd ≤ VRd (6.16), VEd = ΔM/0.9d over a length l (6.17-6.20) with
/// the two reductions for a joint that crosses only part of the compressed block or of the tension steel (6.21, 6.22), and
/// VRd = νRd b l with νRd = c fctd + μ ρ fyd ≤ 0.5 ν fcd (6.23-6.25) and the c and μ of Table 6.2.8.a by the joint's surface. The
/// Código Estructural's Anejo 19 §6.2.5 (BOE núm. 190, pages 98366-98368) is the clause it comes from: it works in stresses,
/// vEdi = β VEd/(z bi) (6.24) and vRdi = c fctd + μ σn + ρ fyd (μ sin α + cos α) ≤ 0.5 ν fcd (6.25), with the same c and μ for
/// the same four surfaces. The guide leaves out σn, since "usualmente σn es nulo" (page 81), and α, the bars being perpendicular to
/// the joint, and the Código adds a rough surface's asperities of at least 3 mm about 40 mm apart and half of c under fatigue or
/// dynamic loads, neither of which the guide's table carries.
///
/// The guide works no element end to end, so the example under every test is one tied together here with its numbers worked out
/// by hand: a 6 m simply supported composite beam, HA-25 and B500S, 300 mm wide at the joint, d = 500 mm, under a design load of
/// 80 kN/m taken as given (the combinations of CTE DB-SE and DB-SE-AE that would give it are not part of this clause), with its
/// joint between the precast web and the topping at the beam's full width and the stirrups across it Ø8 in two legs, 150 mm apart.
/// V at the support is 80 × 6/2 = 240 kN and Mmax = 80 × 6²/8 = 360 kN·m at midspan, so li, from zero moment to the maximum, is 3 m.
///
/// Lapin has the inputs of eq. 6.24 (fctd, ν and fcd, tested in ConcreteNdpTests and below), but not the check: ConcreteDesign has
/// the web's VRd,c, VRd,max and links and the web-flange junction of 6.2.4 (WebFlange), and nothing for EN 1992-1-1 6.2.5, which is
/// where the guide's §6.2.8 lives. There is no VEd over a length, no surface classes with c and μ, no ρ across a joint and no
/// VRd of it. The skipped tests hold the guide's worked numbers for the day a check exists; removing a skip without writing the
/// check fails the test rather than passing it.
/// </summary>
public class Ec2SpainGuideJointShearTests
{
    const string Gap = "Lapin has no check of shear at a joint between concretes of different ages (EN 1992-1-1 6.2.5, Código Estructural A19 6.2.5, Guía CE 6.2.8): no VEd over a length, no c and μ by surface (Table 6.2.8.a), no ρ across the joint and no VRd = νRd b l.";

    static readonly ConcreteValues C25 = new(25e6);
    static readonly ConcreteValues C30 = new(30e6);

    [Fact]
    public void Table_3_1_5_a_the_tensile_strength_fctd_of_eq_6_24_follows_the_guides_printed_classes()
    {
        // §3.1.9, page 31: fct,d = fctk,0.05/γc (3.4), γc = 1.5 (§1.7.1), and Table 3.1.5.a, page 28, prints fctm and fctk,0.05 to
        // one decimal: HA-25 2.6 and 1.8 N/mm², HA-30 2.9 and 2.0. Eq. 6.24's c fctd is those over 1.5: 1.8/1.5 = 1.2 and
        // 2.0/1.5 = 1.33 N/mm² to the table's rounding, so a rough joint (c = 0.4) in HA-25 has 0.4 × 1.2 = 0.48 N/mm² of
        // cohesion before any steel crosses it.
        Assert.Equal(1.5, C25.GammaC, 9);
        Assert.Equal(2.6, C25.Fctm, 1);
        Assert.Equal(1.8, C25.Fctd * C25.GammaC, 1);
        Assert.Equal(2.9, C30.Fctm, 1);
        Assert.Equal(2.0, C30.Fctd * C30.GammaC, 1);
        Assert.Equal(0.48, 0.4 * C25.Fctd, 2);
    }

    [Fact(Skip = Gap)]
    public void Clause_6_2_8_eq_6_17_to_6_20_the_shear_along_the_joint_from_the_shear_diagram()
    {
        // Pages 78-80: VEd = (M2 − M1)/0.9d (6.17), M2 − M1 the area of the shear diagram, (V1 + V2)/2 × l (6.18). Taken a metre at a
        // time from the support, where V runs 240, 160, 80, 0 kN (80 kN/m): 0.9d = 0.45 m and the areas (240 + 160)/2 = 200,
        // (160 + 80)/2 = 120 and (80 + 0)/2 = 40 kN·m give VEd = 444.4, 266.7 and 88.9 kN in the three metres. Over the whole
        // li = 3 m, from zero moment to the maximum, (Vi + Vd)/2 × l/0.9d (6.19) = (240 + 0)/2 × 3/0.45 = 800.0 kN, and M/0.9d (6.20)
        // = 360/0.45 = 800.0 kN: the same shear, which is also the three metres' sum, 444.4 + 266.7 + 88.9.
        Assert.Fail(Gap);
    }

    [Fact(Skip = Gap)]
    public void Clause_6_2_8_eq_6_21_a_joint_in_the_compressed_zone_carries_the_new_concretes_share_of_the_block()
    {
        // Page 80: when the joint is in the compressed zone and does not cross the whole block, VEd = M/0.9d × e/x (6.21), e the
        // thickness of the new concrete and x the depth of the compressed block, the guide's own words. The beam above with its
        // topping 80 mm thick over a block 250 mm deep: 800.0 × 0.08/0.25 = 256.0 kN. A joint that crosses the whole block
        // takes no reduction, 800.0 kN (6.20).
        Assert.Fail(Gap);
    }

    [Fact(Skip = Gap)]
    public void Clause_6_2_8_eq_6_22_a_joint_in_the_tension_zone_carries_the_new_concretes_share_of_the_steel()
    {
        // Page 80: when the joint is in the tension zone and does not cross all the bars, VEd = M/0.9d × Tn/T (6.22), Tn the force
        // of the tension steel in the new concrete and T the whole force. Of five equal bars, two in the new concrete: Tn/T = 2/5
        // = 0.4 and 800.0 × 0.4 = 320.0 kN; four of five, 640.0 kN.
        Assert.Fail(Gap);
    }

    [Fact(Skip = Gap)]
    public void Clause_6_2_8_eq_6_23_and_6_24_the_resistance_of_a_rough_joint_with_stirrups_across_it()
    {
        // Pages 80-81: VRd = νRd b l (6.23) with νRd = c fctd + μ ρ fyd (6.24) and, from Table 6.2.8.a, c = 0.4 and μ = 0.7 for a
        // rough surface (brushed, exposed aggregate). Two Ø8 legs are 100.53 mm² across every 150 mm of a 300 mm wide joint:
        // ρ = 100.53/(300 × 150) = 0.002234. fctd = 1.19698 N/mm² (HA-25), fyd = 500/1.15 = 434.78 N/mm²:
        // νRd = 0.4 × 1.19698 + 0.7 × 0.002234 × 434.78 = 0.47879 + 0.67992 = 1.15871 N/mm², under the 0.5 ν fcd of
        // 0.5 × 0.54 × 16.667 = 4.5 N/mm². VRd = 1.15871 × 300 × 3000 = 1042.8 kN over the li = 3 m.
        Assert.Fail(Gap);
    }

    [Fact(Skip = Gap)]
    public void Table_6_2_8_a_the_resistance_of_the_same_joint_for_each_surface_the_guide_names()
    {
        // Page 81: with the same ρ = 0.002234, fctd = 1.19698 and fyd = 434.78 N/mm², b l = 300 × 3000 mm = 900000 mm², and an
        // N/mm² of νRd being 900 kN of VRd:
        //   very smooth (c 0.025 to 0.1, μ 0.5): 0.5156 to 0.6054 N/mm², VRd 464.0 to 544.8 kN (the guide gives c as a range, so
        //     a check takes the user's c inside it);
        //   smooth (0.2, 0.6): 0.8222 N/mm², 740.0 kN;
        //   rough (0.4, 0.7): 1.1587 N/mm², 1042.8 kN;
        //   indented (0.5, 0.9): 1.4727 N/mm², 1325.4 kN.
        // The Código Estructural's A19 6.2.5(2) (page 98367) prints the same c and μ for the four surfaces.
        Assert.Fail(Gap);
    }

    [Fact(Skip = Gap)]
    public void Clause_6_2_8_eq_6_24_the_strut_cap_governs_a_heavily_stitched_indented_joint()
    {
        // Page 80: νRd ≤ 0.5 ν fcd, ν = 0.6 (1 − fck/250) (6.25): 0.5 × 0.54 × 16.667 = 4.5 N/mm² in HA-25. An indented joint
        // (c 0.5, μ 0.9) with ρ = 1.2 % has 0.5 × 1.19698 + 0.9 × 0.012 × 434.78 = 0.5985 + 4.6957 = 5.2941 N/mm², over the cap,
        // so νRd = 4.5 N/mm² and VRd = 4.5 × 300 × 3000 = 4050.0 kN, not the 4764.7 kN the sum gives. More steel across the joint
        // past the cap adds nothing.
        Assert.Fail(Gap);
    }

    [Fact(Skip = Gap)]
    public void Clause_6_2_8_eq_6_16_the_check_VEd_under_VRd_passes_a_rough_joint_and_fails_a_smooth_one()
    {
        // Page 78: VEd ≤ VRd (6.16). The 800.0 kN of the beam's li = 3 m against the 1042.8 kN of the rough joint is 0.767 and
        // passes; against the 740.0 kN of the smooth one it is 1.081 and fails, with the stirrups the same: the surface decides.
        // For the rough joint the steel needed is νEd = 800.0 × 10³/(300 × 3000) = 0.8889 N/mm², so
        // ρ ≥ (0.8889 − 0.47879)/(0.7 × 434.78) = 0.001347, which is 100.53/(300 s) with s = 248.7 mm: two Ø8 legs at 248 mm or
        // closer, against the 150 mm laid.
        Assert.Fail(Gap);
    }
}
