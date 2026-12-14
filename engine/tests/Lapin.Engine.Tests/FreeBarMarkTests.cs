using System.Text.Json.Nodes;
using Lapin.Architecture;
using Lapin.Drafting;
using Lapin.Geometry;
using Lapin.Rebar;
using Lapin.Structure;

namespace Lapin.Engine.Tests;

/// <summary>
/// A free bar's mark and the bending schedule (decision 3464): bars added in one batch or in several take the same marks, and the
/// schedule writes one row a mark, its bars bent in 3D grouped as the planar ones (a bridge's 54 marks were 233 rows, a row for
/// each set bent in 3D; an earlier run of its script, which gave each set a mark of its own, reported 4,736).
/// </summary>
public class FreeBarMarkTests
{
    static Fixture F() => new(new ArchitectureModule(), new StructureModule(), new DraftingModule(), new RebarModule());

    static JsonArray Js(IEnumerable<Vec3> pts) => new([.. pts.Select(p => (JsonNode)new JsonArray(p.X, p.Y, p.Z))]);

    /// <summary>A U bar in the plane x = <paramref name="x"/>, a set of three upwards.</summary>
    static JsonObject Flat(double x, int? mark) => With(new JsonObject
    {
        ["points"] = Js([new Vec3(x, 0, 1.6), new Vec3(x, 0, 1.0), new Vec3(x, 1.2, 1.0), new Vec3(x, 1.2, 1.6)]),
        ["diameter"] = 0.016, ["count"] = 3, ["spacing"] = 0.15, ["direction"] = new JsonArray(0, 0, 1),
    }, mark);

    /// <summary>A bar bent in 3D (its last leg out of the plane of the first two) at x, <paramref name="leg"/> long.</summary>
    static JsonObject Bent(double x, double leg, int? mark) => With(new JsonObject
    {
        ["points"] = Js([new Vec3(x, 0, 1.0), new Vec3(x, 1.5, 1.0), new Vec3(x, 1.5, 1.6), new Vec3(x + leg, 1.5, 1.6)]),
        ["diameter"] = 0.012, ["count"] = 2, ["spacing"] = 0.2, ["direction"] = new JsonArray(0, 0, 1),
    }, mark);

    static JsonObject With(JsonObject o, int? mark) { if (mark is { } m) o["mark"] = m; return o; }

    static JsonObject Batch(IEnumerable<JsonObject> bars) => new()
    {
        ["steps"] = new JsonArray([.. bars.Select(b => (JsonNode)new JsonObject { ["command"] = "rebar.addBar", ["args"] = b.DeepClone() })]),
    };

    static List<JsonObject> Bars(bool marked) =>
    [
        .. Enumerable.Range(0, 12).Select(i => (i % 3) switch
        {
            0 => Flat(i * 0.4, marked ? 1 : null),
            1 => Bent(i * 0.4, 0.6, marked ? 2 : null),
            // Mark 3: bent bars of two lengths, written 3a and 3b.
            _ => Bent(i * 0.4, i < 6 ? 0.6 : 0.9, marked ? 3 : null),
        }),
    ];

    /// <summary>The bars added in batches of <paramref name="size"/>: each bar's mark in the order added, and the bending schedule's rows (mark, count).</summary>
    static (List<string> Marks, List<(string Mark, int Count)> Rows) Run(bool marked, int size)
    {
        var f = F();
        foreach (var chunk in Bars(marked).Chunk(size)) f.Run("edit.batch", Batch(chunk));
        var st = RebarSettings.Of(f.Model);
        var marks = FreeBars.Of(f.Model).OrderBy(e => FreeBars.SpecOf(e).Points[0].X).Select(e => RebarMarks.TextOf(st, e)).ToList();
        var bending = (JsonObject)f.Session.Query("rebar.bendingSchedule", new JsonObject())!;
        var cols = bending["columns"]!.AsArray().Count;
        var rows = bending["rows"]!.AsArray().Select(r => ((string)r![0]!, (int)r[cols - 4]!)).ToList();
        return (marks, rows);
    }

    [Fact]
    public void One_batch_or_several_give_the_same_marks_and_the_same_schedule()
    {
        foreach (var marked in new[] { true, false })
        {
            var one = Run(marked, 100);
            foreach (var size in new[] { 1, 4, 5 })
            {
                var some = Run(marked, size);
                Assert.Equal(one.Marks, some.Marks);
                Assert.Equal(one.Rows, some.Rows);
            }
        }
    }

    [Fact]
    public void The_bending_schedule_writes_a_mark_once_its_3d_bars_grouped_and_lettered_by_length()
    {
        var (marks, rows) = Run(marked: true, 100);
        Assert.Equal(["1", "2", "3"], marks.Distinct());
        // Mark 1: four planar sets of three; mark 2: four 3D sets of two, one row; mark 3: its 3D bars in two lengths, 3a and 3b.
        Assert.Equal([("1", 12), ("2", 8), ("3a", 4), ("3b", 4)], rows);
        // Unmarked, each bar takes the next mark: a row each.
        var (own, ownRows) = Run(marked: false, 100);
        Assert.Equal(12, own.Distinct().Count());
        Assert.Equal(12, ownRows.Count);
    }
}
