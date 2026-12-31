using System.Text.Json.Nodes;
using Lapin.Architecture;
using Lapin.Geometry;
using Lapin.Model;
using Lapin.Platform;

namespace Lapin.Engine.Tests;

/// <summary>
/// Doors and windows drawn as copies of their bodies (forum topic 391, decision 2431; docs/plan-instancing.md): a door or window
/// is still built in its wall where it stands for plans, sections, quantities and exports; the 3D view gets the same build made in
/// the opening's own frame, once for every door or window whose body is the same, placed by a turn and a move. Each variant the
/// build reads (hand, side, size, wall thickness and layers, closure, sills, a bay, open leaves, a material's colour) is checked:
/// the placed body is the element built in place to 2·10⁻⁴ m. A door in a leaning or curved wall keeps its own parts; a window whose
/// frame a neighbour's trims stays a copy, the edges the seams leave sent with it.
/// </summary>
public sealed class JoineryCopiesTests
{
    static RenderItem Item(Diff d, string id) => d.Render.Single(r => r.NodeId == id);

    static string Window(Fixture f, string wall, double along, JsonObject? more = null)
    {
        var a = new JsonObject { ["wallId"] = wall, ["along"] = along };
        foreach (var (k, v) in more ?? []) a[k] = v?.DeepClone();
        return (string)f.Run("architecture.addWindow", a)!["id"]!;
    }

    static string Door(Fixture f, string wall, double along, JsonObject? more = null)
    {
        var a = new JsonObject { ["wallId"] = wall, ["along"] = along };
        foreach (var (k, v) in more ?? []) a[k] = v?.DeepClone();
        return (string)f.Run("architecture.addDoor", a)!["id"]!;
    }

    /// <summary>A wall of <paramref name="length"/> from (x, y) at <paramref name="deg"/>°.</summary>
    static string Wall(Fixture f, double x, double y, double deg, double length = 6, string? type = null)
    {
        var (c, s) = (Math.Cos(deg * Math.PI / 180), Math.Sin(deg * Math.PI / 180));
        return f.Wall(x, y, x + c * length, y + s * length, type);
    }

    /// <summary>
    /// The element a copy of its body (an element of its own, no parts, a turn and a move), the mesh placed equal to its parts as
    /// the plans and exports build them where it stands: the same parts, triangles and points to 2·10⁻⁴ m. Its mesh's id.
    /// </summary>
    static string AssertPlaced(Fixture f, Diff snap, string id)
    {
        var item = Item(snap, id);
        Assert.True(item.Instance is { Element: true }, $"{id} is drawn as a copy (geometry instance {f.Session.Geometry(id)?.Instance != null}; parts {string.Join(",", (item.Parts ?? []).Select(p => p.Key + ":" + p.Material))})");
        Assert.Empty(item.Parts!);
        Assert.NotEmpty(item.Plan);
        var mesh = snap.Meshes!.Single(x => x.Id == item.Instance!.Mesh);
        var m = item.Instance!.Matrix;
        Assert.True(m[0] * m[4] - m[1] * m[3] > 0.999f, "a turn, never a mirror");
        var g = f.Session.Geometry(id)!;
        Assert.Equal(g.Parts.Select(p => p.Key), mesh.Parts.Select(p => p.Key));
        for (var k = 0; k < g.Parts.Count; k++)
        {
            var world = g.Parts[k].Tessellate();
            var lp = mesh.Parts[k].Positions;
            Assert.Equal(world.Positions.Length, lp.Length);
            Assert.Equal(world.Indices.Length, mesh.Parts[k].Indices.Length);
            Assert.Equal(world.Edges.Length, mesh.Parts[k].Edges.Length);
            for (var i = 0; i + 2 < lp.Length; i += 3)
            {
                var (x, y, z) = (lp[i], lp[i + 1], lp[i + 2]);
                Assert.True(Math.Abs(m[9] + m[0] * x + m[3] * y + m[6] * z - world.Positions[i]) < 2e-4, $"{id} {g.Parts[k].Key} x {i / 3}");
                Assert.True(Math.Abs(m[10] + m[1] * x + m[4] * y + m[7] * z - world.Positions[i + 1]) < 2e-4, $"{id} {g.Parts[k].Key} y {i / 3}");
                Assert.True(Math.Abs(m[11] + m[2] * x + m[5] * y + m[8] * z - world.Positions[i + 2]) < 2e-4, $"{id} {g.Parts[k].Key} z {i / 3}");
            }
        }
        return mesh.Id;
    }

    [Fact]
    public void Doors_and_windows_of_one_type_share_one_mesh_each_placed_where_it_is_built()
    {
        var f = new Fixture();
        var (doors, windows) = (new List<string>(), new List<string>());
        foreach (var (i, deg) in new[] { 0.0, 33.0, 90.0, 180.0, 251.5 }.Index())
        {
            var w = Wall(f, i * 12, i * 3, deg);
            doors.Add(Door(f, w, 1.5));
            windows.Add(Window(f, w, 4.2));
        }
        var snap = f.Session.Snapshot();
        Assert.Single(doors.Select(d => AssertPlaced(f, snap, d)).Distinct());
        Assert.Single(windows.Select(w => AssertPlaced(f, snap, w)).Distinct());
        Assert.Equal(2, snap.Meshes!.Count(x => x.Id.StartsWith("joinery:", StringComparison.Ordinal)));
        // Moved along its wall or up it: the same body, only its placement sent (no mesh again).
        var moved = f.Session.Execute("architecture.moveOpening", new JsonObject { ["id"] = windows[1], ["along"] = 3.5, ["sill"] = 1.1 }, out _);
        Assert.Empty(moved.Meshes ?? []);
        Assert.Equal(Item(snap, windows[1]).Instance!.Mesh, Item(moved, windows[1]).Instance!.Mesh);
        AssertPlaced(f, f.Session.Snapshot(), windows[1]);
    }

    [Fact]
    public void Every_variant_the_build_reads_is_a_body_of_its_own_and_each_is_the_element_built_in_place()
    {
        var f = new Fixture();
        var variants = new Dictionary<string, string>();
        var y = 0.0;
        string NewWall(string? type = null, double deg = 20) { y += 6; return Wall(f, 0, y, deg, 8, type); }
        variants["plain"] = Window(f, NewWall(), 2);
        variants["same as plain, another sill"] = Window(f, NewWall(), 2, new JsonObject { ["sill"] = 1.2 });
        variants["hand"] = Window(f, NewWall(), 2);
        f.Run("architecture.flipJoinery", new JsonObject { ["ids"] = new JsonArray(variants["hand"]), ["axis"] = "x" });
        variants["side"] = Window(f, NewWall(), 2);
        f.Run("architecture.flipJoinery", new JsonObject { ["ids"] = new JsonArray(variants["side"]), ["axis"] = "y" });
        variants["own width"] = Window(f, NewWall(), 2, new JsonObject { ["width"] = 0.8 });
        // Made after the others: a wall drawn without a type takes the project's first.
        var thick = f.Type("Thick", ("Brick", 0.38, true));
        var etics = f.Type("ETICS", ("Render", 0.01, false), ("EPS", 0.1, false), ("Brick", 0.25, true), ("Plaster", 0.015, false));
        variants["thick wall"] = Window(f, NewWall(thick), 2);
        variants["layered wall"] = Window(f, NewWall(etics), 2);
        variants["closure"] = Window(f, NewWall(etics), 2);
        f.Run("architecture.setClosure", new JsonObject { ["ids"] = new JsonArray(variants["closure"]), ["closureId"] = "lapin:etics-overlap" });
        // Made after the others: a window placed without a type takes the project's first.
        var bayType = (string)f.Run("architecture.createJoineryType", new JsonObject { ["spec"] = BayWindows.Styles.First().Spec.ToJson() })!["id"]!;
        variants["bay"] = (string)f.Run("architecture.addWindow", new JsonObject { ["wallId"] = NewWall(), ["along"] = 3, ["typeId"] = bayType })!["id"]!;
        variants["door"] = Door(f, NewWall(), 2);
        variants["door open"] = Door(f, NewWall(), 2);
        f.Run("architecture.setJoineryOpen", new JsonObject { ["ids"] = new JsonArray(variants["door open"]), ["mode"] = "open" });
        variants["door, hand and side"] = Door(f, NewWall(thick, 205), 2);
        f.Run("architecture.flipJoinery", new JsonObject { ["ids"] = new JsonArray(variants["door, hand and side"]), ["axis"] = "x" });
        f.Run("architecture.flipJoinery", new JsonObject { ["ids"] = new JsonArray(variants["door, hand and side"]), ["axis"] = "y" });
        var snap = f.Session.Snapshot();
        var mesh = variants.ToDictionary(v => v.Key, v => AssertPlaced(f, snap, v.Value));
        Assert.Equal(mesh["plain"], mesh["same as plain, another sill"]);
        var others = mesh.Where(v => v.Key != "same as plain, another sill").ToList();
        Assert.True(others.Count == others.Select(v => v.Value).Distinct().Count(), string.Join("; ", others.GroupBy(v => v.Value).Where(g => g.Count() > 1).Select(g => string.Join(" = ", g.Select(v => v.Key)))));

        // A material's colour changed: a new body (its parts carry the colour), sent with the edit, every copy placed as before.
        var glass = snap.Meshes!.Single(x => x.Id == mesh["plain"]).Parts.Single(p => p.Key == "glass").Material!;
        var recoloured = f.Session.Execute("material.update", new JsonObject { ["id"] = glass, ["color"] = "#336655" }, out _);
        var now = f.Session.Snapshot();
        Assert.NotEqual(mesh["plain"], Item(now, variants["plain"]).Instance!.Mesh);
        Assert.Contains(recoloured.Meshes ?? [], x => x.Id == Item(now, variants["plain"]).Instance!.Mesh);
        foreach (var id in variants.Values) AssertPlaced(f, now, id);
    }

    [Fact]
    public void A_door_in_a_leaning_or_curved_wall_is_drawn_by_its_own_parts()
    {
        var f = new Fixture();
        var concrete = f.Type("Concrete 300", ("Concrete", 0.3, true));
        var leaning = f.Wall(0, 0, 6, 0, concrete, height: 3);
        var curved = (string)f.Run("architecture.addWall", new JsonObject { ["storeyId"] = f.Storey, ["x1"] = 5, ["y1"] = 5, ["x2"] = 0, ["y2"] = 10, ["arc"] = -1.4 })!["id"]!;
        var straight = f.Wall(0, 20, 6, 20, concrete, height: 3);
        var (a, b, c) = (Door(f, leaning, 2.5), Door(f, curved, 3), Door(f, straight, 2.5));
        f.Run("element.update", new JsonObject { ["ids"] = new JsonArray(leaning), ["attrs"] = new JsonObject { [WallLean.Key] = 10.0 } });
        var snap = f.Session.Snapshot();
        foreach (var id in new[] { a, b })
        {
            Assert.Null(Item(snap, id).Instance);
            Assert.NotEmpty(Item(snap, id).Parts!);
            Assert.Null(f.Session.Geometry(id)!.Instance);
        }
        AssertPlaced(f, snap, c);
    }

    [Fact]
    public void Windows_whose_frames_trim_each_other_stay_copies_with_the_edges_the_seams_leave()
    {
        var f = new Fixture();
        var wall = f.Wall(0, 0, 10, 0);
        var first = Window(f, wall, 2, new JsonObject { ["width"] = 1.2 });
        var next = Window(f, wall, 3.2, new JsonObject { ["width"] = 1.2 });
        var alone = Window(f, wall, 7, new JsonObject { ["width"] = 1.2 });
        var snap = f.Session.Snapshot();
        AssertPlaced(f, snap, alone);
        foreach (var id in new[] { first, next })
        {
            // Still a copy (its faces the mesh's), with the frame's edges as the seams leave them, in the copy's own frame.
            var item = Item(snap, id);
            Assert.True(item.Instance is { Element: true, Edges: not null });
            Assert.Empty(item.Parts!);
            var g = f.Session.Geometry(id)!;
            var frame = g.Parts.Select((p, i) => (p, i)).Single(x => x.p.Key == "frame").i;
            var trimmed = item.Instance!.Edges![frame]!;
            Assert.True(trimmed.Length < g.Parts[frame].Tessellate().Edges.Length, "the touching frames' edges are trimmed, as before");
            // Placed, they are the edges the element built in place keeps (Session.Trimmed's), to float precision.
            var m = item.Instance.Matrix;
            var placed = new List<(double, double, double)>();
            for (var k = 0; k + 2 < trimmed.Length; k += 3)
            {
                var (x, y, z) = (trimmed[k], trimmed[k + 1], trimmed[k + 2]);
                placed.Add((m[9] + m[0] * x + m[3] * y + m[6] * z, m[10] + m[1] * x + m[4] * y + m[7] * z, m[11] + m[2] * x + m[5] * y + m[8] * z));
            }
            Assert.All(placed, q => Assert.InRange(q.Item2, -1, 1));
        }
    }

    [Fact]
    public void A_copys_body_keeps_its_key_when_a_load_gives_its_materials_keys_in_another_order()
    {
        // A project opened again reads a material's attributes with its keys sorted: the same body, the same mesh.
        var f = new Fixture(new ArchitectureModule());
        var window = Window(f, Wall(f, 0, 0, 0), 2.5);
        var before = Item(f.Session.Snapshot(), window).Instance!.Mesh;
        var glass = f.Model.OfClass(IfcClass.Material).Single(e => e.Name == "Glass");
        var sorted = new JsonObject();
        foreach (var (k, v) in glass.Attrs.OrderByDescending(p => p.Key, StringComparer.Ordinal)) sorted[k] = v?.DeepClone();
        Assert.NotEqual(glass.Attrs.ToJsonString(), sorted.ToJsonString());
        f.Session.Edit("reordered", edit => edit.Replace(glass.With(attrs: sorted)));
        Assert.Equal(before, Item(f.Session.Snapshot(), window).Instance!.Mesh);
    }

    [Fact]
    public void A_copys_reveal_carries_its_texture_in_the_world_as_its_wall_has_it_and_its_frame_keeps_its_own()
    {
        // Two windows of one body at different places and turns (GitHub #340, decision 4743): their reveals' texture coordinates are
        // the box laid on the reveal where it stands, as the wall's render has it, so the pattern runs on round the corner.
        var f = new Fixture();
        var type = f.Type("Rendered", ("Render", 0.015, false), ("Brick", 0.25, true), ("Plaster", 0.015, false));
        var a = Window(f, Wall(f, 0, 0, 0, type: type), 2.3);
        var b = Window(f, Wall(f, 3, 7, 33, type: type), 4.1, new JsonObject { ["sill"] = 1.2 });
        var snap = f.Session.Snapshot();
        Assert.Equal(AssertPlaced(f, snap, a), AssertPlaced(f, snap, b));
        foreach (var id in new[] { a, b })
        {
            var item = Item(snap, id);
            var g = f.Session.Geometry(id)!;
            var uvs = item.Instance!.Uvs;
            Assert.NotNull(uvs);
            for (var k = 0; k < g.Parts.Count; k++)
            {
                var part = g.Parts[k];
                if (part.Key?.StartsWith("reveal", StringComparison.Ordinal) != true) { Assert.Null(uvs![k]); continue; }
                var world = part.Tessellate();
                var expected = TextureProjection.Box(world.Positions, world.Normals);
                var own = uvs![k]!;
                Assert.Equal(expected.Length, own.Length);
                for (var i = 0; i < own.Length; i++) Assert.True(Math.Abs(expected[i] - own[i]) < 5e-4, $"{id} {part.Key} uv {i}: {own[i]} for {expected[i]}");
            }
        }
    }
}
