using Lapin.Architecture;
using Lapin.Host;
using Lapin.Platform;

namespace Lapin.Engine.Tests;

/// <summary>
/// The engine's start timed (in-app report #239): each phase in one line the desktop shell writes into lapin-host.log, and how long
/// each module took to register.
/// </summary>
public sealed class StartupClockTests
{
    [Fact]
    public void The_line_names_each_phase_in_order_with_the_total()
    {
        var clock = new StartupClock(runtimeMs: 40);
        clock.Mark("product");
        clock.Mark("modules");
        Assert.Equal(["runtime", "product", "modules"], clock.Phases.Select(p => p.Phase));
        Assert.Equal(40, clock.Phases[0].Ms);
        Assert.All(clock.Phases, p => Assert.True(p.Ms >= 0));
        var line = clock.Line();
        Assert.StartsWith("lapin: started in ", line);
        Assert.Matches(@"^lapin: started in \d+ ms \(runtime 40, product \d+, modules \d+\)$", line);
    }

    [Fact]
    public void Without_the_process_start_there_is_no_runtime_phase()
    {
        var clock = new StartupClock(runtimeMs: null);
        clock.Mark("product");
        Assert.Equal(["product"], clock.Phases.Select(p => p.Phase));
    }

    [Fact]
    public void The_process_start_is_read_on_this_system()
    {
        var clock = new StartupClock();
        Assert.Equal("runtime", clock.Phases[0].Phase);
        Assert.True(clock.Phases[0].Ms >= 0);
    }

    [Fact]
    public void The_catalog_times_every_module_it_registers()
    {
        var catalog = ModuleCatalog.Create([new ArchitectureModule()]);
        Assert.Equal(["architecture", "core"], catalog.RegisterMs.Keys.Order(StringComparer.Ordinal));
        Assert.All(catalog.RegisterMs.Values, ms => Assert.True(ms >= 0));
    }
}
