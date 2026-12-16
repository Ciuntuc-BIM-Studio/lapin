using System.Text.Json.Nodes;
using Lapin.Model;
using Lapin.Package;
using Lapin.Platform;
using Lapin.Protocol;

namespace Lapin.Engine.Tests;

/// <summary>
/// A plan's underlay colour and opacity, and its true north up, kept with the view in the project (decision 2591; before, on
/// the computer: decisions 2300 and 447): one undo step each, the default for a view that keeps none, saved and opened again.
/// </summary>
public class ViewUnderlayStyleTests
{
    static (Fixture F, string Lower, string Upper) Two()
    {
        var f = new Fixture();
        var lower = f.Storey;
        var upper = (string)f.Run("storey.create", new JsonObject { ["name"] = "Level 1", ["elevation"] = 3 })!["id"]!;
        return (f, lower, upper);
    }

    static string Plan(Fixture f, string storey) =>
        (string)f.Run("view.create", new JsonObject { ["kind"] = "plan", ["storeyId"] = storey, ["name"] = "Plan" })!["id"]!;

    [Fact]
    public void A_plan_that_keeps_none_has_the_default_grey_at_32_percent_and_project_north_up()
    {
        var (f, _, upper) = Two();
        var v = f.Model.Get(Plan(f, upper))!;
        Assert.Equal((null, Views.DefaultUnderlayOpacity), Views.UnderlayStyleOf(v));
        Assert.False(Views.TrueNorthUp(v));
        // A project saved before decision 2591: views with neither attribute open as they were drawn (no upgrade needed).
        Assert.Null(v.Attrs["underlayStyle"]);
        Assert.Null(v.Attrs["trueNorth"]);
    }

    [Fact]
    public void Colour_and_opacity_are_kept_on_the_view_each_change_one_undo_step()
    {
        var (f, lower, upper) = Two();
        var id = Plan(f, upper);
        f.Run("view.setUnderlay", new JsonObject { ["id"] = id, ["storeyId"] = lower });
        var gid = f.Model.Get(id)!.Id;
        f.Run("view.setUnderlayStyle", new JsonObject { ["id"] = id, ["color"] = "#FF0000" });
        Assert.Equal(("#ff0000", Views.DefaultUnderlayOpacity), Views.UnderlayStyleOf(f.Model.Get(id)!));
        f.Run("view.setUnderlayStyle", new JsonObject { ["id"] = id, ["opacity"] = 0.5 });
        Assert.Equal(("#ff0000", 0.5), Views.UnderlayStyleOf(f.Model.Get(id)!));
        // Clamped to 5-100 %, the colour taken off again (grey).
        f.Run("view.setUnderlayStyle", new JsonObject { ["id"] = id, ["color"] = null, ["opacity"] = 0 });
        Assert.Equal((null, Views.MinUnderlayOpacity), Views.UnderlayStyleOf(f.Model.Get(id)!));
        f.Session.Undo();
        Assert.Equal(("#ff0000", 0.5), Views.UnderlayStyleOf(f.Model.Get(id)!));
        f.Session.Undo();
        Assert.Equal(("#ff0000", Views.DefaultUnderlayOpacity), Views.UnderlayStyleOf(f.Model.Get(id)!));
        f.Session.Undo();
        Assert.Null(f.Model.Get(id)!.Attrs["underlayStyle"]);
        // The reference level itself is untouched, and the view keeps its id.
        Assert.Equal(lower, f.Model.Get(id)!.Str("underlay"));
        Assert.Equal(gid, f.Model.Get(id)!.Id);
    }

    [Fact]
    public void A_bad_colour_or_opacity_or_a_view_that_is_not_a_plan_is_refused()
    {
        var (f, _, upper) = Two();
        var id = Plan(f, upper);
        Assert.ThrowsAny<Exception>(() => f.Run("view.setUnderlayStyle", new JsonObject { ["id"] = id, ["color"] = "red" }));
        Assert.ThrowsAny<Exception>(() => f.Run("view.setUnderlayStyle", new JsonObject { ["id"] = id, ["opacity"] = "half" }));
        var section = (string)f.Run("view.create", new JsonObject { ["kind"] = "section", ["start"] = new JsonArray(0, 0), ["end"] = new JsonArray(5, 0) })!["id"]!;
        Assert.ThrowsAny<Exception>(() => f.Run("view.setUnderlayStyle", new JsonObject { ["id"] = section, ["opacity"] = 0.5 }));
        Assert.ThrowsAny<Exception>(() => f.Run("view.setTrueNorth", new JsonObject { ["id"] = section, ["on"] = true }));
        Assert.Null(f.Model.Get(id)!.Attrs["underlayStyle"]);
    }

    [Fact]
    public void True_north_up_is_kept_on_the_view_off_as_well_as_on()
    {
        var (f, _, upper) = Two();
        var id = Plan(f, upper);
        f.Run("view.setTrueNorth", new JsonObject { ["id"] = id, ["on"] = true });
        Assert.True(Views.TrueNorthUp(f.Model.Get(id)!));
        f.Run("view.setTrueNorth", new JsonObject { ["id"] = id, ["on"] = false });
        Assert.False(Views.TrueNorthUp(f.Model.Get(id)!));
        // Said off, not left out: the interface no longer reads the browser's old choice for it.
        Assert.False((bool)f.Model.Get(id)!.Attrs["trueNorth"]!);
        f.Session.Undo();
        Assert.True(Views.TrueNorthUp(f.Model.Get(id)!));
        f.Session.Undo();
        Assert.Null(f.Model.Get(id)!.Attrs["trueNorth"]);
    }

    [Fact]
    public void A_levels_default_plan_is_saved_as_its_plan_view_with_its_browsers_reference_level_in_one_step()
    {
        var (f, lower, upper) = Two();
        var before = f.Model.Entities.Count();
        var r = f.Run("view.setUnderlayStyle", new JsonObject { ["id"] = "plan:" + upper, ["color"] = "#00ff00", ["underlay"] = lower })!;
        var id = (string)r["id"]!;
        Assert.False(id.StartsWith("plan:", StringComparison.Ordinal));
        var v = f.Model.Get(id)!;
        Assert.Equal(upper, v.Str("storeyId"));
        Assert.Equal(lower, v.Str("underlay"));
        Assert.Equal(("#00ff00", Views.DefaultUnderlayOpacity), Views.UnderlayStyleOf(v));
        // Next time the same plan view takes it, no other view made.
        var again = (string)f.Run("view.setTrueNorth", new JsonObject { ["id"] = "plan:" + upper, ["on"] = true, ["underlay"] = upper })!["id"]!;
        Assert.Equal(id, again);
        Assert.True(Views.TrueNorthUp(f.Model.Get(id)!));
        Assert.Equal(lower, f.Model.Get(id)!.Str("underlay"));
        f.Session.Undo();
        f.Session.Undo();
        Assert.Null(f.Model.Get(id));
        Assert.Equal(before, f.Model.Entities.Count());
    }

    [Fact]
    public void Saved_and_opened_again_the_view_keeps_both()
    {
        var (f, lower, upper) = Two();
        var id = Plan(f, upper);
        f.Run("view.setUnderlay", new JsonObject { ["id"] = id, ["storeyId"] = lower });
        f.Run("view.setUnderlayStyle", new JsonObject { ["id"] = id, ["color"] = "#3366cc", ["opacity"] = 0.75 });
        f.Run("view.setTrueNorth", new JsonObject { ["id"] = id, ["on"] = true });
        using var ms = new MemoryStream();
        ProjectPackage.Write(f.Session, ms);
        var content = LapinPackage.Read(new MemoryStream(ms.ToArray()));
        var g = new Fixture();
        g.Session.Load(content.Entities, content.Relations, null, content.Classes, content.Extensions);
        var v = g.Model.Get(id)!;
        Assert.Equal(("#3366cc", 0.75), Views.UnderlayStyleOf(v));
        Assert.True(Views.TrueNorthUp(v));
    }

    [Fact]
    public void An_editor_guest_may_change_them_a_viewer_may_not()
    {
        foreach (var command in new[] { "view.setUnderlayStyle", "view.setTrueNorth" })
        {
            var p = new JsonObject { ["command"] = command, ["args"] = new JsonObject { ["id"] = "v" } };
            Assert.Null(EngineDispatcher.AllowedRemote("doc.execute", p, "editor"));
            Assert.NotNull(EngineDispatcher.AllowedRemote("doc.execute", p, "viewer"));
        }
    }

    [Fact]
    public void Any_plan_view_or_a_reference_is_a_plan_reference_and_a_default_plan_keeps_it_on_its_plan_view()
    {
        var (f, lower, upper) = Two();
        var id = Plan(f, upper);
        var other = Plan(f, lower);
        // Another plan view (stage 4 of docs/plan-trace-reference.md): kept by its id, one undo step.
        Assert.Equal(id, (string)f.Run("view.setUnderlay", new JsonObject { ["id"] = id, ["viewId"] = other })!["id"]!);
        Assert.Equal(other, f.Model.Get(id)!.Str("underlay"));
        f.Session.Undo();
        Assert.Null(f.Model.Get(id)!.Attrs["underlay"]);
        // Never itself, never a section.
        Assert.Throws<CommandException>(() => f.Run("view.setUnderlay", new JsonObject { ["id"] = id, ["viewId"] = id }));
        var section = (string)f.Run("view.create", new JsonObject { ["kind"] = "section", ["start"] = new JsonArray(0, -1), ["end"] = new JsonArray(4, -1), ["name"] = "S" })!["id"]!;
        Assert.Throws<CommandException>(() => f.Run("view.setUnderlay", new JsonObject { ["id"] = id, ["viewId"] = section }));
        // A level's default plan given a view as its reference becomes its plan view, keeping it.
        var kept = (string)f.Run("view.setUnderlay", new JsonObject { ["id"] = "plan:" + lower, ["viewId"] = id })!["id"]!;
        Assert.NotEqual("plan:" + lower, kept);
        Assert.Equal(id, f.Model.Get(kept)!.Str("underlay"));
        // Neither given: none.
        f.Run("view.setUnderlay", new JsonObject { ["id"] = kept });
        Assert.Null(f.Model.Get(kept)!.Attrs["underlay"]);
    }
}
