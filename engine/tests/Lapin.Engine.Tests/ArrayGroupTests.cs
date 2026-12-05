using System.Text.Json.Nodes;
using Lapin.Architecture;
using Lapin.Drafting;
using Lapin.Drafting.Cad;
using Lapin.Geometry;
using Lapin.Model;
using Lapin.Platform;
using Lapin.Protocol;

namespace Lapin.Engine.Tests;

/// <summary>
/// An array as a parametric group (decision 1183; docs/plan-array-groups.md, stages 1 to 5): selected and moved as one by its own
/// id, its rule carried by drafting's own Move too; its source edited in the edit mode (array.editSource) carrying its new place
/// and shape into every copy's; an item of a group or of several elements followed member by member; each copy's overrides kept,
/// reset (array.reset) and found for an older project's arrays; a drafted array's shape carried like any other.
/// </summary>
public class ArrayGroupTests
{
    static JsonArray Ids(params string[] ids) => new(ids.Select(x => (JsonNode)x).ToArray());
    static JsonArray J(double x, double y) => new(x, y);
    static Vec2 V(JsonNode? n) => Args.PointOf(n);
    static void Near(Vec2 want, Vec2 got, double tol = 1e-6) => Assert.True((want - got).Length < tol, $"want {want}, got {got}");
    static List<string> Items(Fixture f, string arr) => Arrays.Items(f.Model.Get(arr)!).Select(i => i.Ids.Single()).ToList();
    static List<string> Overrides(Fixture f, string arr, int i) => Arrays.Items(f.Model.Get(arr)!)[i].Overrides ?? [];
    static Vec2 Start(Fixture f, string id) => V(f.Model.Get(id)!.Attrs["start"]);
    static Vec2 End(Fixture f, string id) => V(f.Model.Get(id)!.Attrs["end"]);

    static (Fixture F, string Array, List<string> Ids) Row(int count = 4)
    {
        var f = new Fixture(new ArchitectureModule(), new DraftingModule());
        var src = f.Wall(0, 0, 0, 2);
        var arr = (string)f.Run("element.array", new JsonObject { ["ids"] = Ids(src), ["count"] = count, ["step"] = new JsonArray(3, 0, 0) })!["array"]!;
        return (f, arr, Items(f, arr));
    }

    // ------------------------------------------------------------ stage 1: one unit

    [Fact]
    public void The_array_s_own_id_moves_and_deletes_it_whole_its_rule_carried()
    {
        var (f, arr, ids) = Row();
        f.Run("element.transform", new JsonObject { ["ids"] = Ids(arr), ["op"] = "move", ["by"] = J(0, 5) });
        Assert.All(ids.Select((id, i) => (id, i)), x => Near(new Vec2(3 * x.i, 5), Start(f, x.id)));
        // The rule went with it: one more copy stands in the row's new place.
        f.Run("array.update", new JsonObject { ["id"] = arr, ["count"] = 5 });
        Near(new Vec2(12, 5), Start(f, Items(f, arr)[4]));
        f.Run("element.delete", new JsonObject { ["ids"] = Ids(arr) });
        Assert.Empty(f.Model.OfClass(IfcClass.Wall));
        Assert.Empty(Arrays.All(f.Model));
        f.Session.Undo();
        Assert.Equal(5, f.Model.OfClass(IfcClass.Wall).Count());
    }

    [Fact]
    public void Drafting_s_own_move_carries_a_drafted_array_s_rule()
    {
        var f = new Fixture(new ArchitectureModule(), new DraftingModule());
        var plan = (string)f.Run("view.create", new JsonObject { ["kind"] = "plan", ["storeyId"] = f.Storey })!["id"]!;
        var rect = Rect(f, plan, 0, 0, 1, 0.5);
        var arr = (string)f.Run("element.array", new JsonObject { ["ids"] = Ids(rect), ["count"] = 3, ["step"] = new JsonArray(2, 0, 0) })!["array"]!;
        f.Run("drafting.transform", new JsonObject { ["ids"] = Ids(arr), ["op"] = "rotate", ["center"] = J(0, 0), ["angle"] = 90 });
        var items = Items(f, arr);
        Near(new Vec2(0, 4), Corner(f, items[2]));
        f.Run("array.update", new JsonObject { ["id"] = arr, ["count"] = 4 });
        Near(new Vec2(0, 6), Corner(f, Items(f, arr)[3]));
        // Copied whole by drafting's own Copy: an array of its own.
        f.Run("drafting.transform", new JsonObject { ["ids"] = Ids(arr), ["op"] = "copy", ["by"] = J(10, 0) });
        Assert.Equal(2, Arrays.All(f.Model).Count());
    }

    // ------------------------------------------------------------ stage 2: the source's geometry

    [Fact]
    public void The_source_lengthened_in_the_edit_mode_lengthens_every_copy_in_one_undo_step()
    {
        var (f, arr, ids) = Row();
        f.Run("array.editSource", new JsonObject
        {
            ["id"] = arr, ["command"] = "architecture.updateWall",
            ["args"] = new JsonObject { ["id"] = ids[0], ["x1"] = 0, ["y1"] = 0, ["x2"] = 0, ["y2"] = 5 },
        });
        Assert.All(ids.Select((id, i) => (id, i)), x => Near(new Vec2(3 * x.i, 5), End(f, x.id)));
        Assert.Equal(ids, Items(f, arr));
        f.Session.Undo();
        Assert.All(ids.Select((id, i) => (id, i)), x => Near(new Vec2(3 * x.i, 2), End(f, x.id)));
    }

    [Fact]
    public void The_source_moved_in_the_edit_mode_moves_the_copies_but_one_moved_by_hand()
    {
        var (f, arr, ids) = Row();
        f.Run("element.transform", new JsonObject { ["ids"] = Ids(ids[2]), ["op"] = "move", ["by"] = J(0, 1) });
        Assert.Contains(Arrays.Geometry, Overrides(f, arr, 2));
        f.Run("array.editSource", new JsonObject
        {
            ["id"] = ids[0], ["command"] = "element.transform",
            ["args"] = new JsonObject { ["ids"] = Ids(ids[0]), ["op"] = "move", ["by"] = J(0.5, 0) },
        });
        Near(new Vec2(0.5, 0), Start(f, ids[0]));
        Near(new Vec2(3.5, 0), Start(f, ids[1]));
        Near(new Vec2(9.5, 0), Start(f, ids[3]));
        // Its own place kept.
        Near(new Vec2(6, 1), Start(f, ids[2]));
    }

    [Fact]
    public void Round_a_centre_the_source_s_change_reaches_each_copy_turned()
    {
        var f = new Fixture(new ArchitectureModule());
        var src = f.Wall(2, 0, 3, 0);
        var arr = (string)f.Run("element.array", new JsonObject { ["ids"] = Ids(src), ["kind"] = "polar", ["count"] = 4, ["angle"] = 360, ["center"] = J(0, 0) })!["array"]!;
        var ids = Items(f, arr);
        f.Run("array.editSource", new JsonObject
        {
            ["id"] = arr, ["command"] = "architecture.updateWall",
            ["args"] = new JsonObject { ["id"] = src, ["x1"] = 2, ["y1"] = 0, ["x2"] = 4, ["y2"] = 0 },
        });
        Near(new Vec2(0, 4), End(f, ids[1]));
        Near(new Vec2(-4, 0), End(f, ids[2]));
        Near(new Vec2(0, -2), Start(f, ids[3]));
    }

    [Fact]
    public void A_type_given_to_the_source_in_the_edit_mode_reaches_the_copies()
    {
        var (f, arr, ids) = Row();
        var brick = f.Type("Brick", ("Brick", 0.25, true));
        f.Run("array.editSource", new JsonObject { ["id"] = arr, ["command"] = "architecture.setWallType", ["args"] = new JsonObject { ["id"] = ids[0], ["typeId"] = brick } });
        Assert.All(ids, id => Assert.Equal(brick, f.Model.RelatingOf(id, IfcClass.RelDefinesByType)?.Id));
        Assert.Throws<CommandException>(() => f.Run("array.editSource", new JsonObject { ["id"] = arr, ["command"] = "array.update", ["args"] = new JsonObject { ["count"] = 2 } }));
    }

    [Fact]
    public void A_guest_s_command_hidden_in_an_edit_of_the_source_is_checked_as_its_own()
    {
        JsonObject Call(string inner) => new() { ["command"] = "array.editSource", ["args"] = new JsonObject { ["id"] = "a", ["command"] = inner, ["args"] = new JsonObject() } };
        Assert.Null(EngineDispatcher.AllowedRemote("doc.execute", Call("architecture.updateWall"), "editor"));
        Assert.Equal("Only the host can do that.", EngineDispatcher.AllowedRemote("doc.execute", Call("scripting.save"), "editor"));
        var batch = Call("edit.batch");
        batch["args"]!["args"] = new JsonObject { ["steps"] = new JsonArray(new JsonObject { ["command"] = "render.start", ["args"] = new JsonObject() }) };
        Assert.Equal("Only the host can do that.", EngineDispatcher.AllowedRemote("doc.execute", batch, "editor"));
    }

    [Fact]
    public void Edited_outside_the_edit_mode_the_source_s_end_stays_its_own()
    {
        var (f, _, ids) = Row();
        f.Run("architecture.updateWall", new JsonObject { ["id"] = ids[0], ["x1"] = 0, ["y1"] = 0, ["x2"] = 0, ["y2"] = 5 });
        Near(new Vec2(3, 2), End(f, ids[1]));
    }

    // ------------------------------------------------------------ stage 3: groups and several elements

    [Fact]
    public void A_group_s_member_changed_reaches_the_same_member_of_each_copy()
    {
        var f = new Fixture(new ArchitectureModule());
        var a = f.Wall(0, 0, 2, 0);
        var b = f.Wall(2, 0, 2, 2);
        var g = (string)f.Run("group.create", new JsonObject { ["ids"] = Ids(a, b) })!["id"]!;
        var arr = (string)f.Run("element.array", new JsonObject { ["ids"] = Ids(g), ["count"] = 3, ["step"] = new JsonArray(5, 0, 0) })!["array"]!;
        var items = Arrays.Items(f.Model.Get(arr)!);
        var pairs = Arrays.Pairs(f.Model, items[0], items[2]);
        Assert.Equal(2, pairs.Count);
        var (bs, bc) = pairs.Single(p => p.Source == b);
        Assert.NotEqual(b, bc);
        var aCopy = pairs.Single(p => p.Source == a).Copy;
        var was = f.Model.Get(aCopy)!.Num("thickness");
        f.Run("architecture.updateWall", new JsonObject { ["id"] = b, ["thickness"] = 0.45 });
        Assert.Equal(0.45, f.Model.Get(bc)!.Num("thickness"), 6);
        Assert.Equal(was, f.Model.Get(aCopy)!.Num("thickness"), 6);
        // Its geometry in the edit mode too, member by member.
        f.Run("array.editSource", new JsonObject
        {
            ["id"] = arr, ["command"] = "architecture.updateWall",
            ["args"] = new JsonObject { ["id"] = b, ["x1"] = 2, ["y1"] = 0, ["x2"] = 2, ["y2"] = 3 },
        });
        Near(new Vec2(12, 3), End(f, bc));
        Near(new Vec2(12, 0), End(f, aCopy));
        // The copies' ids stay.
        Assert.Equal(items.Select(i => i.Ids.Single()), Arrays.Items(f.Model.Get(arr)!).Select(i => i.Ids.Single()));
    }

    [Fact]
    public void Several_elements_per_item_are_matched_by_their_keys()
    {
        var f = new Fixture(new ArchitectureModule(), new DraftingModule());
        var plan = (string)f.Run("view.create", new JsonObject { ["kind"] = "plan", ["storeyId"] = f.Storey })!["id"]!;
        var wall = f.Wall(0, 0, 0, 2);
        var rect = Rect(f, plan, 1, 0, 1, 1);
        var arr = (string)f.Run("element.array", new JsonObject { ["ids"] = Ids(wall, rect), ["count"] = 3, ["step"] = new JsonArray(4, 0, 0) })!["array"]!;
        Assert.NotNull(f.Model.Get(wall)!.Str(Arrays.MemberKey));
        var items = Arrays.Items(f.Model.Get(arr)!);
        var wallCopy = Arrays.Pairs(f.Model, items[0], items[1]).Single(p => p.Source == wall).Copy;
        Assert.Equal(IfcClass.Wall, f.Model.Get(wallCopy)!.Class);
        f.Run("architecture.updateWall", new JsonObject { ["id"] = wall, ["height"] = 3.3 });
        Assert.Equal(3.3, f.Model.Get(wallCopy)!.Num("height"), 6);
    }

    [Fact]
    public void An_older_array_of_groups_is_keyed_when_it_opens()
    {
        var f = new Fixture(new ArchitectureModule());
        var a = f.Wall(0, 0, 2, 0);
        var b = f.Wall(2, 0, 2, 2);
        var g = (string)f.Run("group.create", new JsonObject { ["ids"] = Ids(a, b) })!["id"]!;
        var arr = (string)f.Run("element.array", new JsonObject { ["ids"] = Ids(g), ["count"] = 3, ["step"] = new JsonArray(5, 0, 0) })!["array"]!;
        var g2 = Older(f);
        Assert.NotNull(g2.Model.Get(b)!.Str(Arrays.MemberKey));
        var items = Arrays.Items(g2.Model.Get(arr)!);
        Assert.All(items.Skip(1), i => Assert.Empty(i.Overrides!));
        var bc = Arrays.Pairs(g2.Model, items[0], items[1]).Single(p => p.Source == b).Copy;
        g2.Run("architecture.updateWall", new JsonObject { ["id"] = b, ["thickness"] = 0.45 });
        Assert.Equal(0.45, g2.Model.Get(bc)!.Num("thickness"), 6);
    }

    // ------------------------------------------------------------ stage 4: overrides shown and reset

    [Fact]
    public void A_copy_changed_by_hand_is_listed_and_reset_to_the_array()
    {
        var (f, arr, ids) = Row();
        Assert.Empty(Overrides(f, arr, 1));
        f.Run("architecture.updateWall", new JsonObject { ["id"] = ids[1], ["thickness"] = 0.1 });
        Assert.Equal(["thickness"], Overrides(f, arr, 1));
        // Sticky: the original given the copy's value, then another, the copy keeps its own.
        f.Run("architecture.updateWall", new JsonObject { ["id"] = ids[0], ["thickness"] = 0.1 });
        f.Run("architecture.updateWall", new JsonObject { ["id"] = ids[0], ["thickness"] = 0.4 });
        Assert.Equal(0.1, f.Model.Get(ids[1])!.Num("thickness"), 6);
        Assert.Equal(0.4, f.Model.Get(ids[2])!.Num("thickness"), 6);
        f.Run("array.reset", new JsonObject { ["id"] = ids[1] });
        Assert.Equal(0.4, f.Model.Get(ids[1])!.Num("thickness"), 6);
        Assert.Empty(Overrides(f, arr, 1));
        f.Session.Undo();
        Assert.Equal(0.1, f.Model.Get(ids[1])!.Num("thickness"), 6);
        Assert.Equal(["thickness"], Overrides(f, arr, 1));
        Assert.Throws<CommandException>(() => f.Run("array.reset", new JsonObject { ["id"] = ids[0] }));
    }

    [Fact]
    public void A_copy_moved_by_hand_goes_back_where_the_array_puts_it()
    {
        var (f, arr, ids) = Row();
        f.Run("element.transform", new JsonObject { ["ids"] = Ids(ids[2]), ["op"] = "rotate", ["center"] = J(6, 0), ["angle"] = 30 });
        f.Run("element.transform", new JsonObject { ["ids"] = Ids(ids[2]), ["op"] = "move", ["by"] = J(1, 1) });
        Assert.Equal([Arrays.Geometry], Overrides(f, arr, 2));
        f.Run("array.reset", new JsonObject { ["id"] = ids[2], ["keys"] = new JsonArray(Arrays.Geometry) });
        Near(new Vec2(6, 0), Start(f, ids[2]));
        Near(new Vec2(6, 2), End(f, ids[2]));
        Assert.Empty(Overrides(f, arr, 2));
    }

    [Fact]
    public void Edited_the_same_with_the_original_a_copy_does_not_override()
    {
        var (f, arr, ids) = Row();
        f.Run("element.update", new JsonObject { ["ids"] = Ids(ids.ToArray()), ["attrs"] = new JsonObject { ["height"] = 3.1 } });
        Assert.All(Enumerable.Range(1, 3), i => Assert.Empty(Overrides(f, arr, i)));
        // Changed back to the array's own value, it lets go.
        f.Run("element.update", new JsonObject { ["ids"] = Ids(ids[3]), ["attrs"] = new JsonObject { ["height"] = 2.2 } });
        Assert.Equal(["height"], Overrides(f, arr, 3));
        f.Run("element.update", new JsonObject { ["ids"] = Ids(ids[3]), ["attrs"] = new JsonObject { ["height"] = 3.1 } });
        Assert.Empty(Overrides(f, arr, 3));
    }

    [Fact]
    public void An_older_array_s_overrides_are_found_by_comparing_its_copies()
    {
        var (f, arr, ids) = Row();
        f.Run("architecture.updateWall", new JsonObject { ["id"] = ids[1], ["thickness"] = 0.1 });
        f.Run("element.transform", new JsonObject { ["ids"] = Ids(ids[3]), ["op"] = "move", ["by"] = J(0, 1) });
        var g = Older(f);
        Assert.Equal(["thickness"], Arrays.Items(g.Model.Get(arr)!)[1].Overrides);
        Assert.Empty(Arrays.Items(g.Model.Get(arr)!)[2].Overrides!);
        Assert.Equal([Arrays.Geometry], Arrays.Items(g.Model.Get(arr)!)[3].Overrides);
    }

    // ------------------------------------------------------------ stage 5: drafting

    [Fact]
    public void A_drafted_source_reshaped_in_the_edit_mode_reshapes_its_copies_in_their_places()
    {
        var f = new Fixture(new ArchitectureModule(), new DraftingModule());
        var plan = (string)f.Run("view.create", new JsonObject { ["kind"] = "plan", ["storeyId"] = f.Storey })!["id"]!;
        var line = (string)f.Run("drafting.draw", new JsonObject { ["viewId"] = plan, ["shapes"] = new JsonArray(new JsonObject { ["type"] = "line", ["a"] = J(1, 0), ["b"] = J(2, 0) }) })!["ids"]![0]!;
        var arr = (string)f.Run("element.array", new JsonObject { ["ids"] = Ids(line), ["kind"] = "polar", ["count"] = 4, ["angle"] = 360, ["center"] = J(0, 0) })!["array"]!;
        var ids = Items(f, arr);
        f.Run("array.editSource", new JsonObject
        {
            ["id"] = arr, ["command"] = "drafting.updateDraft",
            ["args"] = new JsonObject { ["ids"] = Ids(line), ["shape"] = new JsonObject { ["type"] = "line", ["a"] = J(1, 0), ["b"] = J(3, 0) } },
        });
        var copy = Drafts.ShapeOf(f.Model.Get(ids[1])!) as Line ?? throw new Exception("not a line");
        Near(new Vec2(0, 1), copy.A);
        Near(new Vec2(0, 3), copy.B);
        // Outside the edit mode a drafted shape's own line stays its own, as an element's place does.
        f.Run("drafting.updateDraft", new JsonObject { ["ids"] = Ids(line), ["shape"] = new JsonObject { ["type"] = "line", ["a"] = J(1, 0), ["b"] = J(5, 0) } });
        Near(new Vec2(0, 3), ((Line)Drafts.ShapeOf(f.Model.Get(ids[1])!)!).B);
    }

    // ------------------------------------------------------------ helpers

    static string Rect(Fixture f, string view, double x, double y, double w, double h) =>
        (string)f.Run("drafting.draw", new JsonObject
        {
            ["viewId"] = view,
            ["shapes"] = new JsonArray(new JsonObject
            {
                ["type"] = "polyline", ["closed"] = true,
                ["pts"] = new JsonArray(J(x, y), J(x + w, y), J(x + w, y + h), J(x, y + h)),
            }),
        })!["ids"]![0]!;

    static Vec2 Corner(Fixture f, string id) => Drafts.ShapeOf(f.Model.Get(id)!) is Polyline p ? p.Pts[0] : throw new Exception("not a polyline");

    /// <summary>The project as an older build saved it: no member keys, no overrides; opened again.</summary>
    static Fixture Older(Fixture f)
    {
        using var ms = new MemoryStream();
        ProjectPackage.Write(f.Session, ms);
        ms.Position = 0;
        var content = Lapin.Package.LapinPackage.Read(ms);
        var entities = content.Entities.Select(e =>
        {
            var attrs = e.CloneAttrs();
            attrs.Remove(Arrays.MemberKey);
            if (e.Class == Arrays.Class && attrs["items"] is JsonArray items)
                foreach (var i in items.OfType<JsonObject>()) i.Remove("overrides");
            return e.With(attrs: attrs);
        }).ToList();
        var g = new Fixture(new ArchitectureModule(), new DraftingModule());
        g.Session.Load(entities, content.Relations, null, content.Classes);
        return g;
    }
}
