using Lapin.Analysis.Design;
using Lapin.Analysis.Solver;

namespace Lapin.Engine.Tests;

/// <summary>
/// The factors that 7.4.2(2) puts on eq. 7.16's span/depth limit (GitHub #120): F3 = 310/σs (eq. 7.17), the 0.8 of a flange wider than
/// three webs and 7/leff (8.5/leff for a flat slab) of a long span that carries partitions. The worked examples that read them
/// (the CCIP's and the JRC's, the guide of Spain) have their own tests; these own the clause itself, with the numbers worked out from
/// the clause's own wording: 310/σs of σs = 248 is 1.25, a span of 9 m is 7/9, a flange of exactly three webs is not wide.
/// The test beam is the 300 × 500 mm C30/37 one of the Spanish guide's tests: d = 454 mm, M = 337.5 kN·m needs 20.4285 cm² (ρ = 1.49989 %),
/// whose eq. 7.16b limit is 14.0002 at K = 1.
/// </summary>
public class Ec2SpanDepthFactorsTests
{
    static readonly ConcreteValues C30 = new(30e6);
    const double M = 337.5, D = 0.454;

    static ForceSet Sagging(double l, double m) =>
        new("uls/test", "test", Enumerable.Range(0, 21).Select(i =>
        {
            var x = l * i / 20;
            return new Section(x, 0, 0, 0, 0, 0, m * 4 * x * (l - x) / (l * l));
        }).ToList(), l);

    static ForceSet Hogging(double l, double m) =>
        new("slsq/test", "test", Enumerable.Range(0, 21).Select(i =>
        {
            var x = l * i / 20;
            return new Section(x, 0, 0, 0, 0, 0, -m * (1 - x / l) * (1 - x / l));
        }).ToList(), l);

    static ForceSet Quasi(ForceSet uls, double ratio) =>
        new("slsq/test", "test", uls.Sections.Select(s => s with { Mz = s.Mz * ratio }).ToList(), uls.L);

    static Check Row(ConcreteMember m, ForceSet uls, params ForceSet[] quasi) =>
        ConcreteMembers.Check(m, [uls], quasi.Length == 0 ? null : quasi.ToList()).Checks.Single(c => c.Key == "concrete.deflection");

    static double V(Check c, string name) => c.Values.Single(v => v.Name == name).Value;

    static ConcreteMember Beam(double l, double k = 1.0, string? key = "simple") =>
        new(0.3, 0.5, l, false, C30, l, l, k, "beam") { SystemKey = key };

    [Fact]
    public void Clause_7_4_2_eq_7_17_estimates_the_steel_stress_from_the_bars_the_bending_needs_and_the_ones_provided()
    {
        // Eq. 7.17: 310/σs = 500/(fyk As,req/As,prov), so σs = 310 (fyk/500) As,req/As,prov in N/mm². B500 with 80 % of the steel provided
        // is at 248 N/mm²; B400 at 198.4. As,prov = 0 is read as none given: σs = 310 (fyk/500).
        Assert.Equal(248.0, ConcreteDesign.SteelStressEq717(500, 600, 750), 9);
        Assert.Equal(198.4, ConcreteDesign.SteelStressEq717(400, 600, 750), 9);
        Assert.Equal(310.0, ConcreteDesign.SteelStressEq717(500, 600, 0), 9);
    }

    [Fact]
    public void Clause_7_4_2_the_service_stress_is_the_ultimate_one_scaled_by_the_bars_and_the_redistribution()
    {
        // The CCIP's and the JRC's σs = σsu (As,req/As,prov)/δ with σsu = fyd Mqp/MEd (the JRC flat slab's page 95): 434.78 × 20.5/36.95 =
        // 241.22 MPa, and with As,req/As,prov = 0.8 and δ = 1.05, σs = 241.22 × 0.8/1.05 = 183.79.
        Assert.Equal(241.2190, ConcreteDesign.SteelStressSu(500 / 1.15, 20.5, 36.95), 4);
        Assert.Equal(183.7859, ConcreteDesign.ServiceSteelStress(241.2190, 800, 1000, 1.05), 4);
        // δ defaults to 1, the engine having no redistribution.
        Assert.Equal(193.0, ConcreteDesign.ServiceSteelStress(241.25, 800, 1000), 9);
    }

    [Fact]
    public void Clause_7_4_2_F3_is_310_over_the_steel_stress_with_the_ceiling_and_the_exponent_the_profile_gives()
    {
        var recommended = ConcreteNdp.RecommendedProfile;
        // EN 1992-1-1 7.4.2(2): 310/σs. At σs = 310 it is 1; at 248 it is 1.25; above 310 it is under 1 (the clause sets no floor).
        Assert.Equal(1.0, ConcreteDesign.SteelStressFactor(310, recommended), 12);
        Assert.Equal(1.25, ConcreteDesign.SteelStressFactor(248, recommended), 12);
        Assert.Equal(310.0 / 372, ConcreteDesign.SteelStressFactor(372, recommended), 12);
        // No ceiling in EN: 100 MPa raises the limit 3.1 times.
        Assert.Equal(3.1, ConcreteDesign.SteelStressFactor(100, recommended), 12);
        // The UK annex's 1.5 (Table NA.5 note 5) is a profile's value.
        var capped = recommended with { SteelStressFactorMax = 1.5 };
        Assert.Equal(1.5, ConcreteDesign.SteelStressFactor(100, capped), 12);
        Assert.Equal(1.25, ConcreteDesign.SteelStressFactor(248, capped), 12);
        // Spain's guide takes the root of it (its eq. 7.16): √1.25 at 248.
        var root = recommended with { SteelStressExponent = 0.5 };
        Assert.Equal(Math.Sqrt(1.25), ConcreteDesign.SteelStressFactor(248, root), 12);
        // The ceiling is on the factor, after the exponent: the root of 3.1 is 1.7607, over the 1.5 ceiling.
        Assert.Equal(1.5, ConcreteDesign.SteelStressFactor(100, root with { SteelStressFactorMax = 1.5 }), 12);
    }

    [Fact]
    public void Clause_7_4_2_F1_is_0_8_for_a_flange_wider_than_three_webs_and_not_for_exactly_three()
    {
        var recommended = ConcreteNdp.RecommendedProfile;
        Assert.Equal(1.0, ConcreteDesign.WideFlangeFactor(1.0, recommended), 12);
        Assert.Equal(1.0, ConcreteDesign.WideFlangeFactor(3.0, recommended), 12);
        Assert.Equal(0.8, ConcreteDesign.WideFlangeFactor(3.01, recommended), 12);
        Assert.Equal(0.8, ConcreteDesign.WideFlangeFactor(6.0, recommended), 12);
        // A profile's own ratio and factor (a ribbed slab's 5.3.1 reading takes the same values): over 4 webs, 0.7.
        var own = recommended with { RibWideFlangeRatio = 4, RibWideFlangeFactor = 0.7 };
        Assert.Equal(1.0, ConcreteDesign.WideFlangeFactor(3.5, own), 12);
        Assert.Equal(0.7, ConcreteDesign.WideFlangeFactor(4.5, own), 12);
    }

    [Fact]
    public void Clause_7_4_2_F2_is_7_over_the_span_for_a_beam_over_7_m_and_8_5_over_it_for_a_flat_slab_over_8_5_m_with_partitions()
    {
        // 7.4.2(2): beams and slabs other than flat slabs spanning over 7 m that carry partitions liable to be damaged by excessive
        // deflection; flat slabs spanning over 8.5 m that carry such partitions. Without partitions the span's length does not matter.
        Assert.Equal(1.0, ConcreteDesign.LongSpanFactor(7.0, flatSlab: false, partitions: true), 12);
        Assert.Equal(7.0 / 9.0, ConcreteDesign.LongSpanFactor(9.0, flatSlab: false, partitions: true), 12);
        Assert.Equal(1.0, ConcreteDesign.LongSpanFactor(9.0, flatSlab: false, partitions: false), 12);
        Assert.Equal(1.0, ConcreteDesign.LongSpanFactor(8.5, flatSlab: true, partitions: true), 12);
        Assert.Equal(0.85, ConcreteDesign.LongSpanFactor(10.0, flatSlab: true, partitions: true), 12);
        // A flat slab of 7.5 m is under its own 8.5 m and is not read by the 7 m of the others.
        Assert.Equal(1.0, ConcreteDesign.LongSpanFactor(7.5, flatSlab: true, partitions: true), 12);
        Assert.Equal(7.0 / 7.5, ConcreteDesign.LongSpanFactor(7.5, flatSlab: false, partitions: true), 12);
    }

    [Fact]
    public void Clause_7_4_2_the_row_takes_F3_from_the_quasi_permanent_moment_at_the_governing_station_and_the_bars_of_that_face()
    {
        // Simply supported, 6.356 m (L/d = 14.0), M = 337.5 kN·m sagging, the quasi-permanent moment 0.6 of it at the same station, 23 cm²
        // of bottom bars against the 20.4285 the bending needs: σsu = 434.78 × 0.6 = 260.87, σs = 260.87 × 20.4285/23 = 231.70 MPa,
        // F3 = 1.33792, limit 14.0002 × 1.33792 = 18.7311 and utilisation 14.0/18.7311 = 0.7474.
        var l = 6.356;
        var uls = Sagging(l, M);
        var row = Row(Beam(l) with { ProvidedBottom = 23e-4 }, uls, Quasi(uls, 0.6));
        Assert.Equal(231.7033, V(row, "σs"), 3);
        Assert.Equal(1.33792, V(row, "F3"), 5);
        Assert.Equal(18.7311, V(row, "limit"), 3);
        Assert.Equal(0.7474, row.Utilisation, 4);
    }

    [Fact]
    public void Clause_7_4_2_a_cantilever_reads_its_top_bars_and_its_hogging_moment()
    {
        // A cantilever of 2.724 m (L/d = 6.0, K = 0.4: limit 5.6001 before F3) hogging 337.5 kN·m at its root, the top bars needing the
        // 20.4285 cm² of the sagging beam above: 23 cm² of top bars, and the quasi-permanent hogging 0.6 of it. The same σs, F3 and so
        // limit 5.6001 × 1.33792 = 7.4925: the bottom bars given (a wrong face) change nothing, and 6.0/7.4925 = 0.8008.
        var l = 2.724;
        var uls = new ForceSet("uls/test", "test", Hogging(l, M).Sections, l);
        var member = Beam(l, 0.4, "cantilever") with { ProvidedTop = 23e-4, ProvidedBottom = 40e-4 };
        var row = Row(member, uls, Quasi(uls, 0.6));
        Assert.Equal(231.7033, V(row, "σs"), 3);
        Assert.Equal(1.33792, V(row, "F3"), 5);
        Assert.Equal(7.4925, V(row, "limit"), 3);
        Assert.Equal(0.8008, row.Utilisation, 4);
    }

    [Fact]
    public void Clause_7_4_2_a_quasi_permanent_moment_of_the_other_sign_leaves_the_row_on_eq_7_17()
    {
        // The ultimate moment sags (bottom bars) and the quasi-permanent combination hogs there: there is no moment to scale σsu by,
        // so the row estimates by eq. 7.17 from the bars: σs = 310 × 20.4285/23 = 275.34, F3 = 1.12588, limit 15.7625, utilisation 0.8882.
        var l = 6.356;
        var uls = Sagging(l, M);
        var opposite = new ForceSet("slsq/test", "test", uls.Sections.Select(s => s with { Mz = -s.Mz * 0.3 }).ToList(), l);
        var row = Row(Beam(l) with { ProvidedBottom = 23e-4 }, uls, opposite);
        Assert.Equal(275.3408, V(row, "σs"), 3);
        Assert.Equal(1.12588, V(row, "F3"), 5);
        Assert.Equal(15.76253, V(row, "limit"), 4);
        Assert.Equal(0.8882, row.Utilisation, 4);
    }

    [Fact]
    public void Clause_7_4_2_the_row_takes_F1_from_the_flange_over_the_web_and_F2_from_the_span_and_the_partitions()
    {
        // 9 m, K = 1, the test beam's moment on a flange: 0.9 m on the 0.3 m web is 3.0 webs, not wide, F1 = 1; 0.91 m is 3.03 webs, F1 = 0.8.
        // The sagging bending takes the flange's width, so the 0.91 m flange needs 17.945 cm² (ρ = 1.3176 % on the web) and eq. 7.16b
        // gives N = 14.4154. F1: 14.4154 × 0.8 = 11.5323. Partitions on a 9 m beam: F2 = 7/9, and with both 14.4154 × 0.8 × 7/9 = 8.9696.
        var l = 9.0;
        var uls = Sagging(l, M);
        Assert.Equal(1.0, V(Row(Beam(l) with { Beff = 0.9 }, uls), "F1"), 12);
        var wide = Row(Beam(l) with { Beff = 0.91 }, uls);
        Assert.Equal(0.8, V(wide, "F1"), 12);
        Assert.Equal(11.5323, V(wide, "limit"), 3);
        var both = Row(Beam(l) with { Beff = 0.91, Partitions = true }, uls);
        Assert.Equal(7.0 / 9.0, V(both, "F2"), 12);
        Assert.Equal(8.9696, V(both, "limit"), 3);
        // The same span without partitions has no F2.
        Assert.Equal(1.0, V(wide, "F2"), 12);
    }

    [Fact]
    public void Clause_7_4_2_a_flat_slab_is_read_by_its_8_5_m_and_a_beam_of_that_span_by_its_7_m()
    {
        // 10 m, K = 1.2 (a flat slab): 16.8003; with partitions F2 = 8.5/10 = 0.85 and the limit 14.2803; the same span as a beam (K = 1)
        // would take 7/10.
        var l = 10.0;
        var uls = Sagging(l, M);
        var flat = Row(Beam(l, 1.2, "flat") with { Partitions = true }, uls);
        Assert.Equal(0.85, V(flat, "F2"), 12);
        Assert.Equal(14.2802, V(flat, "limit"), 3);
        var beam = Row(Beam(l) with { Partitions = true }, uls);
        Assert.Equal(0.7, V(beam, "F2"), 12);
    }

    [Fact]
    public void Clause_7_4_2_a_lightly_loaded_beam_is_credited_for_the_minimum_steel_it_gets_beyond_what_its_bending_needs()
    {
        // 6.356 m (L/d = 14.0) with M = 30 kN·m: the bending alone needs 1.5387 cm² but As,min = 0.26 × 2.8965/500 × 300 × 454 = 2.0514 cm²
        // governs the bars (ρ = 0.1506 %, eq. 7.16a 115.912 at K = 1). With no bars given As,prov is that 2.0514 cm², and with the quasi-permanent
        // moment 0.7 of M, σs = 434.78 × 0.7 × 1.5387/2.0514 = 228.29 MPa and F3 = 1.35794, limit 157.402 and utilisation 0.08894.
        // With 2.5 cm² laid: σs = 187.32, F3 = 1.65490, limit 191.823, utilisation 0.07298.
        var l = 6.356;
        var uls = Sagging(l, 30);
        var unspecified = Row(Beam(l), uls, Quasi(uls, 0.7));
        Assert.Equal(228.2866, V(unspecified, "σs"), 3);
        Assert.Equal(1.35794, V(unspecified, "F3"), 5);
        Assert.Equal(157.402, V(unspecified, "limit"), 2);
        Assert.Equal(0.08894, unspecified.Utilisation, 5);
        var laid = Row(Beam(l) with { ProvidedBottom = 2.5e-4 }, uls, Quasi(uls, 0.7));
        Assert.Equal(187.3223, V(laid, "σs"), 3);
        Assert.Equal(1.65490, V(laid, "F3"), 5);
        Assert.Equal(191.823, V(laid, "limit"), 2);
        Assert.Equal(0.07298, laid.Utilisation, 5);
    }

    [Fact]
    public void Clause_7_4_2_a_member_that_needs_no_steel_takes_no_gain_from_eq_7_17()
    {
        // A rules pack may give As,min no ratio and no floor (0 is in their ranges), and a beam with no moment then needs no steel at all:
        // As,req nought would read σs 0 and F3 without bound, an infinite limit that the row's JSON cannot carry. The row reads B500's
        // 310 N/mm² of eq. 7.17 with As,req = As,prov instead: F3 = 1.
        var noLeast = C30 with { Ndp = ConcreteNdp.RecommendedProfile with { AsMinRatio = 0, AsMinFloor = 0 } };
        var m = new ConcreteMember(0.3, 0.5, 6.0, false, noLeast, 6.0, 6.0, 1.0, "beam") { SystemKey = "simple" };
        var row = Row(m, Sagging(6.0, 0));
        Assert.Equal(1.0, V(row, "F3"), 12);
        Assert.Equal(310.0, V(row, "σs"), 9);
        Assert.True(double.IsFinite(V(row, "limit")));
        // The same with the recommended As,min: the 2.0514 cm² the beam gets (ρ = 0.1506 %) are not credited against a bending that needs none.
        var minimum = Row(Beam(6.0), Sagging(6.0, 0));
        Assert.Equal(1.0, V(minimum, "F3"), 12);
        Assert.Equal(310.0, V(minimum, "σs"), 9);
        Assert.True(double.IsFinite(V(minimum, "limit")));
    }

    [Fact]
    public void Clause_7_4_2_a_member_that_hogs_only_is_read_at_its_top_face_where_both_faces_need_the_same_minimum()
    {
        // The beam of the lightly loaded test turned over: hogging 30 kN·m at its root bends the top face (1.5387 cm²), and both faces get
        // As,min = 2.0514 cm², so the needs tie. The face is then the one of the larger moment, the top, not the bottom that a tie went to:
        // with 2.5 cm² of top bars laid and the quasi-permanent moment 0.7 of M, σs = 434.78 × 0.7 × 1.5387/2.5 = 187.32 MPa, F3 = 1.65490,
        // limit 191.823 and utilisation 0.07298, the numbers of the same member sagging with its bottom bars laid.
        var l = 6.356;
        var uls = Hogging(l, 30);
        var row = Row(Beam(l) with { ProvidedTop = 2.5e-4 }, uls, Quasi(uls, 0.7));
        Assert.Equal(187.3223, V(row, "σs"), 3);
        Assert.Equal(1.65490, V(row, "F3"), 5);
        Assert.Equal(191.823, V(row, "limit"), 2);
        Assert.Equal(0.07298, row.Utilisation, 5);
        // The bars laid on the other face are not read.
        var wrongFace = Row(Beam(l) with { ProvidedTop = 2.5e-4, ProvidedBottom = 9e-4 }, uls, Quasi(uls, 0.7));
        Assert.Equal(187.3223, V(wrongFace, "σs"), 3);
    }
}
