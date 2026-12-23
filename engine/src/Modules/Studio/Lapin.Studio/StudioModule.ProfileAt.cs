using System.Text.Json.Nodes;
using Lapin.Geometry;
using Lapin.Model;
using Lapin.Platform;

namespace Lapin.Studio;

/// <summary>
/// Where a Follow Me profile stands on its path (forum topic 613, benlungu). A Follow Me solid sweeps its profile from where it
/// stands (decision 376), so a profile drawn in a section across a wall, away from the wall's end, made a sweep that started at the
/// section, and one drawn anywhere else made it beside the edges picked; one drawn in a plan, along a level path, made nothing.
/// When it is made, a sweep along edges or a path whose profile does not stand at an end of the path is told how to take it there
/// (<see cref="ProfileAtKey"/>): <c>slid</c>, when the path's line runs through the profile (a section across the wall), along the
/// path to its start, its shape and its place across the path as drawn; <c>square</c>, else, placed square to the path at its start
/// as a library profile is (across to the path's left, up), its lower left corner on the path. Both are worked out on every build,
/// so a sweep that follows its edges keeps its profile where it was put. The profile can be turned, mirrored and moved across
/// (<see cref="ProfileTurnKey"/>, <see cref="ProfileMirrorKey"/>, <see cref="ProfileShiftXKey"/>, <see cref="ProfileShiftYKey"/>),
/// a library profile too. Absent, as before: the profile where it stands.
/// </summary>
public sealed partial class StudioModule
{
    /// <summary>How a Follow Me profile is taken to its path's start: <c>drawn</c> (as it stands; absent), <c>slid</c> or <c>square</c>.</summary>
    public const string ProfileAtKey = "profileAt";

    public const string ProfileTurnKey = "profileTurn", ProfileMirrorKey = "profileMirror", ProfileShiftXKey = "profileShiftX", ProfileShiftYKey = "profileShiftY";

    /// <summary>The words of <see cref="ProfileAtKey"/>.</summary>
    public static readonly string[] ProfileAts = ["drawn", "slid", "square"];

    /// <summary>
    /// Where a profile (its outline in the model, its plane's normal) stands on an open path: null when its plane goes through an end
    /// with the end on or near it (as before); <c>slid</c> when the line of the path from an end crosses the profile's plane on or near
    /// it (<c>Reversed</c>: from the path's last end); <c>square</c> else. Near: within the profile's size (5 cm at least).
    /// </summary>
    internal static (string? At, bool Reversed) WhereOnPath(IReadOnlyList<Vec3> ring, Vec3 normal, IReadOnlyList<Vec3> path)
    {
        if (ring.Count < 3 || path.Count < 2 || normal.Length < 1e-9) return (null, false);
        var n = normal.Normalized();
        var lo = ring.Aggregate((a, b) => new Vec3(Math.Min(a.X, b.X), Math.Min(a.Y, b.Y), Math.Min(a.Z, b.Z)));
        var hi = ring.Aggregate((a, b) => new Vec3(Math.Max(a.X, b.X), Math.Max(a.Y, b.Y), Math.Max(a.Z, b.Z)));
        var reach = Math.Max((hi - lo).Length, 0.05);
        if ((path[^1] - path[0]).Length < 1e-6) return (null, false);
        var ends = new (Vec3 P, Vec3 D, bool Rev)[] { (path[0], (path[1] - path[0]).Normalized(), false), (path[^1], (path[^2] - path[^1]).Normalized(), true) };
        var c = ring[0];
        foreach (var (p, _, _) in ends)
            if (Math.Abs(Vec3.Dot(p - c, n)) < 1e-6 && Gap(ring, n, p) <= reach) return (null, false);
        (bool Rev, double Gap)? best = null;
        foreach (var (p, d, rev) in ends)
        {
            var den = Vec3.Dot(d, n);
            if (Math.Abs(den) < 0.1) continue;
            var q = p + d * (Vec3.Dot(c - p, n) / den);
            var g = Gap(ring, n, q);
            if (g <= reach && (best == null || g < best.Value.Gap - 1e-9)) best = (rev, g);
        }
        return best is { } b ? ("slid", b.Rev) : ("square", false);
    }

    /// <summary>How far a point of a ring's plane is from the ring: 0 inside it.</summary>
    static double Gap(IReadOnlyList<Vec3> ring, Vec3 n, Vec3 q)
    {
        var u = Vec3.Cross(n, Math.Abs(n.X) < 0.9 ? new Vec3(1, 0, 0) : new Vec3(0, 1, 0)).Normalized();
        var v = Vec3.Cross(n, u);
        var o = ring[0];
        Vec2 L(Vec3 p) => new(Vec3.Dot(p - o, u), Vec3.Dot(p - o, v));
        var pts = ring.Select(L).ToList();
        var x = L(q);
        var inside = false;
        var gap = double.MaxValue;
        for (int i = 0, j = pts.Count - 1; i < pts.Count; j = i++)
        {
            var (a, b) = (pts[i], pts[j]);
            if ((a.Y > x.Y) != (b.Y > x.Y) && x.X < (b.X - a.X) * (x.Y - a.Y) / (b.Y - a.Y) + a.X) inside = !inside;
            var ab = b - a;
            var l2 = Vec2.Dot(ab, ab);
            var t = l2 < 1e-18 ? 0 : Math.Clamp(Vec2.Dot(x - a, ab) / l2, 0, 1);
            gap = Math.Min(gap, (a + ab * t - x).Length);
        }
        return inside ? 0 : gap;
    }

    /// <summary>
    /// A sweep just made from a drafted profile, along an open path that does not start at the profile: told how its profile is taken
    /// there (<see cref="ProfileAtKey"/>), and its path's way when it starts from the other end. <c>given</c>: the command's word.
    /// </summary>
    static void PlaceProfile(ICommandContext ctx, Entity e, string? given)
    {
        if (given is { } g && !ProfileAts.Contains(g)) throw new CommandException($"„{g}” is not a way to put the profile on the path ({string.Join(", ", ProfileAts)}).");
        if (given == "drawn") return;
        var (path, _) = FollowedLine(ctx.Model, ctx.Services, e);
        if (path is not { Count: >= 2 } || ctx.Model.Get(e.Str("profile") ?? "") is not { } profile) return;
        if (Sketches.OutlineOf(ctx.Model, profile)?.Loop is not { Count: >= 3 } loop || PlaneOfSketch(ctx.Model, ctx.Services, profile).Plane is not { } plane) return;
        if ((path[^1] - path[0]).Length < 1e-6) return;
        var (at, reversed) = given == "square" ? ("square", false) : WhereOnPath([.. loop.Select(plane.World)], plane.Normal, path);
        if (given == "slid" && at != "slid") throw new CommandException("The path's line does not go through the profile: it cannot be slid along it to its start.");
        if (at == null) return;
        var attrs = e.CloneAttrs();
        attrs[ProfileAtKey] = at;
        if (reversed) attrs[PathReversedKey] = true; else attrs.Remove(PathReversedKey);
        ctx.Replace(e.With(attrs: attrs));
    }

    /// <summary>The turn, mirror and move a command gives the profile, kept on the solid.</summary>
    static void ProfileOptions(JsonObject attrs, JsonObject a)
    {
        if (Json.Number(a[ProfileTurnKey]) is { } t && Math.Abs(t) > 1e-9) attrs[ProfileTurnKey] = t;
        if (Flag(a[ProfileMirrorKey])) attrs[ProfileMirrorKey] = true;
        if (Json.Number(a[ProfileShiftXKey]) is { } x && Math.Abs(x) > 1e-12) attrs[ProfileShiftXKey] = x;
        if (Json.Number(a[ProfileShiftYKey]) is { } y && Math.Abs(y) > 1e-12) attrs[ProfileShiftYKey] = y;
    }

    /// <summary>
    /// A point of a profile (u, v from its <paramref name="anchor"/>) placed square to the path at its start: u level across the path to
    /// its left (along the world's x when the path starts straight up), v up; mirrored, turned by <paramref name="baseTurn"/> and the
    /// solid's own turn (°), moved by its shift.
    /// </summary>
    static Func<Vec2, Vec3> AtStart(IReadOnlyList<Vec3> line, Entity e, double baseTurn, Vec2 anchor)
    {
        var d = (line[1] - line[0]).Normalized();
        var u = Vec3.Cross(Vec3.UnitZ, d);
        u = u.Length < 1e-6 ? new Vec3(1, 0, 0) : u.Normalized();
        var v = Vec3.Cross(d, u).Normalized();
        var turn = (baseTurn + e.Num(ProfileTurnKey)) * Math.PI / 180;
        var (c, s) = (Math.Cos(turn), Math.Sin(turn));
        var mirror = Flag(e.Attrs[ProfileMirrorKey]);
        var (dx, dy) = (e.Num(ProfileShiftXKey), e.Num(ProfileShiftYKey));
        return p =>
        {
            var (x, y) = (p.X - anchor.X, p.Y - anchor.Y);
            if (mirror) x = -x;
            return line[0] + u * (x * c - y * s + dx) + v * (x * s + y * c + dy);
        };
    }

    /// <summary>
    /// A drafted Follow Me profile taken to its path's start as the solid says (<see cref="ProfileAtKey"/>): <c>slid</c> along the
    /// path's first way onto the plane through the start (then turned, mirrored and moved in that plane), <c>square</c> placed square
    /// at the start by its lower left corner; null: as it stands.
    /// </summary>
    static (List<Vec3> Outer, List<IReadOnlyList<Vec3>> Holes)? ProfileOnPath(Entity e, IReadOnlyList<Vec3> path, IReadOnlyList<Vec2> outer, IReadOnlyList<IReadOnlyList<Vec2>> holes, Func<IReadOnlyList<Vec2>, List<Vec3>> standing)
    {
        var at = e.Str(ProfileAtKey);
        if (at is not ("slid" or "square") || path.Count < 2 || outer.Count < 3) return null;
        if (at == "square")
        {
            var anchor = new Vec2(outer.Min(p => p.X), outer.Min(p => p.Y));
            var place = AtStart(path, e, 0, anchor);
            return ([.. outer.Select(place)], [.. holes.Select(h => (IReadOnlyList<Vec3>)[.. h.Select(place)])]);
        }
        var ring = standing(outer);
        var n = VecMath.NewellNormal(ring).Normalized();
        var d = (path[1] - path[0]).Normalized();
        var den = Vec3.Dot(d, n);
        if (Math.Abs(den) < 1e-6) return null;
        var slide = d * (Vec3.Dot(path[0] - ring[0], n) / den);
        // Turned, mirrored and moved in the profile's own plane, about where the path meets it.
        var u = Vec3.Cross(n, Math.Abs(n.Z) < 0.9 ? Vec3.UnitZ : new Vec3(1, 0, 0)).Normalized();
        var v = Vec3.Cross(n, u).Normalized();
        if (Vec3.Dot(v, Vec3.UnitZ) < 0) { u = -u; v = -v; }
        var turn = e.Num(ProfileTurnKey) * Math.PI / 180;
        var (c, s) = (Math.Cos(turn), Math.Sin(turn));
        var mirror = Flag(e.Attrs[ProfileMirrorKey]);
        var (dx, dy) = (e.Num(ProfileShiftXKey), e.Num(ProfileShiftYKey));
        var o = path[0];
        Vec3 Move(Vec3 p)
        {
            var q = p + slide - o;
            var (x, y) = (Vec3.Dot(q, u), Vec3.Dot(q, v));
            var off = q - u * x - v * y;
            if (mirror) x = -x;
            return o + off + u * (x * c - y * s + dx) + v * (x * s + y * c + dy);
        }
        return ([.. ring.Select(Move)], [.. holes.Select(h => (IReadOnlyList<Vec3>)[.. standing(h).Select(Move)])]);
    }
}
