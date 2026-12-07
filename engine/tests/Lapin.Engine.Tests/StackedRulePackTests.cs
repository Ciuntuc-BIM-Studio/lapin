using System.Text.Json.Nodes;
using Lapin.Analysis;
using Lapin.Architecture;
using Lapin.Architecture.Stairs;
using Lapin.Drafting;
using Lapin.Platform;
using Lapin.Rebar;
using Lapin.Structure;

namespace Lapin.Engine.Tests;

/// <summary>
/// What a contributor needs to write a national pack (docs/plan-national-packs.md P1, P3, P4; GitHub #161 India, #170 Thailand):
/// packs stacked per project (a base country pack, an office's over it, each value from the topmost pack that has it, and where
/// each comes from), notation presets inside a pack (`4-DB16`), and load combinations listed explicitly in a set (IS 456 Table 18's
/// shape). The values here are made-up examples, not any country's.
/// </summary>
public sealed class StackedRulePackTests
{
    static Fixture F() => new(new ArchitectureModule(), new StructureModule(), new DraftingModule(), new RebarModule(), new AnalysisModule());

    static string Pack(Fixture f, string name, JsonObject def) =>
        (string)f.Run("rules.create", new JsonObject { ["name"] = name, ["def"] = def })!["id"]!;

    static JsonObject Project(Fixture f) => Spatial.Project(f.Model)!.Attrs;

    [Fact]
    public void A_stack_reads_each_value_from_the_topmost_pack_that_has_it_and_says_where_it_comes_from()
    {
        var f = F();
        var country = Pack(f, "Country (example)", new JsonObject
        {
            ["stairs"] = new JsonObject { ["residential"] = new JsonObject { ["riserMax"] = 0.19, ["treadMin"] = 0.25 } },
            ["rebar"] = new JsonObject { ["steels"] = new JsonArray("Fe415", "Fe500"), ["defaultSteel"] = "Fe500" },
        });
        var office = Pack(f, "Office", new JsonObject { ["stairs"] = new JsonObject { ["residential"] = new JsonObject { ["riserMax"] = 0.18 } } });

        // A pack keeps what it was given: the office's says nothing of the tread or of rebar.
        Assert.Null(f.Model.Get(office)!.Attrs["def"]!["rebar"]);
        Assert.Null(f.Model.Get(office)!.Attrs["def"]!["stairs"]!["residential"]!["treadMin"]);

        f.Run("rules.setStack", new JsonObject { ["ids"] = new JsonArray(country, office) });
        Assert.Equal(office, RulePacks.ActiveId(f.Model));
        Assert.Equal(office, (string?)Project(f)["rulePack"]);
        Assert.Equal([country, office], RulePacks.Stack(f.Model));

        var stairs = RulePacks.Section(f.Model, f.Session.Reader.Services, "stairs");
        Assert.Equal(0.18, (double)stairs["residential"]!["riserMax"]!, 9);
        Assert.Equal(0.25, (double)stairs["residential"]!["treadMin"]!, 9);
        Assert.Equal(StairRules.Residential.TreadMax, (double)stairs["residential"]!["treadMax"]!, 9);
        Assert.Equal("Fe500", (string)RulePacks.Section(f.Model, f.Session.Reader.Services, "rebar")["defaultSteel"]!);

        var eff = f.Session.Query("rules.effective", [])!.AsObject();
        Assert.Equal([RulePacks.Builtin, country, office], eff["stack"]!.AsArray().Select(x => (string)x!["id"]!));
        var from = eff["from"]!["stairs"]!;
        Assert.Equal(office, (string)from["residential.riserMax"]!);
        Assert.Equal(country, (string)from["residential.treadMin"]!);
        Assert.Equal(RulePacks.Builtin, (string)from["residential.treadMax"]!);
        Assert.Equal(country, (string)eff["from"]!["rebar"]!["steels"]!);

        // The list says the stack; the check names it.
        var list = f.Session.Query("rules.list", [])!;
        Assert.Equal([country, office], list["stack"]!.AsArray().Select(x => (string)x!));
        Assert.Equal("Country (example) + Office", (string)f.Session.Query("rules.check", [])!["pack"]!);

        // Order matters: the country's on top, its riser wins.
        f.Run("rules.setStack", new JsonObject { ["ids"] = new JsonArray(office, country) });
        Assert.Equal(0.19, (double)RulePacks.Section(f.Model, f.Session.Reader.Services, "stairs")["residential"]!["riserMax"]!, 9);

        // One undo step each; a pack deleted leaves the stack.
        f.Session.Undo();
        Assert.Equal([country, office], RulePacks.Stack(f.Model));
        f.Run("rules.delete", new JsonObject { ["id"] = office });
        Assert.Equal([country], RulePacks.Stack(f.Model));
        Assert.Null(Project(f)["rulePacks"]);
        Assert.Equal(country, (string?)Project(f)["rulePack"]);
    }

    [Fact]
    public void One_pack_is_written_as_before_and_a_build_without_stacks_that_picks_another_pack_wins()
    {
        var f = F();
        var a = Pack(f, "A", new JsonObject { ["stairs"] = new JsonObject { ["residential"] = new JsonObject { ["riserMax"] = 0.19 } } });
        var b = Pack(f, "B", new JsonObject { ["stairs"] = new JsonObject { ["residential"] = new JsonObject { ["riserMax"] = 0.185 } } });
        f.Run("rules.setActive", new JsonObject { ["id"] = a });
        Assert.Null(Project(f)["rulePacks"]);
        Assert.Equal([a], RulePacks.Stack(f.Model));

        f.Run("rules.setStack", new JsonObject { ["ids"] = new JsonArray(a, b) });
        Assert.NotNull(Project(f)["rulePacks"]);
        // An older build knows rulePack only: it sets it to A; the stack is then A alone, as that build chose.
        f.Session.Edit("older build", e => { var p = Spatial.Project(e.Model)!; var at = p.CloneAttrs(); at["rulePack"] = a; e.Replace(p.With(attrs: at)); });
        Assert.Equal([a], RulePacks.Stack(f.Model));

        // Lapin's pack in a stack is always under it, never a member; unknown ids are refused.
        f.Run("rules.setStack", new JsonObject { ["ids"] = new JsonArray(RulePacks.Builtin, b) });
        Assert.Equal([b], RulePacks.Stack(f.Model));
        Assert.Throws<CommandException>(() => f.Run("rules.setStack", new JsonObject { ["ids"] = new JsonArray("nope") }));
        f.Run("rules.setStack", new JsonObject { ["ids"] = new JsonArray() });
        Assert.Equal(RulePacks.Builtin, RulePacks.ActiveId(f.Model));
        Assert.Null(Project(f)["rulePack"]);
    }

    static List<string?> RebarLabels(Fixture f, string view)
    {
        var d = (JsonObject)f.Session.Query("view.drawing", new JsonObject { ["id"] = view })!;
        return ((JsonArray)d["pens"]!).SelectMany(p => (p!["texts"] as JsonArray)?.Select(t => (string?)t!["text"]) ?? []).ToList();
    }

    [Fact]
    public void A_pack_s_notation_sits_under_the_project_s_and_a_project_s_notation_becomes_a_pack_s()
    {
        var f = F();
        var view = (string)f.Run("view.create", new JsonObject { ["kind"] = "section", ["start"] = new JsonArray(0, 0), ["end"] = new JsonArray(8, 0) })!["id"]!;
        f.Run("rebar.add", new JsonObject { ["viewId"] = view, ["shape"] = "straight", ["at"] = new JsonArray(1, 1), ["params"] = new JsonObject { ["length"] = 2.5 }, ["count"] = 4 });
        Assert.Contains("4Ø12 L=2500", RebarLabels(f, view));

        // A Thai-style example (#170): DB for the deformed bar, the count with a dash.
        var thai = Pack(f, "Notation (example)", new JsonObject
        {
            ["notation"] = new JsonObject { ["rebar"] = new JsonObject { ["values"] = new JsonObject { ["symbol"] = "DB", ["count"] = "{count}-" } } },
        });
        f.Run("rules.setActive", new JsonObject { ["id"] = thai });
        Assert.Contains("4-DB12 L=2500", RebarLabels(f, view));
        var described = ((JsonArray)f.Session.Query("notation.describe", new JsonObject { ["domain"] = "rebar" })!).OfType<JsonObject>().Single();
        var symbol = ((JsonArray)described["keys"]!).OfType<JsonObject>().Single(k => (string?)k["key"] == "symbol");
        Assert.Equal("pack", (string?)symbol["from"]);
        Assert.False((bool)symbol["own"]!);

        // The project's own preset and texts go over the pack's.
        f.Run("notation.set", new JsonObject { ["domain"] = "rebar", ["values"] = new JsonObject { ["symbol"] = "RB" } });
        Assert.Contains("4-RB12 L=2500", RebarLabels(f, view));
        f.Run("notation.set", new JsonObject { ["domain"] = "rebar", ["reset"] = true });
        Assert.Contains("4-DB12 L=2500", RebarLabels(f, view));

        // A pack may name one of the domain's presets, its texts over it.
        f.Run("rules.update", new JsonObject { ["id"] = thai, ["section"] = "notation", ["values"] = new JsonObject { ["rebar"] = new JsonObject { ["preset"] = "uk" } } });
        Assert.Contains("4H12 L=2500", RebarLabels(f, view));

        // What the domain cannot read is left out, and the check says so; a malformed section is refused.
        f.Run("rules.update", new JsonObject { ["id"] = thai, ["section"] = "notation", ["values"] = new JsonObject { ["rebar"] = new JsonObject { ["values"] = new JsonObject { ["colour"] = "red", ["symbol"] = "DB" } } } });
        Assert.Contains("4DB12 L=2500", RebarLabels(f, view));
        Assert.Contains(f.Session.Query("rules.check", [])!["findings"]!.AsArray(), x => ((string)x!["message"]!).Contains("colour"));
        Assert.Throws<CommandException>(() => f.Run("rules.update", new JsonObject { ["id"] = thai, ["section"] = "notation", ["values"] = new JsonObject { ["rebar"] = "DB" } }));

        // Settings → Notation into the pack: how an author writes it once and ships it.
        f.Run("notation.set", new JsonObject { ["domain"] = "rebar", ["values"] = new JsonObject { ["symbol"] = "Ø", ["diameter"] = " {d} {symbol}", ["step"] = " @ {step} c/c" } });
        f.Run("rules.notationFromProject", new JsonObject { ["id"] = thai });
        Assert.Equal(" @ {step} c/c", (string)f.Model.Get(thai)!.Attrs["def"]!["notation"]!["rebar"]!["values"]!["step"]!);
        f.Run("notation.set", new JsonObject { ["domain"] = "rebar", ["reset"] = true });
        Assert.Contains("4 12 Ø L=2500", RebarLabels(f, view));

        // Lapin's own pack holds no notation: a project without packs writes what it always did.
        f.Run("rules.setActive", new JsonObject { ["id"] = RulePacks.Builtin });
        Assert.Contains("4Ø12 L=2500", RebarLabels(f, view));
        Assert.True(RebarSettings.Of(f.Model).Notation.IsDefault);
    }

    static (Fixture F, Dictionary<string, string> Id) Loaded(params string[] codes)
    {
        var f = LoadCaseTests.F();
        f.Run("analysis.defaultCases", []);
        var ids = new[] { "G1", "G2", "Q-A", "S", "W" }.ToDictionary(c => c, c => LoadCaseTests.IdOf(f, c));
        foreach (var code in codes)
            f.Run("analysis.addAreaLoad", new JsonObject { ["storeyId"] = f.Storey, ["points"] = AnalysisRunTests.Rect(0, 0, 1, 1), ["value"] = 1, ["caseId"] = ids[code] });
        return (f, ids);
    }

    static JsonObject Combination(string name, double? g, double? q = null, double? w = null, string? kind = null)
    {
        var factors = new JsonObject();
        if (g != null) factors["G"] = g;
        if (q != null) factors["Q"] = q;
        if (w != null) factors["W"] = w;
        var o = new JsonObject { ["name"] = name, ["factors"] = factors };
        if (kind != null) o["kind"] = kind;
        return o;
    }

    /// <summary>IS 456 Table 18's shape (#161), indicative, as a contributor would type it.</summary>
    static JsonArray Table18() =>
    [
        Combination("1.5(DL+LL)", 1.5, 1.5),
        Combination("1.5(DL+WL)", 1.5, w: 1.5),
        Combination("0.9DL+1.5WL", 0.9, w: 1.5),
        Combination("1.2(DL+LL+WL)", 1.2, 1.2, 1.2),
    ];

    [Fact]
    public void A_set_may_list_its_combinations_explicitly_and_EN_s_serviceability_ones_stay_when_it_lists_none()
    {
        var (f, id) = Loaded("G1", "Q-A", "W");
        string Made() => f.Session.Query("analysis.combinations", [])!["combinations"]!.ToJsonString();
        var before = Made();
        var pack = Pack(f, "India loads (example)", new JsonObject
        {
            ["loads"] = new JsonObject { ["sets"] = new JsonObject { ["is456"] = new JsonObject { ["label"] = "IS 456 Table 18 (example)", ["combinations"] = Table18() } } },
        });
        f.Run("rules.setActive", new JsonObject { ["id"] = pack });
        // Lapin's sets are still there, the project's choice unchanged: the same combinations until it picks the new set.
        Assert.Equal(before, Made());
        f.Run("analysis.setCombinationOptions", new JsonObject { ["set"] = "is456" });

        var all = f.Session.Query("analysis.combinations", [])!["combinations"]!.AsArray().OfType<JsonObject>().ToList();
        var names = all.ToDictionary(c => (string)c["key"]!, c => (string)c["name"]!);
        Assert.Equal("1.5(DL+LL): 1.5 G1 + 1.5 Q-A", names["uls/list/1"]);
        Assert.Equal("1.5(DL+WL): 1.5 G1 + 1.5 W", names["uls/list/2"]);
        Assert.Equal("0.9DL+1.5WL: 0.9 G1 + 1.5 W", names["uls/list/3"]);
        Assert.Equal("1.2(DL+LL+WL): 1.2 G1 + 1.2 Q-A + 1.2 W", names["uls/list/4"]);
        // No EN ULS ones (no leading action, no uplift), and EN's serviceability ones from ψ since the list has none.
        Assert.DoesNotContain(names.Keys, k => k == $"uls/{id["Q-A"]}" || k.StartsWith("uls/wind-uplift") || k == "uls/permanent");
        Assert.Contains($"slsc/{id["Q-A"]}", names.Keys);
        Assert.Contains("slsq", names.Keys);
        var notes = f.Session.Query("analysis.combinations", [])!["notes"]!.AsArray().Select(x => (string)x!).ToList();
        Assert.Contains(notes, n => n.Contains("list of 4 combinations"));

        // A list with serviceability ones gives those instead; a group with no case drops out, an identical result is made once.
        f.Run("rules.update", new JsonObject
        {
            ["id"] = pack, ["section"] = "loads",
            ["values"] = new JsonObject { ["sets"] = new JsonObject { ["is456"] = new JsonObject { ["combinations"] = new JsonArray(
                Combination("1.5(DL+LL)", 1.5, 1.5), Combination("1.5(DL+LL) again", 1.5, 1.5), Combination("DL+LL", 1, 1, kind: "sls-characteristic")) } } },
        });
        names = f.Session.Query("analysis.combinations", [])!["combinations"]!.AsArray().OfType<JsonObject>().ToDictionary(c => (string)c["key"]!, c => (string)c["name"]!);
        Assert.Equal(["uls/list/1", "slsc/list/3"], names.Keys.Order().Reverse().ToList());
        Assert.Equal("DL+LL: G1 + Q-A", names["slsc/list/3"]);
    }

    [Fact]
    public void A_listed_combination_is_checked_and_a_pack_with_one_reads_back_from_its_file()
    {
        var bad = new[]
        {
            new JsonArray(Combination("x", 1.5, 1.5, kind: "wsd")),
            new JsonArray(new JsonObject { ["name"] = "x", ["factors"] = new JsonObject { ["E"] = 1.5 } }),
            new JsonArray(new JsonObject { ["name"] = "x", ["factors"] = new JsonObject() }),
            new JsonArray(Combination("x", 4)),
        };
        foreach (var b in bad)
            Assert.Throws<CommandException>(() => LoadRuleSection.CheckSet("is456", new JsonObject { ["combinations"] = b }));
        var set = LoadRuleSection.CheckSet("is456", new JsonObject { ["combinations"] = Table18() });
        Assert.Equal(4, set.Listed.Count);
        Assert.Equal(1.2, set.Listed[3].Of("W"));
        Assert.Equal(0, set.Listed[1].Of("Q"));
        // Lapin's own sets list nothing, so their JSON is as before.
        Assert.Null(LoadRuleSection.ToJson(CombinationSettings.EnSet)["combinations"]);

        var (f, _) = Loaded();
        var pack = Pack(f, "India loads (example)", new JsonObject
        {
            ["country"] = "IN",
            ["loads"] = new JsonObject { ["sets"] = new JsonObject { ["is456"] = new JsonObject { ["combinations"] = Table18() } } },
        });
        f.Run("rules.setActive", new JsonObject { ["id"] = pack });
        var text = (string)f.Session.Query("rules.export", new JsonObject { ["id"] = pack })!["text"]!;
        var (g, _) = Loaded();
        var made = (string)g.Run("rules.import", new JsonObject { ["text"] = text, ["activate"] = true })!["id"]!;
        Assert.True(LoadRuleSection.Sets(g.Model)["is456"].SameValues(LoadRuleSection.Sets(f.Model)["is456"]));
        Assert.Equal(made, RulePacks.ActiveId(g.Model));
    }

    static string Root()
    {
        var d = new DirectoryInfo(AppContext.BaseDirectory);
        while (d != null && !File.Exists(Path.Combine(d.FullName, "engine", "Lapin.slnx"))) d = d.Parent;
        return d?.FullName ?? throw new InvalidOperationException("No repository root above the tests.");
    }

    [Fact]
    public void The_contributors_template_reads_as_a_pack_with_every_section_it_holds()
    {
        // docs/examples/national-pack: the template the reply to #161 and #170 points to; every section of it is read, none refused.
        var f = F();
        var text = File.ReadAllText(Path.Combine(Root(), "docs", "examples", "national-pack", "example-part.lapinrules"));
        var id = (string)f.Run("rules.import", new JsonObject { ["text"] = text, ["activate"] = true })!["id"]!;
        var def = f.Model.Get(id)!.Attrs["def"]!.AsObject();
        Assert.Equal(["stairs", "rebar", "loads", "climate", "accessibility", "notation"], def.Select(x => x.Key));
        Assert.Equal("IN", f.Model.Get(id)!.Str("country"));
        Assert.Equal(5, LoadRuleSection.Sets(f.Model)["example"].Listed.Count);
        Assert.Equal("DB", RebarSettings.Of(f.Model).Notation["symbol"]);
        Assert.Equal("RB", RebarSettings.Of(f.Model).SymbolOf("Example plain bar"));
        Assert.Equal(415, ReinforcingSteels.FykOf(f.Model, "Fe415"));
        Assert.DoesNotContain(f.Session.Query("rules.check", [])!["findings"]!.AsArray(), x => (string?)x!["module"] == "Notation");
    }
}
