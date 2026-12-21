using System.Text.Json.Nodes;
using Lapin.Architecture;
using Lapin.Drafting;
using Lapin.Geometry;
using Lapin.Model;
using Lapin.Platform;

namespace Lapin.Engine.Tests;

/// <summary>
/// In-app report #375: a dimension to a wall's end face followed the wall while its end was dragged a little or the wall
/// turned slightly, and was lost (red, its value stale) past about 60 cm: the face's point was kept from the wall's start, so
/// a longer or shorter wall left it where the old end was, beyond the reach the face is looked for in. A point on an end face
/// is now kept from that end, so it follows the end however far it is dragged and however much the wall turns.
/// </summary>
public class DimensionWallEndTests
{
    static Fixture F() => new(new ArchitectureModule(), new DraftingModule());
    static string Plan(Fixture f) => "plan:" + f.Storey;
    static JsonObject Info(Fixture f, string dim) => (JsonObject)f.Session.Query("drafting.dimension", new JsonObject { ["id"] = dim })!;
    static Vec2 Pt(Fixture f, string dim, int i) => Args.PointOf(Info(f, dim)["points"]![i]);
    static void Near(Vec2 want, Vec2 got, string what) => Assert.True((want - got).Length < 1e-6, $"{what}: want {want}, got {got}");

    static void Ends(Fixture f, string wall, double x1, double y1, double x2, double y2) =>
        f.Run("architecture.updateWall", new JsonObject { ["id"] = wall, ["x1"] = x1, ["y1"] = y1, ["x2"] = x2, ["y2"] = y2 });

    [Fact]
    public void A_dimension_to_a_wall_s_end_faces_follows_its_ends_dragged_far_and_the_wall_turned_far()
    {
        var f = F();
        var wall = f.Wall(0, 0, 5, 0);
        var dim = (string)f.Run("drafting.addDimension", new JsonObject { ["viewId"] = Plan(f), ["a"] = new JsonArray(0, 0), ["b"] = new JsonArray(5, 0), ["at"] = new JsonArray(2.5, 1.5) })!["id"]!;
        var holds = Info(f, dim)["holds"]!.AsArray();
        Assert.Equal("edge", (string?)holds[0]);
        Assert.Equal("edge", (string?)holds[1]);

        // A little first (worked before), then far: its end dragged out by 3 m, then back in by 3.5 m.
        foreach (var (x2, y2) in new[] { (5.2, 0.0), (8.0, 0.0), (4.5, 0.0), (4.5, 3.0), (-1.0, 4.0), (0.0, -6.0) })
        {
            Ends(f, wall, 0, 0, x2, y2);
            Assert.False(Info(f, dim)["orphan"]!.GetValue<bool>(), $"end at ({x2}, {y2}): not lost");
            Near(new Vec2(0, 0), Pt(f, dim, 0), $"end at ({x2}, {y2}), the start's point");
            Near(new Vec2(x2, y2), Pt(f, dim, 1), $"end at ({x2}, {y2}), the end's point");
            Assert.Equal(Math.Sqrt(x2 * x2 + y2 * y2), Info(f, dim)["values"]![0]!.GetValue<double>(), 6);
        }

        // Its start dragged far too, and the whole wall moved.
        Ends(f, wall, -4, 2, 0, -6);
        Near(new Vec2(-4, 2), Pt(f, dim, 0), "start dragged, the start's point");
        Near(new Vec2(0, -6), Pt(f, dim, 1), "start dragged, the end's point");
        f.Run("element.transform", new JsonObject { ["ids"] = new JsonArray(wall), ["op"] = "move", ["by"] = new JsonArray(10, 10) });
        Near(new Vec2(6, 12), Pt(f, dim, 0), "moved, the start's point");
        Near(new Vec2(10, 4), Pt(f, dim, 1), "moved, the end's point");
        Assert.False(Info(f, dim)["orphan"]!.GetValue<bool>());
    }

    [Fact]
    public void A_dimension_whose_wall_is_gone_says_it_lost_its_element()
    {
        var f = F();
        var wall = f.Wall(0, 0, 5, 0);
        var dim = (string)f.Run("drafting.addDimension", new JsonObject { ["viewId"] = Plan(f), ["a"] = new JsonArray(0, 0), ["b"] = new JsonArray(5, 0), ["at"] = new JsonArray(2.5, 1.5) })!["id"]!;
        f.Run("element.delete", new JsonObject { ["ids"] = new JsonArray(wall) });
        Assert.True(Info(f, dim)["orphan"]!.GetValue<bool>());
    }
}
