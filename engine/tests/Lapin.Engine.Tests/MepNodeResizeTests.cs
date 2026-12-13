using System.Text.Json.Nodes;
using Lapin.Geometry;
using Lapin.Mep;
using Lapin.Platform;

namespace Lapin.Engine.Tests;

/// <summary>
/// Forum topic 451 (post 2): a consumer unit made taller keeps its top port on its top, ports of the user's own move with the body
/// they were placed on, and a run can go straight from port to port instead of dropping to its plane at each end.
/// </summary>
public class MepNodeResizeTests
{
    static JsonObject On(string node, string? port = null) => port == null ? new() { ["nodeId"] = node } : new() { ["nodeId"] = node, ["port"] = port };

    static Vec3 PortAt(MepFixture f, string node, string key) => Nodes.Port(f.Model, f.Model.Get(node)!, key)!.At;

    static List<Vec3> Line(MepFixture f, string run)
    {
        var e = f.Model.Get(run)!;
        return Runs.Centreline(f.Model, e, Runs.SettingOf(f.Model, e), out _);
    }

    [Fact]
    public void A_taller_consumer_unit_keeps_its_top_port_on_its_top_and_the_run_on_it_follows()
    {
        var f = new MepFixture();
        var s = f.System(Services.Electrical);
        var panel = f.Node(s, "panel", 0, 0);
        var light = f.Node(s, "light", 4, 0);
        var run = f.Draw(s, MepFixture.Pts((0, 0), (4, 0)), On(panel, "in"), On(light));
        Assert.Equal(1.4 + 0.3, PortAt(f, panel, "in").Z, 6);
        f.Run("element.update", new JsonObject { ["id"] = panel, ["attrs"] = new JsonObject { ["height"] = 0.6, ["width"] = 0.7 } });
        // On its top (1.4 + 0.6), its bottom port where it was.
        Assert.Equal(2.0, PortAt(f, panel, "in").Z, 6);
        Assert.Equal(1.4, PortAt(f, panel, "out").Z, 6);
        Assert.Equal(2.0, Line(f, run)[0].Z, 6);
        f.Session.Undo();
        Assert.Equal(1.7, PortAt(f, panel, "in").Z, 6);
    }

    [Fact]
    public void A_nodes_own_ports_move_with_its_body_when_it_is_resized()
    {
        var f = new MepFixture();
        var s = f.System(Services.Electrical);
        var panel = f.Node(s, "panel", 0, 0);
        // A port on its right face, half way up, and one 5 cm beyond its top.
        f.Run("mep.setPorts", new JsonObject
        {
            ["id"] = panel,
            ["ports"] = new JsonArray(
                new JsonObject { ["key"] = "p1", ["flow"] = "both", ["at"] = new JsonArray(0.175, 0, 0.15), ["dir"] = new JsonArray(1, 0, 0) },
                new JsonObject { ["key"] = "p2", ["flow"] = "both", ["at"] = new JsonArray(0, 0, 0.35), ["dir"] = new JsonArray(0, 0, 1) }),
        });
        f.Run("element.update", new JsonObject { ["id"] = panel, ["attrs"] = new JsonObject { ["width"] = 0.7, ["height"] = 0.6 } });
        var p1 = PortAt(f, panel, "p1");
        Assert.Equal(0.35, p1.X, 6);
        Assert.Equal(1.4 + 0.3, p1.Z, 6);
        // Beyond the top it keeps its distance from it.
        Assert.Equal(1.4 + 0.65, PortAt(f, panel, "p2").Z, 6);
    }

    [Fact]
    public void The_rescale_keeps_a_port_on_its_face_and_one_outside_at_its_distance()
    {
        var from = new Vec3(0.2, 0.1, 0.3);
        var to = new Vec3(0.4, 0.2, 0.9);
        static void Near(Vec3 want, Vec3 got) => Assert.True((want - got).Length < 1e-9, $"{want} ≠ {got}");
        Near(new Vec3(-0.2, 0.1, 0.9), NodePorts.Rescale(new Vec3(-0.1, 0.05, 0.3), from, to));
        Near(new Vec3(0, 0, 0), NodePorts.Rescale(new Vec3(0, 0, 0), from, to));
        Near(new Vec3(0.25, 0, 1.0), NodePorts.Rescale(new Vec3(0.15, 0, 0.4), from, to));
        Near(new Vec3(0, 0, -0.25), NodePorts.Rescale(new Vec3(0, 0, -0.25), from, to));
    }

    [Fact]
    public void A_run_straight_from_port_to_port_does_not_drop_to_its_plane()
    {
        var f = new MepFixture();
        var s = f.System(Services.Electrical);
        var a = f.Node(s, "outlet", 0, 0);
        var b = f.Node(s, "outlet", 3, 0);
        var c = f.Node(s, "outlet", 6, 0.5, new JsonObject { ["elevation"] = 1.0 });
        // Drawn in the wall plane: up to 1.1 and back down at each end.
        var plain = f.Draw(s, MepFixture.Pts((0, 0), (3, 0)), On(a), On(b), new JsonObject { ["plane"] = "wall" });
        Assert.Contains(Line(f, plain), p => Math.Abs(p.Z - 1.1) < 1e-6);
        // Straight: at the ports' height all along, two points.
        var straight = f.Draw(s, MepFixture.Pts((0, 0), (3, 0)), On(a), On(b), new JsonObject { ["plane"] = "wall", ["direct"] = true });
        var line = Line(f, straight);
        Assert.Equal(2, line.Count);
        Assert.All(line, p => Assert.Equal(0.38, p.Z, 6));
        // Between ports at two heights and off the plan's axes: one even line from one to the other.
        var slant = f.Draw(s, MepFixture.Pts((3, 0), (6, 0.5)), On(b), On(c), new JsonObject { ["direct"] = true });
        var sl = Line(f, slant);
        Assert.Equal(2, sl.Count);
        Assert.Equal(PortAt(f, b, "in"), sl[0]);
        Assert.Equal(PortAt(f, c, "in"), sl[1]);
        // The plain run made straight from Properties, and back.
        f.Run("element.update", new JsonObject { ["id"] = plain, ["attrs"] = new JsonObject { ["direct"] = true } });
        Assert.All(Line(f, plain), p => Assert.Equal(0.38, p.Z, 6));
        f.Run("element.update", new JsonObject { ["id"] = plain, ["attrs"] = new JsonObject { ["direct"] = null } });
        Assert.Contains(Line(f, plain), p => Math.Abs(p.Z - 1.1) < 1e-6);
    }
}
