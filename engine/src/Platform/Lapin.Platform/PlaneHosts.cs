using System.Text.Json.Nodes;
using Lapin.Geometry;
using Lapin.Model;

namespace Lapin.Platform;

/// <summary>
/// Hosted or free (docs/plan-unified-modelling.md §4.3, stage U4, decision 3802; forum topic 548, benlungu's hybrid). What is
/// drawn on a reference plane is stored in the plane's x, y, so it moves with the plane (as it always did). A plane may be
/// hosted by an element's face: its optional <see cref="HostKey"/> names the element and the face, and when the element moves,
/// turns or changes so its face moves, the plane follows it after the command, in the command's undo step, with what is drawn
/// on it and the Studio solids sketched there. The face's plane made by the auto work plane, CPLANE Face, Pick a face and
/// Studio's draw on face is hosted so by default (§10 answer 4); a plane without a host is free, as every plane made before.
/// <list type="bullet">
/// <item>A <b>named face</b> (<see cref="ElementFaces"/>: a wall's sides, top and ends, a slab's top and soffit, a beam's
/// sides…) is found again by its role, and the plane keeps its place in the face's own frame (<see cref="FrameOf"/>: the face's
/// first corner, level along it, its normal), stored with the host as the frame it was last placed by; a move, a turn and a
/// thickness change carry it exactly.</item>
/// <item>Any other <b>flat face</b> (a Studio solid's, a mesh's) is kept by its normal and the plane's offset from it: the plane
/// is carried by element.transform's move or turn of its host (<see cref="Carry"/>), and after any change of the host it is put
/// back onto the flat face facing that way nearest it (a solid made deeper: its top rises, the plane with it).</item>
/// <item>A face that can no longer be found (its element deleted, the face gone) leaves the plane where it was, marked
/// <see cref="LostKey"/>, the command's result naming it (<c>planesLost</c>), and the solids sketched on it say it.</item>
/// </list>
/// Large models (decision 3808): the planes are found by their host through an index built once per command, and only the
/// hosts the command changed (their entity, a relation of theirs, their type or their storey) are looked at; nothing is read
/// while elements are built.
/// </summary>
public static class PlaneHosts
{
    /// <summary>A reference plane's host: <c>{id, face, label, frame}</c> (a named face) or <c>{id, normal, offset}</c> (a flat face).</summary>
    public const string HostKey = "host";

    /// <summary>A plane made by Dissociate for what was let go (unlisted: not in the browser, not drawn in 3D).</summary>
    public const string FreeKey = "free";

    /// <summary>A hosted plane whose face could not be found after the last change of its host.</summary>
    public const string LostKey = "hostLost";

    /// <summary>How far what is hosted again may lie off the plane (1 mm), and how far it may turn from it (0.1°).</summary>
    public const double OnTolerance = 1e-3, AngleTolerance = 0.1;

    public static bool IsPlane(Entity? v) => v is { Class: Views.Class } && v.Str("kind") == RefPlanes.Kind;

    /// <summary>The element a plane is hosted by, if any.</summary>
    public static string? HostOf(Entity plane) => (string?)(plane.Attrs[HostKey] as JsonObject)?["id"];

    static JsonArray J(Vec3 v) => new(Math.Round(v.X, 9), Math.Round(v.Y, 9), Math.Round(v.Z, 9));
    static Vec3? V(JsonNode? n) => n is JsonArray { Count: >= 3 } a && Json.Number(a[0]) is { } x && Json.Number(a[1]) is { } y && Json.Number(a[2]) is { } z ? new Vec3(x, y, z) : null;

    /// <summary>A face's own frame: its first corner, an x level along it (along its first side on a level face), its normal.</summary>
    public readonly record struct Frame(Vec3 O, Vec3 X, Vec3 Y, Vec3 N)
    {
        public Vec3 Local(Vec3 d) => new(Vec3.Dot(d, X), Vec3.Dot(d, Y), Vec3.Dot(d, N));
        public Vec3 World(Vec3 l) => X * l.X + Y * l.Y + N * l.Z;
        public JsonArray ToJson()
        {
            static double R(double v) => Math.Round(v, 9);
            return new JsonArray(R(O.X), R(O.Y), R(O.Z), R(X.X), R(X.Y), R(X.Z), R(N.X), R(N.Y), R(N.Z));
        }

        public static Frame? From(JsonNode? n)
        {
            if (n is not JsonArray { Count: 9 } a || a.Any(x => Json.Number(x) == null)) return null;
            double D(int i) => Json.Number(a[i])!.Value;
            var x = new Vec3(D(3), D(4), D(5)).Normalized();
            var nn = new Vec3(D(6), D(7), D(8)).Normalized();
            return new Frame(new Vec3(D(0), D(1), D(2)), x, Vec3.Cross(nn, x), nn);
        }
    }

    public static Frame? FrameOf(ElementFace f)
    {
        if (f.IsEdge || f.Outline.Count < 2 || f.Normal.Length < 1e-12) return null;
        var n = f.Normal.Normalized();
        Vec3 x;
        if (Math.Abs(n.Z) < 0.99) x = Vec3.Cross(Vec3.UnitZ, n);
        else
        {
            var e = f.Outline[1] - f.Outline[0];
            x = e - n * Vec3.Dot(e, n);
            if (x.Length < 1e-9) x = new Vec3(1, 0, 0) - n * n.X;
        }
        x = x.Normalized();
        return new Frame(f.Outline[0], x, Vec3.Cross(n, x), n);
    }

    /// <summary>
    /// The host for a plane made on <paramref name="element"/>'s face at <paramref name="at"/> facing <paramref name="normal"/>:
    /// its named face there (a wall's side, a slab's top), else a flat face of its body facing that way; null when it has neither.
    /// </summary>
    public static JsonObject? HostFor(IModelView m, IServices services, Entity element, Vec3 at, Vec3 normal)
    {
        if (normal.Length < 1e-12) return null;
        var n = normal.Normalized();
        var faces = ElementFaces.Of(services, element, m);
        if (faces.Count > 0 && ElementFaces.At(faces, at, n) is { IsEdge: false, Curve: false } face
            && Vec3.Dot(face.Normal.Normalized(), n) > 0.9999 && Math.Abs(Vec3.Dot(at - face.Outline[0], face.Normal.Normalized())) < 0.01)
        {
            // A band of a layered wall lies on its side: the side itself is the steadier host.
            if (face.Role.StartsWith("Zone[", StringComparison.Ordinal)
                && faces.FirstOrDefault(g => !g.IsEdge && !g.Curve && !g.Role.StartsWith("Zone[", StringComparison.Ordinal)
                    && Vec3.Dot(g.Normal.Normalized(), n) > 0.9999 && Math.Abs(Vec3.Dot(g.Outline[0] - face.Outline[0], n)) < 1e-6) is { } side)
                face = side;
            if (FrameOf(face) is { } frame)
                return new JsonObject { ["id"] = element.Id, ["face"] = face.Role, ["label"] = face.Label, ["frame"] = frame.ToJson() };
        }
        if (FlatFaces(m, services, element).Any(f => Vec3.Dot(f.Normal, n) > 0.9999 && Math.Abs(Vec3.Dot(at - f.Point, f.Normal)) < 0.01))
            return new JsonObject { ["id"] = element.Id, ["normal"] = J(n), ["offset"] = 0 };
        return null;
    }

    /// <summary>The flat faces of an element's body as built now, each a point on it and its normal.</summary>
    static IEnumerable<(Vec3 Point, Vec3 Normal)> FlatFaces(IModelView m, IServices services, Entity e)
    {
        ElementGeometry? g;
        try { g = (StoredBodies.Has(e) ? new GeometryProducer(StoredBodies.Geometry) : services.Get<IGeometryProducers>()?.Geometry(e.Class))?.Invoke(e, m, services); }
        catch (Exception ex) when (ex is CommandException or ModelException or InvalidOperationException or ArgumentException) { g = null; }
        if (g == null) yield break;
        foreach (var part in g.Parts)
            foreach (var f in part.Solid.Faces)
                if (f.Outer.Length >= 3 && f.Normal.Length > 1e-12) yield return (part.Solid.Vertices[f.Outer[0]], f.Normal.Normalized());
    }

    /// <summary>The plane's fields placed again: its origin and axes taken from frame <paramref name="a"/> into frame <paramref name="b"/>.</summary>
    static JsonObject Mapped(WorkPlane p, Frame a, Frame b) =>
        RefPlanes.Attrs(b.O + b.World(a.Local(p.Origin - a.O)), b.World(a.Local(p.Normal)), b.World(a.Local(p.Right)));

    static bool Same(Entity plane, JsonObject placed) =>
        RefPlanes.Keys.All(k => Math.Abs(plane.Num(k) - (Json.Number(placed[k]) ?? 0)) < 1e-9);

    /// <summary>
    /// A plane hosted on a face, or let go (<paramref name="host"/> null): <c>{id, point, normal}</c> picks the face (named, or a flat
    /// face of the body); <c>{id, face}</c> names it. The plane must lie on the face within 1 mm and face its way within 0.1°, unless
    /// <paramref name="project"/>: then it is moved onto it along the face's normal (turned square to it when it leans).
    /// </summary>
    public static Entity Host(ICommandContext ctx, Entity plane, JsonObject? host, bool project)
    {
        var attrs = plane.CloneAttrs();
        attrs.Remove(LostKey);
        if (host == null)
        {
            if (plane.Attrs[HostKey] == null) throw new CommandException($"„{plane.Name}” is hosted on nothing: it is free already.");
            attrs.Remove(HostKey);
            var freed = plane.With(attrs: attrs);
            ctx.Replace(freed);
            return freed;
        }
        var el = ctx.Model.Get((string?)host["id"] ?? "") ?? throw new CommandException("There is no such element to host the plane.");
        if (el.Id == plane.Id || IsPlane(el)) throw new CommandException("A plane is hosted by an element's face.");
        var p = RefPlanes.Of(plane);
        JsonObject made;
        Vec3 n, on;
        if ((string?)host["face"] is { } role && V(host["point"]) == null)
        {
            var face = ElementFaces.Find(ctx.Services, el, ctx.Model, role) ?? throw new CommandException($"„{el.Name}” has no face {role}.");
            if (FrameOf(face) is not { } frame) throw new CommandException($"„{el.Name}”'s {face.Label.ToLowerInvariant()} is no flat face.");
            made = new JsonObject { ["id"] = el.Id, ["face"] = face.Role, ["label"] = face.Label, ["frame"] = frame.ToJson() };
            (n, on) = (frame.N, frame.O);
        }
        else
        {
            var at = V(host["point"]) ?? throw new CommandException("Pick the face: a point [x, y, z] and its normal.");
            var nn = V(host["normal"]) ?? throw new CommandException("Pick the face: a point [x, y, z] and its normal.");
            (at, nn) = Views.OnNamedFace(ctx.Model, ctx.Services, el.Id, at, nn.Normalized());
            made = HostFor(ctx.Model, ctx.Services, el, at, nn) ?? throw new CommandException($"There is no flat face of „{el.Name}” there.");
            (n, on) = (nn.Normalized(), at);
        }
        var turn = Math.Acos(Math.Clamp(Vec3.Dot(p.Normal, n), -1, 1)) * 180 / Math.PI;
        var off = Vec3.Dot(p.Origin - on, n);
        if (!project && (turn > AngleTolerance || Math.Abs(off) > OnTolerance))
            throw new CommandException(turn > AngleTolerance
                ? string.Create(System.Globalization.CultureInfo.InvariantCulture, $"„{plane.Name}” is turned {turn:0.#}° from that face: Project puts it on it.")
                : $"„{plane.Name}” lies {Metres(Math.Abs(off))} off that face: Project puts it on it.");
        if (turn > AngleTolerance || Math.Abs(off) > 1e-9)
        {
            // Onto the face: along its normal, turned square to it, its x kept as near as it goes.
            var origin = p.Origin - n * off;
            foreach (var (k, v) in RefPlanes.Attrs(origin, n, p.Right)) attrs[k] = v?.DeepClone();
        }
        attrs[HostKey] = made;
        var hosted = plane.With(attrs: attrs);
        ctx.Replace(hosted);
        return hosted;
    }

    /// <summary>A distance as the messages say it: metres to a tenth, a millimetre's figures when under a metre.</summary>
    public static string Metres(double d) => d >= 1
        ? string.Create(System.Globalization.CultureInfo.InvariantCulture, $"{d:0.##} m")
        : string.Create(System.Globalization.CultureInfo.InvariantCulture, $"{d * 1000:0.#} mm");

    public static void Register(IModuleRegistry r)
    {
        r.Service<ICommandFollowUp>(new Follow());
        r.Service<ITransformFollowers>(new Carry());

        // {id, host: {id, point, normal} | {id, face} | null, project?}: a reference plane hosted on an element's face (Host on…),
        // or let go of it (null: Let go). One undo step.
        r.Command("view.hostPlane", "Host plane", (ctx, a) =>
        {
            // catalogue returns: {id, host}
            var plane = ctx.Model.Get((string?)a["id"] ?? "") is { } v && IsPlane(v) ? v : throw new CommandException("Not a reference plane.");
            var project = a["project"] is JsonValue pv && pv.TryGetValue<bool>(out var pb) && pb;
            var after = Host(ctx, plane, a["host"] as JsonObject, project);
            return new JsonObject { ["id"] = after.Id, ["host"] = after.Attrs[HostKey]?.DeepClone() };
        });
    }

    /// <summary>The hosted planes by their host, read once.</summary>
    static Dictionary<string, List<Entity>> Index(IModelView m)
    {
        var o = new Dictionary<string, List<Entity>>();
        foreach (var v in m.OfClass(Views.Class))
            if (v.Attrs[HostKey] is JsonObject h && (string?)h["id"] is { } id && v.Str("kind") == RefPlanes.Kind)
                (o.TryGetValue(id, out var l) ? l : o[id] = []).Add(v);
        return o;
    }

    /// <summary>
    /// A flat face's plane goes with its host when element.transform moves or turns it (a named face's plane follows its face
    /// after the command, whatever moved it). A copy leaves the planes with the originals.
    /// </summary>
    sealed class Carry : ITransformFollowers
    {
        public object? Before(ICommandContext ctx, IReadOnlySet<string> moving, IReadOnlySet<string> selected) => null;

        public void After(ICommandContext ctx, object? state, Placement2D t, Placement2D plan, IReadOnlySet<string> moving, IReadOnlySet<string> selected, IReadOnlyDictionary<string, string> copies)
        {
            if (copies.Count > 0) return;
            var index = Index(ctx.Model);
            if (index.Count == 0) return;
            Vec3 Pt(Vec3 p) { var q = plan.Point(p.Xy); return new Vec3(q.X, q.Y, p.Z); }
            Vec3 Dir(Vec3 d) { var q = plan.Dir(d.Xy); return new Vec3(q.X, q.Y, d.Z); }
            foreach (var id in moving)
            {
                if (!index.TryGetValue(id, out var planes)) continue;
                foreach (var plane in planes)
                {
                    if (moving.Contains(plane.Id) || ctx.Model.Get(plane.Id) is not { } now || now.Attrs[HostKey] is not JsonObject h || h["frame"] != null) continue;
                    var p = RefPlanes.Of(now);
                    var attrs = now.CloneAttrs();
                    foreach (var (k, v) in RefPlanes.Attrs(Pt(p.Origin), Dir(p.Normal), Dir(p.Right))) attrs[k] = v?.DeepClone();
                    var host = (JsonObject)h.DeepClone();
                    if (V(h["normal"]) is { } hn) host["normal"] = J(Dir(hn).Normalized());
                    attrs[HostKey] = host;
                    ctx.Replace(now.With(attrs: attrs));
                }
            }
        }
    }

    /// <summary>
    /// What a command touched: its entities, and what joined or left a relation it changed (a type assigned, a storey left): only
    /// those, so a wall added to a storey touches no other element of it. Shared with the elements locked to a face (<see cref="FaceLocks"/>).
    /// </summary>
    internal static HashSet<string> Touched(IEdit edit)
    {
        var changes = edit.EntityChanges;
        var relations = edit.RelationChanges;
        var touched = changes.Select(c => c.Id).ToHashSet();
        foreach (var rc in relations)
        {
            if (rc.Before is { } b && rc.After is { } a)
            {
                touched.UnionWith(b.Related.Except(a.Related));
                touched.UnionWith(a.Related.Except(b.Related));
                if (b.Relating != a.Relating) { touched.Add(b.Relating); touched.Add(a.Relating); touched.UnionWith(a.Related); }
            }
            else if ((rc.Before ?? rc.After) is { } one)
            {
                touched.UnionWith(one.Related);
                if (one.Class is not (IfcClass.RelContainedInSpatialStructure or IfcClass.RelAggregates)) touched.Add(one.Relating);
            }
        }
        return touched;
    }

    /// <summary>After every command: the planes hosted by what it changed, put back on their faces.</summary>
    sealed class Follow : ICommandFollowUp
    {
        public JsonNode? After(ICommandContext ctx, IEdit edit, string command, JsonObject args, JsonNode? result)
        {
            var changes = edit.EntityChanges;
            var relations = edit.RelationChanges;
            if (changes.Count == 0 && relations.Count == 0) return result;
            var m = ctx.Model;
            var index = Index(m);
            if (index.Count == 0) return result;
            var touched = Touched(edit);
            var lost = new List<Entity>();
            foreach (var (hostId, planes) in index)
            {
                var host = m.Get(hostId);
                // Its own change, its type's (a wall type made thicker) or its storey's (raised).
                var hit = touched.Contains(hostId)
                    || host != null && (m.RelatingOf(hostId, IfcClass.RelDefinesByType) is { } type && touched.Contains(type.Id)
                        || Spatial.StoreyOf(m, hostId) is { } st && touched.Contains(st.Id));
                if (!hit) continue;
                foreach (var plane in planes)
                {
                    var now = m.Get(plane.Id);
                    if (now?.Attrs[HostKey] is not JsonObject h) continue;
                    var placed = host == null ? null : Place(ctx, host, now, h);
                    if (placed == null)
                    {
                        if (now.Bool(LostKey)) continue;
                        var attrs = now.CloneAttrs();
                        attrs[LostKey] = true;
                        ctx.Replace(now.With(attrs: attrs));
                        lost.Add(now);
                        continue;
                    }
                    if (placed.Count == 0 && !now.Bool(LostKey)) continue;
                    var next = now.CloneAttrs();
                    next.Remove(LostKey);
                    foreach (var (k, v) in placed) next[k] = v?.DeepClone();
                    ctx.Replace(now.With(attrs: next));
                }
            }
            if (lost.Count == 0) return result;
            var told = new JsonArray([.. lost.Select(p => (JsonNode)new JsonObject { ["id"] = p.Id, ["name"] = p.Name })]);
            if (result is JsonObject r) { r["planesLost"] = told; return r; }
            return result == null ? new JsonObject { ["planesLost"] = told } : result;
        }

        /// <summary>The plane's fields that change, its host's frame among them (none: it stays); null when its face is lost.</summary>
        static JsonObject? Place(ICommandContext ctx, Entity host, Entity plane, JsonObject h)
        {
            var p = RefPlanes.Of(plane);
            if (Frame.From(h["frame"]) is { } was)
            {
                if (ElementFaces.Find(ctx.Services, host, ctx.Model, (string?)h["face"] ?? "") is not { } face || FrameOf(face) is not { } now) return null;
                var o = new JsonObject();
                if ((now.O - was.O).Length < 1e-9 && (now.X - was.X).Length < 1e-9 && (now.N - was.N).Length < 1e-9) return o;
                var placed = Mapped(p, was, now);
                if (!Same(plane, placed)) foreach (var (k, v) in placed) o[k] = v?.DeepClone();
                var hh = (JsonObject)h.DeepClone();
                hh["frame"] = now.ToJson();
                o[HostKey] = hh;
                return o;
            }
            // A flat face: the one facing the host's way nearest the plane's place on it, the plane put back at its offset.
            var n = V(h["normal"])?.Normalized() ?? p.Normal;
            var offset = Json.Number(h["offset"]) ?? 0;
            var at = p.Origin - n * offset;
            (Vec3 Point, Vec3 Normal)? best = null;
            var bestD = double.MaxValue;
            foreach (var f in FlatFaces(ctx.Model, ctx.Services, host))
            {
                if (Vec3.Dot(f.Normal, n) < 0.9999) continue;
                var d = Math.Abs(Vec3.Dot(at - f.Point, f.Normal));
                if (d < bestD) { bestD = d; best = f; }
            }
            if (best is not { } face2) return null;
            var shift = Vec3.Dot(face2.Point - at, n);
            var r = new JsonObject();
            if (Math.Abs(shift) < 1e-9) return r;
            foreach (var (k, v) in RefPlanes.Attrs(p.Origin + n * shift, p.Normal, p.Right)) r[k] = v?.DeepClone();
            return r;
        }
    }

    /// <summary>The plane moved by view.movePlane keeps a flat face's host while it stays parallel to it (its offset from the face then grows by the move); turned from it, it is let go.</summary>
    public static void Moved(JsonObject attrs, WorkPlane before, WorkPlane after)
    {
        if (attrs[HostKey] is not JsonObject h || h["frame"] != null) return;
        var n = V(h["normal"])?.Normalized() ?? before.Normal;
        if (Vec3.Dot(after.Normal, n) < 1 - 1e-9) { attrs.Remove(HostKey); attrs.Remove(LostKey); return; }
        var hh = (JsonObject)h.DeepClone();
        hh["offset"] = Math.Round((Json.Number(h["offset"]) ?? 0) + Vec3.Dot(after.Origin - before.Origin, n), 9);
        attrs[HostKey] = hh;
    }
}
