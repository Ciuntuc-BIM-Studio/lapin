using System.Text.Json.Nodes;
using Lapin.Geometry;
using Lapin.Model;

namespace Lapin.Platform;

/// <summary>
/// A plan transformation of elements: where a point goes, how much directions
/// turn (radians), and whether it mirrors (directions then reflect about the
/// mirror line's angle <see cref="Axis"/>). <see cref="Rise"/>: how far a move
/// also goes up (a move in an elevation or a section), which only what reads a
/// height from it uses (a wall sweep's height); plan elements ignore it.
/// </summary>
public sealed record Placement2D(Func<Vec2, Vec2> Point, double Turn, bool Mirrored, double Axis = 0, double Rise = 0)
{
    public Vec2 Dir(Vec2 d)
    {
        if (Mirrored)
        {
            var a = 2 * Axis - Math.Atan2(d.Y, d.X);
            return new Vec2(Math.Cos(a), Math.Sin(a)) * d.Length;
        }
        var (c, s) = (Math.Cos(Turn), Math.Sin(Turn));
        return new Vec2(d.X * c - d.Y * s, d.X * s + d.Y * c);
    }

    /// <summary>An angle (radians) the way the transformation carries it.</summary>
    public double Angle(double a) => Mirrored ? 2 * Axis - a : a + Turn;

    public static Placement2D Move(Vec2 d, double rise = 0) => new(p => p + d, 0, false, 0, rise);
    public static Placement2D Rotate(Vec2 c, double angle) => new(p =>
    {
        var (co, s) = (Math.Cos(angle), Math.Sin(angle));
        var v = p - c;
        return new Vec2(c.X + v.X * co - v.Y * s, c.Y + v.X * s + v.Y * co);
    }, angle, false);
    public static Placement2D Mirror(Vec2 a, Vec2 b)
    {
        var d = b - a;
        var l2 = Vec2.Dot(d, d);
        return new(p => { var f = a + d * (Vec2.Dot(p - a, d) / l2); return f * 2 - p; }, 0, true, Math.Atan2(d.Y, d.X));
    }
}

/// <summary>How a module moves, turns, mirrors or copies its own elements, when the attributes alone do not say it (a wall's joined neighbours, a solid's sketch).</summary>
public interface IElementPlacement
{
    bool Handles(Entity e);
    /// <summary>The element carried by <paramref name="t"/>; <paramref name="moving"/> is everything carried with it.</summary>
    void Transform(ICommandContext ctx, Entity e, Placement2D t, IReadOnlySet<string> moving);
    /// <summary>A copy carried by <paramref name="t"/>: its new id (null: the platform's own copy will do).</summary>
    string? Copy(ICommandContext ctx, Entity e, Placement2D t) => null;
    /// <summary>
    /// The same, knowing what is copied with it (<paramref name="copied"/>, the originals' ids): a dimension keeps its points on
    /// them, named again for their copies afterwards (<see cref="CopyLinks.Remap"/>; in-app report #250). By default the plain copy.
    /// </summary>
    string? Copy(ICommandContext ctx, Entity e, Placement2D t, IReadOnlySet<string> copied) => Copy(ctx, e, t);
    /// <summary>What belongs to the element without being it, and goes with its copy (a solid's sketch on a plan).</summary>
    IEnumerable<string> Dependents(IModelView m, Entity e) => [];
    /// <summary>The element's attributes as <see cref="Transform"/> would carry them, without an edit (a component's detail drawn where a view sees its instance); null: not known without one.</summary>
    System.Text.Json.Nodes.JsonObject? Carried(IModelView m, Entity e, Placement2D t) => null;
}

/// <summary>
/// What a module places in a host and moves with it (a door, a window or an opening in its wall), moved, turned,
/// mirrored or copied on its own while its host stays (tester's report #82: MOVE and COPY on a window). The module
/// keeps it in a host: it slides along its own, or goes into the host it lands in.
/// </summary>
public interface IHostedPlacement
{
    bool Handles(IModelView m, Entity e);
    /// <summary>The host of one its module keeps in a host without an opening (a curtain wall's door in its cell); null: the opening's wall.</summary>
    string? HostOf(IModelView m, Entity e) => null;
    /// <summary>
    /// These elements carried by <paramref name="t"/> together, or (<paramref name="copy"/>) copies of them: the copies' ids, one
    /// per element in the elements' order (element.transform gives each its original's graphics in views by that order).
    /// </summary>
    IReadOnlyList<string> Transform(ICommandContext ctx, IReadOnlyList<Entity> elements, Placement2D t, bool copy);
    /// <summary>
    /// The same, given where a drag (or MOVE's and COPY's second point) was let go in plan (<paramref name="drop"/>): one
    /// grabbed away from its host (a door by its leaf or its swing) whose carried place lands in no host goes into the host
    /// under the drop (in-app report #251). Without a drop, or for a module that does not use it, the plain transform.
    /// </summary>
    IReadOnlyList<string> Transform(ICommandContext ctx, IReadOnlyList<Entity> elements, Placement2D t, bool copy, Vec2? drop) => Transform(ctx, elements, t, copy);
}

/// <summary>
/// What is attached to elements element.transform carries whole and goes with them as one of them, moved, turned,
/// mirrored, raised or copied (a Studio void cutting a solid's face, a face pushed into a wall): it is not a group's member
/// nor selected itself, yet it is in the solid's world coordinates, so left behind it would cut where the solid was.
/// </summary>
public interface IAttachedElements
{
    /// <summary>The ids attached to <paramref name="carried"/> (not among them) that go with them.</summary>
    IEnumerable<string> Attached(IModelView m, IReadOnlySet<string> carried);

    /// <summary>
    /// What only a copy takes along (in-app report #374, decision 4220): ids of <paramref name="carried"/>'s that a move leaves
    /// where they are, yet without which a copy would not be what the user sees (a solid subtracted from a copied one). Their
    /// copies are handed to <see cref="CopiedAlong(ICommandContext, IReadOnlyDictionary{string, string})"/>.
    /// </summary>
    IEnumerable<string> CopiedAlong(IModelView m, IReadOnlySet<string> carried) => [];

    /// <summary>The copies of what <see cref="CopiedAlong(IModelView, IReadOnlySet{string})"/> gave (original → copy), once made, in the same undo step.</summary>
    void CopiedAlong(ICommandContext ctx, IReadOnlyDictionary<string, string> copies) { }
}

/// <summary>
/// What follows elements element.transform carries without being selected itself (a tag on its element, tester's
/// report #93): told before anything moves and after, in the same undo step.
/// </summary>
public interface ITransformFollowers
{
    /// <summary>Before anything moves: <paramref name="moving"/> is carried whole, <paramref name="selected"/> is everything asked for (what slides in its host too). What <see cref="After"/> gets back.</summary>
    object? Before(ICommandContext ctx, IReadOnlySet<string> moving, IReadOnlySet<string> selected);
    /// <summary>
    /// After: <paramref name="t"/> as the command gave it (in the view's coordinates), <paramref name="plan"/> the same in
    /// the model's plan; <paramref name="copies"/>: each copied id's copy.
    /// </summary>
    void After(ICommandContext ctx, object? state, Placement2D t, Placement2D plan, IReadOnlySet<string> moving, IReadOnlySet<string> selected, IReadOnlyDictionary<string, string> copies);
}

/// <summary>
/// How a module raises or lowers its own element by a 3D move's vertical part (docs/plan-3d-modelling.md), when its
/// height is not one of the attributes <see cref="ElementRise"/> knows (a Studio solid takes a move step).
/// </summary>
public interface IElementRise
{
    bool Handles(Entity e);
    /// <summary>The element raised by <paramref name="dz"/> (m, down when negative); false when it has no height to change.</summary>
    bool Lift(ICommandContext ctx, Entity e, double dz);
}

/// <summary>
/// A 3D move's vertical part on an element: its own height attributes changed by it. A wall's, a column's or a
/// railing's base offset, a stair's base and top offsets (its rise kept), a beam's top offset, a roof's wall plate, a
/// floor's top offset or an object's height above the floor; a module's own through <see cref="IElementRise"/>.
/// </summary>
public static class ElementRise
{
    public static bool Lift(ICommandContext ctx, Entity e, double dz)
    {
        if (ctx.Services.All<IElementRise>().FirstOrDefault(r => r.Handles(e)) is { } own) return own.Lift(ctx, e, dz);
        // A drafted shape or an annotation lies on its view: a dimension's offset is not a height.
        if (e.Class == IfcClass.Annotation) return false;
        var keys = KeysOf(e, ctx.Describe(e.Class));
        if (keys.Count == 0) return false;
        var attrs = e.CloneAttrs();
        foreach (var k in keys) attrs[k] = Math.Round(((Json.Number(attrs[k]) ?? 0) + dz) * 1e6) / 1e6;
        ctx.Replace(e.With(attrs: attrs));
        return true;
    }

    /// <summary>The attributes that place the element up or down, by what its class declares (or it holds).</summary>
    public static IReadOnlyList<string> KeysOf(Entity e, ClassDescriptor? c)
    {
        var fields = c?.Fields.Where(f => f.Kind == "length" && !f.ReadOnly).Select(f => f.Key).ToHashSet() ?? [];
        bool Has(string k) => fields.Contains(k) || Json.Number(e.Attrs[k]) != null;
        var keys = new[] { "baseOffset", "topOffset" }.Where(Has).ToList();
        // A sloped beam's end height (decision 3784) moves with its start's; only when it holds one, so a level beam stays level.
        if (keys.Contains("topOffset") && Json.Number(e.Attrs["topOffsetEnd"]) != null) keys.Add("topOffsetEnd");
        if (keys.Count > 0) return keys;
        foreach (var k in new[] { "eaveOffset", "offset" })
            if (Has(k)) return [k];
        return [];
    }
}

/// <summary>What a module does when element.update has changed an element (a node moved by its x, y or rotation: the runs on its ports follow it), in the same undo step.</summary>
public interface IElementUpdate
{
    void Updated(ICommandContext ctx, Entity before, Entity after);
}

/// <summary>
/// A part of an element selected on its own, by an id that is not an
/// entity's (a grid's axis, <c>grid#tag</c>): how its module moves, turns,
/// mirrors or copies it.
/// </summary>
public interface IPartPlacement
{
    /// <summary>The part carried by <paramref name="t"/>, or (<paramref name="copy"/>) a copy of it carried: the part's id afterwards (the copy's), null when the id is not this module's.</summary>
    string? Transform(ICommandContext ctx, string id, Placement2D t, bool copy);
}

/// <summary>
/// The platform's own placement: the plan attributes elements share
/// (<c>start</c>, <c>end</c>, <c>at</c> with <c>rotation</c>, <c>contour</c>,
/// survey <c>points</c>, a <c>ridgeDirection</c>), carried by the
/// transformation; what voids an element (a floor's opening, a terrain's
/// platform) goes with it. A copy takes the element's type, storey, material
/// usage and the openings and doors or windows it hosts.
/// </summary>
public static class Placement
{
    static JsonArray J(Vec2 p) => new(p.X, p.Y);

    /// <summary>The element's attributes carried by the transformation.</summary>
    public static JsonObject Carry(Entity e, Placement2D t)
    {
        var a = e.CloneAttrs();
        foreach (var k in new[] { "start", "end", "at", "a", "b", "seed", "stampAt" })
            if (a[k] is JsonArray { Count: >= 2 } p && e.Class != IfcClass.Annotation)
            {
                // A point in space (a steel member's end) keeps its height: the move and the turn are in plan.
                var q = t.Point(Args.PointOf(p));
                a[k] = p.Count >= 3 && Json.Number(p[2]) is { } z ? new JsonArray(q.X, q.Y, z) : J(q);
            }
        // The attribute is in degrees; the transformation works in radians.
        if (a["rotation"] != null && e.Class != IfcClass.Annotation) a["rotation"] = t.Angle((Json.Number(a["rotation"]) ?? 0) * Math.PI / 180) * 180 / Math.PI;
        // A leaning column's direction in plan (docs/plan-slanted-members.md S3) turns and mirrors as its rotation does.
        if (a["leanToward"] != null) a["leanToward"] = t.Angle((Json.Number(a["leanToward"]) ?? 0) * Math.PI / 180) * 180 / Math.PI;
        if (a["contour"] is JsonArray c)
        {
            var pts = c.OfType<JsonArray>().Select(p => t.Point(Args.PointOf(p))).ToList();
            if (t.Mirrored) pts.Reverse(); // a mirrored outline keeps running counter-clockwise
            a["contour"] = new JsonArray(pts.Select(p => (JsonNode)J(p)).ToArray());
            // Its curved edges (forum topic 97): mirrored, each bulges to the other side, and run back with the corners, back again.
            if (t.Mirrored && ArcOutline.Rises(a[ArcOutline.Key], pts.Count) is { } rises) ArcOutline.Write(a, ArcOutline.Reversed(rises)!.Select(r => -r).ToList());
            // Its elliptical edges (audit S4): moved and turned with it; mirrored, the major axis taken the other way (the same
            // ellipse, its minor axis still a quarter turn anticlockwise), in the corners' new order: mirrored and run back, each still turns its own way.
            if (EllipseEdge.Read(a[EllipseEdge.Key], pts.Count) is { } el)
            {
                var moved = el.Select(x => x == null ? null : t.Mirrored ? new EllipseEdge(t.Point(x.C), t.Dir(x.M) * -1, x.Ratio, x.Ccw) : x with { C = t.Point(x.C), M = t.Dir(x.M) }).ToArray();
                EllipseEdge.Write(a, t.Mirrored ? ArcOutline.RunBack(moved) : moved);
            }
        }
        // The points a room's doors and windows are found again by (docs/rooms.md).
        if ((a["roomOpenings"] as JsonObject)?["items"] is JsonArray entries)
            foreach (var entry in entries.OfType<JsonObject>())
            {
                if (entry["at"] is JsonArray { Count: >= 2 } at) entry["at"] = J(t.Point(Args.PointOf(at)));
                foreach (var k in new[] { "hand", "face" })
                    if (entry[k] is JsonArray { Count: >= 2 } d) entry[k] = J(t.Dir(Args.PointOf(d)));
            }
        // An outline's own holes (audit S4), loops as its contour is, their curved edges as its are.
        if (OutlineHoles.Of(e) is { Count: > 0 } holes)
            OutlineHoles.Write(a, [.. holes.Select(h =>
            {
                var q = h.Corners.Select(t.Point).ToList();
                // Its elliptical edges as the contour's are (above).
                var moved = h.Ellipses?.Select(x => x == null ? null : t.Mirrored ? new EllipseEdge(t.Point(x.C), t.Dir(x.M) * -1, x.Ratio, x.Ccw) : x with { C = t.Point(x.C), M = t.Dir(x.M) }).ToArray();
                if (!t.Mirrored) return new OutlineHoles.Hole(q, h.Rises, moved);
                q.Reverse();
                return new OutlineHoles.Hole(q, ArcOutline.Reversed(h.Rises)?.Select(r => -r).ToArray(), moved == null ? null : ArcOutline.RunBack(moved));
            })]);
        // A room's islands (the columns inside it), loops as its contour is.
        if (a["islands"] is JsonArray isl)
            a["islands"] = new JsonArray(isl.OfType<JsonArray>().Select(l =>
            {
                var q = l.OfType<JsonArray>().Select(p => t.Point(Args.PointOf(p))).ToList();
                if (t.Mirrored) q.Reverse();
                return (JsonNode)new JsonArray(q.Select(p => (JsonNode)J(p)).ToArray());
            }).ToArray());
        // Points in plan, each [x, y] or [x, y, z] (its height kept): survey points, a railing's or a skirting's line drawn in
        // plan (audit 15.11.2026, G2: the 2D ones were left where they were). Not a drafted shape's (on its view), nor a
        // split's on a host's face (it has a face: its points are in the face's own frame).
        if (a["points"] is JsonArray pts3 && pts3.Count > 0 && e.Class != IfcClass.Annotation && a["face"] == null
            && pts3.All(p => p is JsonArray { Count: >= 2 } q && Json.Number(q[0]) != null && Json.Number(q[1]) != null))
        {
            a["points"] = new JsonArray(pts3.OfType<JsonArray>().Select(p =>
            {
                var q = t.Point(Args.PointOf(p));
                return (JsonNode)(p.Count >= 3 ? new JsonArray(q.X, q.Y, Json.Number(p[2]) ?? 0) : J(q));
            }).ToArray());
            // A line with its board on one side (a skirting's): mirrored, on the other.
            if (t.Mirrored && (string?)a["side"] is "left" or "right") a["side"] = (string?)a["side"] == "left" ? "right" : "left";
        }
        // A floor's slopes (docs/plan-floor-slopes.md): its points, lines, drains and regions with it, its edges run back when mirrored.
        if (a[TopSurface.SurfaceKey] is JsonObject surface && a["contour"] is JsonArray carried) TopSurface.Carry(surface, t, carried.Count);
        if (a["ridgeDirection"] is JsonArray { Count: >= 2 } rd) a["ridgeDirection"] = J(t.Dir(Args.PointOf(rd)));
        // A mirrored arc bulges to the other side of its chord.
        if (t.Mirrored && Json.Number(a[PathCurve.Key]) is { } rise && e.Class != IfcClass.Annotation) a[PathCurve.Key] = -rise;
        // A free end's own cut (in-app report #307, decision 3341): mirrored, it turns the other way from square.
        if (t.Mirrored && e.Class != IfcClass.Annotation)
            foreach (var k in new[] { Joins.StartAngle, Joins.EndAngle })
                if (Json.Number(a[k]) is { } deg) a[k] = -deg;
        return a;
    }

    /// <summary>What goes with an element: the openings and platforms that void it and have their own outline.</summary>
    static IEnumerable<Entity> Riders(IModelView m, Entity e) =>
        m.RelatedOf(e.Id, IfcClass.RelVoidsElement).Where(o => o.Attrs["contour"] != null);

    public static void Transform(ICommandContext ctx, Entity e, Placement2D t, IReadOnlySet<string> moving)
    {
        if (ctx.Services.All<IElementPlacement>().FirstOrDefault(p => p.Handles(e)) is { } own) { own.Transform(ctx, e, t, moving); return; }
        Own(ctx, e, t, moving);
    }

    /// <summary>
    /// The platform's own move of an element and what voids it. A path
    /// element's joined neighbours that stay keep their join: their ends on its
    /// axis go with it (a corner, a T).
    /// </summary>
    public static void Own(ICommandContext ctx, Entity e, Placement2D t, IReadOnlySet<string>? moving = null)
    {
        var m = ctx.Model;
        if (e.Attrs["start"] is JsonArray && e.Attrs["end"] is JsonArray && m.RelationsOf(e.Id, IfcClass.RelConnectsPathElements).Any())
        {
            var (a, b) = (Args.PointOf(e.Attrs["start"]), Args.PointOf(e.Attrs["end"]));
            var curve = PathCurve.Of(e);
            foreach (var r in m.RelationsOf(e.Id, IfcClass.RelConnectsPathElements).ToList())
                foreach (var pid in r.Related.Append(r.Relating).Where(x => x != e.Id && moving?.Contains(x) != true).Distinct())
                {
                    // A pinned neighbour keeps its ends (decision 449).
                    if (m.Get(pid) is not { } partner || Pins.Is(partner) || partner.Attrs["start"] is not JsonArray || partner.Attrs["end"] is not JsonArray) continue;
                    var attrs = partner.CloneAttrs();
                    var changed = false;
                    foreach (var k in new[] { "start", "end" })
                    {
                        var q = Args.PointOf(attrs[k]);
                        if ((curve.IsArc ? curve.Distance(q) : Polyline2.SegmentDistance(q, a, b)) < 1e-6) { attrs[k] = J(t.Point(q)); changed = true; }
                    }
                    if (changed) ctx.Replace(partner.With(attrs: attrs));
                }
        }
        ctx.Replace(e.With(attrs: Carry(e, t)));
        foreach (var r in Riders(m, e).ToList()) ctx.Replace(r.With(attrs: Carry(r, t)));
    }

    /// <summary>A copy, by its module or <see cref="DeepCopy"/>; it and what it hosts keep their graphics in views (<see cref="ElementGraphics.Carry(ICommandContext, string, string)"/>).</summary>
    public static string Copy(ICommandContext ctx, Entity e, Placement2D t, IReadOnlySet<string>? copied = null)
    {
        var id = ctx.Services.All<IElementPlacement>().FirstOrDefault(p => p.Handles(e)) is { } own
            && (copied != null ? own.Copy(ctx, e, t, copied) : own.Copy(ctx, e, t)) is { } mine ? mine : DeepCopy(ctx, e, t);
        ElementGraphics.Carry(ctx, e.Id, id);
        return id;
    }

    /// <summary>A copy with its type, storey, material (its own usage), and the openings and fills it hosts.</summary>
    public static string DeepCopy(ICommandContext ctx, Entity e, Placement2D t)
    {
        var m = ctx.Model;
        var copy = new Entity(ctx.NewId(), e.Class, e.Name, Carry(e, t), e.PredefinedType);
        ctx.Add(copy);
        foreach (var r in m.RelationsOf(e.Id).ToList())
        {
            switch (r.Class)
            {
                case IfcClass.RelContainedInSpatialStructure or IfcClass.RelDefinesByType when r.Related.Contains(e.Id):
                    ctx.Relate(r.Class, r.Relating, copy.Id);
                    break;
                case IfcClass.RelAssociatesMaterial when r.Related.Contains(e.Id):
                {
                    var relating = m.Get(r.Relating);
                    if (relating?.Class == IfcClass.MaterialLayerSetUsage)
                    {
                        // A usage belongs to one element: the copy gets its own.
                        var usage = new Entity(ctx.NewId(), relating.Class, relating.Name, relating.CloneAttrs(), relating.PredefinedType);
                        ctx.Add(usage);
                        foreach (var ur in m.RelationsOf(relating.Id).Where(x => x.Related.Contains(relating.Id)).ToList()) ctx.Relate(ur.Class, ur.Relating, usage.Id);
                        ctx.AddRelation(new Relation(ctx.NewId(), IfcClass.RelAssociatesMaterial, usage.Id, [copy.Id]));
                    }
                    else ctx.AddRelation(new Relation(ctx.NewId(), IfcClass.RelAssociatesMaterial, r.Relating, [copy.Id]));
                    break;
                }
                case IfcClass.RelVoidsElement when r.Relating == e.Id:
                    foreach (var oid in r.Related)
                    {
                        if (m.Get(oid) is not { } o) continue;
                        var oc = new Entity(ctx.NewId(), o.Class, o.Name, Carry(o, t), o.PredefinedType);
                        ctx.Add(oc);
                        ctx.AddRelation(new Relation(ctx.NewId(), IfcClass.RelVoidsElement, copy.Id, [oc.Id]));
                        // A hosted element on a storey of its own (a wall sweep, decision 297) stays on it.
                        foreach (var cr in m.RelationsOf(o.Id, IfcClass.RelContainedInSpatialStructure).Where(x => x.Related.Contains(o.Id)).ToList())
                            ctx.Relate(cr.Class, cr.Relating, oc.Id);
                        foreach (var fr in m.RelationsOf(o.Id, IfcClass.RelFillsElement).Where(x => x.Relating == o.Id).ToList())
                            foreach (var fid in fr.Related)
                                if (m.Get(fid) is { } fill)
                                {
                                    var fc = new Entity(ctx.NewId(), fill.Class, fill.Name, fill.CloneAttrs(), fill.PredefinedType);
                                    ctx.Add(fc);
                                    ctx.AddRelation(new Relation(ctx.NewId(), IfcClass.RelFillsElement, oc.Id, [fc.Id]));
                                    foreach (var tr in m.RelationsOf(fill.Id).Where(x => x.Related.Contains(fill.Id) && x.Class is IfcClass.RelDefinesByType or IfcClass.RelContainedInSpatialStructure).ToList())
                                        ctx.Relate(tr.Class, tr.Relating, fc.Id);
                                }
                    }
                    break;
            }
        }
        return copy.Id;
    }
}
