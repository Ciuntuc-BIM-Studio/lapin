using System.Text.Json.Nodes;
using Lapin.Architecture;
using Lapin.Geometry;
using Lapin.Model;
using Lapin.Platform;
using Lapin.Platform.Coordination;

namespace Lapin.Mep;

/// <summary>
/// Hosted devices (forum topic 329, docs/plan-mep-hosted-devices.md, decisions 1500–1507): an MEP node whose place is measured
/// on a host — a wall's face, a ceiling's or a floor slab's underside, a floor's top — and worked out again whenever the host
/// changes. The host-local placement is the source of truth:
/// <list type="bullet">
/// <item><c>host</c>: the wall, slab or ceiling (<see cref="Ceilings.Class"/>); <c>hostFace</c>: <c>left</c> or <c>right</c> of a
/// wall's axis, <c>under</c> a ceiling or slab, on <c>top</c> of a floor.</item>
/// <item>On a wall: <c>along</c> its axis from its start, <c>faceOffset</c> proud of the face (0: its back on it), <c>mount</c> the
/// height of its centre (<c>mountAt</c>: <c>centre</c>, or <c>bottom</c>) over the finished floor of the room it is in
/// (<c>mountFrom</c>: <c>floor</c>; <c>level</c>: the storey's level).</item>
/// <item>Under a ceiling: its own x, y; <c>mount</c> how far it hangs under (0: against it, a pendant's drop). On a floor: over its top.</item>
/// <item><c>x</c>, <c>y</c>, <c>rotation</c>, <c>elevation</c> stay what every reader of a node reads, written back from the host after
/// every command that changed it (<see cref="HostedDeviceFollowers"/>), so ports, runs, tags, schedules and the 3D are as for any node.</item>
/// </list>
/// A node without a host is what it always was. IFC: <c>host</c> with <c>hostRelation</c> is written by the exporter as an
/// IfcRelConnectsElements from the host (<see cref="Relation"/>), the keys ride in Lapin_Intent.
/// </summary>
public static class HostedDevices
{
    public const string HostKey = "host", FaceKey = "hostFace", AlongKey = "along", FaceOffsetKey = "faceOffset";
    public const string MountKey = "mount", FromKey = "mountFrom", AtKey = "mountAt", RecessKey = "recess", RecessDepthKey = "recessDepth";
    /// <summary>The name of the IfcRelConnectsElements between a host and the device on it.</summary>
    public const string Relation = "Mounted on";
    /// <summary>How far from a wall's face a click still puts a device on it.</summary>
    public const double Reach = 0.6;
    /// <summary>A flush box's depth into its wall when its device does not say (indicative).</summary>
    public const double DefaultRecessDepth = 0.05;

    public static readonly string[] Faces = ["left", "right", "under", "top"];
    public static readonly string[] From = ["floor", "level"];
    public static readonly string[] At = ["centre", "bottom"];
    /// <summary>The roles that go on a ceiling when the host is not said; every other one on a wall.</summary>
    public static readonly HashSet<string> CeilingRoles = ["light", "diffuser", "grille", "sprinkler", "smokeDetector", "heatDetector"];

    public static bool IsHosted(Entity e) => e.Str(HostKey) != null && Nodes.IsNode(e);
    public static bool OnWall(Entity e) => e.Str(FaceKey) is "left" or "right";

    /// <summary>A device's mount when it has none of its own: a wall device at its role's height, one under a ceiling or on a floor against it.</summary>
    public static double DefaultMount(Role role, string face) => face is "left" or "right" ? role.Elevation : 0;
    public static double Mount(Entity e, Role role) => e.NumOrNull(MountKey) ?? DefaultMount(role, e.Str(FaceKey) ?? "left");
    /// <summary>The mount: its own, else its device type's (decision 1507), else its role's.</summary>
    public static double Mount(IModelView m, Entity e, Role role) => e.NumOrNull(MountKey) ?? DeviceTypes.Mount(m, e) ?? DefaultMount(role, e.Str(FaceKey) ?? "left");
    /// <summary>What its height is measured from: its own, else its type's, else the finished floor.</summary>
    public static string MountFrom(IModelView m, Entity e) => e.Str(FromKey) ?? DeviceTypes.MountFrom(m, e) ?? "floor";

    // ─── Finding a host ─────────────────────────────────────────────────────

    /// <summary>A wall face where a device may go: the wall, its side, how far along its axis, how far the point is from the face.</summary>
    public readonly record struct WallFace(Entity Wall, string Side, double Along, double Distance);

    /// <summary>The wall face on the storey nearest a point, within <paramref name="reach"/> of it (a point inside a wall: the face of its nearer half).</summary>
    public static WallFace? WallFaceNear(IModelView m, string? storeyId, Vec2 p, double reach)
    {
        WallFace? best = null;
        foreach (var w in m.OfClass(IfcClass.Wall))
        {
            if (Spatial.StoreyOf(m, w.Id)?.Id != storeyId || Walls.Section(m, w).Count == 0) continue;
            var length = PathCurve.Of(w).Length;
            var along = Openings.AlongOf(w, p);
            if (along < -1e-6 || along > length + 1e-6) continue;
            var (side, distance) = Measure(m, w, along, p);
            if (distance > reach) continue;
            if (best is { } b && distance >= b.Distance) continue;
            best = new WallFace(w, side, along, distance);
        }
        return best;
    }

    /// <summary>Which side of a wall a point is on at <paramref name="along"/>, and how far it is from that face (0 inside the wall).</summary>
    static (string Side, double Distance) Measure(IModelView m, Entity wall, double along, Vec2 p)
    {
        var f = Openings.FrameOf(m, wall, along);
        var off = Vec2.Dot(p - (f.Start + f.Dir * along), f.Left);
        var side = off >= f.Centre ? "left" : "right";
        var face = side == "left" ? f.YMax : f.YMin;
        var distance = side == "left" ? Math.Max(0, off - face) : Math.Max(0, face - off);
        return (side, distance);
    }

    /// <summary>The underside a device under a ceiling hangs from: a false ceiling's, or a slab's soffit (its lowest layer's bottom).</summary>
    public static double Underside(IModelView m, Entity host) => host.Class == Ceilings.Class
        ? Ceilings.Underside(m, host)
        : Slabs.Top(m, host) + (Slabs.Section(m, host) is { Count: > 0 } s ? s.Min(b => b.From) : 0);

    /// <summary>What is over a point of a storey: its false ceiling (the lowest), else the lowest slab whose soffit is more than a metre over the storey's level.</summary>
    public static Entity? CeilingOver(IModelView m, string? storeyId, Vec2 p)
    {
        var level = storeyId != null && m.Get(storeyId) is { } s ? s.Num("elevation") : 0;
        var ceiling = m.OfClass(Ceilings.Class)
            .Where(c => Spatial.StoreyOf(m, c.Id)?.Id == storeyId && Slabs.Contour(c) is { Count: >= 3 } k && Polygon2.Contains(k, p))
            .OrderBy(c => Ceilings.Underside(m, c)).FirstOrDefault();
        if (ceiling != null) return ceiling;
        return m.OfClass(IfcClass.Slab)
            .Where(x => x.Str("finishOf") == null && Slabs.Contour(x) is { Count: >= 3 } k && Polygon2.Contains(k, p) && Underside(m, x) > level + 1.0)
            .OrderBy(x => Underside(m, x)).FirstOrDefault();
    }

    /// <summary>The floor slab of a storey under a point (its top nearest the storey's level).</summary>
    public static Entity? FloorUnder(IModelView m, string? storeyId, Vec2 p)
    {
        var level = storeyId != null && m.Get(storeyId) is { } s ? s.Num("elevation") : 0;
        return m.OfClass(IfcClass.Slab)
            .Where(x => x.Str("finishOf") == null && Spatial.StoreyOf(m, x.Id)?.Id == storeyId && Slabs.Contour(x) is { Count: >= 3 } k && Polygon2.Contains(k, p))
            .OrderBy(x => Math.Abs(Slabs.Top(m, x) - level)).FirstOrDefault();
    }

    /// <summary>The finished floor at a point of a storey: the room's level there and its floor finish; else the storey's level.</summary>
    public static double FinishedFloor(IModelView m, string? storeyId, Vec2 p)
    {
        var level = storeyId != null && m.Get(storeyId) is { } s ? s.Num("elevation") : 0;
        foreach (var room in m.OfClass(Rooms.Class))
        {
            if (Spatial.StoreyOf(m, room.Id)?.Id != storeyId || Rooms.Stored(room) is not { } o || !o.Holds(p)) continue;
            return Spatial.Base(m, room) + (RoomFinishes.FinishedOf(m, room, o)?.FloorThickness ?? 0);
        }
        return level;
    }

    // ─── Placing ────────────────────────────────────────────────────────────

    /// <summary>
    /// The host keys a new device takes at a point of a storey: <paramref name="kind"/> <c>auto</c> (a ceiling role under the
    /// ceiling over it, any other on the wall face within reach), <c>wall</c>, <c>ceiling</c>, <c>floor</c>, or a host's id
    /// (with <paramref name="face"/> for its side); <c>none</c> or nothing found: unhosted. False when nothing hosts it.
    /// </summary>
    public static bool Host(IModelView m, JsonObject attrs, Role role, string storeyId, Vec2 p, string? kind, string? face, string? mounting = null)
    {
        kind ??= "auto";
        if (kind == "none") return false;
        if (kind == "auto") kind = mounting ?? (CeilingRoles.Contains(role.Id) ? "ceiling" : "wall");
        if (m.Get(kind) is { } given)
        {
            if (given.Class == IfcClass.Wall)
            {
                var along = Math.Clamp(Openings.AlongOf(given, p), 0, PathCurve.Of(given).Length);
                var side = face is "left" or "right" ? face : Measure(m, given, along, p).Side;
                SetWall(attrs, given.Id, side, along);
                return true;
            }
            if (given.Class is IfcClass.Slab or Ceilings.Class)
            {
                attrs[HostKey] = given.Id;
                attrs[FaceKey] = face == "top" && given.Class == IfcClass.Slab ? "top" : "under";
                attrs["hostRelation"] = Relation;
                return true;
            }
            throw new CommandException($"A device goes on a wall, a floor or a ceiling, not on „{given.Name}”.");
        }
        switch (kind)
        {
            case "wall":
                if (WallFaceNear(m, storeyId, p, Reach) is not { } wf) return false;
                SetWall(attrs, wf.Wall.Id, wf.Side, wf.Along);
                return true;
            case "ceiling":
                if (CeilingOver(m, storeyId, p) is not { } c) return false;
                attrs[HostKey] = c.Id; attrs[FaceKey] = "under"; attrs["hostRelation"] = Relation;
                return true;
            case "floor":
                if (FloorUnder(m, storeyId, p) is not { } fl) return false;
                attrs[HostKey] = fl.Id; attrs[FaceKey] = "top"; attrs["hostRelation"] = Relation;
                return true;
        }
        throw new CommandException("A device's host is auto, wall, ceiling, floor, none or an element's id.");
    }

    static void SetWall(JsonObject attrs, string wallId, string side, double along)
    {
        attrs[HostKey] = wallId; attrs[FaceKey] = side; attrs[AlongKey] = Math.Round(along, 6); attrs["hostRelation"] = Relation;
    }

    /// <summary>The host keys taken off: the device stays where it is, a node like any other.</summary>
    public static JsonObject Unhosted(Entity e)
    {
        var a = e.CloneAttrs();
        foreach (var k in new[] { HostKey, FaceKey, AlongKey, "hostRelation" }) a.Remove(k);
        return a;
    }

    // ─── Where it is ────────────────────────────────────────────────────────

    /// <summary>The node's x, y, rotation (degrees) and elevation (its bottom over its storey) as its host places it; null when it has no host there.</summary>
    public static (double X, double Y, double Rotation, double Elevation)? Placed(IModelView m, Entity e)
    {
        if (Nodes.RoleOf(e) is not { } role || m.Get(e.Str(HostKey) ?? "") is not { } host) return null;
        var size = Nodes.Size(m, e, role);
        var storeyZ = Nodes.StoreyZ(m, e);
        var mount = Mount(m, e, role);
        if (host.Class == IfcClass.Wall && OnWall(e))
        {
            if (Walls.Section(m, host).Count == 0) return null;
            var along = Math.Clamp(e.Num(AlongKey), 0, PathCurve.Of(host).Length);
            var f = Openings.FrameOf(m, host, along);
            var left = e.Str(FaceKey) == "left";
            var n = left ? f.Left : -f.Left;
            var at = f.Start + f.Dir * along + f.Left * (left ? f.YMax : f.YMin) + n * (size.Y / 2 + e.Num(FaceOffsetKey));
            var rotation = ((Math.Atan2(n.X, -n.Y) * 180 / Math.PI) % 360 + 360) % 360;
            var reference = MountFrom(m, e) == "level" ? storeyZ : FinishedFloor(m, Spatial.StoreyOf(m, e.Id)?.Id, at);
            var bottom = reference + mount - (e.Str(AtKey) == "bottom" ? 0 : size.Z / 2);
            return (at.X, at.Y, rotation, bottom - storeyZ);
        }
        if (host.Class is IfcClass.Slab or Ceilings.Class)
        {
            var z = e.Str(FaceKey) == "top" && host.Class == IfcClass.Slab ? Slabs.Top(m, host) + mount : Underside(m, host) - mount - size.Z;
            return (e.Num("x"), e.Num("y"), e.Num("rotation"), z - storeyZ);
        }
        return null;
    }

    /// <summary>The device written where its host places it (its runs following); false when nothing changed.</summary>
    public static bool Settle(ICommandContext ctx, Entity e)
    {
        if (Placed(ctx.Model, e) is not var (x, y, rotation, elevation)) return false;
        static double R(double v) => Math.Round(v, 9);
        static bool Same(double? a, double b) => a is { } v && Math.Abs(v - b) < 1e-9;
        if (Same(e.NumOrNull("x"), R(x)) && Same(e.NumOrNull("y"), R(y)) && Same(e.NumOrNull("rotation"), R(rotation)) && Same(e.NumOrNull("elevation"), R(elevation))) return false;
        var a = e.CloneAttrs();
        a["x"] = R(x); a["y"] = R(y); a["rotation"] = R(rotation); a["elevation"] = R(elevation);
        ctx.Replace(e.With(attrs: a));
        Runs.RefollowOn(ctx, e.Id);
        return true;
    }

    /// <summary>
    /// A device moved on its own (its x, y carried): on a wall, measured again along it, on the face of the side it is on now,
    /// or put on another wall's face when that one is nearer; on another storey than its host (copied to storeys), on the
    /// wall face there within reach, else unhosted. Under a ceiling or on a floor, its x, y are its own: a new host found
    /// when it leaves its host's outline.
    /// </summary>
    public static void Remeasure(ICommandContext ctx, Entity e)
    {
        var m = ctx.Model;
        var p = Nodes.Position(e);
        var storeyId = Spatial.StoreyOf(m, e.Id)?.Id;
        var host = m.Get(e.Str(HostKey) ?? "");
        var role = Nodes.RoleOf(e)!;
        var size = Nodes.Size(m, e, role);
        if (host == null) { ctx.Replace(e.With(attrs: Unhosted(e))); return; }
        var sameStorey = Spatial.StoreyOf(m, host.Id)?.Id == storeyId;
        if (host.Class == IfcClass.Wall && OnWall(e))
        {
            // The point it stands on, its back on the face: where it was asked to go less its depth and offset towards the room.
            var length = PathCurve.Of(host).Length;
            var along = Math.Clamp(Openings.AlongOf(host, p), 0, length);
            var f = Openings.FrameOf(m, host, along);
            var n = e.Str(FaceKey) == "left" ? f.Left : -f.Left;
            var back = p - n * (size.Y / 2 + e.Num(FaceOffsetKey));
            var (side, own) = sameStorey ? Measure(m, host, along, back) : ("", double.MaxValue);
            var other = WallFaceNear(m, storeyId, back, sameStorey ? Math.Min(own, Reach) : Reach);
            var a = e.CloneAttrs();
            if (other is { } o && (o.Wall.Id != host.Id || !sameStorey) && o.Distance < own - 1e-6) SetWall(a, o.Wall.Id, o.Side, o.Along);
            else if (sameStorey) SetWall(a, host.Id, side, along);
            else a = Unhosted(e);
            ctx.Replace(e.With(attrs: a));
            return;
        }
        var contour = Slabs.Contour(host);
        if (sameStorey || host.Class == IfcClass.Slab && e.Str(FaceKey) == "under")
            if (contour.Count >= 3 && Polygon2.Contains(contour, p)) return;
        var found = e.Str(FaceKey) == "top" ? FloorUnder(m, storeyId, p) : CeilingOver(m, storeyId, p);
        var attrs = e.CloneAttrs();
        if (found != null) attrs[HostKey] = found.Id; else attrs = Unhosted(e);
        ctx.Replace(e.With(attrs: attrs));
    }

    /// <summary>The fields a device shows besides a node's: its host and where it is on it.</summary>
    public static readonly FieldDescriptor[] Fields =
    [
        new(HostKey, "Host", "ref", ReadOnly: true), new(FaceKey, "Host face", "choice", Choices: Faces),
        new(AlongKey, "Along the wall", "length", Min: 0), new(FaceOffsetKey, "Offset from the face", "length"),
        new(MountKey, "Mounting height", "length"), new(FromKey, "Height from", "choice", Choices: From), new(AtKey, "Height to", "choice", Choices: At),
        new(RecessKey, "Flush box (recess)", "bool"), new(RecessDepthKey, "Recess depth", "length", Min: 0.005, Max: 0.3),
    ];
}

/// <summary>
/// What keeps hosted devices on their hosts (decision 1501): after every command, the devices whose host changed are placed
/// again by it (a wall trimmed on its own line keeps them where they are, a wall turned end for end keeps their side), those
/// moved on their own slide along their host, a height given as an elevation becomes their mount; a wall split puts each on
/// its part, a host deleted lets them go where they are, a host copied with them hosts the copies, a 3D lift is a mount.
/// </summary>
sealed class HostedDeviceFollowers : ICommandFollowUp, IDeletionFollowers, ISplitFollower, ITransformFollowers, IElementRise
{
    static bool IsHost(Entity e) => e.Class is IfcClass.Wall or IfcClass.Slab or Ceilings.Class;

    public JsonNode? After(ICommandContext ctx, IEdit edit, string command, JsonObject args, JsonNode? result)
    {
        var changes = edit.EntityChanges;
        if (changes.Count == 0) return result;
        var hosts = new Dictionary<string, Change<Entity>>();
        var roomStoreys = new HashSet<string>();
        var devices = new List<Change<Entity>>();
        foreach (var c in changes)
        {
            if (c.Before != null && c.After != null && IsHost(c.After)) hosts[c.Id] = c;
            if ((c.After ?? c.Before) is { } x && (x.Class == Rooms.Class || x.Class == IfcClass.Slab && x.Str("finishOf") != null) && Spatial.StoreyOf(ctx.Model, x.Id)?.Id is { } sid) roomStoreys.Add(sid);
            if (c.After is { } a && HostedDevices.IsHosted(a)) devices.Add(c);
        }
        if (hosts.Count == 0 && devices.Count == 0 && roomStoreys.Count == 0) return result;
        var done = new HashSet<string>();
        foreach (var c in devices)
        {
            if (ctx.Model.Get(c.Id) is not { } e || !HostedDevices.IsHosted(e)) continue;
            done.Add(e.Id);
            var hostChanged = hosts.ContainsKey(e.Str(HostedDevices.HostKey)!);
            if (c.Before == null)
            {
                if (!hostChanged) HostedDevices.Remeasure(ctx, e);
            }
            else if (!hostChanged)
            {
                var moved = Math.Abs(c.Before.Num("x") - e.Num("x")) > 1e-9 || Math.Abs(c.Before.Num("y") - e.Num("y")) > 1e-9;
                // Moved by its x, y (not put somewhere on its host by a command that said where): measured again from where it is.
                var placedOnHost = c.Before.NumOrNull(HostedDevices.AlongKey) != e.NumOrNull(HostedDevices.AlongKey) || c.Before.Str(HostedDevices.HostKey) != e.Str(HostedDevices.HostKey);
                if (moved && !placedOnHost) HostedDevices.Remeasure(ctx, e);
                // A height given as an elevation (Properties, a profile's grip): the mount moves by as much.
                var e2 = ctx.Model.Get(e.Id)!;
                if (c.Before.NumOrNull("elevation") is { } was && e2.NumOrNull("elevation") is { } now && Math.Abs(was - now) > 1e-9
                    && c.Before.NumOrNull(HostedDevices.MountKey) == e2.NumOrNull(HostedDevices.MountKey) && Nodes.RoleOf(e2) is { } role
                    // Not where its host puts it (a command that settled it, as a type's change does, wrote it there itself).
                    && HostedDevices.Placed(ctx.Model, e2) is { } placed && Math.Abs(placed.Elevation - now) > 1e-9)
                {
                    var a = e2.CloneAttrs();
                    var under = e2.Str(HostedDevices.FaceKey) == "under";
                    a[HostedDevices.MountKey] = Math.Round(HostedDevices.Mount(ctx.Model, e2, role) + (under ? was - now : now - was), 9);
                    ctx.Replace(e2.With(attrs: a));
                }
            }
            if (ctx.Model.Get(e.Id) is { } settled && HostedDevices.IsHosted(settled)) HostedDevices.Settle(ctx, settled);
        }
        if (hosts.Count == 0 && roomStoreys.Count == 0) return result;
        foreach (var n in Nodes.All(ctx.Model).Where(HostedDevices.IsHosted).ToList())
        {
            if (done.Contains(n.Id)) continue;
            var hostId = n.Str(HostedDevices.HostKey)!;
            var e = n;
            if (hosts.TryGetValue(hostId, out var hc)) e = Trimmed(ctx, e, hc.Before!, hc.After!);
            else if (!(HostedDevices.OnWall(n) && Spatial.StoreyOf(ctx.Model, n.Id)?.Id is { } sid && roomStoreys.Contains(sid))) continue;
            HostedDevices.Settle(ctx, e);
        }
        return result;
    }

    /// <summary>
    /// A wall changed on its own line (trimmed, extended, turned end for end), not moved: the device keeps its point, its
    /// <c>along</c> measured again from the new start (and its side swapped when the wall runs the other way). Moved or turned,
    /// it keeps its <c>along</c> and goes with the wall.
    /// </summary>
    static Entity Trimmed(ICommandContext ctx, Entity e, Entity before, Entity after)
    {
        if (after.Class != IfcClass.Wall || !HostedDevices.OnWall(e) || PathCurve.Of(before).IsArc || PathCurve.Of(after).IsArc) return e;
        var (a0, b0, a1, b1) = (Walls.Start(before), Walls.End(before), Walls.Start(after), Walls.End(after));
        if ((a0 - a1).Length < 1e-9 && (b0 - b1).Length < 1e-9) return e;
        if (((a1 - a0) - (b1 - b0)).Length < 1e-9) return e; // moved whole
        var (d0, d1) = (b0 - a0, b1 - a1);
        if (d0.Length < 1e-9 || d1.Length < 1e-9) return e;
        var (u0, u1) = (d0 * (1 / d0.Length), d1 * (1 / d1.Length));
        static double Cross(Vec2 p, Vec2 q) => p.X * q.Y - p.Y * q.X;
        if (Math.Abs(Cross(u0, u1)) > 1e-9 || Math.Abs(Cross(a1 - a0, u0)) > 1e-6) return e;
        var point = a0 + u0 * e.Num(HostedDevices.AlongKey);
        var attrs = e.CloneAttrs();
        attrs[HostedDevices.AlongKey] = Math.Round(Math.Clamp(Vec2.Dot(point - a1, u1), 0, d1.Length), 6);
        if (Vec2.Dot(u0, u1) < 0) attrs[HostedDevices.FaceKey] = e.Str(HostedDevices.FaceKey) == "left" ? "right" : "left";
        var with = e.With(attrs: attrs);
        ctx.Replace(with);
        return with;
    }

    public void Deleting(ICommandContext ctx, IReadOnlySet<string> deleting)
    {
        foreach (var n in Nodes.All(ctx.Model).Where(x => !deleting.Contains(x.Id)).ToList())
        {
            var e = n;
            if (HostedDevices.IsHosted(e) && deleting.Contains(e.Str(HostedDevices.HostKey)!))
            {
                e = e.With(attrs: HostedDevices.Unhosted(e));
                ctx.Replace(e);
            }
            // A two-way partner deleted: the switch lets go of it.
            if (SwitchLegs.PartnerOf(e) is { } partner && deleting.Contains(partner))
            {
                e = e.With(attrs: SwitchLegs.Unpaired(e));
                ctx.Replace(e);
            }
            // A light deleted is out of its switch's leg.
            if (SwitchLegs.LightsOf(e) is { Count: > 0 } lights && lights.Any(deleting.Contains))
                ctx.Replace(e.With(attrs: SwitchLegs.WithLights(e, [.. lights.Where(l => !deleting.Contains(l))])));
        }
    }

    public void Parts(ICommandContext ctx, Entity was, IReadOnlyList<PathPiece> pieces)
    {
        if (was.Class != IfcClass.Wall) return;
        foreach (var n in Nodes.All(ctx.Model).Where(x => HostedDevices.IsHosted(x) && x.Str(HostedDevices.HostKey) == was.Id && HostedDevices.OnWall(x)).ToList())
        {
            var along = n.Num(HostedDevices.AlongKey);
            var on = pieces.Where(p => along >= p.S0 - 1e-6 && along <= p.S1 + 1e-6).Select(p => (PathPiece?)p).FirstOrDefault();
            var a = n.CloneAttrs();
            if (on is not { } piece) a = HostedDevices.Unhosted(n);
            else if (piece.Id == was.Id && Math.Abs(piece.S0) < 1e-12) continue;
            else { a[HostedDevices.HostKey] = piece.Id; a[HostedDevices.AlongKey] = Math.Round(along - piece.S0, 6); }
            ctx.Replace(n.With(attrs: a));
        }
    }

    public object? Before(ICommandContext ctx, IReadOnlySet<string> moving, IReadOnlySet<string> selected) => null;

    /// <summary>Copied with its host: the copy on the host's copy (and a switch's copy switching the copies of its lights).</summary>
    public void After(ICommandContext ctx, object? state, Placement2D t, Placement2D plan, IReadOnlySet<string> moving, IReadOnlySet<string> selected, IReadOnlyDictionary<string, string> copies)
    {
        foreach (var (_, copyId) in copies)
        {
            if (ctx.Model.Get(copyId) is not { } c || !Nodes.IsNode(c)) continue;
            var a = c.CloneAttrs();
            var changed = false;
            if (c.Str(HostedDevices.HostKey) is { } h && copies.TryGetValue(h, out var hostCopy)) { a[HostedDevices.HostKey] = hostCopy; changed = true; }
            if (SwitchLegs.PartnerOf(c) is { } partner)
            {
                // A two-way partner copied too pairs with the copy; else the copy is a switch of its own.
                if (copies.TryGetValue(partner, out var pc)) a[SwitchLegs.PartnerKey] = pc; else a.Remove(SwitchLegs.PartnerKey);
                changed = true;
            }
            if (SwitchLegs.LightsOf(c) is { Count: > 0 } lights && lights.Any(copies.ContainsKey))
            {
                a = SwitchLegs.WithLights(c.With(attrs: a), [.. lights.Select(l => copies.TryGetValue(l, out var lc) ? lc : l)]);
                changed = true;
            }
            if (changed) ctx.Replace(c.With(attrs: a));
        }
    }

    public bool Handles(Entity e) => HostedDevices.IsHosted(e);

    /// <summary>A 3D move's vertical part: the mount (under a ceiling, the drop the other way).</summary>
    public bool Lift(ICommandContext ctx, Entity e, double dz)
    {
        if (Nodes.RoleOf(e) is not { } role) return false;
        var a = e.CloneAttrs();
        var under = e.Str(HostedDevices.FaceKey) == "under";
        a[HostedDevices.MountKey] = Math.Round(HostedDevices.Mount(ctx.Model, e, role) + (under ? -dz : dz), 9);
        ctx.Replace(e.With(attrs: a));
        return true;
    }
}

/// <summary>
/// A flush box's recess (decision 1503): a wall device whose <c>recess</c> is set cuts a box of its width and height,
/// <c>recessDepth</c> deep (50 mm by default), into its wall from the face it is on, as a provision opening of the wall.
/// </summary>
sealed class DeviceRecesses : IProvisionOpenings
{
    public IEnumerable<ProvisionOpening> Of(IModelView m, IServices services, Entity? host, double offset = 0)
    {
        if (host != null && host.Class != IfcClass.Wall) return [];
        var o = new List<ProvisionOpening>();
        // A wall's build reads the devices near it only (as the runs, decision 296): the device classes, which runs share,
        // listed without noting them, the wall's cells noted, and the devices hosted on it read again through the model as
        // given. Read whole (m.OfClass), every run's edit built every wall again.
        IEnumerable<Entity> devices;
        if (host == null) devices = Nodes.All(m);
        else
        {
            if (MepProvisions.PlanBox(m, host) is not { } box) return [];
            var near = (box.Min.At(0), box.Max.At(0));
            devices = Nodes.Classes.SelectMany(c => NearReads.Candidates(m, c, near))
                .Where(e => Nodes.IsNode(e) && e.Str(HostedDevices.HostKey) == host.Id)
                .Select(e => m.Get(e.Id)).OfType<Entity>().Where(Nodes.IsNode).ToList();
        }
        foreach (var e in devices)
        {
            if (!HostedDevices.IsHosted(e) || !HostedDevices.OnWall(e) || !DeviceTypes.Recess(m, e) || e.Str("phaseDemolished") != null) continue;
            if (m.Get(e.Str(HostedDevices.HostKey)!) is not { Class: IfcClass.Wall } wall || (host != null && wall.Id != host.Id)) continue;
            if (Nodes.RoleOf(e) is not { } role || Walls.Section(m, wall).Count == 0) continue;
            var size = Nodes.Size(m, e, role);
            var along = Math.Clamp(e.Num(HostedDevices.AlongKey), 0, PathCurve.Of(wall).Length);
            var f = Openings.FrameOf(m, wall, along);
            var left = e.Str(HostedDevices.FaceKey) == "left";
            var thickness = f.YMax - f.YMin;
            var depth = Math.Min(e.NumOrNull(HostedDevices.RecessDepthKey) ?? HostedDevices.DefaultRecessDepth, thickness - 0.01);
            if (depth <= 0) continue;
            var (w, h) = (size.X + 2 * offset, size.Z + 2 * offset);
            // Its middle where the device's is, over the wall's base.
            var zc = Nodes.StoreyZ(m, e) + e.Num("elevation") + size.Z / 2 - f.Base;
            var (face, inner) = left ? (f.YMax, f.YMax - depth) : (f.YMin, f.YMin + depth);
            var (y0, y1) = (Math.Min(face, inner), Math.Max(face, inner));
            var exact = Box(f, along, zc, w, h, y0, y1);
            var cutter = Box(f, along, zc, w, h, left ? y0 : y0 - 0.05, left ? y1 + 0.05 : y1);
            if (exact == null || cutter == null) continue;
            o.Add(new ProvisionOpening($"recess:{e.Id}", e.Id, wall.Id, OpeningVoids.Wall, OpeningVoids.Rectangle, w, h, depth, exact, cutter, Spatial.StoreyOf(m, wall.Id)?.Id) { Along = f.Dir });
        }
        return o;
    }

    static Solid? Box(Openings.WallFrame f, double u, double zc, double w, double h, double y0, double y1)
    {
        var outline = new[] { new Vec2(u - w / 2, zc - h / 2), new Vec2(u + w / 2, zc - h / 2), new Vec2(u + w / 2, zc + h / 2), new Vec2(u - w / 2, zc + h / 2) }
            .Select(p => f.At(p.X, y0, p.Y)).ToList();
        return Prism.Extrude(outline, null, f.At(0, y1, 0) - f.At(0, y0, 0), "provision");
    }
}
