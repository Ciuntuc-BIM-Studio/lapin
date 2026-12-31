using System.Text.Json.Nodes;
using Lapin.Architecture;
using Lapin.Architecture.Schedules;
using Lapin.Platform;

namespace Lapin.Engine.Tests;

/// <summary>
/// A field schedule's column hidden on sheets only (docs/plan-schedules-2.md S4, decision 4883): <c>sheetHidden</c> keeps the
/// column in the schedule's table (the editor shows it greyed, the CSV and the workbook keep it, a formula or a sort may still
/// use it) and leaves it out of what a sheet draws, and so of the PDF and the DXF made from the sheet.
/// </summary>
public class ScheduleSheetHiddenTests
{
    static JsonArray A(params JsonNode[] items) => new(items);

    static (Fixture F, string Id) Make(bool hidden)
    {
        var f = new Fixture(new ArchitectureModule());
        (string Code, double Cost)[] rows = [("W-01", 120), ("W-02", 340)];
        var y = 0.0;
        foreach (var r in rows)
        {
            var w = f.Wall(0, y, 2, y);
            y += 3;
            f.Run("element.setParam", new JsonObject { ["id"] = w, ["name"] = "Code", ["kind"] = "text", ["value"] = r.Code });
            f.Run("element.setParam", new JsonObject { ["id"] = w, ["name"] = "Cost", ["kind"] = "number", ["value"] = r.Cost });
        }
        var cost = new JsonObject { ["field"] = "Cost", ["heading"] = "Internal cost", ["decimals"] = 0 };
        if (hidden) cost["sheetHidden"] = true;
        var o = new JsonObject
        {
            ["filter"] = new JsonObject { ["classes"] = A("IfcWall") },
            ["columns"] = A(new JsonObject { ["field"] = "Code", ["heading"] = "Code" }, cost, new JsonObject { ["field"] = "Cost", ["heading"] = "Cost x2", ["formula"] = "Cost * 2", ["decimals"] = 0 }),
        };
        var id = (string)f.Run("architecture.createSchedule", new JsonObject { ["kind"] = "fields", ["name"] = "Walls", ["fields"] = o })!["id"]!;
        return (f, id);
    }

    static List<string> SheetTexts(Fixture f, string id) =>
        [.. new ScheduleEntity().Pages(f.Session.Reader, f.Model.Get(id)!, 380, null).SelectMany(p => p.Pens).SelectMany(p => p.Texts).Select(t => t.Text)];

    [Fact]
    public void A_column_hidden_on_sheets_is_not_drawn_there()
    {
        var (f, id) = Make(hidden: true);
        var texts = SheetTexts(f, id);
        Assert.Contains("Code", texts);
        Assert.Contains("Cost x2", texts);
        Assert.Contains("680", texts);
        Assert.DoesNotContain("Internal cost", texts);
        Assert.DoesNotContain("340", texts);
    }

    [Fact]
    public void It_stays_in_the_schedules_table_marked_and_in_the_csv()
    {
        var (f, id) = Make(hidden: true);
        var g = ScheduleEntity.SourceGrid(f.Session.Reader, f.Model.Get(id)!, new FieldSchedule());
        Assert.Equal(["Code", "Internal cost", "Cost x2"], g.Columns.Select(c => c.Label));
        Assert.Equal(["c:Internal cost"], g.SheetHidden);
        var json = ScheduleGrids.ToJson(g);
        Assert.True((bool)json["columns"]![1]!["sheetHidden"]!);
        Assert.Null(json["columns"]![0]!["sheetHidden"]);
        var csv = (string)f.Session.Query("schedule.csv", new JsonObject { ["id"] = id })!;
        Assert.Contains("Internal cost", csv);
        Assert.Contains("340", csv);
    }

    [Fact]
    public void Without_the_flag_every_column_is_drawn_as_before()
    {
        var (f, id) = Make(hidden: false);
        var texts = SheetTexts(f, id);
        Assert.Contains("Internal cost", texts);
        Assert.Contains("340", texts);
        Assert.Empty(ScheduleEntity.SourceGrid(f.Session.Reader, f.Model.Get(id)!, new FieldSchedule()).SheetHidden);
    }

    [Fact]
    public void The_flag_is_kept_with_the_schedule_and_its_template()
    {
        var (f, id) = Make(hidden: true);
        Assert.True(FieldScheduleOptions.Of(f.Model.Get(id)).Columns[1].SheetHidden);
        var template = (JsonObject)f.Session.Query("schedule.exportTemplate", new JsonObject { ["id"] = id })!;
        Assert.True((bool)template["template"]!["fields"]!["columns"]![1]!["sheetHidden"]!);
        Assert.Null(template["template"]!["fields"]!["columns"]![0]!["sheetHidden"]);
    }
}
