using Lapin.Analysis.Design;
using Lapin.Analysis.Solver;

namespace Lapin.Engine.Tests;

/// <summary>
/// The flexure and the span/depth checks of the CCIP's continuous one-way solid slab, <i>Worked Examples to Eurocode 2</i>
/// (Goodchild et al., CCIP-041, The Concrete Centre, December 2009), §3.2.5 "Flexural design: span", §3.2.6 "Deflection: end
/// span" and §3.2.7 "Deflection: internal span", printed pages 41-43 (the book counts printed pages, ten fewer than the PDF's).
/// The slab is the simply supported one of §3.1 made continuous: 175 mm thick, C30/37, B500, cnom = 25 mm, H12 bars, d = 144 mm,
/// over 5975 mm spans (§3.2.4, page 40), with the design moments the book takes from its Table C2 (§3.2.4, page 41): 37.8 kN·m/m
/// in the end span and at the first internal support, 27.7 kN·m/m in the internal spans and at the other supports.
/// Written to BS EN 1992-1-1:2004 and its UK National Annex, so the flexure takes the annex's αcc = 0.85 (the book's z/d tables,
/// Appendix A1). The book's "max. span" lines compare with 5795 mm where its own leff is 5975 mm (page 40): a transposition
/// that changes none of its verdicts, and these tests use 5975 mm.
/// </summary>
public class Ec2WorkedExamplesCcipContinuousSlabTests
{
    // The slab's C30/37 under the UK annex's αcc = 0.85, with the bars' axis cnom + 12/2 = 31 mm from the face (no links).
    static readonly ConcreteValues Slab = new ConcreteValues(30e6, Cover: 0.025, Bar: 0.012, Stirrup: 0, AlphaCc: 0.85);

    const double H = 0.175, Leff = 5.975, MEdEnd = 37.8, MEdInternal = 27.7;

    /// <summary>A member's forces at 21 stations from functions of x (kN, kN·m), the book's design moment held along the span.</summary>
    static ForceSet Held(double m) =>
        new("uls/test", "test", Enumerable.Range(0, 21).Select(i => Leff * i / 20)
            .Select(x => new Section(x, 0, 0, 0, 0, 0, m)).ToList(), Leff);

    static ConcreteMember Span(string system) =>
        new(1.0, H, Leff, false, Slab, Leff, Leff, ConcreteNdp.RecommendedProfile.KOf(system), $"{system} span of a continuous slab");

    static Check Get(List<Check> cs, string key) => cs.Single(c => c.Key == key);
    static double V(Check c, string name) => c.Values.Single(v => v.Name == name).Value;

    [Fact]
    public void Clause_6_1_flexure_of_the_CCIP_continuous_slab_end_span_and_first_internal_support()
    {
        // §3.2.5 a), printed page 41: d = 175 − 25 − 12/2 = 144 mm, MEd = 37.8 kN·m/m, K = 37.8/(1000 × 144² × 30) = 0.061, under
        // K' = 0.168 with x/d limited to 0.45 (0.207 without a limit, Appendix A1), so no compression steel; z = (d/2)[1 +
        // (1 − 3.53 K)^0.5] = 0.945 d = 136 mm; As = 37.8 × 10⁶/(500/1.15 × 136) = 639 mm²/m (ρ = 0.44 %), H12 @ 175 (645).
        // Lapin takes K' at the profile's xu/d = 0.45 (the book's second value) and keeps the arm unrounded: z = 135.8 mm,
        // 640.1 mm²/m, 0.2 % over the book's, which rounds z up to 136 mm.
        var d = H - Slab.Edge;
        var (area, as2, k, z) = ConcreteDesign.Bending(MEdEnd, 1.0, d, Slab.Edge, Slab);
        Assert.Equal(0.144, d, 9);
        Assert.Equal(0.060764, k, 6);
        Assert.Equal(0.061, k, 3);
        Assert.Equal(0.16728, Slab.KPrime, 5);
        Assert.Equal(0.168, Slab.KPrime, 0.001);
        Assert.True(k < Slab.KPrime);
        Assert.Equal(0, as2);
        Assert.Equal(0.135814, z, 6);
        Assert.Equal(0.94315, z / d, 5);
        // The book's closed form for the arm, with its rounded 3.53 (2/(0.85/1.5) = 3.529).
        Assert.Equal(d / 2 * (1 + Math.Sqrt(1 - 3.53 * k)), z, 4);
        Assert.Equal(640.14, area * 1e6, 2);
        Assert.Equal(639, area * 1e6, 2.0);
        Assert.Equal(0.44454, area / d * 100, 5);
        // The book's H12 @ 175 (645 mm²/m) holds the steel Lapin needs.
        Assert.True(645e-6 > area);
    }

    [Fact]
    public void Clause_6_1_flexure_of_the_CCIP_continuous_slab_internal_spans_with_and_without_z_at_most_0_95_d()
    {
        // §3.2.5 b), printed page 41: MEd = 27.7 kN·m/m, K = 0.0445; the arm of the block is above 0.95 d, so the book takes "by
        // inspection z = 0.95 d = 137 mm" and As = 27.7 × 10⁶/(500/1.15 × 137) = 465 mm²/m (ρ = 0.32 %), H12 @ 225 (502).
        // Lapin applies no cap unless the profile names one (ConcreteNdp.LeverArmMax, issue #174): the block's own arm z =
        // 0.9590 d = 138.1 mm gives 461.3 mm²/m, 0.9 % less than the book's. A profile that keeps z ≤ 0.95 d gives the book's 465.7.
        var d = H - Slab.Edge;
        Assert.Null(Slab.Ndp.LeverArmMax);
        var (area, as2, k, z) = ConcreteDesign.Bending(MEdInternal, 1.0, d, Slab.Edge, Slab);
        Assert.Equal(0.044528, k, 6);
        Assert.Equal(0, as2);
        Assert.Equal(0.138101, z, 6);
        Assert.Equal(0.95903, z / d, 5);
        Assert.Equal(461.33, area * 1e6, 2);
        Assert.Equal(0.32037, area / d * 100, 5);

        var capped = Slab with { Ndp = new ConcreteNdp("test-ccip-z-0.95d", "Test: z ≤ 0.95 d", LeverArmMax: 0.95) };
        var (areaCapped, _, kCapped, zCapped) = ConcreteDesign.Bending(MEdInternal, 1.0, d, Slab.Edge, capped);
        Assert.Equal(k, kCapped, 12);
        Assert.Equal(0.1368, zCapped, 9);
        Assert.Equal(0.95 * 0.144, zCapped, 9);
        Assert.Equal(465.72, areaCapped * 1e6, 2);
        Assert.Equal(465, areaCapped * 1e6, 1.0);
        Assert.Equal(0.32341, areaCapped / d * 100, 5);
        // Both are held by the book's H12 @ 225 (502 mm²/m).
        Assert.True(502e-6 > areaCapped);
    }

    [Fact]
    public void Clause_7_4_2_the_CCIP_continuous_slab_end_span_limit_is_N_times_K_where_no_bars_are_given()
    {
        // §3.2.6, printed page 42: ρ = 0.44 % under ρ0 = √30 × 10⁻³ = 0.55 %, so eq. 7.16a: N = 11 + 1.5 √30 (ρ0/ρ) + 3.2 √30
        // (ρ0/ρ − 1)^1.5 = 11.0 + 10.3 + 2.2 = 23.5; K = 1.3 for the end span of a continuous slab; F1 = F2 = 1.0. The book then
        // multiplies by F3 = 310/σs = 1.19 for σs = 260 MPa (H12 @ 175, 645 mm²/m provided) to an allowable l/d of 36.4, a
        // maximum span of 36.4 × 144 = 5675 mm under the 5975: "No good". H12 @ 150 (754 mm²/m) gives σs = 223, F3 = 1.39, l/d =
        // 42.5 and 6120 mm: OK. Given neither bars nor quasi-permanent moments, Lapin's row reads eq. 7.16 × K with F3 = 1 (As,req/As,prov
        // = 1 and 500/fyk = 1); the tests below it give the bars and the moments.
        var ndp = ConcreteNdp.RecommendedProfile;
        Assert.Equal(1.3, ndp.KOf("end"), 12);
        // N at the book's ρ = 0.44 %: Lapin's ρ0 is 0.5477 % where the book rounds it to 0.55 %, so 23.35 against 23.5.
        Assert.Equal(23.3505, ConcreteDesign.SpanDepth(0.0044, 0, 30, 1.0), 4);
        Assert.Equal(23.5, ConcreteDesign.SpanDepth(0.0044, 0, 30, 1.0), 0.2);

        var (checks, need) = ConcreteMembers.Check(Span("end"), [Held(MEdEnd)]);
        var deflection = Get(checks, "concrete.deflection");
        Assert.Equal(640.14, need.Bottom * 1e6, 2);
        Assert.Equal(1.3, V(deflection, "K"), 12);
        Assert.Equal(0.44454, V(deflection, "ρ"), 5);
        Assert.Equal(5.975 / 0.144, V(deflection, "L/d"), 9);
        Assert.Equal(30.0075, V(deflection, "limit"), 4);
        Assert.Equal(1.3828, deflection.Utilisation, 4);
        // The limit is the book's N × K = 23.5 × 1.3 = 30.55 within the 2 % its rounding of ρ and ρ0 moves it, with F3 = 1.
        Assert.Equal(23.5 * 1.3, V(deflection, "limit"), 0.02 * 23.5 * 1.3);
        Assert.Equal(1.0, V(deflection, "F3"), 9);
        // The slab's l/d lies between the book's two allowables: over the first trial's 36.4, which fails, and under the second's
        // 42.5, which the book's H12 @ 150 reaches. Lapin fails the slab on the first trial's verdict and cannot take the credit
        // for the extra steel, so it fails the book's final design too.
        Assert.InRange(V(deflection, "L/d"), 36.4, 42.5);
        Assert.True(deflection.Utilisation > 1);
    }

    [Fact]
    public void Clause_7_4_2_the_CCIP_continuous_slab_internal_span_passes_on_N_times_K_as_it_does_in_the_book()
    {
        // §3.2.7, printed page 43: ρ = 0.32 %, eq. 7.16a again: N = 11.0 + 14.1 + 10.7 = 35.8; K = 1.5 for an interior span;
        // F3 = 310/233 = 1.33 for H12 @ 225 (502 mm²/m); allowable l/d = 35.8 × 1.5 × 1.0 × 1.0 × 1.33 = 71.4, a maximum span of
        // 71.4 × 144 = 10 280 mm over the 5975: OK. Lapin reads N at its own ρ0 = 0.5477 % (35.58 at 0.32 %), takes K = 1.5 and
        // no F3 given no bars: 53.3 against the actual l/d of 41.5, so it passes too, with less to spare than the book's 71.4.
        var ndp = ConcreteNdp.RecommendedProfile;
        Assert.Equal(1.5, ndp.KOf("interior"), 12);
        Assert.Equal(35.5844, ConcreteDesign.SpanDepth(0.0032, 0, 30, 1.0), 4);
        Assert.Equal(35.8, ConcreteDesign.SpanDepth(0.0032, 0, 30, 1.0), 0.3);

        var (checks, need) = ConcreteMembers.Check(Span("interior"), [Held(MEdInternal)]);
        var deflection = Get(checks, "concrete.deflection");
        Assert.Equal(461.33, need.Bottom * 1e6, 2);
        Assert.Equal(1.5, V(deflection, "K"), 12);
        Assert.Equal(0.32037, V(deflection, "ρ"), 5);
        Assert.Equal(5.975 / 0.144, V(deflection, "L/d"), 9);
        Assert.Equal(53.2870, V(deflection, "limit"), 4);
        Assert.Equal(0.7787, deflection.Utilisation, 4);
        Assert.True(V(deflection, "L/d") < 71.4);
        Assert.True(deflection.Utilisation < 1);
    }

    [Fact]
    public void Clause_7_4_2_the_CCIP_continuous_slab_allowable_span_depth_is_raised_by_310_over_the_steel_stress_of_its_bars()
    {
        // §3.2.6-3.2.7, printed pages 42-43: σs = fyd (As,req/As,prov) (gk + ψ2 qk)/(γG gk + γQ qk) (1/δ), with (5.9 + 0.3 × 3.3)/12.3 =
        // 0.56 and the book's redistribution factor 1/δ = 1.08 in the end span and 1.03 in the interior (EC0 A1.2.2, the book's Table C14):
        // 434.8 × 639/645 × 0.56 × 1.08 = 260 MPa, F3 = 310/260 = 1.19 and l/d = 23.5 × 1.3 × 1.19 = 36.4 for the end span's first
        // trial H12 @ 175 (and 42.5 for H12 @ 150, 754 mm²/m: σs = 223, F3 = 1.39); 434.8 × 465/502 × 0.56 × 1.03 = 233 MPa,
        // F3 = 1.33 and l/d = 35.8 × 1.5 × 1.33 = 71.4 for the interior span's H12 @ 225 (502 mm²/m).
        // The function takes the book's δ: σsu = 434.8 × 0.56 = 243.5 MPa, and F3 is 310/σs.
        var sigmaSu = 434.8 * 0.56;
        Assert.Equal(1.19, ConcreteDesign.SteelStressFactor(ConcreteDesign.ServiceSteelStress(sigmaSu, 639, 645, 1 / 1.08), ConcreteNdp.RecommendedProfile), 2);
        Assert.Equal(1.39, ConcreteDesign.SteelStressFactor(ConcreteDesign.ServiceSteelStress(sigmaSu, 639, 754, 1 / 1.08), ConcreteNdp.RecommendedProfile), 2);
        Assert.Equal(1.33, ConcreteDesign.SteelStressFactor(ConcreteDesign.ServiceSteelStress(sigmaSu, 465, 502, 1 / 1.03), ConcreteNdp.RecommendedProfile), 2);
        Assert.Equal(36.4, 23.5 * 1.3 * 1.19, 1);
        Assert.Equal(42.5, 23.5 * 1.3 * 1.39, 1);
        Assert.Equal(71.4, 35.8 * 1.5 * 1.33, 1);
    }

    [Fact]
    public void Clause_7_4_2_the_CCIP_continuous_slab_rows_with_the_book_s_bars_and_the_quasi_permanent_moments()
    {
        // The same spans as the member's rows, with the book's bars (ConcreteMember.ProvidedBottom) and the quasi-permanent moment the book's
        // ratio makes of the design one, Mqp/MEd = 6.89/12.3 = 0.5602. Lapin's δ is 1 (no redistribution), where the book's 1/δ = 1.08 and
        // 1.03 raise its σs, so the limits read higher than the book's and the verdicts are the book's:
        //  - end span, H12 @ 175: As,req = 640.14, σs = 434.78 × 0.5602 × 640.14/645 = 241.7, F3 = 1.2825, limit 30.0075 × 1.2825 = 38.48,
        //    over the slab's 41.49: it does not pass, as the book's first trial ("No good": 36.4);
        //  - end span, H12 @ 150 (754): σs = 206.8, F3 = 1.4992, limit 44.99, and 41.49/44.99 = 0.922: it passes, as the book's second (42.5);
        //  - interior span, H12 @ 225 (502): As,req = 461.33, σs = 223.8, F3 = 1.3851, limit 53.287 × 1.3851 = 73.81 (the book's 71.4), 0.562.
        var ratio = (5.9 + 0.3 * 3.3) / 12.3;
        ForceSet Quasi(double m) => new("slsq/test", "test", Enumerable.Range(0, 21).Select(i => Leff * i / 20)
            .Select(x => new Section(x, 0, 0, 0, 0, 0, m * ratio)).ToList(), Leff);
        (Check Row, double Need) Read(string system, double moment, double provided)
        {
            var (checks, need) = ConcreteMembers.Check(Span(system) with { ProvidedBottom = provided }, [Held(moment)], [Quasi(moment)]);
            return (Get(checks, "concrete.deflection"), need.Bottom * 1e6);
        }

        var (end175, need175) = Read("end", MEdEnd, 645e-6);
        Assert.Equal(640.14, need175, 2);
        Assert.Equal(241.7138, V(end175, "σs"), 3);
        Assert.Equal(1.28251, V(end175, "F3"), 5);
        Assert.Equal(38.4849, V(end175, "limit"), 3);
        Assert.Equal(1.0782, end175.Utilisation, 4);

        var (end150, _) = Read("end", MEdEnd, 754e-6);
        Assert.Equal(206.7711, V(end150, "σs"), 3);
        Assert.Equal(1.49924, V(end150, "F3"), 5);
        Assert.Equal(44.9886, V(end150, "limit"), 3);
        Assert.Equal(0.9223, end150.Utilisation, 4);

        var (interior, needInterior) = Read("interior", MEdInternal, 502e-6);
        Assert.Equal(461.33, needInterior, 2);
        Assert.Equal(223.8176, V(interior, "σs"), 3);
        Assert.Equal(1.38506, V(interior, "F3"), 5);
        Assert.Equal(73.8054, V(interior, "limit"), 3);
        Assert.Equal(0.5622, interior.Utilisation, 4);
    }
}
