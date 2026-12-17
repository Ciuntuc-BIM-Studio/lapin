using System.Diagnostics;
using System.Text.Json.Nodes;
using Lapin.Architecture;
using Lapin.Architecture.Shell;
using Lapin.Architecture.SpaceLayout;
using Lapin.Drafting;
using Lapin.Model;
using Lapin.Platform;
using Lapin.Studio;
using Xunit;
using Xunit.Abstractions;

namespace Lapin.Engine.Tests;

/// <summary>
/// The simple shell's stage A (docs/plan-shell-simple.md): the built house is the shell's, a command aimed at one of its elements is
/// refused (decision 3841); an older project's hand edits are read once, exactly, by edit mode's <c>conflict: "auto"</c>, so it
/// builds the same (3842); the live preview builds inside one open engine step, kept as one undo step on Done and taken back on
/// Cancel with every GlobalId as it was (3843).
/// </summary>
public class ShellGuardTests(ITestOutputHelper output)
{
    static (Fixture F, string Shell, string P, string[] Ax) Project()
    {
        var f = new Fixture(new ArchitectureModule(), new DraftingModule(), new StudioModule());
        var first = Spatial.Storeys(f.Model).First();
        f.Run("storey.update", new JsonObject { ["id"] = first.Id, ["name"] = "P", ["elevation"] = 0, ["height"] = 3 });
        foreach (var extra in Spatial.Storeys(f.Model).Skip(1).ToList()) f.Run("element.delete", new JsonObject { ["ids"] = new JsonArray(extra.Id) });
        f.Run("drafting.makeGrid", new JsonObject { ["x"] = new JsonArray(6, 6), ["y"] = new JsonArray(9) });
        var id = (string)f.Run("architecture.createShell", new JsonObject { ["name"] = "Casa", ["rectangle"] = new JsonArray(0, 0, 12, 9) })!["id"]!;
        var ax = Read(f, id)["axes"]!["x"]!.AsArray().Select(a => (string)a!["name"]!).ToArray();
        Op(f, id, new JsonObject { ["op"] = "knife", ["id"] = "k1", ["dir"] = "y", ["at"] = 4, ["storeyId"] = first.Id });
        return (f, id, first.Id, ax);
    }

    static JsonObject Read(Fixture f, string id) => f.Session.Query("architecture.readShell", new JsonObject { ["id"] = id })!.AsObject();
    static JsonObject Op(Fixture f, string id, JsonObject op) => f.Run("architecture.editShell", new JsonObject { ["id"] = id, ["op"] = op })!.AsObject();
    static string KnifeWall(Fixture f, string id, string storey, string knife) =>
        (string)Read(f, id)["storeys"]!.AsArray().Single(s => (string?)s!["storeyId"] == storey)!["built"]!["knives"]![knife]!.AsArray()[0]!;
    static JsonObject Knife(Fixture f, string id, string knife) => f.Model.Get(id)!.Attrs["knives"]!.AsArray().Single(k => (string?)k!["id"] == knife)!.AsObject();
    static JsonObject Spec(Fixture f, string id) => ShellModel.SpecOf(f.Model.Get(id)!);
    static JsonObject Draft(Fixture f, string id, JsonObject spec, JsonObject op) =>
        f.Session.Query("architecture.shellOp", new JsonObject { ["id"] = id, ["spec"] = spec.DeepClone(), ["op"] = op })!["spec"]!.AsObject();
    static Dictionary<string, string> Built(Fixture f, string id) =>
        Shells.BuiltBy(f.Model, id).ToDictionary(e => (string)e.Attrs[LayoutBuild.Key]!["key"]!, e => e.Id);

    [Fact]
    public void Every_build_is_guarded_and_a_command_aimed_at_a_built_element_is_refused()
    {
        var (f, id, p, _) = Project();
        Assert.True((bool)f.Run("architecture.applyShell", new JsonObject { ["id"] = id })!["built"]!);
        Assert.True(ShellGroups.Guarded(f.Model.Get(id)));
        var w = KnifeWall(f, id, p, "k1");
        var before = f.Model.Get(w)!.Attrs.ToJsonString();
        // Moved, renamed, moved alone, deleted: each refused with the way to go, and nothing changed.
        var moved = Assert.Throws<CommandException>(() => f.Run("architecture.updateWall", new JsonObject { ["id"] = w, ["y1"] = 4.5, ["y2"] = 4.5 }));
        Assert.Contains("shell „Casa”", moved.Message);
        Assert.Contains("double-click", moved.Message);
        Assert.Contains("Explode", moved.Message);
        Assert.Throws<CommandException>(() => f.Run("element.rename", new JsonObject { ["id"] = w, ["name"] = "Mine" }));
        // A member moved alone: refused, or left where the shell put it (a group's member is not carried out of it).
        _ = Record.Exception(() => f.Run("element.transform", new JsonObject { ["ids"] = new JsonArray(w), ["by"] = new JsonArray(0, 0.3) }));
        Assert.Throws<CommandException>(() => f.Run("element.delete", new JsonObject { ["ids"] = new JsonArray(w) }));
        Assert.Equal(before, f.Model.Get(w)!.Attrs.ToJsonString());
        // Nothing moved by hand, nothing to ask: moved() and edited() answer nothing.
        var edited = f.Session.Query("architecture.shellEdited", new JsonObject { ["id"] = id })!;
        Assert.Empty(edited["follows"]!.AsArray());
        Assert.Empty(edited["edited"]!.AsArray());
        // A copy is still the user's, a plain element.
        var count = f.Model.Entities.Count();
        f.Run("element.transform", new JsonObject { ["ids"] = new JsonArray(w), ["op"] = "copy", ["by"] = new JsonArray(0, 20) });
        Assert.True(f.Model.Entities.Count() > count);
        // The shell's own edits still build it, with the same ids.
        var ids = Built(f, id);
        Op(f, id, new JsonObject { ["op"] = "moveKnife", ["id"] = "k1", ["to"] = 5 });
        Assert.True((bool)f.Run("architecture.applyShell", new JsonObject { ["id"] = id, ["conflict"] = "auto" })!["built"]!);
        Assert.Equal(5, Walls.Start(f.Model.Get(w)!).Y, 6);
        Assert.All(Built(f, id), kv => Assert.True(!ids.TryGetValue(kv.Key, out var was) || was == kv.Value));
        // Exploded, its elements are plain: edited as any.
        var group = ShellGroups.GroupOf(f.Model, id)!;
        f.Run("group.ungroup", new JsonObject { ["ids"] = new JsonArray(group.Id) });
        f.Run("architecture.updateWall", new JsonObject { ["id"] = w, ["y1"] = 5.5, ["y2"] = 5.5 });
        Assert.Equal(5.5, Walls.Start(f.Model.Get(w)!).Y, 6);
    }

    [Fact]
    public void An_older_projects_hand_edits_are_read_once_by_auto_so_it_builds_the_same()
    {
        var (f, id, p, ax) = Project();
        Op(f, id, new JsonObject { ["op"] = "knife", ["id"] = "k2", ["dir"] = "x", ["axis"] = ax[1], ["offset"] = 1.5, ["storeyId"] = p });
        Assert.True((bool)f.Run("architecture.applyShell", new JsonObject { ["id"] = id })!["built"]!);
        var (w1, w2, wa) = (KnifeWall(f, id, p, "k1"), KnifeWall(f, id, p, "k2"), KnifeWall(f, id, p, ShellKnives.AxisId(ax[1])));
        var side = (string)Read(f, id)["storeys"]![0]!["built"]!["walls"]!.AsObject().First().Value![0]!;
        var x2 = Walls.Start(f.Model.Get(w2)!).X;
        var xa = Walls.Start(f.Model.Get(wa)!).X;
        // As an older project: k1's wall moved off the module, k2's moved, the wall on the first axis moved, a side wall renamed.
        ShellLegacy.ByHand(f, "architecture.updateWall", new JsonObject { ["id"] = w1, ["y1"] = 4.37, ["y2"] = 4.37 });
        ShellLegacy.ByHand(f, "architecture.updateWall", new JsonObject { ["id"] = w2, ["x1"] = x2 + 0.5, ["x2"] = x2 + 0.5 });
        ShellLegacy.ByHand(f, "architecture.updateWall", new JsonObject { ["id"] = wa, ["x1"] = xa + 0.3, ["x2"] = xa + 0.3 });
        ShellLegacy.ByHand(f, "element.rename", new JsonObject { ["id"] = side, ["name"] = "Mine" });
        Assert.False(ShellGroups.Guarded(f.Model.Get(id)));
        // Edit mode opened: the moves taken into the draft exactly, without a question.
        var draft = Draft(f, id, Spec(f, id), new JsonObject { ["op"] = "follow", ["exact"] = true });
        Assert.Equal(4.37, (double)draft["knives"]!.AsArray().Single(k => (string?)k!["id"] == "k1")!["at"]!, 6);
        // Done (auto): nothing asked; built the same, every wall where the user had put it; guarded from now on.
        var r = f.Run("architecture.applyShell", new JsonObject { ["id"] = id, ["spec"] = draft.DeepClone(), ["conflict"] = "auto" })!;
        Assert.Null(r["conflict"]);
        Assert.Null(r["axes"]);
        Assert.Equal(4.37, (double)Knife(f, id, "k1")["at"]!, 6);
        Assert.True((bool?)Knife(f, id, "k1")["exact"] ?? false);
        Assert.Equal(2.0, (double)Knife(f, id, "k2")["offset"]!, 6);
        Assert.Equal(4.37, Walls.Start(f.Model.Get(w1)!).Y, 6);
        Assert.Equal(x2 + 0.5, Walls.Start(f.Model.Get(w2)!).X, 6);
        Assert.Equal(xa + 0.3, Walls.Start(f.Model.Get(wa)!).X, 6);
        Assert.Equal("Mine", f.Model.Get(side)!.Name);
        var kept = f.Model.Get(id)!.Attrs["built"]!["kept"]!.AsArray().Select(x => (string?)x).ToList();
        Assert.Contains(wa, kept);
        Assert.Contains(side, kept);
        Assert.Equal(6, Read(f, id)["axes"]!["x"]![1]!["at"]!.GetValue<double>(), 6);
        Assert.True(ShellGroups.Guarded(f.Model.Get(id)));
        // From then on: kept as they are at every build, and no more hand edits.
        Op(f, id, new JsonObject { ["op"] = "moveKnife", ["id"] = "k1", ["to"] = 3 });
        f.Run("architecture.applyShell", new JsonObject { ["id"] = id, ["conflict"] = "auto" });
        Assert.Equal("Mine", f.Model.Get(side)!.Name);
        Assert.Equal(xa + 0.3, Walls.Start(f.Model.Get(wa)!).X, 6);
        Assert.Throws<CommandException>(() => f.Run("architecture.updateWall", new JsonObject { ["id"] = w1, ["y1"] = 2, ["y2"] = 2 }));
    }

    [Fact]
    public void Python_answers_still_work_on_an_older_project()
    {
        var (f, id, p, _) = Project();
        f.Run("architecture.applyShell", new JsonObject { ["id"] = id });
        var w = KnifeWall(f, id, p, "k1");
        ShellLegacy.ByHand(f, "architecture.updateWall", new JsonObject { ["id"] = w, ["y1"] = 4.37, ["y2"] = 4.37 });
        // build(): on_conflict replace, follow, exact unanswered: the module's rounding (decision 3770), as before.
        var r = f.Run("architecture.buildShell", new JsonObject { ["id"] = id, ["conflict"] = "replace" })!;
        Assert.True((bool)r["built"]!, r.ToJsonString());
        Assert.Equal(4.4, (double)Knife(f, id, "k1")["at"]!, 6);
    }

    [Fact]
    public void The_live_preview_builds_in_one_open_step_kept_as_one_undo_step_or_taken_back_with_its_ids()
    {
        var (f, id, p, _) = Project();
        f.Run("architecture.applyShell", new JsonObject { ["id"] = id });
        var ids = Built(f, id);
        var model = Snapshot(f);
        var label = f.Session.History.UndoLabel;

        // Cancel: three previews, then the step rolled back: the model and every GlobalId as before edit mode.
        f.Session.Begin("Apply shell");
        var spec = Spec(f, id);
        foreach (var at in new[] { 5.0, 6.0, 3.0 })
        {
            spec = Draft(f, id, spec, new JsonObject { ["op"] = "moveKnife", ["id"] = "k1", ["to"] = at });
            var r = f.Run("architecture.applyShell", new JsonObject { ["id"] = id, ["spec"] = spec.DeepClone(), ["conflict"] = "auto" })!;
            Assert.True((bool)r["built"]!, r.ToJsonString());
            Assert.Equal(at, Walls.Start(f.Model.Get(KnifeWall(f, id, p, "k1"))!).Y, 6);
        }
        // A knife added makes new elements in the preview.
        spec = Draft(f, id, spec, new JsonObject { ["op"] = "knife", ["id"] = "k9", ["dir"] = "x", ["at"] = 9, ["storeyId"] = p });
        f.Run("architecture.applyShell", new JsonObject { ["id"] = id, ["spec"] = spec.DeepClone(), ["conflict"] = "auto" });
        Assert.True(Built(f, id).Count > ids.Count);
        f.Session.Rollback();
        Assert.Equal(model, Snapshot(f));
        Assert.Equal(ids, Built(f, id));
        Assert.Equal(label, f.Session.History.UndoLabel);

        // Done: the previews kept as one undo step; the ids of what stayed the same.
        f.Session.Begin("Apply shell");
        spec = Spec(f, id);
        foreach (var at in new[] { 5.0, 7.0 })
        {
            spec = Draft(f, id, spec, new JsonObject { ["op"] = "moveKnife", ["id"] = "k1", ["to"] = at });
            f.Run("architecture.applyShell", new JsonObject { ["id"] = id, ["spec"] = spec.DeepClone(), ["conflict"] = "auto" });
        }
        // Done applies the draft once more: the same as the last preview, nothing rebuilt.
        Assert.False((bool)f.Run("architecture.applyShell", new JsonObject { ["id"] = id, ["spec"] = spec.DeepClone(), ["conflict"] = "auto" })!["built"]!);
        f.Session.Commit();
        Assert.Equal("Apply shell", f.Session.History.UndoLabel);
        Assert.Equal(7, Walls.Start(f.Model.Get(KnifeWall(f, id, p, "k1"))!).Y, 6);
        Assert.All(Built(f, id), kv => Assert.True(!ids.TryGetValue(kv.Key, out var was) || was == kv.Value));
        // One undo: back to before edit mode.
        f.Session.Undo();
        Assert.Equal(model, Snapshot(f));
        Assert.Equal(label, f.Session.History.UndoLabel);
    }

    [Fact]
    public void A_preview_build_of_a_two_storey_house_is_fast()
    {
        var (f, id, p, ax) = Project();
        var e = (string)f.Run("storey.create", new JsonObject { ["name"] = "E", ["elevation"] = 3, ["height"] = 3 })!["id"]!;
        Op(f, id, new JsonObject { ["op"] = "knife", ["id"] = "k2", ["dir"] = "x", ["at"] = 9, ["every"] = true });
        Op(f, id, new JsonObject { ["op"] = "room", ["id"] = "living", ["function"] = "Living", ["target"] = 30 });
        Op(f, id, new JsonObject { ["op"] = "room", ["id"] = "bed", ["function"] = "Bedroom", ["target"] = 14 });
        Op(f, id, new JsonObject { ["op"] = "room", ["id"] = "stair", ["kind"] = "stair" });
        foreach (var st in new[] { p, e })
        {
            var cells = Read(f, id)["storeys"]!.AsArray().Single(s => (string?)s!["storeyId"] == st)!["cells"]!.AsArray();
            var c = cells.Select(x => (string)x!["id"]!).ToList();
            Op(f, id, new JsonObject { ["op"] = "assign", ["storeyId"] = st, ["space"] = "stair", ["cells"] = new JsonArray(c[0]) });
            Op(f, id, new JsonObject { ["op"] = "assign", ["storeyId"] = st, ["space"] = st == p ? "living" : "bed", ["cells"] = new JsonArray([.. c.Skip(1).Select(x => (JsonNode)x)]) });
        }
        f.Run("architecture.applyShell", new JsonObject { ["id"] = id });
        f.Session.Begin("Apply shell");
        var spec = Spec(f, id);
        var times = new List<double>();
        foreach (var at in new[] { 4.5, 5.0, 4.0, 3.5 })
        {
            spec = Draft(f, id, spec, new JsonObject { ["op"] = "moveKnife", ["id"] = "k1", ["to"] = at });
            var sw = Stopwatch.StartNew();
            f.Run("architecture.applyShell", new JsonObject { ["id"] = id, ["spec"] = spec.DeepClone(), ["conflict"] = "auto" });
            times.Add(sw.Elapsed.TotalMilliseconds);
        }
        f.Session.Rollback();
        output.WriteLine($"{Shells.BuiltBy(f.Model, id).Count} elements; preview builds: {string.Join(", ", times.Select(t => $"{t:F0} ms"))}");
        // Generous for a Debug build on a CI machine; measured figures go to docs/history.md.
        Assert.True(times.Skip(1).Average() < 3000, string.Join(", ", times));
        _ = ax;
    }

    static string Snapshot(Fixture f) => string.Join("\n", f.Model.Entities.OrderBy(e => e.Id, StringComparer.Ordinal)
        .Select(e => $"{e.Id} {e.Class} {e.Name} {e.Attrs.ToJsonString()}"));
}
