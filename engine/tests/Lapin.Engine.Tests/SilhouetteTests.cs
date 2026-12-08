using System.Text.Json.Nodes;
using Lapin.Architecture;
using Lapin.Geometry;
using Lapin.Platform;

namespace Lapin.Engine.Tests;

/// <summary>
/// The 3D view's silhouettes (in-app reports #245 and #254, decision 1773; docs/plan-silhouette-lines.md, S1): each render
/// part sends its soft edges, the seams between a curve's flats, with both faces' normals, and the view keeps one where the
/// faces turn differently from the camera. A curved wall seen across its bulge shows its outline; seen face on, none (as its
/// elevation); a straight wall sends none; the terrain and the site's long bodies none.
/// </summary>
public class SilhouetteTests
{
    static RenderItem Item(Fixture f, string id) => f.Session.Snapshot().Render.Single(r => r.NodeId == id);

    /// <summary>The part's soft edges kept for a view looking along <paramref name="look"/>, as (A, B).</summary>
    static List<(Vec3 A, Vec3 B)> Kept(RenderPart p, Vec3 look)
    {
        var o = new List<(Vec3, Vec3)>();
        var s = p.Soft ?? [];
        for (var i = 0; i + 11 < s.Length; i += 12)
        {
            Vec3 V(int k) => new(s[i + k], s[i + k + 1], s[i + k + 2]);
            if (Silhouettes.Outline(V(6), V(9), look)) o.Add((V(0), V(3)));
        }
        return o;
    }

    [Fact]
    public void A_curved_wall_sends_its_seams_and_shows_its_outline_where_it_turns_from_the_eye()
    {
        var f = new Fixture(new ArchitectureModule());
        // From (0, 0) to (8, 0) bulging 2 m: radius 5, its normals within 53° of the y axis.
        var wall = (string)f.Run("architecture.addWall", new JsonObject { ["storeyId"] = f.Storey, ["x1"] = 0, ["y1"] = 0, ["x2"] = 8, ["y2"] = 0, ["arc"] = 2, ["height"] = 3 })!["id"]!;
        foreach (var p in Item(f, wall).Parts!)
        {
            Assert.NotNull(p.Soft);
            Assert.Equal(0, p.Soft!.Length % 12);
            // Seen face on (from the south or the north): no outline across it, as its elevation draws none.
            Assert.Empty(Kept(p, new Vec3(0, 1, 0)));
            Assert.Empty(Kept(p, new Vec3(0, -1, 0)));
            // Seen from the east, along the wall: its two faces turn from the eye at the crown, one vertical outline each.
            var east = Kept(p, new Vec3(-1, 0, 0));
            Assert.InRange(east.Count, 2, 4);
            Assert.All(east, e => Assert.True(Math.Abs(e.A.X - e.B.X) < 1e-4 && Math.Abs(e.A.Y - e.B.Y) < 1e-4, "an outline that is not vertical"));
            Assert.All(east, e => Assert.InRange(e.A.X, 3.5, 4.5));
        }
    }

    [Fact]
    public void A_straight_wall_sends_no_soft_edges_and_a_curve_none_at_its_joint()
    {
        var f = new Fixture(new ArchitectureModule());
        var straight = f.Wall(-6, 0, 0, 0);
        var arc = (string)f.Run("architecture.addWall", new JsonObject { ["storeyId"] = f.Storey, ["x1"] = 0, ["y1"] = 0, ["x2"] = 8, ["y2"] = 0, ["arc"] = 4 })!["id"]!;
        Assert.All(Item(f, straight).Parts!, p => Assert.Null(p.Soft));
        // The joint is two solids' edges, hard ones (the seams' rule hides them where they go on): no soft edge of the curve lies there.
        foreach (var p in Item(f, arc).Parts!)
        {
            var s = p.Soft!;
            for (var i = 0; i + 11 < s.Length; i += 12)
                Assert.False(Math.Abs(s[i]) < 1e-3 && Math.Abs(s[i + 3]) < 1e-3 && Math.Abs(s[i + 1]) < 0.5, "a soft edge at the tangent joint");
        }
    }
}
