using Lapin.Drawing.Hatch;
using Lapin.Geometry;
using Lapin.Model;
using Lapin.Platform;

namespace Lapin.Architecture;

/// <summary>
/// The walls that are the building's, for its footprint and its gross floor area (decision 5308): a fence or a garden wall
/// standing on the ground storey is not the building. Left out: a wall or curtain wall set to the site role (on it or its
/// type); and, on a storey with rooms, an automatic one that bounds none of them (the building is what encloses its rooms).
/// A wall given another role (external, party, internal) always counts, so a room-less annex is kept by saying so.
/// </summary>
public static partial class AreaPlans
{
    /// <summary>A storey's free space among the building's walls, and what was left out (none left out: the rooms' own free space).</summary>
    public sealed record BuildingFree(FreeSpace? Space, IReadOnlyList<string> LeftOut);

    /// <summary>How close a room's outline comes to a wall's outline for the wall to bound it (m).</summary>
    const double Touch = 0.01;

    static readonly RevisionCache<BuildingFree> SpaceCache = new();
    static readonly System.Collections.Concurrent.ConcurrentDictionary<double, RevisionCache<BuildingFree>> PlaneCaches = new();

    /// <summary>
    /// The free space of a storey's building at <paramref name="plane"/> over it (null: the rooms' plane), the walls that are not the
    /// building's taken out. Kept per storey and model revision with what it read (<see cref="RevisionCache{T}"/>, audit P3), as the
    /// rooms' own free space is: the summary, the area schemes' footprint and the area groups ask it of each storey, each scheme.
    /// </summary>
    public static BuildingFree BuildingSpace(IModelView m, IServices services, string storeyId, double? plane = null)
    {
        if (m.Get(storeyId) is not { Class: IfcClass.BuildingStorey } storey) return new(RoomBounds.Of(m, services, storeyId, null, plane), []);
        var at = RoomBounds.Plane(plane);
        var cache = at is { } h ? PlaneCaches.GetOrAdd(h, _ => new()) : SpaceCache;
        return cache.Get(storey, m, t => Solve(t, services, storeyId, at));
    }

    static BuildingFree Solve(IModelView m, IServices services, string storeyId, double? plane)
    {
        var free = RoomBounds.Of(m, services, storeyId, null, plane);
        if (free == null || m.Get(storeyId) is not { Class: IfcClass.BuildingStorey } storey) return new(free, []);
        var z = storey.Num("elevation") + (plane ?? RoomBounds.Height);
        var cutters = services.Get<ICutters>();
        // The elements rooms are found among, where they cross the plane, each with its outline there: the storey's own first,
        // those of the other storeys crossing it (a wall of the storey below rising through this one) only once one is left out.
        var cut = new List<(Entity Element, IReadOnlyList<Vec2> Print)>();
        void Cut(bool own)
        {
            if (cutters == null) return;
            // In a build, the other storeys' elements are looked at past the view (NearReads.AtLevel), read through it once across the plane.
            var inner = own ? null : NearReads.Past(m);
            foreach (var cls in RoomBounds.Bounding)
                foreach (var found in own ? m.OfClass(cls) : NearReads.AtLevel(m, cls, z))
                {
                    var e = found;
                    if (inner != null)
                    {
                        if (Spatial.StoreyOf(inner, found.Id)?.Id == storeyId) continue;
                        Solid? probe;
                        try { probe = cutters.EnvelopeOf(found, inner); }
                        catch (Exception ex) when (ex is ModelException or InvalidOperationException or ArgumentException) { continue; }
                        if (probe == null || Lapin.Geometry.Measure.Bounds(probe) is not { } pb || pb.Min.Z >= z || pb.Max.Z <= z || m.Get(found.Id) is not { } read) continue;
                        e = read;
                    }
                    if ((Spatial.StoreyOf(m, e.Id)?.Id == storeyId) != own) continue;
                    if (DesignOptions.Any(m) && !DesignOptions.Seen(m, DesignOptions.OptionOf(m, e), null)) continue;
                    Solid? env;
                    try { env = cutters.EnvelopeOf(e, m); }
                    catch (Exception ex) when (ex is ModelException or InvalidOperationException or ArgumentException) { continue; }
                    if (env == null || Lapin.Geometry.Measure.Bounds(env) is not { } b || b.Min.Z >= z || b.Max.Z <= z) continue;
                    if (Footprint(e, m, services, z) is { Count: >= 3 } print) cut.Add((e, print));
                }
        }
        Cut(own: true);
        // The regions of the storey's rooms (indoor ones), their outlines along the faces of the walls round them.
        var regions = m.OfClass(Rooms.Class)
            .Where(r => Spatial.StoreyOf(m, r.Id)?.Id == storeyId && !BuildingSummary.Outdoor(r))
            .Select(r => InsidePoint(r)).OfType<Vec2>()
            .Select(p => free.InMaterial(p) ? null : free.Around(p)).OfType<FreeRegion>()
            .Select(r => (IReadOnlyList<IReadOnlyList<Vec2>>)[r.Outer, .. r.Islands]).ToList();
        var left = new List<string>();
        foreach (var (e, print) in cut)
        {
            if (!Bounding.Contains(e.Class)) continue;
            var own = OwnRole(m, e);
            if (own == "site" || (own == null && regions.Count > 0 && !regions.Any(loops => loops.Any(l => Borders(print, l))))) left.Add(e.Id);
        }
        if (left.Count == 0) return new(free, []);
        // The free space made again without them: the storey's other walls and what the other storeys' walls take across the
        // plane, as RoomBounds takes them (audit 02.01.2027: those went, and a storey under a two-storey wall measured nothing).
        Cut(own: false);
        var kept = cut.Where(x => !left.Contains(x.Element.Id)).Select(x => (IReadOnlyList<IReadOnlyList<Vec2>>)[x.Print]).ToList();
        kept.AddRange(RoomDividers.Areas(m, storeyId));
        return new(FreeSpace.Of(kept), left);
    }

    /// <summary>Whether a wall's outline and a room's run along each other: a corner of one within <see cref="Touch"/> of the other.</summary>
    static bool Borders(IReadOnlyList<Vec2> print, IReadOnlyList<Vec2> loop) =>
        loop.Any(c => DistanceTo(print, c) < Touch) || print.Any(c => DistanceTo(loop, c) < Touch);

    /// <summary>A point inside a room: the point it was found round, else one inside its stored outline.</summary>
    static Vec2? InsidePoint(Entity room)
    {
        if (Rooms.Seed(room) is { } seed) return seed;
        if (Rooms.Stored(room)?.Outer is not { Count: >= 3 } o) return null;
        var centroid = new Vec2(o.Average(p => p.X), o.Average(p => p.Y));
        if (Polygon2.Contains(o, centroid)) return centroid;
        for (var i = 0; i < o.Count; i++)
        {
            var p = (o[i] + o[(i + 2) % o.Count]) * 0.5;
            if (Polygon2.Contains(o, p)) return p;
        }
        return null;
    }
}
