using System.Text.Json.Nodes;
using Lapin.Geometry;
using Lapin.Mesh;
using Lapin.Model;
using Lapin.Platform;

namespace Lapin.Engine.Tests;

/// <summary>
/// Texture mapping (GitHub #265, #266, #245; decision 3935): box (as every project had it), flat, cylinder and sphere projections
/// worked out by one function (<see cref="TextureProjection"/>) for the 3D view and the mesh exports; a material's default
/// projection, an element's and a wall layer's own origin and rotation. The numbers are worked out by hand.
/// </summary>
public class TextureMappingTests
{
    const string Png = "iVBORw0KGgoAAAANSUhEUgAAAAEAAAABCAYAAAAfFcSJAAAADUlEQVR42mP8z8BQDwAEhQGAhKmMIQAAAABJRU5ErkJggg==";

    static void Uv(UvMesh m, int vertex, double u, double v)
    {
        Assert.Equal(u, m.Uv[vertex * 2], 4);
        Assert.Equal(v, m.Uv[vertex * 2 + 1], 4);
    }

    [Fact]
    public void A_box_drops_each_face_s_dominant_axis_as_the_exports_always_did()
    {
        float[] p = [0.3f, 0.7f, 1, 1, 0.4f, 0.6f, 0.2f, 0, 0.9f];
        float[] n = [0, 0, 1, 1, 0, 0, 0, -1, 0];
        var box = TextureProjection.Map(p, n, [], new UvMapping(UvProjection.Box));
        Uv(box, 0, 0.3, 0.7); // the top: x, y
        Uv(box, 1, 0.4, 0.6); // a face along Y: y, z
        Uv(box, 2, 0.2, 0.9); // a face along X: x, z
        // From an origin and turned a quarter: (u, v) → (v, −u).
        var turned = TextureProjection.Map(p, n, [], new UvMapping(UvProjection.Box, 90, new Vec3(0.1, 0.2, 0.3)));
        Uv(turned, 0, 0.5, -0.2);
        Uv(turned, 1, 0.3, -0.2);
        Uv(turned, 2, 0.6, -0.1);
        // The export's box is the same, over the image's size (2 × 0.5 m).
        var export = MeshScene.BoxUv(p, n, 2, 0.5);
        Assert.Equal(0.15f, export[0], 5);
        Assert.Equal(1.4f, export[1], 5);
    }

    [Fact]
    public void A_cylinder_lays_the_angle_times_the_radius_along_and_the_height_up()
    {
        float[] p = [1, 0, 0.5f, 0, 1, 2, 0, -2, 1, 0.5f, 0.5f, 3];
        float[] n = [1, 0, 0, 0, 1, 0, 0, -1, 0, 0, 0, 1];
        var m = TextureProjection.Map(p, n, [], new UvMapping(UvProjection.Cylinder, Centre: Vec3.Zero));
        Uv(m, 0, 0, 0.5);
        Uv(m, 1, Math.PI / 2, 2);
        Uv(m, 2, -Math.PI, 1);   // −90° at 2 m
        Uv(m, 3, 0.5, 0.5);      // a cap: laid flat
        // From an origin at +Y, 1 m up: the angle and the height start there.
        var o = TextureProjection.Map(p, n, [], new UvMapping(UvProjection.Cylinder, Origin: new Vec3(0, 1, 1), Centre: Vec3.Zero));
        Uv(o, 0, -Math.PI / 2, -0.5);
        Uv(o, 1, 0, 1);
    }

    [Fact]
    public void A_triangle_across_a_cylinder_s_seam_takes_its_corners_below_it_again_a_turn_on()
    {
        double R(double deg) => deg * Math.PI / 180;
        float C(double deg) => (float)Math.Cos(R(deg));
        float S(double deg) => (float)Math.Sin(R(deg));
        float[] p = [C(170), S(170), 0, C(-170), S(-170), 0, C(170), S(170), 1];
        float[] n = [C(170), S(170), 0, C(-170), S(-170), 0, C(170), S(170), 0];
        var m = TextureProjection.Map(p, n, [0, 1, 2], new UvMapping(UvProjection.Cylinder, Centre: Vec3.Zero));
        Assert.Equal(12, m.Positions.Length);
        Assert.Equal([0, 3, 2], m.Indices);
        Uv(m, 0, R(170), 0);
        Uv(m, 3, R(190), 0);
        Assert.Equal(p[3], m.Positions[9]);
    }

    [Fact]
    public void A_sphere_lays_the_longitude_and_the_latitude_times_the_distance()
    {
        float[] p = [0, 2, 0, 0, 0, 2, 1.41421356f, 0, 1.41421356f, 2, 0, 0];
        float[] n = [0, 1, 0, 0, 0, 1, 0.7071f, 0, 0.7071f, 1, 0, 0];
        var m = TextureProjection.Map(p, n, [], new UvMapping(UvProjection.Sphere, Centre: Vec3.Zero));
        Uv(m, 0, Math.PI, 0);
        Uv(m, 1, 0, Math.PI);
        Uv(m, 2, 0, Math.PI / 2);
        var o = TextureProjection.Map(p, n, [], new UvMapping(UvProjection.Sphere, Origin: new Vec3(0, 2, 0), Centre: Vec3.Zero));
        Uv(o, 3, -Math.PI, 0);
    }

    [Fact]
    public void Flat_lays_one_plane_on_the_whole_part()
    {
        // A slab (its area faces up): plan coordinates on every face, its edges too.
        float[] slab = [0, 0, 0, 2, 0, 0, 2, 1, 0, 0, 0, 0.2f];
        var s = TextureProjection.Map(slab, [0, 0, 1, 0, 0, 1, 0, 0, 1, -1, 0, 0], [0, 1, 2], new UvMapping(UvProjection.Flat));
        Uv(s, 2, 2, 1);
        Uv(s, 3, 0, 0);
        // A face along 45° (its area faces (1, −1)/√2): u along (1, 1)/√2, v up.
        float[] wall = [0, 0, 0, 1, 1, 0, 1, 1, 2];
        var w = TextureProjection.Map(wall, [0.7071f, -0.7071f, 0, 0.7071f, -0.7071f, 0, 0.7071f, -0.7071f, 0], [0, 1, 2], new UvMapping(UvProjection.Flat));
        Uv(w, 1, Math.Sqrt(2), 0);
        Uv(w, 2, Math.Sqrt(2), 2);
    }

    /// <summary>A 45° wall of one textured layer, 4 × 4 m in plan.</summary>
    static (Fixture F, string Wall, string Material) Wall45()
    {
        var f = new Fixture();
        var type = f.Type("Cladding", ("Timber cladding", 0.2, true));
        var wall = f.Wall(0, 0, 4, 4, type, height: 3);
        var mat = Materials.Find(f.Model, "Timber cladding")!.Id;
        var img = (string)f.Run("image.add", new JsonObject { ["name"] = "boards.png", ["mime"] = "image/png", ["data"] = Png })!["id"]!;
        f.Run("material.update", new JsonObject { ["id"] = mat, ["textureImage"] = img, ["textureSize"] = new JsonArray(2, 0.5) });
        return (f, wall, mat);
    }

    [Fact]
    public void A_wall_layer_s_origin_and_rotation_lay_its_texture_from_there_in_the_view_and_the_exports()
    {
        var (f, wall, _) = Wall45();
        // Nothing set: no coordinates of the engine's, the interface lays its box as before.
        var plain = f.RunDiff("element.setTextureMap", new JsonObject { ["id"] = wall, ["part"] = "layer:0", ["rotation"] = 0 });
        Assert.All(plain.Render.Single(r => r.NodeId == wall).Parts!, p => Assert.Null(p.Uv));

        var diff = f.RunDiff("element.setTextureMap", new JsonObject
        {
            ["id"] = wall, ["part"] = "layer:0", ["projection"] = "flat", ["origin"] = new JsonArray(1, 0.5), ["rotation"] = 90,
        });
        var part = diff.Render.Single(r => r.NodeId == wall).Parts!.Single(p => p.Key == "layer:0");
        Assert.NotNull(part.Uv);
        Assert.Null(part.Lods);
        // The origin 1 m along the axis from its start, 0.5 m up from the layer's base; u along the axis, v up, turned a quarter (v, −u).
        var d = 1 / Math.Sqrt(2);
        var lz = Enumerable.Range(0, part.Positions.Length / 3).Min(i => part.Positions[i * 3 + 2]);
        for (var i = 0; i < part.Positions.Length / 3; i++)
        {
            double x = part.Positions[i * 3], y = part.Positions[i * 3 + 1], z = part.Positions[i * 3 + 2];
            var along = (x - d) * d + (y - d) * d;
            var up = z - (lz + 0.5);
            Assert.Equal(up, part.Uv![i * 2], 4);
            Assert.Equal(-along, part.Uv[i * 2 + 1], 4);
        }
        // Its top far corner: 4√2 − 1 along, 3 − 0.5 up.
        var far = Enumerable.Range(0, part.Positions.Length / 3).MaxBy(i => part.Positions[i * 3] + part.Positions[i * 3 + 1] + part.Positions[i * 3 + 2]);
        Assert.Equal(2.5, part.Uv![far * 2], 3);
        Assert.InRange(-part.Uv[far * 2 + 1], 4 * Math.Sqrt(2) - 1 - 0.15, 4 * Math.Sqrt(2) - 1 + 0.15);

        // The export lays the same coordinates, over the image's 2 × 0.5 m.
        var scene = MeshScene.Build(f.Session, new MeshExportOptions("glb", Origin: "internal"));
        var mp = scene.Groups.SelectMany(g => g.Elements).Single(e => e.GlobalId == wall).Parts.Single();
        Assert.NotNull(mp.Uvs);
        var exported = Enumerable.Range(0, mp.Uvs!.Length / 2).Select(i => (Math.Round(mp.Uvs[i * 2] * 2, 3), Math.Round(mp.Uvs[i * 2 + 1] * 0.5, 3))).ToHashSet();
        var drawn = Enumerable.Range(0, part.Uv.Length / 2).Select(i => (Math.Round(part.Uv[i * 2], 3), Math.Round(part.Uv[i * 2 + 1], 3))).ToHashSet();
        Assert.Equal(drawn.OrderBy(x => x), exported.OrderBy(x => x));
    }

    [Fact]
    public void A_material_s_projection_is_kept_and_the_box_stores_nothing()
    {
        var (f, wall, mat) = Wall45();
        f.Run("material.update", new JsonObject { ["id"] = mat, ["textureProjection"] = "cylinder" });
        Assert.Equal("cylinder", f.Model.Get(mat)!.Str(TextureMaps.ProjectionKey));
        Assert.Equal(UvProjection.Cylinder, TextureMaps.For(f.Model, f.Model.Get(wall), mat, "layer:0", [0, 0, 0])!.Projection);
        // The element's own projection wins over the material's.
        f.Run("element.setTextureMap", new JsonObject { ["id"] = wall, ["projection"] = "flat" });
        Assert.Equal(UvProjection.Flat, TextureMaps.For(f.Model, f.Model.Get(wall), mat, "layer:0", [0, 0, 0])!.Projection);
        f.Run("element.setTextureMap", new JsonObject { ["id"] = wall, ["clear"] = true });
        Assert.Null(f.Model.Get(wall)!.Attrs[TextureMaps.Key]);
        f.Run("material.update", new JsonObject { ["id"] = mat, ["textureProjection"] = "box" });
        Assert.False(f.Model.Get(mat)!.Attrs.ContainsKey(TextureMaps.ProjectionKey));
        Assert.Null(TextureMaps.For(f.Model, f.Model.Get(wall), mat, "layer:0", [0, 0, 0]));
        Assert.Throws<CommandException>(() => f.Run("material.update", new JsonObject { ["id"] = mat, ["textureProjection"] = "planar" }));
        Assert.Throws<CommandException>(() => f.Run("element.setTextureMap", new JsonObject { ["id"] = wall, ["rotation"] = 400 }));
    }

    [Fact]
    public void A_layer_s_own_fields_go_over_the_element_s_and_clearing_it_leaves_the_element_s()
    {
        var (f, wall, mat) = Wall45();
        f.Run("element.setTextureMap", new JsonObject { ["id"] = wall, ["rotation"] = 30 });
        f.Run("element.setTextureMap", new JsonObject { ["id"] = wall, ["part"] = "layer:0", ["rotation"] = 45 });
        Assert.Equal(45, TextureMaps.For(f.Model, f.Model.Get(wall), mat, "layer:0", [0, 0, 0])!.Rotation, 9);
        Assert.Equal(30, TextureMaps.For(f.Model, f.Model.Get(wall), mat, "layer:1", [0, 0, 0])!.Rotation, 9);
        f.Run("element.setTextureMap", new JsonObject { ["id"] = wall, ["part"] = "layer:0", ["clear"] = true });
        var map = (JsonObject)f.Model.Get(wall)!.Attrs[TextureMaps.Key]!;
        Assert.False(map.ContainsKey("parts"));
        Assert.Equal(30, TextureMaps.For(f.Model, f.Model.Get(wall), mat, "layer:0", [0, 0, 0])!.Rotation, 9);
    }
}
