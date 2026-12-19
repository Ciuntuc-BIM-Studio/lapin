using System.Text.Json.Nodes;
using Lapin.Analysis;
using Lapin.Platform;

namespace Lapin.Engine.Tests;

/// <summary>
/// Spain's combination factors as a set of their own beside <c>en</c> and <c>cr0</c> (the Código Técnico de la Edificación's, issue
/// #120), chosen apart from the concrete NDP profile. Each expected value is typed from the Documento Básico SE, Seguridad
/// Estructural (December 2019 text), <b>Table 4.1</b> for the partial factors (SE-10) and <b>Table 4.2</b> for the ψ (SE-11), and
/// the combinations are worked by hand from them, never read back from the code under test. The Código Estructural's application
/// guide for concrete buildings (March 2025, revised October 2025) reprints both as its Tables 1.6.4.a and 1.6.3.a; its Table 1.6.3.a
/// has two misprints against the DB SE (ψ1 of category B 0.7 for 0.5, and ψ2 of snow above 1000 m 0.5 for 0.2), so the DB SE wins.
/// </summary>
public class SpainCombinationFactorsTests
{
    /// <summary>G1, G2, Q-A, S and W each holding 1 kN/m² on a square metre, as <c>CombinationSettingsTests</c> makes them.</summary>
    static (Fixture F, Dictionary<string, string> Id) Loaded(params string[] codes)
    {
        var f = LoadCaseTests.F();
        f.Run("analysis.defaultCases", []);
        var ids = new[] { "G1", "G2", "Q-A", "S", "W" }.ToDictionary(c => c, c => LoadCaseTests.IdOf(f, c));
        foreach (var code in codes.Length == 0 ? ids.Keys.ToArray() : codes)
            Load(f, ids[code]);
        return (f, ids);
    }

    static void Load(Fixture f, string caseId) =>
        f.Run("analysis.addAreaLoad", new JsonObject { ["storeyId"] = f.Storey, ["points"] = AnalysisRunTests.Rect(0, 0, 1, 1), ["value"] = 1, ["caseId"] = caseId });

    static JsonObject Q(Fixture f) => f.Session.Query("analysis.combinations", [])!.AsObject();
    static Dictionary<string, JsonObject> ByKey(Fixture f) => Q(f)["combinations"]!.AsArray().Select(c => c!.AsObject()).ToDictionary(c => (string)c["key"]!);
    static string Name(Fixture f, string key) => (string)ByKey(f)[key]["name"]!;
    static JsonObject Options(Fixture f, JsonObject a) { f.Run("analysis.setCombinationOptions", a); return Q(f)["options"]!.AsObject(); }
    static JsonObject Set(Fixture f, string name) => Q(f)["options"]!["sets"]![name]!.AsObject();
    static double[] Psi(JsonObject set, string category) => new[] { "0", "1", "2" }.Select(k => (double)set["psi"]![category]![k]!).ToArray();

    /// <summary>A permanent case of a kind (earth or water), holding 1 kN/m² on the square metre.</summary>
    static string KindCase(Fixture f, string name, string kind)
    {
        var id = (string)f.Run("analysis.addCase", new JsonObject { ["name"] = name, ["actionType"] = "PERMANENT_G", ["category"] = kind })!["id"]!;
        Load(f, id);
        return id;
    }

    [Fact]
    public void The_es_set_is_chosen_by_name_like_en_and_cr0_and_stored_as_the_name_alone()
    {
        var f = LoadCaseTests.F();
        Assert.Equal("en", (string?)Q(f)["options"]!["set"]);
        var o = Options(f, new JsonObject { ["set"] = "es" });
        Assert.Equal("es", (string)o["set"]!);
        // Only the name is stored: a project saved before the set existed has nothing and reads en, as it did.
        Assert.Equal("""{"set":"es"}""", Spatial.Project(f.Model)!.Attrs[CombinationSettings.Key]!.ToJsonString());
        Assert.True((bool)o["sets"]!["es"]!["builtin"]!);
        Assert.Equal("CTE DB SE (Spain)", (string)o["sets"]!["es"]!["label"]!);
        // The others stay offered beside it, and a name that is no set is still refused, now saying es is one.
        Assert.Contains("en", o["sets"]!.AsObject().Select(x => x.Key));
        Assert.Contains("cr0", o["sets"]!.AsObject().Select(x => x.Key));
        var e = Assert.Throws<CommandException>(() => f.Run("analysis.setCombinationOptions", new JsonObject { ["set"] = "bs" }));
        Assert.Contains("es", e.Message.Split([' ', ',', '.']));
        // One undo step takes it back, and null goes back to en with nothing stored.
        f.Session.Undo();
        Assert.Equal("en", (string)Q(f)["options"]!["set"]!);
        Options(f, new JsonObject { ["set"] = "es" });
        Options(f, new JsonObject { ["set"] = null });
        Assert.Null(Spatial.Project(f.Model)!.Attrs[CombinationSettings.Key]);
    }

    [Fact]
    public void Table_4_1_gives_the_partial_factors_of_the_permanent_and_variable_actions()
    {
        var f = LoadCaseTests.F();
        var o = Options(f, new JsonObject { ["set"] = "es" });
        // Self weight and weight of the ground: 1.35 unfavourable, 0.80 favourable. Variable: 1.50 unfavourable (and 0 favourable,
        // which is that no variable action is in a combination the permanent ones are favourable in, but the one that lifts).
        Assert.Equal(1.35, (double)o["gammaGSup"]!);
        Assert.Equal(0.80, (double)o["gammaGInf"]!);
        Assert.Equal(1.50, (double)o["gammaQ"]!);
        // Earth pressure 1.35 / 0.70 and water pressure 1.20 / 0.90.
        var kinds = Set(f, "es")["permanentKinds"]!;
        Assert.Equal(1.35, (double)kinds["earth"]!["unfavourable"]!);
        Assert.Equal(0.70, (double)kinds["earth"]!["favourable"]!);
        Assert.Equal(1.20, (double)kinds["water"]!["unfavourable"]!);
        Assert.Equal(0.90, (double)kinds["water"]!["favourable"]!);
        Assert.Equal(2, kinds.AsObject().Count);
        // One expression, EN's 6.10, with no 6.10a and 6.10b: the Código Estructural (Anejo 18, Apéndice A.1) asks for it in buildings.
        Assert.Equal("6.10", (string)o["expression"]!);
    }

    [Theory]
    // The table's rows are the Código Técnico's categories of use (DB SE-AE Table 3.1): A residential; B administrative; C public; D commercial;
    // E traffic and parking of light vehicles under 30 kN, which Lapin's F is; G roofs reached only for maintenance, Lapin's H
    // (its F, walkable roofs, takes the values of the use they are reached from, note 1).
    [InlineData("A", 0.7, 0.5, 0.3)]
    [InlineData("A-stairs", 0.7, 0.5, 0.3)]
    [InlineData("A-balcony", 0.7, 0.5, 0.3)]
    [InlineData("B", 0.7, 0.5, 0.3)]
    [InlineData("C1", 0.7, 0.7, 0.6)]
    [InlineData("C2", 0.7, 0.7, 0.6)]
    [InlineData("C3", 0.7, 0.7, 0.6)]
    [InlineData("C4", 0.7, 0.7, 0.6)]
    [InlineData("C5", 0.7, 0.7, 0.6)]
    [InlineData("D1", 0.7, 0.7, 0.6)]
    [InlineData("D2", 0.7, 0.7, 0.6)]
    [InlineData("F", 0.7, 0.7, 0.6)]
    [InlineData("H", 0.0, 0.0, 0.0)]
    // Snow for altitudes up to 1000 m (above it the table has 0.7, 0.5, 0.2) and wind.
    [InlineData("snow", 0.5, 0.2, 0.0)]
    [InlineData("wind", 0.6, 0.5, 0.0)]
    public void Table_4_2_gives_psi_by_category(string category, double psi0, double psi1, double psi2)
    {
        var f = LoadCaseTests.F();
        Options(f, new JsonObject { ["set"] = "es" });
        Assert.Equal([psi0, psi1, psi2], Psi(Set(f, "es"), category));
    }

    [Fact]
    public void Where_the_table_has_no_row_for_a_category_the_set_keeps_the_recommended_psi()
    {
        // Storage (E1) and vehicles of 30 to 160 kN (G) are in EN 1990 Table A1.1 but not in the table, which also gives
        // temperature and variable actions of the ground, categories Lapin does not have: those rows are not carried.
        var f = LoadCaseTests.F();
        Options(f, new JsonObject { ["set"] = "es" });
        foreach (var k in new[] { "E1", "G" })
            Assert.Equal(Psi(Set(f, "en"), k), Psi(Set(f, "es"), k));
    }

    [Fact]
    public void The_combinations_of_a_project_under_es_are_worked_from_the_tables_factors()
    {
        var (f, id) = Loaded();
        Options(f, new JsonObject { ["set"] = "es" });
        // ULS: 1.35 G + 1.5 Q1 + 1.5 ψ0 Qi. Snow ψ0 0.5 gives 0.75, wind ψ0 0.6 gives 0.9, Q-A ψ0 0.7 gives 1.05.
        Assert.Equal("1.35 G1 + 1.35 G2 + 1.5 Q-A + 0.75 S + 0.9 W", Name(f, $"uls/{id["Q-A"]}"));
        Assert.Equal("1.35 G1 + 1.35 G2 + 1.05 Q-A + 0.75 S + 1.5 W", Name(f, $"uls/{id["W"]}"));
        Assert.Equal("1.35 G1 + 1.35 G2", Name(f, "uls/permanent"));
        // The wind that lifts: the permanent actions favourable, 0.80, and only the variable action that lifts, at 1.50.
        Assert.Equal("0.8 G1 + 0.8 G2 + 1.5 W", Name(f, "uls/wind-uplift"));
        // Serviceability: characteristic with ψ0, frequent with ψ1 of the lead and ψ2 of the others, quasi-permanent with ψ2.
        // Wind's ψ1 is 0.5 here (EN's recommended is 0.2); snow's ψ2 and wind's ψ2 are 0, so they leave the frequent and quasi ones.
        Assert.Equal("G1 + G2 + Q-A + 0.5 S + 0.6 W", Name(f, $"slsc/{id["Q-A"]}"));
        Assert.Equal("G1 + G2 + 0.3 Q-A + 0.5 W", Name(f, $"slsf/{id["W"]}"));
        Assert.Equal("G1 + G2 + 0.3 Q-A + 0.2 S", Name(f, $"slsf/{id["S"]}"));
        Assert.Equal("G1 + G2 + 0.3 Q-A", Name(f, "slsq"));
        var notes = Q(f)["notes"]!.AsArray().Select(n => (string)n!).ToList();
        Assert.Contains(notes, n => n.StartsWith("Indicative: CTE DB SE (Spain), its Tables 4.1 and 4.2"));
        // The same project under en: the same factors but the favourable γG and wind's ψ1 (the two the DB SE changes).
        Options(f, new JsonObject { ["set"] = "en" });
        Assert.Equal("G1 + G2 + 0.3 Q-A + 0.2 W", Name(f, $"slsf/{id["W"]}"));
        Assert.Equal("G1 + G2 + 1.5 W", Name(f, "uls/wind-uplift"));
    }

    [Fact]
    public void Earth_and_water_pressure_cases_take_the_tables_own_factors_and_the_other_permanent_cases_theirs()
    {
        var (f, id) = Loaded("G1", "Q-A", "W");
        Options(f, new JsonObject { ["set"] = "es" });
        var (earth, water) = (KindCase(f, "Earth pressure", "earth"), KindCase(f, "Water pressure", "water"));
        var codes = LoadCaseTests.Cases(f)["cases"]!.AsArray().ToDictionary(c => (string)c!["id"]!, c => (string)c!["code"]!);
        Assert.Equal(["G3", "G4"], new[] { codes[earth], codes[water] });
        // Unfavourable: self weight 1.35, earth 1.35, water 1.20; the lead Q-A 1.5 and the wind at 1.5 × 0.6.
        Assert.Equal("1.35 G1 + 1.35 G3 + 1.2 G4 + 1.5 Q-A + 0.9 W", Name(f, $"uls/{id["Q-A"]}"));
        Assert.Equal("1.35 G1 + 1.35 G3 + 1.2 G4", Name(f, "uls/permanent"));
        // Favourable (the wind's uplift): self weight 0.80, earth 0.70, water 0.90.
        Assert.Equal("0.8 G1 + 0.7 G3 + 0.9 G4 + 1.5 W", Name(f, "uls/wind-uplift"));
        // Serviceability takes every action at its characteristic value.
        Assert.Equal("G1 + G3 + G4 + Q-A + 0.6 W", Name(f, $"slsc/{id["Q-A"]}"));
        Assert.Contains(Q(f)["notes"]!.AsArray(), n => (string?)n == "„G3” is earth pressure: γ 1.35 unfavourable and 0.7 favourable (CTE DB SE (Spain)).");
        Assert.Contains(Q(f)["notes"]!.AsArray(), n => (string?)n == "„G4” is water pressure: γ 1.2 unfavourable and 0.9 favourable (CTE DB SE (Spain)).");
        // The project's own γG,sup and γG,inf are for the cases that take the set's γG; the pressures keep the table's.
        Options(f, new JsonObject { ["gammaGSup"] = 1.5, ["gammaGInf"] = 0.9 });
        Assert.Equal("1.5 G1 + 1.35 G3 + 1.2 G4 + 1.5 Q-A + 0.9 W", Name(f, $"uls/{id["Q-A"]}"));
        Assert.Equal("0.9 G1 + 0.7 G3 + 0.9 G4 + 1.5 W", Name(f, "uls/wind-uplift"));
    }

    [Fact]
    public void A_set_with_no_factors_of_its_own_for_a_pressure_gives_it_gamma_G_and_says_so()
    {
        var (f, id) = Loaded("G1", "Q-A", "W");
        KindCase(f, "Earth pressure", "earth");
        // en holds none for earth and water: every permanent case, the earth pressure too, takes γG,sup 1.35 and γG,inf 1.0.
        Assert.Equal("1.35 G1 + 1.35 G3 + 1.5 Q-A + 0.9 W", Name(f, $"uls/{id["Q-A"]}"));
        Assert.Equal("G1 + G3 + 1.5 W", Name(f, "uls/wind-uplift"));
        Assert.Contains(Q(f)["notes"]!.AsArray(), n => (string?)n == "„G3” is earth pressure and EN 1990 Annex A1, recommended values gives it no factors of its own: it takes γG.");
        // Nothing of it in what en and cr0 give a rule pack or a client: their sets hold no such kinds.
        Assert.Null(Set(f, "en")["permanentKinds"]);
        Assert.Null(Set(f, "cr0")["permanentKinds"]);
    }

    [Fact]
    public void A_permanent_case_may_be_earth_or_water_and_a_variable_one_a_category_of_use_snow_or_wind()
    {
        var f = LoadCaseTests.F();
        var g = (string)f.Run("analysis.addCase", new JsonObject { ["name"] = "Retained soil", ["actionType"] = "PERMANENT_G", ["category"] = "earth" })!["id"]!;
        Assert.Equal("earth", (string?)LoadCaseTests.Cases(f)["cases"]!.AsArray().Single(c => (string?)c!["id"] == g)!["category"]);
        Assert.Throws<CommandException>(() => f.Run("analysis.addCase", new JsonObject { ["name"] = "X", ["actionType"] = "PERMANENT_G", ["category"] = "snow" }));
        Assert.Throws<CommandException>(() => f.Run("analysis.addCase", new JsonObject { ["name"] = "X", ["actionType"] = "VARIABLE_Q", ["category"] = "water" }));
        // A permanent case that is no kind keeps being a case of none, and null takes the kind away again.
        f.Run("analysis.updateCase", new JsonObject { ["id"] = g, ["category"] = "water" });
        Assert.Equal("water", (string?)LoadCaseTests.Cases(f)["cases"]!.AsArray().Single(c => (string?)c!["id"] == g)!["category"]);
        f.Run("analysis.updateCase", new JsonObject { ["id"] = g, ["category"] = null });
        Assert.Null((string?)LoadCaseTests.Cases(f)["cases"]!.AsArray().Single(c => (string?)c!["id"] == g)!["category"]);
    }

    [Fact]
    public void A_project_that_changes_a_gamma_of_es_gets_the_note_of_its_own_factors_the_interface_translates()
    {
        // The interface matches this exact sentence for the set's label, in every language (review of the pull request).
        var (f, _) = Loaded("G1", "Q-A");
        Options(f, new JsonObject { ["set"] = "es", ["gammaGSup"] = 1.4 });
        Assert.Contains(Q(f)["notes"]!.AsArray(), n => (string?)n == "Indicative: CTE DB SE (Spain), with the project's own factors: γG,sup 1.4, γG,inf 0.8, γQ 1.5.");
    }

    [Fact]
    public void The_inspector_takes_earth_and_water_for_a_permanent_case_as_the_command_does_and_still_refuses_them_for_a_variable_one()
    {
        // The same edit through element.update, which reads the class's registered choices (review of the pull request).
        var f = LoadCaseTests.F();
        var g = (string)f.Run("analysis.addCase", new JsonObject { ["name"] = "Retained soil", ["actionType"] = "PERMANENT_G" })!["id"]!;
        f.Run("element.update", new JsonObject { ["id"] = g, ["attrs"] = new JsonObject { ["category"] = "earth" } });
        Assert.Equal("earth", (string?)LoadCaseTests.Cases(f)["cases"]!.AsArray().Single(c => (string?)c!["id"] == g)!["category"]);
        var q = (string)f.Run("analysis.addCase", new JsonObject { ["name"] = "Offices", ["actionType"] = "VARIABLE_Q", ["category"] = "B" })!["id"]!;
        Assert.Throws<CommandException>(() => f.Run("element.update", new JsonObject { ["id"] = q, ["attrs"] = new JsonObject { ["category"] = "water" } }));
    }

    [Fact]
    public void The_es_set_is_Lapin_s_as_rule_pack_data_and_reads_back_as_it_was_written()
    {
        var d = LoadRuleSection.Instance.Default;
        var es = d["sets"]!["es"]!;
        Assert.Equal(0.80, (double)es["gammaGInf"]!);
        Assert.Equal(1.35, (double)es["permanentKinds"]!["earth"]!["unfavourable"]!);
        Assert.True(JsonNode.DeepEquals(d, LoadRuleSection.Instance.Check(d)));
        Assert.True(LoadRuleSection.CheckSet("es", es).SameValues(CombinationSettings.SetOf("es")));
        // A copy with the earth pressure changed is no longer Lapin's set of that name.
        var changed = es.DeepClone().AsObject();
        changed["permanentKinds"]!["earth"]!["favourable"] = 0.6;
        Assert.False(LoadRuleSection.CheckSet("es", changed).SameValues(CombinationSettings.SetOf("es")));
    }

    [Fact]
    public void A_rule_pack_may_give_a_set_its_own_factors_for_the_pressures_and_a_wrong_one_is_refused_with_why()
    {
        var s = LoadRuleSection.Instance;
        JsonObject One(JsonObject kinds) => new() { ["sets"] = new JsonObject { ["mine"] = new JsonObject { ["permanentKinds"] = kinds } } };
        var ok = s.Check(One(new JsonObject { ["earth"] = new JsonObject { ["unfavourable"] = 1.4, ["favourable"] = 0.6 } }));
        Assert.Equal(1.4, (double)ok["sets"]!["mine"]!["permanentKinds"]!["earth"]!["unfavourable"]!);
        // Water not given by a set that has no kinds of its own: none.
        Assert.Null(ok["sets"]!["mine"]!["permanentKinds"]!["water"]);
        Assert.Throws<CommandException>(() => s.Check(One(new JsonObject { ["earth"] = new JsonObject { ["unfavourable"] = 0.9, ["favourable"] = 0.6 } })));
        Assert.Throws<CommandException>(() => s.Check(One(new JsonObject { ["earth"] = new JsonObject { ["unfavourable"] = 1.4, ["favourable"] = 1.6 } })));
        Assert.Throws<CommandException>(() => s.Check(One(new JsonObject { ["earth"] = new JsonObject { ["unfavourable"] = 1.4 } })));
        Assert.Throws<CommandException>(() => s.Check(One(new JsonObject { ["snow"] = new JsonObject { ["unfavourable"] = 1.4, ["favourable"] = 0.6 } })));
        // Es from a pack that gives only the earth keeps Lapin's water.
        var es = s.Check(new JsonObject { ["sets"] = new JsonObject { ["es"] = new JsonObject { ["permanentKinds"] = new JsonObject { ["earth"] = new JsonObject { ["unfavourable"] = 1.4, ["favourable"] = 0.6 } } } } });
        Assert.Equal(1.4, (double)es["sets"]!["es"]!["permanentKinds"]!["earth"]!["unfavourable"]!);
        Assert.Equal(1.20, (double)es["sets"]!["es"]!["permanentKinds"]!["water"]!["unfavourable"]!);
    }

    [Fact]
    public void A_rule_pack_gives_no_pressure_factors_to_a_set_whose_generator_reads_none()
    {
        var s = LoadRuleSection.Instance;
        var kinds = new JsonObject { ["earth"] = new JsonObject { ["unfavourable"] = 1.4, ["favourable"] = 0.6 } };
        JsonObject Pack(string set, JsonObject body) => new() { ["sets"] = new JsonObject { [set] = body } };
        // asce7 without a list takes its own formulas and a listed set its factors as written: neither reads a kind, so one is refused, with why.
        var asce = Assert.Throws<CommandException>(() => s.CheckGiven(Pack("asce7", new JsonObject { ["permanentKinds"] = kinds.DeepClone() })));
        Assert.Contains("ASCE 7", asce.Message);
        var listed = new JsonObject { ["factors"] = new JsonObject { ["G"] = 1.35, ["Q"] = 1.5 } };
        var withList = Assert.Throws<CommandException>(() => s.CheckGiven(Pack("mine", new JsonObject { ["combinations"] = new JsonArray(listed.DeepClone()), ["permanentKinds"] = kinds.DeepClone() })));
        Assert.Contains("list of combinations", withList.Message);
        // A listed set made from es keeps no kind it would only inherit, so the pack reads back as the generator uses it.
        var fromEs = s.CheckGiven(Pack("es", new JsonObject { ["combinations"] = new JsonArray(listed.DeepClone()) }));
        Assert.Null(fromEs["sets"]!["es"]!["permanentKinds"]);
        // Lapin's own asce7 holds none, as before.
        Assert.Null(LoadRuleSection.Instance.Default["sets"]!["asce7"]!["permanentKinds"]);
        // The refusal is of a pack as it is written: the command that makes one takes the same check.
        var f = LoadCaseTests.F();
        var made = Assert.Throws<CommandException>(() => f.Run("rules.create", new JsonObject { ["name"] = "Mixed", ["def"] = new JsonObject { ["loads"] = Pack("es", new JsonObject { ["combinations"] = new JsonArray(listed.DeepClone()), ["permanentKinds"] = kinds.DeepClone() }) } }));
        Assert.Contains("list of combinations", made.Message);
    }

    [Fact]
    public void Two_packs_that_each_pass_may_be_stacked_with_the_kinds_of_one_under_the_list_of_the_other()
    {
        // The lower pack gives es its earth pressure and an imposed load; the upper gives es a list of combinations. Each is fine alone,
        // and the stack reads them together: the list is used (it reads no kind), and the imposed load is not lost with the loads section.
        var f = LoadCaseTests.F();
        string Make(string name, JsonObject loads) => (string)f.Run("rules.create", new JsonObject { ["name"] = name, ["def"] = new JsonObject { ["loads"] = loads } })!["id"]!;
        var lower = Make("Earth under", new JsonObject
        {
            ["sets"] = new JsonObject { ["es"] = new JsonObject { ["permanentKinds"] = new JsonObject { ["earth"] = new JsonObject { ["unfavourable"] = 1.4, ["favourable"] = 0.6 } } } },
            ["imposed"] = new JsonObject { ["A"] = 9 },
        });
        var upper = Make("List over", new JsonObject
        {
            ["sets"] = new JsonObject { ["es"] = new JsonObject { ["combinations"] = new JsonArray(new JsonObject { ["factors"] = new JsonObject { ["G"] = 1.6, ["Q"] = 1.7 } }) } },
        });
        f.Run("rules.setStack", new JsonObject { ["ids"] = new JsonArray(lower, upper) });

        Assert.Equal(9.0, LoadRuleSection.Imposed(f.Model, "A"));
        var es = LoadRuleSection.Sets(f.Model)["es"];
        Assert.Single(es.Listed);
        Assert.Empty(es.PermanentKinds);
        var shown = RulePacks.Section(f.Model, f.Session.Reader.Services, "loads");
        Assert.Equal(9.0, (double)shown["imposed"]!["A"]!);
    }
}
