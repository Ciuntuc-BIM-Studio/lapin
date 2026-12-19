using Lapin.Analysis.Design;
using Lapin.Analysis.Solver;

namespace Lapin.Engine.Tests;

/// <summary>
/// The bending reinforcement of the bearing beam on axis B in the JRC's worked example "Eurocode 2: design of concrete
/// buildings" (EUR 26566, 2014), §3.2.3.1, printed pages 87-88 (cross-section: Figure 3.2.40, page 89): a 250 × 400 mm
/// beam of the slab with embedded elements (flange 50 mm), C25/30, B500, d = 375 mm, d' = 30 mm, spans of 6.00 m. At mid-span
/// MEd = 177.2 kN·m on the effective flange (the book finds A_sl = 1108 mm², 4 ϕ20 = 1256 mm²); at the internal support B-2
/// MEd = -266 kN·m on the web, K = 0.45 > K_bal = 0.295, so compression bars A_sc = 605 mm² and tension bars A_st =
/// 1899 mm² (eqs. 3.46-3.47), 10 ϕ16 = 2010 mm². Where Lapin and the book differ, the test says why: a rounding of the
/// book's (the chart's z = 0.98 d, K printed as 0.45), or its effective width, which leaves out the 0.2 l0 limit of 5.3.2.1
/// (eq. 5.7a).
/// What no check here covers: the member check takes d' as the edge distance of its bars (25 mm here, the book's 30 mm),
/// and none of Lapin's checks picks bars or spreads the support's over the book's 2035 mm.
/// </summary>
public class Ec2WorkedExamplesJrcBeamAxisBTests
{
    /// <summary>
    /// The JRC's C25/30 with the edge distance of its bars set to 25 mm (cover 9 mm + stirrup 8 mm + half of 16 mm), so that
    /// d = 400 − 25 = 375 mm as on page 87. The 9 mm is no cover the book gives: it only reaches that edge distance, and the
    /// tests here read bending alone, where the cover has no other part.
    /// </summary>
    static readonly ConcreteValues C25 = new ConcreteValues(25e6) with { Cover = 0.009 };

    const double Bw = 0.25, H = 0.40, D = 0.375, DPrime = 0.030, Hf = 0.05;
    const double Span = 6.0, BiSide = 3.5625; // b_i = 7125/2, the book rounds it to 3562 mm (page 87)
    /// <summary>The effective flange the book gets at mid-span (2·1222.5 + 250 mm, page 87), and the bars it provides (page 88).</summary>
    const double BookBeffMid = 2.695;
    const double Bars4Phi20 = 1256e-6, Bars10Phi16 = 2010e-6;
    const double MidMoment = 177.2, SupportMoment = 266;

    /// <summary>A member's moments at 21 stations from a function of x.</summary>
    static ForceSet Set(double l, Func<double, double> mz) =>
        new("uls/test", "test", Enumerable.Range(0, 21).Select(i => l * i / 20).Select(x => new Section(x, 0, 0, 0, 0, 0, mz(x))).ToList(), l);

    static double V(Check c, string name) => c.Values.Single(v => v.Name == name).Value;

    [Fact]
    public void Clause_5_3_2_1_effective_width_of_the_JRC_beam_axis_B_keeps_the_0_2_l0_limit_the_book_leaves_out()
    {
        // JRC §3.2.3.1, printed pages 87-88: mid-span l0 = 0.85 l1 = 5100 mm, b_i = 3562.5 mm: 0.2 b_i + 0.1 l0 = 712.5 + 510 =
        // 1222.5 mm a side, so the book's b_eff = 2·1222.5 + 250 = 2695 mm. EN 1992-1-1 5.3.2.1(3) limits each side to 0.2 l0 =
        // 1020 mm as well (eq. 5.7a; 5.7b, b_eff,i ≤ b_i, does not bind here), which the book does not apply: Lapin's
        // b_eff = 2·1020 + 250 = 2290 mm.
        Assert.Equal(1.02, ConcreteDesign.FlangeSide(BiSide, 0.85 * Span), 9);
        Assert.Equal(2.29, ConcreteDesign.EffectiveFlange(BiSide, BiSide, Bw, 0.85 * Span), 9);
        // The support region, l0 = 0.15 (l1 + l2) = 1800 mm: the book's 0.2·3562 + 0.1·1800 = 892 mm a side and b_eff = 2035 mm
        // (page 88); the limit 0.2 l0 = 360 mm governs, so Lapin's b_eff = 2·360 + 250 = 970 mm.
        Assert.Equal(0.36, ConcreteDesign.FlangeSide(BiSide, 0.15 * (Span + Span)), 9);
        Assert.Equal(0.97, ConcreteDesign.EffectiveFlange(BiSide, BiSide, Bw, 0.15 * (Span + Span)), 9);
        // Where the limit does not bind (l0 = 8000 mm: 0.2·3562.5 + 0.1·8000 = 1512.5 mm under 0.2 l0 = 1600 mm) the clause's
        // expression is the book's, so the two widths differ only by that limit: b_eff = 2·1512.5 + 250 = 3275 mm.
        Assert.Equal(3.275, ConcreteDesign.EffectiveFlange(BiSide, BiSide, Bw, 8.0), 9);
    }

    [Fact]
    public void Clause_6_1_mid_span_bending_of_the_JRC_beam_axis_B_is_1103_mm2_where_the_book_reads_1108_from_a_chart()
    {
        // JRC §3.2.3.1, printed pages 87-88, on the book's b_eff = 2695 mm, d = 375 mm, MEd = 177.2 kN·m. The book's K = M/(b d²
        // fcd) = 177.2e6/(2695·375²·16.7) is 0.0280, which the page prints as 0.0287; Lapin's K is on fck, so 0.0280539/1.5.
        var (area, as2, k, z) = ConcreteDesign.Bending(MidMoment, BookBeffMid, D, DPrime, C25);
        Assert.Equal(0.018703, k, 6);
        Assert.Equal(0.0280539, 1.5 * k, 6);
        Assert.Equal(0, as2);
        // The book reads z = 0.98 d = 367 mm off Figure 3.2.7 and gets 177.2e6/(0.98·375·435) = 1108 mm²; the block's own arm
        // is z = 0.375·(0.5 + √(0.25 − 0.018703/(2/1.5))) = 369.66 mm = 0.9858 d, so As = 177.2/(434 783·0.369664) = 1102.5 mm²:
        // the chart's rounding of the arm, 0.5 % of the book's number.
        Assert.Equal(0.369664, z, 6);
        Assert.Equal(0.9858, z / D, 4);
        Assert.Equal(1102.515, area * 1e6, 3);
        Assert.InRange(area * 1e6, 1108 * 0.99, 1108);
        // The block is inside the 50 mm flange (2 (d − z) = 10.7 mm), so the rectangle on b_eff is the right section.
        Assert.Equal(0.010672, 2 * (D - z), 6);
        Assert.True(2 * (D - z) < Hf);
        // The book's conclusion: 4 ϕ20 = 1256 mm² are adequate.
        Assert.True(area < Bars4Phi20);

        // On the width Lapin's 5.3.2.1 gives, 2290 mm, the same section needs 1105.4 mm² (K = 0.022010, z = 368.70 mm), 0.3 % more:
        // the width the book overstates moves the steel very little, and 4 ϕ20 still hold it.
        var lapinBeff = ConcreteDesign.EffectiveFlange(BiSide, BiSide, Bw, 0.85 * Span);
        var (area2, _, k2, z2) = ConcreteDesign.Bending(MidMoment, lapinBeff, D, DPrime, C25);
        Assert.Equal(0.022010, k2, 6);
        Assert.Equal(0.368704, z2, 6);
        Assert.Equal(1105.386, area2 * 1e6, 3);
        Assert.True(area2 < Bars4Phi20);

        // The member check reads the same section: its b_eff, K and the steel it asks for at the bottom.
        var member = new ConcreteMember(Bw, H, Span, false, C25, Span, Span) { Beff = BookBeffMid };
        var (checks, need) = ConcreteMembers.Check(member, [Set(Span, x => 4 * MidMoment * x * (Span - x) / (Span * Span))]);
        var bending = checks.Single(c => c.Key == "concrete.bending");
        Assert.Equal(BookBeffMid, V(bending, "b_eff"), 9);
        Assert.Equal(0.018703, V(bending, "K"), 6);
        Assert.Equal(1102.515, need.Bottom * 1e6, 3);
    }

    [Fact]
    public void Clause_6_1_doubly_reinforced_hogging_at_the_JRC_beam_axis_B_support_with_a_moment_back_solved_to_the_books_rounded_K_of_0_45()
    {
        // JRC §3.2.3.1, printed page 88, eqs. 3.46-3.47: the support section is on the web, b = 250 mm, d = 375 mm, d' = 30 mm.
        // K_bal = 0.8 ξ (1 − 0.4 ξ) at ξ = 0.45 is 0.2952 (the book prints 0.295, Lapin's K' on fck is 0.2952/1.5 = 0.1968) and the
        // arm there is z_bal = 0.82 d = 307.5 mm.
        Assert.Equal(0.1968, C25.KPrime, 9);
        Assert.Equal(0.2952, 1.5 * C25.KPrime, 9);
        Assert.Equal(0.3075, C25.LeverArm(C25.KPrime, D), 9);

        // The book's K is printed as 0.45 (page 88), rounded. 263.67 kN·m is no moment of the book's: it is back-solved so that K
        // is exactly that, 0.45·250·375²·16.667 = 263.67 kN·m (K = 0.3 on fck). Lapin's equations then give the book's numbers:
        // A_sc = (0.45 − 0.2952)·16.667·250·375²/(434.78·345) = 604.7 mm² (the book: 605) and
        // A_st = 0.2952·16.667·250·375²/(434.78·307.5) + 604.7 = 1898.4 mm² (1899).
        var (ast, asc, k, z) = ConcreteDesign.Bending(263.671875, Bw, D, DPrime, C25);
        Assert.Equal(0.3, k, 9);
        Assert.Equal(0.3075, z, 9);
        Assert.Equal(604.6875, asc * 1e6, 4);
        Assert.Equal(1898.4375, ast * 1e6, 4);

        // The moment the page prints, 266 kN·m, is K = 0.4540 on fcd (0.30265 on fck, the book's rounded 0.45 is 0.4531 with its
        // 16.7): A_sc = 620.2 mm² and A_st = 1914.0 mm², 2.6 % and 0.8 % over the page, which are that rounding of K.
        var (ast2, asc2, k2, z2) = ConcreteDesign.Bending(SupportMoment, Bw, D, DPrime, C25);
        Assert.Equal(0.302649, k2, 6);
        Assert.True(k2 > C25.KPrime);
        Assert.Equal(0.3075, z2, 9);
        Assert.Equal(620.208, asc2 * 1e6, 3);
        Assert.Equal(1913.958, ast2 * 1e6, 3);
        // The book's conclusion: 10 ϕ16 = 2010 mm² hold the tension steel.
        Assert.True(ast2 < Bars10Phi16);
    }

    [Fact]
    public void Clause_6_1_member_check_of_the_JRC_beam_axis_B_takes_the_mid_span_on_the_flange_and_the_support_on_the_web()
    {
        // The beam as the project's member: 250 × 400 mm, d = 375 mm, b_eff 2695 mm at mid-span (the book's), MEd = +177.2 kN·m at
        // mid-span and -266 kN·m at its two supports (§3.2.3.1, printed pages 87-88). The member check takes d' as the edge distance
        // of its bars, 25 mm, where the book has 30 mm: A_sc = (0.30265 − 0.1968)·25 000·0.25·0.375²/(434 783·350) = 611.3 mm² and
        // A_st = 0.1968·25 000·0.25·0.375²/(434 783·0.3075) + 611.3 = 1905.1 mm² (the book's 30 mm gives 620.2 and 1914.0 mm²).
        var member = new ConcreteMember(Bw, H, Span, false, C25, Span, Span) { Beff = BookBeffMid };
        var beam = Set(Span, x => -SupportMoment + 4 * (SupportMoment + MidMoment) * (x / Span) * (1 - x / Span));
        var (checks, need) = ConcreteMembers.Check(member, [beam]);
        var bending = checks.Single(c => c.Key == "concrete.bending");
        // The support governs the check: K on fck, K', the arm of the balanced section and the flange it shows for sagging.
        Assert.Equal(-SupportMoment, V(bending, "MEd"), 9);
        Assert.Equal(0.302649, V(bending, "K"), 6);
        Assert.Equal(0.1968, V(bending, "K'"), 9);
        Assert.Equal(0.3075, V(bending, "z"), 9);
        Assert.Equal(BookBeffMid, V(bending, "b_eff"), 9);
        Assert.Contains("Doubly reinforced", bending.Note);
        // Bottom bars: the mid-span's 1102.5 mm² on the flange (the support's compression steel, 611.3 mm², is less); top bars:
        // the support's tension steel on the web alone, as the book does, not on the flange, where K would be small.
        Assert.Equal(1102.515, need.Bottom * 1e6, 3);
        Assert.Equal(1905.098, need.Top * 1e6, 3);
        // The book's bars hold what the check asks for: 4 ϕ20 = 1256 mm² below, 10 ϕ16 = 2010 mm² above.
        Assert.True(need.Bottom < Bars4Phi20);
        Assert.True(need.Top < Bars10Phi16);
    }
}
