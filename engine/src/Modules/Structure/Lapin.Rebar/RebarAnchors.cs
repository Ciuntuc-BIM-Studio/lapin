using System.Text.Json.Nodes;
using Lapin.Geometry;
using Lapin.Model;
using Lapin.Platform;

namespace Lapin.Rebar;

/// <summary>
/// The anchor grips of a bar (docs/plan-rebar.md, decision 226), after the configurator: a selected bar seen from the
/// front shows, beside its shape's grips, three anchors standing <em>outside</em> it by its cover — at its origin and at
/// its two ends. They stand for the formwork's face: an anchor dragged onto the element's cut (its corner, its face)
/// puts the bar the cover inside. In the bar's own frame the origin anchor is at (−cover, −cover); an end anchor is the
/// end's vertex pushed on along its segment by the cover and off it by the cover, to the right of the bar walked from
/// its start (below a straight bar: the configurator's (−c, −c) and (L + c, −c)). An end with a hook has no anchor, a
/// closed shape (a stirrup) none at its ends, a polyline or a dot none at all. The cover is the bar's own, else its
/// host type's stirrup cover plus the stirrup's diameter when the type has stirrups, else the project's.
/// </summary>
public static class RebarAnchors
{
    public const string Origin = "anchor:origin";
    public const string Start = "anchor:start";
    public const string End = "anchor:end";

    /// <summary>An anchor: its key, where it stands in the view, and where it stands in the bar's own frame.</summary>
    public sealed record Anchor(string Key, Vec2 At, Vec2 Local);

    public static bool IsAnchor(string? key) => key != null && key.StartsWith("anchor:", StringComparison.Ordinal);

    /// <summary>The cover a bar's anchors stand off by (m), and where it comes from: <c>own</c>, <c>host</c> or <c>settings</c>.</summary>
    public static (double Cover, string Source) CoverOf(IModelView m, Entity e, RebarSettings st)
    {
        if (e.NumOrNull("cover") is { } own) return (own, "own");
        if (e.Str("host") is { } hostId && m.Get(hostId) is { } host && TypeStirrups.SpecOf(m, host) is { } sp)
            return (sp.Cover + (sp.Enabled ? sp.Diameter : 0), "host");
        return (st.Cover, "settings");
    }

    /// <summary>The right-hand normal of a direction: off the bar, walked from its start, for a shape that turns left (an L, a U, a stirrup).</summary>
    static Vec2 Right(Vec2 u) => new(u.Y, -u.X);

    /// <summary>The shape's corners alone (no hooks): what the anchors stand off.</summary>
    static IReadOnlyList<Vec2> Corners(RebarSpec s) => RebarShapes.Def(s.Shape).Vertices(s.Params);

    /// <summary>The anchors in the bar's own frame.</summary>
    public static List<(string Key, Vec2 Local)> LocalAnchors(RebarSpec s, double cover)
    {
        var def = RebarShapes.Def(s.Shape);
        if (def.FreeVertices || s.Shape == "dot") return [];
        var o = new List<(string, Vec2)> { (Origin, new Vec2(-cover, -cover)) };
        var pts = Corners(s);
        if (pts.Count < 2 || (pts[0] - pts[^1]).Length < 1e-9) return o;
        var (start, end) = RebarShapes.HooksOf(s);
        // The start's anchor only where the start is not the origin (a U's first leg): the origin's anchor stands there otherwise.
        if (start == null && pts[0].Length > 1e-6)
        {
            var u = (pts[1] - pts[0]).Normalized();
            o.Add((Start, pts[0] - u * cover + Right(u) * cover));
        }
        if (end == null && pts[^1].Length > 1e-6)
        {
            var u = (pts[^1] - pts[^2]).Normalized();
            o.Add((End, pts[^1] + u * cover + Right(u) * cover));
        }
        return o;
    }

    /// <summary>The anchors where they stand in the view (through the bar's rotation and mirrors).</summary>
    public static List<Anchor> Anchors(RebarSpec s, Vec2 at, double cover) =>
        LocalAnchors(s, cover).Select(a => new Anchor(a.Key, RebarShapes.Place(s, at, a.Local), a.Local)).ToList();

    /// <summary>
    /// An anchor dragged to <paramref name="point"/> (the view's coordinates): the origin's moves the bar so that the anchor lands
    /// there; an end's sets the parameter that end runs on so that the end lands the cover inside the point (never under the
    /// parameter's least), and the one that places its last leg across, when there is one (an L's upright, a U's last leg:
    /// dropped on a corner, the end lands the cover inside both faces, issue #306); the start's of a shape starting at its origin moves the bar along its first segment and takes the
    /// same off that segment's length, so the far corner stays.
    /// </summary>
    public static (Vec2 At, RebarSpec Spec) Drag(RebarSpec s, Vec2 at, double cover, string key, Vec2 point)
    {
        var anchors = LocalAnchors(s, cover);
        var pts = Corners(s);
        if (key == Origin && anchors.Count > 0)
            return (point - (RebarShapes.Place(s, at, anchors[0].Local) - at), s);
        if (key == End && anchors.Any(a => a.Key == End))
        {
            var u = (pts[^1] - pts[^2]).Normalized();
            var corrected = RebarShapes.Local(s, at, point) - (u * cover + Right(u) * cover);
            // Issue #306: the last leg also comes to the cover off the face it lies along, when a parameter places it (an L's
            // upright, a U's last leg): dropped on the formwork's corner, the end lands the cover inside both faces.
            var off = GripFor(s, pts[^1], Right(u), required: false);
            var along = GripFor(s, pts[^1], u);
            var next = off != null && off != along ? RebarShapes.Apply(s, off, corrected) : s;
            return (at, RebarShapes.Apply(next, along, corrected));
        }
        if (key == Start)
        {
            var u = (pts[1] - pts[0]).Normalized();
            var corrected = RebarShapes.Local(s, at, point) - (-u * cover + Right(u) * cover);
            if (anchors.Any(a => a.Key == Start)) return (at, RebarShapes.Apply(s, GripFor(s, pts[0], u), corrected));
            if (pts.Count >= 2 && RebarShapes.HooksOf(s).Start == null && (pts[0] - pts[^1]).Length > 1e-9)
            {
                // The start is the origin: the bar moves along its first segment by what the start moves, its first corner staying.
                var shift = u * Vec2.Dot(corrected - pts[0], u);
                var next = RebarShapes.Apply(s, GripFor(s, pts[1], u), pts[1] - shift);
                var kept = RebarShapes.Def(s.Shape).Vertices(next.Params)[1];
                // Clamped at the parameter's least, the far corner would move: the bar goes only as far as keeps it.
                var moved = u * Vec2.Dot(pts[1] - kept, u);
                return (RebarShapes.Place(s, at, moved), next);
            }
        }
        throw new CommandException($"The bar has no anchor „{key}”.");
    }

    /// <summary>
    /// A bar's cover changed (its own typed, or taken away for the host's or the project's): its anchors stand for the formwork,
    /// so they stay where they were and the bar is laid again the new cover inside them, square to each face: the origin's
    /// anchor first (the bar moves), then the end's and the start's (the legs come in or go out). A U caught on a wall's corner
    /// with 25 mm, given 40, keeps its anchors on the corner and its legs come 15 mm in (GitHub #382, decision 5102). Nothing
    /// changes when the command also gives the bar's shape, parameters or place (those win), or the bar has no anchor.
    /// </summary>
    public static void KeepOnCoverChange(IModelView m, Entity before, JsonObject attrs, JsonObject args, RebarSettings st)
    {
        if (args.ContainsKey("params") || args.ContainsKey("at") || args.ContainsKey("shape") || args.ContainsKey("vertices") || args.ContainsKey("rotation")) return;
        var after = before.With(attrs: attrs);
        var (was, _) = CoverOf(m, before, st);
        var (now, _) = CoverOf(m, after, st);
        if (Math.Abs(now - was) < 1e-9) return;
        RebarSpec s;
        Vec2 at;
        try { (s, at) = (Rebars.SpecOf(after), Rebars.At(after)); }
        catch (CommandException) { return; }
        var anchors = Anchors(Rebars.SpecOf(before), Rebars.At(before), was);
        if (anchors.Count == 0) return;
        try
        {
            foreach (var key in new[] { Origin, End, Start })
                if (anchors.FirstOrDefault(x => x.Key == key) is { } a) (at, s) = Drag(s, at, now, key, a.At);
        }
        catch (CommandException) { return; }
        attrs["at"] = Rebars.J(at);
        attrs["params"] = new JsonObject(s.Params.Select(kv => KeyValuePair.Create(kv.Key, (JsonNode?)kv.Value)));
    }

    /// <summary>The shape's grip that drives the coordinate of <paramref name="vertex"/> along <paramref name="u"/>'s axis.</summary>
    static string GripFor(RebarSpec s, Vec2 vertex, Vec2 u) => GripFor(s, vertex, u, required: true)!;

    /// <summary>As above; without <paramref name="required"/>, null when no grip drives that coordinate (a leg the origin places).</summary>
    static string? GripFor(RebarSpec s, Vec2 vertex, Vec2 u, bool required)
    {
        var axis = Math.Abs(u.X) >= Math.Abs(u.Y) ? 'x' : 'y';
        double Along(Vec2 p) => axis == 'x' ? p.X : p.Y;
        var grip = RebarShapes.Grips(s).FirstOrDefault(g => g.Axis == axis && Math.Abs(Along(g.At) - Along(vertex)) < 1e-9);
        if (grip == null && required) throw new CommandException("That end of the bar has no parameter to set.");
        return grip?.Key;
    }
}
