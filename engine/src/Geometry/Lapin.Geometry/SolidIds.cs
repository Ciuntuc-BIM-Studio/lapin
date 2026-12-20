using System.Runtime.CompilerServices;

namespace Lapin.Geometry;

/// <summary>
/// A number for each solid, its own for as long as it lives and never given to another (docs/plan-boolean-cache.md). Solids are
/// never changed once made, so what was worked out from a list of them can be kept under their numbers: the same numbers are the
/// same solids, and keeping the numbers holds none of them alive (a reference would).
/// </summary>
public static class SolidIds
{
    static readonly ConditionalWeakTable<Solid, StrongBox<long>> Ids = new();
    static long _next;

    public static long Of(Solid s) => Ids.GetValue(s, static _ => new StrongBox<long>(Interlocked.Increment(ref _next))).Value;
}
