using Lapin.Analysis.Design;
using Lapin.Analysis.Solver;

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
/// The pure rules are JointShear's; a concrete beam takes them in ConcreteMembers once its design values name the joint's
/// surface (analysis.setDesign jointSurface, GitHub #120: the shear-at-joints check of EN 1992-1-1 6.2.5).
/// </summary>
public class Ec2SpainGuideJointShearTests
{
    static readonly ConcreteValues C25 = new(25e6);
    static readonly ConcreteValues C30 = new(30e6);

    /// <summary>The joint's width, the lever arm 0.9 d (d = 500 mm) and the length from zero moment to the maximum of the beam above.</summary>
    const double B = 0.3, Z = 0.45, Li = 3.0;
    /// <summary>Two Ø8 legs, 100.53 mm², every 150 mm across the 300 mm wide joint.</summary>
    const double Rho = 100.53e-6 / (0.3 * 0.150);

    /// <summary>The force along the joint (kN) over a length: eq. 6.24's stress at that length's average shear, over its area.</summary>
    static double Force(double averageShear, double length, double beta = 1) => JointShear.Stress(averageShear, beta, Z, B) * B * length;
    static double VRd(string surface, double rho) => JointShear.Resistance(JointShear.Coefficients(surface), rho, C25) * B * Li;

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

    [Fact]
    public void Clause_6_2_8_eq_6_17_to_6_20_the_shear_along_the_joint_from_the_shear_diagram()
    {
        // Pages 78-80: VEd = (M2 − M1)/0.9d (6.17), M2 − M1 the area of the shear diagram, (V1 + V2)/2 × l (6.18). Taken a metre at a
        // time from the support, where V runs 240, 160, 80, 0 kN (80 kN/m): 0.9d = 0.45 m and the areas (240 + 160)/2 = 200,
        // (160 + 80)/2 = 120 and (80 + 0)/2 = 40 kN·m give VEd = 444.4, 266.7 and 88.9 kN in the three metres. Over the whole
        // li = 3 m, from zero moment to the maximum, (Vi + Vd)/2 × l/0.9d (6.19) = (240 + 0)/2 × 3/0.45 = 800.0 kN, and M/0.9d (6.20)
        // = 360/0.45 = 800.0 kN: the same shear, which is also the three metres' sum, 444.4 + 266.7 + 88.9.
        Assert.Equal(444.4, Force((240 + 160) / 2.0, 1), 1);
        Assert.Equal(266.7, Force((160 + 80) / 2.0, 1), 1);
        Assert.Equal(88.9, Force((80 + 0) / 2.0, 1), 1);
        Assert.Equal(800.0, Force((240 + 0) / 2.0, Li), 1);
    }

    [Fact]
    public void Clause_6_2_8_eq_6_21_a_joint_in_the_compressed_zone_carries_the_new_concretes_share_of_the_block()
    {
        // Page 80: when the joint is in the compressed zone and does not cross the whole block, VEd = M/0.9d × e/x (6.21), e the
        // thickness of the new concrete and x the depth of the compressed block, the guide's own words. The beam above with its
        // topping 80 mm thick over a block 250 mm deep: 800.0 × 0.08/0.25 = 256.0 kN. A joint that crosses the whole block
        // takes no reduction, 800.0 kN (6.20).
        Assert.Equal(256.0, Force(120, Li, JointShear.CompressedShare(0.08, 0.25)), 1);
        Assert.Equal(800.0, Force(120, Li, JointShear.CompressedShare(0.25, 0.25)), 1);
        Assert.Equal(800.0, Force(120, Li, JointShear.CompressedShare(0.30, 0.25)), 1);
        // At a simple support the moment and so the block vanish: the newer concrete holds all of it.
        Assert.Equal(800.0, Force(120, Li, JointShear.CompressedShare(0.08, 0)), 1);
    }

    [Fact]
    public void Clause_6_2_8_eq_6_22_a_joint_in_the_tension_zone_carries_the_new_concretes_share_of_the_steel()
    {
        // Page 80: when the joint is in the tension zone and does not cross all the bars, VEd = M/0.9d × Tn/T (6.22), Tn the force
        // of the tension steel in the new concrete and T the whole force. Of five equal bars, two in the new concrete: Tn/T = 2/5
        // = 0.4 and 800.0 × 0.4 = 320.0 kN; four of five, 640.0 kN.
        Assert.Equal(320.0, Force(120, Li, 2.0 / 5), 1);
        Assert.Equal(640.0, Force(120, Li, 4.0 / 5), 1);
    }

    [Fact]
    public void Clause_6_2_8_eq_6_23_and_6_24_the_resistance_of_a_rough_joint_with_stirrups_across_it()
    {
        // Pages 80-81: VRd = νRd b l (6.23) with νRd = c fctd + μ ρ fyd (6.24) and, from Table 6.2.8.a, c = 0.4 and μ = 0.7 for a
        // rough surface (brushed, exposed aggregate). Two Ø8 legs are 100.53 mm² across every 150 mm of a 300 mm wide joint:
        // ρ = 100.53/(300 × 150) = 0.002234. fctd = 1.19698 N/mm² (HA-25), fyd = 500/1.15 = 434.78 N/mm²:
        // νRd = 0.4 × 1.19698 + 0.7 × 0.002234 × 434.78 = 0.47879 + 0.67992 = 1.15871 N/mm², under the 0.5 ν fcd of
        // 0.5 × 0.54 × 16.667 = 4.5 N/mm². VRd = 1.15871 × 300 × 3000 = 1042.8 kN over the li = 3 m.
        Assert.Equal(0.002234, Rho, 6);
        Assert.Equal(1158.71, JointShear.Resistance(JointShear.Coefficients("rough"), Rho, C25), 1);
        Assert.Equal(1042.8, VRd("rough", Rho), 1);
    }

    [Fact]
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
        Assert.Equal((0.025, 0.5), JointShear.Coefficients("verySmooth"));
        Assert.Equal(464.0, VRd("verySmooth", Rho), 1);
        Assert.Equal(544.8, JointShear.Resistance((0.1, 0.5), Rho, C25) * B * Li, 1);
        Assert.Equal(740.0, VRd("smooth", Rho), 1);
        Assert.Equal(1042.8, VRd("rough", Rho), 1);
        Assert.Equal(1325.4, VRd("indented", Rho), 1);
    }

    [Fact]
    public void Clause_6_2_8_eq_6_24_the_strut_cap_governs_a_heavily_stitched_indented_joint()
    {
        // Page 80: νRd ≤ 0.5 ν fcd, ν = 0.6 (1 − fck/250) (6.25): 0.5 × 0.54 × 16.667 = 4.5 N/mm² in HA-25. An indented joint
        // (c 0.5, μ 0.9) with ρ = 1.2 % has 0.5 × 1.19698 + 0.9 × 0.012 × 434.78 = 0.5985 + 4.6957 = 5.2941 N/mm², over the cap,
        // so νRd = 4.5 N/mm² and VRd = 4.5 × 300 × 3000 = 4050.0 kN, not the 4764.7 kN the sum gives. More steel across the joint
        // past the cap adds nothing.
        Assert.Equal(4500.0, JointShear.Cap(C25), 1);
        Assert.Equal(4500.0, JointShear.Resistance(JointShear.Coefficients("indented"), 0.012, C25), 1);
        Assert.Equal(4050.0, VRd("indented", 0.012), 1);
        Assert.Equal(4050.0, VRd("indented", 0.02), 1);
    }

    [Fact]
    public void Clause_6_2_8_eq_6_16_the_check_VEd_under_VRd_passes_a_rough_joint_and_fails_a_smooth_one()
    {
        // Page 78: VEd ≤ VRd (6.16). The 800.0 kN of the beam's li = 3 m against the 1042.8 kN of the rough joint is 0.767 and
        // passes; against the 740.0 kN of the smooth one it is 1.081 and fails, with the stirrups the same: the surface decides.
        // For the rough joint the steel needed is νEd = 800.0 × 10³/(300 × 3000) = 0.8889 N/mm², so
        // ρ ≥ (0.8889 − 0.47879)/(0.7 × 434.78) = 0.001347, which is 100.53/(300 s) with s = 248.7 mm: two Ø8 legs at 248 mm or
        // closer, against the 150 mm laid.
        Assert.Equal(0.767, Force(120, Li) / VRd("rough", Rho), 3);
        Assert.Equal(1.081, Force(120, Li) / VRd("smooth", Rho), 3);
        var needed = JointShear.RequiredRatio(Force(120, Li) / (B * Li), JointShear.Coefficients("rough"), C25);
        Assert.Equal(0.001347, needed, 6);
        Assert.Equal(248.7, 100.53 / (B * needed) / 1000, 1);
    }

    [Fact]
    public void A19_6_2_5_eq_6_25_the_normal_stress_and_the_bars_angle_the_guide_leaves_out()
    {
        // The Código Estructural's A19 6.2.5(1) (BOE page 98366): vRdi = c fctd + μ σn + ρ fyd (μ sin α + cos α), σn positive in
        // compression and under 0.6 fcd, and c fctd = 0 when σn is a tension. Rough joint, the stirrups above (ρ fyd = 971.3 kN/m²,
        // c fctd = 478.8 kN/m²):
        //   σn = 1 N/mm² of compression: 478.8 + 700.0 + 679.9 = 1858.7 kN/m²;
        //   σn = 0.5 N/mm² of tension: 0 − 350.0 + 679.9 = 329.9 kN/m²;
        //   bars at 45°: 478.8 + 971.3 × (0.7 × 0.70711 + 0.70711) = 1646.4 kN/m².
        var rough = JointShear.Coefficients("rough");
        Assert.Equal(1858.7, JointShear.Resistance(rough, Rho, C25, sigmaN: 1000), 1);
        Assert.Equal(329.9, JointShear.Resistance(rough, Rho, C25, sigmaN: -500), 1);
        Assert.Equal(1646.4, JointShear.Resistance(rough, Rho, C25, alpha: 45), 1);
    }

    /// <summary>The beam above, 6 m under 80 kN/m on two supports: V = 80 (3 − x) kN and M = 40 x (6 − x) kN·m at 21 stations.</summary>
    static readonly ForceSet Beam6 = new("uls/1", "ULS", Enumerable.Range(0, 21).Select(i => 6.0 * i / 20)
        .Select(x => new Section(x, 0, 80 * (3 - x), 0, 0, 0, 40 * x * (6 - x))).ToList(), 6);

    /// <summary>300 × 546 mm in C25/30, so that d = 500 mm: 30 mm cover, Ø8 stirrups, Ø16 bars.</summary>
    static ConcreteMember Member(BeamJoint? joint) => new(0.3, 0.546, 6, false, C25, 6, 6) { Joint = joint };

    static double Value(Check c, string name) => c.Values.Single(v => v.Name == name).Value;

    [Fact]
    public void A_beam_with_a_rough_joint_is_checked_and_its_links_raised_to_what_the_joint_needs()
    {
        // vEdi = 240/(0.45 × 0.3) = 1777.8 kN/m² at the support. c fctd = 478.8, so ρ = (1777.8 − 478.8)/(0.7 × 434783) =
        // 0.004268 and Asw/s = ρ × 300 mm = 12.80 cm²/m, against the 240/(0.45 × 434.8 × 2.5) = 4.91 cm²/m the shear alone asks.
        var (plain, shearOnly) = ConcreteMembers.Check(Member(null), [Beam6]);
        Assert.DoesNotContain(plain, c => c.Key == "concrete.joint");
        Assert.Equal(4.91, shearOnly.Stirrups * 1e4, 2);

        var (checks, need) = ConcreteMembers.Check(Member(new("rough", 0.3, 25e6)), [Beam6]);
        var joint = checks.Single(c => c.Key == "concrete.joint");
        Assert.Equal("SR EN 1992-1-1 6.2.5", joint.Clause);
        Assert.Equal(1777.8, Value(joint, "vEdi"), 1);
        Assert.Equal(12.80, Value(joint, "Asw/s"), 2);
        Assert.Equal(4500.0, Value(joint, "vRd,max"), 1);
        Assert.Equal(1777.8 / 4500, joint.Utilisation, 4);
        Assert.Equal(12.80, need.Stirrups * 1e4, 2);
        Assert.Equal(shearOnly.Bottom, need.Bottom);
    }

    [Fact]
    public void A_joint_stress_over_the_cap_fails_and_asks_for_no_links_that_could_not_help()
    {
        // A joint only 50 mm wide: vEdi = 240/(0.45 × 0.05) = 10667 kN/m², 2.37 times 0.5 ν fcd = 4500 (eq. 6.25's cap).
        var (checks, need) = ConcreteMembers.Check(Member(new("indented", 0.05, 25e6)), [Beam6]);
        var joint = checks.Single(c => c.Key == "concrete.joint");
        Assert.Equal(10666.7 / 4500, joint.Utilisation, 3);
        Assert.True(joint.Done);
        Assert.Equal(4.91, need.Stirrups * 1e4, 2);
    }

    [Fact]
    public void A_weaker_newer_concrete_gives_the_joint_its_tensile_strength_and_cap()
    {
        // 6.2.5(1)'s fctd and ν fcd at the weaker of the two concretes: a C50/60 beam with a C25/30 topping takes C25/30's.
        var member = Member(new("rough", 0.3, 25e6)) with { C = new ConcreteValues(50e6) };
        var joint = ConcreteMembers.Check(member, [Beam6]).Checks.Single(c => c.Key == "concrete.joint");
        Assert.Equal(1197.0, Value(joint, "fctd"), 1);
        Assert.Equal(4500.0, Value(joint, "vRd,max"), 1);
    }

    [Fact]
    public void A19_6_2_5_5_a_seismic_combination_halves_c()
    {
        // 6.2.5(5): c is halved under dynamic loads. The rough joint's c fctd is then 239.4 kN/m², and the support's 1777.8 asks
        // ρ = (1777.8 − 239.4)/(0.7 × 434783) = 0.005055, Asw/s = 15.16 cm²/m.
        var (checks, need) = ConcreteMembers.Check(Member(new("rough", 0.3, 25e6)), [Beam6 with { Seismic = true }]);
        Assert.Equal(0.2, Value(checks.Single(c => c.Key == "concrete.joint"), "c"), 9);
        Assert.Equal(15.16, need.Stirrups * 1e4, 2);
    }

    [Fact]
    public void The_types_stirrups_must_also_carry_the_joint()
    {
        // Ø8 two legs every 150 mm (6.70 cm²/m) carries the 4.91 cm²/m of shear but not the 12.80 of a rough joint: 1.91.
        var ties = new StirrupZone[] { new(0, 6, 100.53e-6 / 0.150) };
        double Provided(BeamJoint? joint) => ConcreteMembers.Check(Member(joint) with { ProvidedStirrups = ties }, [Beam6])
            .Checks.Single(c => c.Key == "concrete.stirrupsProvided").Utilisation;
        Assert.Equal(4.906 / 6.702, Provided(null), 2);
        Assert.Equal(12.80 / 6.702, Provided(new("rough", 0.3, 25e6)), 2);
    }
}
