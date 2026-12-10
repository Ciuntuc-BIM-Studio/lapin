using System.Text.Json.Nodes;
using Lapin.Architecture;
using Lapin.Furniture;
using Lapin.Geometry;
using Lapin.Platform;

namespace Lapin.Engine.Tests;

/// <summary>
/// Furniture drawn as copies of its type's body (forum topic 391, decision 2406; docs/plan-instancing.md): the pieces of one type,
/// length and hand share one mesh, sent once, each piece an element drawn as that mesh placed by its matrix; the mesh placed is the
/// piece the plans, sections and exports build where it stands; a mirrored piece, a changed type or material has a body of its own;
/// a piece whose edges a neighbour's faces trim is still a copy, with those edges trimmed (decision 2431).
/// </summary>
public sealed class FurnitureCopiesTests
{
    static Fixture F() => new(new ArchitectureModule(), new FurnitureModule());

    static string Place(Fixture f, JsonObject a) { a["storeyId"] ??= f.Storey; a["against"] ??= false; return (string)f.Run("furniture.place", a)!["id"]!; }

    static RenderItem Item(Diff d, string id) => d.Render.Single(r => r.NodeId == id);

    /// <summary>A mesh's points placed by an instance's 12 numbers.</summary>
    static float[] Placed(float[] p, float[] m)
    {
        var o = new float[p.Length];
        for (var i = 0; i + 2 < p.Length; i += 3)
        {
            var (x, y, z) = (p[i], p[i + 1], p[i + 2]);
            o[i] = m[9] + m[0] * x + m[3] * y + m[6] * z;
            o[i + 1] = m[10] + m[1] * x + m[4] * y + m[7] * z;
            o[i + 2] = m[11] + m[2] * x + m[5] * y + m[8] * z;
        }
        return o;
    }

    [Fact]
    public void Pieces_of_one_type_share_one_mesh_sent_once_each_an_element_placed_by_its_matrix()
    {
        var f = F();
        var first = Place(f, new JsonObject { ["kind"] = "chair", ["x"] = 1, ["y"] = 1 });
        var type = FurnitureModule.TypeOf(f.Model, f.Model.Get(first)!)!.Id;
        var ids = new List<string> { first };
        foreach (var (x, y, rot) in new[] { (3.0, 1.0, 0.0), (5.0, 2.0, 90.0), (7.5, 3.0, 180.0), (2.0, 6.0, 33.0), (9.0, 9.0, 270.0) })
        {
            var id = Place(f, new JsonObject { ["typeId"] = type, ["x"] = x, ["y"] = y });
            f.Run("element.update", new JsonObject { ["id"] = id, ["attrs"] = new JsonObject { ["rotation"] = rot } });
            ids.Add(id);
        }
        var snap = f.Session.Snapshot();
        var mesh = Assert.Single(snap.Meshes!, m => m.Id.StartsWith("furniture:", StringComparison.Ordinal));
        foreach (var id in ids)
        {
            var item = Item(snap, id);
            // An element of its own (the interface draws it as one), with no parts: the mesh placed is its body.
            Assert.Equal(mesh.Id, item.Instance!.Mesh);
            Assert.True(item.Instance.Element);
            Assert.Empty(item.Parts!);
            // Its plan and snaps travel as any element's (the instance layer's references have neither).
            Assert.NotEmpty(item.Plan);
            Assert.NotEmpty(item.Snaps);
            // The mesh placed is the piece as the plans and exports build it where it stands: the same triangles, to float precision.
            var g = FurnitureModule.Geometry(f.Model.Get(id)!, f.Model)!;
            Assert.Equal(g.Parts.Count, mesh.Parts.Count);
            for (var k = 0; k < g.Parts.Count; k++)
            {
                var world = g.Parts[k].Tessellate();
                var placed = Placed(mesh.Parts[k].Positions, item.Instance.Matrix);
                Assert.Equal(world.Positions.Length, placed.Length);
                Assert.Equal(world.Indices, mesh.Parts[k].Indices);
                for (var i = 0; i < placed.Length; i++) Assert.True(Math.Abs(world.Positions[i] - placed[i]) < 2e-4, $"{id} part {k} coordinate {i}: {world.Positions[i]} vs {placed[i]}");
            }
            // A turn and a move: never a mirror (a mirrored piece has its own body, below).
            var m = item.Instance.Matrix;
            Assert.True(m[0] * m[4] - m[1] * m[3] > 0.999f);
        }
        // An edit's diff sends no mesh again: turning a piece sends its new matrix only.
        var turned = f.Session.Execute("element.update", new JsonObject { ["id"] = ids[1], ["attrs"] = new JsonObject { ["rotation"] = 45.0 } }, out _);
        Assert.Empty(turned.Meshes ?? []);
        Assert.Equal(mesh.Id, Item(turned, ids[1]).Instance!.Mesh);
        Assert.Equal((float)Math.Cos(Math.PI / 4), Item(turned, ids[1]).Instance!.Matrix[0], 5);
    }

    [Fact]
    public void A_mirrored_piece_another_length_or_a_changed_type_has_a_body_of_its_own()
    {
        var f = F();
        var a = Place(f, new JsonObject { ["kind"] = "sofa", ["x"] = 1, ["y"] = 1 });
        var type = FurnitureModule.TypeOf(f.Model, f.Model.Get(a)!)!.Id;
        var b = Place(f, new JsonObject { ["typeId"] = type, ["x"] = 5, ["y"] = 1 });
        f.Run("element.update", new JsonObject { ["id"] = b, ["attrs"] = new JsonObject { ["mirror"] = true } });
        var snap = f.Session.Snapshot();
        var (ma, mb) = (Item(snap, a).Instance!.Mesh, Item(snap, b).Instance!.Mesh);
        Assert.NotEqual(ma, mb);
        // The mirrored piece's matrix still turns, never mirrors: its body is the mirrored one.
        var m = Item(snap, b).Instance!.Matrix;
        Assert.True(m[0] * m[4] - m[1] * m[3] > 0.999f);
        // The type changed: every piece of it a new body (sent with the edit), the same for both unmirrored pieces.
        var c = Place(f, new JsonObject { ["typeId"] = type, ["x"] = 9, ["y"] = 1 });
        var spec = (JsonObject)f.Model.Get(type)!.Attrs["spec"]!.DeepClone();
        spec["width"] = 1.8;
        var d = f.Session.Execute("furniture.updateType", new JsonObject { ["id"] = type, ["spec"] = spec }, out _);
        var now = f.Session.Snapshot();
        Assert.NotEqual(ma, Item(now, a).Instance!.Mesh);
        Assert.Equal(Item(now, a).Instance!.Mesh, Item(now, c).Instance!.Mesh);
        Assert.Contains(d.Meshes ?? [], x => x.Id == Item(now, a).Instance!.Mesh);
        // A material's change (its colour) is a new body too: the view's looks and layers are worked out again.
        var mat = now.Meshes!.First(x => x.Id == Item(now, a).Instance!.Mesh).Parts[0].Material;
        Assert.NotNull(mat);
        f.Run("material.update", new JsonObject { ["id"] = mat, ["color"] = "#123456" });
        var recoloured = f.Session.Snapshot();
        Assert.NotEqual(Item(now, a).Instance!.Mesh, Item(recoloured, a).Instance!.Mesh);
        Assert.Equal("#123456", recoloured.Meshes!.First(x => x.Id == Item(recoloured, a).Instance!.Mesh).Parts[0].Color);
    }

    [Fact]
    public void A_piece_whose_edges_a_neighbour_trims_is_a_copy_with_those_edges_trimmed()
    {
        var f = F();
        // Two units of one type side by side, touching: the joint between them is no edge (the seams), as before.
        var a = Place(f, new JsonObject { ["kind"] = "wardrobe", ["x"] = 1, ["y"] = 1 });
        var type = FurnitureModule.TypeOf(f.Model, f.Model.Get(a)!)!.Id;
        var w = new Spec(f.Model.Get(type)!.Attrs["spec"] as JsonObject).W;
        var b = Place(f, new JsonObject { ["typeId"] = type, ["x"] = 1 + w, ["y"] = 1 });
        var alone = Place(f, new JsonObject { ["typeId"] = type, ["x"] = 8, ["y"] = 8 });
        var snap = f.Session.Snapshot();
        // The piece on its own is a copy as it is; the two that touch are copies whose trimmed edges come with them (decision 2431:
        // before, they were sent with parts of their own), in the mesh's own frame, fewer than the mesh's.
        Assert.True(Item(snap, alone).Instance!.Element);
        Assert.Null(Item(snap, alone).Instance!.Edges);
        foreach (var id in new[] { a, b })
        {
            var item = Item(snap, id);
            Assert.True(item.Instance is { Element: true, Edges: not null });
            Assert.Empty(item.Parts!);
            var mesh = snap.Meshes!.Single(x => x.Id == item.Instance!.Mesh);
            var own = mesh.Parts.Select((p, i) => item.Instance!.Edges![i]?.Length ?? p.Edges.Length).Sum();
            Assert.True(own < mesh.Parts.Sum(p => p.Edges.Length), "the touching faces' edges are trimmed");
        }
    }

    [Fact]
    public void The_shared_mesh_carries_each_parts_soft_edges_for_the_silhouettes()
    {
        var f = F();
        var round = (string)f.Run("furniture.createType", new JsonObject { ["kind"] = "table", ["name"] = "Round", ["spec"] = new JsonObject { ["shape"] = "round", ["base"] = "pedestal", ["width"] = 1.1 } })!["id"]!;
        var id = Place(f, new JsonObject { ["typeId"] = round, ["x"] = 2, ["y"] = 2 });
        var snap = f.Session.Snapshot();
        var mesh = snap.Meshes!.Single(m => m.Id == Item(snap, id).Instance!.Mesh);
        Assert.Contains(mesh.Parts, p => p.Soft is { Length: > 0 });
    }
}
