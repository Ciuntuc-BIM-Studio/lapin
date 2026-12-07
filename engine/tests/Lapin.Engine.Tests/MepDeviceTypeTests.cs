using System.Text;
using System.Text.Json.Nodes;
using Lapin.Architecture;
using Lapin.Ifc;
using Lapin.Mep;
using Lapin.Model;
using Lapin.Platform;
using Lapin.Platform.Coordination;

namespace Lapin.Engine.Tests;

/// <summary>
/// Device types (forum topic 329, S3, decision 1507): a type's size, height, mounting and flush box used by its devices, its
/// own value losing to the device's; a type changed moves every device of it; bodies and symbols by kind; IFC types.
/// </summary>
public sealed class MepDeviceTypeTests
{
    static Fixture F() => new(new ArchitectureModule(), new MepModule());

    static string Device(Fixture f, JsonObject a)
    {
        a["storeyId"] = f.Storey;
        return (string)f.Run("mep.placeDevice", a)!["id"]!;
    }

    static Entity E(Fixture f, string id) => f.Model.Get(id)!;

    [Fact]
    public void A_typed_device_takes_its_types_size_height_and_mounting_and_its_own_value_wins()
    {
        var f = F();
        f.Wall(0, 0, 6, 0);
        var o = Device(f, new JsonObject { ["kind"] = "doubleSocket", ["x"] = 2, ["y"] = 0.4 });
        var e = E(f, o);
        var type = DeviceTypes.TypeOf(f.Model, e)!;
        Assert.Equal("Double socket outlet", type.Name);
        Assert.Equal("IfcOutlet", e.Class);
        Assert.Null(e.NumOrNull("mount"));
        Assert.Equal(0.152, Nodes.Size(f.Model, e, Nodes.RoleOf(e)!).X, 6);
        Assert.Equal(0.30 - 0.043, e.Num("elevation"), 6);
        // The type changed: every device of it follows; a device with its own height keeps it.
        var other = Device(f, new JsonObject { ["typeId"] = type.Id, ["x"] = 4, ["y"] = 0.4, ["mount"] = 1.1 });
        f.Run("mep.updateDeviceType", new JsonObject { ["id"] = type.Id, ["spec"] = new JsonObject { ["mount"] = 0.45 } });
        Assert.Equal(0.45 - 0.043, E(f, o).Num("elevation"), 6);
        Assert.Equal(1.1 - 0.043, E(f, other).Num("elevation"), 6);
        // Its plate is on the wall's face with two sockets; its symbol is the double outlet's.
        var g = ((IQueryContext)f.Session.Reader).Geometry(o)!;
        Assert.Contains(g.Parts, p => p.Key == "plate");
        Assert.Equal(2, g.Parts.Count(p => p.Key?.StartsWith("socket:") == true));
        var single = Device(f, new JsonObject { ["kind"] = "socket", ["x"] = 5, ["y"] = 0.4 });
        var gs = ((IQueryContext)f.Session.Reader).Geometry(single)!;
        Assert.Equal(gs.Plan!.Count(i => i.Kind == "symbol") + 1, g.Plan!.Count(i => i.Kind == "symbol"));
    }

    [Fact]
    public void A_ceiling_type_goes_under_the_ceiling_and_a_socket_type_cuts_its_flush_box()
    {
        var f = F();
        var wall = f.Wall(0, 0, 6, 0);
        f.Run("architecture.addCeiling", new JsonObject
        {
            ["storeyId"] = f.Storey, ["points"] = new JsonArray(new JsonArray(0, 0.2), new JsonArray(6, 0.2), new JsonArray(6, 4), new JsonArray(0, 4)), ["height"] = 2.6,
        });
        var d = E(f, Device(f, new JsonObject { ["kind"] = "downlight", ["x"] = 2, ["y"] = 2 }));
        Assert.Equal("under", d.Str("hostFace"));
        Assert.Equal(2.6 - 0.03, d.Num("elevation"), 6);
        Assert.Contains(((IQueryContext)f.Session.Reader).Geometry(d.Id)!.Parts, p => p.Key == "trim");
        var s = Device(f, new JsonObject { ["kind"] = "socket", ["x"] = 3, ["y"] = 0.4 });
        Assert.Single(Provisions.Of(f.Model, f.Session.Catalog, E(f, wall)), p => p.SourceId == s);
        f.Run("element.update", new JsonObject { ["id"] = s, ["attrs"] = new JsonObject { ["recess"] = false } });
        Assert.DoesNotContain(Provisions.Of(f.Model, f.Session.Catalog, E(f, wall)), p => p.SourceId == s);
        // A type of another role is refused.
        var light = DeviceTypes.TypeOf(f.Model, d)!;
        Assert.ThrowsAny<Exception>(() => f.Run("mep.setDeviceType", new JsonObject { ["ids"] = new JsonArray(s), ["typeId"] = light.Id }));
    }

    [Fact]
    public void The_ifc_writes_each_device_type_as_its_class_type()
    {
        var f = F();
        f.Wall(0, 0, 6, 0);
        Device(f, new JsonObject { ["kind"] = "switch2", ["x"] = 1, ["y"] = 0.4 });
        Device(f, new JsonObject { ["kind"] = "wallLight", ["x"] = 3, ["y"] = 0.4 });
        var ms = new MemoryStream();
        IfcExport.Write(f.Session, ms, "types.ifc", new IfcExportOptions());
        var ifc = Encoding.UTF8.GetString(ms.ToArray());
        Assert.Contains("IFCSWITCHINGDEVICETYPE(", ifc);
        Assert.Contains("IFCLIGHTFIXTURETYPE(", ifc);
        Assert.Contains("'Two-gang switch'", ifc);
    }

    [Fact]
    public void A_face_clicked_in_3D_hosts_the_device_at_the_height_clicked()
    {
        var f = F();
        var wall = f.Wall(0, 0, 6, 0);
        var frame = Openings.FrameOf(f.Model, E(f, wall), 2);
        var o = (string)f.Run("mep.placeDevice", new JsonObject { ["kind"] = "socket", ["host"] = wall, ["x"] = 2, ["y"] = frame.YMax, ["z"] = 1.2512 })!["id"]!;
        var e = E(f, o);
        Assert.Equal(wall, e.Str("host"));
        Assert.Equal("left", e.Str("hostFace"));
        Assert.Equal(1.25, e.Num("mount"), 6);
        Assert.Equal(f.Storey, Spatial.StoreyOf(f.Model, o)!.Id);
    }

    [Fact]
    public void A_3D_move_up_raises_a_hosted_device_by_its_mount()
    {
        var f = F();
        f.Wall(0, 0, 6, 0);
        var o = Device(f, new JsonObject { ["kind"] = "socket", ["x"] = 2, ["y"] = 0.4 });
        var z = E(f, o).Num("elevation");
        f.Run("element.transform", new JsonObject { ["ids"] = new JsonArray(o), ["op"] = "move", ["by"] = new JsonArray(0, 0), ["up"] = 0.2 });
        Assert.Equal(0.5, E(f, o).Num("mount"), 6);
        Assert.Equal(z + 0.2, E(f, o).Num("elevation"), 6);
    }

    [Fact]
    public void Tag_devices_writes_each_devices_height_once_and_the_tag_reads_a_new_height()
    {
        var f = new Fixture(new ArchitectureModule(), new Lapin.Drafting.DraftingModule(), new MepModule());
        f.Wall(0, 0, 6, 0);
        var o = Device(f, new JsonObject { ["kind"] = "socket", ["x"] = 2, ["y"] = 0.4 });
        Device(f, new JsonObject { ["kind"] = "switch", ["x"] = 4, ["y"] = 0.4 });
        var plan = (string)f.Run("view.create", new JsonObject { ["kind"] = "plan", ["storeyId"] = f.Storey, ["name"] = "Power" })!["id"]!;
        Assert.Equal("h=0.30 FFL", MepTags.MountText(f.Model, E(f, o)));
        Assert.Equal("+0.30", MepTags.MountLevel(f.Model, E(f, o)));
        Assert.Equal(2, (int)f.Run("mep.tagDevices", new JsonObject { ["viewId"] = plan })!["tagged"]!);
        Assert.Equal(0, (int)f.Run("mep.tagDevices", new JsonObject { ["viewId"] = plan })!["tagged"]!);
        f.Run("element.update", new JsonObject { ["id"] = o, ["attrs"] = new JsonObject { ["mount"] = 1.1 } });
        var tag = f.Model.OfClass(IfcClass.Annotation).Single(a => a.Str("element") == o);
        Assert.Equal("mep-device", tag.Str("tagType"));
        Assert.Equal("h=1.10 FFL", MepTags.MountText(f.Model, E(f, o)));
    }

    [Fact]
    public void Two_way_switching_pairs_two_switches_on_one_leg()
    {
        var f = F();
        f.Wall(0, 0, 8, 0);
        var a = Device(f, new JsonObject { ["kind"] = "switch", ["x"] = 1, ["y"] = 0.4 });
        var b = Device(f, new JsonObject { ["kind"] = "switch", ["x"] = 7, ["y"] = 0.4 });
        var l = Device(f, new JsonObject { ["kind"] = "pendant", ["host"] = "none", ["x"] = 4, ["y"] = 3 });
        f.Run("mep.switchLights", new JsonObject { ["switchId"] = a, ["lightIds"] = new JsonArray(l) });
        f.Run("mep.twoWay", new JsonObject { ["switchId"] = a, ["otherId"] = b });
        Assert.Equal(b, E(f, a).Str("twoWayWith"));
        Assert.Equal(a, E(f, b).Str("twoWayWith"));
        Assert.Equal("a", E(f, b).Str("legLetter"));
        var plan = ((IQueryContext)f.Session.Reader).Geometry(a)!.Plan!;
        // One arc to the light, one between the switches; the letter by the switch, its partner and the light.
        Assert.Equal(2, plan.Count(i => i.Sub == SwitchLegs.Sub && i.Kind == "symbol"));
        Assert.Equal(3, plan.Count(i => i.Sub == SwitchLegs.Sub && i.Kind == "text"));
        var circuit = new MepNetwork().Systems(f.Model).Single(s => s.Entity == "IFCDISTRIBUTIONCIRCUIT");
        Assert.Equal(new[] { a, b, l }, circuit.Members);
        f.Run("element.delete", new JsonObject { ["ids"] = new JsonArray(b) });
        Assert.Null(E(f, a).Str("twoWayWith"));
        Assert.Single(SwitchLegs.LightsOf(E(f, a)));
    }

    [Fact]
    public void A_plan_hides_device_subcategories_and_draws_devices_above_its_cut_as_it_says()
    {
        var f = F();
        f.Wall(0, 0, 8, 0);
        var sw = Device(f, new JsonObject { ["kind"] = "switch", ["x"] = 1, ["y"] = 0.4, ["mount"] = 1.5 });
        var o = Device(f, new JsonObject { ["kind"] = "socket", ["x"] = 3, ["y"] = 0.4 });
        var l = Device(f, new JsonObject { ["kind"] = "downlight", ["host"] = "none", ["x"] = 4, ["y"] = 3 });
        f.Run("mep.switchLights", new JsonObject { ["switchId"] = sw, ["lightIds"] = new JsonArray(l) });
        var plan = (string)f.Run("view.create", new JsonObject { ["kind"] = "plan", ["storeyId"] = f.Storey, ["name"] = "Lighting" })!["id"]!;
        var pv = new MepPlanInView();
        IReadOnlyList<PlanItem> In(string id) => pv.PlanIn(f.Model, f.Model.Get(plan)!, E(f, id), ((IQueryContext)f.Session.Reader).Geometry(id)!.Plan!);
        f.Run("view.graphics", new JsonObject { ["id"] = plan, ["category"] = "mep", ["sub"] = "power", ["value"] = new JsonObject { ["hidden"] = true } });
        Assert.Empty(In(o));
        Assert.Contains(In(sw), i => i.Sub == SwitchLegs.Sub);
        f.Run("view.graphics", new JsonObject { ["id"] = plan, ["category"] = "mep", ["sub"] = "switchLegs", ["value"] = new JsonObject { ["hidden"] = true } });
        Assert.DoesNotContain(In(sw), i => i.Sub == SwitchLegs.Sub);
        Assert.Contains(In(sw), i => i.Kind == "symbol");
        // The switch at 1.50 is above the plan's cut (1.20): whole by default, dashed or hidden as the plan says.
        Assert.DoesNotContain(In(sw), i => i.Style?.Pattern == "dashed");
        f.Run("mep.setDevicesAbove", new JsonObject { ["viewId"] = plan, ["mode"] = "dashed" });
        var cut = Lapin.Platform.Views.Range(f.Model, f.Model.Get(plan)!).Cut;
        Assert.True(E(f, sw).Num("elevation") > cut, $"the switch is above the cut ({cut})");
        Assert.Contains(In(sw), i => i.Kind == "symbol" && i.Style?.Pattern == "dashed");
        f.Run("mep.setDevicesAbove", new JsonObject { ["viewId"] = plan, ["mode"] = "hidden" });
        Assert.Empty(In(sw));
    }

    [Fact]
    public void Layout_helpers_put_outlets_along_a_wall_and_lights_in_a_room()
    {
        var f = F();
        var wall = f.Wall(0, 0, 6, 0);
        f.Wall(6, 0, 6, 4); f.Wall(6, 4, 0, 4); f.Wall(0, 4, 0, 0);
        var ids = (JsonArray)f.Run("mep.devicesAlongWall", new JsonObject { ["wallId"] = wall, ["count"] = 3, ["kind"] = "socket" })!["ids"]!;
        Assert.Equal(3, ids.Count);
        Assert.Equal(new[] { 1.0, 3.0, 5.0 }, ids.Select(i => Math.Round(E(f, (string)i!).Num("along"), 6)));
        Assert.All(ids, i => Assert.Equal(wall, E(f, (string)i!).Str("host")));
        var spaced = (JsonArray)f.Run("mep.devicesAlongWall", new JsonObject { ["wallId"] = wall, ["spacing"] = 2, ["from"] = 0.5, ["face"] = "right", ["kind"] = "socket" })!["ids"]!;
        Assert.Equal(3, spaced.Count);
        Assert.All(spaced, i => Assert.Equal("right", E(f, (string)i!).Str("hostFace")));
        f.Run("architecture.addRoom", new JsonObject { ["storeyId"] = f.Storey, ["x"] = 3, ["y"] = 2, ["name"] = "Office" });
        f.Run("architecture.addCeiling", new JsonObject { ["storeyId"] = f.Storey, ["x"] = 3, ["y"] = 2 });
        var lights = (JsonArray)f.Run("mep.lightsInRoom", new JsonObject { ["storeyId"] = f.Storey, ["x"] = 3, ["y"] = 2, ["rows"] = 2, ["columns"] = 3, ["kind"] = "downlight" })!["ids"]!;
        Assert.Equal(6, lights.Count);
        Assert.All(lights, i => Assert.Equal("under", E(f, (string)i!).Str("hostFace")));
    }
}
