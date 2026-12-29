using System.Text.Json.Nodes;
using Lapin.Architecture;
using Lapin.Model;
using Lapin.Platform;
using Lapin.Scripting;

namespace Lapin.Engine.Tests;

/// <summary>
/// A notebook cell run again gives each element it makes the GlobalId of the one its last run made at the same step, not the
/// n-th id of its class in the model's order (python/examples/sagrada_familia/FINDINGS.md §13): wall openings, doors and
/// windows are kept in the model in another order than they were made, so ids went round among them on alternate runs.
/// </summary>
public sealed class ScriptOutputsHostedIdsTests
{
    static readonly object Kernel = new();
    const string Project = "project:openings.py";

    static Fixture New()
    {
        var f = new Fixture(new ArchitectureModule(), new ScriptingModule());
        f.Run("storey.create", []);
        return f;
    }

    static void RunCell(Fixture f, Action body)
    {
        f.Session.Connection = Kernel;
        try
        {
            f.Session.BeginCells("openings", new JsonObject { ["source"] = Project, ["cell"] = "c1", ["mode"] = "replace" }, out _);
            body();
            f.Session.Commit();
        }
        finally { f.Session.Connection = null; }
    }

    static string Wall(Fixture f, double y) =>
        (string)f.Run("architecture.addWall", new JsonObject { ["storeyId"] = f.Storey, ["x1"] = 200, ["y1"] = y, ["x2"] = 220, ["y2"] = y })!["id"]!;

    static string Add(Fixture f, string command, string wall, double along, string name)
    {
        var id = (string)f.Run(command, new JsonObject { ["wallId"] = wall, ["along"] = along })!["id"]!;
        f.Run("element.rename", new JsonObject { ["id"] = id, ["name"] = name });
        return id;
    }

    /// <summary>Each named element's id, by its name.</summary>
    static Dictionary<string, string> ByName(Fixture f, params string[] classes) =>
        classes.SelectMany(c => f.Model.OfClass(c)).Where(e => e.Name?.StartsWith("opening ") == true || e.Name?.StartsWith("door ") == true || e.Name?.StartsWith("window ") == true)
            .ToDictionary(e => e.Name!, e => e.Id);

    /// <summary>The opening each door or window fills, by the filler's id.</summary>
    static Dictionary<string, string> Fills(Fixture f) =>
        f.Model.Relations.Where(r => r.Class == IfcClass.RelFillsElement).SelectMany(r => r.Related.Select(x => (x, r.Relating))).ToDictionary(p => p.x, p => p.Relating);

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Two_walls_six_openings_three_runs_every_opening_keeps_its_id(bool interleaved)
    {
        var f = New();
        void Cell()
        {
            var a = Wall(f, 200);
            var b = Wall(f, 210);
            double[] at = [3, 9, 15];
            var k = 1;
            if (interleaved)
                foreach (var x in at) { Add(f, "architecture.addWallOpening", a, x, $"opening {k++}"); Add(f, "architecture.addWallOpening", b, x, $"opening {k++}"); }
            else
            {
                foreach (var x in at) Add(f, "architecture.addWallOpening", a, x, $"opening {k++}");
                foreach (var x in at) Add(f, "architecture.addWallOpening", b, x, $"opening {k++}");
            }
        }
        RunCell(f, Cell);
        var first = ByName(f, IfcClass.OpeningElement);
        Assert.Equal(6, first.Count);
        for (var run = 2; run <= 4; run++)
        {
            RunCell(f, Cell);
            Assert.Equal(first, ByName(f, IfcClass.OpeningElement));
        }
    }

    [Fact]
    public void Doors_windows_and_openings_mixed_in_two_walls_keep_their_ids_and_their_openings_ids()
    {
        var f = New();
        void Cell()
        {
            var a = Wall(f, 200);
            var b = Wall(f, 210);
            Add(f, "architecture.addWindow", a, 2, "window 1");
            Add(f, "architecture.addWallOpening", b, 4.5, "opening 1");
            Add(f, "architecture.addDoor", a, 7, "door 1");
            Add(f, "architecture.addWindow", b, 10, "window 2");
            Add(f, "architecture.addWallOpening", a, 13, "opening 2");
            Add(f, "architecture.addDoor", b, 16, "door 2");
            Add(f, "architecture.addWallOpening", a, 18, "opening 3");
            Add(f, "architecture.addWindow", a, 10, "window 3");
        }
        RunCell(f, Cell);
        string[] classes = [IfcClass.OpeningElement, IfcClass.Door, IfcClass.Window];
        var first = ByName(f, classes);
        var fills = Fills(f);
        var all = classes.SelectMany(c => f.Model.OfClass(c)).Select(e => e.Id).Order().ToList();
        Assert.Equal(8, first.Count);
        Assert.Equal(5, fills.Count);
        for (var run = 2; run <= 4; run++)
        {
            RunCell(f, Cell);
            Assert.Equal(first, ByName(f, classes));
            Assert.Equal(fills, Fills(f));
            Assert.Equal(all, classes.SelectMany(c => f.Model.OfClass(c)).Select(e => e.Id).Order().ToList());
        }
    }

    [Fact]
    public void An_opening_taken_out_of_the_cell_leaves_the_others_their_ids_and_its_own_is_not_given_to_another()
    {
        var f = New();
        void Cell(bool withSecond)
        {
            var a = Wall(f, 200);
            var b = Wall(f, 210);
            Add(f, "architecture.addWallOpening", a, 3, "opening 1");
            if (withSecond) Add(f, "architecture.addWallOpening", a, 9, "opening 2");
            Add(f, "architecture.addWallOpening", a, 15, "opening 3");
            Add(f, "architecture.addWallOpening", b, 3, "opening 4");
            Add(f, "architecture.addWallOpening", b, 9, "opening 5");
            Add(f, "architecture.addWallOpening", b, 15, "opening 6");
        }
        RunCell(f, () => Cell(true));
        RunCell(f, () => Cell(true));
        var first = ByName(f, IfcClass.OpeningElement);
        RunCell(f, () => Cell(false));
        var now = ByName(f, IfcClass.OpeningElement);
        Assert.Equal(first.Where(kv => kv.Key != "opening 2").OrderBy(kv => kv.Key), now.OrderBy(kv => kv.Key));
        Assert.Null(f.Model.Get(first["opening 2"]));
        // Run again: still the same.
        RunCell(f, () => Cell(false));
        Assert.Equal(now, ByName(f, IfcClass.OpeningElement));
    }

    [Fact]
    public void Floor_openings_between_wall_openings_keep_their_ids()
    {
        var f = New();
        JsonArray Square(double x, double y, double d) => new(new JsonArray(x, y), new JsonArray(x + d, y), new JsonArray(x + d, y + d), new JsonArray(x, y + d));
        void Cell()
        {
            var a = Wall(f, 200);
            var s1 = (string)f.Run("architecture.addSlab", new JsonObject { ["storeyId"] = f.Storey, ["points"] = Square(200, 180, 10) })!["id"]!;
            var s2 = (string)f.Run("architecture.addSlab", new JsonObject { ["storeyId"] = f.Storey, ["points"] = Square(220, 180, 10) })!["id"]!;
            var k = 1;
            foreach (var x in new[] { 1.0, 4, 7 })
            {
                Add(f, "architecture.addWallOpening", a, 2 + 2 * x, $"opening {k++}");
                foreach (var slab in new[] { s2, s1 })
                {
                    var id = (string)f.Run("architecture.addSlabOpening", new JsonObject { ["slabId"] = slab, ["points"] = Square((slab == s1 ? 200 : 220) + x, 182, 1) })!["id"]!;
                    f.Run("element.rename", new JsonObject { ["id"] = id, ["name"] = $"opening {k++}" });
                }
            }
        }
        RunCell(f, Cell);
        var first = ByName(f, IfcClass.OpeningElement);
        Assert.Equal(9, first.Count);
        for (var run = 2; run <= 4; run++)
        {
            RunCell(f, Cell);
            Assert.Equal(first, ByName(f, IfcClass.OpeningElement));
        }
    }
}
