using System.Text.Json.Nodes;
using Lapin.Analysis;
using Lapin.Analysis.Design;
using Lapin.Analysis.Solver;
using Lapin.Model;
using Lapin.Platform;

namespace Lapin.Engine.Tests;

/// <summary>
/// A project's best practices (docs/plan-fem.md §12.12): the user asked for "a checklist of project best practices that will pass
/// or fail the check", with Spain's z ≤ 0.95 d as the first one, kept in the project's rule pack as data. They are advisory: the
/// design run reports each against the arm the design used, beside the mandatory checks, and no check, bar or utilisation reads
/// them back (the user's "not mandatory, good to check" and the repository's "extend, never break"). Lapin's own pack lists none.
/// </summary>
public class BestPracticeTests
{
    static JsonObject One(double limit, string key = "concrete.leverArm") => new()
    {
        ["items"] = new JsonArray(new JsonObject { ["key"] = key, ["limit"] = limit }),
    };

    // ─── The section as data ─────────────────────────────────────────────────

    [Fact]
    public void Lapin_s_pack_lists_no_best_practice_and_a_section_left_out_reports_none()
    {
        var s = BestPracticeRuleSection.Instance;
        Assert.Empty(s.Default["items"]!.AsArray());
        Assert.True(JsonNode.DeepEquals(s.Default, s.Check(null)));
        Assert.True(JsonNode.DeepEquals(s.Default, s.Check(new JsonObject())));
        Assert.True(JsonNode.DeepEquals(s.Default, s.Check(new JsonObject { ["items"] = new JsonArray() })));
        // Creating a project's pack copies Lapin's, so it lists none either.
        var f = LoadCaseTests.F();
        var pack = (string)f.Run("rules.create", new JsonObject { ["from"] = RulePacks.Builtin, ["name"] = "Mine", ["activate"] = true })!["id"]!;
        Assert.Equal(0, (int)f.Session.Query("analysis.checks", [])!["bestPracticeRules"]!);
        Assert.Empty(f.Session.Query("analysis.checks", [])!["bestPractices"]!.AsArray());
    }

    [Fact]
    public void The_section_refuses_a_wrong_practice_with_why_and_names_the_one_it_shows()
    {
        var s = BestPracticeRuleSection.Instance;
        JsonObject Items(params JsonObject[] items) => new() { ["items"] = new JsonArray(items.Select(i => (JsonNode)i).ToArray()) };
        // An unknown measure, a missing limit, a limit outside the measure's 0.5–1, the same measure twice, a long label, a
        // wrong shape.
        Assert.Contains("concrete.leverArm", Assert.Throws<CommandException>(() => s.Check(One(0.95, "concrete.span"))).Message);
        Assert.Throws<CommandException>(() => s.Check(Items(new JsonObject { ["key"] = "concrete.leverArm" })));
        Assert.Throws<CommandException>(() => s.Check(One(1.2)));
        Assert.Throws<CommandException>(() => s.Check(One(0.4)));
        Assert.Throws<CommandException>(() => s.Check(Items(new JsonObject { ["key"] = "concrete.leverArm", ["limit"] = 0.95 }, new JsonObject { ["key"] = "concrete.leverArm", ["limit"] = 0.9 })));
        Assert.Throws<CommandException>(() => s.Check(Items(new JsonObject { ["key"] = "concrete.leverArm", ["limit"] = 0.95, ["label"] = new string('x', 81) })));
        Assert.Throws<CommandException>(() => s.Check(Items(new JsonObject { ["key"] = "concrete.leverArm", ["limit"] = "strong" })));
        // A number written as text reads, as everywhere in Lapin's JSON.
        Assert.Equal(0.95, (double)s.Check(Items(new JsonObject { ["key"] = "concrete.leverArm", ["limit"] = "0.95" }))["items"]![0]!["limit"]!, 9);
        Assert.Throws<CommandException>(() => s.Check(new JsonObject { ["items"] = new JsonObject() }));
        Assert.Throws<CommandException>(() => s.Check(new JsonArray()));

        // A label left out takes the measure's name; a source is kept; reading it twice gives the same section.
        var one = s.Check(new JsonObject { ["items"] = new JsonArray(new JsonObject { ["key"] = " concrete.leverArm ", ["limit"] = 0.95, ["source"] = " Office rule, Spain " }) });
        Assert.Equal("concrete.leverArm", (string)one["items"]![0]!["key"]!);
        Assert.Equal("Lever arm z/d", (string)one["items"]![0]!["label"]!);
        Assert.Equal("Office rule, Spain", (string)one["items"]![0]!["source"]!);
        Assert.True(JsonNode.DeepEquals(one, s.Check(one)));

        // Through the command: refused with why, the pack as it was.
        var f = LoadCaseTests.F();
        var pack = (string)f.Run("rules.create", new JsonObject { ["from"] = RulePacks.Builtin, ["name"] = "Mine", ["activate"] = true })!["id"]!;
        var e = Assert.Throws<CommandException>(() => f.Run("rules.update", new JsonObject { ["id"] = pack, ["section"] = "bestPractices", ["values"] = One(1.2) }));
        Assert.Contains("between 0.5 and 1", e.Message);
        Assert.True(JsonNode.DeepEquals(new JsonObject { ["items"] = new JsonArray() }, (JsonObject)f.Session.Query("rules.get", new JsonObject { ["id"] = pack })!["sections"]!["bestPractices"]!));
    }

    // ─── The practice against the design ─────────────────────────────────────

    [Fact]
    public void A_lever_arm_practice_reads_the_z_over_d_the_bending_design_used()
    {
        // The JRC's slab strip, §3.2.1.5 page 66: MEd 18.32 kN·m per metre, d 143 mm, z/d 0.972. A best practice of z ≤ 0.95 d
        // fails on it, as the user's example says, while the same section under 0.98 passes; the rule reads z and changes no
        // steel (the JRC's own 303 mm² stays).
        var c = new ConcreteValues(25e6);
        var member = new ConcreteMember(1, 0.143 + c.Edge, 1, false, c, 1, 1);
        var set = new ForceSet("uls/test", "test",
            Enumerable.Range(0, 21).Select(i => new Section(i / 20.0, 0, 0, 0, 0, 0, 18.32)).ToList(), 1);
        Assert.Equal(0.9724, ConcreteMembers.LeverArmRatio(member, [set])!.Value.Value, 4);

        static BestPracticeRuleSection.Rule Rule(double limit) => new("concrete.leverArm", limit, "Lever arm z/d", "Office rule");
        var measure = new BestPracticeRuleSection.Measure("concrete.leverArm", "slab", "Slab strip", 0.9724, "uls/test", "test");
        var fails = BestPracticeRuleSection.Evaluate([Rule(0.95)], [measure]).Single();
        Assert.False(fails.Ok);
        Assert.Equal(0.9724, fails.Value, 4);
        Assert.Equal("Office rule", fails.Source);
        Assert.True(BestPracticeRuleSection.Evaluate([Rule(0.98)], [measure]).Single().Ok);
        // A practice the model gives no measure for reports nothing (the run's note says so).
        Assert.Empty(BestPracticeRuleSection.Evaluate([new BestPracticeRuleSection.Rule("concrete.leverArm", 0.95, "Lever arm z/d", null)], []));
    }

    [Fact]
    public void A_project_s_practice_passes_or_fails_beside_the_checks_and_leaves_the_design_alone()
    {
        var t = AnalysisRunTests.Frame6x4();
        var f = t.F;
        f.Run("analysis.addAreaLoad", new JsonObject { ["storeyId"] = t.First, ["points"] = AnalysisRunTests.Rect(0, 0, 6, 4), ["value"] = 5 });
        var before = f.Session.Query("analysis.checks", [])!.AsObject();
        Assert.Equal(0, (int)before["bestPracticeRules"]!);
        Assert.Empty(before["bestPractices"]!.AsArray());
        Assert.Empty(before["bestPracticeScope"]!.AsArray());
        var utilisations = Utilisations(before);
        var reinforcement = f.Session.Query("analysis.reinforcement", [])!.ToJsonString();

        var pack = (string)f.Run("rules.create", new JsonObject { ["from"] = RulePacks.Builtin, ["name"] = "Office", ["activate"] = true })!["id"]!;
        void Practice(double limit, string? source = "Office rule") => f.Run("rules.update", new JsonObject
        {
            ["id"] = pack,
            ["section"] = "bestPractices",
            ["values"] = new JsonObject { ["items"] = new JsonArray(new JsonObject { ["key"] = "concrete.leverArm", ["limit"] = limit, ["source"] = source }) },
        });

        // At 0.95 d the lightly loaded beams' arms fail, and only the bars in bending are read: no column.
        Practice(0.95);
        var fail = f.Session.Query("analysis.checks", [])!.AsObject();
        Assert.Equal(1, (int)fail["bestPracticeRules"]!);
        var rows = fail["bestPractices"]!.AsArray().Select(r => r!.AsObject()).ToList();
        Assert.NotEmpty(rows);
        Assert.All(rows, r => Assert.Contains((string)r["elementId"]!, t.Beams));
        Assert.All(rows, r => Assert.DoesNotContain((string)r["elementId"]!, t.Columns));
        Assert.All(rows, r => Assert.InRange((double)r["value"]!, 0.5, 1.0));
        Assert.All(rows, r => Assert.Equal((bool)r["ok"]!, (double)r["value"]! <= 0.95 + 1e-9));
        Assert.Contains(rows, r => !(bool)r["ok"]!);
        Assert.Equal("Office rule", (string)rows[0]["source"]!);

        // At 1.0 d every arm passes (z is never more than d), and neither an utilisation nor a bar moved.
        Practice(1.0);
        var pass = f.Session.Query("analysis.checks", [])!.AsObject();
        Assert.All(pass["bestPractices"]!.AsArray(), r => Assert.True((bool)r!["ok"]!));
        Assert.Equal(utilisations, Utilisations(pass));
        Assert.Equal(reinforcement, f.Session.Query("analysis.reinforcement", [])!.ToJsonString());

        // Whether a row fails or every row passes, the run says what the practice leaves out, so a table of passes is not taken for
        // a verdict on the elements it never reads (issue #185): the columns stand in the model and the slab is over the beams.
        static string ScopeIn(JsonObject checks) => checks["notes"]!.AsArray().Select(n => (string)n!).Single(n => n.Contains("Not measured yet"));
        Assert.Contains("Lever arm z/d is read on concrete beams in bending only", ScopeIn(fail));
        Assert.Contains("Not measured yet: slabs and columns", ScopeIn(pass));
        Assert.Contains("A Pass covers the rows listed and nothing else", ScopeIn(pass));
        var scope = pass["bestPracticeScope"]!.AsArray().Single()!.AsObject();
        Assert.Equal("concrete.leverArm", (string)scope["key"]!);
        Assert.Equal("Lever arm z/d", (string)scope["name"]!);
        Assert.Equal("concrete beams in bending", (string)scope["measured"]!);
        Assert.Equal("slabs and columns", (string)scope["notMeasured"]!);

        // Asked by is the user's own text: a practice given none reports none, and Lapin fills in nothing.
        Practice(1.0, null);
        Assert.All(f.Session.Query("analysis.checks", [])!["bestPractices"]!.AsArray(), r => Assert.Null(r!["source"]));
    }

    /// <summary>Each checked bar's utilisation by the element it belongs to, as the checks report it.</summary>
    static Dictionary<string, double> Utilisations(JsonObject checks) =>
        checks["members"]!.AsArray().GroupBy(m => (string)m!["sourceId"]!).ToDictionary(g => g.Key, g => g.Max(m => (double)m!["utilisation"]!));
}
