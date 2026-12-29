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
/// A notebook cell run again replaces what its last run made, in one undo step (docs/plan-python-notebook-2.md §1.3,
/// decision 3502): <c>doc.begin {outputs}</c> deletes what the cell made, puts back what it changed where nobody changed it
/// since, and gives what the run makes the old GlobalIds; <c>doc.commit</c> records it (<see cref="ScriptOutputs"/>), in
/// the project for its own scripts, for the session for a loose notebook.
/// </summary>
public sealed class ScriptOutputsTests : IDisposable
{
    readonly string _dir = Directory.CreateTempSubdirectory("lapin-script-outputs-").FullName;
    public void Dispose() => Directory.Delete(_dir, recursive: true);

    static readonly object Kernel = new();
    const string Project = "project:walls.py";

    static Fixture New()
    {
        var f = new Fixture(new ArchitectureModule(), new ScriptingModule());
        f.Run("storey.create", []);
        return f;
    }

    static JsonObject Outputs(string cell, string mode = "replace", bool keep = false, string source = Project) =>
        new() { ["source"] = source, ["cell"] = cell, ["mode"] = mode, ["keep"] = keep };

    /// <summary>One run of a cell as the kernel makes it: begin with its outputs, its commands, commit. What the begin said.</summary>
    static JsonObject RunCell(Fixture f, JsonObject outputs, Action body, string label = "walls")
    {
        f.Session.Connection = Kernel;
        try
        {
            var begun = f.Session.BeginCells(label, outputs, out _);
            body();
            f.Session.Commit();
            return begun;
        }
        finally { f.Session.Connection = null; }
    }

    static string AddWall(Fixture f, double y, double length = 5) =>
        (string)f.Run("architecture.addWall", new JsonObject { ["storeyId"] = f.Storey, ["x1"] = 0, ["y1"] = y, ["x2"] = length, ["y2"] = y })!["id"]!;

    static List<string> Walls(Fixture f) => f.Model.OfClass(IfcClass.Wall).Select(e => e.Id).ToList();

    [Fact]
    public void A_cell_run_again_replaces_what_it_made_and_its_new_walls_keep_the_old_GlobalIds()
    {
        var f = New();
        var first = new List<string>();
        RunCell(f, Outputs("c1"), () => { first.Add(AddWall(f, 0)); first.Add(AddWall(f, 3)); });
        Assert.Equal(2, Walls(f).Count);
        Assert.Equal("walls", f.Session.History.UndoLabel);

        var second = new List<string>();
        var begun = RunCell(f, Outputs("c1"), () => { second.Add(AddWall(f, 0, 6)); second.Add(AddWall(f, 3, 6)); });
        Assert.Equal(2, (int)begun["deleted"]!);
        // The script reads back the old ids from its commands, and the model holds only them.
        Assert.Equal(first, second);
        Assert.Equal(first.Order(), Walls(f).Order());
        Assert.All(first, id => Assert.Equal(6, Lapin.Architecture.Walls.End(f.Model.Get(id)!).X, 6));

        // Ctrl+Z undoes the whole re-run: the first run's walls, with the same ids, back as they were.
        f.Session.Undo();
        Assert.Equal(first.Order(), Walls(f).Order());
        Assert.All(first, id => Assert.Equal(5, Lapin.Architecture.Walls.End(f.Model.Get(id)!).X, 6));
        f.Session.Undo();
        Assert.Empty(Walls(f));
        f.Session.Redo();
        f.Session.Redo();
        Assert.All(first, id => Assert.Equal(6, Lapin.Architecture.Walls.End(f.Model.Get(id)!).X, 6));
    }

    [Fact]
    public void A_run_that_makes_more_gives_the_old_ids_first_and_fresh_ones_after_and_one_that_makes_fewer_leaves_none_behind()
    {
        var f = New();
        var first = new List<string>();
        RunCell(f, Outputs("c1"), () => { first.Add(AddWall(f, 0)); first.Add(AddWall(f, 3)); });
        var more = new List<string>();
        RunCell(f, Outputs("c1"), () => { for (var i = 0; i < 3; i++) more.Add(AddWall(f, i * 3)); });
        Assert.Equal(first, more.Take(2));
        Assert.DoesNotContain(more[2], first);
        Assert.Equal(3, Walls(f).Count);
        RunCell(f, Outputs("c1"), () => AddWall(f, 0));
        Assert.Equal([first[0]], Walls(f));
        Assert.Equal([first[0]], ScriptOutputs.Read(ScriptOutputs.Find(f.Model, Project, "c1")!).Created.Where(m => m.Class == IfcClass.Wall).Select(m => m.Id));
    }

    [Fact]
    public void An_append_cell_adds_at_each_run()
    {
        var f = New();
        RunCell(f, Outputs("col", mode: "append"), () => AddWall(f, 0));
        RunCell(f, Outputs("col", mode: "append"), () => AddWall(f, 3));
        Assert.Equal(2, Walls(f).Count);
        var record = ScriptOutputs.Read(ScriptOutputs.Find(f.Model, Project, "col")!);
        Assert.True(record.Append);
        Assert.Equal(Walls(f).Order(), record.Created.Where(m => m.Class == IfcClass.Wall).Select(m => m.Id).Order());
        // Replace from then on takes both away.
        RunCell(f, Outputs("col"), () => { });
        Assert.Empty(Walls(f));
    }

    [Fact]
    public void Values_the_cell_changed_on_other_elements_are_put_back_unless_someone_changed_them_since()
    {
        var f = New();
        var mine = f.Wall(0, 10, 5, 10);
        var name = f.Model.Get(mine)!.Name;
        RunCell(f, Outputs("c1"), () => f.Run("element.rename", new JsonObject { ["id"] = mine, ["name"] = "By the cell" }));
        Assert.Equal("By the cell", f.Model.Get(mine)!.Name);
        var record = ScriptOutputs.Read(ScriptOutputs.Find(f.Model, Project, "c1")!);
        Assert.Equal([mine], record.Changes.Select(c => c.Id));

        // Run again doing nothing to it: put back, and the record holds nothing more.
        var begun = RunCell(f, Outputs("c1"), () => { });
        Assert.Equal(1, (int)begun["restored"]!);
        Assert.Equal(name, f.Model.Get(mine)!.Name);
        Assert.Null(ScriptOutputs.Find(f.Model, Project, "c1"));

        // Run again changing it again: it keeps the value before any of the cell's runs.
        RunCell(f, Outputs("c1"), () => f.Run("element.rename", new JsonObject { ["id"] = mine, ["name"] = "Once" }));
        RunCell(f, Outputs("c1"), () => f.Run("element.rename", new JsonObject { ["id"] = mine, ["name"] = "Twice" }));
        Assert.Equal(name, (string?)ScriptOutputs.Read(ScriptOutputs.Find(f.Model, Project, "c1")!).Changes.Single().Before["name"]);

        // Changed by the user since: kept, and said.
        f.Run("element.rename", new JsonObject { ["id"] = mine, ["name"] = "The user's" });
        begun = RunCell(f, Outputs("c1"), () => { });
        Assert.Equal("The user's", f.Model.Get(mine)!.Name);
        Assert.Equal([mine], ((JsonArray)begun["kept"]!).Select(n => (string)n!));
    }

    [Fact]
    public void An_element_changed_by_hand_since_is_reported_and_kept_or_replaced_as_the_user_answers()
    {
        var f = New();
        var made = new List<string>();
        RunCell(f, Outputs("c1"), () => { made.Add(AddWall(f, 0)); made.Add(AddWall(f, 3)); });
        Assert.Empty(ScriptOutputs.Edited(f.Model, Project, ["c1"]));
        f.Run("element.rename", new JsonObject { ["id"] = made[1], ["name"] = "Moved by hand" });
        var edited = ScriptOutputs.Edited(f.Model, Project, ["c1"]);
        Assert.Equal(made[1], (string)edited.Single()!["id"]!);
        // The same question as the host asks it before a run that replaces the cell (scripting.cellConflicts): this cell's, not another's.
        var asked = (JsonArray)f.Session.Query("scripting.cellConflicts", new JsonObject { ["source"] = Project, ["cells"] = new JsonArray("c1") })!;
        Assert.Equal(made[1], (string)asked.Single()!["id"]!);
        Assert.Empty((JsonArray)f.Session.Query("scripting.cellConflicts", new JsonObject { ["source"] = Project, ["cells"] = new JsonArray("c2") })!);
        Assert.Equal(made[1], (string)((JsonArray)f.Session.Query("scripting.cellOutputs", new JsonObject { ["source"] = Project, ["cell"] = "c1" })!["edited"]!).Single()!);

        // Keep mine: it stays as the user left it and is the user's from then on; the other is replaced.
        var again = new List<string>();
        var begun = RunCell(f, Outputs("c1", keep: true), () => { again.Add(AddWall(f, 0)); again.Add(AddWall(f, 3)); });
        Assert.Equal([made[1]], ((JsonArray)begun["keptEdited"]!).Select(n => (string)n!));
        Assert.Equal("Moved by hand", f.Model.Get(made[1])!.Name);
        Assert.Equal(made[0], again[0]);
        Assert.NotEqual(made[1], again[1]);
        Assert.Equal(3, Walls(f).Count);
        Assert.DoesNotContain(made[1], ScriptOutputs.Read(ScriptOutputs.Find(f.Model, Project, "c1")!).Created.Select(m => m.Id));

        // Replace: the hand-edited one goes like the rest.
        f.Run("element.rename", new JsonObject { ["id"] = again[0], ["name"] = "Edited again" });
        RunCell(f, Outputs("c1"), () => AddWall(f, 0));
        Assert.Equal("Moved by hand", f.Model.Get(made[1])!.Name);
        Assert.Equal(2, Walls(f).Count);
        Assert.NotEqual("Edited again", f.Model.Get(again[0])!.Name);
    }

    [Fact]
    public void A_run_all_attributes_each_element_to_the_cell_that_made_it()
    {
        var f = New();
        var a = new List<string>();
        var b = new List<string>();
        void RunAll()
        {
            f.Session.Connection = Kernel;
            try
            {
                f.Session.BeginCells("notebook", new JsonObject { ["source"] = Project, ["cells"] = new JsonArray("a", "b") }, out _);
                f.Session.MarkCell("a");
                a.Add(AddWall(f, 0));
                f.Session.MarkCell("b");
                b.Add(AddWall(f, 3));
                b.Add(AddWall(f, 6));
                f.Session.Commit();
            }
            finally { f.Session.Connection = null; }
        }
        RunAll();
        Assert.Equal(a, Cells(f, "a"));
        Assert.Equal(b, Cells(f, "b"));
        var (wasA, wasB) = (a.ToList(), b.ToList());
        a.Clear(); b.Clear();
        RunAll();
        Assert.Equal(wasA, a);
        Assert.Equal(wasB, b);
        Assert.Equal(3, Walls(f).Count);
        Assert.Equal("notebook", f.Session.History.UndoLabel);

        // Then cell b alone, run again, replaces only its own.
        RunCell(f, Outputs("b"), () => AddWall(f, 9));
        Assert.Equal(2, Walls(f).Count);
        Assert.Contains(wasA[0], Walls(f));
        Assert.Contains(wasB[0], Walls(f));

        static List<string> Cells(Fixture f, string cell) =>
            ScriptOutputs.Read(ScriptOutputs.Find(f.Model, Project, cell)!).Created.Where(m => m.Class == IfcClass.Wall).Select(m => m.Id).ToList();
    }

    [Fact]
    public void A_type_the_cell_made_is_replaced_with_its_layer_set_and_keeps_its_id()
    {
        // The cell's own record names the type and its layer set: it must not count as a use that keeps them.
        var f = New();
        string Run()
        {
            string type = "";
            RunCell(f, Outputs("types"), () =>
            {
                var mat = (string)f.Run("material.create", new JsonObject { ["name"] = "Brick" })!["id"]!;
                type = (string)f.Run("architecture.createWallType", new JsonObject
                {
                    ["name"] = "HS wall", ["layers"] = new JsonArray(new JsonObject { ["material"] = mat, ["thickness"] = 0.4, ["core"] = true }),
                })!["id"]!;
                f.Run("architecture.addWall", new JsonObject { ["storeyId"] = f.Storey, ["typeId"] = type, ["x1"] = 0, ["y1"] = 0, ["x2"] = 5, ["y2"] = 0 });
            });
            return type;
        }
        var first = Run();
        var counts = f.Model.AnyOrder.GroupBy(e => e.Class).ToDictionary(g => g.Key, g => g.Count());
        var second = Run();
        Assert.Equal(first, second);
        Assert.Equal(counts, f.Model.AnyOrder.GroupBy(e => e.Class).ToDictionary(g => g.Key, g => g.Count()));
    }

    [Fact]
    public void A_material_a_kept_type_names_by_its_name_is_kept_with_the_type()
    {
        // A window type names its parts' materials by name (Window frame, Glass…), never by id: when the cell's window goes and the type
        // stays, because a window drawn by hand since still stands in it, its materials must stay with it, or that window loses them
        // (the shell notebook's second Run all lost the doors' and windows' materials, decision 3978).
        var f = New();
        var wall = f.Wall(0, 0, 8, 0);
        string type = "", handDrawn = "";
        RunCell(f, Outputs("joinery"), () =>
        {
            var window = (string)f.Run("architecture.addWindow", new JsonObject { ["wallId"] = wall, ["along"] = 2 })!["id"]!;
            type = f.Model.RelatingOf(window, IfcClass.RelDefinesByType)!.Id;
        });
        handDrawn = (string)f.Run("architecture.addWindow", new JsonObject { ["wallId"] = wall, ["along"] = 6, ["typeId"] = type })!["id"]!;
        var materials = f.Model.OfClass(IfcClass.Material).ToDictionary(m => m.Name, m => m.Id);
        Assert.Contains("Window frame", materials.Keys);
        Assert.Contains("Glass", materials.Keys);

        RunCell(f, Outputs("joinery"), () => { });

        Assert.NotNull(f.Model.Get(handDrawn));
        Assert.NotNull(f.Model.Get(type));
        Assert.Equal(materials, f.Model.OfClass(IfcClass.Material).ToDictionary(m => m.Name, m => m.Id));
    }

    [Fact]
    public void A_material_with_an_accent_in_its_name_is_kept_with_the_type_that_names_it()
    {
        // The type's attributes are written to JSON text with é as \u00E9, so a search of that text for Béton finds nothing: the name
        // is read from the decoded values.
        var f = New();
        var wall = f.Wall(0, 0, 8, 0);
        string type = "";
        RunCell(f, Outputs("joinery"), () =>
        {
            var window = (string)f.Run("architecture.addWindow", new JsonObject { ["wallId"] = wall, ["along"] = 2 })!["id"]!;
            type = f.Model.RelatingOf(window, IfcClass.RelDefinesByType)!.Id;
            f.Run("architecture.joineryMaterials", new JsonObject { ["kind"] = "window", ["frame"] = "Béton" });
        });
        var handDrawn = (string)f.Run("architecture.addWindow", new JsonObject { ["wallId"] = wall, ["along"] = 6, ["typeId"] = type })!["id"]!;
        var beton = Materials.Find(f.Model, "Béton")!.Id;

        RunCell(f, Outputs("joinery"), () => { });

        Assert.NotNull(f.Model.Get(handDrawn));
        Assert.Equal(beton, Materials.Find(f.Model, "Béton")?.Id);
    }

    [Fact]
    public void A_material_only_a_type_the_run_puts_back_named_goes_with_the_cell()
    {
        // The cell gave a window type that was there before it a new frame material. A re-run puts the type back, and then
        // nothing names that material: counting the type's current value kept it for good.
        var f = New();
        var wall = f.Wall(0, 0, 8, 0);
        var window = (string)f.Run("architecture.addWindow", new JsonObject { ["wallId"] = wall, ["along"] = 2 })!["id"]!;
        var type = f.Model.RelatingOf(window, IfcClass.RelDefinesByType)!;
        var before = type.Attrs.ToJsonString();
        RunCell(f, Outputs("joinery"), () => f.Run("architecture.joineryMaterials", new JsonObject { ["kind"] = "window", ["frame"] = "Temporary frame" }));
        Assert.NotNull(Materials.Find(f.Model, "Temporary frame"));
        Assert.NotEqual(before, f.Model.Get(type.Id)!.Attrs.ToJsonString());

        RunCell(f, Outputs("joinery"), () => { });

        Assert.Null(Materials.Find(f.Model, "Temporary frame"));
        Assert.Equal(before, f.Model.Get(type.Id)!.Attrs.ToJsonString());
        Assert.NotNull(Materials.Find(f.Model, "Window frame"));
    }

    [Fact]
    public void A_cell_making_a_material_again_gets_the_one_a_kept_type_names_by_its_name()
    {
        // A cell that makes its material with material.create, a window of its type drawn by hand since: the re-run keeps the type and
        // its material (a type names it by name), and the cell's call must not be refused as a second material of the name.
        var f = New();
        var wall = f.Wall(0, 0, 8, 0);
        string type = "", color = "#aa0000";
        void Cell() => RunCell(f, Outputs("joinery"), () =>
        {
            f.Run("material.create", new JsonObject { ["name"] = "Custom frame", ["color"] = color });
            var window = (string)f.Run("architecture.addWindow", new JsonObject { ["wallId"] = wall, ["along"] = 2 })!["id"]!;
            type = f.Model.RelatingOf(window, IfcClass.RelDefinesByType)!.Id;
            f.Run("architecture.joineryMaterials", new JsonObject { ["kind"] = "window", ["frame"] = "Custom frame" });
        });
        Cell();
        var handDrawn = (string)f.Run("architecture.addWindow", new JsonObject { ["wallId"] = wall, ["along"] = 6, ["typeId"] = type })!["id"]!;
        var material = Materials.Find(f.Model, "Custom frame")!.Id;

        color = "#00aa00";
        Cell();

        Assert.NotNull(f.Model.Get(handDrawn));
        Assert.Equal(material, Materials.Find(f.Model, "Custom frame")!.Id);
        Assert.Equal(1, f.Model.OfClass(IfcClass.Material).Count(m => m.Name == "Custom frame"));
        Assert.Equal("#00aa00", Materials.ColorOf(f.Model, material), ignoreCase: true);

        // It is the cell's again: its record lists it, so a third run, with the same call or another colour, meets it the same way.
        Assert.Contains(material, ScriptOutputs.Read(ScriptOutputs.Find(f.Model, Project, "joinery")!).Created.Select(m => m.Id));
        Cell();
        Assert.Equal(material, Materials.Find(f.Model, "Custom frame")!.Id);
        color = "#0000aa";
        Cell();
        Assert.Equal(material, Materials.Find(f.Model, "Custom frame")!.Id);
        Assert.Equal(1, f.Model.OfClass(IfcClass.Material).Count(m => m.Name == "Custom frame"));
        Assert.Equal("#0000aa", Materials.ColorOf(f.Model, material), ignoreCase: true);
    }

    [Fact]
    public void A_material_made_in_a_batch_step_is_the_kept_one_again_too()
    {
        // A script's batch (lapin.batch) sends its steps as one edit.batch, which runs each step's handler itself.
        var f = New();
        var wall = f.Wall(0, 0, 8, 0);
        string type = "";
        void Cell() => RunCell(f, Outputs("joinery"), () =>
        {
            f.Run("edit.batch", new JsonObject
            {
                ["steps"] = new JsonArray(new JsonObject { ["command"] = "material.create", ["args"] = new JsonObject { ["name"] = "Custom frame", ["color"] = "#aa0000" } }),
            });
            var window = (string)f.Run("architecture.addWindow", new JsonObject { ["wallId"] = wall, ["along"] = 2 })!["id"]!;
            type = f.Model.RelatingOf(window, IfcClass.RelDefinesByType)!.Id;
            f.Run("architecture.joineryMaterials", new JsonObject { ["kind"] = "window", ["frame"] = "Custom frame" });
        });
        Cell();
        f.Run("architecture.addWindow", new JsonObject { ["wallId"] = wall, ["along"] = 6, ["typeId"] = type });
        var material = Materials.Find(f.Model, "Custom frame")!.Id;

        Cell();
        Cell();

        Assert.Equal(material, Materials.Find(f.Model, "Custom frame")!.Id);
        Assert.Equal(1, f.Model.OfClass(IfcClass.Material).Count(m => m.Name == "Custom frame"));
    }

    [Fact]
    public void A_call_that_fails_leaves_the_kept_material_for_the_one_tried_next()
    {
        var f = New();
        var wall = f.Wall(0, 0, 8, 0);
        string type = "";
        void Cell(Action? between = null) => RunCell(f, Outputs("joinery"), () =>
        {
            between?.Invoke();
            f.Run("material.create", new JsonObject { ["name"] = "Custom frame", ["color"] = "#aa0000" });
            var window = (string)f.Run("architecture.addWindow", new JsonObject { ["wallId"] = wall, ["along"] = 2 })!["id"]!;
            type = f.Model.RelatingOf(window, IfcClass.RelDefinesByType)!.Id;
            f.Run("architecture.joineryMaterials", new JsonObject { ["kind"] = "window", ["frame"] = "Custom frame" });
        });
        Cell();
        f.Run("architecture.addWindow", new JsonObject { ["wallId"] = wall, ["along"] = 6, ["typeId"] = type });
        var material = Materials.Find(f.Model, "Custom frame")!.Id;

        Cell(between: () => Assert.Throws<CommandException>(() => f.Run("material.create", new JsonObject { ["name"] = "Custom frame", ["color"] = "red" })));

        Assert.Equal(material, Materials.Find(f.Model, "Custom frame")!.Id);
        Assert.Equal(1, f.Model.OfClass(IfcClass.Material).Count(m => m.Name == "Custom frame"));
    }

    [Fact]
    public void A_kept_material_made_again_is_what_a_new_one_of_the_call_would_be()
    {
        // material.update ignores a null colour and leaves every value the call does not name: made again, the kept material must
        // not keep the last run's colour or texture the script no longer gives.
        var f = New();
        var wall = f.Wall(0, 0, 8, 0);
        string type = "";
        void Cell(JsonObject call) => RunCell(f, Outputs("joinery"), () =>
        {
            f.Run("material.create", call);
            var window = (string)f.Run("architecture.addWindow", new JsonObject { ["wallId"] = wall, ["along"] = 2 })!["id"]!;
            type = f.Model.RelatingOf(window, IfcClass.RelDefinesByType)!.Id;
            f.Run("architecture.joineryMaterials", new JsonObject { ["kind"] = "window", ["frame"] = "Custom frame" });
        });
        Cell(new JsonObject { ["name"] = "Custom frame", ["color"] = "#aa0000", ["texture"] = "wood" });
        f.Run("architecture.addWindow", new JsonObject { ["wallId"] = wall, ["along"] = 6, ["typeId"] = type });
        var material = Materials.Find(f.Model, "Custom frame")!;
        Assert.Equal("wood", material.Str("texture"));

        Cell(new JsonObject { ["name"] = "Custom frame", ["color"] = null });

        var again = f.Model.Get(material.Id)!;
        Assert.Equal(Materials.DefaultColor("Custom frame"), again.Str("color"));
        Assert.Null(again.Str("texture"));
    }

    [Fact]
    public void A_batch_that_fails_after_taking_the_kept_material_leaves_it_for_the_call_tried_next()
    {
        // The model's rollback of the failed batch puts the material back as it was; what the run kept of it has to follow, or the
        // next material.create of the name is refused.
        var f = New();
        var wall = f.Wall(0, 0, 8, 0);
        string type = "";
        void Cell(bool failingBatchFirst) => RunCell(f, Outputs("joinery"), () =>
        {
            if (failingBatchFirst)
                Assert.Throws<CommandException>(() => f.Run("edit.batch", new JsonObject
                {
                    ["steps"] = new JsonArray(Create("Custom frame", "#aa0000"), Create("Another", "red")),
                }));
            f.Run("material.create", new JsonObject { ["name"] = "Custom frame", ["color"] = "#aa0000" });
            var window = (string)f.Run("architecture.addWindow", new JsonObject { ["wallId"] = wall, ["along"] = 2 })!["id"]!;
            type = f.Model.RelatingOf(window, IfcClass.RelDefinesByType)!.Id;
            f.Run("architecture.joineryMaterials", new JsonObject { ["kind"] = "window", ["frame"] = "Custom frame" });
        });
        Cell(failingBatchFirst: false);
        f.Run("architecture.addWindow", new JsonObject { ["wallId"] = wall, ["along"] = 6, ["typeId"] = type });
        var material = Materials.Find(f.Model, "Custom frame")!.Id;

        Cell(failingBatchFirst: true);

        Assert.Equal(material, Materials.Find(f.Model, "Custom frame")!.Id);
        Assert.Equal(1, f.Model.OfClass(IfcClass.Material).Count(m => m.Name == "Custom frame"));
        Assert.Null(Materials.Find(f.Model, "Another"));
    }

    static JsonObject Create(string name, string color) =>
        new() { ["command"] = "material.create", ["args"] = new JsonObject { ["name"] = name, ["color"] = color } };

    [Fact]
    public void Kept_materials_made_again_are_recorded_where_and_as_they_were_made_so_no_ids_swap_later()
    {
        // A batch makes Frame A, Frame B and Frame C; a type names A and C, so the second run makes those two again and B anew. Their
        // record lists them in the order the script made them, each with the key a new one has: when A and C lose their type, the
        // third run gives each its own id back, and not the n-th of the class.
        var f = New();
        var wall = f.Wall(0, 0, 8, 0);
        string type = "";
        void Cell() => RunCell(f, Outputs("joinery"), () =>
        {
            f.Run("edit.batch", new JsonObject { ["steps"] = new JsonArray(Create("Frame A", "#aa0000"), Create("Frame B", "#00aa00"), Create("Frame C", "#0000aa")) });
            var window = (string)f.Run("architecture.addWindow", new JsonObject { ["wallId"] = wall, ["along"] = 2 })!["id"]!;
            type = f.Model.RelatingOf(window, IfcClass.RelDefinesByType)!.Id;
            f.Run("architecture.joineryMaterials", new JsonObject { ["kind"] = "window", ["frame"] = "Frame A", ["glass"] = "Frame C" });
        });
        string[] names = ["Frame A", "Frame B", "Frame C"];
        Dictionary<string, string> Ids() => names.ToDictionary(n => n, n => Materials.Find(f.Model, n)!.Id);
        List<ScriptOutputs.Made> Made() => [.. ScriptOutputs.Read(ScriptOutputs.Find(f.Model, Project, "joinery")!).Created
            .Where(m => m.Class == IfcClass.Material && names.Contains(f.Model.Get(m.Id)!.Name))];
        Cell();
        f.Run("architecture.addWindow", new JsonObject { ["wallId"] = wall, ["along"] = 6, ["typeId"] = type });
        var first = Ids();

        Cell();

        Assert.Equal(first, Ids());
        var recorded = Made();
        Assert.Equal(names, recorded.Select(m => f.Model.Get(m.Id)!.Name));
        Assert.All(recorded, m => Assert.False(string.IsNullOrEmpty(m.Key)));

        // Nothing names A and C any more (by hand), so the third run makes all three anew.
        f.Run("architecture.joineryMaterials", new JsonObject { ["kind"] = "window", ["frame"] = "Window frame", ["glass"] = "Glass" });
        Cell();

        Assert.Equal(first, Ids());
    }

    [Fact]
    public void A_kept_material_made_again_is_a_blank_in_the_keys_of_what_names_it_in_the_same_batch()
    {
        // Two wall types made in one batch with their material: the first run made the material new, so their layer sets' keys read it
        // as a blank. Made again with its old id, it must read as a blank too, or a run that makes the types in the other order gives
        // each layer set the other's id.
        var f = New();
        var wall = f.Wall(0, 0, 8, 0);
        string type = "";
        JsonObject WallType(string name, double thickness) => new()
        {
            ["command"] = "architecture.createWallType",
            ["args"] = new JsonObject { ["name"] = name, ["layers"] = new JsonArray(new JsonObject { ["material"] = "Custom frame", ["thickness"] = thickness, ["core"] = true }) },
        };
        void Cell(bool aFirst) => RunCell(f, Outputs("joinery"), () =>
        {
            JsonObject[] steps = [Create("Custom frame", "#aa0000"), WallType("Type A", 0.1), WallType("Type B", 0.2)];
            if (!aFirst) (steps[1], steps[2]) = (steps[2], steps[1]);
            f.Run("edit.batch", new JsonObject { ["steps"] = new JsonArray(steps.Select(x => (JsonNode)x).ToArray()) });
            var window = (string)f.Run("architecture.addWindow", new JsonObject { ["wallId"] = wall, ["along"] = 2 })!["id"]!;
            type = f.Model.RelatingOf(window, IfcClass.RelDefinesByType)!.Id;
            f.Run("architecture.joineryMaterials", new JsonObject { ["kind"] = "window", ["frame"] = "Custom frame" });
        });
        string LayerSet(string name) => Lapin.Architecture.WallTypes.LayerSetOf(f.Model, f.Model.OfClass(IfcClass.WallType).First(t => t.Name == name).Id)!.Id;
        Cell(aFirst: true);
        f.Run("architecture.addWindow", new JsonObject { ["wallId"] = wall, ["along"] = 6, ["typeId"] = type });
        var (a, b) = (LayerSet("Type A"), LayerSet("Type B"));
        var material = Materials.Find(f.Model, "Custom frame")!.Id;

        Cell(aFirst: false);

        Assert.Equal(material, Materials.Find(f.Model, "Custom frame")!.Id);
        Assert.Equal((a, b), (LayerSet("Type A"), LayerSet("Type B")));
    }

    [Fact]
    public void Two_cells_that_both_changed_an_element_to_the_same_value_put_it_back_together()
    {
        // Each cell's record says it changed the element, and nobody has changed it since the last of them: a Run all of both puts it back once.
        var f = New();
        var mine = f.Wall(0, 10, 5, 10);
        var name = f.Model.Get(mine)!.Name;
        void Rename(string to) => f.Run("element.rename", new JsonObject { ["id"] = mine, ["name"] = to });
        RunCell(f, Outputs("a"), () => { Rename("By the cells"); f.Run("material.create", new JsonObject { ["name"] = "Paint A" }); });
        Rename(name);
        RunCell(f, Outputs("b"), () => { Rename("By the cells"); f.Run("material.create", new JsonObject { ["name"] = "Paint B" }); });

        f.Session.Connection = Kernel;
        try
        {
            f.Session.BeginCells("notebook", new JsonObject { ["source"] = Project, ["cells"] = new JsonArray("a", "b") }, out _);
            f.Session.Commit();
        }
        finally { f.Session.Connection = null; }

        Assert.Equal(name, f.Model.Get(mine)!.Name);
        Assert.Null(Materials.Find(f.Model, "Paint A"));
        Assert.Null(Materials.Find(f.Model, "Paint B"));
    }

    [Fact]
    public void A_second_material_of_the_name_in_the_same_re_run_is_still_refused()
    {
        var f = New();
        var wall = f.Wall(0, 0, 8, 0);
        string type = "";
        void Make() => f.Run("material.create", new JsonObject { ["name"] = "Custom frame" });
        void Cell(bool again) => RunCell(f, Outputs("joinery"), () =>
        {
            Make();
            if (again) Assert.Contains("already a material", Assert.Throws<CommandException>(Make).Message);
            var window = (string)f.Run("architecture.addWindow", new JsonObject { ["wallId"] = wall, ["along"] = 2 })!["id"]!;
            type = f.Model.RelatingOf(window, IfcClass.RelDefinesByType)!.Id;
            f.Run("architecture.joineryMaterials", new JsonObject { ["kind"] = "window", ["frame"] = "Custom frame" });
        });
        Cell(again: false);
        f.Run("architecture.addWindow", new JsonObject { ["wallId"] = wall, ["along"] = 6, ["typeId"] = type });

        Cell(again: true);

        Assert.Equal(1, f.Model.OfClass(IfcClass.Material).Count(m => m.Name == "Custom frame"));
    }

    [Fact]
    public void A_cell_making_a_material_again_gets_the_one_a_kept_type_names_by_its_id()
    {
        // A wall type's layer set names its material by id: a wall drawn by hand since with the cell's type keeps the type, its layer
        // set and the material, and the cell's material.create of that name gets it back, not the refusal of a second one.
        var f = New();
        string type = "";
        void Cell(string color) => RunCell(f, Outputs("types"), () =>
        {
            f.Run("material.create", new JsonObject { ["name"] = "Custom brick", ["color"] = color });
            type = (string)f.Run("architecture.createWallType", new JsonObject
            {
                ["name"] = "Brick 25",
                ["layers"] = new JsonArray(new JsonObject { ["material"] = "Custom brick", ["thickness"] = 0.25, ["core"] = true }),
            })!["id"]!;
        });
        Cell("#aa0000");
        var handDrawn = f.Wall(0, 0, 6, 0, typeId: type);
        var material = Materials.Find(f.Model, "Custom brick")!.Id;

        Cell("#00aa00");

        Assert.NotNull(f.Model.Get(handDrawn));
        Assert.Equal(material, Materials.Find(f.Model, "Custom brick")!.Id);
        Assert.Equal(1, f.Model.OfClass(IfcClass.Material).Count(m => m.Name == "Custom brick"));
        Assert.Equal("#00aa00", Materials.ColorOf(f.Model, material), ignoreCase: true);
    }

    [Fact]
    public void A_kept_type_another_cell_put_back_keeps_only_what_it_names_once_put_back()
    {
        // Cell x made a window type (kept: a window drawn by hand since stands in it); cell y gave it a new frame material. A Run all
        // that lists y first queues the type's restoration before x's record makes it a candidate: the type, kept, must count by the
        // values step (2) gives it back, or y's material stays, no one's and no cell's.
        var f = New();
        var wall = f.Wall(0, 0, 8, 0);
        string type = "";
        RunCell(f, Outputs("x"), () =>
        {
            var window = (string)f.Run("architecture.addWindow", new JsonObject { ["wallId"] = wall, ["along"] = 2 })!["id"]!;
            type = f.Model.RelatingOf(window, IfcClass.RelDefinesByType)!.Id;
        });
        f.Run("architecture.addWindow", new JsonObject { ["wallId"] = wall, ["along"] = 6, ["typeId"] = type });
        var before = f.Model.Get(type)!.Attrs.ToJsonString();
        RunCell(f, Outputs("y"), () => f.Run("architecture.joineryMaterials", new JsonObject { ["kind"] = "window", ["frame"] = "Temporary frame" }));
        Assert.NotNull(Materials.Find(f.Model, "Temporary frame"));

        f.Session.Connection = Kernel;
        try
        {
            f.Session.BeginCells("notebook", new JsonObject { ["source"] = Project, ["cells"] = new JsonArray("y", "x") }, out _);
            f.Session.Commit();
        }
        finally { f.Session.Connection = null; }

        Assert.NotNull(f.Model.Get(type));
        Assert.Equal(before, f.Model.Get(type)!.Attrs.ToJsonString());
        Assert.Null(Materials.Find(f.Model, "Temporary frame"));
    }

    [Fact]
    public void A_kept_material_made_again_without_its_image_leaves_an_image_the_project_had_apart_from_the_cell()
    {
        // The image was imported by hand, not by the cell: the material's deletion would have left it, so its remaking must too.
        var f = New();
        var wall = f.Wall(0, 0, 8, 0);
        const string onePixel = "iVBORw0KGgoAAAANSUhEUgAAAAEAAAABCAYAAAAfFcSJAAAADUlEQVR42mP8z8BQDwAEhQGAhKmMIQAAAABJRU5ErkJggg==";
        var image = (string)f.Run("image.add", new JsonObject { ["name"] = "oak.png", ["mime"] = "image/png", ["data"] = onePixel })!["id"]!;
        string type = "";
        void Cell(JsonObject call) => RunCell(f, Outputs("joinery"), () =>
        {
            f.Run("material.create", call);
            var window = (string)f.Run("architecture.addWindow", new JsonObject { ["wallId"] = wall, ["along"] = 2 })!["id"]!;
            type = f.Model.RelatingOf(window, IfcClass.RelDefinesByType)!.Id;
            f.Run("architecture.joineryMaterials", new JsonObject { ["kind"] = "window", ["frame"] = "Custom frame" });
        });
        Cell(new JsonObject { ["name"] = "Custom frame", ["textureImage"] = image });
        f.Run("architecture.addWindow", new JsonObject { ["wallId"] = wall, ["along"] = 6, ["typeId"] = type });
        var material = Materials.Find(f.Model, "Custom frame")!.Id;

        Cell(new JsonObject { ["name"] = "Custom frame" });

        Assert.Equal(material, Materials.Find(f.Model, "Custom frame")!.Id);
        Assert.Null(f.Model.Get(material)!.Str("textureImage"));
        Assert.NotNull(f.Model.Get(image));
    }

    [Fact]
    public void A_material_nothing_names_by_id_or_by_name_is_still_replaced_with_the_cell()
    {
        var f = New();
        RunCell(f, Outputs("materials"), () => f.Run("material.create", new JsonObject { ["name"] = "Unused paint" }));
        var first = Materials.Find(f.Model, "Unused paint")!.Id;
        RunCell(f, Outputs("materials"), () => { });
        Assert.Null(f.Model.Get(first));
    }

    [Fact]
    public void An_element_given_another_class_later_in_the_run_takes_back_its_own_id()
    {
        // Studio solids are made proxies, then classed: pairing by the class they ended as gave the next run's first proxy
        // the id of the first solid that stayed a proxy (a Hagia Sophia notebook's arches and tympana swapped ids).
        var f = new Fixture(new ArchitectureModule(), new Lapin.Drafting.DraftingModule(), new Lapin.Studio.StudioModule(), new ScriptingModule());
        f.Run("storey.create", []);
        var plan = (string)f.Run("view.create", new JsonObject { ["kind"] = "plan", ["storeyId"] = f.Storey })!["id"]!;
        string Box(double x, string name)
        {
            var shape = new JsonObject { ["type"] = "polyline", ["pts"] = new JsonArray(new JsonArray(x, 0), new JsonArray(x + 1, 0), new JsonArray(x + 1, 1), new JsonArray(x, 1)), ["closed"] = true };
            var profile = (string)f.Run("drafting.draw", new JsonObject { ["viewId"] = plan, ["shape"] = shape })!["ids"]![0]!;
            return (string)f.Run("studio.extrude", new JsonObject { ["profileId"] = profile, ["depth"] = 1, ["name"] = name })!["id"]!;
        }
        Dictionary<string, string> Run()
        {
            var ids = new Dictionary<string, string>();
            RunCell(f, Outputs("solids"), () =>
            {
                foreach (var (x, name) in new[] { (0.0, "arch"), (2.0, "tympanum"), (4.0, "pier") }) ids[name] = Box(x, name);
                f.Run("studio.setClass", new JsonObject { ["id"] = ids["arch"], ["class"] = "IfcMember" });
            });
            return ids;
        }
        var first = Run();
        Assert.Equal("IfcMember", f.Model.Get(first["arch"])!.Class);
        Assert.NotEqual("IfcMember", f.Model.Get(first["tympanum"])!.Class);
        var second = Run();
        Assert.Equal(first, second);
        Assert.Equal("arch", f.Model.Get(first["arch"])!.Name);
        Assert.Equal("tympanum", f.Model.Get(first["tympanum"])!.Name);
    }

    [Fact]
    public void A_failed_run_rolls_back_and_leaves_the_last_runs_result_and_record()
    {
        var f = New();
        var made = new List<string>();
        RunCell(f, Outputs("c1"), () => made.Add(AddWall(f, 0)));
        f.Session.Connection = Kernel;
        f.Session.BeginCells("walls", Outputs("c1"), out _);
        Assert.Empty(Walls(f));
        AddWall(f, 4);
        f.Session.Rollback();
        f.Session.Connection = null;
        Assert.Equal(made, Walls(f));
        Assert.Equal(made, ScriptOutputs.Read(ScriptOutputs.Find(f.Model, Project, "c1")!).Created.Where(m => m.Class == IfcClass.Wall).Select(m => m.Id));
        // And the next run reuses the ids again.
        var again = "";
        RunCell(f, Outputs("c1"), () => again = AddWall(f, 4));
        Assert.Equal(made[0], again);
    }

    [Fact]
    public void Select_and_delete_what_a_cell_made_and_the_element_says_who_made_it()
    {
        var f = New();
        var made = new List<string>();
        RunCell(f, Outputs("c1"), () => { made.Add(AddWall(f, 0)); made.Add(AddWall(f, 3)); });
        var described = f.Session.Query("scripting.cellOutputs", new JsonObject { ["source"] = Project, ["cell"] = "c1" })!;
        // Its elements only: not the wall type and materials the first wall brought.
        Assert.Equal(made.Order(), ((JsonArray)described["ids"]!).Select(n => (string)n!).Order());
        var by = f.Session.Query("scripting.madeBy", new JsonObject { ["id"] = made[0] })!;
        Assert.Equal("walls.py", (string?)by["script"]);
        Assert.Equal("c1", (string?)by["cell"]);
        Assert.Null(f.Session.Query("scripting.madeBy", new JsonObject { ["id"] = "nothing" }));

        f.Run("scripting.deleteCellOutputs", new JsonObject { ["source"] = Project, ["cell"] = "c1" });
        Assert.Empty(Walls(f));
        Assert.Equal("Delete what the cell made", f.Session.History.UndoLabel);
        Assert.Null(ScriptOutputs.Find(f.Model, Project, "c1"));
        f.Session.Undo();
        Assert.Equal(made.Order(), Walls(f).Order());
        Assert.NotNull(ScriptOutputs.Find(f.Model, Project, "c1"));
    }

    [Fact]
    public void A_project_scripts_record_is_saved_and_read_back_a_loose_notebooks_is_not_and_none_reaches_IFC()
    {
        var f = New();
        var made = "";
        RunCell(f, Outputs("c1"), () => made = AddWall(f, 0));
        RunCell(f, Outputs("c9", source: "mine:loose.py"), () => AddWall(f, 3));
        var path = Path.Combine(_dir, "outputs.lapin");
        PackageFiles.Save(f.Session, path);
        Assert.Equal("scripting", LapinPackage.Read(path).Classes[ScriptOutputs.Class]);

        var g = New();
        PackageFiles.Open(g.Session, path);
        Assert.NotNull(ScriptOutputs.Find(g.Model, Project, "c1"));
        Assert.Null(ScriptOutputs.Find(g.Model, "mine:loose.py", "c9"));
        Assert.Equal(2, Walls(g).Count);
        var again = "";
        RunCell(g, Outputs("c1"), () => again = AddWall(g, 0, 7));
        Assert.Equal(made, again);

        using var ms = new MemoryStream();
        IfcExport.Write(f.Session, ms, "outputs.ifc", new IfcExportOptions());
        var text = Encoding.UTF8.GetString(ms.ToArray());
        Assert.DoesNotContain("walls.py", text);
        Assert.DoesNotContain("loose.py", text);
        Assert.DoesNotContain("LapinScriptOutputs", text, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public void A_wall_and_the_relationships_it_is_in_are_renamed_together()
    {
        var f = New();
        var first = "";
        RunCell(f, Outputs("c1"), () => first = AddWall(f, 0));
        RunCell(f, Outputs("c1"), () => AddWall(f, 0, 8));
        // The wall is on its storey and has its layers under its old id: nothing names the id it was made with.
        Assert.Contains(f.Model.RelationsOf(first), r => r.Class == IfcClass.RelContainedInSpatialStructure);
        Assert.All(f.Model.Relations, r => Assert.All(r.Related.Prepend(r.Relating), id => Assert.NotNull(f.Model.Get(id))));
    }

    [Fact]
    public void The_hosts_script_run_carries_the_cell_and_the_window_is_asked_before_hand_edits_are_lost()
    {
        var spec = Lapin.Host.ScriptHost.OutputsOf(new JsonObject { ["cell"] = "k7f2", ["mode"] = "append" }, "project:a.py", "x = 1")!;
        Assert.Equal("project:a.py", (string?)spec["source"]);
        var cell = (JsonObject)((JsonArray)spec["cells"]!).Single()!;
        Assert.Equal("append", (string?)cell["mode"]);
        Assert.Equal(ScriptingModule.HashOf("x = 1"), (string?)cell["sha256"]);
        Assert.Null(Lapin.Host.ScriptHost.OutputsOf([], "project:a.py", "x = 1"));
        Assert.Equal("new:", (string?)Lapin.Host.ScriptHost.OutputsOf(new JsonObject { ["cell"] = "a" }, null, "")!["source"]);
        var all = Lapin.Host.ScriptHost.OutputsOf(new JsonObject { ["cells"] = new JsonArray(new JsonObject { ["id"] = "a", ["code"] = "1" }, new JsonObject { ["id"] = "b", ["code"] = "2" }) }, "mine:n.py", "")!;
        Assert.Equal(["a", "b"], ((JsonArray)all["cells"]!).Select(n => (string)n!["id"]!));
        Assert.Throws<CommandException>(() => ScriptOutputs.Parse(new JsonObject { ["source"] = "s", ["cells"] = new JsonArray("a", "a") }));
    }
}
