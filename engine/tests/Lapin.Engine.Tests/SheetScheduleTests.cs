using System.Text.Json.Nodes;
using Lapin.Architecture;
using Lapin.Architecture.Schedules;
using Lapin.Drawing;
using Lapin.Model;
using Lapin.Platform;
using Lapin.Platform.Cde;

namespace Lapin.Engine.Tests;

/// <summary>
/// The sheet index (in-app idea #300, decision 3320): a schedule of the project's sheets, worked out on every ask, grouped by
/// discipline in the user's order, kinds of drawing left out on request, revision and issue columns, placed on a sheet as any
/// schedule; the number, title and discipline typed in it go into the sheet.
/// </summary>
public class SheetScheduleTests
{
    static Fixture New() => new(new ArchitectureModule());

    static string Sheet(Fixture f, string number, string name, string? discipline = null, string? kind = null)
    {
        var a = new JsonObject { ["name"] = name, ["paper"] = "A3", ["number"] = number };
        if (discipline != null) a["discipline"] = discipline;
        if (kind != null) a["drawingType"] = kind;
        return (string)f.Run("sheet.create", a)!["id"]!;
    }

    static string Index(Fixture f, JsonObject? options = null)
    {
        var id = (string)f.Run("architecture.createSchedule", new JsonObject { ["kind"] = "sheets" })!["id"]!;
        if (options != null) { options["id"] = id; f.Run("architecture.updateSchedule", options); }
        return id;
    }

    static List<string> Lines(Fixture f, string id) =>
        [.. ((string)f.Session.Query("schedule.csv", new JsonObject { ["id"] = id })!).Split('\n', StringSplitOptions.RemoveEmptyEntries)];

    /// <summary>A plan view at 1:100, made to give a sheet a scale.</summary>
    static string Plan(Fixture f, double scale)
    {
        return (string)f.Run("view.create", new JsonObject { ["kind"] = "plan", ["storeyId"] = f.Storey, ["name"] = "Plan " + scale, ["scale"] = scale })!["id"]!;
    }

    static Fixture Project()
    {
        var f = New();
        f.Run("storey.create", []);
        Sheet(f, "A-102", "Ground floor plan", "Architecture");
        Sheet(f, "A-10", "Site plan", "Architecture");
        Sheet(f, "S-201", "Foundations", "Structure");
        Sheet(f, "G-001", "Cover sheet", "General");
        return f;
    }

    [Fact]
    public void It_lists_the_sheets_by_number_under_a_heading_for_each_discipline()
    {
        var f = Project();
        var id = Index(f);
        Assert.Equal("Sheet index", f.Model.Get(id)!.Name);
        Assert.Equal(
        [
            "Number,Title,Scale,Revision,Issue date",
            "Architecture,,,,", "A-10,Site plan,,,", "A-102,Ground floor plan,,,",
            "Structure,,,,", "S-201,Foundations,,,",
            "General,,,,", "G-001,Cover sheet,,,",
        ], Lines(f, id));
        // The kind is one the browser offers, and documents can show it.
        var kinds = (JsonArray)f.Session.Query("schedule.kinds", [])!;
        Assert.Contains(kinds, k => (string?)k!["kind"] == "sheets" && (string?)k["label"] == "Sheet index");
    }

    [Fact]
    public void It_follows_the_sheets_as_they_are_added_renumbered_and_retitled()
    {
        var f = Project();
        var id = Index(f, new JsonObject { ["groupBy"] = new JsonArray() });
        var site = f.Model.OfClass(Sheets.Class).First(s => s.Name == "Site plan").Id;
        f.Run("element.rename", new JsonObject { ["id"] = site, ["name"] = "Site and roof plan" });
        f.Run("element.update", new JsonObject { ["id"] = site, ["attrs"] = new JsonObject { ["number"] = "A-103" } });
        Sheet(f, "A-101", "Basement plan", "Architecture");
        Assert.Equal(
        [
            "Number,Title,Scale,Revision,Issue date",
            "A-101,Basement plan,,,", "A-102,Ground floor plan,,,", "A-103,Site and roof plan,,,", "G-001,Cover sheet,,,", "S-201,Foundations,,,",
        ], Lines(f, id));
    }

    [Fact]
    public void Disciplines_go_in_the_order_typed_by_name_or_code_the_others_after()
    {
        var f = Project();
        Sheet(f, "M-301", "Heating", "Mechanical");
        // G by its code (Sheet numbering's General is G), Structure by its name; Architecture and Mechanical after, the project's first.
        var id = Index(f, new JsonObject { ["disciplineOrder"] = new JsonArray("G", "structure") });
        var headings = Lines(f, id).Where(l => l.EndsWith(",,,,") && !l.Contains('-')).ToList();
        Assert.Equal(["General,,,,", "Structure,,,,", "Architecture,,,,", "Mechanical,,,,"], headings);
        Assert.Equal(["General", "Structure", "Architecture", "Mechanical"],
            SheetSchedule.Ordered(["Mechanical", "Architecture", "General", "Structure"], ["G", "structure"], SheetNumbering.Of(f.Model)));
    }

    [Fact]
    public void Sheets_of_a_kind_left_out_are_not_listed()
    {
        var f = Project();
        Sheet(f, "A-501", "Window shop drawings", "Architecture", "detail");
        var all = Index(f);
        Assert.Contains(Lines(f, all), l => l.StartsWith("A-501,"));
        var id = Index(f, new JsonObject { ["excludeKinds"] = new JsonArray("detail") });
        Assert.DoesNotContain(Lines(f, id), l => l.StartsWith("A-501,"));
        Assert.Contains(Lines(f, id), l => l.StartsWith("A-102,"));
        var options = (JsonObject)f.Session.Query("schedule.sheetOptions", [])!;
        Assert.Contains((JsonArray)options["kinds"]!, k => (string?)k!["id"] == "detail" && (int)k["count"]! == 1);
        Assert.Contains((JsonArray)options["disciplines"]!, d => (string?)d!["name"] == "Structure" && (string?)d["code"] == "S" && (int)d["count"]! == 1);
    }

    [Fact]
    public void Its_columns_are_chosen_and_read_the_views_scales_and_the_issues()
    {
        var f = Project();
        var plan = f.Model.OfClass(Sheets.Class).First(s => s.Name == "Ground floor plan").Id;
        f.Run("sheet.addViewport", new JsonObject { ["id"] = plan, ["viewId"] = Plan(f, 100), ["x"] = 150, ["y"] = 100 });
        f.Run("sheet.addViewport", new JsonObject { ["id"] = plan, ["viewId"] = Plan(f, 50), ["x"] = 300, ["y"] = 100 });
        f.Run("cde.recordIssue", new JsonObject
        {
            ["name"] = "Building permit", ["revision"] = "P02", ["status"] = "S4", ["container"] = "Shared",
            ["files"] = new JsonArray(new JsonObject { ["name"] = "A-102.pdf", ["kind"] = "pdf", ["sheetId"] = plan, ["sha256"] = "00", ["size"] = 1 }),
        });
        var id = Index(f, new JsonObject
        {
            ["groupBy"] = new JsonArray(), ["sheetColumns"] = new JsonArray("number", "discipline", "scale", "revision", "status", "issue", "date", "nonsense", "paper"),
        });
        var lines = Lines(f, id);
        Assert.Equal("Number,Discipline,Scale,Revision,Status,Last issue,Issue date,Paper", lines[0]);
        var date = Sheets.RevisionRows(f.Model, f.Model.Get(plan)!, null)[^1].Date;
        Assert.False(string.IsNullOrEmpty(date));
        Assert.Contains($"A-102,Architecture,\"1:50, 1:100\",P02,S4,Building permit,{date},A3", lines);
        Assert.Contains("A-10,Architecture,,,,,,A3", lines);
    }

    [Fact]
    public void Placed_on_a_sheet_it_draws_its_headings_across_the_table()
    {
        var f = Project();
        var id = Index(f);
        var cover = f.Model.OfClass(Sheets.Class).First(s => s.Name == "Cover sheet").Id;
        f.Run("sheet.addViewport", new JsonObject { ["id"] = cover, ["viewId"] = id, ["x"] = 150, ["y"] = 100 });
        var texts = Sheets.Compose(f.Session.Reader, f.Model.Get(cover)!).Pens.SelectMany(p => p.Texts).ToList();
        Assert.Contains(texts, t => t.Text == "Foundations");
        var heading = Assert.Single(texts, t => t.Text == "Structure");
        Assert.True(heading.Bold);
        // Live: a sheet retitled shows on the cover sheet at once.
        var s = f.Model.OfClass(Sheets.Class).First(x => x.Name == "Foundations").Id;
        f.Run("element.rename", new JsonObject { ["id"] = s, ["name"] = "Foundation plan" });
        Assert.Contains(Sheets.Compose(f.Session.Reader, f.Model.Get(cover)!).Pens.SelectMany(p => p.Texts), t => t.Text == "Foundation plan");
    }

    [Fact]
    public void No_column_line_runs_through_a_heading_row()
    {
        var grid = new ScheduleGrid("Sheets", ["Number", "Title"], [["Architecture", ""], ["A-101", "Plan"]]);
        var plain = ScheduleLayout.Table(grid, wrap: true);
        var headed = ScheduleLayout.Table(grid, wrap: true, headings: new HashSet<int> { 0 });
        double Vertical(List<ScheduleBand> b) => b[0].Pens.SelectMany(p => p.Segments).Where(sg => Math.Abs(sg.A.X - sg.B.X) < 1e-9 && sg.A.X > 1e-6 && sg.A.X < b[0].W - 1e-6).Sum(sg => Math.Abs(sg.B.Y - sg.A.Y));
        Assert.Equal(plain[0].H, Vertical(plain), 6);
        Assert.Equal(plain[0].H - 6, Vertical(headed), 6);
        // The heading does not widen the first column, and a long heading wraps at the table's width, not the column's.
        var wide = new ScheduleGrid("Sheets", ["No.", "Title"], [["Fire protection and life safety", ""], ["A-1", "Plan"]]);
        Assert.True(ScheduleLayout.Table(wide, headings: new HashSet<int> { 0 })[0].W < ScheduleLayout.Table(wide)[0].W);
    }

    [Fact]
    public void A_sort_by_a_column_keeps_each_group_under_its_heading()
    {
        var f = Project();
        Sheet(f, "A-001", "Zebra elevations", "Architecture");
        var id = Index(f, new JsonObject { ["sortBy"] = "c:Title", ["sortDesc"] = true });
        Assert.Equal(
        [
            "Number,Title,Scale,Revision,Issue date",
            "Architecture,,,,", "A-001,Zebra elevations,,,", "A-10,Site plan,,,", "A-102,Ground floor plan,,,",
            "Structure,,,,", "S-201,Foundations,,,",
            "General,,,,", "G-001,Cover sheet,,,",
        ], Lines(f, id));
    }

    [Fact]
    public void The_number_title_and_discipline_typed_in_the_index_go_into_the_sheet()
    {
        var f = Project();
        var id = Index(f, new JsonObject { ["sheetColumns"] = new JsonArray("number", "title", "discipline", "revision") });
        var s = f.Model.OfClass(Sheets.Class).First(x => x.Name == "Foundations").Id;
        void Type(string column, string text) => f.Run("architecture.scheduleCell", new JsonObject { ["id"] = id, ["entry"] = $"r:{s}#1", ["row"] = "c:" + column, ["text"] = text });
        Type("Title", "Foundation plan");
        Type("Number", "S-101");
        Type("Discipline", "Architecture");
        var sheet = f.Model.Get(s)!;
        Assert.Equal(("Foundation plan", "S-101", "Architecture"), (sheet.Name, sheet.Str("number"), sheet.Str("discipline")));
        Assert.Throws<CommandException>(() => Type("Number", "A-102"));
        Assert.Throws<CommandException>(() => Type("Title", " "));
        // A column that is not the sheet's own stays typed on the index.
        Type("Revision", "P09");
        Assert.Null(CdeCheckContext.Field(f.Model.Get(s)!, "revision"));
        Assert.Contains("S-101,Foundation plan,Architecture,P09", Lines(f, id));
    }
}
