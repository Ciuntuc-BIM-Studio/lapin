using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Text.Json.Nodes;
using Lapin.Architecture;
using Lapin.Geometry;
using Lapin.Platform;
using Lapin.Scan;
using Xunit.Abstractions;
using static Lapin.Engine.Tests.PointCloudSamples;

namespace Lapin.Engine.Tests;

/// <summary>
/// Scan to BIM, stage S0 (docs/plan-scan-to-bim.md, decision 1691): the deviation of an element from a linked cloud. Clouds
/// sampled here from a known wall's own faces with Gaussian noise (σ = 3 mm): the deviation is the noise's and the verdict ok,
/// the coverage whole; the same cloud 30 mm off the wall: 30 mm and check; a hole of 1 m × 1 m in one face: the coverage
/// drops by its share; a wall between two others on a floor (decision 1695): its ends and bottom, touching them, left out of
/// the coverage, which is then whole when both sides are scanned and a little under half, with a note, from one side; a link in millimetres, calibrated, turned, moved and cropped: its points measured where they stand in
/// the project; no cloud, or none near: said so.
/// </summary>
public class ScanDeviationTests(ITestOutputHelper output)
{
    static ScanDeviationTests() => PointCloudSamples.UseOwnCache();

    const double Sigma = 0.003;

    static Fixture F() => new(new ArchitectureModule(), new ScanModule());

    /// <summary>A wall 4 m long, 2.5 m high, along x from the origin.</summary>
    static string Wall(Fixture f, double x0 = 0) => f.Wall(x0, 0, x0 + 4, 0, height: 2.5);

    static ScanSurface Surface(Fixture f, string id) => ScanSurface.Of(f.Session.Geometry(id), 0.1)!;

    static double Gauss(Random r) => Math.Sqrt(-2 * Math.Log(1 - r.NextDouble())) * Math.Cos(2 * Math.PI * r.NextDouble());

    /// <summary>
    /// Points over the wall's outer faces (those <paramref name="face"/> keeps), <paramref name="density"/> a square metre at
    /// random, each moved by Gaussian noise of <see cref="Sigma"/> on every axis and then by <paramref name="shift"/>; those
    /// <paramref name="drop"/> says are left out. World coordinates.
    /// </summary>
    static List<Vec3> Sample(ScanSurface s, double density, Func<Tri, bool>? face = null, Vec3? shift = null, Func<Tri, Vec3, bool>? drop = null, int seed = 7)
    {
        var r = new Random(seed);
        var o = new List<Vec3>();
        for (var t = 0; t < s.Tris.Length; t++)
        {
            if (s.Internal[t]) continue;
            var tr = s.Tris[t];
            if (face != null && !face(tr)) continue;
            var want = ScanSurface.AreaOf(tr) * density;
            var n = (int)want + (r.NextDouble() < want - Math.Floor(want) ? 1 : 0);
            for (var i = 0; i < n; i++)
            {
                double u = r.NextDouble(), v = r.NextDouble();
                if (u + v > 1) (u, v) = (1 - u, 1 - v);
                var p = tr.A + (tr.B - tr.A) * u + (tr.C - tr.A) * v + s.Origin;
                if (drop != null && drop(tr, p)) continue;
                o.Add(p + new Vec3(Gauss(r), Gauss(r), Gauss(r)) * Sigma + (shift ?? new Vec3(0, 0, 0)));
            }
        }
        return o;
    }

    /// <summary>A cloud linked by its bytes (a binary PLY), waited for until indexed.</summary>
    static string Link(Fixture f, IEnumerable<Vec3> pts, string name, JsonObject? placement = null)
    {
        var bytes = PlyBinary(pts.Select(p => new P(p.X, p.Y, p.Z, 200, 200, 200)).ToList());
        var r = (JsonObject)f.Run("pointcloud.link", new JsonObject { ["name"] = name, ["data"] = Convert.ToBase64String(bytes), ["placement"] = placement ?? new JsonObject { ["mode"] = "origin", ["units"] = "m" } })!;
        var id = (string)r["id"]!;
        WaitIndexed(f, id);
        f.Session.TakeDeliveries();
        return id;
    }

    static JsonObject Deviation(Fixture f, string id, JsonObject? extra = null)
    {
        var a = new JsonObject { ["ids"] = new JsonArray(id) };
        if (extra != null) foreach (var (k, v) in extra) a[k] = v?.DeepClone();
        var r = (JsonObject)f.Session.Query("scan.deviation", a)!;
        return (JsonObject)r["elements"]![0]!;
    }

    static double D(JsonObject o, string k) => double.Parse(o[k]!.ToJsonString(), System.Globalization.CultureInfo.InvariantCulture);
    static string Notes(JsonObject o) => string.Join(" | ", o["notes"]!.AsArray().Select(n => (string?)n));

    [Fact]
    public void A_cloud_sampled_from_the_wall_deviates_by_its_noise_and_covers_it()
    {
        var f = F();
        var wall = Wall(f);
        var s = Surface(f, wall);
        Link(f, Sample(s, 6000), "wall.ply");
        var e = Deviation(f, wall);
        output.WriteLine(e.ToJsonString());
        Assert.True(D(e, "points") > 100_000, Notes(e));
        // |N(0, σ)| in 3D noise, along the face's normal: its mean σ·√(2/π) ≈ 2.4 mm, its 95th percentile 1.96 σ ≈ 5.9 mm.
        Assert.InRange(D(e, "mean"), 0.0018, 0.0032);
        Assert.InRange(D(e, "p95"), 0.0045, 0.0075);
        Assert.InRange(D(e, "median"), 0.0015, 0.0028);
        Assert.InRange(D(e, "max"), 0.008, 0.02);
        Assert.Equal("ok", (string?)e["verdict"]);
        Assert.InRange(D(e, "within"), 0.999, 1);
        Assert.InRange(D(e, "coverage"), 0.99, 1);
        // The wall's whole outer surface: 2 × 4 × 2.5 and its top, bottom and ends, the faces between its layers left out.
        var t = s.Max.Y - s.Min.Y;
        Assert.Equal(2 * 4 * 2.5 + 2 * 4 * t + 2 * 2.5 * t, D(e, "area"), 2);
    }

    [Fact]
    public void The_same_cloud_30_mm_off_the_wall_is_checked()
    {
        var f = F();
        var wall = Wall(f);
        var s = Surface(f, wall);
        // The two long faces' points, moved 30 mm across the wall: one face's 30 mm out, the other's 30 mm in.
        Link(f, Sample(s, 4000, tr => Math.Abs(tr.Normal.Y) > 0.9, new Vec3(0, 0.03, 0)), "shifted.ply");
        var e = Deviation(f, wall);
        output.WriteLine(e.ToJsonString());
        Assert.InRange(D(e, "mean"), 0.028, 0.032);
        Assert.InRange(D(e, "median"), 0.028, 0.032);
        Assert.True(D(e, "p95") > 0.02);
        Assert.Equal("check", (string?)e["verdict"]);
        Assert.InRange(D(e, "within"), 0, 0.05);

        // A tolerance of 4 cm, one undo step: the same points are ok.
        f.Run("scan.setOptions", new JsonObject { ["tolerance"] = 0.04 });
        Assert.Equal(0.04, (double)f.Session.Query("scan.options", new JsonObject())!["tolerance"]!);
        Assert.Equal("ok", (string?)Deviation(f, wall)["verdict"]);
        f.Session.Undo();
        Assert.Equal(0.02, (double)f.Session.Query("scan.options", new JsonObject())!["tolerance"]!);
        Assert.Throws<CommandException>(() => f.Run("scan.setOptions", new JsonObject { ["tolerance"] = 2 }));

        // The colour map's points: signed by the face's normal, out + and in −, about 30 mm each.
        var pts = (JsonObject)f.Session.Query("scan.deviationPoints", new JsonObject { ["id"] = wall, ["max"] = 5000 })!;
        Assert.InRange((int)pts["count"]!, 4500, 5000);
        Assert.True((int)pts["total"]! > 5000);
        var d = MemoryMarshal.Cast<byte, float>(Convert.FromBase64String((string)pts["distances"]!)).ToArray();
        var xyz = MemoryMarshal.Cast<byte, float>(Convert.FromBase64String((string)pts["positions"]!)).ToArray();
        Assert.Equal((int)pts["count"]!, d.Length);
        Assert.Equal(3 * d.Length, xyz.Length);
        var origin = pts["origin"]!.AsArray().Select(v => (double)v!).ToArray();
        for (var i = 0; i < d.Length; i += 97)
        {
            Assert.InRange(Math.Abs(d[i]), 0.015, 0.045);
            // Out on the +y side, in on the −y side: the point's y (from the wall's middle) says which.
            var y = xyz[3 * i + 1] + origin[1];
            Assert.Equal(Math.Sign(y), Math.Sign(d[i]));
        }
        Assert.True((double)pts["min"]! < -0.02 && (double)pts["max"]! > 0.02);
    }

    [Fact]
    public void A_hole_in_one_face_lowers_the_coverage_by_its_share()
    {
        var f = F();
        var wall = Wall(f);
        var s = Surface(f, wall);
        var z0 = s.Origin.Z + s.Min.Z;
        // No points on the +y face over 1 m × 1 m.
        Link(f, Sample(s, 6000, drop: (tr, p) => tr.Normal.Y > 0.9 && p.X is > 1.5 and < 2.5 && p.Z - z0 is > 0.75 and < 1.75), "hole.ply");
        var e = Deviation(f, wall);
        output.WriteLine(e.ToJsonString());
        var share = 1 / D(e, "area");
        // A sample within the tolerance of the hole's edge is still supported: the hole counts (1 − 2·0.02)² m².
        Assert.InRange(1 - D(e, "coverage"), 0.85 * share, 1.02 * share);
        Assert.Equal("ok", (string?)e["verdict"]);
    }

    [Fact]
    public void A_link_in_millimetres_calibrated_turned_moved_and_cropped_is_measured_where_it_stands()
    {
        var f = F();
        var wall = Wall(f);
        var s = Surface(f, wall);
        // The project's points into the file: offset (10, 5, 0.5), turned 30°, in millimetres calibrated by 2 (0.002 m a unit).
        const double K = 0.002, Turn = 30 * Math.PI / 180;
        var off = new Vec3(10, 5, 0.5);
        Vec3 ToFile(Vec3 p)
        {
            var q = p - off;
            return new Vec3((Math.Cos(Turn) * q.X + Math.Sin(Turn) * q.Y) / K, (-Math.Sin(Turn) * q.X + Math.Cos(Turn) * q.Y) / K, q.Z / K);
        }
        // The wall stands in the project at the origin; its cloud is the wall's own, written where the placement takes it back from.
        var placement = new JsonObject { ["mode"] = "origin", ["units"] = "mm", ["scale"] = 2, ["rotation"] = 30, ["offset"] = new JsonArray(10, 5, 0.5) };
        var link = Link(f, Sample(s, 4000).Select(ToFile), "placed.ply", placement);
        var e = Deviation(f, wall);
        output.WriteLine(e.ToJsonString());
        Assert.InRange(D(e, "mean"), 0.0015, 0.0035);
        Assert.Equal("ok", (string?)e["verdict"]);
        Assert.InRange(D(e, "coverage"), 0.98, 1);
        var all = D(e, "points");

        // Cropped to the wall's first 2 m: about half its points and its surface.
        f.Run("pointcloud.crop", new JsonObject { ["id"] = link, ["crop"] = new JsonObject { ["center"] = new JsonArray(1, 0, 1.25), ["size"] = new JsonArray(2, 2, 4), ["rotation"] = 0 } });
        var c = Deviation(f, wall);
        output.WriteLine(c.ToJsonString());
        Assert.InRange(D(c, "points") / all, 0.42, 0.58);
        Assert.InRange(D(c, "coverage"), 0.42, 0.58);
        Assert.InRange(D(c, "mean"), 0.0015, 0.0035);

        // Hidden, it is not measured unless named.
        f.Run("link.update", new JsonObject { ["id"] = link, ["visible"] = false });
        var hidden = Deviation(f, wall);
        Assert.Equal("none", (string?)hidden["verdict"]);
        Assert.Contains("No point cloud is shown", Notes(hidden));
        Assert.Equal(D(c, "points"), D(Deviation(f, wall, new JsonObject { ["links"] = new JsonArray(link) }), "points"));
    }

    [Fact]
    public void No_cloud_or_no_points_near_is_said()
    {
        var f = F();
        var wall = Wall(f);
        var none = Deviation(f, wall);
        Assert.Equal("none", (string?)none["verdict"]);
        Assert.Equal(0, (int)none["points"]!);
        Assert.Contains("No point cloud is linked", Notes(none));

        var s = Surface(f, wall);
        Link(f, Sample(s, 500), "near.ply");
        var far = Wall(f, 50);
        var e = Deviation(f, far);
        Assert.Equal("none", (string?)e["verdict"]);
        Assert.Contains("No scanned point lies within", Notes(e));
        // The radius is checked; an unknown element is said, not thrown.
        Assert.Throws<CommandException>(() => f.Session.Query("scan.deviation", new JsonObject { ["ids"] = new JsonArray(wall), ["radius"] = 2 }));
        Assert.Contains("Not in the model", Notes(Deviation(f, "nope")));
    }

    /// <summary>
    /// A wall between two others and standing on a floor (decision 1695): its ends and its bottom touch them, no scanner sees
    /// them, so the coverage counts its two sides and its top only.
    /// </summary>
    static (Fixture F, string Wall, ScanSurface S) Boxed()
    {
        var f = F();
        f.Run("architecture.addSlab", new JsonObject { ["storeyId"] = f.Storey, ["points"] = new JsonArray(new JsonArray(-1, -2), new JsonArray(5, -2), new JsonArray(5, 2), new JsonArray(-1, 2)) });
        f.Wall(0, -1.5, 0, 1.5, height: 2.5);
        f.Wall(4, -1.5, 4, 1.5, height: 2.5);
        var wall = Wall(f);
        return (f, wall, Surface(f, wall));
    }

    static JsonObject FaceOf(JsonObject e, string name) => (JsonObject)e["faces"]!.AsArray().First(x => (string?)x!["name"] == name)!;

    [Fact]
    public void A_wall_between_two_others_on_a_floor_scanned_on_both_sides_is_covered_whole()
    {
        var (f, wall, s) = Boxed();
        // What a scanner sees: its two long sides and its top.
        Link(f, Sample(s, 6000, tr => Math.Abs(tr.Normal.Y) > 0.9 || tr.Normal.Z > 0.9), "room.ply");
        var e = Deviation(f, wall);
        output.WriteLine(e.ToJsonString());
        foreach (var name in (string[])["exterior", "interior", "top"])
        {
            Assert.False((bool)FaceOf(e, name)["hidden"]!, name);
            Assert.InRange(D(FaceOf(e, name), "coverage"), 0.98, 1);
        }
        Assert.True((bool)FaceOf(e, "ends")["hidden"]!);
        Assert.True((bool)FaceOf(e, "bottom")["hidden"]!);
        Assert.InRange(D(e, "coverage"), 0.98, 1);
        // What can be scanned: the two sides between the walls and the top, under the whole surface.
        Assert.True(D(e, "scannableArea") < D(e, "area") - 0.5);
        Assert.InRange(D(e, "scannableArea"), 2 * 2.5 * 3.6, 2 * 2.5 * 4.4 + 4 * 0.5);
        Assert.DoesNotContain("one side only", Notes(e));
        Assert.Equal("ok", (string?)e["verdict"]);

        // Alone, the same points cover its sides and top but not its ends or bottom: the coverage is over the whole surface.
        var g = F();
        var lone = Wall(g);
        Link(g, Sample(Surface(g, lone), 6000, tr => Math.Abs(tr.Normal.Y) > 0.9 || tr.Normal.Z > 0.9), "lone.ply");
        var l = Deviation(g, lone);
        output.WriteLine(l.ToJsonString());
        Assert.False((bool)FaceOf(l, "ends")["hidden"]!);
        Assert.InRange(D(FaceOf(l, "ends"), "coverage"), 0, 0.2);
        Assert.True(D(l, "coverage") < D(e, "coverage") - 0.02);
    }

    [Fact]
    public void A_wall_scanned_from_one_side_says_so()
    {
        var (f, wall, s) = Boxed();
        // Only the −y side: the wall's right of its axis (drawn along +x), its exterior.
        Link(f, Sample(s, 6000, tr => tr.Normal.Y < -0.9), "one-side.ply");
        var e = Deviation(f, wall);
        output.WriteLine(e.ToJsonString());
        Assert.InRange(D(FaceOf(e, "exterior"), "coverage"), 0.98, 1);
        Assert.InRange(D(FaceOf(e, "interior"), "coverage"), 0, 0.02);
        // One side of the two and the top: a little under half.
        Assert.InRange(D(e, "coverage"), 0.4, 0.52);
        Assert.Contains("Scanned from one side only: the exterior face is", Notes(e));
        Assert.Equal("ok", (string?)e["verdict"]);
    }

    /// <summary>
    /// The measure's speed, timed apart from the parallel tests (<see cref="Scaling.Serial"/>): it spreads its work over every core, so
    /// the test classes running beside it, which share the cores, took it past its limit in CI (7.3 s pinned to 2 cores with heavy
    /// classes beside it, 1.9 s alone there). As <see cref="AttachColumnTests"/>' speed tests (issue #81).
    /// </summary>
    [Collection(Scaling.Serial)]
    public sealed class Speed(ITestOutputHelper output)
    {
        /// <summary>A wall with a million points round it is measured in well under a second (the measure alone, the octree read apart).</summary>
        [Fact]
        public void A_million_points_round_a_wall_are_measured_quickly()
        {
            var f = F();
            var wall = Wall(f);
            var s = Surface(f, wall);
            var pts = Sample(s, 1_000_000 / 21.0, seed: 3);
            var xyz = new float[3 * pts.Count];
            for (var i = 0; i < pts.Count; i++)
            {
                var p = pts[i] - s.Origin;
                xyz[3 * i] = (float)p.X; xyz[3 * i + 1] = (float)p.Y; xyz[3 * i + 2] = (float)p.Z;
            }
            // Warm: the first call compiles.
            ScanDeviation.Distances(s, xyz, 1000, 0.1);
            // The fastest of up to three runs: a burst of load from outside the process (a neighbour on a shared runner) can slow one.
            ScanDeviation.Stats stats = null!;
            double total = double.MaxValue;
            for (var run = 0; run < 3 && total >= 3; run++)
            {
                var clock = Stopwatch.StartNew();
                var (signed, index) = ScanDeviation.Distances(s, xyz, pts.Count, 0.1);
                var distances = clock.Elapsed.TotalSeconds;
                stats = ScanDeviation.Measure(s, xyz, signed, index, 0.02);
                total = Math.Min(total, clock.Elapsed.TotalSeconds);
                output.WriteLine($"{pts.Count:N0} points: distances {distances:0.000} s, with the statistics and coverage {clock.Elapsed.TotalSeconds:0.000} s; {stats}");
            }
            Assert.True(pts.Count > 900_000);
            Assert.InRange(stats.Coverage, 0.99, 1);
            Assert.InRange(stats.Mean, 0.0018, 0.0032);
            Assert.True(total < 3, $"{total:0.00} s");
        }
    }
}
