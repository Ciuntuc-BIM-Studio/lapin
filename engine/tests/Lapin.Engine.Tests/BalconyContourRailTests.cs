using System.Text.Json.Nodes;
using Lapin.Architecture;
using Lapin.Architecture.Balconies;
using Lapin.Platform;

namespace Lapin.Engine.Tests;

/// <summary>
/// A balcony drawn by its outline (report #386, decision 4650): its edges next to the one against the building that run away
/// from it are its sides, so "Railing on: front" leaves them open as on a drawn rectangle; when no edge is plainly the front
/// (a triangle), the edges farthest from the building are; and the edges railed can be picked one by one.
/// </summary>
public sealed class BalconyContourRailTests
{
    static Fixture Building()
    {
        var f = new Fixture(new ArchitectureModule());
        var type = f.Type("Brick 25", ("Brick", 0.25, true));
        f.Wall(0, 0, 10, 0, type);
        return f;
    }

    static JsonArray Pts(params (double X, double Y)[] p) => new([.. p.Select(q => (JsonNode)new JsonArray(q.X, q.Y))]);

    static string Drawn(Fixture f, JsonArray contour, string sides)
    {
        var id = (string)f.Run("architecture.addBalcony", new JsonObject { ["storeyId"] = f.Storey, ["style"] = "cantilever", ["contour"] = contour })!["id"]!;
        f.Run("element.update", new JsonObject { ["ids"] = new JsonArray(id), ["attrs"] = new JsonObject { ["railStyle"] = "glass", ["railSides"] = sides, ["railInset"] = 0.0 } });
        return id;
    }

    static BalconyLayout L(Fixture f, string id) => BalconyBuilder.Build(f.Model, f.Model.Get(id)!)!;

    [Fact]
    public void A_drawn_rectangle_railed_on_its_front_leaves_its_sides_open()
    {
        var f = Building();
        // Against the wall's face at y = −0.125, out 1.5 m: 4 m along, sides 1.5 m.
        var id = Drawn(f, Pts((2, -0.125), (6, -0.125), (6, -1.625), (2, -1.625)), "front");
        var l = L(f, id);
        Assert.Equal(new[] { "front", "side", "side", "wall" }, l.Roles.Order());
        Assert.Equal(4.0, l.RailLength, 6);
        // All round: the sides as well.
        f.Run("element.update", new JsonObject { ["ids"] = new JsonArray(id), ["attrs"] = new JsonObject { ["railSides"] = "all" } });
        Assert.Equal(7.0, L(f, id).RailLength, 6);
        // Drawn the other way round (clockwise) the same.
        var back = Drawn(f, Pts((6, -0.125), (2, -0.125), (2, -1.625), (6, -1.625)), "front");
        Assert.Equal(4.0, L(f, back).RailLength, 6);
    }

    [Fact]
    public void A_bay_keeps_its_slanted_edges_on_the_front()
    {
        var f = Building();
        // A bay: 45° cheeks are part of the front; only edges running more away than along are sides.
        var id = Drawn(f, Pts((2, 0), (6, 0), (5, -1), (3, -1)), "front");
        var l = L(f, id);
        Assert.DoesNotContain("side", l.Roles);
        Assert.Equal(2 + 2 * Math.Sqrt(2), l.RailLength, 6);
        // A trapezoid with steep sides: they are sides.
        var steep = Drawn(f, Pts((2, 0), (6, 0), (5.5, -2), (2.5, -2)), "front");
        Assert.Equal(3.0, L(f, steep).RailLength, 6);
    }

    [Fact]
    public void A_triangle_has_its_front_on_the_edges_farthest_from_the_building()
    {
        var f = Building();
        var id = Drawn(f, Pts((2, 0), (4, 0), (3, -2)), "front");
        var l = L(f, id);
        Assert.Contains("front", l.Roles);
        Assert.Equal(2 * Math.Sqrt(5), l.RailLength, 6);
    }

    [Fact]
    public void The_railed_edges_can_be_picked_one_by_one_and_cleared()
    {
        var f = Building();
        var id = Drawn(f, Pts((2, -0.125), (6, -0.125), (6, -1.625), (2, -1.625)), "front");
        Assert.Equal(new[] { false, false, true, false }, BalconyBuilder.RailedEdges(f.Model, f.Model.Get(id)!));
        // The right side and the front railed, the left one open: one step.
        f.Run("architecture.updateBalcony", new JsonObject { ["id"] = id, ["railEdges"] = new JsonArray(false, true, true, false) });
        Assert.Equal(5.5, L(f, id).RailLength, 6);
        Assert.Equal(new[] { false, true, true, false }, BalconyBuilder.RailedEdges(f.Model, f.Model.Get(id)!));
        f.Session.Undo();
        Assert.Equal(4.0, L(f, id).RailLength, 6);
        f.Session.Redo();
        // Cleared: by "Railing on" again.
        f.Run("architecture.updateBalcony", new JsonObject { ["id"] = id, ["railEdges"] = null });
        Assert.Null(f.Model.Get(id)!.Attrs["railEdges"]);
        Assert.Equal(4.0, L(f, id).RailLength, 6);
        // Wrong count refused; the outline redrawn with another count drops the pick.
        Assert.ThrowsAny<Exception>(() => f.Run("architecture.updateBalcony", new JsonObject { ["id"] = id, ["railEdges"] = new JsonArray(true, true) }));
        f.Run("architecture.updateBalcony", new JsonObject { ["id"] = id, ["railEdges"] = new JsonArray(false, true, true, true) });
        f.Run("architecture.updateBalcony", new JsonObject { ["id"] = id, ["contour"] = Pts((2, -0.125), (6, -0.125), (6, -1.625), (4, -2.5), (2, -1.625)) });
        Assert.Null(f.Model.Get(id)!.Attrs["railEdges"]);
    }
}
