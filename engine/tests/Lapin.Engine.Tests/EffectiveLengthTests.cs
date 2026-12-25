using System.Text.Json.Nodes;
using Lapin.Analysis.Design;
using Lapin.Analysis.Solver;
using Lapin.Model;
using Xunit.Abstractions;

namespace Lapin.Engine.Tests;

/// <summary>
/// A concrete column's effective length from the restraint its ends get (EN 1992-1-1 5.8.3.2(3), GitHub #273): eq. 5.15 for a
/// braced member and eq. 5.16 for an unbraced one, with k the column's EI/l over what the cracked beams, slab strips, walls and
/// supports framing in give against rotation. Expected values are the published worked examples' (the JRC's "Eurocode 2: design
/// of concrete buildings", Table 3.2.1 and column B2; The Concrete Centre's "Worked examples to Eurocode 2" §5.3.8 and §5.4) or
/// worked by hand from the model's dimensions.
/// </summary>
public class EffectiveLengthTests(ITestOutputHelper output)
{
    const double Inf = double.PositiveInfinity;

    [Theory]
    [InlineData(0, 0.50)]
    [InlineData(0.0625, 0.56)]
    [InlineData(0.125, 0.61)]
    [InlineData(0.25, 0.68)]
    [InlineData(0.5, 0.76)]
    [InlineData(double.PositiveInfinity, 1.00)]
    public void Eq_5_15_reproduces_the_JRC_table_of_braced_columns(double k, double l0OverL) =>
        Assert.Equal(l0OverL, EffectiveLength.Braced(1, k, k), 0.005);

    // The JRC's Table 3.2.1 cuts its values off after two decimals (1.14 for 1.1456), so to one unit of the second.
    [Theory]
    [InlineData(0, 1.00)]
    [InlineData(0.0625, 1.14)]
    [InlineData(0.125, 1.27)]
    [InlineData(0.25, 1.50)]
    [InlineData(0.5, 1.87)]
    public void Eq_5_16_reproduces_the_JRC_table_of_unbraced_columns(double k, double l0OverL) =>
        Assert.Equal(l0OverL, EffectiveLength.Unbraced(1, k, k), 0.01);

    [Fact]
    public void Eq_5_16_takes_the_larger_of_its_two_expressions_and_a_column_free_to_rotate_at_both_ends_has_none()
    {
        // k1 = 0.1 (fixed, at the floor of 0.1), k2 = ∞ (pinned): √(1 + 10 × 0.1) = 1.41 against (1 + 0.1/1.1)(1 + 1) = 2.18.
        Assert.Equal(2.1818, EffectiveLength.Unbraced(1, 0.1, Inf), 4);
        Assert.Equal(2.1818, EffectiveLength.Unbraced(1, Inf, 0.1), 4);
        Assert.Equal(Inf, EffectiveLength.Unbraced(1, Inf, Inf));
    }

    [Fact]
    public void Eq_5_15_reproduces_the_Concrete_Centres_worked_columns()
    {
        // §5.3.8: an internal column, l = 4200 mm, k1 = k2 = 0.86: l0 = 3478 mm.
        Assert.Equal(3478, EffectiveLength.Braced(4200, 0.86, 0.86), 1.0);
        // §5.4.3 and §5.4.4: a perimeter column pinned at one end, the other at the floor of 0.1; the book rounds to 0.77 l.
        Assert.Equal(2965, EffectiveLength.Braced(3850, 0.1, Inf), 10.0);
        Assert.Equal(2620, EffectiveLength.Braced(3400, 0.1, Inf), 10.0);
    }

    [Fact]
    public void The_JRC_column_B2_takes_l0_3_1_m_from_its_flat_slabs_strips()
    {
        // The JRC's §3.2.2.4: a 500 mm square C30/37 column (Ecm 33 GPa), 4 m between 210 mm C25/30 slabs (31 GPa) on a
        // 7.125 m × 6 m grid. Along the 7.125 m spans the slab strip is 6 m wide: (EI/l)col = 33 × 0.5⁴/12 / 4 over
        // 2 × (2 × 31 × 6 × 0.21³/12 / 7.125) gives k = 0.533 at each end and l0 = 3.08 m (the book's 3.1). Along the 6 m spans
        // the strip is 7.125 m wide: k = 0.378, l0 = 2.91 m.
        var (f, column) = JrcFlatSlab();
        f.Run("analysis.setDesign", new JsonObject { ["bracing"] = "braced" });
        var (m, lengths) = Lengths(f, column);
        var used = new[] { lengths["y"]!, lengths["z"]! }.OrderBy(a => (double)a["used"]!).ToArray();
        Assert.All(used, a => Assert.Equal("restraints", (string?)a["source"]));
        Assert.Equal(2.913, (double)used[0]["used"]!, 0.005);
        Assert.Contains("braced, EN 1992-1-1 5.8.3.2(3) eq. 5.15: k1 = 0.38, k2 = 0.38", (string?)used[0]["how"]);
        Assert.Equal(3.085, (double)used[1]["used"]!, 0.005);
        Assert.Contains("braced, EN 1992-1-1 5.8.3.2(3) eq. 5.15: k1 = 0.53, k2 = 0.53", (string?)used[1]["how"]);
        var check = Column(m);
        Assert.Contains("5.8.3.2", (string?)check["clause"]);
        // λ = l0/i with i = 0.5/√12 = 0.14434 m: 3.085/0.14434 = 21.37 along the long spans.
        Assert.Equal(21.37, new[] { Value(check, "λ (strong)"), Value(check, "λ (weak)") }.Max(), 0.05);
    }

    [Fact]
    public void A_frame_with_no_wall_or_brace_takes_eq_5_16_and_a_wall_braces_only_its_own_direction()
    {
        // The fixture's corner column: C25/30, 300 mm square, 2.9 m to the slab's mid-plane, fixed at its footing (k1 = 0.1, its
        // floor) and framed by one 300 × 500 beam each way. k2 = (0.3⁴/12 / 2.9) / (2 × 0.3 × 0.5³/12 / L): 0.223 for the 6 m
        // beam along X, 0.149 for the 4 m one along Y. Unbraced (eq. 5.16): 3.77 m along X and 3.67 m along Y. Braced (eq. 5.15):
        // 1.82 m along X.
        var t = AnalysisRunTests.Frame6x4();
        Assert.Equal([3.666, 3.771], Used(t.F, t.Columns[0]), Close);
        Assert.Contains(t.F.Session.Query("analysis.checks", [])!["notes"]!.AsArray(), n => ((string)n!).Contains("Concrete columns with no free end and no k or length of their own take EN 1992-1-1 eq. 5.16's unbraced lengths"));

        var f = t.F;
        var wall = (string)f.Run("architecture.createWallType", new JsonObject
        {
            ["name"] = "Concrete 20", ["layers"] = new JsonArray(new JsonObject { ["material"] = AnalysisRunTests.Concrete, ["thickness"] = 0.2, ["core"] = true }),
        })!["id"]!;
        f.Run("architecture.addWall", new JsonObject { ["storeyId"] = t.Ground, ["typeId"] = wall, ["x1"] = 2, ["y1"] = 2, ["x2"] = 4, ["y2"] = 2 });
        Assert.Equal([1.819, 3.666], Used(f, t.Columns[0]), Close);
        var (_, lengths) = Lengths(f, t.Columns[0]);
        var alongX = new[] { lengths["y"]!, lengths["z"]! }.Single(a => (double)a["used"]! < 2);
        Assert.Contains("eq. 5.15: k1 = 0.10, k2 = 0.22", (string?)alongX["how"]);
    }

    [Fact]
    public void A_concrete_wall_in_the_plane_of_bending_holds_both_ends_rigid()
    {
        // A wall along X from the corner column: along X both ends take the floor of 0.1 and the direction is braced, so eq. 5.15
        // gives 0.5 × 2.9 × (1 + 0.1/0.55) = 1.71 m. Along Y the wall gives nothing and the column keeps its 3.67 m.
        var t = AnalysisRunTests.Frame6x4();
        var f = t.F;
        var wall = (string)f.Run("architecture.createWallType", new JsonObject
        {
            ["name"] = "Concrete 20", ["layers"] = new JsonArray(new JsonObject { ["material"] = AnalysisRunTests.Concrete, ["thickness"] = 0.2, ["core"] = true }),
        })!["id"]!;
        f.Run("architecture.addWall", new JsonObject { ["storeyId"] = t.Ground, ["typeId"] = wall, ["x1"] = 0, ["y1"] = 0, ["x2"] = 3, ["y2"] = 0 });
        Assert.Equal([1.714, 3.666], Used(f, t.Columns[0]), Close);
        var (_, lengths) = Lengths(f, t.Columns[0]);
        var alongX = new[] { lengths["y"]!, lengths["z"]! }.Single(a => (double)a["used"]! < 2);
        Assert.Contains("eq. 5.15: k1 = 0.10, k2 = 0.10", (string?)alongX["how"]);
    }

    [Fact]
    public void The_columns_own_bracing_is_taken_over_the_models()
    {
        // The same corner column, braced by its own setting in a model with no wall: eq. 5.15 both ways, 1.82 m and 1.76 m.
        var t = AnalysisRunTests.Frame6x4();
        t.F.Run("analysis.setDesign", new JsonObject { ["bracing"] = "unbraced" });
        t.F.Run("analysis.setDesign", new JsonObject { ["ids"] = new JsonArray(t.Columns[0]), ["bracing"] = "braced" });
        Assert.Equal([1.762, 1.819], Used(t.F, t.Columns[0]), Close);
        Assert.Equal([3.666, 3.771], Used(t.F, t.Columns[1]), Close);
    }

    [Fact]
    public void A_given_factor_or_length_is_taken_before_the_restraints()
    {
        var t = AnalysisRunTests.Frame6x4();
        t.F.Run("analysis.setDesign", new JsonObject { ["ids"] = new JsonArray(t.Columns[0]), ["ky"] = 1.2, ["lcrZ"] = 2.0 });
        var (m, lengths) = Lengths(t.F, t.Columns[0]);
        Assert.Equal(3.48, (double)lengths["y"]!["used"]!, 3);
        Assert.Equal("k", (string?)lengths["y"]!["source"]);
        Assert.Equal(2.0, (double)lengths["z"]!["used"]!, 3);
        Assert.Equal("given", (string?)lengths["z"]!["source"]);
        Assert.DoesNotContain("5.8.3.2", (string?)Column(m)["clause"]);
    }

    [Fact]
    public void A_footings_rotational_spring_gives_its_end_its_own_k()
    {
        // The footing turns on a spring of 14 431 kN·m/rad, twice (EI/l)col = 31e6 × 0.3⁴/12 / 2.9 = 7216 kN·m: k1 = 0.5.
        // Braced, with the beams' k2 of the corner column: 2.07 m along X and 2.00 m along Y.
        var t = AnalysisRunTests.Frame6x4();
        var f = t.F;
        var pads = f.Model.OfClass(IfcClass.Footing).Select(x => (JsonNode)x.Id).ToArray();
        f.Run("analysis.setSupport", new JsonObject { ["ids"] = new JsonArray(pads), ["springs"] = new JsonArray(null, null, null, 14431, 14431, null) });
        f.Run("analysis.setDesign", new JsonObject { ["bracing"] = "braced" });
        Assert.Equal([2.002, 2.067], Used(f, t.Columns[0]), Close);
    }

    [Fact]
    public void An_unbraced_column_free_to_rotate_at_both_ends_is_not_verified()
    {
        var t = AnalysisRunTests.Frame6x4();
        var pinned = new JsonArray(false, false, false, false, true, true);
        t.F.Run("analysis.setReleases", new JsonObject { ["ids"] = new JsonArray(t.Columns[0]), ["i"] = pinned.DeepClone(), ["j"] = pinned.DeepClone() });
        var (m, _) = Lengths(t.F, t.Columns[0]);
        var check = Column(m);
        Assert.False((bool)check["done"]!);
        Assert.Contains("free to rotate and it is unbraced", (string?)check["note"]);
        // Braced, the same column is pinned at both ends: l0 = l = 2.9 m (Figure 5.7 a).
        t.F.Run("analysis.setDesign", new JsonObject { ["ids"] = new JsonArray(t.Columns[0]), ["bracing"] = "braced" });
        Assert.Equal([2.9, 2.9], Used(t.F, t.Columns[0]), Close);
        Assert.True((bool)Column(Lengths(t.F, t.Columns[0]).Member)["done"]!);
    }

    // The next three hold what the review of GitHub #273's change found (pull request 351).

    [Fact]
    public void A_column_with_no_effective_length_is_not_verified_and_states_no_required_steel()
    {
        // The mechanism column above, with bars on its type: it must not pass by its shear check, nor give As,min as the steel
        // it needs, nor its bars as enough.
        var t = AnalysisRunTests.Frame6x4(rebar: true);
        var f = t.F;
        var type = f.Model.RelatingOf(t.Columns[0], IfcClass.RelDefinesByType)!.Id;
        f.Run("rebar.setColumnBars", new JsonObject { ["id"] = type, ["enabled"] = true, ["perFace"] = 3, ["diameter"] = 0.016 });
        var pinned = new JsonArray(false, false, false, false, true, true);
        f.Run("analysis.setReleases", new JsonObject { ["ids"] = new JsonArray(t.Columns[0]), ["i"] = pinned.DeepClone(), ["j"] = pinned.DeepClone() });
        var (m, _) = Lengths(f, t.Columns[0]);
        Assert.Equal("concrete.column", (string?)m["governing"]!["key"]);
        Assert.False((bool)m["done"]!);
        var row = f.Session.Query("analysis.checks", [])!["members"]!.AsArray().Single(x => (string?)x!["sourceId"] == t.Columns[0])!;
        Assert.False((bool)row["done"]!);
        Assert.False(m["reinforcement"]!.AsObject().ContainsKey("total"));
        Assert.False((bool)One(m, "concrete.barsProvided")["done"]!);
        var (other, _) = Lengths(f, t.Columns[1]);
        Assert.True((bool)other["done"]!);
        Assert.True(other["reinforcement"]!.AsObject().ContainsKey("total"));
        Assert.True((bool)One(other, "concrete.barsProvided")["done"]!);
    }

    [Fact]
    public void A_beam_drawn_in_pieces_restrains_with_its_weakest_piece_and_not_at_all_through_a_hinge()
    {
        // The corner column's 6 m beam along X drawn as 3 m of 300 × 500 and 3 m of 200 × 300: with the weaker piece's EI over
        // the whole span, k2 = (0.3⁴/12 / 2.9) / (2 × 0.2 × 0.3³/12 / 6) = 1.55 and eq. 5.15 gives 2.10 m.
        var t = AnalysisRunTests.Frame6x4();
        var f = t.F;
        var small = (string)f.Run("structure.createBeamType", new JsonObject
        {
            ["name"] = "B20x30", ["section"] = new JsonObject { ["kind"] = "rectangle", ["width"] = 0.2, ["depth"] = 0.3 }, ["material"] = AnalysisRunTests.Concrete,
        })!["id"]!;
        string Piece(double x1, double x2, string type) =>
            (string)f.Run("structure.addBeam", new JsonObject { ["storeyId"] = t.Ground, ["x1"] = x1, ["y1"] = 0, ["x2"] = x2, ["y2"] = 0, ["typeId"] = type })!["id"]!;
        f.Run("element.delete", new JsonObject { ["ids"] = new JsonArray(t.Beams[0]) });
        var near = Piece(0, 3, t.BeamType);
        Piece(3, 6, small);
        f.Run("analysis.setDesign", new JsonObject { ["bracing"] = "braced" });
        Assert.Equal([1.762, 2.100], Used(f, t.Columns[0]), Close);
        // Hinged where the two meet, the beam gives the column nothing along X: k2 = ∞, 2.23 m.
        f.Run("analysis.setReleases", new JsonObject
        {
            ["ids"] = new JsonArray(near), ["i"] = new JsonArray(false, false, false, false, false, false), ["j"] = new JsonArray(false, false, false, false, true, true),
        });
        Assert.Equal([1.762, 2.229], Used(f, t.Columns[0]), Close);
    }

    [Fact]
    public void A_floor_that_stops_before_the_next_column_gives_no_slab_strip_toward_it()
    {
        // No beams, and only a 1.15 m patch of floor on the corner column, the next columns 6 m and 4 m away. It spans to
        // neither, so k2 = ∞ both ways: eq. 5.15 gives 2.23 m.
        var t = AnalysisRunTests.Frame6x4();
        var f = t.F;
        var floor = f.Model.RelatingOf(t.Slab, IfcClass.RelDefinesByType)!.Id;
        f.Run("element.delete", new JsonObject { ["ids"] = new JsonArray(t.Beams.Append(t.Slab).Select(x => (JsonNode)x).ToArray()) });
        f.Run("architecture.addSlab", new JsonObject { ["storeyId"] = t.First, ["points"] = AnalysisRunTests.Rect(-0.15, -0.15, 1, 1), ["typeId"] = floor });
        f.Run("analysis.setDesign", new JsonObject { ["bracing"] = "braced" });
        Assert.Equal([2.229, 2.229], Used(f, t.Columns[0]), Close);
    }

    [Fact]
    public void A_column_split_in_two_is_not_listed_as_passing_while_one_piece_is_not_verified()
    {
        // A stub beam 1.5 m down splits the corner column; with the top released and the column unbraced, the upper piece is free to
        // rotate at both ends and has no axial check, while the lower one passes: the column is one row and it is not verified.
        var t = AnalysisRunTests.Frame6x4();
        var f = t.F;
        var column = t.Columns[0];
        f.Run("structure.addBeam", new JsonObject { ["storeyId"] = t.Ground, ["x1"] = 0, ["y1"] = 0, ["x2"] = -1, ["y2"] = 0, ["typeId"] = t.BeamType, ["topOffset"] = -1.5 });
        f.Run("analysis.setReleases", new JsonObject
        {
            ["ids"] = new JsonArray(column), ["i"] = new JsonArray(false, false, false, false, false, false), ["j"] = new JsonArray(false, false, false, false, true, true),
        });
        f.Run("analysis.setDesign", new JsonObject { ["ids"] = new JsonArray(column), ["bracing"] = "unbraced" });
        string Result() => DesignSchedule.Rows(f.Session.Reader).Single(r => r.Key == column).Cells[Array.IndexOf(DesignSchedule.Columns, "Result")];
        Assert.True((bool)AnalysisRunTests.Run(f)["ok"]!);
        var pieces = f.Session.Query("analysis.check", new JsonObject { ["id"] = column })!["members"]!.AsArray();
        output.WriteLine(f.Session.Query("analysis.checks", [])!["members"]!.ToJsonString());
        Assert.Equal([false, true], pieces.Select(x => (bool)x!["done"]!).Order());
        Assert.Equal("Not verified", Result());
        // Another piece that fails is told before that: 3000 kN on the column's head.
        f.Run("analysis.addPointLoad", new JsonObject { ["storeyId"] = t.First, ["at"] = new JsonArray(0, 0), ["value"] = 3000 });
        Assert.True((bool)AnalysisRunTests.Run(f)["ok"]!);
        output.WriteLine(f.Session.Query("analysis.checks", [])!["members"]!.ToJsonString());
        Assert.Equal("Fails", Result());
    }

    /// <summary>The JRC's flat slab building: two bays of 7.125 m by two of 6 m, two 4 m storeys, and its interior upper column.</summary>
    static (Fixture F, string Column) JrcFlatSlab()
    {
        var f = LoadCaseTests.F();
        var ground = f.Storey;
        f.Run("storey.update", new JsonObject { ["id"] = ground, ["height"] = 4.0 });
        var first = (string)f.Run("storey.create", new JsonObject { ["name"] = "First floor", ["elevation"] = 4.0, ["height"] = 4.0 })!["id"]!;
        var second = (string)f.Run("storey.create", new JsonObject { ["name"] = "Second floor", ["elevation"] = 8.0, ["height"] = 4.0 })!["id"]!;
        var colType = (string)f.Run("structure.createColumnType", new JsonObject
        {
            ["name"] = "C50x50", ["section"] = new JsonObject { ["kind"] = "rectangle", ["width"] = 0.5, ["depth"] = 0.5 }, ["material"] = "Concrete C30/37",
        })!["id"]!;
        var slabType = (string)f.Run("architecture.createSlabType", new JsonObject
        {
            ["name"] = "Flat 21", ["layers"] = new JsonArray(new JsonObject { ["material"] = AnalysisRunTests.Concrete, ["thickness"] = 0.21, ["core"] = true }),
        })!["id"]!;
        var interior = "";
        foreach (var x in new[] { 0.0, 7.125, 14.25 })
            foreach (var y in new[] { 0.0, 6.0, 12.0 })
            {
                f.Run("structure.addColumn", new JsonObject { ["storeyId"] = ground, ["x"] = x, ["y"] = y, ["typeId"] = colType });
                f.Run("structure.addPadFooting", new JsonObject { ["storeyId"] = ground, ["x"] = x, ["y"] = y });
                var upper = (string)f.Run("structure.addColumn", new JsonObject { ["storeyId"] = first, ["x"] = x, ["y"] = y, ["typeId"] = colType })!["id"]!;
                if (x == 7.125 && y == 6.0) interior = upper;
            }
        foreach (var storey in new[] { first, second })
            f.Run("architecture.addSlab", new JsonObject { ["storeyId"] = storey, ["points"] = AnalysisRunTests.Rect(-0.25, -0.25, 14.5, 12.25), ["typeId"] = slabType });
        // The slabs' own weight, so that there are loads to combine.
        f.Run("material.setData", new JsonObject
        {
            ["id"] = f.Model.OfClass(IfcClass.Material).First(m => m.Name == AnalysisRunTests.Concrete).Id,
            ["params"] = new JsonArray(new JsonObject { ["pset"] = "Pset_MaterialCommon", ["name"] = "MassDensity", ["value"] = 2500 }),
        });
        f.Run("analysis.defaultCases", []);
        return (f, interior);
    }

    static readonly IEqualityComparer<double> Close = EqualityComparer<double>.Create((a, b) => Math.Abs(a - b) <= 0.005, _ => 0);

    /// <summary>A column's two used lengths, the shorter first.</summary>
    double[] Used(Fixture f, string column)
    {
        var (_, lengths) = Lengths(f, column);
        return new[] { (double)lengths["y"]!["used"]!, (double)lengths["z"]!["used"]! }.Order().ToArray();
    }

    (JsonObject Member, JsonObject Lengths) Lengths(Fixture f, string column)
    {
        Assert.True((bool)AnalysisRunTests.Run(f)["ok"]!);
        var member = f.Session.Query("analysis.check", new JsonObject { ["id"] = column })!["members"]!.AsArray()[0]!.AsObject();
        var lengths = member["lengths"]!.AsObject();
        output.WriteLine(lengths.ToJsonString());
        return (member, lengths);
    }

    static JsonObject Column(JsonObject member) => One(member, "concrete.column");
    static JsonObject One(JsonObject member, string key) => member["checks"]!.AsArray().Select(x => x!.AsObject()).Single(x => (string?)x["key"] == key);
    static double Value(JsonObject check, string name) => (double)check["values"]!.AsArray().Single(v => (string?)v!["name"] == name)!["value"]!;
}
