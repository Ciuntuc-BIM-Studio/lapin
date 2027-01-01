using System.Text.Json.Nodes;
using Lapin.Architecture;
using Lapin.Drafting;
using Lapin.Drafting.Cad;
using Lapin.Geometry;
using Lapin.Model;
using Lapin.Platform;
using Lapin.Studio;

namespace Lapin.Engine.Tests;

/// <summary>
/// Adjust last operation (docs/plan-adjust-last.md, decision 4801; Blender's, seen in Rust3D): the last step done again with other
/// values in its place, one undo step still, what it made keeping its ids; refused once anything else happened, and for commands
/// that offer nothing.
/// </summary>
public sealed class AdjustLastTests
{
    static Fixture F() => new(new ArchitectureModule(), new DraftingModule(), new StudioModule());
    static JsonArray J(double x, double y) => [x, y];
    static JsonArray J3(double x, double y, double z) => [x, y, z];
    static string Plan(Fixture f) => (string)f.Run("view.create", new JsonObject { ["kind"] = "plan", ["storeyId"] = f.Storey })!["id"]!;
    static JsonObject Line(double x1, double y1, double x2, double y2) => new() { ["type"] = "line", ["a"] = J(x1, y1), ["b"] = J(x2, y2) };
    static List<string> Draw(Fixture f, string view, params JsonObject[] shapes) =>
        f.Run("drafting.draw", new JsonObject { ["viewId"] = view, ["shapes"] = new JsonArray(shapes) })!["ids"]!.AsArray().Select(x => (string)x!).ToList();
    static Shape S(Fixture f, string id) => Drafts.ShapeOf(f.Model.Get(id)!)!;
    static List<string> Ids(JsonNode? r) => ((JsonArray)r!["ids"]!).Select(x => (string)x!).ToList();
    static JsonNode? Amend(Fixture f, JsonObject values) { f.Session.AmendLast(values, out var r); return r; }
    static int Steps(Fixture f) => f.Session.History.UndoStepsOf().Count;

    [Fact]
    public void An_offset_adjusted_moves_its_copy_keeps_its_id_and_stays_one_undo_step()
    {
        var f = F();
        var plan = Plan(f);
        var line = Draw(f, plan, Line(0, 0, 10, 0))[0];
        var off = (string)f.Run("drafting.offset", new JsonObject { ["id"] = line, ["distance"] = 0.5, ["side"] = J(2, 3) })!["id"]!;
        var steps = Steps(f);
        var adjust = f.Session.AdjustFor(History.Me)!;
        Assert.Equal("drafting.offset", adjust.Command);
        Assert.Equal("Offset", adjust.Label);
        var d = Assert.Single(adjust.Params);
        Assert.Equal(("distance", "length", 0.5), (d.Name, d.Kind, d.Value[0]));
        Assert.Contains(off, adjust.Ids);
        Assert.Contains(line, adjust.Ids);

        var r = Amend(f, new JsonObject { ["distance"] = 1.25 });
        Assert.Equal(off, (string)r!["id"]!);
        Assert.Equal(1.25, ((Lapin.Drafting.Cad.Line)S(f, off)).A.Y, 9);
        Assert.Equal(steps, Steps(f));
        Assert.Equal(1.25, f.Session.AdjustFor(History.Me)!.Params[0].Value[0]);
        // Adjusted again: from the same start, not from the last adjustment.
        Amend(f, new JsonObject { ["distance"] = 2 });
        Assert.Equal(2, ((Lapin.Drafting.Cad.Line)S(f, off)).A.Y, 9);
        Assert.Equal(steps, Steps(f));
        // One undo takes the offset away whole, and ends the offer.
        f.Session.Undo();
        Assert.Null(f.Model.Get(off));
        Assert.NotNull(f.Model.Get(line));
        Assert.Null(f.Session.AdjustFor(History.Me));
        Assert.Throws<CommandException>(() => Amend(f, new JsonObject { ["distance"] = 1 }));
        // A redo brings back the last adjustment, not the first value, and offers nothing.
        f.Session.Redo();
        Assert.Equal(2, ((Lapin.Drafting.Cad.Line)S(f, off)).A.Y, 9);
        Assert.Null(f.Session.AdjustFor(History.Me));
    }

    [Fact]
    public void The_state_sent_with_each_diff_carries_the_offer()
    {
        var f = F();
        var plan = Plan(f);
        var line = Draw(f, plan, Line(0, 0, 10, 0))[0];
        Assert.Null(f.Session.Execute("drafting.draw", new JsonObject { ["viewId"] = plan, ["shapes"] = new JsonArray(Line(0, 1, 1, 1)) }, out _).State.Adjust);
        var diff = f.RunDiff("drafting.offset", new JsonObject { ["id"] = line, ["distance"] = 0.5, ["side"] = J(2, 3) });
        Assert.Equal("drafting.offset", diff.State.Adjust!.Command);
        var amended = f.Session.AmendLast(new JsonObject { ["distance"] = 0.75 }, out _);
        Assert.Equal(0.75, amended.State.Adjust!.Params[0].Value[0]);
        Assert.NotEqual(diff.State.Adjust.Seq, amended.State.Adjust.Seq);
        Assert.Null(f.Session.Undo().State.Adjust);
    }

    [Fact]
    public void Refused_after_another_change_and_for_commands_that_offer_nothing()
    {
        var f = F();
        var plan = Plan(f);
        var line = Draw(f, plan, Line(0, 0, 10, 0))[0];
        // Drawing offers nothing to adjust.
        Assert.Null(f.Session.AdjustFor(History.Me));
        Assert.Throws<CommandException>(() => Amend(f, new JsonObject { ["distance"] = 1 }));
        var off = (string)f.Run("drafting.offset", new JsonObject { ["id"] = line, ["distance"] = 0.5, ["side"] = J(2, 3) })!["id"]!;
        // A value the command does not offer, or out of its bounds: refused, the model as it was.
        Assert.Throws<CommandException>(() => Amend(f, new JsonObject { ["side"] = J(0, -3) }));
        Assert.Throws<CommandException>(() => Amend(f, new JsonObject { ["distance"] = -1 }));
        Assert.Throws<CommandException>(() => Amend(f, new JsonObject { ["distance"] = "far" }));
        Assert.Equal(0.5, ((Lapin.Drafting.Cad.Line)S(f, off)).A.Y, 9);
        // Another edit after it: the offset is no longer the last step.
        Draw(f, plan, Line(0, 5, 1, 5));
        Assert.Null(f.Session.AdjustFor(History.Me));
        var ex = Assert.Throws<CommandException>(() => Amend(f, new JsonObject { ["distance"] = 1 }));
        Assert.Equal(Session.NothingToAdjust, ex.Message);
        Assert.Equal(0.5, ((Lapin.Drafting.Cad.Line)S(f, off)).A.Y, 9);
    }

    [Fact]
    public void A_value_the_command_refuses_leaves_the_step_as_it_was()
    {
        var f = F();
        var plan = Plan(f);
        var ids = Draw(f, plan, Line(0, 0, 10, 0), Line(5, -5, 5, 5));
        var arc = (string)f.Run("drafting.fillet", new JsonObject { ["a"] = ids[0], ["atA"] = J(1, 0), ["b"] = ids[1], ["atB"] = J(5, 4), ["radius"] = 1 })!["id"]!;
        var steps = Steps(f);
        var before = f.Model.Entities.Select(e => (e.Id, e.Attrs.ToJsonString())).ToList();
        Assert.ThrowsAny<ModelException>(() => Amend(f, new JsonObject { ["radius"] = 500 }));
        Assert.Equal(before, f.Model.Entities.Select(e => (e.Id, e.Attrs.ToJsonString())).ToList());
        Assert.Equal(steps, Steps(f));
        // Still offered, and a good value goes through.
        Amend(f, new JsonObject { ["radius"] = 2 });
        var a = (Arc)S(f, arc);
        Assert.Equal(2, a.R, 9);
        Assert.Equal(3, a.C.X, 9);
    }

    [Fact]
    public void In_a_shared_session_only_the_author_adjusts_and_only_while_nothing_came_after()
    {
        var f = F();
        var plan = Plan(f);
        var line = Draw(f, plan, Line(0, 0, 10, 0))[0];
        f.Run("drafting.offset", new JsonObject { ["id"] = line, ["distance"] = 0.5, ["side"] = J(2, 3) });
        // The guest is offered nothing of mine.
        Assert.Null(f.Session.StateFor("p1").Adjust);
        Assert.NotNull(f.Session.StateFor(History.Me).Adjust);
        f.Session.Author = "p1";
        Assert.Throws<CommandException>(() => Amend(f, new JsonObject { ["distance"] = 1 }));
        // The guest offsets in turn: theirs to adjust, mine no longer.
        var theirs = (string)f.Run("drafting.offset", new JsonObject { ["id"] = line, ["distance"] = 0.3, ["side"] = J(2, -3) })!["id"]!;
        Amend(f, new JsonObject { ["distance"] = 0.4 });
        Assert.Equal(-0.4, ((Lapin.Drafting.Cad.Line)S(f, theirs)).A.Y, 9);
        f.Session.Author = History.Me;
        Assert.Null(f.Session.AdjustFor(History.Me));
        Assert.Throws<CommandException>(() => Amend(f, new JsonObject { ["distance"] = 1 }));
        // The guest's one undo takes their offset away.
        f.Session.Undo("p1");
        Assert.Null(f.Model.Get(theirs));
    }

    [Fact]
    public void The_recovery_journal_replays_an_adjusted_step_as_it_ended()
    {
        var f = F();
        var plan = Plan(f);
        var line = Draw(f, plan, Line(0, 0, 10, 0))[0];
        var entities = f.Model.Entities.ToList();
        var relations = f.Model.Relations.ToList();
        var events = new List<HistoryEvent>();
        f.Session.HistoryChanged += events.Add;
        var off = (string)f.Run("drafting.offset", new JsonObject { ["id"] = line, ["distance"] = 0.5, ["side"] = J(2, 3) })!["id"]!;
        Amend(f, new JsonObject { ["distance"] = 1.5 });
        var g = F();
        g.Session.Recover(entities, relations, null, null, events);
        Assert.Equal(1.5, ((Lapin.Drafting.Cad.Line)S(g, off)).A.Y, 9);
        g.Session.Undo();
        Assert.Null(g.Model.Get(off));
    }

    [Fact]
    public void An_array_adjusted_keeps_the_ids_of_its_first_copies()
    {
        var f = F();
        var wall = f.Wall(0, 0, 0, 2);
        var r = f.Run("element.array", new JsonObject { ["ids"] = new JsonArray(wall), ["count"] = 4, ["step"] = J3(3, 0, 0) })!;
        var arr = (string)r["array"]!;
        var first = Ids(r);
        Assert.Equal(3, first.Count);
        var offered = f.Session.AdjustFor(History.Me)!.Params.Select(p => p.Name).ToList();
        Assert.Equal(new[] { "count", "step" }, offered);
        var steps = Steps(f);
        var more = Amend(f, new JsonObject { ["count"] = 6 })!;
        Assert.Equal(arr, (string)more["array"]!);
        var six = Ids(more);
        Assert.Equal(5, six.Count);
        Assert.Equal(first, six.Take(3));
        Assert.All(six, id => Assert.NotNull(f.Model.Get(id)));
        var fewer = Ids(Amend(f, new JsonObject { ["count"] = 3, ["step"] = J3(2, 0, 0) }));
        Assert.Equal(first.Take(2), fewer);
        Assert.Equal(2, (f.Bounds(fewer[0]).Min.X + f.Bounds(fewer[0]).Max.X) / 2 - (f.Bounds(wall).Min.X + f.Bounds(wall).Max.X) / 2, 6);
        Assert.Null(f.Model.Get(six[4]));
        Assert.Equal(steps, Steps(f));
        Assert.Throws<CommandException>(() => Amend(f, new JsonObject { ["count"] = 2.5 }));
        Assert.Throws<CommandException>(() => Amend(f, new JsonObject { ["count"] = 1 }));
        Assert.Throws<CommandException>(() => Amend(f, new JsonObject { ["step"] = J(1, 0) }));
    }

    [Fact]
    public void Move_copy_and_rotate_of_elements_take_a_new_vector_or_angle()
    {
        var f = F();
        var wall = f.Wall(0, 0, 4, 0);
        var copy = Ids(f.Run("element.transform", new JsonObject { ["ids"] = new JsonArray(wall), ["op"] = "copy", ["by"] = J3(0, 3, 0) }))[0];
        var adj = f.Session.AdjustFor(History.Me)!.Params.Single();
        Assert.Equal(("by", "vector"), (adj.Name, adj.Kind));
        Assert.Equal(new double[] { 0, 3, 0 }, adj.Value.ToArray());
        var again = Ids(Amend(f, new JsonObject { ["by"] = J3(0, 5, 0) }))[0];
        Assert.Equal(copy, again);
        static double Mid(Fixture f, string id) => (f.Bounds(id).Min.Y + f.Bounds(id).Max.Y) / 2;
        Assert.Equal(5, Mid(f, copy) - Mid(f, wall), 6);

        f.Run("element.transform", new JsonObject { ["ids"] = new JsonArray(wall), ["op"] = "rotate", ["center"] = J(0, 0), ["angle"] = 90 });
        Assert.Equal("angle", f.Session.AdjustFor(History.Me)!.Params.Single().Name);
        Amend(f, new JsonObject { ["angle"] = 180 });
        var b = f.Bounds(wall);
        Assert.Equal(-4, b.Min.X, 3);
        Assert.True(Math.Abs(b.Max.Y - b.Min.Y) < 0.5);
    }

    [Fact]
    public void Drafted_rotate_and_scale_take_a_new_angle_or_factor()
    {
        var f = F();
        var plan = Plan(f);
        var line = Draw(f, plan, Line(0, 0, 10, 0))[0];
        f.Run("drafting.transform", new JsonObject { ["ids"] = new JsonArray(line), ["op"] = "rotate", ["center"] = J(0, 0), ["angle"] = 90 });
        Amend(f, new JsonObject { ["angle"] = 180 });
        Assert.Equal(-10, ((Lapin.Drafting.Cad.Line)S(f, line)).B.X, 9);
        f.Run("drafting.transform", new JsonObject { ["ids"] = new JsonArray(line), ["op"] = "scale", ["center"] = J(0, 0), ["factor"] = 2 });
        Assert.Equal(("factor", "factor"), (f.Session.AdjustFor(History.Me)!.Params.Single().Name, f.Session.AdjustFor(History.Me)!.Params.Single().Kind));
        Amend(f, new JsonObject { ["factor"] = 0.5 });
        Assert.Equal(-5, ((Lapin.Drafting.Cad.Line)S(f, line)).B.X, 9);
        // A mirror has no value to adjust.
        f.Run("drafting.transform", new JsonObject { ["ids"] = new JsonArray(line), ["op"] = "mirror", ["a"] = J(0, 0), ["b"] = J(0, 1) });
        Assert.Null(f.Session.AdjustFor(History.Me));
    }

    [Fact]
    public void A_chamfer_and_an_element_offset_take_a_new_distance()
    {
        var f = F();
        var plan = Plan(f);
        var ids = Draw(f, plan, Line(0, 0, 10, 0), Line(5, -5, 5, 5));
        var cut = (string)f.Run("drafting.chamfer", new JsonObject { ["a"] = ids[0], ["atA"] = J(1, 0), ["b"] = ids[1], ["atB"] = J(5, 4), ["d1"] = 1 })!["id"]!;
        var end = ((Lapin.Drafting.Cad.Line)S(f, ids[0])).B.X;
        Assert.Equal("d1", f.Session.AdjustFor(History.Me)!.Params.Single().Name);
        Assert.Equal(cut, (string)Amend(f, new JsonObject { ["d1"] = 2 })!["id"]!);
        // Twice the distance: the line ends one more metre short of the corner.
        Assert.Equal(end - 1, ((Lapin.Drafting.Cad.Line)S(f, ids[0])).B.X, 9);

        var wall = f.Wall(0, 10, 4, 10);
        var copy = (string)f.Run("element.offset", new JsonObject { ["id"] = wall, ["side"] = J(2, 12), ["distance"] = 1 })!["id"]!;
        Amend(f, new JsonObject { ["distance"] = 3 });
        Assert.Equal(3, (f.Bounds(copy).Min.Y + f.Bounds(copy).Max.Y) / 2 - (f.Bounds(wall).Min.Y + f.Bounds(wall).Max.Y) / 2, 6);
    }

    static string Region(Fixture f, double height) => (string)f.Run("studio.extrudeNew", new JsonObject
    {
        ["outline"] = new JsonArray(J3(0, 0, 0), J3(2, 0, 0), J3(2, 1, 0), J3(0, 1, 0)), ["normal"] = J3(0, 0, 1),
        ["storeyId"] = f.Storey, ["distance"] = height,
    })!["id"]!;

    [Fact]
    public void Studio_extrude_and_push_pull_take_a_new_distance_keeping_the_solid()
    {
        var f = F();
        var box = Region(f, 1);
        var again = (string)Amend(f, new JsonObject { ["distance"] = 2.5 })!["id"]!;
        Assert.Equal(box, again);
        Assert.Equal(2.5, f.Bounds(box).Max.Z, 6);
        f.Run("studio.pushPull", new JsonObject { ["id"] = box, ["point"] = J3(2, 0.5, 0.5), ["normal"] = J3(1, 0, 0), ["distance"] = 0.5 });
        Assert.Equal(2.5, f.Bounds(box).Max.X, 6);
        Amend(f, new JsonObject { ["distance"] = 1 });
        Assert.Equal(3, f.Bounds(box).Max.X, 6);
        Assert.Equal(2.5, f.Bounds(box).Max.Z, 6);
    }

    [Fact]
    public void A_solid_edge_moved_takes_a_new_displacement_one_step_still()
    {
        var f = F();
        var box = Region(f, 1);
        f.Run("studio.moveSub", new JsonObject { ["id"] = box, ["picks"] = new JsonArray(new JsonObject { ["kind"] = "edge", ["a"] = J3(0, 0, 1), ["b"] = J3(2, 0, 1) }), ["by"] = J3(0, 0, 0.5) });
        Assert.Equal(1.5, f.Bounds(box).Max.Z, 6);
        Assert.Equal("by", f.Session.AdjustFor(History.Me)!.Params.Single().Name);
        Amend(f, new JsonObject { ["by"] = J3(0, 0, 1) });
        Assert.Equal(2, f.Bounds(box).Max.Z, 6);
        var steps = f.Model.Get(box)!.Attrs["features"] as JsonArray ?? [];
        Assert.Single(steps, s => (string?)s!["op"] == "moveSub");
    }

    [Fact]
    public void A_light_string_takes_a_new_count_keeping_its_first_bulbs()
    {
        var f = F();
        var def = new JsonObject { ["ifcClass"] = "IfcFurnishingElement", ["sketches"] = new JsonArray(), ["bodies"] = new JsonArray(new JsonObject { ["name"] = "Bulb", ["op"] = "sphere", ["radius"] = 0.02 }) };
        var bulb = (string)f.Run("studio.createPart", new JsonObject { ["name"] = "Bulb", ["def"] = def })!["id"]!;
        var r = f.Run("studio.lightString", new JsonObject { ["typeId"] = bulb, ["points"] = new JsonArray(J3(0, 0, 2), J3(10, 0, 2)), ["count"] = 11 });
        var first = Ids(r);
        Assert.Equal(11, first.Count);
        Assert.Equal("count", f.Session.AdjustFor(History.Me)!.Params.Single().Name);
        var six = Ids(Amend(f, new JsonObject { ["count"] = 6 }));
        Assert.Equal(6, six.Count);
        // Each bulb of the new string has an id of the old one's (those standing where an old one stood keep its id).
        Assert.Subset(first.ToHashSet(), six.ToHashSet());
        Assert.Equal(6, f.Model.Entities.Count(e => e.Name == "Bulb" && e.Class == "IfcBuildingElementProxy"));
    }

    [Fact]
    public void The_ids_a_step_made_are_given_again_by_key_then_in_order()
    {
        var store = new ModelStore();
        var history = new History(store);
        var t = history.Execute("Make", e =>
        {
            e.Add(new Entity("a", "IfcWall", "A", new JsonObject { ["n"] = 1 }));
            e.Add(new Entity("b", "IfcWall", "B", new JsonObject { ["n"] = 2 }));
        })!;
        var amended = history.Amend(t, "Make", e =>
        {
            // Made the other way round: B, unchanged, takes b by its key; A, changed, takes the one left.
            e.Add(new Entity("x", "IfcWall", "B", new JsonObject { ["n"] = 2 }));
            e.Add(new Entity("y", "IfcWall", "A", new JsonObject { ["n"] = 5 }));
            e.Add(new Entity("z", "IfcWall", "C", new JsonObject()));
        }, IdReuse.Of(t));
        Assert.Equal("B", store.Get("b")!.Name);
        Assert.Equal(5, (int)store.Get("a")!.Attrs["n"]!);
        Assert.NotNull(store.Get("z"));
        Assert.Single(history.Done);
        Assert.Same(amended, history.Done[^1]);
        // An edit that is not the last refuses; an edit that throws leaves the step as it was.
        Assert.Throws<ModelException>(() => history.Amend(t, "Make", _ => { }, IdReuse.Of(t)));
        Assert.Throws<InvalidOperationException>(() => history.Amend(amended, "Make", _ => throw new InvalidOperationException(), IdReuse.Of(amended)));
        Assert.Same(amended, history.Done[^1]);
        Assert.NotNull(store.Get("z"));
        history.Undo();
        Assert.Empty(store.Entities);
    }

    /// <summary>What the window draws of each element after these diffs, as text: its item's and parts' points, or its instance's place.</summary>
    static Dictionary<string, string> Drawn(params Diff[] diffs)
    {
        var o = new Dictionary<string, string>();
        foreach (var d in diffs)
        {
            if (d.Reset) o.Clear();
            foreach (var id in d.RenderRemoved) o.Remove(id);
            foreach (var r in d.Render)
                o[r.NodeId] = string.Join(' ', r.Positions) + "|" + string.Join('|', (r.Parts ?? []).Select(p => string.Join(' ', p.Positions))) + "|" + string.Join(' ', r.Instance?.Matrix ?? []);
        }
        return o;
    }

    /// <summary>
    /// What was built from the adjusted element follows the adjustment: a wall joined to the one moved is drawn again as the step done
    /// again leaves it, as a snapshot draws it (audit 28.12.2026).
    /// </summary>
    [Fact]
    public void An_adjustment_draws_again_what_was_built_from_the_step()
    {
        var f = F();
        var a = f.Wall(0, 0, 5, 0);
        var b = f.Wall(5, 0, 5, 4);
        var start = f.Session.Snapshot();
        // Moved away: the corner opens. Adjusted to stay in place, a storey's worth higher or not at all: the corner is as it was.
        var moved = f.RunDiff("element.transform", new JsonObject { ["ids"] = new JsonArray(b), ["op"] = "move", ["by"] = J3(3, 0, 0) });
        Assert.NotEqual(Drawn(start)[a], Drawn(start, moved)[a]);
        var adjusted = f.Session.AmendLast(new JsonObject { ["by"] = J3(0, 0.001, 0) }, out _);
        var shown = Drawn(start, moved, adjusted);
        var whole = Drawn(f.Session.Snapshot());
        Assert.Equal(whole[b], shown[b]);
        Assert.Equal(whole[a], shown[a]);
    }

    /// <summary>
    /// An adjustment the command refuses leaves the builds as they were too: an edit after it still draws again what reads what it
    /// changes (audit 28.12.2026).
    /// </summary>
    [Fact]
    public void A_refused_adjustment_leaves_later_edits_drawing_what_they_change()
    {
        var f = F();
        var wall = f.Wall(0, 0, 5, 0);
        var start = f.Session.Snapshot();
        var offset = f.RunDiff("element.offset", new JsonObject { ["id"] = wall, ["side"] = J(2, 12), ["distance"] = 1 });
        var copy = f.Model.Entities.Last(e => e.Class == IfcClass.Wall).Id;
        Assert.NotEqual(wall, copy);
        // The command refuses a distance that is not positive: the step is left as it was.
        Assert.ThrowsAny<ModelException>(() => Amend(f, new JsonObject { ["distance"] = -1 }));
        // The storey raised: the walls on it go up with it, in the window too.
        var raised = f.RunDiff("storey.update", new JsonObject { ["id"] = f.Storey, ["elevation"] = 1 });
        var shown = Drawn(start, offset, raised);
        var whole = Drawn(f.Session.Snapshot());
        Assert.Equal(whole[copy], shown[copy]);
        Assert.Equal(whole[wall], shown[wall]);
    }

    /// <summary>
    /// What an adjustment no longer makes leaves the window: an array adjusted to fewer copies is drawn with those copies only, as a
    /// snapshot draws it (audit 28.12.2026).
    /// </summary>
    [Fact]
    public void An_adjustment_takes_out_of_the_window_what_it_no_longer_makes()
    {
        var f = F();
        var wall = f.Wall(0, 0, 0, 2);
        var start = f.Session.Snapshot();
        var made = f.RunDiff("element.array", new JsonObject { ["ids"] = new JsonArray(wall), ["count"] = 4, ["step"] = J3(3, 0, 0) });
        var adjusted = f.Session.AmendLast(new JsonObject { ["count"] = 2 }, out _);
        Assert.Equal(Drawn(f.Session.Snapshot()).Keys.Order(), Drawn(start, made, adjusted).Keys.Order());
    }
}
