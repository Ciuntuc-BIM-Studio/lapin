using System.Text.Json.Nodes;
using Lapin.Geometry;
using Lapin.Model;
using Lapin.Platform;

namespace Lapin.Architecture;

/// <summary>
/// A wall's free top and bottom shaped as its free ends are (GitHub #381, decisions 4993–4996; docs/plan-opening-wraps.md §7, stage 1):
/// <c>wrap</c> (one face's outer layer caps the edge) or <c>return</c> (that face's layers turn it one inside the other, the
/// outermost over all), from one face or both, the layers marked <see cref="MaterialLayer.Wraps"/>, a number of layers that may take
/// the core in, and the layers' priorities (decision 4938): the same reckoning as the ends (<see cref="WallEndShapes.Turned"/>),
/// applied in the wall's height. On a wall type (<see cref="TopKey"/>, <see cref="BottomKey"/>: its walls' default) or a wall's own.
/// A turned layer runs on over the edge as thick as it is, set back from it by the turned layers outside it, across to where its
/// reach stops; the layers within that reach stop the turned layers' thickness short of the edge. The outline, the height and
/// the volume of the wall do not move. Where a shaped end meets a shaped edge, each turned layer is one body round the corner
/// (the outer one over both), the inner layers meeting their own turn there.
/// <list type="bullet">
/// <item>A top is shaped only when free: not under a roof, a body it is attached to or its own top planes, no floor sitting on it,
/// no wall standing on it. The old <c>wrapTop</c> (decision 1831: first, last, none) stays read as a wrap of that face.</item>
/// <item>A bottom is shaped only when nothing is under it (no floor it stands on, no wall under it, no body its bottom follows),
/// or when its shape says <c>free</c> (a precast panel on a bearing pad): then whatever it stands on. Off by default.</item>
/// </list>
/// Lapin's own design intent (Lapin_Intent): the IFC layer set is unchanged; nothing is set on an imported wall. A curved or leaning
/// wall's edges are not shaped yet; a layer with an extent of its own at the edge, or turned layers deeper than a quarter of the
/// wall's height, leave the edge straight and the Problems panel says why.
/// </summary>
public static class WallEdgeShapes
{
    public const string TopKey = "topShape", BottomKey = "bottomShape";
    /// <summary>A bottom shape's flag: shaped whatever the wall stands on (a bearing pad), not only when nothing is under it.</summary>
    public const string FreeKey = "free";
    public static readonly string[] Kinds = [WallEndShapes.Straight, WallEndShapes.Wrap, WallEndShapes.Return];

    /// <summary>
    /// A shape given in a command, checked and made storable: <c>{shape: straight | wrap | return, face?, layers?, free?}</c> or a bare
    /// kind's name; null clears it. <c>free</c> is a bottom's only.
    /// </summary>
    public static JsonObject? Normalize(JsonNode? n, bool bottom)
    {
        if (n is null) return null;
        var o = n is JsonValue v && v.TryGetValue<string>(out var bare) ? new JsonObject { ["shape"] = bare } : n as JsonObject
            ?? throw new CommandException("A top or bottom shape is {shape, face?, layers?} or the name of one.");
        var kind = (string?)o["shape"];
        if (kind == null || !Kinds.Contains(kind)) throw new CommandException($"A top or bottom shape is one of {string.Join(", ", Kinds)}.");
        if ((string?)o["face"] is { } f && f is not (WallEndWraps.First or WallEndWraps.Last or WallEndShapes.Both)) throw new CommandException("The face is first (layer 1's, R), last (the last layer's, L) or both.");
        if (o["layers"] is { } x && (Json.Number(x) is not { } d || !double.IsFinite(d) || d < 1 || d > 100)) throw new CommandException("The number of layers returned is 1 or more.");
        var spec = WallEndShapes.Spec.From(o) ?? WallEndShapes.Spec.None;
        var json = spec.ToJson();
        if (bottom && o[FreeKey] is JsonValue fv && fv.TryGetValue<bool>(out var free) && free && spec.Kind != WallEndShapes.Straight) json[FreeKey] = true;
        return json;
    }

    /// <summary>
    /// Sets (or, for null, clears) a wall's or a type's shape at its top or bottom. Setting the top takes the place of the old
    /// <c>wrapTop</c> there.
    /// </summary>
    public static void Set(JsonObject attrs, bool top, JsonObject? shape)
    {
        var key = top ? TopKey : BottomKey;
        if (shape != null) attrs[key] = shape; else attrs.Remove(key);
        if (top) attrs.Remove(WallTopWrap.Key);
    }

    /// <summary>
    /// The shape at the top (or the bottom) as set, and whether a bottom is shaped whatever it stands on: the wall's own, else its own
    /// <c>wrapTop</c> (a top's), else its type's shape, else its type's <c>wrapTop</c>, else straight.
    /// </summary>
    /// <remarks><c>Old</c>: read from <c>wrapTop</c>, built as decision 1831 built it (the outer layer over the whole width, the marks
    /// and the priorities not read), so a project made before keeps its walls.</remarks>
    public static (WallEndShapes.Spec Spec, bool Free, bool Old) Of(IModelView m, Entity wall, bool top)
    {
        var key = top ? TopKey : BottomKey;
        static (WallEndShapes.Spec, bool, bool)? Read(JsonNode? n) => WallEndShapes.Spec.From(n) is { } s && Kinds.Contains(s.Kind) ? (s, n![FreeKey] is JsonValue v && v.TryGetValue<bool>(out var f) && f, false) : null;
        static WallEndShapes.Spec? Legacy(Entity? e) => e?.Str(WallTopWrap.Key) is { } w && WallEndWraps.Values.Contains(w)
            ? w == WallEndWraps.None ? WallEndShapes.Spec.None : new WallEndShapes.Spec(WallEndShapes.Wrap, w) : null;
        if (Read(wall.Attrs[key]) is { } own) return own;
        if (top && Legacy(wall) is { } ownWrap) return (ownWrap, false, true);
        var type = Walls.TypeOf(m, wall.Id);
        if (type != null && Read(type.Attrs[key]) is { } typed) return typed;
        if (top && Legacy(type) is { } typeWrap) return (typeWrap, false, true);
        return (WallEndShapes.Spec.None, false, false);
    }

    /// <summary>A part of a band's width at an edge: from, to across the wall, how far the band stops short of the edge there, the turns over it.</summary>
    internal readonly record struct Region(double From, double To, double Short, IReadOnlyList<WallEndShapes.Turn> Over);

    /// <summary>
    /// One edge as built: its turns (each turned band's set-back from the edge, its thickness, its face) and how far each face's reach
    /// goes across (<see cref="WallEndShapes.Across"/>).
    /// </summary>
    internal sealed class Edge(bool top, IReadOnlyList<WallEndShapes.Turn> turns, WallEndShapes.Across split, double yMin, double yMax)
    {
        public bool Top => top;
        public IReadOnlyList<WallEndShapes.Turn> Turns => turns;

        /// <summary>
        /// What a band has at this edge: one region (or two, where both faces' turns meet inside it), each its shortening and the
        /// turned layers running over it; none when the edge leaves the band as it is (past the turns' reach, or a layer of a height
        /// of its own at that edge).
        /// </summary>
        public IReadOnlyList<Region> Of(Walls.Band b)
        {
            if (top ? b.Z1 != null : b.Z0 != null) return [];
            if (turns.FirstOrDefault(t => t.Band == b.Index) is { T: > 0 } own)
                return [new Region(b.From, b.To, own.Offset, [.. turns.Where(t => t.Low == own.Low && t.Offset < own.Offset - 1e-12)])];
            var o = new List<Region>();
            var (low0, low1) = (Math.Max(b.From, yMin), Math.Min(b.To, split.LowTo));
            if (low1 - low0 > 1e-9) o.Add(new Region(low0, low1, split.Low, [.. turns.Where(t => t.Low)]));
            var (high0, high1) = (Math.Max(b.From, split.HighFrom), Math.Min(b.To, yMax));
            if (high1 - high0 > 1e-9) o.Add(new Region(high0, high1, split.High, [.. turns.Where(t => !t.Low)]));
            return o;
        }
    }

    /// <summary>
    /// A straight wall's top (or bottom) as shaped, or null when it is straight or cannot be shaped (then <paramref name="problems"/>
    /// says why). <paramref name="z"/>: the wall's base; <paramref name="height"/>: its height over it; <paramref name="held"/>: a
    /// roof, a body or its own top planes shape its top, or (a bottom) bodies under it shape its bottom.
    /// </summary>
    internal static Edge? Of(IModelView m, Entity wall, bool top, IReadOnlyList<Walls.Band> bands, IReadOnlyList<LayerExtents.Extent> extents,
        double z, double height, bool held, Vec2 start, Vec2 end, List<string>? problems)
    {
        var (spec, free, old) = Of(m, wall, top);
        if (spec.Kind == WallEndShapes.Straight || bands.Count == 0) return null;
        var where = top ? "top" : "bottom";
        void No(string why) => problems?.Add($"„{wall.Name}”, its {where}: {why} It is built straight.");
        if (held) { No(top ? "it follows a roof or a body over it." : "it follows the bodies under it."); return null; }
        if (extents.Any(x => x.Edge == (top ? LayerExtents.Top : LayerExtents.Bottom))) { No($"a layer has an extent of its own at the {where}."); return null; }
        var (yMin, yMax) = (bands.Min(b => b.From), bands.Max(b => b.To));
        (List<WallEndShapes.Turn> Turns, double Short, WallEndShapes.Across Split) turned;
        try
        {
            turned = WallEndShapes.Turned(spec, bands, yMin, yMax, where, d =>
            {
                if (d * 4 > height + 1e-9) throw new CommandException($"the turned layers ({(d * 1000).ToString("0.#", System.Globalization.CultureInfo.InvariantCulture)} mm) are more than a quarter of the wall's height.");
            }, plain: old);
        }
        catch (CommandException ex) { No(Lower(ex.Message)); return null; }
        var half = (yMax - yMin) / 2;
        if (top ? Covered(m, wall, z + height, start, end, half, true) : !free && Covered(m, wall, z, start, end, half, false)) return null;
        return new Edge(top, turned.Turns, turned.Split, yMin, yMax);
    }

    static string Lower(string s) => s.Length > 0 && char.IsUpper(s[0]) && !(s.Length > 1 && char.IsUpper(s[1])) ? char.ToLowerInvariant(s[0]) + s[1..] : s;

    /// <summary>
    /// Whether something covers the wall's edge at <paramref name="level"/>: at the top, a floor sitting on it or a wall standing on it;
    /// at the bottom, a floor it stands on or a wall under it.
    /// </summary>
    static bool Covered(IModelView m, Entity wall, double level, Vec2 a, Vec2 b, double half, bool top)
    {
        const double touch = 0.005;
        var samples = Enumerable.Range(0, 11).Select(i => a + (b - a) * (i / 10.0)).ToList();
        foreach (var slab in m.OfClass(IfcClass.Slab))
        {
            var contour = Slabs.Contour(slab);
            if (contour.Count < 3) continue;
            var slabTop = Slabs.Top(m, slab);
            var bottom = slabTop + (LayerSets.BandsOf(m, slab.Id) is { Count: > 0 } ls ? ls.Min(l => l.From) : -(slab.NumOrNull("thickness") ?? 0.2));
            // A floor whose thickness takes in the edge's level: over the top (its underside on it, or the wall going up into it), or
            // under the bottom (the wall standing on it, or set into it).
            if (bottom > level + touch || slabTop < level - touch) continue;
            if (samples.Any(p => Polygon2.Contains(contour, p))) return true;
        }
        foreach (var other in m.OfClass(IfcClass.Wall))
        {
            if (other.Id == wall.Id) continue;
            var otherBase = Spatial.Base(m, other);
            if (Math.Abs((top ? otherBase : otherBase + Walls.HeightOf(m, other)) - level) > touch) continue;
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
