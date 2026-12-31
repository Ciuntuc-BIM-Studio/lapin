using Lapin.Analysis.Design;
using Lapin.Analysis.Solver;

namespace Lapin.Engine.Tests;

/// <summary>
/// Sections 5.1 and 5.2, the edge column and the perimeter column, of the CCIP's <i>Worked Examples to Eurocode 2</i> (Goodchild
/// et al., CCIP-041, The Concrete Centre, December 2009), printed pages 135-145 (the book counts ten fewer than the PDF),
/// written to BS EN 1992-1-1:2004 and its UK National Annex. Both are non-slender 300 mm square columns of C30/37 and B500: the
/// edge column of a flat slab structure takes 1620 kN with first-order moments of ±38.5 kN·m in one direction (5.1), and the
/// perimeter column of an office block takes two load cases at ground floor, 1129.6 kN with 89.6 kN·m and 1072.1 kN with 68.7
/// and 6.0 kN·m (5.2). Their columns take the UK annex's αcc = 0.85 (the charts of its Appendix C and the x-iteration of 5.2.5), so
/// the tests take <c>C30Uk</c>; the book's A, B and C of the slenderness limit are worked out from the section and the end moments,
/// where Lapin keeps the defaults 0.7, 1.1 and 0.7 (5.8.3.1(1)), so it reads both columns slender: the difference the tests record
/// and the second-order moment it adds. Where the book prints "120.5" and "1.060.5" it means 12^0.5 and 1.06^0.5, their exponents
/// set as text.
/// <para>
/// The Spanish values that bear on the block are the Código Estructural's Anejo 19 (BOE 190, 10.8.2021). It takes αcc = 1.00 for
/// a member whose permanent load is not the greater part of the total (3.1.6(1), p. 98313), which is the recommended profile's,
/// so the edge column's check is also read with it; and the defaults A = 0.7, B = 1.1 and C = 0.7 of 5.8.3.1(1) (p. 98340), which
/// are Lapin's. Its 9.5.2 and 9.5.3 (pp. 98433-98435) are the clauses the book's bars and links come from. The Código Técnico's
/// DB-SE and DB-SE-AE give actions, which both columns take as the book's own axial loads and moments, so they bear on nothing here.
/// </para>
/// <para>
/// Four things the book does are not what Lapin makes. The cover (5.2.1), the zone method of EN 1992-1-2's Annex C for the column's
/// fire resistance (5.2.2; <see cref="FireResistance"/> has the tabulated Methods A and B, whose limits the column is outside of)
/// and the links (9.5.3, 5.1.6 and 5.2.7) have no check; each has a test, skipped, that names the gap and holds the book's figures. The condition of Exp. (5.38b) that decides whether the biaxial check is needed has no
/// check either: Lapin always applies Exp. (5.39), also where the book finds biaxial bending not critical (5.2.6). Three more are
/// differences in what an existing check takes, recorded where they arise: the slenderness limit, the imperfection in the second
/// direction, which the book takes in one only, and the stress diagram of a section's moment resistance, the parabola-rectangle
/// of EN 1992-1-1 Figure 3.3 integrated exactly, where the book reads a chart (5.1.4) and a rectangular block (5.2.5).
/// </para>
/// </summary>
public class Ec2WorkedExamplesCcipColumnsATests
{
    // C30/37 under the UK annex's αcc = 0.85: the concrete the book's columns are drawn with (fcd = 17 MPa).
    static readonly ConcreteValues C30Uk = new ConcreteValues(30e6) with { AlphaCc = 0.85 };
    // 5.1.4: cnom 25 mm, H8 links and the 32 mm bar the chart is read for, d2 = 25 + 8 + 32/2 = 49 mm.
    static readonly ConcreteValues EdgeValues = C30Uk with { Cover = 0.025, Bar = 0.032, Stirrup = 0.008 };
    // 5.2.1: cnom 35 mm to the links, H8 links and H25 bars, d2 = 35 + 8 + 25/2 = 55.5 mm (the book rounds it to 55 mm, 5.2.5).
    static readonly ConcreteValues PerimeterValues = C30Uk with { Cover = 0.035, Bar = 0.025, Stirrup = 0.008 };

    // 4 no. H25, which both columns end with.
    const double FourH25 = 1964e-6;

    /// <summary>A column's forces at 21 stations from functions of x: the axial force nEd in compression (kN), Mz about the strong axis and My about the weak one (kN·m).</summary>
    static ForceSet Set(double l, double nEd, Func<double, double> mz, Func<double, double>? my = null) =>
        new("uls/test", "test", Enumerable.Range(0, 21).Select(i => l * i / 20)
            .Select(x => new Section(x, -nEd, 0, 0, 0, my?.Invoke(x) ?? 0, mz(x))).ToList(), l);

    static Check Get(List<Check> cs, string key) => cs.Single(c => c.Key == key);
    static double V(Check c, string name) => c.Values.Single(v => v.Name == name).Value;

    /// <summary>5.1: the edge column's 3.75 m clear height, l0 = 0.85 × 3750 = 3187 mm both ways, and ±38.5 kN·m in the strong direction, a double curvature.</summary>
    static (List<Check> Checks, Required Need) EdgeColumn(ConcreteValues c)
    {
        var member = new ConcreteMember(0.3, 0.3, 3.75, true, c, 3.1875, 3.1875);
        return ConcreteMembers.Check(member, [Set(3.75, 1620, x => 38.5 - 77.0 * x / 3.75)]);
    }

    /// <summary>5.2: the perimeter column's 3.325 m clear height in the E-W direction, l0 = 0.95 × 3325 = 3158 mm, and 3.0 m in the other, l0 = 0.9 × 3000 = 2700 mm; a first-order moment at one end and none at the other, the book's "conservatively M01 = 0".</summary>
    static (List<Check> Checks, Required Need) PerimeterColumn(params ForceSet[] sets)
    {
        var member = new ConcreteMember(0.3, 0.3, 3.325, true, PerimeterValues, 3.158, 2.7);
        return ConcreteMembers.Check(member, sets);
    }

    static ForceSet LoadCase1() => Set(3.325, 1129.6, x => 89.6 * (1 - x / 3.325));
    static ForceSet LoadCase2(double strongMoment = 68.7) =>
        Set(3.325, 1072.1, x => strongMoment * (1 - x / 3.325), x => 6.0 * (1 - x / 3.325));

    [Fact]
    public void Clause_5_8_3_1_the_CCIP_edge_column_is_not_slender_to_the_book_and_slender_to_Lapin()
    {
        // §5.1.1-5.1.3, printed pages 135-136: the 300 mm column, l0 = 0.85 × 3750 = 3187 mm, λ = l0/i = 3187/(300/√12) = 36.8.
        // The book's λlim = 20 A B C/√n with A = 0.7 and B = 1.1 by default, C = 1.7 − rm = 1.7 + 1 = 2.7 for the equal and
        // opposite end moments, n = NEd/(Ac fcd) = 1620/(0.09 × 17 000) = 1.06: 20 × 0.7 × 1.1 × 2.7/√1.06 = 40.4, over λ, so
        // the column is not slender and takes no second-order moment. Lapin keeps C at 0.7 (the default 5.8.3.1(1) allows where rm
        // is not known), so its λlim = 20 × 0.7 × 1.1 × 0.7/√1.06 = 10.5 is 3.9 times smaller and this column is slender: it adds
        // the nominal-curvature M2 the book's check does not, as it does at the §5.3 column of the CCIP test class.
        var (checks, need) = EdgeColumn(EdgeValues);
        var column = Get(checks, "concrete.column");
        Assert.Equal(1620, V(column, "NEd"), 6);
        Assert.Equal(36.806, V(column, "λ (strong)"), 3);
        Assert.Equal(36.8, V(column, "λ (strong)"), 1);
        var n = 1620 / (0.3 * 0.3 * 0.85 * 30e3 / 1.5);
        Assert.Equal(1.06, n, 2);
        Assert.Equal(10.476, V(column, "λlim"), 3);
        Assert.Equal(40.4, 20 * 0.7 * 1.1 * 2.7 / Math.Sqrt(1.06), 1);
        Assert.Contains("Slender", column.Note);

        // §5.1.3, printed page 136: M02 = M + ei NEd = 38.5 + 1620 × 3.187/400 = 38.5 + 12.9 = 51.4 kN·m, over e0 NEd = 0.02 × 1620
        // = 32.4, is the design moment MEd. Lapin's strong-axis moment is that 51.4 plus its M2 of 14.5 kN·m, the nominal
        // curvature of 5.8.8.3, 65.9 in all; the imperfection moment of the other axis is e0 NEd = 32.4, the book's MEdy of §5.1.5.
        Assert.Equal(51.409, V(column, "My,Ed (strong)") - V(column, "M2 (strong)"), 3);
        Assert.Equal(51.4, V(column, "My,Ed (strong)") - V(column, "M2 (strong)"), 1);
        Assert.Equal(14.484, V(column, "M2 (strong)"), 3);
        Assert.Equal(65.894, V(column, "My,Ed (strong)"), 3);
        Assert.Equal(32.4, V(column, "Mz,Ed (weak)"), 6);

        // §5.1.7, printed page 138: the book keeps 4 no. H25 (1964 mm²). Lapin's bars grow 0.1 % Ac at a time (90 mm²) until
        // Exp. (5.39) holds under its larger moments and its own moment resistance: 2160 mm², 10 % over the book's.
        Assert.Equal(2160.0, need.Total * 1e6, 1);
        Assert.Equal(1.10, need.Total / FourH25, 2);

        // The Código Estructural's αcc = 1.00 (fcd = 20 MPa) takes the same column further under its limit and asks less steel,
        // 1620 mm², under the book's 4 H25: n = 1620/(0.09 × 20 000) = 0.90 and λlim = 10.78/√0.90 = 11.4, where the UK annex's
        // 17 MPa gives 10.5.
        var (esChecks, esNeed) = EdgeColumn(EdgeValues with { AlphaCc = 1.0 });
        Assert.Equal(11.36, V(Get(esChecks, "concrete.column"), "λlim"), 2);
        Assert.Equal(1620.0, esNeed.Total * 1e6, 1);
        Assert.True(esNeed.Total < FourH25);
    }

    [Fact]
    public void Clause_6_1_the_CCIP_edge_column_chart_area_resists_8_percent_less_by_strain_compatibility()
    {
        // §5.1.4, printed pages 136-137: NEd/bh fck = 1620 × 10³/(300² × 30) = 0.60, MEd/bh² fck = 51.4 × 10⁶/(300³ × 30) = 0.063 and
        // d2/h = 49/300 = 0.163 read the book's chart (Figures C5c and C5d, interpolated) at As fyk/bh fck = 0.24:
        // As = 0.24 × 300² × 30/500 = 1296 mm². By strain compatibility, at the same section, force and cover, that area
        // resists 47.2 kN·m, 8 % under the 51.4 asked, and the area that resists exactly 51.4 lies between 1380 and 1400 mm²
        // (1393), 7.5 % over the chart's. Lapin's parabola-rectangle diagram (εc2 2.0 ‰, εcu2 3.5 ‰, n 2.0, fcd 17 MPa) is not the
        // chart's, which the book reads to two figures; the difference is recorded, not isolated.
        var mrd = ConcreteDesign.MomentResistance(1620, 0.3, 0.3, 0.049, 1296e-6, EdgeValues);
        Assert.NotNull(mrd);
        Assert.Equal(47.19, mrd!.Value, 2);
        Assert.True(mrd.Value < 51.4);
        Assert.Equal(0.063, 51.4 / (0.3 * 0.3 * 0.3 * 30e3), 3);
        Assert.True(ConcreteDesign.MomentResistance(1620, 0.3, 0.3, 0.049, 1380e-6, EdgeValues)!.Value < 51.409);
        Assert.True(ConcreteDesign.MomentResistance(1620, 0.3, 0.3, 0.049, 1400e-6, EdgeValues)!.Value > 51.409);
    }

    [Fact]
    public void Clause_5_8_9_the_CCIP_edge_column_4_H25_under_the_biaxial_check_of_Exp_5_39()
    {
        // §5.1.5, printed pages 137-138: 4 no. H25 (1964 mm²) at NEd = 1620 kN, MEdz = 38.5 and MEdy = 32.4 kN·m; MEdz/MEdy = 1.19
        // is within 0.2 and 5.0 of Exp. (5.38b), so the check is needed. NRd = Ac fcd + As fyd = 1530.0 + 853.9 = 2383.9 kN,
        // NEd/NRd = 0.68, and Exp. (5.39)'s a is 1.48 by interpolation between 1.0 at 0.1 and 1.5 at 0.7.
        var c = EdgeValues;
        Assert.Equal(1530.0, 0.3 * 0.3 * c.Fcd, 6);
        Assert.Equal(853.9, FourH25 * c.Fyd, 1);
        var nrd = 0.3 * 0.3 * c.Fcd + FourH25 * c.Fyd;
        Assert.Equal(2383.9, nrd, 1);
        Assert.Equal(0.68, 1620 / nrd, 2);
        var a = ConcreteDesign.BiaxialA(1620 / nrd);
        Assert.Equal(1.48, a, 2);

        // The book's MRdz = MRdy = 0.094 × 300³ × 30 = 76.1 kN·m is the chart's, read at As fyk/bh fck = 1964 × 500/(300² × 30) = 0.36,
        // and Exp. (5.39) sums to (38.5/76.1)^1.48 + (32.4/76.1)^1.48 = 0.36 + 0.28, the book's 0.64 of its two rounded terms.
        var chart = 0.094 * 0.3 * 0.3 * 0.3 * 30e3;
        Assert.Equal(76.1, chart, 1);
        Assert.Equal(0.36, Math.Pow(38.5 / chart, a), 2);
        Assert.Equal(0.28, Math.Pow(32.4 / chart, a), 2);
        Assert.Equal(0.645, Math.Pow(38.5 / chart, a) + Math.Pow(32.4 / chart, a), 3);

        // Lapin's MRd of the same section by strain compatibility is 74.6 kN·m, 2.0 % under the chart's: Exp. (5.39) sums to 0.67,
        // over the book's 0.64, at the book's own moments, and still under 1. (With the 4 H25's true d2 of 45.5 mm, not the 49 mm the
        // chart is read at, it would resist 76.0.)
        var mrd = ConcreteDesign.MomentResistance(1620, 0.3, 0.3, 0.049, FourH25, c);
        Assert.NotNull(mrd);
        Assert.Equal(74.62, mrd!.Value, 2);
        Assert.Equal(0.980, mrd.Value / chart, 3);
        Assert.Equal(0.665, Math.Pow(38.5 / mrd.Value, a) + Math.Pow(32.4 / mrd.Value, a), 3);
        Assert.Equal(75.96, ConcreteDesign.MomentResistance(1620, 0.3, 0.3, 0.0455, FourH25, c)!.Value, 2);
    }

    [Fact]
    public void Clause_5_8_8_2_the_CCIP_perimeter_column_is_not_slender_to_the_book_and_slender_to_Lapin()
    {
        // §5.2.3-5.2.4, printed pages 141-142, load case 1: NEd = 1129.6 kN and M02yy = 89.6 kN·m about the E-W direction, l0 =
        // 0.95 × 3325 = 3158 mm, λ = 3158/(300/√12) = 36.5. The book's λlim takes A = 0.7, B = (1 + 2w)^0.5 with w = As fyd/Ac fcd =
        // 0.56 for the 4 H25 the fire check sets (1964 mm²: 853.9/1530) = 1.46, and C = 1.7 for M01 = 0 (rm = 0), and n = NEd/
        // (Ac fcd) = 0.74: 20 × 0.7 × 1.46 × 1.7/√0.74 = 40.4, so the column is not slender. Lapin's λlim keeps B = 1.1 and C = 0.7:
        // 20 × 0.7 × 1.1 × 0.7/√0.74 = 12.5, so it is slender again.
        var c = PerimeterValues;
        var w = FourH25 * c.Fyd / (0.3 * 0.3 * c.Fcd);
        Assert.Equal(0.56, w, 2);
        Assert.Equal(1.46, Math.Sqrt(1 + 2 * 0.56), 2);
        Assert.Equal(0.74, 1129.6 / (0.3 * 0.3 * c.Fcd), 2);
        Assert.Equal(40.4, 20 * 0.7 * 1.46 * 1.7 / Math.Sqrt(0.74), 1);

        var (checks, _) = PerimeterColumn(LoadCase1());
        var column = Get(checks, "concrete.column");
        Assert.Equal(1129.6, V(column, "NEd"), 6);
        Assert.Equal(36.465, V(column, "λ (strong)"), 3);
        Assert.Equal(36.5, V(column, "λ (strong)"), 1);
        Assert.Equal(12.546, V(column, "λlim"), 3);
        Assert.Contains("Slender", column.Note);

        // §5.2.4, printed page 142: MEdy = M + ei NEd = 89.6 + (3158/400) × 1129.6 × 10⁻³ = 89.6 + 8.9 = 98.5 kN·m, over e0 NEd =
        // 0.02 × 1129.6 = 22.6, with no second-order moment. Lapin's strong-axis moment is that 98.5 plus its M2 of 16.6 (115.2 in all),
        // and the weak axis, which the book designs for 22.6 alone, takes e0 NEd as its moment too.
        Assert.Equal(98.518, V(column, "My,Ed (strong)") - V(column, "M2 (strong)"), 3);
        Assert.Equal(98.5, V(column, "My,Ed (strong)") - V(column, "M2 (strong)"), 1);
        Assert.Equal(16.646, V(column, "M2 (strong)"), 3);
        Assert.Equal(22.592, V(column, "Mz,Ed (weak)"), 3);

        // Load case 2: NEd = 1072.1 kN, M02yy = 68.7 and M02zz = 6.0 kN·m. The book takes the imperfection in the one direction that
        // is worse, so MEdy stays 68.7 and the other is 6.0 + (l0/400) NEd = 6.0 + 7.2 = 13.2, under e0 NEd = 21.4, which governs.
        // Lapin adds the imperfection both ways: 68.7 + 8.5 = 77.2 about the strong axis, which the book leaves out, and 13.2 about the
        // other, as the book has it; each then carries its M2.
        var (checks2, _) = PerimeterColumn(LoadCase2());
        var column2 = Get(checks2, "concrete.column");
        Assert.Equal(77.164, V(column2, "My,Ed (strong)") - V(column2, "M2 (strong)"), 3);
        Assert.Equal(13.237, V(column2, "Mz,Ed (weak)") - V(column2, "M2 (weak)"), 3);
        Assert.Equal(13.2, V(column2, "Mz,Ed (weak)") - V(column2, "M2 (weak)"), 1);
        Assert.Equal(21.4, 0.02 * 1072.1, 1);
    }

    [Fact]
    public void Clause_6_1_the_CCIP_perimeter_column_bars_by_the_books_iteration_of_x()
    {
        // §5.2.5, printed pages 142-144: MEd = 98.5 kN·m with NEd = 1129.6 kN, d2 = 35 + 8 + 25/2 = 55 mm, the block 0.8 x deep at
        // 0.85 × 30/1.5 = 17 MPa. At the book's x = 212 mm the compression steel takes ssc = 434.8 MPa (yielded), the tension steel
        // εst = 0.0035 (300 − 212 − 55)/212 = 0.00054, sst = 109 MPa, and the block 0.85 × 30 × 300 × 0.8 × 212/1.5 = 865.0 kN; each
        // of those follows from ConcreteValues' own λ, η, fyd and Es (the engine's resistance below no longer takes the block).
        var c = PerimeterValues;
        Assert.Equal(865.0, c.Lambda * 0.212 * 0.3 * c.Eta * c.Fcd, 1);
        Assert.Equal(434.8, c.Fyd / 1000, 1);
        Assert.Equal(109.0, 0.0035 * (0.300 - 0.212 - 0.055) / 0.212 * ConcreteValues.Es / 1000, 0);

        // With AsN/2 = 812 and AsM/2 = 816 mm² the book closes at x = 212 mm with AsN ≈ AsM ≈ 1628 mm². The engine's strain
        // compatibility at 1628 mm² and NEd = 1129.6 kN resists 94.7 kN·m, 3.9 % under the 98.5 asked, and the area that resists
        // 98.5 lies between 1740 and 1750 mm² (1742), 7.0 % over the book's: the parabola-rectangle diagram, with the bar in the
        // compression zone net of the concrete's stress, takes less of the same section than the book's block, whose compression
        // steel yields in full.
        var mrd = ConcreteDesign.MomentResistance(1129.6, 0.3, 0.3, 0.055, 1628e-6, c);
        Assert.NotNull(mrd);
        Assert.Equal(94.67, mrd!.Value, 2);
        Assert.True(mrd.Value < 98.518);
        Assert.True(ConcreteDesign.MomentResistance(1129.6, 0.3, 0.3, 0.055, 1740e-6, c)!.Value < 98.518);
        Assert.True(ConcreteDesign.MomentResistance(1129.6, 0.3, 0.3, 0.055, 1750e-6, c)!.Value > 98.518);

        // "Try 4 no. H25 (1964 mm²)": it resists 106.1 kN·m at the same force, 7.7 % over the 98.5 asked.
        Assert.Equal(106.09, ConcreteDesign.MomentResistance(1129.6, 0.3, 0.3, 0.055, FourH25, c)!.Value, 2);
    }

    [Fact]
    public void Clause_5_8_9_the_CCIP_perimeter_column_biaxial_proof_and_the_bars_Lapin_asks()
    {
        // §5.2.6, printed page 144: by inspection biaxial bending is not critical (5.8.9(3)). The book's proof assumes MRdz > 98.5 kN·m
        // and a = 1, the worst case, for load case 2: (21.4/98.5) + (68.7/98.5) = 0.22 + 0.70 = 0.91, under 1.0. The 4 H25 resist
        // 109.3 kN·m at load case 2's 1072.1 kN, over the 98.5 the proof assumes, and Exp. (5.39)'s a at NEd/NRd = 1072.1/2383.9 = 0.45
        // is 1.29 by interpolation, over the 1 the book takes, so the proof is on the safe side; with Lapin's a and MRd the sum is
        // 0.67.
        var c = PerimeterValues;
        Assert.Equal(0.91, 21.4 / 98.5 + 68.7 / 98.5, 2);
        var mrd = ConcreteDesign.MomentResistance(1072.1, 0.3, 0.3, 0.055, FourH25, c);
        Assert.NotNull(mrd);
        Assert.Equal(109.35, mrd!.Value, 2);
        Assert.True(mrd.Value > 98.5);
        var nrd = 0.3 * 0.3 * c.Fcd + FourH25 * c.Fyd;
        var a = ConcreteDesign.BiaxialA(1072.1 / nrd);
        Assert.Equal(1.29, a, 2);
        Assert.Equal(0.67, Math.Pow(21.4 / mrd.Value, a) + Math.Pow(68.7 / mrd.Value, a), 2);

        // Lapin applies Exp. (5.39) to every column, with its larger moments of the two tests above: load case 1 asks 2610 mm² (2.9 %
        // Ac), load case 2 asks 1890 mm², and the two together the larger. The book's iteration needs 1628 mm² and it keeps 4 H25
        // (1964 mm²), so Lapin asks 33 % more bars than the 4 H25 for the second-order moment and the imperfection the book leaves out.
        var (_, both) = PerimeterColumn(LoadCase1(), LoadCase2());
        var (_, first) = PerimeterColumn(LoadCase1());
        var (_, second) = PerimeterColumn(LoadCase2());
        Assert.Equal(2610.0, first.Total * 1e6, 1);
        Assert.Equal(1890.0, second.Total * 1e6, 1);
        Assert.Equal(first.Total, both.Total, 9);
        Assert.Equal(1.329, first.Total / FourH25, 3);

        // Not the book's: load case 2 with 100 kN·m in place of its 68.7 asks 2880 mm², more than load case 1, so a combination that
        // dropped the second case would give 2610 and fail here, where the book's own two cases cannot tell.
        var (_, heavierSecond) = PerimeterColumn(LoadCase2(strongMoment: 100));
        var (_, bothHeavier) = PerimeterColumn(LoadCase1(), LoadCase2(strongMoment: 100));
        Assert.Equal(2880.0, heavierSecond.Total * 1e6, 1);
        Assert.Equal(heavierSecond.Total, bothHeavier.Total, 9);
        Assert.True(bothHeavier.Total > first.Total);
    }

    const string GapFire = "Gap: EN 1992-1-2 Annex C (Tables C.1 to C.9, the zone method for the slender or eccentric columns of 5.3.3) is not in the engine. "
        + "The Código Estructural's Anejo 20 prints no Annex C (its Apéndice C says it sets no criteria for the buckling of columns in a fire), and no other "
        + "source may be copied here: the 2004 standard is CEN's copyright, and its amendment A1:2019 replaced the whole annex with other tables. The book "
        + "(5.2.2, pp. 140-141) reads the 2004 Tables C.5 and C.8 at w = 0.56, n = 0.47 and λ = 30.";

    const string GapLinks = "Gap: Lapin designs no column links beyond the shear check's Asw/s. The book (5.1.6, p. 138; 5.2.7, p. 144) takes the link diameter "
        + "from 9.5.3(1), at least 6 mm or a quarter of the largest bar, and their spacing from 9.5.3(3) and (4), 0.6 min(20 φ, b, 400 mm) "
        + "near a slab or beam; the engine neither sizes nor spaces them.";

    [Fact]
    public void Clause_4_4_1_the_CCIP_perimeter_column_nominal_cover_is_cmin_plus_the_deviation()
    {
        // §5.2.1, printed page 139: 32 mm bars with 8 mm links give cmin,b = 32 − 8 = 24 mm to the links, say 25 mm; XC1 gives cmin,dur =
        // 15 mm (BS 8500-1, given as the project's cmin,dur); cmin = 25 mm; Δcdev = 10 mm; cnom = 35 mm to the links. Lapin takes the
        // 24 mm as it is, so cmin is 24 mm and cnom 34 mm, which it specifies at the next 5 mm up, the book's 35 mm.
        var r = CoverDesign.Nominal(bar: 0.032, link: 0.008, durability: 0.015, deviation: 0.010, aggregate: 0, ConcreteNdp.RecommendedProfile);
        Assert.Equal(0.024, r.MinBond, 9);
        Assert.Equal(0.024, r.Min, 9);
        Assert.Equal(0.034, r.Nominal, 9);
        Assert.Equal(0.035, NominalCoverToLinks(bar: 0.032, link: 0.008, durability: 0.015, deviation: 0.010), 9);
    }

    [Fact]
    public void Clause_5_3_the_CCIP_perimeter_column_is_outside_Methods_A_and_B_for_its_eccentricity_in_a_fire()
    {
        // §5.2.2, printed pages 140-141, one hour: l0,fi = 0.7 × 3.325 = 2.33 m (under the 3 m of Method A) and e = M02yy/NEd =
        // 89.6 × 10⁶/(1129.6 × 10³) = 79 mm. Method A allows e up to 0.15 h = 45 mm and Method B 0.25 b = 75 mm (and 100 mm at
        // most), so neither table holds and the book turns to Annex C. The 4 H25 (1964 mm², 2.2 % of 90 000 mm²) are inside the
        // 4 % of Method A, so the eccentricity alone puts it out; λfi = 2327/(300/√12) = 26.9 is inside the 30 of Method B (the
        // book's "276" is a misprint of 2327/87 = 26.7).
        var e = FireResistance.Eccentricity(89.6, 1129.6);
        Assert.Equal(79.3, e, 1);
        Assert.False(FireResistance.MethodAValid(l0Fi: 2327, e, h: 300, steelArea: 1964, concreteArea: 300 * 300));
        Assert.True(FireResistance.MethodAValid(l0Fi: 2327, e: 40, h: 300, steelArea: 1964, concreteArea: 300 * 300));
        Assert.False(FireResistance.MethodBValid(e, b: 300, lambdaFi: FireResistance.Slenderness(2327, 300)));
        Assert.True(FireResistance.MethodBValid(e: 70, b: 300, lambdaFi: 26.9));
    }

    [Fact(Skip = GapFire)]
    public void Clause_5_3_the_CCIP_perimeter_column_fire_resistance_by_EN_1992_1_2_Annex_C()
    {
        // §5.2.2, printed pages 140-141, one hour: Annex C asks for the 4 H25 (w = 0.56, n = 0.47) at λ = 30 (the book's
        // λ of 2327/87 = 26.7 is misprinted 276) and e = 0.25 b: bmin = 228 mm and a = 35 mm (Tables C.5 and C.8 at w = 0.5 and 1.0,
        // interpolated), within the 300 mm column whose axis distance to the bars is 35 + 8 + 12.5 = 55.5 mm.
        var (bmin, axis) = FireAnnexC(w: 0.56, n: 0.47, slenderness: 30, hours: 1);
        Assert.Equal(0.228, bmin, 3);
        Assert.Equal(0.035, axis, 3);
    }

    [Fact(Skip = GapLinks)]
    public void Clause_9_5_3_the_CCIP_columns_links_are_8_mm_at_175_mm()
    {
        // §5.1.6, printed page 138, and §5.2.7, printed page 144: H25 bars take links of at least 25/4 = 6.25 mm, say 8 mm. The spacing
        // is the least of 0.6 × 20 × 25 = 300 mm, 0.6 × 300 = 180 mm and 0.6 × 400 = 240 mm, which is 180 mm: the book's "links at
        // say 175 mm cc".
        Assert.Equal(0.00625, LinkDiameterLeast(largestBar: 0.025), 9);
        Assert.Equal(0.180, LinkSpacingMost(leastBar: 0.025, smallerSide: 0.3, nearSlabOrBeam: true), 9);
    }

    /// <summary>EN 1992-1-1 4.4.1.2(3) and 4.4.1.3: cnom (m) to the links, from the bar's diameter, the link's, cmin,dur and Δcdev (m), at the next 5 mm up.</summary>
    static double NominalCoverToLinks(double bar, double link, double durability, double deviation) =>
        CoverDesign.Nominal(bar, link, durability, deviation, 0, ConcreteNdp.RecommendedProfile).Specified;

    /// <summary>EN 1992-1-2 Annex C: the least size bmin and axis distance a (m) of a column for a fire resistance in hours, by its mechanical ratio w, load ratio n and slenderness.</summary>
    static (double Bmin, double Axis) FireAnnexC(double w, double n, double slenderness, int hours) => throw Missing("EN 1992-1-2 Annex C Tables C.1 to C.9");

    /// <summary>EN 1992-1-1 9.5.3(1): the least diameter (m) of a column's links from its largest bar's.</summary>
    static double LinkDiameterLeast(double largestBar) => throw Missing("9.5.3(1)'s link diameter");

    /// <summary>EN 1992-1-1 9.5.3(3) and (4): the greatest spacing (m) of a column's links from its least bar and its smaller side, 0.6 of it near a slab or beam.</summary>
    static double LinkSpacingMost(double leastBar, double smallerSide, bool nearSlabOrBeam) => throw Missing("9.5.3(3)'s link spacing");

    static NotImplementedException Missing(string what) => new($"{what} is not in the engine.");
}
