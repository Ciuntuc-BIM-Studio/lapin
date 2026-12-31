using System.Text.Json.Nodes;
using Lapin.Architecture;
using Lapin.Drafting;
using Lapin.Model;
using Lapin.Platform;

namespace Lapin.Engine.Tests;

/// <summary>
/// A storey deleted takes its plan's own with it, a view's storey set forgets a storey deleted since, and an argument of the wrong
/// kind is a refusal, not an engine error (audit 24.12.2026, E7, E8, E20).
/// </summary>
public class StoreyDeleteAndArgsTests
{
    static Fixture F() => new(new ArchitectureModule(), new DraftingModule());

    static string NewStorey(Fixture f, string name, double elevation) =>
        (string)f.Run("storey.create", new JsonObject { ["name"] = name, ["elevation"] = elevation, ["height"] = 3.0 })!["id"]!;

    [Fact]
    public void An_empty_storey_deleted_takes_its_plans_drawing_and_saved_views_with_it_in_one_step()
    {
        var f = F();
        var l3 = NewStorey(f, "Level 3", 6);
        var text = (string)f.Run("drafting.addText", new JsonObject { ["viewId"] = "plan:" + l3, ["at"] = new JsonArray(1, 1), ["text"] = "Roof access" })!["id"]!;
        var dim = (string)f.Run("drafting.addDimension", new JsonObject { ["viewId"] = "plan:" + l3, ["a"] = new JsonArray(0, 0), ["b"] = new JsonArray(1, 0), ["at"] = new JsonArray(0, 1) })!["id"]!;
        var plan = (string)f.Run("view.create", new JsonObject { ["kind"] = "plan", ["storeyId"] = l3, ["name"] = "Level 3 furniture" })!["id"]!;
        var onPlan = (string)f.Run("drafting.addText", new JsonObject { ["viewId"] = plan, ["at"] = new JsonArray(2, 2), ["text"] = "Note" })!["id"]!;
        var site = (string)f.Run("view.create", new JsonObject { ["kind"] = "plan", ["site"] = "situation", ["storeyId"] = l3 })!["id"]!;
        var count = f.Model.Entities.Count();

        f.Run("element.delete", new JsonObject { ["id"] = l3 });

        Assert.Null(f.Model.Get(l3));
        foreach (var gone in new[] { text, dim, plan, onPlan }) Assert.Null(f.Model.Get(gone));
        Assert.DoesNotContain(f.Model.Entities, e => e.Str("viewId") is { } v && (v == "plan:" + l3 || v == plan));
        // A site plan it hosted stays, on a storey left.
        var kept = f.Model.Get(site)!;
        Assert.Equal(SitePlans.Host(f.Model)!.Id, kept.Str("storeyId"));
        // One undo step brings all of it back.
        f.Session.Undo();
        Assert.Equal(count, f.Model.Entities.Count());
        Assert.Equal(l3, f.Model.Get(site)!.Str("storeyId"));
        Assert.NotNull(f.Model.Get(onPlan));
    }

    [Fact]
    public void A_storey_with_elements_is_still_refused_and_its_plan_left_as_it_was()
    {
        var f = F();
        var text = (string)f.Run("drafting.addText", new JsonObject { ["viewId"] = "plan:" + f.Storey, ["at"] = new JsonArray(1, 1), ["text"] = "Hall" })!["id"]!;
        f.Wall(0, 0, 4, 0);
        Assert.Throws<CommandException>(() => f.Run("element.delete", new JsonObject { ["id"] = f.Storey }));
        Assert.NotNull(f.Model.Get(text));
    }

    [Fact]
    public void A_views_storey_settings_change_after_a_ticked_storey_is_deleted()
    {
        var f = F();
        var l2 = NewStorey(f, "Level 2", 3);
        var l3 = NewStorey(f, "Level 3", 6);
        f.Run("view.setStoreys", new JsonObject { ["id"] = "3d", ["mode"] = "some", ["ids"] = new JsonArray(f.Storey, l2) });
        var plan = (string)f.Run("view.create", new JsonObject { ["kind"] = "plan", ["storeyId"] = l3 })!["id"]!;
        f.Run("view.setStoreys", new JsonObject { ["id"] = plan, ["mode"] = "some", ["ids"] = new JsonArray(l2) });
        f.Run("element.delete", new JsonObject { ["id"] = l2 });

        f.Run("view.setStoreys", new JsonObject { ["id"] = "3d", ["cut"] = 1.2 });
        f.Run("view.setStoreys", new JsonObject { ["id"] = plan, ["halftone"] = true });
        // Neither keeps the storey gone.
        Assert.DoesNotContain(f.Model.Entities, e => e.Attrs.ToJsonString().Contains("\"storeys\"") && e.Attrs["storeys"] is JsonObject o && o["ids"] is JsonArray ids && ids.Any(n => (string?)n == l2));
        // A storey named in the call is still checked.
        Assert.Throws<CommandException>(() => f.Run("view.setStoreys", new JsonObject { ["id"] = "3d", ["ids"] = new JsonArray(l2) }));
    }

    [Fact]
    public void A_number_where_a_text_is_read_is_refused_with_a_sentence()
    {
        var f = F();
        var ex = Assert.Throws<CommandException>(() => f.Run("element.delete", new JsonObject { ["id"] = 123 }));
        Assert.Equal("The id is a text.", ex.Message);
        var sheet = (string)f.Run("sheet.create", new JsonObject { ["name"] = "Plans", ["number"] = "A-101", ["paper"] = "A3" })!["id"]!;
        var tb = Assert.Throws<CommandException>(() => f.Run("sheet.titleBlock", new JsonObject { ["id"] = sheet, ["fields"] = new JsonObject { ["revision"] = 2 } }));
        Assert.Contains("revision", tb.Message);
        Assert.Throws<CommandException>(() => Args.Str(new JsonArray(), "x"));
        Assert.Null(Args.Str(null, "x"));
        Assert.Equal("a", Args.Str(JsonValue.Create("a"), "x"));
    }
}
