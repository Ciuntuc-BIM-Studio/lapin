using System.Text.Json.Nodes;
using Lapin.Civil;
using Lapin.Geometry;
using Lapin.Model;
using Lapin.Platform;

namespace Lapin.Engine.Tests;

/// <summary>
/// Paths joining where they meet, stage J1 (docs/plan-modelling-workflow-421.md §7b, forum topic 421, decision PLACEHOLDER-JUNCTION):
/// in plan, the outlines of paths meeting in a cross, a T or an L draw as one, their re-entrant corners filleted, and each path's own
/// lines (its outline, axis, carriageway edges and joints) stop where the other path begins. Derived on every ask; switched off, or in a
/// project saved before, a path draws as it always did.
/// </summary>
public class PathJunctionTests
{
    static Fixture Site()
    {
        var f = new Fixture(new CivilModule());
        f.Run("civil.addFlatTerrain", new JsonObject { ["x1"] = -40, ["y1"] = -40, ["x2"] = 40, ["y2"] = 40, ["elevation"] = 0 });
        return f;
    }

    static JsonArray Pts(params (double X, double Y)[] p) => new(p.Select(q => (JsonNode)new JsonArray(q.X, q.Y)).ToArray());

    static string Path(Fixture f, (double, double) a, (double, double) b, double width = 4, double? radius = null, bool? autoJoin = null)
    {
        var args = new JsonObject { ["points"] = Pts(a, b), ["width"] = width };
        if (radius != null) args["junctionRadius"] = radius;
        if (autoJoin != null) args["autoJoin"] = autoJoin;
        return (string)f.Run("civil.addPath", args)!["id"]!;
    }

    static List<PlanItem> Heavy(Fixture f, string id) => f.Session.Geometry(id)!.Plan!.Where(i => i.Kind == "heavy").ToList();
    static List<PlanItem> Symbols(Fixture f, string id) => f.Session.Geometry(id)!.Plan!.Where(i => i.Kind == "symbol").ToList();

    /// <summary>The heavy lines of all the paths, as segments.</summary>
    static List<(Vec2 A, Vec2 B)> Segments(IEnumerable<PlanItem> items) =>
        [.. items.SelectMany(i => Enumerable.Range(0, i.Points.Count - (i.Closed ? 0 : 1)).Select(k => (i.Points[k], i.Points[(k + 1) % i.Points.Count])))];

    /// <summary>Whether a point lies on any of the segments.</summary>
    static bool On(List<(Vec2 A, Vec2 B)> segs, Vec2 p, double tol = 1e-6) => segs.Any(s => Polyline2.SegmentDistance(p, s.A, s.B) <= tol);

    /// <summary>The points of the lines at <paramref name="r"/> from <paramref name="centre"/> (a fillet's arc), from every path given.</summary>
    static int OnCircle(IEnumerable<PlanItem> items, Vec2 centre, double r) =>
        items.Count(i => i.Points.Count >= 3 && i.Points.All(p => Math.Abs((p - centre).Length - r) < 1e-6));

    static bool Standalone(Fixture f, string id)
    {
        var heavy = Heavy(f, id);
        return heavy.Count == 1 && heavy[0].Closed && heavy[0].Points.Count == 4;
    }

    [Fact]
    public void A_cross_of_two_4_m_paths_draws_as_one_outline_with_four_3_m_fillets()
    {
        var f = Site();
        var a = Path(f, (-20, 0), (20, 0), radius: 3);
        var b = Path(f, (0, -20), (0, 20), radius: 3);
        var heavy = Heavy(f, a).Concat(Heavy(f, b)).ToList();
        // No closed outline any more: each path draws its share of the union.
        Assert.DoesNotContain(heavy, i => i.Closed);
        var segs = Segments(heavy);
        // Nothing heavy crosses the junction's square.
        Assert.False(On(segs, new Vec2(0, 2)));
        Assert.False(On(segs, new Vec2(2, 0)));
        Assert.False(On(segs, new Vec2(-2, 1)));
        // Each edge stops 3 m short of the corner (90°: the tangent length is the radius), then an arc about (±5, ±5).
        Assert.True(On(segs, new Vec2(6, 2)));
        Assert.False(On(segs, new Vec2(4, 2)));
        Assert.False(On(segs, new Vec2(2, 4)));
        Assert.True(On(segs, new Vec2(2, 6)));
        foreach (var c in new[] { new Vec2(5, 5), new Vec2(-5, 5), new Vec2(-5, -5), new Vec2(5, -5) })
        {
            // One arc at each corner, drawn by one of the two paths only.
            Assert.Equal(1, OnCircle(heavy, c, 3));
            var mid = c + (new Vec2(-Math.Sign(c.X), -Math.Sign(c.Y))).Normalized() * 3;
            Assert.True(On(segs, mid, 1e-3));
        }
        // The ends far from the junction are as they were.
        Assert.True(On(segs, new Vec2(-20, 1)));
        Assert.True(On(segs, new Vec2(1, 20)));
        // Both paths pass through: both axes run on through the junction, each drawn whole.
        var symbols = Segments(Symbols(f, a).Concat(Symbols(f, b)));
        Assert.True(On(symbols, new Vec2(0, 0)));
        Assert.True(On(symbols, new Vec2(1, 0)));
        Assert.True(On(symbols, new Vec2(0, 1)));
        Assert.Single(Symbols(f, a));
        Assert.Single(Symbols(f, b));
        Assert.True(On(symbols, new Vec2(10, 0)));
        Assert.True(On(symbols, new Vec2(0, -10)));
    }

    [Fact]
    public void A_T_fillets_the_two_corners_on_the_branch_side_and_keeps_the_far_edge_whole()
    {
        var f = Site();
        var main = Path(f, (-20, 0), (20, 0), radius: 3);
        var branch = Path(f, (0, 0), (0, 20), radius: 3);
        var heavy = Heavy(f, main).Concat(Heavy(f, branch)).ToList();
        var segs = Segments(heavy);
        // The far edge runs on unbroken.
        Assert.True(On(segs, new Vec2(0, -2)));
        Assert.True(On(segs, new Vec2(-19, -2)));
        // The branch's end inside the main path is gone, and the main path's near edge opens between the fillets.
        Assert.False(On(segs, new Vec2(0, 0)));
        Assert.False(On(segs, new Vec2(0, 2)));
        Assert.False(On(segs, new Vec2(4, 2)));
        Assert.True(On(segs, new Vec2(6, 2)));
        Assert.Equal(1, OnCircle(heavy, new Vec2(5, 5), 3));
        Assert.Equal(1, OnCircle(heavy, new Vec2(-5, 5), 3));
        Assert.Equal(0, OnCircle(heavy, new Vec2(5, -5), 3));
        // The branch's axis stops at the main path's edge (it ends inside it); the main axis runs on through the junction, whole.
        Assert.False(On(Segments(Symbols(f, branch)), new Vec2(0, 1)));
        Assert.False(On(Segments(Symbols(f, branch)), new Vec2(0, 1.9)));
        Assert.True(On(Segments(Symbols(f, branch)), new Vec2(0, 2.1)));
        Assert.True(On(Segments(Symbols(f, main)), new Vec2(0, 0)));
        Assert.True(On(Segments(Symbols(f, main)), new Vec2(-1, 0)));
        Assert.Single(Symbols(f, main));
        Assert.True(On(Segments(Symbols(f, branch)), new Vec2(0, 10)));
        Assert.True(On(Segments(Symbols(f, main)), new Vec2(10, 0)));
    }

    [Fact]
    public void An_L_of_two_paths_fillets_its_inner_corner()
    {
        var f = Site();
        var a = Path(f, (0, 0), (20, 0), radius: 1);
        var b = Path(f, (20, 0), (20, 20), radius: 1);
        var heavy = Heavy(f, a).Concat(Heavy(f, b)).ToList();
        var segs = Segments(heavy);
        // The inner corner (18, 2): filleted with 1 m about (17, 3).
        Assert.Equal(1, OnCircle(heavy, new Vec2(17, 3), 1));
        Assert.False(On(segs, new Vec2(18, 2)));
        Assert.True(On(segs, new Vec2(16, 2)));
        Assert.True(On(segs, new Vec2(18, 4)));
        // The outer side stays: the first path's far edge and the second's outer edge.
        Assert.True(On(segs, new Vec2(10, -2)));
        Assert.True(On(segs, new Vec2(22, 10)));
        // Neither path's end draws inside the other.
        Assert.False(On(segs, new Vec2(19, 1)));
        Assert.False(On(segs, new Vec2(20, 1)));
    }

    [Fact]
    public void The_radius_is_the_paths_and_a_square_join_has_no_arc()
    {
        var f = Site();
        var a = Path(f, (-20, 0), (20, 0), radius: 1);
        var b = Path(f, (0, -20), (0, 20), radius: 1);
        var heavy = Heavy(f, a).Concat(Heavy(f, b)).ToList();
        Assert.Equal(1, OnCircle(heavy, new Vec2(3, 3), 1));
        // Two radii: the larger.
        f.Run("civil.updatePath", new JsonObject { ["id"] = b, ["junctionRadius"] = 2 });
        heavy = [.. Heavy(f, a), .. Heavy(f, b)];
        Assert.Equal(1, OnCircle(heavy, new Vec2(4, 4), 2));
        // Square corners: the edges meet at (2, 2).
        f.Run("civil.updatePath", new JsonObject { ["id"] = a, ["junction"] = "join" });
        f.Run("civil.updatePath", new JsonObject { ["id"] = b, ["junction"] = "join" });
        heavy = [.. Heavy(f, a), .. Heavy(f, b)];
        var segs = Segments(heavy);
        Assert.Equal(0, OnCircle(heavy, new Vec2(4, 4), 2));
        Assert.True(On(segs, new Vec2(2.5, 2)));
        Assert.True(On(segs, new Vec2(2, 2.5)));
        Assert.False(On(segs, new Vec2(1, 2)));
        Assert.Equal("join", f.Model.Get(a)!.Str("junction"));
    }

    [Fact]
    public void Switched_off_each_path_draws_as_it_did_and_a_new_path_joins_by_default()
    {
        var f = Site();
        var a = Path(f, (-20, 0), (20, 0));
        var b = Path(f, (0, -20), (0, 20));
        Assert.True(f.Model.Get(a)!.Bool(PathJunctions.Key));
        Assert.False(Standalone(f, a));
        f.Run("civil.updatePath", new JsonObject { ["id"] = b, ["autoJoin"] = false });
        // One switched off: neither joins (a junction needs both).
        Assert.True(Standalone(f, a));
        Assert.True(Standalone(f, b));
        Assert.True(On(Segments(Symbols(f, a)), new Vec2(0, 0)));
        // A path drawn with the switch off draws today's outline.
        var c = Path(f, (-20, 10), (20, 10), autoJoin: false);
        Assert.True(Standalone(f, c));
        Assert.False(f.Model.Get(c)!.Bool(PathJunctions.Key));
    }

    [Fact]
    public void A_path_from_a_project_saved_before_draws_as_it_did()
    {
        var f = Site();
        var a = Path(f, (-20, 0), (20, 0));
        var b = Path(f, (0, -20), (0, 20));
        // Saved before the switch existed: no autoJoin attribute.
        var entities = f.Model.Entities.Select(e =>
        {
            if (e.Class != IfcClass.Pavement) return e;
            var attrs = e.CloneAttrs();
            attrs.Remove(PathJunctions.Key);
            return e.With(attrs: attrs);
        }).ToList();
        var g = new Fixture(new CivilModule());
        g.Session.Load(entities, f.Model.Relations.ToList(), null);
        Assert.True(Standalone(g, a));
        Assert.True(Standalone(g, b));
    }

    [Fact]
    public void A_path_touching_no_other_is_unchanged_and_one_moved_away_closes_again()
    {
        var f = Site();
        var a = Path(f, (-20, 0), (20, 0));
        var b = Path(f, (0, -20), (0, 20));
        var far = Path(f, (-20, 30), (20, 30));
        Assert.True(Standalone(f, far));
        Assert.False(Standalone(f, a));
        // The crossing path moved away: the first draws its own outline again (derived, not stored).
        f.Run("civil.updatePath", new JsonObject { ["id"] = b, ["points"] = Pts((30, -20), (30, 20)) });
        Assert.True(Standalone(f, a));
        Assert.True(Standalone(f, b));
        Assert.Null(f.Model.Get(a)!.Attrs["junctionOutline"]);
    }

    [Fact]
    public void Paths_on_different_storeys_do_not_join()
    {
        // No terrain: each path stays on the storey it was drawn on.
        var f = new Fixture(new CivilModule());
        var a = (string)f.Run("civil.addPath", new JsonObject { ["points"] = Pts((-20, 0), (20, 0)), ["width"] = 4, ["storeyId"] = f.Storey })!["id"]!;
        var upper = (string)f.Run("storey.create", [])!["id"]!;
        var b = (string)f.Run("civil.addPath", new JsonObject { ["points"] = Pts((0, -20), (0, 20)), ["width"] = 4, ["storeyId"] = upper })!["id"]!;
        Assert.NotEqual(Spatial.StoreyOf(f.Model, a)?.Id, Spatial.StoreyOf(f.Model, b)?.Id);
        Assert.True(Standalone(f, a));
        Assert.True(Standalone(f, b));
    }
}
