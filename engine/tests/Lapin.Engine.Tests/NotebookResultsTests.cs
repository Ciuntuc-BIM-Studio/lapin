using System.IO.Compression;
using System.Text;
using System.Text.Json.Nodes;
using Lapin.Architecture;
using Lapin.Host;
using Lapin.Ifc;
using Lapin.Model;
using Lapin.Package;
using Lapin.Platform;
using Lapin.Protocol;
using Lapin.Scripting;

namespace Lapin.Engine.Tests;

/// <summary>
/// A notebook's result cells (docs/plan-python-notebook-2.md §1.4, decision 3503): what a cell writes with
/// <c>lapin.out</c> is kept as a <see cref="NotebookResults.Class"/> entity, written in the run's one undo step
/// (<c>scripting.writeResults</c>), saved in the package for a project's scripts and for the session only for others; it is
/// stale, worked out when asked, when its cell's code or the model changed since.
/// </summary>
public sealed class NotebookResultsTests : IDisposable
{
    readonly string _dir = Directory.CreateTempSubdirectory("lapin-notebook-results-").FullName;
    public void Dispose() => Directory.Delete(_dir, recursive: true);

    static readonly object Kernel = new();
    const string Project = "project:calc.py";
    const string CellCode = "lapin.out.value('q', 12, 'kN/m')";

    static Fixture New()
    {
        var f = new Fixture(new ArchitectureModule(), new ScriptingModule());
        f.Run("storey.create", []);
        return f;
    }

    static JsonObject Value(string name, double value, string unit = "m") => new() { ["kind"] = "value", ["name"] = name, ["value"] = value, ["unit"] = unit };

    static JsonObject Cells(string source, string cell, params (string Id, JsonArray Items)[] results) => new()
    {
        ["source"] = source,
        ["cells"] = new JsonArray(new JsonObject
        {
            ["id"] = cell, ["sha256"] = ScriptingModule.HashOf(CellCode),
            ["results"] = new JsonArray([.. results.Select(r => (JsonNode)new JsonObject { ["id"] = r.Id, ["items"] = r.Items })]),
        }),
    };

    /// <summary>One cell's run as the kernel makes it: begin with its outputs, what it does, its results written, commit.</summary>
    static void RunCell(Fixture f, string source, string cell, Action body, params (string Id, JsonArray Items)[] results)
    {
        f.Session.Connection = Kernel;
        try
        {
            f.Session.BeginCells("calc", new JsonObject { ["source"] = source, ["cell"] = cell }, out _);
            body();
            f.Run("scripting.writeResults", Cells(source, cell, results));
            f.Session.Commit();
        }
        finally { f.Session.Connection = null; }
    }

    static JsonArray Results(Fixture f, string? source = Project, JsonObject? codes = null, bool items = true)
    {
        var a = new JsonObject { ["items"] = items };
        if (source != null) a["source"] = source;
        if (codes != null) a["codes"] = codes;
        return (JsonArray)f.Session.Query("scripting.results", a)!;
    }

    static string AddWall(Fixture f, double y) =>
        (string)f.Run("architecture.addWall", new JsonObject { ["storeyId"] = f.Storey, ["x1"] = 0, ["y1"] = y, ["x2"] = 5, ["y2"] = y })!["id"]!;

    [Fact]
    public void A_cells_result_is_written_in_its_runs_step_with_its_provenance_and_undo_brings_back_the_one_before()
    {
        var f = New();
        RunCell(f, Project, "calc", () => AddWall(f, 0), ("loads", [Value("q", 12, "kN/m")]));
        var first = (JsonObject)Results(f).Single()!;
        Assert.Equal("loads", (string?)first["id"]);
        Assert.Equal("calc", (string?)first["cell"]);
        Assert.Equal("calc.py", (string?)first["script"]);
        Assert.Equal(ScriptingModule.HashOf(CellCode), (string?)first["sha256"]);
        Assert.Equal(Session.AppVersion, (string?)first["lapin"]);
        Assert.False((bool)first["sessionOnly"]!);
        Assert.False((bool)first["stale"]!);
        Assert.NotNull((string?)first["at"]);
        Assert.Equal("calc", f.Session.History.UndoLabel);

        RunCell(f, Project, "calc", () => { }, ("loads", [Value("q", 15, "kN/m")]));
        Assert.Equal(15, (double)Results(f)[0]!["items"]![0]!["value"]!);
        Assert.Single(f.Model.OfClass(NotebookResults.Class));
        f.Session.Undo();
        Assert.Equal(12, (double)Results(f)[0]!["items"]![0]!["value"]!);
        f.Session.Undo();
        Assert.Empty(Results(f));
    }

    [Fact]
    public void A_cell_run_again_clears_the_results_it_no_longer_writes_and_leaves_other_cells_results()
    {
        var f = New();
        RunCell(f, Project, "a", () => { }, ("ra", [Value("x", 1)]), ("extra", [Value("y", 2)]));
        RunCell(f, Project, "b", () => { }, ("rb", [Value("z", 3)]));
        RunCell(f, Project, "a", () => { }, ("ra", [Value("x", 4)]));
        Assert.Equal(["ra", "rb"], Results(f).Select(r => (string)r!["id"]!));
        // Results are no element a cell made: Select what this cell made does not list them.
        Assert.Empty((JsonArray)f.Session.Query("scripting.cellOutputs", new JsonObject { ["source"] = Project, ["cell"] = "a" })!["ids"]!);
        f.Run("scripting.deleteResult", new JsonObject { ["source"] = Project, ["id"] = "rb" });
        Assert.Equal(["ra"], Results(f).Select(r => (string)r!["id"]!));
        f.Session.Undo();
        Assert.Equal(2, Results(f).Count);
    }

    [Fact]
    public void A_result_is_stale_when_its_cells_code_or_the_model_changed_since_and_fresh_again_after_undo()
    {
        var f = New();
        RunCell(f, Project, "calc", () => AddWall(f, 0), ("loads", [Value("q", 12)]));
        Assert.False((bool)Results(f, codes: new JsonObject { ["calc"] = CellCode })[0]!["stale"]!);

        var edited = Results(f, codes: new JsonObject { ["calc"] = CellCode + "\nprint(1)" })[0]!;
        Assert.True((bool)edited["stale"]!);
        Assert.Equal(["code"], ((JsonArray)edited["why"]!).Select(n => (string)n!));
        Assert.Equal(["cell"], ((JsonArray)Results(f, codes: [])[0]!["why"]!).Select(n => (string)n!));

        AddWall(f, 4);
        var moved = Results(f, codes: new JsonObject { ["calc"] = CellCode })[0]!;
        Assert.Equal(["model"], ((JsonArray)moved["why"]!).Select(n => (string)n!));
        f.Session.Undo();
        Assert.False((bool)Results(f, codes: new JsonObject { ["calc"] = CellCode })[0]!["stale"]!);

        // Without the window's cells, a project's script is read from the project: its code cell by its id.
        f.Run("scripting.save", new JsonObject { ["name"] = "calc.py", ["code"] = $"# %% [markdown] id=\"intro\"\n# Loads\n\n# %% id=\"calc\"\n\n{CellCode}\n\n# %% [result] id=\"loads\"\n" });
        Assert.False((bool)Results(f, codes: null)[0]!["stale"]!);
        f.Run("scripting.save", new JsonObject { ["id"] = f.Model.OfClass(ScriptingModule.Class).Single().Id, ["name"] = "calc.py", ["code"] = "# %% id=\"calc\"\nx = 2\n" });
        Assert.Equal(["code"], ((JsonArray)Results(f, codes: null)[0]!["why"]!).Select(n => (string)n!));
    }

    [Fact]
    public void A_project_scripts_results_are_saved_with_a_readable_copy_a_loose_notebooks_are_not_and_none_reaches_IFC()
    {
        var f = New();
        RunCell(f, Project, "calc", () => AddWall(f, 0), ("loads", [Value("q", 12, "kN/m")]));
        RunCell(f, "mine:loose.py", "c9", () => { }, ("tmp", [Value("t", 1)]));
        Assert.True((bool)Results(f, "mine:loose.py")[0]!["sessionOnly"]!);
        var fingerprint = NotebookResults.Fingerprint(f.Model);
        var path = Path.Combine(_dir, "results.lapin");
        PackageFiles.Save(f.Session, path);
        Assert.Equal("scripting", LapinPackage.Read(path).Classes[NotebookResults.Class]);
        using (var zip = ZipFile.OpenRead(path))
        {
            var copy = zip.GetEntry("results/calc.py#loads.json") ?? throw new Xunit.Sdk.XunitException("no readable copy");
            using var reader = new StreamReader(copy.Open());
            var json = JsonNode.Parse(reader.ReadToEnd())!;
            Assert.Equal("calc", (string?)json["cell"]);
            Assert.Equal(12, (double)json["items"]![0]!["value"]!);
            Assert.DoesNotContain(zip.Entries, e => e.FullName.Contains("loose", StringComparison.Ordinal));
        }

        var g = New();
        PackageFiles.Open(g.Session, path);
        Assert.Single(Results(g, null));
        Assert.Empty(Results(g, "mine:loose.py"));
        // The model is the same model once opened again: the result is not stale for it.
        Assert.Equal(fingerprint, NotebookResults.Fingerprint(g.Model));
        Assert.False((bool)Results(g, codes: new JsonObject { ["calc"] = CellCode })[0]!["stale"]!);

        using var ms = new MemoryStream();
        IfcExport.Write(f.Session, ms, "results.ifc", new IfcExportOptions());
        var text = Encoding.UTF8.GetString(ms.ToArray());
        Assert.DoesNotContain("LapinNotebookResult", text, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("kN/m", text);
    }

    [Fact]
    public void Items_are_checked_and_a_views_picture_is_drawn_by_the_engine()
    {
        var f = New();
        AddWall(f, 0);
        var level = f.Model.Get(f.Storey)!.Name;
        var items = new JsonArray(
            new JsonObject { ["kind"] = "view", ["view"] = level, ["scale"] = 50 },
            new JsonObject { ["kind"] = "table", ["columns"] = new JsonArray("a", "b"), ["rows"] = new JsonArray(new JsonArray(1, "x")), ["total"] = true },
            new JsonObject { ["kind"] = "chart", ["chartKind"] = "bar", ["x"] = new JsonArray(1, 2), ["y"] = new JsonArray(3, 4) },
            new JsonObject { ["kind"] = "md", ["text"] = "**ok**" });
        f.Run("scripting.writeResults", Cells(Project, "calc", ("pic", items)));
        var kept = (JsonArray)Results(f)[0]!["items"]!;
        Assert.StartsWith("<svg", (string?)kept[0]!["svg"]);
        Assert.Equal(50, (double)kept[0]!["scale"]!);
        Assert.Equal("plan:" + f.Storey, (string?)kept[0]!["view"]);
        Assert.Equal([[3.0, 4.0]], ((JsonArray)kept[2]!["y"]!).Select(s => ((JsonArray)s!).Select(n => (double)n!).ToArray()));

        Assert.Throws<CommandException>(() => f.Run("scripting.writeResults", Cells(Project, "calc", ("bad", [new JsonObject { ["kind"] = "value", ["name"] = "x", ["value"] = "twelve" }]))));
        Assert.Throws<CommandException>(() => f.Run("scripting.writeResults", Cells(Project, "calc", ("bad", [new JsonObject { ["kind"] = "view", ["view"] = "No such view" }]))));
        Assert.Throws<CommandException>(() => f.Run("scripting.writeResults", Cells(Project, "calc", ("bad id", [Value("x", 1)]))));
        Assert.Throws<CommandException>(() => f.Run("scripting.writeResults", Cells(Project, "calc", ("c", [new JsonObject { ["kind"] = "chart", ["x"] = new JsonArray(1), ["y"] = new JsonArray(1, 2) }]))));
    }

    [Fact]
    public void A_scripts_code_cells_are_read_as_the_panel_reads_them()
    {
        var cells = NotebookResults.CodeCells("# lapin: tool=x\n# %% [markdown] id=\"m\"\n# text\n\n# %% id=\"a\" replace\n\nx = 1\n\ny = 2\n\n# %% [result] id=\"r\"\n# %% id=\"a\"\nz = 3\r\n# %%  id=b\nb = 1\n");
        Assert.Equal("x = 1\n\ny = 2", cells["a"]);
        Assert.Equal("b = 1", cells["b"]);
        Assert.False(cells.ContainsKey("m"));
        Assert.False(cells.ContainsKey("r"));
    }

    [Fact]
    public void A_results_id_is_made_of_letters_digits_underscores_and_hyphens()
    {
        Assert.True(NotebookResults.IsId("loads"));
        Assert.False(NotebookResults.IsId("no spaces"));
        Assert.False(NotebookResults.IsId(new string('a', 101)));
    }
}
