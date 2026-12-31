using Lapin.Drawing.Hatch;
using Lapin.Geometry;
using Lapin.Model;

namespace Lapin.Platform;

/// <summary>
/// What bounds rooms on a storey (docs/rooms.md): the walls, curtain walls and
/// columns standing across a plane <see cref="Height"/> over the storey,
/// their envelopes (their bodies without openings, so a door does not let a
/// room through) cut by that plane, its room separation lines
/// (<see cref="RoomDividers"/>, forum topic 80), and the free space between them. Solved
/// once per model revision and storey, and shared by every room of it: a
/// geometry producer that asks gets the reads of the first one that solved
/// it, so it is rebuilt when a wall moves just the same.
/// </summary>
/// <summary>
/// A module's own outline in plan for its elements that bound rooms (a curtain wall: a band as deep as its members), in place of
/// its envelope's section; null: the envelope's (forum topic 380, decision 1165).
/// </summary>
public interface IRoomBoundary
{
    bool Covers(string ifcClass);
    IReadOnlyList<Vec2>? Footprint(Entity element, IModelView model);
}

public static class RoomBounds
{
    /// <summary>The classes whose elements bound rooms.</summary>
    public static readonly string[] Bounding = [IfcClass.Wall, "IfcCurtainWall", IfcClass.Column];
    /// <summary>The plane rooms are found in, over their storey's elevation (m).</summary>
    public const double Height = 1.2;

    static readonly RevisionCache<FreeSpace> Cache = new();
    /// <summary>The free spaces seen from each design option (a room in it), apart from the main model's.</summary>
    static readonly System.Collections.Concurrent.ConcurrentDictionary<string, RevisionCache<FreeSpace>> OptionCaches = new();

    /// <summary>
    /// The free space of a storey's plan; null when the storey is not there. Seen from <paramref name="option"/> (a room's design
    /// option, docs/plan-design-options.md): the main model and that option's elements, with the other sets' primaries; from none,
    /// the main model and every set's primary option.
    /// </summary>
    /// <remarks>
    /// <paramref name="height"/>: the plane over the storey, for a room placed in a plan region cut at a height of its own (forum
    /// topic 635, decision 4781: a mezzanine's room found among the walls the region cuts); null: <see cref="Height"/>.
    /// </remarks>
    public static FreeSpace? Of(IModelView m, IServices services, string storeyId, string? option = null, double? height = null)
    {
        if (m.Get(storeyId) is not { Class: IfcClass.BuildingStorey } storey) return null;
        var at = Plane(height);
        var cache = option == null && at == null ? Cache : OptionCaches.GetOrAdd(at == null ? option! : $"{option}\u0001{at.Value.ToString("R", System.Globalization.CultureInfo.InvariantCulture)}", _ => new());
        return cache.Get(storey, m, t => Solve(t, services, storey, option, at ?? Height));
    }

    /// <summary>A room's own plane over its storey, when it is not the usual one (to the millimetre); null for <see cref="Height"/>.</summary>
    public static double? Plane(double? height) => height is { } h && double.IsFinite(h) && Math.Abs(h - Height) > 5e-4 ? Math.Round(h, 4) : null;

    static FreeSpace Solve(IModelView m, IServices services, Entity storey, string? option, double height)
    {
        // What a design option keeps out (another option of a set, or a set's option that is not its primary).
        var options = DesignOptions.Any(m);
        var z = storey.Num("elevation") + height;
        var frame = new ViewFrame(new Vec3(0, 0, z), new Vec3(1, 0, 0), new Vec3(0, 1, 0), -Vec3.UnitZ);
        var cutters = services.Get<ICutters>();
        var paths = services.Get<IPathElements>();
        var areas = new List<IReadOnlyList<IReadOnlyList<Vec2>>>();
        var own = services.All<IRoomBoundary>();
        var booleans = services.Get<ISolidBooleans>();
        // In a build, the elements are first looked at past the view, and only those across the plane read through it: a storey's
        // rooms read their own storey's walls, not every wall of the building, so an edit on one storey no longer builds every
        // room of the others again (a 28-storey tower: 1,447 rooms for a wall moved, in-app report #265). What comes to cross the
        // plane, or leaves it, is built again where it was and is, which touches the level read (NearReads.AtLevel).
        var inner = (m as TrackingView)?.Inner;
        if (cutters != null)
            foreach (var cls in Bounding)
                foreach (var found in NearReads.AtLevel(m, cls, z))
                {
                    if (options && !DesignOptions.Seen(m, DesignOptions.OptionOf(m, found), option)) continue;
                    var e = found;
                    if (inner != null)
                    {
                        Solid? probe;
                        try { probe = cutters.EnvelopeOf(found, inner); }
                        catch (Exception ex) when (ex is ModelException or InvalidOperationException or ArgumentException) { continue; }
                        if (probe == null || Measure.Bounds(probe) is not { } pb || pb.Min.Z >= z || pb.Max.Z <= z || m.Get(found.Id) is not { } read) continue;
                        e = read;
                    }
                    Solid? env;
                    try { env = cutters.EnvelopeOf(e, m); }
                    catch (Exception ex) when (ex is ModelException or InvalidOperationException or ArgumentException) { continue; }
                    if (env == null || Measure.Bounds(env) is not { } b || b.Min.Z >= z || b.Max.Z <= z) continue;
                    // What its module says bounds rooms (a curtain wall: as deep as its members, forum topic 380), not its cutter's band.
                    if (own.FirstOrDefault(o => o.Covers(e.Class))?.Footprint(e, m) is { Count: >= 3 } outline) { areas.Add([outline]); continue; }
                    // A straight wall's footprint as its joins cut it: the envelope ends square at the axis, so at a corner
                    // the two left out the corner's outer square, and a room on that side (its corner over 180°) ran into it.
                    if (paths != null && JoinedFootprint(e, m, paths) is { } joined)
                    {
                        // Less what a curtain wall set in it takes away (forum topic 380, decision 1165): the room reaches the curtain wall.
                        if (booleans != null && CutByCurtains(e, m, cutters, booleans, joined, z, b, frame) is { } cut) { if (cut.Count > 0) areas.Add(cut); continue; }
                        areas.Add([joined]);
                        continue;
                    }
                    var loops = HiddenLines.Section(env, frame);
                    if (loops.Count > 0) areas.Add(loops.Select(l => (IReadOnlyList<Vec2>)l).ToList());
                }
        // Room separation lines (forum topic 80): virtual walls with no body, bounding rooms as a wall would.
        areas.AddRange(RoomDividers.Areas(m, storey.Id));
        return FreeSpace.Of(areas);
    }

    /// <summary>
    /// A wall's joined footprint less the curtain walls that cut it, at the rooms' plane; null when none cuts it (or the cut
    /// fails: the footprint whole, as before).
    /// </summary>
    static List<IReadOnlyList<Vec2>>? CutByCurtains(Entity wall, IModelView m, ICutters cutters, ISolidBooleans booleans, IReadOnlyList<Vec2> joined, double z, (Vec3 Min, Vec3 Max) bounds, ViewFrame frame)
    {
        var curtains = cutters.ForEach(wall, m, bounds).Where(x => x.By?.Class == CurtainClass).Select(x => x.Solid).ToList();
        if (curtains.Count == 0) return null;
        try
        {
            if (Prism.ExtrudeFootprint(joined, z - 0.05, 0.1, "room-bound") is not { } slice) return null;
            var left = booleans.Difference(slice, curtains, "room-bound");
            return left == null ? [] : [.. HiddenLines.Section(left, frame).Select(l => (IReadOnlyList<Vec2>)l)];
        }
        catch (Exception ex) when (ex is InvalidOperationException or ArgumentException) { return null; }
    }

    const string CurtainClass = "IfcCurtainWall";

    /// <summary>
    /// A straight path element's outline in plan with its ends where its joins put them (a mitre, a butt corner, a T),
    /// as its body is built; null for an arc or an element that is not a path.
    /// </summary>
    public static IReadOnlyList<Vec2>? JoinedFootprint(Entity e, IModelView m, IPathElements paths)
    {
        if (!paths.IsPath(e.Class) || PathCurve.Of(e).IsArc || paths.FrameOf(e, m) is not { } f) return null;
        var ends = Joins.WithOwnEnds(Joins.EndsOf(m, e, paths, []), e, f);
        var start = ends[0]?.Point ?? f.Start;
        var along = (ends[1]?.Point ?? f.End) - start;
        var length = along.Length;
        if (length < 1e-9) return null;
        var dir = along.Normalized();
        var left = dir.Perp;
        var (sc, ec) = (ends[0]?.Cut ?? EndCut.Square, ends[1]?.Cut ?? EndCut.Square);
        Vec2 P(double x, double y) => start + dir * x + left * y;
        // A cut's Right is at the right face (YMin), its Left at the left face (YMax).
        if (f.Tapered)
        {
            // Faces not parallel to the axis (a wall whose thickness varies along it, decision 1480): each where it is.
            var shift = Vec2.Dot(start - f.Start, dir);
            double Lo(double x) => f.YMin + f.KMin * (x + shift);
            double Hi(double x) => f.YMax + f.KMax * (x + shift);
            return [P(-sc.Right, Lo(-sc.Right)), P(length + ec.Right, Lo(length + ec.Right)), P(length + ec.Left, Hi(length + ec.Left)), P(-sc.Left, Hi(-sc.Left))];
        }
        return [P(-sc.Right, f.YMin), P(length + ec.Right, f.YMin), P(length + ec.Left, f.YMax), P(-sc.Left, f.YMax)];
    }

    /// <summary>The circles of the curved walls and curtain walls that may bound rooms (their axes; their faces are concentric).</summary>
    public static List<ArcFit.Curve> Curves(IModelView m, IServices services)
    {
        var paths = services.Get<IPathElements>();
        var o = new List<ArcFit.Curve>();
        if (paths == null) return o;
        foreach (var cls in Bounding)
        {
            if (!paths.IsPath(cls)) continue;
            foreach (var e in m.OfClass(cls))
            {
                if (e.Attrs["start"] == null || e.Attrs["end"] == null) continue;
                if (ArcFit.Curve.Of(PathCurve.Of(e)) is { } c) o.Add(c);
            }
        }
        return o;
    }

    /// <summary>
    /// An outline taken from the free space (a region's outer loop, a room's) with the faces of the curved walls along it as true
    /// arcs (GitHub issue #189, decision 1134): its corners and each edge's rise, null when no edge runs along a curved wall.
    /// </summary>
    public static (List<Vec2> Corners, double[]? Rises) WithArcs(IModelView m, IServices services, IReadOnlyList<Vec2> outline) =>
        ArcFit.Fit(outline, Curves(m, services));

    /// <summary>The region round <paramref name="p"/> on the storey, or why there is none.</summary>
    public static (FreeRegion? Region, string? Problem) At(IModelView m, IServices services, string storeyId, Vec2 p, string? option = null, double? height = null)
    {
        var space = Of(m, services, storeyId, option, height);
        if (space == null) return (null, "The room's storey is gone.");
        if (space.InMaterial(p)) return (null, "That point is inside a wall or a column: click inside the room.");
        // Made exact on the room separation lines: the rooms on either side meet on the line (forum topic 80).
        return space.Around(p) is { } r ? (RoomDividers.Exact(m, storeyId, r), null) : (null, "Nothing closes round that point: walls, curtain walls or columns must enclose the room. Close it, or draw the room's outline instead.");
    }
}
