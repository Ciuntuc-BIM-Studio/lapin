using Lapin.Analysis.Design;

namespace Lapin.Engine.Tests;

/// <summary>
/// The CCIP's punching example of an edge column with a hole beside it, §3.4.12 of <i>Worked Examples to Eurocode 2</i> (Goodchild
/// et al., CCIP-041, The Concrete Centre, December 2009), printed pages 87-89 (the book counts ten fewer pages than the PDF; its
/// last check, e, runs onto page 90), written to BS EN 1992-1-1:2004 and its UK National Annex:2005. Columns D1 and D3 are the 400 × 400
/// mm edge columns of the 300 mm flat slab of §3.4 with a 200 × 200 mm hole against the column's inner face: C30/37, d = 250 mm,
/// β = 1.4, VEd = 516.5 kN "assuming internal support". That reaction is the book's, taken as given: the combination behind it
/// is the loading examples' subject, not this block's. The column without the hole, C1 and C3 (§3.4.11, printed pages 85-86), is
/// the example this one repeats "as before": the same column and slab, whose u1 = 2771 mm is the perimeter the hole cuts, and
/// <c>DesignCheckTests.Clause_6_4_2s_edge_column_control_perimeter</c> owns it.
/// Spanish values: the Código Estructural's Anejo 19 has the clauses used here: the hole as 6.4.2(3)
/// (Figure A19.6.14, BOE page 98372), β = 1.4 at an edge column as 6.4.3(6) (Figure A19.6.21, page 98377), the strip of ρl as 6.4.4(1)
/// (page 98378), and 6.4.5(3)-(4) (pages 98379-98380). They differ from the book's UK annex in one number: the Código takes
/// vRd,max = 0.4 ν fcd, which is the engine's recommended value, where the UK annex's 6.4.5(3) note takes 0.5.
/// <para>
/// A gap, not built: the engine's punching check has no deduction for an opening (6.4.2(3), Figure 6.14: the part of the control
/// perimeter between the tangents from the column's centre to the hole is not effective). The slab's design run names a column an
/// opening comes within 2d of instead of checking it (DesignRunTests). So the two reductions the book makes are the tests' own,
/// written once in <see cref="Cut"/> and <see cref="RingAt"/>; everything the clauses do with the reduced perimeters is the engine's,
/// through <see cref="ConcreteDesign.PunchingAt"/> and <see cref="ConcreteDesign.PunchingReinforcementAt"/>. A check that takes the
/// hole from an opening's outline would replace those two and keep the assertions.
/// </para>
/// </summary>
public class Ec2WorkedExamplesCcipEdgeColumnHoleTests
{
    // C30/37 as the book's examples use it, on the recommended profile: γc 1.5, αcc 1.0 (fcd = 1.0 × 1.0 × 30/1.5 = 20 MPa, §3.4.10).
    static readonly ConcreteValues C30 = new(30e6);

    /// <summary>The book's slab: VEd = 516.5 kN, β = 1.4 (Figure 6.21N, edge column) and d = 250 mm, the mean of its 260 and 240.</summary>
    const double VEd = 516.5, Beta = 1.4, D = 0.25;

    /// <summary>The column's side across the free edge and the one along it, and the hole's width, 200 mm (m).</summary>
    const double C1 = 0.4, C2 = 0.4, Hole = 0.2;

    /// <summary>
    /// The loaded perimeter and the basic control perimeter once the hole is out, as §3.4.12 a and b work them: 200 mm off u0, and off
    /// u1 the chord x of the 2d perimeter between the tangents from the column's centre to the hole. The hole stands c1/2 = 200 mm
    /// from the centre, so by Figure 6.14's similar triangles 200/(c1/2) = x/(c1/2 + 2d), x = 200 × (200 + 500)/200 = 700 mm.
    /// </summary>
    static (double Chord, double U0, double U1) Cut
    {
        get
        {
            var (u0, u1) = ConcreteDesign.EdgePerimeters(C1, C2, D);
            var chord = Hole * (C1 / 2 + 2 * D) / (C1 / 2);
            return (chord, u0 - Hole, u1 - chord);
        }
    }

    /// <summary>
    /// The perimeter at a distance x from the column's face, §3.4.12 c: the 3 × 400 = 1200 mm of the column's faces and the arc the
    /// hole leaves of the half circle, (π − 2 atan(100/200)) x. The hole, 200 mm wide at 200 mm from the centre, takes 2 atan(100/200)
    /// = 0.927 rad (the book's 2 × 26.5°).
    /// </summary>
    static double RingAt(double x) => 3 * C1 + (Math.PI - 2 * Math.Atan(Hole / 2 / (C1 / 2))) * x;

    // The tension bars the book counts in the strip of the column's width plus 3d each side, in m²/m of the strip so the engine's
    // ρ = As/(b d) is the book's own at the d of 250 mm: ρly = 3190/(240 × 1640) = 0.0081 across the edge (8 H20 + 6 H12 in "2 × 720 +
    // 400 − 200" mm, where its 3d is 750) and ρlz = 1683/(260 × 950) = 0.0068 along it (5 H20 + 1 T12 in 400 + 750 − 200 mm).
    const double RhoAcross = 0.0081, RhoAlong = 0.0068;
    static readonly double AsAcross = 3190e-6 / 1.64, AsAlong = 1683e-6 / 0.95;

    [Fact]
    public void Clause_6_4_2_3_the_hole_takes_200_mm_off_u0_and_700_mm_off_u1_of_the_edge_columns_perimeters()
    {
        // §3.4.12 a and b, page 88: u0 = c2 + 3d = 1150 mm (under c2 + 2c1 = 1200) "allowing for hole" 1150 − 200 = 950 mm, and
        // u1 = c2 + 2c1 + π × 2d = 2771 mm "allowing for hole" 2771 − 700 = 2071 mm. The engine's edge perimeters are 1150 and
        // 2770.8 mm, so the book's 2071 is 2070.8 here, and its x = 700 mm is exact.
        var cut = Cut;
        Assert.Equal(0.7, cut.Chord, 9);
        Assert.Equal(0.95, cut.U0, 9);
        Assert.Equal(2.070796, cut.U1, 6);
        Assert.InRange(cut.U1 * 1000, 2071 - 0.5, 2071 + 0.5);
    }

    [Fact]
    public void Clause_6_4_5_3_edge_column_with_the_hole_loaded_perimeter_950_mm_is_under_the_strut_limit()
    {
        // §3.4.12 a, page 88: vEd = βVEd/(u0 d) = 1.4 × 516.5 × 10³/(950 × 250) = 3.045 MPa, where the book prints 3.06 (the same
        // inputs give 3.04: its figure is a rounding slip of 0.5 %, not a different clause). The book's vRd,max is its UK annex's
        // 0.5 ν fcd = 0.5 × 0.528 × 20 = 5.28 MPa, "∴ OK". Lapin's strut is 0.4 ν fcd = 4.224 MPa, the value the Código Estructural
        // takes too (6.4.5(3)), so the same column reads 72 % of the limit instead of 58 % and still passes.
        var r = ConcreteDesign.PunchingAt(Cut.U0, Cut.U1, D, VEd, Beta, RhoAcross * D, RhoAlong * D, C30);
        Assert.Equal(0.95, r.U0, 9);
        Assert.Equal(3044.6, r.VEd0, 1);
        Assert.InRange(r.VEd0 / 1000, 3.04, 3.06);
        Assert.Equal(4224.0, r.VRdMax, 1);
        Assert.Equal(0.7208, r.VEd0 / r.VRdMax, 4);
        Assert.True(r.VEd0 < r.VRdMax);
        // Under the book's UK limit of 5.28 MPa it reads 3.045/5.28 = 57.7 %.
        Assert.True(r.VEd0 < 5280.0);
    }

    [Fact]
    public void Clause_6_4_4_1_edge_column_with_the_hole_vRd_c_is_0_64_MPa_under_vEd_1_40_MPa_at_u1()
    {
        // §3.4.12 b, pages 88-89: vEd = βVEd/(u1 d) = 1.4 × 516.5 × 10³/(2071 × 250) = 1.40 MPa. k = 1 + √(200/250) = 1.89; ρl = √(0.0081 ×
        // 0.0068) = 0.0074; vRd,c = 0.18/1.5 × 1.89 × (100 × 0.0074 × 30)^(1/3) = 0.64 MPa, "∴ punching shear reinforcement required".
        // The book writes the exponent as 0.33 where the clause has 1/3, the cube root the engine takes: 0.6395 and not 0.636.
        var printed = ConcreteDesign.PunchingAt(Cut.U0, Cut.U1, D, VEd, Beta, RhoAcross * D, RhoAlong * D, C30);
        Assert.Equal(1396.8, printed.VEd1, 1);
        Assert.InRange(printed.VEd1 / 1000, 1.39, 1.41);
        Assert.Equal(1.894427, printed.K, 6);
        Assert.Equal(0.0074216, printed.RhoL, 7);
        Assert.Equal(639.54, printed.VRdc, 2);
        Assert.Equal(0.64, printed.VRdc / 1000, 2);
        Assert.True(printed.VEd1 > printed.VRdc);
        // vmin = 0.035 k^1.5 √fck = 0.5 MPa is under it, so the cube-root expression governs, which is the one the book evaluates.
        Assert.Equal(499.86, printed.Vmin, 2);
        Assert.True(printed.VRdc > printed.Vmin);
        // The same from the bars' areas over the strips' widths at the one d of 250 mm: ρly = 0.00778 and ρlz = 0.00709, whose geometric
        // mean 0.0074253 differs from the book's by 0.05 %, and vRd,c reads 639.64 kN/m², the same 0.64 MPa.
        var fromBars = ConcreteDesign.PunchingAt(Cut.U0, Cut.U1, D, VEd, Beta, AsAcross, AsAlong, C30);
        Assert.Equal(0.0074253, fromBars.RhoL, 7);
        Assert.Equal(639.64, fromBars.VRdc, 2);
        Assert.Equal(printed.VRdc, fromBars.VRdc, 0);
    }

    [Fact]
    public void Clause_6_4_5_4_edge_column_with_the_hole_links_stop_1_13_m_from_the_face_at_uout_4_52_m()
    {
        // §3.4.12 c, page 89: uout = βVEd/(vRd,c d) = 1.4 × 516.5 × 10³/(250 × 0.64) = 4519 mm (6.4.5(4), eq. 6.54). Lapin's vRd,c is
        // 0.6395 where the book rounds to 0.64, so its uout is 4523 mm, 0.07 % over. The perimeter reaches it at
        // x = (uout − 1200)/(π − 0.927) = 1498 mm from the face in the book, 1500.5 mm here, and the links may stop kd = 1.5 × 250 mm
        // inside it: 1123 mm in the book ("1498 − 1.5 × 250"), 1125.5 mm here. fywd,ef = 250 + 0.25d = 312.5 MPa (the book's 312).
        var links = ConcreteDesign.PunchingReinforcementAt(Cut.U0, Cut.U1, RingAt, D, VEd, Beta, RhoAcross * D, RhoAlong * D, C30);
        Assert.NotNull(links);
        var p = links!;
        Assert.Equal(4.5227, p.Uout, 4);
        Assert.InRange(p.Uout * 1000, 4519 * 0.999, 4519 * 1.001);
        Assert.Equal(1.5, C30.Ndp.PunchK, 12);
        Assert.Equal(1.5005, p.Last + C30.Ndp.PunchK * D, 4);
        Assert.Equal(1.1255, p.Last, 4);
        Assert.InRange(p.Last * 1000, 1123 - 3, 1123 + 3);
        Assert.Equal(312.5, p.FywdEf, 6);
        // The outermost ring's own length is the perimeter there, 1200 + 2.2143 × 1125.5 = 3692.3 mm.
        Assert.Equal(3.6923, p.ULast, 4);
    }

    [Fact]
    public void Clause_6_4_5_1_edge_column_with_the_hole_one_ring_of_links_takes_709_mm2_at_the_books_175_mm_spacing_against_its_712()
    {
        // §3.4.12 d, page 89: Asw = (vEd − 0.75 vRd,c) sr u1/(1.5 fywd,ef) = (1.40 − 0.75 × 0.64) × 175 × 2071/(1.5 × 312) = 712 mm² a
        // perimeter (eq. 6.52), at sr = 175 mm, with Asw,min = 0.08 √fck/fyk × sr st/1.5 = 36 mm² (eq. 9.11, st = 350 mm). The engine
        // spreads its rings evenly from d/2 to the last, 1000.5 mm in 6 steps, so its sr is 166.8 mm (under 0.75d = 187.5 mm) and
        // its 7 rings take (1396.8 − 0.75 × 639.5) × 166.8 × 2070.8/(1.5 × 312.5) = 675.6 mm² each, 36.5 mm² at least (its st is
        // 1.5d = 375 mm). Eq. 6.52 is linear in sr, so at the book's 175 mm the same stresses read 709.0 mm², 0.4 % under the book's 712
        // from its rounding of vEd and vRd,c to two figures.
        var p = ConcreteDesign.PunchingReinforcementAt(Cut.U0, Cut.U1, RingAt, D, VEd, Beta, RhoAcross * D, RhoAlong * D, C30)!;
        Assert.Equal(0.125, p.First, 9);
        Assert.Equal(0.166757, p.Sr, 6);
        Assert.Equal(7, p.Perimeters);
        Assert.Equal(675.6, p.Asw * 1e6, 1);
        Assert.Equal(36.5, p.AswMin * 1e6, 1);
        var atBooksSpacing = p.Asw * 0.175 / p.Sr * 1e6;
        Assert.Equal(709.0, atBooksSpacing, 1);
        Assert.InRange(atBooksSpacing, 712 * 0.99, 712 * 1.01);
        Assert.Equal(0.375, p.StInner, 9);
    }
}
