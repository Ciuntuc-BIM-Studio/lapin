using System.Text.Json.Nodes;
using Lapin.Architecture;
using Lapin.Architecture.Schedules;
using Lapin.Drafting;
using Lapin.Geometry;
using Lapin.Host;
using Lapin.Model;
using Lapin.Platform;
using Lapin.Protocol;

namespace Lapin.Engine.Tests;

/// <summary>
/// The elements of a link held apart (docs/plan-federation-chunks.md, S2b): named by (linkId, GlobalId) as <c>linkId#GlobalId</c>,
/// read from the source (read-only properties), picked and snapped to in plans, drawn in sections and elevations by the source
/// with the project's cut, hidden or greyed by a view's row for the link (its categories when displayed custom), tagged by a tag
/// that survives a reload, and listed by a schedule that asks for linked elements.
/// </summary>
public class LinkedElementTests
{
    /// <summary>Two joined walls with a door and a floor, saved (as <see cref="LinkedModelTests"/>'s).</summary>
    static (string Path, byte[] Bytes, Fixture Source) Source()
    {
        var f = new Fixture(new ArchitectureModule());
        var a = f.Wall(0, 0, 4, 0);
        f.Wall(4, 0, 4, 3);
        f.Run("architecture.addDoor", new JsonObject { ["wallId"] = a, ["along"] = 2 });
        f.Run("architecture.addSlab", new JsonObject { ["storeyId"] = f.Storey, ["points"] = new JsonArray(new JsonArray(0, 0), new JsonArray(4, 0), new JsonArray(4, 3), new JsonArray(0, 3)) });
        var path = Path.Combine(Path.GetTempPath(), $"linked-el-{Guid.NewGuid():N}.lapin");
        PackageFiles.Save(f.Session, path);
        return (path, File.ReadAllBytes(path), f);
    }

    static Entity Separate(Fixture host, byte[] bytes, string path, HotLinks.Placing at) =>
        host.Model.Get((string)HotLinks.LinkSeparate(host.Session, bytes, "module.lapin", path, at, out _)["linkId"]!)!;

    static Entity Imported(Fixture host, byte[] bytes, string path, HotLinks.Placing at) =>
        host.Model.Get(HotLinks.Link(host.Session, bytes, "module.lapin", path, at, out _).LinkId!)!;

    /// <summary>The keys a link gives the source's walls: linkId#GlobalId.</summary>
    static HashSet<string> WallKeys(Entity link, Fixture source) =>
        source.Model.OfClass(IfcClass.Wall).Select(w => LinkedModels.KeyOf(link.Id, LinkedModels.IdOf(LinkedModels.SeedOf(link)!, w.Id))).ToHashSet();

    static Views.Rendered Render(Fixture host, string viewId) => Views.Render(host.Session.Reader, Views.Find(host.Model, viewId)!);

    static (Vec2 Min, Vec2 Max) BoundsOf(IEnumerable<ViewMark> marks)
    {
        var pts = marks.SelectMany(m => m.Lines.SelectMany(l => new[] { l.A, l.B })).ToList();
        Assert.NotEmpty(pts);
        return (new Vec2(pts.Min(p => p.X), pts.Min(p => p.Y)), new Vec2(pts.Max(p => p.X), pts.Max(p => p.Y)));
    }

    static void Near((Vec2 Min, Vec2 Max) a, (Vec2 Min, Vec2 Max) b, double tol = 0.02)
    {
        Assert.InRange(a.Min.X, b.Min.X - tol, b.Min.X + tol);
        Assert.InRange(a.Min.Y, b.Min.Y - tol, b.Min.Y + tol);
        Assert.InRange(a.Max.X, b.Max.X - tol, b.Max.X + tol);
        Assert.InRange(a.Max.Y, b.Max.Y - tol, b.Max.Y + tol);
    }

    [Fact]
    public void A_linked_element_is_named_by_its_link_and_GlobalId_and_read_from_the_source()
    {
        var (path, bytes, source) = Source();
        var host = new Fixture(new ArchitectureModule());
        var link = Separate(host, bytes, path, new HotLinks.Placing(10, 5, 0));
        var wall = source.Model.OfClass(IfcClass.Wall).First();
        var key = LinkedModels.KeyOf(link.Id, LinkedModels.IdOf(LinkedModels.SeedOf(link)!, wall.Id));
        var o = (JsonObject)host.Session.Query("link.element", new JsonObject { ["id"] = key })!;
        Assert.Equal(key, (string)o["id"]!);
        Assert.Equal(link.Id, (string)o["linkId"]!);
        Assert.Equal(wall.Id, (string)o["sourceId"]!);
        Assert.Equal(IfcClass.Wall, (string)o["type"]!);
        Assert.Equal(wall.Name, (string)o["name"]!);
        Assert.True((bool)o["readOnly"]!);
        Assert.NotNull(o["props"]);
        Assert.Equal(source.Model.Get(source.Storey)!.Name, (string)o["storey"]!);
        // An element the link does not have, or a link that is none, is said so.
        Assert.Throws<CommandException>(() => host.Session.Query("link.element", new JsonObject { ["id"] = link.Id + "#0000000000000000000000" }));
        Assert.Null(LinkedModels.ElementOf(host.Model, "nolink#" + LinkedModels.IdOf("x", wall.Id)));
        // The interface works the ids out the same way (ui/src/viewport/linkedIds.test.ts holds the same values).
        Assert.Equal("18IwNQ0EVmiM8FVDdHfiN4", LinkedModels.IdOf("s2b-seed", "abc"));
        Assert.Equal("0idgGvgk1fc_3BSa8NxSaE", LinkedModels.IdOf("0f3c9a", "2XyZ$_wall"));
        File.Delete(path);
    }

    /// <summary>The linked elements' pick marks a view gives near a point, in a box or by their keys (link.pickNear).</summary>
    static List<ViewMark> Picks(Fixture host, string viewId, LinkedModels.PickAsk ask) =>
        LinkedModels.PicksIn(host.Session.Reader, Views.Find(host.Model, viewId)!, ask);

    /// <summary>Every linked element's pick mark in a view: a box over everything.</summary>
    static List<ViewMark> AllPicks(Fixture host, string viewId) =>
        Picks(host, viewId, new LinkedModels.PickAsk(Box: (new Vec2(-1e6, -1e6), new Vec2(1e6, 1e6))));

    [Fact]
    public void A_plan_sends_no_pick_marks_for_a_link_and_gives_them_near_the_cursor()
    {
        var (path, bytes, source) = Source();
        var host = new Fixture(new ArchitectureModule());
        var link = Separate(host, bytes, path, new HotLinks.Placing(10, 5, 0));
        var plan = "plan:" + host.Storey;
        var r = Render(host, plan);
        // The drawing holds no mark of a linked element (decision 4490): the message does not grow with the link.
        Assert.DoesNotContain(r.Marks, m => m.Owner?.StartsWith(link.Id + "#", StringComparison.Ordinal) == true);
        var drawing = Views.DrawingOf(host.Session.Reader, Views.Find(host.Model, plan)!, r);
        Assert.DoesNotContain(drawing["marks"]!.AsArray(), m => ((string?)m!["id"])?.StartsWith(link.Id + "#", StringComparison.Ordinal) == true);
        // Where the link lies, for the interface's framing: its box, placed.
        var box = drawing["links"]!.AsArray().OfType<JsonObject>().Single(l => (string)l["id"]! == link.Id)["box"]!.AsArray().Select(v => (double)v!).ToArray();
        Assert.InRange(box[0], 9.5, 10.1);
        Assert.InRange(box[1], 4.5, 5.1);
        Assert.InRange(box[2], 13.9, 14.5);
        Assert.InRange(box[3], 7.9, 8.5);
        // Its lines are drawn on the snapped layers all the same: the object snaps take them from the pens.
        Assert.Contains(r.Pens.Where(p => p.Layer == "CUT").SelectMany(p => p.Segments), s => s.A.X is > 9.5 and < 14.5 && s.A.Y is > 4.5 and < 8.5);
        // Near the first wall (0,0)–(4,0) placed at (10,5)–(14,5): its key, placed, with what it is.
        var near = Picks(host, plan, new LinkedModels.PickAsk(At: new Vec2(12, 5), Radius: 0.3));
        Assert.NotEmpty(near);
        Assert.All(near, m => Assert.True(m.Pick));
        Assert.Contains(near, m => WallKeys(link, source).Contains(m.Owner!));
        foreach (var mk in near.Where(m => WallKeys(link, source).Contains(m.Owner!)))
        {
            Assert.NotEmpty(mk.Lines);
            Assert.All(mk.Lines, l => Assert.InRange(l.A.X, 9.5, 14.5));
            Assert.Equal(IfcClass.Wall, (string?)mk.Data?["linked"]?["type"]);
            Assert.Equal(link.Id, (string?)mk.Data?["linked"]?["link"]);
        }
        // Only what is near: the second wall (4,0)–(4,3), at x = 14, is not within 0.3 m of (12, 5) but is of (14, 6.5).
        var second = WallKeys(link, source).Single(k => Picks(host, plan, new LinkedModels.PickAsk(At: new Vec2(14, 6.5), Radius: 0.3)).Any(m => m.Owner == k));
        Assert.DoesNotContain(near, m => m.Owner == second);
        // Nothing far from the link.
        Assert.Empty(Picks(host, plan, new LinkedModels.PickAsk(At: new Vec2(100, 100), Radius: 1)));
        // A box over the link takes every wall; by their keys, just those (the selection's, the tags' targets).
        Assert.Subset(Picks(host, plan, new LinkedModels.PickAsk(Box: (new Vec2(9, 4), new Vec2(15, 9)))).Select(m => m.Owner!).ToHashSet(), WallKeys(link, source));
        var byKey = Picks(host, plan, new LinkedModels.PickAsk(Ids: [second, "nolink#x", link.Id + "#0000000000000000000000"]));
        Assert.Equal([second], byKey.Select(m => m.Owner!).Distinct());
        // The query the interface asks: the same marks as the drawing's were, as JSON.
        var o = (JsonObject)host.Session.Query("link.pickNear", new JsonObject { ["view"] = plan, ["at"] = new JsonArray(12, 5), ["radius"] = 0.3 })!;
        var json = o["marks"]!.AsArray().OfType<JsonObject>().ToList();
        Assert.Equal(near.Select(m => m.Owner!).Order(), json.Select(m => (string)m["id"]!).Order());
        Assert.All(json, m => { Assert.True((bool)m["pick"]!); Assert.True(m["segments"]!.AsArray().Count >= 4); Assert.NotNull(m["data"]?["linked"]); });
        Assert.Throws<CommandException>(() => host.Session.Query("link.pickNear", new JsonObject { ["view"] = "no-such-view", ["at"] = new JsonArray(0, 0) }));
        File.Delete(path);
    }

    [Fact]
    public void A_source_view_is_indexed_once_for_every_ask()
    {
        var (path, bytes, _) = Source();
        var host = new Fixture(new ArchitectureModule());
        var link = Separate(host, bytes, path, new HotLinks.Placing(10, 5, 0));
        var s = LinkedModels.Of(link)!;
        var drawn = LinkedModels.PlanOf(s, s.Storeys[0].Id, Views.DefaultCut, 100);
        var index = drawn.Index;
        Assert.Same(index, LinkedModels.PlanOf(s, s.Storeys[0].Id, Views.DefaultCut, 100).Index);
        // Asked near many points: the same index, and each ask looks at the cells round the point, not at every element.
        for (var i = 0; i < 50; i++) Picks(host, "plan:" + host.Storey, new LinkedModels.PickAsk(At: new Vec2(10 + i * 0.1, 5), Radius: 0.2));
        Assert.Same(index, LinkedModels.PlanOf(s, s.Storeys[0].Id, Views.DefaultCut, 100).Index);
        Assert.True(index.Count > 0);
        Assert.True(index.Near(new Vec2(-50, -50), new Vec2(-49, -49)).Count == 0);
        File.Delete(path);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void A_section_through_a_link_draws_what_an_imported_copy_draws(bool mirrored)
    {
        var (path, bytes, source) = Source();
        var at = new HotLinks.Placing(10, 5, 30, mirrored);
        var imported = new Fixture(new ArchitectureModule());
        Imported(imported, bytes, path, at);
        var apart = new Fixture(new ArchitectureModule());
        var link = Separate(apart, bytes, path, at);
        JsonObject Section() => new() { ["kind"] = "section", ["start"] = new JsonArray(0, 2), ["end"] = new JsonArray(20, 12), ["scale"] = 50 };
        var a = Render(imported, (string)imported.Run("view.create", Section())!["id"]!);
        var sectionB = (string)apart.Run("view.create", Section())!["id"]!;
        var b = Render(apart, sectionB);
        var own = imported.Model.OfClass(IfcClass.Wall).Select(w => w.Id).ToHashSet();
        var mine = a.Marks.Where(m => m.Pick && own.Contains(m.Owner ?? "")).ToList();
        var theirs = AllPicks(apart, sectionB).Where(m => WallKeys(link, source).Contains(m.Owner ?? "")).ToList();
        Assert.DoesNotContain(b.Marks, m => m.Owner?.StartsWith(link.Id + "#", StringComparison.Ordinal) == true);
        Assert.NotEmpty(mine);
        Assert.Equal(mine.Count, theirs.Count);
        Near(BoundsOf(theirs), BoundsOf(mine));
        // Drawn, not only picked: the link's lines go into the drawing's pens.
        Assert.Contains(b.Marks, m => m.Owner == null && m.Lines.Count > 0);
        File.Delete(path);
    }

    [Fact]
    public void An_elevation_shows_the_link_as_an_imported_copy()
    {
        var (path, bytes, source) = Source();
        var at = new HotLinks.Placing(10, 5, 0);
        var imported = new Fixture(new ArchitectureModule());
        var apart = new Fixture(new ArchitectureModule());
        // Each project has a wall of its own, so its elevation has something to stand on.
        imported.Wall(-5, -5, -4, -5);
        apart.Wall(-5, -5, -4, -5);
        Imported(imported, bytes, path, at);
        var link = Separate(apart, bytes, path, at);
        JsonObject South() => new() { ["kind"] = "elevation", ["direction"] = "south" };
        var ia = imported.Run("view.create", South())!["id"]!.ToString();
        var ib = apart.Run("view.create", South())!["id"]!.ToString();
        var a = Render(imported, ia);
        var b = Render(apart, ib);
        var own = imported.Model.OfClass(IfcClass.Wall).Where(w => w.Str(Links.Key) != null).Select(w => w.Id).ToHashSet();
        var mine = a.Marks.Where(m => m.Pick && own.Contains(m.Owner ?? "")).ToList();
        var theirs = AllPicks(apart, ib).Where(m => WallKeys(link, source).Contains(m.Owner ?? "")).ToList();
        Assert.NotEmpty(theirs);
        // Compared along the model's own axes: the imported model is wider, so its elevation's origin is elsewhere.
        static (Vec2, Vec2) World((Vec2 Min, Vec2 Max) b, ViewFrame f) { var o = new Vec2(Vec3.Dot(f.Origin, f.Right), f.Origin.Z); return (b.Min + o, b.Max + o); }
        Near(World(BoundsOf(theirs), b.Frame!), World(BoundsOf(mine), a.Frame!));
        File.Delete(path);
    }

    [Fact]
    public void A_view_hides_or_greys_a_link_by_its_own_row()
    {
        var (path, bytes, source) = Source();
        var host = new Fixture(new ArchitectureModule());
        var link = Separate(host, bytes, path, new HotLinks.Placing(10, 5, 0));
        var plan = "plan:" + host.Storey;
        var view = (string)host.Run("view.create", new JsonObject { ["kind"] = "plan", ["storeyId"] = host.Storey })!["id"]!;
        List<ViewMark> Linked() => [.. Render(host, view).Marks.Where(m => m.Owner == null && m.Lines.Count > 0), .. AllPicks(host, view)];
        Assert.NotEmpty(Linked());
        // Halftone here: grey; the plan of the level, untouched by this view's row, keeps its colours.
        host.Run("view.graphics", new JsonObject { ["id"] = view, ["link"] = link.Id, ["value"] = new JsonObject { ["halftone"] = true } });
        var grey = Halftones.ColorOf(host.Model);
        Assert.All(Linked().Where(m => m.Owner == null).SelectMany(m => m.Lines), l => Assert.Equal(grey, l.Color));
        Assert.Contains(Render(host, plan).Marks.Where(m => m.Owner == null).SelectMany(m => m.Lines), l => l.Color != grey);
        // Displayed custom with its walls hidden: no wall picked, the door's and the floor's still there.
        host.Run("view.graphics", new JsonObject { ["id"] = view, ["link"] = link.Id, ["value"] = new JsonObject { ["display"] = "custom", ["halftone"] = false } });
        host.Run("view.graphics", new JsonObject { ["id"] = view, ["link"] = link.Id, ["category"] = "walls", ["value"] = new JsonObject { ["hidden"] = true } });
        var custom = Linked();
        Assert.DoesNotContain(custom, m => WallKeys(link, source).Contains(m.Owner ?? ""));
        Assert.Contains(custom, m => m.Owner?.StartsWith(link.Id + "#", StringComparison.Ordinal) == true);
        // Hidden here: nothing of it.
        host.Run("view.graphics", new JsonObject { ["id"] = view, ["link"] = link.Id, ["value"] = new JsonObject { ["hidden"] = true } });
        Assert.Empty(Linked());
        // Its classes for the dialog's own tab are the source's.
        var info = (JsonObject)host.Session.Query("view.visibility", new JsonObject { ["id"] = view })!;
        var row = info["links"]!.AsArray().OfType<JsonObject>().Single(l => (string)l["id"]! == link.Id);
        Assert.Contains(IfcClass.Wall, row["classes"]!.AsArray().Select(c => (string)c!));
        File.Delete(path);
    }

    [Fact]
    public void A_tag_names_a_linked_element_and_survives_a_reload()
    {
        var (path, bytes, source) = Source();
        var host = new Fixture(new ArchitectureModule(), new DraftingModule());
        var link = Separate(host, bytes, path, new HotLinks.Placing(10, 5, 0));
        var wall = source.Model.OfClass(IfcClass.Wall).First();
        var key = LinkedModels.KeyOf(link.Id, LinkedModels.IdOf(LinkedModels.SeedOf(link)!, wall.Id));
        var plan = "plan:" + host.Storey;
        var tagId = (string)host.Run("drafting.addTag", new JsonObject { ["viewId"] = plan, ["element"] = key, ["field"] = "name", ["at"] = new JsonArray(12, 6), ["pick"] = new JsonArray(12, 5) })!["id"]!;
        Assert.Equal(key, host.Model.Get(tagId)!.Str("element"));
        string TagText() => string.Join(" ", Render(host, plan).Marks.Single(m => m.Owner == tagId).Texts.Select(t => t.Text.Text));
        Assert.Contains(wall.Name, TagText());
        Assert.NotEqual("#c0392b", Render(host, plan).Marks.Single(m => m.Owner == tagId).Texts.First().Color);
        // Read again (the same seed, so the same GlobalIds): the tag still names its wall.
        HotLinks.LinkSeparate(host.Session, File.ReadAllBytes(path), "module.lapin", path, new HotLinks.Placing(10, 5, 0), out _, link.Id);
        Assert.Contains(wall.Name, TagText());
        File.Delete(path);
    }

    [Fact]
    public void A_schedule_lists_linked_elements_when_it_asks_for_them()
    {
        var (path, bytes, source) = Source();
        var host = new Fixture(new ArchitectureModule());
        host.Wall(-5, -5, -1, -5);
        var link = Separate(host, bytes, path, new HotLinks.Placing(10, 5, 0));
        var second = Separate(host, bytes, path, new HotLinks.Placing(30, 5, 0));
        JsonObject Fields(bool links) => new()
        {
            ["filter"] = new JsonObject { ["classes"] = new JsonArray("IfcWall") },
            ["columns"] = new JsonArray(new JsonObject { ["field"] = "name" }, new JsonObject { ["field"] = "link" }),
            ["links"] = links,
            ["totals"] = false,
        };
        var id = (string)host.Run("architecture.createSchedule", new JsonObject { ["kind"] = "fields", ["name"] = "Walls", ["fields"] = Fields(false) })!["id"]!;
        ScheduleGrid Grid() => new FieldSchedule().Grid(host.Session.Reader, host.Model.Get(id)!);
        Assert.Single(Grid().Keys!, k => k != null);
        host.Run("architecture.updateSchedule", new JsonObject { ["id"] = id, ["fields"] = Fields(true) });
        var g = Grid();
        var keys = g.Keys!.OfType<string>().ToList();
        // The project's wall, and each link's two walls by their keys.
        Assert.Equal(5, keys.Count);
        Assert.Subset(keys.ToHashSet(), WallKeys(link, source));
        Assert.Subset(keys.ToHashSet(), WallKeys(second, source));
        // Their link named in a column of its own.
        var linkColumn = g.Columns.ToList().IndexOf("Link");
        Assert.True(linkColumn >= 0);
        Assert.Equal(4, g.Rows.Count(r => r[linkColumn] == link.Name));
        Assert.True((bool?)FieldScheduleOptions.Of(host.Model.Get(id)).ToJson()["links"] == true);
        File.Delete(path);
    }
}
