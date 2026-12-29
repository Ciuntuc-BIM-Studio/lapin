using Lapin.Analysis.Design;
using Lapin.Analysis.Solver;

namespace Lapin.Engine.Tests;

/// <summary>
/// The fire rows under a concrete profile other than Spain's (review of PR #354): the CTE DB SI tables Lapin holds are Spain's and
/// are read under the <c>es</c> profile only (<see cref="ConcreteNdp.FireTablesCte"/>). Under the recommended values a column reads
/// EN 1992-1-2's Methods A and B alone (Tables 5.2a and 5.2b, without CTE's Table 4.2.1.a or EHE's 250 mm least side), a wall
/// Table 5.4 at μfi = 0.7, and a beam, a solid slab and a ribbed floor, whose EN tables Lapin does not hold yet, are not verified.
/// </summary>
public class FireResistanceProfileTests
{
    // 25 MPa, cover 30 mm, links 8 mm, bars 16 mm: a bar's axis 46 mm from a member's face, 38 mm from a slab's or a wall's.
    static readonly ConcreteValues En = new(25e6);
    static double Value(Check c, string name) => c.Values.Single(v => v.Name == name).Value;
    static double BarsOf(int n) => n * Math.PI * 0.016 * 0.016 / 4;
    static ForceSet Load(double n) => new("uls/1", "ULS 1", [new Section(0, -n, 0, 0, 0, 0, 0), new Section(3, -n, 0, 0, 0, 0, 0)], 3);

    [Fact]
    public void The_recommended_profile_reads_no_CTE_table_and_Spains_does()
    {
        Assert.False(ConcreteNdp.RecommendedProfile.FireTablesCte);
        Assert.True(ConcreteNdp.Profiles[ConcreteNdpAnnexes.SpainName].FireTablesCte);
        Assert.Equal(0.7, ConcreteNdp.RecommendedProfile.FireLoadFactor);
        Assert.Equal(0.15, ConcreteNdp.RecommendedProfile.FireEccentricityMax);
    }

    [Fact]
    public void A_beam_a_solid_slab_and_a_ribbed_floor_are_not_verified_without_EN_1992_1_2s_tables()
    {
        var beam = FireResistance.Member(new ConcreteMember(0.3, 0.5, 6.0, false, En, 6.0, 6.0), 60, BarsOf(2));
        Assert.False(beam.Done);
        Assert.Equal("EN 1992-1-2 Tables 5.5 and 5.6", beam.Clause);
        Assert.Contains("es concrete profile only", beam.Note);
        var slab = FireResistance.SolidSlab(En, 90, 0.2);
        Assert.False(slab.Done);
        Assert.Equal("EN 1992-1-2 Tables 5.8 and 5.9", slab.Clause);
        Assert.False(FireResistance.RibbedFloor(En, 90, 0.12, 0.08, twoWays: true).Done);
        Assert.Null(FireResistance.NegativeBars(90, 6.0, 10e-4, En));
        Assert.NotNull(FireResistance.NegativeBars(90, 6.0, 10e-4, En with { Ndp = ConcreteNdp.Profiles[ConcreteNdpAnnexes.SpainName] }));
    }

    [Fact]
    public void A_wall_reads_Table_5_4_on_both_faces_at_the_highest_load_level()
    {
        // REI 90, both faces, μfi 0.7: 170 mm and a = 25 mm. A 200 mm wall with a = 30 + 8 = 38 mm: max(170/200, 25/38) = 0.85.
        var wall = FireResistance.Wall(En, 90, 0.2);
        Assert.True(wall.Done);
        Assert.Equal("EN 1992-1-2 5.4.2, Table 5.4", wall.Clause);
        Assert.Equal(0.85, wall.Utilisation, 9);
        Assert.Equal(38, Value(wall, "a"), 9);
        Assert.Equal(170, Value(wall, "t min"), 9);
    }

    [Fact]
    public void A_column_reads_Methods_A_and_B_alone_and_no_250_mm_least_side()
    {
        // The column of DesignRunFireResistanceTests' Method B case: 400 × 400, 8 bars of 16, N 400 kN, R 180, Method B 42.56 mm of 46.
        var row = FireResistance.Member(new ConcreteMember(0.4, 0.4, 3.0, true, En, 3.0, 3.0), 180, BarsOf(8), [Load(400)]);
        Assert.True(row.Done);
        Assert.Equal(42.563 / 46, row.Utilisation, 4);
        Assert.Equal("EN 1992-1-2 5.3, Table 5.2b", row.Clause);
        Assert.DoesNotContain(row.Values, v => v.Name == "a_m min");
        // A 200 mm column: under es it fails on the 250 mm side of a column cast in place; here it is read by the methods only.
        var narrow = FireResistance.Member(new ConcreteMember(0.2, 0.2, 3.0, true, En, 3.0, 3.0), 30, BarsOf(4), [Load(100)]);
        Assert.DoesNotContain("250 mm", narrow.Note);
        // Without forces neither method can be read: not verified rather than passed.
        var unread = FireResistance.Member(new ConcreteMember(0.3, 0.3, 3.0, true, En, 3.0, 3.0), 90, 0);
        Assert.False(unread.Done);
        Assert.Equal(0, unread.Utilisation);
    }
}
