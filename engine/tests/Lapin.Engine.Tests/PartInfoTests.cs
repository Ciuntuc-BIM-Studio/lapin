using System.Text.Json.Nodes;
using Lapin.Drafting;
using Lapin.Platform;
using Lapin.Steel;
using Lapin.Structure;
using Lapin.Studio;

namespace Lapin.Engine.Tests;

/// <summary>
/// The bottom of the selection levels (the Select menu's part level, forum topic 643): an element's parts by their keys
/// (<c>core.parts</c>) and one part read-only (<c>core.partInfo</c>), a steel connection's bolt with its size and grade as IFC
/// writes them on the bolt's own IfcMechanicalFastener.
/// </summary>
public class PartInfoTests
{
    static Fixture F() => new(new StructureModule(), new SteelModule(), new DraftingModule(), new StudioModule());

    static string Member(Fixture f, double x1, double y1, double z1, double x2, double y2, double z2) =>
        (string)f.Run("steel.addMember", new JsonObject { ["storeyId"] = f.Storey, ["x1"] = x1, ["y1"] = y1, ["z1"] = z1, ["x2"] = x2, ["y2"] = y2, ["z2"] = z2 })!["id"]!;

    static string Splice(Fixture f)
    {
        var (a, b) = (Member(f, 0, 0, 3, 4, 0, 3), Member(f, 4, 0, 3, 9, 0, 3));
        var r = f.Run("steel.addNode", new JsonObject
        {
            ["kind"] = "splice",
            ["members"] = new JsonArray(new JsonObject { ["id"] = b, ["end"] = "auto" }, new JsonObject { ["id"] = a, ["end"] = "auto" }),
        });
        return (string)r!["id"]!;
    }

    [Fact]
    public void A_connection_lists_its_plates_and_bolts_by_their_keys_each_with_data_of_its_own()
    {
        var f = F();
        var node = Splice(f);
        var parts = f.Session.Query("core.parts", new JsonObject { ["id"] = node })!["parts"]!.AsArray();
        var keys = parts.Select(p => (string)p!["key"]!).ToList();
        Assert.Contains(keys, k => k.StartsWith("steel-plate:", StringComparison.Ordinal));
        Assert.Contains(keys, k => k.StartsWith("steel-bolt:", StringComparison.Ordinal));
        Assert.Equal(keys.Count, keys.Distinct().Count());
        Assert.All(parts.Where(p => ((string)p!["key"]!).StartsWith("steel-", StringComparison.Ordinal)), p => Assert.True((bool)p!["own"]!));
        Assert.Null(f.Session.Query("core.parts", new JsonObject { ["id"] = "nothing" }));
    }

    [Fact]
    public void A_bolt_reads_its_size_and_grade_in_Lapin_SteelPart_and_its_volume()
    {
        var f = F();
        var node = Splice(f);
        var bolt = f.Session.Query("core.parts", new JsonObject { ["id"] = node })!["parts"]!.AsArray()
            .Select(p => (string)p!["key"]!).First(k => k.StartsWith("steel-bolt:", StringComparison.Ordinal));
        var info = f.Session.Query("core.partInfo", new JsonObject { ["id"] = node, ["key"] = bolt })!;
        Assert.Equal(bolt, (string?)info["key"]);
        Assert.StartsWith("Bolt M", (string)info["name"]!);
        Assert.Equal("Lapin_SteelPart", (string?)info["propertySet"]);
        var props = info["properties"]!.AsArray().ToDictionary(p => (string)p!["name"]!, p => (string)p!["value"]!);
        Assert.Equal("Bolt", props["Part"]);
        Assert.StartsWith("M", props["Size"]);
        Assert.True(props.ContainsKey("Grade"));
        Assert.True((double)info["volume"]! > 0);
        // An unknown key, or an element with no such part: nothing.
        Assert.Null(f.Session.Query("core.partInfo", new JsonObject { ["id"] = node, ["key"] = "steel-bolt:999" }));
        Assert.Null(f.Session.Query("core.partInfo", new JsonObject { ["id"] = node, ["key"] = "" }));
    }

    [Fact]
    public void Reading_a_part_changes_nothing()
    {
        var f = F();
        var node = Splice(f);
        var steps = f.Session.Memory().UndoSteps;
        f.Session.Query("core.partInfo", new JsonObject { ["id"] = node, ["key"] = "steel-plate:1" });
        Assert.Equal(steps, f.Session.Memory().UndoSteps);
    }
}
