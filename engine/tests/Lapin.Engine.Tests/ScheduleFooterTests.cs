using System.Text.Json.Nodes;
using Lapin.Architecture;
using Lapin.Architecture.Schedules;
using Lapin.Platform;

namespace Lapin.Engine.Tests;

/// <summary>
/// A field schedule's subtotals under each group (forum topic 121, benlungu): with <c>subtotalsUnder</c> the totals line of each
/// value of the subtotal fields comes right after its rows instead of after all of them; the grand total stays last.
/// </summary>
public class ScheduleFooterTests
{
    static JsonArray A(params JsonNode[] items) => new(items);

    static Fixture Rooms()
    {
        var f = new Fixture(new ArchitectureModule());
        (string Storey, int Room, double Area)[] rooms = [("K2", 1, 5), ("K1", 1, 5), ("K1", 2, 10), ("K2", 2, 10), ("K1", 3, 12)];
        var y = 0.0;
        foreach (var r in rooms)
        {
            var w = f.Wall(0, y, 2, y);
            y += 3;
            void Set(string name, string kind, JsonNode value) => f.Run("element.setParam", new JsonObject { ["id"] = w, ["name"] = name, ["kind"] = kind, ["value"] = value });
            Set("Storey", "text", r.Storey);
            Set("Room", "number", r.Room);
            Set("Area", "number", r.Area);
        }
        return f;
    }

    static JsonObject Options(bool under) => new()
    {
        ["filter"] = new JsonObject { ["classes"] = A("IfcWall") },
        ["columns"] = A(
            new JsonObject { ["field"] = "Storey" },
            new JsonObject { ["field"] = "Room", ["aggregate"] = "first" },
            new JsonObject { ["field"] = "Area", ["decimals"] = 0 }),
        ["sort"] = A("Room"),
        ["subtotals"] = A("Storey"),
        ["subtotalsUnder"] = under,
    };

    static EditableGrid Grid(Fixture f, JsonObject o)
    {
        var id = (string)f.Run("architecture.createSchedule", new JsonObject { ["kind"] = "fields", ["name"] = "Rooms", ["fields"] = o })!["id"]!;
        return ScheduleEntity.SourceGrid(f.Session.Reader, f.Model.Get(id)!, new FieldSchedule());
    }

    [Fact]
    public void Each_groups_totals_line_comes_under_its_rows_and_the_grand_total_stays_last()
    {
        var g = Grid(Rooms(), Options(under: true));
        Assert.Equal(
            [["K1", "1", "5"], ["K1", "2", "10"], ["K1", "3", "12"], ["K1", "Total", "27"], ["K2", "1", "5"], ["K2", "2", "10"], ["K2", "Total", "15"], ["Total", "", "42"]],
            g.Rows.Select(r => r.Cells.ToArray()));
    }

    [Fact]
    public void Without_the_option_the_totals_lines_stay_after_all_the_rows_as_before()
    {
        var g = Grid(Rooms(), Options(under: false));
        Assert.Equal(["K2", "1", "5"], g.Rows[0].Cells);
        Assert.Equal(["K1", "3", "12"], g.Rows[4].Cells);
        Assert.Equal(["K1", "Total", "27"], g.Rows[5].Cells);
        Assert.Equal(["K2", "Total", "15"], g.Rows[6].Cells);
        Assert.Equal(["Total", "", "42"], g.Rows[7].Cells);
    }

    [Fact]
    public void The_option_is_kept_with_the_schedule_and_its_template()
    {
        var f = Rooms();
        var id = (string)f.Run("architecture.createSchedule", new JsonObject { ["kind"] = "fields", ["name"] = "Rooms", ["fields"] = Options(under: true) })!["id"]!;
        var template = (JsonObject)f.Session.Query("schedule.exportTemplate", new JsonObject { ["id"] = id })!;
        Assert.True((bool)template["template"]!["fields"]!["subtotalsUnder"]!);
        Assert.True(FieldScheduleOptions.Of(f.Model.Get(id)).SubtotalsUnder);
    }
}
