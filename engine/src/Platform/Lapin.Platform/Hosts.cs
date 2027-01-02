using System.Text.Json.Nodes;
using Lapin.Geometry;
using Lapin.Model;

namespace Lapin.Platform;

/// <summary>How an element is hosted (docs/plan-hosting.md §2, decision 1662).</summary>
public enum HostMode
{
    /// <summary>On its storey at its own x, y and height: anything without the host keys.</summary>
    Free,
    /// <summary>In an element: a door, window or opening voiding its wall (<c>IfcRelVoidsElement</c>, <c>IfcRelFillsElement</c>), or an element placed in a wall's thickness (<c>hostFace</c> <c>inside</c>).</summary>
    Inside,
    /// <summary>On a face of an element: a wall's side, a ceiling's or slab's underside, a floor's top (MEP devices, wall cabinets, mirrors, wall-hung fixtures).</summary>
    At,
    /// <summary>In a room: furniture, equipment, fixtures standing in an <c>IfcSpace</c>.</summary>
    Room,
}

/// <summary>A host's face where an element sits, at <see cref="Along"/> on it: the point on the face (in plan), the host's direction there, the face's outward normal and the host's base height (absolute).</summary>
public readonly record struct HostFace(Entity Host, string Face, double Along, double Length, Vec2 Point, Vec2 Dir, Vec2 Normal, double Base);

/// <summary>A face found near a point: the host, its face (<c>left</c> or <c>right</c> of a wall's axis), how far along it, how far the point is from the face (0 inside the host).</summary>
public readonly record struct HostHit(Entity Host, string Face, double Along, double Distance);

/// <summary>
/// A room's frame for what stands in it (docs/plan-hosting.md §2, Room): X along its outline's longest edge, Y across it, the
/// origin the outline's lowest corner in that frame, and its width (along X) and depth (along Y). An anchor is a place of its box:
/// <c>centre</c>, a corner (<c>bottomLeft</c>, <c>bottomRight</c>, <c>topRight</c>, <c>topLeft</c>) or an edge's middle
/// (<c>left</c>, <c>right</c>, <c>bottom</c>, <c>top</c>).
/// </summary>
public sealed record RoomFrame(Entity Room, IReadOnlyList<Vec2> Outline, Vec2 Origin, Vec2 X, Vec2 Y, double Width, double Depth, double Floor)
{
    public Vec2 Anchor(string? anchor)
    {
        var (u, v) = anchor switch
        {
            "bottomLeft" => (0.0, 0.0), "bottomRight" => (1.0, 0.0), "topRight" => (1.0, 1.0), "topLeft" => (0.0, 1.0),
            "left" => (0.0, 0.5), "right" => (1.0, 0.5), "bottom" => (0.5, 0.0), "top" => (0.5, 1.0),
            _ => (0.5, 0.5),
        };
        return Origin + X * (u * Width) + Y * (v * Depth);
    }

    /// <summary>A point's place from an anchor in the room's frame.</summary>
    public (double Dx, double Dy) From(string? anchor, Vec2 p)
    {
        var d = p - Anchor(anchor);
        return (Vec2.Dot(d, X), Vec2.Dot(d, Y));
    }

    public Vec2 At(string? anchor, double dx, double dy) => Anchor(anchor) + X * dx + Y * dy;

    /// <summary>The anchor nearest a point (the one an element placed there keeps).</summary>
    public string Nearest(Vec2 p) => Hosts.Anchors.MinBy(a => (Anchor(a) - p).Length)!;

    public bool Holds(Vec2 p) => Polygon2.Contains(Outline, p);
}

/// <summary>
/// What hosts elements, answered by the module that owns the hosts (the architecture module for walls, slabs, ceilings and rooms:
/// its <c>HostFrames</c>), so that a module placing elements on them (furniture, Studio's parts) needs no other module.
/// </summary>
public interface IHostFrames
{
    /// <summary>Whether <paramref name="e"/> hosts on its faces (a wall, a slab, a ceiling).</summary>
    bool IsFaceHost(Entity e);
    /// <summary>Whether <paramref name="e"/> is a room (<c>IfcSpace</c>).</summary>
    bool IsRoom(Entity e);
    /// <summary>A wall's face on the storey nearest a point within <paramref name="reach"/> of it.</summary>
    HostHit? FaceNear(IModelView m, string? storeyId, Vec2 p, double reach);
    /// <summary>The side of a wall a point is on, how far along and how far from that face; null when <paramref name="host"/> is no wall.</summary>
    HostHit? FaceOf(IModelView m, Entity host, Vec2 p);
    /// <summary>A wall's face (<c>left</c>, <c>right</c>, or <c>inside</c>: its axis at the middle of its body, the normal to its left) at <paramref name="along"/>; null for anything else.</summary>
    HostFace? Face(IModelView m, Entity host, string face, double along);
    /// <summary>The underside of a ceiling or a slab (absolute); null for anything else.</summary>
    double? Underside(IModelView m, Entity host);
    /// <summary>The top of a floor slab (absolute); null for anything else.</summary>
    double? Top(IModelView m, Entity host);
    /// <summary>Whether a slab's or ceiling's outline holds a point in plan.</summary>
    bool Holds(IModelView m, Entity host, Vec2 p);
    Entity? CeilingOver(IModelView m, string? storeyId, Vec2 p);
    Entity? FloorUnder(IModelView m, string? storeyId, Vec2 p);
    /// <summary>The finished floor at a point of a storey (absolute): the room's level there and its floor finish, else the storey's level.</summary>
    double FinishedFloor(IModelView m, string? storeyId, Vec2 p);
    /// <summary>The room of a storey a point stands in.</summary>
    Entity? RoomAt(IModelView m, string? storeyId, Vec2 p);
    RoomFrame? Room(IModelView m, Entity room);
    /// <summary>
    /// A wall's clear spans along its axis (docs/plan-hosting.md H1): the stretches between the faces of the walls meeting it (at its
    /// ends and at a T-junction along it), each <c>(From, To)</c> along its axis; the whole wall when nothing meets it.
    /// </summary>
    IReadOnlyList<(double From, double To)> ClearSpans(IModelView m, IServices s, Entity wall, string face) => [];
    /// <summary>An element the host's own module keeps Inside it (a door, a window, an opening): its host, its middle along the host's axis, its width and its sill over the host's base; null for anything else.</summary>
    (Entity Host, double Along, double Width, double Sill, double Height)? InsideOf(IModelView m, Entity e) => null;
    /// <summary>Such an element moved along its host to <paramref name="along"/> (its middle), and to <paramref name="sill"/> when given, as its module moves it.</summary>
    void MoveInside(ICommandContext ctx, Entity e, double? along, double? sill) { }
}

/// <summary>
/// A kind of element placed At or Room by the one host relation (furniture, a Studio part instance later): the module says where
/// its element is and how big, and writes it back where its host places it; <see cref="Hosts"/> and its followers do the rest.
/// A module that keeps its own followers (MEP's devices) says <see cref="OwnFollowers"/>, and handles Pick host, Detach and Flip
/// side itself (<see cref="SetHost"/>, <see cref="Detach"/>, <see cref="FlipSide"/>).
/// </summary>
public interface IHostedKind
{
    /// <summary>The classes of its elements (what the followers read).</summary>
    IReadOnlyCollection<string> Classes { get; }
    bool Handles(IModelView m, Entity e);
    /// <summary>Its size: X along the face it is on, Y off it (its depth), Z its height.</summary>
    Vec3 Size(IModelView m, Entity e);
    /// <summary>Its middle in plan.</summary>
    Vec2 Position(Entity e);
    double Rotation(Entity e);
    /// <summary>Its bottom (its origin's height) over its storey's level.</summary>
    double Elevation(IModelView m, Entity e);
    /// <summary>Its attributes with its middle at <paramref name="at"/>, turned by <paramref name="rotation"/> (degrees), its bottom at <paramref name="elevation"/> over its storey.</summary>
    JsonObject Placed(IModelView m, Entity e, JsonObject attrs, Vec2 at, double rotation, double elevation);
    /// <summary>The rotation (degrees) that turns its front to look along <paramref name="out"/>: its local −y, as a door's and a device's.</summary>
    double Facing(Vec2 @out) => Hosts.Facing(@out);
    /// <summary>What its mount is measured to by default: <c>bottom</c> (furniture), or <c>centre</c> (a device).</summary>
    string DefaultMountAt => "bottom";
    /// <summary>Whether Pick host's <c>auto</c> looks for a wall face first (a wall cabinet, a mirror), else for the room it stands in.</summary>
    bool MountsOnWalls(IModelView m, Entity e) => false;
    bool OwnFollowers => false;
    void SetHost(ICommandContext ctx, Entity e, string host, string? face) => throw new CommandException("This element takes no host here.");
    void Detach(ICommandContext ctx, Entity e) => throw new CommandException("This element takes no host here.");
    void FlipSide(ICommandContext ctx, Entity e) { }
}

/// <summary>
/// One host relation (docs/plan-hosting.md §2, decision 1662; forum topics 413 and 329): every hostable element carries the same
/// small set of keys, read here.
/// <list type="bullet">
/// <item><b>Inside</b>: doors, windows and openings as they always were (the opening voiding its host); an element of a kind with
/// <c>hostFace</c> <c>inside</c> sits in its wall's thickness, <c>faceOffset</c> from the middle of its body.</item>
/// <item><b>At</b>: <c>host</c> a wall, slab or ceiling, <c>hostFace</c> <c>left</c>/<c>right</c> of a wall's axis, <c>under</c> a
/// ceiling or slab, <c>top</c> of a floor; on a wall <c>along</c> its axis from its start (its middle), <c>faceOffset</c> proud of the
/// face (0: its back on it); <c>mount</c> its height (to its <c>mountAt</c>: <c>bottom</c> or <c>centre</c>) over the finished floor
/// at it (<c>mountFrom</c> <c>floor</c>) or its storey's level (<c>level</c>). The keys are MEP's (decisions 1500–1507), moved here.</item>
/// <item><b>Room</b>: <c>host</c> a room (an <c>IfcSpace</c>); its place stays its own, its distance from an anchor of the room
/// (<c>anchor</c>, else the nearest) derived on every ask (<see cref="RoomPlace"/>); its <c>mount</c> over the room's finished floor.</item>
/// <item><b>Free</b>: no <c>host</c>, or one of a kind that is not hosted so (a bar's, formwork's): what it always was.</item>
/// </list>
/// What is hosted is kept there by the followers (<see cref="HostedFollowers"/>); a host deleted lets its elements go where they
/// are, marked <see cref="UnhostedFromKey"/> ("Unhosted: was on W12", element.why). No upgrade is needed: no keys, Free.
/// IFC: At is an <c>IfcRelConnectsElements</c> "Mounted on" from the host (<see cref="RelationKey"/>); Room is contained in the storey
/// and referenced in the space (<c>IfcRelReferencedInSpatialStructure</c>); the keys ride in Lapin_Intent.
/// </summary>
public static class Hosts
{
    public const string HostKey = "host", FaceKey = "hostFace", AlongKey = "along", FaceOffsetKey = "faceOffset";
    public const string MountKey = "mount", FromKey = "mountFrom", AtKey = "mountAt", AnchorKey = "anchor", RelationKey = "hostRelation";
    /// <summary>The name of the host an element was let go by when its host was deleted or redrawn away from it (the problem said).</summary>
    public const string UnhostedFromKey = "unhostedFrom";
    /// <summary>The name of the IfcRelConnectsElements between a host and what is mounted on it.</summary>
    public const string MountedOn = "Mounted on";
    /// <summary>How far from a wall's face a click still puts an element on it.</summary>
    public const double Reach = 0.6;

    public static readonly string[] Faces = ["left", "right", "inside", "under", "top"];
    public static readonly string[] From = ["floor", "level"];
    public static readonly string[] At = ["centre", "bottom"];
    public static readonly string[] Anchors = ["centre", "bottomLeft", "bottomRight", "topRight", "topLeft", "left", "right", "bottom", "top"];

    public static bool OnWall(Entity e) => e.Str(FaceKey) is "left" or "right" or "inside";

    public static double Facing(Vec2 @out) => ((Math.Atan2(@out.X, -@out.Y) * 180 / Math.PI) % 360 + 360) % 360;

    public static IHostFrames? Frames(IServices s) => s.Get<IHostFrames>();

    /// <summary>The kind an element is hosted as; null when none of the product's modules hosts it so.</summary>
    public static IHostedKind? KindOf(IServices s, IModelView m, Entity e)
    {
        foreach (var k in s.All<IHostedKind>())
            if (k.Classes.Contains(e.Class) && k.Handles(m, e)) return k;
        return null;
    }

    /// <summary>An element's host: a door's or window's wall, an opening's; else what its <c>host</c> names when its kind is hosted.</summary>
    public static Entity? HostOf(IModelView m, IServices s, Entity e) =>
        ParamScopes.HostOf(m, e) ?? (e.Str(HostKey) is { } h && KindOf(s, m, e) != null ? m.Get(h) : null);

    public static HostMode ModeOf(IModelView m, IServices s, Entity e)
    {
        if (ParamScopes.HostOf(m, e) != null) return HostMode.Inside;
        if (e.Str(HostKey) is not { } h || m.Get(h) is not { } host || KindOf(s, m, e) == null) return HostMode.Free;
        if (Frames(s) is { } f && f.IsRoom(host)) return HostMode.Room;
        return e.Str(FaceKey) == "inside" ? HostMode.Inside : HostMode.At;
    }

    static string MountAt(Entity e, IHostedKind k) => e.Str(AtKey) ?? k.DefaultMountAt;
    static string MountFrom(Entity e) => e.Str(FromKey) ?? "floor";
    static double StoreyZ(IModelView m, Entity e) => Spatial.Elevation(m, e);

    /// <summary>The height a mount is measured from at a point: the finished floor there, or the storey's level.</summary>
    static double Reference(IModelView m, IHostFrames f, Entity e, Vec2 p) =>
        MountFrom(e) == "level" ? StoreyZ(m, e) : f.FinishedFloor(m, Spatial.StoreyOf(m, e.Id)?.Id, p);

    /// <summary>Where an element's host puts it: its middle, rotation (degrees) and bottom over its storey; null when it has no host there.</summary>
    public static (Vec2 At, double Rotation, double Elevation)? Placed(IModelView m, IServices s, IHostedKind k, Entity e)
    {
        if (Frames(s) is not { } f || m.Get(e.Str(HostKey) ?? "") is not { } host) return null;
        var size = k.Size(m, e);
        var storeyZ = StoreyZ(m, e);
        var mount = e.Num(MountKey);
        var lift = MountAt(e, k) == "centre" ? size.Z / 2 : 0;
        if (f.IsRoom(host))
        {
            var p = k.Position(e);
            return (p, k.Rotation(e), Reference(m, f, e, p) + mount - lift - storeyZ);
        }
        var face = e.Str(FaceKey) ?? "left";
        if (face is "left" or "right" or "inside")
        {
            if (f.Face(m, host, face, e.Num(AlongKey)) is not { } hf) return null;
            var at = hf.Point + hf.Normal * ((face == "inside" ? 0 : size.Y / 2) + e.Num(FaceOffsetKey));
            return (at, k.Facing(hf.Normal), Reference(m, f, e, at) + mount - lift - storeyZ);
        }
        if (face == "top" && f.Top(m, host) is { } top) return (k.Position(e), k.Rotation(e), top + mount - lift - storeyZ);
        if (f.Underside(m, host) is { } under) return (k.Position(e), k.Rotation(e), under - mount - size.Z + lift - storeyZ);
        return null;
    }

    static double R(double v) => Math.Round(v, 9);
    static double Deg(double v) => Math.Round(((v % 360) + 360) % 360, 6);
    static bool Near(double a, double b, double tol = 1e-7) => Math.Abs(a - b) < tol;
    static bool SameAngle(double a, double b) => Math.Abs(((a - b) % 360 + 540) % 360 - 180) < 1e-5;

    /// <summary>The element written where its host places it; false when nothing changed.</summary>
    public static bool Settle(ICommandContext ctx, IHostedKind k, Entity e)
    {
        if (Placed(ctx.Model, ctx.Services, k, e) is not var (at, rotation, elevation)) return false;
        var p = k.Position(e);
        if ((p - at).Length < 1e-7 && SameAngle(k.Rotation(e), rotation) && Near(k.Elevation(ctx.Model, e), elevation)) return false;
        ctx.Replace(e.With(attrs: k.Placed(ctx.Model, e, e.CloneAttrs(), new Vec2(R(at.X), R(at.Y)), Deg(rotation), R(elevation))));
        return true;
    }

    /// <summary>The host keys taken off: the element stays where it is; <paramref name="wasOn"/> the host's name when it was let go by its host (the problem element.why says).</summary>
    public static JsonObject Unhosted(Entity e, string? wasOn = null)
    {
        var a = e.CloneAttrs();
        foreach (var key in new[] { HostKey, FaceKey, AlongKey, FaceOffsetKey, MountKey, FromKey, AtKey, AnchorKey, RelationKey, UnhostedFromKey }) a.Remove(key);
        if (wasOn != null) a[UnhostedFromKey] = wasOn;
        return a;
    }

    /// <summary>An element's place in its room: the anchor it is measured from (its own, else the nearest), and its distance from it in the room's frame; null when it is in no room.</summary>
    public static (string Anchor, double Dx, double Dy, RoomFrame Frame)? RoomPlace(IModelView m, IServices s, IHostedKind k, Entity e)
    {
        if (Frames(s) is not { } f || m.Get(e.Str(HostKey) ?? "") is not { } room || !f.IsRoom(room) || f.Room(m, room) is not { } frame) return null;
        var p = k.Position(e);
        var anchor = e.Str(AnchorKey) is { } a && Anchors.Contains(a) ? a : frame.Nearest(p);
        var (dx, dy) = frame.From(anchor, p);
        return (anchor, dx, dy, frame);
    }

    /// <summary>
    /// The host keys an element takes where it stands, keeping its place (Pick host): <paramref name="kind"/> <c>auto</c> (a wall face
    /// within reach when <paramref name="wallFirst"/>, else the room it stands in, else a wall face), <c>wall</c>, <c>room</c>,
    /// <c>ceiling</c>, <c>floor</c>, or a host's id (with <paramref name="face"/> for a wall's side); null when nothing hosts it there.
    /// On a wall it is turned to face out of the wall and its middle put on the face's normal through it.
    /// </summary>
    public static JsonObject? HostAt(IModelView m, IServices s, IHostedKind k, Entity e, string? kind, string? face, bool wallFirst)
    {
        if (Frames(s) is not { } f) return null;
        kind ??= "auto";
        if (kind == "none") return null;
        var p = k.Position(e);
        var storeyId = Spatial.StoreyOf(m, e.Id)?.Id;
        var size = k.Size(m, e);
        var attrs = Unhosted(e);
        var bottom = StoreyZ(m, e) + k.Elevation(m, e);
        JsonObject? OnWall(HostHit hit)
        {
            var side = face is "left" or "right" or "inside" ? face : hit.Face;
            if (f.Face(m, hit.Host, side, hit.Along) is not { } hf) return null;
            attrs[HostKey] = hit.Host.Id; attrs[FaceKey] = side; attrs[AlongKey] = Math.Round(hit.Along, 6);
            var off = Vec2.Dot(p - hf.Point, hf.Normal) - (side == "inside" ? 0 : size.Y / 2);
            attrs[FaceOffsetKey] = Math.Round(side == "inside" ? off : Math.Max(0, off), 6);
            attrs[RelationKey] = MountedOn;
            attrs[MountKey] = Math.Round(bottom - f.FinishedFloor(m, storeyId, p), 6);
            return attrs;
        }
        JsonObject? InRoom(Entity room)
        {
            attrs[HostKey] = room.Id;
            attrs[MountKey] = Math.Round(bottom - f.FinishedFloor(m, storeyId, p), 6);
            return attrs;
        }
        JsonObject? OnSlab(Entity host, string side)
        {
            attrs[HostKey] = host.Id; attrs[FaceKey] = side; attrs[RelationKey] = MountedOn;
            attrs[MountKey] = Math.Round(side == "top" ? bottom - (f.Top(m, host) ?? bottom) : (f.Underside(m, host) ?? bottom) - bottom - size.Z, 6);
            return attrs;
        }
        HostHit? Wall() => f.FaceNear(m, storeyId, p, size.Y / 2 + Reach);
        if (m.Get(kind) is { } given)
        {
            if (f.IsRoom(given)) return InRoom(given);
            if (f.FaceOf(m, given, p) is { } hit) return OnWall(hit);
            if (f.IsFaceHost(given)) return OnSlab(given, face == "top" ? "top" : "under");
            throw new CommandException($"„{given.Name}” hosts nothing.");
        }
        switch (kind)
        {
            case "wall": return Wall() is { } w ? OnWall(w) : null;
            case "room": return f.RoomAt(m, storeyId, p) is { } r ? InRoom(r) : null;
            case "ceiling": return f.CeilingOver(m, storeyId, p) is { } c ? OnSlab(c, "under") : null;
            case "floor": return f.FloorUnder(m, storeyId, p) is { } fl ? OnSlab(fl, "top") : null;
            case "auto":
                if (wallFirst && Wall() is { } w2) return OnWall(w2);
                if (f.RoomAt(m, storeyId, p) is { } r2) return InRoom(r2);
                return Wall() is { } w3 ? OnWall(w3) : null;
        }
        throw new CommandException("A host is auto, wall, room, ceiling, floor, none or an element's id.");
    }

    /// <summary>
    /// An element moved on its own (its x, y carried): on a wall, measured again along it on the side it is on now, or put on
    /// another wall's face when that one is nearer; in a room, in the room it stands in now (none: free); under a ceiling or on a
    /// floor, a new host found when it leaves its host's outline. On another storey than its host (copied to storeys) the same,
    /// there; nothing found, free.
    /// </summary>
    public static void Remeasure(ICommandContext ctx, IHostedKind k, Entity e)
    {
        var m = ctx.Model;
        if (Frames(ctx.Services) is not { } f) return;
        var p = k.Position(e);
        var storeyId = Spatial.StoreyOf(m, e.Id)?.Id;
        if (m.Get(e.Str(HostKey) ?? "") is not { } host) { ctx.Replace(e.With(attrs: Unhosted(e))); return; }
        var sameStorey = Spatial.StoreyOf(m, host.Id)?.Id == storeyId;
        var size = k.Size(m, e);
        if (f.IsRoom(host))
        {
            if (sameStorey && f.Room(m, host) is { } frame && frame.Holds(p)) return;
            var a = Unhosted(e);
            if (f.RoomAt(m, storeyId, p) is { } room)
            {
                foreach (var key in new[] { MountKey, FromKey, AtKey }) if (e.Attrs[key] is { } v) a[key] = v.DeepClone();
                a[HostKey] = room.Id;
            }
            ctx.Replace(e.With(attrs: a));
            return;
        }
        if (OnWall(e))
        {
            var face = e.Str(FaceKey)!;
            var inside = face == "inside";
            var own = sameStorey ? f.FaceOf(m, host, p) : null;
            if (own is { } o && f.Face(m, host, inside ? "inside" : o.Face, o.Along) is { } hf)
            {
                // The point it stands on, its back on the face: where it was put less its depth and offset towards the room.
                var back = p - hf.Normal * ((inside ? 0 : size.Y / 2) + e.Num(FaceOffsetKey));
                var mine = f.FaceOf(m, host, back) ?? o;
                var other = f.FaceNear(m, storeyId, back, Math.Min(mine.Distance, Reach));
                var a = e.CloneAttrs();
                a.Remove(UnhostedFromKey);
                if (!inside && other is { } x && x.Host.Id != host.Id && x.Distance < mine.Distance - 1e-6)
                {
                    a[HostKey] = x.Host.Id; a[FaceKey] = x.Face; a[AlongKey] = Math.Round(x.Along, 6);
                }
                else
                {
                    if (!inside) a[FaceKey] = mine.Face;
                    a[AlongKey] = Math.Round(Math.Clamp(mine.Along, 0, f.Face(m, host, inside ? "inside" : mine.Face, mine.Along)?.Length ?? mine.Along), 6);
                }
                ctx.Replace(e.With(attrs: a));
                return;
            }
            var near = f.FaceNear(m, storeyId, p, size.Y / 2 + Reach);
            if (near is { } n)
            {
                var a = e.CloneAttrs();
                a[HostKey] = n.Host.Id; a[FaceKey] = inside ? "inside" : n.Face; a[AlongKey] = Math.Round(n.Along, 6);
                ctx.Replace(e.With(attrs: a));
            }
            else ctx.Replace(e.With(attrs: Unhosted(e)));
            return;
        }
        if (sameStorey && f.Holds(m, host, p)) return;
        var found = e.Str(FaceKey) == "top" ? f.FloorUnder(m, storeyId, p) : f.CeilingOver(m, storeyId, p);
        var attrs = e.CloneAttrs();
        if (found != null) attrs[HostKey] = found.Id; else attrs = Unhosted(e);
        ctx.Replace(e.With(attrs: attrs));
    }

    // ─── Commands ───────────────────────────────────────────────────────────

    static IEnumerable<(Entity E, IHostedKind K)> Hostable(ICommandContext ctx, JsonObject a)
    {
        foreach (var id in Args.Ids(a))
        {
            if (ctx.Model.Get(id) is not { } e) continue;
            if (KindOf(ctx.Services, ctx.Model, e) is not { } k) throw new CommandException($"„{e.Name}” takes no host.");
            yield return (e, k);
        }
    }

    /// <summary>
    /// <c>host.set {ids, host?: auto | wall | room | ceiling | floor | an id, face?}</c> (Pick host): each element put on a host where
    /// it stands, keeping its place. <c>host.detach {ids}</c> (Detach): let go, staying where they are. <c>host.flipSide {ids}</c>
    /// (Change side): a wall-hosted element turned to the wall's other face where it is along it. Each one undo step.
    /// </summary>
    public static void Register(IModuleRegistry r)
    {
        r.Command("host.set", "Pick host", (ctx, a) =>
        {
            var host = (string?)a["host"] ?? "auto";
            var face = (string?)a["face"];
            var hosted = new JsonArray();
            foreach (var (e, k) in Hostable(ctx, a).ToList())
            {
                if (k.OwnFollowers) { k.SetHost(ctx, e, host, face); hosted.Add((JsonNode)e.Id); continue; }
                var attrs = HostAt(ctx.Model, ctx.Services, k, e, host, face, wallFirst: host == "wall" || k.MountsOnWalls(ctx.Model, e))
                    ?? throw new CommandException($"Nothing to host „{e.Name}” there.");
                var with = e.With(attrs: attrs);
                ctx.Replace(with);
                Settle(ctx, k, with);
                hosted.Add((JsonNode)e.Id);
            }
            return new JsonObject { ["hosted"] = hosted };
        });
        r.Command("host.detach", "Detach", (ctx, a) =>
        {
            foreach (var (e, k) in Hostable(ctx, a).ToList())
                if (k.OwnFollowers) k.Detach(ctx, e);
                else if (e.Str(HostKey) != null || e.Str(UnhostedFromKey) != null) ctx.Replace(e.With(attrs: Unhosted(e)));
            return null;
        });
        r.Command("host.flipSide", "Change side", (ctx, a) =>
        {
            foreach (var (e, k) in Hostable(ctx, a).ToList())
            {
                if (k.OwnFollowers) { k.FlipSide(ctx, e); continue; }
                if (e.Str(FaceKey) is not ("left" or "right")) continue;
                var attrs = e.CloneAttrs();
                attrs[FaceKey] = e.Str(FaceKey) == "left" ? "right" : "left";
                var with = e.With(attrs: attrs);
                ctx.Replace(with);
                Settle(ctx, k, with);
            }
            return null;
        });
        // Center on host (docs/plan-hosting.md H1): {ids, whole?} each hosted element's middle in its host's clear span (the stretch
        // between the faces of the walls meeting it that it is in), or in the whole host; one undo step.
        r.Command("host.center", "Center on host", (ctx, a) =>
        {
            var whole = a["whole"] is JsonValue wv && wv.TryGetValue<bool>(out var w) && w;
            var moved = 0;
            foreach (var id in Args.Ids(a))
                if (ctx.Model.Get(id) is { } e && AlongOnHost(ctx.Model, ctx.Services, e) is var (host, along, _, face) && Frames(ctx.Services) is { } f)
                {
                    var length = f.Face(ctx.Model, host, "inside", 0)?.Length ?? PathCurve.Of(host).Length;
                    var spans = whole ? [] : f.ClearSpans(ctx.Model, ctx.Services, host, face is "right" ? "right" : "left");
                    var span = spans.FirstOrDefault(x => along >= x.From - 1e-6 && along <= x.To + 1e-6);
                    var (s0, s1) = spans.Count > 0 && span != default ? span : (0, length);
                    MoveAlong(ctx, e, (s0 + s1) / 2, null);
                    moved++;
                }
            if (moved == 0) throw new CommandException("Nothing selected is hosted along a wall.");
            return null;
        });
        // Hosted elements put along their hosts (align and distribute's host modes, Match offset, EQ: docs/plan-hosting.md H2):
        // {items: [{id, along?, height?}]}, along their middle from the host's start, height a door's or window's sill over the
        // host's base or a mounted element's mount; one undo step.
        r.Command("host.move", "Move along host", (ctx, a) =>
        {
            foreach (var item in a["items"] as JsonArray ?? throw new CommandException("Which elements?"))
            {
                if (item is not JsonObject o || ctx.Model.Get((string?)o["id"] ?? "") is not { } e) continue;
                if (AlongOnHost(ctx.Model, ctx.Services, e) == null) throw new CommandException($"„{e.Name}” is not hosted along a wall.");
                MoveAlong(ctx, e, Json.Number(o["along"]), Json.Number(o["height"]));
            }
            return null;
        });
        r.Query("host.of", (q, a) =>
        {
            var items = new JsonArray();
            foreach (var id in Args.Ids(a))
                if (q.Model.Get(id) is { } e) items.Add((JsonNode)Describe(q.Model, q.Services, e));
            return new JsonObject { ["items"] = items };
        });
        var followers = new HostedFollowers();
        r.Service<ICommandFollowUp>(followers);
        r.Service<IDeletionFollowers>(followers);
        r.Service<ISplitFollower>(followers);
        r.Service<ITransformFollowers>(followers);
        // The Host section's stored references and kept formulas (H3), kept after these followers.
        HostRefs.Register(r);
    }

    /// <summary>An element hosted along a wall (Inside by its module, or At/Inside by the one host relation): its host, its middle along it, its width, its face.</summary>
    public static (Entity Host, double Along, double Width, string Face)? AlongOnHost(IModelView m, IServices s, Entity e)
    {
        if (Frames(s) is not { } f) return null;
        if (f.InsideOf(m, e) is var (h, along, width, _, _)) return (h, along, width, "inside");
        if (KindOf(s, m, e) is { } k && OnWall(e) && m.Get(e.Str(HostKey) ?? "") is { } host && f.Face(m, host, "inside", 0) != null)
            return (host, e.Num(AlongKey), k.Size(m, e).X, e.Str(FaceKey)!);
        return null;
    }

    /// <summary>A hosted element moved along its host (its middle) and up it (a sill, a mount), as its mode keeps it.</summary>
    public static void MoveAlong(ICommandContext ctx, Entity e, double? along, double? height)
    {
        var m = ctx.Model;
        if (Frames(ctx.Services) is not { } f) return;
        if (f.InsideOf(m, e) != null) { f.MoveInside(ctx, e, along, height); return; }
        if (KindOf(ctx.Services, m, e) is not { } k) return;
        var attrs = e.CloneAttrs();
        if (along is { } s && m.Get(e.Str(HostKey) ?? "") is { } host && f.Face(m, host, "inside", s) is { } hf) attrs[AlongKey] = Math.Round(hf.Along, 6);
        if (height is { } z) attrs[MountKey] = Math.Round(z, 6);
        var with = e.With(attrs: attrs);
        ctx.Replace(with);
        if (!k.OwnFollowers) Settle(ctx, k, with);
    }

    /// <summary>What <c>host.of</c> says of an element: its mode, host, and where it is on it (a room's anchor and distances derived now).</summary>
    public static JsonObject Describe(IModelView m, IServices s, Entity e)
    {
        var mode = ModeOf(m, s, e);
        var o = new JsonObject { ["id"] = e.Id, ["mode"] = mode.ToString().ToLowerInvariant() };
        var host = HostOf(m, s, e);
        if (host != null) { o["host"] = host.Id; o["hostName"] = host.Name; o["hostClass"] = host.Class; }
        if (e.Str(UnhostedFromKey) is { } was) o["unhostedFrom"] = was;
        if (mode == HostMode.Room && KindOf(s, m, e) is { } k && RoomPlace(m, s, k, e) is var (anchor, dx, dy, _))
        {
            o["anchor"] = anchor; o["dx"] = Math.Round(dx, 6); o["dy"] = Math.Round(dy, 6);
        }
        if (mode is HostMode.At or HostMode.Inside && host != null && Frames(s) is { } f && f.Face(m, host, "inside", 0) is { } hf)
            o["length"] = Math.Round(hf.Length, 6);
        // Along a wall: where its middle is, its width and depth, its face and its offset from it (what the Host snaps and Properties read).
        if (AlongOnHost(m, s, e) is var (_, along, width, face))
        {
            o["along"] = Math.Round(along, 6); o["width"] = Math.Round(width, 6); o["face"] = face;
            if (KindOf(s, m, e) is { } kd)
            {
                var size = kd.Size(m, e);
                o["depth"] = Math.Round(size.Y, 6); o["faceOffset"] = e.Num(FaceOffsetKey);
                // Its height on the host: the mount (to where mountAt says) and how tall it is, as host.move's height takes it.
                o["height"] = Math.Round(e.Num(MountKey), 6); o["tall"] = Math.Round(size.Z, 6); o["mountAt"] = e.Str(AtKey) ?? kd.DefaultMountAt;
            }
            else if (Frames(s)?.InsideOf(m, e) is var (_, _, _, sill, tall))
            {
                // A door's, a window's or an opening's sill over what it is measured from, and its height (host.move's height is the sill).
                o["height"] = Math.Round(sill, 6); o["tall"] = Math.Round(tall, 6); o["mountAt"] = "bottom";
            }
        }
        HostRefs.Describe(m, s, e, o);
        return o;
    }
}

/// <summary>
/// What keeps the one host relation's elements on their hosts (docs/plan-hosting.md §2; MEP's followers, decision 1501, made
/// general): after every command, the elements whose host changed are placed again by it (a wall trimmed on its own line keeps
/// them where they are, one turned end for end keeps their side), those moved on their own are measured again on their host (or
/// go onto the host they land on), a height given as an elevation becomes their mount; a wall split puts each on its part, a host
/// deleted lets them go where they are with the problem said, a host copied with them hosts the copies. A room changed keeps what
/// still stands in it and lets go what it no longer holds. A kind with followers of its own (MEP's devices) is left to them.
/// </summary>
sealed class HostedFollowers : ICommandFollowUp, IDeletionFollowers, ISplitFollower, ITransformFollowers
{
    static IEnumerable<(Entity E, IHostedKind K)> Hosted(ICommandContext ctx)
    {
        foreach (var k in ctx.Services.All<IHostedKind>())
        {
            if (k.OwnFollowers) continue;
            foreach (var cls in k.Classes)
                foreach (var e in ctx.Model.OfClass(cls))
                    if (e.Str(Hosts.HostKey) != null && k.Handles(ctx.Model, e)) yield return (e, k);
        }
    }

    static IHostedKind? Kind(ICommandContext ctx, Entity e)
    {
        if (e.Str(Hosts.HostKey) == null) return null;
        var k = Hosts.KindOf(ctx.Services, ctx.Model, e);
        return k is { OwnFollowers: false } ? k : null;
    }

    public JsonNode? After(ICommandContext ctx, IEdit edit, string command, JsonObject args, JsonNode? result)
    {
        var changes = edit.EntityChanges;
        if (changes.Count == 0 && edit.RelationChanges.Count == 0) return result;
        if (Hosts.Frames(ctx.Services) is not { } frames || ctx.Services.All<IHostedKind>().All(k => k.OwnFollowers)) return result;
        var m = ctx.Model;
        var touched = PlaneHosts.Touched(edit);
        var hostsChanged = new Dictionary<string, Change<Entity>>();
        var roomStoreys = new HashSet<string>();
        var own = new List<(Change<Entity> C, IHostedKind K)>();
        var any = false;
        foreach (var c in changes)
        {
            var x = c.After ?? c.Before!;
            if (c.Before != null && c.After != null && (frames.IsFaceHost(c.After) || frames.IsRoom(c.After))) hostsChanged[c.Id] = c;
            if ((frames.IsRoom(x) || x.Class == IfcClass.Slab && x.Str("finishOf") != null) && Spatial.StoreyOf(m, x.Id)?.Id is { } sid) roomStoreys.Add(sid);
            if (c.After is { } a && Kind(ctx, a) is { } k) own.Add((c, k));
            if (x.Class == IfcClass.BuildingStorey || x.Class.EndsWith("Type", StringComparison.Ordinal)) any = true;
        }
        var scan = hostsChanged.Count > 0 || roomStoreys.Count > 0 || any || touched.Any(id => m.Get(id) is { } t && frames.IsFaceHost(t));
        var done = new HashSet<string>();
        foreach (var (c, k) in own)
        {
            if (m.Get(c.Id) is not { } e || Kind(ctx, e) == null) continue;
            done.Add(e.Id);
            var hostChanged = hostsChanged.ContainsKey(e.Str(Hosts.HostKey)!);
            if (c.Before == null)
            {
                if (!hostChanged) Hosts.Remeasure(ctx, k, e);
            }
            else if (!hostChanged)
            {
                var moved = (k.Position(c.Before) - k.Position(e)).Length > 1e-9;
                // Moved by its x, y (not put somewhere on its host by a command that said where): measured again from where it is.
                var placedOnHost = c.Before.NumOrNull(Hosts.AlongKey) != e.NumOrNull(Hosts.AlongKey) || c.Before.Str(Hosts.HostKey) != e.Str(Hosts.HostKey)
                    || c.Before.Str(Hosts.FaceKey) != e.Str(Hosts.FaceKey) || c.Before.NumOrNull(Hosts.FaceOffsetKey) != e.NumOrNull(Hosts.FaceOffsetKey);
                if (moved && !placedOnHost) Hosts.Remeasure(ctx, k, e);
                // A height given as an elevation (Properties, a 3D lift): the mount moves by as much.
                if (m.Get(e.Id) is { } e2 && Kind(ctx, e2) != null)
                {
                    var (was, now) = (k.Elevation(m, c.Before), k.Elevation(m, e2));
                    if (Math.Abs(was - now) > 1e-9 && c.Before.NumOrNull(Hosts.MountKey) == e2.NumOrNull(Hosts.MountKey)
                        && Hosts.Placed(m, ctx.Services, k, e2) is { } placed && Math.Abs(placed.Elevation - now) > 1e-9)
                    {
                        var a = e2.CloneAttrs();
                        var under = e2.Str(Hosts.FaceKey) == "under";
                        a[Hosts.MountKey] = Math.Round(e2.Num(Hosts.MountKey) + (under ? was - now : now - was), 9);
                        ctx.Replace(e2.With(attrs: a));
                    }
                }
            }
            if (m.Get(e.Id) is { } settled && Kind(ctx, settled) is { } sk) Hosts.Settle(ctx, sk, settled);
        }
        if (!scan) return result;
        foreach (var (n, k) in Hosted(ctx).ToList())
        {
            if (done.Contains(n.Id)) continue;
            var hostId = n.Str(Hosts.HostKey)!;
            var host = m.Get(hostId);
            var e = n;
            if (host != null && frames.IsRoom(host))
            {
                if (!hostsChanged.ContainsKey(hostId) && !roomStoreys.Contains(Spatial.StoreyOf(m, n.Id)?.Id ?? "")) continue;
                // A room redrawn away from what stood in it lets it go where it is.
                if (frames.Room(m, host) is not { } frame || !frame.Holds(k.Position(n)))
                {
                    ctx.Replace(n.With(attrs: Hosts.Unhosted(n, host.Name)));
                    continue;
                }
                Hosts.Settle(ctx, k, e);
                continue;
            }
            if (hostsChanged.TryGetValue(hostId, out var hc)) e = Trimmed(ctx, e, hc.Before!, hc.After!);
            else if (!(touched.Contains(hostId) || host != null && (m.RelatingOf(hostId, IfcClass.RelDefinesByType) is { } type && touched.Contains(type.Id)
                || Spatial.StoreyOf(m, hostId) is { } st && touched.Contains(st.Id))
                || Hosts.OnWall(n) && Spatial.StoreyOf(m, n.Id)?.Id is { } sid && roomStoreys.Contains(sid))) continue;
            Hosts.Settle(ctx, k, e);
        }
        return result;
    }

    /// <summary>
    /// A wall changed on its own line (trimmed, extended, turned end for end), not moved: the element keeps its point, its
    /// <c>along</c> measured again from the new start (its side swapped when the wall runs the other way). Moved or turned, it keeps
    /// its <c>along</c> and goes with the wall.
    /// </summary>
    static Entity Trimmed(ICommandContext ctx, Entity e, Entity before, Entity after)
    {
        if (!Hosts.OnWall(e) || before.Attrs["start"] == null || after.Attrs["start"] == null || PathCurve.Of(before).IsArc || PathCurve.Of(after).IsArc) return e;
        var (a0, b0, a1, b1) = (Joins.Start(before), Joins.End(before), Joins.Start(after), Joins.End(after));
        if ((a0 - a1).Length < 1e-9 && (b0 - b1).Length < 1e-9) return e;
        if (((a1 - a0) - (b1 - b0)).Length < 1e-9) return e; // moved whole
        var (d0, d1) = (b0 - a0, b1 - a1);
        if (d0.Length < 1e-9 || d1.Length < 1e-9) return e;
        var (u0, u1) = (d0 * (1 / d0.Length), d1 * (1 / d1.Length));
        static double Cross(Vec2 p, Vec2 q) => p.X * q.Y - p.Y * q.X;
        if (Math.Abs(Cross(u0, u1)) > 1e-9 || Math.Abs(Cross(a1 - a0, u0)) > 1e-6) return e;
        var point = a0 + u0 * e.Num(Hosts.AlongKey);
        var attrs = e.CloneAttrs();
        attrs[Hosts.AlongKey] = Math.Round(Math.Clamp(Vec2.Dot(point - a1, u1), 0, d1.Length), 6);
        if (Vec2.Dot(u0, u1) < 0)
        {
            if (e.Str(Hosts.FaceKey) is "left" or "right") attrs[Hosts.FaceKey] = e.Str(Hosts.FaceKey) == "left" ? "right" : "left";
            else attrs[Hosts.FaceOffsetKey] = -e.Num(Hosts.FaceOffsetKey);
        }
        var with = e.With(attrs: attrs);
        ctx.Replace(with);
        return with;
    }

    public void Deleting(ICommandContext ctx, IReadOnlySet<string> deleting)
    {
        foreach (var (e, _) in Hosted(ctx).ToList())
            if (!deleting.Contains(e.Id) && deleting.Contains(e.Str(Hosts.HostKey)!))
                ctx.Replace(e.With(attrs: Hosts.Unhosted(e, ctx.Model.Get(e.Str(Hosts.HostKey)!)?.Name ?? e.Str(Hosts.HostKey))));
    }

    public void Parts(ICommandContext ctx, Entity was, IReadOnlyList<PathPiece> pieces)
    {
        if (Hosts.Frames(ctx.Services) is not { } f || !f.IsFaceHost(was) || was.Attrs["start"] == null) return;
        foreach (var (n, _) in Hosted(ctx).Where(x => x.E.Str(Hosts.HostKey) == was.Id && Hosts.OnWall(x.E)).ToList())
        {
            var along = n.Num(Hosts.AlongKey);
            var on = pieces.Where(p => along >= p.S0 - 1e-6 && along <= p.S1 + 1e-6).Select(p => (PathPiece?)p).FirstOrDefault();
            var a = n.CloneAttrs();
            if (on is not { } piece) a = Hosts.Unhosted(n, was.Name);
            else if (piece.Id == was.Id && Math.Abs(piece.S0) < 1e-12) continue;
            else { a[Hosts.HostKey] = piece.Id; a[Hosts.AlongKey] = Math.Round(along - piece.S0, 6); }
            ctx.Replace(n.With(attrs: a));
        }
    }

    public object? Before(ICommandContext ctx, IReadOnlySet<string> moving, IReadOnlySet<string> selected) => null;

    /// <summary>Copied with its host: the copy on the host's copy.</summary>
    public void After(ICommandContext ctx, object? state, Placement2D t, Placement2D plan, IReadOnlySet<string> moving, IReadOnlySet<string> selected, IReadOnlyDictionary<string, string> copies)
    {
        foreach (var (_, copyId) in copies)
        {
            if (ctx.Model.Get(copyId) is not { } c || Kind(ctx, c) == null) continue;
            if (c.Str(Hosts.HostKey) is { } h && copies.TryGetValue(h, out var hostCopy))
            {
                var a = c.CloneAttrs();
                a[Hosts.HostKey] = hostCopy;
                ctx.Replace(c.With(attrs: a));
            }
        }
    }
}
