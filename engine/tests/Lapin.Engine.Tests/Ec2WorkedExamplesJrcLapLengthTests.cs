using Lapin.Analysis.Design;

namespace Lapin.Engine.Tests;

/// <summary>
/// The lap lengths of the JRC's "Eurocode 2: design of concrete buildings. Worked examples" (EUR 26566), §4.1.2 "Lap length",
/// printed pages 105-106: Tables 4.1.6 (beams and slabs, C25/30, cnom 30 mm, tension), 4.1.7 (the same in compression), 4.1.8
/// and 4.1.9 (columns, C30/37, cnom 30 mm, tension and compression), each for bars of 8 to 25 mm, good or poor bond, and a share
/// ρ1 of lapped bars under 25 %, 33 %, 50 % and over 50 %. They are EN 1992-1-1's own values at its recommended parameters
/// (γc 1.5, γs 1.15, B500, 8.4.2 and 8.7.3), and the page's closing note on 8.7.4's transverse reinforcement.
/// What the engine has is <see cref="BarAnchorage"/> (8.4.2-8.4.4 and 8.7.3-8.7.4, on the project's <see cref="ConcreteValues"/>): its
/// lb,rqd and α2 are the printed first column, ρ1 under 25 % in good bond, of the four tables, which <see cref="FootingDesign.Anchorage"/>
/// also reads, and the rest of the block follows from α6 of 8.7.3, η1 for poor bond (8.4.2) and the 8.7.4 rule.
/// </summary>
public class Ec2WorkedExamplesJrcLapLengthTests
{
    /// <summary>
    /// The printed lap lengths l0 (mm) by bar diameter ϕ (mm), eight to a row: good bond at ρ1 &lt; 25, = 33, = 50 and &gt; 50 %,
    /// then poor bond at the same four.
    /// </summary>
    static readonly Dictionary<string, (double Fck, bool Tension, (int Phi, int[] L0)[] Rows)> Tables = new()
    {
        ["4.1.6"] = (25, true,
        [
            (8, [226, 260, 316, 339, 323, 371, 452, 484]),
            (10, [283, 325, 396, 424, 404, 464, 565, 605]),
            (12, [375, 432, 525, 563, 536, 617, 751, 804]),
            (14, [468, 538, 655, 702, 669, 769, 936, 1003]),
            (16, [561, 645, 785, 841, 801, 922, 1122, 1202]),
            (20, [747, 859, 1045, 1120, 1067, 1227, 1493, 1600]),
            (25, [979, 1126, 1370, 1468, 1398, 1608, 1957, 2097]),
        ]),
        ["4.1.7"] = (25, false,
        [
            (8, [323, 371, 452, 484, 461, 530, 646, 692]),
            (10, [404, 464, 565, 605, 577, 663, 807, 865]),
            (12, [484, 557, 678, 726, 692, 796, 969, 1038]),
            (14, [565, 650, 791, 848, 807, 928, 1130, 1211]),
            (16, [646, 743, 904, 969, 922, 1061, 1291, 1384]),
            (20, [807, 928, 1130, 1211, 1153, 1326, 1614, 1730]),
            (25, [1009, 1160, 1413, 1513, 1441, 1658, 2018, 2162]),
        ]),
        ["4.1.8"] = (30, true,
        [
            (8, [200, 230, 280, 300, 286, 329, 400, 429]),
            (10, [250, 288, 350, 375, 357, 411, 500, 536]),
            (12, [332, 382, 465, 499, 475, 546, 665, 712]),
            (14, [415, 477, 580, 622, 592, 681, 829, 888]),
            (16, [497, 571, 695, 745, 710, 816, 994, 1065]),
            (20, [661, 760, 926, 992, 945, 1086, 1322, 1417]),
            (25, [867, 997, 1213, 1300, 1238, 1424, 1733, 1857]),
        ]),
        ["4.1.9"] = (30, false,
        [
            (8, [286, 329, 400, 429, 408, 470, 572, 613]),
            (10, [357, 411, 500, 536, 511, 587, 715, 766]),
            (12, [429, 493, 600, 643, 613, 705, 858, 919]),
            (14, [500, 575, 701, 751, 715, 822, 1001, 1072]),
            (16, [572, 658, 801, 858, 817, 939, 1144, 1225]),
            (20, [715, 822, 1001, 1072, 1021, 1174, 1430, 1532]),
            (25, [893, 1028, 1251, 1340, 1276, 1468, 1787, 1915]),
        ]),
    };

    /// <summary>ρ1 of the eight columns, in %: 25 stands for "&lt; 25" and 100 for "&gt; 50", whose α6 is 1.5.</summary>
    static readonly double[] Rho1 = [25, 33, 50, 100, 25, 33, 50, 100];

    /// <summary>The first column of each table, ρ1 under 25 % in good bond, which the engine's anchorage length reaches.</summary>
    public static TheoryData<string, double, int, int> UnderTwentyFivePercentInGoodBond(bool tension)
    {
        var data = new TheoryData<string, double, int, int>();
        foreach (var (table, (fck, isTension, rows)) in Tables)
            if (isTension == tension)
                foreach (var (phi, l0) in rows)
                    data.Add(table, fck, phi, l0[0]);
        return data;
    }

    public static TheoryData<string, double, int, int> TensionUnder25InGoodBond() => UnderTwentyFivePercentInGoodBond(tension: true);
    public static TheoryData<string, double, int, int> CompressionUnder25InGoodBond() => UnderTwentyFivePercentInGoodBond(tension: false);

    public static TheoryData<string> AllTables() => new() { "4.1.6", "4.1.7", "4.1.8", "4.1.9" };

    /// <summary>l0 (mm) by 8.7.3 for a straight bar of ϕ mm at fyd, in a member of concrete C(fck), under cover cnom, the book's σsd.</summary>
    static double LapLength(double fck, int phi, bool tension, bool goodBond, double rho1, double coverMm)
    {
        var c = new ConcreteValues(fck * 1e6);
        var bond = goodBond ? BondCondition.Good : BondCondition.Poor;
        return BarAnchorage.Lap(phi / 1000.0, coverMm / 1000, c.Fyd, c, rho1, bond, compression: !tension).L0 * 1000;
    }

    /// <summary>
    /// l0,min of eq. 8.11 at α6 = 1, max(0.3 lb,rqd, 15 ϕ, 200 mm): the lap the first column prints must not be the one this
    /// floor would replace, or the book's value would not be lb,rqd and α2 alone.
    /// </summary>
    static double LapMinimum(double lbRqdMm, int phi) => Math.Max(Math.Max(0.3 * lbRqdMm, 15.0 * phi), 200);

    [Theory]
    [MemberData(nameof(CompressionUnder25InGoodBond))]
    public void Clause_8_7_3_the_JRC_compression_lap_under_25_percent_in_good_bond_is_the_basic_anchorage_length(string table, double fck, int phi, int printed)
    {
        // §4.1.2, printed page 106 (Tables 4.1.7 and 4.1.9, first column). In compression the book takes α1, α2, α3 and α5 as 1,
        // a share ρ1 under 25 % gives α6 = 1 (8.7.3(1), Table 8.3) and good bond gives η1 = 1 (8.4.2(2)), so eq. 8.10's
        // l0 = α1 α2 α3 α5 α6 lb,rqd is lb,rqd = (ϕ/4)(σsd/fbd) of eq. 8.3, with σsd = fyd = 500/1.15 = 434.8 MPa and
        // fbd = 2.25 η1 η2 fctd (eq. 8.2), η2 = 1 up to ϕ32. For C25/30, fctd = 0.7 · 0.30 · 25^(2/3)/1.5 = 1.197 MPa and
        // fbd = 2.693 MPa, so ϕ8 laps 322.9 mm, which the book prints as 323; for C30/37, fctd = 1.352 MPa, fbd = 3.041 MPa and ϕ8
        // laps 285.9 mm, printed 286. The book rounds to the millimetre.
        var c = new ConcreteValues(fck * 1e6);
        var lbRqd = FootingDesign.Anchorage(phi / 1000.0, 0.030, c.Fyd, c).LbRqd * 1000;
        Assert.Equal(printed, lbRqd, 0);
        Assert.True(lbRqd >= LapMinimum(lbRqd, phi), $"Table {table} ϕ{phi}: l0,min of 8.7.2(1) would govern, so the printed value would not be lb,rqd");
    }

    [Theory]
    [MemberData(nameof(TensionUnder25InGoodBond))]
    public void Clause_8_7_3_the_JRC_tension_lap_under_25_percent_in_good_bond_is_alpha2_times_the_basic_anchorage_length(string table, double fck, int phi, int printed)
    {
        // §4.1.2, printed pages 105 and 106 (Tables 4.1.6 and 4.1.8, first column). As in compression, α6 = 1 and η1 = 1, and in tension
        // the book takes α2 = 1 − 0.15 (cd − ϕ)/ϕ (Table 8.2, a straight bar) within 0.7 and 1.0, with cd the nominal cover of
        // 30 mm and α1 = α3 = α5 = 1: l0 = α2 lb,rqd. At cd = 30 mm α2 is 0.700 for ϕ8 and ϕ10, 0.775 for ϕ12, 0.869 for ϕ16 and
        // 0.970 for ϕ25. For C25/30 ϕ8 laps 0.700 · 322.9 = 226.0 mm, which the book prints as 226; for C30/37 ϕ8 laps
        // 0.700 · 285.9 = 200.1 mm, printed 200, just over l0,min's 200 mm floor.
        var c = new ConcreteValues(fck * 1e6);
        var (_, lbRqd, alpha2, _) = FootingDesign.Anchorage(phi / 1000.0, 0.030, c.Fyd, c);
        var l0 = alpha2 * lbRqd * 1000;
        Assert.Equal(printed, l0, 0);
        Assert.True(l0 >= LapMinimum(lbRqd * 1000, phi), $"Table {table} ϕ{phi}: l0,min of 8.7.2(1) would govern, so the printed value would not be α2 lb,rqd");
    }

    [Theory]
    [MemberData(nameof(AllTables))]
    public void Clause_8_7_3_the_JRC_lap_lengths_of_beams_slabs_and_columns_by_bond_and_share_of_lapped_bars(string table)
    {
        // §4.1.2, printed pages 105-106, Tables 4.1.6-4.1.9: l0 = α1 α2 α3 α5 α6 lb,rqd ≥ l0,min = max(0.3 α6 lb,rqd, 15 ϕ, 200 mm)
        // (eqs. 8.10 and 8.11). α6 = 1, 1.15, 1.4 and 1.5 for ρ1 under 25 %, 33 %, 50 % and over 50 % (8.7.3(1), Table 8.3);
        // poor bond divides lb,rqd by η1 = 0.7 (8.4.2(2)); in tension α2 = 1 − 0.15 (cd − ϕ)/ϕ, kept within 0.7 and 1.0 (Table 8.2),
        // which at cd = 30 mm is 0.700 for ϕ8 and ϕ10, 0.775 for ϕ12 and 0.970 for ϕ25, and α1 = α3 = α5 = 1; compression has no α2.
        // Worked out this way, every one of the 224 printed values comes out to the millimetre; the first column of each table
        // (28 of them) is already read from the engine by the two tests above, so this one waits for the other 196.
        var (fck, tension, rows) = Tables[table];
        foreach (var (phi, printed) in rows)
            for (var i = 0; i < printed.Length; i++)
                Assert.Equal(printed[i], LapLength(fck, phi, tension, goodBond: i < 4, Rho1[i], coverMm: 30), 0);
    }

    [Fact]
    public void Clause_8_7_4_the_JRC_transverse_reinforcement_is_required_from_20_mm_bars_with_25_percent_or_more_lapped()
    {
        // §4.1.2, printed page 106, the closing note on 8.7.4: transverse reinforcement at the lap is required when the lapped
        // bars are 20 mm or more and ρ1 is 25 % or more; below either limit, the links the member already has for other reasons
        // are taken as enough for the transverse tension without a separate check (8.7.4.1(2)).
        // A lap of ϕ20 at ρ1 = 25 % asks for it, and its total is the area of one bar, π × 10² = 314.2 mm²; a lap of ϕ16, or ϕ20 at 20 %, does not.
        var asked = BarAnchorage.TransverseAtLap(0.020, 25, aInPhi: 15, lap: 0.8, tension: true);
        Assert.True(asked.Required);
        Assert.Equal(314.159, asked.TotalArea * 1e6, 3);
        Assert.False(BarAnchorage.TransverseAtLap(0.016, 25, aInPhi: 15, lap: 0.8, tension: true).Required);
        Assert.False(BarAnchorage.TransverseAtLap(0.020, 20, aInPhi: 15, lap: 0.8, tension: true).Required);
    }
}
