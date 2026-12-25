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
        Assert.Throws<CommandException>(() => s.Check(Profiles(new JsonObject { ["name"] = "office" }, new JsonObject { ["name"] = "OFFICE" })));
        Assert.Throws<CommandException>(() => s.Check(One(new JsonObject { ["name"] = "office", ["values"] = new JsonObject { ["span"] = 0.95 } })));
        Assert.Throws<CommandException>(() => s.Check(One(new JsonObject { ["name"] = "office", ["values"] = new JsonObject { ["leverArmMax"] = 1.2 } })));
        Assert.Throws<CommandException>(() => s.Check(One(new JsonObject { ["name"] = "office", ["values"] = new JsonObject { ["gammaC"] = 0.5 } })));
        Assert.Throws<CommandException>(() => s.Check(One(new JsonObject { ["name"] = "office", ["label"] = new string('x', 81) })));
        Assert.Throws<CommandException>(() => s.Check(new JsonObject { ["profiles"] = new JsonObject() }));

        // Its label and values kept as given; reading it twice gives the same section.
        var one = s.Check(One(new JsonObject { ["name"] = " office ", ["label"] = " Office practice (client) ", ["values"] = new JsonObject { ["crdc"] = 0.12, ["leverArmMax"] = 0.95 } }));
        Assert.Equal("office", (string)one["profiles"]![0]!["name"]!);
        Assert.Equal("Office practice (client)", (string)one["profiles"]![0]!["label"]!);
        Assert.Equal(0.12, (double)one["profiles"]![0]!["values"]!["crdc"]!, 9);
        Assert.True(JsonNode.DeepEquals(one, s.Check(one)));
        // A profile's own norm and 6.4.5(3)'s coefficient are part of it: kept as given, and the coefficient within bounds.
        var spain = s.Check(One(new JsonObject
        {
            ["name"] = "spain", ["norm"] = "UNE EN 1992-1-1", ["values"] = new JsonObject { ["punchingVRdMax"] = 0.5 },
        }))["profiles"]![0]!;
        Assert.Equal("UNE EN 1992-1-1", (string)spain["norm"]!);
        Assert.Equal(0.5, (double)spain["values"]!["punchingVRdMax"]!, 9);
        Assert.Contains("between 0.2 and 0.8", Assert.Throws<CommandException>(() => s.Check(One(new JsonObject { ["name"] = "spain", ["values"] = new JsonObject { ["punchingVRdMax"] = 0.9 } }))).Message);

        // Through the command: refused with why, the pack unchanged.
        var f = LoadCaseTests.F();
        var pack = (string)f.Run("rules.create", new JsonObject { ["from"] = RulePacks.Builtin, ["name"] = "Mine", ["activate"] = true })!["id"]!;
        var e = Assert.Throws<CommandException>(() => f.Run("rules.update", new JsonObject { ["id"] = pack, ["section"] = "concreteNdps", ["values"] = One(new JsonObject { ["name"] = "office", ["values"] = new JsonObject { ["leverArmMax"] = 1.2 } }) }));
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
    public void A_pack_s_profile_gives_the_ribbed_slab_limits_of_5_3_1_6_and_7_4_2_2_and_the_rest_stay_recommended()
    {
        // Issue #120 (ribbed, waffle and joist floors): the limits that let a ribbed slab be taken as a slab are the profile's, as a
        // national annex or an office may state them, and a profile that names none of them has the clause's own.
        var f = LoadCaseTests.F();
        var pack = (string)f.Run("rules.create", new JsonObject { ["from"] = RulePacks.Builtin, ["name"] = "Office", ["activate"] = true })!["id"]!;
        f.Run("rules.update", new JsonObject
        {
            ["id"] = pack, ["section"] = "concreteNdps",
            ["values"] = Profiles(
                new JsonObject
                {
                    ["name"] = "ribs", ["values"] = new JsonObject
                    {
                        ["ribSpacingMax"] = 1.2, ["ribDepthRatio"] = 3, ["ribFlangeFraction"] = 0.12, ["ribFlangeMin"] = 0.06, ["ribFlangeMinBlocks"] = 0.045,
                        ["ribTransverseRatio"] = 8, ["ribWideFlangeRatio"] = 4, ["ribWideFlangeFactor"] = 0.7,
                    },
                },
                new JsonObject { ["name"] = "plain", ["values"] = new JsonObject { ["crdc"] = 0.12 } }),
        });
        var p = ConcreteNdp.Of(f.Session.Reader.Model, "ribs");
        Assert.Equal(1.2, p.RibSpacingMax, 9);
        Assert.Equal(3, p.RibDepthRatio, 9);
        Assert.Equal(0.12, p.RibFlangeFraction, 9);
        Assert.Equal(0.06, p.RibFlangeMin, 9);
        Assert.Equal(0.045, p.RibFlangeMinBlocks, 9);
        Assert.Equal(8, p.RibTransverseRatio, 9);
        Assert.Equal(4, p.RibWideFlangeRatio, 9);
        Assert.Equal(0.7, p.RibWideFlangeFactor, 9);
        var plain = ConcreteNdp.Of(f.Session.Reader.Model, "plain");
        Assert.Equal(ConcreteNdp.RecommendedProfile.RibSpacingMax, plain.RibSpacingMax);
        Assert.Equal(ConcreteNdp.RecommendedProfile.RibWideFlangeFactor, plain.RibWideFlangeFactor);
        // Each is bounded: a factor over 1 would raise the span/depth limit past the clause's own.
        var e = Assert.Throws<CommandException>(() => f.Run("rules.update", new JsonObject
        {
            ["id"] = pack, ["section"] = "concreteNdps",
            ["values"] = Profiles(new JsonObject { ["name"] = "ribs", ["values"] = new JsonObject { ["ribWideFlangeFactor"] = 1.3 } }),
        }));
        Assert.Contains("between 0.5 and 1", e.Message);
        Assert.Throws<CommandException>(() => f.Run("rules.update", new JsonObject
        {
            ["id"] = pack, ["section"] = "concreteNdps",
            ["values"] = Profiles(new JsonObject { ["name"] = "ribs", ["values"] = new JsonObject { ["ribSpacingMax"] = 9 } }),
        }));
    }

    [Fact]
    public void A_pack_s_profile_gives_the_ceiling_and_the_exponent_of_7_4_2_s_steel_stress_factor_and_the_rest_stay_recommended()
    {
        // Issue #120: F3 = 310/σs has no ceiling in EN 1992-1-1 and the UK annex's is 1.5; Spain's guide takes its root. A profile may state
        // either, and one that names none has the recommended profile's: no ceiling and the whole factor.
        var f = LoadCaseTests.F();
        var pack = (string)f.Run("rules.create", new JsonObject { ["from"] = RulePacks.Builtin, ["name"] = "Office", ["activate"] = true })!["id"]!;
        f.Run("rules.update", new JsonObject
        {
            ["id"] = pack, ["section"] = "concreteNdps",
            ["values"] = Profiles(
                new JsonObject { ["name"] = "uk", ["values"] = new JsonObject { ["steelStressFactorMax"] = 1.5 } },
                new JsonObject { ["name"] = "root", ["values"] = new JsonObject { ["steelStressExponent"] = 0.5 } },
                new JsonObject { ["name"] = "plain", ["values"] = new JsonObject { ["crdc"] = 0.12 } }),
        });
        var uk = ConcreteNdp.Of(f.Session.Reader.Model, "uk");
        Assert.Equal(1.5, uk.SteelStressFactorMax!.Value, 9);
        Assert.Equal(1.0, uk.SteelStressExponent, 9);
        Assert.Equal(1.5, ConcreteDesign.SteelStressFactor(150, uk), 9);
        var root = ConcreteNdp.Of(f.Session.Reader.Model, "root");
        Assert.Null(root.SteelStressFactorMax);
        Assert.Equal(0.5, root.SteelStressExponent, 9);
        var plain = ConcreteNdp.Of(f.Session.Reader.Model, "plain");
        Assert.Null(plain.SteelStressFactorMax);
        Assert.Equal(1.0, plain.SteelStressExponent, 9);
        // Each is bounded: a ceiling under 1 or an exponent over 1 would not be 7.4.2's factor any more.
        Assert.Throws<CommandException>(() => f.Run("rules.update", new JsonObject
        {
            ["id"] = pack, ["section"] = "concreteNdps",
            ["values"] = Profiles(new JsonObject { ["name"] = "uk", ["values"] = new JsonObject { ["steelStressFactorMax"] = 0.9 } }),
        }));
        Assert.Throws<CommandException>(() => f.Run("rules.update", new JsonObject
        {
            ["id"] = pack, ["section"] = "concreteNdps",
            ["values"] = Profiles(new JsonObject { ["name"] = "root", ["values"] = new JsonObject { ["steelStressExponent"] = 1.5 } }),
        }));
    }

    [Fact]
    public void A_profile_of_the_project_s_own_is_a_name_it_may_choose_and_supplies_the_concrete_checks()
    {
        var t = AnalysisRunTests.Frame6x4();
        var f = t.F;
        var pack = (string)f.Run("rules.create", new JsonObject { ["from"] = RulePacks.Builtin, ["name"] = "Office", ["activate"] = true })!["id"]!;
        // Not listed yet: a project cannot name it.
        Assert.Throws<CommandException>(() => f.Run("analysis.setDesign", new JsonObject { [ConcreteNdp.Key] = "office" }));
        // The recommended profile's span/depth system factor (Table 7.4N's K = 1.0), for the comparison.
        Assert.Equal(1.0, DeflectionValue(f, t.Beams[0], "K"), 9);
        // The practice of z ≤ 0.95 d as it reads under the recommended profile: the beams' own arms, above 0.95 d (the baseline
        // the project's profile is then read against, CodeRabbit's nitpick on #186).
        void Practice() => f.Run("rules.update", new JsonObject
        {
            ["id"] = pack, ["section"] = "bestPractices",
            ["values"] = new JsonObject { ["items"] = new JsonArray(new JsonObject { ["key"] = "concrete.leverArm", ["limit"] = 0.95 }) },
        });
        Practice();
        var underRecommended = f.Session.Query("analysis.checks", [])!.AsObject();
        Assert.NotEmpty(underRecommended["bestPractices"]!.AsArray());
        // Under its own weight alone As,min sets every beam's bars, so no arm is read: each row is "not measured", never a Fail
        // (decision 1129; the loaded frame below reads them).
        Assert.All(underRecommended["bestPractices"]!.AsArray(), r => Assert.Null(r!["ok"]));
        Assert.All(underRecommended["bestPractices"]!.AsArray(), r => Assert.Equal("As,min governs", (string)r!["notMeasured"]!));
        f.Run("rules.update", new JsonObject
        {
            ["id"] = pack,
            ["section"] = "concreteNdps",
            ["values"] = Profiles(new JsonObject
            {
                ["name"] = "office", ["label"] = "Office practice",
                ["values"] = new JsonObject
                {
                    ["kSimple"] = 1.3, ["leverArmMax"] = 0.95,
                    ["deflectionLimit"] = 500, ["betaLong"] = 0.5, ["creep"] = 2.5,
                },
            }),
        });
        // Listed, so a project may name it, and the checks take its label and its arm.
        var options = f.Session.Query("analysis.designOptions", [])!.AsObject();
        Assert.Contains("office", options["concreteNdp"]!.AsArray().Select(n => (string)n!));
        f.Run("analysis.setDesign", new JsonObject { [ConcreteNdp.Key] = "office" });
        // The deflection values of 7.4.1(4) and 7.4.3 reach the profile the checks take as well.
        var office = ConcreteNdp.Of(f.Session.Reader.Model, "office");
        Assert.Equal(500, office.DeflectionLimit, 9);
        Assert.Equal(0.5, office.BetaLong, 9);
        Assert.Equal(2.5, office.Creep, 9);
        var checks = f.Session.Query("analysis.checks", [])!.AsObject();
        Assert.Contains(checks["notes"]!.AsArray(), n => ((string)n!).Contains("Office practice"));
        // The profile's K = 1.3 is what the span/depth check takes now. The limit itself also moves with this profile's arm cap, through
        // the steel stress of 7.4.2(2)'s F3, so K is read where the row shows it.
        Assert.Equal(1.3, DeflectionValue(f, t.Beams[0], "K"), 9);
        // Loaded (5 kN/m²), the 6 m beams' bending sets their bars: their arm, capped at 0.95 d by the profile, passes, where the
        // recommended values give 0.9944 and Fail.
        f.Run("analysis.addAreaLoad", new JsonObject { ["storeyId"] = t.First, ["points"] = AnalysisRunTests.Rect(0, 0, 6, 4), ["value"] = 5 });
        static List<JsonNode> Read(JsonObject c) => c["bestPractices"]!.AsArray().Where(r => r!["value"] is not null).Select(r => r!).ToList();
        var withPractice = Read(f.Session.Query("analysis.checks", [])!.AsObject());
        Assert.Equal(2, withPractice.Count);
        Assert.All(withPractice, r => Assert.Equal(0.95, (double)r["value"]!, 4));
        Assert.All(withPractice, r => Assert.True((bool)r["ok"]!));
        f.Run("analysis.setDesign", new JsonObject { [ConcreteNdp.Key] = null });
        var recommendedLoaded = Read(f.Session.Query("analysis.checks", [])!.AsObject());
        Assert.Equal(2, recommendedLoaded.Count);
        Assert.All(recommendedLoaded, r => Assert.Equal(0.9944, (double)r["value"]!, 4));
        Assert.All(recommendedLoaded, r => Assert.False((bool)r["ok"]!));
        // A project's own profile of the recommended name would be Lapin's own: refused as data.
        Assert.Throws<CommandException>(() => f.Run("rules.update", new JsonObject
        {
            ["id"] = pack, ["section"] = "concreteNdps",
            ["values"] = Profiles(new JsonObject { ["name"] = ConcreteNdp.RecommendedName }),
        }));
    }

    /// <summary>
    /// ionuting's request on issue #185: „recommended” stays Lapin's own, with a test that a pack cannot redefine it. One test
    /// over every way a pack arrives — the section checked, a section of an edit, a whole pack edited, a whole pack made, a
    /// <c>.lapinrules</c> file imported — and one a project file carries already written, which no check saw. None of them changes
    /// the profile the design takes or the design itself.
    /// </summary>
    [Fact]
    public void A_pack_can_never_redefine_the_recommended_profile()
    {
        var t = AnalysisRunTests.Frame6x4();
        var f = t.F;
        f.Run("analysis.addAreaLoad", new JsonObject { ["storeyId"] = t.First, ["points"] = AnalysisRunTests.Rect(0, 0, 6, 4), ["value"] = 5 });
        var pack = (string)f.Run("rules.create", new JsonObject { ["from"] = RulePacks.Builtin, ["name"] = "Office", ["activate"] = true })?["id"]!;
        static JsonObject Section(string name) => Profiles(new JsonObject { ["name"] = name, ["values"] = new JsonObject { ["leverArmMax"] = 0.95 } });
        static JsonObject Whole(string name) => new() { ["concreteNdps"] = Section(name) };
        static string[] Arms(JsonObject checks) => checks["bestPractices"]!.AsArray().Select(r => $"{(string)r!["elementId"]!} {r["value"]?.ToJsonString() ?? "n.a."}").ToArray();
        var empty = new JsonObject { ["profiles"] = new JsonArray() };
        void Unchanged() => Assert.True(JsonNode.DeepEquals(empty, (JsonObject)f.Session.Query("rules.get", new JsonObject { ["id"] = pack })!["sections"]!["concreteNdps"]!));
        int Packs() => f.Model.OfClass(RulePacks.Class).Count();

        // The practice of z ≤ 0.95 d as the recommended values read it: the beams' own arms, and the design they give.
        f.Run("rules.update", new JsonObject
        {
            ["id"] = pack, ["section"] = "bestPractices",
            ["values"] = new JsonObject { ["items"] = new JsonArray(new JsonObject { ["key"] = "concrete.leverArm", ["limit"] = 0.95 }) },
        });
        var recommended = Arms(f.Session.Query("analysis.checks", [])!.AsObject());
        Assert.NotEmpty(recommended);

        // The section itself, in every letter case, and with the spaces a user's field may carry.
        foreach (var name in new[] { "recommended", "Recommended", "  RECOMMENDED  " })
            Assert.Contains("stays as it is", Assert.Throws<CommandException>(() => NdpRuleSection.Instance.Check(Section(name))).Message);

        // A section of an edit, a whole pack edited, a whole pack made, a file imported: each refused with why, the pack as it was.
        Assert.Contains("stays as it is", Assert.Throws<CommandException>(() =>
            f.Run("rules.update", new JsonObject { ["id"] = pack, ["section"] = "concreteNdps", ["values"] = Section("recommended") })).Message);
        Unchanged();
        Assert.Contains("stays as it is", Assert.Throws<CommandException>(() =>
            f.Run("rules.update", new JsonObject { ["id"] = pack, ["def"] = Whole("Recommended") })).Message);
        Unchanged();
        var packsBefore = Packs();
        Assert.Contains("stays as it is", Assert.Throws<CommandException>(() =>
            f.Run("rules.create", new JsonObject { ["name"] = "Pirate", ["def"] = Whole("recommended") })).Message);
        Assert.Equal(packsBefore, Packs());
        // A file: one of the project's own, its profile renamed to Lapin's, imported as it is (no merging, so every row is read).
        f.Run("rules.update", new JsonObject { ["id"] = pack, ["section"] = "concreteNdps", ["values"] = Section("office") });
        var file = (string)f.Session.Query("rules.export", new JsonObject { ["id"] = pack })!["text"]!;
        Assert.Contains("\"name\": \"office\"", file);
        Assert.Contains("stays as it is", Assert.Throws<CommandException>(() =>
            f.Run("rules.import", new JsonObject { ["text"] = file.Replace("\"name\": \"office\"", "\"name\": \"recommended\"") })).Message);
        Assert.Equal(packsBefore, Packs());
        f.Run("rules.update", new JsonObject { ["id"] = pack, ["section"] = "concreteNdps", ["values"] = null });

        // A project file that already carries one, which no check saw: it reads as no profile of its own, so the recommended values
        // stand and the design is the one it gave before (NdpRuleSection.Profiles).
        f.Session.Edit("by hand", e =>
        {
            var p = e.Model.Get(pack)!;
            var attrs = p.CloneAttrs();
            var def = (JsonObject)attrs["def"]!.DeepClone();
            def[NdpRuleSection.SectionKey] = new JsonObject
            {
                ["profiles"] = new JsonArray(new JsonObject { ["name"] = "recommended", ["values"] = new JsonObject { ["leverArmMax"] = 0.95 } }),
            };
            attrs["def"] = def;
            e.Replace(p.With(attrs: attrs));
        });
        Assert.Same(ConcreteNdp.RecommendedProfile, ConcreteNdp.Of(f.Model, ConcreteNdp.RecommendedName));
        Assert.Same(ConcreteNdp.RecommendedProfile, ConcreteNdp.Of(f.Model, null));
        Assert.Equal(recommended, Arms(f.Session.Query("analysis.checks", [])!.AsObject()));
    }

    [Fact]
    public void A_profile_may_set_the_least_footing_bar_between_4_and_40_mm_and_the_checks_read_it()
    {
        var s = NdpRuleSection.Instance;
        JsonObject One(JsonObject profile) => Profiles(profile);
        JsonObject Value(double v) => One(new JsonObject { ["name"] = "spain", ["values"] = new JsonObject { ["footingBarMin"] = v } });
        // 9.8.2.1(1): the bound is the bar a footing may take, 4 to 40 mm; a value outside is refused with why.
        Assert.Contains("between 4 and 40", Assert.Throws<CommandException>(() => s.Check(Value(3))).Message);
        Assert.Contains("between 4 and 40", Assert.Throws<CommandException>(() => s.Check(Value(41))).Message);
        Assert.Equal(12, (double)s.Check(Value(12))["profiles"]![0]!["values"]!["footingBarMin"]!, 9);
        // Through a project's pack the profile reads as the recommended one with that bar; one that sets none keeps 8 mm.
        var f = LoadCaseTests.F();
        var pack = (string)f.Run("rules.create", new JsonObject { ["from"] = RulePacks.Builtin, ["name"] = "Mine", ["activate"] = true })!["id"]!;
        f.Run("rules.update", new JsonObject
        {
            ["id"] = pack, ["section"] = "concreteNdps",
            ["values"] = Profiles(
                new JsonObject { ["name"] = "spain", ["values"] = new JsonObject { ["footingBarMin"] = 12 } },
                new JsonObject { ["name"] = "plain" }),
        });
        Assert.Equal(12, ConcreteNdp.Of(f.Session.Reader.Model, "spain").FootingBarMin, 12);
        Assert.Equal(8, ConcreteNdp.Of(f.Session.Reader.Model, "plain").FootingBarMin, 12);
    }

    [Fact]
    public void A_profile_may_set_the_column_steel_cap_and_the_wall_horizontal_share_and_the_checks_read_them()
    {
        // GitHub #120: the values Spain's guide changes (eqs 9.14 and 9.20) are a profile's data, so an office's own may set them.
        var s = NdpRuleSection.Instance;
        JsonObject One(string key, double v) => Profiles(new JsonObject { ["name"] = "office", ["values"] = new JsonObject { [key] = v } });
        foreach (var (key, outside) in new[] { ("columnFycdMax", 100.0), ("wallHorizontalRatioB400", 0.1), ("wallHorizontalRatioB500", 0.1), ("wallHorizontalThicknessMax", 3.0) })
            Assert.Contains("between", Assert.Throws<CommandException>(() => s.Check(One(key, outside))).Message);
        var f = LoadCaseTests.F();
        var pack = (string)f.Run("rules.create", new JsonObject { ["from"] = RulePacks.Builtin, ["name"] = "Mine", ["activate"] = true })!["id"]!;
        f.Run("rules.update", new JsonObject
        {
            ["id"] = pack, ["section"] = "concreteNdps",
            ["values"] = Profiles(
                new JsonObject
                {
                    ["name"] = "office",
                    ["values"] = new JsonObject
                    {
                        ["columnFycdMax"] = 420, ["wallHorizontalRatioB400"] = 0.003, ["wallHorizontalRatioB500"] = 0.0025,
                        ["wallHorizontalThicknessMax"] = 0.2, ["wallHorizontalRatioReduced"] = 0.0015,
                    },
                },
                new JsonObject { ["name"] = "plain" }),
        });
        var office = new ConcreteValues(25e6) { Ndp = ConcreteNdp.Of(f.Session.Reader.Model, "office") };
        // fyd of B500 is 434.8 MPa, over the office's 420; a 250 mm wall counts the 200 mm the office allows.
        Assert.Equal(420e3, ConcreteDesign.ColumnFycd(office), 6);
        Assert.Equal(0.0025 * 0.2, ConcreteDesign.WallHorizontalMin(0.25, office)!.Value, 9);
        Assert.Equal(0.003 * 0.2, ConcreteDesign.WallHorizontalMin(0.25, office with { Fyk = 400e6 })!.Value, 9);
        // Above the upper part's line the office's own reduced share, over the same 200 mm the office counts; below it, the full share.
        Assert.Equal(0.0015 * 0.2, ConcreteDesign.WallHorizontalMinAt(0.25, office, 4.0, 6.0)!.Value, 9);
        Assert.Equal(0.0025 * 0.2, ConcreteDesign.WallHorizontalMinAt(0.25, office, 2.0, 6.0)!.Value, 9);
        // One that sets none keeps the recommended: fyd whole, and no share of its own for a wall.
        var plain = new ConcreteValues(25e6) { Ndp = ConcreteNdp.Of(f.Session.Reader.Model, "plain") };
        Assert.Equal(plain.Fyd, ConcreteDesign.ColumnFycd(plain), 6);
        Assert.Null(ConcreteDesign.WallHorizontalMin(0.25, plain));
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
            ["name"] = "office", ["values"] = new JsonObject { ["cotThetaMin"] = 2.0, ["cotThetaMax"] = 1.5 },
        })));
        Assert.Contains("the least cot θ (2) is above the largest (1.5)", pair.Message);
        // The right way round is read as given.
        var ok = s.Check(One(new JsonObject { ["name"] = "office", ["values"] = new JsonObject { ["cotThetaMin"] = 1.0, ["cotThetaMax"] = 2.5 } }));
        Assert.Equal(1.0, (double)ok["profiles"]![0]!["values"]!["cotThetaMin"]!, 9);
        // The crack-width values of 7.3.4 and Table 7.1N are profile values too, within their bounds.
        var crack = s.Check(One(new JsonObject
        {
            ["name"] = "annex", ["values"] = new JsonObject { ["wmaxXc2"] = 0.3, ["wmaxXs1"] = 0.2, ["k1"] = 0.8, ["k2"] = 0.5, ["k3"] = 3.4, ["k4"] = 0.425, ["kt"] = 0.4 },
        }));
        Assert.Equal(0.2, (double)crack["profiles"]![0]!["values"]!["wmaxXs1"]!, 9);
        Assert.Throws<CommandException>(() => s.Check(One(new JsonObject { ["name"] = "annex", ["values"] = new JsonObject { ["wmaxXc2"] = 2.0 } })));
        Assert.Throws<CommandException>(() => s.Check(One(new JsonObject { ["name"] = "annex", ["values"] = new JsonObject { ["kt"] = 1.0 } })));
        // The deflection values of 7.4.1(4) and 7.4.3 are profile values: L/500, β 0.5 and φ 2.5 read as given, outside their
        // bounds refused, and once a pack carries them the profile the checks take has them.
        var defl = s.Check(One(new JsonObject
        {
            ["name"] = "annex", ["values"] = new JsonObject { ["deflectionLimit"] = 500, ["betaLong"] = 0.5, ["creep"] = 2.5 },
        }));
        var dv = defl["profiles"]![0]!["values"]!;
        Assert.Equal(500, (double)dv["deflectionLimit"]!, 9);
        Assert.Equal(0.5, (double)dv["betaLong"]!, 9);
        Assert.Equal(2.5, (double)dv["creep"]!, 9);
        Assert.Throws<CommandException>(() => s.Check(One(new JsonObject { ["name"] = "annex", ["values"] = new JsonObject { ["deflectionLimit"] = 50 } })));
        Assert.Throws<CommandException>(() => s.Check(One(new JsonObject { ["name"] = "annex", ["values"] = new JsonObject { ["betaLong"] = 1.5 } })));
        Assert.Throws<CommandException>(() => s.Check(One(new JsonObject { ["name"] = "annex", ["values"] = new JsonObject { ["creep"] = -1.0 } })));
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
            ["values"] = Profiles(new JsonObject { ["name"] = "office", ["values"] = new JsonObject { ["leverArmMax"] = 0.95 } }),
        });
        f.Run("analysis.setDesign", new JsonObject { [ConcreteNdp.Key] = "office" });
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
        Assert.Contains(checks["notes"]!.AsArray(), n => ((string)n!).Contains("„office”, which the rules in use do not list"));
        Assert.Same(ConcreteNdp.RecommendedProfile, ConcreteNdp.Of(f.Session.Reader.Model, "office"));
    }

    /// <summary>A value (by its name: "limit", "K", "F3") of a beam's span/depth row.</summary>
    static double DeflectionValue(Fixture f, string id, string name)
    {
        var d = f.Session.Query("analysis.check", new JsonObject { ["id"] = id })!.AsObject();
        var check = d["members"]!.AsArray().Select(m => m!.AsObject())
            .SelectMany(m => m["checks"]!.AsArray().Select(c => c!.AsObject()))
            .First(c => (string)c["key"]! == "concrete.deflection");
        return check["values"]!.AsArray().Select(v => v!.AsObject()).First(v => (string)v["name"]! == name)["value"]!.GetValue<double>();
    }
}
