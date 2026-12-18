using System.Text.Json.Nodes;
using Lapin.Architecture;
using Lapin.Architecture.Shell;
using Lapin.Architecture.SpaceLayout;
using Lapin.Drafting;
using Lapin.Model;
using Lapin.Platform;
using Lapin.Scripting;
using Lapin.Studio;

namespace Lapin.Engine.Tests;

/// <summary>
/// A notebook that builds a house through a shell, run again (decision 3895): the house and the shell are the shell's, not a
/// cell's outputs. A Run all again does not delete them (the shell's guard, decision 3841, would refuse it): the cell that gets
/// the shell by name finds it, its build updates the house in place with the same GlobalIds, and nothing is made twice. A cell
/// that makes a plain wall still replaces it (decision 3502).
/// </summary>
public sealed class ShellNotebookRerunTests
{
    static readonly object Kernel = new();
    const string Source = "project:house.py";

    static Fixture New()
    {
        var f = new Fixture(new ArchitectureModule(), new DraftingModule(), new StudioModule(), new ScriptingModule());
        var first = Spatial.Storeys(f.Model).First();
        f.Run("storey.update", new JsonObject { ["id"] = first.Id, ["name"] = "P", ["elevation"] = 0, ["height"] = 3 });
        foreach (var extra in Spatial.Storeys(f.Model).Skip(1).ToList()) f.Run("element.delete", new JsonObject { ["ids"] = new JsonArray(extra.Id) });
        return f;
    }

    static readonly string[] CellIds = ["prepare", "body", "knives", "build", "wall"];

    static JsonObject Outputs(params string[] cells) =>
        new() { ["source"] = Source, ["cells"] = new JsonArray([.. cells.Select(c => (JsonNode)new JsonObject { ["id"] = c, ["mode"] = "replace" })]) };

    /// <summary>A Run all as the kernel makes it: one step, <c>doc.cell</c> before each cell, the notebook's own get-or-create pattern.</summary>
    static (string Shell, string Wall, JsonObject Begun) RunAll(Fixture f, double knifeAt = 4)
    {
        f.Session.Connection = Kernel;
        try
        {
            var begun = f.Session.BeginCells("house", Outputs(CellIds), out _);
            f.Session.MarkCell("prepare");
            if (!f.Model.OfClass(IfcClass.Grid).Any()) f.Run("drafting.makeGrid", new JsonObject { ["x"] = new JsonArray(6, 6), ["y"] = new JsonArray(9) });
            f.Session.MarkCell("body");
            var shell = f.Model.OfClass(ShellModel.Class).FirstOrDefault(s => s.Name == "Casa")?.Id
                ?? (string)f.Run("architecture.createShell", new JsonObject { ["name"] = "Casa" })!["id"]!;
            f.Session.MarkCell("knives");
            var storey = Spatial.Storeys(f.Model).First().Id;
            var knives = f.Model.Get(shell)!.Attrs["knives"] as JsonArray ?? [];
            if (!knives.Any(k => (string?)k?["id"] == "k1"))
                f.Run("architecture.editShell", new JsonObject { ["id"] = shell, ["op"] = new JsonObject { ["op"] = "knife", ["id"] = "k1", ["dir"] = "y", ["at"] = knifeAt, ["storeyId"] = storey } });
            else f.Run("architecture.editShell", new JsonObject { ["id"] = shell, ["op"] = new JsonObject { ["op"] = "moveKnife", ["id"] = "k1", ["to"] = knifeAt } });
            f.Session.MarkCell("build");
            Assert.True((bool)f.Run("architecture.applyShell", new JsonObject { ["id"] = shell })!["upToDate"]!);
            f.Session.MarkCell("wall");
            var wall = (string)f.Run("architecture.addWall", new JsonObject { ["storeyId"] = storey, ["x1"] = 20, ["y1"] = 0, ["x2"] = 25, ["y2"] = 0 })!["id"]!;
            f.Session.Commit();
            return (shell, wall, begun);
        }
        finally { f.Session.Connection = null; }
    }

    static Dictionary<string, string> Built(Fixture f, string shell) =>
        Shells.BuiltBy(f.Model, shell).ToDictionary(e => (string)e.Attrs[LayoutBuild.Key]!["key"]!, e => e.Id);

    /// <summary>
    /// Every entity but the cells' records as <c>class id name</c>, sorted: the same after a re-run means nothing deleted, made again
    /// under a new id or added. (A cell whose run made nothing new this time, the build cell, has no record left: right.)
    /// </summary>
    static List<string> Everything(Fixture f) =>
        [.. f.Model.Entities.Where(e => e.Class != ScriptOutputs.Class).Select(e => $"{e.Class} {e.Id} {e.Name}").Order()];

    static HashSet<string> Recorded(Fixture f) =>
        f.Model.OfClass(ScriptOutputs.Class).SelectMany(e => ScriptOutputs.Read(e).Created.Select(c => c.Id).Concat(ScriptOutputs.Read(e).Changes.Select(c => c.Id))).ToHashSet();

    [Fact]
    public void A_notebook_that_builds_a_shell_runs_again_with_its_house_kept_in_place_and_its_plain_wall_replaced()
    {
        var f = New();
        var (shell, wall, _) = RunAll(f);
        var built = Built(f, shell);
        var group = ShellGroups.GroupOf(f.Model, shell)!.Id;
        Assert.NotEmpty(built);
        // The house and the shell are the shell's: not recorded as any cell's outputs; the plain wall is the "wall" cell's.
        var recorded = Recorded(f);
        Assert.DoesNotContain(shell, recorded);
        Assert.DoesNotContain(group, recorded);
        Assert.All(built.Values, id => Assert.DoesNotContain(id, recorded));
        Assert.Contains(wall, recorded);
        var everything = Everything(f);

        // Run all again, the same notebook: no refusal, the same shell, the same house (same GlobalIds), nothing twice.
        var (shell2, wall2, begun) = RunAll(f);
        Assert.Equal(shell, shell2);
        Assert.Equal(built, Built(f, shell));
        Assert.Equal(group, ShellGroups.GroupOf(f.Model, shell)!.Id);
        Assert.Single(f.Model.OfClass(ShellModel.Class));
        Assert.Single(f.Model.OfClass(IfcClass.Grid));
        Assert.Equal(everything, Everything(f));
        // The plain wall was replaced as before: deleted, made again with its old id.
        Assert.True((int)begun["deleted"]! >= 1);
        Assert.Equal(wall, wall2);
        Assert.Single(f.Model.OfClass(IfcClass.Wall), w => ShellGroups.ShellOf(w) == null);

        // A value changed and Run all: the shell's build moves the knife's wall in place, keeping its id.
        var storey = Spatial.Storeys(f.Model).First().Id;
        var knifeWall = (string)f.Session.Query("architecture.readShell", new JsonObject { ["id"] = shell })!["storeys"]!.AsArray()
            .Single(s => (string?)s!["storeyId"] == storey)!["built"]!["knives"]!["k1"]!.AsArray()[0]!;
        RunAll(f, knifeAt: 5);
        Assert.Equal(5, Walls.Start(f.Model.Get(knifeWall)!).Y, 6);
        Assert.Equal(built.Keys.Order(), Built(f, shell).Keys.Order());
        Assert.All(Built(f, shell), kv => Assert.Equal(built[kv.Key], kv.Value));

        // One undo step per Run all: Undo puts the knife back, with the same ids.
        f.Session.Undo();
        Assert.Equal(4, Walls.Start(f.Model.Get(knifeWall)!).Y, 6);
        Assert.Equal(built, Built(f, shell));
    }

    [Fact]
    public void A_cell_alone_run_again_after_the_build_keeps_the_house_and_a_plain_cell_still_replaces_its_walls()
    {
        var f = New();
        var (shell, _, _) = RunAll(f);
        var built = Built(f, shell);
        // The build cell alone, run again: nothing of the house deleted, the build up to date.
        f.Session.Connection = Kernel;
        try
        {
            var begun = f.Session.BeginCells("build", new JsonObject { ["source"] = Source, ["cell"] = "build" }, out _);
            Assert.Equal(0, (int)begun["deleted"]!);
            f.Run("architecture.applyShell", new JsonObject { ["id"] = shell });
            f.Session.Commit();
        }
        finally { f.Session.Connection = null; }
        Assert.Equal(built, Built(f, shell));
        // The other cells' records are as they were: the plain wall is still the "wall" cell's.
        Assert.NotNull(ScriptOutputs.Find(f.Model, Source, "wall"));
    }

    const string Layout = """
        x: A=0, B=+4.20, C=+3.60
        y: 1=0, 2=+3.60, 3=+4.20

        living  = room Living 28 "Living room"
        kitchen = room Kitchen 12
        hall    = room Circulation 6 "Hall"
        stair   = stair
        wc      = room WC 3

        P: x@B [ y@2 [kitchen, living], y@2.40,4.80 [wc, hall, stair] ]
        """;

    [Fact]
    public void A_cell_that_builds_a_space_layout_still_replaces_it_on_a_rerun_with_the_same_GlobalIds()
    {
        // A space layout built by a cell (no shell) has no owner guard: its build stays a cell's output, deleted and made again with the
        // old ids, as before decision 3895.
        var f = new Fixture(new ArchitectureModule(), new ScriptingModule());
        List<string> Run()
        {
            f.Session.Connection = Kernel;
            try
            {
                f.Session.BeginCells("layout", new JsonObject { ["source"] = Source, ["cell"] = "layout" }, out _);
                f.Run("architecture.buildLayout", new JsonObject { ["text"] = Layout, ["name"] = "house", ["rules"] = new JsonObject { ["openingDefaults"] = false, ["stair"] = false } });
                f.Session.Commit();
            }
            finally { f.Session.Connection = null; }
            return Everything(f);
        }
        var first = Run();
        Assert.Contains(first, x => x.StartsWith("IfcWall ", StringComparison.Ordinal));
        Assert.Equal(first, Run());
        Assert.NotEmpty(ScriptOutputs.Read(ScriptOutputs.Find(f.Model, Source, "layout")!).Created);
    }
}
