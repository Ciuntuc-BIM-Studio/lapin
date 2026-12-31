using System.Text.Json.Nodes;
using Lapin.Analysis.Design;
using Lapin.Analysis.Solver;

namespace Lapin.Engine.Tests;

/// <summary>
/// Section 5.4, the small perimeter column under a two-hour fire requirement, of the CCIP's <i>Worked Examples to Eurocode 2</i>
/// (Goodchild et al., CCIP-041, The Concrete Centre, December 2009), printed pages 157-165 (the book counts ten fewer than the
/// PDF): a 350 mm square C30/37 column, B500, 4.0 m from the top of its foundation to the middle of the slab, pinned at the base,
/// under NEd = 1824.1 kN with 146.1 kN·m about its z axis and 114.5 kN·m about its y axis, written to BS EN 1992-1-1:2004 and its
/// UK National Annex. The book's charts (Appendix C, Figures C4a to C4e, printed pages 206-209) and its flexure take the UK
/// annex's αcc = 0.85, so the tests that read a resistance take <c>C30Uk</c>; its fire-resistance clauses are those of
/// BS EN 1992-1-2 and its UK annex.
/// <para>
/// What the engine has for this column is its axial force with biaxial bending check (<c>ConcreteMembers.Check</c>: nominal
/// curvature, e0 and the imperfection, the parabola-rectangle moment of resistance, the exponent a of 5.39) and the design
/// strengths. The book's z axis is Lapin's strong axis (its <c>Mz</c>, with the buckling length <c>L0Y</c>), the section being
/// square, so each test says which it reads. Three things the book does are not what Lapin makes, and a test records each where
/// it arises: Lapin takes λlim with C = 0.7 where the book has C = 1.7 − rm (so it finds the column slender about y, which the
/// book does not), takes φ(∞, t0) from the project's profile (2.0 recommended) where the book reads 2.4 off Figure 3.1a, and adds
/// the nominal second-order moment M2 to the largest first-order moment along the bar, which here is the end moment, where
/// 5.8.8.2(1) takes max(M02, M0Ed + M2, M01 + 0.5 M2); it also takes the imperfection about both axes where the book takes it
/// about one (5.8.9(2)). Four things have no check at all, and a skipped test names each gap and holds the book's figures: the
/// cover from its minimum covers (5.4.1), the fire resistance (5.4.2, by Method A, Method B and Annex C), the effective length
/// from the restraint flexibilities (5.4.3, Exp. 5.15) and the column's links (5.4.10).
/// </para>
/// <para>
/// The Spanish values that bear on the block are the Código Estructural's Anejo 19 (BOE 190, 10.8.2021) and Anejo 20 (fire). It
/// takes αcc = 1.00 (3.1.6(1), p. 98313), which is the recommended profile's, so the tests that read a resistance also read the
/// section with it. Its slenderness limit has the same defaults (5.8.3.1, p. 98340: A = 0.7, B = 1.1, C = 0.7 when unknown). It
/// keeps the longitudinal steel to 4 % of the section outside the laps and 8 % at them (9.5.2(3), p. 98434) and has no relief
/// for a column without laps, which the book takes from PD 6687; so Lapin's verdict on 8 H32 is the Spanish one. Its links are 6
/// mm or a quarter of the largest bar, at most min(15 φmin, 300 mm, the smaller side) apart and 0.6 of that near a beam or slab
/// (9.5.3(1), (3) and (4), pp. 98434-98435), where the book's UK annex reads 210 mm. Its fire tables (Table A20.5.2a, pp.
/// 98523-98524, and Table A20.5.2b, pp. 98525-98526) have the same R 120 values as the book and are drawn with αcc = 1.0. The
/// CTE's DB SE and DB SE-AE are not in the PDFs at hand (the CTE PDF is its general part, Real Decreto 314/2006), so the load test
/// pins EN 1990 Table A1.1's category E (ψ0 = 1.0, ψ2 = 0.8), which Lapin takes for storage; the imposed-load reduction by storeys
/// that the book makes (αn = 0.9) is the UK annex's, and Lapin makes none.
/// </para>
/// </summary>
public class Ec2WorkedExamplesCcipPerimeterColumnTests
{
    // C30/37 under the recommended profile (γc 1.5, γs 1.15, αcc 1.0): the Código Estructural's αcc.
    static readonly ConcreteValues C30 = new(30e6);
    // The same concrete under the UK annex's αcc = 0.85, which the book's charts and flexure are drawn with.
    static readonly ConcreteValues C30Uk = C30 with { AlphaCc = 0.85 };

    // 35 mm to the 8 mm links, H32 main bars: d = 350 − 35 − 8 − 16 = 291 mm, the distance of a bar's axis from the face 59 mm.
    static ConcreteValues Bars(ConcreteValues c) => c with { Cover = 0.035, Bar = 0.032, Stirrup = 0.008 };

    const double H = 0.35, Length = 4.0;
    // The forces of page 157 (kN, kN·m): about the z axis Mz, which Lapin reads as the strong axis, and about y My, the weak axis.
    const double NEd = 1824.1, Mz = 146.1, My = 114.5;
    // The buckling lengths of pages 160 and 161 (m): l0z = 0.77 × 3850 and l0y = 0.77 × 3400, which Lapin takes as given.
    const double L0Z = 2.965, L0Y = 2.620;

    /// <summary>The column's forces over its height: pinned at the base and carrying the beam moments at the top (axial force in compression, so N &lt; 0).</summary>
    static ForceSet Forces(double n, double mz, double my) =>
        new("uls/test", "test", [new Section(0, -n, 0, 0, 0, 0, 0), new Section(Length, -n, 0, 0, 0, my, mz)], Length);

    static ConcreteMember Member(ConcreteValues c) => new(H, H, Length, true, c, L0Z, L0Y);

    static (List<Check> Checks, Required Need) Design(ConcreteValues c, double n = NEd, double mz = Mz, double my = My, double? quasiShare = null) =>
        ConcreteMembers.Check(Member(c), [Forces(n, mz, my)], quasiShare is { } q ? [Forces(n * q, mz * q, my * q)] : null);

    static Check Get(List<Check> cs, string key) => cs.Single(c => c.Key == key);
    static double V(Check c, string name) => c.Values.Single(v => v.Name == name).Value;

    /// <summary>The moment of resistance (kN·m) of the 350 mm square section at NEd with the bars' axes d2 from the faces, half the area on each.</summary>
    static double Mrd(ConcreteValues c, double asMm2, double d2) => ConcreteDesign.MomentResistance(NEd, H, H, d2, asMm2 * 1e-6, c)!.Value;

    // ── 5.4, the axial load (page 157) ──

    sealed record Combo(string Kind, Dictionary<string, double> Factors);

    static string AddCase(Fixture f, string code, string actionType, string? category = null)
    {
        var a = new JsonObject { ["name"] = code, ["code"] = code, ["actionType"] = actionType };
        if (category != null) a["category"] = category;
        return (string)f.Run("analysis.addCase", a)!["id"]!;
    }

    static void Point(Fixture f, string caseId, double kN) =>
        f.Run("analysis.addPointLoad", new JsonObject { ["storeyId"] = f.Storey, ["at"] = new JsonArray(0, 0), ["value"] = kN, ["caseId"] = caseId });

    [Fact]
    public void Section_5_4_page_157_Exp_6_10a_gives_the_columns_axial_load_once_the_imposed_load_is_reduced_by_the_annexs_alpha_n()
    {
        // §5.4, printed page 157, footnote: Gk = 562.1 kN and Qk = 789.1 kN from two storeys of storage. The book's αn = 0.9 for
        // two levels (the UK annex's reduction of imposed load on a column) and ψ0 = 1.0 for storage give γG = 1.35 and γQ = 1.50:
        // NEd = 1.35 × 562.1 + 1.5 × 0.9 × 789.1 = 758.835 + 1065.285 = 1824.12 kN, which the book prints as 1824.1. Lapin takes
        // storage as EN 1990 category E (ψ0 = 1.0), so 6.10a governs there as in the book; it makes no αn reduction, so its
        // combination of the unreduced 789.1 kN reads 1.35 × 562.1 + 1.5 × 789.1 = 1942.5 kN, 6.5 % more, unless the load is
        // entered already reduced. 6.10b with the UK ξ = 0.925 (1.2488 Gk) is less, as in the book. The book's quasi-permanent
        // moment ratio of page 162 uses ψ2 = 0.8, which is category E's.
        var f = LoadCaseTests.F();
        f.Run("analysis.setCombinationOptions", new JsonObject { ["set"] = "en", ["expression"] = "6.10ab", ["xi"] = 0.925 });
        var g = AddCase(f, "G1", "PERMANENT_G");
        var q = AddCase(f, "Q-S", "VARIABLE_Q", "E1");
        Point(f, g, 562.1);
        Point(f, q, 789.1);
        var totals = f.Session.Query("analysis.loads", [])!["cases"]!.AsArray().ToDictionary(c => (string)c!["code"]!, c => (double)c!["total"]!);
        Assert.Equal(562.1, totals["G1"], 6);
        Assert.Equal(789.1, totals["Q-S"], 6);

        var combos = f.Session.Query("analysis.combinations", [])!["combinations"]!.AsArray()
            .Select(c => new Combo((string)c!["kind"]!, c["factors"]!.AsArray().ToDictionary(x => (string)x!["code"]!, x => (double)x!["factor"]!))).ToList();
        var uls = combos.Where(c => c.Kind == "uls").ToList();
        var a = uls.Single(c => c.Factors.Count == 2 && Math.Abs(c.Factors["G1"] - 1.35) < 1e-9);
        var b = uls.Single(c => c.Factors.Count == 2 && Math.Abs(c.Factors["G1"] - 1.2488) < 1e-9);
        Assert.Equal(1.5, a.Factors["Q-S"], 9);
        Assert.Equal(1.5, b.Factors["Q-S"], 9);

        const double alphaN = 0.9;
        double Reduced(Combo c) => c.Factors["G1"] * 562.1 + c.Factors["Q-S"] * alphaN * 789.1;
        Assert.Equal(1824.12, Reduced(a), 6);
        Assert.Equal(1824.1, Reduced(a), 0.0501);
        Assert.True(Reduced(a) > Reduced(b));
        Assert.Equal(1942.485, a.Factors["G1"] * 562.1 + a.Factors["Q-S"] * 789.1, 6);

        var quasi = combos.Single(c => c.Kind == "sls-quasi");
        Assert.Equal(1.0, quasi.Factors["G1"], 9);
        Assert.Equal(0.8, quasi.Factors["Q-S"], 9);
    }

    // ── 5.4.1, the cover (pages 157-158) ──

    [Fact]
    public void Section_5_4_1_page_158_the_bars_axis_is_35_mm_cover_plus_the_link_plus_half_the_bar_from_the_face()
    {
        // §5.4.1, printed pages 157-158: cnom = 35 mm to the 8 mm links (cmin,dur 25 + Δcdev 10; the 32 mm main bars would take 42
        // mm to their own face), and §5.4.5, page 163: d = 350 − 35 − 8 − 16 = 291 mm. Lapin takes the cover the user gives and
        // reads a bar's axis at cover + link + half the bar from the face, 35 + 8 + 16 = 59 mm.
        var c = Bars(C30Uk);
        Assert.Equal(0.059, c.Edge, 9);
        Assert.Equal(0.291, H - c.Edge, 9);
    }

    [Fact]
    public void Section_5_4_1_pages_157_158_the_nominal_cover_is_the_largest_minimum_cover_plus_the_tolerance()
    {
        // §5.4.1, printed pages 157-158 (Exp. 4.1): cmin = max(cmin,b; cmin,dur) with cmin,b the bar's diameter (32 mm main bars,
        // 10 mm links assumed) and cmin,dur = 25 mm for XC3/XC4 with XF1 (BS 8500-1 Table A4's, the UK annex's, given as the
        // project's cmin,dur), Δcdev = 10 mm: cnom = 32 + 10 = 42 mm to the main bars, or 25 + 10 = 35 mm to the 8 mm links, which the
        // book takes. The Código Estructural's Table 43.4.1 gives its own cmin,dur for the class and the working life, which the
        // es profile leaves to the project (Ec2SpainGuideExposureCoverTests).
        var (min, nominal) = NominalCover(bar: 32, durability: 25, tolerance: 10);
        Assert.Equal(32, min, 6);
        Assert.Equal(42, nominal, 6);
        Assert.Equal(35, NominalCover(bar: 8, durability: 25, tolerance: 10).Nominal, 6);
    }

    // ── 5.4.2, the fire resistance (pages 158-159) ──

    [Fact]
    public void Section_5_4_2_page_158_the_fire_load_level_n_and_the_mechanical_ratio_follow_from_the_design_strengths()
    {
        // §5.4.2(b), printed page 158 (EN 1992-1-2 Exp. 5.8a): n = N0Ed,fi/(0.7 (Ac fcd + As fyd)) with N0Ed,fi = 0.7 NEd, so
        // n = NEd/(Ac fcd + As fyd); 4 H32 + 4 H25 = 5180 mm² (4.2 %). The book's fcd = 0.85 × 30/1.5 = 17 MPa gives Ac fcd = 350² ×
        // 17 = 2082.5 kN and As fyd = 5180 × 434.8 = 2252.2 kN: n = 1824.1/4334.7 = 0.421 (printed 0.42), ω = As fyd/(Ac fcd) =
        // 1.0815 (printed 1.08, then taken as 1.0, the table's upper end). The book sums them to 4332.7 kN (page 165), a slip of
        // 2 kN that leaves the ratio at 0.421. Under the Código Estructural's αcc = 1.0 (Anejo 20's tables are drawn with it, p. 98524)
        // fcd = 20 MPa and Ac fcd = 2450 kN, so n = 0.388 and ω = 0.919, which needs no capping.
        var c = Bars(C30Uk);
        double AcFcd(ConcreteValues v) => H * H * v.Fcd;
        double AsFyd(ConcreteValues v) => 5180e-6 * v.Fyd;
        Assert.Equal(17000, c.Fcd, 6);
        Assert.Equal(2082.5, AcFcd(c), 6);
        Assert.Equal(2252.17, AsFyd(c), 2);
        Assert.Equal(0.4208, NEd / (AcFcd(c) + AsFyd(c)), 4);
        Assert.Equal(1.0815, AsFyd(c) / AcFcd(c), 4);
        var es = Bars(C30);
        Assert.Equal(2450, AcFcd(es), 6);
        Assert.Equal(0.3879, NEd / (AcFcd(es) + AsFyd(es)), 4);
        Assert.Equal(0.9193, AsFyd(es) / AcFcd(es), 4);
    }

    [Fact]
    public void Section_5_4_2_a_page_158_Method_A_fails_on_the_eccentricity_and_the_column_goes_on_to_Method_B()
    {
        // §5.4.2(a), printed page 158 (EN 1992-1-2 5.3.2, Table 5.2a): R 120 on three exposed sides for a 350 mm column asks an
        // axis distance of 45 mm at μfi = 0.5 and 57 mm at μfi = 0.7, with at least 8 bars, l0,fi ≤ 3 m (2.8 m) and e = M0Ed,fi/
        // N0Ed,fi ≤ emax = 0.15 h = 52 mm. But e = 0.7 × 146.1/(0.7 × 1824.1) = 80.1 mm, over 52.5: Method A is out. The Código
        // Estructural's Table A20.5.2a (pp. 98523-98524) has the same two entries (350/45 and 350/57, "mínimo 8 barras") and limits
        // 5.3.2(2): l0,fi ≤ 3 m, e ≤ 0.15 h and As < 0.04 Ac. The book's 5180 mm² is 4.2 % of the 350 mm square, over that 4 % too,
        // which the book does not mention.
        var half = FireResistance.MethodA(120, 350, muFi: 0.5)!.Value;
        var seven = FireResistance.MethodA(120, 350, muFi: 0.7)!.Value;
        Assert.Equal(45, half.Axis, 6);
        Assert.Equal(57, seven.Axis, 6);
        Assert.True(half.MinEightBars && seven.MinEightBars);
        var e = FireResistance.Eccentricity(0.7 * 146.1, 0.7 * 1824.1);
        Assert.Equal(80.1, e, 1);
        // emax = 0.15 h = 52.5 mm is the limit itself: a column with 3 % of steel passes at 52.5 mm and fails just over it.
        const double Ac = 350 * 350, ThreePercent = 0.03 * Ac;
        Assert.True(FireResistance.MethodAValid(2800, 52.5, 350, ThreePercent, Ac));
        Assert.False(FireResistance.MethodAValid(2800, 52.6, 350, ThreePercent, Ac));
        Assert.False(FireResistance.MethodAValid(2800, e, 350, ThreePercent, Ac));
        Assert.False(FireResistance.MethodAValid(2800, 40, 350, 5180, Ac));
    }

    [Fact]
    public void Section_5_4_2_b_pages_158_159_Method_B_has_no_entry_for_a_350_mm_column_at_n_0_42_where_the_book_reads_350_48()
    {
        // §5.4.2(b), printed pages 158-159 (EN 1992-1-2 5.3.3, Table 5.2b): the table is valid for e/b ≤ 0.25 (e = 80 mm = 0.23 h) and
        // λfi = l0,fi/i ≤ 30, with l0,fi = 0.7 l = 2800 mm and i = h/3.46: λfi = 27.7. With n = 0.42 and ω = 1.0 the book reads b = 350
        // mm and an axis distance of 48 mm "interpolating", against the 43 mm + φ/2 the bars have (35 + 8 + 16 = 59 mm for the H32,
        // 35 + 8 + 12.5 = 55.5 for the H25, the book's 55 mm). The Código Estructural's Table A20.5.2b (pp. 98525-98526) at R 120 and
        // ω = 1.0 reads "250/50:400/25" at n = 0.3 and "450/45:600/30" at n = 0.5: a 350 mm column has 33.3 mm at n = 0.3 and no
        // entry at n = 0.5, where the least width is 450 mm. Interpolating the two columns' first pairs to n = 0.42 gives 370 mm with
        // 47 mm, so the book's 350 mm and 48 mm are that read loosely. Lapin reads each entry at the column's own width and does not
        // interpolate towards an entry the width is under, so it finds none: Method B does not confirm the column (the book's 55 mm
        // reading is carried by Annex C, whose tables Lapin lacks).
        Assert.Equal(27.7, FireResistance.Slenderness(0.7 * 4000, 350), 1);
        Assert.True(FireResistance.MethodBValid(e: 80.1, b: 350, lambdaFi: FireResistance.Slenderness(0.7 * 4000, 350)));
        Assert.Equal(33.33, FireResistance.MethodB(120, 350, n: 0.3, omega: 1.0)!.Value, 2);
        Assert.Equal(45, FireResistance.MethodB(120, 450, n: 0.5, omega: 1.0)!.Value, 6);
        Assert.Null(FireResistance.MethodB(120, 350, n: 0.5, omega: 1.0));
        Assert.Null(FireResistance.MethodB(120, 350, n: 0.42, omega: 1.0));
        // A 450 mm column is past the 400 mm pair at n = 0.3 (25 mm) and on the 450/45 pair at n = 0.5: 25 + 0.6 × (45 − 25) = 37 mm at n = 0.42.
        Assert.Equal(37, FireResistance.MethodB(120, 450, n: 0.42, omega: 1.0)!.Value, 6);
    }

    [Fact(Skip = GapFire)]
    public void Section_5_4_2_c_page_159_Annex_C_Table_C_8_gives_the_columns_minimum_width_and_axis_distance()
    {
        // §5.4.2(c), printed page 159 (EN 1992-1-2 Annex C, Table C.8): at ω = 1.0, e = 0.25 b, R 120 and λ = 30, interpolating
        // between n = 0.3 and n = 0.5 gives bmin = 350 mm and amin = 48 mm: the 43 mm + φ/2 of the bars is enough, and 4 H32 + 4 H25
        // with 35 mm to the 8 mm links (a = 55 mm at least) pass.
        var (bMin, aMin) = FireAnnexC(120, omega: 1.0, eOverB: 0.25, lambda: 30, n: 0.42);
        Assert.Equal(350, bMin, 6);
        Assert.Equal(48, aMin, 6);
    }

    // ── 5.4.3 and 5.4.4, the slenderness (pages 159-161) ──

    [Fact(Skip = GapEffectiveLength)]
    public void Section_5_4_3_pages_159_160_Exp_5_15_the_effective_length_from_the_restraint_flexibilities_is_77_percent_of_the_clear_height()
    {
        // §5.4.3, printed pages 159-160 (Exp. 5.15, PD 6687 2.10): about z, l = 4000 − 300/2 = 3850 mm and k1 = (Icol/lcol)/(2 Ibeam/
        // lbeam) = 3.25/(2 × 31.8) = 0.051, under the 0.1 floor, so k1 = 0.1; k2 = ∞ at the pinned base: l0z = 0.5 × 3850 × √(1 +
        // 0.1/0.55) × √(1 + ∞/(0.45 + ∞)) = 0.5 × 3850 × 1.087 × 1.414 = 0.77 × 3850 = 2965 mm: the exact product is 2959 mm, and the
        // book rounds the factor to 0.77. About y (§5.4.4, pages 160-161): l = 4000 + 150 − 750 = 3400 mm, k1 = 0.060, so 0.1 again,
        // l0y = 0.77 × 3400 = 2620 mm (2613 exact). The tolerance is the book's rounding.
        Assert.Equal(2965, EffectiveLength(3850, 0.1, double.PositiveInfinity), 10.0);
        Assert.Equal(2620, EffectiveLength(3400, 0.1, double.PositiveInfinity), 10.0);
    }

    [Fact]
    public void Section_5_4_3_and_5_4_4_pages_160_161_Lapin_reads_the_book_slenderness_ratios_and_a_limit_with_C_0_7()
    {
        // §5.4.3, printed page 160: λz = l0z/i with i = h/3.46 = 101.2 mm: 29.3 (Lapin's i = h/√12 = 101.04 mm, 29.35); §5.4.4,
        // page 161: λy = 25.9 (25.93). The limit λlim = 20 A B C/√n with A = 0.7, B = 1.1 (the first-pass defaults), n = NEd/(Ac fcd) =
        // 1824.1/2082.5 = 0.876 (the book rounds it to 0.88) and C = 1.7 − rm = 1.7 for rm = M01/M02 = 0 at the pinned end, so the
        // book's λlim = 20 × 0.7 × 1.1 × 1.7/√0.88 = 27.9: λz 29.3 over it (slender), λy 25.9 under (not slender). Lapin takes C = 0.7
        // (5.8.3.1's default when rm is not known, and the Código Estructural's, p. 98340) whatever the end moments: λlim = 20 × 0.7 ×
        // 1.1 × 0.7/√0.876 = 11.52, so the column is slender about both axes, and M2 is not zero about y as the book has it.
        var c = Bars(C30Uk);
        var check = Get(Design(c).Checks, "concrete.column");
        Assert.Equal(29.3, V(check, "λ (strong)"), 0.05);
        Assert.Equal(25.9, V(check, "λ (weak)"), 0.05);
        Assert.Equal(2.965 * Math.Sqrt(12) / H, V(check, "λ (strong)"), 9);
        Assert.Equal(2.620 * Math.Sqrt(12) / H, V(check, "λ (weak)"), 9);
        Assert.Equal(20 * 0.7 * 1.1 * 0.7 / Math.Sqrt(NEd / (H * H * c.Fcd)), V(check, "λlim"), 9);
        Assert.Equal(11.52, V(check, "λlim"), 2);
        Assert.Equal(27.9, 20 * 0.7 * 1.1 * 1.7 / Math.Sqrt(0.88), 0.05);
        Assert.True(V(check, "λ (weak)") > V(check, "λlim"));
        Assert.True(V(check, "M2 (weak)") > 0);
    }

    // ── 5.4.5 and 5.4.6, the design moments (pages 161-164) ──

    [Fact]
    public void Section_5_4_5_pages_161_163_Lapin_adds_a_second_order_moment_without_creep_to_the_largest_first_order_moment_where_the_book_keeps_M02()
    {
        // §5.4.5, printed pages 161-163, about z: M02 = Mz + ei NEd ≥ e0 NEd with ei = l0/400 = 7.41 mm, so ei NEd = 13.5 kN·m (the
        // book prints 13.4, from 13.52) and M02 = 146.1 + 13.5 = 159.6 (printed 159.5). M0Ed = 0.6 M02 + 0.4 M01 = 95.7 and M2 =
        // NEd e2 with e2 = (1/r) l0²/10, 1/r = Kv Kh fyd/(Es 0.45 d): Kv = (nu − n)/(nu − nbal) = (2.08 − 0.88)/(2.08 − 0.40) = 0.71
        // for the 5180 mm² the book assumed, Kh = 1 + β φef = 1.50, giving M2 = 28.4. MEdz = max(M02, M0Ed + M2, M01 + 0.5 M2) =
        // max(159.5, 124.1, 14.2) = 159.5 kN·m: M2 does not govern. About y (§5.4.6, pages 163-164): M02y = 114.5 + 13.4 = 127.9,
        // M2 = 0 (not slender), MEdy = 127.9; the imperfection is taken in one direction only (5.8.9(2), page 163 footnote).
        // Lapin's loop of trial steel ends at the 4 % cap, As = 4900 mm² (the next test): ω = 1.023, Kr = (2.023 − 0.876)/(2.023 −
        // 0.4) = 0.7068, 1/r = Kr εyd/(0.45 d) = 0.7068 × 0.0021739/(0.45 × 0.291) = 0.011733 m⁻¹ with Kφ = 1 (no quasi-permanent
        // combination is given, so φef cannot be worked), so M2 = 1824.1 × 0.011733
        // × 2.965²/10 = 18.8 kN·m about z and 14.7 about y (l0 = 2.62 m). Its design moments are M02 + M2: 146.1 + 13.5 + 18.8 =
        // 178.4 kN·m about z, and about y 114.5 + 11.9 + 14.7 = 141.1 (the imperfection in both directions): 12 % and 10 % over the
        // book's. That is Lapin's rule of adding M2 to the largest first-order moment along the bar, at the end here, where M2 is nil.
        var c = Bars(C30Uk);
        var check = Get(Design(c).Checks, "concrete.column");
        Assert.Equal(1824.1, V(check, "NEd"), 6);
        Assert.Equal(18.82, V(check, "M2 (strong)"), 2);
        Assert.Equal(14.69, V(check, "M2 (weak)"), 2);
        Assert.Equal(178.44, V(check, "My,Ed (strong)"), 2);
        Assert.Equal(141.14, V(check, "Mz,Ed (weak)"), 2);
        Assert.Equal(146.1 + NEd * L0Z / 400 + V(check, "M2 (strong)"), V(check, "My,Ed (strong)"), 6);
        Assert.Equal(13.52, NEd * L0Z / 400, 2);
        Assert.InRange(V(check, "My,Ed (strong)") / 159.5, 1.118, 1.120);
        Assert.InRange(V(check, "Mz,Ed (weak)") / 127.9, 1.103, 1.104);
    }

    [Fact]
    public void Section_5_4_5_page_161_the_least_design_moment_is_e0_NEd_with_e0_20_mm()
    {
        // §5.4.5, printed page 161 (6.1.4): M02 ≥ e0 NEd with e0 = 20 mm: 0.02 × 1824.1 = 36.5 kN·m (the book prints 36.7 in
        // §5.4.6, page 163, a slip). A column with no first-order moment at all is designed for it: Lapin's e0 is max(h/30, 20 mm) =
        // 20 mm for h = 350 mm (h/30 = 11.7), and with the second-order moment (M2 = 18.8) and the imperfection (13.5) still under
        // it, about both axes.
        var check = Get(Design(Bars(C30Uk), mz: 0, my: 0).Checks, "concrete.column");
        Assert.Equal(36.482, 0.02 * NEd, 6);
        Assert.Equal(36.482, V(check, "My,Ed (strong)"), 3);
        Assert.Equal(36.482, V(check, "Mz,Ed (weak)"), 3);
    }

    [Fact]
    public void Section_5_4_5_pages_162_163_the_creep_factor_Kh_is_1_50_from_beta_and_the_effective_creep_ratio()
    {
        // §5.4.5, printed pages 162-163 (5.8.8.3, Exp. 5.37): Kh = 1 + β φef with β = 0.35 + fck/200 − λ/150 = 0.35 + 0.15 − 0.195
        // = 0.305, φef = φ(∞, t0) M0Eqp/M0Ed = 2.4 × 108.1/159.5 and Kh = 1 + 0.305 × 2.4 × 0.678 = 1.50 (1.496). M0Eqp = (Gk + ψ2
        // Qk)/(γG Gk + ψ0 γQ Qk) × Mz + ei NEd; the book's ratio is 100.1/154.5 = 0.648 with Gk = 63.3 and Qk = 46.0, the loads of
        // §4.2 named the other way round (there gk = 46.0 and qk = 63.3, so 96.64/157.05 = 0.615).
        Assert.Equal(0.3047, ConcreteCreep.Beta(30, 29.3), 4);
        var phiEf = ConcreteCreep.EffectiveCreep(2.4, 108.1, 159.5);
        Assert.Equal(1.6266, phiEf, 4);
        Assert.Equal(1.496, ConcreteCreep.Kphi(30, 29.3, phiEf), 3);
    }

    [Fact]
    public void Section_5_4_5_pages_162_163_Lapins_creep_factor_from_the_quasi_permanent_combination_is_the_books_to_two_percent()
    {
        // The book's φ(∞, t0) = 2.4 is read off Figure 3.1a for 350 mm, C30/37 and t0 = 15 days (the profile's default 2.0 would
        // give a Kφ of 1.39). With it and a quasi-permanent combination the book's 100.1/154.5 = 0.648 of the design loads, Lapin
        // reads M0Eqp/M0Ed = 0.648 about each axis: its imperfection moment is also that share, ei times the quasi-permanent axial
        // force, where the book adds ei NEd, so its M0Eqp is 103.4 kN·m against the book's 108.1 and the ratio 0.648 against 0.678.
        // About z, λ = 29.35 gives β = 0.3044, φef = 2.4 × 0.648 = 1.555 and Kφ = 1.4733, the book's 1.496 less 1.5 %; about y,
        // λ = 25.93 gives β = 0.3271 and Kφ = 1.5087. With Kr = 0.7068 at the 4 % cap the second-order moment is 18.82 × 1.4733 =
        // 27.72 kN·m about z, the book's 28.4 less 2.4 % (its Kv is 0.71 for the 5180 mm² it assumed), and 14.69 × 1.5087 = 22.16
        // about y.
        var c = Bars(C30Uk with { Ndp = C30Uk.Ndp with { Creep = 2.4 } });
        var check = Get(Design(c, quasiShare: 100.1 / 154.5).Checks, "concrete.column");
        Assert.Equal(1.4733, V(check, "Kφ (strong)"), 4);
        Assert.Equal(1.5087, V(check, "Kφ (weak)"), 4);
        Assert.Equal(27.72, V(check, "M2 (strong)"), 2);
        Assert.Equal(22.16, V(check, "M2 (weak)"), 2);
        Assert.InRange(V(check, "Kφ (strong)") / 1.496, 0.984, 0.986);
        Assert.InRange(V(check, "M2 (strong)") / 28.4, 0.975, 0.977);
        // The profile's own creep coefficient, 2.0, gives β φef = 0.3044 × 2.0 × 0.648 = 0.3944: Kφ = 1.3944.
        var recommended = Get(Design(Bars(C30Uk), quasiShare: 100.1 / 154.5).Checks, "concrete.column");
        Assert.Equal(1.3944, V(recommended, "Kφ (strong)"), 4);
    }

    // ── 5.4.7 and 5.4.8, the charts and the biaxial check (pages 164-165) ──

    [Fact]
    public void Section_5_4_7_page_164_the_chart_steel_carries_the_design_moments_by_the_parabola_rectangle_diagram()
    {
        // §5.4.7, printed page 164 (Figure C4e, page 209: d2/h = 0.25, the bars concentrated in the corners, αcc = 0.85): NEd/(b h
        // fck) = 1824.1/(350² × 30) = 0.50, MEdz/(b h² fck) = 159.5/(350³ × 30) = 0.124 and the chart gives As fyk/(b h fck) = 0.50:
        // As = 0.50 × 350² × 30/500 = 3675 mm²; about y, 127.9 gives 0.10 and 0.34: 2499 mm². The chart takes the simplified rectangular
        // block (Appendix C9.3, page 206) and Lapin the parabola-rectangle diagram of 3.1.7(1), with the bars in two layers, half on
        // each face, at d2 from it: the book's d2 ≥ 35 + 8 + 16 + (350/2 − 59) × 1/4 = 88 mm (d2/h = 0.25) puts Lapin's resistance
        // at 162.9 kN·m for 3675 mm² (2 % over the 159.5 the book sizes it for) and 126.3 for 2499 mm² (1.3 % under 127.9): the chart's
        // reading is good to a percent or two. Lapin's own check puts all its steel 59 mm from the faces, the corner bars' axis, which
        // reads 194.0 kN·m for 3675 mm² and so asks less steel than the book's chart.
        var c = Bars(C30Uk);
        var d2 = 0.059 + (H / 2 - 0.059) * 0.25;
        Assert.Equal(0.088, d2, 9);
        Assert.Equal(3675, 0.50 * 350 * 350 * 30 / 500, 6);
        Assert.Equal(2499, 0.34 * 350 * 350 * 30 / 500, 6);
        Assert.InRange(Mrd(c, 3675, 0.088) / 159.5, 1.02, 1.025);
        Assert.InRange(Mrd(c, 2499, 0.088) / 127.9, 0.985, 0.99);
        // The Código Estructural's αcc = 1.0 (p. 98313) takes the same 3675 mm² to 186.7 kN·m, 17 % over the book's 159.5.
        Assert.Equal(186.69, Mrd(Bars(C30), 3675, 0.088), 1);
        Assert.Equal(193.99, Mrd(c, 3675, 0.059), 1);
    }

    [Fact]
    public void Section_5_4_8_pages_164_165_the_charts_moments_of_resistance_of_4_H32_plus_4_H25_and_of_8_H32_are_Lapins_within_a_percent()
    {
        // §5.4.8, printed pages 164-165: for 4 H32 + 4 H25 (5180 mm²) As fyk/(b h fck) = 0.70 and the chart gives MEd/(b h² fck) =
        // 0.160: MRd = 0.160 × 350³ × 30 = 205.8 kN·m. For 8 H32 (6432 mm²) 0.88 and 0.187: 240.5 kN·m (the book's check on
        // page 165 divides by 245.7, a slip: its 0.59 + 0.39 = 0.98 is what 240.5 gives). Lapin's parabola-rectangle moment of
        // resistance with the bars at the chart's d2 = 88 mm reads 207.1 and 242.2 kN·m, 0.6 % and 0.7 % over.
        var c = Bars(C30Uk);
        Assert.Equal(0.70, 5180 * 500.0 / (350 * 350 * 30), 2);
        Assert.Equal(0.88, 6432 * 500.0 / (350 * 350 * 30), 2);
        Assert.Equal(205.8, 0.160 * 350 * 350 * 350 * 30 / 1e6, 1);
        Assert.Equal(240.5, 0.187 * 350 * 350 * 350 * 30 / 1e6, 1);
        Assert.InRange(Mrd(c, 5180, 0.088) / 205.8, 1.005, 1.008);
        Assert.InRange(Mrd(c, 6432, 0.088) / 240.5, 1.006, 1.008);
        // The Código Estructural's αcc = 1.0: 227.9 and 262.7 kN·m, 11 % and 9 % more.
        Assert.Equal(227.93, Mrd(Bars(C30), 5180, 0.088), 1);
        Assert.Equal(262.68, Mrd(Bars(C30), 6432, 0.088), 1);
    }

    [Fact]
    public void Section_5_4_8_page_165_Exp_5_39_4_H32_plus_4_H25_fails_the_biaxial_check_and_8_H32_passes_by_a_hair()
    {
        // §5.4.8, printed pages 164-165 (5.8.9(4), Exp. 5.39): the exponent a is interpolated from NEd/NRd: NRd = Ac fcd + As fyd =
        // 2082.5 + 2252.2 = 4334.7 kN (the book prints 4332.7), NEd/NRd = 0.421 (0.42), a = 1.27 (1.267 by Lapin's table of 0.1 →
        // 1.0, 0.7 → 1.5, 1.0 → 2.0). (159.5/205.8)^1.27 + (114.5/205.8)^1.27 = 0.72 + 0.47 = 1.19 (1.198 unrounded): no good. With
        // Lapin's own resistance, 207.1 kN·m, 1.190: no good either. For 8 H32 the book keeps a = 1.27 and MRd = 240.5: 0.59 + 0.39 =
        // 0.98 (0.983). Strictly a follows NRd, now 4879.0 kN, NEd/NRd = 0.374 and a = 1.228: 1.006 on the chart's 240.5, 0.997 on
        // Lapin's 242.2: the section holds, by 0.3 %.
        var c = Bars(C30Uk);
        double Sum(double mrd, double a) => Math.Pow(159.5 / mrd, a) + Math.Pow(114.5 / mrd, a);
        var nrd5180 = H * H * c.Fcd + 5180e-6 * c.Fyd;
        Assert.Equal(4334.67, nrd5180, 2);
        Assert.Equal(0.4208, NEd / nrd5180, 4);
        Assert.Equal(1.2673, ConcreteDesign.BiaxialA(NEd / nrd5180), 4);
        Assert.Equal(1.27, ConcreteDesign.BiaxialA(NEd / nrd5180), 0.005);
        Assert.Equal(1.198, Sum(205.8, 1.27), 3);
        Assert.Equal(1.190, Sum(Mrd(c, 5180, 0.088), ConcreteDesign.BiaxialA(NEd / nrd5180)), 3);

        var nrd6432 = H * H * c.Fcd + 6432e-6 * c.Fyd;
        Assert.Equal(4879.02, nrd6432, 2);
        Assert.Equal(1.2282, ConcreteDesign.BiaxialA(NEd / nrd6432), 4);
        Assert.Equal(0.983, Sum(240.5, 1.27), 3);
        Assert.Equal(1.006, Sum(240.5, ConcreteDesign.BiaxialA(NEd / nrd6432)), 3);
        Assert.Equal(0.997, Sum(Mrd(c, 6432, 0.088), ConcreteDesign.BiaxialA(NEd / nrd6432)), 3);
    }

    // ── 5.4.9, the steel limit (page 165) ──

    [Fact]
    public void Section_5_4_9_page_165_Lapin_keeps_the_steel_to_4_percent_and_8_H32_at_5_25_percent_is_over_it()
    {
        // §5.4.9, printed page 165 (9.5.2(3) and its UK annex): As/Ac = 6432/350² = 5.25 % (the book prints 5.2 % from As/bd, over
        // the 4 % limit), "considered OK" if the single-lift column has no laps (PD 6687 2.19, a UK document). The Código Estructural
        // keeps 0.04 Ac outside the laps and 0.08 Ac within them (9.5.2(3), p. 98434) with no such relief, so it is Lapin's verdict
        // too: Lapin tries steel up to 0.04 Ac = 4900 mm² and finds the section too small for the forces, utilisation 1.114 with its
        // moments (M2 added, C = 0.7: it asks more than the book's 8 H32). Under αcc = 1.0 the same forces read 1.015: just over. Its
        // least steel is 0.10 NEd/fyd = 4.2 cm² (9.5.2(2), and the Código Estructural's eq. 9.12, p. 98434), over 0.002 Ac = 2.45.
        var (checks, need) = Design(Bars(C30Uk));
        var check = Get(checks, "concrete.column");
        Assert.Equal(0.0525, 6432e-6 / (H * H), 4);
        Assert.Equal(49.0, V(check, "As,max"), 6);
        Assert.Equal(0.0049, need.Total, 9);
        Assert.Equal(1.1144, check.Utilisation, 3);
        Assert.Equal(4.19543, V(check, "As,min"), 4);
        var spain = Get(Design(Bars(C30)).Checks, "concrete.column");
        Assert.Equal(1.0147, spain.Utilisation, 3);
        Assert.Equal(49.0, V(spain, "As required"), 6);
    }

    // ── 5.4.10, the links (page 165) ──

    [Fact(Skip = GapLinks)]
    public void Section_5_4_10_page_165_the_links_are_a_quarter_of_the_largest_bar_and_at_most_a_set_distance_apart()
    {
        // §5.4.10, printed page 165 (9.5.3 and the UK annex): the diameter is 32/4 = 8 mm at least; the spacing at most 0.6 × min(20
        // φmin, b, 400) = 0.6 × 350 = 210 mm, so H8 at 200 mm. The Código Estructural (9.5.3(1), (3), (4), pp. 98434-98435) has 6 mm
        // or a quarter of the largest bar (8 mm), a spacing of min(15 φmin, 300 mm, the smaller side) = min(480, 300, 350) = 300 mm
        // with φmin = 32 mm, and 0.6 of that, 180 mm, within the larger side (350 mm) above and below the beam or slab, where the
        // book's H8 at 200 mm would not hold. (Ec2SpainGuideDetailingTests holds the same gap for the guide.)
        Assert.Equal(8, ColumnLinkDiameter(32), 6);
        Assert.Equal(210, ColumnLinkSpacing(25, 350, ukAnnex: true, nearSlab: true), 6);
        Assert.Equal(300, ColumnLinkSpacing(32, 350, ukAnnex: false), 6);
        Assert.Equal(180, ColumnLinkSpacing(32, 350, ukAnnex: false, nearSlab: true), 6);
    }

    // ── The gaps ──

    const string GapFire = "Gap: EN 1992-1-2 Annex C (Table C.8, the zone method of 5.3.3 for the column's eccentricity and slenderness) is not in the engine. The Código Estructural's "
        + "Anejo 20 prints no Annex C (its Apéndice C says it sets no criteria for the buckling of columns in a fire), and no other source may be copied here: the 2004 "
        + "standard is CEN's copyright, and its amendment A1:2019 replaced the whole annex with other tables. FireResistance has Methods A and B (Tables A20.5.2a and A20.5.2b).";
    const string GapEffectiveLength = "Gap: the engine takes a column's buckling length from the user, from k L or from the structure's αcr; it does not compute Exp. (5.15)'s l0 "
        + "from the flexibilities of the restraints at the two ends (k1 and k2) of the beams meeting it.";
    const string GapLinks = "Gap: the engine designs no column links (diameter, spacing, the 0.6 reduction near slabs and at laps): it designs the stirrups' Asw/s for shear only "
        + "(Ec2SpainGuideDetailingTests names the same gap).";

    /// <summary>Exp. 4.1 with 5.4.1: cmin as the larger of the bar's diameter and the durability cover, and cnom = cmin + Δcdev, in mm.</summary>
    static (double Min, double Nominal) NominalCover(double bar, double durability, double tolerance)
    {
        var r = CoverDesign.Nominal(bar / 1000, 0, durability / 1000, tolerance / 1000, 0, ConcreteNdp.RecommendedProfile);
        return (r.Min * 1000, r.Nominal * 1000);
    }

    /// <summary>EN 1992-1-2 Annex C, Table C.8: the least width and axis distance (mm) for the R, ω, e/b, λ and n.</summary>
    static (double BMin, double AMin) FireAnnexC(int r, double omega, double eOverB, double lambda, double n) => throw Missing("Table C.8 of EN 1992-1-2");

    /// <summary>Exp. 5.15: the effective length (mm) of a braced column from its clear height and the flexibilities k1 and k2 of its end restraints.</summary>
    static double EffectiveLength(double l, double k1, double k2) => throw Missing("the effective length of 5.8.3.2(3)");

    /// <summary>9.5.3(1): the least diameter (mm) of a column's links: 6 mm or a quarter of the largest bar.</summary>
    static double ColumnLinkDiameter(double largestBar) => throw Missing("the link diameter of 9.5.3(1)");

    /// <summary>9.5.3(3) and (4): the greatest spacing (mm) of a column's links, reduced by 0.6 near a slab or beam; the UK annex's reading, min(20 φmin, b, 400), or the Código Estructural's.</summary>
    static double ColumnLinkSpacing(double smallestBar, double smallerSide, bool ukAnnex, bool nearSlab = false) => throw Missing("the link spacing of 9.5.3(3)");

    static NotImplementedException Missing(string what) => new($"{what} is not in the engine.");
}
