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
        else if (ReadPrism(verts, tris) is { } ex && Sketch(edit, storey, ex, id, e.Name ?? "Extrusion") is { } sketched)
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

    /// <summary>The marker of the views the solids made from other programs are sketched on (its value the storey's id).</summary>
    public const string SketchesKey = "foreignSketchesOf";

    /// <summary>An extrusion as a mesh gives it: along <c>Dir</c> by <c>Depth</c> from its base (on the plane through <c>Origin</c>, its
    /// points in the frame <c>U</c>, <c>V</c>), its outline and holes there, its sides leaning in by <c>Taper</c> degrees (out when negative).</summary>
    sealed record Prism(Vec3 Dir, Vec3 Origin, Vec3 U, Vec3 V, List<Vec2> Outer, List<List<Vec2>> Holes, double Depth, double Taper)
    {
        public Vec3 World(Vec2 p) => Origin + U * p.X + V * p.Y;
        public bool Upright => Dir.Z > 1 - 1e-9;
    }

    /// <summary>
    /// An extrusion as Studio's (decisions 986, 988): its outline and holes drawn as closed polylines (roles <c>profile</c>, <c>hole</c>,
    /// marked <see cref="ForeignMesh.SketchOfKey"/>) on a view of their own: an upright one on a level reference plane of its storey's sketches
    /// (<see cref="SketchesKey"/>: not on the storey's plan, where they would be lines the source does not draw, nor a plan view, which
    /// would stand for the floor plan, decision 992), extruded from it; any other on a reference plane on its base, square to its direction ("Sketch – name"), extruded from it; its
    /// taper Studio's. Null when the view's plane is not the one asked for.
    /// </summary>
    static JsonObject? Sketch(IEdit edit, Entity storey, Prism ex, string owner, string name)
    {
        Entity? view;
        if (ex.Upright)
        {
            // A level reference plane at the storey's level (not a plan view: a storey's first plan view is its floor plan, decision 992);
            // facing up, its x the world's (bearing −90°), so its points are the plan's.
            view = edit.Model.OfClass(Views.Class).FirstOrDefault(v => v.Str(SketchesKey) == storey.Id && v.Str("kind") == RefPlanes.Kind && v.Str(ForeignMesh.SketchOfKey) == null);
            if (view == null)
            {
                view = new Entity(edit.NewId(), Views.Class, $"Sketches – {storey.Name}", new JsonObject
                {
                    ["kind"] = RefPlanes.Kind, ["scale"] = 100, ["x"] = 0, ["y"] = 0, ["z"] = R(storey.Num("elevation")), ["bearing"] = -90, ["tilt"] = 90, ["spin"] = 0,
                    [SketchesKey] = storey.Id,
                });
                edit.Add(view);
            }
        }
        else
        {
            var bearing = Math.Atan2(ex.Dir.Y, ex.Dir.X) * 180 / Math.PI;
            var tilt = Math.Asin(Math.Clamp(ex.Dir.Z, -1, 1)) * 180 / Math.PI;
            view = new Entity(edit.NewId(), Views.Class, $"Sketch – {name}", new JsonObject
            {
                ["kind"] = RefPlanes.Kind, ["scale"] = 50, ["x"] = R(ex.Origin.X), ["y"] = R(ex.Origin.Y), ["z"] = R(ex.Origin.Z), ["bearing"] = R(bearing), ["tilt"] = R(tilt), ["spin"] = 0,
                [SketchesKey] = storey.Id, [ForeignMesh.SketchOfKey] = owner,
            });
            edit.Add(view);
        }
        if (Sketches.PlaneOf(edit.Model, view) is not { } plane || Math.Abs(Math.Abs(Vec3.Dot(plane.Normal, ex.Dir)) - 1) > 1e-9)
        {
            if (!ex.Upright) edit.Remove(view.Id);
            return null;
        }
        Vec2 Local(Vec2 p) { var d = ex.World(p) - plane.Origin; return new Vec2(Math.Round(Vec3.Dot(d, plane.Right), 9), Math.Round(Vec3.Dot(d, plane.Up), 9)); }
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
        var sense = Vec3.Dot(plane.Normal, ex.Dir);
        var attrs = new JsonObject { ["operation"] = "extrude", ["profile"] = profile.Id, ["depth"] = R(ex.Depth * sense), ["offset"] = R(Vec3.Dot(ex.Origin - plane.Origin, plane.Normal)) };
        if (Math.Abs(ex.Taper) > 1e-9) attrs["taper"] = R(ex.Taper);
        return attrs;
    }

    /// <summary>
    /// A revolution as Studio's (decisions 987, 990): its profile drawn as a closed polyline (role <c>profile</c>) and its
    /// axis as a line (role <c>axis</c>) on a reference plane through the axis (upright or tilted), along the profile's radius, of its own (named after the element, marked
    /// with <see cref="SketchesKey"/> as the storey's), the solid turned a whole turn; Lapin turns it by its own chords, the gate allowing
    /// the source's facets as a curved wall's (decision 955).
    /// </summary>
    static JsonObject? SketchRevolution(IEdit edit, Revolution rev, string owner, string name, Entity storey)
    {
        // A plane through the axis, along its profile's radius: its normal square to both.
        var normal = Vec3.Cross(rev.Radial, rev.Axis).Normalized();
        var (lo, hi) = (rev.Profile.Min(p => p.Y), rev.Profile.Max(p => p.Y));
        var at = rev.World(new Vec2(0, lo));
        var view = new Entity(edit.NewId(), Views.Class, $"Sketch – {name}", new JsonObject
        {
            ["kind"] = RefPlanes.Kind, ["scale"] = 50, ["x"] = R(at.X), ["y"] = R(at.Y), ["z"] = R(at.Z),
            ["bearing"] = R(Math.Atan2(normal.Y, normal.X) * 180 / Math.PI), ["tilt"] = R(Math.Asin(Math.Clamp(normal.Z, -1, 1)) * 180 / Math.PI), ["spin"] = 0,
            [SketchesKey] = storey.Id, [ForeignMesh.SketchOfKey] = owner,
        });
        edit.Add(view);
        if (Sketches.PlaneOf(edit.Model, view) is not { } plane || Math.Abs(Math.Abs(Vec3.Dot(plane.Normal, normal)) - 1) > 1e-9) { edit.Remove(view.Id); return null; }
        JsonArray Local(Vec2 p) { var d = rev.World(p) - plane.Origin; return new JsonArray(R(Vec3.Dot(d, plane.Right)), R(Vec3.Dot(d, plane.Up))); }
        Entity Draw(JsonObject shape, string role, string word)
        {
            var d = new Entity(edit.NewId(), IfcClass.Annotation, Drafts.UniqueName(edit.Model, view.Id, word),
                new JsonObject { ["viewId"] = view.Id, ["layer"] = "0", ["shape"] = shape, ["role"] = role, [ForeignMesh.SketchOfKey] = owner }, Drafts.Predefined);
            edit.Add(d);
            return d;
        }
        var profile = Draw(new JsonObject { ["type"] = "polyline", ["pts"] = new JsonArray([.. rev.Profile.Select(p => (JsonNode)Local(p))]), ["closed"] = true }, "profile", "Profile");
        var axis = Draw(new JsonObject { ["type"] = "line", ["a"] = Local(new Vec2(0, lo)), ["b"] = Local(new Vec2(0, hi)) }, "axis", "Axis");
        return new JsonObject { ["operation"] = "revolve", ["profile"] = profile.Id, ["guide"] = axis.Id, ["angle"] = rev.Angle };
    }

    /// <summary>
    /// The extrusion a closed mesh is, when it is one (decisions 986, 988): along a direction (upright tried first, then each face's
    /// normal; upright first, else the longest) its points lie on two planes only, its base's and its end's, each with faces of its own; its end the base again (a
    /// straight extrusion) or the base moved in or out evenly (a taper: its sides leaning alike); the base's border chained into its
    /// outline and holes. A twisted, sheared or otherwise shaped body is none.
    /// </summary>
    static Prism? ReadPrism(List<Vec3> verts, List<(int A, int B, int C)> tris)
    {
        var tried = new List<Vec3> { new(0, 0, 1) };
        // Its flat faces' directions, the largest first (a cap, an end), at most 64.
        var areas = new List<(Vec3 N, double Area)>();
        foreach (var (a, b, c) in tris)
        {
            var n = Vec3.Cross(verts[b] - verts[a], verts[c] - verts[a]);
            var area = n.Length / 2;
            if (area < 1e-12) continue;
            n = n.Normalized();
            if (n.Z < -1e-9 || Math.Abs(n.Z) <= 1e-9 && (n.Y < -1e-9 || Math.Abs(n.Y) <= 1e-9 && n.X < 0)) n = -n;
            var k = areas.FindIndex(x => (x.N - n).Length < 1e-6);
            if (k < 0) areas.Add((n, area)); else areas[k] = (areas[k].N, areas[k].Area + area);
        }
        foreach (var (n, _) in areas.OrderByDescending(x => x.Area))
        {
            if (!tried.Any(t => (t - n).Length < 1e-6)) tried.Add(n);
            if (tried.Count > 64) break;
        }
        // Upright when it is one (as drawn on a plan); else along its length (a bar is a prism every way across too).
        if (PrismAlong(verts, tris, tried[0]) is { } upright) return upright;
        return tried.Skip(1).Select(d => PrismAlong(verts, tris, d)).OfType<Prism>().MaxBy(p => p.Depth);
    }

    static Prism? PrismAlong(List<Vec3> verts, List<(int A, int B, int C)> tris, Vec3 d)
    {
        const double tol = 1e-6;
        var s = verts.Select(v => Vec3.Dot(v, d)).ToList();
        var (s0, s1) = (s.Min(), s.Max());
        if (!(s1 - s0 > tol) || s.Any(x => Math.Abs(x - s0) > tol && Math.Abs(x - s1) > tol)) return null;
        bool At(int i, double level) => Math.Abs(s[i] - level) <= tol;
        var cap0 = tris.Where(t => At(t.A, s0) && At(t.B, s0) && At(t.C, s0)).ToList();
        var cap1 = tris.Where(t => At(t.A, s1) && At(t.B, s1) && At(t.C, s1)).ToList();
        if (cap0.Count == 0 || cap1.Count == 0) return null;
        var u = Math.Abs(d.Z) > 1 - 1e-9 ? new Vec3(1, 0, 0) : Vec3.Cross(new Vec3(0, 0, 1), d).Normalized();
        var v = Vec3.Cross(d, u);
        var origin = d * s0;
        Vec2 P(int i) { var q = verts[i] - origin; return new Vec2(Vec3.Dot(q, u), Vec3.Dot(q, v)); }
        if (Border(cap0, P) is not { } r0 || Border(cap1, P) is not { } r1 || r0.Count != r1.Count) return null;
        static (List<Vec2> Outer, List<List<Vec2>> Holes)? Split(List<List<Vec2>> rings)
        {
            var outer = rings.MaxBy(r => Math.Abs(Polygon2.SignedArea(r)))!;
            var holes = rings.Where(r => r != outer).ToList();
            if (holes.Any(h => !h.All(p => Polygon2.Contains(outer, p)) || holes.Any(o => o != h && h.All(p => Polygon2.Contains(o, p))))) return null;
            return ([.. Polygon2.EnsureCcw(outer)], [.. holes.Select(h => Polygon2.EnsureCcw(h).ToList())]);
        }
        if (Split(r0) is not { } b0 || Split(r1) is not { } b1) return null;
        static bool Same(IReadOnlyList<Vec2> a, IReadOnlyList<Vec2> b) => a.Count == b.Count && a.All(p => b.Any(q => (q - p).Length < 1e-5));
        bool HolesMatch(Func<List<Vec2>, IReadOnlyList<Vec2>?> f) => b0.Holes.All(h => f(h) is { } m && b1.Holes.Any(o => Same(m, o)));
        var depth = s1 - s0;
        var taper = 0.0;
        if (!(Same(b0.Outer, b1.Outer) && HolesMatch(h => h)))
        {
            // A taper: the end the base moved in by one distance (its first side's, found on the end parallel to it), holes out by it.
            var o0 = b0.Outer;
            var e = (o0[1] - o0[0]).Normalized();
            var inward = new Vec2(-e.Y, e.X);
            var o1 = b1.Outer;
            var k = Enumerable.Range(0, o1.Count).FirstOrDefault(i => ((o1[(i + 1) % o1.Count] - o1[i]).Normalized() - e).Length < 1e-6, -1);
            if (k < 0) return null;
            var by = Vec2.Dot(o1[k] - o0[0], inward);
            if (Math.Abs(by) < 1e-6 || Solids.Inset(o0, by) is not { } inset || !Same(inset, o1) || !HolesMatch(h => Solids.Inset(h, -by))) return null;
            taper = Math.Atan(by / depth) * 180 / Math.PI;
            if (Math.Abs(taper) >= 89) return null;
        }
        return new Prism(d, origin, u, v, b0.Outer, b0.Holes, depth, taper);
    }

    /// <summary>The border of a face made of triangles (edges used once), chained into rings of corners in the plane (null when it does not chain).</summary>
    static List<List<Vec2>>? Border(List<(int A, int B, int C)> face, Func<int, Vec2> at)
    {
        var key = new Dictionary<(long, long), int>();
        var pts = new List<Vec2>();
        int K(int i) { var p = at(i); var k = ((long)Math.Round(p.X * 1e6), (long)Math.Round(p.Y * 1e6)); if (!key.TryGetValue(k, out var j)) { j = pts.Count; pts.Add(p); key[k] = j; } return j; }
        var count = new Dictionary<(int, int), int>();
        var directed = new List<(int, int)>();
        foreach (var (a, b, c) in face)
            foreach (var (p, q) in new[] { (K(a), K(b)), (K(b), K(c)), (K(c), K(a)) })
            {
                if (p == q) continue;
                var w = p < q ? (p, q) : (q, p);
                count[w] = count.GetValueOrDefault(w) + 1;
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
            var cur = start;
            do
            {
                if (!left.Remove(cur) || !next.TryGetValue(cur, out var to)) return null;
                ring.Add(pts[cur]);
                cur = to;
            } while (cur != start);
            var corners = ring.Where((p, i) => Math.Abs(Vec2.Cross(p - ring[(i + ring.Count - 1) % ring.Count], ring[(i + 1) % ring.Count] - p)) > 1e-12).ToList();
            if (corners.Count < 3) return null;
            rings.Add(corners);
        }
        return rings.Count > 0 ? rings : null;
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
