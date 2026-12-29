using System.Text.Json.Nodes;
using Lapin.Architecture;
using Lapin.Architecture.Schedules;
using Lapin.Platform;

namespace Lapin.Engine.Tests;

/// <summary>
/// Group sums in a field schedule's formulas (docs/plan-schedules-2.md S3, decision 4882): <c>@total(field)</c> is the field's sum
/// over every row of the schedule, <c>@group(field)</c> its sum over the row's group (the innermost subtotal value, else the row's
/// grouping, else the whole schedule), worked out after the rows are read and never stored: a share of the total, a waste factor
/// on a group's sum.
/// </summary>
public class ScheduleGroupSumTests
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

    static string Make(Fixture f, JsonObject o) => (string)f.Run("architecture.createSchedule", new JsonObject { ["kind"] = "fields", ["name"] = "Rooms", ["fields"] = o })!["id"]!;

    static EditableGrid Grid(Fixture f, string id) => ScheduleEntity.SourceGrid(f.Session.Reader, f.Model.Get(id)!, new FieldSchedule());

    static JsonObject Options(JsonObject formula, bool subtotals) => new()
    {
        ["filter"] = new JsonObject { ["classes"] = A("IfcWall") },
        ["columns"] = A(
            new JsonObject { ["field"] = "Storey" },
            new JsonObject { ["field"] = "Room", ["aggregate"] = "first" },
            new JsonObject { ["field"] = "Area", ["decimals"] = 0 },
            formula),
        ["sort"] = A("Storey", "Room"),
        ["subtotals"] = subtotals ? A("Storey") : new JsonArray(),
        ["subtotalsUnder"] = subtotals,
    };

    [Fact]
    public void A_rows_share_of_the_schedules_total()
    {
        var f = Rooms();
        var g = Grid(f, Make(f, Options(new JsonObject { ["formula"] = "Area * 100 / @total(Area)", ["heading"] = "Share (%)", ["decimals"] = 1 }, subtotals: false)));
        Assert.Equal(["K1", "1", "5", "11.9"], g.Rows[0].Cells);
        Assert.Equal(["K1", "3", "12", "28.6"], g.Rows[2].Cells);
        Assert.Equal(["K2", "2", "10", "23.8"], g.Rows[4].Cells);
        Assert.Equal(["Total", "", "42", "100.0"], g.Rows[^1].Cells);
    }

    [Fact]
    public void A_rows_share_of_its_groups_sum_and_the_groups_footer()
    {
        var f = Rooms();
        var g = Grid(f, Make(f, Options(new JsonObject { ["formula"] = "Area / @group(Area)", ["decimals"] = 2 }, subtotals: true)));
        Assert.Equal(
            [["K1", "1", "5", "0.19"], ["K1", "2", "10", "0.37"], ["K1", "3", "12", "0.44"], ["K1", "Total", "27", "1.00"],
             ["K2", "1", "5", "0.33"], ["K2", "2", "10", "0.67"], ["K2", "Total", "15", "1.00"], ["Total", "", "42", "2.00"]],
            g.Rows.Select(r => r.Cells.ToArray()));
    }

    [Fact]
    public void A_waste_factor_on_the_groups_sum_and_a_group_by_the_rows_grouping()
    {
        var f = Rooms();
        var o = new JsonObject
        {
            ["filter"] = new JsonObject { ["classes"] = A("IfcWall") },
            ["groupBy"] = A("Storey"),
            ["count"] = false,
            ["columns"] = A(
                new JsonObject { ["field"] = "Area", ["decimals"] = 0 },
                // Each element's value is its group's sum: the group's row shows it once, not summed again.
                new JsonObject { ["formula"] = "@group(Area) * 1.1", ["aggregate"] = "first", ["decimals"] = 1 }),
        };
        var g = Grid(f, Make(f, o));
        Assert.Equal([["K1", "27", "29.7"], ["K2", "15", "16.5"], ["Total", "42", ""]], g.Rows.Select(r => r.Cells.ToArray()));
    }

    [Fact]
    public void Group_sums_work_in_a_text_formula_too()
    {
        var f = Rooms();
        var g = Grid(f, Make(f, Options(new JsonObject { ["formula"] = "{Storey}: {= @group(Area)} of {= @total(Area)}" }, subtotals: true)));
        Assert.Equal("K1: 27 of 42", g.Rows[0].Cells[3]);
        Assert.Equal("K2: 15 of 42", g.Rows[4].Cells[3]);
        // Without subtotals or grouping a row's group is the whole schedule.
        var whole = Grid(f, Make(f, Options(new JsonObject { ["formula"] = "{= @group(Area)} of {= @total(Area)}" }, subtotals: false)));
        Assert.Equal("42 of 42", whole.Rows[0].Cells[3]);
    }

    [Fact]
    public void The_sums_follow_the_model()
    {
        var f = Rooms();
        var id = Make(f, Options(new JsonObject { ["formula"] = "Area * 100 / @total(Area)", ["decimals"] = 0 }, subtotals: false));
        var wall = f.Wall(0, 30, 2, 30);
        f.Run("element.setParam", new JsonObject { ["id"] = wall, ["name"] = "Storey", ["kind"] = "text", ["value"] = "K3" });
        f.Run("element.setParam", new JsonObject { ["id"] = wall, ["name"] = "Area", ["kind"] = "number", ["value"] = 8 });
        var g = Grid(f, id);
        Assert.Equal(["K3", "", "8", "16"], g.Rows[5].Cells);
        Assert.Equal(["Total", "", "50", "100"], g.Rows[^1].Cells);
    }

    [Theory]
    [InlineData("Area / @total()")]
    [InlineData("Area / @total")]
    [InlineData("Area / @sum(Area)")]
    public void A_group_name_without_its_field_or_of_another_kind_is_refused(string formula)
    {
        var f = Rooms();
        var e = Assert.Throws<CommandException>(() => Make(f, Options(new JsonObject { ["formula"] = formula }, subtotals: false)));
        Assert.Contains("@total", e.Message);
    }
}
