using System.ComponentModel;
using Lapin.Package;
using Xunit;

namespace Lapin.Engine.Tests;

/// <summary>
/// Forum topic 672: on Windows the engine stopped at its start with "Win32Exception: Access is denied". The sweep of the
/// project copies asked whether the Lapin that left each one still runs, and Windows refused to open the process that now had
/// its id (a protected one, an antivirus's). A process that cannot be asked is taken as running: its copy is kept, nothing throws.
/// </summary>
public class PackageBasesAliveTests
{
    [Fact]
    public void A_process_Windows_refuses_to_open_is_taken_as_running_and_nothing_throws()
    {
        Assert.True(PackageBases.Alive(4242, _ => throw new Win32Exception(5, "Access is denied")));
    }

    [Fact]
    public void A_process_that_is_gone_or_ended_is_not_running()
    {
        Assert.False(PackageBases.Alive(4242, _ => throw new ArgumentException("not running")));
        Assert.False(PackageBases.Alive(4242, _ => throw new InvalidOperationException("exited")));
        Assert.False(PackageBases.Alive(4242, _ => true));
        Assert.True(PackageBases.Alive(4242, _ => false));
    }

    [Fact]
    public void This_process_is_running_and_an_unused_id_is_not()
    {
        Assert.True(PackageBases.Alive(Environment.ProcessId));
        Assert.False(PackageBases.Alive(int.MaxValue));
    }
}
