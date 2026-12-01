using System.Diagnostics;
using System.Globalization;
using System.Text;
using System.Text.Json.Nodes;
using Lapin.Architecture;
using Lapin.Drafting;
using Lapin.Drafting.Cad;
using Lapin.Drawing.Import;
using Lapin.Geometry;
using Lapin.Host;
using Lapin.Model;
using Lapin.Package;
using Lapin.Platform;
using Lapin.Protocol;
using Xunit.Abstractions;

namespace Lapin.Engine.Tests;

/// <summary>
/// A DXF's 3D surfaces (docs/dxf-import.md, 3D surfaces): 3DFACE, polyface and polygon meshes and MESH entities brought
/// into the model as references (a stored body each, on the view's storey), one per DXF layer for the 3D faces and one per
/// mesh while they are few; the rest of the import as it was.
/// </summary>
public class DxfSurfaceTests(ITestOutputHelper output)
{
    static Fixture F() => new(new ArchitectureModule(), new DraftingModule());
    internal static string Plan(Fixture f) => (string)f.Run("view.create", new JsonObject { ["kind"] = "plan", ["storeyId"] = f.Storey })!["id"]!;

    internal static string Dxf(string entities, string tables = "", int units = 6) => string.Join("\n", new[]
    {
        "0", "SECTION", "2", "HEADER", "9", "$ACADVER", "1", "AC1027", "9", "$INSUNITS", "70", units.ToString(CultureInfo.InvariantCulture), "0", "ENDSEC",
        "0", "SECTION", "2", "TABLES", tables, "0", "ENDSEC",
        "0", "SECTION", "2", "ENTITIES", entities, "0", "ENDSEC", "0", "EOF",
    }.Where(s => s.Length > 0));

    internal static JsonObject Args(string view, string dxf, Action<JsonObject>? more = null)
    {
        var a = new JsonObject { ["viewId"] = view, ["name"] = "site.dxf", ["data"] = Convert.ToBase64String(Encoding.UTF8.GetBytes(dxf)) };
        more?.Invoke(a);
        return a;
    }

    static string N(double v) => v.ToString("R", CultureInfo.InvariantCulture);

    /// <summary>A 3DFACE on a layer: its corners (three, or four), the fourth repeated as the third for a triangle.</summary>
    internal static string Face(string layer, params (double X, double Y, double Z)[] p)
    {
        var c = p.Length == 3 ? [p[0], p[1], p[2], p[2]] : p;
        var sb = new StringBuilder($"0\n3DFACE\n8\n{layer}\n");
        for (var i = 0; i < 4; i++) sb.Append($"{10 + i}\n{N(c[i].X)}\n{20 + i}\n{N(c[i].Y)}\n{30 + i}\n{N(c[i].Z)}\n");
        return sb.ToString().TrimEnd('\n');
    }

    static string Vertex(int flags, (double X, double Y, double Z) p, params int[] face)
    {
        var sb = new StringBuilder($"0\nVERTEX\n8\nMESHES\n10\n{N(p.X)}\n20\n{N(p.Y)}\n30\n{N(p.Z)}\n70\n{flags}\n");
        for (var i = 0; i < face.Length; i++) sb.Append($"{71 + i}\n{face[i]}\n");
        return sb.ToString().TrimEnd('\n');
    }

    /// <summary>A polyface mesh: four corners of a square and a fifth on the first, two triangles sharing the diagonal, its edge invisible.</summary>
    internal static readonly string Polyface = string.Join("\n",
        "0\nPOLYLINE\n8\nMESHES\n66\n1\n10\n0\n20\n0\n30\n0\n70\n64\n71\n5\n72\n2",
        Vertex(192, (0, 0, 2)), Vertex(192, (1, 0, 2)), Vertex(192, (1, 1, 2)), Vertex(192, (0, 1, 2)), Vertex(192, (0, 0, 2)),
        Vertex(128, (0, 0, 0), 1, 2, -3), Vertex(128, (0, 0, 0), 3, 4, 5),
        "0\nSEQEND\n8\nMESHES");

    /// <summary>A 3 × 3 polygon mesh: a grid 1 m apart, its middle row raised.</summary>
    static string PolygonMesh(int flags = 16) => string.Join("\n",
        $"0\nPOLYLINE\n8\nMESHES\n66\n1\n10\n0\n20\n0\n30\n0\n70\n{flags}\n71\n3\n72\n3",
        string.Join("\n", from i in Enumerable.Range(0, 3) from k in Enumerable.Range(0, 3) select Vertex(64, (k, i, i == 1 ? 0.5 : 0))),
        "0\nSEQEND\n8\nMESHES");

    /// <summary>A MESH (AC1027): a cube's cage, 2 m a side, at subdivision level 1, with its edges and a crease (neither read).</summary>
    internal static string Cube()
    {
        var sb = new StringBuilder("0\nMESH\n8\nMESHES\n100\nAcDbEntity\n100\nAcDbSubDMesh\n71\n2\n72\n0\n91\n1\n92\n8\n");
        (int, int, int)[] v = [(0, 0, 0), (2, 0, 0), (2, 2, 0), (0, 2, 0), (0, 0, 2), (2, 0, 2), (2, 2, 2), (0, 2, 2)];
        foreach (var (x, y, z) in v) sb.Append($"10\n{x}\n20\n{y}\n30\n{z + 10}\n");
        int[][] faces = [[0, 3, 2, 1], [4, 5, 6, 7], [0, 1, 5, 4], [1, 2, 6, 5], [2, 3, 7, 6], [3, 0, 4, 7]];
        sb.Append($"93\n{faces.Length * 5}\n");
        foreach (var f in faces) { sb.Append("90\n4\n"); foreach (var i in f) sb.Append($"90\n{i}\n"); }
        sb.Append("94\n2\n90\n0\n90\n1\n90\n1\n90\n2\n95\n2\n140\n3\n140\n3\n90\n0");
        return sb.ToString();
    }

    internal const string Layers = "0\nTABLE\n2\nLAYER\n0\nLAYER\n2\nTERRAIN\n70\n0\n62\n3\n0\nLAYER\n2\nMESHES\n70\n0\n420\n16744448\n62\n30\n0\nENDTAB";

    internal static List<Entity> Surfaces(Fixture f) => f.Model.OfClass(IfcClass.BuildingElementProxy).Where(e => e.Str("dxfLayer") != null).OrderBy(e => e.Name).ToList();

    internal static (Vec3[] V, (int A, int B, int C)[] T, string Color) Body(Entity e)
    {
        var part = Assert.Single(((JsonObject)e.Attrs[StoredBodies.Key]!)["parts"]!.AsArray())!.AsObject();
        var (v, t) = StoredBodies.ReadPart(part);
        return (Enumerable.Range(0, v.Length / 3).Select(i => new Vec3(v[3 * i], v[3 * i + 1], v[3 * i + 2])).ToArray(),
            Enumerable.Range(0, t.Length / 3).Select(i => (t[3 * i], t[3 * i + 1], t[3 * i + 2])).ToArray(), (string)part["color"]!);
    }

    [Fact]
    public void The_reader_reads_3d_faces_polyface_and_polygon_meshes_and_a_mesh_cage()
    {
        var doc = DxfReader.Read(Dxf(string.Join("\n", Face("TERRAIN", (0, 0, 0), (1, 0, 0), (0, 1, 1)), Face("TERRAIN", (0, 0, 0), (4, 0, 0), (5, 1, 0), (1, 1, 0)), Polyface, PolygonMesh(), PolygonMesh(16 | 32), Cube()), Layers));
        var s = doc.Entities.OfType<DxfSurface>().ToList();
        Assert.Equal([DxfSurface.Face3d, DxfSurface.Face3d, DxfSurface.Polyface, DxfSurface.PolygonMesh, DxfSurface.PolygonMesh, DxfSurface.Mesh], s.Select(x => x.Kind));
        Assert.Equal([3, 4], s.Take(2).Select(x => Assert.Single(x.Faces).Length));
        Assert.Equal(new Vec3(0, 1, 1), s[0].Vertices[2]);
        // The polyface: five vertex records, two faces, the invisible edge's sign dropped.
        Assert.Equal(5, s[2].Vertices.Count);
        Assert.Equal([[0, 1, 2], [2, 3, 4]], s[2].Faces);
        // 3 × 3 open: four quads; closed along N: six.
        Assert.Equal(4, s[3].Faces.Count);
        Assert.Equal([0, 1, 4, 3], s[3].Faces[0]);
        Assert.Equal(6, s[4].Faces.Count);
        // The cube's cage: eight vertices, six quads; its edges and creases after the faces are not faces.
        Assert.Equal(8, s[5].Vertices.Count);
        Assert.Equal(6, s[5].Faces.Count);
        Assert.All(s, x => Assert.False(x.ByLayer && x.Layer == "0"));
        // A 3DSOLID stays what Lapin does not read.
        var solid = DxfReader.Read(Dxf("0\n3DSOLID\n8\n0\n1\nACIS data"));
        Assert.Equal("3DSOLID", Assert.IsType<DxfOther>(Assert.Single(solid.Entities)).Type);
    }

    [Fact]
    public void Faces_come_in_as_one_reference_per_layer_and_meshes_as_one_each_welded_and_in_the_layers_colour()
    {
        var f = F();
        var plan = Plan(f);
        var dxf = Dxf(string.Join("\n",
            Face("TERRAIN", (0, 0, 0), (1, 0, 0), (0, 1, 1)),
            // A parallelogram: its shorter diagonal runs from the second corner to the fourth.
            Face("TERRAIN", (0, 0, 0), (4, 0, 0), (5, 1, 0), (1, 1, 0)),
            Polyface, PolygonMesh(), Cube(), "0\n3DSOLID\n8\n0\n1\nACIS data"), Layers);
        var info = (JsonObject)f.Session.Query("drafting.dxfInfo", Args(plan, dxf))!;
        Assert.Equal(2, (int)info["counts"]!["faces3d"]!);
        Assert.Equal(3, (int)info["counts"]!["meshes"]!);
        Assert.Equal(1, (int)info["unsupported"]!["3DSOLID"]!);

        var r = (JsonObject)f.Run("drafting.importDxf", Args(plan, dxf))!;
        var counts = r["surfaces"]!.AsObject();
        Assert.Equal(2, (int)counts["faces3d"]!);
        Assert.Equal(3, (int)counts["meshes"]!);
        Assert.Equal(2 + 2 + 4 + 6, (int)counts["faces"]!);
        Assert.Equal(4, (int)counts["elements"]!);
        Assert.Equal(1, (int)r["skipped"]!["3DSOLID"]!);
        Assert.Contains(r["notes"]!.AsArray(), n => ((string)n!).Contains("3DSOLID"));

        var made = Surfaces(f);
        Assert.Equal(["MESHES mesh 1", "MESHES mesh 2", "MESHES mesh 3", "TERRAIN"], made.Select(e => e.Name));
        Assert.All(made, e => Assert.Equal(f.Storey, Spatial.StoreyOf(f.Model, e.Id)!.Id));
        Assert.All(made, e => Assert.Equal((string)r["importId"]!, e.Str(Underlays3d.ImportKey)));
        // The terrain: the triangle and the quad welded at the origin (6 corners), the quad split along its shorter diagonal.
        var (tv, tt, tc) = Body(made[3]);
        Assert.Equal("#00ff00", tc);
        Assert.Equal(6, tv.Length);
        Assert.Equal(3, tt.Length);
        int At(Vec3 p) => Array.FindIndex(tv, q => (q - p).Length < 1e-9);
        var (b, d) = (At(new Vec3(4, 0, 0)), At(new Vec3(1, 1, 0)));
        Assert.Equal(2, tt.Count(t => new[] { t.A, t.B, t.C }.Contains(b) && new[] { t.A, t.B, t.C }.Contains(d)));
        // The polyface: its fifth vertex is its first, welded; the true colour of its layer.
        var (pv, pt, pc) = Body(made[0]);
        Assert.Equal(4, pv.Length);
        Assert.Equal(2, pt.Length);
        Assert.Equal("#ff8000", pc);
        Assert.All(pv, p => Assert.Equal(2, p.Z, 9));
        // The polygon mesh: 9 vertices, four quads in eight triangles; the cube: 8 corners, 12 triangles, and a closed solid of six faces.
        Assert.Equal((9, 8), (Body(made[1]).V.Length, Body(made[1]).T.Length));
        Assert.Equal((8, 12), (Body(made[2]).V.Length, Body(made[2]).T.Length));
        var cube = f.Session.Geometry(made[2].Id)!;
        Assert.Equal(6, Assert.Single(cube.Parts).Solid.Faces.Length);
        Assert.Equal(8.0, Measure.Volume(cube.Parts[0].Solid), 6);
        // The cube's cage stands at z 10–12, as the file says, outward.
        Assert.Equal(10.0, Body(made[2]).V.Min(p => p.Z), 9);
    }

    [Fact]
    public void Units_origin_rotation_and_scale_place_the_surfaces_and_z_follows_the_units()
    {
        var f = F();
        var plan = Plan(f);
        var face = Face("TERRAIN", (1000, 0, 500), (2000, 0, 500), (1000, 1000, 500));
        f.Run("drafting.importDxf", Args(plan, Dxf(face, Layers, units: 4), a => { a["at"] = new JsonArray(10, 0); a["rotation"] = 90; a["scale"] = 2; }));
        var (v, t, _) = Body(Assert.Single(Surfaces(f)));
        Assert.Single(t);
        // mm → m, ×2, turned 90° about the origin, then to (10, 0); heights in the same unit and factor.
        Assert.Contains(v, p => (p - new Vec3(10, 2, 1)).Length < 1e-9);
        Assert.Contains(v, p => (p - new Vec3(10, 4, 1)).Length < 1e-9);
        Assert.Contains(v, p => (p - new Vec3(8, 2, 1)).Length < 1e-9);
        // Its winding kept: the face still looks up.
        var n = Vec3.Cross(v[t[0].B] - v[t[0].A], v[t[0].C] - v[t[0].A]);
        Assert.True(n.Z > 0);
    }

    [Fact]
    public void Layers_chosen_leave_the_others_out_and_surfaces_off_skips_them_all()
    {
        var f = F();
        var plan = Plan(f);
        var dxf = Dxf(string.Join("\n", Face("TERRAIN", (0, 0, 0), (1, 0, 0), (0, 1, 0)), Face("ROADS", (0, 0, 0), (1, 0, 0), (0, 1, 0)), Polyface), Layers);
        f.Run("drafting.importDxf", Args(plan, dxf, a => a["layers"] = new JsonArray("ROADS")));
        Assert.Equal(["ROADS"], Surfaces(f).Select(e => e.Name));
        var g = F();
        var r = (JsonObject)g.Run("drafting.importDxf", Args(Plan(g), dxf, a => a["surfaces"] = false))!;
        Assert.Empty(Surfaces(g));
        Assert.Equal(2, (int)r["skipped"]!["3DFACE"]!);
        Assert.Equal(1, (int)r["skipped"]!["polyface mesh"]!);
        Assert.Equal(0, (int)r["surfaces"]!["elements"]!);
    }

    [Fact]
    public void Many_meshes_on_a_layer_are_merged_into_one_reference()
    {
        var f = F();
        var plan = Plan(f);
        var many = string.Join("\n", Enumerable.Range(0, DxfImport.MeshesApart + 1).Select(_ => Polyface));
        var r = (JsonObject)f.Run("drafting.importDxf", Args(plan, Dxf(many, Layers)))!;
        var one = Assert.Single(Surfaces(f));
        Assert.Equal("MESHES", one.Name);
        Assert.Equal(DxfImport.MeshesApart + 1, (int)r["surfaces"]!["meshes"]!);
        // Every copy on the same corners: welded into one square's.
        Assert.Equal(4, Body(one).V.Length);
    }

    [Fact]
    public void Surfaces_in_blocks_are_placed_by_their_inserts()
    {
        var f = F();
        var plan = Plan(f);
        var blocks = "0\nBLOCK\n8\n0\n2\nTILE\n70\n0\n10\n0\n20\n0\n30\n0\n" + Face("0", (0, 0, 0), (1, 0, 0), (1, 1, 0), (0, 1, 0)) + "\n0\nENDBLK\n8\n0";
        var insert = "0\nINSERT\n8\nTERRAIN\n2\nTILE\n10\n5\n20\n0\n30\n0\n41\n2\n42\n2\n50\n90";
        var dxf = string.Join("\n", new[]
        {
            "0", "SECTION", "2", "HEADER", "9", "$INSUNITS", "70", "6", "0", "ENDSEC",
            "0", "SECTION", "2", "TABLES", Layers, "0", "ENDSEC",
            "0", "SECTION", "2", "BLOCKS", blocks, "0", "ENDSEC",
            "0", "SECTION", "2", "ENTITIES", insert, "0", "ENDSEC", "0", "EOF",
        });
        f.Run("drafting.importDxf", Args(plan, dxf));
        var e = Assert.Single(Surfaces(f));
        // On the insert's layer (the block's entity is on 0), scaled 2 and turned 90° at (5, 0).
        Assert.Equal("TERRAIN", e.Name);
        var (v, _, color) = Body(e);
        Assert.Equal("#00ff00", color);
        Assert.Contains(v, p => (p - new Vec3(5, 2, 0)).Length < 1e-9);
        Assert.Contains(v, p => (p - new Vec3(3, 2, 0)).Length < 1e-9);
    }

    /// <summary>A drawing of blocks (each a name, its base point and its entities) and the entities of model space.</summary>
    internal static string WithBlocks(IEnumerable<(string Name, (double X, double Y, double Z) Base, string Entities)> blocks, string entities) => string.Join("\n", new[]
    {
        "0", "SECTION", "2", "HEADER", "9", "$INSUNITS", "70", "6", "0", "ENDSEC",
        "0", "SECTION", "2", "TABLES", Layers, "0", "ENDSEC",
        "0", "SECTION", "2", "BLOCKS",
        string.Join("\n", blocks.Select(b => $"0\nBLOCK\n8\n0\n2\n{b.Name}\n70\n0\n10\n{N(b.Base.X)}\n20\n{N(b.Base.Y)}\n30\n{N(b.Base.Z)}\n{b.Entities}\n0\nENDBLK\n8\n0")),
        "0", "ENDSEC",
        "0", "SECTION", "2", "ENTITIES", entities, "0", "ENDSEC", "0", "EOF",
    });

    /// <summary>An INSERT of a block on a layer at a point, with its scales (41, 42, 43), turn and, when given, its extrusion's z (230).</summary>
    internal static string Insert(string block, string layer, (double X, double Y, double Z) at, double sx = 1, double sy = 1, double sz = 1, double rot = 0, double? extrusionZ = null) =>
        $"0\nINSERT\n8\n{layer}\n2\n{block}\n10\n{N(at.X)}\n20\n{N(at.Y)}\n30\n{N(at.Z)}\n41\n{N(sx)}\n42\n{N(sy)}\n43\n{N(sz)}\n50\n{N(rot)}"
        + (extrusionZ is { } ez ? $"\n210\n0\n220\n0\n230\n{N(ez)}" : "");

    static Vec3 Up((Vec3[] V, (int A, int B, int C)[] T, string Color) body)
    {
        var (v, t, _) = body;
        return Vec3.Cross(v[t[0].B] - v[t[0].A], v[t[0].C] - v[t[0].A]);
    }

    [Fact]
    public void Surfaces_in_blocks_stand_at_the_inserts_height_and_follow_its_z_scale()
    {
        // The block's base at z 1, its face (looking up) at z 2: one above the base.
        var tile = ("TILE", (0.0, 0.0, 1.0), Face("0", (0, 0, 2), (1, 0, 2), (1, 1, 2), (0, 1, 2)));
        (Vec3[] V, (int A, int B, int C)[] T, string Color) Imported(string insert)
        {
            var f = F();
            f.Run("drafting.importDxf", Args(Plan(f), WithBlocks([tile], insert)));
            return Body(Assert.Single(Surfaces(f)));
        }
        // At z 10, stretched 3 times in z: 10 + 3 × (2 − 1).
        var up = Imported(Insert("TILE", "TERRAIN", (0, 0, 10), sz: 3));
        Assert.All(up.V, p => Assert.Equal(13, p.Z, 9));
        Assert.True(Up(up).Z > 0);
        // A negative z scale mirrors it in height: 10 − 2 × 1, and the face turned over looks down.
        var down = Imported(Insert("TILE", "TERRAIN", (0, 0, 10), sz: -2));
        Assert.All(down.V, p => Assert.Equal(8, p.Z, 9));
        Assert.True(Up(down).Z < 0);
        // Mirrored in plan and in height: a half turn about y, no mirror; the face, its winding kept, looks down.
        var both = Imported(Insert("TILE", "TERRAIN", (0, 0, 10), sx: -1, sz: -1));
        Assert.All(both.V, p => Assert.Equal(9, p.Z, 9));
        Assert.True(Up(both).Z < 0);
        // No 43: a z scale of 1; the insert's height still applies.
        var plain = Imported("0\nINSERT\n8\nTERRAIN\n2\nTILE\n10\n0\n20\n0\n30\n4");
        Assert.All(plain.V, p => Assert.Equal(5, p.Z, 9));
        // In millimetres: the heights in the same unit (4 m + 3 × 1 m).
        var g = F();
        var mm = WithBlocks([("TILE", (0.0, 0.0, 1000.0), Face("0", (0, 0, 2000), (1000, 0, 2000), (1000, 1000, 2000)))], Insert("TILE", "TERRAIN", (0, 0, 4000), sz: 3)).Replace("$INSUNITS\n70\n6", "$INSUNITS\n70\n4");
        g.Run("drafting.importDxf", Args(Plan(g), mm));
        Assert.All(Body(Assert.Single(Surfaces(g))).V, p => Assert.Equal(7, p.Z, 9));
    }

    [Fact]
    public void Nested_inserts_add_their_heights_and_multiply_their_z_scales()
    {
        // OUTER holds INNER at z 2 scaled 2 in z; OUTER is inserted at z 10 scaled 3: 10 + 3 × (2 + 2 × 1) = 22.
        var inner = ("INNER", (0.0, 0.0, 0.0), Face("0", (0, 0, 1), (1, 0, 1), (0, 1, 1)));
        var outer = ("OUTER", (0.0, 0.0, 0.0), Insert("INNER", "0", (0, 0, 2), sz: 2));
        var f = F();
        f.Run("drafting.importDxf", Args(Plan(f), WithBlocks([inner, outer], Insert("OUTER", "TERRAIN", (0, 0, 10), sz: 3))));
        Assert.All(Body(Assert.Single(Surfaces(f))).V, p => Assert.Equal(22, p.Z, 9));
    }

    [Fact]
    public void An_insert_extruded_along_minus_z_is_mirrored_in_x_and_in_height_as_its_plane_is()
    {
        // Its OCS: x and z the other way. At (5, 0, 4) in it: (−5, 0, −4) in the world; the face at z 1 in the block at −5.
        var tile = ("TILE", (0.0, 0.0, 0.0), Face("0", (0, 0, 1), (1, 0, 1), (0, 1, 1)));
        var f = F();
        f.Run("drafting.importDxf", Args(Plan(f), WithBlocks([tile], Insert("TILE", "TERRAIN", (5, 0, 4), extrusionZ: -1))));
        var body = Body(Assert.Single(Surfaces(f)));
        Assert.All(body.V, p => Assert.Equal(-5, p.Z, 9));
        Assert.Contains(body.V, p => (p - new Vec3(-5, 0, -5)).Length < 1e-9);
        Assert.Contains(body.V, p => (p - new Vec3(-6, 0, -5)).Length < 1e-9);
        // x and z both the other way: a half turn about y, so the face that looked up looks down.
        Assert.True(Up(body).Z < 0);
        // The reader: the insert's world height and z scale, its OCS's negated.
        var ins = Assert.IsType<DxfInsert>(Assert.Single(DxfReader.Read(Insert("TILE", "TERRAIN", (5, 0, 4), sz: 2, extrusionZ: -1).Replace("0\nINSERT", "0\nSECTION\n2\nENTITIES\n0\nINSERT") + "\n0\nENDSEC\n0\nEOF").Entities));
        Assert.Equal((-4.0, -2.0, -5.0), (ins.WorldZ, ins.Sz, ins.At.X));
        Assert.Equal(4.0, ins.Z);
    }

    [Fact]
    public void The_import_is_one_undo_step_and_the_reference_moves_like_any()
    {
        var f = F();
        var plan = Plan(f);
        f.Run("drafting.importDxf", Args(plan, Dxf(string.Join("\n", Face("TERRAIN", (0, 0, 0), (1, 0, 0), (0, 1, 0)), Cube()), Layers)));
        Assert.Equal(2, Surfaces(f).Count);
        f.Session.Undo();
        Assert.Empty(Surfaces(f));
        f.Session.Redo();
        var terrain = Surfaces(f).Single(e => e.Name == "TERRAIN");
        f.Run("element.transform", new JsonObject { ["ids"] = new JsonArray(terrain.Id), ["op"] = "move", ["by"] = new JsonArray(3, 0) });
        var g = f.Session.Geometry(terrain.Id)!;
        Assert.Equal(3.0, g.Parts.Min(p => Measure.Bounds(p.Solid)!.Value.Min.X), 6);
    }

    [Fact]
    public void Saved_and_opened_again_the_surfaces_are_still_there()
    {
        var f = F();
        var d = new EngineDispatcher(f.Session, PackageFiles.Create());
        var plan = Plan(f);
        f.Run("drafting.importDxf", Args(plan, Dxf(string.Join("\n", Face("TERRAIN", (0, 0, 0), (1, 0, 0), (0, 1, 1)), Polyface, Cube()), Layers)));
        var before = Surfaces(f);
        var dir = Directory.CreateTempSubdirectory("lapin-dxf-surfaces");
        var path = Path.Combine(dir.FullName, "site.lapin");
        Call(d, "project.save", new JsonObject { ["path"] = path });
        var g = F();
        Call(new EngineDispatcher(g.Session, PackageFiles.Create()), "project.open", new JsonObject { ["path"] = path });
        var after = Surfaces(g);
        Assert.Equal(before.Select(e => e.Id), after.Select(e => e.Id));
        foreach (var (x, y) in before.Zip(after))
        {
            Assert.True(ModelCompare.Same(x, y), $"{x.Name} changed");
            Assert.Equal(f.Session.Geometry(x.Id)!.Parts.Sum(p => p.FaceCount), g.Session.Geometry(y.Id)!.Parts.Sum(p => p.FaceCount));
            Assert.Equal(Spatial.StoreyOf(f.Model, x.Id)!.Id, Spatial.StoreyOf(g.Model, y.Id)!.Id);
        }
    }

    static void Call(EngineDispatcher d, string method, JsonObject p)
    {
        var (reply, _) = d.Handle(new JsonObject { ["id"] = 1, ["method"] = method, ["params"] = p }.ToJsonString());
        Assert.DoesNotContain("\"error\"", Encoding.UTF8.GetString(reply));
    }

    [Fact]
    public void A_drawing_with_no_surfaces_imports_the_same_with_the_setting_on_or_off()
    {
        var dxf = Dxf(string.Join("\n",
            "0\nLINE\n8\nWALLS\n10\n0\n20\n0\n11\n5\n21\n0",
            "0\nLWPOLYLINE\n8\nWALLS\n90\n3\n70\n1\n10\n0\n20\n0\n10\n2\n20\n0\n10\n2\n20\n2",
            "0\nCIRCLE\n8\nWALLS\n10\n1\n20\n1\n40\n0.3",
            "0\nTEXT\n8\nTEXT\n10\n1\n20\n1\n40\n0.25\n1\nRoom"), units: 6);
        string Dump(bool surfaces)
        {
            using var _ = Fixture.Seeded(11);
            var f = F();
            var plan = Plan(f);
            var r = (JsonObject)f.Run("drafting.importDxf", Args(plan, dxf, a => a["surfaces"] = surfaces))!;
            Assert.Equal(0, (int)r["surfaces"]!["elements"]!);
            return string.Join("\n", f.Model.Entities.Where(e => e.Class != IfcClass.Project).Select(e => $"{e.Id} {e.Class} {e.Name} {e.Attrs.ToJsonString()}"));
        }
        Assert.Equal(Dump(true), Dump(false));
    }

    /// <summary>
    /// A terrain of 200,000 triangles (a 3DFACE each, a grid of 100,000 cells): read, welded and made into one reference.
    /// Measured with <c>LAPIN_DXF_PERF=1</c> (it takes a few seconds); otherwise a grid of 20,000 faces, held to a looser time.
    /// </summary>
    [Fact]
    public void A_big_terrain_of_3d_faces_imports_in_seconds()
    {
        var big = Environment.GetEnvironmentVariable("LAPIN_DXF_PERF") == "1";
        var (cols, rows) = big ? (400, 250) : (100, 100);
        var sb = new StringBuilder();
        double Z(int i, int k) => Math.Sin(i * 0.05) + Math.Cos(k * 0.07);
        for (var i = 0; i < cols; i++)
            for (var k = 0; k < rows; k++)
            {
                sb.Append(Face("TERRAIN", (i, k, Z(i, k)), (i + 1, k, Z(i + 1, k)), (i + 1, k + 1, Z(i + 1, k + 1)))).Append('\n');
                sb.Append(Face("TERRAIN", (i, k, Z(i, k)), (i + 1, k + 1, Z(i + 1, k + 1)), (i, k + 1, Z(i, k + 1)))).Append('\n');
            }
        var text = Dxf(sb.ToString().TrimEnd('\n'), Layers);
        var f = F();
        var plan = Plan(f);
        var bytes = Encoding.UTF8.GetBytes(text);
        var clock = Stopwatch.StartNew();
        var info = (JsonObject)f.Session.Query("drafting.dxfInfo", new JsonObject { ["viewId"] = plan, ["name"] = "terrain.dxf", ["data"] = Convert.ToBase64String(bytes) })!;
        var infoMs = clock.ElapsedMilliseconds;
        clock.Restart();
        var r = (JsonObject)f.Run("drafting.importDxf", new JsonObject { ["viewId"] = plan, ["name"] = "terrain.dxf", ["data"] = Convert.ToBase64String(bytes) })!;
        var importMs = clock.ElapsedMilliseconds;
        output.WriteLine($"{2 * cols * rows} faces, {bytes.Length / 1e6:0.0} MB: info {infoMs} ms, import {importMs} ms");
        Assert.Equal(2 * cols * rows, (int)info["counts"]!["faces3d"]!);
        Assert.Equal(2 * cols * rows, (int)r["surfaces"]!["faces"]!);
        var e = Assert.Single(Surfaces(f));
        var (v, t, _) = Body(e);
        Assert.Equal((cols + 1) * (rows + 1), v.Length);
        Assert.Equal(2 * cols * rows, t.Length);
        Assert.True(importMs < (big ? 60_000 : 30_000), $"import took {importMs} ms");
    }
}
