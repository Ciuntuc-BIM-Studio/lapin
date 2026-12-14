using Lapin.Analysis.Design;
using Lapin.Analysis.Solver;

namespace Lapin.Engine.Tests;

/// <summary>
/// The concrete checks against Spain's guide to its Código Estructural, <i>Guía de aplicación del Código Estructural a la
/// edificación — Hormigón Armado</i> (Arroyo Portero and Calle García, Ministerio de Vivienda y Agenda Urbana, March 2025,
/// revised October 2025): its clauses and coefficients, with the numbers worked out by hand in each test from the guide's own
/// formulas at the printed pages it names. The guide works no element end to end, so these are not a book's answers but its
/// rules; where the Código Estructural differs from the recommended EN 1992-1-1 profile the checks take, the test says so and
/// records what Lapin computes today. Spain's own NDP profile (cot θ ≤ 2, C = 1.7 − rm, As,min = 0.002 bh, vRd,cs ≤ 1.5 vRd,c)
/// does not exist in the code yet, so nothing here names one: that is the profile's own piece of work.
/// </summary>
public class Ec2SpainGuideTests
{
    static readonly ConcreteValues C25 = new(25e6);
    static readonly ConcreteValues C30 = new(30e6);

    /// <summary>A member's forces at 21 stations from functions of x (kN, kN·m).</summary>
    static ForceSet Set(double l, Func<double, double> mz, Func<double, double>? n = null) =>
        new("uls/test", "test", Enumerable.Range(0, 21).Select(i => l * i / 20)
            .Select(x => new Section(x, n?.Invoke(x) ?? 0, 0, 0, 0, 0, mz(x))).ToList(), l);

    static Check Get(List<Check> cs, string key) => cs.Single(c => c.Key == key);
    static double V(Check c, string name) => c.Values.Single(v => v.Name == name).Value;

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
        // 434.8 × 2) = 5.11 cm²/m. Lapin's range is the recommended profile's 1 to 2.5, so it holds the strut at 26.5° (cot
        // 2.5) and asks 4.09 cm²/m, a fifth less than the guide's steepest strut gives; a Spanish profile would set the range.
        Assert.Equal(607.5, ConcreteDesign.VRdMax(0.3, 0.5, 1.0, C25), 1);
        Assert.Equal(486.0, ConcreteDesign.VRdMax(0.3, 0.5, 2.0, C25), 1);
        var st = ConcreteDesign.Stirrups(200, 0.3, 0.5, C25);
        Assert.NotNull(st);
        Assert.Equal(2.5, st!.Value.CotTheta, 9);
        Assert.Equal(4.0889, st.Value.AswS * 1e4, 4);
        // The guide's own, at its flattest allowed strut: 200 × 10³/(0.9 × 500 × 434.78 × 2) = 0.511 mm²/mm.
        Assert.Equal(5.1111, 200e3 / (0.9 * 500 * 434.78 * 2) * 10, 4);
        // The least stirrups (9.2.2's 0.08 √fck/fyk, the same in both) and the strut's own capacity bound the design.
        Assert.Equal(0.08 * Math.Sqrt(25) / 500 * 0.3 * 1e4, st.Value.AswSMin * 1e4, 6);
        Assert.Equal(2.4, st.Value.AswSMin * 1e4, 6);
        Assert.Equal(418.966, st.Value.VRdMax, 3);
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
        // 1118 kN/m², exactly what was asked. That ceiling is a value a Spanish profile would carry: nothing here has it.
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
        // 6.53's 1.5 vRd,c = 855.0 kN/m², under the 1118.2 Lapin reports: the ceiling is the missing Spanish value.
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
        var member = new ConcreteMember(0.3, 0.3, 3.0, true, C30, 3.0, 3.0);
        var (checks, _) = ConcreteMembers.Check(member, [Set(3.0, x => -30 + 20 * x, _ => -1000)]);
        var column = Get(checks, "concrete.column");
        Assert.Equal(1000, V(column, "NEd"), 6);
        Assert.Equal(0.555556, 1000 / (0.09 * 20e3), 6);
        Assert.Equal(34.641, V(column, "λ (strong)"), 3);
        Assert.Equal(14.4629, V(column, "λlim"), 4);
        Assert.Equal(55.79, 20 * 0.7 * 1.1 * 2.7 / Math.Sqrt(0.555556), 2);
        Assert.Equal(13.06, V(column, "M2 (strong)"), 2);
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
}
