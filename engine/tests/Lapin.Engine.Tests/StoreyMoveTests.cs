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
}
