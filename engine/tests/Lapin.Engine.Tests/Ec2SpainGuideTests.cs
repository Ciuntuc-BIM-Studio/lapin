using Lapin.Analysis.Design;
using Lapin.Analysis.Solver;
using Lapin.Platform.Analysis;

namespace Lapin.Engine.Tests;

/// <summary>
/// The concrete checks against Spain's guide to its Código Estructural, <i>Guía de aplicación del Código Estructural a la
/// edificación — Hormigón Armado</i> (Arroyo Portero and Calle García, Ministerio de Vivienda y Agenda Urbana, March 2025,
/// revised October 2025): its clauses and coefficients, with the numbers worked out by hand in each test from the guide's own
/// formulas at the printed pages it names. The guide works no element end to end, so these are not a book's answers but its
/// rules. The concrete takes Spain's NDP profile, <c>es</c>, whose values each test pins to the page that prints them; where the
/// Código Estructural has a rule no NDP of the profile can hold (C = 1.7 − rm of 5.7.5, As,min = 0.002 bh of 9.1,
/// vRd,cs ≤ 1.5 vRd,c of 6.3.6) the test says so and records what Lapin computes today. The footings' tests (§9.6 "Zapatas" and
/// §9.6.1 "Anclaje de barras", printed pages 148-150) take the JRC's footing B-2 for their numbers, which the guide lacks.
/// </summary>
public class Ec2SpainGuideTests
{
    // Taken by name, as a project names it: a missing profile reads the recommended one and fails on its values.
    static readonly ConcreteNdp Es = ConcreteNdp.Of("es");
    static readonly ConcreteValues C25 = new(25e6) { Ndp = Es };
    static readonly ConcreteValues C30 = new(30e6) { Ndp = Es };
    static readonly ConcreteValues C25Recommended = new(25e6);

    /// <summary>A member's forces at 21 stations from functions of x (kN, kN·m).</summary>
    static ForceSet Set(double l, Func<double, double> mz, Func<double, double>? n = null) =>
        new("uls/test", "test", Enumerable.Range(0, 21).Select(i => l * i / 20)
            .Select(x => new Section(x, n?.Invoke(x) ?? 0, 0, 0, 0, 0, mz(x))).ToList(), l);

    static Check Get(List<Check> cs, string key) => cs.Single(c => c.Key == key);
    static double V(Check c, string name) => c.Values.Single(v => v.Name == name).Value;

    /// <summary>The JRC's footing B-2 (Ec2WorkedExamplesJrcTests): 2.00 × 2.00 × 0.80 m under a 500 mm column, which §9.6's tests below use as the guide gives no numbers of its own.</summary>
    static readonly AnalyticalFooting FootingB2 = new("pad", 2.0, 2.0, 0.8, 0.5, 0.5);
    static readonly FootingLoad Comb10 = new("uls/10", "Combination 10", 5780.18, 0, 0);

    [Fact]
    public void Clause_6_2_5_shear_resistance_of_a_beam_without_shear_reinforcement()
    {
        // §6.2.5, printed page 74: VRd,c = CRd,c k ∛(100 ρl fck) bw d ≥ 0.035 k^1.5 √fck bw d, with CRd,c = 0.18/γc = 0.12 at
        // γc = 1.5, k = 1 + √(200/d) ≤ 2, ρl = Asl/(bw d) ≤ 0.02 (6.8-6.12). A 300 mm wide HA-25 beam, d = 500 mm, 1257 mm² of
        // tension steel: k = 1 + √(200/500) = 1.6325, ρl = 1257/(300 × 500) = 0.00838, so 0.12 × 1.6325 × ∛(100 × 0.00838 × 25)
        // = 0.540 MPa against 0.035 × 1.6325^1.5 × 5 = 0.365 MPa: VRd,c = 0.540 × 300 × 500 = 81.0 kN. The formula is the same
        // one the recommended profile has, coefficient for coefficient.
        var (vrdc, k, vmin) = ConcreteDesign.VRdc(0.3, 0.5, 1257e-6, C25);
        Assert.Equal(1.632456, k, 6);
        Assert.Equal(0.365006, vmin, 6);
        Assert.Equal(81.00, vrdc, 2);
        // eq. 6.12's 0.02: past it more steel changes nothing (0.02 × 300 × 500 = 3000 mm²).
        Assert.Equal(ConcreteDesign.VRdc(0.3, 0.5, 0.01, C25).VRdc, ConcreteDesign.VRdc(0.3, 0.5, 3000e-6, C25).VRdc, 9);
        Assert.True(ConcreteDesign.VRdc(0.3, 0.5, 0.01, C25).VRdc > ConcreteDesign.VRdc(0.3, 0.5, 2950e-6, C25).VRdc);
    }

    [Fact]
    public void Clause_6_2_3_the_strut_and_the_stirrups_at_a_spanish_cot_theta()
    {
        // §6.2.3 and §6.2.6, printed pages 73 and 76-77: the strut at θ = 45° is VRd,max = 0.45 ν fcd bw d (6.3, ν = 0.6(1 −
        // fck/250)), and the guide allows cot θ only from 0.5 to 2 (26.5° to 63°, §6.2.2 page 71), the stirrups being
        // Asw/s = VEd/(0.9 d fywd cot θ) (6.15). HA-25, 300 mm × 500 mm, VEd = 200 kN: VRd,max(45°) = 0.45 × 0.54 × 16.667 ×
        // 300 × 500 = 607.5 kN; at cot θ = 2 the strut is 0.36 ν fcd bw d = 486.0 kN and the links 200 × 10³/(0.9 × 500 ×
        // 434.8 × 2) = 5.11 cm²/m. The profile holds the range from 1 to 2: a strut steeper than 45° (cot θ from 0.5 to 1) carries
        // less than the 45° one and asks more links, as the guide says (§6.2.2, page 72: "no tiene sentido considerarlas"), so
        // the steepest strut the design can use is the 45° one, which is also where VRd,max is read.
        Assert.Equal(607.5, ConcreteDesign.VRdMax(0.3, 0.5, Es.CotThetaMin, C25), 1);
        Assert.Equal(607.5, ConcreteDesign.VRdMax(0.3, 0.5, 1.0, C25), 1);
        Assert.Equal(486.0, ConcreteDesign.VRdMax(0.3, 0.5, 2.0, C25), 1);
        // The strut at the mirror angle of cot θ = 2 carries the same, so cot θ = 0.5 offers nothing cot θ = 2 does not.
        Assert.Equal(486.0, ConcreteDesign.VRdMax(0.3, 0.5, 0.5, C25), 1);
        var st = ConcreteDesign.Stirrups(200, 0.3, 0.5, C25);
        Assert.NotNull(st);
        Assert.Equal(2.0, st!.Value.CotTheta, 9);
        Assert.Equal(5.1111, st.Value.AswS * 1e4, 4);
        // The guide's own, at its flattest allowed strut: 200 × 10³/(0.9 × 500 × 434.78 × 2) = 0.511 mm²/mm.
        Assert.Equal(5.1111, 200e3 / (0.9 * 500 * 434.78 * 2) * 10, 4);
        // The least stirrups (9.2.2's 0.08 √fck/fyk, the same in both) and the strut's own capacity bound the design.
        Assert.Equal(0.08 * Math.Sqrt(25) / 500 * 0.3 * 1e4, st.Value.AswSMin * 1e4, 6);
        Assert.Equal(2.4, st.Value.AswSMin * 1e4, 6);
        Assert.Equal(486.0, st.Value.VRdMax, 1);
        // The recommended profile's range, 1 to 2.5, holds the strut at 26.5° and asks 4.09 cm²/m, a fifth less than the guide's.
        var recommended = ConcreteDesign.Stirrups(200, 0.3, 0.5, C25Recommended);
        Assert.Equal(2.5, recommended!.Value.CotTheta, 9);
        Assert.Equal(4.0889, recommended.Value.AswS * 1e4, 4);
    }

    [Fact]
    public void Clause_6_2_3_a_shear_between_the_flattest_strut_and_the_45_degree_one_takes_the_steepest_strut_that_carries_it()
    {
        // §6.2.3, printed page 73: the strut's capacity falls from 607.5 kN at 45° to 486.0 kN at cot θ = 2 (the HA-25 beam of the
        // test above), so a VEd of 500 kN needs a strut steeper than cot θ = 2: VRd,max = bw z ν fcd/(cot θ + tan θ) = 500 kN at
        // r = 0.3 × 0.45 × 0.54 × 16 666.7/500 = 2.43 = cot θ + tan θ, cot θ = (2.43 + √(2.43² − 4))/2 = 1.9051, and the links
        // are VEd/(0.9 d fywd cot θ) = 500/(0.45 × 434 783 × 1.9051) = 13.41 cm²/m. Past 607.5 kN no strut carries it.
        var st = ConcreteDesign.Stirrups(500, 0.3, 0.5, C25);
        Assert.NotNull(st);
        Assert.Equal(1.9051, st!.Value.CotTheta, 4);
        Assert.Equal(13.4144, st.Value.AswS * 1e4, 3);
        Assert.Equal(500.0, st.Value.VRdMax, 6);
        Assert.NotNull(ConcreteDesign.Stirrups(607, 0.3, 0.5, C25));
        Assert.Null(ConcreteDesign.Stirrups(608, 0.3, 0.5, C25));
        // Why the profile's least cot θ is 1 and not the guide's 0.5: the design reads VRd,max at the least cot θ, which at 0.5
        // is the 486.0 kN of cot θ = 2, and would refuse this 500 kN although the guide's 45° strut carries 607.5 kN.
        Assert.Null(ConcreteDesign.Stirrups(500, 0.3, 0.5, C25 with { Ndp = Es with { CotThetaMin = 0.5 } }));
    }

    [Fact]
    public void Clause_6_3_4_and_6_3_5_the_punching_stresses_of_a_flat_slab()
    {
        // §6.3.4 and §6.3.5, printed pages 93-94: u0 = 2(c1 + c2) = 1600 mm at a 400 mm square column; u1 = u0 + 2π × 2d =
        // 4113 mm at d = 200 mm; vEd = β VEd/(ui d) (6.42, 6.45) with β = 1.15 for a central column (6.28). VEd = 500 kN, fck 30:
        // vEd = 1.15 × 500 × 10³/(1600 × 200) = 1796.9 kN/m² at u0 and 699.1 at u1. The strut VRd,max = 0.4 ν fcd = 0.4 × 0.528 ×
        // 20 = 4224 kN/m² (6.40); the resistance 0.12 × 2 × ∛(100 × 0.00447 × 30) = 570 kN/m² over vmin = 0.035 × 2^1.5 × √30 =
        // 542 kN/m² (6.43-6.47), with ρl = √(0.005 × 0.004) = 0.00447 the geometric mean (6.47). The recommended profile has
        // these same 0.4, 0.18 and 0.035: the Spanish strut's coefficient is the EN recommended one, not the UK annex's 0.5.
        var r = ConcreteDesign.Punching(0.4, 0.4, 0.2, 500, 1.15, 0.005 * 0.2, 0.004 * 0.2, C30);
        Assert.Equal(1.6, r.U0, 9);
        Assert.Equal(4.113274, r.U1, 5);
        Assert.Equal(1796.9, r.VEd0, 1);
        Assert.Equal(698.96, r.VEd1, 2);
        Assert.Equal(4224.0, r.VRdMax, 1);
        Assert.Equal(2.0, r.K, 6);
        Assert.Equal(0.004472, r.RhoL, 6);
        Assert.Equal(542.218, r.Vmin, 3);
        Assert.Equal(570.28, r.VRdc, 2);
        // The slab of 6.3.5's first branch: vEd at u1 stays over vRd,c, so it takes punching reinforcement.
        Assert.True(r.VEd1 > r.VRdc);
    }

    [Fact]
    public void Clause_6_3_3_beta_from_the_transferred_moment()
    {
        // §6.3.3, printed pages 88-90: the general β = 1 + k MEd u1/(VEd W1) (6.29) with k from Table 6.3.3.a and W1 =
        // c1²/2 + c1 c2 + 4 c2 d + 16 d² + 2π d c1 (6.32); the circular column's β = 1 + 0.6π e/(D + 4d) (6.35). A 400 × 300
        // column with d = 200 mm, u1 = 2(0.4 + 0.3) + 4π × 0.2 = 3913 mm: W1 = 0.08 + 0.12 + 0.24 + 0.64 + 0.503 = 1.583 m²;
        // c1/c2 = 1.333 gives k = 0.633; MEd = 60 kN·m on VEd = 500 kN: β = 1 + 0.633 × 0.12 × 3913/1583 = 1.188. A 400 mm
        // round column: e = 60/500 = 0.12 m, β = 1 + 0.6π × 0.12/(0.4 + 0.8) = 1.188. β never falls under 1, and the guide's
        // simplified 1.15/1.40/1.50 (6.28) is the caller's to give, as the checks take β as an argument.
        Assert.Equal(1.582655, ConcreteDesign.W1Rectangle(0.4, 0.3, 0.2), 6);
        Assert.Equal(0.633333, ConcreteDesign.MomentK(0.4, 0.3), 6);
        var beta = ConcreteDesign.BetaGeneral(ConcreteDesign.MomentK(0.4, 0.3), 60, 500, 3.913274, 1.582655);
        Assert.Equal(1.187918, beta, 5);
        Assert.Equal(1.188496, ConcreteDesign.BetaCircle(60, 500, 0.4, 0.2), 6);
        Assert.Equal(1.0, ConcreteDesign.BetaGeneral(0.633, 0, 500, 3.913274, 1.582655), 9);
        Assert.Equal(1.0, ConcreteDesign.BetaCircle(0, 500, 0.4, 0.2), 9);
    }

    [Fact]
    public void Clause_6_3_6_and_6_3_7_the_punching_links_and_the_cap_the_guide_puts_on_them()
    {
        // §6.3.6 and §6.3.7, printed pages 96-97: VRd,cs = 0.75 VRd,c + 1.5 (Asw/sr) fywd,ef (6.52) with fywd,ef = 250 + 0.25 d ≤
        // fyd (6.54), and the cap VRd,cs ≤ 1.5 VRd,c (6.53): past it more links do nothing, the joint must be changed. uout is the
        // perimeter where β VEd = VRd,c (6.55-6.56), the steel reaching 1.5 d inside it (or 2 d from the column). The 400 mm
        // column of the test above at VEd = 800 kN: vEd at u1 = 1118.3 kN/m², over 1.5 vRd,c = 855.0, so the guide says the
        // joint cannot be reinforced; Lapin's design has no such ceiling and hands back links whose resistance it reads as
        // 1118 kN/m², exactly what was asked. The ceiling is a rule of the check, not a number of the NDP record, so the es profile
        // does not carry it and the guide's refusal is not reproduced.
        var links = ConcreteDesign.PunchingReinforcement(0.4, 0.4, 0.2, 800, 1.15, 0.005 * 0.2, 0.004 * 0.2, C30);
        Assert.NotNull(links);
        var p = links!;
        Assert.Equal(8.066179, p.Uout, 6);
        Assert.Equal(0.1, p.First, 9);
        Assert.Equal(0.729124, p.Last, 6);
        Assert.Equal(0.125825, p.Sr, 6);
        Assert.Equal(6, p.Perimeters);
        Assert.Equal(300.0, p.FywdEf, 6);
        Assert.Equal(794.29, p.Asw * 1e6, 2);
        Assert.Equal(22.05, p.AswMin * 1e6, 2);
        Assert.Equal(1118.33, p.VRdcs, 2);
        // 6.53's 1.5 vRd,c = 855.4 kN/m², under the 1118.3 Lapin reports.
        Assert.Equal(855.42, 1.5 * 570.28, 2);
        Assert.True(p.VRdcs > 1.5 * 570.28);
    }

    [Fact]
    public void Clause_5_7_5_the_limiting_slenderness_of_a_300_mm_column()
    {
        // §5.7.5, printed pages 65-66: λlim = 20 A B C/√n (5.14) with A = 1/(1 + 0.2 φef) ≥ 0.7 (5.15), B = √(1 + 2ω) ≥ 1.1
        // (5.16) and C = 1.7 − rm ≥ 0.7 (5.17), rm = M01/M02 with the moments' signs (5.19). A 300 mm column of C30/37,
        // NEd = 1000 kN, l0 = 3.0 m, end moments ±30 kN·m (double curvature, rm = −1): n = 1000/(300² × 20/1000) = 0.556,
        // λ = 3000/(300/√12) = 34.6, and C = 2.7: λlim = 20 × 0.7 × 1.1 × 2.7/√0.556 = 55.8, so the guide needs no second
        // order. Lapin holds C at 0.7 (the value the guide itself takes when rm is unknown, its A's default), so its
        // λlim = 14.5 and the column is slender: it adds M2 by nominal curvature (5.7.6, pages 67-68) where the guide's own
        // C would not. That C is a profile's or the check's to compute, and Lapin's does not.
        // M2 is at the minimum steel, which counts fyc,d ≤ 400 MPa (eq. 9.14): 0.1 × 1000/400 = 2.5 cm², so ω = As fyd/(Ac fcd) =
        // 0.060, Kr = (1 + ω − n)/(1 + ω − 0.4) = 0.764, and M2 = N Kr (εyd/(0.45 d)) l0²/10 with d = 254 mm = 13.09 kN·m.
        var member = new ConcreteMember(0.3, 0.3, 3.0, true, C30, 3.0, 3.0);
        var (checks, _) = ConcreteMembers.Check(member, [Set(3.0, x => -30 + 20 * x, _ => -1000)]);
        var column = Get(checks, "concrete.column");
        Assert.Equal(1000, V(column, "NEd"), 6);
        Assert.Equal(0.555556, 1000 / (0.09 * 20e3), 6);
        Assert.Equal(34.641, V(column, "λ (strong)"), 3);
        Assert.Equal(14.4629, V(column, "λlim"), 4);
        Assert.Equal(55.79, 20 * 0.7 * 1.1 * 2.7 / Math.Sqrt(0.555556), 2);
        Assert.Equal(13.09, V(column, "M2 (strong)"), 2);
        Assert.True(V(column, "M2 (strong)") > 0);
        Assert.Contains("Slender", column.Note);
    }

    [Fact]
    public void Clause_9_1_the_minimum_steel_of_a_300_by_500_beam()
    {
        // §9.1, printed page 133: As,min = W fctm,fl/(z fyd) ≈ bh fctm,fl/(5 fyd) (9.1) with fctm,fl = (1.6 − h/1000) fctm
        // (§7.1.2, page 116: fctm = 0.30 fck^(2/3)), and the rule it draws from it: for rectangles under 600 mm deep with
        // fck ≤ 30, 0.002 bh. A 300 × 500 HA-25 beam: fctm = 0.30 × 25^(2/3) = 2.565 MPa, fctm,fl = 1.1 × 2.565 = 2.821,
        // 0.3 × 0.5 × 2.821/(5 × 434.8) = 195 mm², and the rule's 0.002 × 300 × 500 = 300 mm². Lapin takes EN 1992-1-1's
        // 9.2.1.1 instead (the guide's [CodE] reference is 9.2.1.1's own rule, in 9.1N's coefficients): 0.26 fctm/fyk bt d ≥
        // 0.0013 bt d = 0.26 × 2.565/500 × 300 × 454 = 182 mm², 39 % under the guide's rule of thumb.
        Assert.Equal(2.56496, C25.Fctm, 5);
        Assert.Equal(194.68, 0.3 * 0.5 * 1.1 * C25.Fctm * 1e3 / (5 * C25.Fyd) * 1e6, 2);
        Assert.Equal(300.0, 0.002 * 300 * 500, 1);
        var d = 0.5 - C25.Edge;
        Assert.Equal(0.454, d, 9);
        Assert.Equal(181.66, ConcreteDesign.MinAs(0.3, d, C25) * 1e6, 2);
    }

    // §7.1 "Control de la fisuración" and §7.2 "Control de flechas", printed pages 103-119: crack control (7.3) and the
    // calculated deflection (7.4.3).
    static ForceSet Moments(double l, double mz, string key = "uls/test") =>
        new(key, key == "slsq" ? "SLS quasi-permanent" : "test", Enumerable.Range(0, 21).Select(i => new Section(l * i / 20, 0, 0, 0, 0, 0, mz)).ToList(), l);


    [Fact]
    public void Clause_7_1_1_table_7_1_1_a_limits_by_exposure_class_in_the_es_profile()
    {
        // Table 7.1.1.a (page 104) [CodE, Tabla 27.2]: X0 and XC1 0.4 mm; XC2, XC3 and XC4 0.3 mm. These are also the
        // recommended EN values; the es profile states them itself rather than relying on that.
        Assert.Equal(0.4, Es.WmaxOf("X0"), 12);
        Assert.Equal(0.4, Es.WmaxOf("XC1"), 12);
        Assert.Equal(0.3, Es.WmaxOf("XC2"), 12);
        Assert.Equal(0.3, Es.WmaxOf("XC3"), 12);
        Assert.Equal(0.3, Es.WmaxOf("XC4"), 12);
        // The guide's national values for the aggressive classes: XS1, XS2, XD1, XD2, XD3 and XA1 0.2 mm; XS3 and XA2
        // 0.1 mm. The recommended EN profile has 0.3 mm for all of them, which is why they are data of the es profile.
        Assert.Equal(0.3, ConcreteNdp.RecommendedProfile.WmaxOf("XS1"), 12);
        Assert.Equal(0.2, Es.WmaxOf("XS1"), 12);
        Assert.Equal(0.2, Es.WmaxOf("XS2"), 12);
        Assert.Equal(0.1, Es.WmaxOf("XS3"), 12);
        Assert.Equal(0.2, Es.WmaxOf("XD1"), 12);
        Assert.Equal(0.2, Es.WmaxOf("XD2"), 12);
        Assert.Equal(0.2, Es.WmaxOf("XD3"), 12);
        Assert.Equal(0.2, Es.WmaxOf("XA1"), 12);
        Assert.Equal(0.1, Es.WmaxOf("XA2"), 12);
        // XA3 is the one class the guide's table does not print (its rows end at XA2). The profile takes 0.1 mm, the
        // strictest the table gives, since a class more aggressive than XA2 cannot be looser than it.
        Assert.Equal(0.1, Es.WmaxOf("XA3"), 12);
        // A project that names no exposure class reads XC2's 0.3 mm.
        Assert.Equal(0.3, Es.WmaxOf(null), 12);
    }

    [Fact]
    public void Clause_7_1_4_crack_width_of_a_rectangular_section_and_the_guides_equations()
    {
        // A 300 × 500 mm C25/30 beam, d = 454 mm (30 mm cover + 8 mm link + 16/2 mm bar), As = 1000 mm², c = 38 mm to the
        // bar surface, φ = 16 mm, under Mqp = 100 kN·m; the project's exposure class XC2 gives wmax = 0.3 mm (Table 7.1.1.a).
        // Mcr = fctm b h²/6 = 2.565·0.3·0.5²/6 = 32.06 kN·m (eq. 7.10), so the section is cracked.
        var c = C25;
        var r = ConcreteDesign.CrackWidth(0.3, 0.5, 0.454, 0.046, 1000e-6, 0, 100, 0.038, 0.016, "XC2", c)!;
        Assert.True(r.Cracked);
        Assert.Equal(32.062049, r.Mcr, 5);
        Assert.Equal(0.0003, r.Wmax, 12);
        // Eq. 7.5 (page 107): xf = n ρ d (√(1 + 2/(n ρ)) − 1), n = Es/Ecm = 6.35409, ρ = As/(b d) = 0.0073423; xf = 119.106 mm.
        var n = 200e6 / c.Ecm;
        var rhoFull = 1000e-6 / (0.3 * 0.454);
        var xf = n * rhoFull * 0.454 * (Math.Sqrt(1 + 2 / (n * rhoFull)) - 1);
        Assert.Equal(0.119106, r.X, 6);
        Assert.Equal(xf, r.X, 9);
        // Eq. 7.14 (page 110): hc,ef = min(2.5(h − d), (h − x)/3) = min(2.5·0.046 = 0.115, (0.5 − 0.119106)/3 = 0.126965)
        // = 0.115 m; ρp,eff = As/(b hc,ef) = 1000/(300·115) = 2.8986 %.
        Assert.Equal(0.115, r.HcEff, 9);
        Assert.Equal(1000e-6 / (0.3 * 0.115), r.RhoEff, 9);
        // Eq. 7.13 (page 110): sr,max = 3.4c + 0.17 φ b hc,ef/As = 3.4·38 + 0.17·16·300·115/1000 = 129.2 + 93.84 = 223.04 mm
        // (the simplified eq. 7.12 with hc,ef = h/4 gives 225.2 mm; Lapin uses the precise eq. 7.13).
        var sr = 3.4 * 0.038 + 0.17 * 0.016 * (0.3 * 0.115) / 1000e-6;
        Assert.Equal(0.22304, sr, 6);
        Assert.Equal(sr, r.SrMax, 9);
        // Eq. 7.11 (page 110, [CodE A19 7.3.4]): εsm − εcm = [σs − kt fctm/ρp,eff (1 + αe ρp,eff)]/Es ≥ 0.6 σs/Es. The steel
        // stress of the cracked section is 241.372 MPa; with kt = 0.4, fctm = 2.56496 MPa and αe = 6.35409:
        // (241.372 − 0.4·2.565/0.028986·(1 + 6.35409·0.028986))/200000 = 0.99728e-3, above the 0.72412e-3 floor.
        var sigma = (r.SigmaS / 1000);
        var eps = (sigma * 1000 - 0.4 * (c.Fctm * 1000 / r.RhoEff) * (1 + n * r.RhoEff)) / 200e6;
        Assert.Equal(241.372, sigma, 3);
        Assert.Equal(0.99728e-3, eps, 8);
        Assert.Equal(eps, r.EpsDiff, 9);
        Assert.Equal(0.72412e-3, 0.6 * sigma * 1000 / 200e6, 8);
        // Eq. 7.8 (page 108): wk = sr,max (εsm − εcm) = 223.04·0.99728e-3 = 0.22243 mm ≤ wmax 0.3 mm; utilisation 0.741446.
        Assert.Equal(0.22243, r.Wk * 1000, 5);
        Assert.Equal(0.22243388 / 0.3, r.Utilisation, 6);
        Assert.Equal(r.Wk * 1000 / 0.3, r.Utilisation, 12);
        // Under Mcr (30 kN·m < 32.06 kN·m) the section is uncracked: wk 0, no utilisation.
        var uncracked = ConcreteDesign.CrackWidth(0.3, 0.5, 0.454, 0.046, 1000e-6, 0, 30, 0.038, 0.016, "XC2", c)!;
        Assert.False(uncracked.Cracked);
        Assert.Equal(0, uncracked.Wk, 12);
        Assert.Equal(0, uncracked.Utilisation, 12);
    }

    [Fact]
    public void Clause_7_1_4_the_members_crack_check_reads_the_quasi_permanent_combination_and_exposure()
    {
        // Same section as above in a 6 m beam: ULS M = 150 kN·m gives K = 150/(0.3·0.454²·25 000) = 0.097033,
        // z = 0.454·(0.5 + √(0.25 − 0.097033/1.33333)) = 0.41813 m and As,required = 150/(434 783·0.41813) = 825.11 mm²
        // (above As,min = 0.26·2.56496/500·0.3·0.454 = 181.66 mm², which is also the top bars the bending check keeps).
        // The quasi-permanent Mqp = 100 kN·m gives, with 825.11 mm² tension at d = 454 mm and 181.66 mm² top at d2 = 46 mm,
        // x = 108.1065 mm, σs = 290.197 MPa, wk = 0.29246 mm and 0.97487 utilisation under XC2's 0.3 mm.
        var beam = new ConcreteMember(0.3, 0.5, 6.0, false, C25, 6.0, 6.0);
        var uls = Moments(6.0, 150);
        var (checks, need) = ConcreteMembers.Check(beam, [uls], [Moments(6.0, 100, "slsq")], "XC2");
        Assert.Equal(825.11, need.Bottom * 1e6, 2);
        Assert.Equal(181.66, need.Top * 1e6, 2);
        var crack = Get(checks, "concrete.crack");
        Assert.Equal("slsq", crack.Combination);
        Assert.Equal(100, V(crack, "Mqp"), 6);
        Assert.Equal(0.3, V(crack, "wmax"), 12);
        Assert.Equal(0.29246, V(crack, "wk"), 5);
        Assert.Equal(0.97487, crack.Utilisation, 5);
        Assert.Equal(290.197, V(crack, "σs"), 3);
        Assert.Equal(108.1065, V(crack, "x"), 4);
        Assert.Equal(115, V(crack, "hc,ef"), 3);
        Assert.Equal(2.3916, V(crack, "ρp,eff"), 3);
        Assert.Equal(242.930, V(crack, "sr,max"), 3);
        Assert.Equal(1.2039, V(crack, "εsm−εcm"), 4);
        // The same beam under XC1 reads 0.4 mm (Table 7.1.1.a), and under XS1 the es profile's 0.2 mm: wk stays 0.29246 mm,
        // the utilisation becomes 0.73116 and 1.46231, failing at 0.2 mm. The recommended EN profile reads 0.3 mm for
        // XS1, so the same beam passes there at 0.97487.
        var (xc1, _) = ConcreteMembers.Check(beam, [uls], [Moments(6.0, 100, "slsq")], "XC1");
        Assert.Equal(0.4, V(Get(xc1, "concrete.crack"), "wmax"), 12);
        Assert.Equal(0.73116, Get(xc1, "concrete.crack").Utilisation, 5);
        var (xs1, _) = ConcreteMembers.Check(beam, [uls], [Moments(6.0, 100, "slsq")], "XS1");
        Assert.Equal(0.2, V(Get(xs1, "concrete.crack"), "wmax"), 12);
        Assert.Equal(1.46231, Get(xs1, "concrete.crack").Utilisation, 5);
        Assert.True(Get(xs1, "concrete.crack").Utilisation > 1);
        var (xs1Recommended, _) = ConcreteMembers.Check(beam with { C = C25Recommended }, [uls], [Moments(6.0, 100, "slsq")], "XS1");
        Assert.Equal(0.3, V(Get(xs1Recommended, "concrete.crack"), "wmax"), 12);
        Assert.Equal(0.97487, Get(xs1Recommended, "concrete.crack").Utilisation, 5);
        // Without a quasi-permanent combination there is no crack check to report.
        var (noSlqs, _) = ConcreteMembers.Check(beam, [uls], [], "XC2");
        Assert.DoesNotContain(noSlqs, c => c.Key == "concrete.crack");
    }

    [Fact]
    public void Clause_7_1_4_wide_bar_spacing_uses_equation_7_14_not_7_11()
    {
        // EN 1992-1-1 7.3.4(3) / guide eq. 7.15 (p. 110): when the implied bar spacing exceeds 5(c + φ/2),
        // sr,max = 1.3(h − x). A 250 mm C25 slab strip (b = 1 m), 20 mm cover, 8 mm links, 20 mm bars,
        // As = 1560.11 mm²/m and Mqp = 91 kN·m/m imply s = 1.0·π·0.02²/(4·1560.11e-6) = 201.37 mm > 5(28 + 10) = 190 mm.
        var c = new ConcreteValues(25e6, Cover: 0.02, Bar: 0.02, Stirrup: 0.008);
        var r = ConcreteDesign.CrackWidth(1.0, 0.25, 0.212, 0.038, 1560.11e-6, 0, 91, 0.028, 0.02, "XC2", c)!;
        Assert.True(r.Cracked);
        Assert.Equal(201.37, r.Spacing * 1000, 2);
        Assert.True(r.WideSpacing);
        // The cracked transformed section gives x = 55.672 mm, so sr,max = 1.3(250 − 55.672) = 252.626 mm;
        // eq. 7.11 would give 236.368 mm. εsm − εcm = 1.26207e-3 gives wk = 0.31883 mm, above XC2's 0.3 mm;
        // eq. 7.11's 0.29831 mm would wrongly pass.
        Assert.Equal(252.626, r.SrMax * 1000, 3);
        Assert.Equal(0.31883, r.Wk * 1000, 5);
        Assert.Equal(0.31883 / 0.3, r.Utilisation, 4);
        Assert.True(r.Utilisation > 1);
    }

    [Fact]
    public void Clause_7_2_3_curvature_of_the_cracked_section_and_the_interpolation_factor()
    {
        // Guía §7.2.3, printed pages 116-118 (PDF pages 134-136), and EN 1992-1-1 7.4.3(3)(5): a 300 × 500 mm C25/30 beam,
        // d = 454 mm, d2 = 46 mm, As = 1000 mm², no compression steel, under M = 100 kN·m, with β = 0.5 (sustained loads) and
        // φ = 2 (the profile's indicative default). Ec,eff = Ecm/(1 + φ) = 31.4758/3 = 10.4919 GPa (eq. 7.20) and
        // αe = Es/Ec,eff = 19.0623; Mcr = fctm b h²/6 = 32.062 kN·m (eq. 7.10), so the section is cracked.
        // Transformed sections: uncracked y = 271.925 mm, Iu = 3.79589e-3 m⁴; cracked x = 184.919 mm, Ic = 2.01253e-3 m⁴.
        // ζ = 1 − β (Mcr/M)² = 1 − 0.5·(32.062/100)² = 0.948601 (eq. 7.19); κI = M/(Ec,eff Iu) = 0.00251091 1/m,
        // κII = M/(Ec,eff Ic) = 0.00473590 1/m and κ = ζ κII + (1 − ζ) κI = 0.00462154 1/m (eq. 7.18).
        var c = C25;
        var r = ConcreteDesign.Curvature(0.3, 0.5, 0.454, 0.046, 1000e-6, 0, 100, c)!;
        Assert.True(r.Cracked);
        Assert.Equal(10491935.4, r.EcEff, 1);
        Assert.Equal(10491935.4, ConcreteDesign.EffectiveModulus(c, 2), 1);
        Assert.Equal(32.062049, r.Mcr, 5);
        Assert.Equal(0.003795893, r.InertiaUncracked, 9);
        Assert.Equal(0.184919, r.X, 6);
        Assert.Equal(0.002012526, r.InertiaCracked, 9);
        Assert.Equal(0.948601, r.Zeta, 5);
        Assert.Equal(0.00251091, r.CurvatureUncracked, 7);
        Assert.Equal(0.00473590, r.CurvatureCracked, 7);
        Assert.Equal(0.00462154, r.Curvature, 7);

        // On a simply supported 6 m span under a constant moment, eq. 7.17's deflection is κ L²/8: fI = 11.299 mm and
        // fII = 21.312 mm, so f = ζ fII + (1 − ζ) fI = 20.797 mm. The integrator produces the same value.
        var (f, at) = ConcreteDesign.DeflectionFromCurvature(_ => r.Curvature, 6.0);
        Assert.Equal(0.011299075, r.CurvatureUncracked * 36 / 8, 8);
        Assert.Equal(0.021311566, r.CurvatureCracked * 36 / 8, 8);
        Assert.Equal(0.020796936, f, 8);
        Assert.Equal(3.0, at, 2);

        // Below Mcr = 32.062 kN·m the section is uncracked: ζ = 0 and M = 20 kN·m gives κ = 20/(10.4919e6·3.79589e-3)
        // = 0.000502181 1/m, f = κ L²/8 = 2.25982 mm at mid-span. The same moment with φ = 0 gives Ec,eff = Ecm =
        // 31.4758 GPa, κ = 0.000190234 1/m and f = 0.85605 mm: Deff = the guide's §7.2.4 deferred creep, read through
        // Ec,eff (EN 1992-1-1 7.4.3(5) eq. 7.20 rather than a separate multiplication of the instantaneous deflection).
        var uncracked = ConcreteDesign.Curvature(0.3, 0.5, 0.454, 0.046, 1000e-6, 0, 20, c)!;
        Assert.False(uncracked.Cracked);
        Assert.Equal(0, uncracked.Zeta, 12);
        Assert.Equal(0.000502181, uncracked.Curvature, 7);
        var (fu, _) = ConcreteDesign.DeflectionFromCurvature(_ => uncracked.Curvature, 6.0);
        Assert.Equal(0.002259815, fu, 8);
        var phi0 = c with { Ndp = Es with { Creep = 0 } };
        var fast = ConcreteDesign.Curvature(0.3, 0.5, 0.454, 0.046, 1000e-6, 0, 20, phi0)!;
        Assert.Equal(c.Ecm, fast.EcEff, 1);
        Assert.Equal(0.000190234, fast.Curvature, 7);
        var (fi, _) = ConcreteDesign.DeflectionFromCurvature(_ => fast.Curvature, 6.0);
        Assert.Equal(0.85605, fi * 1000, 3);
        Assert.True(fu > 2.5 * fi && fu < 3 * fi);
    }

    [Fact]
    public void Clause_7_2_1_the_members_deflection_check_reads_slsq_and_the_guides_creep_and_limits()
    {
        // Same 300 × 500 mm, 6 m beam as the crack member test: ULS M = 150 kN·m needs 825.11 mm² bottom and 181.66 mm²
        // top; the SLS quasi-permanent Mqp = 100 kN·m, with φ = 2 and β = 0.5, gives ζ = 0.948601, x = 166.039 mm,
        // Ec,eff = 10.4919 GPa, κ = 0.005124498 1/m and f = κ L²/8 = 23.0602 mm on the 6 m span. L/250 (Guía §7.2.1,
        // p. 111, and EN 1992-1-1 7.4.1(4)) is 24 mm, so the utilisation is 0.96084.
        var c = C25;
        var beam = new ConcreteMember(0.3, 0.5, 6.0, false, c, 6.0, 6.0);
        var uls = Moments(6.0, 150);
        var slsq = Moments(6.0, 100, "slsq");
        var (checks, need) = ConcreteMembers.Check(beam, [uls], [slsq], "XC2");
        Assert.Equal(825.11, need.Bottom * 1e6, 2);
        Assert.Equal(181.66, need.Top * 1e6, 2);
        var defl = Get(checks, "concrete.deflectionCalc");
        Assert.Equal("slsq", defl.Combination);
        Assert.Equal("SLS quasi-permanent", defl.CombinationName);
        Assert.Equal(23.0602, V(defl, "w"), 4);
        Assert.Equal(24.0, V(defl, "limit"), 3);
        Assert.Equal(0.96084, defl.Utilisation, 5);
        Assert.Equal(6.0, V(defl, "L"), 9);
        Assert.Equal(2.0, V(defl, "φ"), 6);
        Assert.Equal(0.5, V(defl, "β"), 6);
        Assert.Equal(10.4919, V(defl, "Ec,eff"), 4);
        Assert.Equal(32.06205, V(defl, "Mcr"), 5);
        Assert.Equal(166.0386, V(defl, "x"), 4);
        Assert.Equal(8.2511, V(defl, "As"), 4);
        Assert.Equal(100, V(defl, "Mqp"), 6);
        Assert.True(defl.Done);

        // §7.2.4 with φ = 0 (short-term): Ec,eff = Ecm = 31.4758 GPa, κ = 0.004028082 1/m and f = 18.1264 mm; the profile's
        // creep coefficient is what turns the instantaneous deflection into the deferred total.
        var fast = Es with { Creep = 0 };
        var (fastChecks, _) = ConcreteMembers.Check(beam with { C = c with { Ndp = fast } }, [uls], [slsq], "XC2");
        Assert.Equal(18.1264, V(Get(fastChecks, "concrete.deflectionCalc"), "w"), 4);
        Assert.Equal(31.4758, V(Get(fastChecks, "concrete.deflectionCalc"), "Ec,eff"), 4);

        // §7.2.1's limit is an NDP choice: a profile with L/500 halves the limit to 12 mm and doubles the utilisation.
        var half = Es with { DeflectionLimit = 500 };
        var (halfChecks, _) = ConcreteMembers.Check(beam with { C = c with { Ndp = half } }, [uls], [slsq], "XC2");
        Assert.Equal(12.0, V(Get(halfChecks, "concrete.deflectionCalc"), "limit"), 3);
        Assert.Equal(1.92169, Get(halfChecks, "concrete.deflectionCalc").Utilisation, 5);

        // A cantilever of 2.0 m with the same section and constant Mqp = 100 kN·m: κ L²/2 = 10.2490 mm from the fixed end,
        // against L/250 taken on twice the cantilever's length (2·2.0/250 = 16 mm), utilisation 0.64056.
        var cant = new ConcreteMember(0.3, 0.5, 2.0, false, c, 2.0, 2.0, 0.4, "cantilever");
        var (cantChecks, _) = ConcreteMembers.Check(cant, [uls], [slsq], "XC2");
        var cd = Get(cantChecks, "concrete.deflectionCalc");
        Assert.Equal(10.2490, V(cd, "w"), 4);
        Assert.Equal(16.0, V(cd, "limit"), 3);
        Assert.Equal(0.64056, cd.Utilisation, 5);

        // Without a quasi-permanent combination neither crack nor calculated deflection is reported.
        var (noSlqs, _) = ConcreteMembers.Check(beam, [uls], [], "XC2");
        Assert.DoesNotContain(noSlqs, x => x.Key == "concrete.deflectionCalc");
        Assert.Contains(noSlqs, x => x.Key == "concrete.deflection" && x.Clause.Contains("7.4.2"));
        // A quasi-permanent combination with no moment has nothing to integrate (a zero-deflection row, as crack width);
        // axial tension above solver noise is outside the bending-only section and leaves the row not verified.
        var (noMoment, _) = ConcreteMembers.Check(beam, [uls], [Moments(6.0, 0, "slsq")], "XC2");
        var nm = Get(noMoment, "concrete.deflectionCalc");
        Assert.True(nm.Done);
        Assert.Equal(0, nm.Utilisation, 12);
        Assert.Contains("No station had a quasi-permanent moment", nm.Note);
        var tension = new ForceSet("slsq/tension", "SLS quasi-permanent", Enumerable.Range(0, 21).Select(i =>
        {
            var x = 6.0 * i / 20;
            return new Section(x, 10, 0, 0, 0, 0, 100);
        }).ToList(), 6.0);
        var (tensed, _) = ConcreteMembers.Check(beam, [uls], [tension], "XC2");
        var td = Get(tensed, "concrete.deflectionCalc");
        Assert.False(td.Done);
        Assert.Equal(10, V(td, "N tension"), 6);
        Assert.Contains("Axial tension", td.Note);
    }

    [Fact]
    public void The_es_profile_names_the_codigo_estructural_and_is_not_the_recommended_one()
    {
        // The guide cites its clauses as "[CodE, A19 7.3.4]": the Código Estructural's Anejo 19, its adaptation of EN 1992-1-1.
        Assert.Equal("es", Es.Name);
        Assert.Equal("CodE A19", Es.Norm);
        Assert.Equal("Código Estructural, Anejo 19 (Spain)", Es.Label);
        Assert.NotSame(ConcreteNdp.RecommendedProfile, Es);
        Assert.Same(Es, ConcreteNdp.Profiles["es"]);
    }

    [Fact]
    public void Clause_2_4_2_4_and_3_1_6_the_partial_factors_and_the_long_term_coefficient_of_the_es_profile()
    {
        // Printed page 14 (persistent and transient situations): γc = 1.5 for the concrete and γs = 1.15 for the reinforcing
        // steel; page 29 (§3.1.6): αcc = 1.0 for conventional buildings. The 0.85 (eq. 3.2) is the designer's choice where the permanent
        // load is over 80 % of the total, which is the project's own αcc to give, not the profile's default.
        Assert.Equal(1.5, Es.GammaC, 12);
        Assert.Equal(1.15, Es.GammaS, 12);
        Assert.Equal(1.0, Es.AlphaCc, 12);
        // HA-25: fcd = 1.0 × 25/1.5 = 16.667 MPa and B 500 S: fyd = 500/1.15 = 434.78 MPa, as the strut test above reads them.
        Assert.Equal(16666.667, C25.Fcd, 3);
        Assert.Equal(434782.609, C25.Fyd, 3);
    }

    [Fact]
    public void Clause_5_5_the_ductility_limit_of_the_es_profile()
    {
        // §5.5.1, printed pages 57-58: Mr/Me ≥ 0.44 + 1.56 ωnet (5.3) and x/d = 1.25 ωnet (5.5). Without redistribution Mr/Me = 1,
        // so ωnet = 0.56/1.56 = 0.35897 and x/d = 1.25 × 0.35897 = 0.44872, which the profile holds as EN 1992-1-1 5.5(4)'s 0.45.
        var xuOverD = 1.25 * (1 - 0.44) / 1.56;
        Assert.Equal(0.44872, xuOverD, 5);
        Assert.Equal(0.45, Es.XuMax, 12);
        Assert.True(Math.Abs(Es.XuMax - xuOverD) < 0.002);
        // K' = (αcc/γc) λ (xu/d)(1 − λ (xu/d)/2) with η = 1 and λ = 0.8: 1/1.5 × 0.8 × 0.45 × 0.82 = 0.1968.
        Assert.Equal(0.1968, C25.KPrime, 9);
    }

    [Fact]
    public void Clause_6_2_the_shear_values_of_the_es_profile()
    {
        // §6.2.2, printed pages 71-74: CRd,c = 0.18/γc = 0.12 (6.8), vmin = 0.035 k^1.5 √fck (6.10); §6.2.3, pages 71-73:
        // cot θ from 0.5 to 2 (the profile reads it as 1 to 2, see the strut test above) and ν = 0.6(1 − fck/250) (6.4).
        Assert.Equal(0.18, Es.Crdc, 12);
        Assert.Equal(0.12, Es.Crdc / Es.GammaC, 12);
        Assert.Equal(0.035, Es.Vmin, 12);
        Assert.Equal(1.0, Es.CotThetaMin, 12);
        Assert.Equal(2.0, Es.CotThetaMax, 12);
        Assert.Equal(0.6, Es.Nu1Factor, 12);
        Assert.Equal(250, Es.Nu1Fck, 12);
        Assert.Equal(0.54, ConcreteDesign.Nu1(C25), 12);
        // The range is the one value of §6.2 that differs from EN 1992-1-1's recommended 1 ≤ cot θ ≤ 2.5.
        Assert.Equal(2.5, ConcreteNdp.RecommendedProfile.CotThetaMax, 12);
    }

    [Fact]
    public void Clause_6_3_and_9_2_the_punching_and_link_values_of_the_es_profile()
    {
        // §6.3.4, printed page 93: vRd,max = 0.4 ν fcd at u0 (6.40); §6.3.7, page 97: the outermost perimeter of links lies
        // 1.5 d inside uout; §9.2.2, page 138: ρw,min = 0.08 √fck/fyk (9.6), 0.0008 at HA-25 with B 500.
        Assert.Equal(0.4, Es.VRdMaxFactor, 12);
        Assert.Equal(1.5, Es.PunchK, 12);
        Assert.Equal(0.08, Es.RhoWMin, 12);
        Assert.Equal(0.0008, Es.RhoWMin * Math.Sqrt(25) / 500, 12);
    }

    [Fact]
    public void Clause_7_3_4_and_7_4_the_crack_and_deflection_values_of_the_es_profile()
    {
        // §7.1.4, printed page 110 (eq. 7.13 [CodE, A19 7.3.4]): sr,max = k3 c + k1 k2 k4 φ/ρp,eff with k3 = 3.4 and k1 k2 k4 = 0.17
        // (high-bond bars, bending: 0.8 × 0.5 × 0.425), and kt = 0.4 for long-term loads (eq. 7.11).
        Assert.Equal(3.4, Es.K3, 12);
        Assert.Equal(0.17, Es.K1 * Es.K2 * Es.K4, 12);
        Assert.Equal(0.8, Es.K1, 12);
        Assert.Equal(0.5, Es.K2, 12);
        Assert.Equal(0.425, Es.K4, 12);
        Assert.Equal(0.4, Es.Kt, 12);
        // §7.2.1, page 112: the quasi-permanent total sag stays under L/250; §7.2.3, page 116: β = 0.5 for sustained loads.
        Assert.Equal(250, Es.DeflectionLimit, 12);
        Assert.Equal(0.5, Es.BetaLong, 12);
        // Table 7.2.2.a, page 114, slabs at ρ = 0.5 %: simply supported 20, end span 26, interior span 30, cantilever 8 and the
        // interior bay of a slab on columns 24, which are K = 1.0, 1.3, 1.5, 0.4 and 1.2 times the basic ratio 20.
        Assert.Equal(20.0 / 20, Es.KSimple, 12);
        Assert.Equal(26.0 / 20, Es.KEnd, 12);
        Assert.Equal(30.0 / 20, Es.KInterior, 12);
        Assert.Equal(8.0 / 20, Es.KCantilever, 12);
        Assert.Equal(24.0 / 20, Es.KFlat, 12);
    }

    [Fact]
    public void The_es_profile_differs_from_the_recommended_one_in_the_values_the_guide_changes_and_in_no_other()
    {
        // Every NDP the guide prints is the EN 1992-1-1 recommended value except cot θ's upper bound (2, not 2.5, §6.2.2 page 71)
        // and Table 7.1.1.a's wmax of the aggressive classes (0.2 mm for XS1, XS2, XD1-XD3 and XA1; 0.1 mm for XS3 and XA2;
        // XA3, which the table does not print, 0.1 mm), the least bar of a footing (12 mm, not 8, §9.6 page 148) and the span/depth factors of §7.2.2
        // (the root of 310/σs and Table 7.2.2.a, whose values Ec2SpainGuideDeflectionOmittedTests owns). The values the guide is silent on (the creep coefficient, the tie force,
        // the flange shear coefficients, the axial stress's k1, αct) stay the recommended ones, so nothing is invented for Spain.
        // The cover's values are the recommended ones too (§1.3 pages 6-7), except that Table 4.4N is not the guide's own: it reads
        // cmin,dur from Tables 4.1.3.a and b by cement and fck, which Lapin does not hold (Ec2SpainGuideExposureCoverTests).
        var expected = ConcreteNdp.RecommendedProfile with
        {
            Name = "es", Label = "Código Estructural, Anejo 19 (Spain)", Norm = "CodE A19",
            CotThetaMax = 2.0,
            WmaxXd1 = 0.2, WmaxXd2 = 0.2, WmaxXd3 = 0.2, WmaxXs1 = 0.2, WmaxXs2 = 0.2, WmaxXs3 = 0.1,
            WmaxXa1 = 0.2, WmaxXa2 = 0.1, WmaxXa3 = 0.1,
            // The column's fyc,d cap (eq. 9.14, page 144), the wall's horizontal share of Ac (eq. 9.20, page 147), its reduction in the
            // upper part of a tall wall (eq. 9.21, page 147) and Tables 7.1.3.a and 7.1.3.b (page 108).
            ColumnFycdMax = 400, WallHorizontalRatioB400 = 0.004, WallHorizontalRatioB500 = 0.0032, WallHorizontalThicknessMax = 0.5,
            WallHorizontalRatioReduced = 0.002,
            CrackControlTables = CrackControlTables.Spain,
            FootingBarMin = 12, CoverStructuralClasses = 0,
            SteelStressExponent = 0.5, SpanDepthTable = SpanDepthTable.Spain,
            // The fire rows read CTE DB SI's tables, as the guide's §4.2 copies them.
            FireTablesCte = true,
            // The flat slab's strip shares of Table 5.5.2.a (page 60).
            FlatSlabShares = new FlatSlabStripShares(0.75, 0.25, 1.00, 0.20, 0.60, 0.40),
        };
        Assert.Equal(expected, Es);
    }

    [Fact]
    public void Clause_9_8_2_1_the_least_bar_diameter_is_8_mm_recommended_and_12_mm_in_the_guide()
    {
        // Page 148: "En cimientos, el diámetro mínimo de barra que puede emplearse es φ = 12 mm". EN 1992-1-1 9.8.2.1(1) recommends 8 mm, and the
        // recommended profile keeps it, so a project that names no profile reads what the clause says.
        Assert.Equal(8, ConcreteNdp.RecommendedProfile.FootingBarMin);
        Assert.Equal(12, Es.FootingBarMin);
        // Ø16 under both: 8/16 and 12/16; Ø10 passes the recommended 8 mm (0.8) and fails the guide's 12 mm (1.2).
        Assert.Equal(0.5, Get(FootingDesign.Check(FootingB2, [Comb10], C25Recommended).Checks, "footing.bars").Utilisation, 12);
        Assert.Equal(0.75, Get(FootingDesign.Check(FootingB2, [Comb10], C25).Checks, "footing.bars").Utilisation, 12);
        var ten = C25Recommended with { Bar = 0.010 };
        Assert.Equal(0.8, Get(FootingDesign.Check(FootingB2, [Comb10], ten).Checks, "footing.bars").Utilisation, 12);
        var failing = Get(FootingDesign.Check(FootingB2, [Comb10], ten with { Ndp = Es }).Checks, "footing.bars");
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
        var r = FootingDesign.Check(FootingB2 with { ColumnLength = 0, ColumnWidth = 0 }, [Comb10], C25);
        Assert.Equal(2140.77, V(Get(r.Checks, "footing.tension"), "Fs,max"), 2);
        Assert.Contains("the guide's simplified ze", Get(r.Checks, "footing.tension").Note);
    }

    [Fact]
    public void Clause_9_6_1_eq_9_23_bars_kept_to_the_end_are_anchored_when_the_net_length_is_within_a_quarter_of_the_span()
    {
        // Page 149: with the bars sized for the greatest force and kept the whole length, the anchorage holds if lb,net ≤ B/4 (9.23). The JRC
        // footing: lb,rqd = 4 · 434.78/2.693 = 645.8 mm, α2 = 1 − 0.15 · (40 − 16)/16 = 0.775, As,req/As,prov = 3351.2/3418.1, so
        // lb,net = 0.775 · 645.8 · 0.9804 = 490.7 mm against B/4 = 500 mm: 0.981.
        var ok = Get(FootingDesign.Check(FootingB2, [Comb10], C25).Checks, "footing.anchorageFull");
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
        var r = FootingDesign.Check(FootingB2, [new FootingLoad("uls/l", "Light", 200, 0, 0)], C25);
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
        var up = FootingDesign.Check(FootingB2, [new FootingLoad("uls/up", "Uplift", -50, 0, 0)], C25);
        var tension = Get(up.Checks, "footing.tension");
        Assert.False(tension.Done);
        Assert.Contains("No ultimate combination presses the footing on the soil", tension.Note);
        // With one that does, the other is ignored and the pressing one governs.
        var mixed = FootingDesign.Check(FootingB2, [new FootingLoad("uls/up", "Uplift", -50, 0, 0), Comb10], C25);
        Assert.Equal("uls/10", Get(mixed.Checks, "footing.tension").Combination);
        Assert.True(Get(mixed.Checks, "footing.tension").Done);
    }
}
