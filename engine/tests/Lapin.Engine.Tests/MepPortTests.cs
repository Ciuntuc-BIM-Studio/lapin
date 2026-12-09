using System.Text.Json.Nodes;
using Lapin.Ifc;
using Lapin.Mep;
using Lapin.Platform;

namespace Lapin.Engine.Tests;

/// <summary>
/// Several runs on a node and the port a run is on changed (forum chat #67 and #70, decisions 2320–2322): an electrical box's port
/// takes several runs, the first available port is taken, and a run's end moves to another port of its node in one step.
/// </summary>
public class MepPortTests
{
    static JsonObject On(string node, string? port = null) => port == null ? new() { ["nodeId"] = node } : new() { ["nodeId"] = node, ["port"] = port };

    [Fact]
    public void Daisy_chained_outlets_take_several_runs_on_one_port_without_a_tee()
    {
        var f = new MepFixture();
        var s = f.System(Services.Electrical);
        var panel = f.Node(s, "panel", 0, 0);
        var a = f.Node(s, "outlet", 3, 0);
        var b = f.Node(s, "outlet", 6, 0);
        var c = f.Node(s, "outlet", 9, 0);
        var r1 = f.Draw(s, MepFixture.Pts((0, 0), (3, 0)), On(panel), On(a));
        // The outlet's one port has the feed on it: the next run starts on it again, not on a tee.
        var r2 = f.Draw(s, MepFixture.Pts((3, 0), (6, 0)), On(a), On(b));
        var r3 = f.Draw(s, MepFixture.Pts((6, 0), (9, 0)), On(b), On(c));
        Assert.Equal(("in", a), (Runs.EndOf(f.Model, f.Model.Get(r2)!, "start")!.Port, Runs.EndOf(f.Model, f.Model.Get(r2)!, "start")!.NodeId));
        Assert.Equal(2, Runs.RunsOnPort(f.Model, f.Model.Get(a)!, "in").Count());
        Assert.Equal(2, Runs.RunsOnPort(f.Model, f.Model.Get(b)!, "in").Count());
        Assert.All(new[] { r1, r2, r3 }, r => Assert.Empty(Runs.BranchesOf(f.Model, r)));
        // The consumer unit's "out" takes every circuit leaving it.
        var d = f.Node(s, "outlet", 0, 4);
        var r4 = f.Draw(s, MepFixture.Pts((0, 0), (0, 4)), On(panel), On(d));
        Assert.Equal("out", Runs.EndOf(f.Model, f.Model.Get(r4)!, "start")!.Port);
        Assert.Equal(2, Runs.RunsOnPort(f.Model, f.Model.Get(panel)!, "out").Count());
        // The network says so: a port with several runs, still offered.
        var net = (JsonArray)f.Session.Query("mep.network", new JsonObject { ["systemId"] = s })!;
        var port = net[0]!["nodes"]!.AsArray().First(n => (string?)n!["id"] == a)!["ports"]![0]!;
        Assert.True((bool)port["many"]!);
        Assert.Equal(2, port["runs"]!.AsArray().Count);
    }

    [Fact]
    public void A_pipe_port_still_takes_one_run_and_refuses_a_second_named_on_it()
    {
        var f = new MepFixture();
        var s = f.System(Services.ColdWater, new JsonObject { ["pair"] = false });
        var meter = f.Node(s, "waterMeter", 0, 0);
        var basin = f.Node(s, "basin", 3, 0);
        var sink = f.Node(s, "sink", 3, 3);
        f.Draw(s, MepFixture.Pts((0, 0), (3, 0)), On(meter, "out"), On(basin));
        Assert.Throws<CommandException>(() => f.Draw(s, MepFixture.Pts((0, 0), (3, 3)), On(meter, "out"), On(sink)));
        // A run already on another port is not let onto a taken one either (it used to slip through when its end was connected).
        var other = f.Draw(s, MepFixture.Pts((0, 0), (3, 3)), On(meter, "in"), On(sink));
        Assert.Throws<CommandException>(() => f.Run("mep.connect", new JsonObject { ["runId"] = other, ["end"] = "start", ["to"] = On(meter, "out") }));
        Assert.Equal("in", Runs.EndOf(f.Model, f.Model.Get(other)!, "start")!.Port);
    }

    [Fact]
    public void A_runs_end_moves_to_another_port_of_its_node_in_one_undo_step()
    {
        var f = new MepFixture();
        var s = f.System(Services.Electrical);
        var panel = f.Node(s, "panel", 0, 0);
        var light = f.Node(s, "light", 4, 0);
        var run = f.Draw(s, MepFixture.Pts((0, 0), (4, 0)), On(panel), On(light));
        Assert.Equal("out", Runs.EndOf(f.Model, f.Model.Get(run)!, "start")!.Port);
        var before = Runs.Centreline(f.Model, f.Model.Get(run)!, Runs.SettingOf(f.Model, f.Model.Get(run)!), out _)[0];
        f.Run("mep.connect", new JsonObject { ["runId"] = run, ["end"] = "start", ["to"] = On(panel, "in") });
        var e = f.Model.Get(run)!;
        Assert.Equal("in", Runs.EndOf(f.Model, e, "start")!.Port);
        Assert.Single(f.Model.RelationsOf(run, Runs.Connects), r => r.Relating == run && (string?)r.Attrs?["end"] == "start");
        // The run follows its new port (the panel's top, not its bottom).
        var after = Runs.Centreline(f.Model, e, Runs.SettingOf(f.Model, e), out _)[0];
        Assert.True(after.Z > before.Z + 0.2);
        f.Session.Undo();
        Assert.Equal("out", Runs.EndOf(f.Model, f.Model.Get(run)!, "start")!.Port);
    }

    [Fact]
    public void An_outlet_placed_joined_is_looped_on_from_the_nearest_outlet_not_teed()
    {
        var f = new MepFixture();
        var placed = (JsonObject)f.Run("mep.placeSystem", new JsonObject { ["service"] = Services.Electrical, ["x"] = 0, ["y"] = 0, ["to"] = new JsonArray(4, 0) })!;
        var s = (string)placed["id"]!;
        var first = (string)placed["endpointId"]!;
        var r = (JsonObject)f.Run("mep.placeNode", new JsonObject { ["systemId"] = s, ["role"] = "outlet", ["x"] = 8, ["y"] = 0, ["connect"] = true })!;
        var run = f.Model.Get((string)r["runId"]!)!;
        var from = Runs.EndOf(f.Model, run, "start")!;
        Assert.Equal(first, from.NodeId);
        Assert.Equal("in", from.Port);
        Assert.All(Runs.Of(f.Model, s), x => Assert.Empty(Runs.BranchesOf(f.Model, x.Id)));
    }

    [Fact]
    public void The_ifc_export_gives_each_run_on_a_shared_port_a_port_of_its_own()
    {
        var f = new MepFixture();
        var s = f.System(Services.Electrical);
        var a = f.Node(s, "outlet", 0, 0);
        var b = f.Node(s, "outlet", 3, 0);
        var c = f.Node(s, "outlet", 0, 3);
        var r1 = f.Draw(s, MepFixture.Pts((0, 0), (3, 0)), On(a), On(b));
        var r2 = f.Draw(s, MepFixture.Pts((0, 0), (0, 3)), On(a), On(c));
        var ms = new MemoryStream();
        IfcExport.Write(f.Session, ms, "mep.ifc");
        var ifc = StepFile.Read(ms.ToArray());
        var names = ifc.OfType("IFCDISTRIBUTIONPORT").Select(p => StepFile.Decode((string)p[2]!)).ToList();
        Assert.Contains("in", names);
        Assert.Contains($"in/{r2}", names);
        // Every IfcDistributionPort is connected at most once (IFC's ConnectedTo / ConnectedFrom are SET [0:1]).
        var used = ifc.OfType("IFCRELCONNECTSPORTS").SelectMany(x => new[] { x[4], x[5] }).OfType<StepRef>().Select(x => x.Id).ToList();
        Assert.Equal(4, used.Count / 2);
        Assert.Equal(used.Count, used.Distinct().Count());
    }
}
