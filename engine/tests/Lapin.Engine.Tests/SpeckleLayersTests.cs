using System.Text.Json.Nodes;
using Lapin.Architecture;
using Lapin.Geometry;
using Lapin.Ifc;
using Lapin.Model;
using Lapin.Platform;
using Lapin.Speckle;
using Lapin.Structure;
using Microsoft.Extensions.DependencyInjection;
using Speckle.Objects.Data;
using Speckle.Objects.Geometry;
using Speckle.Objects.Other;
using Speckle.Sdk;
using Speckle.Sdk.Api;
using Speckle.Sdk.Models;
using Speckle.Sdk.Models.Collections;
using SMesh = Speckle.Objects.Geometry.Mesh;

namespace Lapin.Engine.Tests;

/// <summary>
/// Revit's hints through the bridge (docs/plan-speckle.md S4.2, decision 1097), no network: a wall's, floor's and roof's layers from its
/// type's compound structure (<c>Type Parameters › Structure</c>, as Revit's v3 connector writes it), exterior or top first, the core
/// where Revit says Structure, a membrane of no thickness left out; a wall's exterior on the side Revit's is (the left of its line, or
/// the right where its faces' materials say it is flipped); a curved wall from its location arc; a flat roof a deck under its covering.
/// </summary>
[Collection("Speckle SDK")]
public sealed class SpeckleLayersTests
{
    const string Server = "https://speckle.test";

    [Fact]
    public void A_compound_structure_is_read_in_its_order_its_core_where_revit_says_structure()
    {
        var l = RevitStructure.Layers([new(2, "Finish2", "Plaster", 0.0125), new(0, "Finish1", "Brick", 0.1), new(1, "Membrane", "Vapor Retarder", 0), new(3, "Structure", "Concrete", 0.2)])!;
        Assert.Equal(["Brick", "Plaster", "Concrete"], l.Select(x => x.Material));
        Assert.Equal([false, false, true], l.Select(x => x.Core));
        Assert.Equal(2, RevitStructure.IndexOf("Concrete Masonry Units (2)"));
        Assert.Null(RevitStructure.IndexOf("Plaster"));
        Assert.Null(RevitStructure.Layers([new(0, "Membrane", "Vapor Retarder", 0)]));
    }

    static (Fixture F, SpeckleModule Module) Project()
    {
        var module = new SpeckleModule();
        return (new Fixture(new ArchitectureModule(), new StructureModule(), module), module);
    }

    static Dictionary<string, object?> Layer(string function, string material, double mm) => new() { ["units"] = "mm", ["function"] = function, ["material"] = material, ["thickness"] = mm };

    /// <summary>A box's six faces as Speckle meshes in mm: the +y face in one, the rest in another (each open, together closed).</summary>
    static (SMesh Plus, SMesh Others) Faces(string app, double x0, double y0, double z0, double x1, double y1, double z1)
    {
        List<double> v = [x0, y0, z0, x1, y0, z0, x1, y1, z0, x0, y1, z0, x0, y0, z1, x1, y0, z1, x1, y1, z1, x0, y1, z1];
        var plus = new SMesh { applicationId = app + "/plus", units = "mm", vertices = [.. v], faces = [4, 3, 7, 6, 2] };
        var rest = new SMesh { applicationId = app + "/rest", units = "mm", vertices = [.. v], faces = [4, 0, 3, 2, 1, 4, 4, 5, 6, 7, 4, 0, 1, 5, 4, 4, 1, 2, 6, 5, 4, 3, 0, 4, 7] };
        return (plus, rest);
    }

    static RevitObject Wall(string app, Dictionary<string, object?> structure, double width, bool reversed = false)
    {
        var (plus, rest) = Faces(app, 0, 0, 0, 4000, width, 2800);
        var (a, b) = reversed ? (4000.0, 0.0) : (0.0, 4000.0);
        return new RevitObject
        {
            applicationId = app, name = "Basic Wall", type = "Wall-Ext", family = "Basic Wall", category = "Walls", level = "Level 1", elements = [], units = "mm",
            location = new Line { start = new Point(a, width / 2, 0, "mm"), end = new Point(b, width / 2, 0, "mm"), units = "mm" },
            displayValue = [plus, rest],
            properties = new Dictionary<string, object?> { ["Parameters"] = new Dictionary<string, object?> { ["Type Parameters"] = new Dictionary<string, object?> { ["Structure"] = structure } } },
        };
    }

    static RootCollection Version(IEnumerable<Base> objects, List<RenderMaterialProxy>? materials = null)
    {
        SpeckleSdk.Ensure();
        var list = objects.ToList();
        var root = new RootCollection { name = "Revit model", applicationId = "revit-root", elements = [new Collection { name = "Level 1", elements = list }] };
        root["levelProxies"] = new List<LevelProxy>
        {
            new() { value = new DataObject { name = "Level 1", displayValue = [], properties = new() { ["elevation"] = 0.0, ["units"] = "mm" } }, objects = [.. list.Select(o => o.applicationId!)] },
        };
        if (materials != null) root["renderMaterialProxies"] = materials;
        return root;
    }

#pragma warning disable CS0618
    static async Task<Base> RoundTrip(Base root)
    {
        var services = new ServiceCollection();
        services.AddSpeckleSdk(new Application("Lapin", SpeckleConvert.SourceApplication), "test", typeof(SMesh).Assembly);
        var ops = services.BuildServiceProvider().GetRequiredService<IOperations>();
        return await ops.DeserializeAsync(ops.Serialize(root));
    }
#pragma warning restore CS0618

    static JsonObject Receive(Fixture f, SpeckleModule module, Base root)
    {
        module.Prime(new SpeckleFetched(new SpeckleSource(Server, "p1", "m1", "Revit model", "v1", "revit"), root));
        return f.Run("speckle.receive", new JsonObject { ["projectId"] = "p1", ["modelId"] = "m1", ["versionId"] = "v1", ["recognize"] = true })!.AsObject();
    }

    static Entity ByApp(Fixture f, string app) => f.Model.Entities.Single(e => (string?)(e.Attrs[SpeckleReceive.Key] as JsonObject)?["applicationId"] == app);

    /// <summary>The y of a layer's middle on a wall along x, by its material's name.</summary>
    static double LayerY(Fixture f, Entity wall, string material)
    {
        var band = LayerSets.BandsOf(f.Model, wall.Id)!.Single(b => f.Model.Get(b.Material)?.Name == material);
        var (s, e) = (Args.TryPoint(wall.Attrs["start"])!.Value, Args.TryPoint(wall.Attrs["end"])!.Value);
        var left = (e - s).Normalized().Perp;
        return (s + left * ((band.From + band.To) / 2)).Y;
    }

    static Dictionary<string, object?> BrickWall() => new()
    {
        ["Brick (0)"] = Layer("Finish1", "Brick", 100), ["Vapor Retarder (1)"] = Layer("Membrane", "Vapor Retarder", 0),
        ["Insulation (2)"] = Layer("Insulation", "Rigid insulation", 50), ["Concrete (3)"] = Layer("Structure", "Concrete", 150), ["Plaster (4)"] = Layer("Finish2", "Plaster", 15),
    };

    [Fact]
    public async Task A_walls_layers_come_from_its_revit_type_its_exterior_on_the_left_of_its_line()
    {
        var (f, module) = Project();
        var r = Receive(f, module, await RoundTrip(Version([Wall("w1", BrickWall(), 315)])));
        var w = ByApp(f, "w1");
        Assert.True(!StoredBodies.Has(w), r["recognition"]!.ToJsonString());
        var type = f.Model.RelatingOf(w.Id, IfcClass.RelDefinesByType)!;
        var layers = LayerSets.LayersOf(f.Model, type.Id);
        Assert.Equal(["Brick", "Rigid insulation", "Concrete", "Plaster"], layers.Select(l => f.Model.Get(l.Material)!.Name));
        Assert.Equal([false, false, true, false], layers.Select(l => l.Core));
        // Revit's line runs along +x: its exterior, the brick, on its left (+y).
        Assert.True(LayerY(f, w, "Brick") > LayerY(f, w, "Plaster"));
    }

    [Fact]
    public async Task A_flipped_wall_is_read_by_its_faces_materials()
    {
        var (f, module) = Project();
        // The line runs along −x (its left −y), but the brick face is the +y one: a wall flipped in Revit, its exterior on the right.
        var wall = Wall("w1", BrickWall(), 315, reversed: true);
        var materials = new List<RenderMaterialProxy>
        {
            new() { value = new RenderMaterial { name = "Brick", diffuse = unchecked((int)0xFFAA5533), opacity = 1 }, objects = ["w1/plus"] },
            new() { value = new RenderMaterial { name = "Plaster", diffuse = unchecked((int)0xFFEEEEEE), opacity = 1 }, objects = ["w1/rest"] },
        };
        Receive(f, module, await RoundTrip(Version([wall], materials)));
        var w = ByApp(f, "w1");
        Assert.False(StoredBodies.Has(w));
        Assert.True(LayerY(f, w, "Brick") > LayerY(f, w, "Plaster"));
    }

    [Fact]
    public async Task A_flat_roof_comes_in_as_a_deck_under_its_covering_with_its_revit_layers()
    {
        var (f, module) = Project();
        var (plus, rest) = Faces("rf1", 0, 0, 3000, 6000, 4000, 3366.5);
        var roof = new RevitObject
        {
            applicationId = "rf1", name = "Roof", type = "Roof_Flat", family = "Basic Roof", category = "Roofs", level = "Level 1", elements = [], units = "mm", location = null,
            displayValue = [plus, rest],
            properties = new Dictionary<string, object?>
            {
                ["Parameters"] = new Dictionary<string, object?> { ["Type Parameters"] = new Dictionary<string, object?> { ["Structure"] = new Dictionary<string, object?>
                {
                    ["Plaster (5)"] = Layer("Finish1", "Plaster", 12.5), ["Roofing Felt (0)"] = Layer("Finish2", "Roofing Felt", 4), ["Vapor Retarder (2)"] = Layer("Membrane", "Vapor Retarder", 0),
                    ["Rigid insulation (1)"] = Layer("Insulation", "Rigid insulation", 150), ["Concrete (4)"] = Layer("Structure", "Concrete", 150), ["Screed (3)"] = Layer("Finish1", "Screed", 50),
                } } },
            },
        };
        var r = Receive(f, module, await RoundTrip(Version([roof])));
        var e = ByApp(f, "rf1");
        Assert.True(!StoredBodies.Has(e), r["recognition"]!.ToJsonString());
    }

    [Fact]
    public async Task A_curved_wall_comes_in_from_its_location_arc()
    {
        var (f, module) = Project();
        // A quarter turn of radius 5 m about the origin, 200 mm thick (4.9 to 5.1), 3 m high, faceted every 3°, its arc on its middle.
        var (r0, r1, n) = (4900.0, 5100.0, 30);
        var v = new List<double>();
        for (var i = 0; i <= n; i++)
        {
            var t = Math.PI / 2 * i / n;
            foreach (var rr in new[] { r0, r1 }) foreach (var z in new[] { 0.0, 3000 }) v.AddRange([rr * Math.Cos(t), rr * Math.Sin(t), z]);
        }
        int Ix(int i, int ring, int top) => 4 * i + 2 * ring + top;
        var faces = new List<int>();
        for (var i = 0; i < n; i++)
        {
            faces.AddRange([4, Ix(i, 0, 0), Ix(i + 1, 0, 0), Ix(i + 1, 0, 1), Ix(i, 0, 1)]);
            faces.AddRange([4, Ix(i, 1, 0), Ix(i, 1, 1), Ix(i + 1, 1, 1), Ix(i + 1, 1, 0)]);
            faces.AddRange([4, Ix(i, 0, 1), Ix(i + 1, 0, 1), Ix(i + 1, 1, 1), Ix(i, 1, 1)]);
            faces.AddRange([4, Ix(i, 0, 0), Ix(i, 1, 0), Ix(i + 1, 1, 0), Ix(i + 1, 0, 0)]);
        }
        faces.AddRange([4, Ix(0, 0, 0), Ix(0, 0, 1), Ix(0, 1, 1), Ix(0, 1, 0)]);
        faces.AddRange([4, Ix(n, 0, 0), Ix(n, 1, 0), Ix(n, 1, 1), Ix(n, 0, 1)]);
        var m = Math.Sqrt(0.5) * 5000;
        var wall = new RevitObject
        {
            applicationId = "cw", name = "Basic Wall", type = "Generic 200", family = "Basic Wall", category = "Walls", level = "Level 1", elements = [], units = "mm",
            location = new Arc { startPoint = new Point(5000, 0, 0, "mm"), midPoint = new Point(m, m, 0, "mm"), endPoint = new Point(0, 5000, 0, "mm"), units = "mm", plane = new Plane { origin = new Point(0, 0, 0, "mm"), normal = new Vector(0, 0, 1, "mm"), xdir = new Vector(1, 0, 0, "mm"), ydir = new Vector(0, 1, 0, "mm"), units = "mm" } },
            displayValue = [new SMesh { applicationId = "cw/mesh", units = "mm", vertices = v, faces = faces }],
            properties = new Dictionary<string, object?> { ["Parameters"] = new Dictionary<string, object?> { ["Type Parameters"] = new Dictionary<string, object?> { ["Structure"] = new Dictionary<string, object?> { ["Concrete (0)"] = Layer("Structure", "Concrete", 200) } } } },
        };
        var r = Receive(f, module, await RoundTrip(Version([wall])));
        var e = ByApp(f, "cw");
        Assert.True(!StoredBodies.Has(e), r["recognition"]!.ToJsonString());
        Assert.True(PathCurve.Of(e).IsArc);
        Assert.Equal(5.0, PathCurve.Of(e).Radius, 2);
    }
}
