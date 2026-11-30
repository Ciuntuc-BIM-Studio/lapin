using System.Text.Json.Nodes;
using Lapin.Architecture;
using Lapin.Drawing.Views;
using Lapin.Geometry;
using Lapin.Model;
using Lapin.Platform;

namespace Lapin.Engine.Tests;

/// <summary>
/// Where a room's floor finish hatch starts in plan (report #183): the room's own <c>hatchOrigin</c>, [x, y] metres in the
/// model's plan directions from the lowest left corner of its outline's bounds, so the tiles start at a corner the user picks
/// and move with the room. Without one, the hatch lies as before (from the model's origin). The same grip queries as the
/// other elements' origins (decision 679) place it, a plan turned on screen included; <c>roomHatchOriginAtCorner</c> puts it
/// on the room's lowest left corner as a view shows it.
/// </summary>
public sealed class RoomFinishHatchOriginTests
{
    const double Inside = 0.125 + 0.015;

    static (Fixture F, string Room, string Plan) Bathroom()
    {
        var f = new Fixture();
        foreach (var ((x1, y1), (x2, y2)) in new[] { ((0.0, 0.0), (5.0, 0.0)), ((5.0, 0.0), (5.0, 4.0)), ((5.0, 4.0), (0.0, 4.0)), ((0.0, 4.0), (0.0, 0.0)) })
            f.Wall(x1, y1, x2, y2);
        var room = (string)f.Run("architecture.addRoom", new JsonObject { ["storeyId"] = f.Storey, ["x"] = 2.5, ["y"] = 2 })!["id"]!;
        var bathroom = (string)f.Run("architecture.roomFinishTypeFromLibrary", new JsonObject { ["name"] = "Bathroom" })!["id"]!;
        f.Run("architecture.applyRoomFinish", new JsonObject { ["roomId"] = room, ["typeId"] = bathroom });
        var plan = (string)f.Run("view.create", new JsonObject { ["kind"] = "plan", ["storeyId"] = f.Storey })!["id"]!;
        return (f, room, plan);
    }

    static List<(Vec2 A, Vec2 B)> Hatch(Fixture f, string plan) =>
        Views.Render(f.Session.Reader, Views.Find(f.Model, plan)!).Pens.Where(p => p.Layer == Rooms.FinishLayer).SelectMany(p => p.Segments).ToList();

    static void SetOrigin(Fixture f, string room, JsonNode? origin) =>
        f.Run("element.setHatchOrigin", new JsonObject { ["id"] = room, ["origin"] = origin });

    /// <summary>The grid's lines across (y of the horizontal ones) and along (x of the vertical ones), and its spacing.</summary>
    static (List<double> Ys, List<double> Xs, double Step) Grid(List<(Vec2 A, Vec2 B)> hatch)
    {
        var ys = hatch.Where(s => Math.Abs(s.A.Y - s.B.Y) < 1e-9).Select(s => s.A.Y).Distinct().Order().ToList();
        var xs = hatch.Where(s => Math.Abs(s.A.X - s.B.X) < 1e-9).Select(s => s.A.X).Distinct().Order().ToList();
        var step = ys.Zip(ys.Skip(1), (a, b) => b - a).Where(d => d > 1e-6).Min();
        return (ys, xs, step);
    }

    static bool On(double v, double from, double step) { var k = (v - from) / step; return Math.Abs(k - Math.Round(k)) < 1e-6; }

    [Fact]
    public void A_rooms_hatch_origin_starts_its_floor_tiles_there_and_cleared_the_hatch_is_as_before()
    {
        var (f, room, plan) = Bathroom();
        var before = Hatch(f, plan);
        var (_, _, step) = Grid(before);
        Assert.NotEmpty(before);

        // At the room's lowest left corner (the plaster's face): a whole tile there, in both directions.
        SetOrigin(f, room, new JsonArray(0, 0));
        var (ys, xs, _) = Grid(Hatch(f, plan));
        Assert.All(ys, y => Assert.True(On(y, Inside, step), $"y {y} is not on the grid from {Inside}"));
        Assert.All(xs, x => Assert.True(On(x, Inside, step), $"x {x} is not on the grid from {Inside}"));

        // 5 cm along, 10 cm up from it.
        SetOrigin(f, room, new JsonArray(0.05, 0.1));
        (ys, xs, _) = Grid(Hatch(f, plan));
        Assert.All(ys, y => Assert.True(On(y, Inside + 0.1, step)));
        Assert.All(xs, x => Assert.True(On(x, Inside + 0.05, step)));

        // It moves with the room: the west wall 1 m out, the corner with it.
        var west = f.Model.OfClass(IfcClass.Wall).Single(w => Args.PointOf(w.Attrs["start"]) == new Vec2(0, 4));
        f.Run("architecture.updateWall", new JsonObject { ["id"] = west.Id, ["x1"] = -1, ["x2"] = -1 });
        (_, xs, _) = Grid(Hatch(f, plan));
        Assert.All(xs, x => Assert.True(On(x, -1 + Inside + 0.05, step)));
        f.Run("architecture.updateWall", new JsonObject { ["id"] = west.Id, ["x1"] = 0, ["x2"] = 0 });

        // Cleared: the very same lines as before.
        SetOrigin(f, room, null);
        Assert.Equal(before, Hatch(f, plan));
    }

    [Fact]
    public void Its_grip_stands_at_the_origin_in_plan_a_turned_plan_too_and_a_drop_sets_it()
    {
        var (f, room, plan) = Bathroom();
        var none = f.Session.Query("element.hatchOriginPoint", new JsonObject { ["id"] = room, ["view"] = plan })!;
        Assert.Equal([Inside, Inside], none["point"]!.AsArray().Select(n => Math.Round((double)n!, 9)));
        Assert.False((bool)none["own"]!);

        // A plan turned on screen (decision 526) draws in model coordinates: the grip and the drop read the same point.
        f.Run("view.setOrientation", new JsonObject { ["id"] = plan, ["angle"] = 30 });
        var at = f.Session.Query("element.hatchOriginAt", new JsonObject { ["id"] = room, ["view"] = plan, ["point"] = new JsonArray(1, 0.5) })!;
        Assert.Equal([1 - Inside, 0.5 - Inside], at["origin"]!.AsArray().Select(n => Math.Round((double)n!, 6)));
        SetOrigin(f, room, at["origin"]!.DeepClone());
        var p = f.Session.Query("element.hatchOriginPoint", new JsonObject { ["id"] = room, ["view"] = plan })!;
        Assert.Equal([1.0, 0.5], p["point"]!.AsArray().Select(n => Math.Round((double)n!, 6)));
        var (ys, xs, step) = Grid(Hatch(f, plan));
        Assert.All(ys, y => Assert.True(On(y, 0.5, step)));
        Assert.All(xs, x => Assert.True(On(x, 1, step)));
    }

    [Fact]
    public void At_the_corner_puts_it_on_the_rooms_lowest_left_corner_as_the_view_shows_it_one_undo_step()
    {
        var f = new Fixture();
        // A 4 × 3 room drawn turned 30°: its corners a, b, c, d anticlockwise from (0, 0).
        var (cs, sn) = (Math.Cos(Math.PI / 6), Math.Sin(Math.PI / 6));
        Vec2 P(double u, double v) => new(u * cs - v * sn, u * sn + v * cs);
        var corners = new[] { P(0, 0), P(4, 0), P(4, 3), P(0, 3) };
        var room = (string)f.Run("architecture.addRoom", new JsonObject
        {
            ["storeyId"] = f.Storey, ["points"] = new JsonArray(corners.Select(c => (JsonNode)new JsonArray(c.X, c.Y)).ToArray()),
        })!["id"]!;
        var min = new Vec2(corners.Min(c => c.X), corners.Min(c => c.Y));
        Vec2 Origin() => Args.PointOf(f.Model.Get(room)!.Attrs[HatchOrigins.Key]);

        // North up: the corner nearest the bounds' lowest left, a.
        f.Run("architecture.roomHatchOriginAtCorner", new JsonObject { ["id"] = room });
        Assert.True((Origin() - (corners[0] - min)).Length < 1e-6, $"{Origin()}");

        // A plan showing 120° to the right: b is its lowest left corner on screen.
        var plan = (string)f.Run("view.create", new JsonObject { ["kind"] = "plan", ["storeyId"] = f.Storey, ["orientation"] = new JsonObject { ["angle"] = 120 } })!["id"]!;
        f.Run("architecture.roomHatchOriginAtCorner", new JsonObject { ["id"] = room, ["view"] = plan });
        Assert.True((Origin() - (corners[1] - min)).Length < 1e-6, $"{Origin()}");
        f.Session.Undo();
        Assert.True((Origin() - (corners[0] - min)).Length < 1e-6);

        Assert.Throws<CommandException>(() => f.Run("architecture.roomHatchOriginAtCorner", new JsonObject { ["id"] = f.Storey }));
    }
}
