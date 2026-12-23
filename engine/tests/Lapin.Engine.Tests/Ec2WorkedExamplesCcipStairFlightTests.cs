using Lapin.Analysis.Design;
using Lapin.Analysis.Solver;

namespace Lapin.Engine.Tests;

/// <summary>
/// The concrete checks against the CCIP's stair flight, <i>Worked Examples to Eurocode 2</i> (Goodchild et al., CCIP-041,
/// The Concrete Centre, December 2009), §3.5, printed pages 95-96 (the book counts ten fewer pages than the PDF): a 160 mm
/// waist of C30/37 over 3.45 m, fyk 500, cnom 25 mm (XC1) with 12 mm bars, designed as a 1 m strip. Like the book's other
/// flexure (see <see cref="Ec2WorkedExamplesCcipTests"/>) it is drawn with the UK annex's αcc = 0.85, so the section's values
/// are built with that. Each test says where Lapin's number and the book's differ, and why.
/// </summary>
public class Ec2WorkedExamplesCcipStairFlightTests
{
    // §3.5.3, page 95: C30/37, fyk 500, cnom 25 mm, 12 mm bars, no links: d = 160 − 25 − 12/2 = 129 mm. The UK annex's αcc = 0.85.
    static readonly ConcreteValues C30Uk = new ConcreteValues(30e6, Cover: 0.025, Bar: 0.012, Stirrup: 0) with { AlphaCc = 0.85 };

    const double Waist = 0.160;
    const double Span = 3.45;

    // §3.5.1-3.5.2, page 95: gk = 8.20 and qk = 4.00 kN/m², MEd = (8.20 × 1.25 + 4.00 × 1.5) × 3.45²/8 = 24.2 kN·m/m.
    const double Ultimate = 8.20 * 1.25 + 4.00 * 1.5;
    const double BookMEd = 24.2;

    /// <summary>A member's forces at 21 stations from functions of x (kN, kN·m).</summary>
    static ForceSet Set(double l, Func<double, double> mz, Func<double, double> vy) =>
        new("uls/test", "test", Enumerable.Range(0, 21).Select(i => l * i / 20)
            .Select(x => new Section(x, 0, vy(x), 0, 0, 0, mz(x))).ToList(), l);

    static Check Get(List<Check> cs, string key) => cs.Single(c => c.Key == key);
    static double V(Check c, string name) => c.Values.Single(v => v.Name == name).Value;

    [Fact]
    public void Clause_6_1_the_CCIP_stair_flight_bars_from_the_blocks_own_arm()
    {
        // §3.5.3, page 95: K = 24.2 × 10⁶/(1000 × 129² × 30) = 0.048 and As = 24.2 × 10⁶/[(500/1.15) × 122] = 456 mm²/m, over
        // which the book tries H12 @ 250 (452 mm²/m) and calls it OK. Lapin takes the stress block's own arm,
        // z = d [0.5 + √(0.25 − K/(2 × 0.85/1.5))] = 0.9552 d = 123.2 mm, where the book reads z/d = 0.95 from its Table C5 and
        // z = 122 mm: 24.2/(434.78 × 0.12322) = 451.7 mm²/m, which H12 @ 250 (π × 12²/4 × 1000/250 = 452.4) covers outright
        // where the book's 456 it passes by a rounding.
        var c = C30Uk;
        var d = Waist - c.Edge;
        var (area, as2, k, z) = ConcreteDesign.Bending(BookMEd, 1.0, d, c.Edge, c);
        Assert.Equal(0.129, d, 9);
        Assert.Equal(0.048475, k, 6);
        Assert.Equal(0.123224, z, 6);
        Assert.Equal(0.95522, z / d, 5);
        Assert.Equal(451.70, area * 1e6, 2);
        Assert.Equal(0, as2);
        Assert.Equal(452.39, Math.PI * 12 * 12 / 4 * 1000 / 250, 2);
        Assert.True(area * 1e6 < Math.PI * 12 * 12 / 4 * 1000 / 250);
        // The book's ρ = 0.35 %: 451.7/(1000 × 129) = 0.3502 %.
        Assert.Equal(0.0035015, area / (1.0 * d), 7);
    }

    [Fact]
    public void Clause_6_1_a_profile_that_keeps_z_at_most_0_95_d_gives_the_CCIP_stair_flights_z_over_d_and_454_mm2()
    {
        // §3.5.3, page 95: "z/d = 0.95 (Table C5)", z = 0.95 × 129 = 122 mm, As = 456 mm²/m. The book's tables stop z at 0.95 d,
        // which Lapin applies only when a profile names it (ConcreteNdp.LeverArmMax, none by default). Under such a profile
        // z = 0.95 × 0.129 = 0.12255 m and As = 24.2/(434.78 × 0.12255) = 454.2 mm²/m: the book's 456 is that sum with z
        // truncated to 122 mm (24.2 × 10⁶/(434.78 × 122) = 456.2), 0.4 % apart, so it is the book's rounding of z, not a
        // different clause. Even so H12 @ 250 (452.4) is 0.4 % short of the capped area, where the book calls it OK.
        var capped = C30Uk with { Ndp = new ConcreteNdp("ccip-stair-z-0.95d", "Test: z ≤ 0.95 d", LeverArmMax: 0.95) };
        var d = Waist - capped.Edge;
        var (area, _, k, z) = ConcreteDesign.Bending(BookMEd, 1.0, d, capped.Edge, capped);
        Assert.Equal(0.048475, k, 6);
        Assert.Equal(0.12255, z, 6);
        Assert.Equal(0.95, z / d, 9);
        Assert.Equal(454.18, area * 1e6, 2);
        // The book's own sum with z = 122 mm.
        Assert.Equal(456.23, BookMEd / (500e3 / 1.15 * 0.122) * 1e6, 2);
        // The cap bites only above 0.95 d: the recommended profile keeps the block's 0.9552 d.
        Assert.Null(ConcreteNdp.RecommendedProfile.LeverArmMax);
        Assert.Equal(0.123224, C30Uk.LeverArm(k, d), 6);
    }

    [Fact]
    public void Clause_7_4_2_the_CCIP_stair_flight_basic_ratio_is_Table_C10_interpolated_in_the_book_and_eq_7_16a_in_Lapin()
    {
        // §3.5.4, page 96: allowable l/d = N × K × F1 × F2 × F3 = 32.7 × 1.0 × 1.0 × 1.0 × 1.0, actual l/d = 3450/129 = 26.7,
        // so OK. N is the book's Table C10 (Appendix C7, printed page 202) at ρ = 0.35 %, fck 30: the table lists 0.30 % and
        // 0.40 % (39.2 and 26.2) and the book takes the midpoint, 32.7. Table C10 is eq. 7.16a itself, which Lapin evaluates
        // at its own ρ: it gives those two rows (39.15 and 26.18), and 31.30 at 0.35 %, 4.3 % under the midpoint, as the
        // curve is convex and a straight line between two points on it reads above it.
        Assert.Equal(39.15, ConcreteDesign.SpanDepth(0.0030, 0, 30, 1.0), 2);
        Assert.Equal(26.18, ConcreteDesign.SpanDepth(0.0040, 0, 30, 1.0), 2);
        Assert.Equal(32.67, (ConcreteDesign.SpanDepth(0.0030, 0, 30, 1.0) + ConcreteDesign.SpanDepth(0.0040, 0, 30, 1.0)) / 2, 2);
        Assert.Equal(31.30, ConcreteDesign.SpanDepth(0.0035, 0, 30, 1.0), 2);
        // At the ρ the bending design gives, 0.3502 %: 31.28, and the slab, at 26.74, still passes by 14.5 %.
        var limit = ConcreteDesign.SpanDepth(0.0035015, 0, 30, 1.0);
        Assert.Equal(31.28, limit, 2);
        Assert.Equal(26.744, Span / 0.129, 3);
        Assert.Equal(0.8550, Span / 0.129 / limit, 4);
    }

    [Fact]
    public void Clause_6_1_and_7_4_2_the_CCIP_stair_flight_checked_as_a_member_under_the_books_loads()
    {
        // §3.5.1-3.5.4, pages 95-96, through the member check: the 1 m strip under (8.20 × 1.25 + 4.00 × 1.5) = 16.25 kN/m,
        // MEd = 16.25 × 3.45²/8 = 24.18 kN·m/m (the book prints 24.2). K = 0.04843, z = 0.12323 m and 451.2 mm²/m, then the
        // simply supported span/depth check: L/d = 3450/129 = 26.74 against 31.32 (7.16a at ρ = 0.350 %, K = 1.0), a
        // utilisation of 0.854 where the book's 26.7 against its 32.7 is 0.817. Both pass; Lapin takes the equation, not the table.
        var c = C30Uk;
        var member = new ConcreteMember(1.0, Waist, Span, false, c, Span, Span);
        var (checks, need) = ConcreteMembers.Check(member, [Set(Span, x => Ultimate * x * (Span - x) / 2, x => Ultimate * (Span / 2 - x))]);
        var bending = Get(checks, "concrete.bending");
        Assert.Equal(24.177, V(bending, "MEd"), 3);
        Assert.Equal(0.048428, V(bending, "K"), 6);
        Assert.Equal(0.123230, V(bending, "z"), 6);
        Assert.Equal(451.25, need.Bottom * 1e6, 2);
        var deflection = Get(checks, "concrete.deflection");
        Assert.Equal(Span / 0.129, V(deflection, "L/d"), 6);
        Assert.Equal(1.0, V(deflection, "K"), 9);
        Assert.Equal(31.32, V(deflection, "limit"), 2);
        Assert.Equal(0.8538, deflection.Utilisation, 4);
        // The book closes §3.5.3 and §3.5.4 with "OK": the bars fit under As,max and the deflection check passes. Its §3.5 has
        // no shear check, so none is asserted here.
        Assert.True(bending.Utilisation < 1);
        Assert.True(deflection.Utilisation <= 1);
    }
}
