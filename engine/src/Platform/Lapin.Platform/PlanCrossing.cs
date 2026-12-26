using System.Runtime.CompilerServices;
using Lapin.Model;

namespace Lapin.Platform;

/// <summary>
/// The columns of the storeys under a plan's that its cut plane passes through (in-app report #383): a column standing on the
/// ground floor up to +6.61 is cut by the plan of a storey at +2.82 as its own storey's plan cuts it, whatever storey it is
/// contained in. Columns only: a plan shows its own storey's other elements by default (a foundation wall rising through the
/// ground floor's cut is the foundations', shown when the view lists that storey, StoreyDisplayTests). Each storey's columns are
/// listed once per model revision with their heights (<see cref="RevisionCache{T}"/>), so a plan reads the storeys under it,
/// never every element.
/// </summary>
public static class PlanCrossing
{
    static readonly HashSet<string> Tall = [IfcClass.Column];

    /// <summary>Whether an element of this class is one a plan of a storey over its own may cut.</summary>
    public static bool Rises(string cls) => Tall.Contains(cls);

    /// <summary>A storey's columns and the heights their bodies span, world.</summary>
    sealed record Spans(IReadOnlyList<(string Id, double Lo, double Hi)> Items);

    // Per session's geometry (the query context's), per storey entity, per revision.
    static readonly ConditionalWeakTable<object, RevisionCache<Spans>> Caches = new();

    static Spans Of(IQueryContext q, Entity storey)
    {
        var cache = Caches.GetValue(q.Services, _ => new RevisionCache<Spans>());
        return cache.Get(storey, q.Model, m =>
        {
            var list = new List<(string, double, double)>();
            foreach (var e in m.RelatedOf(storey.Id, IfcClass.RelContainedInSpatialStructure))
            {
                if (!Tall.Contains(e.Class) || q.Geometry(e.Id) is not { Parts.Count: > 0 } g) continue;
                double lo = double.PositiveInfinity, hi = double.NegativeInfinity;
                foreach (var p in g.Parts)
                    if (p.Bounds() is { } b) { lo = Math.Min(lo, b.Min.Z); hi = Math.Max(hi, b.Max.Z); }
                if (double.IsFinite(lo)) list.Add((e.Id, lo, hi));
            }
            return new Spans(list);
        });
    }

    /// <summary>
    /// The ids of the columns of the storeys under <paramref name="storey"/> whose bodies the plane at <paramref name="cut"/>
    /// (world) passes through: some of each under it, some over it.
    /// </summary>
    public static HashSet<string> Crossing(IQueryContext q, Entity storey, double cut)
    {
        var ids = new HashSet<string>();
        var level = storey.Num("elevation");
        foreach (var s in Spatial.Storeys(q.Model))
        {
            if (s.Id == storey.Id || s.Num("elevation") >= level - 1e-6) continue;
            foreach (var (id, lo, hi) in Of(q, s).Items)
                if (lo < cut - 1e-6 && hi > cut + 1e-6) ids.Add(id);
        }
        return ids;
    }
}
