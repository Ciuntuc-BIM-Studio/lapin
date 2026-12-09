using System.Text.Json.Nodes;
using Lapin.Ifc;
using Lapin.Mep;
using Lapin.Platform;

namespace Lapin.Engine.Tests;

/// <summary>
/// A node's free properties of the user's own (forum chat #70, point 4; decision 2323): in a set the user names (never „Pset_”), on
/// the node or on its type, an instance default copied to each device placed, read by the network query and written to IFC.
/// </summary>
public class MepPropertiesTests
{
    static JsonObject Param(string id, string pset, string name, string kind, JsonNode value, bool instance = false)
    {
        var a = new JsonObject { ["ids"] = new JsonArray(id), ["pset"] = pset, ["name"] = name, ["kind"] = kind, ["value"] = value };
        if (instance) a["instance"] = true;
        return a;
    }

    [Fact]
    public void A_nodes_own_set_is_read_by_the_network_and_written_to_ifc()
    {
        var f = new MepFixture();
        var s = f.System(Services.Electrical);
        var panel = f.Node(s, "panel", 0, 0);
        f.Run("element.setParam", Param(panel, "Acme_Electrical", "Rated current", "number", 40));
        f.Run("element.setParam", Param(panel, "Acme_Electrical", "Circuits", "number", 12));
        // IFC keeps „Pset_” for its standard sets: a set of the user's under that prefix is refused.
        Assert.Throws<CommandException>(() => f.Run("element.setParam", Param(panel, "Pset_AcmeLoad", "Load", "number", 1)));
        var net = (JsonArray)f.Session.Query("mep.network", new JsonObject { ["systemId"] = s })!;
        var props = net[0]!["nodes"]![0]!["properties"]!["Acme_Electrical"]!;
        Assert.Equal(40, (double)props["Rated current"]!);
        Assert.Equal(12, (double)props["Circuits"]!);
        var ms = new MemoryStream();
        IfcExport.Write(f.Session, ms, "mep.ifc");
        var ifc = StepFile.Read(ms.ToArray());
        var set = Assert.Single(ifc.OfType("IFCPROPERTYSET"), p => StepFile.Decode((string)p[2]!) == "Acme_Electrical");
        Assert.Equal(2, ((List<object?>)set[4]!).Count);
    }

    [Fact]
    public void A_device_types_instance_default_is_copied_to_each_device_placed_and_its_type_property_read_through()
    {
        var f = new MepFixture();
        var type = f.Id("mep.createDeviceType", new JsonObject { ["kind"] = "socket", ["name"] = "Kitchen socket" });
        f.Run("element.setParam", Param(type, "Acme_Electrical", "Load (W)", "number", 2000, instance: true));
        f.Run("element.setParam", Param(type, "Acme_Electrical", "Article", "text", "SK-16A"));
        var a = (string)f.Run("mep.placeDevice", new JsonObject { ["typeId"] = type, ["x"] = 1, ["y"] = 1, ["host"] = "none" })!["id"]!;
        var b = (string)f.Run("mep.placeDevice", new JsonObject { ["typeId"] = type, ["x"] = 3, ["y"] = 1, ["host"] = "none" })!["id"]!;
        // Each socket has its own load, changed on one without the other.
        f.Run("element.setParam", Param(b, "Acme_Electrical", "Load (W)", "number", 3500));
        var s = (string)f.Model.Get(a)!.Str("systemId")!;
        var nodes = ((JsonArray)f.Session.Query("mep.network", new JsonObject { ["systemId"] = s })!)[0]!["nodes"]!.AsArray();
        JsonNode P(string id) => nodes.First(n => (string?)n!["id"] == id)!["properties"]!["Acme_Electrical"]!;
        Assert.Equal(2000, (double)P(a)["Load (W)"]!);
        Assert.Equal(3500, (double)P(b)["Load (W)"]!);
        Assert.Equal("SK-16A", (string?)P(a)["Article"]);
        Assert.Equal(type, (string?)nodes.First(n => (string?)n!["id"] == a)!["typeId"]);
    }
}
