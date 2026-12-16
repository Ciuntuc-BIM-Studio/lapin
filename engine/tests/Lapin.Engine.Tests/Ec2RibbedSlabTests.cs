using Lapin.Analysis.Design;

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
}
