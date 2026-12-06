using System.Runtime;

namespace Lapin.Host;

/// <summary>
/// The engine's memory given back once it rests (forum topic 391, decision 1206). The desktop engine runs the server garbage
/// collector, which keeps a heap per core and returns little of what a big edit, an import or an open took while the computer
/// has memory to spare: on a laptop of 24 threads a tower of 28 storeys showed a working set of 9.8 GB for a model whose heap
/// is under a gigabyte. After the engine has had no call for <see cref="IdleAfter"/>, and the work since the last trim
/// allocated at least <see cref="MinAllocated"/> while the collector holds at least <see cref="MinSlack"/> more than the heap
/// it kept, one full, compacting, aggressive collection gives the rest back to the system. Nothing the session keeps is let
/// go (its caches have their own budgets, <c>SessionTuning</c>): only the collector's slack. A call arriving during it waits
/// for the pause (a few hundred milliseconds on a gigabyte of heap), once per rest. <c>LAPIN_IDLE_TRIM=0</c> turns it off.
/// </summary>
public sealed class IdleTrim : IDisposable
{
    /// <summary>How long without a call before the engine counts as resting.</summary>
    public static readonly TimeSpan IdleAfter = TimeSpan.FromSeconds(20);
    /// <summary>What must have been allocated since the last trim (a small call or two is not worth a collection).</summary>
    public const long MinAllocated = 256L << 20;
    /// <summary>How much the collector must hold beyond the heap it kept to be worth giving back.</summary>
    public const long MinSlack = 256L << 20;

    readonly Timer _timer;
    long _lastCall = Environment.TickCount64;
    long _allocatedAtTrim = GC.GetTotalAllocatedBytes();
    int _busy;

    /// <summary>How many times the memory was given back, and the working set before and after the last time (bytes).</summary>
    public int Trims { get; private set; }
    public (long Before, long After) Last { get; private set; }

    public IdleTrim(TimeSpan? every = null)
    {
        var period = every ?? TimeSpan.FromSeconds(5);
        _timer = new Timer(_ => Tick(), null, period, period);
    }

    /// <summary>Whether it is on for this process: the server collector, not turned off by <c>LAPIN_IDLE_TRIM=0</c>.</summary>
    public static bool Enabled => GCSettings.IsServerGC && Environment.GetEnvironmentVariable("LAPIN_IDLE_TRIM") != "0";

    /// <summary>A call came in: the engine is working.</summary>
    public void Touch() => Interlocked.Exchange(ref _lastCall, Environment.TickCount64);

    /// <summary>Whether to give the memory back now: rested long enough, enough allocated since, enough held beyond the heap.</summary>
    public static bool Wanted(TimeSpan idle, long allocatedSince, long committed, long heap) =>
        idle >= IdleAfter && allocatedSince >= MinAllocated && committed - heap >= MinSlack;

    void Tick()
    {
        if (Interlocked.Exchange(ref _busy, 1) == 1) return;
        try
        {
            var idle = TimeSpan.FromMilliseconds(Environment.TickCount64 - Interlocked.Read(ref _lastCall));
            var info = GC.GetGCMemoryInfo();
            if (!Wanted(idle, GC.GetTotalAllocatedBytes() - _allocatedAtTrim, info.TotalCommittedBytes, info.HeapSizeBytes)) return;
            Trim();
        }
        finally { Interlocked.Exchange(ref _busy, 0); }
    }

    /// <summary>One full compacting collection that decommits what the heap no longer needs.</summary>
    public void Trim()
    {
        var before = Environment.WorkingSet;
        GCSettings.LargeObjectHeapCompactionMode = GCLargeObjectHeapCompactionMode.CompactOnce;
        GC.Collect(GC.MaxGeneration, GCCollectionMode.Aggressive, blocking: true, compacting: true);
        _allocatedAtTrim = GC.GetTotalAllocatedBytes();
        Trims++;
        Last = (before, Environment.WorkingSet);
        if (Environment.GetEnvironmentVariable("LAPIN_IDLE_TRIM") == "log")
            Console.Error.WriteLine($"[engine] memory given back while resting: working set {before >> 20} MB -> {Last.After >> 20} MB");
    }

    public void Dispose() => _timer.Dispose();
}
