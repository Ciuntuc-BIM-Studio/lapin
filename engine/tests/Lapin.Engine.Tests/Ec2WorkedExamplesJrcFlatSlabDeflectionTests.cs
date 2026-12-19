using Lapin.Analysis.Design;
using Lapin.Analysis.Solver;

namespace Lapin.Engine.Tests;

/// <summary>
/// The span/depth control of EN 1992-1-1 7.4.2 (eq. 7.16a/b, Table 7.4N) against the JRC's worked example "Eurocode 2: design
/// of concrete buildings", §3.3.1.4 "Flat slab", printed page 95 (with the tabulated K values of §3.3.1.2, Table 3.3.1, page 94,
/// and the steel stress of §3.3.1.3, page 94, it leans on): the 210 mm flat slab, C25/30, d = 172 mm, whose mid-span A-B strip
/// in the Y direction needs ρ = 0.56 % (§3.2.2.2, page 70) over the longer span ly = 7125 − 125 − 100 = 6900 mm.
/// </summary>
public class Ec2WorkedExamplesJrcFlatSlabDeflectionTests
{
    /// <summary>K of a flat slab, Table 7.4N: the recommended profile's, which is the JRC's 1.2 (Table 3.3.1, page 94).</summary>
    static readonly double KFlat = ConcreteNdp.RecommendedProfile.KOf("flat");

    // The JRC's flat slab: h = 210 mm, d_y = 210 − 30 − 16/2 = 172 mm (page 71), the strip of the hidden beam 1500 mm wide
    // (page 69), the longer span ly = 7125 − 125 − 100 = 6900 mm (page 95), the C25/30 of the punching check on page 72.
    const double H = 0.21, StripWidth = 1.5, Ly = 6.9;
    static readonly ConcreteValues SlabC = new ConcreteValues(25e6, Cover: 0.030, Bar: 0.016, Stirrup: 0.0);

    /// <summary>A sagging parabola of moment M (kN·m) at mid-span over a span l, at 21 stations.</summary>
    static ForceSet Parabola(string key, double l, double m) =>
        new(key, "test", Enumerable.Range(0, 21).Select(i => l * i / 20)
            .Select(x => new Section(x, 0, 0, 0, 0, 0, 4 * m * x * (l - x) / (l * l))).ToList(), l);

    static Check Get(List<Check> cs, string key) => cs.Single(c => c.Key == key);
    static double V(Check c, string name) => c.Values.Single(v => v.Name == name).Value;

    [Fact]
    public void Clause_7_4_2_flat_slab_row_of_the_JRC_Table_3_3_1_at_C30_37()
    {
        // Table 3.3.1 (JRC §3.3.1.2, page 94) is drawn for C30/37 and σs = 310 MPa: the flat slab's K = 1.2 gives the l/d it
        // prints, 24 at ρ = 0.5 % and 17 at ρ = 1.5 %. ρ0 = √30·10⁻³ = 0.5477 %, so ρ = 0.5 % is below it (eq. 3.48) and 1.5 % above
        // (eq. 3.49, with no compression steel):
        //   0.5 %: 1.2·[11 + 1.5·√30·(0.5477/0.5) + 3.2·√30·(0.5477/0.5 − 1)^1.5] = 1.2·20.5168 = 24.6202
        //   1.5 %: 1.2·[11 + 1.5·√30·(0.5477/1.5)] = 1.2·14 = 16.8
        // The table prints them as whole numbers: 24 for 24.62 and 17 for 16.80.
        Assert.Equal(1.2, KFlat, 12);
        var low = ConcreteDesign.SpanDepth(0.005, 0, 30, KFlat);
        var high = ConcreteDesign.SpanDepth(0.015, 0, 30, KFlat);
        Assert.Equal(24.6202, low, 4);
        Assert.Equal(16.8, high, 4);
        Assert.InRange(low, 24 - 1, 24 + 1);
        Assert.InRange(high, 17 - 1, 17 + 1);
    }

    [Fact]
    public void Clause_7_4_2_the_slabs_own_C25_30_gives_a_lower_limit_than_the_C30_37_24_the_JRC_reads()
    {
        // JRC §3.3.1.4 (page 95) takes "l/d = 24" from Table 3.3.1 for its C25/30 slab at ρ = 0.5 %. Eq. 3.48/3.49 with the
        // slab's own fck = 25 MPa has ρ0 = 0.5 % exactly, so ρ = 0.5 % sits on the join of the two branches (both give
        // 1.2·(11 + 1.5·√25) = 22.2), and at the ρ = 0.56 % the JRC's ULS design needs (page 70) eq. 3.49 gives
        // 1.2·(11 + 1.5·5·0.5/0.56) = 21.2357. The engine uses the slab's own class: 22.2 and 21.2357, below the table's 24.
        Assert.Equal(22.2, ConcreteDesign.SpanDepth(0.005, 0, 25, KFlat), 4);
        Assert.Equal(21.2357, ConcreteDesign.SpanDepth(0.0056, 0, 25, KFlat), 4);
        Assert.True(ConcreteDesign.SpanDepth(0.005, 0, 25, KFlat) < ConcreteDesign.SpanDepth(0.005, 0, 30, KFlat));
    }

    [Fact]
    public void Clause_7_4_2_actual_span_depth_of_the_JRC_flat_slab_strip_is_40_1()
    {
        // JRC §3.3.1.4 (page 95): a flat slab is checked over its longer span, ly = 7125 − 125 − 100 = 6900 mm, so the actual
        // l/d is 6900/172 = 40.1. The member check reads that l/d from the strip's span and d = h − edge = 172 mm.
        //
        // The strip's mid-span A-B moment is 96 kN·m on 1500 mm (§3.2.2.2, page 70: 96/143 = 0.67 of the support's ρ = 0.83 %):
        // K = 96/(1.5·0.172²·16667) = 0.12980, z = 0.172·(0.5 + √(0.25 − 0.12980/2)) = 0.16000 m, As = 96/(434783·0.16) =
        // 1380.0 mm², ρ = 1380/(1500·172) = 0.5349 %. The JRC prints 0.56 % there because it scales the support's ρ by 0.67 at the
        // support's own arm z/d = 0.891; the engine takes the arm of this moment (z/d = 0.930), 4.5 % less steel.
        var strip = new ConcreteMember(StripWidth, H, Ly, false, SlabC, Ly, Ly, KFlat, "flat slab");
        var (checks, need) = ConcreteMembers.Check(strip, [Parabola("uls/test", Ly, 96)]);
        var defl = Get(checks, "concrete.deflection");
        Assert.Equal(40.1163, V(defl, "L/d"), 4);
        Assert.Equal(1.2, V(defl, "K"), 12);
        Assert.Equal(1380.0, need.Bottom * 1e6, 1);
        Assert.Equal(0.53488, V(defl, "ρ"), 5);
        Assert.Equal(0.56, V(defl, "ρ"), 0.03);
        // Its limit is 7.16 on that ρ with the slab's C25/30: 1.2·(11 + 1.5·5·0.5/0.53488) = 21.6130, with no 310/σs factor.
        Assert.Equal(21.6130, V(defl, "limit"), 4);
        Assert.Equal(1.8561, defl.Utilisation, 4);
        Assert.Contains("7.4.2", defl.Clause);
    }

    [Fact(Skip = "Gap: the span/depth row applies eq. 7.16 only, 'without the 310/σs and long-span factors (7.17)'; the engine has no steel-stress factor and no As,req/As,prov. JRC §3.3.1.4 p. 95 needs both. The 27.776 below takes σs as the book's approximation fyd·Mqp/MEd; a σs worked from the cracked section would differ, so this expected value holds only for an implementation that uses that approximation.")]
    public void Clause_7_4_2_the_flat_slab_limit_is_raised_by_310_over_the_steel_stress()
    {
        // JRC §3.3.1.3-3.3.1.4 (pages 94-95): the quasi-permanent steel stress is taken as σs = fyd·MEk/MEd = 435·20.5/36.95 =
        // 241 MPa, so eq. 7.16's limit is multiplied by 310/σs (eq. 3.50, EN 1992-1-1 eq. 7.17): the JRC's 24 becomes
        // 24·310/241 = 30.9, against the actual 40.1; the book reads the difference, 40.1/30.9 − 1 = 30 %, as the increase the
        // longitudinal reinforcement needs, ρ = 0.5·1.30 = 0.65 % > 0.56 %. On the slab's own C25/30 and the strip's
        // ρ = 0.5349 % (the test above) the same factor 310/241.2 = 1.2851 on 21.6130 gives 27.7758, utilisation
        // 40.1163/27.7758 = 1.4443. The quasi-permanent moment that gives σs is the JRC's 0.5548 of the ULS moment: 53.261 of
        // 96 kN·m. σs is the book's fyd·Mqp/MEd, which assumes one lever arm for both moments and As,prov = As,req; an engine
        // that works σs from the cracked section under the quasi-permanent moment gets another σs and so another limit than 27.7758.
        var strip = new ConcreteMember(StripWidth, H, Ly, false, SlabC, Ly, Ly, KFlat, "flat slab");
        var qp = Parabola("slsq/test", Ly, 96 * 20.5 / 36.95);
        var (checks, _) = ConcreteMembers.Check(strip, [Parabola("uls/test", Ly, 96)], [qp], "XC2");
        var defl = Get(checks, "concrete.deflection");
        Assert.Equal(27.7758, V(defl, "limit"), 3);
        Assert.Equal(1.4443, defl.Utilisation, 3);
    }
}
