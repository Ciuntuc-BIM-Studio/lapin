using System.Text.Json.Nodes;
using Lapin.Architecture;
using Lapin.Host;
using Lapin.Model;
using Lapin.Platform;
using Lapin.Protocol;

namespace Lapin.Engine.Tests;

/// <summary>
/// Links held apart (docs/plan-federation-chunks.md, S2; decisions 4376, 4379, 4380): a linked Lapin project read once into a
/// read-only model of its own beside the project, never in its entities or undo; held once per content however many links place
/// it; drawn in the project's plans and 3D placed; read again, converted to native and named by (linkId, GlobalId) as an imported one.
/// </summary>
public class LinkedModelTests
{
    /// <summary>A small project on disk: two joined walls with a door, a floor (as <see cref="HotLinkTests"/>'s).</summary>
    static (string Path, byte[] Bytes, Fixture Source) Source(double length = 4)
    {
        var f = new Fixture(new ArchitectureModule());
        var a = f.Wall(0, 0, length, 0);
        f.Wall(length, 0, length, 3);
        f.Run("architecture.addDoor", new JsonObject { ["wallId"] = a, ["along"] = 2 });
        f.Run("architecture.addSlab", new JsonObject { ["storeyId"] = f.Storey, ["points"] = new JsonArray(new JsonArray(0, 0), new JsonArray(length, 0), new JsonArray(length, 3), new JsonArray(0, 3)) });
        var path = Path.Combine(Path.GetTempPath(), $"linked-{Guid.NewGuid():N}.lapin");
        PackageFiles.Save(f.Session, path);
        return (path, File.ReadAllBytes(path), f);
    }

    static JsonObject Link(Fixture host, byte[] bytes, string? path, double x = 0, double y = 0, double rotation = 0, string? existing = null) =>
        HotLinks.LinkSeparate(host.Session, bytes, "module.lapin", path, new HotLinks.Placing(x, y, rotation), out _, existing);

    static Entity LinkOf(Fixture host, JsonObject r) => host.Model.Get((string)r["linkId"]!)!;

    [Fact]
    public void A_link_held_apart_adds_only_the_link_and_one_undo_step()
    {
        var (path, bytes, _) = Source();
        var host = new Fixture(new ArchitectureModule());
        var entities = host.Model.Entities.Count();
        var relations = host.Model.Relations.Count();
        var steps = host.Session.Memory().UndoSteps;
        var r = Link(host, bytes, path, 10, 5);
        Assert.Equal(entities + 1, host.Model.Entities.Count());
        Assert.Equal(relations, host.Model.Relations.Count());
        Assert.Equal(steps + 1, host.Session.Memory().UndoSteps);
        Assert.Empty(host.Model.OfClass(IfcClass.Wall));
        var link = LinkOf(host, r);
        Assert.True(LinkedModels.IsSeparate(link));
        Assert.Equal(HotLinks.Kind, link.Str("kind"));
        Assert.True((int)r["elements"]! >= 4);
        // Manage → Links counts the source's elements.
        Assert.Equal((int)r["elements"]!, (int)Links.ToJson(host.Model, link)["elements"]!);
        // Undone, the link goes; nothing else was there to go.
        host.Session.Undo();
        Assert.Equal(entities, host.Model.Entities.Count());
        File.Delete(path);
    }

    [Fact]
    public void The_same_file_linked_many_times_is_held_once()
    {
        var (path, bytes, _) = Source();
        var host = new Fixture(new ArchitectureModule());
        var a = Link(host, bytes, path, 0, 0);
        var b = Link(host, bytes, path, 20, 0, 90);
        for (var i = 0; i < 8; i++) Link(host, bytes, path, 40 + i * 10, 0);
        var hash = (string)a["hash"]!;
        Assert.Equal(hash, (string)b["hash"]!);
        Assert.Single(LinkedModels.Held, s => s.Hash == hash);
        var row = LinkedModels.Report(host.Model).OfType<JsonObject>().Single(o => (string)o["hash"]! == hash);
        Assert.Equal(10, row["links"]!.AsArray().Count);
        // A second source is a second copy, and only that.
        var (path2, bytes2, _) = Source(6);
        var c = Link(host, bytes2, path2, 0, 50);
        Assert.NotEqual(hash, (string)c["hash"]!);
        var mine = LinkedModels.Held.Where(s => s.Hash == hash || s.Hash == (string)c["hash"]!).ToList();
        Assert.Equal(2, mine.Count);
        Assert.All(mine, s => Assert.True(s.Bytes > 0));
        File.Delete(path); File.Delete(path2);
    }

    [Fact]
    public void Manage_links_lists_the_models_held_apart_with_the_links_to_them()
    {
        // link.models, the Links dialog's Held apart table: one row per source held, its file, the links placing it, its elements and storeys.
        var (path, bytes, _) = Source();
        var host = new Fixture(new ArchitectureModule());
        var a = Link(host, bytes, path, 0, 0);
        var b = Link(host, bytes, path, 30, 0);
        var hash = (string)a["hash"]!;
        var rows = host.Session.Query("link.models", new JsonObject())!.AsArray().OfType<JsonObject>().ToList();
        var row = rows.Single(o => (string)o["hash"]! == hash);
        Assert.Equal(new[] { LinkOf(host, a).Id, LinkOf(host, b).Id }.Order(StringComparer.Ordinal), row["links"]!.AsArray().Select(x => (string)x!).Order(StringComparer.Ordinal));
        Assert.Equal((int)a["elements"]!, (int)row["elements"]!);
        Assert.True((int)row["storeys"]! >= 1);
        Assert.True(double.Parse(row["bytes"]!.ToJsonString(), System.Globalization.CultureInfo.InvariantCulture) > 0);
        Assert.EndsWith(".lapin", (string)row["file"]!, StringComparison.OrdinalIgnoreCase);
        // Unlinked one, the other still names the source; the link of another project never shows here.
        host.Run("link.unlink", new JsonObject { ["id"] = LinkOf(host, b).Id });
        row = host.Session.Query("link.models", new JsonObject())!.AsArray().OfType<JsonObject>().Single(o => (string)o["hash"]! == hash);
        Assert.Equal([LinkOf(host, a).Id], row["links"]!.AsArray().Select(x => (string)x!).ToArray());
        var other = new Fixture(new ArchitectureModule());
        Assert.All(other.Session.Query("link.models", new JsonObject())!.AsArray().OfType<JsonObject>(), o => Assert.Empty(o["links"]!.AsArray()));
        File.Delete(path);
    }

    [Fact]
    public void Its_elements_are_named_by_the_ids_an_import_gives_them()
    {
        var (path, bytes, source) = Source();
        var host = new Fixture(new ArchitectureModule());
        var imported = HotLinks.Link(host.Session, bytes, "module.lapin", path, new HotLinks.Placing(10, 0, 0), out _);
        var seed = LinkedModels.SeedOf(host.Model.Get(imported.LinkId!)!)!;
        var ids = host.Model.OfClass(IfcClass.Wall).Select(w => w.Id).ToHashSet();
        var expected = source.Model.OfClass(IfcClass.Wall).Select(w => LinkedModels.IdOf(seed, w.Id)).ToHashSet();
        Assert.Equal(ids, expected);
        File.Delete(path);
    }

    [Fact]
    public void Read_again_it_takes_the_source_as_it_is_now_under_the_same_seed()
    {
        var (path, bytes, source) = Source();
        var host = new Fixture(new ArchitectureModule());
        var r = Link(host, bytes, path, 10, 0);
        var link = LinkOf(host, r);
        var seed = LinkedModels.SeedOf(link);
        var before = (string)r["hash"]!;
        source.Wall(0, 0, 0, 3);
        PackageFiles.Save(source.Session, path);
        var again = Link(host, File.ReadAllBytes(path), path, 10, 0, existing: link.Id);
        var after = host.Model.Get(link.Id)!;
        Assert.Equal(seed, LinkedModels.SeedOf(after));
        Assert.NotEqual(before, LinkedModels.HashOfLink(after));
        Assert.Equal((int)r["elements"]! + 1, (int)again["elements"]!);
        // The source read before is let go: no link names it.
        Assert.DoesNotContain(LinkedModels.Held, s => s.Hash == before);
        Assert.Empty(host.Model.OfClass(IfcClass.Wall));
        File.Delete(path);
    }

    [Fact]
    public void Converted_to_native_it_comes_in_under_its_ids_in_one_step()
    {
        var (path, bytes, source) = Source();
        var host = new Fixture(new ArchitectureModule());
        var r = Link(host, bytes, path, 10, 5);
        var link = LinkOf(host, r);
        var seed = LinkedModels.SeedOf(link)!;
        var steps = host.Session.Memory().UndoSteps;
        var d = new EngineDispatcher(host.Session, PackageFiles.Create());
        var (reply, _) = d.Handle(new JsonObject { ["id"] = 1, ["method"] = "doc.execute", ["params"] = new JsonObject { ["command"] = "link.convert", ["args"] = new JsonObject { ["id"] = link.Id } } }.ToJsonString());
        var o = (JsonObject)JsonNode.Parse(BinaryFrame.HeaderText(reply))!;
        Assert.Null(o["error"]);
        Assert.Null(host.Model.Get(link.Id));
        var walls = host.Model.OfClass(IfcClass.Wall).ToList();
        Assert.Equal(2, walls.Count);
        Assert.All(walls, w => Assert.Null(w.Str(Links.Key)));
        Assert.Equal(source.Model.OfClass(IfcClass.Wall).Select(w => LinkedModels.IdOf(seed, w.Id)).ToHashSet(), walls.Select(w => w.Id).ToHashSet());
        Assert.Contains(walls, w => Math.Abs((Json.Number(w.Attrs["start"]![0]) ?? 0) - 10) < 1e-6 && Math.Abs((Json.Number(w.Attrs["start"]![1]) ?? 0) - 5) < 1e-6);
        Assert.Equal(steps + 1, host.Session.Memory().UndoSteps);
        // Undone: the link is back, held apart, and nothing of it in the model.
        host.Session.Undo();
        Assert.NotNull(host.Model.Get(link.Id));
        Assert.Empty(host.Model.OfClass(IfcClass.Wall));
        File.Delete(path);
    }

    [Fact]
    public void Unlinked_its_source_is_let_go()
    {
        var (path, bytes, _) = Source();
        var host = new Fixture(new ArchitectureModule());
        var r = Link(host, bytes, path);
        var hash = (string)r["hash"]!;
        host.Run("link.unlink", new JsonObject { ["id"] = (string)r["linkId"]! });
        Assert.DoesNotContain(LinkedModels.Held, s => s.Hash == hash);
        // Undone, the link is back and finds its source again (its file).
        host.Session.Undo();
        Assert.NotNull(LinkedModels.Of(host.Model.Get((string)r["linkId"]!)!));
        File.Delete(path);
    }

    /// <summary>The links' drawings in the plan of the level (their elements' pick marks, owned by their keys, left out).</summary>
    static IEnumerable<ViewMark> LinkMarks(Fixture host) => AllLinkMarks(host).Where(m => m.Owner == null);

    static IEnumerable<ViewMark> AllLinkMarks(Fixture host) =>
        new LinkedModels.PlanMarks().Marks(new ViewContext(host.Model, Views.Find(host.Model, "plan:" + host.Storey)!, "plan", default!, 100, null!, null!) { Query = host.Session.Reader });

    [Fact]
    public void A_plan_of_the_project_shows_the_source_plan_placed()
    {
        var (path, bytes, _) = Source();
        var host = new Fixture(new ArchitectureModule());
        var r = Link(host, bytes, path, 10, 5);
        var marks = LinkMarks(host).ToList();
        var mk = Assert.Single(marks);
        Assert.NotEmpty(mk.Lines);
        // The walls from (0,0) to (4,3) moved by (10, 5): every line within that box, grown by the walls' thickness.
        Assert.All(mk.Lines, l => Assert.InRange(l.A.X, 9, 15.5));
        Assert.All(mk.Lines, l => Assert.InRange(l.A.Y, 4, 9));
        // Halftone draws grey; hidden, nothing.
        host.Run("link.update", new JsonObject { ["id"] = (string)r["linkId"]!, ["halftone"] = true });
        var grey = Halftones.ColorOf(host.Model);
        Assert.All(LinkMarks(host).Single().Lines, l => Assert.Equal(grey, l.Color));
        host.Run("link.update", new JsonObject { ["id"] = (string)r["linkId"]!, ["visible"] = false });
        Assert.Empty(LinkMarks(host));
        File.Delete(path);
    }

    [Fact]
    public void Its_3d_is_the_source_merged_by_colour_under_the_link_matrix()
    {
        var (path, bytes, _) = Source();
        var host = new Fixture(new ArchitectureModule());
        var r = Link(host, bytes, path, 10, 5, 90);
        var o = (JsonObject)host.Session.Query("link.meshes", new JsonObject { ["id"] = (string)r["linkId"]! })!;
        var m = o["matrix"]!.AsArray().Select(v => (double)v!).ToArray();
        Assert.Equal([0, 1, 0, -1, 0, 0, 0, 0, 1, 10, 5, 0], m.Select(v => Math.Round(v, 9)).ToArray());
        var batches = o["batches"]!.AsArray().OfType<JsonObject>().ToList();
        Assert.NotEmpty(batches);
        Assert.True(batches.Sum(b => (int)b["triangles"]!) > 12);
        // Each batch names its elements by their source ids, ranges of its indices.
        var ranges = batches.SelectMany(b => b["elements"]!.AsArray()).ToList();
        Assert.True(ranges.Select(x => (string)x![0]!).Distinct().Count() >= 4);
        File.Delete(path);
    }

    /// <summary>
    /// A project opened in a new process reads its link's source from its file through the process's one reader of sources
    /// (<see cref="LinkedModels.Loader"/>: the first engine's, in that engine's catalogue and product). Run apart from the parallel
    /// tests, which make engines of every catalogue, and with a reader of its own: the reader was whichever test's engine came
    /// first, and one without the architecture module read the source with no walls, so the plan showed nothing.
    /// </summary>
    [Collection(Scaling.Serial)]
    public sealed class Reopened : IDisposable
    {
        readonly Func<byte[], Session>? _loader = LinkedModels.Loader;

        public void Dispose() => LinkedModels.Loader = _loader;

        [Fact]
        public void A_saved_project_finds_its_link_again_by_its_file()
        {
            var (path, bytes, _) = Source();
            var host = new Fixture(new ArchitectureModule());
            var r = Link(host, bytes, path, 10, 5);
            var saved = Path.Combine(Path.GetTempPath(), $"linked-host-{Guid.NewGuid():N}.lapin");
            PackageFiles.Save(host.Session, saved);
            // A new process: nothing held, and its engine installs the reader.
            LinkedModels.Release(new Fixture().Model, (string)r["hash"]!);
            LinkedModels.Loader = null;
            var again = new Fixture(new ArchitectureModule());
            HotLinks.Install(again.Session);
            PackageFiles.Open(again.Session, saved);
            Assert.Empty(again.Model.OfClass(IfcClass.Wall));
            Assert.Single(LinkMarks(again));
            File.Delete(path); File.Delete(saved);
        }
    }

    [Fact]
    public void A_source_saved_again_is_read_once_not_at_every_redraw()
    {
        // Audit E3: the link names the hash it was read under; the file on disk now gives another.
        var (path, bytes, source) = Source();
        var host = new Fixture(new ArchitectureModule());
        var r = Link(host, bytes, path);
        var link = LinkOf(host, r);
        var first = (string)r["hash"]!;
        source.Wall(0, 0, 0, 3);
        PackageFiles.Save(source.Session, path);
        // Its source let go (an undone reload, a new process): it is found by its file.
        LinkedModels.Release(new Fixture().Model, first);
        var reads = LinkedModels.ReadsOf(path);
        var seen = LinkedModels.Of(link)!;
        for (var i = 0; i < 5; i++) Assert.Same(seen, LinkedModels.Of(link));
        _ = LinkMarks(host).ToList();
        _ = Links.ToJson(host.Model, link);
        Assert.Equal(reads + 1, LinkedModels.ReadsOf(path));
        // Saved once more: read once more, and the version read before, which no link names, let go.
        source.Wall(0, 3, 4, 3);
        PackageFiles.Save(source.Session, path);
        var now = LinkedModels.Of(link)!;
        Assert.NotEqual(seen.Hash, now.Hash);
        Assert.Equal(reads + 2, LinkedModels.ReadsOf(path));
        Assert.DoesNotContain(LinkedModels.Held, s => s.Hash == seen.Hash);
        File.Delete(path);
    }

    [Fact]
    public void A_source_keeps_only_its_last_drawings()
    {
        // Audit E10: each cut height (as each step of a dragged section line) is a drawing of its own; only the last ones stay.
        var (path, bytes, source) = Source();
        var host = new Fixture(new ArchitectureModule());
        var s = LinkedModels.Of(LinkOf(host, Link(host, bytes, path)))!;
        for (var i = 0; i < LinkedModels.DrawingsKept + 10; i++) LinkedModels.PlanOf(s, source.Storey, 0.5 + i * 0.05, 100);
        Assert.Equal(LinkedModels.DrawingsKept, s.DrawingsHeld);
        // The last asked for is the one kept: asked again, the same drawing.
        var last = LinkedModels.PlanOf(s, source.Storey, 0.5 + (LinkedModels.DrawingsKept + 9) * 0.05, 100);
        Assert.Same(last, LinkedModels.PlanOf(s, source.Storey, 0.5 + (LinkedModels.DrawingsKept + 9) * 0.05, 100));
        File.Delete(path);
    }

    [Fact]
    public void Manage_links_counts_a_source_found_beside_the_moved_project()
    {
        // Audit E22: the folder holding both files moved; the link's own path is gone, its file lies beside the project.
        var (path, bytes, _) = Source();
        var host = new Fixture(new ArchitectureModule());
        var r = Link(host, bytes, path);
        var link = LinkOf(host, r);
        var dir = Directory.CreateDirectory(Path.Combine(Path.GetTempPath(), $"linked-moved-{Guid.NewGuid():N}")).FullName;
        File.Move(path, Path.Combine(dir, "module.lapin"));
        LinkedModels.Release(new Fixture().Model, (string)r["hash"]!);
        var row = Links.ToJson(host.Model, link, Path.Combine(dir, "host.lapin"));
        Assert.Equal((int)r["elements"]!, (int)row["elements"]!);
        Assert.True((int)row["storeys"]! >= 1);
        Directory.Delete(dir, true);
    }
}
