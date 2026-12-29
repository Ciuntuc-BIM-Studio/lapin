using System.Text;
using System.Text.Json.Nodes;
using Lapin.Architecture;
using Lapin.Geometry;
using Lapin.Host;
using Lapin.Mesh;
using Lapin.Platform;
using Lapin.Protocol;

namespace Lapin.Engine.Tests;

/// <summary>
/// A separate link's 3D for a presenter (decision 4907): <c>project.exportMesh</c> with <c>link</c> exports the link's source placed
/// as the link stands and from the host export's origin, its elements and storeys keyed behind the link, the source's arrays untouched.
/// </summary>
public class LinkedMeshTests
{
    static MeshScene Triangle() => new("Source", "B",
        [new MeshGroup("s1", "Ground floor", "IfcBuildingStorey", 0, [new MeshElement("w1", "Wall", "IfcWall", null,
            [new MeshPart(0, [1, 0, 0, 2, 0, 0, 1, 1, 0], [1, 0, 0, 1, 0, 0, 1, 0, 0], [0, 1, 2])], [1, 0, 0, 2, 0, 0])])],
        [], (0, 0, 0), []);

    [Fact]
    public void A_linked_scene_is_turned_moved_and_raised_from_the_host_origin_with_its_ids_behind_the_link()
    {
        var source = Triangle();
        var placed = LinkedMesh.Place(source, new LinkedModels.Placement(10, 5, 90, false, 2), (1, 1, 0), (500, 600, 7), "L1", "Dome");
        var e = placed.Groups[0].Elements[0];
        var p = e.Parts[0];
        // (1, 0, 0) turned a quarter: (0, 1); at (10, 5): (10, 6); raised 2; from the host's origin (1, 1, 0): (9, 5, 2).
        Assert.Equal(9, p.Positions[0], 4);
        Assert.Equal(5, p.Positions[1], 4);
        Assert.Equal(2, p.Positions[2], 4);
        // A normal turns, it does not move.
        Assert.Equal(0, p.Normals[0], 4);
        Assert.Equal(1, p.Normals[1], 4);
        Assert.Equal(0, p.Normals[2], 4);
        Assert.Equal(9, e.Edges[0], 4);
        Assert.Equal([0, 1, 2], p.Indices);
        Assert.Equal("L1#w1", e.GlobalId);
        Assert.Equal("L1#s1", placed.Groups[0].GlobalId);
        Assert.Equal("Dome · Ground floor", placed.Groups[0].Name);
        Assert.Equal("Link Dome", placed.Project);
        Assert.Equal((500.0, 600.0, 7.0), placed.RootOffset);
        // The source's own arrays (the engine's cached build) are left as they were.
        Assert.Equal(1f, source.Groups[0].Elements[0].Parts[0].Positions[0]);
        Assert.Equal("w1", source.Groups[0].Elements[0].GlobalId);
    }

    [Fact]
    public void A_mirrored_link_turns_its_triangles_back_out()
    {
        var placed = LinkedMesh.Place(Triangle(), new LinkedModels.Placement(10, 0, 0, true, 0), (0, 0, 0), (0, 0, 0), "L1", "Dome");
        var p = placed.Groups[0].Elements[0].Parts[0];
        Assert.Equal(9, p.Positions[0], 4);
        Assert.Equal(-1, p.Normals[0], 4);
        Assert.Equal([0, 2, 1], p.Indices);
    }

    static (Fixture Host, string LinkId, string Path) Linked(double x, double y, double degrees)
    {
        var f = new Fixture(new ArchitectureModule());
        f.Wall(0, 0, 4, 0);
        f.Wall(4, 0, 4, 3);
        var path = Path.Combine(Path.GetTempPath(), $"linked-mesh-{Guid.NewGuid():N}.lapin");
        PackageFiles.Save(f.Session, path);
        var host = new Fixture(new ArchitectureModule());
        host.Wall(0, 10, 5, 10);
        var r = HotLinks.LinkSeparate(host.Session, File.ReadAllBytes(path), "dome.lapin", path, new HotLinks.Placing(x, y, degrees), out _);
        return (host, (string)r["linkId"]!, path);
    }

    [Fact]
    public void The_protocol_exports_a_link_held_apart_placed_on_the_host()
    {
        var (host, linkId, path) = Linked(20, 0, 90);
        var d = new EngineDispatcher(host.Session, PackageFiles.Create());
        var (reply, diff) = d.Handle($$$"""{"id":1,"method":"project.exportMesh","params":{"format":"usda","origin":"internal","link":"{{{linkId}}}"}}""");
        Assert.Null(diff);
        var text = Encoding.UTF8.GetString(reply);
        Assert.Contains("\"elements\":2", text);
        Assert.Contains($"\"link\":\"{linkId}\"", text);
        // The host's own export does not carry the link's walls (they are held apart): one wall.
        var (own, _) = d.Handle("""{"id":2,"method":"project.exportMesh","params":{"format":"glb"}}""");
        Assert.Contains("\"elements\":1", Encoding.UTF8.GetString(own));
        // The scene placed: the source's walls turned a quarter and moved to x 20, a USD root of their own.
        var link = host.Model.Get(linkId)!;
        var src = LinkedModels.Of(link)!;
        var (bytes, _) = MeshExport.Write(src.Session, new MeshExportOptions("usda", Origin: "internal"),
            s => LinkedMesh.Place(s, LinkedModels.Placement.Of(link), (0, 0, 0), (0, 0, 0), link.Id, link.Name));
        var usd = Encoding.UTF8.GetString(bytes);
        Assert.Contains("Link_", usd);
        var scene = LinkedMesh.Place(MeshScene.Build(src.Session, new MeshExportOptions("glb", Origin: "internal")), LinkedModels.Placement.Of(link), (0, 0, 0), (0, 0, 0), link.Id, link.Name);
        var all = scene.Groups.SelectMany(g => g.Elements).SelectMany(e => e.Parts).SelectMany(p => p.Positions.Where((_, i) => i % 3 == 0)).ToList();
        // The walls ran along x 0–4 and y 0–3: turned a quarter they run along x -3–0, moved to x 17–20.
        Assert.InRange(all.Min(), 16.5, 17.5);
        Assert.InRange(all.Max(), 19.5, 20.5);
        Assert.All(scene.Groups.SelectMany(g => g.Elements), e => Assert.StartsWith(linkId + "#", e.GlobalId));
        File.Delete(path);
    }

    [Fact]
    public void Only_a_link_is_exported_as_one()
    {
        var (host, _, path) = Linked(0, 0, 0);
        var d = new EngineDispatcher(host.Session, PackageFiles.Create());
        var (bad, _) = d.Handle("""{"id":1,"method":"project.exportMesh","params":{"format":"glb","link":"nope"}}""");
        Assert.Contains("is not a link", Encoding.UTF8.GetString(bad));
        File.Delete(path);
    }
}
