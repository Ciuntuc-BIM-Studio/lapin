using System.Text.Json.Nodes;
using Lapin.Geometry;
using Lapin.Model;
using Lapin.Platform;

namespace Lapin.Engine.Tests;

/// <summary>
/// A big stored body is a mesh part (docs/plan-instancing.md, "A real model"): drawn as a mesh with shared vertices,
/// smooth normals and only its crease edges; its solid made when a consumer asks, not before.
/// </summary>
public class MeshPartTests
{
    /// <summary>A V-shaped sheet (z = |x|) over an n × n grid, two triangles a square: its only fold is along x = 0.</summary>
    static (List<Vec3> V, List<(int, int, int)> T) Fold(int n)
    {
        var v = new List<Vec3>();
        var t = new List<(int, int, int)>();
        for (var j = 0; j <= n; j++)
            for (var i = 0; i <= n; i++)
            {
                double x = (double)i / n - 0.5, y = (double)j / n - 0.5;
                v.Add(new Vec3(x, y, Math.Abs(x)));
            }
        for (var j = 0; j < n; j++)
            for (var i = 0; i < n; i++)
            {
                int a = j * (n + 1) + i, b = a + 1, c = a + n + 1, d = c + 1;
                t.Add((a, b, d)); t.Add((a, d, c));
            }
        return (v, t);
    }

    /// <summary>
    /// A closed dome on its floor, <paramref name="seg"/> around and <paramref name="rings"/> up: a body a session builds quickly
    /// (the flat <see cref="Fold"/> sheet is a slow case for the coarser copies, MeshSimplify: about a minute for 115,200 triangles).
    /// </summary>
    internal static (List<Vec3> V, List<(int, int, int)> T) Dome(int seg, int rings, double r)
    {
        var v = new List<Vec3> { new(0, 0, 0) };
        for (var j = 0; j < rings; j++)
        {
            var a = Math.PI / 2 * j / rings;
            for (var i = 0; i < seg; i++) { var b = 2 * Math.PI * i / seg; v.Add(new Vec3(r * Math.Cos(a) * Math.Cos(b), r * Math.Cos(a) * Math.Sin(b), r * Math.Sin(a))); }
        }
        v.Add(new Vec3(0, 0, r));
        var t = new List<(int, int, int)>();
        int At(int j, int i) => 1 + j * seg + (i % seg);
        for (var i = 0; i < seg; i++) t.Add((0, At(0, i + 1), At(0, i)));
        for (var j = 0; j + 1 < rings; j++) for (var i = 0; i < seg; i++) { t.Add((At(j, i), At(j, i + 1), At(j + 1, i + 1))); t.Add((At(j, i), At(j + 1, i + 1), At(j + 1, i))); }
        var top = v.Count - 1;
        for (var i = 0; i < seg; i++) t.Add((At(rings - 1, i), At(rings - 1, i + 1), top));
        return (v, t);
    }

    static Entity Body(List<Vec3> v, List<(int, int, int)> t) =>
        new("m", "IfcBuildingElementProxy", "m", new JsonObject { [StoredBodies.Key] = StoredBodies.Write([("Body", "#c9ced6", v, t)]) });

    [Fact]
    public void A_big_body_is_drawn_as_a_mesh_with_shared_vertices_and_its_crease_edges_only()
    {
        const int n = 240; // 115,200 triangles: over the mesh threshold
        var (v, t) = Fold(n);
        var g = StoredBodies.Geometry(Body(v, t), new ModelStore(), null!)!;
        var part = Assert.Single(g.Parts);
        Assert.NotNull(part.Mesh);
        Assert.False(part.HasSolid);
        Assert.Equal(n * n * 2, part.FaceCount);
        var m = part.Tessellate();
        // Each vertex once, not once per triangle; every triangle; a unit normal each.
        Assert.Equal(v.Count * 3, m.Positions.Length);
        Assert.Equal(n * n * 2 * 3, m.Indices.Length);
        for (var k = 0; k < m.Normals.Length; k += 3)
            Assert.Equal(1, Math.Sqrt(m.Normals[k] * m.Normals[k] + m.Normals[k + 1] * m.Normals[k + 1] + m.Normals[k + 2] * m.Normals[k + 2]), 4);
        // The edges: the four sides (4n) and the fold (n); not the triangles' own.
        Assert.Equal((4 * n + n) * 6, m.Edges.Length);
        var onFold = 0;
        for (var k = 0; k < m.Edges.Length; k += 6) if (Math.Abs(m.Edges[k]) < 1e-9 && Math.Abs(m.Edges[k + 3]) < 1e-9) onFold++;
        Assert.Equal(n, onFold);
        // On the fold, the normal is the mean of both sides: straight up.
        var mid = (n / 2) * (n + 1) + n / 2;
        Assert.Equal(0, m.Normals[3 * mid], 6);
        Assert.Equal(1, m.Normals[3 * mid + 2], 6);
        // The box without the solid; the solid when asked, the same one while it is held.
        Assert.False(part.HasSolid);
        var box = part.Bounds()!.Value;
        Assert.Equal(-0.5, box.Min.X, 9); Assert.Equal(0.5, box.Max.Z, 9);
        var solid = part.Solid;
        Assert.Equal(n * n * 2, solid.Faces.Length);
        Assert.True(part.HasSolid);
        Assert.Same(solid, part.Solid);
        // A solid given anew (a cut) stands on its own: the mesh goes.
        var cut = part with { Solid = new Solid([new(0, 0, 0), new(1, 0, 0), new(0, 1, 0), new(0, 0, 1)], [new Face([0, 2, 1], [], new(0, 0, -1)), new Face([0, 1, 3], [], new(0, -1, 0)), new Face([1, 2, 3], [], new Vec3(1, 1, 1).Normalized()), new Face([0, 3, 2], [], new(-1, 0, 0))]) };
        Assert.Null(cut.Mesh);
        Assert.Equal(4, cut.FaceCount);
    }

    /// <summary>The solid a consumer asked for, through the stored bodies' cache, and how many faces it had.</summary>
    [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.NoInlining)]
    static (int Faces, double Sum) Consume(GeometryPart part)
    {
        var s = part.Solid;
        return (s.Faces.Length, s.Vertices.Sum(v => v.X + 2 * v.Y + 3 * v.Z));
    }

    /// <summary>
    /// A mesh part's solid is made for the consumer that asks and let go once nobody holds it (docs/plan-performance.md, S1.2):
    /// the stored bodies' cache keeps the part, not its solid; asked again, the same solid is made.
    /// </summary>
    [Fact]
    public void A_mesh_parts_solid_is_let_go_once_nobody_holds_it_and_made_the_same_again()
    {
        const int n = 240;
        var (v, t) = Fold(n);
        var body = StoredBodies.Write([("Body", "#c9ced6", v, t)]);
        var part = Assert.Single(StoredBodies.PartsOf(body));
        Assert.NotNull(part.Mesh);
        var first = Consume(part);
        GC.Collect();
        GC.WaitForPendingFinalizers();
        GC.Collect();
        Assert.False(part.HasSolid);
        // The cache still has the part (the same object), and the solid it makes again is the same.
        Assert.Same(part, Assert.Single(StoredBodies.PartsOf(body)));
        Assert.Equal(first, Consume(part));
        Assert.Equal(n * n * 2, first.Faces);
        // A solid given (a cut) is the part's own, kept as before.
        var given = part with { Solid = new Solid([new(0, 0, 0), new(1, 0, 0), new(0, 1, 0), new(0, 0, 1)], [new Face([0, 2, 1], [], new(0, 0, -1)), new Face([0, 1, 3], [], new(0, -1, 0)), new Face([1, 2, 3], [], new Vec3(1, 1, 1).Normalized()), new Face([0, 3, 2], [], new(-1, 0, 0))]) };
        GC.Collect();
        Assert.True(given.HasSolid);
    }

    /// <summary>An element of a big stored body taken out (or built again) does not make its mesh part's solid on the way (S1.1).</summary>
    [Fact]
    public void Forgetting_a_mesh_part_does_not_make_its_solid()
    {
        var (v, t) = Dome(400, 145, 2); // 116,000 triangles
        var f = new Fixture();
        f.Session.Load([Body(v, t)], [], null);
        f.Session.Snapshot();
        var body = (JsonObject)f.Model.Get("m")!.Attrs[StoredBodies.Key]!;
        var part = Assert.Single(StoredBodies.PartsOf(body));
        Assert.NotNull(part.Mesh);
        Assert.False(part.HasSolid);
        f.Run("element.delete", new JsonObject { ["id"] = "m" });
        Assert.Null(f.Model.Get("m"));
        Assert.False(part.HasSolid);
    }

    [Fact]
    public void A_small_body_is_a_solid_as_before()
    {
        // A unit cube of twelve triangles.
        List<Vec3> v = [new(0, 0, 0), new(1, 0, 0), new(1, 1, 0), new(0, 1, 0), new(0, 0, 1), new(1, 0, 1), new(1, 1, 1), new(0, 1, 1)];
        List<(int, int, int)> t = [(0, 2, 1), (0, 3, 2), (4, 5, 6), (4, 6, 7), (0, 1, 5), (0, 5, 4), (1, 2, 6), (1, 6, 5), (2, 3, 7), (2, 7, 6), (3, 0, 4), (3, 4, 7)];
        var part = Assert.Single(StoredBodies.Geometry(Body(v, t), new ModelStore(), null!)!.Parts);
        Assert.Null(part.Mesh);
        Assert.True(part.HasSolid);
        // Coplanar triangles merged: six faces.
        Assert.Equal(6, part.Solid.Faces.Length);
        // An open sheet too small to be a solid stays triangle by triangle, as before.
        var (sv, st) = Fold(20);
        Assert.Equal(800, Assert.Single(StoredBodies.Geometry(Body(sv, st), new ModelStore(), null!)!.Parts).FaceCount);
    }

    [Fact]
    public void A_noisy_mesh_keeps_its_edges_within_a_budget_or_draws_none()
    {
        // A grid whose every vertex is raised at random: nearly every edge is a fold past 30°.
        const int n = 60;
        var rnd = new Random(7);
        var v = new List<Vec3>();
        var t = new List<(int, int, int)>();
        for (var j = 0; j <= n; j++) for (var i = 0; i <= n; i++) v.Add(new Vec3(i, j, rnd.NextDouble() * 3));
        for (var j = 0; j < n; j++) for (var i = 0; i < n; i++) { int a = j * (n + 1) + i, b = a + 1, c = a + n + 1, d = c + 1; t.Add((a, b, d)); t.Add((a, d, c)); }
        var xyz = v.SelectMany(p => new[] { p.X, p.Y, p.Z }).ToArray();
        var tris = t.SelectMany(x => new[] { x.Item1, x.Item2, x.Item3 }).ToArray();
        var all = MeshShading.Smooth(xyz, tris, 30, int.MaxValue).Edges.Length / 6;
        Assert.True(all > n * n, $"{all} creases");
        // A budget below the creases at 30°: a sharper fold that fits, fewer edges, the open ones (the rim) always among them.
        var budget = all / 2;
        var some = MeshShading.Smooth(xyz, tris, 30, budget).Edges.Length / 6;
        Assert.InRange(some, 4 * n, budget);
        // A budget under even the rim: no edges at all.
        Assert.Empty(MeshShading.Smooth(xyz, tris, 30, 4 * n - 1).Edges);
        // Its normals and triangles are the same whatever the edges.
        Assert.Equal(v.Count * 3, MeshShading.Smooth(xyz, tris, 30, 0).Positions.Length);
    }
}

