using System.Text.Json.Nodes;
using Lapin.Architecture;
using Lapin.Drafting;
using Lapin.Model;
using Lapin.Platform;
using Lapin.Protocol;

namespace Lapin.Engine.Tests;

/// <summary>
/// Sheet numbering by discipline and kind of drawing (in-app report #289): the project's scheme in Drafting standards, a pattern of
/// <c>{discipline}</c>, <c>{type}</c>, <c>{number}</c> and <c>{seq}</c>, the next free number of a series proposed for a new sheet,
/// numbers never taken twice, a sheet renumbered on demand in one step; no scheme: the numbers Lapin gave before.
/// </summary>
public sealed class SheetNumberingTests
{
    static Fixture F() => new(new ArchitectureModule(), new DraftingModule());

    static string Sheet(Fixture f, JsonObject? extra = null)
    {
        var a = new JsonObject { ["name"] = "Sheet", ["paper"] = "A3" };
        foreach (var (k, v) in extra ?? []) a[k] = v?.DeepClone();
        return (string)f.Run("sheet.create", a)!["id"]!;
    }

    static string Number(Fixture f, string id) => f.Model.Get(id)!.Str("number")!;

    static void On(Fixture f, JsonObject? over = null)
    {
        var s = new JsonObject { ["on"] = true };
        foreach (var (k, v) in over ?? []) s[k] = v?.DeepClone();
        f.Run("sheetNumbering.set", new JsonObject { ["scheme"] = s });
    }

    [Fact]
    public void Without_a_scheme_sheets_are_numbered_as_before()
    {
        var f = F();
        Assert.Equal("A-101", Number(f, Sheet(f)));
        Assert.Equal("A-102", Number(f, Sheet(f, new JsonObject { ["drawingType"] = "section", ["discipline"] = "Structure" })));
        var q = (JsonObject)f.Session.Query("sheetNumbering.get", new JsonObject())!;
        Assert.False((bool)q["scheme"]!["on"]!);
        Assert.Null(Spatial.Project(f.Model)!.Attrs[SheetNumbering.Key]);
    }

    [Fact]
    public void The_pattern_reads_discipline_type_number_seq_and_formulas()
    {
        var s = SheetNumbering.Default with { On = true };
        var plan = s.Type("plan")!;
        Assert.Equal("A-101", SheetNumbering.Expand(s, "A", plan, 1));
        Assert.Equal("A-103", SheetNumbering.Expand(s, "A", plan, 3));
        Assert.Equal("A-001", SheetNumbering.Expand(s, "A", s.Type("general")!, 1));
        Assert.Equal("AP02", SheetNumbering.Expand(s with { Pattern = "{discipline}{type}{seq}" }, "A", plan, 2));
        Assert.Equal("S.110", SheetNumbering.Expand(s with { Pattern = "{discipline}.{number}" }, "S", plan with { Step = 10 }, 1));
        Assert.Equal("K-20", SheetNumbering.Expand(s with { Pattern = "{discipline}-{= seq * 10}" }, "K", plan, 2));
    }

    [Fact]
    public void A_new_sheet_takes_the_next_free_number_of_its_discipline_and_kind()
    {
        var f = F();
        On(f);
        Assert.Equal("A-101", Number(f, Sheet(f, new JsonObject { ["drawingType"] = "plan" })));
        Assert.Equal("A-102", Number(f, Sheet(f, new JsonObject { ["drawingType"] = "plan" })));
        Assert.Equal("A-401", Number(f, Sheet(f, new JsonObject { ["drawingType"] = "section" })));
        Assert.Equal("S-101", Number(f, Sheet(f, new JsonObject { ["drawingType"] = "plan", ["discipline"] = "Structure" })));
        Assert.Equal("A-001", Number(f, Sheet(f)));
        // A number typed is kept, and never given again.
        var typed = Sheet(f, new JsonObject { ["drawingType"] = "plan", ["number"] = "a-103" });
        Assert.Equal("a-103", Number(f, typed));
        Assert.Null(f.Model.Get(typed)!.Attrs[SheetNumbering.AutoKey]);
        Assert.Equal("A-104", Number(f, Sheet(f, new JsonObject { ["drawingType"] = "plan" })));
        // A discipline the table does not list: its first letter.
        Assert.Equal("L-601", Number(f, Sheet(f, new JsonObject { ["drawingType"] = "detail", ["discipline"] = "landscape" })));
        // The next number proposed, before the sheet is made.
        var next = (JsonObject)f.Session.Query("sheetNumbering.get", new JsonObject { ["discipline"] = "Architecture" })!;
        Assert.Equal("A-105", (string?)next["next"]!["plan"]);
        Assert.Equal("A-301", (string?)next["next"]!["elevation"]);
    }

    [Fact]
    public void The_kind_comes_from_the_view_placed_and_an_auto_number_follows_the_first_view()
    {
        var f = F();
        On(f);
        var south = (string)f.Run("view.create", new JsonObject { ["kind"] = "elevation", ["direction"] = "south" })!["id"]!;
        Assert.Equal("A-301", Number(f, Sheet(f, new JsonObject { ["viewId"] = south })));
        // A sheet made empty is in the general series; its first view puts it in the view's, in the same step.
        var empty = Sheet(f);
        Assert.Equal("A-001", Number(f, empty));
        f.Run("sheet.addViewport", new JsonObject { ["id"] = empty, ["viewId"] = "plan:" + f.Storey });
        Assert.Equal("A-101", Number(f, empty));
        f.Session.Undo();
        Assert.Equal("A-001", Number(f, empty));
        Assert.Empty(Sheets.Viewports(f.Model.Get(empty)!));
        // A typed number stays what was typed.
        var typed = Sheet(f, new JsonObject { ["number"] = "X1" });
        f.Run("sheet.addViewport", new JsonObject { ["id"] = typed, ["viewId"] = "plan:" + f.Storey });
        Assert.Equal("X1", Number(f, typed));
    }

    [Fact]
    public void Sheets_are_renumbered_on_demand_in_one_step_keeping_their_order_and_ids()
    {
        var f = F();
        var south = (string)f.Run("view.create", new JsonObject { ["kind"] = "elevation", ["direction"] = "south" })!["id"]!;
        var a = Sheet(f, new JsonObject { ["viewId"] = "plan:" + f.Storey });
        var b = Sheet(f, new JsonObject { ["viewId"] = south });
        var c = Sheet(f);
        var d = Sheet(f, new JsonObject { ["discipline"] = "Structure", ["drawingType"] = "plan" });
        Assert.Equal(["A-101", "A-102", "A-103", "A-104"], new[] { a, b, c, d }.Select(id => Number(f, id)));
        On(f);
        var preview = (JsonArray)f.Session.Query("sheets.renumberPreview", new JsonObject())!["rows"]!;
        Assert.Equal(["A-101→A-101", "A-102→A-301", "A-103→A-001", "A-104→S-101"],
            preview.Select(r => $"{(string?)r!["from"]}→{(string?)r["to"]}"));
        f.Run("sheets.renumber", new JsonObject());
        Assert.Equal(["A-101", "A-301", "A-001", "S-101"], new[] { a, b, c, d }.Select(id => Number(f, id)));
        Assert.Equal(4, f.Model.OfClass(Sheets.Class).Count());
        f.Session.Undo();
        Assert.Equal(["A-101", "A-102", "A-103", "A-104"], new[] { a, b, c, d }.Select(id => Number(f, id)));
        // Only those chosen; the others' numbers stay taken.
        f.Run("sheets.renumber", new JsonObject { ["ids"] = new JsonArray(b) });
        Assert.Equal(["A-101", "A-301", "A-103", "A-104"], new[] { a, b, c, d }.Select(id => Number(f, id)));
    }

    [Fact]
    public void Renumbering_never_gives_two_sheets_one_number()
    {
        var f = F();
        On(f);
        var x = Sheet(f, new JsonObject { ["drawingType"] = "plan", ["number"] = "A-101" });
        var y = Sheet(f, new JsonObject { ["drawingType"] = "plan", ["number"] = "A-150" });
        var z = Sheet(f, new JsonObject { ["drawingType"] = "plan", ["number"] = "A-102" });
        // y alone: A-101 and A-102 are kept by the others.
        f.Run("sheets.renumber", new JsonObject { ["ids"] = new JsonArray(y) });
        Assert.Equal("A-103", Number(f, y));
        // All: in the order of their numbers, packed.
        f.Run("sheets.renumber", new JsonObject());
        Assert.Equal(["A-101", "A-102", "A-103"], new[] { x, z, y }.Select(id => Number(f, id)));
        var numbers = f.Model.OfClass(Sheets.Class).Select(s => s.Str("number")).ToList();
        Assert.Equal(numbers.Count, numbers.Distinct(StringComparer.OrdinalIgnoreCase).Count());
    }

    [Fact]
    public void The_scheme_is_checked_saved_on_the_project_and_reset()
    {
        var f = F();
        Assert.Throws<CommandException>(() => On(f, new JsonObject { ["pattern"] = "{discipline}-X" }));
        Assert.Throws<CommandException>(() => On(f, new JsonObject { ["types"] = new JsonArray(
            new JsonObject { ["id"] = "plan", ["name"] = "Plan", ["series"] = 100 }, new JsonObject { ["id"] = "plan", ["name"] = "Plan 2", ["series"] = 200 }) }));
        Assert.Throws<CommandException>(() => On(f, new JsonObject { ["width"] = 0 }));
        On(f, new JsonObject
        {
            ["disciplines"] = new JsonArray(new JsonObject { ["name"] = "Architecture", ["code"] = "AR" }, new JsonObject { ["name"] = "Structure", ["code"] = "K" }),
            ["types"] = new JsonArray(new JsonObject { ["id"] = "plan", ["name"] = "Plan", ["code"] = "P", ["series"] = 1000, ["step"] = 10 },
                new JsonObject { ["name"] = "Fire strategy", ["code"] = "F", ["series"] = 8000 }),
            ["width"] = 4,
        });
        var saved = (JsonObject)Spatial.Project(f.Model)!.Attrs[SheetNumbering.Key]!;
        Assert.True((bool)saved["on"]!);
        Assert.Equal("AR-1010", Number(f, Sheet(f, new JsonObject { ["drawingType"] = "plan" })));
        Assert.Equal("K-8001", Number(f, Sheet(f, new JsonObject { ["drawingType"] = "fire-strategy", ["discipline"] = "Structure" })));
        Assert.Throws<CommandException>(() => Sheet(f, new JsonObject { ["drawingType"] = "nonesuch" }));
        f.Run("sheetNumbering.set", new JsonObject { ["scheme"] = null });
        Assert.Null(Spatial.Project(f.Model)!.Attrs[SheetNumbering.Key]);
    }

    [Fact]
    public void Renumbering_sheets_is_the_hosts_and_needs_the_scheme_on()
    {
        static JsonObject Call(string command) => new() { ["command"] = command, ["args"] = new JsonObject() };
        Assert.Equal("Only the host can do that.", EngineDispatcher.AllowedRemote("doc.execute", Call("sheets.renumber"), "editor"));
        Assert.Null(EngineDispatcher.AllowedRemote("doc.execute", Call("sheetNumbering.set"), "editor"));
        var f = F();
        Sheet(f);
        Assert.Throws<CommandException>(() => f.Run("sheets.renumber", new JsonObject()));
    }
}
