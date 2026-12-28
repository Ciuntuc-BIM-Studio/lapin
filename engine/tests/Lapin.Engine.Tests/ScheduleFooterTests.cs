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

    // ------------------------------------------------------------ S2: nested footers and group headings (decision 4881)

    static Fixture Typed()
    {
        var f = new Fixture(new ArchitectureModule());
        (string Storey, string Type, string Name, double Area)[] rooms = [("K1", "A", "R1", 5), ("K1", "B", "R2", 10), ("K2", "A", "R3", 5), ("K1", "A", "R4", 12)];
        var y = 0.0;
        foreach (var r in rooms)
        {
            var w = f.Wall(0, y, 2, y);
            y += 3;
            void Set(string name, string kind, JsonNode value) => f.Run("element.setParam", new JsonObject { ["id"] = w, ["name"] = name, ["kind"] = kind, ["value"] = value });
            Set("Storey", "text", r.Storey);
            Set("Lot", "text", r.Type);
            Set("Code", "text", r.Name);
            Set("Area", "number", r.Area);
        }
        return f;
    }

    static JsonObject Nested(bool under, bool headings) => new()
    {
        ["filter"] = new JsonObject { ["classes"] = A("IfcWall") },
        ["columns"] = A(new JsonObject { ["field"] = "Storey" }, new JsonObject { ["field"] = "Lot" }, new JsonObject { ["field"] = "Code" }, new JsonObject { ["field"] = "Area", ["decimals"] = 0 }),
        ["sort"] = A("Area"),
        ["subtotals"] = A("Storey", "Lot"),
        ["subtotalsUnder"] = under,
        ["groupHeadings"] = headings,
    };

    [Fact]
    public void Subtotals_by_two_fields_give_a_footer_at_each_level_under_its_rows()
    {
        var g = Grid(Typed(), Nested(under: true, headings: false));
        Assert.Equal(
            [
                ["K1", "A", "R1", "5"], ["K1", "A", "R4", "12"], ["K1", "A", "Total", "17"],
                ["K1", "B", "R2", "10"], ["K1", "B", "Total", "10"],
                ["K1", "Total", "", "27"],
                ["K2", "A", "R3", "5"], ["K2", "A", "Total", "5"],
                ["K2", "Total", "", "5"],
                ["Total", "", "", "32"],
            ],
            g.Rows.Select(r => r.Cells.ToArray()));
        Assert.All(g.Rows.Where(r => r.Cells.Contains("Total")), r => Assert.True(r.Total));
    }

    [Fact]
    public void Group_headings_stand_over_each_groups_rows_at_each_level()
    {
        var g = Grid(Typed(), Nested(under: true, headings: true));
        Assert.Equal(
            [
                ["K1", "", "", ""], ["A", "", "", ""], ["K1", "A", "R1", "5"], ["K1", "A", "R4", "12"], ["K1", "A", "Total", "17"],
                ["B", "", "", ""], ["K1", "B", "R2", "10"], ["K1", "B", "Total", "10"],
                ["K1", "Total", "", "27"],
                ["K2", "", "", ""], ["A", "", "", ""], ["K2", "A", "R3", "5"], ["K2", "A", "Total", "5"],
                ["K2", "Total", "", "5"],
                ["Total", "", "", "32"],
            ],
            g.Rows.Select(r => r.Cells.ToArray()));
        Assert.Equal([0, 1, 5, 9, 10], g.Headings().Order());
    }

    [Fact]
    public void Headings_without_footers_under_keep_the_totals_lines_after_the_rows()
    {
        var g = Grid(Typed(), Nested(under: false, headings: true));
        Assert.Equal(["K1", "", "", ""], g.Rows[0].Cells);
        Assert.Equal(["K1", "A", "R4", "12"], g.Rows[3].Cells);
        Assert.Equal(["K2", "A", "R3", "5"], g.Rows[8].Cells);
        // The lines of each pair of values after every row, as without headings.
        Assert.Equal(["K1", "A", "Total", "17"], g.Rows[9].Cells);
        Assert.Equal(["Total", "", "", "32"], g.Rows[^1].Cells);
    }

    [Fact]
    public void A_column_sort_keeps_each_groups_rows_between_its_heading_and_its_footer()
    {
        var f = Typed();
        var id = (string)f.Run("architecture.createSchedule", new JsonObject { ["kind"] = "fields", ["name"] = "Rooms", ["fields"] = Nested(under: true, headings: true) })!["id"]!;
        f.Run("architecture.updateSchedule", new JsonObject { ["id"] = id, ["sortBy"] = "c:Area", ["sortDesc"] = true });
        var g = ScheduleEntity.SourceGrid(f.Session.Reader, f.Model.Get(id)!, new FieldSchedule());
        Assert.Equal(["K1", "A", "R4", "12"], g.Rows[2].Cells);
        Assert.Equal(["K1", "A", "R1", "5"], g.Rows[3].Cells);
        Assert.Equal(["K1", "A", "Total", "17"], g.Rows[4].Cells);
        Assert.Equal(["Total", "", "", "32"], g.Rows[^1].Cells);
    }

    [Fact]
    public void Group_headings_are_kept_with_the_schedule_and_its_template()
    {
        var f = Typed();
        var id = (string)f.Run("architecture.createSchedule", new JsonObject { ["kind"] = "fields", ["name"] = "Rooms", ["fields"] = Nested(under: true, headings: true) })!["id"]!;
        Assert.True(FieldScheduleOptions.Of(f.Model.Get(id)).GroupHeadings);
        var template = (JsonObject)f.Session.Query("schedule.exportTemplate", new JsonObject { ["id"] = id })!;
        Assert.True((bool)template["template"]!["fields"]!["groupHeadings"]!);
    }
}
