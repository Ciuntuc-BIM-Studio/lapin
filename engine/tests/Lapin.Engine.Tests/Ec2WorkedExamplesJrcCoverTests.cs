using Lapin.Analysis.Design;

namespace Lapin.Engine.Tests;

/// <summary>
/// The nominal cover of EN 1992-1-1 4.4.1 against the JRC's <i>Eurocode 2: Design of concrete buildings, worked examples</i>
/// (Biasioli and Mancini, EUR 26566, 2014), §1.4.1.2 (printed pages 13-16): the recommended structural classification of Table 4.3N
/// (the book's Table 1.4.1), the minimum covers of Table 4.4N (its Table 1.4.2), and its spreadsheet's worked chain (Figure 1.4.4).
/// The book's slab, beam and column covers use an Italian 20 mm floor of their own, which is not EN 1992-1-1's and is not tested.
/// </summary>
public class Ec2WorkedExamplesJrcCoverTests
{
    // Table 1.4.2, printed page 15 (EC2 Table 4.4N): cmin,dur in mm for S1 to S6 down, and for X0, XC1, XC2 and XC3, XC4, XD1 and XS1,
    // XD2 and XS2, XD3 and XS3 across.
    static readonly string[] Columns = ["X0", "XC1", "XC2", "XC4", "XD1", "XD2", "XD3"];
    static readonly int[][] Table442N =
    [
        [10, 10, 10, 15, 20, 25, 30],
        [10, 10, 15, 20, 25, 30, 35],
        [10, 10, 20, 25, 30, 35, 40],
        [10, 15, 25, 30, 35, 40, 45],
        [15, 20, 30, 35, 40, 45, 50],
        [20, 25, 35, 40, 45, 50, 55],
    ];

    [Fact]
    public void Table_1_4_2_page_15_cmin_dur_of_every_structural_class_in_every_exposure_class()
    {
        for (var s = 1; s <= 6; s++)
            for (var c = 0; c < Columns.Length; c++)
                Assert.Equal(Table442N[s - 1][c] / 1000.0, CoverDesign.Durability(s, Columns[c])!.Value, 9);
        // The table's merged columns: XC3 reads as XC2, XS1 as XD1, XS2 as XD2 and XS3 as XD3.
        Assert.Equal(0.025, CoverDesign.Durability(4, "XC3")!.Value, 9);
        Assert.Equal(0.035, CoverDesign.Durability(4, "XS1")!.Value, 9);
        Assert.Equal(0.040, CoverDesign.Durability(4, "xs2")!.Value, 9);
        Assert.Equal(0.045, CoverDesign.Durability(4, " XS3 ")!.Value, 9);
        // The table has no column for chemical attack: no value is invented.
        Assert.Null(CoverDesign.Durability(4, "XA1"));
        Assert.Null(CoverDesign.StructuralClass("XA2", 30, 50, false, false));
    }

    [Fact]
    public void Table_1_4_1_page_14_the_structural_class_is_S4_and_moves_with_life_strength_slab_geometry_and_quality_control()
    {
        // Printed page 15 works three members for 50 years, no special quality control: slabs of C25/30 in XC1 take S4 − 1 = S3 for
        // the slab geometry; beams of C25/30 in XC1 stay S4; columns of C30/37 in XC2 stay S4, C30/37 being under the C35/45 that
        // lowers XC2 and XC3.
        Assert.Equal(3, CoverDesign.StructuralClass("XC1", 25, 50, slabGeometry: true, specialQuality: false));
        Assert.Equal(4, CoverDesign.StructuralClass("XC1", 25, 50, slabGeometry: false, specialQuality: false));
        Assert.Equal(4, CoverDesign.StructuralClass("XC2", 30, 50, slabGeometry: false, specialQuality: false));
        // The page's resulting cmin,dur: slabs 10 mm (XC1, S3), beams 15 mm (XC1, S4), columns 25 mm (XC2, S4).
        Assert.Equal(0.010, CoverDesign.Durability(3, "XC1")!.Value, 9);
        Assert.Equal(0.015, CoverDesign.Durability(4, "XC1")!.Value, 9);
        Assert.Equal(0.025, CoverDesign.Durability(4, "XC2")!.Value, 9);

        // Table 1.4.1's strength column: the class is lowered by one at C30/37 for X0 and XC1, C35/45 for XC2 and XC3, C40/50 for XC4,
        // XD1 and XD2 with XS1, and C45/55 for XD3 with XS2 and XS3, and not a class below.
        (string Exposure, double Fck)[] lowers = [("X0", 30), ("XC1", 30), ("XC2", 35), ("XC3", 35), ("XC4", 40), ("XD1", 40), ("XD2", 40), ("XS1", 40), ("XD3", 45), ("XS2", 45), ("XS3", 45)];
        foreach (var (exposure, fck) in lowers)
        {
            Assert.Equal(3, CoverDesign.StructuralClass(exposure, fck, 50, false, false));
            Assert.Equal(4, CoverDesign.StructuralClass(exposure, fck - 5, 50, false, false));
        }
        // XS1 is grouped with XD2 in this table (not with XD1, which it shares Table 4.4N's column with): C40/50 lowers both, C35/45 neither.
        Assert.Equal(4, CoverDesign.StructuralClass("XS1", 35, 50, false, false));

        // 100 years: two classes more (S6), and from there each reduction one less: strength, slab geometry and quality control
        // together bring S6 to S3; at 50 years they bring S4 to S1, the least the table has.
        Assert.Equal(6, CoverDesign.StructuralClass("XC3", 30, 100, false, false));
        Assert.Equal(3, CoverDesign.StructuralClass("XC3", 40, 100, slabGeometry: true, specialQuality: true));
        Assert.Equal(1, CoverDesign.StructuralClass("XC1", 50, 50, slabGeometry: true, specialQuality: true));
        Assert.Equal(6, CoverDesign.StructuralClass("XD3", 25, 120, false, false));
    }

    [Fact]
    public void Figure_1_4_4_page_16_the_spreadsheet_gives_cnom_35_for_a_C30_37_column_bar_of_16_mm_in_XC3()
    {
        // XC3, C30/37, 50 years, not a slab, no special quality control, a 16 mm bar, Δcdev 10 mm (the recommended value):
        // structural class S4, cmin,dur 25 mm, cmin,b 16 mm, cmin 25 mm, cnom 35 mm.
        var s = CoverDesign.StructuralClass("XC3", 30, 50, slabGeometry: false, specialQuality: false)!.Value;
        Assert.Equal(4, s);
        var dur = CoverDesign.Durability(s, "XC3")!.Value;
        Assert.Equal(0.025, dur, 9);
        var r = CoverDesign.Nominal(bar: 0.016, link: 0, durability: dur, deviation: CoverDesign.Deviation("normal", ConcreteNdp.RecommendedProfile), aggregate: 0, ConcreteNdp.RecommendedProfile);
        Assert.Equal(0.016, r.MinBond, 9);
        Assert.Equal(0.025, r.Min, 9);
        Assert.Equal(0.035, r.Nominal, 9);
        Assert.Equal(0.035, r.Specified, 9);
    }
}
