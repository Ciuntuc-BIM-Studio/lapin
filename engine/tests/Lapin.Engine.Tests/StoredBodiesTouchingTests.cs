using System.Text;
using System.Text.Json.Nodes;
using Lapin.Architecture;
using Lapin.Drafting;
using Lapin.Geometry;
using Lapin.Mesh;
using Lapin.Studio;

namespace Lapin.Engine.Tests;

/// <summary>
/// A body read back from stored triangles stays closed where its shells only touch along an edge or at a corner (decision 4294):
/// welded by position, such an edge is shared by four faces; read back, the shells are kept apart there, each closed. What touches
/// nowhere, or lies face on face, reads back as before.
/// </summary>
public sealed class StoredBodiesTouchingTests
{
    // A unit cube's corners and its twelve triangles, outward.
    static readonly double[][] Corners = [[0, 0, 0], [1, 0, 0], [1, 1, 0], [0, 1, 0], [0, 0, 1], [1, 0, 1], [1, 1, 1], [0, 1, 1]];
    static readonly int[][] Tris = [[0, 2, 1], [0, 3, 2], [4, 5, 6], [4, 6, 7], [0, 1, 5], [0, 5, 4], [1, 2, 6], [1, 6, 5], [2, 3, 7], [2, 7, 6], [3, 0, 4], [3, 4, 7]];

    /// <summary>Unit cubes at the given corners as one mesh; <paramref name="welded"/>: a point at one place listed once (as a stored body keeps it).</summary>
    static (List<Vec3> V, List<(int A, int B, int C)> T) Cubes(bool welded, params Vec3[] at)
    {
        var v = new List<Vec3>();
        var t = new List<(int, int, int)>();
        foreach (var o in at)
        {
            var ids = new int[8];
            for (var k = 0; k < 8; k++)
            {
                var p = new Vec3(Corners[k][0] + o.X, Corners[k][1] + o.Y, Corners[k][2] + o.Z);
                var found = welded ? v.FindIndex(q => (q - p).Length < 1e-12) : -1;
                if (found < 0) { found = v.Count; v.Add(p); }
                ids[k] = found;
            }
            foreach (var tr in Tris) t.Add((ids[tr[0]], ids[tr[1]], ids[tr[2]]));
        }
        return (v, t);
    }

    static Solid Read((List<Vec3> V, List<(int A, int B, int C)> T) m) => SolidFromMesh.Build(m.V, m.T)!;

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Two_cubes_touching_along_an_edge_read_back_closed(bool welded)
    {
        var s = Read(Cubes(welded, new Vec3(0, 0, 0), new Vec3(1, 1, 0)));
        Assert.Equal(0, Measure.OpenEdges(s));
        Assert.Equal(2, Measure.Volume(s), 12);
        Assert.Equal(12, s.Faces.Length);
        // The edge's two corners are kept apart: each cube its own eight.
        Assert.Equal(16, s.Vertices.Length);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Two_cubes_touching_at_one_corner_read_back_closed(bool welded)
    {
        var s = Read(Cubes(welded, new Vec3(0, 0, 0), new Vec3(1, 1, 1)));
        Assert.Equal(0, Measure.OpenEdges(s));
        Assert.Equal(2, Measure.Volume(s), 12);
        Assert.Equal(12, s.Faces.Length);
    }

    [Fact]
    public void Four_cubes_round_one_upright_edge_alternating_read_back_closed()
    {
        // Two pairs meeting along x = 1, y = 1 diagonally: (0,0)+(1,1) and, stacked above, (1,0)+(0,1).
        var s = Read(Cubes(true, new Vec3(0, 0, 0), new Vec3(1, 1, 0), new Vec3(1, 0, 1), new Vec3(0, 1, 1)));
        Assert.Equal(0, Measure.OpenEdges(s));
        Assert.Equal(4, Measure.Volume(s), 12);
    }

    // ------------------------------------------------------------ untouched: the numbers of the base commit (16591ba83)

    [Fact]
    public void A_lone_cube_and_cubes_apart_read_back_as_before()
    {
        var cube = Cubes(true, new Vec3(0, 0, 0));
        var one = Read(cube);
        Assert.Equal((6, 8, 0), (one.Faces.Length, one.Vertices.Length, Measure.OpenEdges(one)));
        Same(SolidFromMesh.Build(cube.V, cube.T, split: false)!, one);
        var two = Cubes(false, new Vec3(0, 0, 0), new Vec3(3, 0, 0));
        var apart = Read(two);
        Same(SolidFromMesh.Build(two.V, two.T, split: false)!, apart);
        Assert.Equal((12, 16, 0), (apart.Faces.Length, apart.Vertices.Length, Measure.OpenEdges(apart)));
        Assert.Equal(2, Measure.Volume(apart), 12);
    }

    [Fact]
    public void Cubes_lying_face_on_face_read_back_as_before()
    {
        // Back to back on x = 1: a membrane between them (what StudioModule.Joined sinks and takes out), read as it was.
        var m = Cubes(true, new Vec3(0, 0, 0), new Vec3(1, 0, 0));
        var s = Read(m);
        Assert.Equal((8, 12), (s.Faces.Length, s.Vertices.Length));
        Same(SolidFromMesh.Build(m.V, m.T, split: false)!, s);
        Assert.Equal(2, Measure.Volume(s), 12);
    }

    /// <summary>The same body, corner for corner and face for face (what the read-back gave before: split off).</summary>
    static void Same(Solid want, Solid got)
    {
        Assert.Equal(want.Vertices, got.Vertices);
        Assert.Equal(want.Faces.Length, got.Faces.Length);
        for (var i = 0; i < want.Faces.Length; i++)
        {
            Assert.Equal(want.Faces[i].Outer, got.Faces[i].Outer);
            Assert.Equal(want.Faces[i].Holes.Length, got.Faces[i].Holes.Length);
            Assert.Equal(want.Faces[i].Normal, got.Faces[i].Normal);
        }
    }

    [Fact]
    public void An_open_mesh_reads_back_as_before()
    {
        var (v, t) = Cubes(true, new Vec3(0, 0, 0));
        t.RemoveRange(2, 2); // its top gone
        var s = Read((v, t));
        Assert.Equal(5, s.Faces.Length);
        Assert.Equal(4, Measure.OpenEdges(s));
    }

    // ------------------------------------------------------------ through the session

    static Fixture F() => new(new ArchitectureModule(), new DraftingModule(), new StudioModule());
    static double Vol(Fixture f, string id) => f.Session.Geometry(id)!.Parts.Sum(p => Measure.Volume(p.Solid));
    static int Open(Fixture f, string id) => f.Session.Geometry(id)!.Parts.Sum(p => Measure.OpenEdges(p.Solid));

    /// <summary>Two cubes touching along an upright edge, one OBJ object (its points listed once), imported as a reference.</summary>
    static string Imported(Fixture f)
    {
        var (v, t) = Cubes(true, new Vec3(0, 0, 0), new Vec3(1, 1, 0));
        var sb = new StringBuilder("o Pair\n");
        foreach (var p in v) sb.Append(FormattableString.Invariant($"v {p.X} {p.Z} {-p.Y}\n"));
        foreach (var (a, b, c) in t) sb.Append($"f {a + 1} {b + 1} {c + 1}\n");
        MeshImport.Run(f.Session, Encoding.UTF8.GetBytes(sb.ToString()), "pair.obj", new JsonObject(), null, out _);
        return f.Model.Entities.Single(e => e.Str("source") == "pair.obj").Id;
    }

    [Fact]
    public void An_imported_mesh_of_bodies_touching_along_an_edge_is_closed()
    {
        var f = F();
        var id = Imported(f);
        Assert.Equal(2, Vol(f, id), 9);
        Assert.Equal(0, Open(f, id));
    }

    [Fact]
    public void A_Studio_solid_made_of_it_is_closed_and_a_cutter_cuts_it_one_undo_step_its_GlobalId_kept()
    {
        var f = F();
        var id = Imported(f);
        var solid = (string)f.Run("studio.fromElement", new JsonObject { ["ids"] = new JsonArray(id) })!["ids"]![0]!;
        Assert.Equal(id, solid);
        Assert.Equal(0, Open(f, solid));
        Assert.Equal(2, Vol(f, solid), 9);
        // A cutter 0.5 × 0.5 through the first cube's middle, all its height.
        var cutter = (string)f.Run("studio.primitive", new JsonObject { ["shape"] = "box", ["at"] = new JsonArray(0.5, 0.5, -1), ["width"] = 0.5,
            ["length"] = 0.5, ["height"] = 3, ["storeyId"] = f.Storey })!["id"]!;
        f.Run("group.create", new JsonObject { ["ids"] = new JsonArray(solid, cutter) });
        f.Run("studio.setCutter", new JsonObject { ["ids"] = new JsonArray(cutter), ["cutter"] = true });
        Assert.Equal(2 - 0.25, Vol(f, solid), 9);
        Assert.Equal(0, Open(f, solid));
        Assert.Null(f.Session.Geometry(solid)!.Diagnostics);
        f.Session.Undo();
        Assert.Equal(2, Vol(f, solid), 9);
        f.Session.Redo();
        Assert.Equal(2 - 0.25, Vol(f, solid), 9);
        Assert.NotNull(f.Model.Get(solid));
    }
}
