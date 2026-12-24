using System.Text.Json.Nodes;
using Lapin.Analysis.Design;
using Lapin.Platform;

namespace Lapin.Engine.Tests;

/// <summary>
/// The design run's fire-resistance row of a rectangular concrete beam or column (GitHub #120): the tabulated method of the Spanish
/// guide's §4.2, Tables 4.2.1.a (columns on three or four faces) and 4.2.2.a (beams on three faces), asked for by the project's or
/// the bar's own R in minutes. The tables are read in <see cref="Ec2SpainGuideFireResistanceTests"/>; here the member's size, its
/// bars' axis distance and the row that comes of them. The model's bars are not laid out, so a_m is cover 30 + link 8 + half a 16 mm
/// bar = 46 mm less 10 mm for a corner bar and 5 mm for any other (guide page 46), by a bar count taken from the steel.
/// </summary>
public class DesignRunFireResistanceTests
{
    // 25 MPa with the defaults the design run takes: cover 30 mm, links 8 mm, bars 16 mm, so a bar's axis lies 46 mm from the face.
    static ConcreteMember Column(double b = 0.3, double h = 0.3) => new(b, h, 3.0, true, new ConcreteValues(25e6), 3.0, 3.0);
    static ConcreteMember Beam(double b = 0.3, double h = 0.5) => new(b, h, 6.0, false, new ConcreteValues(25e6), 6.0, 6.0);
    static double BarsOf(int n) => n * Math.PI * 0.016 * 0.016 / 4;
    static double Value(Check c, string name) => c.Values.Single(v => v.Name == name).Value;

    [Fact]
    public void Table_4_2_1_a_a_300_mm_column_with_four_corner_bars_at_36_mm_holds_R_90_but_not_R_120()
    {
        // a_m = 46 − 10 = 36 mm. R 90 asks 250/30: the side is 300 ≥ 250, a_m 36 ≥ 30, the worse ratio is 30/36 = 0.8333.
        var r90 = FireResistance.Member(Column(), 90, 0);
        Assert.Equal("concrete.fire", r90.Key);
        Assert.Equal(30.0 / 36, r90.Utilisation, 9);
        Assert.Equal(new double[] { 90, 300, 36, 250, 30 }, new[] { "R", "b", "a_m", "b min", "a_m min" }.Select(n => Value(r90, n)));
        Assert.True(r90.Done);

        // R 120 asks 250/40: 40/36 = 1.1111 over; R 180 asks 350/45: the side 350/300 = 1.1667 and 45/36 = 1.25, the larger.
        Assert.Equal(40.0 / 36, FireResistance.Member(Column(), 120, 0).Utilisation, 9);
        Assert.Equal(45.0 / 36, FireResistance.Member(Column(), 180, 0).Utilisation, 9);
        // R 240 asks 400/50: the side 400/300 = 1.3333 against 50/36 = 1.3889.
        Assert.Equal(50.0 / 36, FireResistance.Member(Column(), 240, 0).Utilisation, 9);
    }

    [Fact]
    public void Table_4_2_1_a_the_lesser_side_of_a_column_is_the_one_read()
    {
        // 500 × 200 is a 200 mm column: R 60 asks 200/20, so the side just holds (200/200 = 1) with a_m 36 well over 20.
        Assert.Equal(1.0, FireResistance.Member(Column(0.5, 0.2), 60, 0).Utilisation, 9);
        Assert.Equal(1.0, FireResistance.Member(Column(0.2, 0.5), 60, 0).Utilisation, 9);
        // R 90 asks 250/30: 250/200 = 1.25.
        Assert.Equal(1.25, FireResistance.Member(Column(0.5, 0.2), 90, 0).Utilisation, 9);
    }

    [Fact]
    public void Page_46_a_column_with_eight_bars_has_four_corner_and_four_other_bars_so_a_m_is_38_5_mm()
    {
        // (4 × 10 + 4 × 5) / 8 = 7.5 mm off 46 mm: 38.5 mm. R 120 asks 250/40 → 40/38.5.
        var c = FireResistance.Member(Column(), 120, BarsOf(8));
        Assert.Equal(38.5, Value(c, "a_m"), 9);
        Assert.Equal(40 / 38.5, c.Utilisation, 9);
        // A steel area short of four bars is still four corner bars (EN 1992-1-1 9.5.2(4)): 36 mm.
        Assert.Equal(36.0, Value(FireResistance.Member(Column(), 120, BarsOf(1)), "a_m"), 9);
    }

    [Fact]
    public void Clause_4_2_1_over_R_90_a_column_with_more_than_2_percent_of_steel_has_its_bars_on_every_face()
    {
        // 3 % of 0.09 m² = 0.0027 m²; at R 90 the rule is not yet asked (it is above R 90), at R 120 it is, and at 1 % it never is.
        const string every = "every face";
        Assert.DoesNotContain(every, FireResistance.Member(Column(), 90, 0.0027).Note);
        Assert.Contains(every, FireResistance.Member(Column(), 120, 0.0027).Note);
        Assert.DoesNotContain(every, FireResistance.Member(Column(), 120, 0.0009).Note);
    }

    [Fact]
    public void Table_4_2_2_a_a_300_by_500_beam_with_two_bars_holds_R_60_by_option_3_and_not_R_120()
    {
        // Two corner bars: a_m = 46 − 10 = 36 mm. R 60's options 100/30, 150/25, 200/20 give 0.8333, 0.6944 and 0.6667 (the width
        // 200/300 against 20/36 = 0.5556): option 3 asks the least. The web 100 mm is under the 300 mm.
        var r60 = FireResistance.Member(Beam(), 60, 0);
        Assert.Equal(200.0 / 300, r60.Utilisation, 9);
        Assert.Equal(new double[] { 60, 300, 36, 200, 20, 3 }, new[] { "R", "b", "a_m", "b min", "a_m min", "option" }.Select(n => Value(r60, n)));
        // R 120's options 200/50, 250/45, 300/40, 500/35: 1.3889, 1.25, 1.1111 and 1.6667; option 3 again, 40/36 over.
        var r120 = FireResistance.Member(Beam(), 120, 0);
        Assert.Equal(40.0 / 36, r120.Utilisation, 9);
        Assert.Equal(3, Value(r120, "option"));
    }

    [Fact]
    public void Table_4_2_2_a_more_bars_in_the_tension_face_lift_a_m_over_the_corner_correction()
    {
        // Six bars: two corners and four others, (2 × 10 + 4 × 5) / 6 = 6.6667 mm off: a_m = 39.3333 mm. R 120's option 3 asks 300/40:
        // 40/39.3333 = 1.0169, and option 2 (250/45) 45/39.3333 = 1.1441 asks more.
        var c = FireResistance.Member(Beam(), 120, BarsOf(6));
        Assert.Equal(46 - 20.0 / 3, Value(c, "a_m"), 9);
        Assert.Equal(40 / (46 - 20.0 / 3), c.Utilisation, 9);
        Assert.Equal(3, Value(c, "option"));
    }

    [Fact]
    public void Clause_4_2_2_from_R_90_the_negative_bars_of_a_continuous_beam_are_named_and_not_checked()
    {
        Assert.DoesNotContain("negative bars", FireResistance.Member(Beam(), 60, 0).Note);
        Assert.Contains("negative bars", FireResistance.Member(Beam(), 90, 0).Note);
    }

    [Fact]
    public void Tables_stop_at_R_240_so_a_longer_resistance_is_not_verified_instead_of_passing()
    {
        foreach (var member in new[] { Column(), Beam() })
        {
            var c = FireResistance.Member(member, 300, 0);
            Assert.False(c.Done);
            Assert.Contains("240", c.Note);
        }
    }

    // The frame of the design run's own tests: 30 × 30 columns and 30 × 50 beams, 6 × 4 m, nothing laid out.
    static JsonObject Checked(Fixture f, string id) => f.Session.Query("analysis.check", new JsonObject { ["id"] = id })!["members"]!.AsArray()[0]!.AsObject();
    static JsonObject? Fire(JsonObject member) => member["checks"]!.AsArray().Select(c => c!.AsObject()).SingleOrDefault(c => (string?)c["key"] == FireResistance.CheckKey);
    static double Num(JsonObject check, string name) => (double)check["values"]!.AsArray().Single(v => (string?)v!["name"] == name)!["value"]!;

    [Fact]
    public void A_project_without_a_fire_resistance_has_no_fire_row_and_one_with_R_60_gives_each_beam_and_column_theirs()
    {
        var t = AnalysisRunTests.Frame6x4();
        var f = t.F;
        Assert.Null(Fire(Checked(f, t.Columns[0])));
        Assert.Null(Fire(Checked(f, t.Beams[0])));

        f.Run("analysis.setDesign", new JsonObject { ["fireResistance"] = 60 });
        // A 300 mm column at R 60 asks 200/20 (0.6667 by the side), a 300 × 500 beam option 3, 200/20, by the same ratio.
        var column = Fire(Checked(f, t.Columns[0]))!;
        Assert.Equal(60, Num(column, "R"));
        Assert.Equal(300, Num(column, "b"));
        Assert.Equal(200.0 / 300, (double)column["utilisation"]!, 4);
        Assert.Equal("CTE DB SI C.2.2, guide Table 4.2.1.a", (string?)column["clause"]);
        var beam = Fire(Checked(f, t.Beams[0]))!;
        Assert.Equal(60, Num(beam, "R"));
        Assert.Equal(3, Num(beam, "option"));
        Assert.Equal(200.0 / 300, (double)beam["utilisation"]!, 4);
        Assert.Equal("CTE DB SI C.2.3, guide Table 4.2.2.a", (string?)beam["clause"]);
    }

    [Fact]
    public void A_bars_own_fire_resistance_wins_over_the_projects_and_a_beyond_240_is_refused()
    {
        var t = AnalysisRunTests.Frame6x4();
        var f = t.F;
        f.Run("analysis.setDesign", new JsonObject { ["fireResistance"] = 60 });
        f.Run("analysis.setDesign", new JsonObject { ["ids"] = new JsonArray(t.Columns[0]), ["fireResistance"] = 180 });
        // R 180 asks 350/45 of a column: the side 350/300 = 1.1667 and the axis 45/36 = 1.25 (four corner bars at 46 − 10 mm).
        var own = Fire(Checked(f, t.Columns[0]))!;
        Assert.Equal(180, Num(own, "R"));
        Assert.Equal(45.0 / 36, (double)own["utilisation"]!, 4);
        Assert.False((bool)own["ok"]!);
        Assert.Equal(60, Num(Fire(Checked(f, t.Columns[1]))!, "R"));

        // Back to the project's by clearing it, and none at all by 0.
        f.Run("analysis.setDesign", new JsonObject { ["ids"] = new JsonArray(t.Columns[0]), ["fireResistance"] = null });
        Assert.Equal(60, Num(Fire(Checked(f, t.Columns[0]))!, "R"));
        f.Run("analysis.setDesign", new JsonObject { ["fireResistance"] = 0 });
        Assert.Null(Fire(Checked(f, t.Columns[0])));

        Assert.Throws<CommandException>(() => f.Run("analysis.setDesign", new JsonObject { ["fireResistance"] = 300 }));
        Assert.Throws<CommandException>(() => f.Run("analysis.setDesign", new JsonObject { ["fireResistance"] = -30 }));
    }
}
