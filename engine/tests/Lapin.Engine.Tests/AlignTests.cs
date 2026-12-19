using System.Text.Json.Nodes;
using Lapin.Architecture;
using Lapin.Civil;
using Lapin.Drafting;
using Lapin.Model;
using Lapin.Platform;
using Lapin.Structure;

namespace Lapin.Engine.Tests;

/// <summary>
/// Align (forum topics 109, 170, 171; Revit's Align): an element moved square to a reference line until the line picked on it
/// lies on the reference, by element.transform's move; one undo step; refused when the lines are not parallel; with the lock
/// on a grid axis or a reference plane, linked to it and following it.
/// </summary>
public class AlignTests
{
    static Fixture F() => new(new ArchitectureModule(), new StructureModule(), new DraftingModule(), new CivilModule());
    static JsonArray J(double x, double y) => new(x, y);
    static JsonArray L(double x1, double y1, double x2, double y2) => new(J(x1, y1), J(x2, y2));
    static Lapin.Geometry.Vec2 P(Fixture f, string id, string key) => Args.PointOf(f.Model.Get(id)!.Attrs[key]);

    static JsonNode? Align(Fixture f, string id, JsonArray reference, JsonArray line, string? referenceId = null, bool locked = false)
    {
        var a = new JsonObject { ["ids"] = new JsonArray(id), ["reference"] = reference, ["line"] = line };
        if (referenceId != null) a["referenceId"] = referenceId;
        if (locked) a["lock"] = true;
        return f.Run("element.align", a);
    }

    [Fact]
    public void A_walls_face_aligned_to_another_walls_face_moves_the_whole_wall_in_one_undo_step()
    {
        var f = F();
        f.Wall(0, 0, 0, 6);          // the reference wall, along y at x = 0
        var w = f.Wall(3, 1, 3, 4);  // a parallel wall to bring over
        // Its face at x = 3.1 (wherever its thickness puts it: the picked line), onto the reference wall's face at x = 0.15.
        Align(f, w, L(0.15, 0, 0.15, 6), L(3.1, 1, 3.1, 4));
        Assert.Equal(3 - 2.95, P(f, w, "start").X, 9);
        Assert.Equal(3 - 2.95, P(f, w, "end").X, 9);
        // Only across the reference: along it, nothing moves.
        Assert.Equal(1, P(f, w, "start").Y, 9);
        Assert.Equal(4, P(f, w, "end").Y, 9);
        f.Session.Undo();
        Assert.Equal(3, P(f, w, "start").X, 9);
    }

    [Fact]
    public void A_wall_aligned_onto_a_grid_axis_by_its_axis_and_locked_follows_the_axis()
    {
        var f = F();
        var grid = (string)f.Run("drafting.addAxis", new JsonObject { ["tag"] = "A", ["x1"] = 2, ["y1"] = -1, ["x2"] = 2, ["y2"] = 10 })!["gridId"]!;
        var w = f.Wall(5, 0, 5, 4);
        var r = Align(f, w, L(2, -1, 2, 10), L(5, 0, 5, 4), $"{grid}#A", locked: true)!;
        Assert.Equal(2, P(f, w, "start").X, 9);
        Assert.Equal("axis", (string?)r["locked"]!["kind"]);
        Assert.True(Pins.Is(f.Model.Get(w)));
        // The axis moves: the wall goes with it.
        f.Run("drafting.updateAxis", new JsonObject { ["gridId"] = grid, ["tag"] = "A", ["x1"] = 3, ["y1"] = -1, ["x2"] = 3, ["y2"] = 10 });
        Assert.Equal(3, P(f, w, "start").X, 9);
        Assert.Equal(3, P(f, w, "end").X, 9);
    }

    [Fact]
    public void A_column_aligned_by_its_face_to_a_slanted_drafted_line()
    {
        var f = F();
        var col = (string)f.Run("structure.addColumn", new JsonObject { ["storeyId"] = f.Storey, ["x"] = 0, ["y"] = 0 })!["id"]!;
        // The reference: the line y = x + 4 (45°); the column's face picked along the same direction through (0.2, 0).
        Align(f, col, L(0, 4, 1, 5), L(0.2, 0, 1.2, 1));
        // The face moves onto the line square to it: by n·(ref − face) with n = (−1, 1)/√2, i.e. (−2.1, 2.1).
        var at = P(f, col, "at");
        Assert.Equal(-2.1, at.X, 9);
        Assert.Equal(2.1, at.Y, 9);
    }

    [Fact]
    public void A_drafted_line_aligned_to_a_wall_axis()
    {
        var f = F();
        var plan = (string)f.Run("view.create", new JsonObject { ["kind"] = "plan", ["storeyId"] = f.Storey })!["id"]!;
        var line = (string)f.Run("drafting.draw", new JsonObject { ["viewId"] = plan, ["shape"] = new JsonObject { ["type"] = "line", ["a"] = J(0, 2), ["b"] = J(3, 2) } })!["ids"]![0]!;
        var w = f.Wall(-1, 5, 6, 5);
        Align(f, line, L(-1, 5, 6, 5), L(0, 2, 3, 2), w);
        var s = f.Model.Get(line)!.Attrs["shape"]!;
        Assert.Equal(5, (double)s["a"]![1]!, 9);
        Assert.Equal(5, (double)s["b"]![1]!, 9);
        Assert.Equal(0, (double)s["a"]![0]!, 9);
        // The wall stays.
        Assert.Equal(5, P(f, w, "start").Y, 9);
    }

    [Fact]
    public void Lines_not_parallel_are_refused_and_nothing_moves()
    {
        var f = F();
        var w = f.Wall(3, 0, 3, 4);
        var ex = Assert.Throws<CommandException>(() => Align(f, w, L(0, 0, 10, 0), L(3, 0, 3, 4)));
        Assert.Contains("not parallel", ex.Message);
        Assert.Equal(3, P(f, w, "start").X, 9);
        // Half a degree off is still refused; a hair (1e-5 rad) is taken.
        Assert.Throws<CommandException>(() => Align(f, w, L(0, 0, Math.Sin(0.5 * Math.PI / 180), 1), L(3, 0, 3, 4)));
        Align(f, w, L(0, 0, 1e-5, 1), L(3, 0, 3, 4));
        Assert.Equal(0, P(f, w, "start").X, 4);
    }

    static JsonNode? AlignTurning(Fixture f, string id, JsonArray reference, JsonArray line, JsonArray? pivot = null)
    {
        var a = new JsonObject { ["ids"] = new JsonArray(id), ["reference"] = reference, ["line"] = line, ["rotate"] = true };
        if (pivot != null) a["pivot"] = pivot;
        return f.Run("element.align", a);
    }

    [Fact]
    public void With_rotate_a_wall_not_parallel_turns_about_the_point_picked_then_moves_onto_the_reference_in_one_undo_step()
    {
        var f = F();
        var w = f.Wall(2, 2, 4, 4);   // 45°
        var r = AlignTurning(f, w, L(0, 0, 10, 0), L(2, 2, 4, 4), J(3, 3))!;
        // Turned by the smaller angle (−45°) about (3, 3), then moved down onto y = 0.
        var (s, e) = (P(f, w, "start"), P(f, w, "end"));
        Assert.Equal(3 - Math.Sqrt(2), s.X, 9);
        Assert.Equal(3 + Math.Sqrt(2), e.X, 9);
        Assert.Equal(0, s.Y, 9);
        Assert.Equal(0, e.Y, 9);
        Assert.Equal(-45, (double)r["turned"]!, 9);
        f.Session.Undo();
        Assert.Equal(2, P(f, w, "start").X, 9);
        Assert.Equal(4, P(f, w, "end").Y, 9);
    }

    [Fact]
    public void With_rotate_the_turn_is_the_smaller_one_either_way_and_a_parallel_line_only_moves()
    {
        var f = F();
        // 100° from the reference's direction: turned by −10°, not by 80°, so the wall keeps its sense nearly.
        var a = Math.PI * 100 / 180;
        var w = f.Wall(0, 1, Math.Cos(a) * 4, 1 + Math.Sin(a) * 4);
        AlignTurning(f, w, L(0, 0, 0, 10), L(0, 1, Math.Cos(a) * 4, 1 + Math.Sin(a) * 4), J(0, 1));
        var (s, e) = (P(f, w, "start"), P(f, w, "end"));
        Assert.Equal(0, s.X, 9);
        Assert.Equal(0, e.X, 9);
        Assert.Equal(1, s.Y, 9);
        Assert.Equal(5, e.Y, 9);
        // Parallel already: no turn.
        var v = f.Wall(3, 0, 3, 4);
        var r = AlignTurning(f, v, L(0, 0, 0, 10), L(3, 0, 3, 4))!;
        Assert.Null(r["turned"]);
        Assert.Equal(0, P(f, v, "start").X, 9);
    }

    [Fact]
    public void With_rotate_a_drafted_line_turns_onto_a_wall_axis_about_its_middle_when_no_point_is_given()
    {
        var f = F();
        var plan = (string)f.Run("view.create", new JsonObject { ["kind"] = "plan", ["storeyId"] = f.Storey })!["id"]!;
        var line = (string)f.Run("drafting.draw", new JsonObject { ["viewId"] = plan, ["shape"] = new JsonObject { ["type"] = "line", ["a"] = J(0, 0), ["b"] = J(2, 2) } })!["ids"]![0]!;
        var w = f.Wall(-1, 5, 6, 5);
        AlignTurning(f, line, L(-1, 5, 6, 5), L(0, 0, 2, 2));
        var s = f.Model.Get(line)!.Attrs["shape"]!;
        Assert.Equal(5, (double)s["a"]![1]!, 9);
        Assert.Equal(5, (double)s["b"]![1]!, 9);
        Assert.Equal(1 - Math.Sqrt(2), (double)s["a"]![0]!, 9);
        Assert.Equal(1 + Math.Sqrt(2), (double)s["b"]![0]!, 9);
    }

    [Fact]
    public void With_rotate_a_door_in_its_wall_or_a_turn_in_a_section_is_refused()
    {
        var f = F();
        var w = f.Wall(0, 0, 6, 0);
        var door = (string)f.Run("architecture.addDoor", new JsonObject { ["wallId"] = w, ["x"] = 3, ["y"] = 0 })!["id"]!;
        var ex = Assert.Throws<CommandException>(() => AlignTurning(f, door, L(0, 2, 6, 3), L(2.5, 0, 3.5, 0)));
        Assert.Contains("turns with its wall", ex.Message);
        var v = f.Wall(3, 1, 4, 3);
        var a = new JsonObject
        {
            ["ids"] = new JsonArray(v), ["reference"] = L(0, 0, 10, 0), ["line"] = L(3, 1, 4, 3), ["rotate"] = true,
            ["frame"] = new JsonObject { ["origin"] = new JsonArray(0, 0, 0), ["right"] = new JsonArray(1, 0, 0), ["up"] = new JsonArray(0, 0, 1) },
        };
        Assert.Throws<CommandException>(() => f.Run("element.align", a));
        Assert.Equal(3, P(f, v, "start").X, 9);
    }

    [Fact]
    public void The_reference_itself_a_pinned_element_and_a_lock_without_an_axis_or_plane_are_refused()
    {
        var f = F();
        var a = f.Wall(0, 0, 0, 4);
        var b = f.Wall(3, 0, 3, 4);
        Assert.Throws<CommandException>(() => Align(f, a, L(0, 0, 0, 4), L(0.1, 0, 0.1, 4), a));
        var ex = Assert.Throws<CommandException>(() => Align(f, b, L(0, 0, 0, 4), L(3, 0, 3, 4), a, locked: true));
        Assert.Contains("grid axis or a reference plane", ex.Message);
        f.Run("element.pin", new JsonObject { ["ids"] = new JsonArray(b), ["pinned"] = true });
        Assert.Throws<CommandException>(() => Align(f, b, L(0, 0, 0, 4), L(3, 0, 3, 4)));
        Assert.Equal(3, P(f, b, "start").X, 9);
    }

    // The plane form (forum topic 421, item 4; decision 4040): two faces picked in 3D.
    static JsonObject Pl(double x, double y, double z, double nx, double ny, double nz) =>
        new() { ["point"] = new JsonArray(x, y, z), ["normal"] = new JsonArray(nx, ny, nz) };

    static JsonNode? AlignFaces(Fixture f, string id, JsonObject reference, JsonObject plane, bool rotate = false, string? referenceId = null)
    {
        var a = new JsonObject { ["ids"] = new JsonArray(id), ["referencePlane"] = reference, ["plane"] = plane };
        if (rotate) a["rotate"] = true;
        if (referenceId != null) a["referenceId"] = referenceId;
        return f.Run("element.align", a);
    }

    static List<Lapin.Geometry.Vec2> Points(Fixture f, string id, string key) => Args.StoredPoints(f.Model.Get(id)!.Attrs[key]);

    [Fact]
    public void In_3D_a_hardscapes_edge_face_aligned_onto_a_walls_face_moves_it_in_plan_in_one_undo_step()
    {
        var f = F();
        var w = f.Wall(0, -1, 0, 6);
        var h = (string)f.Run("civil.addHardscape", new JsonObject { ["points"] = new JsonArray(J(5, 0), J(8, 0), J(8, 3), J(5, 3)) })!["id"]!;
        // The hardscape's west edge face (x = 5, facing −x) onto the wall's east face (x = 0.15, facing +x): either sense aligns.
        var r = AlignFaces(f, h, Pl(0.15, 2, 1.2, 1, 0, 0), Pl(5, 1.5, 0.05, -1, 0, 0), referenceId: w)!;
        Assert.Equal(-4.85, (double)r["by"]![0]!, 9);
        Assert.Equal(0, (double)r["by"]![2]!, 9);
        var pts = Points(f, h, "contour");
        Assert.Equal(0.15, pts.Min(p => p.X), 9);
        Assert.Equal(3.15, pts.Max(p => p.X), 9);
        Assert.Equal(0, pts.Min(p => p.Y), 9);
        f.Session.Undo();
        Assert.Equal(5, Points(f, h, "contour").Min(p => p.X), 9);
    }

    [Fact]
    public void In_3D_a_slabs_top_aligned_onto_another_slabs_top_moves_it_up_in_one_undo_step()
    {
        var f = F();
        var a = (string)f.Run("architecture.addSlab", new JsonObject { ["storeyId"] = f.Storey, ["points"] = new JsonArray(J(0, 0), J(4, 0), J(4, 4), J(0, 4)) })!["id"]!;
        var b = (string)f.Run("architecture.addSlab", new JsonObject { ["storeyId"] = f.Storey, ["points"] = new JsonArray(J(5, 0), J(9, 0), J(9, 4), J(5, 4)), ["offset"] = -0.5 })!["id"]!;
        var before = Points(f, b, "contour");
        Assert.Equal(4, before.Count);
        var topA = Slabs.Top(f.Model, f.Model.Get(a)!);
        var topB = Slabs.Top(f.Model, f.Model.Get(b)!);
        Assert.Equal(-0.5, topB - topA, 9);
        var r = AlignFaces(f, b, Pl(2, 2, topA, 0, 0, 1), Pl(7, 2, topB, 0, 0, 1), referenceId: a)!;
        Assert.Equal(0.5, (double)r["by"]![2]!, 9);
        Assert.Equal(topA, Slabs.Top(f.Model, f.Model.Get(b)!), 9);
        // Up only: the outline stays where it was in plan.
        Assert.Equal(before, Points(f, b, "contour"));
        f.Session.Undo();
        Assert.Equal(topB, Slabs.Top(f.Model, f.Model.Get(b)!), 9);
    }

    [Fact]
    public void In_3D_faces_not_parallel_are_refused_then_with_rotate_an_upright_one_turns_about_the_point_picked()
    {
        var f = F();
        var w = f.Wall(2, 2, 4, 4);   // 45°: its face facing (−1, 1)/√2 through (3, 3)
        var s = Math.Sqrt(0.5);
        var ex = Assert.Throws<CommandException>(() => AlignFaces(f, w, Pl(0, 0, 0.5, 0, 1, 0), Pl(3, 3, 1, -s, s, 0)));
        Assert.Contains("not parallel", ex.Message);
        Assert.Equal(2, P(f, w, "start").X, 9);
        var r = AlignFaces(f, w, Pl(0, 0, 0.5, 0, 1, 0), Pl(3, 3, 1, -s, s, 0), rotate: true)!;
        Assert.Equal(-45, (double)r["turned"]!, 9);
        var (a, e) = (P(f, w, "start"), P(f, w, "end"));
        Assert.Equal(3 - Math.Sqrt(2), a.X, 9);
        Assert.Equal(3 + Math.Sqrt(2), e.X, 9);
        Assert.Equal(0, a.Y, 9);
        Assert.Equal(0, e.Y, 9);
        // One undo step for the turn and the move.
        f.Session.Undo();
        Assert.Equal(2, P(f, w, "start").X, 9);
        Assert.Equal(4, P(f, w, "end").Y, 9);
    }

    [Fact]
    public void In_3D_a_turn_out_of_the_upright_and_a_move_up_without_a_height_are_refused()
    {
        var f = F();
        var slab = (string)f.Run("architecture.addSlab", new JsonObject { ["storeyId"] = f.Storey, ["points"] = new JsonArray(J(0, 0), J(4, 0), J(4, 4), J(0, 4)) })!["id"]!;
        var w = f.Wall(6, 0, 6, 4);
        // The slab's top onto the wall's side: it would tip over.
        var ex = Assert.Throws<CommandException>(() => AlignFaces(f, slab, Pl(6.15, 2, 1, 1, 0, 0), Pl(2, 2, 0, 0, 0, 1), rotate: true));
        Assert.Contains("tip over", ex.Message);
        // A drafted line has no height of its own: moved up, it would not meet the face.
        var plan = (string)f.Run("view.create", new JsonObject { ["kind"] = "plan", ["storeyId"] = f.Storey })!["id"]!;
        var line = (string)f.Run("drafting.draw", new JsonObject { ["viewId"] = plan, ["shape"] = new JsonObject { ["type"] = "line", ["a"] = J(0, 2), ["b"] = J(3, 2) } })!["ids"]![0]!;
        Assert.Throws<CommandException>(() => AlignFaces(f, line, Pl(0, 0, 2, 0, 0, 1), Pl(1, 2, 0, 0, 0, 1)));
        Assert.Equal(2, (double)f.Model.Get(line)!.Attrs["shape"]!["a"]![1]!, 9);
        Assert.Equal(6, P(f, w, "start").X, 9);
    }
}
