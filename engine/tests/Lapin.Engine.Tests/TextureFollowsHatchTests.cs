using System.Text.Json.Nodes;
using Lapin.Geometry;
using Lapin.Model;
using Lapin.Platform;

namespace Lapin.Engine.Tests;

/// <summary>
/// The texture's origin follows the hatch's (forum topic 660, item 5; decisions 5080–5082): an element's hatch origin is where its
/// texture starts in 3D (and in every mesh export and the render), so tiles and bricks start at the same point in the elevation, the 3D
/// view and the render. A part (a wall layer) or an element may keep its own (<c>followHatch: false</c>); while linked, setting the
/// texture's origin moves the hatch's. A project saved before keeps every texture where it was; <c>element.alignTextureToHatch</c>
/// links them later. The numbers are worked out by hand.
/// </summary>
public class TextureFollowsHatchTests
{
    const string Png = "iVBORw0KGgoAAAANSUhEUgAAAAEAAAABCAYAAAAfFcSJAAAADUlEQVR42mP8z8BQDwAEhQGAhKmMIQAAAABJRU5ErkJggg==";

    /// <summary>A 6 m wall along +X of two textured layers, 3 m high.</summary>
    static (Fixture F, string Wall, string Material, string Type) Wall()
    {
        var f = new Fixture();
        var type = f.Type("Brick facade", ("Facing brick", 0.1, false), ("Block", 0.2, true));
        var wall = f.Wall(0, 0, 6, 0, type, height: 3);
        var mat = Materials.Find(f.Model, "Facing brick")!.Id;
        var img = (string)f.Run("image.add", new JsonObject { ["name"] = "bricks.png", ["mime"] = "image/png", ["data"] = Png })!["id"]!;
        f.Run("material.update", new JsonObject { ["id"] = mat, ["textureImage"] = img, ["textureSize"] = new JsonArray(0.25, 0.075) });
        return (f, wall, mat, type);
    }

    static UvMapping? Map(Fixture f, string wall, string mat, string key = "layer:0") =>
        TextureMaps.For(f.Model, f.Model.Get(wall), mat, key, [0, 0, 0, 6, 0.1f, 3]);

    [Fact]
    public void A_hatch_origin_is_where_the_texture_starts_in_a_new_project()
    {
        var (f, wall, mat, _) = Wall();
        // Nothing set: today's box from the model's origin, no coordinates of the engine's.
        Assert.Null(Map(f, wall, mat));
        f.Run("element.setHatchOrigin", new JsonObject { ["id"] = wall, ["origin"] = new JsonArray(1.2, 0.3) });
        var m = Map(f, wall, mat)!;
        Assert.Equal(UvProjection.Box, m.Projection);
        // 1.2 m along the axis from its start, 0.3 m up from the part's base.
        Assert.Equal(1.2, m.Origin!.Value.X, 9);
        Assert.Equal(0, m.Origin.Value.Y, 9);
        Assert.Equal(0.3, m.Origin.Value.Z, 9);
        // Every layer follows; and the 3D view sends the coordinates with the part.
        Assert.Equal(1.2, Map(f, wall, mat, "layer:1")!.Origin!.Value.X, 9);
        Assert.True(TextureMaps.Follows(f.Model.Get(wall), "layer:0"));
        var diff = f.RunDiff("element.setHatchOrigin", new JsonObject { ["id"] = wall, ["origin"] = new JsonArray(0.5, 0) });
        var part = diff.Render.Single(r => r.NodeId == wall).Parts!.First(p => p.Key == "layer:0");
        Assert.NotNull(part.Uv);
        // A vertex on the wall's face along X: u = x − 0.5, v = z.
        for (var i = 0; i < part.Positions.Length / 3; i++)
        {
            if (Math.Abs(part.Normals[i * 3 + 1]) < 0.9) continue;
            Assert.Equal(part.Positions[i * 3] - 0.5, part.Uv![i * 2], 4);
            Assert.Equal(part.Positions[i * 3 + 2], part.Uv[i * 2 + 1], 4);
        }
        // Cleared: back to the box from the model's origin.
        f.Run("element.setHatchOrigin", new JsonObject { ["id"] = wall, ["origin"] = null });
        Assert.Null(Map(f, wall, mat));
    }

    [Fact]
    public void Setting_the_texture_origin_while_linked_moves_the_hatch_origin()
    {
        var (f, wall, mat, _) = Wall();
        f.Run("element.setTextureMap", new JsonObject { ["id"] = wall, ["part"] = "layer:0", ["origin"] = new JsonArray(2, 0.15) });
        var e = f.Model.Get(wall)!;
        var h = HatchOrigins.Of(e)!.Value;
        Assert.Equal(2, h.X, 9);
        Assert.Equal(0.15, h.Y, 9);
        // Not kept twice: the texture's origin is the hatch's while they are linked.
        Assert.Null(e.Attrs[TextureMaps.Key]?["parts"]?["layer:0"]?["origin"]);
        Assert.Equal(2, Map(f, wall, mat, "layer:1")!.Origin!.Value.X, 9);
        // One undo step takes both back.
        f.Session.Undo();
        Assert.Null(HatchOrigins.Of(f.Model.Get(wall)!));
        Assert.Null(Map(f, wall, mat));
    }

    [Fact]
    public void A_layer_kept_apart_keeps_its_own_origin_and_the_hatch_moves_alone()
    {
        var (f, wall, mat, _) = Wall();
        f.Run("element.setTextureMap", new JsonObject { ["id"] = wall, ["part"] = "layer:1", ["followHatch"] = false, ["origin"] = new JsonArray(0.4, 0) });
        Assert.False(TextureMaps.Follows(f.Model.Get(wall), "layer:1"));
        Assert.True(TextureMaps.Follows(f.Model.Get(wall), "layer:0"));
        Assert.Null(HatchOrigins.Of(f.Model.Get(wall)!));
        f.Run("element.setHatchOrigin", new JsonObject { ["id"] = wall, ["origin"] = new JsonArray(3, 1) });
        Assert.Equal(0.4, Map(f, wall, mat, "layer:1")!.Origin!.Value.X, 9);
        Assert.Equal(0, Map(f, wall, mat, "layer:1")!.Origin!.Value.Z, 9);
        Assert.Equal(3, Map(f, wall, mat, "layer:0")!.Origin!.Value.X, 9);
        Assert.Equal(1, Map(f, wall, mat, "layer:0")!.Origin!.Value.Z, 9);
        // The whole element apart: no layer follows.
        f.Run("element.setTextureMap", new JsonObject { ["id"] = wall, ["followHatch"] = false });
        Assert.False(TextureMaps.Follows(f.Model.Get(wall), "layer:0"));
        Assert.Null(Map(f, wall, mat, "layer:0"));
        // followHatch null goes back to the default (linked).
        f.Run("element.setTextureMap", new JsonObject { ["id"] = wall, ["followHatch"] = null });
        Assert.True(TextureMaps.Follows(f.Model.Get(wall), "layer:0"));
    }

    [Fact]
    public void Align_texture_to_hatch_links_them_and_drops_the_texture_s_own_origin_in_one_step()
    {
        var (f, wall, mat, _) = Wall();
        f.Run("element.setTextureMap", new JsonObject { ["id"] = wall, ["followHatch"] = false, ["origin"] = new JsonArray(0.7, 0.2) });
        f.Run("element.setTextureMap", new JsonObject { ["id"] = wall, ["part"] = "layer:1", ["followHatch"] = false, ["rotation"] = 90 });
        f.Run("element.setHatchOrigin", new JsonObject { ["id"] = wall, ["origin"] = new JsonArray(1.5, 0.05) });
        Assert.Equal(0.7, Map(f, wall, mat)!.Origin!.Value.X, 9);
        var r = f.Run("element.alignTextureToHatch", new JsonObject { ["ids"] = new JsonArray(wall) })!;
        Assert.Equal(1, (int)r["aligned"]!);
        Assert.Equal(0, (int)r["withoutOrigin"]!);
        var e = f.Model.Get(wall)!;
        Assert.True(TextureMaps.Follows(e, "layer:0"));
        Assert.True(TextureMaps.Follows(e, "layer:1"));
        Assert.Equal(1.5, Map(f, wall, mat)!.Origin!.Value.X, 9);
        Assert.Equal(1.5, Map(f, wall, mat, "layer:1")!.Origin!.Value.X, 9);
        // The layer's turn is not where it starts: it stays.
        Assert.Equal(90, Map(f, wall, mat, "layer:1")!.Rotation, 9);
        f.Session.Undo();
        Assert.False(TextureMaps.Follows(f.Model.Get(wall), "layer:0"));
        Assert.Equal(0.7, Map(f, wall, mat)!.Origin!.Value.X, 9);
        // An element without a hatch origin of its own: its texture's origin goes (the model's origin, as the hatch's automatic one).
        var (g, w2, m2, _) = Wall();
        g.Run("element.setTextureMap", new JsonObject { ["id"] = w2, ["followHatch"] = false, ["origin"] = new JsonArray(0.7, 0.2) });
        var r2 = g.Run("element.alignTextureToHatch", new JsonObject { ["id"] = w2 })!;
        Assert.Equal(1, (int)r2["withoutOrigin"]!);
        Assert.Null(Map(g, w2, m2));
        Assert.Null(g.Model.Get(w2)!.Attrs[TextureMaps.Key]);
    }

    [Fact]
    public void A_project_saved_before_keeps_every_texture_where_it_was()
    {
        var (f, wall, mat, type) = Wall();
        var plain = f.Wall(0, 5, 6, 5, type, height: 3);
        f.Run("element.setTextureMap", new JsonObject { ["id"] = wall, ["origin"] = new JsonArray(0.7, 0) });
        f.Run("element.setHatchOrigin", new JsonObject { ["id"] = wall, ["origin"] = new JsonArray(1.5, 0.05) });
        // As an older Lapin kept it: no mark on the project; the texture's origin and the hatch's both stored, apart.
        var es = f.Model.Entities.Select(e =>
        {
            if (e.Class == IfcClass.Project) { var a = e.CloneAttrs(); a.Remove(ProjectRevs.TextureHatchKey); return e.With(attrs: a); }
            if (e.Id == wall) { var a = e.CloneAttrs(); a[TextureMaps.Key] = new JsonObject { ["origin"] = new JsonArray(0.7, 0) }; return e.With(attrs: a); }
            return e;
        }).ToList();
        var (up, _) = f.Session.Upgraded(es, f.Model.Relations.ToList());
        var w = up.Single(e => e.Id == wall);
        Assert.False(TextureMaps.Follows(w, "layer:0"));
        Assert.Equal(0.7, TextureMaps.For(f.Model, w, mat, "layer:0", [0, 0, 0])!.Origin!.Value.X, 9);
        // An element without a hatch origin is left as it is (nothing of it moves until one is set).
        Assert.Same(es.Single(e => e.Id == plain), up.Single(e => e.Id == plain));
        Assert.Equal(ProjectRevs.TextureHatch, (int)up.Single(e => e.Class == IfcClass.Project).Attrs[ProjectRevs.TextureHatchKey]!);
        // Upgraded once.
        var (again, _) = f.Session.Upgraded(up, f.Model.Relations.ToList());
        Assert.Same(up.Single(e => e.Id == wall), again.Single(e => e.Id == wall));
        // A new project has the mark.
        Assert.NotNull(Spatial.Project(f.Model)!.Attrs[ProjectRevs.TextureHatchKey]);
    }
}
