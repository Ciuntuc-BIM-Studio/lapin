using System.Text.Json.Nodes;
using Lapin.Architecture;
using Lapin.Geometry;
using Lapin.Ifc;
using Lapin.Mep;
using Lapin.Model;
using Lapin.Platform;
using Lapin.Platform.Coordination;

namespace Lapin.Engine.Tests;

/// <summary>
/// Hosted MEP devices (forum topic 329, docs/plan-mep-hosted-devices.md, decisions 1500–1507): an outlet, switch or light kept on a
/// wall's face, a ceiling or a floor at its mounting height, following the host when it moves, turns, thickens, is split or goes;
/// a flush box's recess cut in its wall; switch legs drawn from a switch to its lights; IFC with the host relation and the circuit.
/// </summary>
public sealed class MepHostedDeviceTests
{
    static Fixture F() => new(new ArchitectureModule(), new MepModule());

    static string Device(Fixture f, string role, double x, double y, JsonObject? more = null)
    {
        var a = new JsonObject { ["role"] = role, ["storeyId"] = f.Storey, ["x"] = x, ["y"] = y };
        foreach (var (k, v) in more ?? []) a[k] = v?.DeepClone();
        return (string)f.Run("mep.placeDevice", a)!["id"]!;
    }

    static Entity E(Fixture f, string id) => f.Model.Get(id)!;

    [Fact]
    public void An_outlet_sits_on_the_wall_face_nearest_the_click_at_its_height_facing_the_room()
    {
        var f = F();
        var wall = f.Wall(0, 0, 6, 0);
        var o = Device(f, "outlet", 2, 0.4);
        var e = E(f, o);
        Assert.Equal(wall, e.Str("host"));
        Assert.Equal("left", e.Str("hostFace"));
        Assert.Equal(2, e.Num("along"), 6);
        var frame = Openings.FrameOf(f.Model, E(f, wall), 2);
        // Its back on the face (YMax: the left), its front to the room (+y): a fan's rotation for a front out of a left face.
        Assert.Equal(2, e.Num("x"), 6);
        Assert.Equal(frame.YMax + 0.02, e.Num("y"), 6);
        Assert.Equal(180, e.Num("rotation"), 6);
        // 0.30 m to its centre over the storey's level (no room there): its bottom at 0.26.
        Assert.Equal(0.30, e.Num("mount"), 6);
        Assert.Equal(0.26, e.Num("elevation"), 6);
        Assert.Equal("0.30 FFL", MepEquipmentSchedule.MountText(f.Model, e, Roles.Require("outlet")));
        // A device is a node of an electrical system, made when the project has none.
        Assert.Equal(Services.Electrical, Systems.Service(E(f, e.Str("systemId")!)));
        // The other side of the wall: the right face, facing −y.
        var r = E(f, Device(f, "switch", 3, -0.5));
        Assert.Equal("right", r.Str("hostFace"));
        Assert.Equal(frame.YMin - 0.02, r.Num("y"), 6);
        Assert.Equal(0, r.Num("rotation"), 6);
        Assert.Equal(1.10 - 0.04, r.Num("elevation"), 6);
    }

    [Fact]
    public void A_device_follows_its_wall_moved_turned_and_thickened_keeping_its_id()
    {
        var f = F();
        var wall = f.Wall(0, 0, 6, 0);
        var o = Device(f, "outlet", 2, 0.4);
        var y0 = E(f, o).Num("y");
        f.Run("element.transform", new JsonObject { ["ids"] = new JsonArray(wall), ["op"] = "move", ["by"] = new JsonArray(0, 1) });
        Assert.Equal(y0 + 1, E(f, o).Num("y"), 6);
        Assert.Equal(2, E(f, o).Num("x"), 6);
        f.Run("element.transform", new JsonObject { ["ids"] = new JsonArray(wall), ["op"] = "rotate", ["center"] = new JsonArray(0, 1), ["angle"] = 90 });
        var e = E(f, o);
        // (2, y0 + 1) turned a quarter about (0, 1): (−y0, 3).
        Assert.Equal(-y0, e.Num("x"), 6);
        Assert.Equal(3, e.Num("y"), 6);
        Assert.Equal(270, ((e.Num("rotation") % 360) + 360) % 360, 6);
        // Moved with its wall in one selection: carried once.
        f.Run("element.transform", new JsonObject { ["ids"] = new JsonArray(wall, o), ["op"] = "move", ["by"] = new JsonArray(1, 0) });
        Assert.Equal(1 - y0, E(f, o).Num("x"), 6);
        Assert.Equal(3, E(f, o).Num("y"), 6);
        // A thicker wall: the outlet stays on its face.
        var thick = f.Type("Thick", ("Brick", 0.4, true));
        var w2 = f.Wall(10, 0, 16, 0);
        var o2 = Device(f, "outlet", 12, 0.4);
        f.Run("architecture.updateWall", new JsonObject { ["id"] = w2, ["typeId"] = thick });
        var frame = Openings.FrameOf(f.Model, E(f, w2), 2);
        Assert.Equal(frame.YMax + 0.02, E(f, o2).Num("y"), 6);
        Assert.Equal(o2, E(f, o2).Id);
    }

    [Fact]
    public void A_device_moved_alone_slides_along_its_wall_and_a_lift_changes_its_mount()
    {
        var f = F();
        var wall = f.Wall(0, 0, 6, 0);
        var o = Device(f, "outlet", 2, 0.4);
        var y0 = E(f, o).Num("y");
        // Moved off the face: it slides along the wall and stays on its face.
        f.Run("element.transform", new JsonObject { ["ids"] = new JsonArray(o), ["op"] = "move", ["by"] = new JsonArray(1.5, 0.7) });
        var e = E(f, o);
        Assert.Equal(3.5, e.Num("along"), 6);
        Assert.Equal(3.5, e.Num("x"), 6);
        Assert.Equal(y0, e.Num("y"), 6);
        // Its height changed by its mount, or by its elevation as any node's.
        f.Run("element.update", new JsonObject { ["id"] = o, ["attrs"] = new JsonObject { ["mount"] = 1.1 } });
        Assert.Equal(1.06, E(f, o).Num("elevation"), 6);
        f.Run("element.update", new JsonObject { ["id"] = o, ["attrs"] = new JsonObject { ["elevation"] = 0.56 } });
        Assert.Equal(0.6, E(f, o).Num("mount"), 6);
        Assert.Equal(wall, E(f, o).Str("host"));
    }

    [Fact]
    public void A_split_wall_keeps_its_devices_on_the_part_they_fall_on_and_a_deleted_one_lets_them_go()
    {
        var f = F();
        var wall = f.Wall(0, 0, 6, 0);
        var a = Device(f, "outlet", 1, 0.4);
        var b = Device(f, "outlet", 5, 0.4);
        var parts = (JsonArray)f.Run("element.split", new JsonObject { ["id"] = wall, ["at"] = new JsonArray(3, 0) })!["ids"]!;
        var second = (string)parts[1]!;
        Assert.Equal(wall, E(f, a).Str("host"));
        Assert.Equal(1, E(f, a).Num("along"), 6);
        Assert.Equal(second, E(f, b).Str("host"));
        Assert.Equal(2, E(f, b).Num("along"), 6);
        Assert.Equal(5, E(f, b).Num("x"), 6);
        // Its host deleted: it stays where it is, unhosted; undo brings the host back with it.
        var at = (E(f, b).Num("x"), E(f, b).Num("y"), E(f, b).Num("elevation"));
        f.Run("element.delete", new JsonObject { ["ids"] = new JsonArray(second) });
        var e = E(f, b);
        Assert.Null(e.Str("host"));
        Assert.Equal(at, (e.Num("x"), e.Num("y"), e.Num("elevation")));
        f.Session.Undo();
        Assert.Equal(second, E(f, b).Str("host"));
    }

    [Fact]
    public void A_ceiling_light_hangs_under_its_ceiling_and_follows_its_height()
    {
        var f = F();
        var c = (string)f.Run("architecture.addCeiling", new JsonObject
        {
            ["storeyId"] = f.Storey, ["points"] = new JsonArray(new JsonArray(0, 0), new JsonArray(4, 0), new JsonArray(4, 4), new JsonArray(0, 4)), ["height"] = 2.6,
        })!["id"]!;
        var light = Device(f, "light", 2, 2);
        var e = E(f, light);
        Assert.Equal(c, e.Str("host"));
        Assert.Equal("under", e.Str("hostFace"));
        // Its top against the underside: 2.6 − its 0.10 m.
        Assert.Equal(2.5, e.Num("elevation"), 6);
        f.Run("architecture.updateCeiling", new JsonObject { ["id"] = c, ["height"] = 2.4 });
        Assert.Equal(2.3, E(f, light).Num("elevation"), 6);
        // A pendant: hung 0.5 m under it.
        f.Run("element.update", new JsonObject { ["id"] = light, ["attrs"] = new JsonObject { ["mount"] = 0.5 } });
        Assert.Equal(1.8, E(f, light).Num("elevation"), 6);
    }

    [Fact]
    public void A_flush_box_cuts_its_recess_in_its_wall()
    {
        var f = F();
        var wall = f.Wall(0, 0, 6, 0);
        var o = Device(f, "outlet", 2, 0.4, new JsonObject { ["recess"] = true });
        var p = Assert.Single(Provisions.Of(f.Model, f.Session.Catalog, E(f, wall)), x => x.SourceId == o);
        Assert.Equal(OpeningVoids.Rectangle, p.Shape);
        Assert.Equal(0.05, p.Depth, 6);
        var b = Measure.Bounds(p.Void)!.Value;
        var frame = Openings.FrameOf(f.Model, E(f, wall), 2);
        Assert.Equal(frame.YMax, b.Max.Y, 6);
        Assert.Equal(frame.YMax - 0.05, b.Min.Y, 6);
        Assert.Equal(0.30, (b.Min.Z + b.Max.Z) / 2, 6);
        // Without the flag, no recess.
        f.Run("element.update", new JsonObject { ["id"] = o, ["attrs"] = new JsonObject { ["recess"] = false } });
        Assert.DoesNotContain(Provisions.Of(f.Model, f.Session.Catalog, E(f, wall)), x => x.SourceId == o);
    }

    [Fact]
    public void A_recess_builds_again_its_own_wall_alone_and_a_far_wall_reads_no_device()
    {
        var f = F();
        var near = f.Wall(0, 0, 6, 0);
        var far = f.Wall(20, 0, 26, 0);
        double Volume(string id) => f.Session.Geometry(id)!.Parts.Sum(p => Measure.Volume(p.Solid));
        static HashSet<string> Built(Diff d) => d.Render.Select(r => r.NodeId).ToHashSet();
        var full = Volume(near);
        // The electrical system made first (a new system is read by every wall's provisions).
        Device(f, "outlet", 12, 5, new JsonObject { ["host"] = "none" });
        // A flush box cuts its own wall, built again; the far wall is not, and does not depend on it.
        var d = f.Session.Execute("mep.placeDevice", new JsonObject { ["role"] = "outlet", ["storeyId"] = f.Storey, ["x"] = 2, ["y"] = 0.4, ["recess"] = true }, out var placed);
        var o = (string)placed!["id"]!;
        Assert.Contains(near, Built(d));
        Assert.DoesNotContain(far, Built(d));
        Assert.True(Volume(near) < full - 1e-4);
        Assert.DoesNotContain(far, f.Session.Reader.DependentsOf(o));
        // Its recess let go: its wall whole again, the far one untouched.
        d = f.RunDiff("element.update", new JsonObject { ["id"] = o, ["attrs"] = new JsonObject { ["recess"] = false } });
        Assert.Contains(near, Built(d));
        Assert.DoesNotContain(far, Built(d));
        Assert.Equal(full, Volume(near), 6);
        // Put on the far wall with its recess: that wall is built again and cut, the first stays whole.
        f.Run("element.update", new JsonObject { ["id"] = o, ["attrs"] = new JsonObject { ["recess"] = true } });
        Assert.True(Volume(near) < full - 1e-4);
        d = f.RunDiff("mep.setHost", new JsonObject { ["ids"] = new JsonArray(o), ["host"] = far });
        Assert.Contains(far, Built(d));
        Assert.Contains(near, Built(d));
        Assert.True(Volume(far) < full - 1e-4);
        Assert.Equal(full, Volume(near), 6);
    }

    /// <summary>
    /// A wall reads only the devices hosted on it, under a key stamped by their versions: a run's edit away from the walls builds
    /// none of them again, and an undo or a redo of a wall's edit takes the builds the walls had (EditingSpeedTests, decision 1503).
    /// </summary>
    [Fact]
    public void A_run_edit_builds_no_wall_by_its_recesses_and_an_undo_takes_the_walls_earlier_builds()
    {
        var f = F();
        var s = f.Session;
        s.Tuning = SessionTuning.Desktop with { MemoFromEntities = 0 };
        var near = f.Wall(0, 0, 6, 0);
        var far = f.Wall(20, 0, 26, 0);
        static HashSet<string> Built(Diff d) => d.Render.Select(r => r.NodeId).ToHashSet();
        // The far wall's first: the near wall's last build is then after every element added on the storey (its containment is read).
        Device(f, "outlet", 22, 0.4, new JsonObject { ["recess"] = true });
        var o = Device(f, "outlet", 2, 0.4, new JsonObject { ["recess"] = true });
        // A wall's edit undone and done again: the walls' earlier builds, recesses and all, are taken back, none made
        // (before any run: a host's build that looked round it at the runs is not kept while there are runs, Session.StampOf).
        s.Execute("architecture.updateWall", new JsonObject { ["id"] = near, ["height"] = 2.5 }, out _);
        var made = s.BuildsMade;
        s.Undo();
        Assert.Equal(made, s.BuildsMade);
        s.Redo();
        Assert.Equal(made, s.BuildsMade);
        var system = E(f, o).Str("systemId")!;
        var run = (string)f.Run("mep.drawRun", new JsonObject { ["systemId"] = system, ["points"] = MepFixture.Pts((10, 5), (14, 5)), ["pair"] = false })!["id"]!;
        // The run moved, by neither wall: no wall is built again.
        var d = s.Edit("move run", e =>
        {
            var x = e.Model.Get(run)!;
            var a = x.CloneAttrs();
            a["points"] = MepFixture.Pts((10, 6), (14, 6));
            e.Replace(x.With(attrs: a));
        });
        Assert.Contains(run, Built(d));
        Assert.DoesNotContain(near, Built(d));
        Assert.DoesNotContain(far, Built(d));
        Assert.DoesNotContain(near, s.Reader.DependentsOf(run));
        // The recess still told apart: let go, its wall is built again (and only it).
        d = f.RunDiff("element.update", new JsonObject { ["id"] = o, ["attrs"] = new JsonObject { ["recess"] = false } });
        Assert.Contains(near, Built(d));
        Assert.DoesNotContain(far, Built(d));
        Assert.True(s.BuildsMade > made);
    }

    [Fact]
    public void A_switch_leg_draws_arcs_to_its_lights_that_follow_them()
    {
        var f = F();
        f.Wall(0, 0, 6, 0);
        var sw = Device(f, "switch", 1, 0.4);
        var l1 = Device(f, "light", 2, 2, new JsonObject { ["host"] = "none" });
        var l2 = Device(f, "light", 4, 2, new JsonObject { ["host"] = "none" });
        f.Run("mep.switchLights", new JsonObject { ["switchId"] = sw, ["lightIds"] = new JsonArray(l2, l1) });
        var s = E(f, sw);
        Assert.Equal("a", s.Str("legLetter"));
        var legs = SwitchLegs.Arcs(f.Model, s);
        // Chained from the nearest: switch → light 1 → light 2.
        Assert.Equal(2, legs.Count);
        Assert.Equal(l1, legs[0].To);
        Assert.Equal(l2, legs[1].To);
        var g = ((IQueryContext)f.Session.Reader).Geometry(sw)!;
        Assert.Contains(g.Plan!, i => i.Sub == SwitchLegs.Sub && i.Style?.Pattern == "dashed");
        Assert.Contains(g.Plan!, i => i.Kind == "text" && i.Text == "a");
        // A light moved: its arc ends where it is now.
        f.Run("element.transform", new JsonObject { ["ids"] = new JsonArray(l1), ["op"] = "move", ["by"] = new JsonArray(0, 1) });
        var g2 = ((IQueryContext)f.Session.Reader).Geometry(sw)!;
        Assert.Contains(g2.Plan!, i => i.Sub == SwitchLegs.Sub && i.Points.Any(q => (q - new Vec2(2, 3)).Length < 1e-6));
        // A light deleted: it is out of the leg.
        f.Run("element.delete", new JsonObject { ["ids"] = new JsonArray(l2) });
        Assert.Single(SwitchLegs.Arcs(f.Model, E(f, sw)));
        f.Run("mep.unswitch", new JsonObject { ["switchId"] = sw });
        Assert.Empty(SwitchLegs.Arcs(f.Model, E(f, sw)));
    }

    [Fact]
    public void A_reflected_ceiling_plan_draws_lights_and_switches_with_legs_but_not_outlets()
    {
        var f = F();
        f.Wall(0, 0, 6, 0);
        var o = Device(f, "outlet", 2, 0.4);
        var l = Device(f, "light", 2, 2, new JsonObject { ["host"] = "none" });
        var view = new Entity("v", "LapinView", "RCP", new JsonObject { ["look"] = "up" });
        var plan = new Entity("p", "LapinView", "Plan", new JsonObject());
        var pv = new MepPlanInView();
        IReadOnlyList<PlanItem> Items(string id) => ((IQueryContext)f.Session.Reader).Geometry(id)!.Plan!;
        Assert.DoesNotContain(pv.PlanIn(f.Model, view, E(f, o), Items(o)), i => i.Kind != "hit");
        Assert.Contains(pv.PlanIn(f.Model, view, E(f, l), Items(l)), i => i.Kind == "symbol");
        Assert.Contains(pv.PlanIn(f.Model, plan, E(f, o), Items(o)), i => i.Kind == "symbol");
    }

    [Fact]
    public void The_ifc_says_what_a_device_is_mounted_on_and_writes_its_switch_leg_as_a_lighting_circuit()
    {
        var f = F();
        var wall = f.Wall(0, 0, 6, 0);
        var o = Device(f, "outlet", 2, 0.4);
        var sw = Device(f, "switch", 1, 0.4);
        var l = Device(f, "light", 2, 2, new JsonObject { ["host"] = "none" });
        f.Run("mep.switchLights", new JsonObject { ["switchId"] = sw, ["lightIds"] = new JsonArray(l) });
        var ms = new MemoryStream();
        IfcExport.Write(f.Session, ms, "devices.ifc");
        var ifc = StepFile.Read(ms.ToArray());
        var outlet = Assert.Single(ifc.OfType("IFCOUTLET"));
        var mounted = ifc.OfType("IFCRELCONNECTSELEMENTS").Where(r => StepFile.Decode((string)r[2]!) == HostedDevices.Relation).ToList();
        Assert.Equal(2, mounted.Count);
        Assert.Contains(mounted, r => r[6] is StepRef by && by.Id == outlet.Id);
        var circuit = Assert.Single(ifc.OfType("IFCDISTRIBUTIONCIRCUIT"));
        Assert.Equal("LIGHTING", ((StepEnum)circuit[6]!).Value);
        Assert.Single(ifc.OfType("IFCSWITCHINGDEVICE"));
        Assert.Single(ifc.OfType("IFCLIGHTFIXTURE"));
        // Read back: the outlet is hosted on the wall again, the switch still switches the light.
        var path = Path.Combine(Path.GetTempPath(), $"devices-{Guid.NewGuid():N}.ifc");
        File.WriteAllBytes(path, ms.ToArray());
        try
        {
            var g = F();
            IfcImport.Run(g.Session, path, null, out _);
            var back = g.Model.Get(o)!;
            Assert.Equal(wall, back.Str("host"));
            Assert.Equal(new[] { l }, SwitchLegs.LightsOf(g.Model.Get(sw)!));
        }
        finally { File.Delete(path); }
    }

    [Fact]
    public void A_command_touching_no_host_leaves_hosted_devices_as_they_are()
    {
        var f = F();
        f.Wall(0, 0, 6, 0);
        var other = f.Wall(0, 5, 6, 5);
        var o = Device(f, "outlet", 2, 0.4);
        var before = E(f, o);
        f.Run("element.transform", new JsonObject { ["ids"] = new JsonArray(other), ["op"] = "move", ["by"] = new JsonArray(0, 1) });
        Assert.Same(before, E(f, o));
    }
}
