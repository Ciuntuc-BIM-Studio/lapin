using Lapin.Analysis.Design;
using Lapin.Analysis.Solver;

namespace Lapin.Engine.Tests;

/// <summary>
/// The concrete checks of docs/plan-fem.md §12.3 against the numbers published in the JRC report <i>Eurocode 2: Design of
/// concrete buildings - worked examples</i> (Biasioli et al., EUR 26566 EN, 2014), each test naming its section and page.
/// Only the report's numbers are used here, with a citation; its prose, tables and figures are not reproduced.
///
/// The report's examples take EN 1992-1-1's recommended values, which the concrete checks have always had and which the
/// `recommended` NDP profile of #120 keeps (<see cref="ConcreteValues"/>'s defaults: γc 1.5, γs 1.15, αcc 1.0, CRd,c
/// 0.18/γc, 0.035·k^1.5·√fck, 1 ≤ cot θ ≤ 2.5, ν1 = 0.6(1 − fck/250), ρw,min 0.08 √fck/fyk, 9.1N's 0.26 and 0.0013, xu/d
/// 0.45, Table 7.4N's K), so a misread formula is caught by a number nobody derived from it rather than by its own
/// arithmetic. Every test compares against the value the report prints, allowing 0.5 %: the report rounds fyd to 435 MPa
/// where the engine takes 500/1.15 = 434.78, and prints K, z/d and its areas to three or four significant figures.
///
/// Two published results are deliberately not pinned, because the engine reaches them by a different route that this suite
/// may not change (a finding with its page, not something to fix here):
/// <list type="bullet">
/// <item>
/// §3.2.1.3 p. 58 and §3.2.1.5 p. 66: where the stress block's lever arm exceeds 0.95 d (z/d 0.9925 for MEd 89.3 kN·m on the
/// T-beam, 0.972 for 18.32 kN·m on the slab strip) the report uses it and gets 556 mm² and 303 mm²; the engine's lever arm
/// is capped at 0.95 d (raise As to 581 mm² and 310 mm²).
/// </item>
/// <item>
/// §3.2.2.4 pp. 79-82: the column's second-order moment, since the report's minimum eccentricity b/20 = 25 mm, its creep
/// Kφ = 1.14 and its e2 = 14 mm (which does not follow from its own numbers: 7.8 mm) differ from the engine's
/// e0 = max(h/30, 20 mm) of 6.1(4) and Kφ = 1.
/// </item>
/// </list>
/// </summary>
public class Ec2WorkedExamplesJrcTests
{
    static readonly ConcreteValues C25 = new(25e6);
    static readonly ConcreteValues C30 = new(30e6);

    /// <summary>The report's value against the engine's, within the 0.5 % the report's own rounding allows.</summary>
    static void Published(double published, double computed) =>
        Assert.True(Math.Abs(computed - published) <= 0.005 * Math.Abs(published), $"published {published}, the engine computes {computed:0.####}");

    static double V(Check c, string name) => c.Values.Single(v => v.Name == name).Value;

    /// <summary>A column's forces at 21 stations: N, and the moment MEd the report gives.</summary>
    static ForceSet Set(double l, double n, double mz) =>
        new("uls/test", "test", Enumerable.Range(0, 21).Select(i => l * i / 20).Select(x => new Section(x, n, 0, 0, 0, 0, mz)).ToList(), l);

    [Fact]
    public void JRC_3_2_1_3_the_T_beam_at_the_intermediate_support_needs_947_mm2_of_bending_steel()
    {
        // JRC EUR 26566 §3.2.1.3, p. 58 (cross section at the intermediate support): MEd = 132.9 kN·m on b = 250 mm and
        // d = 372 mm, C25/30 and B500: K = 132.9·10⁶/(250·372²·25/1.5) = 0.230 ≤ K' = 0.295, z/d = 0.5(1 + √(1 − 2·0.230)) =
        // 0.867, Asl = 132.9·10⁶/(435·372·0.867) = 947 mm². The engine's block gives z = d[0.5 + √(0.25 − K/1.3333)] =
        // 0.8671 d and As = 947.6 mm², singly reinforced: the same result, 0.5 % apart on the report's 435 MPa.
        var (area, area2, k, z) = ConcreteDesign.Bending(132.9, 0.250, 0.372, C25.Edge, C25);
        Assert.Equal(0, area2);
        Assert.Equal(0.15366, k, 5);
        Assert.Equal(0.86709, z / 0.372, 5);
        Published(947, area * 1e6);
    }

    [Fact]
    public void JRC_3_2_1_5_the_slab_strips_in_X_need_856_and_630_mm2_a_metre()
    {
        // JRC EUR 26566 §3.2.1.5, p. 66: a 1 m strip of the 180 mm slab, d = 143 mm, C25/30. At the intermediate support in
        // axis 2 MEd = 49.18 kN·m gives K = 0.144, z/d = 0.922, Asl = 856 mm² (the report's own line works with 49.1 kN·m
        // and prints 856.36), ρ = 0.60 %; at mid span 2-3 and the support in axis 3 MEd = 36.95 kN·m gives z/d = 0.942,
        // Asl = 630 mm², ρ = 0.44 %.
        var (area, _, _, z) = ConcreteDesign.Bending(49.18, 1.0, 0.143, C25.Edge, C25);
        Assert.Equal(0.92172, z / 0.143, 5);
        Published(856, area * 1e6);
        Published(0.60, area / 0.143 * 100);
        var (area2, _, _, z2) = ConcreteDesign.Bending(36.95, 1.0, 0.143, C25.Edge, C25);
        Assert.Equal(0.94248, z2 / 0.143, 5);
        Published(630, area2 * 1e6);
        Published(0.44, area2 / 0.143 * 100);
    }

    [Fact]
    public void JRC_3_2_1_5_the_slab_strip_in_Y_needs_1235_mm2_a_metre()
    {
        // JRC EUR 26566 §3.2.1.5, p. 67: the same 1 m strip, d = 143 mm, at the intermediate support in axis B, where
        // MEd = 68.15 kN·m: K = 0.200, z/d = 0.887, Asl = 1235 mm², ρ = 0.86 %.
        var (area, _, _, z) = ConcreteDesign.Bending(68.15, 1.0, 0.143, C25.Edge, C25);
        Assert.Equal(0.88732, z / 0.143, 5);
        Published(1235, area * 1e6);
        Published(0.86, area / 0.143 * 100);
    }

    [Fact]
    public void JRC_3_2_2_2_the_flat_slab_strips_need_4295_and_2147_mm2()
    {
        // JRC EUR 26566 §3.2.2.2, p. 69: the flat slab's hidden beams, d = 172 mm, C25/30. The 3 m strip over column B2 in
        // axis 2 takes MEd = 286.45 kN·m: K = 0.194, z/d = 0.891, Asl = 4295 mm², ρ = 0.83 %; the 1.5 m strip in axis B
        // takes MEd = 143.12 kN·m: the same K and z/d, Asl = 2147 mm², ρ = 0.83 %.
        var (area, _, _, z) = ConcreteDesign.Bending(286.45, 3.0, 0.172, C25.Edge, C25);
        Assert.Equal(0.89137, z / 0.172, 5);
        Published(4295, area * 1e6);
        Published(0.83, area / (3.0 * 0.172) * 100);
        var (area2, _, _, z2) = ConcreteDesign.Bending(143.12, 1.5, 0.172, C25.Edge, C25);
        Assert.Equal(0.89147, z2 / 0.172, 5);
        Published(2147, area2 * 1e6);
        Published(0.83, area2 / (1.5 * 0.172) * 100);
    }

    [Fact]
    public void JRC_3_2_1_4_the_beam_resists_47_90_kN_without_stirrups()
    {
        // JRC EUR 26566 §3.2.1.4, p. 59: the T-beam at support A, bw = 250 mm, d = 372 mm, 5ϕ12 provided (Asl = 565 mm²),
        // C25/30: k = 1 + √(200/372) = 1.73, ρl = 565/(250·372) = 0.0061, CRd,c = 0.18/1.5 = 0.12 and
        // VRd,c = [0.12·1.73·(100·0.0061·25)^(1/3)]·250·372 = 47.90 kN, below VEd,red = 115.52 kN: stirrups are needed.
        var (vrdc, k, _) = ConcreteDesign.VRdc(0.250, 0.372, 565e-6, C25);
        Assert.Equal(1.733, k, 3);
        Published(47.90, vrdc);
    }

    [Fact]
    public void JRC_3_2_1_4_the_beam_needs_317_mm2_a_metre_of_stirrups_at_cot_theta_2_5()
    {
        // JRC EUR 26566 §3.2.1.4, p. 60: VEd,red = 115.52 kN on z = 0.9·372 mm, with cot θ = 2.5 (the largest the strut
        // allows) and fywd = 435 MPa: Asw/s = 115.52·10³/(0.9·372·435·2.5) = 317 mm²/m, e.g. ϕ6/175 = 339 mm²/m.
        var st = ConcreteDesign.Stirrups(115.52, 0.250, 0.372, C25)!.Value;
        Assert.Equal(2.5, st.CotTheta, 9);
        Published(317, st.AswS * 1e6);
    }

    [Fact]
    public void JRC_3_2_1_4_the_strut_carries_259_8_kN_and_the_least_stirrups_are_200_mm2_a_metre()
    {
        // JRC EUR 26566 §3.2.1.4, p. 60: ν = 0.6(1 − 25/250) = 0.54 and
        // VRd,max = 0.25·0.9·0.372·0.54·(25/1.5)·1/(2.5 + 0.4) = 0.25976 MN = 259.8 kN > VEd,red = 115.5 kN; the least
        // stirrups (9.2.2(5), eq. 9.5N) are Asw/s = 0.08 √25/500·250 = 200 mm²/m.
        var st = ConcreteDesign.Stirrups(115.52, 0.250, 0.372, C25)!.Value;
        Assert.Equal(0.54, ConcreteDesign.Nu1(C25), 9);
        Published(259.8, st.VRdMax);
        Published(200, st.AswSMin * 1e6);
    }

    [Fact]
    public void JRC_3_3_1_3_the_slab_on_beams_may_span_26_4_times_its_depth()
    {
        // JRC EUR 26566 §3.3.1.3, p. 94 (7.4.2, eq. 7.16a): ρ = 0.44 %, ρ0 = √25·10⁻³ = 0.5 %, K = 1.3 for an end span:
        // l/d = 1.3[11 + 1.5·√25·0.5/0.44 + 3.2·√25·(0.5/0.44 − 1)^1.5] = 1.3[11 + 8.5 + 0.80] = 26.4. The 310/σs factor
        // the report applies next (33.9) is no part of eq. 7.16 and is not in the check.
        Published(26.4, ConcreteDesign.SpanDepth(0.0044, 0, 25, 1.3));
    }

    [Fact]
    public void JRC_3_3_1_5_the_ribbed_slab_may_span_49_6_times_its_depth()
    {
        // JRC EUR 26566 §3.3.1.5, p. 95 (7.4.2(2)): the ribbed slab's T section has b = 500 mm and bw = 120 mm, b/bw = 4.16
        // > 3, so the limit takes the factor 0.80; ρ = 226/(500·197) = 0.23 % ≤ ρ0: l/d =
        // 0.80·1.3·[11 + 1.5·√25·0.5/0.23 + 3.2·√25·(0.5/0.23 − 1)^1.5] = 0.80·1.3·[11 + 16.3 + 20.4] = 49.6, above the
        // actual 7125/197 = 36.2.
        Published(49.6, 0.80 * ConcreteDesign.SpanDepth(0.0023, 0, 25, 1.3));
    }

    [Fact]
    public void JRC_4_2_2_1_a_beam_needs_0_00133_bt_d_of_steel_at_least()
    {
        // JRC EUR 26566 §4.2.2.1, p. 115 (9.2.1.1(1), eq. 9.1N), C25/30 with fctm = 0.30 fck^(2/3) = 2.56 MPa as the report
        // computes it: 0.26·2.56/500 = 0.00133 > 0.0013, so As,min = 0.00133 bt d. On the 400 mm beam, d = 354 mm:
        // bt = 250 mm (positive moments) gives 118 mm², bt = 1100 mm (negative moments) 518 mm².
        Assert.Equal(0.0013338, Math.Max(0.26 * C25.Fctm / C25.FykMpa, 0.0013), 7);
        Published(118, ConcreteDesign.MinAs(0.25, 0.354, C25) * 1e6);
        Published(518, ConcreteDesign.MinAs(1.10, 0.354, C25) * 1e6);
    }

    [Fact]
    public void JRC_3_2_2_4_column_B2_needs_1008_mm2_of_bars_at_least_and_allows_10000()
    {
        // JRC EUR 26566 §3.2.2.4, pp. 79 and 82: column B2, 500 × 500 mm, C30/37, NEd = 4384 kN, l0 = 3.1 m. Its
        // slenderness limit (5.8.3.1, eq. 3.34) with A = 0.7, B = 1.1 and C = 0.7 and n = 4384·10³/(500²·30/1.5) = 0.88 is
        // λlim = 20·0.7·1.1·0.7/√0.88 = 11.5; 9.5.2 then gives As,min = 0.10·4384·10³/(500/1.15) = 1008 mm² and
        // As,max = 0.04·500² = 10000 mm². λ = 3.46·3.1/0.5 = 21.45, not the 22.5 the report prints on p. 79 (the engine's
        // 21.48 is that arithmetic), and its second-order moment is left out here: see the class note.
        var m = new ConcreteMember(0.5, 0.5, 4, true, C30, 3.1, 3.1);
        var (checks, need) = ConcreteMembers.Check(m, [Set(4, -4384, 42)]);
        var col = checks.Single(c => c.Key == "concrete.column");
        Published(11.5, V(col, "λlim"));
        Assert.Equal(21.48, V(col, "λ (strong)"), 2);
        Published(1008, V(col, "As,min") * 100);
        Published(10000, V(col, "As,max") * 100);
        Published(1008, need.Total * 1e6);
    }
}
