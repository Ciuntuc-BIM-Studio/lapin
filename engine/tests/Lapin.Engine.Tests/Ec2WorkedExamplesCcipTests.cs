using Lapin.Analysis.Design;
using Lapin.Analysis.Solver;

namespace Lapin.Engine.Tests;

/// <summary>
/// The concrete checks against the CCIP's worked examples, <i>Worked Examples to Eurocode 2</i> (Goodchild et al., CCIP-041,
/// The Concrete Centre, December 2009), written to BS EN 1992-1-1:2004 and its UK National Annex:2005. The book counts printed
/// pages, ten fewer than the PDF's: each test names the example's section and printed pages. Its flexure takes the UK annex's
/// αcc = 0.85 (its z/d tables, Appendix A1), so the test that bends a section builds its values with that; its shear and
/// punching take αcc = 1.0 (§3.4.10 spells out fcd = 1.0 × 1.0 × 30/1.5 = 20), which the recommended profile has.
/// </summary>
public class Ec2WorkedExamplesCcipTests
{
    // C30/37 as the book's examples use it. The recommended NDP profile: γc 1.5, γs 1.15, αcc 1.0.
    static readonly ConcreteValues C30 = new(30e6);
    // The same concrete under the UK annex's αcc = 0.85, which the book's flexure tables are drawn with.
    static readonly ConcreteValues C30Uk = C30 with { AlphaCc = 0.85 };
    static readonly ConcreteValues C35Uk = new(35e6) { AlphaCc = 0.85 };

    /// <summary>A member's forces at 21 stations from functions of x (kN, kN·m).</summary>
    static ForceSet Set(double l, Func<double, double> mz, Func<double, double> vy, Func<double, double>? n = null) =>
        new("uls/test", "test", Enumerable.Range(0, 21).Select(i => l * i / 20)
            .Select(x => new Section(x, n?.Invoke(x) ?? 0, vy(x), 0, 0, 0, mz(x))).ToList(), l);

    static Check Get(List<Check> cs, string key) => cs.Single(c => c.Key == key);
    static double V(Check c, string name) => c.Values.Single(v => v.Name == name).Value;

    [Fact]
    public void Clause_6_1_flexure_of_the_CCIP_simply_supported_slab()
    {
        // §3.1.5, printed page 37: the 175 mm slab, fck 30, fyk 500, MEd = 12.3 × 4.8²/8 = 35.4 kN·m/m, d = 175 − 25 − 12/2 = 144 mm,
        // cnom 25 mm. K = 35.4/(1.0 × 0.144² × 30 000) = 0.0569. The book reads z/d = 0.95 from Table C5 (z = 137 mm) and
        // As = 35.4/(137 × 434.8) = 594 mm²/m; the stress block itself, with the UK αcc 0.85, gives z/d = 0.9470 and 597 mm²/m,
        // 0.5 % more, which is the table's rounding of z/d, not a different clause.
        var c = C30Uk with { Cover = 0.025, Bar = 0.012, Stirrup = 0 };
        var d = 0.175 - c.Edge;
        var (area, as2, k, z) = ConcreteDesign.Bending(35.4, 1.0, d, c.Edge, c);
        Assert.Equal(0.144, d, 9);
        Assert.Equal(0.056906, k, 6);
        Assert.Equal(0.136365, z, 6);
        Assert.Equal(0.94698, z / d, 5);
        Assert.Equal(597.08, area * 1e6, 2);
        Assert.Equal(0, as2);
        // §3.1.9, printed page 39: As,min = 0.26 (fctm/fyk) bt d ≥ 0.0013 bt d, fctm = 0.30 × 30^(2/3) = 2.90 MPa,
        // so max(0.26 × 2.90/500, 0.0013) × 1000 × 144 = 217 mm²/m, the book's 216.
        Assert.Equal(216.89, ConcreteDesign.MinAs(1.0, d, c) * 1e6, 2);
    }

    /// <summary>The 175 mm slab's quasi-permanent forces under gk = 5.9 and qk = 3.3 kN/m² with ψ2 = 0.3 (§3.1.2-3.1.3): 6.89 kN/m² over its 4.8 m span.</summary>
    static ForceSet SlabQuasiPermanent() => new("slsq/test", "test", Enumerable.Range(0, 21).Select(i => 4.8 * i / 20)
        .Select(x => new Section(x, 0, 0, 0, 0, 0, 6.89 * x * (4.8 - x) / 2)).ToList(), 4.8);

    static (List<Check> Checks, Required Need) CheckSlab(ConcreteMember member, params ForceSet[] quasi)
    {
        var q = 8 * 35.4 / (4.8 * 4.8);
        return ConcreteMembers.Check(member, [Set(4.8, x => q * x * (4.8 - x) / 2, x => q * (2.4 - x))], quasi.Length == 0 ? null : quasi.ToList());
    }

    static ConcreteMember Slab31() =>
        new(1.0, 0.175, 4.8, false, C30Uk with { Cover = 0.025, Bar = 0.012, Stirrup = 0 }, 4.8, 4.8);

    [Fact]
    public void Clause_7_4_2_the_CCIP_slab_passes_with_the_310_over_sigma_s_factor_as_the_book_finds()
    {
        // §3.1.6, printed pages 37-38: ρ = 594/(1000 × 144) = 0.41 %, fck 30, a simply supported span (K = 1.0). The book's
        // basic Table 7.4N ratio is 20 — under the 33.3 the slab has — and its detailed allowable is N × K × F1 × F2 × F3 =
        // 25.6 × 1.0 × 1.0 × 1.0 × 1.40 = 35.8, so the slab passes with H12 @ 175 (645 mm²/m). Eq. 7.16a alone is 11 + 1.5√30
        // (ρ0/ρ) + 3.2√30 (ρ0/ρ − 1)^1.5 = 25.0 at Lapin's ρ = 0.4146 %, and 33.3/25.0 = 1.33 fails: what the book adds is
        // F3 = 310/σs, σs = σsu (As,req/As,prov)/δ with σsu = fyd Mqp/MEd (the book reads 242 MPa from its Figure C3, gk/qk = 1.79).
        // Lapin's σsu is worked from the moments themselves: Mqp = 6.89 × 4.8²/8 = 19.84 kN·m/m over MEd = 35.4, so
        // σsu = 434.78 × 19.84/35.4 = 243.7 MPa, and σs = 243.7 × 597.08/645 = 225.6 (the book's 222), δ = 1 (no redistribution).
        // F3 = 310/225.6 = 1.374 (the book's 1.40), the allowable l/d 25.04 × 1.374 = 34.41 against 33.33: utilisation 0.969.
        Assert.Equal(25.20, ConcreteDesign.SpanDepth(0.004125, 0, 30, 1.0), 2);
        Assert.Equal(35.8, 25.6 * 1.0 * 1.0 * 1.0 * 1.40, 1);
        var member = Slab31() with { ProvidedBottom = 645e-6 };
        var (checks, need) = CheckSlab(member, SlabQuasiPermanent());
        var deflection = Get(checks, "concrete.deflection");
        Assert.Equal(597.08, need.Bottom * 1e6, 2);
        Assert.Equal(4.8 / 0.144, V(deflection, "L/d"), 4);
        Assert.Equal(225.6056, V(deflection, "σs"), 3);
        Assert.Equal(1.0, V(deflection, "F1"), 9);
        Assert.Equal(1.0, V(deflection, "F2"), 9);
        Assert.Equal(1.37408, V(deflection, "F3"), 5);
        Assert.Equal(34.4072, V(deflection, "limit"), 3);
        Assert.Equal(0.9688, deflection.Utilisation, 4);
        Assert.True(deflection.Utilisation < 1);
        // The book's own figures give the same verdict: 4800/144 = 33.3 under its allowable 35.8.
        Assert.True(4800.0 / 144 < 35.8);
    }

    [Fact]
    public void Clause_7_4_2_the_CCIP_slab_without_the_quasi_permanent_moments_reads_eq_7_17_from_the_bars()
    {
        // §3.1.6, printed page 37: the book first tries the basic ratio with "As,prov/As,req = 645/599 = 1.08" (Exp. (7.17)): 310/σs =
        // 500/(fyk As,req/As,prov), the conservative estimate for σs = 310 (As,req/As,prov) a member without quasi-permanent forces has.
        // With H12 @ 175 against Lapin's 597.08 mm²/m: σs = 310 × 597.08/645 = 286.97 MPa, F3 = 1.0803, limit 25.04 × 1.0803 =
        // 27.05 and utilisation 33.33/27.05 = 1.2323: it fails, as the book's "max. span = 20 × 1.08 × 144 = 3110 mm" does on its basic 20.
        var (checks, _) = CheckSlab(Slab31() with { ProvidedBottom = 645e-6 });
        var deflection = Get(checks, "concrete.deflection");
        Assert.Equal(286.9663, V(deflection, "σs"), 3);
        Assert.Equal(1.08027, V(deflection, "F3"), 5);
        Assert.Equal(27.0500, V(deflection, "limit"), 3);
        Assert.Equal(1.2323, deflection.Utilisation, 4);
        // 20 × 1.08 × 144 = 3110 mm in the book, against 4800.
        Assert.Equal(3110, 20 * 1.08 * 144, 0);
    }

    [Fact]
    public void Clause_7_4_2_the_CCIP_slab_with_no_bars_given_and_no_quasi_permanent_moments_takes_no_steel_factor()
    {
        // With neither the provided steel nor the quasi-permanent forces, As,req/As,prov = 1 and (7.17)'s 500/fyk is 1 for B500, so the
        // limit is eq. 7.16a alone: 25.04, the slab's 33.3 over it at 1.3312 (what the row read before F3 was applied).
        var (checks, _) = CheckSlab(Slab31());
        var deflection = Get(checks, "concrete.deflection");
        Assert.Equal(310.0, V(deflection, "σs"), 9);
        Assert.Equal(1.0, V(deflection, "F3"), 9);
        Assert.Equal(25.04, V(deflection, "limit"), 2);
        Assert.Equal(1.3312, deflection.Utilisation, 4);
    }

    [Fact]
    public void Clause_6_2_2_the_CCIP_continuous_slab_shear_resistance_is_its_minimum()
    {
        // §3.2.8, printed pages 43-44: the same 175 mm slab, d = 144 mm, k = 2.0 as d < 200 mm, ρl = 50 % of 754/(1000 × 144)
        // = 0.26 %, fck 30. CRd,c k (100 ρl fck)^(1/3) = 0.12 × 2 × 7.8^(1/3) = 0.47 MPa, and vmin = 0.035 × 2^1.5 × √30 = 0.54
        // MPa governs: VRd,c = 0.54 × 1000 × 144 = 77.6 kN/m, over the 41.3 the slab has at the first interior support, so no
        // shear reinforcement. Lapin reads 0.5422 MPa and 78.1 kN/m, its vmin's coefficients being unrounded.
        var (vrdc, k, vmin) = ConcreteDesign.VRdc(1.0, 0.144, 0.0026 * 1.0 * 0.144, C30);
        Assert.Equal(2.0, k, 9);
        Assert.Equal(0.542218, vmin, 6);
        Assert.Equal(78.08, vrdc, 2);
        // Both say no shear reinforcement: the interior support's 41.3 kN/m is under the resistance either way.
        Assert.True(41.3 < vrdc);
    }

    [Fact]
    public void Clause_6_2_3_the_CCIP_beam_stirrups_at_its_central_support()
    {
        // §4.1.6, printed page 101: the 300 × 450 continuous beam, d = 392 mm, C30/37, at support B VEd = 192.0 − (0.150 +
        // 0.392) × 50.8 = 164.5 kN. At cot θ = 2.5 the strut is ν fcd/(cot θ + tan θ) = 0.528 × 20/(2.5 + 0.4) = 3.64 MPa on
        // bw z (the book's Table C7, which notes it is a stress on z), so VRd,max = 3.64 × 300 × 0.9 × 392 = 385 kN. The links:
        // Asw/s = 164.5/(0.9 × 392 × 434.8 × 2.5) = 0.429 mm²/mm, over the 0.08 × 300 × √30/500 = 0.263 mm²/mm of 9.2.2(5).
        // Lapin's z stays 0.9 d, so it asks 4.29 cm²/m; the book's more accurate z = 333 mm (its flexure's arm) gives 4.54,
        // 5.5 % more steel, and Lapin's check takes no refined z.
        var st = ConcreteDesign.Stirrups(164.5, 0.3, 0.392, C30);
        Assert.NotNull(st);
        var s = st!.Value;
        Assert.Equal(2.5, s.CotTheta, 9);
        Assert.Equal(0.428968, s.AswS * 1e3, 6);
        Assert.Equal(0.262907, s.AswSMin * 1e3, 6);
        Assert.Equal(385.404, s.VRdMax, 3);
        // The book's Table C7 value is the strut's stress on bw z: 385.4/(0.3 × 0.9 × 0.392) = 3.641 MPa.
        Assert.Equal(3.6414, s.VRdMax / (0.3 * 0.9 * 0.392) / 1000, 4);
        // The book's refined arm, for the difference it makes: 164.5 × 10³/(333 × 1087) = 0.454 mm²/mm.
        Assert.Equal(0.4545, 164.5e3 / (333 * 1087), 4);
    }

    [Fact]
    public void Clause_5_3_2_1_the_CCIP_continuous_wide_T_beam_flange()
    {
        // §4.3.5, printed pages 121-122: the 2000 mm web with b1 = (7500 − 1000 − 550)/2 = 2975 mm and b2 = (9000 − 1000 −
        // 550)/2 = 3725 mm, l0 = 0.85 × 7500 = 6375 mm. Side 1: 0.2 × 2975 + 0.1 × 6375 = 1232 mm, under 0.2 l0 = 1275 and b1;
        // side 2: 0.2 × 3725 + 0.1 × 6375 = 1382, over 1275, so 1275 governs: b_eff = 1232 + 2000 + 1275 = 4507 mm. Then
        // MEd = 606.4 kN·m, d = 252 mm, fck 35: K = 0.0605, z = (d/2)(1 + √(1 − 3.53 K)) = 237.7 mm (the book rounds it to 238
        // and then uses 239), and As = 606.4/(434.8 × 0.2377) = 5867 mm²; the book's 5835 is that 239 mm, 0.5 % apart.
        Assert.Equal(4.5075, ConcreteDesign.EffectiveFlange(2.975, 3.725, 2.0, 0.85 * 7.5), 4);
        var (area, as2, k, z) = ConcreteDesign.Bending(606.4, 4.5075, 0.252, 0.05, C35Uk);
        Assert.Equal(0.060528, k, 6);
        Assert.Equal(0.237734, z, 6);
        Assert.Equal(5866.73, area * 1e6, 2);
        Assert.Equal(0, as2);
        // The same section on the web alone, as it would be without the flange: K = 606.4/(2.0 × 0.252² × 35 000) = 0.1364.
        Assert.Equal(0.136414, ConcreteDesign.Bending(606.4, 2.0, 0.252, 0.05, C35Uk).K, 6);
    }

    [Fact]
    public void Clause_5_8_8_the_CCIP_internal_column_is_slender_under_Lapins_C()
    {
        // §5.3.8-5.3.9, printed pages 152-154: column C2, 500 mm square, fck 50, l0 = 3.478 m, NEd = 9000 kN, first-order
        // Myy = 95.7 and Mzz = 26.3 kN·m, 12 H32 (9648 mm²) from the charts. λ = 3478/(500/√12) = 24.1, as the book has it.
        // The book's λlim = 20 A B C/√n with A = 0.7, B = 1.1, n = 8933/(500² × 0.85 × 50/1.5) = 1.26 and C = 1.7 − rm =
        // 1.7 + 0.78 = 2.48: 34.0, so it is not slender and takes no second-order moment. Lapin keeps C at its smallest, 0.7
        // (equal end moments), so its λlim = 20 × 0.7 × 1.1 × 0.7/√n is 3.5 times smaller and this column is slender: it adds
        // the nominal-curvature M2 the book's check does not. That is the difference the test records.
        var c = new ConcreteValues(50e6);
        var member = new ConcreteMember(0.5, 0.5, 4.5, true, c, 3.478, 3.478);
        var set = Set(4.5, x => 95.7 * x / 4.5, _ => 0, _ => -9000) ;
        var (checks, need) = ConcreteMembers.Check(member, [set]);
        var column = Get(checks, "concrete.column");
        Assert.Equal(9000, V(column, "NEd"), 6);
        Assert.Equal(24.096, V(column, "λ (strong)"), 3);
        // n = 9000/(0.25 × 50/1.5 × 1000) = 1.08, λlim = 10.78/√1.08 = 10.37.
        Assert.Equal(1.08, 9000 / (0.25 * 50e3 / 1.5), 6);
        Assert.Equal(10.373, V(column, "λlim"), 3);
        // The book's own: 20 × 0.7 × 1.1 × 2.48/√1.26 = 34.0, over λ, so not slender there.
        Assert.Equal(34.0, 20 * 0.7 * 1.1 * 2.48 / Math.Sqrt(1.26), 1);
        Assert.Contains("Slender", column.Note);
        // The moment: Lapin's is 201.0 kN·m = the 95.7 span moment + 78.3 (NEd × the l0/400 imperfection) + 27.0 (M2), where
        // the book's is 178.7 = 95.7 + 80.0 (its e0) with no M2 at all. M2 comes from the bars it ends on, 5500 mm² (2.2 % Ac) on its
        // two faces: ω = 0.287, Kr = (1.287 − 1.08)/(1.287 − 0.4) = 0.233, M2 = 9000 × 0.233 × 2.174·10⁻³/(0.45 × 0.454) × 3.478²/10 = 27.0
        // kN·m. They are the least bars, in steps of 0.1 % Ac, for which 5.39's sum is under 1: the resistance by 3.1.7(1)'s parabola-
        // rectangle diagram (the neutral axis is at 1.23 h at NEd 9000 kN) is 293.7 kN·m with them against 201.0 and 180.0 asked
        // (0.97), and 255.3 kN·m with 5000 mm² (1.10). The book's chart reads 7500 mm² for 12 H32 laid round the section, a layout this
        // model does not measure. (Lapin's n is 1.08 on αcc 1.0 where the book's is 1.26 on 0.85, which moves λlim by only 8 %.)
        Assert.Equal(200.99, V(column, "My,Ed (strong)"), 2);
        Assert.Equal(27.03, V(column, "M2 (strong)"), 2);
        Assert.Equal(293.66, V(column, "MRd,y"), 1);
        Assert.Equal(5500.0, need.Total * 1e6, 1);
    }

    [Fact]
    public void Clause_6_4_punching_at_the_CCIP_flat_slab_column_C2()
    {
        // §3.4.10, printed pages 82-83: the 300 mm flat slab at a 400 mm square column, d = (260 + 240)/2 = 250 mm, C30/37,
        // VEd = 1204.8 kN, β = 1.15, ρly = 0.0085 and ρlz = 0.0048 in the c + 3d strip. u0 = 1600 mm, u1 = 1600 + 2π × 2 ×
        // 250 = 4741 mm; vEd = 1.15 × 1204.8 × 10³/(u d) = 3.46 MPa at u0 and 1.17 MPa at u1. vRd,c = 0.12 × 1.89 ×
        // (100 × 0.0064 × 30)^(1/3) = 0.61 MPa, so the slab needs links: uout = 1.15 × 1204.8 × 10³/(250 × 0.61) = 9085 mm,
        // which stops 1191 − 1.5 × 250 = 816 mm from the column's face, at sr 175 mm, with Asw = (1.17 − 0.75 × 0.61) × 175 ×
        // 4741/(1.5 × 312) = 1263 mm² a perimeter. Lapin's numbers agree within its rounding: uout 9.112 m, 821 mm, 174 mm,
        // 1254 mm². Its strut is 0.4 ν fcd = 4.22 MPa where the book's UK annex uses 0.5 ν fcd = 5.28 MPa (6.4.5(3)'s note).
        var c = C30;
        var r = ConcreteDesign.Punching(0.4, 0.4, 0.25, 1204.8, 1.15, 0.0085 * 0.25, 0.0048 * 0.25, c);
        Assert.Equal(1.6, r.U0, 9);
        Assert.Equal(4.741593, r.U1, 5);
        Assert.Equal(3463.8, r.VEd0, 1);
        Assert.Equal(1168.8, r.VEd1, 1);
        Assert.Equal(1.894427, r.K, 6);
        Assert.Equal(0.0063875, r.RhoL, 7);
        Assert.Equal(608.34, r.VRdc, 2);
        Assert.Equal(4224.0, r.VRdMax, 1);
        // The book's UK annex raises the strut's coefficient to 0.5: 0.5 × 0.528 × 20 = 5.28 MPa, 25 % over Lapin's 4.22.
        Assert.Equal(5280.0, 0.5 * 0.528 * 20e3, 1);
        var links = ConcreteDesign.PunchingReinforcement(0.4, 0.4, 0.25, 1204.8, 1.15, 0.0085 * 0.25, 0.0048 * 0.25, c);
        Assert.NotNull(links);
        var p = links!;
        Assert.Equal(9.11024, p.Uout, 5);
        Assert.Equal(0.125, p.First, 9);
        Assert.Equal(0.820292, p.Last, 6);
        Assert.Equal(0.173823, p.Sr, 6);
        Assert.Equal(5, p.Perimeters);
        Assert.Equal(312.5, p.FywdEf, 6);
        Assert.Equal(1252.91, p.Asw * 1e6, 2);
        Assert.Equal(38.08, p.AswMin * 1e6, 2);
    }
}
