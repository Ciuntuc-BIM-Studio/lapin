using System.Text.Json.Nodes;
using Lapin.Architecture;
using Lapin.Geometry;
using Lapin.Mep;
using Lapin.Model;
using Lapin.Platform;
using Lapin.Studio;

namespace Lapin.Engine.Tests;

/// <summary>
/// Custom nodes (forum chat #70, points 2 and 3; decisions 2324–2326): a part of the Parts editor made a node type of a role, its
/// ports placed once on the type anywhere on its body (a click on its face in 3D) or on one node, runs joining them, the type
/// with its part carried to another project in a type pack.
/// </summary>
public class MepNodeTypeTests
{
    static Fixture F() => new(new ArchitectureModule(), new MepModule(), new StudioModule());

    static JsonArray J(params object[] xs) => new([.. xs.Select(x => x switch { JsonNode n => n, double d => JsonValue.Create(d), int i => JsonValue.Create(i), _ => (JsonNode)JsonValue.Create((string)x)! })]);

    /// <summary>A cabinet: 0.6 wide, 0.25 deep, 0.8 high, modelled from its corner.</summary>
    static string Cabinet(Fixture f) => (string)f.Run("studio.createPart", new JsonObject
    {
        ["name"] = "Cabinet",
        ["def"] = new JsonObject
        {
            ["params"] = J(new JsonObject { ["key"] = "W", ["label"] = "Width", ["default"] = 0.6 }),
            ["bodies"] = J(new JsonObject { ["name"] = "Box", ["plane"] = "xy", ["points"] = J(J(0, 0), J("W", 0), J("W", 0.25), J(0, 0.25)), ["depth"] = 0.8 }),
        },
    })!["id"]!;

    static (string System, string Type, string Node) Placed(Fixture f, double x = 2, double y = 1, double rotation = 0)
    {
        var part = Cabinet(f);
        var type = (string)f.Run("mep.deviceTypeFromPart", new JsonObject { ["partId"] = part, ["role"] = "panel", ["name"] = "Cabinet" })!["id"]!;
        var s = (string)f.Run("mep.createSystem", new JsonObject { ["service"] = Services.Electrical })!["id"]!;
        var node = (string)f.Run("mep.placeNode", new JsonObject { ["systemId"] = s, ["typeId"] = type, ["x"] = x, ["y"] = y, ["rotation"] = rotation, ["elevation"] = 0 })!["id"]!;
        return (s, type, node);
    }

    [Fact]
    public void A_part_becomes_a_node_type_of_a_role_with_its_body_and_the_roles_ports_moved_onto_it()
    {
        var f = F();
        var (_, type, node) = Placed(f);
        var e = f.Model.Get(node)!;
        Assert.Equal("IfcElectricDistributionBoard", e.Class);
        Assert.Equal(type, DeviceTypes.TypeOf(f.Model, e)!.Id);
        Assert.Equal("Cabinet 1", e.Name);
        // Its size is the part's, its body the part's box centred on the node's point, standing on its bottom.
        var size = Nodes.Size(f.Model, e, Nodes.RoleOf(e)!);
        Assert.Equal(0.6, size.X, 6); Assert.Equal(0.25, size.Y, 6); Assert.Equal(0.8, size.Z, 6);
        var g = f.Session.Geometry(node)!;
        var body = Assert.Single(g.Parts, p => p.Key == "part:0");
        var (min, max) = Measure.Bounds(body.Solid)!.Value;
        Assert.Equal(1.7, min.X, 6); Assert.Equal(2.3, max.X, 6); Assert.Equal(0.875, min.Y, 6); Assert.Equal(0.8, max.Z - min.Z, 6);
        // The consumer unit's in (on top) and out (at the bottom), moved onto the cabinet's box.
        var ports = Nodes.LocalPorts(f.Model, e);
        Assert.Equal(["in", "out"], ports.Select(p => p.Key));
        Assert.Equal(0.8, ports[0].At.Z, 6);
        Assert.True(ports.All(p => p.Many));
    }

    [Fact]
    public void A_port_clicked_on_a_face_is_placed_once_on_the_type_and_a_run_joins_it_where_it_was_clicked()
    {
        var f = F();
        var (s, type, node) = Placed(f, 2, 1, 90);
        var other = (string)f.Run("mep.placeNode", new JsonObject { ["systemId"] = s, ["typeId"] = type, ["x"] = 6, ["y"] = 1, ["elevation"] = 0 })!["id"]!;
        // Turned 90°: its front (local −Y) faces +X. A point on that face, 0.2 m up from the bottom and 0.1 m along it.
        var at = new Vec3(2.125, 1.1, 0.2);
        var r = (JsonObject)f.Run("mep.addPort", new JsonObject { ["id"] = node, ["at"] = J(at.X, at.Y, at.Z), ["normal"] = J(1, 0, 0) })!;
        Assert.Equal("p1", (string)r["key"]!);
        Assert.True((bool)r["onType"]!);
        var p1 = Nodes.Port(f.Model, f.Model.Get(node)!, "p1")!;
        Assert.Equal(at.X, p1.At.X, 6); Assert.Equal(at.Y, p1.At.Y, 6); Assert.Equal(at.Z, p1.At.Z, 6);
        Assert.Equal(1, p1.Dir.X, 6);
        Assert.Equal(Services.Electrical, p1.Port.Service);
        Assert.True(p1.Port.Many);
        // Placed once on the type: the other cabinet has it too, at its own place.
        Assert.NotNull(Nodes.Port(f.Model, f.Model.Get(other)!, "p1"));
        // A run drawn to it ends where the port is, and two more run onto the same box port.
        var outlet = (string)f.Run("mep.placeNode", new JsonObject { ["systemId"] = s, ["role"] = "outlet", ["x"] = 4, ["y"] = 1 })!["id"]!;
        var run = (string)f.Run("mep.drawRun", new JsonObject
        {
            ["systemId"] = s, ["points"] = J(J(2.2, 1.1), J(4, 1.1)),
            ["start"] = new JsonObject { ["nodeId"] = node, ["port"] = "p1" }, ["end"] = new JsonObject { ["nodeId"] = outlet },
        })!["id"]!;
        var line = Runs.Centreline(f.Model, f.Model.Get(run)!, Runs.SettingOf(f.Model, f.Model.Get(run)!), out _);
        Assert.Equal(at.X, line[0].X, 6); Assert.Equal(at.Y, line[0].Y, 6); Assert.Equal(at.Z, line[0].Z, 6);
        // Taken out: the run lets go of it, its end left open; one undo brings both back.
        f.Run("mep.removePort", new JsonObject { ["id"] = node, ["key"] = "p1" });
        Assert.Null(Nodes.Port(f.Model, f.Model.Get(node)!, "p1"));
        Assert.Null(Runs.EndOf(f.Model, f.Model.Get(run)!, "start"));
        f.Session.Undo();
        Assert.Equal("p1", Runs.EndOf(f.Model, f.Model.Get(run)!, "start")!.Port);
    }

    [Fact]
    public void A_node_takes_ports_of_its_own_beside_its_types_and_a_wrong_list_is_refused()
    {
        var f = F();
        var (_, _, node) = Placed(f);
        f.Run("mep.setPorts", new JsonObject
        {
            ["id"] = node,
            ["ports"] = J(new JsonObject { ["key"] = "side", ["flow"] = "both", ["at"] = J(0.3, 0, 0.4), ["dir"] = J(1, 0, 0) }),
        });
        var e = f.Model.Get(node)!;
        Assert.Equal(["in", "out", "side"], Nodes.LocalPorts(f.Model, e).Select(p => p.Key));
        Assert.Equal("node", NodePorts.Sources(f.Model, e)["side"]);
        Assert.Equal(Services.Electrical, Nodes.LocalPorts(f.Model, e)[2].Service);
        Assert.Throws<CommandException>(() => f.Run("mep.setPorts", new JsonObject { ["id"] = node, ["ports"] = J(new JsonObject { ["key"] = "in", ["at"] = J(0, 0, 0) }) }));
        Assert.Throws<CommandException>(() => f.Run("mep.setPorts", new JsonObject { ["id"] = node, ["ports"] = J(new JsonObject { ["key"] = "x", ["service"] = "steam", ["at"] = J(0, 0, 0) }) }));
        Assert.Throws<CommandException>(() => f.Run("mep.setPorts", new JsonObject { ["id"] = node, ["ports"] = J(new JsonObject { ["key"] = "y" }) }));
        // A plain role node with no type takes its own the same way.
        var s = f.Model.Get(node)!.Str("systemId")!;
        var plain = (string)f.Run("mep.placeNode", new JsonObject { ["systemId"] = s, ["role"] = "outlet", ["x"] = 5, ["y"] = 5 })!["id"]!;
        var r = (JsonObject)f.Run("mep.addPort", new JsonObject { ["id"] = plain, ["at"] = J(5.04, 5, 0.34) })!;
        Assert.False((bool)r["onType"]!);
        Assert.Equal(["in", "p1"], Nodes.LocalPorts(f.Model, f.Model.Get(plain)!).Select(p => p.Key));
    }

    [Fact]
    public void A_node_type_with_its_part_and_ports_goes_to_another_project_in_a_type_pack()
    {
        var f = F();
        var (_, type, node) = Placed(f);
        f.Run("mep.addPort", new JsonObject { ["id"] = node, ["at"] = J(2.3, 1, 0.4), ["normal"] = J(1, 0, 0), ["key"] = "east" });
        var text = (string)f.Session.Query("types.export", new JsonObject { ["ids"] = J(type), ["name"] = "My MEP nodes" })!["text"]!;
        var g = F();
        g.Run("types.importFrom", new JsonObject { ["text"] = text });
        var t = Assert.Single(g.Model.OfClass(DeviceTypes.Class));
        Assert.Equal("Cabinet", t.Name);
        var spec = (JsonObject)t.Attrs["spec"]!;
        var part = g.Model.Get((string)spec["part"]!)!;
        Assert.Equal("Cabinet", part.Name);
        Assert.Equal(["in", "out", "east"], NodePorts.Read((JsonArray)spec["ports"]!).Select(p => p.Key));
        var s = (string)g.Run("mep.createSystem", new JsonObject { ["service"] = Services.Electrical })!["id"]!;
        var n = (string)g.Run("mep.placeNode", new JsonObject { ["systemId"] = s, ["typeId"] = t.Id, ["x"] = 0, ["y"] = 0 })!["id"]!;
        Assert.Contains(g.Session.Geometry(n)!.Parts, p => p.Key == "part:0");
        Assert.NotNull(Nodes.Port(g.Model, g.Model.Get(n)!, "east"));
    }
}
