using Lapin.Geometry;
using Lapin.Model;

namespace Lapin.Platform;

/// <summary>
/// A class's elements read only near a box, for a build that looks at its neighbours (a timber-frame wall at the walls
/// stopping against it, report #125): instead of the whole class, which built every such element again at any edit of
/// the class, the build notes the cells of a grid in plan round its box and reads through the model only the elements it
/// finds there. An element of the class built again touches the cells of where it was and where it is
/// (<see cref="Session"/>), so only the readers round those are built again.
/// </summary>
public static class NearReads
{
    /// <summary>The side of a cell in plan (m).</summary>
    public const double Size = 4;
    /// <summary>How far round a box its cells reach (m).</summary>
    public const double Margin = 0.5;
    /// <summary>
    /// Up to this many elements a class is read whole by the builds that may look at all of it (a beam's columns, an element's
    /// cutters; report #148): their dependencies stay exact and their earlier builds are found again on an undo (a cell has no
    /// stamp, <c>Session.StampOf</c>). Past it they read only the cells round them, which keeps a frame of thousands linear; such a
    /// build is then made again on an undo rather than found.
    /// </summary>
    public const int WholeUpTo = 500;

    /// <summary>Whether a build reading <paramref name="ifcClass"/> through <paramref name="m"/> reads it only near (more than <see cref="WholeUpTo"/> of it).</summary>
    public static bool Many(IModelView m, string ifcClass) =>
        (m is TrackingView tv ? tv.Inner : m) is ModelStore s ? s.CountOf(ifcClass) > WholeUpTo : m.OfClass(ifcClass).Skip(WholeUpTo).Any();

    /// <summary>A box over more cells than this reads and touches <see cref="Any"/> alone.</summary>
    const int MaxCells = 4096;

    /// <summary>The key every reader of the class notes: touched when an element's place is not known (no body), and how the session knows the class has readers.</summary>
    public static string Any(string ifcClass) => "near:" + ifcClass;

    /// <summary>The cells a box (with the margin) falls in; <see cref="Any"/> alone for one too large or not finite.</summary>
    public static IEnumerable<string> Cells(string ifcClass, (Vec3 Min, Vec3 Max) b)
    {
        double x0 = Math.Floor((b.Min.X - Margin) / Size), y0 = Math.Floor((b.Min.Y - Margin) / Size), x1 = Math.Floor((b.Max.X + Margin) / Size), y1 = Math.Floor((b.Max.Y + Margin) / Size);
        if (!double.IsFinite(x0 + y0 + x1 + y1) || (x1 - x0 + 1) * (y1 - y0 + 1) > MaxCells) { yield return Any(ifcClass); yield break; }
        for (var x = (long)x0; x <= (long)x1; x++)
            for (var y = (long)y0; y <= (long)y1; y++)
                yield return $"near:{ifcClass}:{x},{y}";
    }

    /// <summary>
    /// The key a build reading a class whole (at most <see cref="WholeUpTo"/> of it: an element's cutters, every one's reads taken) notes
    /// instead of the class's listing (decision 4495): one of the class built again (added, removed, moved, ranked anew) builds again
    /// only the readers its boxes, where it was and is, reach (<c>Session</c>), not every reader as the listing did (each bulb of a
    /// Christmas string placed rebuilt every element ranked under it). Stamped by the class's own stamp, so such a build is still
    /// found again on an undo: its candidates' reads are all in it, and the class as it was is its members as they were.
    /// </summary>
    public static string Members(string ifcClass) => MembersPrefix + ifcClass;

    /// <summary>The prefix of <see cref="Members"/>.</summary>
    public const string MembersPrefix = "members:";

    /// <summary>
    /// <see cref="Members"/> for a reader of only the class's elements ranked by their own priority or the class they are written as
    /// (<c>cutPriority</c>, <c>exportAs</c>: a class ranked under the reader's): touched only by one of those built again, so a wall moved
    /// builds nothing ranked over walls again, as the priorities' key <c>cut:X</c> did.
    /// </summary>
    public static string RaisedMembers(string ifcClass) => RaisedPrefix + ifcClass;

    /// <summary>
    /// What a class's members' relationships are (each one's <c>rel:id</c>), as one key: in the group of a class's cutters read whole, for
    /// its stamp only (an undo finds a build again only when they are as they were); nothing touches it, the members built again do.
    /// </summary>
    public static string RelMembers(string ifcClass) => RelMembersPrefix + ifcClass;

    /// <summary>The prefix of <see cref="RelMembers"/>.</summary>
    public const string RelMembersPrefix = "relmembers:";

    /// <summary>The prefix of <see cref="RaisedMembers"/>.</summary>
    public const string RaisedPrefix = "raised:";

    /// <summary>
    /// The class's elements for a build looking round <paramref name="box"/>: every one of them, unnoted, for the caller to
    /// sort by the place in their own attributes; it reads those it keeps through <paramref name="m"/> (<c>m.Get</c>).
    /// Outside a build it is simply the class.
    /// </summary>
    public static IEnumerable<Entity> Candidates(IModelView m, string ifcClass, (Vec3 Min, Vec3 Max) box)
    {
        if (m is not TrackingView tv) return m.OfClass(ifcClass);
        tv.Read.Add(Any(ifcClass));
        foreach (var k in Cells(ifcClass, box)) tv.Read.Add(k);
        return tv.Inner.OfClass(ifcClass);
    }

    /// <summary>
    /// The store a build reads through, when it is one: what a module's index of a class, kept per revision of the store, is made from
    /// (the joining paths, decision 3877); null for a view over an edit (a command checking), which lists the class instead.
    /// </summary>
    public static ModelStore? Store(IModelView m) => (m is TrackingView tv ? tv.Inner : m) as ModelStore;

    /// <summary>The height of a level band (m): what a build looking at the elements across a level reads.</summary>
    public const double LevelSize = 1;

    const string LevelPrefix = "nearz:";

    /// <summary>The band a height lies in.</summary>
    public static string Level(string ifcClass, double z) => $"{LevelPrefix}{ifcClass}:{(long)Math.Floor(z / LevelSize)}";

    /// <summary>The key every reader of the class across a level notes: touched when an element's place is not known (no body), or too tall for bands.</summary>
    public static string AnyLevel(string ifcClass) => $"{LevelPrefix}{ifcClass}:*";

    /// <summary>
    /// The level bands a box spans, as the session touches them for an element built again where it was and is: from the band of its
    /// bottom to the one its top reaches into (a box ending on a band's edge is not in the band above), so any height strictly within
    /// the box lies in one of them; <see cref="AnyLevel"/> alone for one too tall or not finite.
    /// </summary>
    public static IEnumerable<string> Levels(string ifcClass, (Vec3 Min, Vec3 Max) b)
    {
        var z0 = Math.Floor(b.Min.Z / LevelSize);
        var z1 = Math.Max(z0, Math.Ceiling(b.Max.Z / LevelSize) - 1);
        if (!double.IsFinite(z0 + z1) || z1 - z0 + 1 > MaxCells) { yield return AnyLevel(ifcClass); yield break; }
        for (var z = (long)z0; z <= (long)z1; z++) yield return $"{LevelPrefix}{ifcClass}:{z}";
    }

    /// <summary>
    /// The class's elements for a build looking at those standing across height <paramref name="z"/> (a storey's free space, which
    /// rooms are found in; in-app report #265): every one of them, unnoted, for the caller to keep those its own test says cross it
    /// and read them through <paramref name="m"/> (<c>m.Get</c>). It notes the level's band and <see cref="AnyLevel"/>, so an element that
    /// comes to cross the level, or leaves it, builds the reader again (the session's second round), and one on another storey does
    /// not. A band has no stamp, as a cell has none: such a build is made again on an undo rather than found. Outside a build it is
    /// simply the class.
    /// </summary>
    public static IEnumerable<Entity> AtLevel(IModelView m, string ifcClass, double z)
    {
        if (m is not TrackingView tv) return m.OfClass(ifcClass);
        tv.Read.Add(AnyLevel(ifcClass));
        tv.Read.Add(Level(ifcClass, z));
        return tv.Inner.OfClass(ifcClass);
    }

    /// <summary>
    /// The model past a build's view, for a caller of <see cref="AtLevel"/> outside this assembly to test an element there before it
    /// reads the ones it keeps through <paramref name="m"/> (as RoomBounds does); null outside a build.
    /// </summary>
    public static IModelView? Past(IModelView m) => (m as TrackingView)?.Inner;
}

/// <summary>
/// The elements along an axis (a wall) read only round a segment by where their attributes put them (<see cref="PlaceCells"/>): unlike
/// <see cref="NearReads"/>, which goes by the built bodies, the cells are the store's, stamped, so a build that reads them is still
/// taken back on an undo; an edit touches the cells of where an element was and is, which builds the readers round it again.
/// </summary>
public static class PlaceReads
{
    /// <summary>
    /// The class's elements for a build looking within <paramref name="reach"/> of a segment in plan: every one of them, unnoted, for the caller to sort by the
    /// place in their own attributes; it reads those it keeps through <paramref name="m"/> (<c>m.Get</c>). Outside a build it is simply the class.
    /// </summary>
    public static IEnumerable<Entity> Candidates(IModelView m, string ifcClass, Vec2 a, Vec2 b, double reach)
    {
        var keys = PlaceCells.Round(ifcClass, a.X, a.Y, b.X, b.Y, reach).ToList();
        var tv = m as TrackingView;
        if (tv != null) tv.Read.UnionWith(keys);
        // The store's cells give the elements in them; a view over an edit (a command checking) lists the class.
        if ((tv?.Inner ?? m) is not ModelStore store || keys.Any(k => !PlaceCells.IsKey(k))) return tv?.Inner.OfClass(ifcClass) ?? m.OfClass(ifcClass);
        var ids = new HashSet<string>();
        foreach (var k in keys) ids.UnionWith(store.InCell(k));
        // In the document's order, so what is built from them is the same whichever way the cells listed them.
        return ids.Select(store.Get).OfType<Entity>().Where(e => e.Class == ifcClass).OrderBy(e => store.Order(e.Id)).ToList();
    }
}

/// <summary>
/// The elements hosted on one (their <c>host</c> attribute, <see cref="ModelStore.HostAttr"/>): a host's build that looks at what is on it
/// (a wall's flush boxes, decision 1503) reads them alone, under a key the store stamps by their versions, so it is built again only when
/// one of them changes, comes or goes, and its earlier build is found again on an undo.
/// </summary>
public static class HostedReads
{
    /// <summary>The elements of <paramref name="classes"/> hosted on <paramref name="hostId"/>, read through <paramref name="m"/>, in the document's order.</summary>
    public static IReadOnlyList<Entity> On(IModelView m, string hostId, IReadOnlyCollection<string> classes)
    {
        var tv = m as TrackingView;
        // A view over an edit (a command checking) lists the classes.
        if ((tv?.Inner ?? m) is not ModelStore store)
            return [.. classes.SelectMany(m.OfClass).Where(e => e.Str(ModelStore.HostAttr) == hostId)];
        tv?.Read.Add(ModelStore.HostedKey(hostId));
        return [.. store.HostedOn(hostId).OrderBy(store.Order).Select(m.Get).OfType<Entity>().Where(e => classes.Contains(e.Class))];
    }
}
