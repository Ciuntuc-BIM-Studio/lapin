using System.Text.Json.Nodes;
using Lapin.Architecture.Roofs;
using Lapin.Geometry;
using Lapin.Model;
using Lapin.Platform;

namespace Lapin.Engine.Tests;

/// <summary>
/// A roof cut-out that crosses a ridge, a hip or a valley (decisions 4200–4204): the roof opened through over its outline on every
/// slope it covers, with no balcony. On a 10 × 30 m hip roof (30°, no overhangs: the ridge along y at x = 5, from y = 5 to 25, the
/// hips from the corners) an 8 × 8 m cut-out stands on the ridge (x 1 to 9, y 11 to 19), another across the south-west hip.
/// </summary>
public class RoofCutoutThroughTests
{
    static JsonArray P(double x, double y) => new(x, y);
    static double Cos30 => Math.Cos(30 * Math.PI / 180);

    static string HipRoof(Fixture f, double pitch = 30)
    {
        var id = (string)f.Run("architecture.addRoof", new JsonObject { ["storeyId"] = f.Storey, ["points"] = new JsonArray(P(0, 0), P(10, 0), P(10, 30), P(0, 30)), ["style"] = "traditional_campie" })!["id"]!;
        f.Run("architecture.updateRoof", new JsonObject { ["id"] = id, ["attrs"] = new JsonObject { ["shape"] = "hip", ["pitch"] = pitch, ["overhang"] = 0, ["snowGuards"] = "False", ["gutterProfile"] = "none", ["downpipes"] = "none" } });
        return id;
    }

    static string AddCutout(Fixture f, string roof, double x, double y, double width, double depth) =>
        (string)f.Run("architecture.addRoofOpening", new JsonObject { ["roofId"] = roof, ["kind"] = "cutout", ["x"] = x, ["y"] = y, ["width"] = width, ["depth"] = depth })!["id"]!;

    static double Q(Fixture f, string id, string name, string? part = null) =>
        f.Session.Quantities(id).Where(s => s.Part == part).SelectMany(s => s.Quantities).Where(q => q.Name == name).Sum(q => q.Value);

    static IReadOnlyList<GeometryPart> Parts(Fixture f, string roof) => f.Session.Geometry(roof)!.Parts;
    static double Volume(Fixture f, string roof, string key) => Parts(f, roof).Where(p => p.Key == key).Sum(p => Measure.Volume(p.Solid));
    static double Volume(Fixture f, string roof) => Parts(f, roof).Sum(p => Measure.Volume(p.Solid));

    /// <summary>Whether a plumb line through <paramref name="at"/> meets any part of the roof.</summary>
    static bool PlumbHits(Fixture f, string roof, Vec2 at)
    {
        static double Side(Vec2 a, Vec2 b, Vec2 p) => Vec2.Cross(b - a, p - a);
        foreach (var part in Parts(f, roof))
            foreach (var (ia, ib, ic) in Measure.Triangles(part.Solid))
            {
                var (a, b, c) = (part.Solid.Vertices[ia].Xy, part.Solid.Vertices[ib].Xy, part.Solid.Vertices[ic].Xy);
                if (Math.Abs(Side(a, b, c)) < 1e-12) continue;
                var (s1, s2, s3) = (Side(a, b, at), Side(b, c, at), Side(c, a, at));
                if ((s1 > 1e-9 && s2 > 1e-9 && s3 > 1e-9) || (s1 < -1e-9 && s2 < -1e-9 && s3 < -1e-9)) return true;
            }
        return false;
    }

    /// <summary>
    /// Whether the deck, the covering and the layers have no boundary: every edge has as many faces on one side as on the other.
    /// Their slopes' bodies touch along the hips and the ridge, so manifold's result shares those faces (two or three a side, as
    /// a roof met by another comes out); what it must not have is a hole's side left uncapped.
    /// </summary>
    static void AssertClosed(Fixture f, string roof)
    {
        foreach (var part in Parts(f, roof).Where(p => p.Key is "covering" or "deck" || p.Key?.StartsWith("layer:") == true))
        {
            var count = new Dictionary<(int, int), int>();
            foreach (var (a, b, c) in Measure.Triangles(part.Solid))
                foreach (var e in new[] { (a, b), (b, c), (c, a) }) count[e] = count.GetValueOrDefault(e) + 1;
            var open = count.Count(e => count.GetValueOrDefault((e.Key.Item2, e.Key.Item1)) != e.Value);
            Assert.True(open == 0, $"{part.Name} is not closed ({open} open edges)");
        }
    }

    [Fact]
    public void A_cut_out_on_the_ridge_opens_both_slopes()
    {
        var f = new Fixture();
        var roof = HipRoof(f);
        var r = Roof.Resolve(f.Model.Get(roof)!, f.Model)!;
        var (gross, covering, ridge, all) = (Q(f, roof, "GrossArea"), Volume(f, roof, "covering"), Q(f, roof, "RidgeLength"), Volume(f, roof));
        Assert.True(PlumbHits(f, roof, new Vec2(4.9, 15)));
        var before = f.Model.Entities.Count();

        // Its front line's middle on the west slope at (1, 15), 8 m along the eave, 8 m up the slope in plan: over the ridge to x = 9.
        var id = AddCutout(f, roof, 1, 15, 8, 8);

        // Nothing of a balcony: no floor, cheeks, parapet or back wall, and no wall made.
        Assert.DoesNotContain(Parts(f, roof), p => p.Key?.StartsWith("cutout-") == true);
        Assert.Equal(before, f.Model.Entities.Count());
        Assert.Null(f.Session.Geometry(roof)!.Diagnostics?.FirstOrDefault(d => d.Contains("Roof cut-out")));

        // Both slopes opened: 64 m² in plan, 64 / cos 30° on the slopes; the covering's volume by its plumb thickness.
        Assert.Equal(64 / Cos30, gross - Q(f, roof, "NetArea"), 6);
        Assert.Equal(gross, Q(f, roof, "GrossArea"), 9);
        Assert.Equal(64 * r.Covering.Thickness / Cos30, covering - Volume(f, roof, "covering"), 4);
        Assert.True(Volume(f, roof) < all);
        AssertClosed(f, roof);
        // The ridge is gone over it: 8 m of its 20.
        Assert.Equal(ridge - 8, Q(f, roof, "RidgeLength"), 6);

        // A plumb line anywhere in it meets nothing of the roof (its covering, its deck, its timbers); beside it, the roof.
        foreach (var p in new[] { new Vec2(5, 15), new Vec2(1.05, 11.05), new Vec2(8.95, 18.95), new Vec2(3, 12), new Vec2(7, 18), new Vec2(5, 11.05), new Vec2(4.97, 17) })
            Assert.False(PlumbHits(f, roof, p), $"the roof is not open at {p.X}, {p.Y}");
        foreach (var p in new[] { new Vec2(0.7, 15), new Vec2(9.3, 15), new Vec2(5, 10.7), new Vec2(5, 19.3) })
            Assert.True(PlumbHits(f, roof, p), $"the roof is open at {p.X}, {p.Y}");

        // The plan shows its outline, and the ridge stops at it.
        var plan = f.Session.Geometry(roof)!.Plan!;
        Assert.Contains(plan, i => i.Kind == "overhead" && i.Closed && i.Points.Count == 4 && i.Points.All(q => Math.Abs(Math.Abs(q.X - 5) - 4) < 1e-6 && Math.Abs(Math.Abs(q.Y - 15) - 4) < 1e-6));
        Assert.DoesNotContain(plan, i => i.Kind == "ridge" && i.Points.Count == 2 && Math.Min(i.Points[0].Y, i.Points[1].Y) < 15 && Math.Max(i.Points[0].Y, i.Points[1].Y) > 15);

        // One undo step takes it away, the roof whole again.
        f.Session.Undo();
        Assert.Null(f.Model.Get(roof)!.Attrs["openings"]);
        Assert.Equal(all, Volume(f, roof), 6);
        Assert.True(PlumbHits(f, roof, new Vec2(4.9, 15)));
        f.Session.Redo();
        Assert.Equal(id, (string?)f.Model.Get(roof)!.Attrs["openings"]![0]!["id"]);
        Assert.False(PlumbHits(f, roof, new Vec2(5, 15)));
    }

    [Fact]
    public void A_cut_out_across_a_hip_opens_the_slopes_it_covers()
    {
        var f = new Fixture();
        var roof = HipRoof(f);
        var r = Roof.Resolve(f.Model.Get(roof)!, f.Model)!;
        var (gross, covering, hips) = (Q(f, roof, "GrossArea"), Volume(f, roof, "covering"), Q(f, roof, "HipLength"));

        // On the south slope from (2.5, 0.5), 3 m wide and 3 m deep: x 1 to 4, y 0.5 to 3.5, the hip (y = x) through it from (1, 1) to (3.5, 3.5).
        AddCutout(f, roof, 2.5, 0.5, 3, 3);

        Assert.Equal(9 / Cos30, gross - Q(f, roof, "NetArea"), 6);
        Assert.Equal(9 * r.Covering.Thickness / Cos30, covering - Volume(f, roof, "covering"), 4);
        AssertClosed(f, roof);
        // 2.5 √2 m of the hip in plan, longer on its slope (a hip of two 30° planes rises tan 30° / √2 per metre of plan); to 1 mm,
        // as the lines are clipped 0.1 mm to each side of them.
        var rise = Math.Tan(30 * Math.PI / 180) / Math.Sqrt(2);
        Assert.Equal(2.5 * Math.Sqrt(2) * Math.Sqrt(1 + rise * rise), hips - Q(f, roof, "HipLength"), 3);
        foreach (var p in new[] { new Vec2(2, 2), new Vec2(1.05, 3.45), new Vec2(3.95, 0.55), new Vec2(3.3, 3.3) })
            Assert.False(PlumbHits(f, roof, p), $"the roof is not open at {p.X}, {p.Y}");
        Assert.True(PlumbHits(f, roof, new Vec2(4.3, 2)));
        Assert.True(PlumbHits(f, roof, new Vec2(2, 3.8)));
    }

    [Fact]
    public void Past_the_eave_it_is_refused_and_near_a_ridge_it_stays_a_balcony_that_does_not_fit()
    {
        var f = new Fixture();
        var roof = HipRoof(f);
        // Over the ridge and past the east eave.
        var past = Assert.ThrowsAny<Exception>(() => AddCutout(f, roof, 1, 15, 8, 9.5));
        Assert.Contains("eaves", past.Message);
        // Within 150 mm of the ridge but not across it: as before.
        var near = Assert.ThrowsAny<Exception>(() => AddCutout(f, roof, 1, 15, 3, 3.95));
        Assert.Contains("does not fit on the slope", near.Message);
        // A second one over the first is refused.
        AddCutout(f, roof, 1, 15, 8, 8);
        var over = Assert.ThrowsAny<Exception>(() => AddCutout(f, roof, 2, 15, 4, 6.5));
        Assert.Contains("overlaps", over.Message);
    }

    [Fact]
    public void The_rafters_stop_at_it_with_a_trimmer_under_it_on_each_slope()
    {
        var f = new Fixture();
        var roof = HipRoof(f);
        var rafters = Q(f, roof, "RafterLength", "timber");
        Assert.True(rafters > 0);
        var trimmers = Parts(f, roof).Count(p => p.Key?.StartsWith("timber:trimmer:") == true);
        AddCutout(f, roof, 1, 15, 8, 8);
        Assert.True(Q(f, roof, "RafterLength", "timber") < rafters - 8);
        // One under it on the west slope and one on the east; none over it (the ridge is in it).
        Assert.Equal(trimmers + 2, Parts(f, roof).Count(p => p.Key?.StartsWith("timber:trimmer:") == true));
    }

    [Fact]
    public void A_cut_out_on_one_slope_builds_as_before()
    {
        using var seeded = Fixture.Seeded(4200);
        var f = new Fixture();
        var roof = HipRoof(f);
        var id = AddCutout(f, roof, 1.0, 15, 2.5, 1.6);
        var parts = Parts(f, roof);
        // The balcony's parts, keyed by its id as before.
        foreach (var k in new[] { "floor", "walls", "parapet", "flashing" }) Assert.Contains(parts, p => p.Key == RoofCutouts.Key(k, id));
        Assert.Single(f.Model.OfClass(IfcClass.Wall), w => RoofCutouts.LinkOf(w)?.Id == id);
        // Golden numbers, taken before decisions 4200–4204.
        Assert.Equal(GoldenParts, parts.Count);
        Assert.Equal(GoldenVolume, Volume(f, roof), 6);
        Assert.Equal(GoldenNet, Q(f, roof, "NetArea"), 6);
        Assert.Equal(GoldenRafters, Q(f, roof, "RafterLength", "timber"), 6);
    }

    const int GoldenParts = 119;
    // The volume less the hip rafters' feet drawn back inside the eaves' corners (decision 4656; it was 28.77144423134991).
    const double GoldenVolume = 28.763857751227256, GoldenNet = 341.7913593602584, GoldenRafters = 419.0252213165012;
}
