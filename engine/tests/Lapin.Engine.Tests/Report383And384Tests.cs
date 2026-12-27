using System.Text.Json.Nodes;
using Lapin.Architecture;
using Lapin.Drafting;
using Lapin.Host;
using Lapin.Model;
using Lapin.Platform;
using Lapin.Protocol;
using Lapin.Structure;

namespace Lapin.Engine.Tests;

/// <summary>
/// In-app reports #383 (a column rising through a storey missing from that storey's plan) and #384's command points: a wall
/// type's lintels switched off however a caller says it, a yes/no sent where a command reads a string, a library file by its
/// path, and the catalogue saying what a batch's steps are and the values a string takes.
/// </summary>
public class Report383And384Tests
{
    static Fixture F() => new(new ArchitectureModule(), new StructureModule(), new DraftingModule());

    // ─── #383: a plan's cut through the columns of the storeys under it ───────────────────────

    [Fact]
    public void A_column_rising_through_a_storey_is_cut_by_that_storeys_plan_whatever_its_own_storey()
    {
        var f = F();
        var upper = (string)f.Run("storey.create", new JsonObject { ["name"] = "Level 1", ["elevation"] = 2.82, ["height"] = 3.79 })!["id"]!;
        var tall = (string)f.Run("structure.addColumn", new JsonObject { ["storeyId"] = f.Storey, ["x"] = 2, ["y"] = 3, ["height"] = 6.61 })!["id"]!;
        var low = (string)f.Run("structure.addColumn", new JsonObject { ["storeyId"] = f.Storey, ["x"] = 6, ["y"] = 3, ["height"] = 2.5 })!["id"]!;
        // A wall standing two storeys high too, and one of the ground floor only: a plan shows its own storey's walls (StoreyDisplayTests).
        var wall = (string)f.Run("architecture.addWall", new JsonObject { ["storeyId"] = f.Storey, ["x1"] = 0, ["y1"] = 0, ["x2"] = 5, ["y2"] = 0, ["height"] = 6.61 })!["id"]!;
        var short_ = (string)f.Run("architecture.addWall", new JsonObject { ["storeyId"] = f.Storey, ["x1"] = 0, ["y1"] = 6, ["x2"] = 5, ["y2"] = 6 })!["id"]!;
        HashSet<string> Cut(string view) => Views.Generate(f.Session.Reader, Views.Find(f.Model, view)!).Drawing!.Cuts.Select(c => c.Element).ToHashSet();
        // The intermediate storey's plan cut at 1.00 m (+3.82): the tall column cut, the others not there (the wall shows when the view lists its storey).
        var plan = Cut("plan:" + upper);
        Assert.Contains(tall, plan);
        Assert.DoesNotContain(wall, plan);
        Assert.DoesNotContain(low, plan);
        Assert.DoesNotContain(short_, plan);
        // Looking up (a structural plan of the soffits, as the report's), the same cut.
        var up = (string)f.Run("view.create", new JsonObject { ["kind"] = "plan", ["storeyId"] = upper, ["name"] = "Structure up" })!["id"]!;
        f.Run("view.setRange", new JsonObject { ["id"] = up, ["look"] = "up", ["cutHeight"] = 1.0 });
        Assert.Contains(tall, Cut(up));
        // The ground floor's plan as before: all four.
        var ground = Cut("plan:" + f.Storey);
        foreach (var id in new[] { tall, low, wall, short_ }) Assert.Contains(id, ground);
    }

    // ─── #384 (8): lintels off ───────────────────────────────────────────────────

    [Theory]
    [InlineData("false")]
    [InlineData("\"none\"")]
    [InlineData("[]")]
    [InlineData("{\"enabled\": false}")]
    [InlineData("{\"mode\": \"none\"}")]
    public void A_wall_types_lintels_are_switched_off_however_it_is_said(string lintels)
    {
        var f = F();
        var type = (string)f.Run("architecture.createWallType", new JsonObject
        {
            ["name"] = "Existing masonry",
            ["layers"] = new JsonArray(new JsonObject { ["material"] = "Brick", ["thickness"] = 0.3, ["core"] = true }),
            ["lintels"] = JsonNode.Parse(lintels),
        })!["id"]!;
        Assert.Equal("none", (string?)f.Model.Get(type)!.Attrs["lintels"]!["mode"]);
        f.Run("architecture.updateWallType", new JsonObject { ["id"] = type, ["lintels"] = true });
        Assert.Equal("precast", (string?)f.Model.Get(type)!.Attrs["lintels"]!["mode"]);
        f.Run("architecture.updateWallType", new JsonObject { ["id"] = type, ["lintels"] = JsonNode.Parse(lintels) });
        Assert.Equal("none", (string?)f.Model.Get(type)!.Attrs["lintels"]!["mode"]);
        var e = Assert.Throws<CommandException>(() => f.Run("architecture.updateWallType", new JsonObject { ["id"] = type, ["lintels"] = "steel" }));
        Assert.Contains("none, cast or precast", e.Message);
    }

    // ─── #384 (9): a yes/no where a string is read ───────────────────────────────

    static JsonObject Call(EngineDispatcher d, string method, JsonObject p)
    {
        var (reply, _) = d.Handle(new JsonObject { ["id"] = 1, ["method"] = method, ["params"] = p }.ToJsonString(), Caller.Local);
        return (JsonObject)JsonNode.Parse(BinaryFrame.HeaderText(reply))!;
    }

    [Fact]
    public void A_value_of_another_kind_is_brought_to_the_kind_the_catalogue_says_its_handler_reads()
    {
        var f = F();
        var args = new JsonObject { ["all"] = true, ["activate"] = "true", ["text"] = 12 };
        var brought = CommandCatalogue.Coerce(f.Session, "rules.import", args);
        Assert.Equal("true", (string?)brought["all"]);
        Assert.True((bool)brought["activate"]!);
        Assert.Equal("12", (string?)brought["text"]);
        // The caller's own arguments untouched; nothing to bring, the same object.
        Assert.True((bool)args["all"]!);
        var fine = new JsonObject { ["all"] = "skip" };
        Assert.Same(fine, CommandCatalogue.Coerce(f.Session, "rules.import", fine));
        // A batch's steps too.
        var batch = CommandCatalogue.Coerce(f.Session, "edit.batch", new JsonObject
        {
            ["steps"] = new JsonArray(new JsonObject { ["command"] = "element.moveToStorey", ["args"] = new JsonObject { ["keep"] = false } }),
        });
        Assert.Equal("false", (string?)batch["steps"]![0]!["args"]!["keep"]);
    }

    [Fact]
    public void A_rule_pack_imported_with_all_true_goes_through_the_protocol()
    {
        var f = F();
        var d = new EngineDispatcher(f.Session, PackageFiles.Create());
        var pack = (string)f.Run("rules.create", new JsonObject { ["from"] = RulePacks.Builtin, ["name"] = "Mine" })!["id"]!;
        var text = (string)f.Session.Query("rules.export", new JsonObject { ["id"] = pack })!["text"]!;
        // The report's call: 'True' cannot be converted to 'System.String'.
        var r = Call(d, "doc.execute", new JsonObject { ["command"] = "rules.import", ["args"] = new JsonObject { ["text"] = text, ["all"] = true } });
        Assert.Null(r["error"]);
    }

    // ─── #384 (7): a library file by its path; the catalogue ─────────────────────

    [Fact]
    public void A_library_file_is_imported_by_its_path()
    {
        var f = F();
        var pack = (string)f.Run("rules.create", new JsonObject { ["from"] = RulePacks.Builtin, ["name"] = "From disk" })!["id"]!;
        var text = (string)f.Session.Query("rules.export", new JsonObject { ["id"] = pack })!["text"]!;
        var dir = Directory.CreateTempSubdirectory("lapin-library-path").FullName;
        try
        {
            var path = Path.Combine(dir, "From disk.lapinrules");
            File.WriteAllText(path, text);
            var g = F();
            var preview = g.Session.Query("library.preview", new JsonObject { ["path"] = path })!;
            Assert.Equal("lapinrules", (string?)preview["extension"]);
            var o = g.Run("library.import", new JsonObject { ["path"] = path })!;
            Assert.Equal(RulePacks.FileFormat, (string?)o["format"]);
            Assert.Contains(g.Model.OfClass(RulePacks.Class), e => e.Name == "From disk");
            Assert.Contains("no file", Assert.Throws<CommandException>(() => g.Run("library.import", new JsonObject { ["path"] = Path.Combine(dir, "none.lapinrules") })).Message);
        }
        finally { Directory.Delete(dir, true); }
    }

    [Fact]
    public void The_catalogue_says_a_batchs_steps_and_the_values_a_string_takes()
    {
        var f = F();
        var c = CommandCatalogue.For(f.Session);
        JsonObject Arg(string command, string name) => (JsonObject)((JsonArray)((JsonArray)c["commands"]!).OfType<JsonObject>().Single(x => (string?)x["name"] == command)["args"]!)
            .OfType<JsonObject>().Single(a => (string?)a["name"] == name);
        Assert.Contains("\"command\"", (string)Arg("edit.batch", "steps")["doc"]!);
        var keep = Arg("element.moveToStorey", "keep");
        Assert.Equal(["storey", "world"], ((JsonArray)keep["values"]!).Select(x => (string)x!).Order().ToArray());
        Assert.Equal("storey", (string?)keep["default"]);
        Assert.Contains("precast", (string)Arg("architecture.createWallType", "lintels")["doc"]!);
        Assert.NotNull(Arg("element.delete", "keepHosted")["doc"]);
        Assert.NotNull(Arg("library.import", "path")["doc"]);
    }
}
