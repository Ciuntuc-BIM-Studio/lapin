using System.Text;
using System.Text.Json.Nodes;
using System.Xml.Linq;
using Lapin.Mesh;
using Xunit;

namespace Lapin.Engine.Tests;

/// <summary>Tests for Cluster C9: Real 3D instancing in glTF/USD/COLLADA (Amânate #42) + Blender LiveSync (Forum #319).</summary>
public sealed class ClusterC9Tests
{
    static MeshScene RepeatedBoxScene(int count)
    {
        var mat = new MeshMaterial("Concrete", 0.7f, 0.7f, 0.7f, 1f, null);
        var elements = new List<MeshElement>();
        for (var i = 0; i < count; i++)
        {
            float ox = i * 3.0f;
            float[] pos =
            [
                ox, 0, 0,
                ox + 1, 0, 0,
                ox + 1, 1, 0,
                ox, 1, 0,
            ];
            float[] nrm =
            [
                0, 0, 1,
                0, 0, 1,
                0, 0, 1,
                0, 0, 1,
            ];
            int[] idx = [0, 1, 2, 0, 2, 3];
            var part = new MeshPart(0, pos, nrm, idx);
            elements.Add(new MeshElement($"col-{i}", "IfcColumn", "ColumnType", $"Column {i}", [part], []));
        }
        // Add one unique element with a different size so we verify mixed instanced + unique handling.
        var uniquePart = new MeshPart(0, [0, 10, 0, 4, 10, 0, 4, 12, 0], [0, 0, 1, 0, 0, 1, 0, 0, 1], [0, 1, 2]);
        elements.Add(new MeshElement("slab-0", "IfcSlab", "SlabType", "Unique Slab", [uniquePart], []));

        var group = new MeshGroup("storey-0", "IfcBuildingStorey", "Ground", 0, elements);
        return new MeshScene("TestProject", "Building", [group], [mat], (0, 0, 0), []);
    }

    [Fact]
    public void Gltf_DeduplicatesRepeatedElementsIntoOneSharedMesh()
    {
        var scene = RepeatedBoxScene(5);
        var inst = MeshInstancing.Analyze(scene);
        Assert.Single(inst.Prototypes);
        Assert.Equal(5, inst.Instances.Count);

        var gltfJson = Encoding.UTF8.GetString(GltfWriter.Gltf(scene));
        var doc = JsonNode.Parse(gltfJson)!.AsObject();
        var meshes = doc["meshes"]!.AsArray();
        // 1 shared prototype mesh for the 5 columns + 1 unique mesh for the slab = 2 total (instead of 6).
        Assert.Equal(2, meshes.Count);

        var nodes = doc["nodes"]!.AsArray();
        var translated = nodes.Count(n => n!["translation"] is JsonArray);
        // 4 of the 5 columns have non-zero X translation (0, 3, 6, 9, 12).
        Assert.Equal(4, translated);
    }

    [Fact]
    public void Collada_SharesSingleGeometryAcrossRepeatedInstances()
    {
        var scene = RepeatedBoxScene(5);
        var daeXml = Encoding.UTF8.GetString(ColladaWriter.Dae(scene));
        var xdoc = XDocument.Parse(daeXml);
        XNamespace ns = "http://www.collada.org/2005/11/COLLADASchema";

        var geometries = xdoc.Descendants(ns + "geometry").ToList();
        Assert.Equal(2, geometries.Count); // p0 (shared) + g0 (unique)

        var instanceGeos = xdoc.Descendants(ns + "instance_geometry")
            .Where(x => (string?)x.Attribute("url") == "#p0")
            .ToList();
        Assert.Equal(5, instanceGeos.Count);
    }

    [Fact]
    public void Usd_EmitsInstanceableReferencesToSharedPrototype()
    {
        var scene = RepeatedBoxScene(5);
        var usda = Encoding.UTF8.GetString(UsdWriter.Usda(scene));

        Assert.Contains("over \"_Prototypes\"", usda);
        Assert.Contains("def Xform \"Proto_0\"", usda);
        Assert.Contains("instanceable = true", usda);
        Assert.Contains("prepend references = </TestProject/_Prototypes/Proto_0>", usda);
        var count = usda.Split("instanceable = true").Length - 1;
        Assert.Equal(5, count);
    }

    [Fact]
    public void BlenderSync_WritesGlbAndManifestAtomically()
    {
        var f = new Fixture();
        f.Wall(0, 0, 4, 0, height: 3.0);

        var dir = Path.Combine(Path.GetTempPath(), "lapin-blender-sync-test-" + Guid.NewGuid().ToString("N"));
        try
        {
            var obj = BlenderSync.Write(f.Session, dir);
            var glbPath = (string)obj["glbPath"]!;
            var manifestPath = (string)obj["manifestPath"]!;

            Assert.True(File.Exists(glbPath));
            Assert.True(new FileInfo(glbPath).Length > 100);
            Assert.True(File.Exists(manifestPath));

            var manifest = JsonNode.Parse(File.ReadAllText(manifestPath))!.AsObject();
            Assert.Equal("lapin-live.glb", (string?)manifest["file"]);
            Assert.True((int?)manifest["elements"] >= 1);
        }
        finally
        {
            if (Directory.Exists(dir)) Directory.Delete(dir, true);
        }
    }
}
