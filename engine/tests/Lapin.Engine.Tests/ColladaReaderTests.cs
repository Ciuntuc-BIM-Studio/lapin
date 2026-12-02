using System.Globalization;
using System.IO.Compression;
using System.Text;
using System.Text.Json.Nodes;
using Lapin.Geometry;
using Lapin.Mesh;
using Lapin.Model;
using Lapin.Platform;

namespace Lapin.Engine.Tests;

/// <summary>
/// COLLADA import (docs/plan-collada-import.md): the reader's geometry primitives, the node transforms, instancing, units and up
/// axes, colours and transparency, a round trip with <see cref="ColladaWriter"/>, and what a file from outside may not do (broken
/// counts and indices, a DTD, a cycle of instances, a .zae leaving its archive). The numbers in the comments are worked by hand.
/// </summary>
public sealed class ColladaReaderTests
{
    const string Ns = "http://www.collada.org/2005/11/COLLADASchema";
    static string N(double v) => v.ToString("R", CultureInfo.InvariantCulture);

    // A unit cube's corners and its twelve triangles, outward (as MeshImportTests'); volume 1.
    static readonly double[][] Corners = [[0, 0, 0], [1, 0, 0], [1, 1, 0], [0, 1, 0], [0, 0, 1], [1, 0, 1], [1, 1, 1], [0, 1, 1]];
    static readonly int[][] Tris = [[0, 2, 1], [0, 3, 2], [4, 5, 6], [4, 6, 7], [0, 1, 5], [0, 5, 4], [1, 2, 6], [1, 6, 5], [2, 3, 7], [2, 7, 6], [3, 0, 4], [3, 4, 7]];

    static string Doc(string body, string up = "Z_UP", double meter = 1) =>
        $"<?xml version=\"1.0\" encoding=\"utf-8\"?><COLLADA xmlns=\"{Ns}\" version=\"1.4.1\"><asset><unit name=\"u\" meter=\"{N(meter)}\"/><up_axis>{up}</up_axis></asset>{body}</COLLADA>";

    static string Source(string id, IReadOnlyList<double[]> points, string? count = null, int stride = 3) =>
        $"<source id=\"{id}\"><float_array id=\"{id}-a\" count=\"{count ?? (points.Count * 3).ToString(CultureInfo.InvariantCulture)}\">{string.Join(' ', points.SelectMany(p => p).Select(N))}</float_array>" +
        $"<technique_common><accessor source=\"#{id}-a\" count=\"{points.Count}\" stride=\"{stride}\"><param name=\"X\" type=\"float\"/><param name=\"Y\" type=\"float\"/><param name=\"Z\" type=\"float\"/></accessor></technique_common></source>";

    static IReadOnlyList<double[]> Box(double sx, double sy, double sz) => Corners.Select(c => new[] { c[0] * sx, c[1] * sy, c[2] * sz }).ToList();

    /// <summary>A box as one geometry of <c>triangles</c> (positions through <c>vertices</c>).</summary>
    static string CubeGeometry(string id, double sx = 1, double sy = 1, double sz = 1, string material = "mat", string? count = null, string? p = null, string? sourceCount = null, int stride = 3) =>
        $"<geometry id=\"{id}\" name=\"{id}\"><mesh>{Source(id + "-pos", Box(sx, sy, sz), sourceCount, stride)}<vertices id=\"{id}-v\"><input semantic=\"POSITION\" source=\"#{id}-pos\"/></vertices>" +
        $"<triangles material=\"{material}\" count=\"{count ?? "12"}\"><input semantic=\"VERTEX\" source=\"#{id}-v\" offset=\"0\"/><p>{p ?? string.Join(' ', Tris.SelectMany(t => t))}</p></triangles></mesh></geometry>";

    static string Geometries(params string[] g) => $"<library_geometries>{string.Join("", g)}</library_geometries>";
    static string Scene(string nodes) => $"<library_visual_scenes><visual_scene id=\"vs\">{nodes}</visual_scene></library_visual_scenes><scene><instance_visual_scene url=\"#vs\"/></scene>";
    static string Inst(string geometry, string bind = "") =>
        $"<instance_geometry url=\"#{geometry}\">{(bind.Length > 0 ? $"<bind_material><technique_common>{bind}</technique_common></bind_material>" : "")}</instance_geometry>";

    static ColladaFile Read(string xml, List<string>? notes = null) => ColladaReader.Read(Encoding.UTF8.GetBytes(xml), "t.dae", notes ?? []);

    static double SignedVolume(MeshPiece p) => p.Triangles.Sum(t => Vec3.Dot(p.Vertices[t.A], Vec3.Cross(p.Vertices[t.B], p.Vertices[t.C]))) / 6;
    /// <summary>The area the triangles turn about +z (their normals' z, halved): a flat mesh's area when every one faces up.</summary>
    static double AreaUp(MeshPiece p) => p.Triangles.Sum(t => Vec3.Cross(p.Vertices[t.B] - p.Vertices[t.A], p.Vertices[t.C] - p.Vertices[t.A]).Z) / 2;
    static (Vec3 Min, Vec3 Max) Bounds(MeshPiece p) => (
        new Vec3(p.Vertices.Min(v => v.X), p.Vertices.Min(v => v.Y), p.Vertices.Min(v => v.Z)),
        new Vec3(p.Vertices.Max(v => v.X), p.Vertices.Max(v => v.Y), p.Vertices.Max(v => v.Z)));

    static void Near(Vec3 expected, Vec3 actual)
    {
        Assert.Equal(expected.X, actual.X, 9);
        Assert.Equal(expected.Y, actual.Y, 9);
        Assert.Equal(expected.Z, actual.Z, 9);
    }

    // ------------------------------------------------------------ geometry

    [Fact]
    public void A_cube_of_triangles_comes_in_as_one_closed_piece_named_after_its_node()
    {
        var r = Read(Doc(Geometries(CubeGeometry("cube")) + Scene($"<node id=\"n\" name=\"Box\">{Inst("cube")}</node>")));
        var p = Assert.Single(r.Pieces);
        Assert.Equal("Box", p.Name);
        Assert.Equal(8, p.Vertices.Count);
        Assert.Equal(12, p.Triangles.Count);
        // The unit cube, wound outward: +1.
        Assert.Equal(1, SignedVolume(p), 9);
        Assert.Equal("#c9ced6", p.Color);
        Assert.Equal((1.0, "z"), (r.Meter, r.Up));
    }

    [Fact]
    public void A_cube_of_quads_in_a_polylist_with_normals_interleaved()
    {
        // The six faces as quads (outward): bottom 0 3 2 1, top 4 5 6 7, front 0 1 5 4, right 1 2 6 5, back 2 3 7 6, left 3 0 4 7.
        int[][] quads = [[0, 3, 2, 1], [4, 5, 6, 7], [0, 1, 5, 4], [1, 2, 6, 5], [2, 3, 7, 6], [3, 0, 4, 7]];
        double[][] normals = [[0, 0, -1], [0, 0, 1], [0, -1, 0], [1, 0, 0], [0, 1, 0], [-1, 0, 0]];
        // Each corner: its position (offset 0), then its face's normal (offset 1): 6 × 4 × 2 = 48 indices.
        var p = string.Join(' ', quads.SelectMany((q, f) => q.SelectMany(v => new[] { v, f })));
        var geometry = $"<geometry id=\"g\"><mesh>{Source("g-pos", Corners)}{Source("g-n", normals)}<vertices id=\"g-v\"><input semantic=\"POSITION\" source=\"#g-pos\"/></vertices>" +
            $"<polylist count=\"6\"><input semantic=\"VERTEX\" source=\"#g-v\" offset=\"0\"/><input semantic=\"NORMAL\" source=\"#g-n\" offset=\"1\"/><vcount>4 4 4 4 4 4</vcount><p>{p}</p></polylist></mesh></geometry>";
        var r = Read(Doc(Geometries(geometry) + Scene($"<node name=\"Q\">{Inst("g")}</node>")));
        var piece = Assert.Single(r.Pieces);
        // Each convex quad fanned into 2: 12 triangles, the same volume 1.
        Assert.Equal(12, piece.Triangles.Count);
        Assert.Equal(8, piece.Vertices.Count);
        Assert.Equal(1, SignedVolume(piece), 9);
    }

    [Fact]
    public void Polygons_concave_and_with_a_hole_are_triangulated_whole()
    {
        // An L (concave): (0,0) (2,0) (2,1) (1,1) (1,2) (0,2), area 2×2 − 1 = 3. A 4 × 4 square at x 10 with a 2 × 2 hole: 16 − 4 = 12.
        double[][] pts = [[0, 0, 0], [2, 0, 0], [2, 1, 0], [1, 1, 0], [1, 2, 0], [0, 2, 0],
            [10, 0, 0], [14, 0, 0], [14, 4, 0], [10, 4, 0], [11, 1, 0], [11, 3, 0], [13, 3, 0], [13, 1, 0]];
        var geometry = $"<geometry id=\"g\"><mesh>{Source("g-pos", pts)}<vertices id=\"g-v\"><input semantic=\"POSITION\" source=\"#g-pos\"/></vertices>" +
            "<polygons count=\"2\"><input semantic=\"VERTEX\" source=\"#g-v\" offset=\"0\"/><p>0 1 2 3 4 5</p><ph><p>6 7 8 9</p><h>10 11 12 13</h></ph></polygons></mesh></geometry>";
        var notes = new List<string>();
        var piece = Assert.Single(Read(Doc(Geometries(geometry) + Scene($"<node name=\"F\">{Inst("g")}</node>")), notes).Pieces);
        // Every triangle faces up (+z): their area adds up to 3 + 12 = 15, none folded back.
        Assert.Equal(15, AreaUp(piece), 9);
        Assert.All(piece.Triangles, t => Assert.True(Vec3.Cross(piece.Vertices[t.B] - piece.Vertices[t.A], piece.Vertices[t.C] - piece.Vertices[t.A]).Z > 0));
        // L: 6 corners → 4 triangles; the square with its hole: 8 corners and 2 loops → 8 triangles.
        Assert.Equal(12, piece.Triangles.Count);
    }

    [Fact]
    public void Trifans_and_tristrips_wind_every_triangle_alike()
    {
        // A strip up a 1 wide ladder: 0 (0,0) 1 (1,0) 2 (0,1) 3 (1,1) 4 (0,2) 5 (1,2) → (0 1 2) (2 1 3) (2 3 4) (4 3 5), area 2, all +z.
        // A fan over the unit square 0 1 3 2 → (0 1 3) (0 3 2), area 1, +z.
        double[][] pts = [[0, 0, 0], [1, 0, 0], [0, 1, 0], [1, 1, 0], [0, 2, 0], [1, 2, 0]];
        var geometry = $"<geometry id=\"g\"><mesh>{Source("g-pos", pts)}<vertices id=\"g-v\"><input semantic=\"POSITION\" source=\"#g-pos\"/></vertices>" +
            "<tristrips count=\"1\"><input semantic=\"VERTEX\" source=\"#g-v\" offset=\"0\"/><p>0 1 2 3 4 5</p></tristrips>" +
            "<trifans count=\"1\"><input semantic=\"VERTEX\" source=\"#g-v\" offset=\"0\"/><p>0 1 3 2</p></trifans></mesh></geometry>";
        var piece = Assert.Single(Read(Doc(Geometries(geometry) + Scene($"<node name=\"S\">{Inst("g")}</node>"))).Pieces);
        Assert.Equal(6, piece.Triangles.Count);
        Assert.Equal(3, AreaUp(piece), 9);
        Assert.All(piece.Triangles, t => Assert.True(Vec3.Cross(piece.Vertices[t.B] - piece.Vertices[t.A], piece.Vertices[t.C] - piece.Vertices[t.A]).Z > 0));
    }

    // ------------------------------------------------------------ the scene

    [Fact]
    public void Translate_rotate_and_scale_are_multiplied_down_the_hierarchy_in_file_order()
    {
        // Parent: translate (10, 0, 0). Child: rotate 90° about z, then scale 2. A corner p: 10 + Rz(90°)(2p).
        // The cube [0,1]³ scaled: [0,2]³; turned (x, y) → (−y, x): x ∈ [−2, 0], y ∈ [0, 2]; moved: x ∈ [8, 10], y ∈ [0, 2], z ∈ [0, 2].
        var nodes = $"<node name=\"Parent\"><translate>10 0 0</translate><node name=\"Child\"><rotate>0 0 1 90</rotate><scale>2 2 2</scale>{Inst("cube")}</node></node>";
        var p = Assert.Single(Read(Doc(Geometries(CubeGeometry("cube")) + Scene(nodes))).Pieces);
        Assert.Equal("Child", p.Name);
        var (min, max) = Bounds(p);
        Near(new Vec3(8, 0, 0), min);
        Near(new Vec3(10, 2, 2), max);
        // Volume 2³ = 8, still outward (a turn and a positive scale do not mirror).
        Assert.Equal(8, SignedVolume(p), 9);
    }

    [Fact]
    public void A_matrix_places_the_node_and_a_mirroring_one_is_wound_back()
    {
        // Row-major as COLLADA writes it: the last column is the move (5, 6, 7).
        var moved = $"<node name=\"M\"><matrix>1 0 0 5 0 1 0 6 0 0 1 7 0 0 0 1</matrix>{Inst("cube")}</node>";
        // x → −x: the cube lies on x ∈ [−1, 0], and its triangles are wound back so it stays outward (+1, not −1).
        var mirrored = $"<node name=\"W\"><matrix>-1 0 0 0 0 1 0 0 0 0 1 0 0 0 0 1</matrix>{Inst("cube")}</node>";
        var r = Read(Doc(Geometries(CubeGeometry("cube")) + Scene(moved + mirrored)));
        Assert.Equal(2, r.Pieces.Count);
        Near(new Vec3(5, 6, 7), Bounds(r.Pieces[0]).Min);
        Near(new Vec3(-1, 0, 0), Bounds(r.Pieces[1]).Min);
        Assert.Equal(1, SignedVolume(r.Pieces[1]), 9);
    }

    [Fact]
    public void One_geometry_instanced_twice_gives_two_pieces()
    {
        var nodes = $"<node name=\"A\">{Inst("cube")}</node><node name=\"B\"><translate>3 0 0</translate>{Inst("cube")}</node>";
        var r = Read(Doc(Geometries(CubeGeometry("cube")) + Scene(nodes)));
        Assert.Equal(["A", "B"], r.Pieces.Select(p => p.Name));
        Assert.Equal(24, r.Pieces.Sum(p => p.Triangles.Count));
        Assert.Equal(3, Bounds(r.Pieces[1]).Min.X, 9);
    }

    [Fact]
    public void Instance_node_places_a_library_node_where_it_is_named()
    {
        var library = $"<library_nodes><node id=\"chair\" name=\"Chair\"><scale>0.5 0.5 1</scale>{Inst("cube")}</node></library_nodes>";
        // The chair (0.5 × 0.5 × 1) at (0, 0, 2) and at (5, 0, 0).
        var nodes = "<node name=\"Up\"><translate>0 0 2</translate><instance_node url=\"#chair\"/></node><node name=\"Aside\"><translate>5 0 0</translate><instance_node url=\"#chair\"/></node>";
        var r = Read(Doc(Geometries(CubeGeometry("cube")) + library + Scene(nodes)));
        Assert.Equal(["Chair", "Chair"], r.Pieces.Select(p => p.Name));
        Near(new Vec3(0, 0, 2), Bounds(r.Pieces[0]).Min);
        Near(new Vec3(0.5, 0.5, 3), Bounds(r.Pieces[0]).Max);
        Near(new Vec3(5, 0, 0), Bounds(r.Pieces[1]).Min);
        Assert.Equal(0.25, SignedVolume(r.Pieces[1]), 9);
    }

    [Fact]
    public void A_file_without_a_visual_scene_places_its_geometries_as_they_are()
    {
        var r = Read(Doc(Geometries(CubeGeometry("cube"), CubeGeometry("tall", 1, 1, 3))));
        Assert.Equal(["cube", "tall"], r.Pieces.Select(p => p.Name));
        Assert.Equal(3, SignedVolume(r.Pieces[1]), 9);
    }

    [Fact]
    public void Lookat_and_skew_are_read()
    {
        // lookat: eye (0,0,0) towards (0,−1,0), up z: the object's −Z looks along −y, its +Y is z, its X is f × up = (−y) × z = −x.
        // A corner (1, 0, 0) → −x: (−1, 0, 0); (0, 1, 0) → z; (0, 0, 1) → +y. The unit cube: x ∈ [−1, 0], y ∈ [0, 1], z ∈ [0, 1].
        var look = $"<node name=\"L\"><lookat>0 0 0 0 -1 0 0 0 1</lookat>{Inst("cube")}</node>";
        // skew 45° turning x towards y: (x, y, z) → (x, y + x, z): the cube's corner (1, 1, 1) at (1, 2, 1), its volume kept.
        var skew = $"<node name=\"K\"><skew>45 1 0 0 0 1 0</skew>{Inst("cube")}</node>";
        var r = Read(Doc(Geometries(CubeGeometry("cube")) + Scene(look + skew)));
        Near(new Vec3(-1, 0, 0), Bounds(r.Pieces[0]).Min);
        Near(new Vec3(0, 1, 1), Bounds(r.Pieces[0]).Max);
        Near(new Vec3(1, 2, 1), Bounds(r.Pieces[1]).Max);
        Assert.Equal(1, SignedVolume(r.Pieces[1]), 9);
    }

    // ------------------------------------------------------------ units and up, end to end

    static List<string> Imported(Fixture f, string name) => f.Model.Entities.Where(e => e.Str("source") == name).Select(e => e.Id).ToList();

    [Fact]
    public void Centimetres_and_the_up_axis_come_from_the_file_unless_up_is_given()
    {
        var f = new Fixture();
        // A box 100 × 200 × 300 in the file's units (cm: 0.01 m) → 1 × 2 × 3 m.
        var body = Geometries(CubeGeometry("box", 100, 200, 300)) + Scene($"<node name=\"Box\">{Inst("box")}</node>");
        (Vec3 Min, Vec3 Max) Import(string up, string file, JsonObject? options = null)
        {
            var r = MeshImport.Run(f.Session, Encoding.UTF8.GetBytes(Doc(body, up, 0.01)), file, options ?? new JsonObject(), null, out _);
            Assert.Equal((1, 12), (r.Elements, r.Triangles));
            return f.Bounds(Imported(f, file).Single());
        }
        // Z up: as it is, x 1, y 2, z 3.
        var z = Import("Z_UP", "z.dae");
        Near(new Vec3(0, 0, 0), z.Min); Near(new Vec3(1, 2, 3), z.Max);
        // Y up: (x, y, z) → (x, −z, y): x ∈ [0, 1], y ∈ [−3, 0], z ∈ [0, 2].
        var y = Import("Y_UP", "y.dae");
        Near(new Vec3(0, -3, 0), y.Min); Near(new Vec3(1, 0, 2), y.Max);
        // X up: (x, y, z) → (−y, −z, x): x ∈ [−2, 0], y ∈ [−3, 0], z ∈ [0, 1].
        var x = Import("X_UP", "x.dae");
        Near(new Vec3(-2, -3, 0), x.Min); Near(new Vec3(0, 0, 1), x.Max);
        // An up given wins over the file's; a scale given multiplies the file's unit (2 × 0.01).
        var told = Import("Y_UP", "told.dae", new JsonObject { ["up"] = "z", ["scale"] = 2 });
        Near(new Vec3(2, 4, 6), told.Max);
    }

    // ------------------------------------------------------------ materials

    static string Effect(string id, string shading, string inner) =>
        $"<effect id=\"{id}-fx\"><profile_COMMON><technique sid=\"common\"><{shading}>{inner}</{shading}></technique></profile_COMMON></effect>";
    static string Material(string id, string name) => $"<material id=\"{id}\" name=\"{name}\"><instance_effect url=\"#{id}-fx\"/></material>";

    [Fact]
    public void Colours_come_from_the_bound_effect_and_transparency_by_its_opaque_mode()
    {
        var effects = "<library_effects>" +
            Effect("red", "phong", "<diffuse><color>1 0 0 1</color></diffuse>") +
            // A_ONE: opacity = the transparent colour's alpha × transparency = 0.25 × 1.
            Effect("glass", "lambert", "<diffuse><color>0 0.5 1 1</color></diffuse><transparent opaque=\"A_ONE\"><color>1 1 1 0.25</color></transparent><transparency><float>1</float></transparency>") +
            // RGB_ZERO: opacity = 1 − luminance(0.5, 0.5, 0.5) × 0.8 = 1 − 0.5 × 0.8 = 0.6.
            Effect("tint", "blinn", "<diffuse><color>0 1 0 1</color></diffuse><transparent opaque=\"RGB_ZERO\"><color>0.5 0.5 0.5 1</color></transparent><transparency><float>0.8</float></transparency>") +
            // constant: its emission.
            Effect("lamp", "constant", "<emission><color>1 1 0 1</color></emission>") +
            Effect("wood", "phong", "<diffuse><texture texture=\"img\" texcoord=\"UV\"/></diffuse>") +
            "</library_effects>";
        var materials = "<library_materials>" + Material("red", "Red") + Material("glass", "Blue glass") + Material("tint", "Tint") + Material("lamp", "Lamp") + Material("wood", "Wood") + "</library_materials>";
        // One triangle a material, by the symbols s0…s4 that bind_material maps to the materials.
        var tris = string.Join("", Enumerable.Range(0, 5).Select(i =>
            $"<triangles material=\"s{i}\" count=\"1\"><input semantic=\"VERTEX\" source=\"#g-v\" offset=\"0\"/><p>{i} {i + 1} {i + 6}</p></triangles>"));
        var pts = Enumerable.Range(0, 12).Select(i => new double[] { i % 6, i / 6, 0 }).ToList();
        var geometry = $"<geometry id=\"g\"><mesh>{Source("g-pos", pts)}<vertices id=\"g-v\"><input semantic=\"POSITION\" source=\"#g-pos\"/></vertices>{tris}</mesh></geometry>";
        var bind = string.Join("", new[] { "red", "glass", "tint", "lamp", "wood" }.Select((m, i) => $"<instance_material symbol=\"s{i}\" target=\"#{m}\"/>"));
        var xml = Doc(effects + materials + Geometries(geometry) + Scene($"<node name=\"Lamp post\">{Inst("g", bind)}</node>"));
        var notes = new List<string>();
        var r = Read(xml, notes);
        Assert.Equal(["Red", "Blue glass", "Tint", "Lamp", "Wood"], r.Pieces.Select(p => p.Material));
        // 0.5 × 255 = 127.5 → 128 = 0x80.
        Assert.Equal(["#ff0000", "#0080ff", "#00ff00", "#ffff00", "#c9ced6"], r.Pieces.Select(p => p.Color));
        // One node of several materials: the parts of one element, named after the node.
        Assert.All(r.Pieces, p => Assert.Equal("Lamp post", p.Element));
        Assert.Equal(0.25, r.Opacity[r.Pieces[1]], 9);
        Assert.Equal(0.6, r.Opacity[r.Pieces[2]], 9);
        Assert.Equal(2, r.Opacity.Count);
        Assert.Contains(notes, n => n.Contains("1 material(s) had a texture"));

        // Imported: one element; the glass a project material with its transparency (1 − 0.25), the opaque ones none.
        var f = new Fixture();
        var res = MeshImport.Run(f.Session, Encoding.UTF8.GetBytes(xml), "lamp.dae", new JsonObject(), null, out _);
        Assert.Equal((1, 5), (res.Elements, res.Triangles));
        Assert.Equal(0.75, Json.Number(Materials.Find(f.Model, "Blue glass")!.Attrs["transparency"])!.Value, 9);
        Assert.Equal(0.4, Json.Number(Materials.Find(f.Model, "Tint")!.Attrs["transparency"])!.Value, 9);
        Assert.Null(Materials.Find(f.Model, "Red"));
        Assert.Equal("Lamp post", f.Model.Get(Imported(f, "lamp.dae").Single())!.Name);
    }

    // ------------------------------------------------------------ round trip

    [Fact]
    public void A_scene_written_by_ColladaWriter_reads_back_with_its_triangles_and_colours()
    {
        // MeshExportTests' project: a layered wall and a plain one on the ground floor, one upstairs; the insulation half see-through.
        var f = new Fixture();
        var upper = (string)f.Run("storey.create", new JsonObject { ["name"] = "First floor" })!["id"]!;
        var type = f.Type("Brick 37", ("Plaster", 0.02, false), ("Brick", 0.25, true), ("Insulation", 0.1, false));
        f.Wall(0, 0, 5, 0, type);
        f.Run("architecture.addWall", new JsonObject { ["storeyId"] = f.Storey, ["x1"] = 0, ["y1"] = 4, ["x2"] = 5, ["y2"] = 4 });
        f.Run("architecture.addWall", new JsonObject { ["storeyId"] = upper, ["x1"] = 0, ["y1"] = 0, ["x2"] = 0, ["y2"] = 4 });
        f.Run("material.update", new JsonObject { ["id"] = Materials.Find(f.Model, "Insulation")!.Id, ["transparency"] = 0.5 });
        var scene = MeshScene.Build(f.Session, new MeshExportOptions(Format: "dae", Edges: true));
        var (bytes, _) = MeshExport.Write(f.Session, new MeshExportOptions(Format: "dae", Edges: true));

        var notes = new List<string>();
        var r = ColladaReader.Read(bytes, "walls.dae", notes);
        Assert.Equal(("z", 1.0), (r.Up, r.Meter));
        Assert.Equal(scene.TriangleCount, r.Pieces.Sum(p => p.Triangles.Count));
        // Every colour the scene's materials had, by material name; the insulation's opacity 0.5 (A_ONE, 1 1 1 0.5 × 1).
        var used = scene.Groups.SelectMany(g => g.Elements).SelectMany(e => e.Parts).Select(p => scene.Materials[p.Material]).Distinct().ToList();
        Assert.Equal(used.Select(m => (m.Name, HexColor.Of(m.R, m.G, m.B))).Order(), r.Pieces.Select(p => (p.Material!, p.Color)).Distinct().Order());
        Assert.All(r.Pieces.Where(p => p.Material == "Insulation"), p => Assert.Equal(0.5, r.Opacity[p], 6));
        Assert.Contains(notes, n => n.Contains("line or point primitive(s) were left out"));

        // Into another project: the three walls, as many triangles, the same volume each.
        var g = new Fixture();
        var res = MeshImport.Run(g.Session, bytes, "walls.dae", new JsonObject(), null, out _);
        Assert.Equal((3, scene.TriangleCount), (res.Elements, res.Triangles));
        static double Vol(Fixture x, string id) => x.Session.Geometry(id)!.Parts.Sum(p => Measure.Volume(p.Solid));
        var before = f.Model.Entities.Where(e => e.Class == IfcClass.Wall).Select(e => Vol(f, e.Id)).Order().ToList();
        var after = Imported(g, "walls.dae").Select(id => Vol(g, id)).Order().ToList();
        Assert.Equal(before.Count, after.Count);
        for (var i = 0; i < before.Count; i++) Assert.Equal(before[i], after[i], 4);
    }

    // ------------------------------------------------------------ files from outside

    static void Refused(string xml, string? why = null)
    {
        var f = new Fixture();
        var ex = Assert.Throws<CommandException>(() => MeshImport.Run(f.Session, Encoding.UTF8.GetBytes(xml), "bad.dae", new JsonObject(), null, out _));
        Assert.Contains("could not be read", ex.Message);
        if (why != null) Assert.Contains(why, ex.Message);
    }

    [Fact]
    public void Broken_files_are_a_message_never_the_engines_failure()
    {
        var scene = Scene($"<node name=\"B\">{Inst("cube")}</node>");
        // The array says 30 numbers and holds 24.
        Refused(Doc(Geometries(CubeGeometry("cube", sourceCount: "30")) + scene), "says it holds 30");
        // 13 triangles said, 12 given.
        Refused(Doc(Geometries(CubeGeometry("cube", count: "13")) + scene), "13 triangles");
        // A corner naming position 8 of 8 (0–7), and one naming −1.
        Refused(Doc(Geometries(CubeGeometry("cube", count: "1", p: "0 1 8")) + scene), "position 8");
        Refused(Doc(Geometries(CubeGeometry("cube", count: "1", p: "0 1 -1")) + scene), "position -1");
        // Stride 0.
        Refused(Doc(Geometries(CubeGeometry("cube", stride: 0)) + scene), "stride 0");
        // Not a number, a number too big for an index, a matrix of 15 numbers.
        Refused(Doc(Geometries(CubeGeometry("cube", count: "1", p: "0 1 x")) + scene));
        Refused(Doc(Geometries(CubeGeometry("cube", count: "1", p: "0 1 99999999999")) + scene));
        Refused(Doc(Geometries(CubeGeometry("cube")) + Scene($"<node name=\"B\"><matrix>1 0 0 0 0 1 0 0 0 0 1 0 0 0 0</matrix>{Inst("cube")}</node>")), "15 numbers");
        // Not XML, not COLLADA, an input naming nothing.
        Refused("<COLLADA><asset>", "not well formed");
        Refused("<?xml version=\"1.0\"?><x/>", "not a COLLADA file");
        Refused(Doc(Geometries(CubeGeometry("cube").Replace("#cube-v", "#nowhere")) + scene), "#nowhere");
        // A file that is well formed but has no triangles in the end.
        var f = new Fixture();
        var ex = Assert.Throws<CommandException>(() => MeshImport.Run(f.Session, Encoding.UTF8.GetBytes(Doc("")), "empty.dae", new JsonObject(), null, out _));
        Assert.Contains("holds no triangles", ex.Message);
    }

    [Fact]
    public void A_DTD_is_refused_so_no_external_entity_is_read_and_none_expands()
    {
        var secret = Path.Combine(Path.GetTempPath(), $"lapin-xxe-{Guid.NewGuid():N}.txt");
        File.WriteAllText(secret, "SECRET");
        try
        {
            var xxe = $"<?xml version=\"1.0\"?><!DOCTYPE COLLADA [<!ENTITY x SYSTEM \"file://{secret}\">]><COLLADA xmlns=\"{Ns}\"><asset><up_axis>&x;</up_axis></asset></COLLADA>";
            var ex = Assert.Throws<FormatException>(() => Read(xxe));
            Assert.Contains("DTD", ex.Message);
            Assert.DoesNotContain("SECRET", ex.Message);
            Refused(xxe, "DTD");
        }
        finally { File.Delete(secret); }
        // A billion laughs: refused before any expansion.
        var laughs = "<?xml version=\"1.0\"?><!DOCTYPE l [<!ENTITY a \"aaaaaaaaaa\"><!ENTITY b \"&a;&a;&a;&a;&a;&a;&a;&a;&a;&a;\"><!ENTITY c \"&b;&b;&b;&b;&b;&b;&b;&b;&b;&b;\">]><COLLADA>&c;</COLLADA>";
        Assert.Contains("DTD", Assert.Throws<FormatException>(() => Read(laughs)).Message);
    }

    [Fact]
    public void Instances_that_lead_back_to_themselves_end_and_deep_chains_are_bounded()
    {
        // a places the cube and instances b; b instances a: a → b → a stops there, the cube placed once.
        var library = $"<library_nodes><node id=\"a\" name=\"A\">{Inst("cube")}<instance_node url=\"#b\"/></node><node id=\"b\" name=\"B\"><instance_node url=\"#a\"/></node>" +
            "<node id=\"self\" name=\"Self\"><instance_node url=\"#self\"/></node></library_nodes>";
        var notes = new List<string>();
        var r = Read(Doc(Geometries(CubeGeometry("cube")) + library + Scene("<node name=\"Root\"><instance_node url=\"#a\"/><instance_node url=\"#self\"/></node>")), notes);
        Assert.Single(r.Pieces);
        Assert.Contains(notes, n => n.Contains("2 node instance(s) leading back to themselves"));

        // 40 levels, each instancing the next twice: 2⁴⁰ nodes (no geometry needed to multiply), refused once it passes the bound rather than walked.
        var chain = new StringBuilder("<library_nodes>");
        for (var i = 0; i < 40; i++) chain.Append($"<node id=\"c{i}\"><instance_node url=\"#c{i + 1}\"/><instance_node url=\"#c{i + 1}\"/></node>");
        chain.Append("<node id=\"c40\"/></library_nodes>");
        Refused(Doc(Geometries(CubeGeometry("cube")) + chain + Scene("<node><instance_node url=\"#c0\"/></node>")), "more than");

        // Nodes nested 300 deep: past the bound.
        var deep = string.Concat(Enumerable.Repeat("<node>", 300)) + string.Concat(Enumerable.Repeat("</node>", 300));
        Refused(Doc(Scene(deep)), "deeper than");
    }

    // ------------------------------------------------------------ .zae

    static byte[] Zip(params (string Path, string Text)[] entries)
    {
        using var ms = new MemoryStream();
        using (var zip = new ZipArchive(ms, ZipArchiveMode.Create, true))
            foreach (var (path, text) in entries)
            {
                using var s = zip.CreateEntry(path).Open();
                s.Write(Encoding.UTF8.GetBytes(text));
            }
        return ms.ToArray();
    }

    [Fact]
    public void A_zae_reads_the_dae_its_manifest_names_and_never_a_path_outside_it()
    {
        var dae = Doc(Geometries(CubeGeometry("cube", 2, 2, 2)) + Scene($"<node name=\"Zipped\">{Inst("cube")}</node>"));
        // The manifest names models/scene.dae; a broken decoy at the root would fail if it were read instead.
        var zae = Zip(("manifest.xml", "<?xml version=\"1.0\"?><dae_root>./models/scene.dae</dae_root>"), ("decoy.dae", "not xml"), ("models/scene.dae", dae), ("models/tex.png", "x"));
        var p = Assert.Single(ColladaReader.Read(zae, "a.zae", []).Pieces);
        Assert.Equal("Zipped", p.Name);
        Assert.Equal(8, SignedVolume(p), 9);
        // No manifest: the .dae at the root.
        Assert.Single(ColladaReader.Read(Zip(("deep/other.dae", "not xml"), ("scene.dae", dae)), "b.zae", []).Pieces);
        // Imported through MeshImport like a .dae.
        var f = new Fixture();
        Assert.Equal(1, MeshImport.Run(f.Session, zae, "a.zae", new JsonObject(), null, out _).Elements);
        // A manifest naming a path that leaves the archive, or nothing it holds; an archive with no .dae.
        Assert.Throws<InvalidDataException>(() => ColladaReader.Read(Zip(("manifest.xml", "<dae_root>../evil.dae</dae_root>"), ("scene.dae", dae)), "c.zae", []));
        Assert.Throws<InvalidDataException>(() => ColladaReader.Read(Zip(("manifest.xml", "<dae_root>missing.dae</dae_root>"), ("scene.dae", dae)), "d.zae", []));
        var ex = Assert.Throws<CommandException>(() => MeshImport.Run(f.Session, Zip(("readme.txt", "hi")), "e.zae", new JsonObject(), null, out _));
        Assert.Contains("holds no .dae", ex.Message);
    }
}
