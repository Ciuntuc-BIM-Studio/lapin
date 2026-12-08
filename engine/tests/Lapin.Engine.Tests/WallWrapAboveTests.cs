using System.Text.Json.Nodes;
using Lapin.Architecture;
using Lapin.Geometry;
using Lapin.Ifc;
using Lapin.Platform;

namespace Lapin.Engine.Tests;

/// <summary>
/// Forum topic 426: a generator room whose high side walls meet a lower front wall in butt joins.
/// <list type="bullet">
/// <item>Decision 1830: a joined end stands free above the lower walls joined there; with a shape of its own (wrapped), the end is
/// the join's under their top and wrapped above it, every layer squared at the outer corner. A straight end, or an end whose joined
/// walls are as high, is the join's all the way up, as before.</item>
/// <item>Decision 1831: <c>wrapTop</c> on a wall type or a wall: the outer layer of one face caps a free top (a parapet, a free-standing
/// wall) as thick as it is, the other layers stopping that much under it; not under a floor sitting on it.</item>
/// </list>
/// </summary>
public sealed class WallWrapAboveTests
{
    const double Plaster = 0.02, Brick = 0.12, Render = 0.04, Low = 2.5, High = 3.5;

    static JsonObject L(string material, double thickness, bool core = false) => new() { ["material"] = material, ["thickness"] = thickness, ["core"] = core };

    static string Type(Fixture f, string? wrapEnds = null, string? wrapTop = null)
    {
        var a = new JsonObject { ["name"] = "Brick wall 180", ["layers"] = new JsonArray(L("Plaster", Plaster), L("Brick", Brick, true), L("Render", Render)) };
        if (wrapEnds != null) a["wrapEnds"] = wrapEnds;
        if (wrapTop != null) a["wrapTop"] = wrapTop;
        return (string)f.Run("architecture.createWallType", a)!["id"]!;
    }

    static List<GeometryPart> Parts(Fixture f, string id, string key) => f.Session.Geometry(id)!.Parts.Where(p => p.Key == key).ToList();
    static List<Vec3> Vertices(Fixture f, string id, string key) => Parts(f, id, key).SelectMany(p => p.Solid.Vertices).ToList();
    static double Volume(Fixture f, string id, string key) => Parts(f, id, key).Sum(p => Measure.Volume(p.Solid));
    static double All(Fixture f, string id) => f.Session.Geometry(id)!.Parts.Sum(p => Measure.Volume(p.Solid));

    /// <summary>The room: a low front wall from (0,0) to (4,0), two high side walls from it to y = 4, all butt-joined.</summary>
    static (Fixture F, string Front, string Left) Room(string type, double frontHeight = Low)
    {
        var f = new Fixture();
        var t = type == "wrap" ? Type(f, "first") : Type(f);
        var front = f.Wall(0, 0, 4, 0, t, "butt", height: frontHeight);
        var left = f.Wall(0, 0, 0, 4, t, "butt", height: High);
        f.Wall(4, 0, 4, 4, t, "butt", height: High);
        Assert.NotEmpty(Joins.Of(f.Model, left));
        return (f, front, left);
    }

    [Fact]
    public void A_butt_joined_end_over_a_lower_wall_is_wrapped_above_it_and_the_joins_below()
    {
        var (f, _, left) = Room("wrap");
        // The far end (y = 4) is free: wrapped as before.
        Assert.Equal(4, Vertices(f, left, "layer:0").Max(v => v.Y), 6);
        Assert.Equal(4 - Plaster, Vertices(f, left, "layer:1").Max(v => v.Y), 6);
        // At the corner, above the front wall's top: the plaster caps the end at the outer corner (y = -0.08, where the render reaches
        // under it), the brick and the render stop its thickness short.
        var corner = Vertices(f, left, "layer:2").Min(v => v.Y);
        Assert.Equal(-0.08, corner, 6);
        var plasterAbove = Vertices(f, left, "layer:0").Where(v => v.Z > Low + 1e-6).ToList();
        Assert.Equal(corner, plasterAbove.Min(v => v.Y), 6);
        Assert.Equal(Plaster + Brick + Render, plasterAbove.Max(v => v.X) - plasterAbove.Min(v => v.X), 6);
        foreach (var key in new[] { "layer:1", "layer:2" })
            Assert.Equal(corner + Plaster, Vertices(f, left, key).Where(v => v.Z > Low + 1e-6).Min(v => v.Y), 6);
        // Below the front wall's top the corner is the join's: the render still runs to the corner there, under the plaster's cap.
        Assert.Equal(corner, Vertices(f, left, "layer:2").Where(v => v.Z < Low - 1e-6).Min(v => v.Y), 6);
        Assert.True(Vertices(f, left, "layer:0").Where(v => v.Z < Low - 1e-6).Min(v => v.Y) > corner + 0.05, "no cap below the lower wall's top");
        // Each layer one body over both heights.
        foreach (var key in new[] { "layer:0", "layer:1", "layer:2" }) Assert.Single(Parts(f, left, key));
    }

    [Fact]
    public void A_straight_end_or_an_end_joined_to_a_wall_as_high_is_the_joins_all_the_way_up()
    {
        // Straight: the corner as the join leaves it, over the whole height (as before decision 1830).
        var (f, _, left) = Room("straight");
        Assert.True(Vertices(f, left, "layer:0").Min(v => v.Y) > 0, "the plaster stops at the corner");
        // Wrapped, but the front wall as high: no free part, the plaster turns nothing at the corner.
        var (g, _, left2) = Room("wrap", frontHeight: High);
        Assert.True(Vertices(g, left2, "layer:0").Min(v => v.Y) > 0, "nothing free at the corner");
        Assert.Equal(4, Vertices(g, left2, "layer:0").Max(v => v.Y), 6);
        // Raising the front wall to the side walls' height takes the cap off: worked out, never stored.
        var (h, front, left3) = Room("wrap");
        h.Run("architecture.updateWall", new JsonObject { ["id"] = front, ["height"] = High });
        Assert.True(Vertices(h, left3, "layer:0").Min(v => v.Y) > 0);
        h.Session.Undo();
        Assert.Equal(-0.08, Vertices(h, left3, "layer:0").Min(v => v.Y), 6);
    }

    [Fact]
    public void The_first_faces_layer_caps_a_free_top_and_the_others_stop_under_it()
    {
        var f = new Fixture();
        var plain = f.Wall(0, 0, 5, 0, Type(f), height: 3);
        var wall = f.Wall(0, 3, 5, 3, Type(f, wrapTop: "first"), height: 3);
        Assert.Equal(All(f, plain), All(f, wall), 6);
        var w = Plaster + Brick + Render;
        // The brick and the render stop 20 mm under the top; the plaster runs on over the whole thickness.
        Assert.Equal(3 - Plaster, Vertices(f, wall, "layer:1").Max(v => v.Z), 6);
        Assert.Equal(3 - Plaster, Vertices(f, wall, "layer:2").Max(v => v.Z), 6);
        Assert.Single(Parts(f, wall, "layer:0"));
        var top = Vertices(f, wall, "layer:0").Where(v => v.Z > 3 - 1e-6).ToList();
        Assert.Equal(w, top.Max(v => v.Y) - top.Min(v => v.Y), 6);
        Assert.Equal(5 * 3 * Plaster + 5 * (w - Plaster) * Plaster, Volume(f, wall, "layer:0"), 6);
        Assert.Equal(5 * (3 - Plaster) * Brick, Volume(f, wall, "layer:1"), 6);

        // Its own setting wins over its type's, one undo step; null gives it back to the type; anything else is refused.
        f.Run("architecture.updateWall", new JsonObject { ["id"] = wall, ["wrapTop"] = "last" });
        Assert.Equal(3 - Render, Vertices(f, wall, "layer:1").Max(v => v.Z), 6);
        Assert.Equal(3 - Render, Vertices(f, wall, "layer:0").Max(v => v.Z), 6);
        Assert.Equal(3, Vertices(f, wall, "layer:2").Max(v => v.Z), 6);
        f.Session.Undo();
        Assert.Equal(3 - Plaster, Vertices(f, wall, "layer:1").Max(v => v.Z), 6);
        f.Run("architecture.updateWall", new JsonObject { ["id"] = wall, ["wrapTop"] = "none" });
        Assert.Equal(3, Vertices(f, wall, "layer:1").Max(v => v.Z), 6);
        f.Run("architecture.updateWall", new JsonObject { ["id"] = wall, ["wrapTop"] = null });
        Assert.Equal(3 - Plaster, Vertices(f, wall, "layer:1").Max(v => v.Z), 6);
        Assert.Throws<CommandException>(() => f.Run("architecture.updateWall", new JsonObject { ["id"] = wall, ["wrapTop"] = "over" }));
        // Lapin's intent in IFC: the type's setting goes with it.
        var dir = Directory.CreateTempSubdirectory("lapin-wrap-top").FullName;
        try
        {
            var ifc = Path.Combine(dir, "top.ifc");
            IfcExport.Write(f.Session, ifc, null);
            Assert.Contains("'wrapTop'", File.ReadAllText(ifc));
        }
        finally { Directory.Delete(dir, true); }
    }

    [Fact]
    public void A_top_under_a_floor_is_not_wrapped_and_the_type_change_rebuilds_its_walls()
    {
        var f = new Fixture();
        var type = Type(f);
        var wall = f.Wall(0, 0, 5, 0, type, height: 3);
        f.Run("architecture.updateWallType", new JsonObject { ["id"] = type, ["wrapTop"] = "first" });
        Assert.Equal(3 - Plaster, Vertices(f, wall, "layer:1").Max(v => v.Z), 6);
        f.Session.Undo();
        Assert.Equal(3, Vertices(f, wall, "layer:1").Max(v => v.Z), 6);
        f.Session.Redo();
        // A floor laid on its top (its 220 mm of layers, its underside on the wall's top): the top is not free.
        static JsonArray P(double x, double y) => new(x, y);
        var slab = (string)f.Run("architecture.addSlab", new JsonObject { ["storeyId"] = f.Storey, ["points"] = new JsonArray(P(-1, -1), P(6, -1), P(6, 4), P(-1, 4)), ["offset"] = 3.22 })!["id"]!;
        Assert.Equal(3, f.Bounds(slab).Min.Z, 6);
        Assert.Equal(3, Vertices(f, wall, "layer:1").Max(v => v.Z), 6);
    }

    [Fact]
    public void A_parapet_over_a_lower_wall_has_its_end_and_top_wrapped_by_one_layer()
    {
        var f = new Fixture();
        var t = Type(f, "first", "first");
        f.Wall(0, 0, 4, 0, t, "butt", height: Low);
        var left = f.Wall(0, 0, 0, 4, t, "butt", height: High);
        // One plaster body: over the top, round the free end and round the end above the lower wall.
        Assert.Single(Parts(f, left, "layer:0"));
        var v = Vertices(f, left, "layer:0");
        Assert.Equal(High, v.Max(p => p.Z), 6);
        Assert.Equal(-0.08, v.Min(p => p.Y), 6);
        Assert.Equal(High - Plaster, Vertices(f, left, "layer:1").Max(p => p.Z), 6);
        Assert.Equal(Plaster + Brick + Render, v.Where(p => p.Z > High - 1e-6).Max(p => p.X) - v.Where(p => p.Z > High - 1e-6).Min(p => p.X), 6);
    }
}
