using System.Diagnostics;
using System.Globalization;
using System.Text;

namespace Lapin.Host;

/// <summary>
/// Where the engine's start goes (in-app report #239: a start of 15 s on a Linux computer): each phase's milliseconds, said in
/// one line on the error stream when the engine is ready, which the desktop shell writes into lapin-host.log, so a user's log
/// shows it. The first phase, "runtime", is the time from the process's start to the first line of Program (the .NET runtime
/// starting, a single-file bundle opened); the others are measured from one mark to the next.
/// </summary>
public sealed class StartupClock
{
    readonly Stopwatch _watch = Stopwatch.StartNew();
    readonly List<(string Phase, double Ms)> _phases = [];
    double _last;

    public StartupClock() : this(SinceProcessStart()) { }

    /// <summary>A clock whose first phase, "runtime", took <paramref name="runtimeMs"/> (null when the process's start cannot be read).</summary>
    public StartupClock(double? runtimeMs)
    {
        if (runtimeMs is { } r and >= 0) _phases.Add(("runtime", r));
    }

    /// <summary>The phase that ends now, named.</summary>
    public void Mark(string phase)
    {
        var now = _watch.Elapsed.TotalMilliseconds;
        _phases.Add((phase, now - _last));
        _last = now;
    }

    public IReadOnlyList<(string Phase, double Ms)> Phases => _phases;

    /// <summary>The line said: <c>lapin: started in 1234 ms (runtime 80, product 2, modules 410, …)</c>.</summary>
    public string Line()
    {
        var total = _phases.Sum(p => p.Ms);
        var s = new StringBuilder("lapin: started in ").Append(Ms(total)).Append(" ms (");
        s.AppendJoin(", ", _phases.Select(p => $"{p.Phase} {Ms(p.Ms)}"));
        return s.Append(')').ToString();
    }

    static string Ms(double ms) => Math.Round(ms).ToString(CultureInfo.InvariantCulture);

    /// <summary>The milliseconds since this process started, or null where the system does not say.</summary>
    static double? SinceProcessStart()
    {
        try
        {
            using var p = Process.GetCurrentProcess();
            return (DateTime.Now - p.StartTime).TotalMilliseconds;
        }
        catch (Exception e) when (e is InvalidOperationException or NotSupportedException or System.ComponentModel.Win32Exception) { return null; }
    }
}
