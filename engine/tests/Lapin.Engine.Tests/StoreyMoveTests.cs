using System.Text;
using System.Text.Json.Nodes;
using Lapin.Architecture;
using Lapin.Mesh;
using Lapin.Model;
using Lapin.Platform;
using Lapin.Structure;

namespace Lapin.Engine.Tests;

/// <summary>Move to storey (the old Lapin's element-relocate): with the level, or kept in place.</summary>
public class StoreyMoveTests
{
    static string Upper(Fixture f, double height = 3) =>
        (string)f.Run("storey.create", new JsonObject { ["name"] = "First floor", ["height"] = height })!["id"]!;

    [Fact]
    public void A_wall_moved_to_another_storey_takes_its_doors_leaves_its_joins_and_moves_with_the_level()
    {
        var f = new Fixture();
        var ground = f.Storey;
        var a = f.Wall(0, 0, 5, 0);
        var b = f.Wall(5, 0, 5, 4);
        var door = (string)f.Run("architecture.addDoor", new JsonObject { ["wallId"] = a, ["along"] = 2.5 })!["id"]!;
        Assert.Single(f.Model.Relations, r => r.Class == Joins.Class);
        var first = Upper(f);
        var moved = f.Run("element.moveToStorey", new JsonObject { ["ids"] = new JsonArray(a), ["storeyId"] = first })!["moved"]!.AsArray();
        Assert.Equal(2, moved.Count);
        Assert.Equal(first, Spatial.StoreyOf(f.Model, a)!.Id);
        Assert.Equal(first, Spatial.StoreyOf(f.Model, door)!.Id);
        Assert.Equal(ground, Spatial.StoreyOf(f.Model, b)!.Id);
        Assert.DoesNotContain(f.Model.Relations, r => r.Class == Joins.Class);
        // With the level: its base offset stays, its body stands 3 m higher.
        Assert.Equal(0, f.Model.Get(a)!.Num("baseOffset"), 9);
        Assert.Equal(3, f.Bounds(a).Min.Z, 6);
        // A door alone does not move: it goes with its wall.
        Assert.Throws<CommandException>(() => f.Run("element.moveToStorey", new JsonObject { ["ids"] = new JsonArray(door), ["storeyId"] = ground }));
        // Back, kept where it is in space: its base offset makes up the difference.
        f.Run("element.moveToStorey", new JsonObject { ["ids"] = new JsonArray(a, door), ["storeyId"] = ground, ["keep"] = "world" });
        Assert.Equal(ground, Spatial.StoreyOf(f.Model, door)!.Id);
        Assert.Equal(3, f.Model.Get(a)!.Num("baseOffset"), 9);
        Assert.Equal(3, f.Bounds(a).Min.Z, 6);
    }

    [Fact]
    public void Kept_in_place_a_beam_keeps_its_top_under_a_storey_of_another_height()
    {
        var f = new Fixture(new ArchitectureModule(), new StructureModule());
        var beam = (string)f.Run("structure.addBeam", new JsonObject { ["storeyId"] = f.Storey, ["x1"] = 0, ["y1"] = 0, ["x2"] = 5, ["y2"] = 0 })!["id"]!;
        Assert.Equal(3, f.Bounds(beam).Max.Z, 6);
        var first = Upper(f, 2.8);
        f.Run("element.moveToStorey", new JsonObject { ["ids"] = new JsonArray(beam), ["storeyId"] = first, ["keep"] = "world" });
        // The first floor's top is at 5.80: the beam's top 2.80 under it.
        Assert.Equal(-2.8, f.Model.Get(beam)!.Num("topOffset"), 9);
        Assert.Equal(3, f.Bounds(beam).Max.Z, 6);
        Assert.Throws<CommandException>(() => f.Run("element.moveToStorey", new JsonObject { ["ids"] = new JsonArray(beam), ["storeyId"] = "nowhere" }));
    }

    // Two unit cubes, side by side, as two OBJ objects (Z up): an import makes them a group named after the file.
    static string TwoCubes(Fixture f, string name)
    {
        double[][] c = [[0, 0, 0], [1, 0, 0], [1, 1, 0], [0, 1, 0], [0, 0, 1], [1, 0, 1], [1, 1, 1], [0, 1, 1]];
        int[][] quads = [[1, 4, 3, 2], [5, 6, 7, 8], [1, 2, 6, 5], [2, 3, 7, 6], [3, 4, 8, 7], [4, 1, 5, 8]];
        var sb = new StringBuilder();
        for (var k = 0; k < 2; k++)
        {
            sb.Append($"o Cube{k}\n");
            foreach (var p in c) sb.Append($"v {p[0] + 2 * k} {p[1]} {p[2]}\n");
            foreach (var q in quads) sb.Append($"f {string.Join(' ', q.Select(i => i + 8 * k))}\n");
        }
        MeshImport.Run(f.Session, Encoding.UTF8.GetBytes(sb.ToString()), name, new JsonObject { ["up"] = "z" }, null, out _);
        return Groups.All(f.Model).Single(g => g.Name == Path.GetFileNameWithoutExtension(name)).Id;
    }

    [Fact]
    public void An_imported_group_classed_as_furniture_moves_to_another_storey_whole_and_stays_a_group()
    {
        // Forum topic 602: the group (an OBJ's, classed Furniture, so it counts as on its members' storey) moved to a storey
        // was refused as „on no storey”; its members go, the group stays theirs, kept with the storey they rise with it.
        var f = new Fixture();
        var ground = f.Storey;
        var group = TwoCubes(f, "desk.obj");
        f.Run("group.setClass", new JsonObject { ["id"] = group, ["class"] = "Furniture" });
        var members = Groups.MembersOf(f.Model, group).ToList();
        Assert.Equal(2, members.Count);
        Assert.Equal(ground, Spatial.StoreyOf(f.Model, f.Model.Get(group)!, followHost: true)!.Id);
        var first = Upper(f);
        var moved = f.Run("element.moveToStorey", new JsonObject { ["ids"] = new JsonArray(group), ["storeyId"] = first })!["moved"]!.AsArray();
        Assert.Equal(2, moved.Count);
        Assert.All(members, m => Assert.Equal(first, Spatial.StoreyOf(f.Model, m)!.Id));
        Assert.Equal(members, Groups.MembersOf(f.Model, group).ToList());
        Assert.Equal("IfcFurniture", ClassedGroups.ClassOf(f.Model, f.Model.Get(group)!));
        Assert.Equal(first, Spatial.StoreyOf(f.Model, f.Model.Get(group)!, followHost: true)!.Id);
        // With the level: a mesh's body is in world coordinates, so it is raised by the storeys' difference.
        Assert.All(members, m => Assert.Equal(3, f.Bounds(m).Min.Z, 6));
        // Back, kept where it is in space.
        f.Run("element.moveToStorey", new JsonObject { ["ids"] = new JsonArray(group), ["storeyId"] = ground, ["keep"] = "world" });
        Assert.All(members, m => Assert.Equal(ground, Spatial.StoreyOf(f.Model, m)!.Id));
        Assert.All(members, m => Assert.Equal(3, f.Bounds(m).Min.Z, 6));
    }

    /// <summary>One unit cube as an STL (Z up), imported with the options given; the reference made.</summary>
    static string Cube(Fixture f, string name, JsonObject options)
    {
        double[][] c = [[0, 0, 0], [1, 0, 0], [1, 1, 0], [0, 1, 0], [0, 0, 1], [1, 0, 1], [1, 1, 1], [0, 1, 1]];
        int[][] tris = [[0, 2, 1], [0, 3, 2], [4, 5, 6], [4, 6, 7], [0, 1, 5], [0, 5, 4], [1, 2, 6], [1, 6, 5], [2, 3, 7], [2, 7, 6], [3, 0, 4], [3, 4, 7]];
        var sb = new StringBuilder("solid cube\n");
        foreach (var t in tris)
        {
            sb.Append("facet normal 0 0 0\nouter loop\n");
            foreach (var k in t) sb.Append($"vertex {c[k][0]} {c[k][1]} {c[k][2]}\n");
            sb.Append("endloop\nendfacet\n");
        }
        sb.Append("endsolid cube\n");
        MeshImport.Run(f.Session, Encoding.UTF8.GetBytes(sb.ToString()), name, options, null, out _);
        var group = Groups.All(f.Model).Single(g => g.Name == Path.GetFileNameWithoutExtension(name)).Id;
        return Groups.MembersOf(f.Model, group).Single();
    }

    [Fact]
    public void A_mesh_imported_on_an_upper_storey_stands_on_its_level_and_moves_with_the_level()
    {
        // Forum topic 657: a chair imported on the first floor stood at ±0.00 while on the first floor, so Move to storey to the
        // ground floor, where it showed, took it down to the basement's level, and Move to storey to the first floor did nothing.
        var f = new Fixture();
        var ground = f.Storey;
        var basement = (string)f.Run("storey.create", new JsonObject { ["name"] = "Basement", ["elevation"] = -3, ["height"] = 3 })!["id"]!;
        var first = Upper(f);
        Assert.Equal(3, f.Model.Get(first)!.Num("elevation"), 9);
        var chair = Cube(f, "chair.stl", new JsonObject { ["storeyId"] = first, ["scale"] = 1 });
        Assert.Equal(first, Spatial.StoreyOf(f.Model, chair)!.Id);
        Assert.Equal(3, f.Bounds(chair).Min.Z, 6);
        // On the basement, it stands on the basement's level.
        var low = Cube(f, "low.stl", new JsonObject { ["storeyId"] = basement, ["scale"] = 1 });
        Assert.Equal(-3, f.Bounds(low).Min.Z, 6);
        // keepHeights: the file's heights are the project's.
        var kept = Cube(f, "kept.stl", new JsonObject { ["storeyId"] = first, ["scale"] = 1, ["keepHeights"] = true });
        Assert.Equal(0, f.Bounds(kept).Min.Z, 6);
        // Classed Furniture and moved to the ground floor with the level: it stands on ±0.00, on the ground floor.
        var group = Groups.Of(f.Model, chair)!.Id;
        f.Run("group.setClass", new JsonObject { ["id"] = group, ["class"] = "Furniture" });
        f.Run("element.moveToStorey", new JsonObject { ["ids"] = new JsonArray(group), ["storeyId"] = ground });
        Assert.Equal(ground, Spatial.StoreyOf(f.Model, chair)!.Id);
        Assert.Equal(0, f.Bounds(chair).Min.Z, 6);
        // The element itself (picked inside its group) back to the first floor.
        f.Run("element.moveToStorey", new JsonObject { ["ids"] = new JsonArray(chair), ["storeyId"] = first });
        Assert.Equal(first, Spatial.StoreyOf(f.Model, chair)!.Id);
        Assert.Equal(3, f.Bounds(chair).Min.Z, 6);
    }

    [Fact]
    public void An_imported_mesh_group_is_copied_to_another_storey_but_an_IFC_reference_is_not()
    {
        var f = new Fixture();
        var group = TwoCubes(f, "chairs.obj");
        var first = Upper(f);
        var r = f.Run("element.copyToStoreys", new JsonObject { ["ids"] = new JsonArray(group), ["storeyIds"] = new JsonArray(first) })!;
        var copies = r["ids"]!.AsArray().Select(x => (string)x!).Where(id => f.Model.Get(id)!.Class != Groups.Class).ToList();
        Assert.Equal(2, copies.Count);
        Assert.All(copies, c => Assert.Equal(first, Spatial.StoreyOf(f.Model, c)!.Id));
        // The copies stand on the first floor (raised with the level), a group of their own; the originals stay.
        Assert.All(copies, c => Assert.Equal(3, f.Bounds(c).Min.Z, 6));
        Assert.All(Groups.MembersOf(f.Model, group), m => Assert.Equal(0, f.Bounds(m).Min.Z, 6));
        Assert.Equal(2, Groups.All(f.Model).Count());
        // An IFC file's reference stays where the file put it.
        var member = Groups.MembersOf(f.Model, group).First();
        f.Session.Edit("mark", e =>
        {
            var x = e.Model.Get(member)!;
            var a = x.CloneAttrs();
            a["reference"] = true;
            e.Replace(x.With(attrs: a));
        });
        var ex = Assert.Throws<CommandException>(() => f.Run("element.copyToStoreys", new JsonObject { ["ids"] = new JsonArray(member), ["storeyIds"] = new JsonArray(first) }));
        Assert.Contains("reference from an IFC file", ex.Message);
    }

    [Fact]
    public void A_duplicated_storey_copies_an_imported_mesh_group_as_a_group_and_skips_an_IFC_reference()
    {
        // Decision 4302: storey.duplicate left every stored body behind; a mesh's goes as Copy to storeys takes it, an IFC reference stays.
        var f = new Fixture();
        var ground = f.Storey;
        var wall = f.Wall(0, 5, 4, 5);
        var desk = TwoCubes(f, "desk.obj");
        var refGroup = TwoCubes(f, "ref.obj");
        var refs = Groups.MembersOf(f.Model, refGroup).ToList();
        f.Session.Edit("mark", e =>
        {
            foreach (var id in refs)
            {
                var x = e.Model.Get(id)!;
                var a = x.CloneAttrs();
                a["reference"] = true;
                e.Replace(x.With(attrs: a));
            }
        });
        var members = Groups.MembersOf(f.Model, desk).ToList();
        var before = f.Model.Entities.Count();
        var groupsBefore = Groups.All(f.Model).Count();

        var r = f.Run("storey.duplicate", new JsonObject { ["id"] = ground })!;
        var copy = (string)r["id"]!;
        var on = f.Model.RelatedOf(copy, IfcClass.RelContainedInSpatialStructure).ToList();
        Assert.Single(on, e => e.Class == IfcClass.Wall);
        var bodies = on.Where(StoredBodies.Has).ToList();
        Assert.Equal(2, bodies.Count);
        Assert.DoesNotContain(bodies, b => members.Contains(b.Id) || refs.Contains(b.Id));
        // Raised by the levels' difference (the ground floor is 3 m high), a group of their own named as the original.
        Assert.All(bodies, b => Assert.Equal(3, f.Bounds(b.Id).Min.Z, 6));
        var twin = Assert.Single(Groups.All(f.Model), g => g.Id != desk && g.Id != refGroup);
        Assert.Equal(f.Model.Get(desk)!.Name, twin.Name);
        Assert.Equal(bodies.Select(b => b.Id).Order(), Groups.MembersOf(f.Model, twin.Id).Order());
        Assert.Contains(twin.Id, r["copied"]!.AsArray().Select(x => (string)x!));
        Assert.Equal(groupsBefore + 1, Groups.All(f.Model).Count());
        // The originals are untouched: same ids, same storey, same place, same group.
        Assert.Equal(members, Groups.MembersOf(f.Model, desk).ToList());
        Assert.All(members, m => Assert.Equal(ground, Spatial.StoreyOf(f.Model, m)!.Id));
        Assert.All(members, m => Assert.Equal(0, f.Bounds(m).Min.Z, 6));
        Assert.Equal(ground, Spatial.StoreyOf(f.Model, wall)!.Id);
        // The IFC references stay where the file put them, reported as skipped.
        Assert.Equal(refs.Order(), r["skipped"]!.AsArray().Select(x => (string)x!["id"]!).Order());
        Assert.All(r["skipped"]!.AsArray(), x => Assert.Equal("reference", (string)x!["why"]!));
        Assert.All(refs, m => Assert.Equal(ground, Spatial.StoreyOf(f.Model, m)!.Id));
        Assert.Equal(2, Groups.MembersOf(f.Model, refGroup).Count());
        // One undo step.
        f.Session.Undo();
        Assert.Equal(before, f.Model.Entities.Count());
    }
}
