using System.Text.Json.Nodes;
using Lapin.Analysis.Design;
using Lapin.Analysis.Solver;
using Lapin.Rebar;

namespace Lapin.Engine.Tests;

/// <summary>
/// Section 4.2, the heavily loaded L-beam, of the CCIP's <i>Worked Examples to Eurocode 2</i> (Goodchild et al., CCIP-041, The
/// Concrete Centre, December 2009), printed pages 104-118 (the book counts ten fewer than the PDF): a two-span edge beam, 9.0 m
/// and 8.0 m, on 350 mm square columns, C30/37, B500, with a storage load, written to BS EN 1992-1-1:2004 and its UK National
/// Annex. Its flexure takes the UK annex's αcc = 0.85 and a lever arm of at most 0.95 d (Appendix A1), so the tests that bend a
/// section take <c>C30Uk</c> and, where the cap matters, a profile that keeps it; its shear takes αcc = 1.0 (fcd = 20),
/// which the recommended profile has. A bar's d is the depth less cover, link and half a bar (<c>ConcreteValues.Edge</c>),
/// the book's 750 − 35 − 10 − 32/2 = 689 mm.
/// <para>
/// The Spanish values that bear on the block are the Código Estructural's Anejo 19 (BOE 190, 10.8.2021). It takes αcc = 1.00
/// (3.1.6(1), p. 98313), which is the recommended profile's, so each flexure test also reads the section with it. Its minimum
/// moment at a support in monolithic construction is β1 = 0.15 of the span's (9.2.1.2(1), p. 98424), where the UK annex's
/// 0.25 is the book's. Its redistribution limit is 5.5(4)'s k1 = 0.44 and k2 = 1.25 (0.6 + 0.0014/εcu2) (p. 98336), not the
/// UK annex's 0.4 and 1.0, so the book's 15 % at support B would limit xu/d to 0.328 and not 0.45. Its 7.4.2(2) and 8.4.2 are the
/// clauses the book uses (pp. 98402 and 98407). The CTE's DB-SE tables for a storage floor's ψ are not in the PDFs at hand, so
/// the load test pins EN 1990 Table A1.1's category E (ψ0 = 1.0), which Lapin takes for storage.
/// </para>
/// <para>
/// Four things the book does are not what Lapin makes: the cover and fire axis distance (4.2.2), the frame analysis with its
/// 15 % redistribution and alternate-span arrangement (4.2.4), the bars' clear spacing and layers (4.2.6) and the shear at d from
/// the support's face (6.2.1(8)); the first three have a test, skipped, that names the gap and holds the book's figures, and the
/// last is recorded in the shear test, where Lapin reads the larger shear at the support's axis. The U-bars' anchorage by the
/// stress they carry (4.2.5) is <see cref="BarAnchorage"/>'s and runs. Two more are differences in what an existing check takes, recorded where they arise: the
/// minimum moment at a support (4.2.5) and the flange and long-span factors of the span/depth ratio (4.2.6).
/// </para>
/// </summary>
public class Ec2WorkedExamplesCcipLBeamTests
{
    // C30/37 under the recommended profile (γc 1.5, γs 1.15, αcc 1.0): the Spanish αcc, and the book's own for shear.
    static readonly ConcreteValues C30 = new(30e6);
    // The same concrete under the UK annex's αcc = 0.85, which the book's flexure and z/d tables are drawn with.
    static readonly ConcreteValues C30Uk = C30 with { AlphaCc = 0.85 };

    // The book's z ≤ 0.95 d (Appendix A1), a profile's choice that the recommended one does not make.
    static ConcreteValues Capped(ConcreteValues c) => c with { Ndp = ConcreteNdp.RecommendedProfile with { LeverArmMax = 0.95 } };

    // The web's bars as the book lays them: 35 mm cover to the link, H32 bars, d = 750 − 35 − link − 16. The link is 10 mm
    // everywhere but at support B, where the book allows for the slab's H12 over it (d = 687 mm).
    static ConcreteValues Bars(ConcreteValues c, double link = 0.010) => c with { Cover = 0.035, Bar = 0.032, Stirrup = link };

    const double D = 0.689, DB = 0.687;
    const double Bw = 0.35, H = 0.75;
    // The book's design load on the UDL, 1.35 × 46.0 + 1.5 × 63.3 = 157.1 kN/m (printed), and at d from a 350 mm column face.
    const double Udl = 157.1, FromFace = 0.350 / 2 + 0.689;

    /// <summary>A member's forces at 21 stations from functions of x (kN, kN·m); Mz positive when sagging.</summary>
    static ForceSet Set(double l, Func<double, double> mz, Func<double, double> vy) =>
        new("uls/test", "test", Enumerable.Range(0, 21).Select(i => l * i / 20)
            .Select(x => new Section(x, 0, vy(x), 0, 0, 0, mz(x))).ToList(), l);

    static Check Get(List<Check> cs, string key) => cs.Single(c => c.Key == key);
    static double V(Check c, string name) => c.Values.Single(v => v.Name == name).Value;

    static ConcreteMember Beam(ConcreteValues c, double l, double beff = 0, double k = 1.3) =>
        new(Bw, H, l, false, c, l, l, k, "end span of a continuous beam") { Beff = beff };

    // ── 4.2.1 and 4.2.3, the actions and their combination (pp. 104 and 106) ──

    sealed record Combo(string Kind, Dictionary<string, double> Factors);

    static string AddCase(Fixture f, string code, string actionType, string? category = null)
    {
        var a = new JsonObject { ["name"] = code, ["code"] = code, ["actionType"] = actionType };
        if (category != null) a["category"] = category;
        return (string)f.Run("analysis.addCase", a)!["id"]!;
    }

    static void Line(Fixture f, string caseId, double x1, double x2, double kNm) =>
        f.Run("analysis.addLineLoad", new JsonObject { ["storeyId"] = f.Storey, ["a"] = new JsonArray(x1, 0), ["b"] = new JsonArray(x2, 0), ["value"] = kNm, ["caseId"] = caseId });

    static void Point(Fixture f, string caseId, double x, double kN) =>
        f.Run("analysis.addPointLoad", new JsonObject { ["storeyId"] = f.Storey, ["at"] = new JsonArray(x, 0), ["value"] = kN, ["caseId"] = caseId });

    [Fact]
    public void Exp_6_10a_is_critical_for_the_CCIP_L_beams_storage_loads()
    {
        // §4.2.1 and §4.2.3, printed pages 104 and 106: gk = 46.0 kN/m and a 88.7 kN point load, qk = 63.3 kN/m and a 138.7 kN point
        // load, all from storage, the point load independent of the UDL and 2000 mm from B in span AB. "As loads are from storage,
        // Exp. (6.10a) is critical": storage is EN 1990 category E, ψ0 = 1.0, so 6.10a is 1.35 gk + 1.5 qk = 1.35 × 46.0 + 1.5 × 63.3
        // = 157.05, which the book prints as 157.1 on page 115, and its point load 1.35 × 88.7 + 1.5 × 138.7 = 327.8 kN. 6.10b with
        // the UK ξ = 0.925 is 1.24875 × 46.0 + 1.5 × 63.3 = 152.39, less, as the book says. Lapin keeps ξ·γG,sup to four decimals
        // (1.2488), which gives 152.3948.
        var f = LoadCaseTests.F();
        f.Run("analysis.setCombinationOptions", new JsonObject { ["set"] = "en", ["expression"] = "6.10ab", ["xi"] = 0.925 });
        var g = AddCase(f, "G1", "PERMANENT_G");
        var qu = AddCase(f, "Q-U", "VARIABLE_Q", "E1");
        var qp = AddCase(f, "Q-P", "VARIABLE_Q", "E1");
        Line(f, g, 0, 17, 46.0);
        Line(f, qu, 0, 17, 63.3);
        Point(f, g, 7, 88.7);
        Point(f, qp, 7, 138.7);

        var totals = f.Session.Query("analysis.loads", [])!["cases"]!.AsArray().ToDictionary(c => (string)c!["code"]!, c => (double)c!["total"]!);
        Assert.Equal(46.0 * 17 + 88.7, totals["G1"], 6);
        Assert.Equal(63.3 * 17, totals["Q-U"], 6);
        Assert.Equal(138.7, totals["Q-P"], 6);

        var combos = f.Session.Query("analysis.combinations", [])!["combinations"]!.AsArray()
            .Select(c => new Combo((string)c!["kind"]!, c["factors"]!.AsArray().ToDictionary(x => (string)x!["code"]!, x => (double)x!["factor"]!)))
            .Where(c => c.Kind == "uls").ToList();
        var a = combos.Single(c => c.Factors.Count == 3 && c.Factors.TryGetValue("G1", out var g1) && Math.Abs(g1 - 1.35) < 1e-9);
        Assert.Equal(1.5, a.Factors["Q-U"], 9);
        Assert.Equal(1.5, a.Factors["Q-P"], 9);
        var b = combos.First(c => c.Factors.TryGetValue("G1", out var g1) && Math.Abs(g1 - 1.2488) < 1e-9);
        Assert.Equal(1.5, b.Factors["Q-U"], 9);

        double OnUdl(Combo c) => c.Factors["G1"] * 46.0 + c.Factors["Q-U"] * 63.3;
        Assert.Equal(157.05, OnUdl(a), 6);
        Assert.Equal(157.1, OnUdl(a), 0.0501);
        Assert.Equal(152.3948, OnUdl(b), 6);
        Assert.True(OnUdl(a) > OnUdl(b));
        Assert.Equal(327.795, a.Factors["G1"] * 88.7 + a.Factors["Q-P"] * 138.7, 6);

        // Figure 4.8 (p. 107): the redistributed shears at A and at B on the left sum to the load of span AB, 157.05 × 9.0 + 327.8 =
        // 1741.2 kN, against the book's 646 + 1098 = 1744 kN, 0.16 % more. (Those of span BC, 794 + 499, are 2.9 % over the
        // 157.05 × 8.0 the page's loads make; the book does not say what else it loads there, so that span is not pinned.)
        var spanAb = OnUdl(a) * 9.0 + 327.795;
        Assert.Equal(1741.245, spanAb, 3);
        Assert.InRange((646 + 1098) / spanAb - 1, 0.0015, 0.0017);
    }

    // ── 4.2.5 to 4.2.8, the effective flange (pp. 107, 109-110, 113-115) ──

    [Fact]
    public void Clause_5_3_2_1_the_CCIP_L_beam_flange_in_each_span_and_over_support_B()
    {
        // The edge beam has a slab on one side only: b1 = (7000 − 350)/2 = 3325 mm, b2 = 0.
        // Support A, §4.2.5, page 107: l0 = 0 there (Figure 4.11), so b_eff = b_w = 350 mm.
        Assert.Equal(0.35, ConcreteDesign.EffectiveFlange(3.325, 0, Bw, 0), 9);
        // Span AB, §4.2.6, pages 109-110: l0 = 0.85 × 9000 = 7650 mm, 0.2 × 3325 + 0.1 × 7650 = 1430 ≤ 0.2 l0 = 1530 ≤ 3325, so
        // b_eff = 1430 + 350 = 1780 mm. The page's footnote takes l0 = 7200 from the analysis: 665 + 720 = 1385 ≤ 1440, b = 1735 mm.
        Assert.Equal(1.78, ConcreteDesign.EffectiveFlange(3.325, 0, Bw, 0.85 * 9.0), 9);
        Assert.Equal(1.735, ConcreteDesign.EffectiveFlange(3.325, 0, Bw, 7.2), 9);
        // Support B, §4.2.7, pages 113-114: l0 = 0.15 (9000 + 8000) = 2550 mm, 920 ≤ 510 ≤ 3325, so 0.2 l0 = 510 governs and the
        // top bars spread over 510 + 350 = 860 mm (9.2.1.2(2)).
        Assert.Equal(0.86, ConcreteDesign.EffectiveFlange(3.325, 0, Bw, 0.15 * (9.0 + 8.0)), 9);
        // Span BC, §4.2.8, pages 114-115: l0 = 0.85 × 8000 = 6800 mm, 0.2 × 3325 + 0.1 × 6800 = 665 + 680 = 1345 ≤ 0.2 l0 = 1360 ≤
        // 3325. The expression takes the least of the three, 1345, and Lapin's b_eff is 1695 mm; the book prints 1360 and 1710. It
        // is a slip: its span AB line takes the least (1430 of 1430 ≤ 1530), and 1345 satisfies its own limits.
        var bc = ConcreteDesign.EffectiveFlange(3.325, 0, Bw, 0.85 * 8.0);
        Assert.Equal(1.695, bc, 9);
        Assert.Equal(1.71, 1.36 + 0.35, 9);
        Assert.Equal(0.015, 1.71 - bc, 9);
    }

    // ── 4.2.5, support A (pp. 107-109) ──

    [Fact]
    public void Clause_6_1_the_CCIP_L_beam_support_A_is_designed_for_the_annexs_minimum_moment_which_Lapin_does_not_take()
    {
        // §4.2.5, page 107: MEd = 195 kN·m hogging, but MEd,min = 0.25 × 1148 = 287 kN·m (9.2.1.2(1), the UK annex's β1 = 0.25),
        // on the web b = 350 mm, d = 689 mm: K = 287/(0.350 × 0.689² × 30 000) = 0.058, z = (d/2)(1 + √(1 − 3.53 K)) = 652 mm
        // (under 0.95 d = 654), As = 287/(434.8 × 0.652) = 1012 mm²: 2 H32 U-bars (1608 mm²).
        var c = Bars(C30Uk);
        var (area, as2, k, z) = ConcreteDesign.Bending(287, Bw, D, c.Edge, c);
        Assert.Equal(0.061, c.Edge, 9);
        Assert.Equal(0.689, H - c.Edge, 9);
        Assert.Equal(0.167280, c.KPrime, 6);
        Assert.Equal(0.057578, k, 6);
        Assert.Equal(0.652010, z, 6);
        Assert.Equal(1012.41, area * 1e6, 2);
        Assert.Equal(0, as2);
        Assert.True(area * 1e6 < 1608);
        // The Código Estructural's αcc = 1.0 (p. 98313): K' = 0.197 and z = 0.6578 m, As = 1003 mm², 0.9 % less.
        Assert.Equal(1003.44, ConcreteDesign.Bending(287, Bw, D, c.Edge, Bars(C30)).As * 1e6, 2);

        // Lapin's check reads the moment the analysis gives, 195 kN·m, and no minimum for partial fixity: the top bars it asks
        // are 675 mm², two thirds of the book's. (As,min = 0.26 fctm/fyk bt d = 363 mm² does not govern.)
        var l = 4.0;
        var (checks, need) = ConcreteMembers.Check(Beam(c, l), [Set(l, x => -195.0 * (1 - x / l), x => 646 - Udl * x)]);
        Assert.Equal(675.11, need.Top * 1e6, 2);
        Assert.Equal(-195, V(Get(checks, "concrete.bending"), "MEd"), 9);
        Assert.Equal(3.6321, V(Get(checks, "concrete.bending"), "As,min"), 4);
        // The minimum moment under the Código Estructural's β1 = 0.15 (p. 98424): 0.15 × 1148 = 172.2 kN·m, As = 594 mm² on the
        // UK annex's αcc and 591 on its own, both under the 675 mm² the analysis moment already asks of Lapin.
        Assert.Equal(172.2, 0.15 * 1148, 9);
        Assert.Equal(593.51, ConcreteDesign.Bending(172.2, Bw, D, c.Edge, c).As * 1e6, 2);
        Assert.Equal(590.55, ConcreteDesign.Bending(172.2, Bw, D, c.Edge, Bars(C30)).As * 1e6, 2);

        // §4.2.9, page 115: support C "by inspection" takes 2 H25 U-bars (982 mm²); its minimum moment 0.25 × 684 = 171 kN·m asks
        // 589 mm², which they cover.
        var atC = ConcreteDesign.Bending(0.25 * 684, Bw, D, c.Edge, c).As * 1e6;
        Assert.Equal(589.24, atC, 2);
        Assert.Equal(981.75, 2 * Math.PI * 12.5 * 12.5, 2);
        Assert.True(atC < 2 * Math.PI * 12.5 * 12.5);
    }

    [Fact]
    public void Clause_8_4_4_the_CCIP_L_beam_U_bar_anchorage_at_the_stress_it_carries_is_shorter_than_Lapins_full_stress_length()
    {
        // §4.2.5, pages 108-109: the 2 H32 U-bars carry σsd = 434.8 × 1012/1608 = 274 MPa, fbd = 2.25 η1 η2 fctd with η1 = η2 =
        // 1.0 and fctd = 2.0/1.5 = 1.33 MPa (fctk,0.05 of Table 3.1 rounded), so fbd = 3.0 MPa and lb,rqd = (32/4)(274/3.0) =
        // 731 mm, under the 1006 mm the bars have into the column. The page's footnote reads 900 mm from a published table.
        Assert.Equal(273.63, 434.783 * 1012.0 / 1608, 2);
        Assert.Equal(731, 32.0 / 4 * (274 / 3.0), 0);
        // lb,min = max(0.3 lb,rqd; 10 φ; 100 mm): the page prints 250 mm, which is the 10 φ of a 25 mm bar; for H32 it is 320 mm
        // (0.3 × 731 = 219), under the 731 mm either way.
        Assert.Equal(320, Math.Max(0.3 * 731, Math.Max(10 * 32.0, 100)), 9);
        // Lapin has one anchorage length, for a pile's bars into the footing (PileBars.Lbd), and it takes σsd = fyd: the bar
        // fully stressed. Its fctd is 0.7 × 0.30 × 30^(2/3)/1.5 = 1.352 MPa, so fbd = 3.041 MPa and lb,rqd = 8 × 434.8/3.041 =
        // 1144 mm, 56 % over the book's 731 mm for the stress these bars carry. At the book's σsd the same fbd gives 721 mm, the
        // 1.4 % that is Lapin's fctd over the table's rounded 1.33.
        var c = C30;
        Assert.Equal(1.351685, c.Fctd, 6);
        Assert.Equal(1.143679, PileBars.Lbd(0.032, "B500C", 30), 6);
        Assert.Equal(0.720746, PileBars.Lbd(0.032, "B500C", 30) * 274.0 / 434.783, 5);
    }

    // ── 4.2.6, span AB (pp. 109-112) ──

    [Fact]
    public void Clause_6_1_flexure_of_the_CCIP_L_beam_span_AB()
    {
        // §4.2.6, pages 109-111: MEd = 1148 kN·m on b = 1780 mm, d = 689 mm: K = 0.045, z = 661 mm over 0.95 d = 654, so z = 654 mm
        // and As = 1148/(434.8 × 0.654) = 4037 mm²: the neutral axis is in the flange (x < 1.25 hf, hf 300 mm), a rectangle.
        // Lapin's recommended profile keeps no cap on z, so it takes the block's own arm 0.6603 m and asks 3999 mm², 1 % less;
        // a profile that keeps the cap gives z = 0.95 d = 0.65455 m and 4034 mm², the book's 4037 to its rounded 654 mm.
        var c = Bars(C30Uk);
        var open = ConcreteDesign.Bending(1148, 1.78, D, c.Edge, c);
        Assert.Equal(0.045286, open.K, 6);
        Assert.Equal(0.660271, open.Z, 6);
        Assert.Equal(3998.96, open.As * 1e6, 2);
        Assert.Equal(0, open.As2);
        var capped = ConcreteDesign.Bending(1148, 1.78, D, c.Edge, Capped(c));
        Assert.Equal(0.65455, capped.Z, 9);
        Assert.Equal(4033.92, capped.As * 1e6, 2);
        // The Código Estructural's αcc = 1.0: z = 0.6647 m and As = 3972 mm².
        Assert.Equal(3972.05, ConcreteDesign.Bending(1148, 1.78, D, c.Edge, Bars(C30)).As * 1e6, 2);

        // The book then finds that 5 H32 do not fit one layer (see the skipped test below) and takes 4 H32 + 2 H32 in a second
        // layer, d = 750 − 35 − 10 − 16 − 0.333 × 2 × 32 = 668 mm: K = 0.048, z = 639 over 0.95 d = 635 mm, As = 4158 mm², which
        // 4 H32 + 2 H32 (4824 mm²) cover. Lapin's section has one layer, so d is given here: the same arithmetic, 0.6346 m capped
        // and 4161 mm², 0.1 % over the book's.
        var two = ConcreteDesign.Bending(1148, 1.78, 0.668, c.Edge, Capped(c));
        Assert.Equal(0.048178, two.K, 6);
        Assert.Equal(0.6346, two.Z, 9);
        Assert.Equal(4160.73, two.As * 1e6, 2);
        Assert.Equal(4825.49, 6 * Math.PI * 16 * 16, 2);
        Assert.True(two.As * 1e6 < 6 * Math.PI * 16 * 16);

        // The same span as a member, on the effective flange the slab gives it: Lapin's bending check reads b_eff, K and z, and
        // the bottom bars are the 3999 mm² of the recommended profile.
        var l = 9.0;
        var (checks, need) = ConcreteMembers.Check(Beam(c, l, beff: 1.78), [Set(l, x => 1148 * 4 * x * (l - x) / (l * l), _ => 0)]);
        var bending = Get(checks, "concrete.bending");
        Assert.Equal(1.78, V(bending, "b_eff"), 9);
        Assert.Equal(1148, V(bending, "MEd"), 6);
        Assert.Equal(0.045286, V(bending, "K"), 6);
        Assert.Equal(0.660271, V(bending, "z"), 6);
        Assert.Equal(3998.96, need.Bottom * 1e6, 2);
    }

    [Fact]
    public void Clause_7_4_2_the_CCIP_L_beam_span_AB_deflection_ratio_with_the_flange_and_long_span_factors()
    {
        // §4.2.6 b), pages 111-112: ρ = As,req/Ac = 4158/[350 × 668 + (1780 − 350) × 300] = 0.63 % on the area above the tension
        // steel (PD 6687), over ρ0 = √30/1000 = 0.55 %, so eq. 7.16b: N = 11 + 1.5 √30 ρ0/ρ = 18.2. The permissible l/d is
        // N K F1 F2 F3 = 18.2 × 1.3 × 0.80 × 0.77 × 1.16 = 16.9, over the actual 9000/668 = 13.5.
        var rho = 4158.0 / (350 * 668 + (1780 - 350) * 300);
        Assert.Equal(0.006273, rho, 6);
        Assert.Equal(18.173, ConcreteDesign.SpanDepth(rho, 0, 30, 1.0), 3);
        Assert.Equal(23.625, ConcreteDesign.SpanDepth(rho, 0, 30, 1.3), 3);
        Assert.Equal(16.9, 18.2 * 1.3 * 0.80 * 0.77 * 1.16, 1);
        Assert.Equal(13.5, 9000.0 / 668, 1);
        // The three factors are 7.4.2(2)'s and 7.17's, in the Código Estructural too (p. 98402): ×0.8 for a flange over three
        // webs wide (beff/bw = 5.1), ×7/leff for a span over 7 m that carries partitions (7.0/9.0 = 0.78, the book's 0.77), ×310/σs
        // (the book's 500/fyk × As,prov/As,req = 4824/4158 = 1.16). Lapin takes ρ on the web, not the book's area above the tension
        // steel: ρ = 3999/(350 × 689) = 1.66 %, over ρ0, so N = 13.7 and its limit before the factors 17.83 where the book's is 18.2 × 1.3.
        // Both pass the 9000/689 = 13.06 the one layer gives. ρ on the web alone (1.66 % against the book's 0.63 %) already lowers N
        // and F1 lowers it again for the same flange, which PD 6687's area above the steel avoids: Lapin's limit is the more cautious.
        var c = Bars(C30Uk);
        var l = 9.0;
        ForceSet Moments() => Set(l, x => 1148 * 4 * x * (l - x) / (l * l), _ => 0);

        var (flangeOnly, need) = ConcreteMembers.Check(Beam(c, l, beff: 1.78), [Moments()]);
        var row = Get(flangeOnly, "concrete.deflection");
        Assert.Equal(13.0624, V(row, "L/d"), 4);
        Assert.Equal(1.3, V(row, "K"), 9);
        Assert.Equal(1.6583, V(row, "ρ"), 4);
        Assert.Equal(0.8, V(row, "F1"), 9);
        Assert.Equal(1.0, V(row, "F2"), 9);
        Assert.Equal(1.0, V(row, "F3"), 9);
        Assert.Equal(17.8277 * 0.8, V(row, "limit"), 3);
        Assert.Equal(0.9159, row.Utilisation, 4);

        // With the partitions the book names (F2 = 7/9) and its six H32, 4824 mm² (the book's As,prov), F3 is Lapin's
        // 4824/3999 = 1.2063 (the book's 4824/4158 = 1.16, its As,req being larger).
        var member = Beam(c, l, beff: 1.78) with { ProvidedBottom = 4824e-6, Partitions = true };
        var (full, _) = ConcreteMembers.Check(member, [Moments()]);
        row = Get(full, "concrete.deflection");
        Assert.Equal(3998.96, need.Bottom * 1e6, 2);
        Assert.Equal(7.0 / 9.0, V(row, "F2"), 9);
        Assert.Equal(1.20631, V(row, "F3"), 5);
        Assert.Equal(13.3814, V(row, "limit"), 3);
        Assert.Equal(0.9762, row.Utilisation, 4);
        Assert.True(row.Utilisation < 1);
    }

    // ── 4.2.7, support B (pp. 112-114) ──

    [Fact]
    public void Clause_6_1_the_CCIP_L_beam_support_B_needs_compression_steel()
    {
        // §4.2.7, pages 112-114: at the face of the support MEdBC = 1315 kN·m (1209 on the BA side, 1394 at the centre line), on the
        // web b = 350 mm, d = 750 − 35 − 12 − 16 = 687 mm, d2 = 35 + 10 + 16 = 61 mm. K = 0.265 over K' = 0.167 (x/d ≤ 0.45), so
        // compression steel: z = 0.563 m, x = 2.5 (d − z) = 310 mm, fsc = 562 limited to fyd, As2 = (K − K') fck b d²/(fyd (d −
        // d2)) = 1784 mm² (4 H25, 1964 mm²) and As = K' fck b d²/(fyd z) + As2 = 3380 + 1784 = 5164 mm² (4 H32 + 4 H25, 5180 mm²).
        var c = Bars(C30Uk, 0.012);
        Assert.Equal(0.063, c.Edge, 9);
        Assert.Equal(0.687, H - c.Edge, 9);
        var (area, as2, k, z) = ConcreteDesign.Bending(1315, Bw, DB, 0.061, c);
        Assert.Equal(0.265352, k, 6);
        Assert.Equal(0.563340, z, 6);
        Assert.Equal(1785.68, as2 * 1e6, 2);
        Assert.Equal(5170.25, area * 1e6, 2);
        Assert.Equal(1785.68 + 3384.57, area * 1e6, 2);
        Assert.True(area * 1e6 < 5180.49 && as2 * 1e6 < 1963.50);
        // Lapin takes the compression bars at fyd always; the book's fsc = 700 (x − d2)/x = 562 MPa is over fyd and is limited to
        // it, so the two agree: As2 within 0.1 % of the page's.
        // The face moment of the other side, 1209 kN·m, is the smaller of the two: 4781 mm² and 1396 mm².
        Assert.Equal(4780.79, ConcreteDesign.Bending(1209, Bw, DB, 0.061, c).As * 1e6, 2);

        // As a member, hogging at its support, Lapin's d2 is the same edge distance of its own, 63 mm with the slab bars' 12 mm
        // allowed for, so the bars at the other face are 1791 mm² (the book's 1784 with d2 = 61).
        var l = 9.0;
        var (checks, need) = ConcreteMembers.Check(Beam(c, l), [Set(l, _ => -1315.0, _ => 0)]);
        var bending = Get(checks, "concrete.bending");
        Assert.Equal(0.265352, V(bending, "K"), 6);
        Assert.Equal(0.167280, V(bending, "K'"), 6);
        Assert.Contains("Doubly reinforced", bending.Note);
        Assert.Equal(5175.97, need.Top * 1e6, 2);
        Assert.Equal(1791.40, need.Bottom * 1e6, 2);

        // The Código Estructural's αcc = 1.0 raises K' to 0.197 and asks less compression steel, 1248 mm². With δ = 0.85, its 5.5(4)
        // limits xu/d to (δ − k1)/k2 = (0.85 − 0.44)/1.25 = 0.328 (the UK annex's 0.45 is the book's): K' falls to 0.152, z to
        // 0.5969 m and the compression steel rises to 2064 mm² for 4967 mm² at the top. A profile carries that limit; Lapin applies
        // no redistribution itself.
        var es = ConcreteDesign.Bending(1315, Bw, DB, 0.061, Bars(C30, 0.012));
        Assert.Equal(1248.18, es.As2 * 1e6, 2);
        Assert.Equal(5230.04, es.As * 1e6, 2);
        var limited = Bars(C30, 0.012) with { Ndp = ConcreteNdp.RecommendedProfile with { XuMax = (0.85 - 0.44) / 1.25 } };
        Assert.Equal(0.151982, limited.KPrime, 6);
        var redistributed = ConcreteDesign.Bending(1315, Bw, DB, 0.061, limited);
        Assert.Equal(0.596866, redistributed.Z, 6);
        Assert.Equal(2064.22, redistributed.As2 * 1e6, 2);
        Assert.Equal(4966.55, redistributed.As * 1e6, 2);
    }

    // ── 4.2.8, span BC (pp. 114-115) ──

    [Fact]
    public void Clause_6_1_flexure_of_the_CCIP_L_beam_span_BC()
    {
        // §4.2.8, pages 114-115: MEd = 684 kN·m on b = 1710 mm, d = 689 mm: K = 0.028, z = 672 mm over 0.95 d, so 655 mm, As =
        // 684/(434.8 × 0.655) = 2402 mm² (2 H32 + 2 H25, 2590 mm²). On the 1695 mm that eq. 5.7 gives (the flange test above) and a
        // profile that keeps z ≤ 0.95 d, Lapin asks 2403 mm² and the same z: the cap, not the width, sets the arm, so the page's
        // slip in b_eff costs nothing here.
        var c = Bars(C30Uk);
        var onBook = ConcreteDesign.Bending(684, 1.71, D, c.Edge, Capped(c));
        Assert.Equal(0.028087, onBook.K, 6);
        Assert.Equal(0.65455, onBook.Z, 9);
        Assert.Equal(2403.48, onBook.As * 1e6, 2);
        var onLapin = ConcreteDesign.Bending(684, 1.695, D, c.Edge, Capped(c));
        Assert.Equal(0.028335, onLapin.K, 6);
        Assert.Equal(2403.48, onLapin.As * 1e6, 2);
        Assert.Equal(2590.24, 2 * Math.PI * 16 * 16 + 2 * Math.PI * 12.5 * 12.5, 2);
        // Without the cap the block's arm is 0.6713 m on that width and the bars 2343 mm², 2.5 % less.
        var open = ConcreteDesign.Bending(684, 1.695, D, c.Edge, c);
        Assert.Equal(0.671320, open.Z, 6);
        Assert.Equal(2343.44, open.As * 1e6, 2);
    }

    // ── 4.2.10 to 4.2.13, shear (pp. 115-118) ──

    [Fact]
    public void Clause_6_2_3_the_CCIP_L_beam_links_at_support_A()
    {
        // §4.2.10, pages 115-116: the shear at d from the face of the column, 6.2.1(8): VEd = 646 − (350/2 + 689) × 157.1 × 10⁻³ =
        // 646 − 0.864 × 157.1 = 510.3 kN. vEd,z = 510.3 × 10³/(350 × 0.9 × 689) = 2.35 MPa, so the UK strut angle 0.5 sin⁻¹(2.35/5.28) =
        // 13.2° is under cot⁻¹ 2.5 = 21.8° and cot θ = 2.5: VRd,max = 350 × 0.9 × 689 × 0.528 × 20/2.9 = 790 kN; Asw/s ≥ 510.3 ×
        // 10³/(0.9 × 689 × 434.8 × 2.5) = 0.76 mm²/mm; H10 @ 200 in 2 legs gives 0.78.
        var c = C30;
        Assert.Equal(510.2656, 646 - FromFace * Udl, 4);
        var st = ConcreteDesign.Stirrups(510.3, Bw, D, c)!.Value;
        Assert.Equal(2.5, st.CotTheta, 9);
        Assert.Equal(790.307, st.VRdMax, 3);
        Assert.Equal(0.757097, st.AswS * 1e3, 6);
        Assert.Equal(2.351234, 510.3e3 / (350 * 0.9 * 689), 6);
        Assert.Equal(13.22, 0.5 * Math.Asin(2.3512 / 5.28) * 180 / Math.PI, 2);
        Assert.Equal(0.785398, 2 * (Math.PI * 25) / 200, 6);
        Assert.True(st.AswS * 1e3 < 0.785398);
        // Minimum links, 9.2.2(5): ρw,min = 0.08 √30/500 = 0.000876 and Asw/s ≥ 0.000876 × 350 = 0.307 mm²/mm. The page prints 0.03,
        // a factor of ten short (0.00088 × 350 is 0.31); the 0.76 asked is over either. The 0.75 d = 516 mm longitudinal limit
        // (9.2.2(6)) is Lapin's too, not a check it makes.
        Assert.Equal(0.306725, st.AswSMin * 1e3, 6);
        Assert.Equal(0.308, 0.00088 * 350, 3);
        Assert.Equal(516.75, 0.75 * 689, 2);

        // Lapin's member check reads the shear at the support's axis, 646 kN, not at d from its face (6.2.1(8) is a reduction
        // it does not apply): the strut is still at 2.5, and the links 0.958 mm²/mm, 27 % over the book's 0.757.
        var l = 4.0;
        var (checks, _) = ConcreteMembers.Check(Beam(Bars(C30), l), [Set(l, x => -195.0 * (1 - x / l), x => 646 - Udl * x)]);
        var shear = Get(checks, "concrete.shear");
        Assert.Equal(646, V(shear, "VEd"), 9);
        Assert.Equal(2.5, V(shear, "cot θ"), 9);
        Assert.Equal(9.5843, V(shear, "Asw/s"), 4);
        Assert.Equal(0.2659, 9.58426 / 7.57097 - 1, 4);
    }

    [Fact]
    public void Clause_6_2_3_the_CCIP_L_beam_links_at_support_B_with_the_strut_at_its_limit()
    {
        // §4.2.11, pages 116-117: at d from the face VEd = 1098 − 0.864 × 157.1 = 962.3 kN, d = 687 mm. vEd,z = 962.3 × 10³/(350 ×
        // 0.9 × 687) = 4.45 MPa, θ = 0.5 sin⁻¹(4.45/5.28) = 28.7°, cot θ = 1.824, VRd,max = 350 × 0.9 × 687 × 0.528 × 20/(1.824 +
        // 0.548) = 963.4 kN, "i.e. VRd,max ≈ VEd"; Asw/s ≥ 962.3 × 10³/(0.9 × 687 × 434.8 × 1.824) = 1.96 mm²/mm, so H10 @ 150 in 4
        // legs (2.09). The UK annex's angle is the one at which VRd,max = VEd, which is where Lapin's rule puts cot θ: the
        // largest in 1 to 2.5 that the strut carries.
        var c = C30;
        Assert.Equal(962.2656, 1098 - FromFace * Udl, 4);
        var st = ConcreteDesign.Stirrups(962.3, Bw, DB, c)!.Value;
        Assert.Equal(1.827600, st.CotTheta, 6);
        Assert.Equal(962.3, st.VRdMax, 6);
        Assert.Equal(1.958655, st.AswS * 1e3, 6);
        Assert.Equal(4.4468, 962.3e3 / (350 * 0.9 * 687), 4);
        Assert.Equal(28.69, 0.5 * Math.Asin(4.4468 / 5.28) * 180 / Math.PI, 2);
        Assert.Equal(28.69, Math.Atan(1 / st.CotTheta) * 180 / Math.PI, 2);
        // The book prints cot θ = 1.824 and VRd,max = 963.4 kN from its angle rounded to 28.7°; Lapin's 1.8276 is 0.2 % over it.
        Assert.Equal(0.002, st.CotTheta / 1.824 - 1, 3);
        Assert.Equal(2.094395, 4 * (Math.PI * 25) / 150, 6);
        Assert.True(st.AswS * 1e3 < 2.094395);
        // At cot θ = 2.5 the strut would carry only 788 kN, under VEd, which is why cot θ falls to 1.83.
        Assert.Equal(788.013, ConcreteDesign.VRdMax(Bw, DB, 2.5, c), 3);
        Assert.True(ConcreteDesign.VRdMax(Bw, DB, 2.5, c) < 962.3);
        // The strut at its steepest, cot θ = 1, carries 1142.6 kN, 1.19 times VEd: the web is wide enough.
        Assert.Equal(1142.618, ConcreteDesign.VRdMax(Bw, DB, 1.0, c), 3);
    }

    [Fact]
    public void Clause_6_2_3_the_CCIP_L_beam_links_at_support_BC_against_the_design_chart()
    {
        // §4.2.12, page 117: VEd = 794 − 0.864 × 157.1 = 658.3 kN, vEd,z = 658.3 × 10³/(350 × 0.9 × 687) = 3.04 MPa. Figure C1b
        // reads Asw/s = 2.75 per metre of width, ×0.35 = 0.96 mm²/mm; H10 @ 150 in 2 legs gives 1.05. Lapin works the same links
        // from the clause, not the chart: cot θ stays 2.5 (0.5 sin⁻¹(3.04/5.28) = 17.6° < 21.8°) and Asw/s = 658.3 × 10³/(0.9 ×
        // 687 × 434.8 × 2.5) = 0.980 mm²/mm, 1.8 % over the chart's reading, which the page rounds.
        var c = C30;
        Assert.Equal(658.2656, 794 - FromFace * Udl, 4);
        var st = ConcreteDesign.Stirrups(658.3, Bw, DB, c)!.Value;
        Assert.Equal(2.5, st.CotTheta, 9);
        Assert.Equal(0.979518, st.AswS * 1e3, 6);
        Assert.Equal(3.0420, 658.3e3 / (350 * 0.9 * 687), 4);
        Assert.Equal(17.59, 0.5 * Math.Asin(3.042 / 5.28) * 180 / Math.PI, 2);
        Assert.Equal(0.9625, 2.75 * 0.35, 4);
        Assert.Equal(0.0177, st.AswS * 1e3 / 0.9625 - 1, 4);
        Assert.Equal(1.047198, 2 * (Math.PI * 25) / 150, 6);
        Assert.True(st.AswS * 1e3 < 1.047198);
    }

    [Fact]
    public void Clause_6_2_3_the_CCIP_L_beam_mid_span_links_carry_346_kN()
    {
        // §4.2.13, page 118: in mid-span H10 @ 300 in 2 legs, Asw/s = 0.52 mm²/mm, which Figure C1b reads as vEd,z = 1.60 MPa, VEd =
        // 1.60 × 350 × 0.9 × 687 = 346 kN. By the clause VRd,s = (Asw/s) z fywd cot θ at 2.5 is 351.9 kN, 1.7 % over the chart's
        // reading, and 346.2 kN asks 0.515 mm²/mm, of the 0.524 given.
        var c = C30;
        var given = 2 * (Math.PI * 25) / 300;
        Assert.Equal(0.523599, given, 6);
        Assert.Equal(346.2, 1.60 * 350 * 0.9 * 687 / 1000, 1);
        Assert.Equal(351.89, given * 1e-3 * 0.9 * DB * 434783 * 2.5, 2);
        var st = ConcreteDesign.Stirrups(346.2, Bw, DB, c)!.Value;
        Assert.Equal(2.5, st.CotTheta, 9);
        Assert.Equal(0.515129, st.AswS * 1e3, 6);
        Assert.True(st.AswS * 1e3 < given);
        Assert.True(given > st.AswSMin * 1e3);
        // Where that shear lies, with the page's 157.1 kN/m: (646 − 346)/157.1 = 1.91 m from A (printed 1900 mm), (499 − 346)/157.1 =
        // 0.97 m from C (970) and (794 − 346)/157.1 = 2.85 m from B in BC (2850). From B in AB the page subtracts the point load at
        // 1.25 × 88.7 + 1.5 × 138.7, 2.757 m (2755 mm); its own load factor on the permanent point load is 1.35 (§4.2.3), which
        // gives 2.700 m, so the 1.25 is a slip.
        Assert.Equal(1.9096, (646 - 346) / Udl, 4);
        Assert.Equal(0.9739, (499 - 346) / Udl, 4);
        Assert.Equal(2.8517, (794 - 346) / Udl, 4);
        Assert.Equal(2.7567, (1098 - 346 - 1.25 * 88.7 - 1.5 * 138.7) / Udl, 4);
        Assert.Equal(2.7002, (1098 - 346 - 1.35 * 88.7 - 1.5 * 138.7) / Udl, 4);
    }

    // ── What Lapin does not make yet (each skipped, with the book's figures) ──

    [Fact]
    public void Section_4_2_2_a_the_CCIP_L_beam_cover_is_32_plus_10_to_the_bars_and_35_to_the_links()
    {
        // §4.2.2 a), printed page 105 (Exp. 4.1, 4.4.1.2(3)): 32 mm main bars and 10 mm links; cmin,dur = 25 mm for XC3/XC4 with XF1
        // and C30/37 (BS 8500-1 Table A4, given as the project's cmin,dur); Δcdev = 10 mm with no measurement of cover. To the main
        // bars cnom = 32 + 10 = 42 mm; to the links 25 + 10 = 35 mm, which the book uses, "giving cnom = 45 mm to main bars" with the link.
        var ndp = ConcreteNdp.RecommendedProfile;
        var bars = CoverDesign.Nominal(bar: 0.032, link: 0, durability: 0.025, deviation: 0.010, aggregate: 0, ndp);
        Assert.Equal(0.032, bars.Min, 9);
        Assert.Equal(0.042, bars.Nominal, 9);
        Assert.Equal(0.045, bars.Specified, 9);
        var links = CoverDesign.Nominal(bar: 0.032, link: 0.010, durability: 0.025, deviation: 0.010, aggregate: 0, ndp);
        Assert.Equal(0.025, links.Min, 9);
        Assert.Equal(0.035, links.Nominal, 9);
        Assert.Equal(0.035, links.Specified, 9);
        Assert.Equal(0.045, links.Specified + 0.010, 9);
    }

    [Fact]
    public void Section_4_2_2_a_the_CCIP_L_beam_top_cover_is_35_to_the_links_where_the_bars_bond_governs()
    {
        // The top face, printed page 106: XC1 gives cmin,dur = 15 mm (BS 8500-1), and the book's "15 + 10 = 25 mm to links" is that
        // durability cover alone. The 32 mm bars' bond asks 32 − 10 = 22 mm to the links, over 15 mm, so cmin is 22 mm and cnom 32
        // mm, at the next 5 mm 35 mm: the "Use cnom = 35 mm to links (giving cnom = 45 mm to main bars)" the book takes.
        var top = CoverDesign.Nominal(bar: 0.032, link: 0.010, durability: 0.015, deviation: 0.010, aggregate: 0, ConcreteNdp.RecommendedProfile);
        Assert.Equal(0.022, top.MinBond, 9);
        Assert.Equal(0.022, top.Min, 9);
        Assert.Equal(0.032, top.Nominal, 9);
        Assert.Equal(0.035, top.Specified, 9);
    }

    [Fact(Skip = "Gap: Lapin has no fire resistance check. The book (4.2.2 b), p. 105) checks 2 hours' fire (REI 120, EN 1992-1-2 Table 5.6: axis distance 35 mm) of the beam with 35 mm cover to a 10 mm link; the cover design reads the bond and durability minima of EN 1992-1-1 4.4.1.2 and not the fire's.")]
    public void Section_4_2_2_b_the_CCIP_L_beam_fire_axis_distance()
    {
        // Fire: 35 mm nominal cover to a 10 mm link puts the bars' axis at 35 + 10 + 16 = 61 mm, over the 35 mm required.
        Assert.True(35 + 10 + 16 > 35);
        throw new Xunit.Sdk.XunitException("Lapin has no fire check to compare with the book's figures above yet.");
    }

    [Fact(Skip = "Gap: Lapin cannot reproduce the book's frame analysis (4.2.4, pp. 106-107, Table 4.2 and Figures 4.7-4.8). It applies no moment redistribution (EN 1992-1-1 5.5; the limit on xu/d is one profile number, not a function of δ) and loads no alternate-spans arrangement (Cl. 5.1.3, UK NA Table NA.1 option b), so a two-span edge beam on 350 mm columns with 15 % redistribution at the central support has no result of Lapin's to set against 1148, 684, 1394, 195 and 108 kN·m or 646, 1098, 794 and 499 kN.")]
    public void Section_4_2_4_the_CCIP_L_beam_analysis_with_15_percent_redistribution_and_alternate_spans_loaded()
    {
        // The book's redistributed moments (kN·m) and shears (kN), and the redistribution it applies to the hogging at B.
        var moments = new { A = 195.0, SpanAb = 1148.0, B = 1394.0, SpanBc = 684.0, C = 108.0 };
        var shears = new { A = 646.0, BLeft = 1098.0, BRight = 794.0, C = 499.0 };
        Assert.Equal(287.0, 0.25 * moments.SpanAb, 0);
        Assert.True(shears.A + shears.BLeft > 1700);
        throw new Xunit.Sdk.XunitException("Lapin has no redistribution or alternate-span load arrangement to compare with the book's figures above yet.");
    }

    [Fact]
    public void Section_4_2_5_the_CCIP_L_beam_U_bars_are_anchored_in_the_column()
    {
        // §4.2.5, pages 108-109: the 2 H32 U-bars run A = 2 [350 − 2 (35 + 10)] − 32/2 − 32/2 + 750 − 2 (35 + 10) − 2 × 32/2 −
        // (4 − π)(3.5 + 0.5) × 32 = 488 + 628 − 110 = 1006 mm into the column, the two straight runs of 488 and 628 mm on the bar's
        // axis less what its two 90° bends take off, each on the axis radius of the 7 φ mandrel of Table 8.2.2.a, 4 φ = 128 mm.
        var bend = RebarShapes.BendRadius(0.032);
        Assert.Equal(0.128, bend, 9);
        var a = BarAnchorage.AxisLength([2 * (0.350 - 2 * (0.035 + 0.010)) - 0.016 - 0.016, 0.750 - 2 * (0.035 + 0.010) - 2 * 0.016], [(Math.PI / 2, bend), (Math.PI / 2, bend)]);
        Assert.Equal(1006.0, a * 1000, 0);
        // The bars carry σsd = fyd As,req/As,prov = 434.8 × 1012/1608 = 273.6 MPa. The book takes α = 1 "conservatively", which is a
        // cover of one bar's diameter here (α2 = 1). lb,rqd = (32/4)(273.6/fbd) with fbd = 2.25 fctd = 3.041 MPa for C30/37, whose
        // fctd Lapin takes as 0.7 fctm/γc = 1.352 MPa: 719.8 mm, which is 1.5 % under the book's 731 mm for the table's rounded
        // fctk,0.05 = 2.0 (fctd 1.33). lb,min is 10 φ = 320 mm (the page prints 250 mm), under it, so lbd = lb,rqd, short of A.
        var c = C30;
        var sigma = BarAnchorage.StressOf(c.Fyd, 1012e-6, 1608e-6);
        Assert.Equal(273.63, sigma / 1000, 2);
        var lbd = BarAnchorage.Design(0.032, 0.032, sigma, c);
        Assert.Equal(1.0, lbd.Alpha2, 9);
        Assert.Equal(719.8, lbd.LbRqd * 1000, 1);
        Assert.InRange(lbd.LbRqd * 1000, 731 * 0.98, 731);
        Assert.Equal(320.0, lbd.LbMin * 1000, 9);
        Assert.Equal(lbd.LbRqd, lbd.Lbd, 9);
        Assert.True(lbd.Lbd < a);
        // At full stress (σsd = fyd, a bar the bending needs whole) the same bar needs 1144 mm and does not fit: the engine is what tells the two apart.
        Assert.True(BarAnchorage.Design(0.032, 0.032, c.Fyd, c).Lbd > a);
    }

    [Fact(Skip = "Gap: Lapin does not lay the bars of a beam out, so it cannot test their clear spacing or put a second layer's centroid into d. The book (4.2.6, pp. 110-111) finds 5 H32 in a 350 mm web leave (350 − 2 × (35 + 10) − 32)/4 − 32 = 25 mm between bars, under max(32; 20 + 5) = 32 mm (Cl. 8.2(2) and the UK annex), and takes 4 H32 B1 + 2 H32 B3 in two layers, d = 668 mm. Lapin's check asks for an area and a single layer's d.")]
    public void Section_4_2_6_the_CCIP_L_beam_five_H32_bars_do_not_fit_one_layer()
    {
        var clear = (350 - 2 * (35 + 10) - 32) / 4.0 - 32;
        Assert.Equal(57.0 - 32, clear, 9);
        Assert.True(clear < Math.Max(32, 20 + 5));
        // Four in a layer leave (350 − 90 − 32)/3 − 32 = 44 mm.
        Assert.Equal(44.0, (350 - 2 * 45 - 32) / 3.0 - 32, 0);
        throw new Xunit.Sdk.XunitException("Lapin has no bar layout or spacing check to compare with the book's figures above yet.");
    }
}
