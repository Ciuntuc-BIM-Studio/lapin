using System.Text.Json.Nodes;
using Lapin.Architecture;
using Lapin.Drafting;
using Lapin.Graphs;
using Lapin.Host;
using Lapin.Ifc;
using Lapin.Model;
using Lapin.Platform;
using Lapin.Protocol;
using Lapin.Studio;

namespace Lapin.Engine.Tests;

/// <summary>
/// The old names kept for one release after the command triage of 24.12.2026 (<see cref="IModuleRegistry.Alias"/>): each runs as
/// the command or query it forwards to (its arguments renamed where the names differ), the catalogue lists it as deprecated with
/// the name to use, and the graphs' node list leaves it out while a graph naming it still runs.
/// </summary>
public class CommandAliasTests
{
    static Fixture F() => new(new ArchitectureModule(), new DraftingModule(), new StudioModule(), new GraphsModule(), new Lapin.RoofPanels.RoofPanelsModule());
    static JsonArray J(params JsonNode?[] v) => new(v);

    static JsonObject Bracket() => new()
    {
        ["params"] = J(new JsonObject { ["key"] = "W", ["default"] = 0.4 }, new JsonObject { ["key"] = "T", ["default"] = 0.02 }),
        ["bodies"] = J(new JsonObject { ["name"] = "Plate", ["plane"] = "xy", ["points"] = J(J(0, 0), J("W", 0), J("W", 0.1), J(0, 0.1)), ["depth"] = "T" }),
    };

    static JsonObject Reply(EngineDispatcher d, string method, JsonObject p)
    {
        var (reply, _) = d.Handle(new JsonObject { ["id"] = 1, ["method"] = method, ["params"] = p }.ToJsonString(), Caller.Local);
        return JsonNode.Parse(BinaryFrame.HeaderText(reply))!.AsObject();
    }

    [Fact]
    public void The_family_names_run_the_part_commands_placeFamily_s_familyId_as_placePart_s_typeId()
    {
        var f = F();
        var part = (string)f.Run("studio.createFamily", new JsonObject { ["name"] = "Bracket", ["def"] = Bracket() })!["id"]!;
        Assert.Equal(Parts.TypeClass, f.Model.Get(part)!.Class);
        var placed = (string)f.Run("studio.placeFamily", new JsonObject { ["familyId"] = part, ["storeyId"] = f.Storey, ["at"] = J(1, 2) })!["id"]!;
        Assert.Equal(part, Parts.TypeOf(f.Model, f.Model.Get(placed)!)!.Id);
        f.Run("studio.setFamilyValues", new JsonObject { ["ids"] = J(placed), ["values"] = new JsonObject { ["W"] = 0.6 } });
        Assert.Equal(0.6, (double)f.Model.Get(placed)!.Attrs["values"]!["W"]!);
        // The query alias: partPreview's answer.
        var preview = f.Session.Query("studio.familyPreview", new JsonObject { ["id"] = part, ["values"] = new JsonObject { ["W"] = 0.5 } })!.AsObject();
        Assert.True(JsonNode.DeepEquals(f.Session.Query("studio.partPreview", new JsonObject { ["id"] = part, ["values"] = new JsonObject { ["W"] = 0.5 } }), preview));
        Assert.True((bool)preview["ok"]!);
        // The file: written as a part, read back through library.import under its old name.
        var text = (string)f.Session.Query("studio.exportFamily", new JsonObject { ["id"] = part })!["text"]!;
        Assert.Equal("lapinpart", (string?)JsonNode.Parse(text)!["format"]);
        var g = F();
        var copy = (string)g.Run("studio.importFamily", new JsonObject { ["text"] = text })!["id"]!;
        Assert.Equal("Bracket", g.Model.Get(copy)!.Name);
        Assert.Equal("lapinpart", (string?)g.Run("studio.importPart", new JsonObject { ["text"] = text, ["all"] = "both" })!["format"]);
        // One undo step each, under the target's label.
        f.Run("element.delete", new JsonObject { ["ids"] = J(placed) });
        f.Run("studio.deleteFamily", new JsonObject { ["id"] = part });
        Assert.Null(f.Model.Get(part));
        f.Session.Undo();
        Assert.NotNull(f.Model.Get(part));
        Assert.Equal("Delete part", f.Session.Catalog.Command("studio.deleteFamily")!.Label);
    }

    [Fact]
    public void setBeamBlock_is_updateSlabType_s_beamBlock_and_none_is_a_layered_floor_again()
    {
        var f = F();
        var slab = (string)f.Run("architecture.addSlab", new JsonObject { ["storeyId"] = f.Storey, ["points"] = J(J(0, 0), J(5, 0), J(5, 4), J(0, 4)) })!["id"]!;
        var type = f.Model.RelatingOf(slab, IfcClass.RelDefinesByType)!.Id;
        f.Run("architecture.setBeamBlock", new JsonObject { ["id"] = type, ["spec"] = BeamBlockSpec.Default.ToJson() });
        Assert.NotNull(f.Model.Get(type)!.Attrs["beamBlock"]);
        f.Run("architecture.setBeamBlock", new JsonObject { ["id"] = type });
        Assert.Null(f.Model.Get(type)!.Attrs["beamBlock"]);
    }

    [Fact]
    public void duplicateSunshadeType_is_types_duplicate()
    {
        var f = F();
        var shutter = (string)f.Run("architecture.createSunshadeType", new JsonObject { ["kind"] = "shutter", ["spec"] = new JsonObject { ["position"] = "monoblock" } })!["id"]!;
        var copy = (string)f.Run("architecture.duplicateSunshadeType", new JsonObject { ["id"] = shutter, ["name"] = "Shutter B" })!["id"]!;
        Assert.Equal("Shutter B", f.Model.Get(copy)!.Name);
        Assert.Equal(f.Model.Get(shutter)!.Class, f.Model.Get(copy)!.Class);
        Assert.True(JsonNode.DeepEquals(f.Model.Get(shutter)!.Attrs["spec"], f.Model.Get(copy)!.Attrs["spec"]));
    }

    [Fact]
    public void The_catalogue_lists_an_alias_as_deprecated_with_its_replacement_and_the_graphs_node_list_leaves_it_out()
    {
        var f = F();
        Assert.Equal("studio.createPart", f.Session.Catalog.AliasOf("studio.createFamily"));
        Assert.Null(f.Session.Catalog.AliasOf("studio.createPart"));
        var d = new EngineDispatcher(f.Session, PackageFiles.Create());
        var c = Reply(d, "session.catalogue", [])["result"]!;
        var old = c["commands"]!.AsArray().Single(x => (string?)x!["name"] == "studio.createFamily")!;
        Assert.True((bool)old["deprecated"]!);
        Assert.Equal("studio.createPart", (string?)old["use"]);
        Assert.Contains("studio.createPart", (string?)old["description"]);
        var q = c["queries"]!.AsArray().Single(x => (string?)x!["name"] == "studio.familyPreview")!;
        Assert.Equal("studio.partPreview", (string?)q["use"]);
        Assert.Null(c["commands"]!.AsArray().Single(x => (string?)x!["name"] == "studio.createPart")!["deprecated"]);
        // The source catalogue: placeFamily's own argument, then placePart's.
        var placeFamily = c["commands"]!.AsArray().Single(x => (string?)x!["name"] == "studio.placeFamily")!;
        Assert.Equal("familyId", (string?)placeFamily["args"]![0]!["name"]);
        Assert.Contains(placeFamily["args"]!.AsArray(), a => (string?)a!["name"] == "storeyId");
        // What a graph may add: not the old names.
        var nodes = (JsonObject)f.Session.Query("graphs.nodes", [])!;
        var commands = nodes["commands"]!.AsArray().Select(x => (string?)x!["name"]).ToList();
        Assert.Contains("studio.createPart", commands);
        Assert.DoesNotContain("studio.createFamily", commands);
        Assert.DoesNotContain("studio.familyPreview", nodes["queries"]!.AsArray().Select(x => (string?)x));
    }

    sealed class Bad(Action<IModuleRegistry> register) : ILapinModule
    {
        public string Id => "bad";
        public string Name => "Bad";
        public void Register(IModuleRegistry r) => register(r);
    }

    [Fact]
    public void An_alias_of_a_name_not_registered_or_over_a_name_that_is_is_refused()
    {
        Assert.ThrowsAny<Exception>(() => new Fixture(new Bad(r => r.Alias("old", "bad.nothing"))));
        Assert.ThrowsAny<Exception>(() => new Fixture(new Bad(r =>
        {
            r.Command("now", "Now", (_, _) => null);
            r.Alias("now", "bad.now");
        })));
        var f = new Fixture(new Bad(r =>
        {
            r.Command("now", "Now", (_, a) => new JsonObject { ["got"] = a["to"]?.DeepClone() });
            r.Alias("then", "bad.now", a => new JsonObject { ["to"] = a["from"]?.DeepClone() });
        }));
        Assert.Equal(3, (int)f.Run("bad.then", new JsonObject { ["from"] = 3 })!["got"]!);
    }
}
