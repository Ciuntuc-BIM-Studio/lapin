using System.Text.Json.Nodes;
using Lapin.Architecture.Roofs;
using Lapin.Geometry;
using Lapin.Model;
using Lapin.Platform;

namespace Lapin.Engine.Tests;

/// <summary>
/// Planes of different pitches meet on their true joint (decision 1031): each band of a roof (its deck, its covering, its layers)
/// is cut where its neighbour's of the same thickness crosses it, so no band of the steeper plane stands above the other's top at a
/// ridge or a hip; of one pitch every band is cut as before.
/// </summary>
public class RoofUnequalPitchTests
{
    static JsonArray House => new(new JsonArray(0, 0), new JsonArray(10, 0), new JsonArray(10, 6), new JsonArray(0, 6));

    /// <summary>A roof of no framing over 10 × 6 m with the given edge rules.</summary>
    static (Fixture F, Entity Roof) Make(JsonArray edges)
    {
        var f = new Fixture();
        var id = (string)f.Run("architecture.addRoof", new JsonObject { ["storeyId"] = f.Storey, ["points"] = House, ["style"] = "traditional_campie" })!["id"]!;
        f.Run("architecture.updateRoof", new JsonObject { ["id"] = id, ["structure"] = "none", ["edges"] = edges });
        return (f, f.Model.Get(id)!);
    }

    /// <summary>
    /// Every corner of the roof's bands inside its edge under the lowest of the planes' tops there (a roof over a convex outline is
    /// what lies under all of them), and its highest corner at that top: the bands meet where the tops cross.
    /// </summary>
    static void UnderTheTops(Fixture f, Entity roof)
    {
        var r = Roof.Resolve(roof, f.Model)!;
        var shape = RoofTop.ShapeOf(roof, f.Model)!;
        var thick = r.Thickness;
        var tops = shape.Planes.Where(p => p.Points.Count >= 3).Select(p =>
        {
            var n = VecMath.NewellNormal(p.Points).Normalized();
            if (n.Z < 0) n = -n;
            var d = Vec3.Dot(n, p.Points[0]);
            var lift = thick / Math.Cos(p.Pitch * Math.PI / 180);
            return (Func<Vec2, double>)(xy => (d - n.X * xy.X - n.Y * xy.Y) / n.Z + lift);
        }).ToList();
        double Top(Vec2 xy) => tops.Min(t => t(xy));
        var g = f.Session.Geometry(roof.Id)!;
        var bands = g.Parts.Where(p => p.Key is "deck" or "covering" || p.Key?.StartsWith("layer:") == true).ToList();
        Assert.NotEmpty(bands);
        // The corners its faces use (a clipped solid may keep the corners its cuts took off, unused).
        var corners = bands.SelectMany(p => p.Solid.Faces.SelectMany(x => x.Outer).Select(k => p.Solid.Vertices[k])).ToList();
        // At the eaves (the roof's edge in plan) planes of other pitches stand as their fascias are, each its own height: left out.
        var hull = Polygon2.ConvexHull(corners.Select(v => v.Xy));
        bool OnEdge(Vec2 q) => Enumerable.Range(0, hull.Length).Any(k =>
        {
            var (a, b) = (hull[k], hull[(k + 1) % hull.Length]);
            var d = (b - a).Normalized();
            var t = Math.Clamp(Vec2.Dot(q - a, d), 0, (b - a).Length);
            return (a + d * t - q).Length < 1e-3;
        });
        foreach (var v in corners.Where(v => !OnEdge(v.Xy))) Assert.True(v.Z <= Top(v.Xy) + 1e-6, $"{v} stands {(v.Z - Top(v.Xy)) * 1000:0.#} mm above the roof's top");
        var highest = corners.MaxBy(v => v.Z);
        Assert.Equal(Top(highest.Xy), highest.Z, 6);
    }

    [Fact]
    public void A_gable_roof_of_two_pitches_meets_on_its_true_ridge()
    {
        var (f, roof) = Make(new JsonArray(new JsonObject { ["pitch"] = 30 }, new JsonObject { ["kind"] = "gable" }, new JsonObject { ["pitch"] = 45 }, new JsonObject { ["kind"] = "gable" }));
        UnderTheTops(f, roof);
    }

    [Fact]
    public void A_hip_roof_of_two_pitches_meets_on_its_true_ridge_and_hips()
    {
        var (f, roof) = Make(new JsonArray(new JsonObject { ["pitch"] = 30 }, new JsonObject { ["pitch"] = 45 }, new JsonObject { ["pitch"] = 30 }, new JsonObject { ["pitch"] = 45 }));
        UnderTheTops(f, roof);
    }

    /// <summary>
    /// Framed, of two pitches: the rafters of both sides end in plumb faces on one ridge line in plan (the user's rule: rafters end in
    /// vertical faces at the ridge and the eave and meet on the ridge line), and the boards over them meet on their true joint.
    /// </summary>
    [Fact]
    public void A_framed_gable_of_two_pitches_keeps_its_rafters_meeting_on_the_ridge_line()
    {
        var f = new Fixture();
        var id = (string)f.Run("architecture.addRoof", new JsonObject { ["storeyId"] = f.Storey, ["points"] = House, ["style"] = "traditional_campie" })!["id"]!;
        f.Run("architecture.updateRoof", new JsonObject
        {
            ["id"] = id, ["structure"] = "rafters",
            ["edges"] = new JsonArray(new JsonObject { ["pitch"] = 30 }, new JsonObject { ["kind"] = "gable" }, new JsonObject { ["pitch"] = 45 }, new JsonObject { ["kind"] = "gable" }),
        });
        var g = f.Session.Geometry(id)!;
        var rafters = g.Parts.Where(p => p.Key?.StartsWith("timber:rafter:") == true).Select(p => p.Solid).ToList();
        Assert.NotEmpty(rafters);
        // Each side's rafters' ends at the ridge: the south ones' highest y, the north ones' lowest, one line, their faces there plumb.
        var south = rafters.Where(x => x.Vertices.Average(v => v.Y) < 3).ToList();
        var north = rafters.Except(south).ToList();
        Assert.NotEmpty(south);
        Assert.NotEmpty(north);
        var ridge = south.Select(x => x.Vertices.Max(v => v.Y)).Distinct(new Tolerant()).Single();
        Assert.Equal(ridge, north.Select(x => x.Vertices.Min(v => v.Y)).Distinct(new Tolerant()).Single(), 6);
        foreach (var x in south)
            Assert.Contains(x.Faces, face => Math.Abs(face.Normal.Z) < 1e-9 && face.Outer.All(k => Math.Abs(x.Vertices[k].Y - ridge) < 1e-6));
        UnderTheTops(f, f.Model.Get(id)!);
    }

    sealed class Tolerant : IEqualityComparer<double>
    {
        public bool Equals(double a, double b) => Math.Abs(a - b) < 1e-6;
        public int GetHashCode(double v) => 0;
    }

    [Fact]
    public void A_roof_of_one_pitch_keeps_its_bands_as_they_were()
    {
        var (f, roof) = Make(new JsonArray(new JsonObject { ["pitch"] = 35 }, new JsonObject { ["pitch"] = 35 }, new JsonObject { ["pitch"] = 35 }, new JsonObject { ["pitch"] = 35 }));
        UnderTheTops(f, roof);
        // No joint of its own: its bands are the plain plumb-cut prisms (no cut faces).
        var g = f.Session.Geometry(roof.Id)!;
        Assert.DoesNotContain(g.Parts.Where(p => p.Key is "deck" or "covering").SelectMany(p => p.Solid.Faces), x => x.Tag == "cut");
    }
}
