using System.Text.Json.Nodes;
using Lapin.Architecture;
using Lapin.Civil;
using Lapin.Drafting;
using Lapin.Geometry;
using Lapin.Model;
using Lapin.Package;
using Lapin.Platform;
using Lapin.Protocol;

namespace Lapin.Engine.Tests;

/// <summary>
/// An array stays linked to its rule and its path (a user's report, decision 1183): along every kind of path (a drafted line,
/// polyline, arc and spline, a wall's axis, a road, a feature line, a hardscape's perimeter, a kerb) the copies follow the path
/// edited, turned or moved, through undo and redo, a save and reopen; the path deleted, they stay where they were and the array
/// says it lost its path. Every kind of array (a row, between two points, a grid, round a centre, along points or an element)
/// moved, turned or mirrored whole keeps its arrangement (a count changed afterwards puts the copies in their places, not
/// scattered); moved with its path, it is not moved twice; copied whole (Copy, Copy to storeys) the copies are an array of their
/// own. An array of a component's instance makes instances, which change together.
/// </summary>
public class ArrayLinkTests
{
    static JsonArray Ids(params string[] ids) => new(ids.Select(x => (JsonNode)x).ToArray());
    static JsonArray P(double x, double y) => new(x, y);
    static JsonArray Pts(params double[][] p) => new(p.Select(x => (JsonNode)P(x[0], x[1])).ToArray());
    static Vec2 V(JsonNode? n) => Args.PointOf(n);
    static Vec2 Start(Fixture f, string id) => V(f.Model.Get(id)!.Attrs["start"]);
    static Vec2 End(Fixture f, string id) => V(f.Model.Get(id)!.Attrs["end"]);
    static Vec2 Mid(Fixture f, string id) => (Start(f, id) + End(f, id)) * 0.5;
    static Vec2 Dir(Fixture f, string id) => (End(f, id) - Start(f, id)).Normalized();
    static Vec2 Rot(Vec2 p, double a) => new(p.X * Math.Cos(a) - p.Y * Math.Sin(a), p.X * Math.Sin(a) + p.Y * Math.Cos(a));
    static void Near(Vec2 want, Vec2 got, double tol = 1e-5, string? what = null) => Assert.True((want - got).Length < tol, $"{what} want {want}, got {got}");

    static Fixture F() => new(new ArchitectureModule(), new DraftingModule(), new CivilModule());
    static string Plan(Fixture f) => (string)f.Run("view.create", new JsonObject { ["kind"] = "plan", ["storeyId"] = f.Storey })!["id"]!;
    static List<string> ItemIds(Fixture f, string arr) => Arrays.Items(f.Model.Get(arr)!).Select(i => i.Ids.SingleOrDefault() ?? "").ToList();

    /// <summary>
    /// The arrangement holds: each item stands where the rule puts it now (its pose the rule's, and the original's middle and
    /// direction as they were when the array was made carried there).
    /// </summary>
    static void Holds(Fixture f, string arr, Vec2 mid0, Vec2 dir0, double tol = 1e-5, bool mirrored = false)
    {
        var a = f.Model.Get(arr)!;
        var rule = Arrays.Rule.Of(f.Model, f.Session.Catalog, a.CloneAttrs());
        var poses = rule.Poses(f.Model, out _);
        var items = Arrays.Items(a);
        Assert.Equal(poses.Count, items.Count);
        for (var i = 0; i < items.Count; i++)
        {
            if (items[i].Ids.Count == 0) continue;
            var id = items[i].Ids.Single();
            Assert.True(items[i].At.Same(poses[i]) || (new Vec2(items[i].At.X, items[i].At.Y) - new Vec2(poses[i].X, poses[i].Y)).Length < tol, $"item {i}: kept pose {items[i].At}, the rule's {poses[i]}");
            Near(poses[i].Apply(mid0), Mid(f, id), tol, $"item {i}'s middle:");
            Near(Rot(dir0, poses[i].Turn), Dir(f, id), tol, $"item {i}'s direction:");
        }
    }

    // ------------------------------------------------------------ every kind of path, edited, turned, undone, saved, deleted

    /// <summary>A path of the kind named, and how to edit it (a vertex moved, one added, a radius, a length, an alignment).</summary>
    static (string Path, Action Edit) MakePath(Fixture f, string kind)
    {
        string Draw(JsonObject shape) => (string)f.Run("drafting.draw", new JsonObject { ["viewId"] = Plan(f), ["shapes"] = new JsonArray(shape) })!["ids"]![0]!;
        void Redraw(string id, JsonObject shape) => f.Run("drafting.updateDraft", new JsonObject { ["id"] = id, ["shape"] = shape });
        switch (kind)
        {
            case "line":
            {
                var id = Draw(new JsonObject { ["type"] = "line", ["a"] = P(0, 0), ["b"] = P(20, 0) });
                return (id, () => Redraw(id, new JsonObject { ["type"] = "line", ["a"] = P(0, 0), ["b"] = P(24, 6) }));
            }
            case "polyline":
            {
                var id = Draw(new JsonObject { ["type"] = "polyline", ["pts"] = Pts([0, 0], [10, 0], [10, 10]) });
                return (id, () => Redraw(id, new JsonObject { ["type"] = "polyline", ["pts"] = Pts([0, 0], [10, 0], [16, 6], [12, 14]) }));
            }
            case "arc":
            {
                var id = Draw(new JsonObject { ["type"] = "arc", ["c"] = P(0, 10), ["r"] = 10, ["start"] = -Math.PI / 2, ["end"] = Math.PI / 2 });
                return (id, () => Redraw(id, new JsonObject { ["type"] = "arc", ["c"] = P(0, 12), ["r"] = 12, ["start"] = -Math.PI / 2, ["end"] = Math.PI / 2 }));
            }
            case "spline":
            {
                var id = Draw(new JsonObject { ["type"] = "spline", ["pts"] = Pts([0, 0], [5, 3], [10, 0], [15, -3], [20, 0]) });
                return (id, () => Redraw(id, new JsonObject { ["type"] = "spline", ["pts"] = Pts([0, 0], [5, 6], [10, 0], [15, -3], [22, 2]) }));
            }
            case "wall":
            {
                var id = f.Wall(0, 0, 20, 0);
                return (id, () => f.Run("architecture.updateWall", new JsonObject { ["id"] = id, ["x1"] = 0, ["y1"] = 0, ["x2"] = 26, ["y2"] = 4 }));
            }
            case "road":
            {
                var id = (string)f.Run("civil.addPath", new JsonObject { ["points"] = Pts([0, 0], [20, 0]), ["width"] = 2 })!["id"]!;
                return (id, () => f.Run("civil.updatePath", new JsonObject { ["id"] = id, ["points"] = Pts([0, 0], [14, 0], [24, 8]) }));
            }
            case "feature":
            {
                var ground = new JsonArray();
                for (var i = -10; i <= 40; i += 5) for (var j = -20; j <= 30; j += 5) ground.Add(new JsonArray(i, j, 0));
                var terrain = (string)f.Run("civil.addTerrain", new JsonObject { ["storeyId"] = f.Storey, ["points"] = ground, ["datum"] = 0, ["depth"] = 2 })!["id"]!;
                var id = (string)f.Run("civil.addFeatureLine", new JsonObject { ["terrainId"] = terrain, ["points"] = Pts([0, 0], [20, 0]) })!["id"]!;
                return (id, () => f.Run("civil.updateFeatureLine", new JsonObject { ["id"] = id, ["points"] = Pts([0, 0], [12, 2], [22, 0]) }));
            }
            case "hardscape":
            {
                var id = (string)f.Run("civil.addHardscape", new JsonObject { ["points"] = Pts([0, 0], [20, 0], [20, 8], [0, 8]) })!["id"]!;
                return (id, () => f.Run("civil.updateHardscape", new JsonObject { ["id"] = id, ["points"] = Pts([0, 0], [26, 0], [26, 10], [0, 10]) }));
            }
            case "kerb":
            {
                var id = (string)f.Run("civil.addKerb", new JsonObject { ["points"] = Pts([0, 0], [20, 0]) })!["id"]!;
                return (id, () => f.Run("civil.updateKerb", new JsonObject { ["id"] = id, ["points"] = Pts([0, 0], [10, 0], [20, 6]) }));
            }
        }
        throw new ArgumentException(kind);
    }

    [Theory]
    [InlineData("line")]
    [InlineData("polyline")]
    [InlineData("arc")]
    [InlineData("spline")]
    [InlineData("wall")]
    [InlineData("road")]
    [InlineData("feature")]
    [InlineData("hardscape")]
    [InlineData("kerb")]
    public void Along_every_kind_of_path_the_copies_follow_it_edited_turned_undone_saved_and_stay_when_it_goes(string kind)
    {
        var f = F();
        var (path, edit) = MakePath(f, kind);
        // The original: a metre of wall 3 m to the right of the path's start, across nothing.
        var src = f.Wall(-0.5, -3, 0.5, -3);
        var (mid0, dir0) = (Mid(f, src), Dir(f, src));
        var arr = (string)f.Run("element.array", new JsonObject { ["ids"] = Ids(src), ["kind"] = "path", ["along"] = path, ["count"] = 4, ["base"] = P(0, 0) })!["array"]!;
        var ids = ItemIds(f, arr);
        Holds(f, arr, mid0, dir0);
        var before = ids.Select(id => Mid(f, id)).ToList();

        // Edited: a vertex moved or added, a radius, a length, an alignment.
        edit();
        Assert.Equal(ids, ItemIds(f, arr));
        Holds(f, arr, mid0, dir0);
        var edited = ids.Select(id => Mid(f, id)).ToList();
        Assert.True(edited.Zip(before).Any(p => (p.First - p.Second).Length > 1e-3), "the copies did not move with the path");

        // Turned on its own, 30° about the origin: they go round with it.
        f.Run("element.transform", new JsonObject { ["ids"] = Ids(path), ["op"] = "rotate", ["center"] = P(0, 0), ["angle"] = 30 });
        Holds(f, arr, mid0, dir0);
        // Undone, redone, undone: each time where the path puts them.
        f.Session.Undo();
        Holds(f, arr, mid0, dir0);
        for (var i = 0; i < ids.Count; i++) Near(edited[i], Mid(f, ids[i]));
        f.Session.Redo();
        Holds(f, arr, mid0, dir0);
        f.Session.Undo();

        // Saved and opened again: still linked, an edit there moves them.
        var g = Reopen(f);
        Holds(g, arr, mid0, dir0);
        Assert.Equal(path, g.Model.Get(arr)!.Str("along"));
        g.Run("element.transform", new JsonObject { ["ids"] = Ids(path), ["op"] = "move", ["by"] = P(0, 2) });
        Holds(g, arr, mid0, dir0);
        for (var i = 0; i < ids.Count; i++) Near(edited[i] + new Vec2(0, 2), Mid(g, ids[i]), 1e-4);

        // The path deleted: the copies stay where they are, the array keeps its last line and says it lost its path.
        var here = ids.Select(id => Mid(g, id)).ToList();
        var name = g.Model.Get(path)!.Name;
        g.Run("element.delete", new JsonObject { ["ids"] = Ids(path) });
        var a = g.Model.Get(arr)!;
        Assert.Null(a.Str("along"));
        Assert.Equal(name, a.Str("pathLost"));
        Assert.True(a.Attrs["points"]!.AsArray().Count >= 2);
        for (var i = 0; i < ids.Count; i++) Near(here[i], Mid(g, ids[i]), 1e-4);
        g.Run("array.update", new JsonObject { ["id"] = arr, ["count"] = 5 });
        Assert.Equal(5, ItemIds(g, arr).Count);
        // Given a path again, it no longer says it lost one.
        var line = (string)g.Run("drafting.draw", new JsonObject { ["viewId"] = Plan(g), ["shapes"] = new JsonArray(new JsonObject { ["type"] = "line", ["a"] = P(0, 20), ["b"] = P(20, 20) }) })!["ids"]![0]!;
        g.Run("array.update", new JsonObject { ["id"] = arr, ["along"] = line });
        Assert.Null(g.Model.Get(arr)!.Str("pathLost"));
        Holds(g, arr, mid0, dir0);
    }

    static Fixture Reopen(Fixture f)
    {
        using var ms = new MemoryStream();
        ProjectPackage.Write(f.Session, ms);
        ms.Position = 0;
        var content = LapinPackage.Read(ms);
        var g = F();
        g.Session.Load(content.Entities, content.Relations, null, content.Classes);
        return g;
    }

    // ------------------------------------------------------------ the whole array moved, turned, mirrored

    /// <summary>An array of each kind of a metre of wall standing at (0.5, -3) across x.</summary>
    static (Fixture F, string Array, string? Path) Made(string kind)
    {
        var f = F();
        var src = f.Wall(0, -3, 1, -3);
        string? path = null;
        var a = new JsonObject { ["ids"] = Ids(src) };
        switch (kind)
        {
            case "row": a["count"] = 3; a["step"] = new JsonArray(3, 0, 0); break;
            case "between": a["count"] = 3; a["fit"] = new JsonArray(8, 2, 0); a["base"] = P(0.5, -3); break;
            case "grid": a["kind"] = "grid"; a["count"] = 3; a["step"] = new JsonArray(3, 0, 0); a["rows"] = 2; a["rowStep"] = new JsonArray(0, 4, 0); break;
            case "polar": a["kind"] = "polar"; a["count"] = 4; a["angle"] = 270; a["center"] = P(0, 0); break;
            case "points": a["kind"] = "path"; a["count"] = 4; a["points"] = Pts([0, 0], [10, 0], [10, 10]); a["base"] = P(0.5, 0); break;
            case "along":
                path = f.Wall(0, 0, 20, 0);
                a["kind"] = "path"; a["count"] = 4; a["along"] = path; a["base"] = P(0.5, 0);
                break;
            case "arc":
                path = (string)f.Run("drafting.draw", new JsonObject { ["viewId"] = Plan(f), ["shapes"] = new JsonArray(new JsonObject { ["type"] = "arc", ["c"] = P(0, 10), ["r"] = 10, ["start"] = -Math.PI / 2, ["end"] = Math.PI / 2 }) })!["ids"]![0]!;
                a["kind"] = "path"; a["count"] = 4; a["along"] = path; a["base"] = P(0.5, 0);
                break;
        }
        var arr = (string)f.Run("element.array", a)!["array"]!;
        return (f, arr, path);
    }

    static JsonArray All(Fixture f, string arr, string? path = null) =>
        new(ItemIds(f, arr).Where(x => x.Length > 0).Concat(path != null ? [path] : []).Select(x => (JsonNode)x).ToArray());

    public static IEnumerable<object[]> Kinds() =>
        from kind in new[] { "row", "between", "grid", "polar", "points", "along", "arc" }
        from op in new[] { "move", "rotate", "mirror" }
        select new object[] { kind, op };

    static JsonObject Op(string op, JsonArray ids) => op switch
    {
        "move" => new JsonObject { ["ids"] = ids, ["op"] = "move", ["by"] = P(5, 7) },
        "rotate" => new JsonObject { ["ids"] = ids, ["op"] = "rotate", ["center"] = P(2, 1), ["angle"] = 40 },
        _ => new JsonObject { ["ids"] = ids, ["op"] = "mirror", ["a"] = P(-2, -10), ["b"] = P(3, 10) },
    };

    /// <summary>The plan transformation of <see cref="Op"/>.</summary>
    static Func<Vec2, Vec2> Map(string op) => op switch
    {
        "move" => p => p + new Vec2(5, 7),
        "rotate" => p => Rot(p - new Vec2(2, 1), 40 * Math.PI / 180) + new Vec2(2, 1),
        _ => p =>
        {
            var (a, b) = (new Vec2(-2, -10), new Vec2(3, 10));
            var d = (b - a).Normalized();
            var q = a + d * Vec2.Dot(p - a, d);
            return q * 2 - p;
        },
    };

    [Theory]
    [MemberData(nameof(Kinds))]
    public void The_whole_array_moved_turned_or_mirrored_with_its_path_keeps_its_arrangement(string kind, string op)
    {
        var (f, arr, path) = Made(kind);
        var src = ItemIds(f, arr)[0];
        // Where the original stood when the array was made: the first item's pose taken off.
        var at0 = Arrays.Items(f.Model.Get(arr)!)[0].At;
        var (m0, d0) = (Rot(Mid(f, src) - new Vec2(at0.X, at0.Y), -at0.Turn), Rot(Dir(f, src), -at0.Turn));
        Holds(f, arr, m0, d0);
        var ids = ItemIds(f, arr);
        f.Run("element.transform", Op(op, All(f, arr, path)));
        var map = Map(op);
        var (m1, d1) = (map(m0), map(m0 + d0) - map(m0));
        Assert.Equal(ids, ItemIds(f, arr));
        Holds(f, arr, m1, d1);
        // A copy more, or one fewer: in their places, not scattered.
        var count = ItemIds(f, arr).Count;
        f.Run("array.update", new JsonObject { ["id"] = arr, ["count"] = kind == "grid" ? 4 : count + 1 });
        Holds(f, arr, m1, d1);
        if (kind != "grid") Assert.Equal(ids, ItemIds(f, arr).Take(ids.Count));
        f.Session.Undo();
        f.Session.Undo();
        Holds(f, arr, m0, d0);
    }

    [Fact]
    public void An_array_moved_away_from_the_path_it_follows_keeps_its_offset_from_it()
    {
        var (f, arr, path) = Made("along");
        var ids = ItemIds(f, arr);
        var before = ids.Select(id => Mid(f, id)).ToList();
        f.Run("element.transform", new JsonObject { ["ids"] = All(f, arr), ["op"] = "move", ["by"] = P(0, -2) });
        Assert.Equal(path, f.Model.Get(arr)!.Str("along"));
        // The path lengthened: each copy goes along it, 2 m off where the rule puts it, as one moved by hand does.
        f.Run("architecture.updateWall", new JsonObject { ["id"] = path, ["x1"] = 0, ["y1"] = 0, ["x2"] = 30, ["y2"] = 0 });
        for (var i = 0; i < ids.Count; i++) Near(new Vec2(10 * i, -5), Mid(f, ids[i]));
        Assert.True(before.Count == 4);
    }

    // ------------------------------------------------------------ copied whole

    [Theory]
    [InlineData("row")]
    [InlineData("polar")]
    [InlineData("points")]
    [InlineData("along")]
    public void The_whole_array_copied_is_an_array_of_its_own(string kind)
    {
        var (f, arr, path) = Made(kind);
        var src = ItemIds(f, arr)[0];
        var at0 = Arrays.Items(f.Model.Get(arr)!)[0].At;
        var (m0, d0) = (Rot(Mid(f, src) - new Vec2(at0.X, at0.Y), -at0.Turn), Rot(Dir(f, src), -at0.Turn));
        var ids = ItemIds(f, arr);
        var made = f.Run("element.transform", new JsonObject { ["ids"] = All(f, arr, path), ["op"] = "copy", ["by"] = P(0, 30) })!["ids"]!.AsArray().Select(x => (string)x!).ToList();
        Assert.Equal(2, Arrays.All(f.Model).Count());
        var twin = Arrays.All(f.Model).Single(a => a.Id != arr).Id;
        Assert.Equal(ids, ItemIds(f, arr));
        var copies = ItemIds(f, twin);
        Assert.Equal(ids.Count, copies.Count);
        Assert.All(copies, c => Assert.Contains(c, made));
        Holds(f, twin, m0 + new Vec2(0, 30), d0);
        if (path != null) Assert.Contains(f.Model.Get(twin)!.Str("along"), made);
        // Changed on its own: the original array stays as it was.
        f.Run("array.update", new JsonObject { ["id"] = twin, ["count"] = copies.Count + 1 });
        Assert.Equal(copies.Count + 1, ItemIds(f, twin).Count);
        Assert.Equal(ids, ItemIds(f, arr));
        Holds(f, arr, m0, d0);
        Holds(f, twin, m0 + new Vec2(0, 30), d0);
        // One undo step takes the copies and their array away.
        f.Session.Undo();
        f.Session.Undo();
        Assert.Single(Arrays.All(f.Model));
    }

    [Fact]
    public void Copied_to_another_storey_the_array_is_an_array_there_too()
    {
        var (f, arr, _) = Made("row");
        var up = (string)f.Run("storey.create", new JsonObject { ["name"] = "Level 1", ["elevation"] = 3, ["height"] = 3 })!["id"]!;
        f.Run("element.copyToStoreys", new JsonObject { ["ids"] = All(f, arr), ["storeyIds"] = new JsonArray(up) });
        Assert.Equal(2, Arrays.All(f.Model).Count());
        var twin = Arrays.All(f.Model).Single(a => a.Id != arr).Id;
        Assert.All(ItemIds(f, twin), id => Assert.Equal(up, Spatial.StoreyOf(f.Model, id)!.Id));
        f.Run("array.update", new JsonObject { ["id"] = twin, ["count"] = 5 });
        Assert.Equal(5, ItemIds(f, twin).Count);
        Assert.Equal(3, ItemIds(f, arr).Count);
        Assert.Equal(up, Spatial.StoreyOf(f.Model, ItemIds(f, twin)[4])!.Id);
    }

    // ------------------------------------------------------------ the original edited

    [Fact]
    public void An_array_of_a_component_s_instance_changes_together()
    {
        var f = F();
        // An instance of a component arrayed: every copy another instance, so a change in one reaches all of them.
        var wall = f.Wall(0, 10, 0, 12);
        var made = f.Run("component.make", new JsonObject { ["ids"] = Ids(wall), ["name"] = "Bay" })!;
        var group = (string)made["id"]!;
        var arr2 = (string)f.Run("element.array", new JsonObject { ["ids"] = Ids(group), ["count"] = 3, ["step"] = new JsonArray(3, 0, 0) })!["array"]!;
        var instances = ItemIds(f, arr2);
        Assert.All(instances, g => Assert.Equal((string)made["component"]!, f.Model.Get(g)!.Str(Components.Key)));
        f.Run("architecture.updateWall", new JsonObject { ["id"] = wall, ["thickness"] = 0.4 });
        Assert.All(instances, g => Assert.All(Groups.MembersOf(f.Model, g), w => Assert.Equal(0.4, f.Model.Get(w)!.Num("thickness"), 6)));
        // And the array still changes its count.
        f.Run("array.update", new JsonObject { ["id"] = arr2, ["count"] = 4 });
        Assert.Equal(4, ItemIds(f, arr2).Count);
        Assert.Equal((string)made["component"]!, f.Model.Get(ItemIds(f, arr2)[3])!.Str(Components.Key));
    }

    // ------------------------------------------------------------ an array saved by an older build

    [Fact]
    public void An_array_saved_on_11_11_2026_opens_and_follows_its_path()
    {
        // As the first builds wrote it: no cell, no pathName, no pathLost.
        var f = F();
        var path = f.Wall(0, 0, 20, 0);
        var src = f.Wall(-0.5, -3, 0.5, -3);
        var (mid0, dir0) = (Mid(f, src), Dir(f, src));
        var arr = (string)f.Run("element.array", new JsonObject { ["ids"] = Ids(src), ["kind"] = "path", ["along"] = path, ["count"] = 3, ["base"] = P(0, 0) })!["array"]!;
        var saved = f.Model.Entities.Select(e =>
        {
            if (e.Id != arr) return e;
            var a = e.CloneAttrs();
            a.Remove("pathName");
            return e.With(attrs: a);
        }).ToList();
        var g = F();
        g.Session.Load(saved, f.Model.Relations.ToList(), null);
        Holds(g, arr, mid0, dir0);
        g.Run("architecture.updateWall", new JsonObject { ["id"] = path, ["x1"] = 0, ["y1"] = 0, ["x2"] = 30, ["y2"] = 0 });
        Holds(g, arr, mid0, dir0);
        g.Run("element.delete", new JsonObject { ["ids"] = Ids(path) });
        Assert.NotNull(g.Model.Get(arr)!.Str("pathLost"));
    }
}
