using System.Text.Json;
using System.Text.Json.Nodes;
using Lapin.Architecture;
using Lapin.Drafting;
using Lapin.Geometry;
using Lapin.Host;
using Lapin.Platform;
using Lapin.Protocol;
using Lapin.Rebar;
using Lapin.Structure;

namespace Lapin.Engine.Tests;

/// <summary>
/// The wire to the window at scale (decision 3460): a diff goes in parts of a few megabytes as well as of 20,000 items, the meshes
/// before what uses them, in order; a free bar set's copies travel as a reference to one render and a placement, and decode to the
/// geometry each had when it was sent whole; a message too big for one frame is refused with its size, not an overflow.
/// </summary>
public class WirePartsTests
{
    static Fixture F() => new(new ArchitectureModule(), new StructureModule(), new DraftingModule(), new RebarModule());

    static JsonArray Js(IEnumerable<Vec3> pts) => new([.. pts.Select(p => (JsonNode)new JsonArray(p.X, p.Y, p.Z))]);

    /// <summary>
    /// A U bar with hooks at x, a set of <paramref name="copies"/>; <paramref name="leg"/> makes its shape its own (the shapes are kept
    /// process-wide by FreeBars.SharedTube: odd lengths keep this class's apart from every other test's).
    /// </summary>
    static JsonObject UBar(double x, double leg, int copies) => new()
    {
        ["points"] = Js([new Vec3(x, 0, 1.6), new Vec3(x, 0, 1.0), new Vec3(x, leg, 1.0), new Vec3(x, leg, 1.6)]),
        ["diameter"] = 0.016, ["count"] = copies, ["spacing"] = 0.15, ["direction"] = new JsonArray(0, 0, 1),
        ["hooks"] = new JsonObject { ["start"] = new JsonObject { ["angle"] = 135 }, ["end"] = new JsonObject { ["angle"] = 135 } },
    };

    static JsonObject Batch(IEnumerable<JsonObject> bars) => new()
    {
        ["steps"] = new JsonArray([.. bars.Select(b => (JsonNode)new JsonObject { ["command"] = "rebar.addBar", ["args"] = b })]),
    };

    static Func<string, SharedMesh?> MeshOf(IEnumerable<SharedMesh>? meshes) { var all = meshes?.ToDictionary(m => m.Id) ?? []; return id => all.GetValueOrDefault(id); }

    [Fact]
    public void A_diff_of_many_large_items_goes_in_frames_within_the_limit_in_order_and_whole()
    {
        var f = F();
        // 40 sets of 3 bars, each set its own shape: 40 meshes, 40 items, no two the same.
        var diff = f.RunDiff("edit.batch", Batch(Enumerable.Range(0, 40).Select(i => UBar(i * 0.3, 1.3171 + i * 0.0013, 3))));
        var bars = diff.Render.Where(r => r.Type == "IfcReinforcingBar").ToList();
        Assert.Equal(40, bars.Count);
        var total = diff.Render.Sum(Session.WireBytes) + (diff.Meshes ?? []).Sum(Session.WireBytes);
        // A limit of an eighth of it: several parts, none over it (but for one item or mesh alone).
        var limit = total / 8;
        var parts = f.Session.Parts(diff, 20_000, limit).ToList();
        Assert.True(parts.Count >= 8, $"{parts.Count} parts");
        foreach (var p in parts)
        {
            var bytes = p.Render.Sum(Session.WireBytes) + (p.Meshes ?? []).Sum(Session.WireBytes);
            Assert.True(bytes <= limit || p.Render.Count + (p.Meshes?.Count ?? 0) == 1, $"a part of {bytes} bytes over {limit}");
            // The frame itself: its arrays as estimated, its header a little more.
            Assert.True(BinaryFrame.Encode(new DiffEvent("diff", p)).Length <= limit + 64 * 1024 || p.Render.Count + (p.Meshes?.Count ?? 0) == 1);
        }
        // The first resets nothing here and keeps the removals; the versions go up; everything comes once, in its order.
        Assert.Equal(diff.Version, parts[0].Version);
        Assert.Equal(parts.Select(p => p.Version).Order(), parts.Select(p => p.Version));
        Assert.Equal(parts.Count, parts.Select(p => p.Version).Distinct().Count());
        Assert.Equal(diff.Render.Select(r => r.NodeId), parts.SelectMany(p => p.Render).Select(r => r.NodeId));
        Assert.Equal(diff.Nodes.Select(n => n.Id), parts.SelectMany(p => p.Nodes).Select(n => n.Id));
        Assert.Equal(diff.Relations.Select(r => r.Id), parts.SelectMany(p => p.Relations).Select(r => r.Id));
        Assert.Equal((diff.Meshes ?? []).Select(m => m.Id), parts.SelectMany(p => p.Meshes ?? []).Select(m => m.Id));
        Assert.Same(diff.Render[^1], parts.SelectMany(p => p.Render).Last());
        // Every mesh before the first item: an item may use any of them.
        var lastMesh = parts.FindLastIndex(p => p.Meshes is { Count: > 0 });
        var firstItem = parts.FindIndex(p => p.Render.Count > 0);
        Assert.True(lastMesh <= firstItem, $"meshes up to part {lastMesh}, items from part {firstItem}");
        // The default limit sends this small diff whole.
        Assert.Single(f.Session.Parts(diff, 20_000));
    }

    [Fact]
    public void A_set_s_copies_travel_as_references_and_decode_to_the_geometry_each_had_sent_whole()
    {
        var f = F();
        var diff = f.RunDiff("edit.batch", Batch([UBar(0.5, 1.4113, 4), UBar(2.5, 1.4113, 4)]));
        var frame = BinaryFrame.Encode(new DiffEvent("diff", diff));
        var (header, buffers) = BinaryFrame.Decode(frame);
        var data = header.RootElement.GetProperty("data");
        // One mesh for the shape, sent once; on the wire, as the window reads it.
        var meshes = data.GetProperty("meshes").EnumerateArray().ToList();
        Assert.Single(meshes);
        var mesh = meshes[0];
        var meshPart = mesh.GetProperty("parts")[0];
        var srcPositions = BinaryFrame.Floats(meshPart.GetProperty("positions"), buffers);
        var srcIndices = BinaryFrame.Ints(meshPart.GetProperty("indices"), buffers);
        var bars = FreeBars.Of(f.Model).OrderBy(b => FreeBars.SpecOf(b).Points[0].X).ToList();
        var refs = 0;
        foreach (var bar in bars)
        {
            var g = f.Session.Geometry(bar.Id)!;
            var item = data.GetProperty("render").EnumerateArray().Single(r => r.GetProperty("nodeId").GetString() == bar.Id);
            var parts = item.GetProperty("parts").EnumerateArray().ToList();
            Assert.Equal(4, parts.Count);
            for (var k = 0; k < 4; k++)
            {
                var own = g.Parts[k].Tessellate();
                var p = parts[k];
                float[] positions;
                int[] indices;
                if (p.TryGetProperty("of", out var of) && of.ValueKind == JsonValueKind.Object)
                {
                    refs++;
                    Assert.Equal(mesh.GetProperty("id").GetString(), of.GetProperty("mesh").GetString());
                    Assert.Empty(BinaryFrame.Floats(p.GetProperty("positions"), buffers));
                    var m = BinaryFrame.Floats(of.GetProperty("matrix"), buffers);
                    Assert.Equal(12, m.Length);
                    positions = new float[srcPositions.Length];
                    for (var i = 0; i + 2 < positions.Length; i += 3)
                    {
                        float x = srcPositions[i], y = srcPositions[i + 1], z = srcPositions[i + 2];
                        positions[i] = m[9] + m[0] * x + m[3] * y + m[6] * z;
                        positions[i + 1] = m[10] + m[1] * x + m[4] * y + m[7] * z;
                        positions[i + 2] = m[11] + m[2] * x + m[5] * y + m[8] * z;
                    }
                    indices = srcIndices;
                }
                else
                {
                    positions = BinaryFrame.Floats(p.GetProperty("positions"), buffers);
                    indices = BinaryFrame.Ints(p.GetProperty("indices"), buffers);
                }
                // As the bar's own tessellation: the same triangles, every point within a tenth of a millimetre.
                Assert.Equal(own.Indices, indices);
                Assert.Equal(own.Positions.Length, positions.Length);
                for (var i = 0; i < positions.Length; i++) Assert.Equal(own.Positions[i], positions[i], 4);
                // Its own name and key, as before.
                Assert.Equal(g.Parts[k].Key, p.GetProperty("key").GetString());
            }
        }
        // Seven copies of the eight bars at least (the first may be drawn from its own arrays).
        Assert.True(refs >= 7, $"{refs} references");
        // About one bar's render for eight bars: the frame is far smaller than eight renders.
        var whole = diff.Render.Sum(r => Session.WireBytes(r with { Parts = [.. r.Parts!.Select(p => p.Placed(MeshOf(diff.Meshes))!)] }));
        Assert.True(frame.Length < whole / 3, $"frame {frame.Length} bytes, the bars sent whole {whole}");
    }

    [Fact]
    public void A_mesh_no_element_draws_any_more_leaves_the_window_and_comes_back_when_drawn_again()
    {
        var f = F();
        var first = f.RunDiff("rebar.addBar", UBar(0.5, 1.5237, 3));
        var id = FreeBars.Of(f.Model).Single().Id;
        var mesh = Assert.Single(first.Meshes!).Id;
        Assert.Contains(first.Render.Single(r => r.NodeId == id).Parts!, p => p.Of?.Mesh == mesh);
        // A second set of the same shape uses the mesh the window has: not sent again.
        var second = f.RunDiff("rebar.addBar", UBar(1.5, 1.5237, 3));
        Assert.Empty(second.Meshes ?? []);
        var id2 = FreeBars.Of(f.Model).Single(b => b.Id != id).Id;
        // The first set taken away: the second still draws the mesh, it stays.
        var gone = f.RunDiff("element.delete", new JsonObject { ["ids"] = new JsonArray(id) });
        Assert.DoesNotContain(mesh, gone.MeshesRemoved ?? []);
        // The second too: no element draws it, it leaves the window.
        var gone2 = f.RunDiff("element.delete", new JsonObject { ["ids"] = new JsonArray(id2) });
        Assert.Contains(mesh, gone2.MeshesRemoved ?? []);
        // Undone: the set is drawn again, and its mesh sent again with it.
        var back = f.Session.Undo();
        Assert.Contains(mesh, (back.Meshes ?? []).Select(m => m.Id));
        Assert.Contains(back.Render.Single(r => r.NodeId == id2).Parts!, p => p.Of?.Mesh == mesh);
        // A snapshot sends every mesh its items use.
        var snap = f.Session.Snapshot();
        var used = snap.Render.SelectMany(r => r.Parts ?? []).Where(p => p.Of != null).Select(p => p.Of!.Mesh).ToHashSet();
        Assert.Equal(used, (snap.Meshes ?? []).Where(m => m.Id.StartsWith("part:")).Select(m => m.Id).ToHashSet());
    }

    [Fact]
    public void A_message_too_big_for_one_frame_is_refused_with_its_size()
    {
        var big = new DiffEvent("diff", new Diff(1, false, [], [], [], [], [new RenderItem("a", "IfcWall", null, true, "#fff", new float[1 << 20], [], [], [], [], [], [])], [], new DocState(false, false, null, null, false, null, 0, 0), [], []));
        var e = Assert.Throws<InvalidDataException>(() => BinaryFrame.Encode(big, false, 1 << 20));
        Assert.Contains("MB is more than one frame carries", e.Message);
        Assert.True(BinaryFrame.Encode(big, false, 8 << 20).Length > 4 << 20);
    }

    [Fact]
    public void A_big_snapshot_is_sent_in_parts_by_size_the_reply_carrying_the_last()
    {
        var f = F();
        f.Run("edit.batch", Batch(Enumerable.Range(0, 30).Select(i => UBar(i * 0.3, 1.6043 + i * 0.0011, 3))));
        var path = Path.Combine(Path.GetTempPath(), $"wire-parts-{Guid.NewGuid():N}.lapin");
        try
        {
            PackageFiles.Save(f.Session, path);
            var d = new EngineDispatcher(f.Session, PackageFiles.Create()) { PartBytes = 200_000 };
            var (reply, diff) = d.Handle(new JsonObject { ["id"] = 1, ["method"] = "project.open", ["params"] = new JsonObject { ["path"] = path } }.ToJsonString());
            Assert.Null(JsonNode.Parse(BinaryFrame.HeaderText(reply))!["error"]);
            Assert.NotNull(diff);
            var parts = d.Parts(diff!);
            Assert.True(parts.Count > 3, $"{parts.Count} parts");
            Assert.True(parts[0].Reset);
            Assert.All(parts.Skip(1), p => Assert.False(p.Reset));
            foreach (var p in parts) Assert.True(d.TryDiffFrame(p, Lapin.Model.History.Me)!.Length < 200_000 + 64 * 1024 || p.Render.Count + (p.Meshes?.Count ?? 0) == 1);
            Assert.Equal(diff!.Render.Count, parts.Sum(p => p.Render.Count));
        }
        finally { File.Delete(path); }
    }
}
