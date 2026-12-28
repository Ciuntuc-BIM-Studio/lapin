using System.Runtime.CompilerServices;
using System.Text.Json.Nodes;
using Lapin.Architecture;
using Lapin.Host;
using Lapin.Protocol;
using Lapin.Model;
using Lapin.Platform;

namespace Lapin.Engine.Tests;

/// <summary>The recovery journal: a session that ends without saving loses nothing.</summary>
public sealed class RecoveryTests : IDisposable
{
    readonly string _dir = Directory.CreateTempSubdirectory("lapin-recovery-").FullName;
    public void Dispose() => Directory.Delete(_dir, recursive: true);

    string[] Journals => Directory.GetFiles(Path.Combine(_dir, "recovery"));

    static void Same(IModelView a, IModelView b)
    {
        Assert.Equal(a.Entities.Select(e => e.Id), b.Entities.Select(e => e.Id));
        foreach (var e in a.Entities) Assert.True(JsonNode.DeepEquals(e.Attrs, b.Get(e.Id)!.Attrs), e.Class);
        Assert.Equal(a.Relations.Select(r => (r.Id, r.Relating, string.Join(",", r.Related))), b.Relations.Select(r => (r.Id, r.Relating, string.Join(",", r.Related))));
    }

    /// <summary>
    /// A session that ends as a crash ends it: nothing disposed, the journal's
    /// handle gone with the process. The process lives on here, so the session
    /// and its journal are dropped and collected (the handle's finaliser lets
    /// the file go); <paramref name="work"/> hands back what the test still needs.
    /// </summary>
    T Crashed<T>(Func<Fixture, T> work)
    {
        var result = Run(work);
        GC.Collect();
        GC.WaitForPendingFinalizers();
        GC.Collect();
        return result;

        [MethodImpl(MethodImplOptions.NoInlining)]
        T Run(Func<Fixture, T> w)
        {
            var f = new Fixture();
            _ = new Recovery(_dir, f.Session);
            return w(f);
        }
    }

    [Fact]
    public void A_new_projects_unsaved_work_comes_back_with_its_undo_history()
    {
        var (model, a, usage) = Crashed(f =>
        {
            var a = f.Wall(0, 0, 5, 0);
            f.Wall(5, 0, 5, 4);
            f.Run("architecture.flipWall", new JsonObject { ["id"] = a });
            f.Session.Undo();          // the flip undone…
            f.Session.Redo();          // …and done again
            f.Wall(0, 4, 5, 4);
            f.Session.Undo();          // the last wall undone: not in the model, but redoable
            return (f.Model, a, f.Usage(a));
        });

        var g = new Fixture();
        using var next = new Recovery(_dir, g.Session);
        var work = Assert.Single(next.List());
        Assert.Null(work.Path);
        Assert.Equal(7, work.Edits);   // 3 walls, a flip, an undo, a redo, an undo
        Assert.Equal("Wall", work.LastEdit);
        next.Restore(work.File);

        Same(model, g.Model);
        Assert.True(g.Session.History.Dirty);
        Assert.Equal(usage, g.Usage(a));
        Assert.True(g.Session.History.CanRedo);
        g.Session.Redo();
        Assert.Equal(3, g.Model.OfClass(IfcClass.Wall).Count());
    }

    [Fact]
    public void Work_on_a_saved_project_comes_back_on_top_of_its_file_and_not_on_a_changed_one()
    {
        var path = Path.Combine(_dir, "house.lapin");
        var model = Crashed(f =>
        {
            f.Wall(0, 0, 5, 0);
            PackageFiles.Create().Save(f.Session, path);   // saving starts the journal again
            Assert.Single(Journals);
            f.Wall(0, 3, 5, 3);
            return f.Model;
        });

        var g = new Fixture();
        using (var next = new Recovery(_dir, g.Session))
        {
            var work = Assert.Single(next.List());
            Assert.Equal(path, work.Path);
            Assert.Equal(1, work.Edits);
            next.Restore(work.File);
            Same(model, g.Model);
            Assert.Equal(path, g.Session.Path);
        }   // ends with the work unsaved: its journal stays

        // The same work on a file saved since by someone else: refused.
        var h = new Fixture();
        using var other = new Recovery(_dir, h.Session);
        var stale = Assert.Single(other.List());
        h.Wall(9, 9, 10, 9);
        PackageFiles.Create().Save(h.Session, path);
        Assert.Throws<CommandException>(() => other.Restore(stale.File));
    }

    [Fact]
    public void An_undo_and_a_redo_after_a_save_come_back_with_their_changes()
    {
        var path = Path.Combine(_dir, "undo.lapin");
        var (model, a, b) = Crashed(f =>
        {
            var b = f.Wall(0, 5, 5, 5);
            f.Session.Undo();                                // b undone before the save
            var a = f.Wall(0, 0, 5, 0);
            PackageFiles.Create().Save(f.Session, path);     // the file has a, not b
            f.Session.Undo();                                // a undone: the history read from the file never held it
            f.Session.Redo();                                // …done again…
            f.Session.Undo();                                // …and undone once more
            return (f.Model, a, b);
        });
        Assert.Null(model.Get(a));

        var g = new Fixture();
        using var next = new Recovery(_dir, g.Session);
        next.Restore(Assert.Single(next.List()).File);
        Same(model, g.Model);
        Assert.Null(g.Model.Get(a));
        Assert.Null(g.Model.Get(b));
    }

    [Fact]
    public void A_redo_of_an_edit_undone_before_the_save_comes_back()
    {
        var path = Path.Combine(_dir, "redo.lapin");
        var (model, b) = Crashed(f =>
        {
            var b = f.Wall(0, 5, 5, 5);
            f.Session.Undo();
            PackageFiles.Create().Save(f.Session, path);     // the file has no b
            f.Session.Redo();                                // b again: the history read from the file cannot redo it
            return (f.Model, b);
        });
        Assert.NotNull(model.Get(b));

        var g = new Fixture();
        using var next = new Recovery(_dir, g.Session);
        next.Restore(Assert.Single(next.List()).File);
        Same(model, g.Model);
        Assert.True(g.Session.History.CanUndo);
    }

    [Fact]
    public void A_line_cut_off_by_the_crash_is_left_out()
    {
        var f = new Fixture();
        var journal = new Recovery(_dir, f.Session);
        f.Wall(0, 0, 5, 0);
        f.Wall(0, 2, 5, 2);
        journal.Dispose();   // (keeps the file: there are unsaved edits)
        var file = Journals.Single();
        File.AppendAllText(file, """{"op":"tx","label":"Wall","entit""");

        var g = new Fixture();
        using var next = new Recovery(_dir, g.Session);
        next.Restore(Assert.Single(next.List()).File);
        Assert.Equal(2, g.Model.OfClass(IfcClass.Wall).Count());
    }

    [Fact]
    public void A_clean_ending_or_an_old_journal_without_edits_leaves_nothing_behind()
    {
        var f = new Fixture();
        using (new Recovery(_dir, f.Session)) { }
        Assert.Empty(Journals);

        // A journal a session started, never wrote in, and left behind (its lock gone with it).
        var stale = Path.Combine(_dir, "recovery", "20260101-000000-00000000.jsonl");
        File.WriteAllText(stale, """{"op":"start","at":"2026-01-01T00:00:00+00:00","product":"test","path":null,"base":{"entities":[],"relations":[],"classes":{}}}""" + "\n");
        File.SetLastWriteTimeUtc(stale, DateTime.UtcNow.AddMinutes(-1));
        var g = new Fixture();
        using var next = new Recovery(_dir, g.Session);
        Assert.Empty(next.List());
        Assert.False(File.Exists(stale));
        Assert.Equal([next.CurrentFile!], Journals);   // only the open session's own
    }

    [Fact]
    public void A_second_instance_leaves_the_first_ones_live_journal_alone()
    {
        var f = new Fixture();
        using var first = new Recovery(_dir, f.Session);   // open, no edit yet: an empty file, but in use
        var g = new Fixture();
        using (var second = new Recovery(_dir, g.Session))
        {
            Assert.Empty(second.List());
            Assert.True(File.Exists(first.CurrentFile!));
            Assert.Throws<CommandException>(() => second.Discard(first.CurrentFile!));
        }

        // The first goes on writing in its journal, which is still where it was.
        f.Wall(0, 0, 5, 0);
        f.Wall(0, 2, 5, 2);
        first.Dispose();   // unsaved edits: kept
        var h = new Fixture();
        using var next = new Recovery(_dir, h.Session);
        Assert.Equal(2, Assert.Single(next.List()).Edits);
    }

    [Fact]
    public void Another_project_over_unsaved_work_keeps_its_journal_a_save_does_not()
    {
        var f = new Fixture();
        using var journal = new Recovery(_dir, f.Session);
        f.Wall(0, 0, 5, 0);
        var unsaved = journal.CurrentFile!;
        f.Session.New();   // the work is gone from the session: its journal is the only trace of it
        Assert.NotEqual(unsaved, journal.CurrentFile);
        Assert.True(File.Exists(unsaved));

        f.Wall(1, 1, 4, 1);
        PackageFiles.Create().Save(f.Session, Path.Combine(_dir, "a.lapin"));   // saved: that journal is not needed
        Assert.Equal(new[] { unsaved, journal.CurrentFile! }.Order(), Journals.Order());

        var g = new Fixture();
        using var next = new Recovery(_dir, g.Session);
        var work = Assert.Single(next.List());
        Assert.Equal(unsaved, work.File);
        Assert.Equal(1, work.Edits);
    }

    [Fact]
    public void Restoring_earlier_work_over_unsaved_work_keeps_the_latters_journal()
    {
        Crashed(f => f.Wall(0, 0, 5, 0));
        var g = new Fixture();
        using (var next = new Recovery(_dir, g.Session))
        {
            g.Wall(9, 9, 10, 9);   // unsaved work of its own
            var own = next.CurrentFile!;
            next.Restore(Assert.Single(next.List()).File);
            Assert.NotEqual(own, next.CurrentFile);
            Assert.True(File.Exists(own));
            var h = new Fixture();
            using var third = new Recovery(_dir, h.Session);
            var work = Assert.Single(third.List());   // the restored journal is in use again; the other is on offer
            Assert.Equal(own, work.File);
            Assert.Equal(1, work.Edits);
        }
    }

    /// <summary>A session with its journal and the host's dispatcher (imports by path go through it), ended as a crash ends it.</summary>
    T CrashedHost<T>(Func<Fixture, EngineDispatcher, T> work)
    {
        var result = Run(work);
        GC.Collect();
        GC.WaitForPendingFinalizers();
        GC.Collect();
        return result;

        [MethodImpl(MethodImplOptions.NoInlining)]
        T Run(Func<Fixture, EngineDispatcher, T> w)
        {
            var f = new Fixture();
            var d = new EngineDispatcher(f.Session, PackageFiles.Create(), new Recovery(_dir, f.Session));
            return w(f, d);
        }
    }

    [Fact]
    public void An_import_from_a_file_is_journalled_by_the_file_and_done_again_on_recovery()
    {
        var ifc = Path.Combine(_dir, "cubes.ifc");
        File.WriteAllText(ifc, SharedBodyTests.Cubes(3));
        var model = CrashedHost((f, d) =>
        {
            var (reply, diff) = d.Handle(new JsonObject { ["id"] = 1, ["method"] = "project.importIfc", ["params"] = new JsonObject { ["path"] = ifc } }.ToJsonString());
            Assert.NotNull(diff);
            Assert.Null(JsonNode.Parse(BinaryFrame.HeaderText(reply))!["error"]);
            f.Wall(0, 10, 5, 10);
            return f.Model;
        });
        // The journal holds the import as one small line, not its every entity and body.
        var journal = Assert.Single(Journals);
        var lines = File.ReadAllLines(journal);
        var import = Assert.Single(lines, l => l.Contains("\"op\":\"import\""));
        Assert.DoesNotContain("v64", import);
        Assert.True(new FileInfo(journal).Length < 20_000, $"{new FileInfo(journal).Length} bytes");

        var g = new Fixture();
        using var next = new Recovery(_dir, g.Session);
        var work = Assert.Single(next.List());
        Assert.Equal(2, work.Edits);
        next.Restore(work.File);
        // Done again from the file, with the same ids (the shared body's, the containment's), the wall after it on top.
        Same(model, g.Model);
        Assert.Equal(3, g.Model.OfClass("IfcBuildingElementProxy").Count());
        Assert.Single(g.Model.OfClass(StoredBodies.SharedClass));
        Assert.True(g.Session.History.CanUndo);
    }

    [Fact]
    public void An_import_whose_file_changed_since_cannot_be_brought_back()
    {
        var ifc = Path.Combine(_dir, "cubes.ifc");
        File.WriteAllText(ifc, SharedBodyTests.Cubes(2));
        CrashedHost((f, d) => { d.Handle(new JsonObject { ["id"] = 1, ["method"] = "project.importIfc", ["params"] = new JsonObject { ["path"] = ifc } }.ToJsonString()); return 0; });
        File.WriteAllText(ifc, SharedBodyTests.Cubes(4));
        var g = new Fixture();
        using var next = new Recovery(_dir, g.Session);
        var work = Assert.Single(next.List());
        var ex = Assert.Throws<CommandException>(() => next.Restore(work.File));
        Assert.Contains("changed since", ex.Message);
    }
    /// <summary>
    /// A recovery that fails partway (its import's file changed since, after its starting model was loaded) puts the open project back as
    /// it was: its model, undo steps, unsaved state and file, and its own journal goes on recording (audit 24.12.2026, E1).
    /// </summary>
    [Fact]
    public void A_recovery_that_fails_partway_leaves_the_open_project_as_it_was()
    {
        var ifc = Path.Combine(_dir, "cubes.ifc");
        File.WriteAllText(ifc, SharedBodyTests.Cubes(2));
        // An earlier session ended with its import unsaved (closed, not crashed, so no collection is waited for: its journal stays).
        var f0 = new Fixture();
        using (var r0 = new Recovery(_dir, f0.Session))
            new EngineDispatcher(f0.Session, PackageFiles.Create(), r0).Handle(new JsonObject { ["id"] = 1, ["method"] = "project.importIfc", ["params"] = new JsonObject { ["path"] = ifc } }.ToJsonString());
        File.WriteAllText(ifc, SharedBodyTests.Cubes(4));

        var path = Path.Combine(_dir, "mine.lapin");
        var g = new Fixture();
        var next = new Recovery(_dir, g.Session);
        var stale = Assert.Single(next.List());
        g.Wall(0, 0, 5, 0);
        PackageFiles.Create().Save(g.Session, path);
        var w = g.Wall(5, 0, 5, 4);   // unsaved, in this session's own journal
        var own = next.CurrentFile!;
        var before = g.Model.Entities.Select(e => e.Id).ToList();

        Assert.Throws<CommandException>(() => next.Restore(stale.File));

        Assert.Equal(before, g.Model.Entities.Select(e => e.Id));
        Assert.NotNull(g.Model.Get(w));
        Assert.Equal(path, g.Session.Path);
        Assert.True(g.Session.History.Dirty);
        Assert.True(g.Session.History.CanUndo);
        Assert.Equal(own, next.CurrentFile);
        g.Session.Undo();
        Assert.Null(g.Model.Get(w));
        Assert.False(g.Session.History.Dirty);
        g.Session.Redo();
        g.Wall(0, 4, 5, 4);
        var model = g.Model;
        Assert.Equal(3, model.OfClass(IfcClass.Wall).Count());

        // This session's journal still brings its own work back on top of its file, the edits after the failed restore included.
        next.Dispose();   // closed with the work unsaved: its journal stays
        var h = new Fixture();
        using var third = new Recovery(_dir, h.Session);
        var work = Assert.Single(third.List(), x => x.File == own);
        third.Restore(work.File);
        Assert.Equal(3, h.Model.OfClass(IfcClass.Wall).Count());
        Assert.Equal(path, h.Session.Path);
    }

    /// <summary>
    /// What was drawn before a save and changed after it comes back where it was among the others: the file gives each entity its place
    /// anew, so the journal's places are the crashed session's, not the file's (audit 28.12.2026).
    /// </summary>
    [Fact]
    public void An_element_changed_after_a_save_comes_back_in_its_place_among_the_others()
    {
        var path = Path.Combine(_dir, "order.lapin");
        var (model, a) = Crashed(f =>
        {
            var a = f.Wall(0, 0, 5, 0);
            f.Wall(0, 3, 5, 3);
            f.Wall(0, 6, 5, 6);
            PackageFiles.Create().Save(f.Session, path);
            f.Run("element.rename", new JsonObject { ["id"] = a, ["name"] = "The first" });
            return (f.Model, a);
        });

        var g = new Fixture();
        using var next = new Recovery(_dir, g.Session);
        next.Restore(Assert.Single(next.List()).File);
        Assert.Equal("The first", g.Model.Get(a)!.Name);
        Same(model, g.Model);
        // And undone, redone there: still in its place.
        g.Session.Undo();
        g.Session.Redo();
        Same(model, g.Model);
    }

    /// <summary>A new project's own entities (a storey renamed) come back in their places too: its journal starts from the model, read back entities first.</summary>
    [Fact]
    public void A_new_projects_storey_changed_comes_back_in_its_place()
    {
        var model = Crashed(f =>
        {
            f.Session.New();
            var storey = Spatial.Storeys(f.Model).First();
            f.Run("element.rename", new JsonObject { ["id"] = storey.Id, ["name"] = "Basement" });
            f.Wall(0, 0, 5, 0);
            return f.Model;
        });

        var g = new Fixture();
        using var next = new Recovery(_dir, g.Session);
        next.Restore(next.List().OrderByDescending(w => w.Edits).First().File);
        Same(model, g.Model);
    }

    /// <summary>
    /// What a failed recovery puts back keeps its places: an element deleted before it and brought back by undo after it stands where it
    /// stood (audit 28.12.2026, after E1).
    /// </summary>
    [Fact]
    public void A_recovery_that_fails_leaves_undo_putting_things_back_in_their_places()
    {
        var ifc = Path.Combine(_dir, "cubes.ifc");
        File.WriteAllText(ifc, SharedBodyTests.Cubes(2));
        var f0 = new Fixture();
        using (var r0 = new Recovery(_dir, f0.Session))
            new EngineDispatcher(f0.Session, PackageFiles.Create(), r0).Handle(new JsonObject { ["id"] = 1, ["method"] = "project.importIfc", ["params"] = new JsonObject { ["path"] = ifc } }.ToJsonString());
        File.WriteAllText(ifc, SharedBodyTests.Cubes(4));

        var g = new Fixture();
        using var next = new Recovery(_dir, g.Session);
        var stale = Assert.Single(next.List());
        var a = g.Wall(0, 0, 5, 0);
        g.Wall(0, 3, 5, 3);
        g.Wall(0, 6, 5, 6);
        var before = g.Model.Entities.Select(e => e.Id).ToList();
        var relations = g.Model.Relations.Select(r => r.Id).ToList();
        g.Run("element.delete", new JsonObject { ["ids"] = new JsonArray(a) });

        Assert.Throws<CommandException>(() => next.Restore(stale.File));

        g.Session.Undo();
        Assert.Equal(before, g.Model.Entities.Select(e => e.Id));
        Assert.Equal(relations, g.Model.Relations.Select(r => r.Id));
    }
}
