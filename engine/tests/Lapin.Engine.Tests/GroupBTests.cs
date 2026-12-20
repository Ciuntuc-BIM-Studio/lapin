using System.Text.Json.Nodes;
using Lapin.Architecture;
using Lapin.Architecture.Stairs;
using Lapin.Drafting;
using Lapin.Drafting.Cad;
using Lapin.Mep;
using Lapin.Model;
using Lapin.Platform;
using Xunit;

namespace Lapin.Engine.Tests;

/// <summary>The Group B quick completions (PR #271): LAYERVIS Greyed, TRIM's erase, the leg letter's size and offset, more device kinds, a stair's own rules.</summary>
public class GroupBTests
{
    static JsonArray J(double x, double y) => [x, y];
    static JsonObject Line(double x1, double y1, double x2, double y2) => new() { ["type"] = "line", ["a"] = J(x1, y1), ["b"] = J(x2, y2) };
    static string Id(JsonNode? r) => (string)r!["id"]!;
    static JsonObject Drawing(Fixture f, string view) => (JsonObject)f.Session.Query("view.drawing", new JsonObject { ["id"] = view })!;

    [Fact]
    public void A_greyed_layer_round_trips_and_draws_its_shapes_and_their_fills_in_the_halftone()
    {
        var back = CadLayer.From(new CadLayer("Notes", Greyed: true, Locked: true).ToJson())!;
        Assert.True(back.Greyed);
        Assert.True(back.Locked);
        Assert.Null(new CadLayer("Plain").ToJson()["greyed"]);

        var f = new Fixture(new ArchitectureModule(), new DraftingModule());
        var plan = Id(f.Run("view.create", new JsonObject { ["kind"] = "plan", ["storeyId"] = f.Storey }));
        f.Run("drafting.setLayer", new JsonObject { ["name"] = "A-NOTE", ["color"] = "#c0392b" });
        f.Run("drafting.draw", new JsonObject { ["viewId"] = plan, ["layer"] = "A-NOTE", ["shapes"] = new JsonArray(Line(0, 0, 4, 0)) });
        f.Run("drafting.draw", new JsonObject
        {
            ["viewId"] = plan, ["layer"] = "A-NOTE", ["infill"] = new JsonObject { ["pattern"] = "SOLID", ["background"] = "#ff0000" },
            ["shape"] = new JsonObject { ["type"] = "circle", ["c"] = J(2, 2), ["r"] = 1 },
        });
        string Stroke() => (string)Drawing(f, plan)["pens"]!.AsArray().OfType<JsonObject>().First(p => (string)p["layer"]! == "A-NOTE")["stroke"]!;
        Assert.Equal("#c0392b", Stroke());
        Assert.Contains("#ff0000", Drawing(f, plan).ToJsonString());
        f.Run("drafting.setLayer", new JsonObject { ["name"] = "A-NOTE", ["visible"] = true, ["locked"] = true, ["greyed"] = true });
        Assert.NotEqual("#c0392b", Stroke());
        Assert.DoesNotContain("#ff0000", Drawing(f, plan).ToJsonString());
        // Visible again: its own colours back.
        f.Run("drafting.setLayer", new JsonObject { ["name"] = "A-NOTE", ["locked"] = false, ["greyed"] = false });
        Assert.Equal("#c0392b", Stroke());
    }

    [Fact]
    public void Trim_erases_a_shape_nothing_crosses_when_asked_and_refuses_it_otherwise()
    {
        var f = new Fixture(new ArchitectureModule(), new DraftingModule());
        var plan = Id(f.Run("view.create", new JsonObject { ["kind"] = "plan", ["storeyId"] = f.Storey }));
        var line = (string)f.Run("drafting.draw", new JsonObject { ["viewId"] = plan, ["shapes"] = new JsonArray(Line(20, 20, 24, 20)) })!["ids"]![0]!;
        Assert.Throws<CommandException>(() => f.Run("drafting.trim", new JsonObject { ["id"] = line, ["at"] = J(22, 20) }));
        Assert.NotNull(f.Model.Get(line));
        var r = f.Run("drafting.trim", new JsonObject { ["id"] = line, ["at"] = J(22, 20), ["deleteIfNoCrossing"] = true })!;
        Assert.True((bool)r["deleted"]!);
        Assert.Null(f.Model.Get(line));
        // One undo step.
        f.Session.Undo();
        Assert.NotNull(f.Model.Get(line));
    }

    [Fact]
    public void The_leg_letter_takes_its_size_and_offset_in_paper_mm_set_by_its_command()
    {
        var f = new Fixture(new ArchitectureModule(), new MepModule());
        f.Wall(0, 0, 6, 0);
        string Device(string role, double x, double y, JsonObject? more = null)
        {
            var a = new JsonObject { ["role"] = role, ["storeyId"] = f.Storey, ["x"] = x, ["y"] = y };
            foreach (var (k, v) in more ?? []) a[k] = v?.DeepClone();
            return Id(f.Run("mep.placeDevice", a));
        }
        var sw = Device("switch", 1, 0.4);
        var light = Device("light", 2, 2, new JsonObject { ["host"] = "none" });
        f.Run("mep.switchLights", new JsonObject { ["switchId"] = sw, ["lightIds"] = new JsonArray(light) });
        PlanItem Letter() => ((IQueryContext)f.Session.Reader).Geometry(sw)!.Plan!.First(i => i.Kind == "text" && i.Text == "a");
        var at = Nodes.Position(f.Model.Get(sw)!);
        var before = Letter();
        Assert.Equal(0.125, before.TextHeight, 6); // 2.5 mm at 1:50, as before
        Assert.Equal(at.X + 0.1, before.Points[0].X, 6);

        f.Run("mep.legLetterStyle", new JsonObject { ["switchId"] = sw, ["size"] = 5.0, ["offset"] = new JsonArray(4.0, -3.0) });
        var after = Letter();
        Assert.Equal(0.25, after.TextHeight, 6); // 5 mm at 1:50
        Assert.Equal(at.X + 0.20, after.Points[0].X, 6);
        Assert.Equal(at.Y - 0.15, after.Points[0].Y, 6);
        Assert.Throws<CommandException>(() => f.Run("mep.legLetterStyle", new JsonObject { ["switchId"] = sw, ["size"] = 40 }));
        f.Run("mep.legLetterStyle", new JsonObject { ["switchId"] = sw, ["size"] = null, ["offset"] = null });
        Assert.Equal(0.125, Letter().TextHeight, 6);
        f.Session.Undo();
        Assert.Equal(0.25, Letter().TextHeight, 6);
    }

    [Fact]
    public void The_new_switch_and_light_kinds_place_with_symbols_of_their_own()
    {
        foreach (var key in new[] { "switch2Way", "switchIntermediate", "pushButton", "spotlight", "trackLight", "ceilingPanel", "emergencyLight", "floodlight" })
            Assert.NotNull(DeviceTypes.Kind(key));
        var f = new Fixture(new ArchitectureModule(), new MepModule());
        f.Wall(0, 0, 8, 0);
        int Strokes(string kind, double x)
        {
            var id = Id(f.Run("mep.placeDevice", new JsonObject { ["kind"] = kind, ["storeyId"] = f.Storey, ["x"] = x, ["y"] = 0.4 }));
            Assert.Equal("IfcSwitchingDevice", f.Model.Get(id)!.Class);
            return ((IQueryContext)f.Session.Reader).Geometry(id)!.Plan!.Count(i => i.Kind == "symbol");
        }
        var oneWay = Strokes("switch", 1);
        var twoWay = Strokes("switch2Way", 2);
        var intermediate = Strokes("switchIntermediate", 3);
        Assert.True(twoWay > oneWay);
        Assert.True(intermediate > twoWay);
        Assert.Equal(2, Strokes("pushButton", 4));
    }

    [Fact]
    public void A_stairs_own_rules_go_over_its_types_and_keep_the_rest_of_them()
    {
        var spiral = StairSpec.Default().Rules with { InnerTreadMin = 0.1, InnerTreadAt = 0.27 };
        var own = StairBuilder.OwnRules(spiral, new JsonObject { ["headroom"] = 2.2 })!;
        Assert.Equal(2.2, own.Headroom, 6);
        Assert.Equal(0.1, own.InnerTreadMin, 6);
        Assert.Equal(0.27, own.InnerTreadAt, 6);
        Assert.Equal(spiral.RiserMax, own.RiserMax, 6);
        // An override that no longer reads over its type's (a least value above the type's most): the type's rules, no exception.
        Assert.Null(StairBuilder.OwnRules(StairRules.Residential, new JsonObject { ["riserMin"] = 0.2 }));
        Assert.Null(StairBuilder.OwnRules(spiral, null));
    }

    [Fact]
    public void UpdateStair_stores_checks_and_clears_a_stairs_own_rules()
    {
        var f = new Fixture(new ArchitectureModule());
        var type = Id(f.Run("architecture.createStairType", new JsonObject { ["spec"] = StairSpec.Default().ToJson() }));
        var stair = Id(f.Run("architecture.addStair", new JsonObject { ["storeyId"] = f.Storey, ["typeId"] = type, ["x"] = 0, ["y"] = 0, ["x2"] = 1, ["y2"] = 0 }));
        StairRules Rules() => StairBuilder.SpecOf(f.Model, f.Model.Get(stair)!).Rules;
        var typeRules = Rules();
        f.Run("architecture.updateStair", new JsonObject { ["id"] = stair, ["rules"] = new JsonObject { ["treadMin"] = 0.24 } });
        Assert.Equal(0.24, Rules().TreadMin, 6);
        Assert.Equal(typeRules.RiserMax, Rules().RiserMax, 6);
        // A least value above its most is refused, and nothing changes.
        Assert.Throws<CommandException>(() => f.Run("architecture.updateStair", new JsonObject { ["id"] = stair, ["rules"] = new JsonObject { ["riserMin"] = 0.29 } }));
        Assert.Equal(0.24, Rules().TreadMin, 6);
        // The type's rules changed so the override no longer reads (its least riser above the type's new most): the stair keeps
        // its type's rules, no exception, and the override can still be cleared.
        f.Run("architecture.updateStair", new JsonObject { ["id"] = stair, ["rules"] = new JsonObject { ["riserMin"] = 0.17 } });
        var lower = StairSpec.Default() with { Rules = StairSpec.Default().Rules with { RiserMin = 0.14, RiserMax = 0.16, RiserTarget = 0.16 } };
        f.Run("architecture.updateStairType", new JsonObject { ["id"] = type, ["spec"] = lower.ToJson() });
        Assert.Equal(0.16, Rules().RiserMax, 6);
        Assert.Equal(0.14, Rules().RiserMin, 6);
        var check = (JsonObject)f.Session.Query("architecture.stairCheck", new JsonObject { ["id"] = stair })!;
        Assert.True((bool)check["rulesSetAside"]!);
        Assert.Equal(0.16, (double)check["typeRules"]!["riserMax"]!, 6);
        Assert.Null(check["typeRules"]!["set"]);
        f.Run("architecture.updateStair", new JsonObject { ["id"] = stair, ["rules"] = null });
        Assert.Null(f.Model.Get(stair)!.Attrs["rules"]);
    }
}
