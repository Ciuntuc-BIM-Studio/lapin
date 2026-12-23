using System.Runtime;

namespace Lapin.Platform;

/// <summary>
/// What the engine holds in memory, as a report (forum topic 391, decision 2345): the collector's heap, what it committed and
/// the process's working set, the collector's kind and heaps, and the session's own share: its builds (estimated bytes, as
/// <see cref="SessionTuning"/> counts them), what they read (the dependency sets an edit looks up), the earlier builds kept for
/// undo, the undo steps and what they hold beyond the model (estimated, <see cref="History.HeldBytes"/>; decision 4347). <c>Reads</c> are the builds' own (each kept by its build), <c>SharedReads</c> those of the shared sets
/// (<see cref="ReadGroup"/>, kept once however many builds read them). Shown in Help → About and carried by in-app reports (`engine` in the diagnostics); the scale guard
/// (scripts/perf-guard.mjs) holds the heap under its budget. Nothing of the project but counts.
/// </summary>
public sealed record MemoryReport(
    long HeapBytes, long CommittedBytes, long WorkingSetBytes, long AvailableBytes,
    string Collector, int Cores,
    int Builds, long BuildBytes, long EarlierBytes, int ReleasedBuilds,
    long Reads, int ReadKeys, int MaxReads, string? MaxReadsClass,
    int SharedGroups, long SharedReads,
    IReadOnlyList<ClassReads> ReadsByClass,
    int UndoSteps = 0, long HistoryBytes = 0,
    int LinkedSources = 0, long LinkedBytes = 0);

/// <summary>A class's builds and what they read in all, the most first.</summary>
public sealed record ClassReads(string Class, int Builds, long Reads, int MaxReads);

public sealed partial class Session
{
    /// <summary>What the engine holds now (<see cref="MemoryReport"/>); cheap: counts the builds, never walks the heap.</summary>
    public MemoryReport Memory()
    {
        var info = GC.GetGCMemoryInfo();
        long reads = 0;
        var max = 0;
        string? maxClass = null;
        var byClass = new Dictionary<string, (int Builds, long Reads, int Max)>(StringComparer.Ordinal);
        foreach (var (id, b) in _built)
        {
            var n = b.Reads.Count;
            reads += n;
            var cls = _store.Get(id)?.Class ?? "?";
            var c = byClass.GetValueOrDefault(cls);
            byClass[cls] = (c.Builds + 1, c.Reads + n, Math.Max(c.Max, n));
            if (n > max) { max = n; maxClass = cls; }
        }
        return new MemoryReport(
            info.HeapSizeBytes, info.TotalCommittedBytes, Environment.WorkingSet, info.TotalAvailableMemoryBytes,
            Collector(), Environment.ProcessorCount,
            _built.Count, _liveBytes, _earlierBytes, _releasedCount,
            reads, _readers.Count + _groupsOf.Count, max, maxClass,
            _groupMembers.Count, _groupMembers.Keys.Sum(g => (long)g.Count),
            [.. byClass.OrderByDescending(kv => kv.Value.Reads).Take(8).Select(kv => new ClassReads(kv.Key, kv.Value.Builds, kv.Value.Reads, kv.Value.Max))],
            _history.Done.Count, _history.UndoBytes,
            // The linked projects held apart (docs/plan-federation-chunks.md, S2): once per source, however many links place it.
            LinkedModels.Held.Count, LinkedModels.Held.Sum(x => x.Bytes));
    }

    /// <summary>The collector's kind: workstation, or server with its heaps (adaptive, .NET's DATAS, unless their count is set).</summary>
    static string Collector()
    {
        if (!GCSettings.IsServerGC) return "workstation";
        return AppContext.GetData("GCHeapCount") is { } v && int.TryParse(v.ToString(), out var n) && n > 0 ? $"server, {n} heaps" : "server, adaptive heaps";
    }
}
