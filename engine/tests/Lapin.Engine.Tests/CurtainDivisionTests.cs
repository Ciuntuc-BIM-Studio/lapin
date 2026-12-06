using System.Text.Json.Nodes;
using Lapin.Architecture;
using Lapin.Geometry;
using Lapin.Model;
using Lapin.Platform;

namespace Lapin.Engine.Tests;

/// <summary>
/// Forum topic 401 (Leo9idas, group C), decision 1253, docs/plan-curtain-systems.md "Rule-based grid divisions": a direction's grid
/// is a list of named divisions, each with its rule and where it begins and ends. The first keeps today's labels (and so every
/// key and GlobalId); a further division's lines are labelled by its id (b.1…), so changing one division never renames another's
/// lines; a line within a member's width of an earlier division's waits. A wall may take its own copy (D3), a division its own
/// member (D4).
/// </summary>
public class CurtainDivisionTests
{
    /// <summary>The default grid (bays at most 1.5 m) with a second division of 0.6 m from 3 m before the end to the end, along.</summary>
    static JsonObject Spec(Action<JsonObject>? more = null)
    {
        var spec = CurtainSpec.Default.ToJson();
        spec["u"]!["divisions"] = new JsonArray(new JsonObject
        {
            ["name"] = "Door bay", ["mode"] = "spacing", ["spacing"] = 0.6, ["justify"] = "start",
            ["start"] = new JsonObject { ["from"] = "end", ["at"] = 3 },
        });
        more?.Invoke(spec);
        return spec;
    }

    static (Fixture F, string Id, string Type) Wall(JsonObject spec, double length = 9)
    {
        var f = new Fixture();
        var type = (string)f.Run("architecture.createCurtainWallType", new JsonObject { ["name"] = "Shop front", ["spec"] = spec })!["id"]!;
        var id = (string)f.Run("architecture.addCurtainWall", new JsonObject { ["storeyId"] = f.Storey, ["x1"] = 0, ["y1"] = 0, ["x2"] = length, ["y2"] = 0, ["height"] = 3, ["typeId"] = type })!["id"]!;
        return (f, id, type);
    }

    static (Vec3 A, Vec3 B) Part(Fixture f, string id, string key) => Measure.Bounds(f.Session.Geometry(id)!.Parts.Single(p => p.Key == key).Solid)!.Value;
    static double Mid(Fixture f, string id, string key) { var (a, b) = Part(f, id, key); return (a.X + b.X) / 2; }
    static HashSet<string> Keys(Fixture f, string id) => f.Session.Geometry(id)!.Parts.Select(p => p.Key!).ToHashSet();
    static JsonObject Grid(Fixture f, string id) => (JsonObject)f.Session.Query("architecture.curtainGrid", new JsonObject { ["id"] = id })!;

    [Fact]
    public void One_division_over_the_whole_wall_is_todays_grid_its_json_and_its_layout_unchanged()
    {
        // A type of one division writes the JSON it always wrote (no id, name, ends or divisions).
        Assert.Equal("""{"mode":"max","spacing":1.5}""", CurtainSpec.Default.U.ToJson().ToJsonString());
        var parsed = CurtainSpec.From(CurtainSpec.Default.ToJson());
        Assert.True(parsed.U.Plainly);
        Assert.Equal(CurtainSpec.Default.ToJson().ToJsonString(), parsed.ToJson().ToJsonString());
        // An empty list of further divisions is the same grid: the same pieces, keys and places.
        var json = CurtainSpec.Default.ToJson();
        json["u"]!["divisions"] = new JsonArray();
        var a = CurtainWalls.Layout(CurtainSpec.Default, 6, 3);
        var b = CurtainWalls.Layout(CurtainSpec.From(json), 6, 3);
        Assert.Equal(a.Pieces, b.Pieces);
        Assert.Equal(a.U, b.U);
    }

    [Fact]
    public void A_second_division_lays_its_lines_over_its_stretch_only_labelled_by_its_id_and_keeps_to_the_end_when_the_wall_grows()
    {
        var (f, id, _) = Wall(Spec());
        var keys = Keys(f, id);
        // The first division (1.5 m bays): lines 1 … 5 at 1.5 … 7.5, its keys as ever.
        Assert.Equal(7.5, Mid(f, id, "mullion:5"), 6);
        // The second, 0.6 m over the last 3 m (its start at 6 m is the first's line 4 already): b.1 … b.4 at 6.6 … 8.4.
        Assert.Equal(6.6, Mid(f, id, "mullion:b.1"), 6);
        Assert.Equal(8.4, Mid(f, id, "mullion:b.4"), 6);
        Assert.DoesNotContain("mullion:b.5", keys);
        Assert.DoesNotContain("mullion:b.s", keys);
        Assert.Contains("panel:b.1:0", keys);
        Assert.Null(f.Session.Geometry(id)!.Diagnostics);
        // 12 m: the second set stays over the last 3 m (anchored to the end); the first set's keys are its own still.
        f.Run("architecture.updateCurtainWall", new JsonObject { ["id"] = id, ["x2"] = 12 });
        Assert.Equal(9.6, Mid(f, id, "mullion:b.1"), 6);
        Assert.Equal(11.4, Mid(f, id, "mullion:b.4"), 6);
        Assert.Equal(1.5, Mid(f, id, "mullion:1"), 6);
        Assert.Equal(10.5, Mid(f, id, "mullion:7"), 6);
        // The board names each line's division.
        var line = ((JsonArray)Grid(f, id)["u"]!).Single(l => (string)l!["label"]! == "b.2")!;
        Assert.Equal("b", (string)line["division"]!);
        Assert.Equal("Door bay", (string)Grid(f, id)["divisions"]!["u"]!["divisions"]![0]!["name"]!);
    }

    [Fact]
    public void A_wall_edit_naming_a_further_divisions_line_survives_a_change_of_the_first_divisions_rule()
    {
        var (f, id, type) = Wall(Spec());
        f.Run("architecture.setCurtainGridLock", new JsonObject { ["id"] = id });
        f.Run("architecture.moveCurtainGridLine", new JsonObject { ["id"] = id, ["dir"] = "u", ["line"] = "b.2", ["at"] = 7.25 });
        Assert.Equal(7.25, Mid(f, id, "mullion:b.2"), 6);
        Assert.Equal("b.2", CurtainGridEdits.Of(f.Model.Get(id)!).U.Single().Line);
        // The first division's rule changes (bays at most 1 m): b.2 stays where the wall's edit put it, b.1 where its division lays it.
        var spec = Spec();
        spec["u"]!["spacing"] = 1.0;
        f.Run("architecture.updateCurtainWallType", new JsonObject { ["id"] = type, ["spec"] = spec });
        Assert.Equal(7.25, Mid(f, id, "mullion:b.2"), 6);
        Assert.Equal(6.6, Mid(f, id, "mullion:b.1"), 6);
        Assert.Equal(1.0, Mid(f, id, "mullion:1"), 6);
        // Removed, and given back to its division.
        f.Run("architecture.removeCurtainGridLine", new JsonObject { ["id"] = id, ["dir"] = "u", ["line"] = "b.3" });
        Assert.DoesNotContain("mullion:b.3", Keys(f, id));
        f.Run("architecture.resetCurtainGrid", new JsonObject { ["ids"] = new JsonArray(id), ["dir"] = "u", ["line"] = "b.3" });
        Assert.Contains("mullion:b.3", Keys(f, id));
    }

    [Fact]
    public void Two_coinciding_lines_the_earlier_divisions_stands_and_the_later_ones_waits_and_is_said()
    {
        // A second division of three equal bays over the whole wall: its lines at 3 and 6 are the first's (1.5 m bays) already.
        var (f, id, _) = Wall(Spec(s => s["u"]!["divisions"] = new JsonArray(new JsonObject { ["mode"] = "count", ["count"] = 3, ["name"] = "Thirds" })));
        var keys = Keys(f, id);
        Assert.DoesNotContain("mullion:b.1", keys);
        Assert.Equal(3.0, Mid(f, id, "mullion:2"), 6);
        var d = f.Session.Geometry(id)!.Diagnostics!;
        Assert.Contains(d, x => x.Contains("line b.1 of the division Thirds", StringComparison.Ordinal));
        Assert.Contains(d, x => x.Contains("line b.2 of the division Thirds", StringComparison.Ordinal));
    }

    [Fact]
    public void Divisions_up_lay_a_shop_fronts_lower_transoms_and_their_member_is_their_own()
    {
        // Up: one transom at 1.5 m (the default), and transoms every 0.5 m over the lowest 1 m, 250 mm deep (D4).
        var (f, id, _) = Wall(Spec(s => s["v"]!["divisions"] = new JsonArray(new JsonObject
        {
            ["id"] = "c", ["mode"] = "count", ["count"] = 2, ["end"] = new JsonObject { ["from"] = "start", ["at"] = 1.0 },
            ["member"] = new JsonObject { ["width"] = 0.05, ["depth"] = 0.25 },
        })));
        var (a, b) = Part(f, id, "transom:0:c.1");
        Assert.Equal(0.5, (a.Z + b.Z) / 2, 6);
        Assert.Equal(0.25, b.Y - a.Y, 6);
        // Its end at 1 m is a line of its own (c.e); the first division's transom keeps its key and its depth.
        Assert.Equal(1.0, (Part(f, id, "transom:0:c.e").A.Z + Part(f, id, "transom:0:c.e").B.Z) / 2, 6);
        var (ta, tb) = Part(f, id, "transom:0:1");
        Assert.Equal(1.5, (ta.Z + tb.Z) / 2, 6);
        Assert.Equal(0.15, tb.Y - ta.Y, 6);
        // Every member of the division chosen at once on the wall (division:c).
        f.Run("architecture.setCurtainMembers", new JsonObject { ["id"] = id, ["keys"] = new JsonArray("division:c"), ["place"] = new JsonObject { ["dy"] = 0.01 } });
        var members = (JsonObject)f.Session.Query("architecture.curtainMembers", new JsonObject { ["id"] = id })!;
        var c1 = ((JsonArray)members["pieces"]!).Single(p => (string)p!["key"]! == "transom:0:c.1")!;
        Assert.True((bool)c1["own"]!);
        Assert.False((bool)((JsonArray)members["pieces"]!).Single(p => (string)p!["key"]! == "transom:0:1")!["own"]!);
    }

    [Fact]
    public void Under_a_gable_a_bend_line_is_keyed_after_the_line_before_it_and_the_divisions_keep_their_keys()
    {
        var (f, id, _) = Wall(Spec());
        f.Run("architecture.setCurtainWallProfile", new JsonObject { ["ids"] = new JsonArray(id), ["top"] = JsonNode.Parse("[[0,3],[4,5],[9,3]]") });
        var keys = Keys(f, id);
        // The bend at 4 m, between line 2 (3 m) and line 3 (4.5 m): 2.1; the lines either side keep their labels.
        Assert.Contains("mullion:2.1", keys);
        Assert.Contains("panel:2.1:0", keys);
        Assert.Equal(4.0, Mid(f, id, "mullion:2.1"), 6);
        Assert.Equal(4.5, Mid(f, id, "mullion:3"), 6);
        Assert.Equal(6.6, Mid(f, id, "mullion:b.1"), 6);
        // The bend moves within its bay: every key stays.
        f.Run("architecture.setCurtainWallProfile", new JsonObject { ["ids"] = new JsonArray(id), ["top"] = JsonNode.Parse("[[0,3],[3.8,5],[9,3]]") });
        Assert.Equal(keys, Keys(f, id));
        // The bend line is the boundary's: not moved by hand.
        f.Run("architecture.setCurtainGridLock", new JsonObject { ["id"] = id });
        Assert.Throws<CommandException>(() => f.Run("architecture.moveCurtainGridLine", new JsonObject { ["id"] = id, ["dir"] = "u", ["line"] = "2.1", ["at"] = 3.9 }));
    }

    [Fact]
    public void A_wall_takes_its_own_copy_of_the_divisions_which_its_types_later_changes_leave_and_reset_grid_gives_the_types_back()
    {
        var (f, id, type) = Wall(CurtainSpec.Default.ToJson());
        var own = CurtainSpec.Default.U.ToJson();
        own["divisions"] = new JsonArray(new JsonObject { ["mode"] = "count", ["count"] = 2, ["start"] = new JsonObject { ["from"] = "start", ["at"] = 7.5 } });
        // Refused while locked.
        Assert.Throws<CommandException>(() => f.Run("architecture.setCurtainDivisions", new JsonObject { ["id"] = id, ["u"] = own.DeepClone() }));
        f.Run("architecture.setCurtainGridLock", new JsonObject { ["id"] = id });
        f.Run("architecture.setCurtainDivisions", new JsonObject { ["id"] = id, ["u"] = own.DeepClone() });
        Assert.Equal(8.25, Mid(f, id, "mullion:b.1"), 6);
        Assert.True((bool)Grid(f, id)["own"]!["u"]!);
        // One undo step.
        f.Session.Undo();
        Assert.DoesNotContain("mullion:b.1", Keys(f, id));
        f.Session.Redo();
        Assert.Contains("mullion:b.1", Keys(f, id));
        // The type's rule changes: the wall keeps its own copy (its first division too).
        var spec = CurtainSpec.Default.ToJson();
        spec["u"]!["spacing"] = 1.0;
        f.Run("architecture.updateCurtainWallType", new JsonObject { ["id"] = type, ["spec"] = spec });
        Assert.Equal(1.5, Mid(f, id, "mullion:1"), 6);
        Assert.Contains("mullion:b.1", Keys(f, id));
        // Reset grid: the type's divisions again.
        f.Run("architecture.resetCurtainGrid", new JsonObject { ["ids"] = new JsonArray(id) });
        Assert.Equal(1.0, Mid(f, id, "mullion:1"), 6);
        Assert.DoesNotContain("mullion:b.1", Keys(f, id));
        Assert.False((bool)Grid(f, id)["own"]!["u"]!);
    }

    [Fact]
    public void Divisions_keep_their_ids_through_json_and_those_without_one_are_given_the_next_free()
    {
        var u = JsonNode.Parse("""{"mode":"max","spacing":1.5,"divisions":[{"mode":"count","count":2,"id":"c"},{"mode":"count","count":3},{"mode":"count","count":4}]}""");
        var g = CurtainGrid.From(u, CurtainSpec.Default.U);
        Assert.Equal(["c", "b", "d"], g.Further.Select(d => d.Id));
        var again = CurtainGrid.From(g.ToJson(), CurtainSpec.Default.U);
        Assert.Equal(g.ToJson().ToJsonString(), again.ToJson().ToJsonString());
        Assert.Equal("b", CurtainGrid.DivisionOf("b.2"));
        Assert.Null(CurtainGrid.DivisionOf("2.1"));
        Assert.Null(CurtainGrid.DivisionOf("a1"));
        Assert.Null(CurtainGrid.DivisionOf("b.2.1"));
    }
}
