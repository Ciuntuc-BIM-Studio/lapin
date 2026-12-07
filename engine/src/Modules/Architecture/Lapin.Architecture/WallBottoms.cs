using System.Text.Json.Nodes;
using Lapin.Architecture.Roofs;
using Lapin.Geometry;
using Lapin.Model;
using Lapin.Platform;

namespace Lapin.Architecture;

/// <summary>
/// A wall's bottom attached to the bodies under it (GitHub #34, docs/plan-attach-to.md stage A8; decision 1351): the mirror of
/// its top attached to a roof or a body (<see cref="WallTops"/>). A straight wall naming targets in <c>baseIds</c> (a slab, a
/// beam, a footing, a stair, a roof, the terrain, another wall…) stands on their top faces, read along its axis by the
/// platform's sampler (<see cref="BodySampler.Overside"/>: the highest face looking up below the wall's top): it goes down to
/// them where they are under its base and is cut by them where they rise into it. Where none is under it, it keeps its base.
/// The wall's base (its storey and base offset), its height, its openings' sills and its top stay as they are: only its body
/// changes, so nothing another element reads of it moves. It follows the targets as they change (the session's reads), and a
/// target deleted is taken out (<see cref="AttachedLinks"/>); a wall left naming none stands on its base with a Problem.
/// </summary>
public static class WallBottoms
{
    /// <summary>The ids of the bodies a wall's bottom stands on.</summary>
    public const string IdsKey = "baseIds";

    /// <summary>The names of what it stood on before they were all deleted, for the Problems panel.</summary>
    public const string GoneKey = "baseGone";

    /// <summary>The ids it names, or null when its bottom is not attached.</summary>
    public static List<string>? Named(Entity wall) =>
        wall.Attrs[IdsKey] is JsonArray ids && ids.Select(x => (string?)x).OfType<string>().ToList() is { Count: > 0 } named ? named : null;

    /// <summary>
    /// The wall's bottom as (u along its axis from <paramref name="w"/>'s start, v above its base, negative under it), or null when
    /// its bottom is not attached, the wall is curved, or nothing it names is under it.
    /// </summary>
    public static List<(double U, double V)>? Profile(Entity wall, RoofTop.WallAxis w, IModelView m, IServices? services) =>
        Attached(wall, w, m, services) ?? Own(wall, w);

    static List<(double U, double V)>? Attached(Entity wall, RoofTop.WallAxis w, IModelView m, IServices? services)
    {
        if (services == null || Named(wall) is not { } named || PathCurve.Of(wall).IsArc) return null;
        var targets = named.Select(m.Get).OfType<Entity>().Where(t => t.Id != wall.Id).ToList();
        if (targets.Count == 0) return null;
        var tris = BodySampler.Sample(wall, targets, m, services).Tris;
        return tris.Count == 0 ? null : BodySampler.Overside(tris, w.A, w.Dir, w.Length, w.Base, w.Height);
    }

    /// <summary>
    /// A wall's own bottom along its axis (forum topic 407, decision 1562): <c>bottomProfile</c>, [[u, v], …] as its top's
    /// (<see cref="WallTops.TopProfileKey"/>: u from its start, v over its base, negative under it, a step two points at one u),
    /// drawn on its profile's board or set by <c>architecture.setWallProfile {bottom}</c>: a stepped foundation, a wall on sloping
    /// ground. Flat past its ends; a curved wall has none. Its base, height and openings stay; only its body follows it, as an
    /// attached bottom's does, and an attached bottom with bodies under it wins over it.
    /// </summary>
    public const string BottomProfileKey = "bottomProfile";

    /// <summary>The wall's own bottom (<see cref="BottomProfileKey"/>) in the frame of <paramref name="w"/>, or null.</summary>
    public static List<(double U, double V)>? Own(Entity wall, RoofTop.WallAxis w)
    {
        if (wall.Attrs[BottomProfileKey] is not JsonArray pts || pts.Count < 2 || PathCurve.Of(wall).IsArc) return null;
        var shift = Vec2.Dot(w.A - Walls.Start(wall), w.Dir);
        var o = new List<(double U, double V)>();
        foreach (var q in pts)
            if (q is JsonArray { Count: >= 2 } a && Json.Number(a[0]) is { } u && Json.Number(a[1]) is { } v) o.Add((u - shift, v));
        return o.Count >= 2 ? o : null;
    }

    /// <summary>
    /// What a bottom takes off the wall: the region under the profile (u along the wall's own axis, v above its base), down to
    /// <paramref name="ground"/> (v), across the whole thickness, run on flat past the wall's ends where its joins reach.
    /// </summary>
    internal static Solid? Below(List<(double U, double V)> profile, double shift, Vec2 start, Vec2 dir, Vec2 left, double z, double yMin, double yMax, double ground, double reach = 2)
    {
        var (first, last) = (profile[0], profile[^1]);
        var pts = new List<(double U, double V)> { (first.U - reach, ground), (first.U - reach, first.V) };
        pts.AddRange(profile);
        pts.Add((last.U + reach, last.V));
        pts.Add((last.U + reach, ground));
        const double pad = 0.05;
        var ring = pts.Select(p => { var q = start + dir * (p.U - shift) + left * (yMin - pad); return new Vec3(q.X, q.Y, z + p.V); }).ToList();
        var across = left * (yMax - yMin + 2 * pad);
        return Prism.Extrude(ring, null, new Vec3(across.X, across.Y, 0), "bottom");
    }

    /// <summary>What is wrong with what the wall's bottom stands on (for the Problems panel); null when nothing is.</summary>
    public static string? Problem(IModelView m, Entity wall, IServices? services = null)
    {
        if (Named(wall) is { } named)
        {
            if (services != null && Attachments.CycleProblem(m, services, wall, Attachments.Bottom) is { } cycle) return cycle;
            if (PathCurve.Of(wall).IsArc) return "A curved wall keeps its base: its bottom follows bodies only when it is straight.";
            var missing = named.Where(id => m.Get(id) == null).ToList();
            if (missing.Count > 0)
                return missing.Count == named.Count
                    ? $"What its bottom stood on is gone ({string.Join(", ", missing)}): it stands on its base."
                    : $"Part of what its bottom stands on is gone ({string.Join(", ", missing)}): it follows the rest.";
            return null;
        }
        if (wall.Attrs[GoneKey] is JsonArray gone && gone.Count > 0)
            return $"What its bottom stood on was deleted ({string.Join(", ", gone.Select(x => $"„{(string?)x}”"))}): it stands on its base. Attach it again, or detach it.";
        return null;
    }
}
