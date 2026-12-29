using System.Text.Json.Nodes;
using Lapin.Model;
using Lapin.Platform;
using Lapin.Host;
using Lapin.Protocol;

namespace Lapin.Engine.Tests;

/// <summary>
/// The undo history (forum topic 555, decision 3872): the steps listed by name, most recent first; several
/// undone or done again in one call; and how many steps undo keeps (none dropped by default, as before).
/// </summary>
public sealed class UndoHistoryTests
{
    static List<string> Labels(IReadOnlyList<Transaction> steps) => [.. steps.Select(t => t.Label)];

    static Fixture ThreeEdits(out string[] walls)
    {
        var f = new Fixture();
        var a = f.Wall(0, 0, 5, 0);
        var b = f.Wall(0, 5, 5, 5);
        f.Run("element.rename", new JsonObject { ["id"] = b, ["name"] = "Façade" });
        walls = [a, b];
        return f;
    }

    [Fact]
    public void The_steps_are_listed_most_recent_first()
    {
        var f = ThreeEdits(out _);
        var before = Labels(f.Session.History.UndoStepsOf(History.Me));
        Assert.Equal("Rename", before[0]);
        Assert.Equal(f.Session.History.UndoLabel, before[0]);
        Assert.Empty(f.Session.History.RedoStepsOf(History.Me));
        var count = before.Count;

        f.Session.Undo();
        Assert.Equal(count - 1, f.Session.History.UndoStepsOf(History.Me).Count);
        Assert.Equal(["Rename"], Labels(f.Session.History.RedoStepsOf(History.Me)));
        f.Session.Undo();
        // The redo list: what redo would do next first.
        Assert.Equal(f.Session.History.RedoLabel, f.Session.History.RedoStepsOf(History.Me)[0].Label);
        Assert.Equal("Rename", f.Session.History.RedoStepsOf(History.Me)[^1].Label);
    }

    [Fact]
    public void Several_steps_are_undone_and_done_again_in_one_call_with_one_diff()
    {
        var f = ThreeEdits(out var walls);
        var depth = f.Session.History.UndoStepsOf(History.Me).Count;
        var diff = f.Session.Undo(null, 2);
        // The rename and the second wall gone; the first wall stays.
        Assert.Null(f.Model.Get(walls[1]));
        Assert.NotNull(f.Model.Get(walls[0]));
        Assert.Contains(walls[1], diff.RemovedNodes);
        Assert.Equal(1, diff.RemovedNodes.Count(x => x == walls[1]));
        Assert.Equal(depth - 2, f.Session.History.UndoStepsOf(History.Me).Count);
        Assert.Equal(2, f.Session.History.RedoStepsOf(History.Me).Count);

        var again = f.Session.Redo(null, 2);
        Assert.Equal("Façade", f.Model.Get(walls[1])!.Name);
        Assert.Contains(again.Nodes, n => n.Id == walls[1]);
        Assert.Equal("Rename", f.Session.History.UndoLabel);
        Assert.False(f.Session.History.CanRedo);
    }

    [Fact]
    public void A_count_past_the_history_stops_at_its_end()
    {
        var f = ThreeEdits(out var walls);
        f.Session.Undo(null, 1000);
        Assert.False(f.Session.History.CanUndo);
        Assert.Null(f.Model.Get(walls[0]));
        f.Session.Redo(null, 1000);
        Assert.False(f.Session.History.CanRedo);
        Assert.Equal("Façade", f.Model.Get(walls[1])!.Name);
    }

    [Fact]
    public void Each_step_is_journalled_as_one_undo()
    {
        var f = ThreeEdits(out _);
        var kinds = new List<string>();
        f.Session.HistoryChanged += e => kinds.Add(e.Kind);
        f.Session.Undo(null, 3);
        Assert.Equal(["undo", "undo", "undo"], kinds);
    }

    [Fact]
    public void No_limit_by_default()
    {
        var f = new Fixture();
        Assert.Equal(0, f.Session.History.Limit);
        var start = f.Session.History.UndoStepsOf(History.Me).Count;
        for (var i = 0; i < 30; i++) f.Wall(i, 0, i + 0.5, 0);
        Assert.Equal(start + 30, f.Session.History.UndoStepsOf(History.Me).Count);
    }

    [Fact]
    public void The_limit_keeps_the_latest_steps_and_the_project_still_knows_it_changed()
    {
        var f = new Fixture();
        f.Session.History.MarkSaved();
        f.Session.History.Limit = 3;
        var walls = Enumerable.Range(0, 5).Select(i => f.Wall(i, 0, i + 0.5, 0)).ToList();
        Assert.Equal(3, f.Session.History.UndoStepsOf(History.Me).Count);
        f.Session.Undo(null, 10);
        // The two oldest steps are kept in the model, out of reach of undo.
        Assert.False(f.Session.History.CanUndo);
        Assert.NotNull(f.Model.Get(walls[0]));
        Assert.NotNull(f.Model.Get(walls[1]));
        Assert.Null(f.Model.Get(walls[2]));
        // Undone to the oldest step kept is still not the project as saved.
        Assert.True(f.Session.History.Dirty);
        f.Session.Redo(null, 10);
        Assert.Equal(3, f.Session.History.UndoStepsOf(History.Me).Count);
    }

    /// <summary>
    /// Decision 4347: past the history's byte budget the oldest steps go, as by the steps limit, the last one always kept; a step
    /// that only adds costs nothing (what it put in is the model), one that replaces or removes costs what it took out.
    /// </summary>
    [Fact]
    public void Past_the_byte_budget_the_oldest_steps_go_and_the_last_stays()
    {
        var f = new Fixture();
        var h = f.Session.History;
        Assert.Equal(History.DefaultByteBudget, h.ByteBudget);
        var walls = Enumerable.Range(0, 6).Select(i => f.Wall(i, 0, i + 0.5, 0)).ToList();
        var added = h.Done[^1];
        foreach (var w in walls) f.Run("element.rename", new JsonObject { ["id"] = w, ["name"] = "Renamed " + w });
        var renamed = h.Done[^1];
        f.Run("element.delete", new JsonObject { ["ids"] = new JsonArray([.. walls.Select(w => (JsonNode)w)]) });
        var deleted = h.Done[^1];
        Assert.True(History.HeldBytes(deleted) > History.HeldBytes(renamed));
        Assert.True(History.HeldBytes(deleted) > History.HeldBytes(added));
        var steps = h.UndoStepsOf(History.Me).Count;
        // A budget below the last step alone keeps that step only.
        h.ByteBudget = 1;
        Assert.Single(h.UndoStepsOf(History.Me));
        Assert.Same(deleted, h.Done[^1]);
        f.Session.Undo();
        Assert.All(walls, w => Assert.NotNull(f.Model.Get(w)));
        Assert.False(h.CanUndo);
        Assert.True(h.Dirty);
        f.Session.Redo();
        // Room for every step again: new ones are kept, the dropped stay dropped.
        h.ByteBudget = 0;
        f.Wall(20, 0, 21, 0);
        Assert.Equal(2, h.UndoStepsOf(History.Me).Count);
        Assert.True(steps > 2);
        Assert.True(h.UndoBytes > 0);
    }

    [Fact]
    public void Lowering_the_limit_drops_the_oldest_steps_at_once()
    {
        var f = new Fixture();
        for (var i = 0; i < 6; i++) f.Wall(i, 0, i + 0.5, 0);
        f.Session.History.Limit = 2;
        Assert.Equal(2, f.Session.History.UndoStepsOf(History.Me).Count);
        f.Session.History.Limit = 0;
        f.Wall(10, 0, 11, 0);
        Assert.Equal(3, f.Session.History.UndoStepsOf(History.Me).Count);
    }

    [Fact]
    public void A_shared_history_is_never_trimmed_and_each_lists_only_their_own()
    {
        var f = new Fixture();
        f.Session.History.Limit = 1;
        var mine = f.Wall(0, 0, 5, 0);
        f.Session.Author = "p1";
        f.Wall(0, 10, 5, 10);
        f.Wall(0, 20, 5, 20);
        f.Session.Author = History.Me;
        // The guest's two steps are both theirs to undo; mine is mine.
        Assert.Equal(["Wall", "Wall"], Labels(f.Session.History.UndoStepsOf("p1")));
        Assert.Single(f.Session.History.UndoStepsOf(History.Me));
        f.Session.Undo("p1", 2);
        Assert.Empty(f.Session.History.UndoStepsOf("p1"));
        Assert.Equal(2, f.Session.History.RedoStepsOf("p1").Count);
        Assert.NotNull(f.Model.Get(mine));
        Assert.Empty(f.Session.History.RedoStepsOf(History.Me));
    }

    [Fact]
    public void A_refused_step_ends_the_run_and_keeps_what_was_undone()
    {
        var f = new Fixture();
        var first = f.Wall(0, 0, 5, 0);
        var second = f.Wall(0, 5, 5, 5);
        f.Session.Author = "p1";
        f.Run("element.rename", new JsonObject { ["id"] = first, ["name"] = "Theirs" });
        f.Session.Author = History.Me;
        f.Session.Undo(null, 2);
        // My second wall undone; the first refused (the guest changed it since), left as it is and said.
        Assert.Null(f.Model.Get(second));
        Assert.Equal("Theirs", f.Model.Get(first)!.Name);
        Assert.Contains(f.Session.TakeWarnings(), w => w.Contains("changed it after you"));
    }

    // ------------------------------------------------------------ the protocol

    static JsonObject Call(EngineDispatcher d, string method, JsonObject? p = null)
    {
        var (reply, _) = d.Handle(new JsonObject { ["id"] = 1, ["method"] = method, ["params"] = p ?? [] }.ToJsonString());
        var o = (JsonObject)JsonNode.Parse(BinaryFrame.HeaderText(reply))!;
        if (o["error"] is { } err) throw new InvalidOperationException((string)err!);
        return o["result"] as JsonObject ?? [];
    }

    [Fact]
    public void The_protocol_lists_steps_undoes_several_and_sets_the_limit()
    {
        var f = ThreeEdits(out var walls);
        var d = new EngineDispatcher(f.Session, PackageFiles.Create());
        var h = Call(d, "doc.history");
        Assert.Equal("Rename", (string?)h["undo"]![0]!["label"]);
        Assert.Empty(h["redo"]!.AsArray());
        Assert.Equal(0, (int)h["limit"]!);
        var depth = (int)h["undoCount"]!;
        Assert.Single(Call(d, "doc.history", new JsonObject { ["max"] = 1 })["undo"]!.AsArray());

        Call(d, "doc.undo", new JsonObject { ["count"] = 2 });
        Assert.Null(f.Model.Get(walls[1]));
        h = Call(d, "doc.history");
        Assert.Equal(depth - 2, (int)h["undoCount"]!);
        Assert.Equal(2, (int)h["redoCount"]!);
        // Without a count, one step, as always.
        Call(d, "doc.redo");
        Assert.NotNull(f.Model.Get(walls[1]));
        Call(d, "doc.redo", new JsonObject { ["count"] = 5 });
        Assert.Equal("Façade", f.Model.Get(walls[1])!.Name);

        Assert.Equal(50, (int)Call(d, "doc.undoLimit", new JsonObject { ["limit"] = 50 })["limit"]!);
        Assert.Equal(50, f.Session.History.Limit);
        Assert.Equal(50, (int)Call(d, "doc.undoLimit")["limit"]!);
        Assert.Equal(0, (int)Call(d, "doc.undoLimit", new JsonObject { ["limit"] = 0 })["limit"]!);

        // The memory the steps may hold (decision 4347, in Preferences since 23.12.2026): 64 MB unless told, 0 for no limit, in MB.
        Assert.Equal(64, (double)Call(d, "doc.undoLimit")["budgetMb"]!);
        var set = Call(d, "doc.undoLimit", new JsonObject { ["budgetMb"] = 256 });
        Assert.Equal(256, (double)set["budgetMb"]!);
        Assert.Equal(256L << 20, f.Session.History.ByteBudget);
        Assert.Equal(0, (int)set["limit"]!);
        Assert.Equal(0, (double)Call(d, "doc.undoLimit", new JsonObject { ["limit"] = 20, ["budgetMb"] = 0 })["budgetMb"]!);
        Assert.Equal(0, f.Session.History.ByteBudget);
        Assert.Equal(20, f.Session.History.Limit);
        Assert.Throws<InvalidOperationException>(() => Call(d, "doc.undoLimit", new JsonObject { ["budgetMb"] = -1 }));
        Assert.Throws<InvalidOperationException>(() => Call(d, "doc.undoLimit", new JsonObject { ["budgetMb"] = "lots" }));
        Assert.Equal(0, f.Session.History.ByteBudget);
        Call(d, "doc.undoLimit", new JsonObject { ["budgetMb"] = 64 });
        Assert.Equal(History.DefaultByteBudget, f.Session.History.ByteBudget);
    }

    [Fact]
    public void Guests_list_their_steps_and_undo_as_before_but_never_set_the_limit()
    {
        Assert.Null(EngineDispatcher.AllowedRemote("doc.history", [], "viewer"));
        Assert.Null(EngineDispatcher.AllowedRemote("doc.undo", new JsonObject { ["count"] = 3 }, "editor"));
        Assert.NotNull(EngineDispatcher.AllowedRemote("doc.undo", new JsonObject { ["count"] = 3 }, "viewer"));
        Assert.Equal("Only the host can do that.", EngineDispatcher.AllowedRemote("doc.undoLimit", new JsonObject { ["limit"] = 5 }, "editor"));
        Assert.Equal("Only the host can do that.", EngineDispatcher.AllowedRemote("doc.undoLimit", new JsonObject { ["budgetMb"] = 0 }, "editor"));
    }
}
