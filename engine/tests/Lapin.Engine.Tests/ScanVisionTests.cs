using System.Diagnostics;
using System.Text.Json.Nodes;
using Lapin.Architecture;
using Lapin.Scan;
using static Lapin.Engine.Tests.PointCloudSamples;
using static Lapin.Engine.Tests.ScanDetectTests;
using static Lapin.Engine.Tests.ScanOpeningsTests;

namespace Lapin.Engine.Tests;

/// <summary>
/// Scan to BIM, stage S5 (docs/plan-scan-to-bim.md, Vision): <c>scan.candidatePoints</c>, the points round one candidate that
/// the interface draws pictures from for a local vision model. Bounded (never more than asked, never past the engine's cap),
/// thinned evenly, coloured as scanned, all within the candidate's box grown by the margin; a wall's or an opening's side faced.
/// The room of <see cref="ScanOpeningsTests"/>, its door's reveals and frame scanned red, everything else grey.
/// </summary>
public class ScanVisionTests
{
    static ScanVisionTests() => UseOwnCache();

    static Fixture F() => new(new ArchitectureModule(), new ScanModule());

    /// <summary>The room with its door red (the points within 0.3 m of the door's hole), linked as a coloured PLY.</summary>
    static void LinkColoured(Fixture f)
    {
        var pts = RoomWithOpenings();
        var near = DoorHole with { X0 = DoorHole.X0 - 0.05, X1 = DoorHole.X1 + 0.05, Z1 = DoorHole.Z1 + 0.05 };
        var bytes = PlyBinary([.. pts.Select(p => near.In(p.X, p.Y, p.Z) ? new P(p.X, p.Y, p.Z, 220, 30, 30) : new P(p.X, p.Y, p.Z, 120, 120, 120))]);
        var r = (JsonObject)f.Run("pointcloud.link", new JsonObject { ["name"] = "room.ply", ["data"] = Convert.ToBase64String(bytes), ["placement"] = new JsonObject { ["mode"] = "origin", ["units"] = "m" } })!;
        var id = (string)r["id"]!;
        var clock = Stopwatch.StartNew();
        while ((string?)f.Session.Query("pointcloud.status", new JsonObject { ["id"] = id })!["state"] != "ready")
        {
            Assert.True(clock.Elapsed < TimeSpan.FromSeconds(120), "the cloud was not indexed in time");
            Thread.Sleep(20);
        }
        f.Session.TakeDeliveries();
    }

    static float[] Floats(string b64) { var b = Convert.FromBase64String(b64); var o = new float[b.Length / 4]; Buffer.BlockCopy(b, 0, o, 0, b.Length); return o; }

    [Fact]
    public void The_points_round_a_candidate_are_bounded_thinned_coloured_and_within_its_margin()
    {
        var f = F();
        LinkColoured(f);
        var cands = ((JsonObject)f.Session.Query("scan.detect", new JsonObject { ["kinds"] = new JsonArray("wall", "door", "window", "opening") })!)["candidates"]!.AsArray().Select(x => (JsonObject)x!).ToList();
        var door = Assert.Single(cands, c => (string?)c["kind"] == "door");
        var id = (string)door["id"]!;

        var r = (JsonObject)f.Session.Query("scan.candidatePoints", new JsonObject { ["candidate"] = id, ["margin"] = 0.4, ["max"] = 5000 })!;
        Assert.Equal(id, (string?)r["candidate"]);
        Assert.Equal("door", (string?)r["kind"]);
        var count = (int)r["count"]!;
        var total = (int)r["total"]!;
        Assert.InRange(count, 1000, 5000);
        Assert.True(total > count, $"thinned: {total} points round it, {count} sent");
        Assert.Contains(r["notes"]!.AsArray(), n => ((string?)n ?? "").Contains("one in"));
        Assert.True((bool)r["coloured"]!);

        // Its box is the door's hole through the wall; every point lies within the margin of it.
        var box = r["box"]!.AsArray().Select(D).ToArray();
        Assert.Equal(0.9, box[3] - box[0], 0.03);
        Assert.Equal(2.1, box[5] - box[2], 0.03);
        var origin = r["origin"]!.AsArray().Select(D).ToArray();
        var pos = Floats((string)r["positions"]!);
        var rgb = Convert.FromBase64String((string)r["colours"]!);
        Assert.Equal(3 * count, pos.Length);
        Assert.Equal(3 * count, rgb.Length);
        var red = 0;
        for (var k = 0; k < count; k++)
        {
            double x = pos[3 * k] + origin[0], y = pos[3 * k + 1] + origin[1], z = pos[3 * k + 2] + origin[2];
            Assert.InRange(x, box[0] - 0.4 - 1e-3, box[3] + 0.4 + 1e-3);
            Assert.InRange(y, box[1] - 0.4 - 1e-3, box[4] + 0.4 + 1e-3);
            Assert.InRange(z, box[2] - 0.4 - 1e-3, box[5] + 0.4 + 1e-3);
            var isRed = rgb[3 * k] == 220 && rgb[3 * k + 1] == 30;
            if (isRed) red++;
            else Assert.Equal(120, rgb[3 * k]);
        }
        // The door's frame and reveals, scanned red, come with their colour.
        Assert.True(red > count / 10, $"{red} of {count} red");

        // The door is in the wall at y = 0, the room at y > 0: the picture faces it from the room.
        var facing = r["facing"]!.AsArray().Select(D).ToArray();
        Assert.Equal(1, facing[1], 1e-6);
        Assert.Equal(0, facing[0], 1e-6);

        // Never more than max; never the whole cloud: a larger margin takes more, but still only its zone.
        var one = (JsonObject)f.Session.Query("scan.candidatePoints", new JsonObject { ["candidate"] = id, ["max"] = 1 })!;
        Assert.Equal(1, (int)one["count"]!);
        var wide = (JsonObject)f.Session.Query("scan.candidatePoints", new JsonObject { ["candidate"] = id, ["margin"] = 1.0, ["max"] = 250_000 })!;
        Assert.True((int)wide["total"]! > total);
        Assert.True((int)wide["total"]! < RoomWithOpenings().Count / 2, "only the zone round the door is read");

        // A slab or a wall has a box too; a column-less zone has no facing for a slab.
        var wall = cands.First(c => (string?)c["kind"] == "wall");
        var w = (JsonObject)f.Session.Query("scan.candidatePoints", new JsonObject { ["candidate"] = (string)wall["id"]!, ["max"] = 2000 })!;
        Assert.NotNull(w["facing"]);
        Assert.InRange((int)w["count"]!, 1, 2000);

        // Bounds refused.
        Assert.ThrowsAny<Exception>(() => f.Session.Query("scan.candidatePoints", new JsonObject { ["candidate"] = id, ["max"] = 250_001 }));
        Assert.ThrowsAny<Exception>(() => f.Session.Query("scan.candidatePoints", new JsonObject { ["candidate"] = id, ["margin"] = 2.5 }));
        Assert.ThrowsAny<Exception>(() => f.Session.Query("scan.candidatePoints", new JsonObject { ["candidate"] = "scan-nope-1-w1" }));
    }
}
