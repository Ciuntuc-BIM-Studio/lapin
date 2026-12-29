using Lapin.Analysis.Design;

namespace Lapin.Engine.Tests;

/// <summary>
/// The last two clauses of the CCIP's continuous ribbed slab, <i>Worked Examples to Eurocode 2</i> (Goodchild et al., CCIP-041,
/// The Concrete Centre, December 2009), §3.3.8 "Indirect supports" and §3.3.9 "Other checks", printed page 64 (the book counts
/// ten fewer pages than the PDF): the ribs' reactions that the supporting beam strips must hang (EN 1992-1-1 9.2.5, Figure 9.7)
/// and the shear between a rib's web and its flange (6.2.4(6)). The slab is C35/45 with B500 bars, ribs 900 mm apart under a
/// 100 mm flange, 300 mm deep. The rib shears these clauses take, 26.5 kN at support A and 37.9 kN at support B, are printed in
/// §3.3.7 (pages 62-63); this class takes them as given (Ec2RibbedSlabTests checks the one at A).
/// Spanish values: the Código Estructural's Anejo 19 has both clauses, as 9.2.5 and 6.2.4(6).
/// <para>
/// A gap, not built: the engine has no 9.2.5 check, so it asks no suspension links of a beam that carries a slab or a beam
/// at its underside, and its ribbed-floor run (<see cref="RibbedSlab"/>) has no web–flange junction. The first is written out
/// below with the engine's own fyd, as the clause's arithmetic, so a check that is built later has the book's numbers to
/// match; the second is <see cref="ConcreteDesign.WebFlange"/>, which the book's rib is read through.
/// </para>
/// </summary>
public class Ec2WorkedExamplesCcipRibbedSupportsTests
{
    /// <summary>C35/45 with the book's B500 bars: γs 1.15, so fyd = 500/1.15 = 434.8 MPa, and γc 1.5, αct 1.0 for fctd (6.2.4(6)).</summary>
    static readonly ConcreteValues C35 = new(35e6);

    /// <summary>The rib spacing, the flange the book takes whole (b = 900 mm, page 56), and the flange's thickness.</summary>
    const double Spacing = 0.9, Hf = 0.1;
    /// <summary>
    /// The rib's width at the flange's underside: 150 mm at its foot and the 1:10 sides over the 200 mm below the flange, 190 mm,
    /// the width the book's own cross rib and its self-weight take (page 53).
    /// </summary>
    const double TopWidth = 0.19;

    /// <summary>The junction of one side of the flange and the rib with the shear that the flange's force grows with (kN a rib), at the effective depth d (m).</summary>
    static ConcreteDesign.FlangeShearReading Junction(double v, double d, ConcreteValues c) =>
        ConcreteDesign.WebFlange(TopWidth, Spacing, (Spacing - TopWidth) / 2, Hf, d, v, c);

    [Fact]
    public void Clause_9_2_5_the_hanging_steel_at_support_A_is_the_ribs_shear_over_fyd()
    {
        // §3.3.8, printed page 64: the ribs are not carried at the top of the beam strips A to D, so the strips hang their reaction
        // in links, As,req = VEd/fyd. At A, VEd = 26.5 kN a rib (§3.3.7, page 62) and fyd = 500/1.15 = 434.8 MPa (page 64):
        // As,req = 26.5/434 783 = 60.95 mm². The book divides 26.3 kN where the line above prints 26.5 kN, and prints 60 mm²:
        // 26.3 kN gives 60.49 mm², which is its 60, and 26.5 kN gives 61 mm².
        var fyd = C35.Fyd;
        Assert.Equal(434.78, fyd / 1000, 2);
        var asReq = 26.5 / fyd * 1e6;
        Assert.Equal(60.95, asReq, 2);
        Assert.Equal(60.49, 26.3 / fyd * 1e6, 2);
        Assert.InRange(asReq, 60 - 1, 60 + 1);
        // With h = 300 mm the book spreads the steel within h/2 = 150 mm of the rib's axis, the 9.2.5 figure's h1/2 (Código
        // Estructural, BOE page 98430, Figure A19.9.7; the Guía's Figure 9.2.6.a, page 139), and within h/6 = 50 mm of the
        // interface along the rib, where those figures print h2/3 = 100 mm from the supporting beam's face. The zones are a
        // detailing rule the engine has no counterpart for, so neither is asserted.
    }

    [Fact]
    public void Clause_9_2_5_the_hanging_steel_at_support_B_is_the_ribs_shear_over_fyd()
    {
        // §3.3.8, printed page 64: at B VEd = 37.9 kN a rib (§3.3.7, page 62: 40.9 kN at the interface less the load over d = 245 mm),
        // As,req = 37.9 × 1000/(500/1.15) = 87.17 mm², the book's 87 mm², "placed similarly" to A's.
        var asReq = 37.9 / C35.Fyd * 1e6;
        Assert.Equal(87.17, asReq, 2);
        Assert.InRange(asReq, 87 - 0.5, 87 + 0.5);
        // The Código Estructural's 9.2.5(1) (BOE page 98429) applies the rule to a slab not carried at the top of a beam as well as
        // to a beam on a beam, and says the steel is added to what the strip needs for other reasons.
    }

    [Fact]
    public void Clause_6_2_4_6_at_support_A_the_ribs_web_flange_shear_is_under_k_fctd_as_the_book_says_by_inspection()
    {
        // §3.3.9, printed page 64 ("Cl. 6.4.2 (6)": the book's number for what EN 1992-1-1 has as 6.2.4(6)). The book prints no
        // stress, only that the web–flange shear is within k fctd, k = 0.4, by inspection. Lapin reads 6.2.4(3) as the JRC does
        // (eq. 3.20, Ec2WorkedExamplesJrcSupportBFlangeShearTests): vEd = V b_i/(beff z hf) with b_i = (900 − 190)/2 = 355 mm,
        // z = 0.9 d, d = 257 mm and the rib's shear at d from the solid, 26.5 kN: 26.5 × 0.355/(0.9 × 0.2313 × 0.1) = 451.9 kN/m².
        // fctm = 0.30 × 35^(2/3) = 3.210 MPa, fctd = 0.7 fctm/1.5 = 1.498 MPa and k fctd = 599.2 kN/m².
        var r = Junction(26.5, 0.257, C35);
        Assert.Equal(451.9, r.VEd, 1);
        Assert.Equal(1497.98, r.Fctd, 2);
        Assert.Equal(599.19, r.Limit, 2);
        Assert.True(r.VEd <= r.Limit);
        Assert.Equal(0, r.AsfS);
    }

    [Fact]
    public void Clause_6_2_4_6_at_support_B_Lapins_reading_of_the_ribs_junction_is_over_k_fctd_though_the_book_says_by_inspection_it_is_under()
    {
        // §3.3.9, printed page 64: the book prints no stress and says by inspection that the junction is within k fctd. At B the
        // rib's shear is 37.9 kN (page 62) and d = 245 mm (page 63): 37.9 × 0.355/(0.9 × 0.9 × 0.245 × 0.1) = 678.0 kN/m², over
        // k fctd = 599.2 kN/m² by 13 %; at the interface itself, 40.9 kN, it is 731.6 kN/m² (22 % over). So the engine asks
        // transverse bars, which the book does not. The reading is the upper bound of 6.2.4(3): it takes the section's whole
        // shear as the gradient of the flange force, where Δx may run to half the distance between the sections of zero and
        // greatest moment and the shear's mean over it is lower. The book does not say which shear it took, so this is a
        // divergence of Lapin's reading from its verdict, not a number of the book's contradicted. The bars' area is left
        // unasserted: the hogging flange at B is in tension, which 6.2.4(4) limits to cot θf 1.25, while the engine takes the
        // compression flange's 2.0 (the gap the JRC support B class records).
        var r = Junction(37.9, 0.245, C35);
        Assert.Equal(678.0, r.VEd, 1);
        Assert.Equal(599.19, r.Limit, 2);
        Assert.True(r.VEd > r.Limit);
        Assert.Equal(1.1315, r.VEd / r.Limit, 4);
        Assert.True(r.AsfS > 0);
        Assert.Equal(731.6, Junction(40.9, 0.245, C35).VEd, 1);
    }

    [Fact]
    public void Clause_6_2_4_6_at_support_B_the_junction_needs_no_steel_only_if_the_flange_force_grows_with_33_5_kN_a_rib_or_less()
    {
        // The shear the flange's force grows with must be at most k fctd × beff × z hf/b_i = 599.19 × 0.9 × 0.2205 × 0.1/0.355 =
        // 33.50 kN a rib (88 % of the 37.9 kN) for the junction at B to need no transverse steel, which is the book's verdict. Under
        // that shear the engine asks none, over it the engine asks some.
        Assert.Equal(0, Junction(33.49, 0.245, C35).AsfS);
        Assert.True(Junction(33.51, 0.245, C35).AsfS > 0);
    }

    [Fact]
    public void Clause_6_2_4_6_the_Codigo_Estructural_prints_k_as_0_4_and_the_es_profile_reads_the_same_verdicts_at_A_and_B()
    {
        // Código Estructural, Anejo 19, 6.2.4(6) (BOE-A-2021-13681, page 98366): vEd ≤ k fctd needs no steel beyond flexure's,
        // "se empleará el valor k = 0,4". The Guía does not print it, so the profile's comment leaves it at the recommended value;
        // the Código does print it, the same 0.4 (Ec2SpainGuideTests owns the profile's equality with the recommended one). αct is
        // 1.0 and γc 1.5 in Spain as in the recommended profile, so fctd and k fctd are the same 1497.98 and 599.19 kN/m² as above.
        var es = ConcreteNdp.Of(ConcreteNdpAnnexes.SpainName);
        Assert.Equal(ConcreteNdpAnnexes.SpainName, es.Name);
        Assert.Equal(0.4, es.FlangeShearK, 12);
        var spain = C35 with { Ndp = es };
        var a = Junction(26.5, 0.257, spain);
        var b = Junction(37.9, 0.245, spain);
        Assert.Equal(599.19, a.Limit, 2);
        Assert.True(a.VEd <= a.Limit);
        Assert.True(b.VEd > b.Limit);
    }
}
