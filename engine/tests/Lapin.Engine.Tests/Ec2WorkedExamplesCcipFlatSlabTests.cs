using Lapin.Analysis.Design;
using Lapin.Analysis.Solver;

namespace Lapin.Engine.Tests;

/// <summary>
/// The CCIP's flat slab worked example, <i>Worked Examples to Eurocode 2</i> (Goodchild et al., CCIP-041, The Concrete Centre,
/// December 2009), §3.4.4 to §3.4.9, printed pages 72-82 (GitHub #120): the analysis and the design of the three grid lines of the
/// 300 mm flat slab of §3.4 (C30/37, 400 mm square columns, spans 9.6 m and 8.6 m by 6.0 m). Its §3.4.1-3.4.3 (loads, cover and
/// combination) and §3.4.10 (punching at C2, which Ec2WorkedExamplesCcipTests has) are other blocks. The book counts printed pages,
/// ten fewer than the PDF's. It is a British example (UK annex: αcc = 0.85, its z/d from Table C5, a 4.0 kN/m² office) with nothing
/// Spanish in it; the Código Estructural, DB-SE and DB-SE-AE are not sources of these values.
/// <para>
/// What exists. Every strip is a one metre wide slab section under a moment per metre, which <see cref="ConcreteDesign.Bending"/>
/// (with the UK αcc), <see cref="ConcreteDesign.MinAs"/> and the beam rows of <see cref="ConcreteMembers.Check"/> (a one metre strip is
/// a beam of b = 1 m, K = 1.2 of Table 7.4N for a flat slab) take. Those tests run, on the moments per metre the book prints.
/// </para>
/// <para>
/// What does not. The engine takes its slab moments from an analysis, so it has no coefficient method (Tables C2 and C3 of the book's
/// appendix, which presume 15 % redistribution at the supports), no effective span of 5.3.2.2(1), no apportionment of a panel's moment to column and middle strips
/// (Table I.1), no 9.4.1(2) concentration of the support steel over the column and no 9.4.2(1) transfer moment at an edge column.
/// Those tests are skipped with the gap named, to be pointed at the check when it exists; they call the stubs at the end of this
/// class, which say what each takes. The 310/σs factor on the span/depth limit (7.17) is not one of them: its test runs.
/// </para>
/// <para>
/// Where the book reads differently from the engine. Its z/d comes from Table C5 to two decimals (0.94, 0.89, 0.95) and where it
/// says "by inspection" it takes z = 0.95 d, which the stress block gives only at K = 0.054 (below it the block's own arm is larger:
/// 0.98 d at K = 0.0217). The engine's arm is the block's own unless the NDP profile caps it (<see cref="ConcreteNdp.LeverArmMax"/>, none by
/// default), so each section is asserted both ways. The book's printed slips are noted where they touch an asserted number: it
/// provides 376 mm²/m against its own 379 on grid 1 (page 79), prints 764 for 1119/1.5 = 746 (page 82) and 18.5 for 0.25 × 453.2/6.1 =
/// 18.57 (page 81).
/// </para>
/// </summary>
public class Ec2WorkedExamplesCcipFlatSlabTests
{
    // The book's first layer of bottom steel and of top steel: d = 300 − 30 − 20/2 = 260 mm (§3.4.5, page 74), H20 at cnom 30.
    static readonly ConcreteValues Layer1 = new(30e6, Cover: 0.030, Bar: 0.020, Stirrup: 0, AlphaCc: 0.85);
    // The second layer, crossing the first: d = 300 − 30 − 20 − 20/2 = 240 mm (§3.4.7, page 78). The first layer's bar stands in
    // for the link the engine's edge distance counts: Edge = cover + link + half a bar = 30 + 20 + 10 = 60 mm.
    static readonly ConcreteValues Layer2 = new(30e6, Cover: 0.030, Bar: 0.020, Stirrup: 0.020, AlphaCc: 0.85);

    // The book's "by inspection" arm, z = 0.95 d (pages 78, 81 and 82), as a profile that keeps z at most 0.95 d. Built, not registered:
    // a registered profile would join the list every project reads.
    static readonly ConcreteNdp Inspection = new("ccip-flat-slab-by-inspection", "CCIP: z ≤ 0.95 d", LeverArmMax: 0.95);
    // The UK annex's F3 ≤ 1.5 (Table NA.5 note 5), which the book's span/depth checks take; EN 1992-1-1's own 7.4.2(2) has no ceiling.
    static readonly ConcreteNdp UkAnnex = new("ccip-uk-annex", "CCIP: F3 ≤ 1.5", SteelStressFactorMax: 1.5);

    const double H = 0.300;

    /// <summary>One metre of slab in bending: (As in mm²/m, As' in mm²/m, K, z in m).</summary>
    static (double As, double As2, double K, double Z) Strip(double m, ConcreteValues c)
    {
        var (a, a2, k, z) = ConcreteDesign.Bending(m, 1.0, H - c.Edge, c.Edge, c);
        return (a * 1e6, a2 * 1e6, k, z);
    }

    static ForceSet Set(double l, Func<double, double> mz, Func<double, double> vy) =>
        new("uls/test", "test", Enumerable.Range(0, 21).Select(i => l * i / 20)
            .Select(x => new Section(x, 0, vy(x), 0, 0, 0, mz(x))).ToList(), l);

    /// <summary>A sagging moment of m at mid-span, the parabola of a load all along the span l.</summary>
    static ForceSet Sagging(double l, double m) => Set(l, x => m * 4 * x * (l - x) / (l * l), x => m * 4 * (l - 2 * x) / (l * l));

    /// <summary>A hogging moment of m all along a short length, as at a support.</summary>
    static ForceSet Hogging(double l, double m) => Set(l, _ => -m, _ => 0);

    static ConcreteMember Member(ConcreteValues c, double l) => new(1.0, H, l, false, c, l, l, c.Ndp.KOf("flat"), "flat slab");

    static Check Get(List<Check> cs, string key) => cs.Single(x => x.Key == key);
    static double V(Check c, string name) => c.Values.Single(v => v.Name == name).Value;

    [Fact]
    public void Clause_6_1_flexure_of_the_CCIP_flat_slab_strips_on_grid_C()
    {
        // §3.4.5 a), c) and d), printed pages 74-75: d = 260 mm, C30/37, fyd = 500/1.15. Sagging, both strips, MEd = 140.5 kN·m/m:
        // K = 140.5/(1.0 × 0.26² × 30 000) = 0.0693; the book reads z/d = 0.94 from Table C5 (z = 244 mm) and As = 1324 mm²/m, where
        // the stress block gives z/d = 0.9346 (z = 243.0 mm) and 1329.9, 0.4 % more: the table's rounding of z/d. The bars it tries,
        // H20 at 200 (1570 mm²/m), carry that.
        var sagging = Strip(140.5, Layer1);
        Assert.Equal(0.069280, sagging.K, 6);
        Assert.Equal(0.242994, sagging.Z, 6);
        Assert.Equal(1329.87, sagging.As, 2);
        Assert.Equal(0, sagging.As2);
        Assert.True(sagging.As < 1570);
        // Column strip, hogging, 222.3 kN·m/m: K = 0.1096 (the book's 0.109), z/d = 0.8915 (its 0.89, z = 231 mm), As = 2205.8 against
        // its 2213, 0.3 % less. K stays under the section's limit K' = 0.167, so no compression steel. H20 at 125 (2512) is tried.
        var hogging = Strip(222.3, Layer1);
        Assert.Equal(0.109615, hogging.K, 6);
        Assert.Equal(0.231793, hogging.Z, 6);
        Assert.Equal(2205.81, hogging.As, 2);
        Assert.Equal(0, hogging.As2);
        Assert.True(hogging.As < 2512);
        // Middle strip, hogging, 95.3 kN·m/m: K = 0.0470, where the book reads z/d = 0.95 (247 mm) and As = 887 (the table's 0.95 is
        // its ceiling on z/d). The block's own arm is 0.9567 d and gives 881.2; with z held at 0.95 d, as the book does, 887.4.
        var middle = Strip(95.3, Layer1);
        Assert.Equal(0.046992, middle.K, 6);
        Assert.Equal(0.248731, middle.Z, 6);
        Assert.Equal(881.23, middle.As, 2);
        var held = Strip(95.3, Layer1 with { Ndp = Inspection });
        Assert.Equal(0.247, held.Z, 9);
        Assert.Equal(887.41, held.As, 2);
        // H16 at 200 (1005 mm²/m) is tried.
        Assert.True(held.As < 1005);
    }

    [Fact]
    public void Clause_6_1_flexure_of_the_CCIP_flat_slab_strips_on_grid_1()
    {
        // §3.4.7 a), c), d) and e), printed pages 78-79: d = 240 mm (second layer). Column strip, sagging, 95.1 kN·m/m: K = 0.0550
        // (the book's 0.055), z/d = 0.9488 (its 0.95, z = 228 mm), As = 960.5 against 959. H16 at 200 (1005) is tried.
        var column = Strip(95.1, Layer2);
        Assert.Equal(0.240, H - Layer2.Edge, 9);
        Assert.Equal(0.055035, column.K, 6);
        Assert.Equal(0.227717, column.Z, 6);
        Assert.Equal(960.53, column.As, 2);
        Assert.True(column.As < 1005);
        // Column strip, hogging, 131.6 kN·m/m: K = 0.0762 (0.076), z/d = 0.9276 (0.928, z = 223 mm), As = 1359.7 against 1357.
        // H20 at 200 (1570) is tried.
        var hogging = Strip(131.6, Layer2);
        Assert.Equal(0.076157, hogging.K, 6);
        Assert.Equal(0.222613, hogging.Z, 6);
        Assert.Equal(1359.67, hogging.As, 2);
        Assert.True(hogging.As < 1570);
        // Middle strip, sagging, 37.6 kN·m/m, "by inspection, z = 228 mm" (0.95 d): 379 mm²/m. The block's own arm is 0.980 d and gives
        // 367.5; with z held at 0.95 d, 379.3. The book then provides H12 at 300 (376 mm²/m), 0.9 % under its own 379 — a slip of the
        // book's, which the engine's 379.3 confirms.
        var held = Layer2 with { Ndp = Inspection };
        Assert.Equal(367.53, Strip(37.6, Layer2).As, 2);
        Assert.Equal(379.30, Strip(37.6, held).As, 2);
        Assert.True(Strip(37.6, held).As > 376);
        // Middle strip, hogging, 18.8 kN·m/m, by inspection: 190 mm²/m in the book, 189.7 with z held, 181.9 by the block. Either is
        // under As,min (the minimum-area test below), which is what the book provides.
        Assert.Equal(181.93, Strip(18.8, Layer2).As, 2);
        Assert.Equal(189.65, Strip(18.8, held).As, 2);
    }

    [Fact]
    public void Clause_6_1_flexure_of_the_CCIP_flat_slab_strips_on_grid_2()
    {
        // §3.4.9 a) to d), printed pages 81-82: d = 240 mm. Column strip, sagging, 75.5 kN·m/m, by inspection z = 228 mm: 761 mm²/m
        // in the book. The block's own arm is 0.960 d and gives 753.8; with z held at 0.95 d, 761.6. H16 at 250 (804) is tried.
        var held = Layer2 with { Ndp = Inspection };
        Assert.Equal(753.82, Strip(75.5, Layer2).As, 2);
        Assert.Equal(761.62, Strip(75.5, held).As, 2);
        Assert.True(Strip(75.5, held).As < 804);
        // Middle strip, sagging, 37.1 kN·m/m, by inspection: 374 mm²/m in the book (362.6 by the block's arm, 374.3 with z held).
        // H10 at 200 (393) is tried.
        Assert.Equal(362.55, Strip(37.1, Layer2).As, 2);
        Assert.Equal(374.25, Strip(37.1, held).As, 2);
        // Column strip, hogging, 113.3 kN·m/m: K = 0.0656 (0.065), z/d = 0.9384 (the book prints 0.94, then z = 0.928 × 240 = 225 mm),
        // As = 1157.1 against 1158. H20 at 250 (1256) is tried.
        var hogging = Strip(113.3, Layer2);
        Assert.Equal(0.065567, hogging.K, 6);
        Assert.Equal(0.225203, hogging.Z, 6);
        Assert.Equal(1157.13, hogging.As, 2);
        Assert.True(hogging.As < 1256);
        // Middle strip, hogging, 18.5 kN·m/m, by inspection: 187 mm²/m (179.0 by the block's arm, 186.6 with z held), where As,min
        // governs and H12 at 300 (376) is tried.
        Assert.Equal(179.00, Strip(18.5, Layer2).As, 2);
        Assert.Equal(186.62, Strip(18.5, held).As, 2);
    }

    [Fact]
    public void Clause_9_3_1_1_minimum_area_of_the_CCIP_flat_slab_strips()
    {
        // §3.4.5 e) vi), printed page 76, and §3.4.7 c) and e), §3.4.9 d), pages 79 and 82: As,min = 0.26 (fctm/fyk) bt d ≥ 0.0013 bt d
        // with fctm = 0.30 × 30^0.666 = 2.89 MPa gives 390 mm²/m at d = 260 mm and 361 at d = 240 mm. Lapin takes fctm = 0.30 × 30^(2/3) =
        // 2.896 MPa (Table 3.1's own expression), 391.6 and 361.5: 0.2 % more, the exponent's rounding in the book. The 0.0013 floor is
        // under both (0.26 × 2.896/500 = 0.00151).
        Assert.Equal(391.60, ConcreteDesign.MinAs(1.0, 0.26, Layer1) * 1e6, 2);
        Assert.Equal(361.48, ConcreteDesign.MinAs(1.0, 0.24, Layer2) * 1e6, 2);
        // The member's row carries the same: the middle strip's hogging of 18.8 kN·m/m needs 182 mm²/m by bending and the top
        // steel is As,min = 361.5, which the book's H12 at 300 (376 mm²/m) covers.
        var (_, need) = ConcreteMembers.Check(Member(Layer2, 5.9), [Hogging(5.9, 18.8)]);
        Assert.Equal(361.48, need.Top * 1e6, 2);
    }

    [Fact]
    public void Clause_6_1_steel_at_the_edge_column_of_the_CCIP_flat_slab_for_the_transfer_moment()
    {
        // §3.4.5 e) iv), printed page 76: the transfer moment to the edge column Mt = 0.17 be d² fck = 275.8 kN·m with be = 800 mm
        // (the skipped test below owns that formula). K = 275.8/(0.8 × 0.26² × 30 000) = 0.1700 and the book reads z/d = 0.82
        // (z = 213 mm, Table C5's limit) for As = 275.8/(213 × 434.8) = 2978 mm². The engine's limit K' = 0.1673 (αcc 0.85, xu/d 0.45) is a
        // hair under 0.1700, so it holds z at 0.82 d and adds 46 mm² of compression steel the book does not; its tension steel is
        // 2973.9 mm², 0.1 % under the book's 2978, of which 46 balance that compression steel.
        var section = ConcreteDesign.Bending(275.8, 0.8, 0.26, Layer1.Edge, Layer1);
        Assert.Equal(0.169995, section.K, 6);
        Assert.Equal(0.2132, section.Z, 6);
        Assert.Equal(2973.86, section.As * 1e6, 2);
        Assert.Equal(46.05, section.As2 * 1e6, 2);
        // Where a 200 × 200 hole sits on the column's face be is 600 mm and the book scales pro rata: Mt = 0.75 × 275.8 = 206.85 kN·m at
        // the same K, and the steel with be, 2233 mm² in the book and 2230.4 in the engine, 0.75 of the 800 mm case.
        var hole = ConcreteDesign.Bending(0.75 * 275.8, 0.6, 0.26, Layer1.Edge, Layer1);
        Assert.Equal(0.169995, hole.K, 6);
        Assert.Equal(2230.39, hole.As * 1e6, 2);
        Assert.Equal(0.75, hole.As / section.As, 9);
    }

    [Fact]
    public void Clause_7_4_2_the_CCIP_flat_slab_on_grid_C_reads_36_5_against_the_engines_24_2()
    {
        // §3.4.5 b), printed pages 74-75: the sagging strip, ρ = 1324/(1000 × 260) = 0.51 %, fck 30, K = 1.2 (flat slab, Table 7.4N), the
        // effective span 9500 mm. The book's allowable is N × K × F1 × F2 × F3 = 20.3 × 1.2 × 1.0 × 1.0 × 1.50 = 36.5 and the actual
        // 9500/260 = 36.5, so it passes with nothing to spare. Lapin's row with no bars and no quasi-permanent moments is eq. 7.16a alone
        // (F3 = 1): with the steel it needs (1329.9 mm², ρ = 0.511 %) that is 20.13 × 1.2 = 24.15, so the same slab reads 36.54/24.15 = 1.51
        // and fails. The book's F3 (1.50, the UK annex's ceiling) takes the bars and the quasi-permanent moments, which the end of this
        // test gives the row, and the test of F3 further down checks.
        Assert.Equal(1.2, Layer1.Ndp.KFlat, 9);
        var member = Member(Layer1, 9.5);
        var (checks, need) = ConcreteMembers.Check(member, [Sagging(9.5, 140.5)]);
        Assert.Equal(1329.87, need.Bottom * 1e6, 2);
        var row = Get(checks, "concrete.deflection");
        Assert.Equal(9.5 / 0.26, V(row, "L/d"), 6);
        Assert.Equal(1.2, V(row, "K"), 9);
        Assert.Equal(0.5115, V(row, "ρ"), 4);
        Assert.Equal(24.154, V(row, "limit"), 3);
        Assert.Equal(1.5127, row.Utilisation, 4);
        // With the book's F3 of 1.50 on the engine's limit the slab is on the edge, as in the book: 36.23 for 36.54, 0.8 % over, where
        // the book's N = 20.3 (Table C10, rounded up from 20.13) puts it at 36.54.
        Assert.Equal(36.231, V(row, "limit") * 1.5, 3);
        Assert.Equal(36.54, 20.3 * 1.2 * 1.5, 2);
        // The row with the book's bars (H20 at 1570 mm²/m) and the quasi-permanent moment its σsu takes, (8.5 + 0.3 × 4.0)/16.6 of the
        // ultimate one: σsu = 434.78 × 0.58434 = 254.06 MPa, σs = 254.06 × 1329.87/1570 = 215.20, F3 = 1.4405 and the limit 34.794: the slab
        // reads 1.05 where the book's 36.5 is its own 36.5. The book's δ = 1.03 (redistribution, which Lapin does not make) would bring σs
        // to 208.9 and F3 to 1.484, and its rounding of N up to 20.3 the rest.
        var (withBars, _) = ConcreteMembers.Check(member with { SystemKey = "flat", ProvidedBottom = 1570e-6 }, [Sagging(9.5, 140.5)], [Sagging(9.5, 140.5 * 9.7 / 16.6)]);
        row = Get(withBars, "concrete.deflection");
        Assert.Equal(215.2012, V(row, "σs"), 3);
        Assert.Equal(1.44051, V(row, "F3"), 5);
        Assert.Equal(34.7942, V(row, "limit"), 3);
        Assert.Equal(1.0501, row.Utilisation, 4);
    }

    [Fact]
    public void Clause_7_4_2_the_CCIP_flat_slab_column_strip_on_grid_1_passes_both_ways()
    {
        // §3.4.7 b), printed page 78: the column strip, ρ = 959/(1000 × 240) = 0.40 %, K = 1.2, effective span 5900 mm. The book's allowable
        // is 26.2 × 1.2 × 1.24 = 39.0 over the actual 5900/240 = 24.6 (it prints 24.5), so it passes. Lapin's 7.16a alone, with its
        // 960.5 mm², reads ρ = 0.400 % and 26.2 × 1.2 = 31.40: it passes too, at 24.58/31.40 = 0.78, so the two agree on the verdict
        // where the 310/σs factor does not matter.
        var (checks, need) = ConcreteMembers.Check(Member(Layer2, 5.9), [Sagging(5.9, 95.1)]);
        Assert.Equal(960.53, need.Bottom * 1e6, 2);
        var row = Get(checks, "concrete.deflection");
        Assert.Equal(5.9 / 0.24, V(row, "L/d"), 6);
        Assert.Equal(0.4002, V(row, "ρ"), 4);
        Assert.Equal(31.398, V(row, "limit"), 3);
        Assert.Equal(0.7830, row.Utilisation, 4);
        Assert.Equal(39.0, 26.2 * 1.2 * 1.24, 0);
    }

    [Fact(Skip = GapCoefficients)]
    public void Clause_5_3_2_2_and_Table_C3_the_CCIP_flat_slab_grid_C_design_moments_by_coefficients()
    {
        // §3.4.4, printed pages 72-74: the bay of grid line C is 6.0 m wide on spans of 9600 and 8600 mm between 400 mm columns under a
        // 300 mm slab. Effective spans (5.3.2.2(1)): 9600 − 2 × 400/2 + 2 × 300/2 = 9500 and 8500 mm; 8500/9500 = 0.89, the spans differ
        // by less than 15 % of the larger, so Tables C2 and C3's coefficients apply. n = 1.25 × 8.5 + 1.5 × 4.0 = 16.6 kN/m². Two spans,
        // so the book takes Table C3's coefficients for beams and slabs: 0.090 and 0.100 in the span, 0.106 at the central support, with
        // the shear coefficients 0.63 (central) and 0.45 (end).
        Assert.Equal(9.500, EffectiveSpan(9.6, 0.4, 0.3), 9);
        Assert.Equal(8.500, EffectiveSpan(8.6, 0.4, 0.3), 9);
        Assert.True(CoefficientsApply(9.5, 8.5));
        // Span: (1.25 × 8.5 × 0.090 + 1.5 × 4.0 × 0.100) × 6.0 × 9.5² = 842.7 kN·m. Support: 16.6 × 0.106 × 6.0 × 9.5² = 952.8 kN·m; the
        // book rounds n to 16.6 where 1.25 × 8.5 + 1.5 × 4.0 = 16.625, so the support's moment is read within 0.2 %.
        var (span, support) = TwoSpanMoments(gk: 8.5, qk: 4.0, width: 6.0, leff: 9.5);
        Assert.Equal(842.7, span, 0.1);
        Assert.Equal(952.8, support, 2.0);
        // Column reactions of the punching check, on the 9.6 m between centres (page 74's footnote: not the effective span): at C2 the
        // central support takes 0.63 from each span, 2 × 16.6 × 6.0 × 9.6 × 0.63 = 1204.8 kN; at C1 and C3 16.6 × 6.0 × 9.6 × 0.45 plus
        // the perimeter's (10 + 0.2 × 0.3 × 25) × 1.25 × 6.0 (cladding and the slab's edge strip) = 516.5 kN.
        Assert.Equal(1204.8, 2 * ColumnReaction(16.6, 6.0, 9.6, 0.63), 0.1);
        Assert.Equal(516.5, ColumnReaction(16.6, 6.0, 9.6, 0.45) + (10 + 0.2 * 0.3 * 25) * 1.25 * 6.0, 0.1);
        // Grid line 1 (§3.4.6, pages 76-78): effective span 6000 − 2 × 400/2 + 2 × 300/2 = 5900 mm, the end span of a pinned support on
        // Table C2's 0.086, n of the slab 83.0 kN/m where 1.25 × 42.5 + 1.5 × 20.0 = 83.125, so 0.086 × 83.0 × 5.9²
        // = 248.5 kN·m, and the perimeter's 12.5 kN/m adds 0.086 × 12.5 × 5.9² = 37.4 kN·m to the column strip; the penultimate column's
        // reaction is the interior's 516.5 kN times 1.18 = 609.5 kN. Grid line 2 (§3.4.8, pages 80-81): 9.1 m wide, n = 151.4 kN/m,
        // 0.086 × 151.4 × 5.9² = 453.2 kN·m.
        Assert.Equal(5.9, EffectiveSpan(6.0, 0.4, 0.3), 9);
        Assert.Equal(248.5, EndSpanMoment(83.0, 5.9), 0.1);
        Assert.Equal(37.4, EndSpanMoment(12.5, 5.9), 0.1);
        Assert.Equal(609.5, PenultimateReaction(516.5), 0.1);
        Assert.Equal(453.2, EndSpanMoment(151.4, 5.9), 0.1);
    }

    [Fact(Skip = GapApportionment)]
    public void Table_I_1_the_CCIP_flat_slab_moments_between_column_and_middle_strips()
    {
        // §3.4.4, printed page 73, §3.4.6, page 77 and §3.4.8, page 81, after the Concrete Society's flat slab guide (Table I.1, Figure
        // I.1): hogging 70 % to the column strip and 30 % to the middle strip on the long span (the guide's TR 64 percentage at ly/lz =
        // 1.5), 75 % and 25 % on the short span; sagging 50 % and 50 %. Grid C, the column strip 3.0 m of a 6.0 m bay: hogging
        // 0.70 × 952.8/3.0 = 222.3, 0.30 × 952.8/3.0 = 95.3, sagging 0.50 × 842.7/3.0 = 140.5 kN·m/m. Grid 1, the column strip 1.7 m and
        // the middle strip 3.3 m of 5.0 m, with the perimeter load on the column strip only: (0.75 × 248.5 + 37.4)/1.70 = 131.6 and
        // 0.25 × 248.5/3.3 = 18.8; (0.50 × 248.5 + 37.4)/1.70 = 95.1 and 0.50 × 248.5/3.3 = 37.6. Grid 2, 3.0 m and 6.1 m of 9.1 m:
        // 0.75 × 453.2/3.0 = 113.3, 0.25 × 453.2/6.1 = 18.57 (the book prints 18.5), 0.50 × 453.2/3.0 = 75.5, 0.50 × 453.2/6.1 = 37.1.
        // The book's last digit is read within 0.1 kN·m/m: it truncates where it should round in two places.
        var c = Apportion(952.8, 842.7, 0.70, 3.0, 3.0, 0);
        Assert.Equal(222.3, c.ColumnHogging, 0.1);
        Assert.Equal(95.3, c.MiddleHogging, 0.1);
        Assert.Equal(140.5, c.ColumnSagging, 0.1);
        Assert.Equal(140.5, c.MiddleSagging, 0.1);
        var one = Apportion(248.5, 248.5, 0.75, 1.7, 3.3, 37.4);
        Assert.Equal(131.6, one.ColumnHogging, 0.1);
        Assert.Equal(18.8, one.MiddleHogging, 0.1);
        Assert.Equal(95.1, one.ColumnSagging, 0.1);
        Assert.Equal(37.6, one.MiddleSagging, 0.1);
        var two = Apportion(453.2, 453.2, 0.75, 3.0, 6.1, 0);
        Assert.Equal(113.3, two.ColumnHogging, 0.1);
        Assert.Equal(18.5, two.MiddleHogging, 0.1);
        Assert.Equal(75.5, two.ColumnSagging, 0.1);
        Assert.Equal(37.1, two.MiddleSagging, 0.1);
    }

    [Fact(Skip = GapConcentration)]
    public void Clause_9_4_1_2_the_CCIP_flat_slab_support_steel_is_concentrated_over_the_column()
    {
        // §3.4.5 e) i)-ii), printed page 75, §3.4.7 f), pages 79-80 and §3.4.9 e), page 82: 50 % of the top steel At must lie within 0.125
        // of the panel width either side of the column. Grid C: (3.0 × 2213 + 3.0 × 887)/2 = 4650 mm² over 1500 mm, 3100 mm²/m, the
        // 750 mm either side of the column's centreline; the rest of the column strip, 3.0 × 2213 − 16 × 314 = 1615 mm² over 1500 mm,
        // 1077 mm²/m. Grid 1, one side only for the edge strip, whose 1.7 m is 0.2 m to the slab's edge and 1.5 m past the column's
        // centreline: (1.5 × 1357 + 3.3 × 190)/2 = 1331 mm² (the book prints 1334) over 0.75 m, 1775 mm²/m (1779 in the book). Grid 2:
        // (3.0 × 1158 + 6.1 × 187)/2 = 2307 mm² over 1500 mm, 1538 mm²/m; outside it 3.0 × 1158 − 1.5 × 1570 = 1119 mm² over 1500 mm,
        // 746 mm²/m, which the book prints as 764.
        var c = ConcentratedSteel(stripWidths: (3.0, 3.0), steel: (2213, 887), bandsEitherSide: 2, panel: 6.0);
        Assert.Equal(4650, c.Required, 0.5);
        Assert.Equal(3100, c.PerMetre, 0.5);
        Assert.Equal(1077, RestOfColumnStrip(3.0, 2213, 16 * 314, 1.5), 0.5);
        var edge = ConcentratedSteel(stripWidths: (1.5, 3.3), steel: (1357, 190), bandsEitherSide: 1, panel: 6.0);
        Assert.Equal(1331, edge.Required, 0.5);
        Assert.Equal(1775, edge.PerMetre, 0.5);
        var two = ConcentratedSteel(stripWidths: (3.0, 6.1), steel: (1158, 187), bandsEitherSide: 2, panel: 6.0);
        Assert.Equal(2307, two.Required, 0.5);
        Assert.Equal(1538, two.PerMetre, 0.5);
        Assert.Equal(746, RestOfColumnStrip(3.0, 1158, 1.5 * 1570, 1.5), 0.5);
    }

    [Fact(Skip = GapTransferMoment)]
    public void Clause_9_4_2_1_the_CCIP_flat_slab_edge_column_takes_a_transfer_moment_of_0_17_be_d2_fck()
    {
        // §3.4.5 e) iv), printed page 76 (Annex I.1.2(5), Figure 9.9): the moment a slab can transfer to an edge column through its
        // bending, Mt = 0.17 be d² fck, with be = cz + y = 400 + 400 = 800 mm for a column whose free edge is at the slab's, y being
        // the distance from the column's face to the edge, and d = 260 mm: 0.17 × 0.8 × 0.26² × 30 000 = 275.8 kN·m. With a 200 × 200
        // hole on the face of the column be falls to 600 mm and Mt to 206.9. (The steel for it is the test above this one's.)
        Assert.Equal(275.8, EdgeColumnTransferMoment(0.4, 0.4, 0.26, 30), 0.1);
        Assert.Equal(206.9, EdgeColumnTransferMoment(0.4, 0.4, 0.26, 30, holeOnFace: 0.2), 0.1);
    }

    [Fact]
    public void Clause_7_4_2_the_CCIP_flat_slab_F3_is_310_over_the_steels_stress()
    {
        // §3.4.5 b), printed page 74, and §3.4.7 b), page 78: F3 = 310/σs ≤ 1.5 (7.17, Table NA.5 note 5), σs = σsu (As,req/As,prov)/δ,
        // σsu = (500/1.15) × (gk + ψ2 qk)/n. Grid C: σsu = 434.8 × (8.5 + 0.3 × 4.0)/16.6 = 254 MPa (the book also reads 253 from Figure C3),
        // δ = 1.03 the redistribution ratio, so σs = 253 × (1324/1570)/1.03 = 207 and F3 = 310/207 = 1.50 at the ceiling; allowable
        // l/d = 20.3 × 1.2 × 1.5 = 36.5. Grid 1's column strip: σsu = 283 (Gk/Qk = 3.6), δ = 1.08, σs = 283 × (959/1005)/1.08 = 250,
        // F3 = 1.24, allowable 26.2 × 1.2 × 1.24 = 39.0.
        Assert.Equal(207.14, ConcreteDesign.ServiceSteelStress(253, 1324, 1570, 1.03), 2);
        Assert.Equal(250.0, ConcreteDesign.ServiceSteelStress(283, 959, 1005, 1.08), 1);
        Assert.Equal(1.50, SteelStressFactor(253, 1324, 1570, 1.03), 0.01);
        Assert.Equal(1.24, SteelStressFactor(283, 959, 1005, 1.08), 0.01);
        Assert.Equal(36.5, 20.3 * 1.2 * SteelStressFactor(253, 1324, 1570, 1.03), 0.1);
        Assert.Equal(39.0, 26.2 * 1.2 * SteelStressFactor(283, 959, 1005, 1.08), 0.1);
        // The ceiling is the annex's, not EN's: a stress of 200 MPa (310/200 = 1.55) is held to 1.5 here and raises the limit 1.55 times
        // under the recommended profile, which has none.
        Assert.Equal(1.5, ConcreteDesign.SteelStressFactor(200, UkAnnex), 9);
        Assert.Equal(1.55, ConcreteDesign.SteelStressFactor(200, ConcreteNdp.RecommendedProfile), 9);
    }

    const string GapCoefficients = "Gap: the engine has no coefficient method for a slab's moments and shears (Tables C2 and C3 of the CCIP's appendix: "
        + "all-spans-loaded coefficients that presume 15 % redistribution at the supports) and no effective span of 5.3.2.2(1): its slab moments come from "
        + "an analysis, and its member rows read the span the model gives.";

    const string GapApportionment = "Gap: the engine has no apportionment of a panel's moment to column and middle strips (Table I.1 of the Concrete Society's flat slab "
        + "guide): a flat slab's strips are read from an analysis, not split by a percentage table.";

    const string GapConcentration = "Gap: the engine has no EN 1992-1-1 9.4.1(2) rule that puts 50 % of a flat slab's support steel within 0.125 of the panel width either side "
        + "of the column.";

    const string GapTransferMoment = "Gap: the engine has no 9.4.2(1) / Annex I.1.2(5) transfer moment to an edge or corner column, Mt = 0.17 be d² fck.";

    /// <summary>5.3.2.2(1)'s effective span (m) of a span between column centres: the clear span plus at each continuous support the smaller of h/2 and half the support's width.</summary>
    static double EffectiveSpan(double centres, double supportWidth, double h) => throw Missing("5.3.2.2(1)'s effective span");

    /// <summary>Whether Tables C2 and C3's coefficients apply: the spans differ by less than 15 % of the larger.</summary>
    static bool CoefficientsApply(double longer, double shorter) => throw Missing("the applicability rule of the coefficient tables");

    /// <summary>Table C3's moments (kN·m) of a two-span bay of the given width and effective span: the span's (0.090 gk + 0.100 qk) and the central support's (0.106 n), n = 1.25 gk + 1.5 qk (kN/m²).</summary>
    static (double Span, double Support) TwoSpanMoments(double gk, double qk, double width, double leff) => throw Missing("Table C3's moment coefficients");

    /// <summary>Table C3's reaction of one span (kN) at a support: n (kN/m²) over the width and the span between centres, times the shear coefficient.</summary>
    static double ColumnReaction(double n, double width, double span, double coefficient) => throw Missing("Table C3's shear coefficients");

    /// <summary>Table C3's penultimate support: the interior reaction (kN) times 1.18.</summary>
    static double PenultimateReaction(double interior) => throw Missing("Table C3's penultimate support factor");

    /// <summary>Table C2's end-span moment (kN·m): 0.086 n leff², n in kN/m.</summary>
    static double EndSpanMoment(double n, double leff) => throw Missing("Table C2's moment coefficient");

    /// <summary>
    /// Table I.1's strip moments (kN·m/m) from a panel's hogging and sagging moments (kN·m): the column strip's share of the hogging
    /// (the middle strip has the rest; sagging splits half and half), the strips' widths (m) and an extra moment the column strip alone carries (kN·m).
    /// </summary>
    static (double ColumnHogging, double MiddleHogging, double ColumnSagging, double MiddleSagging) Apportion(
        double hogging, double sagging, double columnShare, double columnWidth, double middleWidth, double extraColumn) =>
        throw Missing("Table I.1's strip apportionment");

    /// <summary>
    /// 9.4.1(2): half the support steel of the two strips, Σ(width × As)/2 (mm², widths in m, As in mm²/m), which must lie within
    /// 0.125 of the panel width either side of the column (one or two bands), and its area per metre over those bands.
    /// </summary>
    static (double Required, double PerMetre) ConcentratedSteel((double Column, double Middle) stripWidths, (double Column, double Middle) steel, int bandsEitherSide, double panel) =>
        throw Missing("9.4.1(2)'s concentration over the column");

    /// <summary>What the column strip still needs per metre (mm²/m) past the concentrated bars: (strip width × As − the bars' area in mm²)/the width left (m).</summary>
    static double RestOfColumnStrip(double stripWidth, double asColumn, double concentratedArea, double widthLeft) =>
        throw Missing("9.4.1(2)'s remaining column strip steel");

    /// <summary>9.4.2(1)'s Mt = 0.17 be d² fck (kN·m) at an edge column: be = cz + y (m, y the distance of Figure 9.9 from the column's face to the slab's edge), d (m), fck (MPa); a hole on the column's face (its side, m) takes that off be.</summary>
    static double EdgeColumnTransferMoment(double cz, double y, double d, double fck, double holeOnFace = 0) => throw Missing("9.4.2(1)'s transfer moment");

    /// <summary>F3 of the UK annex: 310/σs capped at 1.5 (Table NA.5 note 5), σs = σsu (As,req/As,prov)/δ (σsu in MPa, the areas in mm²/m, δ the redistribution ratio).</summary>
    static double SteelStressFactor(double sigmaSu, double asReq, double asProv, double delta) =>
        ConcreteDesign.SteelStressFactor(ConcreteDesign.ServiceSteelStress(sigmaSu, asReq, asProv, delta), UkAnnex);

    static NotImplementedException Missing(string what) => new($"{what} is not in the engine.");
}
