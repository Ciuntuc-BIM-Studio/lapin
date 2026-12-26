using System.Text.Json.Nodes;
using Lapin.Analysis.Design;
using Lapin.Analysis.Solver;
using Lapin.Platform;

namespace Lapin.Engine.Tests;

/// <summary>
/// The design run's fire-resistance rows of concrete members (GitHub #120): the tabulated method of the Spanish guide's §4.2 and of
/// Anejo 20's Methods A and B, asked for by the project's or an element's own R in minutes. The tables are read in
/// <see cref="Ec2SpainGuideFireResistanceTests"/>; here the member's size, its bars' axis distance and the row that comes of them.
/// The model's bars are not laid out, so a_m is cover 30 + link 8 + half a 16 mm bar = 46 mm less 10 mm for a corner bar and 5 mm
/// for any other (guide page 46), by a bar count taken from the steel; a slab's and a wall's bars have no link outside them, so
/// theirs is 30 + 8 = 38 mm less the same.
/// </summary>
public class DesignRunFireResistanceTests
{
    // The CTE DB SI tables are Spain's, read under the es concrete profile: these tests are the guide's, so they take it.
    static readonly ConcreteValues Es25 = new(25e6) { Ndp = ConcreteNdp.Profiles[ConcreteNdpAnnexes.SpainName] };

    // 25 MPa with the defaults the design run takes: cover 30 mm, links 8 mm, bars 16 mm, so a bar's axis lies 46 mm from the face.
    static ConcreteMember Column(double b = 0.3, double h = 0.3) => new(b, h, 3.0, true, Es25, 3.0, 3.0);
    static ConcreteMember Beam(double b = 0.3, double h = 0.5) => new(b, h, 6.0, false, Es25, 6.0, 6.0);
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
        // 500 × 200 is a 200 mm column: R 180 asks 350/45, so the side is 350/200 = 1.75, either way round.
        Assert.Equal(1.75, FireResistance.Member(Column(0.5, 0.2), 180, 0).Utilisation, 9);
        Assert.Equal(1.75, FireResistance.Member(Column(0.2, 0.5), 180, 0).Utilisation, 9);
    }

    [Fact]
    public void Table_4_2_1_a_note_2_a_column_cast_in_place_under_250_mm_fails_any_R()
    {
        // R 30 asks only 150/15, which a 200 × 500 column holds (0.75), but 250/200 = 1.25 is the cast-in-place least side.
        var c = FireResistance.Member(Column(0.2, 0.5), 30, 0);
        Assert.Equal(1.25, c.Utilisation, 9);
        Assert.StartsWith("The lesser side, 200 mm, against the 250 mm", c.Note);
        // 250 mm itself holds it.
        Assert.Equal(1.0, FireResistance.Member(Column(0.25, 0.4), 30, 0).Utilisation, 9);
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
    public void Clause_4_2_2_from_R_90_a_continuous_beams_negative_bars_are_laid_out_and_left_unverified()
    {
        // 33 % of a 6 m span is 1.98 m, and 25 % of 10 cm² of support steel is 2.5 cm².
        var row = FireResistance.NegativeBars(90, 6.0, 10e-4)!;
        Assert.Equal("concrete.fireNegatives", row.Key);
        Assert.False(row.Done);
        Assert.Equal(1.98, Value(row, "length"), 9);
        Assert.Equal(2.5, Value(row, "As min"), 9);
        Assert.Contains("1980 mm", row.Note);
        Assert.Null(FireResistance.NegativeBars(60, 6.0, 10e-4));
        Assert.Null(FireResistance.NegativeBars(300, 6.0, 10e-4));
    }

    // A column in compression with no moment, its sections at its foot and head.
    static ForceSet Load(double n, double mz = 0, bool seismic = false) =>
        new("uls/1", "ULS 1", [new Section(0, -n, 0, 0, 0, 0, mz), new Section(3, -n, 0, 0, 0, 0, mz)], 3) { Seismic = seismic };
    static ConcreteMember Square(double side, double l0 = 3.0) => new(side, side, l0, true, Es25, l0, l0);

    [Fact]
    public void Anejo_20_Method_B_governs_where_it_asks_less_than_the_guides_table_and_Method_A()
    {
        // 400 × 400, l0 3 m, 8 bars of 16 (1608.5 mm²), N 400 kN, R 180. Table 4.2.1.a: a_m 46 − 7.5 = 38.5, 45/38.5 = 1.169 (fails).
        // Method A: "350/45**" asks 45 mm of the 46 (0.978). Method B at n = 400/(2666.7 + 699.3) = 0.119, so the 0.15 column, and
        // ω = 699.3/2666.7 = 0.2623: 50 mm at ω 0.1 and 45 − 20·(100/150) = 31.67 mm at ω 0.5, so 42.56 mm.
        var row = FireResistance.Member(Square(0.4), 180, BarsOf(8), [Load(400)]);
        Assert.Equal(0.2623, Value(row, "ω"), 4);
        Assert.Equal(0.1188, Value(row, "n"), 4);
        Assert.Equal(46, Value(row, "a"), 9);
        Assert.Equal(45, Value(row, "a min (Method A)"), 9);
        Assert.Equal(42.563, Value(row, "a min (Method B)"), 3);
        Assert.Equal(42.563 / 46, row.Utilisation, 4);
        Assert.Equal("EN 1992-1-2 5.3, Anejo 20 Table A20.5.2b", row.Clause);
    }

    [Fact]
    public void Table_A20_5_2a_an_entry_with_two_stars_asks_at_least_8_bars()
    {
        // 350 × 350, R 180, "350/45**": with 8 bars Method A's 45 mm of 46 governs; Method B has no entry (ω = 0.34 needs ω 0.1's
        // cell, which takes no width under 400 mm). A seismic combination is not a fire's and is left out.
        var eight = FireResistance.Member(Square(0.35), 180, BarsOf(8), [Load(400), Load(400, 500, seismic: true)]);
        Assert.Equal(45.0 / 46, eight.Utilisation, 9);
        Assert.Equal("EN 1992-1-2 5.3, Anejo 20 Table A20.5.2a", eight.Clause);
        Assert.DoesNotContain(eight.Values, v => v.Name == "a min (Method B)");
        // With 4 bars the entry is not read, and the guide's table governs: a_m 36 against 45.
        var four = FireResistance.Member(Square(0.35), 180, BarsOf(4), [Load(400)]);
        Assert.Equal(1.25, four.Utilisation, 9);
        Assert.Equal("CTE DB SI C.2.2, guide Table 4.2.1.a", four.Clause);
        Assert.Contains("Method A not read: its entry asks at least 8 bars and the steel makes 4.", four.Note);
    }

    [Fact]
    public void Clause_5_3_a_method_is_read_only_within_its_limits()
    {
        // l0,fi 3.5 m: over Method A's 3 m, and λfi = 3500/(350/√12) = 34.6 over Method B's 30; the table's 45/38.5 is left.
        var tall = FireResistance.Member(Square(0.35, 3.5), 180, BarsOf(8), [Load(400)]);
        Assert.Contains("Method A not read: l0,fi is over 3 m. Method B not read: λfi is over 30.", tall.Note);
        Assert.Equal(45 / 38.5, tall.Utilisation, 9);
        // e = 100/400 + 3000/400 mm = 257.5 mm, over 0.15 of 350 mm and 100 mm.
        var eccentric = FireResistance.Member(Square(0.35), 180, BarsOf(8), [Load(400, 100)]);
        Assert.Contains("Method A not read: e is over 0.15 of the side. Method B not read: e is over 0.25 of the side or 100 mm.", eccentric.Note);
        Assert.DoesNotContain(eccentric.Values, v => v.Name == "μfi");
    }

    [Fact]
    public void Clause_5_3_2_the_load_level_is_against_the_columns_own_resistance()
    {
        // 400 × 400 with 1 % of steel, 1600 mm². μfi = 0.7 NEd/NRd, so NRd = 0.7 × 400 / μfi: the column check must need just those
        // bars under a load just under NRd and more just over it.
        var column = Square(0.4);
        var row = FireResistance.Member(column, 120, 16e-4, [Load(400)]);
        var nRd = 0.7 * 400 / Value(row, "μfi");
        double Required(double n) => Value(ConcreteMembers.Check(column, [Load(n)]).Checks.Single(c => c.Key == "concrete.column"), "As required");
        Assert.Equal(16.0, Required(nRd * 0.999), 9);
        Assert.True(Required(nRd * 1.005) > 16.0);
    }

    // The bars of a slab and a wall: cover 30 and half a 16 mm bar, 38 mm, less 5 mm for a wall's or a solid slab's and 10 for a rib's.
    // CTE DB SI's tables, read under the es profile.
    static readonly ConcreteValues C25 = Es25;

    [Fact]
    public void Table_4_2_1_a_a_wall_is_read_as_exposed_on_both_faces()
    {
        // t 200, a_m 33: R 90 asks 160/25, the thickness's 160/200 = 0.8 the worse; R 120 180/35, 35/33.
        Assert.Equal(0.8, FireResistance.Wall(C25, 90, 0.2).Utilisation, 9);
        Assert.Equal(35.0 / 33, FireResistance.Wall(C25, 120, 0.2).Utilisation, 9);
        Assert.False(FireResistance.Wall(C25, 300, 0.2).Done);
    }

    [Fact]
    public void Table_4_2_3_a_a_solid_slab_is_read_in_the_one_way_column_with_its_least_thickness()
    {
        // 200 mm, a_m 33: R 90 asks 100/25, 25/33; R 180 150/50, 50/33. An 80 mm slab is thinner than R 90's 100: 1.25.
        Assert.Equal(25.0 / 33, FireResistance.SolidSlab(C25, 90, 0.2).Utilisation, 9);
        Assert.Equal(50.0 / 33, FireResistance.SolidSlab(C25, 180, 0.2).Utilisation, 9);
        Assert.Equal(1.25, FireResistance.SolidSlab(C25, 90, 0.08).Utilisation, 9);
    }

    [Fact]
    public void Clauses_4_2_4_and_4_2_5_a_one_way_rib_is_read_as_a_beam_and_a_waffles_in_Table_4_2_4_a()
    {
        // Rib 100, flange 80, a_m 28, R 90. One way, the beam's option 1 (150/40): 150/100 = 1.5 is the worse; the flange's 100/80.
        var oneWay = FireResistance.RibbedFloor(C25, 90, 0.1, 0.08, false);
        Assert.Equal(1.5, oneWay.Utilisation, 9);
        Assert.Equal("CTE DB SI C.2.3.5, guide 4.2.5 and Table 4.2.2.a", oneWay.Clause);
        // Waffle, option 1 (120/40): 40/28 is the worse of 120/100 and it.
        var waffle = FireResistance.RibbedFloor(C25, 90, 0.1, 0.08, true);
        Assert.Equal(40.0 / 28, waffle.Utilisation, 9);
        Assert.Equal("CTE DB SI C.2.3.4, guide Table 4.2.4.a", waffle.Clause);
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

        f.Run("analysis.setDesign", new JsonObject { ["concreteNdp"] = "es", ["fireResistance"] = 60 });
        // A 300 mm column at R 60 holds 200/20, so the cast-in-place 250 mm is what it is nearest (250/300); a 300 × 500 beam option 3,
        // 200/20 (200/300).
        var column = Fire(Checked(f, t.Columns[0]))!;
        Assert.Equal(60, Num(column, "R"));
        Assert.Equal(300, Num(column, "b"));
        Assert.Equal(250.0 / 300, (double)column["utilisation"]!, 4);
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
        f.Run("analysis.setDesign", new JsonObject { ["concreteNdp"] = "es", ["fireResistance"] = 60 });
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
        f.Run("analysis.setDesign", new JsonObject { ["concreteNdp"] = "es", ["fireResistance"] = 0 });
        Assert.Null(Fire(Checked(f, t.Columns[0])));

        Assert.Throws<CommandException>(() => f.Run("analysis.setDesign", new JsonObject { ["concreteNdp"] = "es", ["fireResistance"] = 300 }));
        Assert.Throws<CommandException>(() => f.Run("analysis.setDesign", new JsonObject { ["concreteNdp"] = "es", ["fireResistance"] = -30 }));
    }

    static JsonObject Surface(Fixture f, string id) => f.Session.Query("analysis.check", new JsonObject { ["id"] = id })!["surfaces"]!.AsArray()[0]!.AsObject();

    static string Wall(AnalysisRunTests.Frame t)
    {
        var type = (string)t.F.Run("architecture.createWallType", new JsonObject
        {
            ["name"] = "Concrete 200", ["layers"] = new JsonArray(new JsonObject { ["material"] = AnalysisRunTests.Concrete, ["thickness"] = 0.2, ["core"] = true }),
        })!["id"]!;
        return (string)t.F.Run("architecture.addWall", new JsonObject { ["storeyId"] = t.Ground, ["typeId"] = type, ["x1"] = 2.0, ["y1"] = 0.5, ["x2"] = 2.0, ["y2"] = 3.5 })!["id"]!;
    }

    [Fact]
    public void A_concrete_slab_and_wall_get_their_fire_row_from_the_projects_R_or_their_own()
    {
        var t = AnalysisRunTests.Frame6x4();
        var f = t.F;
        var wall = Wall(t);
        Assert.Null(Fire(Surface(f, t.Slab)));

        f.Run("analysis.setDesign", new JsonObject { ["concreteNdp"] = "es", ["fireResistance"] = 90 });
        // A 200 mm slab at R 90, and a 200 mm wall on both faces, both with a_m 33.
        Assert.Equal(25.0 / 33, (double)Fire(Surface(f, t.Slab))!["utilisation"]!, 4);
        Assert.Equal(0.8, (double)Fire(Surface(f, wall))!["utilisation"]!, 4);

        f.Run("analysis.setDesign", new JsonObject { ["ids"] = new JsonArray(t.Slab), ["fireResistance"] = 180 });
        f.Run("analysis.setDesign", new JsonObject { ["ids"] = new JsonArray(wall), ["fireResistance"] = 0 });
        Assert.Equal(50.0 / 33, (double)Fire(Surface(f, t.Slab))!["utilisation"]!, 4);
        Assert.Null(Fire(Surface(f, wall)));
    }

    [Fact]
    public void A_ribbed_slab_is_read_by_its_ribs_fire_table()
    {
        var t = AnalysisRunTests.Frame6x4();
        var f = t.F;
        f.Run("analysis.setDesign", new JsonObject { ["ids"] = new JsonArray(t.Slab), ["ribSpacing"] = 0.6, ["ribWidth"] = 0.1, ["ribFlange"] = 0.08 });
        f.Run("analysis.setDesign", new JsonObject { ["concreteNdp"] = "es", ["fireResistance"] = 90 });
        var oneWay = Fire(Surface(f, t.Slab))!;
        Assert.Equal(1.5, (double)oneWay["utilisation"]!, 4);
        f.Run("analysis.setDesign", new JsonObject { ["ids"] = new JsonArray(t.Slab), ["ribWays"] = "two" });
        Assert.Equal(40.0 / 28, (double)Fire(Surface(f, t.Slab))!["utilisation"]!, 4);
    }

    static JsonObject? Negative(JsonObject member) => member["checks"]!.AsArray().Select(c => c!.AsObject()).SingleOrDefault(c => (string?)c["key"] == FireResistance.NegativeCheckKey);

    [Fact]
    public void A_continuous_beams_negative_bars_are_laid_out_from_R_90_over_its_span_between_supports()
    {
        var t = AnalysisRunTests.Frame6x4();
        var f = t.F;
        f.Run("analysis.setDesign", new JsonObject { ["concreteNdp"] = "es", ["fireResistance"] = 90 });
        // The frame's beams each end on a column with no beam in line beyond it: simply supported, no negative bars to lay.
        Assert.Null(Negative(Checked(f, t.Beams[0])));

        // A second bay beside the first: the beam along y = 0 runs on over the column at (6, 0), so both its spans are continuous.
        var type = (string)f.Run("structure.createColumnType", new JsonObject { ["name"] = "C30x30 again", ["section"] = new JsonObject { ["kind"] = "rectangle", ["width"] = 0.3, ["depth"] = 0.3 }, ["material"] = AnalysisRunTests.Concrete })!["id"]!;
        f.Run("structure.addColumn", new JsonObject { ["storeyId"] = t.Ground, ["x"] = 10.0, ["y"] = 0.0, ["typeId"] = type });
        var next = (string)f.Run("structure.addBeam", new JsonObject { ["storeyId"] = t.Ground, ["x1"] = 6.0, ["y1"] = 0.0, ["x2"] = 10.0, ["y2"] = 0.0, ["typeId"] = t.BeamType })!["id"]!;
        var row = Assert.Single(Negatives(f, t.Beams[0]));
        Assert.Equal(6.0, Num(row, "span"), 3);
        Assert.Equal(1.98, Num(row, "length"), 3);
        Assert.Equal(4.0, Num(Assert.Single(Negatives(f, next)), "span"), 3);

        // A secondary beam framing in half way along the first span cuts it in two pieces; the span stays the 6 m between columns,
        // and only the piece at the column the beam runs on over has the row: its support steel is the one the clause takes 25 % of.
        f.Run("structure.addColumn", new JsonObject { ["storeyId"] = t.Ground, ["x"] = 3.0, ["y"] = 4.0, ["typeId"] = type });
        f.Run("structure.addBeam", new JsonObject { ["storeyId"] = t.Ground, ["x1"] = 3.0, ["y1"] = 0.0, ["x2"] = 3.0, ["y2"] = 4.0, ["typeId"] = t.BeamType });
        Assert.Equal(6.0, Num(Assert.Single(Negatives(f, t.Beams[0])), "span"), 3);
    }

    static List<JsonObject> Negatives(Fixture f, string id) => f.Session.Query("analysis.check", new JsonObject { ["id"] = id })!["members"]!.AsArray()
        .Select(x => Negative(x!.AsObject())).OfType<JsonObject>().ToList();
}
