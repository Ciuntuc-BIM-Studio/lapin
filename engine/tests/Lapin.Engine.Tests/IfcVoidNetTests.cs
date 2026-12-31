using System.Text;
using System.Text.Json.Nodes;
using Lapin.Architecture;
using Lapin.Furniture;
using Lapin.Geometry;
using Lapin.Ifc;
using Lapin.Model;
using Lapin.Package;
using Lapin.Platform;
using Lapin.Protocol;

namespace Lapin.Engine.Tests;

/// <summary>
/// The LEPT template's acceptance tests (forum topic 612, reported and first patched by Trauma): a wall's net quantities and its
/// IFC body. The IFC export writes each wall uncut and its openings as voids; a reader measuring the voided body (IfcOpenShell's
/// NetVolume check) must find the native net volume, within 0.0001 m³ a wall: a door's reveals and rebates cut as the body is cut,
/// the lintel over it kept. A cut that cannot run (no boolean library) never gives the gross volume as the net one. The numbers are
/// his (Minimo, Dois), made again here with his wall type PAR-EXT-01 (10 × 4 × 0.325 m, 13 m³) and door type PTA-INT-01.
/// </summary>
public class IfcVoidNetTests : IDisposable
{
    readonly string _dir = Directory.CreateTempSubdirectory("lapin-ifc-void-net").FullName;
    public void Dispose() => Directory.Delete(_dir, true);

    const double Tolerance = 1e-4;

    /// <summary>PAR-EXT-01: thin render, EPS, adhesive, a 0.2 m brick core, gypsum plaster; 0.325 m.</summary>
    static string Etics(Fixture f) => f.Type("PAR-EXT-01", ("Reinforced render", 0.005, false), ("EPS", 0.1, false), ("Adhesive mortar", 0.005, false),
        ("Hollow brick", 0.2, true), ("Gypsum plaster", 0.015, false));

    /// <summary>PTA-INT-01: an interior swing door 0.80 × 2.10 m, its frame 50 × 100 mm, a 20 mm threshold.</summary>
    static string Door(Fixture f) => (string)f.Run("architecture.createJoineryType", new JsonObject
    {
        ["spec"] = new JsonObject
        {
            ["kind"] = "door", ["name"] = "PTA-INT-01", ["mark"] = "PTA-INT-01", ["width"] = 0.8, ["height"] = 2.1, ["sillHeight"] = 0,
            ["frame"] = new JsonObject { ["depth"] = 0.1, ["width"] = 0.05, ["mullion"] = 0.06, ["transom"] = 0.06, ["offset"] = 0 },
            ["sash"] = new JsonObject { ["width"] = 0.1, ["depth"] = 0.06, ["leafThickness"] = 0.04, ["glassThickness"] = 0.024 },
            ["columns"] = new JsonArray(1), ["rows"] = new JsonArray(1),
            ["panels"] = new JsonArray(new JsonObject { ["col"] = 0, ["row"] = 0, ["operation"] = "swing-left", ["colSpan"] = 1, ["rowSpan"] = 1, ["glazed"] = false }),
            ["board"] = new JsonObject { ["interior"] = 0, ["exterior"] = 0 }, ["threshold"] = 0.02, ["isExternal"] = false, ["isDoor"] = true,
            ["colors"] = new JsonObject { ["frame"] = "#e8e8e8", ["glass"] = "#9cc8e8", ["leaf"] = "#c8a27a" },
        },
    })!["id"]!;

    static string Wall(Fixture f, string type, double y = 0) =>
        (string)f.Run("architecture.addWall", new JsonObject { ["storeyId"] = f.Storey, ["typeId"] = type, ["x1"] = 0, ["y1"] = y, ["x2"] = 10, ["y2"] = y, ["height"] = 4, ["join"] = false })!["id"]!;

    static double Q(Fixture f, string id, string set, string name = "NetVolume") =>
        f.Session.Quantities(id).Where(q => q.Name == set).SelectMany(q => q.Quantities).Where(q => q.Name == name).Sum(q => q.Value);

    static double Net(Fixture f, string wall) => Q(f, wall, "Qto_WallBaseQuantities");

    byte[] Export(Fixture f, IfcExportOptions? o = null) => IfcExport.Bytes(f.Session, "t.ifc", o ?? new IfcExportOptions()).Bytes;

    /// <summary>
    /// Each IfcWall's Qto_WallBaseQuantities NetVolume and its body less its openings (each body item cut by every opening voiding
    /// the wall, as IfcOpenShell's checker measures it), read back from the file.
    /// </summary>
    internal static Dictionary<string, (double Qto, double Body, double Voids)> Read(byte[] bytes)
    {
        var model = new IfcModel(StepFile.Read(bytes));
        var ops = new Lapin.Booleans.ManifoldBooleans();
        Solid S(MeshBuilder mb) { var w = mb.Welded(); return SolidFromMesh.Build(w.V, w.T) ?? throw new InvalidOperationException("An open mesh in the file."); }
        var o = new Dictionary<string, (double, double, double)>();
        foreach (var p in model.Products.Where(p => p.Class is "IfcWall" or "IfcWallStandardCase"))
        {
            var qto = model.QuantitiesSi(p.Id).Where(q => q.Set == "Qto_WallBaseQuantities" && q.Name == "NetVolume").Select(q => q.Value).DefaultIfEmpty(double.NaN).First();
            var (body, openings) = model.Shape(p.Id);
            var cutters = openings.Select(S).ToList();
            var net = body.Sum(b => S(b.Mesh) is var s && cutters.Count == 0 ? Measure.Volume(s) : ops.Difference(s, cutters) is { } c ? Measure.Volume(c) : 0);
            o[p.GlobalId] = (qto, net, cutters.Sum(Measure.Volume));
        }
        return o;
    }

    /// <summary>Every wall's voided IFC body is its native net volume, within 0.0001 m³.</summary>
    static void Matches(Fixture f, byte[] ifc)
    {
        var read = Read(ifc);
        foreach (var w in f.Model.OfClass(IfcClass.Wall))
        {
            var (qto, body, _) = read[w.Id];
            Assert.Equal(Net(f, w.Id), qto, 9);
            Assert.True(Math.Abs(qto - body) <= Tolerance, $"„{w.Name}”: NetVolume {qto:0.########} m³, its voided IFC body {body:0.########} m³.");
        }
    }

    [Fact]
    public void Minimo_a_door_with_rebates_takes_out_of_the_ifc_body_what_it_takes_out_of_the_wall_and_the_lintel_stays()
    {
        var f = new Fixture(new ArchitectureModule());
        var type = Etics(f);
        var intact = Wall(f, type);
        var wall = Wall(f, type, 5);
        var door = (string)f.Run("architecture.addDoor", new JsonObject { ["wallId"] = wall, ["along"] = 5, ["typeId"] = Door(f) })!["id"]!;

        Assert.Equal(13, Q(f, intact, "Qto_WallBaseQuantities", "GrossVolume"), 9);
        Assert.Equal(13, Net(f, intact), 9);
        Assert.Equal(13, Q(f, wall, "Qto_WallBaseQuantities", "GrossVolume"), 9);
        // His reference: 12.36891775 m³ in layers, 0.075 m³ of lintel; a plain 0.80 × 2.10 deduction would leave 12.454 m³.
        Assert.Equal(12.44391775, Net(f, wall), 8);
        Assert.Equal(12.36891775, Q(f, wall, "Lapin_WallLayerQuantities"), 8);
        Assert.Equal(0.075, Q(f, wall, "Qto_BeamBaseQuantities"), 8);

        var ifc = Export(f);
        Matches(f, ifc);
        // The void is more than the door's box (its reveals and rebates), and its GlobalId the opening's, at every export.
        var opening = Openings.OpeningOf(f.Model, door)!;
        var read = Read(ifc)[wall];
        Assert.True(read.Voids > 0.8 * 2.1 * 0.325 + 0.01);
        Assert.Contains($"IFCOPENINGELEMENT('{opening.Id}'", Encoding.UTF8.GetString(ifc));
        Assert.Equal(Encoding.UTF8.GetString(ifc).Split('\n').Where(l => l.Contains("IFCOPENINGELEMENT(")).Select(l => l[(l.IndexOf('=') + 1)..]),
            Encoding.UTF8.GetString(Export(f)).Split('\n').Where(l => l.Contains("IFCOPENINGELEMENT(")).Select(l => l[(l.IndexOf('=') + 1)..]));
        Assert.DoesNotContain(IfcExport.Bytes(f.Session, "t.ifc", new IfcExportOptions()).Result.Notes, n => n.Contains("nominal box"));
    }

    [Fact]
    public void Minimo_the_same_in_one_body_and_with_the_lintels_as_beams_of_their_own()
    {
        var f = new Fixture(new ArchitectureModule());
        var wall = Wall(f, Etics(f));
        f.Run("architecture.addDoor", new JsonObject { ["wallId"] = wall, ["along"] = 5, ["typeId"] = Door(f) });
        Matches(f, Export(f, new IfcExportOptions(Detail: "simple")));
        // The lintel an IfcBeam LINTEL: under the wall over its parts (its body theirs, the lintel's among them) ...
        Matches(f, Export(f, new IfcExportOptions(LintelBeams: true)));
        // ... or beside the wall's one body: the wall's body less its voids and the beam make the net volume.
        var ifc = Export(f, new IfcExportOptions(Detail: "simple", LintelBeams: true));
        var (qto, body, _) = Read(ifc)[wall];
        var model = new IfcModel(StepFile.Read(ifc));
        var beams = model.Products.Where(p => p.Class == "IfcBeam").Sum(p => model.Shape(p.Id).Body.Sum(b => b.Mesh.Welded() is var w ? Measure.Volume(SolidFromMesh.Build(w.V, w.T)!) : 0));
        Assert.Equal(0.075, beams, 6);
        Assert.True(Math.Abs(qto - (body + beams)) <= Tolerance, $"NetVolume {qto}, wall body {body} + beams {beams}");
    }

    [Fact]
    public void Dois_two_bare_openings_inserted_moved_widened_saved_reopened_and_deleted()
    {
        var f = new Fixture(new ArchitectureModule());
        var wall = Wall(f, Etics(f));
        string Add(double along) => (string)f.Run("architecture.addWallOpening", new JsonObject { ["wallId"] = wall, ["along"] = along, ["width"] = 0.8, ["height"] = 2.1 })!["id"]!;
        Assert.Equal(13, Net(f, wall), 9);
        var a = Add(2);
        Assert.Equal(12.454, Net(f, wall), 8);
        f.Run("architecture.moveOpening", new JsonObject { ["id"] = a, ["along"] = 3 });
        Assert.Equal(12.454, Net(f, wall), 8);
        f.Run("architecture.updateWallOpening", new JsonObject { ["id"] = a, ["width"] = 1.0 });
        Assert.Equal(12.3175, Net(f, wall), 8);
        var b = Add(7);
        Assert.Equal(11.7715, Net(f, wall), 8);
        Matches(f, Export(f));

        using var ms = new MemoryStream();
        ProjectPackage.Write(f.Session, ms);
        var g = new Fixture(new ArchitectureModule());
        var content = LapinPackage.Read(new MemoryStream(ms.ToArray()));
        g.Session.Load(content.Entities, content.Relations, null, content.Classes);
        Assert.Equal(11.7715, Net(g, wall), 8);
        Matches(g, Export(g));
        g.Run("element.delete", new JsonObject { ["id"] = b });
        Assert.Equal(12.3175, Net(g, wall), 8);
        g.Run("element.delete", new JsonObject { ["id"] = a });
        Assert.Equal(13, Net(g, wall), 9);
        Matches(g, Export(g));
    }

    [Fact]
    public void A_curved_wall_a_leaning_wall_and_overlapping_doors_keep_the_native_net_volume_in_ifc()
    {
        var f = new Fixture(new ArchitectureModule());
        var type = Etics(f);
        var door = Door(f);
        // A quarter circle of radius 5 with the door in its middle.
        var arc = (string)f.Run("architecture.addWall", new JsonObject { ["storeyId"] = f.Storey, ["typeId"] = type, ["x1"] = 5, ["y1"] = 20, ["x2"] = 0, ["y2"] = 25, ["arc"] = -5 * (1 - Math.Cos(Math.PI / 4)), ["height"] = 3, ["join"] = false })!["id"]!;
        f.Run("architecture.addDoor", new JsonObject { ["wallId"] = arc, ["along"] = PathCurve.Of(f.Model.Get(arc)!).Length / 2, ["typeId"] = door });
        // Leaning 8°, with a door.
        var leaning = Wall(f, type, 10);
        f.Run("element.update", new JsonObject { ["ids"] = new JsonArray(leaning), ["attrs"] = new JsonObject { [WallLean.Key] = 8 } });
        f.Run("architecture.addDoor", new JsonObject { ["wallId"] = leaning, ["along"] = 5, ["typeId"] = door });
        Assert.NotNull(WallLean.Of(f.Model, f.Model.Get(leaning)!));
        // Two doors whose reveals come within a few centimetres, and a bare opening crossing a third door's head.
        var close = Wall(f, type, 15);
        f.Run("architecture.addDoor", new JsonObject { ["wallId"] = close, ["along"] = 3, ["typeId"] = door });
        f.Run("architecture.addDoor", new JsonObject { ["wallId"] = close, ["along"] = 3.93, ["typeId"] = door });
        // Each door cut (its box alone is 0.546 m³; a curved wall's gross volume is along its reference line).
        foreach (var w in new[] { arc, leaning, close })
            Assert.True(Q(f, w, "Qto_WallBaseQuantities", "GrossVolume") - Net(f, w) > 0.3, $"{f.Model.Get(w)!.Name}: gross {Q(f, w, "Qto_WallBaseQuantities", "GrossVolume")}, net {Net(f, w)}");
        Assert.All(new[] { arc, leaning, close }, w => Assert.Empty(f.Session.Geometry(w)!.Diagnostics ?? []));
        Matches(f, Export(f));
    }

    [Fact]
    public void Without_the_boolean_library_the_net_quantities_are_left_out_and_the_export_says_its_voids_are_boxes()
    {
        var s = new Session(ModuleCatalog.Create([new ArchitectureModule()]).WithoutBooleans(), new ProductManifest("test", "Test", ["core", "architecture"]));
        var f = new Fixture(new ArchitectureModule());
        // The same model, in a session with no boolean library (his Linux run without manifold, where gross came out as net).
        var wall = Wall(f, Etics(f));
        f.Run("architecture.addDoor", new JsonObject { ["wallId"] = wall, ["along"] = 5, ["typeId"] = Door(f) });
        s.Load(f.Model.Entities.ToList(), f.Model.Relations.ToList(), null);
        Assert.Null(s.Catalog.Get<ISolidBooleans>());
        var g = s.Geometry(wall)!;
        Assert.True(g.CutsMissing);
        Assert.Contains(g.Diagnostics!, d => d.Contains("boolean library") && d.Contains("net quantities are left out"));
        var sets = s.Quantities(wall);
        var baseQ = sets.Single(q => q.Name == "Qto_WallBaseQuantities").Quantities;
        Assert.Equal(13, baseQ.Single(q => q.Name == "GrossVolume").Value, 9);
        Assert.DoesNotContain(sets.SelectMany(q => q.Quantities), q => q.Name.StartsWith("Net", StringComparison.Ordinal));
        // With the library, nothing is missing.
        Assert.False(f.Session.Geometry(wall)!.CutsMissing);

        // The export does not fail: the void is the door's box, said once.
        var (bytes, result) = IfcExport.Bytes(s, "t.ifc", new IfcExportOptions());
        Assert.Contains(result.Warnings!, w => w.Contains("nominal box") && w.Contains("boolean library"));
        var text = Encoding.UTF8.GetString(bytes);
        Assert.Contains("IFCOPENINGELEMENT(", text);
        Assert.DoesNotContain("'NetVolume'", text.Split('\n').Where(l => l.Contains("Qto_WallBaseQuantities")).Aggregate("", (a, l) => a + l));
    }

    [Fact]
    public void An_element_built_of_parts_in_several_materials_gets_a_constituent_set_and_a_reference_body_none()
    {
        var f = new Fixture(new ArchitectureModule(), new FurnitureModule());
        // A grid ceiling: tiles of mineral fibre on a steel grid.
        var ceiling = (string)f.Run("architecture.addCeiling", new JsonObject
        {
            ["storeyId"] = f.Storey, ["points"] = new JsonArray(new JsonArray(0, 0), new JsonArray(3.6, 0), new JsonArray(3.6, 4.8), new JsonArray(0, 4.8)), ["height"] = 2.6,
        })!["id"]!;
        // A desk of walnut with sage fronts.
        var desk = (string)f.Run("furniture.createType", new JsonObject
        {
            ["kind"] = "casework", ["preset"] = "desk", ["name"] = "Desk",
            ["spec"] = new JsonObject { ["width"] = 1.4, ["materials"] = new JsonObject { ["body"] = "Walnut veneer", ["fronts"] = "Sage lacquer" } },
        })!["id"]!;
        var placed = (string)f.Run("furniture.place", new JsonObject { ["storeyId"] = f.Storey, ["typeId"] = desk, ["x"] = 1, ["y"] = 1, ["against"] = false })!["id"]!;
        // A reference body of two colours, from a file: kept as its file had it, with no material.
        var refId = GlobalId.New();
        f.Session.Edit("reference", e =>
        {
            var box = Tessellator.Tessellate(Prism.Box(new Vec3(8.5, 0.5, 0.5), 1, 1, 1)!);
            var v = Enumerable.Range(0, box.Positions.Length / 3).Select(i => new Vec3(box.Positions[i * 3], box.Positions[i * 3 + 1], box.Positions[i * 3 + 2])).ToList();
            var t = Enumerable.Range(0, box.Indices.Length / 3).Select(i => (box.Indices[i * 3], box.Indices[i * 3 + 1], box.Indices[i * 3 + 2])).ToList();
            e.Add(new Entity(refId, "IfcFurniture", "Reference", new JsonObject { [StoredBodies.Key] = StoredBodies.Write([("A", "#ff0000", v, t), ("B", "#00ff00", [.. v.Select(p => p + new Vec3(2, 0, 0))], t)]) }));
            e.AddRelation(new Relation(e.NewId(), IfcClass.RelContainedInSpatialStructure, f.Storey, [refId]));
        });
        Assert.True(f.Session.Geometry(ceiling)!.Parts.Select(p => p.Material).Distinct().Count() > 1);
        Assert.True(f.Session.Geometry(placed)!.Parts.Select(p => p.Material).OfType<string>().Distinct().Count() > 1);

        var file = StepFile.Read(Export(f));
        string? Material(string gid)
        {
            var e = file.Rooted.First(x => x[0] as string == gid);
            var rel = file.OfType("IFCRELASSOCIATESMATERIAL").FirstOrDefault(r => r[4] is IReadOnlyList<object?> l && l.OfType<StepRef>().Any(x => x.Id == e.Id));
            return rel == null ? null : file.Get(rel[5])!.Type;
        }
        Assert.Equal("IFCMATERIALCONSTITUENTSET", Material(ceiling));
        Assert.Equal("IFCMATERIALCONSTITUENTSET", Material(placed));
        Assert.Null(Material(refId));
        var set = file.OfType("IFCMATERIALCONSTITUENTSET").First(x => file.OfType("IFCRELASSOCIATESMATERIAL").Any(r => r[5] is StepRef s && s.Id == x.Id
            && r[4] is IReadOnlyList<object?> l && l.OfType<StepRef>().Any(y => file.Get(y)?[0] as string == placed)));
        var names = ((IReadOnlyList<object?>)set[2]!).OfType<StepRef>().Select(c => file.Get(file.Get(c)![2])![0] as string).ToHashSet();
        Assert.Contains("Walnut veneer", names);
        Assert.Contains("Sage lacquer", names);
    }
}
