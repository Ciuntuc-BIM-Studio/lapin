using System.Text.Json.Nodes;
using Lapin.Analysis;
using Lapin.Analysis.Design;
using Lapin.Model;
using Lapin.Platform;

namespace Lapin.Engine.Tests;

/// <summary>
/// A project's own EN 1992-1-1 NDP profiles as rule-pack data (docs/plan-fem.md §12.13), the user's answer to the best-practice
/// discussion: an office, a client or a national annex registers its values the way loads and climate are registered (decision
/// 869), a project names one (`analysisDesign`'s `concreteNdp`), and those values feed the concrete checks — and so the advisory
/// best practices. Lapin's own pack lists none, so a project without one takes the recommended values and opens unchanged.
/// </summary>
public class NdpRuleSectionTests
{
    static JsonObject Profiles(params JsonObject[] profiles) => new() { ["profiles"] = new JsonArray(profiles.Select(p => (JsonNode)p).ToArray()) };

    [Fact]
    public void The_section_refuses_a_wrong_profile_with_why_and_keeps_the_values_it_reads()
    {
        var s = NdpRuleSection.Instance;
        Assert.True(JsonNode.DeepEquals(s.Default, s.Check(null)));
        Assert.True(JsonNode.DeepEquals(s.Default, s.Check(new JsonObject())));
        Assert.True(JsonNode.DeepEquals(s.Default, s.Check(Profiles())));
        JsonObject One(JsonObject profile) => Profiles(profile);
        // Lapin's own name cannot be redefined; a name is needed once; a value must be one Lapin reads and within its bounds.
        Assert.Contains("stays as it is", Assert.Throws<CommandException>(() => s.Check(One(new JsonObject { ["name"] = "recommended" }))).Message);
        Assert.Throws<CommandException>(() => s.Check(One(new JsonObject { ["name"] = " " })));
        Assert.Throws<CommandException>(() => s.Check(One(new JsonObject { ["name"] = new string('x', 41) })));
        Assert.Throws<CommandException>(() => s.Check(Profiles(new JsonObject { ["name"] = "es" }, new JsonObject { ["name"] = "ES" })));
        Assert.Throws<CommandException>(() => s.Check(One(new JsonObject { ["name"] = "es", ["values"] = new JsonObject { ["span"] = 0.95 } })));
        Assert.Throws<CommandException>(() => s.Check(One(new JsonObject { ["name"] = "es", ["values"] = new JsonObject { ["leverArmMax"] = 1.2 } })));
        Assert.Throws<CommandException>(() => s.Check(One(new JsonObject { ["name"] = "es", ["values"] = new JsonObject { ["gammaC"] = 0.5 } })));
        Assert.Throws<CommandException>(() => s.Check(One(new JsonObject { ["name"] = "es", ["label"] = new string('x', 81) })));
        Assert.Throws<CommandException>(() => s.Check(new JsonObject { ["profiles"] = new JsonObject() }));

        // Its label and values kept as given; reading it twice gives the same section.
        var one = s.Check(One(new JsonObject { ["name"] = " es ", ["label"] = " Spain (Código Estructural) ", ["values"] = new JsonObject { ["crdc"] = 0.12, ["leverArmMax"] = 0.95 } }));
        Assert.Equal("es", (string)one["profiles"]![0]!["name"]!);
        Assert.Equal("Spain (Código Estructural)", (string)one["profiles"]![0]!["label"]!);
        Assert.Equal(0.12, (double)one["profiles"]![0]!["values"]!["crdc"]!, 9);
        Assert.True(JsonNode.DeepEquals(one, s.Check(one)));

        // Through the command: refused with why, the pack unchanged.
        var f = LoadCaseTests.F();
        var pack = (string)f.Run("rules.create", new JsonObject { ["from"] = RulePacks.Builtin, ["name"] = "Mine", ["activate"] = true })!["id"]!;
        var e = Assert.Throws<CommandException>(() => f.Run("rules.update", new JsonObject { ["id"] = pack, ["section"] = "concreteNdps", ["values"] = One(new JsonObject { ["name"] = "es", ["values"] = new JsonObject { ["leverArmMax"] = 1.2 } }) }));
        Assert.Contains("between 0.5 and 1", e.Message);
    }

    [Fact]
    public void Lapin_s_pack_lists_no_profile_and_a_project_without_one_takes_the_recommended_values()
    {
        var f = LoadCaseTests.F();
        var options = f.Session.Query("analysis.designOptions", [])!.AsObject();
        Assert.Equal(ConcreteNdp.Names, options["concreteNdp"]!.AsArray().Select(n => (string)n!).ToArray());
        Assert.Equal(ConcreteNdp.RecommendedName, (string)options["defaults"]![ConcreteNdp.Key]!);
        // A pack of the project's, without profiles: the same names, the recommended profile.
        f.Run("rules.create", new JsonObject { ["from"] = RulePacks.Builtin, ["name"] = "Mine", ["activate"] = true });
        Assert.Equal(ConcreteNdp.Names, f.Session.Query("analysis.designOptions", [])!["concreteNdp"]!.AsArray().Select(n => (string)n!).ToArray());
        Assert.Same(ConcreteNdp.RecommendedProfile, ConcreteNdp.Of(f.Session.Reader.Model, null));
        Assert.Same(ConcreteNdp.RecommendedProfile, ConcreteNdp.Of(f.Session.Reader.Model, "no such annex"));
    }

    [Fact]
    public void A_profile_of_the_project_s_own_is_a_name_it_may_choose_and_supplies_the_concrete_checks()
    {
        var t = AnalysisRunTests.Frame6x4();
        var f = t.F;
        var pack = (string)f.Run("rules.create", new JsonObject { ["from"] = RulePacks.Builtin, ["name"] = "Office", ["activate"] = true })!["id"]!;
        // Not listed yet: a project cannot name it.
        Assert.Throws<CommandException>(() => f.Run("analysis.setDesign", new JsonObject { [ConcreteNdp.Key] = "es" }));
        // The recommended profile's span/depth limit (Table 7.4N's K = 1.0), for the comparison.
        var limitBefore = DeflectionLimit(f, t.Beams[0]);
        f.Run("rules.update", new JsonObject
        {
            ["id"] = pack,
            ["section"] = "concreteNdps",
            ["values"] = Profiles(new JsonObject
            {
                ["name"] = "es", ["label"] = "Spain (office)",
                ["values"] = new JsonObject { ["kSimple"] = 1.3, ["leverArmMax"] = 0.95 },
            }),
        });
        // Listed, so a project may name it, and the checks take its label and its arm.
        var options = f.Session.Query("analysis.designOptions", [])!.AsObject();
        Assert.Contains("es", options["concreteNdp"]!.AsArray().Select(n => (string)n!));
        f.Run("analysis.setDesign", new JsonObject { [ConcreteNdp.Key] = "es" });
        var checks = f.Session.Query("analysis.checks", [])!.AsObject();
        Assert.Contains(checks["notes"]!.AsArray(), n => ((string)n!).Contains("Spain (office)"));
        // The profile's K = 1.3 is what the span/depth check takes now: its limit is a third higher.
        // The check's values are rounded to four places, so the third is the honest one.
        Assert.Equal(1.3, DeflectionLimit(f, t.Beams[0]) / limitBefore, 3);
        // And a best practice of z ≤ 0.95 d now passes: the profile caps what the practice reads.
        f.Run("rules.update", new JsonObject
        {
            ["id"] = pack, ["section"] = "bestPractices",
            ["values"] = new JsonObject { ["items"] = new JsonArray(new JsonObject { ["key"] = "concrete.leverArm", ["limit"] = 0.95 }) },
        });
        var withPractice = f.Session.Query("analysis.checks", [])!.AsObject();
        Assert.NotEmpty(withPractice["bestPractices"]!.AsArray());
        Assert.All(withPractice["bestPractices"]!.AsArray(), r => Assert.True((bool)r!["ok"]!));
        // A project's own profile of the recommended name would be Lapin's own: refused as data.
        Assert.Throws<CommandException>(() => f.Run("rules.update", new JsonObject
        {
            ["id"] = pack, ["section"] = "concreteNdps",
            ["values"] = Profiles(new JsonObject { ["name"] = ConcreteNdp.RecommendedName }),
        }));
    }

    [Fact]
    public void A_value_that_is_not_text_and_a_pair_of_angles_the_wrong_way_round_are_refused_with_why()
    {
        var s = NdpRuleSection.Instance;
        JsonObject One(JsonObject profile) => Profiles(profile);
        // A number where the name goes: refused as a rule pack's row is, never as an unhandled conversion (the pack's load keeps a
        // good pack when a command refuses it, so the refusal must be the one it catches).
        var e = Assert.Throws<CommandException>(() => s.Check(One(new JsonObject { ["name"] = 7 })));
        Assert.Contains("1 to 40 characters", e.Message);
        // Each bound is right but the pair is not: no strut angle is left to take.
        var pair = Assert.Throws<CommandException>(() => s.Check(One(new JsonObject
        {
            ["name"] = "es", ["values"] = new JsonObject { ["cotThetaMin"] = 2.0, ["cotThetaMax"] = 1.5 },
        })));
        Assert.Contains("the least cot θ (2) is above the largest (1.5)", pair.Message);
        // The right way round is read as given.
        var ok = s.Check(One(new JsonObject { ["name"] = "es", ["values"] = new JsonObject { ["cotThetaMin"] = 1.0, ["cotThetaMax"] = 2.5 } }));
        Assert.Equal(1.0, (double)ok["profiles"]![0]!["values"]!["cotThetaMin"]!, 9);
    }

    [Fact]
    public void A_profile_written_by_hand_that_does_not_read_leaves_the_checks_working_and_the_run_says_which_name_it_could_not_take()
    {
        var t = AnalysisRunTests.Frame6x4();
        var f = t.F;
        var pack = (string)f.Run("rules.create", new JsonObject { ["from"] = RulePacks.Builtin, ["name"] = "Office", ["activate"] = true })!["id"]!;
        f.Run("rules.update", new JsonObject
        {
            ["id"] = pack, ["section"] = "concreteNdps",
            ["values"] = Profiles(new JsonObject { ["name"] = "es", ["values"] = new JsonObject { ["leverArmMax"] = 0.95 } }),
        });
        f.Run("analysis.setDesign", new JsonObject { [ConcreteNdp.Key] = "es" });
        // The pack's file edited by hand: a profile without a name. No command would store it, but a project may carry it.
        f.Session.Edit("by hand", e =>
        {
            var p = e.Model.Get(pack)!;
            var a = p.CloneAttrs();
            a["def"] = new JsonObject { ["concreteNdps"] = new JsonObject { ["profiles"] = new JsonArray(new JsonObject { ["values"] = new JsonObject { ["leverArmMax"] = 0.95 } }) } };
            e.Replace(p.With(attrs: a));
        });
        // The names are the code's again, and the queries answer instead of failing.
        Assert.Equal(ConcreteNdp.Names, ConcreteNdp.NamesFor(f.Session.Reader.Model));
        var options = f.Session.Query("analysis.designOptions", [])!.AsObject();
        Assert.Equal(ConcreteNdp.Names, options["concreteNdp"]!.AsArray().Select(n => (string)n!).ToArray());
        var checks = f.Session.Query("analysis.checks", [])!.AsObject();
        Assert.NotEmpty(checks["members"]!.AsArray());
        // And the run says the profile it keeps is not one the rules in use list: the recommended values are taken.
        Assert.Contains(checks["notes"]!.AsArray(), n => ((string)n!).Contains("„es”, which the rules in use do not list"));
        Assert.Same(ConcreteNdp.RecommendedProfile, ConcreteNdp.Of(f.Session.Reader.Model, "es"));
    }

    /// <summary>The span/depth limit (L/d) a beam's deflection check took.</summary>
    static double DeflectionLimit(Fixture f, string id)
    {
        var d = f.Session.Query("analysis.check", new JsonObject { ["id"] = id })!.AsObject();
        var check = d["members"]!.AsArray().Select(m => m!.AsObject())
            .SelectMany(m => m["checks"]!.AsArray().Select(c => c!.AsObject()))
            .First(c => (string)c["key"]! == "concrete.deflection");
        return check["values"]!.AsArray().Select(v => v!.AsObject()).First(v => (string)v["name"]! == "limit")["value"]!.GetValue<double>();
    }
}
