using System.Diagnostics;
using System.Text.Json.Nodes;
using Lapin.Architecture;
using Lapin.Drafting;
using Lapin.Geometry;
using Lapin.Model;
using Lapin.Platform;
using Lapin.Rebar;
using Lapin.Structure;
using Xunit.Abstractions;

namespace Lapin.Engine.Tests;

/// <summary>
/// Thousands of free bars (decision 2786; a bridge of 4,800 bars, about 14,000 counting the sets' copies, never finished its
/// Apply): a set's copies are its first bar moved, sharing its faces and its render, each still a part of its own; a batch of
/// addBar grows with the bars, not with their square.
/// </summary>
public class FreeBarScaleTests(ITestOutputHelper output)
{
    static Fixture F() => new(new ArchitectureModule(), new StructureModule(), new DraftingModule(), new RebarModule());

    static JsonArray Js(IEnumerable<Vec3> pts) => new([.. pts.Select(p => (JsonNode)new JsonArray(p.X, p.Y, p.Z))]);

    /// <summary>A U bar with 135° hooks across a deck at x, a set of <paramref name="copies"/> 150 mm apart upwards.</summary>
    static JsonObject UBar(double x, int copies) => new()
    {
        ["points"] = Js([new Vec3(x, 0, 1.6), new Vec3(x, 0, 1.0), new Vec3(x, 1.2, 1.0), new Vec3(x, 1.2, 1.6)]),
        ["diameter"] = 0.016, ["count"] = copies, ["spacing"] = 0.15, ["direction"] = new JsonArray(0, 0, 1),
        ["hooks"] = new JsonObject { ["start"] = new JsonObject { ["angle"] = 135 }, ["end"] = new JsonObject { ["angle"] = 135 } },
    };

    /// <summary>A straight bar along y at x (a body too light for coarser copies: what is timed is the commands').</summary>
    static JsonObject Straight(double x, int copies) => new()
    {
        ["points"] = Js([new Vec3(x, 0, 1.0), new Vec3(x, 3, 1.0)]), ["diameter"] = 0.012, ["count"] = copies, ["spacing"] = 0.2, ["direction"] = new JsonArray(0, 0, 1),
    };

    static JsonObject Batch(IEnumerable<JsonObject> bars) => new()
    {
        ["steps"] = new JsonArray([.. bars.Select(b => (JsonNode)new JsonObject { ["command"] = "rebar.addBar", ["args"] = b })]),
    };

    /// <summary>A diff's meshes by id (the parts sent as references to them, decision 3460).</summary>
    static Func<string, SharedMesh?> MeshOf(Diff d) => id => d.Meshes?.FirstOrDefault(m => m.Id == id);

    [Fact]
    public void A_set_s_copies_are_its_first_bar_moved_as_each_was_built_in_place_before()
    {
        var f = F();
        var diff = f.RunDiff("rebar.addBar", UBar(0.5, 5));
        var id = FreeBars.Of(f.Model).Single().Id;
        var e = f.Model.Get(id)!;
        var g = f.Session.Geometry(id)!;
        Assert.Equal(5, g.Parts.Count);
        Assert.Equal(["bar:0", "bar:1", "bar:2", "bar:3", "bar:4"], g.Parts.Select(p => p.Key));
        Assert.Equal(["Bar 1", "Bar 2", "Bar 3", "Bar 4", "Bar 5"], g.Parts.Select(p => p.Name));
        // One body: every copy's faces are the first's.
        Assert.All(g.Parts, p => Assert.Same(g.Parts[0].Solid.Faces, p.Solid.Faces));
        // Each copy as the body built where it stands, as every copy was built before: the same vertices, the same faces.
        var shape = FreeBars.ShapeOf(f.Model, e);
        var chain = FreeBars.Chain(shape.Centreline);
        var offsets = FreeBars.Offsets(e, shape);
        for (var k = 0; k < offsets.Count; k++)
        {
            var old = FreeBars.Tube([.. chain.Select(p => p + offsets[k])], 0.008)!;
            var now = g.Parts[k].Solid;
            Assert.Equal(old.Vertices.Length, now.Vertices.Length);
            for (var i = 0; i < old.Vertices.Length; i++) Assert.True((old.Vertices[i] - now.Vertices[i]).Length < 1e-9, $"copy {k}, vertex {i}");
            Assert.Equal(old.Faces.Select(x => string.Join(",", x.Outer)), now.Faces.Select(x => string.Join(",", x.Outer)));
            Assert.Equal(Measure.Volume(old), Measure.Volume(now), 9);
        }
        // Drawn: each copy its own render part, the first's moved, as its own tessellation would be; sent as a reference to the first's
        // render (one mesh in the diff) and a move (decision 3460).
        var item = diff.Render.Single(r => r.NodeId == id);
        Assert.Equal(5, item.Parts!.Count);
        Assert.Equal(g.Parts.Select(p => p.Key), item.Parts.Select(p => p.Key));
        Assert.Single(diff.Meshes!);
        var drawnFirst = item.Parts[0].Placed(MeshOf(diff))!;
        for (var k = 1; k < 5; k++)
        {
            var own = g.Parts[k].Tessellate();
            Assert.Equal(diff.Meshes![0].Id, item.Parts[k].Of!.Mesh);
            Assert.Empty(item.Parts[k].Positions);
            var drawn = item.Parts[k].Placed(MeshOf(diff))!;
            Assert.Same(drawnFirst.Indices, drawn.Indices);
            Assert.Equal(own.Positions.Length, drawn.Positions.Length);
            for (var i = 0; i < own.Positions.Length; i++) Assert.True(Math.Abs(own.Positions[i] - drawn.Positions[i]) < 1e-4);
            Assert.Equal(own.Edges.Length, drawn.Edges.Length);
            for (var i = 0; i < own.Edges.Length; i++) Assert.True(Math.Abs(own.Edges[i] - drawn.Edges[i]) < 1e-4);
            // Its coarser copies and soft edges moved with it.
            Assert.Equal(drawnFirst.Lods?.Count, drawn.Lods?.Count);
            if (drawn.Lods is { Count: > 0 } lods) Assert.Equal(drawnFirst.Lods![0].Positions[2] + offsets[k].Z, lods[0].Positions[2], 4);
            Assert.Equal(Silhouettes.Soft(g.Parts[k].Solid)?.Length, drawn.Soft?.Length);
            if (drawn.Soft is { Length: >= 12 } soft) Assert.Equal(drawnFirst.Soft![2] + offsets[k].Z, soft[2], 4);
        }
        // Counted as five bars.
        var q = f.Session.Quantities(id).Single(s => s.Name == "Qto_ReinforcingElementBaseQuantities");
        Assert.Equal(5, q.Quantities.Single(x => x.Name == "Count").Value);
    }

    [Fact]
    public void A_part_moved_otherwise_than_by_a_translation_is_drawn_from_its_own_tessellation()
    {
        var a = FreeBars.Tube([new Vec3(0, 0, 0), new Vec3(1, 0, 0), new Vec3(1, 1, 0)], 0.01)!;
        var moved = SolidBuilder.Translate(a, new Vec3(0.3, -0.2, 1));
        Assert.Equal(new Vec3(0.3, -0.2, 1), Session.Moved(a, moved));
        // The same faces, the vertices turned: no move.
        var turned = a with { Vertices = [.. a.Vertices.Select(p => new Vec3(-p.Y, p.X, p.Z))] };
        Assert.Null(Session.Moved(a, turned));
    }

    [Fact]
    public void Thousands_of_bars_in_one_batch_grow_with_their_number()
    {
        // Warm: the first edit pays for loading and compiling.
        F().Run("edit.batch", Batch(Enumerable.Range(0, 50).Select(k => Straight(k * 0.1, 3))));
        double Time(int n)
        {
            var f = F();
            var sw = Stopwatch.StartNew();
            f.Run("edit.batch", Batch(Enumerable.Range(0, n).Select(k => Straight(k * 0.1, 3))));
            var ms = sw.Elapsed.TotalMilliseconds;
            // Every bar on the storey, numbered 1…n, each set's three copies built.
            var bars = FreeBars.Of(f.Model).ToList();
            Assert.Equal(n, bars.Count);
            Assert.Equal(Enumerable.Range(1, n), bars.Select(Rebars.Mark).Order());
            Assert.All(bars, b => Assert.Equal(f.Storey, Spatial.StoreyOf(f.Model, b.Id)!.Id));
            Assert.Equal(3 * n, bars.Sum(b => f.Session.Geometry(b.Id)!.Parts.Count));
            // One undo takes them all, and the storey holds none of them.
            f.Session.Undo();
            Assert.Empty(FreeBars.Of(f.Model));
            Assert.Null(Spatial.StoreyOf(f.Model, bars[0].Id));
            output.WriteLine($"{n} bars: {ms:0} ms");
            return ms;
        }
        var small = Time(500);
        var large = Time(2000);
        // Four times the bars: about four times the time (it was quadratic: sixteen); a generous bound for a loaded machine.
        Assert.True(large < 8 * Math.Max(small, 200), $"500 bars {small:0} ms, 2000 bars {large:0} ms");
        Assert.True(large < 60_000, $"2000 bars took {large:0} ms");
    }

    [Fact]
    public void A_mark_changed_between_two_bars_is_read_again_for_the_next()
    {
        var f = F();
        f.Run("edit.batch", Batch([Straight(0, 1), Straight(0.1, 1)]));
        var second = FreeBars.Of(f.Model).Single(b => Rebars.Mark(b) == 2).Id;
        f.Run("rebar.updateBar", new JsonObject { ["id"] = second, ["mark"] = 7 });
        var third = (string)f.Run("rebar.addBar", Straight(0.2, 1))!["id"]!;
        Assert.Equal(8, Rebars.Mark(f.Model.Get(third)!));
        // In one batch too: a bar given its mark, then one that takes the next.
        var given = Straight(0.3, 1);
        given["mark"] = 20;
        f.Run("edit.batch", Batch([Straight(0.4, 1), given, Straight(0.5, 1)]));
        Assert.Equal([1, 7, 8, 9, 20, 21], FreeBars.Of(f.Model).Select(Rebars.Mark).Order());
    }

    [Fact]
    public void Bars_of_one_shape_in_different_sets_share_one_body_and_its_render()
    {
        var f = F();
        // Three sets of the same U bar at x 3.1, 7.7 and 12.3, and one of Ø20 (another body).
        var thick = UBar(20.5, 2);
        thick["diameter"] = 0.020;
        var diff = f.RunDiff("edit.batch", Batch([UBar(3.1, 2), UBar(7.7, 3), UBar(12.3, 1), thick]));
        var bars = FreeBars.Of(f.Model).OrderBy(b => FreeBars.SpecOf(b).Points[0].X).ToList();
        var g = bars.Select(b => f.Session.Geometry(b.Id)!).ToList();
        Assert.Equal([2, 3, 1, 2], g.Select(x => x.Parts.Count));
        // One body for the three Ø16 sets: every bar's faces are the first's.
        Assert.All(g.Take(3).SelectMany(x => x.Parts), p => Assert.Same(g[0].Parts[0].Solid.Faces, p.Solid.Faces));
        Assert.NotSame(g[0].Parts[0].Solid.Faces, g[3].Parts[0].Solid.Faces);
        // Each bar as the body built where it stands, within 1e-9 m.
        for (var b = 0; b < 4; b++)
        {
            var e = bars[b];
            var shape = FreeBars.ShapeOf(f.Model, e);
            var chain = FreeBars.Chain(shape.Centreline);
            var offsets = FreeBars.Offsets(e, shape);
            for (var k = 0; k < offsets.Count; k++)
            {
                var own = FreeBars.Tube([.. chain.Select(p => p + offsets[k])], FreeBars.SpecOf(e).Diameter / 2)!;
                var now = g[b].Parts[k].Solid;
                Assert.Equal(own.Vertices.Length, now.Vertices.Length);
                for (var i = 0; i < own.Vertices.Length; i++) Assert.True((own.Vertices[i] - now.Vertices[i]).Length < 1e-9, $"set {b}, copy {k}, vertex {i}");
            }
        }
        // Drawn from one render: the triangles and the coarser copies' triangles shared, the positions moved by 4.6 m in x.
        var items = bars.Select(b => diff.Render.Single(r => r.NodeId == b.Id)).Select(r => r with { Parts = [.. r.Parts!.Select(p => p.Placed(MeshOf(diff))!)] }).ToList();
        var first = items[0].Parts![0];
        Assert.All(items.Take(3).SelectMany(i => i.Parts!), p => Assert.Same(first.Indices, p.Indices));
        Assert.NotSame(first.Indices, items[3].Parts![0].Indices);
        Assert.Equal(first.Positions[0] + 4.6f, items[1].Parts![0].Positions[0], 4);
        Assert.Equal(first.Positions.Length, items[1].Parts![0].Positions.Length);
        if (first.Lods is { Count: > 0 } lods) Assert.Same(lods[0].Indices, items[2].Parts![0].Lods![0].Indices);
    }

    [Fact]
    public void A_shared_body_is_the_bar_built_in_place_and_a_shape_that_differs_by_a_millimetre_is_not_shared()
    {
        List<Vec3> L(double x, double leg) => [new(x, 0, 0), new(x + 1, 0, 0), new(x + 1, leg, 0)];
        var a = FreeBars.SharedTube(L(0, 0.5), 0.006)!;
        var b = FreeBars.SharedTube(L(250.25, 0.5), 0.006)!;
        var c = FreeBars.SharedTube(L(0, 0.501), 0.006)!;
        var d = FreeBars.SharedTube(L(0, 0.5), 0.008)!;
        Assert.Same(a.Faces, b.Faces);
        Assert.NotSame(a.Faces, c.Faces);
        Assert.NotSame(a.Faces, d.Faces);
        Assert.Equal(new Vec3(250.25, 0, 0), Session.Moved(a, b));
        var own = FreeBars.Tube(L(250.25, 0.5), 0.006)!;
        for (var i = 0; i < own.Vertices.Length; i++) Assert.True((own.Vertices[i] - b.Vertices[i]).Length < 1e-9);
    }

    [Fact]
    public void A_batch_tells_its_steps_done_and_a_cancelled_one_changes_nothing()
    {
        var f = F();
        var seen = new List<(string Stage, int Done, int Total)>();
        f.Session.Progress = (s, d, t) => { lock (seen) seen.Add((s, d, t)); };
        f.Run("edit.batch", Batch(Enumerable.Range(0, 4).Select(k => Straight(k * 0.1, 1))));
        Assert.Equal([(CoreModule.BatchStage, 1, 4), (CoreModule.BatchStage, 2, 4), (CoreModule.BatchStage, 3, 4), (CoreModule.BatchStage, 4, 4)], seen.Where(x => x.Stage == CoreModule.BatchStage));
        Assert.Equal("Running the batch", CoreModule.BatchStage);
        // Stopped (cancel.long): nothing of it stays, and the reason says how far it was.
        using var stop = new CancellationTokenSource();
        stop.Cancel();
        f.Session.Cancellation = stop.Token;
        var ex = Assert.Throws<CommandException>(() => f.Run("edit.batch", Batch(Enumerable.Range(0, 3).Select(k => Straight(1 + k * 0.1, 1)))));
        Assert.Equal("Cancelled after 0 of 3 steps: nothing was changed.", ex.Message);
        f.Session.Cancellation = default;
        Assert.Equal(4, FreeBars.Of(f.Model).Count());
    }

    /// <summary>The user's case, timed (LAPIN_FREEBARS_BENCH=4800): U bars with hooks, three to a set (LAPIN_FREEBARS_STRAIGHT: straight bars).</summary>
    [Fact]
    public void Bench_free_bars()
    {
        if (!int.TryParse(Environment.GetEnvironmentVariable("LAPIN_FREEBARS_BENCH"), out var n)) return;
        var f = F();
        var sw = Stopwatch.StartNew();
        f.RunDiff("edit.batch", Batch(Enumerable.Range(0, n).Select(k => Environment.GetEnvironmentVariable("LAPIN_FREEBARS_STRAIGHT") != null ? Straight(k * 0.1, 3) : UBar(k * 0.2, 3))));
        output.WriteLine($"{n} bars in sets of 3, batch and its diff: {sw.ElapsedMilliseconds} ms");
    }
}
