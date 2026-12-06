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
