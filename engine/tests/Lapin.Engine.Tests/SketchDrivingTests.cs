using System.Text.Json.Nodes;
using Lapin.Architecture;
using Lapin.Drafting;
using Lapin.Drafting.Cad;
using Lapin.Geometry;
using Lapin.Model;
using Lapin.Platform;
using Lapin.Studio;
using Cad = Lapin.Drafting.Cad;

namespace Lapin.Engine.Tests;

/// <summary>
/// Constraints where the sketch keeps them, stage U6 of docs/plan-unified-modelling.md (decision 3804): a rectangle drafted on a
/// plan with its constraints recorded keeps them when dragged; a Draft dimension on a sketch's points is made driving and back;
/// EQ on a drafted string is an equal spacing kept by the solver; Drag free drops the constraints in its way and says which.
/// </summary>
public sealed class SketchDrivingTests
{
    const double Eps = 1e-6;

    static Fixture F() => new(new ArchitectureModule(), new DraftingModule(), new StudioModule());
    static JsonArray J(double x, double y) => [x, y];
    static string Plan(Fixture f) => (string)f.Run("view.create", new JsonObject { ["kind"] = "plan", ["storeyId"] = f.Storey })!["id"]!;
    static string Draw(Fixture f, string view, JsonObject shape) => (string)f.Run("drafting.draw", new JsonObject { ["viewId"] = view, ["shape"] = shape })!["ids"]![0]!;
    static JsonObject Poly(bool closed, params (double X, double Y)[] pts) =>
        new() { ["type"] = "polyline", ["pts"] = new JsonArray(pts.Select(p => (JsonNode)J(p.X, p.Y)).ToArray()), ["closed"] = closed };
    static JsonObject LineShape(double x1, double y1, double x2, double y2) => new() { ["type"] = "line", ["a"] = J(x1, y1), ["b"] = J(x2, y2) };
    static JsonObject R(string shape, string part = "whole") => new() { ["shape"] = shape, ["part"] = part };
    static JsonObject New(string part) => new() { ["new"] = 0, ["part"] = part };
    static JsonObject C(string kind, params JsonObject[] refs) => new() { ["kind"] = kind, ["refs"] = new JsonArray(refs.Select(r => (JsonNode)r).ToArray()) };
    static JsonObject C(string kind, double value, params JsonObject[] refs) { var c = C(kind, refs); c["value"] = value; return c; }
    static List<JsonObject> All(Fixture f, string view) =>
        f.Session.Query("studio.constraints", new JsonObject { ["viewId"] = view })!["constraints"]!.AsArray().Select(c => (JsonObject)c!).ToList();
    static Cad.Polyline P(Fixture f, string id) => (Cad.Polyline)Drafts.ShapeOf(f.Model.Get(id)!)!;
    static Cad.Line L(Fixture f, string id) => (Cad.Line)Drafts.ShapeOf(f.Model.Get(id)!)!;

    /// <summary>A 3 × 2 rectangle as RECTANGLE draws it with Record constraints on and @3,2 typed (recorded.ts): four sides level or plumb, width and height driving.</summary>
    static string RecordedRectangle(Fixture f, string plan)
    {
        var r = (JsonObject)f.Run("studio.drawConstrained", new JsonObject
        {
            ["viewId"] = plan,
            ["shapes"] = new JsonArray(Poly(true, (0, 0), (3, 0), (3, 2), (0, 2))),
            ["constraints"] = new JsonArray(
                C("horizontal", New("edge:0")), C("vertical", New("edge:1")), C("horizontal", New("edge:2")), C("vertical", New("edge:3")),
                C("distance", 3, New("edge:0")), C("distance", 2, New("edge:1"))),
        })!;
        return (string)r["ids"]![0]!;
    }

    static void RightAngles(Cad.Polyline p)
    {
        for (var i = 0; i < 4; i++)
        {
            var (a, b, c) = (p.Pts[i], p.Pts[(i + 1) % 4], p.Pts[(i + 2) % 4]);
            Assert.True(Math.Abs(Vec2.Dot(b - a, c - b)) < Eps, $"corner {i + 1} is not square");
        }
    }

    [Fact]
    public void A_recorded_rectangle_keeps_its_right_angles_and_its_driving_width_of_3_m_when_its_corner_is_dragged()
    {
        var f = F();
        var plan = Plan(f);
        var rect = RecordedRectangle(f, plan);
        Assert.Equal(6, All(f, plan).Count);
        f.Run("studio.dragSketch", new JsonObject { ["viewId"] = plan, ["shape"] = rect, ["part"] = "vertex:2", ["to"] = J(3.5, 2.6) });
        var p = P(f, rect);
        RightAngles(p);
        Assert.Equal(3, (p.Pts[1] - p.Pts[0]).Length, 6);
        Assert.Equal(2, (p.Pts[2] - p.Pts[1]).Length, 6);
        Assert.True((p.Pts[2] - new Vec2(3.5, 2.6)).Length < Eps);
        // One undo step.
        f.Session.Undo();
        Assert.True((P(f, rect).Pts[2] - new Vec2(3, 2)).Length < Eps);
    }

    [Fact]
    public void Make_driving_on_a_measuring_dimension_of_2_4_m_changes_the_shape_when_set_to_3_and_make_driven_gives_the_dimension_back()
    {
        var f = F();
        var plan = Plan(f);
        var rect = Draw(f, plan, Poly(true, (0, 0), (2.4, 0), (2.4, 1.5), (0, 1.5)));
        var dim = (string)f.Run("drafting.addDimension", new JsonObject { ["viewId"] = plan, ["pts"] = new JsonArray(J(0, 0), J(2.4, 0)), ["at"] = J(1.2, -0.5), ["dir"] = J(1, 0) })!["id"]!;
        var refs = f.Model.Get(dim)!.Attrs["refs"]!.AsArray();
        Assert.All(refs, x => Assert.Equal("vertex", (string)x!["kind"]!));
        Assert.Empty(All(f, plan));

        var r = (JsonObject)f.Run("studio.makeDriving", new JsonObject { ["id"] = dim, ["value"] = 3 })!;
        var cid = (string)r["id"]!;
        Assert.Null(f.Model.Get(dim));
        var c = All(f, plan).Single();
        Assert.Equal("distanceX", (string)c["kind"]!);
        Assert.Equal(3, (double)c["value"]!, 9);
        Assert.True((bool)c["driving"]!);
        // Where the dimension stood: 0.5 m under its first end.
        Assert.Equal(-0.5, (double)c["place"]!["offset"]!, 9);
        var p = P(f, rect);
        Assert.Equal(3, p.Pts[1].X - p.Pts[0].X, 6);

        // One undo step: the dimension and the shape as they were.
        f.Session.Undo();
        Assert.NotNull(f.Model.Get(dim));
        Assert.Equal(2.4, P(f, rect).Pts[1].X, 9);
        Assert.Empty(All(f, plan));

        // Measured as it is, then driven again: the same dimension object back (its id, so its GlobalId), measuring.
        f.Session.Redo();
        Assert.Equal(cid, (string)All(f, plan).Single()["id"]!);
        var back = (JsonObject)f.Run("studio.makeDriven", new JsonObject { ["id"] = cid })!;
        Assert.Equal(dim, (string)back["id"]!);
        Assert.Empty(All(f, plan));
        var d = f.Model.Get(dim)!;
        Assert.Equal("DIMENSION", d.PredefinedType);
        Assert.All(d.Attrs["refs"]!.AsArray(), x => Assert.Equal("vertex", (string)x!["kind"]!));
        var at = Args.TryPoint(d.Attrs["at"])!.Value;
        Assert.Equal(-0.5, at.Y, 9);
        Assert.Equal(3, P(f, rect).Pts[1].X - P(f, rect).Pts[0].X, 6);
    }

    [Fact]
    public void A_driven_dimension_made_driving_holds_what_it_measures_and_a_dimension_on_nothing_is_refused()
    {
        var f = F();
        var plan = Plan(f);
        var a = Draw(f, plan, LineShape(0, 0, 2, 0));
        var id = (string)f.Run("studio.addConstraint", new JsonObject { ["kind"] = "distance", ["refs"] = new JsonArray(R(a)), ["driving"] = false })!["id"]!;
        f.Run("studio.makeDriving", new JsonObject { ["id"] = id });
        var c = All(f, plan).Single();
        Assert.True((bool)c["driving"]!);
        Assert.Equal(2, (double)c["value"]!, 9);
        f.Run("studio.makeDriven", new JsonObject { ["id"] = id });
        Assert.False((bool)All(f, plan).Single()["driving"]!);

        var free = (string)f.Run("drafting.addDimension", new JsonObject { ["viewId"] = plan, ["pts"] = new JsonArray(J(5, 5), J(7, 5)), ["at"] = J(6, 4) })!["id"]!;
        var ex = Assert.Throws<CommandException>(() => f.Run("studio.makeDriving", new JsonObject { ["id"] = free }));
        Assert.Contains("hold on drafted", ex.Message);
    }

    [Fact]
    public void EQ_on_a_drafted_string_is_an_equal_spacing_kept_on_every_edit_and_taken_off_with_EQ_off()
    {
        var f = F();
        var plan = Plan(f);
        var pl = Draw(f, plan, Poly(false, (0, 0), (1, 0.4), (3, 0)));
        var dim = (string)f.Run("drafting.addDimension", new JsonObject { ["viewId"] = plan, ["pts"] = new JsonArray(J(0, 0), J(1, 0.4), J(3, 0)), ["at"] = J(0, -1), ["dir"] = J(1, 0) })!["id"]!;
        f.Run("studio.dimensionEq", new JsonObject { ["id"] = dim, ["on"] = true });
        var p = P(f, pl);
        // The ends stay; the middle point halfway along x (its height is its own).
        Assert.True((p.Pts[0] - new Vec2(0, 0)).Length < Eps);
        Assert.True((p.Pts[2] - new Vec2(3, 0)).Length < Eps);
        Assert.Equal(1.5, p.Pts[1].X, 6);
        Assert.True(f.Model.Get(dim)!.Bool("eq"));
        var eq = All(f, plan).Single();
        Assert.Equal("equal", (string)eq["kind"]!);
        Assert.Equal(dim, (string)eq["eqOf"]!);

        // An edit: the far end dragged to x = 5, the string stays equally spaced along x (the near end free, so it gives a little too).
        f.Run("studio.dragSketch", new JsonObject { ["viewId"] = plan, ["shape"] = pl, ["part"] = "vertex:2", ["to"] = J(5, 0) });
        p = P(f, pl);
        Assert.Equal(5, p.Pts[2].X, 6);
        Assert.Equal(p.Pts[1].X - p.Pts[0].X, p.Pts[2].X - p.Pts[1].X, 6);
        Assert.Equal(2.3, p.Pts[1].X, 6);

        f.Run("studio.dimensionEq", new JsonObject { ["id"] = dim, ["on"] = false });
        Assert.Empty(All(f, plan));
        Assert.False(f.Model.Get(dim)!.Bool("eq"));
        Assert.Equal(2.3, P(f, pl).Pts[1].X, 6);
    }

    [Fact]
    public void EQ_between_two_segments_keeps_them_equal_on_edit()
    {
        var f = F();
        var plan = Plan(f);
        var a = Draw(f, plan, LineShape(0, 0, 2, 0));
        var b = Draw(f, plan, LineShape(0, 1, 1, 1));
        f.Run("studio.addConstraint", new JsonObject { ["constraints"] = new JsonArray(C("equal", R(a), R(b)), C("fix", R(a, "start")), C("fix", R(b, "start")), C("horizontal", R(b))) });
        Assert.Equal((L(f, a).B - L(f, a).A).Length, (L(f, b).B - L(f, b).A).Length, 6);
        f.Run("studio.dragSketch", new JsonObject { ["viewId"] = plan, ["shape"] = a, ["part"] = "end", ["to"] = J(3, 0) });
        Assert.Equal(3, (L(f, a).B - L(f, a).A).Length, 6);
        Assert.Equal(3, (L(f, b).B - L(f, b).A).Length, 6);
    }

    [Fact]
    public void Drag_free_moves_where_the_constraints_would_not_and_drops_those_in_its_way_saying_which()
    {
        var f = F();
        var plan = Plan(f);
        var rect = RecordedRectangle(f, plan);
        f.Run("studio.addConstraint", new JsonObject { ["kind"] = "fix", ["refs"] = new JsonArray(R(rect, "vertex:0")) });
        var before = All(f, plan).Count;
        // Held: the width is 3 and the first corner fixed.
        Assert.Throws<CommandException>(() => f.Run("studio.dragSketch", new JsonObject { ["viewId"] = plan, ["shape"] = rect, ["part"] = "vertex:1", ["to"] = J(4, 0) }));
        var preview = (JsonObject)f.Session.Query("studio.dragPreview", new JsonObject { ["viewId"] = plan, ["shape"] = rect, ["part"] = "vertex:1", ["to"] = J(4, 0), ["free"] = true })!;
        Assert.True((bool)preview["ok"]!);
        Assert.NotEmpty(preview["drops"]!.AsArray());

        var r = (JsonObject)f.Run("studio.dragSketch", new JsonObject { ["viewId"] = plan, ["shape"] = rect, ["part"] = "vertex:1", ["to"] = J(4, 0), ["free"] = true })!;
        Assert.True((P(f, rect).Pts[1] - new Vec2(4, 0)).Length < Eps);
        var dropped = r["dropped"]!.AsArray();
        Assert.NotEmpty(dropped);
        Assert.All(dropped, d => Assert.Equal("Drag free", (string)d!["reason"]!));
        Assert.Equal(before - dropped.Count, All(f, plan).Count);
        // What was not in the way still holds: the sides still level and plumb.
        RightAngles(P(f, rect));

        f.Session.Undo();
        Assert.Equal(before, All(f, plan).Count);
        Assert.True((P(f, rect).Pts[1] - new Vec2(3, 0)).Length < Eps);

        // A drag the constraints allow drops nothing: the rectangle without its fixed corner slides.
        f.Run("studio.removeConstraint", new JsonObject { ["ids"] = new JsonArray(All(f, plan).Single(c => (string)c["kind"]! == "fix")["id"]!.DeepClone()) });
        var ok = (JsonObject?)f.Run("studio.dragSketch", new JsonObject { ["viewId"] = plan, ["shape"] = rect, ["part"] = "vertex:2", ["to"] = J(3.5, 2.6), ["free"] = true });
        Assert.Null(ok?["dropped"]);
        Assert.Equal(before - 1, All(f, plan).Count);
        Assert.Equal(3, (P(f, rect).Pts[1] - P(f, rect).Pts[0]).Length, 6);
    }

    [Fact]
    public void A_whole_sketch_turned_a_quarter_carries_its_equal_spacing_direction()
    {
        var f = F();
        var plan = Plan(f);
        var pl = Draw(f, plan, Poly(false, (0, 0), (1.5, 0.4), (3, 0)));
        f.Run("studio.addConstraint", new JsonObject { ["kind"] = "equal", ["refs"] = new JsonArray(R(pl, "vertex:0"), R(pl, "vertex:1"), R(pl, "vertex:2")), ["dir"] = J(1, 0) });
        f.Run("drafting.transform", new JsonObject { ["ids"] = new JsonArray(pl), ["op"] = "rotate", ["center"] = J(0, 0), ["angle"] = 90 });
        var c = All(f, plan).Single();
        var dir = Args.TryPoint(c["dir"])!.Value;
        Assert.True(Math.Abs(dir.X) < 1e-9 && Math.Abs(dir.Y - 1) < 1e-9, $"dir ({dir.X}, {dir.Y})");
    }

    [Fact]
    public void A_spacing_takes_a_direction_only_on_three_points()
    {
        var f = F();
        var plan = Plan(f);
        var a = Draw(f, plan, LineShape(0, 0, 2, 0));
        var b = Draw(f, plan, LineShape(0, 1, 1, 1));
        Assert.Throws<CommandException>(() => f.Run("studio.addConstraint", new JsonObject { ["kind"] = "equal", ["refs"] = new JsonArray(R(a), R(b)), ["dir"] = J(1, 0) }));
    }
}
