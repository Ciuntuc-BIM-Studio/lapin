using System.Text.Json.Nodes;
using Lapin.Analysis;
using Lapin.Analysis.Seismic;
using Lapin.Architecture;
using Lapin.Model;
using Lapin.Platform;
using Lapin.Structure;

namespace Lapin.Engine.Tests;

/// <summary>
/// A moving point load (LAPI-104 part 3, docs/plan-fem.md §8): a point load marked moving with a list of user positions emits
/// one generated combination per listed position — never a guessed one — and the existing ULS and SLS envelopes take the
/// governing position.
/// </summary>
public class MovingPointLoadTests
{
    static Fixture F() => LoadCaseTests.F();

    static (Dictionary<string, JsonObject> ByKey, List<string> Keys) Combinations(Fixture f)
    {
        var r = f.Session.Query("analysis.combinations", [])!.AsObject();
        var list = r["combinations"]!.AsArray().Select(c => c!.AsObject()).ToList();
        return (list.ToDictionary(c => (string)c["key"]!), list.Select(c => (string)c["key"]!).ToList());
    }

    static JsonObject Results(Fixture f, JsonObject a) => f.Session.Query("analysis.results", a)!.AsObject();
    static JsonObject Bar(JsonObject results, string sourceId) => results["frames"]!.AsArray().Select(x => x!.AsObject()).Single(x => (string?)x["sourceId"] == sourceId);
    static double Max(JsonObject frame, string quantity) => (double)frame["extremes"]![quantity]!["max"]!;
    static double Min(JsonObject frame, string quantity) => (double)frame["extremes"]![quantity]!["min"]!;

    [Fact]
    public void A_moving_point_load_emits_one_combination_per_listed_position_and_no_more()
    {
        var f = F();
        f.Run("analysis.defaultCases", []);
        var qa = LoadCaseTests.IdOf(f, "Q-A");
        f.Run("analysis.addPointLoad", new JsonObject
        {
            ["storeyId"] = f.Storey, ["at"] = new JsonArray(1, 1), ["value"] = 5, ["caseId"] = qa,
            ["moving"] = true,
            ["positions"] = new JsonArray(new JsonArray(1, 1), new JsonArray(2, 2), new JsonArray(3, 3)),
        });
        var (byKey, keys) = Combinations(f);
        // One ULS combination per listed position, each placing the load at that position, none elsewhere.
        var uls = keys.Where(k => k.StartsWith($"uls/{qa}:position-")).ToList();
        Assert.Equal(3, uls.Count);
        Assert.Equal([$"uls/{qa}:position-0", $"uls/{qa}:position-1", $"uls/{qa}:position-2"], uls.OrderBy(k => k));
        foreach (var k in uls)
        {
            var factor = Assert.Single(byKey[k]["factors"]!.AsArray())!.AsObject();
            Assert.Equal(k["uls/".Length..], (string)factor["caseId"]!);
            Assert.Equal("Q-A", (string)factor["code"]!);
            Assert.Equal(1.5, (double)factor["factor"]!);
        }
        // The SLS arrangements split the same way: the characteristic and frequent ones one per position, the quasi-permanent one
        // with ψ2 0.3 on each position in turn.
        Assert.Equal(3, keys.Count(k => k.StartsWith($"slsc/{qa}:position-")));
        Assert.Equal(3, keys.Count(k => k.StartsWith($"slsf/{qa}:position-")));
        Assert.Equal(3, keys.Count(k => k.StartsWith($"slsq+{qa}:position-")));
        // No guessed position beyond the listed three.
        Assert.DoesNotContain(keys, k => k.StartsWith($"uls/{qa}:position-3") || k.Contains("position-3"));
    }

    [Fact]
    public void A_moving_point_load_without_positions_is_refused()
    {
        var f = F();
        f.Run("analysis.defaultCases", []);
        Assert.Throws<CommandException>(() => f.Run("analysis.addPointLoad", new JsonObject
        {
            ["storeyId"] = f.Storey, ["at"] = new JsonArray(1, 1), ["value"] = 5, ["moving"] = true,
        }));
        // An area or line load ignores the mark: it is not a point action, so nothing is stored.
        f.Run("analysis.addAreaLoad", new JsonObject
        {
            ["storeyId"] = f.Storey, ["points"] = new JsonArray(new JsonArray(0, 0), new JsonArray(1, 0), new JsonArray(1, 1), new JsonArray(0, 1)),
            ["value"] = 1, ["moving"] = true, ["positions"] = new JsonArray(new JsonArray(1, 1)),
        });
        Assert.Null(f.Model.OfClass(UserLoads.AreaClass).Single().Attrs["moving"]);
    }

    [Fact]
    public void The_ULS_envelope_takes_the_governing_moving_position()
    {
        var t = AnalysisRunTests.Frame6x4();
        var f = t.F;
        AnalysisRunTests.NoShells(f);
        // No self weight: the shears and moments are the point load's alone, so which position governs is plain to read.
        f.Run("material.setData", new JsonObject
        {
            ["id"] = f.Model.OfClass(IfcClass.Material).First(m => m.Name == AnalysisRunTests.Concrete).Id,
            ["params"] = new JsonArray(new JsonObject { ["pset"] = "Pset_MaterialCommon", ["name"] = "MassDensity", ["value"] = 0 }),
        });
        // A simple span: pinned at both ends, so a point load near an end shears it and one at midspan bends it most.
        f.Run("analysis.setReleases", new JsonObject { ["ids"] = new JsonArray(t.Beams[0]), ["i"] = "pinned", ["j"] = "pinned" });
        var qa = LoadCaseTests.IdOf(f, "Q-A");
        // The south beam (0,0)–(6,0) at its axis 2.75 m above the ground storey's level: the point load beside each end and at midspan.
        f.Run("analysis.addPointLoad", new JsonObject
        {
            ["storeyId"] = t.Ground, ["at"] = new JsonArray(3, 0), ["z"] = 2.75, ["value"] = 15, ["caseId"] = qa,
            ["moving"] = true,
            ["positions"] = new JsonArray(new JsonArray(0.35, 0), new JsonArray(3, 0), new JsonArray(5.65, 0)),
        });
        var pos = Enumerable.Range(0, 3)
            .Select(i => Bar(Results(f, new JsonObject { ["combination"] = $"uls/{qa}:position-{i}", ["elementId"] = t.Beams[0] }), t.Beams[0]))
            .ToList();
        var env = Bar(Results(f, new JsonObject { ["envelope"] = "uls", ["elementId"] = t.Beams[0] }), t.Beams[0]);
        // The envelope takes the governing one: its shear and moment are the extremes over the positions, not their average.
        Assert.Equal(pos.Max(p => Max(p, "Vy")), Max(env, "Vy"), 4);
        Assert.Equal(pos.Min(p => Min(p, "Vy")), Min(env, "Vy"), 4);
        Assert.Equal(pos.Max(p => Max(p, "Mz")), Max(env, "Mz"), 4);
        // The shear beside a support is governed by the load just beside it: 0.35 m off one end shears that end most, 5.65 m off
        // the other the other end most; the moment is governed by the midspan position.
        Assert.Equal(Min(pos[0], "Vy"), Min(env, "Vy"), 4);
        Assert.Equal(Max(pos[2], "Vy"), Max(env, "Vy"), 4);
        Assert.Equal(Max(pos[1], "Mz"), Max(env, "Mz"), 4);
        Assert.True(Math.Abs(Min(pos[0], "Vy")) > Math.Abs(Min(pos[1], "Vy")) && Math.Abs(Max(pos[2], "Vy")) > Math.Abs(Max(pos[1], "Vy")));
        Assert.True(Max(pos[1], "Mz") > Max(pos[0], "Mz") && Max(pos[1], "Mz") > Max(pos[2], "Mz"));
    }

    [Fact]
    public void A_second_moving_point_load_in_a_case_is_refused()
    {
        var f = F();
        f.Run("analysis.defaultCases", []);
        var qa = LoadCaseTests.IdOf(f, "Q-A");
        f.Run("analysis.addPointLoad", new JsonObject
        {
            ["storeyId"] = f.Storey, ["at"] = new JsonArray(1, 1), ["value"] = 5, ["caseId"] = qa,
            ["moving"] = true, ["positions"] = new JsonArray(new JsonArray(1, 1), new JsonArray(2, 2)),
        });
        // One moving point load per case: its listed positions are that one action's alternatives.
        Assert.Throws<CommandException>(() => f.Run("analysis.addPointLoad", new JsonObject
        {
            ["storeyId"] = f.Storey, ["at"] = new JsonArray(3, 3), ["value"] = 5, ["caseId"] = qa,
            ["moving"] = true, ["positions"] = new JsonArray(new JsonArray(1, 1), new JsonArray(2, 2)),
        }));
        // A non-moving point load in the same case is still allowed.
        f.Run("analysis.addPointLoad", new JsonObject { ["storeyId"] = f.Storey, ["at"] = new JsonArray(3, 3), ["value"] = 5, ["caseId"] = qa });
    }

    [Fact]
    public void A_line_or_area_load_with_a_moving_mark_is_not_treated_as_moving()
    {
        // Read treats Moving only for point actions: a line or area entity that carries the mark (as a script or update could
        // leave it) stays one plain case instead of being placed as a point load at the first position.
        var e = new Entity("a1", UserLoads.AreaClass, "Area", new JsonObject
        {
            ["caseId"] = "Q-A", ["value"] = 1, ["moving"] = true, ["positions"] = new JsonArray(new JsonArray(1, 1)),
            ["points"] = new JsonArray(new JsonArray(0, 0), new JsonArray(1, 0), new JsonArray(1, 1), new JsonArray(0, 1)),
        });
        var l = UserLoads.Read(e);
        Assert.NotNull(l);
        Assert.False(l!.Moving);
        Assert.Empty(l.Positions);
    }

    [Fact]
    public void A_moving_point_load_does_not_crash_the_design_check()
    {
        var t = AnalysisRunTests.Frame6x4();
        var f = t.F;
        AnalysisRunTests.NoShells(f);
        f.Run("material.setData", new JsonObject
        {
            ["id"] = f.Model.OfClass(IfcClass.Material).First(m => m.Name == AnalysisRunTests.Concrete).Id,
            ["params"] = new JsonArray(new JsonObject { ["pset"] = "Pset_MaterialCommon", ["name"] = "MassDensity", ["value"] = 0 }),
        });
        f.Run("analysis.setReleases", new JsonObject { ["ids"] = new JsonArray(t.Beams[0]), ["i"] = "pinned", ["j"] = "pinned" });
        var qa = LoadCaseTests.IdOf(f, "Q-A");
        f.Run("analysis.addPointLoad", new JsonObject
        {
            ["storeyId"] = t.Ground, ["at"] = new JsonArray(3, 0), ["z"] = 2.75, ["value"] = 15, ["caseId"] = qa,
            ["moving"] = true,
            ["positions"] = new JsonArray(new JsonArray(0.35, 0), new JsonArray(3, 0), new JsonArray(5.65, 0)),
        });
        // The design checks resolve the moving sub-case ids to their parent case instead of crashing.
        var check = f.Session.Query("analysis.check", new JsonObject { ["id"] = t.Beams[0] })!.AsObject();
        Assert.NotEmpty(check["members"]!.AsArray());
    }

    [Fact]
    public void A_moving_point_load_counts_its_mass_once_in_the_seismic_combination()
    {
        var t = AnalysisRunTests.Frame6x4();
        var f = t.F;
        AnalysisRunTests.NoShells(f);
        // No self weight: the seismic mass is the moving point load's ψ2 part alone.
        f.Run("material.setData", new JsonObject
        {
            ["id"] = f.Model.OfClass(IfcClass.Material).First(m => m.Name == AnalysisRunTests.Concrete).Id,
            ["params"] = new JsonArray(new JsonObject { ["pset"] = "Pset_MaterialCommon", ["name"] = "MassDensity", ["value"] = 0 }),
        });
        f.Run("analysis.setReleases", new JsonObject { ["ids"] = new JsonArray(t.Beams[0]), ["i"] = "pinned", ["j"] = "pinned" });
        var qa = LoadCaseTests.IdOf(f, "Q-A");
        const double value = 15;
        f.Run("analysis.addPointLoad", new JsonObject
        {
            ["storeyId"] = t.Ground, ["at"] = new JsonArray(3, 0), ["z"] = 2.75, ["value"] = value, ["caseId"] = qa,
            ["moving"] = true,
            ["positions"] = new JsonArray(new JsonArray(0.35, 0), new JsonArray(3, 0), new JsonArray(5.65, 0)),
        });
        f.Run("analysis.setSeismic", new JsonObject { ["ag"] = 0.30, ["tc"] = 0.7, ["q"] = 3 });
        var modal = f.Session.Query("analysis.modal", [])!.AsObject();
        // ψ2 of the live load is 0.3: its mass counts once, not once per listed position.
        Assert.Equal(0.3 * value / Spectrum.G, (double)modal["totalMass"]![0]! + (double)modal["supportMass"]!, 4);
    }
}
