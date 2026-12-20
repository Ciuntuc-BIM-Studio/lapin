using System.Text.Json.Nodes;
using Lapin.Architecture;
using Lapin.Geometry;
using Lapin.Model;
using Lapin.Platform;

namespace Lapin.Engine.Tests;

/// <summary>
/// The forum's topic 590 (decision 4120): a wall on the foundations storey (−1.50) going up past ±0.00 and a wall of the
/// ground storey meeting it did not join, so their layers did not clean up in plan. Walls sharing some height join whatever
/// storey each stands on; walls one above the other still do not (AutoJoinTests).
/// </summary>
public sealed class WallJoinLevelsTests
{
    static string WallOn(Fixture f, string storey, double x1, double y1, double x2, double y2, double height, double baseOffset = 0, string? type = null)
    {
        var a = new JsonObject { ["storeyId"] = storey, ["x1"] = x1, ["y1"] = y1, ["x2"] = x2, ["y2"] = y2, ["height"] = height, ["baseOffset"] = baseOffset };
        if (type != null) a["typeId"] = type;
        return (string)f.Run("architecture.addWall", a)!["id"]!;
    }

    static (Fixture F, string Ground, string Foundations) Storeys()
    {
        var f = new Fixture();
        var ground = f.Storey;
        var foundations = (string)f.Run("storey.create", new JsonObject { ["name"] = "Foundations", ["elevation"] = -1.5, ["height"] = 1.5 })!["id"]!;
        return (f, ground, foundations);
    }

    [Fact]
    public void A_foundation_wall_rising_past_the_ground_floor_joins_the_ground_floor_wall_it_meets()
    {
        var (f, ground, foundations) = Storeys();
        var t = f.Type("Insulated concrete", ("Mineral wool", 0.1, false), ("Concrete", 0.25, true));
        // The ground floor's wall, then the foundation wall drawn on to its end and down: a corner.
        var a = WallOn(f, ground, 0, 0, 5, 0, 3, type: t);
        var b = WallOn(f, foundations, 5, 0, 5, -4, 4.5, type: t);
        Assert.Equal("L", (string?)Joins.Between(f.Model, a, b)?.Attrs?["kind"]);
        // A foundation wall ending on the ground floor wall's run: a T, drawn either way round.
        var c = WallOn(f, foundations, 2.5, -4, 2.5, 0, 4.5, type: t);
        Assert.Equal("T", (string?)Joins.Between(f.Model, a, c)?.Attrs?["kind"]);
        var d = WallOn(f, foundations, 8, -4, 8, 0, 4.5, type: t);
        var e = WallOn(f, ground, 5, 0, 10, 0, 3, type: t);
        Assert.NotNull(Joins.Between(f.Model, e, d));
        // Drawn first on the lower storey, the upper wall meeting it by a base set lower (forum topic 590's second wall).
        var g = WallOn(f, foundations, 0, 6, 5, 6, 1.5);
        var h = WallOn(f, ground, 5, 6, 5, 10, 3, baseOffset: -0.6);
        Assert.Equal("L", (string?)Joins.Between(f.Model, g, h)?.Attrs?["kind"]);
    }

    [Fact]
    public void Walls_of_two_storeys_one_above_the_other_still_do_not_join()
    {
        var (f, ground, foundations) = Storeys();
        var below = WallOn(f, foundations, 0, 0, 5, 0, 1.5);
        var above = WallOn(f, ground, 5, 0, 5, 4, 3);
        Assert.Null(Joins.Between(f.Model, below, above));
        // Its base lowered into the foundation wall's height: now they meet.
        f.Run("architecture.updateWall", new JsonObject { ["id"] = above, ["baseOffset"] = -0.5 });
        Assert.NotNull(Joins.Between(f.Model, below, above));
        // Raised again: the join goes.
        f.Run("architecture.updateWall", new JsonObject { ["id"] = above, ["baseOffset"] = 0 });
        Assert.Null(Joins.Between(f.Model, below, above));
        // The foundation wall's top raised past ±0.00 (Wall top): they meet again.
        f.Run("architecture.setWallTop", new JsonObject { ["ids"] = new JsonArray(below), ["top"] = null, ["height"] = 2.0 });
        Assert.NotNull(Joins.Between(f.Model, below, above));
        f.Session.Undo();
        Assert.Null(Joins.Between(f.Model, below, above));
    }
}
