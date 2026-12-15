using Lapin.Geometry;
using Lapin.Model;
using Lapin.Platform;

namespace Lapin.Architecture;

/// <summary>
/// Walls lying on top of each other (in-app report #314): a second rectangle of walls drawn over a house, two of its sides on the
/// house's walls, never joined to them, made corners with a mitred L and a third wall running straight through (a diagonal cut-out,
/// a layer showing through), and nothing said so. Two straight walls on the same storey overlap when their axes are parallel (within
/// <see cref="MaxAngleDegrees"/>), their bodies overlap across by a real width (more than <see cref="MinAcross"/>, not merely
/// touching face to face), along by more than <see cref="MinLength"/>, and in height by anything at all. Each wall's Problems name
/// the walls it lies on (<see cref="Problem"/>, in its geometry's diagnostics); <see cref="Pairs"/> lists each pair once (Model health
/// in the status line, <c>architecture.wallOverlaps</c>).
/// <para>
/// Walls meeting at a joint, side by side face to face, in line end to end, on other storeys or one over the other's top are not
/// flagged. Curved walls and walls recognised from an IFC file (an import reproduces the file) are not looked at. Only the walls near
/// one are looked at (<see cref="PlaceReads"/>, the cells a wall's build reads already for the openings passing through it,
/// <see cref="ThroughOpenings"/>), so the check stays linear on a large model and an edit elsewhere builds nothing again.
/// </para>
/// </summary>
public static class WallOverlaps
{
    /// <summary>Along the axis, the least overlap flagged (m): less is a joint's tolerance.</summary>
    public const double MinLength = 0.05;
    /// <summary>Across the axis, the least overlap of the two bodies flagged (m): less is two faces touching.</summary>
    public const double MinAcross = 0.005;
    /// <summary>How far from parallel two axes may be and still lie on each other (°).</summary>
    public const double MaxAngleDegrees = 0.1;
    static readonly double MaxSine = Math.Sin(MaxAngleDegrees * Math.PI / 180);
    /// <summary>In height, the least overlap flagged (m): a wall standing on another's top only touches it.</summary>
    const double MinHeight = 1e-3;
    /// <summary>How far past a wall's own half body another's axis may lie and their bodies still overlap (a wall up to 3 m thick), as <see cref="ThroughOpenings"/> reads.</summary>
    const double OtherReach = 1.5;

    /// <summary>A wall another lies on, and over what length along them (m).</summary>
    public readonly record struct Found(Entity Other, double Length);

    /// <summary>A pair of walls lying on each other, once: <paramref name="A"/> before <paramref name="B"/> in the document's order.</summary>
    public readonly record struct Pair(Entity A, Entity B, double Length, string? StoreyId);

    /// <summary>A straight wall drawn in Lapin, in its own frame: its storey, axis, base (absolute), height, and its body across the axis.</summary>
    readonly record struct Span(Entity Wall, string? Storey, Vec2 Start, Vec2 Dir, double Length, double Base, double Height, double YMin, double YMax);

    static bool Looked(Entity wall) => wall.Class == IfcClass.Wall && wall.Attrs["imported"] == null && PathCurve.Of(wall) is { IsArc: false };

    static Span? SpanOf(IModelView m, Entity wall)
    {
        if (!Looked(wall)) return null;
        var (a, b) = (Walls.Start(wall), Walls.End(wall));
        var length = (b - a).Length;
        if (length < 1e-3) return null;
        var bands = Walls.Section(m, wall);
        if (bands.Count == 0) return null;
        return new Span(wall, Spatial.StoreyOf(m, wall.Id)?.Id, a, (b - a) * (1 / length), length, Spatial.Base(m, wall), Walls.HeightOf(m, wall),
            bands.Min(x => x.From), bands.Max(x => x.To));
    }

    /// <summary>The walls <paramref name="wall"/> lies on, each with the length they share, longest first; none for a curved or imported wall.</summary>
    public static List<Found> Of(IModelView m, Entity wall)
    {
        var found = new List<Found>();
        if (SpanOf(m, wall) is not { } s) return found;
        var end = s.Start + s.Dir * s.Length;
        var reach = Math.Max(Math.Abs(s.YMin), Math.Abs(s.YMax)) + OtherReach;
        foreach (var other in PlaceReads.Candidates(m, IfcClass.Wall, s.Start, end, reach))
        {
            if (other.Id == wall.Id || !Looked(other)) continue;
            // Parallel, near and overlapping along, by its attributes alone (only one that may overlap is read).
            var (a, b) = (Walls.Start(other), Walls.End(other));
            var d = b - a;
            if (d.Length < 1e-3 || Math.Abs(Vec2.Cross(s.Dir, d * (1 / d.Length))) > MaxSine) continue;
            if (Math.Abs(Vec2.Cross(s.Dir, a - s.Start)) > reach && Math.Abs(Vec2.Cross(s.Dir, b - s.Start)) > reach) continue;
            var (t0, t1) = (Vec2.Dot(a - s.Start, s.Dir), Vec2.Dot(b - s.Start, s.Dir));
            var (x0, x1) = (Math.Max(0, Math.Min(t0, t1)), Math.Min(s.Length, Math.Max(t0, t1)));
            if (x1 - x0 <= MinLength) continue;
            if (SpanOf(m, other) is not { } o || o.Storey != s.Storey) continue;
            // In height: one over the other's top only touches it.
            if (Math.Min(s.Base + s.Height, o.Base + o.Height) - Math.Max(s.Base, o.Base) <= MinHeight) continue;
            // Across, where they overlap along: its body in this wall's frame (flipped when it runs the other way).
            var mid = s.Start + s.Dir * ((x0 + x1) / 2);
            var same = Vec2.Dot(s.Dir, o.Dir) > 0;
            // The other's axis at the middle, in this wall's left-hand measure (Perp is the left).
            var y = Vec2.Dot(o.Start + o.Dir * Vec2.Dot(mid - o.Start, o.Dir) - s.Start, s.Dir.Perp);
            var (y0, y1) = same ? (y + o.YMin, y + o.YMax) : (y - o.YMax, y - o.YMin);
            if (Math.Min(y1, s.YMax) - Math.Max(y0, s.YMin) <= MinAcross) continue;
            if (m.Get(other.Id) == null) continue;
            found.Add(new Found(other, x1 - x0));
        }
        found.Sort((p, q) => q.Length.CompareTo(p.Length));
        return found;
    }

    static string NameOf(Entity e) => string.IsNullOrWhiteSpace(e.Name) ? e.Id : e.Name;

    /// <summary>What <paramref name="wall"/>'s Problems say of the walls it lies on; null when it lies on none.</summary>
    public static string? Problem(IModelView m, Entity wall)
    {
        var found = Of(m, wall);
        if (found.Count == 0) return null;
        var first = found[0];
        var more = found.Count > 1 ? $" (and {found.Count - 1} more wall{(found.Count > 2 ? "s" : "")})" : "";
        return $"It lies on top of wall „{NameOf(first.Other)}” over {first.Length:0.00} m{more}: the two overlap, and their joins and layers show it. Delete one of them, or move it off the other.";
    }

    /// <summary>The last list per model, at its revision: Model health asks again after every edit and at every open of its list.</summary>
    static readonly System.Runtime.CompilerServices.ConditionalWeakTable<IModelView, Tuple<long, List<Pair>>> Listed = new();

    /// <summary>Every pair of walls lying on each other in the model, once, in the document's order; each wall looks only round itself.</summary>
    public static List<Pair> Pairs(IModelView m)
    {
        if (m is ModelStore && Listed.TryGetValue(m, out var hit) && hit.Item1 == m.Revision) return hit.Item2;
        var pairs = Find(m);
        if (m is ModelStore) Listed.AddOrUpdate(m, Tuple.Create(m.Revision, pairs));
        return pairs;
    }

    static List<Pair> Find(IModelView m)
    {
        var pairs = new List<Pair>();
        var seen = new HashSet<(string, string)>();
        var order = new Dictionary<string, int>();
        foreach (var wall in m.OfClass(IfcClass.Wall)) order[wall.Id] = order.Count;
        foreach (var wall in m.OfClass(IfcClass.Wall))
            foreach (var f in Of(m, wall))
            {
                var (a, b) = order.GetValueOrDefault(wall.Id) <= order.GetValueOrDefault(f.Other.Id) ? (wall, f.Other) : (f.Other, wall);
                if (!seen.Add((a.Id, b.Id))) continue;
                pairs.Add(new Pair(a, b, f.Length, Spatial.StoreyOf(m, a.Id)?.Id));
            }
        return pairs;
    }
}
