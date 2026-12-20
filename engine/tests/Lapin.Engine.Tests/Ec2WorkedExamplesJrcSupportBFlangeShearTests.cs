using Lapin.Analysis.Design;
using Lapin.Analysis.Solver;

namespace Lapin.Engine.Tests;

/// <summary>
/// The web–flange shear of EN 1992-1-1 6.2.4 at the intermediate support B of the T-beam of axis 2, against the JRC's worked
/// example "Eurocode 2: design of concrete buildings", §3.2.1.4 "Shear between web and flanges of the T-section", printed
/// pages 61-64 (Figure 3.2.15 on page 62, the stresses vEd,B on page 63, the bars Asf/sf of eq. 3.22 on pages 63-64): web
/// 250 mm, h 500 mm, d 372 mm, flange hf 180 mm, C25/30, B500, the book's b_eff = 1827.6 mm at the support and the reduced
/// shears VEd,red 101.83 kN on its left and 131.41 kN on its right. Support A, which the book takes with b_eff 2611.2 mm, is
/// the JRC test class's own; this class owns support B alone.
/// </summary>
public class Ec2WorkedExamplesJrcSupportBFlangeShearTests
{
    /// <summary>The JRC's C25/30 with its beam's own effective depth: d = 500 − (112 + 8 + 16/2) = 372 mm.</summary>
    static readonly ConcreteValues C25 = new ConcreteValues(25e6) with { Cover = 0.112 };

    const double Bw = 0.25, H = 0.5, Hf = 0.18, L = 7.125, B = 2.875;
    /// <summary>The JRC's reduced shears at distance d from support B, left and right (kN), printed in the formulas of page 63.</summary>
    const double VLeft = 101.83, VRight = 131.41;
    /// <summary>The width the JRC takes at support B (page 54, page 63): 2·788.8 + 250 mm.</summary>
    const double BookBeff = 1.8276;
    /// <summary>ϕ8/250 mm the JRC lays across the flange at B (page 64): 50.27 mm² a bar over 250 mm, in cm²/m.</summary>
    const double Phi8At250 = 2.0106;

    static double D => H - C25.Edge;

    static ConcreteDesign.FlangeShearReading Junction(double beff, double v) =>
        ConcreteDesign.WebFlange(Bw, beff, (beff - Bw) / 2, Hf, D, v, C25);

    [Fact]
    public void Clause_6_2_4_web_flange_shear_of_the_JRC_T_beam_at_support_B_on_the_books_effective_width()
    {
        Assert.Equal(0.372, D, 9);
        // vEd = ½(b_eff − b_w)/b_eff · VEd,red/(z hf), z = 0.9 d = 334.8 mm (eq. 3.20; JRC page 63): ½(1827.6 − 250)/1827.6 =
        // 0.43160, and 101.83/(0.3348·0.180) = 1689.7 kN/m², so vEd = 729.3 kN/m² on the left (the book's 0.73 N/mm²); on the
        // right 131.41/(0.3348·0.180) = 2180.5, vEd = 941.1 kN/m² (the book's 0.94 N/mm²).
        var left = Junction(BookBeff, VLeft);
        var right = Junction(BookBeff, VRight);
        Assert.Equal(729.3, left.VEd, 1);
        Assert.Equal(941.1, right.VEd, 1);
        // k fctd (6.2.4(6)): fctd = 1.0·0.7·2.56496/1.5 = 1.19698 MPa (the book rounds fctk,0.05 = 1.8 to fctd = 1.2), k = 0.4:
        // 478.8 kN/m², the book's 0.48 N/mm². Both stresses are over it: "transverse shear reinforcement at support B left (and
        // right) is required" (page 63), and the engine designs bars where the book does.
        Assert.Equal(1196.98, left.Fctd, 1);
        Assert.Equal(478.79, left.Limit, 1);
        Assert.True(left.VEd > left.Limit && right.VEd > right.Limit);
        Assert.True(left.AsfS > 0 && right.AsfS > 0);
        // The book takes cot θf = 2.0 (page 63, "1/(0.9·372·435·2.0)") and the strut at that angle carries ν1 fcd·2/5 = 3600
        // kN/m², over both stresses, so the engine's angle is the book's. Asf/sf = vEd hf/(cot θf fywd) with fywd = 500/1.15
        // = 434.78 MPa (eq. 3.22): 729.3·0.18/(2.0·434 783) = 1.5096 cm²/m on the left (0.15 mm²/mm, page 63) and
        // 941.1·0.18/(2.0·434 783) = 1.9482 cm²/m on the right (0.19 mm²/mm, page 64).
        Assert.Equal(2.0, left.CotThetaF, 9);
        Assert.Equal(2.0, right.CotThetaF, 9);
        Assert.Equal(3600, left.VRdMax, 0);
        Assert.Equal(1.5096, left.AsfS * 1e4, 3);
        Assert.Equal(1.9482, right.AsfS * 1e4, 3);
        // Utilisation is vEd over the strut at cot θf = 1, 0.54·16 666.7/2 = 4500 kN/m²: far from failing.
        Assert.Equal(0.1621, left.Utilisation, 4);
        Assert.Equal(0.2091, right.Utilisation, 4);
        // The book lays ϕ8/250 = 0.20 mm²/mm = 2.01 cm²/m across the flange at B (page 64), over what the right side asks.
        Assert.True(right.AsfS * 1e4 < Phi8At250);
        // The right side, with the larger shear, is the one that asks for more bars.
        Assert.True(right.AsfS > left.AsfS);
    }

    [Fact]
    public void Clause_6_2_4_at_the_JRC_support_B_the_width_of_5_3_2_1_gives_lower_stresses_and_the_books_verdict()
    {
        // The book takes b_eff,i = 0.2·2875 + 0.1·(0.30·7125) = 788.8 mm at the support but not eq. 3.2's own "≤ 0.2 l0" (the
        // JRC test class's effective-flange test owns that: the clause gives 1105 mm). Taken from the engine's own 5.3.2.1, the
        // overhang is ½(1105 − 250) = 427.5 mm and ½(1105 − 250)/1105 = 0.38688, so the same reduced shears give
        // vEd = 0.38688·1689.7 = 653.7 kN/m² on the left and 0.38688·2180.5 = 843.6 kN/m² on the right, under the book's 729.3 and
        // 941.1, because a narrower flange sends less of the force across the junction.
        var beff = ConcreteDesign.EffectiveFlange(B, B, Bw, 0.30 * L);
        Assert.Equal(1.105, beff, 9);
        var left = Junction(beff, VLeft);
        var right = Junction(beff, VRight);
        Assert.Equal(653.7, left.VEd, 1);
        Assert.Equal(843.6, right.VEd, 1);
        // The verdict is the book's: both are over k fctd = 478.8 kN/m² (page 63), so transverse bars are designed, at the
        // angle cot θf = 2.0 the book takes: 653.7·0.18/(2.0·434 783) = 1.3532 cm²/m and 843.6·0.18/(2.0·434 783) = 1.7463
        // cm²/m, both under the ϕ8/250 = 2.01 cm²/m the book lays (page 64). The book's width is the safer one by some 10 %.
        Assert.True(left.VEd > left.Limit && right.VEd > right.Limit);
        Assert.Equal(2.0, left.CotThetaF, 9);
        Assert.Equal(2.0, right.CotThetaF, 9);
        Assert.Equal(1.3532, left.AsfS * 1e4, 3);
        Assert.Equal(1.7463, right.AsfS * 1e4, 3);
        Assert.True(right.AsfS * 1e4 < Phi8At250);
        Assert.True(left.VEd < Junction(BookBeff, VLeft).VEd && right.VEd < Junction(BookBeff, VRight).VEd);
    }

    [Fact(Skip = "Gap, not built: the member check takes the 6.2.4 junction only at a sagging section (ConcreteMembers.FlangeShear, "
        + "'the slab in tension there ... not taken here') and with the member's one mid-span b_eff, so the JRC's support B, a hogging "
        + "section with b_eff of its support region, has no member-level check; ConcreteNdp.CotThetaFTension (1.25) is read by no check "
        + "although the JRC's own page 61 limits a tension flange to cot θf ≤ 1.25 where its support B takes 2.0 (pages 63-64).")]
    public void Clause_6_2_4_the_members_check_makes_the_web_flange_junction_at_the_hogging_JRC_support_B()
    {
        // A beam of the JRC's section with the slab as its flange and the book's width at the support, 131.41 kN at the right of
        // B with a hogging moment. The junction is to be checked there, as the book does on page 63: vEd = 941.1 kN/m² over
        // k fctd = 478.8 kN/m², so bars are asked. The angle is left unasserted: whether the tension flange's 1.25 or the
        // book's 2.0 holds at B is the decision whoever builds this check takes.
        var side = (BookBeff - Bw) / 2;
        var beam = new ConcreteMember(Bw, H, L, false, C25, L, L) { Beff = BookBeff, Flange1 = side, Flange2 = side, FlangeH1 = Hf, FlangeH2 = Hf };
        var hogging = new ForceSet("uls/test", "test",
            [new Section(0, 0, VRight, 0, 0, 0, -132.9), new Section(L / 2, 0, 0, 0, 0, 0, -20)], L);
        var (checks, _) = ConcreteMembers.Check(beam, [hogging]);
        var junction = Assert.Single(checks, c => c.Key == "concrete.flangeShear");
        Assert.Equal(941.1, junction.Values.Single(v => v.Name == "vEd").Value, 1);
        Assert.True(junction.Values.Single(v => v.Name == "Asf/sf").Value > 0);
    }
}
