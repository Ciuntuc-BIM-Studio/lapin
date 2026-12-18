using System.Text.Json.Nodes;
using Lapin.Architecture;
using Lapin.Geometry;
using Lapin.Model;
using Lapin.Platform;
using Lapin.Structure;

namespace Lapin.Engine.Tests;

/// <summary>
/// The forum chat of 05.12.2026 (decision 1180): a wall (or a beam) moved square to itself by typing its temporary dimension
/// moves as dragging it does, by element.transform's move: the walls joined to it stretch with it, their ends staying on its
/// axis, and the joins stay; one undo step. (The temporary dimension used to send architecture.updateWall with its ends
/// detached, which left the neighbours where they were and dropped the joins.)
/// </summary>
public sealed class TempDimMoveJoinTests
{
    static Fixture F() => new(new ArchitectureModule(), new StructureModule());

    // What the temporary dimension sends across: the wall's displacement square to itself.
    static void MoveAcross(Fixture f, string id, double dx, double dy) =>
        f.Run("element.transform", new JsonObject { ["ids"] = new JsonArray(id), ["op"] = "move", ["by"] = new JsonArray(dx, dy) });

    static string? Kind(Fixture f, string a, string b) => (string?)Joins.Between(f.Model, a, b)?.Attrs?["kind"];
    static (Vec2, Vec2) Ends(Fixture f, string id) => (Walls.Start(f.Model.Get(id)!), Walls.End(f.Model.Get(id)!));
    static void Near(Vec2 want, Vec2 got) { Assert.Equal(want.X, got.X, 6); Assert.Equal(want.Y, got.Y, 6); }

    [Fact]
    public void An_L_corner_moved_500_by_its_temporary_dimension_keeps_its_join_and_the_other_wall_follows()
    {
        var f = F();
        var a = f.Wall(0, 0, 5, 0);
        var b = f.Wall(5, 0, 5, 4);
        Assert.Equal("L", Kind(f, a, b));
        // a moved 500 north (its dimension to a wall beyond typed 500 less).
        MoveAcross(f, a, 0, 0.5);
        var (a0, a1) = Ends(f, a);
        Near(new Vec2(0, 0.5), a0);
        Near(new Vec2(5, 0.5), a1);
        // b's joined end came with it: 500 shorter, its far end where it was.
        var (b0, b1) = Ends(f, b);
        Near(new Vec2(5, 0.5), b0);
        Near(new Vec2(5, 4), b1);
        Assert.Equal("L", Kind(f, a, b));

        f.Session.Undo();
        Near(new Vec2(0, 0), Ends(f, a).Item1);
        Near(new Vec2(5, 0), Ends(f, b).Item1);
        Assert.Equal("L", Kind(f, a, b));
    }

    [Fact]
    public void A_T_moved_500_by_its_temporary_dimension_keeps_its_join_from_either_wall()
    {
        var f = F();
        var a = f.Wall(0, 0, 6, 0);
        var b = f.Wall(3, 0, 3, 4);
        Assert.Equal("T", Kind(f, a, b));
        // The wall b stands on moved 500 south: b's end on its axis goes with it, b 500 longer.
        MoveAcross(f, a, 0, -0.5);
        var (b0, b1) = Ends(f, b);
        Near(new Vec2(3, -0.5), b0);
        Near(new Vec2(3, 4), b1);
        Assert.Equal("T", Kind(f, a, b));
        f.Session.Undo();
        Near(new Vec2(3, 0), Ends(f, b).Item1);
        Near(new Vec2(0, 0), Ends(f, a).Item1);
        Assert.Equal("T", Kind(f, a, b));

        // The stem moved 500 east along a: it still stands on a, a unchanged.
        MoveAcross(f, b, 0.5, 0);
        var (s0, s1) = Ends(f, b);
        Near(new Vec2(3.5, 0), s0);
        Near(new Vec2(3.5, 4), s1);
        Near(new Vec2(0, 0), Ends(f, a).Item1);
        Near(new Vec2(6, 0), Ends(f, a).Item2);
        Assert.Equal("T", Kind(f, a, b));
        f.Session.Undo();
        Near(new Vec2(3, 0), Ends(f, b).Item1);
    }

    [Fact]
    public void A_wall_moved_by_its_temporary_dimension_keeps_its_door()
    {
        var f = F();
        var a = f.Wall(0, 0, 6, 0);
        var b = f.Wall(6, 0, 6, 4);
        var door = (string)f.Run("architecture.addDoor", new JsonObject { ["wallId"] = a, ["along"] = 2 })!["id"]!;
        MoveAcross(f, a, 0, 0.5);
        Assert.NotNull(f.Model.Get(door));
        var o = Openings.PlacedOn(f.Model, a).Single();
        Assert.Equal(2, o.Along, 6);
        Assert.Equal("L", Kind(f, a, b));
    }

    [Fact]
    public void A_beam_moved_by_its_temporary_dimension_keeps_its_corner()
    {
        var f = F();
        string Beam(double x1, double y1, double x2, double y2) =>
            (string)f.Run("structure.addBeam", new JsonObject { ["storeyId"] = f.Storey, ["x1"] = x1, ["y1"] = y1, ["x2"] = x2, ["y2"] = y2 })!["id"]!;
        var a = Beam(0, 0, 5, 0);
        var b = Beam(5, 0, 5, 4);
        Assert.NotNull(Joins.Between(f.Model, a, b));
        MoveAcross(f, a, 0, 0.5);
        Near(new Vec2(5, 0.5), Joins.Start(f.Model.Get(b)!));
        Near(new Vec2(5, 4), Joins.End(f.Model.Get(b)!));
        Assert.NotNull(Joins.Between(f.Model, a, b));
    }

    [Fact]
    public void A_leaning_T_wall_moved_along_its_host_by_its_dimension_to_the_hosts_free_end_keeps_its_join()
    {
        // Forum topic 509, post 4: the stem's dimension to the host's free end, typed, moves the stem along the host.
        var f = F();
        var a = f.Wall(0, 0, 6, 0);
        var b = f.Wall(2, 0, 4, 2);
        Assert.Equal("T", Kind(f, a, b));
        MoveAcross(f, b, 0.5, 0);
        var (s0, s1) = Ends(f, b);
        Near(new Vec2(2.5, 0), s0);
        Near(new Vec2(4.5, 2), s1);
        Near(new Vec2(0, 0), Ends(f, a).Item1);
        Near(new Vec2(6, 0), Ends(f, a).Item2);
        Assert.Equal("T", Kind(f, a, b));
        f.Session.Undo();
        Near(new Vec2(2, 0), Ends(f, b).Item1);
        Assert.Equal("T", Kind(f, a, b));
    }
}
