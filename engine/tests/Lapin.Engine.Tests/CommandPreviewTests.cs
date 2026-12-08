using System.Text.Json.Nodes;
using Lapin.Architecture;
using Lapin.Drafting;
using Lapin.Drafting.Cad;
using Lapin.Geometry;
using Lapin.Model;
using Lapin.Platform;

namespace Lapin.Engine.Tests;

/// <summary>
/// A command tried before it is made (forum topic 421, decision 1792): Trim, Extend and Fillet show their result in halftone
/// before the click. The preview runs the command's own handler on a copy of the model and answers what it would change; the
/// model, its undo and its ids stay as they were, and the command made afterwards gives the same result.
/// </summary>
public sealed class CommandPreviewTests
{
    static Fixture F() => new(new ArchitectureModule(), new DraftingModule());
    static JsonArray J(double x, double y) => [x, y];
    static JsonObject Line(double x1, double y1, double x2, double y2) => new() { ["type"] = "line", ["a"] = J(x1, y1), ["b"] = J(x2, y2) };
    static string Plan(Fixture f) => (string)f.Run("view.create", new JsonObject { ["kind"] = "plan", ["storeyId"] = f.Storey })!["id"]!;
    static List<string> Draw(Fixture f, string view, params JsonObject[] shapes) =>
        f.Run("drafting.draw", new JsonObject { ["viewId"] = view, ["shapes"] = new JsonArray(shapes) })!["ids"]!.AsArray().Select(x => (string)x!).ToList();

    static JsonObject Changed(JsonObject preview, string id) =>
        preview["changed"]!.AsArray().OfType<JsonObject>().Single(c => (string?)c["id"] == id);

    [Fact]
    public void A_trim_preview_answers_the_piece_kept_and_leaves_the_model_as_it_was()
    {
        var f = F();
        var plan = Plan(f);
        var ids = Draw(f, plan, Line(0, 0, 10, 0), Line(4, -2, 4, 2));
        var before = Drafts.ShapeOf(f.Model.Get(ids[0])!);
        var undo = f.Session.Snapshot().State.UndoLabel;
        var revision = f.Model.Revision;

        var p = f.Session.Preview("drafting.trim", new JsonObject { ["id"] = ids[0], ["at"] = J(8, 0) });
        var line = Assert.IsType<Line>(Shape.From(Changed(p, ids[0])["props"]!["shape"]));
        Assert.Equal(0, line.A.X, 9);
        Assert.Equal(4, line.B.X, 9);
        // Nothing changed: the same shape, the same undo step, the same revision.
        Assert.Equal(before!.ToJson().ToJsonString(), Drafts.ShapeOf(f.Model.Get(ids[0])!)!.ToJson().ToJsonString());
        Assert.Equal(undo, f.Session.Snapshot().State.UndoLabel);
        Assert.Equal(revision, f.Model.Revision);

        // The command made afterwards gives what the preview showed.
        f.Run("drafting.trim", new JsonObject { ["id"] = ids[0], ["at"] = J(8, 0) });
        Assert.Equal(line.ToJson().ToJsonString(), Drafts.ShapeOf(f.Model.Get(ids[0])!)!.ToJson().ToJsonString());
    }

    [Fact]
    public void Extend_and_fillet_previews_are_the_commands_own_results()
    {
        var f = F();
        var plan = Plan(f);
        var ids = Draw(f, plan, Line(0, 0, 3, 0), Line(5, -2, 5, 2));
        var p = f.Session.Preview("drafting.extend", new JsonObject { ["id"] = ids[0], ["at"] = J(2.8, 0) });
        var line = Assert.IsType<Line>(Shape.From(Changed(p, ids[0])["props"]!["shape"]));
        Assert.Equal(5, line.B.X, 9);

        var g = F();
        var gp = Plan(g);
        var two = Draw(g, gp, Line(0, 0, 4, 0), Line(5, 1, 5, 5));
        var fillet = new JsonObject { ["a"] = two[0], ["atA"] = J(1, 0), ["b"] = two[1], ["atB"] = J(5, 4), ["radius"] = 1 };
        var q = g.Session.Preview("drafting.fillet", fillet);
        // The arc made, and both lines brought to its ends.
        var made = q["changed"]!.AsArray().OfType<JsonObject>().Single(c => c["created"] is not null);
        var arc = Assert.IsType<Arc>(Shape.From(made["props"]!["shape"]));
        Assert.Equal(1, arc.R, 9);
        Assert.Equal(2, Drafts.On(g.Model, gp).Count());
        g.Run("drafting.fillet", fillet);
        var after = Drafts.On(g.Model, gp).Select(Drafts.ShapeOf).OfType<Arc>().Single();
        Assert.Equal(arc.C.X, after.C.X, 9);
        Assert.Equal(arc.C.Y, after.C.Y, 9);
    }

    [Fact]
    public void A_wall_fillet_preview_shows_the_walls_trimmed_and_the_curved_wall_without_making_them()
    {
        var f = new Fixture();
        var a = f.Wall(0, 0, 5, 0, height: 3);
        var b = f.Wall(5, 0, 5, 4, height: 3);
        var walls = f.Model.OfClass(IfcClass.Wall).Count();
        var p = f.Session.Preview("architecture.filletWalls", new JsonObject { ["a"] = a, ["b"] = b, ["radius"] = 1 });
        var end = Changed(p, a)["props"]!["end"]!.AsArray();
        Assert.Equal(4, (double)end[0]!, 6);
        Assert.Contains(p["changed"]!.AsArray().OfType<JsonObject>(), c => c["created"] is not null && (string?)c["type"] == IfcClass.Wall);
        // The model as it was.
        Assert.Equal(walls, f.Model.OfClass(IfcClass.Wall).Count());
        Assert.Equal(5, Walls.End(f.Model.Get(a)!).X, 9);
    }

    [Fact]
    public void A_refused_command_answers_its_problem_and_changes_nothing()
    {
        var f = F();
        var plan = Plan(f);
        var ids = Draw(f, plan, Line(0, 0, 10, 0));
        var p = f.Session.Preview("drafting.trim", new JsonObject { ["id"] = ids[0], ["at"] = J(8, 0) });
        Assert.False(string.IsNullOrEmpty((string?)p["problem"]));
        // Again, on the copy given back: the same answer.
        Assert.Equal((string?)p["problem"], (string?)f.Session.Preview("drafting.trim", new JsonObject { ["id"] = ids[0], ["at"] = J(8, 0) })["problem"]);
        Assert.Single(Drafts.On(f.Model, plan));
    }
}
