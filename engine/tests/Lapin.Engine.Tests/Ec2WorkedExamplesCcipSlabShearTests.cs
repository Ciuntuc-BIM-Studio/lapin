using Lapin.Analysis.Design;
using Lapin.Analysis.Solver;

namespace Lapin.Engine.Tests;

/// <summary>
/// The shear of the CCIP's simply supported one-way slab, <i>Worked Examples to Eurocode 2</i> (Goodchild et al., CCIP-041, The
/// Concrete Centre, December 2009), §3.1.7 "Shear", printed page 38 (page 48 of the PDF, which numbers ten more), with the
/// Table C6 it reads, Appendix C5.1, printed page 198, and the bars §3.1.9 b), printed page 39, anchors at the supports.
///
/// The slab is the one of §3.1.1-3.1.6 (pages 36-38): 175 mm thick, 4.8 m between its block walls, fck 30, fyk 500, n =
/// 1.25 × 5.9 + 1.5 × 3.3 = 12.3 kN/m², d = 175 − 25 − 12/2 = 144 mm, H12 at 175 (645 mm²/m). The book's shear is a line and
/// a half: "By inspection, OK. However, if considered critical", VEd = 29.5 − 0.14 × 12.3 = 27.8 kN/m, vEd = 0.19 MPa against
/// vRd,c = 0.53 MPa, so no shear reinforcement. Its shear takes αcc = 1.0 and the UK annex's CRd,c, k and vmin are the
/// recommended profile's, so the tests use <see cref="ConcreteValues"/> with the recommended profile, as the CCIP class does
/// for §3.2.8 and §3.4.10.
/// </summary>
public class Ec2WorkedExamplesCcipSlabShearTests
{
    // C30/37, the recommended NDP profile: γc 1.5, so CRd,c = 0.18/1.5 = 0.12, k at most 2, vmin = 0.035 k^1.5 √fck.
    static readonly ConcreteValues C30 = new(30e6);
    // The same concrete under the UK annex's αcc = 0.85, which the book's flexure (and so the bars it reads as ρl) is drawn with.
    static readonly ConcreteValues C30Uk = C30 with { AlphaCc = 0.85 };

    // The slab's effective depth d = 175 − 25 − 12/2 (m) and the bars of H12 at 175 the book chooses (m²/m).
    const double D = 0.144;
    const double AsProvided = 645e-6;

    const string GapReduction = "Lapin's member shear check reads the largest shear along the member, which is the one at the face of the support, and does not take the shear at d from it that 6.2.1(8) allows for a member loaded on top and supported below: its VEd is the book's 'V = 29.5 kN/m as before', not the book's 27.8.";

    static Check Get(List<Check> cs, string key) => cs.Single(c => c.Key == key);
    static double V(Check c, string name) => c.Values.Single(v => v.Name == name).Value;

    /// <summary>The 1 m strip of the book's slab as the member check reads it: n = 12.3 kN/m² on 4.8 m, simply supported.</summary>
    static (List<Check> Checks, Required Need) CheckTheSlab()
    {
        var c = C30Uk with { Cover = 0.025, Bar = 0.012, Stirrup = 0 };
        const double n = 12.3;
        var member = new ConcreteMember(1.0, 0.175, 4.8, false, c, 4.8, 4.8);
        var set = new ForceSet("uls/test", "test", Enumerable.Range(0, 21).Select(i => 4.8 * i / 20)
            .Select(x => new Section(x, 0, n * (2.4 - x), 0, 0, 0, n * x * (4.8 - x) / 2)).ToList(), 4.8);
        return ConcreteMembers.Check(member, [set]);
    }

    [Fact]
    public void Clause_6_2_2_the_CCIP_slab_with_half_its_bars_at_the_support_has_the_minimum_shear_resistance_vmin()
    {
        // §3.1.7, printed page 38, and §3.1.9 b), page 39: "50% of As to be anchored from face of support" (9.3.1.2(1)), so the
        // tension steel the shear section has is half the 645 mm²/m, as the book's §3.2.8 (page 43) takes half of its bars too:
        // ρl = 322.5/(1000 × 144) = 0.224 %, the Table C6 row of "≤ 0.25 %". k = 1 + √(200/144) = 2.18, so 2.0, and
        // CRd,c k (100 ρl fck)^(1/3) = 0.12 × 2 × 6.72^(1/3) = 0.453 MPa, under vmin = 0.035 × 2^1.5 × √30 = 0.542 MPa, which
        // governs: VRd,c = 0.542 × 1000 × 144 = 78.1 kN/m. The book prints vRd,c = 0.53 MPa for this slab, which 6.2.2(1) cannot
        // give: its resistance is never under vmin, 0.542 MPa for k = 2 and fck 30. The first row of its Table C6 (page 198) is
        // 0.54, as is the 0.54 its §3.2.8 reads from the same row, so the 0.53 is a slip for 0.54. Either way the conclusion
        // stands: vEd = 27.8 × 10³/(1000 × 144) = 0.19 MPa is about a third of vRd,c, and the slab needs no shear reinforcement.
        var (vrdc, k, vmin) = ConcreteDesign.VRdc(1.0, D, 0.5 * AsProvided, C30);
        Assert.Equal(2.0, k, 9);
        Assert.Equal(0.542218, vmin, 6);
        // vmin governs: the resistance is exactly vmin × bw × d.
        Assert.Equal(vmin * 1.0 * D * 1000, vrdc, 9);
        Assert.Equal(78.08, vrdc, 2);
        var vRdcMpa = vrdc / (1.0 * D * 1000);
        Assert.Equal(0.54, vRdcMpa, 2);
        var vEdMpa = 27.8 / (1.0 * D * 1000);
        Assert.Equal(0.19, vEdMpa, 2);
        Assert.True(vEdMpa < vRdcMpa);
        Assert.True(27.8 < vrdc);
    }

    [Fact]
    public void Clause_6_2_2_the_CCIP_slab_with_all_its_bars_at_the_support_is_between_the_Table_C6_rows_of_025_and_050_percent()
    {
        // §3.1.7, printed page 38: the same slab, but with the whole 645 mm²/m reaching the section: ρl = 645/(1000 × 144) =
        // 0.448 %, over the 0.25 % where vmin stops governing: 0.12 × 2 × (100 × 0.00448 × 30)^(1/3) = 0.571 MPa, so VRd,c =
        // 82.2 kN/m. Table C6 (page 198), d ≤ 200 mm, has 0.54 for "≤ 0.25 %" and 0.59 for 0.50 %, and this ρl is between
        // them. The book's printed 0.53 is under both readings (it cannot be this one: it is under vmin).
        var (vrdc, k, _) = ConcreteDesign.VRdc(1.0, D, AsProvided, C30);
        Assert.Equal(2.0, k, 9);
        Assert.Equal(82.16, vrdc, 2);
        var vRdcMpa = vrdc / (1.0 * D * 1000);
        Assert.Equal(0.5706, vRdcMpa, 4);
        Assert.InRange(vRdcMpa, 0.54, 0.59);
        Assert.True(27.8 < vrdc);
    }

    [Theory]
    // Table C6, "Shear resistance without shear reinforcement, vRd,c (MPa)", page 198, the column d ≤ 200 mm: the one the slab's
    // d = 144 mm falls under. The first row is "≤ 0.25 %" (vmin governs, 0.54), the last "≥ 2.00 %" (6.2.2(1)'s ρl ≤ 0.02).
    [InlineData(0.0010, 0.54)]
    [InlineData(0.0025, 0.54)]
    [InlineData(0.0050, 0.59)]
    [InlineData(0.0075, 0.68)]
    [InlineData(0.0100, 0.75)]
    [InlineData(0.0125, 0.80)]
    [InlineData(0.0150, 0.85)]
    [InlineData(0.0175, 0.90)]
    [InlineData(0.0200, 0.94)]
    [InlineData(0.0300, 0.94)]
    public void Table_C6_column_for_d_up_to_200_mm_is_Lapins_vRd_c_for_fck_30(double rhoL, double tableMpa)
    {
        // Table C6's note 2: fck = 30 MPa and vertical links, note 1: derived from Eurocode 2 and the UK annex, so CRd,c = 0.12
        // and k = 2 for every d up to 200 mm. The table prints two decimals, so the engine's value is compared at two.
        // At d = 200 mm the heading of the column; at the slab's 144 mm the same, since k stops at 2.
        foreach (var d in new[] { 0.2, D })
        {
            var (vrdc, k, _) = ConcreteDesign.VRdc(1.0, d, rhoL * 1.0 * d, C30);
            Assert.Equal(2.0, k, 9);
            Assert.Equal(tableMpa, vrdc / (1.0 * d * 1000), 2);
        }
    }

    [Fact]
    public void Clause_6_2_2_the_CCIP_slab_strip_passes_the_member_shear_check_on_the_bars_its_bending_needs()
    {
        // §3.1.7, printed page 38, through the member check on the 1 m strip of the §3.1.3 load: n = 12.3 kN/m² over 4.8 m gives
        // V = 12.3 × 4.8/2 = 29.52 kN/m, the book's 29.5. Lapin's tension steel for the shear is what the bending needs,
        // As = 597.5 mm²/m of §3.1.5's 594 (the stress block's own z/d, not Table C5's 0.95), not the 645 chosen, so ρl = 0.415 %
        // and VRd,c = 0.12 × 2 × (100 × 0.00415 × 30)^(1/3) × 144 = 80.1 kN/m, over the shear.
        var (checks, need) = CheckTheSlab();
        var shear = Get(checks, "concrete.shear");
        Assert.Equal(597.5, need.Bottom * 1e6, 1);
        Assert.Equal(2.0, V(shear, "k"), 9);
        Assert.Equal(80.10, V(shear, "VRd,c"), 2);
        // Lapin takes the largest shear along the member, at the face of the support; the clause's 6.2.1(8) section at d from it
        // is the gap the skipped test below records.
        Assert.Equal(29.52, V(shear, "VEd"), 6);
        Assert.True(V(shear, "VEd") < V(shear, "VRd,c"));
        Assert.Contains("VEd ≤ VRd,c", shear.Note);
        // The strut is nowhere near: VRd,max at cot θ = 1 is over 600 kN/m, so the utilisation is a few per cent.
        Assert.True(shear.Utilisation < 0.1);
    }

    [Fact(Skip = GapReduction)]
    public void Clause_6_2_1_8_the_CCIP_slab_design_shear_is_taken_at_d_from_the_face_of_its_support()
    {
        // §3.1.7, printed page 38: "VEd = 29.5 − 0.14 × 12.3 = 27.8 kN/m" under Cl. 6.2.1(8). With the clause's d = 144 mm the
        // reduction is 0.144 × 12.3 = 1.77 kN/m, so VEd = 29.52 − 1.77 = 27.75 kN/m, which the book rounds to 27.8 (it takes d as
        // 0.14 m). The range holds both. The stress is then vEd = 27.8/(1000 × 144) = 0.19 MPa.
        var (checks, _) = CheckTheSlab();
        var shear = Get(checks, "concrete.shear");
        Assert.InRange(V(shear, "VEd"), 27.7, 27.8);
        Assert.Equal(0.19, V(shear, "VEd") / (1.0 * D * 1000), 2);
    }
}
