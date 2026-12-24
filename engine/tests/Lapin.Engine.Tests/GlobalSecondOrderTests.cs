using System.Text.Json.Nodes;
using Lapin.Analysis;
using Lapin.Architecture.Roofs;
using Lapin.Platform;

namespace Lapin.Engine.Tests;

/// <summary>
/// EN 1992-1-1 5.8.3.3 as the design checks give it (issue #120): in X and in Y, the building's total vertical load FV,Ed against
/// eq. (5.18)'s limit k1 ns/(ns + 1.6) ΣEcd Ic/L², the walls taken from the model. The published numbers are in the JRC's and the
/// CCIP's classes; these tests hold what the check does with a model: a building over the limit, the cases eq. (5.18) does not
/// cover, the buildings it has nothing to say of, and a profile's own values.
/// </summary>
public class GlobalSecondOrderTests
{
    const string Concrete = "Concrete C30/37";   // Ecm 33 GPa (Table 3.1), so Ecd = 33/1.2 = 27.5 GPa

    /// <summary>A building of 3 m storeys: walls 0.2 m thick on each of the storeys asked, a 10 × 8 m slab over each, columns 0.3 m square at the corners on pad footings.</summary>
    static (Fixture F, List<string> Storeys) Building((double X1, double Y1, double X2, double Y2)[] walls, int storeys = 3, int wallsFrom = 0, string wallMaterial = Concrete)
    {
        var f = LoadCaseTests.F();
        var wallType = (string)f.Run("architecture.createWallType", new JsonObject
        {
            ["name"] = "Wall 200", ["layers"] = new JsonArray(new JsonObject { ["material"] = wallMaterial, ["thickness"] = 0.2, ["core"] = true }),
        })!["id"]!;
        var slabType = (string)f.Run("architecture.createSlabType", new JsonObject
        {
            ["name"] = "Floor 200", ["layers"] = new JsonArray(new JsonObject { ["material"] = Concrete, ["thickness"] = 0.2, ["core"] = true }),
        })!["id"]!;
        var column = (string)f.Run("structure.createColumnType", new JsonObject
        {
            ["name"] = "C30x30", ["section"] = new JsonObject { ["kind"] = "rectangle", ["width"] = 0.3, ["depth"] = 0.3 }, ["material"] = Concrete,
        })!["id"]!;
        // The self-weight, which FV,Ed is made of before any imposed load.
        AnalysisRunTests.Density(f, Concrete, 2500);
        foreach (var (x, y) in new[] { (0, 0), (10, 0), (10, 8), (0, 8) })
            f.Run("structure.addPadFooting", new JsonObject { ["storeyId"] = f.Storey, ["x"] = x, ["y"] = y });
        var ids = new List<string> { f.Storey };
        for (var i = 1; i <= storeys; i++)
            ids.Add((string)f.Run("storey.create", new JsonObject { ["name"] = $"Level {i}", ["elevation"] = 3.0 * i, ["height"] = 3.0 })!["id"]!);
        for (var i = 0; i < storeys; i++)
        {
            foreach (var (x, y) in new[] { (0, 0), (10, 0), (10, 8), (0, 8) })
                f.Run("structure.addColumn", new JsonObject { ["storeyId"] = ids[i], ["x"] = x, ["y"] = y, ["typeId"] = column });
            if (i >= wallsFrom)
                foreach (var w in walls)
                    f.Run("architecture.addWall", new JsonObject { ["storeyId"] = ids[i], ["typeId"] = wallType, ["x1"] = w.X1, ["y1"] = w.Y1, ["x2"] = w.X2, ["y2"] = w.Y2, ["height"] = 3.0 });
            f.Run("architecture.addSlab", new JsonObject { ["storeyId"] = ids[i + 1], ["typeId"] = slabType, ["points"] = AnalysisRunTests.Rect(0, 0, 10, 8) });
        }
        f.Run("analysis.defaultCases", []);
        return (f, ids);
    }

    // Two walls 1.2 m long along X and two along Y: in each direction 2 × 0.2 × 1.2³/12 = 0.0576 m⁴ from the walls that run that
    // way and 2 × 1.2 × 0.2³/12 = 0.0016 m⁴ from the two across it, 0.0592 m⁴.
    static readonly (double, double, double, double)[] ShortWalls = [(1, 0, 2.2, 0), (7.8, 8, 9, 8), (0, 1, 0, 2.2), (10, 5.8, 10, 7)];

    static JsonObject Checks(Fixture f) => f.Session.Query("analysis.checks", [])!.AsObject();
    static JsonObject Row(JsonObject checks, string direction) =>
        checks["globalSecondOrder"]!.AsArray().Select(r => r!.AsObject()).Single(r => (string?)r["direction"] == direction);
    static double V(JsonObject row, string name) =>
        (double)row["values"]!.AsArray().Single(v => (string?)v!["name"] == name)!["value"]!;
    static string Notes(JsonObject checks) => string.Join("\n", checks["notes"]!.AsArray().Select(n => (string)n!));

    /// <summary>q kN/m² of imposed load over each of the slabs.</summary>
    static void Imposed(Fixture f, List<string> storeys, double q)
    {
        var qa = (string)f.Session.Query("analysis.loads", [])!["cases"]!.AsArray().First(c => (string?)c!["code"] == "Q-A")!["id"]!;
        foreach (var s in storeys.Skip(1))
            f.Run("analysis.addAreaLoad", new JsonObject { ["storeyId"] = s, ["points"] = AnalysisRunTests.Rect(0, 0, 10, 8), ["value"] = q, ["caseId"] = qa });
    }

    [Fact]
    public void Clause_5_8_3_3_a_building_over_the_limit_is_told_that_second_order_effects_may_not_be_ignored()
    {
        // ns = 3, L = 9 m, ΣEcd Ic = 27.5·10⁶ × 0.0592 = 1.628·10⁶ kN·m²: FV,lim = 0.31 × 3/4.6 × 1.628·10⁶/81 = 4063 kN.
        var (light, _) = Building(ShortWalls);
        var (f, storeys) = Building(ShortWalls);
        Imposed(f, storeys, 15);
        var checks = Checks(f);
        foreach (var direction in new[] { "X", "Y" })
        {
            var row = Row(checks, direction);
            Assert.Equal(3, V(row, "ns"));
            Assert.Equal(9, V(row, "L"), 2);
            Assert.Equal(4063, V(row, "FV,lim"), 4063 * 0.005);
            // FV,Ed is every support's vertical reaction: the imposed load's three slabs add 1.5 × 15 × 80 × 3 = 5400 kN.
            Assert.Equal(5400, V(row, "FV,Ed") - V(Row(Checks(light), direction), "FV,Ed"), 1.0);
            Assert.True((bool)row["done"]!);
            Assert.False((bool)row["ok"]!);
            Assert.Equal(V(row, "FV,Ed") / V(row, "FV,lim"), (double)row["utilisation"]!, 3);
            Assert.Equal("SR EN 1992-1-1 5.8.3.3", (string?)row["clause"]);
        }
        Assert.Contains("5.8.3.3: second-order effects may not be ignored along X and Y", Notes(checks));
        // The same walls under the self-weight alone pass, and the run says nothing of them.
        var passes = Checks(light);
        Assert.True((bool)Row(passes, "X")["ok"]!);
        Assert.DoesNotContain("5.8.3.3", Notes(passes));
    }

    [Fact]
    public void Clause_5_8_3_3_a_direction_without_a_concrete_wall_is_not_verified()
    {
        // Walls along X only: along Y the frames hold the building, whose shear deformations eq. (5.18) does not take.
        var (f, _) = Building([(1, 0, 5, 0), (5, 8, 9, 8)]);
        var checks = Checks(f);
        Assert.True((bool)Row(checks, "X")["done"]!);
        var y = Row(checks, "Y");
        Assert.False((bool)y["done"]!);
        Assert.False((bool)y["ok"]!);
        Assert.Contains("No concrete wall runs along Y from 0 m to 3 m", (string?)y["note"]);
    }

    [Fact]
    public void Clause_5_8_3_3_a_storey_without_walls_is_not_verified()
    {
        // Walls on the two upper storeys over an open ground floor.
        var (f, _) = Building(ShortWalls, wallsFrom: 1);
        var x = Row(Checks(f), "X");
        Assert.False((bool)x["done"]!);
        Assert.Contains("No concrete wall runs along X from 0 m to 3 m", (string?)x["note"]);
    }

    [Fact]
    public void Clause_5_8_3_3_a_pitched_deck_is_no_storey_of_its_own_and_L_reaches_its_ridge()
    {
        // A 30° gable deck of concrete, 16 cm, over walls on two storeys, its wall plate on their top at 6 m: the walls stop at the
        // eaves, so ns = 2. L is to the ridge's mid-plane, 4 m in from the walls: 6 + 4 tan 30° + 0.08/cos 30° = 8.40 m.
        var (f, storeys) = Building(ShortWalls, storeys: 2);
        var roof = (string)f.Run("architecture.addRoof", new JsonObject { ["storeyId"] = storeys[1], ["points"] = AnalysisRunTests.Rect(0, 0, 10, 8) })!["id"]!;
        f.Run("architecture.updateRoof", new JsonObject
        {
            ["id"] = roof,
            ["attrs"] = new JsonObject { ["shape"] = "gable", ["ridgeDirection"] = "x", ["pitch"] = 30, ["structure"] = "none", [RoofCoverings.DeckKey] = Concrete },
        });
        var checks = Checks(f);
        foreach (var direction in new[] { "X", "Y" })
        {
            var row = Row(checks, direction);
            Assert.True((bool)row["done"]!, (string?)row["note"]);
            Assert.Equal(2, V(row, "ns"));
            Assert.Equal(8.40, V(row, "L"), 0.02);
        }
    }

    [Fact]
    public void Clause_5_8_3_3_walls_taken_as_line_supports_are_not_verified()
    {
        var (f, _) = Building(ShortWalls);
        AnalysisRunTests.NoShells(f);
        var x = Row(Checks(f), "X");
        Assert.False((bool)x["done"]!);
        Assert.Contains("analysis.setOptions shells", (string?)x["note"]);
    }

    [Fact]
    public void Clause_5_8_3_3_is_checked_only_for_concrete_walls_under_the_Eurocode()
    {
        // ACI 318 has its own stability index, which Lapin does not compute.
        var (aci, _) = Building(ShortWalls);
        aci.Run("analysis.setDesign", new JsonObject { ["concreteStandard"] = "ACI318-25" });
        Assert.Empty(Checks(aci)["globalSecondOrder"]!.AsArray());
        // A concrete frame has no bracing wall: eq. (5.18) has nothing to say of it, and the run's note on an unbraced frame stands.
        var (frame, _) = Building([]);
        var checks = Checks(frame);
        Assert.Empty(checks["globalSecondOrder"]!.AsArray());
        Assert.Contains("No wall or bracing along X and Y", Notes(checks));
    }

    [Fact]
    public void Clause_5_8_3_3_takes_k1_and_gamma_cE_from_the_project_s_profile()
    {
        var (f, _) = Building(ShortWalls);
        var recommended = V(Row(Checks(f), "X"), "FV,lim");
        var pack = (string)f.Run("rules.create", new JsonObject { ["from"] = RulePacks.Builtin, ["name"] = "Office", ["activate"] = true })!["id"]!;
        f.Run("rules.update", new JsonObject
        {
            ["id"] = pack, ["section"] = "concreteNdps",
            ["values"] = new JsonObject
            {
                ["profiles"] = new JsonArray(new JsonObject { ["name"] = "office", ["values"] = new JsonObject { ["swayK1"] = 0.25, ["swayK2"] = 0.5, ["gammaCE"] = 1.5 } }),
            },
        });
        f.Run("analysis.setDesign", new JsonObject { ["concreteNdp"] = "office" });
        var office = Row(Checks(f), "X");
        Assert.Equal(recommended * (0.25 / 0.31) * (1.2 / 1.5), V(office, "FV,lim"), 0.5);
        Assert.Equal(V(office, "FV,lim") * 2, V(office, "FV,lim uncracked"), 0.5);
    }
}
