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
