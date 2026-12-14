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
/// A free bar set whose copies turn along its path (decision 3404, the bridge script's mail of 13.12.2026, point 2b): a curved
/// deck's transverse bars as a few sets instead of thousands of single bars. A quarter circle of radius 10 m given by nine points
/// (eight pieces of 11.25°); a transverse bar 2 m long across its start.
/// </summary>
public class FreeBarPathTurnTests(ITestOutputHelper output)
{
    static Fixture F() => new(new ArchitectureModule(), new StructureModule(), new DraftingModule(), new RebarModule());

    const double R = 10;

    static Vec3 OnCircle(double r, double deg) => new(r * Math.Cos(deg * Math.PI / 180), r * Math.Sin(deg * Math.PI / 180), 1);

    static JsonArray Js(IEnumerable<Vec3> pts) => new([.. pts.Select(p => (JsonNode)FreeBars.J(p))]);

    static JsonObject Set(int count, bool? align) 
    {
        var a = new JsonObject
        {
            ["points"] = Js([new Vec3(0, -11, 1), new Vec3(0, -9, 1)]), ["diameter"] = 0.016, ["count"] = count, ["spacing"] = 0,
            ["path"] = Js(Enumerable.Range(0, 9).Select(j => OnCircle(R, -90 + 11.25 * j))),
        };
        if (align != null) a[FreeBars.AlignKey] = align.Value;
        return a;
    }

    // The path's points are kept to the micrometre (FreeBars.J): positions within 5 µm, turns within 1e-4°.
    static void Near(Vec3 expected, Vec3 actual, double tol = 5e-6) => Assert.True((expected - actual).Length < tol, $"{expected} ≠ {actual}");

    [Fact]
    public void The_copies_turn_with_the_curve_and_stand_across_it_where_they_are()
    {
        var f = F();
        var id = (string)f.Run("rebar.addBar", Set(9, true))!["id"]!;
        var e = f.Model.Get(id)!;
        Assert.True(FreeBars.Aligned(e));
        var shape = FreeBars.ShapeOf(f.Model, e);
        var copies = FreeBars.Copies(e, shape);
        Assert.Equal(9, copies.Count);
        // Copy k stands at the path's point k, turned by 11.25° k: the bar across the curve, from radius 11 to radius 9.
        for (var k = 0; k < 9; k++)
        {
            var at = -90 + 11.25 * k;
            Near(OnCircle(11, at), copies[k].Apply(new Vec3(0, -11, 1)));
            Near(OnCircle(9, at), copies[k].Apply(new Vec3(0, -9, 1)));
            Assert.Equal(11.25 * k, copies[k].Angle * 180 / Math.PI, 4);
        }
        // Copy 4, at 45°: (7.778175, −7.778175) to (6.363961, −6.363961).
        Near(new Vec3(7.778175, -7.778175, 1), copies[4].Apply(new Vec3(0, -11, 1)), 1e-6);
        Near(new Vec3(6.363961, -6.363961, 1), copies[4].Apply(new Vec3(0, -9, 1)), 1e-6);
        // Between two points: the direction half way between theirs. Seventeen copies: copy 1 at the middle of the first chord, turned 5.625°.
        f.Run("rebar.updateBar", new JsonObject { ["id"] = id, ["count"] = 17 });
        var half = FreeBars.Copies(f.Model.Get(id)!, shape);
        Assert.Equal(17, half.Count);
        Assert.Equal(5.625, half[1].Angle * 180 / Math.PI, 4);
        var mid = (OnCircle(R, -90) + OnCircle(R, -78.75)) * 0.5;
        var across = new Vec3(Math.Sin(5.625 * Math.PI / 180), -Math.Cos(5.625 * Math.PI / 180), 0);
        Near(mid + across, half[1].Apply(new Vec3(0, -11, 1)));
        Assert.Equal(90, half[16].Angle * 180 / Math.PI, 4);
    }

    [Fact]
    public void Without_it_the_copies_are_only_moved_as_before()
    {
        var f = F();
        foreach (var align in new bool?[] { null, false })
        {
            var id = (string)f.Run("rebar.addBar", Set(9, align))!["id"]!;
            var e = f.Model.Get(id)!;
            Assert.False(FreeBars.Aligned(e));
            Assert.Null(e.Attrs[FreeBars.AlignKey]);
            var copies = FreeBars.Copies(e, FreeBars.ShapeOf(f.Model, e));
            Assert.All(copies, c => Assert.False(c.Turned));
            // Copy 4 the first moved to the path's point at −45°: (7.071068, −8.071068) to (7.071068, −6.071068).
            Near(new Vec3(7.071068, -8.071068, 1), copies[4].Apply(new Vec3(0, -11, 1)), 1e-6);
            Near(new Vec3(7.071068, -6.071068, 1), copies[4].Apply(new Vec3(0, -9, 1)), 1e-6);
            Assert.All(f.Session.Geometry(id)!.Parts, p => Assert.Same(f.Session.Geometry(id)!.Parts[0].Solid.Faces, p.Solid.Faces));
        }
    }

    [Fact]
    public void Each_turned_copy_is_the_first_body_turned_drawn_from_its_render_and_exported_along_its_own_line()
    {
        var f = F();
        var diff = f.RunDiff("rebar.addBar", Set(9, true));
        var id = FreeBars.Of(f.Model).Single().Id;
        var e = f.Model.Get(id)!;
        var g = f.Session.Geometry(id)!;
        var copies = FreeBars.Copies(e, FreeBars.ShapeOf(f.Model, e));
        Assert.Equal(9, g.Parts.Count);
        var first = g.Parts[0].Solid;
        var volume = Measure.Volume(first);
        for (var k = 1; k < 9; k++)
        {
            var s = g.Parts[k].Solid;
            Assert.Equal(first.Vertices.Length, s.Vertices.Length);
            for (var i = 0; i < s.Vertices.Length; i++) Near(copies[k].Apply(first.Vertices[i]), s.Vertices[i], 1e-9);
            Assert.Equal(volume, Measure.Volume(s), 9);
            Assert.Same(first, SolidBuilder.TurnedFrom(s)!.Value.Of);
        }
        // Drawn: the first's render turned, its triangles shared, as its own tessellation would be.
        var item = diff.Render.Single(r => r.NodeId == id);
        for (var k = 1; k < 9; k++)
        {
            var own = g.Parts[k].Tessellate();
            // Sent as a reference to the first's render, turned (decision 3460).
            Assert.NotNull(item.Parts![k].Of);
            var drawn = item.Parts[k].Placed(x => diff.Meshes?.FirstOrDefault(m => m.Id == x))!;
            Assert.Same(item.Parts[0].Placed(x => diff.Meshes?.FirstOrDefault(m => m.Id == x))!.Indices, drawn.Indices);
            Assert.Equal(own.Positions.Length, drawn.Positions.Length);
            for (var i = 0; i < own.Positions.Length; i++) Assert.True(Math.Abs(own.Positions[i] - drawn.Positions[i]) < 1e-4, $"copy {k}, {i}: {own.Positions[i]} drawn at {drawn.Positions[i]}");
            for (var i = 0; i < own.Normals.Length; i++) Assert.True(Math.Abs(own.Normals[i] - drawn.Normals[i]) < 1e-4);
            Assert.Equal(own.Edges.Length, drawn.Edges.Length);
        }
        // In IFC, each copy's swept disk along its own turned line: copy 8 across the curve's end, from (11, 0) to (9, 0).
        var bar = f.Session.Catalog.All<IIfcReinforcingBars>().Select(x => x.BarOf(f.Model, e)).OfType<IfcReinforcingBarShape>().Single();
        Assert.Equal(9, bar.Directrices.Count);
        Near(new Vec3(11, 0, 1), bar.Directrices[8][0].Start, 1e-6);
        Near(new Vec3(9, 0, 1), bar.Directrices[8][^1].End, 1e-6);
        var q = f.Session.Quantities(id).Single(s => s.Name == "Qto_ReinforcingElementBaseQuantities");
        Assert.Equal(9, q.Quantities.Single(x => x.Name == "Count").Value);
    }

    [Fact]
    public void A_set_is_turned_by_its_own_flag_and_one_undo_step()
    {
        var f = F();
        var id = (string)f.Run("rebar.addBar", Set(9, null))!["id"]!;
        f.Run("rebar.updateBar", new JsonObject { ["id"] = id, [FreeBars.AlignKey] = true });
        Assert.True(FreeBars.Aligned(f.Model.Get(id)!));
        f.Session.Undo();
        Assert.False(FreeBars.Aligned(f.Model.Get(id)!));
        f.Run("rebar.updateBar", new JsonObject { ["id"] = id, [FreeBars.AlignKey] = true });
        f.Run("rebar.updateBar", new JsonObject { ["id"] = id, [FreeBars.AlignKey] = null });
        Assert.Null(f.Model.Get(id)!.Attrs[FreeBars.AlignKey]);
    }

    /// <summary>A curved deck, timed (LAPIN_FREEBARS_TURNED=n): n sets of 25 U bars with hooks turned along an arc of radius 500 m.</summary>
    [Fact]
    public void Bench_turned_sets()
    {
        if (!int.TryParse(Environment.GetEnvironmentVariable("LAPIN_FREEBARS_TURNED"), out var n)) return;
        JsonObject Deck(int s)
        {
            var a0 = s * 25 * 0.15 / 500;
            var path = Enumerable.Range(0, 26).Select(j => { var a = a0 + j * 0.15 / 500; return new Vec3(500 * Math.Sin(a), 500 - 500 * Math.Cos(a), 1); }).ToList();
            var p0 = path[0];
            var lat = new Vec3(-Math.Sin(a0), Math.Cos(a0), 0);
            return new JsonObject
            {
                ["points"] = Js([p0 - lat * 6 + new Vec3(0, 0, 0.6), p0 - lat * 6, p0 + lat * 6, p0 + lat * 6 + new Vec3(0, 0, 0.6)]), ["diameter"] = 0.016,
                ["count"] = 25, ["spacing"] = 0.15, ["path"] = Js(path), [FreeBars.AlignKey] = true,
                ["hooks"] = new JsonObject { ["start"] = new JsonObject { ["angle"] = 135 }, ["end"] = new JsonObject { ["angle"] = 135 } },
            };
        }
        var f = F();
        var sw = Stopwatch.StartNew();
        f.RunDiff("edit.batch", new JsonObject { ["steps"] = new JsonArray([.. Enumerable.Range(0, n).Select(s => (JsonNode)new JsonObject { ["command"] = "rebar.addBar", ["args"] = Deck(s) })]) });
        output.WriteLine($"{n} turned sets of 25 ({n * 25} bars), batch and its diff: {sw.ElapsedMilliseconds} ms");
    }
}
