using System.Text.Json.Nodes;
using Lapin.Architecture;
using Lapin.Drafting;
using Lapin.Model;
using Lapin.Platform;

namespace Lapin.Engine.Tests;

/// <summary>
/// References (forum topic 270; docs/plan-trace-reference.md, B1–B2): a drafting view made as a reference, its content its own,
/// each plan remembering whether it shows it, how opaque, under or over, and whether it prints it.
/// </summary>
public class ViewReferenceTests
{
    static Fixture F() => new(new ArchitectureModule(), new DraftingModule());

    static bool Printed(Fixture f, string plan, double y) =>
        Views.Render(f.Session.Reader, f.Model.Get(plan)!, print: true).Marks.Any(m => m.Owner == null && m.Lines.Any(l => Math.Abs(l.A.Y - y) < 1e-6 && Math.Abs(l.B.Y - y) < 1e-6));

    [Fact]
    public void A_reference_made_from_a_plan_is_a_drafting_view_of_its_own_shown_there_at_once()
    {
        var f = F();
        f.Wall(0, 0, 4, 0);
        var r = f.Run("reference.create", new JsonObject { ["viewId"] = "plan:" + f.Storey, ["name"] = "Survey" })!;
        var id = (string)r["id"]!;
        var plan = (string)r["viewId"]!;
        var view = f.Model.Get(id)!;
        Assert.True(ViewReferences.Is(view));
        Assert.Equal("drafting", view.Str("kind"));
        Assert.Equal("Survey", view.Name);
        // Its backdrop while edited: the level (its default plan was the one it was made from).
        Assert.Equal(f.Storey, view.Str("underlay"));
        // The level's default plan became its plan view, which shows it.
        Assert.Equal(plan, StoreyPlans.Of(f.Model, f.Storey)!.Id);
        var use = ViewReferences.UseOf(f.Model.Get(plan)!, id)!;
        Assert.True(use.Visible);
        Assert.False(use.Print);
        Assert.Equal(0.6, use.Opacity, 6);
        // One undo step takes both away.
        f.Session.Undo();
        Assert.Null(f.Model.Get(id));
        // Named in turn when no name is given.
        var again = (string)f.Run("reference.create", new JsonObject())!["id"]!;
        Assert.Equal("Reference 1", f.Model.Get(again)!.Name);
        Assert.Null(f.Model.Get(again)!.Attrs["underlay"]);
    }

    [Fact]
    public void Each_plan_keeps_its_own_row_and_prints_the_reference_only_when_it_says()
    {
        var f = F();
        var r = f.Run("reference.create", new JsonObject { ["viewId"] = "plan:" + f.Storey })!;
        var id = (string)r["id"]!;
        var plan = (string)r["viewId"]!;
        f.Run("drafting.draw", new JsonObject { ["viewId"] = id, ["shape"] = new JsonObject { ["type"] = "line", ["a"] = new JsonArray(0, 7), ["b"] = new JsonArray(5, 7) } });
        // Shown on screen, not printed until the row says.
        Assert.False(Printed(f, plan, 7));
        f.Run("view.setReference", new JsonObject { ["id"] = plan, ["ref"] = id, ["print"] = true, ["opacity"] = 0.3, ["over"] = true });
        var use = ViewReferences.UseOf(f.Model.Get(plan)!, id)!;
        Assert.Equal((true, 0.3, true, true), (use.Visible, use.Opacity, use.Over, use.Print));
        Assert.True(Printed(f, plan, 7));
        // Hidden there: off the print too; the row stays.
        f.Run("view.setReference", new JsonObject { ["id"] = plan, ["ref"] = id, ["visible"] = false });
        Assert.False(Printed(f, plan, 7));
        Assert.True(ViewReferences.UseOf(f.Model.Get(plan)!, id)!.Print);
        // Another plan of the level has no row: it does not show it.
        var other = (string)f.Run("view.create", new JsonObject { ["kind"] = "plan", ["storeyId"] = f.Storey })!["id"]!;
        Assert.Null(ViewReferences.UseOf(f.Model.Get(other)!, id));
        // Cleared, the row goes; opacity kept in its bounds.
        f.Run("view.setReference", new JsonObject { ["id"] = other, ["ref"] = id, ["opacity"] = 7 });
        Assert.Equal(1, ViewReferences.UseOf(f.Model.Get(other)!, id)!.Opacity, 6);
        f.Run("view.setReference", new JsonObject { ["id"] = other, ["ref"] = id, ["clear"] = true });
        Assert.Null(f.Model.Get(other)!.Attrs[ViewReferences.Key]);
        // Only references, only in plans.
        Assert.Throws<CommandException>(() => f.Run("view.setReference", new JsonObject { ["id"] = plan, ["ref"] = other }));
        Assert.Throws<CommandException>(() => f.Run("view.setReference", new JsonObject { ["id"] = id, ["ref"] = id }));
    }
}
