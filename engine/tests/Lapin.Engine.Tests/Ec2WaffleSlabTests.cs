using Lapin.Analysis.Design;
using Lapin.Analysis.Solver;

namespace Lapin.Engine.Tests;

/// <summary>
/// The two-way (waffle) ribbed floor's checks (issue #120: ribbed, waffle and joist floors), which reuse the one-way rib's own
/// functions of <see cref="Ec2RibbedSlabTests"/>. The three reference books hold no worked waffle slab, so the numbers are the clauses'
/// applied by hand to the geometry and spans the books do print: the Concrete Centre's "Worked Examples to Eurocode 2" (CCIP-041),
/// Table 2.14, printed page 19, gives a standard waffle slab as "150 ribs @ 900 centres with 100 mm thick flange/slab. Web slope
/// 1:10", 325 mm deep; the JRC's "Eurocode 2: design of concrete buildings" (Walraven and Gmainer), §3.3.1.3, printed pages 94–95,
/// and the CCIP's Table C10 note 4, printed page 202, take a two-way slab's deflection on its shorter span and a flat slab's on its
/// longer (6.00 m and 6.90 m with d = 172 mm for the JRC's flat slab: l/d = 40.1); the Guía de aplicación del Código Estructural,
/// §5.3.1, printed page 54, holds the conditions that let a ribbed or waffle slab be taken as a slab. Every bar area below was
/// worked out apart from the code, from the equilibrium of the rectangular stress block M = fcd b λx (d − λx/2), As = M/(fyd z), not
/// from the closed form the code uses. The floor's first way is the one that runs along its angle, the second across it; a floor
/// reports its bars along x and along y, so rows are named by those axes, x first.
/// </summary>
public class Ec2WaffleSlabTests
{
    static readonly ConcreteValues C25 = new(25e6);

    /// <summary>The CCIP's waffle (page 19): ribs 150 mm at 900 mm centres under a 100 mm flange, 325 mm deep.</summary>
    static readonly RibSection Ccip = new(Spacing: 0.9, Width: 0.15, Flange: 0.1, Depth: 0.325);

    /// <summary>The rib of the one-way tests' span and deflection examples: 500 mm apart, 120 mm wide, a 50 mm flange, 300 mm deep: d = 254 mm in the first layer, 238 mm in the second (16 mm bars).</summary>
    static readonly RibSection Rib = new(0.5, 0.12, 0.05, 0.30);

    static RibInput Way(RibSection s, double angle = 0, double span = 4, string system = "simply supported", double k = 1.0) => new(s, angle, span, system, k, null);

    static ShellForces F(double mx = 0, double my = 0, double mxy = 0, double qx = 0, double qy = 0) => new(0, 0, 0, mx, my, mxy, qx, qy);

    static (double[][] Layers, List<Check> Checks) Waffle(RibInput first, RibSection second, double secondSpan, params ShellForces[] node) =>
        RibbedSlab.DesignTwoWay(first, second, secondSpan, C25, [0], [0], [], [node], [("c0", "Set 0")]);

    static Check Row(List<Check> checks, string key) => checks.Single(c => c.Key == key);

    static double Val(Check row, string name) => row.Values.Single(v => v.Name == name).Value;

    [Fact]
    public void Clause_5_3_1_6_the_CCIP_waffle_may_be_taken_as_a_slab_and_each_ways_cross_ribs_are_the_other_ways_ribs()
    {
        // Page 19: ribs 900 mm apart, 150 mm wide, a 100 mm flange, 325 mm deep, so the ribs below the flange are 225 mm and the clear
        // distance between two ribs is 750 mm both ways. Spacing 900 against 1500 (0.6); 225 against 4 × 150 = 600 (0.375); the flange
        // 100 mm against max(0.1 × 750, 50) = 75 mm (a least value: 75/100 = 0.75); the cross ribs, the other way's, 750 mm clear
        // against 10 × 325 = 3250 mm (0.2308). No cross rib needs stating: the waffle has them, so the row is a verified one.
        var row = Row(Waffle(Way(Ccip), Ccip, 4, F()).Checks, "concrete.ribConditions");
        Assert.True(row.Done);
        Assert.Equal(0.75, row.Utilisation, 9);
        foreach (var way in new[] { "x", "y" })
        {
            Assert.Equal(0.9, Val(row, $"s {way}"), 9);
            Assert.Equal(1.5, Val(row, $"s,max {way}"), 9);
            Assert.Equal(0.225, Val(row, $"h−hf {way}"), 9);
            Assert.Equal(0.6, Val(row, $"h−hf,max {way}"), 9);
            Assert.Equal(0.1, Val(row, $"hf {way}"), 9);
            Assert.Equal(0.075, Val(row, $"hf,min {way}"), 9);
            Assert.Equal(0.75, Val(row, $"cross rib {way}"), 9);
            Assert.Equal(3.25, Val(row, $"cross rib,max {way}"), 9);
        }
    }

    [Fact]
    public void Clause_5_3_1_6_a_waffle_whose_second_way_is_too_wide_fails_on_that_way_and_its_ribs_are_the_first_ways_cross_ribs()
    {
        // The first way is the CCIP's (900 mm apart, 150 mm wide); the second is 1.6 m apart and 200 mm wide under the same 100 mm flange and
        // 325 mm depth: its spacing is over 1500 mm (1.6/1.5 = 1.0667), its flange is under max(0.1 × 1400, 50) = 140 mm (140/100 = 1.4,
        // the worst), its depth 225 mm is under 4 × 200. The first way's cross ribs are the second way's, 1400 mm clear (under 3250 mm), the
        // second's are the first's, 750 mm clear. The first way's own conditions all hold.
        var second = new RibSection(1.6, 0.2, 0.1, 0.325);
        var row = Row(Waffle(Way(Ccip), second, 4, F()).Checks, "concrete.ribConditions");
        Assert.Equal(1.4, row.Utilisation, 9);
        Assert.Equal(1.4, Val(row, "cross rib x"), 9);
        Assert.Equal(0.75, Val(row, "cross rib y"), 9);
        Assert.Equal(1.6, Val(row, "s y"), 9);
        Assert.Equal(0.14, Val(row, "hf,min y"), 9);
        Assert.Equal(0.075, Val(row, "hf,min x"), 9);
    }

    [Fact]
    public void Clause_6_1_each_way_reads_the_Wood_Armer_moment_of_its_own_direction_times_its_own_spacing()
    {
        // A node with mx = −20, my = −10 and mxy = 5 kN·m/m (sagging, the bottom in tension): Wood–Armer's bottom moments are mx* = 20 + |5| = 25
        // and my* = 10 + 5 = 15 kN·m/m, and no top moment (the top faces carry 20 − 5 = 15 > 0 and 10 − 25/20 = 8.75 > 0: none). The ribs along x,
        // 500 mm apart, take 25 × 0.5 = 12.5 kN·m each, those along y, 600 mm apart, 15 × 0.6 = 9 kN·m each.
        var checks = Waffle(Way(Rib), new RibSection(0.6, 0.12, 0.05, 0.30), 4, F(mx: -20, my: -10, mxy: 5)).Checks;
        Assert.Equal(12.5, Val(Row(checks, "concrete.ribBars:x"), "MEd sag"), 9);
        Assert.Equal(9.0, Val(Row(checks, "concrete.ribBars:y"), "MEd sag"), 9);
        Assert.Equal(0, Val(Row(checks, "concrete.ribBars:x"), "MEd hog"), 9);
        Assert.Equal(0, Val(Row(checks, "concrete.ribBars:y"), "MEd hog"), 9);
    }

    [Fact]
    public void Clause_6_1_a_twisting_moment_alone_loads_both_faces_of_both_ways_where_a_one_way_rib_reads_none()
    {
        // mxy = 8 kN·m/m with no mx or my: Wood–Armer gives 8 kN·m/m on each face in each way (mx* = my* = 0 + 8; the top 0 − 8), so the ribs
        // 500 mm apart take 4 kN·m below and 4 kN·m above, in x and in y. The one-way rib along x reads the moment about its own axis (mx)
        // alone: zero.
        var checks = Waffle(Way(Rib), Rib, 4, F(mxy: 8)).Checks;
        foreach (var way in new[] { "x", "y" })
        {
            Assert.Equal(4.0, Val(Row(checks, $"concrete.ribBars:{way}"), "MEd sag"), 9);
            Assert.Equal(4.0, Val(Row(checks, $"concrete.ribBars:{way}"), "MEd hog"), 9);
        }
        var oneWay = RibbedSlab.Design(Way(Rib), C25, [0], [0], [], [[F(mxy: 8)]], [("c0", "Set 0")]).Checks;
        Assert.Equal(0, Val(Row(oneWay, "concrete.ribBars"), "MEd sag"), 9);
        Assert.Equal(0, Val(Row(oneWay, "concrete.ribBars"), "MEd hog"), 9);
    }

    [Fact]
    public void Clause_6_1_the_ribs_bars_are_the_one_way_ribs_for_the_same_moment_and_the_second_layers_lie_a_bar_higher()
    {
        // 30 kN·m a rib (60 kN·m/m over 0.5 m): the first layer (the ribs along x) is d = 300 − 46 = 254 mm and needs 279.69 mm² (the block's
        // equilibrium in the flange's rectangle: λx = 14.59 mm, z = 246.70 mm); the second (along y), crossing above it by a 16 mm bar, is
        // d = 238 mm and needs 299.77 mm² for the same 30 kN·m (λx = 15.64 mm, z = 230.18 mm). The first is the one-way rib's number,
        // which the one-way tests own.
        var x = Row(Waffle(Way(Rib), Rib, 4, F(mx: -60)).Checks, "concrete.ribBars:x");
        var y = Row(Waffle(Way(Rib), Rib, 4, F(my: -60)).Checks, "concrete.ribBars:y");
        Assert.Equal(279.69, Val(x, "As bottom") * 100, 2);
        Assert.Equal(0.254, Val(x, "d"), 9);
        Assert.Equal(299.77, Val(y, "As bottom") * 100, 2);
        Assert.Equal(0.238, Val(y, "d"), 9);
        var oneWay = RibbedSlab.Design(Way(Rib), C25, [0], [0], [], [[F(mx: -60)]], [("c0", "Set 0")]).Checks;
        Assert.Equal(Val(Row(oneWay, "concrete.ribBars"), "As bottom"), Val(x, "As bottom"), 9);
    }

    [Fact]
    public void Clause_6_1_the_ribs_bars_are_reported_a_metre_in_the_layer_of_their_own_way_with_the_ribs_least_bars_on_top()
    {
        // mx = −60: the ribs along x need 279.69 mm² below (559.38 mm²/m over 0.5 m: the x bottom layer); the ribs along y have their least
        // bars, 0.26 fctm/fyk bw d = 0.26 × 2.565/500 × 120 × 238 = 38.09 mm² (76.19 mm²/m, the y bottom layer). The top layers hold each
        // way's least web bars (40.65 mm² over 0.5 m = 81.31 mm²/m along x, 38.09 mm² = 76.19 mm²/m along y), over the flange's mesh at its
        // mid-depth, 0.26 fctm/fyk × 1000 × 25 mm = 33.34 mm²/m.
        var layers = Waffle(Way(Rib), Rib, 4, F(mx: -60)).Layers;
        Assert.Equal(4, layers.Length);
        Assert.Equal(559.38, layers[0][0] * 1e6, 1);
        Assert.Equal(76.19, layers[1][0] * 1e6, 1);
        Assert.Equal(81.31, layers[2][0] * 1e6, 1);
        Assert.Equal(76.19, layers[3][0] * 1e6, 1);
    }

    [Fact]
    public void Clause_9_2_1_1_the_top_layers_are_at_least_the_flanges_minimum_mesh_where_the_ribs_least_bars_are_less()
    {
        // Ribs 1.2 m apart and 60 mm wide: the least bars of a web, 0.26 fctm/fyk × 60 × 254 = 20.33 mm², are 16.94 mm²/m over the spacing
        // (15.88 mm²/m for the second layer's 238 mm), under the flange's mesh of 33.34 mm²/m: the top layers are that mesh.
        var thin = new RibSection(1.2, 0.06, 0.05, 0.30);
        var layers = Waffle(Way(thin), thin, 4, F()).Layers;
        Assert.Equal(33.34, layers[2][0] * 1e6, 1);
        Assert.Equal(33.34, layers[3][0] * 1e6, 1);
    }

    [Fact]
    public void Clause_6_1_ribs_along_y_first_carry_the_first_ways_section_in_the_y_layers()
    {
        // The first way runs along 90°, along y, 600 mm apart; the second way, along x, is 900 mm apart. mx = −90 kN·m/m is carried by the
        // ribs along x (the second way), 81 kN·m each over 0.9 m; my = −60 by those along y, 36 kN·m each over 0.6 m. The rows are named by
        // their axes, x first.
        var first = new RibSection(0.6, 0.12, 0.05, 0.30);
        var second = new RibSection(0.9, 0.12, 0.05, 0.30);
        var (layers, checks) = Waffle(Way(first, 90), second, 4, F(mx: -90, my: -60));
        Assert.Equal(new[] { "concrete.ribBars:x", "concrete.ribBars:y" }, checks.Where(c => c.Key.StartsWith("concrete.ribBars")).Select(c => c.Key));
        Assert.Equal(0.9, Val(Row(checks, "concrete.ribBars:x"), "s"), 9);
        Assert.Equal(81.0, Val(Row(checks, "concrete.ribBars:x"), "MEd sag"), 9);
        Assert.Equal(0.6, Val(Row(checks, "concrete.ribBars:y"), "s"), 9);
        Assert.Equal(36.0, Val(Row(checks, "concrete.ribBars:y"), "MEd sag"), 9);
        // The bars a rib needs over its own spacing: the x layer's are the 81 kN·m ribs' over 0.9 m, the y layer's the 36 kN·m ribs' over 0.6 m.
        Assert.Equal(Val(Row(checks, "concrete.ribBars:x"), "As bottom") * 1e-4 / 0.9, layers[0][0], 12);
        Assert.Equal(Val(Row(checks, "concrete.ribBars:y"), "As bottom") * 1e-4 / 0.6, layers[1][0], 12);
    }

    [Fact]
    public void Clause_6_2_2_each_ways_shear_is_the_shear_of_its_own_direction_over_its_own_spacing()
    {
        // qx = 10 and qy = 20 kN/m at a node off the supports: the ribs along x, 500 mm apart, shear 5 kN each, those along y, 600 mm
        // apart, 12 kN each.
        var checks = Waffle(Way(Rib), new RibSection(0.6, 0.12, 0.05, 0.30), 4, F(qx: 10, qy: 20)).Checks;
        var sx = Row(checks, "concrete.ribShear:x");
        var sy = Row(checks, "concrete.ribShear:y");
        Assert.Equal(5.0, Val(sx, "VEd"), 9);
        Assert.Equal(12.0, Val(sy, "VEd"), 9);
        Assert.Equal(sx.Utilisation, Val(sx, "VEd") / Val(sx, "VRd,c"), 9);
        Assert.Equal(sy.Utilisation, Val(sy, "VEd") / Val(sy, "VRd,c"), 9);
    }

    [Fact]
    public void Clause_6_2_2_the_shear_at_a_node_on_the_supports_is_not_read_and_both_rows_stay_with_nothing_to_resist()
    {
        var checks = RibbedSlab.DesignTwoWay(Way(Rib), Rib, 4, C25, [0], [0], [0], [[F(qx: 40, qy: 40)]], [("c0", "Set 0")]).Checks;
        foreach (var way in new[] { "x", "y" })
        {
            var row = Row(checks, $"concrete.ribShear:{way}");
            Assert.Equal(0, row.Utilisation);
            Assert.Equal(0, Val(row, "VEd"));
            Assert.Null(row.Combination);
        }
    }

    [Fact]
    public void Clause_7_4_2_a_two_way_floors_deflection_is_read_on_its_shorter_span_with_that_ways_bars()
    {
        // JRC §3.3.1.3 (printed page 94): "In the case of a two-way spanning slab, the check has to be carried on the basis of the shorter
        // span"; CCIP Table C10 note 4 (page 202). A 218 mm waffle (d = 172 mm in the first layer, 156 mm in the second, 16 mm bars) with its
        // ribs along x spanning the JRC's 6.90 m and those along y 6.00 m: the ribs along y govern, L/d = 6.00/0.156 = 38.46. Their ρ is
        // their own bars' over their spacing and depth: my = −10 kN·m/m is 5 kN·m a rib, which needs 74.65 mm² at d = 156 mm (λx = 3.895 mm,
        // z = 154.05 mm), ρ = 74.65/(500 × 156) = 0.0957 %, not the 60 kN·m a rib of the other way (mx = −120).
        var s = new RibSection(0.5, 0.12, 0.05, 0.218);
        var row = Row(Waffle(Way(s, 0, 6.9), s, 6.0, F(mx: -120, my: -10)).Checks, "concrete.ribDeflection");
        Assert.Equal(6.0, Val(row, "L"), 9);
        Assert.Equal(38.4615, Val(row, "L/d"), 4);
        Assert.Equal(0.0957, Val(row, "ρ"), 4);
        Assert.Equal(1.0, Val(row, "K"), 9);
    }

    [Fact]
    public void Clause_7_4_2_the_deflection_of_a_two_way_floor_does_not_depend_on_which_way_comes_first()
    {
        // The same floor with its first way along y (6.00 m) and its second along x (6.90 m): the shorter span is still the ribs along y.
        var s = new RibSection(0.5, 0.12, 0.05, 0.218);
        var a = Row(Waffle(Way(s, 0, 6.9), s, 6.0, F(mx: -120, my: -10)).Checks, "concrete.ribDeflection");
        var b = Row(Waffle(Way(s, 90, 6.0), s, 6.9, F(mx: -120, my: -10)).Checks, "concrete.ribDeflection");
        foreach (var name in new[] { "L", "L/d", "ρ", "limit" }) Assert.Equal(Val(a, name), Val(b, name), 12);
        Assert.Equal(a.Utilisation, b.Utilisation, 12);
    }

    [Fact]
    public void Clause_7_4_2_a_waffle_flat_slab_is_read_on_its_longer_span_with_Table_7_4N_K_of_1_2()
    {
        // JRC §3.3.1.3 (page 95): "For flat slab the longer span ly = 7125 − 125 − 100 = 6900 mm has to be considered", l/d = 6900/172 = 40.1
        // (here the same 6.90 m for the ribs along x, d = 172 mm of the 218 mm waffle); CCIP note 4: "the longer span in flat slabs". Table
        // 7.4N's flat slab is K = 1.2.
        var s = new RibSection(0.5, 0.12, 0.05, 0.218);
        var row = Row(Waffle(Way(s, 0, 6.9, "flat slab", 1.2), s, 6.0, F(mx: -120, my: -10)).Checks, "concrete.ribDeflection");
        Assert.Equal(6.9, Val(row, "L"), 9);
        Assert.Equal(40.1163, Val(row, "L/d"), 4);
        Assert.Equal(1.2, Val(row, "K"), 9);
        Assert.Contains("flat slab", row.Note);
    }

    [Fact]
    public void Clause_7_4_2_two_equal_spans_are_read_on_the_ribs_along_x()
    {
        var s = new RibSection(0.5, 0.12, 0.05, 0.218);
        var row = Row(Waffle(Way(s, 0, 6.0), s, 6.0, F(mx: -60, my: -60)).Checks, "concrete.ribDeflection");
        Assert.Equal(6.0 / 0.172, Val(row, "L/d"), 9);
    }

    [Fact]
    public void Clause_5_3_2_1_each_ways_flange_is_the_effective_width_of_its_own_span()
    {
        // 1.5 m ribs 150 mm wide: over a 3 m span 0.15 + 2 × (0.2 × 0.675 + 0.1 × 3) = 1.02 m (the one-way test's own number); over 6 m
        // 0.2 b_i + 0.1 l0 = 0.735 m is over b_i = 0.675 m, so the flange is the whole spacing, 1.5 m.
        var wide = new RibSection(1.5, 0.15, 0.1, 0.45);
        var checks = Waffle(Way(wide, 0, 3), wide, 6, F(mx: -40, my: -40)).Checks;
        Assert.Equal(1.02, Val(Row(checks, "concrete.ribBars:x"), "beff"), 9);
        Assert.Equal(1.5, Val(Row(checks, "concrete.ribBars:y"), "beff"), 9);
    }

    [Fact]
    public void Clause_6_1_a_waffle_whose_second_layer_has_no_lever_arm_is_refused_though_the_first_has()
    {
        // 46 mm from a face to the bars: a 100 mm slab has d = 54 mm over d' = 46 mm for the first layer, but the second layer, a 16 mm bar
        // higher, has d = 38 mm, under d': no lever arm between its bars (6.1).
        var shallow = new RibSection(0.5, 0.1, 0.05, 0.1);
        Assert.True(RibbedSlab.Designable(shallow, C25));
        Assert.False(RibbedSlab.Designable(shallow, C25, C25.Bar));
        Assert.Throws<ArgumentException>(() => Waffle(Way(shallow), shallow, 4, F(mx: -5)));
    }

    [Fact]
    public void Clause_6_1_ribs_along_neither_axis_are_refused_for_a_waffle_too()
    {
        Assert.Throws<ArgumentException>(() => Waffle(Way(Rib, 30), Rib, 4, F(mx: -5)));
    }

    [Fact]
    public void A_waffles_two_ways_are_one_slab_so_a_different_flange_or_depth_is_refused()
    {
        Assert.Throws<ArgumentException>(() => Waffle(Way(Rib), Rib with { Flange = 0.06 }, 4, F()));
        Assert.Throws<ArgumentException>(() => Waffle(Way(Rib), Rib with { Depth = 0.32 }, 4, F()));
    }

    [Fact]
    public void Clause_6_1_each_ways_row_names_the_combination_of_the_face_that_needs_the_most_tension_bars()
    {
        // Set 0 sags mx = −60 kN·m/m (30 kN·m a rib along x: 279.7 mm²); set 1 hogs my by 200 kN·m/m (100 kN·m a rib along y on the web
        // alone, far more bars than any sagging there). The ribs along x are governed by set 0, those along y by set 1.
        var checks = RibbedSlab.DesignTwoWay(Way(Rib), Rib, 4, C25, [0], [0], [], [[F(mx: -60)], [F(my: 200)]], [("c0", "Set 0"), ("c1", "Set 1")]).Checks;
        Assert.Equal("c0", Row(checks, "concrete.ribBars:x").Combination);
        Assert.Equal("c1", Row(checks, "concrete.ribBars:y").Combination);
    }
}
