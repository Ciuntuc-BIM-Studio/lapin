using System.Text.Json.Nodes;
using Lapin.Architecture;
using Lapin.Architecture.Schedules;
using Lapin.Platform;

namespace Lapin.Engine.Tests;

/// <summary>
/// A field schedule keeps a text that only looks like a number as it is written (a mark „001”, a code „1.10”, decision 4910):
/// a text field is shown as its text; a number (or a text that writes the number as a number writes itself) as a number,
/// with the column's decimals when it has any.
/// </summary>
public class ScheduleTextFieldTests
{
    static JsonArray A(params JsonNode[] items) => new(items);

    static Fixture Walls(params (string Code, double Length)[] walls)
    {
        var f = new Fixture(new ArchitectureModule());
        var y = 0.0;
        foreach (var (code, length) in walls)
        {
            var w = f.Wall(0, y, 2, y);
            y += 3;
            f.Run("element.setParam", new JsonObject { ["id"] = w, ["name"] = "Code", ["kind"] = "text", ["value"] = code });
            f.Run("element.setParam", new JsonObject { ["id"] = w, ["name"] = "Len", ["kind"] = "number", ["value"] = length });
        }
        return f;
    }

    static EditableGrid Grid(Fixture f, JsonObject o)
    {
        var id = (string)f.Run("architecture.createSchedule", new JsonObject { ["kind"] = "fields", ["name"] = "Walls", ["fields"] = o })!["id"]!;
        return ScheduleEntity.SourceGrid(f.Session.Reader, f.Model.Get(id)!, new FieldSchedule());
    }

    [Fact]
    // In order as their numbers (1, 1.1, 10), each written as it is.
    public void A_mark_written_with_leading_zeros_keeps_them_on_its_row()
    {
        var g = Grid(Walls(("001", 2), ("010", 3.5), ("1.10", 4)), new JsonObject
        {
            ["filter"] = new JsonObject { ["classes"] = A("IfcWall") },
            ["columns"] = A(new JsonObject { ["field"] = "Code" }, new JsonObject { ["field"] = "Len" }),
            ["totals"] = false,
        });
        Assert.Equal([["001", "2"], ["1.10", "4"], ["010", "3.5"]], g.Rows.Select(r => r.Cells.ToArray()));
    }

    [Fact]
    public void Grouped_by_another_field_a_text_listed_or_first_keeps_its_text_too()
    {
        var g = Grid(Walls(("001", 2), ("002", 2), ("007", 3)), new JsonObject
        {
            ["filter"] = new JsonObject { ["classes"] = A("IfcWall") },
            ["groupBy"] = A("Len"),
            ["columns"] = A(new JsonObject { ["field"] = "Code" }),
            ["count"] = false,
            ["totals"] = false,
        });
        Assert.Equal([["2", "001, 002"], ["3", "007"]], g.Rows.Select(r => r.Cells.ToArray()));
    }

    [Fact]
    public void A_text_column_given_decimals_is_read_as_a_number_as_before()
    {
        var g = Grid(Walls(("001", 2)), new JsonObject
        {
            ["filter"] = new JsonObject { ["classes"] = A("IfcWall") },
            ["columns"] = A(new JsonObject { ["field"] = "Code", ["decimals"] = 2 }),
            ["totals"] = false,
        });
        Assert.Equal([["1.00"]], g.Rows.Select(r => r.Cells.ToArray()));
    }

    [Theory]
    [InlineData("12", true)]
    [InlineData("-3.5", true)]
    [InlineData("12.345678", true)]
    [InlineData("001", false)]
    [InlineData("1.10", false)]
    [InlineData("+3", false)]
    [InlineData("1,5", false)]
    public void A_text_is_a_number_only_when_it_is_written_as_the_number_writes_itself(string text, bool number) =>
        Assert.Equal(number, FieldValue.OfText(text).IsNumber);
}
