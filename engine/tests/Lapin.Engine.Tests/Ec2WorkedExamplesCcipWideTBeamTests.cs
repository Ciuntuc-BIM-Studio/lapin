using Lapin.Analysis.Design;
using Lapin.Analysis.Solver;

namespace Lapin.Engine.Tests;

/// <summary>
/// The second half of the CCIP's continuous wide T-beam (§4.3.6-§4.3.10), <i>Worked Examples to Eurocode 2</i> (Goodchild et al.,
/// CCIP-041, The Concrete Centre, December 2009): the beam's hogging bars at supports B and C, span BC, the links and the
/// punching shear at column B. The book counts printed pages, ten fewer than the PDF's: each test names the section and its
/// printed pages (§4.3.6 pp. 124-125, §4.3.7 pp. 125-128, §4.3.8 p. 128, §4.3.9 pp. 128-130, §4.3.10 pp. 130-132). The beam is 2000 mm
/// wide and 300 mm deep, fck 35 MPa, fyk 500, in four 7.5 m spans, with the redistributed moments and shears of its
/// Figures 4.18 and 4.19. As in the book's other examples, flexure takes the UK annex's αcc = 0.85 and its z ≤ 0.95 d, while
/// shear and punching take αcc = 1.0, which the recommended profile has. §4.3.1-§4.3.5 are in <see cref="Ec2WorkedExamplesCcipTests"/>.
/// <para>
/// The Spanish values that bear on the block are the Código Estructural's Anejo 19 (BOE 190, 10.8.2021). It takes αcc = 1.00
/// (3.1.6(1), p. 98313), which is the recommended profile's, so each flexure test also reads its section with it; the flange
/// widths of 5.3.2.1 are the book's (eq. 5.7a/5.7b and Figure A19.5.2, p. 98333); the links' ρw,min = 0.08 √fck/fyk and spacings
/// are the book's (9.2.2(5)-(8), p. 98428); the punching strut is 0.4 ν fcd and the outer perimeter of links lies kd = 1.5 d
/// inside uout (6.4.5(3)-(4), p. 98380), where the UK annex's strut is 0.5 ν fcd. Its strut angle is not the book's: 0.5 ≤ cot θ ≤ 2
/// (6.2.3(2), eq. 6.7, p. 98362) where the UK annex's top is 2.5, so the links' tests also read the shear with a profile whose
/// cot θ stops at 2. The beam's loads are the book's (§4.3.3, outside the block), so no CTE DB-SE or DB-SE-AE value bears on
/// these tests.
/// </para>
/// <para>
/// Five things the book does are not what Lapin makes: the moment at the support's face (5.3.2.2(3)) and the shear at d from it
/// (6.2.1(8)), where Lapin reads the centreline's moment and the largest shear; the bar spacing against Table 7.3N (Lapin
/// checks the crack width of 7.3.4 instead); the curtailment of the top bars at 0.3 l + al (9.2.1.3); and the punching check
/// at the beam's ribs (the book's 6.4 ends at the beam's width, where beam shear governs). Each of the first four has a test,
/// skipped, that names the gap and holds the book's figures; the last is recorded in the punching test. One more is a
/// difference in what an existing check takes, recorded where it arises: the span/depth ratio's ρ and its F1, F2 and F3.
/// </para>
/// </summary>
public class Ec2WorkedExamplesCcipWideTBeamTests
{
    // C35/37 under the recommended profile: γc 1.5, γs 1.15, αcc 1.0, which the book's shear and punching take.
    static readonly ConcreteValues C35 = new(35e6);
    // The same concrete under the UK annex's αcc = 0.85, which the book's flexure tables are drawn with, with and without its z ≤ 0.95 d.
    static readonly ConcreteValues C35Uk = new(35e6) { AlphaCc = 0.85 };
    static readonly ConcreteValues C35UkCapped = C35Uk with { Ndp = ConcreteNdp.RecommendedProfile with { LeverArmMax = 0.95 } };
    // The Código Estructural's strut angle: cot θ up to 2 (6.2.3(2)), with αcc 1.00 as the recommended profile has.
    static readonly ConcreteValues C35Es = C35 with { Ndp = ConcreteNdp.RecommendedProfile with { CotThetaMax = 2.0 } };

    /// <summary>A member's forces at 21 stations from functions of x (kN, kN·m).</summary>
    static ForceSet Set(double l, Func<double, double> mz, Func<double, double> vy) =>
        new("uls/test", "test", Enumerable.Range(0, 21).Select(i => l * i / 20)
            .Select(x => new Section(x, 0, vy(x), 0, 0, 0, mz(x))).ToList(), l);

    static Check Get(List<Check> cs, string key) => cs.Single(c => c.Key == key);
    static double V(Check c, string name) => c.Values.Single(v => v.Name == name).Value;

    [Fact]
    public void Clause_5_3_2_1_the_CCIP_wide_T_beam_flange_at_support_B_and_in_span_BC()
    {
        // §4.3.6, printed pages 124-125: at support B the hogging bars spread over l0 = 0.15 (l1 + l2) = 0.15 × 15 000 = 2250 mm
        // (Figure 5.2), b1 = 2975 and b2 = 3725 mm. 0.2 × 2975 + 0.1 × 2250 = 820 is over 0.2 l0 = 450, which governs on both
        // sides: beff = 450 + 2000 + 450 = 2900 mm, as the book has it.
        Assert.Equal(0.45, ConcreteDesign.FlangeSide(2.975, 2.25), 9);
        Assert.Equal(0.45, ConcreteDesign.FlangeSide(3.725, 2.25), 9);
        Assert.Equal(2.9, ConcreteDesign.EffectiveFlange(2.975, 3.725, 2.0, 2.25), 9);
        // §4.3.7, printed pages 125-126: in span BC l0 = 0.7 l2 = 5250 mm. Side 1: min(0.2 × 2975 + 0.1 × 5250 = 1120, 0.2 l0 = 1050,
        // 2975) = 1050 mm. Side 2: min(0.2 × 3725 + 0.1 × 5250 = 1270, 1050, 3725) = 1050 mm, which the book's own chain
        // "1270 ≤ 1050 ≤ 3725" says, but it then takes the 1270: its b = 1050 + 2000 + 1270 = 4320 mm. 5.3.2.1(3)'s limit gives
        // 1050 + 2000 + 1050 = 4100 mm, which is Lapin's.
        Assert.Equal(1.05, ConcreteDesign.FlangeSide(2.975, 5.25), 9);
        Assert.Equal(1.05, ConcreteDesign.FlangeSide(3.725, 5.25), 9);
        Assert.Equal(4.1, ConcreteDesign.EffectiveFlange(2.975, 3.725, 2.0, 5.25), 9);
    }

    [Fact]
    public void Clause_6_1_the_CCIP_wide_T_beam_hogging_bars_at_the_face_of_support_B()
    {
        // §4.3.6, printed page 124: at the support's centreline M = 657.4 kN·m; at its face (the book cites 5.3.2.2(3)) MEd = 657.4 − 0.2 × 517.9
        // + 0.2² × 128.5/2 = 556.4 kN·m (the PDF's text layer prints 0.2² as "0.202"). Lapin reads the centreline's moment, so the
        // test starts at the face's. The web alone carries it (the slab is in tension): bw = 2000 mm, d = 300 − 25 − 12 (fabric) −
        // 8 − 16 − 25/2 = 226 mm. K = 556.4/(2.0 × 0.226² × 35 000) = 0.1556, under K' = 0.167, so no compression bars;
        // z = (d/2)[1 + √(1 − 3.53 K)] = 189 mm and As = 556.4 × 10⁶/(434.8 × 189) = 6770 mm², the book's. The block's own z
        // is 188.9 mm and As 6776 mm², 0.1 % more, which is the book's rounding of z.
        var (area, as2, k, z) = ConcreteDesign.Bending(556.4, 2.0, 0.226, 0.05, C35Uk);
        Assert.Equal(0.155622, k, 6);
        Assert.Equal(0.188865, z, 6);
        Assert.Equal(6775.83, area * 1e6, 2);
        Assert.Equal(0, as2);
        Assert.Equal(0.1673, C35Uk.KPrime, 4);
        Assert.True(k < C35Uk.KPrime);
        // The Código Estructural's αcc = 1.00 (3.1.6(1), p. 98313) gives K' = 0.197 and z = 195.5 mm: 6546 mm², 3.4 % less steel.
        Assert.Equal(0.1968, C35.KPrime, 4);
        Assert.Equal(6545.61, ConcreteDesign.Bending(556.4, 2.0, 0.226, 0.05, C35).As * 1e6, 2);
    }

    [Fact]
    public void Clause_6_1_the_CCIP_wide_T_beam_sagging_bars_in_span_BC()
    {
        // §4.3.7a, printed pages 125-126: MEd = 393.2 kN·m on the flange of 4100 mm (the book's 4320 is the slip the first test
        // records), d = 252 mm, fck 35. K = 393.2/(4.1 × 0.252² × 35 000) = 0.0431, well under K' = 0.167. The book's
        // z = (d/2)[1 + √(1 − 3.53 K)] = 242 mm is over 0.95 d = 239 mm, so z = 239 and As = 393.2 × 10⁶/(434.8 × 239) = 3783 mm².
        // Lapin applies no cap by default, so the block's own z = 0.960 d = 242 mm gives 3737 mm², 1.2 % under the book's; under a profile
        // that keeps the cap (ConcreteNdp.LeverArmMax) z is 239.4 mm and As 3778 mm², the book's 3783 to 0.14 %.
        var (area, as2, k, z) = ConcreteDesign.Bending(393.2, 4.1, 0.252, 0.05, C35Uk);
        Assert.Equal(0.043148, k, 6);
        Assert.Equal(0.242010, z, 6);
        Assert.Equal(3736.87, area * 1e6, 2);
        Assert.Equal(0, as2);
        var capped = ConcreteDesign.Bending(393.2, 4.1, 0.252, 0.05, C35UkCapped);
        Assert.Equal(0.2394, capped.Z, 6);
        Assert.Equal(3777.61, capped.As * 1e6, 2);
        // The flange's slip leaves the capped steel as it is: z stays 0.95 d at the book's K = 0.041 on 4320 mm.
        Assert.Equal(3777.61, ConcreteDesign.Bending(393.2, 4.32, 0.252, 0.05, C35UkCapped).As * 1e6, 2);
        // With the Código Estructural's αcc = 1.00 (p. 98313) and no cap, 3713 mm².
        Assert.Equal(3713.05, ConcreteDesign.Bending(393.2, 4.1, 0.252, 0.05, C35).As * 1e6, 2);
    }

    [Fact]
    public void Clause_7_4_2_the_CCIP_wide_T_beam_span_BC_basic_ratio_and_the_members_reading()
    {
        // §4.3.7b, printed pages 126-127: ρ = As,req/[bw d + (beff − bw) hf] = 3783/(2000 × 252 + (4320 − 2000) × 100) = 0.514 %, under
        // ρ0 = √35/1000 = 0.59 %, so eq. 7.16a: N = 11 + 1.5 √fck ρ0/ρ + 3.2 √fck (ρ0/ρ − 1)^1.5 = 11 + 10.2 + 1.1 = 22.3. The book
        // prints N = 44.7 (11 + 10.2 + 23.5), whose third term has dropped the "− 1" of its own equation: 3.2 √35 (ρ0/ρ)^1.5 = 23.4.
        // Its allowable l/d = N × K × F1 × F2 × F3 then leaves out K = 1.5 too: with it, 22.3 × 1.5 × 0.88 × 0.95 × 1.37 = 38.4, over
        // the 29.8 the span has, so the book's conclusion (OK) stands. Lapin's function gives N × K.
        var rho = 3783e-6 / (2.0 * 0.252 + (4.32 - 2.0) * 0.1);
        Assert.Equal(0.0051399, rho, 7);
        Assert.Equal(22.325, ConcreteDesign.SpanDepth(rho, 0, 35, 1.0), 3);
        Assert.Equal(33.487, ConcreteDesign.SpanDepth(rho, 0, 35, 1.5), 3);
        var rho0 = Math.Sqrt(35) * 1e-3;
        var droppedMinusOne = 11 + 1.5 * Math.Sqrt(35) * rho0 / rho + 3.2 * Math.Sqrt(35) * Math.Pow(rho0 / rho, 1.5);
        Assert.InRange(droppedMinusOne, 44.5, 44.9);
        Assert.Equal(38.4, ConcreteDesign.SpanDepth(rho, 0, 35, 1.5) * 0.88 * 0.95 * 1.37, 1);
        // The member's reading of the same span: the web 2000 × 300 mm under the 393.2 kN·m moment, on the 4100 mm flange, d = 300 − 25
        // − 10 − 25/2 = 252.5 mm (the book rounds it to 252), K = 1.5 for an interior span (Table 7.4N). The check takes ρ on the
        // web alone, 3729/(2000 × 252.5) = 0.738 % (over ρ0, so eq. 7.16b), where the book's ρ is over the T-section's concrete. F1 is 1:
        // beff/bw = 4.1/2.0 = 2.05 is under the 3 of EN 1992-1-1's 7.4.2(2), where the book's UK annex interpolates 0.88; F2 is 1 as
        // no partitions are given and F3 is 1 as no bars or quasi-permanent forces are. So the limit is 27.2 against the span's
        // L/d = 29.7, and the row reads 1.09 where the book passes.
        var c = C35Uk with { Cover = 0.025, Stirrup = 0.010, Bar = 0.025 };
        var member = new ConcreteMember(2.0, 0.3, 7.5, false, c, 7.5, 7.5, 1.5, "interior span") { Beff = 4.1 };
        var sagging = Set(7.5, x => 393.2 * 4 * x * (7.5 - x) / (7.5 * 7.5), x => 393.2 * 4 * (7.5 - 2 * x) / (7.5 * 7.5));
        var (checks, need) = ConcreteMembers.Check(member, [sagging]);
        var deflection = Get(checks, "concrete.deflection");
        Assert.Equal(3728.84, need.Bottom * 1e6, 2);
        Assert.Equal(0.73838, V(deflection, "ρ"), 5);
        Assert.Equal(27.165, V(deflection, "limit"), 3);
        Assert.Equal(1.0, V(deflection, "F1"), 9);
        Assert.Equal(7.5 / 0.2525, V(deflection, "L/d"), 9);
        Assert.Equal(1.0934, deflection.Utilisation, 4);
    }

    [Fact]
    public void Clause_6_1_the_CCIP_wide_T_beam_hogging_bars_at_0_3_l_in_span_BC()
    {
        // §4.3.7c, printed pages 127-128: where the top bars may be curtailed, MEd = 216.9 kN·m at 0.3 l from BC, on the web: bw =
        // 2000 mm, d = 226 mm. K = 216.9/(2.0 × 0.226² × 35 000) = 0.0607 and z = 214 mm in the book. Its As = 2948 mm² does not follow
        // from its own numbers, 216.9 × 10⁶/(434.8 × 214) = 2331 mm²; Lapin's block gives z = 213.2 mm and As = 2340 mm², 0.4 % more
        // than that quotient. The book then uses 12 H20 T (3768 mm²) to suit its links, and the curtailment at 0.3 l + al =
        // 2518, say 2600 mm from the support's centreline is not one of Lapin's checks.
        Assert.Equal(2331, 216.9e6 / (434.8 * 214), 0);
        var (area, as2, k, z) = ConcreteDesign.Bending(216.9, 2.0, 0.226, 0.05, C35Uk);
        Assert.Equal(0.060666, k, 6);
        Assert.Equal(0.213175, z, 6);
        Assert.Equal(2340.19, area * 1e6, 2);
        Assert.Equal(0, as2);
        // With the Código Estructural's αcc = 1.00 (p. 98313), 2318 mm².
        Assert.Equal(2318.16, ConcreteDesign.Bending(216.9, 2.0, 0.226, 0.05, C35).As * 1e6, 2);
    }

    [Fact]
    public void Clause_6_1_the_CCIP_wide_T_beam_hogging_bars_at_the_face_of_support_C()
    {
        // §4.3.8, printed page 128: at the centreline M = 516.0 kN·m; at the face MEd = 516.0 − 0.2 × 462.6 + 0.2² × 128.5/2 = 426.0
        // kN·m. bw = 2000 mm, d = 226 mm as at B: K = 426.0/(2.0 × 0.226² × 35 000) = 0.119, z = 199 mm and As = 426.0 × 10⁶/(434.8 ×
        // 199) = 4923 mm², the book's, which the block's own z = 199.0 mm gives to the mm². The book takes 12 H25 T (5890 mm²) to suit
        // its links.
        var (area, as2, k, z) = ConcreteDesign.Bending(426.0, 2.0, 0.226, 0.05, C35Uk);
        Assert.Equal(0.119150, k, 6);
        Assert.Equal(0.199019, z, 6);
        Assert.Equal(4923.15, area * 1e6, 2);
        Assert.Equal(0, as2);
        // With the Código Estructural's αcc = 1.00 (p. 98313), 4813 mm².
        Assert.Equal(4812.85, ConcreteDesign.Bending(426.0, 2.0, 0.226, 0.05, C35).As * 1e6, 2);
    }

    [Fact]
    public void Clause_6_2_3_the_CCIP_wide_T_beam_links_at_support_A()
    {
        // §4.3.9a, printed pages 128-129: at d from the support's face, VEd = 394.6 − (0.400/2 + 0.252) × 128.5 = 336.5 kN (6.2.1(8); Lapin
        // reads the largest shear and has no such reduction, so the test starts at the book's). bw = 2000 mm, d = 252 mm, z = 0.9 d,
        // ν = 0.6 (1 − 35/250) = 0.516, fcd = 35/1.5 = 23.3 MPa, cot θ = 2.5 as the shear is far under the strut's capacity. The book
        // prints VRd,max = 1.0 × 2000 × 0.90 × 252 × 0.516 × 23.3/(2.5 + 0.4) = 2089.5 kN, which is the same strut with z = d; with
        // the 0.9 it prints, it carries 1883 kN, Lapin's (the remaining 0.1 % is the book's fcd of 23.3). The links: Asw/s = 336.5 ×
        // 10³/(0.9 × 252 × 434.8 × 2.5) = 1.36 mm²/mm, under ρw,min bw = 0.08 √35/500 × 2000 = 1.89 mm²/mm (the book's 1.90) of
        // 9.2.2(5), which governs, and the book uses H10 in 12 legs at 175 mm, Asw/s = 12 × 78.5/175 = 5.38 mm²/mm.
        var st = ConcreteDesign.Stirrups(336.5, 2.0, 0.252, C35);
        Assert.NotNull(st);
        var s = st!.Value;
        Assert.Equal(2.5, s.CotTheta, 9);
        Assert.Equal(1.893146, s.AswSMin * 1e3, 6);
        Assert.Equal(s.AswSMin, s.AswS, 12);
        Assert.Equal(1883.222, s.VRdMax, 3);
        Assert.Equal(2092.47, s.VRdMax / 0.9, 2);
        Assert.Equal(2089.5, 2000 * 252 * 0.516 * 23.3 / 2.9 / 1000, 1);
        // The Código Estructural stops the strut at cot θ = 2 (6.2.3(2), p. 98362): the same shear takes it, the strut carries
        // 1883 × 2.9/2.5 = 2185 kN, and the minimum links still govern.
        var es = ConcreteDesign.Stirrups(336.5, 2.0, 0.252, C35Es)!.Value;
        Assert.Equal(2.0, es.CotTheta, 9);
        Assert.Equal(2184.538, es.VRdMax, 3);
        Assert.Equal(es.AswSMin, es.AswS, 12);
    }

    [Fact]
    public void Clause_6_2_3_the_CCIP_wide_T_beam_links_provided_at_support_B()
    {
        // §4.3.9b, printed page 130: the book checks Asw/s = 5.38 mm²/mm (H10 in 12 legs at 175 mm) at B, VRd,s = 5.38 × 0.9 × 252 ×
        // 434.8 × 2.5 = 1326.3 kN against the 517.9 kN it reads there (Figure 4.19's other side, 569.1 kN, is the larger), and
        // then takes H10 in 12 legs at 150 mm, Asw/s = 12 × 78.5/150 = 6.28 mm²/mm, to meet the ribs' 900 mm centres. The member of
        // span AB, whose shear is the book's from 394.6 kN at A to −569.1 kN at B (w = 963.7/7.5 = 128.5 kN/m), carries those
        // links, d = 252.5 mm: at B the shear is over VRd,c = 414 kN, so the check asks Asw/s = 569.1 × 10³/(0.9 × 252.5 × 434.8 ×
        // 2.5) = 2.30 mm²/mm = 23.04 cm²/m, 37 % of what is provided, and reads the shear at 21 % of the strut's capacity at cot θ = 1.
        var c = C35 with { Cover = 0.025, Stirrup = 0.010, Bar = 0.025 };
        var w = (394.6 + 569.1) / 7.5;
        var member = new ConcreteMember(2.0, 0.3, 7.5, false, c, 7.5, 7.5, 1.3, "end span")
        {
            Beff = 4.507,
            ProvidedStirrups = [new StirrupZone(0, 7.5, 12 * Math.PI * 0.010 * 0.010 / 4 / 0.150)],
        };
        var (checks, need) = ConcreteMembers.Check(member, [Set(7.5, x => 394.6 * x - w * x * x / 2, x => 394.6 - w * x)]);
        var shear = Get(checks, "concrete.shear");
        Assert.Equal(569.1, V(shear, "VEd"), 6);
        Assert.Equal(414.08, V(shear, "VRd,c"), 2);
        Assert.Equal(2.5, V(shear, "cot θ"), 9);
        var provided = Get(checks, "concrete.stirrupsProvided");
        Assert.Equal(23.0395, V(provided, "Asw/s required"), 4);
        Assert.Equal(62.8319, V(provided, "Asw/s provided"), 4);
        Assert.Equal(0.36668, provided.Utilisation, 5);
        Assert.Equal(2.30395e-3, need.Stirrups, 8);
        Assert.Equal(0.2080, shear.Utilisation, 4);
        // The Código Estructural's cot θ ≤ 2 (p. 98362) asks 25 % more at B, 569.1 × 10³/(0.9 × 252.5 × 434.8 × 2) = 2.88 mm²/mm =
        // 28.80 cm²/m, which is 46 % of the links provided.
        var spanish = new ConcreteMember(2.0, 0.3, 7.5, false, C35Es with { Cover = 0.025, Stirrup = 0.010, Bar = 0.025 }, 7.5, 7.5, 1.3, "end span")
        {
            Beff = 4.507,
            ProvidedStirrups = member.ProvidedStirrups,
        };
        var (esChecks, esNeed) = ConcreteMembers.Check(spanish, [Set(7.5, x => 394.6 * x - w * x * x / 2, x => 394.6 - w * x)]);
        var esProvided = Get(esChecks, "concrete.stirrupsProvided");
        Assert.Equal(28.7993, V(esProvided, "Asw/s required"), 4);
        Assert.Equal(0.45836, esProvided.Utilisation, 5);
        Assert.Equal(2.0, V(Get(esChecks, "concrete.shear"), "cot θ"), 9);
        Assert.Equal(2.87993e-3, esNeed.Stirrups, 8);
    }

    [Fact]
    public void Clause_6_4_punching_at_the_CCIP_wide_T_beam_column_B()
    {
        // §4.3.10, printed pages 130-132: the wide shallow beam is checked for punching at its 400 mm square internal column B, VEd =
        // 569.1 + 517.9 = 1087.0 kN, β = 1.15, d = (245 + 226)/2 = 235 mm, fck 35. u0 = 1600 mm, u1 = 1600 + 2π × 2 × 235 = 4553 mm;
        // vEd = 1.15 × 1087.0 × 10³/(u d) = 3.32 MPa at u0 and 1.17 MPa at u1. vRd,c = 0.18/1.5 × k (100 ρl fck)^(1/3) with k = 1 +
        // √(200/235) = 1.92, ρly = 6874/(2000 × 226) = 0.0152 and the ρlz the book prints, 0.0036 (741/(900 × 245) is 0.0034; that
        // would give 0.67), ρl = 0.0074: 0.68 MPa, so the beam needs links. Lapin's numbers are the book's.
        var r = ConcreteDesign.Punching(0.4, 0.4, 0.235, 1087.0, 1.15, 0.0152 * 0.235, 0.0036 * 0.235, C35);
        Assert.Equal(1.6, r.U0, 9);
        Assert.Equal(4.553097, r.U1, 6);
        Assert.Equal(r.U1, ConcreteDesign.ControlPerimeter1(0.4, 0.4, 0.235), 9);
        Assert.Equal(3324.60, r.VEd0, 2);
        Assert.Equal(1168.30, r.VEd1, 2);
        Assert.Equal(1.922531, r.K, 6);
        Assert.Equal(0.0073973, r.RhoL, 7);
        Assert.Equal(682.50, r.VRdc, 2);
        // The upper limit at the column's face: Lapin's 0.4 ν fcd = 4.82 MPa, which is the Código Estructural's too (6.4.5(3),
        // p. 98380); the book's UK annex has 0.5 ν fcd = 6.02 MPa (6.4.5(3)'s note), which a profile that raises
        // ConcreteNdp.VRdMaxFactor to 0.5 gives too. Both are over the 3.32 MPa at u0.
        Assert.Equal(4816.0, r.VRdMax, 1);
        var uk = C35 with { Ndp = ConcreteNdp.RecommendedProfile with { VRdMaxFactor = 0.5 } };
        Assert.Equal(6020.0, ConcreteDesign.Punching(0.4, 0.4, 0.235, 1087.0, 1.15, 0.0152 * 0.235, 0.0036 * 0.235, uk).VRdMax, 1);
        // Links (6.4.5, 9.4.3; the Código Estructural has the same kd = 1.5 d and fywd,ef = 250 + 0.25 d, pp. 98379-98380): the
        // book puts the first perimeter at 0.4 d and 15 H10 on it at sr = 175 mm, Asw = (1.17 − 0.75 × 0.68) × 175 × 4553/(1.5 ×
        // 309) = 1135 mm², and finds uout = 1087.0 × 1.15 × 10³/(235 × 0.68) = 7826 mm, 990 mm from the column's face, in the
        // ribs, so beam shear governs. Lapin spreads its perimeters from d/2 to 1.5 d inside uout: uout 7794 mm (vRd,c is not
        // rounded to 0.68), 986 mm from the face, the last perimeter 633 mm out, four of them 172 mm apart, Asw = 1110 mm² each.
        var p = ConcreteDesign.PunchingReinforcement(0.4, 0.4, 0.235, 1087.0, 1.15, 0.0152 * 0.235, 0.0036 * 0.235, C35);
        Assert.NotNull(p);
        var links = p!;
        Assert.Equal(7.793954, links.Uout, 6);
        Assert.Equal(0.985798, (links.Uout - r.U0) / (2 * Math.PI), 6);
        Assert.Equal(0.1175, links.First, 9);
        Assert.Equal(0.633298, links.Last, 6);
        Assert.Equal(0.171933, links.Sr, 6);
        Assert.Equal(4, links.Perimeters);
        Assert.Equal(308.75, links.FywdEf, 6);
        Assert.Equal(1109.56, links.Asw * 1e6, 2);
        Assert.Equal(38.25, links.AswMin * 1e6, 2);
    }

    // ── What Lapin does not make yet (each skipped, with the book's figures) ──

    [Fact(Skip = "Gap: Lapin designs the hogging bars for the moment at the support's centreline and has no reduction to its face. The book (4.3.6 and 4.3.8, pp. 124 and 128, citing 5.3.2.2(3)) takes MEd = M − V × t/2 + w (t/2)²/2 on its 400 mm column: 657.4 − 0.2 × 517.9 + 0.2² × 128.5/2 = 556.4 kN·m at B and 516.0 − 0.2 × 462.6 + 0.2² × 128.5/2 = 426.0 kN·m at C, 15 % under the centreline's. Lapin's checks read the stations of the member's forces, so the bars at a support are those of its centreline.")]
    public void Clause_5_3_2_2_3_the_CCIP_wide_T_beam_moment_at_the_face_of_supports_B_and_C()
    {
        Assert.Equal(556.4, 657.4 - 0.2 * 517.9 + 0.2 * 0.2 * 128.5 / 2, 1);
        Assert.Equal(426.0, 516.0 - 0.2 * 462.6 + 0.2 * 0.2 * 128.5 / 2, 1);
        throw new Xunit.Sdk.XunitException("Lapin has no support-face moment reduction to compare with the book's figures above yet.");
    }

    [Fact(Skip = "Gap: Lapin designs the links for the largest shear along the member and has no reduction to d from the support's face. The book (4.3.9, p. 128) takes VEd = 394.6 − (0.400/2 + 0.252) × 128.5 = 336.5 kN at support A (6.2.1(8)), 15 % under the 394.6 kN at the support's axis, which is what Lapin's shear check reads.")]
    public void Clause_6_2_1_8_the_CCIP_wide_T_beam_shear_at_d_from_the_face_of_support_A()
    {
        Assert.Equal(336.5, 394.6 - (0.400 / 2 + 0.252) * 128.5, 1);
        Assert.True(336.5 < 0.86 * 394.6);
        throw new Xunit.Sdk.XunitException("Lapin has no reduction of the shear to d from the face to compare with the book's figures above yet.");
    }

    [Fact(Skip = "Gap: Lapin has no bar-spacing check of Table 7.3N. Its crack control is the width of 7.3.4 under the quasi-permanent combinations (the tests of Ec2CrackControlCcipTests). The book (4.3.6, p. 125) spreads the 14 H25 top bars of support B over beff = 2900 mm (l0 = 0.15 × (7500 + 7500) = 2250 mm), finds a spacing of (2900 − 2 × (25 + 10 + 25/2))/13 = 216 mm and σs = 434.8 × (6770/6874) × 0.48 × (1/0.85) = 241 MPa, and takes 250 mm from Table 7.3N for wk = 0.4 mm and σs = 240 MPa.")]
    public void Clause_7_3_3_the_CCIP_wide_T_beam_support_B_bar_spacing_against_Table_7_3N()
    {
        Assert.Equal(216.0, (2900 - 2 * (25 + 10 + 25 / 2.0)) / 13, 0);
        Assert.Equal(241.0, 434.8 * (6770.0 / 6874) * (47.8 + 0.3 * 45.8) / (1.25 * 47.8 + 1.5 * 45.8) / 0.85, 0);
        Assert.True(216 < 250);
        throw new Xunit.Sdk.XunitException("Lapin has no Table 7.3N bar-spacing check to compare with the book's figures above yet.");
    }

    [Fact(Skip = "Gap: Lapin does not curtail bars: its checks give the area a section needs, not where bars may stop. The book (4.3.7c, p. 128) stops the top bars of support B at 0.3 l + al = 0.3 × 7500 + 1.25 × 214 = 2518 mm, say 2600 mm, from the support's centreline, down to 12 H20 (9.2.1.3(2), al = z cot θ/2 at cot θ = 2.5).")]
    public void Clause_9_2_1_3_the_CCIP_wide_T_beam_top_bars_are_curtailed_at_0_3_l_plus_al()
    {
        Assert.Equal(2517.5, 0.3 * 7500 + 214 * 2.5 / 2, 1);
        Assert.True(2600 > 2518);
        throw new Xunit.Sdk.XunitException("Lapin has no bar curtailment to compare with the book's figures above yet.");
    }
}
