using System.Text.Json.Nodes;
using Lapin.Drafting.Cad;
using Lapin.Geometry;
using Lapin.Model;
using Lapin.Platform;

namespace Lapin.Studio;

/// <summary>
/// A free-form solid another program gives as a mesh (an Archicad morph, docs/plan-bim-bridge.md AC2, decision 985) made a Studio solid
/// of the user's own: a plain box standing upright (eight corners, square to each other, turned only about the upright) Studio's
/// box primitive of its width, length and height, turned as it is; anything else a solid of its body (the operation <c>body</c>,
/// as "Make solid" makes of an element), which Studio's steps, booleans and push and pull then edit. Its GlobalId and IFC class are
/// the source's (a class Studio does not make exported as it); its building material its material. A mesh that is not closed (a
/// surface) is skipped: a solid has an inside.
/// </summary>
public sealed class ForeignSolids : IIfcRecognizer
{
    public bool Takes(string ifcClass) => ifcClass == ForeignMesh.SolidClass;

    public string? Recognize(IEdit edit, ForeignElement e, RecognitionContext ctx)
    {
        // Every recogniser is asked of every element: only a foreign solid is this one's.
        if (e.IfcClass != ForeignMesh.SolidClass) return null;
        if (e.Mesh is not { } mesh) { ctx.Skip("a solid given without its body as a mesh"); return null; }
        if (edit.Model.Get(e.StoreyId) is not { } storey) { ctx.Skip("a solid without a storey"); return null; }
        var world = mesh.Pieces.Select(p => (p.Slot, V: p.Vertices.Select(v => new Vec3(v.X + mesh.At.X, v.Y + mesh.At.Y, v.Z + mesh.Z)).ToList(), p.Triangles)).ToList();
        var verts = new List<Vec3>();
        var tris = new List<(int, int, int)>();
        foreach (var (_, v, t) in world) { var off = verts.Count; verts.AddRange(v); tris.AddRange(t.Select(x => (x.A + off, x.B + off, x.C + off))); }
        if (tris.Count == 0) { ctx.Skip("a solid without a body"); return null; }
        Solid? solid;
        try { solid = SolidFromMesh.Build(verts, tris, "studio"); } catch (InvalidOperationException) { solid = null; }
        if (solid == null || solid.Faces.Length == 0 || !Closed(tris)) { ctx.Skip("a morph that is a surface, not a closed solid (in a later stage)"); return null; }
        var (cls, exportAs) = mesh.ExportAs is { Length: > 0 } x && x.StartsWith("Ifc", StringComparison.OrdinalIgnoreCase)
            ? StudioModule.Classes.FirstOrDefault(c => string.Equals(c, x, StringComparison.OrdinalIgnoreCase)) is { } known ? (known, (string?)null) : (IfcClass.BuildingElementProxy, x)
            : (IfcClass.BuildingElementProxy, (string?)null);
        var id = e.GlobalId is { Length: 22 } g && edit.Model.Get(g) == null ? g : edit.NewId();
        JsonObject attrs;
        string label;
        if (Box(verts) is { } box)
        {
            attrs = new JsonObject
            {
                ["operation"] = "primitive", ["shape"] = "box", ["at"] = new JsonArray(R(box.At.X), R(box.At.Y), R(box.At.Z)), ["rotation"] = R(box.Rotation),
                ["width"] = R(box.Width), ["length"] = R(box.Length), ["height"] = R(box.Height),
            };
            label = "Box";
        }
        else if (Extrusion(verts, tris) is { } ex && Sketch(edit, storey, ex, id) is { } sketched)
        {
            attrs = sketched;
            label = "Extrusion";
        }
        else if (Revolutions.Read(verts, tris) is { } rev && SketchRevolution(edit, rev, id, e.Name ?? "Revolution", storey) is { } turned)
        {
            attrs = turned;
            label = "Revolution";
        }
        else
        {
            var at = new Vec3(mesh.At.X, mesh.At.Y, mesh.Z);
            var body = StoredBodies.Write(world.Select(p => (p.Slot, "#b8b8b8", (IReadOnlyList<Vec3>)p.V.Select(v => v - at).ToList(), p.Triangles)));
            attrs = new JsonObject { ["operation"] = "body", [StudioModule.BodyKey] = body, ["at"] = new JsonArray(R(at.X), R(at.Y), R(at.Z)), ["rotation"] = 0 };
            label = "Solid";
        }
        if (exportAs != null) attrs["exportAs"] = exportAs;
        if (e.Material is { Length: > 0 } mat) { Materials.Ensure(edit, mat); attrs["material"] = mat; }
        var name = e.Name is { Length: > 0 } n ? n : $"{label} {edit.Model.OfClass(cls).Count() + 1}";
        edit.Add(new Entity(id, cls, name, attrs));
        Spatial.Contain(edit, storey.Id, id);
        return id;
    }

    static double R(double x) => Math.Round(x, 9);

    /// <summary>The marker of a storey's plan view the solids made from other programs are sketched in (its value the storey's id).</summary>
    public const string SketchesKey = "foreignSketchesOf";

    /// <summary>
    /// An upright extrusion as Studio's (decision 986): its outline and holes drawn as closed polylines (roles <c>profile</c>, <c>hole</c>)
    /// in a plan view of its storey of their own (<see cref="SketchesKey"/>: not on the storey's plan, where they would be lines the
    /// source does not draw), the solid extruded from that plan's plane up its height. Null when the view's plane is not level.
    /// </summary>
    static JsonObject? Sketch(IEdit edit, Entity storey, (List<Vec2> Outer, List<List<Vec2>> Holes, double Z0, double Height) ex, string owner)
    {
        var view = edit.Model.OfClass(Views.Class).FirstOrDefault(v => v.Str(SketchesKey) == storey.Id);
        if (view == null)
        {
            view = new Entity(edit.NewId(), Views.Class, $"Sketches – {storey.Name}", new JsonObject
            {
                ["kind"] = "plan", ["storeyId"] = storey.Id, ["cutHeight"] = Views.DefaultCut, ["scale"] = 100, [SketchesKey] = storey.Id,
            });
            edit.Add(view);
        }
        if (Sketches.PlaneOf(edit.Model, view) is not { } plane || Math.Abs(Math.Abs(plane.Normal.Z) - 1) > 1e-9) return null;
        Vec2 Local(Vec2 p) { var d = new Vec3(p.X, p.Y, plane.Origin.Z) - plane.Origin; return new Vec2(Math.Round(Vec3.Dot(d, plane.Right), 9), Math.Round(Vec3.Dot(d, plane.Up), 9)); }
        Entity Draw(List<Vec2> ring, string role)
        {
            var shape = new JsonObject { ["type"] = "polyline", ["pts"] = new JsonArray([.. ring.Select(p => { var q = Local(p); return (JsonNode)new JsonArray(q.X, q.Y); })]), ["closed"] = true };
            var e = new Entity(edit.NewId(), IfcClass.Annotation, Drafts.UniqueName(edit.Model, view.Id, role == "profile" ? "Profile" : "Hole"),
                new JsonObject { ["viewId"] = view.Id, ["layer"] = "0", ["shape"] = shape, ["role"] = role, [ForeignMesh.SketchOfKey] = owner }, Drafts.Predefined);
            edit.Add(e);
            return e;
        }
        var profile = Draw(ex.Outer, "profile");
        foreach (var h in ex.Holes) Draw(h, "hole");
        var up = plane.Normal.Z;
        return new JsonObject { ["operation"] = "extrude", ["profile"] = profile.Id, ["depth"] = R(ex.Height * up), ["offset"] = R((ex.Z0 - plane.Origin.Z) * up) };
    }

    /// <summary>
    /// A revolution about an upright axis as Studio's (decision 987): its profile drawn as a closed polyline (role <c>profile</c>) and its
    /// axis as a line (role <c>axis</c>) on a reference plane through the axis, along x, of its own (named after the element, marked
    /// with <see cref="SketchesKey"/> as the storey's), the solid turned a whole turn; Lapin turns it by its own chords, the gate allowing
    /// the source's facets as a curved wall's (decision 955).
    /// </summary>
    static JsonObject? SketchRevolution(IEdit edit, Revolution rev, string owner, string name, Entity storey)
    {
        var level = storey.Num("elevation");
        // A vertical plane through the axis along x: bearing -90° turns its x to the world's x, its y up.
        var view = new Entity(edit.NewId(), Views.Class, $"Sketch – {name}", new JsonObject
        {
            ["kind"] = RefPlanes.Kind, ["scale"] = 50, ["x"] = R(rev.Centre.X), ["y"] = R(rev.Centre.Y), ["z"] = R(level), ["bearing"] = -90, ["tilt"] = 0, ["spin"] = 0,
            [SketchesKey] = storey.Id, [ForeignMesh.SketchOfKey] = owner,
        });
        edit.Add(view);
        if (Sketches.PlaneOf(edit.Model, view) is not { } plane || Math.Abs(plane.Up.Z - 1) > 1e-9 || Math.Abs(plane.Right.X - 1) > 1e-9) { edit.Remove(view.Id); return null; }
        Entity Draw(JsonObject shape, string role, string word)
        {
            var d = new Entity(edit.NewId(), IfcClass.Annotation, Drafts.UniqueName(edit.Model, view.Id, word),
                new JsonObject { ["viewId"] = view.Id, ["layer"] = "0", ["shape"] = shape, ["role"] = role, [ForeignMesh.SketchOfKey] = owner }, Drafts.Predefined);
            edit.Add(d);
            return d;
        }
        // The profile's heights over the plane's origin (the storey's level).
        var profile = Draw(new JsonObject
        {
            ["type"] = "polyline", ["pts"] = new JsonArray([.. rev.Profile.Select(p => (JsonNode)new JsonArray(R(p.X), R(p.Y - level)))]), ["closed"] = true,
        }, "profile", "Profile");
        var (lo, hi) = (rev.Profile.Min(p => p.Y) - level, rev.Profile.Max(p => p.Y) - level);
        var axis = Draw(new JsonObject { ["type"] = "line", ["a"] = new JsonArray(0, R(lo)), ["b"] = new JsonArray(0, R(hi)) }, "axis", "Axis");
        return new JsonObject { ["operation"] = "revolve", ["profile"] = profile.Id, ["guide"] = axis.Id, ["angle"] = 360 };
    }

    /// <summary>
    /// The upright extrusion a closed mesh is, when it is one: its points on two levels only, each over or under another, its faces
    /// level (its foot and top) or upright (its sides); its foot's outline and holes (the foot's border, chained), its level, its height.
    /// </summary>
    static (List<Vec2> Outer, List<List<Vec2>> Holes, double Z0, double Height)? Extrusion(List<Vec3> verts, List<(int A, int B, int C)> tris)
    {
        const double tol = 1e-6;
        var z0 = verts.Min(v => v.Z);
        var z1 = verts.Max(v => v.Z);
        if (!(z1 - z0 > tol) || verts.Any(v => Math.Abs(v.Z - z0) > tol && Math.Abs(v.Z - z1) > tol)) return null;
        bool Low(int i) => Math.Abs(verts[i].Z - z0) <= tol;
        // Every point over or under another: the top is the foot lifted.
        foreach (var v in verts) if (!verts.Any(w => Math.Abs(w.Z - v.Z) > tol && (w.Xy - v.Xy).Length < tol)) return null;
        var foot = new List<(int A, int B, int C)>();
        foreach (var t in tris)
        {
            var (a, b, c) = (verts[t.A], verts[t.B], verts[t.C]);
            var n = Vec3.Cross(b - a, c - a);
            if (n.Length < 1e-12) continue;
            n = n.Normalized();
            var level = Low(t.A) && Low(t.B) && Low(t.C);
            var top = !Low(t.A) && !Low(t.B) && !Low(t.C);
            if (level) { if (n.Z > -1 + 1e-9) return null; foot.Add(t); }
            else if (top) { if (n.Z < 1 - 1e-9) return null; }
            else if (Math.Abs(n.Z) > 1e-9) return null;
        }
        if (foot.Count == 0) return null;
        // The foot's border: its edges used once, chained into rings (points welded by place).
        var key = new Dictionary<(long, long), int>();
        var pts = new List<Vec2>();
        int K(int i) { var p = verts[i].Xy; var k = ((long)Math.Round(p.X * 1e6), (long)Math.Round(p.Y * 1e6)); if (!key.TryGetValue(k, out var j)) { j = pts.Count; pts.Add(p); key[k] = j; } return j; }
        var count = new Dictionary<(int, int), int>();
        var directed = new List<(int, int)>();
        foreach (var (a, b, c) in foot)
            foreach (var (p, q) in new[] { (K(a), K(b)), (K(b), K(c)), (K(c), K(a)) })
            {
                var u = p < q ? (p, q) : (q, p);
                count[u] = count.GetValueOrDefault(u) + 1;
                directed.Add((p, q));
            }
        var next = new Dictionary<int, int>();
        foreach (var (p, q) in directed)
        {
            if (count[p < q ? (p, q) : (q, p)] != 1) continue;
            if (next.ContainsKey(p)) return null;
            next[p] = q;
        }
        var rings = new List<List<Vec2>>();
        var left = new HashSet<int>(next.Keys);
        while (left.Count > 0)
        {
            var start = left.First();
            var ring = new List<Vec2>();
            var at = start;
            do
            {
                if (!left.Remove(at) || !next.TryGetValue(at, out var to)) return null;
                ring.Add(pts[at]);
                at = to;
            } while (at != start);
            // Points in a straight line are no corners.
            var corners = ring.Where((p, i) => Math.Abs(Vec2.Cross(p - ring[(i + ring.Count - 1) % ring.Count], ring[(i + 1) % ring.Count] - p)) > 1e-12).ToList();
            if (corners.Count < 3) return null;
            rings.Add(corners);
        }
        var outer = rings.MaxBy(r => Math.Abs(Polygon2.SignedArea(r)))!;
        var holes = rings.Where(r => r != outer).ToList();
        // One outline and holes in it, none in another.
        if (holes.Any(h => !h.All(p => Polygon2.Contains(outer, p)) || holes.Any(o => o != h && h.All(p => Polygon2.Contains(o, p))))) return null;
        return (outer, holes, z0, z1 - z0);
    }

    /// <summary>Whether every edge of the triangles is shared by exactly two (a closed mesh).</summary>
    static bool Closed(List<(int A, int B, int C)> tris)
    {
        var edges = new Dictionary<(int, int), int>();
        void Edge(int a, int b) { var k = a < b ? (a, b) : (b, a); edges[k] = edges.GetValueOrDefault(k) + 1; }
        foreach (var (a, b, c) in tris) { Edge(a, b); Edge(b, c); Edge(c, a); }
        return edges.Values.All(n => n == 2);
    }

    /// <summary>
    /// The box a mesh is, when it is one standing upright: its eight corners, four on its foot and four over them, its foot a rectangle;
    /// its foot's centre, its turn (degrees, its first side's), its width along that side, its length across, its height.
    /// </summary>
    static (Vec3 At, double Rotation, double Width, double Length, double Height)? Box(List<Vec3> verts)
    {
        const double tol = 1e-6;
        var corners = new List<Vec3>();
        foreach (var v in verts) if (!corners.Any(c => (c - v).Length < tol)) corners.Add(v);
        if (corners.Count != 8) return null;
        var z0 = corners.Min(v => v.Z);
        var z1 = corners.Max(v => v.Z);
        var foot = corners.Where(v => Math.Abs(v.Z - z0) < tol).ToList();
        var top = corners.Where(v => Math.Abs(v.Z - z1) < tol).ToList();
        if (foot.Count != 4 || top.Count != 4 || !(z1 - z0 > tol)) return null;
        if (!foot.All(f => top.Any(t => (t.Xy - f.Xy).Length < tol))) return null;
        var p0 = foot[0];
        var others = foot.Skip(1).OrderBy(v => (v.Xy - p0.Xy).Length).ToList();
        var (e1, e2) = (others[0].Xy - p0.Xy, others[1].Xy - p0.Xy);
        if (Vec2.Cross(e1, e2) < 0) (e1, e2) = (e2, e1);
        if (Math.Abs(Vec2.Dot(e1, e2)) > tol * Math.Max(1, e1.Length * e2.Length)) return null;
        if ((others[2].Xy - (p0.Xy + e1 + e2)).Length > tol) return null;
        var c = p0.Xy + (e1 + e2) * 0.5;
        // Its width the side turned least from x (within ±45°), its length the one across: an unturned box reads unturned.
        var (w, l) = (e1, e2);
        for (var k = 0; k < 4 && !(Math.Atan2(w.Y, w.X) is var a && a > -Math.PI / 4 - 1e-9 && a <= Math.PI / 4 + 1e-9); k++) (w, l) = (l, -w);
        var rot = Math.Atan2(w.Y, w.X) * 180 / Math.PI;
        return (new Vec3(c.X, c.Y, z0), rot, w.Length, l.Length, z1 - z0);
    }
}
