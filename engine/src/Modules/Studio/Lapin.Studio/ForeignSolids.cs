using System.Text.Json.Nodes;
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
        else
        {
            var at = new Vec3(mesh.At.X, mesh.At.Y, mesh.Z);
            var body = StoredBodies.Write(world.Select(p => (p.Slot, "#b8b8b8", (IReadOnlyList<Vec3>)p.V.Select(v => v - at).ToList(), p.Triangles)));
            attrs = new JsonObject { ["operation"] = "body", [StudioModule.BodyKey] = body, ["at"] = new JsonArray(R(at.X), R(at.Y), R(at.Z)), ["rotation"] = 0 };
            label = "Solid";
        }
        if (exportAs != null) attrs["exportAs"] = exportAs;
        if (e.Material is { Length: > 0 } mat) { Materials.Ensure(edit, mat); attrs["material"] = mat; }
        var id = e.GlobalId is { Length: 22 } g && edit.Model.Get(g) == null ? g : edit.NewId();
        var name = e.Name is { Length: > 0 } n ? n : $"{label} {edit.Model.OfClass(cls).Count() + 1}";
        edit.Add(new Entity(id, cls, name, attrs));
        Spatial.Contain(edit, storey.Id, id);
        return id;
    }

    static double R(double x) => Math.Round(x, 9);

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
