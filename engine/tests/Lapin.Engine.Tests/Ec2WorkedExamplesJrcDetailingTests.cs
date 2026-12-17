using Lapin.Analysis.Design;
using Lapin.Analysis.Solver;

namespace Lapin.Engine.Tests;

/// <summary>
/// The detailing limits of EN 1992-1-1 section 9 against the JRC's worked example "Eurocode 2: design of concrete buildings",
/// §4.2.2-4.2.4, printed pages 114-127 (GitHub #120): the minimum and maximum steel of the beams A2-B2-C2 and B1-B2-B3 (pages
/// 114-115 and 118), of the slab AB12 (pages 121-122) and of the column B2 (pages 123-127, Table 4.2.11), and the minimum
/// shear links 9.2.2(5) of the beams.
/// <para>
/// What the engine does not check, and so what these tests leave out: the shift rule of 9.2.1.3(2) (al = 0.45 d cot θ = 400 mm
/// on pages 114-115 and 118, al = d = 132 mm for the slab on page 122); the maximum link spacings of 9.2.2(6)-(8) (sl,max =
/// st,max = 0.75 d = 266 mm, pages 114-115 and 118-119); the slab's smax,slabs = min(2h, 250 mm) of 9.3.1.1(3) (page 122); the
/// column's bar diameter, link diameter and link spacing of 9.5.2-9.5.3, with the 0.6 reduction near slabs and at laps
/// (pages 123-125 and Table 4.2.12, page 127); and, for a beam hogging over a support, As,min on the flange's width b_t
/// (518 mm² and 282 mm² on pages 115 and 118): <see cref="ConcreteMembers"/> takes As,min on the web in both faces. The
/// JRC's As,max for the T-beams (6520 mm² on page 115) is 0.04 of the whole T's area, which a member's web rectangle does not
/// carry, and the 722 mm² on page 118 cannot be 0.04 Ac of any section 250 mm wide and 400 mm deep (that alone gives
/// 4000 mm²), so neither is pinned. None of them is built here.
/// </para>
/// </summary>
public class Ec2WorkedExamplesJrcDetailingTests
{
    /// <summary>
    /// The beams' C25/30 with their cover and bars (§4.2.2, page 114): c_nom 30 mm, links ϕ_w 8 mm, bars ϕ 16 mm, so on the
    /// 400 mm beams d = 400 − 30 − 8 − 16/2 = 354 mm (page 115), the engine's own edge distance of cover + link + half a bar.
    /// </summary>
    static readonly ConcreteValues C25 = new(25e6, Cover: 0.030, Bar: 0.016, Stirrup: 0.008);

    /// <summary>The slab's bars (§4.2.3.1, page 121): ϕ 12 mm in both layers, so d = 180 − 30 − 12 − 12/2 = 132 mm, the inner layer's depth.</summary>
    static readonly ConcreteValues C25Slab = new(25e6, Cover: 0.030, Bar: 0.012, Stirrup: 0.012);

    /// <summary>The column's C30/37 (§4.2.4.1, page 124): fctm = 0.30·30^(2/3) = 2.90 N/mm².</summary>
    static readonly ConcreteValues C30 = new(30e6);

    static ForceSet Set(double l, params Section[] sections) => new("uls/test", "test", sections, l);

    static Check Get(List<Check> cs, string key) => cs.Single(c => c.Key == key);
    static double V(Check c, string name) => c.Values.Single(v => v.Name == name).Value;

    /// <summary>The beams' web, b_w = 250 mm, h = 400 mm, over the 7000 mm bays of Figure 4.2.9 (page 115).</summary>
    static ConcreteMember Beam => new(0.25, 0.40, 7.0, false, C25, 7.0, 7.0);

    /// <summary>Column B2, 500 mm square (Table 4.2.11's As,min2 = 500 mm² = 0.002 Ac, page 127), one storey of 3 m with a constant axial force NEd (kN, compression).</summary>
    static ConcreteMember ColumnB2 => new(0.5, 0.5, 3.0, true, C30, 3.0, 3.0);
    static ForceSet Compression(double nEd) => Set(3.0, new Section(0, -nEd, 0, 0, 0, 0, 0), new Section(3.0, -nEd, 0, 0, 0, 0, 0));

    [Theory]
    [InlineData(0.250, 118.04, 118)] // positive moments, the web alone (A2-B2-C2 page 115, B1-B2-B3 page 118)
    [InlineData(1.100, 519.37, 518)] // negative moments of A2-B2-C2 (page 115)
    [InlineData(0.600, 283.30, 282)] // negative moments of B1-B2-B3 (page 118)
    public void Clause_9_2_1_1_1_minimum_tension_steel_of_the_JRC_beams(double bt, double engine, double printed)
    {
        // As,min = max(0.26 fctm/fyk, 0.0013) bt d (eq. 9.1N), d = 354 mm: fctm = 0.30·25^(2/3) = 2.5650 N/mm² (the JRC prints
        // 2.56), so 0.26·2.5650/500 = 0.0013338 > 0.0013, the ratio the JRC rounds to 0.00133. At bt = 250 mm that is
        // 0.0013338·250·354 = 118.04 mm²; the JRC's 518 and 282 mm² come from the rounded 0.00133 and sit 1.5 and 0.8 mm² under
        // the unrounded 519.37 and 283.30, so the printed figures are matched within 2 mm², not exactly.
        var asMin = ConcreteDesign.MinAs(bt, 0.354, C25) * 1e6;
        Assert.Equal(engine, asMin, 2);
        Assert.Equal(printed, asMin, 2.0);
    }

    [Fact]
    public void Clause_9_2_1_1_1_a_lightly_loaded_JRC_beam_gets_its_As_min_in_both_faces()
    {
        // 10 kN·m sagging on the 250 × 400 web: K = 10/(0.25·0.354²·25 000) = 0.01277, z ≈ 0.99 d and
        // As = 10/(434 783·0.3507) = 0.66 cm², under the 118.04 mm² of the clause, which governs and is laid top and bottom
        // (the beam does not know which face a later load case puts in tension). As,max = 0.04 Ac of the 250 × 400 rectangle.
        Assert.Equal(0.354, 0.40 - C25.Edge, 9);
        var (checks, need) = ConcreteMembers.Check(Beam, [Set(7.0, new Section(0, 0, 0, 0, 0, 0, 0), new Section(3.5, 0, 0, 0, 0, 0, 10), new Section(7.0, 0, 0, 0, 0, 0, 0))]);
        var bending = Get(checks, "concrete.bending");
        Assert.Equal(1.1804, V(bending, "As,min"), 4);
        Assert.Equal(40.0, V(bending, "As,max"), 6);
        Assert.Equal(1.1804, need.Bottom * 1e4, 4);
        Assert.Equal(1.1804, need.Top * 1e4, 4);
    }

    [Fact]
    public void Clause_9_2_2_5_minimum_shear_links_of_the_JRC_beams_rho_w_min_0_0008()
    {
        // ρw,min = 0.08 √fck/fyk = 0.08·5/500 = 0.0008 (9.5N; JRC page 114), so Asw/s ≥ 0.0008 bw = 0.0008·250 = 0.20 mm²/mm
        // (pages 115 and 118), which is 0.20·10⁻³ m²/mm = 2.0·10⁻⁴ m²/m. Its cot θ is the 2.5 the JRC takes for al = 0.45 d cot θ.
        var st = ConcreteDesign.Stirrups(30, 0.25, 0.354, C25)!.Value;
        Assert.Equal(0.0008, st.AswSMin / 0.25, 9);
        Assert.Equal(2.0e-4, st.AswSMin, 12);
        Assert.Equal(2.5, st.CotTheta, 9);
        // In the beam's check: 30 kN of shear is under VRd,c = 35.9 kN there (k = 1.752, vmin = 0.406 N/mm²), so the minimum links
        // are what the beam needs, 2.0 cm²/m.
        var (checks, need) = ConcreteMembers.Check(Beam, [Set(7.0, new Section(0, 0, 30, 0, 0, 0, 0), new Section(3.5, 0, 0, 0, 0, 0, 10), new Section(7.0, 0, -30, 0, 0, 0, 0))]);
        var shear = Get(checks, "concrete.shear");
        Assert.Equal(2.0, V(shear, "Asw/s,min"), 6);
        Assert.Equal(2.0, V(shear, "Asw/s"), 6);
        Assert.Equal(2.0e-4, need.Stirrups, 12);
    }

    [Fact]
    public void Clause_9_3_1_1_1_minimum_steel_of_the_JRC_slab_AB12_per_metre()
    {
        // §4.2.3.1, pages 121-122: h = 180 mm, d = 180 − 30 − 12 − 12/2 = 132 mm, and for a strip bt = 1 mm As,min = 0.00133 d =
        // 0.176 mm²/mm. The unrounded ratio 0.0013338 on the metre's strip is 0.0013338·1000·132 = 176.06 mm²/m = 1.7606 cm²/m.
        Assert.Equal(0.132, 0.180 - C25Slab.Edge, 9);
        var asMin = ConcreteDesign.MinAs(1.0, 0.132, C25Slab);
        Assert.Equal(1.7606, asMin * 1e4, 4);
        Assert.Equal(0.176, asMin * 1e6 / 1000, 3);
    }

    [Fact]
    public void Clause_9_5_2_column_B2_As_min_from_the_axial_force_JRC_Table_4_2_11()
    {
        // Table 2.3.4 (page 35), the top of column B2, "min N": NEd = 5672.18 kN. As,min1 = 0.10 NEd/fyd = 0.10·5672.18/434.78 =
        // 1304.6 mm², the 1305 mm² printed in Table 4.2.11's first row (page 127); As,min2 = 0.002 Ac = 0.002·250 000 = 500 mm²
        // is under it. As,max = 0.04 Ac = 10 000 mm² (page 124, "As,max = 10000 mm²").
        var (checks, _) = ConcreteMembers.Check(ColumnB2, [Compression(5672.18)]);
        var column = Get(checks, "concrete.column");
        Assert.Equal(1304.6, V(column, "As,min") * 100, 1);
        Assert.Equal(1305, V(column, "As,min") * 100, 0);
        Assert.Equal(10000, V(column, "As,max") * 100, 6);
    }

    [Theory]
    // Table 4.2.11 (page 127): floor, As,rqd, As,min1, the larger of As,min1 and As,min2 = 500, and As,disp, in mm².
    [InlineData("L-2/L-1", 5581, 1305, 1305, 5892)]
    [InlineData("L-1/L0", 3551, 1177, 1177, 3768)]
    [InlineData("L0/L1", 1082, 1012, 1012, 1232)]
    [InlineData("L1/L2", 0, 838, 838, 904)]
    [InlineData("L2/L3", 0, 670, 670, 904)]
    [InlineData("L3/L4", 0, 504, 504, 628)]
    [InlineData("L4/L5", 0, 344, 500, 628)]
    [InlineData("L5/Roof", 0, 216, 500, 628)]
    public void Clause_9_5_2_column_B2_limits_bracket_the_bars_the_JRC_disposes_on_each_floor(string floor, double asRqd, double asMin1, double asMin, double asDisp)
    {
        // The report prints no NEd for the other floors, so each is the one that gives its As,min1: NEd = As,min1·fyd/0.10 with
        // fyd = 500/1.15 = 434.78 N/mm². The engine's As,min must then be the larger of that and 0.002 Ac = 500 mm² (the last two
        // floors, where 0.10 NEd/fyd falls under it), and the bars the JRC disposes must lie between the larger of that and As,rqd
        // and As,max = 0.04 Ac = 10 000 mm² (9.5.2(3)).
        var nEd = asMin1 * 1e-6 * C30.Fyd / 0.10;
        var (checks, _) = ConcreteMembers.Check(ColumnB2, [Compression(nEd)]);
        var column = Get(checks, "concrete.column");
        var (min, max) = (V(column, "As,min") * 100, V(column, "As,max") * 100);
        Assert.Equal(asMin, min, 0);
        Assert.Equal(10000, max, 6);
        Assert.True(asDisp >= Math.Max(asRqd, min) && asDisp <= max, $"{floor}: As,disp {asDisp} mm² outside [{Math.Max(asRqd, min):0}, {max:0}] mm²");
    }
}
