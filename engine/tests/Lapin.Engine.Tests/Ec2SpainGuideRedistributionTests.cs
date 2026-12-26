using System.Text.Json.Nodes;
using Lapin.Analysis.Design;
using Lapin.Analysis.Solver;

namespace Lapin.Engine.Tests;

/// <summary>
/// Flat-slab virtual frames, plastic analysis and strut-and-tie models in Spain's guide to its Código Estructural, <i>Guía de
/// aplicación del Código Estructural a la edificación — Hormigón Armado</i> (March 2025, revised October 2025), §5.5.2 "Losas
/// sobre pilares. Pórticos virtuales" (printed pages 59-60), §5.6.1 "Generalidades" (page 60) and §5.6.2 "Análisis mediante
/// modelos de bielas y tirantes" (page 61) (GitHub #120). The guide works no element end to end here: it gives a table, a figure,
/// one inequality (5.6) and a paragraph, so the examples are chosen from those, each worked out by hand at the page it names.
/// <para>
/// What exists and what does not. The virtual frames of §5.5.2 are <see cref="FlatSlab"/>: the isostatic moment, Figure
/// 5.5.2.a's total moments and Table 5.5.2.a's strip shares. The section's ductility limit is the profile's xu/d
/// (<see cref="ConcreteNdp.XuMax"/>), which sets K' and the arm at K', and a bending design that reaches it adds compression
/// steel, so a profile that holds eq. 5.6's 0.25 designs every section at x/d ≤ 0.25. Those tests run. The engine has no plastic
/// analysis, no ductility limit that depends on the concrete's strength, and finds no region of discontinuity. A strut-and-tie
/// model the caller gives is solved and checked (<c>analysis.strutAndTie</c>), and its test runs. The other tests are skipped
/// with their gap named, to be re-pointed at the check when it exists; they call the stubs at the end of this class, which say
/// what each takes.
/// </para>
/// <para>
/// The Código Estructural's own Anejo 19 (BOE-A-2021-13681) is the guide's source, and the tests say where it differs. Its
/// Apéndice I, Table A19.I.1 (BOE page 98485), gives ranges and says the two strips' shares "siempre deben sumar 100%"; the guide
/// prints single values and says "100 % o más" (page 59). Its 5.6.2(2) (BOE page 98336) puts the exemption at x/d ≤ 0.25 for fck ≤
/// 50 N/mm² and x/d ≤ 0.15 from 55 N/mm², with reinforcement of type S or SD and a moment ratio at the intermediate supports
/// between 0.5 and 2; the guide's 5.6.1 (page 60) gives only the first number, and words the ratio as one "entre vanos
/// adyacentes". The Código Técnico de la Edificación (BOE-A-2006-5515) says nothing of redistribution, plastic analysis or
/// strut-and-tie models. The tests follow the guide.
/// </para>
/// <para>
/// Left out: §5.5.1's own eq. 5.3 and Table 5.5.1.a (pages 57-58), which are a block of their own; and §6.4's capacities of
/// the struts, ties and nodes (pages 98-100), which §5.6.2 points to ("ver apartado 6.4") and which are tested with that section.
/// </para>
/// </summary>
public class Ec2SpainGuideRedistributionTests
{
    const string PlasticGap = "Gap: the ductility limit xu/d is one number of the NDP profile (ConcreteNdp.XuMax), the same for every concrete strength, "
        + "and a rule pack bounds it to 0.2-0.8: the Código Estructural's x/d ≤ 0.15 from 55 N/mm² (Anejo 19 5.6.2(2)) cannot be held, "
        + "and no check reads the type of steel or the moment ratio at the supports that 5.6.2(2) also asks. There is no plastic analysis.";

    const string RegionGap = "Gap: the engine finds no region of discontinuity: a strut-and-tie model's nodes, struts and ties are the caller's "
        + "(analysis.strutAndTie), and nothing says where on a member one is needed.";

    /// <summary>Spain's profile, taken by name as a project names it: a missing profile reads the recommended one and fails on its values.</summary>
    static readonly ConcreteNdp Es = ConcreteNdp.Of("es");

    /// <summary>HA-25 with Spain's profile and its ductility limit xu/d changed to the one given: a section with a 20 mm cover, ϕ8 links and ϕ16 bars has its bars' axis 36 mm from the face.</summary>
    static ConcreteValues Concrete(double xuOverD) => new ConcreteValues(25e6, Cover: 0.020) { Ndp = Es with { XuMax = xuOverD } };

    /// <summary>The depth of the stress block over d at the lever arm z: the block is λ x deep and its centre z from the tension steel, so x = 2 (d − z)/λ.</summary>
    static double XOverD(ConcreteValues c, double z, double d) => 2 * (d - z) / c.Lambda / d;

    /// <summary>A member's forces at 21 stations from functions of x (kN, kN·m).</summary>
    static ForceSet Set(double l, Func<double, double> mz) =>
        new("uls/test", "test", Enumerable.Range(0, 21).Select(i => l * i / 20)
            .Select(x => new Section(x, 0, 0, 0, 0, 0, mz(x))).ToList(), l);

    static Check Get(List<Check> cs, string key) => cs.Single(c => c.Key == key);
    static double V(Check c, string name) => c.Values.Single(v => v.Name == name).Value;

    [Fact]
    public void Clause_5_6_1_eq_5_6_a_neutral_axis_of_a_quarter_of_the_depth_gives_K_prime_0_12_and_an_arm_of_0_9_d()
    {
        // §5.6.1, eq. 5.6, printed page 60: x/d ≤ 0.25 after the redistribution, for fck under 50 N/mm². The engine takes a
        // ductility limit as K' = (αcc/γc) λ (xu/d)(1 − λ (xu/d)/2) (6.1's stress block at x = xu/d × d), and the profile's
        // xu/d is where it is set. HA-25 under Spain's αcc = 1.0 and γc = 1.5 (page 29): at xu/d = 0.25, K' = 1/1.5 × 0.8 ×
        // 0.25 × (1 − 0.1) = 0.12, and the arm at K' is z = d (1 − λ (xu/d)/2) = 0.9 d, so the block is x = 2 (d − z)/λ = 0.25 d deep.
        var quarter = Concrete(0.25);
        Assert.Equal(0.25, quarter.XuMax, 12);
        Assert.Equal(0.12, quarter.KPrime, 9);
        Assert.Equal(0.9 * 0.464, quarter.LeverArm(quarter.KPrime, 0.464), 9);
        Assert.Equal(0.25, XOverD(quarter, quarter.LeverArm(quarter.KPrime, 0.464), 0.464), 9);
        // Page 59 (the end of §5.5.1): the least redistributed moment, Mr/Me = 0.7, gives ωnet = (0.7 − 0.44)/1.56 = 0.16667 by
        // eq. 5.3 and x/d = 1.25 ωnet = 0.20833 by eq. 5.5, which the guide calls "menor de 0,2d": K' = 1/1.5 × 0.8 × 0.20833
        // × (1 − 0.8 × 0.20833/2) = 0.101852. The 0.25 limit of eq. 5.6 lies above it: a deeper block, so less redistribution
        // (the guide's "aproximadamente 20 %", page 60) than the 30 % the 0.7 floor allows.
        var floor = 1.25 * (0.7 - 0.44) / 1.56;
        Assert.Equal(0.208333, floor, 6);
        Assert.Equal(0.101852, Concrete(floor).KPrime, 6);
        Assert.True(Concrete(floor).KPrime < quarter.KPrime);
        // The profile that takes the quarter reads a lower K' than the Spanish profile's 0.45 does, so the same moment
        // needs compression steel sooner.
        Assert.True(quarter.KPrime < Concrete(Es.XuMax).KPrime);
    }

    [Fact]
    public void Clause_5_6_1_a_light_fixed_end_beam_holds_x_over_d_under_a_quarter_before_and_after_a_20_percent_redistribution()
    {
        // §5.6.1, eq. 5.6, printed page 60, on a 300 × 500 mm HA-25 beam (cover 20 mm, ϕ8 links, ϕ16 bars: d = 464 mm, d2 = 36 mm)
        // fixed at both ends of a 6.0 m span under w = 40 kN/m (ULS). The elastic moments are wl²/12 = 120 kN·m at each end
        // and wl²/24 = 60 kN·m in the span. Redistributing 20 % off the ends (Mr/Me = 0.8, page 56: the new diagram stays in
        // equilibrium with the load, so |M end| + M span = wl²/8 = 180 kN·m) gives 96 kN·m at the ends and 84 kN·m in the span.
        // b d² fck = 0.3 × 0.464² × 25 000 = 1614.72 kN·m, so K = 96/1614.72 = 0.05945 and z = d (0.5 + √(0.25 − K/(2 × 2/3)))
        // = 0.44230 m: x/d = 2 (d − z)/(λ d) = 0.11694, As = M/(fyd z) = 96/(434 783 × 0.44230) = 499.2 mm². Without the
        // redistribution (120 kN·m) it is x/d = 0.14812 and 632.3 mm². Both are under 0.25, so eq. 5.6 is met either way.
        const double w = 40, l = 6.0;
        var elastic = w * l * l / 12;
        var redistributed = 0.8 * elastic;
        Assert.Equal(120.0, elastic, 9);
        Assert.Equal(96.0, redistributed, 9);
        Assert.Equal(84.0, w * l * l / 8 - redistributed, 9);
        var c = Concrete(0.25);
        const double b = 0.3, d = 0.464, d2 = 0.036;
        Assert.Equal(d, 0.5 - c.Edge, 12);
        var after = ConcreteDesign.Bending(redistributed, b, d, d2, c);
        Assert.Equal(0.059453, after.K, 6);
        Assert.Equal(0.442295, after.Z, 6);
        Assert.Equal(499.214, after.As * 1e6, 3);
        Assert.Equal(0, after.As2, 12);
        Assert.Equal(0.116945, XOverD(c, after.Z, d), 6);
        // Eq. 5.5 (page 58): x/d = 1.25 ωnet with ωnet = As fyd/(b d fcd), the same depth the block gives.
        Assert.Equal(XOverD(c, after.Z, d), 1.25 * after.As * c.Fyd / (b * d * c.Fcd), 9);
        var before = ConcreteDesign.Bending(elastic, b, d, d2, c);
        Assert.Equal(0.148119, XOverD(c, before.Z, d), 6);
        Assert.Equal(632.289, before.As * 1e6, 3);
        Assert.True(XOverD(c, after.Z, d) <= 0.25 && XOverD(c, before.Z, d) <= 0.25);
        // The profile's own limit does not matter to a section under K': the Spanish 0.45 designs the same bars.
        Assert.Equal(after.As, ConcreteDesign.Bending(redistributed, b, d, d2, Concrete(Es.XuMax)).As, 12);
    }

    [Fact]
    public void Clause_5_6_1_a_heavy_fixed_end_beam_is_over_a_quarter_even_after_20_percent_and_the_limit_adds_compression_steel()
    {
        // §5.6.1, eq. 5.6, printed page 60, and page 59's "muy difícil de conseguir en vigas o losas habituales": the same beam
        // under w = 100 kN/m. Elastic: 300 kN·m at the ends and 150 in the span. At 20 % redistribution: 240 at the ends and
        // 450 − 240 = 210 kN·m in the span. With K' = 0.12 the moment that keeps x/d at 0.25 is 0.12 × 1614.72 = 193.8 kN·m,
        // under both. Under Spain's 0.45 (K' = 0.1968, 317.8 kN·m) neither needs compression steel but the block is deep:
        // 300 kN·m is x/d = 0.41837 (1785.9 mm²), 240 kN·m is x/d = 0.31952 (1364.0 mm²) and the 210 kN·m span 0.27385, all over
        // 0.25, so eq. 5.6 does not exempt this beam from the rotation check, redistributed or not. A profile that holds 0.25
        // limits the block to x = 0.25 d (arm 0.9 d = 417.6 mm) and carries the rest of the moment on compression steel:
        // As2 = (K − K') fck b d²/(fyd (d − d2)) = (0.14863 − 0.12) × 1614.72/(434 783 × 0.428) = 248.5 mm² at the ends, with
        // As = K' fck b d²/(fyd z) + As2 = 1067.2 + 248.5 = 1315.7 mm²; at 300 kN·m As2 = 570.9 mm² and As = 1638.1 mm²; in
        // the span at 210 kN·m As2 = 87.2 mm² and As = 1154.4 mm².
        const double b = 0.3, d = 0.464, d2 = 0.036;
        var spanish = Concrete(Es.XuMax);
        var quarter = Concrete(0.25);
        Assert.Equal(193.766, quarter.KPrime * b * d * d * 25000, 3);
        Assert.Equal(317.777, spanish.KPrime * b * d * d * 25000, 3);

        var elastic = ConcreteDesign.Bending(300, b, d, d2, spanish);
        Assert.Equal(0.185791, elastic.K, 6);
        Assert.Equal(0.418371, XOverD(spanish, elastic.Z, d), 6);
        Assert.Equal(1785.944, elastic.As * 1e6, 3);
        var redistributed = ConcreteDesign.Bending(240, b, d, d2, spanish);
        Assert.Equal(0.148633, redistributed.K, 6);
        Assert.Equal(0.319524, XOverD(spanish, redistributed.Z, d), 6);
        Assert.Equal(1363.986, redistributed.As * 1e6, 3);
        Assert.Equal(0, redistributed.As2, 12);
        var span = ConcreteDesign.Bending(210, b, d, d2, spanish);
        Assert.Equal(0.273847, XOverD(spanish, span.Z, d), 6);
        Assert.True(XOverD(spanish, elastic.Z, d) > 0.25 && XOverD(spanish, redistributed.Z, d) > 0.25 && XOverD(spanish, span.Z, d) > 0.25);

        var ends = ConcreteDesign.Bending(240, b, d, d2, quarter);
        Assert.Equal(0.9 * d, ends.Z, 9);
        Assert.Equal(0.25, XOverD(quarter, ends.Z, d), 9);
        Assert.Equal(248.452, ends.As2 * 1e6, 3);
        Assert.Equal(1315.652, ends.As * 1e6, 3);
        // The tension steel falls (the arm is 0.9 d, not 0.8 d), but the steel altogether rises, 1364.0 to 1564.1 mm²: the price of a shallow block.
        Assert.Equal(1564.103, (ends.As + ends.As2) * 1e6, 3);
        Assert.True(ends.As + ends.As2 > redistributed.As && ends.As < redistributed.As);
        var elasticEnds = ConcreteDesign.Bending(300, b, d, d2, quarter);
        Assert.Equal(570.881, elasticEnds.As2 * 1e6, 3);
        Assert.Equal(1638.081, elasticEnds.As * 1e6, 3);
        var mid = ConcreteDesign.Bending(210, b, d, d2, quarter);
        Assert.Equal(87.237, mid.As2 * 1e6, 3);
        Assert.Equal(1154.437, mid.As * 1e6, 3);
        // At 193.8 kN·m, the limit itself, there is no compression steel yet: K = K' and the block is exactly 0.25 d deep.
        var atLimit = ConcreteDesign.Bending(quarter.KPrime * b * d * d * 25000, b, d, d2, quarter);
        Assert.Equal(0, atLimit.As2, 12);
        Assert.Equal(0.25, XOverD(quarter, atLimit.Z, d), 9);
    }

    [Fact]
    public void Clause_5_6_1_the_members_bending_check_reads_the_quarter_as_K_prime_and_asks_compression_steel_over_it()
    {
        // §5.6.1, eq. 5.6, printed page 60, through the member check: the heavy beam above as a 6.0 m member, its redistributed
        // diagram M(x) = −240 + 300 x − 50 x² (240 kN·m hogging at each end, 210 kN·m sagging at x = 3.0 m: equilibrium with
        // w = 100 kN/m). The hogging end governs. Under Spain's 0.45: K = 0.14863 under K' = 0.1968, z = 0.40470 m, singly
        // reinforced, 1364.0 mm² on top and 1169.0 mm² at the bottom (the span's 210 kN·m). A profile that holds the guide's 0.25
        // reads K' = 0.12, z = 0.9 d = 0.4176 m, says "Doubly reinforced (K > K')", and the bars are 1315.7 mm² on top and
        // 1154.4 mm² at the bottom, the bottom's 248.5 mm² of compression steel under the supports being less than the span asks.
        var diagram = Set(6.0, x => -240 + 300 * x - 50 * x * x);
        var (spanish, spanishNeed) = ConcreteMembers.Check(new ConcreteMember(0.3, 0.5, 6.0, false, Concrete(Es.XuMax), 6.0, 6.0), [diagram]);
        var plain = Get(spanish, "concrete.bending");
        Assert.Equal(-240.0, V(plain, "MEd"), 6);
        Assert.Equal(0.148633, V(plain, "K"), 6);
        Assert.Equal(0.1968, V(plain, "K'"), 9);
        Assert.Equal(0.404696, V(plain, "z"), 6);
        Assert.DoesNotContain("Doubly reinforced", plain.Note);
        Assert.Equal(1363.986, spanishNeed.Top * 1e6, 3);
        Assert.Equal(1168.999, spanishNeed.Bottom * 1e6, 3);

        var (quarter, quarterNeed) = ConcreteMembers.Check(new ConcreteMember(0.3, 0.5, 6.0, false, Concrete(0.25), 6.0, 6.0), [diagram]);
        var limited = Get(quarter, "concrete.bending");
        Assert.Equal(-240.0, V(limited, "MEd"), 6);
        Assert.Equal(0.148633, V(limited, "K"), 6);
        Assert.Equal(0.12, V(limited, "K'"), 9);
        Assert.Equal(0.4176, V(limited, "z"), 6);
        Assert.Contains("Doubly reinforced (K > K')", limited.Note);
        Assert.Equal(1315.652, quarterNeed.Top * 1e6, 3);
        Assert.Equal(1154.437, quarterNeed.Bottom * 1e6, 3);
    }

    [Fact]
    public void Clause_5_5_2_a_virtual_frame_carries_the_isostatic_moment_p_a_l_squared_over_8()
    {
        // §5.5.2, printed page 59: the slab is cut into virtual frames "de un ancho igual a la distancia entre pilares (distancia
        // perpendicular al pórtico)", and the total moment of one is that of a beam carrying all the load per unit area p over
        // the frame's width a: "tendrá un momento isostático p a l²/8". A flat slab with columns 7.5 m apart in the frame's
        // direction (l) and 6.0 m across it (a), under p = 12 kN/m² at the ultimate limit state: M_iso = 12 × 6.0 × 7.5²/8 =
        // 506.25 kN·m, on a line load p a = 72 kN/m. Each of the frame's two strips is a/2 = 3.0 m wide ("dos bandas de igual ancho").
        Assert.Equal(506.25, VirtualFrameIsostaticMoment(12, 6.0, 7.5), 9);
        Assert.Equal(72.0, 12 * 6.0, 9);
        Assert.Equal(3.0, 6.0 / 2, 9);
    }

    [Fact]
    public void Figure_5_5_2_a_the_total_moments_of_a_frame_span_by_the_support_at_each_end()
    {
        // §5.5.2, Figure 5.5.2.a, printed page 60: for virtual frames of reasonably regular spans under uniform load the
        // total moment of the span, as a share of its isostatic M_iso. Simply supported at both ends: 1.00 M_iso in the span.
        // Simply supported at the exterior end and continuous at the interior: 0.75 M_iso at the interior support and 0.63 M_iso in
        // the span. An end span over edge columns (the exterior end monolithic with its support): 0.30 at the exterior support,
        // 0.52 in the span and 0.70 at the first interior. An interior span: 0.65 at each support and 0.35 in the span.
        // With the 506.25 kN·m of the frame above: 151.875, 263.25 and 354.375 kN·m for the end span over edge columns. The
        // figure's shares are rounded: M_span + (M_a + M_b)/2 is 1.005 (0.63 + 0.75/2), 1.02 (0.52 + (0.3 + 0.7)/2) and 1.00
        // (0.35 + 0.65) of M_iso, the equilibrium sum of a span being exactly 1.
        const double mIso = 506.25;
        var edge = FrameTotalMoments("end span over edge columns", mIso);
        Assert.Equal(151.875, edge.Exterior, 9);
        Assert.Equal(263.25, edge.Span, 9);
        Assert.Equal(354.375, edge.Interior, 9);
        Assert.Equal(1.02, (edge.Span + (edge.Exterior + edge.Interior) / 2) / mIso, 9);
        var pinned = FrameTotalMoments("end span simply supported at the exterior", mIso);
        Assert.Equal(0.0, pinned.Exterior, 9);
        Assert.Equal(0.63 * mIso, pinned.Span, 9);
        Assert.Equal(0.75 * mIso, pinned.Interior, 9);
        Assert.Equal(1.005, (pinned.Span + (pinned.Exterior + pinned.Interior) / 2) / mIso, 9);
        var interior = FrameTotalMoments("interior span", mIso);
        Assert.Equal(0.65 * mIso, interior.Exterior, 9);
        Assert.Equal(0.35 * mIso, interior.Span, 9);
        Assert.Equal(0.65 * mIso, interior.Interior, 9);
        Assert.Equal(1.0, (interior.Span + (interior.Exterior + interior.Interior) / 2) / mIso, 9);
        var simple = FrameTotalMoments("simply supported", mIso);
        Assert.Equal(mIso, simple.Span, 9);
    }

    [Fact]
    public void Table_5_5_2_a_the_end_span_moments_of_the_frame_split_between_the_column_strip_and_the_middle_strip()
    {
        // §5.5.2, Table 5.5.2.a, printed page 59: the negative moment at an interior support goes 75 % to the column strip ("banda
        // de pilares") and 25 % to the middle strip ("banda central"); at an exterior support 100 % and 20 %; the positive moment
        // of the span 60 % and 40 %. The end span over edge columns above (151.875, 263.25 and 354.375 kN·m), each strip a/2 =
        // 3.0 m wide: column strip 151.875 kN·m at the exterior support (50.625 kN·m/m), 157.95 kN·m in the span (52.65 kN·m/m)
        // and 265.78125 kN·m at the interior support (88.59375 kN·m/m); middle strip 30.375 (10.125 kN·m/m), 105.3 (35.1 kN·m/m)
        // and 88.59375 kN·m (29.53125 kN·m/m).
        var exterior = StripSplit(151.875, "exterior negative", stripWidth: 3.0);
        Assert.Equal(151.875, exterior.Column, 9);
        Assert.Equal(30.375, exterior.Middle, 9);
        Assert.Equal(50.625, exterior.ColumnPerMetre, 9);
        Assert.Equal(10.125, exterior.MiddlePerMetre, 9);
        var span = StripSplit(263.25, "positive", stripWidth: 3.0);
        Assert.Equal(157.95, span.Column, 9);
        Assert.Equal(105.3, span.Middle, 9);
        Assert.Equal(52.65, span.ColumnPerMetre, 9);
        Assert.Equal(35.1, span.MiddlePerMetre, 9);
        var interior = StripSplit(354.375, "interior negative", stripWidth: 3.0);
        Assert.Equal(265.78125, interior.Column, 9);
        Assert.Equal(88.59375, interior.Middle, 9);
        Assert.Equal(88.59375, interior.ColumnPerMetre, 9);
        Assert.Equal(29.53125, interior.MiddlePerMetre, 9);
    }

    [Fact]
    public void Table_5_5_2_a_the_guides_shares_add_to_100_percent_or_more_and_differ_from_the_codes_ranges_at_the_exterior_support()
    {
        // §5.5.2, Table 5.5.2.a and the note under it, printed page 59: the shares are chosen "de tal forma que los momentos que
        // deben resistir la banda de pilar y la banda intermedia siempre deben sumar 100 % o más": interior support 75 + 25 = 100 %,
        // exterior support 100 + 20 = 120 %, span 60 + 40 = 100 %. The Código Estructural's Anejo 19, Apéndice I, Table A19.I.1
        // (BOE page 98485) gives ranges instead: the column strip 60-80 % of the negative moment and 50-70 % of the positive, the
        // middle strip 40-20 % and 50-30 %, and says they "siempre deben sumar 100%". The guide's 75 % and 60 % sit inside the
        // code's ranges; its 100 % of the exterior support's moment on the column strip is outside 60-80 %, and its exterior
        // shares sum to 120 %, which the code's note does not allow.
        var interior = StripShares("interior negative");
        var exterior = StripShares("exterior negative");
        var positive = StripShares("positive");
        Assert.Equal(1.00, interior.Column + interior.Middle, 9);
        Assert.Equal(1.20, exterior.Column + exterior.Middle, 9);
        Assert.Equal(1.00, positive.Column + positive.Middle, 9);
        Assert.InRange(interior.Column, 0.60, 0.80);
        Assert.InRange(positive.Column, 0.50, 0.70);
        Assert.True(exterior.Column > 0.80);
    }

    [Fact(Skip = PlasticGap)]
    public void Clause_5_6_1_the_neutral_axis_limit_that_waives_the_rotation_check_is_a_quarter_to_C50_and_0_15_from_C55()
    {
        // §5.6.1, eq. 5.6, printed page 60: "para secciones con hormigón con resistencia característica inferior a 50 N/mm²", x/d ≤
        // 0.25. Código Estructural Anejo 19 5.6.2(2) (BOE page 98336): x/d ≤ 0.25 for fck ≤ 50 N/mm² and x/d ≤ 0.15 for fck ≥ 55
        // N/mm² (the next class above C50/60 is C55/67), with reinforcement of type S or SD and a ratio of the moments at the
        // intermediate supports to those in the span between 0.5 and 2. The guide leaves out the second number. At C25 the
        // limit is 0.25 whichever way it is read; at C60 the code asks 0.15, where K' = η αcc/γc λ (0.15)(1 − λ (0.15)/2) with
        // λ = 0.8 − (60 − 50)/400 = 0.775 and η = 1 − (60 − 50)/200 = 0.95 (EN 1992-1-1 3.1.7(3)) is 0.95/1.5 × 0.775 × 0.15
        // × (1 − 0.775 × 0.15/2) = 0.069346.
        Assert.Equal(0.25, PlasticAnalysisXuLimit(25), 12);
        Assert.Equal(0.25, PlasticAnalysisXuLimit(50), 12);
        Assert.Equal(0.15, PlasticAnalysisXuLimit(55), 12);
        Assert.Equal(0.15, PlasticAnalysisXuLimit(60), 12);
        Assert.Equal(0.069346, 0.95 / 1.5 * 0.775 * 0.15 * (1 - 0.775 * 0.15 / 2), 6);
    }

    [Fact(Skip = RegionGap)]
    public void Clause_5_6_2_a_region_of_discontinuity_reaches_one_section_depth_from_the_discontinuity()
    {
        // §5.6.2, printed page 61: the D regions, "aquellas en las que no existe una distribución lineal de las deformaciones en
        // una misma sección", "se extienden hasta un canto de la discontinuidad, sea esta geométrica (nudo, apoyo, quiebro) o
        // mecánica (carga concentrada)" (Código Estructural Anejo 19 5.6.4(1), BOE page 98338). A 300 × 600 mm beam of 5.0 m
        // under a concentrated load from a 400 mm column at mid-span: the region of discontinuity reaches h = 0.6 m either side of the
        // load's contact, so it is 0.6 + 0.4 + 0.6 = 1.6 m long and the two regions with linear strains outside it are (5.0 − 1.6)/2
        // = 1.7 m each, where ordinary bending and shear checks hold.
        var region = DiscontinuityRegion(h: 0.6, contact: 0.4, beamLength: 5.0);
        Assert.Equal(1.6, region.Length, 9);
        Assert.Equal(1.7, region.LinearEach, 9);
    }

    [Fact]
    public void Clause_5_6_2_the_forces_of_a_strut_and_tie_model_come_from_equilibrium_with_the_ultimate_loads_and_the_tie_is_the_steel()
    {
        // §5.6.2, printed page 61: "Las fuerzas de los elementos de un modelo de bielas y tirantes deben determinarse
        // manteniendo el equilibrio con las cargas aplicadas en el Estado Límite Último", and "los tirantes deben coincidir en
        // posición y dirección con la armadura pasiva correspondiente" (Código Estructural Anejo 19 5.6.4(3)-(4)). A deep beam
        // with a single load of F = 1000 kN (ULS) at mid-span on supports 3.0 m apart, its tie 1.5 m under the load's node:
        // each strut slopes tan θ = 1.5/(3.0/2) = 1, θ = 45°, and carries (F/2)/sin 45° = 707.107 kN in compression; the tie
        // carries (F/2)/tan 45° = 500 kN, which B 500 S with fyd = 500/1.15 = 434.78 MPa covers with 500 000/434.78 = 1150 mm²:
        // four ϕ20 bars (1256.6 mm²), laid along the tie. §6.4 gives what the struts, ties and nodes may carry (pages 98-100).
        var model = StrutAndTieTruss(load: 1000, span: 3.0, tieDepth: 1.5, fyd: 500 / 1.15);
        Assert.Equal(45.0, model.AngleDegrees, 9);
        Assert.Equal(707.107, model.Strut, 3);
        Assert.Equal(500.0, model.Tie, 9);
        Assert.Equal(1150.0, model.TieSteel * 1e6, 6);
        Assert.True(4 * Math.PI * 0.020 * 0.020 / 4 * 1e6 > model.TieSteel * 1e6);
    }

    record Strips(double Column, double Middle, double ColumnPerMetre, double MiddlePerMetre);
    record Shares(double Column, double Middle);

    /// <summary>A virtual frame's isostatic moment p a l²/8 (kN·m), p the load per unit area (kN/m²), a the frame's width and l its span (m): page 59.</summary>
    static double VirtualFrameIsostaticMoment(double p, double a, double l) => FlatSlab.IsostaticMoment(p, a, l);

    /// <summary>Figure 5.5.2.a's total moments of one span (kN·m): at its exterior support, in the span and at its interior support, for the support at each end.</summary>
    static (double Exterior, double Span, double Interior) FrameTotalMoments(string support, double mIso) => FlatSlab.TotalMoments(support switch
    {
        "end span over edge columns" => SpanEnds.OverColumns,
        "end span simply supported at the exterior" => SpanEnds.PinnedExterior,
        "interior span" => SpanEnds.Interior,
        "simply supported" => SpanEnds.SimplySupported,
        _ => throw new ArgumentException(support),
    }, mIso);

    /// <summary>The share of one of the frame's total moments that each strip resists (Table 5.5.2.a): the moments of the column strip and the middle strip, and per metre of strip width.</summary>
    static Strips StripSplit(double total, string moment, double stripWidth)
    {
        var shares = StripShares(moment);
        var (column, middle) = FlatSlab.PerMetre(total, (shares.Column, shares.Middle), stripWidth, stripWidth);
        return new(total * shares.Column, total * shares.Middle, column, middle);
    }

    /// <summary>Table 5.5.2.a's shares of the column strip and the middle strip, as fractions of the moment ("interior negative", "exterior negative" or "positive").</summary>
    static Shares StripShares(string moment)
    {
        var (column, middle) = FlatSlab.Shares(ConcreteNdp.Of(ConcreteNdpAnnexes.SpainName), moment switch
        {
            "interior negative" => FrameMoment.InteriorSupport,
            "exterior negative" => FrameMoment.ExteriorSupport,
            "positive" => FrameMoment.Span,
            _ => throw new ArgumentException(moment),
        });
        return new(column, middle);
    }

    /// <summary>The x/d under which a section needs no check of its rotation capacity for plastic analysis, by the concrete's fck in N/mm²: 5.6.1 and Anejo 19 5.6.2(2).</summary>
    static double PlasticAnalysisXuLimit(double fckMpa) => throw Missing("the plastic analysis's ductility limit");

    /// <summary>The length of a region of discontinuity of a beam under a concentrated load, and of each region of linear strains beside it (m): page 61.</summary>
    static (double Length, double LinearEach) DiscontinuityRegion(double h, double contact, double beamLength) => throw Missing("the regions of discontinuity");

    /// <summary>The strut's compression and the tie's tension (kN) of a one-load truss on two supports, the angle of its struts (degrees) and the tie's steel (m²) at fyd (MPa), as <c>analysis.strutAndTie</c> solves it.</summary>
    static (double AngleDegrees, double Strut, double Tie, double TieSteel) StrutAndTieTruss(double load, double span, double tieDepth, double fyd)
    {
        static JsonObject Node(string id, double x, double y) => new() { ["id"] = id, ["x"] = x, ["y"] = y };
        var (left, right, top) = (Node("A", 0, 0), Node("B", span, 0), Node("C", span / 2, tieDepth));
        (left["support"], right["support"], top["fy"]) = ("xy", "y", -load);
        static JsonObject Strut(string id, string from) => new() { ["id"] = id, ["from"] = from, ["to"] = "C", ["width"] = 0.25 };
        var r = LoadCaseTests.F().Session.Query("analysis.strutAndTie", new JsonObject
        {
            // The project's B 500 S and γs = 1.15 give the fyd the page works with.
            ["fck"] = 25, ["thickness"] = 0.4, ["nodes"] = new JsonArray(left, right, top), ["struts"] = new JsonArray(Strut("AC", "A"), Strut("BC", "B")),
            ["ties"] = new JsonArray(new JsonObject { ["id"] = "AB", ["from"] = "A", ["to"] = "B" }),
        })!;
        Assert.Equal(fyd, (double)r["fyd"]!, 3);
        var tie = r["ties"]![0]!;
        var steel = (double)tie["checks"]![0]!["values"]!.AsArray().Single(v => (string?)v!["name"] == "As,req")!["value"]!;
        // The strut's slope as the forces at its support give it: the reaction over the tie.
        var angle = Math.Atan2((double)r["nodes"]![0]!["ry"]!, (double)tie["force"]!) * 180 / Math.PI;
        return (angle, -(double)r["struts"]![0]!["force"]!, (double)tie["force"]!, steel / 1e6);
    }

    static NotImplementedException Missing(string what) => new($"{what} is not in the engine.");
}
