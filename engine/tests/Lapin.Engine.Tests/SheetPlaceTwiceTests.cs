using System.Text.Json.Nodes;
using Lapin.Platform;

namespace Lapin.Engine.Tests;

/// <summary>
/// A view goes on one sheet (decision 236); placed on a second one (forum chat, Akani 06.12.2026), the refusal names the view
/// and the sheet it is on, and says the ways to have it twice: a copy of it (sheet.addViewport's <c>copy</c>: the view
/// duplicated with its annotations and the copy placed, one undo step), Place again at another scale, or a View boundary.
/// </summary>
public class SheetPlaceTwiceTests
{
    static (Fixture F, string Plan, string A, string B) Make()
    {
        var f = new Fixture();
        var plan = (string)f.Run("view.create", new JsonObject { ["kind"] = "plan", ["storeyId"] = f.Storey, ["name"] = "Ground floor", ["scale"] = 50 })!["id"]!;
        var a = (string)f.Run("sheet.create", new JsonObject { ["name"] = "Plans", ["number"] = "A-101", ["paper"] = "A3" })!["id"]!;
        var b = (string)f.Run("sheet.create", new JsonObject { ["name"] = "Details", ["number"] = "A-102", ["paper"] = "A3" })!["id"]!;
        f.Run("sheet.addViewport", new JsonObject { ["id"] = a, ["viewId"] = plan, ["x"] = 150, ["y"] = 120 });
        return (f, plan, a, b);
    }

    static List<string> ViewsOn(Fixture f, string sheet) => Sheets.Viewports(f.Model.Get(sheet)!).Select(v => v.ViewId).ToList();

    [Fact]
    public void A_view_placed_on_a_second_sheet_is_refused_naming_its_sheet_and_the_ways_to_have_it_twice()
    {
        var (f, plan, _, b) = Make();
        var e = Assert.Throws<CommandException>(() => f.Run("sheet.addViewport", new JsonObject { ["id"] = b, ["viewId"] = plan }));
        Assert.Equal("„Ground floor” is on sheet A-101 · Plans already: a view goes on one sheet. To have it twice, place a copy of it "
            + "(drop it on the sheet: Place a copy here), place it again at another scale (right-click it: Place again at…), "
            + "or draw a View boundary round each part to place.", e.Message);
        Assert.Empty(ViewsOn(f, b));
    }

    [Fact]
    public void A_copy_of_a_placed_view_goes_on_the_second_sheet_in_one_step()
    {
        var (f, plan, a, b) = Make();
        var r = f.Run("sheet.addViewport", new JsonObject { ["id"] = b, ["viewId"] = plan, ["x"] = 100, ["y"] = 100, ["copy"] = true })!;
        var copy = (string)r["viewId"]!;
        Assert.NotEqual(plan, copy);
        Assert.Equal([copy], ViewsOn(f, b));
        Assert.Equal([plan], ViewsOn(f, a));
        var v = Views.Find(f.Model, copy)!;
        Assert.Equal(("plan", 50.0, "Ground floor copy"), (v.Str("kind"), v.Num("scale"), v.Name));
        // One undo step: the copy and its place go together.
        f.Session.Undo();
        Assert.Null(f.Model.Get(copy));
        Assert.Empty(ViewsOn(f, b));

        // A view on no sheet yet is placed itself, copy or not.
        var other = (string)f.Run("view.create", new JsonObject { ["kind"] = "plan", ["storeyId"] = f.Storey, ["name"] = "Furniture", ["scale"] = 100 })!["id"]!;
        r = f.Run("sheet.addViewport", new JsonObject { ["id"] = b, ["viewId"] = other, ["copy"] = true })!;
        Assert.Equal(other, (string)r["viewId"]!);
    }
}
