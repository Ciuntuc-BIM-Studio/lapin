using System.Text.Json.Nodes;
using Lapin.Architecture;
using Lapin.Drafting;
using Lapin.Drawing.Views;
using Lapin.Ifc;
using Lapin.Mep;
using Lapin.Model;
using Lapin.Platform;

namespace Lapin.Engine.Tests;

/// <summary>
/// Frames first (forum topic 451, docs/plan-mep.md E1, decisions 3255–3257): mounting boxes on the walls joined by conduits, the
/// devices in each box its parts, kept in it, drawn only on an equipment plan, listed per box, written to IFC as the box's parts.
/// </summary>
public sealed class MepFrameTests
{
    static Fixture F() => new(new ArchitectureModule(), new DraftingModule(), new MepModule());

    static string Box(Fixture f, double x, double y, JsonObject? more = null)
    {
        var a = new JsonObject { ["role"] = Frames.Role, ["storeyId"] = f.Storey, ["x"] = x, ["y"] = y, ["host"] = "wall" };
        foreach (var (k, v) in more ?? []) a[k] = v?.DeepClone();
        return (string)f.Run("mep.placeDevice", a)!["id"]!;
    }

    static string Fit(Fixture f, string box, JsonObject what)
    {
        what["frameId"] = box;
        return (string)f.Run("mep.fitDevice", what)!["id"]!;
    }

    static Entity E(Fixture f, string id) => f.Model.Get(id)!;

    [Fact]
    public void A_box_on_a_wall_is_sunk_into_it_and_holds_its_devices_in_slots_along_it()
    {
        var f = F();
        f.Wall(0, 0, 6, 0);
        var box = Box(f, 2, 0.4);
        var b = E(f, box);
        Assert.Equal("IfcJunctionBox", b.Class);
        Assert.Equal("POWER", b.PredefinedType);
        // Sunk into the wall: its front on the face, a recess as deep as it (50 mm and 5 mm more).
        Assert.Equal(-0.05, b.Num(HostedDevices.FaceOffsetKey), 6);
        Assert.Equal(0.055, b.Num(HostedDevices.RecessDepthKey), 6);
        Assert.True(DeviceTypes.Recess(f.Model, b));
        var socket = Fit(f, box, new JsonObject { ["role"] = "outlet" });
        var sw = Fit(f, box, new JsonObject { ["kind"] = "switch" });
        b = E(f, box);
        Assert.Equal([socket, sw], Frames.DevicesIn(f.Model, b).Select(d => d.Id));
        Assert.Equal(3, Frames.Modules(f.Model, b));
        Assert.Equal(2, Frames.Used(f.Model, b));
        // Slots of 108 / 3 = 36 mm: the first device's middle 18 mm from the box's left end, the second's 54 mm; turned as the box is.
        var slots = Frames.Slots(f.Model, b);
        Assert.Equal(-0.054 + 0.018, slots[0].Local.X, 6);
        Assert.Equal(-0.054 + 0.054, slots[1].Local.X, 6);
        var s = E(f, socket);
        Assert.Equal(b.Num("rotation"), s.Num("rotation"), 6);
        Assert.Equal(b.Str("systemId"), s.Str("systemId"));
        Assert.Null(s.Str(HostedDevices.HostKey));
        // The outlet's middle at the box's middle: its elevation the box's plus half the difference of their heights (70 and 80 mm).
        Assert.Equal(b.Num("elevation") + (0.07 - 0.08) / 2, s.Num("elevation"), 6);
        Assert.Equal(Spatial.StoreyOf(f.Model, box)!.Id, Spatial.StoreyOf(f.Model, socket)!.Id);
    }

    [Fact]
    public void Devices_follow_their_box_when_it_moves_and_go_with_it_when_it_is_deleted()
    {
        var f = F();
        f.Wall(0, 0, 6, 0);
        var box = Box(f, 2, 0.4);
        var socket = Fit(f, box, new JsonObject { ["role"] = "outlet" });
        var before = E(f, socket);
        // Moved along its wall by 1 m: the socket keeps its place in the box.
        f.Run("element.transform", new JsonObject { ["ids"] = new JsonArray(box), ["op"] = "move", ["by"] = new JsonArray(1.0, 0.0) });
        var after = E(f, socket);
        Assert.Equal(before.Num("x") + 1, after.Num("x"), 6);
        Assert.Equal(before.Num("y"), after.Num("y"), 6);
        // Moved by hand, a device in a box goes back into it.
        f.Run("element.transform", new JsonObject { ["ids"] = new JsonArray(socket), ["op"] = "move", ["by"] = new JsonArray(0.5, 0.5) });
        Assert.Equal(after.Num("x"), E(f, socket).Num("x"), 6);
        // Deleted, the box takes its devices with it; undone, both are back, related as before.
        f.Run("element.delete", new JsonObject { ["ids"] = new JsonArray(box) });
        Assert.Null(f.Model.Get(socket));
        f.Session.Undo();
        Assert.Equal(box, Frames.FrameOf(f.Model, socket)!.Id);
        // Taken out, it stays where it is, on its own.
        var x = E(f, socket).Num("x");
        f.Run("mep.takeOutDevice", new JsonObject { ["ids"] = new JsonArray(socket) });
        Assert.Null(Frames.FrameOf(f.Model, socket));
        Assert.Equal(x, E(f, socket).Num("x"), 6);
    }

    [Fact]
    public void A_conduit_drawn_with_no_storey_goes_on_the_storey_of_the_box_it_starts_from()
    {
        var f = F();
        // A storey below the boxes' one: the lowest, where a run named by nothing used to go (and no plan of the boxes drew it).
        var below = (string)f.Run("storey.create", new JsonObject { ["name"] = "Foundations", ["elevation"] = -1.5, ["height"] = 1.5 })!["id"]!;
        Assert.Equal(below, Spatial.Storeys(f.Model).First().Id);
        f.Wall(0, 0, 8, 0);
        var a = Box(f, 1, 0.4);
        var b = Box(f, 4, 0.4);
        var system = E(f, a).Str("systemId")!;
        var c = (string)f.Run("mep.drawRun", new JsonObject { ["systemId"] = system, ["points"] = new JsonArray(new JsonArray(1.0, 0.4), new JsonArray(4.0, 0.4)), ["direct"] = true,
            ["start"] = new JsonObject { ["nodeId"] = a }, ["end"] = new JsonObject { ["nodeId"] = b } })!["id"]!;
        Assert.Equal(f.Storey, Spatial.StoreyOf(f.Model, c)!.Id);
        // Its end alone names it too; nothing at either end: the lowest storey, as before.
        var d = (string)f.Run("mep.drawRun", new JsonObject { ["systemId"] = system, ["points"] = new JsonArray(new JsonArray(4.0, 2.0), new JsonArray(4.0, 0.4)),
            ["end"] = new JsonObject { ["nodeId"] = b } })!["id"]!;
        Assert.Equal(f.Storey, Spatial.StoreyOf(f.Model, d)!.Id);
        var free = (string)f.Run("mep.drawRun", new JsonObject { ["systemId"] = system, ["points"] = new JsonArray(new JsonArray(6.0, 2.0), new JsonArray(7.0, 2.0)) })!["id"]!;
        Assert.Equal(below, Spatial.StoreyOf(f.Model, free)!.Id);
    }

    [Fact]
    public void Conduits_join_boxes_port_to_port_and_a_placed_device_fitted_later_brings_its_runs_to_the_box()
    {
        var f = F();
        f.Wall(0, 0, 8, 0);
        var a = Box(f, 1, 0.4);
        var b = Box(f, 4, 0.4);
        var system = E(f, a).Str("systemId")!;
        // A level conduit between the two boxes, and another into the first box's top from the second.
        var c1 = (string)f.Run("mep.drawRun", new JsonObject { ["systemId"] = system, ["points"] = new JsonArray(new JsonArray(1.0, 0.4), new JsonArray(4.0, 0.4)), ["direct"] = true,
            ["start"] = new JsonObject { ["nodeId"] = a }, ["end"] = new JsonObject { ["nodeId"] = b } })!["id"]!;
        Assert.Equal(a, Runs.EndOf(f.Model, E(f, c1), "start")!.NodeId);
        // Every port of a box takes several conduits.
        var c2 = (string)f.Run("mep.drawRun", new JsonObject { ["systemId"] = system, ["points"] = new JsonArray(new JsonArray(4.0, 0.4), new JsonArray(4.0, 2.0)),
            ["start"] = new JsonObject { ["nodeId"] = b } })!["id"]!;
        Assert.Equal(b, Runs.EndOf(f.Model, E(f, c2), "start")!.NodeId);
        // An outlet placed first on its own with its own run, then fitted into box b: its run moves onto the box.
        var outlet = (string)f.Run("mep.placeDevice", new JsonObject { ["role"] = "outlet", ["storeyId"] = f.Storey, ["x"] = 6, ["y"] = 0.4, ["systemId"] = system })!["id"]!;
        f.Run("mep.connect", new JsonObject { ["runId"] = c2, ["end"] = "end", ["to"] = new JsonObject { ["nodeId"] = outlet } });
        Fit(f, b, new JsonObject { ["deviceId"] = outlet });
        Assert.Equal(b, Runs.EndOf(f.Model, E(f, c2), "end")!.NodeId);
        Assert.Equal(b, Frames.FrameOf(f.Model, outlet)!.Id);
        // A device in a box is reached through it: its ports are not open ends.
        var open = (JsonArray)f.Session.Query("mep.openPorts", new JsonObject { ["systemId"] = system })!;
        Assert.DoesNotContain(open, o => (string?)o!["id"] == outlet);
        // A board does not go into a box.
        var panel = (string)f.Run("mep.placeNode", new JsonObject { ["systemId"] = system, ["role"] = "panel", ["x"] = 0, ["y"] = 3 })!["id"]!;
        Assert.Throws<CommandException>(() => Fit(f, a, new JsonObject { ["deviceId"] = panel }));
    }

    [Fact]
    public void A_plan_of_frames_leaves_the_devices_out_and_an_equipment_plan_draws_them_beside_their_box()
    {
        var f = F();
        f.Wall(0, 0, 6, 0);
        var box = Box(f, 2, 0.4);
        var socket = Fit(f, box, new JsonObject { ["role"] = "outlet" });
        var loose = (string)f.Run("mep.placeDevice", new JsonObject { ["role"] = "outlet", ["storeyId"] = f.Storey, ["x"] = 4, ["y"] = 0.4 })!["id"]!;
        var plan = (string)f.Run("view.create", new JsonObject { ["kind"] = "plan", ["storeyId"] = f.Storey, ["discipline"] = "MEP", ["name"] = "Frames" })!["id"]!;
        List<DLine> Lines(string element) => Views.Generate(f.Session.Reader, Views.Find(f.Model, plan)!).Drawing!.Lines.Where(l => l.Element == element).ToList();
        Assert.NotEmpty(Lines(box));
        Assert.Empty(Lines(socket));
        // A device on its own is drawn on every plan, as before.
        Assert.NotEmpty(Lines(loose));
        f.Run("mep.setEquipmentView", new JsonObject { ["viewId"] = plan, ["mode"] = "equipment" });
        Assert.NotEmpty(Lines(socket));
        Assert.Throws<CommandException>(() => f.Run("mep.setEquipmentView", new JsonObject { ["viewId"] = plan, ["mode"] = "other" }));
    }

    [Fact]
    public void A_box_of_a_type_takes_its_modules_and_the_list_flags_an_overfull_box()
    {
        var f = F();
        f.Wall(0, 0, 6, 0);
        var box = (string)f.Run("mep.placeDevice", new JsonObject { ["kind"] = "box1", ["storeyId"] = f.Storey, ["x"] = 2, ["y"] = 0.4 })!["id"]!;
        Assert.Equal(1, Frames.Modules(f.Model, E(f, box)));
        Fit(f, box, new JsonObject { ["kind"] = "socket" });
        Fit(f, box, new JsonObject { ["kind"] = "doubleSocket" });
        var d = (JsonObject)f.Session.Query("mep.frame", new JsonObject { ["id"] = box })!;
        Assert.Equal(1, (int)d["modules"]!);
        Assert.Equal(3, (int)d["used"]!);
        Assert.Equal(300, (double)d["devices"]![0]!["load"]! + (double)d["devices"]![1]!["load"]!, 6);
        var grid = new FrameSchedule().Grid(f.Session.Reader);
        Assert.Contains(grid.Rows, r => r[4] == "3/1 (over)");
        Assert.Equal(4, grid.Rows.Count); // the box, its two devices, the total
    }

    [Fact]
    public void Ifc_writes_the_devices_as_parts_of_their_box_not_contained_in_the_storey()
    {
        var f = F();
        f.Wall(0, 0, 6, 0);
        var box = Box(f, 2, 0.4);
        var socket = Fit(f, box, new JsonObject { ["role"] = "outlet" });
        var ms = new MemoryStream();
        IfcExport.Write(f.Session, ms, "frames.ifc");
        var ifc = StepFile.Read(ms.ToArray());
        var jb = Assert.Single(ifc.OfType("IFCJUNCTIONBOX"));
        Assert.Equal("POWER", ((StepEnum)jb[8]!).Value);
        var outlet = Assert.Single(ifc.OfType("IFCOUTLET"));
        var agg = Assert.Single(ifc.OfType("IFCRELAGGREGATES"), r => r[4] is StepRef w && w.Id == jb.Id);
        Assert.Contains(((List<object?>)agg[5]!).OfType<StepRef>(), r => r.Id == outlet.Id);
        Assert.DoesNotContain(ifc.OfType("IFCRELCONTAINEDINSPATIALSTRUCTURE"), r => ((List<object?>)r[4]!).OfType<StepRef>().Any(x => x.Id == outlet.Id));
        // The box itself stays in the storey.
        Assert.Contains(ifc.OfType("IFCRELCONTAINEDINSPATIALSTRUCTURE"), r => ((List<object?>)r[4]!).OfType<StepRef>().Any(x => x.Id == jb.Id));
        Assert.NotNull(f.Model.Get(socket));
    }
}
