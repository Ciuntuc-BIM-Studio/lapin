using Lapin.Geometry;

namespace Lapin.Mesh;

/// <summary>A deduplicated prototype mesh in local coordinates (origin = bounding-box min).</summary>
public sealed record InstancedPrototype(int Index, IReadOnlyList<MeshPart> LocalParts, float[] LocalEdges, int UseCount);

/// <summary>Result of <see cref="MeshInstancing.Analyze"/>: repeated elements share one <see cref="InstancedPrototype"/> and carry a translation.</summary>
public sealed record InstancedScene(
    IReadOnlyList<InstancedPrototype> Prototypes,
    IReadOnlyDictionary<MeshElement, (int PrototypeIndex, Vec3 Translation)> Instances
);

/// <summary>
/// Translation-invariant 3D instancing for mesh exports (glTF, USD, COLLADA; docs/plan-instancing.md, Amânate #42).
/// Elements with identical parts (materials, indices, local positions, normals and UVs) after shifting to their own
/// bounding-box min share one prototype geometry, cutting file size and draw calls on repetitive buildings.
/// </summary>
public static class MeshInstancing
{
    public static InstancedScene Analyze(MeshScene scene)
    {
        var buckets = new Dictionary<ulong, List<(int ProtoIndex, List<MeshPart> LocalParts, float[] LocalEdges, List<(MeshElement Element, Vec3 Origin)> Uses)>>();
        var ordered = new List<(List<MeshPart> LocalParts, float[] LocalEdges, List<(MeshElement Element, Vec3 Origin)> Uses)>();

        foreach (var g in scene.Groups)
            foreach (var e in g.Elements.SelectMany(x => x.Flatten()))
            {
                // Skip assemblies/containers with children or empty elements so node translations never shift child nodes.
                if (e.Parts.Count == 0 && e.Edges.Length < 6) continue;
                if (e.Children is { Count: > 0 } || e.Plants is { Count: > 0 }) continue;

                var origin = BoundsMin(e);
                var localParts = ShiftParts(e.Parts, origin);
                var localEdges = ShiftArray(e.Edges, origin);
                var hash = ShapeHash(localParts, localEdges);

                if (!buckets.TryGetValue(hash, out var list))
                    buckets[hash] = list = [];

                var matched = false;
                foreach (var entry in list)
                {
                    if (SameShape(entry.LocalParts, entry.LocalEdges, localParts, localEdges))
                    {
                        entry.Uses.Add((e, origin));
                        matched = true;
                        break;
                    }
                }
                if (!matched)
                {
                    var uses = new List<(MeshElement, Vec3)> { (e, origin) };
                    var idx = ordered.Count;
                    ordered.Add((localParts, localEdges, uses));
                    list.Add((idx, localParts, localEdges, uses));
                }
            }

        var protos = new List<InstancedPrototype>();
        var instances = new Dictionary<MeshElement, (int PrototypeIndex, Vec3 Translation)>(ReferenceEqualityComparer.Instance);
        foreach (var (localParts, localEdges, uses) in ordered)
        {
            // Only instance shapes that actually repeat (>= 2 occurrences); unique elements stay as-is with zero overhead.
            if (uses.Count < 2) continue;
            var pIdx = protos.Count;
            protos.Add(new InstancedPrototype(pIdx, localParts, localEdges, uses.Count));
            foreach (var (el, orig) in uses)
                instances[el] = (pIdx, orig);
        }
        return new InstancedScene(protos, instances);
    }

    static Vec3 BoundsMin(MeshElement e)
    {
        float mx = float.PositiveInfinity, my = float.PositiveInfinity, mz = float.PositiveInfinity;
        foreach (var p in e.Parts)
            for (var i = 0; i + 2 < p.Positions.Length; i += 3)
            {
                if (p.Positions[i] < mx) mx = p.Positions[i];
                if (p.Positions[i + 1] < my) my = p.Positions[i + 1];
                if (p.Positions[i + 2] < mz) mz = p.Positions[i + 2];
            }
        for (var i = 0; i + 2 < e.Edges.Length; i += 3)
        {
            if (e.Edges[i] < mx) mx = e.Edges[i];
            if (e.Edges[i + 1] < my) my = e.Edges[i + 1];
            if (e.Edges[i + 2] < mz) mz = e.Edges[i + 2];
        }
        return float.IsFinite(mx) ? new Vec3(mx, my, mz) : Vec3.Zero;
    }

    static List<MeshPart> ShiftParts(IReadOnlyList<MeshPart> parts, Vec3 o) =>
        parts.Select(p => p with { Positions = ShiftArray(p.Positions, o) }).ToList();

    static float[] ShiftArray(float[] src, Vec3 o)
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

    static ulong ShapeHash(List<MeshPart> parts, float[] edges)
    {
        ulong h = 14695981039346656037UL;
        void Mix(ulong v) { h ^= v; h *= 1099511628211UL; }
        Mix((ulong)parts.Count);
        Mix((ulong)edges.Length);
        foreach (var p in parts)
        {
            Mix((ulong)p.Material);
            Mix((ulong)p.Positions.Length);
            Mix((ulong)p.Indices.Length);
            var step = Math.Max(1, p.Positions.Length / 24);
            for (var i = 0; i < p.Positions.Length; i += step)
                Mix((ulong)(long)Math.Round(p.Positions[i] * 10000f));
        }
        return h;
    }

    static bool SameShape(List<MeshPart> a, float[] ea, List<MeshPart> b, float[] eb)
    {
        if (a.Count != b.Count || ea.Length != eb.Length) return false;
        for (var i = 0; i < a.Count; i++)
        {
            var pa = a[i]; var pb = b[i];
            if (pa.Material != pb.Material || pa.Positions.Length != pb.Positions.Length || pa.Indices.Length != pb.Indices.Length) return false;
            if ((pa.Uvs == null) != (pb.Uvs == null)) return false;
            if (pa.Uvs != null && pa.Uvs.Length != pb.Uvs!.Length) return false;
            for (var k = 0; k < pa.Indices.Length; k++) if (pa.Indices[k] != pb.Indices[k]) return false;
            for (var k = 0; k < pa.Positions.Length; k++) if (MathF.Abs(pa.Positions[k] - pb.Positions[k]) > 1e-4f) return false;
            for (var k = 0; k < pa.Normals.Length; k++) if (MathF.Abs(pa.Normals[k] - pb.Normals[k]) > 1e-3f) return false;
            if (pa.Uvs != null)
                for (var k = 0; k < pa.Uvs.Length; k++) if (MathF.Abs(pa.Uvs[k] - pb.Uvs![k]) > 1e-3f) return false;
        }
        for (var k = 0; k < ea.Length; k++) if (MathF.Abs(ea[k] - eb[k]) > 1e-4f) return false;
        return true;
    }
}
