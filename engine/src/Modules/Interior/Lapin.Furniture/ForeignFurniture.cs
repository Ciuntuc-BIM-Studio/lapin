using System.Runtime.CompilerServices;
using System.Text.Json.Nodes;
using Lapin.Geometry;
using Lapin.Model;
using Lapin.Platform;

namespace Lapin.Furniture;

/// <summary>
/// A foreign element given as a mesh to be placed (an Archicad object, docs/plan-bim-bridge.md AC2, decision 975) made a piece of
/// furniture of the project's own: a model of the user's (<see cref="UserModels"/>) from its pieces, one per shape (its key), a type of
/// that model at its natural size, the piece placed where the source has it, turned as it is, standing at its height over its storey.
/// It is Lapin's own piece (moved, copied, retyped, stretched as any), its body the source's; the gate measures it against it.
/// </summary>
public sealed class ForeignFurniture : IIfcRecognizer
{
    public bool Takes(string ifcClass) => ifcClass == FurnitureModule.Class;

    public string? Recognize(IEdit edit, ForeignElement e, RecognitionContext ctx)
    {
        // Another class declined without a word, as the other recognisers do: an import offers every element it reads to each of
        // them, and each wall or column no other one made was counted "furniture given without its body as a mesh".
        if (e.IfcClass != FurnitureModule.Class) return null;
        if (e.Mesh is not { } mesh) { ctx.Skip("furniture given without its body as a mesh"); return null; }
        var verts = mesh.Pieces.SelectMany(p => p.Vertices).ToList();
        if (verts.Count == 0) { ctx.Skip("furniture without a body"); return null; }
        double[] natural = [verts.Max(v => v.X) - verts.Min(v => v.X), verts.Max(v => v.Y) - verts.Min(v => v.Y), verts.Max(v => v.Z) - verts.Min(v => v.Z)];
        if (natural.Any(x => x < 1e-3)) { ctx.Skip("furniture flat on one axis"); return null; }
        if (natural.Any(x => x > 50)) { ctx.Skip("furniture larger than 50 m"); return null; }
        if (edit.Model.Get(e.StoreyId) is not { } storey) { ctx.Skip("furniture without a storey"); return null; }
        var name = mesh.Source ?? e.TypeName ?? e.Name ?? "Model";
        var model = UserModels.FromMesh(edit, name, mesh.Key, Glb.Write(mesh, name), natural, mesh.Pieces.Select(p => p.Slot),
            "From the source's own library part, as its project has it", mesh.Source);
        var code = model.Str("code")!;
        var type = edit.Model.OfClass(FurnitureModule.TypeClass).FirstOrDefault(t => (string?)t.Attrs["spec"]?[FurnitureModels.Key] == code)
            ?? FurnitureModule.CreateType(edit, FurnitureKinds.Find(FurnitureModels.Key)!, name, new JsonObject
            {
                [FurnitureModels.Key] = code, ["width"] = Math.Round(natural[0], 6), ["depth"] = Math.Round(natural[1], 6), ["height"] = Math.Round(natural[2], 6),
            });
        if (type.Attrs["spec"]?[FurnitureModels.Key] is null) { ctx.Skip("furniture whose model did not take"); return null; }
        ctx.CreatedTypes.Add(type.Id);
        var level = storey.Num("elevation");
        var id = FurnitureModule.Add(edit, storey, type, mesh.At, mesh.Rotation, Math.Round(mesh.Z - level, 6), null, e.GlobalId);
        var piece = edit.Model.Get(id)!;
        var attrs = piece.CloneAttrs();
        // The class the source writes it as (a bathtub's IfcSanitaryTerminal), kept for the export.
        if (mesh.ExportAs is { Length: > 0 } cls && cls != FurnitureModule.Class) attrs["exportAs"] = cls;
        if (e.Name is { Length: > 0 } n) edit.Replace(piece.With(name: n, attrs: attrs)); else edit.Replace(piece.With(attrs: attrs));
        return id;
    }

    /// <summary>The GLB of a mesh's pieces: flat shaded, one material per piece's slot (Lapin.Mesh, a lazy part: only read here).</summary>
    static class Glb
    {
        [MethodImpl(MethodImplOptions.NoInlining)]
        public static byte[] Write(ForeignMesh mesh, string name)
        {
            var slots = mesh.Pieces.Select(p => p.Slot).Distinct().ToList();
            var parts = new List<Lapin.Mesh.MeshPart>();
            foreach (var p in mesh.Pieces)
            {
                var pos = new List<float>(); var nor = new List<float>(); var idx = new List<int>();
                foreach (var (a, b, c) in p.Triangles)
                {
                    var (va, vb, vc) = (p.Vertices[a], p.Vertices[b], p.Vertices[c]);
                    var n = Vec3.Cross(vb - va, vc - va);
                    n = n.Length > 1e-15 ? n.Normalized() : new Vec3(0, 0, 1);
                    foreach (var v in new[] { va, vb, vc })
                    {
                        idx.Add(pos.Count / 3);
                        pos.Add((float)v.X); pos.Add((float)v.Y); pos.Add((float)v.Z);
                        nor.Add((float)n.X); nor.Add((float)n.Y); nor.Add((float)n.Z);
                    }
                }
                if (idx.Count > 0) parts.Add(new Lapin.Mesh.MeshPart(slots.IndexOf(p.Slot), [.. pos], [.. nor], [.. idx]));
            }
            var materials = slots.Select(sl => new Lapin.Mesh.MeshMaterial(sl, 0.8f, 0.8f, 0.8f, 1f, null)).ToList();
            var element = new Lapin.Mesh.MeshElement("", name, FurnitureModule.Class, null, parts, []);
            var scene = new Lapin.Mesh.MeshScene(name, "", [new Lapin.Mesh.MeshGroup("", "", "IfcBuildingStorey", 0, [element])], materials, (0, 0, 0), []);
            return Lapin.Mesh.GltfWriter.Glb(scene);
        }
    }
}
