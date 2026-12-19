using System.Text.Json.Nodes;
using Lapin.Analysis;
using Lapin.Analysis.Design;
using Lapin.Architecture;
using Lapin.Drafting;
using Lapin.Platform;
using Lapin.Rebar;
using Lapin.Structure;

namespace Lapin.Engine.Tests;

/// <summary>
/// Steels as more than names (docs/plan-national-packs.md P2, P6; GitHub #170): a rule pack's steel may say the symbol its bars
/// are written with (RB for a plain bar, DB for a deformed one, in one project), its fyk and its ductility class; the concrete
/// checks may take fyk from the bars' steel. Without such a pack nothing changes. The values are examples, not a country's.
/// </summary>
public sealed class SteelPackTests
{
    static Fixture F() => new(new ArchitectureModule(), new StructureModule(), new DraftingModule(), new RebarModule(), new AnalysisModule());

    static JsonObject ThaiLike() => new()
    {
        ["rebar"] = new JsonObject
        {
            ["steels"] = new JsonArray(
                new JsonObject { ["name"] = "SR24", ["symbol"] = "RB", ["fyk"] = 240, ["ductility"] = "plain" },
                new JsonObject { ["name"] = "SD40", ["symbol"] = "DB", ["fyk"] = 390 },
                "B500C"),
            ["defaultSteel"] = "SD40",
        },
        ["notation"] = new JsonObject { ["rebar"] = new JsonObject { ["values"] = new JsonObject { ["count"] = "{count}-", ["step"] = " @ {step}" } } },
    };

    static List<string?> Labels(Fixture f, string view)
    {
        var d = (JsonObject)f.Session.Query("view.drawing", new JsonObject { ["id"] = view })!;
        return ((JsonArray)d["pens"]!).SelectMany(p => (p!["texts"] as JsonArray)?.Select(t => (string?)t!["text"]) ?? []).ToList();
    }

    [Fact]
    public void A_steel_s_own_symbol_writes_its_bars_so_plain_and_deformed_bars_sit_in_one_project()
    {
        var f = F();
        var view = (string)f.Run("view.create", new JsonObject { ["kind"] = "section", ["start"] = new JsonArray(0, 0), ["end"] = new JsonArray(8, 0) })!["id"]!;
        f.Run("rebar.add", new JsonObject { ["viewId"] = view, ["shape"] = "straight", ["at"] = new JsonArray(1, 1), ["params"] = new JsonObject { ["length"] = 2.5 }, ["count"] = 4, ["steel"] = "SR24", ["diameter"] = 0.009 });
        f.Run("rebar.add", new JsonObject { ["viewId"] = view, ["shape"] = "straight", ["at"] = new JsonArray(1, 3), ["params"] = new JsonObject { ["length"] = 3 }, ["count"] = 4, ["steel"] = "SD40", ["diameter"] = 0.016 });
        f.Run("rebar.add", new JsonObject { ["viewId"] = view, ["shape"] = "straight", ["at"] = new JsonArray(1, 5), ["params"] = new JsonObject { ["length"] = 2 }, ["count"] = 2, ["steel"] = "B500C", ["diameter"] = 0.012 });
        // Without a pack: as always.
        var before = Labels(f, view);
        Assert.Contains("4Ø9 L=2500", before);
        Assert.Contains("4Ø16 L=3000", before);

        var pack = (string)f.Run("rules.create", new JsonObject { ["name"] = "Thailand-like (example)", ["def"] = ThaiLike(), ["activate"] = true })!["id"]!;
        var labels = Labels(f, view);
        Assert.Contains("4-RB9 L=2500", labels);
        Assert.Contains("4-DB16 L=3000", labels);
        // A steel the pack gives no symbol keeps the notation's.
        Assert.Contains("2-Ø12 L=2000", labels);

        // The project's own symbol does not override a steel's: the steel's is what tells its bars apart.
        f.Run("notation.set", new JsonObject { ["domain"] = "rebar", ["values"] = new JsonObject { ["symbol"] = "φ" } });
        Assert.Contains("4-RB9 L=2500", Labels(f, view));
        Assert.Contains("2-φ12 L=2000", Labels(f, view));

        // Back to Lapin's pack: exactly as before.
        f.Run("notation.set", new JsonObject { ["domain"] = "rebar", ["reset"] = true });
        f.Run("rules.setActive", new JsonObject { ["id"] = RulePacks.Builtin });
        Assert.Equal(before, Labels(f, view));
        Assert.Empty(RebarSettings.Of(f.Model).SteelSymbols);
        Assert.NotNull(pack);
    }

    [Fact]
    public void Steels_written_as_objects_read_as_names_and_their_info_and_a_pack_of_names_reads_as_before()
    {
        var s = new RebarRuleSection();
        var done = s.Check(ThaiLike()["rebar"]);
        Assert.Equal(["SR24", "SD40", "B500C"], done["steels"]!.AsArray().Select(x => (string)x!));
        Assert.Equal("RB", (string)done["steelInfo"]!["SR24"]!["symbol"]!);
        Assert.Equal(390, (double)done["steelInfo"]!["SD40"]!["fyk"]!);
        Assert.Equal("plain", (string)done["steelInfo"]!["SR24"]!["ductility"]!);
        Assert.Null(done["steelInfo"]!["B500C"]);
        // Read again (the completed section, as the dialog sends it back): the same.
        Assert.True(JsonNode.DeepEquals(done, s.Check(done)));
        // Lapin's and a pack of names: no steelInfo at all.
        Assert.Null(s.Default["steelInfo"]);
        Assert.Null(s.Check(new JsonObject { ["steels"] = new JsonArray("B500B", "B500C") })["steelInfo"]);
        // Refused with why.
        Assert.Throws<CommandException>(() => s.Check(new JsonObject { ["steels"] = new JsonArray(new JsonObject { ["symbol"] = "DB" }) }));
        Assert.Throws<CommandException>(() => s.Check(new JsonObject { ["steels"] = new JsonArray(new JsonObject { ["name"] = "SD40", ["symbol"] = "{d}" }) }));
        Assert.Throws<CommandException>(() => s.Check(new JsonObject { ["steels"] = new JsonArray(new JsonObject { ["name"] = "SD40", ["fyk"] = 4000 }) }));
        Assert.Throws<CommandException>(() => s.Check(new JsonObject { ["steelInfo"] = new JsonObject { ["SD40"] = new JsonObject { ["colour"] = "red" } } }));
        // An office pack over a country's may give only a steel's info; the check of the merged section keeps it.
        var merged = s.Check(new JsonObject { ["steels"] = new JsonArray("SD40"), ["steelInfo"] = new JsonObject { ["SD40"] = new JsonObject { ["symbol"] = "DB" } } });
        Assert.Equal("DB", (string)merged["steelInfo"]!["SD40"]!["symbol"]!);
    }

    [Fact]
    public void The_concrete_checks_may_take_fyk_from_the_bars_steel()
    {
        var f = F();
        double Fyk() => DesignSettings.Fyk(f.Model, DesignSettings.Project(f.Model), 500e6).Fyk;
        // Default: the setting, 500 MPa, as before; the steel's fyk is not read until asked.
        Assert.Equal(500e6, Fyk());
        f.Run("analysis.setDesign", new JsonObject { ["fyk"] = 450e6 });
        Assert.Equal(450e6, Fyk());
        f.Run("analysis.setDesign", new JsonObject { ["fykFrom"] = "steel" });
        // No pack: the project's steel is Lapin's B500C, 500 MPa; PC52 Lapin's 345.
        Assert.Equal(500e6, Fyk());
        f.Run("rebar.setSettings", new JsonObject { ["steel"] = "PC52" });
        Assert.Equal(345e6, Fyk());
        f.Run("rebar.setSettings", new JsonObject { ["steel"] = "SD40" });
        // A steel the rules give no fyk: the project's, said so.
        var (fyk, note) = DesignSettings.Fyk(f.Model, DesignSettings.Project(f.Model), 500e6);
        Assert.Equal(450e6, fyk);
        Assert.Contains("no fyk", note);
        f.Run("rules.create", new JsonObject { ["name"] = "Example", ["def"] = ThaiLike(), ["activate"] = true });
        Assert.Equal(390e6, Fyk());
        Assert.Equal(390e6, (double)f.Session.Query("analysis.designOptions", [])!["steelFyk"]!);
        Assert.Throws<CommandException>(() => f.Run("analysis.setDesign", new JsonObject { ["fykFrom"] = "bar" }));
        f.Run("analysis.setDesign", new JsonObject { ["fykFrom"] = null });
        Assert.Equal(450e6, Fyk());
    }

    [Fact]
    public void The_diameter_template_reads_the_bar_s_steel_so_a_formula_picks_the_symbol_with_no_pack()
    {
        var f = F();
        var view = (string)f.Run("view.create", new JsonObject { ["kind"] = "section", ["start"] = new JsonArray(0, 0), ["end"] = new JsonArray(8, 0) })!["id"]!;
        f.Run("rebar.add", new JsonObject { ["viewId"] = view, ["shape"] = "straight", ["at"] = new JsonArray(1, 1), ["params"] = new JsonObject { ["length"] = 2.5 }, ["count"] = 4, ["steel"] = "SR24", ["diameter"] = 0.009 });
        f.Run("rebar.add", new JsonObject { ["viewId"] = view, ["shape"] = "straight", ["at"] = new JsonArray(1, 3), ["params"] = new JsonObject { ["length"] = 3 }, ["count"] = 4, ["steel"] = "SD40", ["diameter"] = 0.016 });
        var before = Labels(f, view);

        // The steel token is offered with the diameter's.
        var keys = (JsonArray)((JsonArray)f.Session.Query("notation.describe", new JsonObject { ["domain"] = "rebar" })!)[0]!["keys"]!;
        var diameter = keys.First(k => (string?)k!["key"] == "diameter")!;
        Assert.Contains("steel", diameter["tokens"]!.AsArray().Select(t => (string?)t));

        f.Run("notation.set", new JsonObject { ["domain"] = "rebar", ["values"] = new JsonObject { ["diameter"] = "{= if(steel == 'SR24', 'RB', 'DB')}{d}", ["count"] = "{count}-" } });
        var labels = Labels(f, view);
        Assert.Contains("4-RB9 L=2500", labels);
        Assert.Contains("4-DB16 L=3000", labels);
        // A plain token too: the grade written beside the size.
        f.Run("notation.set", new JsonObject { ["domain"] = "rebar", ["values"] = new JsonObject { ["diameter"] = "{symbol}{d} ({steel})" } });
        Assert.Contains("4-Ø16 (SD40) L=3000", Labels(f, view));

        // A pack can carry the same template (data, not code).
        f.Run("notation.set", new JsonObject { ["domain"] = "rebar", ["reset"] = true });
        Assert.Equal(before, Labels(f, view));
        f.Run("rules.create", new JsonObject
        {
            ["name"] = "Example", ["activate"] = true,
            ["def"] = new JsonObject { ["notation"] = new JsonObject { ["rebar"] = new JsonObject { ["values"] = new JsonObject { ["diameter"] = "{= if(steel == 'SR24', 'RB', 'DB')}{d}" } } } },
        });
        Assert.Contains("4RB9 L=2500", Labels(f, view));
        Assert.Contains("4DB16 L=3000", Labels(f, view));
        f.Run("rules.setActive", new JsonObject { ["id"] = RulePacks.Builtin });
        Assert.Equal(before, Labels(f, view));
    }
}
