using Lapin.Analysis.Design;
using Lapin.Analysis.Solver;

namespace Lapin.Engine.Tests;

/// <summary>
/// The concrete column check against the JRC's worked example "Eurocode 2: design of concrete buildings" (Walraven and
/// Gmainer, EUR 26566), §3.2.2.4 "Column B2", printed pages 75-83: the 500 mm square, 4 m high internal column of the flat
/// slab building, C30/37, B500, NEd = 4384 kN and MEd = 42 kN·m (the book's chapter 2 loads), bars 46 mm from the face.
/// The book takes the column's effective height from the relative flexibilities of its end springs (eq. 3.32, Table 3.2.1,
/// pages 76-79) and gets l0 = 3.1 m; Lapin has no such rule yet (the buckling length of a concrete column is k·L, the user's
/// k, or αcr's; GitHub #273), so this class gives the column the book's l0 and checks what follows from it. The book's own arithmetic has
/// slips that these tests name where they matter: λ = 22.5 where 3.46 × 3.1/0.5 is 21.45, e_i taken over 4 m instead of l0, and
/// e2 worked with l0 = 3.2 m and 0.25 d where eq. 3.38 has 0.45 d.
/// </summary>
public class Ec2WorkedExamplesJrcColumnB2Tests
{
    // The JRC's C30/37 with its bars' axis 46 mm from the face: 28 mm cover + 8 mm stirrup + 20/2 (page 82, d1/h = 0.092).
    static readonly ConcreteValues C30 = new ConcreteValues(30e6) { Cover = 0.028, Bar = 0.020, Stirrup = 0.008 };

    // Column B2: 500 mm square, 4 m between the slabs, l0 = 3.1 m about both axes (page 79).
    const double B = 0.5, Height = 4.0, L0 = 3.1, NEd = 4384, MEd = 42;

    static ConcreteMember Column(double l0 = L0) => new(B, B, Height, true, C30, l0, l0);

    /// <summary>
    /// A member's forces at 21 stations: the book's NEd as a compression (Lapin's N is negative) and the same first-order
    /// moment at both ends about the strong axis, which is the equal end moments the book's C = 0.7 stands for (page 78).
    /// </summary>
    static ForceSet Forces(double mEd = MEd, double nEd = NEd) =>
        new("uls/test", "test", Enumerable.Range(0, 21).Select(i => Height * i / 20)
            .Select(x => new Section(x, -nEd, 0, 0, 0, 0, mEd)).ToList(), Height);

    /// <summary>
    /// The quasi-permanent combination of the book's creep: it takes φef = φ(∞,t0) × 0.3/1.5 = 2 × 0.2 = 0.4 (page 81), the permanent
    /// load a fifth of the design load. The forces are linear in the loads, so each is a fifth of the design combination's.
    /// </summary>
    static ForceSet QuasiPermanent(double share = 0.2) =>
        new("slsq", "test", Enumerable.Range(0, 21).Select(i => Height * i / 20)
            .Select(x => new Section(x, -NEd * share, 0, 0, 0, 0, MEd * share)).ToList(), Height);

    static Check Get(List<Check> cs, string key) => cs.Single(c => c.Key == key);
    static double V(Check c, string name) => c.Values.Single(v => v.Name == name).Value;

    [Fact]
    public void Clause_5_8_3_1_the_JRC_column_B2_is_slender_against_the_books_limit_slenderness()
    {
        // §3.2.2.4, printed pages 78-79: n = NEd/(Ac fcd) = 4384/(0.25 × 30 000/1.5) = 0.8768, which the book rounds to 0.88, and
        // λlim = 20 A B C/√n with the defaults A = 0.7, B = 1.1 and C = 0.7: 10.78/√0.8768 = 11.51, the book's 11.5 (eq. 3.34).
        // Lapin takes the same three defaults, so its limit is the book's to the digit.
        Assert.Equal(0.8768, NEd / (0.25 * 30e3 / 1.5), 9);
        var (checks, _) = ConcreteMembers.Check(Column(), [Forces()]);
        var column = Get(checks, "concrete.column");
        Assert.Equal(11.5125, V(column, "λlim"), 4);
        // λ = l0/i with i = h/√12 = 144.3 mm: 3100/144.3 = 21.48 about either axis of the square section. The book prints 22.5,
        // but its own 3.46 × 3.1/0.5 is 21.45: either way λ is far over λlim and second order effects are to be taken.
        Assert.Equal(21.4774, V(column, "λ (strong)"), 4);
        Assert.Equal(21.4774, V(column, "λ (weak)"), 4);
        Assert.True(V(column, "λ (strong)") > V(column, "λlim"));
        Assert.Contains("Slender", column.Note);
    }

    [Fact]
    public void Clause_5_8_8_the_JRC_column_B2_second_order_moment_by_nominal_curvature_differs_from_the_books_sum()
    {
        // §3.2.2.4, printed pages 80-82: the book adds three eccentricities, Mtot = NEd (e0 + ei + e2) (eq. 3.35) =
        // 4384 × (25 + 10 + 14) mm = 214.8 kN·m, with e0 = b/20 = 25 mm, ei = θ0 l/2 = 0.005 × 4000/2 = 10 mm over the column's
        // 4 m, and e2 = Kφ Kr l0²/π² εyd/(0.25 d) = 1.14 × 0.62 × 3200²/π² × 2.17e-3/(0.25 × 454) = 14 mm (its arithmetic takes
        // l0 = 3.2 m and 0.25 d, where eq. 3.38 and EN 1992-1-1's 5.34 have 0.45 d).
        var (checks, _) = ConcreteMembers.Check(Column(), [Forces()], [QuasiPermanent()]);
        var column = Get(checks, "concrete.column");
        // Lapin takes 5.8.8's moment: the first-order 42 kN·m with the imperfection l0/400 = 7.75 mm (θi/2 at l0 = 3.1 m, αh = αm = 1)
        // is 42 + 4384 × 0.00775 = 75.98 kN·m, the larger end of M0e = 0.6 M02 + 0.4 M01 for equal ends, and the second-order
        // M2 = NEd Kφ Kr εyd/(0.45 d) l0²/10 adds to it. Kr = (nu − n)/(nu − nbal) with the bars' own ω = As fyd/(Ac fcd) = 0.0877
        // (the bars it ends on, the 1008 mm² of As,min), so nu = 1.0877 and Kr = 0.3067 where the book's ρ = 0.03 estimate gives
        // nu = 1.65 and Kr = 0.62; εyd = 2.174e-3 and d = 454 mm: M2 = 13.75 kN·m with Kφ = 1, an e2 of 3.1 mm against the book's 14.
        // The creep factor is the book's: Kφ = 1 + β φef (eq. 5.37) with φef = 0.4, here with Lapin's λ = 21.477 where the book's is
        // 22.1: β = 0.35 + 30/200 − 21.477/150 = 0.3568 and Kφ = 1.1427 (the book's 1.14), so M2 = 13.747 × 1.1427 = 15.709 kN·m, 14 %
        // more than without it: the gap that GitHub #272 named.
        Assert.Equal(15.709, V(column, "M2 (strong)"), 3);
        Assert.Equal(75.976 + 15.709, V(column, "My,Ed (strong)"), 3);
        Assert.Equal(1.1427, V(column, "Kφ (strong)"), 4);
        Assert.Equal(1.1427, V(column, "Kφ (weak)"), 4);
        Assert.Contains("Kφ = 1.143 = 1 + β φef with β = 0.357 and φef = φ(∞,t0) M0Eqp/M0Ed = 2 × 0.2 = 0.4", column.Note);
        // The weak axis has no moment of its own: the minimum eccentricity governs there, e0 = max(h/30, 20 mm) = 20 mm,
        // 4384 × 0.020 = 87.68 kN·m, where the book's b/20 would be 25 mm. The same M2 = 15.71 kN·m is worked there (the section
        // is square, and the quasi-permanent share of its imperfection moment is the same fifth), but with no first-order moment the
        // imperfection and M2 make 33.98 + 15.71 = 49.7 kN·m, under that minimum. So the weak axis is "only slightly smaller" than
        // the strong one, as page 82 says of the other direction.
        Assert.Equal(87.68, V(column, "Mz,Ed (weak)"), 3);
        Assert.Equal(15.709, V(column, "M2 (weak)"), 3);
        Assert.True(V(column, "Mz,Ed (weak)") < V(column, "My,Ed (strong)"));
        Assert.True(V(column, "Mz,Ed (weak)") > 0.95 * V(column, "My,Ed (strong)"));
    }

    [Fact]
    public void Clause_5_8_4_2_the_JRC_column_B2_without_a_quasi_permanent_combination_takes_Kphi_1_and_says_so()
    {
        // With no combination to read M0Eqp from, φef = φ(∞,t0) M0Eqp/M0Ed cannot be worked: the second-order moment is the one
        // with Kφ = 1 (13.747 kN·m, see the test above for the book's creep) and the note names why creep is not taken.
        var (checks, _) = ConcreteMembers.Check(Column(), [Forces()]);
        var column = Get(checks, "concrete.column");
        Assert.Equal(13.747, V(column, "M2 (strong)"), 3);
        Assert.Equal(75.976 + 13.747, V(column, "My,Ed (strong)"), 3);
        Assert.Equal(1.0, V(column, "Kφ (strong)"), 9);
        Assert.Contains("Kφ = 1: no quasi-permanent combination gives M0Eqp, so creep is not taken (5.8.4(2))", column.Note);
    }

    [Fact]
    public void Clause_9_5_2_the_JRC_column_B2_least_and_most_bars_are_the_books()
    {
        // §3.2.2.4, printed page 82: As,min = 0.10 NEd/fyd = 0.10 × 4384 000/(500/1.15) = 1008 mm² and As,max = 0.04 Ac =
        // 0.04 × 500² = 10 000 mm² (9.5.2(2) and (3)). Lapin's check reports the same two values.
        var (checks, need) = ConcreteMembers.Check(Column(), [Forces()]);
        var column = Get(checks, "concrete.column");
        Assert.Equal(10.0832, V(column, "As,min"), 4);
        Assert.Equal(100.0, V(column, "As,max"), 6);
        // The book reads 0.20 off its interaction diagram (Figure 3.2.35) at μ = 0.086, ν = 0.877: 2299 mm², "8φ20 = 2513 mm²".
        // Lapin's strain compatibility has the section's resistance at As,min over the 89.7 kN·m it asks of the strong axis (and the
        // 87.7 of the weak one), so the bars it needs are As,min, 1008 mm² (0.40 % of the section), under the 2300 mm² the book
        // reads: the book's moment is the sum of three eccentricities, and Lapin's is 42 % of it.
        Assert.Equal(1008.32, need.Total * 1e6, 2);
        Assert.Equal(10.0832, V(column, "As required"), 4);
        // (0.20 × 500² × 20/434.78 = 2300 mm²; 8φ20 = 8π × 10² = 2513 mm².)
    }

    [Fact]
    public void Clause_6_1_the_books_8_phi_20_of_the_JRC_column_B2_carry_the_books_design_moment_in_Lapin()
    {
        // §3.2.2.4, printed page 82: Mtot = 214.82 kN·m on the 500 mm square section at NEd = 4384 kN, μ = 214.82/(0.5³ × 20 000)
        // = 0.086 and ν = 0.877, which the book answers with 8φ20 (2513 mm², 0.2 ω) in two faces of four. Lapin's resistance is
        // worked by strain compatibility on the parabola-rectangle diagram of 3.1.7(1) (εc2 = 2 ‰, εcu2 = 3.5 ‰ for C30/37),
        // with the concrete displaced by the bars taken out. At this load the neutral axis is still inside the section,
        // x ≈ 475 mm of the 500, so the strain is εcu2 at the compressed face. The resistance is 303.43 kN·m with the 8φ20 and
        // 287.63 kN·m with the 2299 mm² the book reads, both over the book's 214.82: its bars carry its moment. With As,min alone
        // (1008 mm²) it is 189.06 kN·m, under 214.82, so the book's sum of eccentricities would need more than As,min; Lapin's own
        // 89.7 kN·m (the test above) does not. The rectangular block of 3.1.7(3) would read about 9 % more with the 8φ20 at this
        // axial load (331.7 kN·m): some 6 % from the diagram's shape near a fully compressed section and some 3 % from the
        // concrete displaced at the bars.
        const double asBook = 8 * Math.PI * 0.010 * 0.010;
        var c = C30;
        var withBook = ConcreteDesign.MomentResistance(NEd, B, B, c.Edge, asBook, c);
        var withRead = ConcreteDesign.MomentResistance(NEd, B, B, c.Edge, 2299e-6, c);
        var withMin = ConcreteDesign.MomentResistance(NEd, B, B, c.Edge, 0.10 * NEd / c.Fyd, c);
        Assert.NotNull(withBook);
        Assert.NotNull(withRead);
        Assert.NotNull(withMin);
        Assert.Equal(303.43, withBook!.Value, 2);
        Assert.Equal(287.63, withRead!.Value, 2);
        Assert.Equal(189.06, withMin!.Value, 2);
        Assert.True(withRead.Value > 214.82);
        Assert.True(withMin.Value < 214.82);
        // The strut's axial limit: the same bars give no resistance beyond NRd = (Ac − As) fcd + As Es εc2 = (0.25 − 0.002513)
        // × 20 000 + 2513 × 0.4 = 4950 + 1005 = 5955 kN, so the 4384 kN of the column is 74 % of it, and a load past it has none.
        Assert.Null(ConcreteDesign.MomentResistance(6000, B, B, c.Edge, asBook, c));
        Assert.NotNull(ConcreteDesign.MomentResistance(5900, B, B, c.Edge, asBook, c));
    }
}
