using System.Diagnostics;
using System.Text.Json.Nodes;
using Lapin.Architecture;
using Lapin.Drafting;
using Lapin.Drawing;
using Lapin.Drawing.Views;
using Lapin.Geometry;
using Lapin.Model;
using Lapin.Platform;
using Lapin.Structure;

namespace Lapin.Engine.Tests;

/// <summary>
/// Forum topic 516, in-app reports #314–316 (decision 3485): Trim/Extend carried a wall to a partition a few millionths of a degree
/// off parallel to it, some 31,000 km away, and the plan holding it never came. The tools that work out by themselves where an
/// end goes (Trim/Extend elements, Extend wall, Join walls carried on, a fillet of walls, Align) refuse a nearly parallel
/// boundary and anything past <see cref="EndReach.MaxCarry"/> (50 m), the model unchanged; drawing a wall is not limited, and a
/// plan holding a very long wall is drawn.
/// </summary>
public sealed class EndReachTests
{
    static Fixture F() => new(new ArchitectureModule(), new StructureModule(), new DraftingModule());
    static JsonArray P(double x, double y) => new(x, y);
    static Vec2 S(Fixture f, string id) => Joins.Start(f.Model.Get(id)!);
    static Vec2 E(Fixture f, string id) => Joins.End(f.Model.Get(id)!);

    [Fact]
    public void A_wall_brought_to_a_nearly_parallel_partition_is_refused_and_left_as_it_was()
    {
        // The walls of the reported project ("Test Lapin"): the top wall along y = 3.61237 from x = 8 to -2, and a partition below
        // it that rises 0.17 µm over its 3.05 m. Extend took the top wall's start to x = 30,994,632 m.
        var f = F();
        var top = f.Wall(8, 3.61237, -2, 3.61237);
        var partition = f.Wall(4.950001927287119, 1.8973699909922292, 8.000004432, 1.8973701597554846);
        var revision = f.Model.Revision;

        var e = Assert.Throws<CommandException>(() => f.Run("element.trimExtend", new JsonObject { ["id"] = top, ["at"] = P(3, 3.61237), ["boundary"] = partition }));
        Assert.Contains("nearly parallel", e.Message);
        Assert.Contains("km past its end", e.Message);
        Assert.Equal(revision, f.Model.Revision);
        Assert.Equal(8, S(f, top).X, 9);
        Assert.Equal(-2, E(f, top).X, 9);

        // The same partition picked to go to the top wall: they never meet as they run, so nothing moves either.
        Assert.Throws<CommandException>(() => f.Run("element.trimExtend", new JsonObject { ["id"] = partition, ["at"] = P(6, 1.9), ["boundary"] = top }));
        Assert.Equal(revision, f.Model.Revision);
    }

    [Fact]
    public void An_end_is_carried_on_up_to_50_m_and_refused_past_it_with_the_distance_said()
    {
        var f = F();
        var w = f.Wall(0, 0, 5, 0);
        // A line square to it 60 m past its end: refused, the limit and the distance said.
        var e = Assert.Throws<CommandException>(() => f.Run("element.trimExtend", new JsonObject { ["id"] = w, ["at"] = P(1, 0), ["line"] = new JsonArray(P(65, -1), P(65, 1)) }));
        Assert.Contains("60 m", e.Message);
        Assert.Contains($"{EndReach.MaxCarry:0} m", e.Message);
        Assert.Equal(5, E(f, w).X, 9);

        // 45 m past its end, at 30° off square: carried on, one undo step.
        var c = Math.Cos(Math.PI / 3);
        f.Run("element.trimExtend", new JsonObject { ["id"] = w, ["at"] = P(1, 0), ["line"] = new JsonArray(P(50 - c, -Math.Sin(Math.PI / 3)), P(50 + c, Math.Sin(Math.PI / 3))) });
        Assert.Equal(50, E(f, w).X, 6);
        f.Session.Undo();
        Assert.Equal(5, E(f, w).X, 9);

        // Trimmed back by more than 50 m is no carrying on: a long wall cut short is allowed.
        var longWall = f.Wall(0, 10, 200, 10);
        f.Run("element.trimExtend", new JsonObject { ["id"] = longWall, ["at"] = P(1, 10), ["line"] = new JsonArray(P(20, 0), P(20, 20)) });
        Assert.Equal(20, E(f, longWall).X, 6);
    }

    [Fact]
    public void A_railing_along_a_polyline_takes_the_same_limits()
    {
        var f = F();
        var r = (string)f.Run("architecture.addRailing", new JsonObject { ["storeyId"] = f.Storey, ["points"] = new JsonArray(P(0, 0), P(4, 0), P(4, 3)) })!["id"]!;
        var e = Assert.Throws<CommandException>(() => f.Run("element.trimExtend", new JsonObject { ["id"] = r, ["at"] = P(4, 2), ["line"] = new JsonArray(P(-10, 80), P(10, 80)) }));
        Assert.Contains("77 m", e.Message);
        Assert.Contains("nearly parallel", Assert.Throws<CommandException>(() => f.Run("element.trimExtend", new JsonObject { ["id"] = r, ["at"] = P(4, 2), ["line"] = new JsonArray(P(3.999, 0.5), P(4.001, 2.5)) })).Message);
        f.Run("element.trimExtend", new JsonObject { ["id"] = r, ["at"] = P(4, 2), ["line"] = new JsonArray(P(-10, 20), P(10, 20)) });
        Assert.Equal(20, Lapin.Architecture.Stairs.Railings.Points(f.Model.Get(r)!)[^1].Y, 6);
    }

    [Fact]
    public void Extend_wall_join_walls_fillet_and_align_keep_to_the_limit()
    {
        var f = F();
        var w = f.Wall(0, 0, 5, 0);
        var far = f.Wall(70, -3, 70, 3);
        // Extend wall: the nearest wall ahead lies 65 m on.
        var e = Assert.Throws<CommandException>(() => f.Run("architecture.extendWall", new JsonObject { ["id"] = w, ["at"] = P(4, 0) }));
        Assert.Contains("65 m", e.Message);
        // Join walls carried on to where their axes meet: the same.
        Assert.Throws<CommandException>(() => f.Run("architecture.joinWalls", new JsonObject { ["a"] = w, ["b"] = far, ["extend"] = true }));
        // A sharp fillet (radius 0) of the two: the same.
        Assert.Throws<CommandException>(() => f.Run("architecture.filletWalls", new JsonObject { ["a"] = w, ["b"] = far, ["radius"] = 0 }));
        Assert.Equal(5, E(f, w).X, 9);

        // A wall nearly parallel to it is no boundary for Extend wall; a nearer one square to it is.
        var g = F();
        var a = g.Wall(0, 0, 5, 0);
        g.Wall(0, 1, 10, 1.001);
        g.Wall(20, -3, 20, 3);
        g.Run("architecture.extendWall", new JsonObject { ["id"] = a, ["at"] = P(4, 0) });
        Assert.Equal(20, E(g, a).X, 6);
        // A fillet of nearly parallel walls is refused.
        var b = g.Wall(0, 5, 5, 5);
        var c = g.Wall(6, 5.5, 11, 5.52);
        Assert.Contains("nearly parallel", Assert.Throws<CommandException>(() => g.Run("architecture.filletWalls", new JsonObject { ["a"] = b, ["b"] = c, ["radius"] = 0 })).Message);

        // Align: a wall moved 80 m to a reference is refused; 30 m is done.
        var h = F();
        var moved = h.Wall(80, 0, 80, 5);
        var reason = Assert.Throws<CommandException>(() => h.Run("element.align", new JsonObject { ["ids"] = new JsonArray(moved), ["reference"] = new JsonArray(P(0, 0), P(0, 5)), ["line"] = new JsonArray(P(80, 0), P(80, 5)) }));
        Assert.Contains("80 m", reason.Message);
        h.Run("element.align", new JsonObject { ["ids"] = new JsonArray(moved), ["reference"] = new JsonArray(P(50, 0), P(50, 5)), ["line"] = new JsonArray(P(80, 0), P(80, 5)) });
        Assert.Equal(50, S(h, moved).X, 6);
    }

    [Fact]
    public void A_wall_drawn_by_hand_is_not_limited_and_a_plan_holding_a_very_long_one_is_drawn()
    {
        var f = F();
        // As the reported project holds it: 31,000 km along y = 3.61, joined to the house's walls.
        var w = f.Wall(30994632.9490489, 3.61237, -2, 3.61237);
        f.Wall(-2, 3.61237, -2, 0);
        f.Wall(4.95, 3.61237, 4.95, 1.9);
        Assert.Equal(30994634.9490489, (E(f, w) - S(f, w)).Length, 3);
        var plan = (string)f.Run("view.create", new JsonObject { ["kind"] = "plan", ["storeyId"] = f.Storey })!["id"]!;
        var clock = Stopwatch.StartNew();
        Assert.NotNull(f.Session.Query("view.drawing", new JsonObject { ["id"] = plan }));
        // It never came before (cells walked along 31,000 km of cut lines); a generous bound for a loaded machine.
        Assert.True(clock.Elapsed < TimeSpan.FromSeconds(60), $"{clock.Elapsed}");
    }

    [Fact]
    public void A_cut_line_thousands_of_km_long_is_split_at_the_corners_on_it_without_walking_its_cells()
    {
        var line = new DLine(new Vec2(-3e7, 0), new Vec2(3e7, 0), LineRole.Cut, "w", IfcClass.Wall);
        var square = new DPolygon([[new Vec2(1, 0), new Vec2(2, 0), new Vec2(2, -1), new Vec2(1, -1)]], "x", IfcClass.Wall, null, null);
        var clock = Stopwatch.StartNew();
        var split = Generator.SplitAtCorners([line], [square]);
        Assert.True(clock.Elapsed < TimeSpan.FromSeconds(5), $"{clock.Elapsed}");
        Assert.Equal(3, split.Count);
        Assert.Equal(1, split[0].B.X, 6);
        Assert.Equal(2, split[1].B.X, 6);
    }
}
