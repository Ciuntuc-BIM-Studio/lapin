using System.Text.Json.Nodes;
using Lapin.Architecture;
using Lapin.Architecture.Schedules;
using Lapin.Platform;

namespace Lapin.Engine.Tests;

/// <summary>
/// A field schedule filtered by sheet (docs/plan-schedules-2.md S6, decision 4885): <c>sheets</c> in its options takes only the
/// elements the views placed on those sheets show (<c>this</c>: the sheets the schedule itself is placed on), as each view's drawing
/// shows them, Visibility / Graphics and hidden elements resolved by the one resolver (<see cref="QuickSelect.ShownIn"/>); worked
/// out on every ask, each view's set kept for its model revision only.
/// </summary>
public class ScheduleBySheetTests
{
    static JsonArray A(params JsonNode[] items) => new(items);

    sealed record Model(Fixture F, string Ground, string First, string GroundPlan, string FirstPlan, string Sheet, string[] GroundWalls, string[] FirstWalls);

    static string WallOn(Fixture f, string storey, double y) =>
        (string)f.Run("architecture.addWall", new JsonObject { ["storeyId"] = storey, ["x1"] = 0, ["y1"] = y, ["x2"] = 4, ["y2"] = y })!["id"]!;

    static Model Make()
    {
        var f = new Fixture(new ArchitectureModule());
        var ground = f.Storey;
        var first = (string)f.Run("storey.create", new JsonObject { ["name"] = "First floor", ["elevation"] = 3.0, ["height"] = 3.0 })!["id"]!;
        string[] g = [WallOn(f, ground, 0), WallOn(f, ground, 5)];
        string[] u = [WallOn(f, first, 0), WallOn(f, first, 5), WallOn(f, first, 10)];
        var groundPlan = (string)f.Run("view.create", new JsonObject { ["kind"] = "plan", ["storeyId"] = ground, ["scale"] = 100 })!["id"]!;
        var firstPlan = (string)f.Run("view.create", new JsonObject { ["kind"] = "plan", ["storeyId"] = first, ["scale"] = 100 })!["id"]!;
        var sheet = (string)f.Run("sheet.create", new JsonObject { ["name"] = "Ground floor", ["number"] = "A-101", ["paper"] = "A3" })!["id"]!;
        f.Run("sheet.addViewport", new JsonObject { ["id"] = sheet, ["viewId"] = groundPlan });
        return new Model(f, ground, first, groundPlan, firstPlan, sheet, g, u);
    }

    static string Schedule(Fixture f, params string[] sheets) => (string)f.Run("architecture.createSchedule", new JsonObject
    {
        ["kind"] = "fields", ["name"] = "Walls on the sheet",
        ["fields"] = new JsonObject
        {
            ["filter"] = new JsonObject { ["classes"] = A("IfcWall") },
            ["sheets"] = new JsonArray([.. sheets.Select(s => (JsonNode)s)]),
            ["columns"] = A(new JsonObject { ["field"] = "storey.name" }),
        },
    })!["id"]!;

    static List<string> Listed(Fixture f, string id) =>
        [.. FieldSchedule.Items(f.Session.Reader, FieldScheduleOptions.Of(f.Model.Get(id)), "mm", f.Model.Get(id)).Select(x => x.Id)];

    [Fact]
    public void Only_the_elements_the_sheets_views_show_are_listed()
    {
        var m = Make();
        var id = Schedule(m.F, m.Sheet);
        Assert.Equal(m.GroundWalls, Listed(m.F, id));
        // The first floor's default plan placed too: its walls join.
        m.F.Run("sheet.addViewport", new JsonObject { ["id"] = m.Sheet, ["viewId"] = "plan:" + m.First, ["x"] = 300, ["y"] = 150 });
        Assert.Equal([.. m.GroundWalls, .. m.FirstWalls], Listed(m.F, id));
    }

    [Fact]
    public void What_a_view_hides_by_its_visibility_graphics_or_by_hand_is_not_listed()
    {
        var m = Make();
        var id = Schedule(m.F, m.Sheet);
        m.F.Run("view.hideElements", new JsonObject { ["viewId"] = m.GroundPlan, ["ids"] = A(m.GroundWalls[1]) });
        Assert.Equal([m.GroundWalls[0]], Listed(m.F, id));
        m.F.Run("view.graphics", new JsonObject { ["id"] = m.GroundPlan, ["category"] = "walls", ["value"] = new JsonObject { ["hidden"] = true } });
        Assert.Empty(Listed(m.F, id));
    }

    [Fact]
    public void This_sheet_is_each_sheet_the_schedule_is_placed_on()
    {
        var m = Make();
        var id = Schedule(m.F, FieldScheduleOptions.ThisSheet);
        // Not placed yet: nothing.
        Assert.Empty(Listed(m.F, id));
        m.F.Run("sheet.addViewport", new JsonObject { ["id"] = m.Sheet, ["viewId"] = id, ["x"] = 300, ["y"] = 50 });
        Assert.Equal(m.GroundWalls, Listed(m.F, id));
    }

    [Fact]
    public void The_list_follows_the_model()
    {
        var m = Make();
        var id = Schedule(m.F, m.Sheet);
        Assert.Equal(2, Listed(m.F, id).Count);
        var added = WallOn(m.F, m.Ground, 12);
        Assert.Contains(added, Listed(m.F, id));
        m.F.Run("element.delete", new JsonObject { ["ids"] = A(added) });
        Assert.Equal(m.GroundWalls, Listed(m.F, id));
    }

    [Fact]
    public void A_template_names_the_sheet_by_its_number_and_another_project_finds_its_own()
    {
        var m = Make();
        var id = Schedule(m.F, m.Sheet, FieldScheduleOptions.ThisSheet);
        var template = (JsonObject)m.F.Session.Query("schedule.exportTemplate", new JsonObject { ["id"] = id })!;
        Assert.Equal(["A-101", FieldScheduleOptions.ThisSheet], template["template"]!["fields"]!["sheets"]!.AsArray().Select(x => (string)x!));
        // Read back by its number (the same project here: the number finds the sheet).
        var copy = (JsonObject)template["template"]!.DeepClone();
        copy["name"] = "Walls on the sheet, again";
        var made = (string)m.F.Run("architecture.importSchedule", new JsonObject { ["template"] = copy })!["id"]!;
        Assert.NotEqual(id, made);
        Assert.Equal(m.GroundWalls, Listed(m.F, made));
    }

    [Fact]
    public void Without_sheets_every_element_the_filter_takes_is_listed_as_before()
    {
        var m = Make();
        var id = Schedule(m.F);
        Assert.Equal([.. m.GroundWalls, .. m.FirstWalls], Listed(m.F, id));
        Assert.Null(FieldScheduleOptions.Of(m.F.Model.Get(id)).ToJson()["sheets"]);
    }

    [Fact]
    public void A_sheet_that_is_not_one_is_refused()
    {
        var m = Make();
        Assert.Throws<CommandException>(() => m.F.Run("architecture.createSchedule", new JsonObject
        {
            ["kind"] = "fields", ["fields"] = new JsonObject { ["sheets"] = "A-101" },
        }));
    }
}
