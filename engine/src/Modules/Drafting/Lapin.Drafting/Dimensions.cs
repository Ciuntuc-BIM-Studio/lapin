using System.Text.Json.Nodes;
using Lapin.Geometry;
using Lapin.Drawing;
using Lapin.Drawing.Views;
using Lapin.Model;
using Lapin.Platform;

namespace Lapin.Drafting;

/// <summary>
/// Where a dimension's end holds on:
/// <list type="bullet">
/// <item>"edge": an edge an element's cut draws, or (an element the plan does not cut: a stair, a beam overhead, a floor,
/// a piece of furniture, a railing, a Studio solid seen below; forum 102) a line it draws or its outline: the point and the
/// edge's direction kept in the element's own frame (its axis, its placement and rotation, its outline's first side, its
/// path's first piece), so the end follows a move, a turn, a thicker wall, a wider stair; elements without a frame keep
/// the point from their middle (the old way). <see cref="FrameRev"/> 2: the rotation read in degrees, as every element
/// keeps it (older ends read it in radians, brought up to date as a project opens: <see cref="DimensionFrameUpgrade"/>).
/// <see cref="Off"/>: on a line parallel to the face, that far to the left of its direction (a room's finished face in front
/// of the wall's, forum topic 620), so it follows the face;</item>
/// <item>"grid": a grid axis (by its tag), how far along it;</item>
/// <item>"axis": a wall's (or beam's) centre line, how far along it;</item>
/// <item>"opening": a door's, window's or bare opening's place in its wall (forum topic 78): <c>local</c> from its
/// centre in the wall's frame (along, across), so the point goes where the opening is slid; with <c>localDir</c> a jamb,
/// taken onto the wall's jamb face as the plan cuts it (an opening made wider moves it).</item>
/// <item>"vertex": a drafted line's or polyline's point on the same view (app report #186), by its index (<c>index</c>): the
/// end follows that point when the shape is edited, moved or turned; a point no longer there (the shape gone, or fewer points)
/// is an orphan.</item>
/// </list>
/// </summary>
public sealed record DimEndRef(string Kind, string Element, Vec2 Offset, Vec2 Dir, Vec2? Local = null, Vec2? LocalDir = null, string? Tag = null, double S = 0, double? S2 = null, double? Len = null, int FrameRev = 0, double Off = 0)
{
    /// <summary>The frame an edge's local point is kept in now (<see cref="Dimensions.Frame(Entity?)"/>): the rotation in degrees, outlines and paths too.</summary>
    public const int CurrentFrame = 2;

    static JsonArray J(Vec2 p) => new(p.X, p.Y);
    static Vec2? V(JsonNode? n) => Args.TryPoint(n);

    public JsonObject ToJson()
    {
        var o = new JsonObject { ["kind"] = Kind };
        switch (Kind)
        {
            case "grid": o["grid"] = Element; o["tag"] = Tag; o["s"] = S; if (S2 is { } g2) o["s2"] = g2; break;
            case "axis":
                o["element"] = Element; o["s"] = S; if (S2 is { } a2) o["s2"] = a2;
                if (Math.Abs(Off) > 1e-12) o["off"] = Off;
                break;
            case "local": o["element"] = Element; o["local"] = J(Local ?? default); break;
            case "vertex": o["element"] = Element; o["index"] = (int)S; break;
            case "opening":
                o["element"] = Element; o["local"] = J(Local ?? default);
                if (LocalDir is { } jd) o["localDir"] = J(jd);
                break;
            default:
                o["element"] = Element; o["offset"] = J(Offset); o["dir"] = J(Dir);
                if (Local is { } l && LocalDir is { } ld)
                {
                    o["local"] = J(l); o["localDir"] = J(ld);
                    if (FrameRev > 0) o["frame"] = FrameRev;
                }
                if (Len is { } len) o["len"] = len;
                if (Math.Abs(Off) > 1e-12) o["off"] = Off;
                break;
        }
        return o;
    }

    public static DimEndRef? From(JsonNode? n)
    {
        if (n is not JsonObject o) return null;
        switch ((string?)o["kind"] ?? "edge")
        {
            case "grid" when (string?)o["grid"] is { } g && (string?)o["tag"] is { } t: return new("grid", g, default, default, Tag: t, S: Json.Number(o["s"]) ?? 0, S2: Json.Number(o["s2"]));
            case "axis" when (string?)o["element"] is { } e: return new("axis", e, default, default, S: Json.Number(o["s"]) ?? 0, S2: Json.Number(o["s2"]), Off: Json.Number(o["off"]) ?? 0);
            case "local" when (string?)o["element"] is { Length: > 0 } e && V(o["local"]) is { } l: return new("local", e, default, default, l);
            case "vertex" when (string?)o["element"] is { Length: > 0 } e && Json.Number(o["index"]) is { } ix && ix >= 0: return new("vertex", e, default, default, S: Math.Floor(ix));
            case "opening" when (string?)o["element"] is { Length: > 0 } e && V(o["local"]) is { } l: return new("opening", e, default, default, l, V(o["localDir"]));
            case "edge" when (string?)o["element"] is { Length: > 0 } e && V(o["offset"]) is { } off && V(o["dir"]) is { } d:
                return new("edge", e, off, d, V(o["local"]), V(o["localDir"]), Len: Json.Number(o["len"]), FrameRev: (int)(Json.Number(o["frame"]) ?? 0), Off: Json.Number(o["off"]) ?? 0);
        }
        return null;
    }
}

/// <summary>
/// Dimensions on a view (the old Lapin's associative dimensions): aligned, or
/// linear along a direction (<c>dir</c>). A dimension is a string of points
/// (<c>pts</c>, two or more) on one dimension line through <c>at</c>: one
/// object however many segments it has, like a polyline. Each point on an
/// element, a grid axis or a wall's centre line (<c>refs</c>) is found anew
/// each time the view is drawn; a point whose element is gone is an orphan,
/// drawn red where it was, until freed. Typing a segment's value moves what
/// lies after it in the string.
/// </summary>
public static class Dimensions
{
    /// <summary>How far (m) an end may be from an edge of its direction and still lie on it.</summary>
    const double Reach = 0.6;
    /// <summary>Directions this close (sine of the angle) are the same.</summary>
    const double Parallel = 0.01;

    /// <summary>
    /// What a drawing gives each element to hold a dimension's point on: the edges of its cut areas, or, when the view does
    /// not cut it, the lines it draws and its outline (a stair's, drawn by its marks; forum 102). Worked out once a drawing.
    /// </summary>
    sealed class Held
    {
        public readonly Dictionary<string, List<(Vec2 A, Vec2 B)>> Edges = [];
        public readonly Dictionary<string, (Vec2 Min, Vec2 Max)> Boxes = [];
        /// <summary>The elements held by their lines (none cut), each line once.</summary>
        public readonly List<(string Element, Vec2 A, Vec2 B)> Lines = [];

        public Held(ViewDrawing d)
        {
            foreach (var p in d.Cuts)
                foreach (var l in p.Loops)
                    for (var i = 0; i < l.Length; i++) Add(p.Element, l[i], l[(i + 1) % l.Length]);
            var cut = Edges.Keys.ToHashSet();
            foreach (var l in d.Lines.Concat(d.Outlines ?? []))
            {
                if (l.Element is not { Length: > 0 } el || cut.Contains(el) || (l.B - l.A).Length < 1e-6) continue;
                Add(el, l.A, l.B);
                Lines.Add((el, l.A, l.B));
            }
        }

        void Add(string element, Vec2 a, Vec2 b)
        {
            if (!Edges.TryGetValue(element, out var list)) Edges[element] = list = [];
            list.Add((a, b));
            var box = Boxes.TryGetValue(element, out var bx) ? bx : (a, a);
            Boxes[element] = (new Vec2(Math.Min(box.Item1.X, Math.Min(a.X, b.X)), Math.Min(box.Item1.Y, Math.Min(a.Y, b.Y))),
                new Vec2(Math.Max(box.Item2.X, Math.Max(a.X, b.X)), Math.Max(box.Item2.Y, Math.Max(a.Y, b.Y))));
        }
    }

    static readonly System.Runtime.CompilerServices.ConditionalWeakTable<ViewDrawing, Held> HeldBy = new();

    static Held HeldOf(ViewDrawing d) => HeldBy.GetValue(d, x => new Held(x));

    static IEnumerable<(Vec2 A, Vec2 B)> Edges(ViewDrawing d, string element) =>
        HeldOf(d).Edges.TryGetValue(element, out var list) ? list : [];

    /// <summary>The middle of what an element draws: its cut areas' box centre (not cut: its lines' and outline's).</summary>
    static Vec2? Middle(ViewDrawing d, string element) =>
        HeldOf(d).Boxes.TryGetValue(element, out var b) ? (b.Min + b.Max) * 0.5 : null;

    static (double Dist, Vec2 Foot) Foot(Vec2 p, Vec2 a, Vec2 b)
    {
        var d = b - a;
        var t = Math.Clamp(Vec2.Dot(p - a, d) / Math.Max(Vec2.Dot(d, d), 1e-18), 0, 1);
        var f = a + d * t;
        return ((p - f).Length, f);
    }

    static Vec2 P(JsonNode? n) => Args.PointOf(n);

    /// <summary>
    /// A point within a hundredth of a millimetre of an end of the edge it holds on taken at that end: the interface snaps to the
    /// lines a plan's marks draw, sent to it to five decimals (a stair coming up from the storey below, forum topic 404), so a
    /// vertex snapped there comes back a few micrometres off, and the dimension would measure 1.100000302 m for 1.1 m.
    /// </summary>
    static Vec2 Tip(Vec2 p, Vec2 a, Vec2 b) => (p - a).Length <= 1e-5 ? a : (p - b).Length <= 1e-5 ? b : p;

    /// <summary>
    /// An element's frame in plan: its axis (start → end), its placement and rotation (degrees, as every element keeps it), its
    /// outline's first side (a floor, a ceiling) or its path's first piece (a railing); null when it has none. Each goes with
    /// the element when it is moved or turned (<see cref="Placement.Carry"/>).
    /// </summary>
    public static (Vec2 O, Vec2 U)? Frame(Entity? e) => Frame(e, DimEndRef.CurrentFrame);

    /// <summary>The frame as an end of <paramref name="rev"/> keeps its point in: before 2, the rotation read in radians and no outlines nor paths.</summary>
    public static (Vec2 O, Vec2 U)? Frame(Entity? e, int rev)
    {
        if (e == null) return null;
        if (e.Attrs["start"] is JsonArray && e.Attrs["end"] is JsonArray)
        {
            var (a, b) = (P(e.Attrs["start"]), P(e.Attrs["end"]));
            return (b - a).Length < 1e-9 ? null : (a, (b - a).Normalized());
        }
        if (e.Attrs["at"] is JsonArray)
        {
            var r = rev >= DimEndRef.CurrentFrame ? e.Num("rotation") * Math.PI / 180 : e.Num("rotation");
            return (P(e.Attrs["at"]), new Vec2(Math.Cos(r), Math.Sin(r)));
        }
        if (rev < DimEndRef.CurrentFrame) return null;
        foreach (var key in new[] { "contour", "points" })
            if (e.Attrs[key] is JsonArray pts && pts.OfType<JsonArray>().Select(P).ToList() is { Count: >= 2 } list)
                for (var i = 1; i < list.Count; i++)
                    if ((list[i] - list[0]).Length > 1e-6) return (list[0], (list[i] - list[0]).Normalized());
        return null;
    }

    /// <summary>An element's axis length (m); null when it has no axis.</summary>
    static double? LengthOf(Entity? e) => e?.Attrs["start"] is JsonArray && e.Attrs["end"] is JsonArray ? (P(e.Attrs["end"]) - P(e.Attrs["start"])).Length : null;

    static Vec2 ToLocal((Vec2 O, Vec2 U) f, Vec2 p) { var v = p - f.O; return new Vec2(Vec2.Dot(v, f.U), Vec2.Dot(v, f.U.Perp)); }
    static Vec2 FromLocal((Vec2 O, Vec2 U) f, Vec2 l) => f.O + f.U * l.X + f.U.Perp * l.Y;
    static Vec2 DirToLocal((Vec2 O, Vec2 U) f, Vec2 d) => new(Vec2.Dot(d, f.U), Vec2.Dot(d, f.U.Perp));
    static Vec2 DirFromLocal((Vec2 O, Vec2 U) f, Vec2 l) => f.U * l.X + f.U.Perp * l.Y;

    /// <summary>
    /// An edge's end kept in an older frame (the rotation read in radians) kept in today's instead, the point and direction
    /// where they are now: the same end, so it turns with its element from now on (forum 102). Any other end as it was.
    /// </summary>
    public static DimEndRef InCurrentFrame(Entity? element, DimEndRef r)
    {
        if (r.Kind != "edge" || r.FrameRev >= DimEndRef.CurrentFrame || r.Local is not { } l || r.LocalDir is not { } ld) return r;
        if (Frame(element, r.FrameRev) is not { } was || Frame(element) is not { } now) return r with { FrameRev = DimEndRef.CurrentFrame };
        return r with { Local = ToLocal(now, FromLocal(was, l)), LocalDir = DirToLocal(now, DirFromLocal(was, ld)), FrameRev = DimEndRef.CurrentFrame };
    }

    /// <summary>
    /// What an end placed at <paramref name="p"/> holds on, within <paramref name="tolerance"/>: a drafted line's point,
    /// a cut edge, (in a plan) a grid axis, a line the plan draws of an element it does not cut, a wall's or beam's centre
    /// line; null: a free end. The nearest of them wins, the order above settling a tie: two references closer together
    /// than the tolerance (two axes 0.04 m apart, a face beside an axis; in-app report #240) each keep the points placed on
    /// them, not the first one within reach. With <paramref name="along"/> (the direction the string measures), of the
    /// edges as near, the one most across it: at a corner, the face of the wall that closes the side, which moves the point
    /// when that wall moves, not the end of the wall measured. With <paramref name="openings"/>, a point on a door's, a
    /// window's or a bare opening's jamb (the wall's cut face across it there, or the fill's own) holds on the opening
    /// (<see cref="HoldOnOpening"/>): it follows the door slid along its wall, a wider one, the wall moved (in-app report #250).
    /// </summary>
    public static DimEndRef? Associate(IModelView m, string viewKind, ViewDrawing d, Vec2 p, double tolerance, Vec2? along = null, string? viewId = null, IReadOnlyList<WallOpening>? openings = null)
    {
        (DimEndRef Ref, double Dist)? found = null;
        // Candidates come in order of preference: a later one wins only when it is nearer by more than a hundredth of a millimetre.
        void Offer(DimEndRef? r, double dist)
        {
            if (r != null && (found == null || dist < found.Value.Dist - 1e-5)) found = (r, dist);
        }
        // A drafted line's or polyline's point on the view (app report #186): the end follows it when the shape is edited.
        if (viewId != null && HoldOnVertex(m, viewId, p, tolerance) is { } vertex) Offer(vertex, VertexOf(m.Get(vertex.Element), (int)vertex.S) is { } vp ? (vp - p).Length : 0);
        (DPolygon Poly, Vec2 A, Vec2 B, double Dist, double Across)? best = null;
        foreach (var poly in d.Cuts)
            foreach (var l in poly.Loops)
                for (var i = 0; i < l.Length; i++)
                {
                    var (a, b) = (l[i], l[(i + 1) % l.Length]);
                    if ((b - a).Length < 1e-6) continue;
                    var (dist, _) = Foot(p, a, b);
                    if (dist > tolerance) continue;
                    var across = along is { } u ? Math.Abs(Vec2.Cross((b - a).Normalized(), u)) : 0;
                    if (best == null || dist < best.Value.Dist - 1e-6 || (dist <= best.Value.Dist + 1e-6 && across > best.Value.Across + 1e-9)) best = (poly, a, b, dist, across);
                }
        if (best is { } hit && Middle(d, hit.Poly.Element) is { })
            Offer((viewKind == "plan" && openings != null ? OnJamb(m, openings, hit.Poly.Element, p, hit.B - hit.A, tolerance) : null)
                ?? HoldOn(m, viewKind, d, hit.Poly.Element, Tip(p, hit.A, hit.B), hit.B - hit.A), hit.Dist);
        if (viewKind != "plan") return found?.Ref;
        foreach (var grid in m.OfClass(IfcClass.Grid))
            foreach (var ax in Grids.Axes(grid))
                if (Foot(p, ax.A, ax.B).Dist is var gd && gd <= tolerance)
                    Offer(HoldOnGrid(grid.Id, ax, p), gd);
        // An element the plan does not cut (a stair, a beam overhead, a floor, furniture, a railing, a solid seen below; forum 102):
        // a line it draws, or its outline, held as a cut edge is.
        (string Element, Vec2 A, Vec2 B, double Dist, double Across)? line = null;
        foreach (var (el, a, b) in HeldOf(d).Lines)
        {
            var (dist, _) = Foot(p, a, b);
            if (dist > tolerance || m.Get(el) is not { } owner || owner.Class is IfcClass.Annotation or IfcClass.Grid) continue;
            var across = along is { } u ? Math.Abs(Vec2.Cross((b - a).Normalized(), u)) : 0;
            if (line == null || dist < line.Value.Dist - 1e-6 || (dist <= line.Value.Dist + 1e-6 && across > line.Value.Across + 1e-9)) line = (el, a, b, dist, across);
        }
        if (line is { } seen) Offer(HoldOn(m, viewKind, d, seen.Element, Tip(p, seen.A, seen.B), seen.B - seen.A), seen.Dist);
        foreach (var e in m.Entities.Where(e => e.Class is IfcClass.Wall or IfcClass.Beam && e.Attrs["start"] is JsonArray))
            if (Frame(e) is { } f && Foot(p, P(e.Attrs["start"]), P(e.Attrs["end"])).Dist is var wd && wd <= tolerance)
                Offer(new DimEndRef("axis", e.Id, default, default, S: Vec2.Dot(p - f.O, f.U), S2: Vec2.Dot(P(e.Attrs["end"]) - p, f.U)), wd);
        return found?.Ref;
    }

    /// <summary>The end now, or null when what it holds on is gone.</summary>
    public static Vec2? Resolve(IModelView m, string viewKind, ViewDrawing d, DimEndRef r, Vec2? hint = null)
    {
        switch (r.Kind)
        {
            case "grid":
            {
                if (m.Get(r.Element) is not { Class: IfcClass.Grid } grid || Grids.Axes(grid).FirstOrDefault(a => a.Tag == r.Tag) is not { } ax) return null;
                return OnLine(ax.A, ax.B, r, hint);
            }
            case "axis":
                // Off: a line parallel to the axis (a core's centre, a face the view does not draw; forum topic 432), as far left of it.
                return m.Get(r.Element) is { } w && Frame(w) is { } f ? OnLine(f.O, P(w.Attrs["end"]), r, hint is { } h0 ? h0 - f.U.Perp * r.Off : null) + f.U.Perp * r.Off : null;
            case "local":
                return m.Get(r.Element) is { } el && Frame(el) is { } lf && r.Local is { } lp ? FromLocal(lf, lp) : null;
            case "opening":
                return OnOpening(m, d, r);
            case "vertex":
                return VertexOf(m.Get(r.Element), (int)r.S);
        }
        Vec2 q, dir;
        if (viewKind == "plan" && r.Local is { } local && r.LocalDir is { } ld && Frame(m.Get(r.Element), r.FrameRev) is { } frame && Middle(d, r.Element) != null)
        {
            (q, dir) = (FromLocal(frame, local), DirFromLocal(frame, ld).Normalized());
            var along = Math.Abs(ld.Normalized().Y) < Parallel;
            if (r.Len is { } len0 && LengthOf(m.Get(r.Element)) is { } len1 && Math.Abs(len1 - len0) > 1e-6)
            {
                // A face along an element made longer or shorter (an end dragged along it): the point stays where it was measured
                // (report #126), taken onto the face's line where it is now, so an end dragged across (the wall turned) keeps it on it.
                if (along) { if (hint is { } h) q = FromLocal(frame, new Vec2(ToLocal(frame, h).X, local.Y)); }
                // A face at the element's end (across it, or mitred): kept from that end, so it follows the end dragged however far
                // or the element turned however much (in-app report #375: kept from the start, it was lost past the reach below).
                else if (local.X > len0 / 2) q = FromLocal(frame, local + new Vec2(len1 - len0, 0));
            }
        }
        else if (Middle(d, r.Element) is { } mid)
            (q, dir) = (mid + r.Offset, r.Dir);
        else return null;
        (double Dist, Vec2 P)? best = null;
        foreach (var (a, b) in Edges(d, r.Element))
        {
            var e = b - a;
            if (e.Length < 1e-9 || Math.Abs(Vec2.Cross(e.Normalized(), dir)) > Parallel) continue;
            // On the edge's line: the end slides along it, so a wall made longer keeps its end where it measured.
            var u = e.Normalized();
            var onLine = a + u * Vec2.Dot(q - a, u);
            var dist = (q - onLine).Length;
            if (dist <= Reach && (best == null || dist < best.Value.Dist)) best = (dist, onLine);
        }
        // Off: a line parallel to the face, as far to the left of its direction (forum topic 620).
        return best is { } hit ? hit.P + (Math.Abs(r.Off) > 1e-12 ? dir.Normalized().Perp * r.Off : default) : null;
    }

    /// <summary>
    /// The end <paramref name="r"/> (held at <paramref name="from"/>) held at <paramref name="to"/> instead, on the same thing:
    /// a face's end slid along the face and moved off it square (<see cref="DimEndRef.Off"/>), an axis's along it and off it,
    /// so it follows what it held on as the first did (a room's string to its finished face, forum topic 620). Null for an
    /// end that cannot be moved off what it holds on (a jamb, a grid, a drafted point).
    /// </summary>
    public static DimEndRef? Moved(IModelView m, DimEndRef? r, Vec2 from, Vec2 to)
    {
        if (r == null) return null;
        var v = to - from;
        if (v.Length < 1e-9) return r;
        switch (r.Kind)
        {
            case "edge":
            {
                var dir = r.Dir.Normalized();
                var along = Vec2.Dot(v, dir);
                var local = r.Local is { } l && Frame(m.Get(r.Element), r.FrameRev) is { } f ? ToLocal(f, FromLocal(f, l) + dir * along) : r.Local;
                return r with { Offset = r.Offset + dir * along, Local = local, Off = r.Off + Vec2.Dot(v, dir.Perp) };
            }
            case "axis" when m.Get(r.Element) is { } w && Frame(w) is { } fa:
            {
                var along = Vec2.Dot(v, fa.U);
                return r with { S = r.S + along, S2 = r.S2 - along, Off = r.Off + Vec2.Dot(v, fa.U.Perp) };
            }
        }
        return null;
    }

    /// <summary>The points of a drafted line or polyline (null: not a drafted shape with corners: a circle, an arc, a hatch, or not drafted at all).</summary>
    static IReadOnlyList<Vec2>? VerticesOf(Entity? e) =>
        e is { Class: IfcClass.Annotation, PredefinedType: Cad.Drafts.Predefined } && Cad.Drafts.ShapeOf(e) is { } shape
            ? shape switch { Cad.Line l => [l.A, l.B], Cad.Polyline pl => pl.Pts, _ => null }
            : null;

    /// <summary>A drafted shape's point by its index, where it is now; null when the shape or the point is gone.</summary>
    static Vec2? VertexOf(Entity? e, int index) => VerticesOf(e) is { } v && index >= 0 && index < v.Count ? v[index] : null;

    /// <summary>
    /// A point held on a drafted line's or polyline's point on view <paramref name="viewId"/> (the nearest within
    /// <paramref name="tolerance"/>, app report #186); null when none is that near. Hidden or locked layers' shapes count too:
    /// what the dimension measures is drawn on the view.
    /// </summary>
    public static DimEndRef? HoldOnVertex(IModelView m, string viewId, Vec2 p, double tolerance)
    {
        (string Id, int Index, double Dist)? best = null;
        foreach (var e in m.OfClass(IfcClass.Annotation))
        {
            if (e.PredefinedType != Cad.Drafts.Predefined || e.Str("viewId") != viewId || VerticesOf(e) is not { } pts) continue;
            for (var i = 0; i < pts.Count; i++)
            {
                var dist = (pts[i] - p).Length;
                if (dist <= tolerance && (best == null || dist < best.Value.Dist - 1e-9)) best = (e.Id, i, dist);
            }
        }
        return best is { } b ? new DimEndRef("vertex", b.Id, default, default, S: b.Index) : null;
    }

    /// <summary>The wall an opening is in (a door or window: the wall of the opening it fills).</summary>
    public static Entity? HostOf(IModelView m, string id) =>
        m.RelatingOf(id, IfcClass.RelFillsElement) is { } opening ? m.RelatingOf(opening.Id, IfcClass.RelVoidsElement) : m.RelatingOf(id, IfcClass.RelVoidsElement);

    /// <summary>The opening that holds a place in its wall (<c>along</c>): the opening itself, or the one a door or window fills.</summary>
    static Entity? OpeningOf(IModelView m, string id) =>
        m.Get(id) is not { } e ? null : e.NumOrNull("along") != null ? e : m.RelatingOf(id, IfcClass.RelFillsElement);

    /// <summary>
    /// A point held on an opening (<paramref name="p"/> on the plan; <paramref name="jamb"/>: the jamb's face direction, null: its centre):
    /// where it lies from the opening's centre in its wall's frame; null when the opening has no wall with an axis.
    /// </summary>
    public static DimEndRef? HoldOnOpening(IModelView m, string openingId, Vec2 p, Vec2? jamb = null)
    {
        if (OpeningOf(m, openingId) is not { } o || HostOf(m, o.Id) is not { } wall || Frame(wall) is not { } f) return null;
        var centre = f.O + f.U * o.Num("along");
        var l = ToLocal((centre, f.U), p);
        return new DimEndRef("opening", o.Id, default, default, l, jamb is { } j ? DirToLocal(f, j.Normalized()) : null);
    }

    /// <summary>
    /// A point on an edge across a wall (<paramref name="edge"/>) of <paramref name="element"/> (the wall, or a door or window
    /// itself) where one of its openings' jambs is: held on that opening, the jamb's face direction with it; null: none there.
    /// </summary>
    static DimEndRef? OnJamb(IModelView m, IReadOnlyList<WallOpening> openings, string element, Vec2 p, Vec2 edge, double tolerance)
    {
        if (edge.Length < 1e-9) return null;
        var e = edge.Normalized();
        foreach (var o in openings)
        {
            if (o.WallId != element && o.FillId != element && o.OpeningId != element) continue;
            var (left, right) = (new Vec2(o.Left.X, o.Left.Y), new Vec2(o.Right.X, o.Right.Y));
            var w = right - left;
            if (w.Length < 1e-6) continue;
            var u = w.Normalized();
            // A face across the wall: the jamb's, not one along the wall.
            if (Math.Abs(Vec2.Dot(e, u)) > 0.2) continue;
            var s = Vec2.Dot(p - left, u);
            if (Math.Abs(s) > tolerance && Math.Abs(s - w.Length) > tolerance) continue;
            // Within the opening's box across the wall (its corners), with the tolerance.
            if (o.Corners.Count > 0)
            {
                var n = u.Perp;
                var across = o.Corners.Select(c => Vec2.Dot(new Vec2(c.X, c.Y) - left, n)).ToList();
                var at = Vec2.Dot(p - left, n);
                if (at < across.Min() - tolerance || at > across.Max() + tolerance) continue;
            }
            if (HoldOnOpening(m, o.OpeningId, p, e) is { } r) return r;
        }
        return null;
    }

    static Vec2? OnOpening(IModelView m, ViewDrawing d, DimEndRef r)
    {
        if (OpeningOf(m, r.Element) is not { } o || HostOf(m, o.Id) is not { } wall || Frame(wall) is not { } f || r.Local is not { } l) return null;
        var q = FromLocal((f.O + f.U * o.Num("along"), f.U), l);
        if (r.LocalDir is not { } ld) return q;
        // A jamb: onto the wall's jamb face nearest, as the plan cuts it (an opening made wider or narrower).
        var dir = DirFromLocal(f, ld).Normalized();
        (double Dist, Vec2 P)? best = null;
        foreach (var (a, b) in Edges(d, wall.Id))
        {
            var e = b - a;
            if (e.Length < 1e-9 || Math.Abs(Vec2.Cross(e.Normalized(), dir)) > Parallel) continue;
            var u = e.Normalized();
            var on = a + u * Vec2.Dot(q - a, u);
            var dist = (q - on).Length;
            if (dist <= OpeningHeights.Reach * 5 && (best == null || dist < best.Value.Dist)) best = (dist, on);
        }
        return best?.P ?? q;
    }

    /// <summary>
    /// A point held on a face of <paramref name="element"/> that runs along <paramref name="dir"/> (an edge of its cut in that
    /// direction), the point itself anywhere on that face's line: in a plan, kept in the element's frame, so it follows it.
    /// </summary>
    public static DimEndRef? HoldOn(IModelView m, string viewKind, ViewDrawing d, string element, Vec2 p, Vec2 dir)
    {
        if (Middle(d, element) is not { } mid) return null;
        dir = dir.Normalized();
        if (viewKind == "plan" && Frame(m.Get(element)) is { } f)
            return new DimEndRef("edge", element, p - mid, dir, ToLocal(f, p), DirToLocal(f, dir), Len: LengthOf(m.Get(element)), FrameRev: DimEndRef.CurrentFrame);
        return new DimEndRef("edge", element, p - mid, dir);
    }

    /// <summary>A point held on a wall's (or beam's) centre line: how far along it it lies.</summary>
    public static DimEndRef? HoldOnAxis(IModelView m, string element, Vec2 p) =>
        m.Get(element) is { } e && Frame(e) is { } f ? new DimEndRef("axis", e.Id, default, default, S: Vec2.Dot(p - f.O, f.U), S2: Vec2.Dot(P(e.Attrs["end"]) - p, f.U)) : null;

    /// <summary>
    /// A point the Dimension tool was told to hold on <paramref name="element"/> (forum topic 432: a face, a core face, the centre
    /// of the core or the axis, chosen at the cursor, as a temporary dimension measures): on a face the view draws there (within a
    /// millimetre; of two, the one across <paramref name="along"/>), which it follows as any face; else, for a wall or a beam, on
    /// the line parallel to its axis through the point (its axis, the centre of its core, a face the view leaves out), so it keeps
    /// its distance from the axis; else (a column) at the point in the element's frame. Null when the element has none of them, or
    /// the point lies farther than <see cref="Reach"/> from what the view draws of it.
    /// </summary>
    public static DimEndRef? HoldAt(IModelView m, string viewKind, ViewDrawing d, string element, Vec2 p, Vec2? along = null)
    {
        if (m.Get(element) is not { } e) return null;
        // Only on (or about) the element as the view draws it: a face it leaves out lies within reach of what it draws.
        if (!HeldOf(d).Boxes.TryGetValue(element, out var box) || p.X < box.Min.X - Reach || p.Y < box.Min.Y - Reach || p.X > box.Max.X + Reach || p.Y > box.Max.Y + Reach) return null;
        (Vec2 A, Vec2 B, double Across)? face = null;
        foreach (var (a, b) in Edges(d, element))
        {
            if ((b - a).Length < 1e-6 || Foot(p, a, b).Dist > 1e-3) continue;
            var across = along is { } u ? Math.Abs(Vec2.Cross((b - a).Normalized(), u)) : 0;
            if (face == null || across > face.Value.Across + 1e-9) face = (a, b, across);
        }
        if (face is { } hit && HoldOn(m, viewKind, d, element, p, hit.B - hit.A) is { } onFace) return onFace;
        if (viewKind != "plan" || Frame(e) is not { } f) return null;
        if (e.Attrs["start"] is JsonArray && e.Attrs["end"] is JsonArray)
        {
            var off = Vec2.Dot(p - f.O, f.U.Perp);
            var foot = p - f.U.Perp * off;
            return new DimEndRef("axis", e.Id, default, default, S: Vec2.Dot(foot - f.O, f.U), S2: Vec2.Dot(P(e.Attrs["end"]) - foot, f.U), Off: Math.Abs(off) < 1e-9 ? 0 : off);
        }
        return new DimEndRef("local", e.Id, default, default, ToLocal(f, p));
    }

    /// <summary>A point held on a grid axis: how far along it it lies.</summary>
    public static DimEndRef HoldOnGrid(string gridId, Axis ax, Vec2 p) =>
        new("grid", gridId, default, default, Tag: ax.Tag, S: Vec2.Dot(p - ax.A, ax.Dir), S2: Vec2.Dot(ax.B - p, ax.Dir));

    /// <summary>
    /// A point held on a line (a grid axis, a wall's centre line), found by its distance from the start while the line keeps
    /// its length (moved, turned or mirrored as a whole, it takes the point with it), and by the foot of the point as it was
    /// drawn when the line is made longer or shorter: an end dragged along the line leaves the dimension where it was measured,
    /// not turned about the other point (report #126). Without the length (an older dimension) a grid axis keeps the foot.
    /// </summary>
    static Vec2 OnLine(Vec2 a, Vec2 b, DimEndRef r, Vec2? hint)
    {
        var dir = (b - a).Length < 1e-9 ? new Vec2(1, 0) : (b - a).Normalized();
        var viaStart = a + dir * r.S;
        var foot = hint is { } h ? a + dir * Vec2.Dot(h - a, dir) : viaStart;
        // A line the length it was moved or turned as a whole: the point goes with it. Made longer or shorter: it stays where it was.
        if (r.S2 is { } s2) return Math.Abs((b - a).Length - (r.S + s2)) < 1e-6 ? viaStart : foot;
        return r.Kind == "grid" ? foot : viaStart;
    }

    // ------------------------------------------------------------ the string: its points, what each holds on, its texts

    /// <summary>A dimension's stored points, each with what it holds on (null: a free point), from <c>pts</c>/<c>refs</c> (or an older dimension's <c>a</c>, <c>b</c>, <c>refA</c>, <c>refB</c>).</summary>
    public static List<(Vec2 P, DimEndRef? Ref)> Stations(Entity dim) => Stations(dim.Attrs);

    public static List<(Vec2 P, DimEndRef? Ref)> Stations(JsonObject attrs)
    {
        var o = new List<(Vec2, DimEndRef?)>();
        if (attrs["pts"] is JsonArray pts)
        {
            var refs = attrs["refs"] as JsonArray;
            for (var i = 0; i < pts.Count; i++) o.Add((P(pts[i]), refs != null && i < refs.Count ? DimEndRef.From(refs[i]) : null));
            return o;
        }
        o.Add((P(attrs["a"]), DimEndRef.From(attrs["refA"])));
        o.Add((P(attrs["b"]), DimEndRef.From(attrs["refB"])));
        return o;
    }

    /// <summary>The value written over each segment instead of its measure (null: the measure): <c>texts</c>, or a one-segment dimension's <c>text</c>.</summary>
    public static List<string?> TextsOf(JsonObject attrs, int segments)
    {
        var o = new List<string?>();
        var texts = attrs["texts"] as JsonArray;
        for (var i = 0; i < segments; i++)
            o.Add(texts != null && i < texts.Count && texts[i] is JsonValue v && v.TryGetValue<string>(out var t) && t.Length > 0 ? t : null);
        if (texts == null && segments == 1 && (string?)attrs["text"] is { Length: > 0 } one) o[0] = one;
        return o;
    }

    /// <summary>A string set to show EQ (in-app report #321, Revit's equality display): <c>eq</c> true.</summary>
    public const string EqAttr = "eq";

    /// <summary>Two segments this near (m) are equal for EQ: half a millimetre, what a dimension rounds to.</summary>
    public const double EqTolerance = 5e-4;

    /// <summary>Whether a string is set to show EQ.</summary>
    public static bool IsEq(JsonObject attrs) => attrs[EqAttr] is JsonValue v && v.TryGetValue<bool>(out var b) && b;

    /// <summary>
    /// The texts a string is drawn with: its own (<see cref="TextsOf"/>), and on a string set to EQ whose segments are equal
    /// now (within <see cref="EqTolerance"/>, measured along <paramref name="u"/>), "EQ" over each segment that has no text of its
    /// own (in-app report #321). Worked out on every draw: once what it measures moves apart, the values come back.
    /// </summary>
    public static List<string?> ShownTexts(Entity dim, IReadOnlyList<Vec2> pts, Vec2 u)
    {
        var texts = TextsOf(dim.Attrs, pts.Count - 1);
        if (!IsEq(dim.Attrs) || pts.Count < 3 || !AreEqual(pts, u)) return texts;
        return texts.Select(t => (string?)(t ?? "EQ")).ToList();
    }

    /// <summary>Whether a string's segments, measured along <paramref name="u"/>, are all one length (and not none).</summary>
    public static bool AreEqual(IReadOnlyList<Vec2> pts, Vec2 u)
    {
        var lengths = Enumerable.Range(0, pts.Count - 1).Select(i => Math.Abs(Vec2.Dot(pts[i + 1] - pts[i], u))).ToList();
        return lengths.Count > 0 && lengths[0] > EqTolerance && lengths.All(l => Math.Abs(l - lengths[0]) <= EqTolerance);
    }

    /// <summary>
    /// A string made equal (in-app report #321, Revit's EQ): its first and last points stay, and what each point between them holds
    /// on moves along the string so that every segment is one length, the total over the count. An element held at two points
    /// moves once when both go the same way, else it is refused, as is one held by an end that stays or a point holding on
    /// nothing that would have to move. The stored points follow, as <see cref="Drive"/> keeps them.
    /// </summary>
    public static void Equalize(ICommandContext ctx, Entity dim, ViewDrawing d, string viewKind)
    {
        var stations = Stations(dim);
        if (stations.Count < 3) throw new CommandException("EQ needs a string of three points or more.");
        var (pts, orphan) = Points(ctx.Model, viewKind, dim, d);
        if (orphan) throw new CommandException("The dimension lost its element: free it first.");
        if (Along(dim, pts) is not { } u) throw new CommandException("The dimension measures nothing.");
        var n = pts.Count - 1;
        var (s0, sn) = (0.0, Vec2.Dot(pts[n] - pts[0], u));
        if (Math.Abs(sn) < EqTolerance) throw new CommandException("The dimension measures nothing.");
        var push = new Dictionary<string, (DimEndRef Ref, double By)>();
        var by = new double[pts.Count];
        for (var i = 1; i < n; i++)
        {
            by[i] = s0 + (sn - s0) * i / n - Vec2.Dot(pts[i] - pts[0], u);
            if (Math.Abs(by[i]) < 1e-9) continue;
            if (stations[i].Ref is not { } r) throw new CommandException("A point between the ends holds on nothing: there is nothing to move there.");
            var key = Key(r);
            if (stations[0].Ref is { } r0 && Key(r0) == key || stations[n].Ref is { } rn && Key(rn) == key)
                throw new CommandException("A point between the ends holds on the same element as an end, which stays.");
            if (push.TryGetValue(key, out var was) && Math.Abs(was.By - by[i]) > 1e-9)
                throw new CommandException("A point between the ends holds on an element held at another point too: it cannot move two ways.");
            push[key] = (r, by[i]);
        }
        // An element held at an interior point that does not move stays put: refuse when another of its points would move it.
        for (var i = 1; i < n; i++)
            if (stations[i].Ref is { } r && push.TryGetValue(Key(r), out var p) && Math.Abs(p.By - by[i]) > 1e-9)
                throw new CommandException("A point between the ends holds on an element held at another point too: it cannot move two ways.");
        foreach (var (r, b) in push.Values) Move(ctx, r, u * b);
        var next = stations.Select((s, i) => (s.Ref is { } r && push.ContainsKey(Key(r)) ? pts[i] + u * push[Key(r)].By : pts[i], s.Ref)).ToList();
        if (ctx.Model.Get(dim.Id) is { } now)
        {
            var attrs = now.CloneAttrs();
            Write(attrs, next);
            attrs[EqAttr] = true;
            ctx.Replace(now.With(attrs: attrs));
        }
    }

    /// <summary>
    /// A string's points and texts written into <paramref name="attrs"/> (<c>pts</c>,
    /// <c>refs</c> when any point holds on something, <c>texts</c> when any segment
    /// has its own); what older dimensions kept (<c>a</c>, <c>b</c>, <c>refA</c>,
    /// <c>refB</c>, <c>chain</c>, <c>chainIx</c>) goes. Texts not given stay as they are.
    /// </summary>
    public static void Write(JsonObject attrs, IReadOnlyList<(Vec2 P, DimEndRef? Ref)> stations, IReadOnlyList<string?>? texts = null)
    {
        foreach (var k in new[] { "a", "b", "refA", "refB", "chain", "chainIx" }) attrs.Remove(k);
        attrs["pts"] = new JsonArray(stations.Select(x => (JsonNode)J(x.P)).ToArray());
        if (stations.Any(x => x.Ref != null)) attrs["refs"] = new JsonArray(stations.Select(x => (JsonNode?)x.Ref?.ToJson()).ToArray());
        else attrs.Remove("refs");
        if (texts == null) return;
        if (texts.Count == 1) { attrs.Remove("texts"); if (texts[0] is { } t0) attrs["text"] = t0; else attrs.Remove("text"); return; }
        attrs.Remove("text");
        if (texts.Any(t => t != null)) attrs["texts"] = new JsonArray(texts.Select(t => t == null ? null : (JsonNode)JsonValue.Create(t)).ToArray());
        else attrs.Remove("texts");
    }

    /// <summary>
    /// How far each segment's value is moved from where the style puts it
    /// (<c>textAt</c>, plan metres, null: not moved), so close values can stand
    /// clear of one another; it moves with its segment.
    /// </summary>
    public static List<Vec2?> OffsetsOf(JsonObject attrs, int segments)
    {
        var a = attrs["textAt"] as JsonArray;
        return Enumerable.Range(0, segments).Select(i => a != null && i < a.Count && a[i] is JsonArray v && v.Count >= 2 ? P(v) : (Vec2?)null).ToList();
    }

    /// <summary>The segments' text offsets written into <paramref name="attrs"/> (none moved: the attribute goes).</summary>
    public static void WriteOffsets(JsonObject attrs, IReadOnlyList<Vec2?> offsets)
    {
        if (offsets.Any(o => o is { } v && v.Length > 1e-9)) attrs["textAt"] = new JsonArray(offsets.Select(o => o is { } v && v.Length > 1e-9 ? (JsonNode)new JsonArray(Math.Round(v.X, 6), Math.Round(v.Y, 6)) : null).ToArray());
        else attrs.Remove("textAt");
    }

    static JsonArray J(Vec2 p) => new(p.X, p.Y);

    /// <summary>A linear or aligned dimension (not one of <see cref="DimensionKinds"/>).</summary>
    public static bool IsLinear(Entity? e) => e is { Class: IfcClass.Annotation, PredefinedType: "DIMENSION" } && !DimensionKinds.IsKind(e);

    /// <summary>The string's points as drawn now (each on what it holds on), and whether any lost it.</summary>
    public static (List<Vec2> Pts, bool Orphan) Points(IModelView m, string viewKind, Entity dim, ViewDrawing d)
    {
        var orphan = false;
        var o = new List<Vec2>();
        foreach (var (p, r) in Stations(dim))
        {
            if (r == null) { o.Add(p); continue; }
            if (Resolve(m, viewKind, d, r, p) is { } q) o.Add(q);
            else { o.Add(p); orphan = true; }
        }
        return (o, orphan);
    }

    /// <summary>A dimension's first and last points as drawn now, and whether any point lost what it held on.</summary>
    public static (Vec2 A, Vec2 B, bool Orphan) Ends(IModelView m, string viewKind, Entity dim, ViewDrawing d)
    {
        var (pts, orphan) = Points(m, viewKind, dim, d);
        return (pts[0], pts[^1], orphan);
    }

    /// <summary>The direction a dimension measures along: its own <c>dir</c> (linear), else from end to end (aligned).</summary>
    public static Vec2? Along(Entity dim, Vec2 a, Vec2 b) => Along(dim.Attrs, a, b);

    public static Vec2? Along(JsonObject attrs, Vec2 a, Vec2 b)
    {
        if (attrs["dir"] is JsonArray && P(attrs["dir"]) is var d && d.Length > 1e-9) return d.Normalized();
        return (b - a).Length < 1e-9 ? null : (b - a).Normalized();
    }

    /// <summary>A string's direction: its <c>dir</c>, else from its first point to its last.</summary>
    public static Vec2? Along(Entity dim, IReadOnlyList<Vec2> pts) => Along(dim.Attrs, pts[0], pts[^1]);

    /// <summary>What a dimension measures: the distance along its direction.</summary>
    public static double Value(Entity dim, Vec2 a, Vec2 b) => Along(dim, a, b) is { } u ? Math.Abs(Vec2.Dot(b - a, u)) : 0;

    /// <summary>What each segment of a string measures, along the string's direction.</summary>
    public static List<double> Values(Entity dim, IReadOnlyList<Vec2> pts) =>
        Along(dim, pts) is { } u ? Enumerable.Range(0, pts.Count - 1).Select(i => Math.Abs(Vec2.Dot(pts[i + 1] - pts[i], u))).ToList() : Enumerable.Repeat(0.0, pts.Count - 1).ToList();

    /// <summary>How a string lies: its direction, the square to it, and each point carried square onto the dimension line through <c>at</c> (with how far it went).</summary>
    public sealed record Layout(Vec2 U, Vec2 N, List<Vec2> Line, List<double> Off);

    public static Layout? Lay(Entity dim, IReadOnlyList<Vec2> pts)
    {
        if (Along(dim, pts) is not { } u) return null;
        var n = u.Perp;
        var at = P(dim.Attrs["at"]);
        var off = pts.Select(p => Vec2.Dot(at - p, n)).ToList();
        return new Layout(u, n, pts.Select((p, i) => p + n * off[i]).ToList(), off);
    }

    /// <summary>The segment of a string nearest <paramref name="at"/> (on its dimension line).</summary>
    public static int SegmentAt(Layout lay, Vec2 at)
    {
        var (best, bd) = (0, double.PositiveInfinity);
        for (var i = 0; i + 1 < lay.Line.Count; i++)
        {
            var dist = Foot(at, lay.Line[i], lay.Line[i + 1]).Dist;
            if (dist < bd) (best, bd) = (i, dist);
        }
        return best;
    }

    public static IEnumerable<ViewMark> Marks(ViewContext c)
    {
        // The walls' openings, read once a drawing when a dimension asks for their heights.
        List<WallOpening>? openings = null;
        // Every string as drawn now; what stays where its style puts it goes into the view's room first, so the values
        // that must move keep clear of every dimension of the view, those drawn after them too (forum topic 78).
        var strings = new List<(Entity Dim, List<Vec2> Pts, bool Orphan, Layout Lay)>();
        foreach (var dim in c.Model.OfClass(IfcClass.Annotation).Where(x => x.PredefinedType == "DIMENSION" && x.Str("viewId") == c.View.Id && !DimensionKinds.IsKind(x)))
        {
            var (pts, orphan) = Points(c.Model, c.Kind, dim, c.Drawing);
            if (pts.Count < 2 || Lay(dim, pts) is not { } lay) continue;
            strings.Add((dim, pts, orphan, lay));
        }
        var room = new TextRoom();
        foreach (var s in strings)
            Obstacles(c, s.Dim.Id, s.Pts, s.Lay, ParamsOf(s.Dim), ShownTexts(s.Dim, s.Pts, s.Lay.U), OffsetsOf(s.Dim.Attrs, s.Pts.Count - 1), room, ref openings, DimensionSegments.Of(s.Dim.Attrs, s.Pts.Count - 1));
        foreach (var s in strings)
            if (Draw(c, s.Dim.Id, s.Pts, s.Lay, ParamsOf(s.Dim), ShownTexts(s.Dim, s.Pts, s.Lay.U), OffsetsOf(s.Dim.Attrs, s.Pts.Count - 1), s.Orphan, ref openings, room, DimensionSegments.Of(s.Dim.Attrs, s.Pts.Count - 1)) is { } mk) yield return mk;
    }

    /// <summary>One segment's value as its style places it: the text, its angle, its place and baseline, its opening's height rows.</summary>
    sealed record SegValue(string Text, double Readable, Vec2 Up, Vec2 Su, Vec2 Mid, Vec2 At, string Baseline, List<string>? Rows, double RowsTop, bool Raised = false)
    {
        /// <summary>A text of this value's (the value, a row) as wide as it is drawn: its raised millimetres smaller (forum topic 625).</summary>
        public double Width(string s, TextStyle text) => Raised ? RaisedDigits.Width(s, text.Height, null, text.Bold) : BuildupText.Measure(s, text.Height, text.Bold);
    }

    /// <summary>
    /// Each segment's value (null: a segment of no length, or one left out of the drawing) as the style puts it, before anything
    /// is moved: the measure, the segment's text instead, or its text with the measure in it (forum topic 415).
    /// </summary>
    static List<SegValue?> SegValues(ViewContext c, IReadOnlyList<Vec2> pts, Layout lay, DimStyle style, TextStyle text, IReadOnlyList<string?> texts, ref List<WallOpening>? openings, IReadOnlyList<SegLook?>? looks = null)
    {
        var (u, line) = (lay.U, lay.Line);
        var mm = c.Mm;
        var o = new List<SegValue?>();
        for (var i = 0; i + 1 < pts.Count; i++)
        {
            if (Math.Abs(Vec2.Dot(line[i + 1] - line[i], u)) < 1e-6 || looks?[i]?.Hide == true) { o.Add(null); continue; }
            var (qa, qb) = (line[i], line[i + 1]);
            var su = Vec2.Dot(qb - qa, u) >= 0 ? u : -u;
            var value = DimensionSegments.Shown(texts[i], Standards.FormatDimension(Math.Abs(Vec2.Dot(qb - qa, u)), style));
            var angle = Math.Atan2(su.Y, su.X) * 180 / Math.PI;
            var readable = Standards.ReadableUpDeg(angle);
            var up = new Vec2(-Math.Sin(readable * Math.PI / 180), Math.Cos(readable * Math.PI / 180));
            var mid = (qa + qb) * 0.5;
            var (tat, baseline) = style.Placement switch
            {
                "centered" => (mid, "middle"),
                "below" => (mid - up * (style.TextGap * mm + text.Height * mm), "bottom"),
                _ => (mid + up * (style.TextGap * mm), "bottom"),
            };
            List<string>? rows = null;
            double top = 0;
            // A segment across a door, a window or a bare opening: its height under the line (decision 338), read from the model
            // whatever its width says, its own text too (GitHub #375: a width typed over its measure kept no height).
            if (style.OpeningHeight != "off" && OpeningHeights.Spanned(c, openings ??= OpeningHeights.Of(c), pts[i], pts[i + 1], u) is { } opening)
            {
                var h = text.Height * mm;
                top = style.Placement switch { "centered" => h * 0.5 + style.TextGap * mm, "below" => style.TextGap * mm + h * OpeningHeights.Pitch, _ => style.TextGap * mm };
                rows = OpeningHeights.Rows(opening, style);
            }
            o.Add(new SegValue(value, readable, up, su, mid, tat, baseline, rows, top, style.RaisesMillimetres));
        }
        return o;
    }

    /// <summary>The segments' values as the placement reads them: where each stands, how wide, whether it fits, whether the user moved it.</summary>
    static List<DimensionTextPlacement.Seg> Segs(IReadOnlyList<SegValue?> values, Layout lay, TextStyle text, IReadOnlyList<Vec2?> moved, double mm)
    {
        var h = text.Height * mm;
        var o = new List<DimensionTextPlacement.Seg>();
        for (var i = 0; i < values.Count; i++)
        {
            if (values[i] is not { } v) continue;
            var r = new Vec2(v.Up.Y, -v.Up.X);
            var w = v.Width(v.Text, text) * mm;
            var length = (lay.Line[i + 1] - lay.Line[i]).Length;
            var centre = v.Baseline == "middle" ? v.At : v.At + v.Up * (h / 2);
            o.Add(new(i, v.Mid, length, r, v.Up, centre, w, h, DimensionTextPlacement.Fits(w, length, mm), moved[i] != null));
        }
        return o;
    }

    /// <summary>A string's opening-height rows' rectangles (each row as wide as its text), under the value moved by <paramref name="by"/>.</summary>
    static IEnumerable<TextRoom.Box> RowBoxes(string owner, SegValue v, TextStyle text, double mm, Vec2 by)
    {
        if (v.Rows == null) yield break;
        var h = text.Height * mm;
        var r = new Vec2(v.Up.Y, -v.Up.X);
        for (var k = 0; k < v.Rows.Count; k++)
        {
            var at = v.Mid - v.Up * (v.RowsTop + h + k * h * OpeningHeights.Pitch) + by;
            yield return new TextRoom.Box(owner, TextRoom.Kind.Text, at + v.Up * (h / 2), r, v.Up, v.Width(v.Rows[k], text) * mm / 2, h / 2);
        }
    }

    /// <summary>
    /// Where the leader of a value moved by hand by <paramref name="by"/> (standing at <paramref name="at"/>) ends: its box and
    /// its opening-height rows, a gap short of them (forum topic 227); null when its segment's middle lies within them.
    /// </summary>
    static Vec2? LeaderEnd(string owner, SegValue v, string value, Vec2 at, TextStyle text, double mm, Vec2 by)
    {
        var h = text.Height * mm;
        var r = new Vec2(v.Up.Y, -v.Up.X);
        var centre = v.Baseline == "middle" ? at : at + v.Up * (h / 2);
        var boxes = new List<TextRoom.Box> { new(owner, TextRoom.Kind.Text, centre, r, v.Up, v.Width(value, text) * mm / 2, h / 2) };
        boxes.AddRange(RowBoxes(owner, v, text, mm, by));
        return DimensionTextPlacement.LeaderEnd(boxes, v.Mid, DimensionTextPlacement.LeaderGap * mm);
    }

    /// <summary>
    /// What a string puts in the view's <paramref name="room"/> before any value moves: its dimension line, its extension
    /// lines, the values that stay where they are (they fit, or were moved by hand) and its opening heights.
    /// </summary>
    public static void Obstacles(ViewContext c, string owner, IReadOnlyList<Vec2> pts, Layout lay, JsonObject styleParams, IReadOnlyList<string?>? texts, IReadOnlyList<Vec2?>? moved, TextRoom room, ref List<WallOpening>? openings, IReadOnlyList<SegLook?>? looks = null)
    {
        var (u, n, line, offs) = (lay.U, lay.N, lay.Line, lay.Off);
        texts ??= Enumerable.Repeat<string?>(null, pts.Count - 1).ToList();
        moved ??= Enumerable.Repeat<Vec2?>(null, pts.Count - 1).ToList();
        var style = Standards.ResolveDim(c.Book, styleParams);
        var text = Standards.ResolveText(c.Book, styleParams);
        var mm = c.Mm;
        var ts = line.Select(q => Vec2.Dot(q - line[0], u)).ToList();
        room.Boxes.Add(TextRoom.Box.Segment(owner, TextRoom.Kind.Line, line[0] + u * ts.Min(), line[0] + u * ts.Max()));
        for (var i = 0; i < pts.Count; i++)
        {
            if (style.SuppressesExtension(i, pts.Count) || !Needed(looks, i, pts.Count)) continue;
            var side = offs[i] >= 0 ? 1 : -1;
            if (style.Extension(pts[i], line[i], n * side, Math.Abs(offs[i]), mm) is { } ext)
                room.Boxes.Add(TextRoom.Box.Segment(owner, TextRoom.Kind.Extension, ext.A, ext.B));
        }
        var values = SegValues(c, pts, lay, style, text, texts, ref openings, looks);
        foreach (var s in Segs(values, lay, text, moved, mm))
        {
            if (s.Fits || s.Moved || !style.PlacesTexts) room.Boxes.Add(DimensionTextPlacement.Box(owner, s, moved[s.Index] ?? default));
            room.Boxes.AddRange(RowBoxes(owner, values[s.Index]!, text, mm, moved[s.Index] ?? default));
        }
    }

    /// <summary>
    /// A string of dimensions drawn: its line through <paramref name="lay"/>'s points, the extension lines, ticks (or dots, arrows)
    /// and values in the style <paramref name="styleParams"/> names (the drafting standards' otherwise), each value the user's
    /// text when given and moved by its offset; null when every segment has no length. What a dimension of the user's draws, and
    /// what a part's derived dimensions draw (decision 581), so both look alike. Values that do not fit move clear of
    /// <paramref name="room"/> (the view's, filled by <see cref="Obstacles"/> for every string first), else of the string's own.
    /// </summary>
    public static ViewMark? Draw(ViewContext c, string owner, IReadOnlyList<Vec2> pts, Layout lay, JsonObject styleParams, IReadOnlyList<string?>? texts, IReadOnlyList<Vec2?>? moved, bool orphan, ref List<WallOpening>? openings, TextRoom? room = null, IReadOnlyList<SegLook?>? looks = null)
    {
        var (u, n, line, offs) = (lay.U, lay.N, lay.Line, lay.Off);
        var values = Enumerable.Range(0, pts.Count - 1).Select(i => Math.Abs(Vec2.Dot(line[i + 1] - line[i], u))).ToList();
        if (values.All(v => v < 1e-6)) return null;
        looks ??= Enumerable.Repeat<SegLook?>(null, pts.Count - 1).ToList();
        texts ??= Enumerable.Repeat<string?>(null, pts.Count - 1).ToList();
        moved ??= Enumerable.Repeat<Vec2?>(null, pts.Count - 1).ToList();
        var style = Standards.ResolveDim(c.Book, styleParams);
        var text = Standards.ResolveText(c.Book, styleParams);
        var textAt = new JsonArray();
        var color = orphan ? "#c0392b" : style.Color ?? "#000000";
        // The dimension line's and the extension lines' own pens, colours and line types (issue #66); unset: as the style's colour, 0.13 mm, continuous.
        var lineColor = orphan ? color : style.DimLineColor ?? color;
        var extColor = orphan ? color : style.ExtColor ?? color;
        // The values' own colour (forum topic 173): the dimension's, else its style's text colour, else its text style's, else the style's.
        var textColor = orphan ? color : Standards.DimTextColor(styleParams, style, text) ?? color;
        var (lineW, extW) = (style.DimLineWeightOr(Pens.Default.Hatch), style.ExtWeightOr(Pens.Default.Hatch));
        var (lineDash, extDash) = (Standards.DashOf(c.Book, style.DimLineType), Standards.DashOf(c.Book, style.ExtLineType));
        var mm = c.Mm;
        var mk = new ViewMark(owner);
        // The values as the style places them (in the style's unit, or the text written over it, reading left to right or
        // bottom to top, above, on or below the line), then those that do not fit moved clear (forum topic 78): of the
        // view's other dimensions when the view's room is given, else of this string's own.
        var vals = SegValues(c, pts, lay, style, text, texts, ref openings, looks);
        var auto = new Dictionary<int, Vec2>();
        var segs = style.PlacesTexts ? Segs(vals, lay, text, moved, mm) : [];
        if (segs.Any(x => !x.Fits && !x.Moved))
        {
            if (room == null) { room = new TextRoom(); Obstacles(c, owner, pts, lay, styleParams, texts, moved, room, ref openings, looks); }
            auto = DimensionTextPlacement.Place(owner, segs, room, style.Placement, style.TextGap * mm, mm);
        }
        // One dimension line, from the first point to the last as they lie along it, broken around each value that stands on it
        // (a style that centres them: forum topic 400), so the line never runs through the digits, on screen, sheets and the PDF alike.
        var ts = line.Select(q => Vec2.Dot(q - line[0], u)).ToList();
        // A segment left out, or a half of its line left out (forum topic 415): a gap in the dimension line there.
        foreach (var (from, to) in LinePieces(ts.Min(), ts.Max(), OnLineGaps(line[0], u, n, vals, values, moved, auto, text, style, mm).Concat(LookGaps(ts, looks))))
            mk.Line(line[0] + u * from, line[0] + u * to, "DIMENSION", lineW, lineColor, lineDash);
        // Each point once: its extension line (a gap from the measured point, or a fixed length back from the dimension line;
        // past it by the overshoot; none where the style or the dimension leaves it out, nor where every segment at the point
        // is left out), its tick or dot (none where no segment at the point draws its line to it).
        for (var i = 0; i < pts.Count; i++)
        {
            var (p, q, off) = (pts[i], line[i], offs[i]);
            var side = off >= 0 ? 1 : -1;
            if (!style.SuppressesExtension(i, pts.Count) && Needed(looks, i, pts.Count) && style.Extension(p, q, n * side, Math.Abs(off), mm) is { } ext) mk.Line(ext.A, ext.B, "DIMENSION", extW, extColor, extDash);
            var lineHere = (i > 0 && !(looks[i - 1]?.HidesHalf(false) ?? false)) || (i < pts.Count - 1 && !(looks[i]?.HidesHalf(true) ?? false));
            if (style.Arrow != "arrow" && lineHere) DimArrow.Draw(mk, style, mm, q, u, n, lineW, lineColor);
        }
        var autoAt = new JsonArray();
        // Each segment's value and where it stands, for DXF's DIMENSION (decision 1522).
        var dimTexts = new (Vec2 At, string Text)?[pts.Count - 1];
        for (var i = 0; i + 1 < pts.Count; i++)
        {
            if (values[i] < 1e-6 || vals[i] is not { } v) { textAt.Add((JsonNode?)null); autoAt.Add((JsonNode?)null); continue; }
            var (qa, qb) = (line[i], line[i + 1]);
            var su = v.Su;
            // Arrows: each segment's, at both its ends, pointing in; outside its extension lines (a short piece of line beyond
            // each) when the segment says so, or the style's arrow fit is automatic and its value or arrows do not fit (forum
            // topic 415). None at a half of line left out.
            if (style.Arrow == "arrow")
            {
                var s = style.ArrowSize * mm;
                var outside = DimensionSegments.ArrowsOutside(looks[i], style.ArrowFit, values[i], s, v.Width(v.Text, text) * mm, mm);
                foreach (var (q, inward, first) in new[] { (qa, su, true), (qb, -su, false) })
                {
                    if (looks[i]?.HidesHalf(first) == true) continue;
                    if (!outside) { DimArrow.Draw(mk, style, mm, q, inward, n, lineW, lineColor); continue; }
                    DimArrow.Draw(mk, style, mm, q, -inward, n, lineW, lineColor);
                    mk.Line(q, q - inward * (2 * s), "DIMENSION", lineW, lineColor, lineDash);
                }
            }
            var (value, readable, up, mid, tat, baseline) = (v.Text, v.Readable, v.Up, v.Mid, v.At, v.Baseline);
            // Moved by hand (close values kept clear of one another): a leader back to its segment once it stands off it.
            if (moved[i] is { } by)
            {
                tat += by;
                var h = text.Height * mm;
                var across = Vec2.Dot(by, up);
                var along = Math.Abs(Vec2.Dot(by, su)) - (qb - qa).Length / 2;
                // It ends at the value's box (with its opening-height rows, which move with it) a small gap short of it,
                // never across the digits (forum topic 227).
                if ((across < -h * 0.5 || across > h * 1.5 || along > 0) && LeaderEnd(owner, v, value, tat, text, mm, by) is { } foot)
                    mk.Line(mid, foot, "DIMENSION", Pens.Default.Hatch, color);
            }
            // Moved by the placement: a leader from its segment's middle to the value's nearest point once it stands further than the style's distance.
            else if (auto.TryGetValue(i, out var placed))
            {
                tat += placed;
                if (placed.Length > (style.TextLeader ?? Standards.DefaultTextLeader) * mm + 1e-9)
                {
                    var seg = segs.First(x => x.Index == i);
                    if (DimensionTextPlacement.LeaderEnd([DimensionTextPlacement.Box(owner, seg, placed)], mid, DimensionTextPlacement.LeaderGap * mm) is { } end)
                        mk.Line(mid, end, "DIMENSION", Pens.Default.Hatch, color);
                }
            }
            // Its raised millimetres (forum topic 625) as smaller digits lifted, each a text of the segment's.
            void Put(PenText t) { foreach (var piece in v.Raised ? RaisedDigits.Pieces(t, mm) : [t]) mk.Text(piece, textColor); }
            Put(new PenText(tat, value, text.Height, readable, "middle", baseline, text.Bold, text.Font, text.Italic) { Dimension = $"{owner}#{i}" });
            dimTexts[i] = (tat, value);
            textAt.Add((JsonNode)J(tat));
            autoAt.Add(auto.TryGetValue(i, out var a) ? (JsonNode)J(a) : null);
            // A segment across a door, a window or a bare opening: its height under the line (decision 338), moved with the value
            // by hand; a value moved by the placement leaves it where it is.
            if (v.Rows is { } rows)
            {
                var h = text.Height * mm;
                for (var k = 0; k < rows.Count; k++)
                    Put(new PenText(mid - up * (v.RowsTop + h + k * h * OpeningHeights.Pitch) + (moved[i] ?? default), rows[k], text.Height, readable, "middle", "bottom", text.Bold, text.Font, text.Italic) { Dimension = $"{owner}#{i}" });
            }
        }
        DxfSegments(mk, owner, pts, line, u, ts, dimTexts, mm, style.RaisesMillimetres);
        mk.Snaps.AddRange(line);
        // For the grips: the points as drawn now, and where each lands on the dimension line.
        mk.Data = new JsonObject
        {
            ["points"] = new JsonArray(pts.Select(p => (JsonNode)J(p)).ToArray()),
            ["line"] = new JsonArray(line.Select(p => (JsonNode)J(p)).ToArray()),
            // Where each segment's value stands (null: a segment of no length draws none), for its grip.
            ["texts"] = textAt,
        };
        // How far the placement moved each value (null: not moved), so a value's grip dragged moves it from where it is shown.
        if (auto.Count > 0) mk.Data["textAuto"] = autoAt;
        return mk;
    }

    /// <summary>
    /// The dimension's segments for DXF (forum topic 361, decision 1522): each one with a value a <see cref="PenDimension"/> (its two
    /// points, the dimension line at the second, the direction it measures along, its value), and each stroke of the mark given to
    /// one segment: a stroke at a station (its extension line, its tick) to the segment starting there (the last station's to the
    /// last segment), any other (a piece of the dimension line, a leader) to the segment whose span along the line holds its middle.
    /// </summary>
    static void DxfSegments(ViewMark mk, string owner, IReadOnlyList<Vec2> pts, IReadOnlyList<Vec2> line, Vec2 u, IReadOnlyList<double> ts, (Vec2 At, string Text)?[] texts, double mm, bool raised = false)
    {
        var n = pts.Count - 1;
        if (n < 1) return;
        var strokes = Enumerable.Range(0, n).Select(_ => new List<(Vec2, Vec2)>()).ToArray();
        int? Valued(int i)
        {
            for (var d = 0; d < n; d++)
                foreach (var k in new[] { i - d, i + d })
                    if (k >= 0 && k < n && texts[k] != null) return k;
            return null;
        }
        foreach (var (a, b, _, _, _, _) in mk.Lines)
        {
            var t = Vec2.Dot((a + b) * 0.5 - line[0], u);
            int? seg = null;
            var near = Enumerable.Range(0, pts.Count).MinBy(j => Math.Abs(ts[j] - t));
            if (Math.Abs(ts[near] - t) < 3 * mm) seg = Valued(Math.Min(near, n - 1));
            else
                for (var i = 0; i < n && seg == null; i++)
                    if (t >= Math.Min(ts[i], ts[i + 1]) - 1e-9 && t <= Math.Max(ts[i], ts[i + 1]) + 1e-9) seg = Valued(i);
            if (seg is { } sg) strokes[sg].Add((a, b));
        }
        for (var i = 0; i < n; i++)
            if (texts[i] is { } tx)
                mk.Dimensions.Add(new PenDimension($"{owner}#{i}", pts[i], pts[i + 1], line[i + 1], u, tx.At, tx.Text, strokes[i]) { Raised = raised });
    }

    /// <summary>
    /// Where along the dimension line (metres from <paramref name="o"/> along <paramref name="u"/>) the values standing on it lie,
    /// each widened by the style's text gap on either side (forum topic 400): those centred on the line and still on it once moved.
    /// </summary>
    static List<(double From, double To)> OnLineGaps(Vec2 o, Vec2 u, Vec2 n, IReadOnlyList<SegValue?> vals, IReadOnlyList<double> values,
        IReadOnlyList<Vec2?> moved, IReadOnlyDictionary<int, Vec2> auto, TextStyle text, DimStyle style, double mm)
    {
        var gaps = new List<(double, double)>();
        var h = text.Height * mm;
        for (var i = 0; i < vals.Count; i++)
        {
            if (vals[i] is not { Baseline: "middle" } v || values[i] < 1e-6) continue;
            var at = v.At + (moved[i] ?? (auto.TryGetValue(i, out var a) ? a : default));
            // Moved off the line (by hand or by the placement): the line runs whole under it.
            if (Math.Abs(Vec2.Dot(at - o, n)) > h / 2) continue;
            var half = v.Width(v.Text, text) * mm / 2 + style.TextGap * mm;
            var t = Vec2.Dot(at - o, u);
            gaps.Add((t - half, t + half));
        }
        return gaps;
    }

    /// <summary>
    /// Where along the dimension line (as <paramref name="ts"/>, each point's place along it) the segments' looks leave the
    /// line out (forum topic 415): a segment left out, its whole span; a half of its line left out, from its point to its middle.
    /// </summary>
    static IEnumerable<(double From, double To)> LookGaps(IReadOnlyList<double> ts, IReadOnlyList<SegLook?> looks)
    {
        for (var i = 0; i + 1 < ts.Count && i < looks.Count; i++)
        {
            if (looks[i] is not { } l) continue;
            var (a, b) = (ts[i], ts[i + 1]);
            var mid = (a + b) / 2;
            if (l.HidesHalf(true) && l.HidesHalf(false)) yield return (Math.Min(a, b), Math.Max(a, b));
            else if (l.HidesHalf(true)) yield return (Math.Min(a, mid), Math.Max(a, mid));
            else if (l.HidesHalf(false)) yield return (Math.Min(mid, b), Math.Max(mid, b));
        }
    }

    /// <summary>Whether point <paramref name="i"/> of a string of <paramref name="count"/> needs its extension line: a segment at it is drawn.</summary>
    static bool Needed(IReadOnlyList<SegLook?>? looks, int i, int count) =>
        looks == null || (i > 0 && looks[i - 1]?.Hide != true) || (i < count - 1 && looks[i]?.Hide != true);

    /// <summary>The stretch from <paramref name="lo"/> to <paramref name="hi"/> less the gaps, in order; pieces shorter than a micron dropped.</summary>
    public static List<(double From, double To)> LinePieces(double lo, double hi, IEnumerable<(double From, double To)> gaps)
    {
        var o = new List<(double, double)>();
        var at = lo;
        foreach (var (g0, g1) in gaps.OrderBy(g => g.From))
        {
            if (g0 > at + 1e-6) o.Add((at, Math.Min(g0, hi)));
            at = Math.Max(at, g1);
            if (at >= hi) break;
        }
        if (hi > at + 1e-6) o.Add((at, hi));
        return o;
    }

    /// <summary>The style params an annotation names (its styles and o.* overrides).</summary>
    public static JsonObject ParamsOf(Entity e)
    {
        var p = new JsonObject();
        foreach (var k in new[] { "textStyle", "dimStyle" }) if (e.Str(k) is { } v) p[k] = v;
        if (e.Attrs["overrides"] is JsonObject o) foreach (var (k, v) in o) p["o." + k] = v?.DeepClone();
        // Its own text height (paper mm, decision 271) over the style's.
        if (e.NumOrNull("textHeight") is { } h) p["o.height"] = h;
        // A leader note's own end (forum topic 560, decision 3870) over its text style's.
        if (Standards.LeaderEndOf(e.Attrs["leaderEnd"]) is { } end) p["o.leaderEnd"] = end;
        // Its own extension lines left out (issue #66: first, second, both, or none of them whatever its style says) over the style's.
        if (e.Str("extSuppress") is { } sup && Standards.ExtSuppressChoices.Contains(sup)) p["o.extSuppress"] = sup;
        return p;
    }

    static string Key(DimEndRef r) => r.Kind switch { "grid" => $"{r.Element}:{r.Tag}", "vertex" => $"{r.Element}#{(int)r.S}", _ => r.Element };

    /// <summary>
    /// The ids a selection holds an end's element by (forum topic 404, decision 4947): the element, a grid axis as the grid and
    /// as its axis (<c>grid#tag</c>), an opening as itself and the door or window filling it.
    /// </summary>
    public static List<string> EndIds(IModelView m, DimEndRef r)
    {
        var ids = new List<string> { r.Element };
        if (r.Kind == "grid") { ids.Add($"{r.Element}#{r.Tag}"); return ids; }
        if (r.Kind == "vertex") return ids;
        if (OpeningOf(m, r.Element) is { } o)
        {
            if (!ids.Contains(o.Id)) ids.Add(o.Id);
            foreach (var fill in m.RelatedOf(o.Id, IfcClass.RelFillsElement)) if (!ids.Contains(fill.Id)) ids.Add(fill.Id);
        }
        return ids;
    }

    /// <summary>What an end shows the user as: a door or window rather than its opening, a grid's axis by its tag.</summary>
    public static (string Id, string Name) Shown(IModelView m, DimEndRef r)
    {
        if (r.Kind == "grid") return ($"{r.Element}#{r.Tag}", $"Axis {r.Tag}");
        var ids = EndIds(m, r);
        var e = ids.Select(m.Get).OfType<Entity>().LastOrDefault(x => x.Class != IfcClass.OpeningElement) ?? m.Get(r.Element);
        return (e?.Id ?? r.Element, e?.Name ?? r.Element);
    }

    /// <summary>
    /// Who moves when a segment is driven (forum topic 404, decision 4947): with <paramref name="mover"/> (the element selected),
    /// that end alone, the other staying (<c>Sign</c> −1: the first end moves); without, as before: the second end's element and
    /// every later one held, else the first alone. <c>Refused</c> says why it cannot, before any value is typed.
    /// </summary>
    public sealed record DrivePlan(List<DimEndRef> Movers, int Sign, DimEndRef? Stays, string? Refused);

    public static DrivePlan PlanDrive(IModelView m, IReadOnlyList<(Vec2 P, DimEndRef? Ref)> stations, int segment, string? mover)
    {
        if (segment < 0 || segment + 1 >= stations.Count) return new([], 1, null, "The dimension has no such segment.");
        var refA = stations[segment].Ref;
        var refB = stations[segment + 1].Ref;
        if (mover == null)
        {
            if (refB != null)
            {
                var later = stations.Skip(segment + 1).Select(s => s.Ref).OfType<DimEndRef>().ToList();
                var same = refA != null && later.Any(r => Key(r) == Key(refA));
                return new(later, 1, refA, same ? "Both ends hold on the same element: it cannot move against itself." : null);
            }
            if (refA != null) return new([refA], -1, null, null);
            return new([], 1, null, "Neither end holds on an element: there is nothing to move.");
        }
        var name = m.Get(mover)?.Name ?? mover;
        var onA = refA != null && EndIds(m, refA).Contains(mover);
        var onB = refB != null && EndIds(m, refB).Contains(mover);
        if (onA && onB) return new([], 1, null, $"Both ends of this segment hold on „{name}”: it cannot move against itself.");
        if (!onA && !onB) return new([], 1, null, $"„{name}” is at neither end of this segment: select what one of its ends holds on, or nothing to drive it as before.");
        var r = onB ? refB! : refA!;
        var stays = onB ? refA : refB;
        foreach (var e in EndIds(m, r).Select(m.Get).OfType<Entity>())
        {
            if (Pins.Is(e)) return new([], 1, null, Pins.Message(e));
            if (e.Str(Links.Key) != null) return new([], 1, null, $"„{e.Name}” belongs to a link: it is not moved from this project.");
            if (Groups.Of(m, e.Id) is { } g) return new([], 1, null, $"„{e.Name}” is in the group „{g.Name}”: it moves with its group; ungroup it to move it alone.");
        }
        return new([r], onB ? 1 : -1, stays, null);
    }

    /// <summary>
    /// A string's segment driven to <paramref name="value"/>: what its second
    /// point holds on moves along the string, and so does what every later
    /// point holds on, so the other segments keep theirs (when the second point
    /// is free, what the first holds on moves instead, alone). With
    /// <paramref name="mover"/> (the element selected: forum topic 404, decision
    /// 4947), only the end that holds on it moves, the other staying; refused
    /// when it is at neither end or both, pinned, linked or grouped, or when a
    /// point would cross its neighbour. The stored points follow: those that
    /// moved are kept where they went.
    /// </summary>
    public static void Drive(ICommandContext ctx, Entity dim, ViewDrawing d, string viewKind, double value, int segment = 0, string? mover = null)
    {
        var m = ctx.Model;
        var stations = Stations(dim);
        if (segment < 0 || segment + 1 >= stations.Count) throw new CommandException("The dimension has no such segment.");
        var (pts, orphan) = Points(m, viewKind, dim, d);
        if (orphan) throw new CommandException("The dimension lost its element: free it first.");
        if (Along(dim, pts) is not { } u) throw new CommandException("The dimension measures nothing.");
        var plan = PlanDrive(m, stations, segment, mover);
        if (plan.Refused != null) throw new CommandException(plan.Refused);
        var signed = Vec2.Dot(pts[segment + 1] - pts[segment], u);
        var delta = value - Math.Abs(signed);
        if (Math.Abs(delta) < 1e-9) return;
        var dir = u * Math.Sign(signed == 0 ? 1 : signed);
        var push = dir * (delta * plan.Sign);
        var keys = plan.Movers.Select(Key).ToHashSet();
        // A point goes with what it holds on, an opening's with its wall too.
        bool Goes(DimEndRef? r) => r != null && (keys.Contains(Key(r)) || (r.Kind == "opening" && HostOf(m, r.Element) is { } host && keys.Contains(host.Id)));
        var next = stations.Select((s, i) => (P: Goes(s.Ref) ? pts[i] + push : pts[i], s.Ref)).ToList();
        // No point may pass its neighbour: the string keeps its order.
        for (var i = 0; i + 1 < pts.Count; i++)
        {
            var was = Vec2.Dot(pts[i + 1] - pts[i], u);
            var now = Vec2.Dot(next[i + 1].P - next[i].P, u);
            if (Math.Abs(was) > 1e-9 && (Math.Sign(now) != Math.Sign(was) || Math.Abs(now) < 1e-6))
                throw new CommandException($"That would make segment {i + 1} cross its neighbour: „{Shown(m, plan.Movers[0]).Name}” would pass the next point of the string.");
        }
        foreach (var r in plan.Movers.GroupBy(Key).Select(g => g.First())) Move(ctx, r, push);
        // The stored points as drawn now, those whose element moved where they went: they stay true for the grips.
        if (ctx.Model.Get(dim.Id) is { } now2)
        {
            var attrs = now2.CloneAttrs();
            Write(attrs, next.Select(x => (x.P, x.Ref)).ToList());
            ctx.Replace(now2.With(attrs: attrs));
        }
    }

    static void Move(ICommandContext ctx, DimEndRef r, Vec2 by)
    {
        if (r.Kind == "grid")
        {
            var grid = ctx.Model.Get(r.Element)!;
            var attrs = grid.CloneAttrs();
            foreach (var ax in (attrs["axes"] as JsonArray)?.OfType<JsonObject>() ?? [])
                if ((string?)ax["tag"] == r.Tag) { ax["a"] = new JsonArray(P(ax["a"]).X + by.X, P(ax["a"]).Y + by.Y); ax["b"] = new JsonArray(P(ax["b"]).X + by.X, P(ax["b"]).Y + by.Y); }
            ctx.Replace(grid.With(attrs: attrs));
            return;
        }
        if (r.Kind == "vertex")
        {
            // A drafted shape's point: that point alone moves (a line made longer), the shape's other points stay.
            var draft = ctx.Model.Get(r.Element);
            var pts = VerticesOf(draft)?.ToList() ?? throw new CommandException("The dimension's line is gone.");
            var i = (int)r.S;
            if (i < 0 || i >= pts.Count) throw new CommandException("The dimension's point is no longer on its line.");
            pts[i] += by;
            Cad.Drafts.Set(ctx, draft!, Cad.Drafts.ShapeOf(draft!) is Cad.Line ? new Cad.Line(pts[0], pts[1]) : new Cad.Polyline(pts, ((Cad.Polyline)Cad.Drafts.ShapeOf(draft!)!).Closed));
            return;
        }
        // An opening, a door or a window slides along its wall (the wall stays: forum topic 404, decision 4947).
        if (r.Kind == "opening" || (OpeningOf(ctx.Model, r.Element) is { } filled && HostOf(ctx.Model, filled.Id) != null))
        {
            var o = OpeningOf(ctx.Model, r.Element) ?? throw new CommandException("The dimension's opening is gone.");
            var host = HostOf(ctx.Model, o.Id);
            var f = host != null ? Frame(host) : null;
            if (host == null || f == null) throw new CommandException("The dimension's opening has no wall to slide along.");
            var shown = Shown(ctx.Model, r).Name;
            foreach (var x in EndIds(ctx.Model, r).Select(ctx.Model.Get).OfType<Entity>()) if (Pins.Is(x)) throw Refusal.PinnedElement(x);
            var s = Vec2.Dot(by, f.Value.U);
            if (by.Length > 1e-9 && Math.Abs(s) < by.Length * (1 - 1e-6))
                throw new CommandException($"„{shown}” slides along its wall only: this dimension does not measure along „{host.Name}”.");
            var along = o.Num("along") + s;
            // It must stay in its wall: its width from the plan's openings, its wall's length along its axis.
            var width = ctx.Services.All<IWallOpenings>().SelectMany(w => w.Openings(ctx.Model)).FirstOrDefault(w => w.OpeningId == o.Id)?.Width ?? 0;
            if (LengthOf(host) is { } length && (along - width / 2 < -1e-6 || along + width / 2 > length + 1e-6))
            {
                var past = Math.Max(-(along - width / 2), along + width / 2 - length);
                throw new CommandException($"„{shown}” would leave its wall „{host.Name}”: it would stand {past * 1000:0} mm past its end.");
            }
            var oa = o.CloneAttrs();
            oa["along"] = along;
            ctx.Replace(o.With(attrs: oa));
            return;
        }
        var e = ctx.Model.Get(r.Element) ?? throw new CommandException("The dimension's element is gone.");
        if (Pins.Is(e)) throw Refusal.PinnedElement(e);
        Placement.Transform(ctx, e, Placement2D.Move(by), new HashSet<string> { e.Id });
    }
}
