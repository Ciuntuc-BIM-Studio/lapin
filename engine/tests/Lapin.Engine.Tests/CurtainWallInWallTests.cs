using System.Text.Json.Nodes;
using Lapin.Architecture;
using Lapin.Drafting;
using Lapin.Geometry;
using Lapin.Model;
using Lapin.Platform;
using Lapin.Structure;

namespace Lapin.Engine.Tests;

/// <summary>
/// Forum topic 380 (decision 1165), a curtain wall set in a wall: (1) drawn straight it cuts the wall between its ends; bent
/// outwards into an arc it left the wall standing between its ends (it cut only where its band crossed the wall), so the cut
/// now takes the segment between the arc and its chord too. (2) A room bounded by it stepped in along its whole width, by its
/// cutter's 70 cm band, whatever its members: the room now reaches the curtain wall's inner face, straight or curved.
/// </summary>
public class CurtainWallInWallTests
{
    /// <summary>A 5 × 4 m box of 20 cm walls on their axes (the room inside 4.80 × 3.80), a curtain wall in its south wall from x 1.5 to 3.5.</summary>
    static (Fixture F, string South, string Curtain) Box(double? bulge = null)
    {
        var f = new Fixture(new ArchitectureModule(), new StructureModule(), new DraftingModule());
        var type = f.Type("Core 20", ("Brick", 0.2, true));
        string[] walls = [f.Wall(0, 0, 5, 0, type), f.Wall(5, 0, 5, 4, type), f.Wall(5, 4, 0, 4, type), f.Wall(0, 4, 0, 0, type)];
        var a = new JsonObject { ["storeyId"] = f.Storey, ["x1"] = 1.5, ["y1"] = 0, ["x2"] = 3.5, ["y2"] = 0, ["height"] = 2.5 };
        // Out of the building: through (2.5, -bulge).
        if (bulge is { } b) { a["x3"] = 2.5; a["y3"] = -b; }
        var curtain = (string)f.Run("architecture.addCurtainWall", a)!["id"]!;
        return (f, walls[0], curtain);
    }

    /// <summary>Whether the wall's body holds the plan point a metre over the storey.</summary>
    static bool WallAt(Fixture f, string wall, Vec2 p)
    {
        var frame = new ViewFrame(new Vec3(0, 0, 1), new Vec3(1, 0, 0), new Vec3(0, 1, 0), -Vec3.UnitZ);
        return f.Session.Geometry(wall)!.Parts.SelectMany(part => HiddenLines.Section(part.Solid, frame)).Count(l => Polygon2.Contains(l, p)) % 2 == 1;
    }

    static double RoomArea(Fixture f, string room) => Math.Abs(Polygon2.SignedArea(Rooms.OfGeometry(f.Session.Geometry(room))!.Outer));

    [Fact]
    public void A_straight_curtain_wall_cuts_the_wall_between_its_ends_and_the_room_reaches_its_inner_face()
    {
        var (f, south, curtain) = Box();
        Assert.True(WallAt(f, south, new Vec2(1, 0)));
        Assert.False(WallAt(f, south, new Vec2(2.5, 0)));
        Assert.True(WallAt(f, south, new Vec2(4, 0)));
        var inner = CurtainWalls.RoomFootprint(f.Model.Get(curtain)!, f.Model)!.Max(p => p.Y);
        Assert.InRange(inner, 0.01, 0.1);
        var room = (string)f.Run("architecture.addRoom", new JsonObject { ["storeyId"] = f.Storey, ["x"] = 2.5, ["y"] = 2 })!["id"]!;
        // 4.80 × 3.80, and the 2 m of the curtain wall's width from the wall's inner face (0.10) out to its own (no notch in).
        Assert.Equal(4.8 * 3.8 + 2 * (0.1 - inner), RoomArea(f, room), 3);
    }

    [Fact]
    public void An_arc_curtain_wall_bulging_out_cuts_the_wall_between_its_ends_and_the_room_follows_the_arc()
    {
        var (f, south, curtain) = Box(bulge: 0.8);
        // The wall between the arc's ends is gone (before: a piece stood there, cut only near the ends).
        Assert.True(WallAt(f, south, new Vec2(1, 0)));
        Assert.False(WallAt(f, south, new Vec2(2.5, 0)));
        Assert.False(WallAt(f, south, new Vec2(1.8, 0.05)));
        Assert.False(WallAt(f, south, new Vec2(3.2, -0.05)));
        Assert.True(WallAt(f, south, new Vec2(4, 0)));
        var room = (string)f.Run("architecture.addRoom", new JsonObject { ["storeyId"] = f.Storey, ["x"] = 2.5, ["y"] = 2 })!["id"]!;
        var o = Rooms.OfGeometry(f.Session.Geometry(room))!;
        // Out into the bay, to the arc's inner face (0.8 out on its axis, less half its depth).
        var inner = CurtainWalls.RoomFootprint(f.Model.Get(curtain)!, f.Model)!;
        var deepest = o.Outer.Min(p => p.Y);
        Assert.InRange(deepest, -0.8 + 0.01, -0.8 + 0.1);
        // At least the box and the bay between the chord and the arc's inner face.
        var c = PathCurve.Of(f.Model.Get(curtain)!);
        var r = c.Radius;
        var half = Math.Asin(1 / r);
        var segment = r * r * (half - Math.Sin(half) * Math.Cos(half));
        Assert.True(RoomArea(f, room) > 4.8 * 3.8 + segment * 0.8, $"area {RoomArea(f, room)}");
        Assert.NotEmpty(inner);
    }

    [Fact]
    public void A_curved_curtain_wall_standing_free_cuts_only_its_band()
    {
        var f = new Fixture(new ArchitectureModule(), new StructureModule(), new DraftingModule());
        var type = f.Type("Core 20", ("Brick", 0.2, true));
        // A partition inside the bay of a free-standing arc (its ends in no wall): left standing.
        var partition = f.Wall(2.5, 1, 2.5, 0.3, type);
        f.Run("architecture.addCurtainWall", new JsonObject { ["storeyId"] = f.Storey, ["x1"] = 1.5, ["y1"] = 0, ["x2"] = 3.5, ["y2"] = 0, ["x3"] = 2.5, ["y3"] = 1.5, ["height"] = 2.5 });
        Assert.True(WallAt(f, partition, new Vec2(2.5, 0.6)));
    }
}
