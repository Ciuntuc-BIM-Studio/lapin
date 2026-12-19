using System.Text.Json.Nodes;
using Lapin.Analysis.Seismic;
using Lapin.Analysis.Solver;
using Lapin.Platform.Analysis;

namespace Lapin.Engine.Tests;

/// <summary>
/// A zoned variable case through the design and seismic paths (docs/plan-fem.md §9–§12): its solver sub-cases (caseId:zone)
/// map back to their case by SubCases.Parent, so the ULS durations, the support reactions' permanent factor and the seismic
/// gravity (G + ψ2 Q) read the zones instead of throwing or dropping them.
/// </summary>
public class ZonedDesignTests
{
    // The S1 frame with Q-A zoned L/C/R and a point load in each zone; G1 (its self weight) is the permanent case.
    static (Fixture F, string Q) Zoned()
    {
        var t = AnalysisRunTests.Frame6x4();
        var f = t.F;
        var q = LoadCaseTests.IdOf(f, "Q-A");
        f.Run("analysis.updateCase", new JsonObject { ["id"] = q, ["zoneGroup"] = new JsonArray("L", "C", "R") });
        foreach (var (zone, x) in new[] { ("L", 1.0), ("C", 2.0), ("R", 3.0) })
            f.Run("analysis.addPointLoad", new JsonObject { ["storeyId"] = t.First, ["at"] = new JsonArray(x, 2), ["value"] = 5, ["caseId"] = q, ["zone"] = zone });
        return (f, q);
    }

    [Fact]
    public void A_zoned_case_flows_through_the_uls_durations_the_support_reactions_and_the_seismic_gravity()
    {
        var (f, q) = Zoned();
        var run = AnalysisRun.For(f.Session.Reader);
        // The ULS duration loop maps each sub-case back to its case (no throw) and keeps its five EN 1992-1-1 5.1.3 arrangements.
        var (sets, durations, _, _) = run.UlsTerms();
        Assert.Equal(5, sets.Count(s => s.Key.StartsWith($"uls/{q}")));
        Assert.Equal(sets.Count, durations.Count);
        // The support reactions' permanent factor maps the sub-cases back too.
        var support = run.Problem.Model.Nodes.Select(n => n.Support).OfType<AnalyticalSupport>().First();
        var reactions = run.UlsReactions(support);
        Assert.NotEmpty(reactions);
        // The seismic gravity keeps every loaded zone's sub-case at ψ2 (0.3) instead of dropping them: the three zoned sub-cases
        // appear among its terms (the whole-case occupancy load is a fourth, so no count is fixed).
        f.Run("analysis.setSeismic", new JsonObject { ["ag"] = 0.3, ["tc"] = 0.7, ["q"] = 3 });
        var sr = SeismicRun.Of(f.Session.Reader);
        var ids = sr.Gravity.Select(g => sr.Static.Solution!.Cases[g.Case].Id).ToList();
        Assert.Contains(ids, id => id.EndsWith(":L"));
        Assert.Contains(ids, id => id.EndsWith(":C"));
        Assert.Contains(ids, id => id.EndsWith(":R"));
        // The name names each case once, not once per sub-case.
        Assert.Equal("G1 + 0.3 Q-A", sr.GravityName);
    }
}
