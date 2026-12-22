using System.Runtime.InteropServices;
using Lapin.Geometry;

namespace Lapin.Booleans;

/// <summary>
/// Booleans by manifold, in double precision (MeshGL64). A solid goes in as
/// its faces triangulated on its own vertex pool (so the mesh is closed), the
/// result comes back as planar faces (<see cref="SolidFromMesh"/>).
/// </summary>
public sealed class ManifoldBooleans : ISolidBooleans
{
    const string Lib = "manifoldc";

    [DllImport(Lib)] static extern IntPtr manifold_alloc_meshgl64();
    [DllImport(Lib)] static extern IntPtr manifold_alloc_manifold();
    [DllImport(Lib)] static extern unsafe IntPtr manifold_meshgl64(IntPtr mem, double* vertProps, nuint nVerts, nuint nProps, ulong* triVerts, nuint nTris);
    [DllImport(Lib)] static extern IntPtr manifold_of_meshgl64(IntPtr mem, IntPtr mesh);
    [DllImport(Lib)] static extern IntPtr manifold_get_meshgl64(IntPtr mem, IntPtr m);
    [DllImport(Lib)] static extern int manifold_status(IntPtr m);
    [DllImport(Lib)] static extern int manifold_is_empty(IntPtr m);
    [DllImport(Lib)] static extern IntPtr manifold_difference(IntPtr mem, IntPtr a, IntPtr b);
    [DllImport(Lib)] static extern IntPtr manifold_union(IntPtr mem, IntPtr a, IntPtr b);
    [DllImport(Lib)] static extern IntPtr manifold_intersection(IntPtr mem, IntPtr a, IntPtr b);
    [DllImport(Lib)] static extern nuint manifold_meshgl64_num_prop(IntPtr m);
    [DllImport(Lib)] static extern nuint manifold_meshgl64_num_vert(IntPtr m);
    [DllImport(Lib)] static extern nuint manifold_meshgl64_num_tri(IntPtr m);
    [DllImport(Lib)] static extern unsafe double* manifold_meshgl64_vert_properties(double* mem, IntPtr m);
    [DllImport(Lib)] static extern unsafe ulong* manifold_meshgl64_tri_verts(ulong* mem, IntPtr m);
    [DllImport(Lib)] static extern void manifold_delete_manifold(IntPtr m);
    [DllImport(Lib)] static extern void manifold_delete_meshgl64(IntPtr m);

    /// <summary>Whether the native library is there (a build without it still runs; booleans are then unavailable).</summary>
    public static bool Available { get; } = Probe();

    static bool Probe() => NativeLibrary.TryLoad(Lib, typeof(ManifoldBooleans).Assembly, null, out _);

    /// <summary>The results kept (docs/plan-boolean-cache.md): the same bodies in, the same body out, done once.</summary>
    public BooleanMemo Memo { get; } = new();

    public Solid? Difference(Solid a, IReadOnlyList<Solid> cutters, string? tag = null) =>
        Memo.Get(1, cutters.Prepend(a), tag ?? a.Tag, () => Run(a, cutters, manifold_difference, tag ?? a.Tag));

    public Solid? Union(IReadOnlyList<Solid> solids, string? tag = null) =>
        solids.Count == 0 ? null : Memo.Get(2, solids, tag ?? solids[0].Tag, () => Run(solids[0], solids.Skip(1).ToList(), manifold_union, tag ?? solids[0].Tag));

    public Solid? Intersection(Solid a, Solid b, string? tag = null) =>
        Memo.Get(3, [a, b], tag ?? a.Tag, () => Run(a, [b], manifold_intersection, tag ?? a.Tag));

    /// <summary>The union and the differences chained in manifold, every input a body as given, the result read once.</summary>
    public Solid? UnionLess(IReadOnlyList<Solid> solids, IReadOnlyList<Solid> cutters, string? tag = null)
    {
        if (solids.Count == 0) return null;
        // The count of the solids united goes in the key's operation: the same bodies split otherwise between the two lists are another boolean.
        return Memo.Get(4 + 8 * solids.Count, solids.Concat(cutters), tag ?? solids[0].Tag, () => DoUnionLess(solids, cutters, tag));
    }

    Solid? DoUnionLess(IReadOnlyList<Solid> solids, IReadOnlyList<Solid> cutters, string? tag)
    {
        var live = new List<IntPtr>();
        try
        {
            var acc = ToManifold(solids[0], live);
            foreach (var (o, op) in solids.Skip(1).Select(x => (x, (Func<IntPtr, IntPtr, IntPtr, IntPtr>)manifold_union))
                .Concat(cutters.Select(x => (x, (Func<IntPtr, IntPtr, IntPtr, IntPtr>)manifold_difference))))
            {
                var m = ToManifold(o, live);
                var r = op(manifold_alloc_manifold(), acc, m);
                live.Add(r);
                acc = r;
            }
            Check(acc);
            return manifold_is_empty(acc) != 0 ? null : FromManifold(acc, tag ?? solids[0].Tag);
        }
        finally
        {
            foreach (var p in live) manifold_delete_manifold(p);
        }
    }

    /// <summary>
    /// Both differences in manifold straight from the triangles (no faces built on the way in or out): each body's meshes united,
    /// then a less b and b less a, read back as triangles. Only the functions this class already imports, so every platform's
    /// library (the Windows one exports just those) serves it.
    /// </summary>
    public (TriangleMesh AOnly, TriangleMesh BOnly)? Apart(IReadOnlyList<TriangleMesh> a, IReadOnlyList<TriangleMesh> b)
    {
        if (a.Count == 0 || b.Count == 0) return null;
        var live = new List<IntPtr>();
        try
        {
            IntPtr Body(IReadOnlyList<TriangleMesh> ms)
            {
                var acc = ToManifold(ms[0], live);
                foreach (var m in ms.Skip(1))
                {
                    var r = manifold_union(manifold_alloc_manifold(), acc, ToManifold(m, live));
                    live.Add(r);
                    acc = r;
                }
                return acc;
            }
            var (ma, mb) = (Body(a), Body(b));
            var ab = manifold_difference(manifold_alloc_manifold(), ma, mb);
            live.Add(ab);
            var ba = manifold_difference(manifold_alloc_manifold(), mb, ma);
            live.Add(ba);
            Check(ab);
            Check(ba);
            return (Triangles(ab), Triangles(ba));
        }
        catch (InvalidOperationException) { return null; }
        finally
        {
            foreach (var p in live) manifold_delete_manifold(p);
        }
    }

    static unsafe IntPtr ToManifold(TriangleMesh s, List<IntPtr> live)
    {
        var triArr = new ulong[s.Triangles.Count * 3];
        var k = 0;
        foreach (var (a, b, c) in s.Triangles) { triArr[k++] = (ulong)a; triArr[k++] = (ulong)b; triArr[k++] = (ulong)c; }
        var props = new double[s.Vertices.Count * 3];
        for (var i = 0; i < s.Vertices.Count; i++) { var v = s.Vertices[i]; props[3 * i] = v.X; props[3 * i + 1] = v.Y; props[3 * i + 2] = v.Z; }
        IntPtr mesh;
        fixed (double* pp = props)
        fixed (ulong* tp = triArr)
            mesh = manifold_meshgl64(manifold_alloc_meshgl64(), pp, (nuint)s.Vertices.Count, 3, tp, (nuint)(triArr.Length / 3));
        try
        {
            var m = manifold_of_meshgl64(manifold_alloc_manifold(), mesh);
            live.Add(m);
            Check(m);
            return m;
        }
        finally { manifold_delete_meshgl64(mesh); }
    }

    static unsafe TriangleMesh Triangles(IntPtr m)
    {
        if (manifold_is_empty(m) != 0) return TriangleMesh.Empty;
        var mesh = manifold_get_meshgl64(manifold_alloc_meshgl64(), m);
        try
        {
            int np = (int)manifold_meshgl64_num_prop(mesh), nv = (int)manifold_meshgl64_num_vert(mesh), nt = (int)manifold_meshgl64_num_tri(mesh);
            var props = new double[nv * np];
            var tris = new ulong[nt * 3];
            fixed (double* pp = props) manifold_meshgl64_vert_properties(pp, mesh);
            fixed (ulong* tp = tris) manifold_meshgl64_tri_verts(tp, mesh);
            var verts = new Vec3[nv];
            for (var i = 0; i < nv; i++) verts[i] = new Vec3(props[i * np], props[i * np + 1], props[i * np + 2]);
            var triangles = new (int A, int B, int C)[nt];
            for (var i = 0; i < nt; i++) triangles[i] = ((int)tris[3 * i], (int)tris[3 * i + 1], (int)tris[3 * i + 2]);
            return new(verts, triangles);
        }
        finally { manifold_delete_meshgl64(mesh); }
    }

    static Solid? Run(Solid first, IReadOnlyList<Solid> others, Func<IntPtr, IntPtr, IntPtr, IntPtr> op, string? tag)
    {
        var live = new List<IntPtr>();
        try
        {
            var acc = ToManifold(first, live);
            foreach (var o in others)
            {
                var m = ToManifold(o, live);
                // Not checked here: asking a result's status computes it, a whole copy of the body for each cutter. Left
                // unevaluated, manifold takes the chain of one operation as one batch.
                var r = op(manifold_alloc_manifold(), acc, m);
                live.Add(r);
                acc = r;
            }
            Check(acc);
            return manifold_is_empty(acc) != 0 ? null : FromManifold(acc, tag);
        }
        finally
        {
            foreach (var p in live) manifold_delete_manifold(p);
        }
    }

    static void Check(IntPtr m)
    {
        var status = manifold_status(m);
        if (status != 0) throw new InvalidOperationException($"manifold: error {status} (the solid is not closed and orientable).");
    }

    // The arrays manifold reads and writes filled in plain loops (docs/plan-performance.md, S1.4): an array per vertex and per
    // triangle, and a list grown triangle by triangle, cost more than the copy itself on a body of many faces.
    static unsafe IntPtr ToManifold(Solid s, List<IntPtr> live)
    {
        var faces = new List<(int A, int B, int C)>[s.Faces.Length];
        var count = 0;
        for (var i = 0; i < faces.Length; i++)
        {
            var f = s.Faces[i];
            faces[i] = Triangulator.Face(s.Vertices, f.Outer, f.Holes, f.Normal);
            count += faces[i].Count;
        }
        var triArr = new ulong[count * 3];
        var k = 0;
        foreach (var list in faces)
            foreach (var (a, b, c) in list) { triArr[k++] = (ulong)a; triArr[k++] = (ulong)b; triArr[k++] = (ulong)c; }
        var props = new double[s.Vertices.Length * 3];
        for (var i = 0; i < s.Vertices.Length; i++) { var v = s.Vertices[i]; props[3 * i] = v.X; props[3 * i + 1] = v.Y; props[3 * i + 2] = v.Z; }
        IntPtr mesh;
        fixed (double* pp = props)
        fixed (ulong* tp = triArr)
            mesh = manifold_meshgl64(manifold_alloc_meshgl64(), pp, (nuint)s.Vertices.Length, 3, tp, (nuint)(triArr.Length / 3));
        try
        {
            var m = manifold_of_meshgl64(manifold_alloc_manifold(), mesh);
            live.Add(m);
            Check(m);
            return m;
        }
        finally { manifold_delete_meshgl64(mesh); }
    }

    static unsafe Solid? FromManifold(IntPtr m, string? tag)
    {
        var mesh = manifold_get_meshgl64(manifold_alloc_meshgl64(), m);
        try
        {
            int np = (int)manifold_meshgl64_num_prop(mesh), nv = (int)manifold_meshgl64_num_vert(mesh), nt = (int)manifold_meshgl64_num_tri(mesh);
            var props = new double[nv * np];
            var tris = new ulong[nt * 3];
            fixed (double* pp = props) manifold_meshgl64_vert_properties(pp, mesh);
            fixed (ulong* tp = tris) manifold_meshgl64_tri_verts(tp, mesh);
            var verts = new Vec3[nv];
            for (var i = 0; i < nv; i++) verts[i] = new Vec3(props[i * np], props[i * np + 1], props[i * np + 2]);
            var triangles = new (int A, int B, int C)[nt];
            for (var i = 0; i < nt; i++) triangles[i] = ((int)tris[3 * i], (int)tris[3 * i + 1], (int)tris[3 * i + 2]);
            var welded = SolidFromMesh.Build(verts, triangles, tag, split: false);
            // Welding merged corners manifold keeps apart (bodies touching along an edge or at a corner: an array's copies meeting
            // at a corner, a cutter's apex on a face): those edges would be shared by four faces, the body not closed. Kept apart
            // then, as manifold gives them, when that is closed (the Trei Ierarhi example's findings 6 and 7, decision 4290).
            // Nothing merged (the usual case): the welded body, as before.
            if (welded == null || welded.Vertices.Length >= nv || Measure.OpenEdges(welded) == 0) return welded;
            // Neither closed: welded, its shells kept apart where they only touch (decision 4294), else as welded.
            return SolidFromMesh.Build(verts, triangles, tag, weld: false) is { } apart && Measure.OpenEdges(apart) == 0 ? apart
                : SolidFromMesh.Build(verts, triangles, tag) ?? welded;
        }
        finally { manifold_delete_meshgl64(mesh); }
    }
}
