using System.Text.Json.Nodes;
using Lapin.Architecture;
using Lapin.Drafting;
using Lapin.Geometry;
using Lapin.Model;
using Lapin.Platform;
using Lapin.Studio;

namespace Lapin.Engine.Tests;

/// <summary>
/// Working in the 3D tab alone (forum topic 362, decisions 1080 and 1082): a box drawn with Rectangle on the level and pulled
/// (its sketch on the plan, extruded) leaves no outline behind when it is moved up or deleted; a shape drawn on a face that
/// reaches past it, pushed in, is a solid going down, not a cut; a copy repeated (*N, /N) is one step.
/// </summary>
public sealed class Tab3dTests
{
    static Fixture F() => new(new ArchitectureModule(), new DraftingModule(), new StudioModule());
    static JsonArray J(double x, double y) => [x, y];
    static JsonArray J3(double x, double y, double z) => [x, y, z];
    static string Plan(Fixture f) => (string)f.Run("view.create", new JsonObject { ["kind"] = "plan", ["storeyId"] = f.Storey })!["id"]!;
    static string Draw(Fixture f, string view, double x0, double y0, double x1, double y1) => (string)f.Run("drafting.draw", new JsonObject
    {
        ["viewId"] = view,
        ["shape"] = new JsonObject { ["type"] = "polyline", ["pts"] = new JsonArray(J(x0, y0), J(x1, y0), J(x1, y1), J(x0, y1)), ["closed"] = true },
    })!["ids"]![0]!;
    static string Box(Fixture f, string sketch, double depth = 3) => (string)f.Run("studio.extrude", new JsonObject { ["profileId"] = sketch, ["depth"] = depth })!["id"]!;
    static bool Drawn3d(Fixture f, string id) => f.Session.Snapshot().Render.Any(r => r.NodeId == id && r.Lines is { Length: > 0 });

    [Fact]
    public void A_box_moved_up_leaves_no_outline_on_the_level_in_3d()
    {
        var f = F();
        var plan = Plan(f);
        var loose = Draw(f, plan, 5, 0, 6, 1);
        var sketch = Draw(f, plan, 0, 0, 0.3, 0.3);
        Assert.True(Drawn3d(f, sketch));
        var box = Box(f, sketch);
        // The sketch the box stands on is the box's: not drawn in 3D (its edges show it), still on its plan.
        Assert.True(StudioModule.ConsumedOnPlan(f.Model.Get(sketch)!, f.Model));
        Assert.False(Drawn3d(f, sketch));
        Assert.True(Drawn3d(f, loose));
        f.Run("element.transform", new JsonObject { ["ids"] = new JsonArray(box), ["op"] = "move", ["by"] = J(0, 0), ["up"] = 1.2 });
        Assert.Equal(1.2, f.Bounds(box).Min.Z, 6);
        Assert.False(Drawn3d(f, sketch));
        Assert.NotNull(f.Model.Get(sketch));
    }

    [Fact]
    public void A_box_deleted_takes_its_sketch_unless_another_solid_is_made_from_it()
    {
        var f = F();
        var plan = Plan(f);
        var sketch = Draw(f, plan, 0, 0, 0.3, 0.3);
        var box = Box(f, sketch);
        f.Run("element.delete", new JsonObject { ["ids"] = new JsonArray(box) });
        Assert.Null(f.Model.Get(box));
        Assert.Null(f.Model.Get(sketch));
        // One undo step: both come back.
        f.Session.Undo();
        Assert.NotNull(f.Model.Get(box));
        Assert.NotNull(f.Model.Get(sketch));
        // A sweep along a path drawn on the plan: the path stays while the box made from it stays.
        var outline = Draw(f, plan, 4, 0, 4.2, 0.2);
        var path = (string)f.Run("drafting.draw", new JsonObject { ["viewId"] = plan, ["shape"] = new JsonObject { ["type"] = "line", ["a"] = J(4.1, 0.1), ["b"] = J(8, 0.1) } })!["ids"]![0]!;
        var sweep = (string)f.Run("studio.sweep", new JsonObject { ["profileId"] = outline, ["pathId"] = path })!["id"]!;
        var other = Draw(f, plan, 9, 0, 9.2, 0.2);
        var post = (string)f.Run("studio.sweep", new JsonObject { ["profileId"] = other, ["pathId"] = path })!["id"]!;
        f.Run("element.delete", new JsonObject { ["ids"] = new JsonArray(sweep) });
        Assert.Null(f.Model.Get(outline));
        Assert.NotNull(f.Model.Get(path));
        Assert.NotNull(f.Model.Get(post));
    }

    [Fact]
    public void A_shape_reaching_past_a_column_top_pushed_down_is_a_beam_not_a_cut()
    {
        var f = F();
        var plan = Plan(f);
        // A 0.3 × 0.3 column 3 m high; a rectangle from its top across to 4 m, pushed down 0.5.
        var column = Box(f, Draw(f, plan, 0, 0, 0.3, 0.3));
        var before = f.Session.Geometry(column)!.Parts.Sum(p => Measure.Volume(p.Solid));
        var r = f.Run("studio.onFace", new JsonObject
        {
            ["id"] = column, ["point"] = J3(0.15, 0.15, 3), ["normal"] = J3(0, 0, 1), ["distance"] = -0.5,
            ["outline"] = new JsonArray(J3(0, 0, 3), J3(4, 0, 3), J3(4, 0.3, 3), J3(0, 0.3, 3)),
        })!;
        Assert.Equal("solid", (string?)r["how"]);
        var beam = (string)r["id"]!;
        Assert.False(StudioModule.IsVoid(f.Model.Get(beam)!));
        Assert.Equal(4 * 0.3 * 0.5, f.Session.Geometry(beam)!.Parts.Sum(p => Measure.Volume(p.Solid)), 6);
        var (min, max) = f.Bounds(beam);
        Assert.Equal(2.5, min.Z, 6);
        Assert.Equal(3, max.Z, 6);
        Assert.Equal(before, f.Session.Geometry(column)!.Parts.Sum(p => Measure.Volume(p.Solid)), 6);
        // Within the face it is still a cut into the column.
        var c = f.Run("studio.onFace", new JsonObject
        {
            ["id"] = column, ["point"] = J3(0.15, 0.15, 3), ["normal"] = J3(0, 0, 1), ["distance"] = -0.1,
            ["outline"] = new JsonArray(J3(0.05, 0.05, 3), J3(0.25, 0.05, 3), J3(0.25, 0.25, 3), J3(0.05, 0.25, 3)),
        })!;
        Assert.Equal("cut", (string?)c["how"]);
        Assert.Equal(before - 0.2 * 0.2 * 0.1, f.Session.Geometry(column)!.Parts.Sum(p => Measure.Volume(p.Solid)), 6);
    }

    /// <summary>
    /// GitHub #383: a triangle sketched on a wall's side face to chamfer its end, drawn past the wall's end (as one draws a
    /// corner off), pushed in through the wall: a cut, the corner gone, not a solid added beside the wall. Pulled out, it adds.
    /// </summary>
    [Fact]
    public void A_shape_reaching_past_a_wall_end_pushed_through_cuts_the_corner_and_pulled_out_adds()
    {
        var f = F();
        var wall = f.Wall(0, 0, 5, 0, height: 3);
        var (min, max) = f.Bounds(wall);
        var t = max.Y - min.Y;
        var y = min.Y;
        double Vol(string id) => f.Session.Geometry(id)!.Parts.Sum(p => Measure.Volume(p.Solid));
        var before = Vol(wall);
        // The triangle (4, 3) – (5.5, 3) – (5.5, 0): its part on the face is the triangle (4, 3) – (5, 3) – (5, 1).
        JsonObject Args(double d) => new()
        {
            ["id"] = wall, ["point"] = J3(4.8, y, 2.5), ["normal"] = J3(0, -1, 0), ["distance"] = d,
            ["outline"] = new JsonArray(J3(4, y, 3), J3(5.5, y, 3), J3(5.5, y, 0)),
        };
        var r = f.Run("studio.onFace", Args(-0.87))!;
        Assert.Equal("cut", (string?)r["how"]);
        Assert.True(StudioModule.IsVoid(f.Model.Get((string)r["id"]!)!));
        Assert.Equal(before - 1.0 * t, Vol(wall), 4);
        f.Session.Undo();
        Assert.Equal(before, Vol(wall), 6);
        // Pulled out of the face: a solid of its own standing on it, the wall whole.
        var s = f.Run("studio.onFace", Args(0.2))!;
        Assert.Equal("solid", (string?)s["how"]);
        Assert.False(StudioModule.IsVoid(f.Model.Get((string)s["id"]!)!));
        Assert.Equal(before, Vol(wall), 6);
        Assert.Equal(0.5 * 1.5 * 3 * 0.2, Vol((string)s["id"]!), 6);
    }

    [Fact]
    public void A_copy_repeated_makes_the_row_in_one_step()
    {
        var f = F();
        var plan = Plan(f);
        var box = Box(f, Draw(f, plan, 0, 0, 0.3, 0.3));
        var count = f.Model.OfClass(IfcClass.BuildingElementProxy).Count();
        // *4 after a copy at 2 m: three more, at 4, 6 and 8 m.
        var r = f.Run("element.transform", new JsonObject { ["ids"] = new JsonArray(box), ["op"] = "copy", ["by"] = J(2, 0), ["repeat"] = new JsonArray(2, 3, 4) })!;
        var made = r["ids"]!.AsArray().Select(x => (string)x!).ToList();
        Assert.Equal(3, made.Count);
        Assert.Equal(count + 3, f.Model.OfClass(IfcClass.BuildingElementProxy).Count());
        Assert.Equal(new[] { 4.0, 6.0, 8.0 }, made.Select(id => Math.Round(f.Bounds(id).Min.X, 6)).OrderBy(x => x));
        f.Session.Undo();
        Assert.Equal(count, f.Model.OfClass(IfcClass.BuildingElementProxy).Count());
        // /4 after a copy at 8 m, up 1: three between, at 2, 4 and 6 m, risen by a quarter each.
        r = f.Run("element.transform", new JsonObject { ["ids"] = new JsonArray(box), ["op"] = "copy", ["by"] = J(8, 0), ["up"] = 1, ["repeat"] = new JsonArray(0.25, 0.5, 0.75) })!;
        made = r["ids"]!.AsArray().Select(x => (string)x!).ToList();
        Assert.Equal(new[] { (2.0, 0.25), (4.0, 0.5), (6.0, 0.75) }, made.Select(id => (Math.Round(f.Bounds(id).Min.X, 6), Math.Round(f.Bounds(id).Min.Z, 6))).OrderBy(x => x.Item1));
    }
}
