using System.Runtime.CompilerServices;
using Lapin.Model;

namespace Lapin.Platform;

/// <summary>
/// The tall elements of the other storeys that a plan's cut plane passes through (in-app report #383, decisions 4638 and 4730):
/// a column standing on the ground floor up to +6.61, a wall two storeys high, a beam or a member of a frame rising past a
/// storey's cut, is cut by that storey's plan as its own storey's elements are, whatever storey it is contained in. Before
/// decision 4730 only columns were (a plan showed its own storey's other elements alone); now every element whose body crosses
/// the cut and whose class a plan cuts by its body (<see cref="Rises"/>) is. A storey's tall elements and the heights their bodies
/// span are listed once per model revision (<see cref="RevisionCache{T}"/>), each element's heights kept with its geometry
/// (measured again only when its body is rebuilt), so a plan reads the other storeys' lists, never searches every element for
/// each element.
/// </summary>
public static class PlanCrossing
{
    /// <summary>
    /// The classes a plan cuts where their bodies rise through it: walls, columns, beams, members, plates, curtain walls, piles,
    /// footings, chimneys, railings, coverings (a wall's separate finish), proxies, and the doors and windows of a tall wall.
    /// Never slabs and roofs (a roof has its own plan symbols, decision 1100), stairs and ramps (drawn by the storeys they span,
    /// <c>IStoreySpans</c>), furniture, rooms or openings.
    /// </summary>
    static readonly HashSet<string> Tall =
    [
        IfcClass.Column, IfcClass.Wall, IfcClass.Beam, "IfcMember", "IfcPlate", "IfcCurtainWall", IfcClass.Pile, IfcClass.Footing,
        "IfcChimney", "IfcRailing", "IfcCovering", IfcClass.BuildingElementProxy, IfcClass.Door, IfcClass.Window,
        // As an IFC file may name them.
        "IfcWallStandardCase", "IfcColumnStandardCase", "IfcBeamStandardCase", "IfcMemberStandardCase", "IfcPlateStandardCase",
    ];

    /// <summary>Whether an element of this class is one a plan of another storey may cut.</summary>
    public static bool Rises(string cls) => Tall.Contains(cls);

    /// <summary>A storey's tall elements and the heights their bodies span, world.</summary>
    sealed record Spans(IReadOnlyList<(string Id, double Lo, double Hi)> Items);

    // Per session's geometry (the query context's), per storey entity, per revision.
    static readonly ConditionalWeakTable<object, RevisionCache<Spans>> Caches = new();

    // An element's heights, kept with its body: a body rebuilt is a new geometry, measured again.
    sealed record Box(double Lo, double Hi);
    static readonly ConditionalWeakTable<ElementGeometry, Box> Heights = new();

    static Box HeightsOf(ElementGeometry g) => Heights.GetValue(g, x =>
    {
        double lo = double.PositiveInfinity, hi = double.NegativeInfinity;
        foreach (var p in x.Parts)
            if (p.Bounds() is { } b) { lo = Math.Min(lo, b.Min.Z); hi = Math.Max(hi, b.Max.Z); }
        return new Box(lo, hi);
    });

    static Spans Of(IQueryContext q, Entity storey)
    {
        var cache = Caches.GetValue(q.Services, _ => new RevisionCache<Spans>());
        return cache.Get(storey, q.Model, m =>
        {
            var list = new List<(string, double, double)>();
            foreach (var e in m.RelatedOf(storey.Id, IfcClass.RelContainedInSpatialStructure))
            {
                if (!Tall.Contains(e.Class) || q.Geometry(e.Id) is not { Parts.Count: > 0 } g) continue;
                var h = HeightsOf(g);
                if (double.IsFinite(h.Lo)) list.Add((e.Id, h.Lo, h.Hi));
            }
            return new Spans(list);
        });
    }

    /// <summary>
    /// The ids of the tall elements of the storeys other than <paramref name="storey"/> whose bodies the plane at
    /// <paramref name="cut"/> (world) passes through: some of each under it, some over it. Those of the storeys under it rising
    /// through it, and those of the storeys over it hanging down through it (a wall whose base is set below its level).
    /// </summary>
    public static HashSet<string> Crossing(IQueryContext q, Entity storey, double cut)
    {
        var ids = new HashSet<string>();
        foreach (var s in Spatial.Storeys(q.Model))
        {
            if (s.Id == storey.Id) continue;
            foreach (var (id, lo, hi) in Of(q, s).Items)
                if (lo < cut - 1e-6 && hi > cut + 1e-6) ids.Add(id);
        }
        return ids;
    }

    /// <summary>The ids a plan view cuts of the other storeys (<see cref="Crossing"/> at its cut), empty for any other view.</summary>
    public static HashSet<string> InView(IQueryContext q, Entity view)
    {
        if (view.Str("kind") is not ("plan" or null) || SitePlans.Of(view) != null || q.Model.Get(view.Str("storeyId") ?? "") is not { Class: IfcClass.BuildingStorey } storey) return [];
        return Crossing(q, storey, Views.Range(q.Model, view).Cut);
    }
}
