using Lapin.Geometry;

namespace Lapin.Mesh;

/// <summary>A shape shared by several elements, in its own coordinates (its origin the lowest corner of its bounds).</summary>
public sealed record InstancedPrototype(int Index, IReadOnlyList<MeshPart> LocalParts, float[] LocalEdges, int UseCount);

/// <summary>What <see cref="MeshInstancing.Analyze"/> found: the shared shapes, and for each element on one, which and where it stands.</summary>
public sealed record InstancedScene(
    IReadOnlyList<InstancedPrototype> Prototypes,
    IReadOnlyDictionary<MeshElement, (int PrototypeIndex, Vec3 Translation)> Instances
);

/// <summary>
/// Repeated shapes in the mesh exports (glTF, USD, COLLADA; docs/plan-instancing.md, "real instancing"): elements whose parts are
/// the same (materials, indices, positions, normals and UVs) once moved to their own lowest corner share one mesh, and each is a
/// node moved to its place. Only when the export asks for it (<see cref="MeshScene.Instanced"/>); a shape met once stays its
/// element's own mesh. Moves only, no turns: two copies turned apart are two shapes.
/// </summary>
public static class MeshInstancing
{
    public static readonly InstancedScene None = new([], new Dictionary<MeshElement, (int, Vec3)>(ReferenceEqualityComparer.Instance));

    /// <summary>The shared shapes of <paramref name="scene"/>; <see cref="None"/> when the scene does not ask for them.</summary>
    public static InstancedScene Analyze(MeshScene scene)
    {
        if (!scene.Instanced) return None;
        // Each shape met: the first element of it and where its corner is, then every element of the same shape.
        var buckets = new Dictionary<ulong, List<int>>();
        var shapes = new List<(MeshElement First, Vec3 Origin, List<(MeshElement Element, Vec3 Origin)> Uses)>();
        foreach (var g in scene.Groups)
            foreach (var e in g.Elements.SelectMany(x => x.Flatten()))
            {
                // An assembly's node is over its parts' nodes, and a planting carries its plants: neither is moved.
                if (e.Parts.Count == 0 && e.Edges.Length < 6) continue;
                if (e.Children is { Count: > 0 } || e.Plants is { Count: > 0 }) continue;
                var origin = BoundsMin(e);
                var hash = ShapeHash(e, origin);
                if (!buckets.TryGetValue(hash, out var list)) buckets[hash] = list = [];
                var matched = false;
                foreach (var i in list)
                    if (SameShape(shapes[i].First, shapes[i].Origin, e, origin))
                    {
                        shapes[i].Uses.Add((e, origin));
                        matched = true;
                        break;
                    }
                if (matched) continue;
                list.Add(shapes.Count);
                shapes.Add((e, origin, [(e, origin)]));
            }

        var protos = new List<InstancedPrototype>();
        var instances = new Dictionary<MeshElement, (int PrototypeIndex, Vec3 Translation)>(ReferenceEqualityComparer.Instance);
        foreach (var (first, origin, uses) in shapes)
        {
            // A shape met once stays its element's own mesh; only a shared one is copied to its own coordinates.
            if (uses.Count < 2) continue;
            var index = protos.Count;
            protos.Add(new InstancedPrototype(index, [.. first.Parts.Select(p => p with { Positions = Shift(p.Positions, origin) })], Shift(first.Edges, origin), uses.Count));
            foreach (var (el, o) in uses) instances[el] = (index, o);
        }
        return new InstancedScene(protos, instances);
    }

    static Vec3 BoundsMin(MeshElement e)
    {
        float mx = float.PositiveInfinity, my = float.PositiveInfinity, mz = float.PositiveInfinity;
        void Take(float[] a)
        {
            for (var i = 0; i + 2 < a.Length; i += 3)
            {
                if (a[i] < mx) mx = a[i];
                if (a[i + 1] < my) my = a[i + 1];
                if (a[i + 2] < mz) mz = a[i + 2];
            }
        }
        foreach (var p in e.Parts) Take(p.Positions);
        Take(e.Edges);
        return float.IsFinite(mx) ? new Vec3(mx, my, mz) : Vec3.Zero;
    }

    static float[] Shift(float[] src, Vec3 o)
    {
        if (src.Length == 0) return src;
        var dst = new float[src.Length];
        float ox = (float)o.X, oy = (float)o.Y, oz = (float)o.Z;
        for (var i = 0; i + 2 < src.Length; i += 3)
        {
            dst[i] = src[i] - ox;
            dst[i + 1] = src[i + 1] - oy;
            dst[i + 2] = src[i + 2] - oz;
        }
        return dst;
    }

    /// <summary>A hash of the shape moved to its corner: its counts, materials and a sample of its points (to the 0.1 mm).</summary>
    static ulong ShapeHash(MeshElement e, Vec3 o)
    {
        var h = 14695981039346656037UL;
        void Mix(ulong v) { h ^= v; h *= 1099511628211UL; }
        float[] origin = [(float)o.X, (float)o.Y, (float)o.Z];
        Mix((ulong)e.Parts.Count);
        Mix((ulong)e.Edges.Length);
        foreach (var p in e.Parts)
        {
            Mix((ulong)p.Material);
            Mix((ulong)p.Positions.Length);
            Mix((ulong)p.Indices.Length);
            // A sample of the coordinates. Two equal shapes whose value sits on a rounding edge land in two buckets and stay two
            // meshes: never merged wrongly, only not shared.
            var step = Math.Max(1, p.Positions.Length / 24);
            for (var i = 0; i < p.Positions.Length; i += step)
                Mix((ulong)(long)Math.Round((p.Positions[i] - origin[i % 3]) * 10000f));
        }
        return h;
    }

    /// <summary>Whether two elements are the same shape, each moved to its own corner (positions within 0.1 mm, normals and UVs within 0.001).</summary>
    static bool SameShape(MeshElement a, Vec3 oa, MeshElement b, Vec3 ob)
    {
        if (a.Parts.Count != b.Parts.Count || a.Edges.Length != b.Edges.Length) return false;
        float[] da = [(float)oa.X, (float)oa.Y, (float)oa.Z], db = [(float)ob.X, (float)ob.Y, (float)ob.Z];
        bool Points(float[] pa, float[] pb)
        {
            for (var k = 0; k < pa.Length; k++) if (MathF.Abs(pa[k] - da[k % 3] - (pb[k] - db[k % 3])) > 1e-4f) return false;
            return true;
        }
        static bool Near(float[] x, float[] y, float tol)
        {
            for (var k = 0; k < x.Length; k++) if (MathF.Abs(x[k] - y[k]) > tol) return false;
            return true;
        }
        for (var i = 0; i < a.Parts.Count; i++)
        {
            var (pa, pb) = (a.Parts[i], b.Parts[i]);
            if (pa.Material != pb.Material || pa.Positions.Length != pb.Positions.Length || pa.Normals.Length != pb.Normals.Length || pa.Indices.Length != pb.Indices.Length) return false;
            if ((pa.Uvs == null) != (pb.Uvs == null) || pa.Uvs != null && pa.Uvs.Length != pb.Uvs!.Length) return false;
            if (!pa.Indices.AsSpan().SequenceEqual(pb.Indices)) return false;
            if (!Points(pa.Positions, pb.Positions) || !Near(pa.Normals, pb.Normals, 1e-3f)) return false;
            if (pa.Uvs != null && !Near(pa.Uvs, pb.Uvs!, 1e-3f)) return false;
        }
        return Points(a.Edges, b.Edges);
    }
}
