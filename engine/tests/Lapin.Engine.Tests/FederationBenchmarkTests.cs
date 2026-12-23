using System.Diagnostics;
using System.Text.Json.Nodes;
using Lapin.Architecture;
using Lapin.Civil;
using Lapin.Host;
using Lapin.Ifc;
using Lapin.Model;
using Lapin.Platform;
using Lapin.Protocol;
using Xunit.Abstractions;

namespace Lapin.Engine.Tests;

/// <summary>
/// Federation's measurements (docs/plan-federation-chunks.md, S1), run when asked (LAPIN_FED_BENCH=1; in Release for numbers to keep):
/// (a) coordination, a host linking N copies of a sizable generated project (LAPIN_FED_N, default 8), and of an IFC file when one is
/// given (LAPIN_FED_IFC=/path/file.ifc, imported as IFC links are today); (b) a village of linked houses over a 1 km radius
/// (LAPIN_FED_HOUSES, default 400; ten types) on a flat terrain with trees. Each case imported (today's hotlinks) and held apart
/// (S2): link time, the engine's managed heap after a full collection, the undo history's bytes, save time and size, and the 3D
/// first frame's engine side (the host's snapshot, plus the separate sources' merged batches).
/// </summary>
public class FederationBenchmarkTests(ITestOutputHelper output)
{
    void Say(string line) { output.WriteLine(line); Console.WriteLine(line); }

    static long Heap() { System.Runtime.GCSettings.LargeObjectHeapCompactionMode = System.Runtime.GCLargeObjectHeapCompactionMode.CompactOnce; GC.Collect(); GC.WaitForPendingFinalizers(); GC.Collect(); return GC.GetTotalMemory(true); }

    /// <summary>A building of <paramref name="storeys"/> storeys, a grid of rooms each with a door, a slab a storey.</summary>
    static byte[] Building(int storeys, int bays, double w = 5)
    {
        var f = new Fixture(new ArchitectureModule());
        // A wall a room's side, so each has its own door.
        for (var i = 0; i <= bays; i++)
            for (var j = 0; j < bays; j++) { f.Wall(i * w, j * w, i * w, (j + 1) * w); f.Wall(j * w, i * w, (j + 1) * w, i * w); }
        foreach (var wall in f.Model.OfClass(IfcClass.Wall).ToList())
            f.Run("architecture.addDoor", new JsonObject { ["wallId"] = wall.Id, ["along"] = 1.5 });
        f.Run("architecture.addSlab", new JsonObject { ["storeyId"] = f.Storey, ["points"] = new JsonArray(new JsonArray(0, 0), new JsonArray(bays * w, 0), new JsonArray(bays * w, bays * w), new JsonArray(0, bays * w)) });
        var first = f.Storey;
        for (var s = 1; s < storeys; s++) f.Run("storey.duplicate", new JsonObject { ["id"] = first, ["withContents"] = true });
        return Bytes(f);
    }

    /// <summary>A house of a type: its footprint and rooms vary with <paramref name="type"/>, a door and windows, a floor.</summary>
    static byte[] House(int type)
    {
        var f = new Fixture(new ArchitectureModule());
        var (a, b) = (8 + type % 4 * 1.5, 7 + type % 3 * 1.5);
        var s = f.Wall(0, 0, a, 0); f.Wall(a, 0, a, b); var n = f.Wall(a, b, 0, b); f.Wall(0, b, 0, 0);
        f.Wall(a / 2, 0, a / 2, b);
        if (type % 2 == 0) f.Wall(0, b / 2, a / 2, b / 2);
        f.Run("architecture.addDoor", new JsonObject { ["wallId"] = s, ["along"] = 1.2 });
        f.Run("architecture.addWindow", new JsonObject { ["wallId"] = s, ["along"] = a - 2 });
        f.Run("architecture.addWindow", new JsonObject { ["wallId"] = n, ["along"] = 2 });
        f.Run("architecture.addSlab", new JsonObject { ["storeyId"] = f.Storey, ["points"] = new JsonArray(new JsonArray(0, 0), new JsonArray(a, 0), new JsonArray(a, b), new JsonArray(0, b)) });
        return Bytes(f);
    }

    static byte[] Bytes(Fixture f)
    {
        var path = Path.Combine(Path.GetTempPath(), $"fed-{Guid.NewGuid():N}.lapin");
        PackageFiles.Save(f.Session, path);
        var bytes = File.ReadAllBytes(path);
        File.Delete(path);
        return bytes;
    }

    sealed record Row(string Case, string Mode, int Links, int Entities, double LinkS, long HeapMb, long HistoryKb, double SaveS, long SaveKb, double FrameS, long FrameMb, long HeapAfterMb);

    /// <summary>One case measured: the sources placed by <paramref name="places"/>, imported or held apart.</summary>
    /// <summary>Which modes run (LAPIN_FED_MODES: imported, apart, or both by default): the imported cases take most of an hour at full size.</summary>
    static bool Runs(bool separate) => Environment.GetEnvironmentVariable("LAPIN_FED_MODES") is not { Length: > 0 } m || m.Contains(separate ? "apart" : "imported");

    Row? Measure(string name, bool separate, IReadOnlyList<byte[]> sources, IReadOnlyList<(int Source, double X, double Y, double Rotation)> places, Action<Fixture>? site = null)
    {
        if (!Runs(separate)) return null;
        LinkedModels.Clear();
        var baseHeap = Heap();
        var host = new Fixture(new ArchitectureModule(), new CivilModule());
        site?.Invoke(host);
        var sw = Stopwatch.StartNew();
        foreach (var (src, x, y, rot) in places)
        {
            var place = new HotLinks.Placing(x, y, rot);
            if (separate) HotLinks.LinkSeparate(host.Session, sources[src], $"source-{src}.lapin", null, place, out _);
            else HotLinks.Link(host.Session, sources[src], $"source-{src}.lapin", null, place, out _);
        }
        var linkS = sw.Elapsed.TotalSeconds;
        var heap = (Heap() - baseHeap) >> 20;
        var mem = host.Session.Memory();
        var path = Path.Combine(Path.GetTempPath(), $"fed-host-{Guid.NewGuid():N}.lapin");
        sw.Restart();
        PackageFiles.Save(host.Session, path);
        var saveS = sw.Elapsed.TotalSeconds;
        var saveKb = new FileInfo(path).Length >> 10;
        File.Delete(path);
        // The 3D's first frame on the engine side: the host's snapshot (what opening sends) and, held apart, each source's batches once
        // (in a method of its own, so nothing it made outlives it in a Debug build).
        sw.Restart();
        var wire = Frame(host, separate, baseHeap);
        var frameS = sw.Elapsed.TotalSeconds;
        // Everything built and shown once: what the engine keeps while the project is open.
        var after = (Heap() - baseHeap) >> 20;
        var row = new Row(name, separate ? "apart" : "imported", places.Count, host.Model.Entities.Count(), linkS, heap, mem.HistoryBytes >> 10, saveS, saveKb, frameS, wire >> 20, after);
        Say($"| {row.Case} | {row.Mode} | {row.Links} | {row.Entities:N0} | {row.LinkS:0.0} | {row.HeapMb:N0} | {row.HeapAfterMb:N0} | {row.HistoryKb:N0} | {row.SaveS:0.00} | {row.SaveKb:N0} | {row.FrameS:0.00} | {row.FrameMb:N0} |");
        // The plan of the host's first level as the interface gets it (view.drawing): its size and marks, drawn cold (the sources'
        // plans made) and again (cached); held apart, a pick near a point too (link.pickNear, decision 4490).
        if (separate) PlanMessage(name, host);
        GC.KeepAlive(host);
        return row;
    }

    void PlanMessage(string name, Fixture host)
    {
        var view = Views.Find(host.Model, "plan:" + host.Storey)!;
        var sw = Stopwatch.StartNew();
        var cold = Views.Drawing(host.Session.Reader, view);
        var coldS = sw.Elapsed.TotalSeconds;
        sw.Restart();
        var json = Views.Drawing(host.Session.Reader, view).ToJsonString();
        var warmS = sw.Elapsed.TotalSeconds;
        var marks = cold["marks"]!.AsArray();
        var keyed = marks.Count(m => ((string?)m!["id"])?.Contains('#') == true);
        Say($"plan message, {name}: {json.Length / 1024.0:N0} KB, {marks.Count:N0} marks ({keyed:N0} of linked elements), drawn in {coldS:0.00} s cold, {warmS:0.00} s again");
        try
        {
            sw.Restart();
            var near = host.Session.Query("link.pickNear", new JsonObject { ["view"] = view.Id, ["at"] = new JsonArray(2.5, 0.1), ["radius"] = 1.0 })!.ToJsonString();
            var nearS = sw.Elapsed.TotalSeconds;
            sw.Restart();
            for (var i = 0; i < 100; i++) host.Session.Query("link.pickNear", new JsonObject { ["view"] = view.Id, ["at"] = new JsonArray(2.5 + i * 0.37, 0.1 + i * 0.11), ["radius"] = 1.0 });
            Say($"pick near a point, {name}: {near.Length / 1024.0:N1} KB, first {nearS * 1000:0.0} ms, then {sw.Elapsed.TotalMilliseconds / 100:0.00} ms an ask");
        }
        catch (Exception e) when (e is CommandException or KeyNotFoundException or InvalidOperationException) { Say($"pick near a point: not asked ({e.Message})"); }
    }

    [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.NoInlining)]
    long Frame(Fixture host, bool separate, long baseHeap)
    {
        var snap = host.Session.Snapshot();
        long wire = snap.Render.Sum(Session.WireBytes) + (snap.Meshes ?? []).Sum(Session.WireBytes);
        if (separate)
            foreach (var l in Links.All(host.Model).Where(LinkedModels.IsSeparate).GroupBy(LinkedModels.HashOfLink).Select(g => g.First()))
                wire += LinkedModels.MeshesOf(host.Model, l, null)["batches"]!.ToJsonString().Length;
        return wire;
    }

    /// <summary>
    /// Where a held source's memory goes (S4's first question, LAPIN_FED_PROBE=1): one building held apart, measured after its
    /// link (the source loaded and its load's render kept), after its 3D merged, after its batches sent once as JSON; beside the same
    /// project opened as a project of its own and imported once as today's hotlinks.
    /// </summary>
    [Fact]
    public void Probe_when_asked()
    {
        if (Environment.GetEnvironmentVariable("LAPIN_FED_PROBE") != "1") return;
        var building = Building(6, 8);
        // Each part in a method of its own, so what it made is gone (a Debug build keeps a method's temporaries to its end).
        ProbeHeld(building);
        ProbeOpened(building);
        ProbeImported(building);
    }

    static long Mb(long b) => b >> 20;

    [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.NoInlining)]
    void ProbeHeld(byte[] building)
    {
        LinkedModels.Clear();
        var h0 = Heap();
        var host = new Fixture(new ArchitectureModule());
        var hash = LinkHeld(host, building);
        var linked = Heap() - h0;
        Merge(hash);
        var merged = Heap() - h0;
        var text = SendOnce(hash);
        var sent = Heap() - h0;
        var s = LinkedModels.Held.Single(x => x.Hash == hash);
        Say($"held apart: linked {Mb(linked)} MB, its 3D merged {Mb(merged)} MB (batches {Mb(s.MergedBytes)} MB), after its batches sent once as JSON ({Mb(text)} MB of text) {Mb(sent)} MB; its builds {s.Session.BuiltCount} ({Mb(s.Session.HeldBytes.Live)} MB estimated), entities {s.Session.Model.Entities.Count():N0}");
        GC.KeepAlive(host);
        LinkedModels.Clear();
    }

    [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.NoInlining)]
    static string LinkHeld(Fixture host, byte[] building) => (string)HotLinks.LinkSeparate(host.Session, building, "probe.lapin", null, new HotLinks.Placing(0, 0, 0), out _)["hash"]!;

    [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.NoInlining)]
    static void Merge(string hash) => LinkedModels.ExtentOf(LinkedModels.Held.Single(x => x.Hash == hash));

    [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.NoInlining)]
    static long SendOnce(string hash) => LinkedModels.Batches(LinkedModels.Held.Single(x => x.Hash == hash)).ToJsonString().Length;

    [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.NoInlining)]
    void ProbeOpened(byte[] building)
    {
        var h0 = Heap();
        var own = new Fixture(new ArchitectureModule());
        var path = Path.Combine(Path.GetTempPath(), $"fed-probe-{Guid.NewGuid():N}.lapin");
        File.WriteAllBytes(path, building);
        PackageFiles.Open(own.Session, path);
        File.Delete(path);
        var opened = Heap() - h0;
        var items = SnapshotCount(own);
        var shown = Heap() - h0;
        Say($"opened as its own project: {Mb(opened)} MB, after its snapshot ({items} items) {Mb(shown)} MB; its builds {own.Session.BuiltCount} ({Mb(own.Session.HeldBytes.Live)} MB estimated)");
        GC.KeepAlive(own);
    }

    [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.NoInlining)]
    static int SnapshotCount(Fixture f) => f.Session.Snapshot().Render.Count;

    [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.NoInlining)]
    void ProbeImported(byte[] building)
    {
        var h0 = Heap();
        var imp = new Fixture(new ArchitectureModule());
        HotLinks.Link(imp.Session, building, "probe.lapin", null, new HotLinks.Placing(0, 0, 0), out _);
        var imported = Heap() - h0;
        var items = SnapshotCount(imp);
        var shown = Heap() - h0;
        Say($"imported once: {Mb(imported)} MB, after its snapshot ({items} items) {Mb(shown)} MB; its builds {imp.Session.BuiltCount} ({Mb(imp.Session.HeldBytes.Live)} MB estimated), undo {Mb(imp.Session.Memory().HistoryBytes)} MB");
        GC.KeepAlive(imp);
    }

    [Fact]
    public void Benchmark_when_asked()
    {
        if (Environment.GetEnvironmentVariable("LAPIN_FED_BENCH") != "1") return;
        var n = int.TryParse(Environment.GetEnvironmentVariable("LAPIN_FED_N"), out var nn) ? nn : 8;
        var houses = int.TryParse(Environment.GetEnvironmentVariable("LAPIN_FED_HOUSES"), out var hh) ? hh : 400;
        Say("| Case | Mode | Links | Host entities | Link (s) | Heap after linking (MB) | Heap after 3D (MB) | Undo (KB) | Save (s) | Save (KB) | 3D first frame, engine (s) | 3D sent (MB) |");
        Say("|---|---|---|---|---|---|---|---|---|---|---|---|");

        // (a) Coordination: N copies of a building of 6 storeys of 8 × 8 rooms, side by side.
        var building = Building(6, 8);
        var places = Enumerable.Range(0, n).Select(i => (0, i * 40.0, 0.0, 0.0)).ToList();
        Measure($"coordination, {n} × 6-storey building", false, [building], places);
        Measure($"coordination, {n} × 6-storey building", true, [building], places);

        // An IFC file linked N times, as IFC links are today (S2 holds Lapin hotlinks apart first; IFC links follow in S2c/S3).
        if (Environment.GetEnvironmentVariable("LAPIN_FED_IFC") is { Length: > 0 } ifc && File.Exists(ifc))
        {
            var bytes = File.ReadAllBytes(ifc);
            var copies = Math.Min(n, 3);
            LinkedModels.Clear();
            var baseHeap = Heap();
            var host = new Fixture(new ArchitectureModule(), new CivilModule());
            var sw = Stopwatch.StartNew();
            for (var i = 0; i < copies; i++) IfcImport.Link(host.Session, bytes, Path.GetFileName(ifc), ifc, new IfcImportOptions("auto"), out _);
            var linkS = sw.Elapsed.TotalSeconds;
            var heap = (Heap() - baseHeap) >> 20;
            sw.Restart();
            var snap = host.Session.Snapshot();
            Say($"| IFC {Path.GetFileName(ifc)} × {copies} | imported | {copies} | {host.Model.Entities.Count():N0} | {linkS:0.0} | {heap:N0} | | {host.Session.Memory().HistoryBytes >> 10:N0} | | | {sw.Elapsed.TotalSeconds:0.00} | {(snap.Render.Sum(Session.WireBytes) + (snap.Meshes ?? []).Sum(Session.WireBytes)) >> 20:N0} |");
        }

        // (b) A village: ten house types, placed on a spiral over a 1 km radius, on a flat terrain with trees.
        var types = Enumerable.Range(0, 10).Select(House).ToList();
        var rnd = new Random(7);
        var homes = new List<(int, double, double, double)>();
        for (var i = 0; i < houses; i++)
        {
            var r = 1000 * Math.Sqrt((i + 0.5) / houses);
            var a = i * 2.399963;
            homes.Add((rnd.Next(10), Math.Round(r * Math.Cos(a), 2), Math.Round(r * Math.Sin(a), 2), rnd.Next(4) * 90.0));
        }
        void Site(Fixture f)
        {
            f.Run("civil.addFlatTerrain", new JsonObject { ["x1"] = -1050, ["y1"] = -1050, ["x2"] = 1050, ["y2"] = 1050, ["elevation"] = -0.1, ["storeyId"] = f.Storey });
            // Trees over a few woods (each planting one element of many trees: 0.3 a 100 m², about 2,000 in all).
            for (var k = 0; k < 8; k++)
            {
                var (cx, cy) = (Math.Cos(k * 0.785) * 600, Math.Sin(k * 0.785) * 600);
                try
                {
                    f.Run("civil.addPlanting", new JsonObject
                    {
                        ["storeyId"] = f.Storey, ["density"] = 0.3, ["seed"] = k,
                        ["points"] = new JsonArray(new JsonArray(cx - 150, cy - 150), new JsonArray(cx + 150, cy - 150), new JsonArray(cx + 150, cy + 150), new JsonArray(cx - 150, cy + 150)),
                    });
                }
                catch (CommandException e) { Say($"(trees left out: {e.Message})"); break; }
            }
        }
        Measure($"village, {houses} houses of 10 types", false, types, homes, Site);
        Measure($"village, {houses} houses of 10 types", true, types, homes, Site);
    }
}
