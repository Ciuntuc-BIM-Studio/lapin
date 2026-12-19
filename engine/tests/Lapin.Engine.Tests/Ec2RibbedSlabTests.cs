using Lapin.Analysis.Design;
using Lapin.Analysis.Solver;

namespace Lapin.Engine.Tests;

/// <summary>
/// The one-way ribbed floor's checks (issue #120: ribbed, waffle and joist floors) against the published examples that hold one,
/// each test naming its book and printed pages: the JRC's "Eurocode 2: design of concrete buildings" (Walraven and Gmainer), §3.2.3
/// and §3.3.1.5, printed pages 86–96, a slab with embedded lighting elements (ribs 120 mm wide at 500 mm, a 50 mm flange, 230 mm
/// deep, C25/30); the Concrete Centre's "Worked Examples to Eurocode 2" (CCIP-041), §3.3, printed pages 52–65, a continuous 300 mm
/// ribbed slab (ribs 150 mm at 900 mm centres, a 100 mm flange, C35/45); and the Guía de aplicación del Código Estructural a
/// edificación, §5.3.1, printed page 54, for the rules that let a ribbed slab be taken as a slab. The books print their numbers
/// rounded (z/d to two places, the cube root of 100ρfck to three figures), so a test names the book's figure beside Lapin's, which
/// the clause's own formulas give to more places. The ribbed slab is a Código Estructural (Anejo 19) clause by clause as well, 5.3.1(6),
/// 6.1, 6.2.2 and 7.4.2(2), which are the EN 1992-1-1 recommended ones.
/// </summary>
public class Ec2RibbedSlabTests
{
    /// <summary>The JRC's slab with embedded elements, Figure 3.2.39: a rib every 500 mm, 120 mm wide, the 50 mm flange over clay blocks, 230 mm deep.</summary>
    static readonly RibSection Jrc = new(Spacing: 0.5, Width: 0.12, Flange: 0.05, Depth: 0.23, PermanentBlocks: true);

    /// <summary>The CCIP's ribbed slab, Figure 3.10: ribs 150 mm at 900 mm centres, 100 mm flange, 300 mm deep; 159 mm is the width between the chords the book takes at the rib's foot (page 57).</summary>
    static readonly RibSection Ccip = new(Spacing: 0.9, Width: 0.159, Flange: 0.1, Depth: 0.3);

    static readonly ConcreteValues C25 = new(25e6);

    static void Near(double[] want, IEnumerable<double> got)
    {
        var g = got.ToArray();
        Assert.Equal(want.Length, g.Length);
        for (var i = 0; i < want.Length; i++) Assert.Equal(want[i], g[i], 6);
    }

    // The book's UK-annex bending (αcc 0.85, z ≤ 0.95 d) is a profile's choice, as in Ec2WorkedExamplesCcipTests.
    static readonly ConcreteValues C35Uk = new(35e6)
    {
        AlphaCc = 0.85,
        Ndp = ConcreteNdp.RecommendedProfile with { LeverArmMax = 0.95 },
    };

    [Fact]
    public void Clause_6_1_the_JRC_ribs_midspan_bars_per_rib_are_half_the_slabs_per_metre()
    {
        // §3.2.3.2, printed page 89: MEd = 39.2 kN·m/m at mid-span, d = 197 mm, K = 0.065 (on fcd; 0.0404 on fck as Lapin reads it),
        // z = 0.97 d = 191 mm, As = 472 mm²/m, "per rib this means 472/2 = 235 mm²". Two ribs a metre, so 19.6 kN·m a rib.
        // Lapin's block gives z = 0.19084 m (0.9687 d) and 236.2 mm², the book's 235 within its rounding of z/d to 0.97.
        var r = RibbedSlab.Sagging(39.2 * Jrc.Spacing, Jrc, 0.197, 0.03, C25);
        Assert.Equal(0.040403, r.K, 6);
        Assert.Equal(0.190838, r.Z, 6);
        Assert.Equal(236.22, r.As * 1e6, 2);
        Assert.InRange(r.As * 1e6, 235 - 2, 235 + 2);
        Assert.Equal(0, r.As2);
        // x = 2.5 (d − z) = 15.4 mm with the block's λ = 0.8, far inside the 50 mm flange: a rectangle b = s.
        Assert.True(r.InFlange);
    }

    [Fact]
    public void Clause_6_1_the_JRC_ribs_support_is_doubly_reinforced_on_the_rib_alone()
    {
        // §3.2.3.2, printed page 90: at the support MEd = 63.0 − 2.76 = 60.2 kN·m/m, over two 120 mm ribs (b = 240 mm), d = 190 mm,
        // d' = 30 mm. K = 0.417 on fcd (0.2779 on fck) is over K'bal 0.295 (0.1968 on fck), so compression bars are needed:
        // As' = 253 mm² a metre, "per rib 127 mm²", As = 882 mm² a metre, "per rib 441 mm²". The flange is in tension there, so the
        // rectangle is the rib's web alone, not the spacing; 30.1 kN·m a rib.
        var r = RibbedSlab.Hogging(60.2 * Jrc.Spacing, Jrc, 0.19, 0.03, C25);
        Assert.Equal(0.277932, r.K, 6);
        Assert.Equal(126.31, r.As2 * 1e6, 2);
        Assert.Equal(440.95, r.As * 1e6, 2);
        Assert.InRange(r.As2 * 1e6, 127 - 2, 127 + 2);
        Assert.InRange(r.As * 1e6, 441 - 2, 441 + 2);
        Assert.False(r.InFlange);
    }

    [Fact]
    public void Clause_6_2_2_the_JRC_rib_shear_is_just_over_its_resistance_without_links()
    {
        // §3.2.3.3, printed pages 91–92: VEd,red = 41.1 kN a metre at d = 190 mm from the beam; VRd,c = [0.12 × 2.0 × (100 × 0.02 × 25)^(1/3)]
        // × 240 × 190 = 40.2 kN a metre ("2 % lower than the design shear value, which can reasonably be ignored"). A rib carries a
        // half metre of it: 20.55 kN against VRd,c of its own 120 mm web, 20.16 kN (the book's 40.2 over two ribs is 20.1; 50^(1/3) is
        // 3.684 and the book prints 3.67). The rib's bars give ρl at the cap of 0.02: 0.02 × 120 × 190 = 456 mm², so 0.5 cm² is over it.
        var s = RibbedSlab.Shear(41.1, Jrc, 0.19, 0.5e-3, C25);
        Assert.Equal(20.55, s.VEd, 9);
        Assert.Equal(20.159, s.VRdc, 3);
        Assert.Equal(40.2, s.VRdc * 2, 0);
        Assert.Equal(1.0194, s.Utilisation, 4);
        // The rib's own bars below the cap: the 441 mm² the support asks of the rib (ρl = 1.93 %).
        Assert.Equal(19.936, RibbedSlab.Shear(41.1, Jrc, 0.19, 441e-6, C25).VRdc, 3);
    }

    [Fact]
    public void Clause_7_4_2_the_JRC_rib_may_be_deeper_than_7125_over_197_without_a_calculation_of_its_deflection()
    {
        // §3.3.1.5, printed pages 95–96: 2 bars of 12 mm a rib (226 mm²) on b = 500 mm, d = 197 mm: ρ = 0.23 %, ρ0 = √25 ‰ = 0.5 %, so
        // eq. 7.16a; b/bw = 500/120 = 4.16 > 3 brings in the factor 0.8; K = 1.3 for an end span. l/d = 0.8 × 1.3 × [11 + 16.3 + 20.4] =
        // 49.6 (the book rounds the two terms to one place; with ρ = 0.2294 % they are 16.34 and 20.48, and the limit is 49.745).
        // The slab's own l/d = 7125/197 = 36.2.
        Assert.Equal(4.1667, Jrc.FlangeRatio, 4);
        Assert.Equal(0.8, RibbedSlab.SpanDepthFactor(Jrc, ConcreteNdp.RecommendedProfile));
        var limit = RibbedSlab.SpanDepth(Jrc, 226e-6, 0.197, 1.3, C25);
        Assert.Equal(49.745, limit, 3);
        Assert.InRange(limit, 49.6 - 0.2, 49.6 + 0.2);
        Assert.True(7.125 / 0.197 < limit);
    }

    [Fact]
    public void Clause_7_4_2_2_the_span_depth_reduction_is_for_a_flange_breadth_over_three_rib_widths_and_the_profiles_own()
    {
        // 7.4.2(2): "multiplied by 0.8 where b/bw > 3". At exactly three there is none; the CCIP's rib, b/bw = 900/159 = 5.66 (page 57), has it.
        var three = new RibSection(0.36, 0.12, 0.05, 0.23);
        Assert.Equal(1.0, RibbedSlab.SpanDepthFactor(three, ConcreteNdp.RecommendedProfile));
        Assert.Equal(5.66, Ccip.FlangeRatio, 2);
        Assert.Equal(0.8, RibbedSlab.SpanDepthFactor(Ccip, ConcreteNdp.RecommendedProfile));
        // Without the factor the same rib's limit is that of the plain span/depth of 7.4.2, K × the eq. 7.16a bracket (ρ = 226/(360 × 197)).
        var plain = ConcreteDesign.SpanDepth(226e-6 / (0.36 * 0.197), 0, 25, 1.3);
        Assert.Equal(plain, RibbedSlab.SpanDepth(three, 226e-6, 0.197, 1.3, C25), 9);
        Assert.Equal(0.8 * ConcreteDesign.SpanDepth(226e-6 / (0.5 * 0.197), 0, 25, 1.3), RibbedSlab.SpanDepth(Jrc, 226e-6, 0.197, 1.3, C25), 9);
        // A profile with another limit and factor (a test's, to prove the plumbing; the recommended ones above are the clause's).
        var other = ConcreteNdp.RecommendedProfile with { RibWideFlangeRatio = 5, RibWideFlangeFactor = 0.7 };
        Assert.Equal(1.0, RibbedSlab.SpanDepthFactor(Jrc, other));
        Assert.Equal(0.7, RibbedSlab.SpanDepthFactor(Ccip, other));
    }

    [Fact]
    public void Clause_6_1_the_CCIP_ribbed_slab_span_ab_needs_523_mm2_a_rib()
    {
        // §3.3.5, printed pages 56–57: MEd = 61.7 kN·m/m = 55.5 kN·m a rib (900 mm centres), b = 900 mm, d = 300 − 25 − 8 − 20/2 = 257 mm,
        // fck 35, K = 0.027, K' = 0.168 (x/d 0.45 with αcc 0.85), z = 0.95 d = 244 mm, "the neutral axis is in the flange", As = 523 mm²/rib.
        var r = RibbedSlab.Sagging(61.7 * Ccip.Spacing, Ccip, 0.257, 0.025, C35Uk);
        Assert.Equal(0.026690, r.K, 6);
        Assert.Equal(0.24415, r.Z, 5);
        Assert.Equal(523.12, r.As * 1e6, 2);
        Assert.InRange(r.As * 1e6, 523 - 1, 523 + 1);
        Assert.True(r.InFlange);
        // Span B–C (page 61): 55.9 kN·m/m = 50.31 kN·m a rib, "474 mm²": K = 0.024181, z capped at 0.95 d = 244.15 mm, As = 50.31/(434.78 × 0.24415).
        var bc = RibbedSlab.Sagging(55.9 * Ccip.Spacing, Ccip, 0.257, 0.025, C35Uk).As * 1e6;
        Assert.Equal(473.94, bc, 2);
        Assert.InRange(bc, 474 - 1, 474 + 1);
    }

    [Fact]
    public void Clause_6_1_a_rib_whose_stress_block_runs_below_the_flange_is_a_T_section()
    {
        // The CCIP says "by inspection, the neutral axis is in the flange" (page 57); the other case is the book's 6.1 split of the same
        // section: the flange's outstand (s − bw) hf takes M1 = η αcc fck/γc (s − bw) hf (d − hf/2) at its own full arm, the web the
        // rest as a rectangle b = bw. The JRC's rib (C25/30, d = 197 mm) at 75 kN·m a rib: M1 = 16667 × 0.38 × 0.05 × 0.172 = 54.47,
        // M2 = 20.53 on the web (K = 0.1764 ≤ K' 0.1968, z = 166.1 mm): As = 54.47/(434.78 × 0.172) + 20.53/(434.78 × 0.1661) = 1012.7 mm².
        var t = RibbedSlab.Sagging(75, Jrc, 0.197, 0.03, C25);
        Assert.False(t.InFlange);
        Assert.Equal(1012.67, t.As * 1e6, 2);
        Assert.Equal(0, t.As2);
        Assert.Equal(0.154603, t.K, 6);
        // 95 kN·m: M2 = 40.53 on the web is K = 0.3481, over K': compression bars As' = (K − K') fck bw d²/(fyd (d − d')) = 242.7 mm², and the
        // tension bars 1297.2 mm².
        var d = RibbedSlab.Sagging(95, Jrc, 0.197, 0.03, C25);
        Assert.False(d.InFlange);
        Assert.Equal(1297.24, d.As * 1e6, 2);
        Assert.Equal(242.68, d.As2 * 1e6, 2);
        // A rib sagging by less than the flange alone resists (M = 71.7 kN·m here) is a rectangle on the spacing, as the books have it.
        Assert.True(RibbedSlab.Sagging(70, Jrc, 0.197, 0.03, C25).InFlange);
        Assert.False(RibbedSlab.Sagging(72, Jrc, 0.197, 0.03, C25).InFlange);
    }

    [Fact]
    public void Clause_6_2_2_the_CCIP_rib_shear_at_the_solid_interface_needs_no_links()
    {
        // §3.3.7, printed page 62: at d = 232 mm from the solid, VEd = 29.3 − 0.232 × 0.90 × 13.38 = 26.5 kN a rib (29.4 kN/m); bw = 159 mm
        // (the width between the chords at the rib's foot, the 1:10 slope), d = 257 mm, one H20 anchored, Asl = 314 mm², ρl = 0.77 %,
        // k = 1.88: VRd,c = (0.18/1.5) × 1.88 × (100 × 0.0077 × 35)^(1/3) × 159 × 257 = 27.8 kN a rib (0.68 MPa is the book's rounding of
        // 0.6766; Lapin's is 27.65 kN). VEd ≤ VRd,c: "no shear links required".
        var s = RibbedSlab.Shear(26.5 / Ccip.Spacing, Ccip, 0.257, 314e-6, new ConcreteValues(35e6));
        Assert.Equal(26.5, s.VEd, 9);
        Assert.Equal(27.652, s.VRdc, 3);
        Assert.InRange(s.VRdc, 27.8 - 0.2, 27.8 + 0.2);
        Assert.Equal(0.9583, s.Utilisation, 4);
        Assert.True(s.Utilisation < 1);
    }

    [Fact]
    public void Clause_5_3_1_6_the_CCIP_ribbed_slab_may_be_taken_as_a_slab_with_a_cross_rib_at_mid_span()
    {
        // Note 1, printed page 55: "a ribbed slab need not be treated as discrete elements provided rib spacing ≤ 1500 mm, depth of the
        // rib ≤ 4 × its width, the flange is > 0.1 × distance between ribs and transverse ribs are provided at a clear spacing not
        // exceeding 10 × overall depth of the slab". The slab's ribs: 900 mm; 200 mm below the 100 mm flange against 4 × 159 = 636;
        // the flange 100 mm against max(0.1 × 741, 50) = 74.1; the cross rib of Figure 3.9, 190 mm wide at mid-span of the 7500 − 550 − 1000
        // mm of ribbed length, leaves (5950 − 190)/2 = 2880 mm clear against 10 × 300 = 3000.
        var cs = RibbedSlab.Conditions(Ccip, (7.5 - 0.55 - 1.0 - 0.19) / 2, ConcreteNdp.RecommendedProfile);
        Assert.Equal(new[] { "spacing", "depth", "flange", "transverse" }, cs.Select(c => c.Key));
        Assert.All(cs, c => Assert.True(c.Ok, c.Key));
        Near([0.9, 0.2, 0.1, 2.88], cs.Select(c => c.Value));
        Near([1.5, 4 * 0.159, 0.0741, 3.0], cs.Select(c => c.Limit));
    }

    [Fact]
    public void Clause_5_3_1_6_the_JRC_slab_is_not_formally_a_slab_with_one_transverse_rib_at_mid_span()
    {
        // §3.2.3.3, printed page 92: 10 × 230 = 2300 mm; "one transverse rib is actually provided at distance 7.125/2 = 3.56 > 2.30 m, so two
        // ribs at a distance 7.125/3 = 2.38 ≈ 2.30 m should preferably be provided". Lapin reads the limit as written: 3.56 m is over it
        // by half again, 2.375 m by 3.3 %.
        var one = RibbedSlab.Conditions(Jrc, 7.125 / 2, ConcreteNdp.RecommendedProfile).Single(c => c.Key == "transverse");
        Assert.False(one.Ok);
        Assert.Equal(1.5489, one.Utilisation, 4);
        var two = RibbedSlab.Conditions(Jrc, 7.125 / 3, ConcreteNdp.RecommendedProfile).Single(c => c.Key == "transverse");
        Assert.False(two.Ok);
        Assert.Equal(1.0326, two.Utilisation, 4);
        Assert.True(RibbedSlab.Conditions(Jrc, 2.3, ConcreteNdp.RecommendedProfile).Single(c => c.Key == "transverse").Ok);
        // The other three hold: 500 mm; 180 mm below the flange against 4 × 120 = 480; the 50 mm flange against max(380/10 = 38, 40 mm
        // with the clay blocks permanent) = 40 mm.
        Assert.All(RibbedSlab.Conditions(Jrc, null, ConcreteNdp.RecommendedProfile), c => Assert.True(c.Ok, c.Key));
        // Without a transverse rib stated there is no fourth row to read.
        Assert.Equal(3, RibbedSlab.Conditions(Jrc, null, ConcreteNdp.RecommendedProfile).Count);
    }

    [Theory]
    [InlineData(1.5, true)]
    [InlineData(1.51, false)]
    public void Clause_5_3_1_6_the_guia_ribs_are_at_most_1500_mm_apart(double spacing, bool ok)
    {
        // Guía de aplicación del Código Estructural, §5.3.1, printed page 54: "El espacio entre nervios no sea superior a 1500 mm."
        var c = RibbedSlab.Conditions(new RibSection(spacing, 0.4, 0.1, 0.3), null, ConcreteNdp.RecommendedProfile).Single(x => x.Key == "spacing");
        Assert.Equal(ok, c.Ok);
        Assert.Equal(spacing / 1.5, c.Utilisation, 9);
    }

    [Theory]
    [InlineData(0.2 + 0.4, true)]
    [InlineData(0.2 + 0.41, false)]
    public void Clause_5_3_1_6_the_guia_rib_is_at_most_four_times_as_deep_as_it_is_wide(double depth, bool ok)
    {
        // "El canto del nervio bajo el ala no supere 4 veces su ancho": a rib 100 mm wide under a 200 mm flange, 400 mm below it at most.
        var c = RibbedSlab.Conditions(new RibSection(0.7, 0.1, 0.2, depth), null, ConcreteNdp.RecommendedProfile).Single(x => x.Key == "depth");
        Assert.Equal(ok, c.Ok);
    }

    [Theory]
    [InlineData(0.05, 0.3, false, true)]
    [InlineData(0.049, 0.3, false, false)]
    [InlineData(0.04, 0.3, true, true)]
    [InlineData(0.039, 0.3, true, false)]
    [InlineData(0.08, 0.8, false, true)]
    [InlineData(0.079, 0.8, false, false)]
    [InlineData(0.079, 0.8, true, false)]
    public void Clause_5_3_1_6_the_guia_flange_is_a_tenth_of_the_clear_distance_or_50_mm_and_40_mm_between_permanent_blocks(double flange, double clear, bool blocks, bool ok)
    {
        // "El canto del ala sea al menos 1/10 de la distancia libre entre nervios o 50 mm, tomándose el mayor de ambos" and "El espesor
        // mínimo del ala … es de 50 mm, y puede reducirse a 40 mm si se disponen bloques permanentes entre los nervios". With 300 mm clear
        // the tenth is 30 mm, so the 50 mm (or the blocks' 40 mm) governs; with 800 mm clear the tenth is 80 mm, which blocks do not lower.
        var s = new RibSection(clear + 0.1, 0.1, flange, flange + 0.2, blocks);
        var c = RibbedSlab.Conditions(s, null, ConcreteNdp.RecommendedProfile).Single(x => x.Key == "flange");
        Assert.Equal(ok, c.Ok);
    }

    [Fact]
    public void Clause_5_3_1_6_a_profile_with_other_limits_changes_every_condition()
    {
        // The limits are the profile's (a national annex's or a pack's); the recommended ones are the clause's own, so a profile that
        // names none is the clause. Ribs 1.3 m apart, 100 mm wide, 300 mm below a 130 mm flange, with a cross rib 3.5 m on, against a
        // stricter profile: ribs ≤ 1.2 m, depth ≤ 2.5 widths, the flange 12 % of the clear and 60 mm, cross ribs at 8 h.
        var s = new RibSection(1.3, 0.1, 0.13, 0.43);
        var strict = ConcreteNdp.RecommendedProfile with { RibSpacingMax = 1.2, RibDepthRatio = 2.5, RibFlangeFraction = 0.12, RibFlangeMin = 0.06, RibTransverseRatio = 8 };
        var cs = RibbedSlab.Conditions(s, 3.5, strict);
        Assert.All(cs, c => Assert.False(c.Ok, c.Key));
        Near([1.2, 0.25, 0.144, 3.44], cs.Select(c => c.Limit));
        Assert.All(RibbedSlab.Conditions(s, 3.5, ConcreteNdp.RecommendedProfile), c => Assert.True(c.Ok, c.Key));
    }

    [Fact]
    public void The_recommended_profile_holds_the_clauses_own_rib_limits()
    {
        // EN 1992-1-1 5.3.1(6) and 7.4.2(2), as the Código Estructural's Anejo 19 prints them (Guía §5.3.1, printed page 54).
        var p = ConcreteNdp.RecommendedProfile;
        Assert.Equal(1.5, p.RibSpacingMax);
        Assert.Equal(4, p.RibDepthRatio);
        Assert.Equal(0.1, p.RibFlangeFraction);
        Assert.Equal(0.05, p.RibFlangeMin);
        Assert.Equal(0.04, p.RibFlangeMinBlocks);
        Assert.Equal(10, p.RibTransverseRatio);
        Assert.Equal(3, p.RibWideFlangeRatio);
        Assert.Equal(0.8, p.RibWideFlangeFactor);
    }

    [Fact]
    public void Clause_6_1_a_rib_just_over_the_flanges_moment_has_the_bars_of_the_rectangle_when_its_stress_block_stays_in_the_flange()
    {
        // A 100 mm flange on a 500 mm spacing, 300 mm deep, C25/30, d = 254 mm, d' = 46 mm: the flange alone resists
        // M = η αcc fck/γc s hf (d − hf/2) = 16667 × 0.5 × 0.1 × 0.204 = 170.0 kN·m a rib. The stress block at its limit, λ x = 0.8 × 0.45 × d =
        // 91.4 mm, is still inside the 100 mm flange, so above 170.0 the section stays the rectangle of the spacing, doubly reinforced past
        // K' = 0.1968 (K = 0.2108): As' = (K − K') fck s d²/(fyd (d − d')) = 124.85 mm², and the bars do not jump with the moment.
        var s = new RibSection(0.5, 0.12, 0.10, 0.30);
        var below = RibbedSlab.Sagging(169.99983, s, 0.254, 0.046, C25);
        var above = RibbedSlab.Sagging(170.00017, s, 0.254, 0.046, C25);
        Assert.True(below.InFlange);
        Assert.True(above.InFlange);
        Assert.InRange(below.As2 * 1e6, 124.83, 124.87);
        Assert.InRange(above.As2 * 1e6, 124.83, 124.87);
        Assert.InRange(below.As * 1e6, 1877.3, 1877.6);
        Assert.InRange(above.As * 1e6, 1877.3, 1877.6);
        // A thinner flange (50 mm) is below the block's limit depth: there the T-section split of the book applies, as above.
        Assert.False(RibbedSlab.Sagging(170.00017, new RibSection(0.5, 0.12, 0.05, 0.30), 0.254, 0.046, C25).InFlange);
    }

    [Theory]
    [InlineData(0.23, true)]
    [InlineData(0.10, true)]
    [InlineData(0.09, false)]
    [InlineData(0.05, false)]
    public void Clause_6_1_a_rib_is_designed_only_where_its_bars_lie_below_the_compression_bars_edge_distance(double depth, bool designable)
    {
        // The edge distance 30 + 8 + 8 = 46 mm (cover, stirrup, half a 16 mm bar) is d' of the compression bars and h − d of the tension
        // bars: the effective depth d = h − 46 mm must be over d', or there is no lever arm between them (d − d' ≤ 0).
        Assert.Equal(designable, RibbedSlab.Designable(new RibSection(0.5, 0.1, 0.05, depth), C25));
    }

    [Fact]
    public void Clause_6_1_a_rib_too_shallow_for_its_bars_is_refused_and_not_designed_to_a_negative_lever_arm()
    {
        var input = new RibInput(new RibSection(0.5, 0.1, 0.05, 0.09), 0, 4, "simple", 1.0, null);
        var f = new ShellForces(0, 0, 0, -20, 0, 0, 0, 0);
        Assert.Throws<ArgumentException>(() => RibbedSlab.Design(input, C25, [0], [0], [], [[f]], [("c", "C")]));
    }

    static List<Check> RibChecks(RibSection s, double angle, params ShellForces[][] sets) =>
        RibbedSlab.Design(new RibInput(s, angle, 4, "simple", 1.0, 3.0), C25, Enumerable.Range(0, sets[0].Length).ToArray(), Enumerable.Range(0, sets[0].Length).ToArray(), [],
            sets, sets.Select((_, i) => ($"c{i}", $"Set {i}")).ToList()).Checks;

    static double Rho(List<Check> checks) => checks.Single(c => c.Key == "concrete.ribDeflection").Values.Single(v => v.Name == "ρ").Value;

    [Fact]
    public void Clause_7_4_2_the_ribs_rho_is_the_tension_bars_of_the_sagging_face_and_not_the_compression_bars_a_support_needs()
    {
        // The JRC-like rib 500 mm apart, 120 mm wide, a 50 mm flange, 300 mm deep (d = 254 mm), C25/30. A midspan of 30 kN·m a rib (60 kN·m/m)
        // is a rectangle on the spacing: K = 0.0372, As = 279.69 mm², ρ = As/(s d) = 0.2202 %. A support of 100 kN·m a rib hogs on the web
        // alone: K = 0.5167 is past K' = 0.1968, so its compression bars below, As' = 684.6 mm², are no tension bars of the span and must
        // not enter ρ of the span's deflection check.
        var s = new RibSection(0.5, 0.12, 0.05, 0.30);
        ShellForces M(double mx) => new(0, 0, 0, mx, 0, 0, 0, 0);
        var checks = RibChecks(s, 0, new[] { M(-60), M(200) });
        Assert.Equal(0.2202, Rho(checks), 4);
    }

    [Fact]
    public void Clause_7_4_2_a_rib_that_only_hogs_takes_rho_from_its_top_bars_as_a_cantilever_does()
    {
        // 15 kN·m a rib hogging on the 120 mm web, d = 254 mm: K = 0.0775, As = 144.80 mm² on top, ρ = As/(s d) = 0.1140 %; the bottom
        // bars are only the 40.65 mm² minimum (0.0320 %), which the deflection of a hogging-only rib is not read from.
        var s = new RibSection(0.5, 0.12, 0.05, 0.30);
        var checks = RibChecks(s, 0, new[] { new ShellForces(0, 0, 0, 30, 0, 0, 0, 0) });
        Assert.Equal(0.1140, Rho(checks), 4);
    }

    [Fact]
    public void Clause_7_4_2_a_cantilevers_rho_is_read_at_its_support_though_a_node_of_the_mesh_sags_beside_it()
    {
        // The same rib as above as a cantilever (K = 0.4): its support hogs 15 kN·m a rib (As = 144.80 mm², ρ = 0.1140 %) and a node of the
        // mesh sags 30 kN·m a rib (As = 279.69 mm², ρ = 0.2202 %): 7.4.2(1) reads a cantilever's ρ at its support, so it is the first.
        var s = new RibSection(0.5, 0.12, 0.05, 0.30);
        var forces = new[] { new ShellForces(0, 0, 0, 30, 0, 0, 0, 0), new ShellForces(0, 0, 0, -60, 0, 0, 0, 0) };
        var checks = RibbedSlab.Design(new RibInput(s, 0, 2, "cantilever", 0.4, 3.0), C25, [0, 1], [0, 1], [], [forces], [("c0", "Set 0")]).Checks;
        Assert.Equal(0.1140, Rho(checks), 4);
    }

    [Fact]
    public void Clause_6_1_ribs_along_neither_axis_are_refused_for_their_bars_would_be_filed_in_the_wrong_layer()
    {
        var f = new ShellForces(0, 0, 0, -20, 0, 0, 0, 0);
        var oblique = new RibInput(new RibSection(0.5, 0.1, 0.05, 0.3), 30, 4, "simple", 1.0, null);
        Assert.Throws<ArgumentException>(() => RibbedSlab.Design(oblique, C25, [0], [0], [], [[f]], [("c", "C")]));
        Assert.True(RibbedSlab.OnAxis(90));
        Assert.True(RibbedSlab.OnAxis(180));
        Assert.True(RibbedSlab.OnAxis(89.999));
        Assert.False(RibbedSlab.OnAxis(89.9));
    }

    [Fact]
    public void Clause_6_1_the_rib_bars_row_names_the_combination_of_the_face_that_needs_the_most_tension_bars()
    {
        var s = new RibSection(0.5, 0.12, 0.05, 0.30);
        ShellForces M(double mx) => new(0, 0, 0, mx, 0, 0, 0, 0);
        string? Combination(List<Check> checks) => checks.Single(c => c.Key == "concrete.ribBars").Combination;
        // 30 kN·m a rib sagging (279.7 mm²) in set 0 and 100 kN·m a rib hogging (the web alone: 1105 mm² on top) in set 1: the top bars govern.
        Assert.Equal("c1", Combination(RibChecks(s, 0, new[] { M(-60), M(0) }, new[] { M(0), M(200) })));
        // 80 kN·m sagging (the flange alone resists 95 kN·m: a rectangle, 788 mm²) against 15 kN·m hogging (144.8 mm²): the bottom bars govern.
        Assert.Equal("c0", Combination(RibChecks(s, 0, new[] { M(-160), M(0) }, new[] { M(0), M(30) })));
        // A hogging-only rib has no sagging combination: the row still names the one that hogs most.
        Assert.Equal("c1", Combination(RibChecks(s, 0, new[] { M(0), M(10) }, new[] { M(0), M(30) })));
    }

    [Fact]
    public void Clause_9_2_1_1_the_rib_bars_row_reads_As_max_at_the_node_where_the_bars_of_both_faces_meet_not_from_two_nodes_maxima()
    {
        // A 500 mm apart, 100 mm wide rib under a 50 mm flange, 200 mm deep: Ac = 0.1·0.2 + 0.4·0.05 = 0.04 m², As,max = 0.04 Ac = 1600 mm².
        // Node 0 sags 42 kN·m a rib (bars 713.51 mm² below, the 20.54 mm² minimum above: 734.05 mm² in all); node 1 hogs 44 kN·m a rib on
        // the web alone (901.07 mm² above, 688.55 mm² of compression bars below: 1589.62 mm²). Each node holds less than As,max, so the row
        // passes at 1589.62/1600 = 0.9935. Adding the two faces' largest bars, which no node holds at once (713.51 + 901.07 = 1614.58 mm²),
        // would fail it at 1.0091. The bars shown stay each face's largest.
        var s = new RibSection(0.5, 0.1, 0.05, 0.2);
        ShellForces M(double mx) => new(0, 0, 0, mx, 0, 0, 0, 0);
        var row = RibChecks(s, 0, new[] { M(-84), M(88) }).Single(c => c.Key == "concrete.ribBars");
        Assert.Equal(0.9935, row.Utilisation, 4);
        Assert.Equal(713.51, row.Values.Single(v => v.Name == "As bottom").Value * 100, 2);
        Assert.Equal(901.07, row.Values.Single(v => v.Name == "As top").Value * 100, 2);
    }

    [Fact]
    public void Clause_6_1_a_profile_that_caps_the_lever_arm_caps_the_flanges_outstands_too_so_the_bars_do_not_fall_across_the_flanges_resistance()
    {
        // A 500 mm apart, 200 mm wide rib under a 50 mm flange, 800 mm deep, C25/30, d = 754 mm: the flange alone resists
        // η αcc fck/γc s hf (d − hf/2) = 16667 × 0.5 × 0.05 × 0.729 = 303.75 kN·m a rib, and its arm d − hf/2 = 729 mm is past a profile's
        // 0.95 d = 716.3 mm. Below that moment the rectangle's bars are M/(fyd 0.95 d) = 303.75/(434783 × 0.7163) = 975.3 mm². Above it the
        // outstands (m1 = 16667 × 0.3 × 0.05 × 0.729 = 182.25 kN·m) and the web (121.5 kN·m, its arm capped at 0.95 d as well) add up to the
        // same 975.3 mm²: with the outstands at their uncapped arm they gave 965.1 mm², and more moment needed less steel.
        var capped = new ConcreteValues(25e6) { Ndp = ConcreteNdp.RecommendedProfile with { LeverArmMax = 0.95 } };
        var s = new RibSection(0.5, 0.2, 0.05, 0.8);
        var (below, above) = (RibbedSlab.Sagging(303.7497, s, 0.754, 0.046, capped), RibbedSlab.Sagging(303.7503, s, 0.754, 0.046, capped));
        Assert.True(below.InFlange);
        Assert.False(above.InFlange);
        Assert.InRange(below.As * 1e6, 975.2, 975.4);
        Assert.InRange(above.As * 1e6, 975.2, 975.4);
        // A profile with no cap keeps the book's equilibrium, the arm the block gives: the outstands at d − hf/2 = 729 mm (182.25 kN·m over
        // 434783 × 0.729 = 575.0 mm²) and the web at its own 729.0 mm (121.5 kN·m: 383.3 mm²), 958.3 mm² in all.
        Assert.InRange(RibbedSlab.Sagging(303.7503, s, 0.754, 0.046, C25).As * 1e6, 958.2, 958.4);
    }

    [Theory]
    [InlineData(0.0)]
    [InlineData(90.0)]
    [InlineData(180.0)]
    [InlineData(270.0)]
    public void Clause_7_4_2_a_rib_on_either_axis_reads_the_same_moments_whichever_way_its_angle_is_written(double angle)
    {
        // The same floor turned about: along the ribs one node hogs 30 kN·m/m (15 kN·m a rib on the 120 mm web, d = 254 mm, K = 0.0775,
        // As = 144.80 mm², ρ = 0.1140 %) and one has no moment along the ribs (0) while the moment across them is −30 kN·m/m. The rib never
        // sags, so ρ is read from its top bars at every angle. cos 90° is 6.1e-17, not 0: projected as it is, the −30 kN·m/m across the ribs
        // leaves a residual of −1e-31 along them at 90° and 270° that read as a sagging node and moved ρ to the minimum bars' 0.0320 %.
        var s = new RibSection(0.5, 0.12, 0.05, 0.30);
        var alongX = angle is 0 or 180;
        ShellForces Along(double m) => alongX ? new(0, 0, 0, m, 0, 0, 0, 0) : new(0, 0, 0, 0, m, 0, 0, 0);
        ShellForces Across(double m) => alongX ? new(0, 0, 0, 0, m, 0, 0, 0) : new(0, 0, 0, m, 0, 0, 0, 0);
        var checks = RibChecks(s, angle, new[] { Along(30), Across(-30) });
        Assert.Equal(0.1140, Rho(checks), 4);
    }

    [Fact]
    public void Clause_9_2_1_1_the_top_bars_of_a_rib_that_hogs_have_the_flanges_width_in_their_minimum_since_the_flange_is_in_tension()
    {
        // 9.2.1.1(1): As,min = 0.26 fctm/fyk bt d, bt the width of the tension zone; "for a T-beam with the flange in compression, only the
        // width of the web is taken". A 500 mm apart, 120 mm wide rib under a 50 mm flange, 300 mm deep, C25/30, d = 254 mm, fctm = 2.565 MPa:
        // 0.26 × 2.565/500 = 0.001334 of b d, so the web's 120 mm hold 40.65 mm² and the flange's 500 mm (b = s) hold 169.4 mm².
        // A node hogging 15 kN·m a rib needs 144.80 mm² on its web alone, under the 169.4 mm² its tension zone asks at least: the top
        // bars are the minimum. A node sagging 30 kN·m a rib has its flange in compression: its top bars are the web's 40.65 mm².
        var s = new RibSection(0.5, 0.12, 0.05, 0.30);
        ShellForces M(double mx) => new(0, 0, 0, mx, 0, 0, 0, 0);
        double Top(params ShellForces[] node) => RibChecks(s, 0, node).Single(c => c.Key == "concrete.ribBars").Values.Single(v => v.Name == "As top").Value * 100;
        Assert.Equal(169.4, Top(M(30)), 1);
        Assert.Equal(40.65, Top(M(-60)), 2);
    }

    [Fact]
    public void Clause_6_2_2_the_rib_shear_row_is_there_with_nothing_to_resist_where_no_node_off_the_supports_shears()
    {
        // The slab's four rib checks are always the four: a rib with no shear at its nodes off the supports' line (node 0 is on it, node 1
        // has none) shows VEd 0 against the VRd,c of its least bars, utilisation 0, and names no combination.
        var s = new RibSection(0.5, 0.12, 0.05, 0.30);
        var calm = new ShellForces(0, 0, 0, -60, 0, 0, 0, 0);
        var checks = RibbedSlab.Design(new RibInput(s, 0, 4, "simple", 1.0, 3.0), C25, [0, 1], [0, 1], [0], [[calm, calm]], [("c0", "Set 0")]).Checks;
        var row = checks.Single(c => c.Key == "concrete.ribShear");
        Assert.Equal(0, row.Utilisation);
        Assert.Equal(0, row.Values.Single(v => v.Name == "VEd").Value);
        Assert.True(row.Values.Single(v => v.Name == "VRd,c").Value > 0);
        Assert.Null(row.Combination);
    }

    [Theory]
    [InlineData(0.0)]
    [InlineData(90.0)]
    public void Clause_9_3_1_1_2_the_flanges_mesh_across_the_ribs_is_at_least_a_fifth_of_the_ribs_principal_bars_a_metre(double angle)
    {
        // 9.3.1.1(2): secondary transverse reinforcement of at least 20 % of the principal reinforcement in a one-way slab. The rib 500 mm apart,
        // 120 mm wide under a 50 mm flange, 300 mm deep, C25/30 (the rib of the span test above): a node sagging 30 kN·m a rib needs 279.69 mm²
        // below, 559.38 mm² a metre of slab, so the mesh across the ribs is 111.88 mm² a metre (the 9.2.1.1 minimum of the flange's mid-depth
        // is 33.34 mm² a metre). A node with no moment has the minimum bars, 40.65 mm² a rib, a fifth of which (16.26 mm² a metre) is under
        // the 9.2.1.1 minimum: the mesh is that minimum, 0.26 fctm/fyk × 1000 × 25 = 33.34 mm² a metre (fctm 2.565 MPa).
        var s = new RibSection(0.5, 0.12, 0.05, 0.30);
        var along = angle == 0;
        ShellForces M(double m) => along ? new(0, 0, 0, m, 0, 0, 0, 0) : new(0, 0, 0, 0, m, 0, 0, 0);
        double Across(double m)
        {
            var layers = RibbedSlab.Design(new RibInput(s, angle, 4, "simple", 1.0, 3.0), C25, [0], [0], [], [[M(m)]], [("c", "C")]).Layers;
            // Layers: x bottom, y bottom, x top, y top; the flange's mesh is the top one across the ribs.
            return layers[along ? 3 : 2][0] * 1e6;
        }
        Assert.Equal(111.88, Across(-60), 1);
        Assert.Equal(33.34, Across(0), 1);
    }

    // 5.3.2.1: beff = bw + Σ min(0.2 b_i + 0.1 l0, 0.2 l0, b_i), at most the spacing. The JRC's 500 mm ribs over 4 m take the whole
    // spacing (0.2·0.19 + 0.4 > 0.19); 1.5 m ribs 150 mm wide over 3 m do not: 0.15 + 2·(0.135 + 0.3) = 1.02 m simply supported, and
    // with l0 = 0.7·3 = 2.1 m on an interior span 0.15 + 2·(0.135 + 0.21) = 0.84 m.
    [Fact]
    public void Effective_flange_width_follows_5_3_2_1()
    {
        Assert.Equal(0.5, RibbedSlab.EffectiveFlange(Jrc, 4, "simply supported"), 9);
        Assert.Equal(0.5, RibbedSlab.EffectiveFlange(Jrc, 0, "simply supported"), 9);
        var wide = new RibSection(1.5, 0.15, 0.1, 0.45);
        Assert.Equal(1.02, RibbedSlab.EffectiveFlange(wide, 3, "simply supported"), 9);
        Assert.Equal(0.84, RibbedSlab.EffectiveFlange(wide, 3, "interior span"), 9);
        Assert.Equal(0.15 + 2 * (0.135 + 0.255), RibbedSlab.EffectiveFlange(wide, 3, "end span of a continuous slab"), 9);
        // In the flange the section is the rectangle beff wide.
        var m = 40.0;
        var sag = RibbedSlab.Sagging(m, wide, 0.4, 0.04, C25, 1.02);
        Assert.True(sag.InFlange);
        Assert.Equal(ConcreteDesign.Bending(m, 1.02, 0.4, 0.04, C25).As, sag.As, 12);
        Assert.True(sag.As >= RibbedSlab.Sagging(m, wide, 0.4, 0.04, C25).As);
    }
}
