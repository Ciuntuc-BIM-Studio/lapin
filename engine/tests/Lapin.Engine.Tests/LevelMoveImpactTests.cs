using System.Text.Json.Nodes;
using Lapin.Architecture;
using Lapin.Platform;

namespace Lapin.Engine.Tests;

/// <summary>
/// A level moved, reviewed before it is made (forum topic 404, post 5): the engine runs the command on its copy of the model
/// (<see cref="Session.PreviewImpact"/>, the same path as <c>doc.preview</c>) and says, element by element, what the change
/// would do to what it builds: moved with its level, extended, shortened, otherwise changed, made, removed, or left with a
/// problem. Only what the session's own rebuild would touch is looked at; the model, its undo and its ids stay as they were.
/// </summary>
public sealed class LevelMoveImpactTests
{
    /// <summary>A ground floor at ±0.00 (3 m) and a first floor at 3.00 (3 m).</summary>
    static (Fixture F, string Ground, string First) TwoStoreys()
    {
        var f = new Fixture(new ArchitectureModule());
        var ground = f.Storey;
        f.Run("storey.update", new JsonObject { ["id"] = ground, ["elevation"] = 0.0, ["height"] = 3.0 });
        var first = (string)f.Run("storey.create", new JsonObject { ["name"] = "First floor", ["elevation"] = 3.0, ["height"] = 3.0 })!["id"]!;
        return (f, ground, first);
    }

    static string Wall(Fixture f, string storey, double y, JsonObject? extra = null)
    {
        var a = new JsonObject { ["storeyId"] = storey, ["x1"] = 0, ["y1"] = y, ["x2"] = 5, ["y2"] = y };
        foreach (var (k, v) in extra ?? []) a[k] = v?.DeepClone();
        return (string)f.Run("architecture.addWall", a)!["id"]!;
    }

    static JsonObject? Item(JsonObject answer, string id) =>
        answer["impact"]!["elements"]!.AsArray().OfType<JsonObject>().SingleOrDefault(e => (string?)e["id"] == id);

    static string Change(JsonObject answer, string id) => (string)Item(answer, id)!["change"]!;

    [Fact]
    public void Raising_a_level_says_the_walls_below_are_extended_and_those_on_it_move_without_changing_the_model()
    {
        var (f, ground, first) = TwoStoreys();
        var below = Wall(f, ground, 0);
        var unconnected = Wall(f, ground, 2, new JsonObject { ["height"] = 2.5 });
        var on = Wall(f, first, 0);
        var undo = f.Session.Snapshot().State.UndoLabel;
        var revision = f.Model.Revision;
        var boxBefore = f.Bounds(below);

        var args = new JsonObject { ["id"] = first, ["elevation"] = 3.4 };
        var p = f.Session.PreviewImpact("storey.update", args);

        // The wall going up to the first floor reaches 40 cm higher; the one on it rises with its level, its height kept.
        Assert.Equal("extended", Change(p, below));
        Assert.Equal("moved", Change(p, on));
        // A wall with a height of its own on the ground floor is not touched at all.
        Assert.Null(Item(p, unconnected));
        // Its boxes as they are and as they would be.
        var after = Item(p, below)!["after"]!.AsArray();
        Assert.Equal(3.4, (double)after[1]!.AsArray()[2]!, 6);
        Assert.Equal(3.0, (double)Item(p, below)!["before"]!.AsArray()[1]!.AsArray()[2]!, 6);
        // The counts the interface reads, and nothing removed, made or broken.
        Assert.Equal(1, (int)p["impact"]!["counts"]!["extended"]!);
        Assert.Equal(1, (int)p["impact"]!["counts"]!["moved"]!);
        Assert.Equal(0, (int)p["impact"]!["counts"]!["problem"]!);

        // Nothing changed: the same storey, box, undo step and revision.
        Assert.Equal(3.0, f.Model.Get(first)!.Num("elevation"), 9);
        Assert.Equal(boxBefore.Max.Z, f.Bounds(below).Max.Z, 9);
        Assert.Equal(undo, f.Session.Snapshot().State.UndoLabel);
        Assert.Equal(revision, f.Model.Revision);

        // Made afterwards, the command does what the review said.
        f.Run("storey.update", args);
        Assert.Equal(3.4, f.Bounds(below).Max.Z, 6);
        Assert.Equal(3.4, f.Bounds(on).Min.Z, 6);
    }

    [Fact]
    public void Keeping_the_top_while_the_base_rises_shortens_the_walls_on_the_level()
    {
        var (f, _, first) = TwoStoreys();
        // On the topmost storey a wall goes up to the storey's own top: the top kept, the base raised, it is shorter.
        var on = Wall(f, first, 0);
        var p = f.Session.PreviewImpact("storey.update", new JsonObject { ["id"] = first, ["elevation"] = 3.4, ["keepTop"] = true });
        Assert.Equal("shortened", Change(p, on));
    }

    [Fact]
    public void A_top_that_would_fall_below_its_base_is_a_problem_even_when_the_wall_keeps_its_box()
    {
        var (f, ground, first) = TwoStoreys();
        // Its top 2.5 m under the first floor: at 0.50. The first floor lowered to 2.40 puts the top under the base, and the
        // wall stands at its own height (0.50 m), the same box: what it would say is the news.
        var w = Wall(f, ground, 0, new JsonObject { ["topOffset"] = -2.5 });
        var p = f.Session.PreviewImpact("storey.update", new JsonObject { ["id"] = first, ["elevation"] = 2.4 });
        var item = Item(p, w)!;
        Assert.Contains("below its base", (string)item["problem"]!);
        Assert.Equal(1, (int)p["impact"]!["counts"]!["problem"]!);
    }

    [Fact]
    public void A_refused_change_answers_why_and_no_impact()
    {
        var (f, _, first) = TwoStoreys();
        var p = f.Session.PreviewImpact("storey.update", new JsonObject { ["id"] = first, ["height"] = -1.0 });
        Assert.NotNull(p["problem"]);
        Assert.Null(p["impact"]);
    }

    [Fact]
    public void A_level_dragged_in_an_elevation_is_reviewed_the_same_way()
    {
        var (f, ground, first) = TwoStoreys();
        var below = Wall(f, ground, 0);
        // element.transform on a storey (report #264): the level rises by the move's height, its height kept.
        var p = f.Session.PreviewImpact("element.transform", new JsonObject { ["ids"] = new JsonArray(first), ["op"] = "move", ["by"] = new JsonArray(0.0, 0.0), ["up"] = 0.3 });
        if (p["problem"] is { } problem) Assert.Fail((string)problem!);
        Assert.Equal("extended", Change(p, below));
    }
}
