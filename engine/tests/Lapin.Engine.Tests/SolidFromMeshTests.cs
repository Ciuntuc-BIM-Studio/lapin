using Lapin.Geometry;
using Xunit.Abstractions;

namespace Lapin.Engine.Tests;

/// <summary>A triangle mesh read as a solid (SolidFromMesh): coplanar triangles merged into faces, in time that grows with the mesh, open meshes too.</summary>
public class SolidFromMeshTests
{
    /// <summary>A height field over n × n squares, two triangles each, on a curved surface (no two triangles coplanar), closed underneath by nothing: open.</summary>
    static (List<Vec3> V, List<(int, int, int)> T) Dome(int n)
    {
        var v = new List<Vec3>();
        var t = new List<(int, int, int)>();
        for (var j = 0; j <= n; j++)
            for (var i = 0; i <= n; i++)
            {
                double x = (double)i / n - 0.5, y = (double)j / n - 0.5;
                v.Add(new Vec3(x, y, 1 - x * x - y * y * 1.3));
            }
        for (var j = 0; j < n; j++)
            for (var i = 0; i < n; i++)
            {
                int a = j * (n + 1) + i, b = a + 1, c = a + n + 1, d = c + 1;
                t.Add((a, b, d)); t.Add((a, d, c));
            }
        return (v, t);
    }

    [Fact]
    public void A_needle_left_by_a_boolean_is_taken_out_and_the_solid_stays_closed()
    {
        // A unit cube whose front face has a corner in the middle of its top edge (m), which the top face does not: the
        // boolean library closes the gap with a triangle of no area (5, 4, m), its three corners on one line.
        List<Vec3> v =
        [
            new(0, 0, 0), new(1, 0, 0), new(1, 1, 0), new(0, 1, 0), new(0, 0, 1), new(1, 0, 1), new(1, 1, 1), new(0, 1, 1), new(0.5, 0, 1),
        ];
        List<(int, int, int)> t =
        [
            (0, 2, 1), (0, 3, 2), (4, 5, 6), (4, 6, 7), (0, 1, 5), (0, 5, 8), (0, 8, 4),
            (3, 7, 6), (3, 6, 2), (0, 4, 7), (0, 7, 3), (1, 2, 6), (1, 6, 5), (5, 4, 8),
        ];
        var s = SolidFromMesh.Build(v, t)!;
        Assert.True(Topology.IsManifold(s), string.Join("; ", Topology.Validate(s).Select(d => d.Message)));
        Assert.Equal(6, s.Faces.Length);
        Assert.Equal(1, Measure.Volume(s), 9);
    }

    /// <summary>
    /// The read's growth rather than its seconds, which a loaded runner stretches, timed apart from the parallel tests
    /// (<see cref="Scaling.Serial"/>), as the other timing tests are (#81).
    /// </summary>
    [Collection(Scaling.Serial)]
    public sealed class Timing(ITestOutputHelper output)
    {
        [Fact]
        public void A_big_mesh_is_read_in_time_that_grows_with_it()
        {
            // An edge key hashed as a plain long (its halves XOR'd) crowds nearby vertices' edges into a few buckets: the read
            // then grows with the square of the mesh, and 180,000 triangles take minutes. So the growth is taken on 11,250 and
            // 45,000 triangles, where it fails in under a minute.
            var (small, large) = (Dome(75), Dome(150));
            SolidFromMesh.Build(small.V, small.T);
            // The small mesh read four times against the large one once: as many triangles each, so both tries last about as
            // long and a busy machine stretches them alike. A short try's best slips in between other programs' turns, which a
            // long try cannot, and the ratio of one read of each then passes its limit.
            var best = Scaling.Best(10,
                () => { for (var k = 0; k < 4; k++) SolidFromMesh.Build(small.V, small.T); },
                () => SolidFromMesh.Build(large.V, large.T));
            var ratio = best[1] / best[0];
            output.WriteLine($"4 × {small.T.Count} triangles {best[0]:0} ms, {large.T.Count} triangles {best[1]:0} ms, ratio {ratio:0.00}");
            // About 1 as built, about 4 with the edges crowded.
            Assert.True(ratio < 2.5, $"{large.T.Count} triangles took {best[1]:0} ms, {ratio:0.00}× the {best[0]:0} ms of four reads of {small.T.Count}");

            // The big mesh, read whole. Its squares are flat (a separable height), so each square's two triangles are one face.
            var (v, t) = Dome(300);
            var s = SolidFromMesh.Build(v, t);
            Assert.NotNull(s);
            Assert.Equal(90_000, s!.Faces.Length);
        }
    }

    [Fact]
    public void An_open_mesh_whose_boundary_ends_nowhere_is_read_without_failing()
    {
        // Two triangles sharing an edge, and a third hanging off one corner by a single vertex: boundaries that stop.
        var v = new List<Vec3> { new(0, 0, 0), new(1, 0, 0), new(0, 1, 0), new(1, 1, 0.2), new(2, 0, 0.5), new(2, 1, 1) };
        var t = new List<(int, int, int)> { (0, 1, 2), (1, 3, 2), (1, 4, 5), (0, 2, 5) };
        var ex = Record.Exception(() => SolidFromMesh.Build(v, t));
        Assert.Null(ex);
    }
    /// <summary>
    /// Forum topic 602 (a cabinet from Blender as a GLB): coplanar triangles lying over one another, as a modeller's boolean leaves
    /// them, read once along the edge two of them share the same way, so the face's loops did not hold the triangles' surface and
    /// its triangulation left part of the face out or bridged the opening beside it. A square frame round an opening, a slab
    /// 0.2 thick, with one more triangle lying over its top's front strip: everything drawn lies on the file's triangles, and
    /// all of the top is drawn.
    /// </summary>
    [Fact]
    public void Triangles_lying_over_one_another_are_drawn_as_they_are_never_across_the_opening()
    {
        var v = new List<Vec3>();
        var t = new List<(int, int, int)>();
        Vec2[] outer = [new(0, 0), new(3, 0), new(3, 3), new(0, 3)], inner = [new(1, 1), new(2, 1), new(2, 2), new(1, 2)];
        int At(Vec2 p, double z) { v.Add(new Vec3(p.X, p.Y, z)); return v.Count - 1; }
        var (o0, o1, i0, i1) = (outer.Select(p => At(p, 0)).ToArray(), outer.Select(p => At(p, 0.2)).ToArray(), inner.Select(p => At(p, 0)).ToArray(), inner.Select(p => At(p, 0.2)).ToArray());
        for (var k = 0; k < 4; k++)
        {
            var n = (k + 1) % 4;
            t.Add((o1[k], o1[n], i1[n])); t.Add((o1[k], i1[n], i1[k]));     // the top, up
            t.Add((o0[k], i0[n], o0[n])); t.Add((o0[k], i0[k], i0[n]));     // the bottom, down
            t.Add((o0[k], o0[n], o1[n])); t.Add((o0[k], o1[n], o1[k]));     // the outside, out
            t.Add((i0[k], i1[n], i0[n])); t.Add((i0[k], i1[k], i1[n]));     // the opening's sides, into it
        }
        // One more triangle on the top's front strip, over the frame's own: the front edge run twice the same way.
        var m = At(new Vec2(1.5, 0.5), 0.2);
        t.Add((o1[0], o1[1], m));
        var s = SolidFromMesh.Build(v, t);
        Assert.NotNull(s);
        var mesh = Tessellator.Tessellate(s!);
        Vec3 P(int i) => new(mesh.Positions[3 * i], mesh.Positions[3 * i + 1], mesh.Positions[3 * i + 2]);
        bool OnInput(Vec3 q) => t.Any(x =>
        {
            var (a, b, c) = (v[x.Item1], v[x.Item2], v[x.Item3]);
            var n = Vec3.Cross(b - a, c - a);
            if (Math.Abs(Vec3.Dot(q - a, n.Normalized())) > 1e-5) return false;
            double Side(Vec3 p0, Vec3 p1) => Vec3.Dot(Vec3.Cross(p1 - p0, q - p0), n);
            return Side(a, b) >= -1e-9 && Side(b, c) >= -1e-9 && Side(c, a) >= -1e-9;
        });
        var top = 0.0;
        for (var k = 0; k + 2 < mesh.Indices.Length; k += 3)
        {
            var (a, b, c) = (P(mesh.Indices[k]), P(mesh.Indices[k + 1]), P(mesh.Indices[k + 2]));
            Assert.True(OnInput((a + b + c) * (1.0 / 3)), $"a triangle drawn off the file's surface, round {(a + b + c) * (1.0 / 3)}");
            var n = Vec3.Cross(b - a, c - a);
            if (n.Z > 0 && Math.Abs(a.Z - 0.2) < 1e-6) top += n.Length / 2;
        }
        // The top's frame (9 less the 1 m² opening) all drawn; the triangle over it drawn too.
        Assert.True(top >= 8 - 1e-6, $"the top drawn is {top} m², the frame is 8 m²");
    }

    /// <summary>
    /// A U-shaped prism (x 0–3, z 0–2, the notch x 1–2 down to z 0.5; y 0–1) whose two ends are fanned from their first corner, as an
    /// exporter fans a concave n-gon: the fan folds back over the notch, some of its triangles facing in. Each end reads back as the
    /// one flat U it is (docs/plan-studio-move-edges.md S3: read by facing, it was pieces of both ways lying over one another, and a
    /// corner moved on it was refused as crossing itself).
    /// </summary>
    [Fact]
    public void A_flat_side_fanned_from_a_corner_over_a_notch_reads_back_as_one_face_and_its_corners_move()
    {
        (double X, double Z)[] u = [(0, 0), (3, 0), (3, 2), (2, 2), (2, 0.5), (1, 0.5), (1, 2), (0, 2)];
        var v = new List<Vec3>();
        foreach (var (x, z) in u) v.Add(new Vec3(x, 0, z));
        foreach (var (x, z) in u) v.Add(new Vec3(x, 1, z));
        var n = u.Length;
        var t = new List<(int, int, int)>();
        // The end at y 0 faces −y: the outline as listed (x, z) runs counter-clockwise seen from −y. Fanned from corner 0.
        for (var k = 1; k + 1 < n; k++) t.Add((0, k, k + 1));
        // The end at y 1, the other way round, fanned from its corner 0 too.
        for (var k = 1; k + 1 < n; k++) t.Add((n, n + k + 1, n + k));
        // The sides, a quad each.
        for (var k = 0; k < n; k++)
        {
            int a = k, b = (k + 1) % n;
            t.Add((a, b + n, b)); t.Add((a, a + n, b + n));
        }
        // Folded: some fan triangles face in.
        Assert.Contains(t.Take(n - 2), x => Vec3.Cross(v[x.Item2] - v[x.Item1], v[x.Item3] - v[x.Item1]).Y > 0);
        var s = SolidFromMesh.Build(v, t);
        Assert.NotNull(s);
        Assert.Equal(0, Measure.OpenEdges(s!));
        Assert.Equal(4.5, Measure.Volume(s!), 9);
        // The two U ends and the eight sides.
        Assert.Equal(10, s!.Faces.Length);
        Assert.Equal(2, s.Faces.Count(f => f.Outer.Length == 8 && Math.Abs(Math.Abs(f.Normal.Y) - 1) < 1e-9));
        // A corner of the end lowered: the bottom folds at its ear, the end and the west side stay flat.
        var moved = SubMove.Apply(s, [new Vec3(0, 0, 0)], new Vec3(0, 0, -0.2));
        Assert.Null(moved.Refused);
        Assert.Equal(0, Measure.OpenEdges(moved.Solid!));
        Assert.Equal(11, moved.Solid!.Faces.Length);
    }
}
