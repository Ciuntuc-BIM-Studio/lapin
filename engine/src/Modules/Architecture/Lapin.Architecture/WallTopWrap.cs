using System.Globalization;
using System.Text.Json.Nodes;
using Lapin.Geometry;
using Lapin.Model;
using Lapin.Platform;

namespace Lapin.Architecture;

/// <summary>
/// A finish wrapped over a wall's free top (forum topic 426, decision 1831): a wall type's <c>wrapTop</c> (its walls' default) or a
/// wall's own says which face's outer layer caps the top: <see cref="WallEndWraps.First"/> (layer 1's, the R face as drawn),
/// <see cref="WallEndWraps.Last"/> (layer n's), <see cref="WallEndWraps.None"/>. On a free top (a parapet, a free-standing wall)
/// that layer runs on over the whole thickness, as thick as it is, and every other layer reaching the top stops that much under
/// it, so the top shows the finish instead of the core; the wall's height and outline do not move. It goes with the free ends'
/// <c>wrap</c> (<see cref="WallEndShapes"/>): the same layer caps the ends and the top. Lapin's own design intent (Lapin_Intent):
/// the IFC layer set is unchanged; nothing is set on an imported wall.
/// Not wrapped, and the Problems panel says why: a top under a roof or a body it is attached to, or cut by its own top planes; a
/// top a floor sits on or another wall stands on; a wall of one layer; an outer layer that is the core or of a height of its own;
/// a layer with an extent of its own at the top; a cap thicker than a quarter of the wall's height. A curved or leaning wall's
/// top is not wrapped yet.
/// </summary>
public static class WallTopWrap
{
    public const string Key = "wrapTop";

    /// <summary>Sets (or, for null, clears) the attribute on a wall's or a type's attributes.</summary>
    public static void Set(JsonObject attrs, JsonNode? n)
    {
        if (n is null) { attrs.Remove(Key); return; }
        attrs[Key] = n is JsonValue v && v.TryGetValue<string>(out var s) && WallEndWraps.Values.Contains(s) ? s
            : throw new CommandException("Wrap at top is none, first (layer 1's face) or last (the last layer's face).");
    }

    /// <summary>The wall's own setting, else its type's, else none.</summary>
    public static string Of(IModelView m, Entity wall)
    {
        if (wall.Str(Key) is { } own && WallEndWraps.Values.Contains(own)) return own;
        if (Walls.TypeOf(m, wall.Id)?.Str(Key) is { } typed && WallEndWraps.Values.Contains(typed)) return typed;
        return WallEndWraps.None;
    }

    /// <summary>The cap as built: the band that caps the top, and its thickness.</summary>
    internal readonly record struct Cap(int Band, double T, string? Material, string Name);

    /// <summary>
    /// The cap over a straight wall's top, or null when it has none or cannot have one (then <paramref name="problems"/> says why).
    /// <paramref name="z"/>: the wall's base; <paramref name="top"/>: its height over it; <paramref name="underSomething"/>: a roof,
    /// a body it is attached to or its own top planes shape its top.
    /// </summary>
    internal static Cap? Of(IModelView m, Entity wall, IReadOnlyList<Walls.Band> bands, IReadOnlyList<LayerExtents.Extent> extents,
        double z, double top, bool underSomething, Vec2 start, Vec2 end, List<string>? problems)
    {
        var face = Of(m, wall);
        if (face == WallEndWraps.None) return null;
        void No(string why) => problems?.Add($"„{wall.Name}”, its top: {why} It is not wrapped.");
        if (underSomething) { No("it follows a roof or a body over it."); return null; }
        var thick = bands.Where(b => b.To - b.From > 1e-9).OrderBy(b => b.Index).ToList();
        if (thick.Count < 2) { No("a wall of one layer has nothing to cap its top."); return null; }
        if (face == WallEndWraps.Last) thick.Reverse();
        var cap = thick[0];
        var (yMin, yMax) = (bands.Min(b => b.From), bands.Max(b => b.To));
        if (Math.Abs(cap.From - yMin) > 1e-9 && Math.Abs(cap.To - yMax) > 1e-9) { No("its face's outer layer is not on the face."); return null; }
        if (cap.Core || cap.Z0 != null || cap.Z1 != null) { No("its face's outer layer is the core, or of a height of its own."); return null; }
        if (extents.Any(x => x.Edge == LayerExtents.Top)) { No("a layer has an extent of its own at the top."); return null; }
        var t = cap.To - cap.From;
        if (t * 4 > top + 1e-9) { No($"the cap ({(t * 1000).ToString("0.#", CultureInfo.InvariantCulture)} mm) is more than a quarter of the wall's height."); return null; }
        if (Covered(m, wall, z + top, start, end, (yMax - yMin) / 2)) return null;
        var material = cap.Parts is { Count: > 0 } ps ? ps[^1].Material : cap.Material;
        return new Cap(cap.Index, t, material, cap.Name);
    }

    /// <summary>Whether a floor sits on the wall's top or another wall stands on it (then the top is not free).</summary>
    static bool Covered(IModelView m, Entity wall, double top, Vec2 a, Vec2 b, double half)
    {
        const double touch = 0.005;
        var samples = Enumerable.Range(0, 11).Select(i => a + (b - a) * (i / 10.0)).ToList();
        foreach (var slab in m.OfClass(IfcClass.Slab))
        {
            var contour = Slabs.Contour(slab);
            if (contour.Count < 3) continue;
            var slabTop = Slabs.Top(m, slab);
            var bottom = slabTop + (LayerSets.BandsOf(m, slab.Id) is { Count: > 0 } ls ? ls.Min(l => l.From) : -(slab.NumOrNull("thickness") ?? 0.2));
            if (bottom > top + touch || slabTop < top - touch) continue;
            if (samples.Any(p => Polygon2.Contains(contour, p))) return true;
        }
        foreach (var other in m.OfClass(IfcClass.Wall))
        {
            if (other.Id == wall.Id || Math.Abs(Spatial.Base(m, other) - top) > touch) continue;
            var (oa, ob) = (Walls.Start(other), Walls.End(other));
            var os = Walls.Section(m, other);
            var reach = half + (os.Max(x => x.To) - os.Min(x => x.From)) / 2;
            if (samples.Any(p => Distance(p, oa, ob) < reach)) return true;
        }
        return false;
    }

    static double Distance(Vec2 p, Vec2 a, Vec2 b)
    {
        var d = b - a;
        var len2 = Vec2.Dot(d, d);
        var t = len2 < 1e-12 ? 0 : Math.Clamp(Vec2.Dot(p - a, d) / len2, 0, 1);
        return (p - (a + d * t)).Length;
    }
}
