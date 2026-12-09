using System.Diagnostics;
using System.Globalization;
using System.Runtime.InteropServices;
using System.Text.Json.Nodes;
using Lapin.Architecture;
using Lapin.Model;
using Lapin.Platform;
using Lapin.PointClouds;
using Lapin.Protocol;
using Lapin.Scan;
using Xunit.Abstractions;
using static Lapin.Engine.Tests.PointCloudSamples;

namespace Lapin.Engine.Tests;

/// <summary>
/// Scan to BIM, stage S1 (docs/plan-scan-to-bim.md): walls, slabs and levels detected in a scan, proposed as candidates and
/// accepted as native elements. A box room sampled here (interior 4 × 5 m, walls 20 cm, floor at 0 and ceiling at 2.70 m, Gaussian
/// noise σ = 3 mm): four walls 20 cm thick on their axes, the floor and the ceiling, each within 1 cm; the same seed the same
/// candidates; the room seen from inside only: four walls on the scan's edge, whose thickness the user gives; a wall 3° off the
/// others turned onto them with Manhattan; accepted as one undo step (walls of the project's type, joined at their corners,
/// each measured against the scan within the tolerance), refused twice, accepted again after an undo, rejected; a guest editor
/// may accept. The public-domain scans in ~/Documents/GitHub/_scan-data (Rosedown, Redwood; their SOURCE.md) give plausible
/// counts and walls that measure within the tolerance; the tests that need them say so and pass when they are absent.
/// </summary>
public class ScanDetectTests(ITestOutputHelper output)
{
    static ScanDetectTests() => PointCloudSamples.UseOwnCache();

    internal const double Sigma = 0.003, T = 0.2, H = 2.7;

    internal static double Gauss(Random r) => Math.Sqrt(-2 * Math.Log(1 - r.NextDouble())) * Math.Cos(2 * Math.PI * r.NextDouble());

    /// <summary>A rectangle in space sampled at random, <paramref name="density"/> a square metre, with noise: corner o, sides e1 and e2.</summary>
    internal static void Patch(List<(double X, double Y, double Z)> o, Random r, (double, double, double) at, (double, double, double) e1, (double, double, double) e2, double density,
        Func<double, double, double, bool>? skip = null)
    {
        var (ox, oy, oz) = at;
        var area = Len(e1) * Len(e2);
        var n = (int)(area * density);
        for (var i = 0; i < n; i++)
        {
            double u = r.NextDouble(), v = r.NextDouble();
            double x = ox + u * e1.Item1 + v * e2.Item1, y = oy + u * e1.Item2 + v * e2.Item2, z = oz + u * e1.Item3 + v * e2.Item3;
            if (skip != null && skip(x, y, z)) continue;
            o.Add((x + Sigma * Gauss(r), y + Sigma * Gauss(r), z + Sigma * Gauss(r)));
        }
        static double Len((double X, double Y, double Z) v) => Math.Sqrt(v.X * v.X + v.Y * v.Y + v.Z * v.Z);
    }

    /// <summary>
    /// The room: interior faces of its four walls (x = 0 and 4, y = 0 and 5, 0–2.70 m), the floor and the ceiling; with
    /// <paramref name="outside"/>, their exterior faces 20 cm out too (from 0.30 m under the floor to 0.30 m over the ceiling).
    /// <paramref name="skew"/> turns the wall at y = 5 by that many degrees about its middle.
    /// </summary>
    static List<(double X, double Y, double Z)> Room(bool outside = true, int seed = 11, double density = 2500, double skew = 0)
    {
        var r = new Random(seed);
        var o = new List<(double, double, double)>();
        Patch(o, r, (0, 0, 0), (0, 5, 0), (0, 0, H), density);
        Patch(o, r, (4, 0, 0), (0, 5, 0), (0, 0, H), density);
        Patch(o, r, (0, 0, 0), (4, 0, 0), (0, 0, H), density);
        if (skew == 0) Patch(o, r, (0, 5, 0), (4, 0, 0), (0, 0, H), density);
        else
        {
            var a = skew * Math.PI / 180;
            double dx = 2 * Math.Cos(a), dy = 2 * Math.Sin(a);
            Patch(o, r, (2 - dx, 5 - dy, 0), (2 * dx, 2 * dy, 0), (0, 0, H), density);
        }
        Patch(o, r, (0, 0, 0), (4, 0, 0), (0, 5, 0), density);
        Patch(o, r, (0, 0, H), (4, 0, 0), (0, 5, 0), density);
        if (outside)
        {
            Patch(o, r, (-T, -T, -0.3), (0, 5 + 2 * T, 0), (0, 0, H + 0.6), density);
            Patch(o, r, (4 + T, -T, -0.3), (0, 5 + 2 * T, 0), (0, 0, H + 0.6), density);
            Patch(o, r, (-T, -T, -0.3), (4 + 2 * T, 0, 0), (0, 0, H + 0.6), density);
            Patch(o, r, (-T, 5 + T, -0.3), (4 + 2 * T, 0, 0), (0, 0, H + 0.6), density);
        }
        return o;
    }

    internal static float[] Floats(List<(double X, double Y, double Z)> pts)
    {
        var f = new float[3 * pts.Count];
        for (var i = 0; i < pts.Count; i++) { f[3 * i] = (float)pts[i].X; f[3 * i + 1] = (float)pts[i].Y; f[3 * i + 2] = (float)pts[i].Z; }
        return f;
    }

    /// <summary>A wall's axis as (offset, along x?): x = c for a wall along y, y = c for one along x.</summary>
    static (bool AlongY, double C, double From, double To) Axis(ScanDetect.Wall w)
    {
        var alongY = Math.Abs(w.B.Y - w.A.Y) > Math.Abs(w.B.X - w.A.X);
        return alongY
            ? (true, (w.A.X + w.B.X) / 2, Math.Min(w.A.Y, w.B.Y), Math.Max(w.A.Y, w.B.Y))
            : (false, (w.A.Y + w.B.Y) / 2, Math.Min(w.A.X, w.B.X), Math.Max(w.A.X, w.B.X));
    }

    [Fact]
    public void A_room_s_walls_floor_and_ceiling_are_found_within_a_centimetre()
    {
        var pts = Room();
        var clock = Stopwatch.StartNew();
        var r = ScanDetect.Run(Floats(pts), pts.Count);
        output.WriteLine($"{pts.Count} points, {r.Points.Count} thinned, {r.Planes.Count} planes, {clock.Elapsed.TotalSeconds:0.00} s");
        foreach (var w in r.Walls) output.WriteLine($"wall {w.A} → {w.B} t={w.Thickness:0.0000} base={w.Base:0.000} top={w.Top:0.000} conf={w.Confidence} p95={w.P95:0.0000} {string.Join(" ", w.Notes)}");
        foreach (var l in r.Levels) output.WriteLine($"level {l.Z:0.0000} {l.Kind} {l.Area:0.0} m²");

        // The levels: the floor at 0, the ceiling at 2.70.
        Assert.Equal(2, r.Levels.Count);
        Assert.Equal("floor", r.Levels[0].Kind);
        Assert.Equal(0, r.Levels[0].Z, 0.01);
        Assert.Equal("ceiling", r.Levels[1].Kind);
        Assert.Equal(H, r.Levels[1].Z, 0.01);

        // Four walls, 20 cm thick, on their axes 10 cm out of the interior, from the floor to the ceiling.
        Assert.Equal(4, r.Walls.Count);
        Assert.All(r.Walls, w =>
        {
            Assert.False(w.Single);
            Assert.Equal(T, w.Thickness!.Value, 0.01);
            Assert.Equal(0, w.Base, 0.01);
            Assert.Equal(H, w.Top, 0.01);
            Assert.True(w.Confidence >= 0.7, $"confidence {w.Confidence}");
            Assert.True(w.P95 <= 0.01, $"fit p95 {w.P95}");
        });
        var axes = r.Walls.Select(Axis).ToList();
        foreach (var (alongY, c) in new[] { (true, -T / 2), (true, 4 + T / 2), (false, -T / 2), (false, 5 + T / 2) })
        {
            var a = Assert.Single(axes, x => x.AlongY == alongY && Math.Abs(x.C - c) < 0.05);
            Assert.Equal(c, a.C, 0.01);
            // Along its whole length: to the exterior corners
            var (from, to) = alongY ? (-T, 5 + T) : (-T, 4 + T);
            // (the last few centimetres at a corner, whose normals turn, may go short: an accepted wall's end meets the other's axis)
            Assert.Equal(from, a.From, 0.03);
            Assert.Equal(to, a.To, 0.03);
        }
        // Each wall drawn with its exterior on the right of its axis: away from the room's middle.
        Assert.All(r.Walls, w =>
        {
            double dx = w.B.X - w.A.X, dy = w.B.Y - w.A.Y;
            double mx = (w.A.X + w.B.X) / 2 + dy, my = (w.A.Y + w.B.Y) / 2 - dx;
            Assert.True((mx - 2) * (mx - 2) + (my - 2.5) * (my - 2.5) > ((w.A.X + w.B.X) / 2 - 2) * ((w.A.X + w.B.X) / 2 - 2) + ((w.A.Y + w.B.Y) / 2 - 2.5) * ((w.A.Y + w.B.Y) / 2 - 2.5));
        });

        // The slabs: the floor (its top at 0, its thickness the type's) and the ceiling (its underside at 2.70).
        Assert.Equal(2, r.Slabs.Count);
        var floor = Assert.Single(r.Slabs, s => s.Top != null);
        Assert.Equal(0, floor.Top!.Value, 0.01);
        Assert.Null(floor.Bottom);
        Assert.Equal(20, floor.Area, 1.5);
        var ceiling = Assert.Single(r.Slabs, s => s.Top == null);
        Assert.Equal(H, ceiling.Bottom!.Value, 0.01);
        // Its outline the room's, within the cells' size.
        Assert.InRange(floor.Outline.Min(p => p.X), -0.1, 0.1);
        Assert.InRange(floor.Outline.Max(p => p.X), 3.9, 4.1);
        Assert.InRange(floor.Outline.Max(p => p.Y), 4.9, 5.1);
    }

    [Fact]
    public void The_same_points_give_the_same_candidates()
    {
        var pts = Room(seed: 5);
        var a = ScanDetect.Run(Floats(pts), pts.Count);
        var b = ScanDetect.Run(Floats(pts), pts.Count);
        Assert.Equal(a.Planes.Count, b.Planes.Count);
        Assert.Equal(a.Walls.Select(w => (w.A, w.B, w.Thickness)), b.Walls.Select(w => (w.A, w.B, w.Thickness)));
        Assert.Equal(a.Slabs.Select(s => (s.Top, s.Bottom, s.Area)), b.Slabs.Select(s => (s.Top, s.Bottom, s.Area)));
    }

    [Fact]
    public void A_room_seen_from_inside_has_four_walls_on_the_scan_s_edge()
    {
        var pts = Room(outside: false);
        var r = ScanDetect.Run(Floats(pts), pts.Count);
        foreach (var w in r.Walls) output.WriteLine($"wall {w.A} → {w.B} single={w.Single} {string.Join(" ", w.Notes)}");
        Assert.Equal(4, r.Walls.Count);
        Assert.All(r.Walls, w =>
        {
            Assert.True(w.Single);
            Assert.Null(w.Thickness);
            Assert.Contains(w.Notes, n => n.Contains("one side"));
            // Its line the face scanned, the wall's body to its right: outward.
            double dx = w.B.X - w.A.X, dy = w.B.Y - w.A.Y, l = Math.Sqrt(dx * dx + dy * dy);
            double mx = (w.A.X + w.B.X) / 2 + dy / l * 0.1, my = (w.A.Y + w.B.Y) / 2 - dx / l * 0.1;
            Assert.True(mx < 0 || mx > 4 || my < 0 || my > 5, $"the body of {w.A}→{w.B} lies inside");
        });
        var axes = r.Walls.Select(Axis).ToList();
        foreach (var (alongY, c) in new[] { (true, 0.0), (true, 4.0), (false, 0.0), (false, 5.0) })
            Assert.Equal(c, Assert.Single(axes, x => x.AlongY == alongY && Math.Abs(x.C - c) < 0.05).C, 0.01);
    }

    [Fact]
    public void Manhattan_turns_a_wall_a_few_degrees_off_onto_the_main_directions()
    {
        var pts = Room(outside: false, skew: 3);
        double Off(ScanDetect.Wall w) => Math.Abs(Math.Atan2(w.B.Y - w.A.Y, w.B.X - w.A.X) * 180 / Math.PI) % 90;
        double Worst(IEnumerable<ScanDetect.Wall> ws) => ws.Max(w => Math.Min(Off(w), 90 - Off(w)));
        var free = ScanDetect.Run(Floats(pts), pts.Count);
        Assert.InRange(Worst(free.Walls), 2.5, 3.5);
        var snapped = ScanDetect.Run(Floats(pts), pts.Count, new ScanDetect.Options { Manhattan = true });
        Assert.Equal(4, snapped.Walls.Count);
        Assert.True(Worst(snapped.Walls) < 0.05, $"worst {Worst(snapped.Walls)}°");
        Assert.Contains(snapped.Walls, w => Math.Abs(w.Snapped) > 2.5 && w.Notes.Any(n => n.Contains("main directions")));
    }

    // ---- The commands ----

    static Fixture F() => new(new ArchitectureModule(), new ScanModule());

    internal static string Link(Fixture f, IEnumerable<(double X, double Y, double Z)> pts, string name)
    {
        var bytes = PlyBinary(pts.Select(p => new P(p.X, p.Y, p.Z, 200, 200, 200)).ToList());
        var r = (JsonObject)f.Run("pointcloud.link", new JsonObject { ["name"] = name, ["data"] = Convert.ToBase64String(bytes), ["placement"] = new JsonObject { ["mode"] = "origin", ["units"] = "m" } })!;
        var id = (string)r["id"]!;
        var clock = Stopwatch.StartNew();
        while ((string?)f.Session.Query("pointcloud.status", new JsonObject { ["id"] = id })!["state"] != "ready")
        {
            Assert.True(clock.Elapsed < TimeSpan.FromSeconds(120), "the cloud was not indexed in time");
            Thread.Sleep(20);
        }
        f.Session.TakeDeliveries();
        return id;
    }

    internal static double D(JsonNode? n) => double.Parse(n!.ToJsonString(), CultureInfo.InvariantCulture);
    static int Count(Fixture f, string cls) => f.Model.OfClass(cls).Count();

    [Fact]
    public void Candidates_are_accepted_as_walls_and_floors_in_one_undo_step()
    {
        var f = F();
        var brick = f.Type("Brick 200", ("Brick", 0.2, true));
        var link = Link(f, Room(), "room.ply");

        var zones = (JsonObject)f.Session.Query("scan.zones", new JsonObject())!;
        output.WriteLine(zones.ToJsonString());
        var z = zones["links"]!.AsArray().Single()!;
        Assert.Equal(link, (string?)z["id"]);
        Assert.True((long)z["points"]! > 100_000);
        Assert.True((long)zones["storeys"]![0]!["points"]! > 0);

        var d = (JsonObject)f.Session.Query("scan.detect", new JsonObject { ["kinds"] = new JsonArray("wall", "slab") })!;
        output.WriteLine(d.ToJsonString());
        var cands = d["candidates"]!.AsArray().Select(x => (JsonObject)x!).ToList();
        var walls = cands.Where(c => (string?)c["kind"] == "wall").ToList();
        var slabs = cands.Where(c => (string?)c["kind"] == "slab").ToList();
        Assert.Equal(4, walls.Count);
        Assert.Equal(2, slabs.Count);
        Assert.All(walls, w => Assert.Equal(T, D(w["thickness"]), 0.01));
        Assert.All(walls, w => Assert.Equal("ok", (string?)w["deviation"]!["verdict"]));
        // Never the points: a candidate is its measures.
        Assert.DoesNotContain("positions", d.ToJsonString());
        Assert.Equal(2, d["levels"]!.AsArray().Count);

        // The preview: a wall's outline in plan, its thickness across its axis.
        var pv = (JsonObject)f.Session.Query("scan.preview", new JsonObject { ["candidates"] = new JsonArray((string)walls[0]["id"]!) })!;
        var item = pv["items"]![0]!;
        Assert.Equal(4, item["outline"]!.AsArray().Count);
        Assert.Equal(T, D(item["thickness"]), 0.01);

        // Nothing in the model yet.
        Assert.Equal(0, Count(f, IfcClass.Wall));
        var ids = new JsonArray([.. cands.Select(c => (JsonNode)(string)c["id"]!)]);
        var accepted = (JsonObject)f.Run("scan.accept", new JsonObject { ["candidates"] = ids.DeepClone() })!;
        output.WriteLine(accepted.ToJsonString());
        Assert.Equal(4, Count(f, IfcClass.Wall));
        Assert.Equal(2, Count(f, IfcClass.Slab));
        var els = accepted["elements"]!.AsArray().Select(x => (JsonObject)x!).ToList();
        Assert.Equal(6, els.Count);
        foreach (var e in els.Where(e => (string?)e["kind"] == "wall"))
        {
            // Of the project's 200 mm type, measured against the scan within the tolerance.
            Assert.Equal(brick, (string?)e["type"]);
            Assert.Equal("ok", (string?)e["deviation"]!["verdict"]);
            Assert.True(D(e["deviation"]!["p95"]) <= 0.02);
        }
        // Joined at their corners: each wall's ends meet two others.
        var walled = f.Model.OfClass(IfcClass.Wall).ToList();
        Assert.Equal(4, f.Model.Relations.Count(r => r.Class == IfcClass.RelConnectsPathElements));
        // The floor's top at the scanned floor.
        var floor = f.Model.OfClass(IfcClass.Slab).OrderBy(s => s.Num("offset")).First();
        Assert.Equal(0, floor.Num("offset"), 0.01);
        // Checked as scan.deviation measures it: the same.
        var again = (JsonObject)f.Session.Query("scan.deviation", new JsonObject { ["ids"] = new JsonArray([.. walled.Select(w => (JsonNode)w.Id)]) })!;
        Assert.All(again["elements"]!.AsArray(), e => Assert.Equal("ok", (string?)e!["verdict"]));

        // Twice: refused while the elements stand.
        Assert.Throws<CommandException>(() => f.Run("scan.accept", new JsonObject { ["candidates"] = ids.DeepClone() }));
        // One undo step takes all six away; accepted again after it.
        f.Session.Undo();
        Assert.Equal(0, Count(f, IfcClass.Wall));
        Assert.Equal(0, Count(f, IfcClass.Slab));
        f.Run("scan.accept", new JsonObject { ["candidates"] = new JsonArray(walls[0]["id"]!.DeepClone()) });
        Assert.Equal(1, Count(f, IfcClass.Wall));

        // Rejected: gone from the session, the model untouched.
        var r2 = (JsonObject)f.Session.Query("scan.reject", new JsonObject { ["candidates"] = new JsonArray(walls[1]["id"]!.DeepClone()) })!;
        Assert.Equal(1, (int)r2["rejected"]!);
        Assert.Throws<CommandException>(() => f.Run("scan.accept", new JsonObject { ["candidates"] = new JsonArray(walls[1]["id"]!.DeepClone()) }));
        Assert.Equal(1, Count(f, IfcClass.Wall));
    }

    [Fact]
    public void Walls_seen_from_one_side_ask_for_their_thickness_once_a_batch()
    {
        var f = F();
        f.Type("Brick 300", ("Brick", 0.3, true));
        Link(f, Room(outside: false), "inside.ply");
        var d = (JsonObject)f.Session.Query("scan.detect", new JsonObject { ["kinds"] = new JsonArray("wall") })!;
        var ids = new JsonArray([.. d["candidates"]!.AsArray().Select(c => (JsonNode)(string)c!["id"]!)]);
        Assert.Equal(4, ids.Count);
        Assert.All(d["candidates"]!.AsArray(), c => Assert.True((bool)c!["single"]!));
        var ex = Assert.Throws<CommandException>(() => f.Run("scan.accept", new JsonObject { ["candidates"] = ids.DeepClone() }));
        Assert.Contains("exteriorThickness", ex.Message);
        var r = (JsonObject)f.Run("scan.accept", new JsonObject { ["candidates"] = ids.DeepClone(), ["exteriorThickness"] = 0.3 })!;
        output.WriteLine(r.ToJsonString());
        Assert.Equal(4, Count(f, IfcClass.Wall));
        // Laid behind the face scanned: the interior faces stay where the scan has them, so the walls measure within the tolerance.
        Assert.All(r["elements"]!.AsArray(), e => Assert.True(D(e!["deviation"]!["p95"]) <= 0.02, e.ToJsonString()));
        // The axes 15 cm out of the room.
        foreach (var w in f.Model.OfClass(IfcClass.Wall))
        {
            var s = w.Attrs["start"]!.AsArray().Select(v => D(v)).ToArray();
            var e = w.Attrs["end"]!.AsArray().Select(v => D(v)).ToArray();
            var alongY = Math.Abs(e[1] - s[1]) > Math.Abs(e[0] - s[0]);
            var c = alongY ? (s[0] + e[0]) / 2 : (s[1] + e[1]) / 2;
            Assert.Contains(new[] { -0.15, 4.15, 5.15 }, x => Math.Abs(x - c) < 0.01);
        }
    }

    [Fact]
    public void The_assistants_changeset_accepts_candidates_beside_its_values_in_one_edit_batch_one_undo_step()
    {
        // Scan to BIM, S3: the assistant only proposes; Apply in its changeset sends the values it proposed and the ticked
        // candidates (scan.accept, with the user's corrections) as one edit.batch: one undo step for all of it.
        var f = F();
        f.Type("Brick 200", ("Brick", 0.2, true));
        var marker = f.Wall(20, 0, 24, 0);
        Link(f, Room(), "room.ply");
        var d = (JsonObject)f.Session.Query("scan.detect", new JsonObject { ["kinds"] = new JsonArray("wall", "slab") })!;
        var walls = d["candidates"]!.AsArray().Where(c => (string?)c!["kind"] == "wall").Select(c => (string)c!["id"]!).ToList();
        Assert.Equal(4, walls.Count);
        var before = Count(f, IfcClass.Wall);
        // Three walls ticked, the user's "walls are 30 cm here" on one of them; a value on the wall already there.
        var steps = new JsonArray(
            new JsonObject { ["command"] = "element.setParam", ["args"] = new JsonObject { ["ids"] = new JsonArray(marker), ["pset"] = "Pset_WallCommon", ["name"] = "FireRating", ["value"] = "EI60" } },
            new JsonObject
            {
                ["command"] = "scan.accept",
                ["args"] = new JsonObject
                {
                    ["candidates"] = new JsonArray([.. walls.Take(3).Select(x => (JsonNode)x)]),
                    ["overrides"] = new JsonObject { [walls[0]] = new JsonObject { ["thickness"] = 0.3 } },
                    ["createTypes"] = true,
                },
            });
        var r = f.Run("edit.batch", new JsonObject { ["steps"] = steps, ["label"] = "Elements from the scan" })!.AsArray();
        Assert.Equal(before + 3, Count(f, IfcClass.Wall));
        var made = r[1]!["elements"]!.AsArray();
        Assert.Equal(3, made.Count);
        // The 30 cm wall got a type of its own (the user agreed to new types); the others the project's 200 mm.
        var first = made.Single(e => (string?)e!["candidate"] == walls[0])!;
        Assert.Contains("300", f.Model.Get((string)first["type"]!)!.Name);
        // One undo takes the walls and the value away together.
        f.Session.Undo();
        Assert.Equal(before, Count(f, IfcClass.Wall));
        Assert.DoesNotContain("EI60", f.Model.Get(marker)!.Attrs.ToJsonString());
        // The candidates are still held: proposed again after the undo, they are made again.
        f.Run("edit.batch", new JsonObject { ["steps"] = new JsonArray(new JsonObject { ["command"] = "scan.accept", ["args"] = new JsonObject { ["candidates"] = new JsonArray(walls[3]) } }) });
        Assert.Equal(before + 1, Count(f, IfcClass.Wall));
    }

    [Fact]
    public void A_guest_editor_may_accept_and_a_viewer_may_not()
    {
        JsonObject Call(string command) => new() { ["command"] = command, ["args"] = new JsonObject { ["candidates"] = new JsonArray("x") } };
        Assert.Null(EngineDispatcher.AllowedRemote("doc.execute", Call("scan.accept"), "editor"));
        Assert.NotNull(EngineDispatcher.AllowedRemote("doc.execute", Call("scan.accept"), "viewer"));
        foreach (var q in new[] { "scan.detect", "scan.zones", "scan.preview", "scan.reject" })
            Assert.Null(EngineDispatcher.AllowedRemote("doc.query", new JsonObject { ["name"] = q, ["args"] = new JsonObject() }, "editor"));
    }

    // ---- The public-domain scans (docs/plan-scan-to-bim.md, S0) ----

    internal static readonly string Data = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), "Documents", "GitHub", "_scan-data");

    /// <summary>
    /// A scan's points thinned on a 2 cm voxel as read (the first point of each cell), relative to its least corner, kept beside
    /// the data (<c>.cache</c>) so it is read once: a LAZ of hundreds of millions of points takes minutes.
    /// </summary>
    internal static (float[] Xyz, int Count, double[] Origin)? Thinned(string relative, double density = 0.02)
    {
        var file = Path.Combine(Data, relative);
        if (!File.Exists(file)) return null;
        var cache = Path.Combine(Data, ".cache", relative.Replace('/', '-') + $"-{density * 1000:0}mm.bin");
        if (File.Exists(cache) && File.GetLastWriteTimeUtc(cache) >= File.GetLastWriteTimeUtc(file))
        {
            var bytes = File.ReadAllBytes(cache);
            var origin = MemoryMarshal.Cast<byte, double>(bytes.AsSpan(0, 24)).ToArray();
            var xyz = MemoryMarshal.Cast<byte, float>(bytes.AsSpan(24)).ToArray();
            return (xyz, xyz.Length / 3, origin);
        }
        var reader = PointReaders.Open(new FileSource(file));
        var b = reader.Header.Bounds!;
        var seen = new HashSet<long>();
        var o = new List<float>();
        var inv = 1 / density;
        foreach (var batch in reader.Read())
            for (var i = 0; i < batch.Count; i++)
            {
                float x = (float)(batch.X[i] - b[0]), y = (float)(batch.Y[i] - b[1]), z = (float)(batch.Z[i] - b[2]);
                if (seen.Add(ScanPoints.Key((long)Math.Floor(x * inv), (long)Math.Floor(y * inv), (long)Math.Floor(z * inv)))) { o.Add(x); o.Add(y); o.Add(z); }
            }
        var arr = o.ToArray();
        Directory.CreateDirectory(Path.GetDirectoryName(cache)!);
        using (var w = File.Create(cache))
        {
            w.Write(MemoryMarshal.AsBytes(new[] { b[0], b[1], b[2] }.AsSpan()));
            w.Write(MemoryMarshal.AsBytes(arr.AsSpan()));
        }
        return (arr, arr.Length / 3, [b[0], b[1], b[2]]);
    }

    void Report(string what, ScanDetect.Result r)
    {
        output.WriteLine($"{what}: {r.Points.Count:N0} points at 2 cm, {r.Planes.Count} planes, {r.Levels.Count} levels, {r.Walls.Count} walls ({r.Walls.Count(w => w.Single)} from one side), {r.Slabs.Count} slabs, {r.Seconds:0.0} s");
        foreach (var l in r.Levels) output.WriteLine($"  level {l.Z:0.000} {l.Kind} {l.Area:0.0} m²");
        foreach (var w in r.Walls.Take(30)) output.WriteLine($"  wall {w.Length:0.00} m t={(w.Thickness is { } t ? $"{t:0.000}" : "?")} h={w.Height:0.00} conf={w.Confidence} p95={w.P95:0.000}");
    }

    [Fact]
    public void Rosedown_s_dining_room_gives_its_walls_floor_and_ceiling()
    {
        var clock = Stopwatch.StartNew();
        if (Thinned("rosedown/dining-room.laz") is not { } scan) { output.WriteLine($"No {Data}/rosedown/dining-room.laz: skipped."); return; }
        output.WriteLine($"read and thinned in {clock.Elapsed.TotalSeconds:0.0} s");
        var r = ScanDetect.Run(scan.Xyz, scan.Count);
        Report("dining room", r);
        // A room: a floor under a ceiling 2.5–6 m over it, and at least three walls about it, each at least a metre long.
        var floor = r.Levels.Where(l => l.Kind == "floor").OrderByDescending(l => l.Area).First();
        var ceiling = r.Levels.Where(l => l.Kind == "ceiling").OrderByDescending(l => l.Area).First();
        Assert.InRange(ceiling.Z - floor.Z, 2.5, 6);
        Assert.InRange(r.Walls.Count(w => w.Length >= 1 && w.Height >= 1.5), 3, 60);
        Assert.InRange(r.Slabs.Count, 1, 40);
        Assert.True(r.Seconds < 120, $"{r.Seconds} s");
    }

    [Fact]
    public void Rosedown_s_house_gives_plausible_walls_and_levels()
    {
        var clock = Stopwatch.StartNew();
        if (Thinned("rosedown/house.laz") is not { } scan) { output.WriteLine($"No {Data}/rosedown/house.laz: skipped."); return; }
        output.WriteLine($"read and thinned in {clock.Elapsed.TotalSeconds:0.0} s");
        var r = ScanDetect.Run(scan.Xyz, scan.Count);
        Report("house", r);
        Assert.InRange(r.Walls.Count(w => w.Length >= 2), 4, 400);
        Assert.InRange(r.Levels.Count, 2, 200);
        // Timed alone about 80–100 s (a whole building at once; a zone at a time is meant): only a run that hangs fails here.
        Assert.True(r.Seconds < 900, $"{r.Seconds} s");
    }

    [Fact]
    public void Redwood_s_bedroom_and_loft_give_rooms()
    {
        foreach (var name in new[] { "redwood/bedroom-lidar.ply", "redwood/loft-lidar.ply" })
        {
            if (Thinned(name) is not { } scan) { output.WriteLine($"No {Data}/{name}: skipped."); continue; }
            var r = ScanDetect.Run(scan.Xyz, scan.Count);
            Report(name, r);
            Assert.Contains(r.Levels, l => l.Kind == "floor");
            Assert.InRange(r.Walls.Count(w => w.Length >= 1), 2, 200);
        }
    }

    /// <summary>The dining room linked as a cloud (its 2 cm points), detected through the commands, its walls accepted and measured.</summary>
    [Fact]
    public void Rosedown_s_dining_room_s_accepted_walls_stand_on_the_scan()
    {
        if (Thinned("rosedown/dining-room.laz") is not { } scan) { output.WriteLine($"No {Data}/rosedown/dining-room.laz: skipped."); return; }
        var f = F();
        var pts = new List<(double, double, double)>(scan.Count);
        for (var i = 0; i < scan.Count; i++) pts.Add((scan.Xyz[3 * i], scan.Xyz[3 * i + 1], scan.Xyz[3 * i + 2]));
        var clock = Stopwatch.StartNew();
        Link(f, pts, "dining-room.ply");
        output.WriteLine($"linked and indexed {scan.Count:N0} points in {clock.Elapsed.TotalSeconds:0.0} s");
        clock.Restart();
        var d = (JsonObject)f.Session.Query("scan.detect", new JsonObject { ["kinds"] = new JsonArray("wall") })!;
        output.WriteLine($"scan.detect: {clock.Elapsed.TotalSeconds:0.0} s, timing {d["timing"]!.ToJsonString()}, {d["candidates"]!.AsArray().Count} candidates");
        // The room's tall walls, long enough to stand for a wall (furniture and panelling left).
        var big = d["candidates"]!.AsArray().Where(c => D(c!["length"]) >= 1.5 && D(c!["height"]) >= 2 && D(c!["confidence"]) >= 0.4).ToList();
        foreach (var c in big) output.WriteLine($"  {c!["id"]}: {c["start"]!.ToJsonString()} → {c["end"]!.ToJsonString()} h {c["height"]} fit p95 {c["deviation"]!["p95"]} {c["notes"]!.ToJsonString()}");
        Assert.InRange(big.Count, 3, 40);
        clock.Restart();
        var r = (JsonObject)f.Run("scan.accept", new JsonObject
        {
            ["candidates"] = new JsonArray([.. big.Select(c => c!["id"]!.DeepClone())]), ["exteriorThickness"] = 0.3, ["createTypes"] = true,
        })!;
        output.WriteLine($"scan.accept: {clock.Elapsed.TotalSeconds:0.0} s");
        foreach (var w in f.Model.OfClass(IfcClass.Wall)) output.WriteLine($"  wall {w.Attrs["start"]!.ToJsonString()} → {w.Attrs["end"]!.ToJsonString()}");
        var devs = r["elements"]!.AsArray().Select(e => e!["deviation"]!).ToList();
        output.WriteLine("median / p95 / coverage: " + string.Join(", ", devs.Select(x => $"{D(x["median"]) * 1000:0.0} / {D(x["p95"]) * 1000:0.0} mm / {D(x["coverage"]) * 100:0} %")));
        // The candidates fit their faces within the project's tolerance (2 cm) at the 95th percentile, most of them.
        var fit = big.Select(c => D(c!["deviation"]!["p95"])).ToList();
        Assert.True(fit.Count(x => x <= 0.02) >= (fit.Count + 1) / 2, string.Join(", ", fit));
        // Accepted, the walls stand on the scan: their median distance within the tolerance, and within a centimetre for half of
        // them. Their 95th percentile is over it and they are flagged to check, rightly: their windows and doors (stage S2) are not
        // in them yet, so the points in the reveals, the glass and the frames lie inside them, and the panelling, the skirting and
        // the fireplace stand off their faces (measured 09.12.2026: medians 6–29 mm, P95 65–87 mm).
        Assert.All(devs, x => Assert.True(D(x["median"]) <= 0.03, x.ToJsonString()));
        Assert.True(devs.Count(x => D(x["median"]) <= 0.01) >= devs.Count / 2, string.Join(" | ", devs.Select(x => x["median"]!.ToJsonString())));
        Assert.All(devs, x => Assert.True(D(x["coverage"]) >= 0.1, x.ToJsonString()));
    }
}
