using System.Text.Json.Nodes;
using Lapin.Geometry;
using Lapin.Model;

namespace Lapin.Platform;

/// <summary>
/// An alignment locked to a named face (forum topic 421, item 4, stage A3; docs/plan-modelling-workflow-421.md §4): an element
/// aligned in 3D onto a wall's side, a slab's top or a beam's side with Lock is linked to that face through <see cref="Pins"/>
/// (<c>lockedTo: {kind: "face", id, face, label, point, normal}</c>, and pinned, as a lock to a grid axis is) and follows it when
/// the face moves: the wall moved, turned, made thicker, its type changed. The face is found again by its role (<see cref="ElementFaces"/>:
/// worked out from attributes, not from the B-rep, so stable), and its plane is kept with the lock as it was last followed.
/// <list type="bullet">
/// <item>Two upright planes: the element is carried in plan, square to the face when it stays parallel (sliding along it is not
/// followed, as Revit's padlock keeps only the alignment), turned with it when it turns, about where the old and the new face meet.</item>
/// <item>Any other face (a slab's top, a roof's slope): followed along its normal while it keeps its direction (up or down through
/// <see cref="ElementRise"/>); a face that tilts is not turned onto (an element standing on a storey never tips over): the lock
/// takes the new plane and the element stays.</item>
/// <item>The host deleted: the lock goes (the element stays pinned where it is), and the command's result names it (<c>locksLost</c>).
/// A face that cannot be found (a wall turned curved) leaves the element where it is, still locked.</item>
/// </list>
/// After every command, in its undo step. Large models: the hosts carry the ids locked to them (<see cref="ByKey"/>), so only what
/// the command touched (its entities, their types and storeys) is looked at, never every element; a follower that moves is itself
/// looked at next (a chain of locks), each once.
/// </summary>
public static class FaceLocks
{
    public const string Kind = "face";

    /// <summary>On a host: the ids locked to one of its faces (a hint, each checked against the follower's own lock).</summary>
    public const string ByKey = "faceLockedBy";

    static JsonArray J(Vec3 v) => new(Math.Round(v.X, 9), Math.Round(v.Y, 9), Math.Round(v.Z, 9));
    static Vec3? V(JsonNode? n) => n is JsonArray { Count: >= 3 } a && Json.Number(a[0]) is { } x && Json.Number(a[1]) is { } y && Json.Number(a[2]) is { } z ? new Vec3(x, y, z) : null;

    static double SinTol => Math.Sin(ElementAlign.AngleTolerance);

    /// <summary>Whether a lock is one to a face.</summary>
    public static bool Is(JsonNode? lockedTo) => lockedTo is JsonObject o && (string?)o["kind"] == Kind;

    /// <summary>
    /// The lock to the named face of <paramref name="hostId"/>: <paramref name="role"/>'s when given, else the face at the point
    /// picked facing that way (either sense); null when the element has no flat named face there.
    /// </summary>
    public static JsonObject? Target(ICommandContext ctx, string? hostId, string? role, Vec3 point, Vec3 normal)
    {
        if (string.IsNullOrEmpty(hostId) || ctx.Model.Get(hostId) is not { } host) return null;
        var faces = ElementFaces.Of(ctx.Services, host, ctx.Model);
        if (faces.Count == 0) return null;
        var n = normal.Normalized();
        ElementFace? Near(Vec3 d) => ElementFaces.At(faces, point, d) is { IsEdge: false } f
            && Vec3.Cross(f.Normal.Normalized(), d).Length <= SinTol && Math.Abs(Vec3.Dot(point - f.Outline[0], f.Normal.Normalized())) < 0.01 ? f : null;
        var face = !string.IsNullOrEmpty(role) ? faces.FirstOrDefault(f => f.Role == role && !f.IsEdge) : Near(n) ?? Near(-n);
        if (face == null) return null;
        // A band of a layered wall lies on its side: the side itself is the steadier face (as a hosted plane takes it).
        if (face.Role.StartsWith("Zone[", StringComparison.Ordinal)
            && faces.FirstOrDefault(g => !g.IsEdge && !g.Role.StartsWith("Zone[", StringComparison.Ordinal)
                && Vec3.Dot(g.Normal.Normalized(), face.Normal.Normalized()) > 0.9999 && Math.Abs(Vec3.Dot(g.Outline[0] - face.Outline[0], face.Normal.Normalized())) < 1e-6) is { } side)
            face = side;
        return new JsonObject
        {
            ["kind"] = Kind, ["id"] = host.Id, ["face"] = face.Role, ["label"] = face.Label,
            ["point"] = J(face.Outline[0]), ["normal"] = J(face.Normal.Normalized()),
        };
    }

    /// <summary>The target given by role (element.lockTo's <c>{kind: "face", id, face}</c>): its plane as it is now; refused when there is no such face.</summary>
    public static JsonObject Resolve(ICommandContext ctx, JsonObject target)
    {
        var id = (string?)target["id"];
        var role = (string?)target["face"];
        if (string.IsNullOrEmpty(role) || Target(ctx, id, role, Vec3.Zero, Vec3.UnitZ) is not { } t)
            throw new CommandException("There is no such face: name an element and one of its faces (core.faces).");
        return t;
    }

    /// <summary>The elements linked to the face (and pinned), the host told their ids. A door or a window goes with its wall, and the host itself stays.</summary>
    public static int Lock(ICommandContext ctx, IReadOnlyList<string> ids, JsonObject target)
    {
        var hostId = (string?)target["id"] ?? "";
        var (members, groups) = Groups.Expand(ctx.Model, ids);
        var all = members.Concat(groups).Distinct().ToList();
        if (all.Contains(hostId)) throw new CommandException("An element is not locked to its own face: pick a face of another element.");
        foreach (var id in all)
            if (ctx.Model.RelatingOf(id, IfcClass.RelFillsElement) != null)
                throw new CommandException("A door or a window moves with its wall: align it without the lock.");
        var changed = Pins.LockTo(ctx, ids, target);
        if (ctx.Model.Get(hostId) is { } host)
        {
            var attrs = host.CloneAttrs();
            var by = (attrs[ByKey] as JsonArray)?.Select(x => (string?)x).OfType<string>().ToList() ?? [];
            // Only those still locked to it: what was unlocked or deleted since drops out as the list is written again.
            by = [.. by.Where(x => ctx.Model.Get(x) is { } e && LockedTo(e, hostId) != null).Concat(all).Distinct()];
            attrs[ByKey] = new JsonArray([.. by.Select(x => (JsonNode)x)]);
            ctx.Replace(host.With(attrs: attrs));
        }
        return changed;
    }

    static JsonObject? LockedTo(Entity e, string hostId) =>
        e.Attrs[Pins.LockedToKey] is JsonObject o && (string?)o["kind"] == Kind && (string?)o["id"] == hostId ? o : null;

    public static void Register(IModuleRegistry r) => r.Service<ICommandFollowUp>(new Follow());

    /// <summary>After every command: what is locked to a face of what it touched, carried onto the face again.</summary>
    sealed class Follow : ICommandFollowUp
    {
        public JsonNode? After(ICommandContext ctx, IEdit edit, string command, JsonObject args, JsonNode? result)
        {
            var changes = edit.EntityChanges;
            if (changes.Count == 0 && edit.RelationChanges.Count == 0) return result;
            var m = ctx.Model;
            var lost = new List<Entity>();
            // A host deleted: its followers let go (still pinned where they are).
            foreach (var c in changes)
                if (c.After == null && c.Before?.Attrs[ByKey] is JsonArray gone)
                    foreach (var fid in gone.Select(x => (string?)x).OfType<string>().Distinct())
                        if (m.Get(fid) is { } fe && LockedTo(fe, c.Id) != null)
                        {
                            var attrs = fe.CloneAttrs();
                            attrs.Remove(Pins.LockedToKey);
                            ctx.Replace(fe.With(attrs: attrs));
                            lost.Add(fe);
                        }
            // The hosts: what the command touched that carries followers, and the elements of a type or a storey it touched.
            var queue = new Queue<string>();
            var seen = new HashSet<string>();
            void Consider(string id) { if (seen.Add(id) && m.Get(id)?.Attrs[ByKey] is JsonArray) queue.Enqueue(id); }
            foreach (var id in PlaneHosts.Touched(edit))
            {
                if (m.Get(id) is not { } e) continue;
                Consider(id);
                if (e.Class.EndsWith("Type", StringComparison.Ordinal))
                    foreach (var x in m.RelatedOf(id, IfcClass.RelDefinesByType)) Consider(x.Id);
                else if (e.Class == IfcClass.BuildingStorey)
                    foreach (var x in m.RelatedOf(id, IfcClass.RelContainedInSpatialStructure)) Consider(x.Id);
            }
            while (queue.Count > 0)
            {
                var hostId = queue.Dequeue();
                if (m.Get(hostId)?.Attrs[ByKey] is not JsonArray by) continue;
                foreach (var fid in by.Select(x => (string?)x).OfType<string>().Distinct().ToList())
                    if (m.Get(fid) is { } follower && LockedTo(follower, hostId) is { } lk && m.Get(hostId) is { } host && Carry(ctx, host, follower, lk))
                        Consider(fid);
            }
            if (lost.Count == 0) return result;
            var told = new JsonArray([.. lost.Select(p => (JsonNode)new JsonObject { ["id"] = p.Id, ["name"] = p.Name })]);
            if (result is JsonObject r) { r["locksLost"] = told; return r; }
            return result == null ? new JsonObject { ["locksLost"] = told } : result;
        }
    }

    /// <summary>The follower carried onto its face as the face is now; true when it moved.</summary>
    static bool Carry(ICommandContext ctx, Entity host, Entity follower, JsonObject lk)
    {
        if (V(lk["point"]) is not { } p0 || V(lk["normal"]) is not { } nn0 || nn0.Length < 1e-12) return false;
        if (ElementFaces.Find(ctx.Services, host, ctx.Model, (string?)lk["face"] ?? "") is not { IsEdge: false } face || face.Normal.Length < 1e-12) return false;
        var n0 = nn0.Normalized();
        var (p1, n1) = (face.Outline[0], face.Normal.Normalized());
        if (Math.Abs(Vec3.Dot(p1 - p0, n0)) < 1e-9 && (n1 - n0).Length < 1e-9) return false;
        var tol = SinTol;
        var moved = false;
        var moving = new HashSet<string> { follower.Id };
        if (Math.Abs(n0.Z) <= tol && Math.Abs(n1.Z) <= tol)
        {
            // Upright: the plan's lines the face stands on, before and after.
            var (a, b) = (n0.Xy.Normalized(), n1.Xy.Normalized());
            var (cross, dot) = (Vec2.Cross(a, b), Vec2.Dot(a, b));
            Placement2D t;
            if (Math.Abs(cross) <= tol && dot > 0) t = Placement2D.Move(b * Vec2.Dot(p1.Xy - p0.Xy, b));
            else if (Math.Abs(cross) <= tol)
            {
                // Turned right round: about the middle between the old line and the new, which maps one onto the other.
                var foot = p0.Xy + b * Vec2.Dot(p1.Xy - p0.Xy, b);
                t = Placement2D.Rotate((p0.Xy + foot) * 0.5, Math.PI);
            }
            else
            {
                // Turned: about where the old line and the new one cross, so the element keeps its place along the face.
                var (d0, d1) = (a.Perp, b.Perp);
                var s = Vec2.Cross(p1.Xy - p0.Xy, d1) / Vec2.Cross(d0, d1);
                t = Placement2D.Rotate(p0.Xy + d0 * s, Math.Atan2(cross, dot));
            }
            Placement.Transform(ctx, follower, t, moving);
            moved = true;
        }
        else if (Vec3.Cross(n0, n1).Length <= tol && Vec3.Dot(n0, n1) > 0)
        {
            // A level or sloped face that kept its direction: along its normal, up or down by the element's own height.
            var by = n1 * Vec3.Dot(p1 - p0, n1);
            if (by.Xy.Length > 1e-9) { Placement.Transform(ctx, follower, Placement2D.Move(by.Xy), moving); moved = true; }
            if (Math.Abs(by.Z) > 1e-9 && ctx.Model.Get(follower.Id) is { } now) moved |= ElementRise.Lift(ctx, now, by.Z);
        }
        // The face as it is now, the lock's plane from here on (a face that tilted: the element stays, the lock takes the new plane).
        if (ctx.Model.Get(follower.Id) is { } after && after.Attrs[Pins.LockedToKey] is JsonObject cur)
        {
            var attrs = after.CloneAttrs();
            var next = (JsonObject)cur.DeepClone();
            next["point"] = J(p1);
            next["normal"] = J(n1);
            attrs[Pins.LockedToKey] = next;
            ctx.Replace(after.With(attrs: attrs));
        }
        return moved;
    }
}
