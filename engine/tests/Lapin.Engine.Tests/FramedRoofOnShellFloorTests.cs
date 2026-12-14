using System.Text.Json.Nodes;
using Lapin.Analysis.Solver;
using Xunit.Abstractions;

namespace Lapin.Engine.Tests;

/// <summary>
/// Issue #115: the guide's house (12 × 8 m, an inner wall, a floor and a framed gable roof, ro_saxon) with its floor a
/// concrete shell. Its walls stand on the floor, so their feet were left to it, but nothing held the floor (no footing, no
/// Winkler bed): the whole house floated, a mechanism. A part of the structure nothing holds has its walls' feet on the
/// slab held as line supports, as S1 holds them. Then Lapin's default „Reinforced concrete” (no class) gives its slabs and
/// walls the bars' indicative Ecm of C25/30, so the default floor is a shell too, with no fck assumed.
/// </summary>
public class FramedRoofOnShellFloorTests(ITestOutputHelper output)
{
    /// <summary>The guide's house as AnalysisRunTests.The_guides_house_balances_in_every_case builds it, its floor of <paramref name="floor"/> (null: Lapin's default floor type).</summary>
    internal static Fixture House(string? floor)
    {
        var f = LoadCaseTests.F();
        var s = f.Storey;
        (double, double)[] o = [(0, 0), (12, 0), (12, 8), (0, 8)];
        var walls = Enumerable.Range(0, 4).Select(i => f.Wall(o[i].Item1, o[i].Item2, o[(i + 1) % 4].Item1, o[(i + 1) % 4].Item2)).ToList();
        walls.Add(f.Wall(7, 0, 7, 8));
        f.Run("architecture.addDoor", new JsonObject { ["wallId"] = walls[0], ["x"] = 3, ["y"] = 0 });
        f.Run("architecture.addWindow", new JsonObject { ["wallId"] = walls[0], ["x"] = 9.5, ["y"] = 0 });
        f.Run("architecture.addWindow", new JsonObject { ["wallId"] = walls[2], ["x"] = 3.5, ["y"] = 8 });
        f.Run("architecture.addWindow", new JsonObject { ["wallId"] = walls[2], ["x"] = 9.5, ["y"] = 8 });
        f.Run("architecture.addWindow", new JsonObject { ["wallId"] = walls[1], ["x"] = 12, ["y"] = 4 });
        var pts = new JsonArray(o.Select(p => (JsonNode)new JsonArray(p.Item1, p.Item2)).ToArray());
        var slab = new JsonObject { ["storeyId"] = s, ["points"] = pts.DeepClone() };
        if (floor != null)
            slab["typeId"] = (string)f.Run("architecture.createSlabType", new JsonObject
            {
                ["name"] = $"Floor {floor}", ["layers"] = new JsonArray(new JsonObject { ["material"] = floor, ["thickness"] = 0.2, ["core"] = true }),
            })!["id"]!;
        f.Run("architecture.addSlab", slab);
        var roof = (string)f.Run("architecture.addRoof", new JsonObject { ["storeyId"] = s, ["points"] = pts.DeepClone() })!["id"]!;
        f.Run("architecture.roofStyle", new JsonObject { ["id"] = roof, ["style"] = "ro_saxon" });
        foreach (var w in walls) f.Run("element.setParam", new JsonObject { ["id"] = w, ["pset"] = "Pset_WallCommon", ["name"] = "LoadBearing", ["value"] = true });
        f.Run("analysis.defaultCases", []);
        return f;
    }

    [Fact]
    public void A_framed_roof_on_a_concrete_shell_floor_is_no_mechanism()
    {
        var f = House("Concrete C25/30");
        var a = AnalysisRun.Of(f.Session.Reader);
        Assert.Contains(a.Problem.Model.Shells, x => x.Source.Kind == "slab");
        var run = AnalysisRunTests.Run(f);
        output.WriteLine(run["notes"]?.ToJsonString());
        Assert.True((bool)run["ok"]!, run["mechanism"]?.ToJsonString() ?? run.ToJsonString());
        Balanced(run);
        Assert.Contains(run["notes"]!.AsArray(), n => ((string)n!).StartsWith("Shell walls on a slab that nothing modelled holds ("));
        // The walls' feet held where they stand on the slab: the floor's dead load comes down there, the roof's through the walls.
        var g1 = run["cases"]!.AsArray().Single(c => (string?)c!["code"] == "G1")!;
        Assert.True((double)g1["sumLoads"]![2]! < -100);
    }

    static void Balanced(JsonObject run)
    {
        foreach (var c in run["cases"]!.AsArray())
        {
            Assert.True((bool)c!["balanced"]!, c.ToJsonString());
            Assert.Equal(-(double)c["sumLoads"]![2]!, (double)c["sumReactions"]![2]!, 6);
        }
    }

    [Fact]
    public void A_floor_on_a_bed_or_on_footings_keeps_its_walls_feet_free()
    {
        // Something holds the floor (Winkler's bed under it): its walls' feet stay on it, no line support added.
        var f = House("Concrete C25/30");
        var slab = f.Model.OfClass(Lapin.Model.IfcClass.Slab).Single().Id;
        f.Run("analysis.setSupport", new JsonObject { ["ids"] = new JsonArray(slab), ["winkler"] = 20000 });
        var run = AnalysisRunTests.Run(f);
        Assert.True((bool)run["ok"]!, run["mechanism"]?.ToJsonString() ?? run.ToJsonString());
        Assert.DoesNotContain(run["notes"]!.AsArray(), n => ((string)n!).StartsWith("Shell walls on a slab that nothing modelled holds"));
        Assert.Contains(run["notes"]!.AsArray(), n => ((string)n!).Contains("on the ground on Winkler's bed"));
        Balanced(run);
    }

    [Fact]
    public void The_default_floor_of_reinforced_concrete_is_a_shell_with_the_indicative_Ecm_and_no_fck()
    {
        // Lapin's default floor type („Reinforced concrete floor 220”, its material „Reinforced concrete”, no class).
        var f = House(null);
        var a = AnalysisRun.Of(f.Session.Reader);
        var shell = Assert.Single(a.Problem.Problem.Shells.Select(s => s.SourceId).Distinct(), id => a.Problem.Surfaces.Values.Any(x => x.Kind == "slab" && x.SourceId == id));
        Assert.Equal(31e9 / 1000, a.Problem.Problem.Shells.First(s => s.SourceId == shell).E, 1e-3);
        var run = AnalysisRunTests.Run(f);
        Assert.True((bool)run["ok"]!, run["mechanism"]?.ToJsonString() ?? run.ToJsonString());
        Balanced(run);
        var notes = run["notes"]!.AsArray().Select(n => (string)n!).ToList();
        Assert.Contains("Slabs and walls of „Reinforced concrete” (no class named): shells with the indicative Ecm of C25/30 = 31 GPa, ν = 0.2; " +
            "name its class or give its fck in Manage → Materials → Data.", notes);
        Assert.DoesNotContain(notes, n => n.StartsWith("No E for"));
        // No fck assumed: the material's own values stay without one.
        var mat = Lapin.Platform.Analysis.StructuralMaterials.Of(f.Model, f.Model.OfClass(Lapin.Model.IfcClass.Material).Single(m => m.Name == "Reinforced concrete"));
        Assert.Null(mat.Fc);
        Assert.Null(mat.E);
        // The floor has results of its own.
        var res = f.Session.Query("analysis.results", new JsonObject { ["case"] = "G1" })!.AsObject();
        Assert.Contains(res["shells"]!.AsArray(), s => (string?)s!["sourceId"] == shell);
    }

    [Fact]
    public void A_concrete_without_E_says_how_to_give_one()
    {
        var f = House("Concrete");
        var run = AnalysisRunTests.Run(f);
        Assert.Contains(run["notes"]!.AsArray(), n => ((string)n!).StartsWith("No E for ") &&
            ((string)n!).EndsWith(": not shells (as in S1); put its class in the material's name (C25/30) or add Compressive strength or Young's modulus E in Manage → Materials → Data (Add a usual one…)."));
    }
}
