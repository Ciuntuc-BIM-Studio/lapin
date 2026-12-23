using System.Text.Json.Nodes;
using Lapin.Drafting.Cad;
using Lapin.Geometry;
using Lapin.Model;
using Lapin.Platform;

namespace Lapin.Studio;

/// <summary>
/// Faces, edges and vertices as a selection in 3D (docs/plan-direct-3d-modelling.md, stage 2, decision 3222; vertices and lines
/// across faces, docs/plan-studio-move-edges.md S2): what lies under the cursor on an element's built body, for the 3D view's
/// selection filter (Select Faces, Select Edges, Select Vertices) and Ctrl's hover.
/// </summary>
public sealed partial class StudioModule
{
    static void RegisterSubPick(IModuleRegistry r) =>
        // {id, point, normal, reach?, edges?, faces?, vertices?, vertexReach?}: a corner of the face picked within vertexReach (m, the
        // reach when not given) of the point when vertices are asked for, {kind: "vertex", point, normals}; else an edge of it within
        // reach when edges are asked for, {kind: "edge", a, b, normal}, or a line drawn across the face, {kind: "line", draftId, a,
        // b, points}; else the face (or its region round the pick), {kind: "face", outline, …}; null when there is no flat face there
        // or none is asked for. A corner or an edge inside a curved face (between two facets of one surface: the chord rule's, never
        // moved alone) is passed over to the face; one that cannot be moved says why in moveRefused.
        r.Query("subAt", (q, a) =>
        {
            if (Pick(q, a) is not var (e, solids, p, n)) return null;
            var edges = Flag(a["edges"]);
            var vertices = Flag(a["vertices"]);
            var faces = a["faces"] is null || Flag(a["faces"]);
            var reach = Json.Number(a["reach"]) ?? 0.05;
            var vertexReach = Json.Number(a["vertexReach"]) ?? reach;
            if ((vertices || edges) && SubOnFace(q, e, solids, p, n, vertices, edges, reach, vertexReach) is { } sub) return sub;
            if (!faces || BrepPick.Face(solids, p, n) is not { } f) return null;
            var o = FaceJson(q.Model, f, p).AsObject();
            o["kind"] = "face";
            o["side"] = SideOf(f.Normal);
            return o;
        });

    /// <summary>The corner, edge or drafted line of the face under a pick that is nearest it within reach (corners first), or null.</summary>
    static JsonObject? SubOnFace(IQueryContext q, Entity e, List<Solid> solids, Vec3 p, Vec3 n, bool vertices, bool edges, double reach, double vertexReach)
    {
        if (BrepPick.Face(solids, p, n) is not { } f) return null;
        // The solid the face is of, and what is known of its corners and faces.
        var solid = solids.OrderBy(s => BrepPick.Face([s], p, n) is { } g ? Math.Abs(Vec3.Dot(p - g.Outer[0], g.Normal)) : double.MaxValue).First();
        SubAdjacency? adjacency = null;
        var exactRead = false;
        SubAdjacency Adj()
        {
            adjacency ??= SubAdjacency.Of(solid);
            if (!exactRead)
            {
                exactRead = true;
                // A Studio solid's exact body says which facets are one curved surface, however coarse the chords.
                if (e.Str("operation") != null)
                    try { adjacency.WithExact(ExactRaw(e, q.Model, q.Services).Body, ExactTolerance); }
                    catch (Exception ex) when (ex is InvalidOperationException or ArgumentException or CommandException) { }
            }
            return adjacency;
        }
        var refused = MoveSubRefused(e);
        if (vertices)
        {
            var corner = f.Holes.Prepend(f.Outer).SelectMany(l => l).OrderBy(c => (c - p).Length).FirstOrDefault();
            if (f.Outer.Count > 0 && (corner - p).Length <= vertexReach)
            {
                var adj = Adj();
                var v = adj.VertexAt(corner, 1e-6);
                if (v >= 0 && !adj.OnCurve(v))
                {
                    var o = new JsonObject { ["kind"] = "vertex", ["point"] = Features.J(corner), ["normals"] = Normals(adj.Normals(v)) };
                    if (refused != null) o["moveRefused"] = refused;
                    return o;
                }
            }
            // A point of a line drawn on the face (a ridge's end): picked as a vertex too, the lines meeting there named (S4).
            if (LinePointOn(q.Model, f, p, vertexReach) is { } lp)
            {
                if (refused != null) lp["moveRefused"] = refused;
                return lp;
            }
        }
        if (!edges) return null;
        var line = LineAcross(q.Model, f, p, reach);
        JsonObject? edge = null;
        var edgeD = double.MaxValue;
        if (BrepPick.EdgeAt(solids, p, n) is { } be && (edgeD = BrepPick.SegDistance(be.A, be.B, p)) <= reach)
        {
            var adj = Adj();
            int va = adj.VertexAt(be.A, 1e-6), vb = adj.VertexAt(be.B, 1e-6);
            if (va >= 0 && vb >= 0 && adj.Seam(va, vb)) edgeD = double.MaxValue;
            else
            {
                edge = new JsonObject { ["kind"] = "edge", ["a"] = Features.J(be.A), ["b"] = Features.J(be.B), ["normal"] = Features.J(be.First.Normal), ["length"] = (be.B - be.A).Length };
                // A chord of a curved edge: the whole curve, lit and moved as one (S4).
                var curve = va >= 0 && vb >= 0 ? adj.CurveChain(va, vb) : null;
                if (curve is var (chain, closed))
                {
                    var pts = chain.Select(i => solid.Vertices[i]).ToList();
                    edge["chain"] = new JsonArray([.. pts.Select(x => (JsonNode)Features.J(x))]);
                    edge["closed"] = closed;
                    edge["length"] = Enumerable.Range(0, pts.Count - (closed ? 0 : 1)).Sum(k => (pts[(k + 1) % pts.Count] - pts[k]).Length);
                }
                var why = refused ?? (curve == null && va >= 0 && vb >= 0 && (adj.OnCurve(va) || adj.OnCurve(vb)) ? "This edge runs from a curved edge's end: moved alone it would bend the curve; pick the curved edge itself." : null);
                if (why != null) edge["moveRefused"] = why;
            }
        }
        if (line is { } l && l.Distance < edgeD)
        {
            if (refused != null) l.Json["moveRefused"] = refused;
            return l.Json;
        }
        return edgeD <= reach ? edge : null;
    }

    /// <summary>
    /// A line, polyline, arc or closed loop drafted on the plane lying on a face, nearest a pick on the face within reach: {kind:
    /// "line", draftId, a, b (the segment nearest), points (the whole line, in the model, a curve's in chords), closed (a loop: raised
    /// as a plateau, S4), across (an open line reaching the face's edges at both ends, or a loop lying inside the face clear of its
    /// edges: a move off the face makes it an edge)}.
    /// </summary>
    static (JsonObject Json, double Distance)? LineAcross(IModelView m, BrepFace face, Vec3 p, double reach)
    {
        if (FacePlane(m, face.Outer[0], face.Normal) is not { } view) return null;
        var plane = RefPlanes.Of(view);
        (JsonObject, double)? best = null;
        var bestD = reach;
        bool OnEdge(Vec3 q) => face.Segments().Any(s => BrepPick.SegDistance(s.A, s.B, q) <= 1e-4);
        foreach (var d in Drafts.On(m, view.Id))
        {
            if (d.Attrs["hatch"] != null || Drafts.ShapeOf(d) is not { } shape || LinePoints(shape) is not var (flat, closed)) continue;
            var pts = flat.Select(plane.World).ToList();
            for (var i = 0; i < pts.Count - (closed ? 0 : 1); i++)
            {
                var (a, b) = (pts[i], pts[(i + 1) % pts.Count]);
                var dist = BrepPick.SegDistance(a, b, p);
                if (dist > bestD) continue;
                bestD = dist;
                var across = closed ? pts.All(q => !OnEdge(q) && BrepPick.Inside(face, q)) : OnEdge(pts[0]) && OnEdge(pts[^1]);
                var o = new JsonObject
                {
                    ["kind"] = "line", ["draftId"] = d.Id, ["a"] = Features.J(a), ["b"] = Features.J(b),
                    ["points"] = new JsonArray([.. pts.Select(x => (JsonNode)Features.J(x))]),
                    ["across"] = across, ["normal"] = Features.J(face.Normal), ["length"] = (b - a).Length,
                };
                if (closed) o["closed"] = true;
                best = (o, dist);
            }
        }
        return best;
    }

    /// <summary>
    /// A point of an open line drafted on the face's plane within reach of the pick, that is no corner of the face (a ridge's end
    /// drawn inside the top): {kind: "vertex", point, normals: [the face's], draftId, lines: [{draftId, points}] (the lines meeting
    /// there and those meeting them, imprinted when it moves)}; null when none.
    /// </summary>
    static JsonObject? LinePointOn(IModelView m, BrepFace face, Vec3 p, double reach)
    {
        if (FacePlane(m, face.Outer[0], face.Normal) is not { } view) return null;
        var plane = RefPlanes.Of(view);
        (Entity Line, Vec3 At)? best = null;
        var bestD = reach;
        foreach (var d in Drafts.On(m, view.Id))
        {
            if (d.Attrs["hatch"] != null || Drafts.ShapeOf(d) is not { } shape || LinePoints(shape) is not (var flat, false)) continue;
            foreach (var q in flat.Select(plane.World))
            {
                var dist = (q - p).Length;
                if (dist > bestD || face.Holes.Prepend(face.Outer).SelectMany(l => l).Any(c => (c - q).Length < 1e-6)) continue;
                bestD = dist;
                best = (d, q);
            }
        }
        if (best is not var (line, at)) return null;
        return new JsonObject
        {
            ["kind"] = "vertex", ["point"] = Features.J(at), ["normals"] = new JsonArray((JsonNode)Features.J(face.Normal)), ["draftId"] = line.Id,
            ["lines"] = new JsonArray([.. LinesThrough(m, view, [at]).Select(l => (JsonNode)new JsonObject
            {
                ["draftId"] = l.Line.Id, ["points"] = new JsonArray([.. l.Points.Select(x => (JsonNode)Features.J(x))]),
            })]),
        };
    }
}
