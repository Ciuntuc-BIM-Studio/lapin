using System.Text.Json.Nodes;
using Lapin.Geometry;
using Lapin.Model;
using Lapin.Platform;

namespace Lapin.Studio;

/// <summary>
/// Sweep along picked edges (docs/plan-unified-modelling.md §4.4, stage U5, decision 3803; forum topic 548, benlungu): SWEEP's
/// path may be a chain of edges of other elements, picked in 3D. Live by default (§10 answer 10, Revit's way): the solid keeps a
/// reference to them, <c>pathRef: [{id, a, b, faces}]</c> (the element, the edge's two ends as last found, the outward normals
/// of the two faces it lies between), and after every command that changes one of those elements the edges are found again on
/// its body as built now (along the same direction, between faces facing the same ways, the nearest), their ends kept, in the
/// same undo step: the sweep follows the slab it runs along when the slab is moved, raised or reshaped. element.transform carries
/// the ends by its move or turn first, so a move is followed exactly. An edge that can no longer be found keeps the last path,
/// marked <see cref="PathLostKey"/>, with a Problem. <c>copy</c> at the prompt (or Let go later, <c>studio.dissociate</c>) takes
/// the path as a 3D path of its own instead (Follow Me's edges, decision 1177), which nothing moves.
/// <para>The solid is a Follow Me solid (the profile swept from where it stands, decision 376); its build reads only its own
/// fields (the ends kept), never another element's body, so a large model builds nothing more.</para>
/// </summary>
public sealed partial class StudioModule
{
    /// <summary>A sweep's edges of other elements it runs along: [{id, a, b, faces: [n1, n2]}].</summary>
    public const string PathRefKey = "pathRef";

    /// <summary>On a sweep whose edges could not be found again: built along the last path, said.</summary>
    public const string PathLostKey = "pathLost";

    static void RegisterEdgePaths(IModuleRegistry r)
    {
        r.Service<ICommandFollowUp>(new EdgePathFollow());
        r.Service<ITransformFollowers>(new EdgePathCarry());
        // {id, point, normal} → {a, b, length, element} | null: the edge of an element's body nearest a point clicked on one of its
        // faces, as SWEEP's Edges takes it (for the command line to say, and the 3D view to light).
        r.Query("edgeAt", (q, a) =>
        {
            var e = q.Model.Get((string?)a["id"] ?? "");
            if (e == null || Features.P(a["point"]) is not { } p || Features.P(a["normal"]) is not { } n) return null;
            if (BodiesNow(q.Model, q.Services, e) is not { Count: > 0 } solids || BrepPick.EdgeAt(solids, p, n) is not { } edge) return null;
            var o = edge.ToJson();
            o["element"] = e.Name;
            return o;
        });
    }

    static JsonArray V(Vec3 p) => new(Math.Round(p.X, 9), Math.Round(p.Y, 9), Math.Round(p.Z, 9));

    /// <summary>An element's bodies as built now (after the command's changes so far), or null.</summary>
    static List<Solid>? BodiesNow(IModelView m, IServices? services, Entity e)
    {
        if (services == null) return null;
        ElementGeometry? g;
        try { g = (StoredBodies.Has(e) ? new GeometryProducer(StoredBodies.Geometry) : services.Get<IGeometryProducers>()?.Geometry(e.Class))?.Invoke(e, m, services); }
        catch (Exception ex) when (ex is CommandException or ModelException or InvalidOperationException or ArgumentException) { g = null; }
        return g?.Parts.Select(x => x.Solid).ToList();
    }

    /// <summary>
    /// The edges a sweep is asked to run along, found on their elements: each <c>{id, a, b}</c> (an edge's ends) or <c>{id, point,
    /// normal}</c> (a click on a face, the edge of that face nearest it). Refused, naming what, when one is not found.
    /// </summary>
    static JsonArray EdgeRefs(ICommandContext ctx, JsonArray given)
    {
        var o = new JsonArray();
        foreach (var x in given.OfType<JsonObject>())
        {
            var e = ctx.Model.Get((string?)x["id"] ?? "") ?? throw new CommandException("Pick the edges on elements of the model.");
            if (Spatial.StoreyOf(ctx.Model, e.Id) == null) throw new CommandException($"„{e.Name}” is not an element: pick the edges on walls, slabs, solids…");
            var solids = BodiesNow(ctx.Model, ctx.Services, e) ?? [];
            if (solids.Count == 0) throw new CommandException($"„{e.Name}” has no body to pick an edge of.");
            BrepEdge? edge = null;
            if (Features.P(x["a"]) is { } a && Features.P(x["b"]) is { } b) edge = BrepPick.Find(solids, a, b);
            else if (Features.P(x["point"]) is { } p && Features.P(x["normal"]) is { } n) edge = BrepPick.EdgeAt(solids, p, n);
            if (edge == null) throw new CommandException($"There is no edge of „{e.Name}” there.");
            o.Add((JsonNode)RefJson(e.Id, edge));
        }
        if (o.Count == 0) throw new CommandException("Pick one edge at least.");
        // They must join end to end into one line (refused as a 3D path's edges are).
        Chain(RefEdges(o).ToList());
        return o;
    }

    static JsonObject RefJson(string id, BrepEdge edge)
    {
        var faces = new JsonArray(V(edge.First.Normal));
        if (edge.Second != null) faces.Add((JsonNode)V(edge.Second.Normal));
        return new JsonObject { ["id"] = id, ["a"] = V(edge.A), ["b"] = V(edge.B), ["faces"] = faces };
    }

    static IEnumerable<List<Vec3>> RefEdges(JsonArray refs) =>
        refs.OfType<JsonObject>().Select(r => (Features.P(r["a"]), Features.P(r["b"]))).Where(x => x.Item1 != null && x.Item2 != null).Select(x => new List<Vec3> { x.Item1!.Value, x.Item2!.Value });

    /// <summary>A sweep's path from the edges it keeps: joined end to end, as last found.</summary>
    internal static (List<Vec3>? Line, string? Problem) RefLine(Entity solid)
    {
        if (solid.Attrs[PathRefKey] is not JsonArray refs) return (null, "The path is missing.");
        try { return (Chain(RefEdges(refs).ToList()), null); }
        catch (CommandException ex) { return (null, ex.Message); }
    }

    /// <summary>Where a sweep along edges started when it was made, and its first direction: the profile follows them since.</summary>
    public const string PathStartKey = "pathStart", PathDirKey = "pathDir", PathReversedKey = "pathReversed";

    /// <summary>
    /// A sweep along edges (live, or let go since): its path turned to run from the end its profile stood at when made
    /// (<see cref="PathReversedKey"/>), and the map that carries the profile from where it was drawn to the path's start now:
    /// turned about the vertical by the change of the start's heading, moved by the start's move. Other solids: as they are.
    /// </summary>
    internal static Func<Vec3, Vec3> AlongEdges(Entity e, List<Vec3> path)
    {
        if (Flag(e.Attrs[PathReversedKey])) path.Reverse();
        if (Features.P(e.Attrs[PathStartKey]) is not { } s0 || Features.P(e.Attrs[PathDirKey]) is not { } d0 || path.Count < 2) return p => p;
        var s1 = path[0];
        var d1 = (path[1] - path[0]).Normalized();
        var turn = d0.Xy.Length > 1e-9 && d1.Xy.Length > 1e-9 ? Math.Atan2(d1.Y, d1.X) - Math.Atan2(d0.Y, d0.X) : 0;
        if ((s1 - s0).Length < 1e-12 && Math.Abs(turn) < 1e-12) return p => p;
        var (c, s) = (Math.Cos(turn), Math.Sin(turn));
        return p =>
        {
            var v = p - s0;
            return s1 + new Vec3(v.X * c - v.Y * s, v.X * s + v.Y * c, v.Z);
        };
    }

    /// <summary>A point of the model taken back through a solid's placement (12 numbers, a move, a turn or a mirror).</summary>
    static Vec3 Unplaced(double[] m, Vec3 p)
    {
        var d = p - new Vec3(m[9], m[10], m[11]);
        return new Vec3(Vec3.Dot(d, new Vec3(m[0], m[1], m[2])), Vec3.Dot(d, new Vec3(m[3], m[4], m[5])), Vec3.Dot(d, new Vec3(m[6], m[7], m[8])));
    }

    /// <summary>A live sweep just made: the way its path runs (from the end nearer its profile) and where it starts, kept.</summary>
    static void Anchor(ICommandContext ctx, Entity e)
    {
        var (path, _) = RefLine(e);
        if (path is not { Count: >= 2 } || ctx.Model.Get(e.Str("profile") ?? "") is not { } profile) return;
        if (Sketches.OutlineOf(ctx.Model, profile)?.Loop is not { Count: >= 3 } loop || PlaneOfSketch(ctx.Model, ctx.Services, profile).Plane is not { } plane) return;
        var mid = loop.Select(plane.World).Aggregate(Vec3.Zero, (acc, q) => acc + q) * (1.0 / loop.Count);
        var attrs = e.CloneAttrs();
        var open = (path[^1] - path[0]).Length > 1e-6;
        // A profile slid or placed to the start (forum topic 613): the way PlaceProfile chose.
        if (e.Str(ProfileAtKey) is "slid" or "square") { if (Flag(e.Attrs[PathReversedKey])) path.Reverse(); }
        else if (open && (path[^1] - mid).Length < (path[0] - mid).Length) { path.Reverse(); attrs[PathReversedKey] = true; }
        attrs[PathStartKey] = V(path[0]);
        attrs[PathDirKey] = V((path[1] - path[0]).Normalized());
        ctx.Replace(e.With(attrs: attrs));
    }

    /// <summary>The Problem of a sweep whose edges are lost (it keeps the last path).</summary>
    static string? PathLost(Entity e, IModelView m)
    {
        if (!e.Bool(PathLostKey) || e.Attrs[PathRefKey] is not JsonArray refs) return null;
        var names = refs.OfType<JsonObject>().Select(r => m.Get((string?)r["id"] ?? "")?.Name).Distinct().ToList();
        return names.Any(n => n == null)
            ? "An element whose edges it runs along is gone: it keeps the last path (Let go makes it a 3D path of its own)."
            : $"The edges it runs along on „{string.Join("”, „", names)}” are not found: it keeps the last path.";
    }

    /// <summary>
    /// The edge of a body found again: along the same direction, between faces facing the same ways as before (a slab's top edge,
    /// never its bottom one), the nearest to where it was; null when there is none.
    /// </summary>
    internal static BrepEdge? FindAgain(IReadOnlyList<Solid> solids, Vec3 a, Vec3 b, IReadOnlyList<Vec3> faces)
    {
        var d = (b - a).Normalized();
        var mid = (a + b) * 0.5;
        bool Facing(BrepEdge e)
        {
            if (faces.Count == 0) return true;
            var got = e.Second == null ? new[] { e.First.Normal } : new[] { e.First.Normal, e.Second.Normal };
            return faces.All(n => got.Any(g => Vec3.Dot(g, n) > 0.9999));
        }
        BrepEdge? best = null;
        var score = double.MaxValue;
        foreach (var solid in solids)
            foreach (var f in BrepPick.Faces(solid))
                foreach (var (p, q) in f.Segments())
                {
                    var e = q - p;
                    if (e.Length < 1e-9 || Math.Abs(Vec3.Dot(e.Normalized(), d)) < 0.9999) continue;
                    var v = mid - p;
                    var off = (v - e.Normalized() * Vec3.Dot(v, e.Normalized())).Length;
                    var s = off + BrepPick.SegDistance(p, q, mid);
                    if (s >= score) continue;
                    // The other face along it, only for a candidate that would win.
                    if (BrepPick.Find(solids, p, q, 1e-6) is not { } edge || !Facing(edge)) continue;
                    // Kept the way it was picked, so the chain keeps its order.
                    edge = Vec3.Dot(q - p, d) < 0 ? edge with { A = q, B = p } : edge with { A = p, B = q };
                    score = s;
                    best = edge;
                }
        return best;
    }

    static List<Vec3> Normals(JsonNode? n) => (n as JsonArray ?? []).Select(Features.P).OfType<Vec3>().Select(x => x.Normalized()).ToList();

    /// <summary>The Studio solids that keep edges of other elements, by those elements' ids: read once per command.</summary>
    static Dictionary<string, List<Entity>> EdgeIndex(IModelView m)
    {
        var o = new Dictionary<string, List<Entity>>();
        foreach (var e in Classes.SelectMany(m.OfClass))
            if (e.Attrs[PathRefKey] is JsonArray refs)
                foreach (var id in refs.OfType<JsonObject>().Select(r => (string?)r["id"]).OfType<string>().Distinct())
                    (o.TryGetValue(id, out var l) ? l : o[id] = []).Add(e);
        return o;
    }

    /// <summary>After every command: the sweeps along the edges of what it changed, their edges found again, in its undo step.</summary>
    sealed class EdgePathFollow : ICommandFollowUp
    {
        public JsonNode? After(ICommandContext ctx, IEdit edit, string command, JsonObject args, JsonNode? result)
        {
            var changes = edit.EntityChanges;
            if (changes.Count == 0 && edit.RelationChanges.Count == 0) return result;
            var m = ctx.Model;
            var index = EdgeIndex(m);
            if (index.Count == 0) return result;
            var touched = changes.Select(c => c.Id).ToHashSet();
            foreach (var rc in edit.RelationChanges)
                foreach (var x in new[] { rc.Before, rc.After }.OfType<Relation>()) { touched.UnionWith(x.Related); touched.Add(x.Relating); }
            var done = new HashSet<string>();
            foreach (var (sourceId, sweeps) in index)
            {
                var source = m.Get(sourceId);
                var hit = touched.Contains(sourceId)
                    || source != null && (m.RelatingOf(sourceId, IfcClass.RelDefinesByType) is { } type && touched.Contains(type.Id)
                        || Spatial.StoreyOf(m, sourceId) is { } st && touched.Contains(st.Id));
                if (!hit) continue;
                foreach (var sweep in sweeps)
                    if (done.Add(sweep.Id)) Refind(ctx, sweep.Id, touched);
            }
            return result;
        }

        static void Refind(ICommandContext ctx, string id, HashSet<string> touched)
        {
            var m = ctx.Model;
            if (m.Get(id) is not { } e || e.Attrs[PathRefKey] is not JsonArray refs) return;
            var next = new JsonArray();
            var lost = false;
            var changed = false;
            var bodies = new Dictionary<string, List<Solid>?>();
            foreach (var r in refs.OfType<JsonObject>())
            {
                var rid = (string?)r["id"] ?? "";
                if (Features.P(r["a"]) is not { } a || Features.P(r["b"]) is not { } b) { next.Add((JsonNode)r.DeepClone()); continue; }
                var source = m.Get(rid);
                if (source == null) { lost = true; next.Add((JsonNode)r.DeepClone()); continue; }
                if (!touched.Contains(rid) && !Touched(m, rid, touched)) { next.Add((JsonNode)r.DeepClone()); continue; }
                if (!bodies.TryGetValue(rid, out var solids)) bodies[rid] = solids = BodiesNow(m, ctx.Services, source);
                if (solids is not { Count: > 0 } || FindAgain(solids, a, b, Normals(r["faces"])) is not { } edge) { lost = true; next.Add((JsonNode)r.DeepClone()); continue; }
                var o = RefJson(rid, edge);
                if ((edge.A - a).Length > 1e-9 || (edge.B - b).Length > 1e-9) changed = true;
                next.Add((JsonNode)o);
            }
            if (!changed && lost == e.Bool(PathLostKey)) return;
            var attrs = e.CloneAttrs();
            attrs[PathRefKey] = next;
            if (lost) attrs[PathLostKey] = true; else attrs.Remove(PathLostKey);
            ctx.Replace(e.With(attrs: attrs));
        }

        static bool Touched(IModelView m, string id, HashSet<string> touched) =>
            m.RelatingOf(id, IfcClass.RelDefinesByType) is { } type && touched.Contains(type.Id) || Spatial.StoreyOf(m, id) is { } st && touched.Contains(st.Id);
    }

    /// <summary>The ends a sweep keeps carried by element.transform's move or turn of the element they lie on (a copy leaves them).</summary>
    sealed class EdgePathCarry : ITransformFollowers
    {
        public object? Before(ICommandContext ctx, IReadOnlySet<string> moving, IReadOnlySet<string> selected) => null;

        public void After(ICommandContext ctx, object? state, Placement2D t, Placement2D plan, IReadOnlySet<string> moving, IReadOnlySet<string> selected, IReadOnlyDictionary<string, string> copies)
        {
            if (copies.Count > 0) return;
            var index = EdgeIndex(ctx.Model);
            if (index.Count == 0) return;
            Vec3 Pt(Vec3 p) { var q = plan.Point(p.Xy); return new Vec3(q.X, q.Y, p.Z); }
            Vec3 Dir(Vec3 d) { var q = plan.Dir(d.Xy); return new Vec3(q.X, q.Y, d.Z); }
            var done = new HashSet<string>();
            foreach (var id in moving)
            {
                if (!index.TryGetValue(id, out var sweeps)) continue;
                foreach (var s in sweeps)
                {
                    if (!done.Add(s.Id) || ctx.Model.Get(s.Id) is not { } now || now.Attrs[PathRefKey] is not JsonArray refs) continue;
                    var next = new JsonArray();
                    foreach (var r in refs.OfType<JsonObject>())
                    {
                        var o = (JsonObject)r.DeepClone();
                        if (moving.Contains((string?)r["id"] ?? "") && Features.P(r["a"]) is { } a && Features.P(r["b"]) is { } b)
                        {
                            o["a"] = V(Pt(a));
                            o["b"] = V(Pt(b));
                            o["faces"] = new JsonArray([.. Normals(r["faces"]).Select(n => (JsonNode)V(Dir(n).Normalized()))]);
                        }
                        next.Add((JsonNode)o);
                    }
                    var attrs = now.CloneAttrs();
                    attrs[PathRefKey] = next;
                    ctx.Replace(now.With(attrs: attrs));
                }
            }
        }
    }

    /// <summary>
    /// <c>studio.sweep {profileId | profile: {catalog, params} | {profileId} | {section} | {rings}, pathRef: [{id, a, b} | {id, point,
    /// normal}], copy?, upright?, profileAt?, profileTurn?, profileMirror?, profileShiftX?, profileShiftY?, class?, name?}</c>: a closed
    /// profile swept along edges of other elements, from where it stands, or slid or placed at the start when it does not stand there
    /// (<see cref="ProfileAtKey"/>, forum topic 613); a ready-made one placed square at the start: live (the sweep keeps them and
    /// follows), or with <c>copy</c> along a 3D path made of them. Null when no edges are given (a drafted path: the sweep of before).
    /// </summary>
    static JsonNode? EdgeSweep(ICommandContext ctx, JsonObject a)
    {
        if (a["pathRef"] is not JsonArray given) return null;
        var refs = EdgeRefs(ctx, given);
        JsonObject r;
        // A ready-made profile (forum topic 613): a project profile, the catalogue's, a steel section, rings; placed square at the start.
        if (a["profile"] is JsonObject pr && (pr["catalog"] ?? pr["profileId"] ?? pr["section"] ?? pr["rings"]) != null)
            r = LibraryFollowMe(ctx, pr, null, a, refs);
        else
        {
            var args = new JsonObject { ["profileId"] = a["profileId"]?.DeepClone(), ["class"] = a["class"]?.DeepClone(), ["name"] = a["name"]?.DeepClone() };
            if (a["storeyId"] != null) args["storeyId"] = a["storeyId"]!.DeepClone();
            args[PathRefKey] = refs;
            r = Create(ctx, args, "followMe")!.AsObject();
        }
        var made = ctx.Model.Get((string)r["id"]!)!;
        {
            var attrs = made.CloneAttrs();
            if (Flag(a["upright"])) attrs["upright"] = true;
            ProfileOptions(attrs, a);
            ctx.Replace(made.With(attrs: attrs));
        }
        if (made.Attrs[LibraryKey] == null) PlaceProfile(ctx, ctx.Model.Get(made.Id)!, (string?)a[ProfileAtKey]);
        Anchor(ctx, ctx.Model.Get(made.Id)!);
        // A copy: the same sweep let go of the edges at once, along a 3D path of its own where they are now.
        if (Flag(a["copy"]) && LetGoOfEdges(ctx, ctx.Model.Get(made.Id)!)) r["pathId"] = ctx.Model.Get(made.Id)!.Str("guide");
        else r["edges"] = refs.Count;
        return r;
    }

    /// <summary>
    /// A live sweep let go of the edges it runs along (Let go, decision 3802): its path made a 3D path of its own where it is now,
    /// the reference dropped; true when it was one.
    /// </summary>
    internal static bool LetGoOfEdges(ICommandContext ctx, Entity e)
    {
        if (e.Attrs[PathRefKey] is not JsonArray refs) return false;
        var edges = new JsonArray([.. RefEdges(refs).Select(l => (JsonNode)new JsonArray([.. l.Select(p => (JsonNode)V(p))]))]);
        var storey = Spatial.StoreyOf(ctx.Model, e.Id)?.Id;
        var path = AddPath3D(ctx, new JsonObject { ["edges"] = edges, ["storeyId"] = storey, ["name"] = $"{e.Name}, path" });
        var attrs = ctx.Model.Get(e.Id)!.CloneAttrs();
        attrs.Remove(PathRefKey);
        attrs.Remove(PathLostKey);
        attrs["guide"] = path.Id;
        ctx.Replace(e.With(attrs: attrs));
        return true;
    }
}
