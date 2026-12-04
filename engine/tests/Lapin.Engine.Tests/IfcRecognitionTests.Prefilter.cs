using System.Diagnostics;
using Lapin.Architecture;
using Lapin.Furniture;
using Lapin.Ifc;
using Lapin.Model;
using Lapin.Platform;
using Lapin.Structure;
using Lapin.Studio;
using static Lapin.Ifc.Step;

namespace Lapin.Engine.Tests;

/// <summary>
/// The elements no recogniser takes are not read for them (docs/plan-performance.md, S1.5): an import makes the same model whether
/// every element is offered to every recogniser or only those a recogniser takes by class (a component as furniture); a face set
/// of thousands of faces is a mesh, not a prism, as a B-rep's already was.
/// </summary>
public partial class IfcRecognitionTests
{
    string Mixed()
    {
        var x = new Foreign();
        var f = x.F;
        var wallPl = x.Place(1000, 2000, 0);
        var wall = x.Element("IFCWALL", "wall", "W1", wallPl, x.Shape(x.Box(2500, 0, 0, 5000, 300, 2800)), E("STANDARD"));
        x.Material(wall, x.Brick);
        var doorOp = x.Element("IFCOPENINGELEMENT", "door-op", "Door opening", x.Place(0, 0, 0, 0, wallPl), x.Shape(x.Box(2000, 0, 0, 900, 500, 2100)), E("OPENING"));
        var door = x.Element("IFCDOOR", "door", "D1", x.Place(0, 0, 0, 0, wallPl), x.Shape(x.Box(2000, 0, 0, 900, 100, 2100)), "2100.", "900.", E("DOOR"), E("SINGLE_SWING_RIGHT"), Null);
        f.Add("IFCRELVOIDSELEMENT", x.G("v1"), Null, Null, Null, wall, doorOp);
        f.Add("IFCRELFILLSELEMENT", x.G("f1"), Null, Null, Null, doorOp, door);
        x.Element("IFCWALL", "brep-wall", "W2", x.Place(0, 0, 0), x.Shape(BrepBox(x, 0, -3125, 0, 4000, -2875, 2800), "Brep"), E("STANDARD"));
        x.Element("IFCCOLUMN", "column", "C1", x.Place(3000, 2000, 0), x.Shape(x.Box(0, 0, 0, 300, 400, 3000, 30)), E("COLUMN"));
        // What no recogniser takes: proxies, pipes, a duct, a sanitary terminal not marked a component.
        for (var i = 0; i < 6; i++)
        {
            x.Element("IFCBUILDINGELEMENTPROXY", $"proxy{i}", $"P{i}", x.Place(10000 + i * 1000, 0, 0), x.Shape(x.Box(0, 0, 0, 400, 400, 400 + i * 100)), Null);
            x.Element("IFCPIPESEGMENT", $"pipe{i}", $"Pipe{i}", x.Place(10000 + i * 1000, 3000, 0), x.Shape(x.Box(0, 0, 0, 50, 2000, 50)), Null);
        }
        x.Element("IFCDUCTSEGMENT", "duct", "Duct", x.Place(20000, 0, 2500), x.Shape(BrepBox(x, 0, 0, 0, 3000, 400, 300), "Brep"), Null);
        var ring = Plan([(0, 0), (600, 0), (600, 200), (400, 200), (400, 400), (0, 400)], 0);
        string Basin(string key, double px, bool mark)
        {
            var e = x.Element("IFCSANITARYTERMINAL", key, "Basin:Std:" + key, x.Place(px, 8000, 0), x.Shape(TriangulatedPrism(x, ring, (0, 0, 750)), "Tessellation"), Null, E("SINK"));
            if (mark)
            {
                var src = f.Add("IFCPROPERTYSINGLEVALUE", S("Source"), Null, Step.Typed("IFCLABEL", S("Basin:Std")), Null);
                f.Add("IFCRELDEFINESBYPROPERTIES", x.G("rel-" + key), Null, Null, Null, L([e]), f.Add("IFCPROPERTYSET", x.G("ps-" + key), Null, S(IfcImport.ComponentSet), Null, L([src])));
            }
            return e;
        }
        Basin("basin-a", 1000, true);
        Basin("basin-b", 3000, true);
        Basin("basin-plain", 5000, false);
        // A round column as a face set of 100 sides, each in 41 rows: 4,102 faces, over the limit, a mesh.
        const int n = 100, rows = 41;
        var pts = new List<string>();
        for (var z = 0; z <= rows; z++) for (var i = 0; i < n; i++) pts.Add($"({R(200 * Math.Cos(2 * Math.PI * i / n))},{R(200 * Math.Sin(2 * Math.PI * i / n))},{R(z * 3000.0 / rows)})");
        int P(int z, int i) => z * n + (i % n) + 1;
        var faces = new List<string>
        {
            f.Add("IFCINDEXEDPOLYGONALFACE", "(" + string.Join(",", Enumerable.Range(0, n).Reverse().Select(i => P(0, i))) + ")"),
            f.Add("IFCINDEXEDPOLYGONALFACE", "(" + string.Join(",", Enumerable.Range(0, n).Select(i => P(rows, i))) + ")"),
        };
        for (var z = 0; z < rows; z++) for (var i = 0; i < n; i++) faces.Add(f.Add("IFCINDEXEDPOLYGONALFACE", $"({P(z, i)},{P(z, i + 1)},{P(z + 1, i + 1)},{P(z + 1, i)})"));
        var set = f.Add("IFCPOLYGONALFACESET", f.Add("IFCCARTESIANPOINTLIST3D", "(" + string.Join(",", pts) + ")"), ".T.", L(faces), Null);
        x.Element("IFCCOLUMN", "round", "Round", x.Place(30000, 0, 0), x.Shape(set, "Tessellation"), E("COLUMN"));
        return x.Write(Path.Combine(_dir, "mixed.ifc"));
    }

    static Fixture Recognisers() => new(new ArchitectureModule(), new StructureModule(), new FurnitureModule(), new StudioModule());

    /// <summary>The model an import made, every entity and relationship as text, in order.</summary>
    static List<string> Made(Fixture f) =>
        [.. f.Model.Entities.Select(e => $"{e.Id}|{e.Class}|{e.Name}|{e.Attrs.ToJsonString()}"), .. f.Model.Relations.Select(r => $"{r.Id}|{r.Class}|{r.Relating}|{string.Join(",", r.Related)}|{r.Attrs?.ToJsonString()}")];

    [Fact]
    public void Elements_no_recogniser_takes_are_not_read_for_them_and_the_import_is_the_same()
    {
        var path = Mixed();
        // Two sessions of the same project, the import's new ids from the same seed: the same file makes the same entities.
        var all = Recognisers();
        var taken = Recognisers();
        taken.Session.Load(all.Model.Entities, all.Model.Relations, null);
        IfcImportResult Import(Fixture f, IfcImportOptions? options) { using (f.Session.SeededIds(1204)) return IfcImport.Run(f.Session, path, options, out _); }
        var before = Import(all, new IfcImportOptions { OfferEveryElement = true });
        var now = Import(taken, null);
        Assert.Equal(Made(all), Made(taken));
        Assert.Equal(before.Recognized, now.Recognized);
        Assert.Equal(before.References, now.References);
        Assert.Equal(before.RecognizedByClass!.OrderBy(kv => kv.Key), now.RecognizedByClass!.OrderBy(kv => kv.Key));
        // Made natively: the walls, the column, the marked basins as furniture; the rest references.
        Assert.True(now.Recognized >= 5, $"{now.Recognized} recognised");
        Assert.Equal(2, taken.Model.OfClass(FurnitureModule.Class).Count());
        Assert.True(StoredBodies.Has(taken.Model.Get(Guid("foreign-test", "proxy0"))!));
        Assert.True(StoredBodies.Has(taken.Model.Get(Guid("foreign-test", "basin-plain"))!));
        // Furniture's recogniser declines what is not furniture without a word: no element counted "furniture given without its
        // body as a mesh" (every element it was offered was, before).
        Assert.DoesNotContain(before.Notes, n => n.Contains("furniture given without its body as a mesh"));
        Assert.DoesNotContain(now.Notes, n => n.Contains("furniture given without its body as a mesh"));
        // The round column of 4,102 faces: a mesh, not a prism, so no recogniser makes it.
        Assert.Contains(now.Skipped!.Keys, k => k.Contains("a face set of too many faces to be a prism"));
    }

    /// <summary>The same on a real file, timed (LAPIN_IFC_BENCH=/path/file.ifc, as <see cref="IfcBenchmarkTests"/>).</summary>
    [Fact]
    public void A_real_file_imports_the_same_with_the_class_prefilter_when_given()
    {
        var path = Environment.GetEnvironmentVariable("LAPIN_IFC_BENCH");
        if (string.IsNullOrEmpty(path) || !File.Exists(path)) return;
        static Fixture Six() => new(new ArchitectureModule(), new StructureModule(), new Lapin.Drafting.DraftingModule(), new Lapin.Civil.CivilModule(), new Lapin.Phases.PhasesModule(), new StudioModule(), new FurnitureModule());
        var bytes = File.ReadAllBytes(path);
        var all = Six();
        var taken = Six();
        taken.Session.Load(all.Model.Entities, all.Model.Relations, null);
        var sw = Stopwatch.StartNew();
        IfcImportResult before, now;
        using (all.Session.SeededIds(1204)) before = IfcImport.Run(all.Session, bytes, Path.GetFileName(path), new IfcImportOptions { OfferEveryElement = true }, out _);
        var tAll = sw.Elapsed.TotalSeconds;
        sw.Restart();
        using (taken.Session.SeededIds(1204)) now = IfcImport.Run(taken.Session, bytes, Path.GetFileName(path), null, out _);
        var tTaken = sw.Elapsed.TotalSeconds;
        output.WriteLine($"every element offered {tAll:0.00} s, by class {tTaken:0.00} s; recognised {now.Recognized}, references {now.References}");
        Console.WriteLine($"every element offered {tAll:0.00} s, by class {tTaken:0.00} s; recognised {now.Recognized}, references {now.References}");
        Assert.Equal(Made(all), Made(taken));
        Assert.Equal(before.Recognized, now.Recognized);
    }
}
