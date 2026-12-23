using System.Runtime;
using System.Text.Json.Nodes;
using Lapin.Architecture;
using Lapin.Model;
using Lapin.Platform;
using Lapin.Studio;

namespace Lapin.Engine.Tests;

/// <summary>
/// The Sagrada Família and Trei Ierarhi examples' finding (decision 4345): the engine's memory grew Run all after Run all of a
/// notebook. A run is one step (<c>doc.begin</c> … <c>doc.commit</c>) that takes the last run's elements out and makes them again;
/// the history keeps each run as one undo step. What a run builds must not stay behind it: the heap the session keeps after the
/// sixth run is the second's, within a small share of what one run's builds hold. Measured by a full compacting collection, not
/// by the clock; in the serial collection, so no other test allocates meanwhile.
/// </summary>
[Collection(Scaling.Serial)]
public sealed class RunAllMemoryTests
{
    static JsonArray J(params JsonNode?[] v) => new(v);

    /// <summary>A part heavy enough to see: a smooth loft of 24-gons through six sections, 12 m high.</summary>
    static JsonObject Column()
    {
        static JsonArray Gon(double s)
        {
            var a = new JsonArray();
            for (var i = 0; i < 24; i++) a.Add(J(Math.Round(0.6 * s * Math.Cos(i * Math.PI / 12), 6), Math.Round(0.5 * s * Math.Sin(i * Math.PI / 12), 6)));
            return a;
        }
        double[] scales = [0.8, 0.6, 0.55, 0.6, 0.8, 1.0];
        var profiles = new JsonArray();
        for (var k = 0; k < scales.Length; k++) profiles.Add(new JsonObject { ["plane"] = "xy", ["points"] = Gon(scales[k]), ["offset"] = J(0, 0, Math.Round(12.0 * (k + 1) / 6, 4)) });
        return new()
        {
            ["ifcClass"] = IfcClass.BuildingElementProxy,
            ["params"] = new JsonArray(),
            ["bodies"] = J(new JsonObject { ["name"] = "Shaft", ["op"] = "loft", ["smooth"] = true, ["plane"] = "xy", ["points"] = Gon(1), ["profiles"] = profiles, ["origin"] = J(0, 0, 0) }),
        };
    }

    /// <summary>One Run all: the last run's elements deleted, a part made again and placed twelve times, four walls; one step.</summary>
    static List<string> RunAll(Fixture f, List<string> last)
    {
        f.Session.Begin("Run all");
        if (last.Count > 0) f.Run("element.delete", new JsonObject { ["ids"] = new JsonArray([.. last.Select(x => (JsonNode)x)]) });
        var made = new List<string>();
        var part = (string)f.Run("studio.createPart", new JsonObject { ["name"] = "column", ["def"] = Column() })!["id"]!;
        made.Add(part);
        for (var i = 0; i < 12; i++)
            made.Add((string)f.Run("studio.placePart", new JsonObject { ["typeId"] = part, ["storeyId"] = f.Storey, ["at"] = J(4.0 * i, 0), ["z"] = 0 })!["id"]!);
        made.Add(f.Wall(-2, -3, 50, -3, height: 6));
        made.Add(f.Wall(50, -3, 50, 3, height: 6));
        made.Add(f.Wall(50, 3, -2, 3, height: 6));
        made.Add(f.Wall(-2, 3, -2, -3, height: 6));
        // What the Script panel does after a run: every element's geometry asked for (the 3D view's snapshot).
        f.Session.Snapshot();
        f.Session.Commit();
        f.Session.Snapshot();
        return made;
    }

    static long Retained()
    {
        GCSettings.LargeObjectHeapCompactionMode = GCLargeObjectHeapCompactionMode.CompactOnce;
        GC.Collect(GC.MaxGeneration, GCCollectionMode.Forced, blocking: true, compacting: true);
        GC.WaitForPendingFinalizers();
        GCSettings.LargeObjectHeapCompactionMode = GCLargeObjectHeapCompactionMode.CompactOnce;
        GC.Collect(GC.MaxGeneration, GCCollectionMode.Forced, blocking: true, compacting: true);
        return GC.GetTotalMemory(false);
    }

    [Fact]
    public void Run_all_again_and_again_keeps_the_heap_of_the_second_run_and_undoes_one_run_at_a_time()
    {
        var f = new Fixture(new ArchitectureModule(), new StudioModule());
        var last = new List<string>();
        var after = new long[7];
        for (var n = 1; n <= 6; n++)
        {
            last = RunAll(f, last);
            after[n] = Retained();
        }
        var one = f.Session.Memory();
        Assert.True(one.BuildBytes > 0);
        // A run's builds held by the history (or anything else) would add about BuildBytes a run; the heap's slack, a few MB.
        var growth = after[6] - after[2];
        var allowed = Math.Max(4L << 20, one.BuildBytes);
        Assert.True(growth < allowed,
            $"The heap grew {growth >> 10} KB from the second run to the sixth (after each: {string.Join(", ", after.Skip(1).Select(b => (b >> 10) + " KB"))}); one run's builds hold about {one.BuildBytes >> 10} KB.");
        // Each run is one undo step: undone, the fifth run's elements are back; done again, the sixth's.
        var now = f.Model.AnyOrder.Count(e => e.Class == IfcClass.Wall);
        Assert.Equal(4, now);
        Assert.True(f.Session.History.CanUndo);
        Assert.Equal("Run all", f.Session.History.UndoLabel);
        f.Session.Undo();
        Assert.All(last, id => Assert.Null(f.Model.Get(id)));
        Assert.Equal(4, f.Model.AnyOrder.Count(e => e.Class == IfcClass.Wall));
        f.Session.Redo();
        Assert.All(last, id => Assert.NotNull(f.Model.Get(id)));
    }
}
