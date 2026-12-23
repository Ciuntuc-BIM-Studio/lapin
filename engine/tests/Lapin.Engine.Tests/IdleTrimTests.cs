using Lapin.Host;

namespace Lapin.Engine.Tests;

/// <summary>The engine's memory given back once it rests (forum topic 391, decision 1206; IdleTrim.cs).</summary>
public class IdleTrimTests
{
    const long MB = 1L << 20;

    [Fact]
    public void Gives_back_only_after_a_rest_and_real_work_with_slack_to_return()
    {
        var rested = IdleTrim.IdleAfter + TimeSpan.FromSeconds(1);
        // A tower opened and edited (gigabytes allocated), the collector holding twice its heap: given back.
        Assert.True(IdleTrim.Wanted(rested, 4096 * MB, 2048 * MB, 900 * MB));
        // Still working: never in the middle of it.
        Assert.False(IdleTrim.Wanted(TimeSpan.FromSeconds(3), 4096 * MB, 2048 * MB, 900 * MB));
        // A few small calls since the last time: not worth a collection.
        Assert.False(IdleTrim.Wanted(rested, 50 * MB, 2048 * MB, 900 * MB));
        // Nothing much held beyond the heap: nothing to give back.
        Assert.False(IdleTrim.Wanted(rested, 4096 * MB, 1000 * MB, 900 * MB));
    }

    /// <summary>
    /// Decision 4345: the holes inside the heap and what it grew since the last trim count as slack (the workstation collector leaves the large object heap's where they
    /// are: 250 to 390 MB of a 400 MB live heap Run all after Run all of a notebook), and the trim runs on either collector.
    /// </summary>
    [Fact]
    public void The_heaps_holes_count_as_slack_on_either_collector()
    {
        var rested = IdleTrim.IdleAfter + TimeSpan.FromSeconds(1);
        Assert.False(IdleTrim.Wanted(rested, 0, 4096 * MB, 1000 * MB, 900 * MB));
        Assert.True(IdleTrim.Wanted(rested, 0, 4096 * MB, 1000 * MB, 900 * MB, fragmented: 300 * MB));
        Assert.False(IdleTrim.Wanted(rested, 1, 4096 * MB, 1000 * MB, 900 * MB, fragmented: 300 * MB));
        // The heap grew 400 MB since the last trim (a Run all's dead objects): given back too.
        Assert.True(IdleTrim.Wanted(rested, 0, 4096 * MB, 780 * MB, 770 * MB, fragmented: 10 * MB, grownSinceTrim: 400 * MB));
        Assert.False(IdleTrim.Wanted(rested, 0, 4096 * MB, 780 * MB, 770 * MB, fragmented: 10 * MB, grownSinceTrim: 100 * MB));
        Assert.Equal(Environment.GetEnvironmentVariable("LAPIN_IDLE_TRIM") != "0", IdleTrim.Enabled);
    }

    [Fact]
    public void Never_while_a_call_runs_however_long()
    {
        var rested = IdleTrim.IdleAfter + TimeSpan.FromMinutes(2);
        // An import of a 700 MB IFC file, one call of two minutes: gigabytes allocated and held, still no trim while it runs.
        Assert.False(IdleTrim.Wanted(rested, 1, 8192 * MB, 6144 * MB, 2048 * MB));
        Assert.True(IdleTrim.Wanted(rested, 0, 8192 * MB, 6144 * MB, 2048 * MB));
    }

    [Fact]
    public void A_call_counts_while_it_runs_and_its_end_starts_the_rest()
    {
        using var trim = new IdleTrim(TimeSpan.FromHours(1));
        Assert.Equal(0, trim.InFlight);
        var a = trim.Begin();
        var b = trim.Begin();
        Assert.Equal(2, trim.InFlight);
        a.Dispose();
        a.Dispose(); // ended once only
        Assert.Equal(1, trim.InFlight);
        b.Dispose();
        Assert.Equal(0, trim.InFlight);
        // The rest starts at the end of the call, not at its start.
        Assert.True(trim.Rested < TimeSpan.FromSeconds(5));
    }

    [Fact]
    public void A_trim_collects_and_counts_itself()
    {
        using var trim = new IdleTrim(TimeSpan.FromHours(1));
        var before = GC.CollectionCount(GC.MaxGeneration);
        trim.Trim();
        Assert.Equal(1, trim.Trims);
        Assert.True(GC.CollectionCount(GC.MaxGeneration) > before);
        Assert.True(trim.Last.Before > 0 && trim.Last.After > 0);
    }
}
