using System.Text.Json.Nodes;
using Lapin.Architecture.Stairs;
using Lapin.Drafting.Cad;
using Lapin.Mep;
using Lapin.Model;
using Lapin.Platform;
using Xunit;

namespace Lapin.Engine.Tests;

public class GroupBTests
{
    static IModelView StoreWith(params Entity[] entities)
    {
        var h = new History(new ModelStore());
        h.Execute("seed", tx => { foreach (var e in entities) tx.Add(e); });
        return h.Store;
    }

    [Fact]
    public void CadLayer_supports_greyed_flag_roundtrip()
    {
        var layer = new CadLayer("Notes", Greyed: true, Locked: true);
        var json = layer.ToJson();
        Assert.True(json["greyed"]!.GetValue<bool>());
        var back = CadLayer.From(json)!;
        Assert.True(back.Greyed);
        Assert.True(back.Locked);
        Assert.True(back.Visible);
    }

    [Fact]
    public void ViewStyles_persists_silhouette_lines_weight_and_mep_open_ports()
    {
        var style = new ViewStyles.Style("s1", "Test", "Architecture", "all", true, false,
            SilhouetteLines: false, SilhouetteWeight: 0.5, MepOpenPorts: true);
        var json = style.ToJson();
        Assert.False(json["silhouetteLines"]!.GetValue<bool>());
        Assert.Equal(0.5, json["silhouetteWeight"]!.GetValue<double>());
        Assert.True(json["mepOpenPorts"]!.GetValue<bool>());

        var parsed = ViewStyles.Style.From(json);
        Assert.False(parsed.SilhouetteLines);
        Assert.Equal(0.5, parsed.SilhouetteWeight);
        Assert.True(parsed.MepOpenPorts);
    }

    [Fact]
    public void DeviceTypes_includes_extended_switches_and_luminaires_catalog()
    {
        foreach (var key in new[] { "switch2Way", "switchIntermediate", "pushButton", "motionSensor", "spotlight", "trackLight", "ceilingPanel", "emergencyLight", "floodlight" })
            Assert.NotNull(DeviceTypes.Kind(key));
    }

    [Fact]
    public void SwitchLegs_honours_custom_letter_size_and_offset()
    {
        var swAttrs = new JsonObject
        {
            ["role"] = "switch",
            ["systemId"] = "sys1",
            ["at"] = new JsonArray(0.0, 0.0),
            ["lights"] = new JsonArray("light1"),
            ["legLetter"] = "a",
            ["legLetterSize"] = 5.0,
            ["legLetterOffset"] = new JsonArray(4.0, -3.0),
        };
        var ltAttrs = new JsonObject { ["role"] = "light", ["systemId"] = "sys1", ["at"] = new JsonArray(2.0, 0.0) };
        var m = StoreWith(
            new Entity("sw1", "IfcSwitchingDevice", "Switch 1", swAttrs),
            new Entity("light1", "IfcLightFixture", "Light 1", ltAttrs));

        var items = SwitchLegs.Plan(m, m.Get("sw1")!, "#111111");
        var texts = items.Where(i => i.Kind == "text").ToList();
        Assert.Equal(2, texts.Count);
        // 5.0 mm at 1:50 = 0.25 m
        Assert.Equal(0.25, texts[0].TextHeight, 5);
        // Offset [4.0, -3.0] mm at 1:50 = [0.20, -0.15] m from (0,0)
        Assert.Equal(0.20, texts[0].Points[0].X, 5);
        Assert.Equal(-0.15, texts[0].Points[0].Y, 5);
    }

    [Fact]
    public void StairBuilder_SpecOf_applies_per_stair_flexible_rules_override()
    {
        var stair = new Entity("st1", IfcClass.Stair, "Stair 1", new JsonObject
        {
            ["rules"] = new JsonObject { ["riserMax"] = 0.21, ["treadMin"] = 0.22 }
        });
        var m = StoreWith(stair);

        var spec = StairBuilder.SpecOf(m, stair);
        Assert.Equal(0.21, spec.Rules.RiserMax, 5);
        Assert.Equal(0.22, spec.Rules.TreadMin, 5);
    }

    [Fact]
    public void Groups_parent_hierarchy_and_children_queries()
    {
        var m = StoreWith(
            new Entity("gParent", Groups.Class, "Parent", new JsonObject()),
            new Entity("gChild", Groups.Class, "Child", new JsonObject { ["parentId"] = "gParent" }));

        Assert.Equal("gParent", Groups.ParentOf(m, "gChild"));
        Assert.Null(Groups.ParentOf(m, "gParent"));
        Assert.Single(Groups.ChildrenOf(m, "gParent"), e => e.Id == "gChild");
    }
}
